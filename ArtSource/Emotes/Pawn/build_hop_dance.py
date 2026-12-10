# Pawn joy emote "hop-hop dance" (EMOTE_SCRIPTS 2.3) - preview builder.
#
# Run with Blender in background:
#   blender -b --factory-startup --python build_hop_dance.py -- <mode> <out_dir>
#   mode: stills (one loop as PNGs + a contact sheet) | video (MP4) | blend (save .blend only) | seam (print joint jumps)
#
# One loop is 2.4 s = four beats of 0.6 s ("통 · 통 · 짝짝 · 통!") and repeats until the pawn moves, so the last frame
# of beat 4 must flow straight into beat 1. The loop is built as a ring: every beat, beat 1 included, crossfades in
# from the end of the beat before it, so the seam is just one more beat boundary.
#
# The retarget (world-space rotation deltas from the T-pose rest, ALIGN, SPREAD, head-relative hands, per-part k,
# extras layer) is copied from build_basic_march.py (R919/R920), which stays untouched.
#
# 3rd pass (paid emote, "finish the Blender polish"): two round arm tubes + an elbow ball instead of the flat stub
# (same build as build_fist_pump.py), growing out of the stub as the dance starts and folding back as it ends; the
# mitten continues the forearm so its open cuff never faces the camera; anticipation before each jump, overshoot and
# settle on landings and the turn, the big head trailing the body, squash and stretch of the whole pawn, lighter
# feet (the leg lump is skinned to hips and feet, so turned feet cut through the skirt), soft sun shadows.

import bmesh, bpy, math, os, sys
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
PAWN = os.path.join(REPO, "Assets", "Art", "Pawn", "Pawn.fbx")
CLIPS = os.path.join(HERE, "Mixamo")
# only the pieces this emote uses (the folder is shared with the other pawn emotes)
CLIP_FILES = ("HopJump_InPlace", "HopClap_Standing", "HopJoyfulJump", "HighKneesWalk_InPlace")

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
MODE = argv[0] if argv else "stills"
OUT = argv[1] if len(argv) > 1 else os.path.join(HERE, "Preview")
os.makedirs(OUT, exist_ok=True)

FPS = 30
BEAT = 18          # 0.6 s
LOOP = 4 * BEAT    # 2.4 s
LOOPS = 3          # loops shown in the preview, so the seam is seen twice
LEAD = 15          # idle frames before the emote
START = 5          # 0.15 s blend in from standing (EMOTE_SCRIPTS 1)
STOP = 8           # 0.25 s blend out to standing when the dance is cut
TAIL = 15          # idle frames after
E0 = LEAD + 1      # first emote frame
FADE = 3           # crossfade frames at every beat boundary, the loop seam included

P_ = "mixamorig:"


def ease(a, b):
    return lambda u: a + (b - a) * (u * u * (3 - 2 * u))


def lin(a, b):
    return lambda u: a + (b - a) * u


