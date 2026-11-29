# Knight taunt (paid) "한 판 붙자" - Blender preview of Docs/Project/EMOTE_SCRIPTS_KNIGHT.md section 3.2.
#
# Run: blender -b --factory-startup --python build_joust_taunt.py -- <stills|video|blend> [out_dir] [views]
#
# Everything here (trumpet-banner poles, plumed helmet, striped lance, hobby horse, quintain with shield and sandbag,
# stars, sparks, dust) is a simple stand-in so the user can judge the staging; nothing goes into the game.
#
# Layout (metres, the knight faces -Y, +X is ITS LEFT; the front34 camera sits on its RIGHT-front):
#   * two banner poles stand left and right (x = +-0.80), tops at waist height, a gold trumpet bell on each
#   * the lance is in the LEFT hand (far from the camera, so it never crosses the face); the RIGHT hand holds the reins
#   * the quintain stands one step in front, a little to the knight's left: the shield end of its arm points at the
#     centre line, so the lance hits it; the sandbag end is on the outside. Struck, the arm spins counter-clockwise
#     (seen from above) and the sandbag swings round behind the knight - which has just turned its face to the camera
#     to gloat - and whacks the back of its head.
#
# Mixamo pieces (arm acting and timing only, the knight is one lump - see knight_common.py):
#   Treadmill_Running   109-181   gallop: the reins hand pumps with the clip, the body bobs on the clip's arm cycle
#   SpearStab_Bayonet   9-21/25-37  draw back and thrust of the lance hand
#   HitFromBack_Small   1-30      the jolt forward when the sandbag lands (chest lean, x1.1)
#   Dizzy_Idle          1-129     side rocking while blind (x2.5, 5x faster)
#   LookAround_Nervously 1-120    the blind head turns (its side lean drives the yaw)
#   ShakeItOff          8-64      the shake that throws the helmet (side lean x0.7, its dip as squash)

import math, os, random, sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import knight_common as rc
import bpy
from mathutils import Matrix, Vector

NAME = "knight_joust_taunt"
LENGTH = 5.8

# ---- beat times (seconds of emote time)
T_TRUMP = 0.34                      # 1: chest out, the poles shoot up ("빠라밤")
T_FLAG = (0.30, 0.38)               # left pole, right pole ("착, 착")
T_HELM0, T_CLANK = 0.56, 0.78       # helmet drops onto the head ("철컥")
T_LANCE = 0.96                      # lance pops into the hand, held upright
T_HOB = 1.18                        # 2: hobby horse appears
T_MOUNT = (1.28, 1.52)              # the hop onto it
T_G0, T_G1 = 1.55, 2.60             # gallop in place
T_AIM = (1.62, 1.95)                # the lance comes down to aim
T_QUIN = (1.70, 2.05)               # the quintain rises
T_WIND = 2.62                       # 3: draw back ...
T_HIT = 2.96                        # ... "이랴" thrust, the lance hits the shield ("쾅! 빰!")
T_PROUD = (3.08, 3.36)              # head up, turns its face to the camera, lance up
T_WHACK = 3.46                      # 4: the sandbag lands ("퍽"), helmet over the eyes ("덜컹")
T_BLIND = (3.62, 4.50)              # turns left and right, reaches up, cannot reach
T_SHAKE = (4.50, 4.96)              # shakes it off
T_OFF = 4.80                        # the helmet flies
T_GONE = (4.98, 5.45)               # 5: everything goes away
T_SNORT = 5.16                      # small "푸르르"

HOB_C = Vector((0.06, 0.0, 0.25))   # hobby horse: centre of its pop-in


def back_out(u, s=1.7):
    u = min(max(u, 0.0), 1.0) - 1.0
    return 1.0 + (s + 1) * u * u * u + s * u * u


def track(t, keys):
    """Piecewise curve. keys = [(time, value, ease)], ease of the segment that ENDS at that key:
    's' smooth (default), 'b' overshoot and settle, 'i' speeding up, 'o' slowing down."""
    if t <= keys[0][0]:
        return keys[0][1]
    for a, b in zip(keys, keys[1:]):
        if t <= b[0]:
            u = (t - a[0]) / (b[0] - a[0])
            e = b[2] if len(b) > 2 else 's'
            w = {'s': rc.smooth(u), 'b': back_out(u), 'i': u * u, 'o': 1 - (1 - u) ** 2}[e]
            if isinstance(a[1], tuple):
                return tuple(p + (q - p) * w for p, q in zip(a[1], b[1]))
            return a[1] + (b[1] - a[1]) * w
    return keys[-1][1]


def win(t, a, b, fade=0.08):
    """1 inside [a, b], eased in and out over `fade`."""
    return rc.ramp(t, a - fade, a + fade) * (1.0 - rc.ramp(t, b - fade, b + fade))


def cspan(t, a, b, f0, f1):
    return rc.span(f0, f1, (t - a) / (b - a))


def add3(p, d, k=1.0):
    return (p[0] + d[0] * k, p[1] + d[1] * k, p[2] + d[2] * k)


# ---------------------------------------------------------------- Mixamo pieces
TM = rc.Clip("Treadmill_Running")
SS = rc.Clip("SpearStab_Bayonet")
HB = rc.Clip("HitFromBack_Small")
DZ = rc.Clip("Dizzy_Idle")
LA = rc.Clip("LookAround_Nervously")
SK = rc.Clip("ShakeItOff")
TM_F = (109, 181)
TM_R0 = TM.hands(TM_F[0])["R"]
TM_L0 = TM.hands(TM_F[0])["L"]
SS_L0 = SS.hands(9)["L"]
HB_LEAN0 = HB.lean(1)[0]


def gallop_u(t):
    """0..1 phase of the gallop bob, read off the clip's arm swing: up whenever one arm is far forward (twice a stride)."""
    f = cspan(t, T_G0, T_G1, *TM_F)
    h = TM.hands(f)
    return min(abs(h["R"][1] - h["L"][1]) / 0.11, 1.0)


def g_env(t):
    return rc.ramp(t, T_G0 - 0.03, T_G0 + 0.10) * (1.0 - rc.ramp(t, T_G1 - 0.06, T_G1 + 0.04))


# ---------------------------------------------------------------- the body
REST = rc.HAND_REST
AIM = (0.25, 0.10, 0.50)            # lance hand, aiming
UPRIGHT = (0.27, 0.04, 0.58)        # lance hand, lance held up
REINS = (0.22, 0.12, 0.46)          # reins hand
HIP = (0.28, 0.00, 0.45)

L_HAND = [
    (0.0, REST), (0.20, (0.29, 0.00, 0.47)), (0.34, (0.31, 0.02, 0.56), 'b'), (0.88, (0.29, 0.0, 0.52)),
    (T_LANCE + 0.06, UPRIGHT, 'b'), (T_AIM[0], UPRIGHT), (T_AIM[1], AIM, 'b'), (T_WIND, AIM),
    (T_WIND + 0.20, (0.26, 0.00, 0.53), 'o'), (T_HIT - 0.02, (0.22, 0.16, 0.51), 'i'), (T_HIT + 0.14, (0.24, 0.12, 0.50)),
    (T_PROUD[1], (0.27, 0.06, 0.62), 'b'), (T_WHACK, (0.27, 0.06, 0.62)), (T_WHACK + 0.14, (0.27, 0.10, 0.46), 'i'),
    (T_BLIND[1], (0.27, 0.10, 0.46)), (T_SHAKE[1], (0.28, 0.05, 0.50)), (5.30, REST), (LENGTH, REST)]

