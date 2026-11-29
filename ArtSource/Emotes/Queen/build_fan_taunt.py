# Queen taunt (paid) "부채 너머로" - Blender preview of Docs/Project/EMOTE_SCRIPTS_QUEEN.md section 3.2.
#
# Finger snap: a spotlight drops on her and a red carpet rolls out forward. She opens a feather fan under her face,
# leans back and looks you up and down (a sparkle at the eye stands in for the wink). Snaps it shut, taps toward the
# end of the carpet where a golden cushion pops up, and offers the back of her other hand: "kneel". Nobody comes; she
# beckons with the fingertip, turns away with a "hmph", catches on her own carpet and lurches, then stands straight
# and fans herself. The court is cleared away.
#
# Run: blender -b --factory-startup --python build_fan_taunt.py -- <stills|video|blend> [out_dir] [views]
#
# The fan, spotlight, carpet, cushion, sparkles and sweat drop are simple stand-ins so the user can judge the staging;
# nothing goes into the game. The fan (make_fan / key_fan) is the one the fluster and fury emotes copy.
#
# Layout (metres, the queen faces -Y = "fwd"; +X is HER left and the screen's right):
#   * the carpet runs along fwd from -0.36 (behind her) to 1.16 (two steps in front), cushion near the far end
#   * the fan is in her right hand, the snap and the offered hand are her left

import math, os, sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import queen_common as rc
import bpy
from mathutils import Matrix, Vector

NAME = "queen_fan_taunt"
LENGTH = 5.98
FPS = rc.FPS

# ---------------------------------------------------------------- beat times (seconds of emote time)
T_SNAP = 0.36                   # 1: snap = light on + carpet starts, same frame
T_ROLLED = 0.98                 # carpet fully out
T_FAN_IN = 1.06                 # 2: the fan appears in the right hand
T_OPEN0, T_OPEN1 = 1.14, 1.28   # "chak"
T_SCAN0, T_SCAN1 = 1.58, 2.24   # looks from high to low
T_GLINT = 1.62
T_SHUT0, T_SHUT1 = 2.32, 2.40   # 3: "tak"
T_TAP = (2.66, 2.88)
T_CUSHION = 2.88
T_HGLINT = 3.02
T_WIGGLE = (3.36, 3.54)         # 4: fingertip "tik, tik"
T_HMPH = 3.72
T_TURN0, T_TURN1 = 3.81, 4.09
T_CATCH = 4.08
T_FAN2 = 4.46                   # straight again, fan open, "pallang"
T_FRONT = 4.88
T_ROLL0, T_ROLL1 = 5.22, 5.72   # 5: the court goes away
T_CUSHION_OFF = 5.30
T_FAN_OFF = 5.62
T_LIGHT_OFF = 5.76

CARPET_NEAR, CARPET_FAR = -0.36, 1.16
CARPET_W = 0.56
CUSHION_F = 0.98
LAMP_Z = 2.30

# ---------------------------------------------------------------- hands (queen-local: out, fwd, up)
SNAP_UP = (0.262, 0.030, 0.925)     # highest hand clear of the collar
REST = (0.247, -0.013, 0.803)
COVER = (0.080, 0.182, 0.812)       # fan hand in front of the waist, fan reaching up under the face
FAN_READY = (0.268, 0.030, 0.890)   # where the fan appears, closed, pointing up
POINT = (0.225, 0.115, 0.845)
OFFER = (0.165, 0.140, 0.902)       # back of the hand, held out
IDLE_L = (0.262, 0.020, 0.760)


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


# ---------------------------------------------------------------- the fan (the fluster and fury emotes copy this block)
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


# the snapping / offering hand (her left)
L_HAND = [
    (0.0, REST), (0.12, (0.250, 0.040, 0.745), 'o'),            # a dip before the raise
    (0.30, (0.255, 0.035, 0.915)), (T_SNAP - 0.01, (0.250, 0.055, 0.905)),
    (T_SNAP + 0.06, (0.266, 0.020, 0.930), 'o'),                # the flick
    (T_ROLLED - 0.04, SNAP_UP),                                 # holds while the carpet runs out
    (1.24, IDLE_L), (T_SHUT1 + 0.08, IDLE_L), (T_SHUT1 + 0.22, (0.250, 0.010, 0.800)),
    (2.84, OFFER, 'b'), (3.32, OFFER),
    # two little beckons of the fingertip
    (T_WIGGLE[0], (0.170, 0.135, 0.855), 'o'), (T_WIGGLE[0] + 0.09, (0.165, 0.140, 0.925), 'i'),
    (T_WIGGLE[1], (0.170, 0.135, 0.855), 'o'), (T_WIGGLE[1] + 0.09, (0.165, 0.140, 0.925), 'i'),
    (T_HMPH - 0.02, OFFER), (T_HMPH + 0.12, (0.240, 0.010, 0.830)), (T_CATCH, (0.250, -0.010, 0.800)),
    # flailing: up and around
    (T_CATCH + 0.10, (0.255, 0.070, 0.925), 'o'), (T_CATCH + 0.22, (0.262, -0.050, 0.900)),
    (T_CATCH + 0.33, (0.270, 0.040, 0.760)), (T_FAN2 + 0.08, (0.250, 0.010, 0.790)),
    (T_FRONT, IDLE_L), (5.50, IDLE_L), (5.92, REST)]

