# Rook joy emote "castle festival" (EMOTE_SCRIPTS_ROOK 3.3, paid dance) - preview builder.
#
# Run with Blender in background:
#   blender -b --factory-startup --python build_castle_dance.py -- <mode> [out_dir] [views]
#   mode: stills | video | blend | seam (print frame-to-frame change at every beat boundary)
#         | rookfire (one still of the rook-shaped firework of the fourth loop)
#
# One loop = eight beats of 0.6 s (two bars), the same beat as the pawn's dance, and every "hit" falls on frame 16 of
# its beat, where the pawn's hops land. Preview: 0.5 s idle, the one-time opening (one beat), two loops, the first beat
# of a third loop (so the seam is seen twice), then the dance is cut and the strings reel in.
#
# The body is a single periodic function of the frame inside the loop (every leftover wobble is measured modulo the
# loop), so beat 8 -> beat 1 is just one more beat boundary. Devices are simple stand-ins built in code.

import bpy, math, os, random, sys
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rook_common as rc

NAME = "rook_castle_dance"
FPS = rc.FPS
BEAT = 18                  # 0.6 s
LOOP = 8 * BEAT            # 4.8 s
HIT = 16                   # frame inside a beat on which it lands (the pawn's hops land there too)
INTRO = BEAT               # the one-time opening
LOOPS = 2                  # full loops in the preview
EXTRA = BEAT               # beat 1 of the third loop, so the seam is seen twice
CUT = INTRO + LOOPS * LOOP + EXTRA      # emote frame where the dance is interrupted
END = 24                   # body is back in 8 frames, the strings finish reeling in
EMOTE_LEN = CUT + END
BODY_BACK = 8

random.seed(939)

# --mode "rookfire" is ours; rc only needs to see a mode it does not render in
_argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
MODE = _argv[0] if _argv else "stills"

R = rc.setup(NAME)
scene = R.scene
try:
    scene.eevee.taa_render_samples = 16
except AttributeError:
    pass


def hit(beat, at=HIT):
    """Loop frame of a hit in beat 1..8."""
    return (beat - 1) * BEAT + at


# ---------------------------------------------------------------- the body, periodic over the loop
def since(c, e):
    """Seconds since loop frame e, wrapping round the loop (so leftovers cross the seam)."""
    return ((c - e) % LOOP) / float(FPS)


def thud(c, e, amp, damp=13.0, freq=3.2):
    """Landing squash: 60 % on the hit frame, all of it one frame later, then it rings out."""
    n = (c - e) % LOOP
    if n == 0:
        return amp * 0.6
    dt = (n - 1) / float(FPS)
    return amp * math.exp(-damp * dt) * math.cos(2 * math.pi * freq * dt)


def wobble(c, e, amp, freq=4.5, damp=11.0):
    dt = since(c, e)
    return amp * math.exp(-damp * dt) * math.sin(2 * math.pi * freq * dt)


def keys(c, table, kind="smooth"):
    """Piecewise curve through (loop frame, value) keys that closes on itself at the loop seam."""
    pts = [(table[-1][0] - LOOP, table[-1][1])] + list(table) + [(table[0][0] + LOOP, table[0][1])]
    for (f0, a), (f1, b) in zip(pts, pts[1:]):
        if f0 <= c <= f1:
            if f1 == f0:
                return b
            u = (c - f0) / float(f1 - f0)
            if kind == "smooth" or a == b:
                w = rc.smooth(u)
            else:
                w = rc.slide(u, 0.0, 1.0)
            return a + (b - a) * w
    return pts[-1][1]


TILT = 15.0


def tilt_of(c):
    # beat 1: wind up the other way, swing over to the rook's left and stop dead on the hit
    # beat 2: swing across to the right, dead stop; beat 3 starts by standing up again
    if hit(1, 4) <= c <= hit(1):
        v = -4.0 + (TILT + 4.0) * rc.slide(c, hit(1, 4), hit(1))
    elif hit(1) < c <= hit(2, 3):
        v = TILT
    elif hit(2, 3) < c <= hit(2):
        v = TILT - 2 * TILT * rc.slide(c, hit(2, 3), hit(2))
    elif hit(2) < c <= hit(3, 0):
        v = -TILT
    elif hit(3, 0) < c <= hit(3, 5):
        v = -TILT * (1.0 - rc.smooth((c - hit(3, 0)) / 5.0))
    elif c < hit(1, 4):
        v = -4.0 * rc.smooth(c / 4.0)
    else:
        v = 0.0
    return v + wobble(c, hit(1), 2.6) - wobble(c, hit(2), 2.6)


SPIN_A, SPIN_B = hit(5, 4), hit(6)      # turret turn: one full circle, stops dead on beat 6's hit


def spin_progress(c):
    """0..1 with a short run-up, an even grind and a dead stop (trapezoid speed without the braking)."""
    n = float(SPIN_B - SPIN_A)
    x = min(max(c - SPIN_A, 0.0), n)
    acc = 7.0
    v = 1.0 / (n - acc / 2.0)
    return v * x * x / (2 * acc) if x < acc else v * (x - acc / 2.0)


def yaw_of(c):
    if c < hit(5, 0):
        return wobble(c, SPIN_B, 6.0)                  # last loop's stop has long died out
    if c < SPIN_A:
        return -14.0 * rc.smooth((c - hit(5, 0)) / 4.0)
    if c < SPIN_B:
        p = spin_progress(c)
        windup = -14.0 * (1.0 - rc.smooth((c - SPIN_A) / 6.0))
        return 360.0 * p + windup + 3.5 * math.sin(2 * math.pi * 10 * p)      # ratchet: "drrrr"
    return 360.0 + wobble(c, SPIN_B, 6.0)


HOPS = [  # the two little hops of the rocks, by hand: (take-off, landing, height)
    (hit(1, 5), hit(1), 0.05),
    (hit(2, 4), hit(2), 0.07),
]

# The jumps of beats 4, 7 and 8 take their crouch and flight from the hip height of two Mixamo clips the pawn dance
# already uses (read only, nothing downloaded): the same rise and fall as the pawn's, on the rook's rigid tower.
CLIP_DIR = os.path.join(rc.HERE, "..", "Pawn", "Mixamo")


def hip_curve(name):
    """{clip frame: hip height above standing, in standing hip heights}."""
    objs_before, acts_before = set(bpy.data.objects), set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=os.path.join(CLIP_DIR, name + ".fbx"))
    new = [o for o in bpy.data.objects if o not in objs_before]
    arm = next(o for o in new if o.type == 'ARMATURE')
    rest = (arm.matrix_world @ arm.data.bones["mixamorig:Hips"].head_local).z
    f0, f1 = (int(v) for v in arm.animation_data.action.frame_range)
    out = {}
    for f in range(f0, f1 + 1):
        scene.frame_set(f)
        out[f] = ((arm.matrix_world @ arm.pose.bones["mixamorig:Hips"].head).z - rest) / rest
    for o in new:
        bpy.data.objects.remove(o)
    for a in set(bpy.data.actions) - acts_before:
        bpy.data.actions.remove(a)
    scene.frame_set(1)
    return out


