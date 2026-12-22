# Sword skins Set2: pictures of a painted model at the pixels of its sheets, in Set3's studio.
# Run: blender -b <painted.blend> --python tools/shots.py -- <Piece> <out dir> [views: front back side q q2 low]
import bpy, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sheetlib import *
import view
a = sys.argv[sys.argv.index("--") + 1:]; P, OUT = a[0], a[1]; vs = a[2:] or ["front", "back", "side"]; os.makedirs(OUT, exist_ok=True)
GRIP = {"King": (0.15, 0.27), "Queen": (0.13, 0.26), "Rook": (0.14, 0.30), "Bishop": (0.10, 0.22), "Knight": (0.14, 0.24)}[P]
lo, hi = np.full(3, 1e9), np.full(3, -1e9)
for o in bpy.data.objects:
    if o.type != 'MESH': continue
    v = np.empty(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get("co", v); v = v.reshape(-1, 3); q = (v[:, 2] > GRIP[0]) & (v[:, 2] < GRIP[1])
    if q.any(): lo, hi = np.minimum(lo, v[q].min(0)), np.maximum(hi, v[q].max(0))
g = (float(lo[0] + hi[0]) / 2, float(lo[1] + hi[1]) / 2); print("GRIP", P, g)
cam = view.studio()
for v in vs:
    if v in VIEWS: r = view.on_sheet(cam, Sheet(P, v), g, 16)
    else: r = view.render(cam, v, 1100, 1500, 1.06, (g[0] if P != "Knight" else 0.0, g[1], 0.5), 16)
    save(os.path.join(OUT, f"{P}_{v}.png"), r); print("SHOT", P, v, r.shape, flush=True)
