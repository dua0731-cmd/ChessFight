"""R1121 1-7 Royal Menagerie: giraffe motion test - one neck cycle on the rig of rm_anim_giraffe.py.

The cycle is the grey box's own (RoyalMenagerieTimes: GirDown 4.2 s eating at the trough, GirRise 1 s, GirUp 4.8 s,
GirLower 1 s, ears flicking the last second before the rise; NeckAngle eased by smoothstep). The neck follows that
angle exactly: lowered it keeps its own angles, up it stands as built. Since 12-22 ('판정 맞춤') the judged floor is read
off this lowered pose (rm_fit_giraffe_floor.py) instead of the pose fitted to a floor: the neck turned NECK_TURN right,
raised enough for the head, turned into the trough beside the neck's end, to reach the greens. What is new is everything the grey box does not show: bites with a tug at the trough, the head lagging and
pulling a hank of hay as the neck rises, chewing round and sideways at the measured rate, a look round, fly flicks of
the ears and tail, and the head leading the neck back down.

Giraffe 0 (neck 4.98 m: bone offsets x 0.911). Every pose is a function of the cycle's seconds (ObstacleClock in
Unity). Research numbers and sources: NOTES.md, section '동작 연구'.

  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_motion_giraffe.py -- all
  stages: frames, head (close frames of the chewing), video, keys, all
"""
import bpy
import math
import os
import sys
import time
import tempfile
from mathutils import Vector, Matrix, Quaternion

HERE = os.path.dirname(os.path.abspath(__file__))
STILLS = os.path.join(HERE, "stills")
OUT = os.path.join(HERE, "motion")
WORK = os.path.join(tempfile.gettempdir(), "ChessFight_RM_animals", "giraffe", "motion")
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
FPS = 30

# ---------------------------------------------------------------- the game (RoyalMenagerieTimes.cs)
GIR_DOWN, GIR_RISE, GIR_UP, GIR_LOWER = 4.2, 1.0, 4.8, 1.0
CYCLE = GIR_DOWN + GIR_RISE + GIR_UP + GIR_LOWER
NECK_UP_DEG = 70.0                # only the cycle's shape (w = angle / this): the game's NeckUpDeg is 50.7 / 52.7 since 12-22
K_NECK = .911                     # giraffe 0's neck (NOTES '두 기린의 목 길이')
NECK = ["neck_%02d" % (i + 1) for i in range(8)]
DOWN = [30, 15.6, 5.3, 2.6, 7, 5, 4.5, 4.5]             # giraffe 0, lowered (NOTES '판정 맞춤 (12-22)')
UP = [1.5, 1, .5, .5, .5, .5, .5, .5]                   # as built, leaning 5.5 deg toward the grey box's 63.4 deg
HEAD_DOWN, HEAD_UP = 15.0, 6.0
# 12-22 판정 맞춤: the neck turned NECK_TURN deg right of the body at its root (all the cycle: the walk line's own plane),
# and the lowered head set in the model's space: pitched HEAD_EAT[0] deg nose down, turned HEAD_EAT[1] deg left, into the
# trough beside the walk line's end (None: the old bow, HEAD_DOWN)
NECK_TURN = 14.0
NECK_TURN_SPLIT = (.5, .3, .2)
HEAD_EAT = (-1.0, 90.0)
# the two giraffes as baked (rm_bake_giraffe_clips.py) and fitted (rm_fit_giraffe_floor.py): neck bone spacing, lowered
# neck angles (a raise of 28 / 22 deg taken off neck_02 .3, neck_03 .4, neck_04 .3 from the 12-21 fit: the walk line's end
# high enough for the head to reach the greens level), the head into the trough (pitch, turn)
GIRAFFES = {0: dict(k=.911, down=[30, 15.6, 5.3, 2.6, 7, 5, 4.5, 4.5], eat=(-1.0, 90.0)),
            1: dict(k=1.091, down=[29, 16.9, 8.2, 3.4, 6, 4.5, 4, 4.5], eat=(0.0, 87.0))}
WITHERS_TOP = (0.0540, -1.2785, 6.2)      # the withers' top (model space, metres): the grey NeckFoot


