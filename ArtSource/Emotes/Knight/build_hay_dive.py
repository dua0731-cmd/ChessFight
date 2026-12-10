# Knight emote preview: panic (paid) "짚더미로 쏙" - Docs/Project/EMOTE_SCRIPTS_KNIGHT.md section 3.4.
#
#   blender -b --factory-startup --python build_hay_dive.py -- <stills|video|blend> [out_dir] [views]
#
# The knight jumps with fright, backs off with little steps, bumps into a hay pile that popped up behind it, whips
# round and dives in head first (with a quarter twist, as the Dive Roll piece does), so only its upside-down lower body
# and kicking feet stay out. A carrot on a string comes down; the snout pokes out, sniffs, and the whole body rolls
# out after the carrot (a barrel roll about the snout line) and chomps it. It freezes, looks at the camera, shakes off
# the straw stuck on its head and acts as if nothing happened.
#
# Only the drawn body turns upside down: every pose is a Body (tilt_fwd / tilt_side / pivot / squash on the Hips
# bone). The feet are kicked with the foot bones (they carry their own skin). Props are simple stand-ins built here.
# Layout, so the drawn body stays inside skirt + half a step (the guide ring, radius 0.69):
#   the startle hop lands 0.33 forward, the little backing steps end at y = -0.27 with the rear touching the hay,
#   the hay is an oval loaf (0.90 wide along X, 0.58 deep, 0.74 high) centred 0.36 behind the origin, and the
#   upside-down body sits with its middle right over the hay centre, the head lying along X inside the hay.
#
# Mixamo pieces (arm acting and timing only, the knight is one rigid lump):
#   StartleJump_JumpingJacks (Pawn) f13-27 arms flung up | WalkBackwards_InPlace f1-46 arm swing of the steps |
#   DiveRoll_Standing f15-43 arms forward into the dive, its twist -> quarter turn | KickingOut_Sitting f1-49 foot
#   kick rhythm (foot bones) and arms | ReachingOut f36-99 right hand reaching for the carrot | ShakeItOff f8-56 side
#   lean and arms of the shake.

import math, os, random, sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import knight_common as rc

import bpy
from mathutils import Matrix, Quaternion, Vector

NAME = "knight_hay_dive"
LENGTH = 6.0

R = rc.setup(NAME)
rnd = random.Random(23)
P_ = rc.P_

C_STARTLE = rc.Clip("StartleJump_JumpingJacks")
C_BACK = rc.Clip("WalkBackwards_InPlace")
C_DIVE = rc.Clip("DiveRoll_Standing")
C_KICK = rc.Clip("KickingOut_Sitting")
C_REACH = rc.Clip("ReachingOut")
C_SHAKE = rc.Clip("ShakeItOff")

# ------------------------------------------------------------------ layout (metres, world: knight faces -Y)
FWD_LAND = 0.33          # startle hop lands this far forward (y = -0.33)
FWD_BACKED = 0.27        # after the little backing steps (y = -0.27): the rear touches the hay
HAY_C = (0.0, 0.36)
HAY_RX, HAY_RY, HAY_H = 0.45, 0.29, 0.74
INV_HIP = (0.0, 0.36)    # middle of the upside-down body, over the hay centre
POKE = 0.14              # the body slides -X this much so the snout pokes out of the hay end
ST_HIP = (-0.06, 0.02)   # where it stands after rolling out (facing -X)
HIP = Vector((0.0, 0.0, 0.35))       # "middle of the body" in rest coordinates
SNOUT = Vector(rc.SNOUT)

# ------------------------------------------------------------------ beats (seconds)
T_JUMP, T_LAND = 0.10, 0.40
STEPS = [0.66, 0.84, 1.00, 1.13, 1.24, 1.33, 1.41, 1.48, 1.54]     # backing steps, faster and faster
T_HAY = 0.95             # hay pops up behind ("푹"), full at 1.20
T_BUMP = 1.60            # rear bumps the hay
T_TURN0, T_TURN1 = 1.70, 1.84
T_DIVE, T_PLUNGE = 1.98, 2.30
T_KICK0, T_KICK1 = 2.38, 3.20
T_CARROT0, T_CARROT1 = 3.25, 3.62
T_POKE0, T_POKE1 = 3.70, 3.84
T_SNIFF0, T_SNIFF1 = 3.88, 4.14
T_OUT, T_STAND = 4.18, 4.52
CHOMPS = [4.62, 4.84, 5.02]
T_FREEZE = 5.10
T_LOOK0, T_LOOK1 = 5.18, 5.28
T_SHAKE0, T_SHAKE1 = 5.42, 5.80
T_VANISH0, T_VANISH1 = 4.42, 4.72


def track(t, keys):
    """keys = [(time, value[, ease])]; value number or tuple. ease of a key = how we ARRIVE at it."""
    if t <= keys[0][0]:
        return keys[0][1]
    for a, b in zip(keys, keys[1:]):
        if t <= b[0]:
            u = (t - a[0]) / (b[0] - a[0]) if b[0] > a[0] else 1.0
            e = b[2] if len(b) > 2 else "s"
            if e == "out":
                u = 1 - (1 - u) ** 3
            elif e == "in":
                u = u ** 2.2
            elif e == "back":
                v = u - 1
                u = 1 + v * v * (2.7 * v + 1.7)
            elif e == "lin":
                pass
            else:
                u = rc.smooth(u)
            if isinstance(a[1], tuple):
                return tuple(x + (y - x) * u for x, y in zip(a[1], b[1]))
            return a[1] + (b[1] - a[1]) * u
    return keys[-1][1]


# ------------------------------------------------------------------ hands
S_L = Vector(rc.SHOULDER)
REST_H = tuple(rc.HAND_REST)
REST_LEN = (Vector(REST_H) - S_L).length


def clamp_hand(h):
    """Keeps a hand target where the short arm can reach (0.85x .. 1.3x of the rest arm) and outside the body."""
    v = Vector(h) - S_L
    n = min(max(v.length, REST_LEN * 0.85), REST_LEN * 1.3)
    p = S_L + (v.normalized() if v.length > 1e-6 else Vector((1, 0, 0))) * n
    p.x = max(p.x, 0.20)
    return tuple(p)


def at(d):
    """Hand target from a direction (out, fwd, up) and a reach (multiple of the rest arm)."""
    v, k = Vector(d[:3]), d[3]
    return tuple(S_L + v.normalized() * REST_LEN * k)


