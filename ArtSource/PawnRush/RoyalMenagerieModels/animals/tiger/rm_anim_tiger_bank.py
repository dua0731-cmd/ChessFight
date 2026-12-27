"""rm_anim_tiger_bank.py - the tiger out of its runs (R1121, 12-22, the user's decision 4): the hill top's wiggle, the
catch at the rail (slowing onto the meat, a bite, down flat), eating there, getting up and turning round with the meat in
its mouth, the catch on the top, eating there and turning round. Clips for Unity, baked by rm_bake_tiger_clips.py beside
the gallop; this module only poses.

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_anim_tiger_bank.py
        -- [--keys] [--clips]          stills of the key poses / of every clip (stills/work/bank_*), numbers to the log

Every clip is a function of the mover's own time in its stage (RoyalMenagerieTimes.Tiger: TigWiggle, TigCatch,
TigEatRail, TigTurnRail, TigCatchTop, TigEatTop), sampled in Unity, never played. In place, as the gallop: the mover carries
the body (its middle, yaw and pitch); its lie (0 .. 1, 0.45 m lower) is undone in Unity (TigerMotion lifts the model
by 0.45 * lie), so the clip's ground is the real ground: z = 0 here, the body lies on it, the paws stand on it.

Blender here: X the tiger's left, -Y ahead, Z up; the rig's origin is the body's middle on the ground.
How a pose is made (build): the girdles' points (hip joint and shoulder joint middles) place and turn the body, the
spine bends under it, the head aims its mouth at a point (CCD over neck_01, neck_02, head) then tilts, the jaw opens,
the tail is laid segment by segment along directions that never go under the ground, the four paws are IK targets
at the hock / wrist with the metatarsal at its angle and the toes on the ground (as the gallop's pose_at).
"""
import math
import os
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
_argv = sys.argv
sys.argv = _argv[:_argv.index("--")] if "--" in _argv else _argv
import rm_anim_tiger_run as RUN              # noqa: E402
sys.argv = _argv
import rm_anim_lib as L                      # noqa: E402

import bpy                                   # noqa: E402
import numpy as np                           # noqa: E402
from mathutils import Matrix, Vector         # noqa: E402

FPS = 30
Z = Vector((0.0, 0.0, 1.0))
LIMBS = ("LF", "RF", "LH", "RH")
SD = {"LF": "l", "RF": "r", "LH": "l", "RH": "r"}
HIND = RUN.HIND
TAILS = ["tail_%02d" % i for i in range(1, 7)]
SPINE = ("hips", "spine_01", "spine_02", "spine_03")
ANIMATED = RUN.ANIMATED + ["head", "jaw", "ear_l", "ear_r", "pole_arm_l", "pole_arm_r", "pole_leg_l", "pole_leg_r"]
LEG_BONES = ("upperarm", "forearm", "hand", "finger", "thigh", "shin", "foot", "toe")

# the map's stage lengths (RoyalMenagerieTimes.cs; the wiggle and eating at the rail are sampled faster or slower in Unity
# to each turn's own length)
TIG_WIGGLE, TIG_EAT_RAIL, TIG_EAT_TOP = 1.0, 1.6, 1.4
# 12-22, the user having seen it in Unity ("90도 회전을 넣지 말고 먹잇감에 다가가면 속도를 약간 감속하면서 먹잇감을 잡는
# 입으로 잡는 듯 하게"): no skid onto its side - it slows onto the meat and bites it (Catch: in at CATCH_V, stopped
# CATCH_SLIDE on, down flat to eat), gets up and turns round on the spot with the meat in its mouth (TurnRail: up over
# RISE_FOR, round to its right from TURN_FROM over TURN_FOR, then standing for the gallop), and on the top slows onto the
# meat the same way (CatchTop). TigCatch, TigTurnRail, TigCatchTop and their speeds in RoyalMenagerieTimes.cs.
TIG_CATCH, TIG_TURN_RAIL, TIG_CATCH_TOP = 0.45, 1.0, 0.4
CATCH_V, CATCH_SLIDE, CATCH_TOP_V, CATCH_TOP_SLIDE = 4.5, 0.9, 3.0, 0.45
RISE_FOR, TURN_FROM, TURN_FOR = 0.3, 0.25, 0.6
EAT_TOP_TURN = 0.5                           # the last 0.5 s of EatTop: yaw + 180 * Ease (a turn to its right)
PAD = RUN.PAD                                # toe joint over the ground


def ease(k):
    k = min(1.0, max(0.0, k))
    return k * k * (3.0 - 2.0 * k)


def V(*a):
    return Vector(a)


def slid(s, v, slide):
    """How far the mover has slid s seconds into a catch: in at v, braking evenly to a stop `slide` on (Times.Slid)."""
    stop = 2.0 * slide / v
    return slide if s >= stop else v * s - v * v / (4.0 * slide) * s * s


# ------------------------------------------------------------------ parameters and their blends

def mix(a, b, k):
    """a -> b by k, member by member (dicts, tuples / lists, Vectors, numbers; None and strings: a, or b past 0.5)."""
    if isinstance(a, dict):
        out = {key: mix(a[key], b[key], k) if key in b else mix(a[key], zero_like(a[key]), k) for key in a}
        for key in b:
            if key not in a:
                out[key] = mix(zero_like(b[key]), b[key], k)
        return out
    if isinstance(a, Vector):
        return a.lerp(b, k)
    if isinstance(a, (tuple, list)):
        return type(a)(mix(x, y, k) for x, y in zip(a, b))
    if isinstance(a, (int, float)) and isinstance(b, (int, float)):
        return a + (b - a) * k
    return a if k < 0.5 else b


def zero_like(p):
    if isinstance(p, Vector):
        return Vector((0.0,) * len(p))
    if isinstance(p, dict):
        return {k: zero_like(v) for k, v in p.items()}
    return 0.0 if isinstance(p, (int, float)) else p


def copy(p):
    if isinstance(p, dict):
        return {k: copy(v) for k, v in p.items()}
    if isinstance(p, Vector):
        return p.copy()
    if isinstance(p, list):
        return [copy(v) for v in p]
    if isinstance(p, tuple):
        return tuple(copy(v) for v in p)
    return p


def keyed(keys, t, shape=ease):
    """keys: [(time, params)] in order; the params at t, each span eased."""
    if t <= keys[0][0]:
        return copy(keys[0][1])
    for (t0, p0), (t1, p1) in zip(keys, keys[1:]):
        if t <= t1:
            return mix(p0, p1, shape((t - t0) / max(1e-6, t1 - t0)))
    return copy(keys[-1][1])


def paw(x, y, ang, heading=0.0, z=PAD, curl=0.0):
    """A paw: its toe joint (x, y, z), the metatarsal / metacarpal's angle from straight up (deg: 0 upright, 90 lying
    flat behind the toes), which way it points (deg, + to the tiger's left) and how far the toes hang (0..1)."""
    return {"at": V(x, y, z), "ang": ang, "heading": heading, "curl": curl}


