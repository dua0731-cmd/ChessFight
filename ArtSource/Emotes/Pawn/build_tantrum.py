# Pawn anger emote "pound the ground and cry" (EMOTE_SCRIPTS 2.5) - preview builder.
#
# Run with Blender in background:
#   blender -b --factory-startup --python build_tantrum.py -- <mode> <out_dir>
#   mode: stills (key frames as PNG + one montage) | video (MP4) | blend (save .blend only)
#
# Same retargeting as build_basic_march.py (copied, that file stays as it is): each bone's world-space rotation away
# from the Mixamo T-pose is copied onto Assets/Art/Pawn/Pawn.fbx, arms are first laid along the clip's T-pose,
# exaggerated per body part, hands near the head are placed by the pawn's big head. On top of that this emote needs:
#   - mirrored clips (the right-handed Banging Fist and right-footed Stomping also drive the other side),
#   - arms from one clip over the body of another (pounding arms over the kneel),
#   - hand pins: the pawn's arm stubs are far too short to reach the floor from a kneel, so a pinned mitten is placed
#     at a point in the world and the stub turns toward it (the pawn's hands float anyway),
#   - the handkerchief, a small prop made in code.
# The body only changes on screen: the hit box stays standing (EMOTE_SCRIPTS 1). Effects (steam, tears, cracks) are
# Unity's job and are not in this preview.

import bpy, bmesh, math, os, sys
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
PAWN = os.path.join(REPO, "Assets", "Art", "Pawn", "Pawn.fbx")
CLIPS = os.path.join(HERE, "Mixamo")
USED = ("Angry", "Stomping", "KneelingDown", "BangingFist", "StandUpFromKneel", "Crying")

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
MODE = argv[0] if argv else "stills"
OUT = argv[1] if len(argv) > 1 else os.path.join(HERE, "Preview")
os.makedirs(OUT, exist_ok=True)

FPS = 30
LEAD = 15          # idle frames before the emote
LENGTH = 150       # 5.0 s
TAIL = 15          # idle frames after
E0 = LEAD + 1      # first emote frame
FADE = 3           # crossfade frames at every boundary
SETTLE = 5         # last frames blend back to the standing pose

P_ = "mixamorig:"

# ---------------------------------------------------------------- timeline (frames from emote start)
SHAKE = (0, 18)        # 0.0 - 0.6  fists clenched, trembling
STOMP = (18, 36)       # 0.6 - 1.2  hop and stomp, twice
KNEEL = (36, 48)       # 1.2 - 1.6  flop onto the knees
POUND = (48, 108)      # 1.6 - 3.6  six alternating fists on the floor, faster and faster
SLAM = (108, 130)      # 3.6 - 4.33 both fists "쾅", forehead "콩"
RISE = (130, 150)      # 4.33 - 5.0 sniffles up, wipes the eyes with a handkerchief
# the six hits, frames from emote start: gaps 13, 11, 9, 8, 7 (getting faster); right, left, right, ...
HITS = [57, 70, 81, 90, 98, 105]
SLAM_HIT = 118         # both fists
BONK = 124             # forehead on the floor

# exaggeration per body part: (legs, arms, spine+hips, head)
K_STAND = (1.0, 1.0, 1.0, 1.0)

# The pawn's body is wider than its arms are long (see build_basic_march.py): arms are lifted out sideways.
SPREAD = {"rest": 50, "shake": 50, "stomp": 50, "kneel": 40, "pound": 30, "slam": 30, "rise": 35}

HEAD_NEAR, HEAD_FAR = 2.2, 3.6
HEAD_REACH = 1.0
AIM = 0.9          # (kept for the pin tuples; the two-tube arms always reach their mitten)

LEG = ("UpLeg", "Leg", "Foot", "Toe")
ARM = ("Shoulder", "Arm", "ForeArm", "Hand")


def part(name):
    n = name[len(P_):]
    if any(n.startswith(s) for s in ("Left", "Right")):
        core = n[4:] if n.startswith("Left") else n[5:]
        if any(core.startswith(s) for s in LEG):
            return 0
        if any(core.startswith(s) for s in ARM):
            return 1
    if n.startswith("Neck") or n.startswith("Head"):
        return 3
    return 2


def side_of(name):
    n = name[len(P_):]
    return "Left" if n.startswith("Left") else "Right" if n.startswith("Right") else None


def mirror_name(name):
    s = side_of(name)
    if s is None:
        return name
    return P_ + ("Right" if s == "Left" else "Left") + name[len(P_) + len(s):]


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


def lerp(a, b, u):
    return a + (b - a) * u


# ---------------------------------------------------------------- scene
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = FPS

pawn, pawn_objs = import_fbx(PAWN)
if pawn.animation_data:
    pawn.animation_data.action = None
pawn_mesh = next(o for o in pawn_objs if o.type == 'MESH')
SIDES = (("Right", -1.0), ("Left", 1.0))     # name, world X of that side (the pawn faces -Y)
P_rot = rot3(pawn.matrix_world).to_quaternion()
arm_to_mesh = pawn_mesh.matrix_world.inverted() @ pawn.matrix_world
ORIG_PARENT = {b.name: (b.parent.name if b.parent else None) for b in pawn.data.bones}

