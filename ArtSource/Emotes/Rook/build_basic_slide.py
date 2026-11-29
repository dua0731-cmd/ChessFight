# Rook basic (free) emote "직선 쿵쿵" - Blender preview (Docs/Project/EMOTE_SCRIPTS_ROOK.md section 3.1).
#
# The rook does not walk: it slides in straight lines like a pushed chess piece and stops dead; the leftover inertia
# rocks the whole tower. Free emote = the rook's body and light on the floor only, no props, no devices. The cell
# lights and the dust here are stand-ins for Unity effects.
#
# Run: blender -b --factory-startup --python build_basic_slide.py -- <stills|video|blend> [out_dir] [views]

import math, os, sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rook_common as rc
from mathutils import Vector

NAME = "rook_basic_slide"
FPS = rc.FPS

# ---------------------------------------------------------------- timing (seconds of emote time)
SLIDE = 0.28                 # slide distance: under half a step (rc.HALF_STEP = 0.35)
F_GO, F_STOP = 0.55, 0.95    # 2: forward
B_GO, B_STOP = 1.70, 2.10    # 3: back to place
S_GO, S_STOP = 2.55, 2.95    # 4: to the rook's left
R_GO, R_STOP = 3.45, 3.80    # 4: back to place
JUMP, LAND = 4.20, 4.55      # 5: hop and slam
LENGTH = 5.70

CELL = 0.32                  # three cells past the centre end 1.12 out: about one step around the rook
CELLS = 4                    # 0 = under the feet .. 3 = farthest


# ---------------------------------------------------------------- curves
def track(t, pts):
    """Smooth piecewise curve through (time, value) points; flat before the first and after the last."""
    if t <= pts[0][0]:
        return pts[0][1]
    for (a, va), (b, vb) in zip(pts, pts[1:]):
        if t <= b:
            return rc.lerp(va, vb, rc.smooth((t - a) / (b - a)))
    return pts[-1][1]


def rock(t, stop, amp):
    """The tower carries on after a dead stop: tips over hard, comes back past upright, settles."""
    return track(t, [(stop, 0.0), (stop + 0.13, amp), (stop + 0.30, -amp * 0.32), (stop + 0.43, amp * 0.11),
                     (stop + 0.54, 0.0)])


def drag(t, go, stop, amp):
    """While sliding the base runs ahead of the top: lean against the direction of travel, gone at the stop."""
    return -amp * track(t, [(go - 0.12, 0.0), (go + 0.14, 1.0), (stop - 0.06, 0.8), (stop, 0.0)])


def grind(t, a, b):
    """Stone scraping on stone: +1 / -1 on alternate frames between a and b."""
    if not a < t < b:
        return 0.0
    return 1.0 if int(round(t * FPS)) % 2 else -1.0


def thud(t, at, amount):
    """Squash on an impact: full one frame after it, released with a small stretch."""
    return track(t, [(at, 0.0), (at + 0.05, amount), (at + 0.17, -amount * 0.35), (at + 0.30, 0.0)])


# Step 5's crouch and flight come from a real jump: hips height (1 = standing) of the Mixamo clip already in the repo,
# ArtSource/Emotes/Pawn/Mixamo/HopJoyfulJump.fbx, frames 9..48 at 30 fps. It hangs at the top before it drops.
# Only these numbers are used (the clip's arms and spine do not fit the rook; the landing squash is keyed by hand).
JOY_FIRST = 9
JOY_HIPS = (0.99, 0.97, 0.95, 0.92, 0.89, 0.87, 0.85, 0.85, 0.88, 0.93, 1.00, 1.08, 1.14, 1.18, 1.21, 1.23, 1.23, 1.24,
            1.24, 1.24, 1.23, 1.22, 1.20, 1.16, 1.11, 1.04, 0.97, 0.92, 0.90, 0.90, 0.92, 0.96, 0.99, 1.01, 1.02, 1.03,
            1.02, 1.01, 1.01, 1.00)


def joy_hips(t):
    """The clip's hips height at emote time t, retimed so take-off is at JUMP and touch-down at LAND (heavier and
    shorter than the human's)."""
    knots = ((4.00, 9.0), (JUMP - 0.05, 16.0), (JUMP, 19.0), (LAND, 34.5))
    if not knots[0][0] < t < LAND:
        return 1.0
    for (a, fa), (b, fb) in zip(knots, knots[1:]):
        if t <= b:
            frame = rc.lerp(fa, fb, (t - a) / (b - a))
            break
    i = min(max(frame - JOY_FIRST, 0.0), len(JOY_HIPS) - 1.001)
    return rc.lerp(JOY_HIPS[int(i)], JOY_HIPS[int(i) + 1], i - int(i))


