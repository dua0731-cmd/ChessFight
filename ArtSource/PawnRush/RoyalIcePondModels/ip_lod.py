"""Royal ice pond far halves and cells (R1120 step 7, 2026-12-21: the user "다음 경량화 LOD작업 진행해").

    blender -b --factory-startup --python ip_lod.py -- make [--dry] <Zone>/<model> [...]      (z1: the base's models)
    blender -b --factory-startup --python ip_lod.py -- check <Zone>/<model> [...]

Works on the FBX as Unity has it (Resources/RoyalIcePond/Models/<Zone>/<model>.fbx, ip_kit.export) - the zone scripts and
blends are not touched, so any zone's model can go through it and come out drawn the same:

  1. cells: an object over SPLIT metres with MIN_PART+ triangles is cut into CELL-metre cells (faces go to the cell of
     their middle, so nothing is cut in two; Blender's separate keeps the custom normals), named "<object> <i>_<j>".
     Whole, a 70 m band or a 200 m snow ground is always big on screen and Unity would never switch it to its half (the
     menagerie's rm_export, the garden's and the carriage yard's split_cells); cut, the cells far away go to their
     halves and the ones out of view are not drawn at all. Only a model with such an object is written again (LOD0);
     the others keep their FBX as it is.
  2. far halves: each object / cell of MIN_PART+ triangles gets a copy "<name>_LOD1" collapsed to LOD_RATIO, its loose
     pieces under SMALL metres (snow lumps, rivets, nail heads) left out, smooth by LOD_SHARP degrees (the menagerie's
     rm_lighten lite). A half that keeps more than KEEP_MAX of its cell is dropped (it would save nothing).
     ip_kit.export writes them to Models/<Zone>/LOD/<model>_LOD1.fbx under the same names as their cells;
     RoyalIcePondDressing.Lod.cs pairs them by name and puts each pair in a LOD group.

`make` checks what it wrote: the new LOD0 read back has the same triangles per material, the same box and the same
faces' middles (summed) as the old one, else it stops before anything is written (--dry writes under the scratch
folder given by IP_LOD_DRY instead of the project). `check` prints a model's objects, cells and halves.
Lightening (fewer triangles near): see PLAN.md step 7 - what was tried and what was kept.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ip_kit as k   # noqa: E402

_pg = k._pg
CELL = 16.0          # metres: the menagerie's cells
SPLIT = 20.0         # an object longer than this (its box's longest side) is cut
MIN_PART = 1500      # triangles: an object / cell under this keeps no half (the kitchen's, the menagerie's)
KEEP_MAX = .8
LOD_RATIO = .5
LOD_SHARP = 30.0
SMALL = .1           # metres: a loose piece under this is left out of the half

Z1 = ("Bank/ip_bank", "Entry/ip_entry", "Entry/ip_yard", "Ice/ip_ice", "Ice/ip_saw_cart", "Sled/ip_sled")


def _fbx(path_key):
    return os.path.join(k.ROOT, _pg.OUT_REL, path_key + ".fbx")


def _tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def _ext(o):
    pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
    return max(max(p[i] for p in pts) - min(p[i] for p in pts) for i in range(3))


def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path, use_custom_normals=True)
    bpy.context.view_layer.update()
    return [o for o in bpy.context.scene.objects if o.type == "MESH"]


def stats(obs):
    """Triangles per material, the world box, the summed face middles (to 1 mm), for comparing two loads."""
    per, lo, hi, mid = {}, Vector((1e9,) * 3), Vector((-1e9,) * 3), [0.0, 0.0, 0.0]   # summed in doubles
    for o in obs:
        m = o.matrix_world
        mats = [s.material.name if s.material else "-" for s in o.material_slots]
        for p in o.data.polygons:
            name = mats[p.material_index] if p.material_index < len(mats) else "-"
            per[name] = per.get(name, 0) + len(p.vertices) - 2
            c = m @ p.center
            for i in range(3):
                mid[i] += c[i] * (len(p.vertices) - 2)
        for c in o.bound_box:
            w = m @ Vector(c)
            lo = Vector(map(min, lo, w))
            hi = Vector(map(max, hi, w))
    return per, lo, hi, mid


def same(a, b):
    pa, la, ha, ma = a
    pb, lb, hb, mb = b
    bad = []
    if pa != pb:
        bad.append("triangles per material %s != %s" % (pa, pb))
    if (la - lb).length > .002 or (ha - hb).length > .002:
        bad.append("box %s..%s != %s..%s" % (tuple(la), tuple(ha), tuple(lb), tuple(hb)))
    n = max(1, sum(pa.values()))
    moved = math.sqrt(sum((x - y) ** 2 for x, y in zip(ma, mb))) / n
    if moved > .0005:
        bad.append("face middles moved %.4f m on average" % moved)
    return bad


def _cell_keys(o):
    m = o.matrix_world
    return [(math.floor((m @ p.center).x / CELL), math.floor((m @ p.center).y / CELL)) for p in o.data.polygons]


def split(o):
    """rm_export.split: cuts o into cells named "<o> <i>_<j>"; returns the cells."""
    base = o.name
    out = []
    while True:
        keys = _cell_keys(o)
        cells = sorted(set(keys))
        if len(cells) <= 1:
            key = cells[0] if cells else (0, 0)
            o.name = "%s %d_%d" % (base, key[0], key[1])
            out.append(o)
            break
        key = cells[0]
        sel = [kk == key for kk in keys]
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_mode(type="FACE")
        bpy.ops.mesh.select_all(action="DESELECT")
        bpy.ops.object.mode_set(mode="OBJECT")
        o.data.polygons.foreach_set("select", sel)
        o.data.update()
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.separate(type="SELECTED")
        bpy.ops.object.mode_set(mode="OBJECT")
        new = [x for x in bpy.context.selected_objects if x is not o][0]
        new.name = "%s %d_%d" % (base, key[0], key[1])
        out.append(new)
    for x in out:
        with bpy.context.temp_override(object=x, active_object=x, selected_objects=[x], selected_editable_objects=[x]):
            bpy.ops.object.material_slot_remove_unused()
    return out


def _drop_small(ob):
    sc = max(ob.matrix_world.to_scale())
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.verts.ensure_lookup_table()
    seen, small = set(), []
    for v in bm.verts:
        if v.index in seen:
            continue
        stack, comp = [v], []
        seen.add(v.index)
        while stack:
            x = stack.pop()
            comp.append(x)
            for e in x.link_edges:
                y = e.other_vert(x)
                if y.index not in seen:
                    seen.add(y.index)
                    stack.append(y)
        lo = Vector((min(x.co.x for x in comp), min(x.co.y for x in comp), min(x.co.z for x in comp)))
        hi = Vector((max(x.co.x for x in comp), max(x.co.y for x in comp), max(x.co.z for x in comp)))
        if (hi - lo).length * sc < SMALL:
            small.extend(comp)
    if small and len(small) < len(bm.verts):
        bmesh.ops.delete(bm, geom=small, context="VERTS")
        bm.to_mesh(ob.data)
    bm.free()


def half(o, col):
    c = o.copy()
    c.data = o.data.copy()
    col.objects.link(c)
    _drop_small(c)
    d = c.modifiers.new("LOD1", "DECIMATE")
    d.decimate_type, d.ratio, d.use_collapse_triangulate = "COLLAPSE", LOD_RATIO, True
    with bpy.context.temp_override(object=c, active_object=c, selected_objects=[c], selected_editable_objects=[c]):
        bpy.ops.object.modifier_apply(modifier=d.name)
        if c.data.has_custom_normals:
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(LOD_SHARP))
    c.name = o.name + "_LOD1"
    return c


def make(key, dry):
    zone, model = key.split("/")
    src = _fbx(key)
    obs = load(src)
    before = stats(obs)
    col = bpy.data.collections.new("ip lod " + model)
    bpy.context.scene.collection.children.link(col)
    for o in obs:
        for c in list(o.users_collection):
            c.objects.unlink(o)
        col.objects.link(o)
    cut = [o for o in obs if _ext(o) > SPLIT and _tris(o) >= MIN_PART]
    cells = []
    for o in cut:
        cells += split(o)
    near = [o for o in col.objects if o.type == "MESH"]
    lod0 = sum(_tris(o) for o in near)
    halves, paired, lod1 = 0, 0, 0
    tmp = bpy.data.collections.new("ip lod halves")
    bpy.context.scene.collection.children.link(tmp)
    for o in near:
        t = _tris(o)
        if t < MIN_PART:
            continue
        h = half(o, tmp)
        if _tris(h) > KEEP_MAX * t:
            bpy.data.objects.remove(h)
            continue
        halves += 1
        paired += t
        lod1 += _tris(h)
        h.hide_render = True
        h.hide_viewport = True
    if cut:
        bpy.context.view_layer.update()
        after = stats(near)
        bad = same(before, after)
        if bad:
            raise RuntimeError("ip_lod %s: the cut model differs: %s" % (key, "; ".join(bad)))
    keep_root = _pg.ROOT
    if dry:
        _pg.ROOT = os.environ["IP_LOD_DRY"]
    try:
        out = []
        if cut:
            out = k.export(col.name, model, zone, None, lod=halves > 0)
        elif halves:
            # LOD0 stays as it is: only the halves go out, under their near objects' names
            for o in near:                                 # the near ones out of the way of the halves' names
                o.name = o.name + " (near)"
            col2 = bpy.data.collections.new("ip lod far " + model)
            bpy.context.scene.collection.children.link(col2)
            for h in list(tmp.objects):
                tmp.objects.unlink(h)
                col2.objects.link(h)
                h.name = h.name[:-5]
                h.hide_render = h.hide_viewport = False
            bpy.context.view_layer.update()
            out = [_pg.export(col2.name, model + "_LOD1", zone + "/LOD", None)]
    finally:
        _pg.ROOT = keep_root
    if cut:
        back = load(os.path.join(os.environ["IP_LOD_DRY"], _pg.OUT_REL, key + ".fbx") if dry else src)                                   # what Unity will read, against the old one
        bad = same(before, stats(back))
        if bad:
            raise RuntimeError("ip_lod %s: written LOD0 differs: %s" % (key, "; ".join(bad)))
    line = "%s: %d objects -> %d (%d cut in %d cells); %d tris; %d halves for %d tris -> %d (%s)" % (
        key, len(obs), len(near), len(cut), len(cells), lod0, halves, paired, lod1, ", ".join(out) if out else "nothing written")
    print("[ip_lod] " + line, flush=True)
    return line


def check(key):
    obs = load(_fbx(key))
    for o in sorted(obs, key=lambda o: -_tris(o)):
        print("[ip_lod check] %s %-40s %7d tris %5.1f m" % (key, o.name, _tris(o), _ext(o)))
    far = os.path.join(os.path.dirname(_fbx(key)), "LOD", os.path.basename(key) + "_LOD1.fbx")
    if os.path.exists(far):
        names = {o.name for o in obs}
        f = load(far)
        print("[ip_lod check] %s: %d halves, %d tris, %d without a near object" % (
            key, len(f), sum(_tris(o) for o in f), sum(1 for o in f if o.name not in names)))


def main(argv):
    if not argv:
        raise SystemExit(__doc__)
    mode, rest = argv[0], argv[1:]
    dry = "--dry" in rest
    keys = [a for a in rest if not a.startswith("--")]
    if keys == ["z1"]:
        keys = list(Z1)
    lines = []
    for key in keys:
        if mode == "make":
            lines.append(make(key, dry))
        elif mode == "check":
            check(key)
        else:
            raise SystemExit("unknown mode " + mode)
    if lines:
        rep = os.path.join(HERE, "stills", "lod", "lod_report.txt")
        os.makedirs(os.path.dirname(rep), exist_ok=True)
        with open(rep, "a", encoding="utf-8", newline="\n") as f:
            f.write("\n".join(lines) + "\n")


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
