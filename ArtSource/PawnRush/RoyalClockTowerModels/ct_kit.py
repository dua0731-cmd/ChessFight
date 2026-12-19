"""Royal clock tower modelling kit (R1098, 2026-12-14): what the three zone sessions' model scripts share.

    import sys; sys.path.insert(0, r"<this folder>"); import ct_kit as k

The kitchen's rk_kit.py (itself the portrait gallery's pg_kit.py) with the clock tower's own material slots and paths:
shapes (lathe, prism, sweep, bevel, join), metre UVs (surface_uvs), stills (still_setup, aim, compare) are pg_kit's,
unchanged. Only the clock tower's main chat changes this file; a zone that needs a new slot asks it (PLAN.md 1) instead
of adding one itself.

  - SLOTS / slot(): "CT | stone" ... -> the library of ct_textures.py (CT_*: baked from the sheet CT_T1, 12-14, the user
    "다시 시트처럼 다듬어 완전 똑같이 해줘"). Colour-only slots (iron, ink, lens) get their Unity material when the models
    go in. preview_materials() puts the baked tiles on the slots for stills, as Unity will draw them.
  - neutral_light(sc): the sheets are drawn in a white studio; pg_kit's studio reflects warm gilt - call it after
    still_setup for every compare still, or white enamel, ivory and glass read cream.
  - sheet("A01"), CONCEPT (concept A, the noon festival - what the user picked), at() (Unity -> Blender).
  - export(): opened 12-14 (the user: "끝나면 보고하고 유니티에 조립해 느려지지 않게") - the kitchen export, from the zone
    *_lite.blend files to Resources/RoyalClockTower/Models/<zone>/ with their LOD1 halves (PLAN.md 6).

Axes: the builder's section frame (RoyalClockTowerBuilder: x east, y up, z north, metres; the entry (0, 0, 0), the
yard floor at 0, the exit (0, 8, 74)) -> Blender (x, z up, y north): Blender (x, y, z) = Unity (x, z, y). Walking faces
and colliders stay the builder's - a model is a picture only.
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
REFS = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalClockTowerAssets", "AssetRefs")
CONCEPT = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalClockTowerConcept", "CT_A_noon_festival.png")
BUILDER = os.path.join(ROOT, "Assets", "Scripts", "PawnRush", "RoyalClockTowerBuilder.cs")

# slot -> (library material in Unity, preview colour (linear, read off CT_T1 / concept A), metallic, roughness)
SLOTS = {
    "CT | stone": ("CT_Stone", _lin("#E5BDA0"), 0.0, .8),      # cream ashlar: every wall, pier, kerb, battlement
    "CT | wood": ("CT_Wood", _lin("#C06620"), 0.0, .6),        # honey oak: floors, stairs, frames, beams, rails, ladders
    "CT | brass": ("CT_Brass", _lin("#C38D29"), 1.0, .15),     # polished: drums, shafts, crank, fittings, rails' knobs
    "CT | gold": ("CT_Gold", _lin("#DDA440"), 1.0, .25),       # brushed gold: finials, trims, dial rim, hands, catches
    "CT | slate": ("CT_Slate", _lin("#3F578F"), 0.0, .55),     # royal-blue roof slates
    "CT | enamel": ("CT_Enamel", _lin("#EBEBEF"), 0.0, .14),   # the dial's white face
    "CT | sand": ("CT_Sand", _lin("#E5A958"), 0.0, .9),        # the pendulum pit
    "CT | net": ("CT_Net", _lin("#D59D52"), 0.0, .85),         # the net under the hammers (a cutout: alpha = opacity)
    "CT | bronze": ("CT_Bronze", _lin("#A2723C"), 1.0, .38),   # bells: the great bell, the noon chime's bells
    "CT | walnut": ("CT_Walnut", _lin("#6D3E26"), 0.0, .55),   # dark wood: benches, shelves, boxes, the exit door
    "CT | glass": ("CT_Glass", _lin("#D9E1E5"), 0.0, .05),     # opaque glazing: window panes, a clock's glass
    "CT | ivory": ("CT_Ivory", _lin("#F0E4D4"), 0.0, .4),      # ivory fittings (no people: the user brings them, Tripo)
    "CT | rope": ("CT_Rope", _lin("#ECAC50"), 0.0, .85),       # bell ropes, drum ropes, lashings
    # colour-only (no library tile; asked of the main chat, PLAN.md 1)
    "CT | iron": ("CT_Iron", _lin("#3A3532"), .8, .55),        # straps, bolts, chains, hinges, the weights' hooks
    "CT | ink": ("CT_Ink", _lin("#1F2B45"), 0.0, .5),          # numerals' inlay, the hour hand's dark edge, if needed
    "CT | lens": ("CT_Lens", _lin("#E8F0F4"), 0.0, .02),       # the pendulum's clear glass lens (transparent; no glow)
    # 12-16 (the user: the yard's joints too wide, the sky showing through them): the bed under paving joints
    "CT | mortar": ("CT_Mortar", _lin("#6B5D4F"), 0.0, .95),   # the dark joint bed under floor flags (never a face)
}
KEEP_UVS = ()

# pg_kit's functions read these module globals: point them at the clock tower's
_pg.SLOTS = SLOTS
_pg.KEEP_UVS = KEEP_UVS
_pg.LIB = LIB


def slot_key(name):
    return name if name.startswith("CT | ") else "CT | " + name


_pg.slot_key = slot_key
set_slots = _pg.set_slots
unity_material = _pg.unity_material


_pg_slot = _pg.slot


def slot(name):
    m = _pg_slot(name)
    if slot_key(name) == "CT | lens":
        p = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        for s in ("Transmission Weight", "Transmission"):
            if s in p.inputs:
                p.inputs[s].default_value = 1.0
    return m


_pg.slot = slot


def preview_materials():
    """For stills: each slot with a library tile draws it (albedo, alpha = smoothness - or opacity for the net -, normal)
    on the metre UVs, as Unity will (reading ct_textures.json)."""
    info_path = os.path.join(LIB, "ct_textures.json")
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
    neutral grey to white, as ct_textures.stills does."""
    ramp = next((n for n in sc.world.node_tree.nodes if n.type == "VALTORGB"), None)
    if ramp is not None:
        ramp.color_ramp.elements[0].color = (.45, .45, .45, 1)
        ramp.color_ramp.elements[-1].color = (1.0, 1.0, 1.0, 1)


