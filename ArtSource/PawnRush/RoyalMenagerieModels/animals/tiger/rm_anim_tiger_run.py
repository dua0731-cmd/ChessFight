"""rm_anim_tiger_run.py - the tiger's sprint down the bank on the map's own clock (R1121, beat 1), the first motion test.

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_anim_tiger_run.py
        -- [--line=0..3] [--check] [--video] [--stills] [--save]

Opens rm_anim_tiger.blend (rm_anim_tiger.py makes it) and keys one run down (RoyalMenagerieTimes.Tiger, TigerDoes.Down):
the body's middle goes from TigTop to TigStop along line k at TigVDown (8 m/s across the ground's plan, as the mover
does), and the four paws step on the map's own ground (Profile + Bump, ported below unchanged). Nothing is saved into
the rig file (--save writes rm_anim_tiger_run.blend beside it).

Everything is a function of the map's time t (ObstacleClock in Unity), so every PC draws the same steps:
  s(t)      = TigVDown * t                     metres run across the plan from TigTop (the mover's own r)
  phase     = s / STRIDE + PHI0                strides so far; limb i is down while frac(phase - FOOT[i]) < DUTY
  paw       = where its girdle is at the middle of that stance (+ the slope's shift), on the ground there:
              a paw in stance never slides, whatever the body does meanwhile
  girdles   = the hip and shoulder joints at HIP_H / SHOULDER_H off the ground under them, along the ground's
              normal (the body runs parallel to the slope); the body's pitch is the line between them
The numbers and their sources are in NOTES.md ("움직임 연구"): the rotary gallop of cats (Biancardi & Minetti 2012),
the stride from Alexander (1976) at the rig's own hip height, joint angles and limb proportions of tigers (Day & Jayne
2007, Tables 3, 5, 6), and what a downhill slope does to a cat's step (Maas et al. 2007, Table 1).
"""
import math
import os
import sys

sys.dont_write_bytecode = True

import bpy                                   # noqa: E402
import numpy as np                           # noqa: E402
from mathutils import Matrix, Vector         # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rm_anim_lib as L                      # noqa: E402

OPT = {}
_argv = sys.argv
for a in _argv[_argv.index("--") + 1:] if "--" in _argv else []:
    k, _, v = a.lstrip("-").partition("=")
    OPT[k] = v if v else True

STILLS = os.path.join(HERE, "stills")
RIG_BLEND = os.path.join(HERE, "rm_anim_tiger.blend")
RUN_BLEND = os.path.join(HERE, "rm_anim_tiger_run.blend")
RATE = 120                                   # keys a second (the real-speed video takes every 4th: 30 fps)
FPS = 30

# ------------------------------------------------------------------ the map (RoyalMenagerieTimes.cs, unchanged)
CZ = 54.0
L1 = 4.4
RAIL_R, BANK_FOOT, HILL_R, HILL_Y = 25.5, 34.0, 47.5, L1
BANK_ROUND, BUMP_FADE, HUMMOCK_SCALE = 3.0, 5.0, 0.3
TIG_SCALE = 1.5
TIG_L, TIG_W, TIG_H = 2.8 * TIG_SCALE, 0.9 * TIG_SCALE, 1.0 * TIG_SCALE
TIG_VDOWN = 8.0
LINE_B = (216.0, 224.8, 233.6, 242.4, 251.2, 260.0)
LINE_BEND = (0.0, 0.0, 0.0, 0.0, 20.0, 30.0)
BANK_SLOPE = HILL_Y / (HILL_R - BANK_FOOT - BANK_ROUND)
TIG_TOP = HILL_R + TIG_L * 0.5
TIG_STOP = RAIL_R + TIG_L * 0.5 + 0.1
HUMMOCKS = ((216, 49, 7.8, .35), (222, 40.5, 9.1, .45), (233, 45, 6.5, .3), (237, 52, 6.5, .3), (241, 39.5, 8.45, .5),
            (247, 50, 10.4, .55), (256, 43, 7.15, .35), (262, 38.5, 5.85, .3), (270, 48, 11.7, .6), (276, 37.5, 5.2, .25),
            (281, 41, 7.8, .4), (289, 51, 9.1, .45), (297, 44.5, 6.5, .3), (305, 39, 7.8, .45))


def ease(k):
    k = min(1.0, max(0.0, k))
    return k * k * (3.0 - 2.0 * k)


def P(b, r):
    a = math.radians(b)
    return r * math.sin(a), CZ + r * math.cos(a)