# --- two-segment arms (same as build_fist_pump.py). The pawn's arm is a short flat stub (skinned to Arm) and a
# floating mitten (Hand). Stretched, the stub becomes a plank, so it is replaced by two round tubes along the Arm and
# ForeArm bones (unit length y1: pose scale Y = wanted length / y1) and an elbow ball. ForeArm and Hand are
# re-parented to the Shoulder so the stretched upper arm does not drag them; poses still follow the original chain.
STUB = {}
me = pawn_mesh.data
for side, _ in SIDES:
    a, f = (pawn.data.bones[P_ + side + s] for s in ("Arm", "ForeArm"))
    vg = pawn_mesh.vertex_groups[a.name].index
    fg = pawn_mesh.vertex_groups.get(f.name) or pawn_mesh.vertex_groups.new(name=f.name)
    to_bone = a.matrix_local.inverted() @ arm_to_mesh.inverted()
    bm = bmesh.new()
    bm.from_mesh(me)
    dl = bm.verts.layers.deform.verify()
    verts = [v for v in bm.verts if v[dl].get(vg, 0.0) > 0.5]
    loc = [to_bone @ v.co for v in verts]
    rad = max(math.hypot(q.x, q.z) for q in loc)
    STUB[side] = dict(y1=0.14, rad=rad * 0.62)
    bmesh.ops.delete(bm, geom=verts, context='VERTS')
    seg = 14
    new_faces = []
    for bone, grp in ((a, vg), (f, fg.index)):
        to_mesh = arm_to_mesh @ bone.matrix_local
        rings = []
        for y in (0.0, STUB[side]["y1"]):
            ring = []
            for i in range(seg):
                t_ = 2 * math.pi * i / seg
                v = bm.verts.new(to_mesh @ Vector((STUB[side]["rad"] * math.cos(t_), y,
                                                   STUB[side]["rad"] * math.sin(t_))))
                v[dl][grp] = 1.0
                ring.append(v)
            rings.append(ring)
        for i in range(seg):
            j = (i + 1) % seg
            fc = bm.faces.new((rings[0][i], rings[0][j], rings[1][j], rings[1][i]))
            fc.smooth = True
            new_faces.append(fc)
    bmesh.ops.recalc_face_normals(bm, faces=new_faces)
    bm.to_mesh(me)
    bm.free()
me.update()

clips = {}
for name in USED:
    arm, objs = import_fbx(os.path.join(CLIPS, name + ".fbx"))
    arm.name = "clip_" + name
    arm.hide_render = True
    clips[name] = arm

bones = [b.name for b in pawn.data.bones]        # parents come before children


def rest_world_rot(arm, name):
    return (rot3(arm.matrix_world) @ rot3(arm.data.bones[name].matrix_local)).to_quaternion()


# A pose is (local, off, hands, pins):
#   local: bone -> world-space rotation delta relative to the parent's delta
#   off:   hips offset in hips heights
#   hands: side -> (finger tip position from the head centre in head radii, weight of head placement)
#   pins:  side -> (world position for the hand bone, weight)
_cache = {}


def sample(clip_name, src, mirror=False):
    key = (clip_name, round(src, 3), mirror)
    if key in _cache:
        return copy_pose(_cache[key])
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
    hb = arm.pose.bones[hips]
    rest_head = arm.matrix_world @ arm.data.bones[hips].head_local
    cur_head = arm.matrix_world @ hb.head

    def wpos(n):
        return arm.matrix_world @ arm.pose.bones[P_ + n].head
    h0, h1 = wpos("Head"), wpos("HeadTop_End")
    centre, radius = (h0 + h1) * 0.5, (h1 - h0).length * 0.5
    hands = {}
    for side in ("Right", "Left"):
        v = (wpos(side + "HandIndex3") - centre) / radius
        d = v.length
        u = min(max((d - HEAD_NEAR) / (HEAD_FAR - HEAD_NEAR), 0.0), 1.0)
        hands[side] = (v, 1.0 - u * u * (3 - 2 * u))
    pose = (local, (cur_head - rest_head) / max(rest_head.z, 1e-3), hands, {})
    if mirror:
        pose = mirror_pose(pose)
    _cache[key] = pose
    return copy_pose(pose)


def copy_pose(p):
    local, off, hands, pins = p
    return ({n: q.copy() for n, q in local.items()}, off.copy(),
            {s: (v.copy(), w) for s, (v, w) in hands.items()}, {s: (pv[0].copy(),) + tuple(pv[1:]) for s, pv in pins.items()})


def mirror_pose(p):
    """Left <-> right across the pawn's X = 0 plane (the pawn faces -Y)."""
    local, off, hands, pins = p
    mq = lambda q: Quaternion((q.w, q.x, -q.y, -q.z))
    mv = lambda v: Vector((-v.x, v.y, v.z))
    other = {"Left": "Right", "Right": "Left"}
    return ({mirror_name(n): mq(q) for n, q in local.items()}, mv(off),
            {other[s]: (mv(v), w) for s, (v, w) in hands.items()},
            {other[s]: (mv(pv[0]),) + tuple(pv[1:]) for s, pv in pins.items()})


