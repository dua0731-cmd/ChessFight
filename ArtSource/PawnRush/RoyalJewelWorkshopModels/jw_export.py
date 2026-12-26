"""The jewel workshop's models to Unity (R1123, 12-22; the user: "경량화, LOD 적용시키고 unity에 넣어줘").

    blender -b --factory-startup --python jw_export.py -- near     -> Resources/RoyalJewelWorkshop/Models/<zone>/JW_*.fbx
    blender -b --factory-startup --python jw_export.py -- far      -> .../<zone>/LOD/JW_*_LOD1.fbx (after near: jw_export.json)

    ... near JW_Yard,JW_Gems,JW_SieveStones    only the files whose names start so (12-25); then the same with far

The map is built as jw_map.py builds it, lightened (jw_light.json), and written in two kinds:
  Static  one FBX a group of the map (JW_Hall, JW_Outside, JW_Yard, JW_Gems, JW_Lofts, JW_Machines, JW_Lights, JW_Dressing), in the
          builder's frame. A piece over CUT m long is cut in CELL m cells "<name> i_j" (as the menagerie's rm_export.py: along
          the cells' borders, its shading carried over the cut). Pieces of under SMALL triangles are joined into one mesh a
          cell ("<group> small i_j_k"): 150 ceiling rosettes are a dozen draws, not 150. The rest keep their own objects and
          share their mesh (41 capitals = one mesh).
  Movers  one FBX a moving device's part, in its grey object's own frame (MOVERS): RoyalJewelWorkshopDressing hangs it there.
The far file has the same object names, so the dressing pairs a part and its half by name.
"""
import json, math, os, sys
import bpy, bmesh
import numpy as np
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import jw_kit as k, jw_map as m
from jw_kit import move, rot
import pg_kit as pg

OUT = "Assets/Resources/RoyalJewelWorkshop/Models"
CELL, CUT, SMALL = 16.0, 20.0, 900
KEEP_MAX, MIN_HALF = .8, 300      # the walls' flat piers get a half whatever they weigh: it is there for its square edges
ON_BORDER = 1e-4
I = move(0, 0, 0)
JOB = os.path.join(k.HERE, "jw_export.json")


def chain_piece(b):
    """.6 m of the claws' three chains, hung end to end from the hub up (the dressing hides what is past the trolley)."""
    for q in (-.15, 0, .15):
        with b.at(move(q, 0, 0) @ rot(-90, "Y")):              # (four links: an odd number met its neighbour piece unturned)
            m.y3.links(b, .6, .15, .058, .023, 4, 8)


# fbx -> [(the map's object, its place in the grey object's frame)]
MOVERS = {
    # (12-25: the collars on the shaft go with the chains, not the tray: it tips under a pawn now, SieveGive)
    "JW_Sieve": [("sieve 1", I)], "JW_SieveChains": [("sieve 1 chains", I), ("sieve collars 1", move(0, 0, 10))],
    **{"JW_SieveStones%d" % i: [("sieve %d stones" % i, I)] for i in range(1, 6)},
    "JW_ClawTrolley": [("claw trolley 1", I)], "JW_ClawHub": [("claw hub 1", I)], "JW_ClawJaw": [("claw jaw 1-1", rot(90))],
    "JW_ClawStone": [("claw stone 1", I)], "JW_ClawChain": [("claw chain piece", I)],
    "JW_SawCart": [("saw cart 1", I)], "JW_SawBlade": [("saw blade 1", rot(90, "X"))],
    "JW_Grindstone1": [("grindstone 1", I)], "JW_Grindstone1With": [("grindstone 3", I)],
    "JW_Grindstone2": [("grindstone 6", rot(90))], "JW_Grindstone2With": [("grindstone 8", rot(90))],
    "JW_BeltPulley": [("belt pulley", I)],
    "JW_Mirror": [("mirror 1", rot(180))], "JW_PolishArm": [("polishing arm", I)],
    "JW_CatchingFrame1": [("catching frame 1-1", I)], "JW_CatchingFrame2": [("catching frame 2-1", rot(90))],
}
# the map's objects that are such parts (or Unity's own: the frames' lamps are its lit balls)
MOVING = ("sieve 1", "sieve 2", "sieve 3", "sieve 4", "sieve 5", "sieve collars", "claw trolley", "claw hub", "claw jaw", "claw stone",
          "claw chain", "saw cart", "saw blade", "polishing arm", "catching frame lamp")


def moving(n):
    if n.startswith(("polishing arm head", "polishing arm rod")):
        return False
    if n.startswith("grindstone "):
        return n[11:].split(".")[0].isdigit()
    if n.startswith("mirror "):
        return n[7:].split(".")[0].isdigit()
    if n.startswith("catching frame "):
        return not n.startswith("catching frame wall")
    return n.startswith(MOVING)