def profile(r):
    x, run = r - BANK_FOOT, HILL_R - BANK_FOOT
    if x <= 0.0:
        return 0.0
    if x >= run:
        return HILL_Y
    if x < BANK_ROUND:
        return BANK_SLOPE * x * x / (2.0 * BANK_ROUND)
    if x > run - BANK_ROUND:
        return HILL_Y - BANK_SLOPE * (run - x) * (run - x) / (2.0 * BANK_ROUND)
    return BANK_SLOPE * (x - BANK_ROUND * 0.5)


def bump(r, b):
    w = ease((r - BANK_FOOT) / BUMP_FADE)
    if w <= 0.0:
        return 0.0
    px, pz = P(b, r)
    h = 0.0
    for mb, mr, mrad, mh in HUMMOCKS:
        cx, cz = P(mb, mr)
        d2 = ((px - cx) ** 2 + (pz - cz) ** 2) / (mrad * mrad)
        if d2 < 1.0:
            h += mh * (1.0 - d2) * (1.0 - d2)
    a = r * b * math.pi / 180.0
    h += 0.1 * (0.5 + 0.5 * math.sin(0.11 * a + 0.27 * r))
    return w * h * HUMMOCK_SCALE


def ground_rb(r, b):
    return profile(r) + bump(r, b)


# ------------------------------------------------------------------ the run's own frame
# Blender here: X the tiger's left (bearings grow that way), -Y the way it runs (s, metres across the plan from
# TigTop), Z up. Only the straight lines (0 .. 3): their plan is one radius.
LINE = int(OPT.get("line", 0))
assert LINE_BEND[LINE] == 0.0, "the bent lines (4, 5) need the curved frame: not in this test"
B0 = LINE_B[LINE]
RUN = TIG_TOP - TIG_STOP                     # metres across the plan, TigTop -> TigStop
T_RUN = RUN / TIG_VDOWN


def ground(s, w=0.0):
    """The map's ground under the run's point (s along, w to the tiger's left)."""
    r = TIG_TOP - s
    b = math.radians(B0)
    x = r * math.sin(b) + w * math.cos(b)
    z = CZ + r * math.cos(b) - w * math.sin(b)
    rr = math.hypot(x, z - CZ)
    bb = math.degrees(math.atan2(x, z - CZ))
    return ground_rb(rr, bb % 360.0)


def slope(s):
    """dz/ds along the run (negative going down)."""
    return (ground(s + 0.05) - ground(s - 0.05)) / 0.1


# the surface's own length along the run (sigma) and back, so steps are measured on the ground, not on its plan
_S = np.linspace(-12.0, RUN + 12.0, 6001)
_Z = np.array([ground(s) for s in _S])
_SIG = np.concatenate([[0.0], np.cumsum(np.hypot(np.diff(_S), np.diff(_Z)))])
_SIG -= np.interp(0.0, _S, _SIG)


def sigma_of(s):
    return float(np.interp(s, _S, _SIG))


def s_of(sig):
    return float(np.interp(sig, _SIG, _S))


def frame_at(sig, w=0.0):
    """(point on the ground, ahead along the ground, the ground's normal) at surface length sig."""
    s = s_of(sig)
    zp = slope(s)
    t = Vector((0.0, -1.0, zp)).normalized()
    n = Vector((0.0, zp, 1.0)).normalized()
    return Vector((w, -s, ground(s, w))), t, n


