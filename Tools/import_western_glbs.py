"""
Universal mobile-ready GLB converter for DUSTLAND Western buildings & props.
Supports KHR_mesh_quantization, KHR_texture_transform, and EXT_texture_webp.
Extracts PBR textures (Albedo + Normal) as PNGs and decimates multi-million-poly
models down to crisp mobile-friendly OBJ meshes (~45k-75k tris) resting at Y=0.
"""
import io
import json
import os
import struct
import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

COMPONENT_DTYPE = {
    5120: np.int8,
    5121: np.uint8,
    5122: np.int16,
    5123: np.uint16,
    5125: np.uint32,
    5126: np.float32,
}

TYPE_COMPONENTS = {
    "SCALAR": 1,
    "VEC2": 2,
    "VEC3": 3,
    "VEC4": 4,
}


def read_accessor(gltf, bin_data, acc_idx):
    acc = gltf["accessors"][acc_idx]
    bv = gltf["bufferViews"][acc["bufferView"]]
    dtype = np.dtype(COMPONENT_DTYPE[acc["componentType"]])
    n_comp = TYPE_COMPONENTS[acc["type"]]
    count = acc["count"]
    offset = bv.get("byteOffset", 0) + acc.get("byteOffset", 0)
    stride = bv.get("byteStride", dtype.itemsize * n_comp)

    if stride == dtype.itemsize * n_comp:
        arr = np.frombuffer(bin_data, dtype=dtype, count=count * n_comp, offset=offset)
        arr = arr.reshape(count, n_comp) if n_comp > 1 else arr
    else:
        raw = np.frombuffer(bin_data, dtype=np.uint8, count=count * stride, offset=offset).reshape(count, stride)
        arr = np.frombuffer(raw[:, : dtype.itemsize * n_comp].tobytes(), dtype=dtype).reshape(count, n_comp)

    arr = arr.astype(np.float32) if acc["componentType"] != 5125 else arr.copy()
    if acc.get("normalized", False):
        if acc["componentType"] == 5120:
            arr = np.maximum(arr / 127.0, -1.0)
        elif acc["componentType"] == 5121:
            arr = arr / 255.0
        elif acc["componentType"] == 5122:
            arr = np.maximum(arr / 32767.0, -1.0)
        elif acc["componentType"] == 5123:
            arr = arr / 65535.0
    return arr


def extract_image(gltf, bin_data, tex_index, out_path, max_size=2048):
    tex = gltf["textures"][tex_index]
    # Handle EXT_texture_webp source or standard source
    img_idx = tex.get("extensions", {}).get("EXT_texture_webp", {}).get("source", tex.get("source"))
    if img_idx is None:
        return False
    img_info = gltf["images"][img_idx]
    bv = gltf["bufferViews"][img_info["bufferView"]]
    start = bv.get("byteOffset", 0)
    end = start + bv["byteLength"]
    im = Image.open(io.BytesIO(bin_data[start:end]))
    if max(im.size) > max_size:
        im.thumbnail((max_size, max_size), Image.LANCZOS)
    im.convert("RGB").save(out_path)
    print(f"  -> Extracted {os.path.basename(out_path)} ({im.size[0]}x{im.size[1]})")
    return True


