# Queen anger (paid, the face of the set) "여왕의 진노" - Blender preview of Docs/Project/EMOTE_SCRIPTS_QUEEN.md section 3.5.
#
# She holds her folded fan in both hands, trembles and snaps it in two; the pieces drop and sink into the floor while
# the light around her goes cold. One hand goes up, she floats a little: a dark pool spreads under her, only her
# crown shines, and a sceptre comes down out of the sky on a beam of light into her hand. She lifts it and SLAMS it
# on the floor (the one "thud" the queen ever makes): eight straight cracks of light run out, a dust ring spreads.
# She stands tall on the planted sceptre while thorny rose vines shoot up at the eight crack ends and a storm of red
# petals whirls around her. The storm clears, the dark lifts - and one petal is stuck on her face. She blows it off,
# tosses the sceptre over her shoulder, flinches at the far-off crash, and pretends nothing happened.
#
# Run: blender -b --factory-startup --python build_royal_fury.py -- <stills|video|blend> [out_dir] [views]
#
# Every prop and effect here is a SIMPLE STAND-IN so the user can judge the staging; nothing goes into the game.
# The fan (make_fan / key_fan / fan_matrix) is copied from build_fan_taunt.py; only the break in two is new here.
#
# Layout (metres, the queen faces -Y = "fwd"; +X is HER left and the screen's right in the close view):
#   * the sceptre is in her RIGHT hand (-X, the side nearer the close camera), leaning top-back so it clears the
#     crown and the skirt; its foot is slammed at her front-right, which lies on one of the eight crack lines
#   * the eight cracks run from the skirt out to 1.12, the rose vines stand at their ends (below waist height)

import math, os, random, sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import queen_common as rc
import bpy
import bmesh
from mathutils import Matrix, Vector

NAME = "queen_royal_fury"
LENGTH = 5.96
FPS = rc.FPS
random.seed(11)

# ---------------------------------------------------------------- beat times (seconds of emote time)
T_FAN_IN = 0.04                 # 1: the folded fan is in both hands
T_MEET = 0.20
T_TREM0, T_TREM1 = 0.22, 0.66   # "paradeuk": trembling, the fan starts to bend
T_SNAP = 0.68                   # "ttuk"
T_DROP = 0.86                   # lets the two halves fall
T_FALL = 0.28                   # seconds in the air
T_SINK = 1.24                   # the halves start sinking into the floor ...
T_GONE = 1.46                   # ... and are gone
T_RAISE0, T_RAISE1 = 0.96, 1.30  # 2: right hand goes up
T_DARK0, T_DARK1 = 1.02, 1.40   # the dark pool spreads in (fades in, it does not tighten)
T_CROWN0, T_CROWN1 = 1.10, 1.34
T_BEAM0 = 1.20                  # the beam of light comes down from the sky
T_DESC0 = 1.28                  # the sceptre comes into view ...
T_CATCH = 56 / 30.0              # ... and lands in her hand (on a frame: 1.867)
T_LIFT0, T_LIFT1 = 2.02, 2.34   # 3: raises it
T_SLAM = 76 / 30.0               # foot of the sceptre hits the floor (on a frame: 2.533)
T_CRACK1 = 2.78                 # the cracks reach their ends
T_VINE0, T_VINE1 = 2.76, 3.08   # 4: vines shoot up at the crack ends ("swiririk")
T_BLOOM0, T_BLOOM1 = 3.02, 3.32
T_STORM0 = 2.92                 # petal storm
T_CLEAR = 4.02                  # 5: the storm clears outward
T_DARK2, T_DARK3 = 4.10, 4.56   # the dark lifts
T_CROWN2, T_CROWN3 = 4.26, 4.52
T_SCAT0 = 4.20                  # vines burst into petals (one by one, 0.035 apart)
T_CRACK_OFF0, T_CRACK_OFF1 = 4.40, 4.90
T_STICK = 4.14                  # the one petal lands on her face
T_INHALE = 4.60
T_BLOW = 4.80                   # "hoo"
T_UNPLANT = 4.96                # sceptre leaves the floor
T_RELEASE = 5.16                # thrown over her shoulder
T_SHATTER = 5.48                # far away "jjaenggeurang"
T_FLINCH = 5.54
T_PRETEND = 5.70

# ---------------------------------------------------------------- hands (queen-local: out, fwd, up)
REST = (0.247, -0.013, 0.803)
MEET = (0.081, 0.184, 0.800)    # the two hands touch in front of the waist (measured by the basic-emote session)
APART = (0.205, 0.165, 0.800)
LET_GO = (0.236, 0.150, 0.786)
RAISE = (0.245, 0.030, 0.935)   # highest hand clear of the collar
CATCH_DIP = (0.247, 0.032, 0.903)
LIFT_H = (0.250, 0.005, 0.932)
SLAM_H = (0.268, 0.065, 0.786)
L_SIDE = (0.262, 0.000, 0.772)  # the free hand, out to the side, regal

SCEPTRE_K = 0.30                # the sceptre leans top-back by atan(K): clears the crown ring and the skirt
SCEPTRE_K_LIFT = 0.48           # cocked further back at the top of the lift
GRIP_OFF = 0.05                 # the staff runs through the outer half of the ball hand
SC_TOP = 1.21                   # sceptre length above the grip (the foot length is set by the slam, see below)
SC_MID = 0.20                   # its middle (above the grip), for the tumble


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
            w = {'s': rc.smooth(u), 'b': back_out(u), 'i': u * u, 'o': 1 - (1 - u) ** 2, 'l': u ** 1.25}[e]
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


# ---------------------------------------------------------------- new here: the folded fan snapped in two
FAN_ON_FIST = 0.080
BREAK_Z = 0.13          # where it breaks, along the blades (fan-local z); grip end below, feather tips above


def make_fan_half(name, keep_low):
    """The same fan, cut across at BREAK_Z: keep_low = the grip half (knob .. break), else the tip half."""
    fan = make_fan(name)
    bpy.context.view_layer.update()
    root_inv = fan["root"].matrix_world.inverted()
    for o in fan["parts"]:
        if o.type != 'MESH':
            continue
        rel = (root_inv @ o.matrix_world).inverted()
        co = rel @ Vector((0, 0, BREAK_Z))
        no = (rel.to_3x3() @ Vector((0, 0, 1))).normalized()
        bm = bmesh.new()
        bm.from_mesh(o.data)
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        res = bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co, plane_no=no, clear_outer=keep_low,
                                     clear_inner=not keep_low)
        cut = [e for e in res["geom_cut"] if isinstance(e, bmesh.types.BMEdge)]
        if cut:
            try:
                bmesh.ops.holes_fill(bm, edges=cut, sides=0)
            except Exception:
                pass
        bm.to_mesh(o.data)
        bm.free()
    return fan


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
    u = min(u, 0.935)
    need = rc.lerp(0.13, 0.245, rc.ramp(u, 0.84, 0.92))
    return (max(o, need), f, u)


def in_reach(h):
    v = Vector(h) - Vector(rc.SHOULDER)
    longest = 0.147 * 1.345
    return h if v.length <= longest else tuple(Vector(rc.SHOULDER) + v * (longest / v.length))


def clip_u(name, f0, f1, t, t0, t1, side="R", axis=0):
    """Timing of a Mixamo piece: how far (0..1) the given hand coordinate has travelled between its values at clip
    frames f0 and f1, with the clip squeezed into t0..t1."""
    c = CLIPS.get(name)
    u = (t - t0) / (t1 - t0)
    if c is None:
        return rc.smooth(u)
    a, b = c.hands(f0)[side][axis], c.hands(f1)[side][axis]
    v = c.hands(rc.span(f0, f1, u))[side][axis]
    return min(max((v - a) / (b - a), 0.0), 1.0) if abs(b - a) > 1e-6 else rc.smooth(u)


def tremble(t):
    """0..1 strength of the trembling before the snap."""
    return rc.ramp(t, T_TREM0, T_TREM1) * (1.0 - rc.ramp(t, T_SNAP, T_SNAP + 0.03))


R_HAND = [
    (0.0, REST), (T_DROP + 0.08, LET_GO, 'o'), (T_RAISE0, (0.252, 0.010, 0.790)),
    (T_RAISE1, RAISE), (T_CATCH, RAISE), (T_CATCH + 0.07, CATCH_DIP, 'o'), (T_CATCH + 0.20, RAISE),
    (T_LIFT0, RAISE), (T_LIFT1, LIFT_H, 'o'), (T_LIFT1 + 0.04, LIFT_H), (T_SLAM, SLAM_H, 'l'),
    (T_UNPLANT, SLAM_H), (T_RELEASE + 0.14, (0.245, -0.090, 0.840)), (T_FLINCH - 0.04, (0.252, -0.010, 0.795)),
    (T_FLINCH + 0.07, (0.262, 0.010, 0.860), 'o'), (T_PRETEND + 0.05, (0.250, 0.000, 0.805)),
    (LENGTH - 0.05, REST)]
L_HAND = [
    (0.0, REST), (T_DROP + 0.10, LET_GO, 'o'), (T_RAISE1, L_SIDE),
    (T_LIFT1, (0.258, 0.040, 0.860), 'o'), (T_LIFT1 + 0.04, (0.258, 0.040, 0.860)),
    (T_SLAM, (0.250, 0.080, 0.735), 'l'), (T_SLAM + 0.30, L_SIDE),
    (T_INHALE - 0.10, L_SIDE), (T_BLOW - 0.04, (0.245, 0.085, 0.905)),       # up toward the face, as high as it goes
    (T_BLOW + 0.10, (0.205, 0.165, 0.858), 'o'), (T_BLOW + 0.30, L_SIDE),   # flicks forward as she blows
    (T_FLINCH - 0.04, L_SIDE), (T_FLINCH + 0.07, (0.262, 0.020, 0.855), 'o'), (T_PRETEND + 0.05, L_SIDE),
    (LENGTH - 0.05, REST)]


