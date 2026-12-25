# R1178: rough masonry for the courts whose section is built of brick and rubble (the kitchen, the clock tower): groined
# vaults with stone ribs, strips of quoins, barred windows, an arcade with rooms behind it.
import math

import numpy as np

import court_kit as K
import upper_gate as U
from court_kit import Frame, Hole, facing, norm


def rib(q, path, ins, half, deep, mat, stones, back=.1, groove=.05):
    """A rib of single stones along a line of the ceiling: path its points (evenly run), ins the way into the room at each."""
    path, ins = np.asarray(path, float), norm(np.asarray(ins, float))
    run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))])
    if q.low:
        stones = max(4, stones // 2)
    def at(s):
        p = np.array([np.interp(s, run, path[:, k]) for k in range(3)])
        n = norm(np.array([np.interp(s, run, ins[:, k]) for k in range(3)]))
        e = .05
        t = norm(np.array([np.interp(min(run[-1], s + e), run, path[:, k]) - np.interp(max(0., s - e), run, path[:, k]) for k in range(3)]))
        return p, n, norm(np.cross(t, n))
    c = min(half, deep) * .22
    def ring(s, k):
        p, n, w = at(s)
        prof = [(-half, -back), (-half, deep - c), (-half + c, deep), (half - c, deep), (half, deep - c), (half, -back)]
        return np.array([p + w * a * (1 - k * .12) + n * (b if b < 0 else b - k * groove) for a, b in prof])
    step = run[-1] / stones
    for i in range(stones):
        s0, s1 = i * step, (i + 1) * step
        grow = 1 + (q.rng.random() - .5) * .16 * (0 if q.low else 1)
        rows = [ring(s0, 1.), ring(s0 + groove, 0.), ring(s1 - groove, 0.), ring(s1, 1.)] if not q.low else [ring(s0, 0.), ring(s1, 0.)]
        mid = at((s0 + s1) / 2)[0]
        rows = [mid + (r - mid) * (1., 1., 1.) * grow if False else r for r in rows]
        tint = q.rng.random()
        for a, b in zip(rows, rows[1:]):
            P = np.array([[a[k], b[k], b[k + 1], a[k + 1]] for k in range(5)])
            m = (a[1:].mean(0) + b[1:].mean(0)) / 2 - at(s0)[1] * deep * .6
            away = P.mean(axis=1) - m
            uv = np.array([[(k * .3, 0.), (k * .3, 1.), (k * .3 + .3, 1.), (k * .3 + .3, 0.)] for k in range(5)]) * (1., step) + (q.rng.random() * 3, s0)
            q.faces(P, mat, out=away, uv=uv, tint=tint)


class Groin:
    """A groined bay: two barrels that cross, x0..x1 by z0..z1, springing at y0, `rise` high."""

    def __init__(self, x0, x1, z0, z1, y0, rise):
        self.cx, self.cz, self.hx, self.hz, self.y0, self.rise = (x0 + x1) / 2, (z0 + z1) / 2, (x1 - x0) / 2, (z1 - z0) / 2, y0, rise

    def along(self, t):
        return self.y0 + self.rise * np.sqrt(np.maximum(0., 1 - np.asarray(t, float) ** 2))

    def webs(self, q, mat, n=14, lit=()):
        """The four webs, their courses running level."""
        if q.low:
            n = n // 2
        # evenly by angle, so that the steep feet are as smooth as the crown
        a = np.cos(np.linspace(math.pi, 0, n * 2 + 1))                 # -1 .. 1
        for side in (-1, 1):
            # the webs over the walls that run across (z0, z1): height by x
            xs = a
            y = self.along(xs)
            run = np.concatenate([[0], np.cumsum(np.hypot(np.diff(xs) * self.hx, np.diff(y)))])
            near = np.full(len(xs), side * 1.)
            far = side * np.abs(xs)
            G, UV = [], []
            for f in (0., .5, 1.):
                z = near + (far - near) * f
                G.append(np.stack([self.cx + xs * self.hx, y, self.cz + z * self.hz], -1))
                UV.append(np.stack([z * self.hz, run], -1))
            q.grid(np.array(G), mat, out=(0, -1, 0), N=self._normals(xs, y, 0), uv=np.array(UV), tint=.5)
            # and over the two others: height by z
            zs = a
            y = self.along(zs)
            run = np.concatenate([[0], np.cumsum(np.hypot(np.diff(zs) * self.hz, np.diff(y)))])
            G, UV = [], []
            for f in (0., .5, 1.):
                x = near + (far - near) * f
                G.append(np.stack([self.cx + x * self.hx, y, self.cz + zs * self.hz], -1))
                UV.append(np.stack([x * self.hx, run], -1))
            q.grid(np.array(G), mat, out=(0, -1, 0), N=self._normals(zs, y, 1), uv=np.array(UV), tint=.5)

    def _normals(self, t, y, axis):
        h = self.hx if axis == 0 else self.hz
        a = np.stack([-t / h, -np.sqrt(np.maximum(1e-6, 1 - t * t)) / self.rise], -1)
        a = norm(a)
        N = np.stack([a[:, 0], a[:, 1], np.zeros(len(t))], -1) if axis == 0 else np.stack([np.zeros(len(t)), a[:, 1], a[:, 0]], -1)
        return np.stack([N] * 3)

    def diagonal(self, way, n=25):
        a = np.linspace(math.pi, 0, n)
        t = np.cos(a)
        p = np.stack([self.cx + t * self.hx, self.along(t), self.cz + way * t * self.hz], -1)
        flat = norm(np.array([self.hx, 0, way * self.hz]))
        L = math.hypot(self.hx, self.hz)
        ins = np.stack([-t / L * flat[0], -np.sin(a) / self.rise, -t / L * flat[2]], -1)
        return p, ins

    def across(self, z, n=25):
        """The arch at one end, from side to side."""
        a = np.linspace(math.pi, 0, n)
        t = np.cos(a)
        return np.stack([self.cx + t * self.hx, self.along(t), np.full(n, z)], -1), np.stack([-t / self.hx, -np.sin(a) / self.rise, np.zeros(n)], -1)

    def length(self, x, n=25):
        a = np.linspace(math.pi, 0, n)
        t = np.cos(a)
        return np.stack([np.full(n, x), self.along(t), self.cz + t * self.hz], -1), np.stack([np.zeros(n), -np.sin(a) / self.rise, -t / self.hz], -1)


def quoins(q, F, u, v0, v1, mat, wide=(.62, .44), course=.86, out=.07, back=-.1, sides=(1, 1)):
    """A strip of rubble quoins up a wall, long and short by turns, as between the kitchen's bays."""
    n = max(1, int(round((v1 - v0) / course)))
    h = (v1 - v0) / n
    for i in range(n):
        w = wide[i & 1]
        jl, jr = (q.rng.random(2) - .5) * .12
        q.cbox(F, u - (w if sides[0] else .0) + jl * sides[0], u + (w if sides[1] else .0) + jr * sides[1], v0 + i * h + .012, v0 + (i + 1) * h - .012, back, out + .03 * q.rng.random(), mat, .055, skip="b", puff=.5, tint=q.rng.random())


def barred(q, F, hole, stone, iron, glass, deep=.5, ring=.42, bars=(3, 4)):
    """A window of the kitchen's: a rim of rubble stones, a sill, square iron bars, daylight behind."""
    q.arch(F, hole, ring, stone, n=9, front=.1, reveal=deep, r=.05, course=.62)
    q.cbox(F, hole.u - hole.half - ring * 1.2, hole.u + hole.half + ring * 1.2, hole.v0 - .34, hole.v0 + .02, -deep, .2, stone, .05, skip="b", puff=.4)
    U.lights(q, F, hole, -deep + .02, glass)
    w = -deep * .4
    n, m = bars
    for i in range(n):
        u = hole.u - hole.half + 2 * hole.half * (i + .5) / n
        top = hole.v0 + (hole.crown - hole.v0) * (1 - .22 * abs((i + .5) / n - .5) * 2)
        q.cbox(F, u - .045, u + .045, hole.v0, top, w - .045, w + .045, iron, .012, skip="d")
    for j in range(m):
        v = hole.v0 + (hole.spring + hole.rise * .5 - hole.v0) * (j + .6) / m
        q.cbox(F, hole.u - hole.half, hole.u + hole.half, v - .05, v + .05, w - .06, w + .06, iron, .012, skip="lr")


def gable(q, F, u0, u1, v0, line, mat, w=0., back=False):
    """The wall under a vault: from v0 up to line(u)."""
    n = 28 if not q.low else 14
    c, h = (u0 + u1) / 2, (u1 - u0) / 2
    u = c - h * np.cos(np.linspace(0, math.pi, n + 1))
    top = np.array([max(v0 + .001, line(x)) for x in u])
    q.grid(np.stack([F.at(u, np.full(n + 1, v0), w), F.at(u, top, w)]), mat, out=F.w)


def band(q, path, y, high, mat, out=.26, side=1):
    """A course of worn stone round a wall's head."""
    q.mould(path, [(-.1, 0), (out * .4, 0), (out * .7, high * .22), (out, high * .3), (out, high * .82), (out * .8, high * .92), (out * .2, high), (-.1, high)], mat, y=y, side=side)
