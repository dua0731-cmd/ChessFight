"""R1014 (12-05): the match result music, the user's two ElevenLabs Music takes in raw/ (prompts in
Docs/PawnRush/PAWN_RUSH_AUDIO.md section 9: a comedic brass band victory fanfare, 12 s, and a gentle "better luck
next time" sting, 10 s, the race music's band) -> Assets/Resources/ResultMusic/Victory.wav and Defeat.wav, which
Game/ResultMusic plays once on the Pawn Rush result scenes and at Sword Fight's result.

ResultMusic measures a clip's RMS over its first 30 s when it loads and sets the code gain that plays it at the other
music's level (-28 dBFS at the default music volume), but that gain stops at 1.5 and the source's volume at 1: a take
quieter than about -26 dB RMS would play under the others. So a quiet take is raised to QUIET_TO (-22 dB RMS, the
peak held under -1 dBFS; the defeat take came at -29.9 dB RMS, peak -9.3), a loud one is left. And the silence around the music is
cut away - 10 ms kept before the first sound, the tail cut where it has fallen 60 dB under the take's loudest 250 ms,
with a 50 ms fade - since silence in the clip would lower its RMS and play the music too loud. Stereo is kept (the
victory take is wide: its two channels correlate only 0.44).

Writes a .meta beside a new clip (deterministic GUID as Tools/Generators/mkmeta.py): decompressed on load, so
ResultMusic can read the samples (GetData cannot read a compressed-in-memory or streamed clip), Vorbis 0.8, 2D,
no import normalise. An existing .meta is kept.

Needs only numpy: from the repository root,
  "C:/Program Files/Blender Foundation/Blender 5.1/5.1/python/bin/python.exe" -I ArtSource/ResultMusic/bake.py
"""
import hashlib, os, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '../..'))
OUT_REL = 'Assets/Resources/ResultMusic'
OUT = os.path.join(ROOT, OUT_REL)

TAKES = {
    'Victory': 'Victory_2026-12-05.wav',
    'Defeat': 'Defeat_2026-12-05.wav',
}
LEAD = .01       # kept before the first sound (s)
TAIL_DB = 60.    # the tail ends where the music has fallen this far under its loudest 250 ms
FADE = .05       # fade over the last 50 ms (s)
QUIET_TO = -22.  # a take quieter than this (dB RMS) is raised to it, its peak kept under -1 dBFS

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
    compressionFormat: 1
    quality: 0.8
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""

FOLDER_META = """fileFormatVersion: 2
guid: {g}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def guid(rel): return hashlib.md5(('chessfight:' + rel).encode()).hexdigest()


def meta(rel, body):
    path = os.path.join(ROOT, rel) + '.meta'
    if os.path.exists(path): return 'kept'
    with open(path, 'w', newline='\n') as f: f.write(body.format(g=guid(rel)))
    return 'new'


def db(v): return 20 * np.log10(v + 1e-12)


def window_db(m, sr, sec):
    """Loudness (dB RMS) of each `sec` window, stepped by 10 ms."""
    k, hop = int(sec * sr), int(.01 * sr)
    p = np.convolve(m ** 2, np.ones(k) / k, 'valid')[::hop]
    return 10 * np.log10(p + 1e-12), hop


os.makedirs(OUT, exist_ok=True)
print(f'folder meta: {meta(OUT_REL, FOLDER_META)}')
print('name\tcut_s\tlength_s\traised_dB\tRMS_dB(first 30 s)\tpeak_dB\tcode gain\tmeta')
for name, take in TAKES.items():
    w = wave.open(os.path.join(HERE, 'raw', take))
    sr, ch = w.getframerate(), w.getnchannels()
    x = np.frombuffer(w.readframes(w.getnframes()), '<i2').astype(np.float64).reshape(-1, ch) / 32768.
    m = x.mean(axis=1)
    first = int(np.argmax(np.abs(m) > np.abs(m).max() * 10 ** (-40 / 20)))
    start = max(0, first - int(LEAD * sr))
    loud, hop = window_db(m, sr, .25)
    above = np.nonzero(loud > loud.max() - TAIL_DB)[0]
    end = min(len(m), above[-1] * hop + int(.25 * sr))
    y = x[start:end].copy()
    f = int(FADE * sr)
    y[-f:] *= (np.cos(np.linspace(0, np.pi / 2, f)) ** 2)[:, None]
    r = int(.001 * sr)
    y[:r] *= np.linspace(0, 1, r)[:, None]
    now = db(np.sqrt(np.mean(y[:sr * 30] ** 2)))
    raised = max(0., min(QUIET_TO - now, -1. - db(np.abs(y).max())))
    y *= 10 ** (raised / 20)
    path = os.path.join(OUT, name + '.wav')
    with wave.open(path, 'wb') as o:
        o.setnchannels(ch); o.setsampwidth(2); o.setframerate(sr)
        o.writeframes(np.rint(np.clip(y, -1, 1) * 32767).astype('<i2').tobytes())
    head = y[:sr * 30]
    rms = np.sqrt(np.mean(head ** 2))
    gain = float(np.clip(.0398 / (rms * .7), .05, 1.5))   # ResultMusic.Level: TargetRms / (rms x DefaultMusic)
    print(f'{name}\t{start / sr:.3f}-{end / sr:.3f}\t{len(y) / sr:.2f}\t{raised:.1f}\t{db(rms):.1f}\t{db(np.abs(y).max()):.1f}'
          f'\t{gain:.3f}\t{meta(OUT_REL + "/" + name + ".wav", META)}')
