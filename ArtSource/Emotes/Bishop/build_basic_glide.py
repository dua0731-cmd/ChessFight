# Bishop basic (free) emote "대각선 미끄러짐" - Blender preview (Docs/Project/EMOTE_SCRIPTS_BISHOP.md section 3.1).
#
# Free emote = the bishop's body and light on the floor only: no halo, no shadow picture, no props. Fingertips together
# with a small tilt and a side glance, a slide out to the front-right diagonal and back, the same to the front-left with
# the opposite tilt, then rubbing hands and two shoulder bobs while the rear diagonals light too: the X flashes once
# and goes out. Every lit cell is the same chess colour (the one he started on). The cells are flat squares on the
# floor (stand-ins for Unity effects): no ropes, no stakes, violet, within about one step of the skirt.
#
# Run: blender -b --factory-startup --python build_basic_glide.py -- <stills|video|blend> [out_dir] [views]

import math, os, sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bishop_common as bc
import bpy
from mathutils import Vector

NAME = "bishop_basic_glide"

# ---------------------------------------------------------------- timing (seconds of emote time)
TING = 0.70                      # 1: the fingertips tap together (where the bell would ring)
GO_R, AT_R, LEAVE_R, HOME_R = 1.14, 1.64, 1.90, 2.40     # 2: front-right and back
GO_L, AT_L, LEAVE_L, HOME_L = 2.64, 3.14, 3.40, 3.90     # 3: front-left and back
RUB_GO, RUB_STOP = 4.02, 5.30    # 4: rubbing hands
BOB1, BOB2 = 4.47, 4.89          #    two shoulder bobs (lowest points)
REAR_ON = 4.22                   #    the rear diagonals light
FLASH = BOB2 + 0.03              #    the whole X flashes with the second bob
FAR_OFF, OFF_STEP = 5.27, 0.09   #    farthest cells go out first
LENGTH = 5.85

STEP = 0.23                      # one chess cell; a glide ends one cell away on each axis (0.325 m from home)
TILT = 6.3                       # side tilt in degrees (bc.MAX_TILT = 7, glide lean included)
YAW = 22.0                       # he never stands square: this much to one side or the other

# ---------------------------------------------------------------- hands (out, fwd, up)
MEET = (0.081, 0.240, 0.600)     # ball radius 0.083: the two balls touch in front of the chest
TOUCH = 0.166                    # centre to centre distance of two touching balls


def track(t, pts):
    """Smooth piecewise curve through (time, value) points; flat before the first and after the last."""
    if t <= pts[0][0]:
        return pts[0][1]
    for (a, va), (b, vb) in zip(pts, pts[1:]):
        if t <= b:
            return bc.lerp(va, vb, bc.smooth((t - a) / (b - a)))
    return pts[-1][1]


def glide_right(t):
    """0 = home, 1 = one cell out. Starts with a tiny pull the other way (the beat before he does it)."""
    return track(t, [(GO_R - 0.16, 0.0), (GO_R, -0.07), (AT_R, 1.025), (AT_R + 0.12, 1.0), (LEAVE_R, 1.0),
                     (HOME_R, -0.025), (HOME_R + 0.10, 0.0)])


def glide_left(t):
    return track(t, [(GO_L - 0.14, 0.0), (GO_L, -0.07), (AT_L, 1.025), (AT_L + 0.12, 1.0), (LEAVE_L, 1.0),
                     (HOME_L, -0.025), (HOME_L + 0.10, 0.0)])


