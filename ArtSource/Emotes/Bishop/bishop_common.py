# Shared helper for the five bishop emote previews (Docs/Project/EMOTE_SCRIPTS_BISHOP.md section 3).
#
# READ-ONLY for the per-emote sessions: build_<emote>.py imports this, it does not edit it. If something is missing,
# write it in your own build file.
#
#   import os, sys
#   sys.dont_write_bytecode = True
#   sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
#   import bishop_common as bc
#   R = bc.setup("bishop_basic_glide")          # scene + bishop + stage + cameras; parses "-- <mode> <out_dir>"
#   def body(t):                                 # t = seconds since the emote started, 0 <= t <= LENGTH
#       return bc.Body(fwd=..., x=..., yaw=..., tilt_side=..., squash=..., hands={"L": (out, fwd, up)})
#   R.bake(body, LENGTH)                         # keys the bishop every frame, idle LEAD before and TAIL after
#   ... build props, key them with bc.key(obj, R.f(t), ...) ...
#   R.finish(stills=[0.0, 0.4, ...])             # stills | video | blend
#
# Shared by the PAID emotes (so all four look alike): bc.Halo (gold / red / dark spiky ring above the head),
# bc.Shadow (the shadow on the floor that does its own thing: horns, spreading arms, grin, growing long),
# bc.chess_piece (the small figure he plots with).
#
# Mixamo pieces (ArtSource/Emotes/Bishop/Mixamo, then ../Queen, ../Knight, ../Pawn): the bishop is one rigid lump with
# LONG arms, so a clip gives the ARM acting and the BOUNCE / LEAN timing. bc.Clip("<file name without .fbx>") loads
# one; clip.hands(frame) returns hand targets mapped onto the bishop's arms, clip.bounce(frame) the hips' up/down in
# metres of THIS bishop, clip.lean(frame) the chest lean. See Mixamo/README.md for what each piece is.
#
# Run: blender -b --factory-startup --python build_<emote>.py -- <stills|video|blend> [out_dir] [views]
#
# Copied from ../Queen/queen_common.py (from ../Knight, from ../Rook) and changed for the bishop.
# The bishop (Assets/Art/PawnRushRig/Bishop_Rigged_PawnRush.fbx) stands at the origin, FACES -Y, +X is ITS LEFT, Z up.
# Measured (rest pose, metres): height 1.45. Round feet (outer x 0.25) 0 - 0.14; skirt rim radius 0.27 at 0.13 - 0.18,
# a cone that narrows to 0.10 at 0.56; a thin waist (0.07 - 0.11) 0.56 - 0.66; a flat collar disc radius 0.184 at
# 0.70; head = a teardrop from 0.76: radius 0.17 - 0.21 at 0.81 - 0.99, 0.15 at 1.14, 0.11 at 1.23, tip at 1.33; bead
# radius 0.058 at 1.33 - 1.45. Painted / separate eyes on the -Y side about z 0.89, small cheek discs about z 0.83.
# A deep groove runs down the BACK of the head.
# Arms: long tapered stubs that start inside the waist (out 0.08) with a ball hand (radius 0.083) centred 0.332 out,
# at 0.635 up. Rest arm = 0.25 from the pivot; reach 0.8x - 1.35x = 0.20 - 0.34.
# The whole body is rigid: every move is keyed on the Hips bone (location / rotation / scale) with the pivot on the
# floor, so the same keys play on both bishop rigs. Arms: Arm + Hand bones only.
# What the hands can do (arithmetic - CHECK IT IN YOUR STILLS): in front of the chest the two hands meet easily
# (both at about out 0.083, fwd 0.24, up 0.60). The lower face / chin is within reach (out 0.06, fwd 0.26, up 0.80,
# reach about 1.33). The eyes (0.89) and the top of the head are NOT reachable; a "raised hand" goes up AND out
# (about out 0.33, up 0.88).
# Use body_radius(z) / clear_body(hand) to keep hands out of the body.

import bpy, math, os, sys
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
BISHOP_FBX = os.path.join(REPO, "Assets", "Art", "PawnRushRig", "Bishop_Rigged_PawnRush.fbx")
BISHOP_ALBEDO = os.path.join(REPO, "Assets", "Art", "Pieces", "Bishop", "Bishop_Albedo.png")
P_ = "mixamorig:"

FPS = 30
LEAD = 15            # idle frames before the emote (0.5 s), as the other previews
TAIL = 15            # idle frames after

# ---- sizes shared by the five emotes (metres; the bishop is 1.45 tall)
HEIGHT = 1.447
SKIRT_R = 0.27       # skirt rim radius
BODY_R = 0.20        # skirt radius about 0.3 up
WAIST_R = 0.07       # thinnest: about 0.62 up
WAIST_Z = 0.62       # "waist height": devices on the floor stay BELOW this (or above the head)
HAND_Z = 0.635       # the hands' rest height
HAND_R = 0.083       # radius of a ball hand
COLLAR_Z = 0.70      # collar disc (radius 0.184)
CHIN_Z = 0.80        # lower face: the highest a hand can touch the head
FACE_Z = 0.89        # eyes (on the -Y side, head radius about 0.20 there)
FACE_R = 0.20
TIP_Z = 1.33         # point of the teardrop head
TOP_Z = 1.447        # top of the bead (where the lightning lands)
HALO_Z = 1.62        # rest height of the halo above the floor
FOOT_R = 0.15        # where the feet touch the floor, sideways
HALF_STEP = 0.35     # the drawn body never leaves the physical body by more than this (EMOTE_SCRIPTS section 1)
CELL = 0.24          # one chess cell of floor light; diagonal cells stay within about one step of the skirt
MAX_TILT = 7.0       # degrees. Tall and pointed: more than this looks like falling (BISHOP section 5). 11 only on purpose

