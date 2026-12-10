# Knight basic (free) emote "ㄱ자 뜀" - Blender preview (Docs/Project/EMOTE_SCRIPTS_KNIGHT.md section 3.1).
#
# Two quick hoof taps, low hop forward, low hop forward, and on the third hop the knight whips round in the air and
# lands sideways: the cells it touched light up as the chess knight's L. It freezes in profile (the chess piece's own
# silhouette), tosses its head and snorts, then hops back to face the front. Free emote = the knight's body and light
# on the floor only, no props. Cells, dust, snort puffs and the sparkle are stand-ins for Unity effects.
# Hops stay at or under knee height and inside half a step, so it never reads as the skill "꺾어 도약" (high jump with a
# landing shadow circle) - the floor light is chess cells, never a circle.
#
# Run: blender -b --factory-startup --python build_basic_ljump.py -- <stills|video|blend> [out_dir] [views]

import math, os, sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import knight_common as rc
from mathutils import Matrix, Vector

NAME = "knight_basic_ljump"
FPS = rc.FPS

# ---------------------------------------------------------------- timing (seconds of emote time)
TAP1, TAP2 = 0.18, 0.42          # 1: two hoof taps on the spot ("따그닥, 따그닥")
CROUCH = 0.62                    # 1: low before the first hop
H1 = (0.68, 0.98)                # 2: hop forward  (take-off, landing)
H2 = (1.08, 1.38)                # 2: hop forward
WIND = 1.50                      # 3: wind-up the other way before the twist
H3 = (1.58, 2.00)                # 3: the whip: up, turn 90 deg in the air, land sideways
SNORT = 2.45                     # 4: chin up and snort, profile hold
H4 = (3.05, 3.37)                # 5: hop back to the front
LENGTH = 3.85

STEP = 0.11                      # body travel per hop: 2 forward + 1 sideways stays inside half a step
HOP_LOW, HOP_TWIST = 0.13, rc.KNEE_HOP * 0.85
CELL = 0.38                      # floor cells of the L, spread wider than the body moves so the L reads past the skirt


# ---------------------------------------------------------------- curves
def track(t, pts):
    """Smooth piecewise curve through (time, value) points; flat before the first and after the last."""
    if t <= pts[0][0]:
        return pts[0][1]
    for (a, va), (b, vb) in zip(pts, pts[1:]):
        if t <= b:
            return rc.lerp(va, vb, rc.smooth((t - a) / (b - a)))
    return pts[-1][1]


def thud(t, at, amt, rise=0.04, fall=0.16):
    """Landing squash: quick in, slower out with a small rebound past zero (stretch)."""
    return amt * rc.pulse(t, at - rise, rise, fall) - amt * 0.35 * rc.bump(t, at + fall * 0.7, at + fall * 1.6)


def hop_stretch(t, a, b, amt):
    """Stretched while rising off the floor, back to normal at the top, a bit stretched again falling."""
    if not a < t < b:
        return 0.0
    u = (t - a) / (b - a)
    return -amt * (math.sin(u * math.pi * 2) ** 2 if u < 0.5 else 0.5 * math.sin(u * math.pi * 2) ** 2)