UP_H = at((0.6, 0.15, 0.80, 1.28))          # flung up
GUARD_H = at((0.45, 0.80, 0.40, 1.22))      # held up in front, cowering
BACK_H = at((0.50, -0.62, -0.60, 1.10))     # pulled back for the dive
DIVE_H = at((0.40, 0.80, 0.50, 1.25))       # reaching ahead into the dive
LIMP_H = at((0.80, 0.0, -0.45, 1.05))       # limp while stuck
FLAIL_A = at((0.55, 0.30, 0.80, 1.25))
FLAIL_B = at((0.75, -0.35, -0.30, 1.20))
REACH_H = at((0.30, 0.90, 0.45, 1.28))      # toward the carrot
HOLD_H = at((0.40, 0.85, 0.30, 1.15))       # by the chin while chewing


def delta(clip, f, f_ref, side):
    a, b = clip.hands(f)[side], clip.hands(f_ref)[side]
    return Vector(a) - Vector(b)


def hands_at(t):
    out = {}
    for s in ("L", "R"):
        sgn = 1.0 if s == "L" else -1.0
        keys = [(0.0, REST_H), (0.07, at((0.8, 0.1, -0.5, 1.0))), (0.20, UP_H, "back"), (0.52, UP_H),
                (0.68, GUARD_H), (1.57, GUARD_H), (1.63, UP_H, "out"), (1.76, GUARD_H), (T_TURN1, GUARD_H),
                (T_DIVE - 0.01, BACK_H, "out"), (T_DIVE + 0.12, DIVE_H, "out"), (T_PLUNGE, DIVE_H),
                (T_KICK0, LIMP_H), (T_KICK1 + 0.05, LIMP_H), (3.40, LIMP_H)]
        if s == "R":
            keys += [(T_POKE1, LIMP_H), (T_SNIFF1, at((0.6, 0.6, 0.2, 1.15))), (T_OUT + 0.10, REACH_H, "out"),
                     (T_STAND, REACH_H), (CHOMPS[0], HOLD_H)]
        else:
            keys += [(T_SNIFF1, LIMP_H), (T_OUT + 0.15, at((0.7, 0.4, 0.3, 1.2)), "out"), (T_STAND, REST_H),
                     (CHOMPS[0], HOLD_H)]
        keys += [(T_FREEZE, HOLD_H), (T_LOOK1 + 0.06, HOLD_H), (T_SHAKE0, at((0.85, 0.05, -0.2, 1.1))),
                 (T_SHAKE1, REST_H), (LENGTH, REST_H)]
        h = Vector(track(t, keys))
        # startle: the jumping-jack arms of the pawn piece, frames 13 -> 27 over the hop
        if 0.0 < t < 0.62:
            w = rc.bump(t, 0.0, 0.62)
            h += 0.45 * w * delta(C_STARTLE, rc.span(13, 27, t / 0.45), 13, s)
        # backing steps: arm swing of Walking Backwards, amplified (the knight's arms are short)
        if 0.62 < t < 1.60:
            ph = step_phase(t)
            w = rc.ramp(t, 0.62, 0.70) * (1 - rc.ramp(t, 1.54, 1.60))
            h += 3.0 * w * delta(C_BACK, 1 + (ph * 23.0) % 46.0, 1, s)
        # the dive: Dive Roll frames 15 -> 43 (arms forward as it goes)
        if T_DIVE - 0.05 < t < T_PLUNGE + 0.05:
            w = rc.bump(t, T_DIVE - 0.05, T_PLUNGE + 0.05)
            h += 1.2 * w * delta(C_DIVE, rc.span(15, 43, (t - T_DIVE) / (T_PLUNGE - T_DIVE)), 15, s)
        # stuck: flail, alternating, in the kick rhythm
        if T_KICK0 < t < T_KICK1 + 0.1:
            k = rc.ramp(t, T_KICK0, T_KICK0 + 0.08) * (1 - rc.ramp(t, T_KICK1 - 0.05, T_KICK1 + 0.1))
            ph = 0.5 + 0.5 * math.sin(2 * math.pi * 5.0 * (t - T_KICK0) + (0 if s == "L" else math.pi))
            fl = Vector(FLAIL_A).lerp(Vector(FLAIL_B), ph)
            h = h.lerp(fl, k)
            h += 0.6 * k * delta(C_KICK, kick_frame(t), 1, s)
        # reaching for the carrot: Reaching Out frames 36 -> 99 on the right hand
        if s == "R" and T_SNIFF0 < t < T_STAND + 0.1:
            w = rc.bump(t, T_SNIFF0, T_STAND + 0.1)
            h += 0.8 * w * delta(C_REACH, rc.span(36, 99, (t - T_SNIFF0) / (T_STAND - T_SNIFF0)), 36, s)
        # the shake: Shaking It Off frames 8 -> 56
        if T_SHAKE0 < t < T_SHAKE1 + 0.05:
            w = rc.bump(t, T_SHAKE0, T_SHAKE1 + 0.05)
            h += 1.6 * w * delta(C_SHAKE, shake_frame(t), 8, s)
        out[s] = clamp_hand(h)
    return out


def step_phase(t):
    """Continuous step count of the backing steps (0 at the first step)."""
    for i, (a, b) in enumerate(zip(STEPS, STEPS[1:] + [STEPS[-1] + 0.06])):
        if t < b:
            return i + max(0.0, (t - a) / (b - a))
    return float(len(STEPS))


def kick_frame(t):
    """Kicking Out played twice as fast as the source while stuck."""
    return 1 + ((t - T_KICK0) * rc.FPS * 2.0) % 48.0


def shake_frame(t):
    return rc.span(8, 56, (t - T_SHAKE0) / (T_SHAKE1 - T_SHAKE0))


# ------------------------------------------------------------------ body
SAMPLES = []


def collect_samples():
    me = R.mesh
    names = ("Head", "Hips", "Spine", "Spine1", "Spine2", "LeftFoot", "RightFoot")
    groups = {me.vertex_groups[P_ + n].index for n in names if (P_ + n) in me.vertex_groups}
    top = None
    for i, v in enumerate(me.data.vertices):
        co = me.matrix_world @ v.co
        if top is None or co.z > top.z:
            top = co.copy()
        if i % 17 == 0 and any(g.group in groups and g.weight > 0.5 for g in v.groups):
            SAMPLES.append(co.copy())
    SAMPLES.append(top)


collect_samples()


