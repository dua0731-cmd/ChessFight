"""ip_sky_santa.py - Santa, Rudolph and the sleigh that fly over the royal ice pond (R1120, 2026-12-25, the user: "얼음 연못에
산타랑 루돌프 루돌프 썰매가 하늘에서 움직이면서 무지개 다리를 만들면서 그 연출을 하고 싶은데"). The models are the user's own from Tripo
(santa/tripo/, made after the sheets IP_N01 - N03); here they are made lighter, given bones and written out.

    blender -b --factory-startup --python ip_sky_santa.py -- model rig stills export

model   the Tripo mesh, turned to face -y, in metres, collapsed to TRIS triangles with its own uvs and painting
rig     bones and weights (Rudolph and Santa; the sleigh is one stiff piece with two sockets for the traces)
stills  the whole team in the poses of RoyalIcePondSanta.cs (fly, wave: the same sums), santa/stills/
export  Resources/RoyalIcePond/Models/Sky/ip_sky_<part>.fbx + LOD/<part>_LOD1.fbx, textures to Art/RoyalIcePond/Sky/
No clips: the bones are turned by sums of the obstacle clock in Unity, so every PC sees the same.
A bone is turned in the model's own frame (carried by its parent): pitch takes forward to up, yaw forward to right, roll up to
right. The same words mean the same turn in Unity, whatever the FBX does to the axes.
"""
import math, os, sys
import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT = os.environ.get("IP_SKY_OUT", ROOT)          # another project folder to write the assets to (a draft)
SRC, WORK, STILLS = (os.path.join(HERE, "santa", d) for d in ("tripo", "blend", "stills"))
MODELS = "Assets/Resources/RoyalIcePond/Models/Sky"
MATERIALS = "Assets/Resources/RoyalIcePond/Materials"
ART = "Assets/Art/RoyalIcePond/Sky"
NAMES = {"santa": "IP_SkySanta", "reindeer": "IP_SkyReindeer", "sleigh": "IP_SkySleigh"}
SHINE = {"santa": .45, "reindeer": .45, "sleigh": .8}   # of the painting's own smoothness: toys' plastic would flash in the sky

#            metres a Tripo unit, near and far triangles, turned from -x to -y
PARTS = {"santa": (4.2, 14000, 5000, False), "reindeer": (4.8, 14000, 5000, True), "sleigh": (6.5, 18000, 6000, True)}

# bones in Tripo units after the turn: name, parent, head, tail (sockets "at_": no weights, for the reins and the glow)
SANTA = [
    ("hips", None, (0, 0, .36), (0, 0, .45)), ("spine", "hips", (0, 0, .45), (0, 0, .56)), ("chest", "spine", (0, 0, .56), (0, 0, .67)),
    ("head", "chest", (0, 0, .68), (0, 0, .92)), ("hat1", "head", (.13, .04, .93), (.195, .037, .865)), ("hat2", "hat1", (.195, .037, .865), (.22, .035, .78)),
]
for s, x in (("l", 1), ("r", -1)):
    SANTA += [("arm_" + s, "chest", (.12 * x, 0, .62), (.225 * x, -.012, .545)), ("fore_" + s, "arm_" + s, (.225 * x, -.012, .545), (.325 * x, -.03, .47)),
              ("hand_" + s, "fore_" + s, (.325 * x, -.03, .47), (.44 * x, -.058, .39)), ("at_hand_" + s, "hand_" + s, (.39 * x, -.05, .42), (.39 * x, -.07, .42)),
              ("thigh_" + s, "hips", (.1 * x, 0, .34), (.1 * x, -.004, .205)), ("shin_" + s, "thigh_" + s, (.1 * x, -.004, .205), (.11 * x, .004, .07)),
              ("foot_" + s, "shin_" + s, (.11 * x, .004, .07), (.11 * x, -.13, .03))]
