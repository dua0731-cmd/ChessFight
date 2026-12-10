# Pawn basic (free) emote "one-square march / 한 칸 행진" (EMOTE_SCRIPTS 2.1) - preview builder.
#
# Run with Blender in background:
#   blender -b --factory-startup --python build_basic_march.py -- <mode> <out_dir>
#   mode: stills (key frames as PNG) | video (MP4) | blend (save .blend only)
#
# R919 1st pass, R920 2nd pass (hop, upright stomp, longer sheepish end).
# 3rd pass (polish, user "다듬어"): rebuilt on the frame of build_fist_pump.py so all pawn emotes share one look -
#   two-segment arms (upper-arm tube to a computed elbow, forearm tube to the mitten, elbow ball), every bone's
#   world-space rotation away from the Mixamo T-pose copied onto Assets/Art/Pawn/Pawn.fbx (ALIGN, SPREAD, hands near
#   the head placed by the pawn's big head, per-part exaggeration k, FADE, SETTLE) - plus the polish layers:
#   * anticipation: a dip before the march, a lean before the salute snaps up
#   * overshoot: the saluting hand goes past its spot and settles, the stomp sinks past and comes back
#   * head lag: the big head follows the body's turns a few frames late
#   * squash and stretch: the whole pawn squashes on landings and the stomp, stretches in the air and on the snap

import bpy, bmesh, math, os, sys
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
PAWN = os.path.join(REPO, "Assets", "Art", "Pawn", "Pawn.fbx")
CLIPS = os.path.join(HERE, "Mixamo")
NAME = "pawn_basic_march"

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
MODE = argv[0] if argv else "stills"
OUT = argv[1] if len(argv) > 1 else os.path.join(HERE, "Preview")
os.makedirs(OUT, exist_ok=True)

FPS = 30
LEAD = 15          # idle frames before the emote
LENGTH = 102       # 3.4 s (user: any length up to 6 s; the poses now land and hold)
TAIL = 15          # idle frames after
E0 = LEAD + 1      # first emote frame
FADE = 5           # crossfade frames at every boundary
SETTLE = 10        # last frames blend back to the standing pose

P_ = "mixamorig:"


def ease(a, b):
    return lambda u: a + (b - a) * (u * u * (3 - 2 * u))


def ease_hold(a, b, until):
    """Eases a -> b over the first `until` of the segment, then holds b."""
    f = ease(a, b)
    return lambda u: f(min(u / until, 1.0))