def hands_at(t):
    right = track(t, R_HAND)
    left = track(t, L_HAND)
    # 1: the hands come together (timing of Mixamo "Pull Up And Clap Hands" frames 58-64) and hold the fan,
    #    then pull apart with the snap (its frames 82-94)
    if t < T_DROP + 0.12:
        u_in = clip_u("ClapPullUp_Cast2H", 58, 64, t, 0.03, T_MEET, "R", 0) if t < T_MEET else 1.0
        u_out = clip_u("ClapPullUp_Cast2H", 82, 94, t, T_SNAP - 0.01, T_SNAP + 0.07, "R", 0) if t > T_SNAP - 0.01 else 0.0
        for s in ("L", "R"):
            base = REST if t < T_MEET else MEET
            h = Vector(REST).lerp(Vector(MEET), u_in) if t < T_MEET else Vector(MEET)
            h = h.lerp(Vector(APART), u_out)
            if t > T_DROP:
                h = h.lerp(Vector(LET_GO), rc.ramp(t, T_DROP, T_DROP + 0.10))
            k = tremble(t)
            ph = 0.0 if s == "L" else math.pi
            h += Vector((0.004, 0.0, 0.006)) * k * math.sin(t * 2 * math.pi * 15.0 + ph)
            if s == "L":
                left = tuple(h)
            else:
                right = tuple(h)
    # 2: the raise follows Mixamo "1H Cast Spell" (its right arm, frames 7 - 25), kept clear of the collar
    c = CLIPS.get("RaiseHand_Cast1H")
    if c:
        w = rc.ramp(t, T_RAISE0, T_RAISE0 + 0.06) * (1.0 - rc.ramp(t, T_RAISE1 - 0.06, T_RAISE1))
        if w > 0:
            src = c.hands(rc.span(7, 25, (t - T_RAISE0) / (T_RAISE1 - T_RAISE0)))["R"]
            right = tuple(rc.lerp(a, b, w) for a, b in zip(right, clear_up(src)))
    # 5: the toss over her shoulder: Mixamo "Throw" (its right arm, frames 13 - 28) with front and back swapped
    c = CLIPS.get("Throw_Object")
    if c:
        w = 0.85 * rc.ramp(t, T_UNPLANT, T_UNPLANT + 0.05) * (1.0 - rc.ramp(t, T_RELEASE + 0.06, T_RELEASE + 0.16))
        if w > 0:
            o, f, u = c.hands(rc.span(13, 28, (t - T_UNPLANT) / (T_RELEASE + 0.10 - T_UNPLANT)))["R"]
            right = tuple(rc.lerp(a, b, w) for a, b in zip(right, clear_up((max(o, 0.20), -f, u))))
    return in_reach(left), in_reach(right)


def body(t):
    up = squash = tf = ts = yaw = 0.0
    # 1: a cold shiver while she strains at the fan; a jolt at the snap, then looks down at the pieces
    k = tremble(t)
    ts += 0.7 * k * math.sin(t * 2 * math.pi * 13.0)
    squash += 0.03 * rc.pulse(t, T_SNAP, 0.03, 0.14) - 0.02 * k
    tf += track(t, [(0.0, 0.0), (T_SNAP, 0.8), (T_SNAP + 0.12, 3.0, 'o'), (T_DROP + 0.28, 3.0), (T_RAISE0 + 0.10, 0.0)])
    # 2: floats a little as the hand goes up (rise timing of Mixamo "1H Cast Spell": its hips, frames 7 - 25)
    c = CLIPS.get("RaiseHand_Cast1H")
    lift = rc.ramp(t, T_RAISE0, T_RAISE1)
    if c and T_RAISE0 < t < T_RAISE1:
        b = c.bounce(rc.span(7, 25, (t - T_RAISE0) / (T_RAISE1 - T_RAISE0)))
        lift = min(max((b + 0.116) / (0.079 + 0.116), 0.0), 1.0)
    float_ = 0.060 * lift
    float_ += 0.006 * math.sin((t - T_RAISE1) * 2 * math.pi * 1.1) * rc.ramp(t, T_RAISE1, T_RAISE1 + 0.3) \
        * (1.0 - rc.ramp(t, T_CATCH - 0.3, T_CATCH))
    squash -= 0.030 * lift
    tf -= 2.0 * lift * (1.0 - rc.ramp(t, T_LIFT1, T_SLAM))
    # the catch: the weight of the sceptre presses her down a touch
    up -= 0.014 * rc.pulse(t, T_CATCH, 0.05, 0.20)
    squash += 0.015 * rc.pulse(t, T_CATCH, 0.05, 0.20)
    # 3: lifts it (up and stretched, leaning back) - the hips' rise and drop of Mixamo "2H Area Attack" (frames
    #    22 - 43) - then the whole body DROPS onto the floor with the slam: squashed, a small rebound
    c = CLIPS.get("SlamDown_Cast2HGround")
    if T_LIFT0 <= t < T_SLAM:
        if t < T_LIFT1 + 0.04:
            u = (t - T_LIFT0) / (T_LIFT1 - T_LIFT0)
            w = rc.smooth(u)
            if c:
                b = c.bounce(rc.span(22, 31, u))
                w = min(max((b + 0.045) / (0.079 + 0.045), 0.0), 1.0)
            float_ += 0.050 * w
            squash -= 0.030 * w
            tf -= 4.0 * w
        else:
            u = (t - T_LIFT1 - 0.04) / (T_SLAM - T_LIFT1 - 0.04)
            w = 1.0 - u ** 1.3                                    # speeding up into the floor
            float_ = (0.060 + 0.050) * w
            squash += -0.060 * w + 0.115 * (1 - w) ** 3
            tf += -6.0 * w + 3.0 * (1 - w)
    if t >= T_SLAM:
        float_ = 0.0
        squash += 0.115 * (1.0 - rc.smooth((t - T_SLAM) / 0.20)) if t < T_SLAM + 0.20 else 0.0
        squash -= 0.030 * rc.bump(t, T_SLAM + 0.14, T_SLAM + 0.34)
        up += rc.hop(t, T_SLAM + 0.12, T_SLAM + 0.26, 0.012)
        tf += 3.0 * (1.0 - rc.ramp(t, T_SLAM, T_SLAM + 0.24))
        # 4: stands tall on the planted sceptre, chin up; turns her head... her whole body a little, surveying
        tall = rc.ramp(t, T_SLAM + 0.24, T_SLAM + 0.50) * (1.0 - rc.ramp(t, T_INHALE - 0.10, T_INHALE + 0.06))
        squash -= 0.035 * tall
        tf -= 2.5 * tall
        yaw += 9.0 * rc.bump(t, 3.10, 3.95) - 4.0 * rc.bump(t, 3.60, 4.20)
        # 5: proud, looking down her nose ... inhale, "hoo", the toss, the flinch, nothing happened
        tf += track(t, [(T_CLEAR, 0.0), (T_STICK + 0.10, -3.5), (T_INHALE, -3.5), (T_BLOW - 0.04, -5.0),
                        (T_BLOW + 0.10, 3.0, 'o'), (T_BLOW + 0.30, 0.0), (T_UNPLANT + 0.06, 1.5),
                        (T_RELEASE, -4.0, 'i'), (T_RELEASE + 0.20, 0.0)])
        squash += track(t, [(T_INHALE - 0.06, 0.0), (T_BLOW - 0.04, -0.045), (T_BLOW + 0.10, 0.022, 'o'),
                            (T_BLOW + 0.30, 0.0)])
        ts += -3.0 * rc.bump(t, T_UNPLANT + 0.04, T_RELEASE + 0.18)
        # the flinch (lean and dip timing of Mixamo "Surprised", frames 10 - 25)
        c2 = CLIPS.get("Surprised_LookRight")
        if T_FLINCH <= t < T_FLINCH + 0.30:
            u = (t - T_FLINCH) / 0.30
            lf = c2.lean(rc.span(10, 25, u))[0] if c2 else 6.0 * rc.bump(u, 0.0, 1.0)
            tf += 0.55 * lf * (1.0 - rc.ramp(u, 0.6, 1.0))
        up += rc.hop(t, T_FLINCH, T_FLINCH + 0.14, 0.022)
        squash += -0.050 * rc.bump(t, T_FLINCH, T_FLINCH + 0.16) + 0.025 * rc.bump(t, T_FLINCH + 0.14, T_FLINCH + 0.28)
        ts += 2.5 * rc.bump(t, T_FLINCH + 0.02, T_PRETEND + 0.10)
        squash += 0.014 * rc.pulse(t, T_PRETEND + 0.10, 0.03, 0.10)        # "ttogak"
        ts += 0.8 * rc.settle(t, T_PRETEND + 0.12, 4.0, 10.0)
    up += float_
    tf = min(max(tf, -rc.MAX_TILT), rc.MAX_TILT)
    ts = min(max(ts, -rc.MAX_TILT), rc.MAX_TILT)
    lean = math.hypot(tf, ts)
    reach = rc.FOOT_R * min(lean / 2.0, 1.0) / lean if lean > 1e-6 else 0.0
    pivot = (ts * reach, tf * reach)
    e = rc.env(t, LENGTH, 0.15, 0.25)
    left, right = hands_at(t)
    return rc.Body(up=up * e, yaw=yaw * e, tilt_fwd=tf * e, tilt_side=ts * e, pivot=pivot, squash=squash * e,
                   hands={"L": left, "R": right})


