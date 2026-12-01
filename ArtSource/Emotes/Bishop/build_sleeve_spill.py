# Bishop fluster (paid) "들통" - Blender preview of Docs/Project/EMOTE_SCRIPTS_BISHOP.md section 3.4.
#
# He startles (a "!" and sweat) and one little figure drops out of his right sleeve. He slides over it, and two cards and
# a scroll drop out of the left one. Waving "no, no!" with both arms pours everything out of both sleeves - figures,
# cards, scrolls, key rings and gold coins in a heap round his feet, one scroll rolling open on a chessboard. He freezes,
# puts his fingertips together, looks up under a crooked flickering halo and wiggles the heap away under his robe, which
# bulges. A sigh; one coin rolls out, spins, falls; he does not see it; the halo drops out.
#
# Run: blender -b --factory-startup --python build_sleeve_spill.py -- <stills|video|blend> [out_dir] [views]
#      (environment QSTILLS="0.3,1.2" renders just those times, front34, 640 px)
#
# Halo, items and the little effect strokes are simple stand-ins; nothing goes into the game.
#
# Layout: positions written turned(x, fwd, up) are in the frame turned BASE_YAW (x toward his left). He stands at its
# origin, covers the first figure to his right, flusters toward the cards on his left, and the heap rings the origin.
# Falling and swept items move in polar coordinates round his axis, so they go AROUND the robe, never through it.

import math, os, random, sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bishop_common as bc
import bpy
from mathutils import Matrix, Vector

NAME = "bishop_sleeve_spill"
LENGTH = 5.98
FPS = bc.FPS
BASE_YAW = 20.0
rnd = random.Random(11)

# ---------------------------------------------------------------- beat times (seconds of emote time)
T_JUMP = 0.12                       # 1: startle
T_DROP0, T_DROP1 = 0.42, 0.66       # the figure drops out of the right sleeve
T_COVER0, T_COVER1 = 1.04, 1.34     # 2: slides over it
T_CARD = (1.56, 1.76, 1.90)         # card, card, scroll leave the left sleeve
CARD_FALL = 0.26
T_RUSH0, T_RUSH1 = 2.02, 2.30       # flusters toward them
T_WAVE0, T_WAVE1 = 2.40, 3.52       # 3: "no, no!" - both sleeves pour
T_POUR0, T_POUR1 = 2.50, 3.30
T_ROLL0, T_ROLL1 = 3.18, 3.54       # the scroll rolls open
T_FREEZE = 3.52                     # 4: dead still in the heap
T_TIPS = 3.96
T_HALO = 4.08
T_SWEEP0, T_SWEEP1 = 4.34, 5.04
T_SIGH = 5.06                       # 5
T_COIN0, T_COIN1, T_COIN2 = 5.16, 5.42, 5.68     # rolls out, spins, lies flat
T_COIN_GONE = 5.86
T_HALO_DROP, T_HALO_OFF = 5.68, 5.84


def turned(x, fwd, up=0.0):
    return Matrix.Rotation(math.radians(BASE_YAW), 4, 'Z') @ Vector((x, -fwd, up))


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


# ---------------------------------------------------------------- the body
class Fat(bc.Body):
    """bc.Body plus `fat`: extra width only (the stuffed robe). Still one scale on the Hips bone."""
    __slots__ = ("fat",)

    def matrix(self):
        return bc.Body.matrix(self) @ Matrix.Diagonal((1 + self.fat, 1 + self.fat, 1.0, 1.0))


CLIPS = {}
REST = (0.332, -0.013, 0.635)
TIPS = (0.078, 0.240, 0.605)        # fingertips together, low in front
UP = (0.330, 0.050, 0.885)          # flung up and out
HUSH = (0.200, 0.190, 0.640)        # "nothing here"
REACH = (0.215, 0.235, 0.545)       # fumbling down toward the cards
FROZEN = (0.320, 0.110, 0.760)
SLUMP = (0.235, 0.050, 0.520)

# the two hands; the wave of step 3 is laid over these
L_HAND = [
    (0.0, REST), (0.10, (0.290, 0.070, 0.580), 'o'), (0.24, UP, 'b'), (0.80, UP), (1.02, HUSH),
    (1.30, TIPS, 'b'), (T_CARD[0] - 0.08, TIPS), (T_CARD[0] + 0.02, (0.300, 0.120, 0.720), 'b'),
    (T_CARD[2] + 0.06, (0.300, 0.120, 0.720)), (T_RUSH0 + 0.10, REACH, 'o'), (T_WAVE0, REACH),
    (T_WAVE1 - 0.10, FROZEN), (T_FREEZE, FROZEN, 'b'), (T_TIPS - 0.06, FROZEN), (T_TIPS + 0.10, TIPS, 'b'),
    (T_SIGH, TIPS), (T_SIGH + 0.18, SLUMP), (5.40, SLUMP), (5.56, TIPS, 'b'), (5.78, TIPS), (5.96, REST)]
R_HAND = [
    (0.0, REST), (0.10, (0.290, 0.070, 0.580), 'o'), (0.24, UP, 'b'), (0.80, UP), (1.02, HUSH),
    (1.30, TIPS, 'b'), (T_CARD[0] - 0.08, TIPS), (T_CARD[0] + 0.04, (0.260, 0.150, 0.760), 'b'),
    (T_RUSH0, (0.260, 0.150, 0.760)), (T_RUSH0 + 0.12, (0.090, 0.275, 0.600), 'o'), (T_WAVE0, (0.090, 0.275, 0.600)),
    (T_WAVE1 - 0.10, FROZEN), (T_FREEZE, (0.310, 0.130, 0.850), 'b'), (T_TIPS - 0.06, (0.310, 0.130, 0.850)),
    (T_TIPS + 0.10, TIPS, 'b'), (T_SIGH, TIPS), (T_SIGH + 0.18, SLUMP), (5.40, SLUMP), (5.56, TIPS, 'b'),
    (5.78, TIPS), (5.96, REST)]

WAVE_OPEN = (0.340, 0.030, 0.850)
WAVE_CROSS = {0: (0.020, 0.275, 0.745), 1: (0.030, 0.290, 0.575)}     # left crosses over, right under


def wave_w(t):
    return bc.ramp(t, T_WAVE0, T_WAVE0 + 0.14) * (1.0 - bc.ramp(t, T_WAVE1 - 0.10, T_WAVE1))


def wave_phase(t):
    return math.sin((t - T_WAVE0) * 2 * math.pi * 2.6)


def in_reach(h):
    v = Vector(h) - Vector(bc.SHOULDER)
    return h if v.length <= 0.335 else tuple(Vector(bc.SHOULDER) + v * (0.335 / v.length))


def hands_at(t):
    left, right = track(t, L_HAND), track(t, R_HAND)
    w = wave_w(t)
    if w > 0:
        # "no, no": both flung wide, then crossed in front
        q = 0.5 + 0.5 * max(-1.0, min(1.0, 1.6 * wave_phase(t)))
        for side in (0, 1):
            p = tuple(bc.lerp(a, b, q) for a, b in zip(WAVE_CROSS[side], WAVE_OPEN))
            p = (p[0], p[1] + 0.060 * math.sin(math.pi * q), p[2])
            if side == 0:
                left = tuple(bc.lerp(a, b, w) for a, b in zip(left, p))
            else:
                right = tuple(bc.lerp(a, b, w) for a, b in zip(right, p))
    # the fumbling hands of the rush
    fw = bc.ramp(t, T_RUSH0, T_RUSH0 + 0.08) * (1.0 - bc.ramp(t, T_WAVE0 - 0.08, T_WAVE0 + 0.04))
    if fw > 0:
        s = math.sin((t - T_RUSH0) * 2 * math.pi * 5.0) * fw
        left = (left[0], left[1], left[2] + 0.050 * s)
        right = (right[0], right[1], right[2] - 0.050 * s)
    return in_reach(bc.clear_body(left)), in_reach(bc.clear_body(right))


def sweep_x(t):
    """Side to side shuffle over the heap (metres, toward his left in the turned frame)."""
    if not T_SWEEP0 < t < T_SWEEP1:
        return 0.0
    u = (t - T_SWEEP0) / (T_SWEEP1 - T_SWEEP0)
    return 0.120 * math.sin(u * 4 * math.pi) * bc.ramp(u, 0.0, 0.12) * (1.0 - bc.ramp(u, 0.86, 1.0))


