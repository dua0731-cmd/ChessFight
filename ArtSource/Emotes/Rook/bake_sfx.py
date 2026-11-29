# Rook emote sound effects, synthesized (no samples, no licence to track): stone, iron, cloth, powder.
#
#   "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" -I bake_sfx.py
#
# Writes 44.1 kHz mono WAVs named rook_*.wav to Assets/Resources/Emotes/Sfx/. No voices (EMOTE_SCRIPTS rule).
import os, wave
import numpy as np

SR = 44100
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "..", "..", "..", "Assets", "Resources", "Emotes", "Sfx"))
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(941)


def t_(d):
    return np.arange(int(SR * d)) / SR


def env(t, a=0.004, d=0.1):
    return np.minimum(t / max(a, 1e-4), 1.0) * np.exp(-np.maximum(t - a, 0) / d)


def sine(t, f):
    f = np.broadcast_to(f, t.shape)
    return np.sin(2 * np.pi * np.cumsum(f) / SR)


def noise(t):
    return rng.uniform(-1, 1, t.shape)


def lowpass(x, cutoff):
    a = np.exp(-2 * np.pi * np.broadcast_to(cutoff, x.shape) / SR)
    y = np.empty_like(x)
    v = 0.0
    for i in range(len(x)):
        v = a[i] * v + (1 - a[i]) * x[i]
        y[i] = v
    return y


def highpass(x, cutoff):
    return x - lowpass(x, cutoff)


def band(x, lo, hi):
    return lowpass(highpass(x, lo), hi)


def place(total, parts):
    out = np.zeros(int(SR * total))
    for at, sig in parts:
        i = int(SR * at)
        n = min(len(sig), len(out) - i)
        if n > 0:
            out[i:i + n] += sig[:n]
    return out