def place(b, hip_xy=None, floor=0.0, extra=0.0):
    """Moves a Body so its middle sits over hip_xy and its lowest point is `extra` above `floor`."""
    b.x = b.fwd = b.up = 0.0
    M = b.matrix()
    if hip_xy is not None:
        h = M @ HIP
        b.x = hip_xy[0] - h.x
        b.fwd = -(hip_xy[1] - h.y)
    zmin = min((M @ p).z for p in SAMPLES)
    b.up = floor - zmin + extra
    return b


SQUASH = [(0.0, 0.0), (0.08, 0.13, "out"), (0.16, -0.18, "out"), (0.34, -0.07), (T_LAND, 0.0),
          (0.44, 0.17, "out"), (0.52, -0.04), (0.62, 0.0), (1.58, 0.0), (1.63, -0.12, "out"), (1.70, 0.03),
          (1.76, 0.0), (T_TURN1, 0.0), (T_DIVE - 0.01, 0.16, "out")]
TILT_A = [(0.0, 0.0), (0.08, 3.0), (0.20, -7.0), (T_LAND, -2.0), (0.45, 4.0), (0.56, 0.0), (0.68, 5.0),
          (1.57, 5.0), (1.63, 11.0, "out"), (1.72, 2.0), (T_TURN1, 0.0), (T_DIVE - 0.01, -9.0, "out")]
YAW_A = [(0.0, 0.0), (0.76, 0.0), (0.86, 32.0, "out"), (0.98, 32.0), (1.06, 0.0), (1.18, 0.0),
         (1.27, -38.0, "out"), (1.38, -38.0), (1.46, 0.0), (T_TURN0, 0.0), (1.80, 193.0, "out"),
         (T_TURN1 + 0.04, 180.0)]


def standing_a(t):
    """Startle, backing steps, bump, whip-round, crouch (t < T_DIVE)."""
    fwd = FWD_LAND * rc.ramp(t, T_JUMP, T_LAND + 0.02)
    d = (FWD_LAND - FWD_BACKED) / len(STEPS)
    for ts in STEPS:
        fwd -= d * rc.ramp(t, ts, ts + 0.07)
    fwd += 0.022 * rc.pulse(t, T_BUMP, 0.04, 0.18)
    up = rc.hop(t, T_JUMP, T_LAND, 0.26) + rc.hop(t, T_BUMP + 0.01, T_BUMP + 0.11, 0.035)
    squash = track(t, SQUASH)
    side = 0.0
    for i, ts in enumerate(STEPS):
        up += rc.hop(t, ts, ts + 0.08, 0.018)
        squash += 0.04 * rc.pulse(t, ts + 0.07, 0.025, 0.07)
        side += (1 if i % 2 else -1) * 3.0 * rc.bump(t, ts - 0.02, ts + 0.12)
    side += 2.5 * rc.settle(t, T_LAND, 4.0, 8.0)
    tilt = track(t, TILT_A) + 3.0 * rc.settle(t, T_LAND + 0.03, 4.5, 8.0)
    yaw = track(t, YAW_A)
    pivot = (0.0, 0.28) if tilt > 0.3 else (0.0, -0.28) if tilt < -0.3 else (0.0, 0.0)
    return rc.Body(fwd=fwd, up=up, yaw=yaw, tilt_fwd=tilt, tilt_side=side, pivot=pivot, squash=squash)


_dive_start = []


def dive_start_hip():
    if not _dive_start:
        b = standing_a(T_DIVE - 1e-4)
        h = b.matrix() @ HIP
        _dive_start.append((h.x, h.y))
    return _dive_start[0]


def stuck_hip(t):
    """Middle of the upside-down body while it is in the hay (with the poke and the sniffs)."""
    x = INV_HIP[0] - POKE * track(t, [(T_POKE0, 0.0), (T_POKE1, 1.0, "back")])
    k = rc.ramp(t, T_KICK0, T_KICK0 + 0.08) * (1 - rc.ramp(t, T_KICK1 - 0.08, T_KICK1))
    x += 0.012 * k * math.sin(2 * math.pi * 4.5 * (t - T_KICK0) + 0.7)
    x += 0.016 * rc.bump(t, T_SNIFF0, T_SNIFF1) * math.sin(2 * math.pi * 7.5 * (t - T_SNIFF0))
    return (x, INV_HIP[1])


def body(t):
    if t < T_DIVE:
        b = standing_a(t)
    elif t < T_PLUNGE:
        # head-first dive with a quarter twist; the lowest point never goes higher than 0.22 (below knee height)
        u = (t - T_DIVE) / (T_PLUNGE - T_DIVE)
        e = rc.smooth(u)
        b = rc.Body(yaw=180.0 - 90.0 * rc.smooth(u * 1.15), tilt_fwd=rc.lerp(-9.0, 180.0, e), pivot=(0.0, 0.28), squash=rc.lerp(0.16, 0.0, rc.ramp(u, 0, 0.25)) - 0.20 * rc.bump(u, 0.1, 1.0))
        a = dive_start_hip()
        hx = rc.lerp(a[0], INV_HIP[0], rc.smooth(u))
        hy = rc.lerp(a[1], INV_HIP[1], rc.smooth(u))
        place(b, (hx, hy), 0.0, 0.22 * math.sin(math.pi * u) - 0.05 * rc.ramp(u, 0.85, 1.0))
    elif t < T_OUT:
        # upside down in the hay: (yaw 90, tilt_fwd 180) is the same pose as (yaw -90, tilt_side 180)
        k = rc.ramp(t, T_KICK0, T_KICK0 + 0.08) * (1 - rc.ramp(t, T_KICK1 - 0.08, T_KICK1))
        wig = 5.0 * k * math.sin(2 * math.pi * 4.5 * (t - T_KICK0))
        nod = 3.5 * k * math.sin(2 * math.pi * 3.2 * (t - T_KICK0) + 1.0)
        sink = -0.05 - 0.06 * rc.pulse(t, T_PLUNGE, 0.05, 0.25) + 0.03 * rc.settle(t, T_PLUNGE + 0.05, 3.5, 6.0)
        squash = 0.17 * rc.pulse(t, T_PLUNGE, 0.04, 0.24) - 0.05 * rc.settle(t, T_PLUNGE + 0.04, 4.0, 7.0)
        squash += 0.03 * rc.pulse(t, T_POKE1 - 0.03, 0.04, 0.10)
        squash -= 0.02 * rc.bump(t, T_SNIFF0, T_SNIFF1) * abs(math.sin(2 * math.pi * 7.5 * (t - T_SNIFF0)))
        tilt_side = 180.0 + wig - 4.0 * rc.settle(t, T_KICK1, 3.0, 6.0)
        tilt_side -= 8.0 * track(t, [(T_POKE0, 0.0), (T_POKE1, 1.0, "back"), (T_OUT, 1.0)])
        b = rc.Body(yaw=-90.0, tilt_side=tilt_side, tilt_fwd=nod, squash=squash)
        place(b, stuck_hip(t), 0.0, sink)
    elif t < T_STAND:
        # rolls out after the carrot: a barrel roll about the snout line, landing on its feet facing -X
        u = (t - T_OUT) / (T_STAND - T_OUT)
        e = rc.smooth(u)
        b = rc.Body(yaw=-90.0, tilt_side=172.0 * (1 - e), squash=-0.16 * rc.bump(u, 0.0, 1.0))
        a = stuck_hip(T_OUT - 1e-4)
        hx = rc.lerp(a[0], ST_HIP[0], e)
        hy = rc.lerp(a[1], ST_HIP[1], e)
        place(b, (hx, hy), 0.0, rc.lerp(-0.05, 0.0, rc.ramp(u, 0, 0.3)) + 0.20 * math.sin(math.pi * u))
    else:
        b = standing_b(t)
    b.hands = hands_at(t)
    w = rc.ramp(t, 5.80, LENGTH)
    if w > 0:
        b = rc.mix(b, rc.Body(), w)
    return b


