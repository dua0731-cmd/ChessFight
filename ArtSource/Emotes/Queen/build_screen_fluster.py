# Queen panic (paid) "잠시 실례" - Blender preview of Docs/Project/EMOTE_SCRIPTS_QUEEN.md section 3.4.
#
# She startles, snaps her feather fan open in front of her face and peeks left and right, but that is not enough: a
# finger snap, a three-panel folding screen unfolds from the floor, she ducks behind it while powder, a ribbon, a comb
# and a mirror pop up over the top. The screen folds away on a perfect queen with a rose under a spotlight - with the
# powder puff still sitting on her crown. She glances up, taps it off with her fan and clears her throat.
#
# Run: blender -b --factory-startup --python build_screen_fluster.py -- <stills|video|blend> [out_dir] [views]
#
# Everything but the queen is a simple stand-in so the user can judge the staging; nothing goes into the game.
# The fan (make_fan / key_fan / fan_matrix) is a copy of the one in build_fan_taunt.py, so both emotes show the same fan.

import math, os, random, sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import queen_common as rc
import bpy
from mathutils import Matrix, Vector

NAME = "queen_screen_fluster"
LENGTH = 5.98
FPS = rc.FPS
rnd = random.Random(7)

# ---------------------------------------------------------------- beat times (seconds of emote time)
T_JUMP = 0.12                   # 1: startle - stretch, both hands up, "!" and blush
T_FAN = 0.52                    # 2: the fan appears ...
T_OPEN0, T_OPEN1 = 0.56, 0.68   # ... and is open in front of her face ("chak")
T_SNAP = 1.50                   # the free hand snaps
T_SCREEN = 1.56                 # 3: the screen starts to unfold
T_HIDE = 1.94                   # screen fully up: the queen is switched off behind it
T_FOLD = 3.66                   # 4: the screen folds away
T_GONE = 3.90
T_LIGHT = 3.84                  # spotlight "tak"
T_SPARK1 = 4.50                 # sparkles stop
T_LOOK = 4.56                   # 5: glances up
T_TOSS = 5.02                   # the fan leaves the hand
T_HIT = 5.17                    # its tip taps the puff ("pok")
T_CATCH = 5.36
T_AHEM = 5.42
T_LIGHT_OFF = 5.66
T_PROPS_OFF = 5.80              # rose and fan go

LAMP_Z = 2.45
TAG_Z = 2.20                    # name tag stand-in

# ---------------------------------------------------------------- hands (queen-local: out, fwd, up)
REST = (0.247, -0.013, 0.803)
UP = (0.258, 0.045, 0.928)          # flung up
COVER = (0.105, 0.165, 0.888)       # fan hand under the face
UNDER = (0.088, 0.186, 0.800)       # other hand under the fan's knob
SNAP_UP = (0.262, 0.030, 0.925)
TUCK = (0.200, 0.100, 0.800)        # behind the screen
ROSE_HAND = (0.232, 0.095, 0.895)
POSE_FAN = (0.268, 0.020, 0.800)
AHEM = (0.140, 0.150, 0.862)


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


# ---------------------------------------------------------------- the fan (copied from build_fan_taunt.py)
FAN_LEN = 0.348
FAN_SPREAD = 136.0
FAN_BLADES = 9


def make_fan(name="Fan", length=FAN_LEN, spread=FAN_SPREAD, blades=FAN_BLADES):
    """Feather fan held in one hand. The origin is the grip (the hand centre); it opens in its local XZ plane, the
    blades point up +Z and its front looks -Y. Returns a dict {root, parts, blades, spread}. Drive it with
    key_fan(fan, frame, matrix, open, visible): open 0 (folded) .. 1 (spread)."""
    def m(n, color, rough, emission):
        return rc.mat(name + n, color, rough, emission=emission)
    white = m("Feather", rc.FEATHER, 0.85, 0.08)
    pink = m("Tip", (0.85, 0.07, 0.22), 0.8, 0.12)
    gold = rc.mat(name + "Rib", (0.62, 0.32, 0.02), 0.4, emission=0.04, metallic=0.35)
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    parts, pivots = [], []

    def quad(n, pts, mat_, parent, y):
        o = rc.mesh_from(n, [(x, y, z) for x, z in pts], [tuple(range(len(pts)))], mat_)
        o.parent = parent
        parts.append(o)
        return o

    L = length
    for i in range(blades):
        piv = bpy.data.objects.new("%sBlade%d" % (name, i), None)
        bpy.context.scene.collection.objects.link(piv)
        piv.parent = root
        piv.location = (0, -0.0022 * i, 0)
        pivots.append(piv)
        # a feather: narrow at the grip, wide and soft at the end, slightly ragged edge
        body = [(-0.008, 0.07), (-0.026, 0.34 * L), (-0.038, 0.48 * L), (-0.036, 0.53 * L), (-0.051, 0.68 * L),
                (0.051, 0.68 * L), (0.036, 0.53 * L), (0.038, 0.48 * L), (0.026, 0.34 * L), (0.008, 0.07)]
        tip = [(-0.051, 0.68 * L), (-0.047, 0.74 * L), (-0.055, 0.83 * L), (-0.040, 0.94 * L), (-0.016, 0.99 * L),
               (0.0, L), (0.016, 0.99 * L), (0.040, 0.94 * L), (0.055, 0.83 * L), (0.047, 0.74 * L),
               (0.051, 0.68 * L)]
        quad("%sF%d" % (name, i), body, white, piv, 0.0)
        quad("%sT%d" % (name, i), tip, pink, piv, 0.0)
        quad("%sR%d" % (name, i), [(-0.007, 0.0), (-0.0035, 0.80 * L), (0.0035, 0.80 * L), (0.007, 0.0)],
             gold, piv, -0.0011)
    for n_, piv, side in (("A", pivots[0], -1), ("B", pivots[-1], 1)):      # outer guard sticks: the folded fan reads
        quad(name + "Guard" + n_, [(-0.012, 0.0), (-0.017, 0.84 * L), (0.0, 0.90 * L), (0.017, 0.84 * L),
                                   (0.012, 0.0)], gold, piv, -0.0016 if side > 0 else 0.0215)
    grip = rc.cyl(name + "Grip", 0.016, 0.11, (0, 0, -0.035), gold, verts=10)
    knob = rc.ball(name + "Knob", 0.024, (0, 0, -0.095), gold)
    pin = rc.ball(name + "Pin", 0.020, (0, -0.012, 0.012), gold)
    for o in (grip, knob, pin):
        o.parent = root
        parts.append(o)
    return {"root": root, "parts": parts, "blades": pivots, "spread": spread}


def key_fan(fan, frame, matrix, open_, visible=True):
    """Keys the fan at a frame: matrix = world matrix of the grip, open_ 0..1 (a little over 1 for a snap overshoot)."""
    rc.key_matrix(fan["root"], frame, matrix)
    n = len(fan["blades"])
    for i, p in enumerate(fan["blades"]):
        a = (i / (n - 1) - 0.5) * math.radians(fan["spread"]) * open_
        thin = rc.lerp(0.62, 1.0, min(max(open_, 0.0), 1.0))
        rc.key(p, frame, rot=(0, a, 0), scale=(thin, 1, 1))
    for o in fan["parts"]:
        rc.key_show(o, frame, visible)


def fan_matrix(grip, direction, front):
    """World matrix of a fan held at `grip`, blades toward `direction`, its front looking toward `front`."""
    z = Vector(direction).normalized()
    f = Vector(front)
    f = f - z * f.dot(z)
    if f.length < 1e-4:
        f = Vector((0, 0, 1)) - z * z.z
    y = -f.normalized()
    x = y.cross(z).normalized()
    M = Matrix((x, y, z)).transposed().to_4x4()
    M.translation = grip
    return M


# ---------------------------------------------------------------- the body
CLIPS = {}


def try_clip(name):
    try:
        CLIPS[name] = rc.Clip(name)
    except FileNotFoundError:
        print("NOTE: Mixamo piece not found, keyed by hand:", name)


def clear_up(h):
    """A raised hand goes up AND out: keeps it clear of the collar."""
    o, f, u = h
    u = min(u, 0.928)
    need = rc.lerp(0.13, 0.255, rc.ramp(u, 0.84, 0.92))
    return (max(o, need), f, u)


def in_reach(h):
    v = Vector(h) - Vector(rc.SHOULDER)
    longest = 0.147 * 1.345
    return h if v.length <= longest else tuple(Vector(rc.SHOULDER) + v * (longest / v.length))


