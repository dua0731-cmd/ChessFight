# Pawn embarrassed emote "cover the eyes and hide" (EMOTE_SCRIPTS 2.4) - preview builder.
#
# Run with Blender in background:
#   blender -b --factory-startup --python build_cover_eyes.py -- <mode> <out_dir>
#   mode: stills (key frames as PNG) | video (MP4) | blend (save .blend only)
#
# Same retargeting as build_basic_march.py (R919/R920, copied here rather than shared so the two previews never
# change each other): each bone's world-space rotation away from the T-pose rest is copied onto
# Assets/Art/Pawn/Pawn.fbx, arms are first laid onto the clip's T-pose, exaggerated per body part, stitched on the
# script's timeline (3.8 s: the cower and the sneak got longer than the script's 2.8 s; user: up to 6 s is fine).
# New here:
#   * one segment can take different body parts from different clips (crouching legs + face-covering arms)
#   * FACE targets: the mittens are placed on the front of the pawn's big head in the head's own frame, so they
#     follow every nod and tremble. The clips' human hands sit at the chin/inside a pawn-sized head, so the
#     head-relative carry-over of the march would bury them; the face target replaces it while covering.
#   * round arms (tubes + elbow ball) that grow out of the standing stub and reach the mittens, mittens turned so
#     their open wrist faces the forearm
#   * motion polish: anticipation dip, slap recoil, peek overshoot, head trailing the body, whole-body squash/stretch
# The pawn's hit boxes stay standing - only the drawn body crouches (EMOTE_SCRIPTS 1).

import bpy, bmesh, math, os, sys
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
PAWN = os.path.join(REPO, "Assets", "Art", "Pawn", "Pawn.fbx")
CLIPS = os.path.join(HERE, "Mixamo")

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
MODE = argv[0] if argv else "stills"
OUT = argv[1] if len(argv) > 1 else os.path.join(HERE, "Preview")
os.makedirs(OUT, exist_ok=True)

FPS = 30
LEAD = 15          # idle frames before the emote
LENGTH = 114       # 3.8 s (script 2.8 s; user 11-29: longer is fine, never past 6 s)
TAIL = 15          # idle frames after
E0 = LEAD + 1      # first emote frame
FADE = 3           # crossfade frames at every boundary
SETTLE = 5         # last frames blend back to the standing pose

P_ = "mixamorig:"

# only these clips are loaded (other emotes keep their own files in the same folder)
CLIP_FILES = {
    "Jacks": "StartleJump_JumpingJacks",
    "Cover": "CoverFace_Defeat",
    "Crouch": "CrouchDown_StandingIdleToCrouch",
    "Tremble": "Tremble_Terrified",
    "Stand": "StandUp_CrouchToStandingIdle",
    "Look": "LookAround_Nervously",
    "Salute": "Salute",            # the standing pose every pawn preview starts and ends on (march REST)
}
REST = ("Salute", 1.0)


def lin(a, b):
    return lambda u: a + (b - a) * u


def ease(a, b):
    return lambda u: a + (b - a) * (u * u * (3 - 2 * u))


def ease_hold(a, b, until):
    """Eases a -> b over the first `until` of the segment, then holds b."""
    f = ease(a, b)
    return lambda u: f(min(u / until, 1.0))


def late(a, b, start):
    """Holds a until `start`, then eases to b by the end (a slow, sneaky rise)."""
    f = ease(a, b)
    return lambda u: f(max(0.0, (u - start) / (1.0 - start)))


def const(a):
    return lambda u: a


# Body groups: L = hips + legs (the hips offset comes from this clip too), T = spine, H = neck + head,
# AR / AL = right / left shoulder, arm, forearm, hand.
# Segment: name, start, end (frames from emote start), {group: (clip, src(u))}, k {group: exaggeration}
SEGMENTS = [
    # 0.0 - 0.3 jump with the arms flung out: jumping-jack frames 16 (landed, arms down) -> 26 (in the air,
    # arms out at shoulder height)
    ("startle", 0, 9,
     {g: ("Jacks", ease(16, 26)) for g in ("L", "T", "H", "AR", "AL")},
     {"L": 1.0, "T": 1.0, "H": 1.0, "AR": 1.25, "AL": 1.25}),
    # 0.3 - 0.8 slap both mittens on the face (Defeat arms rise in the first 40%), sink into a crouch
    ("cover", 9, 24,
     {"L": ("Crouch", late(3, 31, 0.15)), "T": ("Crouch", late(3, 31, 0.15)), "H": ("Crouch", const(3)),
      "AR": ("Cover", ease_hold(36, 56, 0.4)), "AL": ("Cover", ease_hold(36, 56, 0.4))},
     {"L": 1.0, "T": 0.5, "H": 0.6, "AR": 1.0, "AL": 1.0}),
    # 0.8 - 2.6 crouched behind the mittens, trembling; peeks twice (extras)
    ("cower", 24, 78,
     {"L": ("Crouch", const(31)), "T": ("Tremble", lin(46, 100)), "H": ("Tremble", lin(46, 100)),
      "AR": ("Cover", lin(66, 120)), "AL": ("Cover", lin(66, 120))},
     {"L": 1.0, "T": 0.45, "H": 0.2, "AR": 1.0, "AL": 1.0}),
    # 2.6 - 3.8 the left mitten comes down, looks left and right, then sneaks back up to standing
    ("sneak", 78, 114,
     {"L": ("Stand", late(1, 24, 0.3)), "T": ("Look", lin(10, 64)), "H": ("Look", lin(10, 64)),
      "AR": ("Cover", const(100)), "AL": ("Look", lin(10, 64))},
     {"L": 1.0, "T": 0.6, "H": 1.0, "AR": 1.0, "AL": 1.0}),
]

