# Knight anger emote (paid, the face of the set) "fire gallop" - preview builder.
# Script: Docs/Project/EMOTE_SCRIPTS_KNIGHT.md section 3.5, steps 1-5. Shared stage / knight: knight_common.py (read-only).
#
#   blender -b --factory-startup --python build_fire_gallop.py -- <stills|video|blend> [out_dir] [views]
#
# Every device and effect here is a SIMPLE STAND-IN for judging the preview; the real ones are Unity's job, as is
# sound. Nothing in this file goes into the game.
#
# The gallop is IN PLACE: the knight never leaves the origin. The fences, the wall, the floor streaks and the fire
# prints all move toward +Y (behind the knight) with one "floor flow" distance S(t), so the world runs past it.
# Floor effects are horseshoes and lines only - no circles (the skill "꺾어 도약" telegraphs with a landing circle).

import math, os, random, sys
import bpy
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import knight_common as rc

NAME = "knight_fire_gallop"
LENGTH = 5.90                      # seconds (limit 6.0)
random.seed(11)

R = rc.setup(NAME)

# ---------------------------------------------------------------- time table (emote seconds)
SNORTS = (0.10, 0.47)              # step 1: two snorts ...
SCRAPES = (0.26, 0.60)             # ... and two scrapes of the right fore-foot (stroke start)
SCRAPE_LEN = 0.24
CROUCH = 0.86                      # step 2: anticipation crouch
REAR = 1.02                        # up on the hind legs
IGNITE = 1.16                      # the mane catches fire
SLAM = 1.84                        # step 3: front feet slammed down, the gallop starts
STRIDE = 0.26                      # one gallop stride: two hoof beats, "따그닥"
FENCES = (2.46, 3.10)              # the two fences hit
WALL = 3.86                        # step 4: through the wall
SKID0, SKID1 = 4.04, 4.58          # step 5: skidding stop (the wall is carried well behind it)
TURN0, TURN1 = 4.60, 4.82          # turns to look back at the hole (profile hold)
PROUD0, PROUD1 = 4.86, 5.10        # chin up, smug
CLANK = 5.18                       # the horseshoe falls on its head
DOUSE = CLANK + 0.02               # mane fire goes out
BACK0, BACK1 = 5.46, 5.80          # turns back to the front
GALLOP_END = WALL + 0.06
V_RUN = 5.0                        # floor flow speed while galloping (m/s)
LOOK_YAW = -118.0                  # snout toward -X/+Y: side-on to the front34 camera, looking back at the wall


def ramp(t, a, b):
    return rc.ramp(t, a, b)


def back_out(t, a, d, over=1.7):
    """0 -> 1 from a over d seconds with an overshoot."""
    if t <= a:
        return 0.0
    u = min((t - a) / d, 1.0) - 1.0
    return 1.0 + (over + 1) * u ** 3 + over * u ** 2


# ---------------------------------------------------------------- the floor flow (the world running past)
def flow_v(t):
    if t < SLAM:
        return 0.0
    v = V_RUN * ramp(t, SLAM, SLAM + 0.16)
    if t > SKID0:
        u = min((t - SKID0) / (SKID1 - SKID0), 1.0)
        v *= 1.0 - u
    return v


S_OF = {}
_s = 0.0
for _f in range(1, 400):
    S_OF[_f] = _s
    _s += flow_v(R.t(_f) + 0.5 / rc.FPS) / rc.FPS


def S(t):
    """Floor distance run so far at emote time t (frame-exact)."""
    return S_OF[min(max(R.f(t), 1), 399)]


# ---------------------------------------------------------------- Mixamo pieces (arms and timing only)
def load(name):
    try:
        return rc.Clip(name)
    except FileNotFoundError:
        print("CLIP MISSING", name)
        return None


C_ROAR = load("Roar")
C_FLAIL = load("Flailing_Floating")
C_RUN = load("Treadmill_Running")
C_BUTT = load("Headbutt_Step")
C_HIT = load("HeadHit_Light")
C_STOMP = load("Stomping")

REST = Vector(rc.HAND_REST)


def clip_mean(c, f0, f1, side):
    pts = [Vector(c.hands(f)[side]) for f in range(int(f0), int(f1) + 1)]
    return sum(pts, Vector()) / len(pts)


def clip_hand(c, f, side, f0, f1, gain, base):
    """Hand of the clip at frame f, its deviation from the mean over f0..f1 blown up by `gain` and put on `base`
    (the knight's arms are short stubs: the clip's swing alone barely shows)."""
    m = MEANS[(c.name, side, f0, f1)]
    return Vector(base) + (Vector(c.hands(f)[side]) - m) * gain


MEANS = {}
RUN_F0, RUN_F1 = 120, 230           # the fast part of the treadmill run
FLAIL_F0, FLAIL_F1 = 1, 109
BUTT_F0, BUTT_F1 = 4, 34            # wind-up (f6-11 back) -> lunge (f21-26 forward)
ROAR_F0, ROAR_F1 = 27, 48           # arms flung up and the chest thrown back
STOMP_F0, STOMP_F1 = 9, 33          # the stamp: lean onto one side, foot driven down
HIT_F0, HIT_F1 = 1, 33             # the whole piece: knocked back, side sway, recovers
for c, f0, f1 in ((C_RUN, RUN_F0, RUN_F1), (C_FLAIL, FLAIL_F0, FLAIL_F1), (C_BUTT, BUTT_F0, BUTT_F1),
                  (C_ROAR, ROAR_F0, ROAR_F1), (C_STOMP, STOMP_F0, STOMP_F1), (C_HIT, HIT_F0, HIT_F1)):
    if c is not None:
        for s in ("L", "R"):
            MEANS[(c.name, s, f0, f1)] = clip_mean(c, f0, f1, s)


def run_period(c):
    """Source frames of one full arm swing of the treadmill run (autocorrelation of the left hand's fwd)."""
    xs = [c.hands(f)["L"][1] for f in range(RUN_F0, RUN_F1 + 1)]
    m = sum(xs) / len(xs)
    xs = [x - m for x in xs]
    best, best_lag = -1e9, 20
    for lag in range(8, 50):
        v = sum(xs[i] * xs[i + lag] for i in range(len(xs) - lag)) / (len(xs) - lag)
        if v > best:
            best, best_lag = v, lag
    return best_lag


RUN_PERIOD = run_period(C_RUN) if C_RUN else 22
print("RUN_PERIOD", RUN_PERIOD)


# ---------------------------------------------------------------- the body
def gallop_phase(t):
    """0..1 inside the current stride (stride starts on the leading hoof)."""
    return ((t - SLAM) / STRIDE) % 1.0


def hoof_beats():
    out = []
    t = SLAM + STRIDE
    while t < GALLOP_END - 0.02:
        out.append((t, 1.0))                # leading hoof
        out.append((t + 0.085, -1.0))       # the other one, "따그-닥"
        t += STRIDE
    return out


BEATS = hoof_beats()
HIP = (0.330, 0.020, 0.430)        # hands on the hips, smug
UPH = (0.330, 0.120, 0.640)        # hands flung up (as high as the stubs go)