def tail(pitch, yaw):
    """Six segments' directions in the body's frame: down from level behind (deg) and round to the tiger's left (deg)."""
    return {"pitch": list(pitch), "yaw": list(yaw)}


# ------------------------------------------------------------------ posing

def cols(a, b, c):
    m = Matrix.Identity(4)
    for i in range(3):
        m[i][0], m[i][1], m[i][2] = a[i], b[i], c[i]
    return m


def body_axes(back, sh, roll):
    """(left, ahead, up) of a body whose shoulders are at sh and hips at back, rolled by roll (deg, + its right side
    down)."""
    f = (sh - back).normalized()
    left = Z.cross(f)
    left = left.normalized() if left.length > 1e-6 else Vector((1.0, 0.0, 0.0))
    up = f.cross(left)
    r = math.radians(roll)
    left, up = left * math.cos(r) + up * math.sin(r), up * math.cos(r) - left * math.sin(r)
    return left, f, up


def rot_y(deg):
    return Matrix.Rotation(math.radians(deg), 4, "Y")


def rot_about(point, axis, angle):
    return Matrix.Translation(point) @ Matrix.Rotation(angle, 4, axis) @ Matrix.Translation(-point)


class Builder:
    def __init__(self, rig):
        self.ps = RUN.Poser(rig)
        self.rig = rig
        ps = self.ps
        # the mouth: between the nose's top (the head bone's tail) and the chin (the jaw's tail), in the head's frame
        mouth = (ps.rest["head"].col[3].xyz * 0 + Vector(rig.data.bones["head"].tail_local) +
                 Vector(rig.data.bones["jaw"].tail_local)) * 0.5
        self.mouth_in_head = ps.rest["head"].inverted() @ mouth

    def fk(self, basis):
        return self.ps.fk(basis)

    def mouth(self, pose):
        return pose["head"] @ self.mouth_in_head

    def build(self, P):
        """Bases of ANIMATED from the parameters P; also the paws' toe joints (for the checks)."""
        ps = self.ps
        basis = {}
        for nm, (a, s) in zip(SPINE, P["spine"]):
            basis[nm] = RUN.rx(a) @ RUN.rz(s)
        for sd in "lr":
            basis["shoulder_" + sd] = RUN.rx(P["scap"][sd])
        pose0 = ps.fk(basis)
        hip0 = (RUN.head_of(pose0["thigh_l"]) + RUN.head_of(pose0["thigh_r"])) * 0.5
        sh0 = (RUN.head_of(pose0["upperarm_l"]) + RUN.head_of(pose0["upperarm_r"])) * 0.5
        a0 = body_axes(hip0, sh0, 0.0)
        a1 = body_axes(P["hip"], P["sh"], P["roll"])
        R = cols(*a1) @ cols(*a0).transposed()
        R[3][3] = 1.0
        body = Matrix.Translation(P["hip"]) @ R @ Matrix.Translation(-hip0)
        basis["root"] = ps.rest["root"].inverted() @ body @ ps.rest["root"]
        # the IK poles moved in the body's frame (knees out and up when it lies, elbows kept off the ground)
        pose = ps.fk(basis)
        for nm, off in P.get("poles", {}).items():
            want = Matrix.Translation(R @ off) @ pose[nm]
            basis[nm] = ps.basis_for(nm, want, pose)
        # the head: its mouth aimed at P["look"] (CCD, a share per bone), then the head's own tilt and nod
        target = P["look"]
        share = {"neck_01": 0.35, "neck_02": 0.30, "head": 0.55}
        for nm in ("neck_01", "neck_02", "head"):
            basis.setdefault(nm, Matrix.Identity(4))
        for _ in range(4):
            for nm in ("head", "neck_02", "neck_01"):
                pose = ps.fk(basis)
                h = RUN.head_of(pose[nm])
                m = self.mouth(pose)
                q = (m - h).rotation_difference(target - h)
                q = Matrix.Identity(3).to_quaternion().slerp(q, share[nm])
                want = rot_about(h, q.axis, q.angle) @ pose[nm]
                basis[nm] = ps.basis_for(nm, want, pose)
        basis["head"] = basis["head"] @ rot_y(P["tilt"]) @ RUN.rx(P["nod"])
        basis["jaw"] = RUN.rx(P["jaw"])
        basis["ear_l"] = RUN.rx(-P["ears"][0])
        basis["ear_r"] = RUN.rx(-P["ears"][1])
        pose = ps.fk(basis)
        # the tail: each segment along its direction in the body's frame, never under the ground
        left, ahead, up = a1
        back = -ahead
        for i, nm in enumerate(TAILS):
            pose = ps.fk(basis)
            h = RUN.head_of(pose[nm])
            p, y = math.radians(P["tail"]["pitch"][i]), math.radians(P["tail"]["yaw"][i])
            flat = back * math.cos(y) + left * math.sin(y)
            d = (flat * math.cos(p) - up * math.sin(p)).normalized()
            ln = self.rig.data.bones[nm].length
            lowest = 0.10 + (0.03 if i < 3 else 0.0)
            if h.z + d.z * ln < lowest:
                dz = (lowest - h.z) / ln
                dz = max(-0.95, min(0.95, dz))
                horiz = Vector((d.x, d.y, 0.0))
                horiz = horiz.normalized() if horiz.length > 1e-6 else Vector((back.x, back.y, 0.0)).normalized()
                d = horiz * math.sqrt(1.0 - dz * dz) + Z * dz
            want = RUN.bone_frame(h, d, left)
            basis[nm] = ps.basis_for(nm, want, pose)
        pose = ps.fk(basis)
        # the paws (pose_at's way)
        toes = {}
        for limb in LIMBS:
            q = P["paws"][limb]
            sd = SD[limb]
            hind = HIND[limb]
            h = math.radians(q["heading"])
            tg = Vector((-math.sin(h), -math.cos(h), 0.0))      # heading 0: -Y; + to the left (+X)
            nrm = Z
            mtp = q["at"]
            long_bone = "foot_" + sd if hind else "hand_" + sd
            toe_bone = "toe_" + sd if hind else "finger_" + sd
            length = self.rig.data.bones[long_bone].length
            ang = math.radians(q["ang"])
            top = mtp + (nrm * math.cos(ang) - tg * math.sin(ang)) * length
            tgt = ("ik_foot_" if hind else "ik_hand_") + sd
            want_t = RUN.bone_frame(top, mtp - top)
            basis[tgt] = ps.basis_for(tgt, want_t, pose)
            flat = (tg * math.cos(math.radians(14.0)) - nrm * math.sin(math.radians(14.0))).normalized()
            hang = (mtp - top).normalized()
            toe_dir = (flat * (1.0 - q["curl"]) + hang * q["curl"]).normalized()
            want_toe = RUN.bone_frame(mtp, toe_dir)
            basis[toe_bone] = (want_t @ ps.rest[long_bone].inverted() @ ps.rest[toe_bone]).inverted() @ want_toe
            toes[limb] = mtp.copy()
        return basis, toes