JOY = hip_curve("HopJoyfulJump")        # crouch bottom at clip 15, leaves at 19, top at 27, lands at 34
SMALL = hip_curve("HopJump_InPlace")    # crouch bottom at 17, leaves at 24, top at 32, lands at 40
# (loop frame from, to, curve, clip frame from, to, jump height in m, crouch squash)
CLIP_JUMPS = [
    (hit(4, 0), hit(4), JOY, 9.0, 34.2, 0.22, 0.11),
    (hit(7, 0), hit(7, 8), SMALL, 14.0, 39.6, 0.10, 0.07),
    (hit(7, 8), hit(7), SMALL, 14.0, 39.6, 0.10, 0.07),
    (hit(8, 0), hit(8), JOY, 9.0, 34.2, 0.36, 0.16),
]


def clip_jump(c):
    """(height off the floor, squash from the clip's crouch) at loop frame c."""
    up, sq = 0.0, 0.0
    for a, b, curve, s0, s1, height, crouch in CLIP_JUMPS:
        if not a < c < b:
            continue
        x = s0 + (s1 - s0) * (c - a) / float(b - a)
        i = int(x)
        v = rc.lerp(curve[i], curve[i + 1], x - i)
        up += max(v, 0.0) / max(curve.values()) * height
        low = curve[int(s0)]                    # how low the clip already is where we pick it up
        depth = low - min(curve.values())
        sq += max(low - v, 0.0) / depth * crouch * rc.ramp(c, a, a + 2) * (1.0 - rc.ramp(v, -0.02, 0.0))
    return up, sq


def up_of(c):
    return sum(rc.hop(c, a, b, h) for a, b, h in HOPS) + clip_jump(c)[0]


def squash_of(c):
    s = 0.0
    # landings
    for e, a in ((hit(1), 0.09), (hit(2), 0.09), (hit(4), 0.19), (hit(7, 8), 0.10), (hit(7), 0.11), (SPIN_B, 0.06)):
        s += thud(c, e, a)
    s += thud(c, hit(8), 0.23, damp=9.0, freq=2.0)
    # beat 3: two quick shoulder pumps, bottoms on frames 7 and 16 ("deolkeong deolkeong")
    s += keys(c, [(hit(3, 0), 0.0), (hit(3, 3), -0.07), (hit(3, 7), 0.15), (hit(3, 11), -0.09), (hit(3, 16), 0.15),
                  (hit(4, 0), 0.02), (hit(4, 2), 0.0)])
    s += clip_jump(c)[1]                       # the crouch before each jump (from the clips)
    s += keys(c, [(hit(4, 6), 0.0), (hit(4, 9), -0.10), (hit(4, 13), -0.02), (hit(4, 15), -0.03), (hit(4, 16), 0.0)])
    s += keys(c, [(hit(8, 6), 0.0), (hit(8, 9), -0.12), (hit(8, 12), -0.02), (hit(8, 15), -0.03), (hit(8, 16), 0.0)])
    # little dip before the turn
    s += 0.07 * rc.bump(c, hit(5, 0) - 1, hit(5, 7))
    # stretch while rocking over
    s -= 0.05 * rc.bump(c, hit(1, 6), hit(1, 15)) + 0.05 * rc.bump(c, hit(2, 6), hit(2, 15))
    return s


# hands: (out, fwd, up) per side
REST = rc.HAND_REST
UP = (0.40, 0.05, 0.765)          # one hand up during a rock
LOW = (0.41, 0.03, 0.43)          # the other one low
OPEN = (0.455, 0.0, 0.60)         # arms held wide through the turn
HURRAY = (0.365, 0.05, 0.79)      # both hands thrown up
DOWN = (0.385, 0.05, 0.44)        # wind-up before a throw
FLAP_U, FLAP_D = (0.43, 0.04, 0.70), (0.40, 0.04, 0.45)

HANDS = {
    "R": [(2, HURRAY), (hit(1, 6), LOW), (hit(1, 13), UP), (hit(2, 3), UP), (hit(2), LOW),
          (hit(3, 3), FLAP_U), (hit(3, 7), FLAP_D), (hit(3, 11), FLAP_U), (hit(3, 16), FLAP_D),
          (hit(4, 4), DOWN), (hit(4, 11), HURRAY), (hit(5, 0), HURRAY), (hit(5, 6), OPEN), (hit(6), OPEN),
          (hit(7, 1), DOWN), (hit(7, 5), FLAP_U), (hit(7, 8), DOWN), (hit(7, 13), FLAP_U), (hit(7), REST),
          (hit(8, 4), DOWN), (hit(8, 10), HURRAY)],
    "L": [(2, HURRAY), (hit(1, 6), DOWN), (hit(1), LOW), (hit(2, 3), LOW), (hit(2, 13), UP),
          (hit(3, 3), FLAP_U), (hit(3, 7), FLAP_D), (hit(3, 11), FLAP_U), (hit(3, 16), FLAP_D),
          (hit(4, 4), DOWN), (hit(4, 11), HURRAY), (hit(5, 0), HURRAY), (hit(5, 6), OPEN), (hit(6), OPEN),
          (hit(7, 1), DOWN), (hit(7, 5), FLAP_U), (hit(7, 8), DOWN), (hit(7, 13), FLAP_U), (hit(7), REST),
          (hit(8, 4), DOWN), (hit(8, 10), HURRAY)],
}


def hand_of(c, side):
    table = HANDS[side]
    v = [keys(c, [(f, p[i]) for f, p in table]) for i in range(3)]
    # hands keep going a little after a thud
    v[2] += wobble(c, hit(4), 0.035) + wobble(c, hit(8), 0.045) - wobble(c, hit(1), 0.02) - wobble(c, hit(2), 0.02)
    return tuple(v)


def loop_body(c):
    t = tilt_of(c)
    return rc.Body(up=up_of(c), yaw=yaw_of(c), tilt_side=t, pivot=(math.copysign(rc.FOOT_R, t), 0.0),
                   squash=squash_of(c), hands={s: hand_of(c, s) for s in ("L", "R")})


def body_k(k):
    """k = frames since the emote started."""
    rest = rc.Body(hands={"L": REST, "R": REST})
    if k < 0 or k >= EMOTE_LEN:
        return rest
    if k < INTRO:
        # the opening is a smaller version of beat 8 (dip, jump with both hands up, thud), so it ends exactly in the
        # state beat 1 starts from
        c = 7 * BEAT + k
        b = loop_body(c)
        b.up *= 0.65
        b.yaw = 0.0                # beat 8 carries the finished turn as 360: blending that from 0 would spin the tower
        if k < 5:
            b = rc.mix(rest, b, rc.smooth((k + 1) / 5.0))
        return b
    if k < CUT:
        return loop_body((k - INTRO) % LOOP)
    x = (k - CUT + 1) / float(BODY_BACK)
    if x >= 1.0:
        return rest
    return rc.mix(loop_body((k - INTRO) % LOOP), rest, rc.smooth(x))


