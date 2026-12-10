# Rook taunt (paid) "철벽 자랑" - Blender preview of Docs/Project/EMOTE_SCRIPTS_ROOK.md section 3.2.
#
# Run: blender -b --factory-startup --python build_wall_taunt.py -- <stills|video|blend> [out_dir] [views]
#
# Everything here (walls, portcullis, flag, torches, crack, dust, sparks, the light from the hole) is a simple
# stand-in so the user can judge the staging; nothing goes into the game.
#
# Layout (metres, the rook faces -Y, -X is ITS RIGHT and the screen's left):
#   * two battlement walls run left and right a little BEHIND the rook's centre (front face at y = +0.37), so the
#     rook can slide sideways in front of them and cover the hole with its body
#   * the portcullis lands in front of it (y = -0.52), top at 0.52: below the face
#   * the brick that drops out is in the right-hand wall (x = -0.45), the side the rook knocks on

import math, os, random, sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rook_common as rc
import bpy
from mathutils import Matrix, Vector

NAME = "rook_wall_taunt"
LENGTH = 5.9

# ---- beat times (seconds of emote time)
T_LAND = 0.74          # 1: the slam
T_HIPS = 0.98          # 2: hands on hips
T_WALL0, T_WALL1 = 1.06, 1.40
T_FLAG = 1.43
T_POINT = 1.78         # 3: hand goes out
T_DROP, T_CLANG = 1.96, 2.12
T_TORCH = 2.28
T_BECKON = (2.36, 2.68)
T_TAP = (3.22, 3.52)   # 4: two knocks on its own side
T_POP = 3.82           # the brick slips out
T_TOK = 4.04           # it hits the floor
T_SLIDE0, T_SLIDE1 = 4.40, 4.76   # 5: sneaks over to the hole
T_DOWN0, T_DOWN1 = 5.12, 5.50     # devices go away
T_BACK0, T_BACK1 = 5.46, 5.74     # back to its place

HIDE_X = -0.35         # how far it slides (half a step, the limit)
HOLE_X = -0.43
HOLE_Z = 0.348
WALL_Y = 0.37          # front face of the walls
GATE_Y = -0.52


def back_out(u, s=1.7):
    u = min(max(u, 0.0), 1.0) - 1.0
    return 1.0 + (s + 1) * u * u * u + s * u * u


def track(t, keys):
    """Piecewise curve. keys = [(time, value, ease)], ease of the segment that ENDS at that key:
    's' smooth (default), 'b' overshoot and settle, 'i' speeding up, 'o' slowing down."""
    if t <= keys[0][0]:
        return keys[0][1]
    for a, b in zip(keys, keys[1:]):
        if t <= b[0]:
            u = (t - a[0]) / (b[0] - a[0])
            e = b[2] if len(b) > 2 else 's'
            w = {'s': rc.smooth(u), 'b': back_out(u), 'i': u * u, 'o': 1 - (1 - u) ** 2}[e]
            if isinstance(a[1], tuple):
                return tuple(p + (q - p) * w for p, q in zip(a[1], b[1]))
            return a[1] + (b[1] - a[1]) * w
    return keys[-1][1]


# ---------------------------------------------------------------- the body
REST = (0.372, -0.013, 0.508)
HIP = (0.318, 0.030, 0.425)

L_HAND = [          # the hand that beckons (rook's left)
    (0.0, REST), (0.14, (0.37, -0.02, 0.48)), (0.42, (0.42, -0.08, 0.56), 'o'), (0.56, (0.38, 0.0, 0.42)),
    (0.68, (0.43, 0.0, 0.66), 'o'), (T_LAND + 0.05, (0.40, 0.0, 0.43), 'i'), (0.90, (0.47, 0.02, 0.58)),
    (T_HIPS + 0.08, HIP, 'b'), (T_POINT - 0.12, HIP), (T_POINT - 0.02, (0.36, -0.03, 0.50)),
    (T_POINT + 0.18, (0.36, 0.22, 0.55), 'b'), (T_BECKON[0], (0.36, 0.22, 0.54)),
    # two beckons: up and toward itself, back out
    (T_BECKON[0] + 0.13, (0.40, 0.10, 0.71), 'o'), (T_BECKON[0] + 0.27, (0.35, 0.23, 0.50), 'i'),
    (T_BECKON[1] + 0.13, (0.40, 0.10, 0.71), 'o'), (T_BECKON[1] + 0.27, (0.35, 0.23, 0.50), 'i'),
    (3.00, (0.36, 0.22, 0.52)), (3.16, HIP, 'b'), (T_POP + 0.02, HIP), (T_POP + 0.12, (0.40, 0.0, 0.48), 'o'),
    (T_SLIDE0, (0.38, 0.0, 0.47)), (T_SLIDE1 + 0.10, (0.36, -0.06, 0.47)), (T_BACK1, (0.36, -0.04, 0.49)),
    (LENGTH, REST)]