def save(name, x, peak=0.85):
    x = np.asarray(x, dtype=np.float64)
    x = x / max(np.max(np.abs(x)), 1e-6) * peak
    fade = min(int(SR * 0.008), len(x))
    x[-fade:] *= np.linspace(1, 0, fade)
    with wave.open(os.path.join(OUT, "rook_" + name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())
    print(name, round(len(x) / SR, 2), "s")


def knock(freq, d=0.1, click=0.5):
    t = t_(d)
    return sine(t, freq) * env(t, 0.001, d / 4) + click * highpass(noise(t), 2000) * env(t, 0.0005, 0.006)


def thud(f0, f1, d, grit):
    t = t_(d)
    f = f1 + (f0 - f1) * np.exp(-t * 18)
    return sine(t, f) * env(t, 0.002, d / 3.5) + grit * band(noise(t), 80, 900) * env(t, 0.001, d / 7)


def scrape(d, lo, hi, rough=34.0, swell=True):
    """Stone dragged on stone: band noise broken into grains."""
    t = t_(d)
    grain = 0.55 + 0.45 * np.abs(lowpass(noise(t), rough) * 9).clip(0, 1)
    shape = np.minimum(t / 0.04, 1) * np.minimum((d - t) / 0.05, 1).clip(0, 1)
    if swell:
        shape *= 0.45 + 0.55 * t / d
    return band(noise(t), lo, hi) * grain * shape


def ring(freq, d, partials=((1, 1.0), (2.32, 0.6), (3.85, 0.4), (5.9, 0.25))):
    t = t_(d)
    return sum(a * sine(t, freq * m) * np.exp(-t / (d / (2.0 + m * 0.6))) for m, a in partials) * np.minimum(t / 0.001, 1)


def stones(d, count, lo=180, hi=1100, decay=0.6):
    parts = []
    for i in range(count):
        at = (i / count) ** 1.4 * d * 0.85 + rng.uniform(0, 0.03)
        parts.append((at, knock(rng.uniform(lo, hi), rng.uniform(0.05, 0.12), 0.8) * (1 - decay * at / d)))
    return place(d + 0.15, parts)


save("grind", scrape(0.45, 90, 900), 0.6)
save("slide", place(0.48, [(0, scrape(0.40, 120, 1400, 60))]), 0.75)
save("thud", thud(150, 55, 0.3, 0.6), 0.9)
save("slam", place(0.75, [(0, thud(130, 38, 0.6, 0.9)), (0.02, stones(0.35, 6, 120, 500) * 0.35)]), 0.95)
save("rumble", place(0.6, [(0, scrape(0.5, 40, 420, 18, False)), (0.38, thud(110, 45, 0.2, 0.5))]), 0.85)
t = t_(0.28)
save("flag", band(noise(t), 500, 5200) * env(t, 0.004, 0.06) + 0.4 * band(noise(t), 300, 2500) * env(np.maximum(t - 0.07, 0), 0.004, 0.05) * (t > 0.07), 0.6)
t = t_(0.7)
save("flutter", band(noise(t), 400, 4200) * (0.5 + 0.5 * np.sign(np.sin(2 * np.pi * (14 + 14 * t) * t))) * env(t, 0.03, 0.3), 0.55)
save("chain", place(0.4, [(i * 0.028 + rng.uniform(0, 0.01), ring(rng.uniform(900, 1900), 0.1) * rng.uniform(0.4, 1)) for i in range(11)]), 0.6)
save("clang", place(0.9, [(0, ring(310, 0.85)), (0, ring(467, 0.6) * 0.6), (0, thud(160, 70, 0.15, 0.9))]), 0.85)
save("clank", place(0.35, [(0, ring(640, 0.25) * 0.8), (0, knock(260, 0.08, 1.0)), (0.07, ring(820, 0.18) * 0.5)]), 0.7)
t = t_(0.45)
save("tok", sine(t, 205 - 30 * t) * env(t, 0.001, 0.07) + 0.35 * sine(t, 410) * env(t, 0.001, 0.12) + highpass(noise(t), 1800) * env(t, 0.0005, 0.004), 0.85)
save("tick", knock(950, 0.08, 0.7), 0.6)
save("brickpop", place(0.25, [(0, scrape(0.09, 400, 3000)), (0.08, knock(330, 0.12, 1.0))]), 0.75)
save("poof", lowpass(noise(t_(0.35)), 1500) * env(t_(0.35), 0.02, 0.09), 0.6)
save("crack", place(0.3, [(0, highpass(noise(t_(0.06)), 2200) * env(t_(0.06), 0.0005, 0.012)), (0.012, knock(700, 0.07, 1.0) * 0.7),
                         (0.05, stones(0.15, 4, 900, 2600) * 0.35)]), 0.8)
save("crackle", place(0.65, [(rng.uniform(0, 1) ** 0.6 * 0.5, knock(rng.uniform(800, 3000), 0.04, 1.4) * rng.uniform(0.3, 1)) for _ in range(34)]), 0.7)
save("crumble", place(1.1, [(0, scrape(0.6, 60, 900, 22, False) * 0.8), (0.03, stones(0.85, 30)), (0.0, thud(100, 35, 0.5, 0.8) * 0.8)]), 0.95)
save("snap", place(0.14, [(0, knock(520, 0.09, 0.9)), (0.004, ring(1400, 0.06) * 0.25)]), 0.65)
save("sparkle", place(0.8, [(i * 0.06, ring(f, 0.45, ((1, 1.0), (2.76, 0.3))) * 0.6) for i, f in enumerate((1318, 1760, 2093, 2637, 3136))]), 0.55)
t = t_(1.15)
rate = 6 + 10 * t
save("kettle", band(noise(t), 1200, 6500) * (np.sin(2 * np.pi * np.cumsum(rate) / SR) > 0.2) * (0.25 + 0.75 * t / 1.15)
     + 0.12 * sine(t, 1500 + 800 * t) * (t / 1.15) ** 2, 0.6)
save("drum", place(0.4, [(0, thud(140, 70, 0.32, 0.25)), (0, band(noise(t_(0.12)), 150, 2500) * env(t_(0.12), 0.001, 0.025) * 0.5)]), 0.9)
t = t_(0.6)
save("cannon", sine(t, 45 + 120 * np.exp(-t * 22)) * env(t, 0.002, 0.12) + 1.2 * lowpass(noise(t), 400 + 5000 * np.exp(-t * 26)) * env(t, 0.001, 0.09), 0.85)
t = t_(1.5)
save("bigcannon", 1.2 * sine(t, 30 + 110 * np.exp(-t * 12)) * env(t, 0.003, 0.4)
     + 1.4 * lowpass(noise(t), 180 + 6000 * np.exp(-t * 14)) * env(t, 0.001, 0.28)
     + 0.35 * lowpass(noise(t), 300) * env(np.maximum(t - 0.22, 0), 0.03, 0.45) * (t > 0.22), 0.98)
t = t_(0.65)
save("fuse", highpass(noise(t), 3500) * (0.6 + 0.4 * np.abs(lowpass(noise(t), 60) * 8).clip(0, 1)) * np.minimum(t / 0.03, 1) * (0.5 + 0.5 * t / 0.65), 0.5)
t = t_(0.35)
save("whistle", (sine(t, 900 + 2600 * t) * 0.7 + 0.25 * band(noise(t), 2000, 6000)) * np.minimum(t / 0.04, 1) * np.minimum((0.35 - t) / 0.08, 1).clip(0, 1), 0.4)
t = t_(1.1)
save("firework", place(1.1, [(0, (sine(t_(0.3), 60 + 150 * np.exp(-t_(0.3) * 25)) + lowpass(noise(t_(0.3)), 3000)) * env(t_(0.3), 0.001, 0.06))]
                       + [(0.08 + rng.uniform(0, 1) ** 1.3 * 0.75, highpass(noise(t_(0.03)), 2500) * env(t_(0.03), 0.0005, 0.006) * rng.uniform(0.15, 0.6))
                          for _ in range(46)]), 0.85)
save("rattle", place(0.26, [(i * 0.045, knock(260 + 90 * (i % 2), 0.08, 0.8)) for i in range(4)]), 0.7)
t = t_(1.1)
save("spin", scrape(1.1, 150, 1300, 30, False) * (0.45 + 0.55 * (np.sin(2 * np.pi * 9 * t) > 0)), 0.7)
save("hop", thud(220, 110, 0.15, 0.3), 0.7)
save("whoosh", band(noise(t_(0.32)), 300, 2400) * np.sin(np.pi * t_(0.32) / 0.32) ** 2, 0.5)
t = t_(0.45)
save("boing", sine(t, 240 + 210 * t + 70 * np.sin(2 * np.pi * 17 * t) * np.exp(-t * 6)) * env(t, 0.004, 0.14), 0.7)
t = t_(0.6)
save("sigh", band(noise(t), 250, 1800 - 1200 * t) * np.sin(np.pi * t / 0.6) ** 2, 0.45)