# ------------------------------------------------------------------ the gait (NOTES.md "움직임 연구")
HIP_REST, SHOULDER_REST = 1.10, 1.00         # the rig: hip joint (thigh head) and shoulder joint (upperarm head) high
# 12-25, second, the user: "내려 올때 속도감을 약간만 더 줘 애니메이션도 좀 더 다듬어" - lower (0.96, 0.90 before), the back's bend nearly twice
# as deep and the trunk drawn together and thrown open with it (FLEX 9, no FOLD before)
HIP_H, SHOULDER_H = 0.945, 0.865             # galloping: the girdles lower than standing (crouched, compliant legs)
BOB = 0.055                                  # +- each girdle, lowest at the middle of its pair's support
STRIDES = 5                                  # whole strides in the run: STRIDE = RUN / 5 = 4.38 m (Alexander 4.32)
STRIDE = 4.75                                # (12-25, second: RUN / 5 = 4.38 before; its runs now are four of these, within a twentieth)
FREQ = TIG_VDOWN / STRIDE                    # 1.83 Hz
DUTY = 0.30                                  # each paw's share of the stride on the ground (rotary gallop)
# touchdown phase per paw: rotary gallop, left hind first, then right hind, right fore, left fore (Hildebrand's
# order for a rotary gallop with the hind lead on the right and the fore lead on the left)
FOOT = {"LH": 0.00, "RH": 0.10, "RF": 0.50, "LF": 0.62}
PHI0 = 0.55                                  # phase at TigTop: the run ends as the fore pair lands (the braking)
SIDE = {"LH": 1, "RH": -1, "LF": 1, "RF": -1}
HIND = {"LH": True, "RH": True, "LF": False, "RF": False}
PAW_W = {"LH": 0.29, "RH": -0.29, "LF": 0.26, "RF": -0.26}   # paws nearer the middle line than standing (0.37 / 0.33)
PAD = 0.09                                   # the toe / finger joint over the ground at rest
CLEAR = {"H": 0.26, "F": 0.32}               # swing clearance at its height (the fore paws lifted higher)
# Day & Jayne 2007 Table 6, tigers: metatarsal 46 deg from vertical at footfall, 21 at mid-stance; metacarpal 38, 18.
# Lift-off and the swing's fold are not in the table: estimates (the paw rolls over the toes, then tucks up).
# (12-25, second: 40 and 34 at footfall here - at 46 and 38 this rig's big heels went 3 cm into the ground as they landed)
MT_ANGLE = {"H": (40.0, 21.0, -8.0, 58.0), "F": (34.0, 18.0, -10.0, 70.0)}    # td, mid, lo, swing's most
# a downhill slope (Maas et al. 2007 Table 1, cats at -26.6 deg): the paw lands further ahead of the hip (Da 10.0 ->
# 15.7 cm) and leaves nearer under it (Dp 15.1 -> 5.9 cm), so the stance moves forward ~0.22 limb lengths; the hip
# 11 % lower (22.2 -> 19.8 cm); stance 60.6 -> 64.0 % of the cycle. Scaled by slope / 26.6 deg here.
SLOPE_REF = math.radians(26.6)
HLL, FLL = 1.48, 1.30                        # the rig's hind / fore limb lengths (sum of its bones)
SHIFT = {"H": 0.22 * HLL, "F": 0.08 * FLL}   # the fore smaller: at 0.15 the forelimb missed its first step on the
                                             # slope by 10 - 13 cm (the check); 0.08 and the scapula reach it
SCAP = 10.0                                  # +- scapula swing (deg), back through stance, forward in swing
FLEX, ARCH = 17.0, 0.25                      # the back's bend (deg) over the lumbar spine: flexed in the gathered
                                             # flight, extended in the extended one (ARCH: folded further than opened)
NECK = 17.0                                  # the neck laid forward, low, the head level on it (deg; 12-25, second: 0 before)
FOLD = 0.07                                  # the hips drawn forward under it as it folds, the shoulders back (m each way)


def downhill(s):
    """0 .. 1.2: how steep downhill the ground is at s, against the cats' 26.6 deg."""
    return max(0.0, min(1.2, -math.atan(slope(s)) / SLOPE_REF))


def duty_at(s):
    return DUTY * (1.0 + 0.056 * downhill(s))


def phase_at(s_mid):
    return s_mid / STRIDE + PHI0


def s_mid_at_phase(ph):
    return (ph - PHI0) * STRIDE


GIRDLE = {"H": 0.92, "F": -0.97}             # +Y behind the body's middle (the rig's origin): hip / shoulder joint


def girdle_sigma(s_mid, kind):
    return sigma_of(s_mid) - GIRDLE[kind]


def paw_of(limb, n):
    """Stance n of a paw: (sigma of its toe joint, touchdown phase, lift-off phase)."""
    kind = "H" if HIND[limb] else "F"
    ph_td = n + FOOT[limb]
    duty = DUTY
    sig = None
    for _ in range(3):                       # the slope where it lands sets its shift and its duty: settle
        base = girdle_sigma(s_mid_at_phase(ph_td + duty * 0.5), kind)
        sig = base + SHIFT[kind] * downhill(s_of(base if sig is None else sig))
        duty = duty_at(s_of(sig))
    return sig, ph_td, ph_td + duty


def stances(limb):
    out = []
    for n in range(-3, STRIDES + 4):
        out.append(paw_of(limb, n))
    return out


STANCES = {limb: stances(limb) for limb in FOOT}