def hands_at(t):
    L = Vector(REST)
    Rh = Vector(REST)
    # step 1: fists down and in front, clenched, shaking; the stamp of the Stomping piece on each scrape
    w1 = ramp(t, 0.02, 0.15) * (1.0 - ramp(t, CROUCH - 0.05, CROUCH + 0.05))
    base1 = Vector((0.305, 0.075, 0.455))
    L1, R1 = base1.copy(), base1.copy()
    for a in SCRAPES:
        if C_STOMP and a - 0.05 <= t <= a + SCRAPE_LEN + 0.05:
            f = rc.span(STOMP_F0, STOMP_F1, (t - a + 0.05) / (SCRAPE_LEN + 0.10))
            L1 = clip_hand(C_STOMP, f, "L", STOMP_F0, STOMP_F1, 1.8, base1)
            R1 = clip_hand(C_STOMP, f, "R", STOMP_F0, STOMP_F1, 1.8, base1)
    j = 0.010 * w1 * math.sin(t * 2 * math.pi * 11.0)
    L1.z += j
    R1.z -= j
    L, Rh = L.lerp(L1, w1), Rh.lerp(R1, w1)
    # step 2: rearing - the Roar throw of the arms, then flailing in the air
    w2 = ramp(t, CROUCH - 0.02, REAR + 0.05) * (1.0 - ramp(t, SLAM - 0.10, SLAM - 0.02))
    if w2 > 0:
        L2, R2 = Vector(UPH), Vector(UPH)
        if C_ROAR and t < REAR + 0.20:
            f = rc.span(ROAR_F0, ROAR_F1, (t - CROUCH) / (REAR + 0.20 - CROUCH))
            L2 = clip_hand(C_ROAR, f, "L", ROAR_F0, ROAR_F1, 2.2, (0.31, 0.06, 0.56))
            R2 = clip_hand(C_ROAR, f, "R", ROAR_F0, ROAR_F1, 2.2, (0.31, 0.06, 0.56))
        if C_FLAIL and t >= REAR + 0.10:
            f = FLAIL_F0 + ((t - REAR - 0.10) * rc.FPS * 1.9) % (FLAIL_F1 - FLAIL_F0)
            k = ramp(t, REAR + 0.10, REAR + 0.24)
            L2 = L2.lerp(clip_hand(C_FLAIL, f, "L", FLAIL_F0, FLAIL_F1, 2.4, (0.32, 0.10, 0.62)), k)
            R2 = R2.lerp(clip_hand(C_FLAIL, f, "R", FLAIL_F0, FLAIL_F1, 2.4, (0.32, 0.10, 0.62)), k)
        L, Rh = L.lerp(L2, w2), Rh.lerp(R2, w2)
    # step 3: the treadmill arms, pumping one swing per stride
    w3 = ramp(t, SLAM - 0.02, SLAM + 0.10) * (1.0 - ramp(t, WALL - 0.36, WALL - 0.26))
    if w3 > 0 and C_RUN:
        f = RUN_F0 + ((t - SLAM) / STRIDE * RUN_PERIOD) % (RUN_F1 - RUN_F0)
        base3 = (0.300, 0.090, 0.500)
        L, Rh = (L.lerp(clip_hand(C_RUN, f, "L", RUN_F0, RUN_F1, 3.0, base3), w3),
                 Rh.lerp(clip_hand(C_RUN, f, "R", RUN_F0, RUN_F1, 3.0, base3), w3))
    # step 4: the headbutt piece - arms back for the wind-up, forward into the wall
    w4 = ramp(t, WALL - 0.36, WALL - 0.26) * (1.0 - ramp(t, WALL + 0.15, SKID0 + 0.15))
    if w4 > 0 and C_BUTT:
        f = rc.span(BUTT_F0, BUTT_F1, (t - (WALL - 0.36)) / 0.50)
        base4 = (0.300, 0.040, 0.470)
        L, Rh = (L.lerp(clip_hand(C_BUTT, f, "L", BUTT_F0, BUTT_F1, 2.6, base4), w4),
                 Rh.lerp(clip_hand(C_BUTT, f, "R", BUTT_F0, BUTT_F1, 2.6, base4), w4))
    # step 5: skid (braced forward), smug hands on hips, the clank flings them up, limp
    brace = ramp(t, SKID0, SKID0 + 0.08) * (1.0 - ramp(t, TURN0 - 0.05, TURN0 + 0.10))
    L, Rh = L.lerp(Vector((0.330, 0.140, 0.470)), brace), Rh.lerp(Vector((0.330, 0.140, 0.470)), brace)
    smug = ramp(t, TURN1 - 0.05, PROUD0 + 0.08) * (1.0 - ramp(t, CLANK - 0.01, CLANK + 0.04))
    L, Rh = L.lerp(Vector(HIP), smug), Rh.lerp(Vector(HIP), smug)
    hit = ramp(t, CLANK - 0.01, CLANK + 0.04) * (1.0 - ramp(t, BACK0, BACK1 - 0.05))
    if hit > 0:
        if C_HIT:
            f = rc.span(HIT_F0, HIT_F1, (t - CLANK + 0.02) / 0.6)
            Lh = clip_hand(C_HIT, f, "L", HIT_F0, HIT_F1, 2.4, (0.34, 0.03, 0.56))
            Rr = clip_hand(C_HIT, f, "R", HIT_F0, HIT_F1, 2.4, (0.34, 0.03, 0.56))
        else:
            k = rc.pulse(t, CLANK, 0.05, 0.40)
            Lh = Vector((0.36, 0.03, 0.47)).lerp(Vector((0.35, 0.02, 0.64)), k)
            Rr = Lh.copy()
        L, Rh = L.lerp(Lh, hit), Rh.lerp(Rr, hit)
    return L, Rh


