"""Royal kitchen modelling kit (R1097, 2026-12-13): what the three zone sessions' model scripts share.

    import sys; sys.path.insert(0, r"<this folder>"); import rk_kit as k

The portrait gallery's pg_kit.py with the kitchen's own material slots and paths: shapes (lathe, prism, sweep, bevel,
join), metre UVs (surface_uvs), stills (still_setup, aim, compare) are pg_kit's, unchanged. Only the kitchen's main chat
changes this file; a zone that needs a new slot asks it (PLAN.md 3) instead of adding one itself.

  - SLOTS / slot(): "RK | brick" ... -> Resources/RoyalKitchen/Materials/RK_<Name> (rk_textures.py's library, in Unity
    since 12-13). Colour-only slots (aprons, leeks, food, the pieces' bodies) get their Unity material when the models
    go in. preview_materials() puts the baked tiles on the slots for stills, as Unity will draw them.
  - export(): since 12-14 (the user: "오키 유니티에 넣어", after the lightening): a collection of a zone's *_lite.blend
    to Resources/RoyalKitchen/Models/<zone>/<model>.fbx, with its far copies to Models/<zone>/LOD/<model>_LOD1.fbx.

Axes: Unity section frame of the builder (x east, y up, z north, metres, the kitchen floor at 0 - RoyalKitchenBuilder's
heights; the section moves the whole kitchen 10 m down, ignore that here) -> Blender (x, z up, y north):
Blender (x, y, z) = Unity (x, z, y). Walking faces and colliders stay the builder's - a model is a picture only.
"""
import json, math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "PortraitGalleryModels"))
import pg_kit as _pg   # noqa: E402
from pg_kit import (bevel, lathe, prism, sweep, new_object, join, tris, apply_modifiers, surface_uvs,  # noqa: E402,F401
                    still_setup, aim, compare, C)
import bpy   # noqa: E402

_lin = _pg._lin
LIB = os.path.join(HERE, "textures", "library")
REFS = os.path.abspath(os.path.join(HERE, "..", "..", "..", "Docs", "PawnRush", "ConceptArt", "RoyalKitchenAssets",
                                    "AssetRefs"))
CONCEPT = os.path.abspath(os.path.join(HERE, "..", "..", "..", "Docs", "PawnRush", "ConceptArt",
                                       "RoyalKitchenConcept", "RK_C_old_cellar.png"))

# slot -> (library material in Unity, preview colour (linear, read off RK_T1 / concept C), metallic, roughness)
SLOTS = {
    "RK | brick": ("RK_Brick", _lin("#7C3F2A"), 0.0, .82),        # vaults, upper walls, arches
    "RK | stone": ("RK_Stone", _lin("#A99A80"), 0.0, .78),        # rough ashlar: lower walls, columns, sink, steps
    "RK | flagstone": ("RK_Flagstone", _lin("#6E6A64"), 0.0, .7),  # the floor, the gallery's walk
    "RK | soot": ("RK_Soot", _lin("#352D27"), 0.0, .88),          # the hearth, its chimney breast, the trench
    "RK | oak": ("RK_Oak", _lin("#5E3A22"), 0.0, .6),             # dresser, counters, boards, doors, rails, firewood
    "RK | iron": ("RK_Iron", _lin("#35302C"), .8, .65),           # bands, grilles, hob plate, spits, pans' bodies
    "RK | copper": ("RK_Copper", _lin("#B8633A"), 1.0, .3),        # steamer drums, stock pots, pot stairs
    "RK | brass": ("RK_Brass", _lin("#C9993E"), 1.0, .2),          # pump fittings, cranks, handles, rims
    "RK | plaster": ("RK_Plaster", _lin("#DCCBAE"), 0.0, .88),     # the serving platform's wall
    "RK | wetstone": ("RK_WetStone", _lin("#38352F"), 0.0, .2),    # the sink, the wash lane's wet floor
    "RK | glaze": ("RK_Glaze", _lin("#EFEAE0"), 0.0, .15),         # plates, cups, cloches (white glaze)
    "RK | ivory": ("RK_Ivory", _lin("#EADBB8"), 0.0, .4),          # the white cooks' bodies
    # colour-only (no library tile yet; asked of the main chat, PLAN.md 3)
    "RK | gold": ("RK_Gold", _lin("#D9A93A"), 1.0, .3),            # plates' gold rims
    "RK | ebony": ("RK_Ebony", _lin("#1E1A18"), 0.0, .35),         # black cooks' bodies
    "RK | apron": ("RK_Apron", _lin("#E8E2D4"), 0.0, .85),         # aprons, caps, cloths
    "RK | leather": ("RK_Leather", _lin("#5A3820"), 0.0, .7),      # the hearth keeper's apron, straps
    "RK | leek": ("RK_Leek", _lin("#7FA64A"), 0.0, .6),            # leeks, herbs
    "RK | food": ("RK_Food", _lin("#9A5A2C"), 0.0, .45),           # roasts, bread, hams (UVs kept if painted)
    "RK | blade": ("RK_Blade", _lin("#B8B6B0"), 1.0, .25),         # knife blades
}
KEEP_UVS = ()