def use(g):
    """Pose giraffe g from here on (its neck spacing, lowered angles, head into the trough)."""
    global K_NECK, DOWN, HEAD_EAT
    K_NECK, DOWN, HEAD_EAT = GIRAFFES[g]["k"], list(GIRAFFES[g]["down"]), GIRAFFES[g]["eat"]

# ---------------------------------------------------------------- research (NOTES.md '동작 연구')
CHEW_HZ = 1.1                     # jaw strokes a second (zoo giraffes ruminating: 1.10 - 1.17 /s)
BITES = (.5, 2.9)                 # bites at the trough: ~18 a minute in the wild (17.4 - 19.8)
HEAD_LAG = .3                     # s the head stays bowed (pulling the hay) as the neck starts up
WARN_FLICKS = (3.25, 3.6, 3.95)   # the grey box's 1 s warning drawn as three sharp flicks (no source for a rate)
FLY_FLICKS = (("ear_l", 6.7), ("ear_r", 8.4))
TAIL_SWISH = (1.4, 7.2, 9.1)


def log(*a):
    print("[giraffe motion]", *a, flush=True)


def clamp01(x):
    return 0.0 if x < 0 else 1.0 if x > 1 else x


def ease(x):
    x = clamp01(x)
    return x * x * (3 - 2 * x)


def bump(x):
    return math.sin(math.pi * clamp01(x))


def lerp(a, b, k):
    return a + (b - a) * k


def keyed(t, keys):
    if t <= keys[0][0]:
        return keys[0][1]
    for (t0, v0), (t1, v1) in zip(keys, keys[1:]):
        if t <= t1:
            return lerp(v0, v1, ease((t - t0) / max(1e-6, t1 - t0)))
    return keys[-1][1]


def neck_angle(u):
    """RoyalMenagerieTimes.NeckAngle over one cycle (0 = lowered to the trough, 70 = up)."""
    if u < GIR_DOWN:
        return 0.0
    u -= GIR_DOWN
    if u < GIR_RISE:
        return NECK_UP_DEG * ease(u / GIR_RISE)
    u -= GIR_RISE
    if u < GIR_UP:
        return NECK_UP_DEG
    u -= GIR_UP
    return NECK_UP_DEG * (1 - ease(u / GIR_LOWER))


T_RISE = GIR_DOWN
T_UP = GIR_DOWN + GIR_RISE
T_LOWER = T_UP + GIR_UP


class Skel:
    def __init__(self, rig):
        self.rig = rig
        bones = list(rig.data.bones)
        self.order = [b.name for b in sorted(bones, key=lambda b: len(b.parent_recursive))]
        self.bone = {b.name: b for b in bones}
        self.rest = {b.name: b.matrix_local.copy() for b in bones}
        self.parent = {b.name: b.parent.name if b.parent else None for b in bones}
        self.rel = {n: (self.rest[self.parent[n]].inverted() @ self.rest[n]) if self.parent[n] else self.rest[n].copy() for n in self.order}
        self.reset()

    def reset(self):
        self.basis = {n: Matrix.Identity(4) for n in self.order}
        self.M = {}

    def fk(self):
        for n in self.order:
            p = self.parent[n]
            self.M[n] = (self.M[p] @ self.rel[n] if p else self.rel[n]) @ self.basis[n]

    def frame(self, n):
        p = self.parent[n]
        return self.M[p] @ self.rel[n] if p else self.rel[n]

    def local(self, n, x=0.0, y=0.0, z=0.0, world_yaw=0.0, move=None):
        q = Matrix.Rotation(math.radians(x), 4, "X") @ Matrix.Rotation(math.radians(y), 4, "Y") @ Matrix.Rotation(math.radians(z), 4, "Z")
        if world_yaw:
            A3 = self.frame(n).to_3x3()
            q = (A3.inverted() @ Matrix.Rotation(math.radians(world_yaw), 3, "Z") @ A3).to_4x4() @ q
        if move is not None:
            q = Matrix.Translation(move) @ q
        self.basis[n] = q

    def apply(self):
        for n in self.order:
            pb = self.rig.pose.bones[n]
            pb.rotation_mode = "QUATERNION"
            pb.matrix_basis = self.basis[n]


