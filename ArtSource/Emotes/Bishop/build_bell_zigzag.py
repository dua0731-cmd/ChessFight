# Bishop joy emote "종소리 지그재그" (Docs/Project/EMOTE_SCRIPTS_BISHOP.md section 3.3, PAID dance) - Blender preview.
#
#   blender -b --factory-startup --python build_bell_zigzag.py -- <mode> [out_dir] [views]
#   mode: stills | video | blend | check (bells vs body / floor / each other, drift, loop seam)
#         | fourth (one still of the fourth loop: the double halo)
#         | at (stills at given emote FRAMES, 640 px: -- at <out_dir> front34 8,34,142)
#
# One beat = 0.6 s = 18 frames, one loop = two bars of four beats = 144 frames = 4.8 s. The one-time opening is 34
# frames, so every loop beat falls on frame 16 of a pawn / rook beat (as the queen's waltz does).
# Everything inside the loop is a function of the loop frame only, so loop 2 -> loop 3 is the same as loop 1 -> loop 2.
# Preview: 0.5 s idle, the opening, two loops, the cut (bells, floor and halo go out), standing.
# Every device is a simple stand-in for a Unity effect.

import math, os, random, sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bishop_common as bc
import bpy
from mathutils import Matrix, Vector
from mathutils.kdtree import KDTree

NAME = "bishop_bell_zigzag"
FPS = bc.FPS
BEAT = 18
LOOP = 8 * BEAT           # 144
INTRO = 34
LOOPS = 2
CUT = INTRO + LOOPS * LOOP
BACK = 20                 # frames to settle to the standing pose after the cut
EMOTE_LEN = CUT + 26
APPEAR = 8                # opening frame on which the bells pop into the hands

# the diamond of footprints: (x = his left, fwd). He starts it at its back corner, a little behind the standing spot,
# so that every glide is 0.35 m long and nothing is drawn further than half a step from the spot.
STEP = 0.25               # one chess cell; a glide goes one cell sideways and one forward / back
BACK_FWD = -0.20
HOME = Vector((0.0, BACK_FWD))
P_FL = Vector((STEP, BACK_FWD + STEP))
P_F = Vector((0.0, BACK_FWD + 2 * STEP))
P_FR = Vector((-STEP, BACK_FWD + STEP))
GLIDES = ((0, 14, HOME, P_FL), (18, 32, P_FL, P_F), (36, 50, P_F, P_FR), (54, 65, P_FR, HOME))
STRIKES = {"L": (0, 36, 60), "R": (18, 66)}      # loop frames on which a bell is struck
CLAP = 108
FREEZE = 126
SPIN_A, SPIN_B = 72, 104

random.seed(952)
_argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
MODE = _argv[0] if _argv else "stills"

R = bc.setup(NAME, floor_ring=False)
scene = R.scene
try:
    scene.eevee.taa_render_samples = 24
except AttributeError:
    pass


# ================================================================ curves
def track(x, pts):
    """Smooth piecewise curve through (frame, value) points; flat before the first and after the last. Values may be
    numbers or Vectors."""
    if x <= pts[0][0]:
        return pts[0][1]
    for (a, va), (b, vb) in zip(pts, pts[1:]):
        if x <= b:
            return va + (vb - va) * bc.smooth((x - a) / float(b - a))
    return pts[-1][1]


def V(o, f, u):
    return Vector((o, f, u))


# ================================================================ hands (out, fwd, up) and bell directions
REST = Vector(bc.HAND_REST)
HOLD = V(0.315, 0.060, 0.645)          # holding a bell beside the skirt
RAISE = V(0.300, 0.060, 0.872)         # wound up to strike
STRIKE = V(0.335, 0.095, 0.775)        # the flick down: "땡"
RING = V(0.320, 0.075, 0.830)
SPREAD = V(0.340, 0.015, 0.795)        # bar 2: arms open
WIDE = V(0.318, 0.222, 0.680)          # wind-up for the clash
CLASH = {"L": V(0.255, 0.278, 0.632), "R": V(0.212, 0.278, 0.632)}     # the two bell mouths meet on the middle line
APART = V(0.282, 0.258, 0.612)
APART2 = V(0.255, 0.255, 0.600)
MEET = V(0.081, 0.240, 0.600)          # fingertips together (the balls touch), the bells dangle below in a little V

D_HANG = V(0.20, 0.05, -1.0)
D_FLY = V(0.62, 0.00, -0.78)           # arms open and spinning: the bells fly outward
D_IN = V(-1.0, 0.14, -0.02)             # mouth toward the other bell
D_FRONT = V(-0.10, 0.75, -0.65)        # on the way there: swung round in front, clear of the collar
D_V = V(0.55, 0.50, -0.67)             # dangling under the touching hands, apart from each other


def hand_track(s):
    if s == "L":
        pts = [(0, STRIKE), (5, RING), (15, HOLD), (25, HOLD), (32, RAISE), (36, STRIKE), (42, RING), (50, HOLD),
               (55, RAISE), (60, STRIKE), (65, RING)]
        end = [(FREEZE, MEET), (136, MEET), (142, RAISE), (LOOP, STRIKE)]
    else:
        pts = [(0, HOLD), (7, HOLD), (14, RAISE), (18, STRIKE), (24, RING), (33, HOLD), (55, HOLD), (62, RAISE),
               (66, STRIKE), (70, RING)]
        end = [(FREEZE, MEET), (136, MEET), (LOOP, HOLD)]
    pts += [(78, SPREAD), (98, SPREAD), (103, WIDE), (CLAP, CLASH[s]), (CLAP + 5, APART), (CLAP + 10, APART2)]
    return pts + end


def dir_track(s):
    return [(0, D_HANG), (66, D_HANG), (78, D_FLY), (97, D_FLY), (102, D_FRONT), (CLAP - 2, D_IN), (CLAP + 4, D_IN),
            (CLAP + 13, D_V), (136, D_V), (LOOP, D_HANG)]


H_TRACK = {s: hand_track(s) for s in "LR"}
D_TRACK = {s: dir_track(s) for s in "LR"}