# ---------------------------------------------------------------- the body
def body(t):
    # positions: every slide speeds up into a dead stop
    fwd = SLIDE * (rc.slide(t, F_GO, F_STOP) - rc.slide(t, B_GO, B_STOP))
    x = SLIDE * (rc.slide(t, S_GO, S_STOP) - rc.slide(t, R_GO, R_STOP))

    # 1: sink under its own weight (stays pressed while sliding forward)
    squash = track(t, [(0.0, 0.0), (0.12, -0.03), (0.34, 0.13), (0.55, 0.10), (F_STOP, 0.06), (F_STOP + 0.4, 0.0)])
    squash += thud(t, F_STOP, 0.09) + thud(t, B_STOP, 0.06) + thud(t, S_STOP, 0.09) + thud(t, R_STOP, 0.06)
    # small press before every later push
    for go in (B_GO, S_GO, R_GO):
        squash += 0.05 * rc.bump(t, go - 0.15, go + 0.12)

    tilt_fwd = (drag(t, F_GO, F_STOP, 5.0) + rock(t, F_STOP, 13.0)
                - drag(t, B_GO, B_STOP, 3.5) + rock(t, B_STOP, -8.0))
    tilt_side = (drag(t, S_GO, S_STOP, 5.0) + rock(t, S_STOP, 13.0)
                 - drag(t, R_GO, R_STOP, 3.5) + rock(t, R_STOP, -7.0))

    # 5: crouch, hop, slam, chest out
    hips = joy_hips(t)
    up = 0.20 * max(hips - 1.0, 0.0) / 0.24
    if t < JUMP:
        squash += 0.15 * max(1.0 - hips, 0.0) / 0.15
    squash += track(t, [(JUMP - 0.02, 0.0), (JUMP + 0.07, -0.11), (JUMP + 0.20, -0.03),
                        (LAND - 0.02, -0.08), (LAND + 0.04, 0.24), (LAND + 0.11, 0.17), (LAND + 0.25, -0.09),
                        (LAND + 0.38, 0.03), (LAND + 0.50, -0.035), (5.35, -0.035), (5.52, 0.02), (5.65, 0.0)])
    tilt_fwd += track(t, [(LAND + 0.15, 0.0), (LAND + 0.40, -8.0), (LAND + 0.52, -6.5), (5.30, -6.5), (5.55, 0.0)])

    # stone scraping: a tiny buzz while pressing down and while sliding
    buzz = grind(t, 0.22, 0.50)
    yaw = 1.2 * buzz
    for go, stop in ((F_GO, F_STOP), (B_GO, B_STOP), (S_GO, S_STOP), (R_GO, R_STOP)):
        g = grind(t, go + 0.03, stop - 0.02)
        up += 0.005 * max(g, 0.0)
        yaw += 0.8 * g

    # hands: pressed to the sides, flung a little by every stop, up for the hop, behind the waist at the end
    rest = Vector(rc.HAND_REST)
    tuck = Vector((0.305, 0.0, 0.43))
    air = Vector((0.37, 0.02, 0.69))
    proud = Vector((0.315, -0.07, 0.47))
    hands = {}
    for s in ("L", "R"):
        h = rest.lerp(tuck, track(t, [(0.03, 0.0), (0.24, 1.15), (0.34, 1.0)]))
        h.y += 0.07 * (rock(t, F_STOP, 1.0) - rock(t, B_STOP, 0.6))             # fwd
        h.x += (0.045 if s == "L" else -0.045) * (rock(t, S_STOP, 1.0) - rock(t, R_STOP, 0.6))
        h = h.lerp(air, track(t, [(4.02, 0.0), (JUMP, -0.05), (JUMP + 0.16, 1.0), (LAND - 0.07, 1.0),
                                  (LAND + 0.03, 0.0)]))
        h.z -= 0.04 * rc.bump(t, LAND, LAND + 0.22)
        h = h.lerp(proud, track(t, [(LAND + 0.14, 0.0), (LAND + 0.36, 1.12), (LAND + 0.48, 1.0)]))
        h = h.lerp(rest, rc.ramp(t, 5.38, 5.65))
        hands[s] = tuple(h)

    # rock on the edge of the feet on whichever side it leans to
    pivot = (rc.FOOT_R * max(-1.0, min(1.0, tilt_side / 2.0)), rc.FOOT_R * max(-1.0, min(1.0, tilt_fwd / 2.0)))
    return rc.Body(x=x, fwd=fwd, up=up, yaw=yaw, tilt_fwd=tilt_fwd, tilt_side=tilt_side, pivot=pivot,
                   squash=squash, hands=hands)


