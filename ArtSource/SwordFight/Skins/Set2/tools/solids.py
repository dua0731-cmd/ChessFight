# Sword skins Set2: clean solids measured off the sheets - turned rings, pearls, cut stones - and a mesh splitter that
# makes every triangle about as small as a sheet pixel, so that colours can live on the vertices.
import numpy as np
from splat import *
from register import sample
from blades import soft, grow, fill, pick, sdf, ext, up2

def split(V, T, L, extra=(), rounds=6):
    """edges longer than L halved (neighbours stay joined); `extra` = per-vertex arrays carried along. Returns V, T, extra, src (old triangle)"""
    extra = [np.asarray(a) for a in extra]; src = np.arange(len(T))
    for _ in range(rounds):
        E = np.sort(np.stack([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]], 1).reshape(-1, 2), 1); key = E[:, 0].astype(np.int64) * len(V) + E[:, 1]; u, inv = np.unique(key, return_inverse=True); a, b = u // len(V), u % len(V)
        ln = np.linalg.norm(V[a] - V[b], axis=1); mk = ln > L
        if not mk.any(): break
        idx = np.full(len(u), -1, np.int64); idx[mk] = len(V) + np.arange(mk.sum()); V = np.vstack([V, (V[a[mk]] + V[b[mk]]) / 2]); extra = [np.concatenate([x, (x[a[mk]] + x[b[mk]]) / 2]) for x in extra]
        m = idx[inv.reshape(-1, 3)]; n = (m >= 0).sum(1); O, S = [T[n == 0]], [src[n == 0]]
        q = n == 3; t, e = T[q], m[q]; O += [np.stack(k, 1) for k in ((t[:, 0], e[:, 0], e[:, 2]), (e[:, 0], t[:, 1], e[:, 1]), (e[:, 2], e[:, 1], t[:, 2]), (e[:, 0], e[:, 1], e[:, 2]))]; S += [src[q]] * 4
        for k in range(3):                                   # one edge split; two edges split (the third, k, whole)
            r = [k, (k + 1) % 3, (k + 2) % 3]; q = (n == 1) & (m[:, k] >= 0); t, e = T[q][:, r], m[q][:, k]; O += [np.stack([t[:, 0], e, t[:, 2]], 1), np.stack([e, t[:, 1], t[:, 2]], 1)]; S += [src[q]] * 2
            q = (n == 2) & (m[:, k] < 0); t, e1, e2 = T[q][:, r], m[q][:, r[1]], m[q][:, r[2]]; O += [np.stack([t[:, 0], t[:, 1], e1], 1), np.stack([t[:, 0], e1, e2], 1), np.stack([e2, e1, t[:, 2]], 1)]; S += [src[q]] * 3
        T, src = np.concatenate(O), np.concatenate(S)
    return V, T, extra, src

def run(S, r, x):
    """the stretch of ink on row r that holds (or is nearest to) column x"""
    q = np.nonzero(np.diff(np.r_[0, S.ink[r].astype(int), 0]))[0].reshape(-1, 2); k = np.argmin(np.maximum(np.maximum(q[:, 0] - x, x - q[:, 1]), 0)); return q[k]
def profile(F, B, z0, z1, x0=0.0, side=0):
    """half width of a turned part for every front row z0..z1 (front and back sheet, left and right edge together; side: only
    the outer edges of a tower that stands at x0)"""
    r0, r1 = int(np.ceil(F.rb + z0 * F.sc)), int(F.rb + z1 * F.sc); o = []
    for r in range(r0, r1 + 1):
        a, b = run(F, r, F.cx + x0 * F.sc); q = int(round(B.rb + (r - F.rb) / F.sc * B.sc)); c, d = run(B, q, B.cx - x0 * B.sc)
        w = [F.cx + x0 * F.sc - a, b - F.cx - x0 * F.sc, B.cx - x0 * B.sc - c, d - B.cx + x0 * B.sc]; w = w if not side else ([w[1], w[2]] if side > 0 else [w[0], w[3]]); o.append(np.median(w))
    return (np.arange(r0, r1 + 1) + .5 - F.rb) / F.sc, np.array(o) / F.sc
