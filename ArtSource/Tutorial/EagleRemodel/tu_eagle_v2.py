# The royal eagle, second model (user 12-15: "독수리 모델링을 좀 더 사실 같이 하고 싶어 지금은 뭔가 덕지덕지 붙여 놓은 느낌";
# chose "컨셉 그림 그대로, 한 덩어리로" and "Codex 그림 → Tripo"; then with the Tripo model "텍스처 자연스럽게 이어지게 해주고
# 완벽해 질때까지 다듬어"). It replaces ArtSource/Tutorial/tu_eagle_v1.py's leaf-by-leaf model in TU_Eagle.fbx; the skeleton keeps
# v1's bone names and roles, so the game's code (EagleRig, TutorialIntro, YardEagle) poses it unchanged.
#
# Source: Source/TU_EagleTripo_raw.fbx + _basecolor.jpg, made by the user in Tripo from AssetRefs/TU_EagleTripo_01_spread.png
# (Codex, AssetRefs/PROMPT.md; the R839 concept Docs/Player/ConceptArt/R839_TutorialEagle). One watertight mesh, ~100k
# triangles, 4K texture, standing upright with the wings spread.
#
#   "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --python tu_eagle_v2.py -- --stage=all --render --export
#
# Stages (each reads the last one's .blend in the work folder, %TEMP%/ChessFight_EagleRemodel, so nothing lands in the repo):
#   pose     bend the upright Tripo bird into v1's flight rest pose (head toward -Y, body level, wings along +-X, legs
#            straight down, tail straight back), then scale and place it on v1's numbers: wingspan 4.6 m (v1 5.2 m; the
#            body, legs and back height come out at v1's), the rider's seat (EagleRig.SeatLocal) on the back.
#   texture  clean the Tripo colour in its own uv space: a stray patch of one colour inside another (a brown smear on the
#            beak, brown on the tail's root) takes its surroundings' colour, and every uv seam is evened so the colour runs on
#            across it (Tripo paints each island on its own, so neighbours disagree a little along the cut).
#   low      a 30k-triangle copy with one new uv layout; tangent normals baked from the high model (the carving the
#            decimation lost); base colour (with a soft cavity shade) and metal + smoothness carried from the nearest
#            high surface, each colour's borders cleaned, the irises amber with a dark line round them (paint_low).
#   rig      v1's 17 bones placed on this body's joints, automatic weights, material TU_EagleCarved.
# --render   glide and fold poses (v1's numbers) into Renders/; --export   Assets/Art/Tutorial/Models/TU_Eagle.fbx + textures.
import bpy
import mathutils, mathutils.kdtree, bmesh, os, sys, math, tempfile
import numpy as np
from mathutils import Vector, Matrix, Quaternion

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OPT = {a[2:].split("=")[0]: (a.split("=", 1)[1] if "=" in a else True) for a in ARGS if a.startswith("--")}
WORK = OPT.get("work", os.path.join(tempfile.gettempdir(), "ChessFight_EagleRemodel"))
SRC_FBX = os.path.join(HERE, "Source", "TU_EagleTripo_raw.fbx")
SRC_TEX = os.path.join(HERE, "Source", "TU_EagleTripo_basecolor.jpg")
RENDERS = os.path.join(HERE, "Renders")
MODELS = os.path.join(ROOT, "Assets", "Art", "Tutorial", "Models")
TEXTURES = os.path.join(ROOT, "Assets", "Art", "Tutorial", "Textures")
os.makedirs(WORK, exist_ok=True)

SCALE = 4.6                      # Tripo units -> metres (wingspan 1.0 -> 4.6)
SEAT = Vector((0.0, 0.05, 0.53))  # v1's back surface under EagleRig.SeatLocal (0, 0.5, -0.05) - the rider's hips 0.07 above
LOW_TRIS = 30000
TEX = 2048
MAT = "TU_EagleCarved"
GOLD, CREAM, BROWN, DARK = 0, 1, 2, 3


def blender_file(stage):
    return os.path.join(WORK, "eagle_%s.blend" % stage)


def log(*a):
    print("EAGLE", *a, flush=True)


# ---------------------------------------------------------------------------------------------- colour classes

def classify(rgb):
    """The Tripo palette: walnut brown (about .5 bright), ivory cream and gold (both bright; gold has almost no blue),
    and the pupils (dark). rgb: (..., 3) sRGB 0..1."""
    bright = rgb.max(-1)
    blue = rgb[..., 2] / np.maximum(rgb[..., 0], 1e-3)
    out = np.full(rgb.shape[:-1], BROWN, np.int8)
    out[(bright > 0.72) & (blue < 0.3)] = GOLD
    out[(bright > 0.72) & (blue >= 0.3)] = CREAM
    out[bright < 0.3] = DARK
    return out


def load_pixels(path):
    img = bpy.data.images.load(path, check_existing=True)
    w, h = img.size
    px = np.array(img.pixels[:], np.float32).reshape(h, w, 4)[..., :3]
    return img, px


def loop_uvs(me):
    uv = np.zeros(len(me.loops) * 2, np.float32)
    me.uv_layers.active.data.foreach_get("uv", uv)
    return uv.reshape(-1, 2)


def sample(px, uv):
    h, w, _ = px.shape
    x = np.clip((uv[:, 0] * w).astype(int), 0, w - 1)
    y = np.clip((uv[:, 1] * h).astype(int), 0, h - 1)
    return px[y, x]


def vertex_classes(me, px):
    """Each vertex's class: the most common one among its corners' texels, then smoothed over the mesh (a vertex takes
    its ring's majority three times over) so single wrong texels and thin smears do not count."""
    lv = np.zeros(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", lv)
    cls_loop = classify(sample(px, loop_uvs(me)))
    n = len(me.vertices)
    votes = np.zeros((n, 4), np.int32)
    np.add.at(votes, (lv, cls_loop), 1)
    cls = votes.argmax(1)
    ev = np.zeros(len(me.edges) * 2, np.int32); me.edges.foreach_get("vertices", ev); ev = ev.reshape(-1, 2)
    for _ in range(3):
        v = np.zeros((n, 4), np.int32)
        np.add.at(v, (np.arange(n), cls), 2)
        np.add.at(v, (ev[:, 0], cls[ev[:, 1]]), 1)
        np.add.at(v, (ev[:, 1], cls[ev[:, 0]]), 1)
        keep_dark = cls == DARK
        cls = np.where(keep_dark, DARK, v.argmax(1))
    return cls


# ---------------------------------------------------------------------------------------------- stage: pose

def import_source():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=SRC_FBX)
    mesh = next(o for o in bpy.data.objects if o.type == 'MESH')
    for o in list(bpy.data.objects):
        if o != mesh: bpy.data.objects.remove(o)
    mesh.name = mesh.data.name = "Eagle_High"
    for p in mesh.data.polygons: p.use_smooth = True
    bpy.context.view_layer.objects.active = mesh; mesh.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for m in list(bpy.data.materials): bpy.data.materials.remove(m)
    for i in list(bpy.data.images): bpy.data.images.remove(i)
    return mesh


def raw_parts(co, cls):
    """Selections in the Tripo model's own upright frame (z up, front -Y, wingspan x -0.5..0.5, feet at z 0)."""
    x, y, z = co[:, 0], co[:, 1], co[:, 2]
    ax = np.abs(x)
    return {
        "head": (cls != BROWN) & (z > 0.31) & (ax < 0.12) & ~((cls == GOLD) & (y > -0.13) & (z < 0.36)),
        "collar": (cls == GOLD) & (z > 0.29) & (z < 0.36) & (y > -0.13) & (ax < 0.12),
        "beak": (cls == GOLD) & (z > 0.33) & (y < -0.06) & (ax < 0.1),
        "eye": cls == DARK,
        "leg_L": (z < 0.13) & (x > 0.02) & (x < 0.15) & (y < 0.08) & (cls != CREAM),
        "leg_R": (z < 0.13) & (x < -0.02) & (x > -0.15) & (y < 0.08) & (cls != CREAM),
        "foot_L": (cls == GOLD) & (z < 0.11) & (x > 0),
        "foot_R": (cls == GOLD) & (z < 0.11) & (x < 0),
        "tail": (cls == CREAM) & (z < 0.2),
        "wing_L": (x > 0.2) & ~((cls == CREAM) & (z < 0.2)), "wing_R": (x < -0.2) & ~((cls == CREAM) & (z < 0.2)),
        "body": (cls == BROWN) & (ax < 0.15) & (z > 0.12) & (z < 0.31),
    }


