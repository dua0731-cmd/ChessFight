"""rm_orang_body.py - how far a place is from the orangutan's own skin, inside or out, in any pose (R1121, 12-22).

At rest, once: for its trunk with its head and for each leg a grid of the distance to that part's skin (- inside, by the winding
number: the part is cut off the rest of the body, so it has holes, and the nearest point's own normal says nothing by an armpit)
and of the skin's weights. In a pose: the place is taken back to rest as the skin round it was brought out of it, and looked up."""
import os

import numpy as np

STEP, ROUND = .125, .55
PARTS = {"trunk": ("trunk", "head"), "leg_l": ("leg_l",), "leg_r": ("leg_r",)}
BONES = {"trunk": ("hips", "spine_01", "spine_02", "spine_03", "neck_01", "head"), "leg_l": ("thigh_l", "calf_l"), "leg_r": ("thigh_r", "calf_r")}


def _winding(q, A, B, C):
    """How often the triangles go round the places q (1 inside a closed skin, 0 outside)."""
    out = np.zeros(len(q), np.float32)
    for a in range(0, len(q), 256):
        x = q[a:a + 256, None]
        u, v, w = A[None] - x, B[None] - x, C[None] - x
        lu, lv, lw = (np.sqrt((k * k).sum(2)) for k in (u, v, w))
        top = (u * np.cross(v, w)).sum(2)
        low = lu * lv * lw + (u * v).sum(2) * lw + (v * w).sum(2) * lu + (w * u).sum(2) * lv
        out[a:a + 256] = (2 * np.arctan2(top, low)).sum(1) / (4 * np.pi)
    return out


def _nearest(q, pts):
    """Distance to and number of the nearest of pts."""
    far, who = np.zeros(len(q), np.float32), np.zeros(len(q), int)
    p2 = (pts * pts).sum(1)
    for a in range(0, len(q), 1024):
        x = q[a:a + 1024]
        d = (x * x).sum(1)[:, None] + p2[None] - 2 * x @ pts.T
        k = d.argmin(1)
        who[a:a + 1024], far[a:a + 1024] = k, np.sqrt(np.maximum(d[np.arange(len(x)), k], 0))
    return far, who


def build(rig):
    out = {}
    for name, parts in PARTS.items():
        mine = np.any([rig.part[n] for n in parts], 0)
        tri = rig.tri[mine[rig.tri].any(1)]
        v = rig.v.astype(np.float32)
        A, B, C = (v[tri[:, k]] for k in range(3))
        W = rig.W[:, [rig.i[b] for b in BONES[name]]].astype(np.float32)
        lo, hi = v[mine].min(0) - ROUND, v[mine].max(0) + ROUND
        n = np.ceil((hi - lo) / STEP).astype(int) + 1
        grid = np.stack(np.meshgrid(*(np.arange(k) for k in n), indexing="ij"), -1).reshape(-1, 3).astype(np.float32) * STEP + lo
        pts = np.concatenate((v[np.unique(tri)], (A + B) / 2, (B + C) / 2, (C + A) / 2, (A + B + C) / 3))
        w0 = np.concatenate((W[np.unique(tri)], W[tri].mean(1)[np.tile(np.arange(len(tri)), 4)]))
        far, who = _nearest(grid, pts)
        wind = _winding(grid, A, B, C)
        if wind.sum() < 0:
            wind = -wind
        d = np.where(wind > .5, -far, far).reshape(n)
        w = w0[who]
        w = (w / np.maximum(w.sum(1, keepdims=True), 1e-6)).reshape(*n, -1)
        for _ in range(2):                                   # the weights a little blurred: no seams between cells
            for ax in range(3):
                w = (np.roll(w, 1, ax) + 2 * w + np.roll(w, -1, ax)) / 4
        out[name + "/d"], out[name + "/w"], out[name + "/lo"] = d.astype(np.float32), w.astype(np.float32), lo
    return out


class Body:
    def __init__(self, rig, path):
        """path: where the grids are kept (made if missing or older than the rig's own file)."""
        src = rig.path
        if not os.path.exists(path) or os.path.getmtime(path) < os.path.getmtime(src):
            np.savez(path, **build(rig))
        f = np.load(path)
        self.rig, self.f = rig, {}
        for name in PARTS:
            d, w, lo = f[name + "/d"], f[name + "/w"], f[name + "/lo"]
            g = np.stack(np.gradient(d, STEP), -1)
            self.f[name] = (np.concatenate((d[..., None], g), -1).astype(float).reshape(-1, 4), w.astype(float).reshape(-1, w.shape[-1]),
                            np.array(d.shape), lo.astype(float), [rig.i[b] for b in BONES[name]])

    @staticmethod
    def _read(F, n, lo, y):
        """The grid's values at y (between its places; F: a row for each of its n places), and how far y is out of it."""
        x = (y - lo) / STEP
        c = np.minimum(np.maximum(x, 0), n - 1.001)
        out = np.sqrt(((x - c) ** 2).sum(1)) * STEP
        k = c.astype(int)
        t = c - k
        s = 1 - t
        at = (k[:, 0] * n[1] + k[:, 1]) * n[2] + k[:, 2]
        across, along = n[1] * n[2], n[2]
        ab = (s[:, 0] * s[:, 1], s[:, 0] * t[:, 1], t[:, 0] * s[:, 1], t[:, 0] * t[:, 1])
        v = 0.0
        for q, o in zip(ab, (0, along, across, across + along)):
            v = v + F.take(at + o, 0) * (q * s[:, 2])[:, None] + F.take(at + o + 1, 0) * (q * t[:, 2])[:, None]
        return v, out

    def far(self, G, p, X, parts=("trunk", "leg_l", "leg_r")):
        """How far the places X (n x 3) are from the skin of these parts (- inside), and the way out of it (n x 3)."""
        X = np.asarray(X, float)
        best, way = np.full(len(X), 9.0), np.zeros((len(X), 3))
        for name in parts:
            F, H, size, lo, bones = self.f[name]
            A = G[bones]
            t = p[bones] - np.einsum("bij,bj->bi", A, self.rig.h[bones])
            Y = np.einsum("bji,nbj->nbi", A, X[:, None] - t[None])        # taken back as each of its bones alone would
            h, tail = self.rig.h[bones], self.rig.h[bones] + self.rig.R0[bones][:, :, 1] * self.rig.length[bones][:, None]
            u = tail - h
            s = np.clip(np.einsum("nbj,bj->nb", Y - h[None], u) / (u * u).sum(1), 0, 1)
            near = np.linalg.norm(Y - h[None] - s[..., None] * u[None], axis=2).argmin(1)
            y = Y[np.arange(len(X)), near]
            for _ in range(3):
                w = self._read(H, size, lo, y)[0]
                w = w / np.maximum(w.sum(1, keepdims=True), 1e-6)
                y = np.einsum("nb,nbi->ni", w, Y)
            v, out = self._read(F, size, lo, y)
            d = v[:, 0] + out
            z = d < best
            g = np.einsum("nb,bij,nj->ni", w, A, v[:, 1:])
            g = g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9)
            best[z], way[z] = d[z], g[z]
        return best, way