# her left hand: the free hand (snap), later holds the rose
L_HAND = [
    (0.0, REST), (0.09, (0.240, 0.050, 0.750), 'o'), (0.22, UP, 'b'), (0.44, UP),
    (0.66, UNDER), (1.28, UNDER),
    (1.37, (0.235, 0.110, 0.770), 'o'), (1.47, (0.250, 0.070, 0.905)),
    (1.54, (0.266, 0.010, 0.930), 'o'), (1.70, SNAP_UP), (1.96, TUCK),
    (3.20, TUCK), (3.62, ROSE_HAND), (T_PROPS_OFF, ROSE_HAND), (5.96, REST)]

# her right hand: the fan
R_HAND = [
    (0.0, REST), (0.09, (0.240, 0.050, 0.750), 'o'), (0.22, UP, 'b'), (0.44, UP),
    (T_FAN, (0.240, 0.080, 0.870)), (T_OPEN1 + 0.02, COVER, 'b'), (1.56, COVER), (1.96, TUCK),
    (3.20, TUCK), (3.62, POSE_FAN), (4.90, POSE_FAN),
    # the bat: down a little, flick up, catch, come in front for the "ahem"
    (4.99, (0.262, 0.040, 0.765), 'o'), (5.07, (0.258, 0.045, 0.930), 'o'), (5.28, (0.258, 0.045, 0.925)),
    (T_CATCH, (0.255, 0.050, 0.880)), (5.48, AHEM), (5.68, AHEM), (T_PROPS_OFF + 0.02, (0.240, 0.060, 0.830)),
    (5.96, REST)]


def tremble(t):
    """-1..1: the shiver of the fan while she hides behind it ("pareureu")."""
    w = rc.ramp(t, T_OPEN1, T_OPEN1 + 0.08) * (1.0 - rc.ramp(t, 1.42, 1.54))
    return w * math.sin(t * 2 * math.pi * 11.0)


def hands_at(t):
    left = track(t, L_HAND)
    right = track(t, R_HAND)

    def blend(h, src, w):
        return tuple(rc.lerp(a, b, w) for a, b in zip(h, src))

    # 1: the arms are flung up like Mixamo "Jumping Jacks" startle (frames 1 - 5 of it hold the hands high)
    c = CLIPS.get("StartleJump_JumpingJacks")
    if c:
        w = 0.5 * rc.ramp(t, 0.16, 0.24) * (1.0 - rc.ramp(t, 0.40, 0.50))
        if w > 0:
            src = c.hands(rc.span(4, 6, (t - 0.18) / 0.28))
            left = blend(left, clear_up(src["L"]), w)
            right = blend(right, clear_up(src["R"]), w)
    # 2: the snapping hand is raised like Mixamo "1H Cast Spell" (its right arm mirrored onto her left)
    c = CLIPS.get("RaiseHand_Cast1H")
    if c:
        w = rc.ramp(t, 1.34, 1.40) * (1.0 - rc.ramp(t, 1.46, 1.52))
        if w > 0:
            src = c.hands(rc.span(13, 23, (t - 1.34) / 0.18))["R"]
            left = blend(left, clear_up(src), w)
    # 5: the flick follows the arm of Mixamo "Throw" (its right arm, frames 15 - 25: back, then up and over)
    c = CLIPS.get("Throw_Object")
    if c:
        w = 0.6 * rc.ramp(t, 4.94, 5.02) * (1.0 - rc.ramp(t, 5.12, 5.24))
        if w > 0:
            src = c.hands(rc.span(15, 25, (t - 4.94) / 0.28))["R"]
            right = blend(right, clear_up(src), w)
    tr = tremble(t)
    right = (right[0] + 0.006 * tr, right[1], right[2] + 0.004 * tr)
    return in_reach(left), in_reach(right)


def body(t):
    squash = track(t, [
        (0.0, 0.0), (0.10, 0.075, 'o'), (0.22, -0.125, 'b'), (0.44, -0.100), (0.62, 0.025), (0.78, 0.0),
        (1.36, 0.0), (1.46, 0.03), (1.55, -0.04, 'b'), (1.66, -0.02),
        # 3: down behind the screen
        (1.72, -0.05), (1.92, 0.13, 'i'), (3.30, 0.13),
        # 4: comes up tall and perfect
        (3.66, -0.045, 'b'), (4.50, -0.035), (4.66, -0.050), (4.98, -0.02), (5.06, -0.050, 'o'), (5.22, -0.01),
        (5.46, 0.0), (5.52, 0.030), (5.60, -0.008), (5.66, 0.024), (5.76, -0.012), (5.96, 0.0)])
    c = CLIPS.get("StartleJump_JumpingJacks")
    up = 0.0
    if c and 0.10 < t < 0.44:                           # the hop's curve: Mixamo hips, frames 1 - 17
        b0, b1 = c.bounce(1), c.bounce(17)
        u = (t - 0.10) / 0.34
        v = c.bounce(rc.span(1, 17, u)) - rc.lerp(b0, b1, u)
        peak = max(c.bounce(f) - rc.lerp(b0, b1, (f - 1) / 16.0) for f in range(1, 18))
        up = 0.085 * max(0.0, v) / max(peak, 1e-4)
    # lean (degrees, + = toward her face)
    tilt_fwd = track(t, [
        (0.0, 0.0), (0.10, 3.0, 'o'), (0.22, -7.0, 'b'), (0.46, -6.0), (0.66, 2.0, 'b'), (1.30, 2.0),
        (1.50, -2.0, 'b'), (1.70, -1.0), (1.92, 4.0), (3.40, 0.0), (3.70, -2.0, 'b'), (T_LOOK, -2.0),
        # 5: leans the whole body back to look up at the puff, then pretends nothing happened
        (4.84, -8.0, 'b'), (5.00, -8.0), (T_HIT, -5.0), (5.30, 1.0), (5.44, -3.5, 'b'), (5.70, -3.0), (5.95, 0.0)])
    # the peek: turns the whole body left, then right (her face is painted)
    yaw = track(t, [
        (0.0, 0.0), (0.76, 0.0), (0.92, 30.0, 'b'), (1.04, 29.0), (1.20, -30.0, 'b'), (1.30, -29.0),
        (1.46, 0.0, 'b'), (T_LOOK, 0.0), (4.84, -7.0), (5.00, -7.0), (5.30, 0.0)])
    tilt_side = track(t, [
        (0.0, 0.0), (0.76, 0.0), (0.92, 2.5), (1.20, -2.5), (1.46, 0.0), (3.70, 0.0), (3.86, -2.5, 'b'),
        (T_LOOK, -2.5), (4.84, 2.0), (5.44, 0.0)])
    tilt_fwd += 1.5 * rc.settle(t, T_FOLD + 0.10, 5.0, 10.0) + 0.6 * tremble(t)
    tilt_side += 1.2 * rc.settle(t, T_HIT, 5.0, 10.0)
    x = 0.004 * tremble(t)
    lean = math.hypot(tilt_fwd, tilt_side)
    reach = rc.FOOT_R * min(lean / 2.0, 1.0) / lean if lean > 1e-6 else 0.0
    pivot = (tilt_side * reach, tilt_fwd * reach)
    left, right = hands_at(t)
    return rc.Body(x=x, up=up, yaw=yaw, tilt_fwd=tilt_fwd, tilt_side=tilt_side, pivot=pivot, squash=squash,
                   hands={"L": left, "R": right})


# ---------------------------------------------------------------- scene
R = rc.setup(NAME, floor_ring=False)
for clip_name in ("StartleJump_JumpingJacks", "RaiseHand_Cast1H", "Throw_Object"):
    try_clip(clip_name)
R.bake(body, LENGTH)
scene = R.scene
F = R.f
FRAMES = range(1, R.total + 1)

# cameras: the close view has to hold the floor, the name tag and the lamp overhead
R.frame_stage(look_z=1.12)
far_view = R.cam_views["far"]
centre = Vector((0.0, -0.12, 1.15))
R.target.location = centre
H = rc.HEIGHT
R.cam_views["front34"] = centre + Vector((-H * 1.15, -H * 2.70, H * 0.50)) * 0.92
R.cam_views["far"] = far_view
R.cam.location = R.cam_views["front34"]
CAM = R.cam_views["front34"]
VIEW_DIR = (CAM - centre).normalized()                      # from the stage toward the close camera
CAM_RIGHT = Vector((0, 0, 1)).cross(VIEW_DIR).normalized()
CAM_UP = VIEW_DIR.cross(CAM_RIGHT).normalized()
FLAT_DIR = Vector((VIEW_DIR.x, VIEW_DIR.y, 0)).normalized()  # the same, along the floor
SIDE = Vector((CAM_RIGHT.x, CAM_RIGHT.y, 0)).normalized()    # screen right, along the floor