# ------------------------------------------------------------------ evaluating the skinned mesh (contact, checks)

class Skin:
    def __init__(self, rig, low):
        self.rig, self.low = rig, low
        names = [g.name for g in low.vertex_groups]
        n = len(low.data.vertices)
        best = np.zeros(n)
        who = np.full(n, -1)
        for v in low.data.vertices:
            for g in v.groups:
                if g.weight > best[v.index]:
                    best[v.index], who[v.index] = g.weight, g.group
        part = np.array([names[i] if i >= 0 else "" for i in who])
        self.leg = np.array([any(p.startswith(b) for b in LEG_BONES) for p in part])
        self.tail = np.array([p.startswith("tail") for p in part])
        self.head = np.array([p in ("head", "jaw", "ear_l", "ear_r") for p in part])
        self.torso = ~(self.leg | self.tail | self.head)
        rest_y = np.array([v.co.y for v in low.data.vertices])
        self.front = self.torso & (rest_y < -0.1)
        self.rear = self.torso & (rest_y > 0.1)
        self.upper = np.array([p.startswith(("upperarm", "forearm", "thigh", "shin")) for p in part])
        self.paw = np.array([p.startswith(("toe", "finger", "hand", "foot")) for p in part])
        self.limb = {limb: np.array([p in ["%s_%s" % (b, SD[limb]) for b in (("thigh", "shin", "foot", "toe") if HIND[limb]
                                                                         else ("upperarm", "forearm", "hand", "finger"))]
                                     for p in part]) for limb in LIMBS}

    def pose(self, basis):
        for nm in ANIMATED:
            pb = self.rig.pose.bones[nm]
            pb.rotation_mode = "QUATERNION"
            pb.matrix_basis = basis.get(nm, Matrix.Identity(4))
        bpy.context.view_layer.update()

    def points(self, basis):
        self.pose(basis)
        dg = bpy.context.evaluated_depsgraph_get()
        ev = self.low.evaluated_get(dg)
        me = ev.to_mesh()
        co = np.zeros(len(me.vertices) * 3)
        me.vertices.foreach_get("co", co)
        ev.to_mesh_clear()
        co = co.reshape(-1, 3)
        mw = np.array(self.low.matrix_world)
        return co @ mw[:3, :3].T + mw[:3, 3]

    def lows(self, basis):
        w = self.points(basis)
        z = w[:, 2]
        out = {"torso": float(z[self.torso].min()), "legs": float(z[self.leg & ~self.paw].min()),
               "paws": float(z[self.paw].min()), "tail": float(z[self.tail].min()), "head": float(z[self.head].min())}
        out["front"] = float(z[self.front].min())
        out["rear"] = float(z[self.rear].min())
        for limb in LIMBS:
            m = self.limb[limb]
            i = int(np.argmin(np.where(m, z, 1e9)))
            out[limb] = float(z[i])
            out[limb + "_upper"] = bool(self.upper[i])
        return out


def settle_limbs(builder, skin, P, clear=0.004, iters=3, only_up=False):
    """Each paw's toe joint moved up or down until its limb's lowest vertex is `clear` over the ground (a paw standing
    on it, a foreleg lying on it); only_up: never pulled down (a paw in the air stays up)."""
    for _ in range(iters):
        basis, _ = builder.build(P)
        low = skin.lows(basis)
        moved = False
        lift = {"F": 0.0, "H": 0.0}
        for limb in LIMBS:
            dz = clear - low[limb]
            if only_up and dz <= 0.0:
                continue
            if abs(dz) > 0.002:
                if low[limb + "_upper"] and dz > 0.0:
                    # an elbow or a knee under the ground: the girdle up, not the paw
                    g = "H" if HIND[limb] else "F"
                    lift[g] = max(lift[g], dz)
                    continue
                q = P["paws"][limb]
                P["paws"][limb] = dict(q, at=q["at"] + Vector((0.0, 0.0, dz)))
                moved = True
        if lift["F"] > 0.0:
            P["sh"] = P["sh"] + Vector((0.0, 0.0, lift["F"]))
            moved = True
        if lift["H"] > 0.0:
            P["hip"] = P["hip"] + Vector((0.0, 0.0, lift["H"]))
            moved = True
        if not moved:
            break
    return P


def settle(builder, skin, P, belly=0.012, rear=None, iters=4):
    """Lower (or raise) the body until its chest's lowest vertex is `belly` over the ground (and its hind belly's
    `rear`, when given: the girdles move apart; else together)."""
    for _ in range(iters):
        basis, _ = builder.build(P)
        low = skin.lows(basis)
        df = belly - low["front"]
        dr = df if rear is None else rear - low["rear"]
        if abs(df) < 0.002 and abs(dr) < 0.002:
            break
        P["hip"] = P["hip"] + Vector((0.0, 0.0, dr))
        P["sh"] = P["sh"] + Vector((0.0, 0.0, df))
    return P


# ------------------------------------------------------------------ the key poses

def base_pose():
    """Standing at rest, as the rig is (the girdles where they are, the paws under them)."""
    return {
        "hip": V(0.0, 0.92, 1.10), "sh": V(-0.017, -0.97, 1.00), "roll": 0.0,
        "spine": [(0.0, 0.0)] * 4, "scap": {"l": 0.0, "r": 0.0},
        "look": V(0.0, -2.6, 0.9), "tilt": 0.0, "nod": 0.0, "jaw": 2.0, "ears": (0.0, 0.0),
        "tail": tail((10, 8, 4, 0, -4, -8), (0, 2, 4, 6, 8, 10)), "poles": {},
        "paws": {"LF": paw(0.30, -0.95, 30.0), "RF": paw(-0.30, -0.95, 30.0),
                 "LH": paw(0.33, 0.95, 45.0), "RH": paw(-0.33, 0.95, 45.0)},
    }


def stalk_pose():
    """Crouched on the hill top, aiming down the bank: shoulders low and pushed forward, elbows up, the rump higher, the
    hind paws gathered under it, the head low and level, eyes on the meat going down; the tail low behind, tip up."""
    P = base_pose()
    P.update({
        "hip": V(0.0, 0.70, 0.84), "sh": V(0.0, -0.93, 0.58), "roll": 0.0,
        "spine": [(-4.0, 0.0), (6.0, 0.0), (4.0, 0.0), (2.0, 0.0)], "scap": {"l": 12.0, "r": 12.0},
        "look": V(0.0, -3.4, 0.55), "tilt": 0.0, "nod": -6.0, "jaw": 1.0, "ears": (10.0, 10.0),
        "tail": tail((30, 22, 8, 0, -12, -35), (0, -3, -6, -6, -4, 0)),
        "paws": {"LF": paw(0.30, -1.22, 55.0), "RF": paw(-0.30, -1.18, 55.0),
                 "LH": paw(0.34, 0.50, 62.0), "RH": paw(-0.34, 0.46, 62.0)},
    })
    return P