# ---- colours shared by the five emotes (linear RGB)
IVORY = (0.90, 0.86, 0.76)
GOLD = (0.95, 0.70, 0.20)
HALO_GOLD = (1.0, 0.55, 0.03)
HALO_RED = (1.0, 0.07, 0.04)
HALO_DARK = (0.16, 0.0, 0.015)    # the fury's black-red spiky halo
PLUM = (0.20, 0.04, 0.30)        # cloth / book cover / table cloth
WOOD = (0.28, 0.14, 0.06)
WOOD_LIGHT = (0.62, 0.42, 0.20)
WOOD_DARK = (0.12, 0.06, 0.03)
PAPER = (0.92, 0.86, 0.70)
BRASS = (0.85, 0.55, 0.12)       # hand bells, keys, candle sticks
COIN = (1.0, 0.72, 0.10)
FLAME = (1.0, 0.45, 0.05)
STORM = (0.10, 0.10, 0.15)       # thunder cloud
BOLT = (1.0, 0.95, 0.55)
ZAP = (0.55, 0.80, 1.0)          # static / electricity
RAIN = (0.35, 0.55, 1.0)
# floor chess cells: violet. NOT the skill's rope colours and NOT the bishop silver #C2C9D3 (BISHOP section 2)
CELL_LIGHT = (0.55, 0.20, 1.0)
CELL_DARK = (0.22, 0.04, 0.45)
CHECK_WHITE = (0.85, 0.82, 0.90)  # the dance floor's white squares
CHECK_BLACK = (0.05, 0.03, 0.08)
SPARK = (1.0, 0.9, 0.5)
SWEAT = (0.55, 0.80, 1.0)
BLUSH = (1.0, 0.35, 0.40)
DUST = (0.72, 0.68, 0.60)
SHADOW = (0.015, 0.008, 0.03)    # the shadow that does its own thing

# radius of the body by height (rest pose), for keeping hands and props out of it
BODY_PROFILE = ((0.0, 0.25), (0.10, 0.25), (0.15, 0.275), (0.19, 0.243), (0.29, 0.207), (0.38, 0.171), (0.47, 0.135),
                (0.56, 0.10), (0.59, 0.105), (0.62, 0.07), (0.66, 0.095), (0.70, 0.184), (0.73, 0.15), (0.76, 0.115),
                (0.79, 0.13), (0.81, 0.162), (0.85, 0.189), (0.94, 0.208), (0.99, 0.20), (1.04, 0.187), (1.14, 0.151),
                (1.23, 0.11), (1.33, 0.025), (1.37, 0.054), (1.39, 0.058), (1.445, 0.01))


def body_radius(z):
    """Radius of the rest-pose bishop at height z (linear between the measured rings)."""
    p = BODY_PROFILE
    if z <= p[0][0]:
        return p[0][1]
    for (z0, r0), (z1, r1) in zip(p, p[1:]):
        if z <= z1:
            return r0 + (r1 - r0) * (z - z0) / (z1 - z0)
    return 0.0


def clear_body(hand, margin=HAND_R * 0.8):
    """Pushes a Body.hands target (out, fwd, up) horizontally away from the centre line until the ball hand is outside
    the body at that height. Returns the corrected tuple."""
    o, f, u = hand
    need = body_radius(u) + margin
    d = math.hypot(o, f)
    if d >= need:
        return (o, f, u)
    if d < 1e-6:
        return (need, 0.0, u)
    k = need / d
    return (o * k, f * k, u)