def convert_glb(glb_path, out_dir, asset_name, target_grid_divisions=115, max_tex_size=2048, decimate_threshold=90000):
    os.makedirs(out_dir, exist_ok=True)
    print(f"\n=== Converting {os.path.basename(glb_path)} -> {asset_name} ===")

    with open(glb_path, "rb") as f:
        f.read(12)
        json_len, _ = struct.unpack("<I4s", f.read(8))
        gltf = json.loads(f.read(json_len).decode("utf-8"))
        bin_len, _ = struct.unpack("<I4s", f.read(8))
        bin_data = f.read(bin_len)

    # Extract PBR textures
    mat = gltf.get("materials", [{}])[0]
    pbr = mat.get("pbrMetallicRoughness", {})
    uv_scale = np.array([1.0, 1.0], dtype=np.float32)
    uv_offset = np.array([0.0, 0.0], dtype=np.float32)

    if "baseColorTexture" in pbr:
        bct = pbr["baseColorTexture"]
        extract_image(gltf, bin_data, bct["index"], os.path.join(out_dir, f"{asset_name}_Albedo.png"), max_tex_size)
        tt = bct.get("extensions", {}).get("KHR_texture_transform")
        if tt:
            uv_scale = np.array(tt.get("scale", [1.0, 1.0]), dtype=np.float32)
            uv_offset = np.array(tt.get("offset", [0.0, 0.0]), dtype=np.float32)

    if "normalTexture" in mat:
        extract_image(gltf, bin_data, mat["normalTexture"]["index"], os.path.join(out_dir, f"{asset_name}_Normal.png"), max_tex_size)

    # Unpack geometry
    prim = gltf["meshes"][0]["primitives"][0]
    pos = read_accessor(gltf, bin_data, prim["attributes"]["POSITION"]).copy()
    norm = read_accessor(gltf, bin_data, prim["attributes"]["NORMAL"]).copy() if "NORMAL" in prim["attributes"] else None
    uv = read_accessor(gltf, bin_data, prim["attributes"]["TEXCOORD_0"]).copy() if "TEXCOORD_0" in prim["attributes"] else np.zeros((len(pos), 2), dtype=np.float32)
    indices = read_accessor(gltf, bin_data, prim["indices"]).astype(np.uint32).reshape(-1, 3)

    # Apply node 0 scale & translation
    node0 = gltf["nodes"][0]
    scale = np.array(node0.get("scale", [1, 1, 1]), dtype=np.float32)
    trans = np.array(node0.get("translation", [0, 0, 0]), dtype=np.float32)
    pos = pos * scale + trans

    # Center horizontally and place bottom cleanly at Y = 0
    min_p = pos.min(axis=0)
    max_p = pos.max(axis=0)
    size = max_p - min_p
    pos -= np.array([(min_p[0] + max_p[0]) * 0.5, min_p[1], (min_p[2] + max_p[2]) * 0.5], dtype=np.float32)

    # Normalize height to 1.0 unit so Unity scaling is intuitive and consistent
    max_dim = float(max(size))
    if max_dim > 1e-5:
        pos /= max_dim
        size /= max_dim

    uv = uv * uv_scale + uv_offset
    uv[:, 1] = 1.0 - uv[:, 1]

    print(f"  Original: {len(pos)} verts, {len(indices)} tris, normalized_size={size.round(3)}")

    if len(indices) > decimate_threshold:
        voxel_size = 1.0 / float(target_grid_divisions)
        q_pos = np.floor(pos / voxel_size).astype(np.int64)
        q_uv = np.floor(np.clip(uv, 0.0, 1.0) * 32.0).astype(np.int64)
        # Include normal octant so front and back faces of thin wooden walls NEVER weld together (prevents black patches)
        if norm is not None:
            n_oct = ((norm[:, 0] >= 0).astype(np.int8) | ((norm[:, 1] >= 0).astype(np.int8) << 1) | ((norm[:, 2] >= 0).astype(np.int8) << 2))
        else:
            n_oct = np.zeros(len(pos), dtype=np.int8)

        keys = np.empty(len(pos), dtype=[("x", "i4"), ("y", "i4"), ("z", "i4"), ("u", "i2"), ("v", "i2"), ("n", "i1")])
        keys["x"] = q_pos[:, 0]
        keys["y"] = q_pos[:, 1]
        keys["z"] = q_pos[:, 2]
        keys["u"] = q_uv[:, 0]
        keys["v"] = q_uv[:, 1]
        keys["n"] = n_oct

        _, first_idx, inv = np.unique(keys, return_index=True, return_inverse=True)
        n_new = len(first_idx)
        counts = np.bincount(inv, minlength=n_new).astype(np.float32)[:, None]

        new_pos = np.zeros((n_new, 3), dtype=np.float32)
        # Keep exact representative UV per cluster so UV island borders never smear across the texture
        new_uv = uv[first_idx].copy()
        new_norm = np.zeros((n_new, 3), dtype=np.float32) if norm is not None else None

        for c in range(3):
            new_pos[:, c] = np.bincount(inv, weights=pos[:, c], minlength=n_new)
            if new_norm is not None:
                new_norm[:, c] = np.bincount(inv, weights=norm[:, c], minlength=n_new)

        new_pos /= counts
        if new_norm is not None:
            new_norm /= (np.linalg.norm(new_norm, axis=1, keepdims=True) + 1e-6)

        new_tris = inv[indices]
        valid = (new_tris[:, 0] != new_tris[:, 1]) & (new_tris[:, 1] != new_tris[:, 2]) & (new_tris[:, 2] != new_tris[:, 0])
        new_tris = new_tris[valid]

        sorted_t = np.sort(new_tris, axis=1)
        face_keys = (sorted_t[:, 0].astype(np.int64) << 40) | (sorted_t[:, 1].astype(np.int64) << 20) | sorted_t[:, 2].astype(np.int64)
        _, unique_face_idx = np.unique(face_keys, return_index=True)
        new_tris = new_tris[unique_face_idx]

        used_verts, compact_inv = np.unique(new_tris, return_inverse=True)
        pos = new_pos[used_verts]
        uv = new_uv[used_verts]
        if new_norm is not None:
            norm = new_norm[used_verts]
        indices = compact_inv.reshape(-1, 3)
        print(f"  Optimized: {len(pos)} verts, {len(indices)} tris")

    obj_path = os.path.join(out_dir, f"{asset_name}.obj")
    with open(obj_path, "w", encoding="utf-8") as out:
        out.write(f"# DUSTLAND Mobile-Optimized {asset_name}\n")
        out.write(f"o {asset_name}\n")
        for p in pos:
            out.write(f"v {p[0]:.5f} {p[1]:.5f} {p[2]:.5f}\n")
        for t in uv:
            out.write(f"vt {t[0]:.5f} {t[1]:.5f}\n")
        if norm is not None:
            for n in norm:
                out.write(f"vn {n[0]:.4f} {n[1]:.4f} {n[2]:.4f}\n")
            for f in indices:
                i0, i1, i2 = int(f[0]) + 1, int(f[1]) + 1, int(f[2]) + 1
                out.write(f"f {i0}/{i0}/{i0} {i1}/{i1}/{i1} {i2}/{i2}/{i2}\n")
        else:
            for f in indices:
                i0, i1, i2 = int(f[0]) + 1, int(f[1]) + 1, int(f[2]) + 1
                out.write(f"f {i0}/{i0} {i1}/{i1} {i2}/{i2}\n")

    print(f"  -> Saved {obj_path} ({os.path.getsize(obj_path)/1048576:.2f} MB)")


def main():
    props_root = os.path.join(ROOT, "Assets", "_Project", "Art", "Props")
    jobs = [
        (os.path.join(ROOT, "datas", "batiments", "saloon.glb"), os.path.join(props_root, "Buildings", "Saloon"), "Saloon", 145, 1024),
        (os.path.join(ROOT, "datas", "batiments", "general_store.glb"), os.path.join(props_root, "Buildings", "GeneralStore"), "GeneralStore", 130, 1024),
    ]
    for glb_path, out_dir, name, grid, tex_sz in jobs:
        if os.path.isfile(glb_path):
            convert_glb(glb_path, out_dir, name, target_grid_divisions=grid, max_tex_size=tex_sz)
        else:
            print("MISSING:", glb_path)


if __name__ == "__main__":
    main()
