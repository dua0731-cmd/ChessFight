"""The head's solid faces that lie farthest from the drawn skin, and the drawn points farthest out of the solid parts, lowered. RMG_WORK=<work folder> blender -b --factory-startup --python check/head_past.py (after the stages shape low rig table)"""
import sys, os
src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "head_base.py"), encoding="utf-8").read()
exec(src[:src.index("keep = (r[:, 1]")])
# the new measure: a horn is no ear; the head's points against every solid part of the giraffe (the neck's join it there)
keep = (r[:, 1] >= 8) & (r[:, 1] <= 11) & (r[:, 2] <= 4.2) & (np.abs(r[:, 0]) <= 1.6)
keep &= r[:, 2] >= lerp(2.44, 1.72, (r[:, 1] - 8.3) / 1.2) + .12
keep &= r[:, 1] >= lerp(8.44, 8.36, (r[:, 2] - 3.45) / .5) + np.where(r[:, 2] < 3.45, .24 * (3.45 - r[:, 2]), 0) + .03
horn = np.zeros(len(co), bool)
for q in M.load_json("parts.json"):
    if q["name"] == "horn":
        v = np.array(q["v"])
        print("HC horn part unity x %.2f..%.2f y %.2f..%.2f z %.2f..%.2f" % (-v[:, 0].max(), -v[:, 0].min(), v[:, 2].min(), v[:, 2].max(), -v[:, 1].max(), -v[:, 1].min()))
        horn |= ((co > v.min(0) - .02) & (co < v.max(0) + .02)).all(1)
for a, t in (((-.508, 9.175, 2.576), (-1.202, 9.574, 1.940)), ((.517, 9.361, 2.464), (1.347, 9.644, 2.470))):
    a, t = np.array(a), np.array(t)
    L = np.linalg.norm(t - a)
    keep &= ~(((r - a) @ ((t - a) / L) > -.02) & (np.linalg.norm(r - a, axis=1) < L + .2) & ~horn)
idx = np.where(keep)[0]
Q = M.held_pose(rig)
posed = M.skin_by(rig, W, co, Q)
parts = M.load_json("parts.json")
planes, best, head = [], np.full(len(idx), 9.0), []
for p in parts:
    v, t = np.array(p["v"]), np.array(p["t"])
    if p["bone"]:
        R, T = Q[p["bone"]]
        v = v @ R.T + T
    q = v[t]
    n = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
    L = np.linalg.norm(n, axis=1)
    ok = L > 1e-7
    n, q = n[ok] / L[ok][:, None], q[ok]
    d = (n * q[:, 0]).sum(1)
    if ((v.mean(0) @ n.T) - d).max() > 0:
        n, d = -n, -d
    planes.append((n, d, q.mean(1), p["bone"] == "head", p["name"]))
    best = np.minimum(best, (posed[idx] @ n.T - d).max(1))
print("HC lowered: n", len(idx), "worst %.3f, 95 %% %.3f" % (max(0, best.max()), max(0, np.percentile(best, 95))), "over .05:", (best > .05).sum())
for k in np.argsort(-best)[:6]:
    print("HC out %.3f at rest unity (%.2f %.2f %.2f)" % (best[k], *u[idx[k]]), [(names[j], round(float(W[idx[k]][j]), 2)) for j in np.argsort(-W[idx[k]])[:2]])
import bpy
from mathutils.bvhtree import BVHTree
from mathutils import Vector
me = next(o for o in bpy.context.scene.objects if o.type == "MESH" and len(o.data.vertices) == len(co)).data
me.calc_loop_triangles()
tree = BVHTree.FromPolygons([tuple(p) for p in posed], [tuple(t.vertices) for t in me.loop_triangles])
far = []
for i, (n, d, m, h, nm) in enumerate(planes):
    if not h:
        continue
    for c, nn in zip(m, n):
        if any(j != i and (c @ planes[j][0].T - planes[j][1]).max() < .005 for j in range(len(planes))):
            continue
        loc, nor, f, dist = tree.find_nearest(Vector(c))
        out = (Vector(c) - loc).dot(nor)
        q = np.linalg.inv(Q["head"][0]) @ (c - Q["head"][1])
        far.append((dist if out > 0 else -dist, i, nm, (-q[0], q[2], -q[1]), np.round(np.linalg.inv(Q["head"][0]) @ nn, 2)))
far.sort(key=lambda f: -abs(f[0]))
for f in far[:14]:
    print("HC past %.3f part %d %s at rest unity (%.2f %.2f %.2f)" % (f[0], f[1], f[2], *f[3]), "normal", (-f[4][0], f[4][2], -f[4][1]))