R.bake(lambda t: body_k(int(round(t * FPS))), EMOTE_LEN / float(FPS))


def K(frame):
    """Emote frame of a scene frame."""
    return frame - R.e0


def F(k):
    return R.e0 + k


ALL = range(1, R.total + 1)


def body_now(frame):
    return R.body_at(frame)


def events(loop_frame, first=False):
    """Absolute emote frames of a loop event: one per shown loop. first=True adds the opening's copy (beat 8)."""
    out = [INTRO + n * LOOP + loop_frame for n in range(LOOPS + 1)]
    if first:
        out.append(INTRO - LOOP + loop_frame)
    return [e for e in out if 0 <= e < CUT]


# ---------------------------------------------------------------- helpers
def emat(name, color, emission=1.0, alpha=1.0, base=None):
    """Glowing material on a nearly black surface: the colour comes from the glow alone and stays saturated."""
    m = rc.mat(name, color, 1.0, emission, alpha)
    b = rc.bsdf(m)
    b.inputs["Base Color"].default_value = (*(base or tuple(v * 0.08 for v in color)), 1)
    try:
        b.inputs["Specular IOR Level"].default_value = 0.0
    except KeyError:
        pass
    return m


def proto(maker):
    """A mesh to share between many small objects."""
    o = maker()
    me = o.data
    bpy.data.objects.remove(o)
    return me


def inst(name, mesh, material):
    o = bpy.data.objects.new(name, mesh)
    scene.collection.objects.link(o)
    if material:
        if not o.material_slots:
            o.data.materials.append(None)
        o.material_slots[0].link = 'OBJECT'
        o.material_slots[0].material = material
    return o


_vis = {}


def vis(o, frame, v):
    if _vis.get(o.name) != v:
        rc.key_show(o, frame, v)
        _vis[o.name] = v


def aim_key(o, frame, p0, p1, radius):
    """Stretches a unit cylinder (radius 1, depth 1 along Z) from p0 to p1."""
    d = p1 - p0
    o.rotation_mode = 'QUATERNION'
    o.location = (p0 + p1) * 0.5
    o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    o.scale = (radius, radius, max(d.length, 1e-4))
    for p in ("location", "rotation_quaternion", "scale"):
        o.keyframe_insert(p, frame=frame)


CYL = proto(lambda: rc.cyl("protoCyl", 1.0, 1.0, verts=8))
BALL = proto(lambda: rc.ball("protoBall", 1.0))
CUBE = proto(lambda: rc.box("protoCube", (1, 1, 1)))
CYL.materials.append(None)
BALL.materials.append(None)
CUBE.materials.append(None)
STREAK = proto(lambda: rc.cyl("protoStreak", 0.12, 1.0, verts=8, cone_top=1.0))      # thin tail, thick head
STREAK.materials.append(None)

GOLD = (1.0, 0.36, 0.0)
BLUE = (0.0, 0.07, 1.0)
PINK = (1.0, 0.0, 0.09)
WHITE = (0.92, 0.90, 0.82)
GREEN = (0.0, 0.55, 0.08)

M_rope = rc.mat("Rope", (0.12, 0.07, 0.03), 0.9)
M_flags = [emat("FlagBlue", BLUE, 0.75), emat("FlagGold", GOLD, 0.85), emat("FlagWhite", WHITE, 0.8),
           emat("FlagPink", PINK, 0.75)]

# ---------------------------------------------------------------- how far the strings are out (0..1)
UNFURL_A, UNFURL_B = 5, HIT          # flung out during the opening jump, ends hit the floor with the thud


def reveal(k):
    if k < UNFURL_A or k >= CUT + 17:
        return 0.0
    if k < UNFURL_B:
        u = (k - UNFURL_A) / float(UNFURL_B - UNFURL_A)
        return 1.0 - (1.0 - u) ** 1.6
    if k < CUT + 2:
        return 1.0
    return max(0.0, 1.0 - ((k - CUT - 1) / 15.0) ** 1.5)       # "chwareureuk" back in


def stage_on(k):
    return rc.ramp(k, HIT - 6, HIT + 2) * (1.0 - rc.ramp(k, CUT + 2, CUT + 14))


# ---------------------------------------------------------------- bunting: mast -> hook -> floor on both sides
# Each string leaves the mast almost level, passes over the battlements and falls in one smooth curve to the floor (a
# Bezier), so rope and cloth stay clear of the tower. The top two points ride the rook's lean and squash, not its turn.
MAST_TOP = Vector((0.0, 0.0, 1.36))
SHOULDER_PT = {+1: Vector((0.58, 0.12, 1.31)), -1: Vector((-0.58, 0.12, 1.31))}
LOW_PT = {+1: Vector((0.72, 0.20, 0.36)), -1: Vector((-0.72, 0.20, 0.36))}
ANCHOR = {+1: Vector((1.58, 0.24, 0.03)), -1: Vector((-1.58, 0.24, 0.03))}
NSEG, NFLAG = 30, 6
FLAG_HALF, FLAG_H = 0.088, 0.24       # half the top edge, and how far the tip hangs from it (metres)
# (loop frame, size, half-waves) - each hit shakes the strings; the two small hops twang them hardest
SHAKES = [(hit(1), 0.055, 1), (hit(2), 0.055, 2), (hit(3, 7), 0.03, 3), (hit(3, 16), 0.03, 3),
          (hit(4), 0.11, 1), (SPIN_B, 0.07, 2), (hit(7, 8), 0.15, 1), (hit(7), 0.17, 1), (hit(8), 0.15, 1)]


def string_wave(k):
    """Displacement terms active at emote frame k: list of (amplitude now, half-waves)."""
    out = []
    shakes = [(e, a, n) for c, a, n in SHAKES for e in events(c)] + [(HIT, 0.15, 1)]
    for e, a, n in shakes:
        if 0 <= k - e < 60 and e < CUT:
            dt = (k - e) / float(FPS)
            out.append((a * math.exp(-5.5 * dt) * math.sin(2 * math.pi * 3.0 * dt + 0.5), n))
    return out


def turn_flutter(k):
    """The strings flare while the tower turns under them."""
    a = 0.0
    for e in events(SPIN_A):
        a = max(a, rc.ramp(k, e, e + 8) * (1.0 - rc.ramp(k, e + SPIN_B - SPIN_A, e + SPIN_B - SPIN_A + 12)))
    return a


