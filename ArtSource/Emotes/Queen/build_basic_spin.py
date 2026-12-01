# Queen basic (free) emote "사방 회전" - Blender preview (Docs/Project/EMOTE_SCRIPTS_QUEEN.md section 3.1).
#
# Free emote = the queen's body and light on the floor only: no props, no spotlight. She does not walk and never thuds:
# hands gathered and tall, one slow top spin while a straight line of chess cells runs out in each of the eight
# directions she faces, a soft stop to the front, a bow - the eight lines flash together and go out from the far end.
# The floor light is straight lines only (never a ring: the skill's telegraph is a shrinking ring). The cells and the
# sparkles are stand-ins for Unity effects.
#
# Run: blender -b --factory-startup --python build_basic_spin.py -- <stills|video|blend> [out_dir] [views]

import math, os, sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import queen_common as rc
import bpy
from mathutils import Vector

NAME = "queen_basic_spin"
FPS = rc.FPS

# ---------------------------------------------------------------- timing (seconds of emote time)
SPIN_GO, SPIN_STOP = 0.80, 3.60     # 2: one slow turn, front to front
ACCEL, DECEL = 0.45, 0.60           # the turn eases in and out
OVER = 4.0                          # degrees past the front before she comes back (soft, not a thud)
SETTLED = 3.95                      # back to dead front
BOW_DOWN, BOW_LOW = 4.22, 4.65      # 3: the bow starts after one held beat
FLASH = 4.65                        # all eight lines flash at the bottom of the bow
RISE_GO, RISE_UP = 5.13, 5.70
LENGTH = 5.85

# ---------------------------------------------------------------- the floor star
RAYS = 8
CELLS = 4
CELL_LEN = 0.19                     # along the ray: four cells reach 1.05 from the centre, under one step past the skirt
CELL_WID = 0.18
FIRST_R = 0.38                      # centre of the innermost cell
RAY_STEP = 0.055                    # seconds from one cell to the next farther one
FAR_OFF, OFF_STEP = 5.06, 0.11      # farthest cells go out first

# ---------------------------------------------------------------- hands (out, fwd, up), measured: see probe in the doc
MEET = (0.081, 0.184, 0.800)        # the two ball hands just touch in front of the waist, outside the body
OPEN = (0.283, 0.020, 0.865)        # a little spread while turning
SIDE = (0.290, 0.005, 0.720)        # the bow: hands out to the sides, low
LIFT = (0.278, 0.030, 0.878)        # the little flourish just before they sweep down into it


def disconnect_arms(arm):
    """The arm and hand bones are 'connected' in the FBX, so Blender ignores the location keys queen_common writes and
    the hands land about 9 cm off the target. Disconnecting them (rest pose unchanged) makes the targets exact."""
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    for side in ("Left", "Right"):
        for part in ("Arm", "Hand"):
            arm.data.edit_bones["mixamorig:%s%s" % (side, part)].use_connect = False
    bpy.ops.object.mode_set(mode='OBJECT')


# ---------------------------------------------------------------- curves
def track(t, pts):
    """Smooth piecewise curve through (time, value) points; flat before the first and after the last."""
    if t <= pts[0][0]:
        return pts[0][1]
    for (a, va), (b, vb) in zip(pts, pts[1:]):
        if t <= b:
            return rc.lerp(va, vb, rc.smooth((t - a) / (b - a)))
    return pts[-1][1]


def _spin_table(step=1.0 / 600):
    """Angle of the turn (0..1) by time: speed eases in, holds, eases out."""
    n = int(round((SPIN_STOP - SPIN_GO) / step))
    acc, table = 0.0, [0.0]
    for i in range(n):
        t = SPIN_GO + (i + 0.5) * step
        acc += rc.ramp(t, SPIN_GO, SPIN_GO + ACCEL) * (1.0 - rc.ramp(t, SPIN_STOP - DECEL, SPIN_STOP))
        table.append(acc)
    return [v / acc for v in table], step


SPIN_TABLE, SPIN_DT = _spin_table()


def spun(t):
    i = min(max((t - SPIN_GO) / SPIN_DT, 0.0), len(SPIN_TABLE) - 1.001)
    return rc.lerp(SPIN_TABLE[int(i)], SPIN_TABLE[int(i) + 1], i - int(i))