R_HAND = [
    (0.0, REST), (0.20, (0.29, 0.00, 0.47)), (0.34, (0.31, 0.02, 0.56), 'b'), (0.88, (0.29, 0.0, 0.52)),
    (T_MOUNT[0], (0.31, 0.0, 0.57)), (T_MOUNT[1] - 0.02, REINS, 'b'), (T_WIND, REINS),
    (T_WIND + 0.20, (0.24, 0.08, 0.50)), (T_HIT, (0.22, 0.14, 0.44), 'i'), (T_HIT + 0.14, (0.24, 0.10, 0.47)),
    (T_PROUD[1], HIP, 'b'), (T_WHACK, HIP), (T_WHACK + 0.10, (0.31, -0.02, 0.60), 'o'),
    # blind: reaches up for the helmet three times, never gets there
    (3.76, (0.20, 0.05, 0.75), 'o'), (3.90, (0.26, 0.08, 0.60)), (4.08, (0.19, 0.03, 0.76), 'o'),
    (4.22, (0.26, 0.06, 0.58)), (4.38, (0.20, 0.06, 0.74), 'o'), (T_BLIND[1], (0.29, 0.0, 0.50)),
    (T_SHAKE[1], (0.29, 0.0, 0.50)), (5.30, REST), (LENGTH, REST)]


def body(t):
    ge = g_env(t)
    gu = gallop_u(t)
    squash = track(t, [
        (0.0, 0.0), (0.20, 0.10), (0.31, -0.12, 'o'), (0.44, -0.07), (T_CLANK - 0.02, -0.06),
        (T_CLANK + 0.02, 0.11, 'i'), (0.92, -0.03, 'o'), (1.05, -0.04), (T_MOUNT[0] - 0.10, -0.02),
        (T_MOUNT[0], 0.12), (T_MOUNT[0] + 0.07, -0.12, 'o'), (T_MOUNT[1] - 0.04, -0.06),
        (T_MOUNT[1] + 0.01, 0.14, 'i'), (1.64, 0.0, 'o'), (T_WIND, 0.0), (T_WIND + 0.20, 0.10),
        (T_HIT - 0.06, -0.14, 'o'), (T_HIT, 0.11, 'i'), (T_HIT + 0.10, -0.02, 'o'), (T_PROUD[1], -0.08),
        (T_WHACK, -0.08), (T_WHACK + 0.04, 0.14, 'i'), (T_WHACK + 0.16, 0.0, 'o'), (T_BLIND[1] - 0.02, 0.0),
        (T_SHAKE[0] + 0.08, 0.10), (T_SHAKE[0] + 0.16, -0.06, 'o'), (T_SHAKE[1], 0.0), (5.36, 0.04),
        (5.48, -0.03), (LENGTH, 0.0)])
    tilt_fwd = track(t, [
        (0.0, 0.0), (0.20, 4.0), (0.34, -12.0, 'b'), (T_CLANK - 0.02, -10.0), (T_CLANK + 0.05, -4.0, 'i'),
        (0.98, -10.0, 'o'), (T_MOUNT[0] - 0.10, -8.0), (T_MOUNT[0], 4.0), (T_MOUNT[0] + 0.12, -6.0),
        (T_MOUNT[1] + 0.01, 6.0, 'i'), (1.66, 3.0), (T_G1, 4.0), (T_WIND + 0.20, -9.0, 'o'),
        (T_HIT, 10.0, 'i'), (T_HIT + 0.12, 5.0), (T_PROUD[1], -14.0, 'b'), (T_WHACK, -14.0),
        (T_WHACK + 0.22, 0.0), (T_BLIND[1], 3.0), (T_SHAKE[1], 0.0), (5.24, -5.0), (5.50, -2.0), (LENGTH, 0.0)])
    tilt_side = 0.0
    yaw = track(t, [
        (0.0, 0.0), (T_PROUD[0], 0.0), (T_PROUD[1], -28.0, 'b'), (T_WHACK, -28.0), (T_WHACK + 0.16, -10.0, 'o'),
        (T_BLIND[1], -6.0), (T_SHAKE[1], 0.0), (5.08, 14.0, 'o'), (5.30, -12.0), (5.52, 0.0), (LENGTH, 0.0)])
    fwd = track(t, [
        (0.0, 0.0), (T_WIND, 0.0), (T_WIND + 0.20, -0.06, 'o'), (T_HIT, 0.20, 'i'), (T_HIT + 0.14, 0.18),
        (T_PROUD[1], 0.12), (T_WHACK, 0.12), (T_WHACK + 0.08, 0.19, 'o'), (3.74, 0.15), (T_BLIND[1], 0.08),
        (T_SHAKE[1], 0.04), (LENGTH, 0.0)])
    x = 0.0
    up = rc.hop(t, 0.23, 0.42, 0.05)
    up += rc.hop(t, T_MOUNT[0] + 0.02, T_MOUNT[1], 0.16)
    up += rc.hop(t, T_CLANK + 0.03, T_CLANK + 0.13, 0.015)

    # gallop: body bobs on the clip's arm cycle, rocks fore and aft, lands squashed; leans in as it speeds up
    f = cspan(t, T_G0, T_G1, *TM_F)
    up += ge * 0.055 * gu
    squash += ge * 0.07 * (0.35 - gu)
    tilt_fwd += ge * (6.0 * (gu - 0.5) + 0.4 * (TM.lean(f)[0] - TM.lean(TM_F[0])[0]))
    tilt_side += ge * 1.2 * TM.lean(f)[1]

    # the hit: the hard stop runs over and settles back
    fwd += 0.035 * rc.settle(t, T_HIT, 4.5, 9.0)
    tilt_fwd += 5.0 * rc.settle(t, T_HIT, 5.0, 9.0)
    squash += 0.04 * rc.settle(t, T_HIT + 0.06, 5.0, 8.0)

    # whack: the clip's jolt forward
    if T_WHACK <= t <= T_WHACK + 1.0:
        hf = cspan(t, T_WHACK, T_WHACK + 0.75, 1, 30)
        tilt_fwd += 1.1 * (HB.lean(hf)[0] - HB_LEAN0) * (1.0 - rc.ramp(t, T_WHACK + 0.6, T_WHACK + 1.0))
    squash += 0.035 * rc.settle(t, T_WHACK + 0.05, 5.0, 8.0)

    # blind: Dizzy rocking + LookAround turns + two stumbles
    be = win(t, T_BLIND[0] + 0.06, T_BLIND[1] - 0.04, 0.10)
    if be > 0:
        df = cspan(t, T_BLIND[0], T_BLIND[1], 1, 129)
        tilt_side += be * 2.5 * (DZ.lean(df)[1] - 2.0)
        tilt_fwd += be * 0.6 * (DZ.lean(df)[0] + 5.0)
        lf = cspan(t, T_BLIND[0], T_BLIND[1], 1, 120)
        yaw += be * -4.5 * (LA.lean(lf)[1] - 3.0)
        x += be * 0.04 * math.sin((t - T_BLIND[0]) * 2 * math.pi * 1.3)
    up += rc.hop(t, 3.92, 4.04, 0.025) + rc.hop(t, 4.26, 4.38, 0.03)

    # shake it off: the clip's side lean, its dip as squash, a fast shiver on top
    se = win(t, T_SHAKE[0] + 0.04, T_SHAKE[1] - 0.04, 0.05)
    if se > 0:
        sf = cspan(t, T_SHAKE[0] + 0.05, T_SHAKE[1] - 0.04, 8, 64)
        tilt_side += se * 0.7 * SK.lean(sf)[1]
        squash += se * -1.2 * SK.bounce(sf)
        yaw += se * 6.0 * math.sin((t - T_SHAKE[0]) * 2 * math.pi * 7.0)
    up += rc.hop(t, T_SHAKE[0] + 0.14, T_SHAKE[0] + 0.28, 0.04)
    tilt_side += 4.0 * rc.settle(t, T_SHAKE[1], 4.0, 10.0)

    # hands: keyed poses + clip layers
    lh = track(t, L_HAND)
    rh = track(t, R_HAND)
    if ge > 0:
        dr = TM.hands(f)["R"]
        dl = TM.hands(f)["L"]
        rh = add3(rh, (0.0, dr[1] - TM_R0[1], dr[2] - TM_R0[2]), 1.0 * ge)
        lh = add3(lh, (0.0, dl[1] - TM_L0[1], dl[2] - TM_L0[2]), 0.35 * ge)
    if T_WIND <= t <= T_HIT + 0.2:
        sf = (cspan(t, T_WIND, T_WIND + 0.20, 9, 21) if t < T_WIND + 0.20
              else cspan(t, T_WIND + 0.20, T_HIT, 25, 37))
        lh = add3(lh, (0.0, SS.hands(sf)["L"][1] - SS_L0[1], 0.0), 0.4 * (1 - rc.ramp(t, T_HIT, T_HIT + 0.2)))
    if se > 0:
        w = math.sin((t - T_SHAKE[0]) * 2 * math.pi * 8.0)
        lh = add3(lh, (0.03 * w, 0.0, 0.03 * w), se)
        rh = add3(rh, (-0.03 * w, 0.0, 0.03 * w), se)

    e = rc.env(t, LENGTH, 0.12, 0.22)
    return rc.Body(x=x * e, fwd=fwd * e, up=up, yaw=yaw * e, tilt_fwd=tilt_fwd * e, tilt_side=tilt_side * e,
                   squash=squash * e, hands={"L": lh, "R": rh})


