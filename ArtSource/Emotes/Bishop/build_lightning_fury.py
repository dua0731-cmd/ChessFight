# Bishop anger (paid, the face of the set) "벼락" - Blender preview of Docs/Project/EMOTE_SCRIPTS_BISHOP.md section 3.5.
#
# A long sigh: the body slumps and the gold halo flickers out. He straightens slowly and puts one hand out: the halo
# relights black-red and spiky, four candlesticks light at the diagonal corners, a big tactics book floats up and flips
# its own pages, the shadow grows long. He slams the book shut and throws both arms to the sky: four beams of light rise
# from the candles and cross into an X above him, a storm cloud gathers. The bolt hits the bead on HIS OWN head: he
# stretches stiff and flashes, the candles go out, the book turns to ash, the halo pops. Twitching, creaky fingertips
# with static, smoke off the bead, a tiny rain cloud that follows him, a long sigh, he shoos it away.
#
# Run: blender -b --factory-startup --python build_lightning_fury.py -- <stills|video|blend> [out_dir] [views]
#      LSTILLS="0.1,0.5" (env) renders only those emote times; LVIEWS / LSIZE choose views and size.
#
# Every prop and effect is a SIMPLE STAND-IN so the user can judge the staging; nothing goes into the game.
#
# Layout (metres, the bishop faces -Y = "fwd"; +X is HIS left, the screen's right in the close view):
#   * he stands turned BASE_YAW; the book floats in front of him in that turned frame, spine pointing away from him
#   * the four candlesticks stand on the diagonals of the floor (world), below waist height

import math, os, random, sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bishop_common as bc
import bpy
from mathutils import Matrix, Vector

NAME = "bishop_lightning_fury"
LENGTH = 5.98
FPS = bc.FPS
BASE_YAW = 17.0
random.seed(17)

# ---------------------------------------------------------------- beat times (seconds of emote time)
T_FLICK0, T_OUT = 0.30, 0.82        # 1: the gold halo stutters ... and is gone ("pisik")
T_SLUMP = 0.66                      #    bottom of the sigh
T_RISE0, T_RISE1 = 0.92, 1.45       # 2: straightens slowly
T_HAND = 1.22                       #    one hand forward
T_DARK = 1.36                       #    the black-red halo flares on
T_CANDLE_UP = 1.24
T_LIGHT = (1.46, 1.56, 1.66, 1.76)  #    "hwareureuk" x4
T_BOOK0, T_BOOK1 = 1.52, 1.82       #    the book floats up
T_FLIPS = (1.84, 1.98, 2.12)        #    pages turn by themselves (cut short on purpose)
FLIP_DUR = 0.20
T_SLAM = 2.52                       # 3: "tak!" the book is shut
T_SKY0, T_SKY1 = 2.66, 2.94         #    both arms up
T_BEAM0, T_BEAM1 = 2.72, 3.06       #    beams climb from the candles
T_CLOUD0, T_CLOUD1 = 2.76, 3.14
T_CALL = 3.30                       #    "strike!" arms jab higher
T_BOLT = 3.50                       # 4: the bolt
T_STIFF1 = 3.92                     #    end of the rigid flashing
T_TIPS0, T_TIPS1 = 4.06, 4.50       # 5: creaky fingertips together
T_ZAP0, T_ZAP1 = 4.22, 4.66         #    static between them
T_RAIN_IN = 4.06                    #    the tiny rain cloud
T_RAIN0 = 4.22
T_GLIDE0, T_GLIDE1 = 4.50, 4.78     #    sidles away; the cloud follows
T_SIGH0, T_SIGH1 = 4.78, 5.12       #    long sigh
T_SHOO0, T_SHOO1 = 5.14, 5.58       #    shoos it
T_GONE0, T_GONE1 = 5.44, 5.76       #    the cloud breaks up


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
            w = {'s': bc.smooth(u), 'b': back_out(u), 'i': u * u, 'o': 1 - (1 - u) ** 2}[e]
            if isinstance(a[1], tuple):
                return tuple(p + (q - p) * w for p, q in zip(a[1], b[1]))
            return a[1] + (b[1] - a[1]) * w
    return keys[-1][1]


# ---------------------------------------------------------------- the book's place (needed by the hands too)
BOOK_F = 0.43           # centre of the spine, forward of his axis
BOOK_U = 0.585          # spine height
PAGE_W = 0.238          # one page, sideways
PAGE_D = 0.295          # spine length
BOOK_TILT = 38.0        # the pages lean toward the viewer (and the camera)

# ---------------------------------------------------------------- the body
CLIPS = {}


def clip_curve(name, f0, f1, u, what="lean"):
    """0..1 timing taken from a clip value between two of its frames (0 at f0, 1 at f1)."""
    c = CLIPS[name]
    get = (lambda f: c.lean(f)[0]) if what == "lean" else (lambda f: c.hands(f)["R"][2])
    a, b = get(f0), get(f1)
    return min(max((get(bc.span(f0, f1, u)) - a) / (b - a), 0.0), 1.0)


def stepped(u, n=5):
    """Creaky motion: n small jerks instead of a glide."""
    u = min(max(u, 0.0), 1.0) * n
    i = math.floor(u)
    return min((i + back_out((u - i) / 0.55, 2.6) if u - i < 0.55 else i + 1.0) / n, 1.05)


def twitch(t):
    """Electric shivers after the strike: strength 0..1."""
    return bc.ramp(t, T_STIFF1, T_STIFF1 + 0.02) * (1.0 - bc.ramp(t, 4.30, 4.62)) \
        + 0.8 * bc.bump(t, 4.62, 4.74)


