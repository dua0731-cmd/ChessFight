"""R1121 1-7 Royal Menagerie: elephant motion test on the rig of rm_anim_elephant.py.

The user (12-21): the elephants become four that follow the players, and "코로 잡고 코로 감싸면서 돌릴거야" - grab with
the trunk, wrap it round and turn them. This test: the elephant walks after a pawn (a walking stride from the
research, lateral sequence, planted feet never slide), stops, reaches down, wraps the end of its trunk round the
pawn's waist and lifts it, the coil tightening (more than half a turn) and turning the pawn with it; then it pulls the
coil off like a top's string, the pawn spins out onto the floor and wobbles, and the elephant trumpets.

The pawn's moves here are a stand-in: the judgment (who is caught, how long, where they land) is the production
session's code, not this file. Every pose is a function of the seconds since each step, so Unity can sample the same
functions by ObstacleClock. Research numbers and sources: NOTES.md, section '동작 연구'.

  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_motion_elephant.py -- all
  stages: plan (numbers only), frames, video, keys, walk, feet, all
"""
import bpy
import math
import os
import sys
import json
import time
import tempfile
from mathutils import Vector, Matrix, Quaternion

HERE = os.path.dirname(os.path.abspath(__file__))
STILLS = os.path.join(HERE, "stills")
OUT = os.path.join(HERE, "motion")
WORK = os.path.join(tempfile.gettempdir(), "ChessFight_RM_animals", "elephant", "motion")
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
FPS = 30
DUR = 8.2

# ---------------------------------------------------------------- research (NOTES.md '동작 연구')
V_WALK = 1.2                        # preferred walking speed, m/s (Ren 2010, Panagiotopoulou 2016)
STRIDE = 2.2                        # m per stride at 1.2 m/s for this rig (a real elephant of 1.9 m hip: 2.6 m)
PERIOD = STRIDE / V_WALK            # 1.83 s (0.55 Hz; Hutchinson 2006 at hip 1.9 m: 0.46 Hz)
DUTY = {"ik_hand_l": .70, "ik_hand_r": .70, "ik_foot_l": .67, "ik_foot_r": .67}   # fore ~0.03 over hind (H06)
ORDER = ("ik_foot_l", "ik_hand_l", "ik_foot_r", "ik_hand_r")    # lateral sequence LH > LF > RH > RF, ~25 % apart
LIFT_FORE, LIFT_HIND = .2, .14      # low feet: the wrist flexes ~24 deg, the ankle ~4 deg in the swing (Ren 2008)
PITCH_FORE, PITCH_HIND = 28.0, 8.0
BOB = .03                           # the body rises and falls ~30 mm (Ren & Hutchinson 2008), twice a stride
CROUCH = .1                         # legs a little bent in the walk (mid-stance elbow ~157, knee ~152 deg, Ren 2008)
SCAPULA = 9.0                       # the shoulder blade swings with the foreleg (it lengthens the reach)
YAW_RATE = 22.0                     # deg/s the body turns while walking after someone
HEAD_YAW_MAX = 12.0                 # a short, stiff neck (two first vertebrae do the nodding and turning)
EAR_ALERT = -34.0                   # ears spread forward when facing someone (EV: up to ~90 deg off the body)

# ---------------------------------------------------------------- the test's beats
T_GO = .3
T_REACH = 4.3                       # trunk down to the pawn's waist
T_WRAP = 4.8                        # the end hooked round it; lifting, the coil winds tighter
T_HOLD = 5.9                        # held up in front of the eyes (1.5 m in 1.1 s: ~1.4 m/s; 60 kg goes ~1 m/s)
T_PULL = 6.25                       # the coil pulled off: the pawn spins down to the floor
T_FREE = 6.6
COIL_GRAB, COIL_FULL = 90.0, 260.0   # wrap angles (Schulz 2023: 87 deg for light loads, 413 deg for 60 kg)
COIL_R = .27                        # the coil's middle line round the pawn's body (0.14 + half the trunk's end)
# The coil pulled off is a top's string: the pawn turns back by the angle unwound (string on a spindle, 1 : 1), fastest
# at the release (the pull speeds up, u^2). On the floor its base's friction stops it: torque (2/3) mu m g r_base on a
# body of inertia (1/2) m r^2 -> alpha = (4/3) mu g r_base / r^2 (mu 0.3 assumed, wood/cloth on stone).
SPIN_MU, BASE_R, BODY_R = .3, .32, .2
SPIN_ALPHA = math.degrees(4.0 / 3.0 * SPIN_MU * 9.81 * BASE_R / BODY_R ** 2)   # deg/s^2 (~1800)
STOP_GAP = 4.45                     # body origin to the pawn when stopped (trunk root 3.63 m ahead + ~0.8)
PAWN_H, WAIST = 1.3, .65


def log(*a):
    print("[elephant motion]", *a, flush=True)


def clamp01(x):
    return 0.0 if x < 0 else 1.0 if x > 1 else x


def smooth(x):
    x = clamp01(x)
    return x * x * (3 - 2 * x)


def smoother(x):
    x = clamp01(x)
    return x * x * x * (x * (6 * x - 15) + 10)


def bump(x):
    return math.sin(math.pi * clamp01(x))


def lerp(a, b, k):
    return a + (b - a) * k


def keyed(t, keys):
    if t <= keys[0][0]:
        return keys[0][1]
    for (t0, v0), (t1, v1) in zip(keys, keys[1:]):
        if t <= t1:
            return lerp(v0, v1, smooth((t - t0) / max(1e-6, t1 - t0)))
    return keys[-1][1]


def rot_z(deg):
    return Matrix.Rotation(math.radians(deg), 4, "Z")


def bearing(d):
    """Degrees from the model's forward (-y), positive toward its left (+x): the body's yaw about +z."""
    return math.degrees(math.atan2(d.x, -d.y))