def bend(mesh, head=58.0, leg=68.0, tail=28.0, body=68.0, lift=0.02):
    """The upright bird into the flight rest pose, with a throwaway skeleton: the head is tipped back (it will look ahead
    once the body lies down), the legs swung forward (down, after), the tail raised a little; then the whole bird is
    pitched forward `body` degrees about x (the body leans 22 degrees forward as Tripo made it)."""
    arm = bpy.data.armatures.new("Bend"); rig = bpy.data.objects.new("Bend", arm)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')
    def bone(name, h, t, parent=None):
        b = arm.edit_bones.new(name); b.head = h; b.tail = t
        if parent: b.parent = arm.edit_bones[parent]
    bone("Body", (0, 0.04, 0.12), (0, -0.04, 0.30))
    bone("Head", (0, -0.04, 0.31), (0, -0.06, 0.48), "Body")
    bone("Tail", (0, 0.08, 0.14), (0, 0.19, 0.06), "Body")
    for s, t in ((1, "L"), (-1, "R")):
        bone("Leg_" + t, (s * 0.08, 0.01, 0.16), (s * 0.077, -0.005, 0.02), "Body")
        bone("Wing_" + t, (s * 0.13, -0.03, 0.31), (s * 0.48, -0.08, 0.34), "Body")
        bone("WingB_" + t, (s * 0.14, -0.01, 0.21), (s * 0.45, -0.06, 0.24), "Body")
    bpy.ops.object.mode_set(mode='OBJECT')
    bpy.ops.object.select_all(action='DESELECT')
    mesh.select_set(True); rig.select_set(True); bpy.context.view_layer.objects.active = rig
    bpy.ops.object.parent_set(type='ARMATURE_AUTO')

    def turn(pb, deg, pivot, move=None):
        M = Matrix.Translation(pivot) @ Matrix.Rotation(math.radians(deg), 4, 'X') @ Matrix.Translation(-Vector(pivot))
        if move: M = Matrix.Translation(move) @ M
        pb.matrix = M @ pb.matrix
        bpy.context.view_layer.update()
    P = rig.pose.bones
    turn(P["Head"], -head, Vector((0, -0.04, 0.31)), Vector((0, 0, lift)))
    turn(P["Tail"], -tail, Vector((0, 0.08, 0.14)))
    for s, t in ((1, "L"), (-1, "R")):
        turn(P["Leg_" + t], -leg, Vector((s * 0.08, 0.01, 0.16)))
    bpy.context.view_layer.objects.active = mesh
    for m in list(mesh.modifiers):
        if m.type == 'ARMATURE': bpy.ops.object.modifier_apply(modifier=m.name)
    mesh.parent = None
    bpy.data.objects.remove(rig)
    mesh.vertex_groups.clear()
    mesh.data.transform(Matrix.Rotation(math.radians(body), 4, 'X'))
    mesh.data.update()


LEG_EXT = 0.16     # m added to the gold shanks (see stretch_legs)
NECK_REACH = 0.4   # m round the head's hood and collar that follows their turn (stage_rig)
NECK_BAND = 0.2    # m of the hood above its rim that bends as the neck (stage_rig)
WING_CLEAR = 0.15  # m from the collar and the hood over which the wings take up their share (stage_rig)


def stretch_legs(me, co, cls, parts, ext):
    """Longer gold shanks. The game stands the eagle with its body's origin EagleRig.StandHeight (0.84 m) above the floor
    on v1's bent legs (thigh 34, shank -56, foot 22 degrees); Tripo's legs are about 0.2 m short of that. Inside a
    cylinder round each leg everything below the feathered trousers is gold leg, so the bare shank between the trousers'
    cuff (a) and the toes (b) is stretched by `ext` and the toes moved down with it; nothing else is touched."""
    info = {}
    for s, t in ((1, "L"), (-1, "R")):
        leg = parts["leg_" + t] | parts["foot_" + t]
        c = co[leg].mean(0)
        r = np.hypot(co[:, 0] - c[0], co[:, 1] - c[1])
        near = (r < 0.35) | ((r < 0.45) & (cls != BROWN))     # the toes reach further than the leg (the hind claw)
        cuff = co[near & (cls == BROWN) & (co[:, 2] < c[2] + 0.4)][:, 2].min()
        a = cuff - 0.01
        b = a - 0.1
        z = co[:, 2]
        k = near & (z < a)
        drop = np.where(z <= b, ext, ext * (a - z) / (a - b))
        co[k, 2] -= drop[k]
        gold = near & (cls == GOLD) & (co[:, 2] < a)
        info[t] = {"x": float(co[gold][:, 0].mean()), "y": float(co[gold & (co[:, 2] > b - ext)][:, 1].mean()),
                   "cuff": float(cuff), "ankle": float(a), "toes": float(b - ext), "sole": float(co[leg][:, 2].min())}
        log("leg", t, {k2: round(v, 3) for k2, v in info[t].items()})
    me.vertices.foreach_set("co", co.astype(np.float32).ravel())
    me.update()
    import json
    bpy.context.scene["eagle_legs"] = json.dumps(info)


def stage_pose():
    mesh = import_source()
    _, px = load_pixels(SRC_TEX)
    me = mesh.data
    raw = np.array([v.co[:] for v in me.vertices])
    cls = vertex_classes(me, px)
    parts = raw_parts(raw, cls)
    for k, m in parts.items(): log("part", k, int(m.sum()))
    bend(mesh, **{k: float(OPT[k]) for k in ("head", "leg", "tail", "body", "lift") if k in OPT})

    # scale, then put the seat on v1's: halfway along the wing's root, on the back's top
    co = np.array([v.co[:] for v in me.vertices]) * SCALE
    # The big head's nape covers the front of the back; the rider sits on the brown back just behind it (its hands
    # then rest on the nape, as EagleRig.Ride has them on the neck feathers).
    wings = parts["wing_L"] | parts["wing_R"]
    wing_root = co[wings & (np.abs(co[:, 0]) > 0.2 * SCALE) & (np.abs(co[:, 0]) < 0.22 * SCALE)]
    seat_y = co[parts["head"]][:, 1].max() + 0.25
    spine = co[(np.abs(co[:, 0]) < 0.02 * SCALE) & (np.abs(co[:, 1] - seat_y) < 0.01 * SCALE)]
    top = spine[:, 2].max()
    move = np.array([0.0, SEAT.y - seat_y, SEAT.z - top])
    co += move
    me.vertices.foreach_set("co", co.astype(np.float32).ravel())
    me.update()
    log("wing root y %.3f..%.3f, seat moved by %s" % (wing_root[:, 1].min() + move[1], wing_root[:, 1].max() + move[1], np.round(move, 3)))
    log("bbox", co.min(0).round(3), co.max(0).round(3))
    for k, m in parts.items():
        if m.any(): log("at", k, "mean", co[m].mean(0).round(3), "min", co[m].min(0).round(3), "max", co[m].max(0).round(3))

    stretch_legs(me, co, cls, parts, float(OPT.get("legs", LEG_EXT)))

    # remember the classes and parts for the later stages (vertex order is Tripo's all the way)
    a = me.attributes.new("eagle_class", 'INT', 'POINT'); a.data.foreach_set("value", cls.astype(np.int32))
    for k, m in parts.items():
        a = me.attributes.new("part_" + k, 'BOOLEAN', 'POINT'); a.data.foreach_set("value", m)
    bpy.ops.wm.save_as_mainfile(filepath=blender_file("pose"))
    log("saved", blender_file("pose"))


# ---------------------------------------------------------------------------------------------- stage: texture

def float_image(name, size):
    img = bpy.data.images.get(name)
    if img: bpy.data.images.remove(img)
    return bpy.data.images.new(name, size, size, alpha=True, float_buffer=True)


def emit_material(name, build):
    """A material that only emits what build(nt) returns (an output socket), for baking."""
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial'); em = nt.nodes.new('ShaderNodeEmission')
    nt.links.new(build(nt), em.inputs[0]); nt.links.new(em.outputs[0], out.inputs[0])
    return m


def bake_setup(samples=1):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.samples = samples
    try: sc.cycles.device = 'CPU'
    except Exception: pass
    sc.render.bake.use_clear = True


def bake_into(obj, mat, img, margin=0, kind='EMIT', **kw):
    """Bakes obj with mat into img (through obj's active uv)."""
    obj.data.materials.clear(); obj.data.materials.append(mat)
    node = mat.node_tree.nodes.new('ShaderNodeTexImage'); node.image = img
    mat.node_tree.nodes.active = node
    bpy.ops.object.select_all(action='DESELECT'); obj.select_set(True); bpy.context.view_layer.objects.active = obj
    bpy.context.scene.render.bake.margin = margin
    bpy.ops.object.bake(type=kind, **kw)
    w, h = img.size
    return np.array(img.pixels[:], np.float32).reshape(h, w, 4)


def corner_attr(me, name, values):
    """values: (loops, 3) -> a face-corner colour attribute."""
    a = me.color_attributes.new(name, 'FLOAT_COLOR', 'CORNER')
    rgba = np.concatenate([values, np.ones((len(values), 1), np.float32)], 1).astype(np.float32)
    a.data.foreach_set("color", rgba.ravel())
    return a


def attr_material(name):
    def build(nt):
        n = nt.nodes.new('ShaderNodeAttribute'); n.attribute_name = name
        return n.outputs['Color']
    return emit_material("bake_" + name, build)


def blur(img, sigma):
    """Separable gaussian on an (h, w, c) array, edges clamped."""
    r = int(3 * sigma)
    k = np.exp(-0.5 * (np.arange(-r, r + 1) / sigma) ** 2); k /= k.sum()
    out = img
    for axis in (0, 1):
        pad = [(0, 0)] * img.ndim; pad[axis] = (r, r)
        p = np.pad(out, pad, mode='edge')
        acc = np.zeros_like(out)
        for i, w in enumerate(k):
            sl = [slice(None)] * img.ndim; sl[axis] = slice(i, i + out.shape[axis])
            acc += w * p[tuple(sl)]
        out = acc
    return out