# ---------------------------------------------------------------- scene
R = rc.setup(NAME, floor_ring=False)
for clip_name in ("ClapPullUp_Cast2H", "RaiseHand_Cast1H", "SlamDown_Cast2HGround", "Throw_Object",
                  "Surprised_LookRight"):
    try_clip(clip_name)
R.bake(body, LENGTH)
scene = R.scene
F = R.f
FRAMES = range(1, R.total + 1)

# cameras: the close view holds the sceptre over her head, the eight cracks on the floor and the far-off crash.
# It looks down a little more than the shared one (a flat camera squashes the cracks into slivers).
R.frame_stage(look_z=1.00, zoom=1.2)
far_view = R.cam_views["far"]
centre = Vector((0.0, 0.10, 0.98))
R.target.location = centre
AZ, ELEV, DIST = math.radians(28.0), math.radians(19.0), 4.35
R.cam_views["front34"] = centre + Vector((-math.sin(AZ), -math.cos(AZ), 0)) * DIST * math.cos(ELEV) \
    + Vector((0, 0, DIST * math.sin(ELEV)))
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


def V(x, fwd, up):
    return Vector((x, -fwd, up))


def hand_local(frame, side):
    sx = 1.0 if side == "L" else -1.0
    o, f, u = R.body_at(frame).hands.get(side, REST)
    return Vector((sx * o, -f, u))


def hand_world(frame, side):
    return R.body_at(frame).matrix() @ hand_local(frame, side)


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


def group(name, parts):
    root = empty(name)
    for o in parts:
        o.parent = root
    return root, parts


def glow_mat(name, color, strength, alpha=0.99):
    """Flat light: the colour comes from emission only, so the sun and the floor do not wash it out."""
    m = rc.mat(name, color, rough=1.0, emission=strength, alpha=alpha)
    b = rc.bsdf(m)
    b.inputs["Base Color"].default_value = (0, 0, 0, 1)
    b.inputs["Specular IOR Level"].default_value = 0.0
    return m


# ---------------------------------------------------------------- flat bits: sparkles, rays
def flat(name, pts, material):
    return rc.mesh_from(name, [(x, 0, z) for x, z in pts], [tuple(range(len(pts)))], material)


def star(name, r, material, thin=0.16):
    pts = []
    for i in range(8):
        a = math.pi / 4 * i
        k = (r if i % 4 == 0 else r * 0.80) if i % 2 == 0 else r * thin
        pts.append((k * math.sin(a), k * math.cos(a)))
    return flat(name, pts, material)


ICE = (0.55, 0.78, 1.0)
ICE_WHITE = (0.85, 0.93, 1.0)
GLINT = rc.mat("Glint", (0.20, 0.50, 1.0), 0.6, emission=2.2)
GLINT_IN = rc.mat("GlintIn", (0.90, 0.96, 1.0), 0.6, emission=3.2)
GOLD_GLINT = rc.mat("GoldGlint", (1.0, 0.55, 0.02), 0.6, emission=2.0)
GOLD_GLINT_IN = rc.mat("GoldGlintIn", (1.0, 0.96, 0.75), 0.6, emission=3.0)


def glint(name, t0, dur, place, size, gold=False):
    """A four-point star that pops, turns and goes out. place(frame) -> world position."""
    a = star(name, size, GOLD_GLINT if gold else GLINT)
    b = star(name + "In", size * 0.52, GOLD_GLINT_IN if gold else GLINT_IN)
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


COLD_RAY = rc.mat("ColdRay", (0.35, 0.65, 1.0), 0.6, emission=2.4)
WHITE_RAY = rc.mat("WhiteRay", (0.92, 0.96, 1.0), 0.6, emission=2.6)
DARK_RAY = rc.mat("DarkRay", (0.04, 0.05, 0.12), 0.9)


def point_light(name, color, keys, loc):
    d = bpy.data.lights.new(name, 'POINT')
    d.color = color
    d.shadow_soft_size = 0.2
    o = bpy.data.objects.new(name, d)
    scene.collection.objects.link(o)
    o.location = loc
    for f in FRAMES:
        d.energy = track(R.t(f), keys)
        d.keyframe_insert("energy", frame=f)
    return o


# ---------------------------------------------------------------- 1 - 5: the cold on her body (tint + a cold light)
for f in FRAMES:
    t = R.t(f)
    k = track(t, [(0.08, 0.0), (T_SNAP, 0.34), (T_DARK1, 0.46), (T_DARK2, 0.46), (4.85, 0.0)])
    R.key_tint(f, rc.COLD_BLUE, k)
point_light("ColdLight", rc.COLD_BLUE, [(0.10, 0.0), (T_SNAP - 0.04, 25.0), (T_SNAP + 0.04, 55.0),
                                        (T_SNAP + 0.30, 28.0), (T_DARK2, 28.0), (4.80, 0.0)], (-0.25, -0.75, 1.05))
# frost glints popping on her edge while she strains
for i, (side, z, tb) in enumerate(((-0.27, 1.30, 0.30), (0.25, 0.58, 0.40), (-0.30, 0.88, 0.49),
                                   (0.22, 1.48, 0.57), (-0.20, 0.40, 0.63))):
    glint("Frost%d" % i, tb, 0.24, lambda f, p=CAM_RIGHT * side + Vector((0, 0, z)) + VIEW_DIR * 0.30: p, 0.065)


# ---------------------------------------------------------------- 1: the folded fan, held in both hands, snapped
fan_lo = make_fan_half("FanLo", True)        # grip half, in her right hand
fan_hi = make_fan_half("FanHi", False)       # tip half, in her left hand
HALVES = ((fan_lo, "R", -1.0), (fan_hi, "L", 1.0))
LO_MID, HI_MID = (-0.12 + BREAK_Z) / 2, (BREAK_Z + FAN_LEN) / 2


def bend(t):
    """Degrees each half is bent down at its outer end: strains a little before the snap, breaks open at it."""
    pre = 7.0 * rc.ramp(t, T_TREM0 + 0.15, T_SNAP - 0.01)
    if t < T_SNAP:
        return pre + 1.5 * tremble(t) * math.sin(t * 2 * math.pi * 15.0)
    return rc.lerp(pre, 28.0, back_out((t - T_SNAP) / 0.06, 1.6))


def half_held(f, side, sx):
    """(break-end position, outward direction, front) of the half held in that hand, world space."""
    t = R.t(f)
    rot = R.body_at(f).matrix().to_3x3().normalized()
    th = math.radians(bend(t))
    d_out = rot @ Vector((sx * math.cos(th), 0.0, -math.sin(th)))
    # it rests ON the two fists (between them it would hide), its face turned to the close camera
    end = hand_world(f, side) - d_out * MEET[0] + rot @ Vector((0, 0, FAN_ON_FIST))
    return end, d_out.normalized(), -VIEW_DIR


def held_matrix(half_lo, end, d_out, front):
    """Grip matrix of a held half from its break end and outward direction."""
    direction = -d_out if half_lo else d_out
    return fan_matrix(end - direction * BREAK_Z, direction, front)


# where the halves land: (x, fwd) in front of her, outside the skirt
LAND = {"R": (-0.26, 0.50, 22.0), "L": (0.24, 0.47, -28.0)}
fall_info = {}
for fan, side, sx in HALVES:
    lo = fan is fan_lo
    end, d_out, front = half_held(F(T_DROP), side, sx)
    M0 = held_matrix(lo, end, d_out, front)
    mid = LO_MID if lo else HI_MID
    c0 = M0 @ Vector((0, 0, mid))
    lx, lf, yaw_deg = LAND[side]
    rest_z = 0.026 if lo else 0.010
    c1 = Vector((lx, -lf, rest_z))
    g = Vector((0, 0, -9.8))
    v0 = (c1 - c0 - 0.5 * g * T_FALL * T_FALL) / T_FALL
    dir0 = M0.to_3x3() @ Vector((0, 0, 1))
    a = math.radians(yaw_deg)
    dir1 = Matrix.Rotation(a, 3, 'Z') @ Vector((sx, 0, 0)) * (-1 if lo else 1)
    fall_info[side] = (c0, v0, g, dir0, dir1.normalized(), mid, c1)

T_LAND = T_DROP + T_FALL
for f in FRAMES:
    t = R.t(f)
    for fan, side, sx in HALVES:
        lo = fan is fan_lo
        vis = T_FAN_IN <= t < T_GONE
        if t < T_DROP:
            end, d_out, front = half_held(f, side, sx)
            M = held_matrix(lo, end, d_out, front)
        else:
            c0, v0, g, dir0, dir1, mid, c1 = fall_info[side]
            dt = min(t - T_DROP, T_FALL)
            c = c0 + v0 * dt + 0.5 * g * dt * dt
            u = dt / T_FALL
            d = dir0.lerp(dir1, rc.smooth(u)).normalized()
            fr = Vector((0, -1, 0)).lerp(Vector((0, 0, 1)), rc.smooth(min(u * 1.3, 1.0)))
            if t > T_LAND:                                   # "tok tok": two little hops, then it sinks away
                c = c1.copy()
                c.z += rc.hop(t, T_LAND, T_LAND + 0.11, 0.035) + rc.hop(t, T_LAND + 0.11, T_LAND + 0.18, 0.012)
                c.z -= 0.03 * rc.ramp(t, T_SINK, T_GONE)
            M = fan_matrix(c, d, fr) @ Matrix.Translation((0, 0, -mid))
            s = 1.0 - rc.ramp(t, T_SINK, T_GONE) * 0.97
            M = M @ Matrix.Diagonal((s, s, s, 1.0))
        key_fan(fan, f, M, 0.0, vis)