def standing_b(t):
    """Lands facing -X, chomps, freezes, looks at the camera, shakes, acts innocent."""
    squash = 0.15 * rc.pulse(t, T_STAND, 0.04, 0.16) - 0.04 * rc.settle(t, T_STAND + 0.04, 4.0, 8.0)
    tilt = 0.0
    up = 0.0
    for c in CHOMPS:
        squash += 0.06 * rc.pulse(t, c, 0.03, 0.10)
        tilt += 6.0 * rc.pulse(t, c - 0.02, 0.04, 0.12)
    # chewing between the bites, cut dead at the freeze
    if CHOMPS[0] < t < T_FREEZE:
        tilt += 1.5 * math.sin(2 * math.pi * 6.0 * (t - CHOMPS[0]))
    squash -= 0.04 * track(t, [(T_FREEZE, 0.0), (T_FREEZE + 0.05, 1.0, "out"), (T_SHAKE0 - 0.04, 1.0),
                               (T_SHAKE0, 0.0)])
    yaw = track(t, [(T_STAND, -90.0), (T_LOOK0, -90.0), (T_LOOK1, 8.0, "out"), (T_LOOK1 + 0.08, 0.0)])
    side = 0.0
    if T_SHAKE0 < t < T_SHAKE1 + 0.1:
        w = rc.bump(t, T_SHAKE0 - 0.02, T_SHAKE1 + 0.1)
        side = 0.55 * w * C_SHAKE.lean(shake_frame(t))[1]
        side += 6.0 * w * math.sin(2 * math.pi * 6.5 * (t - T_SHAKE0))
        squash += 0.05 * w * abs(math.sin(2 * math.pi * 6.5 * (t - T_SHAKE0)))
        up += 0.015 * rc.bump(t, T_SHAKE0, T_SHAKE0 + 0.12)
    # "아무 일 없었다": chin up for a moment
    tilt -= 4.0 * rc.bump(t, T_SHAKE1 - 0.04, LENGTH)
    m = rc.ramp(t, T_SHAKE0, 5.86)
    x = rc.lerp(ST_HIP[0], 0.0, m)
    y = rc.lerp(ST_HIP[1], 0.0, m)
    pivot = (0.0, 0.28) if tilt > 0.3 else (0.0, -0.28) if tilt < -0.3 else (0.0, 0.0)
    return rc.Body(x=x, fwd=-y, up=up, yaw=yaw, tilt_fwd=tilt, tilt_side=side, pivot=pivot, squash=squash)


# sanity: the two ways of writing the upside-down pose are one pose
_a = rc.Body(yaw=90.0, tilt_fwd=180.0).matrix().to_3x3()
_b = rc.Body(yaw=-90.0, tilt_side=180.0).matrix().to_3x3()
assert max(abs(_a[i][j] - _b[i][j]) for i in range(3) for j in range(3)) < 1e-5

R.bake(body, LENGTH)

# ------------------------------------------------------------------ feet: kicking while stuck (foot bones)
def sample_clip_feet(name):
    arm = bpy.data.objects["clip_" + name]
    arm.hide_viewport = False
    act = arm.animation_data.action
    f0, f1 = int(act.frame_range[0]), int(act.frame_range[1])
    keep = R.scene.frame_current
    out = []
    for f in range(f0, f1 + 1):
        R.scene.frame_set(f)
        hips = arm.matrix_world @ arm.pose.bones[P_ + "Hips"].head
        row = []
        for side in ("Left", "Right"):
            p = arm.matrix_world @ arm.pose.bones[P_ + side + "Foot"].head
            row.append(p.z - hips.z)
        out.append(row)
    arm.hide_viewport = True
    R.scene.frame_set(keep)
    lo = [min(r[i] for r in out) for i in (0, 1)]
    hi = [max(r[i] for r in out) for i in (0, 1)]
    return [[(r[i] - lo[i]) / max(hi[i] - lo[i], 1e-4) for i in (0, 1)] for r in out]


KICK = sample_clip_feet("KickingOut_Sitting")      # 0..1 per foot, how high the foot is in the clip


def kick_at(t, i):
    f = kick_frame(t) - 1
    a = int(f) % len(KICK)
    b = (a + 1) % len(KICK)
    w = f - int(f)
    return rc.lerp(KICK[a][i], KICK[b][i], w)


arm = R.knight
A = arm.matrix_world
Ai = A.inverted()
for side, i in (("Left", 0), ("Right", 1)):
    pb = arm.pose.bones[P_ + side + "Foot"]
    Bf = arm.data.bones[P_ + side + "Foot"].matrix_local
    ankle = A @ arm.data.bones[P_ + side + "Foot"].head_local
    for frame in range(1, R.total + 1):
        t = R.t(frame)
        k = rc.ramp(t, T_KICK0 - 0.04, T_KICK0 + 0.06) * (1 - rc.ramp(t, T_KICK1 - 0.1, T_KICK1 + 0.04))
        k2 = rc.bump(t, T_OUT - 0.02, T_STAND + 0.05)          # a little paddle while rolling out
        ang = 0.0
        if k > 0:
            ang += k * 95.0 * (kick_at(t, i) - 0.5)
        if k2 > 0:
            ang += k2 * 25.0 * math.sin(2 * math.pi * 5.0 * (t - T_OUT) + i * math.pi)
        Xw = Matrix.Translation(ankle) @ Matrix.Rotation(math.radians(ang), 4, 'X') @ Matrix.Translation(-ankle)
        basis = Bf.inverted() @ (Ai @ Xw @ A) @ Bf
        R._key_bone(pb, basis, frame, True, False)