def stage_texture():
    bpy.ops.wm.open_mainfile(filepath=blender_file("pose"))
    mesh = bpy.data.objects["Eagle_High"]; me = mesh.data
    img, px = load_pixels(SRC_TEX)
    size = img.size[0]
    n = len(me.vertices)
    cls = np.zeros(n, np.int32); me.attributes["eagle_class"].data.foreach_get("value", cls)
    eye = np.zeros(n, bool); me.attributes["part_eye"].data.foreach_get("value", eye)
    co = np.array([v.co[:] for v in me.vertices])
    # the eyes keep Tripo's painting untouched (iris ring, pupil, catch light): everything within 0.2 m of a pupil
    near_eye = np.zeros(n, bool)
    for c in co[eye]:
        near_eye |= np.linalg.norm(co - c, axis=1) < 0.2
    lv = np.zeros(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", lv)
    uv = loop_uvs(me)

    # per face: the class all three corners agree on, else -1 (a border between colours, or the eyes: left as painted)
    region = np.where(near_eye, -1, cls)[lv].reshape(-1, 3)
    face = np.where((region[:, 0] == region[:, 1]) & (region[:, 1] == region[:, 2]), region[:, 0], -1)
    code = np.repeat((face + 2).astype(np.float32) / 8.0, 3)[:, None].repeat(3, 1)   # 1/8: border, (k+2)/8: class k

    # seams: each corner's colour (lightly blurred texture) against the mean of all corners on its vertex - inside an
    # island they are the same; across a seam the two sides meet halfway, fading out over the first triangle
    soft = blur(px, 2.0)
    c_loop = sample(soft, uv)
    total = np.zeros((n, 3)); count = np.zeros(n)
    np.add.at(total, lv, c_loop); np.add.at(count, lv, 1)
    fix = (total / count[:, None])[lv] - c_loop
    log("seam fix: corners moved", int((np.abs(fix).max(1) > 0.02).sum()), "of", len(fix), "max %.3f" % np.abs(fix).max())

    bake_setup(1)
    corner_attr(me, "region_code", code)
    corner_attr(me, "seam_fix", fix.astype(np.float32) + 0.5)
    reg = bake_into(mesh, attr_material("region_code"), float_image("region", size))[..., 0]
    fixmap = bake_into(mesh, attr_material("seam_fix"), float_image("seamfix", size))[..., :3] - 0.5
    covered = reg > 0.01
    reg = np.where(covered, np.rint(reg * 8.0).astype(int) - 2, -2)   # -2: no face here (gutter), -1: border face
    fixmap[~covered] = 0.0
    log("texels: faces %d, border %d" % (int((reg >= 0).sum()), int((reg == -1).sum())))

    # stray patches: a texel whose own colour class is not its face's class takes the colour of the right-class texels
    # around it (normalized blur of that class alone); far from any, the class's median colour
    tex_cls = classify(px)
    out = px.copy()
    for k in (GOLD, CREAM, BROWN):
        good = ((tex_cls == k) & (reg == k)).astype(np.float32)[..., None]
        fill = blur(px * good, 10.0) / np.maximum(blur(good, 10.0), 1e-4)
        far = blur(good, 10.0)[..., 0] < 0.02
        median = np.median(px[(tex_cls == k) & (reg == k)], axis=0)
        fill[far] = median
        wrong = (reg == k) & (tex_cls != k)
        out[wrong] = fill[wrong]
        log("class", k, "fixed texels", int(wrong.sum()), "median", np.round(median, 3))
    out = np.clip(out + fixmap, 0.0, 1.0)

    clean = bpy.data.images.new("eagle_clean", size, size, alpha=True)
    clean.pixels.foreach_set(np.concatenate([out, np.ones(out.shape[:2] + (1,), np.float32)], 2).ravel())
    clean.filepath_raw = os.path.join(WORK, "eagle_clean_basecolor.png"); clean.file_format = 'PNG'; clean.save()
    # (no .blend of its own: the low stage reads the pose stage's model and this picture; it sorts the colours again
    # itself, paint_low)
    log("saved", clean.filepath_raw)


# ---------------------------------------------------------------------------------------------- stage: low

def image_material(name, path, colour=True):
    def build(nt):
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(path, check_existing=True)
        t.image.colorspace_settings.name = 'sRGB' if colour else 'Non-Color'
        return t.outputs['Color']
    return emit_material(name, build)


def save_rgba(arr, path):
    h, w = arr.shape[:2]
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    img.pixels.foreach_set(arr.astype(np.float32).ravel())
    img.filepath_raw = path; img.file_format = 'PNG'; img.save()
    bpy.data.images.remove(img)


def unwrap(obj, min_faces=150, whole=()):
    """One uv layout of a few large pieces (an automatic projection cut the carved feathers into hundreds of crumbs, each
    a seam): every face is labelled with the one of six directions (+-x, +-y, +-z) it faces most, the labels are
    smoothed over the surface (a face weighs its own direction against its neighbours' labels, a dozen rounds), pieces
    under `min_faces` join the neighbour they share most edge with, seams go between pieces, and each piece is
    flattened with as little stretch as Blender can. `whole`: (middle, radius) balls whose faces all take their most
    common label, so no seam runs through them (the eyes: their iris line was drawn on each side of one apart).
    A large piece can come out lying over itself (two parts on the same texels: the collar's medal painted a gold
    scratch onto the chest that way); the faces that do, with three rings round them, are cut out as pieces of their own
    and the whole laid out again, until none does."""
    me = obj.data
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); bm.edges.ensure_lookup_table()
    nf = len(bm.faces)
    normal = np.array([f.normal[:] for f in bm.faces])
    axes = np.array([(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)], float)
    fit = normal @ axes.T
    label = fit.argmax(1)
    pairs = np.array([(e.link_faces[0].index, e.link_faces[1].index) for e in bm.edges if len(e.link_faces) == 2])
    for _ in range(12):
        votes = 1.6 * fit.copy()
        np.add.at(votes, (pairs[:, 0], label[pairs[:, 1]]), 1.0)
        np.add.at(votes, (pairs[:, 1], label[pairs[:, 0]]), 1.0)
        label = votes.argmax(1)
    middle = np.array([f.calc_center_median()[:] for f in bm.faces])
    for c, r in whole:
        inside = np.linalg.norm(middle - np.asarray(c), axis=1) < r
        if inside.any(): label[inside] = np.bincount(label[inside], minlength=6).argmax()

    def pieces(label):
        piece = -np.ones(nf, int); k = 0
        nbr = [[] for _ in range(nf)]
        for a, b in pairs: nbr[a].append(b); nbr[b].append(a)
        for f in range(nf):
            if piece[f] >= 0: continue
            stack = [f]; piece[f] = k
            while stack:
                x = stack.pop()
                for y in nbr[x]:
                    if piece[y] < 0 and label[y] == label[x]: piece[y] = k; stack.append(y)
            k += 1
        return piece, k

    piece, k = pieces(label)
    for _ in range(6):
        size = np.bincount(piece, minlength=k)
        small = size < min_faces
        if not small.any(): break
        border = {}
        for a, b in pairs:
            pa, pb = piece[a], piece[b]
            if pa != pb:
                for p_, q_ in ((pa, pb), (pb, pa)):
                    if small[p_]: border[(p_, q_)] = border.get((p_, q_), 0) + 1
        best = {}
        for (p_, q_), n in border.items():
            if p_ not in best or n > best[p_][1] or (n == best[p_][1] and size[q_] > size[best[p_][0]]): best[p_] = (q_, n)
        new_label = label.copy()
        for p_, (q_, _) in best.items():
            target = label[np.nonzero(piece == q_)[0][0]]
            new_label[piece == p_] = target
        label = new_label
        piece, k = pieces(label)
    for e in bm.edges:
        e.seam = bool(len(e.link_faces) == 2 and piece[e.link_faces[0].index] != piece[e.link_faces[1].index])
    bm.to_mesh(me); bm.free()
    log("uv pieces", k, "sizes", sorted(np.bincount(piece).tolist(), reverse=True)[:12], "...")
    in_ball = np.zeros(nf, bool)
    for c, r in whole: in_ball |= np.linalg.norm(middle - np.asarray(c), axis=1) < r
    bpy.ops.object.select_all(action='DESELECT'); obj.select_set(True); bpy.context.view_layer.objects.active = obj
    for attempt in range(7):
        bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
        try:
            bpy.ops.uv.unwrap(method='MINIMUM_STRETCH', margin=0.004, fill_holes=True)
        except TypeError:
            bpy.ops.uv.unwrap(method='ANGLE_BASED', margin=0.004)
        bpy.ops.uv.average_islands_scale()
        bpy.ops.uv.pack_islands(margin=0.006, rotate=True)
        bpy.ops.object.mode_set(mode='OBJECT')
        bad = uv_overlaps(me)
        log("uv overlaps: faces lying over another", int(bad.sum()))
        if not bad.any() or attempt == 6: break
        cut = bad & ~in_ball
        for _ in range(3):
            grow = cut.copy()
            grow[pairs[cut[pairs[:, 0]], 1]] = True; grow[pairs[cut[pairs[:, 1]], 0]] = True
            cut = grow & ~in_ball
        bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
        for e in bm.edges:
            if len(e.link_faces) == 2 and cut[e.link_faces[0].index] != cut[e.link_faces[1].index]: e.seam = True
        bm.to_mesh(me); bm.free()
        log("uv: cut out", int(cut.sum()), "faces round them")


def uv_overlaps(me, res=1024):
    """Faces (a mask) whose uv lies over another face's: each face's inside (kept off its own edges, which its
    neighbours share) drawn on a res x res grid, every texel owned by the first face drawn there."""
    uv = loop_uvs(me) * res
    tri = uv[np.array([list(p.loop_indices) for p in me.polygons])]
    owner = -np.ones((res, res), np.int64)
    bad = np.zeros(len(tri), bool)
    for f, (a, b, c) in enumerate(tri):
        lo = np.maximum(np.floor(np.minimum(np.minimum(a, b), c)).astype(int), 0)
        hi = np.minimum(np.ceil(np.maximum(np.maximum(a, b), c)).astype(int), res - 1)
        xs, ys = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
        xs, ys = xs.ravel(), ys.ravel()
        den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(den) < 1e-12: continue
        px, py = xs + 0.5, ys + 0.5
        l1 = ((b[1] - c[1]) * (px - c[0]) + (c[0] - b[0]) * (py - c[1])) / den
        l2 = ((c[1] - a[1]) * (px - c[0]) + (a[0] - c[0]) * (py - c[1])) / den
        inside = (l1 > 0.02) & (l2 > 0.02) & (1.0 - l1 - l2 > 0.02)
        xs, ys = xs[inside], ys[inside]
        hit = owner[ys, xs]
        if (hit >= 0).any():
            bad[f] = True; bad[np.unique(hit[hit >= 0])] = True
        owner[ys[hit < 0], xs[hit < 0]] = f
    return bad


