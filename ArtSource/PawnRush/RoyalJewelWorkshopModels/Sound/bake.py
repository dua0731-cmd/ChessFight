# R1123 (user 12-26: "1. 흔들 체 2.  3. 이런식으로 글 안내 표지 붙어 있는 것 순으로 할거야 1번부터 시작하자"; the list:
# Docs/PawnRush/PAWN_RUSH_ROYAL_JEWEL_WORKSHOP_SFX.md): the royal jewel workshop's sounds, sign by sign. The takes are
# ElevenLabs sound effects (flow "R1123 왕실 세공실 소리" RoM71rOOpa0ZB5b6jGZ1, eleven_text_to_sound_v3, 4 takes a prompt;
# prompts.md, sessions.txt) in raw/<kind>_<n>.mp3 (not in git: ArtSource mp3s are ignored). This script measures every take
# and picks by the numbers (the AI cannot listen), or what picks.json names ({"sieve_turn": 3}), and writes
# Assets/Resources/RoyalJewelWorkshopSfx/<Name>.wav (RoyalJewelWorkshopSound.cs plays them) with a .meta beside each new
# clip. Every take, trimmed the same way, goes to takes/ for listening. The royal clock tower's bake.py with this map's kinds.
#   uv run --no-project --python <a uv Python 3.12+> --with miniaudio --with numpy python -I bake.py <this folder> <project root>
import os, sys, json, wave, hashlib, numpy as np, miniaudio

S, ROOT = sys.argv[1], sys.argv[2]
sys.path.insert(0, os.path.join(ROOT, 'ArtSource/Loading/SwordPick/Sound'))
from coin2 import rings

SR = 44100
OUT_REL = 'Assets/Resources/RoyalJewelWorkshopSfx'
OUT = os.path.join(ROOT, OUT_REL)
TAKES = os.path.join(S, 'takes')

# kind: (file name, loop, longest it may ring on after its loudest point (s; loops: None), starts with a build-up,
#        a ringing tone is what it is meant to have)
KINDS = {
    # sign 1, the swinging sieves (B3, C1 - C7), their mesh and the yard's marble (A4, A1), the dust pit under them (D3)
    'sieve_turn':  ('JwSieveTurn',  False, .35, True,  True),
    'sieve_jerk':  ('JwSieveJerk0', False, .5,  False, True),
    'sieve_land':  ('JwSieveLand0', False, .6,  False, True),
    'sieve_off':   ('JwSieveOff',   False, .35, False, True),
    'gem_kick':    ('JwGemKick0',   False, .15, False, True),
    'gem_roll':    ('JwGemRoll',    True,  None, False, False),
    'sift_dust':   ('JwSiftDust',   True,  None, False, False),
    'sieve_shaft': ('JwSieveShaft', True,  None, False, True),
    'mesh_land':   ('JwMeshLand0',  False, .3,  False, True),
    'marble_land': ('JwMarbleLand0', False, .25, False, True),
    'pit_poof':    ('JwPitPoof0',   False, .7,  False, False),
    # sign 1, the claws that pick players (B1, B2, C8 - C16)
    'claw_wake':   ('JwClawWake',   False, .35, False, True),
    'claw_lock':   ('JwClawLock',   False, .35, False, True),
    'claw_run':    ('JwClawRun',    True,  None, False, False),
    'claw_brake':  ('JwClawBrake',  False, .12, False, True),
    'claw_drop':   ('JwClawDrop',   False, .3,  False, True),
    'claw_shut':   ('JwClawShut',   False, .4,  False, True),
    'claw_grab':   ('JwClawGrab',   False, .1,  False, True),
    'claw_lift':   ('JwClawLift',   True,  None, False, True),
    'claw_sway':   ('JwClawSway0',  False, .3,  False, True),
    'claw_let':    ('JwClawLet',    False, .2,  False, True),
    'pit_thud':    ('JwPitThud',    False, .6,  False, True),
    # sign 2, riding a light (C17 - C23; its brass, A6, is the clock tower's CtBrassStep / CtBrassLand)
    'light_in':    ('JwLightIn',    False, .3,  True,  True),
    'light_ride':  ('JwLightRide',  True,  None, False, True),
    'mirror_bend': ('JwMirrorBend', False, .5,  False, True),
    'light_out':   ('JwLightOut',   False, .6,  False, True),
    'light_fall':  ('JwLightFall',  False, .05, False, True),
    'rider_bump':  ('JwRiderBump',  False, .15, False, True),
    'rider_shove': ('JwRiderShove', False, .15, False, True),
}
DRAFTS = set()
# kinds kept as several clips <File>0 .. : their best takes by the numbers
MULTI = {'sieve_jerk': 3, 'sieve_land': 3, 'gem_kick': 4, 'mesh_land': 3, 'marble_land': 3, 'pit_poof': 2, 'claw_sway': 2}
# A kind baked from another kind's takes: (that kind, its rank by the numbers - 0 the best).
SAME = {}
STEPS = set()
# kind: seconds. A run-out of chain as long as the claw's fall: that much of the take from its first sound on, made to grow
# to its end (the take is one even rattle) and cut there, where the jaws come down.
RISE = {'claw_drop': .36}
# Every one-shot is peak-normalised to this and every loop's RMS to LoopRms (its peak no higher than OneShotPeak);
# how loud each is heard is the code's (RoyalJewelWorkshopSound's volumes).
OneShotPeak, LoopRms = -1.0, -20.0
WHOLE = {}
STEADY = set()
# A sound's build-up kept no longer than this (s before its loudest point; faded in).
LEADMAX = {'sieve_turn': .3, 'sieve_jerk': .1, 'sieve_land': .06, 'sieve_off': .05, 'gem_kick': .02, 'mesh_land': .02, 'marble_land': .02, 'pit_poof': .05,
           'claw_wake': .03, 'claw_lock': .1, 'claw_brake': .05, 'claw_shut': .02, 'claw_grab': .02, 'claw_sway': .05, 'claw_let': .02, 'pit_thud': .05,
           'light_in': .5, 'mirror_bend': .02, 'light_out': .03, 'light_fall': .02, 'rider_bump': .02, 'rider_shove': .1}