# ---------------------------------------------------------------- scene
R = rc.setup(NAME)
R.bake(body, LENGTH)
R.frame_stage(look_z=0.66, zoom=1.28)
_c = R.target.location.copy()             # far stays at the game camera distance (zoom only widens the close views)
R.cam_views["far"] = _c + Vector((-rc.HEIGHT * 5.0, -rc.HEIGHT * 10.0, rc.HEIGHT * 4.5))
scene = R.scene
rnd = random.Random(41)
F = R.f
FRAMES = range(1, R.total + 1)

M_WOOD = rc.mat("Wood", rc.WOOD, 0.8)
M_WOOD_L = rc.mat("WoodLight", rc.WOOD_LIGHT, 0.75)
M_GOLD = rc.mat("Gold", rc.GOLD, 0.35, metallic=0.8)
M_STEEL = rc.mat("Steel", rc.STEEL, 0.3, metallic=0.9)
M_HELM = rc.mat("HelmSteel", (0.22, 0.26, 0.36), 0.3, metallic=0.85)   # darker than the ivory knight: reads from far
M_RED = rc.mat("Red", rc.WAR_RED, 0.6)
M_WHITE = rc.mat("White", (0.92, 0.90, 0.85), 0.6)
M_FLAG = rc.mat("Flag", rc.FLAG, 0.7, emission=0.12)
M_CHESTNUT = rc.mat("Chestnut", (0.42, 0.18, 0.06), 0.7)
M_DARK = rc.mat("Dark", (0.03, 0.03, 0.035), 0.6)
M_SACK = rc.mat("Sack", (0.55, 0.42, 0.24), 0.95)
M_ROPE = rc.mat("Rope", (0.70, 0.58, 0.38), 0.9)
M_STRAW = rc.mat("Straw", rc.STRAW, 0.9)
M_SPARK = rc.mat("Spark", rc.SPARK, 0.5, emission=9.0)
M_STAR = rc.mat("Star", (1.0, 0.85, 0.25), 0.5, emission=5.0)


def visible_from(obj, t0, t1=None):
    rc.key_show(obj, 1, False)
    rc.key_show(obj, F(t0), True)
    if t1 is not None:
        rc.key_show(obj, F(t1), False)


def empty(name, parent=None):
    e = bpy.data.objects.new(name, None)
    scene.collection.objects.link(e)
    e.parent = parent
    return e


def child(o, parent):
    o.parent = parent
    return o


def light(name, loc, color):
    d = bpy.data.lights.new(name, 'POINT')
    d.color = color
    d.energy = 0.0
    d.shadow_soft_size = 0.05
    o = bpy.data.objects.new(name, d)
    scene.collection.objects.link(o)
    o.location = loc
    return o


def key_energy(lamp, frame, value):
    lamp.data.energy = value
    lamp.data.keyframe_insert("energy", frame=frame)


def rot_only(b):
    """Rotation of a Body without its squash (props keep their shape, they only follow the turn and tilt)."""
    c = rc.Body(b.x, b.fwd, b.up, b.yaw, b.tilt_fwd, b.tilt_side, b.pivot, 0.0)
    return c.matrix().to_quaternion().to_matrix().to_4x4()


def on_body(b, p):
    """World position of a knight-local point (x left, y = -fwd, z up) on the keyed, squashed body."""
    return b.matrix() @ Vector(p)


def hand_drawn(b, side):
    """Knight-local centre of the ball hand as the rig draws it (reach clamped as in knight_common._apply)."""
    sx = 1.0 if side == "L" else -1.0
    h = b.hands.get(side, rc.HAND_REST)
    S = Vector((sx * rc.SHOULDER[0], -rc.SHOULDER[1], rc.SHOULDER[2]))
    rest = Vector((sx * rc.HAND_REST[0], -rc.HAND_REST[1], rc.HAND_REST[2]))
    tgt = Vector((sx * h[0], -h[1], h[2]))
    d = tgt - S
    k = min(max(d.length / (rest - S).length, 0.8), 1.35)
    return S + d.normalized() * (rest - S).length * k


def pop(t, t0, t1=None, d_in=0.16, d_out=0.12, s=2.2):
    """Scale 0 -> overshoot -> 1 from t0, back to 0 at t1."""
    v = back_out((t - t0) / d_in, s) if t >= t0 else 0.0
    if t1 is not None:
        v *= 1.0 - rc.ramp(t, t1, t1 + d_out)
    return max(v, 0.0)


def key_segment(obj, frame, a, b, r):
    """obj = cylinder of radius 1, depth 1 centred on its origin: stretched from a to b with radius r."""
    a, b = Vector(a), Vector(b)
    d = b - a
    q = Vector((0, 0, 1)).rotation_difference(d.normalized() if d.length > 1e-6 else Vector((0, 0, 1)))
    m = Matrix.Translation((a + b) / 2) @ q.to_matrix().to_4x4() @ Matrix.Diagonal((r, r, max(d.length, 1e-4), 1))
    rc.key_matrix(obj, frame, m)