def turned(z, w, n, ratio=1.0, x0=0.0, y0=0.0, sm=.8, jump=2.2, sc=1500.0, caps=False):
    """a solid of revolution (ellipse: depth = width * ratio) through the measured half widths, smooth between its steps"""
    w = w * sc; cut = np.nonzero(np.abs(np.diff(w)) > jump)[0] + 1; o = []
    for a in np.split(np.arange(len(w)), cut):
        s = w[a]
        if len(a) > 3: p = np.r_[s[:1], s[:1], s[:1], s, s[-1:], s[-1:], s[-1:]].astype(float); k = np.exp(-.5 * (np.arange(-3, 4) / sm) ** 2); k /= k.sum(); s = np.convolve(p, k, "valid")
        o.append(s)
    w = np.concatenate(o) / sc
    if caps: z, w, ratio = np.r_[z[0], z, z[-1]], np.r_[w[0] * .01, w, w[-1] * .01], ratio if np.ndim(ratio) == 0 else np.r_[ratio[0], ratio, ratio[-1]]
    t = np.arange(n) * 2 * np.pi / n; V = np.stack([x0 + np.outer(w, np.sin(t)), y0 - np.outer(w * ratio, np.cos(t)), np.repeat(z[:, None], n, 1)], 2).reshape(-1, 3)
    i, j = (k.ravel() for k in np.meshgrid(np.arange(len(z) - 1), np.arange(n), indexing="ij")); a, b, c, d = i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j; return V, np.concatenate([np.stack([a, b, c], 1), np.stack([a, c, d], 1)])
def hoop(S, R, c, w, y0, y1, sign=-1, n=360, m=14):
    """a rounded silver band round a stone: inner edge on the outline R (sheet pixels round c), w pixels wide, from depth y0 up to y1"""
    a = np.arange(n) * 2 * np.pi / n; r0 = np.interp(a, np.arange(len(R) + 1) * 2 * np.pi / len(R), np.r_[R, R[0]]); t = np.linspace(0, 1, m); up = np.r_[0, np.sin(np.pi * np.clip(t * .94 + .03, 0, 1)) ** .55, 0]; o = np.r_[0, t, 1] * w
    X, Z = c[0] + (r0[None] - .8 + o[:, None]) * np.cos(a), c[1] + (r0[None] - .8 + o[:, None]) * np.sin(a); Y = np.repeat((y0 + (y1 - y0) * up)[:, None], n, 1); V = np.stack([(X - S.cx) / S.sc * (1 if S.view == "front" else -1), Y, (Z - S.rb) / S.sc], 2).reshape(-1, 3)
    k = m + 2; i, j = (q.ravel() for q in np.meshgrid(np.arange(k - 1), np.arange(n), indexing="ij")); A, B, C, D = i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j; T = np.concatenate([np.stack([A, B, C], 1), np.stack([A, C, D], 1)])
    f = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]])[:, 1].sum() * sign; return V, T if f > 0 else T[:, ::-1]
def ball(c, r, n=40, k=(1, 1, 1)):
    t, f = (q.ravel() for q in np.meshgrid(np.linspace(0, np.pi, n + 1), np.arange(2 * n) * np.pi / n, indexing="ij")); V = np.stack([np.sin(t) * np.cos(f), -np.cos(t), np.sin(t) * np.sin(f)], 1) * r * np.array(k) + np.array(c)
    i, j = (q.ravel() for q in np.meshgrid(np.arange(n), np.arange(2 * n), indexing="ij")); m = 2 * n; a, b, e, d = i * m + j, i * m + (j + 1) % m, (i + 1) * m + (j + 1) % m, (i + 1) * m + j; T = np.concatenate([np.stack([a, b, e], 1), np.stack([a, e, d], 1)]); return V, orient(V, T, np.array(c))
def orient(V, T, c):
    """faces turned away from the point c (closed or half-closed convex solids)"""
    n = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]); bad = (n * (V[T].mean(1) - c)).sum(1) < 0; T = T.copy(); T[bad] = T[bad][:, ::-1]; return T[np.linalg.norm(n, axis=1) > 1e-14]
