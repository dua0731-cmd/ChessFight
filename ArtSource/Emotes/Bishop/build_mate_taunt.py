# Bishop taunt (paid) "한 수 아래" - Blender preview of Docs/Project/EMOTE_SCRIPTS_BISHOP.md section 3.2.
#
# A gold halo lights and the shadow grows horns. A waist-high chessboard table rises with one little figure. He flicks it
# over, picks it up, blows on it, slips it into his sleeve and rubs his hands, laughing with his shoulders while the
# shadow grows, spreads its arms and the halo jitters red. He glances up, is caught, snaps upright with fingertips
# together - and the figure drops out of the sleeve. He glides over it so the robe covers it; table and halo go, and one
# shadow horn goes in late.
#
# Run: blender -b --factory-startup --python build_mate_taunt.py -- <stills|video|blend> [out_dir] [views]
#
# Halo, shadow, table, figure and the little effect strokes are simple stand-ins; nothing goes into the game.
#
# Layout (metres, the bishop faces -Y = "fwd"; +X is HIS left, the screen's right). The bishop stands turned BASE_YAW
# the whole time it plays with the table; the table is fixed in that turned frame. Hand keys written W(x, fwd, up) are
# points of that frame (x = toward his left) and are converted through the body of that moment, so tilting or squashing
# does not drag a hand off the thing it touches. Plain tuples are bishop-local (out, fwd, up) as in bc.Body.
#   * the RIGHT hand (camera side) beckons and flicks, and its sleeve hides the figure
#   * the LEFT hand picks the figure up, blows on it and pushes it into the right sleeve

import math, os, sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bishop_common as bc
import bpy
from mathutils import Matrix, Vector

NAME = "bishop_mate_taunt"
LENGTH = 5.98
FPS = bc.FPS
BASE_YAW = 38.0

# ---------------------------------------------------------------- beat times (seconds of emote time)
T_HALO = 0.22                       # 1: halo lights ("ting")
T_HORN0, T_HORN1 = 0.40, 0.80       # horns slide out of the shadow
T_BECKON = 1.00                     # 2: hand out
T_TABLE0, T_TABLE1 = 1.14, 1.36     # table rises ("chak")
T_PIECE0, T_PIECE1 = 1.42, 1.56     # figure set down ("tak")
T_HIT = 2.12                        # 3: flick
T_FALLEN = 2.30
T_GRAB = 2.44
T_MOUTH = 2.68
T_PUFF = 2.82
T_IN0, T_IN1 = 3.00, 3.32           # into the sleeve
T_RUB0, T_RUB1 = 3.42, 4.20         # rubbing hands, shoulders shaking
T_LOOK = 4.24                       # 4: glances up
T_FLINCH = 4.50
T_PROPER = 4.66
T_DROP0, T_DROP1 = 4.70, 4.92       # the figure falls out of the sleeve
T_COVER0, T_COVER1 = 5.05, 5.27     # glides over it
T_BACK0, T_BACK1 = 5.40, 5.80       # 5: back to his spot
T_SINK0, T_SINK1 = 5.40, 5.62       # table goes
T_HALO_OFF = 5.62
T_HORN_EARLY = 5.38                 # one horn goes in on time ...
T_HORN_LATE = 5.80                  # ... the other one late

# ---------------------------------------------------------------- table and figure (turned frame: x, fwd, up)
TABLE_F = 0.33
TABLE_HALF = 0.125
TABLE_TOP = 0.47
PIECE_H = 0.17
PIECE_X, PIECE_F = -0.035, 0.305
PIECE_BASE_R = PIECE_H * 0.26


class W(tuple):
    """A hand point in the turned table frame: (x toward his left, fwd, up)."""
    def __new__(cls, x, fwd, up):
        return tuple.__new__(cls, (x, fwd, up))


def turned(x, fwd, up):
    """World position of a point of the turned frame."""
    return Matrix.Rotation(math.radians(BASE_YAW), 4, 'Z') @ Vector((x, -fwd, up))


def back_out(u, s=1.7):
    u = min(max(u, 0.0), 1.0) - 1.0
    return 1.0 + (s + 1) * u * u * u + s * u * u


def track(t, keys, conv=None):
    """Piecewise curve. keys = [(time, value, ease)], ease of the segment that ENDS at that key:
    's' smooth (default), 'b' overshoot and settle, 'i' speeding up, 'o' slowing down."""
    c = conv or (lambda v: v)
    if t <= keys[0][0]:
        return c(keys[0][1])
    for a, b in zip(keys, keys[1:]):
        if t <= b[0]:
            u = (t - a[0]) / (b[0] - a[0])
            e = b[2] if len(b) > 2 else 's'
            w = {'s': bc.smooth(u), 'b': back_out(u), 'i': u * u, 'o': 1 - (1 - u) ** 2}[e]
            va, vb = c(a[1]), c(b[1])
            if isinstance(va, tuple):
                return tuple(p + (q - p) * w for p, q in zip(va, vb))
            return va + (vb - va) * w
    return c(keys[-1][1])


# ---------------------------------------------------------------- the body
CLIPS = {}


def clip_lean(name, f0, f1, u):
    """0..1 timing curve taken from a clip's chest lean between two of its frames (0 at f0, 1 at the extreme f1)."""
    c = CLIPS[name]
    a, b = c.lean(f0)[0], c.lean(f1)[0]
    return min(max((c.lean(bc.span(f0, f1, u))[0] - a) / (b - a), 0.0), 1.0)


