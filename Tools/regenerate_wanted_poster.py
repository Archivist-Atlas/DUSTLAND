import os
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = r"c:\Users\cyrha\Desktop\Jeux_Android\DUSTLAND"
OBJ_PATH = os.path.join(ROOT, "Assets", "_Project", "Art", "Characters", "Boss1", "Boss1.obj")
TEX_PATH = os.path.join(ROOT, "Assets", "_Project", "Art", "Characters", "Boss1", "Boss1_Albedo.png")
OUT_PATH = os.path.join(ROOT, "Assets", "_Project", "Art", "UI", "Wanted_Boss1.png")
FONT_BOLD = r"C:\Windows\Fonts\georgiab.ttf"


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def load_obj_mesh(path):
    verts = []
    uvs = []
    faces_v = []
    faces_t = []
    with open(path, "r", encoding="utf-8") as f:
        for line in f:
            if line.startswith("v "):
                verts.append([float(x) for x in line.split()[1:4]])
            elif line.startswith("vt "):
                uvs.append([float(x) for x in line.split()[1:3]])
            elif line.startswith("f "):
                parts = line.split()[1:]
                fv = []
                ft = []
                for p in parts:
                    tok = p.split("/")
                    fv.append(int(tok[0]) - 1)
                    ft.append(int(tok[1]) - 1 if len(tok) > 1 and tok[1] else 0)
                for i in range(1, len(fv) - 1):
                    faces_v.append([fv[0], fv[i], fv[i + 1]])
                    faces_t.append([ft[0], ft[i], ft[i + 1]])
    return (
        np.array(verts, dtype=np.float32),
        np.array(uvs, dtype=np.float32),
        np.array(faces_v, dtype=np.int32),
        np.array(faces_t, dtype=np.int32),
    )


def relax_arms_natural_pose(v):
    """Drop T-pose arms smoothly down along the torso so the Wanted portrait looks 100% natural."""
    pos = v.copy()
    # Normalize height to [0..1] just like shader
    y_min, y_max = float(pos[:, 1].min()), float(pos[:, 1].max())
    h = max(1e-5, y_max - y_min)
    yn = (pos[:, 1] - y_min) / h
    cx = float((pos[:, 0].min() + pos[:, 0].max()) * 0.5)
    xn = (pos[:, 0] - cx) / h

    arm_y_mask = smoothstep(0.42, 0.56, yn) * (1.0 - smoothstep(0.81, 0.90, yn))

    # Left arm (xn < -0.09): rotate closely around left shoulder down along torso
    l_w = smoothstep(-0.09, -0.18, xn) * arm_y_mask
    l_idx = l_w > 0.001
    if np.any(l_idx):
        sh = np.array([cx - 0.11 * h, y_min + 0.77 * h, 0.0], dtype=np.float32)
        rel = pos[l_idx] - sh
        ang = 1.46 * l_w[l_idx]  # drop -X arm tightly along ribs
        c, s = np.cos(ang), np.sin(ang)
        rx = rel[:, 0] * c - rel[:, 1] * s
        ry = rel[:, 0] * s + rel[:, 1] * c
        pos[l_idx, 0] = sh[0] + rx * 0.85
        pos[l_idx, 1] = sh[1] + ry

    # Right arm (xn > +0.09): rotate closely around right shoulder down along torso
    r_w = smoothstep(0.09, 0.18, xn) * arm_y_mask
    r_idx = r_w > 0.001
    if np.any(r_idx):
        sh = np.array([cx + 0.11 * h, y_min + 0.77 * h, 0.0], dtype=np.float32)
        rel = pos[r_idx] - sh
        ang = -1.46 * r_w[r_idx]  # drop +X arm tightly along ribs
        c, s = np.cos(ang), np.sin(ang)
        rx = rel[:, 0] * c - rel[:, 1] * s
        ry = rel[:, 0] * s + rel[:, 1] * c
        pos[r_idx, 0] = sh[0] + rx * 0.85
        pos[r_idx, 1] = sh[1] + ry

    # Subtle natural 3/4 mugshot head/torso angle (-11 deg Y)
    yaw = math.radians(-11.0)
    cy_r, sy_r = math.cos(yaw), math.sin(yaw)
    x0 = pos[:, 0] - cx
    z0 = pos[:, 2]
    pos[:, 0] = cx + x0 * cy_r + z0 * sy_r
    pos[:, 2] = -x0 * sy_r + z0 * cy_r
    return pos