# the fan hand (her right)
R_HAND = [
    (0.0, REST), (0.40, (0.262, 0.000, 0.780)), (0.90, (0.262, 0.000, 0.780)),
    (T_FAN_IN, FAN_READY, 'o'), (T_OPEN0, FAN_READY), (T_OPEN1 + 0.04, COVER, 'b'), (T_SHUT0, COVER),
    (T_SHUT1 + 0.18, POINT, 'b'), (T_HMPH, POINT), (T_HMPH + 0.14, (0.235, 0.060, 0.830)),
    (T_CATCH, (0.250, 0.020, 0.830)),
    (T_CATCH + 0.11, (0.258, -0.040, 0.915), 'o'), (T_CATCH + 0.24, (0.262, 0.065, 0.880)),
    (T_FAN2, COVER), (T_ROLL0 + 0.18, COVER), (T_FAN_OFF - 0.04, (0.245, 0.045, 0.860)),
    (5.92, REST)]


def flutter(t):
    """-1..1 while she fans herself."""
    w = rc.ramp(t, T_FAN2 + 0.06, T_FAN2 + 0.18) * (1.0 - rc.ramp(t, T_ROLL0 + 0.06, T_ROLL0 + 0.22))
    return w * math.sin((t - T_FAN2) * 2 * math.pi * 4.4)


def hands_at(t):
    left = track(t, L_HAND)
    right = track(t, R_HAND)
    # 1: the raise follows Mixamo "1H Cast Spell" (its right arm, mirrored onto her left)
    c = CLIPS.get("RaiseHand_Cast1H")
    if c:
        w = rc.ramp(t, 0.06, 0.14) * (1.0 - rc.ramp(t, 0.26, 0.34))
        if w > 0:
            src = c.hands(rc.span(9, 23, (t - 0.06) / 0.26))["R"]
            left = tuple(rc.lerp(a, b, w) for a, b in zip(left, clear_up(src)))
    # 4: the flail takes the arm directions of Mixamo "Edge Slip" when it is there
    c = CLIPS.get("Stumble_EdgeSlip")
    if c:
        w = 0.35 * rc.ramp(t, T_CATCH, T_CATCH + 0.08) * (1.0 - rc.ramp(t, T_CATCH + 0.28, T_FAN2))
        if w > 0:
            src = c.hands(rc.span(c.frames * 0.12, c.frames * 0.62, (t - T_CATCH) / 0.4))
            left = tuple(rc.lerp(a, b, w) for a, b in zip(left, clear_up(src["L"])))
            right = tuple(rc.lerp(a, b, w) for a, b in zip(right, clear_up(src["R"])))
    fl = flutter(t)
    right = (right[0] + 0.008 * fl, right[1], right[2] + 0.010 * fl)
    return in_reach(left), in_reach(right)


def in_reach(h):
    v = Vector(h) - Vector(rc.SHOULDER)
    longest = 0.147 * 1.345
    return h if v.length <= longest else tuple(Vector(rc.SHOULDER) + v * (longest / v.length))