# Arms are lifted out sideways by this many degrees (pawn body is wider than its arms are long). (a, b) = a at
# the segment start -> b at its end. 0 while the mittens are on the face: the stubs then point at it.
SPREAD = {"rest": 50, "startle": (50, 10), "cover": (10, 0), "cower": 0, "sneak": (0, 40)}

# a clip hand within HEAD_NEAR head radii of the head centre is placed by the head, beyond HEAD_FAR by the shoulder
HEAD_NEAR, HEAD_FAR = 2.2, 3.6

# FACE targets: mitten CENTRES in head radii from the pawn head centre, in the pawn's rest axes (front = -Y,
# right hand on -X). COVER = side by side over the middle of the face; PEEK = slid down and a little apart so the
# upper half of the face shows. y is just outside the sphere for a mitten ~0.4 head radii deep.
COVER = {"Right": Vector((-0.42, -1.15, 0.24)), "Left": Vector((0.42, -1.15, 0.24))}
# R926 2nd pass (user "빼꼼을 더 크게"): PEEK drops the mittens to the chin and spreads them so nearly the whole face
# shows; the old, smaller peek height is kept as the one-hand-still-up pose of the sneak.
PEEK = {"Right": Vector((-0.85, -0.78, -1.05)), "Left": Vector((0.85, -0.78, -1.05))}
SNEAK = {"Right": Vector((-0.6, -0.98, -0.7)), "Left": Vector((0.6, -0.98, -0.7))}

HIPS_BEND = 0.4    # share of the clip's hip pitch/roll kept (its turn about the up axis is dropped)

LEG = ("UpLeg", "Leg", "Foot", "Toe")
ARM = ("Shoulder", "Arm", "ForeArm", "Hand")


def group(name):
    n = name[len(P_):]
    for side, g in (("Left", "AL"), ("Right", "AR")):
        if n.startswith(side):
            core = n[len(side):]
            if any(core.startswith(s) for s in LEG):
                return "L"
            if any(core.startswith(s) for s in ARM):
                return g
    if n == "Hips":
        return "L"
    if n.startswith("Neck") or n.startswith("Head"):
        return "H"
    return "T"


def scale_quat(q, k):
    if abs(k - 1.0) < 1e-4:
        return q.copy()
    axis, ang = q.to_axis_angle()
    if ang > math.pi:
        ang -= 2 * math.pi
    return Quaternion(axis, ang * k)


def rot3(m):
    return m.to_3x3().normalized()


