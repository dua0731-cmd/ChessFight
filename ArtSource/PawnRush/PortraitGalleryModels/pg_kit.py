"""Royal portrait gallery modelling kit (G0, pg-floor, 2026-12-11): what every zone's model script shares.

    import sys; sys.path.insert(0, r"<this folder>"); import pg_kit as k

Made from the banquet hall's bh_kit.py (the same shapes, UVs, bevel, graybox frames and export; there is no rv_kit.py - the
vault's scripts each used rcy_kit). The zones read this; only pg-floor (G0) changes it, and never renames what is here
(PLAN.md 2 and 2-2). The banquet's people (bh_figures, BH_Figures*) are not used here (the user, 12-11).

  - SLOTS / slot(): the material slots, names fixed by PLAN.md 2-2 ("fabric", "stone", "walnut", "wood", "gold" ...). A
    model's faces carry "PG | gold" ...; the Unity side (PortraitGalleryDressing.cs) draws each with
    Resources/PortraitGallery/Materials/PG_<Name>. The colours here only preview them (read off PG_T1); preview_materials()
    puts the library's textures on them for stills once pg_textures.py has made them.
  - surface_uvs(obj): metre UVs (the carriage yard's rcy_kit.surface_uvs); faces in a KEEP_UVS slot (canvas, people)
    keep the UVs their script gave them.
  - bevel(obj, w), lathe(), prism(), sweep(): the shapes the parts (pg_parts.py) and the zones build from.
  - frame(name): the pose of a built graybox object (pg_blockout.json, dumped from Unity by PortraitGalleryBlockoutDump).
  - export(collection, model, zone, frame=None): FBX to Assets/Resources/PortraitGallery/Models/<zone>/<model>.fbx with a
    .meta of a fixed GUID; frame = the graybox object the model hangs under (e.g. "PG carried frame 1-1"), None = the
    section's frame. Never export while Unity is in Play (Editor.log).

Axes: Unity section frame (x east, y up, z north, metres, the foyer's threshold at 0) -> Blender (x, z up, y north):
Blender (x, y, z) = Unity (x, z, y). Walking faces and colliders stay the builder's - a model is a picture only.
"""
import hashlib, json, math, os, sys
import bpy, bmesh
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
os.environ.setdefault("RCY_ROOT", ROOT)
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "CarriageYardModels"))
import rcy_kit   # noqa: E402  (UVs only)
rcy_kit.RCY_UVS = True

DUMP = os.path.join(HERE, "pg_blockout.json")
RES_REL = "Assets/Resources/PortraitGallery"
OUT_REL = RES_REL + "/Models"
LIB = os.path.join(HERE, "textures", "library")
FBX_META_TEMPLATE = os.path.join(ROOT, "ArtSource/Common/ModelImportTemplate.fbx.meta")
FOLDER_META = "folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
C = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))   # swaps Unity y / z (its own inverse)


def _lin(h):
    """sRGB hex -> linear RGBA (the preview colours are read off PG_T1 in sRGB)."""
    c = [int(h[i:i + 2], 16) / 255.0 for i in (1, 3, 5)]
    return tuple(x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in c) + (1.0,)