# ---------------------------------------------------------------- floor light
def glow_mat(name, color, strength):
    """Flat light: the colour comes from emission only, so the sun and the floor do not wash it out."""
    m = rc.mat(name, color, rough=1.0, emission=strength, alpha=0.99)
    b = rc.bsdf(m)
    b.inputs["Base Color"].default_value = (0, 0, 0, 1)
    b.inputs["Specular IOR Level"].default_value = 0.0
    return m


def square(name, size, inner, loc, material):
    """Flat square (inner = 0) or square frame on the floor, centred on loc, keyed by scale."""
    h = size / 2.0
    k = inner / 2.0
    out = [(-h, -h, 0), (h, -h, 0), (h, h, 0), (-h, h, 0)]
    if inner <= 0:
        o = rc.mesh_from(name, out, [(0, 1, 2, 3)], material)
    else:
        ins = [(-k, -k, 0), (k, -k, 0), (k, k, 0), (-k, k, 0)]
        faces = [(i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i) for i in range(4)]
        o = rc.mesh_from(name, out + ins, faces, material)
    o.location = loc
    o.visible_shadow = False
    return o


def light_cell(R, tag, pos, dark, t_on, t_off):
    """One chess cell of light: pops in at t_on (bright flash), holds, fades out from t_off. Light and dark squares
    alternate and each has a bright rim, so a line of them reads as a strip of chessboard, not as a skill warning."""
    if dark:
        fill_c, fill_s, rim_s = (0.62, 0.17, 0.004), 0.75, 1.2
    else:
        fill_c, fill_s, rim_s = (1.0, 0.60, 0.045), 1.7, 2.4
    fill = glow_mat("CellFill_" + tag, fill_c, fill_s)
    rim = glow_mat("CellRim_" + tag, (1.0, 0.70, 0.12), rim_s)
    x, y = pos
    objs = [square("Cell_" + tag, CELL * 0.97, 0, (x, y, 0.006), fill),
            square("CellRim_" + tag, CELL * 0.97, CELL * 0.83, (x, y, 0.008), rim)]
    on, off = R.f(t_on), R.f(t_off)
    for o, m, s in ((objs[0], fill, fill_s), (objs[1], rim, rim_s)):
        rc.key_show(o, 1, False)
        rc.key_show(o, on, True)
        for frame, scale, glow, alpha in ((on, 0.55, s * 2.2, 1.0), (on + 2, 1.14, s * 1.7, 1.0),
                                          (on + 5, 1.0, s, 0.99), (off, 1.0, s, 0.99),
                                          (off + 3, 0.86, s * 0.7, 0.55), (off + 6, 0.62, 0.0, 0.0)):
            rc.key(o, frame, scale=scale)
            rc.key_glow(m, frame, glow)
            rc.key_alpha(m, frame, alpha)
        rc.key_show(o, off + 7, False)


def floor_lights(R):
    # where cell i lies, by direction (rook-local: forward is -Y, its left is +X)
    def at(dx, dy, i):
        return (dx * CELL * i, dy * CELL * i)

    # 2 + 3: forward line lights cell after cell, running ahead of the rook (so the whole line is seen before the
    # tower covers its near half), goes out from the far end
    for i in range(CELLS):
        light_cell(R, "fwd%d" % i, at(0, -1, i), i % 2 == 1,
                   F_GO - 0.08 + 0.08 * i, B_GO + 0.03 + 0.10 * (CELLS - 1 - i))
    # 4: the same to the side
    for i in range(CELLS):
        light_cell(R, "side%d" % i, at(1, 0, i), i % 2 == 1,
                   S_GO - 0.08 + 0.08 * i, R_GO + 0.03 + 0.10 * (CELLS - 1 - i))
    # 5: all four directions at once, on the landing frame (centre first, out in two frames)
    light_cell(R, "cross_c", (0, 0), False, LAND, 5.25)
    for d, (dx, dy) in enumerate(((0, -1), (0, 1), (1, 0), (-1, 0))):
        for i in range(1, CELLS):
            light_cell(R, "cross%d_%d" % (d, i), at(dx, dy, i), i % 2 == 1,
                       LAND + (i - 1) / float(FPS), 5.05 + 0.07 * (CELLS - 1 - i))


# ---------------------------------------------------------------- dust (stand-in)
def dust_mat(name):
    """Sandy brown, darker than the grey floor once the sun is on it, so it does not read as white pebbles."""
    m = rc.mat(name, (0.36, 0.235, 0.115), rough=1.0, alpha=0.80)
    rc.bsdf(m).inputs["Specular IOR Level"].default_value = 0.0
    return m


