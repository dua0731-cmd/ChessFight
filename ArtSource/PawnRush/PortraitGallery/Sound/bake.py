# R1083 (user 12-19: "나이트 마구간이 하는 사운드 방식으로 진행해"; the list: Docs/PawnRush/PAWN_RUSH_PORTRAIT_GALLERY_SFX.md):
# the portrait gallery's sounds, beat by beat from ① on, made as the knight stables' are (R1072). The takes are ElevenLabs
# sound effects (flow "R1083 초상화 회랑 소리" 6inbf3SFdjCJ2cs1StuZ, eleven_text_to_sound_v3, 4 takes a prompt; prompts.md)
# in raw/<kind>_<n>.mp3 (not in git: ArtSource mp3s are ignored). This script measures every take and picks one per kind
# by the numbers (the AI cannot listen), or the one picks.json names, and writes Assets/Resources/PortraitGallerySfx/
# <Name>.wav (PortraitGallerySound.cs plays them) with a .meta beside each new clip (mono, PCM, preloaded, no import
# normalise - the banquet hall's settings). Every take, trimmed the same way, goes to takes/ for listening. The design
# wants the warnings (A) picked by ear (section 6, item 8).
# The knight stables' bake.py (R1072) with this map's kinds, and loops made seamless here (the takes were asked for as
# loops but made with the generator's loop switch off): the take's end crossfaded into its start.
#   uv run --no-project --python 3.12 --with miniaudio --with numpy python -I bake.py <this folder> <project root>
import os, sys, json, wave, hashlib, numpy as np, miniaudio

S, ROOT = sys.argv[1], sys.argv[2]
sys.path.insert(0, os.path.join(ROOT, 'ArtSource/Loading/SwordPick/Sound'))
from coin2 import rings

SR = 44100
OUT_REL = 'Assets/Resources/PortraitGallerySfx'
OUT = os.path.join(ROOT, OUT_REL)
TAKES = os.path.join(S, 'takes')