def paw_state(limb, ph):
    """(toe joint point, metatarsal angle from the normal (deg), toe curl 0..1, down?) at phase ph."""
    kind = "H" if HIND[limb] else "F"
    td, mid, lo, most = MT_ANGLE[kind]
    st = STANCES[limb]
    for i, (sig, a, b) in enumerate(st):
        if a <= ph < b:
            u = (ph - a) / (b - a)
            p, t, nrm = frame_at(sig, PAW_W[limb])
            ang = td + (mid - td) * ease(u / 0.5) if u < 0.5 else mid + (lo - mid) * ease((u - 0.5) / 0.5)
            return p + nrm * PAD, ang, 0.0, True, (t, nrm)
        if i + 1 < len(st) and b <= ph < st[i + 1][1]:
            sig1, a1, _ = st[i + 1]
            u = (ph - b) / (a1 - b)
            # the paw swings forward with the body, not across the ground: its place relative to its girdle goes from
            # where it left (behind) to where it will land (ahead), so it is never further than the leg reaches
            g_lo = girdle_sigma(s_mid_at_phase(b), kind)
            g_td = girdle_sigma(s_mid_at_phase(a1), kind)
            g_now = girdle_sigma(s_mid_at_phase(ph), kind)
            off = (sig - g_lo) + ((sig1 - g_td) - (sig - g_lo)) * ease(u)
            sg = g_now + off
            p, t, nrm = frame_at(sg, PAW_W[limb])
            lift = math.sin(math.pi * min(1.0, u ** 0.8))
            ang = lo + (most - lo) * ease(u / 0.5) if u < 0.5 else most + (td - most) * ease((u - 0.5) / 0.5)
            return p + nrm * (PAD + CLEAR[kind] * lift), ang, lift, False, (t, nrm)
    raise ValueError("phase outside the keyed stances: %s %.3f" % (limb, ph))


# ------------------------------------------------------------------ posing (pose matrices by hand, no depsgraph)
def rx(deg):
    return Matrix.Rotation(math.radians(deg), 4, "X")


def rz(deg):
    return Matrix.Rotation(math.radians(deg), 4, "Z")


def bone_frame(head, y, left=Vector((1.0, 0.0, 0.0))):
    y = y.normalized()
    x = (left - y * left.dot(y)).normalized()
    z = x.cross(y)
    m = Matrix.Identity(4)
    for i in range(3):
        m[i][0], m[i][1], m[i][2], m[i][3] = x[i], y[i], z[i], head[i]
    return m


class Poser:
    def __init__(self, rig):
        self.rig = rig
        self.rest = {b.name: b.matrix_local.copy() for b in rig.data.bones}
        self.parent = {b.name: (b.parent.name if b.parent else None) for b in rig.data.bones}
        self.order = [b.name for b in rig.data.bones]

    def fk(self, basis, fixed=None):
        """Pose matrices of every bone from the bases (fixed: pose matrices taken as given, e.g. an IK's end)."""
        pose = {}
        for nm in self.order:
            if fixed and nm in fixed:
                pose[nm] = fixed[nm]
                continue
            b = basis.get(nm, Matrix.Identity(4))
            p = self.parent[nm]
            pose[nm] = self.rest[nm] @ b if p is None else pose[p] @ self.rest[p].inverted() @ self.rest[nm] @ b
        return pose

    def basis_for(self, nm, want, pose):
        p = self.parent[nm]
        base = self.rest[nm] if p is None else pose[p] @ self.rest[p].inverted() @ self.rest[nm]
        return base.inverted() @ want


def head_of(m):
    return Vector((m[0][3], m[1][3], m[2][3]))


def y_of(m):
    return Vector((m[0][1], m[1][1], m[2][1]))