def laugh(t):
    """0..1 shoulder bounces: four of them while he rubs his hands."""
    if not T_RUB0 + 0.04 < t < T_RUB1:
        return 0.0
    u = (t - T_RUB0 - 0.04) / (T_RUB1 - T_RUB0 - 0.04)
    return abs(math.sin(u * 4 * math.pi)) ** 0.8


def body_core(t):
    """Everything but the hands."""
    yaw = track(t, [
        (0.0, 0.0), (0.12, -3.0), (0.42, 28.0, 'b'), (0.92, 28.0), (1.12, BASE_YAW), (1.76, BASE_YAW),
        (1.90, BASE_YAW + 6.0), (2.02, BASE_YAW + 6.0), (2.12, BASE_YAW - 2.0, 'i'), (2.32, BASE_YAW),
        (T_PROPER, BASE_YAW), (T_COVER1, BASE_YAW + 6.0), (T_BACK0, BASE_YAW + 6.0), (T_BACK1, 10.0), (5.97, 0.0)])
    tilt_fwd = track(t, [
        (0.0, 0.0), (0.42, 1.0), (T_BECKON - 0.08, 1.5), (T_BECKON + 0.10, -1.0)])
    # 2: leans back as he beckons - the timing of Mixamo "Being Cocky" frames 7 - 31
    if T_BECKON <= t < 1.72:
        k = clip_lean("Cocky_LeanBack", 7, 31, (t - T_BECKON) / 0.30) * (1.0 - bc.ramp(t, 1.44, 1.72))
        tilt_fwd = -1.0 - 4.5 * k
    if t >= 1.72:
        tilt_fwd = track(t, [
            (1.72, -1.0), (1.94, 3.0), (2.04, 1.5), (T_HIT, 5.0, 'i'), (2.24, 2.0), (2.36, 4.0), (T_GRAB, 5.5),
            (T_MOUTH, -3.0, 'b'), (T_PUFF - 0.06, -5.0), (T_PUFF + 0.04, 3.5, 'i'), (2.98, 0.0), (T_IN0 + 0.06, 1.0),
            (T_RUB0, 1.0)])
    if t >= T_RUB0:
        # 3: hunches over his scheme - the timing of Mixamo "Evil Plotting" frames 6 - 31
        hunch = clip_lean("Plotting_RubHands", 6, 31, (t - T_RUB0) / 0.30)
        tilt_fwd = 1.0 + 4.5 * hunch - 2.5 * laugh(t)
    if t >= T_LOOK:
        # 4: leans the whole body back to look up (deliberate, the one big tilt) - Cocky lean-back again
        k = clip_lean("Cocky_LeanBack", 7, 31, (t - T_LOOK) / 0.20)
        from_ = 1.0 + 4.5
        tilt_fwd = bc.lerp(from_, -10.0, k)
    if t >= T_FLINCH - 0.04:
        tilt_fwd = track(t, [
            (T_FLINCH - 0.04, -10.0), (T_FLINCH + 0.06, 2.0, 'o'), (T_PROPER, -1.0, 'b'), (T_DROP1, -1.0),
            (T_COVER0, 3.0), (T_COVER1, -1.0, 'b'), (T_BACK0, -1.0), (T_BACK1, 1.5), (5.94, 0.0)])
    tilt_side = track(t, [
        (0.0, 0.0), (0.12, -1.5), (0.46, 6.5, 'b'), (0.90, 6.0), (1.12, -2.0), (1.70, -2.0), (1.92, -4.5),
        (2.04, -3.0), (T_HIT, 3.0, 'i'), (2.30, 0.0), (T_MOUTH, 2.5), (T_IN0, 0.0), (T_IN1 + 0.04, -3.5, 'b'),
        (T_RUB0 + 0.06, 0.0), (T_LOOK, 0.0), (T_LOOK + 0.18, 3.5), (T_FLINCH, 2.0), (T_PROPER, 0.0, 'b'),
        (T_DROP1, 0.0), (T_COVER0, -4.0), (T_COVER1, 2.0, 'b'), (T_COVER1 + 0.12, 0.0), (T_BACK0, 0.0),
        (T_BACK0 + 0.2, 3.0), (5.92, 0.0)])
    tilt_side += 1.2 * math.sin(max(0.0, t - T_RUB0) * 2 * math.pi * 2.4) * (1.0 if T_RUB0 < t < T_RUB1 else 0.0)
    squash = track(t, [
        (0.0, 0.0), (0.12, 0.035), (0.40, -0.035, 'b'), (0.92, -0.025), (T_BECKON, 0.015), (T_BECKON + 0.2, -0.025, 'b'),
        (1.72, -0.01), (2.02, 0.03), (T_HIT + 0.04, -0.025, 'o'), (2.34, 0.01), (T_MOUTH, -0.02),
        (T_PUFF - 0.05, -0.055), (T_PUFF + 0.07, 0.045, 'o'), (3.00, 0.0), (T_IN1, 0.025), (T_RUB0, -0.01),
        (T_RUB1, 0.0), (T_LOOK + 0.16, -0.025), (T_FLINCH - 0.04, -0.02), (T_FLINCH + 0.05, -0.095, 'o'),
        (T_FLINCH + 0.13, 0.035), (T_PROPER, -0.045, 'b'), (T_DROP1 - 0.02, -0.045), (T_DROP1 + 0.08, -0.06, 'o'),
        (T_COVER1, 0.035), (T_COVER1 + 0.10, -0.02, 'b'), (T_BACK0, -0.02), (T_BACK1, 0.012), (5.94, 0.0)])
    squash += 0.070 * laugh(t)
    up = 0.022 * bc.bump(t, T_FLINCH, T_FLINCH + 0.14)
    # 4: glides diagonally over the fallen figure (his right-front), 5: and back
    gx = track(t, [(0.0, 0.0), (T_COVER0, 0.0), (T_COVER1, -0.275, 'b'), (T_BACK0, -0.275), (T_BACK1, 0.0)])
    gf = track(t, [(0.0, 0.0), (T_COVER0, 0.0), (T_COVER1, 0.105, 'b'), (T_BACK0, 0.105), (T_BACK1, 0.0)])
    off = turned(gx, gf, 0.0)
    pivot_of = lambda tf, ts: (lambda lean: (0.0, 0.0) if lean < 1e-6 else
                               (ts * bc.FOOT_R * min(lean / 2.0, 1.0) / lean,
                                tf * bc.FOOT_R * min(lean / 2.0, 1.0) / lean))(math.hypot(tf, ts))
    tilt_fwd += 0.7 * bc.settle(t, T_PROPER, 6.0, 11.0)
    tilt_side += 1.2 * bc.settle(t, T_BACK1, 4.0, 10.0)
    return bc.Body(x=off.x, fwd=-off.y, up=up, yaw=yaw, tilt_fwd=tilt_fwd, tilt_side=tilt_side,
                   pivot=pivot_of(tilt_fwd, tilt_side), squash=squash)