glint("FanIn", T_FAN_IN, 0.20, lambda f: hand_world(F(T_MEET), "L") * 0.5 + hand_world(F(T_MEET), "R") * 0.5
      + Vector((0, 0, 0.10)) + VIEW_DIR * 0.12, 0.08, gold=True)

# the snap: lines and a star at the break, a few splinters
SNAP_C = (hand_world(F(T_SNAP), "L") + hand_world(F(T_SNAP), "R")) * 0.5 + Vector((0, 0, FAN_ON_FIST)) + VIEW_DIR * 0.10
rays("Snap", T_SNAP, 0.16, lambda f: SNAP_C, (-75, -40, -8, 24, 56, 90, 140, -130), 0.13, 0.20, 0.060, 0.012, COLD_RAY)
glint("SnapStar", T_SNAP, 0.14, lambda f: SNAP_C + VIEW_DIR * 0.02, 0.11)
SPLINTER = rc.mat("Splinter", (0.90, 0.80, 0.55), 0.6, emission=0.3)
for i in range(7):
    o = rc.box("Splinter%d" % i, (0.010, 0.010, 0.030), (0, 0, 0), SPLINTER if i % 2 else GOLD_GLINT)
    a = -0.9 + i * 0.30
    v = CAM_RIGHT * (0.9 * math.sin(a)) + Vector((0, 0, 1.2 + 0.4 * (i % 3))) + VIEW_DIR * 0.3
    show_between([o], T_SNAP, T_SNAP + 0.32)
    for f in frames(T_SNAP, T_SNAP + 0.32):
        dt = R.t(f) - T_SNAP
        rc.key(o, f, loc=SNAP_C - VIEW_DIR * 0.08 + v * dt + Vector((0, 0, -4.9 * dt * dt)),
               rot=(dt * 20 + i, dt * 13, 0))
# tiny ticks where the halves land, and a cold glint as they sink into the floor
for side in ("L", "R"):
    c1 = fall_info[side][6]
    rays("Tok" + side, T_LAND, 0.14, lambda f, c1=c1: c1 + Vector((0, 0, 0.05)), (-60, 0, 60), 0.05, 0.10, 0.045,
         0.010, COLD_RAY)
    glint("Sink" + side, T_SINK + 0.04, 0.28, lambda f, c1=c1: c1 + Vector((0, 0, 0.06)) + VIEW_DIR * 0.05, 0.08)


# ---------------------------------------------------------------- 2: dark pool under her (fades in / out, never tightens)
def dim_material():
    m = rc.mat("Dim", rc.SHADOW, 1.0, alpha=0.5)
    b = rc.bsdf(m)
    b.inputs["Specular IOR Level"].default_value = 0.0
    nt = m.node_tree
    tc = nt.nodes.new("ShaderNodeTexCoord")
    ln = nt.nodes.new("ShaderNodeVectorMath")
    ln.operation = 'LENGTH'
    nt.links.new(tc.outputs["Object"], ln.inputs[0])
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.interpolation_type = 'SMOOTHSTEP'
    mr.inputs["From Min"].default_value = 0.80
    mr.inputs["From Max"].default_value = 1.70
    mr.inputs["To Min"].default_value = 1.0
    mr.inputs["To Max"].default_value = 0.0
    nt.links.new(ln.outputs["Value"], mr.inputs["Value"])
    mul = nt.nodes.new("ShaderNodeMath")
    mul.operation = 'MULTIPLY'
    mul.inputs[1].default_value = 0.0
    nt.links.new(mr.outputs["Result"], mul.inputs[0])
    nt.links.new(mul.outputs[0], b.inputs["Alpha"])
    return m, mul.inputs[1]


dim_m, dim_amount = dim_material()
bpy.ops.mesh.primitive_circle_add(vertices=64, radius=1.75, fill_type='NGON', location=(0, 0, 0.0035))
dim_disc = bpy.context.active_object
dim_disc.name = "DarkPool"
dim_disc.data.materials.append(dim_m)
dim_disc.visible_shadow = False
show_between([dim_disc], T_DARK0, T_DARK3 + 0.04)
for f in FRAMES:
    t = R.t(f)
    dim_amount.default_value = 0.80 * rc.ramp(t, T_DARK0, T_DARK1) * (1.0 - rc.ramp(t, T_DARK2, T_DARK3))
    dim_amount.keyframe_insert("default_value", frame=f)

# ---------------------------------------------------------------- 2: only the crown shines
CROWN_M = rc.mat("CrownGlow", (0.45, 0.72, 1.0), 0.4, emission=0.0)
CROWN_M2 = rc.mat("CrownBead", (0.65, 0.85, 1.0), 0.4, emission=0.0)
crown_parts = [rc.ring("CrownHalo", 0.296, 0.015, (0, 0, 1.432), CROWN_M),
               rc.ring("CrownHaloTop", 0.287, 0.012, (0, 0, 1.470), CROWN_M2),
               rc.ball("CrownTip", 0.046, (0, 0, 1.585), CROWN_M2)]
for i in range(8):                                     # eight points standing on the ring (the queen's eight ways)
    a = math.radians(45 * i + 22.5)
    crown_parts.append(rc.cyl("CrownPt%d" % i, 0.020, 0.075, (0.297 * math.cos(a), 0.297 * math.sin(a), 1.49),
                              CROWN_M2, verts=8, cone_top=0.003))
crown_root, _ = group("Crown", crown_parts)
show_between(crown_parts, T_CROWN0, T_CROWN3 + 0.04)
for f in frames(T_CROWN0, T_CROWN3 + 0.04):
    rc.key_matrix(crown_root, f, R.body_at(f).matrix())
for f in FRAMES:
    t = R.t(f)
    k = rc.ramp(t, T_CROWN0, T_CROWN1) * (1.0 - rc.ramp(t, T_CROWN2, T_CROWN3))
    k *= 1.0 + 0.6 * rc.pulse(t, T_CATCH, 0.03, 0.25) + 0.9 * rc.pulse(t, T_SLAM, 0.02, 0.35)
    rc.key_glow(CROWN_M, f, 2.6 * k)
    rc.key_glow(CROWN_M2, f, 2.2 * k)
point_light("CrownLight", ICE_WHITE, [(T_CROWN0, 0.0), (T_CROWN1, 22.0), (T_CROWN2, 22.0), (T_CROWN3, 0.0)],
            (0, -0.35, 1.55))
glint("CrownStar", T_CROWN0 + 0.08, 0.34, lambda f: R.body_at(f).matrix() @ Vector((0, 0, 1.64)) + VIEW_DIR * 0.25,
      0.13)


# ---------------------------------------------------------------- 2 - 5: the sceptre
GOLD_M = rc.mat("SceptreGold", (0.80, 0.50, 0.08), 0.3, metallic=0.85, emission=0.06)
VELVET = rc.mat("SceptreVelvet", (0.05, 0.10, 0.40), 0.8)
ORB = rc.mat("SceptreOrb", (0.55, 0.80, 1.0), 0.15, emission=1.2)


def make_sceptre(foot):
    """Origin = the grip; +Z toward the head. `foot` = length below the grip (the tip of the ferrule)."""
    parts = [rc.cyl("ScStaff", 0.017, foot + 0.95, (0, 0, (0.95 - foot) / 2), GOLD_M, verts=12),
             rc.cyl("ScFoot", 0.026, 0.08, (0, 0, -foot + 0.04), GOLD_M, verts=12, cone_top=0.017),
             rc.cyl("ScGripWrap", 0.022, 0.15, (0, 0, 0.0), VELVET, verts=12)]
    for z in (-0.085, 0.085, 0.62, 0.90):
        parts.append(rc.ring("ScBand", 0.022, 0.008, (0, 0, z), GOLD_M))
    parts.append(rc.cyl("ScCollar", 0.020, 0.10, (0, 0, 0.96), GOLD_M, verts=12, cone_top=0.050))
    parts.append(rc.ball("ScOrb", 0.072, (0, 0, 1.075), ORB))
    parts.append(rc.ring("ScOrbBand", 0.074, 0.010, (0, 0, 1.075), GOLD_M))
    for i in range(4):
        a = math.radians(90 * i + 45)
        parts.append(rc.cyl("ScPt%d" % i, 0.013, 0.07, (0.055 * math.cos(a), 0.055 * math.sin(a), 1.155), GOLD_M,
                            verts=8, cone_top=0.002))
    parts.append(rc.box("ScCrossV", (0.016, 0.016, 0.085), (0, 0, 1.19), GOLD_M))
    parts.append(rc.box("ScCrossH", (0.055, 0.016, 0.016), (0, 0, 1.20), GOLD_M))
    root, parts = group("Sceptre", parts)
    return root, parts


def grip_local(frame):
    """Point on the right hand where the staff runs (queen-local): the outer half of the ball hand."""
    h = hand_local(frame, "R")
    out = Vector((h.x, h.y, 0)).normalized()
    return h + out * GRIP_OFF


def lean_k(t):
    return track(t, [(T_CATCH, SCEPTRE_K), (T_LIFT0, SCEPTRE_K), (T_LIFT1, SCEPTRE_K_LIFT, 'o'),
                     (T_LIFT1 + 0.04, SCEPTRE_K_LIFT), (T_SLAM, SCEPTRE_K, 'l')])