def facing(yaw):
    a = math.radians(yaw)
    return Vector((math.sin(a), -math.cos(a), 0.0))


def wrap180(a):
    return (a + 180.0) % 360.0 - 180.0


# ---------------------------------------------------------------- the pawn's walk (a stand-in) and the body's path

P_START, P_END, P_WALK_T = Vector((3.4, -10.0, 0)), Vector((-.6, -8.1, 0)), 3.4


def pawn_ground(t):
    k = smooth(t / P_WALK_T)
    return P_START.lerp(P_END, k)


class Body:
    """The body's path walking after the pawn: speed ramps, a capped turn rate, a stop at STOP_GAP."""

    def __init__(self):
        dt = 1.0 / 240
        self.dt = dt
        pos, yaw, v = Vector((0, 0, 0)), 0.0, 0.0
        self.tab = []
        acc = V_WALK / .7
        t = 0.0
        self.t_stop = None
        while t <= DUR + 1.0:
            d = pawn_ground(t) - pos
            d.z = 0.0
            dist = d.length
            err = wrap180(bearing(d) - yaw)
            if t >= T_GO and dist > STOP_GAP + .05:
                yaw += max(-YAW_RATE, min(YAW_RATE, 2.0 * err)) * dt
            stop_d = v * v / (2 * acc)
            want = V_WALK if t >= T_GO and dist - STOP_GAP > stop_d + .02 else 0.0
            v = min(want, v + acc * dt) if want > v else max(want, v - acc * dt)
            pos = pos + facing(yaw) * v * dt
            if self.t_stop is None and t > 1.0 and v < 1e-3:
                self.t_stop = t
            self.tab.append((pos.copy(), yaw, v))
            t += dt

    def at(self, t):
        i = max(0, min(len(self.tab) - 2, int(t / self.dt)))
        f = clamp01(t / self.dt - i)
        (p0, y0, v0), (p1, y1, v1) = self.tab[i], self.tab[i + 1]
        return p0.lerp(p1, f), lerp(y0, y1, f), lerp(v0, v1, f)


BODY = Body()


def body_at(t):
    p, y, _ = BODY.at(t)
    return y, p


def speed(t):
    return BODY.at(t)[2]


# ---------------------------------------------------------------- the feet: plant, step in order, never slide

class Feet:
    """Every foot's stance and swing for the whole clip (the body's path is known). A foot steps when the body has
    carried it more than THRESH off its place, in the lateral sequence, a quarter stride after the one before, and
    lands where the body will carry its rest place by the middle of its stance (so it sweeps evenly under the hip)."""
    THRESH = .1

    def __init__(self, rest):
        self.rest = rest
        self.plan = {n: [] for n in rest}

    def want(self, name, t):
        yaw, move = body_at(t)
        r = self.rest[name]
        p = rot_z(yaw) @ Vector((r.x, r.y, 0.0)) + move
        return Vector((p.x, p.y, 0.0)), yaw

    def build(self, t0, t1, dt):
        planted = {n: self.want(n, t0) for n in self.rest}
        swing, last_lift, k, t = {}, -9.0, 0, t0
        while t <= t1 + 1e-6:
            for n in list(swing):
                if t >= swing[n]["t1"]:
                    planted[n] = (swing[n]["to"], swing[n]["yaw1"])
                    del swing[n]
            needs = {}
            for n in self.rest:
                if n not in swing:
                    w, wy = self.want(n, t + DUTY[n] * PERIOD * .5)
                    needs[n] = (w - planted[n][0]).length + abs(wy - planted[n][1]) * .02
            # a quarter stride apart once walking; the first steps from a standstill come quicker
            gap = PERIOD * .25 * max(.55, min(1.0, speed(t) / V_WALK))
            if needs and max(needs.values()) > self.THRESH and t - last_lift >= gap:
                for _ in range(4):
                    n = ORDER[k % 4]
                    if n in swing or len(swing) >= 2:
                        break
                    k += 1
                    if needs.get(n, 0.0) < .05:
                        continue
                    sw = (1 - DUTY[n]) * PERIOD
                    to, ty = self.want(n, t + sw + DUTY[n] * PERIOD * .5)
                    swing[n] = {"t0": t, "t1": t + sw, "from": planted[n][0], "to": to, "yaw0": planted[n][1], "yaw1": ty}
                    self.plan[n].append(dict(swing[n]))
                    last_lift = t
                    break
            t += dt
        self.start = {n: self.want(n, t0) for n in self.rest}

    def at(self, name, t):
        p, y = self.start[name]
        for s in self.plan[name]:
            if t < s["t0"]:
                return p, y, 0.0, None
            if t <= s["t1"]:
                u = (t - s["t0"]) / (s["t1"] - s["t0"])
                k = smoother(u)
                return s["from"].lerp(s["to"], k), lerp(s["yaw0"], s["yaw1"], k), bump(u), u
            p, y = s["to"], s["yaw1"]
        return p, y, 0.0, None

    def ahead(self, name, t):
        """How far (m) the foot is ahead of its rest place under the body, along the body's facing."""
        p = self.at(name, t)[0]
        w, _ = self.want(name, t)
        return (p - w).dot(facing(body_at(t)[0]))


# ---------------------------------------------------------------- the skeleton's own forward kinematics

