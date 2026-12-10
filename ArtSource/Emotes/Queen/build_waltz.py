# Queen joy emote "여왕의 왈츠" (Docs/Project/EMOTE_SCRIPTS_QUEEN.md section 3.3, paid dance) - preview builder.
#
#   blender -b --factory-startup --python build_waltz.py -- <mode> [out_dir] [views]
#   mode: stills | video | blend | seam (print the loop-seam numbers) | check (clipping / floor / reach scan)
#         | roses (one still of the fourth loop, when the invisible guests throw roses)
#         | at (stills at given emote FRAMES: -- at <out_dir> front34 16,34,70)
#
# One waltz bar = 1.2 s (two 0.6 s beats of the pawn / rook dances), three beats of 0.4 s. One loop = four bars = 4.8 s.
# The one-time opening is 34 frames, so every bar head falls on frame 16 of a pawn / rook beat (where they land).
# The body is a single function of the frame inside the loop, so bar 4 -> bar 1 is just one more bar boundary.
# Preview: 0.5 s idle, the opening (finger snap), two loops, the first bar of a third loop, the cut, standing.
# Every device is a simple stand-in for a Unity effect.

import math, os, random, sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import queen_common as rc
import bpy
from mathutils import Matrix, Vector

NAME = "queen_waltz"
FPS = rc.FPS
BEAT = 12                 # 0.4 s
BAR = 3 * BEAT            # 1.2 s
LOOP = 4 * BAR            # 4.8 s
INTRO = 34                # bar head = frame 16 of an 18-frame pawn / rook beat (34 % 18 == 16)
SNAP = 16                 # the finger snap: floor and chandelier appear on this frame
LOOPS = 2
EXTRA = BAR               # first bar of the third loop
CUT = INTRO + LOOPS * LOOP + EXTRA
BODY_BACK = 18            # frames to settle to the standing pose after the cut
END = 30
EMOTE_LEN = CUT + END

TURN_END = 108            # loop frame: bar 4 starts, the spin stops dead ("또각!")
RISE_FROM = 126           # loop frame: she starts to come up out of the bow
PATH_D = 0.28             # diameter of the little circle of bars 1-2
SPIN_OVER = 6.0           # degrees past the front at the stop

random.seed(942)

_argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
MODE = _argv[0] if _argv else "stills"

R = rc.setup(NAME, floor_ring=False)
scene = R.scene
try:
    scene.eevee.taa_render_samples = 24
except AttributeError:
    pass


# ================================================================ curves
def track(x, pts):
    """Smooth piecewise curve through (frame, value) points; flat before the first and after the last."""
    if x <= pts[0][0]:
        return pts[0][1]
    for (a, va), (b, vb) in zip(pts, pts[1:]):
        if x <= b:
            return rc.lerp(va, vb, rc.smooth((x - a) / float(b - a)))
    return pts[-1][1]


def integrate(fn, a, b, step=0.125):
    n = max(1, int(round((b - a) / step)))
    h = (b - a) / float(n)
    return sum(fn(a + (i + 0.5) * h) for i in range(n)) * h


def table(fn, length, step=0.125):
    acc, out = 0.0, [0.0]
    for i in range(int(round(length / step))):
        acc += fn((i + 0.5) * step) * step
        out.append(acc)

    def at(x):
        i = min(max(x / step, 0.0), len(out) - 1.001)
        return rc.lerp(out[int(i)], out[int(i) + 1], i - int(i))
    return at


def swell(c):
    """Waltz pulse: beat 1 of each bar glides a little faster than beats 2 and 3 (never stops)."""
    return 1.0 + 0.24 * math.cos(2 * math.pi * (c - 6.0) / BAR)


# ---- turn speed (degrees per frame): half a turn in bar 1, half in bar 2, two turns in bar 3, joined in one piece
def _glide(c):
    return rc.ramp(c, 0, 12) * swell(c) * (1.0 - rc.ramp(c, 66, 84)) * (1.0 - rc.ramp(c, 102.5, TURN_END))


def _first(c):       # share of bar 1's speed
    return _glide(c) * (1.0 - rc.ramp(c, 26, 46))


def _second(c):      # share of bar 2's speed
    return _glide(c) * rc.ramp(c, 26, 46)


def _top(c):         # share of the spinning-top speed
    return rc.ramp(c, 66, 84) * (1.0 - rc.ramp(c, 102.5, TURN_END))


def _solve(rows, want):
    """Small Gaussian elimination."""
    m = [list(r) + [w] for r, w in zip(rows, want)]
    n = len(m)
    for i in range(n):
        for j in range(n):
            if j != i:
                k = m[j][i] / m[i][i]
                m[j] = [x - k * y for x, y in zip(m[j], m[i])]
    return [m[i][n] / m[i][i] for i in range(n)]


_PARTS = (_first, _second, _top)
V1, V2, SPIN_V = _solve([[integrate(fn, a, b) for fn in _PARTS] for a, b in ((0, 36), (36, 72), (72, TURN_END))],
                        (180.0, 180.0, 720.0))
_TURN = table(lambda c: V1 * _first(c) + V2 * _second(c) + SPIN_V * _top(c), TURN_END)


def yaw_of(c):
    """0 at the loop start, 360 after bar 2, 1080 after bar 3, with a soft overshoot of the stop."""
    if c < TURN_END:
        return _TURN(c)
    dt = (c - TURN_END) / float(FPS)
    return 1080.0 + SPIN_OVER * math.exp(-7.0 * dt) * math.sin(2 * math.pi * 2.6 * dt) * (1.0 - rc.ramp(c, 130, 142))


# ---- the little circle: progress 0..360 over bars 1-2, starting and ending at the standing spot
def _path_speed(c):
    return rc.ramp(c, 0, 14) * swell(c) * (1.0 - rc.ramp(c, 56, 76))


_PATH = table(_path_speed, 76)
_PATH_END = _PATH(76)


def place_of(c):
    """(x, fwd): forward-left half circle in bar 1, back-right half circle in bar 2."""
    s = 360.0 * _PATH(min(c, 76)) / _PATH_END
    r = PATH_D / 2.0
    h = r * math.sqrt(0.5)
    a = math.radians(135.0 + s)
    wx, wy = h + r * math.cos(a), -h + r * math.sin(a)
    return wx, -wy


def rise_fall(c):
    """0 on the bar head (beat 1), up through beat 2, top late in beat 3: the waltz's rise and fall."""
    p = (c % BAR) / float(BAR)
    return rc.smooth(p / 0.68) if p < 0.68 else 1.0 - rc.smooth((p - 0.68) / 0.32)


# ================================================================ Mixamo (arms and timing only)
RAISE = rc.Clip("RaiseHand_Cast1H")          # the hand that goes up for the snap
BOWCLIP = rc.Clip("Bow_QuickFormal")         # timing of the bow (chest lean)
POINT = rc.Clip("PointForward_LookDown")     # the hand offered to the audience (frames 43 - 64)

_LEAN0 = BOWCLIP.lean(13)[0]
_LEAN1 = max(BOWCLIP.lean(f)[0] for f in range(13, 34))
_P0 = Vector(POINT.hands(43)["L"])
_P1 = Vector(POINT.hands(64)["L"])


def bow_amount(c):
    """0 standing .. 1 at the bottom of the bow, from the clip: down over frames 14-26, up over 31-47."""
    if c < TURN_END:
        return 0.0
    if c < RISE_FROM:
        f = rc.span(14.0, 26.0, (c - TURN_END) / 11.0)
        return min(max((BOWCLIP.lean(f)[0] - _LEAN0) / (_LEAN1 - _LEAN0), 0.0), 1.0)
    f = rc.span(30.0, 46.0, (c - RISE_FROM) / float(LOOP - RISE_FROM))
    v = min(max((BOWCLIP.lean(f)[0] - _LEAN0) / (_LEAN1 - _LEAN0), 0.0), 1.0)
    return v * (1.0 - rc.ramp(c, LOOP - 9, LOOP))


# ================================================================ hands (out, fwd, up)
REST = Vector(rc.HAND_REST)
HOLD_UP = Vector((0.237, 0.045, 0.918))      # her right: up and out, in the invisible partner's hand
HOLD_SIDE = Vector((0.280, 0.048, 0.772))    # her left: out to the side, on the partner's shoulder
WIDE = Vector((0.281, 0.000, 0.865))         # the spinning top
BOW_SIDE = Vector((0.271, -0.008, 0.722))    # bow: right hand swept out low
OFFER = Vector((0.140, 0.170, 0.852))        # bow: left hand to the audience


