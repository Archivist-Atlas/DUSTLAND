"""
Prepares Phase 2 / Level 1 assets for DUSTLAND:
1. Converts boss1.glb, enemy_1.glb, enemy_2.glb into mobile-ready OBJ + PBR Albedo PNGs.
2. Renders a high-resolution aged Western WANTED poster ($500 bounty) featuring a
   real sepia portrait rasterized directly from boss1's 3D bust + Albedo texture.
3. Synthesizes crisp Western WAV sound effects:
   - SFX_CowboyStep_1.wav / SFX_CowboyStep_2.wav (boot crunch + subtle spur jingle)
   - SFX_WantedTap.wav (gloved hand tapping wooden Wanted poster)
   - SFX_RevolverShot.wav (punchy revolver crack + desert echo)
"""
import math
import os
import sys
import wave
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "Tools"))
from import_western_glbs import convert_glb

CHAR_ROOT = os.path.join(ROOT, "Assets", "_Project", "Art", "Characters")
UI_ROOT = os.path.join(ROOT, "Assets", "_Project", "Art", "UI")
SFX_ROOT = os.path.join(ROOT, "Assets", "_Project", "Audio", "SFX")
FONT_BOLD = os.path.join(ROOT, "Assets", "_Project", "Fonts", "WesternSerifBold.ttf")

os.makedirs(SFX_ROOT, exist_ok=True)
os.makedirs(UI_ROOT, exist_ok=True)


def convert_characters():
    jobs = [
        (os.path.join(ROOT, "datas", "personnages", "boss1.glb"), os.path.join(CHAR_ROOT, "Boss1"), "Boss1", 115, 1024),
        (os.path.join(ROOT, "datas", "personnages", "enemy_1.glb"), os.path.join(CHAR_ROOT, "Enemy1"), "Enemy1", 105, 1024),
        (os.path.join(ROOT, "datas", "personnages", "enemy_2.glb"), os.path.join(CHAR_ROOT, "Enemy2"), "Enemy2", 105, 1024),
    ]
    for glb_path, out_dir, name, grid, tex_sz in jobs:
        if os.path.isfile(glb_path):
            convert_glb(glb_path, out_dir, name, target_grid_divisions=grid, max_tex_size=tex_sz)
        else:
            print("MISSING:", glb_path)