# ---------------------------------------------------------------- small maths
def smooth(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


def lerp(a, b, w):
    return a + (b - a) * w


def ramp(t, a, b):
    """0 before a, 1 after b, smooth between."""
    return smooth((t - a) / (b - a)) if b > a else (1.0 if t >= b else 0.0)


def bump(t, a, b):
    """0 -> 1 -> 0 between a and b (half sine)."""
    if t <= a or t >= b:
        return 0.0
    return math.sin((t - a) / (b - a) * math.pi)


def pulse(t, a, rise, fall):
    """0 until a, up to 1 in `rise`, back to 0 over `fall` (fast attack, slow release: a thud)."""
    if t <= a:
        return 0.0
    if t < a + rise:
        return smooth((t - a) / rise)
    return 1.0 - smooth((t - a - rise) / fall)


def settle(t, a, freq=5.0, damp=9.0):
    """Damped wobble starting at time a: 0 before, then exp(-damp*dt) * sin(2*pi*freq*dt). Multiply by an amplitude
    for the "overshoot and settle" after a hard stop."""
    if t <= a:
        return 0.0
    dt = t - a
    return math.exp(-damp * dt) * math.sin(2 * math.pi * freq * dt)


def hop(t, a, b, height):
    """Parabola: leaves the floor at a, lands at b, peaks at `height`."""
    if t <= a or t >= b:
        return 0.0
    u = (t - a) / (b - a)
    return height * 4 * u * (1 - u)


def slide(t, a, b):
    """0 -> 1 from a to b that starts gently, keeps speeding up into the stop and halts DEAD (a chess piece pushed
    across the board). Pair it with settle() at b for the leftover rock of the body."""
    if t <= a:
        return 0.0
    if t >= b:
        return 1.0
    u = (t - a) / (b - a)
    return u * u * (1.6 - 0.6 * u)


class Body:
    """Whole-bishop state for one frame. Distances in metres, angles in degrees.
    x: toward the bishop's left (+X). fwd: toward where it faces (-Y). up: off the floor.
    yaw: turn about its own axis (positive = counter-clockwise seen from above).
    tilt_fwd > 0 leans toward its face, tilt_side > 0 leans toward its left; the tilt pivots on the floor at `pivot`
    = (left, fwd) in bishop-local floor metres, default the centre under the bishop.
    squash > 0: shorter and wider (volume roughly kept), < 0: taller and thinner. Always about the floor.
    hands: {"L": (out, fwd, up), "R": (...)} = centre of the ball hand in bishop-local metres, `out` measured away from
    the centre line on that hand's own side. Missing = rest (about (0.332, -0.013, 0.635)). The arm pivots at SHOULDER
    (out 0.08, up 0.635) and the ball hand rests 0.25 from it; reach between 0.8x and 1.35x of that is fine, beyond it
    the arm gets fat or leaves a gap.
    """
    __slots__ = ("x", "fwd", "up", "yaw", "tilt_fwd", "tilt_side", "pivot", "squash", "hands")

    def __init__(self, x=0.0, fwd=0.0, up=0.0, yaw=0.0, tilt_fwd=0.0, tilt_side=0.0, pivot=(0.0, 0.0), squash=0.0,
                 hands=None):
        self.x, self.fwd, self.up, self.yaw = x, fwd, up, yaw
        self.tilt_fwd, self.tilt_side, self.pivot, self.squash = tilt_fwd, tilt_side, pivot, squash
        self.hands = hands or {}

    def matrix(self):
        """World matrix that carries the rest-pose bishop to this state (use it to attach props to the body:
        prop.matrix_world = body.matrix() @ rest_matrix)."""
        px, pf = self.pivot
        piv = Vector((px, -pf, 0.0))
        tilt = (Matrix.Rotation(math.radians(self.tilt_side), 4, 'Y')
                @ Matrix.Rotation(math.radians(self.tilt_fwd), 4, 'X'))
        s = self.squash
        scale = Matrix.Diagonal((1 + s * 0.5, 1 + s * 0.5, 1 - s, 1.0))
        return (Matrix.Translation((self.x, -self.fwd, self.up)) @ Matrix.Rotation(math.radians(self.yaw), 4, 'Z')
                @ Matrix.Translation(piv) @ tilt @ Matrix.Translation(-piv) @ scale)


def mix(a, b, w):
    """Blend of two Body states (for crossfades and the settle back to rest)."""
    out = Body(lerp(a.x, b.x, w), lerp(a.fwd, b.fwd, w), lerp(a.up, b.up, w), lerp(a.yaw, b.yaw, w),
               lerp(a.tilt_fwd, b.tilt_fwd, w), lerp(a.tilt_side, b.tilt_side, w),
               (lerp(a.pivot[0], b.pivot[0], w), lerp(a.pivot[1], b.pivot[1], w)), lerp(a.squash, b.squash, w))
    for s in ("L", "R"):
        ha, hb = a.hands.get(s), b.hands.get(s)
        if ha is None and hb is None:
            continue
        ha = Vector(ha if ha is not None else HAND_REST)
        hb = Vector(hb if hb is not None else HAND_REST)
        out.hands[s] = tuple(ha.lerp(hb, w))
    return out


HAND_REST = (0.332, -0.013, 0.635)     # (out, fwd, up) of the ball hand at rest; refined in setup()
SHOULDER = (0.080, -0.013, 0.635)      # arm pivot (where the stub leaves the waist), same convention


# ---------------------------------------------------------------- materials and props
def set_interp(kind):
    """Interpolation of the keys inserted from now on: 'BEZIER' (default), 'LINEAR', 'CONSTANT'."""
    bpy.context.preferences.edit.keyframe_new_interpolation_type = kind


def mat(name, color, rough=0.8, emission=0.0, alpha=1.0, metallic=0.0):
    """Principled material. emission > 0 glows in `color`. alpha < 1 is see-through."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*color[:3], 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metallic
    if emission > 0:
        b.inputs["Emission Color"].default_value = (*color[:3], 1)
        b.inputs["Emission Strength"].default_value = emission
    b.inputs["Alpha"].default_value = alpha
    if alpha < 1.0:
        try:
            m.surface_render_method = 'BLENDED'
        except (AttributeError, TypeError):
            pass
    return m


def bsdf(m):
    return next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")


def key_glow(m, frame, strength):
    """Keys a material's emission strength (materials are shared: one material per thing that fades on its own)."""
    i = bsdf(m).inputs["Emission Strength"]
    i.default_value = strength
    i.keyframe_insert("default_value", frame=frame)


def key_alpha(m, frame, alpha):
    """Keys a material's alpha (create it with alpha < 1 so it renders blended)."""
    i = bsdf(m).inputs["Alpha"]
    i.default_value = alpha
    i.keyframe_insert("default_value", frame=frame)


def _finish_obj(o, name, material, smooth_shade=False):
    o.name = name
    if material:
        o.data.materials.append(material)
    if smooth_shade:
        for p in o.data.polygons:
            p.use_smooth = True
    return o


def box(name, size, loc=(0, 0, 0), material=None):
    """Box with full sizes (x, y, z), origin at its centre."""
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc)
    o = bpy.context.active_object
    o.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return _finish_obj(o, name, material)


def cyl(name, radius, depth, loc=(0, 0, 0), material=None, verts=20, cone_top=None):
    """Upright cylinder (or a cone / frustum when cone_top is the top radius), origin at its centre."""
    if cone_top is None:
        bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth, location=loc)
    else:
        bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=radius, radius2=cone_top, depth=depth, location=loc)
    return _finish_obj(bpy.context.active_object, name, material, True)


def ball(name, radius, loc=(0, 0, 0), material=None):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=10, radius=radius, location=loc)
    return _finish_obj(bpy.context.active_object, name, material, True)


def ring(name, major, minor, loc=(0, 0, 0), material=None):
    """Flat torus lying on the floor plane (dust ring, smoke ring)."""
    bpy.ops.mesh.primitive_torus_add(major_radius=major, minor_radius=minor, major_segments=32, minor_segments=8,
                                     location=loc)
    return _finish_obj(bpy.context.active_object, name, material, True)


def tile(name, size=CELL, loc=(0, 0, 0.004), material=None):
    """Flat square just above the floor (one chess cell of light). Scale or glow it with keys."""
    bpy.ops.mesh.primitive_plane_add(size=size * 0.94, location=loc)
    return _finish_obj(bpy.context.active_object, name, material)


def mesh_from(name, verts, faces, material=None):
    """Mesh from raw vertex / face lists (flags, cracks, odd shapes)."""
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], [tuple(f) for f in faces])
    me.update()
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    if material:
        me.materials.append(material)
    return o


def key(obj, frame, loc=None, rot=None, scale=None):
    """Sets and keys an object's location / rotation_euler (radians) / scale at a frame. scale may be one number."""
    if loc is not None:
        obj.location = loc
        obj.keyframe_insert("location", frame=frame)
    if rot is not None:
        obj.rotation_euler = rot
        obj.keyframe_insert("rotation_euler", frame=frame)
    if scale is not None:
        obj.scale = (scale,) * 3 if isinstance(scale, (int, float)) else scale
        obj.keyframe_insert("scale", frame=frame)