def lie_pose():
    """Flat on its belly at the rail, the forelegs out ahead, the hind legs folded along its sides, the head down at the
    meat between its paws (the sphinx). 12-22, no longer beside the rail but head-on to it: level, the hind legs crouched
    under it as on the hill top - folded out along its sides, the thighs stood up out of the rump."""
    P = base_pose()
    P.update({
        "hip": V(0.0, 0.80, 0.60), "sh": V(0.0, -0.96, 0.46), "roll": 0.0,
        "spine": [(2.0, 0.0), (-2.0, 0.0), (0.0, 0.0), (0.0, 0.0)], "scap": {"l": -6.0, "r": -6.0},
        "look": MEAT_RAIL, "tilt": 0.0, "nod": 0.0, "jaw": 18.0, "ears": (6.0, 6.0),
        "tail": tail((36, 28, 14, 3, -4, -12), (0, 5, 12, 20, 28, 34)),
        "paws": {"LF": paw(0.25, -1.50, 86.0, 4.0, 0.075), "RF": paw(-0.25, -1.46, 86.0, -4.0, 0.075),
                 "LH": paw(0.36, 0.52, 70.0, -4.0), "RH": paw(-0.36, 0.50, 70.0, 4.0)},
        "poles": {"pole_leg_l": V(0.25, -0.05, 0.10), "pole_leg_r": V(-0.25, -0.05, 0.10),
                  "pole_arm_l": V(0.06, 0.10, -0.25), "pole_arm_r": V(-0.06, 0.10, -0.25)},
    })
    return P


def eat_top_pose():
    """Half down on the hill top: the forearms flat (a paw on the meat), the hind legs crouched under, the head down at
    the meat - eating, ready to get up and turn."""
    P = base_pose()
    P.update({
        "hip": V(0.0, 0.78, 0.66), "sh": V(0.0, -0.96, 0.50), "roll": 0.0,
        "spine": [(-2.0, 0.0), (4.0, 0.0), (2.0, 0.0), (0.0, 0.0)], "scap": {"l": -4.0, "r": -4.0},
        "look": MEAT_TOP, "tilt": 0.0, "nod": 0.0, "jaw": 16.0, "ears": (4.0, 4.0),
        "tail": tail((35, 25, 10, 0, -8, -20), (0, -6, -14, -22, -28, -30)),
        "paws": {"LF": paw(0.24, -1.42, 84.0, 4.0, 0.075), "RF": paw(-0.25, -1.40, 84.0, -4.0, 0.075),
                 "LH": paw(0.36, 0.50, 70.0, -4.0), "RH": paw(-0.36, 0.48, 70.0, 4.0)},
        "poles": {"pole_leg_l": V(0.25, -0.05, 0.10), "pole_leg_r": V(-0.25, -0.05, 0.10),
                  "pole_arm_l": V(0.06, 0.10, -0.25), "pole_arm_r": V(-0.06, 0.10, -0.25)},
    })
    return P


def brake_pose():
    """The run's end at the rail: the forelegs thrown out ahead and braced, the hind legs under the body skidding, the
    head up, the body tipping back."""
    P = base_pose()
    P.update({
        "hip": V(0.0, 0.88, 0.84), "sh": V(0.0, -0.92, 0.92), "roll": 0.0,
        "spine": [(4.0, 0.0), (-6.0, 0.0), (-4.0, 0.0), (0.0, 0.0)], "scap": {"l": -14.0, "r": -14.0},
        "look": V(0.0, -2.6, 0.5), "tilt": 0.0, "nod": 0.0, "jaw": 8.0, "ears": (20.0, 20.0),
        "tail": tail((-10, -4, 4, 10, 8, 0), (0, 2, 4, 6, 6, 4)),
        "paws": {"LF": paw(0.28, -1.62, 18.0, 0.0), "RF": paw(-0.28, -1.55, 18.0, 0.0),
                 "LH": paw(0.34, 0.30, 55.0, 0.0), "RH": paw(-0.34, 0.24, 55.0, 0.0)},
    })
    return P


def push_pose():
    """Getting up: the forelegs straight under the shoulders, the chest up, the hind end still down."""
    P = lie_pose()
    P.update({
        "sh": V(0.0, -0.98, 0.92), "roll": 0.0, "scap": {"l": 6.0, "r": 6.0},
        "look": V(-1.6, -2.4, 1.1), "jaw": 4.0, "ears": (0.0, 0.0),
        "spine": [(0.0, 0.0), (-6.0, 0.0), (-4.0, 0.0), (0.0, 0.0)],
    })
    P["paws"] = dict(P["paws"])
    P["paws"]["LF"] = paw(0.28, -1.05, 28.0, 0.0)
    P["paws"]["RF"] = paw(-0.28, -1.02, 28.0, 0.0)
    return P


LIE_REAR = 0.18                              # the lying hind belly over the ground (m): the hips on the folded thighs

# where the meat is in the tiger's frame while it eats (Unity puts the meat model here: TigerMotion's MeatAt)
MEAT_RAIL = V(0.0, -1.78, 0.20)
MEAT_TOP = V(0.0, -1.50, 0.20)                # between the forepaws (12-22: at -1.72 the lump lay in the winch's stand)


# ------------------------------------------------------------------ the clips: params at t (seconds in the stage)