def facing_camera(p, roll=0.0, scale=1.0):
    """Matrix of a flat thing drawn in its local XZ plane, turned to the close camera."""
    M = Matrix((CAM_RIGHT, -VIEW_DIR, CAM_UP)).transposed().to_4x4()
    M = M @ Matrix.Rotation(roll, 4, 'Y') @ Matrix.Diagonal((scale, scale, scale, 1.0))
    M.translation = p
    return M


def V(x, fwd, up):
    return Vector((x, -fwd, up))


def hand_world(frame, side):
    b = R.body_at(frame)
    sx = 1.0 if side == "L" else -1.0
    o, f, u = b.hands.get(side, REST)
    return b.matrix() @ Vector((sx * o, -f, u))


def show_between(objs, t0, t1):
    for o in objs:
        rc.key_show(o, 1, False)
        rc.key_show(o, F(t0), True)
        rc.key_show(o, F(t1), False)


def frames(a, b):
    return range(F(a), F(b) + 1)


def empty(name):
    o = bpy.data.objects.new(name, None)
    scene.collection.objects.link(o)
    return o


# the queen is switched off while the screen fully covers her (she is never seen to vanish: the screen is in front)
R.key_queen_visible(1, True)
R.key_queen_visible(F(T_HIDE), False)
R.key_queen_visible(F(T_FOLD), True)


# ---------------------------------------------------------------- flat bits: sparkles, rays, sweat
def flat(name, pts, material):
    return rc.mesh_from(name, [(x, 0, z) for x, z in pts], [tuple(range(len(pts)))], material)


def star(name, r, material, thin=0.16):
    pts = []
    for i in range(8):
        a = math.pi / 4 * i
        k = (r if i % 4 == 0 else r * 0.80) if i % 2 == 0 else r * thin
        pts.append((k * math.sin(a), k * math.cos(a)))
    return flat(name, pts, material)


GLINT = rc.mat("Glint", (1.0, 0.55, 0.02), 0.6, emission=2.0)
GLINT_IN = rc.mat("GlintIn", (1.0, 0.96, 0.75), 0.6, emission=3.0)


def glint(name, t0, dur, place, size):
    """A four-point star that pops, turns and goes out. place(frame) -> world position."""
    a = star(name, size, GLINT)
    b = star(name + "In", size * 0.52, GLINT_IN)
    show_between([a, b], t0, t0 + dur)
    for f in frames(t0, t0 + dur):
        u = (f - F(t0)) / max(1, F(t0 + dur) - F(t0))
        s = max(0.05, back_out(u / 0.25, 2.5) * (1.0 - rc.ramp(u, 0.65, 1.0)))
        p = place(f)
        roll_a = 0.9 * u - 0.25
        rc.key_matrix(a, f, facing_camera(p, roll_a, s))
        rc.key_matrix(b, f, facing_camera(p + VIEW_DIR * 0.004, roll_a, s))


def rays(name, t0, dur, place, angles, r0, r1, length, width, material):
    """Short lines bursting out from a point (the snap, a hit)."""
    for i, deg in enumerate(angles):
        a = math.radians(deg)
        o = flat("%s%d" % (name, i), [(-width * 0.4, 0), (width * 0.4, 0), (width, length), (-width, length)], material)
        show_between([o], t0, t0 + dur)
        for f in frames(t0, t0 + dur):
            u = (f - F(t0)) / max(1, F(t0 + dur) - F(t0))
            g = rc.lerp(r0, r1, 1 - (1 - u) ** 2)
            p = place(f) + (CAM_RIGHT * math.sin(a) + CAM_UP * math.cos(a)) * g + VIEW_DIR * 0.02
            rc.key_matrix(o, f, facing_camera(p, a, max(0.1, 1.0 - 0.75 * u * u)))


SNAP_M = rc.mat("SnapRay", (1.0, 0.50, 0.02), 0.6, emission=2.2)
RED_M = rc.mat("RedRay", (0.95, 0.02, 0.04), 0.6, emission=1.1)


# ---------------------------------------------------------------- 1: the exclamation mark and the blush
EXCL = rc.mat("Excl", (1.0, 0.05, 0.02), 0.5, emission=1.1)
EXCL_RIM = rc.mat("ExclRim", (0.12, 0.0, 0.0), 0.8)


def excl_shape(name, grow, material):
    bar = flat(name + "Bar", [(-0.030 - grow, 0.085 - grow), (0.030 + grow, 0.085 - grow), (0.062 + grow, 0.285 + grow),
                              (0.030, 0.310 + grow), (-0.030, 0.310 + grow), (-0.062 - grow, 0.285 + grow)], material)
    dot = flat(name + "Dot", [((0.038 + grow) * math.sin(i * math.pi / 8), (0.038 + grow) * math.cos(i * math.pi / 8))
                              for i in range(16)], material)
    return [bar, dot]


excl = excl_shape("Excl", 0.0, EXCL)
excl_rim = excl_shape("ExclEdge", 0.018, EXCL_RIM)
T_EX0, T_EX1 = T_JUMP + 0.02, 0.86
show_between(excl + excl_rim, T_EX0, T_EX1)
for f in frames(T_EX0, T_EX1):
    t = R.t(f)
    s = track(t, [(T_EX0, 0.2), (T_EX0 + 0.09, 1.22, 'o'), (T_EX0 + 0.18, 1.0), (T_EX1 - 0.09, 1.0),
                  (T_EX1, 0.05, 'i')])
    p = Vector((0, 0, 1.74 + 0.045 * rc.settle(t, T_EX0 + 0.09, 5, 8) + 0.5 * max(0.0, R.body_at(f).up)))
    for o in excl:
        rc.key_matrix(o, f, facing_camera(p + VIEW_DIR * 0.006, 0.0, s))
    for o in excl_rim:
        rc.key_matrix(o, f, facing_camera(p, 0.0, s))
rays("Startle", T_JUMP + 0.02, 0.26, lambda f: Vector((0, 0, 1.40)),
     (-112, -82, -56, 56, 82, 112), 0.34, 0.47, 0.11, 0.016, RED_M)


def surface(x, z, lift=0.006):
    """Point on the face side of the standing queen (rest pose), pushed out by `lift`."""
    inv = R.mesh.matrix_world.inverted()
    ok, loc, nrm, _ = R.mesh.ray_cast(inv @ Vector((x, -1.0, z)), inv.to_3x3() @ Vector((0, 1, 0)))
    if not ok:
        return Vector((x, -rc.body_radius(z) - lift, z))
    return R.mesh.matrix_world @ loc + Vector((0, -lift, 0))


scene.frame_set(1)
BLUSH = rc.mat("BlushM", (1.0, 0.06, 0.14), 0.8, emission=0.9, alpha=0.80)
blush = []
for sx in (1, -1):
    pts = []
    for i in range(18):
        a = 2 * math.pi * i / 18
        pts.append(surface(sx * 0.112 + 0.058 * math.cos(a), 1.112 + 0.038 * math.sin(a), 0.012))
    c = surface(sx * 0.112, 1.112, 0.017)
    o = rc.mesh_from("Blush%d" % sx, [c] + pts, [(0, 1 + i, 1 + (i + 1) % 18) for i in range(18)], BLUSH)
    blush.append(o)
show_between(blush, T_JUMP + 0.02, T_HIDE)
for f in frames(T_JUMP + 0.02, T_HIDE):
    for o in blush:
        rc.key_matrix(o, f, R.body_at(f).matrix())

# 2: the blush that sticks out above the fan: three slanted strokes and a soft pink glow at each upper corner
HOT = rc.mat("HotStroke", (1.0, 0.03, 0.16), 0.7, emission=1.3)
HAZE = rc.mat("HotHaze", (1.0, 0.18, 0.30), 0.9, emission=0.9, alpha=0.45)
for sx in (1, -1):
    haze = flat("Haze%d" % sx, [(0.100 * math.cos(i * math.pi / 10), 0.058 * math.sin(i * math.pi / 10))
                                for i in range(20)], HAZE)
    strokes = [flat("Hot%d_%d" % (sx, k), [(-0.035, -0.052), (-0.010, -0.052), (0.035, 0.052), (0.010, 0.052)], HOT)
               for k in range(3)]
    show_between([haze] + strokes, T_OPEN1, T_SNAP)
    for f in frames(T_OPEN1, T_SNAP):
        t = R.t(f)
        b = R.body_at(f)
        # beside the head, half above the fan's upper corner, a touch toward the camera
        base = Vector((b.x, -b.fwd, 1.275 * (1 - b.squash))) + CAM_RIGHT * (sx * 0.275) + VIEW_DIR * 0.22
        beat = 1.0 + 0.12 * math.sin((t - T_OPEN1) * 2 * math.pi * 3.0)
        s = max(0.05, back_out((t - T_OPEN1) / 0.12, 2.5)) * beat
        rc.key_matrix(haze, f, facing_camera(base - VIEW_DIR * 0.004, 0.0, s))
        for k, o in enumerate(strokes):
            rc.key_matrix(o, f, facing_camera(base + CAM_RIGHT * ((k - 1) * 0.052 * s), 0.0, s))