def offer_path(u):
    """The PointForward clip's hand from rest to fully reached, laid between the side and OFFER."""
    f = rc.span(43.0, 64.0, u)
    p = Vector(POINT.hands(f)["L"])
    w = min(max((p - _P0).dot(_P1 - _P0) / (_P1 - _P0).length_squared, 0.0), 1.0)
    return WIDE.lerp(OFFER, w) + Vector((0.035, 0.015, 0.0)) * math.sin(math.pi * min(w, 1.0))


def loop_hands(c):
    bob = 0.014 * rise_fall(c) if c < TURN_END else 0.0
    r = HOLD_UP + Vector((0.004, 0.0, bob * 0.5))
    l = HOLD_SIDE + Vector((0.0, 0.0, bob))
    if c >= 68:                                       # bar 3: both arms open
        w = rc.ramp(c, 68, 86)
        r = r.lerp(WIDE + Vector((0, 0, 0.012 * math.sin(c * 0.5))), w)
        l = l.lerp(WIDE + Vector((0, 0, -0.012 * math.sin(c * 0.5))), w)
    if c >= TURN_END - 1:                             # bar 4: "또각!" - one hand offered, one swept aside
        u = min(max((c - TURN_END + 1) / 9.0, 0.0), 1.0)
        over = math.sin(math.pi * rc.ramp(c, TURN_END + 6, TURN_END + 16))
        l = offer_path(u) + Vector((0.0, -0.004, 0.012)) * over
        r = r.lerp(BOW_SIDE, rc.smooth(u)) + Vector((0.002, 0, -0.008)) * over
    if c > RISE_FROM:                                 # unhurried, back into the partner pose
        w = rc.ramp(c, RISE_FROM, LOOP)
        l = l.lerp(HOLD_SIDE, w) + Vector((0.030, 0.020, 0.0)) * math.sin(math.pi * w)
        r = r.lerp(HOLD_UP + Vector((0.004, 0, 0)), w) + Vector((0.030, 0.010, 0.0)) * math.sin(math.pi * w)
    return {"L": tuple(l), "R": tuple(r)}


# ================================================================ the body
BASE_UP = 0.036           # she glides a finger above the floor, so the tilted skirt never cuts into it


def loop_body(c):
    """c = 0 .. LOOP-1."""
    x, fwd = place_of(c)
    rf = rise_fall(c)
    bow = bow_amount(c)
    dancing = 1.0 - rc.ramp(c, TURN_END - 1, TURN_END + 6)
    up = BASE_UP + track(c, [(66, 0.0), (86, 0.030), (102, 0.030), (TURN_END + 3, 0.0)])
    up += 0.044 * rf * (1.0 - rc.ramp(c, 66, 78)) * dancing
    up = rc.lerp(up, 0.0, max(rc.ramp(c, TURN_END - 1, TURN_END + 4) * (1.0 - rc.ramp(c, RISE_FROM + 6, LOOP)), 0))
    squash = -0.042 * rf * (1.0 - rc.ramp(c, 66, 78)) * dancing
    squash += track(c, [(66, 0.0), (86, -0.048), (101, -0.048), (TURN_END, -0.058), (TURN_END + 3, -0.02)]) * \
        (1.0 - rc.ramp(c, TURN_END, TURN_END + 4))
    squash += 0.175 * bow
    # lean the way she turns (her left); straighter as a spinning top
    lean_in = rc.ramp(c, 2, 20)
    tilt_side = track(c, [(0, 0.0), (24, 4.8), (62, 4.8), (82, 2.2), (101, 2.2), (TURN_END + 1, -0.8),
                          (TURN_END + 8, 0.0)]) + 0.9 * rf * lean_in * (1.0 - rc.ramp(c, 66, 78))
    if c > TURN_END + 10:
        tilt_side = 0.0
    tilt_fwd = -2.8 * rc.ramp(c, 2, 20) * (1.0 - rc.ramp(c, 66, 84)) - 2.4 * rc.bump(c, TURN_END - 7, TURN_END + 2)
    tilt_fwd += 8.0 * bow
    pivot = (0.0, 0.13 * rc.ramp(c, TURN_END - 2, TURN_END + 4) * (1.0 - rc.ramp(c, LOOP - 6, LOOP)))
    return rc.Body(x=x, fwd=fwd, up=up, yaw=yaw_of(c), tilt_fwd=tilt_fwd, tilt_side=tilt_side, pivot=pivot,
                   squash=squash, hands=loop_hands(c))


# ---- the opening: stand, raise the right hand, snap, take the partner's hands
SNAP_POS = Vector((0.236, 0.050, 0.926))


def snap_hand(k):
    """RaiseHand clip frames 7 (start) -> 15 (dip) -> 24 (up), the top pushed out of the collar."""
    f = track(k, [(0, 1.0), (7, 15.0), (SNAP - 2, 24.0)])
    p = Vector(RAISE.hands(f, min_out=0.235)["R"])
    p.z = min(p.z, 0.93)
    p = REST.lerp(p, rc.ramp(k, 0, 4))
    p = p.lerp(SNAP_POS + Vector((0.004, -0.004, 0.006)), rc.ramp(k, SNAP - 6, SNAP - 2))
    if k >= SNAP - 1:      # the snap itself: a quick flick down and forward, then back
        p = SNAP_POS + Vector((-0.006, 0.026, -0.024)) * math.sin(math.pi * rc.ramp(k, SNAP - 1, SNAP + 5))
    p = p.lerp(HOLD_UP + Vector((0.004, 0, 0)), rc.ramp(k, SNAP + 7, SNAP + 14))
    d = p - Vector(rc.SHOULDER)                          # keep the stub from stretching past its limit
    longest = 1.34 * (REST - Vector(rc.SHOULDER)).length
    return Vector(rc.SHOULDER) + d * min(1.0, longest / max(d.length, 1e-6))


def intro_body(k):
    l = REST.lerp(HOLD_SIDE, rc.ramp(k, SNAP + 5, INTRO - 2))
    l += Vector((0.004, 0.036, -0.004)) * math.sin(math.pi * rc.ramp(k, SNAP + 5, INTRO - 2))
    up = track(k, [(4, 0.0), (SNAP - 1, 0.030), (SNAP + 8, 0.018), (INTRO - 1, BASE_UP)])
    squash = track(k, [(0, 0.0), (7, 0.045), (SNAP, -0.050), (SNAP + 9, 0.006), (INTRO - 1, 0.0)])
    tilt_side = track(k, [(0, 0.0), (SNAP, -2.6), (SNAP + 8, -2.0), (INTRO - 1, 0.0)])
    tilt_fwd = track(k, [(0, 0.0), (7, 1.5), (SNAP, -2.6), (SNAP + 10, -1.0), (INTRO - 1, 0.0)])
    return rc.Body(up=up, squash=squash, tilt_side=tilt_side, tilt_fwd=tilt_fwd,
                   hands={"R": tuple(snap_hand(k)), "L": tuple(l)})


def rest_body(yaw=0.0):
    return rc.Body(yaw=yaw, hands={"L": tuple(REST), "R": tuple(REST)})


def body_k(k):
    """k = frames since the emote started."""
    if k < 0 or k >= EMOTE_LEN:
        return rest_body()
    if k < INTRO:
        return intro_body(k)
    if k < CUT:
        return loop_body((k - INTRO) % LOOP)
    x = (k - CUT + 1) / float(BODY_BACK)
    if x >= 1.0:
        return rest_body()
    # interrupted: the turn carries on round to the front while everything else settles
    return rc.mix(loop_body((k - INTRO) % LOOP), rest_body(360.0), rc.smooth(x))


R.bake(lambda t: body_k(int(round(t * FPS))), EMOTE_LEN / float(FPS))
ALL = range(1, R.total + 1)


def K(frame):
    return frame - R.e0


def F(k):
    return R.e0 + k