def triangulated(me):
    ob = bpy.data.objects.new("t", me)
    bpy.context.scene.collection.objects.link(ob)
    t = ob.modifiers.new("t", "TRIANGULATE")
    t.quad_method, t.ngon_method, t.keep_custom_normals = "BEAUTY", "BEAUTY", True
    dg = bpy.context.evaluated_depsgraph_get()
    new = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    bpy.data.objects.remove(ob)
    return new


def normals(me):
    n = np.empty(len(me.loops) * 3, np.float32)
    me.corner_normals.foreach_get("vector", n)
    return n


def set_normals(me, n):
    n = n.reshape(-1, 3)
    n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    me.normals_split_custom_set([tuple(x) for x in n.tolist()])


def baked(me, mats):
    """One mesh of me at every matrix of mats, its shading with it."""
    parts = []
    for mm in mats:
        c = me.copy()
        c.transform(mm)
        parts.append(c)
    return parts


def join(name, meshes):
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    shade = bm.loops.layers.float_vector.new("shade")
    mats = []
    for me in meshes:
        me.attributes.new("shade", "FLOAT_VECTOR", "CORNER").data.foreach_set("vector", normals(me))
        me.uv_layers[0].name = "UVMap"
        slot = []
        for x in me.materials:
            if x not in mats:
                mats.append(x)
            slot.append(mats.index(x))
        i = np.empty(len(me.polygons), np.int32)
        me.polygons.foreach_get("material_index", i)
        me.polygons.foreach_set("material_index", np.array(slot, np.int32)[i])
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
    out = bpy.data.meshes.new(name)
    bm.to_mesh(out)
    bm.free()
    for x in mats:
        out.materials.append(x)
    reshade(out)
    return out


def reshade(me):
    n = np.empty(len(me.loops) * 3, np.float32)
    me.attributes["shade"].data.foreach_get("vector", n)
    me.attributes.remove(me.attributes["shade"])
    set_normals(me, n)


def cells(me):
    """{(i, j): the part of me in that CELL m cell}, cut along the borders."""
    if "shade" not in me.attributes:
        me.attributes.new("shade", "FLOAT_VECTOR", "CORNER").data.foreach_set("vector", normals(me))
    if "custom_normal" in me.attributes:
        me.attributes.remove(me.attributes["custom_normal"])
    bm = bmesh.new()
    bm.from_mesh(me)
    co = np.array([v.co for v in bm.verts])
    area = sum(f.calc_area() for f in bm.faces)
    for axis in (0, 1):
        for i in range(math.ceil(co[:, axis].min() / CELL), math.floor(co[:, axis].max() / CELL) + 1):
            at, way = Vector((0, 0, 0)), Vector((0, 0, 0))
            at[axis], way[axis] = i * CELL, 1
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=ON_BORDER, plane_co=at, plane_no=way)
    after = sum(f.calc_area() for f in bm.faces)
    if abs(after - area) > 1e-3 * area:
        raise RuntimeError("%s: %.3f m2 before the cut, %.3f after" % (me.name, area, after))
    key = [(math.floor(c.x / CELL), math.floor(c.y / CELL)) for c in (f.calc_center_median() for f in bm.faces)]
    whole = bpy.data.meshes.new("cut")
    bm.to_mesh(whole)
    bm.free()
    out = {}
    for q in sorted(set(key)):
        bm = bmesh.new()
        bm.from_mesh(whole)
        bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[f for f, kk in zip(bm.faces[:], key) if kk != q], context="FACES")
        one = bpy.data.meshes.new("%s %d_%d" % (me.name, *q))
        bm.to_mesh(one)
        bm.free()
        for x in me.materials:
            one.materials.append(x)
        used = np.empty(len(one.polygons), np.int32)               # only the materials it uses: each is a draw
        one.polygons.foreach_get("material_index", used)
        keep = sorted(set(used.tolist()))
        one.polygons.foreach_set("material_index", np.searchsorted(keep, used).astype(np.int32))
        mats = [me.materials[i] for i in keep]
        one.materials.clear()
        for x in mats:
            one.materials.append(x)
        one.polygons.foreach_set("material_index", np.searchsorted(keep, used).astype(np.int32))
        reshade(one)
        out[q] = one
    return out