def body(t):
    tilt_fwd = track(t, [
        (0.0, 0.0), (0.12, 2.0), (0.34, -2.5, 'b'), (0.95, -2.5),
        # 2: leans back as the fan opens ...
        (T_OPEN0 - 0.06, 1.5), (T_OPEN1 + 0.14, -7.6, 'b'), (T_SCAN0, -7.2),
        (T_SCAN1, 3.2), (T_SHUT0, 3.0),
        # 3: straightens, bends a touch with each tap, then waits chin up
        (T_SHUT1 + 0.16, 1.0), (T_TAP[0] - 0.10, 0.5), (T_TAP[0], 3.0, 'i'), (T_TAP[0] + 0.11, 0.8),
        (T_TAP[1], 3.4, 'i'), (3.16, -3.0), (T_HMPH - 0.04, -3.0), (T_HMPH + 0.10, -6.5, 'o'),
        (T_TURN0 + 0.10, -2.0), (T_CATCH, 0.0)])
    tilt_side = track(t, [
        (0.0, 0.0), (0.34, -3.0, 'b'), (0.92, -2.6), (1.10, 0.0), (T_OPEN1 + 0.14, 2.5, 'b'), (T_SCAN1, -1.5),
        (T_SHUT1 + 0.16, 0.0), (2.84, -2.0), (3.32, -2.0), (T_HMPH + 0.10, 2.5), (T_CATCH, 0.0)])
    c = CLIPS.get("LookDown_Away")
    if c:
        # 2: the looking-down timing is the chest of Mixamo "Looking Down" (frames 1 - 31), squeezed into -7.2 .. +3.2
        w = rc.ramp(t, T_SCAN0 - 0.06, T_SCAN0 + 0.06) * (1.0 - rc.ramp(t, T_SCAN1 - 0.04, T_SCAN1 + 0.08))
        if w > 0:
            u = (c.lean(rc.span(1, 31, (t - T_SCAN0) / (T_SCAN1 - T_SCAN0)))[0] + 6.0) / 16.5
            tilt_fwd = rc.lerp(tilt_fwd, rc.lerp(-7.2, 3.2, min(max(u, 0.0), 1.0)), w)
    # 3 -> 4: turns away (counter-clockwise, her back to us), comes round again as if nothing happened
    yaw = track(t, [
        (0.0, 0.0), (T_HMPH, 0.0), (T_TURN0, -12.0), (T_TURN1, 138.0), (T_CATCH + 0.10, 152.0, 'o'),
        (T_FAN2 - 0.04, 140.0), (T_FRONT, -5.0), (T_FRONT + 0.18, 0.0)])
    # glides back with the turn (toward the near end of the carpet) and returns
    fwd = track(t, [(0.0, 0.0), (T_TURN0, 0.0), (T_CATCH, -0.11, 'i'), (T_CATCH + 0.14, -0.17, 'o'),
                    (T_FAN2, -0.12), (T_FRONT, 0.0)])
    x = track(t, [(0.0, 0.0), (T_TURN0, 0.0), (T_CATCH, 0.08), (T_CATCH + 0.14, 0.13, 'o'), (T_FAN2, 0.08), (T_FRONT, 0.0)])
    squash = track(t, [
        (0.0, 0.0), (0.12, 0.03), (0.34, -0.045, 'b'), (0.95, -0.035), (1.10, 0.012), (T_OPEN1 + 0.14, -0.035, 'b'),
        (T_SCAN1, -0.020), (T_SHUT1, 0.02), (T_SHUT1 + 0.18, -0.015), (3.20, -0.035), (T_HMPH + 0.10, -0.060, 'o'),
        (T_TURN0 + 0.08, -0.02), (T_CATCH, 0.0), (T_CATCH + 0.10, -0.055, 'o'), (T_CATCH + 0.24, 0.050),
        (T_FAN2 - 0.02, -0.050, 'b'), (T_FRONT, -0.030), (5.40, -0.035), (5.70, 0.008), (5.94, 0.0)])
    up = 0.008 * rc.bump(t, T_CATCH + 0.02, T_CATCH + 0.22)
    # the trip: lurches the way she was going (world: screen right, a little back, so the close view sees it), then two shrinking swings that overshoot upright
    lurch = track(t, [
        (T_CATCH - 0.02, 0.0), (T_CATCH + 0.12, 12.0, 'o'), (T_CATCH + 0.18, 11.2), (T_CATCH + 0.30, -5.5),
        (T_CATCH + 0.40, 2.6), (T_CATCH + 0.50, -1.0), (T_CATCH + 0.60, 0.0)]) if t > T_CATCH - 0.02 else 0.0
    if lurch:
        a = math.radians(-yaw)
        wx, wy = 0.95, 0.30                                  # world direction of the lurch (+X screen right, +Y behind)
        lx, ly = wx * math.cos(a) - wy * math.sin(a), wx * math.sin(a) + wy * math.cos(a)
        tilt_fwd += lurch * -ly
        tilt_side += lurch * lx
    # tiny rocks: fan snap, landing on the pose, each fanning stroke
    tilt_fwd += 0.8 * rc.settle(t, T_SHUT1, 6.0, 12.0) - 0.5 * flutter(t)
    if t > T_FRONT:
        tilt_side += 1.4 * rc.settle(t, T_FRONT + 0.02, 4.0, 10.0)
    if t >= T_FRONT and t < T_ROLL0 + 0.2:
        tilt_fwd += -3.0 * rc.ramp(t, T_FRONT, T_FRONT + 0.12) * (1.0 - rc.ramp(t, T_ROLL0, T_ROLL0 + 0.2))
    tilt_fwd = min(max(tilt_fwd, -12.0), 12.0)
    tilt_side = min(max(tilt_side, -12.0), 12.0)
    # the tilt pivots on the foot edge of the leaning side (a further pivot makes her look lifted off the floor)
    lean = math.hypot(tilt_fwd, tilt_side)
    reach = rc.FOOT_R * min(lean / 2.0, 1.0) / lean if lean > 1e-6 else 0.0
    pivot = (tilt_side * reach, tilt_fwd * reach)
    left, right = hands_at(t)
    return rc.Body(x=x, fwd=fwd, up=up, yaw=yaw, tilt_fwd=tilt_fwd, tilt_side=tilt_side, pivot=pivot, squash=squash,
                   hands={"L": left, "R": right})