def spacing(sk, name):
    """The neck bone's offset along its parent for giraffe 0 (localPosition x k in Unity), in its own rest frame."""
    b = sk.bone[name]
    par = b.parent
    return b.matrix_local.to_3x3().inverted() @ ((par.tail_local - par.head_local) * (K_NECK - 1.0))


def pose(sk, u):
    sk.reset()
    w = neck_angle(u) / NECK_UP_DEG
    # the neck: lowered (fitted to the floor line) <-> up (as built); a breath of sway only while up (not a floor then)
    sway = .6 * math.sin(2 * math.pi * .2 * u) * ease((u - T_UP) / .5) * (1 - ease((u - T_LOWER) / .3))
    for i, n in enumerate(NECK):
        mv = spacing(sk, n) if i > 0 else None
        yaw = -NECK_TURN * NECK_TURN_SPLIT[i] if i < len(NECK_TURN_SPLIT) else 0.0
        if yaw:
            sk.fk()
        sk.local(n, x=lerp(DOWN[i], UP[i], w) + (sway if 1 <= i <= 3 else 0.0), move=mv, world_yaw=yaw)
    sk.fk()
    # the head: bites and tugs at the trough; bowed a moment longer as the neck rises (pulling the hay); a slow look
    # round while chewing; leading the neck back down
    bite = sum(bump((u - b) / .35) * 3.0 - bump((u - b - .3) / .45) * 5.0 for b in BITES)
    lag = 22.0 * bump((u - T_RISE) / (HEAD_LAG + .45)) * (1 if u < T_UP + .3 else 0)
    lead = 10.0 * bump((u - T_LOWER + .1) / .7)
    level = lerp(HEAD_DOWN, HEAD_UP, ease((u - T_RISE - HEAD_LAG) / (GIR_RISE - HEAD_LAG + .3)))
    if u >= T_LOWER:
        level = lerp(HEAD_UP, HEAD_DOWN, ease((u - T_LOWER) / .65))
    chewing = ease((u - (T_UP + .1)) / .3) * (1 - ease((u - (T_LOWER - .4)) / .35))
    ch = 2 * math.pi * CHEW_HZ * (u - T_UP)
    nod = .8 * math.sin(ch) * chewing
    look = keyed(u, [(0, 0), (T_UP + .8, 0), (T_UP + 1.6, -13), (T_UP + 2.6, -13), (T_UP + 3.4, 4), (T_LOWER - .3, 0)])
    sk.local("head", x=level + bite + lag + lead + nod, move=spacing(sk, "head"), world_yaw=look)
    if HEAD_EAT is not None:
        # lowered: the head turned into the trough (model space), its bites and tugs on top; back to the old head as
        # `level` leaves HEAD_DOWN (the head rising after the neck, the lag) and coming back as it returns
        F = sk.frame("head").to_3x3()
        eat = Matrix.Rotation(math.radians(HEAD_EAT[1]), 3, "Z") @ Matrix.Rotation(math.radians(HEAD_EAT[0]), 3, "X") @ sk.rest["head"].to_3x3()
        q_eat = (F.inverted() @ eat).to_quaternion() @ Quaternion((1, 0, 0), math.radians(bite + lag + lead + nod))
        q_old = sk.basis["head"].to_quaternion()
        k = clamp01((level - HEAD_DOWN) / (HEAD_UP - HEAD_DOWN))
        sk.basis["head"] = Matrix.Translation(spacing(sk, "head")) @ q_eat.slerp(q_old, ease(k)).to_matrix().to_4x4()
    sk.fk()
    # the jaw: bites open and shut; chewing round and sideways (a ruminant's grind)
    jaw_bite = sum(12.0 * bump((u - b + .05) / .3) for b in BITES)
    jaw_x = jaw_bite + chewing * (4.0 + 4.0 * math.sin(ch))
    jaw_z = chewing * 5.0 * math.cos(ch)
    sk.local("jaw", x=jaw_x, z=jaw_z)
    # the ears: lifted a little when down; three sharp warning flicks; a fly flick now and then
    for s in ("l", "r"):
        base = lerp(10.0, 4.0, w)
        flick = sum(bump((u - f) / .18) for f in WARN_FLICKS)
        fly = sum(bump((u - f) / .22) for e, f in FLY_FLICKS if e == "ear_" + s)
        sk.local("ear_" + s, x=-18.0 * (flick + fly), z=base + 30.0 * (flick + fly))
    # the tail: hanging with a slow drift, swishing at flies
    for i in range(5):
        n = "tail_%02d" % (i + 1)
        sw = sum(bump((u - t0) / .9) * 26.0 * math.sin(2 * math.pi * 1.8 * (u - t0) - .7 * i) for t0 in TAIL_SWISH)
        sk.local(n, z=sw + 3.0 * math.sin(2 * math.pi * 2.0 / CYCLE * u - .5 * i), x=-6.0 * sum(bump((u - t0) / .9) for t0 in TAIL_SWISH) if i == 0 else 0.0)
    sk.fk()
    sk.apply()
    return w