def body(t):
    up = squash = x = fwd = tf = ts = 0.0
    yaw = 0.0
    pivot = (0.0, 0.0)

    # step 1: head low, two snorts, two backward scrapes of the right foot (lift = lean onto the left side)
    low = ramp(t, 0.02, 0.22) * (1.0 - ramp(t, CROUCH - 0.04, REAR))
    tf += 13.0 * low
    for s in SNORTS:
        squash -= 0.05 * rc.bump(t, s - 0.12, s)                  # breath in
        squash += 0.07 * rc.pulse(t, s, 0.03, 0.14)               # "푸쉬익"
        tf += 4.0 * rc.pulse(t, s, 0.03, 0.14)
    for a in SCRAPES:
        k = rc.bump(t, a - 0.04, a + SCRAPE_LEN)
        ts += 6.0 * k                                              # weight on the left foot
        stroke = ramp(t, a + 0.04, a + 0.16)                       # foot drags back: body shoved forward
        fwd += 0.035 * k * stroke
        squash += 0.06 * rc.pulse(t, a + 0.15, 0.03, 0.10)
        if C_STOMP:
            f = rc.span(STOMP_F0, STOMP_F1, (t - a + 0.04) / (SCRAPE_LEN + 0.04))
            ts += 0.12 * C_STOMP.lean(f)[1] * k
    # step 2: anticipation crouch, then up on the hind legs - a big lean back with an overshoot, hold, flail
    squash += 0.17 * rc.bump(t, CROUCH - 0.04, REAR + 0.02)
    tf += 6.0 * rc.bump(t, CROUCH - 0.04, REAR + 0.02)
    rear = (back_out(t, REAR, 0.22, 1.1) if t < SLAM - 0.14 else 1.0) * (1.0 - ramp(t, SLAM - 0.14, SLAM - 0.01))
    if C_ROAR and REAR <= t < SLAM:
        rear *= 1.0 + 0.10 * math.sin((t - REAR) * 2 * math.pi * 2.2)          # heaving with the "히히힝"
    tf -= 20.0 * rear
    fwd += 0.12 * rear                                                         # hops a little forward onto the hind legs: stays in the half-step ring
    up += 0.09 * rear
    squash -= 0.13 * rear
    ts += 3.0 * rear * math.sin((t - REAR) * 2 * math.pi * 3.0)               # wobbling on two legs
    yaw += 40.0 * rear                                                         # half-turn: the rear reads side-on
    if rear > 0:
        pivot = (0.0, -0.28 * min(rear * 2.0, 1.0))                            # pivot on the hind edge
    # step 3: SLAM, then the in-place gallop
    squash += 0.30 * rc.pulse(t, SLAM, 0.03, 0.20)
    squash += 0.05 * rc.settle(t, SLAM + 0.20, 6.0, 10.0)
    tf += 18.0 * rc.pulse(t, SLAM - 0.05, 0.05, 0.25)                          # the slam pitches it forward
    run = ramp(t, SLAM + 0.02, SLAM + 0.14) * (1.0 - ramp(t, WALL - 0.36, WALL - 0.24))
    if run > 0:
        p = gallop_phase(t)
        tf += run * (12.0 + 5.0 * math.sin(p * 2 * math.pi))                   # rocking-horse pitch
        up += run * rc.hop(p, 0.30, 0.95, 0.055)                               # airborne between strides
        squash += run * (-0.05 * rc.bump(p, 0.32, 0.92))
        ts += run * 2.5 * math.sin(p * 2 * math.pi + 0.8)
    for tb, side in BEATS:
        squash += 0.10 * rc.pulse(t, tb, 0.02, 0.09)
    for tfz in FENCES:                                                          # each fence: jolt, chest out
        squash += 0.13 * rc.pulse(t, tfz, 0.02, 0.12)
        tf -= 9.0 * rc.pulse(t, tfz, 0.025, 0.16)
        x += 0.02 * rc.settle(t, tfz, 7.0, 14.0)
    # step 4: the Headbutt piece's lean: a little wind-up back, then the head driven low into the wall
    wb = ramp(t, WALL - 0.38, WALL - 0.26) * (1.0 - ramp(t, WALL + 0.08, SKID0 + 0.20))
    if wb > 0:
        if C_BUTT:
            f = rc.span(BUTT_F0, BUTT_F1, (t - (WALL - 0.36)) / 0.50)
            lean = C_BUTT.lean(f)[0] + 1.0
        else:
            lean = -8.0 * rc.bump(t, WALL - 0.36, WALL - 0.14) + 28.0 * rc.bump(t, WALL - 0.16, WALL + 0.14)
        tf += wb * (5.0 + 0.55 * lean)
        squash += wb * 0.10 * rc.bump(t, WALL - 0.34, WALL - 0.14)            # gathers itself
    squash += 0.24 * rc.pulse(t, WALL, 0.02, 0.16)                             # "쾅"
    x += 0.03 * rc.settle(t, WALL, 8.0, 12.0)
    # step 5: skid - braced back on the heels, the stop overshoots forward and settles
    skid = ramp(t, SKID0 - 0.02, SKID0 + 0.08) * (1.0 - ramp(t, SKID1 - 0.04, SKID1 + 0.02))
    tf -= 15.0 * skid
    squash += 0.08 * skid
    x += 0.012 * skid * math.sin(t * 2 * math.pi * 16.0)                       # judder "끼이익"
    if skid > 0:
        pivot = (0.0, -0.16)
    tf += 16.0 * rc.pulse(t, SKID1 - 0.02, 0.05, 0.12) + 6.0 * rc.settle(t, SKID1 + 0.15, 4.5, 8.0)
    squash += 0.10 * rc.pulse(t, SKID1, 0.03, 0.12)
    # turn to look back at the hole: a quick spin with an overshoot, then the side-on hold
    turn = back_out(t, TURN0, TURN1 - TURN0, 1.5) * (1.0 - rc.slide(t, BACK0, BACK1))
    yaw += LOOK_YAW * turn + 7.0 * rc.settle(t, BACK1, 5.0, 10.0)
    up += rc.hop(t, TURN0, TURN0 + 0.16, 0.05)
    squash += 0.07 * rc.pulse(t, TURN0 + 0.16, 0.02, 0.10)
    # smug: chin up, chest out (stretched tall)
    proud = ramp(t, PROUD0, PROUD0 + 0.12) * (1.0 - ramp(t, CLANK - 0.01, CLANK + 0.03))
    tf -= 11.0 * proud
    squash -= 0.07 * proud
    up += 0.02 * proud * math.sin((t - PROUD0) * 2 * math.pi * 4.0)
    # the clank: squashed flat, a stagger, dazed sway, a little shake-off on the turn back
    squash += 0.30 * rc.pulse(t, CLANK, 0.025, 0.22)
    tf += 10.0 * rc.pulse(t, CLANK, 0.03, 0.25)
    if C_HIT and CLANK <= t < CLANK + 0.6:                                    # the Head Hit piece: knocked back, sways
        fh = rc.span(HIT_F0, HIT_F1, (t - CLANK) / 0.6)
        lf, ls = C_HIT.lean(fh)
        l0 = C_HIT.lean(HIT_F0)
        tf += 1.6 * (lf - l0[0])
        ts += 1.6 * (ls - l0[1])
        up += 0.6 * C_HIT.bounce(fh)
    daze = ramp(t, CLANK + 0.10, CLANK + 0.20) * (1.0 - ramp(t, BACK0 + 0.10, BACK1))
    ts += daze * 6.0 * math.sin((t - CLANK) * 2 * math.pi * 1.8)
    squash += 0.05 * daze
    up += rc.hop(t, BACK0 + 0.02, BACK0 + 0.20, 0.045)
    squash += 0.08 * rc.pulse(t, BACK0 + 0.20, 0.02, 0.10)

    e = rc.env(t, LENGTH, 0.10, 0.12)
    hl, hr = hands_at(t)
    return rc.Body(x=x * e, fwd=fwd * e, up=up * e, yaw=yaw, tilt_fwd=tf * e, tilt_side=ts * e, pivot=pivot,
                   squash=squash * e, hands={"L": tuple(hl), "R": tuple(hr)})


R.bake(body, LENGTH)
ALL = range(1, R.total + 1)


def body_m(frame):
    return R.body_at(frame).matrix()


def at(t, local):
    """World position of a knight-local point (rest pose world coordinates) at emote time t."""
    return body_m(R.f(t)) @ Vector(local)


# ---------------------------------------------------------------- materials
def glow(name, color, strength=2.0, alpha=1.0):
    return rc.mat(name, color, 0.6, strength, alpha=alpha)


M_WOOD = rc.mat("FenceWood", rc.WOOD_LIGHT, 0.85)
M_WOOD_D = rc.mat("FenceWoodDark", rc.WOOD, 0.85)
M_STONE = rc.mat("WallStone", (0.42, 0.36, 0.30), 0.9)
M_STONE_D = rc.mat("WallStoneDark", (0.32, 0.27, 0.23), 0.9)
M_SHOE = rc.mat("Horseshoe", rc.STEEL, 0.35, metallic=0.85)
M_FIRE = glow("Fire", (1.0, 0.26, 0.02), 1.7)
M_CORE = glow("FireCore", (1.0, 0.62, 0.10), 1.9)
M_SPARK = glow("Spark", (1.0, 0.78, 0.30), 1.8)
M_STEAM = rc.mat("Steam", rc.STEAM, 1.0, 0.25, alpha=0.75)
M_DUST = rc.mat("Dust", rc.DUST, 1.0, alpha=0.8)
M_SMOKE = rc.mat("Smoke", (0.30, 0.30, 0.32), 1.0, alpha=0.8)
M_STAR = glow("Star", (1.0, 0.80, 0.10), 1.4)


# ---------------------------------------------------------------- prop helpers (as the rook anger preview)
def join(name, parts):
    bpy.context.view_layer.update()
    for o in parts:
        o.data.transform(o.matrix_world)
        o.matrix_world = Matrix.Identity(4)
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    o = bpy.context.active_object
    o.name = name
    return o


def show_between(o, t0, t1):
    if R.f(t0) > 1:
        rc.key_show(o, 1, False)
    rc.key_show(o, R.f(t0), True)
    rc.key_show(o, R.f(t1), False)


def run(o, t0, t1, fn):
    show_between(o, t0, t1)
    for f in range(R.f(t0), R.f(t1) + 1):
        d = fn(R.t(f))
        rc.key(o, f, d.get("loc"), d.get("rot"), d.get("scale"))


def ride(o, t0, t1, local_fn):
    """Prop riding on the knight: matrix = body @ local_fn(t), drawn between t0 and t1."""
    show_between(o, t0, t1)
    for f in range(R.f(t0), R.f(t1) + 1):
        rc.key_matrix(o, f, body_m(f) @ local_fn(R.t(f)))


def copy_of(proto, name):
    o = bpy.data.objects.new(name, proto.data)
    bpy.context.scene.collection.objects.link(o)
    return o


def proto_ball(name, material):
    o = rc.ball(name, 1.0, (0, 0, -50), material)
    o.hide_render = o.hide_viewport = True
    return o