DEER = [
    ("hips", None, (.0, .2, .51), (.0, .03, .5)), ("chest", "hips", (.0, .03, .5), (.0, -.2, .51)),
    ("neck1", "chest", (.0, -.23, .56), (.0, -.27, .67)), ("neck2", "neck1", (.0, -.27, .67), (.0, -.285, .77)), ("head", "neck2", (.0, -.285, .77), (.06, -.47, .765)),
    ("ear_l", "head", (.085, -.255, .845), (.175, -.235, .865)), ("ear_r", "head", (-.075, -.26, .845), (-.145, -.25, .865)),
    ("tail", "hips", (.015, .265, .545), (.02, .48, .57)), ("at_nose", "head", (.066, -.475, .765), (.066, -.5, .765)),
]
for s, f, h in (("l", ((.066, -.19, .45), (.069, -.198, .265), (.088, -.193, .1), (.095, -.25, .02)), ((.085, .15, .47), (.103, .232, .285), (.134, .238, .1), (.142, .18, .02))),
                ("r", ((-.08, -.19, .45), (-.108, -.214, .265), (-.128, -.215, .1), (-.133, -.27, .02)), ((-.085, .14, .47), (-.106, .205, .285), (-.138, .203, .1), (-.144, .145, .02)))):
    for w, p, up in (("f", f, "chest"), ("h", h, "hips")):
        DEER += [("%s_up_%s" % (w, s), up, p[0], p[1]), ("%s_low_%s" % (w, s), "%s_up_%s" % (w, s), p[1], p[2]), ("%s_hoof_%s" % (w, s), "%s_low_%s" % (w, s), p[2], p[3])]
    x = 1 if s == "l" else -1
    DEER += [("at_ring_" + s, "chest", (.143 * x, -.065, .47), (.143 * x, -.04, .47)), ("at_collar_" + s, "neck1", (.1 * x, -.19, .6), (.1 * x, -.17, .6))]
SLEIGH = [("root", None, (0, 0, .3), (0, -.1, .3))] + [("at_front_" + s, "root", (.17 * x, -.378, .36), (.17 * x, -.4, .36)) for s, x in (("l", 1), ("r", -1))]
BONES = {"santa": SANTA, "reindeer": DEER, "sleigh": SLEIGH}
SIZE = 1024                      # the textures' pixels
SEAT = (0, -.055, .335)          # the sleigh's: where Santa's hips are (Tripo units of the sleigh)


def log(*a):
    print("##", *a, flush=True)


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def coords(me):
    c = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", c)
    return c.reshape(-1, 3)


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def material(part):
    m = bpy.data.materials.new("IP | sky " + part)
    m.use_nodes = True
    nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    for key, sock in (("basecolor", "Base Color"), ("roughness", "Roughness"), ("metallic", "Metallic"), ("normal", "Normal")):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(os.path.join(SRC, part, "%s_%s.jpg" % (part, key)))
        out = t.outputs[0]
        if key != "basecolor":
            t.image.colorspace_settings.name = "Non-Color"
        if key == "normal":
            n = nt.nodes.new("ShaderNodeNormalMap")
            nt.links.new(out, n.inputs["Color"])
            out = n.outputs[0]
        nt.links.new(out, b.inputs[sock])
        if key == "basecolor":
            nt.nodes.active = t
    return m


def blend(name):
    return os.path.join(WORK, name + ".blend")


def collapse(ob, target):
    d = ob.modifiers.new("fewer", "DECIMATE")
    d.ratio = target / tris(ob)
    d.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = ob
    while ob.modifiers[0] != d:
        bpy.ops.object.modifier_move_up(modifier=d.name)
    bpy.ops.object.modifier_apply(modifier=d.name)