def string_point(s, side, top, shoulder, k, r, waves, flare):
    """Point at fraction s (0 mast .. 1 floor end) of one string when only r of it is out."""
    u = s * r
    v = 1.0 - u
    full = (top * (v * v * v) + shoulder * (3 * v * v * u) + LOW_PT[side] * (3 * v * u * u) + ANCHOR[side] * (u ** 3))
    if k < UNFURL_B or k >= CUT:
        # flung (or pulled) in a shallow arc above the final path
        full.z += (0.16 if k < UNFURL_B else 0.12) * math.sin(math.pi * min(s, 1.0)) * (1.0 - r)
    loose = rc.ramp(u, 0.25, 0.55)                 # the part over the battlements holds still
    for a, n in waves:
        d = a * math.sin(math.pi * s * n) * r * loose
        full.z += d
        full.y += d * 0.35
    full.y += flare * 0.07 * math.sin(math.pi * s) * math.sin(k * 0.9 + s * 7.0 + side) * loose
    full.z = max(full.z, 0.02)
    return full


def flag_object(name, material):
    """A triangle with its own mesh: its three corners are keyed directly, so the cloth can hang straight down from a
    slanting rope."""
    o = rc.mesh_from(name, [(0, 0, 0), (0.1, 0, 0), (0.05, 0, -0.1)], [(0, 1, 2)])
    o.data.materials.append(material)
    return o


CLOTH = {}               # (flag name, frame) -> corners, for the seam check


def key_corners(o, frame, pts):
    CLOTH[(o.name, frame)] = [p.copy() for p in pts]
    for v, p in zip(o.data.vertices, pts):
        v.co = p
        v.keyframe_insert("co", frame=frame)


mast = inst("Mast", CYL, M_rope)
knob = inst("MastKnob", BALL, emat("Knob", GOLD, 0.4))
strings = {}
for side in (+1, -1):
    segs = [inst("Rope%d_%02d" % (side, i), CYL, M_rope) for i in range(NSEG)]
    flags = [flag_object("Flag%d_%02d" % (side, i), M_flags[(i + (0 if side > 0 else 2)) % 4]) for i in range(NFLAG)]
    peg = inst("Peg%d" % side, BALL, emat("Peg%d" % side, GOLD, 0.4))
    strings[side] = (segs, flags, peg)

for frame in ALL:
    k = K(frame)
    r = reveal(k)
    b = body_now(frame)
    M = b.matrix()
    swivel = rc.Body(b.x, b.fwd, b.up, 0.0, b.tilt_fwd, b.tilt_side, b.pivot, b.squash).matrix()
    top = swivel @ MAST_TOP
    out = r > 0.02
    vis(mast, frame, out)
    vis(knob, frame, out)
    if out:
        aim_key(mast, frame, M @ Vector((0, 0, 0.98)), top, 0.016)
        rc.key(knob, frame, loc=top, scale=0.035)
    waves = string_wave(k)
    flare = turn_flutter(k)
    for side, (segs, flags, peg) in strings.items():
        shoulder = swivel @ SHOULDER_PT[side]

        def at(s_):
            return string_point(s_, side, top, shoulder, k, r, waves, flare)
        pts = [at(i / float(NSEG)) for i in range(NSEG + 1)]
        for i, o in enumerate(segs):
            vis(o, frame, out)
            if out:
                aim_key(o, frame, pts[i], pts[i + 1], 0.011)
        vis(peg, frame, out)
        if out:
            rc.key(peg, frame, loc=pts[-1], scale=0.04)
        length = max(sum((pts[i + 1] - pts[i]).length for i in range(NSEG)), 0.2)
        ds = min(FLAG_HALF / length, 0.09)
        for i, o in enumerate(flags):
            s_ = 0.40 + 0.48 * i / float(NFLAG - 1)          # none over the battlements
            shown = out and s_ * r > 0.33       # only once its stretch of rope is past the battlements
            vis(o, frame, shown)
            if not shown:
                continue
            a = at(s_ - ds)
            c_ = at(min(s_ + ds, 1.0))
            mid = (a + c_) * 0.5
            t = (c_ - a).normalized()
            # square to the rope (inward and down), leaning a little toward gravity: the triangle stays a triangle on
            # the slope instead of collapsing into a sliver
            hang = Vector((side * t.z, 0.0, -side * t.x)) * 0.8 + Vector((0, 0, -0.2))
            hang.normalize()
            drop = FLAG_H * min(1.0, r * 1.5)
            if hang.z < -0.05:
                drop = min(drop, max(mid.z - 0.006, 0.0) / -hang.z)
            sway = 0.04 * math.sin(k * 0.33 + i * 1.3 + side) + sum(w for w, n in waves) * 0.35
            tip = mid + hang * drop + Vector((0.0, sway, 0.0))
            tip.z = max(tip.z, 0.006)
            key_corners(o, frame, (a, c_, tip))

# ---------------------------------------------------------------- chess-cell stage
GRID = 2                       # cells from -2..2: a line reaches two cells beyond the skirt cell
tiles = []
for ix in range(-GRID, GRID + 1):
    for iy in range(-GRID, GRID + 1):
        light = (ix + iy) % 2 == 0
        m = emat("Cell_%d_%d" % (ix, iy), (1.0, 0.62, 0.17) if light else (0.42, 0.16, 0.015), 0.6, 0.4)
        o = rc.tile("Tile_%d_%d" % (ix, iy), rc.CELL, (ix * rc.CELL, iy * rc.CELL, 0.006), m)
        tiles.append((o, m, ix, iy, light))
# the lit cell is a second, saturated square on top: brightening the cell itself only turned it pale cream
lit = []
for o, m, ix, iy, light in tiles:
    m2 = emat("Lit_%d_%d" % (ix, iy), (1.0, 0.42, 0.0) if light else (1.0, 0.24, 0.0), 1.5, 0.4)
    o2 = rc.tile("Tile_lit_%d_%d" % (ix, iy), rc.CELL, (ix * rc.CELL, iy * rc.CELL, 0.009), m2)
    lit.append((o2, m2))

# flashes: (loop frame, "fb" front-back line | "lr" left-right line | "cross", strength)
FLASH = [(hit(1), "fb", 1.0), (hit(2), "lr", 1.0), (hit(3, 7), "fb", 0.7), (hit(3, 16), "fb", 1.0),
         (hit(4), "lr", 1.0), (hit(7, 8), "fb", 1.0), (hit(7), "lr", 1.0), (hit(8), "cross", 1.3)]


def flash_level(k, ix, iy):
    v = 0.0
    for c, kind, a in FLASH:
        on = ((kind in ("fb", "cross") and ix == 0) or (kind in ("lr", "cross") and iy == 0))
        if kind == "cross" and not on:
            a_here = 0.35          # the rest of the stage blinks with the finale
        elif on:
            a_here = 1.0
        else:
            continue
        for e in events(c):
            d = k - e
            delay = max(abs(ix), abs(iy)) - 1          # runs outward from the rook
            d -= max(delay, 0) * 1
            if 0 <= d < 20:
                v = max(v, a * a_here * (1.0 if d < 5 else 1.0 - rc.smooth((d - 5) / 14.0)))
    return v


