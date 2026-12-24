"""
Generates tileable high-resolution PBR Western environment textures,
foliage/tumbleweed alpha cards, volumetric cloud wisps, and cinematic Western UI sprites
for the DUSTLAND Unity 6 URP project.
"""
import math
import os
import random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TEX_DIR = os.path.join(ROOT, "Assets", "_Project", "Art", "Textures")
UI_DIR = os.path.join(ROOT, "Assets", "_Project", "Art", "UI")
os.makedirs(TEX_DIR, exist_ok=True)
os.makedirs(UI_DIR, exist_ok=True)


def tileable_noise(size: int, freq: int, seed: int = 0) -> np.ndarray:
    """Periodic 2D smooth value noise in [0, 1]."""
    rng = np.random.default_rng(seed)
    grid = rng.random((freq, freq), dtype=np.float32)

    y = np.linspace(0, freq, size, endpoint=False, dtype=np.float32)
    x = np.linspace(0, freq, size, endpoint=False, dtype=np.float32)
    xi = np.floor(x).astype(np.int32)
    yi = np.floor(y).astype(np.int32)
    xf = x - xi
    yf = y - yi
    # Quintic smoothstep
    u = xf * xf * xf * (xf * (xf * 6 - 15) + 10)
    v = yf * yf * yf * (yf * (yf * 6 - 15) + 10)

    x0 = xi % freq
    x1 = (xi + 1) % freq
    y0 = yi % freq
    y1 = (yi + 1) % freq

    c00 = grid[np.ix_(y0, x0)]
    c10 = grid[np.ix_(y0, x1)]
    c01 = grid[np.ix_(y1, x0)]
    c11 = grid[np.ix_(y1, x1)]

    nx0 = c00 * (1.0 - u[None, :]) + c10 * u[None, :]
    nx1 = c01 * (1.0 - u[None, :]) + c11 * u[None, :]
    return nx0 * (1.0 - v[:, None]) + nx1 * v[:, None]


def fbm_tileable(size: int, base_freq: int, octaves: int, persistence: float = 0.5, seed: int = 42) -> np.ndarray:
    total = np.zeros((size, size), dtype=np.float32)
    amp = 1.0
    max_amp = 0.0
    freq = base_freq
    for i in range(octaves):
        total += tileable_noise(size, freq, seed + i * 131) * amp
        max_amp += amp
        amp *= persistence
        freq *= 2
    return total / max_amp


def height_to_normal(height: np.ndarray, strength: float = 3.0) -> Image.Image:
    """Converts a tileable [0,1] heightmap to a tangent-space RGB normal map."""
    dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * strength
    dy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * strength
    nx = -dx
    ny = -dy
    nz = np.ones_like(height, dtype=np.float32)
    length = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    nx /= length
    ny /= length
    nz /= length
    rgb = np.stack([(nx * 0.5 + 0.5), (ny * 0.5 + 0.5), (nz * 0.5 + 0.5)], axis=-1)
    rgb_u8 = np.clip(rgb * 255.0, 0, 255).astype(np.uint8)
    return Image.fromarray(rgb_u8, mode="RGB")