def held_dir_local(t):
    d = Vector((0.0, lean_k(t), 1.0))
    if t > T_UNPLANT:                                   # the toss: the head swings back and out over her shoulder
        d = d.normalized().lerp(Vector((-0.20, 1.0, 0.75)).normalized(), rc.ramp(t, T_UNPLANT + 0.06, T_RELEASE))
    return d.normalized()


def held_pose(f):
    """(grip world, direction world, front world) while the sceptre rides her hand."""
    M = R.body_at(f).matrix()
    rot = M.to_3x3().normalized()
    return M @ grip_local(f), (rot @ held_dir_local(R.t(f))).normalized(), rot @ Vector((0, -1, 0))


# the foot length makes the foot touch the floor EXACTLY on the slam frame
g_s, d_s, fr_s = held_pose(F(T_SLAM))
FOOT = g_s.z / d_s.z
SLAM_PT = g_s - d_s * FOOT
SLAM_PT.z = 0.0
print("SCEPTRE foot %.3f slam point (%.3f, %.3f) r %.3f" % (FOOT, SLAM_PT.x, SLAM_PT.y, SLAM_PT.length))
sceptre, sc_parts = make_sceptre(FOOT)

# where it comes down from: straight down its own line onto the hand's catch place
g_c, d_c, fr_c = held_pose(F(T_CATCH))
DESC_LEN = 2.6


def desc_offset(t):
    u = min(max((t - T_DESC0) / (T_CATCH - T_DESC0), 0.0), 1.0)
    return DESC_LEN * (1.0 - u) ** 2.2                   # slows down into the hand, arrives with no speed


def planted_pose(f):
    g = hand_world(f, "R")
    rot = R.body_at(f).matrix().to_3x3().normalized()
    gl = R.body_at(f).matrix() @ grip_local(f)
    d = (gl - SLAM_PT).normalized()
    return SLAM_PT + d * FOOT, d, rot @ Vector((0, -1, 0))


rel = None                                              # pose at the release, for the flight
SHATTER_POS = Vector((-0.55, 2.70, 0.30))
FLIGHT = T_SHATTER - T_RELEASE
sc_pose = {}
for f in FRAMES:
    t = R.t(f)
    if t < T_DESC0 or t >= T_SHATTER:
        continue
    if t < T_CATCH:
        grip, d, fr = g_c + d_c * desc_offset(t), d_c, fr_c
        M = fan_matrix(grip, d, fr)
    elif t < T_SLAM:
        grip, d, fr = held_pose(f)
        M = fan_matrix(grip, d, fr)
    elif t < T_UNPLANT:
        grip, d, fr = planted_pose(f)
        M = fan_matrix(grip, d, fr)
    elif t < T_RELEASE:
        g1, d1, f1 = held_pose(f)
        g0, d0, f0 = planted_pose(f)
        w = rc.ramp(t, T_UNPLANT, T_UNPLANT + 0.07)
        M = fan_matrix(g0.lerp(g1, w), d0.lerp(d1, w).normalized(), f0.lerp(f1, w))
    else:
        if rel is None:
            Mr = sc_pose[F(T_RELEASE) - 1]
            c_rel = Mr @ Vector((0, 0, SC_MID))
            g = Vector((0, 0, -6.0))
            v0 = (SHATTER_POS - c_rel - 0.5 * g * FLIGHT * FLIGHT) / FLIGHT
            flight_h = Vector((v0.x, v0.y, 0)).normalized()
            axis = Vector((0, 0, 1)).cross(flight_h).normalized()
            rel = (Mr.to_3x3().to_4x4(), c_rel, v0, g, axis)
        R0, c_rel, v0, g, axis = rel
        dt = t - T_RELEASE + 1.0 / FPS
        u = dt / FLIGHT
        c = c_rel + v0 * dt + 0.5 * g * dt * dt
        tumble = Matrix.Rotation(math.radians(420.0 * u * u), 4, axis)
        M = Matrix.Translation(c) @ tumble @ R0 @ Matrix.Translation((0, 0, -SC_MID))
    sc_pose[f] = M
    rc.key_matrix(sceptre, f, M)
show_between(sc_parts, T_DESC0, T_SHATTER)
for f in FRAMES:
    t = R.t(f)
    k = 1.2 + 2.5 * rc.pulse(t, T_CATCH, 0.03, 0.30) + 3.5 * rc.pulse(t, T_SLAM, 0.02, 0.40)
    k *= 1.0 + 0.5 * rc.ramp(t, T_DESC0, T_CATCH) * (1.0 - rc.ramp(t, T_CATCH, T_CATCH + 0.3))
    rc.key_glow(ORB, f, k)

# the beam of light it comes down in: from the sky to the top of the sceptre (never lower than over her head)
BEAM_CORE = glow_mat("BeamCore", ICE_WHITE, 6.0)
BEAM_SHEATH = glow_mat("BeamSheath", (0.25, 0.55, 1.0), 2.2, alpha=0.45)
beam_core = rc.cyl("BeamCore", 0.013, 1.0, (0, 0, 0.5), BEAM_CORE, verts=10)
beam_sheath = rc.cyl("BeamSheath", 0.040, 1.0, (0, 0, 0.5), BEAM_SHEATH, verts=16)
beam_edges = []
for s in (1, -1):                                       # two hard bright edges that read against the sky
    o = rc.box("BeamEdge%d" % s, (0.006, 0.006, 1.0), (s * 0.040, 0, 0.5), BEAM_CORE)
    beam_edges.append(o)
for o in [beam_core, beam_sheath] + beam_edges:        # origin at the bottom end, so the keyed matrix scales it upward
    o.data.transform(Matrix.Translation(o.location))
    o.location = (0, 0, 0)
BEAM_TOP = 5.2
T_BEAM_OFF = T_CATCH + 0.26
show_between([beam_core, beam_sheath] + beam_edges, T_BEAM0, T_BEAM_OFF)
for f in frames(T_BEAM0, T_BEAM_OFF):
    t = R.t(f)
    top_now = (g_c + d_c * (desc_offset(max(t, T_DESC0)) + SC_TOP))
    # the beam first strikes down from the sky, then follows the sceptre's head
    reach = rc.ramp(t, T_BEAM0, T_DESC0 + 0.04)
    bottom_z = rc.lerp(BEAM_TOP, top_now.z, reach)
    bottom = top_now + d_c * ((bottom_z - top_now.z) / d_c.z)
    length = max((BEAM_TOP - bottom_z) / d_c.z, 0.01)
    w = 1.0 - rc.ramp(t, T_CATCH, T_BEAM_OFF)
    for o in [beam_core, beam_sheath]:
        Mb = fan_matrix(bottom, d_c, Vector((0, -1, 0))) @ Matrix.Diagonal((max(w, 0.02), max(w, 0.02), length, 1))
        rc.key_matrix(o, f, Mb)
    for o in beam_edges:
        Mb = fan_matrix(bottom, d_c, -VIEW_DIR) @ Matrix.Diagonal((max(w, 0.02), 1, length, 1))
        rc.key_matrix(o, f, Mb)
for i in range(6):                                      # sparkles drifting down the beam
    tb = T_BEAM0 + 0.06 + i * 0.09
    z0 = 3.2 - i * 0.12
    glint("BeamSpark%d" % i, tb, 0.30,
          lambda f, tb=tb, z0=z0, i=i: (g_c + d_c * ((z0 - 0.9 * (R.t(f) - tb) - g_c.z) / d_c.z))
          + CAM_RIGHT * (0.07 if i % 2 else -0.07) + VIEW_DIR * 0.05, 0.075)
glint("CatchStar", T_CATCH, 0.30, lambda f: hand_world(F(T_CATCH), "R") + Vector((0, 0, 0.10)) + VIEW_DIR * 0.15,
      0.12, gold=True)
rays("Catch", T_CATCH, 0.20, lambda f: hand_world(F(T_CATCH), "R"), (-60, -25, 15, 55, 95), 0.10, 0.16, 0.06, 0.012,
     WHITE_RAY)

# ---------------------------------------------------------------- 3: the slam - flash, impact lines, dust ring, cracks
glint("SlamStar", T_SLAM, 0.22, lambda f: SLAM_PT + Vector((0, 0, 0.08)) + VIEW_DIR * 0.15, 0.30)
rays("Slam", T_SLAM, 0.24, lambda f: SLAM_PT + Vector((0, 0, 0.05)),
     (-100, -70, -40, -12, 15, 42, 70, 100), 0.12, 0.30, 0.15, 0.025, WHITE_RAY)
point_light("SlamFlash", rc.COLD_BLUE, [(T_SLAM - 0.01, 0.0), (T_SLAM, 120.0), (T_SLAM + 0.08, 70.0),
                                        (T_SLAM + 0.30, 0.0)], SLAM_PT + Vector((0, -0.2, 0.35)))
DUST_M = rc.mat("DustRing", rc.DUST, 1.0, 0.15, alpha=0.30)
dust_ring = rc.ring("DustRing", 1.0, 0.016, (0, 0, 0.04), DUST_M)
show_between([dust_ring], T_SLAM, T_SLAM + 0.55)
for f in frames(T_SLAM, T_SLAM + 0.55):
    u = (R.t(f) - T_SLAM) / 0.55
    e = 1 - (1 - u) ** 3
    r = rc.lerp(0.42, 1.40, e)                            # spreads OUT and fades; never closes in
    rc.key(dust_ring, f, loc=(0, 0, 0.04 + 0.05 * e), scale=(r, r, 1.0 + 1.5 * e))
    rc.key_alpha(DUST_M, f, 0.30 * (1.0 - rc.ramp(u, 0.05, 0.55)))
