"""Unroll the liked castle's towers and lay its flat faces out as pictures: relief (m), colour, shading normal."""

import os

import numpy as np
from PIL import Image

import fbxread
from paths import REPO, asset
from scene import Scene

CASTLE = "Assets/Resources/PawnRushCarriageYard/"


class Model:
    def __init__(self, f):
        self.o = o = fbxread.load(asset(CASTLE + f))[0]
        self.P = o["P"] / 100.0
        self.S = Scene()
        self.S.add(self.P, o["cp"][o["tri"]], self.S.mat())
        self.tx = {}
        for m in o["mats"]:
            n = CASTLE + m + "_N.png"
            self.tx[m] = (
                np.asarray(Image.open(asset(CASTLE + m + ".png")).convert("RGB"), np.float32) / 255.0,
                np.asarray(Image.open(asset(n)).convert("RGB"), np.float32) / 255.0 if os.path.exists(os.path.join(REPO, n)) else None,
            )

    def look(self, O, D):
        """rays (n,3) -> t (nan = miss), colour (srgb 0..1), shading normal"""
        o = self.o
        t, tri, u, v = self.S.cast(O, D)
        ok = t > 0
        w = 1 - u - v
        c = np.zeros((len(t), 3), np.float32)
        n = np.zeros((len(t), 3), np.float32)
        mat = np.full(len(t), -1)
        T = o["tri"][tri[ok]]
        W = np.stack([w, u, v], 1)[ok][:, :, None]
        uv = (o["UV"][T] * W).sum(1)
        nn = (o["N"][T] * W).sum(1)
        nn /= np.linalg.norm(nn, axis=1, keepdims=True)
        P = self.P[o["cp"][T]]
        e1, e2 = P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]
        U = o["UV"][T]
        d1, d2 = U[:, 1] - U[:, 0], U[:, 2] - U[:, 0]
        det = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]
        det = np.where(np.abs(det) < 1e-14, 1e-14, det)[:, None]
        tg = (e1 * d2[:, 1:2] - e2 * d1[:, 1:2]) / det
        bt = (e2 * d1[:, 0:1] - e1 * d2[:, 0:1]) / det
        tg -= nn * (tg * nn).sum(1, keepdims=True)
        tg /= np.maximum(np.linalg.norm(tg, axis=1, keepdims=True), 1e-9)
        b2 = np.cross(nn, tg)
        b2 *= np.sign((b2 * bt).sum(1, keepdims=True) + 1e-12)
        mi = o["mat"][tri[ok]]
        cc = np.zeros((ok.sum(), 3), np.float32)
        for i, m in enumerate(o["mats"]):
            q = mi == i
            if not q.any():
                continue
            a, nm = self.tx[m]
            h, ww = a.shape[:2]
            x = uv[q, 0] % 1 * ww - 0.5
            y = (1 - uv[q, 1] % 1) * h - 0.5
            cc[q] = bil(a, x, y)
            if nm is not None:
                h, ww = nm.shape[:2]
                k = bil(nm, uv[q, 0] % 1 * ww - 0.5, (1 - uv[q, 1] % 1) * h - 0.5) * 2 - 1
                z = np.sqrt(np.maximum(0.05, 1 - k[:, 0] ** 2 - k[:, 1] ** 2))
                nn[q] = tg[q] * k[:, 0:1] + b2[q] * k[:, 1:2] + nn[q] * z[:, None]
        nn /= np.linalg.norm(nn, axis=1, keepdims=True)
        c[ok] = cc
        n[ok] = nn
        mat[ok] = mi
        return np.where(ok, t, np.nan), c, n, mat


def bil(a, x, y):
    h, w = a.shape[:2]
    x0 = np.floor(x).astype(int)
    y0 = np.floor(y).astype(int)
    fx = (x - x0)[:, None]
    fy = (y - y0)[:, None]
    g = lambda i, j: a[j % h, i % w]
    return (g(x0, y0) * (1 - fx) + g(x0 + 1, y0) * fx) * (1 - fy) + (g(x0, y0 + 1) * (1 - fx) + g(x0 + 1, y0 + 1) * fx) * fy


def unroll(M, cx, cz, y0, y1, a0, a1, rm, px=0.0125, r=8.0):
    """columns: angle a0..a1 (deg, seen from outside left to right), rows: height y1 down to y0"""
    n = int(np.radians(abs(a1 - a0)) * rm / px)
    a = np.radians(np.linspace(a0, a1, n))
    y = np.arange(y1, y0, -px)
    A, Y = np.meshgrid(a, y)
    d = np.stack([np.cos(A), 0 * A, np.sin(A)], -1).reshape(-1, 3)
    O = np.stack([np.full(A.size, cx), Y.ravel(), np.full(A.size, cz)], 1) + d * r
    t, c, nn, m = M.look(O, -d)
    tang = np.stack([-np.sin(A), 0 * A, np.cos(A)], -1).reshape(-1, 3) * np.sign(a1 - a0)
    nl = np.stack([(nn * tang).sum(1), nn[:, 1], (nn * d).sum(1)], 1)
    sh = A.shape
    return (r - t).reshape(sh), c.reshape(*sh, 3), nl.reshape(*sh, 3), m.reshape(sh), y


def shade(nl):
    return np.clip(0.25 + 0.75 * (nl @ (np.array([-0.45, 0.6, 0.66]) / np.linalg.norm([-0.45, 0.6, 0.66]))), 0, 1)