# ------------------------------------------------------------------ helpers for props
def frames(a, b):
    return range(R.f(a), R.f(b) + 1)


def show_between(obj, a, b):
    """Visible from emote time a to b (hidden before and after)."""
    rc.key_show(obj, 1, False)
    rc.key_show(obj, R.f(a), True)
    rc.key_show(obj, R.f(b) + 1, False)


def bm_of(t):
    return R.body_at(R.f(t)).matrix()


def aim(d):
    return Vector((0, 0, 1)).rotation_difference(Vector(d))


STRAW = rc.mat("Straw", rc.STRAW, 0.9)
STRAW_D = rc.mat("StrawDark", tuple(c * 0.72 for c in rc.STRAW), 0.9)
EXCL = rc.mat("Excl", (1.0, 0.85, 0.15), 0.5, emission=1.6)
WHITE = rc.mat("White", (1, 1, 1), 0.5, emission=1.2)
SWEAT = rc.mat("Sweat", (0.45, 0.75, 1.0), 0.2, emission=0.4)
CARROT = rc.mat("Carrot", rc.CARROT, 0.6)
LEAF = rc.mat("Leaf", rc.LEAF, 0.7)
STRING = rc.mat("String", (0.85, 0.82, 0.75), 0.9)
SPARK = rc.mat("Spark", rc.SPARK, 0.4, emission=3.0)


def straw_piece(name, length=0.10, material=STRAW):
    return rc.box(name, (0.009, 0.009, length), material=material)


# ------------------------------------------------------------------ the hay pile
def hay_mesh():
    nu, nv = 32, 12
    verts, faces = [], []
    for j in range(nv + 1):
        w = j / nv
        k = (1 - w ** 4) ** 0.25 * (1 + 0.05 * math.sin(math.pi * min(1, w * 1.6)))
        for i in range(nu):
            a = 2 * math.pi * i / nu
            n = 1 + (0.07 * rnd.uniform(-1, 1) if j < nv else 0)
            dz = 0.025 * rnd.uniform(-1, 1) if 0 < j < nv else 0.0
            verts.append((HAY_RX * k * n * math.cos(a), HAY_RY * k * n * math.sin(a), HAY_H * w + dz))
    for j in range(nv):
        for i in range(nu):
            a, b = j * nu + i, j * nu + (i + 1) % nu
            faces.append((a, b, b + nu, a + nu))
    top = len(verts)
    verts.append((0, 0, HAY_H + 0.01))
    for i in range(nu):
        faces.append((nv * nu + i, nv * nu + (i + 1) % nu, top))
    o = rc.mesh_from("Hay", verts, faces, STRAW)
    for p in o.data.polygons:
        p.use_smooth = True
    return o


def hay_surface(a, w):
    k = (1 - w ** 4) ** 0.25
    p = Vector((HAY_RX * k * math.cos(a), HAY_RY * k * math.sin(a), HAY_H * w))
    n = Vector((math.cos(a) / HAY_RX, math.sin(a) / HAY_RY, (w ** 3) * 3.0 / HAY_H)).normalized()
    return p, n


hay = hay_mesh()
hay.location = (HAY_C[0], HAY_C[1], 0.0)
for i in range(46):
    a = rnd.uniform(0, 2 * math.pi)
    w = rnd.uniform(0.12, 0.97)
    p, n = hay_surface(a, w)
    d = (n + Vector((rnd.uniform(-0.6, 0.6), rnd.uniform(-0.6, 0.6), rnd.uniform(-0.2, 0.6)))).normalized()
    s = straw_piece("HaySpike%d" % i, rnd.uniform(0.07, 0.14), STRAW if i % 3 else STRAW_D)
    s.rotation_mode = 'QUATERNION'
    s.rotation_quaternion = aim(d)
    s.location = Vector((HAY_C[0], HAY_C[1], 0)) + p + d * 0.03
    s.parent = hay
    s.matrix_parent_inverse = hay.matrix_world.inverted()
hay_parts = [hay] + [o for o in bpy.data.objects if o.name.startswith("HaySpike")]
for o in hay_parts:
    show_between(o, T_HAY, T_VANISH1)
for f in frames(T_HAY, T_VANISH1):
    t = R.t(f)
    rise_z = track(t, [(T_HAY, 0.02), (T_HAY + 0.12, 1.16, "out"), (T_HAY + 0.20, 0.94), (T_HAY + 0.28, 1.0)])
    rise_xy = track(t, [(T_HAY, 0.55), (T_HAY + 0.12, 0.92, "out"), (T_HAY + 0.20, 1.05), (T_HAY + 0.28, 1.0)])
    hit = rc.pulse(t, T_PLUNGE, 0.04, 0.26)
    sz = rise_z * (1 - 0.15 * hit + 0.05 * rc.settle(t, T_PLUNGE + 0.04, 4.0, 7.0))
    sxy = rise_xy * (1 + 0.08 * hit)
    bump_k = rc.pulse(t, T_BUMP, 0.03, 0.15)
    k = rc.ramp(t, T_KICK0, T_KICK0 + 0.08) * (1 - rc.ramp(t, T_KICK1 - 0.08, T_KICK1))
    jit = 0.035 * k * math.sin(2 * math.pi * 9.0 * (t - T_KICK0))
    jit2 = 0.025 * k * math.sin(2 * math.pi * 7.0 * (t - T_KICK0) + 1.3)
    jit += 0.03 * rc.settle(t, T_POKE1, 5.0, 8.0)
    gone = rc.ramp(t, T_VANISH0, T_VANISH1)
    sxy *= (1 - 0.6 * gone)
    sz *= max(0.02, 1 - gone)
    rc.key(hay, f, loc=(HAY_C[0], HAY_C[1] + 0.02 * bump_k, 0.0), rot=(jit2 + 0.04 * bump_k, jit, 0.0),
           scale=(sxy, sxy * (1 - 0.06 * bump_k), sz))