# ================================================================ cameras (needed before the camera-facing effects)
LOOK = Vector((0.0, 0.0, 0.96))
AZ, ELEV, DIST = math.radians(22.5), math.radians(22.0), 4.95
FACE_CAM = Vector((-math.sin(AZ), -math.cos(AZ), 0.0))
CAM_POS = LOOK + FACE_CAM * (DIST * math.cos(ELEV)) + Vector((0, 0, DIST * math.sin(ELEV)))
CAM_RIGHT = (-FACE_CAM).cross(Vector((0, 0, 1))).normalized()
CAM_UP = CAM_RIGHT.cross((LOOK - CAM_POS).normalized()).normalized()
if CAM_UP.z < 0:
    CAM_UP.negate()
CAM_ANGLE = math.atan2(FACE_CAM.y, FACE_CAM.x)


# ================================================================ materials and helpers
def glow(name, color, strength=0.9, base=0.10):
    """Coloured light that keeps its colour under the sun: mostly emission, a little of the colour as surface."""
    m = rc.mat(name, color, 1.0, strength)
    b = rc.bsdf(m)
    b.inputs["Base Color"].default_value = (color[0] * base, color[1] * base, color[2] * base, 1)
    b.inputs["Specular IOR Level"].default_value = 0.0
    m.use_backface_culling = False
    return m


def obj(name, verts, faces, material, shadow=False):
    o = rc.mesh_from(name, verts, faces, material)
    o.visible_shadow = shadow
    return o


_vis = {}


def vis(o, frame, v):
    if _vis.get(o.name) != v:
        if o.name not in _vis and frame != 1:
            rc.key_show(o, 1, not v)
        rc.key_show(o, frame, v)
        _vis[o.name] = v


POS = {}          # (object name, frame) -> world position, for the seam and clipping checks


# ================================================================ the ballroom floor (opens from the inside out)
FLOOR_R = 1.12
CELL = 0.28
M_LIGHT = glow("FloorIvory", (0.80, 0.72, 0.62), 0.38, 0.55)
M_DARK = glow("FloorPlum", (0.13, 0.025, 0.17), 0.55, 0.6)
M_VEIN_L = glow("VeinOnIvory", (0.46, 0.30, 0.52), 0.55, 0.4)
M_VEIN_D = glow("VeinOnPlum", (0.55, 0.34, 0.62), 0.65, 0.3)
M_GOLD = glow("FloorGold", (1.0, 0.56, 0.05), 0.95, 0.25)
M_ROSE = glow("FloorRose", (0.85, 0.015, 0.10), 0.75, 0.25)
M_ROSE2 = glow("FloorRoseIn", (1.0, 0.18, 0.32), 0.85, 0.25)
M_LEAF = glow("FloorLeaf", (0.03, 0.30, 0.09), 0.65, 0.25)
M_HEART = glow("HeartRose", (0.46, 0.13, 0.20), 0.55, 0.5)
M_HEART2 = glow("HeartRoseIn", (0.78, 0.40, 0.40), 0.55, 0.5)


def clip_to_circle(poly, radius, n=56):
    for i in range(n):
        a = 2 * math.pi * (i + 0.5) / n
        nx, ny = math.cos(a), math.sin(a)
        d = radius * math.cos(math.pi / n)
        out = []
        for j in range(len(poly)):
            p, q = poly[j], poly[(j + 1) % len(poly)]
            dp, dq = p[0] * nx + p[1] * ny - d, q[0] * nx + q[1] * ny - d
            if dp <= 0:
                out.append(p)
            if dp * dq < 0:
                u = dp / (dp - dq)
                out.append((p[0] + (q[0] - p[0]) * u, p[1] + (q[1] - p[1]) * u))
        poly = out
        if not poly:
            break
    return poly


def floor_piece(name, pts, z, material, centre):
    """Flat polygon whose origin is `centre`, so it can grow in place."""
    verts = [(p[0] - centre[0], p[1] - centre[1], 0.0) for p in pts]
    o = obj(name, verts, [tuple(range(len(verts)))], material)
    o.location = (centre[0], centre[1], z)
    return o


floor_parts = []          # (object, delay frames after the snap)


def vein(name, x0, y0, material, delay, centre):
    """A thin wandering line across one cell: the marble."""
    pts = []
    a = random.uniform(0, math.pi)
    d = Vector((math.cos(a), math.sin(a)))
    n = Vector((-d.y, d.x))
    off = random.uniform(-0.06, 0.06)
    for i in range(6):
        u = i / 5.0 - 0.5
        p = Vector((x0, y0)) + d * (u * CELL * 0.92) + n * (off + random.uniform(-0.025, 0.025))
        p.x = min(max(p.x, x0 - CELL * 0.47), x0 + CELL * 0.47)
        p.y = min(max(p.y, y0 - CELL * 0.47), y0 + CELL * 0.47)
        if math.hypot(p.x, p.y) < FLOOR_R - 0.02:
            pts.append(p)
    if len(pts) < 2:
        return
    w = [0.0016 + 0.0042 * math.sin(math.pi * i / (len(pts) - 1)) for i in range(len(pts))]
    loop = [tuple(p + n * wi) for p, wi in zip(pts, w)] + [tuple(p - n * wi) for p, wi in zip(pts, w)][::-1]
    floor_parts.append((floor_piece(name, loop, 0.0062, material, centre), delay))


for ix in range(-4, 5):
    for iy in range(-4, 5):
        x0, y0 = ix * CELL, iy * CELL
        h = CELL * 0.49
        poly = clip_to_circle([(x0 - h, y0 - h), (x0 + h, y0 - h), (x0 + h, y0 + h), (x0 - h, y0 + h)], FLOOR_R)
        if len(poly) < 3:
            continue
        light = (ix + iy) % 2 == 0
        cx = sum(p[0] for p in poly) / len(poly)
        cy = sum(p[1] for p in poly) / len(poly)
        delay = int(round(max(math.hypot(cx, cy) - 0.50, 0.0) / (FLOOR_R - 0.50) * 9))
        floor_parts.append((floor_piece("Cell_%d_%d" % (ix, iy), poly, 0.004, M_LIGHT if light else M_DARK, (cx, cy)),
                            delay))
        vein("Vein_%d_%d" % (ix, iy), x0, y0, M_VEIN_L if light else M_VEIN_D, delay, (cx, cy))


def rose_flat(name, centre, size, z, delay, turn=0.0, mats=(M_ROSE, M_ROSE2), leaf=1.0):
    """A rose seen from above: rings of scalloped petals, two leaves."""
    cx, cy = centre
    for j, (s, n, m) in enumerate(((1.0, 6, mats[0]), (0.70, 5, mats[1]), (0.44, 4, mats[0]), (0.20, 3, mats[1]))):
        pts = []
        for i in range(n * 8):
            a = turn + j * 0.55 + 2 * math.pi * i / (n * 8)
            rr = size * s * (0.80 + 0.20 * abs(math.sin(n * (a - turn - j * 0.55) / 2.0)) ** 0.5)
            pts.append((cx + rr * math.cos(a), cy + rr * math.sin(a)))
        floor_parts.append((floor_piece("%s_%d" % (name, j), pts, z + j * 0.0006, m, centre), delay))
    for k, a in enumerate((turn + math.pi * 0.5, turn - math.pi * 0.5) if leaf else ()):
        d, n_ = Vector((math.cos(a), math.sin(a))), Vector((-math.sin(a), math.cos(a)))
        c = Vector(centre)
        pts = [c + d * size * 0.8, c + d * size * (0.8 + 0.45 * leaf) + n_ * size * 0.38 * leaf,
               c + d * size * (0.8 + 0.95 * leaf), c + d * size * (0.8 + 0.45 * leaf) - n_ * size * 0.38 * leaf]
        floor_parts.append((floor_piece("%s_leaf%d" % (name, k), [tuple(p) for p in pts], z - 0.0004, M_LEAF, centre),
                            delay))


rose_flat("HeartRose", (0.0, 0.0), 0.46, 0.0072, 0, mats=(M_HEART, M_HEART2), leaf=0.0)


def arc_band(name, r0, r1, a0, a1, z, material, delay, n=6):
    pts = [(r1 * math.cos(rc.lerp(a0, a1, i / n)), r1 * math.sin(rc.lerp(a0, a1, i / n))) for i in range(n + 1)]
    pts += [(r0 * math.cos(rc.lerp(a1, a0, i / n)), r0 * math.sin(rc.lerp(a1, a0, i / n))) for i in range(n + 1)]
    mid = (a0 + a1) / 2.0
    c = ((r0 + r1) / 2.0 * math.cos(mid), (r0 + r1) / 2.0 * math.sin(mid))
    floor_parts.append((floor_piece(name, pts, z, material, c), delay))