def sigh_curve(t):
    """0..1 breathing out, timed by the chest of Mixamo "Relieved Sigh"."""
    c = CLIPS.get("Sigh_Relieved")
    u = (t - T_SIGH) / 0.40
    if u <= 0:
        return 0.0
    if c:
        leans = [c.lean(f)[0] for f in range(1, c.frames + 1)]
        lo, hi = min(leans), max(leans)
        peak = 1 + leans.index(hi)
        a = c.lean(1)[0]
        return min(max((c.lean(bc.span(1, peak, u))[0] - a) / max(hi - a, 1e-3), 0.0), 1.0) if hi > lo else bc.smooth(u)
    return bc.smooth(u)


def body(t):
    squash = track(t, [
        (0.0, 0.0), (0.10, 0.070, 'o'), (0.22, -0.130, 'b'), (0.50, -0.095), (0.70, -0.080), (0.80, -0.115, 'o'),
        (1.00, 0.030), (1.12, 0.0), (T_COVER1, 0.040), (T_COVER1 + 0.12, -0.015, 'b'), (T_CARD[0], -0.015),
        (T_CARD[0] + 0.09, -0.070, 'o'), (T_CARD[1] + 0.07, -0.045), (T_CARD[2] + 0.08, -0.085, 'o'),
        (T_RUSH0, 0.025), (T_RUSH1, -0.020), (T_WAVE0, 0.035), (T_WAVE0 + 0.14, -0.030, 'b'), (T_WAVE1 - 0.12, -0.020),
        # 4: freeze, stretched; then "who, me?" tall
        (T_FREEZE, -0.085, 'o'), (T_TIPS - 0.08, -0.085), (T_TIPS + 0.04, 0.025), (T_TIPS + 0.18, -0.050, 'b'),
        (T_SWEEP0, -0.030),
        # stuffed: wider and shorter as the heap goes under
        (T_SWEEP0 + 0.20, 0.050), (T_SWEEP0 + 0.38, 0.030), (T_SWEEP0 + 0.56, 0.115), (T_SWEEP1 - 0.06, 0.095),
        (T_SWEEP1 + 0.04, 0.150, 'b'), (T_SIGH, 0.120), (T_SIGH + 0.10, 0.075), (T_SIGH + 0.34, 0.160),
        (5.44, 0.115), (5.56, 0.080, 'b'), (5.74, 0.095), (5.90, -0.012), (5.96, 0.0)])
    fat = track(t, [
        (0.0, 0.0), (T_SWEEP0 + 0.10, 0.0), (T_SWEEP0 + 0.24, 0.095, 'b'), (T_SWEEP0 + 0.40, 0.070),
        (T_SWEEP0 + 0.56, 0.165, 'b'), (T_SWEEP1 - 0.06, 0.150), (T_SWEEP1 + 0.08, 0.215, 'b'), (5.74, 0.190),
        (5.92, -0.01), (5.96, 0.0)])
    up = 0.090 * bc.bump(t, T_JUMP, 0.42) + 0.030 * bc.bump(t, T_CARD[0], T_CARD[0] + 0.16)
    if T_RUSH0 < t < T_RUSH1:                                     # two little skips while it hurries
        up += 0.030 * abs(math.sin((t - T_RUSH0) / (T_RUSH1 - T_RUSH0) * 2 * math.pi))
    # position in the turned frame
    gx = track(t, [(0.0, 0.0), (T_COVER0 - 0.06, 0.012), (T_COVER1, -0.215, 'b'), (T_RUSH0, -0.215),
                   (T_RUSH1, 0.070, 'b'), (T_WAVE0, 0.070), (T_WAVE0 + 0.20, 0.0)])
    gf = track(t, [(0.0, 0.0), (T_COVER0, 0.0), (T_COVER1, 0.070, 'b'), (T_RUSH0, 0.070), (T_RUSH1, 0.030),
                   (T_WAVE0 + 0.20, 0.0)])
    gx += sweep_x(t)
    yaw = track(t, [
        (0.0, 0.0), (0.12, -3.0), (0.26, BASE_YAW, 'b'), (0.68, BASE_YAW),
        # looks down at what fell (toward his right), looks away, slides over it looking elsewhere
        (0.88, BASE_YAW - 26.0), (1.00, BASE_YAW - 26.0), (T_COVER1, BASE_YAW + 10.0), (T_CARD[0], BASE_YAW + 10.0),
        (T_CARD[0] + 0.12, BASE_YAW + 24.0, 'b'), (T_CARD[2] + 0.06, BASE_YAW + 24.0),
        (T_RUSH1, BASE_YAW + 34.0), (T_WAVE0 + 0.12, BASE_YAW), (T_FREEZE - 0.20, BASE_YAW),
        (T_FREEZE, BASE_YAW + 8.0, 'o'), (T_TIPS - 0.06, BASE_YAW + 8.0),
        (T_TIPS + 0.14, BASE_YAW - 12.0, 'b'), (T_SWEEP1, BASE_YAW - 6.0), (T_SIGH + 0.20, BASE_YAW - 8.0),
        # 5: a glance at the coin ... and pointedly the other way
        (5.34, BASE_YAW - 30.0), (5.44, BASE_YAW - 30.0), (5.66, BASE_YAW + 30.0), (5.76, BASE_YAW + 28.0),
        (5.97, 0.0)])
    w = wave_w(t)
    yaw += -13.0 * wave_phase(t) * w
    yaw += 11.0 * sweep_x(t) / 0.12
    tilt_fwd = track(t, [
        (0.0, 0.0), (0.10, 3.0, 'o'), (0.24, -7.0, 'b'), (0.68, -5.0), (0.88, 5.0), (1.00, 4.0), (T_COVER1, -2.0, 'b'),
        (T_CARD[0], -2.0), (T_CARD[0] + 0.10, -5.0, 'o'), (T_RUSH0, 1.0), (T_RUSH0 + 0.14, 6.5), (T_WAVE0, 5.0),
        (T_WAVE0 + 0.12, -1.0), (T_FREEZE, -2.0), (T_TIPS - 0.06, -2.0),
        # 4: leans back to look at the sky (the one deliberate big lean)
        (T_TIPS + 0.20, -9.0, 'b'), (T_SWEEP0, -8.0), (T_SWEEP1, -4.0), (T_SIGH + 0.10, -3.0), (T_SIGH + 0.40, 6.0),
        (5.44, 4.0), (5.58, -6.0, 'b'), (5.76, -5.0), (5.96, 0.0)])
    tilt_fwd += 2.0 * sigh_curve(t) * (1.0 - bc.ramp(t, 5.40, 5.52))
    tilt_side = track(t, [
        (0.0, 0.0), (0.24, 0.0), (0.88, -4.0), (1.00, -3.5), (T_COVER0 + 0.10, -6.0), (T_COVER1, 2.5, 'b'),
        (T_CARD[0], 0.0), (T_CARD[0] + 0.12, -4.5, 'b'), (T_CARD[2], -3.0), (T_RUSH0 + 0.14, 6.0), (T_RUSH1, -2.0),
        (T_WAVE0 + 0.10, 0.0), (T_FREEZE, 3.0, 'b'), (T_TIPS - 0.06, 3.0), (T_TIPS + 0.18, -3.0, 'b'),
        (T_SWEEP0, 0.0), (T_SIGH, 0.0), (5.58, 4.5, 'b'), (5.76, 4.0), (5.96, 0.0)])
    tilt_side += 4.0 * wave_phase(t) * w
    tilt_side += -5.0 * sweep_x(t) / 0.12
    tilt_side += 1.5 * bc.settle(t, T_COVER1, 5.0, 10.0)
    tilt_fwd += 1.2 * bc.settle(t, T_FREEZE, 7.0, 12.0)
    lean = math.hypot(tilt_fwd, tilt_side)
    k = bc.FOOT_R * min(lean / 2.0, 1.0) / lean if lean > 1e-6 else 0.0
    off = turned(gx, gf)
    left, right = hands_at(t)
    b = Fat(x=off.x, fwd=-off.y, up=up, yaw=yaw, tilt_fwd=tilt_fwd, tilt_side=tilt_side,
            pivot=(tilt_side * k, tilt_fwd * k), squash=squash, hands={"L": left, "R": right})
    b.fat = fat
    return b