def render_boss1_solid_portrait(width=580, height=580):
    v_raw, uvs, fv, ft = load_obj_mesh(OBJ_PATH)
    v = relax_arms_natural_pose(v_raw)
    tex = np.array(Image.open(TEX_PATH).convert("RGB"), dtype=np.float32)
    th, tw, _ = tex.shape

    y_min_all, y_max_all = float(v[:, 1].min()), float(v[:, 1].max())
    h_all = y_max_all - y_min_all
    cx = float((v[:, 0].min() + v[:, 0].max()) * 0.5)

    # Classic outlaw mugshot framing: cowboy hat + face + collar + upper lapels
    crop_top = y_max_all + 0.03 * h_all
    crop_bot = y_max_all - 0.28 * h_all
    cy = 0.5 * (crop_top + crop_bot)
    span = crop_top - crop_bot

    # Project all vertices to screen space
    sx = ((v[:, 0] - cx) / span + 0.5) * (width - 1)
    sy = (0.5 - (v[:, 1] - cy) / span) * (height - 1)
    sz = v[:, 2]

    # Pre-filter triangles within portrait Y window
    tri_v = v[fv]  # (N, 3, 3)
    in_view = (tri_v[:, :, 1].max(axis=1) >= crop_bot - 0.05 * h_all)
    fv = fv[in_view]
    ft = ft[in_view]
    tri_v = tri_v[in_view]

    # Compute face normals & directional Western key light
    e1 = tri_v[:, 1] - tri_v[:, 0]
    e2 = tri_v[:, 2] - tri_v[:, 0]
    normals = np.cross(e1, e2)
    nlen = np.linalg.norm(normals, axis=1, keepdims=True)
    normals = normals / np.maximum(nlen, 1e-6)

    light_dir = np.array([0.28, 0.38, 0.88], dtype=np.float32)
    light_dir /= np.linalg.norm(light_dir)
    ndotl = np.clip(np.abs(np.sum(normals * light_dir[None, :], axis=1)), 0.0, 1.0)
    shade = 0.62 + 0.45 * ndotl

    # Z-buffer + RGB framebuffer
    zbuf = np.full((height, width), -1e9, dtype=np.float32)
    fbuf = np.full((height, width, 3), [208.0, 178.0, 132.0], dtype=np.float32)
    hitmask = np.zeros((height, width), dtype=np.bool_)

    # Rasterize every visible triangle cleanly (solid, zero holes!)
    for idx in range(len(fv)):
        i0, i1, i2 = fv[idx]
        x0, y0, z0 = sx[i0], sy[i0], sz[i0]
        x1, y1, z1 = sx[i1], sy[i1], sz[i1]
        x2, y2, z2 = sx[i2], sy[i2], sz[i2]

        min_x = max(0, int(math.floor(min(x0, x1, x2))))
        max_x = min(width - 1, int(math.ceil(max(x0, x1, x2))))
        min_y = max(0, int(math.floor(min(y0, y1, y2))))
        max_y = min(height - 1, int(math.ceil(max(y0, y1, y2))))
        if min_x > max_x or min_y > max_y:
            continue

        denom = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2)
        if abs(denom) < 1e-5:
            continue
        inv_d = 1.0 / denom

        xs = np.arange(min_x, max_x + 1, dtype=np.float32)[None, :]
        ys = np.arange(min_y, max_y + 1, dtype=np.float32)[:, None]

        w0 = ((y1 - y2) * (xs - x2) + (x2 - x1) * (ys - y2)) * inv_d
        w1 = ((y2 - y0) * (xs - x2) + (x0 - x2) * (ys - y2)) * inv_d
        w2 = 1.0 - w0 - w1

        inside = (w0 >= -0.001) & (w1 >= -0.001) & (w2 >= -0.001)
        if not np.any(inside):
            continue

        z_interp = w0 * z0 + w1 * z1 + w2 * z2
        sub_z = zbuf[min_y:max_y + 1, min_x:max_x + 1]
        closer = inside & (z_interp > sub_z)
        if not np.any(closer):
            continue

        sub_z[closer] = z_interp[closer]
        hitmask[min_y:max_y + 1, min_x:max_x + 1][closer] = True

        t0, t1, t2 = uvs[ft[idx, 0]], uvs[ft[idx, 1]], uvs[ft[idx, 2]]
        u_interp = w0[closer] * t0[0] + w1[closer] * t1[0] + w2[closer] * t2[0]
        v_interp = w0[closer] * t0[1] + w1[closer] * t1[1] + w2[closer] * t2[1]
        ux = np.clip((u_interp % 1.0) * (tw - 1), 0, tw - 1).astype(np.int32)
        vy = np.clip((1.0 - (v_interp % 1.0)) * (th - 1), 0, th - 1).astype(np.int32)

        col = tex[vy, ux] * shade[idx]
        fbuf[min_y:max_y + 1, min_x:max_x + 1][closer] = col

    # Convert to authentic rich Western sepia daguerreotype with gentle warm contrast
    lum = fbuf[..., 0] * 0.299 + fbuf[..., 1] * 0.587 + fbuf[..., 2] * 0.114
    lum = np.clip((lum - 95.0) * 1.10 + 115.0, 26, 245)
    sepia = np.stack([
        np.clip(lum * 1.07 + 14.0, 0, 255),
        np.clip(lum * 0.88 + 6.0, 0, 255),
        np.clip(lum * 0.62, 0, 255),
    ], axis=-1)

    # Subtle vintage oval backdrop vignette
    yy, xx = np.mgrid[0:height, 0:width].astype(np.float32)
    nx = (xx / width - 0.5) * 2.0
    ny = (yy / height - 0.5) * 2.0
    bg_vig = np.clip(1.0 - (nx * nx * 0.28 + ny * ny * 0.28), 0.62, 1.0)
    bg = np.stack([214.0 * bg_vig, 184.0 * bg_vig, 136.0 * bg_vig], axis=-1)

    out = np.where(hitmask[..., None], sepia, bg)
    # Soft bottom fade into parchment so chest edge blends naturally
    bot_fade = np.clip((height - yy) / 55.0, 0.0, 1.0)[..., None]
    out = out * bot_fade + bg * (1.0 - bot_fade)

    img = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), mode="RGB")
    img = img.filter(ImageFilter.SMOOTH_MORE)
    return img


