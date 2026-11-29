# Knight joy emote "hoof tap dance" (EMOTE_SCRIPTS_KNIGHT 3.3, paid dance) - preview builder.
#
# Run with Blender in background:
#   blender -b --factory-startup --python build_hoof_tap.py -- <mode> [out_dir] [views]
#   mode: stills | video | blend | seam (print the seam / limit numbers, renders nothing)
#
# One loop = eight beats of 0.6 s (two bars, 4.8 s), the same beat as the pawn and rook dances; the big hits land on
# frame 16 of a beat like theirs. Preview: 0.5 s idle, the one-time opening (one beat: a small rear-and-stamp that lays
# the stage down and drops the wreath), three loops, ten frames of a fourth loop (cut in the middle of the taps), then
# the dance is cut: the body is back in 8 frames and the stage, wreath and flags fold away.
#
#   bar 1  beat 1-2  tap shuffle "ttageudak x4": quick side rock, arms pump like a trotting horse, a spark per hoof
#          beat 3    one hoof stamps "ttak!", head thrown up, a ring runs over the stage
#          beat 4    hop + quarter turn, DEAD STOP in profile (the signature pose): light beam behind, steel glint, petals
#   bar 2  beat 5-6  hop, hop, hop-turn back to the front, hop forward - a small "L" on the stage, a cell of light on
#                    every landing
#          beat 7    rear up (pivot on the hind hooves) turned 30 degrees aside and hopping forward, arms flail,
#                    snort puffs "pureureu", wreath blown back
#          beat 8    rears higher, slams down facing front "kwang!": horseshoe-shaped sparks all round, confetti;
#                    the next loop's tap shuffle walks it back to the centre
#
# The body is one periodic function of the frame inside the loop (every leftover wobble is measured modulo the loop),
# so beat 8 -> beat 1 is just one more beat boundary; "seam" prints the numbers. Props are simple stand-ins built in
# code; the sparks, glint, beam and cell lights stand in for Unity effects.

import bpy, math, os, random, sys
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import knight_common as rc

NAME = "knight_hoof_tap"
FPS = rc.FPS
BEAT = 18                  # 0.6 s
LOOP = 8 * BEAT            # 4.8 s
HIT = 16                   # frame inside a beat where the big hits land
INTRO = BEAT               # the one-time opening
LOOPS = 3                  # full loops in the preview
EXTRA = 10                 # frames of a fourth loop before the cut (cut in the middle of the taps)
CUT = INTRO + LOOPS * LOOP + EXTRA
END = 24                   # body back in BODY_BACK frames, props folded away by then
EMOTE_LEN = CUT + END
BODY_BACK = 8

random.seed(3304)

_argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
MODE = _argv[0] if _argv else "stills"

R = rc.setup(NAME)
scene = R.scene
try:
    scene.eevee.taa_render_samples = 16
except AttributeError:
    pass


def hit(beat, at=HIT):
    """Loop frame of a moment in beat 1..8."""
    return (beat - 1) * BEAT + at


# ---------------------------------------------------------------- curve helpers (all periodic over the loop)
def since(c, e):
    return ((c - e) % LOOP) / float(FPS)


def thud(c, e, amp, damp=13.0, freq=3.2):
    """Squash fully there on the contact frame, rings out."""
    dt = since(c, e)
    return amp * math.exp(-damp * dt) * math.cos(2 * math.pi * freq * dt)


def wobble(c, e, amp, freq=4.0, damp=10.0):
    """Overshoot after a dead stop: 0 on the stop frame, first swing in the direction of travel."""
    dt = since(c, e)
    return amp * math.exp(-damp * dt) * math.sin(2 * math.pi * freq * dt)


def _w(kind, u):
    if kind == "d":                      # speeds up into a dead stop
        return rc.slide(u, 0.0, 1.0)
    if kind == "o":                      # fast start, soft end
        return 1.0 - (1.0 - u) ** 2
    if kind == "l":
        return u
    return rc.smooth(u)


def curve(c, table):
    """Through (loop frame, value[, kind]) keys, closing on itself across the seam. kind = how the segment ARRIVING
    at that key moves: s smooth, d dead stop, o ease-out, l linear. Values may be tuples."""
    rows = [(r[0], r[1], r[2] if len(r) > 2 else "s") for r in table]
    pts = [(rows[-1][0] - LOOP, rows[-1][1], "s")] + rows + [(rows[0][0] + LOOP, rows[0][1], rows[0][2])]
    for (f0, a, _), (f1, b, kind) in zip(pts, pts[1:]):
        if f0 <= c <= f1:
            u = 0.0 if f1 == f0 else (c - f0) / float(f1 - f0)
            w = _w(kind, u)
            if isinstance(a, tuple):
                return tuple(x + (y - x) * w for x, y in zip(a, b))
            return a + (b - a) * w
    return pts[-1][1]


def sgn(v):
    return 0.0 if abs(v) < 1e-9 else math.copysign(1.0, v)


# ---------------------------------------------------------------- timing table
# taps: four "ttageudak" triplets in beats 1-2, accents on frames 7 and 16 of the beat, taps 2 frames apart
ACCENTS = [hit(1, 7), hit(1, 16), hit(2, 7), hit(2, 16)]
LEAN = [+1, -1, +1, -1]          # body leans onto that side (+ = its left); the OTHER hoof taps
TAPS = []                        # (loop frame, side of the tapping hoof, accent?)
for a, s in zip(ACCENTS, LEAN):
    TAPS += [(a - 4, -s, False), (a - 2, -s, False), (a, -s, True)]
STOMP = hit(3)                   # 52 "ttak!" with the right hoof
TURN_UP, TURN_DOWN = hit(4, 3), hit(4, 10)      # 57 -> 64 hop + quarter turn, "hwik", lands "chaeng"
POSE_BEAT = hit(4)               # 70: the beam peaks on the beat while the profile is held
HOPS = [  # (take-off, landing, height, from (x, y), to (x, y)) world metres; the knight faces -Y
    (TURN_UP, TURN_DOWN, 0.17, (0.0, 0.0), (0.12, 0.06)),
    (hit(5, 1), hit(5, 7), 0.08, (0.12, 0.06), (0.0, 0.06)),      # "ttak"
    (hit(5, 9), hit(5, 16), 0.08, (0.0, 0.06), (-0.12, 0.06)),    # "ttak"
    (hit(6, 0), hit(6, 7), 0.10, (-0.12, 0.06), (-0.12, 0.06)),   # "hwik": turn back to the front in the air
    (hit(6, 9), hit(6, 16), 0.12, (-0.12, 0.06), (-0.12, -0.06)), # "ttak": the short stroke of the L
]
CELL_HOPS = HOPS[1:]             # landings that light a cell
REAR_A, REAR_TOP, REAR_HI, SLAM = hit(7, 3), hit(7, 10), hit(8, 5), hit(8)     # 111, 118, 131, 142
# Rearing a 1.29 m piece by 35+ degrees throws the mane far behind the centre (1.10 m at 44 degrees, limit skirt +
# half a step = 0.69). So it rears UP AND FORWARD: the hind hooves hop to REAR_POS while it goes up, it slams there,
# and the tap shuffle of the next loop's beats 1-2 walks it back to the centre.
REAR_POS = (0.13, -0.30)            # forward along the turned facing (yaw +30 while reared)
SLAM_POS = (-0.03, -0.22)          # the hind hooves skip back a little as the front comes down
REAR_MOVE = (REAR_A - 1, REAR_TOP)
TAP_BACK = (2, 36)
SNORTS = [hit(7, 8), hit(7, 12), hit(7, 15), hit(8, 0)]


