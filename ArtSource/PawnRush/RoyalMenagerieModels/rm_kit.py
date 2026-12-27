"""Royal menagerie modelling kit (R1121, 2026-12-21: "확정, 시험 한 점" after the material swatches).

    import sys; sys.path.insert(0, r"<this folder>"); import rm_kit as k

The clock tower's ct_kit.py (itself the kitchen's and the portrait gallery's pg_kit.py) with the menagerie's slots and
paths: shapes (lathe, prism, sweep, bevel, join), metre UVs (surface_uvs), stills (still_setup, aim, compare) are
pg_kit's, unchanged.

  - SLOTS / slot(): "RM | stone" ... -> the library of rm_textures.py (RM_*: baked from the sheet RM_T1, 12-21).
    preview_materials() puts the baked tiles on the slots for stills, as Unity will draw them.
  - neutral_light(sc): the sheets' white studio for compare stills.
  - sheet("A03"), CONCEPT (A2, the playful feeding day the user picked), at() (Unity -> Blender).
  - export(): to Resources/RoyalMenagerie/Models/<zone>/ (+ LOD1 halves when they exist).

Axes: the builder's section frame (RoyalMenagerieBuilder: x east, y up, z north, metres; the cage's middle (0, 0, 54))
-> Blender (x, z up, y north): Blender (x, y, z) = Unity (x, z, y). A model hung on a built object is written in that
object's frame: Blender x = its local x, Blender y = its local z, Blender z = its local y. Walking faces and colliders
stay the builder's - a model is a picture only.
"""
import json, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "PortraitGalleryModels"))
import pg_kit as _pg   # noqa: E402
from pg_kit import (bevel, lathe, prism, sweep, new_object, join, tris, apply_modifiers, surface_uvs,  # noqa: E402,F401
                    still_setup, aim, compare, C)
import bpy   # noqa: E402

_lin = _pg._lin
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
LIB = os.path.join(HERE, "textures", "library")
REFS = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalMenagerieAssets", "AssetRefs")
CONCEPT = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalMenagerieConcept", "RM_A2_playful_feeding_day.png")
BUILDER = os.path.join(ROOT, "Assets", "Scripts", "PawnRush", "RoyalMenagerieBuilder.cs")