def generate_desert_sand():
    print("Generating DesertSand PBR...")
    size = 1024
    base = fbm_tileable(size, 4, 6, 0.55, seed=101)
    fine = fbm_tileable(size, 32, 4, 0.6, seed=202)

    # Wind-blown sand ripples
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    warp = fbm_tileable(size, 4, 3, 0.5, seed=303) * 18.0
    ripples = 0.5 + 0.5 * np.sin((yy * 2.0 * math.pi / size) * 28.0 + warp)
    ripples = ripples ** 1.4

    # Scattered small pebbles
    rng = np.random.default_rng(404)
    pebbles = np.zeros((size, size), dtype=np.float32)
    for _ in range(900):
        px = int(rng.integers(0, size))
        py = int(rng.integers(0, size))
        pr = int(rng.integers(2, 6))
        y_idx = (np.arange(-pr, pr + 1) + py) % size
        x_idx = (np.arange(-pr, pr + 1) + px) % size
        gy, gx = np.meshgrid(np.arange(-pr, pr + 1), np.arange(-pr, pr + 1), indexing="ij")
        dist = np.sqrt(gx * gx + gy * gy) / max(pr, 1)
        bump = np.clip(1.0 - dist, 0.0, 1.0) * rng.uniform(0.25, 0.65)
        pebbles[np.ix_(y_idx, x_idx)] = np.maximum(pebbles[np.ix_(y_idx, x_idx)], bump)

    height = np.clip(base * 0.45 + ripples * 0.25 + fine * 0.20 + pebbles * 0.30, 0.0, 1.0)

    # Warm dusty Western ochre-sand palette matching exemple_decor.jpg
    c_dark = np.array([138, 97, 62], dtype=np.float32)
    c_mid = np.array([186, 141, 96], dtype=np.float32)
    c_light = np.array([218, 178, 130], dtype=np.float32)
    c_pebble = np.array([118, 88, 66], dtype=np.float32)

    t = np.clip(base * 0.65 + fine * 0.35, 0.0, 1.0)
    col = np.where(
        t[..., None] < 0.5,
        c_dark * (1.0 - t[..., None] * 2.0) + c_mid * (t[..., None] * 2.0),
        c_mid * (1.0 - (t[..., None] - 0.5) * 2.0) + c_light * ((t[..., None] - 0.5) * 2.0),
    )
    # Darken ripple troughs slightly and tint pebbles
    col *= (0.90 + 0.14 * ripples[..., None])
    col = col * (1.0 - pebbles[..., None] * 0.55) + c_pebble * (pebbles[..., None] * 0.55)

    albedo = Image.fromarray(np.clip(col, 0, 255).astype(np.uint8), mode="RGB")
    normal = height_to_normal(height, strength=4.5)
    albedo.save(os.path.join(TEX_DIR, "DesertSand_Albedo.png"))
    normal.save(os.path.join(TEX_DIR, "DesertSand_Normal.png"))


def generate_desert_trail():
    print("Generating authentic Western dusty dirt path PBR (no tire tracks)...")
    size = 1024
    broad = fbm_tileable(size, 4, 6, 0.55, seed=505)
    medium = fbm_tileable(size, 12, 5, 0.58, seed=606)
    fine = fbm_tileable(size, 32, 4, 0.62, seed=707)

    # Organic wind-swept dust drift and subtle horse-trodden packed dirt patches (zero parallel grooves)
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    warp = fbm_tileable(size, 4, 3, 0.5, seed=719) * 14.0
    soft_drift = 0.5 + 0.5 * np.sin((yy * 2.0 * math.pi / size) * 10.0 + warp)

    # Scattered small natural stones & grit along the dusty dirt
    rng = np.random.default_rng(733)
    grit = np.zeros((size, size), dtype=np.float32)
    for _ in range(1100):
        px = int(rng.integers(0, size))
        py = int(rng.integers(0, size))
        pr = int(rng.integers(2, 5))
        y_idx = (np.arange(-pr, pr + 1) + py) % size
        x_idx = (np.arange(-pr, pr + 1) + px) % size
        gy, gx = np.meshgrid(np.arange(-pr, pr + 1), np.arange(-pr, pr + 1), indexing="ij")
        dist = np.sqrt(gx * gx + gy * gy) / max(pr, 1)
        bump = np.clip(1.0 - dist, 0.0, 1.0) * rng.uniform(0.20, 0.55)
        grit[np.ix_(y_idx, x_idx)] = np.maximum(grit[np.ix_(y_idx, x_idx)], bump)

    height = np.clip(broad * 0.42 + medium * 0.24 + soft_drift * 0.10 + fine * 0.14 + grit * 0.24, 0.0, 1.0)

    c_packed = np.array([152, 108, 69], dtype=np.float32)
    c_dust = np.array([188, 142, 95], dtype=np.float32)
    c_sunlit = np.array([216, 174, 124], dtype=np.float32)
    c_stone = np.array([122, 90, 66], dtype=np.float32)

    t = np.clip(broad * 0.6 + medium * 0.4, 0.0, 1.0)
    col = np.where(
        t[..., None] < 0.5,
        c_packed * (1.0 - t[..., None] * 2.0) + c_dust * (t[..., None] * 2.0),
        c_dust * (1.0 - (t[..., None] - 0.5) * 2.0) + c_sunlit * ((t[..., None] - 0.5) * 2.0),
    )
    col *= (0.93 + 0.12 * fine[..., None])
    col = col * (1.0 - grit[..., None] * 0.48) + c_stone * (grit[..., None] * 0.48)

    albedo = Image.fromarray(np.clip(col, 0, 255).astype(np.uint8), mode="RGB")
    normal = height_to_normal(height, strength=3.8)
    albedo.save(os.path.join(TEX_DIR, "DesertTrail_Albedo.png"))
    normal.save(os.path.join(TEX_DIR, "DesertTrail_Normal.png"))


