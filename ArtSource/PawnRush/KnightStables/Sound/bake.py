# R1072 (user 12-19: "겹치는 테이크는 맵끼리 하나를 같이 써 맞는 소리는 모든 pc 에 내고 나이트 마구간 1~6번 까지 있는데 1번 부터
# 일레븐랩스에 연결해서 소리 넣어줘"; design Docs/PawnRush/PAWN_RUSH_KNIGHT_STABLES_SFX.md): the knight stables' sounds, beat by
# beat from ① on. The takes are ElevenLabs sound effects (flow "R1072 나이트 마구간 소리" yy3kvXXflMuV3keq8vWi,
# eleven_text_to_sound_v3, 4 takes a prompt; prompts.md) in raw/<kind>_<n>.mp3 (not in git: ArtSource mp3s are ignored).
# This script measures every take and picks one per kind by the numbers (the AI cannot listen), or the one picks.json
# names, and writes Assets/Resources/KnightStablesSfx/<Name>.wav (KnightStablesSound.cs plays them) with a .meta beside
# each new clip (mono, PCM, preloaded, no import normalise - the banquet hall's settings). Every take, trimmed the same
# way, goes to takes/ for listening. The design wants the warnings (A) picked by ear (section 6, item 5).
# The banquet hall's bake.py (R844) with this map's kinds.
#   uv run --no-project --python 3.12 --with miniaudio --with numpy python -I bake.py <this folder> <project root>
import os, sys, json, wave, hashlib, numpy as np, miniaudio

S, ROOT = sys.argv[1], sys.argv[2]
sys.path.insert(0, os.path.join(ROOT, 'ArtSource/Loading/SwordPick/Sound'))
from coin2 import rings

SR = 44100
OUT_REL = 'Assets/Resources/KnightStablesSfx'
OUT = os.path.join(ROOT, OUT_REL)
TAKES = os.path.join(S, 'takes')

