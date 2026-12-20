# R1098 (user 12-19: "나이트 마구간이랑 왕실 초상화 사운드 작업이랑 같이 1번 부터 시작"; the list:
# Docs/PawnRush/PAWN_RUSH_ROYAL_CLOCK_TOWER_SFX.md): the royal clock tower's sounds, beat by beat from ① on, made as the
# knight stables' (R1072) and the portrait gallery's (R1083) are. The takes are ElevenLabs sound effects (flow "R1098 왕실
# 시계탑 소리" cDvFHH5DkelD3DAnCcSf, eleven_text_to_sound_v3, 4 takes a prompt; prompts.md) in raw/<kind>_<n>.mp3 (not in
# git: ArtSource mp3s are ignored). This script measures every take and picks one per kind by the numbers (the AI cannot
# listen), or the one picks.json names, and writes Assets/Resources/RoyalClockTowerSfx/<Name>.wav (RoyalClockTowerSound.cs
# plays them) with a .meta beside each new clip (mono, PCM, preloaded, no import normalise - the banquet hall's settings).
# Every take, trimmed the same way, goes to takes/ for listening. The tick and the tock (A1) are the user's to pick by ear.
# The portrait gallery's bake.py with this map's kinds; it prints each one-shot's lead (its loudest point after the clip's
# start), which the code uses to land a swelling sound's peak on its moment (the lens's whoosh on the tick).
#   uv run --no-project --python 3.12 --with miniaudio --with numpy python -I bake.py <this folder> <project root>
import os, sys, json, wave, hashlib, numpy as np, miniaudio

S, ROOT = sys.argv[1], sys.argv[2]
sys.path.insert(0, os.path.join(ROOT, 'ArtSource/Loading/SwordPick/Sound'))
from coin2 import rings

SR = 44100
OUT_REL = 'Assets/Resources/RoyalClockTowerSfx'
OUT = os.path.join(ROOT, OUT_REL)
TAKES = os.path.join(S, 'takes')

