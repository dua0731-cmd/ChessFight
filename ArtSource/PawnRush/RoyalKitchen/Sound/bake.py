# R1097 (user 12-19: "나이트 마구간이랑 왕실 초상화 사운드 작업이랑 같이 1번 부터 시작"; the list:
# Docs/PawnRush/PAWN_RUSH_ROYAL_KITCHEN_SFX.md): the royal kitchen's sounds, beat by beat from ① on, the knight stables'
# way (ArtSource/PawnRush/KnightStables/Sound/bake.py, itself the banquet hall's R844). The takes are ElevenLabs sound
# effects (flow "R1097 왕궁 주방 소리" MJI92LYa3FgxFZjV8iiX, eleven_text_to_sound_v3, 4 takes a prompt; prompts.md) in
# raw/<kind>_<n>.mp3 (not in git: ArtSource mp3s are ignored). This script measures every take and picks one per kind by
# the numbers (the AI cannot listen), or the one picks.json names, and writes Assets/Resources/RoyalKitchenSfx/<Name>.wav
# (RoyalKitchenSound.cs plays them) with a .meta beside each new clip (mono, PCM, preloaded, no import normalise). Every
# take, trimmed the same way, goes to takes/ for listening. The list wants the warnings (A) picked by ear (section 6, 7).
#   uv run --no-project --python <a uv Python 3.12> --with miniaudio --with numpy python -I bake.py <this folder> <project root>
import os, sys, io, time, json, wave, hashlib, numpy as np, miniaudio

S, ROOT = sys.argv[1], sys.argv[2]
sys.path.insert(0, os.path.join(ROOT, 'ArtSource/Loading/SwordPick/Sound'))
from coin2 import rings

SR = 44100
OUT_REL = 'Assets/Resources/RoyalKitchenSfx'
OUT = os.path.join(ROOT, OUT_REL)
TAKES = os.path.join(S, 'takes')

