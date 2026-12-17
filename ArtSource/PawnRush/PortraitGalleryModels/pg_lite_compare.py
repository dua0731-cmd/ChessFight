"""Before / after stills of a lightened model (pg-air, 2026-12-13; the user "모양이 바뀌지 않는 선에서 경량화 ... 전이랑 후
사진 비교해서"): the same camera on the FBX as it was and as it is now, whole and close, side by side.

    blender -b --factory-startup --python pg_lite_compare.py -- <before.fbx> <after.fbx> <out.png> [close x y z] [scale]

Whole: the model's box from the front-left, above. Close: a 1.2 m window (or `scale`) on the given point (Blender
frame of the FBX as imported), else on the middle of the model's heaviest object. Library tiles as Unity draws them.
"""
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
_keep = sys.argv
sys.argv = ["x", "--", "none", "x"]
import pg_g3_scaffold as G   # noqa: E402
sys.argv = _keep
import pg_kit as k           # noqa: E402

a = sys.argv[sys.argv.index("--") + 1:]
BEFORE, AFTER, OUT = a[0], a[1], a[2]
CLOSE = Vector(map(float, a[3:6])) if len(a) >= 6 else None
SCALE = float(a[6]) if len(a) >= 7 else 1.2


def tris():
    return sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.data.objects if o.type == "MESH")


def shots(path, tag, frame):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    k.preview_materials()
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    pts = [o.matrix_world @ Vector(c) for o in meshes for c in o.bound_box]
    lo = Vector([min(p[i] for p in pts) for i in range(3)])
    hi = Vector([max(p[i] for p in pts) for i in range(3)])
    if frame is None:
        heavy = max(meshes, key=lambda o: len(o.data.polygons))
        hp = [heavy.matrix_world @ Vector(c) for c in heavy.bound_box]
        mid = sum(hp, Vector()) / 8
        frame = ((lo + hi) / 2, max(hi - lo) * 1.05, CLOSE if CLOSE is not None else mid)
    n = tris()
    sc, cam = G.setup_scene()
    out = []
    for name, target, scale in (("whole", frame[0], frame[1]), ("close", frame[2], SCALE)):
        p = os.path.join(os.path.dirname(OUT), "_%s_%s_%s.png" % (os.path.splitext(os.path.basename(OUT))[0], tag, name))
        G.shoot(sc, cam, tuple(target), scale, (900, 700), p, view=(-1.0, -1.3, .8))
        G.whiten(p)
        out.append(p)
    return frame, n, out


frame, n0, b = shots(BEFORE, "before", None)
_, n1, c = shots(AFTER, "after", frame)
G.side_by_side([b[0], c[0], b[1], c[1]], OUT, h=600)
for p in b + c:
    os.remove(p)
print("LITE %s: %d -> %d triangles (%.0f%%)  [before whole, after whole, before close, after close]" % (
    os.path.basename(OUT), n0, n1, 100.0 * n1 / max(1, n0)))