def smooth(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


def const(v):
    return lambda u: v


# Timeline (frames from emote start). src = frame in the Mixamo clip (1-based, 30 fps) for u in 0..1.
# k = exaggeration per body part: (legs, arms, spine+hips, head). left = (clip, src) for the left arm only.
SEGMENTS = [
    # 0.0 - 0.4 attention: chest out, heels click (the clip's standing frame)
    dict(name="attention", s=0, e=12, clip="Salute", src=const(1.0), k=(1.0, 1.0, 1.0, 1.0)),
    # 0.4 - 1.6 four high-knee steps: two walk cycles (36 frames each) in 36 frames, body hops each step
    dict(name="march", s=12, e=48, clip="HighKneesWalk_InPlace", src=lambda u: 1 + (u * 72.0) % 36.0,
         k=(2.1, 1.9, 0.3, 0.5)),
    # 1.6 - 2.1 lift and stomp (clip 11 - 22.5), then freeze on the stomp; spine nearly off (big head tips over)
    dict(name="step", s=48, e=63, clip="Stomping", src=ease_hold(11, 22.5, 0.6), k=(1.3, 1.1, 0.12, 0.2)),
    # 2.1 - 2.8 salute (clip 7 - 40) while the paper crown pops on
    dict(name="salute", s=63, e=84, clip="Salute", src=ease(7, 40), k=(1.0, 1.15, 1.0, 1.0)),
    # 2.8 - 3.4 sheepish: the crown slips and falls, head tilts, shoulders curl in
    dict(name="bashful", s=84, e=102, clip="Bashful", src=ease(20, 58), k=(1.0, 1.3, 0.8, 0.6)),
]
REST = ("Salute", 1.0)

# The pawn's body is wider than its arms are long: lift the upper arms out sideways (degrees), as in the march.
SPREAD = {"rest": 50, "attention": 50, "march": 45, "step": 30, "salute": 25, "bashful": 35}

HEAD_NEAR, HEAD_FAR = 2.2, 3.6   # defaults, as build_basic_march.py
HEAD_REACH = 1.0

LEG = ("UpLeg", "Leg", "Foot", "Toe")
ARM = ("Shoulder", "Arm", "ForeArm", "Hand")
SIDES = (("Right", -1.0), ("Left", 1.0))     # name, world X of that side (the pawn faces -Y)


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


def is_left_arm(name):
    n = name[len(P_):]
    return n.startswith("Left") and any(n[4:].startswith(s) for s in ARM)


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


# ---------------------------------------------------------------- scene
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = FPS

pawn, pawn_objs = import_fbx(PAWN)
if pawn.animation_data:
    pawn.animation_data.action = None
pawn_mesh = next(o for o in pawn_objs if o.type == 'MESH')
P_rot = rot3(pawn.matrix_world).to_quaternion()
arm_to_mesh = pawn_mesh.matrix_world.inverted() @ pawn.matrix_world

# --- two-segment arms. The pawn's arm is a short stub (skinned to Arm) and a floating mitten (Hand). A copy of the
# stub, skinned to ForeArm, becomes the forearm. ForeArm and Hand are re-parented to the Shoulder so the stretched
# upper arm does not drag them; their original chain is kept in ORIG for the clip's shoulder-relative hand spot.
ORIG = {}
STUB = {}
me = pawn_mesh.data
for side, _ in SIDES:
    a, f, h = (pawn.data.bones[P_ + side + s] for s in ("Arm", "ForeArm", "Hand"))
    ORIG[f.name] = (a.name, a.matrix_local.inverted() @ f.matrix_local)
    ORIG[h.name] = (f.name, f.matrix_local.inverted() @ h.matrix_local)
    vg = pawn_mesh.vertex_groups[a.name].index
    fg = pawn_mesh.vertex_groups.get(f.name) or pawn_mesh.vertex_groups.new(name=f.name)
    to_bone = a.matrix_local.inverted() @ arm_to_mesh.inverted()
    bm = bmesh.new()
    bm.from_mesh(me)
    dl = bm.verts.layers.deform.verify()
    verts = [v for v in bm.verts if v[dl].get(vg, 0.0) > 0.5]
    loc = [to_bone @ v.co for v in verts]
    # The stub is a flat, squat piece: stretched it turns into a plank. It is replaced by two round tubes along the
    # Arm and ForeArm bones (unit length y1, so pose scale Y = wanted length / y1), plus an elbow ball (below).
    rad = max(math.hypot(p.x, p.z) for p in loc)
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
                t = 2 * math.pi * i / seg
                v = bm.verts.new(to_mesh @ Vector((STUB[side]["rad"] * math.cos(t), y,
                                                   STUB[side]["rad"] * math.sin(t))))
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

bpy.context.view_layer.objects.active = pawn
bpy.ops.object.mode_set(mode='EDIT')
eb = pawn.data.edit_bones
for side, _ in SIDES:
    for s in ("ForeArm", "Hand"):
        b = eb[P_ + side + s]
        b.use_connect = False
        b.parent = eb[P_ + side + "Shoulder"]
bpy.ops.object.mode_set(mode='OBJECT')
for pb in pawn.pose.bones:
    pb.rotation_mode = 'QUATERNION'

needed = {REST[0]} | {s["clip"] for s in SEGMENTS} | {s["left"][0] for s in SEGMENTS if "left" in s}
clips = {}
for c in sorted(needed):          # only this emote's clips: the folder is shared with the other emotes
    arm, objs = import_fbx(os.path.join(CLIPS, c + ".fbx"))
    arm.name = "clip_" + c
    arm.hide_render = True
    clips[c] = arm


def parents_first():
    out, seen = [], set()
    def add(b):
        if b.name in seen:
            return
        if b.parent:
            add(b.parent)
        seen.add(b.name)
        out.append(b.name)
    for b in pawn.data.bones:
        add(b)
    return out


bones = parents_first()


def rest_world_rot(arm, name):
    return (rot3(arm.matrix_world) @ rot3(arm.data.bones[name].matrix_local)).to_quaternion()


# A pose is (local, off, hands, fx): bone rotation deltas local to the (new) parent, hips offset, per side
# (head-relative hand spot, weight, elbow bend) and effects ({"bulge": 0..1}).
def sample(clip_name, src, near=HEAD_NEAR, far=HEAD_FAR):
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
    # drop the hips' turn about the vertical: FlexingMuscles stands turned like a boxer and the pawn's skirt creases
    q = local[hips]
    twist = Quaternion((q.w, 0.0, 0.0, q.z))
    if twist.magnitude > 1e-6:
        local[hips] = twist.normalized().inverted() @ q
    hb = arm.pose.bones[hips]
    rest_head = arm.matrix_world @ arm.data.bones[hips].head_local
    cur_head = arm.matrix_world @ hb.head
    off = (cur_head - rest_head) / max(rest_head.z, 1e-3)
    off.x = off.y = 0.0           # some clips stand off the origin: the emote stays in place

    def wpos(n):
        return arm.matrix_world @ arm.pose.bones[P_ + n].head
    h0, h1 = wpos("Head"), wpos("HeadTop_End")
    centre, radius = (h0 + h1) * 0.5, (h1 - h0).length * 0.5
    hands = {}
    for side, _ in SIDES:
        v = (wpos(side + "HandIndex3") - centre) / radius
        d = v.length
        u = min(max((d - near) / (far - near), 0.0), 1.0)
        hands[side] = (v, 1.0 - u * u * (3 - 2 * u), 1.0)
    return local, off, hands, {"bulge": 0.0, "squash": 0.0}


def exaggerate(pose, k, spread=0.0):
    local, off, hands, fx = pose
    out = {n: scale_quat(q, k[part(n)]) for n, q in local.items()}
    if spread:
        a = math.radians(spread)
        # the pawn faces -Y; turning about +Y lifts the right arm (-X side) outward, about -Y the left one
        out[P_ + "RightArm"] = Quaternion((0, 1, 0), a) @ out[P_ + "RightArm"]
        out[P_ + "LeftArm"] = Quaternion((0, 1, 0), -a) @ out[P_ + "LeftArm"]
    return out, off, hands, fx


def lerp(a, b, w):
    return a + (b - a) * w


def blend(a, b, w):
    la, oa, ha, fa = a
    lb, ob, hb, fb = b
    hands = {s: (ha[s][0].lerp(hb[s][0], w), lerp(ha[s][1], hb[s][1], w), lerp(ha[s][2], hb[s][2], w)) for s in ha}
    return ({n: la[n].slerp(lb[n], w) for n in la}, oa.lerp(ob, w), hands,
            {k: lerp(fa[k], fb[k], w) for k in fa})


def world_delta(local, bone):
    q = Quaternion()
    chain = []
    b = pawn.data.bones[bone]
    while b:
        chain.append(b.name)
        b = b.parent
    for n in reversed(chain):
        q = q @ local[n]
    return q


def turn_world(local, bone, axis, angle):
    """Turns one bone (and everything below it) by a world-space rotation."""
    n = P_ + bone
    par = pawn.data.bones[n].parent
    wp = world_delta(local, par.name) if par else Quaternion()
    local[n] = wp.inverted() @ Quaternion(axis, angle) @ wp @ local[n]


def put_hand(hands, side, v, w, bend=None):
    """Pulls a hand toward a spot given in head radii from the head centre (world axes, -X = the pawn's right),
    and the elbow toward `bend` (1 = straight arm, 1.5 = sharp L). The clips' hand spots are human-sized; the pawn's
    big head and short arms need them placed by hand."""
    ov, ow, ob = hands[side]
    v = Vector(v)
    hands[side] = (v if ow <= 0 else ov.lerp(v, w), ow + (1.0 - ow) * w, ob if bend is None else lerp(ob, bend, w))


def bump(u, a, b):
    """0 -> 1 -> 0 between a and b."""
    if u <= a or u >= b:
        return 0.0
    return math.sin((u - a) / (b - a) * math.pi)


def set_bend(hands, side, bend):
    v, w, _ = hands[side]
    hands[side] = (v, w, bend)


def extras(name, u, pose):
    """Hand-made layers the clips do not have. Axes are world: the pawn faces -Y, X is its left-right.
    fx["squash"] > 0 squashes the whole pawn (wider, shorter), < 0 stretches it."""
    local, off, hands, fx = pose
    off = off.copy()
    hands = dict(hands)
    fx = dict(fx)
    if name == "attention":
        w = smooth(u * 3)
        turn_world(local, "Spine2", (1, 0, 0), -math.radians(10) * w)            # chest out
        fx["squash"] = -0.05 * bump(u, 0.15, 0.5) + 0.06 * bump(u, 0.5, 0.8)    # rises, heels click down
        turn_world(local, "Spine2", (1, 0, 0), math.radians(5) * bump(u, 0.75, 1.0))   # dips: wind-up for the march
    elif name == "march":
        ph = u * 4.0 * math.pi                                                    # one half turn per step
        off.z += 0.22 * abs(math.sin(ph))                                         # whole body hops each step
        fx["squash"] = 0.07 * math.cos(2 * ph)                                    # squash on landing, stretch aloft
        turn_world(local, "Hips", (0, 1, 0), math.radians(7) * math.sin(ph))      # rocks side to side
        turn_world(local, "Spine2", (1, 0, 0), -math.radians(8))                  # proud chest
        for side, _ in SIDES:
            set_bend(hands, side, 1.3)                                            # marching elbows
    elif name == "step":
        off.z -= 0.13 * smooth((u - 0.45) / 0.15) - 0.04 * smooth((u - 0.62) / 0.2)   # sinks past, comes back
        fx["squash"] = (-0.06 * bump(u, 0.1, 0.5)
                        + 0.14 * math.exp(-max(u - 0.58, 0.0) * 9) * smooth((u - 0.5) / 0.08))
        for side, _ in SIDES:
            set_bend(hands, side, 1.2)
    elif name == "salute":
        turn_world(local, "Spine2", (1, 0, 0), math.radians(7) * bump(u, 0.0, 0.25))   # leans in: wind-up
        snap = smooth((u - 0.2) / 0.15)
        turn_world(local, "Spine2", (1, 0, 0), -math.radians(9) * snap)               # snaps tall
        fx["squash"] = 0.04 * bump(u, 0.0, 0.22) - 0.07 * bump(u, 0.22, 0.5)
        # the mitten flat against the right of the brow, just outside the big head (head radii, world axes); it flies
        # past the spot and settles back
        t = max(u - 0.33, 0.0)
        over = 0.4 * math.exp(-t * 9) * math.sin(t * 28) * smooth(u / 0.33)
        put_hand(hands, "Right", (-0.9 - 0.15 * over, -0.95, 0.3 + over), snap, 1.5)
        set_bend(hands, "Left", 1.15)
    elif name == "bashful":
        w = smooth(u * 2.5) * (1.0 - smooth((u - 0.8) / 0.2))
        turn_world(local, "Head", (0, 1, 0), math.radians(16) * w)                # tilts the head, sheepish
        turn_world(local, "Spine2", (1, 0, 0), math.radians(6) * w)               # shoulders curl in
        fx["squash"] = 0.05 * w                                                   # shrinks a little
        for side, _ in SIDES:
            set_bend(hands, side, 1.4)
    return local, off, hands, fx


def seg_pose(seg, t):
    u = min(max((t - seg["s"]) / float(seg["e"] - seg["s"]), 0.0), 1.0)
    p = sample(seg["clip"], seg["src"](u))
    if "left" in seg:
        lc, ls = seg["left"]
        lp = sample(lc, ls(u))
        for n in bones:
            if is_left_arm(n):
                p[0][n] = lp[0][n]
        p[2]["Left"] = lp[2]["Left"]
    return extras(seg["name"], u, exaggerate(p, seg["k"], SPREAD.get(seg["name"], 0)))


rest_pose = exaggerate(sample(*REST), (1, 1, 1, 1), SPREAD["rest"])


def pose_at(t):
    """t = frames since emote start (may be outside 0..LENGTH)."""
    if t < 0 or t >= LENGTH:
        return rest_pose
    for i, seg in enumerate(SEGMENTS):
        if seg["s"] <= t < seg["e"]:
            p = seg_pose(seg, t)
            if i == 0:
                w = (t + 1) / float(seg["e"] - seg["s"])
                p = blend(rest_pose, p, smooth(w * 1.5))
            elif t < seg["s"] + FADE:
                prev = SEGMENTS[i - 1]
                w = (t - seg["s"] + 1) / float(FADE + 1)
                p = blend(seg_pose(prev, prev["e"]), p, smooth(w))
            if t >= LENGTH - SETTLE:
                w = (t - (LENGTH - SETTLE) + 1) / float(SETTLE)
                p = blend(p, rest_pose, smooth(w))
            return p
    return rest_pose


# ---------------------------------------------------------------- apply to the pawn
hips_name = P_ + "Hips"
pawn_hips_rest_w = pawn.matrix_world @ pawn.data.bones[hips_name].head_local
inv_world = pawn.matrix_world.inverted()
W_SCALE = pawn.matrix_world.to_scale().x

ref = clips[REST[0]]
ALIGN = {}
for n in bones:
    if part(n) == 1 and n in ref.data.bones:
        def wdir(arm, name):
            b = arm.data.bones[name]
            return ((arm.matrix_world @ b.tail_local) - (arm.matrix_world @ b.head_local)).normalized()
        ALIGN[n] = wdir(pawn, n).rotation_difference(wdir(ref, n))

head_vg = pawn_mesh.vertex_groups[P_ + "Head"].index
pts = [pawn_mesh.matrix_world @ v.co for v in pawn_mesh.data.vertices
       if any(g.group == head_vg and g.weight > 0.5 for g in v.groups)]
lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
head_r = (hi.x - lo.x) * 0.5
head_centre_w = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, hi.z - head_r))
head_bone = pawn.data.bones[P_ + "Head"]
centre_in_head = head_bone.matrix_local.inverted() @ (inv_world @ head_centre_w)