def render_boss1_portrait(width=580, height=580) -> Image.Image:
    """Projects Boss1's 3D bust (upper 44% of model) with its real Albedo texture into a crisp sepia Wanted portrait."""
    obj_path = os.path.join(CHAR_ROOT, "Boss1", "Boss1.obj")
    tex_path = os.path.join(CHAR_ROOT, "Boss1", "Boss1_Albedo.png")
    if not (os.path.isfile(obj_path) and os.path.isfile(tex_path)):
        return Image.new("RGB", (width, height), (195, 168, 128))

    verts = []
    uvs = []
    with open(obj_path, "r", encoding="utf-8") as f:
        for line in f:
            if line.startswith("v "):
                verts.append([float(x) for x in line.split()[1:4]])
            elif line.startswith("vt "):
                uvs.append([float(x) for x in line.split()[1:3]])

    v = np.array(verts, dtype=np.float32)
    t = np.array(uvs, dtype=np.float32)
    tex = np.array(Image.open(tex_path).convert("RGB"), dtype=np.float32)
    th, tw, _ = tex.shape

    # Tight close-up mugshot: hat + face + upper collar ONLY (clips T-pose arms out cleanly!)
    y_max = float(v[:, 1].max())
    y_min = y_max - 0.30
    cx = float((v[:, 0].min() + v[:, 0].max()) * 0.5)
    mask = (v[:, 1] >= y_min) & (np.abs(v[:, 0] - cx) <= 0.19)
    vb = v[mask]
    tb = t[mask]

    cy = float((y_min + y_max) * 0.5)
    span = float(y_max - y_min) * 1.12

    px = np.clip(((vb[:, 0] - cx) / span + 0.5) * (width - 1), 0, width - 1).astype(np.int32)
    py = np.clip((0.5 - (vb[:, 1] - cy) / span) * (height - 1), 0, height - 1).astype(np.int32)
    pz = vb[:, 2]

    # Sample albedo texture (OBJ V=1 is top)
    u_px = np.clip((tb[:, 0] % 1.0) * (tw - 1), 0, tw - 1).astype(np.int32)
    v_px = np.clip((1.0 - (tb[:, 1] % 1.0)) * (th - 1), 0, th - 1).astype(np.int32)
    colors = tex[v_px, u_px]

    # Painter's sort back-to-front (+Z front)
    order = np.argsort(pz)
    px, py, colors = px[order], py[order], colors[order]

    canvas = np.full((height, width, 3), [212, 184, 140], dtype=np.float32)
    z_hit = np.zeros((height, width), dtype=np.uint8)
    # Splat 3x3 kernels so point projection forms a solid crisp portrait
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            yy = np.clip(py + dy, 0, height - 1)
            xx = np.clip(px + dx, 0, width - 1)
            canvas[yy, xx] = colors
            z_hit[yy, xx] = 1

    # Convert to authentic warm sepia woodcut/daguerreotype look
    lum = canvas[..., 0] * 0.299 + canvas[..., 1] * 0.587 + canvas[..., 2] * 0.114
    # Boost contrast slightly for poster readability
    lum = np.clip((lum - 115.0) * 1.28 + 120.0, 0, 255)
    sepia = np.stack([
        np.clip(lum * 1.06 + 14, 0, 255),
        np.clip(lum * 0.88 + 6, 0, 255),
        np.clip(lum * 0.64, 0, 255),
    ], axis=-1)

    # Blend background softly to parchment
    bg = np.array([208, 178, 132], dtype=np.float32)
    out = np.where(z_hit[..., None] > 0, sepia, bg)
    img = Image.fromarray(out.astype(np.uint8), mode="RGB").filter(ImageFilter.SMOOTH)
    return img