def body_core(t):
    yaw = track(t, [
        (0.0, 0.0), (0.24, BASE_YAW + 4.0, 'o'), (0.70, BASE_YAW + 10.0), (1.00, BASE_YAW + 10.0),
        (1.16, BASE_YAW - 8.0),                              # the side glance before he starts
        (1.40, BASE_YAW), (T_BOLT, BASE_YAW), (T_STIFF1, BASE_YAW), (T_GLIDE0, BASE_YAW + 6.0),
        (T_GLIDE1, BASE_YAW + 22.0), (5.10, BASE_YAW + 16.0), (T_SHOO0 + 0.10, BASE_YAW - 4.0),
        (T_SHOO1, BASE_YAW), (5.96, 0.0)])
    # 1: breath in (taller), then the long sigh: squash and lean forward. The lean follows the timing of Mixamo
    #    "Relieved Sigh" frames 37 - 49
    squash = track(t, [
        (0.0, 0.0), (0.26, -0.055, 'o'), (0.34, -0.055), (T_SLUMP, 0.100), (0.76, 0.088, 'o'), (T_RISE0, 0.095),
        (T_RISE1, -0.012), (1.62, -0.012), (T_SLAM - 0.20, -0.030), (T_SLAM - 0.08, -0.040),
        (T_SLAM + 0.01, 0.060, 'i'), (T_SKY0, 0.020), (T_SKY1, -0.050, 'b'), (T_CALL - 0.10, -0.035),
        (T_CALL - 0.03, 0.030), (T_CALL + 0.07, -0.065, 'o'), (T_BOLT - 0.02, -0.055),
        (T_BOLT + 0.05, -0.150, 'o'), (T_BOLT + 0.16, -0.112), (T_STIFF1 - 0.06, -0.118),
        (T_STIFF1 + 0.06, 0.075, 'o'), (4.10, 0.030), (4.50, 0.045), (T_GLIDE1, 0.020),
        (T_SIGH0 + 0.10, -0.040, 'o'), (T_SIGH1, 0.080), (T_SHOO0 + 0.08, -0.015, 'b'), (T_SHOO1, 0.0),
        (5.92, 0.0)])
    tilt_fwd = track(t, [(0.0, 0.0), (0.26, -2.5, 'o'), (0.34, -2.5)])
    if t >= 0.34:
        u = (t - 0.34) / (T_SLUMP - 0.34)
        tilt_fwd = -2.5 + 10.5 * clip_curve("Sigh_Relieved", 37, 49, u)
    if t >= T_RISE0:
        tilt_fwd = track(t, [
            (T_RISE0, 8.0), (T_RISE1, -1.0), (T_DARK + 0.12, -3.0, 'o'), (1.80, -1.0), (2.00, 3.0),
            (T_SLAM - 0.16, 2.0), (T_SLAM - 0.07, -3.0, 'o'), (T_SLAM + 0.01, 8.0, 'i'), (T_SKY0, 4.0),
            (T_SKY1, -6.0, 'b'), (T_CALL - 0.08, -5.0), (T_CALL - 0.02, -1.0), (T_CALL + 0.08, -7.0, 'o'),
            (T_BOLT - 0.02, -6.0), (T_BOLT + 0.05, 0.0, 'o'), (T_STIFF1, 0.0), (T_STIFF1 + 0.10, 6.0, 'o'),
            (4.40, 4.0), (T_GLIDE0, 2.0), (T_GLIDE1, -1.0)])
    if t >= T_SIGH0:
        u = (t - T_SIGH0 - 0.10) / (T_SIGH1 - T_SIGH0 - 0.10)
        tilt_fwd = track(t, [(T_SIGH0, -1.0), (T_SIGH0 + 0.10, -3.0)]) if u <= 0 else \
            -3.0 + 10.0 * clip_curve("Sigh_Relieved", 37, 49, u)
    if t >= T_SIGH1:
        tilt_fwd = track(t, [(T_SIGH1, 7.0), (T_SHOO0 + 0.10, -4.0, 'b'), (T_SHOO1, -2.0), (T_GONE1, 0.0)])
    tilt_side = track(t, [
        (0.0, 0.0), (0.30, -1.5), (T_SLUMP, 3.0), (T_RISE0, 3.0), (1.16, -4.5, 'b'), (T_RISE1, 0.0),
        (1.90, 3.5), (2.30, 3.0), (T_SLAM, 0.0), (T_STIFF1, 0.0), (4.05, -3.5), (T_GLIDE0, 0.0),
        (T_GLIDE1 - 0.10, -5.0), (T_GLIDE1 + 0.08, 2.0), (T_SIGH1, -2.0), (T_SHOO0 + 0.08, 4.0, 'b'),
        (T_SHOO0 + 0.22, 1.0), (T_SHOO0 + 0.33, 4.5), (T_SHOO1, 1.0), (5.90, 0.0)])
    # 4: rigid, buzzing while the current runs
    stiff = bc.ramp(t, T_BOLT + 0.02, T_BOLT + 0.06) * (1.0 - bc.ramp(t, T_STIFF1 - 0.06, T_STIFF1))
    f = int(round(t * FPS))
    buzz = (1.0, -1.0, 0.35, -0.6)[f % 4]
    tilt_side += 2.4 * stiff * buzz
    yaw += 3.0 * stiff * (1.0, -0.4, -1.0, 0.7)[f % 4]
    # 5: the twitches, the jerk timing loosely after Mixamo "Being Electrocuted" (frames 1 - 30, played 3x fast)
    k = twitch(t)
    jolt = (CLIPS["Electrocuted"].lean(1 + (t - T_STIFF1) * 90 % 30)[0]) / 8.0 if k > 0 else 0.0
    tilt_side += k * (2.6 * math.sin(t * 2 * math.pi * 9.0) * (1.0 if (f // 5) % 2 == 0 else 0.15) + jolt)
    squash += k * 0.022 * math.sin(t * 2 * math.pi * 7.0) * (1.0 if (f // 4) % 2 == 0 else 0.0)
    squash -= 0.020 * bc.bump(t, T_ZAP1 - 0.04, T_ZAP1 + 0.10)
    up = 0.030 * bc.pulse(t, T_BOLT, 0.05, 0.28)
    # 5: sidles away diagonally (to his left-front), glides back at the very end
    gx = track(t, [(0.0, 0.0), (T_GLIDE0, 0.0), (T_GLIDE1, 0.215, 'b'), (T_SHOO1, 0.215), (5.95, 0.0)])
    gf = track(t, [(0.0, 0.0), (T_GLIDE0, 0.0), (T_GLIDE1, 0.105, 'b'), (T_SHOO1, 0.105), (5.95, 0.0)])
    tilt_side += 1.0 * bc.settle(t, T_GLIDE1, 5.0, 10.0)
    lean = math.hypot(tilt_fwd, tilt_side)
    reach = bc.FOOT_R * min(lean / 2.0, 1.0) / lean if lean > 1e-6 else 0.0
    e = bc.env(t, LENGTH, 0.10, 0.20)
    return bc.Body(x=gx, fwd=gf, up=up, yaw=yaw * e, tilt_fwd=tilt_fwd * e, tilt_side=tilt_side * e,
                   pivot=(tilt_side * reach, tilt_fwd * reach), squash=squash * e)


# ---------------------------------------------------------------- hands (bishop-local: out, fwd, up)
REST = (0.332, -0.013, 0.635)
DROOP = (0.200, 0.080, 0.430)       # arms hanging, heavy
FORWARD = (0.115, 0.300, 0.715)     # the commanding hand
EDGE = (0.262, 0.235, 0.690)        # hands on the two outer edges of the open book
SHUT = (0.105, 0.285, 0.690)        # ... and pressing the closed book
SKY = (0.308, -0.010, 0.875)
SKY_JAB = (0.290, 0.000, 0.895)
STIFF = (0.395, 0.000, 0.700)       # flung straight out
CREAK_FROM = (0.300, 0.085, 0.555)
TIPS_APART = (0.112, 0.250, 0.625)  # a finger of air between the two balls: the static jumps across
TIPS = (0.079, 0.250, 0.625)
SHOO_IN = (0.215, 0.075, 0.885)
SHOO_OUT = (0.352, 0.020, 0.815)

COMMON = [(0.0, REST), (0.26, (0.335, 0.020, 0.700), 'o'), (0.34, (0.335, 0.020, 0.700)), (T_SLUMP + 0.04, DROOP),
          (T_RISE0 + 0.06, DROOP)]
R_HAND = COMMON + [
    (T_HAND + 0.14, FORWARD, 'b'), (1.80, FORWARD), (2.10, (0.150, 0.270, 0.735)), (2.28, (0.255, 0.215, 0.700)),
    (T_SLAM - 0.08, EDGE, 'o'), (T_SLAM, SHUT, 'i'), (T_SLAM + 0.10, SHUT)]
L_HAND = COMMON + [
    (T_HAND + 0.10, (0.190, -0.070, 0.520)), (2.20, (0.190, -0.050, 0.540)),
    (T_SLAM - 0.08, EDGE, 'o'), (T_SLAM, SHUT, 'i'), (T_SLAM + 0.10, SHUT)]
AFTER = [
    (T_SKY1, SKY, 'b'), (T_CALL - 0.09, SKY), (T_CALL - 0.02, (0.260, 0.040, 0.850)), (T_CALL + 0.08, SKY_JAB, 'o'),
    (T_BOLT - 0.02, SKY_JAB), (T_BOLT + 0.04, STIFF, 'o'), (T_STIFF1 - 0.02, STIFF),
    (T_TIPS0, CREAK_FROM, 'o')]


def hand_at(t, side):
    keys = R_HAND if side == "R" else L_HAND
    if t < T_SLAM + 0.10:
        return track(t, keys)
    h = track(t, [(T_SLAM + 0.10, SHUT)] + AFTER)
    # 3: up to the sky along the hand path of Mixamo "2H Cast Spell Upward" (frames 37 - 45)
    if T_SKY0 <= t < T_SKY1:
        u = (t - T_SKY0) / (T_SKY1 - T_SKY0)
        w = clip_curve("CastUp_2H", 37, 45, u, "hand")
        h = tuple(bc.lerp(a, b, w) for a, b in zip(SHUT, SKY))
    if t >= T_TIPS0:
        # 5: creaks in to fingertips, one finger of air first, then touches ("ttadak")
        w = stepped((t - T_TIPS0) / (T_ZAP0 - T_TIPS0 + 0.16), 5)
        h = tuple(bc.lerp(a, b, w) for a, b in zip(CREAK_FROM, TIPS_APART))
        if t >= T_ZAP0 + 0.16:
            h = track(t, [(T_ZAP0 + 0.16, TIPS_APART), (T_ZAP1 - 0.10, TIPS_APART), (T_ZAP1, TIPS, 'i'),
                          (T_ZAP1 + 0.05, TIPS_APART, 'o'), (T_GLIDE1, TIPS), (T_SIGH0 + 0.10, (0.180, 0.150, 0.640)),
                          (T_SIGH1, DROOP)])
    if t >= T_SIGH1:
        if side == "R":
            h = track(t, [(T_SIGH1, DROOP), (T_SIGH1 + 0.04, (0.300, 0.090, 0.640), 'o'), (T_SHOO0 + 0.08, SHOO_IN), (T_SHOO0 + 0.14, SHOO_OUT, 'o'),
                          (T_SHOO0 + 0.23, SHOO_IN), (T_SHOO0 + 0.33, SHOO_OUT, 'o'), (T_SHOO1, SHOO_OUT),
                          (5.95, REST)])
        else:
            h = track(t, [(T_SIGH1, DROOP), (T_SHOO1, DROOP), (5.95, REST)])
    k = twitch(t)
    if k > 0:
        ph = 0.0 if side == "L" else 2.1
        s = math.sin(t * 2 * math.pi * 11.0 + ph) * (1.0 if (int(round(t * FPS)) // 4) % 2 == 0 else 0.2)
        h = (h[0] + 0.010 * k * s, h[1] - 0.006 * k * s, h[2] + 0.022 * k * s)
    return h


def body(t):
    b = body_core(t)
    b.hands = {"L": hand_at(t, "L"), "R": hand_at(t, "R")}
    return b


# ---------------------------------------------------------------- scene
R = bc.setup(NAME, floor_ring=False)
for clip_name in ("Sigh_Relieved", "CastUp_2H", "Electrocuted"):
    CLIPS[clip_name] = bc.Clip(clip_name)
R.bake(body, LENGTH)
scene = R.scene
F = R.f
FRAMES = range(1, R.total + 1)

# close camera: high enough for the storm cloud, the candles around him and the long shadow
centre = Vector((0.12, 0.0, 1.17))
R.frame_stage(look_z=1.13, zoom=1.22)
far_view = R.cam_views["far"]
R.target.location = centre
AZ, ELEV, DIST = math.radians(13.0), math.radians(15.0), 4.42
R.cam_views["front34"] = centre + Vector((-math.sin(AZ), -math.cos(AZ), 0)) * DIST * math.cos(ELEV) \
    + Vector((0, 0, DIST * math.sin(ELEV)))
R.cam_views["far"] = far_view
R.cam.location = R.cam_views["front34"]
VIEW_DIR = (R.cam_views["front34"] - centre).normalized()
CAM_RIGHT = Vector((0, 0, 1)).cross(VIEW_DIR).normalized()
CAM_UP = VIEW_DIR.cross(CAM_RIGHT).normalized()
TURN = Matrix.Rotation(math.radians(BASE_YAW), 4, 'Z')


def show_between(objs, t0, t1):
    for o in objs:
        bc.key_show(o, 1, False)
        bc.key_show(o, F(t0), True)
        bc.key_show(o, F(t1), False)


def frames(a, b):
    return range(F(a), F(b) + 1)


def empty(name, parent=None, loc=(0, 0, 0)):
    o = bpy.data.objects.new(name, None)
    scene.collection.objects.link(o)
    if parent:
        o.parent = parent
    o.location = loc
    return o


def facing_camera(p, roll=0.0, scale=1.0):
    """Matrix of a flat thing drawn in its local XZ plane, turned to the close camera."""
    M = Matrix((CAM_RIGHT, -VIEW_DIR, CAM_UP)).transposed().to_4x4()
    M = M @ Matrix.Rotation(roll, 4, 'Y') @ Matrix.Diagonal((scale, scale, scale, 1.0))
    M.translation = p
    return M


def flat(name, pts, material):
    o = bc.mesh_from(name, [(x, 0, z) for x, z in pts], [tuple(range(len(pts)))], material)
    o.visible_shadow = False
    return o


def glow_mat(name, color, strength, alpha=0.99):
    """Flat light: colour from emission only, so the sun and the bright sky do not wash it out."""
    m = bc.mat(name, color, rough=1.0, emission=strength, alpha=alpha)
    b = bc.bsdf(m)
    b.inputs["Base Color"].default_value = (0, 0, 0, 1)
    b.inputs["Specular IOR Level"].default_value = 0.0
    return m


def rays(name, t0, dur, place, angles, r0, r1, length, width, material):
    """Short lines bursting out from a point."""
    for i, deg in enumerate(angles):
        a = math.radians(deg)
        o = flat("%s%d" % (name, i), [(-width * 0.4, 0), (width * 0.4, 0), (width, length), (-width, length)], material)
        show_between([o], t0, t0 + dur)
        for f in frames(t0, t0 + dur):
            u = (f - F(t0)) / max(1, F(t0 + dur) - F(t0))
            g = bc.lerp(r0, r1, 1 - (1 - u) ** 2)
            p = place(f) + (CAM_RIGHT * math.sin(a) + CAM_UP * math.cos(a)) * g + VIEW_DIR * 0.05
            bc.key_matrix(o, f, facing_camera(p, a, max(0.1, 1.0 - 0.75 * u * u)))


def zigzag(name, pts, width, material):
    """A jagged flat stroke through points given as (x, z) in its own plane, thick at the start, thin at the end."""
    left, right = [], []
    n = len(pts)
    for i, (x, z) in enumerate(pts):
        a = Vector((pts[max(i - 1, 0)][0], pts[max(i - 1, 0)][1]))
        b = Vector((pts[min(i + 1, n - 1)][0], pts[min(i + 1, n - 1)][1]))
        d = (b - a).normalized()
        nrm = Vector((-d.y, d.x))
        w = width * (1.0 - 0.62 * i / (n - 1))
        left.append((x + nrm.x * w, z + nrm.y * w))
        right.append((x - nrm.x * w, z - nrm.y * w))
    verts = [(x, 0, z) for x, z in left] + [(x, 0, z) for x, z in right]
    faces = [(i, i + 1, n + i + 1, n + i) for i in range(n - 1)]
    o = bc.mesh_from(name, verts, faces, material)
    o.visible_shadow = False
    return o


def head_at(f, z=bc.TOP_Z):
    return bc.head_pos(R.body_at(f), z)


def hand_world(f, side):
    b = R.body_at(f)
    sx = 1.0 if side == "L" else -1.0
    o, fw, u = b.hands.get(side, REST)
    return b.matrix() @ Vector((sx * o, -fw, u))


SPARK_GOLD = bc.mat("SparkGold", (1.0, 0.50, 0.02), 0.6, emission=2.0)
SPARK_RED = bc.mat("SparkRed", (0.75, 0.0, 0.004), 0.6, emission=0.9)
DARK_LINE = bc.mat("DarkLine", (0.05, 0.02, 0.09), 0.9)
WIND = bc.mat("Wind", (0.92, 0.95, 1.0), 1.0, emission=0.9)
ZAP_M = glow_mat("Zap", (0.05, 0.35, 1.0), 1.6)
ZAP_IN = glow_mat("ZapIn", (0.80, 0.95, 1.0), 2.2)


# ---------------------------------------------------------------- the halo: gold, out, black-red, pop
halo = bc.Halo(radius=0.18, thickness=0.032)
FLICKS = ((0.30, 0.36), (0.46, 0.54), (0.62, 0.67), (0.72, 0.76))      # dark gaps, getting longer
for f in FRAMES:
    t = R.t(f)
    style, scale, glow, spin, jitter, z, lean = None, 1.0, 1.0, 0.0, 0.0, None, (0.0, 0.0)
    b = R.body_at(f)
    if 0.0 <= t < T_OUT:
        style = "gold"
        scale = back_out(t / 0.12, 2.0) if t < 0.12 else 1.0
        if any(a <= t < c for a, c in FLICKS):
            style = None
        k = bc.ramp(t, T_FLICK0, T_OUT)
        glow = 1.2 - 0.85 * k
        scale *= 1.0 - 0.18 * k
        lean = (14.0 * k, -16.0 * k)                                    # sags crooked as it dies
        z = bc.HALO_Z + (head_at(f).z - bc.TOP_Z) - 0.05 * k
    elif T_DARK <= t < T_BOLT + 0.20:
        style = "dark"
        if t < T_DARK + 0.14 and (f % 2) and t > T_DARK + 0.02:
            style = None                                                # catches with a stutter
        scale = 1.22 * back_out((t - T_DARK) / 0.24, 3.2)
        spin = (t - T_DARK) * 80.0
        glow = 1.0 + 0.5 * math.sin(t * 2 * math.pi * 3.0)
        jitter = 0.004 + 0.008 * bc.ramp(t, T_SKY0, T_CALL)
        if t >= T_BOLT:                                                 # swells like a bulb ... "pat"
            u = (t - T_BOLT) / 0.20
            scale = 1.22 + 0.75 * bc.smooth(u)
            glow = 6.0 if (f // 2) % 2 == 0 else 2.0
            z = bc.HALO_Z + 0.02
    halo.key(f, b, style, scale=scale, glow=glow, spin=spin, z=z, jitter=jitter, lean=lean)


def halo_point(f):
    return Vector((head_at(f).x, head_at(f).y, bc.HALO_Z + (head_at(f).z - bc.TOP_Z)))


# "pisik": a little grey puff where the gold halo died
GREY = bc.mat("SmokeGrey", (0.42, 0.42, 0.46), 1.0)
for i in range(5):
    o = bc.ball("Pisik%d" % i, 1.0, (0, 0, -5), GREY)
    a = math.tau * i / 5
    show_between([o], T_OUT, T_OUT + 0.42)
    p0 = halo_point(F(T_OUT)) + Vector((0, 0, -0.05))
    for f in frames(T_OUT, T_OUT + 0.42):
        u = (R.t(f) - T_OUT) / 0.42
        p = p0 + Vector((math.cos(a) * (0.10 + 0.12 * u), math.sin(a) * (0.10 + 0.12 * u), 0.10 * u + 0.02 * (i % 2)))
        bc.key(o, f, loc=p, scale=max(0.001, 0.055 * (0.5 + u) * (1.0 - bc.ramp(u, 0.45, 1.0))))
rays("PisikDrop", T_OUT, 0.26, lambda f: halo_point(F(T_OUT)), (150, 180, 210), 0.10, 0.20, 0.09, 0.012, DARK_LINE)
# the sighs: breath strokes from under the face, drooping
BREATH = bc.mat("Breath", (0.75, 0.86, 1.0), 1.0, emission=1.0)
for n_, t0 in (("SighA", 0.38), ("SighB", T_SIGH0 + 0.12)):
    for j in range(3):
        o = flat("%s%d" % (n_, j), [(-0.009, 0.0), (0.0, -0.009), (0.21, 0.006), (0.18, 0.034), (0.0, 0.013)], BREATH)
        ta = t0 + 0.06 * j
        show_between([o], ta, ta + 0.36)
        for f in frames(ta, ta + 0.36):
            u = (R.t(f) - ta) / 0.36
            mouth = R.body_at(f).matrix() @ Vector((-0.02, -0.215, 0.84))
            fwd = R.body_at(f).matrix().to_3x3() @ Vector((0, -1, 0))
            p = mouth + fwd * (0.05 + 0.20 * u) - CAM_RIGHT * (0.06 + 0.10 * u) + Vector((0, 0, 0.05 * (1 - j) - 0.12 * u * u))
            roll = math.radians(180 - 14 * (j - 1) - 18 * u)
            bc.key_matrix(o, f, facing_camera(p + VIEW_DIR * 0.06, roll, max(0.05, 1.0 - bc.ramp(u, 0.55, 1.0))))
# the black-red halo catches: dark red bursts, then thorny sparks off it while it burns
rays("Relight", T_DARK, 0.30, halo_point, (-110, -70, -35, 0, 35, 70, 110), 0.27, 0.42, 0.14, 0.022, SPARK_RED)
for i, (tb, a) in enumerate(((1.75, -80), (2.10, 75), (2.40, -60), (2.85, 85), (3.15, -90), (3.36, 70))):
    pts = [(0.0, 0.0), (0.03, 0.04), (-0.005, 0.07), (0.04, 0.12)]
    o = zigzag("HaloCrackle%d" % i, pts, 0.010, SPARK_RED)
    show_between([o], tb, tb + 0.14)
    for f in frames(tb, tb + 0.14):
        rr = math.radians(a)
        p = halo_point(f) + (CAM_RIGHT * math.sin(rr) + CAM_UP * math.cos(rr) * 0.5) * 0.29
        bc.key_matrix(o, f, facing_camera(p + VIEW_DIR * 0.04, rr + (0.3 if f % 2 else -0.2), 1.0))
# "pat": the bulb bursts
rays("HaloPop", T_BOLT + 0.20, 0.26, lambda f: halo_point(F(T_BOLT)), (-130, -95, -60, 60, 95, 130),
     0.30, 0.62, 0.15, 0.026, SPARK_RED)
for i in range(10):
    o = bc.box("HaloShard%d" % i, (0.05, 0.022, 0.022), (0, 0, -5), bc.mat("HaloShardM%d" % i, bc.HALO_DARK, 0.5,
                                                                          emission=0.5))
    a = math.tau * i / 10
    v = Vector((math.cos(a) * 1.1, math.sin(a) * 1.1, 0.8 + 0.5 * (i % 3)))
    show_between([o], T_BOLT + 0.20, T_BOLT + 0.66)
    for f in frames(T_BOLT + 0.20, T_BOLT + 0.66):
        dt = R.t(f) - T_BOLT - 0.20
        p = halo_point(F(T_BOLT)) + v * dt + Vector((0, 0, -4.0 * dt * dt))
        bc.key(o, f, loc=p, rot=(dt * 17 + i, dt * 11, a), scale=max(0.001, 1.0 - bc.ramp(dt, 0.28, 0.46)))


# ---------------------------------------------------------------- the shadow that grows long
shadow = bc.Shadow(R, angle=34.0)
for f in FRAMES:
    t = R.t(f)
    L = track(t, [(T_DARK, 1.0), (2.30, 1.55), (T_SKY1, 1.75), (T_BOLT, 1.80), (T_BOLT + 0.06, 0.75),
                  (T_STIFF1, 1.0)])
    horns = bc.ramp(t, 1.90, 2.35) * (1.0 - bc.ramp(t, T_BOLT, T_BOLT + 0.04))
    sway = 2.5 * math.sin(t * 2 * math.pi * 0.9) * bc.ramp(t, T_DARK, 2.0) * (1.0 - bc.ramp(t, T_BOLT, T_BOLT + 0.05))
    shadow.key(f, show=0.0 <= t <= LENGTH, horns=horns, length=L, width=1.0 + 0.10 * (L - 1.0), sway=sway)


# ---------------------------------------------------------------- four candlesticks at the diagonal corners
BRASS = bc.mat("CandleBrass", bc.BRASS, 0.35, metallic=0.6)
WAX = bc.mat("Wax", (0.90, 0.84, 0.66), 0.6, emission=0.05)
WICK = bc.mat("Wick", (0.03, 0.02, 0.02), 0.9)
FLAME_OUT = glow_mat("FlameOut", (1.0, 0.16, 0.0), 1.3)
FLAME_IN = glow_mat("FlameIn", (1.0, 0.70, 0.08), 1.7)
CANDLE_XY = 0.53
CORNERS = ((-CANDLE_XY, -CANDLE_XY), (CANDLE_XY, -CANDLE_XY), (CANDLE_XY, CANDLE_XY), (-CANDLE_XY, CANDLE_XY))
FLAME_Z = 0.555          # below the waist (0.62)
CANDLE_OFF = (4.66, 4.92)


def flame_mesh(name, r, h, material):
    o = bc.cyl(name, r, h * 0.62, (0, 0, h * 0.31), material, verts=10, cone_top=0.002)
    base = bc.ball(name + "_b", r, (0, 0, 0.0), material)
    o = bc.join([o, base], name)
    scene.cursor.location = (0, 0, 0)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    o.visible_shadow = False
    return o


candle_lights = []
for i, (cx, cy) in enumerate(CORNERS):
    n_ = "Candle%d" % i
    parts = [bc.cyl(n_ + "Foot", 0.085, 0.030, (0, 0, 0.015), BRASS),
             bc.cyl(n_ + "Stem", 0.022, 0.300, (0, 0, 0.180), BRASS),
             bc.ball(n_ + "Knop", 0.042, (0, 0, 0.170), BRASS),
             bc.cyl(n_ + "Dish", 0.070, 0.022, (0, 0, 0.335), BRASS),
             bc.cyl(n_ + "Wax", 0.036, 0.160, (0, 0, 0.425), WAX),
             bc.cyl(n_ + "Wick", 0.006, 0.030, (0, 0, 0.517), WICK)]
    stick = bc.join(parts, n_)
    scene.cursor.location = (0, 0, 0)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    up_t = T_CANDLE_UP + 0.03 * i
    show_between([stick], up_t, CANDLE_OFF[1])
    for f in frames(up_t, CANDLE_OFF[1]):
        t = R.t(f)
        s = back_out((t - up_t) / 0.20, 2.2) * (1.0 - bc.ramp(t, *CANDLE_OFF))
        bc.key(stick, f, loc=(cx, cy, 0), scale=max(0.001, s))
    lit = T_LIGHT[i]
    fo = flame_mesh(n_ + "Flame", 0.050, 0.180, FLAME_OUT)
    fi = flame_mesh(n_ + "FlameIn", 0.028, 0.110, FLAME_IN)
    show_between([fo, fi], lit, T_BOLT + 0.04)
    for f in frames(lit, T_BOLT + 0.04):
        t = R.t(f)
        s = back_out((t - lit) / 0.14, 3.5)
        flick = 1.0 + 0.16 * math.sin(f * 2.3 + i * 1.9) + 0.08 * math.sin(f * 5.1 + i)
        big = 1.0 + 0.45 * bc.ramp(t, T_BEAM0 - 0.10, T_BEAM0 + 0.10)
        lean = 0.10 * math.sin(f * 1.7 + i * 2.0)
        bc.key(fo, f, loc=(cx, cy, FLAME_Z), rot=(lean, lean * 0.6, 0), scale=(s, s, s * flick * big))
        to_cam = Vector((VIEW_DIR.x, VIEW_DIR.y, 0)).normalized() * 0.030
        bc.key(fi, f, loc=Vector((cx, cy, FLAME_Z - 0.006)) + to_cam, rot=(lean, lean * 0.6, 0),
               scale=(s, s, s * flick * big))
    p = Vector((cx, cy, FLAME_Z + 0.05))
    rays("Light%d" % i, lit, 0.20, lambda f, p=p: p, (-70, -25, 25, 70), 0.06, 0.15, 0.07, 0.012, SPARK_GOLD)
    # blown out by the strike: a wisp of smoke from each wick
    for j in range(4):
        o = bc.ball("%sSmoke%d" % (n_, j), 1.0, (0, 0, -5), GREY)
        t0 = T_BOLT + 0.04 + 0.09 * j
        show_between([o], t0, t0 + 0.55)
        for f in frames(t0, t0 + 0.55):
            u = (R.t(f) - t0) / 0.55
            pos = Vector((cx + 0.035 * math.sin(u * 7 + j * 2 + i), cy, FLAME_Z - 0.03 + 0.30 * u))
            bc.key(o, f, loc=pos, scale=max(0.001, 0.028 * (0.7 + 0.6 * u) * (1.0 - bc.ramp(u, 0.5, 1.0))))
    d = bpy.data.lights.new(n_ + "Glow", 'POINT')
    d.color = (1.0, 0.45, 0.10)
    d.shadow_soft_size = 0.1
    lo = bpy.data.objects.new(n_ + "Glow", d)
    scene.collection.objects.link(lo)
    lo.location = (cx, cy, FLAME_Z + 0.12)
    for f in FRAMES:
        t = R.t(f)
        d.energy = 6.0 * bc.ramp(t, lit, lit + 0.10) * (1.0 if t < T_BOLT else 0.0)
        d.keyframe_insert("energy", frame=f)


# ---------------------------------------------------------------- the beams: from the four flames UP into an X
BEAM_M = glow_mat("BeamOut", (1.0, 0.22, 0.0), 1.25, alpha=0.80)
BEAM_IN = glow_mat("BeamIn", (1.0, 0.80, 0.20), 1.6)
CROSS = Vector((0.0, 0.0, 1.88))        # the four beams cross here, above the halo, and run on into the cloud
OVER = 1.24                             # how far past the crossing (1.0 = stops at it)
for i, (cx, cy) in enumerate(CORNERS):
    a = Vector((cx, cy, FLAME_Z + 0.10))
    end = a + (CROSS - a) * OVER
    d = end - a
    L = d.length
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    for n_, rad, m, lift in (("Beam%d" % i, 0.019, BEAM_M, 0.0), ("BeamCore%d" % i, 0.008, BEAM_IN, 0.022)):
        o = bc.cyl(n_, rad, 1.0, (0, 0, 0.5), m, verts=10)
        scene.cursor.location = (0, 0, 0)
        bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
        o.visible_shadow = False
        o.rotation_mode = 'QUATERNION'
        o.rotation_quaternion = q
        side = Vector((VIEW_DIR.x, VIEW_DIR.y, 0)).normalized() * lift
        show_between([o], T_BEAM0, T_BOLT)
        for f in frames(T_BEAM0, T_BOLT):
            t = R.t(f)
            g = bc.ramp(t, T_BEAM0, T_BEAM1)
            w = 1.0 + 0.25 * math.sin(f * 2.0 + i) + 0.5 * bc.pulse(t, T_CALL, 0.04, 0.16)
            o.location = a + side
            o.scale = (w, w, max(0.001, L * g))
            o.keyframe_insert("location", frame=f)
            o.keyframe_insert("scale", frame=f)
    # beads of light running up the beam
    for j in range(3):
        b_ = bc.ball("BeamBead%d_%d" % (i, j), 0.034, (0, 0, -5), BEAM_IN)
        b_.visible_shadow = False
        show_between([b_], T_BEAM1 - 0.06, T_BOLT)
        for f in frames(T_BEAM1 - 0.06, T_BOLT):
            u = ((R.t(f) - T_BEAM1) * 2.4 + j / 3.0) % 1.0
            bc.key(b_, f, loc=a + d * u, scale=1.0 - 0.3 * u)
star_pts = []
for i in range(8):
    an = math.pi / 4 * i
    r_ = 0.17 if i % 4 == 0 else (0.13 if i % 2 == 0 else 0.032)
    star_pts.append((r_ * math.sin(an), r_ * math.cos(an)))
cross_star = flat("CrossStar", star_pts, BEAM_IN)
show_between([cross_star], T_BEAM1, T_BOLT)
for f in frames(T_BEAM1, T_BOLT):
    u = (R.t(f) - T_BEAM1)
    bc.key_matrix(cross_star, f, facing_camera(CROSS + VIEW_DIR * 0.05, u * 2.5,
                                               back_out(u / 0.14, 3.0) * (1.0 + 0.15 * math.sin(f * 2.4))))


# ---------------------------------------------------------------- the storm cloud
CLOUD_C = Vector((0.02, 0.0, 2.34))
STORM_M = bc.mat("Storm", bc.STORM, 0.95)
STORM_M2 = bc.mat("Storm2", (0.17, 0.16, 0.23), 0.95)
BOLT_M = glow_mat("Bolt", (1.0, 0.55, 0.0), 1.15)
BOLT_EDGE = glow_mat("BoltEdge", (0.55, 0.13, 0.0), 0.8)
BOLT_IN = glow_mat("BoltIn", (1.0, 0.97, 0.70), 2.6)
PUFFS = ((-0.36, 0.00, -0.02, 0.150), (-0.18, -0.06, 0.06, 0.205), (0.06, 0.02, 0.10, 0.235),
         (0.28, -0.04, 0.04, 0.190), (0.43, 0.03, -0.04, 0.130), (-0.08, -0.10, -0.04, 0.170),
         (0.17, -0.09, -0.04, 0.165), (-0.24, 0.12, 0.00, 0.160), (0.18, 0.13, 0.00, 0.160))
SIDE = Matrix.Rotation(-AZ, 4, 'Z')          # the cloud's long side toward the close camera
for i, (x, y, z, r) in enumerate(PUFFS):
    o = bc.ball("Cloud%d" % i, r, (0, 0, -5), STORM_M if i % 3 else STORM_M2)
    o.visible_shadow = False
    t0 = T_CLOUD0 + 0.03 * ((i * 4) % 9)
    t1 = T_STIFF1 + 0.10
    show_between([o], t0, t1)
    home = CLOUD_C + (SIDE @ Vector((x, y, z)))
    away = SIDE @ Vector((x, y, z))
    for f in frames(t0, t1):
        t = R.t(f)
        u = bc.ramp(t, t0, t0 + 0.30)
        go = bc.ramp(t, T_BOLT + 0.14, t1)
        churn = Vector((0.018 * math.sin(f * 0.31 + i), 0.0, 0.014 * math.sin(f * 0.43 + i * 2)))
        pos = CLOUD_C.lerp(home, back_out(u, 1.4)) + away * (1.1 * (1 - u) + 0.9 * go) + churn
        s = (0.15 + 0.85 * u) * (1.0 - go) * (1.0 + 0.10 * bc.pulse(t, T_BOLT, 0.03, 0.20))
        bc.key(o, f, loc=pos, scale=(max(0.001, s * 1.10), max(0.001, s), max(0.001, s * 0.82)))
# flickers inside it: short bright forks on its near face
FORK = [(0.0, 0.08), (-0.035, 0.015), (0.005, 0.01), (-0.03, -0.075)]
for i, (tb, x, z) in enumerate(((3.00, -0.18, 0.00), (3.10, 0.24, 0.02), (3.20, 0.00, 0.07), (3.27, -0.30, -0.02),
                                (3.34, 0.14, -0.03), (3.41, -0.08, 0.02), (3.44, 0.30, 0.00))):
    o = zigzag("CloudFlash%d" % i, FORK, 0.018, BOLT_IN)
    show_between([o], tb, tb + 0.07)
    p = CLOUD_C + CAM_RIGHT * x + CAM_UP * z + VIEW_DIR * 0.34
    for f in frames(tb, tb + 0.07):
        bc.key_matrix(o, f, facing_camera(p, 0.15 * (i % 3 - 1), 1.25 if f % 2 else 1.0))
dl = bpy.data.lights.new("CloudLight", 'POINT')
dl.color = (1.0, 0.85, 0.35)
dlo = bpy.data.objects.new("CloudLight", dl)
scene.collection.objects.link(dlo)
dlo.location = CLOUD_C + VIEW_DIR * 0.45
for f in FRAMES:
    t = R.t(f)
    k = 7.0 * sum(bc.pulse(t, a, 0.02, 0.07) for a in (3.00, 3.10, 3.20, 3.27, 3.34, 3.41, 3.44))
    if T_BOLT <= t < T_STIFF1:
        k += 26.0 if (f // 2) % 2 == 0 else 3.0
    dl.energy = k
    dl.keyframe_insert("energy", frame=f)


# ---------------------------------------------------------------- 4: the bolt, from the cloud to the bead
def bolt_path(variant, top, bottom):
    """(x, z) points in the camera-facing plane, relative to the bead."""
    rnd = random.Random(40 + variant)
    h = (top - bottom).dot(Vector((0, 0, 1)))
    pts = [((top - bottom).dot(CAM_RIGHT) + 0.02, h)]
    xs = (0.15, -0.09, 0.12, -0.07, 0.05) if variant % 2 == 0 else (-0.13, 0.11, -0.12, 0.08, -0.04)
    for k, x in enumerate(xs):
        pts.append((x + rnd.uniform(-0.025, 0.025), h * (1.0 - (k + 1) / 6.0)))
    pts.append((0.0, 0.0))
    return pts


bead = head_at(F(T_BOLT + 0.06))
for v in range(3):
    top = CLOUD_C + Vector((0, 0, -0.05))
    pts = bolt_path(v, top, bead)
    edge_o = zigzag("BoltEdge%d" % v, pts, 0.092, BOLT_EDGE)
    glow_o = zigzag("Bolt%d" % v, pts, 0.064, BOLT_M)
    core_o = zigzag("BoltCore%d" % v, pts, 0.028, BOLT_IN)
    branch = zigzag("BoltBranch%d" % v, [pts[2], (pts[2][0] + (0.24 if v % 2 else -0.24), pts[2][1] - 0.07),
                                         (pts[2][0] + (0.20 if v % 2 else -0.20), pts[2][1] - 0.16),
                                         (pts[2][0] + (0.36 if v % 2 else -0.36), pts[2][1] - 0.30)], 0.022, BOLT_M)
    for f in FRAMES:
        t = R.t(f)
        on = T_BOLT <= t < T_BOLT + 0.32 and ((f - F(T_BOLT)) // 2) % 3 == v
        if t > T_BOLT + 0.20:
            on = on and (f % 2 == 0)
        for o, lift in ((edge_o, 0.09), (glow_o, 0.10), (core_o, 0.11), (branch, 0.095)):
            bc.key_show(o, f, on)
            if on:
                b_now = head_at(f)
                bc.key_matrix(o, f, facing_camera(b_now + VIEW_DIR * lift))
rays("Strike", T_BOLT, 0.30, head_at, (-130, -100, -70, -40, 40, 70, 100, 130), 0.10, 0.38, 0.18, 0.034, BOLT_M)
rays("StrikeIn", T_BOLT + 0.06, 0.26, head_at, (-115, -55, 55, 115), 0.08, 0.30, 0.12, 0.020, BOLT_IN)
hit_ring = bc.ring("StrikeRing", 0.10, 0.016, (0, 0, -5), BOLT_M)
hit_ring.visible_shadow = False
show_between([hit_ring], T_BOLT, T_BOLT + 0.24)
for f in frames(T_BOLT, T_BOLT + 0.24):
    u = (R.t(f) - T_BOLT) / 0.24
    bc.key(hit_ring, f, loc=head_at(f), scale=(1 + 3.5 * u, 1 + 3.5 * u, max(0.05, 1 - u)))
# the floor ring at his feet: the current runs out
floor_ring = bc.ring("GroundRing", 0.30, 0.014, (0, 0, 0.012), ZAP_M)
floor_ring.visible_shadow = False
show_between([floor_ring], T_BOLT + 0.04, T_BOLT + 0.34)
for f in frames(T_BOLT + 0.04, T_BOLT + 0.34):
    u = (R.t(f) - T_BOLT - 0.04) / 0.30
    bc.key(floor_ring, f, loc=(0, 0, 0.012), scale=(1 + 1.6 * u, 1 + 1.6 * u, max(0.05, 1 - u)))
# the body flashes (its own colour only, never the screen), then stays a little sooty and recovers
FLASH = ((1.0, 0.80, 0.12), 0.95)
DARKF = ((0.02, 0.02, 0.06), 0.85)
for f in FRAMES:
    t = R.t(f)
    if T_BOLT <= t < T_STIFF1:
        col, k = FLASH if ((f - F(T_BOLT)) // 2) % 2 == 0 else DARKF
    else:
        col = (0.05, 0.04, 0.05)
        k = 0.55 * bc.ramp(t, T_STIFF1 - 0.02, T_STIFF1) * (1.0 - bc.ramp(t, 4.80, 5.70))
    R.key_tint(f, col, k)
# static crawling over him while he is struck and while he twitches
BODY_ZAPS = [(T_BOLT + 0.05 + 0.07 * i, z, s) for i, (z, s) in enumerate(
    ((1.05, -1), (0.45, 1), (0.85, 1), (0.25, -1), (1.20, 1), (0.60, -1)))] \
    + [(3.98, 1.02, 1), (4.10, 0.40, -1), (4.24, 1.15, -1), (4.40, 0.34, 1), (4.62, 0.98, 1)]
for i, (tb, z, s) in enumerate(BODY_ZAPS):
    o = zigzag("BodyZap%d" % i, [(0.0, 0.0), (0.035 * s, 0.045), (0.055 * s, -0.005), (0.10 * s, 0.035),
                                 (0.14 * s, -0.01)], 0.015, ZAP_M)
    show_between([o], tb, tb + 0.13)
    for f in frames(tb, tb + 0.13):
        p = R.body_at(f).matrix() @ Vector((0, 0, z)) + CAM_RIGHT * (s * (bc.body_radius(z) + 0.03)) + VIEW_DIR * 0.22
        bc.key_matrix(o, f, facing_camera(p, 0.4 if f % 2 else -0.15, 1.1 if f % 3 else 0.85))
# static between the fingertips ("ttadak")
for v in range(3):
    xs = (-1.0, -0.45, 0.0, 0.45, 1.0)
    zs = ((0, 0.025, -0.02, 0.022, 0), (0, -0.028, 0.018, -0.012, 0), (0, 0.010, 0.032, -0.025, 0))[v]
    a_ = zigzag("TipZap%d" % v, [(x * 0.095, z * 1.6) for x, z in zip(xs, zs)], 0.014, ZAP_M)
    b_ = zigzag("TipZapIn%d" % v, [(x * 0.095, z * 1.6) for x, z in zip(xs, zs)], 0.006, ZAP_IN)
    for f in FRAMES:
        t = R.t(f)
        on = T_ZAP0 <= t < T_ZAP1 and (f // 2) % 3 == v and not (4.40 < t < 4.47)
        mid = (hand_world(f, "L") + hand_world(f, "R")) * 0.5
        for o, lift in ((a_, 0.13), (b_, 0.14)):
            bc.key_show(o, f, on)
            if on:
                bc.key_matrix(o, f, facing_camera(mid + VIEW_DIR * lift, 0.0, 1.15))


def tip_mid(f):
    return (hand_world(f, "L") + hand_world(f, "R")) * 0.5


rays("Ttadak", T_ZAP1, 0.18, lambda f: tip_mid(F(T_ZAP1)) + VIEW_DIR * 0.12, (-100, -50, 0, 50, 100, 180),
     0.05, 0.16, 0.08, 0.012, ZAP_M)


# ---------------------------------------------------------------- 2 - 4: the tactics book
COVER = bc.mat("BookCover", bc.PLUM, 0.55)
PAGES = bc.mat("BookPages", bc.PAPER, 0.85, emission=0.12)
SQ_DARK = bc.mat("DiagramDark", (0.12, 0.05, 0.03), 0.9)
SQ_LIGHT = bc.mat("DiagramLight", (0.80, 0.55, 0.25), 0.9, emission=0.1)
INK = bc.mat("Ink", (0.10, 0.06, 0.04), 0.9)
ARROW = bc.mat("ArrowRed", (0.65, 0.01, 0.01), 0.8, emission=0.4)
GILT = bc.mat("Gilt", bc.GOLD, 0.3, metallic=0.7, emission=0.08)


def quad(name, x0, x1, y0, y1, z, material, parent):
    o = bc.mesh_from(name, [(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], [(0, 1, 2, 3)], material)
    o.parent = parent
    o.visible_shadow = False
    return o


def diagram(name, cx, z, parent, variant, up=1.0):
    """A chess diagram (5 x 5 board, a few pieces, a move arrow) and two lines of 'text' under it. Local +y = away
    from him = the bottom of the page as the viewer reads it. up = -1 draws it facing down (the back of a leaf)."""
    parts = []
    cell, n = 0.030, 5
    x0, y0 = cx - cell * n / 2, -0.105
    parts.append(quad(name + "_b", x0 - 0.006, x0 + cell * n + 0.006, y0 - 0.006, y0 + cell * n + 0.006,
                      z + 0.0005 * up, SQ_DARK, parent))
    parts.append(quad(name + "_w", x0, x0 + cell * n, y0, y0 + cell * n, z + 0.0010 * up, SQ_LIGHT, parent))
    for i in range(n):
        for j in range(n):
            if (i + j) % 2 == 0:
                parts.append(quad("%s_%d%d" % (name, i, j), x0 + i * cell, x0 + (i + 1) * cell, y0 + j * cell,
                                  y0 + (j + 1) * cell, z + 0.0015 * up, SQ_DARK, parent))
    rnd = random.Random(variant)
    for k in range(4):
        i, j = rnd.randrange(n), rnd.randrange(n)
        px, py = x0 + (i + 0.5) * cell, y0 + (j + 0.5) * cell
        m = INK if k % 2 else PAGES
        o = bc.mesh_from("%s_p%d" % (name, k), [(px + 0.011 * math.cos(a * math.tau / 8),
                                                 py + 0.011 * math.sin(a * math.tau / 8), z + 0.0022 * up)
                                                for a in range(8)], [tuple(range(8))], m)
        o.parent = parent
        parts.append(o)
    # the plotted move: a red diagonal arrow
    ax, ay = x0 + 0.5 * cell, y0 + 0.5 * cell
    bx, by = x0 + 3.6 * cell, y0 + 3.6 * cell
    if variant % 2:
        ax, bx = x0 + 4.5 * cell, x0 + 1.4 * cell
    d = Vector((bx - ax, by - ay)).normalized()
    nv = Vector((-d.y, d.x)) * 0.005
    o = bc.mesh_from(name + "_a", [(ax + nv.x, ay + nv.y, z + 0.003 * up), (ax - nv.x, ay - nv.y, z + 0.003 * up),
                                   (bx - nv.x, by - nv.y, z + 0.003 * up), (bx + nv.x, by + nv.y, z + 0.003 * up)],
                     [(0, 1, 2, 3)], ARROW)
    o.parent = parent
    h = bc.mesh_from(name + "_h", [(bx + nv.x * 3.2, by + nv.y * 3.2, z + 0.003 * up),
                                   (bx - nv.x * 3.2, by - nv.y * 3.2, z + 0.003 * up),
                                   (bx + d.x * 0.028, by + d.y * 0.028, z + 0.003 * up)], [(0, 1, 2)], ARROW)
    h.parent = parent
    parts += [o, h]
    for k in range(3):
        yy = y0 + cell * n + 0.022 + 0.022 * k
        parts.append(quad("%s_t%d" % (name, k), cx - 0.072, cx + (0.072 if k < 2 else 0.020), yy, yy + 0.007,
                          z + 0.001 * up, INK, parent))
    return parts


book = empty("Book")
halves, book_parts = {}, []
for s, sx in (("L", 1.0), ("R", -1.0)):
    piv = empty("BookHalf" + s, book)
    halves[s] = (piv, sx)
    cov = bc.box("BookCover" + s, (PAGE_W + 0.018, PAGE_D + 0.030, 0.018), (sx * (PAGE_W + 0.018) / 2, 0, -0.020), COVER)
    stack = bc.box("BookStack" + s, (PAGE_W - 0.004, PAGE_D, 0.022), (sx * PAGE_W / 2, 0, 0.000), PAGES)
    corner = []
    for cy in (-1, 1):
        corner.append(bc.box("BookCorner%s%d" % (s, cy), (0.040, 0.040, 0.024),
                             (sx * (PAGE_W - 0.002), cy * (PAGE_D / 2 + 0.002), -0.020), GILT))
    # gold diamond on the outside of the cover: reads when the book is shut
    gem = bc.mesh_from("BookGem" + s, [(sx * PAGE_W * 0.5, -0.065, -0.0295), (sx * PAGE_W * 0.5 + 0.045, 0, -0.0295),
                                       (sx * PAGE_W * 0.5, 0.065, -0.0295), (sx * PAGE_W * 0.5 - 0.045, 0, -0.0295)],
                       [(0, 1, 2, 3)], GILT)
    for o in [cov, stack, gem] + corner:
        o.parent = piv
    book_parts += [cov, stack, gem] + corner
    book_parts += diagram("BookDia" + s, sx * PAGE_W / 2, 0.0112, piv, 3 if s == "L" else 8)
spine = bc.cyl("BookSpine", 0.016, PAGE_D + 0.030, (0, 0, -0.022), COVER)
spine.rotation_euler = (math.radians(90), 0, 0)
spine.parent = book
book_parts.append(spine)

leaves = []
for i in range(len(T_FLIPS)):
    piv = empty("Leaf%d" % i, book)
    parts = [quad("LeafPaper%d" % i, 0.004, PAGE_W - 0.006, -PAGE_D / 2 + 0.004, PAGE_D / 2 - 0.004, 0.0, PAGES, piv)]
    parts += diagram("LeafFront%d" % i, PAGE_W / 2, 0.0, piv, 11 + i)
    parts += diagram("LeafBack%d" % i, PAGE_W / 2, 0.0, piv, 21 + i, up=-1.0)
    leaves.append((piv, parts))


def book_frame(t):
    """World matrix of the open book's spine."""
    rise = bc.ramp(t, T_BOOK0, T_BOOK1)
    u = bc.lerp(0.10, BOOK_U, back_out((t - T_BOOK0) / (T_BOOK1 - T_BOOK0), 1.2))
    u += 0.012 * math.sin((t - T_BOOK1) * 2 * math.pi * 1.4) * bc.ramp(t, T_BOOK1, T_BOOK1 + 0.2) \
        * (1.0 - bc.ramp(t, T_SLAM - 0.25, T_SLAM - 0.10))
    shut = bc.ramp(t, T_SLAM - 0.09, T_SLAM)
    tilt = bc.lerp(BOOK_TILT, 6.0, shut)
    u += 0.035 * shut
    u -= 0.06 * bc.ramp(t, T_SLAM + 0.05, T_SKY1)            # it hangs there, shut, while his arms go up
    u += 0.010 * math.sin(t * 2 * math.pi * 1.2) * bc.ramp(t, T_SKY1, T_SKY1 + 0.2)
    fwd = BOOK_F + 0.065 * shut + 0.03 * bc.ramp(t, T_SLAM + 0.06, T_SKY1)
    p = TURN @ Vector((0.0, -fwd, u))
    # local +y = away from him; tilt raises the far... the NEAR edge, so the pages face the viewer
    M = Matrix.Translation(p) @ Matrix.Rotation(math.radians(BASE_YAW), 4, 'Z') @ Matrix.Rotation(math.pi, 4, 'Z') \
        @ Matrix.Rotation(math.radians(-tilt), 4, 'X')
    s = 0.3 + 0.7 * rise
    return M @ Matrix.Diagonal((s, s, s, 1.0))


T_ASH = T_BOLT + 0.06
for o in book_parts:
    show_between([o], T_BOOK0, T_ASH)
for f in frames(T_BOOK0, T_ASH):
    t = R.t(f)
    bc.key_matrix(book, f, book_frame(t))
    shut = bc.ramp(t, T_SLAM - 0.09, T_SLAM) ** 2
    bounce = 0.05 * bc.bump(t, T_SLAM + 0.02, T_SLAM + 0.14)
    for s, (piv, sx) in halves.items():
        # local x is mirrored by the half turn: rotate each half up about the spine
        bc.key(piv, f, rot=(0, -sx * (math.radians(88) * shut + math.radians(6) * (1 - shut) - bounce), 0))
for i, (piv, parts) in enumerate(leaves):
    show_between(parts, T_FLIPS[i] - 0.04, T_FLIPS[i] + FLIP_DUR + (0.0 if i < 2 else 0.04))
    for f in frames(T_FLIPS[i] - 0.04, T_FLIPS[i] + FLIP_DUR + 0.04):
        u = bc.smooth((R.t(f) - T_FLIPS[i]) / FLIP_DUR)
        lift = 0.016 + 0.004 * i
        bc.key(piv, f, loc=(0, 0, lift), rot=(0, -math.radians(6 + 168 * u), 0))
# "sararak": little strokes over the flipping pages
for i, tb in enumerate(T_FLIPS):
    rays("Flip%d" % i, tb + 0.02, 0.16, lambda f: book_frame(R.t(f)) @ Vector((0, 0, 0.16)), (-50, 0, 50),
         0.02, 0.09, 0.07, 0.009, WIND)
# "tak!": the slam
slam_p = book_frame(T_SLAM) @ Vector((0, 0, 0.09))
rays("Tak", T_SLAM, 0.20, lambda f: slam_p + VIEW_DIR * 0.12, (-110, -70, -30, 30, 70, 110, 160, -160),
     0.15, 0.30, 0.12, 0.022, SPARK_GOLD)
# turns to ash: dark flakes from the closed book's volume crumble down and scatter
ASH = [bc.mat("Ash%d" % i, c, 0.95) for i, c in enumerate(((0.03, 0.025, 0.025), (0.12, 0.11, 0.11),
                                                           (0.35, 0.33, 0.32)))]
EMBER = glow_mat("Ember", (1.0, 0.22, 0.0), 2.0)
M_ash = book_frame(T_ASH)
for i in range(90):
    lx, ly, lz = random.uniform(-0.04, 0.04), random.uniform(-0.15, 0.15), random.uniform(-0.02, 0.22)
    p0 = M_ash @ Vector((lx, ly, lz))
    size = random.uniform(0.016, 0.042)
    m = EMBER if i % 9 == 0 else ASH[i % 3]
    o = bc.mesh_from("Flake%d" % i, [(-size, -size * 0.4, 0), (size * 0.8, -size * 0.6, 0.006), (0, size, 0)],
                     [(0, 1, 2)], m)
    o.visible_shadow = False
    t0 = T_ASH
    delay = random.uniform(0.0, 0.22)
    vel = Vector((random.uniform(-0.45, 0.45), random.uniform(-0.45, 0.45), random.uniform(-0.1, 0.6)))
    if p0.x ** 2 + p0.y ** 2 > 1e-4:
        vel += Vector((p0.x, p0.y, 0)).normalized() * 0.25
    life = random.uniform(0.75, 1.15)
    show_between([o], t0, t0 + life)
    for f in frames(t0, t0 + life):
        dt = max(0.0, R.t(f) - t0 - delay)
        pos = p0 + vel * min(dt, 0.5) + Vector((0.05 * math.sin(dt * 9 + i), 0, -0.85 * dt * dt))
        pos.z = max(pos.z, 0.012)
        u = (R.t(f) - t0) / life
        bc.key(o, f, loc=pos, rot=(dt * 9 + i, dt * 7, i), scale=max(0.001, 1.0 - bc.ramp(u, 0.65, 1.0)))


# ---------------------------------------------------------------- 5: smoke from the bead
SMOKE = bc.mat("BeadSmoke", (0.20, 0.19, 0.22), 1.0)
for j in range(28):
    o = bc.ball("BeadSmoke%d" % j, 1.0, (0, 0, -5), SMOKE)
    o.visible_shadow = False
    t0 = T_STIFF1 - 0.04 + 0.048 * j
    life = 0.40
    show_between([o], t0, t0 + life)
    for f in frames(t0, t0 + life):
        u = (R.t(f) - t0) / life
        top = head_at(f)
        sway = 0.085 * math.sin(u * 7.5 - R.t(f) * 5.0) * u
        pos = top + Vector((0, 0, 0.03 + 0.27 * u)) + CAM_RIGHT * sway + VIEW_DIR * 0.02
        bc.key(o, f, loc=pos, scale=max(0.001, 0.030 * (0.6 + 0.9 * u) * (1.0 - bc.ramp(u, 0.6, 1.0))))


# ---------------------------------------------------------------- 5: the tiny rain cloud that follows him
RCLOUD_M = bc.mat("RainCloud", (0.13, 0.15, 0.22), 0.95)
DROP_M = bc.mat("RainDrop", (0.02, 0.16, 0.85), 0.4, emission=0.9)
RAIN_H = 1.88
SMALL = ((-0.135, 0.0, -0.005, 0.072), (-0.050, -0.02, 0.030, 0.096), (0.058, 0.01, 0.025, 0.090),
         (0.138, 0.0, -0.012, 0.064), (0.002, -0.04, -0.015, 0.078))
trail = {}
for f in FRAMES:                       # the cloud lags behind the head ("follows him around")
    target = Vector((head_at(f).x, head_at(f).y, RAIN_H))
    prev = trail.get(f - 1, target)
    trail[f] = prev.lerp(target, 0.17) if R.t(f) > T_GLIDE0 else target


def cloud_pos(f):
    t = R.t(f)
    p = trail[f] + Vector((0, 0, 0.014 * math.sin(t * 2 * math.pi * 1.3)))
    p.x += 0.012 * math.sin(t * 2 * math.pi * 0.8)
    # pushed by each swat of the right hand (away from that hand, toward the screen's right), then flung off
    push = 0.07 * bc.ramp(t, T_SHOO0 + 0.08, T_SHOO0 + 0.16) + 0.20 * bc.ramp(t, T_SHOO0 + 0.27, T_SHOO0 + 0.50)
    p += CAM_RIGHT * push + Vector((0, 0, 0.10 * bc.ramp(t, T_SHOO0 + 0.27, T_GONE1)))
    return p


for i, (x, y, z, r) in enumerate(SMALL):
    o = bc.ball("RainPuff%d" % i, r * 1.35, (0, 0, -5), RCLOUD_M)
    o.visible_shadow = False
    show_between([o], T_RAIN_IN, T_GONE1)
    offs = SIDE @ (Vector((x, y, z)) * 1.35)
    for f in frames(T_RAIN_IN, T_GONE1):
        t = R.t(f)
        born = back_out((t - T_RAIN_IN - 0.025 * i) / 0.18, 2.2) if t > T_RAIN_IN + 0.025 * i else 0.001
        go = bc.ramp(t, T_GONE0, T_GONE1)
        pos = cloud_pos(f) + offs * (1.0 + 2.8 * go) + Vector((0, 0, 0.05 * go * (i % 3 - 1)))
        s = born * (1.0 - go)
        bc.key(o, f, loc=pos, scale=(max(0.001, s * 1.12), max(0.001, s), max(0.001, s * 0.8)))
FALL_V = 1.9
for j in range(46):
    t0 = T_RAIN0 + j * 0.025
    if t0 > T_GONE0:
        break
    ang = (j * 2.39996) % math.tau
    rad = 0.035 + 0.125 * ((j * 0.618) % 1.0)
    ox, oy = rad * math.cos(ang), rad * math.sin(ang)
    o = bc.ball("Drop%d" % j, 1.0, (0, 0, -5), DROP_M)
    o.visible_shadow = False
    born = cloud_pos(F(t0)) + Vector((ox, oy, -0.08))
    # stops where it meets him (a splash), else on the floor
    here = R.body_at(F(t0))
    rel = math.hypot(born.x - here.x, born.y + here.fwd)
    stop = 0.02
    for z in [1.43 - 0.02 * k for k in range(0, 70)]:
        if rel < bc.body_radius(z):
            stop = z + 0.015
            break
    dur = max(0.07, (born.z - stop) / FALL_V)
    show_between([o], t0, t0 + dur)
    for f in frames(t0, t0 + dur):
        dt = min(R.t(f) - t0, dur)
        bc.key(o, f, loc=born + Vector((0, 0, -FALL_V * dt)), scale=(0.015, 0.015, 0.044))
    if j % 2 == 0:
        sp = born.copy()
        sp.z = stop
        rays("Splash%d" % j, t0 + dur, 0.09, lambda f, sp=sp: sp, (-65, 65), 0.012, 0.045, 0.028, 0.006, DROP_M)
# shooing: wind strokes off the hand, the cloud puffs away
for i, tb in enumerate((T_SHOO0 + 0.08, T_SHOO0 + 0.27)):
    rays("Shoo%d" % i, tb, 0.20, lambda f: hand_world(f, "R") + Vector((0, 0, 0.12)), (-15, 25, 65), 0.08, 0.20,
         0.13, 0.012, WIND)
gone_at = cloud_pos(F(T_GONE0 + 0.12))
rays("CloudGone", T_GONE0 + 0.14, 0.24, lambda f: gone_at, (-90, -45, 0, 45, 90, 135, -135, 180), 0.10, 0.27,
     0.08, 0.013, WIND)


# ---------------------------------------------------------------- numeric check of every frame
def check():
    dg = bpy.context.evaluated_depsgraph_get()
    low, far, far_t, tilt, reach, sink, sink_t = 1.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0
    for f in FRAMES:
        b = R.body_at(f)
        scene.frame_set(f)
        dg.update()
        ev = R.mesh.evaluated_get(dg)
        me = ev.to_mesh()
        low = min(low, min((ev.matrix_world @ v.co).z for v in me.vertices))
        ev.to_mesh_clear()
        c = b.matrix() @ Vector((0, 0, 0.30))
        d = math.hypot(c.x, c.y)
        if d > far:
            far, far_t = d, R.t(f)
        tilt = max(tilt, math.hypot(b.tilt_fwd, b.tilt_side))
        for o, fw, u in b.hands.values():
            reach = max(reach, (Vector((o, fw, u)) - Vector(bc.SHOULDER)).length / 0.25)
            s = bc.body_radius(u) + bc.HAND_R * 0.6 - math.hypot(o, fw)
            if s > sink:
                sink, sink_t = s, R.t(f)
    print("CHECK lowest %.3f stray %.3f at %.2f tilt %.1f reach %.2f hand_sink %.3f at %.2f"
          % (low, far, far_t, tilt, reach, sink, sink_t))

    def scan(objs, t0, t1, label):
        worst, worst_t, lowz, hand_in, hand_t = 0.0, 0.0, 9.0, 0.0, 0.0
        for f in frames(t0, t1):
            t = R.t(f)
            scene.frame_set(f)
            dg.update()
            inv = R.body_at(f).matrix().inverted()
            hands = [hand_world(f, s) for s in ("L", "R")]
            for o in objs:
                if o.type != 'MESH' or o.hide_render:
                    continue
                mw = o.matrix_world
                for v in o.data.vertices:
                    w = mw @ v.co
                    lowz = min(lowz, w.z)
                    q = inv @ w
                    inside = bc.body_radius(q.z) - math.hypot(q.x, q.y) if 0.0 < q.z < bc.HEIGHT else 0.0
                    if inside > worst:
                        worst, worst_t = inside, t
                    for h in hands:
                        g = bc.HAND_R - (w - h).length
                        if g > hand_in:
                            hand_in, hand_t = g, t
        print("CHECK %s inside_body %.3f at %.2f lowest %.3f hand_inside %.3f at %.2f"
              % (label, worst, worst_t, lowz, hand_in, hand_t))
    scan(book_parts, T_BOOK0, T_BOLT, "book")
    scan([p for _, ps in leaves for p in ps], T_FLIPS[0], T_FLIPS[-1] + FLIP_DUR, "leaves")
    scan([o for o in scene.objects if o.name.startswith("Candle") and o.type == 'MESH'], T_CANDLE_UP, T_BOLT, "candles")
    top = max((Vector((cx, cy, FLAME_Z)).z + 0.15 * 1.45 * 1.24 for cx, cy in CORNERS))
    print("CHECK flame top (with beam) %.3f  bead at strike %.3f  halo %.3f"
          % (top, head_at(F(T_BOLT + 0.06)).z, halo_point(F(T_BOLT)).z))
    for s in ("L", "R"):
        h = R.body_at(F(T_ZAP1)).hands[s]
        print("CHECK tips %s" % s, ["%.3f" % v for v in h])
    print("CHECK tips gap %.3f at zap, %.3f at touch" % (
        (hand_world(F(T_ZAP0 + 0.25), "L") - hand_world(F(T_ZAP0 + 0.25), "R")).length - 2 * bc.HAND_R,
        (hand_world(F(T_ZAP1), "L") - hand_world(F(T_ZAP1), "R")).length - 2 * bc.HAND_R))
    scene.frame_set(1)


check()

STILLS = [0.05, 0.28, 0.50, 0.66, 0.84, 1.00,          # 1
          1.16, 1.36, 1.50, 1.72, 1.92, 2.10,          # 2
          2.30, 2.45, 2.54, 2.82, 3.02, 3.22,          # 3
          3.38, 3.50, 3.54, 3.64, 3.80, 3.96,          # 4
          4.14, 4.34, 4.52, 4.66, 4.84, 5.04,          # 5
          5.20, 5.32, 5.46, 5.60, 5.76, 5.95]
extra = os.environ.get("LSTILLS")
if extra:
    R.finish(stills=[float(v) for v in extra.split(",")],
             still_views=tuple(os.environ.get("LVIEWS", "front34").split(",")),
             still_size=int(os.environ.get("LSIZE", "640")), sheet=True)
else:
    R.finish(stills=STILLS, still_size=360)