# kind: (file name, loop, longest it may ring on after its loudest point (s; loops: None), starts with a build-up,
#        a ringing tone is what it is meant to have)
KINDS = {
    # ① the lunging knights (design A1, B2 - B6)
    'snort':        ('KsSnort',        False, .5,  False, False),
    'door_bang':    ('KsHalfDoorBang', False, .35, False, False),
    'lunge_hooves': ('KsLungeHooves',  False, .4,  False, False),
    'horse_bump':   ('KsHorseBump',    False, .35, False, False),
    'horse_hold':   ('KsHorseHold',    False, .45, False, False),
    'back_steps':   ('KsBackSteps',    False, .4,  False, False),
    # 12-19 (the user: "콧소리 마음에 안들어 시안 보여줘고 앞발 긁기도 시안만들어서 3개 보여줘"): three new snorts and three
    # hoof pawings, one prompt each (prompts.md) - drafts: trimmed into takes/ for the listening page, no game file yet
    'snortv':       ('KsSnortDraft',   False, .8,  False, False),
    'paw':          ('KsPaw',          False, .8,  False, False),
    # 12-19 (the user: "콧김은 지금 A B 3개가 다 들어가게 말의 성격마다 다르게 해 그리고 콧김 소리는 좀 작게 해줘"): the snort
    # in the game now and drafts A and B, each stall horse one of the three (KnightStablesSound); their takes are the
    # drafts' (picks.json), the first 0.9 s of each (the warning's length)
    'snort_big':    ('KsSnortBig',     False, .5,  False, False),
    'snort_angry':  ('KsSnortAngry',   False, .5,  False, False),
    # 12-19 (the user: "아 뒷걸음이네 뒷걸음 소리 시안 보여줘 바닥 건초 밟는 소리가 너무 커", then "시안 A로"): backing steps
    # with less straw; back_steps takes draft A (backv_1, picks.json)
    'backv':        ('KsBackStepsDraft', False, .4, False, False),
    # 12-19 drafts of a punchier leap and landing with dust; the user picked A of each ("도약 A, 착지 A"): leap_push
    # takes leapv_1, stomp landv_1 (picks.json)
    'leapv':        ('KsLeapPushDraft', False, .6,  False, False),
    'landv':        ('KsStompDraft',    False, .9,  False, False),
    # ②, 12-19 (the user: "다음 2번 사운드"): the hay bale stair (design A2, B7 - B10) and the loft's hatches (A3, A4, B11 - B16)
    'bale_raise':   ('KsBaleRaise',    False, .6,  True,  False),
    'bale_take':    ('KsBaleTake',     False, .4,  False, False),
    'bale_fall':    ('KsBaleFall',     False, .4,  True,  False),
    'bale_land':    ('KsBaleLand',     False, .45, False, False),
    'bale_hit':     ('KsBaleHit',      False, .35, False, False),
    'lid_rattle':   ('KsLidRattle',    False, .3,  True,  False),
    'lid_open':     ('KsLidOpen',      False, .35, False, False),
    'broom_windup': ('KsBroomWindup',  False, .2,  True,  False),
    'broom_sweep':  ('KsBroomSweep',   False, .35, False, False),
    'hay_drop':     ('KsHayDrop',      False, .8,  False, False),
    'lid_shut':     ('KsLidShut',      False, .4,  False, False),
    'broom_push':   ('KsBroomPush',    False, .25, False, False),
    'heap_fall':    ('KsHayHeapFall',  False, .5,  False, False),
    # the loft ramp's water, 12-19 (the user: "물 사운드 넣어줘 ... 그 사운드가 자연스럽게 나게"; design D4 split by place,
    # plus the churn round feet standing in it): ElevenLabs loop mode, kept whole
    'flume_well':     ('KsFlumeWell',     True,  None, False, False),
    'flume_rush':     ('KsFlumeRush',     True,  None, False, False),
    'flume_grate':    ('KsFlumeGrate',    True,  None, False, False),
    'flume_wade':     ('KsFlumeWade',     True,  None, False, False),
    # a pawn diving flat into it, then sliding down (user: "이거 다이빙 할 때도 사운드 나게 해")
    'flume_dive':     ('KsFlumeDive',     False, .6,  False, False),
    'flume_slide':    ('KsFlumeSlide',    True,  None, False, False),
    # ④ the forge chimneys (design A7, B25 - B30; user: "다 확인 4번 진행")
    'bellows_wheeze': ('KsBellowsWheeze', False, .5,  True,  False),
    'spark_gust':     ('KsSparkGust',     False, .6,  False, False),
    'chimney_puff':   ('KsChimneyPuff',   False, .45, False, False),
    'spark_hit':      ('KsSparkHit',      False, .35, False, False),
    'ember_sizzle':   ('KsEmberSizzle',   False, 1.5, False, False),
    'roof_slide':     ('KsRoofSlide',     True,  None, False, False),
    'gutter_thud':    ('KsGutterThud',    False, .4,  False, False),
    # ⑤ the tack wall (design A8, B31 - B35; user: "확인  5번 사운드")
    'tack_jingle':    ('KsTackJingle',    False, .6,  False, True),
    'tack_lift':      ('KsTackLift',      False, .4,  False, False),
    'tack_letgo':     ('KsTackLetGo',     False, .25, False, False),
    'tack_heap':      ('KsTackHeap',      False, .45, False, True),
    'tack_hang':      ('KsTackHang',      False, .25, False, True),
    'pole_swing':     ('KsPoleSwing',     False, .35, True,  False),
    # ⑥ the bucking knights (design B36, B37, B39 - B41, D11; user: "확인 6번 사운드")
    'saddle_step':    ('KsSaddleStep',    False, .3,  False, False),
    'buck':           ('KsBuckDraft1',    False, .6,  False, True),   # the first takes (cut off mid-whinny), for comparison
    # 12-19 (the user: "말 소리가 자연스럽지 않아 기존 말 소리에서 자연스럽게 끝에 이어지게 해"): whinny, kick, then its breaths
    'buckend':        ('KsBuck',          False, 1.0, False, True),
    # the rest (12-19, the user: "남은 사운드"; design C-3 C5 and D): ElevenLabs loop mode, kept whole
    'climb_tack':     ('KsClimbTack',     True,  None, False, False),
    'aisle_tone':     ('KsAisleTone',     True,  None, False, False),
    'loft_tone':      ('KsLoftTone',      True,  None, False, False),
    'yard_tone':      ('KsYardTone',      True,  None, False, False),
    'ditch_water':    ('KsDitchWater',    True,  None, False, False),
    'trough':         ('KsTrough',        True,  None, False, False),
    'forge_loop':     ('KsForgeLoop',     True,  None, False, False),
    'roof_wind':      ('KsRoofWind',      True,  None, False, False),
    'high_wind':      ('KsHighWind',      True,  None, False, False),
    'banner_flap':    ('KsBannerFlap',    True,  None, False, False),
    'lantern':        ('KsLantern',       True,  None, False, False),
    # 12-19 (the user: "남은 마구간 사운드 작업"): the bale stair's climb (a loop), B1's far horn (one call, its echo kept)
    'climb_hay':      ('KsClimbHay',      True,  None, False, False),
    'horn_distant':   ('KsHornDistant',   False, 1.0, False, True),
    'thrown':         ('KsThrown',        False, .3,  True,  False),
    'calm_bow':       ('KsCalmBow',       False, .5,  False, True),
    'idle_blow':      ('KsBuckIdleBlow',  False, .5,  False, False),
    'idle_shuffle':   ('KsBuckIdleShuffle', False, .5, False, False),
    'idle_shake':     ('KsBuckIdleShake', False, .5,  False, True),
    # drafts 12-19 (user: "풀무 썍썍 예고음이 사람 숨소리음 같이 들려"): a lever bellows pumped, coals flaring up
    'bellowsv':       ('KsBellowsDraft',  False, .5,  False, False),
    'flarev':         ('KsFlareDraft',    False, .5,  False, False),
    # ③, 12-19 (the user: "확인 3번"): the training knights (design A5, A6, B17 - B24)
    'knight_ready':   ('KsKnightReady',   False, .4,  False, False),
    'flag_snap':      ('KsFlagSnap',      False, .35, True,  False),
    'leap_push':      ('KsLeapPush',      False, .35, False, False),
    'leap_air':       ('KsLeapAir',       False, .5,  False, False),
    'flag_lower':     ('KsFlagLower',     False, .5,  False, False),
    'stomp_incoming': ('KsStompIncoming', False, .1,  True,  False),
    'stomp':          ('KsStomp',         False, .5,  False, False),
    'stomped':        ('KsStomped',       False, .35, False, False),
    'stray_buck':     ('KsStrayBuck',     False, .6,  False, False),
    'stray_rock':     ('KsStrayRock',     False, .5,  False, False),
}
DRAFTS = {'buck', 'snortv', 'paw', 'backv', 'leapv', 'landv', 'bellowsv', 'flarev'}
STEPS = set()
STEP_OUT_REL, STEP_COUNT = 'Assets/Resources/PawnRushStepSfx', 3
# Every one-shot is peak-normalised to this and every loop's RMS to LoopRms (its peak no higher than OneShotPeak);
# how loud each is heard is the code's (KnightStablesSound's volumes).
OneShotPeak, LoopRms = -1.0, -20.0
# One-shots kept whole up to this many seconds (each lasts its device's phase: the snort's warning, the two strides out,
# the backing in): only their edges are faded, and the numbers only look for a faint take and a late start.
WHOLE = {'saddle_step': .5, 'buck': 1.25, 'buckend': 2.6, 'thrown': .65, 'calm_bow': .95, 'idle_blow': .95, 'idle_shuffle': .95, 'idle_shake': .95, 'tack_jingle': .8, 'tack_lift': .8, 'pole_swing': .6, 'bellowsv': .9, 'flarev': .9, 'bellows_wheeze': .9, 'spark_gust': .9, 'ember_sizzle': 1.8, 'leap_push': 1.0, 'stomp': 1.6, 'knight_ready': .7, 'flag_snap': .6, 'leap_air': 3.0, 'flag_lower': .9, 'stomp_incoming': .8, 'stray_rock': 3.0, 'bale_raise': .8, 'lid_rattle': .6, 'broom_windup': .3, 'bale_fall': .6, 'broom_sweep': .5, 'hay_drop': 1.0, 'snort': .85, 'backv': 3.3, 'snortv': .9, 'snort_big': .9, 'snort_angry': .9, 'lunge_hooves': 1.2, 'back_steps': 3.3}
HEAVY = set()