def yaw_at(t):
    """Degrees, counter-clockwise from above, continuous: 0 -> a small wind-up back -> 364 -> 360."""
    windup = track(t, [(0.48, 0.0), (0.78, -7.0), (1.20, 0.0)])
    turn = (360.0 + OVER) * spun(t) - OVER * rc.ramp(t, SPIN_STOP, SETTLED)
    return windup + turn


# ---------------------------------------------------------------- the body
def body(t):
    # 1: tall, as if about to float; 2: stays lifted while turning; 3: comes to the floor without a sound
    up = track(t, [(0.10, 0.0), (0.60, 0.085), (0.95, 0.050), (3.10, 0.050), (3.68, 0.0)])
    squash = track(t, [(0.0, 0.0), (0.12, 0.028), (0.55, -0.090), (0.75, -0.072), (1.15, -0.035), (3.10, -0.035),
                       (3.66, 0.012), (3.84, -0.008), (3.98, 0.0),
                       (BOW_DOWN - 0.12, 0.0), (BOW_DOWN + 0.04, -0.035), (BOW_LOW, 0.185), (BOW_LOW + 0.17, 0.165),
                       (RISE_GO, 0.17),
                       (RISE_UP - 0.12, -0.018), (RISE_UP + 0.08, 0.0)])
    # lean into the turn (toward her left, the way she is going); a breath of counter-lean as she stops
    tilt_side = track(t, [(0.70, 0.0), (0.82, -1.0), (1.45, 5.5), (2.95, 5.5), (3.58, -1.2), (3.84, 0.0)])
    tilt_fwd = track(t, [(0.12, 0.0), (0.55, -2.0), (0.85, 0.0), (BOW_DOWN - 0.06, 0.0), (BOW_DOWN + 0.06, -1.0),
                         (BOW_LOW, 8.0), (RISE_GO, 7.6), (RISE_UP - 0.08, -1.2), (RISE_UP + 0.12, 0.0)])

    rest = Vector(rc.HAND_REST)
    meet, opened, side = Vector(MEET), Vector(OPEN), Vector(SIDE)
    hands = {}
    for s in ("L", "R"):
        h = rest.copy()
        # rest -> together in front, around the outside of the waist
        u = track(t, [(0.04, 0.0), (0.46, 1.0)])
        h = h.lerp(meet, u)
        h += Vector((0.055, 0.020, 0.0)) * math.sin(math.pi * u)
        # open a little for the turn
        u = track(t, [(0.80, 0.0), (1.32, 1.0)])
        h = h.lerp(opened, u)
        h += Vector((0.030, 0.035, 0.0)) * math.sin(math.pi * u)
        # the arms breathe once while turning, and come down softly as she stops
        h.z += 0.012 * math.sin(max(t - 1.32, 0.0) * 2.6) * (1.0 - rc.ramp(t, 3.2, 3.6))
        h = h.lerp(Vector((0.268, 0.025, 0.825)), track(t, [(3.30, 0.0), (3.85, 1.0)]))
        # the bow: hands out to the sides
        h = h.lerp(Vector(LIFT), track(t, [(BOW_DOWN - 0.16, 0.0), (BOW_DOWN + 0.10, 1.0)]))
        h = h.lerp(side, track(t, [(BOW_DOWN + 0.10, 0.0), (BOW_LOW + 0.04, 1.0)]))
        h = h.lerp(rest, track(t, [(RISE_GO + 0.05, 0.0), (RISE_UP + 0.10, 1.0)]))
        hands[s] = tuple(h)

    yaw = 0.0 if t >= SETTLED else yaw_at(t)
    # the bow tips over the front of her feet, so nothing goes under the floor
    pivot = (0.0, 0.13 if t >= SETTLED else 0.0)
    return rc.Body(up=up, yaw=yaw, tilt_fwd=tilt_fwd, tilt_side=tilt_side, pivot=pivot, squash=squash, hands=hands)


def ray_times():
    """When each of the eight lines starts: the moment her face comes round to that direction."""
    times = [SPIN_GO]
    t = SPIN_GO
    for k in range(1, RAYS):
        while yaw_at(t) < 45.0 * k - 6.0:
            t += 1.0 / 600
        times.append(t)
    return times