# kind: (file name, loop, longest it may ring on after its loudest point (s; loops: None), starts with a build-up,
#        a ringing tone is what it is meant to have)
KINDS = {
    # ① the plate racks (design A1, A2, B1 - B7)
    'wet_drip':          ('RkWetPlateDrip',    False, .5,  False, False),
    'plate_lean':        ('RkPlateLean',       False, .25, False, True),
    'handful_pull':      ('RkHandfulPull',     False, .4,  False, True),
    'handful_knock':     ('RkHandfulKnock',    False, .35, False, True),
    'plate_crash':       ('RkPlateCrash',      False, .45, False, True),
    'plate_crash_stone': ('RkPlateCrashStone', False, .45, False, True),
    'plate_shatter_stone': ('RkPlateShatterStone', False, .9, False, True),   # 12-19: the last tier's plates break
    'plate_roll':        ('RkPlateRoll',       False, .35, False, True),
    'plate_roll_stone':  ('RkPlateRollStone',  False, .5,  False, True),
    'plate_hit':         ('RkPlateHit',        False, .35, False, True),
    'wet_plate_in':      ('RkWetPlateIn',      False, .3,  False, True),
    'wet_plate_push':    ('RkWetPlatePush',    False, .25, False, False),
    # ② the pot drums and the brushes (design A3, A4, B8 - B15; 12-20 - B13 is one of B12's swings since the brush scrubs
    #   to and fro across its gap)
    'crank_swap':        ('RkCrankSwap',       False, .8,  False, True),
    'brush_swing':       ('RkBrushSwing',      False, .35, True,  False),
    'drum_roll':         ('RkDrumRoll',        True,  None, False, True),
    'drum_stop':         ('RkDrumStop',        False, .45, False, True),
    'drum_start':        ('RkDrumStart',       False, .6,  True,  True),
    'crank_gear':        ('RkCrankGear',       True,  None, False, True),
    'brush_scrub':       ('RkBrushScrub',      False, .5,  False, False),   # 12-20: replaced by brush_sweep (DRAFTS)
    # 12-20 (the user: "솔로 닦을 때 사운드가 안맞아 1번 닦을 때 사운드는 여러번 슥삭슥삭 거려"): brush_scrub's takes scrub four
    # times in 0.8 s - one swing of the brush wants one sweep: new 1 s takes, the one-stroke ones picked (STROKES)
    'brush_sweep':       ('RkBrushScrub',      False, .5,  True,  False),
    'brush_out':         ('RkBrushOut',        False, .5,  True,  False),
    'brush_hit':         ('RkBrushHit',        False, .35, False, True),
    'barrel_land':       ('RkBarrelLand',      False, .3,  False, True),
    # ②→③ the pump handle (12-20, the user: "확인 다음 사운드"; design A5, B16 - B21)
    'pump_low':          ('RkPumpLow',         False, .4,  False, True),
    'pump_up':           ('RkPumpUp',          False, .5,  True,  True),
    'pump_spout':        ('RkPumpSpout',       False, .5,  False, False),
    'pump_top':          ('RkPumpTop',         False, .45, False, True),
    'pump_throw':        ('RkPumpThrow',       False, .25, True,  False),
    'pump_down':         ('RkPumpDown',        False, .5,  True,  True),
    'ring_strap':        ('RkRingStrap',       False, .25, False, True),
    # ③ the choppers (12-20; design A6, B22 - B27) and the worktable's chopping blocks (C2)
    'knife_ring':        ('RkKnifeRing',       False, .6,  True,  True),
    'chop':              ('RkChop',            False, .25, False, True),
    'knife_lift':        ('RkKnifeLift',       False, .3,  True,  False),
    'leek_sweep':        ('RkLeekSweep',       False, .5,  False, False),
    'knife_graze':       ('RkKnifeGraze',      False, .35, False, True),
    'knife_wedge':       ('RkKnifeWedge',      False, .4,  False, True),
    'knife_shake':       ('RkKnifeShake',      False, .3,  True,  False),
    'board_land':        ('RkBoardLand',       False, .25, False, True),
    # ③→④ the carried boards (12-20; design A7, B28 - B34)
    'board_grip':        ('RkBoardGrip',       False, .5,  False, True),
    'board_lift':        ('RkBoardLift',       False, .8,  True,  False),
    'board_carry':       ('RkBoardCarry',      False, 3.0, True,  False),
    'board_rise':        ('RkBoardRise',       False, .7,  True,  False),
    'board_tip':         ('RkBoardTip',        False, .8,  False, False),
    'soup_splash':       ('RkSoupSplash',      False, .7,  False, False),
    'pot_fall':          ('RkPotFall',         False, .6,  False, False),
    # B44 - B46 (12-20): a pawn falling into the ash pit, onto the burners, into the smoke over the hearth / the box in front of a spit rack
    'ash_fall':          ('RkAshPitFall',      False, .6,  False, False),
    'burner_fall':       ('RkBurnerFall',      False, .5,  False, False),
    'smoke_fall':        ('RkSmokeFall',       False, .6,  False, False),
    'board_set_down':    ('RkBoardSetDown',    False, .35, False, True),
    # ④ the pans (12-20; design A8, B35 - B39) and the range's iron plate (C1)
    'pan_build':         ('RkPanBuild',        False, .3,  True,  False),
    'pan_flick':         ('RkPanFlick',        False, .6,  False, False),
    'pan_land':          ('RkPanLand',         False, .3,  False, True),
    'pan_toss':          ('RkPanToss',         False, .4,  True,  False),
    'pan_simmer':        ('RkPanSimmer',       True,  None, False, False),
    'saucier_pan':       ('RkSaucierPan',      False, .5,  False, False),
    'iron_land':         ('RkIronLand',        False, .3,  False, True),
    # ⑤ the loose roasts (12-20; no warning - the list's B40 - B43) and the roasts' backs (C3)
    'roast_swing':       ('RkRoastSwing',      False, .55, False, True),
    'roast_throw':       ('RkRoastThrow',      False, .3,  True,  False),
    'fire_flare':        ('RkFireFlare',       False, 1.2, True,  False),
    'roast_baste':       ('RkRoastBaste',      False, .5,  False, False),
    'roast_land':        ('RkRoastLand',       False, .3,  False, False),
    # C (12-20): the copper pot stair's landing (its steps are cut out of copper_walk below) and the riser pipe's climbing loop
    'copper_land':       ('RkCopperLand',      False, .4,  False, True),
    'pipe_climb':        ('RkClimbPipe',       True,  None, False, False),
    # D (12-20): the kitchen's bed of sound - loops, the hearth's pops, the two cooks' cycles and the serving lift
    'kitchen_tone':      ('RkKitchenTone',     True,  None, False, False),
    'hearth_roar':       ('RkHearthRoar',      True,  None, False, False),
    'hearth_pop':        ('RkHearthPop',       False, .3,  False, False),
    'fat_drip':          ('RkFatDrip',         True,  None, False, False),
    'ash_loop':          ('RkAshPitLoop',      True,  None, False, False),
    'stock_pot':         ('RkStockPot',        True,  None, False, False),
    'sink_water':        ('RkSinkWater',       True,  None, False, False),
    # 12-20 (the user: "설거지 하는 행동이랑 사운드가 안맞아"): his scrub and his rinse apart, each at its moment of the 4 s cycle
    'washer_scrub':      ('RkWasherScrub',     False, 2.0, False, False),
    'washer_rinse':      ('RkWasherRinse',     False, 1.2, False, False),
    'keeper_rake':       ('RkKeeperRake',      False, 4.8, False, False),
    'range_heat':        ('RkRangeHeat',       True,  None, False, False),
    'serving_lift':      ('RkServingLift',     False, 2.0, False, False),
    'banquet_above':     ('RkBanquetAbove',    True,  None, False, False),
}
DRAFTS = {'brush_scrub'}
# kinds that must be one stroke: every separate loud burst past the first costs (the count is in the report)
STROKES = {'brush_sweep'}
STEPS = set()
STEP_OUT_REL, STEP_COUNT = 'Assets/Resources/PawnRushStepSfx', 3
# Every one-shot is peak-normalised to this and every loop's RMS to LoopRms (its peak no higher than OneShotPeak);
# how loud each is heard is the code's (RoyalKitchenSound's volumes).
OneShotPeak, LoopRms = -1.0, -20.0
# One-shots kept whole up to this many seconds (each lasts its device's phase: the drip the warning's 0.6 s, the rolls
# their roll): only their edges are faded, and the numbers only look for a faint take and a late start.
WHOLE = {'wet_drip': .6, 'handful_pull': .5, 'plate_roll': .35, 'plate_roll_stone': .7,
         'crank_swap': .8, 'brush_scrub': .8, 'brush_sweep': .8,   # ②: the swap the warning's 0.8 s, a scrub one swing (0.8 s) - each cut round its moment first (AROUND)
         'pump_up': 2.0, 'pump_spout': 2.6, 'pump_down': 1.0,      # ②→③: the handle's rise (2 s), the spout's pour (2.6 s), its fall (1 s)
         'knife_ring': .7, 'leek_sweep': .7,       # ③: the blade's ring (the glint's 0.7 s), the sweep (0.7 s)
         'board_carry': 3.2, 'board_tip': 1.0, 'board_lift': 1.0,   # ③→④: over the ash pit (3.2 s), the slide (1 s), the lift (1 s)
         'pan_build': 1.7, 'saucier_pan': .5,                     # ④: the fire's swell (1.7 s, ending at its peak), the saucier's toss and catch
         'fire_flare': 1.4,
         'washer_scrub': 2.0, 'washer_rinse': 1.2, 'keeper_rake': 4.8, 'serving_lift': 2.0}   # D: the cooks' cycles kept whole (4 s, 4.8 s), the lift (2 s)                                       # ⑤: the hearth's flare (the effect's 1.4 s)