# resting hand and the poses used more than once (bishop-local: out, fwd, up)
REST = (0.332, -0.013, 0.635)
TIPS = (0.074, 0.235, 0.615)        # fingertips together, low in front (never up at the face)
IDLE_L = (0.150, 0.205, 0.660)      # the waiting hand, held in front of the chest

# right hand: tips, beckon, hover and flick (from behind the figure, so the hand never hides it), then the sleeve that swallows the figure
SLEEVE_R = (0.110, 0.300, 0.645)    # right forearm laid across the front, its mouth up
HOVER = W(PIECE_X - 0.045, PIECE_F - 0.138, 0.625)
FLICK_READY = W(PIECE_X - 0.020, PIECE_F - 0.155, 0.630)
CONTACT = W(PIECE_X, PIECE_F - 0.113, 0.598)
R_HAND = [
    (0.0, REST), (0.12, (0.300, 0.060, 0.600), 'o'), (0.34, TIPS, 'b'), (0.92, TIPS),
    (T_BECKON + 0.14, (0.255, 0.215, 0.690), 'b'), (T_BECKON + 0.22, (0.235, 0.225, 0.745), 'o'),
    (T_BECKON + 0.30, (0.258, 0.215, 0.675), 'i'), (1.56, (0.255, 0.215, 0.690)),
    # 3: reaches over, hesitates one beat, draws back, flicks
    (1.78, HOVER), (2.00, HOVER), (2.07, FLICK_READY, 'o'), (T_HIT, CONTACT, 'i'),
    (2.18, W(PIECE_X, PIECE_F - 0.085, 0.600), 'o'), (2.34, (0.235, 0.215, 0.640)), (2.86, (0.225, 0.205, 0.640)),
    (T_IN0, SLEEVE_R, 'b'), (T_IN1 + 0.04, SLEEVE_R), (T_RUB0 + 0.04, (0.066, 0.250, 0.655)),
    (T_RUB1, (0.066, 0.250, 0.655)), (T_FLINCH - 0.02, (0.075, 0.245, 0.640)),
    (T_FLINCH + 0.07, (0.235, 0.180, 0.730), 'o'), (T_PROPER, TIPS, 'b'), (T_BACK1 - 0.05, TIPS), (5.94, REST)]

# left hand: tips, waits, picks up, blows, pushes into the right sleeve
MOUTH_L = (0.070, 0.278, 0.705)
PUSH_L = (0.020, 0.235, 0.775)
# the figure topples forward off the flick, then rolls round ("ddo-reu-reu") until it lies pointing to his left
FALL_BASE = Vector((PIECE_X, -(PIECE_F + PIECE_BASE_R), TABLE_TOP + PIECE_BASE_R))    # turned-frame (x, -fwd, z)
ROLL_BASE = Vector((0.0, -0.300, TABLE_TOP + PIECE_BASE_R))
FALL_MID = ROLL_BASE + Vector((PIECE_H * 0.52, 0.0, 0.0))
GRAB = W(FALL_MID.x + 0.020, -FALL_MID.y, FALL_MID.z + 0.103)
L_HAND = [
    (0.0, REST), (0.12, (0.300, 0.060, 0.600), 'o'), (0.34, TIPS, 'b'), (0.92, TIPS), (1.14, IDLE_L),
    (2.04, IDLE_L), (T_HIT + 0.02, (0.225, 0.180, 0.690)), (2.30, (0.210, 0.215, 0.700)),
    (T_GRAB - 0.02, GRAB, 'o'), (T_GRAB + 0.06, GRAB), (T_MOUTH, MOUTH_L, 'b'), (2.94, MOUTH_L),
    (T_IN0 + 0.08, PUSH_L), (T_IN1 - 0.02, (-0.010, 0.235, 0.750), 'i'), (T_IN1 + 0.05, (0.030, 0.240, 0.775), 'o'),
    (T_RUB0 + 0.04, (0.066, 0.250, 0.655)), (T_RUB1, (0.066, 0.250, 0.655)), (T_FLINCH - 0.02, (0.075, 0.245, 0.640)),
    (T_FLINCH + 0.07, (0.235, 0.180, 0.730), 'o'), (T_PROPER, TIPS, 'b'), (T_BACK1 - 0.05, TIPS), (5.94, REST)]