# ---------------------------------------------------------------- scene
R = bc.setup(NAME, floor_ring=False)
for clip_name in ("Sigh_Relieved", "StartleJump_JumpingJacks"):
    CLIPS[clip_name] = bc.Clip(clip_name)
R.bake(body, LENGTH)
scene = R.scene
F = R.f
FRAMES = range(1, R.total + 1)

centre = Vector((0.02, -0.14, 0.77))
R.frame_stage(look_z=0.80)
H = bc.HEIGHT
R.target.location = centre
R.cam_views["front34"] = centre + Vector((-H * 1.30, -H * 2.60, H * 1.25)) * 0.752
R.cam.location = R.cam_views["front34"]
VIEW_DIR = (R.cam_views["front34"] - centre).normalized()
CAM_RIGHT = Vector((0, 0, 1)).cross(VIEW_DIR).normalized()
CAM_UP = VIEW_DIR.cross(CAM_RIGHT).normalized()


def bstate(frame):
    return R.body_at(frame)


def axis_xy(frame):
    b = bstate(frame)
    return Vector((b.x, -b.fwd))


def hand_world(frame, side):
    b = bstate(frame)
    sx = 1.0 if side == "L" else -1.0
    o, f, u = b.hands.get(side, REST)
    return b.matrix() @ Vector((sx * o, -f, u))


def sleeve_mouth(frame, side):
    """Where the arm stub leaves into the ball hand (the same point the taunt's figure falls out of)."""
    sx = 1.0 if side == "L" else -1.0
    S = bstate(frame).matrix() @ Vector((sx * bc.SHOULDER[0], -bc.SHOULDER[1], bc.SHOULDER[2]))
    return S.lerp(hand_world(frame, side), 0.62)


def frames(a, b):
    return range(F(a), F(b) + 1)


def show_between(objs, t0, t1):
    for o in objs:
        bc.key_show(o, 1, False)
        bc.key_show(o, F(t0), True)
        bc.key_show(o, F(t1), False)


# ---------------------------------------------------------------- little camera-facing strokes
def facing_camera(p, roll=0.0, scale=1.0):
    M = Matrix((CAM_RIGHT, -VIEW_DIR, CAM_UP)).transposed().to_4x4()
    M = M @ Matrix.Rotation(roll, 4, 'Y') @ Matrix.Diagonal((scale, scale, scale, 1.0))
    M.translation = p
    return M


def flat(name, pts, material):
    o = bc.mesh_from(name, [(x, 0, z) for x, z in pts], [tuple(range(len(pts)))], material)
    o.visible_shadow = False
    return o


def rays(name, t0, dur, place, angles, r0, r1, length, width, material):
    for i, deg in enumerate(angles):
        a = math.radians(deg)
        o = flat("%s%d" % (name, i), [(-width * 0.4, 0), (width * 0.4, 0), (width, length), (-width, length)], material)
        show_between([o], t0, t0 + dur)
        for f in frames(t0, t0 + dur):
            u = (f - F(t0)) / max(1, F(t0 + dur) - F(t0))
            g = bc.lerp(r0, r1, 1 - (1 - u) ** 2)
            p = place(f) + (CAM_RIGHT * math.sin(a) + CAM_UP * math.cos(a)) * g + VIEW_DIR * 0.05
            bc.key_matrix(o, f, facing_camera(p, a, max(0.1, 1.0 - 0.75 * u * u)))


SPARK_M = bc.mat("SparkRay", (1.0, 0.50, 0.02), 0.6, emission=2.2)
DARK_M = bc.mat("DarkRay", (0.06, 0.015, 0.10), 0.9)
RED_M = bc.mat("RedRay", (0.85, 0.01, 0.02), 0.6, emission=0.9)


# ---------------------------------------------------------------- the items
def M_(name, color, rough=0.6, emission=0.0, metallic=0.0):
    return bc.mat(name, color, rough, emission=emission, metallic=metallic)


COIN_M = M_("CoinM", (1.0, 0.55, 0.02), 0.30, 0.28, 0.35)
COIN_IN = M_("CoinIn", (1.0, 0.80, 0.18), 0.30, 0.40, 0.25)
CARD_M = M_("CardFace", (0.95, 0.93, 0.88), 0.6, 0.12)
CARD_BACK = M_("CardBack", (0.30, 0.05, 0.50), 0.6, 0.08)
PIP_RED = M_("PipRed", (0.80, 0.02, 0.03), 0.6, 0.2)
PIP_BLACK = M_("PipBlack", (0.02, 0.01, 0.03), 0.7)
PAPER_M = M_("PaperM", bc.PAPER, 0.8, 0.08)
ROD_M = M_("RodM", bc.WOOD, 0.6)
TIE_M = M_("TieM", (0.75, 0.02, 0.04), 0.6, 0.2)
KEY_M = M_("KeyM", (0.80, 0.42, 0.05), 0.35, 0.10, 0.6)
FIG_COLORS = ((0.80, 0.07, 0.03), (0.03, 0.02, 0.05), (0.55, 0.28, 0.08), (0.05, 0.12, 0.55))


def enlarge(o, k):
    o.data.transform(Matrix.Scale(k, 4))
    return o


def recentre(o):
    """Moves the mesh so the object's origin is the middle of its bounds."""
    co = [v.co for v in o.data.vertices]
    mid = Vector(((min(c.x for c in co) + max(c.x for c in co)) / 2,
                  (min(c.y for c in co) + max(c.y for c in co)) / 2,
                  (min(c.z for c in co) + max(c.z for c in co)) / 2))
    o.data.transform(Matrix.Translation(-mid))
    o.location = (0, 0, 0)
    return o


def joined(parts, name):
    bpy.context.view_layer.update()
    o = bc.join(parts, name)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return recentre(o)


def make_coin(name, r=0.058):
    return joined([bc.cyl(name + "a", r, 0.017, (0, 0, 0), COIN_M, verts=18),
                   bc.cyl(name + "b", r * 0.62, 0.023, (0, 0, 0), COIN_IN, verts=14)], name)


def make_card(name, k):
    """A playing card lying in XY: long side = X."""
    face = bc.box(name + "f", (0.170, 0.118, 0.007), (0, 0, 0), CARD_M)
    back = bc.box(name + "b", (0.150, 0.098, 0.002), (0, 0, -0.0043), CARD_BACK)
    pip = PIP_RED if k % 2 == 0 else PIP_BLACK
    d = bc.prism(name + "p", [(0.040, 0), (0, 0.030), (-0.040, 0), (0, -0.030)], 0.002, pip)
    d.location = (0, 0, 0.0036)
    c1 = bc.box(name + "c1", (0.018, 0.018, 0.002), (-0.063, 0.040, 0.0042), pip)
    c2 = bc.box(name + "c2", (0.018, 0.018, 0.002), (0.063, -0.040, 0.0042), pip)
    return enlarge(joined([face, back, d, c1, c2], name), 1.25)


def make_scroll(name, length=0.235, r=0.036):
    """A rolled scroll lying along X, tied with a red ribbon."""
    parts = []
    for n, rad, dep, x, m in (("p", r, length * 0.82, 0, PAPER_M), ("t", r * 1.12, length * 0.14, 0, TIE_M),
                              ("e0", r * 0.55, length * 0.10, -length * 0.45, ROD_M),
                              ("e1", r * 0.55, length * 0.10, length * 0.45, ROD_M)):
        o = bc.cyl(name + n, rad, dep, (x, 0, 0), m, verts=14)
        o.rotation_euler = (0, math.radians(90), 0)
        parts.append(o)
    return enlarge(joined(parts, name), 1.22)


def make_keys(name):
    """A ring with three keys fanned out, lying in XY."""
    parts = [bc.ring(name + "r", 0.052, 0.011, (-0.055, 0, 0), KEY_M)]
    for i, deg in enumerate((-34, 0, 34)):
        a = math.radians(deg)
        d = Vector((math.cos(a), math.sin(a), 0))
        side = Vector((-math.sin(a), math.cos(a), 0))
        start = Vector((-0.055, 0, 0.004 * i)) + d * 0.052
        for n, size, along, off in (("s", (0.120, 0.017, 0.012), 0.060, 0.0), ("t0", (0.016, 0.038, 0.012), 0.106, 0.020),
                                    ("t1", (0.016, 0.030, 0.012), 0.076, 0.016)):
            o = bc.box("%s%s%d" % (name, n, i), size, start + d * along + side * off, KEY_M)
            o.rotation_euler = (0, 0, a)
            parts.append(o)
        parts.append(bc.ring("%sb%d" % (name, i), 0.020, 0.008, start + d * 0.004, KEY_M))
    return enlarge(joined(parts, name), 1.25)