def make_body(plot):
    """plot = the Mixamo clip Plotting_RubHands: its chest lean gives the slow scheming hunch while he rubs."""
    rest = Vector(bc.HAND_REST)
    meet = Vector(MEET)

    def body(t):
        ur, ul = glide_right(t), glide_left(t)
        x = -STEP * ur + STEP * ul                 # +X is his left
        fwd = STEP * (ur + ul)

        yaw = track(t, [(0.05, 0.0), (0.50, YAW), (0.74, YAW), (0.90, 4.0), (0.99, 4.0),          # glance
                        (1.24, -YAW), (AT_R + 0.04, -YAW), (AT_R + 0.14, -5.0), (AT_R + 0.21, -5.0),
                        (LEAVE_R + 0.06, -YAW), (HOME_R, -YAW),
                        (2.68, YAW), (AT_L + 0.04, YAW), (AT_L + 0.14, 5.0), (AT_L + 0.21, 5.0),
                        (LEAVE_L + 0.06, YAW), (HOME_L, YAW),
                        (4.18, 14.0), (4.94, 14.0), (5.08, -12.0), (5.30, -12.0), (5.50, 8.0), (5.80, 0.0)])

        # tilt: one way for step 1, toward the glide for steps 2 and 3 (opposite to each other)
        side = track(t, [(0.12, 0.0), (0.56, 6.0), (GO_R - 0.04, 6.0), (GO_R + 0.36, -TILT), (HOME_R - 0.06, -TILT),
                         (GO_L - 0.02, -4.5), (GO_L + 0.38, TILT), (HOME_L - 0.10, TILT), (4.18, 0.0),
                         (4.34, -2.5), (4.94, -2.5), (5.10, 3.5), (5.36, 3.5), (5.72, 0.0)])
        side += 1.2 * bc.settle(t, HOME_R, 3.5, 9.0) - 1.2 * bc.settle(t, HOME_L, 3.5, 9.0)

        lean = (track(t, [(GO_R - 0.14, 0.0), (GO_R + 0.02, -2.0), (GO_R + 0.24, 2.8), (AT_R, 0.6),
                          (LEAVE_R, 0.0), (LEAVE_R + 0.22, -2.4), (HOME_R + 0.04, 0.0),
                          (GO_L, -2.0), (GO_L + 0.24, 2.8), (AT_L, 0.6),
                          (LEAVE_L, 0.0), (LEAVE_L + 0.22, -2.4), (HOME_L + 0.04, 0.0)]))
        # step 4: the hunch from the clip (its frames 6..75: straight -> bent over the hands -> half up)
        u = (t - 3.98) / (5.40 - 3.98)
        if 0.0 < u < 1.0:
            hunch = max(plot.lean(bc.span(6, 75, u))[0], 0.0) * 0.12
            lean += hunch * bc.ramp(t, 3.98, 4.14) * (1.0 - bc.ramp(t, 5.12, 5.40))

        total = math.hypot(side, lean)
        if total > bc.MAX_TILT:
            side, lean = side * bc.MAX_TILT / total, lean * bc.MAX_TILT / total

        # squash: a dip before each glide, and in step 4 the two silent-laugh bobs
        squash = track(t, [(0.0, 0.0), (0.10, 0.025), (0.40, -0.012), (0.66, 0.0), (TING + 0.05, 0.018), (0.90, 0.0),
                           (GO_R - 0.14, 0.0), (GO_R, 0.035), (GO_R + 0.25, -0.022), (AT_R, 0.022), (AT_R + 0.16, 0.0),
                           (GO_L - 0.14, 0.0), (GO_L, 0.035), (GO_L + 0.25, -0.022), (AT_L, 0.022), (AT_L + 0.16, 0.0),
                           (4.18, 0.0), (BOB1 - 0.15, -0.045), (BOB1, 0.095), (BOB1 + 0.17, -0.050),
                           (BOB2 - 0.14, -0.035), (BOB2, 0.095), (BOB2 + 0.17, -0.042), (5.24, 0.008), (5.36, 0.0)])

        # pivot on the edge of the foot he leans onto, so the hem does not dip into the floor
        pivot = (0.20 * max(-1.0, min(side / 2.5, 1.0)), 0.17 * max(-1.0, min(lean / 2.5, 1.0)))

        # hands: rest -> fingertips touching, held low in front of the chest for the whole emote
        hands = {}
        w_in = bc.ramp(t, 0.04, 0.42)
        w_out = bc.ramp(t, 5.36, 5.80)
        rub = bc.ramp(t, RUB_GO, RUB_GO + 0.16) * (1.0 - bc.ramp(t, RUB_STOP - 0.14, RUB_STOP))
        s_rub = math.sin(2 * math.pi * 3.2 * (t - RUB_GO))
        # one tap before the bell: apart, then together
        tap = 0.050 * bc.bump(t, 0.48, TING)
        shrug = max(-squash, 0.0) * 0.35 - max(squash, 0.0) * 0.12 if t > 4.2 else 0.0
        for s, sx in (("L", 1.0), ("R", -1.0)):
            m = meet.copy()
            m.x += tap
            # rubbing: the balls slide over each other (one up and forward, one down and back) and stay in contact
            d_up, d_fwd = 0.105 * s_rub * rub, 0.060 * s_rub * rub
            if rub > 0.0:
                m.x = bc.lerp(m.x, math.sqrt(max(TOUCH * TOUCH - d_up * d_up - d_fwd * d_fwd, 0.0)) / 2.0 - 0.002, rub)
                m.y += 0.012 * rub
                m.z += 0.022 * rub
            m.y += sx * d_fwd / 2.0
            m.z += sx * d_up / 2.0 + shrug
            h = rest.lerp(m, w_in)
            h += Vector((0.040, 0.030, 0.0)) * math.sin(math.pi * w_in)          # round the outside of the waist
            h = h.lerp(rest, w_out)
            h += Vector((0.040, 0.030, 0.0)) * math.sin(math.pi * w_out)
            hands[s] = tuple(h)

        k = bc.env(t, LENGTH, 0.10, 0.10)
        return bc.Body(x=x, fwd=fwd, yaw=yaw * k, tilt_side=side * k, tilt_fwd=lean * k, pivot=pivot,
                       squash=squash * k, hands=hands)

    return body