class Skel:
    def __init__(self, rig):
        self.rig = rig
        bones = list(rig.data.bones)
        self.order = [b.name for b in sorted(bones, key=lambda b: len(b.parent_recursive))]
        self.bone = {b.name: b for b in bones}
        self.rest = {b.name: b.matrix_local.copy() for b in bones}
        self.parent = {b.name: b.parent.name if b.parent else None for b in bones}
        self.rel = {n: (self.rest[self.parent[n]].inverted() @ self.rest[n]) if self.parent[n] else self.rest[n].copy() for n in self.order}
        self.reset()

    def reset(self):
        self.basis = {n: Matrix.Identity(4) for n in self.order}
        self.M = {}

    def fk(self):
        for n in self.order:
            p = self.parent[n]
            self.M[n] = (self.M[p] @ self.rel[n] if p else self.rel[n]) @ self.basis[n]

    def fk_below(self, name):
        for n in self.order[self.order.index(name):]:
            p = self.parent[n]
            self.M[n] = (self.M[p] @ self.rel[n] if p else self.rel[n]) @ self.basis[n]

    def frame(self, n):
        p = self.parent[n]
        return self.M[p] @ self.rel[n] if p else self.rel[n]

    def head(self, n):
        return self.M[n].translation.copy()

    def tail(self, n):
        return self.M[n] @ Vector((0, self.bone[n].length, 0))

    def local(self, n, x=0.0, y=0.0, z=0.0, world_yaw=0.0):
        q = Matrix.Rotation(math.radians(x), 4, "X") @ Matrix.Rotation(math.radians(y), 4, "Y") @ Matrix.Rotation(math.radians(z), 4, "Z")
        if world_yaw:
            A3 = self.frame(n).to_3x3()
            q = (A3.inverted() @ Matrix.Rotation(math.radians(world_yaw), 3, "Z") @ A3).to_4x4() @ q
        self.basis[n] = q

    def apply(self):
        for n in self.order:
            pb = self.rig.pose.bones[n]
            pb.rotation_mode = "QUATERNION"
            pb.matrix_basis = self.basis[n]


def swing_only(q):
    tw = Quaternion((q.w, 0.0, q.y, 0.0))
    if tw.magnitude < 1e-6:
        return q
    tw.normalize()
    return q @ tw.inverted()


# ---------------------------------------------------------------- the trunk along a path

TRUNK = ["trunk_%02d" % (i + 1) for i in range(10)] + ["trunk_tip"]
TAIL = ["tail_%02d" % (i + 1) for i in range(5)]
UP_SHAPE = [-5, -9, -14, -19, -23, -25, -26, -26, -24, -21, -18]        # rm_anim_elephant pose_trunk_up (trumpet)


def bezier(p0, p1, p2, p3, n=48):
    out = []
    for i in range(n + 1):
        u = i / n
        a = 1 - u
        out.append(p0 * a * a * a + p1 * 3 * a * a * u + p2 * 3 * a * u * u + p3 * u * u * u)
    return out


def length(pts):
    return sum((b - a).length for a, b in zip(pts, pts[1:]))


def point_at(pts, s):
    acc = 0.0
    for a, b in zip(pts, pts[1:]):
        L = (b - a).length
        if acc + L >= s and L > 1e-9:
            return a.lerp(b, (s - acc) / L)
        acc += L
    d = (pts[-1] - pts[-2]).normalized()
    return pts[-1] + d * (s - acc)


def fit_path(sk, names, pts):
    """Each bone turned (no twist) so its tail sits on the path at its running length from the root."""
    s = 0.0
    sk.fk_below(names[0])
    for n in names:
        h = sk.head(n)
        s += sk.bone[n].length
        want = point_at(pts, s) - h
        cur = sk.tail(n) - h
        if want.length < 1e-5 or cur.length < 1e-5:
            continue
        W = cur.rotation_difference(want)
        A3 = sk.frame(n).to_3x3()
        new = (A3.inverted() @ W.to_matrix() @ A3).to_quaternion() @ sk.basis[n].to_quaternion()
        sk.basis[n] = swing_only(new).to_matrix().to_4x4()
        sk.fk_below(n)                      # the next bone hangs from this one as it is now


def trunk_length(sk):
    return sum(sk.bone[n].length for n in TRUNK)


def coil_path(sk, centre, theta_deg, approach_len=None, free=True):
    """From the trunk's root down to the waist (a curve arriving along the coil), round the waist CCW `theta_deg`,
    then (free) straight on along the coil's last tangent for whatever trunk is left."""
    R = sk.head("trunk_01")
    u = Vector((R.x - centre.x, R.y - centre.y, 0.0)).normalized()        # from the pawn toward the elephant
    perp = Vector((-u.y, u.x, 0.0))
    E = centre + perp * COIL_R
    tangent = -u
    total = trunk_length(sk)
    th = math.radians(theta_deg)
    coil_len = th * COIL_R

    def approach(k):
        return bezier(R, R + Vector((0, 0, -.75 * k)) - u * .15 * k, E + u * .55 * k + Vector((0, 0, .25 * k)), E)
    if approach_len is None:
        app = approach(1.0)
    else:
        lo, hi = .05, 4.0
        for _ in range(30):
            mid = (lo + hi) / 2
            if length(approach(mid)) < approach_len:
                lo = mid
            else:
                hi = mid
        app = approach((lo + hi) / 2)
    pts = list(app)
    left = total - length(app)
    if left < coil_len:
        th = max(0.0, left / COIL_R)
    phi0 = math.atan2(perp.y, perp.x)
    n = max(2, int(math.degrees(th) / 6))
    for i in range(1, n + 1):
        a = phi0 + th * i / n
        pts.append(centre + Vector((math.cos(a) * COIL_R, math.sin(a) * COIL_R, .05 * th * i / n / (2 * math.pi))))
    if free:
        a = phi0 + th
        last_t = Vector((-math.sin(a), math.cos(a), 0.0))
        pts.append(pts[-1] + last_t * max(.05, total))
    return pts, math.degrees(th)


# ---------------------------------------------------------------- the pawn (stand-in) through the beats