def loop_hand(c, s):
    h = track(c, H_TRACK[s]).copy()
    # round the outside (not through the waist / the other hand) on the way into and out of "fingertips together"
    h += V(0.035, 0.030, 0.0) * bc.bump(c, CLAP + 10, FREEZE)
    h += V(0.040, 0.035, 0.0) * bc.bump(c, 136, 142)
    return h


def swing_of(c, s):
    """Swing of a bell in degrees (positive = mouth out from the body), for the strikes and the jingling."""
    a = 0.0
    for st in STRIKES[s]:
        dt = (c - st) % LOOP
        if dt < 17:
            a += 48.0 * math.exp(-dt / 8.0) * math.sin(2 * math.pi * dt / 8.0) * (1.0 - bc.ramp(dt, 12, 16))
    # "딸랑딸랑": both bells shake while he turns
    w = bc.ramp(c, 72, 78) * (1.0 - bc.ramp(c, 97, 103))
    a += w * 30.0 * math.sin(2 * math.pi * (c - 72) / 6.0 + (0.0 if s == "L" else math.pi))
    # the clash rings on
    if CLAP + 1 < c < FREEZE:
        dt = c - CLAP - 1
        a += 14.0 * math.exp(-dt / 6.0) * math.sin(2 * math.pi * dt / 5.0)
    return a


# ================================================================ the body
def place_of(c):
    for a, b, p, q in GLIDES:
        if c < a:
            return p
        if c <= b + 3:
            u = track(c, [(a, 0.0), (a + 2, 0.06), (b, 1.035), (b + 3, 1.0)])
            return p + (q - p) * u
    return HOME


def spin_of(c):
    """The full turn of bar 2: 0 at the loop start, 360 from its end on, with a wind-up and a soft overshoot."""
    if c < 64:
        return 0.0
    if c < SPIN_A:
        return -16.0 * bc.ramp(c, 64, SPIN_A)
    if c < SPIN_B:
        u = (c - SPIN_A) / float(SPIN_B - SPIN_A)
        u = 0.35 * u + 0.65 * bc.smooth(u)
        return bc.lerp(-16.0, 368.0, u)
    return bc.lerp(368.0, 360.0, bc.ramp(c, SPIN_B, SPIN_B + 7))


def yaw_of(c):
    base = track(c, [(0, 8.0), (10, 22.0), (17, 20.0), (27, -22.0), (35, -20.0), (45, -22.0), (54, -18.0), (63, 18.0),
                     (70, 6.0), (SPIN_B, 0.0), (CLAP, -8.0), (CLAP + 10, -6.0), (FREEZE - 3, -6.0), (FREEZE + 2, -22.0),
                     (137, -22.0), (LOOP, 8.0)])
    return base + spin_of(c)


def loop_body(c):
    """c = 0 .. LOOP-1."""
    p = place_of(c)
    side = track(c, [(0, 0.0), (9, 6.3), (16, 4.5), (27, -6.3), (34, -4.5), (45, -6.3), (53, -3.0), (62, 5.0),
                     (68, -2.0), (79, 9.0), (97, 9.0), (CLAP - 1, 0.0), (FREEZE - 3, 0.0), (FREEZE + 2, 6.9),
                     (FREEZE + 6, 6.3), (137, 6.3), (LOOP, 0.0)])
    lean = track(c, [(0, 0.0), (5, 2.6), (14, -1.2), (18, 0.0), (23, 2.6), (32, -1.2), (36, 0.0), (41, -2.4),
                     (50, 1.2), (54, 0.0), (59, -2.4), (67, 1.0), (72, 0.0), (CLAP - 6, -2.6), (CLAP + 1, 3.4),
                     (CLAP + 9, 0.0), (LOOP, 0.0)])
    squash = track(c, [(0, 0.030), (6, -0.022), (14, 0.028), (17, 0.0), (18, 0.030), (24, -0.022), (32, 0.028),
                       (35, 0.0), (36, 0.030), (42, -0.022), (50, 0.028), (54, -0.025), (57, -0.035), (60, 0.090),
                       (63, -0.042), (66, 0.090), (69, -0.040), (72, 0.035), (78, -0.035), (98, -0.035),
                       (CLAP - 4, -0.065), (CLAP + 1, 0.075), (CLAP + 6, -0.028), (CLAP + 11, 0.0),
                       (FREEZE - 4, -0.030), (FREEZE, 0.040), (FREEZE + 5, -0.008), (FREEZE + 9, 0.0),
                       (137, 0.0), (140, -0.028), (LOOP, 0.030)])
    spinning = bc.ramp(c, SPIN_A, SPIN_A + 6) * (1.0 - bc.ramp(c, SPIN_B - 6, SPIN_B))
    up = 0.020 * spinning
    # pivot on the edge of the foot he leans onto, so the hem does not dip into the floor
    pivot = (0.21 * max(-1.0, min(side / 2.0, 1.0)), 0.18 * max(-1.0, min(lean / 2.0, 1.0)))
    hands = {s: tuple(loop_hand(c, s)) for s in "LR"}
    return bc.Body(x=p.x, fwd=p.y, up=up, yaw=yaw_of(c), tilt_side=side, tilt_fwd=lean, pivot=pivot, squash=squash,
                   hands=hands)


def rest_body():
    return bc.Body(hands={"L": tuple(REST), "R": tuple(REST)})