def circle(S, x, y, r, dr=5, dc=5):
    """a pearl's drawn circle near (x, y, r), in sheet pixels: the ring where it is brightest inside against outside"""
    a = np.arange(48) * 2 * np.pi / 48; g = gb(S.lum, 1); best = (-1, x, y, r)
    for step in (2.0, .5):
        _, x, y, r = best; rng = dc if step == 2.0 else 1.5
        for rr in np.arange(r - (dr if step == 2.0 else 1.5), r + (dr if step == 2.0 else 1.5) + .1, step):
            for xx in np.arange(x - rng, x + rng + .1, step):
                for yy in np.arange(y - rng, y + rng + .1, step):
                    f = lambda q: g[np.clip((yy + q * np.sin(a)).astype(int), 0, S.h - 1), np.clip((xx + q * np.cos(a)).astype(int), 0, S.w - 1)]
                    s = np.minimum(f(rr - 1.5) - f(rr + 1.5), .35).mean() - .002 * abs(rr - r)
                    if s > best[0]: best = (s, xx, yy, rr)
    return best[1], best[2], best[3]
def outline_of(m, c, n):
    """radius of a mask along n directions from the point c (column, row), smoothed a little"""
    a = np.arange(n) * 2 * np.pi / n; v = blur(m.astype(np.float32), 1); d = np.arange(0, max(m.shape), .25); y, x = np.clip(c[1] - .5 + np.outer(d, np.sin(a)), 0, m.shape[0] - 1.001), np.clip(c[0] - .5 + np.outer(d, np.cos(a)), 0, m.shape[1] - 1.001)
    i, j = y.astype(int), x.astype(int); f, g = y - i, x - j; q = (v[i, j] * (1 - g) + v[i, j + 1] * g) * (1 - f) + (v[i + 1, j] * (1 - g) + v[i + 1, j + 1] * g) * f; return d[np.argmax(q < .5, 0)]
CUTS = {"brilliant": (16, [(1.0, 0.0, 16, 0.0), (.78, .66, 8, .5), (.47, 1.0, 8, 0.0)]), "step": (4, [(1.0, 0.0, 4, 0.0), (.62, .72, 4, 0.0), (.18, 1.0, 4, 0.0)])}
def stone(S, m, c, y0, y1, cut="brilliant", sign=-1, gx=0.0, grow_=.6, turn=0.0):
    """a cut stone over the mask m of sheet S: girdle on the drawn outline at depth y0, table at y1; every facet flat"""
    n, rings = CUTS[cut]; N = 720; R = outline_of(m, c, N) + grow_; P = []
    for r, h, k, t in rings:
        a = ((np.arange(k) + t) * 2 * np.pi / k + turn) % (2 * np.pi); rr = np.interp(a, np.arange(N + 1) * 2 * np.pi / N, np.r_[R, R[0]]) * r; P.append(np.stack([c[0] + rr * np.cos(a), np.full(k, y0 + (y1 - y0) * h), c[1] + rr * np.sin(a)], 1))
    F = []; o = np.cumsum([0] + [len(p) for p in P])
    if cut == "brilliant":
        G, M, T_ = o[:3]
        for j in range(8):
            t0, t1, m0, m1, g0, g1, g2 = T_ + j, T_ + (j + 1) % 8, M + j, M + (j - 1) % 8, G + 2 * j, G + 2 * j + 1, G + (2 * j + 2) % 16
            F += [(t0, t1, m0), (t0, m0, g0), (t0, g0, m1), (m0, g0, g1), (m0, g1, g2)]
        top = [T_ + j for j in range(8)]
    else:
        for a, b in ((0, 1), (1, 2)):
            for j in range(n): A, B, C, D = o[a] + j, o[a] + (j + 1) % n, o[b] + (j + 1) % n, o[b] + j; F += [(A, B, C), (A, C, D)]
        top = [o[2] + j for j in range(n)]
    F += [(top[0], top[i], top[i + 1]) for i in range(1, len(top) - 1)]; p = np.vstack(P); u = np.stack([(p[:, 0] - S.cx) / S.sc * (1 if S.view == "front" else -1), p[:, 1], (p[:, 2] - S.rb) / S.sc], 1)
    F = np.array(F); V, T = u[F].reshape(-1, 3), np.arange(3 * len(F)).reshape(-1, 3); ctr = np.array([u[:, 0].mean(), y0 - sign * .05, u[:, 2].mean()]); return V, orient(V, T, ctr)