# biceps bumps: plain spheres keyed in world space (the stretched upper arm would squash a child object)
pawn_mat = pawn_mesh.active_material


def ball(name):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=10, radius=1.0)
    o = bpy.context.active_object
    o.name = name
    bpy.ops.object.shade_smooth()
    if pawn_mat:
        o.data.materials.append(pawn_mat)
    return o


BULGE = {side: ball("Biceps" + side) for side, _ in SIDES}
ELBOW = {side: ball("Elbow" + side) for side, _ in SIDES}     # rounds off the joint between the two tubes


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


BASE_SCALE = pawn.scale.copy()
BASE_REST = pawn.matrix_world.copy()


def apply_pose(pose, frame):
    local, off, hands, fx = pose
    # squash / stretch about the floor (the armature object's local Y is world up), volume kept roughly
    sq = fx.get("squash", 0.0)
    pawn.scale = (BASE_SCALE.x * (1 + sq * 0.5), BASE_SCALE.y * (1 - sq), BASE_SCALE.z * (1 + sq * 0.5))
    pawn.keyframe_insert("scale", frame=frame)
    M = Matrix.LocRotScale(pawn.location, pawn.rotation_euler, pawn.scale)
    delta_w, rot_a, pose_m = {}, {}, {}
    for n in bones:
        b = pawn.data.bones[n]
        par = b.parent
        delta_w[n] = (delta_w[par.name] @ local[n]) if par else local[n]
        world_rot = delta_w[n] @ ALIGN.get(n, Quaternion()) @ P_rot @ b.matrix_local.to_quaternion()
        rot_a[n] = P_rot.inverted() @ world_rot

    def place(n):
        if n in pose_m:
            return pose_m[n]
        b = pawn.data.bones[n]
        if n in ORIG:                                   # forearm / hand: the clip's chain from the upper arm
            par, rel = ORIG[n]
            head = (place(par) @ rel).translation
        elif b.parent:
            head = (place(b.parent.name) @ (b.parent.matrix_local.inverted() @ b.matrix_local)).translation
        else:
            head = inv_world @ (pawn_hips_rest_w + off * pawn_hips_rest_w.z)
        pose_m[n] = Matrix.Translation(head) @ rot_a[n].to_matrix().to_4x4()
        return pose_m[n]

    for n in bones:
        place(n)

    scales = {}
    for side, sx in SIDES:
        a, f, h = (P_ + side + s for s in ("Arm", "ForeArm", "Hand"))
        H = pose_m[h].translation
        v, w, bend = hands[side]
        if w > 0:
            centre = pose_m[head_bone.name] @ centre_in_head
            H = H.lerp(centre + (P_rot.inverted() @ v) * (head_r * HEAD_REACH) / W_SCALE, w)
        pose_m[h] = Matrix.Translation(H) @ rot_a[h].to_matrix().to_4x4()
        # upper arm: shoulder -> elbow, forearm copy: elbow -> mitten; each stub stretched to reach (a little into
        # the mitten so there is no gap)
        st = STUB[side]
        S = pose_m[a].translation
        E = elbow(S, H, bend, sx)
        over = st["rad"] * 0.6
        for bone, p0, p1 in ((a, S, E), (f, E, H)):
            d = p1 - p0
            s = max((d.length + over) / st["y1"], 0.35)
            q = aim(rot_a[bone], d) if d.length > 1e-6 else rot_a[bone]
            pose_m[bone] = Matrix.Translation(p0) @ q.to_matrix().to_4x4() @ Matrix.Diagonal((1.0, s, 1.0, 1.0))
            scales[bone] = s
        # biceps bump on the upper arm, on the side facing the forearm
        o = BULGE[side]
        g = fx["bulge"]
        up = E - S
        n_ = (H - E) - up.normalized() * (H - E).dot(up.normalized()) if up.length > 1e-6 else Vector((0, 0, 1))
        n_ = n_.normalized() if n_.length > 1e-6 else Vector((0, 0, 1))
        c = S + up * 0.55 + n_ * st["rad"] * 0.7
        o.location = M @ c
        r = st["rad"] * W_SCALE * 1.15 * g
        o.scale = (max(r, 1e-4),) * 3
        o.keyframe_insert("location", frame=frame)
        o.keyframe_insert("scale", frame=frame)
        o = ELBOW[side]
        o.location = M @ E
        o.scale = (st["rad"] * W_SCALE * 1.08,) * 3
        o.keyframe_insert("location", frame=frame)
        o.keyframe_insert("scale", frame=frame)

    for n in bones:
        b = pawn.data.bones[n]
        par = b.parent
        m = pose_m[n]
        basis = ((pose_m[par.name] @ (par.matrix_local.inverted() @ b.matrix_local)).inverted() @ m) if par \
            else (b.matrix_local.inverted() @ m)
        loc, rot, scl = basis.decompose()
        pb = pawn.pose.bones[n]
        pb.rotation_quaternion = rot
        pb.keyframe_insert("rotation_quaternion", frame=frame)
        if not par or n in ORIG:
            pb.location = loc
            pb.keyframe_insert("location", frame=frame)
        if n in scales:
            pb.scale = (1.0, scales[n], 1.0)
            pb.keyframe_insert("scale", frame=frame)