# slot -> (library material in Unity, preview colour (linear, read off RM_T1), metallic, roughness)
SLOTS = {
    "RM | stone": ("RM_Stone", _lin("#F6D7B4"), 0.0, .8),       # pale cream kerbs, panels, footings
    "RM | paving": ("RM_Paving", _lin("#F2CCC0"), 0.0, .7),     # pink-cream slabs
    "RM | iron": ("RM_Iron", _lin("#E0E2EE"), .3, .2),          # white-painted iron: dome ribs, rails
    "RM | gold": ("RM_Gold", _lin("#F3BB37"), 1.0, .2),         # balls, caps, hubs, bands
    "RM | wood": ("RM_Wood", _lin("#ED9D48"), 0.0, .6),         # honey wood: winches, lattice, bridge, troughs
    "RM | walnut": ("RM_Walnut", _lin("#8B4B2A"), 0.0, .55),
    "RM | marble": ("RM_Marble", _lin("#F5E1CC"), 0.0, .25),
    "RM | stripes": ("RM_Stripes", _lin("#FBDED8"), 0.0, .3),   # candy posts (around-UV: the spiral)
    "RM | mint": ("RM_Mint", _lin("#AAE2C3"), 0.0, .5),
    "RM | lavender": ("RM_Lavender", _lin("#D4BCED"), 0.0, .5),
    "RM | grass": ("RM_Grass", _lin("#74960A"), 0.0, .9),
    "RM | sand": ("RM_Sand", _lin("#F7C276"), 0.0, .9),
    "RM | earth": ("RM_Earth", _lin("#EDB370"), 0.0, .88),
    "RM | rope": ("RM_Rope", _lin("#E1A560"), 0.0, .85),
    "RM | bronze": ("RM_Bronze", _lin("#BB7736"), 1.0, .35),
    # colour-only (no library tile; rm_unity_materials.py writes a plain URP Lit)
    "RM | meat": ("RM_Meat", _lin("#C9404A"), 0.0, .55),       # the meat lumps' flesh (12-21, sheet A03; rm_textures RM_Meat)
    "RM | hay": ("RM_Hay", _lin("#E8C050"), 0.0, .8),
    "RM | straw": ("RM_Straw", _lin("#DDB36C"), 0.0, .85),     # the hay store's bales (12-27, rm_textures RM_Straw)
    "RM | inset": ("RM_Inset", _lin("#F0BDB5"), 0.0, .3),       # the gate pillars' pink marble insets (12-21, sheet A01)
    "RM | leaf": ("RM_Leaf", _lin("#6FBF2C"), 0.0, .35),        # glossy plain leaf green: reeds, lily pads (12-21, sheet A05)
    "RM | rock": ("RM_Rock", _lin("#EDC59E"), 0.0, .75),        # peach sandstone boulders (12-21, sheet A07)
    "RM | gilt": ("RM_Gilt", _lin("#F3BB37"), 1.0, .18),        # smooth gold for domes and caps (12-21, sheets A06 · A01)
    "RM | carpet": ("RM_Carpet", _lin("#C23A48"), 0.0, .85),    # the red carpets (12-21; a plain colour until a velvet tile is baked)
    "RM | saddle": ("RM_Saddle", _lin("#A8303C"), 0.0, .72),    # the wall elephant's saddle cloth: velvet a shade deeper than the carpet over it (12-28)
    "RM | leaf young": ("RM_LeafYoung", _lin("#A6D63A"), 0.0, .35),   # the bushes' yellow-green new leaves (12-21, sheet A07)
    "RM | foliage": ("RM_Foliage", _lin("#1E3F0E"), 0.0, .9),  # the shaded green inside a bush, under its leaves (12-21)
    "RM | soil": ("RM_Soil", _lin("#6B4A30"), 0.0, .95),       # moist dark earth in the planters and troughs (12-21, the user: "꽃 밑에 흙이 텍스쳐만 이어붙이는 느낌"): plain, the lumps and clods are shape
    "RM | joint": ("RM_Joint", _lin("#C7A698"), 0.0, .95),     # the matt joints between the laid stones (12-27, rm_ashlar.py)
    "RM | joint soft": ("RM_JointSoft", _lin("#D6B9AC"), 0.0, .3),   # the same seen from afar: joint and chamfers in one (12-27)
    "RM | panel": ("RM_Panel", _lin("#F4D2C4"), 0.0, .3),      # pink marble wall panels (12-21, sheet A02's tier wall; RM_Marble tinted)          # straw (12-21, sheet A04's hay rack; rm_textures RM_Hay)
}
# faces in these slots keep the UVs a part script gave them (the candy posts' spiral: around = 0.6 m a turn; the meat's
# grain along the ham)
KEEP_UVS = ("RM | stripes", "RM | meat")   # (RM | hay takes the kit's box UVs)

# pg_kit's functions read these module globals: point them at the menagerie's
_pg.SLOTS = SLOTS
_pg.KEEP_UVS = KEEP_UVS
_pg.LIB = LIB


def slot_key(name):
    return name if name.startswith("RM | ") else "RM | " + name


_pg.slot_key = slot_key
set_slots = _pg.set_slots
unity_material = _pg.unity_material


slot = _pg.slot