# kinds kept as several takes, the best few by the numbers, each its own clip <File>0 .. (a landing that varies)
MULTI = {'barrel_land': 3, 'chop': 4, 'board_land': 3, 'iron_land': 3, 'roast_land': 3, 'copper_land': 3, 'hearth_pop': 4}   # ③: four chops turned in a row of strokes
HEAVY = {'drum_roll', 'crank_gear'}

# How loud each is heard, close to it, at the settings' default effects volume (PAWN_RUSH_AUDIO.md section 0; the
# list's tables); bake.py prints the AudioSource volume that gives it (`vol`), which the code's table carries.
EFFECTS = .8
HEARD = dict(wet_drip=-24, plate_lean=-22, handful_pull=-23, handful_knock=-21, plate_crash=-20, plate_crash_stone=-20, plate_shatter_stone=-19,
             plate_roll=-24, plate_roll_stone=-24, plate_hit=-19, wet_plate_in=-21, wet_plate_push=-22,
             crank_swap=-21, brush_swing=-23, drum_roll=-30, drum_stop=-22, drum_start=-21, crank_gear=-32,
             brush_scrub=-22, brush_sweep=-22, brush_out=-28, brush_hit=-19, barrel_land=-22,
             pump_low=-21, pump_up=-22, pump_spout=-24, pump_top=-19, pump_throw=-22, pump_down=-25, ring_strap=-26,
             knife_ring=-22, chop=-20, knife_lift=-28, leek_sweep=-27, knife_graze=-19, knife_wedge=-19, knife_shake=-22, board_land=-22,
             board_grip=-24, board_lift=-22, board_carry=-30, board_rise=-23, board_tip=-23, soup_splash=-20, pot_fall=-19, ash_fall=-19, burner_fall=-20, smoke_fall=-22, board_set_down=-24,
             pan_build=-21, pan_flick=-19, pan_land=-23, pan_toss=-19, pan_simmer=-32, saucier_pan=-30, iron_land=-22,
             roast_swing=-18, roast_throw=-22, fire_flare=-20, roast_baste=-26, roast_land=-22,
             copper_land=-22, pipe_climb=-27,
             kitchen_tone=-34, hearth_roar=-28, hearth_pop=-26, fat_drip=-32, ash_loop=-32, stock_pot=-30, sink_water=-34, washer_scrub=-31, washer_rinse=-29,
             keeper_rake=-28, range_heat=-34, serving_lift=-30, banquet_above=-40)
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
    if kind in STROKES:
        m['strokes'] = strokes(x[int(m['onset'] * SR):int((m['onset'] + WHOLE.get(kind, len(x) / SR)) * SR)])
    if kind in WHOLE:
        # the share of the take's sound that the kept window (WHOLE seconds from its start) holds
        w = x[max(0, onset - int(.003 * SR)):onset + int(WHOLE[kind] * SR)]
        m['share'] = float((w * w).sum() / max((x * x).sum(), 1e-12))
    return m