# ---------------------------------------------------------------- scene

def still_setup(width, height, lens=50):
    sc = bpy.context.scene
    engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    try:
        sc.eevee.taa_render_samples = 16          # test frames: quick, the shapes read the same
    except AttributeError:
        pass
    sc.view_settings.view_transform = "Standard"
    sc.render.resolution_x, sc.render.resolution_y = width, height
    sc.render.resolution_percentage = 100
    sc.render.fps = FPS
    w = sc.world or bpy.data.worlds.new("white")
    sc.world = w
    w.use_nodes = True
    nt = w.node_tree
    bg = next(n for n in nt.nodes if n.type == "BACKGROUND")
    bg.inputs[1].default_value = 0.9
    if not any(n.type == "LIGHT_PATH" for n in nt.nodes):
        lp = nt.nodes.new("ShaderNodeLightPath")
        mix = nt.nodes.new("ShaderNodeMixRGB")
        mix.inputs[1].default_value = (0.75, 0.7, 0.62, 1)
        mix.inputs[2].default_value = (1, 1, 1, 1)
        nt.links.new(lp.outputs["Is Camera Ray"], mix.inputs[0])
        nt.links.new(mix.outputs["Color"], bg.inputs[0])
    for name, rot, e in (("key", (math.radians(50), 0, math.radians(-35)), 3.0),
                         ("fill", (math.radians(65), 0, math.radians(150)), 1.0)):
        if name not in bpy.data.objects:
            l = bpy.data.objects.new(name, bpy.data.lights.new(name, "SUN"))
            l.data.energy = e
            l.rotation_euler = rot
            sc.collection.objects.link(l)
    cam = bpy.data.objects.get("still cam") or bpy.data.objects.new("still cam", bpy.data.cameras.new("still cam"))
    if cam.name not in sc.collection.objects:
        sc.collection.objects.link(cam)
    cam.data.lens = lens
    cam.data.clip_end = 500
    sc.camera = cam
    return sc, cam


def aim(cam, target, yaw_deg, pitch_deg, dist):
    a, p = math.radians(yaw_deg), math.radians(pitch_deg)
    d = Vector((math.sin(a) * math.cos(p), -math.cos(a) * math.cos(p), math.sin(p)))
    cam.location = Vector(target) + d * dist
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()


def material(name, rgba, rough=.8):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = rgba
    b.inputs["Roughness"].default_value = rough
    return m


def box(name, lo, hi, mat):
    (x0, y0, z0), (x1, y1, z1) = lo, hi
    v = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
    f = [(0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]
    me = bpy.data.meshes.new(name)
    me.from_pydata(v, [], f)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    me.materials.append(mat)
    return ob


def straws(name, n, length, mat, seed=1):
    """A hank of hay: thin bent strands from one point along +x (the mouth's corner)."""
    import random
    rnd = random.Random(seed)
    verts, faces = [], []
    for s in range(n):
        d = Vector((1.0, rnd.uniform(-.5, .5), rnd.uniform(-.6, .25))).normalized()
        side = d.cross(Vector((0, 0, 1))).normalized() * .022
        base = len(verts)
        for k in range(5):
            p = d * (length * k / 4) + Vector((0, 0, -.06 * (k / 4) ** 2))
            verts += [p - side, p + side]
        for k in range(4):
            a = base + 2 * k
            faces.append((a, a + 1, a + 3, a + 2))
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    me.materials.append(mat)
    return ob


def open_scene():
    bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, "rm_anim_giraffe.blend"))
    rig = bpy.data.objects["Armature"]
    rig.data.pose_position = "POSE"
    sk = Skel(rig)
    return rig, sk


