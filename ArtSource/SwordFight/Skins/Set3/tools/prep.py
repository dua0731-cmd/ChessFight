# Step 1: Tripo FBX -> <Piece>/work/prep.npz (all parts as arrays), the model -> sheet registration, and a first
# material vote per part from what the sheet shows where the part is seen from the front.
# Run: blender -b --python tools/prep.py -- <Piece>
import bpy, sys, os, mathutils
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sheetlib import *
P = sys.argv[sys.argv.index("--") + 1]; W = os.path.join(HERE, P, "work"); os.makedirs(W, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(HERE, P, P.lower() + "_skin3_tripo.fbx"))
V, T, K = [], [], []; off = 0
for o in [o for o in bpy.data.objects if o.type == 'MESH']:
    k = int(''.join(c for c in o.name.split("part_")[-1].split(".")[0] if c.isdigit()) or 999)
    me = o.data; me.transform(o.matrix_world); me.calc_loop_triangles()
    v = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", v); v = v.reshape(-1, 3)
    t = np.empty(len(me.loop_triangles) * 3, np.int32); me.loop_triangles.foreach_get("vertices", t); t = t.reshape(-1, 3)
    V.append(v); T.append(t + off); K.append(np.full(len(t), k, np.int32)); off += len(v)
V, T, K = np.vstack(V), np.vstack(T), np.hstack(K)
lo, hi = V.min(0), V.max(0); V[:, 2] = (V[:, 2] - lo[2]) / (hi[2] - lo[2]); V[:, :2] /= (hi[2] - lo[2])
# front depth buffer at 1000 rows by point splatting of triangle centres + vertices (dense meshes)
S = Sheet(P); N = 1000
def ext(V, n=N):
    r = np.clip((V[:, 2] * n).astype(int), 0, n - 1); l = np.full(n, np.inf); h = np.full(n, -np.inf)
    np.minimum.at(l, r, V[:, 0]); np.maximum.at(h, r, V[:, 0])
    l[~np.isfinite(l)] = np.nan; h[~np.isfinite(h)] = np.nan; return l, h
ml, mr = profile(*ext(V)); sl, sr = profile(S.l[S.rb:S.rt + 1] / S.sc, S.r[S.rb:S.rt + 1] / S.sc)
mc = np.median((ml + mr)[150:280] / 2); scx = np.median((sl + sr)[150:280] / 2)
fa = np.stack([ml - mc, mr - mc], 1); fb = np.stack([sl - scx, sr - scx], 1)
m = dtw(fa, fb); m = np.convolve(np.pad(m, 6, mode='edge'), np.ones(13) / 13, 'valid')
np.savez_compressed(os.path.join(W, "prep.npz"), V=V, T=T, K=K, ml=ml, mr=mr, sl=sl, sr=sr, zmap=m, mc=mc, scx=scx)
def to_px(x, z):
    i = np.clip(z * N - 0.5, 0, N - 1); j = np.interp(i, np.arange(N), m)
    a, b = np.interp(i, np.arange(N), ml), np.interp(i, np.arange(N), mr); c, d = np.interp(j, np.arange(N), sl), np.interp(j, np.arange(N), sr)
    u = np.clip((x - a) / np.maximum(b - a, 1e-5), 0, 1); return (c + u * (d - c)) * S.sc, S.rb + (j + 0.5) / N * S.sc
C = V[T].mean(1); n = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]); A = np.linalg.norm(n, axis=1) / 2 + 1e-12; n = n / (2 * A[:, None])
gx = ((C[:, 0] - lo[0]) * N).astype(int); gz = (C[:, 2] * N).astype(int); g = gz * 2000 + gx
best = np.full(g.max() + 1, np.inf); np.minimum.at(best, g, C[:, 1]); vis = (C[:, 1] < best[g] + 0.002) & (n[:, 1] < -0.3)
u, v = to_px(C[:, 0], C[:, 2]); cls = S.cls[np.clip(v.astype(int), 0, S.h - 1), np.clip(u.astype(int), 0, S.w - 1)]
print("SHIFT max", np.abs(m - np.arange(N)).max().round(1), "sheet rows", S.rb, S.rt, S.w, S.h)
print("part faces area% z0 z1 x0 x1 y0 y1 | silver lacquer shell (front-visible area share)")
for k in np.unique(K):
    q = K == k; vq = V[np.unique(T[q])]; f = q & vis; w = A[f]; t = max(w.sum(), 1e-9)
    s = [int(100 * w[cls[f] == c].sum() / t) for c in range(3)]
    print(k, q.sum(), round(100 * A[q].sum() / A.sum(), 1), *vq[:, 2].min(keepdims=True).round(3), *vq[:, 2].max(keepdims=True).round(3), *(np.r_[vq[:, 0].min(), vq[:, 0].max(), vq[:, 1].min(), vq[:, 1].max()] * 1000).astype(int), "|", *s)