def sweep_level(k, ix, iy):
    """During the turret turn a cross of light goes round with the tower."""
    if ix == 0 and iy == 0:
        return 0.0
    v = 0.0
    for e in events(SPIN_A):
        d = k - e
        n = SPIN_B - SPIN_A
        if not -1 <= d < n + 10:
            continue
        c = SPIN_A + min(max(d, 0), n)
        yaw = math.radians(yaw_of(min(c, SPIN_B - 0.01)) if c < SPIN_B else 360.0)
        ang = math.atan2(iy, ix)
        # arm of the cross starts on the rook's front-back / left-right lines and turns with it
        w = max(0.0, math.cos(4 * (ang - yaw))) ** 3
        fade = rc.ramp(d, -1, 3) * (1.0 - rc.ramp(d, n, n + 9))
        v = max(v, w * fade)
    return v


for frame in ALL:
    k = K(frame)
    on = stage_on(k)
    for (o, m, ix, iy, light), (o2, m2) in zip(tiles, lit):
        appear = rc.ramp(k, 9 + max(abs(ix), abs(iy)) * 3, 14 + max(abs(ix), abs(iy)) * 3)
        lv = max(flash_level(k, ix, iy), sweep_level(k, ix, iy))
        if k >= CUT:
            lv *= 1.0 - rc.ramp(k, CUT, CUT + 8)
        base_a, base_e = (0.55, 0.35) if light else (0.75, 0.22)
        a = base_a * on * appear
        vis(o, frame, a > 0.01)
        rc.key_alpha(m, frame, a)
        rc.key_glow(m, frame, base_e)
        a2 = 0.92 * min(lv, 1.0) * on * appear
        vis(o2, frame, a2 > 0.03)
        rc.key_alpha(m2, frame, a2)

# ---------------------------------------------------------------- flames on the battlements + the fire ring
MERLONS = [math.radians(-90 + 60 * i) for i in range(6)]
M_flame = emat("Flame", (1.0, 0.11, 0.0), 1.5)
M_core = emat("FlameCore", (1.0, 0.55, 0.02), 1.6)
FLAME = proto(lambda: rc.cyl("protoFlame", 0.5, 1.0, verts=10, cone_top=0.0))
FLAME.materials.append(None)
flames = [(inst("Flame%d" % i, FLAME, M_flame), inst("Core%d" % i, FLAME, M_core),
           inst("Bulb%d" % i, BALL, M_flame), a) for i, a in enumerate(MERLONS)]


def flame_level(k):
    """Lit by the first pump of beat 3, burn through the turn, go up with the finale."""
    v = 0.0
    for e in events(hit(3, 7)):
        off = e - hit(3, 7) + hit(8)
        if e <= k < off + 4:
            pop = 1.0 + 0.9 * math.exp(-(k - e) / 2.5)
            v = max(v, pop * (1.0 - rc.ramp(k, off, off + 4)))
    if k >= CUT:
        v = 0.0
    return v


def spin_level(k):
    v = 0.0
    for e in events(SPIN_A):
        n = SPIN_B - SPIN_A
        d = k - e
        v = max(v, rc.ramp(d, 1, 8) * (1.0 - rc.ramp(d, n - 1, n + 7)))
    return v if k < CUT else 0.0


for frame in ALL:
    k = K(frame)
    lv = flame_level(k)
    sp = spin_level(k)
    M = body_now(frame).matrix()
    for i, (o, core, bulb, a) in enumerate(flames):
        for x in (o, core, bulb):
            vis(x, frame, lv > 0.03)
        if lv <= 0.03:
            continue
        melt = 1.0 - sp                       # gone into the comet's head at full speed
        rad = 0.24
        base = Vector((rad * math.cos(a), rad * math.sin(a), 1.135))
        flick = 1.0 + 0.22 * math.sin(k * 2.1 + i * 2.0) + 0.12 * math.sin(k * 3.7 + i)
        hgt = max(0.175 * lv * flick * melt, 1e-4)
        w = max(0.11 * min(lv, 1.3) * melt, 1e-4)
        axis = Vector((0, 0, 1))
        q = axis.to_track_quat('Z', 'Y')
        m = M @ (Matrix.Translation(base + axis * hgt * 0.5) @ q.to_matrix().to_4x4()
                 @ Matrix.Diagonal((w, w, hgt, 1)))
        rc.key_matrix(o, frame, m)
        m2 = M @ (Matrix.Translation(base + axis * hgt * 0.32 + Vector((0, 0, 0.004))) @ q.to_matrix().to_4x4()
                  @ Matrix.Diagonal((w * 0.62, w * 0.62, hgt * 0.62, 1)))
        rc.key_matrix(core, frame, m2)
        rc.key_matrix(bulb, frame, M @ (Matrix.Translation(base) @ Matrix.Diagonal((w * 0.42,) * 3 + (1,))))


def arc_tube(name, radius, a0, a1, w0, w1, material, n=18, sides=8):
    """Round tube along a circle from angle a0 (thickness w0) to a1 (thickness w1)."""
    verts, faces = [], []
    for i in range(n + 1):
        u = i / float(n)
        a = a0 + (a1 - a0) * u
        w = w0 + (w1 - w0) * u
        out_ = Vector((math.cos(a), math.sin(a), 0.0))
        for j in range(sides):
            q = 2 * math.pi * j / sides
            verts.append(out_ * (radius + w * math.cos(q)) + Vector((0, 0, w * math.sin(q))))
    for i in range(n):
        for j in range(sides):
            k_ = (j + 1) % sides
            faces.append((i * sides + j, i * sides + k_, (i + 1) * sides + k_, (i + 1) * sides + j))
    faces.append(tuple(range(sides - 1, -1, -1)))
    faces.append(tuple(n * sides + j for j in range(sides)))
    return rc.mesh_from(name, verts, faces, material)


RING_R = 0.43
RING_TIP = 15.0          # degrees, front edge lower
M_trail = emat("Trail", (1.0, 0.015, 0.0), 1.3, 0.95)
M_trailhead = emat("TrailHead", (1.0, 0.36, 0.0), 1.35, 0.98)
M_ringfire = emat("FireRing", (1.0, 0.30, 0.0), 1.4, 0.0)
trails = []
for i, a in enumerate(MERLONS):
    # tail behind the flame: the turn is counter-clockwise, so "behind" is toward smaller angles
    o = arc_tube("Trail%d" % i, RING_R, a - math.radians(54), a - math.radians(22), 0.003, 0.032, M_trail)
    head_ = arc_tube("TrailHead%d" % i, RING_R, a - math.radians(22), a, 0.032, 0.060, M_trailhead)
    trails.append((head_, a))
    trails.append((o, a))
