# R1120 (user 12-27: "작업 방법은 세공실 처럼 1번 2번 이런식으로 작업 한다 시작해"; the list:
# Docs/PawnRush/PAWN_RUSH_ROYAL_ICE_POND_SFX.md): the royal ice pond's sounds, sign by sign. The takes are ElevenLabs sound
# effects (flow "R1120 왕실 얼음 연못 소리" MqMgW3jsduZ9ARiiGQq2, eleven_text_to_sound_v3, 4 takes a prompt; prompts.md,
# sessions.txt) in raw/<kind>_<n>.mp3 (not in git: ArtSource mp3s are ignored). This script measures every take and picks by
# the numbers (the AI cannot listen), or what picks.json names ({"chute_slide": 3}), and writes
# Assets/Resources/RoyalIcePondSfx/<Name>.wav (RoyalIcePondSound.cs plays them) with a .meta beside each new clip. Every
# take, trimmed the same way, goes to takes/ for listening. The royal jewel workshop's bake.py with this map's kinds.
#   uv run --no-project --python <a uv Python 3.12+> --with miniaudio --with numpy python -I bake.py <this folder> <project root> [kinds,|steps]
import os, sys, json, wave, hashlib, numpy as np, miniaudio

S, ROOT = sys.argv[1], sys.argv[2]
sys.path.insert(0, os.path.join(ROOT, 'ArtSource/Loading/SwordPick/Sound'))
from coin2 import rings

SR = 44100
OUT_REL = 'Assets/Resources/RoyalIcePondSfx'
OUT = os.path.join(ROOT, OUT_REL)
TAKES = os.path.join(S, 'takes')