def intro_body(k):
    """Stand, a beat of looking aside, the bells appear, he shows them, glides back to the corner of the diamond and
    winds up the first strike."""
    first = loop_body(0)
    show = V(0.335, 0.070, 0.800)
    hl = track(k, [(0, REST), (APPEAR - 1, V(0.300, 0.100, 0.660)), (APPEAR + 7, show), (22, show), (29, RAISE),
                   (31, RAISE), (INTRO, STRIKE)])
    hr = track(k, [(0, REST), (APPEAR - 1, V(0.300, 0.100, 0.660)), (APPEAR + 7, show), (22, show), (INTRO - 3, HOLD)])
    fwd = BACK_FWD * bc.ramp(k, 19, 31)
    yaw = track(k, [(0, 0.0), (6, -16.0), (APPEAR + 6, -16.0), (21, 12.0), (INTRO, first.yaw)])
    side = track(k, [(0, 0.0), (6, -3.0), (APPEAR + 7, -5.5), (20, -5.0), (26, 2.0), (INTRO, 0.0)])
    lean = track(k, [(0, 0.0), (19, 0.0), (23, -2.8), (31, 1.6), (INTRO, 0.0)])
    squash = track(k, [(0, 0.0), (APPEAR - 3, 0.050), (APPEAR + 2, -0.060), (APPEAR + 8, 0.012), (16, 0.0),
                       (22, 0.025), (28, -0.020), (INTRO - 4, -0.025), (INTRO, first.squash)])
    pivot = (0.21 * max(-1.0, min(side / 2.0, 1.0)), 0.18 * max(-1.0, min(lean / 2.0, 1.0)))
    return bc.Body(fwd=fwd, yaw=yaw, tilt_side=side, tilt_fwd=lean, pivot=pivot, squash=squash,
                   hands={"L": tuple(hl), "R": tuple(hr)})


def body_k(k):
    """k = frames since the emote started."""
    if k < 0 or k >= EMOTE_LEN:
        return rest_body()
    if k < INTRO:
        return intro_body(k)
    if k < CUT:
        return loop_body((k - INTRO) % LOOP)
    x = (k - CUT) / float(BACK)
    if x >= 1.0:
        return rest_body()
    out = bc.mix(loop_body(0), rest_body(), bc.smooth(x))
    return out


R.bake(lambda t: body_k(int(round(t * FPS))), EMOTE_LEN / float(FPS))
ALL = range(1, R.total + 1)


def K(frame):
    return frame - R.e0


def F(k):
    return R.e0 + k


def loop_c(k):
    """Loop frame, or None outside the loops."""
    return (k - INTRO) % LOOP if INTRO <= k < CUT else None


# ================================================================ camera (needed by the camera-facing effects)
AZ, ELEV, DIST = math.radians(13.0), math.radians(31.0), 4.00
LOOK = Vector((0.0, 0.03, 0.76))
FACE_CAM = Vector((-math.sin(AZ), -math.cos(AZ), 0.0))
CAM_POS = LOOK + FACE_CAM * (DIST * math.cos(ELEV)) + Vector((0, 0, DIST * math.sin(ELEV)))
VIEW = (LOOK - CAM_POS).normalized()
CAM_RIGHT = VIEW.cross(Vector((0, 0, 1))).normalized()
CAM_UP = CAM_RIGHT.cross(VIEW).normalized()
R.frame_stage(look_z=LOOK.z, zoom=1.0)
R.target.location = LOOK
R.cam_views["front34"] = CAM_POS
R.cam_views["far"] = R.cam_views["far"] + Vector((0, LOOK.y, 0))
R.cam.location = CAM_POS


# ================================================================ helpers
def glow(name, color, strength=1.0, alpha=1.0):
    """Flat light: the colour comes from emission only, so the sun and the floor do not wash it out."""
    m = bc.mat(name, color, rough=1.0, emission=strength, alpha=alpha)
    b = bc.bsdf(m)
    b.inputs["Base Color"].default_value = (0, 0, 0, 1)
    b.inputs["Specular IOR Level"].default_value = 0.0
    m.use_backface_culling = False
    return m


_vis = {}


def vis(o, frame, v):
    if _vis.get(o.name) != v:
        if o.name not in _vis and frame != 1:
            bc.key_show(o, 1, not v)
        bc.key_show(o, frame, v)
        _vis[o.name] = v


def flat(name, pts, z, material, loc=(0, 0)):
    o = bc.mesh_from(name, [(x, y, 0.0) for x, y in pts], [tuple(range(len(pts)))], material)
    o.location = (loc[0], loc[1], z)
    o.visible_shadow = False
    return o


def square(name, half, z, material, loc):
    return flat(name, [(-half, -half), (half, -half), (half, half), (-half, half)], z, material, loc)


def world(x, fwd, z=0.0):
    return Vector((x, -fwd, z))


def key_color(m, frame, color):
    e = bc.bsdf(m).inputs["Emission Color"]
    e.default_value = (*color, 1.0)
    e.keyframe_insert("default_value", frame=frame)


# ================================================================ the hand bells
M_BRASS = bc.mat("BellBrass", (0.80, 0.33, 0.012), 0.22, emission=0.10, metallic=0.65)
M_BRASS_RIM = bc.mat("BellRim", (1.0, 0.56, 0.03), 0.22, emission=0.35, metallic=0.5)
M_INSIDE = bc.mat("BellInside", (0.10, 0.045, 0.01), 0.8)
M_HANDLE = bc.mat("BellHandle", bc.PLUM, 0.5, emission=0.15)
GRIP_TOP = 0.092          # from the grip (hand centre) to the top of the bell body: just outside the ball hand


def lathe(name, profile, material, n=24):
    """profile = [(s, r)]: s = distance from the grip toward the mouth (drawn along -Z)."""
    verts, faces = [], []
    for s, r in profile:
        verts += [(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n), -s) for i in range(n)]
    for j in range(len(profile) - 1):
        a, b = j * n, (j + 1) * n
        faces += [(a + i, b + i, b + (i + 1) % n, a + (i + 1) % n) for i in range(n)]
    o = bc.mesh_from(name, verts, faces, material)
    for p in o.data.polygons:
        p.use_smooth = True
    return o


def make_bell(name, size):
    """The big low bell is in the left hand (size 1.22), the small high one in the right (0.90)."""
    h, r = 0.135 * size, 0.088 * size
    prof = [(0.0, 0.004), (0.004, 0.36), (0.12, 0.52), (0.36, 0.60), (0.66, 0.68), (0.84, 0.82), (1.0, 1.0)]
    body = lathe(name, [(GRIP_TOP + a * h, b * r) for a, b in prof], M_BRASS)
    rim = bc.ring(name + "_rim", r * 0.98, 0.008 * size, (0, 0, -(GRIP_TOP + h)), M_BRASS_RIM)
    band = bc.ring(name + "_band", r * 0.63, 0.006 * size, (0, 0, -(GRIP_TOP + h * 0.50)), M_BRASS_RIM)
    inside = lathe(name + "_in", [(GRIP_TOP + h * 0.97, r * 0.94), (GRIP_TOP + h * 0.80, 0.004)], M_INSIDE)
    clap = bc.ball(name + "_clapper", 0.016 * size, (0, 0, -(GRIP_TOP + h - 0.004)), M_INSIDE)
    stick = bc.cyl(name + "_handle", 0.017, GRIP_TOP + 0.085, (0, 0, -(GRIP_TOP - 0.085) / 2.0), M_HANDLE, verts=12)
    knob = bc.ball(name + "_knob", 0.026, (0, 0, 0.092), M_BRASS_RIM)
    o = bc.join([body, rim, band, inside, clap, stick, knob], name)
    bpy.context.scene.cursor.location = (0, 0, 0)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    return o, GRIP_TOP + h, r