def puffs(name, t0, points, dur=0.45, size=0.07, rise=0.09, spread=0.12, drift=(0, 0, 0), color=rc.DUST):
    m = rc.mat(name + "M", color, 1.0, emission=0.15, alpha=0.5)
    for i, p in enumerate(points):
        o = rc.ball("%s%d" % (name, i), 1.0, p, m)
        d = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), 0)) * spread + Vector(drift)
        s = size * rnd.uniform(0.75, 1.2)
        visible_from(o, t0, t0 + dur)
        for f in range(F(t0), F(t0 + dur) + 1):
            u = (f - F(t0)) / max(1, F(t0 + dur) - F(t0))
            g = 1 - (1 - u) ** 2
            r = s * (0.45 + 0.85 * g) * (1 - 0.6 * u * u)
            rc.key(o, f, loc=Vector(p) + d * g + Vector((0, 0, rise * g)), scale=r)
    for f in range(F(t0), F(t0 + dur) + 1):
        u = (f - F(t0)) / max(1, F(t0 + dur) - F(t0))
        rc.key_alpha(m, f, 0.75 * (1 - u))


def sparks(name, t0, origin, count, dirn=(0, 1, 0), speed=1.0):
    for i in range(count):
        p0 = Vector(origin)
        v = (Vector(dirn) * rnd.uniform(0.4, 1.0)
             + Vector((rnd.uniform(-1.1, 1.1), rnd.uniform(-0.5, 0.5), rnd.uniform(0.4, 1.6)))) * speed
        o = rc.box("%s%d" % (name, i), (0.013, 0.013, 0.07), p0, M_SPARK)
        dur = rnd.uniform(0.20, 0.34)
        visible_from(o, t0, t0 + dur)
        for f in range(F(t0), F(t0 + dur) + 1):
            dt = (f - F(t0)) / rc.FPS
            vel = v + Vector((0, 0, -9.8 * dt))
            p = p0 + v * dt + Vector((0, 0, -4.9 * dt * dt))
            p.z = max(p.z, 0.01)
            rot = Vector((0, 0, 1)).rotation_difference(vel.normalized()).to_euler()
            rc.key(o, f, loc=p, rot=tuple(rot), scale=max(0.05, 1 - (dt / dur) ** 2))


def star_mesh(name, r_out, r_in, n, material, depth=0.012):
    """Flat n-pointed star in the XZ plane (faces -Y), with a little thickness."""
    verts, faces = [], []
    for side, y in ((0, -depth / 2), (1, depth / 2)):
        verts.append((0, y, 0))
        for i in range(2 * n):
            a = math.pi / 2 + i * math.pi / n
            r = r_out if i % 2 == 0 else r_in
            verts.append((r * math.cos(a), y, r * math.sin(a)))
    k = 2 * n + 1
    for i in range(2 * n):
        j = (i + 1) % (2 * n)
        faces.append((0, 1 + i, 1 + j))
        faces.append((k, k + 1 + j, k + 1 + i))
        faces.append((1 + i, k + 1 + i, k + 1 + j, 1 + j))
    return rc.mesh_from(name, verts, faces, material)


# ---------------------------------------------------------------- 1: banner poles with trumpet bells
FLAG_X, FLAG_Y = 0.80, 0.08
NU, NV = 10, 3
PW, PH = 0.34, 0.17


def pennant(name, side, material, v0=0.0, v1=1.0, yoff=0.0):
    """Swallow-less triangle pennant hanging off the pole, pointing outward (side = +1 left / -1 right)."""
    verts, faces, waves = [], [], []
    for j in range(NV + 1):
        for i in range(NU + 1):
            u = i / NU
            v = rc.lerp(v0, v1, j / NV)
            verts.append((side * u * PW, yoff, (v - 0.5) * PH * (1 - 0.92 * u)))
            waves.append(u)
    for j in range(NV):
        for i in range(NU):
            a = j * (NU + 1) + i
            faces.append((a, a + 1, a + NU + 2, a + NU + 1))
    o = rc.mesh_from(name, verts, faces, material)
    o.shape_key_add(name="Basis")
    for kname, fn in (("S", math.sin), ("C", math.cos)):
        sk = o.shape_key_add(name=kname)
        sk.slider_min, sk.slider_max = -1.0, 1.0
        for i, u in enumerate(waves):
            co = Vector(verts[i])
            co.y += 0.055 * u * fn(u * 7.5)
            co.z += 0.014 * u * fn(u * 7.5 + 1.2)
            sk.data[i].co = co
    return o


flag_roots, bells, cloths = {}, {}, {}
for side in (1, -1):
    root = empty("PoleRoot%d" % side)
    child(rc.cyl("PoleBase%d" % side, 0.075, 0.05, (0, 0, 0.025), M_WOOD, verts=12, cone_top=0.055), root)
    child(rc.cyl("Pole%d" % side, 0.018, 0.48, (0, 0, 0.26), M_WOOD_L, verts=10), root)
    for k, z in enumerate((0.12, 0.24, 0.36)):
        child(rc.cyl("PoleBand%d_%d" % (side, k), 0.021, 0.025, (0, 0, z), M_RED, verts=10), root)
    bell = empty("Bell%d" % side, root)
    bell.location = (0, 0, 0.49)
    bell.rotation_euler = (0, math.radians(side * 22), 0)
    child(rc.cyl("BellTube%d" % side, 0.014, 0.07, (0, 0, 0.035), M_GOLD, verts=10), bell)
    child(rc.cyl("BellCone%d" % side, 0.014, 0.08, (0, 0, 0.11), M_GOLD, verts=16, cone_top=0.058), bell)
    bells[side] = bell
    cl = empty("Cloth%d" % side, root)
    cl.location = (side * 0.015, 0, 0.395)
    c1 = child(pennant("Pennant%d" % side, side, M_FLAG), cl)
    c2 = child(pennant("PennantStripe%d" % side, side, M_GOLD, 0.40, 0.60, -0.004), cl)
    c3 = child(pennant("PennantStripeB%d" % side, side, M_GOLD, 0.40, 0.60, 0.004), cl)
    cloths[side] = (cl, [c1, c2, c3])
    flag_roots[side] = root