for i in range(24):
    a = 2 * math.pi * i / 24
    arc_band("Rim%d" % i, FLOOR_R - 0.005, FLOOR_R + 0.048, a + 0.008, a + 2 * math.pi / 24 - 0.008, 0.0090, M_GOLD, 12)
    arc_band("RimOut%d" % i, FLOOR_R + 0.068, FLOOR_R + 0.082, a + 0.03, a + 2 * math.pi / 24 - 0.03, 0.0092, M_GOLD, 14)
for i in range(8):
    a = 2 * math.pi * i / 8 + math.pi / 8
    rose_flat("RimRose%d" % i, ((FLOOR_R + 0.03) * math.cos(a), (FLOOR_R + 0.03) * math.sin(a)), 0.082, 0.0105, 13,
              a)

for o, delay in floor_parts:
    rc.key_show(o, 1, False)
    rc.key(o, F(SNAP) - 1, scale=0.001)
    f0 = F(SNAP + delay)
    rc.key_show(o, f0, True)
    for frame, s in ((f0, 0.72), (f0 + 3, 1.08), (f0 + 5, 1.0), (F(CUT), 1.0)):
        rc.key(o, frame, scale=(s, s, 1.0))
    # interrupted: every piece goes out in place, all together (nothing closes in toward her)
    rc.key(o, F(CUT) + 4, scale=(1.0, 1.0, 1.0))
    rc.key(o, F(CUT) + 7, scale=(0.55, 0.55, 1.0))
    rc.key(o, F(CUT) + 11, scale=(0.001, 0.001, 1.0))
    rc.key_show(o, F(CUT) + 12, False)


def bar_beat_flash(k):
    """1 on a bar head, fading: the ivory squares and the gold rim breathe with the music."""
    if k < INTRO or k >= CUT:
        return 0.0
    c = (k - INTRO) % LOOP
    d = c % BAR
    v = math.exp(-d / 4.0)
    if c >= TURN_END:
        v = math.exp(-(c - TURN_END) / 9.0) * 1.6
    return v


for frame in ALL:
    v = bar_beat_flash(K(frame))
    rc.key_glow(M_LIGHT, frame, 0.42 + 0.20 * v)
    rc.key_glow(M_GOLD, frame, 0.95 + 0.85 * v)

# ================================================================ the chandelier of light above her head
CH_Z = 2.06
CH_R = 0.47
M_CH_GOLD = rc.mat("ChGold", (0.80, 0.36, 0.008), 0.35, 0.16, metallic=0.4)
M_CH_DARK = rc.mat("ChBronze", (0.30, 0.14, 0.02), 0.5, 0.05, metallic=0.3)
M_BULB = glow("ChBulb", (1.0, 0.58, 0.04), 1.7, 0.2)
M_CRYSTAL = rc.mat("ChCrystal", (0.16, 0.46, 1.0), 0.12, 0.45, metallic=0.2)
M_CRYSTAL2 = glow("ChCrystalPink", (1.0, 0.22, 0.50), 0.85, 0.4)
ch_root = bpy.data.objects.new("ChandelierRoot", None)
scene.collection.objects.link(ch_root)
ch_parts = []


def ch_add(o, loc):
    o.parent = ch_root
    o.location = loc
    o.visible_shadow = False
    ch_parts.append(o)
    return o


def crystal(name, r, h, material):
    verts = [(0, 0, h * 0.35), (r, 0, 0), (0, r, 0), (-r, 0, 0), (0, -r, 0), (0, 0, -h * 0.65)]
    faces = [(0, 1, 2), (0, 2, 3), (0, 3, 4), (0, 4, 1), (5, 2, 1), (5, 3, 2), (5, 4, 3), (5, 1, 4)]
    return obj(name, verts, faces, material)


def tube(name, p0, p1, r, material):
    d = p1 - p0
    o = rc.cyl(name, r, d.length, (0, 0, 0), material, verts=8)
    o.rotation_mode = 'QUATERNION'
    o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    o.parent = ch_root
    o.location = (p0 + p1) * 0.5
    o.visible_shadow = False
    ch_parts.append(o)
    return o


ch_add(rc.ring("ChRing", CH_R, 0.024, (0, 0, 0), M_CH_GOLD), (0, 0, 0))
ch_add(rc.ring("ChRingLow", CH_R, 0.008, (0, 0, 0), M_CH_DARK), (0, 0, -0.030))
ch_add(rc.ring("ChRingIn", 0.24, 0.018, (0, 0, 0), M_CH_GOLD), (0, 0, 0.14))
ch_add(rc.ball("ChFinial", 0.050, (0, 0, 0), M_CH_GOLD), (0, 0, 0.34))
for i in range(6):
    a = 2 * math.pi * i / 6
    outer = Vector((CH_R * math.cos(a), CH_R * math.sin(a), 0.0))
    inner = Vector((0.24 * math.cos(a), 0.24 * math.sin(a), 0.14))
    tube("ChArm%d" % i, outer, inner, 0.010, M_CH_GOLD)
    tube("ChStem%d" % i, inner, Vector((0, 0, 0.34)), 0.007, M_CH_GOLD)
for i in range(12):
    a = 2 * math.pi * i / 12
    p = Vector((CH_R * math.cos(a), CH_R * math.sin(a), 0.0))
    ch_add(rc.cyl("ChCup%d" % i, 0.030, 0.028, (0, 0, 0), M_CH_GOLD, verts=10, cone_top=0.042), p + Vector((0, 0, 0.032)))
    o = ch_add(rc.ball("ChBulb%d" % i, 0.034, (0, 0, 0), M_BULB), p + Vector((0, 0, 0.085)))
    o.scale = (1.0, 1.0, 1.45)
    a2 = a + math.pi / 12
    q = Vector((CH_R * math.cos(a2), CH_R * math.sin(a2), 0.0))
    ch_add(crystal("ChDrop%d" % i, 0.034, 0.17, M_CRYSTAL if i % 2 == 0 else M_CRYSTAL2), q + Vector((0, 0, -0.075)))
    ch_add(crystal("ChBead%d" % i, 0.018, 0.045, M_CRYSTAL), p + Vector((0, 0, -0.050)))
for i in range(6):
    a = 2 * math.pi * i / 6 + 0.5
    p = Vector((0.24 * math.cos(a), 0.24 * math.sin(a), 0.14))
    ch_add(crystal("ChInDrop%d" % i, 0.024, 0.11, M_CRYSTAL), p + Vector((0, 0, -0.060)))
ch_add(crystal("ChHeart", 0.050, 0.17, M_CRYSTAL2), (0, 0, 0.02))

for o in ch_parts:
    rc.key_show(o, 1, False)
    rc.key_show(o, F(SNAP), True)
    rc.key_show(o, F(CUT) + 12, False)

for frame in ALL:
    k = K(frame)
    s, z = 1.0, CH_Z
    if k < SNAP:
        s = 0.001
    elif k < SNAP + 12:
        s = track(k, [(SNAP, 0.68), (SNAP + 4, 1.16), (SNAP + 8, 0.97), (SNAP + 11, 1.0)])
        z = CH_Z + track(k, [(SNAP, 0.24), (SNAP + 6, -0.030), (SNAP + 11, 0.0)])
    if k >= CUT:
        s = track(k, [(CUT, 1.0), (CUT + 3, 0.92), (CUT + 5, 1.0), (CUT + 12, 0.001)])
        z = CH_Z + 0.18 * rc.ramp(k, CUT + 5, CUT + 12)
    c = (k - INTRO) % LOOP if INTRO <= k else 0
    # turns a twelfth of a circle per bar: four bars = a third of a circle, which lands it on its own six-fold shape
    turn = math.radians(30.0) * (c / float(BAR)) if k >= INTRO else 0.0
    rc.key(ch_root, frame, loc=(0, 0, z), rot=(0, 0, turn), scale=s)
    v = bar_beat_flash(k)
    flick = 1.0
    if k >= CUT:
        flick = 0.15 if (k - CUT) in (1, 2, 5, 6) else 1.0 - rc.ramp(k, CUT + 6, CUT + 11)
    rc.key_glow(M_BULB, frame, (1.6 + 2.0 * v) * flick)
    rc.key_glow(M_CRYSTAL, frame, (0.45 + 0.8 * v) * flick)