R_HAND = [          # the hand that knocks (rook's right)
    (0.0, REST), (0.14, (0.37, -0.02, 0.48)), (0.42, (0.42, -0.08, 0.56), 'o'), (0.56, (0.38, 0.0, 0.42)),
    (0.68, (0.43, 0.0, 0.66), 'o'), (T_LAND + 0.05, (0.40, 0.0, 0.43), 'i'), (0.90, (0.47, 0.02, 0.58)),
    (T_HIPS + 0.08, HIP, 'b'), (3.02, HIP),
    # knock 1 and 2: swing out, slap the side, bounce off
    (T_TAP[0] - 0.08, (0.48, 0.04, 0.60), 'o'), (T_TAP[0], (0.300, 0.03, 0.50), 'i'),
    (T_TAP[0] + 0.07, (0.36, 0.04, 0.51), 'o'), (T_TAP[1] - 0.09, (0.49, 0.04, 0.62), 'o'),
    (T_TAP[1], (0.300, 0.03, 0.50), 'i'), (T_TAP[1] + 0.10, (0.40, 0.05, 0.54), 'o'),
    # hangs there: the knock is still ringing ... then it freezes
    (T_POP, (0.40, 0.05, 0.54)), (T_POP + 0.10, (0.37, 0.09, 0.71), 'b'), (T_SLIDE0, (0.37, 0.09, 0.71)),
    (T_SLIDE1 + 0.10, (0.36, -0.06, 0.47)), (T_BACK1, (0.36, -0.04, 0.49)), (LENGTH, REST)]


# ---- Mixamo reference (already downloaded for the pawn, read only). The rook is one rigid tower, so only two kinds of
# numbers are taken: the hips' height + the back's forward lean (jump) and the head's left/right turn (looking around).
MIXAMO = os.path.join(rc.REPO, "ArtSource", "Emotes", "Pawn", "Mixamo")