total = LEAD + LENGTH + TAIL
poses = [pose_at(f - E0) for f in range(1, total + 1)]

# head lag: the big head's world turn trails the body's by a few frames (overlapping action)
HEAD, NECK = P_ + "Head", P_ + "Neck"
LAG, LAG_W = 3, 0.55
head_w = [world_delta(p[0], HEAD) for p in poses]
for i, p in enumerate(poses):
    want = head_w[i].slerp(head_w[max(i - LAG, 0)], LAG_W)
    p[0][HEAD] = world_delta(p[0], NECK).inverted() @ want
for f, p in enumerate(poses, start=1):
    apply_pose(p, f)
scene.frame_start, scene.frame_end = 1, total

for arm in clips.values():
    arm.animation_data.action = None
    arm.hide_viewport = True

# ---------------------------------------------------------------- paper crown
crown_base = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, hi.z - head_r * 0.28))
bm = bmesh.new()
N, R, H = 16, head_r * 0.62, head_r * 0.5
bot = [bm.verts.new((R * math.cos(a), R * math.sin(a), 0)) for a in (2 * math.pi * i / N for i in range(N))]
top = [bm.verts.new((R * 1.08 * math.cos(a), R * 1.08 * math.sin(a), H * (1.0 if i % 2 == 0 else 0.45)))
       for i, a in enumerate(2 * math.pi * i / N for i in range(N))]