def exaggerate(pose, k, spread=0.0):
    local, off, hands, pins = pose
    out = {n: scale_quat(q, k[part(n)]) for n, q in local.items()}
    if spread:
        a = math.radians(spread)
        out[P_ + "RightArm"] = Quaternion((0, 1, 0), a) @ out[P_ + "RightArm"]
        out[P_ + "LeftArm"] = Quaternion((0, 1, 0), -a) @ out[P_ + "LeftArm"]
    return out, off, hands, pins


def take_arm(body, arms, side):
    """Puts one arm (and its hand placement) of pose `arms` on pose `body`."""
    local, off, hands, pins = body
    for n in arms[0]:
        if part(n) == 1 and side_of(n) == side:
            local[n] = arms[0][n].copy()
    hands[side] = (arms[2][side][0].copy(), arms[2][side][1])
    return body


def blend(a, b, w):
    la, oa, ha, pa = a
    lb, ob, hb, pb = b
    hands = {s: (ha[s][0].lerp(hb[s][0], w), ha[s][1] + (hb[s][1] - ha[s][1]) * w) for s in ha}
    pins = {}
    for s in set(pa) | set(pb):
        va, wa = pa.get(s, (None, 0.0))[:2]
        vb, wb = pb.get(s, (None, 0.0))[:2]
        v = va.lerp(vb, w) if (va is not None and vb is not None) else (va if vb is None else vb)
        aa = pa[s][2] if s in pa and len(pa[s]) > 2 else AIM
        ab = pb[s][2] if s in pb and len(pb[s]) > 2 else AIM
        pins[s] = (v, wa + (wb - wa) * w, aa + (ab - aa) * w)
    return {n: la[n].slerp(lb[n], w) for n in la}, oa.lerp(ob, w), hands, pins


def turn(local, bone, axis, angle):
    local[P_ + bone] = Quaternion(axis, angle) @ local[P_ + bone]


def world_delta(local, bone):
    chain = []
    while bone:
        chain.append(bone)
        bone = ORIG_PARENT[bone]
    q = Quaternion()
    for n in reversed(chain):
        q = q @ local[n]
    return q


def clamp01(x):
    return min(max(x, 0.0), 1.0)


def bump(t, centre, width):
    """0 .. 1 .. 0 around `centre`, `width` each side."""
    x = 1.0 - abs(t - centre) / float(width)
    return smooth(x) if x > 0 else 0.0


# ---------------------------------------------------------------- pawn measurements (rest, world)
H_ALL = max((pawn_mesh.matrix_world @ Vector(c)).z for c in pawn_mesh.bound_box)
head_vg = pawn_mesh.vertex_groups[P_ + "Head"].index
pts = [pawn_mesh.matrix_world @ v.co for v in pawn_mesh.data.vertices
       if any(g.group == head_vg and g.weight > 0.5 for g in v.groups)]
lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
head_r = (hi.x - lo.x) * 0.5
head_centre_w = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, hi.z - head_r))

# ground spots for the fists: in front of the skirt, a little wider than the shoulders. Hand bone heads sit near
# the middle of the mitten, so a pinned hand is lifted by about half a mitten.
FIST_X, FIST_Y, FIST_Z = 0.17 * H_ALL, -0.30 * H_ALL, 0.075 * H_ALL
FIST_UP = 0.55 * H_ALL           # how high a fist goes between hits (pounding)
FIST_UP_SLAM = 0.95 * H_ALL      # both fists up before the big slam


def fist_pin(side, lift, fwd=0.0):
    sx = -1.0 if side == "Right" else 1.0
    # a raised fist goes up beside the head, not in front of the face
    k = lift / H_ALL
    return Vector((sx * FIST_X * (1.0 + 0.5 * k), FIST_Y + fwd + 0.45 * H_ALL * k, FIST_Z + lift))


# ---------------------------------------------------------------- segments
KNEEL_SRC = 70          # KneelingDown frame used as the kneeling hold
KNEEL_DROP = 0.8        # the kneel lowers the pawn's hips less than a human's: the skirt would sink into the floor


def kneel_body(u_in=1.0):
    p = sample("KneelingDown", lerp(30, KNEEL_SRC, u_in))
    p[1].z *= KNEEL_DROP
    return p


def hand_phase(t, hits, start):
    """-> lift (0 on the floor .. 1 at the top) of a fist that lands at frames `hits`."""
    prev = start - 12
    for h in hits:
        if t <= h:
            span = h - prev
            slam = max(2.5, 0.3 * span)                   # the fall is quick
            rest = min(3.0, 0.2 * span)                   # stays down a moment after the previous hit
            if t < prev + rest:
                return 0.0
            if t < h - slam:
                return smooth((t - prev - rest) / max(h - slam - prev - rest, 1e-3)) ** 0.7
            x = (t - (h - slam)) / slam
            return 1.0 - x * x                              # accelerates into the floor
        prev = h
    return 0.0