def make_figure(name, k):
    o = bc.chess_piece(name, 0.17, FIG_COLORS[k % len(FIG_COLORS)])
    return enlarge(recentre(o), 1.22)


class Item:
    """One thing out of a sleeve: falls from `side`'s sleeve at t0 for `fall` seconds onto (angle, radius) round the
    point `home` (world xy), resting with rotation `rot` at the height its lowest point allows plus `lift`."""

    def __init__(self, obj, kind, side, t0, fall, home, ang, rad, rot, lift=0.0, spin=1.0):
        self.o, self.kind, self.side, self.t0, self.fall = obj, kind, side, t0, fall
        self.home, self.ang, self.rad, self.rot, self.spin = home, ang, rad, rot, spin
        co = [rot.to_matrix() @ v.co for v in obj.data.vertices]
        self.z = -min(c.z for c in co) + 0.002 + lift
        self.half = max(math.hypot(c.x, c.y) for c in co)
        self.verts = [v.co.copy() for i, v in enumerate(obj.data.vertices)
                      if len(obj.data.vertices) < 60 or i % 4 == 0]
        self.dir = Vector((math.cos(ang), math.sin(ang)))
        self.rest = Vector((home.x + self.dir.x * rad, home.y + self.dir.y * rad, self.z))
        self.tsweep = None
        self.gone = False
        self.axis = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-0.4, 0.4))).normalized()
        self.turns = rnd.uniform(1.8, 4.2) * rnd.choice((-1, 1)) * spin


def polar_mix(c, a, b, wr, wa):
    """Point between a and b (xy) going ROUND the centre c: radius by wr, angle by wa (shortest way)."""
    da, db = a - c, b - c
    ra, rb = da.length, db.length
    aa, ab = math.atan2(da.y, da.x), math.atan2(db.y, db.x)
    d = (ab - aa + math.pi) % (2 * math.pi) - math.pi
    ang = aa + d * wa
    r = bc.lerp(ra, rb, wr)
    return Vector((c.x + math.cos(ang) * r, c.y + math.sin(ang) * r)), r


def inside(frame, M, verts):
    """How deep (metres) the deepest of these points sits inside the bishop's body at that frame."""
    inv = bstate(frame).matrix().inverted()
    worst = 0.0
    for v in verts:
        q = inv @ (M @ v)
        if 0.0 < q.z < bc.HEIGHT:
            worst = max(worst, bc.body_radius(q.z) - math.hypot(q.x, q.y))
    return worst


def keep_out(f, M, verts):
    """Slides a thing straight away from his axis until the robe (tilted, waving) no longer cuts into it."""
    for _ in range(6):
        deep = inside(f, M, verts)
        if deep <= 0.004:
            break
        d = Vector((M.translation.x, M.translation.y)) - axis_xy(f)
        d.normalize()
        M = Matrix.Translation((d.x * (deep + 0.004), d.y * (deep + 0.004), 0)) @ M
    return M


def item_matrix(it, f):
    """(world matrix, visible) of an item at a frame, before the 'swallowed by the robe' rule."""
    t = R.t(f)
    if t < it.t0:
        return Matrix.Translation(it.rest), False
    u = (t - it.t0) / it.fall
    if u < 1.0:
        f0 = F(it.t0)
        mouth = sleeve_mouth(f0, it.side)
        c = axis_xy(f0)
        start = mouth + Vector((0, 0, -0.035))
        z = bc.lerp(start.z, it.rest.z, u * u)
        if it.kind == "card":
            z = bc.lerp(start.z, it.rest.z, bc.lerp(u, u * u, 0.45))
        # outward first (clear of the head and robe), then down
        xy, r = polar_mix(c, Vector((start.x, start.y)), Vector((it.rest.x, it.rest.y)),
                          1 - (1 - u) ** 2.4, bc.smooth(u))
        need = bc.body_radius(z) + it.half * 0.75 * bc.ramp(u, 0.0, 0.25) + 0.012
        if r < need:
            d = (xy - c).normalized()
            xy = c + d * need
        turn = it.turns * (1.0 - u) * math.pi
        rot = Matrix.Rotation(turn, 4, it.axis) @ it.rot.to_matrix().to_4x4()
        if it.kind == "card":
            rot = (Matrix.Rotation(0.75 * math.sin(u * 11.0) * (1 - u), 4, 'X')
                   @ Matrix.Rotation(it.turns * (1 - u), 4, 'Z') @ it.rot.to_matrix().to_4x4())
        # never below the floor while it tumbles
        low = min((rot @ v).z for v in it.verts)
        z = max(z, -low + 0.002)
        grow = bc.lerp(0.45, 1.0, bc.ramp(u, 0.0, 0.30))
        M = Matrix.Translation((xy.x, xy.y, z)) @ rot @ Matrix.Diagonal((grow, grow, grow, 1.0))
        return M, True
    pos = it.rest.copy()
    rot = it.rot.to_matrix().to_4x4()
    # little bounce on landing
    pos.z += bc.hop(t, it.t0 + it.fall, it.t0 + it.fall + 0.12, 0.030 if it.kind != "card" else 0.012)
    if it.tsweep is not None and t > it.tsweep:
        # dragged in under the robe: slides along the floor toward his axis, sinking to the floor
        v = bc.smooth((t - it.tsweep) / 0.24)
        c = axis_xy(f)
        d = Vector((pos.x, pos.y)) - c
        xy = c + d.normalized() * bc.lerp(d.length, 0.10, v)
        floor_z = it.z - it.lift_amount
        pos = Vector((xy.x, xy.y, bc.lerp(pos.z, floor_z, min(v * 2.2, 1.0))))
    return Matrix.Translation(pos) @ rot, True


def euler(x=0.0, y=0.0, z=0.0):
    from mathutils import Euler
    return Euler((math.radians(x), math.radians(y), math.radians(z)))


ITEMS = []


def add(it, lift=0.0):
    it.lift_amount = lift
    ITEMS.append(it)
    return it


def ang_of(v):
    return math.atan2(v.y, v.x)


# heights already taken round his feet, so later things rest ON the earlier ones instead of hanging in the air
CELLS = {}
G = 0.045


def surface_under(p, half):
    k = int(half * 0.6 / G) + 1
    i0, j0 = int(round(p.x / G)), int(round(p.y / G))
    return max(CELLS.get((i, j), 0.0) for i in range(i0 - k, i0 + k + 1) for j in range(j0 - k, j0 + k + 1)
               if (i - i0) ** 2 + (j - j0) ** 2 <= k * k)


def occupy(p, half, top):
    k = int(half * 0.6 / G) + 1
    i0, j0 = int(round(p.x / G)), int(round(p.y / G))
    for i in range(i0 - k, i0 + k + 1):
        for j in range(j0 - k, j0 + k + 1):
            if (i - i0) ** 2 + (j - j0) ** 2 <= k * k:
                CELLS[(i, j)] = max(CELLS.get((i, j), 0.0), top)


def turned2(x, fwd):
    p = turned(x, fwd)
    return Vector((p.x, p.y))


# ---- step 1: the figure out of the right sleeve (same red figure and drop as the taunt)
ORIGIN = Vector((0.0, 0.0))
fig0_p = turned2(-0.395, 0.120)
fig0 = add(Item(enlarge(make_figure("Fig0", 0), 1.0 / 1.22), "figure", "R", T_DROP0, T_DROP1 - T_DROP0, ORIGIN, ang_of(fig0_p),
                fig0_p.length, euler(90, 0, BASE_YAW - 72), spin=0.35))
# ---- step 2: card, card, scroll out of the left sleeve
EARLY = ((make_card("CardA", 0), "card", (0.490, 0.115), euler(0, 0, 112)),
         (make_card("CardB", 1), "card", (0.505, -0.090), euler(0, 0, 62)),
         (make_scroll("ScrollA"), "scroll", (0.465, 0.340), euler(0, 0, BASE_YAW + 58)))