def import_fbx(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    return next(o for o in new if o.type == 'ARMATURE'), new


def smooth(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


# ---------------------------------------------------------------- scene
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = FPS

pawn, pawn_objs = import_fbx(PAWN)
if pawn.animation_data:
    pawn.animation_data.action = None
pawn_mesh = next(o for o in pawn_objs if o.type == 'MESH')

clips = {}
for key, fname in CLIP_FILES.items():
    arm, objs = import_fbx(os.path.join(CLIPS, fname + ".fbx"))
    arm.name = "clip_" + fname
    arm.hide_render = True
    clips[key] = arm

bones = [b.name for b in pawn.data.bones]        # parents come before children
GROUP = {n: group(n) for n in bones}


def rest_world_rot(arm, name):
    return (rot3(arm.matrix_world) @ rot3(arm.data.bones[name].matrix_local)).to_quaternion()


_cache = {}


def sample(clip_name, src):
    """Per-bone rotation deltas (local to parent), hips offset and hand-vs-head data of a clip at a source frame."""
    key = (clip_name, round(src, 4))
    if key in _cache:
        return _cache[key]
    arm = clips[clip_name]
    fi = int(math.floor(src))
    scene.frame_set(fi, subframe=src - fi)
    world = {}
    for n in bones:
        pb = arm.pose.bones.get(n)
        if pb is None:
            world[n] = Quaternion()
            continue
        rw = (rot3(arm.matrix_world) @ rot3(pb.matrix)).to_quaternion()
        world[n] = rw @ rest_world_rot(arm, n).inverted()
    local = {}
    for n in bones:
        par = pawn.data.bones[n].parent
        local[n] = (world[par.name].inverted() @ world[n]) if par else world[n]
    hips = P_ + "Hips"
    rest_head = arm.matrix_world @ arm.data.bones[hips].head_local
    cur_head = arm.matrix_world @ arm.pose.bones[hips].head

    def wpos(n):
        return arm.matrix_world @ arm.pose.bones[P_ + n].head
    h0, h1 = wpos("Head"), wpos("HeadTop_End")
    centre, radius = (h0 + h1) * 0.5, (h1 - h0).length * 0.5
    hands = {}
    for side in ("Right", "Left"):
        v = (wpos(side + "HandIndex3") - centre) / radius
        u = min(max((v.length - HEAD_NEAR) / (HEAD_FAR - HEAD_NEAR), 0.0), 1.0)
        # (clip vector, head weight, face weight, face target)
        hands[side] = (v, 1.0 - u * u * (3 - 2 * u), 0.0, COVER[side].copy())
    out = (local, (cur_head - rest_head) / max(rest_head.z, 1e-3), hands)
    _cache[key] = out
    return out


def spread_at(name, u):
    s = SPREAD.get(name, 0)
    if isinstance(s, tuple):
        return s[0] + (s[1] - s[0]) * smooth(u)
    return s


def mix(layers, k, u, spread, upright=True):
    """Takes each body group from its own clip, exaggerates it, lifts the arms out by `spread` degrees."""
    samples = {g: sample(c, f(u)) for g, (c, f) in layers.items()}
    local = {n: scale_quat(samples[GROUP[n]][0][n], k[GROUP[n]]) for n in bones}
    # The crouch clips stand turned and bend deep at the hips: keep the pawn facing front and mostly upright
    # (the big head would tip forward over a human hip bend).
    off = samples["L"][1].copy()
    if upright:
        for n in bones:
            if n == P_ + "Hips" or GROUP[n] in ("T", "H"):
                q = local[n]
                twist = Quaternion((q.w, 0.0, 0.0, q.z)).normalized()     # turn about the up axis
                local[n] = q @ twist.inverted()
        local[P_ + "Hips"] = scale_quat(local[P_ + "Hips"], HIPS_BEND)
        off.x *= 0.5
        off.y *= 0.5
    hands = {"Right": samples["AR"][2]["Right"], "Left": samples["AL"][2]["Left"]}
    if spread:
        a = math.radians(spread)
        # the pawn faces -Y; turning about +Y lifts the right arm (-X side) outward, about -Y the left one
        local[P_ + "RightArm"] = Quaternion((0, 1, 0), a) @ local[P_ + "RightArm"]
        local[P_ + "LeftArm"] = Quaternion((0, 1, 0), -a) @ local[P_ + "LeftArm"]
    return local, off, hands


def blend(a, b, w):
    la, oa, ha = a
    lb, ob, hb = b
    hands = {}
    for s in ha:
        va, wa, fa, ta = ha[s]
        vb, wb, fb, tb = hb[s]
        hands[s] = (va.lerp(vb, w), wa + (wb - wa) * w, fa + (fb - fa) * w, ta.lerp(tb, w))
    return {n: la[n].slerp(lb[n], w) for n in la}, oa.lerp(ob, w), hands


def turn(local, bone, axis, angle):
    local[P_ + bone] = Quaternion(axis, angle) @ local[P_ + bone]


def set_face(hands, side, f, target):
    v, w, _, _ = hands[side]
    hands[side] = (v, w, f, target)


def window(t, a, b, c, d):
    """0 before a, eases up a -> b, holds to c, eases down c -> d (frames)."""
    if t <= a or t >= d:
        return 0.0
    if t < b:
        return smooth((t - a) / (b - a))
    if t <= c:
        return 1.0
    return 1.0 - smooth((t - c) / (d - c))


def extras(name, u, t, pose):
    """Hand-made layers the clips do not have. Axes are world: the pawn faces -Y, X is its left-right.
    +X turns bend forward (a nod), -X lean back; Z turns look left/right. t = frames since the segment start."""
    local, off, hands = pose
    off = off.copy()
    hands = dict(hands)
    if name == "startle":
        dip = math.sin(math.pi * min(u / 0.28, 1.0)) if u < 0.28 else 0.0     # anticipation: a quick dip first
        jump = math.sin(math.pi * min(max((u - 0.18) / 0.82, 0.0) * 1.12, 1.0))
        off.z += 0.34 * jump - 0.07 * dip                                       # 펄쩍: whole body leaps
        turn(local, "Spine2", (1, 0, 0), math.radians(6) * dip)                 # curls in before springing
        turn(local, "Spine2", (1, 0, 0), -math.radians(10) * jump)              # recoils backwards
        turn(local, "Head", (1, 0, 0), -math.radians(8) * jump)
    elif name == "cover":
        f = smooth((u - 0.05) / 0.32)                                           # mittens land at ~0.47 s: "탁"
        for s in ("Right", "Left"):
            set_face(hands, s, f, COVER[s].copy())
        hunch = smooth(u * 1.6)
        turn(local, "Spine2", (1, 0, 0), math.radians(6) * hunch)               # shoulders curl in
        turn(local, "Head", (1, 0, 0), math.radians(6) * hunch)                 # tucks the head a little
        slap = math.exp(-((u - 0.42) / 0.1) ** 2)                               # "탁": the head rocks back and
        turn(local, "Head", (1, 0, 0), -math.radians(9) * slap)                 # settles (overshoot on contact)
    elif name == "cower":
        # two peeks: mittens slide down, the head lifts to look over them, then slap back
        p1 = window(t, 7, 10, 21, 23)
        p2 = window(t, 31, 34, 46, 48)
        p = max(p1, p2)
        for s in ("Right", "Left"):
            set_face(hands, s, 1.0, COVER[s].lerp(PEEK[s], p))
        pop = math.exp(-((t - 11) / 1.6) ** 2) + math.exp(-((t - 35) / 1.6) ** 2)
        off.z += 0.14 * p + 0.05 * pop                                           # pops up, overshoots a bit
        turn(local, "Spine2", (1, 0, 0), -math.radians(8) * p)                  # straightens to look over
        turn(local, "Head", (1, 0, 0), -math.radians(18) * p)                   # chin well up to look out
        turn(local, "Head", (0, 0, 1), math.radians(24) * p2)                   # second peek to one side
        turn(local, "Head", (0, 0, 1), -math.radians(10) * p1)                  # first one a little the other way
        turn(local, "Spine2", (1, 0, 0), math.radians(5))                       # hunched the whole time
        # 달달: a fast shiver, quieter while peeking
        sh = 1.0 - 0.7 * p
        ph = t * 2 * math.pi / 4.0
        off.x += 0.035 * sh * math.sin(ph)
        off.z += 0.012 * sh * math.sin(2 * ph)
        turn(local, "Spine2", (0, 1, 0), math.radians(2.5) * sh * math.sin(ph + 0.8))
        turn(local, "Head", (0, 1, 0), math.radians(2.0) * sh * math.sin(ph + 2.0))
    elif name == "sneak":
        # the left mitten drops first; the right one stays on the face (now at peek height) while looking around
        set_face(hands, "Left", 1.0 - smooth(u / 0.3), SNEAK["Left"].copy())
        set_face(hands, "Right", 1.0 - smooth((u - 0.5) / 0.3), SNEAK["Right"].copy())
        look = math.sin(2 * math.pi * min(u / 0.6, 1.0))
        turn(local, "Head", (0, 0, 1), math.radians(26) * look)                 # glances left, then right
        hunch = 1.0 - smooth((u - 0.3) / 0.7)
        turn(local, "Spine2", (1, 0, 0), math.radians(10) * hunch)
        off.x += 0.02 * hunch * math.sin(t * 2 * math.pi / 4.0)                 # the shiver fades out
    return local, off, hands


def seg_pose(seg, t):
    name, s, e, layers, k = seg
    u = min(max((t - s) / float(e - s), 0.0), 1.0)
    return extras(name, u, t - s, mix(layers, k, u, spread_at(name, u)))


rest_layers = {g: REST for g in ("L", "T", "H", "AR", "AL")}
rest_pose = mix({g: (REST[0], const(REST[1])) for g in rest_layers}, {g: 1.0 for g in rest_layers}, 0.0,
                SPREAD["rest"], upright=False)


def pose_at(t):
    """t = frames since emote start (may be outside 0..LENGTH)."""
    if t < 0 or t >= LENGTH:
        return rest_pose
    for i, seg in enumerate(SEGMENTS):
        if seg[1] <= t < seg[2]:
            p = seg_pose(seg, t)
            if i > 0 and t < seg[1] + FADE:
                prev = SEGMENTS[i - 1]
                w = (t - seg[1] + 1) / float(FADE + 1)
                p = blend(seg_pose(prev, prev[2]), p, w)
            elif i == 0 and t < FADE:
                p = blend(rest_pose, p, (t + 1) / float(FADE + 1))
            if t >= LENGTH - SETTLE:
                w = (t - (LENGTH - SETTLE) + 1) / float(SETTLE)
                p = blend(p, rest_pose, w * w * (3 - 2 * w))
            return p
    return rest_pose


# ---------------------------------------------------------------- apply to the pawn
P_rot = rot3(pawn.matrix_world).to_quaternion()
hips_name = P_ + "Hips"
pawn_hips_rest_w = pawn.matrix_world @ pawn.data.bones[hips_name].head_local
inv_world = pawn.matrix_world.inverted()
arm_scale = pawn.matrix_world.to_scale().x

for pb in pawn.pose.bones:
    pb.rotation_mode = 'QUATERNION'

# arms: lay the pawn's hanging rest onto the clip's T-pose first (same as the march)
ref = clips[REST[0]]
ALIGN = {}


def wdir(arm, name):
    b = arm.data.bones[name]
    return ((arm.matrix_world @ b.tail_local) - (arm.matrix_world @ b.head_local)).normalized()


for n in bones:
    if GROUP[n] in ("AR", "AL") and n in ref.data.bones:
        ALIGN[n] = wdir(pawn, n).rotation_difference(wdir(ref, n))


def group_box(vg_name):
    vg = pawn_mesh.vertex_groups[vg_name].index
    pts = [pawn_mesh.matrix_world @ v.co for v in pawn_mesh.data.vertices
           if any(g.group == vg and g.weight > 0.5 for g in v.groups)]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return lo, hi


# the pawn's head sphere (rest, world)
lo, hi = group_box(P_ + "Head")
head_r = (hi.x - lo.x) * 0.5
head_centre_w = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, hi.z - head_r))
head_bone = pawn.data.bones[P_ + "Head"]
centre_in_head = head_bone.matrix_local.inverted() @ (inv_world @ head_centre_w)

