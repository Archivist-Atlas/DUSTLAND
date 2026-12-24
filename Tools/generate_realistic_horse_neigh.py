"""
Synthesizes an authentic, organic startled horse whinny/neigh (formant-filtered glottal voice
with vocal-tract resonances + nasal breath + organic snort) and earthy galloping hooves.
"""
import os
import wave
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SFX = os.path.join(ROOT, "Assets", "_Project", "Audio", "SFX")
os.makedirs(SFX, exist_ok=True)
SR = 44100


def biquad_bandpass(x, f0_array, Q=5.0):
    """Time-varying resonator filter (simulates horse vocal tract formant)."""
    y = np.zeros_like(x)
    x1 = x2 = y1 = y2 = 0.0
    two_pi_sr = 2.0 * np.pi / SR
    # Process in 64-sample blocks for speed while staying silky smooth
    block = 64
    for start in range(0, len(x), block):
        end = min(len(x), start + block)
        f0 = float(f0_array[start])
        w0 = f0 * two_pi_sr
        alpha = np.sin(w0) / (2.0 * Q)
        cos_w0 = np.cos(w0)
        a0 = 1.0 + alpha
        b0 = alpha / a0
        b2 = -alpha / a0
        a1 = (-2.0 * cos_w0) / a0
        a2 = (1.0 - alpha) / a0
        for i in range(start, end):
            xi = float(x[i])
            yi = b0 * xi + b2 * x2 - a1 * y1 - a2 * y2
            x2 = x1
            x1 = xi
            y2 = y1
            y1 = yi
            y[i] = yi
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
    rng = np.random.default_rng(1899)

    # Organic startled horse whinny:
    # 1) High startled squeal onset (0..0.28s)
    # 2) Rapid descending vibrato whinny (0.28..1.05s)
    # 3) Breathy nostril snort/huff tail (1.05..1.38s)
    dur = 1.38
    n = int(SR * dur)
    t = np.linspace(0, dur, n, dtype=np.float32)

    # Pitch contour with organic micro-jitter
    jitter = np.cumsum(rng.normal(0.0, 0.8, n).astype(np.float32))
    jitter = jitter - np.linspace(jitter[0], jitter[-1], n)
    f0 = np.where(
        t < 0.24,
        640.0 + (t / 0.24) * 440.0,
        1080.0 * np.exp(-(t - 0.24) * 1.45) + 190.0,
    )
    # Authentic rapid equine vocal flutter (14-17 Hz pitch & amplitude modulation)
    vib = 1.0 + 0.065 * np.sin(2.0 * np.pi * 15.5 * t) * np.clip((t - 0.16) * 6.0, 0.0, 1.0)
    f0 = np.clip(f0 * vib + jitter * 0.4, 140.0, 1300.0)

    # Glottal sawtooth-like pulse train + turbulent breath aspiration
    phase = np.cumsum(f0 / SR) % 1.0
    glottal = (2.0 * phase - 1.0) - 0.35 * np.sin(2.0 * np.pi * phase)
    breath_noise = rng.normal(0.0, 1.0, n).astype(np.float32)
    source = glottal * 0.78 + breath_noise * 0.28

    # Pass through 3 equine nasal/vocal tract formants (F1, F2, F3)
    f1 = biquad_bandpass(source, np.clip(f0 * 1.15 + 320.0, 500.0, 1600.0), Q=4.5)
    f2 = biquad_bandpass(source, np.clip(1450.0 + 380.0 * np.exp(-t * 1.8), 1200.0, 2200.0), Q=5.5)
    f3 = biquad_bandpass(source, np.full(n, 2750.0, dtype=np.float32), Q=6.5)

    # Amplitude envelope with natural equine whinny syllables (ha-ha-ha-ha)
    syllables = 0.62 + 0.38 * np.sin(2.0 * np.pi * 14.5 * t) * np.clip((t - 0.22) * 5.0, 0.0, 1.0)
    main_env = np.clip(t / 0.07, 0.0, 1.0) * np.exp(-np.maximum(0.0, t - 0.18) * 2.15)
    whinny = (f1 * 0.55 + f2 * 0.68 + f3 * 0.32) * syllables * main_env

    # End nostril snort/huff (0.95..1.35s)
    snort_env = np.exp(-((t - 1.12) / 0.12) ** 2) * (0.65 + 0.35 * np.sin(2.0 * np.pi * 24.0 * t))
    snort = biquad_bandpass(breath_noise, np.full(n, 780.0, dtype=np.float32), Q=2.0) * snort_env * 0.42

    write_wav("SFX_HorseNeigh.wav", whinny + snort)


if __name__ == "__main__":
    main()
