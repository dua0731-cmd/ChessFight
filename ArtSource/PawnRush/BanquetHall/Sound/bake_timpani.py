"""R1040 (user 12-09, "이 소리로 넣어주고", with the take they made in ElevenLabs from the prompt below): the stroke of
the banquet hall's timpani (beat 5 since R1027, GrandBanquetHallBuilder.Timpani.cs). Until now the two drums borrowed
the double bass's boom (BhBassBump) pitched down.

The take: raw/timpani_3.wav, their download A_single_hard_stroke_3-1796798092467.wav as it came (ElevenLabs Sound
Effects, 1.5 s, no loop): 48 kHz stereo with the channels alike (correlation .998), peak -6 dBFS, the stroke 26 ms in,
its principal tone 128 Hz (C3 37 cents flat, gliding a little down as a real kettledrum does). Prompt (prompts.md):
  A single hard stroke on a large orchestral timpani kettledrum with a felt mallet: a deep round resonant boom with a
  punchy attack and a short springy drumhead rebound, warm and a little playful, about 1.2 seconds of natural decay,
  close and dry, no reverb tail, single hit only, no drum roll, no other instruments, no voice

Baked as bake.py bakes a one-shot (the AI cannot listen: by the numbers only):
  - mono (the channels' mean), kept at its 48 kHz;
  - cut from 3 ms before its onset (the 5 ms envelope over 1/10 of its top) to 20 ms after the envelope falls 48 dB
    under its top (1.06 s after the stroke; at most RING s), 2 ms fade in, 50 ms cosine fade out;
  - peak -1 dBFS (bake.py's OneShotPeak);
  - `vol` for HEARD, how loud it is heard close by at the default effects volume (PAWN_RUSH_AUDIO.md section 0):
    -20 dB, a little over a normal one-off (-21) and under a big hit (-18) - the stroke is beat 5's signal (it throws
    the pawns), but it comes every 1.6 s, one drum then the other.
GrandBanquetHallSound plays it for both drums: the small north one tuned up to C3 (TimpanoN), the big south one a fourth
under it, G2 (TimpanoS) - two notes of the round music's F major.

Writes Assets/Resources/BanquetHallSfx/BhTimpani.wav and, the first time, its .meta (bake.py's import settings and
GUID rule). Needs only numpy; from the repository root:
  python3 -I ArtSource/PawnRush/BanquetHall/Sound/bake_timpani.py
"""
import hashlib, os, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '../../../..'))
RAW = os.path.join(HERE, 'raw', 'timpani_3.wav')
OUT_REL = 'Assets/Resources/BanquetHallSfx'
NAME = 'BhTimpani'
PEAK, HEARD, EFFECTS = -1.0, -20.0, .8
RING = 1.2          # the longest it may ring on after the stroke (s)
C3 = 130.8128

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


def db(v):
    return 20 * np.log10(max(v, 1e-12))


def env(x, sr, win=.005):
    n = max(1, int(sr * win))
    return np.sqrt(np.convolve(x * x, np.ones(n) / n, mode='same') + 1e-12)


def loudness(y, sr):
    # bake.py's: the loudest 0.4 s (RMS)
    w = int(sr * .4)
    if len(y) <= w: return db(np.sqrt((y * y).mean()))
    c = np.cumsum(np.concatenate([[0.0], y * y]))
    return db(np.sqrt(((c[w:] - c[:-w]) / w).max()))


def principal(x, sr, hit):
    # the strongest partial between 100 and 160 Hz over the first half second after the stroke
    seg = x[hit:hit + int(.5 * sr)]
    seg = seg * np.hanning(len(seg))
    n = 1 << 20
    s = np.abs(np.fft.rfft(seg, n))
    f = np.fft.rfftfreq(n, 1 / sr)
    i = int(np.argmax(np.where((f > 100) & (f < 160), s, 0)))
    a, b, c = np.log(s[i - 1:i + 2])
    return f[i] + .5 * (a - c) / (a - 2 * b + c) * (f[1] - f[0])


with wave.open(RAW) as w:
    sr, ch, n = w.getframerate(), w.getnchannels(), w.getnframes()
    assert w.getsampwidth() == 2
    x = np.frombuffer(w.readframes(n), '<i2').astype(np.float64).reshape(-1, ch).mean(1) / 32768

e = env(x, sr)
top = e.max()
onset = int(np.where(e > top * .1)[0][0])
hit = int(np.argmax(e))
below = np.where(e[hit:] < top * 10 ** (-48 / 20))[0]
end = min(len(x), hit + (below[0] if len(below) else len(x) - hit) + int(.02 * sr), hit + int(RING * sr))
y = x[max(0, onset - int(.003 * sr)):end].copy()
fin, fout = int(.002 * sr), int(.05 * sr)
y[:fin] *= np.linspace(0, 1, fin)
y[-fout:] *= np.cos(np.linspace(0, np.pi / 2, fout))
y *= 10 ** (PEAK / 20) / np.abs(y).max()

path = os.path.join(ROOT, OUT_REL, NAME + '.wav')
with wave.open(path, 'wb') as w:
    w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr)
    w.writeframes((np.clip(y, -1, 1) * 32767).round().astype('<i2').tobytes())
kept = 'kept'
if not os.path.exists(path + '.meta'):
    g = hashlib.md5(('chessfight:' + f'{OUT_REL}/{NAME}.wav').encode()).hexdigest()
    with open(path + '.meta', 'w', newline='\n') as f: f.write(META.format(g=g))
    kept = 'new'

loud = loudness(y, sr)
vol = min(1.0, 10 ** ((HEARD - loud) / 20) / EFFECTS)
f0 = principal(x, sr, hit)
print(f'{NAME}: {len(y) / sr:.3f} s at {sr} Hz (stroke {(hit - onset) / sr * 1000 + 3:.0f} ms in, cut at '
      f'{(end - hit) / sr:.2f} s after it), loudest 0.4 s {loud:.1f} dBFS -> vol {vol:.3f} for {HEARD:.0f} dB, '
      f'principal {f0:.1f} Hz = C3 {1200 * np.log2(f0 / C3):+.0f} cents -> C3 at pitch {C3 / f0:.3f}, '
      f'G2 at {C3 / f0 * 2 ** (-5 / 12):.3f}; meta {kept}')
