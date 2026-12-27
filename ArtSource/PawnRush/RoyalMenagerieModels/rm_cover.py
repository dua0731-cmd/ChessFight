"""Which graybox pieces each zone model really covers (R1121 step 8, 2026-12-21: the user "Unity에 걸기").

    blender -b --factory-startup --python rm_cover.py

Loads the light models (LOD0) of every zone's rm_z<N>_*_lite.blend and the graybox from rm_blockout.json, then for each
drawn graybox piece (cube, sphere, mesh) scatters points over its surface and asks, point by point, whether a model is
there: within TOL of a model's surface, or inside one (a hit in all six directions). Not the models' outer boxes - a box
test hides the neighbours too (PITFALLS 155). A piece counts as covered at COVER_MIN of its points.

A name is written to cover only when every piece of that name is covered (the Dressing covers by name); it goes to the
zone whose models took most of its points. Never: arrows, animals, moving devices (their models ride them), water and
the builder's effects. Output: rm_cover.json {zone: [names]} and rm_cover_report.txt (every name with its share, the
half-covered ones first, for a look).
"""
import json
import os
import sys

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rm_kit as k   # noqa: E402

TOL = .15
HIDE = .3
COVER_MIN = .9
POINTS = 160
ZONES = {"Z1": "rm_z1_tigers_lite.blend", "Z2": "rm_z2_elephants_lite.blend", "Z3": "rm_z3_east_lite.blend",
         "Z4": "rm_z4_pond_lite.blend", "Z5": "rm_z5_observatory_lite.blend", "Z6": "rm_z6_cage_lite.blend"}
NEVER = ("arrow", "tiger's", "elephant's", "kangaroo's", "giraffe's", "crab's", "crocodile's", "orangutan", "camel",
         "komodo", "meat", "winch", "hand's", "palm", "danger", "dust", "ripple", "water", "footprint", "trunk")
SKIP_PATH = ("RM orangutan", "RM meat", "RM winch", "Movers", "(moves)")


def model_trees():
    """{zone: [(BVH, name)]} of the LOD0 models, in Blender world space."""
    out = {}
    for zone, blend in ZONES.items():
        path = os.path.join(HERE, blend)
        with bpy.data.libraries.load(path, link=False) as (src, dst):
            dst.objects = [n for n in src.objects if n.startswith("RM z") and not n.endswith("_LOD1")]
        trees = []
        dg = bpy.context.evaluated_depsgraph_get()
        for o in dst.objects:
            if o is None or o.type != "MESH":
                continue
            bpy.context.scene.collection.objects.link(o)
            me = o.data
            vs = [o.matrix_world @ v.co for v in me.vertices]
            tris = [tuple(p.vertices) for p in me.polygons]
            trees.append((BVHTree.FromPolygons(vs, tris), o.name))
        out[zone] = trees
        print("[rm cover] %s: %d models" % (zone, len(trees)), flush=True)
    return out


def surface(n, meshes):
    """Points (Blender world) over a graybox piece's surface, area-weighted."""
    import random
    m = k.blender_matrix(n)
    d = n["draws"]
    if d == "cube":
        vs = [Vector((x, y, z)) * .5 for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]
        quads = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
        tris = [t for q in quads for t in ((q[0], q[1], q[2]), (q[0], q[2], q[3]))]
    elif d == "sphere":
        import math
        vs, tris = [], []
        for i in range(9):
            for j in range(12):
                th, ph = math.pi * i / 8, 2 * math.pi * j / 12
                vs.append(Vector((math.sin(th) * math.cos(ph), math.sin(th) * math.sin(ph), math.cos(th))) * .5)
        for i in range(8):
            for j in range(12):
                a, b = i * 12 + j, i * 12 + (j + 1) % 12
                tris += [(a, b, b + 12), (a, b + 12, a + 12)]
    else:
        mesh = meshes[int(d.split(":")[1])]
        v = mesh["vertices"]
        vs = [Vector((v[i], v[i + 2], v[i + 1])) for i in range(0, len(v), 3)]   # Unity local -> Blender local
        t = mesh["triangles"]
        tris = [(t[i], t[i + 1], t[i + 2]) for i in range(0, len(t), 3)]
    w = [m @ p for p in vs]
    mid = sum(w, Vector()) / len(w)
    areas = [((w[b] - w[a]).cross(w[c] - w[a])).length / 2 for a, b, c in tris]
    total = sum(areas)
    if total < 1e-6:
        return []
    rnd = random.Random(7)
    pts = []
    for (a, b, c), ar in zip(tris, areas):
        for _ in range(max(0, round(POINTS * ar / total))):
            r1, r2 = rnd.random(), rnd.random()
            if r1 + r2 > 1:
                r1, r2 = 1 - r1, 1 - r2
            q = w[a] + (w[b] - w[a]) * r1 + (w[c] - w[a]) * r2
            nrm = (w[b] - w[a]).cross(w[c] - w[a]).normalized()
            if nrm.dot(q - mid) < 0:
                nrm = -nrm
            pts.append((q, nrm))
    return pts