def pawn_state(t, sk_root_at_hold):
    """(feet position, spin degrees about its own up, tilt (deg, axis), phase)."""
    if t < T_WRAP:
        p = pawn_ground(t)
        hop = .25 * bump((t - 3.6) / .3) + .18 * bump((t - 3.95) / .26) if t < T_REACH else 0.0
        return p + Vector((0, 0, hop)), 0.0, (0.0, None), "stand"
    g = pawn_ground(T_WRAP)
    R = sk_root_at_hold
    to_root = Vector((R.x - g.x, R.y - g.y, 0.0))
    hold = g + to_root.normalized() * max(0.0, to_root.length - .8) + Vector((0, 0, 1.5))
    if t < T_HOLD:
        k = smoother((t - T_WRAP) / (T_HOLD - T_WRAP))
        coil = lerp(COIL_GRAB, COIL_FULL, k)
        return g.lerp(hold, k), .6 * coil, (0.0, None), "held"
    if t < T_PULL:
        shake = 4.0 * math.sin(2 * math.pi * 6 * (t - T_HOLD)) * bump((t - T_HOLD) / (T_PULL - T_HOLD))
        return hold, .6 * COIL_FULL + shake, (0.0, None), "held"
    land = g + Vector((0, 0, 0))
    if t < T_FREE:
        u = clamp01((t - T_PULL) / (T_FREE - T_PULL))
        return hold.lerp(land, smooth(u)), .6 * COIL_FULL - COIL_FULL * u * u, (0.0, None), "spun"
    # free on the floor: friction slows it evenly; wobbling wider as it slows (a dying top), then a dizzy lean circling
    tau = t - T_FREE
    s_rel = .6 * COIL_FULL - COIL_FULL
    w0 = 2.0 * COIL_FULL / (T_FREE - T_PULL)                   # deg/s at the release (~1490: 4.1 turns a second)
    t_stop = w0 / SPIN_ALPHA
    if tau < t_stop:
        w = w0 - SPIN_ALPHA * tau
        spin = s_rel - (w0 * tau - .5 * SPIN_ALPHA * tau * tau)
        tilt = 2.0 + 10.0 * (1 - w / w0) ** 2
        return land, spin, (tilt, math.radians(spin) * .35), "free"
    spin = s_rel - w0 * w0 / (2 * SPIN_ALPHA)
    a_stop = math.radians(spin) * .35
    tilt = lerp(12.0, 7.0, smooth((tau - t_stop) / .6))
    return land, spin, (tilt, a_stop + 2.2 * (tau - t_stop)), "free"


# ---------------------------------------------------------------- the pose at t

