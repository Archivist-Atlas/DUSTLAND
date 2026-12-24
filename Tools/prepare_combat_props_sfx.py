"""
Converts unused Western cover/decor props from datas/ using watertight QEM
and synthesizes body-fall, enemy-shot, and player-hurt SFX for Level 1 combat.
"""
import os
import sys
import wave
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "Tools"))
from qem_convert_assets import convert_glb_qem

PROPS_OUT = os.path.join(ROOT, "Assets", "_Project", "Art", "Props", "Cover")
SFX_OUT = os.path.join(ROOT, "Assets", "_Project", "Audio", "SFX")
os.makedirs(PROPS_OUT, exist_ok=True)
os.makedirs(SFX_OUT, exist_ok=True)
SR = 44100


def lowpass(x, alpha):
    y = np.empty_like(x)
    acc = 0.0
    for i in range(len(x)):
        acc += alpha * (x[i] - acc)
        y[i] = acc
    return y


def write_wav(name, samples):
    peak = float(np.max(np.abs(samples))) + 1e-6
    if peak > 0.96:
        samples = samples * (0.94 / peak)
    pcm = (np.clip(samples, -1.0, 1.0) * 32767.0).astype(np.int16)
    path = os.path.join(SFX_OUT, name)
    with wave.open(path, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())
    print(f"Saved {name} ({len(samples)/SR:.2f}s)")


def convert_cover_props():
    jobs = [
        (os.path.join(ROOT, "datas", "objets", "barils_caisses_2.glb"), os.path.join(PROPS_OUT, "BarrelsCrates"), "BarrelsCrates", 14000),
        (os.path.join(ROOT, "datas", "objets", "caisses_sacs.glb"), os.path.join(PROPS_OUT, "CratesSacks"), "CratesSacks", 14000),
        (os.path.join(ROOT, "datas", "objets", "charette.glb"), os.path.join(PROPS_OUT, "Wagon"), "Wagon", 20000),
        (os.path.join(ROOT, "datas", "batiments", "barriere_2.glb"), os.path.join(PROPS_OUT, "Fence"), "Fence", 10000),
        (os.path.join(ROOT, "datas", "objets", "woods.glb"), os.path.join(PROPS_OUT, "Firewood"), "Firewood", 10000),
    ]
    for glb_path, out_dir, name, target_tris in jobs:
        if os.path.isfile(glb_path):
            convert_glb_qem(glb_path, out_dir, name, target_tris=target_tris, max_tex_size=512)
        else:
            print("MISSING:", glb_path)


def generate_combat_sfx():
    rng = np.random.default_rng(1889)

    # 1. Heavy realistic body hitting dusty ground (muffled sub-bass thud + dirt scatter + secondary limb settle)
    dur = 0.75
    n = int(SR * dur)
    t = np.linspace(0, dur, n, dtype=np.float32)
    noise = rng.normal(0.0, 1.0, n).astype(np.float32)
    thud1 = np.sin(2.0 * np.pi * (62.0 * np.exp(-t * 10.0) + 26.0) * t) * np.exp(-t * 11.0) * 0.95
    dirt1 = lowpass(noise, 0.10) * np.exp(-((t - 0.05) / 0.08) ** 2) * 0.72
    t2 = np.maximum(0.0, t - 0.22)
    thud2 = np.sin(2.0 * np.pi * (48.0 * np.exp(-t2 * 14.0) + 22.0) * t2) * np.exp(-t2 * 16.0) * (t > 0.22) * 0.45
    dirt2 = lowpass(noise, 0.08) * np.exp(-((t - 0.27) / 0.09) ** 2) * 0.35
    write_wav("SFX_BodyFall.wav", thud1 + dirt1 + thud2 + dirt2)

    # 2. Distant-feeling enemy revolver shot (slightly sharper/higher-pitched than player's close blast)
    dur = 0.85
    n = int(SR * dur)
    t = np.linspace(0, dur, n, dtype=np.float32)
    noise = rng.normal(0.0, 1.0, n).astype(np.float32)
    snap = np.tanh(noise * 2.8) * np.exp(-t * 36.0) * 0.72
    body = lowpass(noise, 0.18) * np.exp(-t * 12.0) * 0.80
    echo = lowpass(np.roll(body, int(SR * 0.17)) * (t > 0.17), 0.10) * 0.32
    write_wav("SFX_EnemyShot.wav", snap + body + echo)

    # 3. Player hurt impact (visceral low punch + brief cloth/flesh slap)
    dur = 0.25
    n = int(SR * dur)
    t = np.linspace(0, dur, n, dtype=np.float32)
    noise = rng.normal(0.0, 1.0, n).astype(np.float32)
    punch = np.sin(2.0 * np.pi * (120.0 * np.exp(-t * 18.0) + 35.0) * t) * np.exp(-t * 20.0) * 0.85
    slap = lowpass(noise, 0.24) * np.exp(-t * 42.0) * 0.45
    write_wav("SFX_PlayerHurt.wav", punch + slap)


if __name__ == "__main__":
    convert_cover_props()
    generate_combat_sfx()
    print("Cover props and combat/death SFX ready!")