P_STEAM = proto_ball("pSteam", M_STEAM)
P_DUST = proto_ball("pDust", M_DUST)
P_SMOKE = proto_ball("pSmoke", M_SMOKE)
P_FIRE = proto_ball("pFire", M_FIRE)
P_CORE = proto_ball("pCore", M_CORE)


def puff(proto, t0, life, start, end, r0, r1, name="puff"):
    o = copy_of(proto, name)
    a, b = Vector(start), Vector(end)

    def fn(t):
        u = min(max((t - t0) / life, 0.0), 1.0)
        e = 1 - (1 - u) ** 2
        s = rc.lerp(r0, r1, e) * (1.0 - rc.ramp(u, 0.55, 1.0))
        return dict(loc=a.lerp(b, e), scale=max(s, 0.001))
    run(o, t0, t0 + life, fn)
    return o


def star_mesh(name, material, points=5, r_in=0.45):
    verts = [(0, 0, 0)]
    for i in range(points * 2):
        a = math.pi * i / points + math.pi / 2
        r = 1.0 if i % 2 == 0 else r_in
        verts.append((r * math.cos(a), r * math.sin(a), 0))
    faces = [(0, 1 + i, 1 + (i + 1) % (points * 2)) for i in range(points * 2)]
    return rc.mesh_from(name, verts, faces, material)


CAM_DIR = Vector((-rc.HEIGHT * 1.4, -rc.HEIGHT * 2.6, rc.HEIGHT * 0.45)).normalized()


def facing_camera_q(roll=0.0):
    return CAM_DIR.to_track_quat('Z', 'Y') @ Matrix.Rotation(roll, 4, 'Z').to_quaternion()


def flash(t0, pos, size, frames=4, name="flash", material=None):
    o = star_mesh(name, material or M_SPARK, 8, 0.40)
    o.rotation_mode = 'QUATERNION'
    o.rotation_quaternion = facing_camera_q(random.random())
    sizes = [0.7, 1.15, 1.0, 0.6, 0.35, 0.2, 0.1]

    def fn(t):
        i = min(max(int(round((t - t0) * rc.FPS)), 0), len(sizes) - 1)
        return dict(loc=Vector(pos), scale=size * sizes[i])
    run(o, t0, t0 + frames / rc.FPS, fn)


def light_flash(t0, pos, energy, color, frames):
    d = bpy.data.lights.new("FL", 'POINT')
    d.color = color
    d.shadow_soft_size = 0.15
    o = bpy.data.objects.new("FL", d)
    bpy.context.scene.collection.objects.link(o)
    o.location = pos
    for i, k in ((-1, 0.0), (0, 1.0), (1, 0.8), (frames, 0.0)):
        d.energy = energy * k
        d.keyframe_insert("energy", frame=R.f(t0) + i)


def horseshoe_mesh(name, material, flat=False, r_out=0.075, r_in=0.045, thick=0.018, open_deg=70.0, n=16):
    """A horseshoe in the XY plane, open end toward +Y, centred on the origin. flat=True: a ribbon on the floor
    (the fire print), else a solid shoe with thickness."""
    verts, faces = [], []
    a0 = math.radians(90 + open_deg / 2)
    a1 = math.radians(90 - open_deg / 2) + 2 * math.pi
    zs = (0.0,) if flat else (-thick / 2, thick / 2)
    for k in range(n + 1):
        a = rc.lerp(a0, a1, k / n)
        c, s = math.cos(a), math.sin(a)
        for z in zs:
            verts.append((r_out * c, r_out * s, z))
            verts.append((r_in * c, r_in * s, z))
    per = 2 * len(zs)
    for k in range(n):
        b0, b1 = k * per, (k + 1) * per
        faces.append((b0, b1, b1 + 1, b0 + 1))                            # bottom (or the ribbon)
        if not flat:
            faces.append((b0 + 2, b0 + 3, b1 + 3, b1 + 2))                # top
            faces.append((b0, b0 + 2, b1 + 2, b1))                        # outer wall
            faces.append((b0 + 1, b1 + 1, b1 + 3, b0 + 3))                # inner wall
    if not flat:
        for b0 in (0, n * per):
            faces.append((b0, b0 + 1, b0 + 3, b0 + 2))
    return rc.mesh_from(name, verts, faces, material)


def flat_bar(name, length, width, material, z=0.004):
    """A thin strip on the floor along Y, origin at its middle."""
    return rc.mesh_from(name, [(-width / 2, -length / 2, z), (width / 2, -length / 2, z),
                               (width / 2, length / 2, z), (-width / 2, length / 2, z)], [(0, 1, 2, 3)], material)


# ---------------------------------------------------------------- anger tint on the knight
for f in ALL:
    t = R.t(f)
    k = ramp(t, 0.05, 0.6) * 0.18 + 0.22 * ramp(t, IGNITE, IGNITE + 0.25)
    k *= 1.0 - ramp(t, CLANK - 0.02, CLANK + 0.20)
    soot = rc.pulse(t, CLANK + 0.02, 0.04, 0.60)
    if soot > k:
        R.key_tint(f, rc.SOOT, 0.55 * soot)
    else:
        R.key_tint(f, (0.95, 0.12, 0.03), k * (0.85 + 0.15 * math.sin(t * 2 * math.pi * 5.0)))

# ---------------------------------------------------------------- step 1: snorts, eye sparks, scrape dust and lines
NOSTRILS = [Vector((sx * 0.036, -0.383, 0.800)) for sx in (1, -1)]
for s in SNORTS:
    for n in NOSTRILS:
        for k in range(5):
            t0 = s + k * 0.022
            p0 = at(t0, n)
            d = (at(t0, n + Vector((n.x * 1.2, -0.30, -0.22))) - p0)
            puff(P_STEAM, t0, 0.34, p0, p0 + d * (1.0 + 0.25 * k), 0.018, 0.06 + 0.008 * k, "snort")

EYES = [Vector((sx * 0.118, -0.140, 0.925)) for sx in (1, -1)]
for k, t0 in enumerate((0.08, 0.40, 0.72)):
    for e in EYES:
        p = at(t0, e + Vector((math.copysign(0.03, e.x), -0.01, 0.0)))
        flash(t0, p, 0.075 if k < 2 else 0.10, 4, "eye_spark", M_SPARK)

M_SCRAPE = rc.mat("ScrapeLine", (0.20, 0.17, 0.14), 1.0, alpha=0.9)
for i, a in enumerate(SCRAPES):
    for f in range(R.f(a), R.f(a + 0.16) + 1):                                  # dust kicked back
        t0 = R.t(f)
        if f % 2:
            continue
        p0 = Vector((-0.16 + random.uniform(-0.03, 0.03), 0.10, 0.04))
        puff(P_DUST, t0, 0.42, p0, p0 + Vector((random.uniform(-0.10, 0.05), random.uniform(0.35, 0.55),
                                                random.uniform(0.10, 0.25))), 0.03, 0.08, "scrape_dust")
    for j in range(2):                                                          # two scratched lines each
        o = flat_bar("scrape_line", 0.26, 0.016, M_SCRAPE, 0.0045)
        x0 = -0.15 + (j - 0.5) * 0.045 + i * 0.012
        run(o, a + 0.05, SLAM + 0.25, lambda t, x0=x0, a=a: dict(
            loc=(x0, 0.13 + 0.13 * min(ramp(t, a + 0.05, a + 0.17), 1.0) + S(t), 0.0),
            scale=(1.0, max(ramp(t, a + 0.05, a + 0.17), 0.02), 1.0)))
for f in ALL:
    t = R.t(f)
    rc.key_alpha(M_SCRAPE, f, 0.9 * (1.0 - ramp(t, SLAM + 0.05, SLAM + 0.25)))

# ---------------------------------------------------------------- the mane catches fire
def mane_profile():
    """Points along the back of the mane (rest pose), measured from the mesh: the hindmost vertex per height band."""
    mw = R.mesh.matrix_world
    pts = [mw @ v.co for v in R.mesh.data.vertices]
    out = []
    z = 0.70
    while z < 1.24:
        band = [p for p in pts if abs(p.z - z) < 0.03 and abs(p.x) < 0.08]
        if band:
            p = max(band, key=lambda q: q.y)
            out.append(Vector((0.0, p.y - 0.035, p.z)))
        z += 0.065
    return out