def stage_model():
    os.makedirs(WORK, exist_ok=True)
    for part, (k, near, _far, turn) in PARTS.items():
        fresh()
        bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, part, part + ".fbx"))
        ob = next(o for o in bpy.data.objects if o.type == "MESH")
        ob.name = ob.data.name = "ip sky " + part
        c = coords(ob.data)
        if turn:
            c = np.stack([-c[:, 1], c[:, 0], c[:, 2]], 1)
        ob.data.vertices.foreach_set("co", (c * k).ravel())
        ob.data.update()
        ob.data.materials.clear()
        ob.data.materials.append(material(part))
        was = tris(ob)
        collapse(ob, near)
        for p in ob.data.polygons:
            p.use_smooth = True
        log(part, "triangles", was, "->", tris(ob), "size", np.round(np.ptp(coords(ob.data), 0), 2))
        bpy.ops.wm.save_as_mainfile(filepath=blend(part + "_model"))


def put(ob, idx, group, w):
    g = ob.vertex_groups.get(group) or ob.vertex_groups.new(name=group)
    g.add([int(i) for i in idx], float(w), "REPLACE")


def only(ob, idx, group):
    idx = [int(i) for i in idx]
    for g in ob.vertex_groups:
        g.remove(idx)
    put(ob, idx, group, 1.0)


def stage_rig():
    for part, (k, _near, _far, _turn) in PARTS.items():
        bpy.ops.wm.open_mainfile(filepath=blend(part + "_model"))
        ob = bpy.data.objects["ip sky " + part]
        arm = bpy.data.objects.new("ip sky %s rig" % part, bpy.data.armatures.new("ip sky %s rig" % part))
        bpy.context.scene.collection.objects.link(arm)
        bpy.context.view_layer.objects.active = arm
        bpy.ops.object.mode_set(mode="EDIT")
        for name, parent, a, b in BONES[part]:
            e = arm.data.edit_bones.new(name)
            e.head, e.tail = Vector(a) * k, Vector(b) * k
            if parent:
                e.parent = arm.data.edit_bones[parent]
        bpy.ops.object.mode_set(mode="OBJECT")
        for b in arm.data.bones:
            b.use_deform = not b.name.startswith("at_")
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True)
        arm.select_set(True)
        bpy.context.view_layer.objects.active = arm
        if part == "sleigh":
            ob.parent = arm
            ob.modifiers.new("Armature", "ARMATURE").object = arm
            put(ob, range(len(ob.data.vertices)), "root", 1)
        else:
            bpy.ops.object.parent_set(type="ARMATURE_AUTO")
        c = coords(ob.data) / k
        x, y, z = c.T
        if part == "santa":
            hat = (x > .125) & (z > .74) & (np.hypot(x - .215, z - .825) < .075)
            head = ((z > .695) | ((z > .642) & (y < -.1) & (np.abs(x) < .13))) & ~hat
            tip = (x > .10) & (z > .8) & (y > -.03) & (x + z > 1.055) & ~hat          # the hat's cone, coming away from the head
            only(ob, np.nonzero(head)[0], "head")
            for i in np.nonzero(tip)[0]:
                w = min(1, max(0, (x[i] + z[i] - 1.055) / .035))
                put(ob, [i], "head", 1 - w)
                put(ob, [i], "hat1", w)
            only(ob, np.nonzero(hat)[0], "hat2")
        elif part == "reindeer":
            skull = (z > .8) & (y < -.2)
            only(ob, np.nonzero(skull & ~((np.abs(x - .01) > .085) & (z < .905) & (y > -.31)))[0], "head")
        free = [v.index for v in ob.data.vertices if sum(g.weight for g in v.groups) < 1e-3]
        for i in free:                                                                  # what the heat did not reach: the nearest bone
            p = Vector(c[i])
            near = min((b for b in BONES[part] if not b[0].startswith("at_")), key=lambda b: ((Vector(b[2]) + Vector(b[3])) / 2 - p).length)
            put(ob, [i], near[0], 1)
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.vertex_group_limit_total(limit=4)
        bpy.ops.object.vertex_group_normalize_all(lock_active=False)
        log(part, "bones", len(arm.data.bones), "without heat", len(free))
        bpy.ops.wm.save_as_mainfile(filepath=blend(part + "_rig"))