# where each mitten's centre sits relative to its hand bone (bone-local, armature units): face targets place the
# mitten centre, not the wrist
HAND = {P_ + "RightHand": "Right", P_ + "LeftHand": "Left"}
MITTEN = {}
for n in HAND:
    mlo, mhi = group_box(n)
    b = pawn.data.bones[n]
    MITTEN[n] = b.matrix_local.to_quaternion().inverted() @ (inv_world @ ((mlo + mhi) * 0.5) - b.head_local)

# --- arms that reach the mittens (R926 3rd pass, user "팔 길이만 안 짤려 보이게 늘려서 이어지게"; made round after
# the fist-pump session found a stretched stub turns into a plank). The pawn's arm is a flat stub (skinned to Arm)
# with a floating mitten. The stub is KEPT for standing; two round tubes (on new bones TubeUp / TubeFore, both under
# the shoulder) and an elbow ball run shoulder -> elbow -> mitten. At the emote's start the tubes grow out of the stub
# while the stub shrinks into the shoulder; at the end they fold back (REACH below).
# Hands (and the forearm bone) hang off the shoulder so nothing drags or scales them; the pose maths still walks the
# original Arm -> ForeArm -> Hand chain (CHAIN).
SIDES = (("Right", -1.0), ("Left", 1.0))     # name, world X of that side (the pawn faces -Y)
CHAIN = {}
TUBE = {}
arm_to_mesh = pawn_mesh.matrix_world.inverted() @ pawn.matrix_world
bpy.context.view_layer.objects.active = pawn
bpy.ops.object.mode_set(mode='EDIT')
ebs = pawn.data.edit_bones
for side, _ in SIDES:
    sh = ebs[P_ + side + "Shoulder"]
    for s in ("ForeArm", "Hand"):
        e = ebs[P_ + side + s]
        CHAIN[e.name] = e.parent.name
        e.use_connect = False
        e.parent = sh
    a = ebs[P_ + side + "Arm"]
    for t in ("TubeUp", "TubeFore"):
        e = ebs.new(side + t)
        e.head, e.tail, e.roll = a.head.copy(), a.tail.copy(), a.roll
        e.parent = sh
        e.use_deform = True