def pose_at(ps, t):
    """Bases of every animated bone at run time t (seconds into TigerDoes.Down)."""
    s_mid = TIG_VDOWN * t
    ph = phase_at(s_mid)
    basis = {}
    # the back: flexed in the gathered flight (phase ~0.96), extended in the extended one (~0.46)
    c = math.cos(2.0 * math.pi * (ph - 0.96))
    bent = FLEX * (c + ARCH)
    basis["hips"] = rx(-0.6 * bent)
    basis["spine_01"] = rx(1.05 * bent)
    basis["spine_02"] = rx(0.35 * bent)
    basis["spine_03"] = rx(0.20 * bent)
    # the scapulae swing back through their paw's stance and forward through its swing
    for limb, sd in (("LF", "l"), ("RF", "r")):
        u = (ph - FOOT[limb]) % 1.0
        d = duty_at(s_mid)
        a = -SCAP + 2 * SCAP * (u / d) if u < d else SCAP - 2 * SCAP * ease((u - d) / (1 - d))
        basis["shoulder_" + sd] = rx(a)
    # the tail streams out behind, a little up, waving with the back
    for i in range(1, 7):
        basis["tail_%02d" % i] = rx((6.0 + 0.3 * bent if i == 1 else 0.0) + 4.0 * math.sin(2 * math.pi * (ph - 0.96 - 0.12 * i)))
    # where the girdles go: off the ground under them along its normal, the slope's crouch, the bob
    hip_s = girdle_sigma(s_mid, "H") + FOLD * c
    sh_s = girdle_sigma(s_mid, "F") - FOLD * c
    gh, _, nh = frame_at(hip_s)
    gs, _, ns = frame_at(sh_s)
    hh = HIP_H * (1.0 - 0.11 * downhill(s_of(hip_s))) - BOB * math.cos(2 * math.pi * (ph - 0.20))
    hs = SHOULDER_H * (1.0 - 0.11 * downhill(s_of(sh_s))) - BOB * math.cos(2 * math.pi * (ph - 0.71))
    hip_w = gh + nh * hh
    sh_w = gs + ns * hs
    # the body as posed with the root at rest: hip joint, shoulder joints
    pose0 = ps.fk(basis)
    hip0 = (head_of(pose0["thigh_l"]) + head_of(pose0["thigh_r"])) * 0.5
    sh0 = (head_of(pose0["upperarm_l"]) + head_of(pose0["upperarm_r"])) * 0.5
    a0 = math.atan2((sh0 - hip0).z, -(sh0 - hip0).y)
    a1 = math.atan2((sh_w - hip_w).z, -(sh_w - hip_w).y)
    R = Matrix.Rotation(-(a1 - a0), 4, "X")   # +X rotation lowers the nose: pitch down = a1 below a0
    T = (hip_w + sh_w) * 0.5 - (R @ ((hip0 + sh0) * 0.5))          # (what the bent back is short of them they share)
    body = Matrix.Translation(T) @ R
    basis["root"] = ps.rest["root"].inverted() @ body @ ps.rest["root"]
    # the head steadied: looks a little down the slope ahead, whatever the back does
    pose1 = ps.fk(basis)
    hy = y_of(pose1["head"])
    now = math.degrees(math.atan2(-hy.z, -hy.y))                   # degrees below level, the head bone
    ahead = -math.degrees(math.atan(slope(s_mid + 4.0)))
    want = 6.0 + 0.6 * ahead
    fix = want - now
    basis["neck_01"] = rx(0.55 * fix + NECK)
    basis["neck_02"] = rx(0.45 * fix - NECK)
    pose = ps.fk(basis)
    # the paws: IK targets at the hock / wrist, the metatarsal / metacarpal at its angle, the toes on the ground
    fixed = {}
    state = {}
    for limb in FOOT:
        sd = "l" if SIDE[limb] > 0 else "r"
        hind = HIND[limb]
        mtp, ang, curl, down, (tg, nrm) = paw_state(limb, ph)
        long_bone = "foot_" + sd if hind else "hand_" + sd
        toe_bone = "toe_" + sd if hind else "finger_" + sd
        length = ps.rig.data.bones[long_bone].length
        back = -tg
        up_back = nrm * math.cos(math.radians(ang)) + back * math.sin(math.radians(ang))
        top = mtp + up_back * length                     # hock (hind) / wrist (fore)
        tgt = ("ik_foot_" if hind else "ik_hand_") + sd
        want_t = bone_frame(top, mtp - top)
        basis[tgt] = ps.basis_for(tgt, want_t, pose)
        flat = (tg * math.cos(math.radians(14.0)) - nrm * math.sin(math.radians(14.0))).normalized()
        hang = (mtp - top).normalized()
        toe_dir = (flat * (1.0 - curl) + hang * curl).normalized()
        want_toe = bone_frame(mtp, toe_dir)
        fixed[long_bone] = want_t
        pose_long = want_t
        basis[toe_bone] = (pose_long @ ps.rest[long_bone].inverted() @ ps.rest[toe_bone]).inverted() @ want_toe
        state[limb] = (mtp, down, top)
    return basis, state, (hip_w, sh_w, s_mid, ph)


ANIMATED = ["root", "hips", "spine_01", "spine_02", "spine_03", "neck_01", "neck_02", "shoulder_l", "shoulder_r",
            "ik_foot_l", "ik_foot_r", "ik_hand_l", "ik_hand_r", "toe_l", "toe_r", "finger_l", "finger_r"] + \
           ["tail_%02d" % i for i in range(1, 7)]