# ------------------------------------------------------------------ the poses: RoyalIcePondSanta.cs has the same sums

def s_(turns):
    return math.sin(2 * math.pi * turns)


def deer_pose(p):
    """p: the stride (turns). {bone: (pitch, yaw, roll) degrees}"""
    d = {"hips": (3.5 * s_(p + .1), 0, 0), "chest": (-6 * s_(p + .1), 0, 0), "neck1": (-6 + 5 * s_(p + .22), 0, 0), "neck2": (-4 + 3 * s_(p + .27), 6, 0),
         "head": (4 - 5 * s_(p + .24), 7, 0), "tail": (14 + 9 * s_(p + .5), 6 * s_(p * .5), 0),
         "ear_l": (0, -8 - 6 * s_(p + .3), 0), "ear_r": (0, 8 + 6 * s_(p + .3), 0)}
    for side, lag in (("l", 0.0), ("r", .09)):
        q = p - lag
        d["f_up_" + side] = (16 + 40 * s_(q), 0, 0)
        d["f_low_" + side] = (-34 - 36 * s_(q + .17), 0, 0)
        d["f_hoof_" + side] = (-20 - 22 * s_(q + .1), 0, 0)
        d["h_up_" + side] = (-8 + 32 * s_(q + .42), 0, 0)
        d["h_low_" + side] = (6 + 24 * s_(q + .30), 0, 0)
        d["h_hoof_" + side] = (-14 - 18 * s_(q + .2), 0, 0)
    return d


def santa_pose(t, wave):
    """t: seconds; wave 0..1: the right arm up and waving, else both hands on the reins."""
    j = s_(t * 1.25)                                          # the ride's jolt, Rudolph's stride
    d = {"hips": (4, 0, 0), "spine": (-3 + 1.5 * j, 0, 2 * s_(t * .3)), "chest": (-2 + 1.5 * j, 8 * wave, -4 * wave),
         "head": (2 - 2 * j, 24 * wave + 5 * s_(t * .175) * (1 - wave), 6 * wave), "hat1": (0, 0, -8 + 6 * s_(t * 1.25 + .2)), "hat2": (26 + 10 * s_(t * 1.25 + .35), 0, 10 * s_(t * .9))}
    for side, m in (("l", -1), ("r", 1)):
        w = wave if side == "r" else 0
        rein = (6 * j, 0, 0)
        d["arm_" + side] = tuple(a * (1 - w) + b * w for a, b in zip((14 + rein[0], -52 * m, -14 * m), (6, 0, -66 * m)))
        d["fore_" + side] = tuple(a * (1 - w) + b * w for a, b in zip((22, -34 * m, 0), (0, 0, (-38 - 24 * s_(t * 1.6)) * m)))
        d["hand_" + side] = tuple(a * (1 - w) + b * w for a, b in zip((0, 0, 0), (0, 0, -14 * s_(t * 1.6 - .12) * m)))
        d["thigh_" + side] = (74, 9 * m, 0)
        d["shin_" + side] = (-58, 0, 0)
        d["foot_" + side] = (6, 0, 0)
    return d


F, U, R = Vector((0, -1, 0)), Vector((0, 0, 1)), Vector((-1, 0, 0))


def turn(pyr):
    pitch, yaw, roll = (math.radians(a) for a in pyr)
    return Quaternion(F.cross(R), yaw) @ Quaternion(F.cross(U), pitch) @ Quaternion(U.cross(R), roll)


def pose(arm, d):
    for b in arm.pose.bones:
        rest = b.bone.matrix_local.to_quaternion()
        b.rotation_mode = "QUATERNION"
        b.rotation_quaternion = rest.inverted() @ turn(d.get(b.name, (0, 0, 0))) @ rest


def bring(part):
    with bpy.data.libraries.load(blend(part + "_rig")) as (a, b):
        b.objects = list(a.objects)
    arm = None
    for o in b.objects:
        bpy.context.scene.collection.objects.link(o)
        if o.type == "ARMATURE":
            arm = o
    return arm