IRIS = 4             # a fifth class, on the low model's maps only: the amber ring of each eye (paint_low)
EYE_REACH = 0.105    # m from a pupil's middle that its iris keeps within (the beak's gold starts past 0.11)
RIM_PX = 2.5         # texels of the dark line round each iris, as the R839 concept draws it
RIM_COLOUR = np.array([0.15, 0.085, 0.05], np.float32)
SMOOTHNESS = {GOLD: 0.66, CREAM: 0.42, BROWN: 0.38, DARK: 0.85, IRIS: 0.72}   # the pupils wet, the irises glossy


def beak_only(me, part):
    """The pose stage's beak part kept to the piece joined to the beak's tip: raw_parts' box takes in the top of the
    collar's front as well, which then turned rigidly with the head and tore from the chest (seen in the practice yard)."""
    co = np.array([v.co[:] for v in me.vertices])
    tip = np.flatnonzero(part)[co[part][:, 1].argmin()]       # the most forward point (front is -Y)
    seed = np.zeros(len(co), bool); seed[tip] = True
    beak = gold_reach(me, seed, part)
    log("beak part vertices", int(part.sum()), "joined to its tip", int(beak.sum()))
    return beak


def high_classes(high):
    """The high model's per-vertex colour class and beak (beak_only), from what the pose stage stored."""
    me = high.data; n = len(me.vertices)
    cls = np.zeros(n, np.int32); me.attributes["eagle_class"].data.foreach_get("value", cls)
    beak = np.zeros(n, bool); me.attributes["part_beak"].data.foreach_get("value", beak)
    return cls, beak_only(me, beak)


def pupils(me, cls, beak):
    """Each eye's pupil (its dark patch, not the nostrils') on the high model: [(vertex mask, middle)], left then right."""
    co = np.array([v.co[:] for v in me.vertices])
    out = []
    for s in (1, -1):
        pupil = (cls == DARK) & (co[:, 0] * s > 0.05) & (co[:, 2] > 0.3) & (co[:, 1] < -0.6) & ~beak
        if not pupil.any(): raise SystemExit("no pupil on side %d" % s)
        out.append((pupil, co[pupil].mean(0)))
    return out


def eye_rings(me, cls, beak):
    """Per vertex of the high model: True on the irises - the gold and brown round each pupil, reached from it without
    leaving EYE_REACH of its middle. Tripo paints them like the beak, so the colour classes alone made them metal (a
    shining crescent in Unity's light)."""
    co = np.array([v.co[:] for v in me.vertices])
    rings = np.zeros(len(co), bool)
    for pupil, mid in pupils(me, cls, beak):
        ok = np.isin(cls, (GOLD, BROWN, DARK)) & (np.linalg.norm(co - mid, axis=1) < EYE_REACH)
        ring = gold_reach(me, pupil, ok) & (cls != DARK)
        log("eye: pupil vertices", int(pupil.sum()), "middle", np.round(mid, 3), "iris vertices", int(ring.sum()))
        rings |= ring
    return rings


def barycentric(p, a, b, c):
    v0, v1, v2 = b - a, c - a, p - a
    d00, d01, d11 = (v0 * v0).sum(1), (v0 * v1).sum(1), (v1 * v1).sum(1)
    d20, d21 = (v2 * v0).sum(1), (v2 * v1).sum(1)
    den = d00 * d11 - d01 * d01
    den = np.where(np.abs(den) < 1e-20, 1e-20, den)
    v = (d11 * d20 - d01 * d21) / den; w = (d00 * d21 - d01 * d20) / den
    out = np.clip(np.stack([1.0 - v - w, v, w], 1), 0.0, 1.0)
    return out / np.maximum(out.sum(1, keepdims=True), 1e-9)


def bilinear(px, uv):
    h, w = px.shape[:2]
    x = uv[:, 0] * w - 0.5; y = uv[:, 1] * h - 0.5
    x0 = np.floor(x).astype(int); y0 = np.floor(y).astype(int)
    fx = (x - x0)[:, None]; fy = (y - y0)[:, None]
    xa, xb = np.clip(x0, 0, w - 1), np.clip(x0 + 1, 0, w - 1)
    ya, yb = np.clip(y0, 0, h - 1), np.clip(y0 + 1, 0, h - 1)
    return (px[ya, xa] * (1 - fx) * (1 - fy) + px[ya, xb] * fx * (1 - fy) + px[yb, xa] * (1 - fx) * fy + px[yb, xb] * fx * fy)