def generate_western_rock():
    print("Generating WesternRock PBR...")
    size = 1024
    broad = fbm_tileable(size, 4, 6, 0.55, seed=808)
    cracks = fbm_tileable(size, 16, 4, 0.62, seed=909)

    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    # Stratified sedimentary sandstone bands with subtle wave distortion
    strata_coord = (yy / size) * 14.0 + broad * 2.4
    strata = 0.5 + 0.5 * np.sin(strata_coord * 2.0 * math.pi)
    strata_fine = 0.5 + 0.5 * np.sin(strata_coord * 7.0 * math.pi + cracks * 2.0)

    # Sharp crevice lines
    crevice = np.abs(cracks - 0.5) * 2.0
    crevice = np.clip(crevice ** 0.55, 0.0, 1.0)

    height = np.clip(broad * 0.40 + strata * 0.25 + strata_fine * 0.12 + crevice * 0.23, 0.0, 1.0)

    # Ocre, terracotta, burnt sienna, dark brown rock palette
    c_shadow = np.array([82, 48, 34], dtype=np.float32)
    c_rust = np.array([154, 86, 54], dtype=np.float32)
    c_ochre = np.array([196, 134, 84], dtype=np.float32)
    c_tan = np.array([214, 164, 114], dtype=np.float32)

    col = c_rust * (1.0 - strata[..., None]) + c_ochre * strata[..., None]
    col = col * (0.72 + 0.35 * strata_fine[..., None])
    col = col * (0.55 + 0.45 * crevice[..., None])
    col = col * (1.0 - (1.0 - broad[..., None]) * 0.25) + c_tan * (broad[..., None] * 0.18)
    col = np.where(crevice[..., None] < 0.18, c_shadow, col)

    albedo = Image.fromarray(np.clip(col, 0, 255).astype(np.uint8), mode="RGB")
    normal = height_to_normal(height, strength=6.5)
    albedo.save(os.path.join(TEX_DIR, "WesternRock_Albedo.png"))
    normal.save(os.path.join(TEX_DIR, "WesternRock_Normal.png"))


def generate_sagebrush():
    print("Generating Sagebrush alpha texture...")
    size = 512
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    rng = random.Random(1234)

    cx, base_y = size // 2, size - 24

    def draw_branch(x, y, angle, length, width, depth):
        if depth <= 0 or length < 8:
            return
        nx = x + math.cos(angle) * length
        ny = y - math.sin(angle) * length
        # Dry woody desert tones
        r = int(122 + depth * 8 + rng.randint(-12, 12))
        g = int(102 + depth * 7 + rng.randint(-10, 10))
        b = int(72 + depth * 5 + rng.randint(-8, 8))
        draw.line([(x, y), (nx, ny)], fill=(r, g, b, 255), width=max(1, int(width)))

        # Dry dusty sage tufts along upper twigs
        if depth <= 3:
            for _ in range(rng.randint(3, 7)):
                t = rng.uniform(0.25, 1.0)
                lx = x + (nx - x) * t + rng.uniform(-10, 10)
                ly = y + (ny - y) * t + rng.uniform(-10, 10)
                lr = rng.uniform(4, 10)
                lr_c = int(146 + rng.randint(-18, 22))
                lg_c = int(130 + rng.randint(-16, 20))
                lb_c = int(86 + rng.randint(-12, 16))
                draw.ellipse([lx - lr, ly - lr * 0.65, lx + lr, ly + lr * 0.65], fill=(lr_c, lg_c, lb_c, 235))

        n_sub = rng.randint(2, 3)
        for _ in range(n_sub):
            da = rng.uniform(-0.58, 0.58)
            draw_branch(nx, ny, angle + da, length * rng.uniform(0.62, 0.82), width * 0.68, depth - 1)

    for _ in range(11):
        start_x = cx + rng.uniform(-55, 55)
        ang = math.pi * 0.5 + rng.uniform(-0.75, 0.75)
        draw_branch(start_x, base_y, ang, rng.uniform(95, 138), rng.uniform(5.5, 8.5), 5)

    img = img.filter(ImageFilter.GaussianBlur(radius=0.5))
    img.save(os.path.join(TEX_DIR, "Sagebrush_Alpha.png"))