def seg_shake(t):
    u = t / float(SHAKE[1] - SHAKE[0])
    p = exaggerate(sample("Angry", 1.0), K_STAND, SPREAD["shake"])
    local, off, hands, pins = p
    w = smooth(u * 3)
    # chest hunched: boiling (shoulders stay: raised, they open a hole where the arm stubs join the body)
    turn(local, "Spine2", (1, 0, 0), math.radians(7) * w)
    turn(local, "Head", (1, 0, 0), math.radians(6) * w)
    # trembling, growing, about 14 shakes a second
    amp = 0.3 + 0.7 * u
    ph = t * 2 * math.pi * 14 / FPS
    turn(local, "Hips", (0, 0, 1), math.radians(3.0) * amp * math.sin(ph))
    turn(local, "Spine1", (0, 1, 0), math.radians(2.5) * amp * math.sin(ph * 1.3 + 1))
    off.x += 0.03 * amp * math.sin(ph * 0.9)
    off.z -= 0.06 * w                                     # squashed down with rage
    # both fists clenched in front of the chest, shaking (the mittens are pinned: the Angry clip folds its arms)
    for side, sx in (("Right", -1.0), ("Left", 1.0)):
        jit = Vector((0.006 * math.sin(ph * 1.1 + sx), 0, 0.01 * math.sin(ph + sx * 2))) * amp * H_ALL
        pins[side] = (Vector((sx * 0.20, -0.22, 0.47)) * H_ALL + jit, w)
    return p


def seg_stomp(t):
    u = t / float(STOMP[1] - STOMP[0])
    half = u * 2.0
    i = min(int(half), 1)
    v = half - i
    # each half: hop up off both feet (0 .. 0.45), slam one foot down (0.45 .. 0.75), hold
    src = 11 + 11.5 * smooth(min(max((v - 0.15) / 0.6, 0.0), 1.0))
    p = exaggerate(sample("Stomping", src, mirror=(i == 1)), (1.5, 1.3, 0.12, 0.25), SPREAD["stomp"])
    local, off, hands, pins = p
    dip = bump(v, 0.06, 0.08)                                          # anticipation: sinks before it jumps
    hop = math.sin(math.pi * clamp01((v - 0.1) / 0.5))
    off.z += 0.6 * hop - 0.12 * dip                                                 # "펄쩍"
    land = smooth((v - 0.6) / 0.15) * (1 - smooth((v - 0.85) / 0.15))
    off.z -= 0.12 * land
    # fists punch down beside the body with each stomp
    body_z = pawn_hips_rest_w.z * (off.z)
    for side, sx in (("Right", -1.0), ("Left", 1.0)):
        pins[side] = (Vector((sx * 0.30 * H_ALL, -0.10 * H_ALL, 0.40 * H_ALL + body_z - 0.08 * H_ALL * land)), 0.85)
    return p


def seg_kneel(t):
    u = t / float(KNEEL[1] - KNEEL[0])
    # flops: speeds up into the floor (u^2), a small bounce at the end
    x = min(u / 0.75, 1.0)
    p = exaggerate(kneel_body(x * x), (1.0, 1.0, 0.5, 0.5), SPREAD["kneel"])
    local, off, hands, pins = p
    b = smooth((u - 0.75) / 0.1) * (1 - smooth((u - 0.85) / 0.15))
    off.z += 0.06 * b
    turn(local, "Spine2", (1, 0, 0), math.radians(8) * smooth(u))
    return p


def pound_pose(t, both_hits=None):
    """Kneeling, leaning over the floor, fists pinned to the floor spots and lifted by the hit timing."""
    base = exaggerate(kneel_body(), (1.0, 1.0, 0.5, 0.5), SPREAD["pound"])
    local, off, hands, pins = base
    if both_hits is None:
        lr = hand_phase(t, HITS[0::2], POUND[0])
        ll = hand_phase(t, HITS[1::2], POUND[0])
    else:
        lr = ll = both_hits
    up = FIST_UP if both_hits is None else FIST_UP_SLAM
    # arm shapes from Banging Fist (raised 21 .. on the table 11); the left one mirrored
    for side, lift in (("Right", lr), ("Left", ll)):
        arm_p = exaggerate(sample("BangingFist", lerp(11, 21, lift), mirror=(side == "Left")), (1, 1.2, 1, 1), 0)
        take_arm(base, arm_p, side)
        hands[side] = (hands[side][0], 0.0)
        pins[side] = (fist_pin(side, lift * up), 1.0)
    # leans over the floor; bobs with each hit, head thrown back a little (wailing)
    hit_bob = max(1 - lr, 1 - ll)
    lean = 22 + 8 * hit_bob
    turn(local, "Spine", (1, 0, 0), math.radians(lean * 0.5))
    turn(local, "Spine1", (1, 0, 0), math.radians(lean * 0.5))
    turn(local, "Head", (1, 0, 0), -math.radians(14))
    # rocks toward the hitting side
    turn(local, "Spine1", (0, 1, 0), math.radians(6) * (lr - ll))
    return base


def seg_pound(t):
    return pound_pose(POUND[0] + t)


