# Sword skins Set2: a small software renderer on numpy (no Blender): which triangle a sheet pixel sees, its depth and its
# normal, for the front, back and side sheets. Triangles are sampled by points closer than a pixel.
import numpy as np
from sheetlib import *

def project(S, V, g):
    """model points -> (column, row from the bottom, depth: smaller = nearer) on sheet S; g = grip axis (x, y)"""
    x, y, z = V[:, 0] - g[0], V[:, 1] - g[1], V[:, 2]
    u = {"front": x, "back": -x, "side": y}[S.view]; d = {"front": y, "back": -y, "side": -x}[S.view]
    return S.cx + u * S.sc, S.rb + z * S.sc, d
def normals(V, T):
    n = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]); return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-20)
def vertex_normals(V, T):
    n = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]); o = np.zeros((len(V), 3))
    for i in range(3):
        for j in range(3): o[:, j] += np.bincount(T[:, i], n[:, j], len(V))
    return o / np.maximum(np.linalg.norm(o, axis=1, keepdims=True), 1e-20)
def raster(S, V, T, g, ss=1, cull=True, step=0.7):
    """(tri, depth, bary u, bary v) pictures, ss times the sheet's size; tri -1 = nothing there. cull: only faces turned
    to the viewer"""
    W, H = S.w * ss, S.h * ss; c, r, d = project(S, V, g); c, r = c * ss, r * ss
    a = np.stack([c, r], 1)[T]; e = np.maximum.reduce([np.abs(a[:, i] - a[:, (i + 1) % 3]).max(1) for i in range(3)])
    ar = (a[:, 1, 0] - a[:, 0, 0]) * (a[:, 2, 1] - a[:, 0, 1]) - (a[:, 1, 1] - a[:, 0, 1]) * (a[:, 2, 0] - a[:, 0, 0])
    ok = (ar > 0) if cull else np.ones(len(T), bool)
    ok &= (a[:, :, 0].max(1) > 0) & (a[:, :, 0].min(1) < W) & (a[:, :, 1].max(1) > 0) & (a[:, :, 1].min(1) < H)
    n = np.clip(np.ceil(e / step).astype(int), 1, 400); best = np.full(W * H, np.inf, np.float32); parts = []
    for m in np.unique(n[ok]):
        ids = np.nonzero(ok & (n == m))[0]; i, j = np.meshgrid(np.arange(m + 1), np.arange(m + 1), indexing="ij"); q = i + j <= m; bu, bv = (i[q] / m).astype(np.float32), (j[q] / m).astype(np.float32)
        # a hair inside, so a sample on an edge never lands outside its triangle
        bu, bv = bu * 0.98 + 0.0067, bv * 0.98 + 0.0067
        for s in range(0, len(ids), max(1, 4_000_000 // len(bu))):
            t = ids[s:s + max(1, 4_000_000 // len(bu))]; w0 = 1 - bu - bv
            f = lambda q_: (q_[T[t, 0]][:, None] * w0 + q_[T[t, 1]][:, None] * bu + q_[T[t, 2]][:, None] * bv)
            x, y, z = f(c.astype(np.float32)), f(r.astype(np.float32)), f(d.astype(np.float32)); xi, yi = np.floor(x).astype(np.int32), np.floor(y).astype(np.int32)
            k = (xi >= 0) & (xi < W) & (yi >= 0) & (yi < H); p = (yi * W + xi)[k]; z = z[k]; np.minimum.at(best, p, z); parts.append((t, len(bu), k, p, z, bu, bv))
    tri = np.full(W * H, -1, np.int32); U, W_ = np.zeros(W * H, np.float32), np.zeros(W * H, np.float32)
    for t, nb, k, p, z, bu, bv in parts:
        q = z <= best[p] + 1e-7; tt = np.broadcast_to(t[:, None], (len(t), nb))[k][q]; tri[p[q]] = tt
        U[p[q]] = np.broadcast_to(bu, (len(t), nb))[k][q]; W_[p[q]] = np.broadcast_to(bv, (len(t), nb))[k][q]
    return tri.reshape(H, W), best.reshape(H, W), U.reshape(H, W), W_.reshape(H, W)
def close(tri, dep, n=2):
    """pinholes in a splat picture filled from their neighbours"""
    tri, dep = tri.copy(), dep.copy()
    for _ in range(n):
        h = tri < 0; cnt = sum(np.roll(~h, a, x).astype(int) for a in (1, -1) for x in (0, 1)); f = h & (cnt >= 3)
        for a in (1, -1):
            for x in (0, 1): s = f & (tri < 0) & (np.roll(tri, a, x) >= 0); tri[s] = np.roll(tri, a, x)[s]; dep[s] = np.roll(dep, a, x)[s]
    return tri, dep