class Poser:
    def __init__(self, rig, sk, feet):
        self.rig, self.sk, self.feet = rig, sk, feet
        self.root_hold = None

    def body(self, t):
        sk, feet = self.sk, self.feet
        yaw, move = body_at(t)
        v = speed(t)
        walk = clamp01(v / V_WALK)
        lifts = {n: feet.at(n, t)[2] for n in ORDER}
        phase = sum(lifts[n] for n in ("ik_hand_l", "ik_hand_r"))
        sink = CROUCH * smooth(walk * 1.5) + BOB * .5 * (1 - math.cos(2 * math.pi * phase))
        sk.basis["root"] = sk.rest["root"].inverted() @ Matrix.Translation(move + Vector((0, 0, -sink))) @ rot_z(yaw) @ sk.rest["root"]
        roll = 1.5 * (lifts["ik_hand_l"] + .6 * lifts["ik_foot_l"] - lifts["ik_hand_r"] - .6 * lifts["ik_foot_r"])
        sk.local("hips", y=-roll)
        sk.fk()
        for s in ("l", "r"):
            ahead = feet.ahead("ik_hand_" + s, t)
            sk.local("shoulder_" + s, x=-SCAPULA * max(-1.0, min(1.0, ahead / .75)))
        return yaw, walk, lifts

    def head(self, t, yaw, walk):
        sk = self.sk
        p = pawn_ground(min(t, T_WRAP)) + Vector((0, 0, WAIST))
        look = wrap180(bearing(p - sk.head("head")) - yaw)
        head_yaw = max(-HEAD_YAW_MAX, min(HEAD_YAW_MAX, look)) * smooth((t - .2) / .5)
        nod = 2.0 * math.sin(4 * math.pi * self.stride_phase(t) + math.pi) * walk      # out of phase with the shoulders
        pitch = keyed(t, [(0, 0), (T_REACH - .3, 2), (T_REACH + .35, 13), (T_WRAP + .1, 12), (T_HOLD, -5), (T_PULL, -6),
                          (T_PULL + .2, 5), (T_FREE + .15, -8), (T_FREE + .5, -14), (T_FREE + 1.0, -12), (DUR, -2)]) + nod
        sk.local("spine_03", x=3.0 * smooth((t - T_REACH) / .4) * (1 - smooth((t - T_HOLD) / .4)))
        sk.fk()
        sk.local("neck_01", x=pitch * .4, world_yaw=head_yaw * .4)
        sk.fk()
        sk.local("head", x=pitch * .6, world_yaw=head_yaw * .6)
        trumpet = smooth((t - (T_FREE + .15)) / .3) * (1 - smooth((t - (T_FREE + 1.0)) / .5))
        sk.local("jaw", x=15.0 * trumpet + 4.0 * bump((t - T_HOLD) / (T_PULL - T_HOLD)))
        sk.fk()
        return trumpet

    def stride_phase(self, t):
        return (t - T_GO) / PERIOD

    def trunk(self, t, walk, trumpet):
        sk = self.sk
        ph = self.stride_phase(t)
        # hanging: a pendulum with the stride, the end a little curled
        hang = []
        for i in range(11):
            z = (5.0 * walk + 2.0) * math.sin(2 * math.pi * ph - .3 * i) * (.3 + .7 * i / 10)
            x = 3.0 * (i / 10) + 1.5 * math.sin(2 * math.pi * .23 * t + i * .2) * (i / 10)
            hang.append((x, z))
        def set_local(shape, w_up):
            for i, n in enumerate(TRUNK):
                sk.local(n, x=lerp(shape[i][0], UP_SHAPE[i], w_up), z=shape[i][1] * (1 - w_up))
            sk.fk()
        if t < T_REACH or t >= T_FREE + .25:
            set_local(hang, trumpet)
            return None
        local_hang = None
        if t < T_WRAP:
            set_local(hang, 0.0)
            local_hang = {n: sk.basis[n].to_quaternion() for n in TRUNK}
        centre_feet, spin, _, ph_ = pawn_state(t, self.root_hold or sk.head("trunk_01"))
        centre = centre_feet + Vector((0, 0, WAIST))
        if t < T_WRAP:
            k = smoother((t - T_REACH) / (T_WRAP - T_REACH))
            theta = COIL_GRAB * smooth((t - (T_REACH + .2)) / (T_WRAP - T_REACH - .2))
            pts, got = coil_path(sk, centre, theta, approach_len=trunk_length(sk) - math.radians(theta) * COIL_R)
            fit_path(sk, TRUNK, pts)
            for n in TRUNK:
                sk.basis[n] = local_hang[n].slerp(sk.basis[n].to_quaternion(), k).to_matrix().to_4x4()
            sk.fk()
            return got
        if t < T_PULL:
            k = smoother((t - T_WRAP) / (T_HOLD - T_WRAP))
            theta = lerp(COIL_GRAB, COIL_FULL, k)
            pts, got = coil_path(sk, centre, theta, approach_len=trunk_length(sk) - math.radians(theta) * COIL_R)
            fit_path(sk, TRUNK, pts)
            return got
        if t < T_FREE + .25:
            k = clamp01((t - T_PULL) / (T_FREE - T_PULL))
            theta = COIL_FULL * (1 - k * k)              # the same pull as the pawn's spin
            pts, got = coil_path(sk, centre, theta, approach_len=None)
            fit_path(sk, TRUNK, pts)
            if t > T_FREE:
                w = smooth((t - T_FREE) / .25)
                path_q = {n: sk.basis[n].to_quaternion() for n in TRUNK}
                set_local(hang, trumpet)
                for n in TRUNK:
                    sk.basis[n] = path_q[n].slerp(sk.basis[n].to_quaternion(), w).to_matrix().to_4x4()
                sk.fk()
            return got
        return None

    def ears_tail(self, t, walk, trumpet):
        sk = self.sk
        ph = self.stride_phase(t)
        alert = smooth((t - 3.2) / .5) * (1 - smooth((t - T_HOLD) / .5))
        flap = bump((t - T_PULL) / 1.2)
        for s in ("l", "r"):
            jig = 2.5 * walk * math.sin(2 * math.pi * ph * 2 + (0 if s == "l" else math.pi))
            sk.local("ear_01_" + s, x=EAR_ALERT * alert - 26.0 * flap - 24.0 * trumpet + jig)
            sk.local("ear_02_" + s, x=-14.0 * alert - 14.0 * bump((t - T_PULL - .12) / 1.2) - 10.0 * trumpet + jig)
        excite = smooth((t - T_REACH) / .4) * (1 - smooth((t - (T_FREE + .8)) / .8))
        for i, n in enumerate(TAIL):
            sw = (6.0 + 6.0 * excite) * math.sin(2 * math.pi * (ph if walk > .1 else .4 * t) - .5 * i)
            sk.local(n, x=(-14.0 if i == 0 else -3.0) * excite, z=sw)
        sk.fk()

    def legs(self, t):
        sk, feet = self.sk, self.feet
        for n in ORDER:
            pos, fyaw, lift, u = feet.at(n, t)
            fore = "hand" in n
            r = feet.rest[n]
            height = r.z + (LIFT_FORE if fore else LIFT_HIND) * lift
            pitch_f = (PITCH_FORE if fore else PITCH_HIND) * (math.sin(math.pi * u) if u is not None else 0.0)
            D = Matrix.Translation(Vector((pos.x, pos.y, height))) @ (rot_z(fyaw) @ sk.rest[n] @ Matrix.Rotation(math.radians(pitch_f), 4, "X")).to_3x3().to_4x4()
            sk.basis[n] = sk.frame(n).inverted() @ D
        sk.fk()

    def pose(self, t):
        sk = self.sk
        sk.reset()
        yaw, walk, lifts = self.body(t)
        trumpet = self.head(t, yaw, walk)
        if t >= T_WRAP and self.root_hold is None:
            self.root_hold = self.hold_root()
        got = self.trunk(t, walk, trumpet)
        self.ears_tail(t, walk, trumpet)
        self.legs(t)
        sk.apply()
        return got

    def hold_root(self):
        """Where the trunk's root is when the pawn is held up (the hold's pose), to place the held pawn from."""
        save = (dict(self.sk.basis), dict(self.sk.M))
        self.sk.reset()
        yaw, walk, _ = self.body(T_HOLD)
        self.head(T_HOLD, yaw, walk)
        r = self.sk.head("trunk_01")
        self.sk.basis, self.sk.M = save
        return r


# ---------------------------------------------------------------- scene

