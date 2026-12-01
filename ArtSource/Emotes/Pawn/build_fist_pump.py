# Pawn taunt emote "fist pump / 주먹 불끈" (EMOTE_SCRIPTS 2.2) - preview builder.
#
# Run with Blender in background:
#   blender -b --factory-startup --python build_fist_pump.py -- <mode> <out_dir>
#   mode: stills (key frames as PNG) | video (MP4) | blend (save .blend only)
#
# Same retarget as build_basic_march.py (R919/R920), copied rather than shared so the march preview never changes
# and the sibling emote sessions can each keep their own script: every bone's world-space rotation away from the
# Mixamo T-pose rest is copied onto Assets/Art/Pawn/Pawn.fbx, arm bones are first laid along the T-pose (ALIGN), arms
# are lifted out sideways (SPREAD), hands close to the head are placed by the pawn's big head, per-part
# exaggeration k, hand-made layers in extras(), FADE at every boundary and SETTLE back to standing.
# Additions here: segments may take one arm from a second clip (`left`), clip root drift sideways and the hips' turn
# about the vertical are dropped (the emote stays in place), turn_world() turns a bone in world space, put_hand()
# places a hand in head radii.
# 2nd pass (user: "arms stretch so there is no gap / too fast / biceps hard to see"):
#   * arms reach the mittens: the upper-arm stub is aimed at a computed elbow and stretched to it, and a copy of the
#     stub skinned to the forearm bone runs from the elbow to the mitten (two-segment arm, bend per pose)
#   * a biceps bump grows out of the upper arm while flexing and swells with each pop
#   * 4.5 s instead of 2.2 s (user: any length up to 6 s), every pose lands and then holds
# 3rd pass (user: "finish the polish in Blender, it is a paid emote"):
#   * anticipation before each big move, overshoot-and-settle (back_out), squash and stretch of the whole body (an
#     empty "Squash" at the feet), the big head trails the body by 3 frames (pose_at)
#   * standing = a short closed stub and the floating mitten, as in the game; the arm grows out at the start and
#     folds back in at the end (fx "arm")
#   * mittens continue the forearm so the open cuff never faces the camera; "come on" = palm up + wrist bent back

import bpy, bmesh, math, os, sys
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
PAWN = os.path.join(REPO, "Assets", "Art", "Pawn", "Pawn.fbx")
CLIPS = os.path.join(HERE, "Mixamo")
NAME = "pawn_fist_pump"

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
MODE = argv[0] if argv else "stills"
OUT = argv[1] if len(argv) > 1 else os.path.join(HERE, "Preview")
os.makedirs(OUT, exist_ok=True)

FPS = 30
LEAD = 15          # idle frames before the emote
LENGTH = 135       # 4.5 s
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


def clamp01(x):
    return min(max(x, 0.0), 1.0)


def back_out(x, c1=1.70158):
    """0 -> 1 that runs about 10 % past 1 and settles back: overshoot."""
    x = clamp01(x)
    c3 = c1 + 1.0
    return 1.0 + c3 * (x - 1.0) ** 3 + c1 * (x - 1.0) ** 2


def vlerp(a, b, w):
    return Vector(a).lerp(Vector(b), w)


# Timeline (frames from emote start). src = frame in the Mixamo clip (1-based, 30 fps) for u in 0..1.
# k = exaggeration per body part: (legs, arms, spine+hips, head). left = (clip, src) for the left arm only.
SEGMENTS = [
    # 0.0 - 0.5 crouch and wind up, fists tucked under the chin (hand-made on the standing pose)
    dict(name="crouch", s=0, e=15, clip="Salute", src=const(1.0), k=(1.0, 1.0, 1.0, 1.0)),
    # 0.5 - 1.6 springs up, right fist to the sky and holds it there (Cheering's right arm)
    dict(name="fist_up", s=15, e=48, clip="Cheering_TwoFists", src=ease(1, 4), k=(1.0, 1.2, 0.3, 0.6),
         left=("Salute", const(1.0))),
    # 1.6 - 3.4 double biceps (FlexingMuscles 27 - 36), held while the chest pops twice and the biceps swell
    dict(name="flex", s=48, e=102, clip="FlexingMuscles", src=ease_hold(27, 36, 0.2), k=(1.0, 1.15, 0.3, 0.4)),
    # 3.4 - 4.5 one hand out, wrist flicks "come on" twice, head cocked (hand-made on the standing pose)
    dict(name="dare", s=102, e=135, clip="Salute", src=const(1.0), k=(1.0, 1.0, 1.0, 1.0)),
]
REST = ("Salute", 1.0)