# ------------------------------------------------------------------ material slots (names fixed: PLAN.md 2-2)
# slot -> (library material in Unity, preview colour (linear), metallic, roughness)
SLOTS = {
    "PG | fabric": ("PG_Fabric", _lin("#8E1622"), 0.0, .85),    # crimson cloth walls
    "PG | stone": ("PG_Stone", _lin("#E4D2B0"), 0.0, .7),       # cream stone: pilasters, cornice, arches
    "PG | walnut": ("PG_Walnut", _lin("#6A3C1E"), 0.0, .45),    # dark walnut: wainscot, partitions, door wings' backs
    "PG | wood": ("PG_Wood", _lin("#C27A36"), 0.0, .6),         # honey wood: crates, scaffold, boards, louvers, ladders
    "PG | gold": ("PG_Gold", _lin("#F2BA3C"), 1.0, .34),        # polished gilt: frames, mouldings
    "PG | iron": ("PG_Iron", _lin("#3A3633"), .8, .55),
    "PG | steel": ("PG_Steel", _lin("#8C8984"), .8, .45),       # light grey steel (pg-air 12-13: the beams' straps)
    # the workshop crates' own (pg_crate_textures.py, PG_A04's colours; the user 12-11: "재질이랑 텍스쳐 맞춰")
    "PG | crate_wood": ("PG_CrateWood", _lin("#D97E2A"), 0.0, .5),
    "PG | crate_iron": ("PG_CrateIron", _lin("#644B45"), .6, .5),         # black iron: beams, rails, brackets, rack frames
    "PG | mesh": ("PG_Mesh", _lin("#4A4744"), .8, .5),          # iron mesh (alpha cut in Unity)
    "PG | plaster": ("PG_Plaster", _lin("#EADFCB"), 0.0, .9),   # the walls' insides
    "PG | floor": ("PG_Floor", _lin("#D8CDB8"), 0.0, .2),       # polished stone floor: A02e's cream and grey 1 m checker
    "PG | floor_border": ("PG_FloorBorder", _lin("#E8DDC6"), 0.0, .2),   # G8 floor (12-12): its light band by the walls
    "PG | glass": ("PG_Glass", (.85, .9, 1.0, 1), 0.0, .03),    # skylight glass (never glowing)
    "PG | canvas": ("PG_Canvas", _lin("#5A4A60"), 0.0, .7),     # the portrait atlas (UVs kept)
    "PG | brass": ("PG_Brass", _lin("#B8862E"), 1.0, .3),       # bells, handles, lamp hoods
    "PG | ivory": ("PG_Ivory", _lin("#EFE3C8"), 0.0, .4),       # the white pieces' bodies
    "PG | ebony": ("PG_Ebony", _lin("#1E1A18"), 0.0, .35),      # the black pieces' bodies
    "PG | cloth": ("PG_Cloth", _lin("#A88658"), 0.0, .85),      # aprons, smocks, coats
    "PG | paint": ("PG_Paint", _lin("#B23A3A"), 0.0, .3),       # paint pots and palettes
    "PG | sandstone": ("PG_Sandstone", _lin("#E4D2B0"), 0.0, .7),   # G8 (12-12, pg-top) A01b's pilaster stone; 12-13 the user: the cream stone's tile (PG_Stone's)
    "PG | shavings": ("PG_Shavings", _lin("#E8C083"), 0.0, .75),  # G1 (12-12): the workshop's plane shavings, pale planed wood
    "PG | carpet": ("PG_Carpet", _lin("#8A1E26"), 0.0, .9),     # the foyer's carpet
    # G0 (12-11): the people are the user's Tripo figurines (pg_people_split.py), one atlas, their UVs kept
    "PG | people": ("PG_People", (.5, .4, .3, 1), 0.0, .5),
    # pg-top's G6 crank servant (12-11): the white knight worker painted black - same mesh and UVs, its own base colour
    "PG | people_dark": ("PG_PeopleDark", (.12, .1, .09, 1), 0.0, .5),
    # G5 (12-12, pg-air): the white rook worker, the user's own Tripo model with its own maps (people_src/pg_people_rook_*)
    "PG | people_rook": ("PG_PeopleRook", (.9, .88, .82, 1), 0.0, .5),
    # G0 (12-11): the gallery's walls (pg_walls_tripo.py) - the user's Tripo bay baked onto one clean sweep
    "PG | wall": ("PG_Wall", (.6, .1, .1, 1), 0.0, .7),
    "PG | wall_cloth": ("PG_WallCloth", (.6, .05, .08, 1), 0.0, .85),   # its cloth: a seamless tile, in metres
}
KEEP_UVS = ("PG | canvas", "PG | people", "PG | people_dark", "PG | people_rook", "PG | wall", "PG | wall_cloth")


def slot_key(name):
    return name if name.startswith("PG | ") else "PG | " + name


def unity_material(key):
    return SLOTS[slot_key(key)][0]


def slot(name):
    """The Blender material for a slot ("gold" or "PG | gold")."""
    key = slot_key(name)
    if key not in SLOTS:
        raise KeyError("unknown slot %s (pg_kit.SLOTS: %s)" % (key, ", ".join(SLOTS)))
    m = bpy.data.materials.get(key)
    if m is None:
        m = bpy.data.materials.new(key)
        m.use_nodes = True
        p = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        colour, metal, rough = SLOTS[key][1:]
        p.inputs["Base Color"].default_value = colour
        p.inputs["Metallic"].default_value = metal
        p.inputs["Roughness"].default_value = rough
        if key == "PG | glass":
            for s in ("Transmission Weight", "Transmission"):
                if s in p.inputs:
                    p.inputs[s].default_value = 1.0
        m.diffuse_color = colour
    return m