DUST_P = rc.mat("DustPuff", rc.DUST, 1.0, 0.1)
for i in range(6):
    a = random.uniform(0, math.tau)
    o = rc.ball("SlamDust%d" % i, 1.0, (0, 0, -5), DUST_P)
    p0 = SLAM_PT + Vector((0, 0, 0.03))
    p1 = p0 + Vector((math.cos(a) * 0.22, math.sin(a) * 0.22, 0.10 + 0.08 * random.random()))
    show_between([o], T_SLAM, T_SLAM + 0.34)
    for f in frames(T_SLAM, T_SLAM + 0.34):
        u = (R.t(f) - T_SLAM) / 0.34
        e = 1 - (1 - u) ** 2
        rc.key(o, f, loc=p0.lerp(p1, e), scale=max(0.001, 0.045 * (0.6 + e) * (1.0 - rc.ramp(u, 0.5, 1.0))))

# eight straight cracks of light, from the skirt outward; one of them runs through the slam point
CRACK_R0, CRACK_R1 = 0.36, 1.12
SLAM_ANG = math.atan2(SLAM_PT.y, SLAM_PT.x)
CRACK_DARK = glow_mat("CrackDark", (0.01, 0.02, 0.06), 0.0)
CRACK_GLOW = glow_mat("CrackGlow", ICE_WHITE, 5.0)
CRACK_HALO = glow_mat("CrackHalo", (0.15, 0.45, 1.0), 2.4, alpha=0.75)


def strip(name, a, b, wa, wb, z, material):
    a, b = Vector((a.x, a.y, z)), Vector((b.x, b.y, z))
    d = (b - a).normalized()
    n = Vector((-d.y, d.x, 0))
    o = rc.mesh_from(name, [a + n * wa, a - n * wa, b - n * wb, b + n * wb], [(0, 1, 2, 3)], material)
    o.visible_shadow = False
    return o


CRACK_SEGS = 5
crack_tips = []
crack_objs = []
for k in range(8):
    ang = SLAM_ANG + math.radians(45 * k)
    d = Vector((math.cos(ang), math.sin(ang), 0))
    n = Vector((-d.y, d.x, 0))
    pts = []
    for s in range(CRACK_SEGS + 1):
        r = rc.lerp(CRACK_R0, CRACK_R1, s / CRACK_SEGS)
        jit = 0.0 if s in (0, CRACK_SEGS) else random.uniform(-0.022, 0.022)   # a crack, but a straight one
        pts.append(d * r + n * jit)
    crack_tips.append((pts[-1], d))
    for s in range(CRACK_SEGS):
        t0 = T_SLAM + 0.02 + (T_CRACK1 - T_SLAM - 0.04) * s / CRACK_SEGS
        w0 = 0.030 * (1 - 0.5 * s / CRACK_SEGS)
        w1 = 0.030 * (1 - 0.5 * (s + 1) / CRACK_SEGS)
        segs = [strip("CrackHalo", pts[s], pts[s + 1], w0 * 1.9, w1 * 1.9, 0.0055, CRACK_HALO),
                strip("CrackDark", pts[s], pts[s + 1], w0, w1, 0.0062, CRACK_DARK),
                strip("CrackGlow", pts[s], pts[s + 1], w0 * 0.42, w1 * 0.42, 0.0068, CRACK_GLOW)]
        if s in (1, 3):                                   # a short side tick
            side = 1 if (k + s) % 2 else -1
            q = pts[s + 1] + (d * 0.5 + n * side).normalized() * 0.09
            segs.append(strip("CrackTick", pts[s + 1], q, w1 * 0.7, 0.003, 0.0064, CRACK_DARK))
            segs.append(strip("CrackTickG", pts[s + 1], q, w1 * 0.3, 0.002, 0.0069, CRACK_GLOW))
        show_between(segs, t0, T_CRACK_OFF1 + 0.04)
        crack_objs += segs
for f in FRAMES:
    t = R.t(f)
    fade = 1.0 - rc.ramp(t, T_CRACK_OFF0, T_CRACK_OFF1)
    hot = 1.0 + 1.2 * rc.pulse(t, T_SLAM, 0.02, 0.40) + 0.5 * rc.pulse(t, T_VINE0, 0.04, 0.3)
    rc.key_glow(CRACK_GLOW, f, 5.0 * hot * fade)
    rc.key_glow(CRACK_HALO, f, 2.4 * hot * fade)
    rc.key_alpha(CRACK_HALO, f, 0.75 * fade)
    rc.key_alpha(CRACK_DARK, f, 0.99 * fade)
    rc.key_alpha(CRACK_GLOW, f, 0.99 * fade)

# ---------------------------------------------------------------- petals (one shape, shared by everything)
PETAL_RED = rc.mat("Petal", (0.80, 0.02, 0.07), 0.7, emission=0.35)
PETAL_PINK = rc.mat("PetalPink", (0.95, 0.20, 0.30), 0.7, emission=0.35)


def petal_mesh(name, size, material):
    pts = []
    for i in range(12):
        a = 2 * math.pi * i / 12
        rr = 1.0 - 0.18 * math.cos(a) - 0.12 * max(0.0, math.cos(2 * a))       # rounded, a notch at the top
        pts.append((size * 0.75 * rr * math.sin(a), size * (rr * math.cos(a) * 0.5 + 0.5) * 1.1, 0.0))
    o = rc.mesh_from(name, pts, [tuple(range(12))], material)
    o.visible_shadow = False
    return o


P_RED = petal_mesh("pPetal", 0.05, PETAL_RED)
P_PINK = petal_mesh("pPetalPink", 0.05, PETAL_PINK)
for p in (P_RED, P_PINK):
    p.hide_render = p.hide_viewport = True


def petal_copy(name, pink=False):
    o = bpy.data.objects.new(name, (P_PINK if pink else P_RED).data)
    scene.collection.objects.link(o)
    o.visible_shadow = False
    return o


def key_petal(o, f, pos, spin, axis, s):
    M = Matrix.Translation(pos) @ Matrix.Rotation(spin, 4, axis) @ Matrix.Diagonal((max(s, 0.001),) * 3 + (1.0,))
    rc.key_matrix(o, f, M)


# ---------------------------------------------------------------- 4: thorny rose vines at the eight crack ends
VINE_M = rc.mat("Vine", rc.THORN_GREEN, 0.7, emission=0.10)
THORN_M = rc.mat("Thorn", (0.20, 0.10, 0.05), 0.6, emission=0.05)
ROSE_M = rc.mat("RoseRed", (0.70, 0.0, 0.035), 0.75, emission=0.30)
ROSE_DEEP = rc.mat("RoseDeep", (0.32, 0.0, 0.015), 0.8, emission=0.15)


def rose_head(name, size):
    """A rose (as the fluster emote's), origin at its base, facing up +Z."""
    parts = []
    for i in range(6):
        a = 2 * math.pi * i / 6
        o = rc.ball(name + "P%d" % i, 1.0, material=ROSE_M)
        o.scale = (0.048 * size, 0.048 * size, 0.026 * size)
        o.location = (0.046 * size * math.cos(a), 0.046 * size * math.sin(a), 0.02 * size)
        o.rotation_euler = (0.65 * math.sin(a), -0.65 * math.cos(a), 0)
        parts.append(o)
    parts.append(rc.ball(name + "Bud", 0.048 * size, (0, 0, 0.032 * size), ROSE_DEEP))
    parts.append(rc.ball(name + "C", 0.027 * size, (0, 0, 0.070 * size), ROSE_M))
    for i in range(3):                                    # green sepals under it
        a = 2 * math.pi * i / 3 + 0.4
        o = rc.ball(name + "S%d" % i, 1.0, material=VINE_M)
        o.scale = (0.040 * size, 0.012 * size, 0.008 * size)
        o.location = (0.035 * size * math.cos(a), 0.035 * size * math.sin(a), -0.005 * size)
        o.rotation_euler = (0, 0, a)
        parts.append(o)
    return group(name, parts)