def generate_tumbleweed():
    print("Generating Tumbleweed alpha texture...")
    size = 512
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    rng = random.Random(5678)
    cx, cy = size * 0.5, size * 0.5

    # Draw dense tangled curved/jagged dried brushwood twigs inside a circular silhouette
    for _ in range(210):
        ang = rng.uniform(0, math.tau)
        r0 = rng.uniform(6, 55)
        r1 = rng.uniform(140, 236)
        x = cx + math.cos(ang) * r0
        y = cy + math.sin(ang) * r0
        segs = rng.randint(5, 9)
        cur_ang = ang + rng.uniform(-0.4, 0.4)
        step = (r1 - r0) / segs
        w = rng.uniform(2.0, 5.2)
        for s in range(segs):
            cur_ang += rng.uniform(-0.55, 0.55)
            nx = x + math.cos(cur_ang) * step
            ny = y + math.sin(cur_ang) * step
            # Keep inside circle with frayed outer tips
            dist = math.hypot(nx - cx, ny - cy)
            if dist > 246:
                break
            shade = rng.uniform(0.75, 1.15)
            col = (
                int(min(255, 152 * shade)),
                int(min(255, 118 * shade)),
                int(min(255, 74 * shade)),
                245,
            )
            draw.line([(x, y), (nx, ny)], fill=col, width=max(1, int(w * (1.0 - s / (segs * 1.25)))))
            # Tiny side thorns/twigs
            if rng.random() < 0.65:
                ta = cur_ang + rng.choice([-1, 1]) * rng.uniform(0.5, 1.1)
                tl = rng.uniform(12, 34)
                draw.line(
                    [(nx, ny), (nx + math.cos(ta) * tl, ny + math.sin(ta) * tl)],
                    fill=(col[0], col[1], col[2], 225),
                    width=max(1, int(w * 0.45)),
                )
            x, y = nx, ny

    img = img.filter(ImageFilter.GaussianBlur(radius=0.4))
    img.save(os.path.join(TEX_DIR, "Tumbleweed_Alpha.png"))


def generate_cloud_wisp():
    print("Generating CloudWisp texture...")
    w, h = 1024, 512
    n1 = fbm_tileable(512, 4, 5, 0.55, seed=1111)
    n1 = np.array(Image.fromarray((n1 * 255).astype(np.uint8)).resize((w, h), Image.BILINEAR), dtype=np.float32) / 255.0

    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = (xx / w - 0.5) * 2.0
    ny = (yy / h - 0.5) * 2.0
    radial = np.clip(1.0 - np.sqrt(nx * nx * 1.15 + ny * ny * 1.45), 0.0, 1.0)
    radial = radial ** 1.6

    alpha = np.clip((n1 * 1.35 - 0.25) * radial * 1.55, 0.0, 1.0)
    # Warm sunlit cloud tint (golden underside, soft cream top)
    top_t = np.clip(1.0 - (yy / h), 0.0, 1.0)
    r = 245 + 10 * top_t
    g = 212 + 28 * top_t
    b = 178 + 46 * top_t

    rgba = np.stack([r, g, b, alpha * 255.0], axis=-1)
    Image.fromarray(np.clip(rgba, 0, 255).astype(np.uint8), mode="RGBA").save(
        os.path.join(TEX_DIR, "CloudWisp_Alpha.png")
    )