def nearest_on_high(low, high, values):
    """Every texel of the low model's uv, carried to the nearest point of the high model's surface: a bake's ray from the
    low surface finds the wrong side in the deep grooves (the eye sockets, under the beak, round the collar) and left
    grey smudges and white specks there. Returns the covered texels, the high uv at their points and each per-vertex
    array of `values` there (over the high triangle's corners)."""
    from mathutils.bvhtree import BVHTree
    me = low.data
    lv = np.zeros(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", lv)
    co = np.array([v.co[:] for v in me.vertices])
    lo, hi = co.min(0) - 0.01, co.max(0) + 0.01
    corner_attr(me, "pos01", ((co[lv] - lo) / (hi - lo)).astype(np.float32))
    corner_attr(me, "covered", np.ones((len(lv), 3), np.float32))
    pos = bake_into(low, attr_material("pos01"), float_image("pos01", TEX), use_selected_to_active=False)[..., :3]
    cov = bake_into(low, attr_material("covered"), float_image("covered", TEX), use_selected_to_active=False)[..., 0] > 0.5
    P = pos[cov] * (hi - lo) + lo
    hm = high.data; hm.calc_loop_triangles()
    hco = np.array([v.co[:] for v in hm.vertices])
    tv = np.array([t.vertices[:] for t in hm.loop_triangles]); tl = np.array([t.loops[:] for t in hm.loop_triangles])
    find = BVHTree.FromPolygons(hco.tolist(), tv.tolist(), all_triangles=True).find_nearest
    loc = np.zeros((len(P), 3)); tri = np.zeros(len(P), np.int64); dist = np.zeros(len(P))
    for s in range(0, len(P), 200000):
        hits = [find(p) for p in P[s:s + 200000].tolist()]
        loc[s:s + len(hits)] = [h[0][:] for h in hits]; tri[s:s + len(hits)] = [h[2] for h in hits]
        dist[s:s + len(hits)] = [h[3] for h in hits]
    log("texels %d; to the high surface: median %.4f m, 99%% %.4f, max %.4f" % (len(P), np.median(dist), np.percentile(dist, 99), dist.max()))
    w = barycentric(loc, hco[tv[tri, 0]], hco[tv[tri, 1]], hco[tv[tri, 2]])
    huv = loop_uvs(hm)
    uv = sum(w[:, [i]] * huv[tl[tri, i]] for i in range(3))
    where = np.zeros((TEX, TEX, 3)); where[cov] = P
    return cov, uv, {k: sum(w[:, i] * v[tv[tri, i]] for i in range(3)) for k, v in values.items()}, where



def norm_blur(v, m, sigma):
    """v blurred over the texels where m holds (0..1), and m blurred: a local mean that leaves the rest out."""
    den = blur(m, sigma)
    num = blur(v * (m[..., None] if v.ndim == 3 else m), sigma)
    return num / np.maximum(den[..., None] if v.ndim == 3 else den, 1e-6), den


def grow(img, cov, rounds=10):
    """Pushes the islands' edge texels out over the gutters (no dark rims when Unity mips the maps)."""
    m = cov.astype(np.float32); out = img.copy()
    for _ in range(rounds):
        fill, wt = norm_blur(out, m, 2.0)
        new = (wt > 0.01) & (m < 0.5)
        out[new] = fill[new]; m[new] = 1.0
    return out


OPEN_M = {GOLD: 0.012, CREAM: 0.010, BROWN: 0.007}   # m: a colour's slivers thinner than about twice this go
OPEN_REACH = 16      # texels looked across for it (the uv packs up to about 1300 texels a metre where it is flattened hard)


def open_classes(S, cov, keep, nostrils, where):
    """Tripo's stray paint off the carving: cream runs and specks under the hood's rim, thin gold scratches on the
    chest and shoulders, dark streaks in the creases. Each colour is opened by a ball of OPEN_M on the surface itself
    (where: each texel's point; a sliver no core of it survives goes; an island's own edge does not erode it) - measured
    in metres, not texels, since where the uv is flattened hard a 5 mm scratch spans fifteen texels -, the dark kept
    only in the eyes and the nostrils; what goes takes the colour round it, grown in from its edge. The eyes and the beak
    (keep: its mouth line, cleaned with it before) stay as they are."""
    S = S.copy()
    offs = [(dy, dx) for dy in range(-OPEN_REACH, OPEN_REACH + 1) for dx in range(-OPEN_REACH, OPEN_REACH + 1)
            if (dy or dx) and dy * dy + dx * dx <= OPEN_REACH * OPEN_REACH]
    offs.sort(key=lambda o: o[0] * o[0] + o[1] * o[1])       # nearest first: most texels find their answer early

    def within(idx, test, reach):
        """For the texels idx (y, x arrays): whether a texel where `test` holds lies within `reach` m of it on the surface."""
        y, x = idx; p = where[y, x]; hit = np.zeros(len(y), bool)
        for dy, dx in offs:
            yy, xx = np.clip(y + dy, 0, TEX - 1), np.clip(x + dx, 0, TEX - 1)
            todo = ~hit
            ok = test[yy[todo], xx[todo]]
            if not ok.any(): continue
            near = np.linalg.norm(where[yy[todo], xx[todo]] - p[todo], axis=1) < reach
            hit[np.flatnonzero(todo)[ok & near]] = True
        return hit

    for c in (GOLD, CREAM, BROWN, DARK):
        m = S == c
        if c == DARK:
            gone = m & ~nostrils
        else:
            # only texels with another colour somewhere in reach can lose their core
            edge = np.zeros_like(m)
            other = cov & ~m
            for dy, dx in offs:
                edge |= np.roll(other, (dy, dx), (0, 1))
            edge &= m
            idx = np.nonzero(edge)
            core = m.copy(); core[idx] = ~within(idx, other, OPEN_M[c])
            gone = np.zeros_like(m); gone[idx] = ~within(idx, core, OPEN_M[c])
        gone &= cov & ~keep
        if not gone.any(): continue
        others = [k for k in (GOLD, CREAM, BROWN) if k != c]
        left = gone.copy()
        while left.any():                               # the colours round it grow in, a texel a round
            count = np.zeros(left.shape + (len(others),), np.int16)
            for dy, dx in ((0, 1), (1, 0), (0, -1), (-1, 0), (1, 1), (1, -1), (-1, 1), (-1, -1)):
                for j, k in enumerate(others):
                    count[..., j] += np.roll((S == k) & ~left & cov, (dy, dx), (0, 1))
            take = left & (count.max(-1) > 0)
            if not take.any(): S[left] = others[0]; break
            S[take] = np.array(others)[count[take].argmax(-1)]
            left &= ~take
        log("class", c, "slivers and specks gone", int(gone.sum()), "texels")
    return S


def paint_low(low, high, ao_high):
    """The low model's base colour and metal / smoothness: Tripo's cleaned colour and the cavity carried from the
    nearest high surface (nearest_on_high), then each colour's borders made clean, the way the concept paints them -
      1. every texel takes the class most texels round it have (jagged steps and specks of one or two texels go), then
         each colour's slivers and stray specks the colour round them (open_classes);
      2. a class keeps its own colour well inside; within about three texels of a border (where Tripo's painting smears,
         darkens or bleeds: round the eyes, the beak's base, the collar) the mean of its inside texels nearby;
      3. the classes composed over soft (anti-aliased) edges; metal and smoothness follow the same edges;
      4. the irises their own class - painted amber, not metal - with a thin dark line round them."""
    cls_v, beak = high_classes(high)
    hco = np.array([v.co[:] for v in high.data.vertices])
    eyes = np.zeros(len(hco), bool)
    for _, mid in pupils(high.data, cls_v, beak): eyes |= np.linalg.norm(hco - mid, axis=1) < EYE_REACH + 0.01
    cov, uv, vals, where = nearest_on_high(low, high, {"iris": eye_rings(high.data, cls_v, beak).astype(np.float32),
                                                       "eyes": eyes.astype(np.float32), "beak": beak.astype(np.float32)})
    _, clean = load_pixels(os.path.join(WORK, "eagle_clean_basecolor.png"))
    col = bilinear(clean, uv)
    k = classify(col).astype(np.int32)
    k[(vals["iris"] > 0.5) & np.isin(k, (GOLD, BROWN))] = IRIS
    K = np.full((TEX, TEX), -1, np.int32); K[cov] = k
    C = np.zeros((TEX, TEX, 3), np.float32); C[cov] = col
    A = np.ones((TEX, TEX), np.float32); A[cov] = np.clip(bilinear(ao_high[..., None], uv)[:, 0], 0.0, 1.0)
    covf = cov.astype(np.float32)
    classes = (GOLD, CREAM, BROWN, DARK, IRIS)
    score = np.stack([norm_blur((K == c).astype(np.float32), covf, 1.2)[0] for c in classes], -1)
    S = np.array(classes)[score.argmax(-1)]; S[~cov] = -1
    log("classes smoothed: texels changed", int(((S != K) & cov).sum()), "of", int(cov.sum()))
    def flag(name):
        a = np.zeros((TEX, TEX), bool); a[cov] = vals[name] > 0.5
        return a
    S = open_classes(S, cov, flag("eyes") | flag("beak"), flag("beak"), where)
    fields = []
    for c in classes:
        inside = ((S == c) & (K == c)).astype(np.float32)
        deep = (norm_blur(inside, covf, 1.5)[0] > 0.97) & cov
        if not deep.any():
            fields.append(np.broadcast_to(np.median(C[S == c], axis=0) if (S == c).any() else RIM_COLOUR, C.shape)); continue
        fill, wt = norm_blur(C, deep.astype(np.float32), 3.0)
        far = wt < 0.02
        fill[far] = np.median(C[deep], axis=0)
        fields.append(np.where(deep[..., None], C, fill))
        log("class", c, "texels", int((S == c).sum()), "kept", int(deep.sum()), "far from any kept", int((far & (S == c)).sum()))
    soft = np.stack([norm_blur((S == c).astype(np.float32), covf, 0.7)[0] for c in classes], -1)
    soft /= np.maximum(soft.sum(-1, keepdims=True), 1e-6)
    colour = sum(soft[..., [i]] * fields[i] for i in range(len(classes)))
    near = norm_blur((S == IRIS).astype(np.float32), covf, RIM_PX * 0.6)[0]
    rim = np.clip((near - 0.02) / 0.1, 0.0, 1.0) * np.clip(1.0 - soft[..., 4] - soft[..., 3], 0.0, 1.0)
    colour = colour * (1.0 - rim[..., None]) + RIM_COLOUR * rim[..., None]
    gold = soft[..., 0] * (1.0 - rim)
    shade = 1.0 - 0.38 * (1.0 - A) * (1.0 - 0.5 * gold)
    base = np.ones((TEX, TEX, 4), np.float32); base[..., :3] = colour * shade[..., None]
    ms = np.zeros((TEX, TEX, 4), np.float32)
    ms[..., 0] = gold                                                                         # metallic
    smooth = sum(soft[..., i] * SMOOTHNESS[c] for i, c in enumerate(classes)) * (1.0 - rim) + 0.5 * rim
    ms[..., 3] = smooth * np.where(S == DARK, 1.0, 0.85 + 0.15 * A)
    texel = math.sqrt(cov.sum() / sum(p.area for p in low.data.polygons))
    log("texels a metre %.0f; iris texels %d, rim %.0f%% texels" % (texel, int((S == IRIS).sum()), 100.0 * (rim > 0.5).sum() / max(1, (S == IRIS).sum())))
    return grow(base, cov), grow(ms, cov)


def stage_low():
    bpy.ops.wm.open_mainfile(filepath=blender_file("pose"))
    high = bpy.data.objects["Eagle_High"]
    low = high.copy(); low.data = high.data.copy(); low.name = low.data.name = "TU_Eagle_Mesh"
    bpy.context.scene.collection.objects.link(low)
    bpy.ops.object.select_all(action='DESELECT'); low.select_set(True); bpy.context.view_layer.objects.active = low
    tris = sum(len(p.vertices) - 2 for p in low.data.polygons)
    dec = low.modifiers.new("Decimate", 'DECIMATE'); dec.ratio = LOW_TRIS / tris; dec.use_symmetry = True; dec.symmetry_axis = 'X'
    bpy.ops.object.modifier_apply(modifier=dec.name)
    log("low triangles", sum(len(p.vertices) - 2 for p in low.data.polygons))
    for a in [a.name for a in low.data.attributes if a.name.startswith("part_") or a.name == "eagle_class"]:
        low.data.attributes.remove(low.data.attributes[a])
    while low.data.uv_layers: low.data.uv_layers.remove(low.data.uv_layers[0])
    low.data.uv_layers.new(name="UVMap")
    for p in low.data.polygons: p.use_smooth = True
    eyes = pupils(high.data, *high_classes(high))
    unwrap(low, whole=[(mid, EYE_REACH + 0.025) for _, mid in eyes])

    bake_setup(16)
    bake = dict(use_selected_to_active=True, cage_extrusion=0.04, max_ray_distance=0.12)

    def from_high(high_mat, name, margin=16, kind='EMIT', colour=True):
        high.data.materials.clear(); high.data.materials.append(high_mat)
        img = bpy.data.images.new(name, TEX, TEX, alpha=True, float_buffer=not colour)
        img.colorspace_settings.name = 'sRGB' if colour else 'Non-Color'
        holder = bpy.data.materials.new("hold_" + name); holder.use_nodes = True
        low.data.materials.clear(); low.data.materials.append(holder)
        node = holder.node_tree.nodes.new('ShaderNodeTexImage'); node.image = img; holder.node_tree.nodes.active = node
        bpy.ops.object.select_all(action='DESELECT'); high.select_set(True); low.select_set(True)
        bpy.context.view_layer.objects.active = low
        bpy.context.scene.render.bake.margin = margin
        if kind == 'NORMAL':
            bpy.context.scene.render.bake.normal_space = 'TANGENT'
        bpy.ops.object.bake(type=kind, **bake)
        return np.array(img.pixels[:], np.float32).reshape(TEX, TEX, 4)

    flat = bpy.data.materials.new("hi_plain"); flat.use_nodes = True
    normal = from_high(flat, "bake_normal", kind='NORMAL', colour=False)
    # cavity: ambient occlusion of the high model at a short reach (the grooves between the carved feathers), baked on
    # the high model's own uv and carried over with its colour (paint_low)
    bpy.context.scene.world = bpy.data.worlds.new("bake_world")
    bpy.context.scene.world.light_settings.distance = 0.12
    ao_mat = bpy.data.materials.new("hi_ao"); ao_mat.use_nodes = True
    low.hide_render = True    # it lies within millimetres of the high surface: its rays would all hit it
    ao_high = bake_into(high, ao_mat, float_image("ao_high", TEX), margin=6, kind='AO', use_selected_to_active=False)[..., 0]
    low.hide_render = False
    base, ms = paint_low(low, high, ao_high)
    # where the low surface sits in a deep groove (the nape under the head, round the collar) its rays find the
    # wrong side of the high model and the normal tips over (black in light); the carving itself never leans past
    # about 55 degrees, so a normal leaning further is eased back toward the surface's own
    n = normal[..., :3] * 2.0 - 1.0
    lean = np.clip((0.62 - n[..., 2]) / 0.35, 0.0, 1.0)[..., None]
    n = n * (1.0 - lean) + np.array([0.0, 0.0, 1.0]) * lean
    n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-6)
    log("normals eased", int((lean[..., 0] > 0.01).sum()), "texels")
    normal[..., :3] = n * 0.5 + 0.5
    normal[..., 3] = 1
    os.makedirs(os.path.join(WORK, "tex"), exist_ok=True)
    save_rgba(base, os.path.join(WORK, "tex", MAT + "_BaseColor.png"))
    save_rgba(normal, os.path.join(WORK, "tex", MAT + "_Normal.png"))
    save_rgba(ms, os.path.join(WORK, "tex", MAT + "_MetalSmooth.png"))
    bpy.data.objects.remove(high)
    bpy.ops.wm.save_as_mainfile(filepath=blender_file("low"))
    log("saved", blender_file("low"))