def key_matrix(obj, frame, m):
    """Keys an object's whole world matrix (for props riding on the body: m = body.matrix() @ rest_matrix)."""
    loc, rot, scl = m.decompose()
    obj.rotation_mode = 'QUATERNION'
    obj.location, obj.rotation_quaternion, obj.scale = loc, rot, scl
    for p in ("location", "rotation_quaternion", "scale"):
        obj.keyframe_insert(p, frame=frame)


def key_show(obj, frame, visible):
    """Keys whether an object is drawn (use CONSTANT-like pairs: call at the frame it changes)."""
    obj.hide_render = not visible
    obj.hide_viewport = not visible
    obj.keyframe_insert("hide_render", frame=frame)
    obj.keyframe_insert("hide_viewport", frame=frame)


def animate(obj, f0, f1, fn):
    """Calls fn(frame) -> dict(loc=, rot=, scale=) for every frame f0..f1 and keys it (procedural motion: debris,
    shells, sparks). Return None from fn to skip a frame."""
    for f in range(int(f0), int(f1) + 1):
        d = fn(f)
        if d:
            key(obj, f, d.get("loc"), d.get("rot"), d.get("scale"))


# ---------------------------------------------------------------- shared props of the paid emotes
def head_pos(body, z=TOP_Z):
    """World position of the point `z` metres up the bishop's axis for a Body state (tilt, squash and slide included)."""
    return body.matrix() @ Vector((0, 0, z))


def prism(name, pts, depth=0.004, material=None):
    """Flat shape from a 2D outline [(x, y), ...] in the XY plane (counter-clockwise), `depth` thick."""
    n = len(pts)
    verts = [(x, y, 0.0) for x, y in pts] + [(x, y, depth) for x, y in pts]
    faces = [tuple(range(n - 1, -1, -1)), tuple(range(n, 2 * n))]
    faces += [(i, (i + 1) % n, (i + 1) % n + n, i + n) for i in range(n)]
    return mesh_from(name, verts, faces, material)


def join(objs, name):
    """Joins several mesh objects into the first one."""
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    objs[0].name = name
    return objs[0]


class Halo:
    """The cartoon halo (the ONLY religious colour allowed, BISHOP section 2): a level ring above the head that follows
    the head's position but never its tilt. Three looks: "gold" (behaving), "red" (scheming, jittering),
    "dark" (the fury: black-red with thorns). Make a second Halo for the dance's double ring.
    key(frame, body, style, ...) once per frame (or per change) with the Body of that frame (R.body_at(frame))."""

    def __init__(self, name="Halo", radius=0.17, thickness=0.028):
        self.radius = radius
        self.objs = {}
        for style, col, glow in (("gold", HALO_GOLD, 0.8), ("red", HALO_RED, 1.0), ("dark", HALO_DARK, 0.45)):
            m = mat(name + "_" + style, col, 0.4, emission=glow)
            ring_o = ring(name + "_" + style, radius, thickness, (0, 0, HALO_Z), m)
            if style == "dark":
                spikes = []
                for i in range(10):
                    a = i / 10.0 * math.tau
                    d = Vector((math.cos(a), math.sin(a), 0))
                    bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.026, radius2=0.0, depth=0.09,
                                                    location=Vector((0, 0, HALO_Z)) + d * (radius + 0.05))
                    sp = bpy.context.active_object
                    sp.rotation_mode = 'QUATERNION'
                    sp.rotation_quaternion = Vector((0, 0, 1)).rotation_difference((d + Vector((0, 0, 0.35))).normalized())
                    sp.data.materials.append(m)
                    spikes.append(sp)
                ring_o = join([ring_o] + spikes, name + "_dark")
            ring_o.visible_shadow = False
            self.objs[style] = (ring_o, m, glow)
            for f in (1,):
                key_show(ring_o, f, False)

    def key(self, frame, body, style="gold", scale=1.0, glow=1.0, spin=0.0, z=None, jitter=0.0, lean=(0.0, 0.0),
            offset=(0.0, 0.0)):
        """style: "gold" | "red" | "dark" | None (off). spin: degrees about its axis. z: height (default HALO_Z, moved
        with the body's up / squash). jitter: metres of electric shaking (use 0.012 for the red one).
        lean: (fwd, side) degrees for a crooked halo. offset: (left, fwd) metres for a halo that sits askew."""
        top = head_pos(body)
        base_z = HALO_Z + (top.z - TOP_Z) if z is None else z
        jx = jitter * math.sin(frame * 2.9) + jitter * 0.6 * math.sin(frame * 7.1)
        jy = jitter * math.cos(frame * 3.7)
        loc = Vector((top.x + offset[0] + jx, top.y - offset[1] + jy, base_z + jitter * 0.5 * math.sin(frame * 5.3)))
        for name, (o, m, base_glow) in self.objs.items():
            on = name == style and scale > 0.001
            key_show(o, frame, on)
            if not on:
                continue
            # the ring mesh has its origin at its centre
            o.location = loc
            o.rotation_mode = 'XYZ'
            o.rotation_euler = (math.radians(lean[0]), math.radians(lean[1]), math.radians(spin))
            o.scale = (scale,) * 3
            for p in ("location", "rotation_euler", "scale"):
                o.keyframe_insert(p, frame=frame)
            key_glow(m, frame, base_glow * glow)