def seg_slam(t):
    a = SLAM[0] + t
    # both up (to the slam), down "쾅", then forehead "콩"
    if a < SLAM_HIT:
        x = (a - SLAM[0]) / float(SLAM_HIT - SLAM[0])
        lift = smooth(x / 0.7) if x < 0.7 else 1.0 - ((x - 0.7) / 0.3) ** 2
    else:
        lift = 0.0
    p = pound_pose(a, both_hits=lift)
    local, off, hands, pins = p
    # rear back while winding up, then fold over onto the forehead
    back = smooth((a - SLAM[0]) / 6.0) * (1 - smooth((a - (SLAM_HIT - 2)) / 2.0))
    turn(local, "Spine1", (1, 0, 0), -math.radians(18) * back)
    off.z += 0.10 * back
    fold = smooth((a - SLAM_HIT) / float(BONK - SLAM_HIT))
    fold = fold - 0.12 * smooth((a - BONK) / 2.0) * (1 - smooth((a - BONK - 2) / 3.0))  # tiny bounce off the floor
    unfold = smooth((a - (BONK + 3)) / float(SLAM[1] - BONK - 3)) * 0.35
    f = max(fold - unfold, 0.0)
    for b, ang in (("Spine", 24), ("Spine1", 26), ("Spine2", 22)):
        turn(local, b, (1, 0, 0), math.radians(ang) * f)
    turn(local, "Head", (1, 0, 0), math.radians(14 + 4) * f)    # undo the wail tilt, then nod in
    return p


def seg_rise(t):
    u = t / float(RISE[1] - RISE[0])
    # body: stands up from the kneel (fast); right arm: rubbing the eyes (Crying) with the handkerchief
    body = exaggerate(sample("StandUpFromKneel", lerp(6, 46, smooth(u / 0.55))), (1.0, 1.0, 0.4, 0.5), SPREAD["rise"])
    body[1].z *= KNEEL_DROP + (1 - KNEEL_DROP) * smooth(u / 0.55)
    cry = exaggerate(sample("Crying", lerp(30, 95, u)), (1.0, 1.0, 1.0, 1.0), SPREAD["rise"])
    take_arm(body, cry, "Right")
    local, off, hands, pins = body
    # rubbing: the clip's hand stops at a human cheek, below the pawn's eye line - the mitten goes to the front of the
    # big head (head radii from its centre; -Y is the face) and rubs side to side across the eye
    v, w = hands["Right"]
    rub = smooth((u - 0.2) / 0.12) * (1 - smooth((u - 0.82) / 0.12))
    eye = Vector((-0.38, -1.1, -0.2)) + \
        Vector((0.32 * math.sin(u * 2 * math.pi * 3.0), 0, 0.14 * math.cos(u * 2 * math.pi * 3.0))) * rub
    hands["Right"] = (v.lerp(eye, rub), max(w, rub))
    # sniffles: little shoulder hitches, head hangs a bit
    turn(local, "Spine2", (1, 0, 0), math.radians(5) * (0.5 + 0.5 * math.sin(u * 2 * math.pi * 2.5)) * rub)
    turn(local, "Head", (1, 0, 0), math.radians(8) * rub)
    return body


SEGMENTS = [
    # name,    (start, end), pose(t in frames from the segment start)
    ("shake", SHAKE, seg_shake),
    ("stomp", STOMP, seg_stomp),
    ("kneel", KNEEL, seg_kneel),
    ("pound", POUND, seg_pound),
    ("slam", SLAM, seg_slam),
    ("rise", RISE, seg_rise),
]

rest_pose = exaggerate(sample("Stomping", 1.0), K_STAND, SPREAD["rest"])


def pose_at(t):
    """t = frames since emote start (may be outside 0..LENGTH)."""
    if t < 0 or t >= LENGTH:
        return copy_pose(rest_pose)
    if t < FADE:
        p = SEGMENTS[0][2](t)
        return blend(copy_pose(rest_pose), p, smooth((t + 1) / float(FADE + 1)))
    for i, (name, (s, e), fn) in enumerate(SEGMENTS):
        if s <= t < e:
            p = fn(t - s)
            if i > 0 and t < s + FADE:
                ps, pe = SEGMENTS[i - 1][1]
                w = (t - s + 1) / float(FADE + 1)
                p = blend(SEGMENTS[i - 1][2](pe - ps), p, w)
            if t >= LENGTH - SETTLE:
                w = (t - (LENGTH - SETTLE) + 1) / float(SETTLE)
                p = blend(p, copy_pose(rest_pose), w * w * (3 - 2 * w))
            return p
    return copy_pose(rest_pose)


HEAD_LAG, HEAD_LAG_MIX = 3, 0.55     # the big head trails the body by a few frames (follow-through)


def pose_final(t):
    p = pose_at(t)
    if 0 <= t < LENGTH + HEAD_LAG:
        local = p[0]
        late = pose_at(t - HEAD_LAG)[0]
        target = world_delta(local, P_ + "Head").slerp(world_delta(late, P_ + "Head"), HEAD_LAG_MIX)
        local[P_ + "Head"] = world_delta(local, P_ + "Neck").inverted() @ target
    return p


ARM_IN, ARM_OUT = 7, 7    # frames: the arms grow out of the stubs as the emote starts and fold back in at the end


def arm_k(t):
    """0 = the model's own short stub and floating mitten (standing, as in the game), 1 = full arm to the mitten."""
    if t < 0 or t >= LENGTH:
        return 0.0
    return smooth(t / float(ARM_IN)) * (1.0 - smooth((t - (LENGTH - ARM_OUT)) / float(ARM_OUT)))