for side, t0 in ((1, T_FLAG[0]), (-1, T_FLAG[1])):
    root = flag_roots[side]
    cl, parts = cloths[side]
    for f in FRAMES:
        t = R.t(f)
        if t < T_GONE[0]:
            z = -0.62 * (1.0 - back_out((t - t0) / 0.20, 1.6)) if t >= t0 else -0.62
            op = back_out((t - t0 - 0.12) / 0.20, 2.4) if t >= t0 + 0.12 else 0.0
        else:
            op = 1.0 - rc.ramp(t, T_GONE[0], T_GONE[0] + 0.16)
            z = -0.62 * rc.ramp(t, T_GONE[0] + 0.08, T_GONE[1] - 0.05) - 0.02 * rc.bump(t, T_GONE[0], T_GONE[0] + 0.1)
        shake = 0.012 * rc.settle(t, t0 + 0.20, 9.0, 9.0) + 0.006 * rc.settle(t, T_HIT, 10.0, 8.0)
        rc.key(root, f, loc=(side * FLAG_X + shake, FLAG_Y, z), rot=(0, side * 0.08 * rc.settle(t, t0 + 0.2, 6, 8), 0))
        rc.key(cl, f, scale=(max(op, 0.02), 1, 1))
        w = 2 * math.pi * 2.4 * t + side
        for o in parts:
            for kname, val in (("S", math.cos(w)), ("C", -math.sin(w))):
                kb = o.data.shape_keys.key_blocks[kname]
                kb.value = val
                kb.keyframe_insert("value", frame=f)
    puffs("PoleDust%d" % side, t0 + 0.02, [(side * FLAG_X + dx, FLAG_Y + dy, 0.03)
                                           for dx, dy in ((0.09, 0), (-0.09, 0), (0, -0.09), (0, 0.09))],
          dur=0.40, size=0.05, spread=0.08)
    puffs("PoleSink%d" % side, T_GONE[1] - 0.14, [(side * FLAG_X + dx, FLAG_Y, 0.02) for dx in (-0.07, 0.07)],
          dur=0.30, size=0.04, spread=0.05)


def sound_rings(name, t0, count, gap=0.09, dur=0.34, r1=0.24):
    """Rings blown out of both bells ("빠라밤" / "빰")."""
    for side in (1, -1):
        for k in range(count):
            m = rc.mat("%s%d_%dM" % (name, side, k), (1.0, 0.88, 0.45), 0.6, emission=2.5, alpha=0.7)
            o = rc.ring("%s%d_%d" % (name, side, k), 1.0, 0.07, (0, 0, 0), m)
            o.parent = bells[side]
            a = t0 + k * gap
            visible_from(o, a, a + dur)
            for f in range(F(a), F(a + dur) + 1):
                u = (f - F(a)) / max(1, F(a + dur) - F(a))
                r = rc.lerp(0.05, r1, 1 - (1 - u) ** 2)
                rc.key(o, f, loc=(0, 0, 0.16 + 0.30 * u), scale=(r, r, r))
                rc.key_alpha(m, f, 0.8 * (1 - u))


sound_rings("Trump", T_TRUMP + 0.16, 3)
sound_rings("Bam", T_HIT + 0.04, 1, dur=0.30, r1=0.30)

# ---------------------------------------------------------------- 1: plumed helmet (rides on the head)
HELM_REST = Vector((0.0, 0.01, 1.08))          # knight-local centre of the dome, on the head
HELM_DOWN = Vector((0.0, -0.05, 0.955))        # slid over the eyes (eyes at about z 0.90)
helm = empty("Helm")
child(rc.ball("HelmDome", 1.0, (0, 0, 0), M_HELM), helm).scale = (0.188, 0.172, 0.142)
band = child(rc.ring("HelmBand", 0.180, 0.020, (0, 0, -0.065), M_GOLD), helm)
band.scale = (1.04, 0.96, 1.0)
child(rc.box("HelmNose", (0.03, 0.03, 0.15), (0, -0.168, -0.02), M_GOLD), helm).rotation_euler = (
    math.radians(-14), 0, 0)
child(rc.ball("HelmKnob", 0.028, (0, 0.01, 0.142), M_GOLD), helm)
plume = empty("Plume", helm)
plume.location = (0, 0.02, 0.145)
plume.scale = (1.3, 1.3, 1.3)
for i, (ang, spread, m, ln) in enumerate(((-28, 0, M_RED, 0.17), (-12, 22, M_WHITE, 0.14),
                                          (-12, -22, M_WHITE, 0.14), (-50, 0, M_RED, 0.15),
                                          (-5, 0, M_RED, 0.13))):
    piv = empty("FeatherPivot%d" % i, plume)
    piv.rotation_euler = (math.radians(ang), math.radians(spread), 0)
    fth = child(rc.ball("Feather%d" % i, 1.0, (0, 0, ln * 0.9), m), piv)
    fth.scale = (0.032, 0.05, ln)
visible_from(helm, T_HELM0)
for o in helm.children_recursive:
    visible_from(o, T_HELM0, T_OFF + 0.34)

# helmet flight after the shake: starts from where it is at T_OFF, flies to the knight's left and up, spinning
_off_m = None
for f in FRAMES:
    t = R.t(f)
    b = R.body_at(f)
    if t < T_OFF:
        if t < T_CLANK:                                       # drops from above, lands with a clank
            u = min(max((t - T_HELM0) / (T_CLANK - T_HELM0), 0.0), 1.0)
            loc = HELM_REST + Vector((0, 0, 0.75 * (1 - u * u)))
            tilt = math.radians(-20 * (1 - u))
        else:
            d = back_out((t - T_WHACK) / 0.10, 2.0) if t >= T_WHACK else 0.0
            loc = HELM_REST.lerp(HELM_DOWN, d) + Vector((0, 0, 0.012 * rc.bump(t, T_CLANK, T_CLANK + 0.1)))
            tilt = math.radians(18 * d + 4 * rc.settle(t, T_CLANK, 8, 10) + 6 * rc.settle(t, T_WHACK + 0.08, 7, 8))
            if T_BLIND[0] < t:                                # rattles while blind and when shaken
                tilt += math.radians(3 * math.sin(t * 31)) * win(t, T_BLIND[0], T_SHAKE[1], 0.05)
        sq = 1.0 + 0.10 * rc.settle(t, T_CLANK, 6.0, 9.0)
        m = (Matrix.Translation(on_body(b, loc)) @ rot_only(b) @ Matrix.Rotation(tilt, 4, 'X')
             @ Matrix.Diagonal((1 / sq ** 0.5, 1 / sq ** 0.5, sq, 1)))
        _off_m = m
    else:
        dt = t - T_OFF
        p0 = _off_m.to_translation()
        v = Vector((1.3, 0.5, 2.4))
        p = p0 + v * dt + Vector((0, 0, -4.9 * dt * dt))
        m = (Matrix.Translation(p) @ _off_m.to_quaternion().to_matrix().to_4x4()
             @ Matrix.Rotation(dt * 14, 4, 'Y') @ Matrix.Rotation(dt * 6, 4, 'X')
             @ Matrix.Scale(max(0.02, 1 - rc.ramp(t, T_OFF + 0.24, T_OFF + 0.34)), 4))
    rc.key_matrix(helm, f, m)
    # plume: flops behind on every jolt
    wob = (0.35 * rc.settle(t, T_CLANK, 3.5, 6.0) + 0.30 * rc.settle(t, T_HIT, 4.0, 6.0)
           - 0.40 * rc.settle(t, T_WHACK, 3.5, 5.0) + 0.25 * rc.settle(t, T_OFF, 4.0, 5.0))
    if T_G0 < t < T_G1:
        wob += 0.10 * g_env(t) * (gallop_u(t) - 0.5)
    rc.key(plume, f, rot=(wob, 0.15 * math.sin(t * 9) * win(t, T_BLIND[0], T_SHAKE[1]), 0))

# little "clank" sparks where the helmet lands, a puff where it vanishes
helm_land = on_body(R.body_at(F(T_CLANK)), HELM_REST + Vector((0, 0, -0.06)))
sparks("ClankSpark", T_CLANK, helm_land, 8, (0, 0, 0.5), 0.6)
_vanish = None
for f in FRAMES:
    if abs(R.t(f) - (T_OFF + 0.30)) < 0.5 / rc.FPS:
        _vanish = f