def puff(R, name, start, push, radius, t0, life, material, rise=0.05):
    """A clump of three balls that bursts out from `start` along `push`, swells, then shrinks away."""
    f0 = R.f(t0)
    f1 = f0 + int(round(life * FPS))
    side = Vector((-push.y, push.x, 0)).normalized()
    for k, (off, r) in enumerate((((0, 0, 0), 1.0), ((0.9, 0.25, -0.15), 0.68), ((-0.85, -0.2, -0.2), 0.62))):
        o = rc.ball("%s_%d" % (name, k), radius * r, (0, 0, 0), material)
        o.visible_shadow = False
        base = Vector(start) + side * off[0] * radius + push.normalized() * off[1] * radius
        base.z = radius * r * 0.75 + off[2] * radius * 0.3
        rc.key_show(o, 1, False)
        rc.key_show(o, f0, True)

        def step(frame, base=base):
            u = (frame - f0) / float(f1 - f0)
            out = 1.0 - (1.0 - u) ** 3
            grow = min(1.0, 0.45 + u * 3.0) * (1.0 if u < 0.55 else max(0.0, 1.0 - (u - 0.55) / 0.45) ** 0.7)
            return {"loc": base + push * out + Vector((0, 0, rise * out)), "scale": (grow, grow, grow * 0.8)}

        rc.animate(o, f0, f1, step)
        rc.key_show(o, f1, False)


def dust(R):
    # 2: where it stops after the forward slide - bursts from under the front of the skirt
    m = dust_mat("DustStopF")
    for i, a in enumerate((-68, -32, 4, 38, 70)):
        d = Vector((math.sin(math.radians(a)), -math.cos(math.radians(a)), 0))
        start = Vector((0, -SLIDE, 0)) + d * rc.SKIRT_R
        puff(R, "DustF%d" % i, start, d * 0.24, 0.112 if i % 2 == 0 else 0.088, F_STOP, 0.65, m)
    # 4: a smaller burst at the side stop
    m = dust_mat("DustStopS")
    for i, a in enumerate((-48, 0, 46)):
        d = Vector((math.cos(math.radians(a)), -math.sin(math.radians(a)), 0))
        start = Vector((SLIDE, 0, 0)) + d * rc.SKIRT_R
        puff(R, "DustS%d" % i, start, d * 0.20, 0.100 if i == 1 else 0.084, S_STOP, 0.55, m)
    # 5: dust ring
    m = dust_mat("DustRing")
    n = 20
    for i in range(n):
        a = 2 * math.pi * (i + 0.5) / n
        a += 0.05 * math.sin(i * 2.7)                      # uneven, so it is a cloud ring and not a string of beads
        d = Vector((math.cos(a), math.sin(a), 0))
        k = 1.0 + 0.12 * math.sin(i * 4.3)
        puff(R, "DustR%d" % i, d * (rc.SKIRT_R + 0.02), d * 0.50 * k, (0.125 if i % 2 == 0 else 0.090) * k, LAND,
             0.72 + 0.12 * math.sin(i * 1.9), m, rise=0.07)
    # a soft flat band of dust sweeping out under the clumps
    rm = rc.mat("DustSweep", (0.40, 0.27, 0.14), rough=1.0, alpha=0.5)
    rc.bsdf(rm).inputs["Specular IOR Level"].default_value = 0.0
    n = 48
    verts = [(math.cos(2 * math.pi * i / n) * r, math.sin(2 * math.pi * i / n) * r, 0) for r in (1.0, 0.82)
             for i in range(n)]
    faces = [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    o = rc.mesh_from("DustSweep", verts, faces, rm)
    o.location = (0, 0, 0.012)
    o.visible_shadow = False
    f0 = R.f(LAND)
    rc.key_show(o, 1, False)
    rc.key_show(o, f0, True)
    for frame, radius, alpha in ((f0, 0.45, 0.65), (f0 + 3, 0.75, 0.55), (f0 + 7, 0.98, 0.32), (f0 + 13, 1.15, 0.0)):
        rc.key(o, frame, scale=(radius, radius, 1.0))
        rc.key_alpha(rm, frame, alpha)
    rc.key_show(o, f0 + 14, False)


# ---------------------------------------------------------------- build
R = rc.setup(NAME)
R.bake(body, LENGTH)
floor_lights(R)
dust(R)

# The emote is half on the floor, so the close view looks down at about the game camera's angle (the shared front34
# view is nearly level and squashes the cells into slivers). The far view stays the shared one.
R.frame_stage(look_z=0.42, zoom=1.06)
R.cam_views["front34"] = R.target.location + Vector((-1.50, -2.80, 1.38)) * 1.04
R.cam.location = R.cam_views["front34"]

R.finish(stills=[-0.2, 0.13, 0.40, 0.73, 0.93, 1.00,
                 1.10, 1.27, 1.87, 2.07, 2.23, 2.73,
                 2.97, 3.10, 3.63, 3.93, 4.17, 4.37,
                 4.57, 4.63, 4.73, 5.03, 5.23, 5.67],
         still_size=400)