# kind: (file name, loop, longest it may ring on after its loudest point (s; loops: None), starts with a build-up,
#        a ringing tone is what it is meant to have)
KINDS = {
    # ① the pendulum pit (design A1, B1 - B4)
    'tick':             ('CtTick',            False, .12, False, True),
    'tock':             ('CtTock',            False, .15, False, True),
    'lens_swoosh':      ('CtLensSwoosh',      False, .6,  True,  False),
    'sand_draught':     ('CtSandDraught',     False, .5,  True,  False),   # swells with the lens's passing
    'lens_hit':         ('CtLensHit',         False, .35, False, True),
    'suspension_creak': ('CtSuspensionCreak', False, .3,  False, False),
    # ② the winding drums (A2, B5 - B9) and their floors' landings (C3, C4)
    'crank_grip':       ('CtCrankGrip',       False, .35, False, False),
    'drum_wind':        ('CtDrumWind',        False, None, False, False),
    'drum_stop':        ('CtDrumStop',        False, .3,  False, False),
    'drum_jolt':        ('CtDrumJolt',        False, .25, False, False),
    'weight_rise':      ('CtWeightRise',      False, None, False, False),
    'weight_lower':     ('CtWeightLower',     False, None, False, False),
    'drum_land':        ('CtDrumLand0',       False, .3,  False, True),
    'drum_land1':       ('CtDrumLand1',       False, .3,  False, True),
    'drum_land2':       ('CtDrumLand2',       False, .3,  False, True),
    'brass_land':       ('CtBrassLand0',      False, .3,  False, True),
    'brass_land1':      ('CtBrassLand1',      False, .3,  False, True),
    'brass_land2':      ('CtBrassLand2',      False, .3,  False, True),
    # beat 2-3, the oiler (A3, B10 - B12) and the pawn's climb of his ladders (C6)
    'oiler_step':       ('CtOilerLadder',     False, .4,  False, False),
    'oiler_climb':      ('CtOilerClimb',      True,  None, False, False),
    'oiler_knock':      ('CtOilerKnock',      False, .3,  False, False),
    'oil_drip':         ('CtOilDrip',         False, .1,  False, False),
    # beat 3, the great bell (A4, B13 - B16), the frame beams' climb (C8) and the bell roof (C5)
    'hammer_notch1':    ('CtHammerNotch1',    False, .35, True,  False),   # the wheel's whirr, then the pawl's clack
    'hammer_notch2':    ('CtHammerNotch2',    False, .35, True,  False),
    'bell_strike':      ('CtBellStrike',      False, 6.0, False, True),
    'frame_shake':      ('CtFrameShake',      False, 1.0, False, False),
    'shaken_off':       ('CtShakenOff',       False, .3,  False, False),
    'grit_fall':        ('CtGritFall',        False, 1.2, False, False),
    'climb_beam':       ('CtClimbBeam',       True,  None, False, False),
    'roof_slide':       ('CtRoofSlide0',      False, 1.0, False, False),
    # beat 3-4, the louvre window (A5, B17 - B19, C7), and beat 4, the noon chime hammers (B20 - B24) and their net (C2)
    'louvre_cord':      ('CtLouvreCord',      False, .5,  False, False),
    'louvre_open':      ('CtLouvreOpen',      False, .3,  False, False),
    'louvre_shut':      ('CtLouvreShut',      False, .4,  False, False),
    'louvre_drop':      ('CtLouvreDrop',      False, .3,  False, False),
    'climb_louvre':     ('CtClimbLouvre',     True,  None, False, False),
    'lever_creak':      ('CtLeverCreak',      False, .3,  False, False),
    'catch_slip':       ('CtCatchSlip',       False, .15, False, False),
    'lever_swing':      ('CtLeverSwing',      False, .3,  True,  False),
    'chime':            ('CtChime',           False, 5.5, False, True),
    'catch_gold':       ('CtCatchGold',       False, .25, False, True),
    'net_land':         ('CtNetLand0',        False, .6,  False, False),
    'net_land1':        ('CtNetLand1',        False, .6,  False, False),
    'net_land2':        ('CtNetLand2',        False, .6,  False, False),
    # beat 5, the chasing minute hand (A6, B25 - B27)
    'hand_warn':        ('CtHandWarn',        False, .35, False, False),
    'hand_step':        ('CtHandStep',        False, .4,  False, False),
    'spade_scrape':     ('CtSpadeScrape',     False, .45, False, False),
    'hand_swept':       ('CtHandSwept',       False, .45, False, False),
    # D the ambience (12-19, "확인 다음 사운드"): one room tone per part of the tower (D1, D2, D4 - D8, RoyalClockTowerAmbience,
    # 2D) and the going train's whir at the escapement (D3, 3D). ElevenLabs loop-mode takes, kept whole.
    'pit_tone':         ('CtPitTone',         True,  None, False, False),
    'machine_tone':     ('CtMachineTone',     True,  None, False, False),
    'going_train':      ('CtGoingTrain',      True,  None, False, False),
    'loft_tone':        ('CtLoftTone',        True,  None, False, False),
    'belfry_wind':      ('CtBelfryWind',      True,  None, False, False),
    'yard_tone':        ('CtYardTone',        True,  None, False, False),
    'dial_wind':        ('CtDialWind',        True,  None, False, False),
    'bridge_tone':      ('CtBridgeTone',      True,  None, False, False),
    # E the crows on the roofs (12-20, PLAN.md 17: "옥상에 비둘기 같은 연출 메모 적어 둔거 있어 시작해"; RoyalClockTowerCrows):
    # one crow's caw (all four takes: the crow that calls picks one), the flock's take-off, one crow landing.
    'crow_caw':         ('CtCrowCaw0',        False, 1.2, False, False),
    'crow_caw1':        ('CtCrowCaw1',        False, 1.2, False, False),
    'crow_caw2':        ('CtCrowCaw2',        False, 1.2, False, False),
    'crow_caw3':        ('CtCrowCaw3',        False, 1.2, False, False),
    'crow_takeoff':     ('CtCrowTakeOff',     False, 2.5, False, False),
    'crow_land':        ('CtCrowLand',        False, .6,  False, False),
}
DRAFTS = set()
# A kind baked from another kind's takes: (that kind, its rank by the numbers - 0 the best).
SAME = {'drum_land1': ('drum_land', 1), 'drum_land2': ('drum_land', 2), 'brass_land1': ('brass_land', 1), 'brass_land2': ('brass_land', 2), 'net_land1': ('net_land', 1), 'net_land2': ('net_land', 2),
        'crow_caw1': ('crow_caw', 1), 'crow_caw2': ('crow_caw', 2), 'crow_caw3': ('crow_caw', 3)}
STEPS = set()
# Every one-shot is peak-normalised to this and every loop's RMS to LoopRms (its peak no higher than OneShotPeak);
# how loud each is heard is the code's (RoyalClockTowerSound's volumes).
OneShotPeak, LoopRms = -1.0, -20.0
# Kept whole for this many seconds from the first sound: the wind and the weight's rise last the 4 s wind, its fall the 2 s rest;
# the bell rings on to the next strike (7.5 s), the roof's slide is the slate scrape until the pawn is off it.
WHOLE = {'crow_takeoff': 2.8, 'drum_wind': 4.0, 'weight_rise': 4.0, 'weight_lower': 2.0, 'bell_strike': 7.0, 'roof_slide': 1.2, 'chime': 6.0}
# Steady sounds: no loudest moment is wanted early.
STEADY = {'drum_wind', 'weight_rise', 'weight_lower', 'roof_slide'}
# A swelling sound's build-up kept no longer than this (s before its loudest point; faded in): the draught over the sand
# lies under every tick, 2.5 s apart, so it must not fill the gap.
LEADMAX = {'sand_draught': .45, 'lens_swoosh': .75, 'hammer_notch1': .9, 'hammer_notch2': .9, 'lever_swing': .4, 'louvre_cord': .25, 'louvre_drop': .2,
           'hand_warn': .15, 'spade_scrape': .25}