def team():
    fresh()
    sleigh, deer, santa = bring("sleigh"), bring("reindeer"), bring("santa")
    ks, kr, kn = (PARTS[p][0] for p in ("sleigh", "reindeer", "santa"))
    deer.location = (0, -7.6, .3)
    santa.location = Vector(SEAT) * ks - Vector((0, 0, .36)) * kn
    return sleigh, deer, santa


def stage_stills():
    os.makedirs(STILLS, exist_ok=True)
    sleigh, deer, santa = team()
    s = bpy.context.scene
    s.render.engine = "BLENDER_WORKBENCH"
    s.display.shading.light = "STUDIO"
    s.display.shading.color_type = "TEXTURE"
    s.display.shading.show_cavity = True
    s.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("w")
    s.world = w
    w.color = (.55, .72, .9)
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c"))
    s.collection.objects.link(cam)
    s.camera = cam
    cam.data.type = "ORTHO"
    s.render.resolution_x, s.render.resolution_y = 960, 540

    def shoot(name, eye, at, width):
        eye, at = Vector(eye), Vector(at)
        cam.location = eye
        cam.rotation_euler = (at - eye).to_track_quat("-Z", "Y").to_euler()
        cam.data.ortho_scale = width
        s.render.filepath = os.path.join(STILLS, "sky_%s.png" % name)
        bpy.ops.render.render(write_still=True)

    for i in range(6):
        pose(deer, deer_pose(i / 6))
        pose(santa, santa_pose(i / 6 / 1.25, 0))
        shoot("a_stride_%d" % i, (30, -6, 6), (0, -3.6, 2.4), 16)
    pose(deer, deer_pose(.15))
    for name, wave, t in (("reins", 0, 0), ("wave", 1, .3)):
        pose(santa, santa_pose(t, wave))
        shoot("b_%s_front" % name, (-9, -14, 6), (0, -.4, 3.2), 8)
        shoot("b_%s_side" % name, (14, -3, 5), (0, -.4, 3.2), 8)
        shoot("b_%s_back" % name, (8, 12, 8), (0, -.4, 3.2), 8)
    shoot("c_front", (-12, -24, 5), (0, -4, 2.6), 14)
    shoot("c_below", (-14, -12, -9), (0, -3.6, 2.4), 16)
    shoot("c_deer", (-8, -18, 3), (0, -7.6, 2.8), 7)


def fbx_meta(guid):
    """An FBX with bones and no takes (a rig type of None would bring it in without its skin); its material comes from RoyalIcePondSanta.cs."""
    with open(os.path.join(ROOT, "Assets/Resources/RoyalMenagerie/Animals/RM_A_Kangaroo.fbx.meta"), encoding="utf-8") as f:
        lines = f.read().split("\n")
    lines[1] = "guid: " + guid
    text = "\n".join(lines)
    for a, b in (("importAnimation: 1", "importAnimation: 0"), ("materialImportMode: 2", "materialImportMode: 0"),
                 ("importBlendShapes: 1", "importBlendShapes: 0"), ("importCameras: 1", "importCameras: 0"), ("importLights: 1", "importLights: 0")):
        if a not in text:
            raise RuntimeError("the FBX .meta has no " + a)
        text = text.replace(a, b)
    return text