# ---- glints: four-point sparkles that turn to the camera
def star(name, radius, material):
    verts = [(0, 0, 0)]
    for j in range(8):
        a = j * math.pi / 4
        r = radius if j % 2 == 0 else radius * 0.18
        verts.append(tuple(CAM_RIGHT * (math.sin(a) * r) + CAM_UP * (math.cos(a) * r)))
    return obj(name, verts, [(0, 1 + j, 1 + (j + 1) % 8) for j in range(8)], material)


M_GLINT = glow("Glint", (1.0, 0.82, 0.18), 2.2, 0.2)
M_GLINT_C = glow("GlintCore", (1.0, 0.97, 0.80), 3.0, 0.4)
_glints = 0


def glint(k0, pos, size, life=12):
    global _glints
    _glints += 1
    for layer, (m, s) in enumerate(((M_GLINT, 1.0), (M_GLINT_C, 0.52))):
        o = star("Glint%d_%d" % (_glints, layer), size * s * 1.15, m)
        o.location = pos - (LOOK - CAM_POS).normalized() * (0.006 * layer)
        f0 = F(k0)
        rc.key_show(o, 1, False)
        rc.key_show(o, f0, True)
        for d, sc in ((0, 0.25), (3, 1.25), (6, 0.65), (9, 0.95), (life, 0.001)):
            rc.key(o, f0 + d, scale=sc)
        rc.key_show(o, f0 + life + 1, False)


def ch_point(i, drop=-0.06, radius=CH_R):
    a = math.radians(30.0 * i + 15.0)
    return Vector((radius * math.cos(a), radius * math.sin(a), CH_Z + drop)) + FACE_CAM * 0.04


glint(SNAP + 3, Vector((0, 0, CH_Z)) + FACE_CAM * 0.5, 0.17)
for n in range(LOOPS + 1):
    base = INTRO + n * LOOP
    for bar, picks in ((0, (8,)), (1, (11, 6)), (2, (9,))):
        k0 = base + bar * BAR
        if k0 < CUT - 10:
            for p in picks:
                glint(k0, ch_point(p), 0.095)
    if base + TURN_END + 20 < CUT:                     # bar 4: the chandelier sparkles all over
        for j, (i, d, size, dr) in enumerate(((8, 1, 0.19, -0.08), (11, 3, 0.15, 0.08), (6, 5, 0.15, 0.08),
                                              (9, 8, 0.12, 0.22), (4, 9, 0.12, -0.08), (1, 11, 0.13, 0.08),
                                              (10, 14, 0.16, -0.08), (7, 17, 0.12, 0.30), (2, 18, 0.10, 0.05))):
            glint(base + TURN_END + d, ch_point(i, dr), size, 14)

# ---- the finger snap: short bright lines bursting from the hand
M_SNAP = glow("SnapLine", (1.0, 0.68, 0.05), 2.4, 0.2)
hand_at_snap = R.body_at(F(SNAP)).matrix() @ Vector((-SNAP_POS.x, -SNAP_POS.y, SNAP_POS.z))
for i, deg in enumerate((-78, -38, 4, 46, 86)):
    a = math.radians(deg)
    d = -CAM_RIGHT * math.cos(a) * 0.6 + CAM_UP * math.sin(a + 0.35)
    d.normalize()
    side = d.cross((CAM_POS - hand_at_snap).normalized()).normalized()
    o = obj("SnapRay%d" % i, [tuple(side * -0.005), tuple(side * 0.005), tuple(d * 0.17 + side * 0.026),
                              tuple(d * 0.17 - side * 0.026)], [(0, 1, 2, 3)], M_SNAP)
    p0 = hand_at_snap + FACE_CAM * 0.10
    rc.key_show(o, 1, False)
    rc.key_show(o, F(SNAP), True)
    for dk, dist, sc in ((0, 0.10, 0.8), (2, 0.14, 1.30), (5, 0.20, 1.05), (9, 0.28, 0.001)):
        rc.key(o, F(SNAP + dk), loc=p0 + d * dist, scale=sc)
    rc.key_show(o, F(SNAP + 9), False)
glint(SNAP, hand_at_snap + FACE_CAM * 0.12, 0.17, 10)

# ================================================================ footprints of the invisible guests
M_PRINT_RIM = glow("PrintRim", (0.62, 0.92, 1.0), 1.5, 0.3)
M_PRINT = glow("Print", (0.0, 0.17, 0.85), 1.0, 0.2)
PRINT_R = 0.875


def shoe(grow):
    """A lady's shoe print: a long pointed sole and, after a clear gap, a small heel; toe toward +Y. grow = how much
    the outline is fattened on every side (the rim)."""
    sole = []
    for i in range(16):
        a = 2 * math.pi * i / 16
        x, y = math.cos(a), math.sin(a)
        wy = 0.100 if y > 0 else 0.050
        w = 0.046 * (1.0 - 0.55 * max(y, 0) ** 2)
        sole.append((x * (w + grow), 0.030 + y * (wy + grow)))
    heel = [((0.030 + grow) * math.cos(2 * math.pi * i / 10), -0.100 + (0.028 + grow) * math.sin(2 * math.pi * i / 10))
            for i in range(10)]
    return sole, heel


def print_object(name, grow, material, mirror):
    sole, heel = shoe(grow)
    verts = [(x * mirror, y, 0.0) for x, y in sole + heel]
    return obj(name, verts, [tuple(range(len(sole))), tuple(range(len(sole), len(sole) + len(heel)))], material)


n_beats = (CUT - INTRO) // BEAT
for b in range(n_beats + 1):
    k0 = INTRO + b * BEAT
    if k0 >= CUT:
        break
    for g in range(3):
        foot = 1 if (b + g) % 2 == 0 else -1
        ang = math.radians(g * 120.0 + 30.0 * (b % 12) + 20.0)          # counter-clockwise, the way she turns
        rad = PRINT_R + 0.062 * foot
        pos = Vector((rad * math.cos(ang), rad * math.sin(ang), 0.0))
        for layer, (m, grow, z) in enumerate(((M_PRINT_RIM, 0.011, 0.0130), (M_PRINT, 0.0, 0.0145))):
            o = print_object("Print%d_%d_%d" % (b, g, layer), grow, m, foot)
            o.location = (pos.x, pos.y, z)
            o.rotation_euler = (0, 0, ang + 0.12 * foot)                # toe along the direction of travel
            f0 = F(k0 + g)                                              # the three guests are a hair apart
            rc.key_show(o, 1, False)
            rc.key_show(o, f0, True)
            end = min(f0 + 40, F(CUT) + 9)
            seq = [(f0, 1.5), (f0 + 3, 1.0), (f0 + 28, 0.95), (f0 + 40, 0.001)]
            if end < f0 + 40:
                seq = [(f0, 1.5), (min(f0 + 3, end - 2), 1.0), (end, 0.001)]
            for fr, sc in seq:
                rc.key(o, fr, scale=(sc, sc, 1.0))
            rc.key_show(o, end + 1, False)
            for fr in range(f0, end):
                POS[(o.name, fr)] = o.location.copy()

# ================================================================ light ribbons along the hem
RIB_N = 34
RIB_AGE = 36.0            # frames of history the trailing ribbon shows
HEM_R = 0.47
RIBBONS = [
    # name, local angle of the hem point (degrees), colour, edge colour
    ("Pink", 205.0, glow("RibPink", (1.0, 0.0, 0.25), 1.25, 0.15), glow("RibPinkEdge", (1.0, 0.30, 0.55), 1.5, 0.2)),
    ("Gold", 25.0, glow("RibGold", (1.0, 0.30, 0.0), 1.15, 0.15), glow("RibGoldEdge", (1.0, 0.66, 0.04), 1.6, 0.2)),
]
_cache = {}


def body_cached(c):
    if c not in _cache:
        _cache[c] = loop_body(c)
    return _cache[c]


def body_lerped(c):
    """Loop body at a fractional loop frame (hem history between frames)."""
    a = int(math.floor(c))
    w = c - a
    if w < 1e-6:
        return body_cached(a)
    return rc.mix(body_cached(a), body_cached(min(a + 1, LOOP - 1)), w)