class Clips:
    def __init__(self, builder, skin, run0=None):
        self.b, self.skin = builder, skin
        def ready(P, belly=None, rear=None, rounds=2, iters=4):
            for _ in range(rounds):
                if belly is not None:
                    settle(builder, skin, P, belly=belly, rear=rear, iters=iters)
                settle_limbs(builder, skin, P, iters=4)
            return P
        self.stalk = ready(stalk_pose(), 0.20)
        # lying (12-22 fix): the hind belly 0.18 m up on the folded thighs, as a tiger in the sphinx lies - its back near
        # level (0.92 .. 0.94 m from the loins to the rump against 1.0 .. 1.1 at the shoulders); at 0.012 the hips sank
        # to 0.26 m and the back fell from 1.22 to 0.54 m, the rump flat on the ground
        self.lie = ready(lie_pose(), 0.012, LIE_REAR, rounds=3, iters=10)
        self.eat_top_key = ready(eat_top_pose(), 0.03)
        self.brake = ready(brake_pose())
        push = push_pose()
        push["hip"] = self.lie["hip"].copy()
        push["paws"]["LH"], push["paws"]["RH"] = self.lie["paws"]["LH"], self.lie["paws"]["RH"]
        self.push = ready(push)
        self.stance = ready(self._turn_stance())
        self.stand = ready(self._stand())
        self.run0 = run0                     # the gallop's frame 0 bases (the runs start / end there)

    # -- Wiggle (1 s): crouched, treading with the hind paws, the rump swaying, the tail tip flicking; the last 0.25 s
    #    it gathers (hips down, the hind paws set) to spring into the run
    def wiggle(self, t):
        P = copy(self.stalk)
        f = 3.0                                    # treads a second (the grey rump's 6 Hz was a blur)
        live = ease(t / 0.12) * (1.0 - ease((t - 0.72) / 0.18))
        w = math.sin(2.0 * math.pi * f * t)
        P["hip"] = P["hip"] + V(0.10 * w * live, 0.0, 0.05 * abs(w) * live)
        P["roll"] = -8.0 * w * live
        P["spine"] = [(a, s + (-7.0 * w * live if i < 2 else 0.0)) for i, (a, s) in enumerate(P["spine"])]
        for limb, sgn in (("LH", 1.0), ("RH", -1.0)):
            lift = max(0.0, sgn * w) * live
            P["paws"][limb] = dict(P["paws"][limb], at=P["paws"][limb]["at"] + V(0.0, -0.04 * lift, 0.06 * lift))
        tip = math.sin(2.0 * math.pi * 2.2 * t + 0.6) * ease(t / 0.15)
        P["tail"]["pitch"][5] -= 22.0 * tip
        P["tail"]["pitch"][4] -= 8.0 * tip
        P["tail"]["yaw"][5] += 14.0 * math.sin(2.0 * math.pi * 1.1 * t)
        g = ease((t - 0.75) / 0.25)                # the gather: hips down and back, forelegs set
        P["hip"] = P["hip"] + V(0.0, 0.04 * g, -0.10 * g)
        P["sh"] = P["sh"] + V(0.0, 0.0, 0.04 * g)
        P["ears"] = (10.0 + 12.0 * g, 10.0 + 12.0 * g)
        P["look"] = P["look"] + V(0.0, 0.0, -0.1 * g)
        return P

    # -- EatRail (1.6 s): pinning the meat with the left paw, two tearing bites (the head tilted to the side, carnassials
    #    first), chewing, ears and tail tip alive
    def eat_rail(self, t):
        P = copy(self.lie)
        return self.gnaw(P, t, TIG_EAT_RAIL, MEAT_RAIL, bites=((0.15, 0.80), (0.85, 1.45)))

    def gnaw(self, P, t, length, meat, bites, side=1.0):
        press = ease(t / 0.2) * (1.0 - ease((t - (length - 0.18)) / 0.18))
        lf = P["paws"]["LF"]
        P["paws"]["LF"] = dict(lf, at=lf["at"].lerp(meat + V(0.18, 0.06, -0.06), 0.55 * press), ang=lf["ang"] - 6.0 * press)
        rest_jaw = P["jaw"]
        tilt, pull, jaw = 0.0, 0.0, rest_jaw
        for n, (a, b) in enumerate(bites):
            if a <= t <= b:
                u = (t - a) / (b - a)
                sgn = side if n % 2 == 0 else -side
                tilt = sgn * 28.0 * math.sin(math.pi * min(1.0, u / 0.85))
                pull = math.sin(math.pi * u) ** 2               # the tear: head back and up, the paw holding
                open_ = 28.0 * math.sin(math.pi * min(1.0, u / 0.25)) if u < 0.25 else 0.0     # opens to bite in
                chew = 12.0 * math.sin(2.0 * math.pi * 3.0 * (u - 0.4)) ** 2 if u > 0.4 else 0.0
                jaw = rest_jaw - 8.0 * ease(u / 0.3) * (1.0 - ease((u - 0.85) / 0.15)) + open_ + chew
        P["tilt"] = tilt
        P["jaw"] = jaw
        P["look"] = meat + V(0.0, 0.12 * pull, 0.10 * pull)
        P["nod"] = -10.0 * pull
        P["sh"] = P["sh"] + V(0.0, 0.03 * pull, 0.015 * pull)
        P["ears"] = (6.0 + 18.0 * pull, 6.0 + 18.0 * pull)
        # the tail tip's swing eased in and out over the first and last 0.25 s (12-22: it began at -3.8 deg on the tail's
        # fifth bone and ended at +6.7 on its tip, a frame's flick against the clips before and after)
        swing = ease(t / 0.25) * (1.0 - ease((t - (length - 0.25)) / 0.25))
        P["tail"]["yaw"][5] += swing * 18.0 * math.sin(2.0 * math.pi * 0.9 * t)
        P["tail"]["yaw"][4] += swing * 8.0 * math.sin(2.0 * math.pi * 0.9 * t - 0.5)
        return P

    # -- EatTop (1.4 s): eating crouched on the top (0.9 s), then up and round to its right on the spot in 0.5 s - the
    #    mover turns the body, the paws step so each one stands still on the ground while it is down - ending crouched
    #    for the wiggle
    def eat_top(self, t):
        if t < TIG_EAT_TOP - EAT_TOP_TURN:
            eating = TIG_EAT_TOP - EAT_TOP_TURN
            P = self.gnaw(copy(self.eat_top_key), t, eating, MEAT_TOP, bites=((0.08, 0.72),), side=-1.0)
            k = ease((t - 0.72) / 0.18)              # up off the meat to turn
            if k > 0.0:
                stance = self.turn_stance()
                G, P = P, mix(P, stance, k)
                # 12-22: the forepaws step off the meat to the turn's stance one after the other, lifted - mixed, they slid
                # along the ground (the right one 0.11 m in a frame)
                for limb, a in (("RF", 0.72), ("LF", 0.78)):
                    u = min(1.0, max(0.0, (t - a) / 0.12))
                    put = self.gnaw(copy(self.eat_top_key), a, eating, MEAT_TOP, bites=((0.08, 0.72),), side=-1.0)["paws"][limb]
                    pa = mix(put, stance["paws"][limb], ease(u))
                    P["paws"][limb] = dict(pa, at=pa["at"] + V(0.0, 0.0, 0.12 * math.sin(math.pi * u)))
            return P
        s = t - (TIG_EAT_TOP - EAT_TOP_TURN)
        return self.turn_round(s)

    def _stand(self):
        stand = copy(self.push)
        stand["hip"] = V(0.0, 0.90, 0.92)
        stand["sh"] = V(0.0, -0.96, 0.92)
        stand["paws"] = dict(stand["paws"])
        stand["paws"]["LH"] = paw(0.33, 0.70, 50.0)
        stand["paws"]["RH"] = paw(-0.33, 0.62, 50.0)
        stand["tail"] = tail((-5, 0, 4, 6, 4, 0), (0, 4, 8, 10, 10, 8))
        stand["poles"] = {}
        stand["look"] = V(0.0, -2.8, 1.0)            # ahead, as the gallop's head
        return stand

    def turn_stance(self):
        return copy(self.stance)

    def _turn_stance(self):
        P = copy(self.stalk)
        P["hip"] = P["hip"] + V(0.0, 0.0, 0.10)
        P["sh"] = P["sh"] + V(0.0, 0.0, 0.16)
        P["look"] = V(-2.6, -0.4, 0.6)            # into the turn, to its right
        P["paws"] = {"LF": paw(0.30, -1.00, 35.0), "RF": paw(-0.30, -1.00, 35.0),
                     "LH": paw(0.34, 0.62, 55.0), "RH": paw(-0.34, 0.60, 55.0)}
        return P

    def host_turn(self, s):
        """The mover's turn so far (deg, to its right) s seconds into EatTop's last 0.5 s."""
        return 180.0 * ease(s / EAT_TOP_TURN)

    def turn_round(self, s):
        P = mix(self.turn_stance(), self.stalk, ease((s - 0.30) / 0.20))
        th = self.host_turn(s)
        # each paw's steps: (lift, land) times in the turn; between steps it stands where it was put, on the ground the
        # mover is turning under the body (so here it turns back by the mover's angle)
        steps = {"RF": ((0.00, 0.13), (0.22, 0.35)), "LF": ((0.08, 0.21), (0.30, 0.43)),
                 "LH": ((0.05, 0.19), (0.25, 0.40)), "RH": ((0.14, 0.28), (0.34, 0.48))}
        start, end = self.turn_stance()["paws"], self.stalk["paws"]

        def layout(limb, s_at):
            return mix(start[limb], end[limb], ease((s_at - 0.30) / 0.20))["at"]

        def in_body(world, th_now):
            return world_to_body(world, th_now)

        for limb, sp in steps.items():
            # footprints in the ground's frame (the one before the turn), placed where the body wanted them when landing
            # each landing is aimed where the body will be when this paw next lifts (the last one: the end of the
            # turn), so it stands still on the ground and is where the wiggle wants it when the turn is done
            prints = [body_to_world(layout(limb, 0.0), 0.0)]
            for n, (a, b) in enumerate(sp):
                nxt = sp[n + 1][0] if n + 1 < len(sp) else EAT_TOP_TURN
                prints.append(body_to_world(layout(limb, nxt), self.host_turn(nxt)))
            where = prints[0]
            for n, (a, b) in enumerate(sp):
                if s >= b:
                    where = prints[n + 1]
                elif a < s < b:
                    u = (s - a) / (b - a)
                    where = prints[n].lerp(prints[n + 1], ease(u)) + V(0.0, 0.0, 0.14 * math.sin(math.pi * u))
                    break
                else:
                    break
            local = in_body(where, th)
            P["paws"][limb] = dict(P["paws"][limb], at=local)
        P["look"] = body_to_world(V(-2.2, -1.2, 0.7), 0.0).lerp(V(0.0, -3.4, 0.55), 0.0)
        P["look"] = in_body(body_to_world(V(-2.6, -0.4, 0.6), 0.0), th).lerp(self.stalk["look"], ease((s - 0.2) / 0.3))
        P["tail"]["yaw"] = [y + 30.0 * math.sin(math.pi * min(1.0, s / EAT_TOP_TURN)) * (i / 5.0) for i, y in
                            enumerate(P["tail"]["yaw"])]
        return P


    # -- 12-22, out of the user's look in Unity: the catches and the turn at the rail. Each paw stands still on the
    #    ground while it is down - the mover carries the body over it (ahead in a catch, round in the turn) and the paw is
    #    turned and carried back in the body's frame by as much; it steps when the clip says, landing where the body will
    #    want it when it next lifts (or at the clip's end).
    def stepped(self, P, t, steps, layout, host, lift=0.14):
        for limb, sp in steps.items():
            th0, x0 = host(0.0)
            prints = [to_ground(layout(limb, 0.0)["at"], th0, x0)]
            for n, (a, b) in enumerate(sp):
                nxt = sp[n + 1][0] if n + 1 < len(sp) else self.clip_end
                th, x = host(nxt)
                prints.append(to_ground(layout(limb, nxt)["at"], th, x))
            where = prints[0]
            for n, (a, b) in enumerate(sp):
                if t >= b:
                    where = prints[n + 1]
                elif a < t < b:
                    u = (t - a) / (b - a)
                    where = prints[n].lerp(prints[n + 1], ease(u)) + V(0.0, 0.0, lift * math.sin(math.pi * u))
                    break
                else:
                    break
            th, x = host(t)
            want = layout(limb, t)
            P["paws"][limb] = dict(want, at=to_body(where, th, x))
        return P

    def layout_of(self, keys):
        """layout(limb, t): the paws' keyed layout (the poses' paws at their times, each span eased)."""
        def layout(limb, t):
            return keyed([(k, p["paws"][limb]) for k, p in keys], t)
        return layout

    def bite(self, t, at, open_=30.0, close=8.0, hold=None, rest=None):
        """The jaw over a bite at `at` s: opening over the 0.12 s before, snapping shut over 0.05 s, then to `hold`."""
        u = (t - (at - 0.12)) / 0.12
        if u < 0.0:
            return rest
        if u < 1.0:
            return rest + (open_ - rest) * ease(u)
        u = (t - at) / 0.05
        if u < 1.0:
            return open_ + (close - open_) * ease(u)
        return close + ((hold if hold is not None else close) - close) * ease((t - at - 0.05) / 0.12)

    # -- Catch (0.45 s): the run's end at the meat on its line by the rail - braking (in at CATCH_V, stopped CATCH_SLIDE
    #    on), the forelegs braced out ahead, the head reaching down and biting it, then down flat on its belly over it
    def catch(self, t):
        self.clip_end = TIG_CATCH
        host = lambda s: (0.0, slid(s, CATCH_V, CATCH_SLIDE))
        meat = MEAT_RAIL + V(0.0, -(CATCH_SLIDE - slid(t, CATCH_V, CATCH_SLIDE)), 0.0)
        reach = copy(self.lie)
        reach["hip"], reach["sh"] = V(0.0, 0.86, 0.78), V(0.0, -0.94, 0.70)
        reach["spine"] = [(6.0, 0.0), (4.0, 0.0), (2.0, 0.0), (0.0, 0.0)]
        reach["roll"] = 0.0
        keys = [(0.0, self.brake), (0.22, mix(self.brake, reach, 0.8)), (TIG_CATCH, self.lie)]
        P = keyed(keys, t)
        P["look"] = mix(self.brake["look"], meat, ease(t / 0.18))
        P["nod"] = -8.0 * math.sin(math.pi * min(1.0, max(0.0, (t - 0.18) / 0.2)))
        P["jaw"] = self.bite(t, 0.27, open_=30.0, close=10.0, hold=self.lie["jaw"], rest=self.brake["jaw"])
        P["ears"] = (20.0 - 14.0 * ease(t / 0.3), 20.0 - 14.0 * ease(t / 0.3))
        steps = {"LH": ((0.06, 0.22),), "RH": ((0.11, 0.27),), "LF": ((0.20, 0.33),), "RF": ((0.25, 0.38),)}
        return self.stepped(P, t, steps, self.layout_of(keys), host)

    # -- CatchTop (0.4 s): the run up's end on the top - slowing onto the meat stopped there (in at CATCH_TOP_V, stopped
    #    CATCH_TOP_SLIDE on), the head down to it and a bite, crouching over it as EatTop begins
    def catch_top(self, t):
        self.clip_end = TIG_CATCH_TOP
        host = lambda s: (0.0, slid(s, CATCH_TOP_V, CATCH_TOP_SLIDE))
        meat = MEAT_TOP + V(0.0, -(CATCH_TOP_SLIDE - slid(t, CATCH_TOP_V, CATCH_TOP_SLIDE)), 0.0)
        start = mix(self.stand, self.brake, 0.5)
        keys = [(0.0, start), (0.2, mix(start, self.eat_top_key, 0.6)), (TIG_CATCH_TOP, self.eat_top_key)]
        P = keyed(keys, t)
        P["look"] = mix(start["look"], meat, ease(t / 0.15))
        P["jaw"] = self.bite(t, 0.24, open_=28.0, close=10.0, hold=self.eat_top_key["jaw"], rest=start["jaw"])
        P["ears"] = mix(start["ears"], (6.0, 6.0), ease(t / TIG_CATCH_TOP))      # into eating's (gnaw)
        steps = {"LH": ((0.04, 0.18),), "RH": ((0.09, 0.23),), "LF": ((0.15, 0.28),), "RF": ((0.20, 0.33),)}
        return self.stepped(P, t, steps, self.layout_of(keys), host)

    # -- TurnRail (1 s): up off its belly (the forepaws under the shoulders first, then the hind), the meat taken up in
    #    its mouth, round to its right on the spot in quick steps while the mover turns it 180 deg, standing for the
    #    gallop at the end (the gallop takes over over the last 0.1 s)
    def turn_host(self, s):
        return 180.0 * ease((s - TURN_FROM) / TURN_FOR)

    def turn_rail(self, t):
        self.clip_end = TIG_TURN_RAIL
        host = lambda s: (self.turn_host(s), 0.0)
        keys = [(0.0, self.lie), (0.16, self.push), (RISE_FOR + 0.02, self.stance), (TURN_FROM + TURN_FOR, self.stance),
                (TIG_TURN_RAIL, self.stand)]
        P = keyed(keys, t)
        meat = MEAT_RAIL                                     # where it lay; in the mouth from the bite on
        look = mix(meat, V(0.0, -2.0, 1.0), ease((t - 0.14) / 0.12))
        look = mix(look, V(-2.4, -1.2, 0.8), ease((t - 0.24) / 0.12))           # into the turn, to its right
        P["look"] = mix(look, self.stand["look"], ease((t - 0.7) / 0.2))
        P["nod"] = -6.0 * math.sin(math.pi * min(1.0, max(0.0, t / 0.16)))
        P["jaw"] = self.bite(t, 0.12, open_=26.0, close=9.0, hold=11.0, rest=self.lie["jaw"])
        P["ears"] = (6.0 + 2.0 * ease(t / 0.3),) * 2            # from eating's (gnaw: 6 deg) to the gallop's
        P["tail"]["yaw"] = [y + 34.0 * math.sin(math.pi * min(1.0, max(0.0, (t - TURN_FROM) / TURN_FOR))) * (i / 5.0)
                            for i, y in enumerate(P["tail"]["yaw"])]
        steps = {"LF": ((0.02, 0.13), (0.29, 0.40), (0.47, 0.58), (0.65, 0.76)),
                 "RF": ((0.05, 0.16), (0.26, 0.37), (0.44, 0.55), (0.62, 0.73)),
                 "LH": ((0.13, 0.25), (0.33, 0.45), (0.51, 0.63), (0.70, 0.82)),
                 "RH": ((0.16, 0.28), (0.36, 0.48), (0.55, 0.67), (0.74, 0.86))}
        return self.stepped(P, t, steps, self.layout_of(keys), host)