MANE = mane_profile()
print("MANE", [tuple(round(c, 3) for c in p) for p in MANE])


def flame_mesh(name, material, r=0.055, h=1.0):
    """A flame tongue: a cone with its base on the origin, pointing +Z, height 1 (scaled per frame)."""
    o = rc.cyl(name, r, h, (0, 0, h / 2), material, 8, cone_top=0.0)
    bpy.context.view_layer.update()
    o.data.transform(o.matrix_world)
    o.matrix_world = Matrix.Identity(4)
    return o


FIRE_END = DOUSE + 0.10


def fire_size(t):
    g = back_out(t, IGNITE, 0.22, 1.8) if t < IGNITE + 0.22 else 1.0
    g *= 1.0 - ramp(t, DOUSE, DOUSE + 0.08)
    g *= 1.0 + 0.35 * rc.pulse(t, SLAM, 0.03, 0.25) + 0.30 * rc.pulse(t, WALL, 0.03, 0.25)
    return max(g, 0.0)


for i, mp in enumerate(MANE):
    mid = 1.0 - abs(i - (len(MANE) - 1) * 0.55) / max(len(MANE), 1) * 1.2      # tallest in the middle
    for layer, (mtl, wscale, hscale) in enumerate(((M_FIRE, 1.0, 1.0), (M_CORE, 0.55, 0.6))):
        o = flame_mesh("mane_fire", mtl)
        ph = random.random() * math.tau
        fq = 7.0 + random.random() * 4.0

        def local(t, mp=mp, ph=ph, fq=fq, mid=mid, wscale=wscale, hscale=hscale, layer=layer):
            g = fire_size(t)
            v = flow_v(t) / V_RUN
            lean = rc.lerp(0.22, 1.05, v)                     # streams back more while galloping
            d = Vector((0.0, math.sin(lean) * (0.6 + mp.z - 0.70), math.cos(lean))).normalized()
            fl = 1.0 + 0.30 * math.sin(t * math.tau * fq + ph) + 0.15 * math.sin(t * math.tau * 17 + ph * 2)
            h = (0.26 + 0.16 * mid) * hscale * g * fl * (1.0 + 0.4 * v)
            w = wscale * max(g, 0.001) * (0.9 + 0.15 * math.sin(t * 23 + ph))
            q = Vector((0, 0, 1)).rotation_difference(d)
            return (Matrix.Translation(mp + Vector((0, -0.01 * layer, 0))) @ q.to_matrix().to_4x4()
                    @ Matrix.Diagonal((w, w, max(h, 0.002), 1.0)))
        ride(o, IGNITE, FIRE_END, local)

# "화르륵": the ignition flash runs up the mane
for i, mp in enumerate(MANE):
    flash(IGNITE + 0.025 * i, at(IGNITE + 0.025 * i, mp + Vector((0, 0.05, 0.02))), 0.11, 4, "ignite",
          M_CORE)
# embers streaming off the mane
for i in range(70):
    t0 = IGNITE + 0.05 + i * (DOUSE - IGNITE - 0.12) / 70
    mp = MANE[random.randrange(len(MANE))]
    p0 = at(t0, mp + Vector((random.uniform(-0.04, 0.04), 0.06, 0.08)))
    v = flow_v(t0) / V_RUN
    p1 = p0 + Vector((random.uniform(-0.12, 0.12), 0.25 + 0.75 * v, 0.35 - 0.15 * v))
    puff(P_CORE if i % 3 == 0 else P_FIRE, t0, 0.32, p0, p1, 0.022, 0.010, "ember")
# fire light on the head
fl = bpy.data.lights.new("ManeLight", 'POINT')
fl.color = (1.0, 0.5, 0.15)
fl.shadow_soft_size = 0.2
flo = bpy.data.objects.new("ManeLight", fl)
bpy.context.scene.collection.objects.link(flo)
for f in ALL:
    t = R.t(f)
    fl.energy = 60.0 * fire_size(t) * (0.85 + 0.15 * math.sin(t * 41))
    fl.keyframe_insert("energy", frame=f)
    rc.key(flo, f, loc=body_m(f) @ Vector((0.0, 0.42, 1.05)))
# step 5: the fire goes out - "pfft", one line of smoke
for i, mp in enumerate(MANE):
    puff(P_SMOKE, DOUSE + 0.01 * i, 0.35, at(DOUSE, mp), at(DOUSE, mp) + Vector((0, 0.08, 0.20)), 0.03, 0.07,
         "douse")
