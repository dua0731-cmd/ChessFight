"""The walked way from the nape over the horns to the nose: height, slope and the skin over the solid. RMG_WORK=<work folder> blender -b --factory-startup --python check/walk_slope.py (after the stages shape low rig table)"""
import sys, os
sys.argv = [sys.argv[0], "--", "none"]
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import numpy as np
import rm_giraffe_model as M
from mathutils import Vector
from mathutils.bvhtree import BVHTree
low, rig, W, co = M.posed_low()
Q = M.held_pose(rig)
posed = M.skin_by(rig, W, co, Q)
ears = [rig["names"].index(n) for n in ("ear_l", "ear_r")]
notear = W[:, ears].sum(1) < .3
skin = BVHTree.FromPolygons([tuple(v) for v in posed], [tuple(p.vertices) for p in low.data.polygons if notear[list(p.vertices)].all()])
V, T = [], []
for p in M.load_json(os.environ.get("PARTS", "parts.json")):
    v, t = np.array(p["v"]), np.array(p["t"])
    if p["bone"]:
        R, tr = Q[p["bone"]]
        v = v @ R.T + tr
    T += [tuple(int(i) + len(V) for i in q) for q in t]
    V += [tuple(q) for q in v]
solid = BVHTree.FromPolygons(V, T)


def top(b, x, y):
    h = b.ray_cast(Vector((x, y, 14)), Vector((0, 0, -1)))
    return h[0].z if h[0] else np.nan


for x in (0.0, .15, .3):
    f = np.arange(3.6, 6.2, .05)
    h = np.array([max(top(solid, x, -v) if top(solid, x, -v) == top(solid, x, -v) else -9, top(solid, -x, -v) if top(solid, -x, -v) == top(solid, -x, -v) else -9) for v in f])
    d = np.array([top(skin, x, -v) for v in f])
    print("WW x %.2f" % x)
    for k in range(0, len(f) - 1, 13):
        print("WW   " + " ".join("%.2f:%.2f(%+.0f)%+.0f" % (f[i], h[i], np.degrees(np.arctan2(h[i + 1] - h[i], .05)), 100 * (d[i] - h[i])) for i in range(k, min(k + 13, len(f) - 1))))
