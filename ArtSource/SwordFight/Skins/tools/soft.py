# Sword skins Set1: a small software renderer (numpy only) to look at a model without starting Blender. The light is a rough
# copy of view.studio(); 'clay' shows the bare shape.
import numpy as np
from field import *
from relief import normals
DIR = {"f": (0, -1, 0), "b": (0, 1, 0), "s": (1, 0, 0), "l": (-1, 0, 0), "q": (0.66, -0.70, 0.27), "p": (-0.66, 0.70, 0.27), "Q": (-0.66, -0.70, 0.27), "u": (0.3, -0.75, 0.6), "e": (0.9, -0.43, 0.12)}

def colours(p, N, atlas, cls):
    """what the material shows at each point: colour (linear), metal"""
    f = lambda uv: samp(atlas, uv[:, 0] * atlas.shape[1], (1 - uv[:, 1]) * atlas.shape[0]); g = lambda uv: samp(cls, uv[:, 0] * cls.shape[1], (1 - uv[:, 1]) * cls.shape[0])
    a = f(p["uv1"]) ** 2.2; b = f(p["uv2"]) ** 2.2; fc = np.where(p["flat"] > .5, ss(np.abs(N[:, 0] * p["ax"] + N[:, 1] * p["ay"]), .22, .50), 1.0); s = np.where(p["flat"] > .5, p["side"] * (1 - fc), p["t"]); w = np.maximum(np.where(p["flat"] > .5, (1 - p["side"]) * (1 - fc), 0), p["plain"]); s = np.minimum(s, 1 - w)
    c = a * (1 - s - w)[:, None] + b * s[:, None] + p["wc"] * w[:, None]; m = g(p["uv1"])[:, 0] * (1 - s - w) + g(p["uv2"])[:, 0] * s + p["wm"] * w; return c, m

def env(R):
    z = np.interp((R[:, 2] + 1) / 2, [.16, .36, .49, .62, .88], [.80, .87, .95, 1.05, .92]); x = np.interp((R[:, 0] + 1) / 2, [.04, .16, .36, .58, .80, .96], [.95, .52, 1, 1.02, .52, .95]); return z * x * 1.15
SUN = [(2.3, (0.9, -.15, -.15)), (2.3, (-.9, -.15, .15)), (1.7, (0, 1.25, 0)), (1.7, (0, -1.25, 0))]
def euler(r):
    a, b, c = r; X = np.array([[1, 0, 0], [0, np.cos(a), -np.sin(a)], [0, np.sin(a), np.cos(a)]]); Y = np.array([[np.cos(b), 0, np.sin(b)], [0, 1, 0], [-np.sin(b), 0, np.cos(b)]]); Z = np.array([[np.cos(c), -np.sin(c), 0], [np.sin(c), np.cos(c), 0], [0, 0, 1]]); return Z @ Y @ X
def lit(c, m, N, v):
    R = 2 * (N @ v)[:, None] * N - v; e = env(R); d = np.full(len(N), .86);
    for E, r in SUN: d += E / np.pi * np.maximum(N @ -(euler(r) @ np.array([0, 0, -1.0])), 0)
    fr = .04 * e; return c * (m * e + (1 - m) * d / 1.32)[:, None] + ((1 - m) * fr * .5)[:, None]

def render(M, d, across, row, height, px, atlas=None, cls=None, clay=False, aspect=None, ss_=2, parts=None):
    """orthographic: centre across (pixels along the picture's right) and row, height in sheet pixels, px = rows of the picture"""
    S = M.S; v = np.array(DIR[d], float); v /= np.linalg.norm(v); right = np.cross([0, 0, 1.0], v); right /= np.linalg.norm(right); up = np.cross(v, right); H = px * ss_; W = int(px * (aspect or .5)) * ss_; k = H / height; best = np.full(H * W, np.inf, np.float32); img = np.ones((H * W, 3), np.float32); al = np.zeros(H * W, bool)
    for p in M.parts:
        if parts and p["name"] not in parts: continue
        V = p["V"]; Q = p["Q"]; N = p["N"]; P = np.stack([V[:, 0] - S.axis, V[:, 1], -(V[:, 2] - row)], 1); sx, sy, dp = (P @ right - across) * k + W / 2, H / 2 - (P @ up) * k, -(P @ v)
        if clay: c = lit(np.full((len(V), 3), .55), np.full(len(V), .0), N, v) * .75 + .25 * lit(np.full((len(V), 3), .6), np.ones(len(V)), N, v)
        else: c, m = colours(p, N, atlas, cls); c = lit(c, m, N, v)
        x, y = sx[Q], sy[Q]; ext = np.maximum(np.ptp(x, 1), np.ptp(y, 1)); on = (x.max(1) > 0) & (x.min(1) < W) & (y.max(1) > 0) & (y.min(1) < H); n = np.clip(np.ceil(ext * 1.35).astype(int) + 1, 2, 40 if len(Q) > 400 else 600)
        for u in np.unique(n[on]):
            ids = np.nonzero(on & (n == u))[0]; g = (np.arange(u) + .5) / u; a, b = (q.ravel()[None] for q in np.meshgrid(g, g)); w4 = [(1 - a) * (1 - b), a * (1 - b), a * b, (1 - a) * b]
            for i in range(0, len(ids), 400000 // (u * u) + 1):
                q = Q[ids[i:i + 400000 // (u * u) + 1]]; mx = lambda A: sum(A[q[:, j]][:, None] * w4[j] for j in range(4)).ravel(); X, Y, D = mx(sx).astype(int), mx(sy).astype(int), mx(dp).astype(np.float32); o = (X >= 0) & (X < W) & (Y >= 0) & (Y < H); ix = Y[o] * W + X[o]; D = D[o]
                np.minimum.at(best, ix, D); win = D <= best[ix]; ix = ix[win]
                if len(Q) > 400:
                    for j in range(3): img[ix, j] = mx(c[:, j])[o][win]
                else:                                    # few, large faces: the sheet read at every point
                    at_ = lambda A: np.stack([mx(A[:, j])[o][win] for j in range(A.shape[1])], 1) if A.ndim == 2 else mx(A)[o][win]; f = {k_: at_(p[k_]) for k_ in ("uv1", "uv2", "wc", "flat", "ax", "ay", "side", "t", "plain", "wm")}; n_ = at_(N); c_, m_ = colours(f, n_, atlas, cls); img[ix] = lit(np.full_like(c_, .55), m_ * 0, n_, v) if clay else lit(c_, m_, n_, v)
                al[ix] = True
    im = np.where(al[:, None], np.clip(img, 0, 1) ** (1 / 2.2), 1).reshape(H, W, 3); return im.reshape(px, ss_, W // ss_, ss_, 3).mean((1, 3)) if ss_ > 1 else im