for i, (o, kind, (x, fw), rot) in enumerate(EARLY):
    p = turned2(x, fw)
    add(Item(o, kind, "L", T_CARD[i], CARD_FALL, ORIGIN, ang_of(p), p.length, rot, spin=0.6))
for it in ITEMS:
    occupy(it.rest.xy, it.half, it.rest.z + 0.03)

# ---- step 3: everything
# the sector (world angle) where the scroll rolls open: kept clear further out
SHEET_ANG = math.radians(-97)
SHEET_R0 = 0.50
SHEET_LEN = 0.40
SHEET_W = 0.30
CAM_ANG = math.atan2(VIEW_DIR.y, VIEW_DIR.x)
spec = ([("coin", i) for i in range(96)] + [("card", i) for i in range(20)] + [("scroll", i) for i in range(10)]
        + [("figure", i) for i in range(10)] + [("keys", i) for i in range(3)])
rnd.shuffle(spec)
# the eye-catchers (keys, a few figures) come late so they lie on top
spec.sort(key=lambda s: 1 if s[0] == "keys" or (s[0] == "figure" and s[1] % 2 == 0) else 0)
coin_proto = make_coin("CoinProto")
card_protos = [make_card("CardProto%d" % k, k) for k in range(2)]
scroll_proto = make_scroll("ScrollProto")
key_proto = make_keys("KeyProto")
fig_protos = [make_figure("FigProto%d" % k, k) for k in range(4)]
for o in [coin_proto, scroll_proto, key_proto] + card_protos + fig_protos:
    o.hide_render = o.hide_viewport = True


def copy_of(proto, name):
    o = proto.copy()            # shares the mesh
    o.name = name
    scene.collection.objects.link(o)
    o.hide_render = o.hide_viewport = False
    return o


def angular_gap(a, b):
    return abs((a - b + math.pi) % (2 * math.pi) - math.pi)


# random spread, denser toward the camera so the heap reads as one mountain
n = len(spec)
for i, (kind, k) in enumerate(spec):
    side = "L" if i % 2 == 0 else "R"
    hand_ang = math.radians(BASE_YAW) + (0.0 if side == "L" else math.pi)
    # spread over this hand's half, leaning toward the camera
    if rnd.random() < 0.62:
        ang = CAM_ANG + rnd.uniform(0.0, 1.75) * (1 if angular_gap(CAM_ANG + 0.9, hand_ang) <
                                                   angular_gap(CAM_ANG - 0.9, hand_ang) else -1)
    else:
        ang = hand_ang + rnd.uniform(-1.6, 1.6)
    rot_yaw = math.degrees(ang) + 90 + rnd.uniform(-28, 28)       # long things lie along the robe, not into it
    if kind == "coin":
        o = copy_of(coin_proto, "Coin%d" % k)
        rot, lo = euler(rnd.uniform(-28, 28), rnd.uniform(-28, 28), rnd.uniform(0, 360)), 0.315
    elif kind == "card":
        o = copy_of(card_protos[k % 2], "Card%d" % k)
        rot, lo = euler(rnd.uniform(-24, 24), rnd.uniform(-18, 18), rot_yaw), 0.335
    elif kind == "scroll":
        o = copy_of(scroll_proto, "Scroll%d" % k)
        rot, lo = euler(0, rnd.uniform(-16, 16), rot_yaw), 0.350
    elif kind == "keys":
        o = copy_of(key_proto, "Keys%d" % k)
        o.scale = (1, 1, 1)
        ang = CAM_ANG + (-0.75, 0.25, 1.15)[k]
        rot, lo = euler(rnd.uniform(16, 30), 0, math.degrees(ang) + 90), 0.390
    else:
        o = copy_of(fig_protos[k % 4], "Fig%d" % (k + 1))
        if k % 3 == 0:
            rot, lo = euler(rnd.uniform(-14, 14), rnd.uniform(-14, 14), 0), 0.345
        else:
            rot, lo = euler(90 + rnd.uniform(-20, 12), 0, rot_yaw + 90), 0.345
    co = [rot.to_matrix() @ v.co for v in o.data.vertices]
    half = max(math.hypot(c.x, c.y) for c in co)
    hi = 0.66
    if angular_gap(ang, SHEET_ANG) < 0.42:
        hi = SHEET_R0 - 0.02
    # several tries: the lowest spot wins, so the heap fills before it grows
    best = None
    for _ in range(5):
        a = ang + rnd.uniform(-0.22, 0.22)
        rad = bc.lerp(lo, max(hi, lo + 0.01), rnd.random() ** 1.35)
        p = Vector((math.cos(a) * rad, math.sin(a) * rad))
        h = surface_under(p, half)
        # the mountain is highest close to the robe and slopes away
        score = h - 0.30 * max(0.0, 1.0 - (rad - lo) / 0.30)
        if best is None or score < best[0]:
            best = (score, a, rad, p, h)
    _, a, rad, p, h = best
    if kind == "keys":
        rad, a = lo + 0.06, ang
        p = Vector((math.cos(a) * rad, math.sin(a) * rad))
        h = surface_under(p, half)
    lift = min(h, max(0.045, 0.40 * (1.0 - (rad - 0.31) / 0.39)))
    t0 = bc.lerp(T_POUR0, T_POUR1, i / (n - 1.0)) + rnd.uniform(-0.03, 0.03)
    it = add(Item(o, kind, side, t0, rnd.uniform(0.22, 0.32), ORIGIN, a, rad, rot, lift=lift), lift)
    occupy(p, half, lift + (max(c.z for c in co) - min(c.z for c in co)) * 0.80)

# sweep times: the robe shuffles left and right; each thing goes on the pass toward its side
for it in ITEMS:
    side_x = (Matrix.Rotation(math.radians(-BASE_YAW), 4, 'Z') @ it.rest).x
    base = T_SWEEP0 + (0.0 if side_x > 0 else 0.17)
    it.tsweep = base + rnd.uniform(0.0, 0.12) + (0.17 if rnd.random() < 0.45 else 0.0)

# animate every item
LEFT_OVER = []
SWEPT_STATS = {"pen": 0.0, "pen_who": "", "low": 9.0, "low_who": ""}
for it in ITEMS:
    it.o.rotation_mode = 'QUATERNION'
    bc.key_show(it.o, 1, False)
    was = False
    for f in FRAMES:
        t = R.t(f)
        M, vis = item_matrix(it, f)
        if vis and not it.gone and t < T_SWEEP0 and not (it is fig0 and T_COVER0 - 0.06 < t < T_RUSH1 + 0.05):
            M = keep_out(f, M, it.verts)
        if vis and not it.gone:
            deep = inside(f, M, it.verts)
            if t >= T_SWEEP0 and deep > 0.004:
                it.gone = True                        # swallowed by the robe
            if it is fig0 and T_COVER0 - 0.06 < t < T_RUSH1 + 0.05 and deep > 0.004:
                vis = False                           # under the robe while he stands over it
        if t > T_SWEEP1 + 0.02 and not it.gone:
            it.gone = True
            LEFT_OVER.append(it.o.name)
        vis = vis and not it.gone
        if vis != was:
            bc.key_show(it.o, f, vis)
            was = vis
        if vis:
            bc.key_matrix(it.o, f, M)
            if not (it is fig0 and T_COVER0 - 0.06 < t < T_RUSH1 + 0.05):
                d = inside(f, M, it.verts)
                if d > SWEPT_STATS["pen"]:
                    SWEPT_STATS["pen"], SWEPT_STATS["pen_who"] = d, "%s at %.2f" % (it.o.name, t)
            low = min((M @ v).z for v in it.verts)
            if low < SWEPT_STATS["low"]:
                SWEPT_STATS["low"], SWEPT_STATS["low_who"] = low, "%s at %.2f" % (it.o.name, t)

# "tok" marks where the early things land
rays("Tok0", T_DROP1, 0.24, lambda f: fig0.rest + Vector((0, 0, 0.03)), (-105, -70, -35, 35, 70, 105), 0.10, 0.19,
     0.080, 0.014, SPARK_M)
for i in range(3):
    it = ITEMS[1 + i]
    rays("Tok%d" % (i + 1), T_CARD[i] + CARD_FALL, 0.20, lambda f, p=it.rest: p + Vector((0, 0, 0.03)),
         (-100, -55, 55, 100), 0.10, 0.17, 0.060, 0.012, SPARK_M)