# ---------------------------------------------------------------- floor light
def glow_mat(name, color, strength):
    """Flat light: the colour comes from emission only, so the sun and the floor do not wash it out."""
    m = rc.mat(name, color, rough=1.0, emission=strength, alpha=0.99)
    b = rc.bsdf(m)
    b.inputs["Base Color"].default_value = (0, 0, 0, 1)
    b.inputs["Specular IOR Level"].default_value = 0.0
    return m


def slab(name, length, width, inner, material):
    """Flat rectangle (inner = 0) or frame (inner = border width) in the XY plane, length along local X."""
    hx, hy = length / 2.0, width / 2.0
    out = [(-hx, -hy, 0), (hx, -hy, 0), (hx, hy, 0), (-hx, hy, 0)]
    if inner <= 0:
        o = rc.mesh_from(name, out, [(0, 1, 2, 3)], material)
    else:
        ix, iy = hx - inner, hy - inner
        ins = [(-ix, -iy, 0), (ix, -iy, 0), (ix, iy, 0), (-ix, iy, 0)]
        faces = [(i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i) for i in range(4)]
        o = rc.mesh_from(name, out + ins, faces, material)
    o.visible_shadow = False
    return o


def light_cell(R, k, i, t_on):
    """One chess cell of ray k, i = 0 (by the skirt) .. CELLS-1. Light and dark squares alternate along the ray (and
    between neighbouring rays, so the eight lit lines never add up to concentric rings)."""
    dark = (i + k) % 2 == 1
    a = math.radians(45.0 * k)                     # her facing at yaw 45k: (sin a, -cos a)
    d = Vector((math.sin(a), -math.cos(a), 0.0))
    pos = d * (FIRST_R + CELL_LEN * i)
    ang = math.atan2(d.y, d.x)
    if dark:
        fill_c, fill_s = (0.36, 0.095, 0.002), 0.90
    else:
        fill_c, fill_s = (1.0, 0.56, 0.035), 1.30
    rim_s = 1.5
    fill = glow_mat("Cell_%d_%d" % (k, i), fill_c, fill_s)
    rim = glow_mat("CellRim_%d_%d" % (k, i), rc.CELL_LIGHT, rim_s)
    objs = []
    for name, inner, m, z in (("Ray%d_%d" % (k, i), 0.0, fill, 0.006), ("Ray%d_%d_rim" % (k, i), 0.016, rim, 0.008)):
        o = slab(name, CELL_LEN * 0.97, CELL_WID, inner, m)
        o.location = (pos.x, pos.y, z)
        o.rotation_euler = (0, 0, ang)
        objs.append(o)

    on = R.f(t_on)
    flash = R.f(FLASH)
    off = R.f(FAR_OFF + OFF_STEP * (CELLS - 1 - i))
    for o, m, c, s in ((objs[0], fill, fill_c, fill_s), (objs[1], rim, rc.CELL_LIGHT, rim_s)):
        rc.key_show(o, 1, False)
        rc.key_show(o, on, True)
        emit = rc.bsdf(m).inputs["Emission Color"]
        white = (1.0, 0.70, 0.10, 1.0)
        # frame, scale (length, width), glow, alpha, whiten 0..1
        for frame, scale, glow, alpha, w in (
                (on, (0.45, 0.55), s * 1.9, 1.0, 0.35), (on + 2, (1.06, 1.12), s * 1.5, 1.0, 0.15),
                (on + 5, (1.0, 1.0), s, 0.99, 0.0),
                (flash - 1, (1.0, 1.0), s, 0.99, 0.0), (flash + 1, (1.04, 1.24), s * 1.75, 1.0, 0.55),
                (flash + 5, (1.02, 1.12), s * 1.45, 1.0, 0.30), (flash + 9, (1.0, 1.0), s, 0.99, 0.0),
                (off, (1.0, 1.0), s, 0.99, 0.0), (off + 4, (0.82, 0.82), s * 0.7, 0.55, 0.0),
                (off + 8, (0.55, 0.55), 0.0, 0.0, 0.0)):
            rc.key(o, frame, scale=(scale[0], scale[1], 1.0))
            rc.key_glow(m, frame, glow)
            rc.key_alpha(m, frame, alpha)
            emit.default_value = tuple(rc.lerp(c[j] if j < 3 else 1.0, white[j], w) for j in range(4))
            emit.keyframe_insert("default_value", frame=frame)
        rc.key_show(o, off + 9, False)