def set_slots(obj, *names):
    obj.data.materials.clear()
    for n in names:
        obj.data.materials.append(slot(n))
    return obj


def preview_materials():
    """For stills: each slot draws the library tile (albedo, alpha = smoothness, normal) on the metre UVs, as Unity will.
    Does nothing for slots the library has no tile for yet (pg_textures.py writes textures/library/pg_textures.json)."""
    info_path = os.path.join(LIB, "pg_textures.json")
    if not os.path.exists(info_path):
        return
    info = json.load(open(info_path, encoding="utf-8"))
    for key, row in SLOTS.items():
        spec = info.get(row[0])
        if spec is None or key in KEEP_UVS:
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
        if os.path.exists(os.path.join(LIB, "%s_Normal.png" % row[0])):
            nm = nt.nodes.new("ShaderNodeNormalMap")
            nt.links.new(img("Normal", False).outputs["Color"], nm.inputs["Color"])
            nt.links.new(nm.outputs["Normal"], p.inputs["Normal"])
        p.inputs["Metallic"].default_value = spec.get("metallic", row[2])


# ------------------------------------------------------------------ UVs

def surface_uvs(obj, salt=0):
    """Metre UVs on a mesh object (the final mesh: modifiers are not applied). Faces in a KEEP_UVS slot keep theirs."""
    keep = {i for i, m in enumerate(obj.data.materials) if m is not None and m.name in KEEP_UVS}
    kept = {}
    if keep and obj.data.uv_layers:
        uv = obj.data.uv_layers[0].data
        for p in obj.data.polygons:
            if p.material_index in keep:
                kept[p.index] = [tuple(uv[li].uv) for li in p.loop_indices]
    while obj.data.uv_layers:
        obj.data.uv_layers.remove(obj.data.uv_layers[0])
    obj.data.uv_layers.new(name="UVMap")
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.transform(obj.matrix_world)
    parts = rcy_kit.surface_uvs(bm, salt)
    bm.transform(obj.matrix_world.inverted())
    bm.to_mesh(obj.data)
    bm.free()
    if kept:
        uv = obj.data.uv_layers[0].data
        for pi, uvs in kept.items():
            for li, u in zip(obj.data.polygons[pi].loop_indices, uvs):
                uv[li].uv = u
    return parts


# ------------------------------------------------------------------ shapes

def new_object(name, bm_or_mesh, collection=None, slots=()):
    if isinstance(bm_or_mesh, bmesh.types.BMesh):
        me = bpy.data.meshes.new(name)
        bm_or_mesh.to_mesh(me)
        bm_or_mesh.free()
    else:
        me = bm_or_mesh
    ob = bpy.data.objects.new(name, me)
    (collection or bpy.context.scene.collection).objects.link(ob)
    for s in slots:
        me.materials.append(slot(s))
    return ob


def lathe(profile, segments=48, close_top=False, close_bottom=False, mat=0, angle=360.0, start=0.0, smooth=True):
    """A turned shape round Blender z: profile = [(radius, height), ...] from the bottom up. Returns a bmesh."""
    bm = bmesh.new()
    full = abs(angle - 360.0) < 1e-6
    count = segments if full else segments + 1
    rings = []
    for i in range(count):
        t = math.radians(start + angle * i / segments)
        c, s = math.cos(t), math.sin(t)
        rings.append([bm.verts.new((r * c, r * s, z)) for r, z in profile])
    span = len(profile) - 1
    for i in range(segments):
        r0, r1 = rings[i], rings[(i + 1) % count]
        for j in range(span):
            if profile[j][0] < 1e-6 and profile[j + 1][0] < 1e-6:
                continue
            vs = [r0[j], r1[j], r1[j + 1], r0[j + 1]]
            if profile[j][0] < 1e-6:
                vs = [r0[j], r1[j + 1], r0[j + 1]]
            elif profile[j + 1][0] < 1e-6:
                vs = [r0[j], r1[j], r0[j + 1]]
            try:
                f = bm.faces.new(vs)
            except ValueError:
                continue
            f.material_index = mat[j] if isinstance(mat, (list, tuple)) else mat
            f.smooth = smooth
    if full:
        for close, j in ((close_bottom, 0), (close_top, span)):
            if close and profile[j][0] > 1e-6:
                ring = [rg[j] for rg in rings]
                f = bm.faces.new(ring if j == span else list(reversed(ring)))
                f.material_index = mat[min(j, span - 1)] if isinstance(mat, (list, tuple)) else mat
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bm.normal_update()
    return bm