def drop_shape(name, r, material):
    pts = [(0.0, r * 2.3)]
    for i in range(13):
        a = math.radians(50 + i * (260 / 12))
        pts.append((r * math.sin(a), r * math.cos(a)))
    return flat(name, pts, material)


SWEAT = rc.mat("Sweat", (0.16, 0.48, 1.0), 0.25, emission=0.9)
SWEAT_HI = rc.mat("SweatHi", (0.9, 0.97, 1.0), 0.3, emission=1.6)
SWEAT_RIM = rc.mat("SweatRimM", (0.01, 0.05, 0.22), 0.8)


def sweat_drop(name, t0, t1, side, z0, size):
    a = drop_shape(name, size, SWEAT)
    rim = drop_shape(name + "Rim", size * 1.2, SWEAT_RIM)
    hi = flat(name + "Shine", [(size * (0.16 * math.sin(i * math.pi / 5) - 0.28),
                                size * (0.28 * math.cos(i * math.pi / 5) - 0.05)) for i in range(10)], SWEAT_HI)
    show_between([a, rim, hi], t0, t1)
    for f in frames(t0, t1):
        t = R.t(f)
        b = R.body_at(f)
        u = (t - t0) / (t1 - t0)
        s = back_out((t - t0) / 0.10, 2.5) * (1.0 - rc.ramp(t, t1 - 0.10, t1))
        p = Vector((b.x, -b.fwd, z0 - 0.20 * u * u)) + CAM_RIGHT * side + VIEW_DIR * 0.12
        roll = 0.35 if side > 0 else -0.35
        rc.key_matrix(rim, f, facing_camera(p - VIEW_DIR * 0.004, roll, max(0.05, s)))
        rc.key_matrix(a, f, facing_camera(p, roll, max(0.05, s)))
        rc.key_matrix(hi, f, facing_camera(p + VIEW_DIR * 0.004, roll, max(0.05, s)))


sweat_drop("SweatA", 0.74, 1.30, -0.46, 1.50, 0.068)
sweat_drop("SweatB", 1.06, 1.56, 0.44, 1.55, 0.060)

# the shiver lines beside the fan
SHIVER = rc.mat("Shiver", (0.12, 0.03, 0.08), 0.9)
for k, sx in enumerate((-1, 1)):
    for j in range(2):
        o = flat("Shiver%d_%d" % (k, j), [(-0.007, -0.045), (0.007, -0.045), (0.016, 0.0), (0.007, 0.045),
                                          (-0.007, 0.045), (0.002, 0.0)], SHIVER)
        show_between([o], T_OPEN1 + 0.05, 1.40)
        for f in frames(T_OPEN1 + 0.05, 1.40):
            g = hand_world(f, "R") + Vector((0, 0, 0.15))
            jig = 0.012 if (f % 2) else -0.012
            p = g + CAM_RIGHT * (sx * (0.36 + 0.055 * j) + jig) + VIEW_DIR * 0.08
            rc.key_matrix(o, f, facing_camera(p, 0.0 if sx > 0 else math.pi, 1.0 - 0.25 * j))

# the finger snap
rays("Snap", T_SNAP, 0.24, lambda f: hand_world(F(T_SNAP), "L") + Vector((0, 0, 0.03)),
     (-72, -36, 0, 36, 72, 108), 0.11, 0.18, 0.090, 0.015, SNAP_M)
glint("SnapStar", T_SNAP, 0.26, lambda f: hand_world(F(T_SNAP), "L") + Vector((0, 0, 0.04)) + VIEW_DIR * 0.14, 0.11)
glint("FanIn", T_FAN, 0.18, lambda f: hand_world(f, "R") + Vector((0, 0, 0.20)) + VIEW_DIR * 0.14, 0.09)


# ---------------------------------------------------------------- 3: the three-panel folding screen
WOOD = rc.mat("ScreenWood", rc.SCREEN_WOOD, 0.55, emission=0.03)
SILK = rc.mat("ScreenSilk", (0.36, 0.20, 0.52), 0.7, emission=0.10)
SILK2 = rc.mat("ScreenSilk2", (0.27, 0.13, 0.42), 0.7, emission=0.08)
GILT = rc.mat("ScreenGilt", (0.85, 0.50, 0.04), 0.35, metallic=0.5, emission=0.12)
ROSE_M = rc.mat("ScreenRose", (0.75, 0.04, 0.14), 0.7, emission=0.12)

PANEL_W = 0.285
PANEL_H = 1.50
ZIG = 24.0                                    # degrees of the open zigzag
SCREEN_C = FLAT_DIR * 0.455                    # in front of her, on the camera's side


def panel(i):
    """One leaf, its hinge at local x = 0, reaching to x = PANEL_W; its front looks -Y (toward the camera)."""
    root = empty("Panel%d" % i)
    parts = []

    def add(o):
        o.parent = root
        parts.append(o)
        return o

    W, Hh, z0 = PANEL_W, PANEL_H, 0.035
    add(rc.box("P%dSilk" % i, (W - 0.02, 0.014, Hh - 0.10), (W / 2, 0, z0 + Hh / 2), SILK if i != 1 else SILK2))
    for x in (0.015, W - 0.015):
        add(rc.box("P%dPost%d" % (i, int(x * 1000)), (0.030, 0.034, Hh - z0), (x, 0, z0 + Hh / 2), WOOD))
        add(rc.ball("P%dKnob%d" % (i, int(x * 1000)), 0.024, (x, 0, z0 + Hh + 0.004), GILT))
        add(rc.box("P%dFoot%d" % (i, int(x * 1000)), (0.034, 0.050, z0 + 0.02), (x, 0, (z0 + 0.02) / 2), GILT))
    for z, h in ((z0 + 0.03, 0.050), (z0 + 0.52, 0.026), (z0 + Hh - 0.05, 0.050)):
        add(rc.box("P%dRail%d" % (i, int(z * 1000)), (W, 0.034, h), (W / 2, 0, z), WOOD))
        add(rc.box("P%dLine%d" % (i, int(z * 1000)), (W - 0.04, 0.005, 0.009), (W / 2, -0.019, z), GILT))
    # arched crest
    n = 12
    arch = [(0.0, z0 + Hh - 0.03)] + [(W * k / n, z0 + Hh - 0.03 + 0.075 * math.sin(math.pi * k / n) + 0.01)
                                      for k in range(n + 1)] + [(W, z0 + Hh - 0.03)]
    add(rc.mesh_from("P%dCrest" % i, [(x, -0.012, z) for x, z in arch], [tuple(range(len(arch)))], GILT))
    # a gilt medallion with a rose, and a row of chess diamonds below
    for r, y, m, nm in ((0.082, -0.010, GILT, "Ring"), (0.064, -0.012, SILK2, "Back"), (0.040, -0.014, ROSE_M, "Rose"),
                        (0.017, -0.016, GILT, "Heart")):
        add(rc.mesh_from("P%d%s" % (i, nm), [(W / 2 + r * math.cos(a * math.pi / 12), y,
                                              z0 + 1.08 + r * math.sin(a * math.pi / 12)) for a in range(24)],
                         [tuple(range(24))], m))
    for k in (-1, 0, 1):
        cx, cz, r = W / 2 + k * 0.070, z0 + 0.29, 0.032 if k == 0 else 0.022
        add(rc.mesh_from("P%dDia%d" % (i, k + 1), [(cx, -0.010, cz + r * 1.5), (cx + r, -0.010, cz),
                                                   (cx, -0.010, cz - r * 1.5), (cx - r, -0.010, cz)],
                         [(0, 1, 2, 3)], GILT))
    return root, parts


panels = [panel(i) for i in range(3)]
ALL_PANEL = [o for _, ps in panels for o in ps]
show_between(ALL_PANEL, T_SCREEN, T_GONE)