# ---------------------------------------------------------------- body
def body(t):
    e = rc.env(t, LENGTH, 0.12, 0.25)

    # where the body is: 2 forward, then the third hop goes to its left (+X), then back to the start
    fwd = track(t, [(H1[0], 0.0), (H1[1], STEP), (H2[0], STEP), (H2[1], 2 * STEP), (H4[0], 2 * STEP),
                    (H4[1], 0.0)])
    x = track(t, [(H3[0], 0.0), (H3[1], STEP), (H4[0], STEP), (H4[1], 0.0)])

    up = (rc.hop(t, *H1, HOP_LOW) + rc.hop(t, *H2, HOP_LOW) + rc.hop(t, *H3, HOP_TWIST)
          + rc.hop(t, *H4, HOP_LOW * 1.1))
    # the taps: the body pops up a little off each hoof
    up += 0.025 * (rc.bump(t, TAP1 - 0.07, TAP1 + 0.05) + rc.bump(t, TAP2 - 0.07, TAP2 + 0.05))

    # turn: wind back a little, whip past 90 in the air, settle on 90 (profile), turn back on the last hop
    yaw = track(t, [(1.40, 0.0), (WIND, -14.0), (H3[0] + 0.05, -10.0), (H3[0] + 0.24, 100.0), (H3[1], 96.0),
                    (H3[1] + 0.10, 87.0), (H3[1] + 0.22, 90.0), (H4[0], 90.0), (H4[1] - 0.04, -6.0),
                    (H4[1] + 0.12, 0.0)])

    # lean: bob left / right on the taps, nose down before each hop, chin up in the air, big chin-up at the snort
    tilt_side = 5.0 * rc.bump(t, 0.05, TAP1 + 0.08) - 5.0 * rc.bump(t, TAP1 + 0.08, TAP2 + 0.08)
    tilt_fwd = (7.0 * rc.bump(t, TAP2, H1[0] + 0.04) - 6.0 * rc.bump(t, H1[0], H1[1])
                + 5.0 * rc.bump(t, H1[1] - 0.04, H2[0] + 0.04) - 6.0 * rc.bump(t, H2[0], H2[1])
                + 9.0 * rc.bump(t, H2[1] - 0.04, H3[0] + 0.03) - 10.0 * rc.bump(t, H3[0], H3[1] - 0.05)
                + 4.0 * rc.bump(t, H3[1] - 0.04, H3[1] + 0.20)
                - track(t, [(2.18, 0.0), (2.36, 15.0), (2.80, 13.0), (2.95, 0.0)])
                + 6.0 * rc.bump(t, 2.95, H4[0] + 0.03) - 5.0 * rc.bump(t, H4[0], H4[1])
                + 4.0 * rc.bump(t, H4[1] - 0.03, H4[1] + 0.22))
    # snort shiver: the whole head lump shakes fast for a moment
    if SNORT - 0.02 < t < SNORT + 0.34:
        tilt_side += 2.6 * math.sin((t - SNORT) * 2 * math.pi * 14) * (1 - (t - SNORT) / 0.36)

    # squash / stretch about the feet
    sq = (thud(t, TAP1, 0.06) + thud(t, TAP2, 0.06)
          + 0.10 * rc.ramp(t, TAP2 + 0.08, CROUCH) * (1 - rc.ramp(t, CROUCH, H1[0]))
          + hop_stretch(t, *H1, 0.08) + thud(t, H1[1], 0.11)
          + hop_stretch(t, *H2, 0.08) + thud(t, H2[1], 0.11)
          + 0.12 * rc.ramp(t, H2[1] + 0.12, WIND) * (1 - rc.ramp(t, H3[0] - 0.02, H3[0] + 0.02))
          + hop_stretch(t, *H3, 0.12) + thud(t, H3[1], 0.16, fall=0.2)
          - 0.05 * rc.bump(t, 2.20, 2.70)                      # proud: a touch taller in the hold
          + thud(t, SNORT + 0.02, 0.04)
          + 0.07 * rc.bump(t, 2.86, H4[0] + 0.02)
          + hop_stretch(t, *H4, 0.07) + thud(t, H4[1], 0.10))

    # hands: knees-up march for the taps, tucked like front hooves in the air, flung wide on the whip
    hands = {}
    tap_u = rc.ramp(t, 0.0, CROUCH)
    tap = MARCH.hands(rc.span(4, 4 + 30, tap_u))
    tuck = {"L": (0.27, -0.10, 0.60), "R": (0.27, -0.10, 0.60)}
    wide = {"L": (0.40, 0.02, 0.62), "R": (0.40, 0.02, 0.62)}
    proud = {"L": (0.28, -0.06, 0.53), "R": (0.28, -0.06, 0.53)}
    for s in ("L", "R"):
        h = Vector(rc.HAND_REST)
        h = h.lerp(Vector(tap[s]), rc.ramp(t, 0.02, 0.12) * (1 - rc.ramp(t, CROUCH - 0.1, CROUCH)))
        air = max(rc.bump(t, H1[0] - 0.04, H1[1] + 0.02), rc.bump(t, H2[0] - 0.04, H2[1] + 0.02),
                  rc.bump(t, H4[0] - 0.04, H4[1] + 0.02))
        h = h.lerp(Vector(tuck[s]), max(air, rc.ramp(t, CROUCH - 0.1, H1[0]) * (1 - rc.ramp(t, H1[0], H1[1]))))
        h = h.lerp(Vector(wide[s]), rc.bump(t, H3[0] - 0.02, H3[1] + 0.06))
        h = h.lerp(Vector(proud[s]), rc.ramp(t, H3[1] + 0.06, 2.3) * (1 - rc.ramp(t, 2.85, 3.0)))
        # the snort jolts the hands a little
        h.z += 0.025 * rc.pulse(t, SNORT, 0.04, 0.2)
        hands[s] = tuple(Vector(rc.HAND_REST).lerp(h, e))

    return rc.Body(x=x * e, fwd=fwd * e, up=up * e, yaw=yaw * e, tilt_fwd=tilt_fwd * e, tilt_side=tilt_side * e,
                   squash=sq * e, hands=hands)


# ---------------------------------------------------------------- scene
R = rc.setup(NAME)
MARCH = rc.Clip("HighKneesWalk_InPlace")      # the pawn's knees-up march: arm pump for the two hoof taps
R.bake(body, LENGTH)
f = R.f

# -- the L of floor cells: start cell, two forward, one to the knight's left (= +X)
cells = [((0.0, 0.0), 0.0, "start"), ((0.0, CELL), H1[1], "c1"), ((0.0, 2 * CELL), H2[1], "c2"),
         ((CELL, 2 * CELL), H3[1], "c3")]