fire_ring = rc.ring("FireRing", RING_R, 0.010, (0, 0, 1.15), M_ringfire)

for frame in ALL:
    k = K(frame)
    sp = spin_level(k)
    after = 0.0
    for e in events(SPIN_B):
        if 0 <= k - e < 22 and k < CUT:
            after = max(after, 1.0 - (k - e) / 22.0)
    b = body_now(frame)
    level = rc.Body(b.x, b.fwd, b.up, 0.0, b.tilt_fwd, b.tilt_side, b.pivot, b.squash).matrix()
    halo = level @ Matrix.Translation((0, 0, 1.19)) @ Matrix.Rotation(math.radians(RING_TIP), 4, 'X')
    for o, a in trails:
        vis(o, frame, sp > 0.05)
        if sp > 0.05:
            rc.key_matrix(o, frame, halo @ Matrix.Rotation(math.radians(b.yaw), 4, 'Z')
                          @ Matrix.Diagonal((0.6 + 0.4 * sp,) * 2 + (1, 1)))
    ring_a = 0.9 * after * (1.0 - sp)          # the hoop only appears at the dead stop
    vis(fire_ring, frame, ring_a > 0.02)
    if ring_a > 0.02:
        # stays as a hoop for a moment after the dead stop, widening as it fades
        grow = 1.0 + 0.35 * (1.0 - after) if after > 0 and sp < 0.9 else 1.0
        rc.key_matrix(fire_ring, frame, halo @ Matrix.Diagonal((grow, grow, 1.0, 1.0)))
        rc.key_alpha(M_ringfire, frame, ring_a)

# ---------------------------------------------------------------- stone grit off the battlements (beat 3)
M_grit = rc.mat("Grit", rc.STONE_DARK, 0.95)
M_grit2 = rc.mat("Grit2", rc.DUST, 0.95)


def burst_falling(tag, k0, count, spawn, vel, size, mats, life, gravity=4.5, floor=0.012):
    parts = []
    for i in range(count):
        o = inst("%s_%d" % (tag, i), CUBE, mats[i % len(mats)])
        parts.append((o, spawn(i), vel(i), size * random.uniform(0.7, 1.35), random.uniform(0, 6.28)))
        vis(o, 1, False)
    for o, p0, v, s, ph in parts:
        for frame in range(F(k0), min(F(k0) + life, R.total) + 1):
            d = (frame - F(k0)) / float(FPS)
            p = p0 + v * d + Vector((0, 0, -0.5 * gravity * d * d))
            p.z = max(p.z, floor)
            left = 1.0 - rc.ramp(frame - F(k0), life - 6, life)
            on = left > 0.02 and frame < F(k0) + life and frame < F(CUT) + 6
            vis(o, frame, on)
            if on:
                rc.key(o, frame, loc=p, rot=(ph + d * 7, ph * 0.7 + d * 5, ph), scale=s * left)


def crown_spot(_i):
    # sides and back of the crown only, so nothing falls across the face
    a = random.uniform(math.radians(-35), math.radians(215))
    return Vector((0.33 * math.cos(a), 0.33 * math.sin(a), random.uniform(0.86, 1.08)))


def crown_vel(_i, p0=None):
    a = random.uniform(math.radians(-35), math.radians(215))
    v = random.uniform(0.25, 0.75)
    return Vector((v * math.cos(a), abs(v * math.sin(a)) * 0.6, random.uniform(-0.25, 0.7)))


for n, c in enumerate((hit(3, 7), hit(3, 16))):
    for j, e in enumerate(events(c)):
        burst_falling("grit%d_%d" % (n, j), e, 16, crown_spot, crown_vel, 0.045, [M_grit, M_grit2], 18)

# ---------------------------------------------------------------- dust rings on the two big landings
M_dust = [rc.mat("DustRing%d" % i, (0.85, 0.80, 0.70), 1.0, 0.25, 0.0) for i in range(2)]


def dust_ring(tag, k0, big, material_index):
    m = rc.mat("Dust_%s" % tag, (0.55, 0.43, 0.27), 1.0, 0.2, 0.0)
    ring = rc.ring("ring_%s" % tag, 0.40, 0.035 if big else 0.028, (0, 0, 0.035), m)
    puffs = []
    for i in range(12 if big else 9):
        a = 2 * math.pi * i / (12 if big else 9) + 0.2
        for j, (da, dr) in enumerate(((0.0, 0.0), (0.17, 0.07))):        # two overlapping lumps per cloud
            puffs.append((inst("puff_%s_%d_%d" % (tag, i, j), BALL, m), a + da,
                          random.uniform(0.8, 1.25) * (1.0 if j == 0 else 0.7)))
    objs = [ring] + [p[0] for p in puffs]
    for o in objs:
        vis(o, 1, False)
    life = 17
    for frame in range(F(k0), min(F(k0) + life, R.total) + 1):
        u = (frame - F(k0)) / float(life)
        on = u < 1.0
        for o in objs:
            vis(o, frame, on)
        if not on:
            continue
        spread = 1.0 - (1.0 - u) ** 2.2
        reach = 1.0 + spread * (1.35 if big else 0.95)
        rc.key(ring, frame, scale=(reach, reach, 1.0))
        rc.key_alpha(m, frame, 0.62 * (1.0 - u) ** 1.2)
        for o, a, s in puffs:
            rad = 0.40 * reach + 0.03
            rc.key(o, frame, loc=(rad * math.cos(a), rad * math.sin(a), 0.05 + 0.05 * u),
                   scale=tuple((0.095 if big else 0.07) * s * (1.0 - 0.45 * u) * q for q in (1.0, 1.0, 0.6)))


for j, e in enumerate(events(hit(4))):
    dust_ring("small%d" % j, e, False, 0)
for j, e in enumerate(events(hit(8))):
    dust_ring("big%d" % j, e, True, 1)
dust_ring("open", HIT, False, 0)

# ---------------------------------------------------------------- fireworks
COLS = {"gold": GOLD, "blue": BLUE, "pink": PINK, "white": WHITE, "green": GREEN}
M_spark = {n: emat("Spark_%s" % n, c, 1.15) for n, c in COLS.items()}
M_flash = emat("Flash", (1.0, 0.62, 0.08), 2.0, 0.6)
big_burst_objects = []


def fibonacci_dirs(n):
    out = []
    for i in range(n):
        z = 1 - 2 * (i + 0.5) / n
        r = math.sqrt(1 - z * z)
        a = i * 2.399963
        out.append(Vector((r * math.cos(a), r * math.sin(a), z)))
    return out


