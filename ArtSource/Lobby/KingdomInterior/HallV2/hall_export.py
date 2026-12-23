"""The game's hall (R1136): hall_split.py's meshes with their corners' baked light, as Hall.fbx. Headless:

    blender -b READY.blend --factory-startup --python hall_export.py -- CORNERS.npy OUT.fbx

Adds what the code asks for: the gate's leaves under GateLeaf_L / _R on their hinges, and Hall_Shadow, the end wall with
the great rose's opening, which alone keeps the sun out of the hall (the hall's own light is baked).
"""
import math
import sys

import bpy
import numpy as np
from mathutils import Vector

CORNERS, OUT = sys.argv[sys.argv.index("--") + 1:][:2]
light = np.load(CORNERS)
col = bpy.data.collections["Ready"]
tris = 0


def lit(me, c):
    """Corners inside another stone read no light: they take some of what the lit corners of their faces have."""
    vi, fi = np.empty(len(me.loops), np.int32), np.repeat(np.arange(len(me.polygons)), [p.loop_total for p in me.polygons])
    me.loops.foreach_get("vertex_index", vi)
    l = (c / np.sqrt(np.maximum(1.004 - c * c, .02))) ** 2         # light, not its root
    have = c.max(1) > .006
    first = have.copy()
    for step in range(6):
        for who, n in ((fi, len(me.polygons)), (vi, len(me.vertices))):
            if have.all():
                break
            k = np.bincount(who, have, n)
            m = np.stack([np.bincount(who, l[:, i] * have, n) for i in range(4)], 1) / np.maximum(k, 1)[:, None]
            new = ~have & (k[who] > 0)
            l[new] = m[who[new]] * (.6 if who is fi else 1)
            have |= new
    out = np.sqrt(l / (l + 1)).astype(np.float32)
    out[first] = c[first]
    return out


def in_one_plane(objs):
    """Faces of one piece lying in another's plane (the frames' corners) flicker: one of the two goes back by a millimetre."""
    from mathutils.bvhtree import BVHTree
    V, F, home, n = [], [], [], 0
    for o in objs:
        me = o.data
        V += [o.matrix_world @ v.co for v in me.vertices]
        F += [tuple(v + n for v in p.vertices) for p in me.polygons]
        home += [(o, p.index) for p in me.polygons]
        n += len(me.vertices)
    tree = BVHTree.FromPolygons(V, F)
    moved, wait = 0, {}
    for i, f in enumerate(F):
        o, k = home[i]
        p = o.data.polygons[k]
        if p.area < 2e-5 or o.name.endswith("_Glass"):
            continue
        pts = [V[v] for v in f]
        c = sum(pts, Vector()) / len(pts)
        for q in [c] + [c + (a - c) * .8 for a in pts[:4]] + [c + ((a + b) / 2 - c) * .8 for a, b in zip(pts[:4], pts[1:5])]:
            hit = [g for _, nn, g, _ in tree.find_nearest_range(q, 3e-4) if g != i and nn.dot(p.normal) > .9995 and not set(F[g]) & set(f)]
            if hit:
                wait.setdefault(i, set()).update(hit)
                break
    for i in sorted(wait, key=lambda i: home[i][0].data.polygons[home[i][1]].area):
        o, k = home[i]
        if any(g in wait and wait[g] is None for g in wait[i]):       # its partner has gone back already
            continue
        p = o.data.polygons[k]
        for v in p.vertices:
            o.data.vertices[v].co -= p.normal * .0012
        wait[i] = None
        moved += 1
    print("ONE PLANE", len(wait), "faces share a plane,", moved, "set back")