def still_setup(width, height, lens=50):
    sc = bpy.context.scene
    engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    try:
        sc.eevee.taa_render_samples = 16          # test frames: quick, the shapes read the same
    except AttributeError:
        pass
    sc.view_settings.view_transform = "Standard"
    sc.render.resolution_x, sc.render.resolution_y = width, height
    sc.render.resolution_percentage = 100
    sc.render.fps = FPS
    w = sc.world or bpy.data.worlds.new("white")
    sc.world = w
    w.use_nodes = True
    nt = w.node_tree
    bg = next(n for n in nt.nodes if n.type == "BACKGROUND")
    bg.inputs[1].default_value = 0.9
    if not any(n.type == "LIGHT_PATH" for n in nt.nodes):
        lp = nt.nodes.new("ShaderNodeLightPath")
        mix = nt.nodes.new("ShaderNodeMixRGB")
        mix.inputs[1].default_value = (0.75, 0.7, 0.62, 1)
        mix.inputs[2].default_value = (1, 1, 1, 1)
        nt.links.new(lp.outputs["Is Camera Ray"], mix.inputs[0])
        nt.links.new(mix.outputs["Color"], bg.inputs[0])
    for name, rot, e in (("key", (math.radians(50), 0, math.radians(-35)), 3.0),
                         ("fill", (math.radians(65), 0, math.radians(150)), 1.0)):
        if name not in bpy.data.objects:
            l = bpy.data.objects.new(name, bpy.data.lights.new(name, "SUN"))
            l.data.energy = e
            l.rotation_euler = rot
            sc.collection.objects.link(l)
    cam = bpy.data.objects.get("still cam") or bpy.data.objects.new("still cam", bpy.data.cameras.new("still cam"))
    if cam.name not in sc.collection.objects:
        sc.collection.objects.link(cam)
    cam.data.lens = lens
    cam.data.clip_end = 500
    sc.camera = cam
    return sc, cam


def aim(cam, target, yaw_deg, pitch_deg, dist):
    a, p = math.radians(yaw_deg), math.radians(pitch_deg)
    d = Vector((math.sin(a) * math.cos(p), -math.cos(a) * math.cos(p), math.sin(p)))
    cam.location = Vector(target) + d * dist
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()


def material(name, rgba, rough=.8):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = rgba
    b.inputs["Roughness"].default_value = rough
    return m


def floor_plane():
    me = bpy.data.meshes.new("floor")
    s = 40.0
    me.from_pydata([(-s, -s, 0), (s, -s, 0), (s, s, 0), (-s, s, 0)], [], [(0, 1, 2, 3)])
    ob = bpy.data.objects.new("floor", me)
    bpy.context.scene.collection.objects.link(ob)
    me.materials.append(material("floor", (0.82, 0.82, 0.8, 1), .9))
    return ob


def lathe(name, profile, segs=24, mat=None):
    verts, faces = [], []
    for r, z in profile:
        for s in range(segs):
            a = 2 * math.pi * s / segs
            verts.append((r * math.cos(a), r * math.sin(a), z))
    for i in range(len(profile) - 1):
        for s in range(segs):
            a, b = i * segs + s, i * segs + (s + 1) % segs
            faces.append((a, b, b + segs, a + segs))
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    if mat:
        me.materials.append(mat)
    return ob


def make_pawn():
    prof = [(0.0, 0.0), (.32, 0.0), (.32, .08), (.22, .14), (.16, .5), (.12, .75), (.25, .82), (.12, .88), (.2, 1.0),
            (.23, 1.1), (.18, 1.22), (.08, 1.29), (0.0, PAWN_H)]
    ob = lathe("pawn (stand-in)", prof, mat=material("pawn", (.93, .9, .82, 1), .5))
    dark = material("pawn eye", (.05, .05, .05, 1), .4)
    for side in (-1, 1):
        e = lathe("pawn eye", [(0, -.035), (.03, -.025), (.035, 0), (.03, .025), (0, .035)], 12, dark)
        e.parent = ob
        e.location = (side * .09, -.19, 1.14)
    sash = lathe("pawn sash", [(.205, .95), (.215, .97), (.215, 1.03), (.205, 1.05)], 24, material("sash", (.75, .15, .12, 1), .6))
    sash.parent = ob
    return ob


def place_pawn(ob, poser, t):
    feet, spin, (tilt, axis_a), ph = pawn_state(t, poser.root_hold or poser.sk.head("trunk_01"))
    q = Quaternion((0, 0, 1), math.radians(spin))
    if tilt and axis_a is not None:
        q = Quaternion((math.cos(axis_a), math.sin(axis_a), 0), math.radians(tilt)) @ q
    if ph == "stand":
        face = pawn_ground(min(t + .01, P_WALK_T)) - pawn_ground(max(0, t - .01))
        if face.length > 1e-4 and t < P_WALK_T:
            q = Quaternion((0, 0, 1), math.radians(bearing(face))) @ Quaternion()
        else:
            to_e = body_at(t)[1] - feet
            q = Quaternion((0, 0, 1), math.radians(bearing(Vector((to_e.x, to_e.y, 0)))))
    ob.rotation_mode = "QUATERNION"
    ob.rotation_quaternion = q
    bob = .05 * abs(math.sin(2 * math.pi * 2.2 * t)) if ph == "stand" and t < P_WALK_T else 0.0
    ob.location = feet + Vector((0, 0, bob))


def open_scene():
    bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, "rm_anim_elephant.blend"))
    rig = bpy.data.objects["Armature"]
    rig.data.pose_position = "POSE"
    sk = Skel(rig)
    feet = Feet({n: sk.rest[n].translation.copy() for n in ORDER})
    feet.build(0.0, DUR, 1.0 / (FPS * 4))
    return rig, sk, feet, Poser(rig, sk, feet)


def check(rig, feet, t):
    out = {}
    for n in ORDER:
        pos, _, lift, u = feet.at(n, t)
        if u is not None:
            continue
        end = ("hand_" if "hand" in n else "foot_") + n[-1]
        got = rig.matrix_world @ rig.pose.bones[end].head
        out[n] = (Vector((got.x, got.y, 0)) - Vector((pos.x, pos.y, 0))).length
    return out


def render(sc, path):
    sc.render.filepath = path
    sc.render.image_settings.file_format = "PNG"
    bpy.ops.render.render(write_still=True)


# ---------------------------------------------------------------- stages

def frames_dir():
    d = os.path.join(WORK, "frames")
    os.makedirs(d, exist_ok=True)
    return d


