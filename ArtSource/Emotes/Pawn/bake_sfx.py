# Pawn emote sound effects, synthesized (no samples, no licence to track).
#
#   "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" -I bake_sfx.py
#
# Writes 44.1 kHz mono WAVs to Assets/Resources/Emotes/Sfx/. No voices (EMOTE_SCRIPTS rule): percussion, cloth,
# air and little bells only.
import os, wave
import numpy as np

SR = 44100
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "..", "..", "..", "Assets", "Resources", "Emotes", "Sfx"))
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(1129)


def t_(d):
    return np.arange(int(SR * d)) / SR


def env(t, a=0.004, d=0.1):
    return np.minimum(t / max(a, 1e-4), 1.0) * np.exp(-np.maximum(t - a, 0) / d)


def sine(t, f):
    """f may be a constant or an array (a sweep)."""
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
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())
    print(name, round(len(x) / SR, 2), "s")


def bell(freq, d=0.6, partials=((1, 1.0), (2.76, 0.45), (5.4, 0.2))):
    t = t_(d)
    return sum(a * sine(t, freq * m) * np.exp(-t / (d / (2.5 + m))) for m, a in partials) * np.minimum(t / 0.002, 1)


def knock(freq, d=0.08, click=0.5):
    t = t_(d)
    return sine(t, freq) * env(t, 0.001, d / 4) + click * highpass(noise(t), 2500) * env(t, 0.0005, 0.006)


def thud(f0=120, f1=45, d=0.3, grit=0.35):
    t = t_(d)
    f = f1 + (f0 - f1) * np.exp(-t / 0.04)
    return sine(t, f) * env(t, 0.003, d / 3.5) + grit * lowpass(noise(t), 900) * env(t, 0.002, d / 8)


def sweep(f0, f1, d, a=0.01, decay=None):
    t = t_(d)
    return sine(t, f0 * (f1 / f0) ** (t / d)) * env(t, a, decay or d / 2)


def whoosh(d, lo, hi):
    t = t_(d)
    shape = np.sin(np.pi * t / d) ** 2
    return lowpass(highpass(noise(t), 300), lo + (hi - lo) * shape) * shape


# ---------------------------------------------------------------- march
save("click", place(0.12, [(0, knock(1900, 0.05, 1.0)), (0.035, knock(1500, 0.05, 0.7))]))
save("drum", thud(190, 85, 0.28, 0.5))
save("stomp", thud(140, 42, 0.42, 0.8))
save("pop", place(0.18, [(0, sweep(380, 1400, 0.07, 0.002, 0.05)), (0.0, highpass(noise(t_(0.02)), 3000) * 0.3)]))
save("chime", place(0.9, [(0, bell(1568)), (0.09, bell(2093)), (0.18, bell(2637, 0.7))]), 0.7)
save("flutter", np.concatenate([highpass(noise(t_(0.05)), 1800) * env(t_(0.05), 0.012, 0.015) * k
                                for k in (1.0, 0.8, 0.9, 0.6, 0.5, 0.35)]), 0.5)

# ---------------------------------------------------------------- taunt
t = t_(0.5)
save("rubber", sine(t, 140 + 260 * (t / 0.5) ** 2 + 18 * np.sin(2 * np.pi * 23 * t)) * np.minimum(t / 0.03, 1)
     * (0.4 + 0.6 * t / 0.5), 0.6)
save("whoosh", whoosh(0.35, 500, 5000))
save("bulge", place(0.3, [(0, sweep(110, 330, 0.16, 0.004, 0.1)), (0, sweep(220, 660, 0.16, 0.004, 0.08) * 0.4),
                          (0.13, thud(200, 90, 0.14, 0.2) * 0.7)]))
save("aura", place(0.8, [(0, whoosh(0.6, 300, 2500) * 0.8), (0, sweep(220, 880, 0.6, 0.15, 0.4) * 0.35),
                         (0.25, bell(1319, 0.5) * 0.4)]))
save("tick", knock(2400, 0.05, 1.2))