def in_triangles(me):
    """The mesh cut into triangles by Blender: Unity drops some faces of many corners when it cuts them itself."""
    me.calc_loop_triangles()
    n = len(me.loop_triangles)
    at, home = np.empty(n * 3, np.int32), np.empty(n, np.int32)
    me.loop_triangles.foreach_get("loops", at)
    me.loop_triangles.foreach_get("polygon_index", home)
    vi, no, co = np.empty(len(me.loops), np.int32), np.empty(len(me.loops) * 3, np.float32), np.empty(len(me.vertices) * 3, np.float32)
    me.loops.foreach_get("vertex_index", vi)
    # two faces on the same three points (thin slivers folded onto themselves) are one
    t = np.sort(vi[at].reshape(-1, 3), 1)
    good = (t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2])
    once = np.zeros(n, bool)
    once[np.unique(t, axis=0, return_index=True)[1]] = True
    good &= once
    at, home, n = at.reshape(-1, 3)[good].ravel(), home[good], int(good.sum())
    me.corner_normals.foreach_get("vector", no)
    me.vertices.foreach_get("co", co)
    out = bpy.data.meshes.new(me.name + " tris")
    out.from_pydata(co.reshape(-1, 3), [], vi[at].reshape(-1, 3))
    for a in me.uv_layers:
        uv = np.empty(len(me.loops) * 2, np.float32)
        a.data.foreach_get("uv", uv)
        out.uv_layers.new(name=a.name).data.foreach_set("uv", uv.reshape(-1, 2)[at].ravel())
    for name, kind, what, size in (("src", "INT", "value", 1), ("cls", "INT", "value", 1)):
        a = me.attributes.get(name)
        v = np.empty(len(a.data) * size, np.int32)
        a.data.foreach_get(what, v)
        k = home if a.domain == "FACE" else at
        out.attributes.new(name, kind, a.domain).data.foreach_set(what, v[k])
    out.polygons.foreach_set("use_smooth", np.ones(n, bool))
    assert not out.validate(verbose=True), me.name
    out.normals_split_custom_set(no.reshape(-1, 3)[at])
    return out


in_one_plane([o for o in col.objects if o.type == "MESH"])
for o in list(col.objects):
    o.data = in_triangles(o.data)
    me = o.data
    src = np.empty(len(me.loops), np.int32)
    me.attributes["src"].data.foreach_get("value", src)
    c = np.zeros((len(src), 4), np.float32)
    c[src >= 0] = light[src[src >= 0]]
    c[src >= 0] = lit(me, c)[src >= 0]
    a = me.color_attributes.new("Light", "FLOAT_COLOR", "CORNER")
    a.data.foreach_set("color", c.ravel())
    me.color_attributes.active_color = a
    me.attributes.remove(me.attributes["src"])
    me.attributes.remove(me.attributes["cls"])
    me.materials.clear()
    m = bpy.data.materials.new("HK " + o.name)
    me.materials.append(m)
    me.polygons.foreach_set("material_index", np.zeros(len(me.polygons), np.int32))
    tris += len(me.polygons)
    print("EXPORT %-18s %6d tris %6d points" % (o.name, len(me.polygons), len(me.vertices)))
for side in ("L", "R"):
    parts = [o for o in col.objects if o.name.startswith("GateLeaf_" + side)]
    e = bpy.data.objects.new("GateLeaf_" + side, None)
    e.location = parts[0].location
    col.objects.link(e)
    for p in parts:
        p.parent = e
        p.location = (0, 0, 0)

R, FAR, AT, N = 2.4984, 26.0, (0.0, 15.5, 7.8), 64
v = [(AT[0] + math.cos(2 * math.pi * i / N) * r, AT[1], AT[2] + math.sin(2 * math.pi * i / N) * r) for r in (R, FAR) for i in range(N)]
me = bpy.data.meshes.new("Hall_Shadow")
me.from_pydata(v, [], [(i, (i + 1) % N, N + (i + 1) % N, N + i) for i in range(N)])
me.materials.append(bpy.data.materials.new("HK Shadow"))
col.objects.link(bpy.data.objects.new("Hall_Shadow", me))
bpy.context.view_layer.update()
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=False, object_types={"EMPTY", "MESH"}, apply_scale_options="FBX_SCALE_UNITS", mesh_smooth_type="FACE",
                         add_leaf_bones=False, colors_type="LINEAR", prioritize_active_color=True, bake_anim=False, use_mesh_modifiers=False)
print("TRIS", tris, "WROTE", OUT)