scene.frame_set(_vanish or F(T_OFF + 0.30))
puffs("HelmPoof", T_OFF + 0.30, [helm.matrix_world.to_translation() + Vector(d) for d in
                                 ((0.06, 0, 0), (-0.06, 0, 0), (0, 0, 0.06), (0, 0, -0.05))],
      dur=0.32, size=0.06, spread=0.06, color=rc.SMOKE)

# ---------------------------------------------------------------- 1: striped lance (left hand)
lance = empty("Lance")
LANCE_LEN = 0.74
segs = 6
for i in range(segs):
    y0 = -0.06 - (LANCE_LEN - 0.06) * i / segs
    y1 = -0.06 - (LANCE_LEN - 0.06) * (i + 1) / segs
    r0 = rc.lerp(0.032, 0.006, i / segs)
    r1 = rc.lerp(0.032, 0.006, (i + 1) / segs)
    s = rc.cyl("LanceSeg%d" % i, r0, y0 - y1, (0, 0, 0), M_RED if i % 2 == 0 else M_WHITE, verts=12, cone_top=r1)
    s.rotation_euler = (math.radians(90), 0, 0)            # cone axis +Z -> -Y (tip forward)
    s.location = (0, (y0 + y1) / 2, 0)
    child(s, lance)
guard = rc.cyl("LanceGuard", 0.016, 0.07, (0, 0, 0), M_STEEL, verts=16, cone_top=0.068)
guard.rotation_euler = (math.radians(-90), 0, 0)           # wide end toward the tip
guard.location = (0, -0.07, 0)
child(guard, lance)
grip = rc.cyl("LanceGrip", 0.022, 0.20, (0, 0, 0), M_WOOD, verts=10)
grip.rotation_euler = (math.radians(90), 0, 0)
grip.location = (0, 0.06, 0)
child(grip, lance)
child(rc.ball("LanceTip", 0.011, (0, -LANCE_LEN, 0), M_STEEL), lance)
for o in lance.children_recursive:
    visible_from(o, T_LANCE, T_GONE[0] + 0.14)

LANCE_PITCH = [                    # degrees: -90 = straight up, 0 = level forward, + = tip down
    (T_LANCE, -60.0), (T_LANCE + 0.14, -84.0, 'b'), (T_AIM[0], -84.0), (T_AIM[1], 2.0, 'b'), (T_WIND, 0.0),
    (T_WIND + 0.20, -5.0, 'o'), (T_HIT, -6.0, 'i'), (T_HIT + 0.12, -4.0), (T_PROUD[1], -62.0, 'b'),
    (T_WHACK, -62.0), (T_WHACK + 0.16, 8.0, 'i'), (3.80, 34.0, 'o'), (T_BLIND[1], 34.0), (T_SHAKE[1], 28.0)]
LANCE_YAW = [(T_LANCE, 0.0), (T_AIM[0], 0.0), (T_AIM[1], -4.0), (T_HIT + 0.12, -4.0), (T_PROUD[1], 6.0),
             (T_SHAKE[1], 0.0)]


def lance_matrix(f):
    t = R.t(f)
    b = R.body_at(f)
    pitch = track(t, LANCE_PITCH)
    if T_G0 < t < T_G1:
        pitch += 3.0 * g_env(t) * (0.5 - gallop_u(t))
    if T_SHAKE[0] < t:
        pitch += 10.0 * math.sin((t - T_SHAKE[0]) * 2 * math.pi * 8.0) * win(t, T_SHAKE[0], T_SHAKE[1], 0.05)
    pitch -= b.tilt_fwd * win(t, T_AIM[0], T_HIT + 0.2, 0.15)     # aimed level in the world, whatever the body does
    s = pop(t, T_LANCE, T_GONE[0])
    return (Matrix.Translation(on_body(b, hand_drawn(b, "L"))) @ rot_only(b)
            @ Matrix.Rotation(math.radians(track(t, LANCE_YAW)), 4, 'Z')
            @ Matrix.Rotation(math.radians(pitch), 4, 'X') @ Matrix.Scale(max(s, 0.01), 4))


for f in FRAMES:
    rc.key_matrix(lance, f, lance_matrix(f))
TIP = (lance_matrix(F(T_HIT)) @ Vector((0, -LANCE_LEN, 0)))
print("LANCE TIP AT HIT", tuple(round(c, 3) for c in TIP))
sparks("LanceSpark", T_LANCE, on_body(R.body_at(F(T_LANCE)), hand_drawn(R.body_at(F(T_LANCE)), "L")), 6,
       (0, 0, 0.6), 0.5)

# ---------------------------------------------------------------- 2: hobby horse (rides on the body)
hob = empty("Hobby")
STICK_B = Vector((0.06, 0.46, 0.07))
STICK_F = Vector((0.06, -0.50, 0.44))
stick = child(rc.cyl("HobStick", 1.0, 1.0, (0, 0, 0), M_WOOD_L, verts=10), hob)
d = STICK_F - STICK_B
q = Vector((0, 0, 1)).rotation_difference(d.normalized())
stick.matrix_basis = (Matrix.Translation((STICK_B + STICK_F) / 2) @ q.to_matrix().to_4x4()
                      @ Matrix.Diagonal((0.018, 0.018, d.length, 1)))
wheel = child(rc.cyl("HobWheel", 0.055, 0.03, (0, 0, 0), M_RED, verts=16), hob)
wheel.rotation_euler = (0, math.radians(90), 0)
wheel.location = STICK_B + Vector((0, 0, -0.01))
head = empty("HobHead", hob)
head.location = STICK_F
head.rotation_euler = (math.radians(-35), 0, 0)
child(rc.ball("HobSkull", 1.0, (0, -0.09, 0.04), M_CHESTNUT), head).scale = (0.07, 0.14, 0.078)
child(rc.ball("HobNose", 1.0, (0, -0.20, 0.025), M_WHITE), head).scale = (0.056, 0.06, 0.06)
for sx in (1, -1):
    child(rc.cyl("HobEar%d" % sx, 0.022, 0.07, (sx * 0.034, -0.03, 0.125), M_CHESTNUT, verts=8, cone_top=0.002), head)
    child(rc.ball("HobEye%d" % sx, 0.014, (sx * 0.062, -0.10, 0.065), M_DARK), head)
for k in range(4):
    child(rc.box("HobMane%d" % k, (0.026, 0.045, 0.07), (0, 0.045 * k - 0.03, 0.10 - 0.016 * k), M_RED), head)
child(rc.ring("HobBridle", 0.062, 0.010, (0, -0.17, 0.03), M_GOLD), head).rotation_euler = (math.radians(90), 0,
                                                                                         math.radians(90))
hob_mouth_local = None
for o in hob.children_recursive:
    visible_from(o, T_HOB, T_GONE[0] + 0.14)
rein = rc.cyl("Rein", 1.0, 1.0, (0, 0, 0), M_GOLD, verts=6)
visible_from(rein, T_MOUNT[1] - 0.02, T_WHACK + 0.06)


