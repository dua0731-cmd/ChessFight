"""R1020 (user 12-05, "전부 적용시켜줘"): three notices for MenuSound, from the user's own ElevenLabs takes in raw_R1014/
(prompts in Docs/PawnRush/PAWN_RUSH_AUDIO.md section 20):

  MenuMatchFound  a match found (NetworkRuntime, as the match starts loading from the lobby or the practice yard): a
                  rising glassy chime arpeggio with a sparkle - the user had the first prompt's wooden click taken out
                  ("둔탁한 소리는 UI 소리라서 안어울려")
  MenuMessage     a chat line or a friend's 1:1 line while that chat is shut (ChatBox, LobbyFriendChat): a soft marimba tap
  MenuInvite      a party invite card coming up (NetworkHudView.SetInvite): a two-note brass and bell flourish

Each is made mono (the two channels' mean, or the louder one where they are not alike: the invite's correlate -0.15
and would cancel), cut from 2 ms before its first sample over 1/16 of its peak to 30 ms after its last over 1/300 (as
PawnRushSkillSfx.Prepare cuts), 1 ms fade in and FADE out, then set by its loudest 100 ms to LOUD - against the menu
sounds already there (bake.py; loudest 100 ms: MenuOpen -12.8, MenuClose -15.3, MenuConfirm -22.6, MenuClick -24.1 dB)
- with the peak held under -1 dBFS. MenuSound plays them at the settings' 버튼 소리 volume.

R1142 adds MenuGoal, a challenge reached (NetworkHudView.GoalShow), from raw_R1142/MenuGoal.wav: the first of five ElevenLabs
drafts, the user's pick (PAWN_RUSH_AUDIO.md section 21). A take that is not on this PC is passed over, its clip left as it is.

Writes Assets/Resources/UiSound/<name>.wav and, for a new clip, its .meta (deterministic GUID as
Tools/Generators/mkmeta.py, the same import as the other menu sounds); an existing .meta is kept.
Needs only numpy: from the repository root,
  python -I ArtSource/Lobby/UiSound/bake_notify.py
"""
import hashlib, os, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '../../..'))
RAW = 'raw_R1014'
OUT_REL = 'Assets/Resources/UiSound'

# R1184 (user 12-25): only the match-found chime and the challenge's stay in the game; the others have new ones (pick_r1184.py).
# Take a name in here when its new take is to go into the game.
KEPT = {'MenuMatchFound', 'MenuGoal'}

# name: loudest 100 ms (dBFS), fade out (s)
CLIPS = {
    'MenuMatchFound': dict(loud=-15., fade=.25),
    'MenuMessage': dict(loud=-20., fade=.12),
    'MenuInvite': dict(loud=-16., fade=.25),
    'MenuGoal': dict(loud=-15., fade=.35, raw='raw_R1142'),
}

META = """fileFormatVersion: 2
guid: {g}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 44100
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


def db(v): return 20 * np.log10(v + 1e-12)


def loud(y, sr, sec):
    k = min(len(y), int(sec * sr))
    return 10 * np.log10(np.convolve(y ** 2, np.ones(k) / k, 'valid').max() + 1e-12)


print('name\tchannels\tcut_s\tlength_s\tloud100_dB\tloud400_dB\tpeak_dB\tmeta')
for name, c in CLIPS.items():
    take = os.path.join(HERE, c.get('raw', RAW), name + '.wav')
    if not os.path.exists(take):
        print(f'{name}\tno take ({take})')
        continue
    w = wave.open(take)
    sr, ch = w.getframerate(), w.getnchannels()
    x = np.frombuffer(w.readframes(w.getnframes()), '<i2').astype(np.float64).reshape(-1, ch) / 32768.
    if ch == 1: m, how = x[:, 0], 'mono'
    else:
        corr = np.corrcoef(x[:, 0], x[:, 1])[0, 1]
        if corr >= .2: m, how = x.mean(axis=1), f'mid ({corr:.2f})'
        else:
            louder = int((x[:, 1] ** 2).sum() > (x[:, 0] ** 2).sum())
            m, how = x[:, louder], f'{"LR"[louder]} ({corr:.2f})'
    a = np.abs(m)
    top = a.max()
    first = int(np.argmax(a > top / 16))
    last = len(m) - 1 - int(np.argmax(a[::-1] > top / 300))
    start, end = max(0, first - int(.002 * sr)), min(len(m), last + int(.03 * sr))
    y = m[start:end].copy()
    r = int(.001 * sr)
    y[:r] *= np.linspace(0, 1, r)
    f = min(len(y), int(c['fade'] * sr))
    y[-f:] *= np.cos(np.linspace(0, np.pi / 2, f)) ** 2
    y *= 10 ** ((c['loud'] - loud(y, sr, .1)) / 20)
    if np.abs(y).max() > 10 ** (-1 / 20): y *= 10 ** (-1 / 20) / np.abs(y).max()
    rel = f'{OUT_REL if name in KEPT else "ArtSource/Lobby/UiSound/retired"}/{name}.wav'
    os.makedirs(os.path.dirname(os.path.join(ROOT, rel)), exist_ok=True)
    path = os.path.join(ROOT, rel)
    with wave.open(path, 'wb') as o:
        o.setnchannels(1); o.setsampwidth(2); o.setframerate(sr)
        o.writeframes(np.rint(np.clip(y, -1, 1) * 32767).astype('<i2').tobytes())
    state = 'kept'
    if name in KEPT and not os.path.exists(path + '.meta'):
        with open(path + '.meta', 'w', newline='\n') as fm:
            fm.write(META.format(g=hashlib.md5(('chessfight:' + rel).encode()).hexdigest()))
        state = 'new'
    print(f'{name}\t{how}\t{start / sr:.3f}-{end / sr:.3f}\t{len(y) / sr:.2f}\t{loud(y, sr, .1):.1f}\t{loud(y, sr, .4):.1f}'
          f'\t{db(np.abs(y).max()):.1f}\t{state}')