# ---------------------------------------------------------------- scene
R = rc.setup(NAME, floor_ring=False)
for clip_name in ("RaiseHand_Cast1H", "LookDown_Away", "Stumble_EdgeSlip"):
    try_clip(clip_name)
R.bake(body, LENGTH)
scene = R.scene
F = R.f
FRAMES = range(1, R.total + 1)

# cameras: the close view has to hold the lamp overhead and the far end of the carpet
far_view, far_target = None, None
R.frame_stage(look_z=0.95)
far_view = R.cam_views["far"]
centre = Vector((0.0, -0.30, 0.96))
R.target.location = centre
H = rc.HEIGHT
R.cam_views["front34"] = centre + Vector((-H * 1.4, -H * 2.6, H * 0.52)) * 0.87
R.cam_views["far"] = far_view
R.cam.location = R.cam_views["front34"]
CAM = R.cam_views["front34"]
VIEW_DIR = (CAM - centre).normalized()
CAM_RIGHT = Vector((0, 0, 1)).cross(VIEW_DIR).normalized()
CAM_UP = VIEW_DIR.cross(CAM_RIGHT).normalized()


def facing_camera(p, roll=0.0, scale=1.0):
    """Matrix of a flat thing drawn in its local XZ plane, turned to the close camera."""
    M = Matrix((CAM_RIGHT, -VIEW_DIR, CAM_UP)).transposed().to_4x4()
    M = M @ Matrix.Rotation(roll, 4, 'Y') @ Matrix.Diagonal((scale, scale, scale, 1.0))
    M.translation = p
    return M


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


# ---------------------------------------------------------------- 1: the spotlight
def light_on(t):
    """0 / 1: on with the snap, blinks twice when she trips, off at the end."""
    if t < T_SNAP or t >= T_LIGHT_OFF:
        return 0.0
    for a, b in ((T_CATCH + 0.02, T_CATCH + 0.10), (T_CATCH + 0.18, T_CATCH + 0.24)):
        if a <= t < b:
            return 0.0
    return 1.0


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
# two bright edges of the cone, the part that reads against the sky
across = Vector((CAM_RIGHT.x, CAM_RIGHT.y, 0)).normalized()
for s in (1, -1):
    a, b = across * s * 0.58 + Vector((0, 0, 0.012)), across * s * 0.125 + Vector((0, 0, LAMP_Z - 0.08))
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
follow = bpy.data.objects.new("FollowSpot", None)
scene.collection.objects.link(follow)
for o in spot_parts + lamp_parts + [spot_obj]:
    o.parent = follow
for f in FRAMES:
    t = R.t(f)
    rc.key(follow, f, loc=(R.body_at(f).x, -R.body_at(f).fwd, 0))
    on = light_on(t) > 0
    for o in spot_parts:
        rc.key_show(o, f, on)
    for o in lamp_parts:
        rc.key_show(o, f, T_SNAP <= t < T_LIGHT_OFF + 0.06)
    rc.key_glow(LENS, f, 3.0 if on else 0.0)
    spot_light.energy = 75.0 if on else 0.0
    spot_light.keyframe_insert("energy", frame=f)


# ---------------------------------------------------------------- 1 / 5: the red carpet (thin slices so it can wrinkle)
CARPET = rc.mat("Carpet", (0.36, 0.004, 0.012), 0.95)
CARPET_DEEP = rc.mat("CarpetDeep", (0.13, 0.002, 0.006), 0.95)
TRIM = rc.mat("CarpetTrim", (0.80, 0.42, 0.01), 0.45, metallic=0.3, emission=0.12)
SLICES = 76
SLEN = (CARPET_FAR - CARPET_NEAR) / SLICES


def carpet_front(t):
    """How far (fwd) the carpet is laid out at time t."""
    start = -0.05
    if t < T_SNAP:
        return CARPET_NEAR
    if t < T_ROLL0:
        u = min((t - T_SNAP) / (T_ROLLED - T_SNAP), 1.0)
        return rc.lerp(start, CARPET_FAR, 1 - (1 - u) ** 2.2)
    u = min((t - T_ROLL0) / (T_ROLL1 - T_ROLL0), 1.0)
    return rc.lerp(CARPET_FAR, CARPET_NEAR, u * u * (3 - 2 * u))


def wrinkle(fw, t):
    """Height of the ruck the skirt drags up in front of her when she catches on the carpet."""
    k = back_out((t - T_CATCH + 0.03) / 0.10, 2.0) if t > T_CATCH - 0.03 else 0.0
    k *= 1.0 - rc.ramp(t, T_FAN2 + 0.25, T_FAN2 + 0.65)
    if k <= 0:
        return 0.0
    h = 0.0
    for c, w, a in ((0.36, 0.075, 0.135), (0.52, 0.055, 0.065)):
        d = (fw - c) / w
        if abs(d) < 1.0:
            h += a * 0.5 * (1 + math.cos(math.pi * d))
    return h * k