def hob_local(t):
    s = pop(t, T_HOB, T_GONE[0], 0.18, 0.12)
    return Matrix.Translation(HOB_C) @ Matrix.Scale(max(s, 0.01), 4) @ Matrix.Translation(-HOB_C)


MOUTH = STICK_F + Matrix.Rotation(math.radians(-35), 3, 'X') @ Vector((0.0, -0.17, 0.0))
for f in FRAMES:
    t = R.t(f)
    b = R.body_at(f)
    # the stick rides on the body; the squash scale is left out so the horse keeps its shape
    base = Matrix.Translation(on_body(b, Vector((0, 0, 0)))) @ rot_only(b)
    rc.key_matrix(hob, f, base @ hob_local(t))
    rc.key(head, f, rot=(math.radians(-35 + 8 * g_env(t) * (gallop_u(t) - 0.5)), 0, 0))
    a = base @ MOUTH
    hnd = on_body(b, hand_drawn(b, "R"))
    key_segment(rein, f, a, hnd, 0.007)

# dust kicked back at every gallop landing (local minima of the clip-driven bob)
lands = []
for f in range(F(T_G0) + 1, F(T_G1)):
    t0, t1, t2 = R.t(f - 1), R.t(f), R.t(f + 1)
    if gallop_u(t1) <= gallop_u(t0) and gallop_u(t1) < gallop_u(t2) and g_env(t1) > 0.5:
        lands.append(t1)
print("GALLOP LANDINGS", [round(x, 2) for x in lands])
for i, tl in enumerate(lands):
    b = R.body_at(F(tl))
    pts = [on_body(b, Vector((sx * 0.13, 0.30, 0.0))) for sx in (1, -1)]
    for p in pts:
        p.z = 0.03
    puffs("Gallop%d" % i, tl, pts, dur=0.36, size=0.045, rise=0.05, spread=0.04, drift=(0, 0.22, 0))
puffs("MountPuff", T_MOUNT[1], [(dx, dy, 0.03) for dx, dy in ((0.30, 0.1), (-0.30, 0.1), (0.15, 0.32),
                                                               (-0.15, 0.32))], dur=0.40, size=0.05, spread=0.10)
puffs("HobPoof", T_HOB, [HOB_C + Vector((0, y, 0)) for y in (-0.42, 0.42)], dur=0.30, size=0.05, spread=0.05,
      color=rc.SMOKE)

# ---------------------------------------------------------------- 2: the quintain (target dummy)
SHIELD_R = 0.135
SH_C = Vector((TIP.x, TIP.y - 0.022, TIP.z))           # shield centre: its face meets the lance tip at the hit
ARM = 0.30
POST = Vector((SH_C.x + ARM, SH_C.y, 0.0))
BAR_Z = SH_C.z + SHIELD_R + 0.045
print("QUINTAIN POST", tuple(round(c, 3) for c in POST), "BAR_Z", round(BAR_Z, 3))
qroot = empty("QuinRoot")
child(rc.cyl("QuinBase", 0.10, 0.05, (0, 0, 0.025), M_WOOD, verts=14, cone_top=0.07), qroot)
child(rc.cyl("QuinPost", 0.026, BAR_Z, (0, 0, BAR_Z / 2), M_WOOD_L, verts=10), qroot)
child(rc.ball("QuinHead", 0.065, (0, 0, BAR_Z + 0.075), M_STRAW), qroot)
for sx in (1, -1):
    child(rc.ball("QuinEye%d" % sx, 0.011, (sx * 0.025, -0.058, BAR_Z + 0.09), M_DARK), qroot)
    child(rc.ball("QuinEyeB%d" % sx, 0.011, (sx * 0.025, 0.058, BAR_Z + 0.09), M_DARK), qroot)
bar = empty("QuinBar", qroot)
bar.location = (0, 0, BAR_Z)
child(rc.box("QuinBeam", (2 * ARM + 0.06, 0.035, 0.035), (0, 0, 0), M_WOOD), bar)
child(rc.cyl("QuinHub", 0.04, 0.06, (0, 0, 0), M_GOLD, verts=12), bar)
child(rc.box("QuinStrap", (0.02, 0.012, 0.05), (-ARM, 0, -0.04), M_DARK), bar)
shield = empty("Shield", bar)
shield.location = (-ARM, 0, -(SHIELD_R + 0.045))
sd = child(rc.cyl("ShieldDisc", SHIELD_R, 0.03, (0, 0, 0), M_WHITE, verts=24), shield)
sd.rotation_euler = (math.radians(90), 0, 0)
child(rc.box("ShieldBandV", (0.06, 0.034, 2 * SHIELD_R - 0.01), (0, 0, 0), M_RED), shield)
child(rc.box("ShieldBandH", (2 * SHIELD_R - 0.01, 0.034, 0.06), (0, 0, 0), M_RED), shield)
rim = child(rc.ring("ShieldRim", SHIELD_R, 0.012, (0, 0, 0), M_GOLD), shield)
rim.rotation_euler = (math.radians(90), 0, 0)
child(rc.ball("ShieldBoss", 0.03, (0, 0.02, 0), M_GOLD), shield)
bag = rc.ball("Sandbag", 1.0, (0, 0, 0), M_SACK)
bag_tie = rc.ball("SandbagTie", 1.0, (0, 0, 0), M_ROPE)
rope = rc.cyl("BagRope", 1.0, 1.0, (0, 0, 0), M_ROPE, verts=6)
q_parts = list(qroot.children_recursive) + [bag, bag_tie, rope]
for o in q_parts:
    visible_from(o, T_QUIN[0], T_GONE[1] + 0.02)

# the sandbag's swing, in polar coordinates round the post (angle from +X, counter-clockwise)
HEADPT = on_body(R.body_at(F(T_WHACK)), Vector((0.02, 0.17, 1.03)))
rel = HEADPT - POST
PSI_HIT = math.atan2(rel.y, rel.x)
R_HIT = rel.xy.length - 0.035
H_HIT = HEADPT.z
HANG = 0.30                              # rope length at rest
print("SANDBAG HITS", tuple(round(c, 3) for c in HEADPT), "angle", round(math.degrees(PSI_HIT), 1),
      "radius", round(R_HIT, 3))


def quin_state(t):
    """-> (rise z, bar angle, bag position)."""
    if t < T_GONE[0]:
        z = -0.95 * (1.0 - back_out((t - T_QUIN[0]) / (T_QUIN[1] - T_QUIN[0]), 1.4)) if t >= T_QUIN[0] else -0.95
    else:
        z = -0.95 * rc.ramp(t, T_GONE[0] + 0.05, T_GONE[1])
    sway = 0.0
    if t < T_HIT:
        psi, r, h = 0.0, ARM, BAR_Z - HANG
        sway = 0.10 * rc.settle(t, T_QUIN[1] - 0.12, 2.5, 4.0)
    elif t < T_WHACK:                     # spins up, the rope flies out and up, round behind the knight
        u = (t - T_HIT) / (T_WHACK - T_HIT)
        psi = PSI_HIT * (u ** 1.6)
        r = rc.lerp(ARM, R_HIT, rc.smooth(u) ** 0.8)
        h = rc.lerp(BAR_Z - HANG, H_HIT, rc.smooth(min(u * 1.2, 1.0)))
    else:                                 # bounces off, falls back to hanging, the arm swings back and settles
        dt = t - T_WHACK
        back = 1.0 - math.exp(-dt * 5.0)
        psi = PSI_HIT - math.radians(70) * back + math.radians(25) * rc.settle(t, T_WHACK + 0.25, 1.4, 3.0)
        r = rc.lerp(R_HIT, ARM, rc.ramp(t, T_WHACK, T_WHACK + 0.35))
        h = rc.lerp(H_HIT, BAR_Z - HANG, rc.ramp(t, T_WHACK, T_WHACK + 0.30) ** 1.5)
        h += 0.04 * rc.settle(t, T_WHACK + 0.30, 2.0, 3.0)
    bar_ang = psi + sway
    p = POST + Vector((r * math.cos(psi), r * math.sin(psi), h + z))
    return z, bar_ang, p