# kind: (file name, loop, longest it may ring on after its loudest point (s; loops: None), starts with a build-up,
#        a ringing tone is what it is meant to have)
KINDS = {
    # sign 1, the sled hill: the snowy slabs, the snowy boards and the thick ice underfoot (A1, A3, A4), the chute (C1 - C3)
    'stone_land':    ('IpStoneLand0',    False, .25, False, True),
    'chute_land':    ('IpChuteLand0',    False, .3,  False, True),
    'ice_land':      ('IpIceLand0',      False, .55, False, True),
    'chute_slide':   ('IpChuteSlide',    True,  None, False, False),
    'chute_spray':   ('IpChuteSpray0',   False, .6,  False, False),
    'chute_trickle': ('IpChuteTrickle0', False, 1.0, True,  False),
    # sign 2, the ice saws: the warning (B2), the strip cracking before it opens (B3), blade, cut and wheels (C4 - C6), the stop
    # (C8), the strip splitting, churning and freezing shut (C9 - C11), the chips (C12), a tick underfoot (C13), the shove (C14)
    'saw_warn':      ('IpSawWarn',       False, .3,  True,  True),
    'strip_crack':   ('IpStripCrack0',   False, .4,  False, False),
    'saw_spin':      ('IpSawSpin',       True,  None, False, False),   # (its first four whine at 1 kHz)
    'saw_cut':       ('IpSawCut',        True,  None, False, False),
    'saw_roll':      ('IpSawRoll',       True,  None, False, False),
    'saw_stop':      ('IpSawStop',       False, .5,  False, True),
    'strip_split':   ('IpStripSplit0',   False, .7,  False, False),
    'strip_churn':   ('IpStripChurn',    True,  None, False, False),
    'strip_shut':    ('IpStripShut0',    False, .5,  False, True),
    'chip_rain':     ('IpChipRain',      True,  None, False, False),
    'strip_tick':    ('IpStripTick0',    False, .2,  False, True),
    'saw_shove':     ('IpSawShove',      False, .35, False, True),
    # and falling into the pond (D2 over the shared splash, D3 while afloat)
    'ice_clink':     ('IpIceClink0',     False, .6,  False, True),
    'water_float':   ('IpWaterFloat0',   False, .65, True,  False),   # over before the pawn is taken back (1.5 s)
    # sign 3, the skating carousel and its windmill: the handle's coming (B8), axle, hanger, grab, ride, letting go, the arm's
    # snow (C15 - C20), the sails, the gears, the snow off them (C21 - C23)
    'handle_come':   ('IpHandleCome',    False, .25, True,  True),
    'carousel_turn': ('IpCarouselTurn',  True,  None, False, True),
    'hanger_creak':  ('IpHangerCreak0',  False, .35, True,  True),
    'handle_grab':   ('IpHandleGrab',    False, .4,  False, True),
    'handle_ride':   ('IpHandleRide',    True,  None, False, False),
    'handle_let':    ('IpHandleLet',     False, .5,  False, True),
    'arm_snow':      ('IpArmSnow0',      False, .55, False, False),
    'mill_sail':     ('IpMillSail0',     False, .8,  True,  False),
    'mill_gear':     ('IpMillGear',      True,  None, False, True),
    'mill_snow':     ('IpMillSnow0',     False, .4,  False, False),
    # sign 4, the floes and the pavilion's eave snow: floe and snow underfoot (A5, A6), the lattice climbed (A10, A11), the
    # warnings (B4, B7), the floe's dip, bob and lapping (C24 - C26), cart, plough, snow and its water (C27 - C30), the knock
    # (C31), the paddle wheels (C32 - C34), the vane (C35)
    'floe_land':     ('IpFloeLand0',     False, .4,  False, True),
    'snow_land':     ('IpSnowLand0',     False, .35, False, False),
    'climb_lattice': ('IpClimbLattice',  True,  None, False, True),
    'eave_warn':     ('IpEaveWarn',      False, .25, True,  True),
    'floe_tip':      ('IpFloeTip',       False, .5,  True,  True),
    'floe_dip':      ('IpFloeDip0',      False, .6,  False, False),
    'floe_bob':      ('IpFloeBob0',      False, .55, True,  False),
    'floe_lap':      ('IpFloeLap',       True,  None, False, False),
    'sweep_roll':    ('IpSweepRoll',     True,  None, False, True),
    'sweep_scrape':  ('IpSweepScrape',   True,  None, False, False),
    'eave_pour':     ('IpEavePour',      True,  None, False, False),
    'eave_splash':   ('IpEaveSplash',    True,  None, False, False),
    'snow_knock':    ('IpSnowKnock',     False, .4,  False, False),
    'paddle_slap':   ('IpPaddleSlap0',   False, .4,  False, False),
    'paddle_drip':   ('IpPaddleDrip',    True,  None, False, False),
    'paddle_axle':   ('IpPaddleAxle',    False, .6,  True,  True),
    'vane_creak':    ('IpVaneCreak0',    False, .4,  True,  True),
    # sign 5, the glaze bridge: the two carts' warnings (B5, B6), the ice water (C36 - C41), the carts on their rails
    # (C42 - C45), the sand and the ice it breaks (C46 - C50)
    'glaze_warn':    ('IpGlazeWarn',     False, .6,  True,  True),
    'sand_warn':     ('IpSandWarn',      False, .3,  True,  False),
    'flap_open':     ('IpFlapOpen',      False, .45, False, True),
    'slush_pour':    ('IpSlushPour',     False, 1.3, True,  False),
    'ice_wave':      ('IpIceWave',       False, .7,  True,  False),
    'glaze_set':     ('IpGlazeSet0',     False, .4,  True,  False),
    'wave_hit':      ('IpWaveHit',       False, .5,  False, False),
    'flap_shut':     ('IpFlapShut',      False, .5,  False, True),
    'glaze_roll':    ('IpGlazeRoll',     True,  None, False, True),
    'glaze_stop':    ('IpGlazeStop',     False, .4,  False, True),
    'glaze_winch':   ('IpGlazeWinch',    True,  None, False, True),
    'glaze_home':    ('IpGlazeHome',     False, .35, False, True),
    'sand_pour':     ('IpSandPour',      False, .7,  True,  False),
    'ice_heave':     ('IpIceHeave0',     False, .45, False, False),
    'plate_fall':    ('IpPlateFall0',    False, .5,  False, True),
    'bridge_spill':  ('IpBridgeSpill0',  False, .9,  True,  False),
    'disc_down':     ('IpDiscDown',      False, 1.1, True,  False),
    # sign 6, the ice house's avalanche: its warning (B1), the slide, the wedge, over the roof's end, into the water, the pawn
    # under it, the last lumps (C51 - C56)
    'slide_warn':    ('IpSlideWarn',     False, .5,  True,  False),
    'slide_crack':   ('IpSlideCrack',    False, .45, False, False),   # the warning's first instant: the packed snow splitting
    'slide_run':     ('IpSlideRun',      False, .7,  True,  False),
    'slide_wedge':   ('IpSlideWedge0',   False, .6,  False, False),
    'slide_pour':    ('IpSlidePour',     False, 1.3, True,  False),
    'slide_splash':  ('IpSlideSplash',   False, 1.4, True,  False),
    'slide_catch':   ('IpSlideCatch',    False, .4,  False, False),
    'slide_settle':  ('IpSlideSettle0',  False, .3,  False, False),   # one lump each: the code rolls them to a stop
    # sign 7, the tower (C57)
    'tower_creak':   ('IpTowerCreak0',   False, .5,  True,  True),
    # the place itself (E1 - E14; E2, E4 and E11 use clips the game has)
    'bowl_tone':     ('IpBowlTone',      True,  None, False, False),
    'gust':          ('IpGust0',         False, 1.6, True,  False),
    'brash':         ('IpBrash0',        False, .45, False, True),
    'ice_groan':     ('IpIceGroan0',     False, 1.5, True,  True),
    'shaft_water':   ('IpShaftWater',    True,  None, False, False),
    'market':        ('IpMarket',        True,  None, False, True),
    'cocoa_steam':   ('IpCocoaSteam',    True,  None, False, False),
    'santa_bells':   ('IpSantaBells',    True,  None, False, True),
    'lantern':       ('IpLantern0',      False, .5,  False, True),
    'fir_snow':      ('IpFirSnow0',      False, .6,  True,  False),
    'yard_tone':     ('IpYardTone',      True,  None, False, False),
}
# kinds kept as several clips <File>0 .. : their best takes by the numbers
MULTI = {'stone_land': 3, 'chute_land': 3, 'ice_land': 3, 'chute_spray': 2, 'chute_trickle': 2,
         'strip_crack': 4, 'strip_split': 4, 'strip_shut': 3, 'strip_tick': 3, 'ice_clink': 3, 'water_float': 2,
         'hanger_creak': 3, 'arm_snow': 2, 'mill_sail': 2, 'mill_snow': 2,
         'floe_land': 3, 'snow_land': 3, 'floe_dip': 3, 'floe_bob': 2, 'paddle_slap': 4, 'vane_creak': 2,
         'glaze_set': 2, 'ice_heave': 3, 'plate_fall': 3, 'bridge_spill': 2, 'slide_wedge': 2, 'slide_settle': 4, 'tower_creak': 3,
         'gust': 3, 'brash': 4, 'ice_groan': 4, 'lantern': 2, 'fir_snow': 3}