# The pawn's body is wider than its arms are long: lift the upper arms out sideways (degrees), as in the march.
SPREAD = {"rest": 50, "crouch": 50, "fist_up": 50, "flex": 0, "dare": 50}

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
        for ring in (rings[0][::-1], rings[1]):          # closed ends: an open tube shows its inside as a flap
            new_faces.append(bm.faces.new(ring))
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
    # bulge: biceps bump 0..1, arm: 0 = the model's own stub, 1 = full arm to the mitten, sq: squash (-) / stretch (+)
    # of the whole body, palm / flick: right mitten turned palm up / wrist bent back
    return local, off, hands, {"bulge": 0.0, "arm": 1.0, "sq": 0.0, "palm": 0.0, "flick": 0.0}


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
    def spot(x, y):
        # a spot with zero weight means "not placed": keep the other one instead of sliding toward it (the standing
        # pose's spot is a human hand far below the head and would drag the mitten to the floor)
        if x[1] < 1e-4:
            return y[0]
        if y[1] < 1e-4:
            return x[0]
        return x[0].lerp(y[0], w)
    hands = {s: (spot(ha[s], hb[s]), lerp(ha[s][1], hb[s][1], w), lerp(ha[s][2], hb[s][2], w)) for s in ha}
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


DUR = {g["name"]: (g["e"] - g["s"]) / float(FPS) for g in SEGMENTS}

# key hand spots (head radii), shared so each segment starts where the last one ended
TUCK_R, TUCK_L = (-0.75, -1.45, -1.1), (0.75, -1.45, -1.1)
SKY_R = (-1.05, -0.3, 1.3)
DIP_R, DIP_L = (-0.9, -1.4, -1.0), (0.9, -1.4, -1.0)
FLEX_R, FLEX_L = (-1.65, -0.2, 0.35), (1.65, -0.2, 0.35)
BACK_R, DARE_R = (-1.45, -0.7, -0.7), (-1.25, -2.0, -1.45)