def floor_star(R):
    for k, t_k in enumerate(ray_times()):
        for i in range(CELLS):
            light_cell(R, k, i, t_k + RAY_STEP * i)


# ---------------------------------------------------------------- sparkles under the feet (stand-in)
def star_mesh(name, radius, material, face):
    """Upright four-point sparkle, turned to `face` (a horizontal unit vector toward the near camera)."""
    side = Vector((-face.y, face.x, 0.0))
    up = Vector((0, 0, 1))
    verts = [(0, 0, 0)]
    for j in range(8):
        a = j * math.pi / 4
        r = radius if j % 2 == 0 else radius * 0.24
        verts.append(tuple(side * (math.sin(a) * r) + up * (math.cos(a) * r)))
    faces = [(0, 1 + j, 1 + (j + 1) % 8) for j in range(8)]
    o = rc.mesh_from(name, verts, faces, material)
    o.visible_shadow = False
    return o


def sparkles(R, face):
    # (angle deg, distance, height, size, delay): scattered around the hem, deliberately not on a circle
    spots = ((-62, 0.47, 0.10, 0.075, 0.00), (-18, 0.66, 0.06, 0.055, 0.12), (27, 0.43, 0.17, 0.065, 0.04),
             (71, 0.72, 0.09, 0.070, 0.18), (-105, 0.60, 0.20, 0.050, 0.09), (118, 0.48, 0.07, 0.055, 0.23),
             (6, 0.85, 0.12, 0.045, 0.27), (-40, 0.78, 0.24, 0.048, 0.31), (49, 0.58, 0.28, 0.042, 0.15))
    for n, (ang, dist, z, size, delay) in enumerate(spots):
        a = math.radians(ang)
        pos = Vector((math.sin(a) * dist, -math.cos(a) * dist, z))
        f0 = R.f(FLASH + delay)
        for layer, (color, strength, k) in enumerate((((0.80, 0.30, 0.0), 1.1, 2.3), (rc.SPARK, 2.6, 1.35))):
            m = glow_mat("Spark_%d_%d" % (n, layer), color, strength)
            o = star_mesh("Sparkle%d_%d" % (n, layer), size * k, m, face)
            o.location = pos + face * (0.004 * layer)
            rc.key_show(o, 1, False)
            rc.key_show(o, f0, True)
            for frame, scale, rise in ((f0, 0.2, 0.0), (f0 + 3, 1.35, 0.01), (f0 + 7, 0.6, 0.03), (f0 + 11, 1.1, 0.05),
                                       (f0 + 18, 0.0, 0.08)):
                rc.key(o, frame, loc=pos + face * (0.004 * layer) + Vector((0, 0, rise)), scale=scale)
            rc.key_show(o, f0 + 19, False)


# ---------------------------------------------------------------- build
R = rc.setup(NAME, floor_ring=False)      # no guide circle on the floor: this emote must not show any ring
disconnect_arms(R.queen)
R.bake(body, LENGTH)
floor_star(R)

# The emote is half on the floor, so the close view looks down more than the shared front34 (a nearly level camera
# squashes the lines into slivers). Azimuth 22.5 degrees keeps any of the eight lines from hiding right behind her.
R.frame_stage(look_z=0.64, zoom=1.0)
AZ, ELEV, DIST = math.radians(22.5), math.radians(31.0), 4.10
FACE_CAM = Vector((-math.sin(AZ), -math.cos(AZ), 0.0))
R.cam_views["front34"] = R.target.location + FACE_CAM * (DIST * math.cos(ELEV)) + Vector((0, 0, DIST * math.sin(ELEV)))
R.cam_views["front"] = R.target.location + Vector((0, -4.6, 0.75))
R.cam_views["side"] = R.target.location + Vector((4.6, 0, 0.75))
R.cam.location = R.cam_views["front34"]
sparkles(R, FACE_CAM)

print("RAY TIMES", [round(v, 2) for v in ray_times()])

R.out = os.path.abspath(R.out)            # a relative out_dir sends the video (not the stills) to the drive root
R.finish(stills=[-0.2, 0.13, 0.30, 0.50, 0.70, 0.83,
                 0.97, 1.13, 1.40, 1.73, 2.07, 2.40,
                 2.73, 3.07, 3.40, 3.60, 4.10, 4.43,
                 4.67, 4.80, 5.13, 5.33, 5.50, 5.83],
         still_size=420)