def prism(outline, z0, z1, mat=0, bm=None, cap=True):
    """Extrude an outline (x, y; any winding) from z0 to z1 into `bm` (new if None). Returns the bmesh."""
    bm = bm or bmesh.new()
    area = sum(outline[i][0] * outline[(i + 1) % len(outline)][1] - outline[(i + 1) % len(outline)][0] * outline[i][1]
               for i in range(len(outline)))
    pts = outline if area > 0 else list(reversed(outline))
    lo = [bm.verts.new((x, y, z0)) for x, y in pts]
    hi = [bm.verts.new((x, y, z1)) for x, y in pts]
    n = len(pts)
    for i in range(n):
        bm.faces.new((lo[i], lo[(i + 1) % n], hi[(i + 1) % n], hi[i])).material_index = mat
    if cap:
        bm.faces.new(hi).material_index = mat
        bm.faces.new(list(reversed(lo))).material_index = mat
    bm.normal_update()
    return bm


def sweep(section, path, closed=True, mat=0, bm=None, smooth=True):
    """A moulding: the section [(out, up), ...] (out = away from the path's inside, up = towards the viewer) swept along
    a path [(x, y), ...] in Blender's xz plane (a frame faces -y; its front is y < 0). closed: the path is a loop (a frame
    round its opening, mitred at the corners). The section's `out` runs to the path's left (CCW path: outwards).
    Returns the bmesh."""
    bm = bm or bmesh.new()
    n = len(path)
    rings = []
    for i in range(n):
        p = Vector(path[i])
        a = Vector(path[i - 1]) if (closed or i > 0) else p
        b = Vector(path[(i + 1) % n]) if (closed or i < n - 1) else p
        d0 = (p - a).normalized() if (p - a).length > 1e-9 else (b - p).normalized()
        d1 = (b - p).normalized() if (b - p).length > 1e-9 else d0
        n0, n1 = Vector((d0.y, -d0.x)), Vector((d1.y, -d1.x))   # right normals; the outside of a CCW loop
        m = (n0 + n1)
        m = m.normalized() / max(.2, m.normalized().dot(n0)) if m.length > 1e-9 else n0   # mitre
        rings.append([bm.verts.new((p.x + m.x * o, -u, p.y + m.y * o)) for o, u in section])
    k = len(section)
    for i in range(n if closed else n - 1):
        r0, r1 = rings[i], rings[(i + 1) % n]
        for j in range(k - 1):
            f = bm.faces.new((r0[j], r1[j], r1[j + 1], r0[j + 1]))
            f.material_index = mat
            f.smooth = smooth
    bm.normal_update()
    return bm


def bevel(obj, width=.02, segments=3, angle=30.0, harden=True):
    """The round bevel on edges sharper than `angle`, with weighted normals (a modifier: export applies it)."""
    m = obj.modifiers.new("Bevel", "BEVEL")
    m.width = width
    m.segments = segments
    m.limit_method = "ANGLE"
    m.angle_limit = math.radians(angle)
    m.harden_normals = harden
    m.miter_outer = "MITER_ARC"
    try:
        obj.data.shade_smooth()
    except AttributeError:
        for p in obj.data.polygons:
            p.smooth = True
    w = obj.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
    w.keep_sharp = True
    return m