def to_ground(p, th, x):
    """A point in the body's frame (the mover turned th deg to its right and carried x m ahead) in the ground's frame of
    the clip's start."""
    return (Matrix.Rotation(math.radians(-th), 4, "Z") @ p) + V(0.0, -x, 0.0)


def to_body(p, th, x):
    return Matrix.Rotation(math.radians(th), 4, "Z") @ (p - V(0.0, -x, 0.0))


def body_to_world(p, th):
    """A point in the body's frame (the mover turned th deg to its right) in the ground's frame from before the turn."""
    return Matrix.Rotation(math.radians(-th), 4, "Z") @ p


def world_to_body(p, th):
    return Matrix.Rotation(math.radians(th), 4, "Z") @ p


def settle_above(builder, skin, P, above):
    """The crouch: lowest torso vertex `above` over the ground."""
    return settle(builder, skin, P, belly=above)


# (12-22: the skid onto its side, Turn, and the scramble up, Rise, are no longer baked - Catch and TurnRail instead)
CLIPS = (("AN_Tiger_Wiggle", TIG_WIGGLE, "wiggle"), ("AN_Tiger_Catch", TIG_CATCH, "catch"),
         ("AN_Tiger_EatRail", TIG_EAT_RAIL, "eat_rail"), ("AN_Tiger_TurnRail", TIG_TURN_RAIL, "turn_rail"),
         ("AN_Tiger_CatchTop", TIG_CATCH_TOP, "catch_top"), ("AN_Tiger_EatTop", TIG_EAT_TOP, "eat_top"))