HEAVY = {'sieve_shaft'}
# Sign 2's ride as a quiet hovering ship (user 12-26, after the crystal glass one: "우주선 타는 듯한 느낌의 빛타는 느낌으로",
# then "시안 1로"): cut and coloured as the draft they heard. (s kept before the loudest point, s kept after it; loops: None)
SHIP = {'light_in': (.5, .7), 'light_ride': None, 'light_out': (.04, .95), 'light_fall': (.04, .4)}
LoopFade, LoopLongest = .35, 6.0
NATIVE = {'gem_roll', 'sift_dust', 'sieve_shaft', 'claw_run', 'claw_lift', 'light_ride'}   # loop-mode takes: already seamless, kept whole

# How loud each is heard, close to it, at the settings' default effects volume (PAWN_RUSH_AUDIO.md section 0; the
# list's tables); bake.py prints the AudioSource volume that gives it (`vol`), which the code's table carries.
EFFECTS = .8
HEARD = dict(sieve_turn=-25, sieve_jerk=-23, sieve_land=-21, sieve_off=-27, gem_kick=-28, gem_roll=-33, sift_dust=-36, sieve_shaft=-34,
             mesh_land=-25, marble_land=-23, pit_poof=-21,
             claw_wake=-22, claw_lock=-20, claw_run=-29, claw_brake=-25, claw_drop=-20, claw_shut=-18, claw_grab=-19, claw_lift=-28,
             claw_sway=-28, claw_let=-22, pit_thud=-23,
             light_in=-21, light_ride=-28, mirror_bend=-22, light_out=-22, light_fall=-21, rider_bump=-21, rider_shove=-20)
for _k, _n in MULTI.items():
    for _i in range(1, _n):
        KINDS[f'{_k}{_i}'] = (KINDS[_k][0][:-1] + str(_i),) + KINDS[_k][1:]
        SAME[f'{_k}{_i}'] = (_k, _i)
        HEARD[f'{_k}{_i}'] = HEARD[_k]
        if _k in LEADMAX: LEADMAX[f'{_k}{_i}'] = LEADMAX[_k]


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


def bright(x, loop):
    # small speakers: the rumble under 90 Hz out, what lies over 420 Hz up to 11 dB up (a loop: round its end, so it stays seamless)
    n = len(x) if loop else len(x) + SR // 2
    X = np.fft.rfft(x, n)
    f = np.maximum(np.fft.rfftfreq(n, 1 / SR), 1)
    return np.fft.irfft(X / (1 + (90 / f) ** 4) * 10 ** (11 / 20 / (1 + (420 / f) ** 3)), n)[:len(x)]