slices = []
for i in range(SLICES):
    fw = CARPET_NEAR + SLEN * (i + 0.5)
    hold = bpy.data.objects.new("Slice%d" % i, None)
    scene.collection.objects.link(hold)
    parts = []
    for n, w, x, m, z in (("C", CARPET_W, 0.0, CARPET, 0.0), ("S0", 0.050, -0.205, CARPET_DEEP, 0.0012),
                          ("S1", 0.050, 0.205, CARPET_DEEP, 0.0012), ("G0", 0.036, -0.262, TRIM, 0.0018),
                          ("G1", 0.036, 0.262, TRIM, 0.0018)):
        o = rc.box("Carpet%s%d" % (n, i), (w, SLEN * 1.30, 0.007), (x, 0, z), m)
        o.parent = hold
        parts.append(o)
    slices.append((fw, hold, parts))
fringe = []
for end, fw in (("Near", CARPET_NEAR - 0.016), ("Far", CARPET_FAR + 0.016)):
    group = [rc.box("Fringe%s%d" % (end, i), (0.020, 0.045, 0.006), (-0.25 + 0.05 * i, -fw, 0.006), TRIM)
             for i in range(11)]
    fringe.append(group)
roll = bpy.data.objects.new("Roll", None)
scene.collection.objects.link(roll)
roll_parts = [rc.cyl("RollBody", 1.0, CARPET_W - 0.03, (0, 0, 0), CARPET, verts=24)]
roll_parts[0].rotation_euler = (0, math.pi / 2, 0)
for s in (1, -1):
    for n, r, d, m in (("Edge", 1.04, 0.040, TRIM), ("Core", 0.40, 0.052, TRIM)):
        o = rc.cyl("Roll%s%d" % (n, s), r, d, (s * (CARPET_W / 2 - 0.005), 0, 0), m, verts=24)
        o.rotation_euler = (0, math.pi / 2, 0)
        roll_parts.append(o)
spoke = rc.box("RollSpoke", (CARPET_W + 0.05, 0.22, 1.5), (0, 0, 0), CARPET_DEEP)   # shows the roll turning
roll_parts.append(spoke)
for o in roll_parts:
    o.parent = roll

for f in FRAMES:
    t = R.t(f)
    front = carpet_front(t)
    shown = T_SNAP <= t < T_ROLL1
    for fw, hold, parts in slices:
        vis = shown and fw <= front + SLEN * 0.5
        z = 0.007 + wrinkle(fw, t)
        slope = (wrinkle(fw + 0.012, t) - wrinkle(fw - 0.012, t)) / 0.024
        rc.key(hold, f, loc=(0, -fw, z), rot=(-math.atan(slope), 0, 0), scale=(1, 1.0 / max(math.cos(math.atan(slope)),
                                                                                           0.35), 1))
        for o in parts:
            rc.key_show(o, f, vis)
    for o in fringe[0]:
        rc.key_show(o, f, shown)
    for o in fringe[1]:
        rc.key_show(o, f, shown and front > CARPET_FAR - 0.02)
    rolling = (T_SNAP <= t < T_ROLLED) or (T_ROLL0 <= t < T_ROLL1)
    left_over = (CARPET_FAR - front) / (CARPET_FAR - CARPET_NEAR)
    r = rc.lerp(0.030, 0.095, max(left_over, 0.0) ** 0.5)
    rc.key(roll, f, loc=(0, -(front + r * 0.6), r + 0.006), rot=(front / 0.055, 0, 0), scale=(1, r, r))
    for o in roll_parts:
        rc.key_show(o, f, rolling)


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
    for f in range(F(t0), F(t0 + dur) + 1):
        u = (f - F(t0)) / max(1, F(t0 + dur) - F(t0))
        s = max(0.05, back_out(u / 0.25, 2.5) * (1.0 - rc.ramp(u, 0.65, 1.0)))
        p = place(f)
        roll_a = 0.9 * u - 0.25
        rc.key_matrix(a, f, facing_camera(p, roll_a, s))
        rc.key_matrix(b, f, facing_camera(p + VIEW_DIR * 0.004, roll_a, s))


def rays(name, t0, dur, place, angles, r0, r1, length, width, material):
    """Short lines bursting out from a point (the snap, a tap, the catch)."""
    for i, deg in enumerate(angles):
        a = math.radians(deg)
        o = flat("%s%d" % (name, i), [(-width * 0.4, 0), (width * 0.4, 0), (width, length), (-width, length)], material)
        show_between([o], t0, t0 + dur)
        for f in range(F(t0), F(t0 + dur) + 1):
            u = (f - F(t0)) / max(1, F(t0 + dur) - F(t0))
            g = rc.lerp(r0, r1, 1 - (1 - u) ** 2)
            p = place(f) + (CAM_RIGHT * math.sin(a) + CAM_UP * math.cos(a)) * g + VIEW_DIR * 0.02
            rc.key_matrix(o, f, facing_camera(p, a, max(0.1, 1.0 - 0.75 * u * u)))