# How loud each is heard, close to it, at the settings' default effects volume (PAWN_RUSH_AUDIO.md section 0; the
# design's tables); bake.py prints the AudioSource volume that gives it (`vol`), which the code's table carries.
EFFECTS = .8
HEARD = dict(snort=-26, snort_big=-26, snort_angry=-26, door_bang=-21, lunge_hooves=-20, horse_bump=-18, horse_hold=-26, back_steps=-26,
             bale_raise=-24, bale_take=-24, bale_fall=-22, bale_land=-19, bale_hit=-20, lid_rattle=-21, lid_open=-21,
             broom_windup=-26, broom_sweep=-23, hay_drop=-26, lid_shut=-21, broom_push=-22, heap_fall=-20,
             knight_ready=-24, flag_snap=-20, leap_push=-20, leap_air=-28, flag_lower=-28, stomp_incoming=-22, stomp=-18,
             stomped=-19, stray_buck=-20, stray_rock=-28, flume_well=-30, flume_rush=-28, flume_grate=-29, flume_wade=-27, flume_dive=-18, flume_slide=-26,
             bellows_wheeze=-21, spark_gust=-19, chimney_puff=-28, spark_hit=-19, ember_sizzle=-30, roof_slide=-24, gutter_thud=-22,
             tack_jingle=-21, tack_lift=-23, tack_letgo=-22, tack_heap=-25, tack_hang=-28, pole_swing=-30,
             saddle_step=-26, buck=-18, buckend=-18, thrown=-24, calm_bow=-28, idle_blow=-30, idle_shuffle=-30, idle_shake=-30,
             climb_tack=-27, aisle_tone=-34, loft_tone=-34, yard_tone=-34, ditch_water=-34, trough=-36, forge_loop=-30,
             roof_wind=-32, high_wind=-32, banner_flap=-36, lantern=-38, climb_hay=-27, horn_distant=-30)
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