# A kind baked from another kind's takes: (that kind, its rank by the numbers - 0 the best).
SAME = {}
# Every one-shot is peak-normalised to this and every loop's RMS to LoopRms (its peak no higher than OneShotPeak);
# how loud each is heard is the code's (RoyalIcePondSound's volumes).
OneShotPeak, LoopRms = -1.0, -20.0
# A sound's build-up kept no longer than this (s before its loudest point; faded in).
LEADMAX = {'stone_land': .02, 'chute_land': .02, 'ice_land': .02, 'chute_spray': .06, 'chute_trickle': .15,
           'saw_warn': .5, 'strip_crack': .03, 'saw_stop': .03, 'strip_split': .05, 'strip_shut': .03, 'strip_tick': .02, 'saw_shove': .02,
           'ice_clink': .05, 'water_float': .2,
           'handle_come': .35, 'hanger_creak': .3, 'handle_grab': .04, 'handle_let': .05, 'arm_snow': .15, 'mill_sail': .6, 'mill_snow': .05,
           'floe_land': .02, 'snow_land': .02, 'eave_warn': .4, 'floe_tip': .35, 'floe_dip': .06, 'floe_bob': .25, 'snow_knock': .02,
           'paddle_slap': .05, 'paddle_axle': .35, 'vane_creak': .2,
           'glaze_warn': .65, 'sand_warn': .65, 'flap_open': .04, 'slush_pour': .3, 'ice_wave': 1.1, 'glaze_set': .7, 'wave_hit': .03,
           'flap_shut': .03, 'glaze_stop': .03, 'glaze_home': .04, 'sand_pour': .75, 'ice_heave': .1, 'plate_fall': .05, 'bridge_spill': .3,
           'disc_down': .3,
           'slide_warn': 1.15, 'slide_crack': .15, 'slide_run': 2.3, 'slide_wedge': .04, 'slide_pour': .5, 'slide_splash': .25, 'slide_catch': .02, 'slide_settle': .03,
           'tower_creak': .2, 'gust': 1.2, 'brash': .06, 'ice_groan': .8, 'lantern': .06, 'fir_snow': .35}