def squash(t):
    """Whole-body squash (-) / stretch (+), volume kept: squashed on every landing and hit, stretched in the air."""
    if t < 0 or t >= LENGTH:
        return 0.0
    sq = -0.04 * smooth(t / 6.0) * (1 - smooth((t - SHAKE[1]) / 3.0))            # boiling, pressed down
    for i in range(2):                                                          # two hops and stomps
        h0 = STOMP[0] + i * 9
        sq += -0.07 * bump(t, h0 + 0.5, 1.5) + 0.09 * bump(t, h0 + 3, 2) - 0.11 * bump(t, h0 + 6.5, 2)
    sq += -0.13 * bump(t, KNEEL[0] + 9.5, 2.5) + 0.03 * bump(t, KNEEL[0] + 12.5, 1.5)   # flop, overshoot
    for h in HITS:
        sq += -0.05 * bump(t, h + 0.5, 2.0)                                     # every hit
    sq += 0.07 * bump(t, SLAM_HIT - 5, 4) - 0.14 * bump(t, SLAM_HIT + 0.5, 2.5)  # rears up, "쾅"
    sq += -0.07 * bump(t, BONK + 0.5, 2)                                        # "콩"
    sq += 0.05 * bump(t, RISE[0] + 8, 5)                                        # gets up tall
    return sq


# ---------------------------------------------------------------- apply to the pawn
hips_name = P_ + "Hips"
pawn_hips_rest_w = pawn.matrix_world @ pawn.data.bones[hips_name].head_local
inv_world = pawn.matrix_world.inverted()

for pb in pawn.pose.bones:
    pb.rotation_mode = 'QUATERNION'

ref = clips["Stomping"]
ALIGN = {}
for n in bones:
    if part(n) == 1 and n in ref.data.bones:
        def wdir(arm, name):
            b = arm.data.bones[name]
            return ((arm.matrix_world @ b.tail_local) - (arm.matrix_world @ b.head_local)).normalized()
        ALIGN[n] = wdir(pawn, n).rotation_difference(wdir(ref, n))

head_bone = pawn.data.bones[P_ + "Head"]
centre_in_head = head_bone.matrix_local.inverted() @ (inv_world @ head_centre_w)

bpy.context.view_layer.objects.active = pawn
bpy.ops.object.mode_set(mode='EDIT')
eb = pawn.data.edit_bones
for side, _ in SIDES:
    for s_ in ("ForeArm", "Hand"):
        b_ = eb[P_ + side + s_]
        b_.use_connect = False
        b_.parent = eb[P_ + side + "Shoulder"]
bpy.ops.object.mode_set(mode='OBJECT')
HAND = {P_ + "RightHand": "Right", P_ + "LeftHand": "Left"}
W_SCALE = pawn.matrix_world.to_scale().x
pawn_mat = pawn_mesh.active_material


def ball(name):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=10, radius=1.0)
    o = bpy.context.active_object
    o.name = name
    bpy.ops.object.shade_smooth()
    if pawn_mat:
        o.data.materials.append(pawn_mat)
    return o


ELBOW = {side: ball("Elbow" + side) for side, _ in SIDES}     # rounds off the joint between the two tubes
MW0 = pawn.matrix_world.copy()
# squash and stretch: the pawn and the elbow balls hang under an empty at its feet whose scale is keyed
SQ = bpy.data.objects.new("Squash", None)
scene.collection.objects.link(SQ)
for o in [pawn] + list(ELBOW.values()):
    o.parent = SQ


def aim(q, d):
    """q turned so that its bone Y axis points along d (keeps the roll)."""
    y = q @ Vector((0, 1, 0))
    return y.rotation_difference(d.normalized()) @ q


def elbow(S, H, bend, sx):
    d = H - S
    L = d.length
    half = 0.5 * L * max(bend, 1.0)
    if L < 1e-6 or half <= 0.5 * L + 1e-6:
        return S + d * 0.5
    pole = P_rot.inverted() @ Vector((sx, 0.0, -0.45)).normalized()          # elbows point out and down
    u = d / L
    perp = pole - u * pole.dot(u)
    if perp.length < 1e-6:
        return S + d * 0.5
    return S + d * 0.5 + perp.normalized() * math.sqrt(half * half - 0.25 * L * L)


ARM_BEND = 1.12      # arm length / straight distance: a soft bend at the elbow