def generate_wanted_poster():
    print("\nGenerating Wanted_Boss1.png ($500 bounty)...")
    w, h = 1024, 1400
    rng = np.random.default_rng(1882)

    # Aged Western parchment background with organic vignette & paper grain
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = (xx / w - 0.5) * 2.0
    ny = (yy / h - 0.5) * 2.0
    vig = np.clip(1.0 - (nx * nx * 0.26 + ny * ny * 0.26), 0.52, 1.0)
    grain = rng.normal(0.0, 7.5, (h, w)).astype(np.float32)

    r = np.clip((222.0 * vig) + grain, 0, 255)
    g = np.clip((191.0 * vig) + grain * 0.9, 0, 255)
    b = np.clip((142.0 * vig) + grain * 0.7, 0, 255)
    poster = Image.fromarray(np.stack([r, g, b], axis=-1).astype(np.uint8), mode="RGB")
    draw = ImageDraw.Draw(poster)

    ink = (42, 24, 14)
    ink_red = (128, 32, 18)

    # Ornate double Western poster border
    draw.rectangle([38, 38, w - 38, h - 38], outline=ink, width=10)
    draw.rectangle([58, 58, w - 58, h - 58], outline=ink, width=4)

    # Corner nails
    for cx, cy in [(74, 74), (w - 74, 74), (74, h - 74), (w - 74, h - 74)]:
        draw.ellipse([cx - 12, cy - 12, cx + 12, cy + 12], fill=(54, 42, 34), outline=ink, width=2)

    def load_font(sz):
        if os.path.isfile(FONT_BOLD):
            return ImageFont.truetype(FONT_BOLD, sz)
        return ImageFont.load_default()

    def center_text(y, text, sz, col):
        fnt = load_font(sz)
        bbox = draw.textbbox((0, 0), text, font=fnt)
        tw = bbox[2] - bbox[0]
        draw.text(((w - tw) // 2, y), text, font=fnt, fill=col)

    center_text(92, "WANTED", 136, ink)
    draw.line([(120, 248), (w - 120, 248)], fill=ink, width=6)
    center_text(264, "DEAD OR ALIVE", 48, ink_red)

    # Paste Boss1 sepia portrait centered inside framed box
    portrait = render_boss1_portrait(580, 580)
    px0, py0 = (w - 580) // 2, 340
    poster.paste(portrait, (px0, py0))
    draw.rectangle([px0 - 6, py0 - 6, px0 + 586, py0 + 586], outline=ink, width=7)

    center_text(952, "BLACK JACK", 66, ink)
    draw.line([(160, 1038), (w - 160, 1038)], fill=ink, width=5)
    center_text(1060, "REWARD", 44, ink)
    center_text(1118, "$500", 142, ink_red)
    center_text(1278, "DUSTLAND SHERIFF'S OFFICE", 28, ink)

    out_path = os.path.join(UI_ROOT, "Wanted_Boss1.png")
    poster.save(out_path)
    print(f"Saved {out_path} ({w}x{h})")


def write_wav(path, samples, sample_rate=44100):
    samples = np.clip(samples, -1.0, 1.0)
    pcm = (samples * 32767.0).astype(np.int16)
    with wave.open(path, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sample_rate)
        wf.writeframes(pcm.tobytes())
    print(f"Saved {os.path.basename(path)} ({len(samples)/sample_rate:.2f}s)")


def generate_sfx():
    print("\nSynthesizing Level 1 Western SFX...")
    sr = 44100
    rng = np.random.default_rng(777)

    # 1. Cowboy boot footsteps (2 subtle variations: leather heel thud + dirt crunch + metallic spur jingle)
    for idx, pitch_mul in enumerate((1.0, 0.92), start=1):
        dur = 0.28
        n = int(sr * dur)
        t = np.linspace(0, dur, n, dtype=np.float32)
        # Low boot heel thump
        thump = np.sin(2.0 * np.pi * (88.0 * pitch_mul * np.exp(-t * 14.0)) * t) * np.exp(-t * 24.0) * 0.72
        # Dusty gravel crunch (band-shaped noise)
        noise = rng.normal(0.0, 1.0, n).astype(np.float32)
        crunch = (noise - np.roll(noise, 2)) * np.exp(-((t - 0.045) / 0.045) ** 2) * 0.28
        # Subtle Western metallic spur clink trailing the step
        spur_t = np.maximum(0.0, t - 0.07)
        spur = (
            np.sin(2.0 * np.pi * 4350.0 * pitch_mul * spur_t)
            + 0.65 * np.sin(2.0 * np.pi * 6120.0 * pitch_mul * spur_t)
        ) * np.exp(-spur_t * 32.0) * (t > 0.07) * 0.14
        write_wav(os.path.join(SFX_ROOT, f"SFX_CowboyStep_{idx}.wav"), thump + crunch + spur, sr)

    # 2. Hand tapping wooden Wanted poster (crisp double-layer wood/paper knock)
    dur = 0.16
    n = int(sr * dur)
    t = np.linspace(0, dur, n, dtype=np.float32)
    wood_body = np.sin(2.0 * np.pi * (215.0 * np.exp(-t * 18.0)) * t) * np.exp(-t * 36.0) * 0.75
    paper_slap = rng.normal(0.0, 1.0, n).astype(np.float32) * np.exp(-t * 65.0) * 0.35
    write_wav(os.path.join(SFX_ROOT, "SFX_WantedTap.wav"), wood_body + paper_slap, sr)

    # 3. Punchy Western Revolver gunshot with canyon echo
    dur = 0.85
    n = int(sr * dur)
    t = np.linspace(0, dur, n, dtype=np.float32)
    crack = rng.normal(0.0, 1.0, n).astype(np.float32) * np.exp(-t * 22.0) * 0.85
    boom = np.sin(2.0 * np.pi * (140.0 * np.exp(-t * 12.0)) * t) * np.exp(-t * 15.0) * 0.75
    echo = np.roll(crack, int(sr * 0.16)) * 0.22 * (t > 0.16)
    write_wav(os.path.join(SFX_ROOT, "SFX_RevolverShot.wav"), crack + boom + echo, sr)


if __name__ == "__main__":
    convert_characters()
    generate_wanted_poster()
    generate_sfx()
    print("\nAll Level 1 assets generated successfully!")