def preview_materials():
    """For stills: each slot with a library tile draws it (albedo, alpha = smoothness - or opacity for the net -, normal)
    on the metre UVs, as Unity will (reading rm_textures.json)."""
    info_path = os.path.join(LIB, "rm_textures.json")
    if not os.path.exists(info_path):
        return
    info = json.load(open(info_path, encoding="utf-8"))
    for key, row in SLOTS.items():
        spec = info.get(row[0])
        if spec is None:
            continue
        if not os.path.exists(os.path.join(LIB, "%s_Albedo.png" % row[0])):
            continue   # (12-19) the library PNGs are not in this checkout (LFS outside Assets left git): no preview, the model is the same
        m = slot(key)
        nt = m.node_tree
        p = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        for n in [n for n in nt.nodes if n.type in ("TEX_IMAGE", "MAPPING", "TEX_COORD", "NORMAL_MAP", "MATH")]:
            nt.nodes.remove(n)
        tc = nt.nodes.new("ShaderNodeTexCoord")
        mp = nt.nodes.new("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = (1.0 / spec["tile"],) * 3
        nt.links.new(tc.outputs["UV"], mp.inputs["Vector"])

        def img(kind, colour):
            path = os.path.join(LIB, "%s_%s.png" % (row[0], kind))
            im = bpy.data.images.get(os.path.basename(path)) or bpy.data.images.load(path)
            if not colour:
                im.colorspace_settings.name = "Non-Color"
            t = nt.nodes.new("ShaderNodeTexImage")
            t.image = im
            nt.links.new(mp.outputs["Vector"], t.inputs["Vector"])
            return t
        a = img("Albedo", True)
        nt.links.new(a.outputs["Color"], p.inputs["Base Color"])
        if spec.get("cutout"):
            nt.links.new(a.outputs["Alpha"], p.inputs["Alpha"])
            p.inputs["Roughness"].default_value = 1 - spec["smoothness"]
        else:
            inv = nt.nodes.new("ShaderNodeMath")
            inv.operation = "SUBTRACT"
            inv.inputs[0].default_value = 1.0
            nt.links.new(a.outputs["Alpha"], inv.inputs[1])
            nt.links.new(inv.outputs["Value"], p.inputs["Roughness"])
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(img("Normal", False).outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], p.inputs["Normal"])
        p.inputs["Metallic"].default_value = spec.get("metallic", row[2])


def neutral_light(sc):
    """The sheets' white studio: pg_kit.still_setup's world reflects warm gilt (a warm top, a brown floor); make it
    neutral grey to white, as rm_textures.stills does."""
    ramp = next((n for n in sc.world.node_tree.nodes if n.type == "VALTORGB"), None)
    if ramp is not None:
        ramp.color_ramp.elements[0].color = (.45, .45, .45, 1)
        ramp.color_ramp.elements[-1].color = (1.0, 1.0, 1.0, 1)


def sheet(name):
    """The path of an asset sheet ("A03" -> .../RM_A03_tiger_winch_rope_meat.png)."""
    for f in sorted(os.listdir(REFS)):
        if f.startswith("RM_" + name) and f.endswith(".png"):
            return os.path.join(REFS, f)
    raise FileNotFoundError(name)


def crop(png, box, out_png):
    """A part of a sheet or of the concept (box = x0, y0, x1, y1 in its pixels, top-left origin) into out_png - the
    reference half of a compare still."""
    import numpy as np
    im = bpy.data.images.load(png)
    w, h = im.size
    px = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)[::-1]
    x0, y0, x1, y1 = box
    c = np.ascontiguousarray(px[y0:y1, x0:x1][::-1])
    o = bpy.data.images.new(os.path.basename(out_png), x1 - x0, y1 - y0, alpha=True)
    o.pixels.foreach_set(c.ravel())
    o.filepath_raw = out_png
    o.file_format = "PNG"
    os.makedirs(os.path.dirname(out_png), exist_ok=True)
    o.save()
    bpy.data.images.remove(o)
    bpy.data.images.remove(im)
    return out_png


# the graybox as built (Tools/Run-RoyalMenagerie.ps1 -Dump): node(name, index) / frame(name, index) / dump() read it
_pg.DUMP = os.path.join(HERE, "rm_blockout.json")
dump, node, frame, unity_matrix, blender_matrix = _pg.dump, _pg.node, _pg.frame, _pg.unity_matrix, _pg.blender_matrix

_pg.RES_REL = "Assets/Resources/RoyalMenagerie"
_pg.OUT_REL = _pg.RES_REL + "/Models"