HEAVY = set()
LoopFade, LoopLongest = .35, 6.0
NATIVE = {'oiler_climb', 'climb_ladder', 'climb_beam', 'climb_louvre',
          'pit_tone', 'machine_tone', 'going_train', 'loft_tone', 'belfry_wind', 'yard_tone', 'dial_wind', 'bridge_tone'}   # loop-mode takes: already seamless, kept whole

# How loud each is heard, close to it, at the settings' default effects volume (PAWN_RUSH_AUDIO.md section 0; the
# design's tables); bake.py prints the AudioSource volume that gives it (`vol`), which the code's table carries.
EFFECTS = .8
HEARD = dict(tick=-20, tock=-20, lens_swoosh=-24, sand_draught=-28, lens_hit=-18, suspension_creak=-32,
             crank_grip=-22, drum_wind=-28, drum_stop=-24, drum_jolt=-23, weight_rise=-32, weight_lower=-34,
             drum_land=-23, drum_land1=-23, drum_land2=-23, brass_land=-23, brass_land1=-23, brass_land2=-23,
             oiler_step=-23, oiler_climb=-30, oiler_knock=-20, oil_drip=-34, climb_ladder=-27, hammer_notch1=-21,
             hammer_notch2=-21, bell_strike=-18, frame_shake=-22, shaken_off=-19, grit_fall=-32, climb_beam=-27, roof_slide=-24,
             louvre_cord=-22, louvre_open=-22, louvre_shut=-21, louvre_drop=-22, climb_louvre=-27, lever_creak=-26,
             catch_slip=-21, lever_swing=-23, chime=-19, catch_gold=-26, net_land=-23, net_land1=-23, net_land2=-23,
             hand_warn=-21, hand_step=-21, spade_scrape=-22, hand_swept=-19,
             pit_tone=-34, machine_tone=-34, going_train=-36, loft_tone=-34, belfry_wind=-32, yard_tone=-34, dial_wind=-32,
             bridge_tone=-34, crow_caw=-20, crow_caw1=-20, crow_caw2=-20, crow_caw3=-20, crow_takeoff=-22, crow_land=-26)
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
        if kind in STEADY:
            # how even the kept window is (the spread of its half-second loudness, dB): a steady wind, not a burst
            h = int(SR * .5)
            parts = [db(np.sqrt((w[i:i + h] ** 2).mean())) for i in range(0, len(w) - h, h)]
            m['spread'] = float(np.std(parts)) if parts else 0.0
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
        return s + 20 * (1.0 - m['share']) + (2 * m['spread'] if kind in STEADY else 40 * max(0.0, m['hit'] - m['onset'] - .5))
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
    fin_s = .002
    if kind in LEADMAX and hit - start > int(LEADMAX[kind] * SR):
        start, fin_s = hit - int(LEADMAX[kind] * SR), .15
    y = x[start:end].copy()
    fin = min(len(y), int(fin_s * SR))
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
# `steps` as the third argument (12-20): cut the floors' steps only (below), leaving every other clip as it is.
STEPS_ONLY = len(sys.argv) > 3 and sys.argv[3] == 'steps'
for kind in ({} if STEPS_ONLY else KINDS):
    for n in range(1, 9):
        p = os.path.join(S, 'raw', f'{kind}_{n}.mp3')
        if not os.path.exists(p): continue
        x = load_mp3(p)
        m = measure(x, kind)
        m['take'] = n
        m['score'] = round(score(m, kind), 3)
        measured[f'{kind}_{n}'] = (m, x)
        write_wav(os.path.join(TAKES, f'{kind}_{n}.wav'), trim(x, m, kind), 22050)