BELL = {"L": make_bell("BellLow", 1.22), "R": make_bell("BellHigh", 0.90)}
BELL_M = {}               # (side, frame) -> world matrix


def bell_dir(k, s):
    """Direction grip -> mouth in bishop-local (out, fwd, up), swing included."""
    sw = 0.0
    if k < INTRO:
        d = D_HANG.copy()
        sw = 26.0 * bc.settle(k / 30.0, (APPEAR + 6) / 30.0, 3.5, 5.0) if k >= APPEAR else 0.0
        sw *= 1.0 - bc.ramp(k, INTRO - 8, INTRO - 1)
    elif k < CUT:
        c = (k - INTRO) % LOOP
        d = track(c, D_TRACK[s]).copy()
        sw = swing_of(c, s)
    else:
        d = D_HANG.copy()
    d.normalize()
    if abs(sw) > 1e-4:        # swing: turn in the (out, up) plane
        a = math.radians(sw)
        d = Vector((d.x * math.cos(a) - d.z * math.sin(a), d.y, d.x * math.sin(a) + d.z * math.cos(a)))
    return d


for frame in ALL:
    k = K(frame)
    b = R.body_at(frame)
    for s, sx in (("L", 1.0), ("R", -1.0)):
        o = BELL[s][0]
        sc = 0.0
        if APPEAR <= k < CUT:
            sc = track(k, [(APPEAR, 0.25), (APPEAR + 3, 1.35), (APPEAR + 6, 0.93), (APPEAR + 9, 1.0)])
        elif CUT <= k < CUT + 9:
            sc = track(k, [(CUT, 1.0), (CUT + 2, 1.12), (CUT + 9, 0.05)])
        vis(o, frame, sc > 0.0)
        if sc <= 0.0:
            continue
        h = b.hands.get(s) or tuple(REST)
        grip = b.matrix() @ Vector((sx * h[0], -h[1], h[2]))
        d = bell_dir(k, s)
        dw = Matrix.Rotation(math.radians(b.yaw), 3, 'Z') @ Vector((sx * d.x, -d.y, d.z))
        rot = Vector((0, 0, -1)).rotation_difference(dw.normalized())
        m = Matrix.Translation(grip) @ rot.to_matrix().to_4x4() @ Matrix.Diagonal((sc, sc, sc, 1.0))
        bc.key_matrix(o, frame, m)
        BELL_M[(s, frame)] = m


def mouth_of(s, frame):
    return BELL_M[(s, frame)] @ Vector((0, 0, -BELL[s][1]))


# ================================================================ the check stage (black and white light)
M_WHITE = glow("CellWhite", bc.CHECK_WHITE, 0.95)
M_BLACK = glow("CellBlack", bc.CHECK_BLACK, 1.0)
M_EDGE = glow("StageEdge", (0.40, 0.16, 0.85), 1.0)
cells = []                # (object, delay)
CENTRE = Vector((0.0, BACK_FWD + 0.5 * STEP))
for i in range(-3, 4):
    for j in range(-2, 4):
        if abs(i) == 3 and j in (-2, 3):
            continue
        p = world(i * STEP, BACK_FWD + j * STEP)
        white = (i + j) % 2 != 0                 # the corners of the diamond (i + j even) are all the dark colour
        o = square("Stage_%d_%d" % (i + 3, j + 2), STEP * 0.485, 0.004, M_WHITE if white else M_BLACK, (p.x, p.y))
        edge = square("StageEdge_%d_%d" % (i + 3, j + 2), STEP * 0.515, 0.003, M_EDGE, (p.x, p.y))
        dist = (Vector((i * STEP, BACK_FWD + j * STEP)) - CENTRE).length
        cells += [(o, int(round(dist * 9.0))), (edge, int(round(dist * 9.0)))]

for o, delay in cells:
    bc.key_show(o, 1, False)
    on = F(APPEAR + 2 + delay)
    bc.key_show(o, on, True)
    for frame, s in ((on, 0.15), (on + 4, 1.10), (on + 6, 1.0), (F(CUT), 1.0), (F(CUT) + 3, 1.0)):
        bc.key(o, frame, scale=(s, s, 1.0))
    out = F(CUT + 12 - min(delay, 8))
    bc.key(o, out, scale=(0.001, 0.001, 1.0))
    bc.key_show(o, out + 1, False)


# ---- stepped cells (always the same colour), the footprints that draw the diamond, and the X
FILL, PALE = (0.30, 0.035, 0.85), (0.50, 0.16, 1.0)
PRINT, PRINT_PALE = (0.90, 0.02, 0.75), (1.0, 0.30, 0.90)


def floor_light(name, half, z, loc, fn, yaw=0.0, fill=FILL, pale=PALE):
    """A violet light patch: fn(loop frame) -> (size, glow, whiten)."""
    m = glow(name, fill, 1.0)
    o = square(name, half, z, m, (loc.x, loc.y))
    o.rotation_euler = (0, 0, yaw)
    for frame in ALL:
        c = loop_c(K(frame))
        s, g, w = (0.0, 0.0, 0.0) if c is None else fn(c)
        vis(o, frame, s > 0.01)
        if s <= 0.01:
            continue
        bc.key(o, frame, scale=(s, s, 1.0))
        bc.key_glow(m, frame, g)
        key_color(m, frame, tuple(bc.lerp(fill[i], pale[i], w) for i in range(3)))
    return o