def rub(t, side):
    """Offsets of the rubbing hands: they saw past each other."""
    w = bc.ramp(t, T_RUB0, T_RUB0 + 0.10) * (1.0 - bc.ramp(t, T_RUB1 - 0.06, T_RUB1 + 0.04))
    s = math.sin((t - T_RUB0) * 2 * math.pi * 3.8) * w * (1.0 if side == "L" else -1.0)
    return (0.0, 0.040 * s, 0.052 * s)


def body(t):
    b = body_core(t)
    inv = b.matrix().inverted()
    for side, sx, keys in (("L", 1.0, L_HAND), ("R", -1.0, R_HAND)):
        def conv(v, sx=sx):
            if isinstance(v, W):
                q = inv @ turned(*v)
                return (sx * q.x, -q.y, q.z)
            return tuple(v)
        h = track(t, keys, conv)
        r = rub(t, side)
        b.hands[side] = tuple(a + c for a, c in zip(h, r))
    return b


# ---------------------------------------------------------------- scene
R = bc.setup(NAME, floor_ring=False)
for clip_name in ("Cocky_LeanBack", "Plotting_RubHands"):
    CLIPS[clip_name] = bc.Clip(clip_name)
R.bake(body, LENGTH)
scene = R.scene
F = R.f
FRAMES = range(1, R.total + 1)

# close camera: holds the halo above, the table in front and the grown shadow reaching back to the screen's right
centre = Vector((0.34, -0.02, 0.80))
R.frame_stage(look_z=0.85)
H = bc.HEIGHT
R.target.location = centre
R.cam_views["front34"] = centre + Vector((-H * 1.4, -H * 2.6, H * 0.85)) * 0.81
R.cam.location = R.cam_views["front34"]
VIEW_DIR = (R.cam_views["front34"] - centre).normalized()
CAM_RIGHT = Vector((0, 0, 1)).cross(VIEW_DIR).normalized()
CAM_UP = VIEW_DIR.cross(CAM_RIGHT).normalized()


def hand_world(frame, side):
    b = R.body_at(frame)
    sx = 1.0 if side == "L" else -1.0
    o, f, u = b.hands.get(side, REST)
    return b.matrix() @ Vector((sx * o, -f, u))


def sleeve_mouth(frame, side="R"):
    """Where the arm stub leaves into the ball hand: the point the figure goes into and falls out of."""
    sx = 1.0 if side == "L" else -1.0
    S = R.body_at(frame).matrix() @ Vector((sx * bc.SHOULDER[0], -bc.SHOULDER[1], bc.SHOULDER[2]))
    return S.lerp(hand_world(frame, side), 0.62)


def show_between(objs, t0, t1):
    for o in objs:
        bc.key_show(o, 1, False)
        bc.key_show(o, F(t0), True)
        bc.key_show(o, F(t1), False)


# ---------------------------------------------------------------- little camera-facing strokes
def facing_camera(p, roll=0.0, scale=1.0):
    M = Matrix((CAM_RIGHT, -VIEW_DIR, CAM_UP)).transposed().to_4x4()
    M = M @ Matrix.Rotation(roll, 4, 'Y') @ Matrix.Diagonal((scale, scale, scale, 1.0))
    M.translation = p
    return M


def flat(name, pts, material):
    o = bc.mesh_from(name, [(x, 0, z) for x, z in pts], [tuple(range(len(pts)))], material)
    o.visible_shadow = False
    return o


def rays(name, t0, dur, place, angles, r0, r1, length, width, material):
    """Short lines bursting out from a point."""
    for i, deg in enumerate(angles):
        a = math.radians(deg)
        o = flat("%s%d" % (name, i), [(-width * 0.4, 0), (width * 0.4, 0), (width, length), (-width, length)], material)
        show_between([o], t0, t0 + dur)
        for f in range(F(t0), F(t0 + dur) + 1):
            u = (f - F(t0)) / max(1, F(t0 + dur) - F(t0))
            g = bc.lerp(r0, r1, 1 - (1 - u) ** 2)
            p = place(f) + (CAM_RIGHT * math.sin(a) + CAM_UP * math.cos(a)) * g + VIEW_DIR * 0.05
            bc.key_matrix(o, f, facing_camera(p, a, max(0.1, 1.0 - 0.75 * u * u)))


SPARK_M = bc.mat("SparkRay", (1.0, 0.50, 0.02), 0.6, emission=2.2)
DARK_M = bc.mat("DarkRay", (0.06, 0.015, 0.10), 0.9)
RED_M = bc.mat("ZapRed", (0.85, 0.005, 0.002), 0.6, emission=0.45)
PUFF_M = bc.mat("PuffM", (0.30, 0.62, 1.0), 0.6, emission=1.0)


# ---------------------------------------------------------------- 1 - 5: the halo
halo = bc.Halo(radius=0.18, thickness=0.030)


