# R1184: puts the drafts the user picked by ear (12-25, the listening page's numbers; hover again the same day: 5) into the game: Resources/UiSound/Menu<Kind>.wav
# and, for a new clip, its .meta (deterministic GUID as Tools/Generators/mkmeta.py; an existing .meta is kept).
# The drafts are cut and leveled by drafts_r1184.py (run that first; its takes lie in drafts_R1184/, on the PC that made them).
#   python -I ArtSource/Lobby/UiSound/pick_r1184.py [another root to write into]
import hashlib, os, sys, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = sys.argv[1] if len(sys.argv) > 1 else os.path.normpath(os.path.join(HERE, '../../..'))
OUT = 'Assets/Resources/UiSound'
# kind: (the clip's name, the take picked, or another kind's draft by its file name)
PICKS = dict(
    hover=('Hover', 5), click=('Click', 1), tab=('Tab', 1), open=('Open', 6), close=('Close', 3), toggle=('Toggle', 4),
    confirm=('Confirm', 1), item=('Item', 3), land=('Land', 7), page=('Page', 3), message=('Message', 5), invite=('Invite', 5),
    startnet=('StartNet', 4), startsword=('StartSword', 4), flight=('Flight', 3), modestamp=('ModeStamp', 4),
    partyjoin=('PartyJoin', 4), partyleave=('PartyLeave', 2), buy=('Buy', 2), wear=('Wear', 2), error=('Error', 2), gamestart=('GameStart', 'hover_11'))
# curtainclose 1 and curtainopen 2 were picked too, then taken out (user 12-25: "씬 넘어 가는 장면은 아무 소리 없는게 좋아").
# As in the page's sequences: under 매칭 시작's own sound, which it must not cover.
# gamestart: the title's 클릭해서 시작 as it is clicked (user 12-25: "클릭해서 시작 진짜 클릭을 해야 11번 사운드가 나는 거고"). Drawn
# as a hover it was leveled for one; a flick of air has no hit, so it is raised to a click's level over the title's music.
GAIN = dict(startnet=.75, startsword=.75, gamestart=3.8)
META = open(os.path.join(HERE, 'bake_notify.py'), encoding='utf-8').read().split('META = """')[1].split('"""')[0]

for kind, (name, n) in PICKS.items():
    w = wave.open(os.path.join(HERE, 'drafts_R1184', f'{n if isinstance(n, str) else f"{kind}_{n}"}.wav'))
    x = np.frombuffer(w.readframes(w.getnframes()), '<i2').astype(np.float64) * GAIN.get(kind, 1)
    rel = f'{OUT}/Menu{name}.wav'
    path = os.path.join(ROOT, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, 'wb') as o:
        o.setnchannels(1); o.setsampwidth(2); o.setframerate(w.getframerate())
        o.writeframes(np.rint(x).astype('<i2').tobytes())
    if not os.path.exists(path + '.meta'):
        with open(path + '.meta', 'w', newline='\n') as m:
            m.write(META.replace('{{', '{').replace('}}', '}').replace('{g}', hashlib.md5(('chessfight:' + rel).encode()).hexdigest()))
    print(f'{rel} <- {kind} {n}: {len(x) / w.getframerate():.2f} s, peak {20 * np.log10(np.abs(x).max() / 32768):.1f} dB')
