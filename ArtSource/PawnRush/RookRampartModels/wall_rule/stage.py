"""A 40 m stretch of the rooks' rampart (Early 1-5) in the game's own numbers, dressed. Game frame: x east, y up, z north."""

import math

import numpy as np
from PIL import Image

import props
import stonework as sw
from paths import asset
from paths import out as outfile
from scene import Scene
from sky import sky
from stonework import P as RULE
from stonework import Work, flat, h01, lay

s2l = lambda c: np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
F = np.array([1.0, 1.0, -1.0])
FACE1, W1, SILL, MER, PAR = 16.5, 6.0, 1.1, 2.4, 1.5  # RookRampartBuilder: the outer wall's face, its walk, sill, tooth and parapet
GRASS, SOIL, BLADES = (
    "Assets/Art/Tutorial/Textures/TU_Grass_BaseColor.png",
    "Assets/Art/PawnRushCarriageYard/Textures/RCY_Soil_Albedo.png",
    "Assets/Art/Tutorial/Textures/TU_GrassBlades_BaseColor.png",
)


def rot(axis, deg):
    a = math.radians(deg)
    c, s = math.cos(a), math.sin(a)
    return np.array({"x": [[1, 0, 0], [0, c, -s], [0, s, c]], "y": [[c, 0, s], [0, 1, 0], [-s, 0, c]], "z": [[c, -s, 0], [s, c, 0], [0, 0, 1]]}[axis])