DIAMOND_FLASH = 68


def stepped(on):
    def fn(c):
        if not on <= c < 96:
            return (0.0, 0.0, 0.0)
        pop = track(c - on, [(0, 0.35), (3, 1.16), (6, 1.0)])
        f = bc.pulse(c, DIAMOND_FLASH, 2, 9)
        s = pop * (1.0 + 0.24 * f) * (1.0 - bc.ramp(c, 82, 96))
        return (s, 1.05 + 0.9 * f + 0.8 * bc.pulse(c, on, 1, 6), f)
    return fn


# landing frames: front-left, front, front-right, home
for n, (p, on) in enumerate(((P_FL, 12), (P_F, 30), (P_FR, 48), (HOME, 62))):
    w = world(p.x, p.y)
    floor_light("Stepped%d" % n, STEP * 0.47, 0.0072, w, stepped(on))
for n, (a, b, p, q) in enumerate(GLIDES):
    for j, u in enumerate((0.20, 0.40, 0.60, 0.80)):
        pos = p.lerp(q, u)
        floor_light("Print%d_%d" % (n, j), 0.040, 0.0092, world(pos.x, pos.y),
                    stepped(a + 2 + int(round(u * (b - a - 2)))), yaw=math.radians(45), fill=PRINT, pale=PRINT_PALE)


def cross_cell(k):
    def fn(c):
        on = FREEZE + 2 * k
        if not on <= c < LOOP - 2:
            return (0.0, 0.0, 0.0)
        f = bc.pulse(c, FREEZE + 4, 2, 9)
        s = track(c - on, [(0, 0.35), (2, 1.14), (4, 1.0)]) * (1.0 + 0.12 * f) * (1.0 - bc.ramp(c, 136 - k, LOOP - 2))
        return (s, 1.15 + 0.7 * f, 0.25 * f)
    return fn


# the X lies flat on the board, centred where he stands, two cells out on each diagonal
for k, sx, sy in [(0, 0, 0)] + [(k, sx, sy) for k in (1, 2) for sx in (1, -1) for sy in (1, -1)]:
    w = world(sx * k * STEP, BACK_FWD + sy * k * STEP)
    floor_light("Cross_%d_%d_%d" % (k, sx + 1, sy + 1), STEP * 0.47, 0.0082, w, cross_cell(k))


# ================================================================ the halo: slow turn, mirror-ball spin, flash
def halo_speed(c):
    """degrees per frame (before the mirror-ball part is scaled to make a loop a whole number of turns)."""
    return bc.ramp(c, SPIN_A - 4, SPIN_A + 6) * (1.0 - bc.ramp(c, SPIN_B - 4, SPIN_B + 14))


SLOW = 2.0
_FAST = (720.0 - SLOW * LOOP) / sum(halo_speed(c) for c in range(LOOP))
_ANGLE = [0.0]
for c in range(LOOP):
    _ANGLE.append(_ANGLE[-1] + SLOW + _FAST * halo_speed(c))


def halo_angle(k):
    if k < INTRO:
        return SLOW * (k - INTRO)
    return _ANGLE[(k - INTRO) % LOOP] if k < CUT else SLOW * (k - CUT)


def halo_scale(k):
    if k < APPEAR + 6:
        return 0.0
    if k < INTRO:
        return track(k, [(APPEAR + 6, 0.2), (APPEAR + 10, 1.30), (APPEAR + 14, 0.94), (APPEAR + 17, 1.0)])
    if k >= CUT:
        return track(k, [(CUT, 1.0), (CUT + 3, 1.15), (CUT + 10, 0.0)])
    c = (k - INTRO) % LOOP
    return 1.0 + 0.32 * bc.pulse(c, FREEZE, 2, 10) + 0.10 * bc.pulse(c, SPIN_A, 4, 30)


def halo_glow(k):
    c = loop_c(k)
    if c is None:
        return 1.0 + 1.2 * bc.pulse(k, APPEAR + 6, 3, 10)
    g = 0.8 + 0.30 * halo_speed(c) + 2.6 * bc.pulse(c, FREEZE, 2, 11)
    for st in STRIKES["L"] + STRIKES["R"]:
        g += 0.5 * bc.pulse(c, st, 1, 7)
    return g


HALO = bc.Halo("Halo")
# mirror chips riding the ring: without them a turning ring looks still
M_CHIP = [glow("ChipWhite", (1.0, 0.95, 0.75), 2.2), glow("ChipRose", (1.0, 0.16, 0.50), 1.6),
          glow("ChipSky", (0.08, 0.55, 1.0), 1.7)]


def octa(name, r, h, material):
    verts = [(0, 0, h), (r, 0, 0), (0, r, 0), (-r, 0, 0), (0, -r, 0), (0, 0, -h)]
    faces = [(0, 1, 2), (0, 2, 3), (0, 3, 4), (0, 4, 1), (5, 2, 1), (5, 3, 2), (5, 4, 3), (5, 1, 4)]
    o = bc.mesh_from(name, verts, faces, material)
    o.visible_shadow = False
    return o


N_CHIPS = 12
chips = [octa("Chip%d" % i, 0.030, 0.040, M_CHIP[i % 3]) for i in range(N_CHIPS)]
HALO_POS = {}


def halo_centre(body):
    top = bc.head_pos(body)
    return Vector((top.x, top.y, bc.HALO_Z + (top.z - bc.TOP_Z)))


for frame in ALL:
    k = K(frame)
    b = R.body_at(frame)
    sc = halo_scale(k)
    ang = halo_angle(k)
    HALO.key(frame, b, "gold" if sc > 0.001 else None, scale=sc, glow=halo_glow(k), spin=ang % 360.0)
    centre = halo_centre(b)
    HALO_POS[frame] = (centre, sc, ang)
    for i, o in enumerate(chips):
        vis(o, frame, sc > 0.05)
        if sc <= 0.05:
            continue
        a = math.radians(ang + i * 360.0 / N_CHIPS)
        p = centre + Vector((math.cos(a), math.sin(a), 0.0)) * (HALO.radius + 0.004) * sc
        bc.key(o, frame, loc=p, rot=(0, 0, a), scale=sc)