def write_fbx(rel, arm, ob):
    path = os.path.join(OUT, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y", use_mesh_modifiers=False,
                             mesh_smooth_type="FACE", add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
                             use_armature_deform_only=False, bake_anim=False, path_mode="STRIP")
    log(rel, "triangles", tris(ob), "KB", os.path.getsize(path) // 1024)


def stage_export():
    sys.path.insert(0, os.path.join(HERE, "..", "CarriageYardModels", "textures"))
    import rcy_unity_materials as ru
    ru.ROOT = OUT

    def meta(rel, text):
        if not os.path.exists(os.path.join(OUT, rel + ".meta")):
            ru.write(rel + ".meta", text)

    for rel in (MODELS, MODELS + "/LOD", MATERIALS, ART):
        os.makedirs(os.path.join(OUT, rel), exist_ok=True)
        if not os.path.exists(os.path.join(ROOT, rel + ".meta")):
            ru.folder_meta(rel)
    for part, (_k, _near, far, _turn) in PARTS.items():
        bpy.ops.wm.open_mainfile(filepath=blend(part + "_rig"))
        ob, arm = bpy.data.objects["ip sky " + part], bpy.data.objects["ip sky %s rig" % part]
        rel = "%s/ip_sky_%s.fbx" % (MODELS, part)
        write_fbx(rel, arm, ob)
        meta(rel, fbx_meta(ru.guid(rel)))
        collapse(ob, far)
        bpy.context.view_layer.objects.active = ob
        ob.select_set(True)
        bpy.ops.object.vertex_group_limit_total(limit=4)
        bpy.ops.object.vertex_group_normalize_all(lock_active=False)
        rel = "%s/LOD/ip_sky_%s_LOD1.fbx" % (MODELS, part)
        write_fbx(rel, arm, ob)
        meta(rel, fbx_meta(ru.guid(rel)))

        px = {}
        for key in ("basecolor", "normal", "roughness", "metallic"):
            img = bpy.data.images.load(os.path.join(SRC, part, "%s_%s.jpg" % (part, key)))
            img.colorspace_settings.name = "Non-Color"                 # the file's own numbers, whatever they mean
            img.scale(SIZE, SIZE)
            px[key] = np.array(img.pixels[:], dtype=np.float32).reshape(SIZE, SIZE, -1)
        smooth = np.clip((1 - px["roughness"][..., 0]) * SHINE[part], 0, 1)

        def save(kind, rgb, alpha):
            im = bpy.data.images.new(kind, SIZE, SIZE, alpha=alpha is not None)
            im.colorspace_settings.name = "Non-Color"
            im.alpha_mode = "CHANNEL_PACKED"
            a = np.ones((SIZE, SIZE, 4), np.float32)
            a[..., :3] = rgb
            if alpha is not None:
                a[..., 3] = alpha
            im.pixels[:] = a.ravel()
            rel = "%s/%s_%s.png" % (ART, NAMES[part], kind)
            im.filepath_raw = os.path.join(OUT, rel)
            im.file_format = "PNG"
            im.save()
            g = ru.guid(rel)
            text = ru.texture_meta(g, kind == "Normal", SIZE)
            if kind == "Metal":
                text = text.replace("sRGBTexture: 1", "sRGBTexture: 0")
            meta(rel, text)
            return g

        ga, gn = save("Albedo", px["basecolor"][..., :3], smooth), save("Normal", px["normal"][..., :3], None)
        mat = ru.material(NAMES[part], ga, gn, 1, 0)
        if part == "sleigh":                                             # its gilding
            gm = save("Metal", np.repeat(px["metallic"][..., :1] * .75, 3, 2), smooth)
            mat = mat.replace(ru.tex_env("_MetallicGlossMap"), ru.tex_env("_MetallicGlossMap", gm, 1))
            mat = mat.replace("  - _NORMALMAP\n  - _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A\n", "  - _METALLICSPECGLOSSMAP\n  - _NORMALMAP\n")
            mat = mat.replace("_SmoothnessTextureChannel: 1", "_SmoothnessTextureChannel: 0")
            if gm not in mat or "_METALLICSPECGLOSSMAP" not in mat:
                raise RuntimeError("the sleigh's metal map did not go in")
        rel = "%s/%s.mat" % (MATERIALS, NAMES[part])
        ru.write(rel, mat)
        meta(rel, "fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n  userData: \n"
                  "  assetBundleName: \n  assetBundleVariant: \n" % ru.guid(rel))


if __name__ == "__main__":
    for a in sys.argv[sys.argv.index("--") + 1:]:
        globals()["stage_" + a]()