# ---------------------------------------------------------------- body
def tilt_side_of(c):
    v = curve(c, [(0, 0.0), (3, 6.0, "d"), (9, 6.0), (12, -6.0, "d"), (18, -6.0), (21, 6.0, "d"), (27, 6.0),
                  (30, -6.0, "d"), (36, -6.0), (39, 0.0), (45, 5.0), (48, 5.0), (STOMP, 0.0, "d"), (LOOP - 1, 0.0)])
    for e in (3, 12, 21, 30):
        v += wobble(c, e, 1.6 * (1 if e in (3, 21) else -1), freq=6.0, damp=16.0)
    v -= wobble(c, STOMP, 1.5)
    # "pureureu": the whole body shivers while reared
    v += 1.3 * math.sin(2 * math.pi * 11.0 * c / FPS) * rc.bump(c, REAR_TOP - 1, REAR_HI + 2)
    return v


def tilt_fwd_of(c):
    v = curve(c, [(0, 0.0), (36, 0.0), (40, -3.0), (47, 5.0), (STOMP, -13.0, "d"), (54, -12.0),
                  (TURN_UP, 5.0), (TURN_UP + 4, -2.0), (TURN_DOWN, 0.0, "d"),
                  (hit(7, 0), 0.0), (REAR_A, 7.0), (REAR_TOP, -36.0, "o"), (REAR_TOP + 3, -31.0),
                  (hit(7, 17), -32.0), (REAR_HI, -36.0), (SLAM, 0.0, "d"), (LOOP - 1, 0.0)])
    for a in ACCENTS:                                       # head dips a little with each accent
        v += thud(c, a, 2.5, damp=15.0)
    v -= wobble(c, STOMP, 3.0)                              # head flung further up, then back
    v -= wobble(c, REAR_TOP, 3.0)
    v += wobble(c, SLAM, 4.5, freq=3.5)                     # slam overshoots forward, settles across the seam
    for a, b, h, _, _ in HOPS[1:]:                          # lean into each small hop, land level
        v += 5.0 * rc.bump(c, a - 3, a + 2) - 3.0 * rc.bump(c, a + 1, b)
    return v


def yaw_tap(c):
    return 0.6 * curve(c, [(0, 0.0), (3, 6.0, "d"), (9, 6.0), (12, -6.0, "d"), (18, -6.0), (21, 6.0, "d"),
                           (27, 6.0), (30, -6.0, "d"), (36, -6.0), (40, 0.0), (LOOP - 1, 0.0)])


def yaw_of(c):
    a, b = TURN_UP, TURN_DOWN
    t0, t1 = HOPS[3][0], HOPS[3][1]
    if c < a - 2:
        v = 0.0
    elif c < a:
        v = 6.0 * rc.smooth((c - (a - 2)) / 2.0)             # wind-up the other way
    elif c < b:
        v = 6.0 * (1.0 - rc.smooth((c - a) / 3.0)) - 90.0 * rc.slide(c, a, b)
    elif c < t0:
        v = -90.0 - wobble(c, b, 9.0, freq=3.5)
    elif c < t1:
        v = -90.0 + 90.0 * rc.slide(c, t0, t1)
    else:
        v = wobble(c, t1, 7.0, freq=3.5)
    # rears turned a third of the way to its left (away from the front34 / game camera side) so the rear reads from the front and from the game camera,
    # swings back to the front with the slam
    v += curve(c, [(REAR_A - 2, 0.0), (REAR_TOP, 30.0, "o"), (REAR_HI, 32.0), (SLAM, 0.0, "d"), (LOOP - 1, 0.0)])
    v += wobble(c, SLAM, 4.0, freq=3.5)
    return v + yaw_tap(c)


def pos_of(c):
    if c < TAP_BACK[1] + 2:
        u = rc.smooth((c - TAP_BACK[0]) / float(TAP_BACK[1] - TAP_BACK[0]))
        return SLAM_POS[0] * (1 - u), SLAM_POS[1] * (1 - u)
    x, y = 0.0, 0.0
    for a, b, h, p0, p1 in HOPS:
        if c >= b:
            x, y = p1
        elif c > a:
            u = (c - a) / float(b - a)
            return p0[0] + (p1[0] - p0[0]) * u, p0[1] + (p1[1] - p0[1]) * u
    s0, s1 = REAR_MOVE
    if c > s0:
        u = rc.smooth((c - s0) / float(s1 - s0))
        x, y = x + (REAR_POS[0] - x) * u, y + (REAR_POS[1] - y) * u
    if c > REAR_HI:
        u = rc.smooth((c - REAR_HI) / float(SLAM - REAR_HI))
        x, y = REAR_POS[0] + (SLAM_POS[0] - REAR_POS[0]) * u, REAR_POS[1] + (SLAM_POS[1] - REAR_POS[1]) * u
    return x, y


def up_of(c):
    v = sum(rc.hop(c, a, b, h) for a, b, h, _, _ in HOPS)
    # taps: tiny lifts between the taps of a triplet, a bigger one across the switch of side
    for i, (f, side, acc) in enumerate(TAPS):
        if i + 1 < len(TAPS):
            g = TAPS[i + 1][0]
            v += rc.hop(c, f, g, 0.03 if acc else 0.012)
    v += rc.hop(c, SLAM, LOOP + TAPS[0][0], 0.025) + rc.hop(c + LOOP, SLAM, LOOP + TAPS[0][0], 0.025)
    v += rc.hop(c, 41, STOMP, 0.04)                      # hoof lifted high before the stamp
    v += rc.hop(c, REAR_MOVE[0] + 1, REAR_MOVE[1], 0.035)     # hind hooves hop forward as it goes up
    for s in (REAR_TOP + 2, REAR_TOP + 7):               # then prance in place on them
        v += rc.hop(c, s, s + 5, 0.022)
    v += rc.hop(c, REAR_HI - 5, SLAM, 0.05)
    return v


def squash_of(c):
    s = 0.0
    for f, side, acc in TAPS:
        s += thud(c, f, 0.055 if acc else 0.03, damp=18.0, freq=4.0)
    # stamp: stretch tall with the hoof up, squash hard on the stamp
    s += curve(c, [(38, 0.0), (46, -0.08), (STOMP - 1, -0.05), (STOMP, 0.0, "l"), (LOOP - 1, 0.0)])
    s += thud(c, STOMP, 0.16)
    # hop + quarter turn: dip, stretch in the air, squash on the landing
    s += curve(c, [(TURN_UP - 3, 0.0), (TURN_UP, 0.12, "o"), (TURN_UP + 2, -0.13, "o"), (TURN_DOWN - 2, -0.03),
                   (TURN_DOWN, 0.0, "l"), (LOOP - 1, 0.0)])
    s += thud(c, TURN_DOWN, 0.15)
    for a, b, h, _, _ in HOPS[1:]:
        s += 0.07 * rc.bump(c, a - 4, a + 1) - 0.07 * rc.bump(c, a, b - 1)
        s += thud(c, b, 0.085)
    # rear: dip, long stretch while up, extra stretch before the slam, the big squash
    s += curve(c, [(hit(7, 0), 0.0), (REAR_A, 0.09), (REAR_TOP - 3, -0.11, "o"), (REAR_TOP + 1, -0.04),
                   (hit(7, 17), -0.03), (REAR_HI, -0.08), (SLAM - 1, -0.10), (SLAM, 0.0, "l"), (LOOP - 1, 0.0)])
    s += thud(c, SLAM, 0.21, damp=11.0)
    s += 0.03 * math.sin(2 * math.pi * 11.0 * c / FPS + 1.0) * rc.bump(c, REAR_TOP - 1, REAR_HI + 2)
    return s


