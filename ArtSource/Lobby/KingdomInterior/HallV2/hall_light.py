"""The kingdom hall's light in Cycles (R1136): materials, the stage's board, and the lights in groups.

Used by hall_look.py (a picture from the lobby's camera, one layer a group, to choose the light) and hall_bake.py (the
same groups baked onto the hall). A group's light is neutral and of a round strength here; its colour and how much of
it are chosen when the groups are added up (MIX), so the light can be changed without rendering again.

Groups:
    vault   the sky through the glass vault            window  the sky's glow in the 16 side windows
    patch   the low sun through the side windows        rose    the sun through the great rose, onto the stage
    lamps   the eight wall lanterns                    alcove  a lamp behind the drapes' valance
    front   a wide soft light from the gate's end (the hall behind the camera is as bright as the hall in front)
"""
import math
import os

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
GROUPS = ["vault", "window", "patch", "rose", "lamps", "alcove", "front", "self"]


def lin(h):
    c = [((h >> s) & 255) / 255 for s in (16, 8, 0)]
    return tuple(v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4 for v in c)


# what the baked light bounces off: each class's mean colour (hall_textures.py's albedo means)
MEAN = {"blocks": 0xB09D8C, "stone": 0xB09D8C, "marble": 0xAF9C87, "carpet": 0x9E4128, "velvet": 0x961921, "gold": 0xE0AC4A, "wood": 0x5B351F,
        "window": 0x201C18, "lamp": 0x302418, "rose": 0x201810, "vault": 0x181C20, "passage": 0x302820, "lead": 0x302A24, "trim": 0xD9A648}
TEX = {"blocks": "HK_Blocks", "stone": "HK_Stone", "marble": "HK_Marble", "carpet": "HK_Carpet", "velvet": "HK_Velvet", "wood": "HK_Wood"}

# the lantern flames (hall_model.py prints them), Blender axes
FLAMES = [(-7.95, 9.023, 2.60), (7.95, 9.023, 2.60), (-8.278, .272, 5.533), (-8.278, -16.084, 5.533), (8.278, .272, 5.533), (8.278, -16.084, 5.533),
          (-8.45, -24.22, 4.899), (8.45, -24.22, 4.899)]
FLAME_SIZE = [1.0, 1.0, 1.93, 1.93, 1.93, 1.93, 1.54, 1.54]
WINDOWS = [-21.80, -18.55, -13.62, -10.37, -5.45, -2.19, 2.73, 5.99]   # their middles along the hall
SUN_ROSE = (7.0, 17.5)                                             # LobbyStage.Hall.Sunset.cs HallSunAzimuth, HallSunElevation
SUN_WINDOW = Vector((-.85, -.32, -.42)).normalized()               # WindowSunTravel, Unity's y and z swapped


def rose_travel():
    a, e = (math.radians(v) for v in SUN_ROSE)
    return -Vector((math.sin(a) * math.cos(e), math.cos(a) * math.cos(e), math.sin(e)))


# ---------------------------------------------------------------- materials
def _node(nt, kind, x, y, **kw):
    n = nt.nodes.new(kind)
    n.location = (x, y)
    for k, v in kw.items():
        setattr(n, k, v)
    return n


def _image(path, data=False):
    img = bpy.data.images.load(path, check_existing=True)
    img.colorspace_settings.name = "Non-Color" if data else "sRGB"
    img.alpha_mode = "CHANNEL_PACKED"
    return img