def trail_point(c, u, ang):
    """Where the hem point was u * RIB_AGE frames ago (never before this loop's start: the ribbon grows out)."""
    age = min(u * RIB_AGE, float(c))
    b = body_lerped(c - age)
    a = math.radians(ang)
    p = b.matrix() @ Vector((HEM_R * math.cos(a), HEM_R * math.sin(a), 0.14))
    p.z += 0.30 * u + 0.040 * math.sin(u * 9.0 - c * 0.35)
    return p


def spiral_point(c, u, ang):
    """Bar 3: wound up round the spinning top from the hem to above her head."""
    x, fwd = place_of(c)
    a = math.radians(ang + yaw_of(min(c, TURN_END)) - u * 470.0 - 0.0)
    lift = rc.ramp(c, 72, 101)
    r = HEM_R + 0.02 + 0.17 * u * lift
    z = 0.10 + 1.80 * u * lift
    if c > TURN_END:                    # let go: it keeps drifting round, opens out and floats up as it dies
        d = rc.ramp(c, TURN_END, TURN_END + 17)
        a += math.radians(70.0) * d
        r += 0.30 * d
        z += 0.30 * d * u + 0.06 * d
    return Vector((x + r * math.cos(a), -fwd + r * math.sin(a), z))


def hem_clear(p, c):
    """Pushes a ribbon point sideways until it is outside the queen as she stands (and leans) on this frame."""
    m = body_cached(int(c)).matrix()
    q = m.inverted() @ p
    if not -0.05 < q.z < rc.HEIGHT + 0.05:
        return p
    d = math.hypot(q.x, q.y)
    need = rc.body_radius(min(max(q.z, 0.0), rc.HEIGHT)) + 0.050
    if d >= need:
        return p
    k = need / max(d, 1e-6)
    out = m @ Vector((q.x * k, q.y * k, q.z))
    out.z = max(out.z, 0.02)
    return out


def blended_point(c, u, ang, w):
    """Between the trail and the spiral, measured round the queen: angle, distance and height."""
    x, fwd = place_of(c)
    t, sp = trail_point(c, u, ang), spiral_point(c, u, ang)

    def polar(p, near):
        dx, dy = p.x - x, p.y + fwd
        a = math.degrees(math.atan2(dy, dx))
        a += 360.0 * round((near - a) / 360.0)
        return a, math.hypot(dx, dy), p.z
    age = min(u * RIB_AGE, float(c))
    ta, tr, tz = polar(t, ang + yaw_of(c - age))
    sa, sr, sz = polar(sp, ang + yaw_of(c) - u * 470.0)
    a, r, z = math.radians(rc.lerp(ta, sa, w)), rc.lerp(tr, sr, w), rc.lerp(tz, sz, w)
    return Vector((x + r * math.cos(a), -fwd + r * math.sin(a), z))


def ribbon_geometry(c, ang):
    """(points, half widths) at loop frame c."""
    w = rc.ramp(c, 66, 84)
    grow = rc.ramp(c, 1, 14)
    die = 1.0 - rc.ramp(c, TURN_END + 5, TURN_END + 17)
    pts, wid = [], []
    for i in range(RIB_N + 1):
        u = i / float(RIB_N)
        if w <= 0.0:
            p = trail_point(c, u, ang)
        elif w >= 1.0:
            p = spiral_point(c, u, ang)
        else:
            p = blended_point(c, u, ang, w)
        pts.append(hem_clear(p, c))
        head = rc.ramp(u, -0.02, 0.10)
        wid.append((0.098 - 0.022 * w) * head * (1.0 - u) ** 0.45 * grow * die + 0.0005)
    return pts, wid


def scatter(pts, wid, k, seed):
    """Interrupted: the ribbon breaks into short pieces that drift outward and die."""
    d = (k - CUT) / 14.0
    out_p, out_w = [], []
    for i, (p, w) in enumerate(zip(pts, wid)):
        piece = i // 5
        a = piece * 2.4 + seed
        radial = Vector((p.x, p.y, 0.0))
        radial = radial.normalized() if radial.length > 1e-6 else Vector((1, 0, 0))
        q = p + radial * (0.38 * d) + Vector((0.06 * math.cos(a) * d, 0.06 * math.sin(a) * d,
                                              (0.16 * math.sin(a * 1.7) + 0.08) * d))
        q.z = max(q.z, 0.02)
        gap = 0.04 if i % 5 == 4 else 1.0 - 0.3 * min(d * 2, 1.0)
        out_p.append(q)
        out_w.append(w * gap * max(0.0, 1.0 - d) + 0.0004)
    return out_p, out_w


RIB_PTS = {}              # (ribbon, frame) -> points, for the checks


def ribbon_verts(pts, wid, k):
    """Three rows (lower edge, middle, upper edge): the strip stands on edge and twists a little as it goes.
    k = loop frame, and the twist goes round a whole number of times per loop, so the seam does not show."""
    out = []
    for i, (p, w) in enumerate(zip(pts, wid)):
        radial = Vector((p.x, p.y, 0.0))
        radial = radial.normalized() if radial.length > 1e-6 else Vector((1, 0, 0))
        tw = 0.55 + 0.45 * math.sin(i * 0.33 - k * 2 * math.pi * 5 / LOOP)
        up = (Vector((0, 0, 1)) * math.cos(tw) + radial * math.sin(tw)).normalized()
        p = p + radial * (w * math.sin(tw))          # the twisted lower edge must not reach back into her
        out.append((p - up * w, p, p + up * w))
    return out


rib_objs = []
for name, ang, m_core, m_edge in RIBBONS:
    faces, mats = [], []
    for i in range(RIB_N):
        for row in (0, 1):
            a = i * 3 + row
            faces.append((a, a + 1, a + 4, a + 3))
            mats.append(row)
    o = obj("Ribbon" + name, [(0, 0, 0)] * ((RIB_N + 1) * 3), faces, m_core)
    o.data.materials.append(m_edge)
    for poly, mi in zip(o.data.polygons, mats):
        poly.material_index = mi
    rib_objs.append((o, name, ang))

for frame in ALL:
    k = K(frame)
    for o, name, ang in rib_objs:
        geo = None
        if INTRO + 1 <= k < CUT:
            c = (k - INTRO) % LOOP
            if 1 <= c < TURN_END + 17:
                geo = ribbon_geometry(c, ang)
        elif CUT <= k < CUT + 13:
            c = (CUT - 1 - INTRO) % LOOP + 1
            geo = scatter(*ribbon_geometry(c, ang), k, ang)
        vis(o, frame, geo is not None)
        if geo is None:
            continue
        rows = ribbon_verts(geo[0], geo[1], (min(k, CUT) - INTRO) % LOOP)
        RIB_PTS[(name, frame)] = [v.copy() for row in rows for v in row]
        for i, row in enumerate(rows):
            for j, p in enumerate(row):
                v = o.data.vertices[i * 3 + j]
                v.co = p
                v.keyframe_insert("co", frame=frame)

# ================================================================ rose petals: wound up in bar 3, poured out in bar 4
M_PETALS = [glow("PetalRed", (0.75, 0.004, 0.05), 0.55, 0.55), glow("PetalCrimson", (0.42, 0.0, 0.06), 0.55, 0.5),
            glow("PetalPink", (1.0, 0.13, 0.28), 0.65, 0.5)]


def petal_mesh(name, material, size):
    """A cupped rose petal: narrow at the stalk, broad and notched at the end."""
    outline = [(0.0, -0.50), (0.34, -0.22), (0.50, 0.14), (0.36, 0.45), (0.11, 0.50), (0.0, 0.40), (-0.11, 0.50),
               (-0.36, 0.45), (-0.50, 0.14), (-0.34, -0.22)]
    verts = [(0.0, 0.0, -0.10 * size)] + [(x * size, y * size, (x * x + y * y) * 0.35 * size) for x, y in outline]
    n = len(outline)
    return obj(name, verts, [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)], material)


PETALS = []
N_PETALS = 84
for i in range(N_PETALS):
    PETALS.append({
        "a0": i * 2.399963 + random.uniform(-0.2, 0.2),
        "r": random.uniform(0.47, 0.80),
        "h": 0.25 + 1.70 * ((i * 0.618034) % 1.0),
        "d": random.uniform(0.0, 13.0),
        "fall": random.uniform(0.0, 7.0),
        "ph": random.uniform(0, 6.28),
        "spd": random.uniform(0.42, 0.62),
        "size": random.uniform(0.082, 0.112),
    })