def apply_pose(pose, frame, t):
    local, off, hands, pins = pose
    delta_w = {}
    pose_m = {}
    for n in bones:                       # the original chain (ForeArm / Hand under Arm), as the clips have it
        b = pawn.data.bones[n]
        par = ORIG_PARENT[n]
        delta_w[n] = (delta_w[par] @ local[n]) if par else local[n]
        world_rot = delta_w[n] @ ALIGN.get(n, Quaternion()) @ P_rot @ b.matrix_local.to_quaternion()
        target_arm = P_rot.inverted() @ world_rot
        if par:
            rel = pawn.data.bones[par].matrix_local.inverted() @ b.matrix_local
            head = (pose_m[par] @ rel).translation
            if n in HAND:
                v, w = hands[HAND[n]]
                if w > 0:
                    centre = pose_m[head_bone.name] @ centre_in_head
                    head = head.lerp(centre + (P_rot.inverted() @ v) * (head_r * HEAD_REACH) / W_SCALE, w)
                pin = pins.get(HAND[n])
                if pin and pin[1] > 0:
                    head = head.lerp(inv_world @ pin[0], pin[1])
        else:
            head = inv_world @ (pawn_hips_rest_w + off * pawn_hips_rest_w.z)
        pose_m[n] = Matrix.Translation(head) @ target_arm.to_matrix().to_4x4()

    # arms: shoulder -> elbow tube, elbow -> mitten tube, each stretched to reach (a little into the mitten so there
    # is no gap). k = 0 is the short stub with the floating mitten; the arm grows out of it and folds back in.
    k = arm_k(t)
    scales = {}
    for side, sx in SIDES:
        a, f, h = (P_ + side + s_ for s_ in ("Arm", "ForeArm", "Hand"))
        st = STUB[side]
        S = pose_m[a].translation
        H = pose_m[h].translation
        E = elbow(S, H, ARM_BEND, sx)
        d0 = pose_m[a].to_quaternion() @ Vector((0, 1, 0))
        du = d0.lerp((E - S).normalized(), k).normalized() if (E - S).length > 1e-6 else d0
        E = S + du * lerp(st["y1"], (E - S).length, k)
        over = st["rad"] * 0.6 * k
        for bone, p0, p1, grow in ((a, S, E, 1.0), (f, E, H, k)):
            d = p1 - p0
            sc = max((d.length * grow + over) / st["y1"], 1e-3)
            q = pose_m[bone].to_quaternion()
            q = aim(q, d) if d.length > 1e-6 else q
            pose_m[bone] = Matrix.Translation(p0) @ q.to_matrix().to_4x4() @ Matrix.Diagonal((1.0, sc, 1.0, 1.0))
            scales[bone] = sc
        # the mitten continues the forearm: its open cuff faces the tube, never the camera
        q = pose_m[h].to_quaternion()
        if (H - E).length > 1e-6:
            q = q.slerp(aim(q, H - E), k)
        pose_m[h] = Matrix.Translation(H) @ q.to_matrix().to_4x4()
        o = ELBOW[side]
        o.location = MW0 @ E
        o.scale = (max(st["rad"] * W_SCALE * 1.08 * smooth(k), 1e-4),) * 3
        o.keyframe_insert("location", frame=frame)
        o.keyframe_insert("scale", frame=frame)

    z = 1.0 + squash(t)
    SQ.scale = (1.0 / math.sqrt(z), 1.0 / math.sqrt(z), z)      # squash / stretch, volume kept
    SQ.keyframe_insert("scale", frame=frame)

    for n in bones:
        b = pawn.data.bones[n]
        par = b.parent                       # the real (re-parented) parent
        m = pose_m[n]
        basis = ((pose_m[par.name] @ (par.matrix_local.inverted() @ b.matrix_local)).inverted() @ m) if par \
            else (b.matrix_local.inverted() @ m)
        loc, rot, _ = basis.decompose()
        pb = pawn.pose.bones[n]
        pb.rotation_quaternion = rot
        pb.keyframe_insert("rotation_quaternion", frame=frame)
        if not par or n in HAND or ORIG_PARENT[n] != par.name:
            pb.location = loc
            pb.keyframe_insert("location", frame=frame)
        if n in scales:
            pb.scale = (1.0, scales[n], 1.0)
            pb.keyframe_insert("scale", frame=frame)


total = LEAD + LENGTH + TAIL
for f in range(1, total + 1):
    apply_pose(pose_final(f - E0), f, f - E0)
scene.frame_start, scene.frame_end = 1, total

for arm in clips.values():
    arm.animation_data.action = None
    arm.hide_viewport = True

# ---------------------------------------------------------------- handkerchief
# a small square of cloth held by one corner in the right mitten, softly curled so it reads from the side
hand_bone = pawn.data.bones[P_ + "RightHand"]
hand_vg = pawn_mesh.vertex_groups[P_ + "RightHand"].index
hp = [pawn_mesh.matrix_world @ v.co for v in pawn_mesh.data.vertices
      if any(g.group == hand_vg and g.weight > 0.5 for g in v.groups)]
mit_size = max(max(p.y for p in hp) - min(p.y for p in hp), max(p.z for p in hp) - min(p.z for p in hp))
S = head_r * 0.95
bm = bmesh.new()
G = 6
grid = [[None] * (G + 1) for _ in range(G + 1)]
for i in range(G + 1):
    for j in range(G + 1):
        x, z = S * i / G, -S * j / G
        y = -0.18 * S * math.sin(math.pi * i / G) * (0.4 + 0.6 * j / G)   # soft curl
        grid[i][j] = bm.verts.new((x, y, z))
for i in range(G):
    for j in range(G):
        bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