# ---------------------------------------------------------------------------------------------- stage: rig

def preview_material():
    """TU_EagleCarved as Unity will draw it (Lit: base colour, metallic, smoothness = map alpha, tangent normals)."""
    m = bpy.data.materials.get(MAT) or bpy.data.materials.new(MAT)
    m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial'); bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
    nt.links.new(bsdf.outputs[0], out.inputs[0])
    def tex(name, colour):
        t = nt.nodes.new('ShaderNodeTexImage')
        t.image = bpy.data.images.load(os.path.join(WORK, "tex", MAT + name + ".png"), check_existing=True)
        t.image.colorspace_settings.name = 'sRGB' if colour else 'Non-Color'
        return t
    base, ms, nrm = tex("_BaseColor", True), tex("_MetalSmooth", False), tex("_Normal", False)
    nt.links.new(base.outputs['Color'], bsdf.inputs['Base Color'])
    sep = nt.nodes.new('ShaderNodeSeparateColor'); nt.links.new(ms.outputs['Color'], sep.inputs[0])
    nt.links.new(sep.outputs[0], bsdf.inputs['Metallic'])
    inv = nt.nodes.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1.0
    nt.links.new(ms.outputs['Alpha'], inv.inputs[1]); nt.links.new(inv.outputs[0], bsdf.inputs['Roughness'])
    nm = nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(nrm.outputs['Color'], nm.inputs['Color'])
    nt.links.new(nm.outputs['Normal'], bsdf.inputs['Normal'])
    return m


def centroid(co, m):
    return Vector(co[m].mean(0)) if m.any() else None


def joints(high_co, parts, legs):
    """v1's joints placed on this body (Blender axes: head -Y, up +Z, left wing +X - v1's own)."""
    P = lambda k: parts[k]
    co = high_co
    J = {}
    body = centroid(co, P("body"))
    J["Body"] = Vector((0.0, body.y, body.z))
    # neck: from the collar's middle (the neck's root, on its axis) to the head's base
    collar = centroid(co, P("collar")); head = centroid(co, P("head") & ~P("beak") & ~P("eye"))
    neck_root = Vector((0.0, collar.y + 0.12, (collar.z + head.z) * 0.5 - 0.05))
    J["Neck1"] = neck_root
    J["Head"] = neck_root.lerp(Vector((0.0, head.y, head.z)), 0.55)
    J["Neck2"] = neck_root.lerp(J["Head"], 0.5)
    tail = co[P("tail")]
    root_y = np.percentile(tail[:, 1], 8)
    J["Tail"] = Vector((0.0, root_y, float(tail[tail[:, 1] < root_y + 0.15][:, 2].mean())))
    for s, t in ((1, "L"), (-1, "R")):
        side = co[(co[:, 0] * s > 0)]
        span = float(np.abs(side[:, 0]).max())
        root = side[(np.abs(side[:, 0]) > 0.19 * SCALE) & (np.abs(side[:, 0]) < 0.21 * SCALE)]
        sx = 0.15 * SCALE
        def at(x):
            band = side[np.abs(np.abs(side[:, 0]) - x) < 0.04]
            lead = band[:, 1].min(); trail = band[:, 1].max()
            near = band[band[:, 1] < lead + 0.3 * (trail - lead)]
            return Vector((s * x, lead + 0.22 * (trail - lead), float(near[:, 2].mean())))
        shoulder = at(0.2 * SCALE); shoulder.x = s * sx
        wrist = at(0.33 * SCALE)
        J["Humerus_" + t] = shoulder
        J["Forearm_" + t] = shoulder.lerp(wrist, 0.42)
        J["Hand_" + t] = wrist
        g = legs[t]
        J["Thigh_" + t] = Vector((g["x"], g["y"], g["cuff"] + 0.26))     # the hip, inside the body
        J["Shank_" + t] = Vector((g["x"], g["y"], g["ankle"]))            # the joint at the top of the bare gold shank
        J["Foot_" + t] = Vector((g["x"], g["y"], g["toes"]))              # where the toes spread
        log("wing", t, "span %.2f root %d shoulder %s wrist %s" % (span, len(root), tuple(round(v, 2) for v in shoulder), tuple(round(v, 2) for v in wrist)))
        tip = side[np.abs(side[:, 0]) > span - 0.12]
        J[">Hand_" + t] = Vector((s * (span - 0.05), float(tip[:, 1].mean()), float(tip[:, 2].mean())))
        J[">Foot_" + t] = Vector((g["x"], g["y"] - 0.22, g["sole"] + 0.06))
    # where each chain's last bone points (the others point at their child): the bone-heat weights follow these
    # segments, so a limb's weights run along it (the game turns bones from their rest turns: their aim is free)
    beak = centroid(co, P("beak")); J[">Head"] = Vector((0.0, beak.y, beak.z))
    far = tail[tail[:, 1] > np.percentile(tail[:, 1], 90)]
    J[">Tail"] = Vector((0.0, float(far[:, 1].mean()), float(far[:, 2].mean())))
    J[">Body"] = Vector((0.0, J["Tail"].y - 0.1, J["Body"].z + 0.05))
    return J


PARENT = {"Body": None, "Neck1": "Body", "Neck2": "Neck1", "Head": "Neck2", "Tail": "Body"}
for _t in ("L", "R"):
    PARENT.update({"Humerus_" + _t: "Body", "Forearm_" + _t: "Humerus_" + _t, "Hand_" + _t: "Forearm_" + _t,
                   "Thigh_" + _t: "Body", "Shank_" + _t: "Thigh_" + _t, "Foot_" + _t: "Shank_" + _t})


def gold_reach(me, seed, ok):
    """Grow `seed` over edges whose two ends are both `ok`: the whole gold collar and its medal from the strip at the
    throat that raw_parts finds."""
    ev = np.zeros(len(me.edges) * 2, np.int32); me.edges.foreach_get("vertices", ev); ev = ev.reshape(-1, 2)
    ev = ev[ok[ev[:, 0]] & ok[ev[:, 1]]]
    reach = seed & ok
    while True:
        grow = reach.copy()
        grow[ev[reach[ev[:, 0]], 1]] = True; grow[ev[reach[ev[:, 1]], 0]] = True
        if grow.sum() == reach.sum(): return reach
        reach = grow