def sheet(name):
    """The path of an asset sheet ("A01" -> .../CT_A01_tower_walls_roofs.png)."""
    for f in sorted(os.listdir(REFS)):
        if f.startswith("CT_" + name) and f.endswith(".png"):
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


_pg.RES_REL = "Assets/Resources/RoyalClockTower"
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
    """(12-14, the user: "모델이 바뀌지 않는 선에 경량화 ... LOD 적용 시켜", "끝나면 보고하고 유니티에 조립해 느려지지 않게")
    rk_kit.export for the clock tower: every mesh of the collection (in a zone's ct_z<n>_all_lite.blend) to
    Resources/RoyalClockTower/Models/<zone>/<model>.fbx (pg_kit.export: modifiers applied, triangulated, slots checked
    against SLOTS, a GUID fixed by the path), its far copies "<name>_LOD1" (ct_lighten.py lite) to
    Models/<zone>/LOD/<model>_LOD1.fbx under the same names and frame - RoyalClockTowerDressing pairs them by name.

    pivot: None - the section's frame (Blender = the builder's coordinates; the model hangs on Content); else the frame
    of the built object it rides (a pendulum, a drum, a hammer, the minute hand): a Blender Matrix or Object, or a Unity
    point (x, y, z) for a host with no turn. Returns the FBX paths."""
    m = _frame_matrix(pivot)
    keep = _pg.frame
    _pg.frame = lambda _name, _index=0: m
    try:
        out = [_pg.export(collection_name, model, zone, "ct pivot" if m is not None else None)]
        if lod:
            far = _lod_copies(collection_name)
            if far:
                tmp = bpy.data.collections.new("ct export LOD1")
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
                    out.append(_pg.export(tmp.name, model + "_LOD1", zone + "/LOD", "ct pivot" if m is not None else None))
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