def extras(name, u, pose):
    """Hand-made layers the clips do not have. Axes are world: the pawn faces -Y, X is its left-right.
    T = seconds into the segment. Polish (3rd pass): anticipation before each big move, overshoot-and-settle
    (back_out), squash and stretch of the whole body (fx sq); the head trails the body in pose_at()."""
    local, off, hands, fx = pose
    off = off.copy()
    hands = dict(hands)
    fx = dict(fx)
    T = u * DUR[name]
    if name == "crouch":
        # The pawn's leg pieces are skinned to Hips AND Foot and run up inside the skirt: bending Spine1 or turning a
        # foot pushes them out through the skirt. So the crouch is a sink, chest and head only, and a squash.
        w = smooth(T / 0.35)
        off.z -= 0.09 * w                                                         # sinks, coiled
        turn_world(local, "Spine2", (1, 0, 0), math.radians(8) * w)               # shoulders curl in
        turn_world(local, "Head", (1, 0, 0), math.radians(10) * w)                # chin down
        put_hand(hands, "Right", TUCK_R, w, 1.35)                                 # fists tucked under the chin
        put_hand(hands, "Left", TUCK_L, w, 1.35)
        fx["sq"] = -0.07 * w
    elif name == "fist_up":
        tw = back_out(T / 0.22)                                                   # 0.22 s thrust, runs past, settles
        shake = 0.07 * math.sin(T * 26.0) * smooth((T - 0.35) / 0.2)              # the raised fist trembles
        put_hand(hands, "Right", vlerp(TUCK_R, SKY_R, tw) + Vector((0, 0, shake)), 1.0,
                 lerp(1.35, 1.02, clamp01(tw)))
        put_hand(hands, "Left", TUCK_L, 1.0, 1.35)                                # other fist stays tucked
        off.z += lerp(-0.09, 0.08, tw)                                            # springs up (no foot turn,
        turn_world(local, "Spine2", (1, 0, 0), math.radians(lerp(8, -9, tw)))     # see crouch)
        turn_world(local, "Head", (1, 0, 0), math.radians(lerp(10, -14, tw)))     # looks up at the fist
        fx["sq"] = lerp(-0.07, 0.0, clamp01(tw)) + 0.09 * math.sin(math.pi * clamp01(T / 0.32))   # stretches tall
    elif name == "flex":
        a = smooth(T / 0.15)                                                      # both fists dip to the chest...
        r = back_out((T - 0.12) / 0.3)                                            # ...then pop up into the pose
        rr = clamp01(r)
        pops = 0.0
        if 0.6 < T < 1.6:
            pops = math.sin((T - 0.6) / 1.0 * 2 * math.pi * 2)                   # two slow chest pops
        squeeze = 0.15 * abs(pops)                                                # fists pump in with each pop
        fr = Vector(FLEX_R) + Vector((squeeze, 0, -squeeze))
        fl = Vector(FLEX_L) + Vector((-squeeze, 0, -squeeze))
        put_hand(hands, "Right", vlerp(vlerp(SKY_R, DIP_R, a), fr, r), 1.0, lerp(lerp(1.02, 1.35, a), 1.55, rr))
        put_hand(hands, "Left", vlerp(vlerp(TUCK_L, DIP_L, a), fl, r), 1.0, lerp(1.35, 1.55, rr))
        turn_world(local, "Spine2", (0, 0, 1), math.radians(12) * pops)          # chest swings left, right
        turn_world(local, "Spine2", (1, 0, 0), math.radians(lerp(lerp(-9, 6, a), -10, rr)))   # curls, then chest out
        turn_world(local, "Head", (1, 0, 0), math.radians(lerp(lerp(-14, 6, a), -4, rr)))
        off.z += lerp(lerp(0.08, -0.03, a), 0.02, rr) + 0.03 * abs(pops)
        fx["bulge"] = max(r, 0.0) * (0.7 + 0.45 * abs(pops)) * (1.0 - smooth((T - 1.62) / 0.16))
        fx["sq"] = -0.04 * a * (1 - rr) + 0.05 * math.sin(math.pi * clamp01((T - 0.12) / 0.3)) - 0.03 * abs(pops)
    elif name == "dare":
        back = smooth(T / 0.15)                                                   # pulls the hand back first...
        reach = back_out((T - 0.13) / 0.27)                                       # ...then shoots it out
        flick = 0.0
        if 0.45 < T < 1.0:
            flick = 0.5 - 0.5 * math.cos((T - 0.45) / 0.55 * 2 * math.pi * 2)    # two slow "come on" flicks
        # the hand held out in front at chest height, off to the side (not over the face), pulled in with each flick
        hand = vlerp(vlerp(FLEX_R, BACK_R, back), DARE_R, reach) + Vector((0, 0.4 * flick, 0.3 * flick))
        put_hand(hands, "Right", hand, 1.0, lerp(lerp(1.55, 1.4, back), 1.12, clamp01(reach)))
        lw = 1.0 - smooth(T / 0.35)                                               # left arm drops back to rest
        put_hand(hands, "Left", FLEX_L, lw, lerp(1.0, 1.55, lw))
        fx["palm"] = smooth((T - 0.1) / 0.3)
        fx["flick"] = flick
        cock = smooth((T - 0.15) / 0.3)
        turn_world(local, "Head", (0, 1, 0), -math.radians(18) * cock)           # head cocked
        turn_world(local, "Spine2", (1, 0, 0), math.radians(lerp(-10, 6, smooth(T / 0.3))))   # leans back, cocky
        fx["sq"] = -0.015 * flick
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
rest_pose[3]["arm"] = 0.0      # standing: the model's own short stub and floating mitten, as in the game


def pose_raw(t):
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


HEAD_LAG, HEAD_LAG_MIX = 3, 0.55     # the big head trails the body by a few frames (follow-through)


def pose_at(t):
    p = pose_raw(t)
    if 0 <= t < LENGTH + HEAD_LAG:
        local = dict(p[0])
        late = pose_raw(t - HEAD_LAG)[0]
        target = world_delta(local, P_ + "Head").slerp(world_delta(late, P_ + "Head"), HEAD_LAG_MIX)
        local[P_ + "Head"] = world_delta(local, P_ + "Neck").inverted() @ target
        p = (local, p[1], p[2], p[3])
    return p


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
MW0 = pawn.matrix_world.copy()        # the pawn's world matrix before it is hung under the squash empty
# squash and stretch: the whole pawn (and the arm balls) hang under an empty at its feet whose scale is keyed
SQ = bpy.data.objects.new("Squash", None)
scene.collection.objects.link(SQ)
for o in [pawn] + list(BULGE.values()) + list(ELBOW.values()):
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


