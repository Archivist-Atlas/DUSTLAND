"""
Prepares Frontier Expansion assets for DUSTLAND Level 1:
- Watertight QEM conversion for train, animals (ane, chien_1, porc_1, porc_2),
  ranch props (niche_chien, enclos_a_cochons, wheel), and extra buildings (grande_grange, scirie, petite_cabane).
- Procedural tileable railway gravel ballast PBR textures (Albedo + Normal).
- Atmospheric distant steam-train chug + Western whistle WAV SFX.
"""
import os
import sys
import wave
import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "Tools"))
from qem_convert_assets import convert_glb_qem
from generate_western_assets import fbm_tileable, height_to_normal

ART = os.path.join(ROOT, "Assets", "_Project", "Art")
SFX = os.path.join(ROOT, "Assets", "_Project", "Audio", "SFX")
TEX = os.path.join(ART, "Textures")
os.makedirs(SFX, exist_ok=True)
os.makedirs(TEX, exist_ok=True)


def convert_expansion_models():
    jobs = [
        # Steam Train (background hero)
        (os.path.join(ROOT, "datas", "objets", "train.glb"), os.path.join(ART, "Props", "Train"), "Train", 26000, 1024),
        # Animals
        (os.path.join(ROOT, "datas", "animaux", "chevaux", "ane.glb"), os.path.join(ART, "Characters", "Animals", "Ane"), "Ane", 14000, 512),
        (os.path.join(ROOT, "datas", "animaux", "chiens", "chien_1.glb"), os.path.join(ART, "Characters", "Animals", "Chien1"), "Chien1", 12000, 512),
        (os.path.join(ROOT, "datas", "animaux", "porc", "porc_1.glb"), os.path.join(ART, "Characters", "Animals", "Porc1"), "Porc1", 10000, 512),
        (os.path.join(ROOT, "datas", "animaux", "porc", "porc_2.glb"), os.path.join(ART, "Characters", "Animals", "Porc2"), "Porc2", 10000, 512),
        # Ranch & Frontier Buildings / Props
        (os.path.join(ROOT, "datas", "objets", "niche_chien.glb"), os.path.join(ART, "Props", "Ranch", "NicheChien"), "NicheChien", 8000, 512),
        (os.path.join(ROOT, "datas", "batiments", "enclos_a_cochons.glb"), os.path.join(ART, "Props", "Ranch", "EnclosCochons"), "EnclosCochons", 20000, 512),
        (os.path.join(ROOT, "datas", "objets", "wheel.glb"), os.path.join(ART, "Props", "Ranch", "Wheel"), "Wheel", 6000, 512),
        (os.path.join(ROOT, "datas", "batiments", "grande_grange.glb"), os.path.join(ART, "Props", "Buildings", "GrandeGrange"), "GrandeGrange", 28000, 1024),
        (os.path.join(ROOT, "datas", "batiments", "scirie.glb"), os.path.join(ART, "Props", "Buildings", "Scirie"), "Scirie", 28000, 1024),
        (os.path.join(ROOT, "datas", "batiments", "petite_cabane.glb"), os.path.join(ART, "Props", "Buildings", "PetiteCabane"), "PetiteCabane", 22000, 1024),
    ]
    for glb_path, out_dir, name, tris, tex_sz in jobs:
        if os.path.isfile(glb_path):
            convert_glb_qem(glb_path, out_dir, name, target_tris=tris, max_tex_size=tex_sz)
        else:
            print("MISSING:", glb_path)


def generate_gravel_textures():
    print("\nGenerating RailwayGravel PBR...")
    size = 512
    base = fbm_tileable(size, 8, 5, 0.58, seed=901)
    grit = fbm_tileable(size, 32, 4, 0.65, seed=902)
    rng = np.random.default_rng(903)
    pebbles = rng.random((size, size), dtype=np.float32)
    h = np.clip(base * 0.35 + grit * 0.40 + pebbles * 0.25, 0.0, 1.0)

    c_dark = np.array([78, 66, 56], dtype=np.float32)
    c_mid = np.array([124, 106, 88], dtype=np.float32)
    c_light = np.array([162, 140, 116], dtype=np.float32)
    col = np.where(
        h[..., None] < 0.5,
        c_dark * (1.0 - h[..., None] * 2.0) + c_mid * (h[..., None] * 2.0),
        c_mid * (1.0 - (h[..., None] - 0.5) * 2.0) + c_light * ((h[..., None] - 0.5) * 2.0),
    )
    Image.fromarray(np.clip(col, 0, 255).astype(np.uint8), mode="RGB").save(os.path.join(TEX, "RailwayGravel_Albedo.png"))
    height_to_normal(h, strength=5.0).save(os.path.join(TEX, "RailwayGravel_Normal.png"))
    print("Saved RailwayGravel_Albedo.png & RailwayGravel_Normal.png")


def generate_train_sfx():
    print("\nSynthesizing distant Western steam train whistle + chug SFX...")
    sr = 44100
    dur = 4.2
    n = int(sr * dur)
    t = np.linspace(0, dur, n, dtype=np.float32)
    rng = np.random.default_rng(1888)

    # Rhythmic soft steam chug-chug-chug-chug (4 beats/sec)
    noise = rng.normal(0.0, 1.0, n).astype(np.float32)
    chug_env = (0.5 + 0.5 * np.sin(2.0 * np.pi * 4.2 * t)) ** 2.2
    fade_env = np.sin(np.pi * (t / dur)) ** 0.6
    chug = noise * chug_env * fade_env * 0.14

    # Classic haunting 3-note Western steam locomotive whistle (around 0.8s - 2.6s)
    w_env = np.exp(-((t - 1.65) / 0.55) ** 4) * 0.30
    whistle = (
        np.sin(2.0 * np.pi * 415.0 * t) * 0.55
        + np.sin(2.0 * np.pi * 523.0 * t) * 0.45
        + np.sin(2.0 * np.pi * 622.0 * t) * 0.30
    ) * w_env

    sig = np.clip(chug + whistle, -0.95, 0.95)
    with wave.open(os.path.join(SFX, "SFX_TrainWhistle.wav"), "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sr)
        wf.writeframes((sig * 32767.0).astype(np.int16).tobytes())
    print("Saved SFX_TrainWhistle.wav")


if __name__ == "__main__":
    convert_expansion_models()
    generate_gravel_textures()
    generate_train_sfx()
    print("Frontier expansion assets ready!")