for i in range(N):
    j = (i + 1) % N
    bm.faces.new((bot[i], bot[j], top[j], top[i]))
cme = bpy.data.meshes.new("PaperCrown")
bm.to_mesh(cme)
crown = bpy.data.objects.new("PaperCrown", cme)
scene.collection.objects.link(crown)
sol = crown.modifiers.new("Solidify", 'SOLIDIFY')
sol.thickness = head_r * 0.02
cmat = bpy.data.materials.new("Paper")
cmat.use_nodes = True
cb = next(n for n in cmat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
cb.inputs["Base Color"].default_value = (1.0, 0.78, 0.22, 1)
cb.inputs["Roughness"].default_value = 0.85
cme.materials.append(cmat)
crown.parent = pawn
crown.parent_type = 'BONE'
crown.parent_bone = head_bone.name
scene.frame_set(1)
rest_parent = BASE_REST @ head_bone.matrix_local @ Matrix.Translation((0, head_bone.length, 0))
crown.matrix_parent_inverse = rest_parent.inverted()


def crown_key(t, scale, tilt=0.0, slide=0.0, drop=0.0):
    crown.location = crown_base + Vector((slide, 0, -drop))
    crown.rotation_euler = (0, tilt, 0)
    crown.scale = (scale,) * 3
    for path in ("location", "rotation_euler", "scale"):
        crown.keyframe_insert(path, frame=E0 + t)


crown_key(0, 0.0)
crown_key(67, 0.0)                    # pops on as the salute lands
crown_key(70, 1.3)
crown_key(73, 0.92)
crown_key(75, 1.0)
crown_key(84, 1.0)
crown_key(88, 1.0, tilt=math.radians(-24), slide=-head_r * 0.2, drop=head_r * 0.12)   # slips crooked
crown_key(93, 1.0, tilt=math.radians(-30), slide=-head_r * 0.28, drop=head_r * 0.18)  # hangs there a moment
crown_key(101, 0.0, tilt=math.radians(-70), slide=-head_r * 0.8, drop=head_r * 1.1)   # falls and goes

# ---------------------------------------------------------------- stage (same as the march preview)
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
sun_d.angle = math.radians(5)      # soft shadows: a fist's hard shadow on the skirt reads as a hole
sun = bpy.data.objects.new("Sun", sun_d)
scene.collection.objects.link(sun)
sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(35))