vines = []
for k, (tip, d) in enumerate(crack_tips):
    n = Vector((-d.y, d.x, 0))
    H = 0.56 + 0.06 * ((k * 3) % 4) / 3.0                 # 0.56 .. 0.62, the flower tops out below 0.75
    th0 = random.uniform(0, math.tau)
    turns = 1.15 + 0.2 * random.random()
    pts = []
    N = 24
    for i in range(N + 1):
        u = i / N
        z = H * u
        axis = tip + d * (0.05 * u) + Vector((0, 0, z))
        rho = 0.055 * (1.0 - 0.45 * u) * min(u * 6, 1.0)
        a = th0 + math.tau * turns * u
        pts.append(axis + (d * math.cos(a) + n * math.sin(a)) * rho)
    cu = bpy.data.curves.new("Vine%d" % k, 'CURVE')
    cu.dimensions = '3D'
    cu.bevel_depth = 0.017
    cu.bevel_resolution = 2
    cu.use_fill_caps = True
    try:
        cu.bevel_factor_mapping_end = 'SPLINE'
    except (AttributeError, TypeError):
        pass
    sp = cu.splines.new('POLY')
    sp.points.add(len(pts) - 1)
    for i, p in enumerate(pts):
        sp.points[i].co = (p.x, p.y, p.z, 1.0)
        sp.points[i].radius = rc.lerp(1.25, 0.55, i / N)
    ob = bpy.data.objects.new("Vine%d" % k, cu)
    scene.collection.objects.link(ob)
    cu.materials.append(VINE_M)
    t_grow0 = T_VINE0 + 0.025 * k
    t_grow1 = t_grow0 + (T_VINE1 - T_VINE0 - 0.10)
    t_scat = T_SCAT0 + 0.035 * k
    t_gone = t_scat + 0.22
    show_between([ob], t_grow0, t_gone + 0.02)
    for f in frames(t_grow0 - 0.04, t_gone + 0.02):
        t = R.t(f)
        g = back_out((t - t_grow0) / (t_grow1 - t_grow0), 0.6) if t < t_scat else 1.0 - rc.ramp(t, t_scat, t_gone)
        cu.bevel_factor_end = min(max(g, 0.0), 1.0)
        cu.keyframe_insert("bevel_factor_end", frame=f)
    # thorns and leaves along it, shown as the growth passes them
    extras = []
    for j, u in enumerate((0.14, 0.27, 0.40, 0.53, 0.66, 0.79, 0.90)):
        i = int(round(u * N))
        p = pts[i]
        axis_p = tip + d * (0.05 * u) + Vector((0, 0, H * u))
        out = (p - axis_p)
        out.z = 0.0
        out = out.normalized() if out.length > 1e-4 else d
        if j in (2, 5):
            leaf = rc.ball("Leaf%d_%d" % (k, j), 1.0, material=VINE_M)
            leaf.scale = (0.045, 0.014, 0.020)
            leaf.location = p + out * 0.045 + Vector((0, 0, 0.01))
            leaf.rotation_euler = (0, -0.4, math.atan2(out.y, out.x))
            extras.append((leaf, u))
        th = rc.cyl("Thorn%d_%d" % (k, j), 0.011, 0.040, (0, 0, 0), THORN_M, verts=6, cone_top=0.001)
        th.rotation_mode = 'QUATERNION'
        th.rotation_quaternion = Vector((0, 0, 1)).rotation_difference((out + Vector((0, 0, 0.35))).normalized())
        th.location = p + out * 0.030
        extras.append((th, u))
    for o, u in extras:
        t_on = t_grow0 + (t_grow1 - t_grow0) * u
        t_off = t_scat + (t_gone - t_scat) * (1.0 - u)
        show_between([o], t_on, t_off)
    # the rose on top: a bud that blooms
    root, rparts = rose_head("Rose%d" % k, 1.75)
    top = pts[-1] + Vector((0, 0, 0.01))
    t_b0 = max(t_grow1 - 0.04, T_BLOOM0 + 0.02 * k)
    show_between(rparts, t_grow1 - 0.06, t_scat)
    for f in frames(t_grow1 - 0.06, t_scat):
        t = R.t(f)
        s = 0.28 + 0.72 * back_out((t - t_b0) / 0.26, 1.8) if t > t_b0 else 0.28
        tilt = Matrix.Rotation(0.35, 4, n)                # tips outward a little
        M = Matrix.Translation(top) @ tilt @ Matrix.Rotation(0.6 * k + 0.8 * (t - t_b0), 4, 'Z') \
            @ Matrix.Diagonal((s, s, s, 1.0))
        rc.key_matrix(root, f, M)
    vines.append((tip, d, H, top, t_scat, pts))
    glint("Bloom%d" % k, t_b0 + 0.10, 0.26, lambda f, p=top: p + Vector((0, 0, 0.12)) + VIEW_DIR * 0.10, 0.07, gold=True)

# ---------------------------------------------------------------- 4 - 5: the petal storm (around her body only)
storm = []
N_STORM = 110
for i in range(N_STORM):
    roll = random.random()
    if roll < 0.72:
        z = random.uniform(0.10, 1.00)
        r = random.uniform(0.42, 0.66)
    elif roll < 0.90:
        z = random.uniform(1.48, 1.85)
        r = random.uniform(0.38, 0.60)
    else:                                              # few at face height, and wide of it
        z = random.uniform(1.05, 1.42)
        r = random.uniform(0.62, 0.72)
    storm.append(dict(z=z, r=r, a0=random.uniform(0, math.tau), w=math.tau * random.uniform(1.2, 1.9),
                      born=T_STORM0 + random.uniform(0.0, 0.42), clear=T_CLEAR + random.uniform(0.0, 0.16),
                      axis=Vector((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(-1, 1))).normalized(),
                      spin=random.uniform(8, 16), pink=random.random() < 0.3, s=random.uniform(0.8, 1.25),
                      bob=random.uniform(0, math.tau)))


def storm_pos(p, t):
    """Rises from the hem out to its own orbit (never closing in), circles, then is blown outward and away."""
    age = t - p["born"]
    a = p["a0"] + p["w"] * age
    rise = rc.smooth(min(age / 0.40, 1.0))
    r = rc.lerp(0.36, p["r"], rise)
    z = rc.lerp(0.05, p["z"], rise) + 0.04 * math.sin(age * 3.0 + p["bob"])
    if t > p["clear"]:
        u = (t - p["clear"]) / 0.45
        r *= 1.0 + 1.3 * u * u + 0.4 * u
        z += 0.45 * u
        a += 0.5 * u
    return Vector((r * math.cos(a), r * math.sin(a), z))


for i, p in enumerate(storm):
    o = petal_copy("Storm%d" % i, p["pink"])
    t_end = p["clear"] + 0.45
    show_between([o], p["born"], t_end)
    for f in frames(p["born"], t_end):
        t = R.t(f)
        u = (t - p["clear"]) / 0.45 if t > p["clear"] else 0.0
        s = p["s"] * min((t - p["born"]) / 0.12, 1.0) * (1.0 - rc.ramp(u, 0.45, 1.0))
        key_petal(o, f, storm_pos(p, t), p["spin"] * (t - p["born"]), p["axis"], s)

# a few petals rising off each rose while the storm blows
for k, (tip, d, H, top, t_scat, pts) in enumerate(vines):
    for j in range(3):
        o = petal_copy("RoseShed%d_%d" % (k, j), j == 1)
        t0 = T_BLOOM1 + 0.12 + 0.22 * j + 0.03 * k
        life = 0.55
        ax = Vector((random.uniform(-1, 1), random.uniform(-1, 1), 1)).normalized()
        show_between([o], t0, t0 + life)
        for f in frames(t0, t0 + life):
            u = (R.t(f) - t0) / life
            pos = top + Vector((0, 0, 0.05 + 0.55 * u)) + d * (-0.25 * u) + Vector((-d.y, d.x, 0)) * (0.20 * u)
            key_petal(o, f, pos, 9.0 * u, ax, 1.0 - rc.ramp(u, 0.6, 1.0))

# ---------------------------------------------------------------- 5: the vines scatter into petals
for k, (tip, d, H, top, t_scat, pts) in enumerate(vines):
    for j in range(10):
        o = petal_copy("Scatter%d_%d" % (k, j), j % 3 == 0)
        a = math.tau * j / 10 + random.uniform(-0.2, 0.2)
        n = Vector((-d.y, d.x, 0))
        src = top if j < 6 else pts[int(len(pts) * (0.3 + 0.1 * (j - 6)))]
        vel = (d * math.cos(a) + n * math.sin(a)) * random.uniform(0.6, 1.0) + Vector((0, 0, random.uniform(0.6, 1.1)))
        t0 = t_scat + (0.0 if j < 6 else 0.06 * (j - 5))
        life = 0.58
        ax = Vector((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(-1, 1))).normalized()
        show_between([o], t0, t0 + life)
        for f in frames(t0, t0 + life):
            dt = R.t(f) - t0
            u = dt / life
            pos = src + vel * dt + Vector((0, 0, -1.2 * dt * dt))
            key_petal(o, f, pos, 11.0 * dt, ax, 1.1 * (1.0 - rc.ramp(u, 0.55, 1.0)))
    glint("Scat%d" % k, t_scat, 0.22, lambda f, p=top: p + Vector((0, 0, 0.05)) + VIEW_DIR * 0.10, 0.08)

# ---------------------------------------------------------------- 5: the one petal on her face
FACE_PT = Vector((0.035, 0.0, 1.245))
_r = rc.body_radius(FACE_PT.z)
FACE_PT.y = -math.sqrt(_r * _r - FACE_PT.x * FACE_PT.x) - 0.006
FACE_N = Vector((FACE_PT.x, FACE_PT.y, -0.22 * _r)).normalized()      # the goblet head flares out going up
face_petal = petal_copy("FacePetal")
T_FP0 = T_STICK - 0.24
T_FP1 = T_BLOW + 0.55
show_between([face_petal], T_FP0, T_FP1)


def face_frame(f):
    """Matrix of the petal lying on the face (queen-local -> world): its plane on the surface, tip up and out."""
    up = Vector((0, 0, 1))
    zt = FACE_N
    yt = (up - zt * up.dot(zt)).normalized()
    yt = Matrix.Rotation(math.radians(-24), 3, zt) @ yt
    xt = yt.cross(zt).normalized()
    L = Matrix((xt, yt, zt)).transposed().to_4x4()
    L.translation = FACE_PT
    return R.body_at(f).matrix() @ L @ Matrix.Translation((0, -0.043, 0)) @ Matrix.Scale(1.9, 4)