class Shadow:
    """The bishop's own shadow that "does its own thing": a dark flat silhouette lying on the floor from its feet,
    pointing toward `angle` (degrees, 0 = toward the bishop's left (+X), 90 = behind it (+Y)). Parts: body, two horns,
    two arms (spread = alone, gleeful), eyes + grin (pale cut-outs). The real sun shadow of the bishop is switched off
    while a Shadow exists, so there are never two (Unity has to solve the same thing).
    key(frame, ...) whenever it changes (call it for every frame if it moves)."""

    def __init__(self, R, name="EmoteShadow", angle=28.0, length=1.0, z=0.007):
        self.R, self.angle, self.length, self.z = R, angle, length, z
        dark = mat(name + "_dark", SHADOW, 1.0, alpha=0.86)
        pale = mat(name + "_pale", (0.75, 0.55, 1.0), 1.0, emission=1.4)
        self.dark, self.pale = dark, pale
        # silhouette: +Y = away from the feet, X = sideways. Built from the body profile, a bit wider to read.
        side = [(body_radius(h) * 1.05, h) for h in (0.02, 0.15, 0.29, 0.47, 0.62, 0.70, 0.76, 0.85, 0.94, 1.04,
                                                    1.14, 1.23, 1.31)]
        outline = [(x, y) for x, y in side] + [(0.03, 1.34), (0.06, 1.39), (0.03, 1.45), (-0.03, 1.45), (-0.06, 1.39),
                                               (-0.03, 1.34)] + [(-x, y) for x, y in reversed(side)]
        self.body = prism(name + "_body", outline, 0.002, dark)
        self.horns = []
        for sx in (1, -1):
            pts = [(0.0, -0.05), (0.13, 0.03), (0.22, 0.16), (0.24, 0.27), (0.15, 0.17), (0.05, 0.10), (-0.04, 0.07)]
            pts = [(sx * x, y) for x, y in pts]
            if sx < 0:
                pts.reverse()
            h = prism(name + "_horn", pts, 0.002, dark)
            self.horns.append((h, sx))
        self.arms = []
        for sx in (1, -1):
            pts = [(0.0, -0.035), (0.34, -0.02), (0.36, -0.075), (0.47, -0.055), (0.49, 0.03), (0.40, 0.09),
                   (0.33, 0.04), (0.0, 0.035)]
            pts = [(sx * x, y) for x, y in pts]
            if sx < 0:
                pts.reverse()
            a = prism(name + "_arm", pts, 0.002, dark)
            self.arms.append((a, sx))
        self.face = []
        for sx in (1, -1):
            eye = [(0.03, 0.01), (0.12, 0.05), (0.11, 0.02), (0.05, -0.015)]
            eye = [(sx * x, y) for x, y in eye]
            if sx < 0:
                eye.reverse()
            self.face.append((prism(name + "_eye", eye, 0.002, pale), 1.00))
        grin = [(-0.12, 0.03), (-0.06, -0.02), (0.0, -0.035), (0.06, -0.02), (0.12, 0.03), (0.05, 0.005), (0.0, -0.002),
                (-0.05, 0.005)]
        self.face.append((prism(name + "_grin", grin, 0.002, pale), 0.90))
        self.parts = [self.body] + [h for h, _ in self.horns] + [a for a, _ in self.arms] + [o for o, _ in self.face]
        for o in self.parts:
            o.visible_shadow = False
            key_show(o, 1, False)
        R.mesh.visible_shadow = False

    def key(self, frame, show=True, horns=0.0, horn_l=None, horn_r=None, arms=0.0, grin=0.0, length=None, width=1.0,
            bob=0.0, angle=None, at=None, sway=0.0):
        """horns 0..1 (horn_l / horn_r override one side: the late horn at the end of the taunt). arms 0..1: raised and
        spread. grin 0..1. length: stretch (1 = body length, 1.5 = grown). width: sideways. bob: -1..1 shoulder-shaking
        laugh. sway: degrees the whole shadow swings. at: (x, y) world position of the feet (default: under the body)."""
        L = self.length if length is None else length
        b = self.R.body_at(frame)
        x, y = (b.x, -b.fwd) if at is None else at
        ang = math.radians((self.angle if angle is None else angle) + sway)
        root = Matrix.Translation((x, y, self.z)) @ Matrix.Rotation(ang - math.pi / 2, 4, 'Z')
        Lb = L * (1.0 + 0.05 * bob)
        wb = width * (1.0 - 0.04 * bob)

        def put(o, local, rot=0.0, scale=(1, 1, 1), lift=0.0, on=True):
            key_show(o, frame, show and on)
            m = root @ Matrix.Translation((local[0], local[1], lift)) @ Matrix.Rotation(rot, 4, 'Z') \
                @ Matrix.Diagonal((*scale, 1.0))
            key_matrix(o, frame, m)

        put(self.body, (0, 0), scale=(wb, Lb, 1))
        for h, sx in self.horns:
            v = horns
            if sx > 0 and horn_l is not None:
                v = horn_l
            if sx < 0 and horn_r is not None:
                v = horn_r
            k = max(v, 0.001) * 1.15
            put(h, (sx * 0.075 * wb, 1.20 * Lb), scale=(k * wb, k * Lb, 1), lift=0.001, on=v > 0.02)
        for a, sx in self.arms:
            raise_ = math.radians(-35 + 80 * arms) + math.radians(7) * bob
            put(a, (sx * 0.08 * wb, 0.66 * Lb), rot=sx * raise_, scale=(max(arms, 0.001) * wb, Lb, 1), lift=0.0005,
                on=arms > 0.02)
        for o, hy in self.face:
            g = max(grin, 0.001)
            put(o, (0, (hy + 0.012 * bob) * Lb), scale=(g * wb * 1.1, g * Lb * 1.1, 1), lift=0.003, on=grin > 0.02)

    def hide(self, frame):
        for o in self.parts:
            key_show(o, frame, False)


def chess_piece(name, height=0.20, color=WOOD_LIGHT):
    """The small figure the bishop plots with (a little pawn). Origin at its base."""
    m = mat(name, color, 0.5)
    h = height
    parts = [cyl(name + "_base", h * 0.26, h * 0.12, (0, 0, h * 0.06), m),
             cyl(name + "_neck", h * 0.19, h * 0.46, (0, 0, h * 0.35), m, cone_top=h * 0.08),
             cyl(name + "_collar", h * 0.17, h * 0.06, (0, 0, h * 0.60), m),
             ball(name + "_head", h * 0.19, (0, 0, h * 0.80), m)]
    o = join(parts, name)
    bpy.context.scene.cursor.location = (0, 0, 0)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    return o


# ---------------------------------------------------------------- Mixamo pieces
MIXAMO_DIRS = (os.path.join(HERE, "Mixamo"), os.path.join(HERE, "..", "Queen", "Mixamo"),
               os.path.join(HERE, "..", "Knight", "Mixamo"), os.path.join(HERE, "..", "Pawn", "Mixamo"))
HUMAN_HEIGHT = 1.80      # the Mixamo default character, for scaling the bounce