def stage_rig():
    # joints from the posed high model (its parts are known there)
    bpy.ops.wm.open_mainfile(filepath=blender_file("pose"))
    me = bpy.data.objects["Eagle_High"].data
    co = np.array([v.co[:] for v in me.vertices])
    parts = {}
    for a in me.attributes:
        if a.name.startswith("part_"):
            m = np.zeros(len(me.vertices), bool); a.data.foreach_get("value", m); parts[a.name[5:]] = m
    cls_hi = np.zeros(len(co), np.int32); me.attributes["eagle_class"].data.foreach_get("value", cls_hi)
    parts["beak"] = beak_only(me, parts["beak"])
    collar_hi = gold_reach(me, parts["collar"], (cls_hi == GOLD) & ~parts["beak"] & ~parts["foot_L"] & ~parts["foot_R"]
                           & ~parts["leg_L"] & ~parts["leg_R"])
    log("collar vertices on the high model", int(parts["collar"].sum()), "grown to", int(collar_hi.sum()))
    import json
    J = joints(co, parts, json.loads(bpy.context.scene["eagle_legs"]))
    # the neck's root at the collar's ring, straight under the head, so turning it round turns the hood in place
    ring_z = float(np.median(co[collar_hi][:, 2]))
    J["Neck1"] = Vector((0.0, J["Head"].y, ring_z)); J["Neck2"] = J["Neck1"].lerp(J["Head"], 0.5)
    for k, v in J.items(): log("joint", k, tuple(round(x, 3) for x in v))

    bpy.ops.wm.open_mainfile(filepath=blender_file("low"))
    low = bpy.data.objects["TU_Eagle_Mesh"]
    for m in list(bpy.data.materials):
        if m.users == 0 or m.name.startswith(("hold_", "hi_", "bake_")): bpy.data.materials.remove(m)
    low.data.materials.clear(); low.data.materials.append(preview_material())
    arm = bpy.data.armatures.new("TU_Eagle_Rig"); rig = bpy.data.objects.new("TU_Eagle_Rig", arm)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')
    for name, parent in PARENT.items():
        child = next((c for c, p_ in PARENT.items() if p_ == name and not c.startswith(("Humerus", "Thigh", "Tail", "Neck1"))), None)
        eb = arm.edit_bones.new(name); eb.head = J[name]; eb.tail = J[child] if child else J[">" + name]
        if parent: eb.parent = arm.edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT')
    bpy.ops.object.select_all(action='DESELECT')
    low.select_set(True); rig.select_set(True); bpy.context.view_layer.objects.active = rig
    bpy.ops.object.parent_set(type='ARMATURE_AUTO')
    # the neck lies inside the head's carved hood, out of the bone heat's reach, and the hood hangs below it to the
    # throat. Beak, eyes and the hood more than NECK_BAND from its rim turn rigidly with Head; the band round the rim
    # (the cream bib in front, the nape behind) stands in for the neck the model has no room for, shading from Head
    # through Neck2 to Neck1 at the rim, so a nod folds the throat feathers instead of driving the chin back into the
    # collar, and the brown round the hood never follows its nod. The gold collar is all Neck1 -
    # the neck's root, which only turns (neck_turns) - so a look round turns hood, bib and collar together and the
    # twist goes into the plain brown below; the brown round them follows that turn (Neck1 only) the more the nearer it
    # is, up to NECK_REACH (wings, legs and tail keep their own). It once took the nearest hood vertex's whole chain,
    # so the shoulders and wing roots under the hood's sides nodded with the head and tore against the collar.
    tree = mathutils.kdtree.KDTree(len(co))
    for i, c in enumerate(co): tree.insert(c, i)
    tree.balance()
    near_hi = np.array([tree.find(v.co)[1] for v in low.data.vertices])
    hood = ((parts["head"] | parts["beak"] | parts["eye"]) & ~collar_hi)[near_hi]    # (head's box: the collar's front too)
    rigid = (parts["beak"] | parts["eye"])[near_hi]
    collar = collar_hi[near_hi] & ~hood
    # how far each hood vertex is from the hood's rim (where it meets the collar and the brown), all the way round
    ev = np.zeros(len(low.data.edges) * 2, np.int32); low.data.edges.foreach_get("vertices", ev); ev = ev.reshape(-1, 2)
    # (the rim against the body itself: the largest piece outside the hood, not the gold and dark bits set in the face)
    outside = ~hood
    piece = np.where(outside, np.arange(len(hood)), -1)
    ev_out = ev[outside[ev[:, 0]] & outside[ev[:, 1]]]
    while True:
        lo = np.minimum(piece[ev_out[:, 0]], piece[ev_out[:, 1]])
        nxt = piece.copy()
        np.minimum.at(nxt, ev_out[:, 0], lo); np.minimum.at(nxt, ev_out[:, 1], lo)
        if (nxt == piece).all(): break
        piece = nxt
    ids, counts = np.unique(piece[outside], return_counts=True)
    body_piece = piece == ids[counts.argmax()]
    hood |= ~body_piece & ~collar          # the bits set in the face (brown in the irises) go with it, not the neck's root
    edge_rim = ev[(hood[ev[:, 0]] & body_piece[ev[:, 1]]) | (body_piece[ev[:, 0]] & hood[ev[:, 1]])]
    rim_v = np.unique(np.where(hood[edge_rim[:, 0]], edge_rim[:, 0], edge_rim[:, 1]))
    rim_tree = mathutils.kdtree.KDTree(len(rim_v))
    for i in rim_v: rim_tree.insert(low.data.vertices[int(i)].co, int(i))
    rim_tree.balance()
    above = np.zeros(len(low.data.vertices))
    for i in np.nonzero(hood)[0]: above[i] = rim_tree.find(low.data.vertices[int(i)].co)[2]
    log("hood rim vertices", len(rim_v), "pieces outside the hood", len(ids), "band", NECK_BAND, "collar vertices", int(collar.sum()))
    chain = [low.vertex_groups[n] for n in ("Neck1", "Neck2", "Head")]
    smooth = lambda u: u * u * (3 - 2 * u)

    def chain_weights(i):
        if collar[i]: return (1.0, 0.0, 0.0)
        t = 1.0 if rigid[i] else min(above[i] / NECK_BAND, 1.0)
        if t < 0.5:
            u = smooth(t / 0.5); return (1 - u, u, 0.0)
        u = smooth((t - 0.5) / 0.5); return (0.0, 1 - u, u)

    def put(v, want):
        have = {g.group for g in v.groups}
        for gi in have - set(want): low.vertex_groups[gi].remove([v.index])
        for gi, wt in want.items():
            if wt > 1e-4: low.vertex_groups[gi].add([v.index], wt, 'REPLACE')
            elif gi in have: low.vertex_groups[gi].remove([v.index])

    held = hood | collar
    rim = mathutils.kdtree.KDTree(int(held.sum()))
    for i in np.nonzero(held)[0]: rim.insert(low.data.vertices[int(i)].co, int(i))
    rim.balance()
    neck_set = {low.vertex_groups[n].index for n in ("Body", "Neck1", "Neck2", "Head")}
    nod_set = {low.vertex_groups[n].index for n in ("Neck2", "Head")}
    wing_set = {g.index for g in low.vertex_groups if g.name.startswith(("Humerus", "Forearm", "Hand"))}
    body_i = low.vertex_groups["Body"].index
    for v in low.data.vertices:
        if held[v.index]:
            put(v, {g.index: w for g, w in zip(chain, chain_weights(v.index))})
            continue
        w = {g.group: g.weight for g in v.groups}
        _, j, d = rim.find(v.co)
        # the bone heat gives the shoulders under the hood's sides a share of Neck2 and Head (the nod is the hood's
        # alone: it goes to the neck's root) and lets the wings reach right up to the collar, which runs past their
        # roots - folded, the wing then dragged the row next to the collar off it, a torn streak. The wings' share
        # grows from nothing at the collar and the hood to all of it WING_CLEAR away (the rest to the body).
        nod = sum(w.pop(i, 0.0) for i in nod_set & set(w))
        if nod: w[chain[0].index] = w.get(chain[0].index, 0.0) + nod
        k = smooth(min(d / WING_CLEAR, 1.0))
        if k < 1.0:
            off = sum(w[i] for i in wing_set & set(w)) * (1.0 - k)
            for i in wing_set & set(w): w[i] *= k
            if off: w[body_i] = w.get(body_i, 0.0) + off
        if nod or k < 1.0: put(v, w)
        if sum(w.get(i, 0.0) for i in neck_set) < 0.5: continue
        f = smooth(max(0.0, 1.0 - d / NECK_REACH))
        if f <= 0.0: continue
        want = {gi: wt * (1 - f) for gi, wt in w.items()}
        want[chain[0].index] = want.get(chain[0].index, 0.0) + f
        put(v, want)
    # Unity skins with 4 bones a vertex (TU_Eagle.fbx.meta maxBonesPerVertex) and strips a bone nothing is weighted to
    # (optimizeBones) - EagleRig would then miss it - so the same limit here, and every bone checked for its share
    bpy.ops.object.select_all(action='DESELECT'); low.select_set(True); bpy.context.view_layer.objects.active = low
    bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
    share = {g.name: 0 for g in low.vertex_groups}
    for v in low.data.vertices:
        for g in v.groups:
            if g.weight > 0.05: share[low.vertex_groups[g.group].name] += 1
    log("vertices each bone moves (weight > 0.05)", share)
    assert all(n > 0 for n in share.values()), "a bone with no vertex of its own would be stripped in Unity"
    empty = sum(1 for v in low.data.vertices if not v.groups or max(g.weight for g in v.groups) < 1e-3)
    log("bones", len(arm.bones), "unweighted vertices", empty)
    # the heights the game stands it at (EagleRig.StandHeight 0.84, TutorialIntro SquatHeight 0.64, BellyHeight 0.5):
    # the lowest point of the posed mesh below the origin
    for name, want in (("stand", 0.84), ("squat", 0.64), ("glide", None)):
        pose_named(rig, name)
        ev = low.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
        z = np.array([v.co.z for v in ev.vertices]); low.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh_clear()
        log("pose", name, "lowest %.3f" % z.min(), "(game puts the floor at %.2f)" % -want if want else "")
    pose(rig, {})
    me = low.data
    belly = np.array([v.co.z for v in me.vertices if abs(v.co.x) < 0.5])
    log("rest belly lowest (legs aside) ~ see render; BellyHeight 0.5")
    bpy.ops.wm.save_as_mainfile(filepath=blender_file("rig"))
    log("saved", blender_file("rig"))


# ---------------------------------------------------------------------------------------------- poses, renders, export
# v1's pose code (tu_eagle_v1.py): each bone turned about the model's own axes from the rest pose, as Unity does.

AX_FWD, AX_UP, AX_LEFT = Vector((0, -1, 0)), Vector((0, 0, 1)), Vector((1, 0, 0))


def turn(a, b, degrees):
    return Quaternion(a.cross(b).normalized(), math.radians(degrees))


def pose(rig, turns):
    total = {}
    for bone in rig.data.bones:
        pb = rig.pose.bones[bone.name]
        before = total[bone.parent.name] if bone.parent else Quaternion()
        q = before @ turns.get(bone.name, Quaternion())
        total[bone.name] = q
        rest = bone.matrix_local
        at = rest.translation
        if bone.parent:
            at = (rig.pose.bones[bone.parent.name].matrix @ bone.parent.matrix_local.inverted() @ rest).translation
        pb.matrix = Matrix.Translation(at) @ q.to_matrix().to_4x4() @ rest.to_3x3().to_4x4()
        bpy.context.view_layer.update()


def wing_turn(sx, raise_, sweep, twist=0.0):
    out = AX_LEFT * sx
    return turn(out, AX_UP, raise_) @ turn(out, -AX_FWD, sweep) @ turn(AX_FWD, -AX_UP, twist)


# The folded wing (EagleRig.Fold, TutorialIntro.Fold - keep the three the same): v2's wing is one carved plate a metre
# deep, so it cannot Z-fold in its own plane as v1's loose feathers did (the feathers would swing out sideways or into
# the body); the arm sweeps straight back along the flank instead, the plate turned leading edge up so the feathers
# hang down over the side and the hand crosses over the tail - a perched eagle's folded wing.
FOLD = dict(raise_=-18, sweep=90, elbow=-20, elbow_raise=0, hand_raise=-10, hand_sweep=40, twist=-60, hand_twist=0)


