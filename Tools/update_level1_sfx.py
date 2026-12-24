"""
Generates realistic Western audio SFX for DUSTLAND Level 1:
- SFX_CowboyStep_1.wav / SFX_CowboyStep_2.wav: pure earthy dirt/dust footsteps (ZERO metallic ring!)
- SFX_WantedTap.wav: soft wood/paper tap
- SFX_RevolverShot.wav: explosive black-powder single-action revolver blast + desert canyon echo
- SFX_RevolverReload.wav: tactile 6-shot cylinder clicks & latch snap
- SFX_HitConfirm.wav: crisp bullet impact thud on enemy hit
"""
import os
import wave
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SFX_ROOT = os.path.join(ROOT, "Assets", "_Project", "Audio", "SFX")
os.makedirs(SFX_ROOT, exist_ok=True)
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
    if peak > 0.98:
        samples = samples * (0.96 / peak)
    pcm = (np.clip(samples, -1.0, 1.0) * 32767.0).astype(np.int16)
    path = os.path.join(SFX_ROOT, name)
    with wave.open(path, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())
    print(f"Saved {name} ({len(samples)/SR:.2f}s)")


def main():
    rng = np.random.default_rng(1885)

    # 1. Pure earthy dirt footsteps (NO metallic spur ring!)
    for idx, seed_off in enumerate((0.0, 0.08), start=1):
        dur = 0.24
        n = int(SR * dur)
        t = np.linspace(0, dur, n, dtype=np.float32)
        # Soft muffled boot heel impact in dusty dirt (low frequency 55-75 Hz)
        heel = np.sin(2.0 * np.pi * (68.0 * (1.0 - seed_off) * np.exp(-t * 16.0)) * t) * np.exp(-t * 28.0) * 0.52
        # Dry sand/dirt grit scuff (heavily low-passed noise so it sounds earthy, never harsh/metallic)
        raw_n = rng.normal(0.0, 1.0, n).astype(np.float32)
        dirt_body = lowpass(raw_n, 0.14) * np.exp(-((t - 0.045) / 0.042) ** 2) * 0.85
        dirt_grit = lowpass(raw_n - np.roll(raw_n, 1), 0.28) * np.exp(-((t - 0.065) / 0.055) ** 2) * 0.30
        write_wav(f"SFX_CowboyStep_{idx}.wav", heel + dirt_body + dirt_grit)

    # 2. Explosive Black-Powder Single-Action Revolver Blast!
    dur = 1.25
    n = int(SR * dur)
    t = np.linspace(0, dur, n, dtype=np.float32)
    noise = rng.normal(0.0, 1.0, n).astype(np.float32)

    # Initial explosive transient crack (0-25ms)
    crack = np.tanh(noise * 3.8) * np.exp(-t * 48.0) * 1.0
    # Massive black-powder chest-thump boom (45-160 Hz punch)
    boom = np.sin(2.0 * np.pi * (175.0 * np.exp(-t * 18.0) + 42.0) * t) * np.exp(-t * 11.5) * 0.95
    # Roaring mid-low blast body (0-220ms)
    roar = lowpass(noise, 0.22) * np.exp(-t * 9.5) * 1.15
    # Desert canyon slapback echo (190ms & 410ms)
    echo1 = lowpass(np.roll(roar, int(SR * 0.19)) * (t > 0.19), 0.12) * 0.42
    echo2 = lowpass(np.roll(roar, int(SR * 0.42)) * (t > 0.42), 0.08) * 0.22
    shot = np.tanh((crack + boom + roar + echo1 + echo2) * 1.35)
    write_wav("SFX_RevolverShot.wav", shot)

    # 3. 6-Shot Revolver Reload (loading gate click + 6 rapid chamber clicks + cylinder snap)
    dur = 1.55
    n = int(SR * dur)
    t = np.linspace(0, dur, n, dtype=np.float32)
    reload_sig = np.zeros(n, dtype=np.float32)
    click_times = [0.06, 0.24, 0.42, 0.60, 0.78, 0.96, 1.14, 1.36]
    for ci, ct in enumerate(click_times):
        mask = t >= ct
        dt_c = np.where(mask, t - ct, 0.0)
        freq = 1650.0 if ci < 7 else 920.0
        amp = 0.35 if ci < 7 else 0.62
        click = (
            np.sin(2.0 * np.pi * freq * dt_c) * 0.6
            + rng.normal(0.0, 0.5, n).astype(np.float32)
        ) * np.exp(-dt_c * 95.0) * mask * amp
        reload_sig += click
    write_wav("SFX_RevolverReload.wav", reload_sig)

    # 4. Crisp Hit Confirm impact thud
    dur = 0.14
    n = int(SR * dur)
    t = np.linspace(0, dur, n, dtype=np.float32)
    hit_thud = np.sin(2.0 * np.pi * (240.0 * np.exp(-t * 22.0)) * t) * np.exp(-t * 32.0) * 0.75
    hit_snap = lowpass(rng.normal(0.0, 1.0, n).astype(np.float32), 0.35) * np.exp(-t * 55.0) * 0.45
    write_wav("SFX_HitConfirm.wav", hit_thud + hit_snap)


if __name__ == "__main__":
    main()
