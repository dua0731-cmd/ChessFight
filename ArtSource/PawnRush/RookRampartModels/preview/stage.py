"""A stage for look pictures drawn without Unity or Blender: the game's own models, ground and light. Game frame: x east, y up, z north, metres."""

import math

import numpy as np
import props
from paths import asset
from PIL import Image
from scene import Scene
from sky import morning, sky

s2l = lambda c: np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
F = np.array([1.0, 1.0, -1.0])  # the game's frame to the renderer's
GRASS, EARTH, BLADES = (
    "Assets/Art/Tutorial/Textures/TU_Grass_BaseColor.png",
    "Assets/Art/PawnRushMap/Textures/KS_AisleSand_Albedo.png",
    "Assets/Art/Tutorial/Textures/TU_GrassBlades_BaseColor.png",
)


def rot(axis, deg):
    a = math.radians(deg)
    c, s = math.cos(a), math.sin(a)
    return np.array({"x": [[1, 0, 0], [0, c, -s], [0, s, c]], "y": [[c, 0, s], [0, 1, 0], [-s, 0, c]], "z": [[c, -s, 0], [s, c, 0], [0, 0, 1]]}[axis])


class Stage:
    def __init__(self):
        self.S = Scene()
        self.mats = {}
        self.plain = self.S.mat(rough=0.9, spec=0.25, plainb=0.7)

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
                self.tmat(None if own else f, rough=0.35 if "iron" in m else 0.4 if m == "Gold" else rough, spec=spec, metal=0.7 if m == "Gold" else 0.0),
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
        self.S.add(P, [(2 * n, j, (j + 1) % n) for j in range(n)] + [(2 * n + 1, n + j, n + (j + 1) % n) for j in range(n)], mat or self.plain, color=color)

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
        G = G / G.reshape(-1, 3).mean(0) * (np.array([0.098, 0.158, 0.030]) * (1 - broad[..., None]) + np.array([0.160, 0.205, 0.046]) * broad[..., None])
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

    def shoot(self, out, eye, look, fov, size=(1280, 720), spp=24, sun=(-0.76, 0.58, -0.40), **k):
        """in a light made for looking at stone: a sun over the viewer's left shoulder"""
        o = dict(bounce=2, passes=4, sunc=(5.2, 4.95, 4.5), gnd=(0.16, 0.20, 0.07), expo=0.84, sunr=0.012, sky=sky(), skygain=0.62, seegain=1.10)
        o.update(k)
        e, l = np.array(eye) * F, np.array(look) * F
        return self.S.render(out, tuple(e), tuple(l), fov, size, spp, sun=(sun[0], sun[1], -sun[2]), **o)

    def ingame(self, out, eye, look, fov, size=(1280, 720), spp=24, fill=(0, 0, 0), way=(-0.55, 0.42, -0.72), **k):
        """in the round's own light (GameSky, GameGrade): its morning sun, which every course shares and which stands ahead of the runners, its
        sky, haze and grade; fill: a second light without shadows (a place's own, as the carriage yard's), from `way`"""
        k = dict(dict(sunc=tuple(math.pi * 1.65 * c for c in (1, 0.98, 0.96)), sky=morning(), skyrot=-0.25, skygain=0.72, seegain=1.25, expo=1.0), **k)
        f = dict(grade=True, fogd=-1400.0, fogc=(0.72**2.2, 0.8**2.2, 0.9**2.2), fill=(way[0], way[1], -way[2]), fillc=tuple(math.pi * c for c in fill))
        return self.shoot(out, eye, look, fov, size, spp, sun=(0.5, 0.6, 0.62), **k, **f)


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