def firework(tag, k_launch, k_pop, start, at, radius, n, colour, core_colour, size, store=None):
    """A rocket ("piyung") from start to `at`, popping ("pang") into a ball of streaks that droop and die."""
    rocket = inst("rocket_%s" % tag, BALL, M_spark["gold"])
    tail = inst("rtail_%s" % tag, STREAK, M_spark["gold"])
    flash = inst("flash_%s" % tag, BALL, M_flash)
    parts = []
    for i, d in enumerate(fibonacci_dirs(n)):
        parts.append((inst("fw_%s_%d" % (tag, i), STREAK, M_spark[colour]), d, random.uniform(0.88, 1.08),
                      inst("fwh_%s_%d" % (tag, i), BALL, M_spark[colour])))
    for i, d in enumerate(fibonacci_dirs(n // 3)):
        parts.append((inst("fwc_%s_%d" % (tag, i), STREAK, M_spark[core_colour]), d, random.uniform(0.45, 0.58),
                      inst("fwch_%s_%d" % (tag, i), BALL, M_spark[core_colour])))
    objs = [rocket, tail, flash] + [p[0] for p in parts] + [p[3] for p in parts]
    for o in objs:
        vis(o, 1, False)
    life = 30
    for frame in range(F(k_launch), min(F(k_pop) + life, R.total) + 1):
        k = K(frame)
        flying = k < k_pop
        vis(rocket, frame, flying)
        vis(tail, frame, flying)
        if flying:
            u = (k - k_launch + 1) / float(k_pop - k_launch + 1)
            p = start.lerp(at, 1 - (1 - u) ** 1.7)
            q = start.lerp(at, max(0.0, 1 - (1 - max(u - 0.3, 0.0)) ** 1.7))
            rc.key(rocket, frame, loc=p, scale=size * 1.1)
            aim_key(tail, frame, q, p, size * 0.85)
        d = k - k_pop
        vis(flash, frame, 0 <= d < 3)
        if 0 <= d < 3:
            rc.key(flash, frame, loc=at, scale=radius * (0.18, 0.26, 0.12)[d])
        on = 0 <= d < life
        for o, dr, s, h in parts:
            vis(o, frame, on)
            vis(h, frame, on)
            if not on:
                continue

            def pos(dd):
                tt = max(dd, 0) / float(FPS)
                reach = radius * s * (1.0 - math.exp(-7.0 * tt))
                return at + dr * reach + Vector((0, 0, -0.38 * tt * tt))
            head = pos(d + 0.7)
            back = pos(d - (5.0 if d < 12 else 3.0))     # long rays while it opens, short drooping dashes after
            fade = 1.0 - rc.ramp(d, 14, life)
            if d > 17 and (d + int(s * 97)) % 3 == 0:          # dying sparks twinkle
                fade *= 0.35
            aim_key(o, frame, back, head, max(size * 0.75 * fade, 1e-4))
            rc.key(h, frame, loc=head, scale=max(size * 0.95 * fade, 1e-4))
    if store is not None:
        store.extend(objs)


def confetti(tag, k0, at, count, spread):
    """Paper bits that flutter down from a big burst and are gone again above the rook's head (eye level stays clear)."""
    parts = []
    mats = [M_spark[c] for c in ("gold", "blue", "pink", "white", "green")]
    for i in range(count):
        o = inst("conf_%s_%d" % (tag, i), CUBE, mats[i % len(mats)])
        a = random.uniform(0, 6.28)
        r = math.sqrt(random.random()) * spread
        p0 = at + Vector((r * math.cos(a), r * 0.6 * math.sin(a), random.uniform(-0.25, 0.25)))
        parts.append((o, p0, random.uniform(0.55, 0.95), random.uniform(0, 6.28)))
        vis(o, 1, False)
    life = 40
    for frame in range(F(k0), min(F(k0) + life, R.total) + 1):
        d = (frame - F(k0)) / float(FPS)
        for o, p0, fall, ph in parts:
            p = p0 + Vector((0.07 * math.sin(d * 7 + ph), 0.04 * math.cos(d * 6 + ph), -fall * d))
            on = frame < F(k0) + life and p.z > 1.32 and frame < F(CUT) + 10
            vis(o, frame, on)
            if on:
                grow = min(1.0, (frame - F(k0) + 1) / 4.0) * rc.ramp(p.z, 1.32, 1.55)
                rc.key(o, frame, loc=p, rot=(ph + d * 9, ph * 2 + d * 4, ph),
                       scale=(0.095 * grow, 0.014 * grow, 0.06 * grow) if grow > 0.01 else (1e-4,) * 3)


CROWN_TOP = Vector((0.0, 0.0, 1.30))
for j, e in enumerate(events(hit(4))):
    pop = e + 7
    if pop < CUT + 6:
        firework("small%d" % j, e, pop, CROWN_TOP, Vector((0.12, 0.10, 2.14)), 0.44, 30, "gold", "white", 0.030)
BIG = [  # (pop delay after the landing, burst point, radius, colour, inner colour)
    (6, Vector((-0.84, 0.15, 2.22)), 0.60, "blue", "white"),
    (10, Vector((0.86, 0.20, 2.32)), 0.60, "pink", "gold"),
    (14, Vector((0.02, 0.30, 2.80)), 0.72, "gold", "white"),
]
for j, e in enumerate(events(hit(8))):
    for n, (delay, at, radius, colour, inner) in enumerate(BIG):
        firework("big%d_%d" % (j, n), e, e + delay, CROWN_TOP, at, radius, 46, colour, inner, 0.040,
                 big_burst_objects)
        confetti("%d_%d" % (j, n), e + delay + 2, at, 22, radius * 0.9)

# sparks, flames and paper are light, not solid things: no shadows on the floor
for o in scene.objects:
    if o.name.startswith(("fw_", "fwc_", "fwh_", "fwch_", "rocket_", "rtail_", "flash_", "conf_", "Flame", "Core", "Bulb", "Trail",
                          "FireRing", "RingHead", "Tile_")):
        o.visible_shadow = False

# ---------------------------------------------------------------- cameras: the strings and the sky must fit
R.frame_stage(look_z=1.36, zoom=1.52)
c = Vector((0, 0, 1.36))
H = rc.HEIGHT
R.cam_views["far"] = c + Vector((-H * 5.0, -H * 10.0, H * 4.5)) * 1.0       # stays at the game camera's distance

# ---------------------------------------------------------------- checks
STEP_STILLS = [
    -2,                                                   # standing
    1, 3, 6, 11, HIT,                                     # opening: standing start, flung out, landed
    INTRO + hit(1), INTRO + hit(2),                       # rocks
    INTRO + hit(3, 7), INTRO + hit(3, 11), INTRO + hit(3, 17),
    INTRO + hit(4, 11), INTRO + hit(4), INTRO + hit(4) + 9,
    INTRO + hit(5, 9), INTRO + hit(5, 16), INTRO + hit(6, 10), INTRO + hit(6) + 1,
    INTRO + hit(7, 4), INTRO + hit(7, 13),
    INTRO + hit(8, 4), INTRO + hit(8, 11), INTRO + hit(8),
    INTRO + LOOP + 6, INTRO + LOOP + 12, INTRO + LOOP + 22,   # big bursts while beat 1 of loop 2 runs
    CUT - 1, CUT + 6, CUT + 12, CUT + 22,
]


def seam_report():
    """Frame-to-frame change across the loop: the seam (beat 8 -> 1) must look like any other beat boundary."""
    ropes = [o for o in scene.objects if o.name.startswith("Rope")]
    flags = [o for o in scene.objects if o.name.startswith("Flag")]

    def snap(k):
        scene.frame_set(F(k))
        dg = bpy.context.evaluated_depsgraph_get()
        ev = R.mesh.evaluated_get(dg)
        me = ev.to_mesh()
        pts = [ev.matrix_world @ v.co for v in me.vertices]
        ev.to_mesh_clear()
        cloth = [q for o in flags for q in CLOTH.get((o.name, F(k)), [Vector()] * 3)]
        return pts, [o.matrix_world.translation.copy() for o in ropes] + cloth

    start = INTRO + LOOP          # second loop, with the first loop's leftovers behind it
    prev = snap(start - 1)
    print("SEAM loop frames: body = largest vertex move per frame (m), string = largest rope/flag move (m)")
    rows = []
    for k in range(start, start + EXTRA):
        cur = snap(k)
        rows.append((k, max((a - b).length for a, b in zip(cur[0], prev[0])),
                     max((a - b).length for a, b in zip(cur[1], prev[1]))))
        prev = cur
    # every boundary of the first full loop + the seam into loop 2
    for i in range(9):
        k = INTRO + i * BEAT
        if k == INTRO:
            continue
        a, b = snap(k - 1), snap(k)
        body = max((x - y).length for x, y in zip(b[0], a[0]))
        string = max((x - y).length for x, y in zip(b[1], a[1]))
        print("SEAM boundary %s body %.4f string %.4f%s" % (
            "beat %d->%d" % (i, i % 8 + 1), body, string, "   <-- loop seam" if i == 8 else ""))
    a, b = snap(INTRO + 2 * LOOP - 1), snap(INTRO + 2 * LOOP)
    print("SEAM second seam body %.4f string %.4f" % (max((x - y).length for x, y in zip(b[0], a[0])),
                                                      max((x - y).length for x, y in zip(b[1], a[1]))))
    a, b = snap(INTRO - 1), snap(INTRO)
    print("SEAM opening->beat 1 body %.4f string %.4f" % (max((x - y).length for x, y in zip(b[0], a[0])),
                                                          max((x - y).length for x, y in zip(b[1], a[1]))))
    worst = 0.0
    for c_ in range(0, LOOP, 1):
        p, q = snap(INTRO + c_), snap(INTRO + LOOP + c_)
        worst = max(worst, max((x - y).length for x, y in zip(p[0], q[0])))
    print("SEAM loop 1 vs loop 2, same loop frame, largest body difference %.5f m" % worst)
    prev = snap(INTRO - 1 + LOOP)
    peak = (0.0, 0)
    for k in range(INTRO + LOOP, INTRO + 2 * LOOP):
        cur = snap(k)
        v = max((x - y).length for x, y in zip(cur[0], prev[0]))
        peak = max(peak, (v, (k - INTRO) % LOOP))
        prev = cur
    print("SEAM fastest body frame inside a loop %.4f m at loop frame %d (beat %d)" % (
        peak[0], peak[1], peak[1] // BEAT + 1))
    # how far the drawn body strays from the centre
    far_ = 0.0
    for k in range(0, EMOTE_LEN, 2):
        pts = snap(k)[0]
        far_ = max(far_, max(math.hypot(p.x, p.y) for p in pts))
    print("SEAM furthest body point from the centre %.3f m (limit %.3f)" % (far_, rc.SKIRT_R + rc.HALF_STEP))


def rook_firework_still():
    """The fourth loop's big firework bursts in the shape of a rook: one still, not part of the video."""
    for o in big_burst_objects:
        o.animation_data_clear()
        o.hide_render = o.hide_viewport = True
    for o in list(scene.objects):
        if o.name.startswith("conf_"):
            o.animation_data_clear()
            o.hide_render = o.hide_viewport = True
    scene.frame_set(F(INTRO + LOOP + 12))
    cam_dir = (R.cam_views["front34"] - c).normalized()
    right = Vector((0, 0, 1)).cross(cam_dir).normalized()
    centre = Vector((0.0, 0.25, 2.45))
    outline = [(-0.44, -0.55), (0.44, -0.55), (0.44, -0.40), (0.32, -0.33), (0.23, 0.17), (0.38, 0.23),
               (0.38, 0.55), (0.23, 0.55), (0.23, 0.42), (0.08, 0.42), (0.08, 0.55), (-0.08, 0.55),
               (-0.08, 0.42), (-0.23, 0.42), (-0.23, 0.55), (-0.38, 0.55), (-0.38, 0.23), (-0.23, 0.17),
               (-0.32, -0.33), (-0.44, -0.40), (-0.44, -0.55)]

    def dot(x, z, colour, s, tail=0.07):
        p = centre + right * x + Vector((0, 0, z))
        out = (right * x + Vector((0, 0, z))).normalized()
        o = inst("rookfw", CYL, M_spark[colour])
        d = out * tail
        o.rotation_mode = 'QUATERNION'
        o.location = p - d * 0.5
        o.rotation_quaternion = d.to_track_quat('Z', 'Y')
        o.scale = (s, s, d.length)
        b = inst("rookfwh", BALL, M_spark[colour])
        b.location = p
        b.scale = (s * 1.25,) * 3

    for (x0, z0), (x1, z1) in zip(outline, outline[1:]):
        n = max(1, int(math.hypot(x1 - x0, z1 - z0) / 0.075))
        for i in range(n):
            u = i / float(n)
            dot((x0 + (x1 - x0) * u) * 1.15, (z0 + (z1 - z0) * u) * 1.05, "gold", 0.024)
    for x in (-0.11, 0.11):           # the two eyes
        for z in (-0.02, 0.05):
            dot(x, z, "blue", 0.03, 0.02)
    scene.render.resolution_x = scene.render.resolution_y = 640
    R.cam.location = R.cam_views["front34"]
    scene.render.filepath = os.path.join(R.out, NAME + "_stills", "fourth_loop_rook_firework.png")
    bpy.ops.render.render(write_still=True)


# only the close view is made (the user asked for no far video); pass "far" as the third argument to get one
R.views = R.views or ["front34"]
R.finish(stills=[k / float(FPS) for k in STEP_STILLS], still_views=tuple(R.views))
if MODE == "seam":
    seam_report()
elif MODE == "rookfire":
    rook_firework_still()
