"""
Synthesizes realistic Western horse SFX for DUSTLAND:
- SFX_HorseNeigh.wav: startled horse whinny/neigh when rearing up on hind legs
- SFX_HorseGallop.wav: rhythmic 4-beat galloping hooves in dusty dirt
"""
import os
import wave
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SFX = os.path.join(ROOT, "Assets", "_Project", "Audio", "SFX")
os.makedirs(SFX, exist_ok=True)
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
    samples = np.clip(samples / max(1.0, peak) * 0.94, -1.0, 1.0)
    with wave.open(os.path.join(SFX, name), "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes((samples * 32767.0).astype(np.int16).tobytes())
    print(f"Saved {name} ({len(samples)/SR:.2f}s)")


def main():
    rng = np.random.default_rng(1892)

    # 1. Startled Horse Neigh / Whinny (rising shrill squeal -> rapid vibrato descending snort)
    dur = 1.15
    n = int(SR * dur)
    t = np.linspace(0, dur, n, dtype=np.float32)

    # Pitch contour: sharp rise 520->1050 Hz, then vibrato drop 1050->320 Hz
    base_freq = np.where(
        t < 0.22,
        520.0 + (t / 0.22) * 520.0,
        1040.0 * np.exp(-(t - 0.22) * 1.35) + 180.0,
    )
    vibrato = 1.0 + 0.085 * np.sin(2.0 * np.pi * 16.5 * t) * (t > 0.18)
    freq = base_freq * vibrato
    phase = np.cumsum(2.0 * np.pi * freq / SR)

    # Nasal harmonic-rich timbre (saw/formant-like blend + breathy snort noise)
    voice = (
        0.55 * np.sin(phase)
        + 0.35 * np.sin(2.0 * phase)
        + 0.22 * np.sin(3.0 * phase)
        + 0.12 * np.sin(4.0 * phase)
    )
    # Rapid horse-throat amplitude flutter
    flutter = 0.68 + 0.32 * np.sin(2.0 * np.pi * 19.0 * t)
    env = (np.maximum(0.0, np.sin(np.pi * np.clip(t / dur, 0.0, 1.0))) ** 0.55) * np.exp(-t * 0.65)
    breath = lowpass(rng.normal(0.0, 1.0, n).astype(np.float32), 0.22) * env * 0.28
    write_wav("SFX_HorseNeigh.wav", voice * flutter * env * 0.85 + breath)

    # 2. Galloping Hooves in Dirt (loopable 0.62s 4-beat ba-da-da-dum gallop stride)
    dur_g = 0.62
    ng = int(SR * dur_g)
    tg = np.linspace(0, dur_g, ng, dtype=np.float32)
    gallop = np.zeros(ng, dtype=np.float32)
    # Classic 3+1 equine gallop timing (seconds within one stride)
    hoof_times = [0.03, 0.14, 0.24, 0.42]
    hoof_amps = [0.75, 0.95, 1.00, 0.82]
    for ht, ha in zip(hoof_times, hoof_amps):
        mask = tg >= ht
        dt_h = np.where(mask, tg - ht, 0.0)
        thud = np.sin(2.0 * np.pi * (95.0 * np.exp(-dt_h * 22.0) + 38.0) * dt_h) * np.exp(-dt_h * 38.0)
        dirt = lowpass(rng.normal(0.0, 1.0, ng).astype(np.float32), 0.20) * np.exp(-dt_h * 45.0) * 0.65
        gallop += (thud + dirt) * mask * ha
    write_wav("SFX_HorseGallop.wav", gallop)


if __name__ == "__main__":
    main()