def smooth(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


def span(u, a, b):
    """0 before a, 1 after b, smooth in between."""
    return smooth((u - a) / (b - a))


# One beat = a main clip (hips offset, spine, head and whatever a layer does not override) plus optional per-part
# layers {"legs" | "arms": (clip, src)}. src maps u in 0..1 to a clip frame (1-based, 30 fps).
# k = exaggeration per body part: (legs, arms, spine+hips, head)
HOP = ("HopJump_InPlace", lin(12, 44))   # dip, spring, tuck, land, dip again: one hop per beat
SEGMENTS = [
    dict(name="hop_left",  s=0,  e=18, main=HOP, k=(0.5, 1.3, 0.12, 0.3)),
    dict(name="hop_right", s=18, e=36, main=HOP, k=(0.5, 1.3, 0.12, 0.3)),
    # two quick steps on the spot (the march clip, one cycle = two steps) under two claps (clip claps every 9 frames)
    dict(name="clap",      s=36, e=54, main=("HopClap_Standing", lin(1, 19)),
         legs=("HighKneesWalk_InPlace", lin(1, 37)), k=(0.8, 1.0, 0.3, 0.5)),
    # crouch, jump with both arms flung up, land - the turn is added in extras; arms stay up through the landing
    dict(name="spin",      s=54, e=72, main=("HopJoyfulJump", lin(13, 37)),
         arms=("HopJoyfulJump", lambda u: min(13 + 24 * u, 28.0)), k=(0.55, 1.25, 0.15, 0.3)),
]
REST = ("HopJoyfulJump", 1.0)

# Arms lifted out sideways so the mittens clear the skirt (build_basic_march.py SPREAD). Arm-up beats need less.
SPREAD = {"rest": 50, "hop_left": 25, "hop_right": 25, "clap": 30, "spin": 15}

HEAD_NEAR, HEAD_FAR = 2.2, 3.6
HEAD_REACH = 1.0
# elbow bend = (shoulder->elbow + elbow->mitten) / (shoulder->mitten): 1 = straight arm
BEND_REST, BEND_HOP, BEND_CLAP, BEND_HURRAY = 1.15, 1.12, 1.4, 1.05
ARM_GROW = 8       # frames the arms take to grow out of the stub when the dance starts (and to fold back in)
HEAD_LAG, HEAD_LAG_MIX = 3, 0.55     # the big head trails the body by this many frames, this much
NOD = 140.0        # head nod per unit of vertical acceleration (hips heights / frame^2), degrees
ROLL = 120.0       # head roll per unit of sideways acceleration

# Sideways hops stay within half a step of the physics body (EMOTE_SCRIPTS 2.3): the drawn body goes to +SIDE (the
# pawn's left), then across to -SIDE, and the clap steps bring it home. In hips heights.
SIDE = 0.5        # = 0.13 of the pawn's height
# The pawn's hips sit at a quarter of its height, so the clip's jump measured in hips heights lifts it by a few
# percent only. Hops get their own arc (hips heights): a dip from the clip's crouch plus this much air.
HOP_AIR = 0.55
SPIN_AIR = 0.9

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
# the model's own hierarchy: the clips' deltas are taken along it, even after the forearm and mitten are re-parented
ORIG_PAR = {b.name: (b.parent.name if b.parent else None) for b in pawn.data.bones}

clips = {}
for f in CLIP_FILES:
    arm, objs = import_fbx(os.path.join(CLIPS, f + ".fbx"))
    arm.name = "clip_" + f
    arm.hide_render = True
    clips[f] = arm

bones = [b.name for b in pawn.data.bones]        # parents come before children


def rest_world_rot(arm, name):
    return (rot3(arm.matrix_world) @ rot3(arm.data.bones[name].matrix_local)).to_quaternion()


_cache = {}


def sample(clip_name, src):
    """World-space rotation deltas (local to parent), hips offset and hand placement of a clip at a source frame."""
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
        par = ORIG_PAR[n]
        local[n] = (world[par].inverted() @ world[n]) if par else world[n]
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
        hands[side] = (v, 1.0 - u * u * (3 - 2 * u), BEND_REST)
    res = (local, (cur_head - rest_head) / max(rest_head.z, 1e-3), hands)
    _cache[key] = res
    return res


def layered(seg, u):
    """Main clip with the legs / arms layers laid over it."""
    clip, src = seg["main"]
    local, off, hands = sample(clip, src(u))
    local = dict(local)
    for name, p in (("legs", 0), ("arms", 1)):
        if name in seg:
            lc, ls = seg[name]
            l2, _, h2 = sample(lc, ls(u))
            for n in bones:
                if part(n) == p:
                    local[n] = l2[n]
            if p == 1:
                hands = h2
    return local, off.copy(), dict(hands)


def exaggerate(pose, k, spread=0.0):
    local, off, hands = pose
    out = {n: scale_quat(q, k[part(n)]) for n, q in local.items()}
    if spread:
        a = math.radians(spread)
        out[P_ + "RightArm"] = Quaternion((0, 1, 0), a) @ out[P_ + "RightArm"]
        out[P_ + "LeftArm"] = Quaternion((0, 1, 0), -a) @ out[P_ + "LeftArm"]
    return out, off, hands


def blend(a, b, w):
    """Poses are (local, off, hands, fx): hands[side] = (head-relative spot, weight, elbow bend),
    fx = {"arm": 0 stub .. 1 full arm, "sq": squash (-) / stretch (+) of the whole pawn}."""
    la, oa, ha, fa = a
    lb, ob, hb, fb = b
    hands = {s: (ha[s][0].lerp(hb[s][0], w), ha[s][1] + (hb[s][1] - ha[s][1]) * w,
                 ha[s][2] + (hb[s][2] - ha[s][2]) * w) for s in ha}
    fx = {k: fa[k] + (fb[k] - fa[k]) * w for k in fa}
    return {n: la[n].slerp(lb[n], w) for n in la}, oa.lerp(ob, w), hands, fx


def back_out(x, c1=1.2):
    """0 -> 1 that runs a little past 1 and settles back: overshoot (c1 1.2 ~ 6 %, 1.7 ~ 10 %)."""
    x = min(max(x, 0.0), 1.0)
    return 1.0 + (c1 + 1.0) * (x - 1.0) ** 3 + c1 * (x - 1.0) ** 2


def settle(x, c1=1.2):
    """Starts gently, runs a few percent past 1 near the end and settles back (back_out starts at ~4x the average
    speed: a 360 turn would jump 195 deg in a frame). c1 1.2 ~ 3 % past."""
    x = min(max(x, 0.0), 1.0)
    return smooth(x) + 0.15 * c1 * math.sin(math.pi * x) * x * x


def bump(u, a, b):
    """0 -> 1 -> 0 between a and b."""
    if u <= a or u >= b:
        return 0.0
    return math.sin(math.pi * (u - a) / (b - a))


def keyed(keys, u):
    """Smooth piecewise curve through (u, value) keys."""
    for (u0, a), (u1, b) in zip(keys, keys[1:]):
        if u <= u1:
            return a + (b - a) * smooth((u - u0) / (u1 - u0))
    return keys[-1][1]


# squash (-) / stretch (+) per beat: a squash into each take-off (anticipation), a stretch on the way up, a squash on
# landing that the next beat's take-off grows out of. Each beat ends on the value the next one starts with.
SQ_KEYS = {
    "hop_left":  [(0.0, -0.06), (0.16, -0.09), (0.3, 0.09), (0.5, 0.0), (0.82, 0.0), (0.9, -0.1), (1.0, -0.06)],
    "hop_right": [(0.0, -0.06), (0.16, -0.09), (0.3, 0.09), (0.5, 0.0), (0.82, 0.0), (0.9, -0.1), (1.0, -0.06)],
    "clap":      [(0.0, -0.06), (0.2, 0.0), (1.0, 0.0)],
    "spin":      [(0.0, 0.0), (0.14, -0.11), (0.27, 0.12), (0.5, 0.0), (0.84, 0.0), (0.9, -0.12), (1.0, -0.06)],
}


def turn(local, bone, axis, angle):
    local[P_ + bone] = Quaternion(axis, angle) @ local[P_ + bone]


# Mitten track for the whole loop, placed by the head (head radii from the head centre, world axes; the pawn faces
# -Y, +X is its left). The pawn's shoulders sit right under its big head and its body is wider than its arms are
# long, so the clips' hands would only reach its cheeks or vanish into the skirt. Every beat starts exactly where the
# beat before it left the mittens - beat 1 starts from beat 4's 만세 - so no boundary, the loop seam included, snaps.
def V(x, y, z):
    return Vector((x, y, z))


def mirror(p):
    return (V(-p[1].x, p[1].y, p[1].z), V(-p[0].x, p[0].y, p[0].z))


LOW = (V(1.15, -0.55, -0.6), V(-1.15, -0.55, -0.6))          # (left, right): wind-up beside the shoulders
# Raised mittens sit wide: the arms run straight from shoulders right under the big head, so a mitten straight above
# it would put the arm through the head (head radius 1; the shoulders are at (+-0.7, 0, -1.15)).
UP_L = (V(1.75, -0.35, 0.45), V(-1.55, -0.6, 1.25))          # swung up to the pawn's left: left out, right up
UP_R = mirror(UP_L)
MID_L = (UP_L[0].lerp(LOW[0], 0.45), UP_L[1].lerp(LOW[1], 0.45))
MID_R = mirror(MID_L)
CLAP_Y, CLAP_Z, APART, TOGETHER = -1.6, -1.05, 0.93, 0.18     # claps in front of the chest top
CLAP_OPEN = (V(APART, CLAP_Y, CLAP_Z), V(-APART, CLAP_Y, CLAP_Z))
HURRAY = (V(1.55, -0.45, 1.1), V(-1.55, -0.45, 1.1))          # "만세": a V around the head
CLAPS = (0.42, 0.78)                                          # the two claps, as u of the clap beat

TRACK = {
    "hop_left":  [(0.0, HURRAY), (0.3, LOW), (0.5, UP_L), (0.8, UP_L), (1.0, MID_L)],
    "hop_right": [(0.0, MID_L), (0.3, LOW), (0.5, UP_R), (0.8, UP_R), (1.0, MID_R)],
    "clap":      [(0.0, MID_R), (0.22, CLAP_OPEN), (1.0, CLAP_OPEN)],
    "spin":      [(0.0, CLAP_OPEN), (0.2, LOW), (0.46, HURRAY), (1.0, HURRAY)],
}


OVERSHOOT = (UP_L, UP_R, HURRAY)        # flung-up arms run a little past and settle


def track(name, u):
    keys = TRACK[name]
    for (u0, a), (u1, b) in zip(keys, keys[1:]):
        if u <= u1:
            x = (u - u0) / (u1 - u0)
            w = settle(x, 1.4) if b in OVERSHOOT and a is not b else smooth(x)
            left, right = a[0].lerp(b[0], w), a[1].lerp(b[1], w)
            break
    if name == "clap" and u > 0.22:
        near = max(math.exp(-2.0 * ((u - c) / 0.1) ** 2) for c in CLAPS)
        gap = APART + (TOGETHER - APART) * near
        left, right = V(gap, CLAP_Y, CLAP_Z), V(-gap, CLAP_Y, CLAP_Z)
    bend = {"clap": keyed([(0.0, BEND_HOP), (0.22, BEND_CLAP), (1.0, BEND_CLAP)], u),
            "spin": keyed([(0.0, BEND_CLAP), (0.2, BEND_HOP), (0.42, BEND_HURRAY), (1.0, BEND_HURRAY)], u),
            "hop_left": keyed([(0.0, BEND_HURRAY), (0.3, BEND_HOP), (1.0, BEND_HOP)], u)}.get(name, BEND_HOP)
    return {"Left": (left, 1.0, bend), "Right": (right, 1.0, bend)}


def extras(name, u, pose):
    """Hand-made layers the clips do not have. Axes are world: the pawn faces -Y, +X is its left."""
    local, off, hands = pose
    # drop the clips' turn about the vertical (the hop clip twists up to 29 deg): keep only the lean
    hq = local[P_ + "Hips"]
    tw = Quaternion((hq.w, 0.0, 0.0, hq.z))
    if tw.magnitude > 1e-6:
        tw.normalize()
        local[P_ + "Hips"] = hq @ tw.inverted()
    air = math.sin(math.pi * span(u, 0.28, 0.88))           # 0 on the ground, 1 at the top of a hop
    hands = track(name, u)
    fx = {"arm": 1.0, "sq": keyed(SQ_KEYS[name], u)}
    if name in ("hop_left", "hop_right"):
        sgn = 1.0 if name == "hop_left" else -1.0
        start, end = (0.0, SIDE) if name == "hop_left" else (SIDE, -SIDE)
        # anticipation: a small push the other way while crouching; overshoot: lands a touch past and settles
        side_w = settle((u - 0.30) / 0.55, 1.2) if u > 0.30 else 0.0
        off.x = start + (end - start) * side_w - sgn * 0.08 * bump(u, 0.0, 0.32)
        turn(local, "Hips", (0, 1, 0), sgn * math.radians(5) * bump(u, 0.0, 0.32))   # leans away, then into it
        off.y = 0.0
        off.z = min(off.z, 0.0) * 0.6 + HOP_AIR * air
        # both arms swing up toward the side the pawn hops to (mittens: TRACK); the stubs lean the same way
        swing = math.radians(30) * span(u, 0.3, 0.5) * (1.0 - 0.45 * span(u, 0.8, 1.0))
        for arm in ("RightArm", "LeftArm"):
            turn(local, arm, (0, 1, 0), -sgn * swing)
        turn(local, "Hips", (0, 1, 0), -sgn * math.radians(8) * air)          # leans into the hop
        turn(local, "Head", (0, 1, 0), sgn * math.radians(6) * air)           # head stays level-ish, cheeky
    elif name == "clap":
        off.x = -SIDE * (1.0 - span(u, 0.0, 0.85))                            # steps home
        off.y = 0.0
        off.z += 0.14 * abs(math.sin(u * 2 * math.pi))                        # bounce on each step
        turn(local, "Hips", (0, 1, 0), math.radians(5) * math.sin(u * 2 * math.pi))
    elif name == "spin":
        off.x, off.y = 0.0, 0.0
        off.z = min(off.z, 0.0) * 0.6 + SPIN_AIR * air
        # wind-up: turns a little the other way while crouching, then one full turn in the air that runs a little
        # past and settles back on landing
        yaw = 2 * math.pi * (settle((u - 0.22) / 0.6, 0.9) if u > 0.22 else 0.0) \
            - math.radians(22) * bump(u, 0.0, 0.3)
        turn(local, "Hips", (0, 0, 1), yaw)
        q = Quaternion((0, 0, 1), yaw)
        for side in hands:
            hv, hw, hb = hands[side]
            hands[side] = (q @ hv, hw, hb)
        turn(local, "Spine2", (1, 0, 0), -math.radians(10) * air)             # chest up at the top: "만세"
    return local, off, hands, fx


def seg_pose(seg, t):
    u = min(max((t - seg["s"]) / float(seg["e"] - seg["s"]), 0.0), 1.0)
    p = exaggerate(layered(seg, u), seg["k"], SPREAD.get(seg["name"], 0))
    return extras(seg["name"], u, p)


rest_pose = exaggerate(sample(*REST), (1, 1, 1, 1), SPREAD["rest"]) + ({"arm": 0.0, "sq": 0.0},)


def loop_pose(c):
    """c = frame inside the loop (0 <= c < LOOP). Beat 1 fades in from the end of beat 4: the ring has no seam."""
    for i, seg in enumerate(SEGMENTS):
        if seg["s"] <= c < seg["e"]:
            p = seg_pose(seg, c)
            if c < seg["s"] + FADE:
                prev = SEGMENTS[i - 1]                      # i - 1 = -1 wraps to beat 4
                w = (c - seg["s"] + 1) / float(FADE + 1)
                p = blend(seg_pose(prev, prev["e"]), p, w)
            return p
    raise ValueError(c)


EMOTE_LEN = LOOPS * LOOP + STOP


_raw = {}


def pose_raw(t):
    """t = frames since the emote started."""
    if t < 0 or t >= EMOTE_LEN:
        return rest_pose
    if t in _raw:
        return _raw[t]
    p = loop_pose(t % LOOP)
    if t < START:
        p = blend(rest_pose, p, smooth((t + 1) / float(START + 1)))
    if t >= LOOPS * LOOP:                                    # the pawn moved: cut and settle
        p = blend(p, rest_pose, smooth((t - LOOPS * LOOP + 1) / float(STOP)))
    # the arms grow out of the model's stub over ARM_GROW frames, and fold back in over the cut
    fx = dict(p[3])
    fx["arm"] = min(fx["arm"], smooth((t + 1) / float(ARM_GROW)))
    if t >= LOOPS * LOOP:
        fx["arm"] = 1.0 - smooth((t - LOOPS * LOOP + 1) / float(STOP))
    _raw[t] = p = (p[0], p[1], p[2], fx)
    return p


def world_delta(local, n):
    par = ORIG_PAR[n]
    return (world_delta(local, par) @ local[n]) if par else local[n]


def no_twist(q):
    """q without its turn about the vertical."""
    tw = Quaternion((q.w, 0.0, 0.0, q.z))
    if tw.magnitude < 1e-6:
        return q
    tw.normalize()
    return q @ tw.inverted()


def pose_at(t):
    """The raw pose with the big head trailing the body: it keeps part of where it was HEAD_LAG frames ago (tilt only,
    not the turn) and nods / rolls against the body's up-down and sideways acceleration."""
    p = pose_raw(t)
    if not (0 <= t < EMOTE_LEN + HEAD_LAG):
        return p
    local = dict(p[0])
    head, neck = P_ + "Head", P_ + "Neck"
    now = world_delta(local, head)
    late = world_delta(pose_raw(t - HEAD_LAG)[0], head)
    lag = Quaternion().slerp(no_twist(late @ now.inverted()), HEAD_LAG_MIX)
    z = [pose_raw(t + d)[1] for d in (-1, 0, 1)]
    acc = z[0] - 2 * z[1] + z[2]
    nod = max(min(NOD * acc.z, 12.0), -12.0)                 # +X turns the head forward (the pawn faces -Y)
    roll = max(min(-ROLL * acc.x, 10.0), -10.0)              # +Y tips it toward +X
    target = Quaternion((0, 1, 0), math.radians(roll)) @ Quaternion((1, 0, 0), math.radians(nod)) @ lag @ now
    local[head] = world_delta(local, neck).inverted() @ target
    return (local, p[1], p[2], p[3])


# ---------------------------------------------------------------- apply to the pawn
P_rot = rot3(pawn.matrix_world).to_quaternion()
hips_name = P_ + "Hips"
pawn_hips_rest_w = pawn.matrix_world @ pawn.data.bones[hips_name].head_local
inv_world = pawn.matrix_world.inverted()

for pb in pawn.pose.bones:
    pb.rotation_mode = 'QUATERNION'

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

# --- two round arm tubes (same build as build_fist_pump.py, 2nd/3rd pass). The model's upper arm is a flat, squat
# stub skinned to Arm and the mitten floats (Hand): a stretched stub turns into a plank. The stub is replaced by two
# round tubes, one skinned to Arm (shoulder -> elbow) and one to ForeArm (elbow -> mitten), each of unit length y1
# so pose scale Y = wanted length / y1, plus an elbow ball. ForeArm and Hand are re-parented to the Shoulder so the
# stretched upper arm does not drag them; the clips' deltas still run along ORIG_PAR.
SIDES = (("Right", -1.0), ("Left", 1.0))        # side, sign of its x (the pawn's left is +X)
arm_to_mesh = pawn_mesh.matrix_world.inverted() @ pawn.matrix_world
W_SCALE = pawn.matrix_world.to_scale().x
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
    rad = max(math.hypot(p.x, p.z) for p in loc)
    STUB[side] = dict(y1=max(p.y for p in loc), rad=rad * 0.62)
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
_last_rot = {}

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
MW0 = pawn.matrix_world.copy()        # the pawn's world matrix before it is hung under the squash empty
# squash and stretch: the whole pawn (and the elbow balls) hang under an empty at its feet whose scale is keyed
SQ = bpy.data.objects.new("Squash", None)
scene.collection.objects.link(SQ)
for o in [pawn] + list(ELBOW.values()):
    o.parent = SQ


def aim(q, d):
    """q turned so that its bone Y axis points along d (keeps the roll)."""
    y = q @ Vector((0, 1, 0))
    return y.rotation_difference(d.normalized()) @ q


def elbow(S, H, bend, sx, body=Quaternion()):
    d = H - S
    L = d.length
    half = 0.5 * L * max(bend, 1.0)
    if L < 1e-6 or half <= 0.5 * L + 1e-6:
        return S + d * 0.5
    # elbows point out and down - out of the body, so they turn with it (a world-fixed pole flips mid-spin)
    pole = P_rot.inverted() @ (body @ Vector((sx, 0.0, -0.45)).normalized())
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
        par = ORIG_PAR[n]
        delta_w[n] = (delta_w[par] @ local[n]) if par else local[n]
        world_rot = delta_w[n] @ ALIGN.get(n, Quaternion()) @ P_rot @ b.matrix_local.to_quaternion()
        rot_a[n] = P_rot.inverted() @ world_rot
    # every bone placed along the model's own chain first (the clip's shoulder-relative mitten spot)
    for n in bones:
        par = ORIG_PAR[n]
        if par:
            rel = pawn.data.bones[par].matrix_local.inverted() @ pawn.data.bones[n].matrix_local
            head = (pose_m[par] @ rel).translation
        else:
            head = inv_world @ (pawn_hips_rest_w + off * pawn_hips_rest_w.z)
        pose_m[n] = Matrix.Translation(head) @ rot_a[n].to_matrix().to_4x4()

    scales = {}
    k = smooth(fx["arm"])
    for side, sx in SIDES:
        a, f, h = (P_ + side + s for s in ("Arm", "ForeArm", "Hand"))
        H = pose_m[h].translation
        v, w, bend = hands[side]
        if w > 0:
            centre = pose_m[head_bone.name] @ centre_in_head
            H = H.lerp(centre + (P_rot.inverted() @ v) * (head_r * HEAD_REACH) / W_SCALE, w)
        # upper arm: shoulder -> elbow, forearm tube: elbow -> mitten, each stretched to reach (a little into the
        # mitten so there is no gap). k = 0 is the model's short stub with the floating mitten (standing, as in the
        # game): the arm grows out of it as the dance starts and folds back in as it is cut.
        st = STUB[side]
        S = pose_m[a].translation
        E = elbow(S, H, bend, sx, delta_w[hips_name])
        d0 = rot_a[a] @ Vector((0, 1, 0))
        du = d0.lerp((E - S).normalized(), k).normalized() if (E - S).length > 1e-6 else d0
        E = S + du * (st["y1"] + ((E - S).length - st["y1"]) * k)
        over = st["rad"] * 0.6 * k
        for bone, p0, p1, grow in ((a, S, E, 1.0), (f, E, H, k)):
            d = p1 - p0
            s = max((d.length * grow + over) / st["y1"], 1e-3)
            q = aim(rot_a[bone], d) if d.length > 1e-6 else rot_a[bone]
            pose_m[bone] = Matrix.Translation(p0) @ q.to_matrix().to_4x4() @ Matrix.Diagonal((1.0, s, 1.0, 1.0))
            scales[bone] = s
        # the mitten continues the forearm: its open cuff faces the tube, never the camera
        q = rot_a[h]
        if (H - E).length > 1e-6:
            q = q.slerp(aim(q, H - E), k)
        pose_m[h] = Matrix.Translation(H) @ q.to_matrix().to_4x4()
        o = ELBOW[side]
        o.location = MW0 @ E
        o.scale = (max(st["rad"] * W_SCALE * 1.08 * k, 1e-4),) * 3
        o.keyframe_insert("location", frame=frame)
        o.keyframe_insert("scale", frame=frame)

    z = 1.0 + fx["sq"]
    SQ.scale = (1.0 / math.sqrt(z), 1.0 / math.sqrt(z), z)      # squash / stretch, volume kept
    SQ.keyframe_insert("scale", frame=frame)

    for n in bones:
        b = pawn.data.bones[n]
        par = b.parent                                          # the re-parented hierarchy Blender evaluates
        m = pose_m[n]
        if par:
            pm = pose_m[par.name]
            if par.name in scales:                              # nothing hangs under a stretched tube, but be safe
                pm = pm @ Matrix.Diagonal((1.0, 1.0 / scales[par.name], 1.0, 1.0))
            basis = (pm @ (par.matrix_local.inverted() @ b.matrix_local)).inverted() @ m
        else:
            basis = b.matrix_local.inverted() @ m
        loc, rot, scl = basis.decompose()
        # keep neighbouring keys on the same quaternion hemisphere, or the in-between frames of the full turn
        # interpolate the long way round
        last = _last_rot.get(n)
        if last is not None and last.dot(rot) < 0:
            rot.negate()
        _last_rot[n] = rot.copy()
        pb = pawn.pose.bones[n]
        pb.rotation_quaternion = rot
        pb.keyframe_insert("rotation_quaternion", frame=frame)
        if not par or n.endswith(("ForeArm", "Hand")):
            pb.location = loc
            pb.keyframe_insert("location", frame=frame)
        if n in scales:
            pb.scale = (1.0, scales[n], 1.0)
            pb.keyframe_insert("scale", frame=frame)
    return pose_m


total = LEAD + EMOTE_LEN + TAIL
poses = [pose_at(f - E0) for f in range(1, total + 1)]
intended = {}
for f, p in enumerate(poses, start=1):
    intended[f] = apply_pose(p, f)
scene.frame_start, scene.frame_end = 1, total

# check that Blender lands the tubes and mittens where apply_pose() meant them (re-parenting and scale inheritance
# are easy to get wrong)
_err = 0.0
for f in range(1, total + 1, 7):
    scene.frame_set(f)
    for side, _ in SIDES:
        for s in ("Arm", "ForeArm", "Hand"):
            n = P_ + side + s
            _err = max(_err, (pawn.pose.bones[n].head - intended[f][n].translation).length * W_SCALE)
print("ARM CHECK max head error %.4f" % _err)

for arm in clips.values():
    arm.animation_data.action = None
    arm.hide_viewport = True

# ---------------------------------------------------------------- stage
H_ALL = max((pawn_mesh.matrix_world @ Vector(c)).z for c in pawn_mesh.bound_box)
bpy.ops.mesh.primitive_plane_add(size=H_ALL * 12, location=(0, 0, 0))
floor = bpy.context.active_object
fm = bpy.data.materials.new("Floor")
fm.use_nodes = True
fb = next(n for n in fm.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
fb.inputs["Base Color"].default_value = (0.42, 0.44, 0.47, 1)
floor.data.materials.append(fm)

# a faint mark where the physics body stands, so the half-step limit of the side hops can be judged
bpy.ops.mesh.primitive_circle_add(vertices=48, radius=H_ALL * 0.32, fill_type='NGON', location=(0, 0, H_ALL * 0.002))
mark = bpy.context.active_object
mm = bpy.data.materials.new("Mark")
mm.use_nodes = True
mb = next(n for n in mm.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
mb.inputs["Base Color"].default_value = (0.33, 0.35, 0.38, 1)
mark.data.materials.append(mm)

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
CENTER = Vector((sum(v.x for v in bb) / 8, sum(v.y for v in bb) / 8, H_ALL * 0.55))
target.location = CENTER
cam_d = bpy.data.cameras.new("Cam")
cam_d.lens = 50
cam = bpy.data.objects.new("Cam", cam_d)
scene.collection.objects.link(cam)
VIEWS = {   # the pawn faces -Y; a bit wider than the march views - the dance moves sideways and jumps
    "front34": CENTER + Vector((-H_ALL * 1.5, -H_ALL * 2.9, H_ALL * 0.5)),
    "front": CENTER + Vector((0, -H_ALL * 3.2, H_ALL * 0.3)),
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
try:
    scene.eevee.taa_render_samples = 16    # clay preview: 16 samples look the same and render 4x faster
except AttributeError:
    pass

print("PAWN height %.3f hips %.3f head_r %.3f side %.3f (= %.2f of height)" % (
    H_ALL, pawn_hips_rest_w.z, head_r, SIDE * pawn_hips_rest_w.z, SIDE * pawn_hips_rest_w.z / H_ALL))

if MODE in ("blend", "video", "stills"):
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "pawn_hop_dance.blend"))

# ---------------------------------------------------------------- output
if MODE == "seam":
    # Frame-to-frame change of the 11 bones the mesh is bound to, over the second loop and into the third: the
    # seam (loop 2 + 0) must not stand out from the beat boundaries (+18, +36, +54).
    bound = {g.name for g in pawn_mesh.vertex_groups} & {b.name for b in pawn.data.bones}
    bound = [n for n in bound if any(g.group == pawn_mesh.vertex_groups[n].index
                                     for v in pawn_mesh.data.vertices for g in v.groups)]

    def keyed(f):
        scene.frame_set(f)
        return {n: ((pawn.matrix_world @ pawn.pose.bones[n].matrix).to_quaternion(),
                    pawn.matrix_world @ pawn.pose.bones[n].head) for n in bound}

    print("bound bones:", len(bound))
    prev = keyed(E0 + LOOP - 1)
    for f in range(E0 + LOOP, E0 + 2 * LOOP + 3):
        cur = keyed(f)
        turn_ = max((min(a, 360 - a), n) for n, a in
                    ((n, math.degrees(prev[n][0].rotation_difference(cur[n][0]).angle)) for n in bound))
        move = max(((cur[n][1] - prev[n][1]).length / H_ALL, n) for n in bound)
        c = (f - E0) % LOOP
        print("loop+%2d%s turn %5.1f deg %-22s move %.3f H %s" % (
            c, " <-- seam" if c == 0 else (" <-- beat" if c % BEAT == 0 else ""), turn_[0], turn_[1][len(P_):],
            move[0], move[1][len(P_):]))
        prev = cur
elif MODE == "stills":
    scene.render.resolution_x = scene.render.resolution_y = 300
    cam_d.lens = 85                                        # check sheets: the pawn fills the tile
    views = argv[2].split(",") if len(argv) > 2 else ["front34"]
    frames = list(range(LOOP, 2 * LOOP + 1, 3))           # the second loop, seam to seam
    if len(argv) > 3:                                      # or chosen frames (from emote start), drawn large
        frames = [int(x) for x in argv[3].split(",")]
        scene.render.resolution_x = scene.render.resolution_y = 520
    import numpy as np
    for view in views:
        cam.location = VIEWS[view]
        cam_d.lens = 50 if view == "far" else 85           # far: what the match camera sees, for the silhouette check
        paths = []
        for t in frames:
            scene.frame_set(E0 + t)
            p = os.path.join(OUT, view, "still_%03d.png" % t)
            scene.render.filepath = p
            bpy.ops.render.render(write_still=True)
            paths.append(p)
        cols = 9
        rows = (len(paths) + cols - 1) // cols
        R = scene.render.resolution_x
        sheet = np.ones((rows * R, cols * R, 4), dtype=np.float32)
        for i, p in enumerate(paths):
            img = bpy.data.images.load(p)
            px = np.array(img.pixels[:], dtype=np.float32).reshape(R, R, 4)
            r, c = rows - 1 - i // cols, i % cols                # image rows go bottom-up
            sheet[r * R:(r + 1) * R, c * R:(c + 1) * R] = px
            bpy.data.images.remove(img)
        out = bpy.data.images.new("sheet", cols * R, rows * R, alpha=True)
        out.pixels = sheet.ravel()
        out.filepath_raw = os.path.join(OUT, "sheet_%s.png" % view)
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
        scene.render.filepath = os.path.join(OUT, "pawn_hop_dance_%s_" % view)
        bpy.ops.render.render(animation=True)
print("DONE", MODE, OUT)