def halo_state(t, f):
    if t < T_HALO or t >= T_HALO_OFF:
        return None, 0.0, 1.0, 0.0
    scale = back_out((t - T_HALO) / 0.22, 3.0)
    scale *= 1.0 - bc.ramp(t, T_HALO_OFF - 0.10, T_HALO_OFF)
    glow = 1.0 + 1.6 * bc.pulse(t, T_HALO + 0.08, 0.08, 0.30)
    style, jitter = "gold", 0.0
    if T_RUB0 - 0.04 <= t < T_FLINCH:
        style, jitter = "red", 0.016
        if t < T_RUB0 + 0.14 and (f // 2) % 2:          # stutters as it turns
            style = "gold"
        glow = 0.22 + 0.25 * ((f // 2) % 2)
    elif T_FLINCH <= t < T_PROPER:                      # "chi-chik": flickers back
        style = "red" if (f // 2) % 2 == 0 else "gold"
        jitter = 0.010
        glow = 0.3 if style == "red" else 1.0
    elif T_PROPER <= t < T_PROPER + 0.3:
        glow = 1.0 + 1.6 * bc.pulse(t, T_PROPER, 0.05, 0.25)
    return style, scale, glow, jitter


for f in FRAMES:
    t = R.t(f)
    style, scale, glow, jitter = halo_state(t, f)
    halo.key(f, R.body_at(f), style, scale=scale, glow=glow, jitter=jitter)


def halo_pos(f):
    return bc.head_pos(R.body_at(f)) + Vector((0, 0, bc.HALO_Z - bc.TOP_Z))


rays("HaloOn", T_HALO + 0.06, 0.30, halo_pos, (-80, -48, -16, 16, 48, 80), 0.22, 0.31, 0.085, 0.015, SPARK_M)
# the red jitter: little zigzag sparks hopping round the ring
ZIG = [(-0.012, 0.0), (0.030, 0.050), (0.006, 0.052), (0.034, 0.115), (-0.024, 0.040), (0.002, 0.038)]
for i, base_deg in enumerate((-105, -55, 50, 100)):
    o = flat("Zap%d" % i, ZIG, RED_M)
    bc.key_show(o, 1, False)
    for f in range(F(T_RUB0), F(T_PROPER) + 2):
        t = R.t(f)
        on = T_RUB0 <= t < T_PROPER - 0.04 and (f // 2 + i) % 3 != 0
        bc.key_show(o, f, on)
        a = math.radians(base_deg + 14 * math.sin(f * 1.7 + i * 2.0))
        p = halo_pos(f) + CAM_RIGHT * math.sin(a) * 0.29 + CAM_UP * math.cos(a) * 0.17 + VIEW_DIR * 0.05
        bc.key_matrix(o, f, facing_camera(p, a, 1.15))


# ---------------------------------------------------------------- 1 - 5: the shadow that does its own thing
shadow = bc.Shadow(R, angle=30.0)
# the real sun shadow is only replaced while the emote plays
for frame, real in ((1, True), (F(0.0), False), (F(LENGTH) + 1, True)):
    R.mesh.visible_shadow = real
    R.mesh.keyframe_insert("visible_shadow", frame=frame)

for f in FRAMES:
    t = R.t(f)
    show = 0.0 <= t <= LENGTH
    bc.key_alpha(shadow.dark, f, 0.86 * bc.ramp(t, 0.0, 0.15) * (1.0 - bc.ramp(t, 5.86, LENGTH)))
    # horns
    h = back_out((t - T_HORN0) / (T_HORN1 - T_HORN0), 2.2) if t > T_HORN0 else 0.0
    early = h * (1.0 - bc.ramp(t, T_HORN_EARLY, T_HORN_EARLY + 0.14))
    late = h * (1.0 - bc.ramp(t, T_HORN_LATE, T_HORN_LATE + 0.08))
    # its own pleasure: grins at the flick, grows and spreads its arms while he rubs, calms when he is caught
    calm = 1.0 - bc.ramp(t, T_FLINCH, T_PROPER)
    gloat = bc.ramp(t, T_RUB0 - 0.10, T_RUB0 + 0.35) * calm
    arms = back_out((t - T_RUB0) / 0.32, 1.8) * (1.0 - bc.ramp(t, T_FLINCH, T_PROPER - 0.04)) if t > T_RUB0 else 0.0
    grin = gloat
    length = bc.lerp(0.95, 1.46, gloat) + 0.05 * bc.bump(t, T_HIT, T_HIT + 0.5)
    width = bc.lerp(1.0, 1.42, gloat)
    w_laugh = bc.ramp(t, T_RUB0 + 0.15, T_RUB0 + 0.35) * calm
    bob = math.sin(t * 2 * math.pi * 3.4) * w_laugh          # its laugh is its own, not his beat
    sway = 6.0 * math.sin(t * 2 * math.pi * 1.4) * w_laugh
    big = 1.0 + 0.45 * gloat
    shadow.key(f, show=show, horns=0.0, horn_l=late * big, horn_r=early * big, arms=max(arms, 0.0), grin=grin,
               length=length, width=width, bob=bob, sway=sway)


# ---------------------------------------------------------------- 2 - 5: the chessboard table
TOP_M = bc.mat("TableWood", bc.WOOD, 0.6)
LEG_M = bc.mat("TableLeg", bc.WOOD_DARK, 0.6)
GOLD_M = bc.mat("TableGold", bc.GOLD, 0.35, metallic=0.6, emission=0.2)
SQ_W = bc.mat("SquareW", bc.CHECK_WHITE, 0.6)
SQ_B = bc.mat("SquareB", bc.CHECK_BLACK, 0.6)
table = bpy.data.objects.new("Table", None)
scene.collection.objects.link(table)
T = TABLE_TOP
table_parts = [
    bc.box("TableSlab", (TABLE_HALF * 2, TABLE_HALF * 2, 0.032), (0, 0, T - 0.019), TOP_M),
    bc.box("TableRim", (TABLE_HALF * 2 + 0.014, TABLE_HALF * 2 + 0.014, 0.010), (0, 0, T - 0.028), GOLD_M),
    bc.cyl("TableStem", 0.020, T - 0.05, (0, 0, (T - 0.05) * 0.5 + 0.02), LEG_M, cone_top=0.016),
    bc.ball("TableKnot", 0.032, (0, 0, T * 0.55), GOLD_M),
    bc.cyl("TableFoot", 0.075, 0.020, (0, 0, 0.010), LEG_M, cone_top=0.040),
    bc.cyl("TableNeck", 0.045, 0.024, (0, 0, T - 0.046), LEG_M)]
CELL = 0.056
for i in range(4):
    for j in range(4):
        table_parts.append(bc.box("Sq%d%d" % (i, j), (CELL, CELL, 0.004),
                                  ((i - 1.5) * CELL, (j - 1.5) * CELL, T - 0.002), SQ_W if (i + j) % 2 else SQ_B))
for o in table_parts:
    o.parent = table
show_between(table_parts, T_TABLE0, T_SINK1)
for f in FRAMES:
    t = R.t(f)
    up = back_out((t - T_TABLE0) / (T_TABLE1 - T_TABLE0), 2.0) if t >= T_TABLE0 else 0.04
    down = bc.ramp(t, T_SINK0, T_SINK1)
    sz = max(0.04, up * (1.0 - down))
    sxy = max(0.05, (0.6 + 0.4 * bc.ramp(t, T_TABLE0, T_TABLE0 + 0.12)) * (1.0 - bc.ramp(t, T_SINK1 - 0.08, T_SINK1)))
    bc.key(table, f, loc=turned(0, TABLE_F, 0), rot=(0, 0, math.radians(BASE_YAW)), scale=(sxy, sxy, sz))
TABLE_MID = turned(0, TABLE_F, 0)


def at_table(dz):
    return lambda f: TABLE_MID + Vector((0, 0, dz))


rays("TableUp", T_TABLE0 + 0.08, 0.26, at_table(0.47), (-100, -70, 70, 100), 0.19, 0.27, 0.075, 0.014, SPARK_M)
rays("TableGone", T_SINK1 - 0.04, 0.24, at_table(0.10), (-100, -60, -20, 20, 60, 100), 0.08, 0.20, 0.075, 0.014,
     SPARK_M)


# ---------------------------------------------------------------- the little figure
piece = bc.chess_piece("Figure", PIECE_H, (0.80, 0.07, 0.03))


def piece_matrix(p_turned, tip=0.0, yaw=0.0, scale=1.0):
    """Figure with its base at a turned-frame point (x, -fwd, z), tipped toward +x by `tip` degrees."""
    M = (Matrix.Rotation(math.radians(BASE_YAW), 4, 'Z') @ Matrix.Translation(p_turned)
         @ Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Rotation(math.radians(tip), 4, 'Y')
         @ Matrix.Diagonal((scale, scale, scale, 1.0)))
    return M


def standing(dz=0.0):
    return piece_matrix(Vector((PIECE_X, -PIECE_F, TABLE_TOP + dz)))


def fallen_at(t):
    """Topples forward about the base edge, bounces once and rolls round to point at his left."""
    u = min(max((t - T_HIT) / (T_FALLEN - T_HIT), 0.0), 1.0)
    tip = 90.0 * u * u
    if t > T_FALLEN:
        tip = 90.0 - 14.0 * abs(bc.settle(t, T_FALLEN, 5.5, 10.0))
    a = math.radians(tip)
    # the base centre swings about the edge, so the low side of the base never sinks into the board
    edge = Vector((PIECE_X, -(PIECE_F + PIECE_BASE_R), TABLE_TOP))
    base = edge + Vector((0, PIECE_BASE_R * math.cos(a), PIECE_BASE_R * math.sin(a)))
    w = bc.ramp(t, T_FALLEN - 0.04, T_GRAB - 0.04)
    base = base.lerp(ROLL_BASE, w)
    return (Matrix.Rotation(math.radians(BASE_YAW), 4, 'Z') @ Matrix.Translation(base)
            @ Matrix.Rotation(math.radians(90.0 * w), 4, 'Z') @ Matrix.Rotation(a, 4, 'X'))


def held_at(f):
    """Upright on top of the left hand."""
    p = hand_world(f, "L") + Vector((0, 0, 0.055))
    M = Matrix.Rotation(math.radians(BASE_YAW), 4, 'Z')
    M.translation = p
    return M


def blend_m(a, b, w, lift=0.0, scale=1.0):
    la, ra, _ = a.decompose()
    lb, rb, _ = b.decompose()
    loc = la.lerp(lb, w) + Vector((0, 0, lift))
    return Matrix.LocRotScale(loc, ra.slerp(rb, w), Vector((scale,) * 3))


def drop_matrix(t):
    """Out of the right sleeve, outward past the skirt, onto the floor at his right-front."""
    mouth = sleeve_mouth(F(T_DROP0)) + Vector((0, 0, -0.02))
    land = turned(-0.355, 0.135, PIECE_BASE_R)
    u = min(max((t - T_DROP0) / (T_DROP1 - T_DROP0), 0.0), 1.0)
    p = mouth.lerp(land, 1 - (1 - u) ** 2.2)
    p.z = bc.lerp(mouth.z, land.z, u * u)
    p.z += bc.hop(t, T_DROP1, T_DROP1 + 0.13, 0.055)
    tip = 180.0 + 270.0 * u                         # comes out head first, lands on its side
    tip = bc.lerp(150.0, 450.0, u)
    M = Matrix.Rotation(math.radians(-28.0), 4, 'Z') @ Matrix.Rotation(math.radians(tip), 4, 'Y')
    # the figure's middle follows the path (it lies along its axis after landing)
    p = p - M @ Vector((0, 0, PIECE_H * 0.5))
    M.translation = p
    return M


def piece_pose(t, f):
    """(world matrix, visible)."""
    if t < T_PIECE0:
        return standing(0.2), False
    if t < T_HIT:
        u = min((t - T_PIECE0) / (T_PIECE1 - T_PIECE0), 1.0)
        dz = 0.17 * (1 - u * u) + bc.hop(t, T_PIECE1, T_PIECE1 + 0.10, 0.022)
        return standing(dz), True
    if t < T_GRAB:
        return fallen_at(t), True
    if t < T_IN0:
        w = bc.ramp(t, T_GRAB, T_GRAB + 0.14)
        M = held_at(f) if w >= 1.0 else blend_m(fallen_at(t), held_at(f), w)
        # the blown figure rocks on his hand
        k = 16.0 * bc.settle(t, T_PUFF + 0.03, 6.0, 8.0)
        if k:
            loc = M.translation.copy()
            M = Matrix.Rotation(math.radians(k), 4, 'Y') @ M
            M.translation = loc
        return M, True
    if t < T_IN1:
        u = bc.smooth((t - T_IN0) / (T_IN1 - T_IN0))
        mouth = sleeve_mouth(f)
        lying = Matrix.LocRotScale(mouth, (Matrix.Rotation(math.radians(BASE_YAW + 180), 4, 'Z')
                                           @ Matrix.Rotation(math.radians(100), 4, 'Y')).to_quaternion(), Vector((1, 1, 1)))
        s = 1.0 - 0.80 * bc.ramp(u, 0.7, 1.0)
        M = blend_m(held_at(f), lying, u, lift=0.015 * math.sin(math.pi * u), scale=s)
        M.translation = M.translation + VIEW_DIR * 0.09 * math.sin(math.pi * min(u * 0.9, 1.0))   # on the near side
        return M, True
    if T_DROP0 <= t < T_COVER1 + 0.02:
        return drop_matrix(t), True
    return standing(0.0), False


for f in FRAMES:
    t = R.t(f)
    M, vis = piece_pose(t, f)
    bc.key_matrix(piece, f, M)
    bc.key_show(piece, f, vis)


def piece_mid(f):
    M, _ = piece_pose(R.t(f), f)
    return M @ Vector((0, 0, PIECE_H * 0.55))


rays("SetDown", T_PIECE1, 0.22, at_table(TABLE_TOP + 0.03), (-115, -85, 85, 115), 0.07, 0.15, 0.065, 0.012, DARK_M)
HIT_P = turned(PIECE_X, PIECE_F - 0.02, TABLE_TOP + 0.14)
rays("Flick", T_HIT, 0.24, lambda f: HIT_P, (-48, -16, 16, 48, 80), 0.07, 0.17, 0.085, 0.015, SPARK_M)
# "sseuk": it is gone into the sleeve
rays("Slip", T_IN1 - 0.03, 0.18, lambda f: sleeve_mouth(f) + VIEW_DIR * 0.07, (-60, -20, 20, 60), 0.10, 0.16, 0.055,
     0.012, DARK_M)
# "ddo-reu-reu": two little curved strokes trailing the roll
ARC = [(math.sin(a) * r, math.cos(a) * r) for r, seq in ((0.115, range(-3, 4)), (0.100, range(3, -4, -1)))
       for a in (math.radians(14 * i) for i in seq)]
for k in range(2):
    o = flat("RollArc%d" % k, ARC, DARK_M)
    t0 = T_FALLEN + 0.02 + 0.05 * k
    show_between([o], t0, t0 + 0.12)
    p = turned(FALL_MID.x - 0.03 + 0.035 * k, -FALL_MID.y + 0.03, FALL_MID.z - 0.01) + VIEW_DIR * 0.10
    bc.key_matrix(o, F(t0), facing_camera(p, math.radians(75), 0.75 + 0.2 * k))
# "hoo": three short dashes blown from the face onto the figure
for i, dz in enumerate((0.028, -0.004, -0.036)):
    o = flat("Puff%d" % i, [(-0.034, -0.006), (0.030, -0.010), (0.042, 0.0), (0.030, 0.010), (-0.034, 0.006)], PUFF_M)
    t0 = T_PUFF + 0.025 * i
    show_between([o], t0, t0 + 0.20)
    for f in range(F(t0), F(t0 + 0.20) + 1):
        u = (f - F(t0)) / max(1, F(t0 + 0.20) - F(t0))
        b = R.body_at(f)
        a = b.matrix() @ Vector((-0.035, -0.255, 0.815))
        end = piece_mid(f) + Vector((0, 0, dz * 1.6))
        d = end - a
        p = a.lerp(end, 0.15 + 0.95 * u) + Vector((0, 0, dz)) + VIEW_DIR * 0.08
        ang = math.atan2(d.dot(CAM_RIGHT), d.dot(CAM_UP)) - math.pi / 2
        bc.key_matrix(o, f, facing_camera(p, ang, 1.0 - 0.5 * u))
# 4: the start of fright, and the "tok" of the figure hitting the floor
rays("Flinch", T_FLINCH, 0.24, lambda f: bc.head_pos(R.body_at(f), 1.12), (-115, -90, -65, 65, 90, 115),
     0.26, 0.34, 0.090, 0.016, DARK_M)
LAND = turned(-0.355, 0.135, 0.05)
rays("Tok", T_DROP1, 0.26, lambda f: LAND, (-105, -70, -35, 35, 70, 105), 0.09, 0.18, 0.080, 0.014, SPARK_M)


# ---------------------------------------------------------------- numeric check of every frame
def check():
    dg = bpy.context.evaluated_depsgraph_get()
    low, far, tilt, tilt_t, turn, prev = 1.0, 0.0, 0.0, 0.0, 0.0, None
    reach, sink, sink_t, tbl, tbl_t, fig, fig_t = 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0
    body_tbl, body_tbl_t, piece_low, piece_in, piece_in_t = 0.0, 0.0, 9.0, 0.0, 0.0
    Rz = Matrix.Rotation(math.radians(BASE_YAW), 4, 'Z')
    for f in FRAMES:
        t = R.t(f)
        b = R.body_at(f)
        scene.frame_set(f)
        dg.update()
        ev = R.mesh.evaluated_get(dg)
        me = ev.to_mesh()
        verts = [ev.matrix_world @ v.co for v in me.vertices]
        ev.to_mesh_clear()
        low = min(low, min(v.z for v in verts))
        far = max(far, math.hypot(b.x, b.fwd))
        if prev is not None:
            turn = max(turn, abs(b.yaw - prev))
        prev = b.yaw
        k = math.hypot(b.tilt_fwd, b.tilt_side)
        if k > tilt:
            tilt, tilt_t = k, t
        for s, sx in (("L", 1.0), ("R", -1.0)):
            o, fw, u = b.hands.get(s, REST)
            r = (Vector((o, fw, u)) - Vector(bc.SHOULDER)).length / 0.25
            if r > 1.355:
                print("REACH %s %.2f at %.2f" % (s, r, t))
            reach = max(reach, r)
            d = bc.body_radius(u) + bc.HAND_R * 0.6 - math.hypot(o, fw)
            if d > sink:
                sink, sink_t = d, t
        if T_TABLE0 + 0.1 <= t < T_SINK0:
            for s in ("L", "R"):
                p = Rz.inverted() @ hand_world(f, s)
                q = Vector((max(-TABLE_HALF, min(TABLE_HALF, p.x)),
                            max(-TABLE_F - TABLE_HALF, min(-TABLE_F + TABLE_HALF, p.y)),
                            max(TABLE_TOP - 0.035, min(TABLE_TOP, p.z))))
                d = bc.HAND_R - (p - q).length
                if d > tbl:
                    tbl, tbl_t = d, t
                if T_PIECE1 <= t < T_HIT - 0.02:
                    mid = Vector((PIECE_X, -PIECE_F, TABLE_TOP + PIECE_H * 0.8))
                    d = bc.HAND_R + PIECE_H * 0.19 - (p - mid).length
                    if d > fig:
                        fig, fig_t = d, t
            for v in verts:
                p = Rz.inverted() @ v
                if abs(p.x) < TABLE_HALF and abs(p.y + TABLE_F) < TABLE_HALF and TABLE_TOP - 0.035 < p.z < TABLE_TOP:
                    d = min(TABLE_HALF - abs(p.x), TABLE_HALF - abs(p.y + TABLE_F))
                    if d > body_tbl:
                        body_tbl, body_tbl_t = d, t
        M, vis = piece_pose(t, f)
        if vis:
            inv = b.matrix().inverted()
            for v in piece.data.vertices:
                wv = M @ v.co
                piece_low = min(piece_low, wv.z)
                if not (T_IN0 <= t < T_DROP0 + 0.07 or t >= T_COVER0):
                    q = inv @ wv
                    if 0.0 < q.z < bc.HEIGHT:
                        d = bc.body_radius(q.z) - math.hypot(q.x, q.y)
                        if d > piece_in:
                            piece_in, piece_in_t = d, t
    print("CHECK lowest %.3f stray %.3f turn/frame %.1f tilt %.1f at %.2f reach %.2f hand_in_body %.3f at %.2f"
          % (low, far, turn, tilt, tilt_t, reach, sink, sink_t))
    print("CHECK hand_in_table %.3f at %.2f hand_in_figure %.3f at %.2f body_in_tabletop %.3f at %.2f"
          % (tbl, tbl_t, fig, fig_t, body_tbl, body_tbl_t))
    print("CHECK figure lowest %.3f figure_in_body %.3f at %.2f" % (piece_low, piece_in, piece_in_t))
    scene.frame_set(1)


check()

STILLS = [0.0, 0.30, 0.46, 0.86, 1.16, 1.30,
          1.50, 1.90, 2.06, 2.12, 2.18, 2.34,
          2.46, 2.72, 2.86, 3.10, 3.20, 3.56,
          3.76, 4.00, 4.42, 4.54, 4.74, 4.86,
          4.98, 5.18, 5.32, 5.52, 5.74, 5.94]
extra = os.environ.get("QSTILLS")
if extra:
    R.finish(stills=[float(v) for v in extra.split(",")], still_views=("front34",), still_size=640, sheet=False)
else:
    R.finish(stills=STILLS)