def apply_modifiers(obj):
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(obj.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    old = obj.data
    obj.modifiers.clear()
    obj.data = me
    if old.users == 0:
        bpy.data.meshes.remove(old)
    return obj


def join(objs, name):
    """Join mesh objects into one (modifiers applied first), slots merged by name."""
    objs = [apply_modifiers(o) for o in objs]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = name
    mats = ob.data.materials
    first = {}
    for i, m in enumerate(mats):
        first.setdefault(m.name, i)
    for p in ob.data.polygons:
        p.material_index = first[mats[p.material_index].name]
    for i in reversed(range(len(mats))):
        if first[mats[i].name] != i:
            mats.pop(index=i)
    return ob


def tris(objs):
    dg = bpy.context.evaluated_depsgraph_get()
    return sum(sum(len(p.vertices) - 2 for p in o.evaluated_get(dg).data.polygons) for o in objs if o.type == "MESH")


# ------------------------------------------------------------------ the graybox (pg_blockout.json from Unity)

_dump = None


def dump():
    global _dump
    if _dump is None:
        if not os.path.exists(DUMP):
            raise RuntimeError("no %s: Tools/Run-PortraitGallery.ps1 -Dump, or ChessFight > Pawn Rush > Portrait Gallery > "
                               "Dump Blockout For Blender" % DUMP)
        with open(DUMP, encoding="utf-8") as f:
            _dump = json.load(f)
    return _dump


def unity_matrix(node):
    m = node["matrix"]
    return Matrix([m[0:4], m[4:8], m[8:12], m[12:16]])


def blender_matrix(node):
    return C @ unity_matrix(node) @ C


def node(name, index=0):
    """A graybox node by its name, or by its path when the name has a '/'. index: the index-th of that name."""
    key = "path" if "/" in name else "name"
    hits = [n for n in dump()["nodes"] if n[key] == name]
    if not hits:
        raise KeyError("no graybox object %r in pg_blockout.json" % name)
    return hits[index]


def frame(name, index=0):
    """Blender matrix (location + rotation, no scale) of a graybox object."""
    loc, rot, _ = blender_matrix(node(name, index)).decompose()
    return Matrix.LocRotScale(loc, rot, None)


def at(unity_xyz):
    x, y, z = unity_xyz
    return Vector((x, z, y))


# ------------------------------------------------------------------ export

def _guid(rel):
    return hashlib.md5(("chessfight:" + rel).encode()).hexdigest()


def _write(rel, text):
    path = os.path.join(ROOT, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


def check_slots(meshes, model):
    bad = sorted({o.name for o in meshes for m in o.data.materials if m is None or m.name not in SLOTS})
    if bad:
        raise RuntimeError("export %s: faces outside pg_kit.SLOTS on %s" % (model, bad[:8]))


def export(collection_name, model, zone, frame_name=None, frame_index=0):
    """Every mesh of the collection (modifiers applied) to Models/<zone>/<model>.fbx; see the module text."""
    for rel in (RES_REL, OUT_REL, OUT_REL + "/" + zone):
        if not os.path.exists(os.path.join(ROOT, rel + ".meta")):
            os.makedirs(os.path.join(ROOT, rel), exist_ok=True)
            _write(rel + ".meta", "fileFormatVersion: 2\nguid: %s\n%s" % (_guid(rel), FOLDER_META))
    col = bpy.data.collections[collection_name]
    meshes = [o for o in col.all_objects if o.type == "MESH"]
    check_slots(meshes, model)
    to_local = frame(frame_name, frame_index).inverted() if frame_name else Matrix.Identity(4)
    # A place given just before has not reached matrix_world yet: the east spare boards (pg_g5_export) went out without
    # theirs and lay in the middle of the gallery's entrance (found 12-26).
    bpy.context.view_layer.update()
    saved = {o: o.matrix_world.copy() for o in meshes}
    rel = "%s/%s/%s.fbx" % (OUT_REL, zone, model)
    tri_mods = []   # every face out as triangles (Unity drops concave n-gons; bh_kit 11-19)
    for o in meshes:
        tm = o.modifiers.new("pg_kit export triangulate", "TRIANGULATE")
        tm.quad_method = "BEAUTY"
        tm.ngon_method = "BEAUTY"
        tm.keep_custom_normals = True
        tri_mods.append((o, tm))
    try:
        for o in meshes:
            if o.parent is None or o.parent not in saved:
                o.matrix_world = to_local @ saved[o]
        bpy.ops.object.select_all(action="DESELECT")
        for o in meshes:
            o.hide_set(False); o.hide_viewport = False; o.select_set(True)
        missed = [o.name for o in meshes if not o.select_get()]
        if missed:
            raise RuntimeError("export %s: not selectable: %s" % (model, missed))
        bpy.context.view_layer.objects.active = meshes[0]
        bpy.ops.export_scene.fbx(filepath=os.path.join(ROOT, rel), use_selection=True, object_types={"MESH"},
                                 apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
                                 bake_anim=False, use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False,
                                 path_mode="AUTO", embed_textures=False, colors_type="LINEAR")
    finally:
        for o, m in saved.items():
            o.matrix_world = m
        for o, tm in tri_mods:
            o.modifiers.remove(tm)
    if not os.path.exists(os.path.join(ROOT, rel + ".meta")):
        with open(FBX_META_TEMPLATE, encoding="utf-8") as f:
            lines = f.read().split("\n")
        lines[1] = "guid: " + _guid(rel)
        _write(rel + ".meta", "\n".join(lines))
    print("[pg_kit] exported", rel, len(meshes), "objects", tris(meshes), "tris", "frame", frame_name or "section")
    return rel


# ------------------------------------------------------------------ stills (compare pictures: the sheet cell beside the render)

def still_setup(width=900, height=900, lens=70):
    """White ground, a key and a fill like the Codex sheets' soft studio light; returns (scene, camera)."""
    sc = bpy.context.scene
    engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.view_settings.view_transform = "Standard"
    sc.render.resolution_x, sc.render.resolution_y = width, height
    w = sc.world or bpy.data.worlds.new("pg white")
    sc.world = w
    w.use_nodes = True
    nt = w.node_tree
    bg = next(n for n in nt.nodes if n.type == "BACKGROUND")
    bg.inputs[1].default_value = .9
    # The camera sees white (like the sheets); reflections see a studio: a warm bright top, a darker brown floor, so the
    # gilt reads as gold and not as a white mirror.
    if not any(n.type == "LIGHT_PATH" for n in nt.nodes):
        tc = nt.nodes.new("ShaderNodeTexCoord")
        sep = nt.nodes.new("ShaderNodeSeparateXYZ")
        ramp = nt.nodes.new("ShaderNodeValToRGB")
        ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[1].position = .42, .62
        ramp.color_ramp.elements[0].color = (.55, .42, .26, 1)
        ramp.color_ramp.elements[1].color = (1.0, .93, .8, 1)
        mr = nt.nodes.new("ShaderNodeMapRange")
        mr.inputs["From Min"].default_value, mr.inputs["From Max"].default_value = -1, 1
        lp = nt.nodes.new("ShaderNodeLightPath")
        mix = nt.nodes.new("ShaderNodeMixRGB")
        mix.inputs[2].default_value = (1, 1, 1, 1)
        nt.links.new(tc.outputs["Generated"], sep.inputs[0])
        nt.links.new(sep.outputs["Z"], mr.inputs["Value"])
        nt.links.new(mr.outputs["Result"], ramp.inputs["Fac"])
        nt.links.new(ramp.outputs["Color"], mix.inputs[1])
        nt.links.new(lp.outputs["Is Camera Ray"], mix.inputs[0])
        nt.links.new(mix.outputs["Color"], bg.inputs[0])
    for name, rot, e in (("pg key", (math.radians(50), 0, math.radians(-35)), 3.0),
                         ("pg fill", (math.radians(65), 0, math.radians(150)), 1.0)):
        if name not in bpy.data.objects:
            l = bpy.data.objects.new(name, bpy.data.lights.new(name, "SUN"))
            l.data.energy = e
            l.rotation_euler = rot
            sc.collection.objects.link(l)
    cam = bpy.data.objects.get("pg cam") or bpy.data.objects.new("pg cam", bpy.data.cameras.new("pg cam"))
    if cam.name not in sc.collection.objects:
        sc.collection.objects.link(cam)
    cam.data.lens = lens
    sc.camera = cam
    return sc, cam


def aim(cam, target, yaw_deg, pitch_deg, dist):
    """Camera `dist` from target, yaw 0 = from the front (-y), positive = from the right, pitch up."""
    a, p = math.radians(yaw_deg), math.radians(pitch_deg)
    d = Vector((math.sin(a) * math.cos(p), -math.cos(a) * math.cos(p), math.sin(p)))
    cam.location = Vector(target) + d * dist
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()


def _img(path):
    import numpy as np
    im = bpy.data.images.load(path)
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    return a.reshape(h, w, 4)


def compare(ref_png, render_png, out_png, height=700):
    """The sheet's cell (left) beside the render (right), both `height` tall, into out_png."""
    import numpy as np

    def fit(a):
        h, w = a.shape[:2]
        s = height / h
        yi = np.minimum((np.arange(height) / s).astype(int), h - 1)
        xi = np.minimum((np.arange(int(w * s)) / s).astype(int), w - 1)
        return a[yi][:, xi]
    l, r = fit(_img(ref_png)), fit(_img(render_png))
    c = np.ones((height, l.shape[1] + r.shape[1] + 20, 4), np.float32)
    c[:, :l.shape[1]] = l
    c[:, l.shape[1] + 20:] = r
    o = bpy.data.images.new(os.path.basename(out_png), c.shape[1], height)
    o.pixels.foreach_set(np.ascontiguousarray(c).ravel())
    o.filepath_raw = out_png
    o.file_format = "PNG"
    o.save()
    bpy.data.images.remove(o)
    return out_png