class Clip:
    """One Mixamo piece, sampled once at import (every source frame) and then read without touching the scene.
    name: file name without .fbx, looked up in Bishop/Mixamo, Queen, Knight, Pawn. The clip character faces -Y like the
    bishop, +X is its left.

    clip.frames            number of source frames (1-based like Mixamo's player: frame 1 .. frames)
    clip.hands(f)          {"L": (out, fwd, up), "R": (...)} for Body.hands: the clip's shoulder->hand DIRECTION put on
                           the bishop's shoulder, the clip's arm STRETCH (bent .. straight) mapped to `reach`
                           (multiples of the bishop's rest arm), and pushed out of the body (out >= min_out).
    clip.bounce(f)         hips up/down vs the clip's first frame, scaled to the bishop (metres)
    clip.lean(f)           (fwd, side) lean of the clip's chest in degrees, positive = toward its face / its left
    f may be fractional (linear between source frames). Clamp-free: f outside 1..frames holds the end frame.
    Use span(f0, f1, u) to walk a frame range with 0 <= u <= 1."""

    def __init__(self, name):
        path = next((os.path.join(d, name + ".fbx") for d in MIXAMO_DIRS
                     if os.path.exists(os.path.join(d, name + ".fbx"))), None)
        if path is None:
            raise FileNotFoundError(name + ".fbx not in " + " / ".join(MIXAMO_DIRS))
        scene = bpy.context.scene
        keep = scene.frame_current, scene.frame_start, scene.frame_end
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=path)
        new = [o for o in bpy.data.objects if o not in before]
        arm = next(o for o in new if o.type == 'ARMATURE')
        arm.name = "clip_" + name
        for o in new:
            o.hide_render = True
        act = arm.animation_data.action
        f0, f1 = int(act.frame_range[0]), int(act.frame_range[1])
        self.name, self.frames, self._first = name, f1 - f0 + 1, f0
        pb = arm.pose.bones
        mw = arm.matrix_world

        def wp(n, tail=False):
            b = pb[P_ + n]
            return mw @ (b.tail if tail else b.head)
        self._s = []
        for f in range(f0, f1 + 1):
            scene.frame_set(f)
            d = {"hips": wp("Hips").copy(), "chest": wp("Spine2", True).copy() - wp("Hips")}
            for s, side in (("L", "Left"), ("R", "Right")):
                d[s] = (wp(side + "Arm").copy(), wp(side + "ForeArm").copy(), wp(side + "Hand").copy())
            self._s.append(d)
        # arm length straight = upper + fore
        sh, el, ha = self._s[0]["L"]
        self._arm_len = (el - sh).length + (ha - el).length
        self._hips0 = self._s[0]["hips"].copy()
        for o in new:                       # hidden only now: a viewport-hidden armature is not evaluated
            o.hide_viewport = True
        scene.frame_start, scene.frame_end = keep[1], keep[2]
        scene.frame_set(keep[0])

    def _at(self, f):
        i = min(max(f - 1.0, 0.0), self.frames - 1.0)
        a = int(math.floor(i))
        b = min(a + 1, self.frames - 1)
        return self._s[a], self._s[b], i - a

    def bounce(self, f):
        a, b, w = self._at(f)
        z = lerp(a["hips"].z, b["hips"].z, w) - self._hips0.z
        return z * HEIGHT / HUMAN_HEIGHT

    def lean(self, f):
        a, b, w = self._at(f)
        c = a["chest"].lerp(b["chest"], w)
        return (math.degrees(math.atan2(-c.y, c.z)), math.degrees(math.atan2(c.x, c.z)))

    def hands(self, f, reach=(0.8, 1.3), min_out=0.083, sides=("L", "R")):
        a, b, w = self._at(f)
        out = {}
        S = Vector((SHOULDER[0], -SHOULDER[1], SHOULDER[2]))       # left shoulder, world
        rest_len = (Vector((HAND_REST[0], -HAND_REST[1], HAND_REST[2])) - S).length
        for s in sides:
            sh = a[s][0].lerp(b[s][0], w)
            ha = a[s][2].lerp(b[s][2], w)
            v = ha - sh
            stretch = min(max(v.length / self._arm_len, 0.0), 1.0)    # 0.55 ~ elbow bent hard, 1 = straight
            u = smooth((stretch - 0.55) / 0.45)
            d = v.normalized() if v.length > 1e-6 else Vector((0, 0, -1))
            sx = 1.0 if s == "L" else -1.0
            p = S * Vector((sx, 1, 1)) + d * rest_len * lerp(reach[0], reach[1], u)
            o = max(sx * p.x, min_out)
            out[s] = (o, -p.y, p.z)
        return out


def span(f0, f1, u):
    """Source frame at fraction u (0..1, clamped) of the range f0..f1 - to stretch or squeeze a clip into the script."""
    return lerp(f0, f1, min(max(u, 0.0), 1.0))


