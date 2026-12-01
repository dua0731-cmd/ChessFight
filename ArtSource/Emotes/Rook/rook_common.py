# Shared helper for the five rook emote previews (Docs/Project/EMOTE_SCRIPTS_ROOK.md section 3).
#
# READ-ONLY for the per-emote sessions: build_<emote>.py imports this, it does not edit it. If something is missing,
# write it in your own build file.
#
#   import os, sys
#   sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
#   import rook_common as rc
#   R = rc.setup("rook_basic_slide")            # scene + rook + stage + cameras; parses "-- <mode> <out_dir>"
#   def body(t):                                 # t = seconds since the emote started, 0 <= t <= LENGTH
#       return rc.Body(fwd=..., up=..., tilt_fwd=..., squash=..., hands={"L": (out, fwd, up)})
#   R.bake(body, LENGTH)                         # keys the rook every frame, idle LEAD before and TAIL after
#   ... build props, key them with rc.key(obj, R.f(t), ...) ...
#   R.finish(stills=[0.0, 0.4, ...])             # stills | video | blend, as the pawn scripts
#
# Run: blender -b --factory-startup --python build_<emote>.py -- <stills|video|blend> [out_dir] [views]
#
# The rook (Assets/Art/PawnRushRig/Rook_Rigged_PawnRush.fbx) stands at the origin, FACES -Y, +X is ITS LEFT, Z is up.
# Height 1.13, tower radius about 0.27 (crown 0.29), skirt radius 0.34, feet reach 0.25 sideways.
# Only whole-body moves are keyed, all of them on the Hips bone (location / rotation / scale) with the pivot on the
# floor, so the same keys play on both rook rigs (the tower is one rigid piece in this one and bends in
# Assets/Art/Pieces/Rook/Rook_Rigged.fbx - no spine, neck or head bone is ever touched). Arms: Arm + Hand bones only.

import bpy, math, os, sys
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
ROOK_FBX = os.path.join(REPO, "Assets", "Art", "PawnRushRig", "Rook_Rigged_PawnRush.fbx")
ROOK_ALBEDO = os.path.join(REPO, "Assets", "Art", "Pieces", "Rook", "Rook_Albedo.png")
P_ = "mixamorig:"

FPS = 30
LEAD = 15            # idle frames before the emote (0.5 s), as the pawn previews
TAIL = 15            # idle frames after

# ---- sizes shared by the five emotes (metres; the rook is 1.13 tall)
HEIGHT = 1.132
BODY_R = 0.27        # tower radius at the middle
CROWN_R = 0.29       # radius of the battlement ring
CROWN_Z = 0.80       # the crown starts about here
MERLON_Z = 1.00      # floor of the gaps between the battlements (tops at 1.13)
SKIRT_R = 0.34
FOOT_R = 0.25        # where the feet touch the floor, sideways
WAIST_Z = 0.55       # "waist height": walls, portcullis and other devices stay BELOW this or above the head
HALF_STEP = 0.35     # the drawn body never leaves the physical body by more than this (EMOTE_SCRIPTS section 1)
CELL = 0.35          # one chess cell of floor light; a line of cells stays within 2 cells of the skirt