def dress(rig, sk):
    """The pen floor, the beach's tier with the trough under the lowered mouth, and the hank of hay on the jaw."""
    pose(sk, 1.0)
    bpy.context.view_layer.update()
    mouth = rig.matrix_world @ rig.pose.bones["jaw"].tail
    floor = material("floor", (.82, .82, .8, 1), .9)
    me = bpy.data.meshes.new("floor")
    s = 60.0
    me.from_pydata([(-s, -s, 0), (s, -s, 0), (s, s, 0), (-s, s, 0)], [], [(0, 1, 2, 3)])
    ob = bpy.data.objects.new("floor", me)
    bpy.context.scene.collection.objects.link(ob)
    me.materials.append(floor)
    top = mouth.z - .55
    box("beach tier", (-4, mouth.y - 4.0, 0), (4, mouth.y + .6, top), material("tier", (.78, .74, .66, 1), .9))
    wood = material("trough", (.45, .3, .18, 1), .8)
    box("trough", (mouth.x - .9, mouth.y - .7, top), (mouth.x + .9, mouth.y + .3, top + .45), wood)
    hay = material("hay", (.86, .72, .32, 1), .9)
    pile = straws("trough hay", 40, .7, hay, 3)
    pile.location = (mouth.x - .7, mouth.y - .2, top + .42)
    hank = straws("hank of hay", 22, .95, hay, 7)
    hank.parent = rig
    hank.parent_type = "BONE"
    hank.parent_bone = "jaw"
    bpy.context.view_layer.update()
    jb = rig.pose.bones["jaw"]
    world_tail = rig.matrix_world @ jb.tail
    hank.matrix_world = Matrix.Translation(world_tail + Vector((.12, .15, .02))) @ Matrix.Rotation(math.radians(-15), 4, "Z")
    return hank


def place_hank(hank, u):
    """Pulled from the trough as the neck rises, eaten down while chewing."""
    if u < T_RISE + .1 or u > T_LOWER - .3:
        hank.hide_render = True
        return
    hank.hide_render = False
    k = 1.0 - ease((u - (T_UP + .2)) / (T_LOWER - .5 - T_UP - .2))
    hank.scale = (max(.05, k), 1.0, 1.0)


def render(sc, path):
    sc.render.filepath = path
    sc.render.image_settings.file_format = "PNG"
    bpy.ops.render.render(write_still=True)


def frames_dir(tag):
    d = os.path.join(WORK, tag)
    os.makedirs(d, exist_ok=True)
    return d


def stage_frames(tag="frames"):
    t0 = time.time()
    rig, sk = open_scene()
    sc, cam = still_setup(960, 540, 40)
    hank = dress(rig, sk)
    if tag == "frames":
        span, view = (0.0, CYCLE), ((0.0, -2.4, 6.4), 90, 6, 31.0)
    else:
        span, view = (T_RISE + .6, T_LOWER + .3), ((0.2, -4.7, 10.15), 40, 4, 7.5)
    n0, n1 = int(round(span[0] * FPS)), int(round(span[1] * FPS))
    d = frames_dir(tag)
    for f in os.listdir(d):
        os.remove(os.path.join(d, f))
    for f in range(n0, n1 + 1):
        u = f / FPS
        pose(sk, u)
        place_hank(hank, u)
        bpy.context.view_layer.update()
        aim(cam, *view)
        render(sc, os.path.join(d, "f%04d.png" % f))
        if f % 60 == 0:
            log("%s frame %d (%.0f s)" % (tag, f, time.time() - t0))
    log("%s done: %d frames in %.0f s" % (tag, n1 - n0 + 1, time.time() - t0))