# ---------------------------------------------------------------- the stage
class Stage:
    def __init__(self, name, mode, out, views):
        self.name, self.mode, self.out, self.views = name, mode, out, views
        self.scene = bpy.context.scene
        self.bishop = None          # armature
        self.mesh = None          # the bishop's mesh object
        self.material = None      # the bishop's material
        self.length_f = 0
        self.total = LEAD + TAIL
        self.e0 = LEAD + 1        # first emote frame
        self._tint = None
        self.bodies = {}          # frame -> Body actually keyed (after bake)

    # -- time
    def f(self, t):
        """Frame number of emote time t (seconds). t = 0 is the first emote frame."""
        return self.e0 + int(round(t * FPS))

    def t(self, frame):
        return (frame - self.e0) / float(FPS)

    # -- bishop
    def bake(self, body_fn, length_s):
        """Keys the bishop on every frame. body_fn(t) -> Body for 0 <= t <= length_s; rest pose outside.
        body_fn must start from and return to the rest pose by itself (see env())."""
        self.length_f = int(round(length_s * FPS))
        self.total = LEAD + self.length_f + TAIL
        self.scene.frame_start, self.scene.frame_end = 1, self.total
        rest = Body()
        for frame in range(1, self.total + 1):
            tt = self.t(frame)
            b = body_fn(tt) if 0.0 <= tt <= length_s else rest
            self.bodies[frame] = b
            self._apply(b, frame)

    def body_at(self, frame):
        """The Body keyed at a frame (rest if outside) - for props that ride on the bishop."""
        return self.bodies.get(int(frame), Body())

    def _apply(self, b, frame):
        arm = self.bishop
        A = arm.matrix_world
        Ai = A.inverted()
        T = b.matrix()
        hips = arm.pose.bones[P_ + "Hips"]
        B = arm.data.bones[P_ + "Hips"].matrix_local
        self._key_bone(hips, B.inverted() @ Ai @ T @ A @ B, frame, True, True)
        for s, sx, side in (("L", 1.0, "Left"), ("R", -1.0, "Right")):
            h = b.hands.get(s)
            rest = Vector((sx * HAND_REST[0], -HAND_REST[1], HAND_REST[2]))
            S = Vector((sx * SHOULDER[0], -SHOULDER[1], SHOULDER[2]))
            tgt = rest if h is None else Vector((sx * h[0], -h[1], h[2]))
            d0, d1 = rest - S, tgt - S
            if d1.length < 1e-5:
                d1 = d0.copy()
            Rq = d0.rotation_difference(d1)
            reach = d1.length / d0.length
            k = min(max(reach, 0.8), 1.35)
            X = Matrix.Translation(S) @ Rq.to_matrix().to_4x4() @ Matrix.Scale(k, 4) @ Matrix.Translation(-S)
            Xh = Matrix.Translation(tgt) @ Rq.to_matrix().to_4x4() @ Matrix.Translation(-rest)
            ab = arm.data.bones[P_ + side + "Arm"].matrix_local
            hb = arm.data.bones[P_ + side + "Hand"].matrix_local
            Xa, Xha = Ai @ X @ A, Ai @ Xh @ A
            self._key_bone(arm.pose.bones[P_ + side + "Arm"], ab.inverted() @ Xa @ ab, frame, True, True)
            self._key_bone(arm.pose.bones[P_ + side + "Hand"], hb.inverted() @ Xa.inverted() @ Xha @ hb, frame, True,
                           True)

    @staticmethod
    def _key_bone(pb, basis, frame, with_loc, with_scale):
        loc, rot, scl = basis.decompose()
        pb.rotation_mode = 'QUATERNION'
        pb.rotation_quaternion = rot
        pb.keyframe_insert("rotation_quaternion", frame=frame)
        if with_loc:
            pb.location = loc
            pb.keyframe_insert("location", frame=frame)
        if with_scale:
            pb.scale = scl
            pb.keyframe_insert("scale", frame=frame)

    def key_bishop_visible(self, frame, visible):
        """Shows / hides the whole bishop (for a body swap)."""
        key_show(self.mesh, frame, visible)

    def key_tint(self, frame, color, amount):
        """Tints the bishop's surface toward `color` by `amount` 0..1 (red anger glow, soot). Key 0 before and after."""
        if self._tint is None:
            nt = self.material.node_tree
            b = bsdf(self.material)
            mixn = nt.nodes.new("ShaderNodeMix")
            mixn.data_type = 'RGBA'
            mixn.inputs[0].default_value = 0.0
            sock = b.inputs["Base Color"]
            if sock.is_linked:
                nt.links.new(sock.links[0].from_socket, mixn.inputs[6])
            else:
                mixn.inputs[6].default_value = sock.default_value
            nt.links.new(mixn.outputs[2], sock)
            self._tint = mixn
        self._tint.inputs[7].default_value = (*color[:3], 1)
        self._tint.inputs[7].keyframe_insert("default_value", frame=frame)
        self._tint.inputs[0].default_value = amount
        self._tint.inputs[0].keyframe_insert("default_value", frame=frame)

    # -- camera
    def frame_stage(self, look_z=None, zoom=1.0):
        """Re-aims the cameras. look_z = height the cameras look at (default 0.55 x bishop height; raise it when
        things happen above the head), zoom > 1 pulls every camera back by that factor."""
        H = HEIGHT
        c = Vector((0, 0, H * 0.57 if look_z is None else look_z))
        self.target.location = c
        self.cam_views = {
            "front34": c + Vector((-H * 1.4, -H * 2.6, H * 0.75)) * zoom,
            "front": c + Vector((0, -H * 3.0, H * 0.3)) * zoom,
            "side": c + Vector((H * 3.0, 0, H * 0.25)) * zoom,
            "far": c + Vector((-H * 5.0, -H * 10.0, H * 4.5)) * zoom,     # about the game camera's distance
        }
        self.cam.location = self.cam_views["front34"]

    # -- output
    def finish(self, stills=(), still_views=("front34", "far"), still_size=360, sheet=True):
        """Saves <name>.blend, then by mode: stills -> PNGs at the given emote times (seconds; negative = before the
        emote) under <out>/<name>_stills/<view>/ plus one contact sheet per view; video -> MP4 per view (default
        front34 and far); blend -> nothing more."""
        scene = self.scene
        # Blender's FBX importer overwrites scene.render.fps with the file's rate (the rig carries 24, Mixamo clips
        # their own): set it back HERE, after every import, or the video plays 25 % slow.
        scene.render.fps = FPS
        scene.render.fps_base = 1.0
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(self.out, self.name + ".blend"))
        if self.mode == "stills":
            scene.render.resolution_x = scene.render.resolution_y = still_size
            for view in still_views:
                paths = []
                self.cam.location = self.cam_views[view]
                for t in stills:
                    scene.frame_set(self.f(t))
                    p = os.path.join(self.out, self.name + "_stills", view, "t%05.2f.png" % t)
                    scene.render.filepath = p
                    bpy.ops.render.render(write_still=True)
                    paths.append(p)
                if sheet and paths:
                    contact_sheet(paths, os.path.join(self.out, self.name + "_stills", "sheet_%s.png" % view))
        elif self.mode == "video":
            ims = scene.render.image_settings
            try:
                ims.media_type = 'VIDEO'
            except (AttributeError, TypeError):
                pass
            ims.file_format = 'FFMPEG'
            scene.render.ffmpeg.format = 'MPEG4'
            scene.render.ffmpeg.codec = 'H264'
            scene.render.ffmpeg.constant_rate_factor = 'HIGH'
            for view in self.views or ["front34", "far"]:
                self.cam.location = self.cam_views[view]
                scene.render.filepath = os.path.join(self.out, self.name + "_%s_" % view)
                bpy.ops.render.render(animation=True)
        print("DONE", self.mode, self.out, "frames", self.total, "emote_s", self.length_f / float(FPS))