def write(zone, model, obs, far):
    for o in bpy.data.objects:
        o.select_set(False)
    names = {}
    for o, name in obs:
        o.name = name
        if o.name != name:
            raise RuntimeError("%s: the name %s is taken (%s)" % (model, name, o.name))
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0][0]
    folder = OUT + "/" + zone + ("/LOD" if far else "")
    rel = "%s/%s%s.fbx" % (folder, model, "_LOD1" if far else "")
    p = "Assets/Resources"
    for q in folder.split("/")[2:]:
        p += "/" + q
        os.makedirs(os.path.join(k.ROOT, p), exist_ok=True)
        if not os.path.exists(os.path.join(k.ROOT, p + ".meta")):
            pg._write(p + ".meta", "fileFormatVersion: 2\nguid: %s\n%s" % (pg._guid(p), pg.FOLDER_META))
    bpy.ops.export_scene.fbx(filepath=os.path.join(k.ROOT, rel), use_selection=True, object_types={"MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y", bake_anim=False, use_mesh_modifiers=False,
                             mesh_smooth_type="FACE", add_leaf_bones=False, path_mode="AUTO", embed_textures=False, colors_type="LINEAR")
    if not os.path.exists(os.path.join(k.ROOT, rel + ".meta")):
        lines = open(pg.FBX_META_TEMPLATE, encoding="utf-8").read().split("\n")
        lines[1] = "guid: " + pg._guid(rel)
        pg._write(rel + ".meta", "\n".join(lines))
    n = sum(k.tri_count(o.data) for o, _ in obs)
    print("[jw export] %-28s %4d objects %3d meshes %8d tris %6.1f MB" % (os.path.basename(rel), len(obs), len({o.data.name for o, _ in obs}), n,
          os.path.getsize(os.path.join(k.ROOT, rel)) / 1e6), flush=True)
    return n


def main(far, only=()):
    def wanted(model):
        return not only or model.startswith(tuple(only))
    pg.ROOT = k.ROOT
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    m.lighten(1 if far else 0)
    m.k.preview_materials, keep = (lambda: None), m.k.preview_materials
    m.build_all()
    piece = m.mesh("claw chain piece", chain_piece)
    pulley = m.mesh("belt pulley", m.m4.belt_pulley)
    job = json.load(open(JOB)) if far or only else {"static": {}, "tris": {}}
    half = {}                                       # a one-off run's far half: collapsed whole, before the cut
    groups, byname = {}, {}
    for g, c in m.ROOT.items():
        for o in list(c.objects):
            n = o.name[3:] if o.name.startswith("JW ") else o.name
            byname[n] = (o.data, o.matrix_world.copy())
            if not moving(n):
                groups.setdefault("outside" if n == "outside" else g, []).append((n, o.data, o.matrix_world.copy()))
    byname["claw chain piece"] = (piece, I)
    byname["belt pulley"] = (pulley, I)
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    done = {}

    def ready(me):
        if me.name not in done:
            src = me
            if far and me.name[3:] not in m.MAKE:
                src = k.collapse(me.copy(), .7)
            done[me.name] = triangulated(src)
            done[me.name].name = me.name + " tri"
        return done[me.name]

    def obj(name, me, mm=I):
        o = bpy.data.objects.new("tmp", me)
        bpy.context.scene.collection.objects.link(o)
        o.matrix_world = mm
        return o, name

    def kept(name, me):
        """near: note the count; far: is its half worth having?"""
        n = k.tri_count(me)
        if not far:
            job["tris"][name] = n
            return True
        was = job["tris"].get(name)
        return was is not None and was >= (20 if name.startswith(("pier ", "hall small")) else MIN_HALF) and n <= KEEP_MAX * was

    total = 0
    for g, pieces in groups.items():
        if not wanted("JW_" + g.capitalize()):
            continue
        obs, small = [], {}
        for n, me, mm in pieces:
            t = ready(me)
            if not far:
                c = [mm @ Vector(p) for p in obj("", t)[0].bound_box]
                size = max(max(p[i] for p in c) - min(p[i] for p in c) for i in range(3))
                tri = k.tri_count(t)
                job["static"][n] = "cut" if size > CUT and tri > 1500 else "small" if tri < SMALL and size < CELL else "own"
            how = job["static"][n]
            if how == "cut":
                one = t.copy()
                one.name = n
                one.transform(mm)
                for q, cell in cells(one).items():
                    name = "%s %d_%d" % (n, *q)
                    if kept(name, cell):
                        obs.append(obj(name, cell))
            elif how == "small":
                p = mm.translation
                small.setdefault((math.floor(p.x / CELL), math.floor(p.y / CELL), math.floor(p.z / CELL)), []).append((t, mm))
            elif kept(n, t):
                obs.append(obj(n, t, mm))
        for q, list_ in small.items():
            name = "%s small %d_%d_%d" % (g, *q)
            one = join(name, [x for t, mm in list_ for x in baked(t, [mm])])
            if kept(name, one):
                obs.append(obj(name, one))
        if obs:
            total += write("Static", "JW_" + g.capitalize(), obs, far)
        for o in list(bpy.data.objects):
            bpy.data.objects.remove(o)
    for model, parts in MOVERS.items():
        if not wanted(model):
            continue
        obs = [obj(n, ready(byname[n][0]), mm) for n, mm in parts if kept(model + "/" + n, ready(byname[n][0]))]
        if obs:
            write("Movers", model, obs, far)
        for o in list(bpy.data.objects):
            bpy.data.objects.remove(o)
    if not far:
        json.dump(job, open(JOB, "w"), indent=0, sort_keys=True)
    print("[jw export] static total", total)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    main(args[0] == "far", args[1].split(",") if len(args) > 1 else ())