LoopFade, LoopLongest = .35, 6.0
# kinds whose first four takes came out too faint (noise under them): only the second four count
SECOND = {'chute_trickle', 'saw_cut', 'strip_churn',
          'hanger_creak', 'arm_snow', 'mill_sail', 'floe_bob', 'wave_hit', 'sand_pour', 'slide_splash', 'slide_settle', 'eave_splash',
          'ice_groan'}
# takes that run on evenly to their end, cut to what the thing does: (from s, faded in over s, long s, faded out over s)
SHAPE = {'slide_pour': (.05, .4, 1.6, .75), 'disc_down': (0.0, .02, 1.25, 1.1)}
# takes brighter than the thing they are for, their top rolled off above this (Hz, 6 dB an octave)
SOFTER = {'slide_splash': 600}
# loops whose slow swells are taken out (its takes come and go by 2 dB and more)
EVEN = {'chute_slide', 'saw_spin', 'saw_cut', 'saw_roll', 'strip_churn', 'chip_rain',
        'carousel_turn', 'handle_ride', 'sweep_roll', 'sweep_scrape', 'eave_pour', 'eave_splash', 'glaze_roll', 'glaze_winch',
        'bowl_tone', 'yard_tone', 'shaft_water', 'cocoa_steam', 'santa_bells'}
NATIVE = {k for k, v in KINDS.items() if v[1]}   # loop-mode takes: already seamless, kept whole

# How loud each is heard, close to it, at the settings' default effects volume (PAWN_RUSH_AUDIO.md section 0; the
# list's tables); bake.py prints the AudioSource volume that gives it (`vol`), which the code's table carries.
EFFECTS = .8
HEARD = dict(stone_land=-23, chute_land=-23, ice_land=-21, chute_slide=-28, chute_spray=-23, chute_trickle=-33,
             # the warnings and the strip's cracks over the saw's own noise: the cut 2 dB under the list's table, the cracks 2 over
             saw_warn=-20, strip_crack=-20, saw_spin=-32, saw_cut=-26, saw_roll=-30, saw_stop=-23, strip_split=-20, strip_churn=-31,
             strip_shut=-24, chip_rain=-34, strip_tick=-31, saw_shove=-19, ice_clink=-28, water_float=-29,
             handle_come=-25, carousel_turn=-30, hanger_creak=-30, handle_grab=-22, handle_ride=-28, handle_let=-22, arm_snow=-32,
             mill_sail=-28, mill_gear=-34, mill_snow=-34,
             floe_land=-23, snow_land=-23, climb_lattice=-30, eave_warn=-23, floe_tip=-22, floe_dip=-23, floe_bob=-29, floe_lap=-33,
             sweep_roll=-31, sweep_scrape=-30, eave_pour=-26, eave_splash=-31, snow_knock=-19,
             paddle_slap=-27, paddle_drip=-34, paddle_axle=-32, vane_creak=-34,
             glaze_warn=-20, sand_warn=-23, flap_open=-22, slush_pour=-21, ice_wave=-20, glaze_set=-26, wave_hit=-19, flap_shut=-26,
             glaze_roll=-28, glaze_stop=-25, glaze_winch=-29, glaze_home=-30, sand_pour=-22, ice_heave=-19, plate_fall=-26,
             bridge_spill=-29, disc_down=-32,
             slide_warn=-19, slide_crack=-20, slide_run=-18, slide_wedge=-27, slide_pour=-22, slide_splash=-20, slide_catch=-18, slide_settle=-32,
             tower_creak=-31,
             bowl_tone=-35, gust=-32, brash=-33, ice_groan=-31, shaft_water=-36, market=-36, cocoa_steam=-36, santa_bells=-31,
             lantern=-34, fir_snow=-35, yard_tone=-37)