def measure(x, kind):
    _, loop, _, _, _ = KINDS[kind]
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
        # user 11-21 "카시오페이 톱니 장난감 스러운 사운드야 묵직한 걸로해": the gears must sound heavy - the brighter, the worse
        if kind in HEAVY: s += m['centroid'] / 400
        return s
    if kind in WHOLE:
        # the window must hold the take's sound, not cut it off (the clip starts at the take's first sound)
        return s + 20 * (1.0 - m['share'])
    # the clip starts at the take's first sound: what counts is how long after it the loudest point comes
    late = (m['hit'] - m['onset']) if not swell else m['onset']
    s += 40 * max(0.0, late - (.15 if swell else .04))
    s += 20 * max(0.0, m['tail'] - tail)
    s += 2 * late if not swell else 0.0
    return s


def trim(x, m, kind):
    _, loop, tail, _, _ = KINDS[kind]
    if loop:
        y = x.copy()
        y *= 10 ** (LoopRms / 20) / max(np.sqrt((y * y).mean()), 1e-9)
        top = np.abs(y).max()
        if top > 10 ** (OneShotPeak / 20): y *= 10 ** (OneShotPeak / 20) / top
        return y
    start = max(0, int(m['onset'] * SR) - int(.003 * SR))
    if kind in WHOLE:
        y = x[start:start + int(WHOLE[kind] * SR)].copy()
        fin, fout = min(len(y), int(.002 * SR)), min(len(y), int(.03 * SR))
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
# picks.json: kind -> a take of its own ("3") or of another kind ("iris_warn_2"); a kind left out is picked by the numbers.
chosen = json.load(open(picks_path)) if os.path.exists(picks_path) else {}
# ② (12-19): takes that are more than the one event. FIRST: the lid takes knock two or three times - only the first
# knock and its ring (until 0.15 s under -40 dB of the take's top). AROUND: the bale taken off its pile rustles for 4 -
# 5 s - only (before, after) seconds round its loudest moment, faded in.
FIRST = {'lid_open', 'lid_shut'}
AROUND = {'bale_take': (.25, .45), 'stray_buck': (.3, .5), 'leapv': (.04, .96), 'landv': (.27, 1.33)}