# ---------------------------------------------------------------- dance
save("hop", place(0.22, [(0, sweep(220, 520, 0.09, 0.003, 0.07)), (0, thud(150, 90, 0.12, 0.25) * 0.6)]))
t = t_(0.16)
clap = highpass(noise(t), 900) * (env(t, 0.001, 0.008) + 0.8 * env(np.maximum(t - 0.012, 0), 0.001, 0.035) * (t > 0.012))
save("clap", lowpass(clap, 5200))
save("confetti", place(0.9, [(0, knock(260, 0.1, 1.5)), (0.03, highpass(noise(t_(0.5)), 4000) * env(t_(0.5), 0.02, 0.15) * 0.5),
                             (0.05, bell(2093, 0.6) * 0.35), (0.12, bell(2794, 0.6) * 0.3), (0.2, bell(3136, 0.5) * 0.25)]))

# ---------------------------------------------------------------- dismay
t = t_(0.55)
save("boing", sine(t, 230 + 520 * np.exp(-t / 0.2) * np.abs(np.sin(2 * np.pi * 7 * t)) + 90 * t) * env(t, 0.004, 0.22))
save("slap", place(0.14, [(0, lowpass(highpass(noise(t_(0.1)), 400), 3000) * env(t_(0.1), 0.001, 0.02)),
                          (0, thud(220, 120, 0.1, 0.1) * 0.6)]))
save("shiver", np.concatenate([knock(780 + 60 * (i % 2), 0.045, 0.15) * (0.55 + 0.3 * (i % 2)) for i in range(14)]), 0.4)
save("peek", place(0.2, [(0, sweep(500, 1150, 0.1, 0.004, 0.08)), (0.06, bell(1760, 0.14) * 0.4)]), 0.7)
t = t_(0.7)
save("sigh", lowpass(noise(t), 2600 - 2000 * t / 0.7) * np.minimum(t / 0.08, 1) * np.exp(-t / 0.28), 0.55)

# ---------------------------------------------------------------- tantrum
t = t_(1.2)
save("kettle", (sine(t, 900 + 1300 * (t / 1.2) ** 1.6 + 25 * np.sin(2 * np.pi * 31 * t)) * 0.6
                + highpass(noise(t), 3500) * 0.25) * (0.15 + 0.85 * (t / 1.2) ** 2), 0.6)
save("steam", highpass(noise(t_(0.45)), 2500) * env(t_(0.45), 0.05, 0.13), 0.45)
save("flop", place(0.4, [(0, thud(110, 50, 0.35, 0.6)), (0.03, lowpass(noise(t_(0.2)), 1400) * env(t_(0.2), 0.01, 0.05) * 0.5)]))
save("punch", place(0.25, [(0, thud(170, 60, 0.2, 0.9)), (0, knock(420, 0.06, 0.9) * 0.6)]))
save("boom", place(1.1, [(0, thud(130, 30, 1.0, 1.0)), (0.02, lowpass(noise(t_(0.8)), 600) * env(t_(0.8), 0.01, 0.22) * 0.9),
                         (0, knock(260, 0.1, 1.4) * 0.6)]))
save("bonk", place(0.3, [(0, knock(620, 0.22, 0.4)), (0, knock(930, 0.15, 0.2) * 0.5)]))
save("crack", np.concatenate([highpass(noise(t_(0.035)), 1200) * env(t_(0.035), 0.0008, 0.007) * k
                              for k in (1.0, 0.5, 0.8, 0.3, 0.45)]), 0.6)
t = t_(0.9)
save("dizzy", sum(place(0.9, [(i * 0.11, bell(1180 + 260 * (i % 3), 0.25) * (1 - i * 0.09))]) for i in range(7)), 0.5)
save("squirt", place(0.35, [(0, highpass(noise(t_(0.3)), 1500) * env(t_(0.3), 0.03, 0.09) * 0.5),
                            (0, sweep(700, 300, 0.18, 0.01, 0.1) * 0.5)]), 0.45)
wipe = highpass(lowpass(noise(t_(0.2)), 3400), 700) * np.sin(np.pi * t_(0.2) / 0.2) ** 2
save("wipe", place(0.55, [(0, wipe), (0.26, wipe * 0.85)]), 0.5)
save("sniff", place(0.4, [(0, highpass(noise(t_(0.12)), 1300) * env(t_(0.12), 0.07, 0.03)),
                          (0.18, highpass(noise(t_(0.16)), 1100) * env(t_(0.16), 0.1, 0.04))]), 0.4)
print("->", OUT)