bpy.ops.object.mode_set(mode='OBJECT')

me = pawn_mesh.data
for side, _ in SIDES:
    a = pawn.data.bones[P_ + side + "Arm"]
    vg = pawn_mesh.vertex_groups[a.name].index
    to_bone = a.matrix_local.inverted() @ arm_to_mesh.inverted()
    bm = bmesh.new()
    bm.from_mesh(me)
    dl = bm.verts.layers.deform.verify()
    loc = [to_bone @ v.co for v in bm.verts if v[dl].get(vg, 0.0) > 0.5]
    TUBE[side] = dict(y1=0.14, rad=max(math.hypot(p.x, p.z) for p in loc) * 0.62)
    faces = []
    for t in ("TubeUp", "TubeFore"):
        tb = pawn.data.bones[side + t]
        grp = pawn_mesh.vertex_groups.new(name=tb.name).index
        to_mesh = arm_to_mesh @ tb.matrix_local
        rings = []
        for y in (0.0, TUBE[side]["y1"]):
            ring = []
            for i in range(14):
                th = 2 * math.pi * i / 14
                v = bm.verts.new(to_mesh @ Vector((TUBE[side]["rad"] * math.cos(th), y,
                                                   TUBE[side]["rad"] * math.sin(th))))
                v[dl][grp] = 1.0
                ring.append(v)
            rings.append(ring)
        for i in range(14):
            j = (i + 1) % 14
            fc = bm.faces.new((rings[0][i], rings[0][j], rings[1][j], rings[1][i]))
            fc.smooth = True
            faces.append(fc)
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    bm.to_mesh(me)
    bm.free()