# the mover's own turn and carry under each clip (deg to its right, m ahead): the paws that stand must stand still on it
HOSTS = {"catch": lambda s: (0.0, slid(s, CATCH_V, CATCH_SLIDE)),
         "catch_top": lambda s: (0.0, slid(s, CATCH_TOP_V, CATCH_TOP_SLIDE)),
         "turn_rail": lambda s: (180.0 * ease((s - TURN_FROM) / TURN_FOR), 0.0),
         "eat_top": lambda s: (180.0 * ease((s - (TIG_EAT_TOP - EAT_TOP_TURN)) / EAT_TOP_TURN), 0.0)}


def frames(seconds):
    return list(range(0, int(round(seconds * FPS)) + 1))


def clip_params(clips, method, f):
    """One frame's parameters, made safe: no limb and no belly under the ground (pushed up, never pulled down)."""
    P = getattr(clips, method)(f / FPS)
    basis, _ = clips.b.build(P)
    low = clips.skin.lows(basis)
    if low["front"] < -0.004:
        P["sh"] = P["sh"] + V(0.0, 0.0, 0.004 - low["front"])
    if low["rear"] < -0.004:
        P["hip"] = P["hip"] + V(0.0, 0.0, 0.004 - low["rear"])
    settle_limbs(clips.b, clips.skin, P, clear=0.0, iters=2, only_up=True)
    return P


def clip_bases(clips, name, method, f):
    basis, toes = clips.b.build(clip_params(clips, method, f))
    return basis, toes


# ------------------------------------------------------------------ every frame, posed and checked before baking

TOE = {"LF": "finger_l", "RF": "finger_r", "LH": "toe_l", "RH": "toe_r"}
FOLLOWS = (("AN_Tiger_Catch", "AN_Tiger_EatRail"), ("AN_Tiger_EatRail", "AN_Tiger_TurnRail"),
           ("AN_Tiger_CatchTop", "AN_Tiger_EatTop"), ("AN_Tiger_EatTop", "AN_Tiger_Wiggle"))