def stage_video(tag, name):
    d = frames_dir(tag)
    files = sorted(f for f in os.listdir(d) if f.endswith(".png"))
    sc = bpy.data.scenes.new("video " + tag)
    sc.render.resolution_x, sc.render.resolution_y = 960, 540
    sc.render.resolution_percentage = 100
    sc.render.fps = FPS
    se = sc.sequence_editor_create()
    coll = getattr(se, "strips", None)
    if coll is None:
        coll = se.sequences
    strip = coll.new_image("frames", os.path.join(d, files[0]), 1, 1)
    for f in files[1:]:
        strip.elements.append(f)
    sc.frame_start, sc.frame_end = 1, len(files)
    im = sc.render.image_settings
    try:
        im.media_type = "VIDEO"
    except (AttributeError, TypeError):
        pass
    im.file_format = "FFMPEG"
    sc.render.ffmpeg.format = "MPEG4"
    sc.render.ffmpeg.codec = "H264"
    sc.render.ffmpeg.constant_rate_factor = "HIGH"
    os.makedirs(OUT, exist_ok=True)
    for f in os.listdir(OUT):
        if f.startswith(name):
            os.remove(os.path.join(OUT, f))
    sc.render.filepath = os.path.join(OUT, name + "_")
    bpy.ops.render.render(animation=True, scene=sc.name)
    made = [f for f in os.listdir(OUT) if f.startswith(name + "_")]
    final = os.path.join(OUT, name + ".mp4")
    os.replace(os.path.join(OUT, made[0]), final)
    clip = bpy.data.movieclips.load(final)
    log("video %s: %d frames at %.1f fps = %.2f s" % (final, clip.frame_duration, clip.fps, clip.frame_duration / clip.fps))


KEYS = (.55, 3.3, 4.35, 4.7, 5.6, 7.3, 10.35, 10.75)


def stage_keys():
    import numpy as np
    rig, sk = open_scene()
    sc, cam = still_setup(560, 560, 50)
    hank = dress(rig, sk)
    parts = []
    for u in KEYS:
        pose(sk, u)
        place_hank(hank, u)
        bpy.context.view_layer.update()
        aim(cam, (0.0, -3.0, 7.0), 90, 6, 26.0)
        p = os.path.join(WORK, "key_%.2f.png" % u)
        render(sc, p)
        parts.append(p)
    arrs = []
    for p in parts:
        im = bpy.data.images.load(p)
        w, h = im.size
        a = np.empty(w * h * 4, np.float32)
        im.pixels.foreach_get(a)
        bpy.data.images.remove(im)
        arrs.append(a.reshape(h, w, 4))
    h, w = arrs[0].shape[:2]
    gap, cols = 6, 4
    rows = 2
    sheet = np.ones(((h + gap) * rows - gap, (w + gap) * cols - gap, 4), np.float32) * np.array([.55, .55, .55, 1], np.float32)
    for i, a in enumerate(arrs):
        r, c = i // cols, i % cols
        y0 = (rows - 1 - r) * (h + gap)
        sheet[y0:y0 + h, c * (w + gap):c * (w + gap) + w] = a
    out = os.path.join(STILLS, "giraffe_motion_cycle_keys.png")
    im = bpy.data.images.new("keys", sheet.shape[1], sheet.shape[0], alpha=True)
    im.pixels.foreach_set(sheet.ravel())
    im.filepath_raw = out
    im.file_format = "PNG"
    im.save()
    log("keys at", KEYS)


if __name__ == "__main__":
    os.makedirs(WORK, exist_ok=True)
    os.makedirs(STILLS, exist_ok=True)
    st = set(ARGS)
    if st & {"frames", "all"}:
        stage_frames("frames")
    if st & {"head", "all"}:
        stage_frames("head")
    if st & {"video", "all"}:
        stage_video("frames", "giraffe_neck_cycle_test")
        stage_video("head", "giraffe_chew_close_test")
    if st & {"keys", "all"}:
        stage_keys()