# ================================================================ what rains from the halo: music notes
# (the user's choice, 2026-11-29: the coloured light pieces looked like party confetti)
M_DROP = [glow("DropGold", (1.0, 0.36, 0.0), 1.1), glow("DropViolet", (0.30, 0.02, 0.95), 1.2),
          glow("DropIvory", (1.0, 0.88, 0.55), 1.4)]


def note(name, n):
    """An eighth note about 0.12 m tall, flat side toward -Y, origin near its middle."""
    m = M_DROP[n % 3]
    head = bc.ball(name, 0.030, (-0.018, 0, -0.045), m)
    head.scale = (1.15, 0.55, 0.85)
    parts = [head, bc.box(name + "_stem", (0.010, 0.010, 0.115), (0.013, 0, 0.010), m),
             bc.mesh_from(name + "_flag", [(0.013, 0, 0.068), (0.055, 0, 0.034), (0.052, 0, 0.000),
                                           (0.040, 0, 0.026), (0.013, 0, 0.040)], [(0, 1, 2, 3, 4)], m)]
    o = bc.join(parts, name)
    bpy.context.scene.cursor.location = (0, 0, 0)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    o.visible_shadow = False
    return o


def falling_notes(tag, emits, size=1.15, extra_spin=0.0):
    """emits = [(loop frame, angle, reach, life)]: a note thrown off the halo that arcs outward and down. It keeps its
    face to the camera and only sways, so it stays readable."""
    for n, (e, a, reach, life) in enumerate(emits):
        o = note("%s%d" % (tag, n), n)
        start = HALO_POS[F(INTRO + e)][0]
        for frame in ALL:
            c = loop_c(K(frame))
            on = c is not None and e <= c < e + life
            vis(o, frame, on)
            if not on:
                continue
            u = (c - e) / float(life)
            aa = a + extra_spin * u
            r = HALO.radius + (reach - HALO.radius) * bc.smooth(u * 0.9 + 0.1 * u * u)
            z = bc.lerp(start.z, 0.08, u * u) + 0.20 * math.sin(math.pi * u) * (1.0 - u)
            p = Vector((start.x + r * math.cos(aa), start.y + r * math.sin(aa), z))
            s = bc.ramp(u, -0.05, 0.12) * (1.0 - bc.ramp(u, 0.80, 1.0))
            bc.key(o, frame, loc=p, rot=(0.0, 0.40 * math.sin(c * 0.33 + n), -AZ), scale=max(s * size, 0.01))


rnd = random.Random(11)
steps = []
for e in (12, 30, 48, 62):                      # a few on every landing
    for j in range(3):
        steps.append((e, rnd.uniform(0, math.tau), rnd.uniform(0.35, 0.62), rnd.randint(19, 24)))
falling_notes("StepNote", steps, 1.0)
shower = []
for n in range(40):                             # the mirror-ball beats of bar 2: a downpour of notes
    e = SPIN_A + int(round(n * 31.0 / 40.0))
    shower.append((e, n * 2.39996 + rnd.uniform(-0.2, 0.2), rnd.uniform(0.48, 1.02), rnd.randint(20, 28)))
falling_notes("Shower", shower, 1.25, extra_spin=1.4)


# ================================================================ strikes, the clash, sparkles
def cam_ring(name, radius, minor, material, a0=0.0, a1=math.tau):
    """A ring (or an arc of it) facing the camera."""
    n = 40
    verts, faces = [], []
    for i in range(n + 1):
        a = bc.lerp(a0, a1, i / float(n))
        d = CAM_RIGHT * math.cos(a) + CAM_UP * math.sin(a)
        w = minor if a1 - a0 >= math.tau - 1e-3 else minor * math.sin(math.pi * (0.08 + 0.84 * i / float(n)))
        verts += [tuple(d * (radius - w)), tuple(d * (radius + w))]
    for i in range(n):
        faces.append((2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2))
    o = bc.mesh_from(name, verts, faces, material)
    o.visible_shadow = False
    return o


def burst(o, frames_scales, pos):
    bc.key_show(o, 1, False)
    first, last = frames_scales[0][0], frames_scales[-1][0]
    bc.key_show(o, first, True)
    for frame, s in frames_scales:
        bc.key(o, frame, loc=pos, scale=s)
    bc.key_show(o, last + 1, False)


M_LOW = glow("NoteLow", (1.0, 0.25, 0.0), 1.1)       # the low bell's voice
M_HIGH = glow("NoteHigh", (0.0, 0.25, 1.0), 1.2)    # the high bell's
for n in range(LOOPS):
    for s, sx in (("L", 1.0), ("R", -1.0)):
        for j, st in enumerate(STRIKES[s]):
            f0 = F(INTRO + n * LOOP + st + 1)
            pos = mouth_of(s, f0) + FACE_CAM * 0.12
            low = s == "L"
            # arcs on the outer side of the bell: two wide ones for the low note, three tight ones for the high one
            screen_side = 0.0 if sx * CAM_RIGHT.x > 0 else math.pi
            for q, rad in enumerate((0.145, 0.215) if low else (0.105, 0.150, 0.195)):
                o = cam_ring("Note%d%s%d_%d" % (n, s, j, q), rad, 0.019 if low else 0.012, M_LOW if low else M_HIGH,
                             screen_side - 0.85, screen_side + 0.85)
                f = f0 + q * 2
                burst(o, ((f, 0.55), (f + 3, 1.05), (f + 7, 1.25), (f + 9, 0.6)), pos)