def basis_diff(a, b):
    worst = 0.0
    for nm in ANIMATED:
        ma, mb = a.get(nm, Matrix.Identity(4)), b.get(nm, Matrix.Identity(4))
        qa, qb = ma.to_quaternion(), mb.to_quaternion()
        ang = math.degrees(qa.rotation_difference(qb).angle)
        ang = min(ang, 360.0 - ang)
        worst = max(worst, ang, 100.0 * (ma.to_translation() - mb.to_translation()).length)
    return worst


def precompute(rig, low, log=print):
    """{clip name: [bases per frame]} for the five clips, with the checks: the lowest belly / limb / tail / head over
    the ground in each clip, how each clip ends against the one that follows it, and in EatTop's turn how far a paw
    standing on the ground moves across it (the mover turning the body over it)."""
    b = Builder(rig)
    skin = Skin(rig, low)
    clips = Clips(b, skin)
    out = {}
    for name, length, method in CLIPS:
        fr = []
        lows = {}
        toes = []
        for f in frames(length):
            basis, _ = clip_bases(clips, name, method, f)
            lw = skin.lows(basis)                 # poses the rig: the toe joints below are the IK's
            for k, v in lw.items():
                if isinstance(v, float):
                    lows[k] = min(lows.get(k, 9.0), v)
            toes.append({limb: rig.pose.bones[TOE[limb]].head.copy() for limb in LIMBS})
            fr.append(basis)
        out[name] = fr
        log("%-18s %3d frames %.2f s; lowest over the ground (m): belly front %.3f rear %.3f, limbs %s, tail %.3f, "
            "head %.3f" % (name, len(fr), length, lows["front"], lows["rear"],
                           " ".join("%s %.3f" % (l, lows[l]) for l in LIMBS), lows["tail"], lows["head"]))
        if method in HOSTS:
            host = HOSTS[method]
            slide = {l: 0.0 for l in LIMBS}
            for f in range(1, len(fr)):
                (th0, x0), (th1, x1) = host((f - 1) / FPS), host(f / FPS)
                for l in LIMBS:
                    a, c = to_ground(toes[f - 1][l], th0, x0), to_ground(toes[f][l], th1, x1)
                    if a.z < PAD + 0.03 and c.z < PAD + 0.03:          # down in both frames
                        d = Vector((a.x - c.x, a.y - c.y, 0.0)).length
                        slide[l] = max(slide[l], d)
            th_end, x_end = host(length)
            log("  %s: a standing paw moves at most (m a frame, on the ground): %s; the mover turns %.0f deg, goes %.2f m" % (
                name, " ".join("%s %.3f" % kv for kv in slide.items()), th_end, x_end))
    for a, c in FOLLOWS:
        log("  %s's last frame against %s's first: %.2f (deg, or cm for places)" % (a, c, basis_diff(out[a][-1], out[c][0])))
    return out


# ------------------------------------------------------------------ stills

def setup_stage():
    bpy.ops.wm.open_mainfile(filepath=RUN.RIG_BLEND)
    rig, low = bpy.data.objects["Tiger rig"], bpy.data.objects["Tiger"]
    hi = bpy.data.objects.get("Tiger hi")
    if hi:
        hi.hide_render = True
    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION"
    return rig, low


def ground_plane(size=10.0):
    bpy.ops.mesh.primitive_plane_add(size=size, location=(0.0, 0.0, 0.0))
    plane = bpy.context.active_object
    plane.data.materials.append(RUN.image_material("bank_ground", (0.70, 0.72, 0.64), (0.62, 0.65, 0.56), cells=10))
    return plane


def meat_ball(at, r=0.2):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=r, location=at)
    ob = bpy.context.active_object
    ob.data.materials.append(RUN.image_material("bank_meat", (0.62, 0.12, 0.10)))
    return ob


VIEWS = {"side": (V(0.0, -0.2, 0.55), (1.0, -0.05, 0.10), 5.0), "front": (V(0.0, -0.6, 0.50), (0.60, -1.0, 0.30), 4.4),
         "right": (V(0.0, -0.2, 0.55), (-1.0, -0.15, 0.12), 5.0)}


def shots(prefix, basis_list, skin, meat=None):
    paths = []
    ball = meat_ball(meat) if meat is not None else None
    for i, basis in enumerate(basis_list):
        skin.pose(basis)
        for v, (tgt, d, size) in VIEWS.items():
            L.look_camera(tgt, d, size=size)
            paths.append(L.shoot(os.path.join(HERE, "stills", "work", "%s_%02d_%s.png" % (prefix, i, v))))
    if ball:
        bpy.data.objects.remove(ball)
    return paths


def main():
    opt = {}
    for a in (_argv[_argv.index("--") + 1:] if "--" in _argv else []):
        k, _, v = a.lstrip("-").partition("=")
        opt[k] = v if v else True
    rig, low = setup_stage()
    b = Builder(rig)
    skin = Skin(rig, low)
    clips = Clips(b, skin)
    L.setup_workbench(560, 360, "TEXTURE", shadows=True)
    ground_plane()
    os.makedirs(os.path.join(HERE, "stills", "work"), exist_ok=True)
    if "keys" in opt:
        keys = [("stalk", clips.stalk), ("brake", clips.brake), ("lie", clips.lie), ("eat_top", clips.eat_top_key),
                ("push", clips.push), ("turn_stance", clips.turn_stance())]
        paths = []
        for nm, P in keys:
            basis, _ = b.build(P)
            low_ = skin.lows(basis)
            L.log("key %-12s lowest (m): %s; hip %s sh %s" % (nm, " ".join("%s %.3f" % kv for kv in low_.items()),
                                                            tuple(round(x, 3) for x in P["hip"]),
                                                            tuple(round(x, 3) for x in P["sh"])))
            paths += shots("bank_key_" + nm, [basis], skin, meat=MEAT_RAIL if nm == "lie" else
                           (MEAT_TOP if nm == "eat_top" else None))
        L.sheet(paths, 6, os.path.join(HERE, "stills", "work", "bank_keys.png"))
    if "clips" in opt:
        for name, length, method in CLIPS:
            fs = frames(length)
            pick = sorted(set([0, len(fs) // 4, len(fs) // 2, (3 * len(fs)) // 4, len(fs) - 1]))
            bl = []
            for f in pick:
                basis, _ = clip_bases(clips, name, method, f)
                bl.append(basis)
            meat = MEAT_RAIL if method in ("eat_rail", "turn", "turn_rail") else (MEAT_TOP if method == "eat_top" else None)
            paths = shots("bank_" + method, bl, skin, meat=meat)
            L.sheet(paths, 3, os.path.join(HERE, "stills", "work", "bank_clip_%s.png" % method))


if __name__ == "__main__":
    main()