# ------------------------------------------------------------------ flying straw (the plunge, the pop, the bump)
def straw_burst(prefix, n, t0, origin, speed, up_bias, spread=1.0, lie_until=T_VANISH1):
    for i in range(n):
        o = straw_piece("%s%d" % (prefix, i), rnd.uniform(0.06, 0.11), STRAW if i % 2 else STRAW_D)
        a = rnd.uniform(0, 2 * math.pi)
        v = Vector((math.cos(a) * spread, math.sin(a) * spread * 0.7, up_bias + rnd.uniform(0, 0.8)))
        v = v.normalized() * speed * rnd.uniform(0.6, 1.2)
        p0 = Vector(origin) + Vector((rnd.uniform(-0.15, 0.15), rnd.uniform(-0.08, 0.08), 0))
        spin = Vector((rnd.uniform(-14, 14), rnd.uniform(-14, 14), rnd.uniform(-6, 6)))
        land = None
        show_between(o, t0, lie_until)
        for f in frames(t0, lie_until):
            d = R.t(f) - t0
            p = p0 + v * d + Vector((0, 0, -4.9 * d * d))
            if p.z < 0.006 or land is not None:
                if land is None:
                    land = (Vector((p.x, p.y, 0.006)), d)
                rc.key(o, f, loc=land[0], rot=(math.pi / 2, 0, i * 0.7))
            else:
                rc.key(o, f, loc=p, rot=tuple(spin * d))


straw_burst("PopStraw", 6, T_HAY + 0.06, (HAY_C[0], HAY_C[1], 0.55), 1.3, 1.4, 0.8)
straw_burst("BumpStraw", 4, T_BUMP, (0.0, 0.08, 0.30), 0.9, 0.9, 0.6)
straw_burst("DiveStraw", 28, T_PLUNGE, (HAY_C[0], HAY_C[1], 0.70), 2.1, 1.1, 1.0)
straw_burst("KickStraw", 8, 2.75, (HAY_C[0], HAY_C[1], 0.72), 1.4, 1.6, 0.7)

# ------------------------------------------------------------------ "!", surprise lines, sweat
bar = rc.cyl("ExclBar", 0.028, 0.20, material=EXCL, cone_top=0.062)
dot = rc.ball("ExclDot", 0.045, material=EXCL)
for o, dz in ((bar, 0.17), (dot, 0.0)):
    show_between(o, 0.13, 0.95)
    for f in frames(0.13, 0.95):
        t = R.t(f)
        s = track(t, [(0.13, 0.2), (0.21, 1.35, "out"), (0.29, 1.0), (0.86, 1.0), (0.95, 0.05, "in")])
        h = R.body_at(f).matrix() @ HIP
        rc.key(o, f, loc=(h.x, h.y, 1.58 + h.z - 0.35 + dz * s + 0.05 * rc.settle(t, 0.21, 5, 8)), scale=s)

# small "!" again at the bump
bar2 = rc.cyl("ExclBar2", 0.020, 0.14, material=EXCL, cone_top=0.044)
dot2 = rc.ball("ExclDot2", 0.032, material=EXCL)
for o, dz in ((bar2, 0.12), (dot2, 0.0)):
    show_between(o, T_BUMP + 0.01, T_TURN1)
    for f in frames(T_BUMP + 0.01, T_TURN1):
        t = R.t(f)
        s = track(t, [(T_BUMP, 0.2), (T_BUMP + 0.07, 1.25, "out"), (T_BUMP + 0.13, 1.0), (T_TURN1 - 0.05, 1.0),
                      (T_TURN1, 0.05, "in")])
        h = R.body_at(f).matrix() @ HIP
        rc.key(o, f, loc=(h.x + 0.12, h.y, 1.50 + h.z - 0.35 + dz * s), scale=s)

# surprise lines behind the mane (three strokes fanning up and back)
for i, ang in enumerate((-35.0, 0.0, 35.0)):
    o = rc.box("Shock%d" % i, (0.022, 0.022, 0.16), material=WHITE)
    o.rotation_mode = 'QUATERNION'
    show_between(o, 0.14, 0.46)
    for f in frames(0.14, 0.46):
        t = R.t(f)
        w = (t - 0.14) / 0.32
        M = R.body_at(f).matrix()
        base = M @ Vector((0.0, 0.42, 1.05))
        d = (M.to_3x3() @ Vector((math.sin(math.radians(ang)), 0.6, 0.8))).normalized()
        o.rotation_quaternion = aim(d)
        o.keyframe_insert("rotation_quaternion", frame=f)
        rc.key(o, f, loc=base + d * (0.05 + 0.10 * w), scale=(1, 1, max(0.05, math.sin(math.pi * min(1, w * 1.15)))))


def sweat(name, side, t0, t1, size=0.040):
    ball = rc.ball(name + "B", size, material=SWEAT)
    tip = rc.cyl(name + "T", size * 0.92, size * 1.8, material=SWEAT, cone_top=0.0)
    for o, dz in ((ball, 0.0), (tip, size * 1.15)):
        show_between(o, t0, t1)
        for f in frames(t0, t1):
            t = R.t(f)
            w = (t - t0) / (t1 - t0)
            s = rc.smooth((t - t0) / 0.07)
            M = R.body_at(f).matrix()
            p = M @ Vector((side * (0.23 + 0.03 * w), -0.05, rc.lerp(1.08, 0.86, w * w)))
            rc.key(o, f, loc=(p.x, p.y, p.z + dz * s), scale=s)


sweat("Sweat1", 1.0, 0.55, 1.20)
sweat("Sweat2", -1.0, 0.80, 1.50, 0.034)
sweat("Sweat3", 1.0, 1.30, 1.75, 0.030)

# ------------------------------------------------------------------ the carrot on a string
rig = bpy.data.objects.new("CarrotRig", None)
R.scene.collection.objects.link(rig)
carrot = rc.cyl("Carrot", 0.066, 0.28, material=CARROT, verts=14, cone_top=0.0)
carrot.data.transform(Matrix.Rotation(math.pi, 4, 'X') @ Matrix.Translation((0, 0, 0.14)))   # tip down, origin on top
leaves = []
for i, a in enumerate((0.0, 2.1, 4.2)):
    lf = rc.cyl("CarrotLeaf%d" % i, 0.022, 0.14, material=LEAF, verts=8, cone_top=0.0)
    lf.data.transform(Matrix.Translation((0, 0, 0.07)))
    lf.rotation_euler = (math.radians(24) * math.cos(a), math.radians(24) * math.sin(a), 0)
    lf.location = (0, 0, 0.0)
    leaves.append(lf)
