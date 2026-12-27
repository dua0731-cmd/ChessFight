"""The menagerie's models to Unity, light and in cells with far halves (R1121 step 8, 2026-12-21: the user "Unity에 걸기"
after the lightening and LOD of PLAN 7).

    blender -b --factory-startup --python rm_export.py -- [z1 z2/board ...] [out=<folder>]
        (all zones when none is named; z2/board: one model of a zone; out: into <folder>/Assets/Resources/... - a trial)

For each zone: opens rm_z<N>_*_lite.blend (rm_lighten.py lite: the lightened models and their hidden "_LOD1" halves),
cuts every model that spans the zone into CELL-metre cells - a model is one mesh over tens of metres, so whole it is
always big on screen and Unity would never switch it to its half (PLAN 7; the garden's and the carriage yard's
split_cells) - names the cells "<object> <i>_<j>" and the halves' cells "<object> <i>_<j>_LOD1", and writes
Resources/RoyalMenagerie/Models/<zone>/<model>.fbx with LOD/<model>_LOD1.fbx (rm_kit.export). A cell under MIN_PART
triangles keeps no half (as the kitchen); so does one whose half keeps more than KEEP_MAX of it.

Only the section-frame models are cut; the meat lump (zone 1, in its own frame, hung on every moving ball) goes whole
with its half. Both the model and its half are cut along the cells' borders themselves (12-22, cut()), so a cell and its
half cover the same ground whatever its neighbours show. Until then every face went whole to the cell of its middle, the
near ones and the half's each for themselves: the pool's floor - a few big faces, others in the half - lay in one cell
near and in the next one far, and where the two showed different levels it was drawn by neither (dark gaps under the
water, the user 12-22: "바닥 틈 고쳐"; 505 of its 1,640 m2 could go). The shading is carried over the cuts corner by corner.
The zone blends and the lite blends are not saved.
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rm_kit as k   # noqa: E402

CELL = 16.0
ON_BORDER = 1e-4      # closer to a border than this (m) is on it: no slivers
MIN_PART = 1500
KEEP_MAX = .8
ZONES = {
    "z1": ("rm_z1_tigers_lite.blend", (("lines", "RM_Z1_Lines"), ("rail", "RM_Z1_PitRail"), ("meat", "RM_Z1_Meat"))),
    "z2": ("rm_z2_elephants_lite.blend", (("board", "RM_Z2_Board"), ("fence", "RM_Z2_Fence"), ("gates", "RM_Z2_Gates"),
                                          ("hay", "RM_Z2_HayRack"))),       # (the net and the saddle: rm_z2_saddle.py)
    "z3": ("rm_z3_east_lite.blend", (("tiers", "RM_Z3_Tiers"), ("haha", "RM_Z3_Haha"), ("pens", "RM_Z3_Pens"),
                                     ("props", "RM_Z3_Props"))),
    "z4": ("rm_z4_pond_lite.blend", (("beach", "RM_Z4_Beach"), ("pond", "RM_Z4_Pond"), ("bridge", "RM_Z4_Bridge"),
                                     ("rocks", "RM_Z4_Rocks"), ("basin", "RM_Z4_Basin"))),
    "z5": ("rm_z5_observatory_lite.blend", (("steps", "RM_Z5_Steps"), ("plinth", "RM_Z5_Plinth"),
                                            ("pavilion", "RM_Z5_Pavilion"), ("bridge", "RM_Z5_Bridge"))),
    "z6": ("rm_z6_cage_lite.blend", (("cage", "RM_Z6_Cage"), ("gate", "RM_Z6_Gate"), ("floor", "RM_Z6_Floor"),
                                     ("carpets", "RM_Z6_Carpets"))),
}
WHOLE = {"RM z1 meat"}


def _tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def _cell_keys(o):
    m = o.matrix_world
    return [(math.floor((m @ p.center).x / CELL), math.floor((m @ p.center).y / CELL)) for p in o.data.polygons]


def _world(o):
    v = np.empty(len(o.data.vertices) * 3, np.float64)
    o.data.vertices.foreach_get("co", v)
    m = np.array(o.matrix_world)
    return v.reshape(-1, 3) @ m[:3, :3].T + m[:3, 3]


def _area(me):
    a = np.empty(len(me.polygons), np.float64)
    me.polygons.foreach_get("area", a)
    return float(a.sum())


SHADE = "rm shade"      # the corner normals, carried through the cut and the separation


def _corner_normals(o):
    """o's shading as it is; a half has none of its own (Blender's smooth normals bent its big floors 11 degrees towards
    the small stones beside them), so there the big faces rule, as on the near models' weighted normals."""
    me = o.data
    n = np.empty(len(me.loops) * 3, np.float32)
    me.corner_normals.foreach_get("vector", n)
    if me.has_custom_normals:
        return n
    w = o.modifiers.new("rm weighted", "WEIGHTED_NORMAL")
    w.keep_sharp = True
    e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
    if len(e.loops) != len(me.loops):
        raise RuntimeError("%s: the modifiers change the mesh" % o.name)
    f = np.empty(len(me.loops) * 3, np.float32)
    e.corner_normals.foreach_get("vector", f)
    o.modifiers.remove(w)
    n, f = n.reshape(-1, 3), f.reshape(-1, 3)
    return np.where(np.linalg.norm(f, axis=1, keepdims=True) > .5, f, n).ravel()     # (0, 0, 0) at a zero-length edge


