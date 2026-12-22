# Sword skins Set2: how far every place of the model is from the same place of a sheet (a dense, smooth displacement),
# found by comparing a software picture of the model with the sheet, coarse to fine.
import numpy as np
from sheetlib import *
from splat import *

def lift(a): return np.clip(a, 0, 1)
def part_colours(S, tri, K):
    """median sheet colour under every part as this view sees it"""
    p = np.where(tri >= 0, K[np.maximum(tri, 0)], -1); o = {}
    for k in np.unique(p[p >= 0]):
        q = (p == k) & S.ink
        if q.sum() > 12: o[int(k)] = np.median(S.px[q], 0)
    return p, o
def features(S, V, T, K, g, L=(-0.25, -0.75, 0.6)):
    tri, dep, _, _ = raster(S, V, T, g); tri, dep = close(tri, dep)
    if len(K) == len(V): K = K[T[:, 0]]
    p, colr = part_colours(S, tri, K); n = vertex_normals(V, T); f = n[T].mean(1)
    if S.view == "back": L = (-L[0], -L[1], L[2])
    if S.view == "side": L = (0.75, -0.2, 0.6)
    L = np.array(L) / np.linalg.norm(L); sh = np.clip(0.45 + 0.55 * (f @ L), 0, 1); al = tri >= 0; m = np.ones(tri.shape + (3,), np.float32); lut = np.full((K.max() + 1, 3), 0.7, np.float32)
    for k, c in colr.items(): lut[k] = c
    m[al] = lut[p[al]] * (0.45 + 0.65 * sh[tri[al]])[:, None]; dd = np.where(al, dep, 0.2); e = np.zeros(tri.shape, np.float32)
    for ax in (0, 1): e = np.maximum(e, np.clip(np.abs(dd - np.roll(dd, 1, ax)) / 0.006, 0, 1) * 0.8); e = np.maximum(e, (p != np.roll(p, 1, ax)) * 0.6)
    return m.astype(np.float32), e, al, p, dep
def edges(px, al):
    l = px * al[..., None] + (1 - al[..., None]); e = np.zeros(l.shape[:2], np.float32)
    for ax in (0, 1): e = np.maximum(e, np.abs(l - np.roll(l, 1, ax)).max(2) * 2.2)
    return np.clip(e, 0, 1)
def half(a):
    h, w = a.shape[0] // 2 * 2, a.shape[1] // 2 * 2; a = a[:h, :w]; return (a[0::2, 0::2] + a[1::2, 0::2] + a[0::2, 1::2] + a[1::2, 1::2]) / 4
def sample(a, y, x):
    h, w = a.shape[:2]; y, x = np.clip(y, 0, h - 1.001), np.clip(x, 0, w - 1.001); i, j = y.astype(np.int32), x.astype(np.int32); f, g = (y - i).astype(np.float32), (x - j).astype(np.float32)
    if a.ndim == 3: f, g = f[..., None], g[..., None]
    return (a[i, j] * (1 - g) + a[i, j + 1] * g) * (1 - f) + (a[i + 1, j] * (1 - g) + a[i + 1, j + 1] * g) * f
def stack(px, e, al):
    d = np.clip((edt(al, 10) - edt(~al, 10)) / 10, -1, 1); w = al[..., None]; q = px * w + (1 - w)
    lum = q.mean(2, keepdims=True); return np.concatenate([lum * 0.7, (q - lum) * 1.6, blur(e, 1)[..., None] * 0.9, d[..., None] * 0.8], 2).astype(np.float32)
def flow(Fm, Fs, wgt, levels=(3, 2, 1, 0), R=(4, 3, 2, 2), win=(5, 6, 8, 9), smooth=(5, 7, 10, 12), D0=None):
    """displacement (dy, dx) on the model's picture: Fm(p) looks like Fs(p + D(p))"""
    P, Q, W = [Fm], [Fs], [wgt.astype(np.float32)]
    for _ in range(max(levels)): P.append(half(P[-1])); Q.append(half(Q[-1])); W.append(half(W[-1]))
    h, w = P[levels[0]].shape[:2]; D = np.zeros((h, w, 2), np.float32)
    if D0 is not None:
        d = D0
        for _ in range(levels[0]): d = np.dstack([half(d[..., i]) for i in (0, 1)]) / 2
        D = d[:h, :w].copy()
    for li, (l, r, wn, sm) in enumerate(zip(levels, R, win, smooth)):
        a, b, wt = P[l], Q[l], W[l]; h, w = a.shape[:2]
        if D.shape[:2] != (h, w): y, x = np.mgrid[0:h, 0:w]; D = sample(D, (y - 0.5) / 2, (x - 0.5) / 2) * 2
        for it in range(2):
            y, x = np.mgrid[0:h, 0:w]; best = np.full((h, w), np.inf, np.float32); C = {}
            for dy in range(-r, r + 1):
                for dx in range(-r, r + 1):
                    c = ((sample(b, y + D[..., 0] + dy, x + D[..., 1] + dx) - a) ** 2).sum(2) * wt; c = gb(c, wn) + 1e-5 * (dy * dy + dx * dx); C[dy, dx] = c
            K_ = list(C); A = np.stack([C[k] for k in K_]); i = A.argmin(0); dyx = np.array(K_)[i]; m0 = np.take_along_axis(A, i[None], 0)[0]; mean = A.mean(0); o = np.zeros((h, w, 2), np.float32)
            for ax in (0, 1):                               # parabola through the neighbours
                s = [0, 0]; s[ax] = 1; lo = np.full((h, w), np.nan, np.float32); hi = lo.copy()
                for k, (dy, dx) in enumerate(K_):
                    q = (dyx[..., 0] == dy) & (dyx[..., 1] == dx); n0, n1 = (dy - s[0], dx - s[1]), (dy + s[0], dx + s[1])
                    if n0 in C and n1 in C: lo[q], hi[q] = C[n0][q], C[n1][q]
                den = lo + hi - 2 * m0; o[..., ax] = np.where(np.isfinite(den) & (den > 1e-9), np.clip(0.5 * (lo - hi) / np.maximum(den, 1e-9), -0.5, 0.5), 0)
            conf = np.clip((mean - m0) / np.maximum(mean, 1e-6), 0, 1) ** 2 * np.sqrt(np.maximum(mean, 0)) * (gb(wt, 2) > 0.2) + 1e-7
            new = D + dyx + np.nan_to_num(o); D = np.dstack([gb(new[..., i_] * conf, sm) / gb(conf, sm) for i_ in (0, 1)]).astype(np.float32); r = max(r - 1, 1)
    h, w = Fm.shape[:2]
    while D.shape[:2] != (h, w):                            # stopped at a coarse level: brought back to full size
        n = [k for k in range(len(P)) if P[k].shape[:2] == D.shape[:2]][0] - 1; hh, ww = P[n].shape[:2]; y, x = np.mgrid[0:hh, 0:ww]; D = sample(D, (y - 0.5) / 2, (x - 0.5) / 2) * 2
    return D
