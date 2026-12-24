"""
Converts datas/chevaux/cheval_1/cheval_1.glb (2.3M tris, KHR_mesh_quantization, EXT_texture_webp)
into a mobile-optimized Unity OBJ mesh (~40k-60k tris) + extracted PBR PNG textures,
and copies the DUSTLAND steampunk emblem logo into Assets/_Project/Art/UI/.
"""
import io
import json
import os
import shutil
import struct
import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GLB_PATH = os.path.join(ROOT, "datas", "chevaux", "cheval_1", "cheval_1.glb")
OUT_DIR = os.path.join(ROOT, "Assets", "_Project", "Art", "Characters", "Cheval_1")
LOGO_SRC = os.path.join(ROOT, "datas", "images", "Emblème western steampunk DUSTLAND.png")
LOGO_DST = os.path.join(ROOT, "Assets", "_Project", "Art", "UI", "Logo_DUSTLAND.png")

os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(os.path.dirname(LOGO_DST), exist_ok=True)


def copy_logo():
    if os.path.isfile(LOGO_SRC):
        shutil.copy2(LOGO_SRC, LOGO_DST)
        with Image.open(LOGO_DST) as im:
            print(f"Copied Logo_DUSTLAND.png ({im.size[0]}x{im.size[1]}, mode={im.mode})")
    else:
        print("WARNING: Logo source not found:", LOGO_SRC)