def generate_dust_mote():
    print("Generating DustMote particle texture...")
    size = 256
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    d = np.sqrt(((xx / size - 0.5) * 2.0) ** 2 + ((yy / size - 0.5) * 2.0) ** 2)
    alpha = np.clip(1.0 - d, 0.0, 1.0) ** 2.2
    rgba = np.zeros((size, size, 4), dtype=np.uint8)
    rgba[..., 0] = 255
    rgba[..., 1] = 228
    rgba[..., 2] = 182
    rgba[..., 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    Image.fromarray(rgba, mode="RGBA").save(os.path.join(TEX_DIR, "DustMote_Alpha.png"))


def generate_western_ui():
    print("Generating cinematic Western UI sprites...")

    def make_frame(w, h, fill_rgba, border_rgba, inner_rgba, corner_accent=True):
        img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        draw = ImageDraw.Draw(img)

        # Subtle vertical leather/wood gradient fill
        for y in range(h):
            t = y / max(h - 1, 1)
            shade = 1.0 - 0.18 * t
            c = (
                int(fill_rgba[0] * shade),
                int(fill_rgba[1] * shade),
                int(fill_rgba[2] * shade),
                fill_rgba[3],
            )
            draw.line([(4, y), (w - 5, y)], fill=c)

        # Outer antique brass border
        draw.rectangle([2, 2, w - 3, h - 3], outline=border_rgba, width=3)
        # Inner hairline border
        draw.rectangle([8, 8, w - 9, h - 9], outline=inner_rgba, width=1)

        if corner_accent:
            # Small antique brass corner diamonds/brackets
            s = 12
            for cx, cy in [(10, 10), (w - 11, 10), (10, h - 11), (w - 11, h - 11)]:
                draw.rectangle([cx - 3, cy - 3, cx + 3, cy + 3], fill=border_rgba)
            draw.line([(2, 2), (2 + s, 2)], fill=border_rgba, width=4)
            draw.line([(2, 2), (2, 2 + s)], fill=border_rgba, width=4)
            draw.line([(w - 3 - s, 2), (w - 3, 2)], fill=border_rgba, width=4)
            draw.line([(w - 3, 2), (w - 3, 2 + s)], fill=border_rgba, width=4)
            draw.line([(2, h - 3), (2 + s, h - 3)], fill=border_rgba, width=4)
            draw.line([(2, h - 3 - s), (2, h - 3)], fill=border_rgba, width=4)
            draw.line([(w - 3 - s, h - 3), (w - 3, h - 3)], fill=border_rgba, width=4)
            draw.line([(w - 3, h - 3 - s), (w - 3, h - 3)], fill=border_rgba, width=4)

        return img

    # Normal Western Menu Button: deep charred leather + antique bronze border
    btn_norm = make_frame(512, 96, (30, 19, 13, 212), (186, 138, 72, 235), (120, 86, 46, 150))
    btn_norm.save(os.path.join(UI_DIR, "UI_ButtonNormal.png"))

    # Hover/Selected Western Button: warm sunlit amber-copper highlight
    btn_hover = make_frame(512, 96, (68, 39, 20, 235), (242, 196, 112, 255), (218, 162, 82, 210))
    btn_hover.save(os.path.join(UI_DIR, "UI_ButtonHover.png"))

    # Modal Panel Backing (Credits / Resume Code / Placeholder)
    panel = make_frame(640, 420, (22, 14, 10, 232), (196, 148, 82, 240), (132, 94, 52, 145))
    panel.save(os.path.join(UI_DIR, "UI_PanelFrame.png"))

    # Input Field Frame
    inp = make_frame(420, 72, (16, 11, 8, 235), (176, 132, 74, 220), (105, 76, 42, 120), corner_accent=False)
    inp.save(os.path.join(UI_DIR, "UI_InputField.png"))

    # Ornate Brass Horizontal Divider
    div = Image.new("RGBA", (512, 24), (0, 0, 0, 0))
    dd = ImageDraw.Draw(div)
    for x in range(16, 496):
        t = 1.0 - abs((x - 256) / 240.0)
        a = int(235 * (t ** 0.7))
        dd.line([(x, 11), (x, 12)], fill=(224, 174, 96, a))
    # Center diamond ornament
    dd.polygon([(256, 3), (266, 12), (256, 21), (246, 12)], fill=(238, 190, 108, 255))
    div.save(os.path.join(UI_DIR, "UI_BrassDivider.png"))


if __name__ == "__main__":
    generate_desert_sand()
    generate_desert_trail()
    generate_western_rock()
    generate_sagebrush()
    generate_tumbleweed()
    generate_cloud_wisp()
    generate_dust_mote()
    generate_western_ui()
    print("All Western PBR textures and UI sprites generated successfully!")