def petal_state(p, c):
    """(position, rotation, scale) at loop frame c, or None. Everything is gone again before the loop ends."""
    c0 = 74.0 + p["d"]
    if c < c0 or c >= LOOP - 1:
        return None
    x, fwd = place_of(c)
    y0 = yaw_of(74)
    turn = math.radians(p["spd"] * (yaw_of(min(c, TURN_END)) - y0))
    if c > TURN_END:
        turn += math.radians(p["spd"] * 60.0) * (1.0 - math.exp(-(c - TURN_END) / 7.0))
    a = p["a0"] + turn
    rise = rc.ramp(c, c0, c0 + 22.0)
    z = 0.03 + p["h"] * rise
    r = p["r"] * (0.86 + 0.14 * rise)
    t_fall = max(c - (TURN_END + p["fall"]), 0.0) / FPS
    out = rc.ramp(c, TURN_END - 2, TURN_END + 16)
    r += 0.12 * out
    # in front of her face, step aside while pouring down, so the bow is seen
    rel = math.atan2(math.sin(a - CAM_ANGLE), math.cos(a - CAM_ANGLE))
    sector = math.radians(34.0)
    if abs(rel) < sector:
        side = 1.0 if rel >= 0 else -1.0
        a += (side * sector - rel) * out
    if t_fall > 0:
        z = z - (0.85 * t_fall + 2.0 * t_fall * t_fall)
    flut = math.sin(c * 0.31 + p["ph"])
    z += 0.025 * flut * rise
    landed = z <= 0.018
    if landed:
        z = 0.018 + 0.006 * (p["ph"] % 1.0)
    else:
        r += 0.035 * flut * (1.0 if t_fall > 0 else 0.3)
    s = rc.ramp(c, c0, c0 + 4.0) * (1.0 - rc.ramp(c, LOOP - 13.0 + (p["ph"] % 4.0), LOOP - 2.0))
    if s <= 0.02:
        return None
    rot = (0.15, -0.1, p["ph"]) if landed else (1.1 + 0.8 * math.sin(c * 0.23 + p["ph"]), 0.7 * flut,
                                                p["ph"] + c * 0.16)
    return Vector((x + r * math.cos(a), -fwd + r * math.sin(a), z)), rot, s


petal_objs = []
for i, p in enumerate(PETALS):
    o = petal_mesh("Petal%02d" % i, M_PETALS[i % 3], p["size"])
    petal_objs.append((o, p))

for frame in ALL:
    k = K(frame)
    for i, (o, p) in enumerate(petal_objs):
        st = None
        if INTRO <= k < CUT:
            st = petal_state(p, (k - INTRO) % LOOP)
        vis(o, frame, st is not None)
        if st:
            rc.key(o, frame, loc=st[0], rot=st[1], scale=st[2])
            POS[(o.name, frame)] = st[0].copy()

# ================================================================ camera
R.frame_stage(look_z=LOOK.z, zoom=1.0)
R.cam_views["front34"] = CAM_POS
R.cam_views["front"] = LOOK + Vector((0, -5.9, 1.6))
R.cam_views["side"] = LOOK + Vector((5.9, 0, 1.6))
R.cam_views["far"] = LOOK + Vector((-rc.HEIGHT * 5.0, -rc.HEIGHT * 10.0, rc.HEIGHT * 4.5))
R.cam.location = R.cam_views["front34"]

# ================================================================ checks and extra stills
STEP_FRAMES = [
    -3, 7, SNAP - 2, SNAP, SNAP + 3, SNAP + 8,                            # standing, raise, snap, floor opening
    SNAP + 14, INTRO - 1,                                                 # partner pose
    INTRO + 8, INTRO + 18, INTRO + 27, INTRO + 36,                        # bar 1
    INTRO + 45, INTRO + 54, INTRO + 63, INTRO + 72,                       # bar 2
    INTRO + 80, INTRO + 87, INTRO + 93, INTRO + 99, INTRO + 104,          # bar 3
    INTRO + 110, INTRO + 116, INTRO + 122, INTRO + 130, INTRO + 138,      # bar 4
    INTRO + LOOP - 1, INTRO + LOOP, INTRO + LOOP + 12, INTRO + LOOP + 24,  # the seam
    INTRO + LOOP + 96, INTRO + LOOP + 116, CUT - 1, CUT + 4, CUT + 9, CUT + 20,
]


def queen_points(frame):
    scene.frame_set(frame)
    dg = bpy.context.evaluated_depsgraph_get()
    ev = R.mesh.evaluated_get(dg)
    me = ev.to_mesh()
    pts = [ev.matrix_world @ v.co for v in me.vertices]
    ev.to_mesh_clear()
    return pts


def moved(a, b):
    return max((x - y).length for x, y in zip(a, b))


def device_move(ka, kb):
    """Largest move of anything drawn both on frame ka and kb: ribbons, petals, footprints."""
    fa, fb = F(ka), F(kb)
    rib = pet = 0.0
    for _, name, _ in rib_objs:
        a, b = RIB_PTS.get((name, fa)), RIB_PTS.get((name, fb))
        if a and b:
            rib = max(rib, moved(a, b))
    for o, _ in petal_objs:
        a, b = POS.get((o.name, fa)), POS.get((o.name, fb))
        if a is not None and b is not None:
            pet = max(pet, (a - b).length)
    return rib, pet


def seam_report():
    print("SEAM turn speeds: bar1 %.2f, bar2 %.2f, spin %.2f deg/frame" % (V1, V2, SPIN_V))
    print("SEAM yaw at bar heads: %.2f %.2f %.2f %.2f end %.2f" % (
        yaw_of(0), yaw_of(36), yaw_of(72), yaw_of(108), yaw_of(LOOP - 1)))
    a, b = loop_body(0), loop_body(LOOP - 1)
    print("SEAM body state frame 143 vs 0: x %.5f fwd %.5f up %.5f yaw(mod 360) %.4f tilt %.4f/%.4f squash %.5f "
          "handL %.5f handR %.5f" % (
              b.x - a.x, b.fwd - a.fwd, b.up - a.up, ((b.yaw - a.yaw + 180) % 360) - 180,
              b.tilt_fwd - a.tilt_fwd, b.tilt_side - a.tilt_side, b.squash - a.squash,
              (Vector(b.hands["L"]) - Vector(a.hands["L"])).length,
              (Vector(b.hands["R"]) - Vector(a.hands["R"])).length))
    cache = {k: queen_points(F(k)) for k in range(INTRO - 1, CUT)}
    seam = INTRO + LOOP
    for label, k in (("loop seam (bar4->bar1)", seam), ("bar1->bar2", seam + 36), ("bar2->bar3", seam + 72),
                     ("bar3->bar4", seam + 108), ("opening->bar1", INTRO), ("second loop seam", INTRO + 2 * LOOP)):
        rib, pet = device_move(k - 1, k) if k - 1 >= INTRO else (0.0, 0.0)
        print("SEAM %-24s body %.4f m (frame before %.4f, after %.4f)  ribbon %.4f  petal %.4f" % (
            label, moved(cache[k], cache[k - 1]), moved(cache[k - 1], cache[k - 2]) if k - 2 >= INTRO - 1 else 0.0,
            moved(cache[k + 1], cache[k]), rib, pet))
    print("SEAM loop1 vs loop2 same frame, body %.6f m" % max(
        moved(cache[INTRO + c], cache[INTRO + LOOP + c]) for c in range(LOOP)))
    worst_r = worst_p = 0.0
    for c in range(LOOP):
        for _, name, _ in rib_objs:
            a, b = RIB_PTS.get((name, F(INTRO + c))), RIB_PTS.get((name, F(INTRO + LOOP + c)))
            if (a is None) != (b is None):
                worst_r = 99.0
            elif a:
                worst_r = max(worst_r, moved(a, b))
        for o, _ in petal_objs:
            a, b = POS.get((o.name, F(INTRO + c))), POS.get((o.name, F(INTRO + LOOP + c)))
            if (a is None) != (b is None):
                worst_p = 99.0
            elif a is not None:
                worst_p = max(worst_p, (a - b).length)
    print("SEAM loop1 vs loop2: ribbons %.6f m, petals %.6f m (99 = shown in one loop only)" % (worst_r, worst_p))
    speeds = [(moved(cache[INTRO + LOOP + c], cache[INTRO + LOOP + c - 1]), c) for c in range(LOOP)]
    print("SEAM fastest body frame %.4f m at loop frame %d" % max(speeds))
    print("SEAM yaw step at the seam %.3f deg; largest yaw step in the loop %.2f deg" % (
        ((yaw_of(0) - yaw_of(LOOP - 1) + 180) % 360) - 180,
        max(yaw_of(c) - yaw_of(c - 1) for c in range(1, LOOP))))