SNAP_M = rc.mat("SnapRay", (1.0, 0.50, 0.02), 0.6, emission=2.2)
DARK_M = rc.mat("CatchRay", (0.10, 0.02, 0.02), 0.9)
rays("Snap", T_SNAP, 0.24, lambda f: hand_world(F(T_SNAP), "L") + Vector((0, 0, 0.03)),
     (-72, -36, 0, 36, 72, 108), 0.11, 0.17, 0.085, 0.014, SNAP_M)
glint("SnapStar", T_SNAP, 0.26, lambda f: hand_world(F(T_SNAP), "L") + Vector((0, 0, 0.04)) + VIEW_DIR * 0.10, 0.10)


def eye_place(f):
    # just above the fan, at the outer corner of her right eye
    return R.body_at(f).matrix() @ Vector((-0.195, -0.240, 1.270))


glint("EyeGlint", T_GLINT, 0.46, eye_place, 0.125)
glint("HandGlint", T_HGLINT, 0.40, lambda f: hand_world(f, "L") + Vector((0, 0, 0.095)) + VIEW_DIR * 0.12, 0.11)
for k, tw in enumerate(T_WIGGLE):       # "tik, tik": two little strokes over the fingertip
    rays("Tik%d" % k, tw + 0.09, 0.15, lambda f: hand_world(f, "L"), (-28, 8, 44), 0.115, 0.15, 0.050, 0.011, SNAP_M)


# ---------------------------------------------------------------- 2 - 5: the fan
fan = make_fan("Fan")


def V(x, fwd, up):
    return Vector((x, -fwd, up))


def fan_pose(t, f):
    """(grip, blade direction, front, open) in world space."""
    b = R.body_at(f)
    M = b.matrix()
    rot = M.to_3x3().normalized()
    grip = hand_world(f, "R")
    up_dir, cover_dir = V(-0.10, 0.06, 1.0), V(0.22, 0.25, 1.0)
    front_dir = V(0.0, 1.0, 0.0)
    # local directions (they turn and lean with her)
    if t < T_OPEN0:
        d, n = up_dir, front_dir
        open_ = 0.0
    elif t < T_SHUT0:
        u = back_out((t - T_OPEN0) / (T_OPEN1 + 0.02 - T_OPEN0), 1.4)
        d, n = up_dir.lerp(cover_dir, u), front_dir
        open_ = back_out((t - T_OPEN0) / (T_OPEN1 - T_OPEN0), 2.0)
    else:
        u = rc.ramp(t, T_SHUT1, T_SHUT1 + 0.18)
        d, n = cover_dir, front_dir
        open_ = 1.0 - rc.ramp(t, T_SHUT0, T_SHUT1) ** 0.7
        if u > 0:
            tip = M.inverted() @ V(0.0, CUSHION_F, 0.12)
            here = M.inverted() @ grip
            aim = (tip - here).normalized()
            d = cover_dir.normalized().lerp(aim, back_out((t - T_SHUT1) / 0.18, 1.5))
            n = front_dir.lerp(Vector((0, 0, 1)), u)
        # two taps: the end of the fan lifts and drops onto the spot
        lift = 0.0
        for tap in T_TAP:
            lift += 0.42 * rc.ramp(t, tap - 0.15, tap - 0.05) * (1.0 - rc.ramp(t, tap - 0.05, tap) ** 2)
        d = d.normalized() + Vector((0, 0, lift))
        # 4: the arm swings it away as she turns and trips, then it opens again to fan herself
        u = rc.ramp(t, T_HMPH, T_TURN0 + 0.10)
        if u > 0:
            d = d.normalized().lerp(V(-0.62, 0.20, 0.75).normalized(), u)
            n = n.lerp(front_dir, u)
        u = rc.ramp(t, T_FAN2 - 0.06, T_FAN2 + 0.10)
        if u > 0:
            fl = flutter(t)
            fan_dir = V(0.22 + 0.05 * fl, 0.25 + 0.14 * fl, 1.0)
            d = d.normalized().lerp(fan_dir.normalized(), u)
            open_ = back_out((t - T_FAN2) / 0.13, 2.0) if t >= T_FAN2 else 0.0
        if t > T_ROLL0 + 0.18:                               # 5: folds, then it is gone
            shut = rc.ramp(t, T_ROLL0 + 0.18, T_ROLL0 + 0.30)
            open_ *= 1.0 - shut
            d = d.normalized().lerp(up_dir.normalized(), rc.ramp(t, T_ROLL0 + 0.22, T_FAN_OFF))
    return grip, rot @ d, rot @ n, open_


for f in FRAMES:
    t = R.t(f)
    grip, d, n, open_ = fan_pose(t, f)
    key_fan(fan, f, fan_matrix(grip, d, n), open_, T_FAN_IN <= t < T_FAN_OFF)