# ---------------------------------------------------------------- floor light
def glow_mat(name, color, strength):
    """Flat light: the colour comes from emission only, so the sun and the floor do not wash it out."""
    m = bc.mat(name, color, rough=1.0, emission=strength, alpha=0.99)
    b = bc.bsdf(m)
    b.inputs["Base Color"].default_value = (0, 0, 0, 1)
    b.inputs["Specular IOR Level"].default_value = 0.0
    return m


def square(name, size, border, material):
    """Flat axis-aligned square (border = 0) or square frame of that width."""
    h = size / 2.0
    out = [(-h, -h, 0), (h, -h, 0), (h, h, 0), (-h, h, 0)]
    if border <= 0:
        o = bc.mesh_from(name, out, [(0, 1, 2, 3)], material)
    else:
        i = h - border
        ins = [(-i, -i, 0), (i, -i, 0), (i, i, 0), (-i, i, 0)]
        faces = [(j, (j + 1) % 4, 4 + (j + 1) % 4, 4 + j) for j in range(4)]
        o = bc.mesh_from(name, out + ins, faces, material)
    o.visible_shadow = False
    return o


def light_cell(R, sx, sy, k, t_on, t_dim):
    """Chess cell k steps out on the diagonal (sx, sy) (+x = his left, -y = in front). All cells are the same board
    colour: they only touch corner to corner. On at t_on, softer from t_dim, flash with the X, out from the far end."""
    pos = Vector((sx * STEP * k, sy * STEP * k, 0.0))
    tag = "%d_%d_%d" % (sx + 1, sy + 1, k)
    fill_c, rim_c = (0.30, 0.035, 0.85), (0.62, 0.30, 1.0)
    white = 0.10, 0.85          # how far fill / rim go toward white in the flash: the fill stays violet on a light floor
    on, flash = R.f(t_on), R.f(FLASH)
    off = R.f(FAR_OFF + OFF_STEP * (3 - k))
    dim = min(max(R.f(t_dim), on + 6), flash - 8)
    for layer, (color, s, border, z) in enumerate(((fill_c, 1.00, 0.0, 0.006), (rim_c, 1.45, 0.022, 0.008))):
        m = glow_mat("Cell_%s_%d" % (tag, layer), color, s)
        o = square("Cell%s_%d" % (tag, layer), STEP, border, m)
        o.location = (pos.x, pos.y, z)
        bc.key_show(o, 1, False)
        bc.key_show(o, on, True)
        emit = bc.bsdf(m).inputs["Emission Color"]
        # frame, size, glow, alpha, whiten 0..1
        for frame, scale, glow, alpha, w in (
                (on, 0.35, s * 2.0, 1.0, 0.40), (on + 3, 1.12, s * 1.6, 1.0, 0.18), (on + 6, 1.0, s, 0.99, 0.0),
                (dim, 1.0, s, 0.99, 0.0), (dim + 6, 1.0, s * 0.72, 0.80, 0.0),
                (flash - 2, 1.0, s * 0.72, 0.80, 0.0), (flash + 1, 1.30, s * 1.55, 1.0, white[layer]),
                (flash + 5, 1.18, s * 1.35, 1.0, white[layer] * 0.6), (flash + 9, 1.0, s, 0.99, 0.0),
                (off, 1.0, s, 0.99, 0.0), (off + 3, 0.85, s * 0.6, 0.55, 0.0), (off + 7, 0.50, 0.0, 0.0, 0.0)):
            bc.key(o, frame, scale=(scale, scale, 1.0))
            bc.key_glow(m, frame, glow)
            bc.key_alpha(m, frame, alpha)
            emit.default_value = (*[bc.lerp(color[j], 1.0, w) for j in range(3)], 1.0)
            emit.keyframe_insert("default_value", frame=frame)
        bc.key_show(o, off + 8, False)