DIRS = [Vector(d) for d in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1))]


def covered_by(p, trees):
    for t, _ in trees:
        hit = t.find_nearest(p, TOL)
        if hit[0] is not None:
            return True
    for t, _ in trees:
        if all(t.ray_cast(p, d)[0] is not None for d in DIRS):
            return True
    return False


def main():
    trees = model_trees()
    d = k.dump()
    meshes = d["meshes"]
    # the graybox's own surfaces, for "can this point be seen at all": a point whose outward ray meets another piece
    # within HIDE metres (or points down below the floor) is inside a joint or under the ground
    k.graybox("rm cover graybox")
    vs, ts = [], []
    for o in bpy.data.collections["rm cover graybox"].objects:
        base = len(vs)
        vs += [o.matrix_world @ v.co for v in o.data.vertices]
        ts += [tuple(base + i for i in p.vertices) for p in o.data.polygons]
    gb = BVHTree.FromPolygons(vs, ts)
    per_name, inst = {}, {}
    for n in d["nodes"]:
        if not n.get("draws") or not n.get("active", True):
            continue
        name = n["name"]
        if any(s in name for s in NEVER) or any(s in n["path"] for s in SKIP_PATH):
            continue
        pts = surface(n, meshes)
        if not pts:
            continue
        seen = []
        for q, nrm in pts:
            h = gb.ray_cast(q + nrm * .02, nrm, HIDE)
            if h[0] is None:
                seen.append(q)
        if len(seen) < 8:
            continue
        pts = seen
        best, share = None, {}
        for zone, ts in trees.items():
            hit = sum(1 for p in pts if covered_by(p, ts))
            share[zone] = hit / len(pts)
        allz = [t for ts in trees.values() for t in ts]
        whole = sum(1 for p in pts if covered_by(p, allz)) / len(pts)
        best = max(share, key=share.get)
        per_name.setdefault(name, []).append((whole, best, share[best]))
        c = sum(pts, Vector()) / len(pts)
        inst.setdefault(name, []).append([round(whole, 2), n["path"], [round(x, 1) for x in c]])
    out, lines = {}, []
    for name, rows in sorted(per_name.items(), key=lambda kv: min(r[0] for r in kv[1])):
        lo_share = min(r[0] for r in rows)
        hi_share = max(r[0] for r in rows)
        if hi_share < .3:
            continue
        zones = {}
        for r in rows:
            zones[r[1]] = zones.get(r[1], 0) + 1
        zone = max(zones, key=zones.get)
        ok = lo_share >= COVER_MIN
        lines.append("%s %-55s n=%3d  min %.2f max %.2f  %s" % ("COVER" if ok else "part ", name, len(rows), lo_share, hi_share, zone))
        if ok:
            out.setdefault(zone, []).append(name)
    json.dump(out, open(os.path.join(HERE, "rm_cover.json"), "w", encoding="utf-8"), indent=1, ensure_ascii=False)
    json.dump(inst, open(os.path.join(HERE, "rm_cover_pieces.json"), "w", encoding="utf-8"), indent=0, ensure_ascii=False)
    with open(os.path.join(HERE, "rm_cover_report.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    print("[rm cover] %s" % {z: len(v) for z, v in out.items()}, flush=True)


main()