for _k, _n in MULTI.items():
    for _i in range(1, _n):
        KINDS[f'{_k}{_i}'] = (KINDS[_k][0][:-1] + str(_i),) + KINDS[_k][1:]
        SAME[f'{_k}{_i}'] = (_k, _i)
        HEARD[f'{_k}{_i}'] = HEARD[_k]
        if _k in LEADMAX: LEADMAX[f'{_k}{_i}'] = LEADMAX[_k]


# short cracks whose first instant alone is loud: brought up to HEARD through a limiter (Most dB at most), or they drown in the saw
LOUDER, Most = ('saw_warn', 'strip_crack', 'strip_split', 'strip_shut',
                'eave_warn', 'floe_tip', 'handle_come', 'handle_grab', 'handle_let', 'snow_knock', 'glaze_warn', 'sand_warn', 'flap_open',
                'slush_pour', 'ice_wave', 'wave_hit', 'sand_pour', 'ice_heave', 'slide_',
                'floe_land', 'paddle_slap', 'glaze_set', 'plate_fall'), 7.0
MoreMost = {'handle_grab': 10.0, 'snow_knock': 10.0, 'wave_hit': 10.0, 'ice_heave': 10.0, 'handle_let': 9.0, 'slide_catch': 9.0}


def limited(y, gain_db, top=10 ** (OneShotPeak / 20)):
    y = y * 10 ** (gain_db / 20)
    w = int(.002 * SR)
    a = np.abs(np.concatenate([np.zeros(w), y, np.zeros(w)]))
    peak = np.lib.stride_tricks.sliding_window_view(a, 2 * w + 1).max(axis=1)
    g = np.minimum(1.0, top / np.maximum(peak, 1e-9))
    back = np.exp(-1.0 / (.06 * SR))                  # let go over 60 ms
    for i in range(1, len(g)): g[i] = min(g[i], 1 - (1 - g[i - 1]) * back)
    k = np.concatenate([np.full(w // 2, g[0]), g, np.full(w - w // 2 - 1, g[-1])])
    return y * np.convolve(k, np.ones(w) / w, 'valid')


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


def even(x, win=.35):
    # a loop's slow swells taken out, round its end
    n, w = len(x), int(win * SR)
    k = np.zeros(n)
    k[:w] = np.hanning(w)
    k = np.roll(k / k.sum(), -(w // 2))
    e = np.sqrt(np.maximum(np.fft.irfft(np.fft.rfft(x * x) * np.fft.rfft(k), n), 1e-10))
    return x / np.maximum(e, e.max() * .03) * e.mean()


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
        return s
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
    if kind in SHAPE:
        a, up, long, down = SHAPE[kind]
        y = x[int(a * SR):int((a + long) * SR)].copy()
        up, down = int(up * SR), min(int(down * SR), len(y))
        y[:up] *= np.sin(np.linspace(0, np.pi / 2, up)) ** 2
        y[-down:] *= np.cos(np.linspace(0, np.pi / 2, down)) ** 2
        return y * (10 ** (OneShotPeak / 20) / max(np.abs(y).max(), 1e-9))
    start = max(0, int(m['onset'] * SR) - int(.003 * SR))
    e = env(x)
    top = e.max()
    hit = int(np.argmax(e))
    below = np.where(e[hit:] < top * 10 ** (-48 / 20))[0]
    end = min(len(x), hit + (below[0] if len(below) else len(x) - hit) + int(.02 * SR))
    end = min(end, hit + int((tail + .25) * SR))
    fin_s = .002
    if kind in LEADMAX and hit - start > int(LEADMAX[kind] * SR):
        # faded in over what is kept before the loudest point, so its attack stays whole
        start, fin_s = hit - int(LEADMAX[kind] * SR), min(.35, LEADMAX[kind] * .7)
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
# or the beginnings of kinds, "claw_,pit_thud" (12-26): bake these only, every other clip and the steps left as they are.
ONLY = tuple(sys.argv[3].split(',')) if len(sys.argv) > 3 and not STEPS_ONLY else ()
if ONLY: KINDS = {k: v for k, v in KINDS.items() if k.startswith(ONLY)}
for kind in ({} if STEPS_ONLY else KINDS):
    for n in range(1, 9):
        p = os.path.join(S, 'raw', f'{kind}_{n}.mp3')
        if not os.path.exists(p) or n < 5 and kind in SECOND: continue
        x = load_mp3(p)
        if kind in EVEN: x = even(x)
        if kind in SOFTER: x = np.fft.irfft(np.fft.rfft(x) / np.sqrt(1 + (np.fft.rfftfreq(len(x), 1 / SR) / SOFTER[kind]) ** 2), len(x))
        m = measure(x, kind)
        m['take'] = n
        m['score'] = round(score(m, kind), 3)
        measured[f'{kind}_{n}'] = (m, x)
        write_wav(os.path.join(TAKES, f'{kind}_{n}.wav'), trim(x, m, kind), 22050)
report_path = os.path.join(S, 'report.json')
report = json.load(open(report_path, encoding='utf-8')) if (STEPS_ONLY or ONLY) and os.path.exists(report_path) else {}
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
    loud = loudness(y, loop)
    short = HEARD[kind] - db(EFFECTS) - loud
    if kind.startswith(LOUDER) and short > 0:
        y = limited(y, min(short, MoreMost.get(kind, Most)))
        loud = loudness(y, loop)
    lead = 0.0 if loop else int(np.argmax(env(y))) / SR   # the loudest point after the clip's start
    vol = min(1.0, 10 ** ((HEARD[kind] - loud) / 20) / EFFECTS)
    if '_land' in kind:
        # a floor's three landings share one gain in the game (CourseSurfaceSound.landGain): each is written at its own level
        y, loud, vol = y * vol, loud + db(vol), 1.0
    write_wav(os.path.join(OUT, name + '.wav'), y)
    report[kind] = dict(file=name, picked=source, by='picks.json' if kind in chosen else 'numbers', loop=loop,
                        length=round(len(y) / SR, 3), loudness=round(loud, 1), heard=HEARD[kind], vol=round(vol, 3), lead=round(lead, 3),
                        takes=[{k: (round(v, 3) if isinstance(v, float) else v) for k, v in r[0].items()} for r in rows])
    print(f"{kind:14s} {source:16s} {report[kind]['by']:7s} {len(y) / SR:6.2f} s  vol {vol:.3f}  lead {lead:.3f}  meta {meta(name)}  " +
          '  '.join(f"{r[0]['take']}:{r[0]['score']:.2f}" for r in rows))


# A (the list's floors): the floors' own steps, cut one by one out of the walking takes: the STEP_COUNT that stand out most
# kept, each matched to one 50 ms loudness (StepLoud; RoyalIcePondSound's step gain 0.5 sets them about the dry steps'
# -26 dB) -> IpStoneStep0 .. / IpChuteStep0 .. / IpIceStep0 ..
STEP_COUNT, STEP_LONGEST, STEP_SHORTEST, StepLoud = 6, .22, .1, -20.0
STEP_KINDS = {'stone_walk': 'IpStoneStep', 'chute_walk': 'IpChuteStep', 'ice_walk': 'IpIceStep', 'floe_walk': 'IpFloeStep', 'snow_walk': 'IpSnowStep'}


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


for walk, stem in ({} if ONLY else STEP_KINDS).items():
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