def _session_slots():
    """The zone sessions' own slots (12-14, before the models go into Unity): rk-mid's food pictures (rk_k2_food.FOOD)
    and rk-north's roast and twine (rk_k3_roast.py). rk_unity_materials.py -- extras writes their Unity materials."""
    try:
        import rk_k2_food as food
        for name, (lib, hexc, rough, tile, nstr) in food.FOOD.items():
            SLOTS.setdefault("RK | " + name, (lib, _lin(hexc), 0.0, rough))
    except ImportError:
        pass
    SLOTS.setdefault("RK | roast", ("RK_Roast", (.35, .12, .04, 1.0), 0.0, .5))
    SLOTS.setdefault("RK | twine", ("RK_Twine", (.62, .46, .26, 1.0), 0.0, .85))


_session_slots()

# pg_kit's functions read these module globals: point them at the kitchen's
_pg.SLOTS = SLOTS
_pg.KEEP_UVS = KEEP_UVS
_pg.LIB = LIB


def slot_key(name):
    return name if name.startswith("RK | ") else "RK | " + name


_pg.slot_key = slot_key
slot = _pg.slot
set_slots = _pg.set_slots
unity_material = _pg.unity_material


def preview_materials():
    """For stills: each slot with a library tile draws it (albedo, alpha = smoothness, normal) on the metre UVs, as Unity
    will (pg_kit.preview_materials, reading rk_textures.json)."""
    info_path = os.path.join(LIB, "rk_textures.json")
    if not os.path.exists(info_path):
        return
    info = json.load(open(info_path, encoding="utf-8"))
    for key, row in SLOTS.items():
        spec = info.get(row[0])
        if spec is None:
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


def sheet(name):
    """The path of an asset sheet ("A01" -> .../RK_A01_cellar_walls_arches.png)."""
    for f in sorted(os.listdir(REFS)):
        if f.startswith("RK_" + name) and f.endswith(".png"):
            return os.path.join(REFS, f)
    raise FileNotFoundError(name)


_pg.RES_REL = "Assets/Resources/RoyalKitchen"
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