me = bpy.data.meshes.new("Handkerchief")
bm.to_mesh(me)
kerchief = bpy.data.objects.new("Handkerchief", me)
scene.collection.objects.link(kerchief)
sol = kerchief.modifiers.new("Solidify", 'SOLIDIFY')
sol.thickness = head_r * 0.015
kerchief.modifiers.new("Smooth", 'SUBSURF').levels = 1
km = bpy.data.materials.new("Cloth")
km.use_nodes = True
kb = next(n for n in km.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
# white with a light blue check, made in nodes so no texture file is needed
chk = km.node_tree.nodes.new("ShaderNodeTexChecker")
chk.inputs["Scale"].default_value = 6.0
chk.inputs["Color1"].default_value = (0.96, 0.97, 1.0, 1)
chk.inputs["Color2"].default_value = (0.62, 0.78, 0.98, 1)
km.node_tree.links.new(chk.outputs["Color"], kb.inputs["Base Color"])
kb.inputs["Roughness"].default_value = 0.9
me.materials.append(km)
uvl = me.uv_layers.new()
for poly in me.polygons:
    for li in poly.loop_indices:
        co = me.vertices[me.loops[li].vertex_index].co
        uvl.data[li].uv = (co.x / S, -co.z / S)

# The mitten's own rotation is whatever the arm chain left it (it was burying the cloth inside the head), so the
# cloth only follows the hand's position and keeps its own world orientation: hanging down, facing the front.
follow = kerchief.constraints.new('COPY_LOCATION')
follow.target = pawn
follow.subtarget = hand_bone.name
follow.use_offset = True
# bunched in the front of the mitten, the cloth hangs down over the cheek
grip = Vector((-0.4 * S, -0.55 * mit_size, 0.35 * S))   # the mitten clutches the cloth's upper part


def kerchief_key(t, scale):
    kerchief.location = grip
    kerchief.rotation_euler = (0, 0, math.radians(10))
    kerchief.scale = (scale,) * 3
    for path in ("location", "rotation_euler", "scale"):
        kerchief.keyframe_insert(path, frame=E0 + t)


kerchief_key(0, 0.0)
kerchief_key(RISE[0] + 2, 0.0)          # pulled out while getting up
kerchief_key(RISE[0] + 5, 1.15)
kerchief_key(RISE[0] + 7, 1.0)
kerchief_key(LENGTH - 5, 1.0)
kerchief_key(LENGTH - 1, 0.0)           # tucked away
for fc in (kerchief.animation_data.action.fcurves if hasattr(kerchief.animation_data.action, "fcurves") else []):
    for kp in fc.keyframe_points:
        kp.interpolation = 'BEZIER'

# ---------------------------------------------------------------- stage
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
sun_d.angle = math.radians(5)      # soft shadows: a floating fist's hard shadow on the skirt reads as a hole
sun = bpy.data.objects.new("Sun", sun_d)
scene.collection.objects.link(sun)
sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(35))

target = bpy.data.objects.new("Target", None)
scene.collection.objects.link(target)
bb = [pawn_mesh.matrix_world @ Vector(c) for c in pawn_mesh.bound_box]
CENTER = Vector((sum(v.x for v in bb) / 8, sum(v.y for v in bb) / 8 - 0.08 * H_ALL, H_ALL * 0.45))
target.location = CENTER
cam_d = bpy.data.cameras.new("Cam")
cam_d.lens = 50
cam = bpy.data.objects.new("Cam", cam_d)
scene.collection.objects.link(cam)
VIEWS = {   # the pawn faces -Y
    "front34": CENTER + Vector((-H_ALL * 1.5, -H_ALL * 2.7, H_ALL * 0.55)),   # handkerchief (right hand) side
    "side": CENTER + Vector((H_ALL * 3.0, -H_ALL * 0.3, H_ALL * 0.3)),
    "far": CENTER + Vector((-H_ALL * 5.0, -H_ALL * 10.0, H_ALL * 4.5)),       # about how far a match camera sits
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

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "pawn_tantrum.blend"))

# ---------------------------------------------------------------- output
STILLS = (-1, 6, 14, 22, 27, 33, 40, 46, 55, 58, 66, 72, 90, 103, 112, 118, 124, 129, 134, 140, 145, 149)
if MODE == "stills":
    import numpy as np
    scene.render.resolution_x = scene.render.resolution_y = 300
    cam_d.lens = 80        # tighter than the video so the small tiles show the hands
    views = argv[2].split(",") if len(argv) > 2 else ["front34", "side"]
    for view in views:
        cam.location = VIEWS[view]
        tiles = []
        for t in STILLS:
            scene.frame_set(E0 + t)
            path = os.path.join(OUT, view, "still_%03d.png" % (t + 1))
            scene.render.filepath = path
            bpy.ops.render.render(write_still=True)
            img = bpy.data.images.load(path)
            a = np.array(img.pixels[:], dtype=np.float32).reshape(img.size[1], img.size[0], 4)
            tiles.append(a)
            bpy.data.images.remove(img)
        cols = 6
        rows = (len(tiles) + cols - 1) // cols
        h, w = tiles[0].shape[:2]
        sheet = np.ones((rows * h, cols * w, 4), dtype=np.float32)
        for i, a in enumerate(tiles):
            r, c = i // cols, i % cols
            sheet[(rows - 1 - r) * h:(rows - r) * h, c * w:(c + 1) * w] = a   # pixels start bottom-left
        out = bpy.data.images.new("sheet", cols * w, rows * h, alpha=True)
        out.pixels[:] = sheet.ravel()
        out.filepath_raw = os.path.join(OUT, "montage_%s.png" % view)
        out.file_format = 'PNG'
        out.save()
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
        scene.render.filepath = os.path.join(OUT, "pawn_tantrum_%s_" % view)
        bpy.ops.render.render(animation=True)
print("DONE", MODE, OUT)