def screen_shape(t):
    """(rise 0..1, [open 0..1 of each leaf]) - "chak, chak, chak"."""
    if t < T_FOLD:
        rise = back_out((t - T_SCREEN) / 0.20, 1.2)
        opens = [back_out((t - (T_SCREEN + 0.18)) / 0.13, 1.6), 1.0,
                 back_out((t - (T_SCREEN + 0.29)) / 0.13, 1.6)]
        opens[1] = back_out((t - (T_SCREEN + 0.10)) / 0.14, 1.6)
    else:
        shut = rc.ramp(t, T_FOLD, T_FOLD + 0.13)
        opens = [1 - shut, 1 - shut, 1 - shut]
        rise = 1.0 - rc.ramp(t, T_FOLD + 0.09, T_GONE - 0.01)
    return max(rise, 0.02), [max(0.0, o) for o in opens]


def shake(t):
    """(sideways jiggle, hop, tilt deg): the screen bumps while she is busy behind it."""
    x, z, r = 0.0, 0.0, 0.0
    for i, (tb, s) in enumerate(((2.10, 1), (2.36, -1), (2.62, 1), (2.84, -1), (3.06, 1), (3.24, -1), (3.42, 1))):
        if tb <= t < tb + 0.22:
            z += rc.hop(t, tb, tb + 0.13, 0.034)
            r += s * 4.2 * rc.bump(t, tb, tb + 0.17)
            x += s * 0.020 * rc.bump(t, tb, tb + 0.17)
    return x, z, r


# "Z" zigzag: hinge points of the three leaves, each leaf turned +ZIG / -ZIG / +ZIG when open
for f in frames(T_SCREEN, T_GONE):
    t = R.t(f)
    rise, opens = screen_shape(t)
    jx, jz, jr = shake(t)
    angles = [rc.lerp(86.0, ZIG, opens[0]), -rc.lerp(86.0, ZIG, opens[1]), rc.lerp(86.0, ZIG, opens[2])]
    pts = [Vector((0, 0, 0))]
    for a in angles:
        pts.append(pts[-1] + Vector((math.cos(math.radians(a)), math.sin(math.radians(a)), 0)) * PANEL_W)
    mid = Vector(((pts[0].x + pts[-1].x) / 2, sum(p.y for p in pts) / 4, 0))
    yaw = math.atan2(SIDE.y, SIDE.x)
    base = (Matrix.Translation(SCREEN_C + SIDE * jx + Vector((0, 0, jz))) @ Matrix.Rotation(yaw, 4, 'Z')
            @ Matrix.Rotation(math.radians(jr), 4, 'Y'))
    for (root, _), p, a in zip(panels, pts, angles):
        M = (base @ Matrix.Translation(p - mid) @ Matrix.Rotation(math.radians(a), 4, 'Z')
             @ Matrix.Diagonal((1.0, 1.0, rise, 1.0)))
        rc.key_matrix(root, f, M)
DUSTY = rc.mat("ScreenDust", (0.92, 0.85, 0.72), 1.0, emission=0.5)
for k, (tb, dx) in enumerate(((T_SCREEN + 0.04, 0.0), (T_SCREEN + 0.20, -0.30), (T_SCREEN + 0.31, 0.30))):
    rays("Chak%d" % k, tb, 0.18, lambda f, d=dx: SCREEN_C + SIDE * d + Vector((0, 0, 0.12)) + FLAT_DIR * 0.10,
         (-100, -72, 72, 100), 0.10 if dx == 0 else 0.07, 0.20 if dx == 0 else 0.16, 0.085, 0.015, SNAP_M)
for k, tb in enumerate((2.23, 2.75, 3.37)):          # bump marks beside the shaking screen
    rays("Bump%d" % k, tb, 0.17, lambda f: SCREEN_C + Vector((0, 0, 0.95)),
         (-108, -90, -72, 72, 90, 108), 0.47, 0.55, 0.090, 0.014, SHIVER)


# ---------------------------------------------------------------- 3: what comes up over the screen
def over(side, z, depth=0.10):
    """A point just behind the screen's top: side = screen right (m), z = height."""
    return SCREEN_C + SIDE * side - FLAT_DIR * depth + Vector((0, 0, z))


PUFF_PINK = rc.mat("CloudPink", (1.0, 0.36, 0.50), 1.0, emission=0.55)
PUFF_PALE = rc.mat("CloudPale", (1.0, 0.76, 0.82), 1.0, emission=0.55)


def cloud(name, t0, dur, centre_, spread_, size, n=11, rise=0.20):
    """A powder cloud: a cluster of little opaque balls that bursts, drifts up and shrinks away."""
    for i in range(n):
        o = rc.ball("%s%d" % (name, i), 1.0, material=PUFF_PINK if i % 2 else PUFF_PALE)
        a = 2 * math.pi * i / n + rnd.uniform(-0.3, 0.3)
        k = rnd.uniform(0.35, 1.0) if i else 0.0
        off = CAM_RIGHT * (math.cos(a) * spread_ * k) + Vector((0, 0, math.sin(a) * spread_ * 0.65 * k)) \
            + VIEW_DIR * rnd.uniform(-0.05, 0.05)
        sz = size * rnd.uniform(0.65, 1.15)
        show_between([o], t0, t0 + dur)
        for f in frames(t0, t0 + dur):
            u = min(max((R.t(f) - t0) / dur, 0.0), 1.0)
            e = 1 - (1 - min(u / 0.45, 1.0)) ** 2
            p = centre_ + off * (0.35 + 0.65 * e) + Vector((0, 0, rise * u))
            s = sz * max(0.03, back_out(u / 0.22, 2.0) * (1.0 - rc.ramp(u, 0.55, 1.0)))
            rc.key(o, f, loc=p, scale=s)


def group(name, parts):
    root = empty(name)
    for o in parts:
        o.parent = root
    return root, parts


def pop_up(prop, t0, dur, side, z1, roll0, roll1, size=1.0):
    """The prop shoots up from behind the screen, turns, and drops back."""
    root, parts = prop
    show_between(parts, t0, t0 + dur)
    for f in frames(t0, t0 + dur):
        t = R.t(f)
        u = (t - t0) / dur
        z = track(u, [(0.0, 1.36), (0.30, z1, 'b'), (0.70, z1 + 0.025), (1.0, 1.30, 'i')])
        roll = rc.lerp(roll0, roll1, rc.smooth(u)) + 0.18 * math.sin(u * math.pi * 5)
        rc.key_matrix(root, f, facing_camera(over(side, z), roll, size))


def disc_pts(rx, rz, y=0.0, cz=0.0, n=24, cx=0.0):
    return [(cx + rx * math.cos(2 * math.pi * i / n), y, cz + rz * math.sin(2 * math.pi * i / n)) for i in range(n)]


def poly(name, pts, material):
    return rc.mesh_from(name, pts, [tuple(range(len(pts)))], material)


def make_ribbon():
    """A wavy pink ribbon with a bow."""
    red = rc.mat("Ribbon", (0.95, 0.03, 0.22), 0.6, emission=0.65)
    parts = []
    for s in (1, -1):
        n = 14
        verts = []
        for i in range(n + 1):
            u = i / n
            x = s * (0.02 + 0.10 * u + 0.040 * math.sin(u * math.pi * 2.6))
            z = -0.015 - 0.24 * u
            verts += [(x - 0.024, 0, z), (x + 0.024, 0, z)]
        parts.append(rc.mesh_from("RibbonTail%d" % s, verts,
                                  [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(n)], red))
        parts.append(poly("RibbonLoop%d" % s, [(0, -0.004, 0), (s * 0.06, -0.004, 0.075), (s * 0.135, -0.004, 0.065),
                                               (s * 0.140, -0.004, -0.035), (s * 0.07, -0.004, -0.048)], red))
    knot = rc.ball("RibbonKnot", 0.032, (0, -0.01, 0), rc.mat("RibbonKnotM", (0.55, 0.0, 0.10), 0.6, emission=0.3))
    return group("RibbonG", parts + [knot])


def make_comb():
    gold = rc.mat("CombGold", (1.0, 0.62, 0.03), 0.3, metallic=0.4, emission=0.40)
    parts = [rc.box("CombSpine", (0.32, 0.022, 0.065), (0, 0, 0.035), gold)]
    for i in range(10):
        parts.append(rc.box("CombTooth%d" % i, (0.016, 0.016, 0.100), (-0.142 + 0.0315 * i, 0, -0.047), gold))
    parts.append(poly("CombArch", [(-0.13, -0.012, 0.062), (-0.06, -0.012, 0.105), (0.06, -0.012, 0.105),
                                   (0.13, -0.012, 0.062)], gold))
    return group("CombG", parts)