def sample_clip(name):
    """[(hips height / standing height, forward lean deg, head yaw deg (+ = its left))] per clip frame, 1-based."""
    sc = bpy.context.scene
    before = set(bpy.data.objects)
    acts = set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=os.path.join(MIXAMO, name + ".fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == 'ARMATURE')
    f0, f1 = (int(v) for v in arm.animation_data.action.frame_range)

    def world(bone):
        return arm.matrix_world @ arm.pose.bones["mixamorig:" + bone].matrix

    out = []
    for f in range(f0, f1 + 1):
        sc.frame_set(f)
        hips = world("Hips")
        spine = world("Spine2").translation - hips.translation
        rest = (arm.matrix_world @ arm.data.bones["mixamorig:Head"].matrix_local).to_quaternion()
        fw = (world("Head").to_quaternion() @ rest.inverted()) @ Vector((0, -1, 0))
        out.append((hips.translation.z, math.degrees(math.atan2(-spine.y, spine.z)),
                    math.degrees(math.atan2(fw.x, -fw.y))))
    for o in new:
        bpy.data.objects.remove(o, do_unlink=True)
    for a in set(bpy.data.actions) - acts:
        bpy.data.actions.remove(a)
    sc.frame_set(1)
    stand = out[0][0]
    return [(z / stand, lean, yaw) for z, lean, yaw in out]


def clip_at(curve, t, timemap):
    """Value of a sampled clip at emote time t, through a piecewise linear [(emote s, clip frame)] map."""
    f = timemap[0][1]
    for (ta, fa), (tb, fb) in zip(timemap, timemap[1:]):
        if t >= ta:
            f = rc.lerp(fa, fb, min(1.0, (t - ta) / (tb - ta)))
    i = min(max(int(f) - 1, 0), len(curve) - 2)
    u = min(max(f - 1 - i, 0.0), 1.0)
    return tuple(rc.lerp(a, b, u) for a, b in zip(curve[i], curve[i + 1]))


JUMP_MAP = [(0.42, 10), (0.53, 15), (0.60, 20), (0.66, 26), (T_LAND, 36), (0.80, 37), (0.90, 44), (1.04, 50)]
LOOK_MAP = [(4.78, 3), (4.94, 22), (5.10, 34), (5.30, 52), (5.44, 64)]
CLIPS = {}


def body(t):
    # 1: grinds, stretches up and leans back with its belly out, crouches, jumps, slams. 2+: stands tall.
    squash = track(t, [
        (0.0, 0.0), (0.12, 0.07), (0.40, -0.15, 'b'), (0.48, -0.13), (0.57, 0.15), (0.65, -0.12, 'o'),
        (T_LAND - 0.03, -0.06), (T_LAND + 0.03, 0.22, 'o'), (0.92, -0.05), (1.03, 0.02),
        (T_HIPS + 0.12, -0.06, 'b'), (T_POINT - 0.05, -0.05), (T_POINT + 0.20, -0.03), (3.0, -0.05),
        (T_POP - 0.02, -0.04), (T_POP + 0.08, -0.12, 'b'), (T_TOK - 0.02, -0.11), (T_TOK + 0.05, 0.07, 'o'),
        (T_SLIDE0 - 0.05, 0.03), (T_SLIDE0 + 0.08, 0.06), (T_SLIDE1, 0.03), (T_SLIDE1 + 0.18, -0.07, 'b'),
        (T_BACK0, -0.05), (T_BACK1, 0.05), (LENGTH, 0.0)])
    tilt_fwd = track(t, [
        (0.0, 0.0), (0.12, 3.0), (0.40, -15.0, 'b'), (0.52, -11.0), (0.66, -9.0), (T_LAND + 0.03, -3.0),
        (0.94, -1.0), (T_HIPS + 0.12, -7.0, 'b'), (T_POINT, -7.0), (T_POINT + 0.2, -8.0), (3.0, -8.0),
        (3.12, -6.0), (T_POP, -6.0), (T_TOK, -2.0), (T_TOK + 0.18, 9.0, 'b'), (T_SLIDE0 - 0.08, 8.0),
        (T_SLIDE0, 0.0), (T_SLIDE1, 0.0), (T_SLIDE1 + 0.18, -6.0, 'b'), (T_BACK0, -6.0), (LENGTH, 0.0)])
    tilt_side = track(t, [
        (0.0, 0.0), (T_POINT, 0.0), (T_POINT + 0.2, -5.0, 'b'), (3.0, -4.0), (T_TAP[0] - 0.08, 3.5),
        (T_TAP[0], -1.5, 'i'), (T_TAP[0] + 0.12, 0.0), (T_TAP[1] - 0.09, 4.0), (T_TAP[1], -2.0, 'i'),
        (T_TAP[1] + 0.12, 0.0), (T_TOK, 0.0), (T_TOK + 0.18, -9.0, 'b'), (T_SLIDE0 - 0.08, -8.0),
        (T_SLIDE0 + 0.08, 0.0), (T_SLIDE1 - 0.04, 4.0), (T_SLIDE1 + 0.16, -5.0, 'b'),
        (T_SLIDE1 + 0.36, -3.5), (T_BACK0, -3.5), (LENGTH, 0.0)])
    yaw = track(t, [
        (0.0, 0.0), (T_POINT, 0.0), (T_POINT + 0.2, -6.0), (3.0, -6.0), (3.16, 0.0), (T_TOK, 0.0),
        (T_TOK + 0.16, -28.0, 'b'), (T_SLIDE0 - 0.10, -28.0), (T_SLIDE0, 0.0, 'o'), (T_SLIDE1, 0.0),
        # 시치미: looks the other way, up a little, as if nothing happened
        (T_SLIDE1 + 0.22, 20.0, 'b'), (T_BACK0 - 0.05, 20.0), (T_BACK1, 0.0), (LENGTH, 0.0)])
    # stone grinding: tiny shudders (start, walls coming up)
    shake = 0.0
    for a, b, amp in ((0.02, 0.16, 0.008), (T_WALL0, T_WALL1, 0.007)):
        if a < t < b:
            shake += amp * math.sin((t - a) * 2 * math.pi * 14)
    up = 0.0
    # 1: the jump follows Mixamo "Joyful Jump": crouch depth, flight height, the arch back in the air, the landing dip
    wj = rc.ramp(t, 0.42, 0.50) * (1.0 - rc.ramp(t, 0.92, 1.06))
    if wj > 0:
        h, lean, _ = clip_at(CLIPS["jump"], t, JUMP_MAP)
        d = 1.0 - h
        cs = d * 1.25 if d > 0 else -0.11 * min(1.0, -d / 0.2)
        cs += 0.12 * rc.pulse(t, T_LAND - 0.02, 0.05, 0.12)          # heavier than a person: the "쿠웅"
        squash = rc.lerp(squash, cs, wj)
        tilt_fwd = rc.lerp(tilt_fwd, lean * 0.65, wj)
        up = max(0.0, h - 1.0) * 1.1 * wj
    # 5: 시치미 - the head turns of Mixamo "Look Around Nervously" on the whole tower: away, hold, a glance back
    wl = rc.ramp(t, 4.78, 4.86) * (1.0 - rc.ramp(t, 5.40, 5.56))
    if wl > 0:
        yaw = rc.lerp(yaw, clip_at(CLIPS["look"], t, LOOK_MAP)[2] * 0.32, wl)
    up += rc.hop(t, T_CLANG, T_CLANG + 0.12, 0.022)
    up += rc.hop(t, T_POP + 0.01, T_POP + 0.13, 0.03)
    # slide to the hole: pushed like a chess piece, dead stop; later straight back
    x = HIDE_X * (rc.slide(t, T_SLIDE0, T_SLIDE1) - rc.slide(t, T_BACK0, T_BACK1))
    x += shake
    tilt_side += 3.0 * rc.settle(t, T_BACK1, 4.0, 14.0)
    for tap in T_TAP:
        tilt_side += 2.0 * rc.settle(t, tap, 9.0, 11.0)
    squash += 0.035 * rc.settle(t, T_LAND + 0.12, 5.0, 8.0)
    b = rc.Body(x=x, up=up, yaw=yaw, tilt_fwd=tilt_fwd, tilt_side=tilt_side, squash=squash,
                hands={"L": track(t, L_HAND), "R": track(t, R_HAND)})
    return b


# ---------------------------------------------------------------- scene
R = rc.setup(NAME)
CLIPS["jump"] = sample_clip("HopJoyfulJump")
CLIPS["look"] = sample_clip("LookAround_Nervously")
R.bake(body, LENGTH)
R.frame_stage(look_z=0.68, zoom=1.0)
far_view = R.cam_views["far"]
R.frame_stage(look_z=0.68, zoom=1.34)      # the close views have to hold both walls
R.cam_views["far"] = far_view              # the far view stays at the game camera's distance
scene = R.scene
rnd = random.Random(32)
F = R.f
FRAMES = range(1, R.total + 1)

STONE_A = rc.mat("WallStoneA", (0.33, 0.24, 0.155), 0.9)
STONE_B = rc.mat("WallStoneB", (0.245, 0.175, 0.115), 0.9)
STONE_TOP = rc.mat("WallTop", (0.45, 0.34, 0.22), 0.85)
MORTAR = rc.mat("Mortar", (0.12, 0.10, 0.08), 0.95)
LOOSE = rc.mat("LooseBrick", (0.36, 0.26, 0.17), 0.9)
IRON = rc.mat("Iron", (0.055, 0.06, 0.075), 0.35, metallic=0.8)
IRON_EDGE = rc.mat("IronEdge", (0.35, 0.36, 0.40), 0.3, metallic=0.9)
WOOD = rc.mat("Wood", rc.WOOD, 0.8)
FLAG = rc.mat("Flag", (0.03, 0.14, 0.70), 0.8, emission=0.12)
FLAG_MARK = rc.mat("FlagMark", (0.82, 0.82, 0.80), 0.7, emission=0.1)
CRACK = rc.mat("Crack", (0.035, 0.028, 0.022), 1.0)
FIRE = rc.mat("Fire", (1.0, 0.24, 0.015), 0.6, emission=1.7)
FIRE_IN = rc.mat("FireIn", (1.0, 0.62, 0.06), 0.6, emission=2.2)
SPARK = rc.mat("Spark", (1.0, 0.45, 0.03), 0.5, emission=3.5)
HOLE_GLOW = rc.mat("HoleGlow", (1.0, 0.60, 0.10), 0.5, emission=2.6)


def visible_from(obj, t0, t1=None):
    rc.key_show(obj, 1, False)
    rc.key_show(obj, F(t0), True)
    if t1 is not None:
        rc.key_show(obj, F(t1), False)


def empty(name):
    e = bpy.data.objects.new(name, None)
    scene.collection.objects.link(e)
    return e


def light(name, loc, color):
    d = bpy.data.lights.new(name, 'POINT')
    d.color = color
    d.energy = 0.0
    d.shadow_soft_size = 0.05
    o = bpy.data.objects.new(name, d)
    scene.collection.objects.link(o)
    o.location = loc
    return o


def key_energy(lamp, frame, value):
    lamp.data.energy = value
    lamp.data.keyframe_insert("energy", frame=frame)


# ---- 1: dust ring at the slam, crack running left and right
def dust_ring(name, t0, center, r0, r1, dur, alpha=0.8, minor=0.05):
    m = rc.mat(name + "M", rc.DUST, 1.0, emission=0.15, alpha=0.5)
    o = rc.ring(name, 1.0, minor, (center[0], center[1], 0.03), m)
    visible_from(o, t0, t0 + dur)
    for f in range(F(t0), F(t0 + dur) + 1):
        u = (f - F(t0)) / max(1, F(t0 + dur) - F(t0))
        r = rc.lerp(r0, r1, 1 - (1 - u) ** 2)
        rc.key(o, f, scale=(r, r, r * (1.2 - u)))
        rc.key_alpha(m, f, alpha * (1 - u * u))


def puffs(name, t0, points, dur=0.45, size=0.07, rise=0.09, spread=0.12):
    m = rc.mat(name + "M", rc.DUST, 1.0, emission=0.12, alpha=0.5)
    for i, p in enumerate(points):
        o = rc.ball("%s%d" % (name, i), 1.0, p, m)
        d = Vector((rnd.uniform(-1, 1), rnd.uniform(-1.0, 0.2), 0)) * spread
        s = size * rnd.uniform(0.7, 1.25)
        visible_from(o, t0, t0 + dur)
        for f in range(F(t0), F(t0 + dur) + 1):
            u = (f - F(t0)) / max(1, F(t0 + dur) - F(t0))
            g = 1 - (1 - u) ** 2
            r = s * (0.45 + 0.85 * g) * (1 - 0.6 * u * u)
            rc.key(o, f, loc=Vector(p) + d * g + Vector((0, 0, rise * g)), scale=r)
    for f in range(F(t0), F(t0 + dur) + 1):
        u = (f - F(t0)) / max(1, F(t0 + dur) - F(t0))
        rc.key_alpha(m, f, 0.75 * (1 - u))


dust_ring("SlamRing", T_LAND, (0, 0), 0.32, 0.95, 0.48)
puffs("SlamPuff", T_LAND, [(0.40 * math.cos(a), 0.40 * math.sin(a), 0.05)
                           for a in [i * math.pi / 5 for i in range(10)]], size=0.075, spread=0.16)


def crack(side):
    pts = [Vector((0.02 * side, 0.16, 0.006))]
    xs = [0.12, 0.24, 0.36, 0.50, 0.64, 0.78, 0.92, 1.06, 1.18, 1.30]
    for i, x in enumerate(xs):
        y = min(0.16 + 0.11 * (i + 1), WALL_Y - 0.015) + (0.05 if i % 2 else -0.05)
        pts.append(Vector((side * x, y, 0.006)))
    n = len(pts) - 1
    for i in range(n):
        a, b = pts[i], pts[i + 1]
        d = (b - a).normalized()
        nrm = Vector((-d.y, d.x, 0))
        wa = 0.032 * (1 - i / (n + 1.5))
        wb = 0.032 * (1 - (i + 1) / (n + 1.5))
        seg = rc.mesh_from("Crack%d_%d" % (side, i), [a - nrm * wa, b - nrm * wb, b + nrm * wb, a + nrm * wa],
                           [(0, 1, 2, 3)], CRACK)
        t0 = T_LAND + 0.20 * i / n
        visible_from(seg, t0, T_DOWN1 + 0.02)
        if i % 3 == 1:                      # a short side branch
            mid = a.lerp(b, 0.5)
            tip = mid + Vector((side * 0.05, -0.13, 0))
            br = rc.mesh_from("Branch%d_%d" % (side, i), [mid + Vector((-0.014, 0, 0)), tip, mid + Vector((0.014, 0, 0))],
                              [(0, 1, 2)], CRACK)
            visible_from(br, t0 + 0.04, T_DOWN1 + 0.02)


crack(1)
crack(-1)


# ---- 2: the two walls (each rides on an empty so it can rise, shake and sink)
WALL_DEEP = -0.80
loose_brick = None


def brick(name, x0, x1, z0, z1, m, parent=None, y=WALL_Y + 0.045, depth=0.09):
    o = rc.box(name, (x1 - x0 - 0.010, depth, z1 - z0 - 0.010), ((x0 + x1) / 2, y, (z0 + z1) / 2), m)
    bev = o.modifiers.new("Bevel", 'BEVEL')
    bev.width = 0.008
    bev.segments = 1
    if parent:
        o.parent = parent
    return o


def wall(side):
    global loose_brick
    root = empty("WallRoot%d" % side)
    rows = [(0.0, 0.14, [0.30, 0.36, 0.54, 0.72, 0.90, 1.08, 1.22]),
            (0.14, 0.28, [0.30, 0.45, 0.63, 0.81, 0.99, 1.22]),
            (0.28, 0.42, [0.30, 0.34, 0.52, 0.70, 0.88, 1.06, 1.22])]
    for r, (z0, z1, xs) in enumerate(rows):
        for i in range(len(xs) - 1):
            a, b = sorted((side * xs[i], side * xs[i + 1]))
            is_loose = side == -1 and r == 2 and a < HOLE_X < b
            o = brick("Brick%d_%d_%d" % (side, r, i), a, b, z0, z1,
                      LOOSE if is_loose else (STONE_A if (i + r) % 2 else STONE_B),
                      None if is_loose else root)
            if is_loose:
                loose_brick = o
    a, b = sorted((side * 0.31, side * 1.21))
    back = rc.box("WallBack%d" % side, (b - a, 0.03, 0.42), ((a + b) / 2, WALL_Y + 0.095, 0.21), MORTAR)
    back.parent = root
    a, b = sorted((side * 0.29, side * 1.23))
    brick("Coping%d" % side, a, b, 0.418, 0.462, STONE_TOP, root, depth=0.13)
    for i, cx in enumerate((0.37, 0.62, 0.87, 1.14)):
        brick("Merlon%d_%d" % (side, i), side * cx - 0.07, side * cx + 0.07, 0.455, 0.555, STONE_TOP, root,
              depth=0.12)
    # an end post so the far end reads as a castle wall, not a loose slab
    brick("Post%d" % side, side * 1.22 - 0.07, side * 1.22 + 0.07, 0.0, 0.50, STONE_B, root, depth=0.15)
    return root


def wall_z(t):
    """Height offset of both walls: under the floor -> up with a bump past the stop -> down again."""
    if t < T_WALL0:
        return WALL_DEEP
    if t < T_DOWN0:
        u = (t - T_WALL0) / (T_WALL1 - T_WALL0)
        return WALL_DEEP * (1 - back_out(u, 1.0))
    return WALL_DEEP * rc.ramp(t, T_DOWN0 + 0.05, T_DOWN1) - 0.03 * rc.bump(t, T_DOWN0, T_DOWN0 + 0.1)


def wall_shake(t, side):
    s = 0.0
    if T_WALL0 < t < T_WALL1:
        s += 0.010 * math.sin(t * 2 * math.pi * 13 + side)
    if side == -1:
        for k, tap in enumerate(T_TAP):
            s += (0.016 + 0.012 * k) * rc.settle(t, tap, 11.0, 9.0)
    return s


roots = {s: wall(s) for s in (1, -1)}
for f in FRAMES:
    t = R.t(f)
    for s, root in roots.items():
        rc.key(root, f, loc=(wall_shake(t, s), 0, wall_z(t)))
puffs("RiseL", T_WALL0 + 0.04, [(x, WALL_Y - 0.03, 0.03) for x in (0.40, 0.65, 0.90, 1.15)], dur=0.55, size=0.08)
puffs("RiseR", T_WALL0 + 0.04, [(-x, WALL_Y - 0.03, 0.03) for x in (0.40, 0.65, 0.90, 1.15)], dur=0.55, size=0.08)
puffs("SinkPuff", T_DOWN1 - 0.12, [(s * x, WALL_Y - 0.05, 0.02) for s in (1, -1) for x in (0.45, 0.85, 1.15)],
      dur=0.36, size=0.055, spread=0.08)
# pebbles thrown up as the stone breaks through
for i in range(18):
    s = 1 if i % 2 else -1
    p0 = Vector((s * rnd.uniform(0.35, 1.18), WALL_Y - 0.04, 0.02))
    v = Vector((rnd.uniform(-0.3, 0.3), rnd.uniform(-0.7, -0.2), rnd.uniform(0.9, 1.7)))
    o = rc.box("Pebble%d" % i, (0.035, 0.035, 0.03), p0, STONE_B)
    t0 = T_WALL0 + rnd.uniform(0.0, 0.18)
    visible_from(o, t0, t0 + 0.42)
    for f in range(F(t0), F(t0 + 0.42) + 1):
        dt = (f - F(t0)) / rc.FPS
        p = p0 + v * dt + Vector((0, 0, -4.9 * dt * dt))
        p.z = max(p.z, 0.015)
        rc.key(o, f, loc=p, rot=(dt * 9, dt * 7, 0))

# ---- flag on the crown (rides on the rook)
pole = rc.cyl("Pole", 0.017, 0.76, (0, 0, 0), WOOD, verts=10)
knob = rc.ball("Knob", 0.032, (0, 0, 0), FLAG_MARK)
NU, NV = 12, 4
FW, FH = 0.42, 0.27


def flag_mesh(name, u0, u1, v0, v1, yoff, material, nu, nv):
    verts, faces, waves = [], [], []
    for j in range(nv + 1):
        for i in range(nu + 1):
            u = rc.lerp(u0, u1, i / nu)
            v = rc.lerp(v0, v1, j / nv)
            verts.append((u * FW, yoff, (v - 0.5) * FH * (1 - 0.18 * u)))
            waves.append(u)
    for j in range(nv):
        for i in range(nu):
            a = j * (nu + 1) + i
            faces.append((a, a + 1, a + nu + 2, a + nu + 1))
    o = rc.mesh_from(name, verts, faces, material)
    o.shape_key_add(name="Basis")
    for kname, fn in (("S", math.sin), ("C", math.cos)):
        sk = o.shape_key_add(name=kname)
        sk.slider_min, sk.slider_max = -1.0, 1.0
        for i, u in enumerate(waves):
            co = Vector(verts[i])
            co.y += 0.060 * u * fn(u * 7.0)
            co.z += 0.016 * u * fn(u * 7.0 + 1.2)
            sk.data[i].co = co
    return o


cloth = flag_mesh("FlagCloth", 0.0, 1.0, 0.0, 1.0, 0.0, FLAG, NU, NV)
marks = [flag_mesh("FlagStripe", 0.0, 0.985, 0.40, 0.62, -0.006, FLAG_MARK, NU, 1),
         flag_mesh("FlagStripeB", 0.0, 0.985, 0.40, 0.62, 0.006, FLAG_MARK, NU, 1)]
for o in [pole, knob, cloth] + marks:
    visible_from(o, T_FLAG, T_DOWN1 - 0.06)
for f in FRAMES:
    t = R.t(f)
    M = R.body_at(f).matrix()
    if t < T_DOWN0:
        lift = back_out((t - T_FLAG) / 0.17, 2.2)
        open_ = back_out((t - T_FLAG - 0.07) / 0.18, 2.0)
    else:
        open_ = 1.0 - rc.ramp(t, T_DOWN0, T_DOWN0 + 0.18)
        lift = 1.0 - rc.ramp(t, T_DOWN0 + 0.08, T_DOWN1 - 0.06)
    dz = -0.72 * (1.0 - lift)
    rc.key_matrix(pole, f, M @ Matrix.Translation((0, 0, 1.34 + dz)))
    rc.key_matrix(knob, f, M @ Matrix.Translation((0, 0, 1.73 + dz)))
    for o in [cloth] + marks:
        rc.key_matrix(o, f, M @ Matrix.Translation((0.012, 0, 1.56 + dz))
                      @ Matrix.Diagonal((max(open_, 0.03), 1, 1, 1)))
        w = 2 * math.pi * 2.6 * t
        for kname, val in (("S", math.cos(w)), ("C", -math.sin(w))):
            kb = o.data.shape_keys.key_blocks[kname]
            kb.value = val
            kb.keyframe_insert("value", frame=f)

# ---- torches standing on the walls (rise and sink with them, light up after the portcullis)
for s in (1, -1):
    x, y = s * 0.87, WALL_Y + 0.045
    stick = rc.cyl("Torch%d" % s, 0.022, 0.15, (x, y, 0.625), WOOD, verts=10)
    cup = rc.cyl("Cup%d" % s, 0.028, 0.05, (x, y, 0.71), IRON, verts=12, cone_top=0.045)
    stick.parent = cup.parent = roots[s]
    flame = empty("Flame%d" % s)
    flame.parent = roots[s]
    outer = rc.cyl("FlameOut%d" % s, 0.052, 0.15, (0, 0, 0.075), FIRE, verts=12, cone_top=0.002)
    base = rc.ball("FlameBase%d" % s, 0.052, (0, 0, 0.012), FIRE)
    inner = rc.cyl("FlameIn%d" % s, 0.028, 0.09, (0, -0.035, 0.045), FIRE_IN, verts=10, cone_top=0.002)
    lamp = light("TorchLamp%d" % s, (0, -0.07, 0.07), (1.0, 0.55, 0.18))
    lamp.parent = flame
    for o in (outer, base, inner):
        o.parent = flame
        visible_from(o, T_TORCH, T_DOWN0 + 0.08)
    for f in FRAMES:
        t = R.t(f)
        lit = back_out((t - T_TORCH) / 0.20, 3.0) if t >= T_TORCH else 0.0
        lit *= 1.0 - rc.ramp(t, T_DOWN0 - 0.04, T_DOWN0 + 0.08)
        fl = 1.0 + 0.16 * math.sin(t * 29 + s * 2) + 0.10 * math.sin(t * 47 + s)
        rc.key(flame, f, loc=(x, y, 0.725), rot=(0.10 * math.sin(t * 17 + s), 0.12 * math.sin(t * 23), 0),
               scale=(lit, lit, lit * fl))
        key_energy(lamp, f, 4.0 * lit * fl)

# ---- 3: the portcullis
gate = empty("Gate")
parts = []
for i in range(7):
    x = -0.39 + 0.13 * i
    parts.append(rc.box("Bar%d" % i, (0.036, 0.036, 0.44), (x, 0, 0.275), IRON))
    parts.append(rc.cyl("Tip%d" % i, 0.030, 0.09, (x, 0, 0.012), IRON_EDGE, verts=4, cone_top=0.032))
    parts.append(rc.cyl("Spike%d" % i, 0.002, 0.07, (x, 0, -0.065), IRON_EDGE, verts=4, cone_top=0.028))
    parts.append(rc.ball("Stud%d" % i, 0.026, (x, 0, 0.505), IRON_EDGE))
for k, z in enumerate((0.17, 0.43)):
    parts.append(rc.box("Rail%d" % k, (0.86, 0.050, 0.045), (0, 0, z), IRON))
    for i in range(7):
        parts.append(rc.ball("Rivet%d_%d" % (k, i), 0.012, (-0.39 + 0.13 * i, -0.030, z), IRON_EDGE))
for o in parts:
    o.parent = gate
    visible_from(o, T_DROP, T_DOWN1 + 0.02)
for f in FRAMES:
    t = R.t(f)
    if t < T_CLANG:
        u = rc.ramp(t, T_DROP, T_CLANG) if t < T_DROP else (t - T_DROP) / (T_CLANG - T_DROP)
        u = min(max(u, 0.0), 1.0)
        z = 2.1 * (1 - u * u)
    else:
        z = rc.hop(t, T_CLANG + 0.02, T_CLANG + 0.12, 0.035)
    z += -0.70 * rc.ramp(t, T_DOWN0 + 0.04, T_DOWN1)
    rc.key(gate, f, loc=(0, GATE_Y, z), rot=(0.10 * rc.settle(t, T_CLANG, 11.0, 10.0),
                                             0.035 * rc.settle(t, T_CLANG, 13.0, 9.0), 0))


def sparks(name, t0, origins, count, speed=1.0):
    for i in range(count):
        p0 = Vector(origins[i % len(origins)])
        v = Vector((rnd.uniform(-1.1, 1.1), rnd.uniform(-1.1, 0.2), rnd.uniform(0.7, 2.0))) * speed
        o = rc.box("%s%d" % (name, i), (0.014, 0.014, 0.075), p0, SPARK)
        dur = rnd.uniform(0.22, 0.38)
        visible_from(o, t0, t0 + dur)
        for f in range(F(t0), F(t0 + dur) + 1):
            dt = (f - F(t0)) / rc.FPS
            vel = v + Vector((0, 0, -9.8 * dt))
            p = p0 + v * dt + Vector((0, 0, -4.9 * dt * dt))
            p.z = max(p.z, 0.01)
            rot = Vector((0, 0, 1)).rotation_difference(vel.normalized()).to_euler()
            rc.key(o, f, loc=p, rot=tuple(rot), scale=max(0.05, 1 - (dt / dur) ** 2))


sparks("GateSpark", T_CLANG, [(-0.39 + 0.13 * i, GATE_Y, 0.03) for i in range(7)], 34)
puffs("GatePuff", T_CLANG, [(x, GATE_Y - 0.02, 0.02) for x in (-0.40, -0.14, 0.14, 0.40)], dur=0.35, size=0.05)
flash = light("ClangFlash", (0, GATE_Y - 0.1, 0.08), (1.0, 0.8, 0.4))
key_energy(flash, 1, 0.0)
key_energy(flash, F(T_CLANG) - 1, 0.0)
key_energy(flash, F(T_CLANG), 9.0)
key_energy(flash, F(T_CLANG) + 6, 0.0)
for s in (1, -1):        # a little burst as each torch catches
    sparks("TorchSpark%d" % s, T_TORCH, [(s * 0.87, WALL_Y + 0.03, 0.75)], 7, 0.6)


# ---- 4: the knocks (a small burst where the hand hits), the brick, the light in the hole
def knock_mark(t0, size):
    m = rc.mat("Knock%dM" % F(t0), (1.0, 0.92, 0.6), 0.6, emission=3.0)
    centre = Vector((-0.40, -0.13, 0.52))
    for i in range(5):
        a = math.radians(95 + 42 * i)
        d = Vector((math.cos(a), 0, math.sin(a)))
        o = rc.box("Knock%d_%d" % (F(t0), i), (0.013, 0.013, 0.07), centre, m)
        visible_from(o, t0, t0 + 0.17)
        for f in range(F(t0), F(t0 + 0.17) + 1):
            u = (f - F(t0)) / max(1, F(t0 + 0.17) - F(t0))
            rc.key(o, f, loc=centre + d * size * (0.10 + 0.08 * u),
                   rot=tuple(Vector((0, 0, 1)).rotation_difference(d).to_euler()), scale=1 - 0.6 * u)


knock_mark(T_TAP[0], 0.9)
knock_mark(T_TAP[1], 1.15)

# the brick: in the wall, nudged out by the knocks, pops, tumbles, "tok" on the floor, small bounce
B0 = Vector((HOLE_X, WALL_Y + 0.045, HOLE_Z + 0.001))
LAND = Vector((-0.83, -0.03, 0.068))


def brick_state(t):
    sink = -0.22 * rc.ramp(t, T_DOWN0 + 0.05, T_DOWN1)
    if t < T_POP:
        out = 0.022 * rc.ramp(t, T_TAP[1], T_TAP[1] + 0.06) + 0.035 * rc.ramp(t, T_POP - 0.10, T_POP - 0.04)
        return B0 + Vector((wall_shake(t, -1), -out, wall_z(t))), (0, 0, 0)
    out_pos = B0 + Vector((0, -0.16, 0.035))
    if t < T_POP + 0.07:                                  # shoots out of the wall
        u = (t - T_POP) / 0.07
        return (B0 + Vector((0, -0.057, 0))).lerp(out_pos, u), (0.2 * u, 0, 0)
    if t < T_TOK:                                         # falls, turning
        u = (t - T_POP - 0.07) / (T_TOK - T_POP - 0.07)
        p = out_pos.lerp(LAND, u)
        p.z = rc.lerp(out_pos.z, LAND.z, u * u)
        return p, (0.2 + u * 2.9, 0, u * 0.5)
    p = LAND.copy()
    p.z += rc.hop(t, T_TOK, T_TOK + 0.13, 0.075) + rc.hop(t, T_TOK + 0.13, T_TOK + 0.20, 0.018)
    p.x -= 0.03 * rc.ramp(t, T_TOK, T_TOK + 0.2)
    p.z += sink
    return p, (math.pi, 0, 0.5 + 0.25 * rc.ramp(t, T_TOK, T_TOK + 0.2))


for f in FRAMES:
    p, rot = brick_state(R.t(f))
    rc.key(loose_brick, f, loc=p, rot=rot)
visible_from(loose_brick, T_WALL0, T_DOWN1 + 0.02)
puffs("PopPuff", T_POP, [(HOLE_X + dx, WALL_Y - 0.02, HOLE_Z) for dx in (-0.07, 0.07)], dur=0.30, size=0.04,
      rise=0.02, spread=0.08)
puffs("TokPuff", T_TOK, [(LAND.x + dx, LAND.y + dy, 0.02) for dx, dy in ((-0.11, 0), (0.11, 0), (0, -0.09))],
      dur=0.35, size=0.045, rise=0.04, spread=0.07)

glow = rc.box("HoleLight", (0.17, 0.006, 0.132), (HOLE_X, WALL_Y + 0.070, HOLE_Z), HOLE_GLOW)
glow.parent = roots[-1]
visible_from(glow, T_POP, T_DOWN0 + 0.10)
beam_m = rc.mat("BeamM", (1.0, 0.66, 0.12), 1.0, emission=1.3, alpha=0.2)
hx0, hx1, hz0, hz1 = HOLE_X - 0.08, HOLE_X + 0.08, HOLE_Z - 0.06, HOLE_Z + 0.06
y0, y1 = WALL_Y - 0.002, -0.22
beam_v = [(hx0, y0, hz0), (hx1, y0, hz0), (hx1, y0, hz1), (hx0, y0, hz1),
          (HOLE_X - 0.36, y1, 0.012), (HOLE_X + 0.06, y1, 0.012), (HOLE_X + 0.02, y1, 0.17),
          (HOLE_X - 0.31, y1, 0.17)]
beam = rc.mesh_from("Beam", beam_v, [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], beam_m)
visible_from(beam, T_POP + 0.04, T_SLIDE1 - 0.06)
# little star of rays around the hole: the part that reads from far
ray_m = rc.mat("RayM", (1.0, 0.62, 0.08), 1.0, emission=1.8, alpha=0.75)
rays = empty("Rays")
rays.location = (HOLE_X, WALL_Y - 0.012, HOLE_Z)
for i, a in enumerate((25, 70, 115, 160, 205, 335)):
    a = math.radians(a)
    d = Vector((math.cos(a), 0, math.sin(a)))
    n = Vector((-d.z, 0, d.x))
    r = rc.mesh_from("Ray%d" % i, [d * 0.10 - n * 0.008, d * 0.25 - n * 0.026, d * 0.25 + n * 0.026,
                                   d * 0.10 + n * 0.008], [(0, 1, 2, 3)], ray_m)
    r.parent = rays
    visible_from(r, T_POP + 0.02, T_SLIDE1 - 0.08)
hole_lamp = light("HoleLamp", (HOLE_X, WALL_Y - 0.06, HOLE_Z), (1.0, 0.7, 0.25))
for f in FRAMES:
    t = R.t(f)
    on = 1.0 if T_POP <= t < T_DOWN0 + 0.10 else 0.0
    covered = rc.ramp(t, T_SLIDE0 + 0.14, T_SLIDE1 - 0.04)
    flick = 1.0 + 0.18 * math.sin(t * 21)
    rc.key_alpha(beam_m, f, 0.14 * on * flick * (1 - covered))
    s = back_out((t - T_POP) / 0.16, 2.5) if t >= T_POP else 0.0
    rc.key(rays, f, scale=max(0.01, s * (1 - covered) * (0.92 + 0.08 * math.sin(t * 26))))
    key_energy(hole_lamp, f, 3.0 * on * flick * (1 - 0.85 * covered))
    rc.key_glow(HOLE_GLOW, f, 2.6 * (1 - 0.75 * covered))

# no "!" over the crown (not in the script): the freeze and the turn toward the hole carry the "멈칫"

R.finish(stills=[0.0, 0.40, 0.66, 0.78, 0.94, 1.18, 1.36, 1.68,
                 2.04, 2.14, 2.34, 2.49, 2.76, 3.14, 3.22, 3.43,
                 3.52, 3.84, 3.94, 4.06, 4.28, 4.56, 4.80, 5.04,
                 5.24, 5.40, 5.60, 5.90])