def stage_plan():
    rig, sk, feet, poser = open_scene()
    log("body stops at %.2f s, %.2f m from the pawn" % (BODY.t_stop or -1, (pawn_ground(DUR) - body_at(DUR)[1]).length))
    for k, v in feet.plan.items():
        log(k, [(round(s["t0"], 2), round(s["t1"], 2), round((s["to"] - s["from"]).length, 2)) for s in v])
    worst = 0.0
    for f in range(int(DUR * FPS) + 1):
        t = f / FPS
        got = poser.pose(t)
        bpy.context.view_layer.update()
        e = check(rig, feet, t)
        if e:
            worst = max(worst, max(e.values()))
        if (e and max(e.values()) > .01) or f % 15 == 0 or (got is not None and f % 5 == 0):
            log("t %.2f coil %s planted drift %s" % (t, None if got is None else round(got), {k: round(v, 3) for k, v in e.items()}))
    log("worst planted-foot drift %.3f m" % worst)


def stage_frames():
    t0 = time.time()
    rig, sk, feet, poser = open_scene()
    sc, cam = still_setup(960, 540, 40)
    floor_plane()
    pw = make_pawn()
    n = int(round(DUR * FPS))
    worst, coils = 0.0, []
    for f in range(n + 1):
        t = f / FPS
        got = poser.pose(t)
        place_pawn(pw, poser, t)
        bpy.context.view_layer.update()
        e = check(rig, feet, t)
        if e:
            worst = max(worst, max(e.values()))
        if got is not None:
            coils.append((round(t, 2), round(got)))
        b, yaw = body_at(t)[1], body_at(t)[0]
        c = b + facing(yaw) * 2.3
        aim(cam, (c.x, c.y, 1.7), 60, 13, 16.5)
        render(sc, os.path.join(frames_dir(), "f%04d.png" % f))
        if f % 30 == 0:
            log("frame %d / %d (%.0f s)" % (f, n, time.time() - t0))
    stats = {"planted_foot_drift_max_m": round(worst, 4), "coil_deg": coils, "body_stop_s": round(BODY.t_stop or -1, 2),
             "steps": {k: [(round(s["t0"], 2), round(s["t1"], 2), round((s["to"] - s["from"]).length, 2)) for s in v] for k, v in feet.plan.items()},
             "frames": n + 1, "fps": FPS}
    with open(os.path.join(WORK, "stats.json"), "w") as fh:
        json.dump(stats, fh, indent=1)
    log("frames done in %.0f s" % (time.time() - t0), json.dumps(stats))


def stage_video(name="elephant_follow_grab_spin_test"):
    files = sorted(f for f in os.listdir(frames_dir()) if f.endswith(".png"))
    sc = bpy.data.scenes.new("video")
    sc.render.resolution_x, sc.render.resolution_y = 960, 540
    sc.render.resolution_percentage = 100
    sc.render.fps = FPS
    se = sc.sequence_editor_create()
    coll = getattr(se, "strips", None)
    if coll is None:
        coll = se.sequences
    strip = coll.new_image("frames", os.path.join(frames_dir(), files[0]), 1, 1)
    for f in files[1:]:
        strip.elements.append(f)
    sc.frame_start, sc.frame_end = 1, len(files)
    im = sc.render.image_settings
    try:
        im.media_type = "VIDEO"
    except (AttributeError, TypeError):
        pass
    im.file_format = "FFMPEG"
    sc.render.ffmpeg.format = "MPEG4"
    sc.render.ffmpeg.codec = "H264"
    sc.render.ffmpeg.constant_rate_factor = "HIGH"
    os.makedirs(OUT, exist_ok=True)
    for f in os.listdir(OUT):
        if f.startswith(name):
            os.remove(os.path.join(OUT, f))
    sc.render.filepath = os.path.join(OUT, name + "_")
    bpy.ops.render.render(animation=True, scene=sc.name)
    made = [f for f in os.listdir(OUT) if f.startswith(name + "_")]
    final = os.path.join(OUT, name + ".mp4")
    os.replace(os.path.join(OUT, made[0]), final)
    clip = bpy.data.movieclips.load(final)
    log("video %s: %d frames at %.1f fps = %.2f s" % (final, clip.frame_duration, clip.fps, clip.frame_duration / clip.fps))


def grid(paths, cols, out, gap=6):
    import numpy as np
    arrs = []
    for p in paths:
        im = bpy.data.images.load(p)
        w, h = im.size
        a = np.empty(w * h * 4, np.float32)
        im.pixels.foreach_get(a)
        bpy.data.images.remove(im)
        arrs.append(a.reshape(h, w, 4))
    h, w = arrs[0].shape[:2]
    rows = (len(arrs) + cols - 1) // cols
    sheet = np.ones(((h + gap) * rows - gap, (w + gap) * cols - gap, 4), np.float32) * np.array([.55, .55, .55, 1], np.float32)
    for i, a in enumerate(arrs):
        r, c = i // cols, i % cols
        y0 = (rows - 1 - r) * (h + gap)
        sheet[y0:y0 + h, c * (w + gap):c * (w + gap) + w] = a
    im = bpy.data.images.new(os.path.basename(out), sheet.shape[1], sheet.shape[0], alpha=True)
    im.pixels.foreach_set(sheet.ravel())
    im.filepath_raw = out
    im.file_format = "PNG"
    im.save()


GRAB_KEYS = (T_REACH + .25, T_WRAP, T_WRAP + .35, T_HOLD + .1, T_PULL + .12, T_FREE, T_FREE + .45, T_FREE + .9)