def strokes(x):
    """How many separate loud bursts (within 12 dB of the loudest, a 6 dB dip between them) x holds, 20 ms steps."""
    k = int(.02 * SR)
    d = np.array([db(np.sqrt((x[i:i + k] ** 2).mean())) for i in range(0, len(x) - k, k // 2)])
    if len(d) < 3: return 1
    top, peaks = d.max(), []
    for i in range(1, len(d) - 1):
        if d[i] >= d[i - 1] and d[i] >= d[i + 1] and d[i] > top - 12:
            if not peaks or d[peaks[-1]:i].min() < min(d[peaks[-1]], d[i]) - 6: peaks.append(i)
            elif d[i] > d[peaks[-1]]: peaks[-1] = i
    return max(1, len(peaks))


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
    if kind in STROKES: s += 15 * max(0, m['strokes'] - 1)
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
    buf = io.BytesIO()
    with wave.open(buf, 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr)
        w.writeframes((np.clip(y, -1, 1) * 32767).astype('<i2').tobytes())
    data = buf.getvalue()
    # 12-20: an open Unity re-importing the folder holds a file now and then (Errno 22) - a clip that has not changed is
    # left alone, one that has is tried again for a few seconds
    if os.path.exists(p) and open(p, 'rb').read() == data: return
    for attempt in range(20):
        try:
            with open(p, 'wb') as f: f.write(data)
            return
        except OSError:
            if attempt == 19: raise
            time.sleep(.5)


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
# takes that are more than the one event (none here yet): FIRST - only the first knock; AROUND - (before, after) round the
# loudest moment, faded in.
FIRST = set()
AROUND = {'plate_lean': (.12, .4),   # the takes roll in for 1 - 2 s before their clunk: only the clunk
          # ② (12-20): the takes run 2 - 6 s with their moment late in them - only round it
          'crank_swap': (.45, .35), 'brush_swing': (.4, .15), 'drum_stop': (.08, .5), 'drum_start': (.25, .45),
          'brush_scrub': (.15, .65), 'brush_out': (.3, .35), 'brush_hit': (.03, .35)}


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
    if kind in MULTI:
        best = sorted(rows, key=lambda r: r[0]['score'])[:MULTI[kind]]
        vols = []
        for i, (m, x) in enumerate(best):
            y = trim(x, m, kind)
            write_wav(os.path.join(OUT, f'{name}{i}.wav'), y)
            vols.append(min(1.0, 10 ** ((HEARD[kind] - loudness(y, loop)) / 20) / EFFECTS))
            print(f"{kind:14s} take {m['take']} -> {name}{i}.wav  vol {vols[-1]:.3f}  meta {meta(f'{name}{i}')}")
        report[kind] = dict(file=name + '0..', picked=[f"{kind}_{r[0]['take']}" for r in best], by='numbers', loop=False,
                            vol=round(float(np.median(vols)), 3),
                            takes=[{k: (round(v, 3) if isinstance(v, float) else v) for k, v in r[0].items()} for r in rows])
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


# ② (12-20) the drums' insides: steps in a hollow wet barrel (the list's C-1 BarrelFloor), cut one by one out of the
# barrel_walk takes as ArtSource/PawnRush/Sfx/bake_saddle.py cuts its steps, the BARREL_STEPS that stand out most kept, each
# matched to one 50 ms loudness (StepLoud, about the saddle's: RoyalKitchenSound's BarrelStepGain 0.5 sets them about the
# dry steps' -26 dB) -> RkBarrelStep0 .. (CourseSurfaceSound.step, PawnRushStepSfx plays them walking and running).
BARREL_STEPS, STEP_LONGEST, StepLoud = 6, .22, -20.0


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


# ④ (12-20) the range's front strip and the pans: steps on riveted iron plate (the list's C-1 IronFloor), cut the same way
# out of the iron_walk takes -> RkIronStep0 .. (RoyalKitchenSound's IronStepGain).
def high_pass(x, hz):
    # the take's rumble under `hz` taken out (a 40 Hz-wide ramp, in the spectrum): some takes carry a slow offset that
    # outweighs the steps and is what steps_in and short_db would find (⑤ roast_slap, 12-20: 93 - 99 % under 80 Hz)
    X = np.fft.rfft(x - x.mean())
    f = np.fft.rfftfreq(len(x), 1 / SR)
    X *= np.clip((f - (hz - 40)) / 40, 0, 1)
    return np.fft.irfft(X, len(x))


def cut_steps(take, out, hp=0):
    cuts = []
    for n in range(1, 9):
        p = os.path.join(S, 'raw', f'{take}_{n}.mp3')
        if not os.path.exists(p): continue
        x = load_mp3(p)
        if hp: x = high_pass(x, hp)
        cuts += [(n, t, y) for t, y in steps_in(x, STEP_LONGEST)]
    if not cuts: return
    cuts.sort(key=lambda c: -short_db(c[2]))
    cuts = cuts[:BARREL_STEPS]
    kept = []
    for i, (n, t, y) in enumerate(cuts):
        y = y * 10 ** ((StepLoud - short_db(y)) / 20)
        top = np.abs(y).max()
        if top > 10 ** (OneShotPeak / 20): y *= 10 ** (OneShotPeak / 20) / top
        write_wav(os.path.join(OUT, f'{out}{i}.wav'), y)
        kept.append([f'{take}_{n}', round(t, 3), round(len(y) / SR, 3), round(short_db(y), 1)])
        print(f"{take:14s} take {n} at {t:.2f} s -> {out}{i}.wav  {len(y) / SR:.2f} s  {short_db(y):.1f} dB  meta {meta(f'{out}{i}')}")
    report[take] = dict(file=out + '0..', kept=kept, by='numbers')


cut_steps('barrel_walk', 'RkBarrelStep')
cut_steps('iron_walk', 'RkIronStep')
cut_steps('copper_walk', 'RkCopperStep')   # C (12-20): the copper pot stair
# ⑤ (12-20) the roasts' greasy backs (the list's C-1 RoastFloor). The user: "고기 밟았을 떄 풀 소리가 나" - the roast_walk
# takes are 48 - 63 % over 4 kHz (a rustle: grass), the re-taken roast_slap ones have nothing between 80 and 1500 Hz but a
# little hiss. The roast landings (roast_land) are a meaty thump, 37 - 86 % in 80 - 300 Hz as the barrel steps the user
# took (81 %): each landing take's first StepHead s is one step -> RkRoastStep0 - 3.
StepHead = .16


def cut_heads(take, out):
    kept = []
    for n in range(1, 9):
        p = os.path.join(S, 'raw', f'{take}_{n}.mp3')
        if not os.path.exists(p): continue
        x = high_pass(load_mp3(p), 60)
        e = np.abs(x)
        on = int(np.argmax(e > e.max() * .1))
        y = x[max(0, on - int(.003 * SR)):on + int(StepHead * SR)].copy()
        f = int(.05 * SR)
        y[-f:] *= np.linspace(1, 0, f) ** 2
        y[:int(.001 * SR)] *= np.linspace(0, 1, int(.001 * SR))
        y = y * 10 ** ((StepLoud - short_db(y)) / 20)
        top = np.abs(y).max()
        if top > 10 ** (OneShotPeak / 20): y *= 10 ** (OneShotPeak / 20) / top
        i = len(kept)
        write_wav(os.path.join(OUT, f'{out}{i}.wav'), y)
        kept.append([f'{take}_{n}', round(on / SR, 3), round(len(y) / SR, 3), round(short_db(y), 1)])
        print(f"{take:14s} take {n} at {on / SR:.2f} s -> {out}{i}.wav  {len(y) / SR:.2f} s  {short_db(y):.1f} dB  meta {meta(f'{out}{i}')}")
    report[out] = dict(file=out + '0..', kept=kept, by='the landing takes\' heads')


cut_heads('roast_land', 'RkRoastStep')
for i in range(4, 6):   # the six cut from roast_walk before
    for ext in ('.wav', '.wav.meta'):
        old = os.path.join(OUT, f'RkRoastStep{i}{ext}')
        if os.path.exists(old): os.remove(old)
json.dump(report, open(os.path.join(S, 'report.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