def make_mirror():
    gold = rc.mat("MirrorGold", (1.0, 0.62, 0.03), 0.3, metallic=0.4, emission=0.40)
    glass = rc.mat("MirrorGlass", (0.55, 0.85, 1.0), 0.15, emission=1.0)
    shine = rc.mat("MirrorShine", (1.0, 1.0, 1.0), 0.2, emission=2.2)
    parts = [poly("MirrorRim", disc_pts(0.125, 0.145, 0.0), gold),
             poly("MirrorFace", disc_pts(0.095, 0.115, -0.006), glass),
             poly("MirrorSlash", [(-0.060, -0.010, -0.010), (-0.030, -0.010, -0.040), (0.055, -0.010, 0.060),
                                  (0.035, -0.010, 0.078)], shine),
             rc.box("MirrorStem", (0.042, 0.022, 0.14), (0, 0, -0.205), gold),
             rc.ball("MirrorEnd", 0.030, (0, 0, -0.280), gold),
             rc.ball("MirrorCrown", 0.024, (0, 0, 0.150), gold)]
    return group("MirrorG", parts)


def make_bottle():
    glass = rc.mat("Bottle", (0.45, 0.20, 0.85), 0.15, emission=0.45)
    gold = rc.mat("BottleGold", (1.0, 0.62, 0.03), 0.3, metallic=0.4, emission=0.35)
    bulb = rc.mat("BottleBulb", (0.95, 0.25, 0.45), 0.7, emission=0.3)
    parts = [poly("BottleBody", disc_pts(0.095, 0.085), glass),
             rc.box("BottleNeck", (0.045, 0.030, 0.055), (0, 0, 0.098), gold),
             rc.box("BottleNozzle", (0.080, 0.022, 0.026), (-0.030, 0, 0.132), gold),
             rc.box("BottleTube", (0.080, 0.012, 0.012), (0.055, 0, 0.118), gold),
             rc.ball("BottleSqueeze", 0.045, (0.125, 0, 0.112), bulb)]
    return group("BottleG", parts)


MIST = rc.mat("Mist", (0.55, 0.92, 1.0), 0.5, emission=1.4)


def mist(name, t0, from_, direction):
    """Perfume "chik": a little fan of droplets."""
    for i in range(9):
        o = rc.ball("%s%d" % (name, i), 1.0, material=MIST)
        a = math.radians(-26 + 6.5 * i)
        d = (CAM_RIGHT * direction * math.cos(a) + CAM_UP * math.sin(a))
        reach = 0.16 + 0.08 * (i % 3)
        show_between([o], t0, t0 + 0.24)
        for f in frames(t0, t0 + 0.24):
            u = (R.t(f) - t0) / 0.24
            rc.key(o, f, loc=from_ + d * (0.03 + reach * (1 - (1 - u) ** 2)), scale=0.017 * max(0.1, 1 - u * u))


# the order: powder - ribbon - comb - powder - mirror - perfume - powder ("by turns", left and right)
cloud("Cloud0", 1.98, 0.62, over(-0.20, 1.62), 0.17, 0.070, 12, 0.18)
pop_up(make_ribbon(), 2.20, 0.52, 0.27, 1.83, -0.55, 0.30, 1.35)
pop_up(make_comb(), 2.50, 0.50, -0.29, 1.78, 0.75, -0.30, 1.30)
cloud("Cloud1", 2.68, 0.56, over(0.17, 1.64), 0.18, 0.074, 12, 0.20)
pop_up(make_mirror(), 2.88, 0.54, 0.24, 1.86, -0.35, 0.20, 1.30)
glint("MirrorGlint", 3.04, 0.32, lambda f: over(0.21, 1.90) + VIEW_DIR * 0.10, 0.17)
pop_up(make_bottle(), 3.12, 0.50, -0.27, 1.77, 0.25, -0.15, 1.35)
mist("Mist0", 3.27, over(-0.33, 1.86) + VIEW_DIR * 0.03, -1)
mist("Mist1", 3.41, over(-0.33, 1.86) + VIEW_DIR * 0.03, -1)
cloud("Cloud2", 3.28, 0.48, over(0.10, 1.66), 0.24, 0.082, 15, 0.18)
for i, (tb, s, z) in enumerate(((2.36, -0.33, 1.68), (2.96, -0.05, 1.86), (3.32, 0.34, 1.62))):
    glint("BusyStar%d" % i, tb, 0.24, lambda f, p=over(s, z) + VIEW_DIR * 0.08: p, 0.075)


# ---------------------------------------------------------------- the powder puff item
def make_powder_puff():
    """Big round puff: pink back, fluffy white rim, a little ribbon loop on top. Origin = its underside."""
    pink = rc.mat("PuffPink", (1.0, 0.16, 0.36), 0.95, emission=0.28)
    fluff = rc.mat("PuffFluff", (1.0, 0.92, 0.93), 1.0, emission=0.20)
    loop = rc.mat("PuffLoop", (0.75, 0.0, 0.12), 0.6, emission=0.25)
    parts = []
    under = rc.ball("PuffUnder", 1.0, material=fluff)
    under.scale, under.location = (0.132, 0.132, 0.042), (0, 0, 0.040)
    top = rc.ball("PuffTop", 1.0, material=pink)
    top.scale, top.location = (0.115, 0.115, 0.062), (0, 0, 0.065)
    parts += [under, top]
    for i in range(16):
        a = 2 * math.pi * i / 16
        parts.append(rc.ball("PuffRim%d" % i, 0.033, (0.128 * math.cos(a), 0.128 * math.sin(a), 0.044), fluff))
    for s in (1, -1):
        o = rc.ring("PuffBow%d" % s, 0.032, 0.012, (s * 0.030, 0, 0.140), loop)
        o.rotation_euler = (math.radians(90), math.radians(s * 22), 0)
        parts.append(o)
    parts.append(rc.ball("PuffKnot", 0.022, (0, 0, 0.128), loop))
    return group("PowderPuff", parts)


puff_root, puff_parts = make_powder_puff()
PUFF_REST = (Matrix.Translation((-0.015, 0.0, 1.558)) @ Matrix.Rotation(math.radians(-13), 4, 'Y')
             @ Matrix.Rotation(math.radians(8), 4, 'X') @ Matrix.Scale(1.15, 4))
PUFF_GONE = T_HIT + 0.52
show_between(puff_parts, T_FOLD, PUFF_GONE)
HIT_BODY = R.body_at(F(T_HIT))
PUFF_HIT = HIT_BODY.matrix() @ PUFF_REST


def puff_matrix(f):
    t = R.t(f)
    if t < T_HIT:
        wob = math.radians(5.0) * rc.settle(t, T_FOLD + 0.10, 4.0, 6.0)
        return R.body_at(f).matrix() @ PUFF_REST @ Matrix.Rotation(wob, 4, 'Y')
    u = min((t - T_HIT) / (PUFF_GONE - T_HIT), 1.0)
    p0 = PUFF_HIT.translation
    p = p0 + SIDE * (0.78 * (1 - (1 - u) ** 1.7)) + Vector((0, 0, 0.42 * u - 0.30 * u * u))
    _, rot, _ = PUFF_HIT.decompose()
    s = 1.0 - rc.ramp(u, 0.65, 1.0) * 0.97
    M = Matrix.Translation(p) @ Matrix.Rotation(u * 7.5, 4, FLAT_DIR) @ rot.to_matrix().to_4x4()
    return M @ Matrix.Diagonal((s * 1.15, s * 1.15, s * 1.15, 1.0))


for f in frames(T_FOLD, PUFF_GONE):
    rc.key_matrix(puff_root, f, puff_matrix(f))
# powder: a burst at the hit, then a trail along the flight
cloud("PokBurst", T_HIT, 0.42, PUFF_HIT.translation + Vector((0, 0, 0.06)) + VIEW_DIR * 0.06, 0.17, 0.045, 11, 0.06)
for k in range(1, 5):
    tk = T_HIT + 0.09 * k
    cloud("Trail%d" % k, tk, 0.34, puff_matrix(F(tk)).translation + Vector((0, 0, 0.04)), 0.07, 0.036, 6, -0.04)
glint("PuffGone", PUFF_GONE - 0.06, 0.22, lambda f: puff_matrix(F(PUFF_GONE - 0.06)).translation + VIEW_DIR * 0.12, 0.12)


# ---------------------------------------------------------------- the fan (in her right hand)
fan = make_fan("Fan")
# where the tip meets the puff: under its rim on her right (screen left)
HIT_TIP = PUFF_HIT @ Vector((-0.105, 0.0, 0.035))
HIT_DIR = (CAM_RIGHT * 0.93 + Vector((0, 0, 0.37))).normalized()
HIT_GRIP = HIT_TIP - HIT_DIR * FAN_LEN


def held(f, d, n):
    """World direction / front of a fan that turns and leans with her."""
    rot = R.body_at(f).matrix().to_3x3().normalized()
    return rot @ d, rot @ n