# streaks under each sleeve as things leave it
for k, (side, t0) in enumerate((("R", T_DROP0), ("L", T_CARD[0]), ("L", T_CARD[1]), ("L", T_CARD[2]))):
    for j, dx in enumerate((-0.07, 0.07)):
        o = flat("Fall%d_%d" % (k, j), [(-0.006, 0), (0.006, 0), (0.002, 0.13), (-0.002, 0.13)], DARK_M)
        show_between([o], t0 + 0.03, t0 + 0.17)
        for f in frames(t0 + 0.03, t0 + 0.17):
            p = sleeve_mouth(F(t0), side) + CAM_RIGHT * dx - Vector((0, 0, 0.10 + 0.8 * (R.t(f) - t0))) + VIEW_DIR * 0.08
            bc.key_matrix(o, f, facing_camera(p, 0.0, 1.0))

# coin twinkles over the heap while it pours and while he is frozen in it
GLINT_IN = bc.mat("GlintIn", (1.0, 0.96, 0.70), 0.6, emission=3.0)


def star(name, r, material):
    pts = []
    for i in range(8):
        a = math.pi / 4 * i
        k = r if i % 2 == 0 else r * 0.18
        pts.append((k * math.sin(a), k * math.cos(a)))
    return flat(name, pts, material)


def glint(name, t0, dur, p, size):
    a, b = star(name, size, SPARK_M), star(name + "in", size * 0.55, GLINT_IN)
    show_between([a, b], t0, t0 + dur)
    for f in frames(t0, t0 + dur):
        u = (f - F(t0)) / max(1, F(t0 + dur) - F(t0))
        s = max(0.05, math.sin(math.pi * min(max(u, 0.08), 0.95)))
        bc.key_matrix(a, f, facing_camera(p, 0.8 * u, s))
        bc.key_matrix(b, f, facing_camera(p + VIEW_DIR * 0.004, 0.8 * u, s))


golds = [it for it in ITEMS if it.kind in ("coin", "keys") and angular_gap(it.ang, CAM_ANG) < 1.6]
for i in range(16):
    it = golds[(i * 7) % len(golds)]
    t0 = min(max(2.78 + 0.075 * i, it.t0 + it.fall), 4.20)
    glint("Twinkle%d" % i, t0, 0.22, it.rest + Vector((0, 0, 0.06)) + VIEW_DIR * 0.08, 0.075)


# ---------------------------------------------------------------- 3: the scroll that rolls open on a chessboard
SHEET_DIR = Vector((math.cos(SHEET_ANG), math.sin(SHEET_ANG), 0))
SHEET_SIDE = Vector((-SHEET_DIR.y, SHEET_DIR.x, 0))
BOARD_W = M_("BoardW", (0.93, 0.88, 0.72), 0.8, 0.10)
BOARD_B = M_("BoardB", (0.10, 0.04, 0.16), 0.8)
sheet_parts = []          # (object, distance along the sheet, offset sideways, z)
COLS, ROWS = 6, 8
STEP_L, STEP_W = SHEET_LEN / ROWS, SHEET_W / COLS
for i in range(ROWS):
    s = (i + 0.5) * STEP_L
    # paper strip with a margin, then the squares of the board on it
    sheet_parts.append((bc.box("Paper%d" % i, (STEP_L * 1.02, SHEET_W + 0.05, 0.004), (0, 0, 0), PAPER_M), s, 0.0, 0.006))
    for j in range(COLS):
        if 0 < i < ROWS - 1:
            sheet_parts.append((bc.box("Board%d_%d" % (i, j), (STEP_L, STEP_W, 0.003), (0, 0, 0),
                                       BOARD_W if (i + j) % 2 else BOARD_B), s, (j - (COLS - 1) / 2.0) * STEP_W, 0.0095))
for j, c in ((1, (0.80, 0.07, 0.03)), (4, (0.80, 0.07, 0.03))):
    m = M_("Mark%d" % j, c, 0.6, 0.4)
    sheet_parts.append((bc.cyl("Dot%d" % j, 0.020, 0.003, (0, 0, 0), m, verts=12), (1.5 + j) * STEP_L,
                        (j - 2.5) * STEP_W, 0.012))


def make_roller():
    parts = []
    for n_, rad, dep, y, m in (("p", 1.0, SHEET_W + 0.05, 0.0, PAPER_M), ("a", 0.55, 0.05, SHEET_W / 2 + 0.05, ROD_M),
                               ("b", 0.55, 0.05, -SHEET_W / 2 - 0.05, ROD_M)):
        o = bc.cyl("Roller" + n_, rad * 0.040, dep, (0, y, 0), m, verts=14)
        o.rotation_euler = (math.radians(90), 0, 0)
        parts.append(o)
    return joined(parts, "Roller")


roller = make_roller()
roller_verts = [v.co.copy() for v in roller.data.vertices]
T_ROLLER_IN = T_ROLL0 - 0.26
SHEET_SWEEP = T_SWEEP0 + 0.30


def roll_s(t):
    return SHEET_LEN * (1 - (1 - min(max((t - T_ROLL0) / (T_ROLL1 - T_ROLL0), 0.0), 1.0)) ** 1.8)


def sheet_point(s, w, z, pull):
    return SHEET_DIR * (SHEET_R0 + s - pull) + SHEET_SIDE * w + Vector((0, 0, z))


def sheet_pull(t):
    return (SHEET_R0 + SHEET_LEN - 0.20) * bc.ramp(t, SHEET_SWEEP, T_SWEEP1)


sheet_gone = set()
for idx, (o, s, w, z) in enumerate(sheet_parts):
    bc.key_show(o, 1, False)
    o.rotation_mode = 'QUATERNION'
    was = False
    verts = [v.co.copy() for v in o.data.vertices]
    for f in frames(T_ROLL0, T_SWEEP1 + 0.05):
        t = R.t(f)
        M = Matrix.Translation(sheet_point(s, w, z, sheet_pull(t))) @ Matrix.Rotation(SHEET_ANG, 4, 'Z')
        vis = roll_s(t) >= s - STEP_L * 0.3 and t < T_SWEEP1
        if vis and idx not in sheet_gone and t >= T_SWEEP0 and inside(f, M, verts) > 0.004:
            sheet_gone.add(idx)
        vis = vis and idx not in sheet_gone
        if vis != was:
            bc.key_show(o, f, vis)
            was = vis
        if vis:
            bc.key_matrix(o, f, M)
roller.rotation_mode = 'QUATERNION'
bc.key_show(roller, 1, False)
roller_gone = False
for f in frames(T_ROLLER_IN, T_SWEEP1 + 0.05):
    t = R.t(f)
    s = roll_s(t)
    rad = bc.lerp(1.0, 0.62, s / SHEET_LEN)
    p = sheet_point(s, 0.0, 0.040 * rad + 0.004, sheet_pull(t))
    spin = s / 0.035
    if t < T_ROLL0:
        # drops out of the right sleeve to where it starts to open, going round the robe
        u = (t - T_ROLLER_IN) / (T_ROLL0 - T_ROLLER_IN)
        start = sleeve_mouth(F(T_ROLLER_IN), "R")
        xy, r = polar_mix(axis_xy(f), Vector((start.x, start.y)), Vector((p.x, p.y)), 1 - (1 - u) ** 2.6, bc.smooth(u))
        p = Vector((xy.x, xy.y, bc.lerp(start.z, p.z, u * u)))
        spin = (1 - u) * 4.0
    M = Matrix.Translation(p) @ Matrix.Rotation(SHEET_ANG, 4, 'Z') @ Matrix.Rotation(spin, 4, 'Y') \
        @ Matrix.Diagonal((rad, 1.0, rad, 1.0))
    if t >= T_SWEEP0 and inside(f, M, roller_verts) > 0.004:
        roller_gone = True
    vis = not roller_gone and t < T_SWEEP1
    bc.key_show(roller, f, vis)
    bc.key_matrix(roller, f, M)
rays("Unroll", T_ROLL1 - 0.03, 0.24, lambda f: sheet_point(SHEET_LEN, 0, 0.06, 0), (-80, -40, 0, 40, 80), 0.10, 0.20,
     0.075, 0.013, SPARK_M)