# the clash: a ring of light from where the two mouths meet, with short rays
M_CLASH = glow("ClashRing", (1.0, 0.36, 0.0), 1.2)
M_CLASH_W = glow("ClashCore", (1.0, 0.96, 0.78), 2.6)
for n in range(LOOPS):
    f0 = F(INTRO + n * LOOP + CLAP)
    at = (mouth_of("L", f0) + mouth_of("R", f0)) * 0.5 + FACE_CAM * 0.14
    burst(cam_ring("Clash%d" % n, 1.0, 0.055, M_CLASH),
          tuple((f0 + d, s) for d, s in ((0, 0.06), (3, 0.20), (7, 0.32), (11, 0.40), (14, 0.44))), at)
    burst(cam_ring("ClashIn%d" % n, 1.0, 0.030, M_CLASH_W),
          tuple((f0 + d, s) for d, s in ((1, 0.04), (4, 0.13), (8, 0.19), (10, 0.21))), at)
    for j in range(8):
        a = j * math.pi / 4 + 0.39
        d = CAM_RIGHT * math.cos(a) + CAM_UP * math.sin(a)
        side = d.cross(VIEW).normalized()
        o = bc.mesh_from("Ray%d_%d" % (n, j), [tuple(side * -0.004), tuple(d * 0.09 + side * -0.016),
                                               tuple(d * 0.17), tuple(d * 0.09 + side * 0.016)], [(0, 1, 2, 3)],
                         M_CLASH_W)
        o.visible_shadow = False
        bc.key_show(o, 1, False)
        bc.key_show(o, f0, True)
        for dk, dist, s in ((0, 0.04, 0.9), (2, 0.14, 1.25), (5, 0.24, 0.9), (8, 0.31, 0.001)):
            bc.key(o, f0 + dk, loc=at + d * dist, scale=s)
        bc.key_show(o, f0 + 9, False)


def star(name, radius, material):
    verts = [(0, 0, 0)]
    for j in range(8):
        a = j * math.pi / 4
        r = radius if j % 2 == 0 else radius * 0.17
        verts.append(tuple(CAM_RIGHT * (math.sin(a) * r) + CAM_UP * (math.cos(a) * r)))
    o = bc.mesh_from(name, verts, [(0, 1 + j, 1 + (j + 1) % 8) for j in range(8)], material)
    o.visible_shadow = False
    return o


def glint(tag, k, pos, size):
    o = star(tag, size, M_CLASH_W)
    burst(o, ((F(k), 0.3), (F(k) + 3, 1.25), (F(k) + 6, 0.7), (F(k) + 10, 0.05)), pos)


for s in "LR":                                          # the bells pop into the hands
    glint("Appear" + s, APPEAR, BELL_M[(s, F(APPEAR + 4))].translation + FACE_CAM * 0.20, 0.17)
for n in range(LOOPS):                                   # the halo flashes when he freezes
    base = INTRO + n * LOOP + FREEZE
    centre = HALO_POS[F(base)][0]
    glint("Flash%d" % n, base, centre + FACE_CAM * 0.22, 0.30)
    for j, (dx, dz, d) in enumerate(((-0.30, 0.02, 3), (0.32, -0.03, 5), (0.12, 0.17, 7))):
        glint("Flash%d_%d" % (n, j), base + d, centre + CAM_RIGHT * dx + CAM_UP * dz, 0.09)


# ================================================================ the fourth loop (one still)
def fourth_still():
    """Fourth loop, mirror-ball beat: a second halo turning the other way and twice as many flecks."""
    frame = F(INTRO + LOOP + SPIN_A + 22)
    b = R.body_at(frame)
    k = K(frame)
    centre, sc, ang = HALO_POS[frame]
    second = bc.Halo("Halo2", radius=0.275, thickness=0.022)
    second.key(frame, b, "gold", scale=sc, glow=halo_glow(k), spin=-ang % 360.0, z=centre.z + 0.085, lean=(5.0, -6.0))
    tilt = Matrix.Rotation(math.radians(5.0), 3, 'X') @ Matrix.Rotation(math.radians(-6.0), 3, 'Y')
    for i in range(16):
        a = math.radians(-ang + i * 22.5)
        o = octa("Chip2_%d" % i, 0.030, 0.040, M_CHIP[(i + 1) % 3])
        o.location = centre + Vector((0, 0, 0.085)) + tilt @ Vector((math.cos(a), math.sin(a), 0)) * (second.radius + 0.004) * sc
    r = random.Random(4)
    for i in range(44):                                   # the doubled shower
        a = i * 2.39996
        u = r.uniform(0.08, 0.95)
        rad = bc.lerp(0.30, r.uniform(0.65, 1.15), u)
        o = note("Extra%d" % i, i)
        o.location = (centre.x + rad * math.cos(a), centre.y + rad * math.sin(a),
                      bc.lerp(centre.z + 0.08, 0.10, u * u))
        o.rotation_euler = (0.0, r.uniform(-0.4, 0.4), -AZ)
        o.scale = (1.2,) * 3
    scene.frame_set(frame)
    scene.render.resolution_x = scene.render.resolution_y = 640
    R.cam.location = R.cam_views["front34"]
    scene.render.filepath = os.path.join(R.out, NAME + "_stills", "fourth_loop_double_halo.png")
    bpy.ops.render.render(write_still=True)