def apply_pose(pose, frame):
    local, off, hands, fx = pose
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
        # upper arm: shoulder -> elbow, forearm tube: elbow -> mitten; each tube stretched to reach (a little into
        # the mitten so there is no gap). k = 0 is a short stub with the floating mitten (standing, as in the game):
        # the arm grows out of it as the emote starts and folds back in as it ends.
        k = clamp01(fx["arm"])
        st = STUB[side]
        S = pose_m[a].translation
        E = elbow(S, H, bend, sx)
        d0 = rot_a[a] @ Vector((0, 1, 0))
        du = d0.lerp((E - S).normalized(), k).normalized() if (E - S).length > 1e-6 else d0
        E = S + du * lerp(st["y1"], (E - S).length, k)
        over = st["rad"] * 0.6 * k
        for bone, p0, p1, grow in ((a, S, E, 1.0), (f, E, H, k)):
            d = p1 - p0
            s = max((d.length * grow + over) / st["y1"], 1e-3)
            t = max(smooth(grow * 3.0), 1e-3)            # a folded-away forearm also goes thin (no flat disc left)
            q = aim(rot_a[bone], d) if d.length > 1e-6 else rot_a[bone]
            pose_m[bone] = Matrix.Translation(p0) @ q.to_matrix().to_4x4() @ Matrix.Diagonal((t, s, t, 1.0))
            scales[bone] = (t, s, t)
        # the mitten continues the forearm (its open cuff faces the tube, never the camera); the right one can be
        # turned palm up and its wrist bent back ("come on")
        q = rot_a[h]
        if (H - E).length > 1e-6:
            q = q.slerp(aim(q, H - E), k)
        if side == "Right":
            q = q @ Quaternion((0, 1, 0), -math.radians(90) * fx["palm"]) \
                  @ Quaternion((1, 0, 0), -math.radians(60) * fx["flick"])
        pose_m[h] = Matrix.Translation(H) @ q.to_matrix().to_4x4()
        # biceps bump on the upper arm, on the side facing the forearm
        o = BULGE[side]
        g = fx["bulge"]
        up = E - S
        n_ = (H - E) - up.normalized() * (H - E).dot(up.normalized()) if up.length > 1e-6 else Vector((0, 0, 1))
        n_ = n_.normalized() if n_.length > 1e-6 else Vector((0, 0, 1))
        c = S + up * 0.55 + n_ * st["rad"] * 0.7
        o.location = MW0 @ c
        r = st["rad"] * W_SCALE * 1.15 * g
        o.scale = (max(r, 1e-4),) * 3
        o.keyframe_insert("location", frame=frame)
        o.keyframe_insert("scale", frame=frame)
        o = ELBOW[side]
        o.location = MW0 @ E
        o.scale = (max(st["rad"] * W_SCALE * 1.08 * smooth(k), 1e-4),) * 3
        o.keyframe_insert("location", frame=frame)
        o.keyframe_insert("scale", frame=frame)

    z = 1.0 + fx["sq"]
    SQ.scale = (1.0 / math.sqrt(z), 1.0 / math.sqrt(z), z)      # squash / stretch, volume kept
    SQ.keyframe_insert("scale", frame=frame)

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
            pb.scale = scales[n]
            pb.keyframe_insert("scale", frame=frame)


total = LEAD + LENGTH + TAIL
poses = [pose_at(f - E0) for f in range(1, total + 1)]
for f, p in enumerate(poses, start=1):
    apply_pose(p, f)
scene.frame_start, scene.frame_end = 1, total

for arm in clips.values():
    arm.animation_data.action = None
    arm.hide_viewport = True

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
STILLS = (-1, 8, 14, 20, 30, 44, 56, 66, 78, 90, 100, 108, 118, 128)
if MODE == "stills":
    scene.render.resolution_x = scene.render.resolution_y = 360
    for view in ("front34", "front", "far"):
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