# ---------------------------------------------------------------- 1, 2: "!" and sweat drops
EXCL = bc.mat("Excl", (1.0, 0.05, 0.02), 0.5, emission=1.1)
EXCL_RIM = bc.mat("ExclRim", (0.12, 0.0, 0.0), 0.8)


def excl_shape(name, grow, material):
    bar = flat(name + "Bar", [(-0.026 - grow, 0.075 - grow), (0.026 + grow, 0.075 - grow), (0.052 + grow, 0.245 + grow),
                              (0.026, 0.268 + grow), (-0.026, 0.268 + grow), (-0.052 - grow, 0.245 + grow)], material)
    dot = flat(name + "Dot", [((0.033 + grow) * math.sin(i * math.pi / 8), (0.033 + grow) * math.cos(i * math.pi / 8))
                              for i in range(16)], material)
    return [bar, dot]


def excl(name, t0, t1, side, size, z=1.565):
    a = excl_shape(name, 0.0, EXCL)
    rim = excl_shape(name + "Edge", 0.016, EXCL_RIM)
    show_between(a + rim, t0, t1)
    for f in frames(t0, t1):
        t = R.t(f)
        s = size * track(t, [(t0, 0.2), (t0 + 0.09, 1.22, 'o'), (t0 + 0.18, 1.0), (t1 - 0.09, 1.0), (t1, 0.05, 'i')])
        b = bstate(f)
        p = Vector((b.x, -b.fwd, z + b.up * 0.4 + 0.045 * bc.settle(t, t0 + 0.09, 5, 8))) + CAM_RIGHT * side
        for o in a:
            bc.key_matrix(o, f, facing_camera(p + VIEW_DIR * 0.006, 0.0, s))
        for o in rim:
            bc.key_matrix(o, f, facing_camera(p, 0.0, s))


excl("ExclA", T_JUMP + 0.02, 0.90, 0.20, 0.95, 1.47)
excl("ExclB", T_CARD[0] + 0.02, T_CARD[0] + 0.48, 0.13, 0.78)
excl("ExclC", T_WAVE0 + 0.02, T_WAVE0 + 0.40, -0.10, 0.70)
rays("Startle", T_JUMP + 0.02, 0.26, lambda f: bc.head_pos(bstate(f), 1.10), (-115, -90, -65, 65, 90, 115),
     0.27, 0.37, 0.095, 0.016, RED_M)

SWEAT = bc.mat("Sweat", (0.16, 0.48, 1.0), 0.25, emission=0.9)
SWEAT_HI = bc.mat("SweatHi", (0.9, 0.97, 1.0), 0.3, emission=1.6)
SWEAT_RIM = bc.mat("SweatRimM", (0.01, 0.05, 0.22), 0.8)


def drop_shape(name, r, material):
    pts = [(0.0, r * 2.3)]
    for i in range(13):
        a = math.radians(50 + i * (260 / 12))
        pts.append((r * math.sin(a), r * math.cos(a)))
    return flat(name, pts, material)


def sweat_drop(name, t0, t1, side, z0, size):
    a = drop_shape(name, size, SWEAT)
    rim = drop_shape(name + "Rim", size * 1.22, SWEAT_RIM)
    hi = flat(name + "Shine", [(size * (0.16 * math.sin(i * math.pi / 5) - 0.28),
                                size * (0.28 * math.cos(i * math.pi / 5) - 0.05)) for i in range(10)], SWEAT_HI)
    show_between([a, rim, hi], t0, t1)
    for f in frames(t0, t1):
        t = R.t(f)
        b = bstate(f)
        u = (t - t0) / (t1 - t0)
        s = max(0.05, back_out((t - t0) / 0.10, 2.5) * (1.0 - bc.ramp(t, t1 - 0.10, t1)))
        p = Vector((b.x, -b.fwd, z0 - 0.20 * u * u)) + CAM_RIGHT * side + VIEW_DIR * 0.12
        roll = 0.40 if side > 0 else -0.40
        bc.key_matrix(rim, f, facing_camera(p - VIEW_DIR * 0.004, roll, s))
        bc.key_matrix(a, f, facing_camera(p, roll, s))
        bc.key_matrix(hi, f, facing_camera(p + VIEW_DIR * 0.004, roll, s))


sweat_drop("SweatA", 0.20, 0.80, -0.34, 1.32, 0.052)
sweat_drop("SweatB", 0.30, 0.92, 0.33, 1.38, 0.046)
sweat_drop("SweatC", 0.86, 1.40, 0.32, 1.30, 0.046)
sweat_drop("SweatD", 1.92, 2.45, -0.34, 1.34, 0.052)
sweat_drop("SweatE", 2.10, 2.60, 0.34, 1.40, 0.046)
sweat_drop("SweatF", T_FREEZE + 0.05, T_TIPS, 0.31, 1.36, 0.062)

# 3: swish arcs beside the waving arms
ARC = [(math.sin(a) * r, math.cos(a) * r) for r, seq in ((0.130, range(-3, 4)), (0.108, range(3, -4, -1)))
       for a in (math.radians(13 * i) for i in seq)]
for k, (side, sx) in enumerate((("R", -1.0), ("L", 1.0))):
    o = flat("Swish%d" % k, ARC, DARK_M)
    bc.key_show(o, 1, False)
    for f in frames(T_WAVE0, T_WAVE1):
        t = R.t(f)
        on = wave_w(t) > 0.7 and abs(wave_phase(t)) < 0.80
        bc.key_show(o, f, on)
        b = bstate(f)
        p = Vector((b.x, -b.fwd, 0.93)) + CAM_RIGHT * (sx * 0.43) + VIEW_DIR * 0.10
        bc.key_matrix(o, f, facing_camera(p, math.radians(80) * sx, 1.0))
    bc.key_show(o, F(T_WAVE1) + 1, False)

# 4: sweep marks at his side of travel, 5: the sigh
for k in range(4):
    t0 = T_SWEEP0 + 0.10 + 0.17 * k
    sx = 1.0 if k % 2 == 0 else -1.0
    rays("Sweep%d" % k, t0, 0.17, lambda f, s=sx: Vector((bstate(f).x, -bstate(f).fwd, 0.09)) + CAM_RIGHT * (s * 0.36),
         (55 * sx, 82 * sx, 108 * sx), 0.05, 0.17, 0.095, 0.014, DARK_M)
PUFF = bc.mat("SighPuff", (0.92, 0.95, 1.0), 0.9, emission=0.6)
PUFF_RIM = bc.mat("SighRim", (0.10, 0.14, 0.30), 0.9)
for k in range(3):
    t0 = T_SIGH + 0.09 + 0.05 * k
    size = 0.030 + 0.012 * k
    a = flat("Huu%d" % k, [(size * math.cos(i * math.pi / 8) * 1.25, size * math.sin(i * math.pi / 8)) for i in range(16)],
             PUFF)
    rim = flat("HuuRim%d" % k, [((size + 0.008) * math.cos(i * math.pi / 8) * 1.22, (size + 0.008) * math.sin(i * math.pi / 8))
                                for i in range(16)], PUFF_RIM)
    show_between([a, rim], t0, t0 + 0.30)
    start = bstate(F(T_SIGH + 0.15)).matrix() @ Vector((0.0, -0.22, 0.76))
    for f in frames(t0, t0 + 0.30):
        u = (f - F(t0)) / max(1, F(t0 + 0.30) - F(t0))
        p = start - CAM_RIGHT * (0.26 + 0.085 * k + 0.13 * u) - Vector((0, 0, 0.025 * k + 0.07 * u)) + VIEW_DIR * 0.14
        s = max(0.05, back_out(u / 0.25, 2.0) * (1.0 - bc.ramp(u, 0.65, 1.0)))
        bc.key_matrix(rim, f, facing_camera(p - VIEW_DIR * 0.004, 0.0, s))
        bc.key_matrix(a, f, facing_camera(p, 0.0, s))


# ---------------------------------------------------------------- 5: the one coin that gets away
COIN_R = 0.080
last = make_coin("LastCoin", COIN_R)
# rolls out to the camera side, a gentle curve
P_A = turned2(-0.26, 0.17)
P_M = turned2(-0.55, 0.18)
P_B = turned2(-0.56, 0.44)


def coin_path(u):
    return P_A * (1 - u) ** 2 + P_M * 2 * u * (1 - u) + P_B * u * u