def key_run(rig):
    ps = Poser(rig)
    frames = int(round(T_RUN * RATE))
    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION"
    log = []
    for f in range(frames + 1):
        t = f / RATE
        basis, state, extra = pose_at(ps, t)
        for nm in ANIMATED:
            pb = rig.pose.bones[nm]
            pb.matrix_basis = basis.get(nm, Matrix.Identity(4))
            pb.keyframe_insert("location", frame=f)
            pb.keyframe_insert("rotation_quaternion", frame=f)
        log.append((t, state, extra))
    sc = bpy.context.scene
    sc.frame_start, sc.frame_end = 0, frames
    return frames, log


# ------------------------------------------------------------------ the scene: ground, footprints, camera
def image_material(name, rgb_a, rgb_b=None, cells=1):
    """A material whose base colour is an image (Workbench 'TEXTURE' shows images only): flat, or a checker."""
    n = 64 * cells
    im = bpy.data.images.new(name, n, n)
    px = np.zeros((n, n, 4), np.float32)
    px[..., 3] = 1.0
    px[..., :3] = rgb_a
    if rgb_b is not None:
        yy, xx = np.mgrid[0:n, 0:n]
        mask = ((yy // 64) + (xx // 64)) % 2 == 1
        px[mask, :3] = rgb_b
    im.pixels.foreach_set(px.ravel())
    im.pack()
    mat = bpy.data.materials.new(name)
    try:
        mat.use_nodes = True
    except AttributeError:
        pass
    nt = mat.node_tree
    bsdf = next(nd for nd in nt.nodes if nd.type == "BSDF_PRINCIPLED")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = im
    tex.interpolation = "Closest"
    nt.links.new(tex.outputs[0], bsdf.inputs[0])
    nt.nodes.active = tex
    return mat


def build_ground():
    s_vals = np.arange(-6.0, RUN + 6.0 + 1e-6, 0.1)
    w_vals = np.arange(-3.0, 3.0 + 1e-6, 0.25)
    verts, faces, uvs = [], [], []
    for s in s_vals:
        for w in w_vals:
            verts.append((w, -s, ground(s, w) - 0.005))
    nw = len(w_vals)
    for i in range(len(s_vals) - 1):
        for j in range(nw - 1):
            a = i * nw + j
            faces.append((a, a + 1, a + nw + 1, a + nw))
    me = bpy.data.meshes.new("ground")
    me.from_pydata(verts, [], faces)
    uv = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        for li in poly.loop_indices:
            v = verts[me.loops[li].vertex_index]
            uv.data[li].uv = (v[0] / 2.0, -v[1] / 2.0)          # 1 m squares on a 2x2-cell checker
    ob = bpy.data.objects.new("ground", me)
    bpy.context.scene.collection.objects.link(ob)
    ob.data.materials.append(image_material("ground_mat", (0.46, 0.55, 0.36), (0.40, 0.49, 0.31), cells=2))
    return ob


PRINT_RGB = {"LH": (0.75, 0.18, 0.12), "RH": (0.95, 0.55, 0.15), "LF": (0.12, 0.30, 0.80), "RF": (0.20, 0.70, 0.85)}


def build_prints():
    obs = []
    for limb, st in STANCES.items():
        mat = image_material("print_" + limb, PRINT_RGB[limb])
        for sig, a, b in st:
            s = s_of(sig)
            if s < -2.0 or s > RUN + 1.5:
                continue
            p, t, nrm = frame_at(sig, PAW_W[limb])
            bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=0.09, depth=0.012, location=p + nrm * 0.006)
            ob = bpy.context.active_object
            ob.name = "print %s %.2f" % (limb, a)
            ob.rotation_euler = (math.atan2(-nrm.y, nrm.z), 0.0, 0.0)
            ob.data.materials.append(mat)
            obs.append(ob)
    return obs


# ------------------------------------------------------------------ checks
def check(rig, frames, keylog):
    """IK reach (is the hock / wrist where its target is?) and slip (does a paw in stance stay put?)."""
    sc = bpy.context.scene
    worst = {}
    where = {}
    misses = {}
    slip = {}
    planted = {}
    for f in range(0, frames + 1, 2):
        sc.frame_set(f)
        _, state, _ = keylog[f]
        for limb, (mtp, down, top) in state.items():
            sd = "l" if SIDE[limb] > 0 else "r"
            lower = ("shin_" if HIND[limb] else "forearm_") + sd
            tip = rig.matrix_world @ rig.pose.bones[lower].tail
            err = (tip - top).length
            if err > worst.get(limb, 0.0):
                worst[limb] = err
                where[limb] = (f / RATE, (keylog[f][2][3] - FOOT[limb]) % 1.0, down,
                               (rig.matrix_world @ rig.pose.bones[("thigh_" if HIND[limb] else "upperarm_") + sd].head - top).length)
            if err > 0.03:
                misses[limb] = misses.get(limb, 0) + 1
            end = ("toe_" if HIND[limb] else "finger_") + sd
            toe = rig.matrix_world @ rig.pose.bones[end].head
            if down:
                held = planted.get(limb)
                if held is None or held[1] != f - 2:
                    planted[limb] = (toe.copy(), f)
                else:
                    planted[limb] = (held[0], f)
                    slip[limb] = max(slip.get(limb, 0.0), (toe - held[0]).length)
            else:
                planted[limb] = None
    for limb in FOOT:
        w = where.get(limb, (0, 0, False, 0))
        print("[run check] %s  IK reach miss max %.3f m (t %.3f s, limb phase %.2f, %s, girdle-target %.3f m)   frames "
              "missing > 3 cm: %d of %d   stance slip max %.3f m" % (limb, worst.get(limb, 0), w[0], w[1],
              "down" if w[2] else "swing", w[3], misses.get(limb, 0), frames // 2 + 1, slip.get(limb, 0)))
    return worst, slip


def footfall_table():
    rows = []
    for limb, st in STANCES.items():
        for sig, a, b in st:
            s = s_of(sig)
            if -0.5 <= s <= RUN + 0.5:
                t_td = s_mid_at_phase(a) / TIG_VDOWN
                rows.append((t_td, limb, s, TIG_TOP - s, ground(s, PAW_W[limb]),
                             -math.degrees(math.atan(slope(s))), (b - a) / FREQ))
    rows.sort()
    print("[run footfalls] t_td(s) paw   s(m)  r(m)  ground(m)  downhill(deg)  stance(s)")
    for r in rows:
        print("[run footfalls] %6.3f  %s  %6.2f %6.2f  %6.3f  %6.1f  %5.3f" % r)
    return rows


# ------------------------------------------------------------------ pictures
def follow_camera(cam_name, size, frames):
    cam = None
    for f in range(frames + 1):
        t = f / RATE
        s = TIG_VDOWN * t
        target = Vector((0.0, -s, ground(s) + 0.9))
        cam = L.look_camera(target, (1.0, 0.06, 0.16), size=size, dist=30.0, name=cam_name)
        cam.keyframe_insert("location", frame=f)
        cam.keyframe_insert("rotation_euler", frame=f)
    bpy.context.scene.camera = cam
    return cam


def render_video(path, step):
    sc = bpy.context.scene
    img = sc.render.image_settings
    if "media_type" in img.bl_rna.properties:
        img.media_type = "VIDEO"
    img.file_format = "FFMPEG"
    sc.render.ffmpeg.format = "MPEG4"
    sc.render.ffmpeg.codec = "H264"
    sc.render.ffmpeg.constant_rate_factor = "HIGH"
    sc.render.fps, sc.render.fps_base = FPS, 1.0
    sc.frame_step = step
    sc.render.filepath = path
    bpy.ops.render.render(animation=True)
    sc.frame_step = 1
    if "media_type" in img.bl_rna.properties:
        img.media_type = "IMAGE"
    img.file_format = "PNG"
    clip = bpy.data.movieclips.load(path)
    secs = clip.frame_duration / clip.fps
    print("[run video] %s: %d frames at %.1f fps = %.2f s" % (os.path.basename(path), clip.frame_duration, clip.fps, secs))
    bpy.data.movieclips.remove(clip)
    return secs


def gait_diagram(path, keylog):
    """Who is down when: one row per paw (LH, RH, RF, LF top to bottom) over the run, their print colours; under them
    the ground's profile under the body's middle (grey) with the run's span."""
    W, row, gap = 1200, 34, 10
    order = ["LH", "RH", "RF", "LF"]
    H = len(order) * (row + gap) + 160
    a = np.ones((H, W, 4), np.float32)
    n = len(keylog)
    for i, limb in enumerate(order):
        y1 = H - 10 - i * (row + gap)
        y0 = y1 - row
        a[y0:y1, :, :3] = 0.92
        for f, (t, state, _) in enumerate(keylog):
            if state[limb][1]:
                x0 = int(f / (n - 1) * (W - 1))
                a[y0:y1, x0:x0 + 3, :3] = PRINT_RGB[limb]
    zs = np.array([ground(TIG_VDOWN * t) for t, _, _ in keylog])
    zmin, zmax = zs.min(), zs.max()
    for f in range(n):
        x = int(f / (n - 1) * (W - 1))
        h = int(10 + (zs[f] - zmin) / max(1e-6, zmax - zmin) * 120)
        a[10:10 + h, x:x + 2, :3] = 0.55
    L.write_png(a, path)


def stills(rig, frames, keylog):
    sc = bpy.context.scene
    ground_ob = bpy.data.objects["ground"]
    prints = [o for o in bpy.data.objects if o.name.startswith("print ")]
    os.makedirs(os.path.join(STILLS, "work"), exist_ok=True)
    # one stride on the straight of the bank, 8 moments, the side camera following
    sc.render.resolution_x, sc.render.resolution_y = 640, 420
    paths = []
    for i in range(8):
        ph = 2.0 + i / 8.0
        t = s_mid_at_phase(ph) / TIG_VDOWN
        f = int(round(t * RATE))
        sc.frame_set(f)
        p = os.path.join(STILLS, "work", "tiger_run_stride_%d.png" % i)
        L.shoot(p)
        paths.append(p)
    L.sheet(paths, 4, os.path.join(STILLS, "tiger_run_down_stride.png"))
    # the whole bank from the side: the ground and every print, the tiger at seven moments laid over it
    cam = L.look_camera(Vector((0.0, -RUN * 0.5, 2.3)), (1.0, 0.0, 0.08), size=RUN + 7.0, dist=60.0, name="wide")
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 2000, 760
    rig_obs = [o for o in bpy.data.objects if o.type == "MESH" and o.name not in ("ground",) and o not in prints and not o.hide_render]
    for o in rig_obs:
        o.hide_render = True
    bg = os.path.join(STILLS, "work", "tiger_run_wide_bg.png")
    sc.frame_set(0)
    L.shoot(bg)
    base = L.read_png(bg)
    for o in rig_obs:
        o.hide_render = False
    ground_ob.hide_render = True
    for o in prints:
        o.hide_render = True
    sc.render.film_transparent = True
    for k in range(7):
        f = int(round(k / 6.0 * frames))
        sc.frame_set(f)
        p = os.path.join(STILLS, "work", "tiger_run_wide_%d.png" % k)
        L.shoot(p)
        lay = L.read_png(p)
        al = lay[..., 3:4]
        base[..., :3] = base[..., :3] * (1 - al) + lay[..., :3] * al
    sc.render.film_transparent = False
    ground_ob.hide_render = False
    for o in prints:
        o.hide_render = False
    L.write_png(base, os.path.join(STILLS, "tiger_run_down_wide.png"))
    gait_diagram(os.path.join(STILLS, "tiger_run_down_gait.png"), keylog)


def main():
    bpy.ops.wm.open_mainfile(filepath=RIG_BLEND)
    sc = bpy.context.scene
    sc.render.fps, sc.render.fps_base = FPS, 1.0
    rig = bpy.data.objects["Tiger rig"]
    for nm in ("Tiger hi",):
        if nm in bpy.data.objects:
            bpy.data.objects[nm].hide_render = True
    print("[run] line %d bearing %.1f: run %.2f m across the plan, %.3f s at %.1f m/s; stride %.2f m, %.2f Hz, duty %.2f"
          % (LINE, B0, RUN, T_RUN, TIG_VDOWN, STRIDE, FREQ, DUTY))
    print("[run] surface length %.2f m (the plan's %.2f); bank straight %.1f deg" %
          (sigma_of(RUN) - sigma_of(0.0), RUN, math.degrees(math.atan(BANK_SLOPE))))
    frames, keylog = key_run(rig)
    footfall_table()
    check(rig, frames, keylog)
    if not (OPT.get("stills") or OPT.get("video") or OPT.get("save")):
        return
    build_ground()
    build_prints()
    L.setup_workbench(1280, 720, "TEXTURE")
    follow = follow_camera("follow", 7.5, frames)
    if OPT.get("stills"):
        stills(rig, frames, keylog)
        sc.camera = follow
    if OPT.get("video"):
        sc.render.resolution_x, sc.render.resolution_y = 1280, 720
        render_video(os.path.join(STILLS, "tiger_run_down.mp4"), 4)
        render_video(os.path.join(STILLS, "tiger_run_down_slow.mp4"), 1)
    if OPT.get("save"):
        bpy.context.preferences.filepaths.save_version = 0
        bpy.ops.wm.save_as_mainfile(filepath=RUN_BLEND, copy=True)


if __name__ == "__main__":                   # rm_bake_tiger_clips.py imports the gait above
    main()