def export(collection_name, model, zone, pivot=None, lod=True):
    """(12-14, the user: "유니티에 넣어") Every mesh of the collection to Resources/RoyalKitchen/Models/<zone>/<model>.fbx
    (pg_kit.export: modifiers applied, triangulated, slots checked against SLOTS, a fixed GUID).

    pivot: None - the section's frame (Blender = the builder's coordinates, the model hangs on Content); else the frame
    of the built object it rides (a moving drum, a roast's spit): a Blender Matrix or Object, or a Unity point (x, y, z)
    for a host with no turn. lod: when the blend holds far copies "<name>_LOD1" (rk_lighten.py lite, the collection
    "<zone> LOD1") of this collection's meshes, they go to Models/<zone>/LOD/<model>_LOD1.fbx under the same names and
    frame - the dressing's LODGroup pairs them by name. Returns the FBX paths."""
    m = _frame_matrix(pivot)
    keep = _pg.frame
    _pg.frame = lambda _name, _index=0: m
    skins = _outside_skins(collection_name) if model in OUTSIDE_SKIN else []
    try:
        try:
            out = [_pg.export(collection_name, model, zone, "rk pivot" if m is not None else None)]
        finally:
            for s in skins:
                me = s.data
                bpy.data.objects.remove(s)
                bpy.data.meshes.remove(me)
        if lod:
            far = _lod_copies(collection_name)
            if far:
                tmp = bpy.data.collections.new("rk export LOD1")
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
                    # 12-14 (the user: far structures vanished in Play): a hidden copy is never evaluated, so its
                    # matrix_world stayed identity in the file; pg_kit.export reads matrix_world - evaluate them first
                    bpy.context.view_layer.update()
                    out.append(_pg.export(tmp.name, model + "_LOD1", zone + "/LOD", "rk pivot" if m is not None else None))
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


# 12-14 (the user, with two pictures from outside the room: "밖에서 봤을 때 안에 보이는 것도 고쳐"): the room's shell is
# modelled for the inside only - its faces look into the room, so from outside (a free camera, the overview) the walls
# and the vault were see-through. These models get an outside skin: each object's shape at SKIN_RATIO of its triangles,
# turned outward and SKIN_GAP metres out, as "<name> (outside)" with the same slots. From inside the skin faces away and
# is culled, so the room looks as before; the window openings stay open. Only in the near model (the LOD1 file keeps
# the same names, the skin is cheap enough to stay drawn).
OUTSIDE_SKIN = {"rk_k1_walls", "RK_K2_EastWall", "K3_walls", "K3_vault"}
SKIN_RATIO = .3
SKIN_GAP = .01


def _outside_skins(collection_name):
    import bmesh
    col = bpy.data.collections[collection_name]
    deps = bpy.context.evaluated_depsgraph_get()
    skins = []
    for o in [o for o in col.all_objects if o.type == "MESH"]:
        me = bpy.data.meshes.new_from_object(o.evaluated_get(deps), depsgraph=deps)
        s = bpy.data.objects.new(o.name + " (outside)", me)
        col.objects.link(s)
        s.matrix_world = o.matrix_world.copy()
        if me.has_custom_normals:
            with bpy.context.temp_override(object=s, active_object=s, selected_objects=[s], selected_editable_objects=[s]):
                bpy.ops.mesh.customdata_custom_splitnormals_clear()
        d = s.modifiers.new("skin", "DECIMATE")
        d.decimate_type, d.ratio, d.use_collapse_triangulate = "COLLAPSE", SKIN_RATIO, True
        with bpy.context.temp_override(object=s, active_object=s, selected_objects=[s], selected_editable_objects=[s]):
            bpy.ops.object.modifier_apply(modifier=d.name)
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.normal_update()
        for v in bm.verts:
            v.co -= v.normal * SKIN_GAP          # out of the room: against the inward normals
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
        bm.to_mesh(me)
        bm.free()
        with bpy.context.temp_override(object=s, active_object=s, selected_objects=[s], selected_editable_objects=[s]):
            bpy.ops.object.shade_smooth_by_angle(angle=math.radians(30))
        skins.append(s)
    bpy.context.view_layer.update()
    if skins:
        print("[rk_kit] outside skin", collection_name, len(skins), "objects",
              sum(len(p.vertices) - 2 for s in skins for p in s.data.polygons), "tris")
    return skins


def _lod_copies(collection_name):
    col = bpy.data.collections[collection_name]
    out = []
    for o in col.all_objects:
        if o.type != "MESH" or o.name.endswith(" (outside)"):
            continue
        c = bpy.data.objects.get(o.name + "_LOD1")
        if c is not None and c is not o:
            out.append((o, c))
    return out


def at(unity_xyz):
    """A Unity (builder) point -> Blender."""
    x, y, z = unity_xyz
    return (x, z, y)