glint("FanIn", T_FAN_IN, 0.18, lambda f: hand_world(f, "R") + Vector((0, 0, 0.20)) + VIEW_DIR * 0.10, 0.09)
glint("FanOut", T_FAN_OFF, 0.20, lambda f: hand_world(F(T_FAN_OFF), "R") + Vector((0, 0, 0.12)) + VIEW_DIR * 0.10, 0.09)


# ---------------------------------------------------------------- 3: the golden cushion at the end of the carpet
CUSHION = rc.mat("Cushion", (0.75, 0.33, 0.004), 0.5, emission=0.08, metallic=0.25)
CUSHION_TOP = rc.mat("CushionTop", (1.0, 0.55, 0.02), 0.5, emission=0.18)
TASSEL = rc.mat("Tassel", (0.55, 0.20, 0.003), 0.6, emission=0.08)
cushion = bpy.data.objects.new("Cushion", None)
scene.collection.objects.link(cushion)


def pillow(name, half, height, z0, material, n=16):
    """A square cushion: thick in the middle, pinched at the edges, corners pulled out."""
    verts, faces = [], []
    for side in (1, -1):
        for j in range(n + 1):
            for i in range(n + 1):
                u, v = i / n * 2 - 1, j / n * 2 - 1
                puff = max(0.0, (1 - u ** 4) * (1 - v ** 4)) ** 0.45
                pull = 1.0 - 0.10 * (1 - u * u) * v * v
                pull2 = 1.0 - 0.10 * (1 - v * v) * u * u
                verts.append((u * half * pull, v * half * pull2, z0 + side * height * 0.5 * puff))
    k = (n + 1) * (n + 1)
    for s in (0, 1):
        for j in range(n):
            for i in range(n):
                a = s * k + j * (n + 1) + i
                q = (a, a + 1, a + n + 2, a + n + 1)
                faces.append(q if s == 0 else q[::-1])
    o = rc.mesh_from(name, verts, faces, material)
    for p in o.data.polygons:
        p.use_smooth = True
    return o


cush_parts = [pillow("Pillow", 0.20, 0.135, 0.068, CUSHION),
              pillow("PillowTop", 0.115, 0.028, 0.132, CUSHION_TOP),
              rc.ball("PillowButton", 0.030, (0, 0, 0.150), TASSEL)]
for sx in (1, -1):
    for sy in (1, -1):
        cush_parts.append(rc.ball("Tas%d%d" % (sx, sy), 0.034, (sx * 0.205, sy * 0.205, 0.068), TASSEL))
        cush_parts.append(rc.cyl("TasT%d%d" % (sx, sy), 0.030, 0.062, (sx * 0.222, sy * 0.222, 0.035), TASSEL,
                                 cone_top=0.006))
for o in cush_parts:
    o.parent = cushion
show_between(cush_parts, T_CUSHION, T_CUSHION_OFF + 0.10)
for f in FRAMES:
    t = R.t(f)
    s = back_out((t - T_CUSHION) / 0.18, 3.0) if t >= T_CUSHION else 0.05
    s *= 1.0 - rc.ramp(t, T_CUSHION_OFF, T_CUSHION_OFF + 0.10)
    hop = rc.hop(t, T_CUSHION + 0.04, T_CUSHION + 0.22, 0.07)
    rc.key(cushion, f, loc=(0, -CUSHION_F, 0.010 + hop), scale=max(0.05, s))
CUSH_C = Vector((0, -CUSHION_F, 0.14))
rays("Pong", T_CUSHION, 0.30, lambda f: CUSH_C, (-80, -45, -12, 20, 52, 82), 0.20, 0.32, 0.085, 0.015, SNAP_M)
for k, (dx, dz) in enumerate(((-0.24, 0.20), (0.20, 0.27), (0.02, 0.36))):
    glint("CushStar%d" % k, T_CUSHION + 0.04 + 0.07 * k, 0.34,
          lambda f, p=CUSH_C + CAM_RIGHT * dx + Vector((0, 0, dz)): p, 0.070)
glint("CushGone", T_CUSHION_OFF + 0.06, 0.20, lambda f: CUSH_C + Vector((0, 0, 0.05)), 0.12)


# ---------------------------------------------------------------- 4: the catch - lines at the ruck and one sweat drop
def ruck_place(sign):
    return lambda f: Vector((sign * 0.29, -0.37, 0.10))


rays("CatchR", T_CATCH, 0.26, ruck_place(-1), (-95, -60, -25), 0.07, 0.17, 0.090, 0.016, DARK_M)
rays("CatchL", T_CATCH, 0.26, ruck_place(1), (25, 60, 95), 0.07, 0.17, 0.090, 0.016, DARK_M)

SWEAT = rc.mat("Sweat", (0.16, 0.48, 1.0), 0.25, emission=0.9)
SWEAT_HI = rc.mat("SweatHi", (0.9, 0.97, 1.0), 0.3, emission=1.6)