for i in range(9):
    t0 = DOUSE + 0.08 + i * 0.07
    p0 = at(t0, MANE[len(MANE) // 2] + Vector((0, 0.02, 0.05)))
    puff(P_SMOKE, t0, 0.55, p0, p0 + Vector((0.03 * math.sin(i), 0.04, 0.42)), 0.025, 0.045, "smoke_line")

# ---------------------------------------------------------------- red horseshoe glow under the feet while rearing
M_FLOORGLOW = rc.mat("FloorGlow", (1.0, 0.10, 0.03), 0.8, 2.0, alpha=0.8)
big_shoe = horseshoe_mesh("floor_shoe", M_FLOORGLOW, flat=True, r_out=0.60, r_in=0.45, open_deg=120.0, n=28)
big_shoe.rotation_euler = (0, 0, math.pi)           # open end toward the front: a U, never a ring
show_between(big_shoe, REAR, SLAM + 0.40)
for f in range(R.f(REAR), R.f(SLAM + 0.40) + 1):
    t = R.t(f)
    rc.key(big_shoe, f, loc=(0, 0.02 + S(t), 0.005), scale=back_out(t, REAR, 0.18, 1.8) if t < REAR + 0.18 else 1.0)
for f in ALL:
    t = R.t(f)
    on = ramp(t, REAR, REAR + 0.10) * (1.0 - ramp(t, SLAM + 0.10, SLAM + 0.38))
    rc.key_glow(M_FLOORGLOW, f, (1.0 + 0.4 * math.sin(t * 2 * math.pi * 4.0)) * on
                + 2.5 * rc.pulse(t, SLAM, 0.02, 0.2))
    rc.key_alpha(M_FLOORGLOW, f, 0.8 * on)

# ---------------------------------------------------------------- step 3: slam dust (two lines sideways, not a ring)
for side in (1, -1):
    for k in range(7):
        p0 = Vector((side * 0.20, -0.10 + 0.05 * k - 0.15, 0.04))
        puff(P_DUST, SLAM, 0.42, p0, p0 + Vector((side * random.uniform(0.45, 0.75), 0.25 + 0.1 * k, 0.12)),
             0.04, 0.09, "slam_dust")
flash(SLAM, (0.0, -0.36, 0.06), 0.16, 4, "slam_flash", M_CORE)

# ---------------------------------------------------------------- fire horseshoe prints, one per hoof beat
FOOT = {1.0: Vector((rc.FOOT_R, -0.08, 0.0)), -1.0: Vector((-rc.FOOT_R, -0.08, 0.0))}
for i, (tb, side) in enumerate(BEATS):
    mt = rc.mat("Print%d" % i, (1.0, 0.22, 0.02), 0.8, 1.8, alpha=0.95)
    o = horseshoe_mesh("fire_print", mt, flat=True, r_out=0.115, r_in=0.072, open_deg=80.0)
    life = 0.55
    base = FOOT[side]

    def fn(t, tb=tb, base=base):
        y = base.y + S(t) - S(tb)
        return dict(loc=(base.x, y, 0.006), scale=back_out(t, tb, 0.06, 2.0) if t < tb + 0.06 else 1.0)
    run(o, tb, min(tb + life, SKID1), fn)
    for f in range(R.f(tb), R.f(min(tb + life, SKID1)) + 1):
        u = (R.t(f) - tb) / life
        b = rc.bsdf(mt)
        col = Vector(rc.SPARK).lerp(Vector(rc.FIRE), min(u * 2.5, 1.0)).lerp(Vector((0.5, 0.05, 0.02)),
                                                                             ramp(u, 0.4, 1.0))
        for sock in ("Base Color", "Emission Color"):
            b.inputs[sock].default_value = (*col, 1)
            b.inputs[sock].keyframe_insert("default_value", frame=f)
        rc.key_glow(mt, f, 3.5 * (1.0 - ramp(u, 0.5, 1.0)) + 0.3)
        rc.key_alpha(mt, f, 0.95 * (1.0 - ramp(u, 0.65, 1.0)))
    # a few sparks kicked up off each beat
    for k in range(2):
        p0 = Vector((base.x, base.y, 0.03))
        puff(P_CORE, tb, 0.20, p0, p0 + Vector((random.uniform(-0.12, 0.12), random.uniform(0.25, 0.45),
                                               random.uniform(0.10, 0.22))), 0.016, 0.008, "hoof_spark")

# ---------------------------------------------------------------- floor streaks and air speed lines
M_STREAK = rc.mat("FloorStreak", (0.85, 0.86, 0.88), 0.9, 0.2, alpha=0.6)
LANES = [0.42, 0.62, 0.85, 1.10, 1.35, -0.45, -0.66, -0.90, -1.15, -1.40]
STREAK_SPAN = 4.8
for li, lx in enumerate(LANES):
    for k in range(3):
        o = flat_bar("floor_streak", 0.55, 0.018, M_STREAK, 0.0035)
        y0 = -2.4 + k * STREAK_SPAN / 3 + li * 0.37

        def fn(t, y0=y0):
            v = flow_v(t) / V_RUN
            y = (y0 + S(t) + 2.4) % STREAK_SPAN - 2.4
            edge = min(1.0, (2.4 - abs(y)) / 0.6)
            return dict(loc=(lx, y, 0.0), scale=(1.0, max(v * edge * 1.4, 0.001), 1.0))
        run(o, SLAM, SKID1 + 0.02, fn)

M_SPEED = rc.mat("SpeedLine", (1.0, 1.0, 1.0), 0.5, 1.2, alpha=0.75)
for i in range(44):
    t0 = SLAM + 0.12 + i * (WALL - SLAM - 0.10) / 44
    side = 1 if i % 2 else -1
    x0 = side * random.uniform(0.45, 0.85)
    z0 = random.uniform(0.15, 1.35)
    o = rc.box("speed_line", (0.010, 0.60, 0.010), (0, 0, 0), M_SPEED)
    life = 0.28

    def fn(t, t0=t0, x0=x0, z0=z0):
        u = (t - t0) / life
        return dict(loc=(x0, rc.lerp(-1.3, 1.5, u), z0), scale=(1.0, max(math.sin(min(max(u, 0), 1) * math.pi), 0.01),
                                                             1.0))
    run(o, t0, t0 + life, fn)


# ---------------------------------------------------------------- the two wooden fences
FENCE_W, FENCE_H = 1.34, 0.52      # waist height, top rail below WAIST_Z


def fence_parts():
    """Pieces in fence-local coordinates (fence centred on x = 0, y = 0, standing on the floor)."""
    parts = []
    for sx in (-1, 1):
        parts.append(("post", rc.box("fence_post", (0.07, 0.07, FENCE_H + 0.04), (sx * FENCE_W / 2, 0, (FENCE_H + 0.04) / 2),
                                     M_WOOD_D)))
    for z in (0.22, 0.44):
        for sx in (-1, 1):                    # each rail breaks in the middle
            o = rc.box("fence_rail", (FENCE_W / 2 + 0.02, 0.045, 0.09), (sx * FENCE_W / 4, -0.04, z), M_WOOD)
            parts.append(("rail", o))
    o = rc.box("fence_post_mid", (0.06, 0.06, FENCE_H), (0.0, 0.0, FENCE_H / 2), M_WOOD_D)
    parts.append(("mid", o))
    return parts


def fence_hit_y(th):
    """Where the fence face must be when the chest meets it."""
    return min(at(th, (0.0, -0.29, 0.46)).y, at(th, (0.0, -0.30, 0.30)).y) - 0.02


def gravity(p0, v0, dt, g=7.5):
    return p0 + v0 * dt + Vector((0, 0, -0.5 * g * dt * dt))


for fi, th in enumerate(FENCES):
    yh = fence_hit_y(th)
    t_show = th - 0.48
    for kind, o in fence_parts():
        bpy.context.view_layer.update()
        c = o.location.copy()                             # rc.box keeps the mesh centred on its origin
        side = 1.0 if c.x > 0.01 else (-1.0 if c.x < -0.01 else random.choice((-1.0, 1.0)))
        vel = Vector((side * random.uniform(1.4, 2.4), random.uniform(1.0, 2.2), random.uniform(1.6, 2.8)))
        if kind == "mid":
            vel = Vector((side * 2.6, 0.6, 3.2))
        spin = Vector((random.uniform(-14, 14), random.uniform(-14, 14), random.uniform(-10, 10)))

        def fn(t, c=c, vel=vel, spin=spin, th=th, yh=yh):
            if t < th:
                rise = back_out(t, t_show, 0.14, 1.6) if t < t_show + 0.14 else 1.0
                y = yh + S(t) - S(th)
                return dict(loc=(c.x, c.y + y, c.z - 0.6 * (1.0 - min(rise, 1.0))), rot=(0, 0, 0),
                            scale=max(min(rise, 1.2), 0.01))
            dt = t - th
            p = gravity(Vector((c.x, c.y + yh, c.z)), vel, dt)
            p.y += S(t) - S(th)                                   # and the world keeps running back
            if p.z < 0.05:
                p.z = 0.05
            r = spin * dt
            return dict(loc=p, rot=(r.x, r.y, r.z), scale=1.0 - ramp(dt, 0.55, 0.80) * 0.999)
        run(o, t_show, th + 0.80, fn)
    # the crash: flash, splinters, dust
    hp = Vector((0.0, yh, 0.40))
    flash(th, hp + Vector((0, -0.05, 0.0)), 0.20, 4, "fence_flash", M_CORE)
    for k in range(16):
        p0 = hp + Vector((random.uniform(-0.45, 0.45), 0, random.uniform(-0.2, 0.15)))
        o = rc.box("splinter", (0.018, 0.018, random.uniform(0.07, 0.14)), (0, 0, 0), M_WOOD)
        vel = Vector((random.uniform(-2.2, 2.2), random.uniform(-1.4, 1.6), random.uniform(1.0, 3.0)))
        spin = Vector((random.uniform(-25, 25), random.uniform(-25, 25), 0))

        def fn(t, p0=p0, vel=vel, spin=spin, th=th):
            dt = t - th
            p = gravity(p0, vel, dt)
            p.y += S(t) - S(th)
            p.z = max(p.z, 0.02)
            return dict(loc=p, rot=tuple(spin * dt), scale=1.0 - 0.999 * ramp(dt, 0.4, 0.6))
        run(o, th, th + 0.6, fn)
    for k in range(6):
        p0 = hp + Vector((random.uniform(-0.5, 0.5), 0.05, -0.30))
        puff(P_DUST, th, 0.45, p0, p0 + Vector((random.uniform(-0.3, 0.3), 1.0, 0.18)), 0.05, 0.11, "fence_dust")

# ---------------------------------------------------------------- the wall with the knight-shaped hole
WALL_W, WALL_H, WALL_T = 1.36, 1.50, 0.16       # two body widths at most (skirt 0.68 wide)
BR_W, BR_H = WALL_W / 20, WALL_H / 30
# chess-knight profile, snout toward -X (u right on the wall seen from the front, w up); about 0.9 wide, 1.42 tall
HOLE = [(-0.42, 0.00), (0.42, 0.00), (0.42, 0.11), (0.33, 0.19), (0.30, 0.34), (0.33, 0.52), (0.39, 0.70),
        (0.43, 0.90), (0.38, 1.08), (0.27, 1.22), (0.16, 1.43), (0.06, 1.30), (-0.05, 1.42), (-0.12, 1.24),
        (-0.30, 1.08), (-0.45, 0.92), (-0.48, 0.80), (-0.40, 0.72), (-0.20, 0.76), (-0.13, 0.62),
        (-0.22, 0.42), (-0.30, 0.20), (-0.42, 0.11)]


def inside(pt, poly):
    x, y = pt
    c = False
    j = len(poly) - 1
    for i in range(len(poly)):
        xi, yi = poly[i]
        xj, yj = poly[j]
        if (yi > y) != (yj > y) and x < (xj - xi) * (y - yi) / (yj - yi) + xi:
            c = not c
        j = i
    return c


HOLE_K = 0.9                        # the profile scaled down: a thicker frame of wall around it


def brick_in_hole(u0, u1, w0, w1):
    pts = [(rc.lerp(u0, u1, a) / HOLE_K, rc.lerp(w0, w1, b) / HOLE_K) for a in (0.15, 0.5, 0.85) for b in (0.2, 0.8)]
    return sum(inside(p, HOLE) for p in pts) >= 3


solid, holed_bricks = [], []
for row in range(30):
    w0 = row * BR_H
    shift = (BR_W / 2) if row % 2 else 0.0
    u = -WALL_W / 2 - shift
    col = 0
    while u < WALL_W / 2 - 1e-6:
        u0, u1 = max(u, -WALL_W / 2), min(u + BR_W, WALL_W / 2)
        if u1 - u0 > 0.01:
            dark = (row * 7 + col * 3) % 5 == 0
            b = rc.box("brick", (u1 - u0 - 0.006, WALL_T, BR_H - 0.006), ((u0 + u1) / 2, 0, w0 + BR_H / 2),
                       M_STONE_D if dark else M_STONE)
            (holed_bricks if brick_in_hole(u0, u1, w0, w0 + BR_H) else solid).append(b)
        u += BR_W
        col += 1
print("WALL bricks", len(solid), "hole", len(holed_bricks))
wall = join("wall", solid)
# keep the hole bricks as separate debris; the plug drawn before the hit is a copy of all of them joined
plug_parts = []
for b in holed_bricks:
    c = b.copy()
    c.data = b.data.copy()
    bpy.context.scene.collection.objects.link(c)
    plug_parts.append(c)
plug = join("wall_plug", plug_parts)

WALL_SHOW = WALL - 0.26
WALL_GONE = BACK0 + 0.20


def wall_hit_y():
    """The wall's near face meets the snout at WALL."""
    return at(WALL, rc.SNOUT).y + WALL_T / 2 - 0.03


WY = wall_hit_y()
print("WALL_Y hit %.2f rest %.2f" % (WY, WY + S(LENGTH) - S(WALL)))


def wall_y(t):
    return WY + S(t) - S(WALL)


def wall_fn(t):
    rise = back_out(t, WALL_SHOW, 0.16, 1.4) if t < WALL_SHOW + 0.16 else 1.0
    sink = ramp(t, WALL_GONE - 0.28, WALL_GONE)
    z = -WALL_H * (1.0 - min(rise, 1.0)) - WALL_H * 1.02 * sink
    shake = 0.015 * rc.settle(t, WALL, 9.0, 9.0)
    return dict(loc=(shake, wall_y(t), z))


run(wall, WALL_SHOW, WALL_GONE, wall_fn)
run(plug, WALL_SHOW, WALL, wall_fn)
for f in range(R.f(WALL_GONE - 0.30), R.f(WALL_GONE) + 1):                      # dust as it sinks
    if f % 3 == 0:
        t0 = R.t(f)
        p0 = Vector((random.uniform(-0.6, 0.6), wall_y(t0) + random.uniform(-0.1, 0.1), 0.03))
        puff(P_DUST, t0, 0.35, p0, p0 + Vector((0, random.uniform(-0.2, 0.2), 0.18)), 0.04, 0.08, "sink_dust")

# the hole bricks burst out ahead of the knight (toward -Y), fall and get carried back by the run
for bi, b in enumerate(holed_bricks):
    if bi % 3:                                            # two in three crumble to dust at once
        rc.key_show(b, 1, False)
        continue
    c = b.location.copy()                                 # rc.box keeps the mesh centred on its origin
    up_k = c.z / WALL_H
    vel = Vector((c.x * random.uniform(2.0, 4.0) + random.uniform(-0.5, 0.5), -random.uniform(0.5, 1.4),
                  random.uniform(0.6, 2.4) + 1.2 * up_k))
    spin = Vector((random.uniform(-16, 16), random.uniform(-16, 16), random.uniform(-10, 10)))

    def fn(t, c=c, vel=vel, spin=spin):
        dt = max(t - WALL, 0.0)
        p = gravity(Vector((c.x, WY + c.y, c.z)), vel, dt, 8.5)
        landed = p.z < BR_H / 2
        p.z = max(p.z, BR_H / 2)
        p.y += S(t) - S(WALL)
        r = spin * min(dt, 0.45)
        return dict(loc=p, rot=tuple(r), scale=0.85 - 0.849 * ramp(dt, 0.50, 0.72))
    run(b, WALL, WALL + 0.72, fn)
# crash flash, stone chips, a ring of dust standing up IN the wall plane (not on the floor)
flash(WALL, (0.0, WY - WALL_T, 0.80), 0.26, 4, "wall_flash", M_CORE)
light_flash(WALL, (0.0, WY - 0.6, 0.9), 60.0, (1.0, 0.75, 0.45), 5)
M_CHIP = rc.mat("Chip", (0.48, 0.46, 0.44), 0.9)
for k in range(30):
    p0 = Vector((random.uniform(-0.3, 0.3), WY - WALL_T / 2, random.uniform(0.3, 1.2)))
    o = rc.box("chip", (0.03, 0.03, 0.025), (0, 0, 0), M_CHIP)
    vel = Vector((random.uniform(-2.5, 2.5), -random.uniform(1.5, 3.5), random.uniform(0.5, 3.0)))

    def fn(t, p0=p0, vel=vel):
        dt = t - WALL
        p = gravity(p0, vel, dt, 9.0)
        p.z = max(p.z, 0.015)
        p.y += S(t) - S(WALL)
        return dict(loc=p, rot=(dt * 20, dt * 13, 0), scale=1.0 - 0.999 * ramp(dt, 0.5, 0.7))
    run(o, WALL, WALL + 0.7, fn)
M_DRING = rc.mat("DustRing", rc.DUST, 1.0, alpha=0.35)
dring = rc.ring("wall_dust_ring", 1.0, 0.05, (0, 0, 0), M_DRING)
dring.rotation_euler = (math.pi / 2, 0, 0)                 # stands up in the wall's plane


def dring_fn(t):
    u = min(max((t - WALL) / 0.55, 0.0), 1.0)
    e = 1 - (1 - u) ** 3
    rc.key_alpha(M_DRING, R.f(t), 0.35 * (1.0 - ramp(u, 0.3, 1.0)))
    return dict(loc=(0.0, wall_y(t) - WALL_T, 0.72), scale=rc.lerp(0.35, 0.95, e))


run(dring, WALL, WALL + 0.55, dring_fn)
for k in range(14):
    a = k * math.tau / 14
    p0 = Vector((0.4 * math.cos(a), WY - WALL_T, 0.72 + 0.55 * math.sin(a)))
    puff(P_DUST, WALL, 0.5, p0, p0 + Vector((0.5 * math.cos(a), -0.35, 0.5 * math.sin(a))), 0.05, 0.11, "wall_dust")

# ---------------------------------------------------------------- the horseshoe: flies off at the wall, falls back - "깡"
shoe = horseshoe_mesh("horseshoe", M_SHOE, flat=False, r_out=0.085, r_in=0.052, thick=0.022)
SHOE_UP0 = WALL + 0.02
SHOE_DOWN0 = CLANK - 0.36
HEAD_TOP = Vector((0.0, -0.02, 1.20))


def shoe_fn(t):
    if t < SHOE_DOWN0:
        dt = t - SHOE_UP0
        p = Vector((0.10, -0.12, 0.05)) + Vector((-0.3, -0.4, 6.5)) * dt
        return dict(loc=p, rot=(dt * 30, dt * 9, dt * 4))
    if t <= CLANK:
        u = (t - SHOE_DOWN0) / (CLANK - SHOE_DOWN0)
        top = at(CLANK, HEAD_TOP) + Vector((0, 0, 0.06))
        p = top + Vector((0.06, 0.0, 2.6)) * (1.0 - u * u) * 1.0
        return dict(loc=p, rot=(u * 9 + 1.0, u * 4, 0.3))
    dt = t - CLANK                                           # bounces off to the side and lands
    top = at(CLANK, HEAD_TOP) + Vector((0, 0, 0.06))
    p = gravity(top, Vector((0.9, 0.55, 1.6)), dt, 9.0)
    if p.z < 0.011:
        p.z = 0.011
        return dict(loc=p, rot=(0, 0, 0.6 + dt))
    return dict(loc=p, rot=(1.0 + dt * 16, dt * 9, 0.3))


run(shoe, SHOE_UP0, LENGTH - 0.10, shoe_fn)
for f in range(R.f(LENGTH - 0.30), R.f(LENGTH - 0.10) + 1):
    rc.key(shoe, f, scale=max(1.0 - ramp(R.t(f), LENGTH - 0.30, LENGTH - 0.12), 0.001))
rc.key(shoe, R.f(LENGTH - 0.31), scale=1.0)
flash(SHOE_UP0, (0.12, -0.15, 0.10), 0.14, 3, "shoe_off", M_SPARK)
# "팅": a glint as it turns at the top of the sky; "깡": star burst on the head
flash(SHOE_DOWN0 + 0.02, at(CLANK, HEAD_TOP) + Vector((0.06, 0, 2.55)), 0.12, 4, "ting", M_SPARK)
flash(CLANK, at(CLANK, HEAD_TOP) + Vector((0, -0.03, 0.10)), 0.18, 5, "clank", M_CORE)
light_flash(CLANK, at(CLANK, HEAD_TOP) + Vector((0, -0.25, 0.2)), 25.0, (1.0, 0.9, 0.6), 4)

# dizzy stars around the head
for k in range(3):
    o = star_mesh("daze_star", M_STAR, 5, 0.45)
    o.rotation_mode = 'XYZ'

    def fn(t, k=k):
        a = (t - CLANK) * 2 * math.pi * 1.6 + k * math.tau / 3
        c = at(t, (0.0, -0.02, 1.36))
        s = 0.055 * back_out(t, CLANK + 0.04, 0.12, 1.5) * (1.0 - ramp(t, BACK0 + 0.05, BACK0 + 0.25))
        return dict(loc=c + Vector((0.22 * math.cos(a), 0.22 * math.sin(a), 0.03 * math.sin(a * 2))),
                    rot=(math.radians(70), 0, a), scale=max(s, 0.001))
    run(o, CLANK + 0.04, BACK0 + 0.25, fn)

# ---------------------------------------------------------------- step 5: skid lines (burnt) and smoke off the feet
M_SKID = rc.mat("SkidLine", (0.06, 0.04, 0.03), 1.0, alpha=0.95)
M_SKIDG = rc.mat("SkidGlow", rc.FIRE, 0.8, 2.5, alpha=0.95)
for f in range(R.f(SKID0), R.f(SKID1 - 0.04) + 1):
    t0 = R.t(f)
    seg = max(flow_v(t0) / rc.FPS * 1.15, 0.012)
    for side in (1, -1):
        for mtl, w, z in ((M_SKID, 0.05, 0.0045), (M_SKIDG, 0.018, 0.0050)):
            o = flat_bar("skid", seg, w, mtl, z)

            def fn(t, t0=t0, side=side, seg=seg):
                return dict(loc=(side * rc.FOOT_R, -0.10 + seg / 2 + S(t) - S(t0), 0.0))
            run(o, t0, BACK1, fn)
for f in ALL:
    t = R.t(f)
    rc.key_alpha(M_SKID, f, 0.95 * (1.0 - ramp(t, BACK0, BACK1)))
    rc.key_alpha(M_SKIDG, f, 0.95 * (1.0 - ramp(t, SKID1, SKID1 + 0.5)))
    rc.key_glow(M_SKIDG, f, 2.5 * (1.0 - ramp(t, SKID1, SKID1 + 0.5)))
for i in range(22):
    t0 = SKID0 + i * 0.03
    side = 1 if i % 2 else -1
    p0 = Vector((side * rc.FOOT_R, -0.12, 0.04))
    puff(P_SMOKE if i % 3 else P_DUST, t0, 0.55, p0,
         p0 + Vector((side * random.uniform(0.05, 0.2), random.uniform(0.2, 0.5), random.uniform(0.25, 0.45))),
         0.035, 0.09, "skid_smoke")
# "푸르르" while smug
for n in NOSTRILS:
    for k in range(3):
        t0 = PROUD0 + 0.12 + k * 0.05
        p0 = at(t0, n)
        puff(P_STEAM, t0, 0.30, p0, p0 + (at(t0, n + Vector((0, -0.2, 0.05))) - p0), 0.015, 0.045, "brr")

# ---------------------------------------------------------------- camera
R.frame_stage(look_z=0.78, zoom=1.25)
R.cam_views["far"] = Vector((0, 0, 0.78)) + Vector((-rc.HEIGHT * 5.0, -rc.HEIGHT * 10.0, rc.HEIGHT * 4.5))

SHOP_STILL = 1.42           # candidate for the shop's first frame (EMOTE_SCRIPTS_KNIGHT section 5.6)
STILLS = [0.10, 0.30, 0.66, 0.90,                           # step 1 + crouch
          1.10, SHOP_STILL, 1.66, 1.86,                     # step 2 + slam
          2.05, 2.35, FENCES[0] + 0.03, FENCES[0] + 0.15, 2.90, FENCES[1] + 0.05,   # step 3
          3.55, 3.75, WALL, WALL + 0.06, WALL + 0.15,       # step 4
          4.25, 4.55, 4.75, 4.98, CLANK + 0.03, 5.36, 5.62, 5.85]                    # step 5
_only = os.environ.get("EMOTE_STILLS")
if _only:
    STILLS = [float(x) for x in _only.split(",")]
R.finish(stills=STILLS, still_size=int(os.environ.get("EMOTE_STILL_SIZE", "400")))


# ---------------------------------------------------------------- game-distance silhouette check (stills mode)
def silhouette_pass(times):
    """Renders the far view with everything flat black on white: does the shape read at the game's distance?"""
    scene = R.scene
    sil = bpy.data.materials.new("Silhouette")
    sil.use_nodes = True
    nt = sil.node_tree
    for n in list(nt.nodes):
        if n.type != "OUTPUT_MATERIAL":
            nt.nodes.remove(n)
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (0, 0, 0, 1)
    out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    vl = bpy.context.view_layer
    vl.material_override = sil
    for o in bpy.data.objects:
        if o.name in ("Floor", "HalfStepGuide"):
            o.hide_render = True
            if o.animation_data:
                o.animation_data_clear()
    bg = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (1, 1, 1, 1)
    bg.inputs[1].default_value = 1.0
    scene.view_settings.view_transform = 'Standard'
    R.cam.location = R.cam_views["far"]
    paths = []
    for t in times:
        scene.frame_set(R.f(t))
        p = os.path.join(R.out, NAME + "_stills", "silhouette_far", "t%05.2f.png" % t)
        scene.render.filepath = p
        bpy.ops.render.render(write_still=True)
        paths.append(p)
    rc.contact_sheet(paths, os.path.join(R.out, NAME + "_stills", "sheet_silhouette_far.png"))


if R.mode == "stills" and not _only:
    silhouette_pass([0.30, SHOP_STILL, 2.35, FENCES[0] + 0.05, WALL + 0.06, 4.25, 4.98, CLANK + 0.05])