report_path = os.path.join(S, 'report.json')
report = json.load(open(report_path, encoding='utf-8')) if STEPS_ONLY and os.path.exists(report_path) else {}
for kind, (name, loop, _, _, _) in ({} if STEPS_ONLY else KINDS).items():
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
    loud = loudness(y, loop or kind in STEADY)   # a steady one: its RMS, as a loop
    lead = 0.0 if loop else int(np.argmax(env(y))) / SR   # the loudest point after the clip's start
    vol = min(1.0, 10 ** ((HEARD[kind] - loud) / 20) / EFFECTS)
    report[kind] = dict(file=name, picked=source, by='picks.json' if kind in chosen else 'numbers', loop=loop,
                        length=round(len(y) / SR, 3), loudness=round(loud, 1), heard=HEARD[kind], vol=round(vol, 3), lead=round(lead, 3),
                        takes=[{k: (round(v, 3) if isinstance(v, float) else v) for k, v in r[0].items()} for r in rows])
    print(f"{kind:14s} {source:16s} {report[kind]['by']:7s} {len(y) / SR:6.2f} s  vol {vol:.3f}  lead {lead:.3f}  meta {meta(name)}  " +
          '  '.join(f"{r[0]['take']}:{r[0]['score']:.2f}" for r in rows))


# C-1 (12-20, the royal kitchen's CourseSurfaceSound.step): the floors' own steps, cut one by one out of the walking takes
# (raw/brass_walk_<n>.mp3 - the bearing blocks' brass caps; raw/drum_walk_<n>.mp3 - the winding drums' hollow backs) as
# ArtSource/PawnRush/RoyalKitchen/Sound/bake.py cuts its barrel steps: the STEP_COUNT that stand out most kept, each
# matched to one 50 ms loudness (StepLoud; RoyalClockTowerSound's step gain 0.5 sets them about the dry steps' -26 dB)
# -> CtBrassStep0 .. / CtDrumStep0 .. (PawnRushStepSfx plays them walking and running).
STEP_COUNT, STEP_LONGEST, STEP_SHORTEST, StepLoud = 6, .22, .1, -20.0
STEP_KINDS = {'brass_walk': 'CtBrassStep', 'drum_walk': 'CtDrumStep'}


def short_db(y, span=.05):
    k = int(span * SR)
    if len(y) <= k: return db(np.sqrt((y ** 2).mean()))
    return 10 * np.log10(np.convolve(y ** 2, np.ones(k) / k, 'valid').max() + 1e-12)


def steps_in(m, longest):
    hop = int(.005 * SR)
    e = np.array([np.sqrt((m[i:i + hop] ** 2).mean()) for i in range(0, len(m) - hop, hop)])
    d = 20 * np.log10(e + 1e-9)
    floor = np.percentile(d, 20)
    peaks = []
    for i in range(8, len(d) - 1):
        lo, hi = max(0, i - 16), min(len(d), i + 17)
        if d[i] < d[lo:hi].max() or d[i] < floor + 10: continue
        if d[max(0, i - 8):i].min() > d[i] - 6: continue
        if peaks and i - peaks[-1] < 16: continue
        peaks.append(i)
    onsets = []
    for p in peaks:
        j = p
        while j > 0 and d[j - 1] > d[p] - 20 and p - j < 12: j -= 1
        onsets.append(j * hop)
    out = []
    for n, on in enumerate(onsets):
        nxt = onsets[n + 1] if n + 1 < len(onsets) else len(m)
        a = max(0, on - int(.003 * SR))
        b = min(nxt - int(.01 * SR), on + int(longest * SR))
        if b - a < int(.04 * SR): continue
        y = m[a:b].copy()
        f = min(len(y) // 3, int(.04 * SR))
        y[-f:] *= np.linspace(1, 0, f) ** 2
        y[:int(.001 * SR)] *= np.linspace(0, 1, int(.001 * SR))
        out.append((a / SR, y))
    return out


for walk, stem in STEP_KINDS.items():
    cuts = []
    for n in range(1, 9):
        p = os.path.join(S, 'raw', f'{walk}_{n}.mp3')
        if os.path.exists(p): cuts += [(n, t, y) for t, y in steps_in(load_mp3(p), STEP_LONGEST)]
    cuts = [c for c in cuts if len(c[2]) >= STEP_SHORTEST * SR]   # a cut cut short by the next onset is a fragment
    if not cuts: continue
    cuts.sort(key=lambda c: -short_db(c[2]))
    kept = []
    for i, (n, t, y) in enumerate(cuts[:STEP_COUNT]):
        y = y * 10 ** ((StepLoud - short_db(y)) / 20)
        top = np.abs(y).max()
        if top > 10 ** (OneShotPeak / 20): y *= 10 ** (OneShotPeak / 20) / top
        write_wav(os.path.join(OUT, f'{stem}{i}.wav'), y)
        kept.append([f'{walk}_{n}', round(t, 3), round(len(y) / SR, 3), round(short_db(y), 1)])
        print(f"{walk:14s} take {n} at {t:.2f} s -> {stem}{i}.wav  {len(y) / SR:.2f} s  {short_db(y):.1f} dB  meta {meta(f'{stem}{i}')}")
    print(f"{walk:14s} {len(cuts)} steps found in the takes")
    report[walk] = dict(file=stem + '0..', kept=kept, by='numbers')
json.dump(report, open(os.path.join(S, 'report.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