def drop_shape(name, r, material):
    pts = [(0.0, r * 2.3)]
    for i in range(13):
        a = math.radians(50 + i * (260 / 12))
        pts.append((r * math.sin(a), r * math.cos(a)))
    return flat(name, pts, material)


sweat = drop_shape("SweatDrop", 0.078, SWEAT)
sweat_rim = drop_shape("SweatRim", 0.094, rc.mat("SweatRimM", (0.01, 0.05, 0.22), 0.8))
sweat_hi = flat("SweatShine", [(0.012 * math.sin(i * math.pi / 5) - 0.022,
                                0.022 * math.cos(i * math.pi / 5) - 0.004) for i in range(10)], SWEAT_HI)
T_SWEAT0, T_SWEAT1 = T_CATCH + 0.06, T_CATCH + 0.78
show_between([sweat, sweat_hi, sweat_rim], T_SWEAT0, T_SWEAT1)
for f in range(F(T_SWEAT0), F(T_SWEAT1) + 1):
    t = R.t(f)
    b = R.body_at(f)
    u = (t - T_SWEAT0) / (T_SWEAT1 - T_SWEAT0)
    s = back_out((t - T_SWEAT0) / 0.10, 2.5) * (1.0 - rc.ramp(t, T_SWEAT1 - 0.10, T_SWEAT1))
    p = Vector((b.x, -b.fwd, 1.50 - 0.20 * u * u)) + CAM_RIGHT * -0.43 + VIEW_DIR * 0.10
    M = facing_camera(p, -0.35, max(0.05, s))
    rc.key_matrix(sweat, f, M)
    rc.key_matrix(sweat_rim, f, facing_camera(p - VIEW_DIR * 0.004, -0.35, max(0.05, s)))
    rc.key_matrix(sweat_hi, f, facing_camera(p + VIEW_DIR * 0.004, -0.35, max(0.05, s)))


# ---------------------------------------------------------------- numeric check of every frame
def check():
    dg = bpy.context.evaluated_depsgraph_get()
    low, low_f, far, turn, prev, tilt, tilt_t = 1.0, 0, 0.0, 0.0, None, 0.0, 0.0
    for f in FRAMES:
        b = R.body_at(f)
        scene.frame_set(f)
        dg.update()
        ev = R.mesh.evaluated_get(dg)
        me = ev.to_mesh()
        zs = min((ev.matrix_world @ v.co).z for v in me.vertices)
        ev.to_mesh_clear()
        if zs < low:
            low, low_f = zs, f
        far = max(far, math.hypot(b.x, b.fwd))
        if prev is not None:
            turn = max(turn, abs(b.yaw - prev))
        prev = b.yaw
        k = math.hypot(b.tilt_fwd, b.tilt_side)
        if k > tilt:
            tilt, tilt_t = k, R.t(f)
    reach = 0.0
    for f in FRAMES:
        for s, sx in (("L", 1.0), ("R", -1.0)):
            o, fw, u = R.body_at(f).hands.get(s, REST)
            reach = max(reach, (Vector((o, fw, u)) - Vector(rc.SHOULDER)).length / 0.147)
    sink = 0.0
    for f in FRAMES:
        for o, fw, u in R.body_at(f).hands.values():
            sink = max(sink, rc.body_radius(u) + rc.HAND_R * 0.6 - math.hypot(o, fw))
    print("CHECK lowest %.3f (f%d) stray %.3f turn/frame %.1f tilt %.1f at %.2f reach %.2f hand_sink %.3f"
          % (low, low_f, far, turn, tilt, tilt_t, reach, sink))
    # the fan never cuts into the body or goes under the floor
    worst, worst_t, low_fan, top = 0.0, 0.0, 9.0, 0.0
    for f in FRAMES:
        if not T_FAN_IN <= R.t(f) < T_FAN_OFF:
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
                if inside > worst:
                    worst, worst_t = inside, R.t(f)
                if T_OPEN1 <= R.t(f) <= T_SHUT0:
                    top = max(top, q.z)
    print("CHECK fan inside_body %.3f at %.2f lowest %.3f top_while_covering %.3f" % (worst, worst_t, low_fan, top))
    scene.frame_set(1)


check()

STILLS = [0.0, 0.26, 0.38, 0.56, 0.90, 1.10,
          1.20, 1.46, 1.70, 1.94, 2.24, 2.50,
          2.60, 2.66, 2.94, 3.08, 3.24, 3.46,
          3.76, 3.96, 4.12, 4.20, 4.30, 4.40,
          4.66, 5.00, 5.36, 5.56, 5.76, 5.94]
extra = os.environ.get("QSTILLS")
if extra:
    R.finish(stills=[float(v) for v in extra.split(",")], still_views=("front34",), still_size=640, sheet=False)
else:
    R.finish(stills=STILLS)