class Stage:
    def __init__(self, base=(0.66, 0.585, 0.475), rule=None, seed=11):
        self.S = Scene()
        self.base = np.array(base)
        self.seed = seed
        self.rule = dict(RULE, **(rule or {}))
        self.W = Work()
        self.mats = {}
        self.wk = self.rule.get("wonk", 1.0)
        self.stone = self.S.mat(
            rough=0.82, spec=0.45, tex=self.S.tex(outfile("atlas_col.png")), ntex=self.S.tex(outfile("atlas_nor.png"), False), plainb=0.7
        )
        self.plain = self.S.mat(rough=0.9, spec=0.25, plainb=0.7)

    # ---------------------------------------------------------------- stone
    def run(self, p, q, y0, y1, seed, beds=None, keep=None, mortar=True):
        place, L, d, n = flat(p, q)
        for it in lay(L, y0, y1, seed, self.rule, beds):
            if keep is None or keep(it["q"]):
                self.W.stone(it["q"], it["key"], place, self.base, self.rule)
        if mortar:
            c = np.array([(0, y0), (L, y0), (L, y1), (0, y1)], float)
            P, N = place(c[:, 0], c[:, 1], np.full(4, -0.17))
            self.S.add(P * F, [(0, 1, 2), (0, 2, 3)], self.plain, color=self.base * 0.28, N=N * F)
        return place, L, d, n

    def battlement(self, p, q, walk, first, seed, over=0.17, skip=(), sill=SILL, mer=MER, ml=2.4, pitch=4.0, depth=PAR):
        """one row of long sill stones that stand out a little, fat teeth on it, each its own size and lean"""
        place, L, d, n = flat(p, q)
        ax = np.array([[d[0], 0, d[1]], [0, 1, 0], [n[0], 0, n[1]]])
        at = lambda s, o, y: (p[0] + d[0] * s + n[0] * o, y, p[1] + d[1] * s + n[1] * o)
        s, k = 0.0, 0
        while s < L - 0.05:
            w = 2.1 + 2.6 * h01(seed, 1, k)
            w = L - s if L - s - w < 1.2 else w
            self.W.block(
                at(s + w / 2, -(depth - over) / 2 + over / 2, walk + sill / 2 + 0.01 * (h01(seed, 2, k) - 0.5)),
                ax,
                (w - 0.02, sill, depth + over),
                (seed, 100 + k),
                self.base,
                r=0.20,
                wonk=0.045 * self.wk,
                fat=0.03,
            )
            s += w
            k += 1
        core = [
            at(a, -o, y)
            for y in (walk, walk + sill - 0.1)
            for a, o in ((0.05, 0.06), (L - 0.05, 0.06), (L - 0.05, depth - 0.06), (0.05, depth - 0.06))
        ]
        self.S.add(
            np.array(core) * F,
            [(0, 1, 5), (0, 5, 4), (2, 3, 7), (2, 7, 6), (4, 5, 6), (4, 6, 7), (1, 2, 6), (1, 6, 5), (3, 0, 4), (3, 4, 7)],
            self.plain,
            color=self.base * 0.28,
        )
        s, k = first, 0
        while s <= L - ml * 0.5 + 0.01:
            if k not in skip and s >= -ml * 0.5:
                a = (h01(seed, 3, k) - 0.5) * 5.0 * self.wk
                dw, dh = (h01(seed, 4, k) - 0.5) * 0.34 * self.wk, (h01(seed, 5, k) - 0.5) * 0.30 * self.wk
                R = (
                    np.array(
                        [
                            [math.cos(math.radians(a)), math.sin(math.radians(a)), 0],
                            [-math.sin(math.radians(a)), math.cos(math.radians(a)), 0],
                            [0, 0, 1],
                        ]
                    )
                    @ ax
                )
                self.W.block(
                    at(s, -depth / 2 + 0.04 * h01(seed, 6, k), walk + sill + (mer - sill + dh) / 2 - 0.03),
                    R,
                    (ml + dw, mer - sill + dh, depth - 0.06),
                    (seed, 200 + k),
                    self.base,
                    r=0.26,
                    wonk=0.10 * self.wk,
                    fat=0.05,
                )
            s += pitch
            k += 1

    def tower(self, cx, cz, r, y0, top, seed, crown=0.55, teeth=10, th=1.2, taper=0.42):
        cs = top - 2.0

        def fl(y):
            y = np.asarray(y, float)
            t = np.clip((y - cs + 0.75) / 0.75, 0, 1)
            f = np.clip((y - y0 - 1.0) / max(cs - 0.75 - y0 - 1.0, 0.1), 0, 1)
            return (crown + taper) * t - taper * f

        def place(s, y, o):
            a = s / r
            rr = r + o + fl(y)
            g = (fl(np.asarray(y) + 0.02) - fl(np.asarray(y) - 0.02)) / 0.04
            g = np.clip(g, -1.2, 1.2)
            q = 1 / np.sqrt(1 + g * g)
            return np.stack([cx + np.sin(a) * rr, y, cz + np.cos(a) * rr], 1), np.stack([np.sin(a) * q, -g * q, np.cos(a) * q], 1)

        L = 2 * math.pi * r
        body = sw.courses(y0, cs - 0.75, seed, self.rule)
        beds = body + [cs, top]
        for it in lay(L, y0, top, seed, dict(self.rule, wander=0.05, split=0.0), beds, loop=True):
            self.W.stone(it["q"], it["key"], place, self.base, self.rule)
        n = 48
        a = np.arange(n) * 2 * math.pi / n
        ys = [y0, cs - 0.75, cs, top]
        P = np.concatenate(
            [np.stack([cx + np.sin(a) * (r - 0.17 + float(fl(y))), np.full(n, y), cz + np.cos(a) * (r - 0.17 + float(fl(y)))], 1) for y in ys]
        )
        T = [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n) for i in range(3) for j in range(n)] + [
            (i * n + j, (i + 1) * n + (j + 1) % n, (i + 1) * n + j) for i in range(3) for j in range(n)
        ]
        self.S.add(P * F, T, self.plain, color=self.base * 0.28)
        P = np.vstack(
            [[cx, top - 0.02, cz], np.stack([cx + np.sin(a) * (r + crown - 0.1), np.full(n, top - 0.02), cz + np.cos(a) * (r + crown - 0.1)], 1)]
        )
        self.S.add(P * F, [(0, 1 + j, 1 + (j + 1) % n) for j in range(n)], self.plain, color=self.base * 0.8)
        rr = r + crown - 0.5
        w = 2 * (r + crown) * math.sin(math.pi / teeth) * 0.60
        for k in range(teeth):
            a = 2 * math.pi * (k + 0.5) / teeth
            ax = np.array([[math.cos(a), 0, -math.sin(a)], [0, 1, 0], [math.sin(a), 0, math.cos(a)]])
            t = (h01(seed, 3, k) - 0.5) * 5.0 * self.wk
            c, s = math.cos(math.radians(t)), math.sin(math.radians(t))
            R = np.array([[c, s, 0], [-s, c, 0], [0, 0, 1]]) @ ax
            hh = th + (h01(seed, 5, k) - 0.5) * 0.28 * self.wk
            self.W.block(
                (cx + math.sin(a) * rr, top + hh / 2 - 0.04, cz + math.cos(a) * rr),
                R,
                (w * (1 + (h01(seed, 4, k) - 0.5) * 0.14), hh, 1.05),
                (seed, 200 + k),
                self.base,
                r=0.21,
                wonk=0.08 * self.wk,
                fat=0.045,
            )

    # ---------------------------------------------------------------- everything else
    def tmat(self, f, **k):
        key = (f, tuple(k.items()))
        if key not in self.mats:
            self.mats[key] = self.S.mat(tex=self.S.tex(f, cut=True) if f else -1, **k)
        return self.mats[key]

    def piece(self, name, at, height, yaw=0.0, R=None, tint=(1, 1, 1), arms=None, rough=0.55, spec=0.6):
        """a chess piece of the game, `height` m tall; arms = ((forward, up), (forward, up)) degrees for its right and left arm"""
        parts, size = props.load(name)
        M = (R if R is not None else np.eye(3)) @ rot("y", yaw)
        s = height / size[1]
        H = size[1]
        sx, sy, y0, y1 = {"rook": (0.148, 0.449, 0.37, 0.53), "pawn": (0.10, 0.508, 0.42, 0.60)}[name]
        for (P, N, UV, f, m), shell in zip(parts, props._s[name]):
            P = P.copy()
            N = N.copy()
            if arms:
                for q in np.unique(shell):  # an arm = its glove, cuff and sleeve, each a shell of its own
                    k = shell == q
                    v = P[k].reshape(-1, 3) / H
                    side = np.sign(v[:, 0].mean())
                    if np.abs(v[:, 0]).min() < sx - 0.012 or v[:, 1].min() < y0 or v[:, 1].max() > y1:
                        continue
                    fw, up = arms[0 if side < 0 else 1]
                    T = rot("y", -side * fw) @ rot("z", side * up)
                    o = np.array([side * sx * H, sy * H, 0])
                    P[k] = (P[k] - o) @ T.T + o
                    N[k] = N[k] @ T.T
            self.S.add(
                (P.reshape(-1, 3) * s) @ M.T + np.array(at) * F,
                np.arange(len(P) * 3).reshape(-1, 3),
                self.tmat(f, rough=rough, spec=spec),
                N=(N.reshape(-1, 3) @ M.T).reshape(-1, 3, 3),
                UV=UV,
                color=np.asarray(tint),
            )

    def prop(self, name, at, scale=1.0, yaw=0.0, R=None, tint=(1, 1, 1), only=None, rough=0.75, spec=0.5):
        """at: game position of its foot; faces south (to the viewer) at yaw 0; R: turn in the picture's frame, about the foot"""
        parts, size = props.load(name)
        M = (R if R is not None else np.eye(3)) @ rot("y", yaw)
        s = np.broadcast_to(np.asarray(scale, float), 3)
        for P, N, UV, f, m in parts:
            leaf = "Leaves" in m
            self.S.add(
                (P.reshape(-1, 3) * s) @ M.T + np.array(at) * F,
                np.arange(len(P) * 3).reshape(-1, 3),
                self.tmat(f, rough=0.35 if "iron" in m else rough, spec=spec),
                N=None if N is None else (N.reshape(-1, 3) / s @ M.T).reshape(-1, 3, 3),
                UV=UV,
                color=(0.62, 0.62, 0.66) if "iron" in m else np.asarray(tint) * (1.25 if leaf else 1.0),
            )

    def rod(self, a, b, r, color, n=10, mat=None):
        a, b = np.array(a, float) * F, np.array(b, float) * F
        d = b - a
        d /= np.linalg.norm(d)
        u = np.cross(d, [0, 1, 0] if abs(d[1]) < 0.9 else [1, 0, 0])
        u /= np.linalg.norm(u)
        v = np.cross(d, u)
        t = np.arange(n) * 2 * math.pi / n
        nn = np.cos(t)[:, None] * u + np.sin(t)[:, None] * v
        P = np.vstack([a + nn * r, b + nn * r, a, b])
        N = np.vstack([nn, nn, -d, d])
        T = [(j, (j + 1) % n, n + (j + 1) % n) for j in range(n)] + [(j, n + (j + 1) % n, n + j) for j in range(n)]
        self.S.add(P, T, mat or self.plain, N=N, color=color)
        self.S.add(
            P, [(2 * n, j, (j + 1) % n) for j in range(n)] + [(2 * n + 1, n + j, n + (j + 1) % n) for j in range(n)], mat or self.plain, color=color
        )

    def ground(self, x0, x1, z0, z1, height, mud, px=0.03, step=0.3):
        """grass that wears to earth where mud(x, z) says so; one baked picture"""
        g = np.asarray(Image.open(asset(GRASS)).convert("RGB"), np.float32) / 255
        e = np.asarray(Image.open(asset(SOIL)).convert("RGB"), np.float32) / 255
        w, h = int((x1 - x0) / px), int((z1 - z0) / px)
        X, Z = np.meshgrid(x0 + (np.arange(w) + 0.5) * px, z1 - (np.arange(h) + 0.5) * px)
        G = s2l(g[(Z / 6.0 * 2048).astype(int) % 2048, (X / 6.0 * 2048).astype(int) % 2048])
        E = s2l(e[(Z / 4.0 * 1024).astype(int) % 1024, (X / 4.0 * 1024).astype(int) % 1024])
        G = G * np.array([1.95, 1.27, 2.3])
        E = E / E.reshape(-1, 3).mean(0) * np.array([0.42, 0.285, 0.165])
        lum = G.mean(-1)
        m = mud(X, Z) + (lum / lum.mean() - 1) * 0.5
        m = np.clip((m - 0.5) / 0.22 + 0.5, 0, 1)[..., None]
        C = G * (1 - m) + E * m
        im = (np.where(C <= 0.0031308, C * 12.92, 1.055 * np.maximum(C, 1e-9) ** (1 / 2.4) - 0.055) * 255).clip(0, 255).astype(np.uint8)
        nx, nz = int((x1 - x0) / step) + 1, int((z1 - z0) / step) + 1
        X, Z = np.meshgrid(np.linspace(x0, x1, nx), np.linspace(z0, z1, nz))
        Y = height(X, Z)
        e2 = 0.05
        N = np.stack([-(height(X + e2, Z) - height(X - e2, Z)) / (2 * e2), np.ones_like(X), -(height(X, Z + e2) - height(X, Z - e2)) / (2 * e2)], -1)
        N /= np.linalg.norm(N, axis=-1, keepdims=True)
        a = (np.arange(nz - 1)[:, None] * nx + np.arange(nx - 1)).ravel()
        T = np.concatenate([np.stack([a, a + 1, a + nx + 1], 1), np.stack([a, a + nx + 1, a + nx], 1)])
        self.S.add(
            np.stack([X, Y, Z], -1).reshape(-1, 3) * F,
            T,
            self.S.mat(rough=0.95, spec=0.15, tex=self.S.tex(im), plainb=0.8),
            N=N.reshape(-1, 3) * F,
            UV=np.stack([(X - x0) / (x1 - x0), (Z - z0) / (z1 - z0)], -1).reshape(-1, 2),
        )

    def tufts(self, pts, size=(0.5, 0.42), seed=1, f=None):
        rng = np.random.default_rng(seed)
        pts = np.asarray(pts, float)
        n = len(pts)
        a0 = rng.uniform(0, math.pi, n)
        P, UV = [], []
        for q in range(2):  # two crossed cards
            a = a0 + 1.4 * q
            w = size[0] * rng.uniform(0.7, 1.3, n) / 2
            h = size[1] * rng.uniform(0.6, 1.35, n)
            d = np.stack([np.cos(a) * w, 0 * a, np.sin(a) * w], 1)
            up = np.stack([rng.normal(0, 0.06, n), h, rng.normal(0, 0.06, n)], 1)
            b = pts - [0, 0.02, 0]
            P.append(np.stack([b - d, b + d, b + d + up, b - d + up], 1))
            UV.append(np.broadcast_to(np.array([[0, 0.01], [1, 0.01], [1, 0.99], [0, 0.99]]), (n, 4, 2)))
        P = np.concatenate(P)
        UV = np.concatenate(UV)
        T = (np.arange(len(P))[:, None, None] * 4 + np.array([[0, 1, 2], [0, 2, 3]])).reshape(-1, 3)
        N = np.zeros((len(P) * 4, 3))
        N[:, 1] = 1
        self.S.add(P.reshape(-1, 3) * F, T, self.tmat(f or asset(BLADES), rough=0.8, spec=0.2), N=N, UV=UV.reshape(-1, 2), color=(1.75, 1.35, 1.6))

    def finish(self):
        P, T, N, UV, C = self.W.mesh()
        self.stone_tris = len(T)
        self.S.add(P * F, T, self.stone, N=N * F, UV=UV, C=C * 2.0)
        return self

    def shoot(self, out, eye, look, fov, size=(1280, 720), spp=24, sun=(-0.62, 0.60, -0.52), **k):
        o = dict(
            bounce=2,
            passes=4,
            sunc=(5.2, 4.95, 4.5),
            gnd=(0.16, 0.20, 0.07),
            expo=0.78,
            sunr=0.012,
            sky=sky(),
            skygain=0.62,
            seegain=1.18,
            skyrot=0.0,
        )
        o.update(k)
        e, l = np.array(eye) * F, np.array(look) * F
        return self.S.render(out, tuple(e), tuple(l), fov, size, spp, sun=(sun[0], sun[1], -sun[2]), **o)