A_FROM = Vector((0.55, -0.25, 1.30))
for f in frames(T_FP0, T_FP1):
    t = R.t(f)
    stuck = face_frame(f)
    if t < T_STICK:                                     # swept in out of the storm and slapped onto the face
        u = (t - T_FP0) / (T_STICK - T_FP0)
        loc0, rot0, _ = stuck.decompose()
        start = Matrix.Translation(A_FROM) @ Matrix.Rotation(7.0 * (1 - u), 4, Vector((1, 1, 0.3)).normalized()) \
            @ Matrix.Scale(1.9, 4)
        sl, sr, _ = start.decompose()
        M = Matrix.Translation(sl.lerp(loc0, u * u)) @ sr.slerp(rot0, rc.smooth(u)).to_matrix().to_4x4() \
            @ Matrix.Scale(1.9, 4)
    elif t < T_BLOW + 0.02:
        wob = 0.25 * rc.settle(t, T_STICK, 6.0, 9.0)
        M = stuck @ Matrix.Rotation(wob, 4, 'X')
    else:                                               # "hoo": blown off forward and up, fluttering away
        dt = t - T_BLOW - 0.02
        loc0, rot0, _ = face_frame(F(T_BLOW)).decompose()
        fwd = R.body_at(f).matrix().to_3x3() @ Vector((0, -1, 0))
        pos = loc0 + fwd * (0.9 * dt) + Vector((0, 0, 1.1 * dt - 0.9 * dt * dt)) + CAM_RIGHT * (0.25 * dt)
        flut = Matrix.Rotation(10.0 * dt, 4, Vector((1, 0.3, 0.2)).normalized())
        s = 1.9 * (1.0 - rc.ramp(dt, 0.30, 0.53))
        M = Matrix.Translation(pos) @ flut @ rot0.to_matrix().to_4x4() @ Matrix.Scale(max(s, 0.01), 4)
    rc.key_matrix(face_petal, f, M)
glint("StickStar", T_STICK, 0.20, lambda f: face_frame(f) @ Vector((0, 0.03, 0.0)) + VIEW_DIR * 0.08, 0.06)

# the "hoo": a little breath from under the petal, puffing forward and up
BREATH = glow_mat("Breath", (0.80, 0.90, 1.0), 1.3)
MOUTH = Vector((0.0, -0.215, 1.175))
for j in range(3):
    o = flat("Breath%d" % j, [(-0.010, 0.0), (0.010, 0.0), (0.006, 0.10), (-0.006, 0.10)], BREATH)
    t0 = T_BLOW + 0.02 * j
    show_between([o], t0, t0 + 0.30)
    for f in frames(t0, t0 + 0.30):
        u = (R.t(f) - t0) / 0.30
        base = R.body_at(F(T_BLOW)).matrix() @ (MOUTH + Vector((0.02 * (j - 1), -0.04 - 0.22 * u, 0.06 + 0.10 * u)))
        roll = math.radians(-35 + 30 * j)
        rc.key_matrix(o, f, facing_camera(base + VIEW_DIR * 0.05, roll, max(0.05, (1.0 - u) * 1.1)))
BREATH_P = rc.mat("BreathPuff", (0.85, 0.92, 1.0), 1.0, emission=0.6)
for j in range(3):
    o = rc.ball("BreathPuff%d" % j, 1.0, (0, 0, -5), BREATH_P)
    t0 = T_BLOW + 0.04 + 0.05 * j
    show_between([o], t0, t0 + 0.28)
    for f in frames(t0, t0 + 0.28):
        u = (R.t(f) - t0) / 0.28
        p = R.body_at(F(T_BLOW)).matrix() @ (MOUTH + Vector((0.03 * (j - 1), -0.08 - 0.25 * u, 0.04 + 0.14 * u)))
        rc.key(o, f, loc=p + VIEW_DIR * 0.04, scale=max(0.001, 0.022 * (0.6 + u) * (1.0 - rc.ramp(u, 0.5, 1.0))))

# ---------------------------------------------------------------- 5: far off, the sceptre lands: "jjaenggeurang"
glint("Crash", T_SHATTER, 0.30, lambda f: SHATTER_POS + Vector((0, 0, 0.10)), 0.28)
rays("CrashRays", T_SHATTER, 0.30, lambda f: SHATTER_POS + Vector((0, 0, 0.10)),
     (-110, -75, -40, -5, 30, 65, 100), 0.16, 0.34, 0.16, 0.026, WHITE_RAY)
SHARD = glow_mat("Shard", ICE, 2.5)
for i in range(12):
    o = rc.mesh_from("Shard%d" % i, [(-0.02, 0, 0), (0.02, 0, 0), (0.0, 0, 0.05)], [(0, 1, 2)], SHARD)
    a = math.tau * i / 12 + random.uniform(-0.2, 0.2)
    vel = Vector((math.cos(a) * 1.2, math.sin(a) * 1.2, random.uniform(1.2, 2.2)))
    show_between([o], T_SHATTER, T_SHATTER + 0.42)
    for f in frames(T_SHATTER, T_SHATTER + 0.42):
        dt = R.t(f) - T_SHATTER
        p = SHATTER_POS + vel * dt + Vector((0, 0, -4.9 * dt * dt))
        p.z = max(p.z, 0.01)
        rc.key_matrix(o, f, facing_camera(p, dt * 18 + i, 1.4 * (1.0 - rc.ramp(dt, 0.25, 0.42))))
point_light("CrashLight", ICE_WHITE, [(T_SHATTER - 0.01, 0.0), (T_SHATTER, 120.0), (T_SHATTER + 0.25, 0.0)],
            SHATTER_POS + Vector((0, -0.3, 0.4)))
# her flinch: three small startle strokes beside her head
rays("Flinch", T_FLINCH, 0.24, lambda f: R.body_at(f).matrix() @ Vector((-0.10, 0.0, 1.38)),
     (-80, -55, -30), 0.30, 0.38, 0.08, 0.014, DARK_RAY)


# ---------------------------------------------------------------- numeric check of every frame
def check():
    dg = bpy.context.evaluated_depsgraph_get()
    low, far, turn, prev, tilt = 1.0, 0.0, 0.0, None, 0.0
    for f in FRAMES:
        b = R.body_at(f)
        scene.frame_set(f)
        dg.update()
        ev = R.mesh.evaluated_get(dg)
        me = ev.to_mesh()
        low = min(low, min((ev.matrix_world @ v.co).z for v in me.vertices))
        ev.to_mesh_clear()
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
    print("CHECK lowest %.3f stray %.3f turn/frame %.1f tilt %.1f reach %.2f hand_sink %.3f at %.2f"
          % (low, far, turn, tilt, reach, sink, sink_t))

    def scan(objs, t0, t1, label):
        worst, worst_t, lowz, lowz_t = 0.0, 0.0, 9.0, 0.0
        for f in frames(t0, t1):
            t = R.t(f)
            scene.frame_set(f)
            dg.update()
            inv = R.body_at(f).matrix().inverted()
            for o in objs:
                if o.type != 'MESH' or o.hide_render:
                    continue
                mw = o.matrix_world
                for v in o.data.vertices:
                    w = mw @ v.co
                    if w.z < lowz:
                        lowz, lowz_t = w.z, t
                    q = inv @ w
                    inside = rc.body_radius(q.z) - math.hypot(q.x, q.y) if 0.0 < q.z < rc.HEIGHT else 0.0
                    if inside > worst:
                        worst, worst_t = inside, t
        print("CHECK %s inside_body %.3f at %.2f lowest %.3f at %.2f" % (label, worst, worst_t, lowz, lowz_t))
    scan(fan_lo["parts"] + fan_hi["parts"], T_FAN_IN, T_SINK, "fan")
    scan(sc_parts, T_DESC0, T_RELEASE + 0.12, "sceptre")
    g = sc_pose
    print("CHECK sceptre foot z at slam-1 %.3f slam %.3f" % (
        (g[F(T_SLAM) - 1] @ Vector((0, 0, -FOOT))).z, (g[F(T_SLAM)] @ Vector((0, 0, -FOOT))).z))
    print("CHECK sceptre top at catch %.3f lowest foot before slam %.3f" % (
        (g[F(T_CATCH)] @ Vector((0, 0, SC_TOP))).z,
        min((g[f] @ Vector((0, 0, -FOOT))).z for f in range(F(T_CATCH), F(T_SLAM)))))
    hw = hand_world(F(T_CATCH), "R")
    print("CHECK catch: hand-to-grip gap %.4f (descending pose one frame before %.3f)" % (
        ((g[F(T_CATCH)] @ Vector((0, 0, 0))) - (R.body_at(F(T_CATCH)).matrix() @ grip_local(F(T_CATCH)))).length,
        ((g[F(T_CATCH) - 1] @ Vector((0, 0, 0))) - (R.body_at(F(T_CATCH)).matrix() @ grip_local(F(T_CATCH)))).length))
    scene.frame_set(1)


check()

STILLS = [0.10, 0.30, 0.55, 0.66, 0.70, 0.78,          # 1
          0.92, 1.06, 1.18, 1.32, 1.50, 1.70,          # 1 -> 2
          1.86, 2.00, 2.30, 2.42, 2.52, 2.60,          # 2 -> 3
          2.72, 2.90, 3.10, 3.35, 3.70, 4.00,          # 3 -> 4
          4.18, 4.40, 4.66, 4.84, 4.98, 5.12,          # 5
          5.24, 5.40, 5.50, 5.60, 5.78, 5.94]
extra = os.environ.get("QSTILLS")
if extra:
    R.finish(stills=[float(v) for v in extra.split(",")],
             still_views=tuple(os.environ.get("QVIEWS", "front34").split(",")),
             still_size=int(os.environ.get("QSIZE", "640")), sheet=True)
else:
    R.finish(stills=STILLS, still_size=360)
