"""R1014 (12-05): the rook's stone wall sound, PawnRushSkillSfx/RookWall, which the code has called since the rook
ultimate went in but never had a file (silent). The user's ElevenLabs Sound Effects take raw/RookWall_2026-12-05.wav
(1 s, prompt: "A heavy stone castle wall slamming into place: one deep punchy stone thud with a short crumble of small
rocks and dust, solid and weighty but playful, about 0.8 seconds, close and dry, no reverb tail, no voice, no music").

Where it plays (PawnRushSkillFx, UltPlay - 2D, level x effects, no runtime levelling, so the file's level is the
sound's): the rook rolling into something (RrCrash, .8), an ultimate landing at great or better (Impact, .7, pitch .8)
and a rook's support arriving (.8 x distance, pitch .7) - each on top of other layers, so a short hit without a tail.

Cut: mono (the two channels' mean; they correlate .93), from 2 ms before the hit to 0.8 s (the take has fallen ~50 dB
by then), 1 ms fade in, 0.25 s fade out. Level: the peak to -1 dBFS (the take's hit is 17 dB over its loudest
400 ms, so this puts the 400 ms at about -18 dB: -22 dB heard at .8 and the default effects .8, R654's "one-shot"
-21). Writes a .meta beside a new clip (deterministic GUID as Tools/Generators/mkmeta.py, mono PCM, no import
normalise); an existing .meta is kept.

Needs only numpy: from the repository root,
  "C:/Program Files/Blender Foundation/Blender 5.1/5.1/python/bin/python.exe" -I ArtSource/PawnRush/Sfx/bake_rook_wall.py
"""
import hashlib, os, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '../../..'))
TAKE = os.path.join(HERE, 'raw', 'RookWall_2026-12-05.wav')
OUT_REL = 'Assets/Resources/PawnRushSkillSfx/RookWall.wav'
END, FADE, PEAK_DB = .8, .25, -1.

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
  3D: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def db(v): return 20 * np.log10(v + 1e-12)


def loud(y, sr, sec):
    k = int(sec * sr)
    if len(y) <= k: return 10 * np.log10(np.mean(y ** 2) + 1e-12)
    return 10 * np.log10(np.convolve(y ** 2, np.ones(k) / k, 'valid').max() + 1e-12)


w = wave.open(TAKE)
sr, ch = w.getframerate(), w.getnchannels()
x = np.frombuffer(w.readframes(w.getnframes()), '<i2').astype(np.float64).reshape(-1, ch) / 32768.
m = x.mean(axis=1)
first = int(np.argmax(np.abs(m) > np.abs(m).max() * 10 ** (-40 / 20)))
start = max(0, first - int(.002 * sr))
y = m[start:start + int(END * sr)].copy()
r = int(.001 * sr)
y[:r] *= np.linspace(0, 1, r)
f = int(FADE * sr)
y[-f:] *= np.cos(np.linspace(0, np.pi / 2, f)) ** 2
y *= 10 ** ((PEAK_DB - db(np.abs(y).max())) / 20)

path = os.path.join(ROOT, OUT_REL)
with wave.open(path, 'wb') as o:
    o.setnchannels(1); o.setsampwidth(2); o.setframerate(sr)
    o.writeframes(np.rint(np.clip(y, -1, 1) * 32767).astype('<i2').tobytes())
mp = path + '.meta'
state = 'kept'
if not os.path.exists(mp):
    with open(mp, 'w', newline='\n') as fm:
        fm.write(META.format(g=hashlib.md5(('chessfight:' + OUT_REL).encode()).hexdigest()))
    state = 'new'
heard = 20 * np.log10(.8 * .8)
print(f'RookWall: from {start / sr:.3f} s, {len(y) / sr:.2f} s, peak {db(np.abs(y).max()):.1f}, 400 ms {loud(y, sr, .4):.1f}'
      f' (heard {loud(y, sr, .4) + heard:.1f}), 100 ms {loud(y, sr, .1):.1f} dB, meta {state}')