# ================================================================ numeric checks
def check_report():
    """Every frame: bells against the body (both the deformed mesh and the ball hands), the floor and each other;
    how far the bishop goes; and the loop seam."""
    mesh = R.mesh
    names = {g.index: g.name for g in mesh.vertex_groups}
    hand_ids = {"L": [], "R": []}
    arm_ids, trunk_ids = {"L": [], "R": []}, []
    for v in mesh.data.vertices:
        best = max(v.groups, key=lambda g: g.weight, default=None)
        n = names.get(best.group, "") if best else ""
        if n.endswith("LeftHand"):
            hand_ids["L"].append(v.index)
        elif n.endswith("RightHand"):
            hand_ids["R"].append(v.index)
        elif n.endswith("LeftArm"):
            arm_ids["L"].append(v.index)
        elif n.endswith("RightArm"):
            arm_ids["R"].append(v.index)
        else:
            trunk_ids.append(v.index)
    local = {s: [v.co.copy() for v in BELL[s][0].data.vertices] for s in "LR"}

    def bell_points(s, frame):
        m = BELL_M[(s, frame)]
        return [m @ p for p in local[s]]

    inside = {"L": (0.0, None), "R": (0.0, None)}
    low_bell, low_body = (9.0, None), (9.0, None)
    pair, other_hand, trunk_gap = (9.0, None), (9.0, None), (9.0, None)
    far, drift, tilt, reach = (0.0, None), 0.0, 0.0, (0.0, None)
    clap_gap = []
    snap = {}
    for frame in ALL:
        k = K(frame)
        scene.frame_set(frame)
        ev = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get())
        co = [ev.matrix_world @ v.co for v in ev.data.vertices]
        z = min(p.z for p in co)
        if z < low_body[0]:
            low_body = (z, k)
        b = R.body_at(frame)
        drift = max(drift, math.hypot(b.x, b.fwd))
        tilt = max(tilt, math.hypot(b.tilt_side, b.tilt_fwd))
        d = max(math.hypot(co[i].x, co[i].y) for i in trunk_ids)
        if d > far[0]:
            far = (d, k)
        for s in "LR":
            h = b.hands.get(s)
            if h:
                rr = (Vector(h) - Vector(bc.SHOULDER)).length / (Vector(bc.HAND_REST) - Vector(bc.SHOULDER)).length
                if rr > reach[0]:
                    reach = (rr, k)
        present = [s for s in "LR" if (s, frame) in BELL_M]
        if present:
            trunk = KDTree(len(trunk_ids))
            for i, vi in enumerate(trunk_ids):
                trunk.insert(co[vi], i)
            trunk.balance()
        Mi = b.matrix().inverted()
        pts = {}
        for s in present:
            pts[s] = bell_points(s, frame)
            for p in pts[s]:
                q = Mi @ p
                if 0.0 < q.z < bc.HEIGHT:
                    depth = bc.body_radius(q.z) - math.hypot(q.x, q.y)
                    if depth > inside[s][0]:
                        inside[s] = (depth, k)
                if p.z < low_bell[0]:
                    low_bell = (p.z, k)
                g = trunk.find(p)[2]
                if g < trunk_gap[0]:
                    trunk_gap = (g, k)
            o = "R" if s == "L" else "L"
            centre = sum((co[i] for i in hand_ids[o]), Vector()) / len(hand_ids[o])
            g = min((p - centre).length for p in pts[s]) - bc.HAND_R
            if g < other_hand[0]:
                other_hand = (g, k)
        if len(present) == 2:
            tree = KDTree(len(pts["R"]))
            for i, p in enumerate(pts["R"]):
                tree.insert(p, i)
            tree.balance()
            g = min(tree.find(p)[2] for p in pts["L"])
            c = loop_c(k)
            if c is not None and c == CLAP:
                clap_gap.append((mouth_of("L", frame) - mouth_of("R", frame)).length)
            elif g < pair[0]:
                pair = (g, k)
        c = loop_c(k)
        if c is not None:
            snap[k] = co + [p for s in "LR" for p in pts.get(s, [])] + [HALO_POS[frame][0]]
    print("CHECK bell inside the body profile: low %.4f m (frame %s), high %.4f m (frame %s)  (0 = never)" %
          (*inside["L"], *inside["R"]))
    print("CHECK nearest bell vertex to a trunk vertex %.4f m (emote frame %s)" % trunk_gap)
    print("CHECK lowest bell point %.4f m (emote frame %s)" % low_bell)
    print("CHECK lowest bishop point %.4f m (emote frame %s)" % low_body)
    print("CHECK bell to bell, nearest vertices outside the clash frame %.4f m (emote frame %s)" % pair)
    print("CHECK bell mouths' centres apart on the clash frame:", ["%.4f" % v for v in clap_gap])
    print("CHECK bell to the OTHER ball hand %.4f m (emote frame %s), negative = overlap" % other_hand)
    print("CHECK furthest trunk point from the spot %.3f m (frame %s), limit %.3f; body origin drift %.3f, limit %.2f"
          % (far[0], far[1], bc.SKIRT_R + bc.HALF_STEP, drift, bc.HALF_STEP))
    print("CHECK max tilt %.2f deg, largest arm reach %.3f (frame %s), limit 1.35" % (tilt, *reach))

    def step(a, b):
        return max((p - q).length for p, q in zip(snap[a], snap[b]))

    inner = [step(INTRO + i - 1, INTRO + i) for i in range(1, LOOP)]
    seam = step(INTRO + LOOP - 1, INTRO + LOOP)
    same = max(step(INTRO + i, INTRO + LOOP + i) for i in range(LOOP))
    near = [step(INTRO + LOOP - 2, INTRO + LOOP - 1), step(INTRO + LOOP, INTRO + LOOP + 1)]
    print("CHECK seam: largest point move across the loop join %.4f m; the frames before / after it %.4f / %.4f m;"
          " inside a loop median %.4f, largest %.4f m" % (seam, near[0], near[1], sorted(inner)[len(inner) // 2],
                                                         max(inner)))
    print("CHECK seam: loop 1 vs loop 2, same frame, largest difference %.6f m" % same)
    enter = (R.body_at(F(INTRO - 1)), R.body_at(F(INTRO)))
    print("CHECK opening -> loop: yaw %.2f -> %.2f, fwd %.3f -> %.3f" % (enter[0].yaw, enter[1].yaw, enter[0].fwd,
                                                                       enter[1].fwd))
    lit = [o.name for o in bpy.data.objects if o.name.startswith(("Print", "Stepped", "Cross", "Shower",
                                                                    "StepNote"))]
    for frame in (F(INTRO + LOOP - 1), F(INTRO + LOOP)):
        scene.frame_set(frame)
        on = [n for n in lit if not bpy.data.objects[n].hide_render]
        print("CHECK effects drawn on loop frame %d: %d %s" % (loop_c(K(frame)), len(on), on[:4]))


STEP_FRAMES = [4, 12, 20, 33] + [INTRO + c for c in (2, 13, 20, 31, 38, 49, 61, 70, 78, 86, 94, 101, 106, 108, 113,
                                                     121, 126, 132, 141)] + [INTRO + LOOP, CUT + 5, CUT + 16]

R.views = R.views or ["front34"]
if MODE == "at":
    frames = [int(v) for v in _argv[3].split(",")]
    R.mode = "stills"
    R.finish(stills=[k / float(FPS) for k in frames], still_views=tuple(R.views), still_size=640, sheet=False)
else:
    R.finish(stills=[k / float(FPS) for k in STEP_FRAMES], still_views=("front34", "far"), still_size=420)
if MODE == "check":
    check_report()
elif MODE == "fourth":
    fourth_still()