# kind: (file name, loop, longest it may ring on after its loudest point (s; loops: None), starts with a build-up,
#        a ringing tone is what it is meant to have)
KINDS = {
    # ① the carried frames (design A1, B1, B3)
    'frame_carry':  ('PgFrameCarry',  True,  None, False, False),
    'frame_bump':   ('PgFrameBump',   False, .4,  False, False),
    'frame_hang':   ('PgFrameHang',   False, .25, False, False),
    # ①→② the revolving portrait door (A2, B4 - B7)
    'door_bell':    ('PgDoorBell',    False, 1.5, False, True),
    'door_turn':    ('PgDoorTurn',    True,  None, False, False),
    'door_settle':  ('PgDoorSettle',  False, .35, False, False),
    'door_shove':   ('PgDoorShove',   False, .45, False, False),
    'door_dark':    ('PgDoorDark',    False, .35, False, False),
    # ② the keepers' eye holes (A3 as the cover's slide and its latch, A4, B8 - B10)
    'eye_slide':    ('PgEyeSlide',    False, .6,  True,  False),
    'eye_latch':    ('PgEyeLatch',    False, .15, False, False),
    'eye_shut':     ('PgEyeShut',     False, .2,  False, False),
    'keeper_lantern': ('PgKeeperLantern', False, .3, False, False),
    'caught_rattle': ('PgCaughtRattle', False, .8, False, False),
    'set_down':     ('PgSetDown',     False, .4,  False, False),
    # ③ the restorer's seesaw scaffold (A5, B11 - B17)
    'plank_even':   ('PgPlankEven',   False, .2,  False, False),
    'plank_creak':  ('PgPlankCreak',  True,  None, False, False),
    'plank_jolt':   ('PgPlankJolt',   False, .4,  False, False),
    'paint_slosh':  ('PgPaintSlosh',  False, .5,  False, False),
    'restorer_steps': ('PgRestorerSteps', True, None, False, False),
    'brush_dip':    ('PgBrushDip',    False, .4,  False, False),
    'brush_stroke': ('PgBrushStroke', True,  None, False, False),
    'restorer_bump': ('PgRestorerBump', False, .35, False, False),
    # ④ the picture store's hanging racks (A6, A7, B18 - B23)
    'hook_catch':   ('PgHookCatch',   False, .3,  False, False),
    'rack_latch':   ('PgRackLatch',   False, .35, False, False),
    'rack_roll':    ('PgRackRoll',    True,  None, False, False),
    'rack_stop':    ('PgRackStop',    False, .7,  False, False),
    'hook_push':    ('PgHookPush',    False, .35, False, False),
    'rack_squeeze': ('PgRackSqueeze', False, .35, False, False),
    'rack_foot_scrape': ('PgRackFootScrape', True, None, False, False),
    'rack_scrape_off': ('PgRackScrapeOff', False, .45, False, False),
    # ⑤ the beam boards (A8, B24 - B30)
    'board_grip':   ('PgBoardGrip',   False, .35, False, False),
    'board_knock':  ('PgBoardKnock',  False, .25, False, False),   # 12-19: each hop of the gripped board
    'board_lift':   ('PgBoardLift',   False, .4,  False, False),
    'board_tip':    ('PgBoardTip',    False, .35, False, False),
    'board_swing':  ('PgBoardSwing',  False, .6,  True,  False),
    'board_lay':    ('PgBoardLay',    False, .4,  False, False),
    'cradle_glide': ('PgCradleGlide', False, .5,  False, False),
    'cradle_sway':  ('PgCradleSway',  False, 1.2, False, False),
    'spare_stack':  ('PgSpareStack',  False, .4,  False, False),
    # ⑥ the louvers (A9, B31 - B33)
    'louver_wind':  ('PgLouverWind',  False, .35, True,  False),
    'slat_flat':    ('PgSlatFlat',    False, .15, False, False),
    'slat_stand':   ('PgSlatStand',   False, .15, False, False),
    'crank_gears':  ('PgCrankGears',  True,  None, False, False),
    # ⑦ the portrait rooms (B34 - B39)
    'canvas_tear':    ('PgCanvasTear',    False, .4,  False, False),
    'box_floor_drop': ('PgBoxFloorDrop',  False, .35, False, False),
    'shreds_fall':    ('PgShredsFall',    False, .8,  False, False),
    'chute_slide':    ('PgChuteSlide',    False, .3,  False, False),
    'chute_land':     ('PgChuteLand',     False, .2,  False, False),
    'hidden_door':    ('PgHiddenDoor',    False, .35, False, False),
    # C the boards' landing knock (C1: three takes of one prompt, the best three by the numbers - SAME) and the
    # climbing loops (C2 the wooden ladders, C3 the wire racks), for the shared course sounds (Gameplay.CourseSurfaceSound)
    'wood_land':      ('PgWoodLand0',     False, .2,  False, False),
    'wood_land1':     ('PgWoodLand1',     False, .2,  False, False),
    'wood_land2':     ('PgWoodLand2',     False, .2,  False, False),
    'climb_ladder':   ('PgClimbLadder',   True,  None, False, False),
    'climb_mesh':     ('PgClimbMesh',     True,  None, False, False),
    # D the room tones (D1 - D5), the lanterns' flame (D6) and the new king's chains (D7): ElevenLabs loop-mode takes,
    # kept whole (NATIVE)
    'hall_tone':      ('PgHallTone',      True,  None, False, False),
    'passage_tone':   ('PgPassageTone',   True,  None, False, False),
    'store_tone':     ('PgStoreTone',     True,  None, False, False),
    'high_air':       ('PgHighAir',       True,  None, False, False),
    'rooms_tone':     ('PgRoomsTone',     True,  None, False, False),
    'lantern':        ('PgLantern',       True,  None, False, False),
    'king_chains':    ('PgKingChains',    True,  None, False, False),
}
DRAFTS = set()
# A kind baked from another kind's takes: (that kind, its rank by the numbers - 0 the best).
SAME = {'wood_land1': ('wood_land', 1), 'wood_land2': ('wood_land', 2)}
STEPS = set()
STEP_OUT_REL, STEP_COUNT = 'Assets/Resources/PawnRushStepSfx', 3
# Every one-shot is peak-normalised to this and every loop's RMS to LoopRms (its peak no higher than OneShotPeak);
# how loud each is heard is the code's (PortraitGallerySound's volumes).
OneShotPeak, LoopRms = -1.0, -20.0
# One-shots kept whole up to this many seconds (the bell: its second of hard ringing and the push it rings through; the keeper's rattle: a whole burst).
WHOLE = {'door_bell': 3.0, 'caught_rattle': 1.0, 'louver_wind': .6, 'canvas_tear': .9, 'shreds_fall': 3.0, 'chute_slide': 1.4, 'hidden_door': 1.3}
HEAVY = set()
# A loop's end crossfaded into its start over this many seconds; a loop is kept no longer than LoopLongest.
LoopFade, LoopLongest = .35, 6.0
# Loops made in ElevenLabs' loop mode: already seamless and as long as asked, kept whole (only their level set).
NATIVE = {'hall_tone', 'passage_tone', 'store_tone', 'high_air', 'rooms_tone', 'lantern', 'king_chains'}