def even(x, win=.35):
    # a loop's slow swells taken out, round its end
    n, w = len(x), int(win * SR)
    k = np.zeros(n)
    k[:w] = np.hanning(w)
    k = np.roll(k / k.sum(), -(w // 2))
    e = np.sqrt(np.maximum(np.fft.irfft(np.fft.rfft(x * x) * np.fft.rfft(k), n), 1e-10))
    return x / np.maximum(e, e.max() * .03) * e.mean()


def ship(x, kind):
    if kind not in SHIP: return x
    loop = KINDS[kind][1]
    x = bright(x, loop)
    return even(x) if loop else x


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
    if kind in RISE:
        w, h = x[onset:onset + int(RISE[kind] * SR)], int(SR * .03)
        parts = [db(np.sqrt((w[i:i + h] ** 2).mean())) for i in range(0, len(w) - h, h)]
        m['spread'] = float(np.std(parts)) if parts else 99.0
        m['share'] = len(w) / SR / RISE[kind]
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
    if kind in RISE: return s + m['spread'] + 50 * (1 - m['share'])   # an even rattle, long enough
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
    if kind in RISE:
        y = x[start:start + int(RISE[kind] * SR)].copy()
        y *= np.linspace(.25, 1, len(y))
        fout = int(.03 * SR)
        y[:int(.002 * SR)] *= np.linspace(0, 1, int(.002 * SR))
        y[-fout:] *= np.cos(np.linspace(0, np.pi / 2, fout))
        return y * (10 ** (OneShotPeak / 20) / max(np.abs(y).max(), 1e-9))
    if kind in WHOLE:
        y = x[start:start + int(WHOLE[kind] * SR)].copy()
        fin, fout = min(len(y), int(.002 * SR)), min(len(y), int(.3 * SR))
        y[:fin] *= np.linspace(0, 1, fin)
        y[-fout:] *= np.cos(np.linspace(0, np.pi / 2, fout))
        return y * (10 ** (OneShotPeak / 20) / max(np.abs(y).max(), 1e-9))
    if kind in SHIP:
        lead, after = SHIP[kind]
        hit = int(np.argmax(env(x)))
        y = x[max(start, hit - int(lead * SR)):hit + int(after * SR)].copy()
        fin, fout = min(len(y), int(.03 * SR)), min(len(y), int(min(.35, after * .7) * SR))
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
        # faded in over what is kept before the loudest point, so its attack stays whole (sign 1's sieves, baked before this
        # and left as they are in the game, fade in over .15 s)
        start, fin_s = hit - int(LEADMAX[kind] * SR), .05 if kind == 'light_in' else LEADMAX[kind] * .7 if kind.startswith(('claw_', 'pit_thud', 'light_', 'mirror_', 'rider_')) else .15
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
        if not os.path.exists(p): continue
        x = ship(load_mp3(p), kind)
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
    write_wav(os.path.join(OUT, name + '.wav'), y)
    loud = loudness(y, loop or kind in STEADY)   # a steady one: its RMS, as a loop
    lead = 0.0 if loop else int(np.argmax(env(y))) / SR   # the loudest point after the clip's start
    vol = min(1.0, 10 ** ((HEARD[kind] - loud) / 20) / EFFECTS)
    report[kind] = dict(file=name, picked=source, by='picks.json' if kind in chosen else 'numbers', loop=loop,
                        length=round(len(y) / SR, 3), loudness=round(loud, 1), heard=HEARD[kind], vol=round(vol, 3), lead=round(lead, 3),
                        takes=[{k: (round(v, 3) if isinstance(v, float) else v) for k, v in r[0].items()} for r in rows])
    print(f"{kind:14s} {source:16s} {report[kind]['by']:7s} {len(y) / SR:6.2f} s  vol {vol:.3f}  lead {lead:.3f}  meta {meta(name)}  " +
          '  '.join(f"{r[0]['take']}:{r[0]['score']:.2f}" for r in rows))


# A (the list's floors): the floors' own steps, cut one by one out of the walking takes as the clock tower's bake.py cuts
# its brass caps': the STEP_COUNT that stand out most kept, each matched to one 50 ms loudness (StepLoud;
# RoyalJewelWorkshopSound's step gain 0.5 sets them about the dry steps' -26 dB) -> JwMeshStep0 .. / JwMarbleStep0 ..
STEP_COUNT, STEP_LONGEST, STEP_SHORTEST, StepLoud = 6, .22, .1, -20.0
STEP_KINDS = {'mesh_walk': 'JwMeshStep', 'marble_walk': 'JwMarbleStep'}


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