def stage_keys():
    """The grab, wrap and spin, close (8 moments; the poses before them are stepped through so the pawn sits right)."""
    rig, sk, feet, poser = open_scene()
    sc, cam = still_setup(640, 640, 50)
    floor_plane()
    pw = make_pawn()
    parts = []
    want = sorted(GRAB_KEYS)
    for f in range(int(DUR * FPS) + 1):
        t = f / FPS
        if not want or t + 1e-6 < want[0] - .5 / FPS:
            if t < T_WRAP:
                continue
        if want and abs(t - want[0]) <= .5 / FPS + 1e-6:
            poser.pose(t)
            place_pawn(pw, poser, t)
            bpy.context.view_layer.update()
            b = body_at(t)[1]
            c = b + facing(body_at(t)[0]) * 3.9
            aim(cam, (c.x, c.y, 1.6), 72, 20, 9.0)
            p = os.path.join(WORK, "key_%.2f.png" % t)
            render(sc, p)
            parts.append(p)
            want.pop(0)
        elif t >= T_WRAP - 1e-6 and poser.root_hold is None:
            poser.pose(t)
    grid(parts, 4, os.path.join(STILLS, "elephant_motion_grab_spin_keys.png"))
    log("grab keys at", [round(k, 2) for k in GRAB_KEYS])


def stage_walk():
    """One stride while cruising, from the side (8 phases), and the footfall diagram of the whole walk."""
    rig, sk, feet, poser = open_scene()
    sc, cam = still_setup(560, 560, 50)
    floor_plane()
    t0 = 1.6
    parts = []
    for i in range(8):
        t = t0 + PERIOD * i / 8
        poser.pose(t)
        bpy.context.view_layer.update()
        b = body_at(t)[1]
        aim(cam, (b.x, b.y, 1.8), 90 + body_at(t)[0], 3, 13.0)
        p = os.path.join(WORK, "walk_%d.png" % i)
        render(sc, p)
        parts.append(p)
    grid(parts, 4, os.path.join(STILLS, "elephant_motion_walk_cycle.png"))
    footfall_diagram(feet, os.path.join(STILLS, "elephant_motion_footfalls.png"), t0, t0 + PERIOD)
    log("walk cycle %.2f s .. %.2f s (stride %.2f s, %.2f m)" % (t0, t0 + PERIOD, PERIOD, STRIDE))


def footfall_diagram(feet, out, w0, w1):
    """Rows LH, LF, RH, RF (top to bottom): dark = on the ground, light = in the air; the grey band is one stride."""
    import numpy as np
    W, rowh, gap = 1200, 60, 14
    H = 4 * rowh + 5 * gap
    img = np.ones((H, W, 4), np.float32)
    cols = {"ik_hand_l": (.85, .2, .15), "ik_hand_r": (.95, .6, .1), "ik_foot_l": (.15, .45, .85), "ik_foot_r": (.2, .7, .35)}
    x0, x1 = int(w0 / DUR * W), int(w1 / DUR * W)
    img[:, x0:x1, :3] = .88
    for r, n in enumerate(ORDER):
        y1 = H - (gap + r * (rowh + gap))
        y0 = y1 - rowh
        c = cols[n]
        for x in range(W):
            t = x / W * DUR
            u = feet.at(n, t)[3]
            img[y0:y1, x, :3] = c if u is None else (1 - .25 * (1 - np.array(c)))
    for s in range(int(DUR) + 1):
        x = min(W - 1, int(s / DUR * W))
        img[:, x, :3] = .3
    im = bpy.data.images.new(os.path.basename(out), W, H, alpha=True)
    im.pixels.foreach_set(img.ravel())
    im.filepath_raw = out
    im.file_format = "PNG"
    im.save()


def stage_feet():
    """Top view: every plant (discs, darker = later), swings as lines, the pawn's walk."""
    rig, sk, feet, poser = open_scene()
    sc, cam = still_setup(900, 900, 50)
    for o in list(bpy.context.scene.objects):
        if o.type in ("MESH", "ARMATURE"):
            o.hide_render = True
    floor_plane()
    cols = {"ik_hand_l": (.85, .2, .15), "ik_hand_r": (.95, .6, .1), "ik_foot_l": (.15, .45, .85), "ik_foot_r": (.2, .7, .35)}
    for n in ORDER:
        plants = [feet.start[n][0]] + [s["to"] for s in feet.plan[n]]
        for i, p in enumerate(plants):
            k = .35 + .65 * i / max(1, len(plants) - 1)
            c = cols[n]
            d = lathe("plant %s %d" % (n, i), [(0, .01), (.3, .01), (.3, .02), (0, .02)], 24, material("plant", (c[0] * k, c[1] * k, c[2] * k, 1), .9))
            d.location = (p.x, p.y, .01 * i)
    path = [pawn_ground(t / 10) for t in range(0, int(P_WALK_T * 10) + 1)]
    for a, b in zip(path, path[1:]):
        seg = b - a
        if seg.length < 1e-3:
            continue
        bar = lathe("pawn path", [(0, 0), (.04, 0), (.04, seg.length), (0, seg.length)], 8, material("path", (.3, .3, .3, 1), .9))
        bar.rotation_mode = "QUATERNION"
        bar.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(seg.normalized())
        bar.location = a
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 15.0
    cam.location = (0.5, -5.0, 30.0)
    cam.rotation_euler = (0, 0, 0)
    render(sc, os.path.join(STILLS, "elephant_motion_footprints.png"))
    log("feet map: plants", {k: len(v) + 1 for k, v in feet.plan.items()})


if __name__ == "__main__":
    os.makedirs(WORK, exist_ok=True)
    os.makedirs(STILLS, exist_ok=True)
    st = set(a for a in ARGS)
    if "plan" in st:
        stage_plan()
    if st & {"frames", "all"}:
        stage_frames()
    if st & {"video", "all"}:
        stage_video()
    if st & {"keys", "all"}:
        stage_keys()
    if st & {"walk", "all"}:
        stage_walk()
    if st & {"feet", "all"}:
        stage_feet()
