"""2026-12-27 (user: the chocolate fountain's climb still sounded of the shared stone-wall taps; "a sound of its own for
climbing chocolate"): the climbing loop of the banquet hall's fountain, BhChocoClimb. Played by the shared climb code
(RagdollLab PawnRushClimbSfx) where GrandBanquetHallSound marks the fountain's bowl and tiers (CourseSurfaceSound.climb).

Takes: ElevenLabs loop-mode, 4 s, four prompts of four takes (prompts.md), raw/choco_climb_<1..16>.mp3 (not in git).
The first two prompts (hands climbing, 1 - 8) came out as thin clicks over 3 kHz with holes; the last (13 - 16) has body.
A separate script as bake_timpani.py is: bake.py needs every other kind's takes, which are only on the PC that made them.

The AI cannot listen: takes are compared by numbers only. MIX lays takes over each other, each levelled first (take: dB):
14 keeps the squelches coming (4.5 a second, no hole), 13 is the heavy plunge under them (1.75 a second, the most body).
To change it by ear, name other takes in MIX.
  - gap:    the longest stretch (s) 20 dB under the loop's own level - a climb has to be heard whenever the hands move
  - spread: how uneven its half seconds are (dB)
  - rate:   squelches a second (peaks of the envelope); asked for four
  - bright: the spectrum's centroid (Hz); a hiss is not chocolate
  - seam:   level step from the end to the start (dB)
Kept whole (loop-mode takes meet their own start, all 4.00 s). A squelch's first instant stands 30 dB over the rest, so at
a peak of -1 dB a take alone was 8 dB too quiet: `level` holds those instants down (worked round the seam, so it stays
seamless). Then RMS to -20 dB, peak no higher than -1 dB, as bake.py's loops.

  uv run --no-project --python 3.12 --with miniaudio --with numpy python -I bake_choco_climb.py
"""
import hashlib, os, wave
import miniaudio
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '../../../..'))
OUT_REL, NAME = 'Assets/Resources/BanquetHallSfx', 'BhChocoClimb'
SR, PEAK, LOOP_RMS, EFFECTS = 44100, -1.0, -20.0, .8
HEARD = -27.0   # as the other maps' own climbing loops (hay, tack, pipe, beam): over the fountain's pour (-30)
MIX = {14: 0.0, 13: -3.0}

META = """fileFormatVersion: 2
guid: {g}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 48000
    compressionFormat: 0
    quality: 1
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {{}}
  forceToMono: 1
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 1
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def db(v): return 20 * np.log10(max(float(v), 1e-9))
def rms(x): return np.sqrt((x * x).mean())


def load(p):
    d = miniaudio.decode_file(p, output_format=miniaudio.SampleFormat.FLOAT32, nchannels=1, sample_rate=SR)
    return np.frombuffer(d.samples, dtype=np.float32).astype(np.float64)


def measure(x):
    hop = SR // 100
    level = np.array([rms(x[i:i + hop * 3]) for i in range(0, len(x) - hop * 3, hop)])   # 30 ms windows, 10 ms apart
    quiet = level < rms(x) * .1
    twice, run, gap = np.concatenate([quiet, quiet]), 0, 0                             # round the loop's seam as well
    for q in twice:
        run = run + 1 if q else 0
        gap = max(gap, run)
    soft = np.convolve(level, np.ones(5) / 5, mode='same')
    peaks, last = 0, -100
    for i in range(1, len(soft) - 1):
        if soft[i] >= soft[i - 1] and soft[i] > soft[i + 1] and soft[i] > .8 * soft.mean() and i - last >= 10:
            peaks, last = peaks + 1, i
    half = SR // 2
    parts = [db(rms(x[i:i + half])) for i in range(0, len(x) - half + 1, half)]
    spec, f = np.abs(np.fft.rfft(x * np.hanning(len(x)))), np.fft.rfftfreq(len(x), 1 / SR)
    k = int(SR * .02)
    return dict(length=len(x) / SR, rms=db(rms(x)), peak=db(np.abs(x).max()), gap=min(gap, len(level)) / 100,
                spread=float(np.std(parts)), rate=peaks / (len(x) / SR), bright=float((spec * f).sum() / spec.sum()),
                seam=abs(db(rms(x[-k:])) - db(rms(x[:k]))))


def score(m):   # lower is better
    return (20 * max(0, m['gap'] - .1) + 1.5 * m['spread'] + .8 * abs(m['rate'] - 4) + max(0, m['bright'] - 2500) / 500
            + .1 * m['seam'] + .1 * max(0, -30 - m['rms']))


def level(x, over=15.0, ratio=4.0):   # 6, 5 flattened the squelches into a steady noise (7 dB from quiet to loud; now 14)
    # what stands more than `over` dB over the take's own RMS (5 ms peak hold, smoothed 8 ms) is brought down to 1/ratio
    n, k = len(x), int(SR * .005)
    ring = np.concatenate([x[-SR // 10:], x, x[:SR // 10]])
    a = np.abs(ring)
    hold = np.lib.stride_tricks.sliding_window_view(np.pad(a, k), 2 * k + 1).max(1)
    w = np.hanning(int(SR * .008)); w /= w.sum()
    excess = np.maximum(0, 20 * np.log10(np.convolve(hold, w, mode='same') / rms(x) + 1e-9) - over)
    return (ring * 10 ** (-excess * (1 - 1 / ratio) / 20))[SR // 10:SR // 10 + n]


takes = {}
for n in range(1, 17):
    p = os.path.join(HERE, 'raw', f'choco_climb_{n}.mp3')
    if not os.path.exists(p): continue
    x = load(p)
    m = measure(x)
    takes[n] = (score(m), x)
    print(f'take {n}: score {takes[n][0]:5.2f}  ' + '  '.join(f'{k} {v:.2f}' for k, v in m.items()))
n = min(len(takes[t][1]) for t in MIX)
assert all(len(takes[t][1]) == n for t in MIX), 'takes of one length only: a cut one would not loop'
y = np.zeros(n)
for t, d in MIX.items():
    part = level(takes[t][1])
    y += part / rms(part) * 10 ** (d / 20)
y = level(y)
y *= 10 ** (LOOP_RMS / 20) / rms(y)
y *= min(1.0, 10 ** (PEAK / 20) / np.abs(y).max())

path = os.path.join(ROOT, OUT_REL, NAME + '.wav')
with wave.open(path, 'wb') as w:
    w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
    w.writeframes((np.clip(y, -1, 1) * 32767).round().astype('<i2').tobytes())
if not os.path.exists(path + '.meta'):
    g = hashlib.md5(f'chessfight:{OUT_REL}/{NAME}.wav'.encode()).hexdigest()
    with open(path + '.meta', 'w', newline='\n') as f: f.write(META.format(g=g))
vol = min(1.0, 10 ** ((HEARD - db(rms(y))) / 20) / EFFECTS)
print('mix:     ' + '  '.join(f'{k} {v:.2f}' for k, v in measure(y).items()))
print(f'{NAME}: takes {MIX}, {len(y) / SR:.2f} s, '
      f'RMS {db(rms(y)):.1f} dB, peak {db(np.abs(y).max()):.1f} dB -> climbGain {vol:.3f} for {HEARD:.0f} dB')