def cut(o):
    """Cuts the faces of o that cross a cell's border along it (a vertical plane every CELL metres in x and y)."""
    me = o.data
    n = _corner_normals(o)
    if me.has_custom_normals:
        me.attributes.remove(me.attributes["custom_normal"])
    me.attributes.new(SHADE, "FLOAT_VECTOR", "CORNER").data.foreach_set("vector", n)
    v, before, m = _world(o), _area(me), o.matrix_world
    bm = bmesh.new()
    bm.from_mesh(me)
    for axis in (0, 1):
        for i in range(math.ceil(v[:, axis].min() / CELL), math.floor(v[:, axis].max() / CELL) + 1):
            at, way = Vector((0, 0, 0)), Vector((0, 0, 0))
            at[axis], way[axis] = i * CELL, 1
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=ON_BORDER,
                                   plane_co=m.inverted() @ at, plane_no=(m.to_3x3().transposed() @ way).normalized())
    bm.to_mesh(me)
    bm.free()
    me.update()
    after = _area(me)
    if abs(after - before) > 1e-4 * before:
        raise RuntimeError("%s: %.3f m2 before the cut, %.3f after" % (o.name, before, after))
    v, far_out = _world(o), 0.0
    for p, key in zip(me.polygons, _cell_keys(o)):
        q = v[list(p.vertices)][:, :2] - np.array(key) * CELL
        far_out = max(far_out, float(-q.min()), float(q.max()) - CELL)
    if far_out > 10 * ON_BORDER:
        raise RuntimeError("%s: a face still reaches %.4f m past its cell" % (o.name, far_out))


def shade(o):
    """The carried corner normals back on a cut piece, as custom normals (its own, so no seam at a cell's border)."""
    me = o.data
    n = np.empty(len(me.loops) * 3, np.float32)
    me.attributes[SHADE].data.foreach_get("vector", n)
    me.attributes.remove(me.attributes[SHADE])
    n = n.reshape(-1, 3)
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    me.normals_split_custom_set([tuple(x) for x in n])


def split(o, base):
    """Cuts o into cells; returns {cell: object}. base: the cells' name stem (the LOD0 object's name)."""
    suffix = "_LOD1" if o.name.endswith("_LOD1") else ""
    keep_hidden = o.hide_viewport, o.hide_render
    o.hide_viewport = False
    o.hide_set(False)
    bpy.context.view_layer.update()      # a hidden copy's matrix_world is identity until evaluated (the kitchen's 12-14 bug)
    cut(o)
    out = {}
    while True:
        keys = _cell_keys(o)
        cells = sorted(set(keys))
        if len(cells) <= 1:
            key = cells[0] if cells else (0, 0)
            o.name = "%s %d_%d%s" % (base, key[0], key[1], suffix)
            out[key] = o
            break
        key = cells[0]
        sel = [kk == key for kk in keys]
        o.data.polygons.foreach_set("select", sel)
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_mode(type="FACE")
        bpy.ops.object.mode_set(mode="OBJECT")
        o.data.polygons.foreach_set("select", sel)
        o.data.update()
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.separate(type="SELECTED")
        bpy.ops.object.mode_set(mode="OBJECT")
        new = [x for x in bpy.context.selected_objects if x is not o][0]
        new.name = "%s %d_%d%s" % (base, key[0], key[1], suffix)
        out[key] = new
    for x in out.values():
        shade(x)
        x.hide_viewport, x.hide_render = keep_hidden
    return out


def zone(z, only=()):
    blend, models = ZONES[z]
    bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, blend))
    report = []
    for key, model in models:
        if only and key not in only:
            continue
        col_name = "RM %s %s" % (z, key)
        col = bpy.data.collections[col_name]
        obs = [o for o in col.all_objects if o.type == "MESH"]
        for o in obs:
            half = bpy.data.objects.get(o.name + "_LOD1")
            if o.name in WHOLE:
                if half is not None and _tris(half) > KEEP_MAX * _tris(o):
                    bpy.data.objects.remove(half)
                continue
            base = o.name
            near = split(o, base)
            far = split(half, base) if half is not None else {}
            for cell, f in list(far.items()):
                n = near.get(cell)
                if n is not None and base.endswith(" wall"):
                    continue                              # laid stone: its far mesh is for the joints, not for the weight (12-27)
                if n is None or _tris(n) < MIN_PART or _tris(f) > KEEP_MAX * _tris(n):
                    bpy.data.objects.remove(f)
                    far.pop(cell)
        bpy.context.view_layer.update()
        near_obs = [o for o in col.all_objects if o.type == "MESH"]
        far_obs = [bpy.data.objects.get(o.name + "_LOD1") for o in near_obs]
        far_obs = [f for f in far_obs if f is not None]
        out = k.export(col_name, model, z.upper(), None, lod=True)
        line = "%s %s: %d cells, %d tris; %d halves, %d -> %d tris  %s" % (
            z.upper(), model, len(near_obs), sum(_tris(o) for o in near_obs), len(far_obs),
            sum(_tris(bpy.data.objects[f.name[:-5]]) for f in far_obs), sum(_tris(f) for f in far_obs), out)
        print("[rm export] " + line, flush=True)
        report.append(line)
    return report


def main(argv):
    trial = [a[4:] for a in argv if a.startswith("out=")]
    wanted = {}
    for a in [a.lower() for a in argv if not a.startswith("out=")] or list(ZONES):
        z, _, key = a.partition("/")
        if key and key not in [m[0] for m in ZONES[z][1]]:
            raise SystemExit("no model %s in %s" % (key, z))
        wanted.setdefault(z, []).append(key)
    if trial:
        k._pg.ROOT = os.path.abspath(trial[0])
    lines = []
    for z, keys in wanted.items():
        lines += zone(z, () if "" in keys else keys)
    if trial:
        return
    with open(os.path.join(HERE, "stills", "lighten", "export_report.txt"), "a", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