for f in FRAMES:
    t = R.t(f)
    z, ang, p = quin_state(t)
    rc.key(qroot, f, loc=(POST.x, POST.y, z), rot=(0, 0, 0.04 * rc.settle(t, T_HIT, 6.0, 7.0)))
    rc.key(bar, f, rot=(0, 0, ang))
    rc.key(shield, f, rot=(-0.35 * rc.settle(t, T_HIT, 3.0, 5.0), 0, 0))
    end = POST + Vector((ARM * math.cos(ang), ARM * math.sin(ang), BAR_Z + z))
    hit_sq = 1.0 + 0.35 * rc.pulse(t, T_WHACK - 0.01, 0.03, 0.12)
    rc.key(bag, f, loc=p, scale=(0.072 * hit_sq ** 0.5, 0.072 * hit_sq ** 0.5, 0.092 / hit_sq))
    rc.key(bag_tie, f, loc=p + Vector((0, 0, 0.085)), scale=(0.03, 0.03, 0.025))
    key_segment(rope, f, end, p + Vector((0, 0, 0.09)), 0.008)
puffs("QuinRise", T_QUIN[0] + 0.04, [POST + Vector((dx, dy, 0.03)) for dx, dy in ((0.12, 0), (-0.12, 0), (0, 0.12),
                                                                              (0, -0.12))], dur=0.42, size=0.05)
puffs("QuinSink", T_GONE[1] - 0.15, [POST + Vector((dx, 0, 0.02)) for dx in (-0.09, 0.09)], dur=0.30, size=0.04)

# ---------------------------------------------------------------- 3: the hit - star on the shield, sparks, flash
face = SH_C + Vector((0, 0.03, 0))
hit_star = star_mesh("HitStar", 0.20, 0.08, 8, M_STAR)
hit_star.location = face
visible_from(hit_star, T_HIT, T_HIT + 0.26)
for f in range(F(T_HIT), F(T_HIT + 0.26) + 1):
    u = (f - F(T_HIT)) / max(1, F(T_HIT + 0.26) - F(T_HIT))
    s = back_out(u / 0.35, 2.5) * (1 - rc.ramp(u, 0.6, 1.0))
    rc.key(hit_star, f, rot=(0, u * 0.8, 0), scale=max(s, 0.01))
sparks("HitSpark", T_HIT, face, 22, (0, 1.2, 0.2), 1.0)
flash = light("HitFlash", face + Vector((0, 0.12, 0.05)), (1.0, 0.85, 0.5))
key_energy(flash, 1, 0.0)
key_energy(flash, F(T_HIT) - 1, 0.0)
key_energy(flash, F(T_HIT), 25.0)
key_energy(flash, F(T_HIT) + 6, 0.0)

# ---------------------------------------------------------------- 4: the whack - burst at the back of the head, stars
whack_m = rc.mat("WhackM", (1.0, 0.95, 0.7), 0.5, emission=4.0)
for i in range(6):
    a = math.radians(60 * i + 15)
    o = rc.box("Whack%d" % i, (0.014, 0.014, 0.08), HEADPT, whack_m)
    visible_from(o, T_WHACK, T_WHACK + 0.18)
    dvec = Vector((math.cos(a) * 0.7, 0.5, math.sin(a)))
    dvec.normalize()
    for f in range(F(T_WHACK), F(T_WHACK + 0.18) + 1):
        u = (f - F(T_WHACK)) / max(1, F(T_WHACK + 0.18) - F(T_WHACK))
        rc.key(o, f, loc=HEADPT + dvec * (0.10 + 0.10 * u),
               rot=tuple(Vector((0, 0, 1)).rotation_difference(dvec).to_euler()), scale=1 - 0.6 * u)
puffs("WhackDust", T_WHACK, [HEADPT + Vector((dx, 0.04, dz)) for dx, dz in ((0.05, 0.02), (-0.05, -0.02))],
      dur=0.30, size=0.04, spread=0.05, color=rc.DUST)

STAR_T = (T_WHACK + 0.06, T_SHAKE[1] - 0.06)
stars = [star_mesh("DizzyStar%d" % i, 0.075, 0.032, 5, M_STAR) for i in range(3)]
for i, s in enumerate(stars):
    visible_from(s, STAR_T[0], STAR_T[1] + 0.12)
for f in FRAMES:
    t = R.t(f)
    if not (STAR_T[0] - 0.05 <= t <= STAR_T[1] + 0.15):
        continue
    b = R.body_at(f)
    c = on_body(b, Vector((0.0, 0.02, 1.36)))
    sc = pop(t, STAR_T[0], STAR_T[1], 0.14, 0.12)
    for i, s in enumerate(stars):
        a = (t - STAR_T[0]) * 2 * math.pi * 1.6 + i * 2 * math.pi / 3
        p = c + Vector((0.20 * math.cos(a), 0.20 * math.sin(a), 0.03 * math.sin(a * 2)))
        rc.key(s, f, loc=p, rot=(0, (t * 8 + i) % (2 * math.pi), 0), scale=max(sc, 0.01))

# ---------------------------------------------------------------- 5: everything goes; a small snort
gone_b = R.body_at(F(T_GONE[0]))
puffs("LancePoof", T_GONE[0] + 0.06, [lance_matrix(F(T_GONE[0])) @ Vector((0, -y, 0)) for y in (0.1, 0.4, 0.7)],
      dur=0.30, size=0.05, spread=0.05, color=rc.SMOKE)
puffs("HobGone", T_GONE[0] + 0.06, [on_body(gone_b, HOB_C + Vector((0, y, 0))) for y in (-0.45, 0.45)],
      dur=0.30, size=0.05, spread=0.05, color=rc.SMOKE)
sb = R.body_at(F(T_SNORT))
puffs("Snort", T_SNORT, [on_body(sb, Vector((sx * 0.035, -0.40, 0.80))) for sx in (1, -1)], dur=0.40,
      size=0.035, rise=-0.04, spread=0.02, drift=(0, -0.16, 0), color=rc.STEAM)

try:                                   # preview quality: fewer samples (several Blenders share this machine)
    scene.eevee.taa_render_samples = 24
except AttributeError:
    pass
R.finish(stills=[-0.2, 0.18, 0.32, 0.50, 0.66, 0.80, 1.02, 1.24, 1.40, 1.56, 1.80, 2.10,
                 2.40, 2.70, 2.90, 2.97, 3.10, 3.30, 3.40, 3.46, 3.56, 3.80, 4.10, 4.40,
                 4.62, 4.80, 4.92, 5.10, 5.30, 5.80])