# ---------------------------------------------------------------- arms: designed poses + Mixamo acting on top
SH = Vector((rc.SHOULDER[0], rc.SHOULDER[1], rc.SHOULDER[2]))   # (out, fwd, up)
RUN = (0.29, 0.03, 0.54)
TUCK = (0.26, 0.07, 0.50)
PROUD = (0.29, 0.05, 0.65)
DOWN = (0.27, -0.02, 0.45)
TADA = (0.27, 0.12, 0.62)
HOPP = (0.28, 0.06, 0.57)
UPP = (0.25, 0.05, 0.71)
WIDE = (0.33, 0.0, 0.53)

BASE_HANDS = [(2, RUN), (36, RUN), (40, TUCK), (STOMP - 2, PROUD, "o"), (54, PROUD), (TURN_UP, DOWN),
              (TURN_UP + 5, TADA, "o"), (hit(5, 1), TADA), (hit(5, 4), HOPP), (hit(6, 16) + 1, HOPP), (REAR_A, DOWN),
              (REAR_TOP - 4, UPP, "o"), (SLAM - 3, UPP), (SLAM, WIDE, "d")]


def fit(h):
    """Keeps the ball hand where the short arm can reach: 0.13 - 0.205 from the shoulder, out of the body."""
    v = Vector(h) - SH
    L = min(max(v.length, 0.13), 0.205)
    v = v.normalized() * L if v.length > 1e-6 else Vector((L, 0, 0))
    p = SH + v
    return (max(p.x, 0.24), p.y, p.z)


CL_SHUF = rc.Clip("Shuffling_Dance")       # f100-145: both arms pump forward-up / back-down every 18 frames
CL_STOMP = rc.Clip("Stomping")             # f9-33: the stamp (hips bottom f21-23)
CL_HOP = rc.Clip("HopJump_InPlace")        # f13-45: crouch, throw the arms up, land
CL_FLAIL = rc.Clip("Flailing_Floating")    # f1-57: one full circle of both arms, played twice as fast


def _d(clip, f, ref, side, gain):
    a, b = clip.hands(f, sides=(side,))[side], ref[side]
    return Vector(((a[0] - b[0]) * gain[0], (a[1] - b[1]) * gain[1], (a[2] - b[2]) * gain[2]))


SHUF_REF = {s: tuple(sum(CL_SHUF.hands(f)[s][i] for f in range(100, 146)) / 46.0 for i in range(3))
            for s in ("L", "R")}
STOMP_REF = CL_STOMP.hands(9)
HOP_REF = CL_HOP.hands(13)
FLAIL_REF = {s: tuple(sum(CL_FLAIL.hands(f)[s][i] for f in range(1, 57)) / 56.0 for i in range(3))
             for s in ("L", "R")}


def hand_of(c, side):
    h = Vector(curve(c, [(r[0], tuple(r[1])) + tuple(r[2:]) for r in BASE_HANDS]))
    # taps: Shuffling f100-136 one source frame per loop frame; the left arm half a beat later -> they alternate
    w = rc.ramp(c, 0, 4) * (1.0 - rc.ramp(c, 34, 39))
    if w > 0:
        f = 100 + c + (9 if side == "L" else 0)
        h += _d(CL_SHUF, f, SHUF_REF, side, (0.0, 2.4, 2.0)) * w
    w = rc.ramp(c, 38, 42) * (1.0 - rc.ramp(c, 55, 59))
    if w > 0:
        f = rc.span(9, 33, (c - 40) / 20.0)
        h += _d(CL_STOMP, f, STOMP_REF, side, (1.0, 1.4, 1.6)) * w
    for i, (a, b, ht, _, _) in enumerate(HOPS):
        lo, hi = a - 4, b + 3
        if lo - 2 <= c <= hi + 2:
            f = rc.span(13, 45, (c - lo) / float(hi - lo))
            w = rc.ramp(c, lo - 2, lo + 1) * (1.0 - rc.ramp(c, hi - 1, hi + 2))
            g = 1.5 if i == 0 else 1.1
            h += _d(CL_HOP, f, HOP_REF, side, (1.0, g, g)) * w
    w = rc.ramp(c, REAR_TOP - 6, REAR_TOP - 2) * (1.0 - rc.ramp(c, SLAM - 4, SLAM - 1))
    if w > 0:
        f = 1 + ((c - (REAR_TOP - 6)) * 2) % 56
        h += _d(CL_FLAIL, f, FLAIL_REF, side, (1.0, 2.0, 2.0)) * w
    return fit(h)


def loop_body(c):
    ts, tf = tilt_side_of(c), tilt_fwd_of(c)
    x, y = pos_of(c)
    return rc.Body(x=x, fwd=-y, up=up_of(c), yaw=yaw_of(c), tilt_fwd=tf, tilt_side=ts,
                   pivot=(rc.FOOT_R * sgn(ts), 0.16 * sgn(tf)), squash=squash_of(c),
                   hands={s: hand_of(c, s) for s in ("L", "R")})


REST_HANDS = {"L": rc.HAND_REST, "R": rc.HAND_REST}


def body_k(k):
    """k = frames since the emote started."""
    rest = rc.Body(hands=dict(REST_HANDS))
    if k < 0 or k >= EMOTE_LEN:
        return rest
    if k < INTRO:
        # opening = a small copy of beat 8 (half-height rear, stamp on frame 16), so it ends in the state beat 1
        # starts from
        b = loop_body(7 * BEAT + k)
        b.tilt_fwd *= 0.45
        u = rc.smooth(k / float(HIT))          # steps forward onto the slam spot
        b.x, b.fwd = b.x * u, b.fwd * u
        b.squash *= 0.7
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
    return frame - R.e0


def F(k):
    return R.e0 + k


ALL = range(1, R.total + 1)


def events(c, first=False):
    """Emote frames of a loop moment, one per shown loop (first=True adds the opening's copy of beat 8)."""
    out = [INTRO + n * LOOP + c for n in range(LOOPS + 1)]
    if first:
        out.append(INTRO - LOOP + c)
    return sorted(e for e in out if 0 <= e < CUT)


# ---------------------------------------------------------------- object helpers
def emat(name, color, emission=1.0, alpha=1.0, base=None):
    m = rc.mat(name, color, 0.7, emission, alpha)
    if base is not None:
        rc.bsdf(m).inputs["Base Color"].default_value = (*base, 1)
    return m


