set -euo pipefail
# R1028: stitches the ult's common takes into one ~9.5 s "OST sting" on the game timeline (user 12-08 "지금 있는 소리를
# 일레븐 랩스에 넣어서 연결해봐 / 지금있는 소리보다 좀 멋있게"). Runs in an ElevenLabs Flow sandbox node; VARIANT is
# "drops" (one game hit pitched up on each of the night's four drops) or "whole" (the rising 둥둥팡 take played once).
python3 - <<'PY'
import os, numpy as np, librosa, soundfile as sf, scipy.signal as ss
SR = 44100
L = int(SR * 9.5)

def load(k):
    y, _ = librosa.load(os.environ[k], sr=SR, mono=False)
    if y.ndim == 1:
        y = np.stack([y, y])
    return y / (np.abs(y).max() + 1e-9)

def rate(y, r):  # tape-style speed change: pitch and length move together, a game-like rise
    if r == 1:
        return y
    n = int(y.shape[1] / r)
    x = np.linspace(0, y.shape[1] - 1, n)
    return np.stack([np.interp(x, np.arange(y.shape[1]), ch) for ch in y])

def lp(y, hz):
    b, a = ss.butter(2, hz / (SR / 2))
    return ss.lfilter(b, a, y, axis=1)

def hp(y, hz):
    b, a = ss.butter(2, hz / (SR / 2), 'high')
    return ss.lfilter(b, a, y, axis=1)

def fade(y, fin=0.0, fout=0.0):
    y = y.copy()
    n = y.shape[1]
    if fin > 0:
        k = min(n, int(fin * SR)); y[:, :k] *= np.linspace(0, 1, k)
    if fout > 0:
        k = min(n, int(fout * SR)); y[:, n - k:] *= np.linspace(1, 0, k)
    return y

rng = np.random.default_rng(7)
def reverb_ir(sec, decay):
    t = np.arange(int(sec * SR)) / SR
    ir = rng.standard_normal((2, t.size)) * np.exp(-t / decay)
    return lp(ir, 5000) / np.sqrt((ir ** 2).sum() / 2)

IR = reverb_ir(3.0, 0.7)
def verb(y):
    return np.stack([ss.fftconvolve(y[i], IR[i]) for i in range(2)])

def put(buf, y, t, g=1.0):
    i = int(t * SR)
    n = min(y.shape[1], L - i)
    if n > 0:
        buf[:, i:i + n] += g * y[:, :n]

cast, drop, dum, whole = load('CAST'), load('DROP'), load('DUM'), load('WHOLE')
aura, pulse, lift = load('AURA'), load('PULSE'), load('LIFT')
variant = os.environ.get('VARIANT', 'drops').strip()

hits = np.zeros((2, L))   # gets the big room
bed = np.zeros((2, L))    # stays close

# 0 s: the key blast, with a sub layer under it.
put(hits, cast, 0.0, 1.0)
put(bed, lp(rate(cast, 0.7), 140), 0.0, 0.9)

# The night's four drops, each one higher (팡팡팡 going up).
DROP_AT = [0.0, 0.27, 0.54, 0.9]
RATES = [1.0, 1.12, 1.26, 1.5]
if variant == 'whole':
    put(hits, whole, 0.0, 1.0)
else:
    for t, r, g in zip(DROP_AT, RATES, [0.7, 0.8, 0.9, 1.1]):
        put(hits, rate(drop, r), t, g)
        put(hits, rate(dum, r), t, 0.5 * g)
put(hits, rate(cast, 0.85), 0.9, 0.55)

# Aura bed 0.3 -> 6 s, swelling slowly.
reps = int(np.ceil(6.0 * SR / aura.shape[1])) + 1
loop = np.concatenate([aura] * reps, axis=1)[:, :int(5.7 * SR)]
loop = lp(loop, 3200) * np.linspace(0.6, 1.0, loop.shape[1])
put(bed, fade(loop, 0.6, 0.5), 0.3, 0.38)

# Pressure wave every 1.1 s, each a little higher, with a round 둥 heartbeat under it.
for k, t in enumerate(np.arange(0.5, 5.6, 1.1)):
    r = 1.0 + 0.06 * k
    put(hits, rate(pulse, r), t, 0.42)
    put(bed, lp(rate(dum, 0.8 * r), 260), t, 0.4)

# Reverse swell sucking into 6 s.
rr = verb(rate(drop, 1.5))[:, ::-1]
rr = fade(rr[:, -int(1.4 * SR):], 0.9, 0.0)
put(hits, rr, 6.0 - rr.shape[1] / SR, 0.5)

# 6 s: the night lifts on one big final hit.
put(hits, lift, 6.0, 0.9)
put(hits, rate(drop, 1.68), 6.0, 0.9)
put(hits, cast, 6.0, 0.6)
put(bed, lp(rate(cast, 0.6), 120), 6.0, 0.8)

wet = verb(hp(hits, 120))[:, :L]
mix = hits + 0.32 * wet + bed
mix = mix / (np.abs(mix).max() + 1e-9)
mix = np.tanh(1.8 * mix) / np.tanh(1.8)          # glue / punch
mix = fade(mix, 0.0, 1.2) * 0.89                  # -1 dB peak
sf.write(os.path.join(os.environ['TMP'], 'mix.wav'), mix.T, SR)
PY
ffmpeg -v error -i "$TMP/mix.wav" -c:a libmp3lame -b:a 192k "$OUT/ost.mp3"