# How loud each is heard, close to it, at the settings' default effects volume (PAWN_RUSH_AUDIO.md section 0; the
# design's tables); bake.py prints the AudioSource volume that gives it (`vol`), which the code's table carries.
EFFECTS = .8
HEARD = dict(frame_carry=-28, frame_bump=-22, frame_hang=-28, door_bell=-20, door_turn=-27, door_settle=-24, door_shove=-21,
             door_dark=-26, eye_slide=-25, eye_latch=-21, eye_shut=-24, keeper_lantern=-30,
             caught_rattle=-19, set_down=-22, plank_even=-26, plank_creak=-29, plank_jolt=-21,
             paint_slosh=-25, restorer_steps=-28, brush_dip=-28, brush_stroke=-30, restorer_bump=-23, hook_catch=-21, rack_latch=-22,
             rack_roll=-27, rack_stop=-21, hook_push=-25, rack_squeeze=-21, rack_foot_scrape=-30, rack_scrape_off=-21,
             board_grip=-22, board_knock=-25, board_lift=-21, board_tip=-19, board_swing=-27, board_lay=-21, cradle_glide=-29, cradle_sway=-30,
             spare_stack=-27, louver_wind=-22, slat_flat=-27, slat_stand=-30, crank_gears=-32,
             canvas_tear=-18, box_floor_drop=-20, shreds_fall=-32, chute_slide=-23, chute_land=-22, hidden_door=-21,
             wood_land=-23, wood_land1=-23, wood_land2=-23, climb_ladder=-30, climb_mesh=-30,
             hall_tone=-34, passage_tone=-34, store_tone=-34, high_air=-34, rooms_tone=-36, lantern=-38, king_chains=-34)
def loudness(y, loop):
    if loop: return db(np.sqrt((y * y).mean()))
    w = int(SR * .4)
    if len(y) <= w: return db(np.sqrt((y * y).mean()))
    c = np.cumsum(np.concatenate([[0.0], y * y]))
    return db(np.sqrt(((c[w:] - c[:-w]) / w).max()))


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


def load_mp3(p):
    d = miniaudio.decode_file(p, output_format=miniaudio.SampleFormat.FLOAT32, nchannels=1, sample_rate=SR)
    return np.frombuffer(d.samples, dtype=np.float32).astype(np.float64)


def env(x, win=0.005):
    n = max(1, int(SR * win))
    return np.sqrt(np.convolve(x * x, np.ones(n) / n, mode='same') + 1e-12)


def db(v):
    return 20 * np.log10(max(v, 1e-9))