def floor_light(R):
    light_cell(R, 0, 0, 0, GO_R + 0.02, HOME_R)                    # the cell he started on
    for k in (1, 2, 3):
        light_cell(R, -1, -1, k, GO_R + 0.04 + 0.14 * (k - 1), HOME_R)      # front-right
        light_cell(R, 1, -1, k, GO_L + 0.04 + 0.14 * (k - 1), HOME_L)       # front-left
        for sx in (1, -1):
            light_cell(R, sx, 1, k, REAR_ON + 0.13 * (k - 1), FLASH)        # the two rear diagonals


# ---------------------------------------------------------------- numeric checks
def report(R):
    """Measured on the deformed mesh, every frame: floor penetration, drift, tilt, and the gap between the hands."""
    mesh = R.mesh
    groups = {s: mesh.vertex_groups["mixamorig:%sHand" % s].index for s in ("Left", "Right")}
    ids = {s: [v.index for v in mesh.data.vertices
               if any(g.group == gi and g.weight > 0.5 for g in v.groups)] for s, gi in groups.items()}
    min_z, drift, tilt, gaps = (9.0, 0), 0.0, 0.0, {}
    for frame in range(1, R.total + 1):
        bpy.context.scene.frame_set(frame)
        ev = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get())
        co = [ev.matrix_world @ v.co for v in ev.data.vertices]
        z = min(p.z for p in co)
        if z < min_z[0]:
            min_z = (z, frame)
        b = R.body_at(frame)
        drift = max(drift, math.hypot(b.x, b.fwd))
        tilt = max(tilt, math.hypot(b.tilt_side, b.tilt_fwd))
        a = [co[i] for i in ids["Left"]]
        c = [co[i] for i in ids["Right"]]
        ca, cc = sum(a, Vector()) / len(a), sum(c, Vector()) / len(c)
        ra = sum((p - ca).length for p in a) / len(a)
        rc_ = sum((p - cc).length for p in c) / len(c)
        gaps[frame] = (ca - cc).length - ra - rc_
    print("CHECK min_z %.3f (frame %d)  max_drift %.3f  max_tilt %.2f" % (min_z[0], min_z[1], drift, tilt))
    for label, t0, t1 in (("fingertips 0.45-0.46", 0.45, 0.46), ("tap open 0.59", 0.59, 0.60),
                          ("held 0.75-4.00", 0.75, 4.00), ("rubbing 4.15-5.15", 4.15, 5.15)):
        vals = [gaps[f] for f in range(R.f(t0), R.f(t1) + 1)]
        print("CHECK hand gap %-22s min %+.3f max %+.3f (0 = surfaces touch, minus = overlap)" % (label, min(vals),
                                                                                                 max(vals)))


# ---------------------------------------------------------------- build
R = bc.setup(NAME, floor_ring=False)      # no guide circle: this emote must not show any ring on the floor
plot = bc.Clip("Plotting_RubHands")
R.bake(make_body(plot), LENGTH)
floor_light(R)

# Near camera: almost in front and looking well down, so the two diagonals cross as an X and the rear ones are not
# hidden behind him (the shared front34 is nearly level and turned 28 degrees).
R.frame_stage(look_z=0.55, zoom=1.0)
AZ, ELEV, DIST = math.radians(9.0), math.radians(32.0), 4.15
FACE_CAM = Vector((-math.sin(AZ), -math.cos(AZ), 0.0))
R.cam_views["front34"] = R.target.location + FACE_CAM * (DIST * math.cos(ELEV)) + Vector((0, 0, DIST * math.sin(ELEV)))
R.cam.location = R.cam_views["front34"]

report(R)

R.finish(stills=[-0.2, 0.13, 0.30, 0.47, 0.59, 0.73,
                 0.93, 1.13, 1.37, 1.67, 1.80, 2.17,
                 2.43, 2.90, 3.17, 3.30, 3.67, 4.10,
                 4.27, 4.47, 4.67, 4.93, 5.37, 5.83],
         still_size=420)
