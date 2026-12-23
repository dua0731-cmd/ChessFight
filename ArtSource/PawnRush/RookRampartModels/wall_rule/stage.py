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
GRASS, EARTH, BLADES = (
    "Assets/Art/Tutorial/Textures/TU_Grass_BaseColor.png",
    "Assets/Art/PawnRushMap/Textures/KS_AisleSand_Albedo.png",
    "Assets/Art/Tutorial/Textures/TU_GrassBlades_BaseColor.png",
)
SAND = "Assets/Resources/FlagDrillYard/Z3/FDY_Z3_Sand_"
MORTAR_TONE = np.array([0.46, 0.44, 0.43])


def rot(axis, deg):
    a = math.radians(deg)
    c, s = math.cos(a), math.sin(a)
    return np.array({"x": [[1, 0, 0], [0, c, -s], [0, s, c]], "y": [[c, 0, s], [0, 1, 0], [-s, 0, c]], "z": [[c, -s, 0], [s, c, 0], [0, 0, 1]]}[axis])


class Stage:
    def __init__(self, base=(0.92, 0.69, 0.475), rule=None, seed=11, age=None):
        self.S = Scene()
        self.base = np.array(base)
        self.seed = seed
        self.rule = dict(RULE, **(rule or {}))
        self.W = Work(age)
        self.mats = {}
        self.wk = self.rule["wonk"]
        t = lambda f, srgb=True: self.S.tex(outfile(f), srgb)
        self.stone = self.S.mat(rough=0.80, spec=0.5, tex=t("lib_col.png"), ntex=t("lib_nor.png", False), plainb=0.7)
        self.loose = self.S.mat(rough=0.80, spec=0.5, tex=t("lib_col.png"), ntex=t("lib_grain.png", False), plainb=0.7)
        self.plain = self.S.mat(rough=0.9, spec=0.25, plainb=0.7)
        a = np.asarray(Image.open(asset(SAND + "Albedo.png")).convert("RGB").resize((64, 64)), np.float32) / 255
        self.sand = s2l(a).reshape(-1, 3).mean(0)
        self.mortar = self.S.mat(
            rough=0.95,
            spec=0.2,
            tex=self.S.tex(asset(SAND + "Albedo.png")),
            ntex=self.S.tex(asset(SAND + "Normal.png"), False),
            nscale=1.6,
            plainb=0.7,
        )

    # ---------------------------------------------------------------- stone
    def fill(self, place, L, y0, y1, seed, step=0.25):
        """the joints' filling: a sheet of gritty mortar a little behind the stones' faces, not quite even"""
        nx, ny = max(2, int(L / step) + 1), max(2, int((y1 - y0) / step) + 1)
        U, V = np.meshgrid(np.linspace(0, L, nx), np.linspace(y0, y1, ny))
        d = sw.MORTAR + 0.012 * np.sin(U * 2.3 + seed) * np.sin(V * 3.1 + seed * 2) + 0.008 * np.sin(U * 7.1) * np.sin(V * 6.3)
        P, N = place(U.ravel(), V.ravel(), d.ravel())
        a = (np.arange(ny - 1)[:, None] * nx + np.arange(nx - 1)).ravel()
        T = np.concatenate([np.stack([a, a + 1, a + nx + 1], 1), np.stack([a, a + nx + 1, a + nx], 1)])
        C = np.broadcast_to(self.base * MORTAR_TONE, P.shape).copy()
        if self.W.age is not None:
            C = C * self.W.age(P, N)
        self.S.add(P * F, T, self.mortar, N=N * F, UV=np.stack([U.ravel() / 1.6, V.ravel() / 1.6], 1), C=C / self.sand)

    def run(self, p, q, y0, y1, seed, beds=None, lod=2, mortar=True, foot=0.0):
        """a straight wall; foot: how far the lowest course stands out"""
        place, L, d, n = flat(p, q)
        for it in lay(L, y0, y1, seed, self.rule, beds):
            self.W.stone(it["q"], it["key"], place, self.base, self.rule, lod, lift=foot if it["k"] == 0 else 0.0)
        if mortar:
            self.fill(place, L, y0, y1, seed, 0.25 if lod else 2.0)
        return place, L, d, n

    def row(self, at, ax, L, y, h, z0, z1, seed, wl=(0.9, 1.7), r=0.05, wonk=0.016, faces="+x-x+y-y+z", gap=0.016, var=1.0, tilt=0.0, cuts=3):
        """loose stones side by side along a line: from y up to y + h, from z0 (inside) to z1 (outside) of the wall's face"""
        s, k = 0.0, 0
        while s < L - 0.02:
            w = wl[0] + (wl[1] - wl[0]) * h01(seed, 1, k)
            if L - s - w < wl[0] * 0.75:
                w = L - s if L - s < wl[1] * 1.15 else (L - s) / 2
            a = math.radians((h01(seed, 7, k) - 0.5) * 2 * tilt)
            R = np.array([[math.cos(a), math.sin(a), 0], [-math.sin(a), math.cos(a), 0], [0, 0, 1]]) @ ax
            self.W.block(
                at(s + w / 2, (z0 + z1) / 2 + (h01(seed, 2, k) - 0.5) * wonk, y + h / 2),
                R,
                (w - 2 * gap, h - gap, z1 - z0),
                (seed, 100 + k),
                self.base,
                r=r,
                wonk=wonk,
                faces=faces,
                var=var,
                cuts=cuts,
            )
            s += w
            k += 1

    def tooth(self, c, ax, ml, h, depth, key, lean=1.0):
        """a merlon: two courses and a capstone that stands out all round; c = middle of its foot"""
        wk = self.wk
        a = (h01(*key, 3) - 0.5) * 3.6 * wk * lean
        ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
        R = np.array([[ca, sa, 0], [-sa, ca, 0], [0, 0, 1]]) @ np.asarray(ax, float)
        at = lambda x, y, z=0.0: np.asarray(c, float) + x * R[0] + y * R[1] + z * R[2]
        cap = 0.25 + 0.05 * (h01(*key, 5) - 0.5) * wk
        body = h - cap
        h1 = body * (0.52 + 0.10 * (h01(*key, 4) - 0.5) * wk)
        kw = dict(r=0.05, wonk=0.018 + 0.016 * wk, faces="+x-x+y-y+z-z", cuts=4)
        y = 0.0
        for row, hh in enumerate((h1, body - h1)):
            two = h01(*key, 10 + row) < (0.80 if row == 0 else 0.55)
            m = ml * (0.5 + (0.26 * (h01(*key, 12 + row) - 0.5) + (0.07 if row else -0.07)))
            for i, (x0, x1) in enumerate(((0, m), (m, ml)) if two else ((0, ml),)):
                o = (h01(*key, 14 + row, i) - 0.5) * 0.06 * wk
                self.W.block(
                    at((x0 + x1) / 2 - ml / 2, y + hh / 2, o), R, (x1 - x0 - 0.03, hh - 0.022, depth), (*key, 20 + 2 * row + i), self.base, **kw
                )
            y += hh
        t = math.radians((h01(*key, 6) - 0.5) * 3.0 * wk)
        C = np.array([[math.cos(t), math.sin(t), 0], [-math.sin(t), math.cos(t), 0], [0, 0, 1]]) @ R
        o = (h01(*key, 8) - 0.5) * 0.07 * wk
        self.W.block(
            at(o, y + cap / 2 + abs(math.sin(t)) * ml * 0.2),
            C,
            (ml + 0.15, cap, depth + 0.15),
            (*key, 30),
            self.base * 1.05,
            **dict(kw, r=0.075, var=0.6)
        )

    def battlement(self, p, q, walk, first, seed, skip=(), sill=SILL, mer=MER, ml=2.4, pitch=4.0, depth=PAR, over=0.15, back=False):
        """a string course that stands out, a course of parapet, its coping, and the teeth: each its own stones, size and lean"""
        place, L, d, n = flat(p, q)
        ax = np.array([[d[0], 0, d[1]], [0, 1, 0], [n[0], 0, n[1]]])
        at = lambda s, o, y: (p[0] + d[0] * s + n[0] * o, y, p[1] + d[1] * s + n[1] * o)
        wk = self.wk
        self.row(at, ax, L, walk - 0.17, 0.30, -0.35, over, seed + 1, (0.85, 1.9), 0.055, 0.012 + 0.012 * wk, tilt=0.5 * wk, var=0.8)
        top = 0.20
        self.row(
            at,
            ax,
            L,
            walk + 0.13,
            sill - 0.13 - top,
            -depth,
            0.0,
            seed + 2,
            (0.7, 1.75),
            0.055,
            0.012 + 0.014 * wk,
            tilt=0.5 * wk,
            faces="+x-x+y-y+z-z",
        )
        self.row(
            at,
            ax,
            L,
            walk + sill - top,
            top,
            -depth - 0.03,
            0.055,
            seed + 3,
            (0.8, 1.7),
            0.045,
            0.008 + 0.010 * wk,
            tilt=0.4 * wk,
            faces="+x-x+y-y+z-z",
            var=0.7,
        )
        core = [
            at(a, -o, y)
            for y in (walk - 0.1, walk + sill - 0.06)
            for a, o in ((0.05, 0.07), (L - 0.05, 0.07), (L - 0.05, depth - 0.07), (0.05, depth - 0.07))
        ]
        self.S.add(
            np.array(core) * F,
            [(0, 1, 5), (0, 5, 4), (2, 3, 7), (2, 7, 6), (4, 5, 6), (4, 6, 7), (1, 2, 6), (1, 6, 5), (3, 0, 4), (3, 4, 7)],
            self.plain,
            color=self.base * 0.30,
        )
        s, k = first, 0
        while s <= L - ml * 0.5 + 0.01:
            if k not in skip and s >= -ml * 0.5:
                self.tooth(
                    at(s, -depth / 2 + 0.04 * (h01(seed, 6, k) - 0.5) * wk, walk + sill - 0.01), ax, ml, mer - sill, depth - 0.10, (seed, 200 + k)
                )
            s += pitch
            k += 1

    def tower(self, cx, cz, r, y0, top, seed, crown=0.55, teeth=10, th=1.2, taper=0.30, lod=2, corbels=None, crownh=1.9):
        """a round tower: a foot that spreads, a shaft that narrows, corbels, and a crown that stands out on them with its own teeth"""
        cs = top - crownh  # where the crown begins

        def fl(y):
            y = np.asarray(y, float)
            f = np.clip((y - y0 - 1.0) / max(cs - y0 - 1.0, 0.1), 0, 1)
            return -taper * f + 0.22 * np.clip(1 - (y - y0) / 1.5, 0, 1) ** 1.5

        def ring(off):
            def place(s, y, o):
                y = np.asarray(y, float)
                a = np.asarray(s) / r
                rr = r + o + off(y)
                g = np.clip((off(y + 0.02) - off(y - 0.02)) / 0.04, -1.2, 1.2)
                q = 1 / np.sqrt(1 + g * g)
                return np.stack([cx + np.sin(a) * rr, y, cz + np.cos(a) * rr], 1), np.stack([np.sin(a) * q, -g * q, np.cos(a) * q], 1)

            return place

        L = 2 * math.pi * r
        kw = dict(self.rule, wander=min(0.05, self.rule["wander"]))
        out = lambda y: np.full_like(np.asarray(y, float), crown)
        for place, a, b, sd in ((ring(fl), y0, cs + 0.02, seed), (ring(out), cs, top, seed + 50)):
            for it in lay(L, a, b, sd, kw, sw.courses(a, b, sd, dict(kw, big=0.95, small=0.95)) if sd != seed else None, loop=True):
                self.W.stone(it["q"], it["key"], place, self.base, self.rule, lod)
            self.fill(place, L, a, b, sd, 0.5)
        n = 64
        a = np.arange(n) * 2 * math.pi / n
        disc = lambda y, rr: np.vstack([[cx, y, cz], np.stack([cx + np.sin(a) * rr, np.full(n, y), cz + np.cos(a) * rr], 1)])
        self.S.add(disc(cs + 0.01, r + crown - 0.08) * F, [(0, 1 + (j + 1) % n, 1 + j) for j in range(n)], self.plain, color=self.base * 0.55)
        self.S.add(disc(top - 0.02, r + crown - 0.1) * F, [(0, 1 + j, 1 + (j + 1) % n) for j in range(n)], self.plain, color=self.base * 0.8)

        def frame(t):
            return np.array([[math.cos(t), 0, -math.sin(t)], [0, 1, 0], [math.sin(t), 0, math.cos(t)]])

        m = corbels or int(L / 1.15)
        for k in range(m):  # corbels: two stones stepping out under the crown
            t = 2 * math.pi * (k + 0.5 + 0.10 * (h01(seed, 61, k) - 0.5) * self.wk) / m
            ax = frame(t)
            for i, (h, o) in enumerate(((0.34, crown), (0.32, crown * 0.52))):
                y = cs - (0.17 if i == 0 else 0.34 + 0.16)
                rr = r - taper + (o + taper - 0.30) / 2 + 0.03
                self.W.block(
                    (cx + math.sin(t) * rr, y, cz + math.cos(t) * rr),
                    ax,
                    (0.46 - 0.05 * i, h - 0.015, o + taper + 0.30),
                    (seed, 400 + 2 * k + i),
                    self.base,
                    r=0.05,
                    wonk=0.012 + 0.012 * self.wk,
                    faces="+x-x-y+z",
                    var=0.6,
                    cuts=2,
                )
        rr = r + crown
        m = max(8, int(2 * math.pi * rr / 1.35))
        w = 2 * rr * math.sin(math.pi / m)
        for k in range(m):  # the crown's coping
            t = 2 * math.pi * (k + 0.5) / m
            self.W.block(
                (cx + math.sin(t) * (rr - 0.62), top + 0.08, cz + math.cos(t) * (rr - 0.62)),
                frame(t),
                (w - 0.03, 0.22, 1.45),
                (seed, 600 + k),
                self.base,
                r=0.05,
                wonk=0.008 + 0.010 * self.wk,
                faces="+x-x+y-y+z-z",
                var=0.7,
                cuts=2,
            )
        w = 2 * rr * math.sin(math.pi / teeth) * 0.60
        for k in range(teeth):
            t = 2 * math.pi * (k + 0.5) / teeth
            self.tooth((cx + math.sin(t) * (rr - 0.62), top + 0.18, cz + math.cos(t) * (rr - 0.62)), frame(t), w, th, 1.15, (seed, 200 + k))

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
            leaf, own = "Leaves" in m, None if f is None or isinstance(f, str) else f
            self.S.add(
                (P.reshape(-1, 3) * s) @ M.T + np.array(at) * F,
                np.arange(len(P) * 3).reshape(-1, 3),
                self.tmat(
                    None if own else f, rough=0.35 if "iron" in m else 0.4 if m == "Gold" else rough, spec=spec, metal=0.7 if m == "Gold" else 0.0
                ),
                N=None if N is None else (N.reshape(-1, 3) / s @ M.T).reshape(-1, 3, 3),
                UV=UV,
                color=own or ((0.62, 0.62, 0.66) if "iron" in m else np.asarray(tint) * (1.25 if leaf else 1.0)),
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
        """grass that wears to trodden earth where mud(x, z) says so; one baked picture"""
        g = np.asarray(Image.open(asset(GRASS)).convert("RGB"), np.float32) / 255
        e = np.asarray(Image.open(asset(EARTH)).convert("RGB"), np.float32) / 255
        gs, es = g.shape[0], e.shape[0]
        w, h = int((x1 - x0) / px), int((z1 - z0) / px)
        X, Z = np.meshgrid(x0 + (np.arange(w) + 0.5) * px, z1 - (np.arange(h) + 0.5) * px)
        G = s2l(g[(Z / 6.0 * gs).astype(int) % gs, (X / 6.0 * gs).astype(int) % gs])
        E = s2l(e[(Z / 3.6 * es).astype(int) % es, (X / 3.6 * es).astype(int) % es])
        broad = 0.5 + 0.25 * np.sin(X * 0.31 + 1.3 * np.sin(Z * 0.17)) + 0.25 * np.sin(Z * 0.43 + 1.1 * np.sin(X * 0.23 + 2))
        G = (
            G
            / G.reshape(-1, 3).mean(0)
            * (np.array([0.098, 0.158, 0.030]) * (1 - broad[..., None]) + np.array([0.160, 0.205, 0.046]) * broad[..., None])
        )
        E = E / E.reshape(-1, 3).mean(0)
        E = E**0.8 * np.array([0.375, 0.245, 0.135]) * (0.84 + 0.30 * broad[..., None])
        lum = G.mean(-1)
        m0 = mud(X, Z) + (lum / lum.mean() - 1) * 0.55
        m = np.clip((m0 - 0.5) / 0.16 + 0.5, 0, 1)[..., None]
        C = G * (1 - m) + E * m
        ring = np.exp(-(((m0 - 0.52) / 0.13) ** 2))[..., None]  # damp soil where the turf breaks off
        C = C * (1 - 0.30 * ring)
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
        self.S.add(P.reshape(-1, 3) * F, T, self.tmat(f or asset(BLADES), rough=0.8, spec=0.2), N=N, UV=UV.reshape(-1, 2), color=(1.62, 1.02, 1.30))

    def finish(self):
        for kind, mat in (("wall", self.stone), ("loose", self.loose)):
            m = self.W.mesh(kind)
            if m:
                P, N, UV, C, T = m
                self.S.add(P * F, T, mat, N=N * F, UV=UV, C=C * 2.0)  # the sheet holds half the relative colour
        self.stone_tris = self.W.tris()
        return self

    def shoot(self, out, eye, look, fov, size=(1280, 720), spp=24, sun=(-0.76, 0.58, -0.40), **k):
        o = dict(
            bounce=2,
            passes=4,
            sunc=(5.2, 4.95, 4.5),
            gnd=(0.16, 0.20, 0.07),
            expo=0.84,
            sunr=0.012,
            sky=sky(),
            skygain=0.62,
            seegain=1.10,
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