def seamless(x, kind=None):
    if kind in NATIVE: return x.copy()
    # the take's quiet head and tail cut off (its first and last 5 % of loudness), then its end crossfaded into its start:
    # the sample after the last is the first again
    e = env(x, .05)
    on = np.where(e > e.max() * .25)[0]
    a, b = (on[0], on[-1]) if len(on) else (0, len(x))
    x = x[a:b + 1]
    x = x[:int(LoopLongest * SR) + int(LoopFade * SR)]
    f = min(int(LoopFade * SR), len(x) // 3)
    body = x[f:].copy()
    k = np.linspace(0, np.pi / 2, f)
    body[-f:] = body[-f:] * np.cos(k) + x[:f] * np.sin(k)
    return body


def measure(x, kind):
    _, loop, _, _, _ = KINDS[kind]
    if loop: x = seamless(x, kind)
    e = env(x)
    top = e.max()
    m = dict(peak=db(np.abs(x).max()), rms=db(np.sqrt((x * x).mean())), length=len(x) / SR, rings=len(rings(x)))
    if loop:
        # How steady it is (the spread of its half-second loudness, dB) and how well its end meets its start.
        w = int(SR * .5)
        parts = [db(np.sqrt((x[i:i + w] ** 2).mean())) for i in range(0, len(x) - w, w)]
        m['spread'] = float(np.std(parts)) if parts else 0.0
        k = int(SR * .02)
        m['seam'] = abs(db(np.sqrt((x[-k:] ** 2).mean())) - db(np.sqrt((x[:k] ** 2).mean())))
        m['jump'] = float(abs(x[-1] - x[0]) / max(np.abs(x).max(), 1e-9))
        spec = np.abs(np.fft.rfft(x * np.hanning(len(x))))
        f = np.fft.rfftfreq(len(x), 1 / SR)
        m['centroid'] = float((spec * f).sum() / max(spec.sum(), 1e-9))
        return m
    onset = int(np.where(e > top * 0.1)[0][0])
    hit = int(np.argmax(e))
    after = np.where(e[hit:] < top * 10 ** (-40 / 20))[0]
    m.update(onset=onset / SR, hit=hit / SR, tail=(after[0] if len(after) else len(x) - hit) / SR)
    if kind in WHOLE:
        # the share of the take's sound that the kept window (WHOLE seconds from its start) holds
        w = x[max(0, onset - int(.003 * SR)):onset + int(WHOLE[kind] * SR)]
        m['share'] = float((w * w).sum() / max((x * x).sum(), 1e-12))
    return m


def score(m, kind):
    # lower is better
    _, loop, tail, swell, ringing = KINDS[kind]
    s = 0.0
    if m['peak'] < (-45 if loop else -30): s += 100  # near silent (an ambience is quiet by nature)
    if not ringing: s += 6 * m['rings']              # a ringing tone (a beep) where none belongs
    s += .05 * max(0.0, -12 - m['peak'])             # a faint take brings its noise up when normalised
    if loop:
        s += 2 * m['spread'] + .5 * m['seam'] + 20 * m['jump']
        if m['length'] < 2.0: s += 10                # too short a loop is heard repeating
        if kind in HEAVY: s += m['centroid'] / 400
        return s
    if kind in WHOLE:
        # the window must hold the take's sound, not cut it off (the clip starts at the take's first sound), and the bell
        # must ring at once (its first stroke is the warning)
        return s + 20 * (1.0 - m['share']) + 40 * max(0.0, m['hit'] - m['onset'] - .5)
    # the clip starts at the take's first sound: what counts is how long after it the loudest point comes
    late = (m['hit'] - m['onset']) if not swell else m['onset']
    s += 40 * max(0.0, late - (.15 if swell else .04))
    s += 20 * max(0.0, m['tail'] - tail)
    s += 2 * late if not swell else 0.0
    return s


def trim(x, m, kind):
    _, loop, tail, _, _ = KINDS[kind]
    if loop:
        y = seamless(x, kind)
        y *= 10 ** (LoopRms / 20) / max(np.sqrt((y * y).mean()), 1e-9)
        top = np.abs(y).max()
        if top > 10 ** (OneShotPeak / 20): y *= 10 ** (OneShotPeak / 20) / top
        return y
    start = max(0, int(m['onset'] * SR) - int(.003 * SR))
    if kind in WHOLE:
        y = x[start:start + int(WHOLE[kind] * SR)].copy()
        fin, fout = min(len(y), int(.002 * SR)), min(len(y), int(.3 * SR))
        y[:fin] *= np.linspace(0, 1, fin)
        y[-fout:] *= np.cos(np.linspace(0, np.pi / 2, fout))
        return y * (10 ** (OneShotPeak / 20) / max(np.abs(y).max(), 1e-9))
    e = env(x)
    top = e.max()
    hit = int(np.argmax(e))
    below = np.where(e[hit:] < top * 10 ** (-48 / 20))[0]
    end = min(len(x), hit + (below[0] if len(below) else len(x) - hit) + int(.02 * SR))
    end = min(end, hit + int((tail + .25) * SR))
    y = x[start:end].copy()
    fin = min(len(y), int(.002 * SR))
    y[:fin] *= np.linspace(0, 1, fin)
    fout = min(len(y), int(.05 * SR))
    y[-fout:] *= np.cos(np.linspace(0, np.pi / 2, fout))
    return y * (10 ** (OneShotPeak / 20) / max(np.abs(y).max(), 1e-9))


def write_wav(p, y, sr=SR):
    os.makedirs(os.path.dirname(p), exist_ok=True)
    if sr != SR:
        t = np.arange(0, len(y) * sr / SR) * SR / sr
        y = np.interp(t, np.arange(len(y)), y)
    with wave.open(p, 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr)
        w.writeframes((np.clip(y, -1, 1) * 32767).astype('<i2').tobytes())


def meta(name, out_rel=OUT_REL):
    rel = f'{out_rel}/{name}.wav'
    path = os.path.join(ROOT, rel) + '.meta'
    if os.path.exists(path): return 'kept'
    g = hashlib.md5(('chessfight:' + rel).encode()).hexdigest()
    with open(path, 'w', newline='\n') as f: f.write(META.format(g=g))
    return 'new'


def folder_meta():
    path = OUT + '.meta'
    if os.path.exists(path): return
    g = hashlib.md5(('chessfight:' + OUT_REL).encode()).hexdigest()
    with open(path, 'w', newline='\n') as f:
        f.write(f'fileFormatVersion: 2\nguid: {g}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')


os.makedirs(OUT, exist_ok=True)
folder_meta()
picks_path = os.path.join(S, 'picks.json')
# picks.json: kind -> a take of its own ("3") or of another kind ("door_settle_2"); a kind left out is picked by the numbers.
chosen = json.load(open(picks_path)) if os.path.exists(picks_path) else {}
measured = {}
for kind in KINDS:
    for n in range(1, 9):
        p = os.path.join(S, 'raw', f'{kind}_{n}.mp3')
        if not os.path.exists(p): continue
        x = load_mp3(p)
        m = measure(x, kind)
        m['take'] = n
        m['score'] = round(score(m, kind), 3)
        measured[f'{kind}_{n}'] = (m, x)
        write_wav(os.path.join(TAKES, f'{kind}_{n}.wav'), trim(x, m, kind), 22050)
report = {}
for kind, (name, loop, _, _, _) in KINDS.items():
    base, rank = SAME.get(kind, (kind, 0))
    rows = [measured[k] for k in measured if k.rsplit('_', 1)[0] == base]
    if not rows and kind not in chosen: continue
    best = sorted(rows, key=lambda r: r[0]['score'])[min(rank, len(rows) - 1)] if rows else None
    want = str(chosen[kind] if kind in chosen else best[0]['take'])
    source = want if '_' in want else f'{base}_{want}'
    m, x = measured[source]
    # trimmed as this kind (another kind's take: its own length here)
    y = trim(x, measure(x, kind), kind)
    write_wav(os.path.join(OUT, name + '.wav'), y)
    loud = loudness(y, loop)
    vol = min(1.0, 10 ** ((HEARD[kind] - loud) / 20) / EFFECTS)
    report[kind] = dict(file=name, picked=source, by='picks.json' if kind in chosen else 'numbers', loop=loop,
                        length=round(len(y) / SR, 3), loudness=round(loud, 1), heard=HEARD[kind], vol=round(vol, 3),
                        takes=[{k: (round(v, 3) if isinstance(v, float) else v) for k, v in r[0].items()} for r in rows])
    print(f"{kind:14s} {source:16s} {report[kind]['by']:7s} {len(y) / SR:6.2f} s  vol {vol:.3f}  meta {meta(name)}  " +
          '  '.join(f"{r[0]['take']}:{r[0]['score']:.2f}" for r in rows))
json.dump(report, open(os.path.join(S, 'report.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