def fold_wing(t, sx, tag, f=FOLD):
    t["Humerus_" + tag] = wing_turn(sx, f["raise_"], f["sweep"], f["twist"])
    t["Forearm_" + tag] = wing_turn(sx, f["elbow_raise"], f["elbow"])
    t["Hand_" + tag] = wing_turn(sx, f["hand_raise"], f["hand_sweep"], f["hand_twist"])


def neck_turns(t, pitch=0.0, neck_yaw=0.0, head_yaw=0.0, head_pitch=0.0):
    """EagleRig.Apply's neck since R1105 (TutorialIntro.Apply the same): Neck1, the neck's root at the collar, only turns
    it round; Neck2 bends it by its share of the pitch; Head nods and turns the head on it. The game's curl is not shown
    on this model (drawn back on Neck2 and given back on the head it kinked the hood's rim under the chin)."""
    nod = lambda d: turn(AX_UP, AX_FWD, d)       # > 0: nose down
    yaw = lambda d: turn(AX_LEFT, AX_FWD, d)
    t["Neck1"] = yaw(neck_yaw)
    t["Neck2"] = nod(pitch * 0.65)
    t["Head"] = yaw(head_yaw) @ nod(pitch * 0.35 + head_pitch)


def pose_named(rig, name):
    t = {}
    # perched, the body stands nose up 30 degrees (YardEagle.PosePerched's pitch)
    rig.rotation_mode = 'QUATERNION'
    rig.rotation_quaternion = turn(AX_FWD, AX_UP, 30) if name in ("perch", "look") else Quaternion()
    for sx, tag in ((1, "L"), (-1, "R")):
        if name == "fold":
            fold_wing(t, sx, tag)
            t["Thigh_" + tag] = turn(-AX_UP, AX_FWD, 34); t["Shank_" + tag] = turn(-AX_UP, AX_FWD, -56)
            t["Foot_" + tag] = turn(-AX_UP, AX_FWD, 22)
        elif name in ("stand", "squat"):
            th, sh, ft = (34, -56, 22) if name == "stand" else (62, -112, 50)   # EagleRig.Standing / Squatting
            fold_wing(t, sx, tag)
            t["Thigh_" + tag] = turn(-AX_UP, AX_FWD, th); t["Shank_" + tag] = turn(-AX_UP, AX_FWD, sh)
            t["Foot_" + tag] = turn(-AX_UP, AX_FWD, ft)
        elif name == "beat":
            t["Humerus_" + tag] = wing_turn(sx, 38, -6, 9); t["Forearm_" + tag] = wing_turn(sx, 5, 0)
            t["Hand_" + tag] = wing_turn(sx, 17, 0, 8)
            t["Thigh_" + tag] = turn(-AX_UP, AX_FWD, 62); t["Shank_" + tag] = turn(-AX_UP, AX_FWD, -118)
            t["Foot_" + tag] = turn(-AX_UP, AX_FWD, 50)
        elif name == "grab":
            t["Humerus_" + tag] = wing_turn(sx, -30, 15, -15); t["Forearm_" + tag] = wing_turn(sx, -7, -30)
            t["Hand_" + tag] = wing_turn(sx, -22, 52, -12)
            t["Thigh_" + tag] = turn(-AX_UP, AX_FWD, 58); t["Shank_" + tag] = turn(-AX_UP, AX_FWD, -22)
            t["Foot_" + tag] = turn(-AX_UP, AX_FWD, -30)
        else:
            t["Humerus_" + tag] = wing_turn(sx, 10, 4); t["Forearm_" + tag] = wing_turn(sx, 2, -6)
            t["Hand_" + tag] = wing_turn(sx, 6, 8)
            t["Thigh_" + tag] = turn(-AX_UP, AX_FWD, 62); t["Shank_" + tag] = turn(-AX_UP, AX_FWD, -118)
            t["Foot_" + tag] = turn(-AX_UP, AX_FWD, 50)
    if name == "fold":
        t["Tail"] = turn(-AX_FWD, AX_UP, -18)     # (the head left level: "perch" shows the game's perched neck)
    if name in ("perch", "look"):
        # YardEagle.PosePerched: neckPitch 24; "look": a glance 70 degrees aside (neckYaw 0.8 of it, the head the rest)
        # and 14 down (neckPitch + 0.35 of it, headPitch 0.25)
        for sx, tag in ((1, "L"), (-1, "R")):
            fold_wing(t, sx, tag)
            t["Thigh_" + tag] = turn(-AX_UP, AX_FWD, 34); t["Shank_" + tag] = turn(-AX_UP, AX_FWD, -56); t["Foot_" + tag] = turn(-AX_UP, AX_FWD, 22)
        glance, down = (70.0, 14.0) if name == "look" else (0.0, 0.0)
        neck_turns(t, 24.0 + down * 0.35, glance * 0.8, glance * 0.2, down * 0.25)
    pose(rig, t)


SHOTS = {
    "front": ((3.6, -8.2, 3.4), (0, -0.1, -0.05), 50, "glide"),
    "head": ((1.4, -3.4, 1.1), (0, -1.05, 0.45), 55, "glide"),
    "top": ((0.01, 1.2, 10.5), (0, 0.1, 0), 50, "glide"),
    "below": ((2.2, -5.5, -5.2), (0, 0, 0), 50, "glide"),
    "side": ((8.5, -0.6, 0.9), (0, -0.1, 0.05), 85, "glide"),
    "back": ((-3.2, 7.4, 3.6), (0, 0, 0), 50, "glide"),
    "rider": ((0.9, 3.4, 2.4), (0, -0.4, 0.45), 40, "glide"),
    "beat": ((3.6, -8.2, 2.4), (0, -0.1, 0.2), 50, "beat"),
    "grab": ((3.6, -7.2, 0.4), (0, -0.1, -0.4), 50, "grab"),
    "fold": ((3.2, -4.6, 1.6), (0, -0.05, -0.2), 50, "fold"),
    "foldback": ((-2.6, 4.8, 2.6), (0, 0, -0.1), 50, "fold"),
    "foldside": ((6.0, -0.3, 0.4), (0, 0, -0.2), 60, "fold"),
    "foldtop": ((0.01, 0.6, 8.5), (0, 0.1, 0), 50, "fold"),
    "stand": ((4.2, -5.6, 1.2), (0, 0, -0.3), 50, "stand"),
    "perch": ((4.6, -4.4, 1.0), (0, -0.2, -0.1), 50, "perch"),
    "look": ((4.6, -4.4, 1.0), (0, -0.2, -0.1), 50, "look"),
    "lookback": ((-1.6, 4.2, 2.6), (0, -0.3, 0.2), 50, "look"),
}


def render(views, samples):
    os.makedirs(RENDERS, exist_ok=True)
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'; sc.cycles.samples = samples
    try: sc.cycles.use_denoising = True
    except Exception: pass
    sc.render.resolution_x, sc.render.resolution_y = 1600, 1000
    sc.view_settings.view_transform = 'Standard'
    world = bpy.data.worlds.new("White"); world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (0.86, 0.9, 0.95, 1); bg.inputs[1].default_value = 0.8
    sc.world = world
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", 'SUN'))
    sun.data.energy = 3.2; sun.data.angle = math.radians(8)
    sun.rotation_euler = (math.radians(42), 0, math.radians(-32)); sc.collection.objects.link(sun)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam
    rig = bpy.data.objects["TU_Eagle_Rig"]
    for name in views:
        loc, aim, lens, p = SHOTS[name]
        pose_named(rig, p)
        cam.location = loc; cam.data.lens = lens
        cam.rotation_euler = (Vector(aim) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = os.path.join(RENDERS, "eagle_v2_" + name + ".png")
        bpy.ops.render.render(write_still=True)
        log("render", sc.render.filepath)
    pose(rig, {})
    rig.rotation_quaternion = Quaternion()    # perched shots stand it nose up; the export wants it at rest
    for o in (sun, cam): bpy.data.objects.remove(o)


def export():
    import shutil
    rig = bpy.data.objects["TU_Eagle_Rig"]
    assert rig.rotation_mode != 'QUATERNION' or rig.rotation_quaternion == Quaternion(), "the rig is not at rest"
    bpy.ops.object.select_all(action='DESELECT')
    for o in (bpy.data.objects["TU_Eagle_Rig"], bpy.data.objects["TU_Eagle_Mesh"]): o.select_set(True)
    bpy.context.view_layer.objects.active = bpy.data.objects["TU_Eagle_Rig"]
    path = os.path.join(MODELS, "TU_Eagle.fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, axis_forward='-Z', axis_up='Y',
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=False,
                             object_types={'ARMATURE', 'MESH'}, mesh_smooth_type='OFF', use_mesh_modifiers=True,
                             use_armature_deform_only=True, path_mode='STRIP', add_leaf_bones=False, bake_anim=False)
    for t in ("_BaseColor", "_Normal", "_MetalSmooth"):
        shutil.copy2(os.path.join(WORK, "tex", MAT + t + ".png"), os.path.join(TEXTURES, MAT + t + ".png"))
    log("export", path)


if __name__ == "__main__":
    stage = OPT.get("stage", "all")
    order = ["pose", "texture", "low", "rig"]   # --stage=view: only --render / --export on the saved rig
    for s in (order if stage == "all" else [] if stage == "view" else [stage]):
        {"pose": stage_pose, "texture": stage_texture, "low": stage_low, "rig": stage_rig}[s]()
    if "render" in OPT or "export" in OPT:
        if stage not in ("rig", "all"): bpy.ops.wm.open_mainfile(filepath=blender_file("rig"))
        if "render" in OPT:
            views = OPT["views"].split(",") if isinstance(OPT.get("views"), str) else list(SHOTS)
            render(views, int(OPT.get("samples", 32)))
        if "export" in OPT:
            export()
