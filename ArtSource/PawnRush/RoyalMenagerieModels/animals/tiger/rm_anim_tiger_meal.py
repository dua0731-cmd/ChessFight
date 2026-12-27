"""rm_anim_tiger_meal.py - the tiger's two meals and its gallop up (R1121, 12-25). The user: "호랑이 애니메이션이 여전히
부자연스러워 1. 고기를 잡고 돌 때 2. 올라갈 때 여전히 느려 보임 ... 모든 건 시간 판정 바꿔도 됨 애니메이션만 최대치로".

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_anim_tiger_meal.py
        -- [--rail] [--top] [--up] [--every=2] [--views=side,front,top] [--check] [--table] [--out=<folder>]

What was wrong: a meal was four clips laid end to end (brake, lie down, get up, turn on the spot) over a mover that
turned the box about its own middle; the legs trod the ground under a stiff trunk. Now a meal is one movement, made in
the ground's frame and only then taken into the mover's:
  the way     the trunk's speed along its heading and its heading, integrated; the girdles hang on it (the hips swing on
              the small circle, the shoulders on the wide one), the spine bends between a pelvis that comes late and a
              chest that goes early, the head earlier still, the tail later still
  the paws    a list of stances (down, up): each is put where its girdle will be over it, and stands there; between
              stances it swings
  the meat    lies where the line left it until the teeth are in it, then hangs from the bite: laid along the ground while
              the mouth is low, off the ground a weight on a hinge (a damped pendulum driven by the head)
  the ends    it begins in the gallop's flight (GATE: no paw on the ground) at the run's speed and ends in the next
              gallop's flight, so nothing is cross-faded and no paw is dragged from one clip's place to the other's
The mover's way (x left, y behind, yaw, how low its box is) and the meat's go to RoyalMenagerieTimes.TigerMoves.cs
(--table), so Unity carries the body exactly as it was made.

Blender here: X the tiger's left, -Y ahead, Z up. The meal's own frame: the lump's middle at the origin, the tiger coming
to it from +Y. Angles are to the tiger's left (+).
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
import rm_anim_tiger_bank as TOP             # noqa: E402
sys.argv = _argv
import rm_anim_lib as L                      # noqa: E402

import bpy                                   # noqa: E402
import numpy as np                           # noqa: E402
from mathutils import Matrix, Quaternion, Vector   # noqa: E402

FPS = 30
LIMBS = TOP.LIMBS
HIND, SD = TOP.HIND, TOP.SD
PAD = RUN.PAD
Z = Vector((0.0, 0.0, 1.0))
ease, V = TOP.ease, TOP.V
GATE = 0.46                                  # the gait's phase at both ends of a meal: the long flight, all paws off
OTHER = {"LF": "RF", "RF": "LF", "LH": "RH", "RH": "LH"}
LEAD = {"LH": 0.00, "RH": 0.10, "RF": 0.50, "LF": 0.62}
# the bite: across the canines, the jaw at GRIP_JAW (TigerMotion.Grip, GripJaw)
GRIP, GRIP_JAW = V(0.0, -1.54, 1.145), 32.0
HEAD_AT = V(0.0, -1.13, 1.393)
# the lump (rm_z1_tigers.py RM_Z1_Meat): its middle 0.3 m up, the bone along its +x, bitten BONE_AT along it, BONE_UP over
LUMP_Z, BONE_AT, BONE_UP, HAM_R = 0.30, 0.42, 0.06, 0.29
SWING_FOLD = (0.46, 0.38)        # a swinging hind leg's thigh to ankle, of its length: where it begins to give, and the least


def clamp(x, a, b):
    return max(a, min(b, x))


def limit(x, most):
    """x, never quite `most`, without a corner."""
    return most * math.tanh(x / most)


class Curve:
    """Keys (t, v) joined by a monotone cubic (Fritsch - Carlson): smooth, never past a key."""
    def __init__(self, *keys):
        self.t = np.array([k[0] for k in keys], float)
        self.v = np.array([k[1] for k in keys], float)
        h = np.diff(self.t)
        d = np.diff(self.v) / h
        m = np.zeros(len(self.t))
        if len(d) > 1:
            for i in range(1, len(d)):
                if d[i - 1] * d[i] > 0.0:
                    w1, w2 = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]
                    m[i] = (w1 + w2) / (w1 / d[i - 1] + w2 / d[i])
        self.m, self.h = m, h

    def __call__(self, t):
        t = clamp(t, self.t[0], self.t[-1])
        i = int(clamp(np.searchsorted(self.t, t, "right") - 1, 0, len(self.h) - 1))
        u = (t - self.t[i]) / self.h[i]
        a, b, h = self.v[i], self.v[i + 1], self.h[i]
        return float(a * (1 + 2 * u) * (1 - u) ** 2 + b * u * u * (3 - 2 * u) + h * (self.m[i] * u * (1 - u) ** 2 + self.m[i + 1] * u * u * (u - 1)))


def way(a):
    """The level way a degrees to the left of straight ahead (-Y)."""
    r = math.radians(a)
    return Vector((math.sin(r), -math.cos(r), 0.0))


def left_of(a):
    r = math.radians(a)
    return Vector((math.cos(r), math.sin(r), 0.0))


def turned(left, up, right):
    """Turned to its left, its nose up, its right side down (deg)."""
    return (Matrix.Rotation(math.radians(left), 3, "Z") @ Matrix.Rotation(math.radians(-up), 3, "X")
            @ Matrix.Rotation(math.radians(-right), 3, "Y"))


def flip(v):
    return Vector((-v.x, v.y, v.z))


def slerp_basis(a, b, k):
    if k <= 0.0:
        return a
    if k >= 1.0:
        return b
    qa, qb = a.to_quaternion(), b.to_quaternion()
    if qa.dot(qb) < 0.0:
        qb.negate()
    return Matrix.Translation(a.to_translation().lerp(b.to_translation(), k)) @ qa.slerp(qb, k).to_matrix().to_4x4()


# ------------------------------------------------------------------ posing: the bank clips' Builder, with a mouth that is put

class Builder(TOP.Builder):
    def __init__(self, rig):
        super().__init__(rig)
        r = self.ps.rest
        self.head_rest = r["head"].to_3x3()
        self.len = {b.name: b.length for b in rig.data.bones}

    def place(self, pose, basis, nm, want):
        basis[nm] = self.ps.basis_for(nm, want, pose)

    def build(self, P, over=None, k=0.0):
        """Bases from P: hip, sh (the girdles' middles), roll, spine ((flex, bend) x 4), scap, head (a function of the neck's
        root: the bite's place and its turned()), jaw, ears, tail (pitch, yaw a segment), paws. over, k: a gallop's bases the
        spine, the neck, the head and the tail are drawn toward."""
        ps = self.ps
        basis = {}

        def soft(nm, m):
            basis[nm] = slerp_basis(m, over.get(nm, Matrix.Identity(4)), k) if over is not None else m
        for nm, (a, s) in zip(TOP.SPINE, P["spine"]):
            soft(nm, RUN.rx(a) @ RUN.rz(s))
        for sd in "lr":
            soft("shoulder_" + sd, RUN.rx(P["scap"][sd]))
        pose0 = ps.fk(basis)
        hip0 = (RUN.head_of(pose0["thigh_l"]) + RUN.head_of(pose0["thigh_r"])) * 0.5
        sh0 = (RUN.head_of(pose0["upperarm_l"]) + RUN.head_of(pose0["upperarm_r"])) * 0.5
        a0 = TOP.body_axes(hip0, sh0, 0.0)
        a1 = TOP.body_axes(P["hip"], P["sh"], P["roll"])
        R = TOP.cols(*a1) @ TOP.cols(*a0).transposed()
        R[3][3] = 1.0
        # the two girdles share what the bent back is short of their places
        short = (P["sh"] - P["hip"]).length - (sh0 - hip0).length
        at = P["hip"] + (P["sh"] - P["hip"]).normalized() * short * 0.5
        body = Matrix.Translation(at) @ R @ Matrix.Translation(-hip0)
        basis["root"] = ps.rest["root"].inverted() @ body @ ps.rest["root"]
        pose = ps.fk(basis)
        # the head: its bite put at a place, turned as asked, the two neck bones bent to it
        nk = RUN.head_of(pose["neck_01"])
        grip, rot = P["head"](nk)
        joint = grip - rot @ (GRIP - HEAD_AT)
        way_, far = joint - nk, self.len["neck_01"] + self.len["neck_02"]
        self.short_of_bite = max(0.0, way_.length - far * 0.998)
        if way_.length > far * 0.998:
            joint = nk + way_.normalized() * far * 0.998
        self._two(pose, basis, "neck_01", "neck_02", "head", joint)
        pose = ps.fk(basis)
        want = (rot @ self.head_rest).to_4x4()
        want.translation = RUN.head_of(pose["head"])
        self.place(pose, basis, "head", want)
        for nm in ("neck_01", "neck_02", "head"):
            soft(nm, basis[nm])
        soft("jaw", RUN.rx(P["jaw"]))
        soft("ear_l", RUN.rx(-P["ears"]))
        soft("ear_r", RUN.rx(-P["ears"]))
        pose = ps.fk(basis)
        self.grip = pose["head"] @ (ps.rest["head"].inverted() @ GRIP)
        self.head_turn = pose["head"].to_3x3() @ self.head_rest.inverted()
        # the tail, each segment along its way, never under the ground
        left, ahead, up = a1
        for i, nm in enumerate(TOP.TAILS):
            pose = ps.fk(basis)
            h = RUN.head_of(pose[nm])
            p, y = math.radians(P["tail"]["pitch"][i]), math.radians(P["tail"]["yaw"][i])
            flat = -ahead * math.cos(y) + left * math.sin(y)
            d = (flat * math.cos(p) - up * math.sin(p)).normalized()
            ln = self.len[nm]
            lowest = 0.12 + (0.03 if i < 3 else 0.0)
            if h.z + d.z * ln < lowest:
                dz = clamp((lowest - h.z) / ln, -0.95, 0.95)
                horiz = Vector((d.x, d.y, 0.0))
                horiz = horiz.normalized() if horiz.length > 1e-6 else -ahead
                d = horiz * math.sqrt(1.0 - dz * dz) + Z * dz
            m = RUN.bone_frame(h, d, left)
            soft(nm, ps.basis_for(nm, m, pose))
        pose = ps.fk(basis)
        # the paws: the heel or wrist over its toes at its angle, given toward the hip where the leg would not reach
        toes, self.gave = {}, {}
        for limb in LIMBS:
            q = P["paws"][limb]
            sd, hind = SD[limb], HIND[limb]
            tg = way(q["heading"])
            mtp = q["at"]
            long_bone, toe_bone = ("foot_" + sd, "toe_" + sd) if hind else ("hand_" + sd, "finger_" + sd)
            up_, lo_ = ("thigh_" + sd, "shin_" + sd) if hind else ("upperarm_" + sd, "forearm_" + sd)
            ln = self.len[long_bone]
            ang = math.radians(q["ang"])
            over_ = (Z * math.cos(ang) - tg * math.sin(ang)) * ln
            hip = RUN.head_of(pose[up_])
            most, least = (self.len[up_] + self.len[lo_]) * 0.992, abs(self.len[up_] - self.len[lo_]) * 1.25 + 0.05
            self.gave[limb] = 0.0
            if hind and q.get("swung"):
                # (12-25, third: swung through under the low hips the leg folded to its end, and its knee whipped round in a frame)
                full_, d_ = self.len[up_] + self.len[lo_], mtp + over_ - hip
                on_, end_ = SWING_FOLD[0] * full_, SWING_FOLD[1] * full_
                if d_.length < on_:
                    to_ = end_ + (on_ - end_) * math.exp(-(on_ - d_.length) / (on_ - end_))
                    mtp = mtp + d_.normalized() * (to_ - d_.length) * ease((mtp.z - PAD - 0.03) / 0.10)
            if (mtp + over_ - hip).length > most:
                full = over_.rotation_difference(hip - mtp)
                lo, hi = 0.0, 1.0
                for _ in range(14):
                    mid = (lo + hi) * 0.5
                    if (mtp + Quaternion().slerp(full, mid) @ over_ - hip).length > most:
                        lo = mid
                    else:
                        hi = mid
                give = Quaternion().slerp(full, hi)
                self.gave[limb] = max(0.0, (mtp + give @ over_ - hip).length - most) + 1e-4 * math.degrees(give.angle)
                over_ = give @ over_
            elif (mtp + over_ - hip).length < least:
                self.gave[limb] = -(least - (mtp + over_ - hip).length)
            top = mtp + over_
            tgt = ("ik_foot_" if hind else "ik_hand_") + sd
            want_t = RUN.bone_frame(top, mtp - top)
            basis[tgt] = ps.basis_for(tgt, want_t, pose)
            flat = (tg * math.cos(math.radians(14.0)) - Z * math.sin(math.radians(14.0))).normalized()
            hang = (mtp - top).normalized()
            toe_dir = (flat * (1.0 - q["curl"]) + hang * q["curl"]).normalized()
            want_toe = RUN.bone_frame(mtp, toe_dir)
            basis[toe_bone] = (want_t @ ps.rest[long_bone].inverted() @ ps.rest[toe_bone]).inverted() @ want_toe
            toes[limb] = mtp.copy()
        return basis, toes

    def _two(self, pose, basis, a, b, c, to):
        """Bones a and b (the neck) bent so c's root comes to `to`, arched upward in the plane it hangs in."""
        pa, pb, pc = (RUN.head_of(pose[n]) for n in (a, b, c))
        ab, bc = (pb - pa).length, (pc - pb).length
        d = to - pa
        far = clamp(d.length, abs(ab - bc) * 1.02 + 1e-4, (ab + bc) * 0.9985)
        w = d.normalized()
        # (12-25: always up. Kept as the neck had it, and turned over where that was down, it whipped round 140 degrees in one
        # frame as the head came up off the meat.)
        side = (Z - w * w.dot(Z)).normalized()

        along = (ab * ab - bc * bc + far * far) / (2.0 * far)
        off = math.sqrt(max(0.0, ab * ab - along * along))
        nb, nc = pa + w * along + side * off, pa + w * far
        q = (pb - pa).rotation_difference(nb - pa)
        want = TOP.rot_about(pa, q.axis, q.angle) @ pose[a]
        self.place(pose, basis, a, want)
        pose.update(self.ps.fk(basis))
        pb, pc = RUN.head_of(pose[b]), RUN.head_of(pose[c])
        q = (pc - pb).rotation_difference(nc - pb)
        want = TOP.rot_about(pb, q.axis, q.angle) @ pose[b]
        self.place(pose, basis, b, want)


# ------------------------------------------------------------------ the gallop up (AN_Tiger_RunUp): in place, on the ground's plane
# The run down's gait (NOTES.md "움직임 연구") driven harder: the back folds and opens twice as far, the hips drive forward
# under it as it folds and are thrown back as it opens, the hind paws push till well behind the hips, the chest goes lower
# than the rump, the neck stretched out after the meat, its mouth open.
UP_STRIDE, UP_DUTY, UP_FLEX, UP_FOLD = 4.25, 0.28, 30.0, 0.13
# (a stride: 3.8 m before the second look of 12-25; a run up is four of them, so they were drawn out by a tenth every time)
UP_ARCH = 0.45                               # folded so much further than it is ever opened: a cat arches more than it sways
UP_HIP, UP_SH, UP_BOB_H, UP_BOB_S = 0.97, 0.90, 0.08, 0.075
UP_AT = {"H": -0.14, "F": -0.05}              # the stance's middle behind (+) its girdle
UP_CLEAR = {"H": 0.32, "F": 0.38}
UP_ANGLE = {"H": (46.0, 20.0, -16.0, 70.0), "F": (38.0, 16.0, -14.0, 82.0)}


def up_paw(limb, ph):
    """A paw of the gallop up at phase ph: (toe joint in the body's frame, angle, curl, down?)."""
    kind = "H" if HIND[limb] else "F"
    td, mid, lo, most = UP_ANGLE[kind]
    u = (ph - LEAD[limb]) % 1.0
    g = RUN.GIRDLE[kind] + UP_AT[kind]
    half = UP_STRIDE * UP_DUTY * 0.5
    if u < UP_DUTY:
        x = u / UP_DUTY
        ang = td + (mid - td) * ease(x / 0.5) if x < 0.5 else mid + (lo - mid) * ease((x - 0.5) / 0.5)
        return V(RUN.PAW_W[limb], g - half + UP_STRIDE * u, PAD), ang, 0.0, True
    x = (u - UP_DUTY) / (1.0 - UP_DUTY)
    # (it leaves the ground at the ground's own speed and comes down on it so: a cubic, not an ease that starts from rest)
    v = -UP_STRIDE * (1.0 - UP_DUTY)
    a, b = half, -half
    y = a * (1 + 2 * x) * (1 - x) ** 2 + b * x * x * (3 - 2 * x) - v * 0.55 * (x * (1 - x) ** 2 + x * x * (x - 1))
    lift = math.sin(math.pi * min(1.0, x ** 0.8))
    ang = lo + (most - lo) * ease(x / 0.45) if x < 0.45 else most + (td - most) * ease((x - 0.45) / 0.55)
    return V(RUN.PAW_W[limb], g + y, PAD + UP_CLEAR[kind] * lift), ang, lift, False


def up_params(ph):
    c = math.cos(2.0 * math.pi * (ph - 0.96))            # 1 gathered, -1 stretched
    F = UP_FLEX
    hip = V(0.0, RUN.GIRDLE["H"] - UP_FOLD * c, UP_HIP - UP_BOB_H * math.cos(2 * math.pi * (ph - 0.20)))
    sh = V(0.0, RUN.GIRDLE["F"] + UP_FOLD * c, UP_SH - UP_BOB_S * math.cos(2 * math.pi * (ph - 0.72)))
    scap = {}
    for limb, sd in (("LF", "l"), ("RF", "r")):
        u = (ph - LEAD[limb]) % 1.0
        scap[sd] = -13.0 + 26.0 * (u / UP_DUTY) if u < UP_DUTY else 13.0 - 26.0 * ease((u - UP_DUTY) / (1 - UP_DUTY))
    nod = math.cos(2.0 * math.pi * (ph - 0.80))          # the head sinks a little as the forepaws take the weight

    def head(nk):
        joint = V(0.0, nk.y - 0.33 - 0.015 * c, 0.55 * nk.z + 0.45 * 1.18 + 0.10 - 0.02 * nod)
        rot = turned(0.0, -9.0 - 3.0 * nod, 0.0)
        return joint + rot @ (GRIP - HEAD_AT), rot
    return {
        "hip": hip, "sh": sh, "roll": 0.0,
        "spine": [(j * F * (c + UP_ARCH), 0.0) for j in (-0.60, 1.02, 0.38, 0.20)], "scap": scap,
        "head": head, "jaw": 13.0 + 3.0 * nod, "ears": 16.0,
        "tail": {"pitch": [-4.0 - 7.0 * i + 13.0 * math.sin(2 * math.pi * (ph - 0.90 - 0.10 * i)) for i in range(6)], "yaw": [0.0] * 6},
        "paws": {limb: dict(zip(("at", "ang", "curl"), up_paw(limb, ph)[:3]), heading=0.0) for limb in LIMBS},
    }


def flipped(P):
    """The pose seen in a mirror: left and right changed (built on the rig as it is, whose two sides are not quite alike)."""
    head = P["head"]

    def head_(nk):
        grip, rot = head(flip(nk))
        rows = [[rot[i][j] * (-1.0 if (i == 0) != (j == 0) else 1.0) for j in range(3)] for i in range(3)]
        return flip(grip), Matrix(rows)
    return dict(P, hip=flip(P["hip"]), sh=flip(P["sh"]), roll=-P["roll"], spine=[(a, -b) for a, b in P["spine"]],
                scap={"l": P["scap"]["r"], "r": P["scap"]["l"]}, head=head_,
                tail={"pitch": P["tail"]["pitch"], "yaw": [-y for y in P["tail"]["yaw"]]},
                paws={l: dict(P["paws"][OTHER[l]], at=flip(P["paws"][OTHER[l]]["at"]), heading=-P["paws"][OTHER[l]]["heading"]) for l in LIMBS})


def up_beats():
    """For Unity (TigerMotion.Beats): each paw's down and up (the clip's phase) and where it is then (m ahead of the middle)."""
    out = {}
    for limb in LIMBS:
        kind = "H" if HIND[limb] else "F"
        g = RUN.GIRDLE[kind] + UP_AT[kind]
        half = UP_STRIDE * UP_DUTY * 0.5
        out[limb] = (LEAD[limb], LEAD[limb] + UP_DUTY, -(g - half), -(g + half))
    return out


class Gaits:
    """The two gallops' poses at a phase, in place: bases, the girdles, the paws."""
    def __init__(self, builder, skin=None):
        self.b, self.skin = builder, skin
        self.clips, self.stills = None, {}
        self.foot = None

    def girdles(self, basis):
        """The girdles' middles as these bases have them."""
        pose = self.b.ps.fk(basis)
        return ((RUN.head_of(pose["thigh_l"]) + RUN.head_of(pose["thigh_r"])) * 0.5,
                (RUN.head_of(pose["upperarm_l"]) + RUN.head_of(pose["upperarm_r"])) * 0.5)

    def still(self, at, other=False):
        """The wiggle clip's pose at `at` s (other: seen in a mirror): bases, girdles, paws."""
        key = (at, other)
        if key not in self.stills:
            if self.clips is None:
                self.clips = TOP.Clips(TOP.Builder(self.b.rig), self.skin)
            P = self.clips.wiggle(at)
            basis = self.clips.b.build(P)[0]             # (as the rig has it; the girdles and the paws as the meal's own side)
            hip, sh = self.girdles(basis)
            P = dict(P, hip=hip, sh=sh, paws={l: dict(P["paws"][l], heading=-P["paws"][l]["heading"], down=True) for l in LIMBS})
            if other:
                P["hip"], P["sh"] = flip(P["hip"]), flip(P["sh"])
                P["roll"] = -P["roll"]
                P["paws"] = {l: dict(P["paws"][OTHER[l]], at=flip(P["paws"][OTHER[l]]["at"]), heading=-P["paws"][OTHER[l]]["heading"]) for l in LIMBS}
            self.stills[key] = (basis, P["hip"], P["sh"], P["paws"], P["roll"])
        return self.stills[key]

    def up(self, ph, other=False):
        """(other: led by the other legs, as the rig has it; the paws as the meal's own side, its left and right changed)"""
        P = up_params(ph)
        basis, _ = self.b.build(flipped(P) if other else P)
        return basis, P["hip"], P["sh"], P["paws"]

    def down(self, ph, other=False):
        if self.foot != other:
            import rm_bake_tiger_clips as BAKE
            BAKE.use_gait(0.0, BAKE.FOOT_MIRROR if other else BAKE.FOOT_LEAD)
            self.foot = other
        s_mid = (ph + 2.0 - RUN.PHI0) * RUN.STRIDE
        basis, state, (hip, sh, _, _) = RUN.pose_at(self.b.ps, s_mid / RUN.TIG_VDOWN)
        back = Matrix.Translation((0.0, s_mid, 0.0))
        rr = self.b.ps.rest["root"]
        basis["root"] = rr.inverted() @ back @ rr @ basis["root"]
        paws = {}
        for limb in LIMBS:
            mtp, ang, curl, _, _ = RUN.paw_state(OTHER[limb] if other else limb, ph + 2.0)
            at = back @ mtp
            paws[limb] = {"at": flip(at) if other else at, "ang": ang, "curl": curl, "heading": 0.0}
        hip, sh = self.girdles(basis)
        return basis, flip(hip) if other else hip, flip(sh) if other else sh, paws


# ------------------------------------------------------------------ a meal

TRUNK = RUN.GIRDLE["H"] - RUN.GIRDLE["F"]                # hip joints to shoulder joints (m)
DT = 1.0 / 480.0


class Meal:
    """One meal from its spec S (RAIL, TOPS below)."""
    def __init__(self, builder, gaits, S, other=False):
        self.b, self.g, self.S, self.other = builder, gaits, S, other
        self.T = S["T"]
        n = int(round((self.T + 0.6) / DT)) + 1
        self.t = np.arange(n) * DT - 0.3                 # (a little before and after, for what leads and lags)
        self.h = np.array([S["turn"](t) for t in self.t])
        if "tread" in S:                                 # (12-25, third: round in its steps' beats, each push of a forepaw a little faster)
            self.h = self.h + np.array([S["tread"][2](t) * math.sin(2.0 * math.pi * (t - S["tread"][0]) / S["tread"][1]) for t in self.t])
        v = np.array([S["go"](t) for t in self.t])
        side = np.array([S["aside"](t) for t in self.t])
        a = np.radians(self.h)
        # the trunk's middle goes ahead at v and, turning, swings round the point S["pivot"] of the trunk ahead of the hips
        # (12-25, second: that point went at v before, and moving forward again it stopped the middle dead before the leap)
        f = np.array([S["pivot"](t) for t in self.t])
        side = side + (0.5 - f) * TRUNK * np.gradient(a, DT)
        self.mx = np.cumsum((v * np.sin(a) + side * np.cos(a)) * DT)
        self.my = np.cumsum((-v * np.cos(a) + side * np.sin(a)) * DT)
        # put so the bite comes to the bone's grip at S["bite"] (without a bite: its middle at the origin as it starts)
        ib = int(round((S.get("bite", 0.0) + 0.3) / DT))
        self.mx -= self.mx[ib]
        self.my += (BONE_AT + S["reach"] if "bite" in S else 0.0) - self.my[ib]
        if "ends" in S:                                  # (12-25, third: where it is at T, come to over the last of the turn - the run after it unchanged)
            x, y, t0, t1 = S["ends"]
            iT, on = int(round((self.T + 0.3) / DT)), np.array([ease((t - t0) / (t1 - t0)) for t in self.t])
            self.mx, self.my = self.mx + on * (x - self.mx[iT]), self.my + on * (y - self.my[iT])
        w = np.gradient(self.h, DT)                      # deg/s
        k = np.exp(-0.5 * (np.arange(-60, 61) * DT / 0.045) ** 2)
        self.w = np.convolve(np.pad(w, 60, mode="edge"), k / k.sum(), "valid")
        self.pull_of_meat()
        self.plan_paws()
        self.swing_meat = None

    def pull_of_meat(self):
        """How far the meat in its teeth hangs behind the head's way (deg, + behind a turn to the left), in time: a weight on a
        spring, taken up off the ground by S["weigh"] (12-25, third: the head went round as if it held nothing)."""
        S = self.S
        self.lag = np.zeros(len(self.t))
        if "weigh" not in S:
            return
        looks = self.h + np.array([S["lead"] * self.at(self.w, t + 0.14) + S["look"](t) for t in self.t])
        wn, m, v = 2.0 * math.pi * 1.25, looks[0], 0.0
        for i, t in enumerate(self.t):
            v += (wn * wn * (looks[i] - m) - 2.0 * 0.42 * wn * v) * DT
            m += v * DT
            self.lag[i] = (looks[i] - m) * S["weigh"](t)

    def at(self, arr, t):
        return float(np.interp(t, self.t, arr))

    def mover(self, t):
        """The mover: its middle (x, y) and its heading in the meal's frame."""
        return self.at(self.mx, t), self.at(self.my, t), self.at(self.h, t)

    def frame(self, t):
        x, y, a = self.mover(t)
        return Matrix.Translation((x, y, 0.0)) @ Matrix.Rotation(math.radians(a), 4, "Z")

    def drawn(self, t):
        """The mover's frame as the rig stands in it (the other way round: its mirror image)."""
        x, y, a = self.mover(t)
        if self.other:
            x, a = -x, -a
        return Matrix.Translation((x, y, 0.0)) @ Matrix.Rotation(math.radians(a), 4, "Z")

    def bend(self, t):
        """How far the chest looks ahead of the pelvis (deg, to its left): the chest starts round first and is done first, the hips come
        round after it (S["early"])."""
        return limit(self.S["bend"] * self.at(self.w, t + self.S.get("early", 0.05)), 64.0)

    def girdle(self, kind, t):
        """A girdle's middle on the ground and its own heading."""
        x, y, a = self.mover(t)
        s = -0.5 if kind == "H" else 0.5
        return Vector((x, y, 0.0)) + way(a) * (TRUNK * s), a + self.bend(t) * s

    def phase(self, t, end):
        """The gait's phase near the ends: the run in at its speed, the run out by S["off"]."""
        if end == "in":
            return GATE + self.S["rate_in"] * t
        return self.S["off"](t)

    def plan_paws(self):
        self.stances = {}
        for limb in LIMBS:
            kind = "H" if HIND[limb] else "F"
            out = []
            for st in self.S["paws"][limb]:
                if st[0] in ("start", "end"):            # where the crouch on the top has it
                    t0 = 0.0 if st[0] == "start" else self.T
                    q = self.still(st[0])[3][limb]
                    p = self.frame(t0) @ q["at"]
                    out.append(((-9.0, st[1]) if st[0] == "start" else (st[1], 99.0)) + (Vector((p.x, p.y, 0.0)), self.at(self.h, t0) + q["heading"], q["ang"], p.z))
                    continue
                td, lo, ahead, outw = st[:4]
                tm = st[4] if len(st) > 4 else (td + lo) * 0.5
                p, a = self.girdle(kind, tm)
                w = RUN.PAW_W[limb]
                p = p + way(a) * ahead + left_of(a) * (w + math.copysign(outw, w))
                out.append((td, lo, p, a))
            self.stances[limb] = out

    def still(self, end):
        return self.g.still(1.0 if end == "start" else 0.0, self.other)

    def paw(self, limb, t):
        """(toe joint, angle, curl, heading, down?) in the meal's frame."""
        kind = "H" if HIND[limb] else "F"
        td_, mid, lo_, most = (40.0, 24.0, -10.0, 62.0) if kind == "H" else (34.0, 18.0, -10.0, 74.0)
        low = self.S["crouch_h" if kind == "H" else "crouch_f"](t)
        mid = mid + low
        st = self.stances[limb]
        F = self.frame(t)
        yaw = self.at(self.h, t)

        def stood(s, t):
            td, lo, p, a = s[:4]
            rest, first = (s[4], 0.34) if len(s) > 4 else (mid, 0.10)
            off = min(0.12, lo) if td < 0.0 else 0.12
            ang = rest + (td_ - rest) * (1.0 - ease((t - td) / first)) + (lo_ - rest) * ease((t - (lo - off)) / off) * (lo < self.T + 0.2)
            return p, ang, a
        for i, s in enumerate(st):
            if s[0] <= t < s[1]:
                p, ang, a = stood(s, t)
                return p + Z * (PAD if len(s) == 4 else s[5] + (PAD - s[5]) * (1.0 - ease((t - s[0]) / 0.34))), ang, 0.0, a, True
        nxt = next((s for s in st if s[0] > t), None)
        prev = next((s for s in reversed(st) if s[1] <= t), None)
        if prev is None and nxt is not None and self.S["from"] != "still":   # still in the run's flight: from the gallop's place, carried on
            g = self.g_in(t)["paws"][limb]
            u = clamp(t / max(1e-3, nxt[0]), 0.0, 1.0)
            frm, to = F @ g["at"], nxt[2] + Z * PAD
            p = frm.lerp(to, ease(u))
            p.z = frm.z + (PAD - frm.z) * u * u * (3 - 2 * u)
            return p, g["ang"] + (td_ - g["ang"]) * u, g["curl"] * (1.0 - u), nxt[3] * ease(u), False
        if nxt is None:                                  # off into the next gallop's flight
            g = self.g_out(t)["paws"][limb]
            u = clamp((t - prev[1]) / max(1e-3, self.T - prev[1]), 0.0, 1.0)
            k = ease(min(1.0, u * 1.15))
            to = F @ g["at"]
            p = (prev[2] + Z * PAD).lerp(to, k)
            return p, lo_ + (g["ang"] - lo_) * k, g["curl"] * k, prev[3] + (yaw - prev[3]) * k, False
        u = (t - prev[1]) / (nxt[0] - prev[1])
        far = (nxt[2] - prev[2]).length
        lift = math.sin(math.pi * u ** 0.85)
        high = clamp(0.08 + 0.13 * far, 0.08, 0.24) if kind == "F" else clamp(0.08 + 0.08 * far, 0.08, 0.16)
        p = prev[2].lerp(nxt[2], 0.55 * u + 0.45 * ease(u)) + Z * (PAD + high * lift)
        bent = most * clamp(high / 0.2, 0.55, 1.0)
        ang = lo_ + (bent - lo_) * ease(u / 0.5) if u < 0.5 else bent + (td_ - bent) * ease((u - 0.5) / 0.5)
        return p, ang + low * 0.4, 0.8 * lift * clamp(high / 0.24, 0.3, 1.0), prev[3] + (nxt[3] - prev[3]) * ease(u), False

    def g_in(self, t):
        if self.S["from"] == "still":
            basis, hip, sh, paws, roll = self.still("start")
            return {"basis": basis, "hip": hip, "sh": sh, "paws": paws, "roll": roll}
        ph = self.phase(t, "in")
        basis, hip, sh, paws = (self.g.down if self.S["from"] == "down" else self.g.up)(ph, self.other)
        return {"basis": basis, "hip": hip, "sh": sh, "paws": paws}

    def g_out(self, t):
        if self.S["to"] == "still":
            basis, hip, sh, paws, roll = self.still("end")
            return {"basis": basis, "hip": hip, "sh": sh, "paws": paws, "roll": roll}
        basis, hip, sh, paws = (self.g.down if self.S["to"] == "down" else self.g.up)(self.phase(t, "out"), self.other)
        return {"basis": basis, "hip": hip, "sh": sh, "paws": paws}

    def params(self, t):
        S = self.S
        x, y, a = self.mover(t)
        to_body = self.frame(t).inverted()
        bend = self.bend(t)
        fold = S["fold"](t)
        lag = self.at(self.lag, t)                       # (the meat's weight on its head)
        lead = limit(S["lead"] * self.at(self.w, t + 0.14), 78.0) + S["look"](t) - 0.45 * lag
        lean = S["lean"](t) if "lean" in S else 0.0      # its body over to the inside of the turn, off its paws
        paws = {}
        for limb in LIMBS:
            p, ang, curl, head_, down = self.paw(limb, t)
            paws[limb] = {"at": to_body @ p, "ang": ang, "curl": curl, "heading": head_ - a, "down": down}
            st = self.stances[limb]
            paws[limb]["swung"] = any(one[1] <= t < two[0] for one, two in zip(st, st[1:]))
        # each step carries it (12-25, second): the weight over the paw that stands, the girdle down between two spread paws, the
        # shoulder blade forward with its paw and back over it
        sway, dip, reach = {}, {}, {}
        for kind, l, r in (("H", "LH", "RH"), ("F", "LF", "RF")):
            at = TRUNK * (0.5 if kind == "H" else -0.5)
            for limb in (l, r):
                reach[limb] = limit(at - paws[limb]["at"].y, 0.45)
            sway[kind] = S["sway"] * limit((paws[r]["at"].z - paws[l]["at"].z) / 0.13, 1.0)
            dip[kind] = S["dip"] * min(1.0, (reach[l] ** 2 + reach[r] ** 2) / 0.18)
        hip = V(sway["H"] + 0.7 * lean, TRUNK * 0.5, S["hip"](t) - dip["H"])
        sh = V(sway["F"] + lean, -TRUNK * 0.5, S["sh"](t) - dip["F"])
        # (12-25, second: a spine bone's own z looks down, a hip bone's up. Every turn was bent the wrong way before - the pelvis
        # turned in first, the chest last, the tail ahead of them all - under paws set for the right one.)
        P = {"hip": hip, "sh": sh, "roll": S["roll"](t),
             "spine": [(-0.35 * fold, -0.30 * bend), (0.6 * fold, -0.36 * bend), (0.45 * fold, -0.34 * bend), (0.30 * fold, -0.30 * bend)],
             "scap": {sd: S["scap"](t) - 34.0 * S["blade"](t) * reach[l] for sd, l in (("l", "LF"), ("r", "RF"))},
             "jaw": S["jaw"](t), "ears": S["ears"](t)}
        # the head: the bite on the ground's point, or carried before the chest
        on = S["on"](t) if "on" in S else 0.0
        spot = to_body @ S["spot"](self, t) if on > 0.0 else Vector()
        bow = S.get("bow")
        nose, tilt = S["nose"](t) - 0.12 * abs(lag), S["tilt"](t) + 0.35 * lag
        chest = 0.5 * bend

        def head(nk):
            yaw = lead
            up_ = math.radians(S["neck"](t))
            joint = nk + way(chest + 0.55 * (yaw - chest)) * (0.345 * math.cos(up_)) + Z * (0.345 * math.sin(up_))
            rot = turned(yaw, nose, tilt)
            carried = joint + rot @ (GRIP - HEAD_AT)
            if on <= 0.0:
                return carried, rot
            rot_b = turned(bow[0](t), bow[1](t), bow[2](t))
            q = rot.to_quaternion().slerp(rot_b.to_quaternion(), on).to_matrix()
            # between the two round the neck's root, never straight through the chest (12-25: it folded the neck to a third)
            reach = self.b.len["neck_01"] + self.b.len["neck_02"]
            free, bent_ = joint - nk, spot - q @ (GRIP - HEAD_AT) - nk
            far = free.length + (max(bent_.length, 0.82 * reach) - free.length) * on
            joint = nk + free.normalized().slerp(bent_.normalized(), on) * far
            return joint + q @ (GRIP - HEAD_AT), q
        P["head"] = head
        # the tail: each segment looks where the pelvis looked a moment ago, held by its own weight
        yaws, pitches = [], []
        for i in range(6):
            _, back = self.girdle("H", t - S.get("trail", 0.05) * (i + 1))
            yaws.append(-(back - a) * 0.9 + S["wag"](t) * (i / 5.0) * math.sin(2 * math.pi * (0.9 * t - 0.12 * i)))
            pitches.append(S["tail"](t) - 8.0 * i * (S["tail"](t) / 30.0) - 5.0 * i / 5.0)
        P["tail"] = {"pitch": pitches, "yaw": yaws}
        P["paws"] = paws
        return P

    def pose(self, t):
        """(bases, toes, params) at t."""
        P = self.params(t)
        over, k = None, 0.0
        for g, w in ((self.g_in, 1.0 - ease(t / self.S["fade_in"])), (self.g_out, ease((t - (self.T - self.S["fade_out"])) / self.S["fade_out"]))):
            if w > 0.0:
                G = g(t)
                P["hip"], P["sh"] = P["hip"].lerp(G["hip"], w), P["sh"].lerp(G["sh"], w)
                P["roll"] += (G.get("roll", 0.0) - P["roll"]) * w
                over, k = G["basis"], w
        basis, toes = self.b.build(flipped(P) if self.other else P, over, k)
        return basis, toes, P

    # ---- the meat
    def meat_track(self, frames, sub=8):
        """The meat at each frame in the meal's frame: (middle, its bone's way (deg, to the left of the mover's ahead), its bone's
        rise (deg), how much it is the teeth's)."""
        S = self.S
        out = []
        n = (len(frames) - 1) * sub + 1
        ts = [frames[0] / FPS + i / (FPS * sub) for i in range(n)]
        # the bite's place and the head's yaw, frame by frame, then between
        gs, ys = [], []
        for f in frames:
            t = f / FPS
            self.pose(t)
            F = self.drawn(t)
            gs.append(F @ self.b.grip)
            nose = F.to_3x3() @ self.b.head_turn @ Vector((0.0, -1.0, 0.0))
            if self.other:
                gs[-1], nose = flip(gs[-1]), flip(nose)
            ys.append(math.degrees(math.atan2(nose.x, -nose.y)))
        ys = np.degrees(np.unwrap(np.radians(ys)))
        ft = np.array(frames) / FPS
        gx, gy, gz = (np.interp(ts, ft, [g[i] for g in gs]) for i in range(3))
        yw = np.interp(ts, ft, ys)
        # az: the bone's way in the meal's frame. On the ground it lies with its bone to the tiger (180); taken up it swings
        # across the mouth, its ham on the right (the bone's end to the left of the nose), a hinge with a weight on it
        az, vaz, el, vel = 180.0, 0.0, 0.0, 0.0
        dt = 1.0 / (FPS * sub)
        wn = 2.0 * math.pi * 1.55
        x0 = Vector((0.0, 0.0, LUMP_Z))
        last, fall = x0.copy(), 0.0
        for i, t in enumerate(ts):
            held = clamp((t - S["bite"]) / 0.07, 0.0, 1.0)
            if t > S.get("drop", 99.0):                  # let go: it settles where it is, onto the ground
                fall += 9.81 * dt
                last.z = max(LUMP_Z, last.z - fall * dt)
                el += (0.0 - el) * min(1.0, 14.0 * dt)
                if i % sub == 0:
                    out.append([last.copy(), az, el, 0.0, Vector((gx[i], gy[i], gz[i]))])
                continue
            if t > S["bite"]:
                free = S["free"](t)                      # 0 dragged on the ground .. 1 hanging
                want = yw[i] + 90.0 + S["across"](t)
                want_az = 180.0 + (want - 180.0) * S["swung"](t)
                k = wn * wn * (0.8 + 0.6 * free)
                vaz += (k * (want_az - az) - 2.0 * 0.34 * wn * vaz) * dt
                az += vaz * dt
                # the ham on the ground while the mouth is low
                rest = math.degrees(math.asin(clamp((gz[i] - BONE_UP - LUMP_Z) / BONE_AT, -0.3, 1.0)))
                hang = S["hang"](t)
                acc = (gz[min(i + 1, n - 1)] - 2 * gz[i] + gz[max(i - 1, 0)]) / (dt * dt)
                want_el = min(rest, hang)
                vel += (wn * wn * 1.5 * (want_el - el) + 26.0 * free * clamp(acc, -25.0, 25.0) - 2.0 * 0.38 * wn * 1.2 * vel) * dt
                el += vel * dt
                if el > rest:                            # its ham never through the ground
                    el, vel = rest, min(vel, 0.0)
            grip = Vector((gx[i], gy[i], gz[i]))
            last = x0.lerp(grip - meat_axes(az, el) @ Vector((BONE_AT, 0.0, BONE_UP)), held)
            if i % sub == 0:
                out.append([last.copy(), az, el, held, grip])
        return out


def meat_axes(az, el):
    """The meat's own frame (x along its bone, y across, z up) with the bone az to the left of -Y, raised el."""
    a, e = math.radians(az), math.radians(el)
    lvl = way(az)
    x = lvl * math.cos(e) + Z * math.sin(e)
    z = Z * math.cos(e) - lvl * math.sin(e)
    y = z.cross(x)
    m = Matrix.Identity(3)
    for i in range(3):
        m[i][0], m[i][1], m[i][2] = x[i], y[i], z[i]
    return m


def K(v):
    return Curve((0.0, v), (1.0, v))


# ---- at the rail (base: to its left; its mirror to its right). Times in seconds from the run's last flight.
# 12-25, second ("아직도 돌 때 약간 부자연 스러워"): half a second more for the turn. Its shoulders are 1.9 m from its hips: round in 1.1 s
# they went at 5 m/s sideways over paws that stood 0.12 s each, a patter; now 155 deg/s at most, fastest early and opening out into
# the run, on paws that stand 0.2 s.
RAIL = {
    "T": 3.30, "from": "down", "to": "up", "rate_in": 1.35, "bite": 0.30, "reach": 1.33, "letgo": 3.16,
    "fade_in": 0.13, "fade_out": 0.24,
    # the middle's speed ahead (m/s): braked on its forepaws, two hauls back, then round and off
    "go": Curve((-0.3, 6.0), (0.0, 6.0), (0.10, 5.1), (0.20, 3.3), (0.31, 1.45), (0.43, 0.25), (0.52, 0.0), (0.64, 0.0), (0.76, -1.0),
                (0.92, -0.45), (1.02, 0.0), (1.10, 0.0), (1.23, -0.95), (1.37, -0.35), (1.52, 0.75), (1.76, 1.50), (2.06, 1.45), (2.36, 1.35), (2.64, 2.10),
                (2.84, 3.4), (3.02, 4.5), (3.18, 5.3), (3.30, 5.6), (3.6, 6.6)),
    # (12-25, third: hauling, it backs off to the outside, and takes its bow from there - no further out of its line than before)
    "ends": (0.74, 5.49, 1.80, 2.95),
    "aside": Curve((0.60, 0.0), (0.80, -0.50), (1.02, -0.38), (1.24, -0.42), (1.44, -0.17), (1.62, 0.0)),
    # (12-25, third, the user: "아직 돌 때 약간 부자연 스러우니까": it spun on the spot at one speed, its hips thrown out sideways at
    # 1.5 m/s and its hind paws brought together. Round on a bow now, its hips walking the way they look: slowly into it with
    # the haul, fastest in the middle, slower out of it into the run)
    "turn": Curve((-0.3, 0.0), (1.16, 0.0), (1.36, 5.0), (1.60, 24.0), (1.86, 58.0), (2.12, 97.0), (2.38, 133.0), (2.64, 160.0), (2.90, 178.0), (3.12, 187.0), (3.30, 190.0), (3.6, 190.0)),
    "tread": (1.70, 0.39, Curve((1.45, 0.0), (1.75, 1.0), (2.45, 1.0), (2.75, 0.0))),
    "pivot": Curve((-0.3, 0.5), (1.14, 0.5), (1.50, 0.31), (2.50, 0.30), (3.6, 0.25)),
    "bend": 0.32, "early": 0.09, "trail": 0.065, "lead": 0.38, "sway": 0.035,
    "lean": Curve((1.30, 0.0), (1.75, 0.07), (2.10, 0.11), (2.45, 0.09), (2.90, 0.0)),
    "weigh": Curve((1.18, 0.0), (1.45, 1.0), (3.0, 1.0), (3.2, 0.0)), "dip": 0.03, "blade": Curve((0.0, 0.0), (0.3, 1.0), (1.0, 1.0)),
    "look": Curve((1.28, 0.0), (1.50, 12.0), (1.80, 8.0), (2.20, 0.0)),
    # the girdles' height
    "hip": Curve((0.0, 0.95), (0.12, 0.93), (0.26, 0.86), (0.42, 0.90), (0.62, 0.93), (0.80, 0.82), (0.98, 0.92), (1.10, 0.92), (1.30, 0.80), (1.50, 0.78),
                 (1.80, 0.85), (2.14, 0.86), (2.60, 0.89), (2.86, 0.81), (3.08, 0.90), (3.30, 0.98)),
    "sh": Curve((0.0, 0.88), (0.10, 0.80), (0.24, 0.66), (0.40, 0.60), (0.62, 0.62), (0.80, 0.72), (0.98, 0.64), (1.10, 0.63), (1.30, 0.74), (1.52, 0.89),
                (1.80, 0.93), (2.14, 0.89), (2.62, 0.93), (2.82, 0.87), (3.02, 0.97), (3.30, 0.90)),
    "roll": Curve((0.0, 0.0), (1.28, 0.0), (1.62, -9.0), (2.08, -20.0), (2.42, -15.0), (2.80, -4.0), (3.0, 0.0), (3.3, 0.0)),
    "fold": Curve((0.0, 0.0), (0.18, 10.0), (0.40, 4.0), (0.80, 13.0), (1.0, 5.0), (1.34, 15.0), (1.62, 4.0), (2.5, 4.0), (2.86, 18.0), (3.10, -6.0), (3.30, -8.0)),
    "scap": Curve((0.0, 0.0), (0.2, -8.0), (0.5, 6.0), (1.4, 6.0), (1.7, 0.0), (3.3, 0.0)),
    "crouch_h": Curve((0.0, 0.0), (0.3, 8.0), (0.8, 14.0), (1.4, 20.0), (1.8, 12.0), (2.5, 10.0), (2.86, 20.0), (3.06, 0.0), (3.3, 0.0)),
    "crouch_f": Curve((0.0, 0.0), (0.25, 14.0), (0.45, 22.0), (1.2, 18.0), (1.5, 0.0), (3.3, 0.0)),
    "jaw": Curve((0.0, 6.0), (0.10, 16.0), (0.24, 46.0), (0.31, 43.0), (0.36, GRIP_JAW), (0.56, GRIP_JAW), (0.62, 36.0), (0.68, GRIP_JAW), (1.02, GRIP_JAW), (1.08, 37.0),
                 (1.15, GRIP_JAW), (3.155, GRIP_JAW), (3.235, 45.0), (3.265, 43.0), (3.30, 26.0)),
    "ears": Curve((0.0, 0.0), (0.2, 22.0), (0.6, 12.0), (0.85, 24.0), (1.05, 12.0), (1.35, 24.0), (1.8, 10.0), (3.3, 14.0)),
    # the head on the meat (1) or carried (0)
    "on": Curve((0.0, 0.0), (0.05, 0.05), (0.24, 0.94), (0.29, 1.0), (1.16, 1.0), (1.60, 0.0), (3.3, 0.0)),
    # its yaw, nose and tilt on the meat: down over the bone, hauling with a shake of the head
    "bow": (Curve((0.0, 0.0), (0.28, 16.0), (0.56, 14.0), (0.74, -6.0), (0.90, 26.0), (1.04, 10.0), (1.20, 30.0), (1.36, -10.0), (1.5, 10.0)),
            Curve((0.0, -12.0), (0.26, -28.0), (0.42, -34.0), (0.62, -32.0), (0.80, -14.0), (0.98, -28.0), (1.10, -31.0), (1.32, -22.0), (1.55, -6.0)),
            Curve((0.0, 0.0), (0.28, 10.0), (0.60, 6.0), (0.76, 20.0), (0.92, -8.0), (1.06, 8.0), (1.22, 22.0), (1.38, -4.0), (1.5, 8.0))),
    "nose": Curve((0.0, -8.0), (1.22, -14.0), (1.40, -16.0), (1.66, 2.0), (2.0, -8.0), (2.7, -12.0), (3.3, -10.0)),
    "tilt": Curve((0.0, 0.0), (1.3, 6.0), (1.8, 12.0), (2.5, 10.0), (3.0, 6.0), (3.3, 2.0)),
    "neck": Curve((0.0, 8.0), (1.3, 8.0), (1.56, 34.0), (2.0, 20.0), (2.6, 12.0), (3.3, 8.0)),
    "tail": Curve((0.0, -4.0), (0.25, -16.0), (0.6, 14.0), (1.2, 18.0), (1.7, 0.0), (2.6, -4.0), (3.3, -4.0)),
    "wag": Curve((0.0, 0.0), (0.6, 14.0), (1.3, 14.0), (1.6, 0.0), (3.3, 0.0)),
    # the meat: hauled up off the ground, swung across the mouth, hanging
    "free": Curve((0.3, 0.0), (1.2, 0.0), (1.5, 1.0), (3.3, 1.0)),
    "swung": Curve((0.3, 0.0), (0.62, 0.0), (0.92, 0.35), (1.10, 0.38), (1.40, 1.0), (3.3, 1.0)),
    # (hang: how far its ham droops under the bite, deg: level as it swings round the jaw, past its fangs - drooping then, a
    # canine went through the bone (12-25) - then sagging as it is carried, and level again as the line takes it)
    "across": Curve((1.22, 0.0), (1.44, 12.0), (1.74, 0.0)), "hang": Curve((0.0, 8.0), (1.42, 8.0), (1.85, 28.0), (2.80, 28.0), (3.12, 15.0), (3.5, 15.0)),

    "off": Curve((2.5, -0.31), (2.80, -0.06), (2.88, 0.02), (3.30, GATE), (3.6, 0.95)),
    # each paw's stances: down, up, ahead of its girdle, wider than the gallop's track (, when its girdle is over it)
    "paws": {
        "RF": [(0.035, 0.225, 0.30, 0.02), (0.345, 1.20, 0.36, 0.05, 0.62), (1.32, 1.60, 0.18, 0.06), (1.78, 2.00, 0.08, 0.02), (2.17, 2.37, 0.08, 0.02), (2.53, 2.72, 0.08, 0.0), (2.86, 3.01, 0.05, 0.0)],
        "LF": [(0.085, 0.300, 0.22, 0.02), (0.420, 0.98, 0.42, 0.05, 0.62), (1.10, 1.42, 0.28, 0.06, 1.24), (1.59, 1.81, 0.08, 0.06), (1.98, 2.19, 0.08, 0.05), (2.35, 2.55, 0.08, 0.02), (2.71, 2.92, 0.06, 0.0)],
        "LH": [(0.245, 0.66, 0.30, 0.02, 0.45), (0.78, 1.14, 0.10, 0.04, 0.95), (1.28, 1.68, 0.12, 0.05), (1.87, 2.16, 0.06, 0.02), (2.36, 2.62, 0.06, 0.02), (2.83, 3.12, 0.04, 0.0)],
        "RH": [(0.300, 0.81, 0.16, 0.02, 0.50), (0.93, 1.30, 0.02, 0.04, 1.08), (1.46, 1.90, 0.08, 0.05), (2.10, 2.40, 0.05, 0.02), (2.59, 2.78, 0.05, 0.02), (2.92, 3.18, 0.0, 0.0)],
    },
}


def rail_spot(self, t):
    """Where the bite is while the head is on the meat: at the bone where it lies, then shoved on by the way it still has,
    hauled back with the body and up."""
    S = self.S
    bx = BONE_AT - (0.10 * ease((t - S["bite"]) / 0.18))
    back = max(0.0, self.at(self.my, t) - self.at(self.my, S["set"])) if t > S["set"] else 0.0
    side = 0.8 * (self.at(self.mx, t) - self.at(self.mx, S["set"])) if t > S["set"] else 0.0
    z = LUMP_Z + BONE_UP + S["lift"](t)
    return Vector((S["shake"](t) + side, bx + back + S["draw"](t), z))


RAIL["set"] = 0.55
RAIL["lift"] = Curve((0.0, 0.22), (0.22, 0.02), (0.30, 0.0), (0.42, -0.02), (0.62, 0.0), (0.82, 0.17), (0.98, 0.04), (1.10, 0.02), (1.32, 0.30), (1.5, 0.5))
RAIL["draw"] = Curve((0.0, -0.05), (0.3, 0.0), (0.62, 0.0), (0.84, 0.10), (1.02, 0.02), (1.10, 0.0), (1.32, 0.12), (1.5, 0.12))
RAIL["shake"] = Curve((0.0, 0.0), (0.62, 0.0), (0.76, -0.07), (0.92, 0.08), (1.06, 0.0), (1.22, 0.08), (1.36, -0.08), (1.5, 0.0))
RAIL["spot"] = rail_spot


# ---- at the rail, another way (12-25, second: which of the two a tiger does is its turn's own): one long haul with its head
# shaken hard and a short one after it, then round on a wider bow at a quicker walk, all four paws' steps its own, its head carried
# higher. It bites, lets go and leaves at the same times.
RAIL2 = dict(RAIL)
RAIL2.update({
    "go": Curve((-0.3, 6.0), (0.0, 6.0), (0.10, 5.1), (0.20, 3.3), (0.31, 1.45), (0.43, 0.25), (0.52, 0.0), (0.64, 0.0), (0.80, -1.25),
                (0.96, -0.70), (1.09, -0.10), (1.20, -0.50), (1.33, -0.15), (1.48, 0.90), (1.72, 1.60), (2.04, 1.50), (2.34, 1.30), (2.60, 2.00),
                (2.82, 3.5), (3.02, 4.6), (3.18, 5.3), (3.30, 5.6), (3.6, 6.6)),
    "turn": Curve((-0.3, 0.0), (1.10, 0.0), (1.32, 5.0), (1.58, 24.0), (1.86, 58.0), (2.14, 97.0), (2.42, 132.0), (2.68, 157.0), (2.92, 173.5), (3.14, 182.5), (3.30, 185.0), (3.6, 185.0)),
    "ends": (1.15, 5.28, 1.75, 2.95),
    "aside": Curve((0.60, 0.0), (0.80, -0.65), (1.02, -0.50), (1.24, -0.55), (1.42, -0.20), (1.60, 0.0)),
    "tread": (1.62, 0.40, Curve((1.40, 0.0), (1.70, 1.0), (2.45, 1.0), (2.75, 0.0))),
    "pivot": Curve((-0.3, 0.5), (1.08, 0.5), (1.45, 0.31), (2.50, 0.30), (3.6, 0.25)),
    "lean": Curve((1.24, 0.0), (1.70, 0.07), (2.08, 0.10), (2.45, 0.08), (2.90, 0.0)),
    "look": Curve((1.22, 0.0), (1.48, 16.0), (1.80, 10.0), (2.20, 0.0)),
    "hip": Curve((0.0, 0.95), (0.12, 0.93), (0.26, 0.86), (0.42, 0.90), (0.62, 0.93), (0.84, 0.79), (1.05, 0.87), (1.16, 0.88), (1.32, 0.80), (1.52, 0.80),
                 (1.80, 0.86), (2.12, 0.87), (2.60, 0.89), (2.86, 0.81), (3.08, 0.90), (3.30, 0.98)),
    "sh": Curve((0.0, 0.88), (0.10, 0.80), (0.24, 0.66), (0.40, 0.60), (0.62, 0.62), (0.84, 0.75), (1.04, 0.68), (1.16, 0.67), (1.34, 0.77), (1.55, 0.91),
                (1.82, 0.95), (2.14, 0.91), (2.62, 0.94), (2.82, 0.87), (3.02, 0.97), (3.30, 0.90)),
    "roll": Curve((0.0, 0.0), (1.22, 0.0), (1.62, -9.0), (2.08, -18.0), (2.45, -14.0), (2.80, -4.0), (3.0, 0.0), (3.3, 0.0)),
    "fold": Curve((0.0, 0.0), (0.18, 10.0), (0.40, 4.0), (0.84, 16.0), (1.06, 8.0), (1.32, 14.0), (1.62, 4.0), (2.5, 4.0), (2.86, 18.0), (3.10, -6.0), (3.30, -8.0)),
    "jaw": Curve((0.0, 6.0), (0.10, 16.0), (0.24, 46.0), (0.31, 43.0), (0.36, GRIP_JAW), (1.06, GRIP_JAW), (1.12, 38.0),
                 (1.19, GRIP_JAW), (3.155, GRIP_JAW), (3.235, 45.0), (3.265, 43.0), (3.30, 26.0)),
    "bow": (Curve((0.0, 0.0), (0.28, -14.0), (0.58, -12.0), (0.73, 14.0), (0.88, -20.0), (1.03, 16.0), (1.16, -8.0), (1.32, 16.0), (1.5, 12.0)),
            Curve((0.0, -12.0), (0.26, -28.0), (0.44, -35.0), (0.64, -33.0), (0.84, -12.0), (1.03, -21.0), (1.16, -27.0), (1.36, -18.0), (1.55, -6.0)),
            Curve((0.0, 0.0), (0.28, -10.0), (0.60, -6.0), (0.74, 14.0), (0.89, -16.0), (1.04, 14.0), (1.18, 0.0), (1.34, 12.0), (1.5, 8.0))),
    "nose": Curve((0.0, -8.0), (1.22, -14.0), (1.40, -14.0), (1.66, 4.0), (2.0, -4.0), (2.7, -9.0), (3.3, -10.0)),
    "neck": Curve((0.0, 8.0), (1.3, 8.0), (1.56, 37.0), (2.0, 27.0), (2.6, 17.0), (3.3, 8.0)),
    "tail": Curve((0.0, -4.0), (0.25, -16.0), (0.6, 8.0), (1.2, 24.0), (1.7, 8.0), (2.6, 2.0), (3.3, -4.0)),
    "paws": {
        "RF": [(0.035, 0.225, 0.30, 0.02), (0.345, 0.88, 0.40, 0.05, 0.60), (1.02, 1.50, 0.24, 0.06), (1.68, 1.89, 0.08, 0.02), (2.07, 2.27, 0.08, 0.02), (2.45, 2.65, 0.08, 0.0), (2.86, 3.01, 0.05, 0.0)],
        "LF": [(0.085, 0.300, 0.22, 0.02), (0.420, 1.13, 0.38, 0.05, 0.62), (1.28, 1.70, 0.16, 0.06), (1.88, 2.09, 0.08, 0.05), (2.26, 2.47, 0.08, 0.03), (2.66, 2.92, 0.06, 0.0)],
        "LH": [(0.245, 0.68, 0.28, 0.02, 0.45), (0.82, 1.22, 0.10, 0.04, 1.00), (1.38, 1.78, 0.10, 0.05), (1.97, 2.27, 0.06, 0.02), (2.45, 2.66, 0.06, 0.02), (2.83, 3.12, 0.04, 0.0)],
        "RH": [(0.300, 0.90, 0.10, 0.02, 0.52), (1.04, 1.52, 0.06, 0.04, 1.20), (1.70, 2.03, 0.06, 0.04), (2.21, 2.50, 0.05, 0.02), (2.65, 2.79, 0.05, 0.02), (2.92, 3.18, 0.0, 0.0)],
    },
    "lift": Curve((0.0, 0.22), (0.22, 0.02), (0.30, 0.0), (0.42, -0.02), (0.62, 0.0), (0.84, 0.20), (1.04, 0.07), (1.16, 0.04), (1.34, 0.31), (1.5, 0.5)),
    "draw": Curve((0.0, -0.05), (0.3, 0.0), (0.62, 0.0), (0.86, 0.12), (1.08, 0.04), (1.18, 0.02), (1.34, 0.12), (1.5, 0.12)),
    "shake": Curve((0.0, 0.0), (0.62, 0.0), (0.74, 0.07), (0.89, -0.09), (1.04, 0.07), (1.18, 0.0), (1.33, -0.05), (1.5, 0.0)),
})

# ---- on the hill top: braked onto the meat, one haul, round with it, laid down before it, down into the crouch
TOPS = dict(RAIL)
TOPS.update({
    "T": 2.90, "from": "up", "to": "still", "rate_in": 1.58, "bite": 0.30, "fade_in": 0.13, "fade_out": 0.38,
    "go": Curve((-0.3, 6.0), (0.0, 6.0), (0.10, 5.1), (0.20, 3.3), (0.31, 1.45), (0.43, 0.25), (0.52, 0.0), (0.58, 0.0), (0.70, -1.05),
                (0.84, -0.40), (0.96, 0.50), (1.12, 1.30), (1.38, 1.40), (1.68, 1.05), (1.96, 0.55), (2.20, 0.20), (2.40, 0.0), (3.2, 0.0)),
    "turn": Curve((-0.3, 0.0), (0.62, 0.0), (0.82, 5.0), (1.06, 25.0), (1.32, 60.0), (1.58, 99.0), (1.84, 135.0), (2.08, 161.0), (2.28, 176.0), (2.46, 184.0), (2.60, 186.0), (3.2, 186.0)),
    "ends": (0.68, 2.41, 1.40, 2.35),
    "aside": Curve((0.46, 0.0), (0.64, -0.70), (0.80, -0.60), (0.96, -0.40), (1.14, 0.0)),
    "tread": (1.18, 0.39, Curve((0.95, 0.0), (1.25, 1.0), (1.85, 1.0), (2.10, 0.0))),
    "pivot": Curve((-0.3, 0.5), (0.60, 0.5), (0.95, 0.30), (3.2, 0.30)),
    "lean": Curve((0.76, 0.0), (1.20, 0.07), (1.55, 0.11), (1.86, 0.08), (2.20, 0.0)),
    "weigh": Curve((0.62, 0.0), (0.90, 1.0), (2.05, 1.0), (2.30, 0.0)),
    "look": Curve((0.72, 0.0), (0.95, 12.0), (1.25, 8.0), (1.60, 0.0)),
    "hip": Curve((0.0, 0.95), (0.12, 0.93), (0.26, 0.86), (0.42, 0.90), (0.56, 0.92), (0.72, 0.80), (0.92, 0.78), (1.22, 0.85), (1.60, 0.86), (2.10, 0.90), (2.38, 0.88), (2.9, 0.84)),
    "sh": Curve((0.0, 0.88), (0.10, 0.80), (0.24, 0.66), (0.40, 0.60), (0.56, 0.62), (0.74, 0.76), (0.94, 0.89), (1.24, 0.93), (1.60, 0.89), (1.88, 0.91), (2.12, 0.84), (2.36, 0.66), (2.9, 0.58)),
    "roll": Curve((0.0, 0.0), (0.74, 0.0), (1.08, -9.0), (1.53, -20.0), (1.86, -12.0), (2.14, -3.0), (2.32, 0.0), (3.2, 0.0)),
    "fold": Curve((0.0, 0.0), (0.18, 10.0), (0.40, 4.0), (0.76, 14.0), (1.06, 4.0), (1.85, 4.0), (2.3, 8.0), (2.9, 6.0)),
    "scap": Curve((0.0, 0.0), (0.2, -8.0), (0.5, 6.0), (0.84, 6.0), (1.1, 0.0), (2.0, 0.0), (2.5, 12.0), (2.9, 12.0)),
    "blade": Curve((0.0, 0.0), (0.3, 1.0), (2.0, 1.0), (2.5, 0.0), (3.2, 0.0)),
    "crouch_h": Curve((0.0, 0.0), (0.3, 8.0), (0.7, 18.0), (0.95, 18.0), (1.4, 12.0), (2.05, 10.0), (2.54, 24.0), (2.9, 30.0)),
    "crouch_f": Curve((0.0, 0.0), (0.25, 14.0), (0.45, 22.0), (0.7, 14.0), (0.95, 0.0), (2.0, 0.0), (2.38, 25.0), (2.9, 34.0)),
    "jaw": Curve((0.0, 13.0), (0.10, 20.0), (0.24, 46.0), (0.31, 43.0), (0.36, GRIP_JAW), (2.30, GRIP_JAW), (2.40, 44.0), (2.56, 30.0), (2.78, 4.0), (2.9, 1.0)),
    "ears": Curve((0.0, 16.0), (0.2, 22.0), (0.5, 12.0), (0.75, 24.0), (1.1, 10.0), (2.3, 8.0), (2.9, 10.0)),
    "on": Curve((0.0, 0.0), (0.05, 0.05), (0.24, 0.94), (0.29, 1.0), (0.62, 1.0), (1.03, 0.0), (2.9, 0.0)),
    "bow": (Curve((0.0, 0.0), (0.28, 16.0), (0.50, 14.0), (0.66, 28.0), (0.80, -8.0), (0.95, 10.0)),
            Curve((0.0, -12.0), (0.26, -28.0), (0.42, -34.0), (0.54, -32.0), (0.78, -23.0), (1.0, -6.0)),
            Curve((0.0, 0.0), (0.28, 10.0), (0.50, 6.0), (0.66, 22.0), (0.82, -4.0), (0.95, 8.0))),
    "nose": Curve((0.0, -8.0), (0.66, -14.0), (0.84, -16.0), (1.10, 2.0), (1.45, -8.0), (1.94, -14.0), (2.20, -30.0), (2.36, -36.0), (2.54, -26.0), (2.9, -6.0)),
    "tilt": Curve((0.0, 0.0), (0.75, 6.0), (1.2, 12.0), (1.8, 10.0), (2.2, 3.0), (2.9, 0.0)),
    "neck": Curve((0.0, 8.0), (0.74, 8.0), (1.00, 34.0), (1.42, 20.0), (1.94, 4.0), (2.20, -28.0), (2.36, -36.0), (2.56, -18.0), (2.9, 0.0)),
    "tail": Curve((0.0, -4.0), (0.25, -16.0), (0.6, 10.0), (1.0, 0.0), (1.9, -4.0), (2.3, 10.0), (2.9, 28.0)),
    "wag": Curve((0.0, 0.0), (0.6, 10.0), (0.9, 0.0), (2.9, 0.0)),
    "free": Curve((0.3, 0.0), (0.64, 0.0), (0.94, 1.0), (2.08, 1.0), (2.34, 0.0), (3.2, 0.0)),
    "swung": Curve((0.3, 0.0), (0.52, 0.0), (0.88, 1.0), (2.9, 1.0)),
    "across": Curve((0.66, 0.0), (0.90, 14.0), (1.18, 0.0), (1.7, 0.0), (2.02, 0.0), (2.28, 36.0), (3.2, 36.0)),
    "hang": Curve((0.0, 8.0), (0.86, 8.0), (1.30, 28.0), (1.76, 28.0), (2.04, 8.0), (3.2, 8.0)),

    "drop": 2.38,
    "set": 0.52,
    "lift": Curve((0.0, 0.22), (0.22, 0.02), (0.30, 0.0), (0.42, -0.02), (0.54, 0.0), (0.76, 0.26), (0.96, 0.5)),
    "draw": Curve((0.0, -0.05), (0.3, 0.0), (0.54, 0.0), (0.78, 0.12), (0.96, 0.12)),
    "shake": Curve((0.0, 0.0), (0.52, 0.0), (0.66, 0.08), (0.80, -0.08), (0.95, 0.0)),
    "paws": {
        "RF": [(0.035, 0.225, 0.30, 0.02), (0.345, 0.72, 0.36, 0.05, 0.56), (0.86, 1.10, 0.16, 0.06), (1.27, 1.49, 0.08, 0.02), (1.66, 1.88, 0.08, 0.02), ("end", 2.08)],
        "LF": [(0.085, 0.300, 0.22, 0.02), (0.420, 0.90, 0.34, 0.05, 0.62), (1.07, 1.29, 0.08, 0.06), (1.46, 1.68, 0.08, 0.05), (1.86, 2.05, 0.08, 0.02), ("end", 2.24)],
        "LH": [(0.245, 0.62, 0.30, 0.02, 0.45), (0.76, 1.18, 0.12, 0.05), (1.37, 1.65, 0.06, 0.02), (1.85, 2.10, 0.05, 0.02), ("end", 2.31)],
        "RH": [(0.300, 0.78, 0.14, 0.02, 0.50), (0.95, 1.40, 0.10, 0.05), (1.59, 1.89, 0.05, 0.02), ("end", 2.11)],
    },
})

# ---- the spring down: out of the wiggle's gather, thrown off the hind legs, the forepaws reaching, into the run's flight
SPRING = dict(RAIL)
for _k in ("bite", "on", "bow", "spot", "ends", "tread", "lean", "weigh", "early", "trail"):
    SPRING.pop(_k)
SPRING.update({
    "T": 13.0 / 30.0, "from": "still", "to": "down", "fade_in": 0.14, "fade_out": 0.20,
    "go": Curve((-0.3, 0.0), (0.0, 0.0), (0.06, 0.25), (0.14, 1.9), (0.22, 4.2), (0.30, 6.0), (0.37, 7.0), (0.44, 7.5), (0.8, 8.0)),
    "turn": K(0.0), "pivot": K(0.5), "look": K(0.0), "aside": K(0.0),
    "hip": Curve((0.0, 0.74), (0.08, 0.76), (0.20, 0.90), (0.30, 1.00), (0.44, 1.00)),
    "sh": Curve((0.0, 0.62), (0.08, 0.70), (0.18, 0.94), (0.30, 1.06), (0.44, 0.98)),
    "roll": K(0.0), "fold": Curve((0.0, 0.0), (0.10, 6.0), (0.24, -8.0), (0.44, -8.0)),
    "scap": Curve((0.0, 12.0), (0.2, -8.0), (0.44, -12.0)), "crouch_h": Curve((0.0, 30.0), (0.2, 10.0), (0.44, 0.0)), "crouch_f": Curve((0.0, 30.0), (0.1, 10.0), (0.44, 0.0)),
    "jaw": K(4.0), "ears": Curve((0.0, 22.0), (0.44, 8.0)), "nose": Curve((0.0, -8.0), (0.2, -2.0), (0.44, -8.0)), "tilt": K(0.0), "neck": Curve((0.0, 0.0), (0.2, 6.0), (0.44, 10.0)),
    "tail": Curve((0.0, 20.0), (0.2, 6.0), (0.44, -4.0)), "wag": K(0.0),
    "off": Curve((0.0, 0.0), (0.32, 0.29), (0.38, 0.38), (13.0 / 30.0, GATE), (0.8, 1.05)),
    "paws": {"RF": [("start", 0.07)], "LF": [("start", 0.10)], "LH": [("start", 0.33)], "RH": [("start", 0.37)]},
})


# ------------------------------------------------------------------ for Unity: the clips and the tables

MEALS = (("Spring", SPRING), ("Rail", RAIL), ("Rail2", RAIL2), ("Top", TOPS))
SOURCE = "ArtSource/PawnRush/RoyalMenagerieModels/animals/tiger/rm_anim_tiger_meal.py --table"
CS_OUT = os.path.normpath(os.path.join(HERE, "..", "..", "..", "..", "..", "Assets", "Scripts", "PawnRush", "RoyalMenagerieTimes.TigerMoves.cs"))
UP_FRAMES = 16


def low_down(P):
    """How low its box is (MeatLineTiger: 0.45 m at 1) with the girdles there."""
    return clamp((0.93 - 0.5 * (P["hip"].z + P["sh"].z)) / 0.45, 0.0, 0.6)


def unity_clips(rig, skin):
    """name -> bases frame by frame (30 fps), for rm_bake_tiger_clips.py: the gallop up and the meals, each led either way."""
    b = Builder(rig)
    gaits = Gaits(b, skin)
    out = {}
    for name, S in MEALS:
        for suffix, other in (("", False), ("_M", True)):
            meal = Meal(b, gaits, S, other)
            out["AN_Tiger_%s%s" % (name, suffix)] = [meal.pose(f / FPS)[0] for f in range(int(round(meal.T * FPS)) + 1)]
    ups = {}
    for suffix, other in (("", False), ("_M", True)):
        # (frame 0 at the run's own phase there, as the other gallops' clips)
        ups["AN_Tiger_RunUp" + suffix] = [gaits.up((RUN.PHI0 + f / UP_FRAMES) % 1.0, other)[0] for f in range(UP_FRAMES + 1)]
    return out, ups


def gait_beats():
    """Each gallop's paws (left fore, right fore, left hind, right hind; led by the left hind): down and up (its phase), and
    how far ahead of its middle it is then (m) - for the paws' places in Unity (TigerMotion.Gait)."""
    import rm_bake_tiger_clips as BAKE
    out = {}
    for name, slope in (("Run", 0.0), ("RunDown", BAKE.BANK)):
        BAKE.use_gait(slope, BAKE.FOOT_LEAD)

        def at(limb, ph):
            s_mid = (ph + 3.0 - RUN.PHI0) * RUN.STRIDE
            mtp, _, _, down, _ = RUN.paw_state(limb, ph + 3.0)
            return -(BAKE.ground_frame(s_mid, slope).inverted() @ mtp).y, bool(down)
        rows = []
        for limb in LIMBS:
            n = 800
            downs = [at(limb, i / n)[1] for i in range(n)]
            on = next(i for i in range(n) if downs[i] and not downs[i - 1])
            off = next(i for i in range(on, on + n) if not downs[i % n])
            rows.append((on / n, off / n, at(limb, on / n)[0], at(limb, (off - 1) / n)[0]))
        out[name] = rows
    up = up_beats()
    out["RunUp"] = [up[l] for l in LIMBS]
    return out


def write_table(rig, skin, path=CS_OUT):
    b = Builder(rig)
    gaits = Gaits(b, skin)

    def num(x, n):
        t = "%.*f" % (n, x)
        t = t.rstrip("0").rstrip(".") if "." in t else t
        t = "0" if t in ("-0", "") else t
        return (t.replace("0.", ".", 1) if t.startswith(("0.", "-0.")) else t) + "f"

    def nums(v, n):
        return ", ".join(num(x, n) for x in v)
    o = ["namespace ChessFight.PawnRush", "{",
         "    // The royal menagerie's clock (R1121): how a tiger moves in its spring and its two meals. Written by",
         "    // " + SOURCE + " - do not edit.",
         "    // One movement a stage, frame by frame (30 a second), in its own frame: x to the left of the tiger as it comes, y",
         "    // behind it (m), degrees to its left; the meals from the lump's middle, the spring from where it sets off. The body:",
         "    // x, y, its way, how low its box is; the lump: x, y, up (m), its bone's way and rise (degrees). The paws (left fore,",
         "    // right fore, left hind, right hind): down, up (s), x, y - each time one stands. Its other hand is the mirror image.",
         "    public sealed class TigerMove", "    {",
         "        public float length, vIn, vOut, bite, letGo, turnFrom, turnTo;",
         "        public float[] body, lump;",
         "        public float[][] paws;", "    }", "",
         "    public static class TigerMoves", "    {"]
    for name, S in MEALS:
        meal = Meal(b, gaits, S)
        n = int(round(meal.T * FPS))
        body, lump = [], []
        lies = []
        for f in range(n + 1):
            _, _, P = meal.pose(f / FPS)
            lies.append(low_down(P))
            body.append(tuple(meal.mover(f / FPS)) + (lies[-1],))
        if "bite" in S:
            for m, az, el, _, _ in meal.meat_track(list(range(n + 1))):
                lump.append((m.x, m.y, m.z, az, el))
        turns = [t for t in np.arange(0.0, meal.T, 0.01) if abs(meal.at(meal.w, t)) > 30.0]
        o += ["        public static readonly TigerMove %s = new TigerMove" % name, "        {",
              "            length = %s, vIn = %s, vOut = %s, bite = %s, letGo = %s, turnFrom = %s, turnTo = %s," % (nums([meal.T], 4), nums([S["go"](0.0)], 3), nums([S["go"](meal.T)], 3), nums([S.get("bite", 0.0)], 3), nums([S.get("drop", S["letgo"]) if "bite" in S else 0.0], 3),
                                                                             nums([turns[0] if turns else 0.0], 2), nums([turns[-1] if turns else 0.0], 2))]
        for what, rows in (("body", body), ("lump", lump)):
            if not rows:
                o.append("            %s = new float[0]," % what)
                continue
            o.append("            %s = new[]" % what)
            o.append("            {")
            for i in range(0, len(rows), 3):
                o.append("                " + ", ".join(nums(r, 4) for r in rows[i:i + 3]) + ",")
            o.append("            },")
        o.append("            paws = new[]")
        o.append("            {")
        for limb in LIMBS:                               # (the clip's own whole frames in which the paw stands: between frames it is still coming down, or already leaving)
            o.append("                new[] { " + ", ".join(nums((max(-1.0, math.ceil(s_[0] * 30 - 1e-6) / 30), min(99.0, math.floor(s_[1] * 30 + 1e-6) / 30), s_[2].x, s_[2].y), 4)
                                                              for s_ in meal.stances[limb]) + " },")
        o.append("            },")
        o.append("        };")
        o.append("")
    o += ["        // Each gallop's paws (left fore, right fore, left hind, right hind, its left hind leading): down and up in the stride's",
          "        // phase, and how far ahead of its middle it is then (m). A stride's ground as the clip has it.",
          "        public const float Gate = %s, ClipFrom = %s, StrideDown = %s, StrideUp = %s;" % tuple(nums([v], 4) for v in (GATE, RUN.PHI0, RUN.STRIDE, UP_STRIDE))]
    for name, rows in gait_beats().items():
        o.append("        public static readonly float[] %sBeats = { %s };" % (name, ", ".join(nums(r, 4) for r in rows)))
    w0, w1 = (low_down({"hip": gaits.still(a)[1], "sh": gaits.still(a)[2]}) for a in (0.0, 1.0))
    o.append("        public const float Crouch = %s, Gather = %s;     // how low its box is in the wiggle, and gathered at its end" % (nums([w0], 3), nums([w1], 3)))
    o += ["    }", "}"]
    with open(path, "w", encoding="utf-8", newline="") as fh:
        fh.write("\r\n".join(o) + "\r\n")
    print("[meal] wrote", path, len(o), "lines")


# ------------------------------------------------------------------ the preview: the run in, the meal and the run out, one film

def ham(name="ham"):
    """The lump as rm_z1_tigers.py made it, near enough: the ham and its bone along +x, in its own frame (y ahead of z up)."""
    import bmesh
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    prof = [(-0.34, 0.02), (-0.33, 0.16), (-0.27, 0.25), (-0.12, 0.29), (0.04, 0.27), (0.18, 0.19), (0.28, 0.10), (0.33, 0.055), (0.56, 0.045), (0.60, 0.075), (0.64, 0.05), (0.65, 0.01)]
    rings = []
    for x, r in prof:
        z = BONE_UP * clamp((x + 0.1) / 0.4, 0.0, 1.0)
        rings.append([bm.verts.new((x, r * math.cos(2 * math.pi * j / 14), z + r * math.sin(2 * math.pi * j / 14))) for j in range(14)])
    for i in range(len(rings) - 1):
        for j in range(14):
            fc = bm.faces.new((rings[i][j], rings[i][(j + 1) % 14], rings[i + 1][(j + 1) % 14], rings[i + 1][j]))
            fc.material_index = 1 if prof[i][0] >= 0.28 else 0
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.loops.layers.uv.new("UVMap")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.data.materials.append(RUN.image_material("ham_meat", (0.62, 0.12, 0.10)))
    ob.data.materials.append(RUN.image_material("ham_bone", (0.93, 0.88, 0.74)))
    return ob


VIEWS = {"side": ((1.0, 0.0, 0.10), 6.2), "right": ((-1.0, 0.0, 0.10), 6.2), "front": ((0.55, -1.0, 0.22), 5.4), "top": ((0.0, 0.001, 1.0), 6.4),
         "game": ((0.75, 0.9, 0.42), 6.6)}


def film(meal, rig, skin, frames, views, out, name, cols=6, still=None):
    """Pictures of these frames: the tiger where the mover has it; the camera stays with the ground along the way it came."""
    sc = bpy.context.scene
    lump = ham()
    track = meal.meat_track(list(range(0, frames[-1] + 1))) if "bite" in meal.S else None
    os.makedirs(out, exist_ok=True)
    paths = {v: [] for v in views}
    for f in frames:
        t = f / FPS
        basis, _, _ = meal.pose(t)
        skin.pose(basis)
        F = meal.drawn(t)
        rig.matrix_world = F
        lump.hide_render = track is None
        if track:
            m, az, el, held, grip = track[f]
            M = meat_axes(az, el).to_4x4()
            M.translation = m
            if meal.other:
                M = Matrix.Diagonal((-1.0, 1.0, 1.0, 1.0)) @ M @ Matrix.Diagonal((1.0, -1.0, 1.0, 1.0))
            lump.matrix_world = M
        at = F.to_translation()
        for v in views:
            d, size = VIEWS[v]
            L.look_camera(Vector((at.x, at.y - 0.25 * math.cos(math.radians(meal.mover(t)[2])), 0.7)), d, size=size)
            p = os.path.join(out, "f_%s_%s_%03d.png" % (name, v, f))
            L.shoot(p)
            paths[v].append(p)
    for v in views:
        for s in range(0, len(paths[v]), cols * 4):
            L.sheet(paths[v][s:s + cols * 4], cols, os.path.join(out, "%s_%s_%d.png" % (name, v, s // (cols * 4))), gap=3)
        for p in paths[v]:
            os.remove(p)
    rig.matrix_world = Matrix.Identity(4)
    bpy.data.objects.remove(lump)


def check(meal, rig, skin, name):
    """Numbers over the meal: what slides, what gives, what jumps."""
    fr = list(range(0, int(round(meal.T * FPS)) + 1))
    toes0, slide, gave, bones0, fast, low, miss = None, {}, {}, None, [], {}, (0.0, 0.0)
    for f in fr:
        t = f / FPS
        basis, _, P = meal.pose(t)
        g = dict(meal.b.gave)
        short = meal.b.short_of_bite
        if "on" in meal.S and meal.S["on"](t) > 0.99 and short > miss[0]:
            miss = (short, t)
        lw = skin.lows(basis)
        for k in ("front", "rear", "legs", "head", "tail", "LF", "RF", "LH", "RH"):
            if lw[k] < low.get(k, (9, 0))[0]:
                low[k] = (lw[k], t)
        F = meal.drawn(t)
        toes = {l: F @ rig.pose.bones[TOP.TOE[l]].head for l in LIMBS}
        bones = {pb.name: F @ pb.head for pb in rig.pose.bones if not pb.name.startswith(("ik_", "pole_"))}
        down = {l: P["paws"][OTHER[l] if meal.other else l]["down"] for l in LIMBS}
        for l in LIMBS:
            if abs(g[l]) > abs(gave.get(l, (0, 0))[0]):
                gave[l] = (g[l], t)
        if toes0:
            for l in LIMBS:
                if down[l] and down0[l]:
                    d = (toes[l] - toes0[l]).length
                    if d > slide.get(l, (0, 0))[0]:
                        slide[l] = (d, t)
            for n, p in bones.items():
                fast.append(((p - bones0[n]).length * FPS, n, t))
        toes0, down0, bones0 = toes, down, bones
    fast.sort(reverse=True)
    seen, top = set(), []
    for v, n, t in fast:
        if n not in seen:
            seen.add(n)
            top.append("%s %.1f at %.2f" % (n, v, t))
        if len(top) == 8:
            break
    print("[meal] %s: %.2f s, %d frames; standing paws moved at most (m a frame) %s" % (name, meal.T, len(fr), {k: (round(v, 3), round(t, 2)) for k, (v, t) in slide.items()}))
    print("[meal]   legs short / too folded (m) %s; the bite short %.3f at %.2f" % ({k: (round(v, 3), round(t, 2)) for k, (v, t) in gave.items()}, miss[0], miss[1]))
    print("[meal]   lowest %s" % {k: (round(v, 3), round(t, 2)) for k, (v, t) in low.items()})
    print("[meal]   fastest bones (m/s) %s" % "; ".join(top))
    x, y, a = meal.mover(0.0)
    x1, y1, a1 = meal.mover(meal.T)
    print("[meal]   mover from (%.2f, %.2f) %.0f to (%.2f, %.2f) %.0f; nearest the rail y %.2f" % (x, y, a, x1, y1, a1, min(meal.mover(f / FPS)[1] for f in fr)))


def joins(meal, name):
    """How far each end is from the pose it meets (m, the worst bone's head): the gallop at GATE or the crouch."""
    ps = meal.b.ps
    for end, t in (("from", 0.0), ("to", meal.T)):
        mine = ps.fk(meal.pose(t)[0])
        g = (meal.g_in if end == "from" else meal.g_out)(t)["basis"]
        theirs = ps.fk(g)
        off = sorted(((RUN.head_of(mine[n]) - RUN.head_of(theirs[n])).length, n) for n in mine if not n.startswith("pole"))
        print("[meal]   %s its %s (%s): worst bones off %s" % (name, end, meal.S[end], ", ".join("%s %.3f" % (n, d) for d, n in off[-3:])))


def options():
    opt = {}
    for a in (_argv[_argv.index("--") + 1:] if "--" in _argv else []):
        k, _, v = a.lstrip("-").partition("=")
        opt[k] = v if v else True
    return opt


def up_film(builder, rig, skin, views, out, n=12):
    for v in views:
        paths = []
        for i in range(n):
            basis, _ = builder.build(up_params(i / n))
            skin.pose(basis)
            d, size = VIEWS[v]
            L.look_camera(Vector((0.0, -0.25, 0.75)), d, size=5.6)
            p = os.path.join(out, "f_up_%s_%02d.png" % (v, i))
            L.shoot(p)
            paths.append(p)
        L.sheet(paths, 6, os.path.join(out, "up_%s.png" % v), gap=3)
        for p in paths:
            os.remove(p)


def main():
    opt = options()
    rig, low = TOP.setup_stage()
    b = Builder(rig)
    skin = TOP.Skin(rig, low)
    gaits = Gaits(b, skin)
    out = opt.get("out", os.path.join(HERE, "stills", "work"))
    os.makedirs(out, exist_ok=True)
    L.setup_workbench(int(opt.get("w", 330)), int(opt.get("h", 230)), "TEXTURE", shadows=True)
    TOP.ground_plane(16.0)
    views = str(opt.get("views", "side,top")).split(",")
    every = int(opt.get("every", 2))
    if "table" in opt:
        write_table(rig, skin, opt["table"] if isinstance(opt["table"], str) else CS_OUT)
    if "up" in opt:
        up_film(b, rig, skin, views, out)
        print("[meal] beats", up_beats())
    for name, S in (("rail", RAIL), ("rail2", RAIL2), ("top", TOPS), ("spring", SPRING)):
        if name not in opt:
            continue
        meal = Meal(b, gaits, S, "other" in opt)
        check(meal, rig, skin, name)
        joins(meal, name)
        a, z = 0, int(round(meal.T * FPS))
        if isinstance(opt[name], str):
            a, z = (int(x) for x in opt[name].split("-"))
        if "check" not in opt:
            film(meal, rig, skin, list(range(a, z + 1, every)), views, out, name, int(opt.get("cols", 6)))


if __name__ == "__main__":
    main()