# ---- colours shared by the five emotes (linear RGB)
STONE = (0.55, 0.53, 0.50)
STONE_DARK = (0.30, 0.29, 0.28)
IRON = (0.10, 0.10, 0.12)
WOOD = (0.32, 0.20, 0.10)
FLAG = (0.10, 0.30, 0.85)        # team colour stand-in (blue team)
WAR_RED = (0.85, 0.08, 0.06)
CELL_LIGHT = (1.0, 0.82, 0.45)   # chess-cell floor light: warm ivory, NOT the skill telegraph colour
CELL_DARK = (0.75, 0.50, 0.20)   # the "dark squares" of the pattern
FIRE = (1.0, 0.45, 0.08)
SPARK = (1.0, 0.9, 0.5)
SMOKE = (0.75, 0.75, 0.75)
DUST = (0.72, 0.68, 0.60)
SOOT = (0.05, 0.05, 0.05)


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
    across the board). Pair it with settle() at b for the leftover rock of the tower."""
    if t <= a:
        return 0.0
    if t >= b:
        return 1.0
    u = (t - a) / (b - a)
    return u * u * (1.6 - 0.6 * u)


class Body:
    """Whole-rook state for one frame. Distances in metres, angles in degrees.
    x: toward the rook's left (+X). fwd: toward where it faces (-Y). up: off the floor.
    yaw: turn about its own axis (positive = counter-clockwise seen from above).
    tilt_fwd > 0 leans toward its face, tilt_side > 0 leans toward its left; the tilt pivots on the floor at `pivot`
    = (left, fwd) in rook-local floor metres, default the centre under the rook. For a rocking "기우뚱" put the pivot on
    the foot edge of the leaning side, e.g. pivot=(FOOT_R, 0) with tilt_side > 0.
    squash > 0: shorter and wider (volume roughly kept), < 0: taller and thinner. Always about the floor.
    hands: {"L": (out, fwd, up), "R": (...)} = centre of the ball hand in rook-local metres, `out` measured away from
    the centre line on that hand's own side. Missing = rest (about (0.37, 0.0, 0.51)). The arm pivots at the shoulder
    inside the tower (out 0.14, up 0.57) and is about 0.23 long; reach between 0.8x and 1.35x of that is fine, beyond it
    the stub gets fat or leaves a gap. The hands cannot reach the face, the crown or the middle of the chest.
    """
    __slots__ = ("x", "fwd", "up", "yaw", "tilt_fwd", "tilt_side", "pivot", "squash", "hands")

    def __init__(self, x=0.0, fwd=0.0, up=0.0, yaw=0.0, tilt_fwd=0.0, tilt_side=0.0, pivot=(0.0, 0.0), squash=0.0,
                 hands=None):
        self.x, self.fwd, self.up, self.yaw = x, fwd, up, yaw
        self.tilt_fwd, self.tilt_side, self.pivot, self.squash = tilt_fwd, tilt_side, pivot, squash
        self.hands = hands or {}

    def matrix(self):
        """World matrix that carries the rest-pose rook to this state (use it to attach props to the body:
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


HAND_REST = (0.372, -0.013, 0.508)     # (out, fwd, up) of the ball hand at rest; refined in setup()
SHOULDER = (0.141, -0.016, 0.566)      # arm pivot, same convention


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


# ---------------------------------------------------------------- the stage
class Stage:
    def __init__(self, name, mode, out, views):
        self.name, self.mode, self.out, self.views = name, mode, out, views
        self.scene = bpy.context.scene
        self.rook = None          # armature
        self.mesh = None          # the rook's mesh object
        self.material = None      # the rook's material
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

    # -- rook
    def bake(self, body_fn, length_s):
        """Keys the rook on every frame. body_fn(t) -> Body for 0 <= t <= length_s; rest pose outside.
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
        """The Body keyed at a frame (rest if outside) - for props that ride on the rook."""
        return self.bodies.get(int(frame), Body())

    def _apply(self, b, frame):
        arm = self.rook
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

    def key_rook_visible(self, frame, visible):
        """Shows / hides the whole rook (for the "와르르" body swap)."""
        key_show(self.mesh, frame, visible)

    def key_tint(self, frame, color, amount):
        """Tints the rook's surface toward `color` by `amount` 0..1 (red anger glow, soot). Key 0 before and after."""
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
        """Re-aims the cameras. look_z = height the cameras look at (default 0.55 x rook height; raise it when
        things happen above the head), zoom > 1 pulls every camera back by that factor."""
        H = HEIGHT
        c = Vector((0, 0, H * 0.55 if look_z is None else look_z))
        self.target.location = c
        self.cam_views = {
            "front34": c + Vector((-H * 1.4, -H * 2.6, H * 0.45)) * zoom,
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
    """Fresh scene with the rook at the origin, floor, sky, sun and the cameras. Returns the Stage."""
    global HAND_REST
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    mode = argv[0] if argv else "stills"
    out = argv[1] if len(argv) > 1 else os.path.join(HERE, "Preview")
    views = argv[2].split(",") if len(argv) > 2 else None
    os.makedirs(out, exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = FPS
    st = Stage(name, mode, out, views)

    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=ROOK_FBX)
    new = [o for o in bpy.data.objects if o not in before]
    st.rook = next(o for o in new if o.type == 'ARMATURE')
    st.mesh = next(o for o in new if o.type == 'MESH')
    scene.render.fps = FPS          # the FBX importer had switched the scene to its own 24
    if st.rook.animation_data:
        st.rook.animation_data.action = None
    for pb in st.rook.pose.bones:
        pb.rotation_mode = 'QUATERNION'

    # the rook's look: its albedo if the FBX did not bring it
    m = st.mesh.active_material
    if m is None:
        m = mat("Rook", STONE)
        st.mesh.data.materials.append(m)
    m.use_nodes = True
    b = bsdf(m)
    if not b.inputs["Base Color"].is_linked and os.path.exists(ROOK_ALBEDO):
        tex = m.node_tree.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(ROOK_ALBEDO)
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