OFF = H4[1] - 0.05
for i, ((cx, cf), on, tag) in enumerate(cells):
    m = rc.mat("Cell_" + tag, rc.CELL_LIGHT if i % 2 == 0 else rc.CELL_DARK, 0.6, emission=0.0, alpha=0.9)
    o = rc.tile("Cell_" + tag, CELL, (cx, -cf, 0.004), m)
    rc.set_interp('BEZIER')
    start = TAP1 if tag == "start" else on - 0.02
    rc.key(o, f(-0.6), scale=0.0)
    rc.key(o, f(start - 0.01), scale=0.0)
    rc.key(o, f(start + 0.06), scale=1.12)
    rc.key(o, f(start + 0.14), scale=1.0)
    rc.key(o, f(OFF), scale=1.0)
    rc.key(o, f(OFF + 0.22), scale=0.0)
    rc.key_glow(m, f(start), 0.0)
    rc.key_glow(m, f(start + 0.05), 2.4)
    rc.key_glow(m, f(start + 0.25), 1.1)
    if tag != "start":
        # the L completes: one shared flash on all four cells when the third one lands
        rc.key_glow(m, f(H3[1] + 0.06), 1.1 if tag != "c3" else 2.4)
    rc.key_glow(m, f(H3[1] + 0.12), 2.2)
    rc.key_glow(m, f(H3[1] + 0.40), 1.1)
    rc.key_glow(m, f(OFF), 1.1)
    rc.key_glow(m, f(OFF + 0.22), 0.0)

# -- dust: a little puff at each hoof tap and each landing, under the body at that moment
dust_m = rc.mat("Dust", rc.DUST, 1.0, alpha=0.55)
puffs = [(TAP1, 0.6), (TAP2, 0.6), (H1[1], 1.0), (H2[1], 1.0), (H3[1], 1.4), (H4[1], 1.0)]
for n, (at, size) in enumerate(puffs):
    b = R.body_at(f(at))
    base = Vector((b.x, -b.fwd, 0.03))
    for k in range(4):
        ang = k * math.pi / 2 + n
        d = Vector((math.cos(ang), math.sin(ang), 0.0))
        o = rc.ball("Dust_%d_%d" % (n, k), 0.035 * size, base, dust_m)
        rc.key(o, f(at - 0.02), loc=base, scale=0.0)
        rc.key(o, f(at + 0.02), loc=base + d * 0.12, scale=1.0)
        rc.key(o, f(at + 0.30), loc=base + d * 0.26 * size + Vector((0, 0, 0.05)), scale=0.0)


# -- snort: two puffs out of the nostrils, forward and down, in the body's frame at that moment
def snout_world(frame, side):
    b = R.body_at(frame)
    p = Vector((rc.SNOUT[0] + side * 0.035, rc.SNOUT[1] + 0.02, rc.SNOUT[2] - 0.03))
    return b.matrix() @ p


steam_m = rc.mat("Steam", rc.STEAM, 1.0, alpha=0.75)
for side in (-1.0, 1.0):
    for k in range(3):
        at = SNORT + k * 0.05
        o = rc.ball("Steam_%d_%d" % (side, k), 0.045, (0, 0, 0), steam_m)
        p0 = snout_world(f(at), side)
        b = R.body_at(f(at))
        dirv = (b.matrix().to_3x3() @ Vector((side * 0.25, -1.0, -0.45))).normalized()
        rc.key(o, f(at - 0.01), loc=p0, scale=0.0)
        rc.key(o, f(at + 0.06), loc=p0 + dirv * 0.10, scale=1.0)
        rc.key(o, f(at + 0.40), loc=p0 + dirv * 0.32 + Vector((0, 0, 0.06)), scale=1.8)
        rc.key(o, f(at + 0.55), loc=p0 + dirv * 0.36 + Vector((0, 0, 0.09)), scale=0.0)

# -- sparkle: one four-point star by the raised chin
spark_m = rc.mat("Spark", rc.SPARK, 0.4, emission=6.0)
star = rc.mesh_from("Sparkle", [(0, 0, 0.07), (0.018, 0, 0), (0, 0, -0.07), (-0.018, 0, 0),
                                (0.07, 0, 0), (0, 0, 0.018), (-0.07, 0, 0), (0, 0, -0.018)],
                    [(0, 1, 2, 3), (4, 5, 6, 7)], spark_m)
sp = R.body_at(f(SNORT + 0.15)).matrix() @ Vector((0.10, -0.30, 1.02))
rc.key(star, f(SNORT + 0.05), loc=sp, rot=(0, 0, 0), scale=0.0)
rc.key(star, f(SNORT + 0.15), loc=sp, rot=(0, 0.6, 0), scale=1.3)
rc.key(star, f(SNORT + 0.40), loc=sp, rot=(0, 1.4, 0), scale=0.0)

R.frame_stage(look_z=0.6, zoom=1.15)
R.cam_views["top"] = Vector((0.05, -0.75, 3.6))    # check view: the L of cells seen from above
R.finish(stills=[-0.2, TAP1, CROUCH, (H1[0] + H1[1]) / 2, H1[1], (H2[0] + H2[1]) / 2, WIND, H3[0] + 0.12,
                 H3[0] + 0.24, H3[1], 2.2, SNORT + 0.1, 2.8, (H4[0] + H4[1]) / 2, H4[1], LENGTH - 0.1],
         still_views=("front34", "far", "front", "top"))