string = rc.cyl("CarrotString", 0.0035, 2.4, material=STRING, verts=6)
string.data.transform(Matrix.Translation((0, 0, 1.2 + 0.06)))
for o in [carrot, string] + leaves:
    o.parent = rig

SN_STUCK = bm_of(T_SNIFF0) @ SNOUT
SN_STAND = bm_of(T_STAND + 0.05) @ SNOUT
HANG_STUCK = SN_STUCK + Vector((-0.13, 0.0, 0.14))
HANG_STAND = SN_STAND + Vector((-0.09, 0.0, 0.13))
T_CARROT_GONE = CHOMPS[-1]
for o in [rig, carrot, string] + leaves:
    pass
for o in [carrot] + leaves:
    show_between(o, T_CARROT0, T_CARROT_GONE + (0.0 if o is carrot else 0.30))
show_between(string, T_CARROT0, 5.45)
for f in frames(T_CARROT0, 5.45):
    t = R.t(f)
    if t < T_OUT - 0.04:
        z = track(t, [(T_CARROT0, 1.7), (T_CARROT1, 0.0, "back")])
        sway = 0.03 * rc.settle(t, T_CARROT1, 1.4, 2.5)
        p = HANG_STUCK + Vector((sway, 0, z))
        p.z += 0.012 * math.sin(2 * math.pi * 1.2 * (t - T_CARROT1)) * rc.ramp(t, T_CARROT1, T_CARROT1 + 0.2)
        if t > T_SNIFF0:                       # the carrot is twitched away a little at each sniff
            p.x -= 0.025 * rc.ramp(t, T_SNIFF0, T_SNIFF1)
        rot = (0.0, 0.25 * rc.settle(t, T_CARROT1, 1.4, 2.5), 0.0)
    elif t < T_STAND:
        u = rc.ramp(t, T_OUT - 0.04, T_STAND - 0.06)
        p = HANG_STUCK.lerp(HANG_STAND, u) + Vector((0, 0, 0.16 * math.sin(math.pi * u)))
        p.x -= 0.025
        rot = (0.0, -0.35 * rc.bump(u, 0, 1), 0.0)
    else:
        p = HANG_STAND.copy()
        jig = sum(rc.pulse(t, c, 0.02, 0.12) for c in CHOMPS)
        p.z += 0.03 * jig
        p.x += 0.015 * jig
        rot = (0.0, 0.12 * jig, 0.0)
        if t > T_CARROT_GONE:                  # the empty string is pulled back up
            p.z += 2.0 * rc.ramp(t, T_CARROT_GONE + 0.05, 5.45) ** 1.6
    rc.key(rig, f, loc=p, rot=rot)
# bites: the carrot gets shorter from the tip, then the leaves drop
for f in frames(T_CARROT0, T_CARROT_GONE):
    t = R.t(f)
    s = track(t, [(CHOMPS[0] - 0.01, 1.0), (CHOMPS[0], 0.62, "lin"), (CHOMPS[1] - 0.01, 0.62),
                  (CHOMPS[1], 0.32, "lin"), (CHOMPS[2] - 0.01, 0.32), (CHOMPS[2], 0.02, "lin")])
    rc.key(carrot, f, scale=(1, 1, s))
for i, lf in enumerate(leaves):
    base_rot = tuple(lf.rotation_euler)
    for f in frames(T_CARROT0, T_CARROT_GONE + 0.30):
        t = R.t(f)
        d = max(0.0, t - T_CARROT_GONE)
        drop = Vector((0.06 * math.cos(i * 2.1) * d * 3, 0.06 * math.sin(i * 2.1) * d * 3, -4.9 * d * d))
        # cancel the rig's lift once they are loose
        if d > 0:
            drop.z -= 2.0 * rc.ramp(t, T_CARROT_GONE + 0.05, 5.45) ** 1.6
        rc.key(lf, f, loc=tuple(drop), rot=(base_rot[0] + d * 9, base_rot[1] + d * 5, 0.0))

# carrot bits at each bite
CRUMB = rc.mat("CarrotBit", rc.CARROT, 0.6)
for c in CHOMPS:
    for i in range(3):
        o = rc.box("Bit%.2f_%d" % (c, i), (0.022, 0.022, 0.018), material=CRUMB)
        v = Vector((rnd.uniform(-0.9, -0.3), rnd.uniform(-0.6, 0.6), rnd.uniform(0.4, 1.0)))
        p0 = SN_STAND + Vector((-0.04, 0, -0.02))
        show_between(o, c, c + 0.45)
        for f in frames(c, c + 0.45):
            d = R.t(f) - c
            p = p0 + v * d + Vector((0, 0, -4.9 * d * d))
            rc.key(o, f, loc=(p.x, p.y, max(0.011, p.z)), rot=(d * 12, d * 9, i))


# sparkles around the carrot
def star(name, t0, t1, offset, size=0.06, rate=3.0):
    v = [(0, 0, size), (size * .22, 0, size * .22), (size, 0, 0), (size * .22, 0, -size * .22), (0, 0, -size),
         (-size * .22, 0, -size * .22), (-size, 0, 0), (-size * .22, 0, size * .22)]
    o = rc.mesh_from(name, v, [tuple(range(8))], SPARK)
    show_between(o, t0, t1)
    for f in frames(t0, t1):
        t = R.t(f)
        R.scene.frame_set(f)
        base = rig.matrix_world.translation
        tw = 0.55 + 0.45 * math.sin(2 * math.pi * rate * (t - t0) + hash(name) % 7)
        s = tw * rc.ramp(t, t0, t0 + 0.08) * (1 - rc.ramp(t, t1 - 0.08, t1))
        rc.key(o, f, loc=base + Vector(offset), rot=(0, (t - t0) * 2.0, 0), scale=max(0.02, s))


star("Spark1", T_CARROT1 - 0.10, T_STAND, (-0.07, -0.05, -0.05), 0.055, 3.2)
star("Spark2", T_CARROT1 - 0.04, T_STAND, (0.06, -0.06, -0.14), 0.045, 2.6)
star("Spark3", T_CARROT1, T_STAND, (-0.02, -0.07, -0.21), 0.038, 3.8)