def _frame_matrix(pivot):
    from mathutils import Matrix, Vector
    if pivot is None:
        return None
    if isinstance(pivot, Matrix):
        loc, rot, _ = pivot.decompose()
        return Matrix.LocRotScale(loc, rot, None)
    if isinstance(pivot, bpy.types.Object):
        return _frame_matrix(pivot.matrix_world)
    return Matrix.Translation(Vector(at(pivot)))       # a Unity point of the builder: the host's origin, no turn


def _lod_copies(collection_name):
    col = bpy.data.collections[collection_name]
    out = []
    for o in col.all_objects:
        if o.type != "MESH":
            continue
        c = bpy.data.objects.get(o.name + "_LOD1")
        if c is not None and c is not o:
            out.append((o, c))
    return out


def export(collection_name, model, zone, pivot=None, lod=True):
    """Every mesh of the collection to Resources/RoyalMenagerie/Models/<zone>/<model>.fbx (pg_kit.export: modifiers
    applied, triangulated, slots checked against SLOTS, a GUID fixed by the path), its far copies "<name>_LOD1" to
    Models/<zone>/LOD/<model>_LOD1.fbx. pivot: None - the section's frame; else the frame of the built object it rides
    (a Blender Matrix or Object, or a Unity point for a host with no turn). A model written in its host's own frame
    (Blender origin = the host) exports with pivot=None too. Returns the FBX paths."""
    m = _frame_matrix(pivot)
    keep = _pg.frame
    _pg.frame = lambda _name, _index=0: m
    try:
        out = [_pg.export(collection_name, model, zone, "rm pivot" if m is not None else None)]
        if lod:
            far = _lod_copies(collection_name)
            if far:
                tmp = bpy.data.collections.new("rm export LOD1")
                bpy.context.scene.collection.children.link(tmp)
                renamed = []
                try:
                    for orig, copy in far:
                        tmp.objects.link(copy)
                        name = orig.name
                        orig.name = name + " (LOD0 aside)"
                        copy.name = name
                        renamed.append((orig, copy, name))
                        copy.hide_render = False
                        copy.hide_viewport = False
                    # the kitchen's 12-14 bug: a hidden copy is never evaluated, so its matrix_world stays identity in
                    # the file and pg_kit.export reads matrix_world - evaluate them first
                    bpy.context.view_layer.update()
                    out.append(_pg.export(tmp.name, model + "_LOD1", zone + "/LOD", "rm pivot" if m is not None else None))
                finally:
                    for orig, copy, name in renamed:
                        copy.name = name + "_LOD1"
                        orig.name = name
                        copy.hide_render = True
                        copy.hide_viewport = True
                    bpy.data.collections.remove(tmp)
        return out
    finally:
        _pg.frame = keep


def at(unity_xyz):
    """A Unity (builder) point -> Blender."""
    x, y, z = unity_xyz
    return (x, z, y)



def graybox(col_name="RM graybox", skip=(), only=None):
    """The graybox's drawn boxes (dump nodes that draw a cube) as cubes coloured per object (Workbench, colour type
    OBJECT): context for top views. `skip`: name parts left out; `only`: keep just names with one of these parts."""
    import bmesh as _bm
    col = bpy.data.collections.new(col_name)
    bpy.context.scene.collection.children.link(col)
    cube = bpy.data.meshes.new("RM graybox cube")
    bm = _bm.new()
    _bm.ops.create_cube(bm, size=1.0)
    bm.to_mesh(cube)
    bm.free()
    for n in dump()["nodes"]:
        if n.get("draws") != "cube" or not n.get("active", True) or any(s in n["name"] for s in skip):
            continue
        if only and not any(s in n["name"] for s in only):
            continue
        ob = bpy.data.objects.new(n["name"], cube)
        ob.matrix_world = blender_matrix(n)
        ob.color = tuple(n.get("colour") or (.5, .5, .5, 1))
        col.objects.link(ob)
    return col