me.update()


def ball(name):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=10, radius=1.0)
    o = bpy.context.active_object
    o.name = name
    bpy.ops.object.shade_smooth()
    if pawn_mesh.active_material:
        o.data.materials.append(pawn_mesh.active_material)
    o.parent = pawn                      # armature space, so the whole-body squash below carries it
    return o


ELBOW = {side: ball("Elbow" + side) for side, _ in SIDES}


def reach_at(t):
    """0 = standing stub, 1 = full tubes. t = frames since emote start."""
    return smooth((t + 1) / 6.0) * (1.0 - smooth((t - (LENGTH - 7)) / 6.0))


def elbow(S, H, bend, sx):
    """Elbow between shoulder S and wrist H; bend 1 = straight, >1 pushes the elbow out and down."""
    d = H - S
    L = d.length
    half = 0.5 * L * max(bend, 1.0)
    if L < 1e-6 or half <= 0.5 * L + 1e-6:
        return S + d * 0.5
    pole = P_rot.inverted() @ Vector((sx * 0.6, 0.15, -1.0)).normalized()          # elbows down, a little out and back
    u = d / L
    perp = pole - u * pole.dot(u)
    if perp.length < 1e-6:
        return S + d * 0.5
    return S + d * 0.5 + perp.normalized() * math.sqrt(half * half - 0.25 * L * L)


def aim(q, d):
    y = q @ Vector((0, 1, 0))
    return y.rotation_difference(d.normalized()) @ q


def apply_pose(pose, frame):
    local, off, hands = pose
    delta_w = {}
    pose_m = {}
    for n in bones:
        b = pawn.data.bones[n]
        par = b.parent
        chain = pawn.data.bones[CHAIN[n]] if n in CHAIN else par
        delta_w[n] = (delta_w[chain.name] @ local[n]) if chain else local[n]
        rest_arm = b.matrix_local.to_quaternion()
        world_rot = delta_w[n] @ ALIGN.get(n, Quaternion()) @ P_rot @ rest_arm
        target_arm = P_rot.inverted() @ world_rot
        if par:
            rel = chain.matrix_local.inverted() @ b.matrix_local
            head = (pose_m[chain.name] @ rel).translation
            if n in HAND:
                v, w, f, tgt = hands[HAND[n]]
                hp = pose_m[head_bone.name]
                centre = hp @ centre_in_head
                if w > 0 and f < 1:
                    by_head = centre + (P_rot.inverted() @ v) * head_r / arm_scale
                    head = head.lerp(by_head, w * (1 - f))
                if f > 0:
                    # the face target turns with the head: rest axes -> the head bone's current turn
                    head_turn = hp.to_quaternion() @ head_bone.matrix_local.to_quaternion().inverted()
                    mitten = centre + head_turn @ (P_rot.inverted() @ tgt) * head_r / arm_scale
                    wrist = mitten - target_arm @ MITTEN[n]
                    head = head.lerp(wrist, f)
        else:
            head = inv_world @ (pawn_hips_rest_w + off * pawn_hips_rest_w.z)
        m = Matrix.Translation(head) @ target_arm.to_matrix().to_4x4()
        pose_m[n] = m
        basis = ((pose_m[par.name] @ (par.matrix_local.inverted() @ b.matrix_local)).inverted() @ m) if par \
            else (b.matrix_local.inverted() @ m)
        loc, rot, _ = basis.decompose()
        pb = pawn.pose.bones[n]
        pb.rotation_quaternion = rot
        pb.keyframe_insert("rotation_quaternion", frame=frame)
        if not par or n in CHAIN:
            pb.location = loc
            pb.keyframe_insert("location", frame=frame)
    # round arms: shoulder -> elbow -> into the wrist, grown out of the stub at the start and folded back at the end
    e = reach_at(frame - E0)
    for side, sx in SIDES:
        st = TUBE[side]
        an, hn = P_ + side + "Arm", P_ + side + "Hand"
        sh = pawn.data.bones[P_ + side + "Shoulder"]
        S = pose_m[an].translation
        H = pose_m[hn].translation
        f = hands[side][2]
        bend = 1.1 + 0.12 * f                          # a soft elbow; wider reads as wings on this little body
        E = elbow(S, H, bend, sx)
        # turn the mitten so its open wrist faces down the forearm (the tube then plugs it; the hole never shows),
        # keeping the mitten centre where it was, then re-solve the elbow for the moved wrist
        hb = pawn.data.bones[hn]
        centre = pose_m[hn] @ MITTEN[hn]
        r0 = pose_m[hn].to_quaternion()
        r1 = r0.slerp(aim(r0, H - E), e) if (H - E).length > 1e-6 else r0
        H = centre - r1 @ MITTEN[hn]
        E = elbow(S, H, bend, sx)
        pose_m[hn] = Matrix.Translation(H) @ r1.to_matrix().to_4x4()
        basis = (pose_m[sh.name] @ (sh.matrix_local.inverted() @ hb.matrix_local)).inverted() @ pose_m[hn]
        loc, rot, _ = basis.decompose()
        pb = pawn.pose.bones[hn]
        pb.location, pb.rotation_quaternion = loc, rot
        pb.keyframe_insert("location", frame=frame)
        pb.keyframe_insert("rotation_quaternion", frame=frame)
        over = st["rad"] * 0.6                         # a little into the mitten: no gap
        for t, p0, p1 in (("TubeUp", S, E), ("TubeFore", E, H)):
            tb = pawn.data.bones[side + t]
            d = p1 - p0
            q = aim(pose_m[an].to_quaternion(), d) if d.length > 1e-6 else pose_m[an].to_quaternion()
            sy = max((d.length + over) / st["y1"], 0.05) * e + 0.01
            sr = 0.3 + 0.7 * e                         # thin while growing out of the stub
            m = Matrix.Translation(p0) @ q.to_matrix().to_4x4() @ Matrix.Diagonal((sr, sy, sr, 1.0))
            basis = (pose_m[sh.name] @ (sh.matrix_local.inverted() @ tb.matrix_local)).inverted() @ m
            loc, rot, scl = basis.decompose()
            pb = pawn.pose.bones[tb.name]
            pb.rotation_mode = 'QUATERNION'
            pb.location, pb.rotation_quaternion, pb.scale = loc, rot, scl
            for path in ("location", "rotation_quaternion", "scale"):
                pb.keyframe_insert(path, frame=frame)
        pb = pawn.pose.bones[an]                       # the flat stub shrinks into the shoulder meanwhile
        pb.scale = (max(1.0 - e, 0.001),) * 3
        pb.keyframe_insert("scale", frame=frame)
        o = ELBOW[side]
        o.location = E
        o.scale = (max(st["rad"] * 1.08 * e, 1e-4),) * 3
        o.keyframe_insert("location", frame=frame)
        o.keyframe_insert("scale", frame=frame)


