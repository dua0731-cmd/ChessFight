"""Checks on jw_map.blend: coplanar overlaps (z-fighting), loose or bad normals, what stands in the ways walked or ridden.

    blender -b --factory-startup jw_map.blend --python jw_check.py -- planes|ways|faces    (each part on its own)  -> jw_check_<part>.json
"""
import json, os, sys, math, time
from collections import defaultdict
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
HERE = os.path.dirname(os.path.abspath(__file__))
out = {}
PART = sys.argv[-1]
t0 = time.time()
obs = [o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith("JW ")]
if PART == "planes":
    # 1. coplanar faces: axis-aligned triangles of all objects, same plane within 3 mm, facing the same way, overlapping > 2 cm2
    P, N, W = [], [], []
    for i, o in enumerate(obs):
        me = o.data
        me.calc_loop_triangles()
        n = len(me.loop_triangles)
        v = np.empty(len(me.vertices) * 3, np.float64); me.vertices.foreach_get("co", v); v = v.reshape(-1, 3)
        m = np.array(o.matrix_world); v = v @ m[:3, :3].T + m[:3, 3]
        t = np.empty(n * 3, np.int32); me.loop_triangles.foreach_get("vertices", t)
        p = v[t.reshape(-1, 3)]
        nn = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]); a = np.linalg.norm(nn, axis=1)
        ok = a > 4e-3
        P.append(p[ok]); N.append(nn[ok] / a[ok, None]); W.append(np.full(ok.sum(), i))
    P, N, W = np.concatenate(P), np.concatenate(N), np.concatenate(W)
    print("tris over 20 cm2:", len(P), "%.0fs" % (time.time() - t0), flush=True)


    def clip_area(a, b):
        """Overlap area of two 2D triangles (Sutherland-Hodgman)."""
        def ccw(t):
            return t if (t[1][0] - t[0][0]) * (t[2][1] - t[0][1]) - (t[1][1] - t[0][1]) * (t[2][0] - t[0][0]) > 0 else t[::-1]
        poly, c = ccw([tuple(x) for x in a]), ccw([tuple(x) for x in b])
        for i in range(3):
            p, q = c[i], c[(i + 1) % 3]
            side = lambda x: (q[0] - p[0]) * (x[1] - p[1]) - (q[1] - p[1]) * (x[0] - p[0])
            new = []
            for j in range(len(poly)):
                u, v = poly[j], poly[(j + 1) % len(poly)]
                su, sv = side(u), side(v)
                if su >= 0:
                    new.append(u)
                if su * sv < 0:
                    k = su / (su - sv)
                    new.append((u[0] + (v[0] - u[0]) * k, u[1] + (v[1] - u[1]) * k))
            poly = new
            if len(poly) < 3:
                return 0
        return abs(sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1] for i in range(len(poly)))) / 2


    pairs = defaultdict(lambda: [0.0, None])
    for ax in range(3):
        for sg in (-1, 1):
            sel = np.where(N[:, ax] * sg > .9999)[0]
            q = [i for i in range(3) if i != ax]
            d = P[sel].mean(axis=1)[:, ax]
            order = np.argsort(d); sel, d = sel[order], d[order]
            lo, hi = P[sel][:, :, q].min(axis=1), P[sel][:, :, q].max(axis=1)
            cuts = np.where(np.diff(d) > .003)[0] + 1
            for grp in np.split(np.arange(len(sel)), cuts):
                if len(grp) < 2:
                    continue
                o2 = grp[np.argsort(lo[grp, 0])]
                L0, H0, L1, H1 = lo[o2, 0], hi[o2, 0], lo[o2, 1], hi[o2, 1]
                for i in range(len(o2)):
                    j = i + 1 + np.searchsorted(L0[i + 1:], H0[i] - 1e-3)
                    c = np.arange(i + 1, j)
                    if not len(c):
                        continue
                    c = c[(L1[c] < H1[i] - 1e-3) & (H1[c] > L1[i] + 1e-3) & (np.abs(d[o2[c]] - d[o2[i]]) < .003)]
                    for k in c:
                        A, B = sel[o2[i]], sel[o2[k]]
                        ar = clip_area(P[A][:, q], P[B][:, q])
                        if ar > 2e-3:
                            key = (*sorted((obs[W[A]].name, obs[W[B]].name)), "xyz"[ax] + ("+" if sg > 0 else "-") + " %.2f" % P[A].mean(axis=0)[ax])
                            e = pairs[key]; e[0] += ar
                            e[1] = [round(float(x), 2) for x in P[A].mean(axis=0)] + ["xyz"[ax] + ("+" if sg > 0 else "-")]
            if time.time() - t0 > 150:
                print("stopped early at", ax, sg); break
    rows = sorted(((round(float(v[0]), 3), k[0][3:], k[1][3:], k[2], v[1][:3]) for k, v in pairs.items()), reverse=True)
    out["coplanar"] = rows
    print("COPLANAR pairs %d, %.2f m2, %.0fs" % (len(rows), sum(r[0] for r in rows), time.time() - t0))
    for r in rows[:70]:
        print("  ", r)