def check_report():
    """Scan every frame: hands in the body, anything under the floor, distance from the standing spot, ribbons / petals
    inside the queen, glide never stopping."""
    low = (9.0, 0)
    far = (0.0, 0)
    hand = (9.0, 0, "")
    reach = (0.0, 0)
    rib_in = pet_in = 0
    worst_in = 0.0
    for frame in ALL:
        k = K(frame)
        b = R.body_at(frame)
        pts = queen_points(frame)
        z = min(p.z for p in pts)
        if z < low[0]:
            low = (z, k)
        d = max(math.hypot(p.x, p.y) for p in pts)
        if d > far[0]:
            far = (d, k)
        for s in ("L", "R"):
            h = b.hands.get(s)
            if not h:
                continue
            gap = math.hypot(h[0], h[1]) - rc.body_radius(h[2]) - rc.HAND_R
            if gap < hand[0]:
                hand = (gap, k, s)
            r = (Vector(h) - Vector(rc.SHOULDER)).length / (Vector(rc.HAND_REST) - Vector(rc.SHOULDER)).length
            if r > reach[0]:
                reach = (r, k)
        Mi = b.matrix().inverted()

        def inside(p):
            q = Mi @ p
            if not 0.0 < q.z < rc.HEIGHT:
                return 0.0
            return max(rc.body_radius(q.z) - math.hypot(q.x, q.y), 0.0)
        for _, name, _ in rib_objs:
            for p in RIB_PTS.get((name, frame), []):
                v = inside(p)
                if v > 0.005:
                    rib_in += 1
                    worst_in = max(worst_in, v)
                low_r = p.z
                if low_r < -0.001:
                    print("CHECK ribbon under the floor", k, low_r)
        for o, _ in petal_objs:
            p = POS.get((o.name, frame))
            if p is not None and inside(p) > 0.005:
                pet_in += 1
    print("CHECK lowest queen point %.4f m (emote frame %d)" % low)
    print("CHECK furthest queen point from the standing spot %.3f m (frame %d), limit %.3f" % (
        far[0], far[1], rc.SKIRT_R + rc.HALF_STEP))
    print("CHECK smallest hand-surface gap to the body %.4f m (frame %d, %s) - negative = sunk in" % hand)
    print("CHECK largest arm reach %.3f (frame %d), limit 1.35" % reach)
    print("CHECK ribbon points inside the body %d (deepest %.3f), petal frames inside the body %d" % (
        rib_in, worst_in, pet_in))
    print("CHECK path: largest distance of the middle from the spot %.3f m" % max(
        math.hypot(*place_of(c)) for c in range(LOOP)))
    print("CHECK slowest glide in bars 1-2 (frames 14-56): %.4f m/frame" % min(
        math.dist(place_of(c), place_of(c - 1)) for c in range(14, 57)))


def rose_head(name, loc, size, tilt):
    """A stand-in rose with a stem, for the fourth loop's still."""
    root = bpy.data.objects.new(name, None)
    scene.collection.objects.link(root)
    root.location = loc
    root.rotation_euler = tilt
    parts = []
    for j, (n, rad, z, lean, s) in enumerate(((6, 0.42, 0.0, 0.55, 1.0), (5, 0.26, 0.12, 0.95, 0.85),
                                              (3, 0.10, 0.22, 1.30, 0.65))):
        for i in range(n):
            a = 2 * math.pi * i / n + j * 0.6
            o = petal_mesh("%s_p%d_%d" % (name, j, i), M_PETALS[(j + 1) % 3 if j else 0], size * s)
            o.parent = root
            o.location = (rad * size * math.cos(a), rad * size * math.sin(a), z * size + size * 0.18)
            o.rotation_euler = (lean, 0, a - math.pi / 2)
            parts.append(o)
    bud = rc.ball(name + "_bud", size * 0.17, (0, 0, 0), M_PETALS[1])
    bud.parent, bud.location = root, (0, 0, size * 0.38)
    stem = rc.cyl(name + "_stem", size * 0.055, size * 2.0, (0, 0, 0), M_LEAF, verts=6)
    stem.parent, stem.location = root, (0, 0, -size * 0.95)
    for side in (-1, 1):
        leaf = petal_mesh("%s_leaf%d" % (name, side), M_LEAF, size * 0.62)
        leaf.parent = root
        leaf.location = (side * size * 0.25, 0, -size * (0.75 + 0.25 * side))
        leaf.rotation_euler = (0.3, 0.5 * side, -side * 1.3)


def roses_still():
    """Fourth loop, bar 4: the invisible guests throw roses and the shower is far bigger. One still."""
    frame = F(INTRO + LOOP + TURN_END + 13)
    rnd = random.Random(7)
    for i in range(13):                                   # in the air, flying in from the edge of the floor
        side = -1 if i % 2 == 0 else 1
        u = rnd.uniform(0.25, 0.85)
        start = CAM_RIGHT * (side * rnd.uniform(1.25, 1.6)) + FACE_CAM * rnd.uniform(-0.6, 0.5) + Vector((0, 0, 0.5))
        end = CAM_RIGHT * (side * rnd.uniform(0.30, 0.75)) + Vector((0, 0, rnd.uniform(0.15, 0.9)))
        p = start.lerp(end, u)
        p.z += 1.15 * math.sin(math.pi * u) * rnd.uniform(0.55, 1.0)
        rose_head("Thrown%d" % i, p, rnd.uniform(0.13, 0.17),
                  (rnd.uniform(-0.9, 0.9), side * rnd.uniform(0.7, 1.8), rnd.uniform(0, 6.28)))
    for i in range(9):                                    # already landed round her skirt
        a = CAM_ANGLE + math.radians((-100, -72, -48, -24, 22, 46, 70, 104, 160)[i])
        r = rnd.uniform(0.55, 0.92)
        rose_head("Landed%d" % i, Vector((r * math.cos(a), r * math.sin(a), 0.06)), 0.13,
                  (rnd.uniform(1.25, 1.55), 0.0, rnd.uniform(0, 6.28)))
    for i in range(230):
        a = rnd.uniform(0, 6.28)
        r = rnd.uniform(0.50, 1.35)
        z = rnd.uniform(0.02, 2.35) if i < 190 else 0.02
        rel = math.atan2(math.sin(a - CAM_ANGLE), math.cos(a - CAM_ANGLE))
        if abs(rel) < math.radians(30) and 0.5 < z < 1.6:
            a += math.copysign(math.radians(45), rel)
        o = petal_mesh("Shower%d" % i, M_PETALS[i % 3], rnd.uniform(0.07, 0.11))
        o.location = (r * math.cos(a), r * math.sin(a), z)
        o.rotation_euler = (rnd.uniform(0.4, 1.6) if z > 0.05 else 0.1, rnd.uniform(-0.6, 0.6), rnd.uniform(0, 6.28))
    scene.frame_set(frame)
    scene.render.resolution_x = scene.render.resolution_y = 640
    R.cam.location = R.cam_views["front34"]
    scene.render.filepath = os.path.join(R.out, NAME + "_stills", "fourth_loop_roses.png")
    bpy.ops.render.render(write_still=True)


R.views = R.views or ["front34"]
if MODE == "at":
    frames = [int(v) for v in _argv[3].split(",")]
    R.mode = "stills"
    R.finish(stills=[k / float(FPS) for k in frames], still_views=tuple(R.views), still_size=640, sheet=False)
else:
    R.finish(stills=[k / float(FPS) for k in STEP_FRAMES], still_views=tuple(R.views) if len(_argv) > 2 else
             ("front34", "far"), still_size=420)
if MODE == "seam":
    seam_report()
elif MODE == "check":
    check_report()
elif MODE == "roses":
    roses_still()
