"""Royal ice pond modelling kit (R1120, 2026-12-21): what the ice pond's model scripts share.

    import sys; sys.path.insert(0, r"<this folder>"); import ip_kit as k

The clock tower's ct_kit.py (itself the kitchen's rk_kit.py and the portrait gallery's pg_kit.py) with the ice pond's own
material slots and paths: shapes (lathe, prism, sweep, bevel, join), metre UVs (surface_uvs), stills (still_setup, aim,
compare) are pg_kit's, unchanged. Only the ice pond's base chat changes this file; a zone that needs a new slot asks it
(PLAN.md) instead of adding one itself.

  - SLOTS / slot(): "IP | stone" ... -> the library of ip_textures.py (IP_*: baked from the sheet IP_T1, 12-21; the user
    "벽이랑 눈 시트처럼 더 다듬어"). preview_materials() puts the baked tiles on the slots for stills, as Unity will draw them.
  - neutral_light(sc): the sheets are drawn in a white studio; call it after still_setup for every compare still.
  - sheet("A01"), CONCEPT (concept D, the pastel sweet fair - what the user picked), at() (builder -> Blender).
  - export(): to Resources/RoyalIcePond/Models/<zone>/ (with LOD1 halves when a *_LOD1 copy exists).

Axes: the builder's frame (RoyalIcePondBuilder.FrameName, "Ice pond (the ice at section y -4.4)": x east, y up, z north,
metres; the ice's top at y 0, the bank's floors at 4.4, the pond's middle (0, 0, 64)) -> Blender (x, z up, y north):
Blender (x, y, z) = builder (x, z, y). RoyalIcePondDressing hangs a model on that frame by default, so a model exported
with pivot=None lands where the builder's boxes are. Walking faces and colliders stay the builder's - a model is a picture.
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
REFS = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalIcePondAssets", "AssetRefs")
CONCEPT = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalIcePondConcept", "IP_D_pastel_sweet_fair.png")
EXACT = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalIcePondConcept", "Exact")
BUILDER = os.path.join(ROOT, "Assets", "Scripts", "PawnRush", "RoyalIcePondBuilder.cs")

# slot -> (library material in Unity, preview colour (linear, the baked tile's mean), metallic, roughness)
SLOTS = {
    "IP | stone": ("IP_Stone", _lin("#E3BBB5"), 0.0, .8),       # rose limestone: bank walls, yard walls, bridge, vault ribs
    "IP | gold": ("IP_Gold", _lin("#E7AB4A"), 1.0, .2),         # gold balls, trims, hub caps
    "IP | wood": ("IP_Wood", _lin("#DD8C4A"), 0.0, .6),         # sled hill, tower, carts, carousel arms
    "IP | ice": ("IP_Ice", _lin("#ACDAE7"), 0.0, .12),          # the ice band, tongues, floes, cut strips
    "IP | snow": ("IP_Snow", _lin("#E7E4F0"), 0.0, .78),        # slopes, caps on walls and roofs, drifts
    "IP | straw": ("IP_Straw", _lin("#E49F4B"), 0.0, .88),      # the ice house's straw mats
    "IP | stripe": ("IP_Stripe", _lin("#F8C1B0"), 0.0, .55),    # slide sides, poles, windmill sails
    "IP | iron": ("IP_Iron", _lin("#4F4F58"), .85, .55),        # rails, straps, handles, lamp posts
    "IP | shingle": ("IP_Shingle", _lin("#E4CAC9"), 0.0, .75),  # pavilion and tower roofs
    "IP | cranberry": ("IP_Cranberry", _lin("#B1393E"), 0.0, .6),   # stalls, sleds (outside the bank only)
    "IP | needles": ("IP_Needles", _lin("#3E591D"), 0.0, .8),   # firs, garlands
    "IP | mint": ("IP_Mint", _lin("#7FA36F"), 0.0, .6),   # sage green paint: A10 awning stripes, A11 gift boxes, scarves (Z4, ip_mint.py)
    "IP | sand": ("IP_Sand", _lin("#E2B15A"), 0.0, .9),   # fine yellow sand: A08's sand cart load (Z3, ip_treats.py)
    "IP | ginger": ("IP_Ginger", _lin("#C27A3E"), 0.0, .76),   # baked gingerbread: A10's stall walls (Z4, ip_treats.py)
    "IP | copper": ("IP_Copper", _lin("#B8643A"), 1.0, .5),   # hammered copper: A10's cocoa pot (Z4, ip_treats.py)
    "IP | steel": ("IP_Steel", _lin("#B4B6BE"), 1.0, .4),   # bright steel: A06's saw blade, rails, wheels (ip_treats.py)
    "IP | holly": ("IP_Holly", _lin("#2F6B3A"), 0.0, .5),   # deep green wrapping paper: A11 gift boxes (Z4, ip_treats.py)
    "IP | knit": ("IP_Knit", _lin("#B3202C"), 0.0, .9),   # red stockinette: A11 snowman hat (Z4)
    "IP | knit_green": ("IP_KnitGreen", _lin("#2E7D3A"), 0.0, .9),   # green stockinette: A11 snowman scarf (Z4)
    "IP | carrot": ("IP_Carrot", _lin("#E8782A"), 0.0, .7),   # carrot skin: A11 snowman nose (Z4)
    "IP | satin": ("IP_Satin", _lin("#C0182A"), 0.0, .25),   # glossy red satin: ribbons (Z4)
    "IP | lacquer": ("IP_Lacquer", _lin("#B01C26"), 0.0, .3),   # red lacquered wood: A11 sled body, red gifts (Z4)
    "IP | twig": ("IP_Twig", _lin("#6E4428"), 0.0, .85),   # twig bark: A11 snowman arms (Z4)
    "IP | pine": ("IP_Pine", _lin("#D08A3E"), 0.0, .55),   # smooth honey pine: A10 / A11 benches, fences, carts (Z4)
    "IP | wrap": ("IP_Wrap", _lin("#F1E2C4"), 0.0, .6),   # cream wrapping paper: A11 gifts (Z4)
    "IP | snowclay": ("IP_SnowClay", _lin("#F3F1F5"), 0.0, .8),   # matte packed snow: A11 snowman balls (Z4, ip_treats.py)
    "IP | coal": ("IP_Coal", _lin("#18181C"), 0.0, .25),   # glossy coal: A11 snowman eyes, mouth, buttons (Z4)
    "IP | blush": ("IP_Blush", _lin("#F4A7A0"), 0.0, .7),   # soft pink: A11 snowman cheeks (Z4)
    "IP | lilac": ("IP_Lilac", _lin("#D8B2CE"), 0.0, .6),   # lilac paint: the saw carts' panels (IPX_03), A07's drum (ip_treats.py)
    "IP | mortar": ("IP_Mortar", _lin("#8A7876"), 0.0, .95),   # the joint bed (the painted joint's shade) behind modelled stones (ip_walls)
}
KEEP_UVS = ()

# pg_kit's functions read these module globals: point them at the ice pond's
_pg.SLOTS = SLOTS
_pg.KEEP_UVS = KEEP_UVS
_pg.LIB = LIB


def slot_key(name):
    return name if name.startswith("IP | ") else "IP | " + name


_pg.slot_key = slot_key
set_slots = _pg.set_slots
unity_material = _pg.unity_material
slot = _pg.slot


def preview_materials():
    """For stills: each slot draws its library tile (albedo, alpha = smoothness, normal) on the metre UVs, as Unity will
    (reading ip_textures.json)."""
    info_path = os.path.join(LIB, "ip_textures.json")
    if not os.path.exists(info_path):
        return
    info = json.load(open(info_path, encoding="utf-8"))
    for key, row in SLOTS.items():
        spec = info.get(row[0])
        if spec is None or not os.path.exists(os.path.join(LIB, "%s_Albedo.png" % row[0])):
            continue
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
    """The sheets' white studio: pg_kit.still_setup's world reflects warm gilt; make it neutral grey to white."""
    ramp = next((n for n in sc.world.node_tree.nodes if n.type == "VALTORGB"), None)
    if ramp is not None:
        ramp.color_ramp.elements[0].color = (.45, .45, .45, 1)
        ramp.color_ramp.elements[-1].color = (1.0, 1.0, 1.0, 1)


def sheet(name):
    """The path of an asset sheet ("A01" -> .../IP_A01_bank_walls_gate.png)."""
    for f in sorted(os.listdir(REFS)):
        if f.startswith("IP_" + name) and f.endswith(".png"):
            return os.path.join(REFS, f)
    raise FileNotFoundError(name)


def exact(name):
    """The path of an exact concept ("01" -> .../Exact/IPX_01_from_the_entry.png)."""
    for f in sorted(os.listdir(EXACT)):
        if f.startswith("IPX_" + name) and f.endswith(".png"):
            return os.path.join(EXACT, f)
    raise FileNotFoundError(name)


def crop(png, box, out_png):
    """A part of a sheet or a concept (box = x0, y0, x1, y1 in its pixels, top-left origin) into out_png."""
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


_pg.RES_REL = "Assets/Resources/RoyalIcePond"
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
    return Matrix.Translation(Vector(at(pivot)))       # a builder point: the host's origin, no turn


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
    """ct_kit.export for the ice pond: every mesh of the collection to Resources/RoyalIcePond/Models/<zone>/<model>.fbx
    (pg_kit.export: modifiers applied, triangulated, slots checked against SLOTS, a GUID fixed by the path), and its far
    copies "<name>_LOD1", if any, to Models/<zone>/LOD/<model>_LOD1.fbx under the same names and frame.

    pivot: None - the builder's frame (the model hangs on it); else the frame of the built object it rides (a cart, a
    saw, the carousel): a Blender Matrix or Object, or a builder point (x, y, z) for a host with no turn."""
    m = _frame_matrix(pivot)
    keep = _pg.frame
    _pg.frame = lambda _name, _index=0: m
    try:
        out = [_pg.export(collection_name, model, zone, "ip pivot" if m is not None else None)]
        if lod:
            far = _lod_copies(collection_name)
            if far:
                tmp = bpy.data.collections.new("ip export LOD1")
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
                    bpy.context.view_layer.update()   # a hidden copy is never evaluated (the kitchen's 12-14 bug)
                    out.append(_pg.export(tmp.name, model + "_LOD1", zone + "/LOD", "ip pivot" if m is not None else None))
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


def at(builder_xyz):
    """A builder point (x east, y up, z north) -> Blender."""
    x, y, z = builder_xyz
    return (x, z, y)