def generate_wanted_poster():
    w, h = 1024, 1400
    rng = np.random.default_rng(1882)

    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = (xx / w - 0.5) * 2.0
    ny = (yy / h - 0.5) * 2.0
    vig = np.clip(1.0 - (nx * nx * 0.26 + ny * ny * 0.26), 0.52, 1.0)
    grain = rng.normal(0.0, 7.2, (h, w)).astype(np.float32)

    r = np.clip((222.0 * vig) + grain, 0, 255)
    g = np.clip((191.0 * vig) + grain * 0.9, 0, 255)
    b = np.clip((142.0 * vig) + grain * 0.7, 0, 255)
    poster = Image.fromarray(np.stack([r, g, b], axis=-1).astype(np.uint8), mode="RGB")
    draw = ImageDraw.Draw(poster)

    ink = (42, 24, 14)
    ink_red = (128, 32, 18)

    draw.rectangle([38, 38, w - 38, h - 38], outline=ink, width=10)
    draw.rectangle([58, 58, w - 58, h - 58], outline=ink, width=4)
    for cx, cy in [(74, 74), (w - 74, 74), (74, h - 74), (w - 74, h - 74)]:
        draw.ellipse([cx - 12, cy - 12, cx + 12, cy + 12], fill=(54, 42, 34), outline=ink, width=2)

    def load_font(sz):
        return ImageFont.truetype(FONT_BOLD, sz) if os.path.isfile(FONT_BOLD) else ImageFont.load_default()

    def center_text(y, text, sz, col):
        fnt = load_font(sz)
        bbox = draw.textbbox((0, 0), text, font=fnt)
        draw.text(((w - (bbox[2] - bbox[0])) // 2, y), text, font=fnt, fill=col)

    center_text(92, "WANTED", 136, ink)
    draw.line([(120, 248), (w - 120, 248)], fill=ink, width=6)
    center_text(264, "DEAD OR ALIVE", 48, ink_red)

    portrait = render_boss1_solid_portrait(580, 580)
    px0, py0 = (w - 580) // 2, 340
    poster.paste(portrait, (px0, py0))
    draw.rectangle([px0 - 6, py0 - 6, px0 + 586, py0 + 586], outline=ink, width=7)

    center_text(952, "BLACK JACK", 66, ink)
    draw.line([(160, 1038), (w - 160, 1038)], fill=ink, width=5)
    center_text(1060, "REWARD", 44, ink)
    center_text(1118, "$500", 142, ink_red)
    center_text(1278, "DUSTLAND SHERIFF'S OFFICE", 28, ink)

    poster.save(OUT_PATH)
    print(f"Saved crisp natural Wanted poster -> {OUT_PATH}")


if __name__ == "__main__":
    generate_wanted_poster()