def fan_pose(t, f):
    """(grip, blade direction, front, open) in world space."""
    grip = hand_world(f, "R")
    front = V(0.0, 1.0, 0.0)
    if t < T_HIDE:                                          # 1 - 3: the face cover
        start, cover = V(-0.55, 0.20, 0.82), V(0.24, 0.215, 1.0)
        u = back_out((t - T_OPEN0) / (T_OPEN1 + 0.02 - T_OPEN0), 1.4) if t > T_OPEN0 else 0.0
        d = start.lerp(cover, u)
        tr = tremble(t)
        d = d + V(0.075 * tr, 0.0, 0.0)
        open_ = back_out((t - T_OPEN0) / (T_OPEN1 - T_OPEN0), 2.0) if t > T_OPEN0 else 0.0
        fold = rc.ramp(t, T_SNAP + 0.12, T_HIDE)            # sinks behind the screen
        if fold > 0:
            d = d.normalized().lerp(V(-0.4, 0.2, 0.7).normalized(), fold)
            open_ *= 1.0 - 0.75 * fold
        d, n = held(f, d, front)
        return grip, d, n, open_
    # 4: closed, held low and out like a sceptre
    pose_d, ready_d = V(-0.62, 0.45, -0.30), V(-0.50, 0.15, 0.85)
    if t < T_TOSS:
        u = rc.ramp(t, 4.92, T_TOSS)
        d, n = held(f, pose_d.normalized().lerp(ready_d.normalized(), u), front)
        return grip, d, n, 0.0
    if t < T_CATCH:                                          # 5: flicked up, taps the puff, drops back
        # it turns about its own middle and swings out to screen left, clear of the crown and the head
        half = FAN_LEN * 0.5
        if t <= T_HIT:
            u = (t - T_TOSS) / (T_HIT - T_TOSS)
            d0, _ = held(F(T_TOSS), ready_d.normalized(), front)
            c0 = hand_world(F(T_TOSS), "R") + d0 * half
            c1 = HIT_GRIP + HIT_DIR * half
            c = c0.lerp(c1, 1 - (1 - u) ** 1.8) - CAM_RIGHT * (0.20 * math.sin(math.pi * u) * (1 - u))
            d = d0.lerp(HIT_DIR, rc.smooth(u)).normalized()
            d = Matrix.Rotation(-2 * math.pi * (1 - (1 - u) ** 1.5), 4, VIEW_DIR) @ d
        else:
            u = (t - T_HIT) / (T_CATCH - T_HIT)
            d1, _ = held(F(T_CATCH), V(-0.25, 0.20, 1.0).normalized(), front)
            c0 = HIT_GRIP + HIT_DIR * half
            c1 = hand_world(F(T_CATCH), "R") + d1 * half
            c = c0.lerp(c1, u * u) - CAM_RIGHT * (0.24 * math.sin(math.pi * u))
            d = HIT_DIR.lerp(d1, rc.smooth(u)).normalized()
            d = Matrix.Rotation(-2 * math.pi * rc.smooth(u), 4, VIEW_DIR) @ d
        g = c - d * half
        return g, d, VIEW_DIR, 0.0
    # "ahem": in front of her, upright
    u = rc.ramp(t, T_CATCH, 5.50)
    d, n = held(f, V(-0.25, 0.20, 1.0).normalized().lerp(V(0.40, 0.20, 0.90).normalized(), u), front)
    return grip, d, n, 0.0


for f in FRAMES:
    t = R.t(f)
    grip, d, n, open_ = fan_pose(t, f)
    visible = T_FAN <= t < T_HIDE or T_FOLD <= t < T_PROPS_OFF
    key_fan(fan, f, fan_matrix(grip, d, n), open_, visible)
rays("Pok", T_HIT, 0.20, lambda f: HIT_TIP, (-120, -80, -35, 25, 150), 0.07, 0.15, 0.080, 0.015, SNAP_M)
glint("PokStar", T_HIT, 0.20, lambda f: HIT_TIP + VIEW_DIR * 0.16, 0.12)
glint("FanOut", T_PROPS_OFF, 0.18, lambda f: hand_world(F(T_PROPS_OFF), "R") + Vector((0, 0, 0.12)) + VIEW_DIR * 0.12,
      0.09)


# ---------------------------------------------------------------- 4: the rose in her left hand
def make_rose():
    """Origin = the hand; the stem runs along +Z, the flower on top."""
    red = rc.mat("RoseRed", (0.70, 0.0, 0.035), 0.75, emission=0.18)
    deep = rc.mat("RoseDeep", (0.32, 0.0, 0.015), 0.8, emission=0.10)
    green = rc.mat("RoseGreen", (0.03, 0.22, 0.05), 0.8, emission=0.08)
    parts = [rc.cyl("RoseStem", 0.011, 0.36, (0, 0, 0.06), green, verts=8)]
    for i, (s, z) in enumerate(((1, 0.12), (-1, 0.17))):
        leaf = rc.ball("RoseLeaf%d" % i, 1.0, material=green)
        leaf.scale, leaf.location, leaf.rotation_euler = (0.050, 0.010, 0.024), (s * 0.045, 0, z), (0, -s * 0.5, 0)
        parts.append(leaf)
    top = 0.265
    for i in range(6):
        a = 2 * math.pi * i / 6
        o = rc.ball("RosePetal%d" % i, 1.0, material=red)
        o.scale = (0.048, 0.048, 0.026)
        o.location = (0.046 * math.cos(a), 0.046 * math.sin(a), top)
        o.rotation_euler = (0.65 * math.sin(a), -0.65 * math.cos(a), 0)
        parts.append(o)
    parts.append(rc.ball("RoseBud", 0.048, (0, 0, top + 0.012), deep))
    parts.append(rc.ball("RoseCentre", 0.027, (0, 0, top + 0.050), red))
    return group("Rose", parts)


rose_root, rose_parts = make_rose()
show_between(rose_parts, T_FOLD, T_PROPS_OFF)
for f in frames(T_FOLD, T_PROPS_OFF):
    rot = R.body_at(f).matrix().to_3x3().normalized()
    # up, out to her left and a little forward: the flower sits beside her face, never in front of it
    rc.key_matrix(rose_root, f, fan_matrix(hand_world(f, "L"), rot @ V(0.55, 0.30, 1.0), rot @ V(0.0, 1.0, 0.25))
                  @ Matrix.Scale(1.25, 4))
glint("RoseOut", T_PROPS_OFF, 0.18, lambda f: hand_world(F(T_PROPS_OFF), "L") + Vector((0, 0, 0.22)) + VIEW_DIR * 0.12,
      0.09)

# sparkles all over her
for i, (side, z, tb, size) in enumerate((
        (-0.34, 1.52, 3.86, 0.13), (0.36, 1.22, 3.90, 0.11), (-0.40, 0.62, 3.98, 0.10), (0.30, 1.74, 4.02, 0.09),
        (0.40, 0.42, 4.10, 0.12), (-0.28, 1.05, 4.16, 0.09), (0.12, 0.66, 4.22, 0.085), (-0.42, 1.76, 4.24, 0.08),
        (0.42, 1.46, 4.30, 0.10), (-0.36, 0.28, 4.32, 0.09), (0.24, 0.98, 4.36, 0.08), (-0.12, 0.42, 4.10, 0.075),
        (-0.40, 1.34, 4.30, 0.09), (0.34, 0.74, 3.92, 0.085))):
    glint("Shine%d" % i, tb, min(0.34, T_SPARK1 - tb), lambda f, p=CAM_RIGHT * side + Vector((0, 0, z))
          + VIEW_DIR * 0.38: p, size)


# ---------------------------------------------------------------- 4: the spotlight (same build as the taunt)
def cone_mesh(name, z0, r0, z1, r1, material, n=40, toward=None):
    """Open cone. toward = a direction: only the half facing AWAY from it is built (the light never veils her)."""
    verts, faces = [], []
    for z, r in ((z0, r0), (z1, r1)):
        for i in range(n):
            a = 2 * math.pi * i / n
            verts.append((r * math.cos(a), r * math.sin(a), z))
    for i in range(n):
        j = (i + 1) % n
        a = 2 * math.pi * (i + 0.5) / n
        if toward is not None and math.cos(a) * toward.x + math.sin(a) * toward.y > 0.02:
            continue
        faces.append((i, j, n + j, n + i))
    return rc.mesh_from(name, verts, faces, material)