def coin_matrix(t):
    """Rolls on its rim, then spins like a dropped coin, settles flat."""
    half_th = 0.0115
    if t < T_COIN1:
        u = (t - T_COIN0) / (T_COIN1 - T_COIN0)
        e = 1 - (1 - u) ** 1.6
        p = coin_path(e)
        d = coin_path(min(e + 0.02, 1.0)) - coin_path(max(e - 0.02, 0.0))
        head = math.atan2(d.y, d.x)
        tilt = math.radians(82.0)
        roll = -e * 0.55 / COIN_R
    else:
        u = min((t - T_COIN1) / (T_COIN2 - T_COIN1), 1.0)
        p = coin_path(1.0)
        d = coin_path(1.0) - coin_path(0.96)
        head = math.atan2(d.y, d.x) + 15.0 * u * u + 5.0 * u
        tilt = math.radians(82.0) * (1.0 - u ** 1.7)
        roll = 0.0
    z = COIN_R * math.sin(tilt) + half_th * math.cos(tilt) + 0.003
    # coin axis = local Z; tilt stands it up so the axis is sideways to the travel
    M = (Matrix.Translation((p.x, p.y, z)) @ Matrix.Rotation(head, 4, 'Z') @ Matrix.Rotation(tilt, 4, 'X')
         @ Matrix.Rotation(roll, 4, 'Z'))
    return M


last.rotation_mode = 'QUATERNION'
show_between([last], T_COIN0, T_COIN_GONE)
coin_verts = [v.co.copy() for v in last.data.vertices]
for f in frames(T_COIN0, T_COIN_GONE):
    t = R.t(f)
    M = coin_matrix(t)
    if t > T_COIN_GONE - 0.07:
        s = max(0.05, 1.0 - (t - (T_COIN_GONE - 0.07)) / 0.07)
        M = M @ Matrix.Diagonal((s, s, s, 1.0))
    bc.key_matrix(last, f, M)
coin_end = Vector((P_B.x, P_B.y, 0.04))
rays("Ting", T_COIN2, 0.18, lambda f: coin_end, (-100, -60, -20, 20, 60, 100), 0.10, 0.20, 0.080, 0.014, SPARK_M)
glint("TingStar", T_COIN2, 0.18, coin_end + Vector((0, 0, 0.07)) + VIEW_DIR * 0.08, 0.12)
rays("CoinGone", T_COIN_GONE - 0.03, 0.16, lambda f: coin_end, (-80, -30, 30, 80), 0.05, 0.13, 0.055, 0.012, DARK_M)
# spin marks round the turning coin
for k, sx in enumerate((-1.0, 1.0)):
    o = flat("SpinArc%d" % k, ARC, DARK_M)
    bc.key_show(o, 1, False)
    for f in frames(T_COIN1, T_COIN2 - 0.04):
        bc.key_show(o, f, (f + k) % 3 != 0)
        p = Vector((P_B.x, P_B.y, 0.07)) + CAM_RIGHT * (sx * 0.02) + VIEW_DIR * 0.05
        bc.key_matrix(o, f, facing_camera(p, math.radians(90) * sx, 0.95))
    bc.key_show(o, F(T_COIN2 - 0.04) + 1, False)


# ---------------------------------------------------------------- 4, 5: the crooked flickering halo
halo = bc.Halo(radius=0.18, thickness=0.032)
# off-frames of the bad bulb, as offsets in frames from the moment it lights
FLICK_OFF = {2, 3, 6, 14, 15, 26, 27, 28, 37, 43, 44}
for f in FRAMES:
    t = R.t(f)
    if t < T_HALO or t >= T_HALO_OFF:
        halo.key(f, bstate(f), None)
        continue
    k = f - F(T_HALO)
    on = k not in FLICK_OFF
    scale = max(0.05, back_out((t - T_HALO) / 0.20, 3.0))
    glow = 1.0 if (k // 3) % 3 else 0.15
    lean = (6.0 + 3.0 * math.sin(t * 9.0), 24.0 + 4.0 * math.sin(t * 13.0))
    z = None
    if t > T_HALO_DROP:
        u = (t - T_HALO_DROP) / (T_HALO_OFF - T_HALO_DROP)
        z = bc.HALO_Z + 0.015 - 0.44 * u * u - 0.11 * bstate(f).squash
        lean = (lean[0], lean[1] + 30.0 * u)
        on = True
        glow = 0.12
        scale = 1.0 - 0.25 * u
    halo.key(f, bstate(f), "gold" if on else None, scale=scale, glow=glow, z=z, lean=lean, offset=(0.085, 0.0))
rays("HaloPop", T_HALO + 0.05, 0.24, lambda f: bc.head_pos(bstate(f)) + Vector((0, 0, 0.18)),
     (-80, -45, 45, 80), 0.24, 0.32, 0.075, 0.013, SPARK_M)
rays("HaloOff", T_HALO_OFF, 0.16, lambda f: bc.head_pos(bstate(f)) + Vector((0, 0, -0.28)),
     (-115, -70, 70, 115), 0.22, 0.32, 0.075, 0.013, DARK_M)


# ---------------------------------------------------------------- numeric check of every frame
def check():
    dg = bpy.context.evaluated_depsgraph_get()
    low, far, tilt, tilt_t, turn, prev, reach = 1.0, 0.0, 0.0, 0.0, 0.0, None, 0.0
    jump, turn_t, reach_t = 0.0, 0.0, 0.0
    for f in FRAMES:
        t = R.t(f)
        b = bstate(f)
        scene.frame_set(f)
        dg.update()
        ev = R.mesh.evaluated_get(dg)
        me = ev.to_mesh()
        low = min(low, min((ev.matrix_world @ v.co).z for v in me.vertices))
        ev.to_mesh_clear()
        far = max(far, math.hypot(b.x, b.fwd))
        if prev is not None:
            if abs(b.yaw - prev[0]) > turn:
                turn, turn_t = abs(b.yaw - prev[0]), t
            jump = max(jump, math.hypot(b.x - prev[1], b.fwd - prev[2]))
        prev = (b.yaw, b.x, b.fwd)
        k = math.hypot(b.tilt_fwd, b.tilt_side)
        if k > tilt:
            tilt, tilt_t = k, t
        for s in ("L", "R"):
            if s in b.hands:
                r = (Vector(b.hands[s]) - Vector(bc.SHOULDER)).length / 0.25
                if r > reach:
                    reach, reach_t = r, t
    print("CHECK body lowest %.3f stray %.3f move/frame %.3f turn/frame %.1f tilt %.1f at %.2f reach %.2f"
          % (low, far, jump, turn, tilt, tilt_t, reach))
    print("CHECK turn at %.2f reach at %.2f" % (turn_t, reach_t))
    coin_low = min(min((coin_matrix(R.t(f)) @ v).z for v in coin_verts) for f in frames(T_COIN0, T_COIN_GONE - 0.08))
    coin_in = max(inside(f, coin_matrix(R.t(f)), coin_verts) for f in frames(T_COIN0 + 0.10, T_COIN_GONE - 0.08))
    print("CHECK items %d lowest %.3f (%s) in_body %.3f (%s)"
          % (len(ITEMS), SWEPT_STATS["low"], SWEPT_STATS["low_who"], SWEPT_STATS["pen"], SWEPT_STATS["pen_who"]))
    print("CHECK last coin lowest %.3f in_body_after_leaving %.3f" % (coin_low, coin_in))
    print("CHECK not swallowed by the robe before the cut: %d" % len(LEFT_OVER))
    print("CHECK heap top %.3f outer radius %.3f" % (max(it.rest.z for it in ITEMS), max(it.rad + it.half for it in ITEMS)))
    scene.frame_set(1)


check()

STILLS = [0.0, 0.26, 0.54, 0.70, 0.96, 1.20,
          1.40, 1.70, 1.92, 2.10, 2.30, 2.52,
          2.70, 2.90, 3.06, 3.20, 3.40, 3.70,
          3.90, 4.16, 4.40, 4.56, 4.74, 4.92,
          5.18, 5.34, 5.50, 5.64, 5.74, 5.94]
extra = os.environ.get("QSTILLS")
if extra:
    R.finish(stills=[float(v) for v in extra.split(",")], still_views=("front34",), still_size=640, sheet=False)
else:
    R.finish(stills=STILLS)