total = LEAD + LENGTH + TAIL
poses = [pose_at(f - E0) for f in range(1, total + 1)]

# The big head follows the body a beat late: it trails a smoothed copy of the body's height, nodding down while the
# body shoots up and lifting while it drops (then catches up).
lag_z = poses[0][1].z
for i, (local, off, hands) in enumerate(poses):
    lag_z += (off.z - lag_z) * 0.35
    local = dict(local)
    turn(local, "Head", (1, 0, 0), math.radians(max(min(55.0 * (off.z - lag_z), 14.0), -14.0)))
    poses[i] = (local, off, hands)

for f, p in enumerate(poses, start=1):
    apply_pose(p, f)
scene.frame_start, scene.frame_end = 1, total


def bump(t, c, w):
    return math.exp(-((t - c) / w) ** 2)


# squash and stretch of the whole drawn body (scaled about the feet, volume kept): stretches on the leap and the
# peek pops, squashes on the anticipation dip, the crouch landing and the end of the rise
for f in range(1, total + 1):
    t = f - E0
    sz = (1.0 - 0.06 * bump(t, 1.5, 1.2) + 0.08 * bump(t, 5.5, 1.6) - 0.05 * bump(t, 10, 1.5)
          - 0.07 * bump(t, 21, 2.0) + 0.02 * bump(t, 26, 1.5)
          + 0.04 * bump(t, 24 + 10, 1.5) + 0.04 * bump(t, 24 + 34, 1.5)
          + 0.03 * bump(t, 100, 3.0) - 0.025 * bump(t, 109, 2.0))
    pawn.scale = (1.0 / math.sqrt(sz), 1.0 / math.sqrt(sz), sz)
    pawn.keyframe_insert("scale", frame=f)

for arm in clips.values():
    arm.animation_data.action = None    # clips are no longer needed to evaluate
    arm.hide_viewport = True

# ---------------------------------------------------------------- "!" over the head (preview stand-in for the effect)
bm = bmesh.new()
bar_h, bar_r = head_r * 0.55, head_r * 0.11
bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=bar_r * 0.65, radius2=bar_r * 1.25, depth=bar_h,
                      matrix=Matrix.Translation((0, 0, bar_r * 2.6 + bar_h / 2)))
bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=bar_r * 1.05)
me = bpy.data.meshes.new("Exclaim")
bm.to_mesh(me)
excl = bpy.data.objects.new("Exclaim", me)
scene.collection.objects.link(excl)
em = bpy.data.materials.new("ExclaimMat")
em.use_nodes = True
eb_ = next(n for n in em.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
eb_.inputs["Base Color"].default_value = (1.0, 0.25, 0.12, 1)
eb_.inputs["Roughness"].default_value = 0.5
me.materials.append(em)
excl.parent = pawn
excl.parent_type = 'BONE'
excl.parent_bone = head_bone.name
rest_parent = pawn.matrix_world @ head_bone.matrix_local @ Matrix.Translation((0, head_bone.length, 0))
excl.matrix_parent_inverse = rest_parent.inverted()
excl_base = Vector((head_centre_w.x + head_r * 0.35, head_centre_w.y, hi.z + head_r * 0.25))


def excl_key(t, scale, tilt=0.0):
    excl.location = excl_base
    excl.rotation_euler = (0, math.radians(18) + tilt, 0)
    excl.scale = (scale,) * 3
    for path in ("location", "rotation_euler", "scale"):
        excl.keyframe_insert(path, frame=E0 + t)


excl_key(0, 0.0)
excl_key(1, 0.0)
excl_key(4, 1.35)
excl_key(6, 1.0)
excl_key(14, 1.0)
excl_key(18, 0.0)

# ---------------------------------------------------------------- stage (same as the march)
H_ALL = max((pawn_mesh.matrix_world @ Vector(c)).z for c in pawn_mesh.bound_box)
bpy.ops.mesh.primitive_plane_add(size=H_ALL * 12, location=(0, 0, 0))
floor = bpy.context.active_object
fm = bpy.data.materials.new("Floor")
fm.use_nodes = True
fb = next(n for n in fm.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
fb.inputs["Base Color"].default_value = (0.42, 0.44, 0.47, 1)
floor.data.materials.append(fm)

world = bpy.data.worlds.new("W")
scene.world = world
world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs[0].default_value = (0.62, 0.68, 0.76, 1)
bg.inputs[1].default_value = 0.9

sun_d = bpy.data.lights.new("Sun", 'SUN')
sun_d.energy = 3.5
sun_d.angle = math.radians(5)      # soft shadows: a floating mitten's hard shadow on the skirt reads as a hole
sun = bpy.data.objects.new("Sun", sun_d)
scene.collection.objects.link(sun)
sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(35))

target = bpy.data.objects.new("Target", None)
scene.collection.objects.link(target)
bb = [pawn_mesh.matrix_world @ Vector(c) for c in pawn_mesh.bound_box]
CENTER = Vector((sum(v.x for v in bb) / 8, sum(v.y for v in bb) / 8, H_ALL * 0.5))
target.location = CENTER
cam_d = bpy.data.cameras.new("Cam")
cam_d.lens = 50
cam = bpy.data.objects.new("Cam", cam_d)
scene.collection.objects.link(cam)
VIEWS = {   # the pawn faces -Y
    "front34": CENTER + Vector((-H_ALL * 1.3, -H_ALL * 2.4, H_ALL * 0.45)),
    "front": CENTER + Vector((0, -H_ALL * 2.75, H_ALL * 0.2)),
    "close": CENTER + Vector((-H_ALL * 0.5, -H_ALL * 1.7, H_ALL * 0.5)),   # checks the mittens on the face
    "side": CENTER + Vector((H_ALL * 2.75, 0, H_ALL * 0.25)),
    "far": CENTER + Vector((-H_ALL * 5.0, -H_ALL * 10.0, H_ALL * 4.5)),   # about how far a match camera sits
}
cam.location = VIEWS["front34"]
tr = cam.constraints.new('TRACK_TO')
tr.target = target
scene.camera = cam

for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
    try:
        scene.render.engine = eng
        break
    except TypeError:
        pass
scene.render.resolution_x = scene.render.resolution_y = 640
scene.render.film_transparent = False

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "pawn_cover_eyes.blend"))

# ---------------------------------------------------------------- output
STILLS = (-1, 4, 12, 23, 28, 33, 40, 46, 50, 58, 64, 70, 82, 98, 112)
if MODE == "stills":
    scene.render.resolution_x = scene.render.resolution_y = 360
    views = argv[2].split(",") if len(argv) > 2 else ["front34", "front", "side"]
    for view in views:
        cam.location = VIEWS[view]
        for t in STILLS:
            scene.frame_set(E0 + t)
            scene.render.filepath = os.path.join(OUT, view, "still_%02d.png" % (t + 1))
            bpy.ops.render.render(write_still=True)
elif MODE == "video":
    views = argv[2].split(",") if len(argv) > 2 else ["front34", "far"]
    ims = scene.render.image_settings
    try:
        ims.media_type = 'VIDEO'
    except (AttributeError, TypeError):
        pass
    ims.file_format = 'FFMPEG'
    scene.render.ffmpeg.format = 'MPEG4'
    scene.render.ffmpeg.codec = 'H264'
    scene.render.ffmpeg.constant_rate_factor = 'HIGH'
    for view in views:
        cam.location = VIEWS[view]
        scene.render.filepath = os.path.join(OUT, "pawn_cover_eyes_%s_" % view)
        bpy.ops.render.render(animation=True)
print("DONE", MODE, OUT)