def convert_horse():
    print("Reading GLB:", GLB_PATH)
    with open(GLB_PATH, "rb") as f:
        magic, ver, total_len = struct.unpack("<4sII", f.read(12))
        json_len, json_type = struct.unpack("<I4s", f.read(8))
        gltf = json.loads(f.read(json_len).decode("utf-8"))
        bin_len, bin_type = struct.unpack("<I4s", f.read(8))
        bin_data = f.read(bin_len)

    # 1. Extract embedded WebP textures -> PNG (max 2048px for sharp mobile PBR)
    tex_names = ["Cheval_1_Albedo.png", "Cheval_1_MetallicRoughness.png", "Cheval_1_Normal.png"]
    for idx, img_info in enumerate(gltf.get("images", [])):
        if idx >= len(tex_names):
            break
        bv = gltf["bufferViews"][img_info["bufferView"]]
        start = bv.get("byteOffset", 0)
        end = start + bv["byteLength"]
        raw = bin_data[start:end]
        im = Image.open(io.BytesIO(raw))
        if max(im.size) > 2048:
            im.thumbnail((2048, 2048), Image.LANCZOS)
        out_tex = os.path.join(OUT_DIR, tex_names[idx])
        im.convert("RGB").save(out_tex)
        print(f"Extracted {tex_names[idx]} ({im.size[0]}x{im.size[1]})")

    # 2. Unpack geometry accessors
    prim = gltf["meshes"][0]["primitives"][0]
    acc_pos = gltf["accessors"][prim["attributes"]["POSITION"]]
    acc_norm = gltf["accessors"][prim["attributes"]["NORMAL"]]
    acc_uv = gltf["accessors"][prim["attributes"]["TEXCOORD_0"]]
    acc_idx = gltf["accessors"][prim["indices"]]

    def get_slice(acc):
        bv = gltf["bufferViews"][acc["bufferView"]]
        start = bv.get("byteOffset", 0) + acc.get("byteOffset", 0)
        return bin_data[start : start + bv["byteLength"]]

    n_verts = acc_pos["count"]
    pos = np.frombuffer(get_slice(acc_pos), dtype=np.float32, count=n_verts * 3).reshape(-1, 3).copy()

    # Apply node scale & translation
    node0 = gltf["nodes"][0]
    scale = np.array(node0.get("scale", [1, 1, 1]), dtype=np.float32)
    trans = np.array(node0.get("translation", [0, 0, 0]), dtype=np.float32)
    pos = pos * scale + trans

    # Center horizontally and rest hooves cleanly at Y = 0
    min_p = pos.min(axis=0)
    max_p = pos.max(axis=0)
    center_xz = np.array([(min_p[0] + max_p[0]) * 0.5, min_p[1], (min_p[2] + max_p[2]) * 0.5], dtype=np.float32)
    pos -= center_xz
    print(f"Horse real-world bounds (m): size={(max_p - min_p).round(3)}")

    # Normals (int8x4 stride -> take xyz, normalize)
    norm_raw = np.frombuffer(get_slice(acc_norm), dtype=np.int8, count=n_verts * 4).reshape(-1, 4)[:, :3].astype(np.float32) / 127.0

    # UVs (uint16 normalized -> apply KHR_texture_transform scale & offset, flip V for Unity OBJ)
    uv_raw = np.frombuffer(get_slice(acc_uv), dtype=np.uint16, count=n_verts * 2).reshape(-1, 2).astype(np.float32) / 65535.0
    tt = gltf["materials"][0]["pbrMetallicRoughness"]["baseColorTexture"]["extensions"]["KHR_texture_transform"]
    uv_scale = np.array(tt["scale"], dtype=np.float32)
    uv_offset = np.array(tt["offset"], dtype=np.float32)
    uv = uv_raw * uv_scale + uv_offset
    uv[:, 1] = 1.0 - uv[:, 1]

    indices = np.frombuffer(get_slice(acc_idx), dtype=np.uint32, count=acc_idx["count"]).reshape(-1, 3)
    print(f"Original mesh: {n_verts} verts, {len(indices)} tris")

    # 3. UV-preserving voxel vertex clustering (~1.4 cm grid -> ~35k-55k smooth mobile triangles)
    voxel_size = 0.0145
    q_pos = np.floor(pos / voxel_size).astype(np.int64)
    # Also bucket UV into 32x32 macro cells so texture seams are never welded across islands
    q_uv = np.floor(np.clip(uv, 0.0, 1.0) * 32.0).astype(np.int64)

    # Combine into structured keys for fast numpy unique
    keys = np.empty(n_verts, dtype=[("x", "i4"), ("y", "i4"), ("z", "i4"), ("u", "i2"), ("v", "i2")])
    keys["x"] = q_pos[:, 0]
    keys["y"] = q_pos[:, 1]
    keys["z"] = q_pos[:, 2]
    keys["u"] = q_uv[:, 0]
    keys["v"] = q_uv[:, 1]

    _, first_idx, inv = np.unique(keys, return_index=True, return_inverse=True)
    n_new = len(first_idx)

    # Average positions, normals, and UVs per cluster
    counts = np.bincount(inv, minlength=n_new).astype(np.float32)[:, None]
    new_pos = np.zeros((n_new, 3), dtype=np.float32)
    new_norm = np.zeros((n_new, 3), dtype=np.float32)
    new_uv = np.zeros((n_new, 2), dtype=np.float32)

    for c in range(3):
        new_pos[:, c] = np.bincount(inv, weights=pos[:, c], minlength=n_new)
        new_norm[:, c] = np.bincount(inv, weights=norm_raw[:, c], minlength=n_new)
    for c in range(2):
        new_uv[:, c] = np.bincount(inv, weights=uv[:, c], minlength=n_new)

    new_pos /= counts
    new_uv /= counts
    n_len = np.linalg.norm(new_norm, axis=1, keepdims=True) + 1e-6
    new_norm /= n_len

    # Remap triangles and remove degenerate ones
    new_tris = inv[indices]
    valid = (new_tris[:, 0] != new_tris[:, 1]) & (new_tris[:, 1] != new_tris[:, 2]) & (new_tris[:, 2] != new_tris[:, 0])
    new_tris = new_tris[valid]

    # Remove duplicate faces
    sorted_t = np.sort(new_tris, axis=1)
    face_keys = (sorted_t[:, 0].astype(np.int64) << 40) | (sorted_t[:, 1].astype(np.int64) << 20) | sorted_t[:, 2].astype(np.int64)
    _, unique_face_idx = np.unique(face_keys, return_index=True)
    new_tris = new_tris[unique_face_idx]

    # Compact to only referenced vertices
    used_verts, compact_inv = np.unique(new_tris, return_inverse=True)
    new_pos = new_pos[used_verts]
    new_norm = new_norm[used_verts]
    new_uv = new_uv[used_verts]
    new_tris = compact_inv.reshape(-1, 3)

    print(f"Mobile-optimized mesh: {len(new_pos)} verts, {len(new_tris)} tris")

    # 4. Write clean Wavefront OBJ (Unity imports OBJ natively with zero extra packages!)
    obj_path = os.path.join(OUT_DIR, "cheval_1.obj")
    with open(obj_path, "w", encoding="utf-8") as out:
        out.write("# DUSTLAND Mobile-Optimized Western Horse (from cheval_1.glb)\n")
        out.write("o Cheval_1\n")
        for p in new_pos:
            out.write(f"v {p[0]:.5f} {p[1]:.5f} {p[2]:.5f}\n")
        for t in new_uv:
            out.write(f"vt {t[0]:.5f} {t[1]:.5f}\n")
        for n in new_norm:
            out.write(f"vn {n[0]:.4f} {n[1]:.4f} {n[2]:.4f}\n")
        for f in new_tris:
            i0, i1, i2 = int(f[0]) + 1, int(f[1]) + 1, int(f[2]) + 1
            out.write(f"f {i0}/{i0}/{i0} {i1}/{i1}/{i1} {i2}/{i2}/{i2}\n")

    size_mb = os.path.getsize(obj_path) / (1024 * 1024)
    print(f"Saved {obj_path} ({size_mb:.2f} MB)")


if __name__ == "__main__":
    copy_logo()
    convert_horse()