# 2. what stands in the ways: rays along the walked and ridden lines, a body's width
walk = {"yard": [(0, 1, 0), (0, 5, 0), (-2, 5, 0)], "causeway": [(-24, 11, 0), (-24, 31, 0), (-22, 32, 0), (3, 32, 0), (11.5, 32, 0)],
        "cutting": [(27.5, 45, 4.4), (27.5, 63, 4.4), (12, 63, 4.4)], "grinding": [(27.5, 75.2, 8.8), (27.5, 77.6, 8.8)], "wing": [(3, 98, 8.8), (1.4, 98, 8.8)],
        "polishing": [(27.5, 106, 13.2), (28.5, 111, 13.2), (28.4, 114, 13.2), (26.5, 116, 13.2)], "shelf": [(26.5, 127, 17.6), (22, 128.2, 17.6), (19, 131, 17.6)], "stand": [(6, 131, 20), (3, 132, 20), (-4, 134, 20), (-4, 137.4, 20)]}
ride = {"light 1": [(13, 32, 1.1), (27.5, 43.6, 5.5)], "light 2a": [(11, 63, 5.5), (8.05, 74.8, 11)], "light 2b": [(8.05, 75.1, 11), (27.5, 75, 9.9)], "light 3a": [(1, 98, 9.9), (5.9, 109.8, 15.5)], "light 3b": [(6.1, 109.9, 15.5), (27.5, 104.8, 14.3)],
        **{"prism 1-%d" % i: [(x, 116.5, 14.3), (x, 123.2, 18.8)] for i, x in enumerate((22.5, 26.5, 30.5))}, **{"prism 2-%d" % i: [(18.5, y, 18.7), (9.8, y, 21.2)] for i, y in enumerate((127, 131, 135))}}
dg = bpy.context.evaluated_depsgraph_get()
sc = bpy.context.scene
hits = defaultdict(set)
if PART == "ways":
    for kind, table in (("walk", walk), ("ride", ride)):
        for name, pts in table.items():
            for a, b in zip(pts, pts[1:]):
                a, b = Vector(a), Vector(b)
                d = (b - a); L = d.length; d.normalize()
                side = d.cross(Vector((0, 0, 1))).normalized()
                for s in (-.35, 0, .35):
                    for h in ((.35, .9, 1.5) if kind == "walk" else (-.3, .25, .8)):
                        o = a + side * s + Vector((0, 0, h))
                        far = L
                        for _ in range(6):
                            ok, p, n, _i, ob, _m = sc.ray_cast(dg, o, d, distance=far)
                            if not ok:
                                break
                            hits[kind + " " + name].add(ob.name)
                            far -= (p - o).length + .05
                            o = p + d * .05
                            if far <= 0:
                                break
if PART == "faces":
    # 3. faces seen from behind (Unity does not draw them): rays from the reference views and all round the walked ways
    sys.path.insert(0, HERE)
    back, seen = defaultdict(int), 0
    where = {}


    def look(o, d):
        global seen
        ok, p, n, fi, ob, _m = sc.ray_cast(dg, o, d, distance=300)
        if ok:
            seen += 1
            if n.dot(d) > .02:
                me = ob.data
                key = (ob.name, me.materials[me.polygons[fi].material_index].name)
                back[key] += 1
                where.setdefault(key, [round(v, 2) for v in p] + [round(v, 1) for v in o])


    from jw_map import VIEWS
    for p, t, fov in VIEWS.values():
        p, t = Vector((p[0], p[2], p[1])), Vector((t[0], t[2], t[1]))
        q = (t - p).to_track_quat("-Z", "Y")
        h = math.tan(math.radians(fov / 2))
        for i in range(48):
            for j in range(32):
                look(p, (q @ Vector((h * 1.5 * ((i + .5) / 24 - 1), h * ((j + .5) / 16 - 1), -1))).normalized())
    for pts in walk.values():
        for a, b in zip(pts, pts[1:]):
            for u in (0,):
                o = Vector(a).lerp(Vector(b), u) + Vector((0, 0, 2.6))
                for i in range(600):
                    z = 1 - 2 * (i + .5) / 600
                    an = i * 2.39996
                    look(o, Vector((math.sqrt(1 - z * z) * math.cos(an), math.sqrt(1 - z * z) * math.sin(an), z)))
    print("BACK FACES: %d of %d rays" % (sum(back.values()), seen))
    for k_, v in sorted(back.items(), key=lambda x: -x[1])[:30]:
        print("  ", v, k_, where[k_])
    out["back"] = [[v, *k_, where[k_]] for k_, v in sorted(back.items(), key=lambda x: -x[1])]
out["ways"] = {k: sorted(v) for k, v in hits.items()}
print("WAYS:"); [print("  ", k, sorted(v)) for k, v in hits.items()]
json.dump(out, open(os.path.join(HERE, "jw_check_%s.json" % PART), "w", encoding="utf-8"), indent=1)
print("done %.0fs" % (time.time() - t0))