def disc(name, radius, z, material, n=48, inner=0.0):
    verts, faces = [], []
    for i in range(n):
        a = 2 * math.pi * i / n
        verts.append((radius * math.cos(a), radius * math.sin(a), z))
        verts.append((inner * math.cos(a), inner * math.sin(a), z))
    for i in range(n):
        j = (i + 1) % n
        faces.append((2 * i, 2 * j, 2 * j + 1, 2 * i + 1))
    return rc.mesh_from(name, verts, faces, material)


BEAM = rc.mat("Beam", (1.0, 0.86, 0.40), 1.0, emission=0.9, alpha=0.24)
BEAM_EDGE = rc.mat("BeamEdge", (1.0, 0.80, 0.25), 1.0, emission=1.1, alpha=0.55)
POOL = rc.mat("Pool", (1.0, 0.78, 0.28), 1.0, emission=0.75, alpha=0.42)
POOL_RIM = rc.mat("PoolRim", (1.0, 0.72, 0.16), 1.0, emission=1.3, alpha=0.85)
LAMP_BODY = rc.mat("LampBody", (0.05, 0.04, 0.05), 0.35, metallic=0.7)
LAMP_TRIM = rc.mat("LampTrim", rc.GOLD, 0.3, metallic=0.8, emission=0.15)
LENS = rc.mat("LampLens", (1.0, 0.92, 0.60), 0.4, emission=3.0)

spot_parts = [cone_mesh("SpotCone", 0.012, 0.58, LAMP_Z - 0.08, 0.125, BEAM, toward=VIEW_DIR),
              disc("SpotPool", 0.58, 0.0025, POOL),
              disc("SpotRim", 0.62, 0.0030, POOL_RIM, inner=0.565)]
for s in (1, -1):
    a, b = SIDE * s * 0.58 + Vector((0, 0, 0.012)), SIDE * s * 0.125 + Vector((0, 0, LAMP_Z - 0.08))
    n = CAM_RIGHT
    spot_parts.append(rc.mesh_from("SpotEdge%d" % s, [a - n * 0.011, a + n * 0.011, b + n * 0.008, b - n * 0.008],
                                   [(0, 1, 2, 3)], BEAM_EDGE))
lamp_parts = [rc.cyl("LampCan", 0.105, 0.15, (0, 0, LAMP_Z), LAMP_BODY, cone_top=0.065),
              rc.ring("LampRim", 0.105, 0.012, (0, 0, LAMP_Z - 0.075), LAMP_TRIM),
              rc.ball("LampKnob", 0.032, (0, 0, LAMP_Z + 0.09), LAMP_TRIM),
              rc.cyl("LampLensDisc", 0.088, 0.012, (0, 0, LAMP_Z - 0.081), LENS)]
spot_light = bpy.data.lights.new("SpotLamp", 'SPOT')
spot_light.color = rc.SPOT_LIGHT
spot_light.spot_size = math.radians(32)
spot_light.spot_blend = 0.25
spot_light.shadow_soft_size = 0.05
spot_obj = bpy.data.objects.new("SpotLamp", spot_light)
scene.collection.objects.link(spot_obj)
spot_obj.location = (0, 0, LAMP_Z - 0.10)
for f in FRAMES:
    t = R.t(f)
    on = T_LIGHT <= t < T_LIGHT_OFF
    for o in spot_parts:
        rc.key_show(o, f, on)
    for o in lamp_parts:
        rc.key_show(o, f, T_LIGHT <= t < T_LIGHT_OFF + 0.08)
    rc.key_glow(LENS, f, 3.0 if on else 0.0)
    spot_light.energy = 80.0 if on else 0.0
    spot_light.keyframe_insert("energy", frame=f)


# ---------------------------------------------------------------- name tag stand-in (team colour, there all the time)
TAG = rc.mat("Tag", rc.FLAG, 0.6, emission=0.35)
tag_root = empty("NameTagRoot")
plate = rc.box("NameTag", (0.40, 0.012, 0.100), (0, 0, 0), TAG)
font_path = r"C:\Windows\Fonts\malgunbd.ttf"
curve = bpy.data.curves.new("NameTagText", 'FONT')
curve.body = "이름표"
if os.path.exists(font_path):
    curve.font = bpy.data.fonts.load(font_path)
curve.size, curve.align_x, curve.align_y = 0.072, 'CENTER', 'CENTER'
curve.materials.append(rc.mat("TagText", (1, 1, 1), 0.6, emission=0.9))
label = bpy.data.objects.new("NameTagText", curve)
scene.collection.objects.link(label)
label.rotation_euler = (math.radians(90), 0, 0)
label.location = (0, -0.012, 0)
plate.parent = tag_root
label.parent = tag_root
for f in (1, R.total):
    rc.key_matrix(tag_root, f, facing_camera(Vector((0, 0, TAG_Z)) + VIEW_DIR * 0.20))


# ---------------------------------------------------------------- numeric check of every frame
def check():
    dg = bpy.context.evaluated_depsgraph_get()
    low, far, turn, prev, tilt = 1.0, 0.0, 0.0, None, 0.0
    top_hidden = 0.0
    for f in FRAMES:
        b = R.body_at(f)
        t = R.t(f)
        scene.frame_set(f)
        dg.update()
        ev = R.mesh.evaluated_get(dg)
        me = ev.to_mesh()
        zs = [(ev.matrix_world @ v.co).z for v in me.vertices]
        ev.to_mesh_clear()
        low = min(low, min(zs))
        if T_HIDE - 0.1 <= t <= T_HIDE + 0.1:
            top_hidden = max(top_hidden, max(zs))
        far = max(far, math.hypot(b.x, b.fwd))
        if prev is not None:
            turn = max(turn, abs(b.yaw - prev))
        prev = b.yaw
        tilt = max(tilt, math.hypot(b.tilt_fwd, b.tilt_side))
    reach, sink, sink_t = 0.0, 0.0, 0.0
    for f in FRAMES:
        for o, fw, u in R.body_at(f).hands.values():
            reach = max(reach, (Vector((o, fw, u)) - Vector(rc.SHOULDER)).length / 0.147)
            s = rc.body_radius(u) + rc.HAND_R * 0.6 - math.hypot(o, fw)
            if s > sink:
                sink, sink_t = s, R.t(f)
    print("CHECK lowest %.3f stray %.3f turn/frame %.1f tilt %.1f reach %.2f hand_sink %.3f at %.2f top_at_hide %.3f"
          % (low, far, turn, tilt, reach, sink, sink_t, top_hidden))
    # the fan never cuts into the body or goes under the floor
    worst, worst_t, low_fan, top_cover = 0.0, 0.0, 9.0, 0.0
    tip_gap = 9.0
    by_t = {}
    for f in FRAMES:
        t = R.t(f)
        if not (T_FAN <= t < T_HIDE or T_FOLD <= t < T_PROPS_OFF):
            continue
        scene.frame_set(f)
        dg.update()
        inv = R.body_at(f).matrix().inverted()
        for o in fan["parts"]:
            if o.type != 'MESH' or "Grip" in o.name or "Knob" in o.name or "Pin" in o.name:
                continue
            for v in o.data.vertices:
                w = o.matrix_world @ v.co
                low_fan = min(low_fan, w.z)
                q = inv @ w
                inside = rc.body_radius(q.z) - math.hypot(q.x, q.y) if 0.0 < q.z < rc.HEIGHT else 0.0
                by_t[round(t, 2)] = max(by_t.get(round(t, 2), 0.0), inside)
                if inside > worst:
                    worst, worst_t = inside, t
                if T_OPEN1 <= t <= 1.4:
                    top_cover = max(top_cover, q.z)
                if f == F(T_HIT):
                    tip_gap = min(tip_gap, (w - HIT_TIP).length)
    print("CHECK fan_by_time", " ".join("%.2f:%.3f" % kv for kv in sorted(by_t.items()) if kv[1] > 0.012))
    print("CHECK fan inside_body %.3f at %.2f lowest %.3f top_while_covering %.3f tip_to_puff %.3f"
          % (worst, worst_t, low_fan, top_cover, tip_gap))
    scene.frame_set(1)


check()

STILLS = [0.0, 0.10, 0.20, 0.34, 0.60, 0.72,
          0.92, 1.22, 1.42, 1.52, 1.64, 1.76,
          1.86, 1.94, 2.14, 2.40, 2.66, 2.80,
          3.10, 3.32, 3.54, 3.74, 3.82, 4.00,
          4.34, 4.84, 5.10, 5.18, 5.40, 5.60, 5.84, 5.96]
extra = os.environ.get("QSTILLS")
if extra:
    R.finish(stills=[float(v) for v in extra.split(",")],
             still_views=tuple(os.environ.get("QVIEWS", "front34").split(",")),
             still_size=int(os.environ.get("QSIZE", "640")), sheet=True)
else:
    R.finish(stills=STILLS)