def first_event(x, kind):
    if kind not in FIRST and kind not in AROUND: return x
    n = int(SR * .02)
    e = np.sqrt(np.convolve(x * x, np.ones(n) / n, 'same') + 1e-12)
    top = e.max()
    if kind in AROUND:
        b, a = AROUND[kind]
        k = int(np.argmax(e))
        y = x[max(0, k - int(b * SR)):k + int(a * SR)].copy()
        f = int(.01 * SR)
        y[:f] *= np.linspace(0, 1, f)
        return y
    i0 = int(np.argmax(e > top * 10 ** (-12 / 20)))
    quiet, run = top * 10 ** (-40 / 20), int(.15 * SR)
    below = e < quiet
    for j in range(i0, len(x) - run):
        if below[j] and below[j:j + run].all(): return x[:j + run // 3]
    return x


measured = {}
for kind in KINDS:
    for n in range(1, 9):
        p = os.path.join(S, 'raw', f'{kind}_{n}.mp3')
        if not os.path.exists(p): continue
        x = first_event(load_mp3(p), kind)
        m = measure(x, kind)
        m['take'] = n
        m['score'] = round(score(m, kind), 3)
        measured[f'{kind}_{n}'] = (m, x)
        write_wav(os.path.join(TAKES, f'{kind}_{n}.wav'), trim(x, m, kind), 22050)
report = {}
for kind, (name, loop, _, _, _) in KINDS.items():
    rows = [measured[k] for k in measured if k.rsplit('_', 1)[0] == kind]
    if kind in DRAFTS:
        report[kind] = dict(file=name, draft=True, takes=[{k: (round(v, 3) if isinstance(v, float) else v) for k, v in r[0].items()} for r in rows])
        continue
    if kind in STEPS:
        # the best few, each its own step clip (peak -1 dB; the step code sets their level)
        best = sorted(rows, key=lambda r: r[0]['score'])[:STEP_COUNT]
        for i, (m, x) in enumerate(best):
            write_wav(os.path.join(ROOT, STEP_OUT_REL, f'{name}{i}.wav'), trim(x, m, kind))
            print(f"{kind:14s} take {m['take']} -> {STEP_OUT_REL}/{name}{i}.wav  meta {meta(f'{name}{i}', STEP_OUT_REL)}")
        report[kind] = dict(file=name + '0..', picked=[f"{kind}_{r[0]['take']}" for r in best], by='numbers', loop=False,
                            takes=[{k: (round(v, 3) if isinstance(v, float) else v) for k, v in r[0].items()} for r in rows])
        continue
    # (a kind with no takes of its own takes another kind's, from picks.json)
    best = min(rows, key=lambda r: r[0]['score']) if rows else None
    want = str(chosen[kind] if kind in chosen else best[0]['take'])
    if '+' in want:
        # takes mixed (user 11-26 "빼기 1번 2번 혼합"): each trimmed as it would be alone, laid so their loudest moments
        # meet, summed and normalised again
        parts = []
        for w in want.split('+'):
            src = w if '_' in w else f'{kind}_{w}'
            mm, xx = measured[src]
            parts.append(trim(xx, measure(xx, kind), kind))
        hits = [int(np.argmax(env(p))) for p in parts]
        lead = max(hits)
        length = max(lead - h + len(p) for p, h in zip(parts, hits))
        y = np.zeros(length)
        for p, h in zip(parts, hits):
            y[lead - h:lead - h + len(p)] += p
        y *= 10 ** (OneShotPeak / 20) / max(np.abs(y).max(), 1e-9)
        source = kind + '_' + want
    else:
        source = want if '_' in want else f'{kind}_{want}'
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