def proto(maker):
    o = maker()
    me = o.data
    bpy.data.objects.remove(o)
    me.materials.clear()
    me.materials.append(None)
    return me


def inst(name, mesh, material, parent=None):
    o = bpy.data.objects.new(name, mesh)
    scene.collection.objects.link(o)
    if material is not None:
        o.material_slots[0].link = 'OBJECT'
        o.material_slots[0].material = material
    if parent is not None:
        o.parent = parent
    return o


def empty(name):
    o = bpy.data.objects.new(name, None)
    scene.collection.objects.link(o)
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
    o.rotation_quaternion = d.to_track_quat('Z', 'Y') if d.length > 1e-6 else (1, 0, 0, 0)
    o.scale = (radius, radius, max(d.length, 1e-4))
    for p in ("location", "rotation_quaternion", "scale"):
        o.keyframe_insert(p, frame=frame)


def prism(name, poly, z0, z1, material):
    n = len(poly)
    verts = [(x, y, z0) for x, y in poly] + [(x, y, z1) for x, y in poly]
    faces = [tuple(range(n - 1, -1, -1)), tuple(range(n, 2 * n))]
    faces += [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    return rc.mesh_from(name, verts, faces, material)


def ell_torus(name, rx, ry, minor, material, seg=36, tube=8):
    verts, faces = [], []
    for i in range(seg):
        a = 2 * math.pi * i / seg
        c = Vector((rx * math.cos(a), ry * math.sin(a), 0.0))
        n = Vector((ry * math.cos(a), rx * math.sin(a), 0.0)).normalized()
        for j in range(tube):
            b = 2 * math.pi * j / tube
            verts.append(c + n * (minor * math.cos(b)) + Vector((0, 0, minor * math.sin(b))))
    for i in range(seg):
        for j in range(tube):
            i2, j2 = (i + 1) % seg, (j + 1) % tube
            faces.append((i * tube + j, i2 * tube + j, i2 * tube + j2, i * tube + j2))
    o = rc.mesh_from(name, verts, faces, material)
    for p in o.data.polygons:
        p.use_smooth = True
    return o


CYL = proto(lambda: rc.cyl("protoCyl", 1.0, 1.0, verts=8))
BALL = proto(lambda: rc.ball("protoBall", 1.0))
CUBE = proto(lambda: rc.box("protoCube", (1, 1, 1)))

GOLD = (1.0, 0.62, 0.02)
PINK = (1.0, 0.25, 0.45)
WHITE = (0.95, 0.93, 0.86)
RED = (0.85, 0.05, 0.05)
BLUE = (0.03, 0.22, 1.0)
GREEN = (0.05, 0.75, 0.30)

# ---------------------------------------------------------------- the round wooden stage ("chak")
STAGE_R = 0.60
STAGE_TOP = 0.018
M_wood = [rc.mat("Plank0", rc.WOOD_LIGHT, 0.7), rc.mat("Plank1", (0.47, 0.29, 0.14), 0.7)]
M_rim = rc.mat("StageRim", rc.WOOD, 0.6)
M_nail = rc.mat("Nail", rc.GOLD, 0.35, metallic=0.8)
stage = empty("StageRoot")
NB, BW, GAP = 7, 0.165, 0.008
for i in range(NB):
    x0 = (i - NB / 2.0) * (BW + GAP) + GAP / 2
    x1 = x0 + BW
    xs = [x0 + (x1 - x0) * j / 6.0 for j in range(7)]
    lim = STAGE_R - 0.01
    xs = [min(max(x, -lim), lim) for x in xs]
    poly = [(x, -math.sqrt(max(STAGE_R ** 2 - x * x, 0.0))) for x in xs] + \
           [(x, math.sqrt(max(STAGE_R ** 2 - x * x, 0.0))) for x in reversed(xs)]
    b = prism("Plank%d" % i, poly, 0.0, STAGE_TOP, M_wood[i % 2])
    b.parent = stage
rim = rc.ring("StageRimRing", STAGE_R + 0.004, 0.02, (0, 0, STAGE_TOP * 0.6), M_rim)
rim.parent = stage
for i in range(12):
    a = 2 * math.pi * i / 12 + 0.26
    n = inst("Stud%d" % i, BALL, M_nail, stage)
    n.location = (STAGE_R * math.cos(a), STAGE_R * math.sin(a), STAGE_TOP + 0.016)
    n.scale = (0.016,) * 3

STAGE_IN = HIT                      # lands with the opening stamp


def stage_scale(k):
    if k < STAGE_IN - 3:
        return 0.0
    if k < STAGE_IN:
        return 0.35 + 0.65 * rc.smooth((k - (STAGE_IN - 3)) / 3.0)
    if k < CUT + 2:
        return 1.0 + 0.09 * math.exp(-(k - STAGE_IN) / 3.0) * math.cos((k - STAGE_IN) * 0.9)
    return max(0.0, 1.0 - ((k - CUT - 2) / 10.0) ** 1.5)


# ---------------------------------------------------------------- the two pennants beside the stage
M_pole = rc.mat("Pole", rc.WOOD, 0.7)
M_knob = emat("PoleKnob", GOLD, 0.3)
M_pennant = [emat("PennantBlue", rc.FLAG, 0.25), emat("PennantGold", GOLD, 0.25)]
flags = []
for side in (+1, -1):
    root = empty("FlagRoot%d" % side)
    root.location = (side * 0.72, 0.12, 0.0)
    pole = inst("FlagPole%d" % side, CYL, M_pole, root)
    pole.location, pole.scale = (0, 0, 0.24), (0.012, 0.012, 0.48)
    knob = inst("FlagKnob%d" % side, BALL, M_knob, root)
    knob.location, knob.scale = (0, 0, 0.49), (0.022,) * 3
    pen_root = empty("PennantRoot%d" % side)
    pen_root.parent = root
    pen_root.location = (0, 0, 0.0)
    tri = rc.mesh_from("Pennant%d" % side, [(0, 0, 0.465), (0, 0, 0.335), (side * 0.20, 0.0, 0.40)], [(0, 1, 2)],
                       M_pennant[0 if side > 0 else 1])
    tri.parent = pen_root
    flags.append((root, pen_root, side))


def flag_scale(k):
    a = STAGE_IN + 1 + 0
    if k < a:
        return 0.0
    if k < CUT + 2:
        u = (k - a) / 5.0
        return min(u, 1.0) * (1.0 + (0.16 * math.exp(-(k - a - 5) / 3.0) * math.cos((k - a - 5) * 1.0)
                                     if k >= a + 5 else 0.0))
    return max(0.0, 1.0 - ((k - CUT - 2) / 8.0) ** 1.5)


ACCENT_EVENTS = sorted(e for c in ACCENTS + [STOMP, TURN_DOWN, SLAM] + [h[1] for h in HOPS[1:]]
                       for e in events(c, first=(c == SLAM)))


def flag_jiggle(k):
    v = 0.0
    for e in ACCENT_EVENTS:
        if 0 <= k - e < 20:
            dt = (k - e) / float(FPS)
            v += (0.55 if (e - INTRO) % LOOP in (SLAM, STOMP) else 0.25) * math.exp(-8 * dt) * math.sin(
                2 * math.pi * 3.0 * dt)
    return v


for frame in ALL:
    k = K(frame)
    s = stage_scale(k)
    vis(stage, frame, s > 0.01)
    for ch in stage.children:
        vis(ch, frame, s > 0.01)
    rc.key(stage, frame, scale=(max(s, 1e-3), max(s, 1e-3), max(min(1.0, s), 1e-3)))
    fs = flag_scale(k)
    jg = flag_jiggle(k)
    for root, pen_root, side in flags:
        for ch in list(root.children) + list(pen_root.children):
            vis(ch, frame, fs > 0.01)
        rc.key(root, frame, scale=(max(min(fs, 1.0), 1e-3), max(min(fs, 1.0), 1e-3), max(fs, 1e-3)))
        sway = 0.22 * math.sin(k * 0.45 + side) + 0.08 * math.sin(k * 1.3 + 2 * side) + jg
        rc.key(pen_root, frame, rot=(0.0, 0.0, side * sway))

# ---------------------------------------------------------------- the winner's wreath on the neck ("pok")
dg = bpy.context.evaluated_depsgraph_get()
pts = [R.mesh.matrix_world @ v.co for v in R.mesh.data.vertices]
band = [p for p in pts if 0.60 < p.z < 0.70 and abs(p.x) < 0.2]
NX0, NX1 = min(p.x for p in band), max(p.x for p in band)
NY0, NY1 = min(p.y for p in band), max(p.y for p in band)
W_MINOR = 0.034
W_TILT = math.radians(24)          # front side lower
W_C = Vector(((NX0 + NX1) / 2, (NY0 + NY1) / 2 + 0.005, 0.655))
W_RX = (NX1 - NX0) / 2 + W_MINOR * 0.9
W_RY = (NY1 - NY0) / 2 / math.cos(W_TILT) + W_MINOR * 0.9
print("WREATH neck x %.3f..%.3f y %.3f..%.3f -> ring %.3f x %.3f" % (NX0, NX1, NY0, NY1, W_RX, W_RY))

wreath = empty("WreathRoot")
M_leaf = rc.mat("WreathLeaf", (0.06, 0.32, 0.07), 0.8)
M_leaf2 = rc.mat("WreathLeaf2", (0.12, 0.45, 0.10), 0.8)
M_flower = [emat("FlowerRed", RED, 0.15), emat("FlowerWhite", WHITE, 0.1), emat("FlowerGold", GOLD, 0.25)]
ell_torus("WreathRing", W_RX, W_RY, W_MINOR, M_leaf).parent = wreath
for i in range(18):
    a = 2 * math.pi * i / 18 + 0.1
    o = inst("WreathLeaf%d" % i, BALL, M_leaf2, wreath)
    o.location = ((W_RX + 0.012) * math.cos(a), (W_RY + 0.012) * math.sin(a), 0.012 * (1 if i % 2 else -1))
    o.rotation_euler = (0.4, 0.0, a)
    o.scale = (0.034, 0.016, 0.022)
for i in range(9):
    a = 2 * math.pi * i / 9 - math.pi / 2          # one flower right at the front
    o = inst("WreathFlower%d" % i, BALL, M_flower[i % 3], wreath)
    o.location = ((W_RX + 0.02) * math.cos(a), (W_RY + 0.02) * math.sin(a), 0.02)
    o.scale = (0.026,) * 3
# the medal-like rosette hanging at the front (reads at game distance)
ros = inst("WreathRosette", CYL, emat("Rosette", GOLD, 0.35), wreath)
ros.location = (0.0, -(W_RY + 0.035), -0.03)
ros.rotation_euler = (math.radians(90) - W_TILT, 0, 0)
ros.scale = (0.045, 0.045, 0.012)
for side in (+1, -1):
    rib = inst("WreathRibbon%d" % side, CUBE, emat("Ribbon%d" % side, rc.FLAG, 0.15), wreath)
    rib.location = (side * 0.022, -(W_RY + 0.03), -0.095)
    rib.rotation_euler = (-W_TILT * 0.4, side * 0.25, 0)
    rib.scale = (0.022, 0.006, 0.09)

WREATH_IN = (2, 11)                # falls from above the ears onto the neck, "pok" on frame 11


def anchor(frame):
    return R.body_at(frame).matrix() @ W_C


# spring: the wreath lags the neck (bounces on every landing). World offset, clamped softly.
off = Vector()
vel = Vector()
W_OM = 2 * math.pi * 3.2
W_Z = 0.28
offsets = {}
prev = [anchor(1), anchor(1)]
for frame in ALL:
    p = anchor(frame)
    acc = (p - 2 * prev[1] + prev[0]) * FPS * FPS * 0.3
    prev = [prev[1], p]
    if K(frame) <= WREATH_IN[1]:
        off, vel = Vector(), Vector()
    else:
        for _ in range(4):
            dt = 1.0 / FPS / 4
            a = -W_OM * W_OM * off - 2 * W_Z * W_OM * vel - acc
            vel += a * dt
            off += vel * dt
    o = Vector((0.03 * math.tanh(off.x / 0.03), 0.03 * math.tanh(off.y / 0.03), 0.05 * math.tanh(off.z / 0.05)))
    offsets[frame] = o


def rear_amount(frame):
    b = R.body_at(frame)
    return min(max(-b.tilt_fwd / 32.0, 0.0), 1.2)


for frame in ALL:
    k = K(frame)
    on = WREATH_IN[0] <= k < CUT + 10
    vis(wreath, frame, on)
    for ch in wreath.children:
        vis(ch, frame, on)
    if not on:
        continue
    M = R.body_at(frame).matrix()
    drop = 0.0
    grow = 1.0
    if k < WREATH_IN[1]:
        u = (k - WREATH_IN[0]) / float(WREATH_IN[1] - WREATH_IN[0])
        drop = 0.72 * (1.0 - u * u)
        grow = 1.0 + 0.7 * (1.0 - u)               # wide enough to pass over the head while falling
    else:
        drop = 0.035 * rc.settle(k, WREATH_IN[1], 4.0, 8.0)
        grow = 1.0 + 0.10 * rc.settle(k, WREATH_IN[1], 5.0, 9.0)
    if k >= CUT:
        grow *= max(0.0, 1.0 - ((k - CUT) / 10.0) ** 1.5)
    ra = rear_amount(frame)
    # blown back while reared: slides up the neck a little and tips its front up
    flutter = 0.05 * math.sin(k * 1.7) * ra
    local = (Matrix.Translation(W_C + Vector((0, 0.03 * ra, drop + 0.03 * ra)))
             @ Matrix.Rotation(W_TILT - math.radians(28) * ra + flutter, 4, 'X')
             @ Matrix.Diagonal((grow, grow, max(grow, 1e-3), 1.0)))
    m = Matrix.Translation(offsets[frame]) @ M @ local
    rc.key_matrix(wreath, frame, m)

# ---------------------------------------------------------------- hoof sparks (every tap, every hop landing)
M_spark = {n: emat("Spark_%s" % n, c, 1.4, base=tuple(v * 0.6 for v in c))
           for n, c in (("gold", GOLD), ("fire", rc.FIRE), ("white", (1.0, 0.95, 0.75)))}


def foot_world(frame, side):
    b = R.body_at(frame)
    p = b.matrix() @ Vector((side * 0.12, -0.07, 0.0))
    p.z = STAGE_TOP + 0.006
    return p


def spark_burst(tag, k0, at, count, speed, up, life, size, spread=1.0):
    parts = []
    for i in range(count):
        a = random.uniform(0, 2 * math.pi)
        v = Vector((math.cos(a) * speed * spread * random.uniform(0.5, 1.0),
                    math.sin(a) * speed * spread * random.uniform(0.5, 1.0), up * random.uniform(0.6, 1.2)))
        o = inst("%s_%d" % (tag, i), CYL, M_spark["gold" if i % 3 else "fire"])
        vis(o, 1, False)
        parts.append((o, v))
    for frame in range(F(k0), min(F(k0) + life, R.total) + 1):
        d = frame - F(k0)
        on = d < life and frame < F(CUT) + 8
        for o, v in parts:
            vis(o, frame, on)
            if not on:
                continue

            def pos(dd):
                t = max(dd, 0.0) / FPS
                p = at + v * t + Vector((0, 0, -0.5 * 6.0 * t * t))
                p.z = max(p.z, STAGE_TOP)
                return p
            fade = 1.0 - rc.ramp(d, life * 0.5, life)
            aim_key(o, frame, pos(d - 1.3), pos(d + 0.6), max(size * fade, 1e-4))


for i, (c, side, acc) in enumerate(TAPS):
    for j, e in enumerate(events(c)):
        spark_burst("tap%d_%d" % (i, j), e, foot_world(F(e), side), 7 if acc else 5, 0.65, 1.1 if acc else 0.8,
                    8, 0.016 if acc else 0.012)
for j, e in enumerate(events(STOMP)):
    spark_burst("stomp_%d" % j, e, foot_world(F(e), -1), 9, 0.7, 1.1, 9, 0.011)
for i, (a, b, h, _, _) in enumerate(HOPS):
    for j, e in enumerate(events(b)):
        for side in (+1, -1):
            spark_burst("hop%d_%d_%d" % (i, j, side), e, foot_world(F(e), side), 4, 0.5, 0.7, 7, 0.009)
spark_burst("open", HIT, Vector((0, -0.05, STAGE_TOP)), 10, 0.8, 1.0, 10, 0.011)

# ---------------------------------------------------------------- the stamp's ring over the stage (beat 3)


def wave_ring(tag, k0, at, r0, r1, life, alpha, minor=0.012, colour=rc.CELL_LIGHT):
    m = emat("Wave_%s" % tag, colour, 1.2, 0.0)
    o = rc.ring("wave_%s" % tag, 1.0, minor, (0, 0, 0), m)
    o.scale = (r0, r0, 1.0)
    vis(o, 1, False)
    for frame in range(F(k0), min(F(k0) + life, R.total) + 1):
        u = (frame - F(k0)) / float(life)
        on = u < 1.0 and frame < F(CUT) + 6
        vis(o, frame, on)
        if not on:
            continue
        r = r0 + (r1 - r0) * (1 - (1 - u) ** 2)
        rc.key(o, frame, loc=(at.x, at.y, STAGE_TOP + 0.006), scale=(r, r, 0.35))
        rc.key_alpha(m, frame, alpha * (1 - u) ** 1.3)


for j, e in enumerate(events(STOMP)):
    wave_ring("stomp%d" % j, e, foot_world(F(e), -1), 0.08, 0.62, 16, 0.95)
    wave_ring("stomp2_%d" % j, e + 3, foot_world(F(e), -1), 0.06, 0.45, 14, 0.6)
wave_ring("open", HIT, Vector((0, 0, 0)), 0.15, 0.65, 14, 0.8)

# ---------------------------------------------------------------- profile: light beam behind, steel glint, petals
cam_dir = (R.cam_views["front34"] - R.target.location)
cam_dir.z = 0.0
cam_dir.normalize()
yaw_cam = math.atan2(cam_dir.y, cam_dir.x) + math.pi / 2
M_beam = emat("Beam", (1.0, 0.72, 0.30), 2.4, 0.0)
M_beam2 = emat("BeamCore", (1.0, 0.90, 0.60), 3.0, 0.0)
beam = inst("Beam", CUBE, M_beam)
beam2 = inst("BeamCore", CUBE, M_beam2)
glint = [inst("Glint%d" % i, CUBE, emat("Glint%d" % i, (1.0, 0.97, 0.85), 4.0)) for i in range(2)]
for o in [beam, beam2] + glint:
    vis(o, 1, False)


def beam_level(k):
    v = 0.0
    for e in events(TURN_DOWN):
        d = k - e
        if -2 <= d < 26:
            v = max(v, rc.ramp(d, -2, 1) * (1.0 - rc.ramp(d, 14, 26)) * (
                1.0 + 0.5 * math.exp(-((k - (e + POSE_BEAT - TURN_DOWN)) ** 2) / 6.0)))
    return v if k < CUT else 0.0


for frame in ALL:
    k = K(frame)
    lv = beam_level(k)
    vis(beam, frame, lv > 0.01)
    vis(beam2, frame, lv > 0.01)
    if lv > 0.01:
        b = R.body_at(frame)
        base = Vector((b.x, -b.fwd, 0.0)) - cam_dir * 0.42
        for o, w, m, a in ((beam, 0.14, M_beam, 0.35), (beam2, 0.04, M_beam2, 0.6)):
            rc.key(o, frame, loc=(base.x, base.y, 1.05), rot=(0, 0, yaw_cam), scale=(w * (0.6 + 0.4 * min(lv, 1)),
                                                                                    0.004, 2.1))
            rc.key_alpha(m, frame, a * min(lv, 1.3))
    # glint "chaeng": a four-point star at the front hoof on the landing
    gl = 0.0
    for e in events(TURN_DOWN):
        d = k - e
        if 0 <= d < 9:
            gl = math.sin(math.pi * (d + 1) / 10.0)
    for i, o in enumerate(glint):
        vis(o, frame, gl > 0.02)
        if gl > 0.02:
            b = R.body_at(frame)
            p = b.matrix() @ Vector((0.0, -0.30, 0.30))
            sz = 0.17 * gl
            rc.key(o, frame, loc=p, rot=(0, (math.pi / 4 if i else -math.pi / 4) + k * 0.15, yaw_cam),
                   scale=(sz, 0.003, 0.012))

M_petal = [emat("Petal%d" % i, c, 0.15) for i, c in enumerate((PINK, WHITE, RED))]


def petals(tag, k0, count):
    parts = []
    for i in range(count):
        o = inst("petal_%s_%d" % (tag, i), CUBE, M_petal[i % 3])
        vis(o, 1, False)
        a = random.uniform(0, 2 * math.pi)
        parts.append((o, a, random.uniform(0.25, 0.55), random.uniform(0.25, 0.45), random.uniform(0, 6.28)))
    life = 34
    start = anchor(F(k0))
    for frame in range(F(k0), min(F(k0) + life, R.total) + 1):
        d = (frame - F(k0)) / float(FPS)
        for o, a, sp, fall, ph in parts:
            p = start + Vector((math.cos(a) * sp * min(d, 0.3) + 0.05 * math.sin(d * 8 + ph),
                                math.sin(a) * sp * min(d, 0.3) + 0.04 * math.cos(d * 7 + ph),
                                0.25 * min(d, 0.25) - fall * max(d - 0.15, 0.0)))
            on = frame < F(k0) + life and p.z > STAGE_TOP + 0.01 and frame < F(CUT) + 8
            vis(o, frame, on)
            if on:
                rc.key(o, frame, loc=p, rot=(ph + d * 9, ph + d * 5, ph), scale=(0.028, 0.004, 0.02))


for j, e in enumerate(events(TURN_DOWN)):
    petals("turn%d" % j, e, 9)

# ---------------------------------------------------------------- a cell of light under every hop of the L
CELL_MAT = []
for i, (a, b, h, p0, p1) in enumerate(CELL_HOPS):
    for j, e in enumerate(events(b)):
        m = emat("CellLight_%d_%d" % (i, j), rc.CELL_LIGHT, 1.4, 0.0)
        o = rc.tile("cell_%d_%d" % (i, j), rc.CELL, (p1[0], p1[1], STAGE_TOP + 0.004), m)
        vis(o, 1, False)
        for frame in range(F(e) - 1, min(F(e) + 20, R.total) + 1):
            d = frame - F(e)
            on = -1 <= d < 20 and frame < F(CUT) + 6
            vis(o, frame, on)
            if on:
                lv = 1.0 if d < 4 else 1.0 - rc.smooth((d - 4) / 16.0)
                rc.key_alpha(m, frame, 0.85 * lv * (0.5 if d < 0 else 1.0))
                rc.key_glow(m, frame, 0.6 + 1.8 * lv)
# the L itself stays faintly lit until the rear: the two long-stroke cells and the bend
for i, (a, b, h, p0, p1) in enumerate(CELL_HOPS):
    for j, e in enumerate(events(b)):
        m = emat("CellTrace_%d_%d" % (i, j), rc.CELL_DARK, 0.7, 0.0)
        o = rc.tile("trace_%d_%d" % (i, j), rc.CELL * 0.98, (p1[0], p1[1], STAGE_TOP + 0.002), m)
        vis(o, 1, False)
        end = e + (REAR_TOP - b) + 6
        for frame in range(F(e), min(F(end), R.total) + 1):
            k = K(frame)
            on = k < end and k < CUT + 4
            vis(o, frame, on)
            if on:
                rc.key_alpha(m, frame, 0.45 * (1.0 - rc.ramp(k, end - 8, end)))

# ---------------------------------------------------------------- snort puffs while reared ("pureureu")
SNOUT = Vector(rc.SNOUT)


def snort(tag, k0):
    life = 15
    ms = [rc.mat("Snort_%s_%d" % (tag, i), rc.STEAM, 1.0, 0.0, 0.0) for i in range(2)]
    objs = [inst("snort_%s_%d" % (tag, i), BALL, ms[i]) for i in range(2)]
    for o in objs:
        vis(o, 1, False)
    b0 = R.body_at(F(k0))
    M0 = b0.matrix()
    rot = M0.to_3x3().normalized().to_quaternion()
    for frame in range(F(k0), min(F(k0) + life, R.total) + 1):
        u = (frame - F(k0)) / float(life)
        on = u < 1.0 and frame < F(CUT) + 6
        for i, (o, m) in enumerate(zip(objs, ms)):
            vis(o, frame, on)
            if not on:
                continue
            side = 0.035 if i else -0.035
            start = M0 @ (SNOUT + Vector((side, 0.0, -0.01)))
            d = rot @ Vector((side * 3.0, -1.0, -0.35)).normalized()
            p = start + d * (0.30 * (1 - (1 - u) ** 2)) + Vector((0, 0, 0.06 * u))
            rc.key(o, frame, loc=p, scale=0.025 + 0.06 * u)
            rc.key_alpha(m, frame, 0.85 * (1 - u) ** 1.2)


for i, c in enumerate(SNORTS):
    for j, e in enumerate(events(c)):
        snort("%d_%d" % (i, j), e)

# ---------------------------------------------------------------- the slam: horseshoe sparks all round + confetti


def horseshoe_mesh():
    verts, faces = [], []
    n = 16
    a0, a1 = math.radians(-50), math.radians(230)
    r, w = 1.0, 0.30
    for i in range(n + 1):
        a = a0 + (a1 - a0) * i / n
        for rr in (r - w / 2, r + w / 2):
            verts.append((rr * math.cos(a), 0.0, rr * math.sin(a)))
    for i in range(n):
        faces.append((2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2))
    o = rc.mesh_from("protoShoe", verts, faces, None)
    me = o.data
    bpy.data.objects.remove(o)
    me.materials.append(None)
    return me


SHOE = horseshoe_mesh()
M_shoe = emat("ShoeFire", (1.0, 0.55, 0.08), 2.6, base=(1.0, 0.4, 0.05))
M_shoe_core = emat("ShoeCore", (1.0, 0.92, 0.55), 3.0)


def horseshoes(tag, k0, count, speed, life):
    parts = []
    for i in range(count):
        a = 2 * math.pi * i / count + 0.2
        o = inst("shoe_%s_%d" % (tag, i), SHOE, M_shoe if i % 2 else M_shoe_core)
        vis(o, 1, False)
        parts.append((o, a, random.uniform(0.85, 1.15)))
    for frame in range(F(k0), min(F(k0) + life, R.total) + 1):
        d = frame - F(k0)
        t = d / float(FPS)
        on = d < life and frame < F(CUT) + 8
        for o, a, s in parts:
            vis(o, frame, on)
            if not on:
                continue
            rad = 0.12 + 0.85 * speed * s * (1 - math.exp(-4.0 * t))
            z = STAGE_TOP + 0.05 + 1.5 * t - 4.2 * t * t
            z = max(z, STAGE_TOP + 0.03)
            sc = 0.075 * (1.0 if d < 4 else 1.0) * (1.0 - rc.ramp(d, life - 7, life)) * min(1.0, (d + 1) / 3.0)
            rc.key(o, frame, loc=(SLAM_POS[0] + rad * math.cos(a), SLAM_POS[1] + rad * math.sin(a), z),
                   rot=(0.5 * math.sin(d * 0.6 + a), 0.0, a + math.pi / 2 + 0.4 * math.sin(d * 0.8)), scale=max(sc, 1e-4))


M_conf = [M_spark["gold"], emat("ConfBlue", BLUE, 0.4), emat("ConfPink", PINK, 0.4), emat("ConfWhite", WHITE, 0.2),
          emat("ConfGreen", GREEN, 0.3)]


def confetti(tag, k0, count):
    parts = []
    for i in range(count):
        o = inst("conf_%s_%d" % (tag, i), CUBE, M_conf[i % len(M_conf)])
        vis(o, 1, False)
        a = random.uniform(0, 6.28)
        r = math.sqrt(random.random()) * 0.75
        p0 = Vector((r * math.cos(a), r * math.sin(a) * 0.8, random.uniform(1.55, 1.95)))
        parts.append((o, p0, random.uniform(0.6, 1.0), random.uniform(0, 6.28)))
    life = 40
    for frame in range(F(k0), min(F(k0) + life, R.total) + 1):
        d = (frame - F(k0)) / float(FPS)
        for o, p0, fall, ph in parts:
            pop = min(1.0, (frame - F(k0) + 1) / 4.0)
            p = p0 + Vector((0.08 * math.sin(d * 7 + ph), 0.05 * math.cos(d * 6 + ph), 0.20 * (1 - pop) - fall * d))
            on = frame < F(k0) + life and p.z > 1.35 and frame < F(CUT) + 8
            vis(o, frame, on)
            if on:
                g = pop * rc.ramp(p.z, 1.35, 1.55)
                rc.key(o, frame, loc=p, rot=(ph + d * 9, ph * 2 + d * 4, ph),
                       scale=(0.07 * g, 0.012 * g, 0.045 * g) if g > 0.01 else (1e-4,) * 3)


for j, e in enumerate(events(SLAM)):
    horseshoes("slam%d" % j, e, 8, 1.0, 20)
    spark_burst("slam_%d" % j, e, Vector((SLAM_POS[0], SLAM_POS[1] - 0.05, STAGE_TOP)), 16, 1.1, 1.5, 12, 0.013)
    wave_ring("slam%d" % j, e, Vector((SLAM_POS[0], SLAM_POS[1], 0)), 0.2, 0.75, 14, 1.0, 0.016, (1.0, 0.6, 0.15))
    confetti("%d" % j, e + 2, 26)

# ---------------------------------------------------------------- cameras
R.frame_stage(look_z=0.72, zoom=1.0)
H = rc.HEIGHT
c0 = Vector((0, 0, 0.72))
R.cam_views["far"] = c0 + Vector((-H * 5.0, -H * 10.0, H * 4.5))     # stays at the game camera's distance
R.cam.location = R.cam_views["front34"]

# ---------------------------------------------------------------- stills
L1 = INTRO
STEP_STILLS = [
    -2,                                                       # standing
    4, 9, HIT, HIT + 2,                                       # opening: small rear, stage + wreath land
    L1 + 3, L1 + ACCENTS[0], L1 + ACCENTS[1], L1 + ACCENTS[3],          # taps
    L1 + 46, L1 + STOMP, L1 + 54,                             # stamp
    L1 + TURN_UP, L1 + TURN_UP + 4, L1 + TURN_DOWN, L1 + POSE_BEAT,     # hop-turn, profile
    L1 + hit(5, 4), L1 + hit(5, 16), L1 + hit(6, 3), L1 + hit(6, 12), L1 + hit(6, 16),   # the L
    L1 + REAR_A, L1 + REAR_TOP, L1 + hit(7, 15), L1 + REAR_HI,                # rear
    L1 + SLAM - 3, L1 + SLAM, L1 + SLAM + 4, L1 + LOOP + 6,                    # slam, sparks into loop 2
    CUT - 1, CUT + 4, CUT + 10, CUT + 22,                                      # cut
]


def seam_report():
    """Body (all knight vertices) and wreath across beat boundaries and the loop seam, plus the limits."""
    dgr = bpy.context.evaluated_depsgraph_get()

    def snap(k):
        scene.frame_set(F(k))
        dgr.update()
        ev = R.mesh.evaluated_get(dgr)
        me = ev.to_mesh()
        p = [ev.matrix_world @ v.co for v in me.vertices]
        ev.to_mesh_clear()
        return p, wreath.matrix_world.translation.copy()

    def move(a, b):
        return max((x - y).length for x, y in zip(a[0], b[0])), (a[1] - b[1]).length

    print("SEAM loop %d frames = %.2f s, beat %d frames; %d loops shown, cut at emote frame %d" % (
        LOOP, LOOP / float(FPS), BEAT, LOOPS, CUT))
    start = INTRO + LOOP
    for i in range(8):
        k = start + i * BEAT
        a, b = snap(k - 1), snap(k)
        mv = move(b, a)
        print("SEAM beat %d->%d  body %.4f m  wreath %.4f m%s" % (
            (i - 1) % 8 + 1, i + 1, mv[0], mv[1], "   <-- loop seam (1->2)" if i == 0 else ""))
    for n in (2, 3):
        a, b = snap(INTRO + (n - 1) * LOOP - 1), snap(INTRO + (n - 1) * LOOP)
        mv = move(b, a)
        print("SEAM seam into loop %d  body %.4f m  wreath %.4f m" % (n, mv[0], mv[1]))
    a, b = snap(INTRO - 1), snap(INTRO)
    print("SEAM opening -> beat 1  body %.4f m  wreath %.4f m" % move(b, a))
    worst, wworst = 0.0, 0.0
    for c_ in range(0, LOOP, 2):
        p, q = snap(INTRO + LOOP + c_), snap(INTRO + 2 * LOOP + c_)
        mv = move(p, q)
        worst, wworst = max(worst, mv[0]), max(wworst, mv[1])
    print("SEAM loop 2 vs loop 3, same loop frame: largest body difference %.5f m, wreath %.5f m" % (worst, wworst))
    prev = snap(INTRO + LOOP - 1)
    peak = (0.0, 0)
    for k in range(INTRO + LOOP, INTRO + 2 * LOOP):
        cur = snap(k)
        v = move(cur, prev)[0]
        peak = max(peak, (v, (k - INTRO) % LOOP))
        prev = cur
    print("SEAM fastest body frame inside a loop %.4f m at loop frame %d (beat %d)" % (
        peak[0], peak[1], peak[1] // BEAT + 1))
    far_, hi_, k_far = 0.0, 0.0, 0
    for k in range(0, EMOTE_LEN, 2):
        pts_ = snap(k)[0]
        d = max(math.hypot(p.x, p.y) for p in pts_)
        if d > far_:
            far_, k_far = d, k
        hi_ = max(hi_, R.body_at(F(k)).up)
    print("SEAM furthest body point from the centre %.3f m at emote frame %d (loop frame %d) (limit %.3f)" % (
        far_, k_far, (k_far - INTRO) % LOOP, rc.SKIRT_R + rc.HALF_STEP))
    print("SEAM highest hop %.3f m (limit KNEE_HOP %.2f)" % (hi_, rc.KNEE_HOP))
    rest = snap(-1)
    back = None
    for k in range(CUT, EMOTE_LEN):
        if move(snap(k), rest)[0] < 1e-4:
            back = k - CUT
            break
    worst_cut = max(move(snap(k), snap(k - 1))[0] for k in range(CUT, CUT + BODY_BACK + 1))
    print("SEAM cut: back at rest %s frames after the cut, largest body move per frame on the way %.4f m" % (
        back, worst_cut))


R.finish(stills=[k / float(FPS) for k in STEP_STILLS], still_views=("front34", "front", "far"))
if MODE == "seam":
    seam_report()
if MODE == "curves":
    for c_ in range(LOOP):
        b_ = loop_body(c_)
        print("CURVE %3d x%+.3f f%+.3f up%.3f yaw%+7.1f tf%+6.1f ts%+5.1f sq%+.3f L(%.3f,%+.3f,%.3f) R(%.3f,%+.3f,%.3f)" % (
            (c_, b_.x, b_.fwd, b_.up, b_.yaw, b_.tilt_fwd, b_.tilt_side, b_.squash) + b_.hands["L"] + b_.hands["R"]))