# ------------------------------------------------------------------ breath puffs (sniffs, "푸르르")
def puff(name, start, vel, r0, r1, t0, dur, color=rc.STEAM):
    m = rc.mat(name + "M", color, 1.0, emission=0.25, alpha=0.99)
    o = rc.ball(name, 1.0, material=m)
    show_between(o, t0, t0 + dur)
    start, vel = Vector(start), Vector(vel)
    for f in frames(t0, t0 + dur):
        w = (R.t(f) - t0) / dur
        rc.key(o, f, loc=start + vel * (w * dur), scale=rc.lerp(r0, r1, w))
        rc.key_alpha(m, f, 0.85 * (1 - w))


for i, ts in enumerate((T_SNIFF0 + 0.02, T_SNIFF0 + 0.15)):
    sn = bm_of(ts) @ SNOUT
    puff("Sniff%d" % i, sn + Vector((-0.02, 0, 0)), (-0.35, 0.05 * (i - 0.5), 0.05), 0.015, 0.035, ts, 0.22)
sn_end = bm_of(5.86) @ SNOUT
for i in range(2):
    puff("Snort%d" % i, sn_end + Vector((0.04 * (i - 0.5), -0.02, -0.03)), (0.10 * (i - 0.5), -0.30, -0.04),
         0.018, 0.045, 5.84 + 0.04 * i, 0.26)

# ------------------------------------------------------------------ straw stuck on the head, shaken off
HEAD_STRAW = [((0.04, 0.10, 1.20), (0.5, 0.2, 0.3)), ((-0.09, 0.05, 1.16), (-0.6, 0.1, 0.5)),
              ((0.10, 0.22, 1.05), (0.4, 0.8, 0.2)), ((-0.06, 0.28, 0.95), (-0.3, 0.9, -0.2)),
              ((0.02, -0.12, 1.06), (0.2, -0.4, 0.9)), ((0.12, 0.00, 1.10), (1.0, 0.0, 0.4)),
              ((-0.12, 0.15, 1.02), (-1.0, 0.3, 0.1))]
T_STICK = T_OUT + 0.05
for i, (pos, d) in enumerate(HEAD_STRAW):
    o = straw_piece("HeadStraw%d" % i, 0.13 if i % 2 else 0.10, STRAW if i % 2 else STRAW_D)
    t_off = T_SHAKE0 + 0.06 + 0.035 * i
    show_between(o, T_STICK, t_off + 0.40)
    local = Matrix.Translation(pos) @ aim(d).to_matrix().to_4x4() @ Matrix.Translation((0, 0, 0.03))
    vel = Vector((d[0] * 1.2, d[1] * 0.8 - 0.4, 1.0 + 0.2 * i % 3)).normalized() * 1.6
    for f in frames(T_STICK, t_off + 0.40):
        t = R.t(f)
        if t < t_off:
            rc.key_matrix(o, f, R.body_at(f).matrix() @ local)
            last = R.body_at(f).matrix() @ local
        else:
            dd = t - t_off
            loc, rot, scl = last.decompose()
            p = loc + vel * dd + Vector((0, 0, -4.9 * dd * dd))
            spin = Quaternion((1, 0, 0), dd * 12) @ rot
            M = Matrix.Translation((p.x, p.y, max(0.006, p.z))) @ spin.to_matrix().to_4x4() @ Matrix.Diagonal(
                (*scl, 1))
            rc.key_matrix(o, f, M)

# ------------------------------------------------------------------ cameras and output
R.frame_stage(look_z=0.62, zoom=1.12)

STILLS = [-0.2, 0.08, 0.20, 0.40, 0.60, 0.86, 1.10, 1.30, 1.50, 1.63, 1.78, 1.92,
          2.06, 2.16, 2.26, 2.33, 2.50, 2.70, 2.90, 3.10, 3.30, 3.50, 3.70, 3.86,
          4.00, 4.20, 4.30, 4.40, 4.52, 4.62, 4.84, 5.02, 5.14, 5.28, 5.50, 5.62,
          5.74, 5.86, 6.00, 6.20]
if os.environ.get("HAY_STILLS"):
    STILLS = [float(s) for s in os.environ["HAY_STILLS"].split(",")]
R.finish(stills=STILLS, still_size=int(os.environ.get("HAY_SIZE", "360")))


# ------------------------------------------------------------------ far silhouette check (stills mode only)
def silhouette_check(times):
    """Game-distance view, flat colours: knight black, hay grey, everything else white. Shows whether "a horse
    stuck upside down in a hay pile" reads from the game camera."""
    scene = R.scene
    black = rc.mat("SilKnight", (0, 0, 0), 1.0, emission=0.0)
    rc.bsdf(black).inputs["Base Color"].default_value = (0, 0, 0, 1)
    grey = rc.mat("SilHay", (0.55, 0.55, 0.55), 1.0, emission=1.0)
    orange = rc.mat("SilCarrot", (0.9, 0.45, 0.1), 1.0, emission=1.0)
    for m in (grey, orange):            # flat: emission only, no light on top (lit + emission came out white)
        rc.bsdf(m).inputs["Base Color"].default_value = (0, 0, 0, 1)
    R.mesh.data.materials.clear()
    R.mesh.data.materials.append(black)
    for o in bpy.data.objects:
        if o.type != 'MESH' or o is R.mesh:
            continue
        if o.name.startswith(("Hay", "DiveStraw", "KickStraw", "PopStraw", "BumpStraw")):
            o.data.materials.clear()
            o.data.materials.append(grey)
        elif o.name.startswith("Carrot"):
            o.data.materials.clear()
            o.data.materials.append(orange)
        elif o.name in ("Floor",):
            o.data.materials.clear()
            o.data.materials.append(rc.mat("SilFloor", (1, 1, 1), 1.0, emission=1.0))
        else:
            o.hide_render = True
            if o.animation_data:
                o.animation_data_clear()
            o.hide_render = True
    bg = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (1, 1, 1, 1)
    bg.inputs[1].default_value = 1.0
    for o in bpy.data.objects:
        if o.type == 'LIGHT':
            o.hide_render = True
    try:
        scene.view_settings.view_transform = 'Standard'
    except TypeError:
        pass
    R.cam.location = R.cam_views["far"]
    scene.render.resolution_x = scene.render.resolution_y = 360
    for t in times:
        scene.frame_set(R.f(t))
        scene.render.filepath = os.path.join(R.out, NAME + "_stills", "silhouette_far_t%05.2f.png" % t)
        bpy.ops.render.render(write_still=True)


if R.mode == "stills" and not os.environ.get("HAY_NO_SIL"):
    silhouette_check([-0.2, 1.63, 2.50, 2.90, 3.95, 4.84])