target = bpy.data.objects.new("Target", None)
scene.collection.objects.link(target)
bb = [pawn_mesh.matrix_world @ Vector(c) for c in pawn_mesh.bound_box]
CENTER = Vector((sum(v.x for v in bb) / 8, sum(v.y for v in bb) / 8, H_ALL * 0.55))
target.location = CENTER
cam_d = bpy.data.cameras.new("Cam")
cam_d.lens = 50
cam = bpy.data.objects.new("Cam", cam_d)
scene.collection.objects.link(cam)
VIEWS = {   # the pawn faces -Y
    "front34": CENTER + Vector((-H_ALL * 1.4, -H_ALL * 2.6, H_ALL * 0.45)),
    "front": CENTER + Vector((0, -H_ALL * 3.0, H_ALL * 0.3)),
    "side": CENTER + Vector((H_ALL * 3.0, 0, H_ALL * 0.25)),
    "far": CENTER + Vector((-H_ALL * 5.0, -H_ALL * 10.0, H_ALL * 4.5)),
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

print("STUB", {k: {kk: round(vv, 4) for kk, vv in v.items()} for k, v in STUB.items()})
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, NAME + ".blend"))

# ---------------------------------------------------------------- output
STILLS = (-1, 6, 10, 15, 20, 25, 33, 52, 58, 62, 69, 74, 80, 90, 96, 100)
if MODE == "stills":
    scene.render.resolution_x = scene.render.resolution_y = 360
    for view in ("front34", "front"):
        cam.location = VIEWS[view]
        for t in STILLS:
            scene.frame_set(E0 + t)
            scene.render.filepath = os.path.join(OUT, view, "still_%03d.png" % (t + 1))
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
        scene.render.filepath = os.path.join(OUT, NAME + "_%s_" % view)
        bpy.ops.render.render(animation=True)
print("DONE", MODE, OUT)
