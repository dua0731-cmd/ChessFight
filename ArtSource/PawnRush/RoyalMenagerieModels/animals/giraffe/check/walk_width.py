"""The walked way slice by slice: the solid top and the drawn skin across it. RMG_WORK=<work folder> blender -b --factory-startup --python check/walk_width.py (after the stages shape low rig table)"""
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


xs = [-.9, -.75, -.6, -.45, -.3, -.15, 0, .15, .3, .45, .6, .75, .9]
print("WW  fwd   mid | solid (cm from the middle's) at x " + " ".join("%5.2f" % x for x in xs))
for f in np.arange(-2.0, 6.15, .3):
    m = top(solid, 0, -f)
    a = [top(solid, x, -f) - m for x in xs]
    b = [top(skin, x, -f) - m for x in xs]
    print("WW %5.2f %5.2f | s " % (f, m) + " ".join("%5.0f" % (100 * v) if v == v else "    -" for v in a))
    print("WW             | d " + " ".join("%5.0f" % (100 * v) if v == v else "    -" for v in b))