def ico(n):
    t = (1 + 5**0.5) / 2
    V = [
        (-1, t, 0),
        (1, t, 0),
        (-1, -t, 0),
        (1, -t, 0),
        (0, -1, t),
        (0, 1, t),
        (0, -1, -t),
        (0, 1, -t),
        (t, 0, -1),
        (t, 0, 1),
        (-t, 0, -1),
        (-t, 0, 1),
    ]
    T = [
        (0, 11, 5),
        (0, 5, 1),
        (0, 1, 7),
        (0, 7, 10),
        (0, 10, 11),
        (1, 5, 9),
        (5, 11, 4),
        (11, 10, 2),
        (10, 7, 6),
        (7, 1, 8),
        (3, 9, 4),
        (3, 4, 2),
        (3, 2, 6),
        (3, 6, 8),
        (3, 8, 9),
        (4, 9, 5),
        (2, 4, 11),
        (6, 2, 10),
        (8, 6, 7),
        (9, 8, 1),
    ]
    V = [np.array(v) / np.linalg.norm(v) for v in V]
    for _ in range(n - 1):
        c = {}
        T2 = []

        def mid(a, b):
            k = (min(a, b), max(a, b))
            if k not in c:
                m = V[a] + V[b]
                V.append(m / np.linalg.norm(m))
                c[k] = len(V) - 1
            return c[k]

        for a, b, d in T:
            x, y, z = mid(a, b), mid(b, d), mid(d, a)
            T2 += [(a, x, z), (b, y, x), (d, z, y), (x, y, z)]
        T = T2
    return np.array(V), np.array(T)