def full_material(name, tex, metal=0.0, rough=None, colour=None, tint=1.0):
    """The game's material: albedo with smoothness in alpha, the two-channel normal map with cavity in blue."""
    m = bpy.data.materials.new("HK " + name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    b.inputs["Metallic"].default_value = metal
    if tex is None:
        b.inputs["Base Color"].default_value = (*colour, 1)
        b.inputs["Roughness"].default_value = rough
        return m
    a = _node(nt, "ShaderNodeTexImage", -900, 200, image=_image(tex + "_Albedo.png"))
    r = _node(nt, "ShaderNodeMath", -400, 0, operation="SUBTRACT")
    r.inputs[0].default_value = 1
    nt.links.new(a.outputs["Alpha"], r.inputs[1])
    nt.links.new(a.outputs["Color"], b.inputs["Base Color"])
    nt.links.new(r.outputs[0], b.inputs["Roughness"])
    t = _node(nt, "ShaderNodeTexImage", -1300, -300, image=_image(tex + "_Normal.png", True))
    s = _node(nt, "ShaderNodeSeparateColor", -1050, -300)
    nt.links.new(t.outputs["Color"], s.inputs[0])
    sq = []
    for i in (0, 1):
        q = _node(nt, "ShaderNodeMath", -880, -300 - 160 * i, operation="MULTIPLY_ADD")
        q.inputs[1].default_value, q.inputs[2].default_value = 2, -1
        nt.links.new(s.outputs[i], q.inputs[0])
        p = _node(nt, "ShaderNodeMath", -720, -300 - 160 * i, operation="MULTIPLY")
        nt.links.new(q.outputs[0], p.inputs[0])
        nt.links.new(q.outputs[0], p.inputs[1])
        sq.append(p)
    add = _node(nt, "ShaderNodeMath", -560, -380, operation="ADD")
    nt.links.new(sq[0].outputs[0], add.inputs[0])
    nt.links.new(sq[1].outputs[0], add.inputs[1])
    one = _node(nt, "ShaderNodeMath", -420, -380, operation="SUBTRACT", use_clamp=True)
    one.inputs[0].default_value = 1
    nt.links.new(add.outputs[0], one.inputs[1])
    z = _node(nt, "ShaderNodeMath", -280, -380, operation="SQRT")
    nt.links.new(one.outputs[0], z.inputs[0])
    z2 = _node(nt, "ShaderNodeMath", -140, -380, operation="MULTIPLY_ADD")
    z2.inputs[1].default_value = z2.inputs[2].default_value = .5
    nt.links.new(z.outputs[0], z2.inputs[0])
    c = _node(nt, "ShaderNodeCombineColor", -140, -250)
    nt.links.new(s.outputs[0], c.inputs[0])
    nt.links.new(s.outputs[1], c.inputs[1])
    nt.links.new(z2.outputs[0], c.inputs[2])
    n = _node(nt, "ShaderNodeNormalMap", 20, -250, uv_map="UVMap")
    nt.links.new(c.outputs[0], n.inputs["Color"])
    nt.links.new(n.outputs[0], b.inputs["Normal"])
    return m


def flat_material(name, colour, metal=0.0, rough=.7):
    m = bpy.data.materials.new("HK " + name + " flat")
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*colour, 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    return m


def glow_material(name, path=None, colour=(1, 1, 1), strength=1.0):
    m = bpy.data.materials.new("HK " + name + " glow")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = _node(nt, "ShaderNodeOutputMaterial", 400, 0)
    e = _node(nt, "ShaderNodeEmission", 200, 0)
    e.inputs["Strength"].default_value = strength
    e.inputs["Color"].default_value = (*colour, 1)
    if path:
        t = _node(nt, "ShaderNodeTexImage", -100, 0, image=_image(path))
        nt.links.new(t.outputs["Color"], e.inputs["Color"])
    nt.links.new(e.outputs[0], out.inputs[0])
    return m


# ---------------------------------------------------------------- the stage (LobbyStage.Hall.Board.cs), roughly
def board(col, textured=True):
    def box(name, x0, x1, y0, y1, z0, z1, mat):
        me = bpy.data.meshes.new(name)
        v = [(x, y, z) for z in (z0, z1) for y in (y0, y1) for x in (x0, x1)]
        me.from_pydata(v, [], [(0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)])
        me.materials.append(mat)
        o = bpy.data.objects.new(name, me)
        col.objects.link(o)
        return o
    c = -4.45
    gold = flat_material("board gold", lin(0xE3B04B), 1, .22)
    box("BD stage", -3.24, 3.24, c - 3.24, c + 3.24, 0, .26, flat_material("board stage", lin(0x6E2616), 0, .3))
    box("BD frame", -3.12, 3.12, c - 3.12, c + 3.12, .26, .40, flat_material("board frame", lin(0x8A3420), 0, .2))
    wood = [flat_material("maple", lin(0xE0AC6A), 0, .30), flat_material("walnut", lin(0x96502A), 0, .28)]
    q = 5.76 / 8
    for i in range(8):
        for j in range(8):
            box("BD sq", -2.88 + i * q, -2.88 + (i + 1) * q, c - 2.88 + j * q, c - 2.88 + (j + 1) * q, .40, .405, wood[(i + j) % 2])
    for s in (-1, 1):
        box("BD line", -2.95, 2.95, c + s * 2.93 - .02, c + s * 2.93 + .02, .40, .412, gold)
        box("BD line", s * 2.93 - .02, s * 2.93 + .02, c - 2.95, c + 2.95, .40, .412, gold)
        for z, h in ((.388, 3.12), (.24, 3.24), (.025, 3.24)):
            box("BD trim", -h - .0175, h + .0175, c + s * h - .0175, c + s * h + .0175, z - .015, z + .015, gold)
            box("BD trim", s * h - .0175, s * h + .0175, c - h - .0175, c + h + .0175, z - .015, z + .015, gold)


def armillary(col, path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    gold = flat_material("arm gold", lin(0xE8B54E), 1, .2)
    kinds = {"Ebony": flat_material("arm ebony", lin(0x15100D), 0, .1), "Ruby": flat_material("arm ruby", lin(0x9E0F22), 0, .1), "Stone": flat_material("arm stone", lin(0xB29C89), 0, .75)}
    for o in set(bpy.data.objects) - before:
        for c in list(o.users_collection):
            c.objects.unlink(o)
        col.objects.link(o)
        o.name = "ARM " + o.name
        if o.type == "MESH":
            for i, m in enumerate(o.data.materials):
                o.data.materials[i] = next((v for k, v in kinds.items() if m and m.name.startswith(k)), gold)


# ---------------------------------------------------------------- the lights
def _collection(name):
    c = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(c)
    return c


def _let_through(lamp, objs):
    """The lamp's light passes these objects and is stopped by all others."""
    c = bpy.data.collections.new("through " + lamp.name)
    for o in objs:
        c.objects.link(o)
    lamp.light_linking.blocker_collection = c
    for i in range(len(c.objects)):
        c.collection_objects[i].light_linking.link_state = "EXCLUDE"


def lights(vl, only=None, alcove_top=2.42):
    """The lamps, each in its light group. only: just these groups (hall_bake.py renders one at a time)."""
    want = lambda g: only is None or g in only
    if vl is not None:
        for g in GROUPS:
            if want(g):
                vl.lightgroups.add(name=g)
    col = _collection("Lights")
    ob = bpy.data.objects
    window, rose, vault = ob["Window Glass"], ob["Rose Glass"], ob["Vault Glass"]
    out = []

    def put(o, group):
        col.objects.link(o) if not o.users_collection else None
        o["group"] = group
        o.lightgroup = group if vl is not None else ""
        out.append(o)
        return o

    def glowing_copy(src, group, strength, push):
        """The glass as a lamp: a copy just inside it that only lights (the camera and the mirrors see the glass)."""
        me = src.data.copy()
        me.materials.clear()
        me.materials.append(glow_material("lamp " + group, None, (1, 1, 1), strength))
        o = bpy.data.objects.new("LAMP " + group, me)
        o.matrix_world = src.matrix_world.copy() if hasattr(src.matrix_world, "copy") else src.matrix_world
        n = len(me.vertices)
        co = np.empty(n * 3, np.float32)
        me.vertices.foreach_get("co", co)
        co = push(co.reshape(-1, 3))
        me.vertices.foreach_set("co", co.ravel())
        me.update()
        o.visible_camera = o.visible_glossy = o.visible_shadow = False
        for m in me.materials:
            m.cycles.emission_sampling = "FRONT_BACK"
        return put(o, group)

    if want("vault"):
        glowing_copy(vault, "vault", 1.0, lambda c: c * np.array([.985, 1, .995], np.float32) - np.array([0, 0, .05], np.float32))
    if want("window"):
        # a sheet of light on the wall's face, so that the leads in front of the glass stay dark against it
        for i, (s, y) in enumerate((s, y) for s in (-1, 1) for y in WINDOWS):
            d = bpy.data.lights.new("Window %d" % i, "AREA")
            d.shape, d.size, d.size_y, d.energy = "RECTANGLE", 1.36, 4.6, math.pi * 1.36 * 4.6
            o = bpy.data.objects.new(d.name, d)
            o.matrix_world = Matrix.Translation((s * 9.495, y, 4.28)) @ Vector((-s, 0, 0)).to_track_quat("-Z", "Y").to_matrix().to_4x4()
            o.visible_camera = o.visible_glossy = False
            put(o, "window")

    def sun(name, group, travel, degrees, through):
        d = bpy.data.lights.new(name, "SUN")
        d.energy, d.angle = math.pi, math.radians(degrees)
        o = bpy.data.objects.new(name, d)
        o.matrix_world = Matrix.Translation((0, 0, 20)) @ travel.to_track_quat("-Z", "Y").to_matrix().to_4x4()
        put(o, group)
        _let_through(o, through)
        return o

    if want("patch"):
        sun("Sun side windows", "patch", SUN_WINDOW, 1.1, [window])
    if want("rose"):
        sun("Sun great rose", "rose", rose_travel(), .8, [rose])
    if want("lamps"):
        lamp = ob["Lantern Glass"]
        for i, (p, k) in enumerate(zip(FLAMES, FLAME_SIZE)):
            d = bpy.data.lights.new("Flame %d" % i, "POINT")
            d.energy = 4 * math.pi ** 2 * k                        # 1 on white stone a metre away, more from the big ones
            d.shadow_soft_size = .035 * k
            o = bpy.data.objects.new(d.name, d)
            o.location = p
            put(o, "lamps")
            _let_through(o, [lamp])
    if want("alcove"):
        d = bpy.data.lights.new("Alcove", "AREA")
        d.shape, d.size, d.size_y, d.energy = "RECTANGLE", 2.6, .25, math.pi * 2.6 * .25 * 4
        o = bpy.data.objects.new("Alcove", d)
        o.location = (0, 11.55, alcove_top)
        o.visible_camera = o.visible_glossy = False
        put(o, "alcove")
    if want("front"):
        d = bpy.data.lights.new("Front", "AREA")
        d.shape, d.size, d.size_y, d.energy = "RECTANGLE", 15, 6, math.pi * 15 * 6
        o = bpy.data.objects.new("Front", d)
        o.matrix_world = Matrix.Translation((0, -23.5, 5.5)) @ Vector((0, 1, -.06)).to_track_quat("-Z", "Z").to_matrix().to_4x4()
        o.visible_camera = o.visible_glossy = False
        put(o, "front")
    return out


def dress(textures, full):
    """Each hall mesh's materials by its faces' class. full: the game's textures; else the mean colours (bakes)."""
    names = ["blocks", "stone", "marble", "carpet", "velvet", "gold", "wood", "window", "lamp", "rose", "vault", "passage", "lead", "trim"]
    mats = []
    for n in names:
        t = os.path.join(textures, TEX.get(n, ""))
        if n == "window":
            m = glow_material(n, os.path.join(textures, "HK_Window.png")) if full else flat_material(n, lin(MEAN[n]))
        elif n == "rose":
            m = glow_material(n, os.path.join(textures, "HK_Rose.png")) if full else flat_material(n, lin(MEAN[n]))
        elif n == "lamp":
            m = glow_material(n, None, lin(0xFFC070), 1.0) if full else flat_material(n, lin(MEAN[n]))
        elif n == "vault":
            m = glow_material(n, None, lin(0xC8D8EE), 1.0) if full else flat_material(n, lin(MEAN[n]))
        elif n in TEX and full:
            m = full_material(n, t)
        elif n in ("gold", "trim"):
            m = flat_material(n, lin(MEAN[n]), 1 if n == "gold" else .6, .24 if n == "gold" else .45)
        else:
            m = flat_material(n, lin(MEAN[n]), 0, .16 if n == "marble" else .8)
        mats.append(m)
    root = bpy.data.collections["Stair End"] if "Stair End" in bpy.data.collections else None
    objs = [o for o in bpy.data.objects if o.type == "MESH" and "cls" in o.data.attributes]
    for o in objs:
        me = o.data
        cls = np.empty(len(me.polygons), np.int32)
        me.attributes["cls"].data.foreach_get("value", cls)
        used = np.unique(cls)
        me.materials.clear()
        for c in used:
            me.materials.append(mats[c])
        me.polygons.foreach_set("material_index", np.searchsorted(used, cls).astype(np.int32))
        me.update()
        if any(names[c] in ("window", "rose", "lamp", "vault") for c in used):
            o.visible_diffuse = False                              # seen, but it lights through its lamp copy only
            o.lightgroup = "self" if full else ""
    return objs