def contact_sheet(paths, out_path, cols=6):
    """Pastes equally sized PNGs into one grid image (to look at many stills at once)."""
    import numpy as np
    imgs = []
    for p in paths:
        im = bpy.data.images.load(p)
        w, h = im.size
        a = np.empty(w * h * 4, dtype=np.float32)
        im.pixels.foreach_get(a)
        imgs.append(a.reshape(h, w, 4))
        bpy.data.images.remove(im)
    h, w = imgs[0].shape[:2]
    rows = (len(imgs) + cols - 1) // cols
    sheet = np.zeros((rows * h, cols * w, 4), dtype=np.float32)
    sheet[..., 3] = 1.0
    for i, a in enumerate(imgs):
        r, c = divmod(i, cols)
        y0 = (rows - 1 - r) * h          # image rows run bottom-up
        sheet[y0:y0 + h, c * w:(c + 1) * w] = a
    out = bpy.data.images.new("sheet", cols * w, rows * h, alpha=True)
    out.pixels.foreach_set(sheet.ravel())
    out.filepath_raw = out_path
    out.file_format = 'PNG'
    out.save()
    bpy.data.images.remove(out)


def env(t, length, fade_in=0.15, fade_out=0.25):
    """1 in the middle, eased to 0 at both ends: multiply offsets by it so the emote starts from and returns to the
    standing pose (EMOTE_SCRIPTS section 1: first 0.15 s and last 0.25 s join the idle pose)."""
    return ramp(t, 0.0, fade_in) * (1.0 - ramp(t, length - fade_out, length))


def setup(name, floor_ring=True):
    """Fresh scene with the bishop at the origin, floor, sky, sun and the cameras. Returns the Stage."""
    global HAND_REST
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    mode = argv[0] if argv else "stills"
    # absolute: Blender writes FFMPEG video to the drive root (C:\ArtSource\...) when given a relative path
    out = os.path.abspath(argv[1]) if len(argv) > 1 else os.path.join(HERE, "Preview")
    views = argv[2].split(",") if len(argv) > 2 else None
    os.makedirs(out, exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = FPS
    st = Stage(name, mode, out, views)

    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=BISHOP_FBX)
    new = [o for o in bpy.data.objects if o not in before]
    st.bishop = next(o for o in new if o.type == 'ARMATURE')
    st.mesh = next(o for o in new if o.type == 'MESH')
    if st.bishop.animation_data:
        st.bishop.animation_data.action = None
    # The bishop FBX has the arm / hand bones CONNECTED, so Blender would ignore the location keys _apply writes and
    # the hands would land about 9 cm off the target (found by the basic-emote session, R942). Disconnect them;
    # the rest pose does not change. Calling the same thing again from a build file is harmless.
    bpy.context.view_layer.objects.active = st.bishop
    bpy.ops.object.mode_set(mode='EDIT')
    for side in ("Left", "Right"):
        for part in ("Arm", "Hand"):
            st.bishop.data.edit_bones[P_ + side + part].use_connect = False
            for child in st.bishop.data.edit_bones[P_ + side + part].children:
                child.use_connect = False
    bpy.ops.object.mode_set(mode='OBJECT')
    for pb in st.bishop.pose.bones:
        pb.rotation_mode = 'QUATERNION'

    # the bishop's look: its albedo if the FBX did not bring it
    m = st.mesh.active_material
    if m is None:
        m = mat("Bishop", IVORY)
        st.mesh.data.materials.append(m)
    m.use_nodes = True
    b = bsdf(m)
    if not b.inputs["Base Color"].is_linked and os.path.exists(BISHOP_ALBEDO):
        tex = m.node_tree.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(BISHOP_ALBEDO)
        m.node_tree.links.new(tex.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.75
    st.material = m

    # measured centre of the left ball hand -> HAND_REST
    vg = st.mesh.vertex_groups[P_ + "LeftHand"].index
    pts = [st.mesh.matrix_world @ v.co for v in st.mesh.data.vertices
           if any(g.group == vg and g.weight > 0.5 for g in v.groups)]
    if pts:
        c = sum(pts, Vector()) / len(pts)
        HAND_REST = (c.x, -c.y, c.z)

    # floor, sky, sun (same as the pawn previews)
    bpy.ops.mesh.primitive_plane_add(size=HEIGHT * 14, location=(0, 0, 0))
    floor = bpy.context.active_object
    floor.name = "Floor"
    floor.data.materials.append(mat("Floor", (0.42, 0.44, 0.47), 0.9))
    if floor_ring:
        # faint ring = how far the drawn body may stray (skirt + half a step); a guide for the eye, not an effect
        r = ring("HalfStepGuide", SKIRT_R + HALF_STEP, 0.006, (0, 0, 0.002), mat("Guide", (0.33, 0.35, 0.38), 0.9))
        r.scale.z = 0.2
    world = bpy.data.worlds.new("W")
    scene.world = world
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (0.62, 0.68, 0.76, 1)
    bg.inputs[1].default_value = 0.9
    sun_d = bpy.data.lights.new("Sun", 'SUN')
    sun_d.energy = 3.5
    sun_d.angle = math.radians(5)
    sun = bpy.data.objects.new("Sun", sun_d)
    scene.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(35))

    st.target = bpy.data.objects.new("Target", None)
    scene.collection.objects.link(st.target)
    cam_d = bpy.data.cameras.new("Cam")
    cam_d.lens = 50
    st.cam = bpy.data.objects.new("Cam", cam_d)
    scene.collection.objects.link(st.cam)
    tr = st.cam.constraints.new('TRACK_TO')
    tr.target = st.target
    scene.camera = st.cam
    st.frame_stage()

    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try:
            scene.render.engine = eng
            break
        except TypeError:
            pass
    scene.render.resolution_x = scene.render.resolution_y = 640
    scene.render.film_transparent = False
    return st
