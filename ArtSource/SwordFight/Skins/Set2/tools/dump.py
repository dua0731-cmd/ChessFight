# Sword skins Set2: the parts of the first paint pass (paint_skin2.py -> <Piece>/work/stage1.blend) as plain arrays, so
# the fitting to the sheets runs without Blender.  Run: blender -b --python tools/dump.py -- <Pieces ...>
# Out: <Piece>/work/stage1.npz  V (n, 3), T (m, 3), K (m) part number, C (m) class index, cls (names), F (m) flat shaded
import bpy, sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sheetlib import *
for P in sys.argv[sys.argv.index("--") + 1:]:
    bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, P, "work", "stage1.blend")); V, T, K, C, F, names, off = [], [], [], [], [], [], 0
    for o in sorted((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: o.name):
        me = o.data; me.calc_loop_triangles(); k = int(o.name.replace("tripo_part_", "")); c = o.get("skin_material", "")
        if c not in names: names.append(c)
        v = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", v); t = np.empty(len(me.loop_triangles) * 3, np.int32); me.loop_triangles.foreach_get("vertices", t)
        s = np.empty(len(me.polygons), bool); me.polygons.foreach_get("use_smooth", s)
        V.append(v.reshape(-1, 3)); T.append(t.reshape(-1, 3) + off); off += len(me.vertices); n = len(me.loop_triangles); K.append(np.full(n, k, np.int32)); C.append(np.full(n, names.index(c), np.int32)); F.append(np.full(n, not s.any(), bool))
    np.savez_compressed(os.path.join(HERE, P, "work", "stage1.npz"), V=np.vstack(V), T=np.vstack(T), K=np.hstack(K), C=np.hstack(C), F=np.hstack(F), cls=np.array(names)); print("DUMP", P, off, "verts", len(np.hstack(K)), "tris", names, flush=True)
