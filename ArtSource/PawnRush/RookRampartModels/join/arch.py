"""The generated gate's arch as a piece of its own: its ring of stones, cut out along the groove that runs round it, and its grating; the hole of its
shape in another wall; a lining of stones for the way behind it. For the last building's door and the inner gatehouse's closed gate (build.py).
A face of a wall is laid out from x 0 along, z toward the viewer: an arch that is to stand in it is made in the same frame.

Frame: the gate's own (x to the right, y up, z toward the viewer). The two outlines were measured in its depth picture: how far they lie from the middle
(CX, CY) in every direction, from the right (0) over the top to the left (pi); below CY they go straight down.
"""

import numpy as np
import parts as K
import soup as S

CX, CY = 7.515, 4.4
WAVES = (0, 1, 2, 3, 4, 5, 6, 8)
INNER = (2.0394, -0.0332, 0.3223, 0.019, 0.0348, 0.0192, 0.0205, 0.008)
OUTER = (3.1817, -0.0291, 0.3857, 0.0152, -0.009, 0.019, 0.0327, 0.0089)
FOOT = 2.47  # the seam under its lowest stones
FRONT, DEEP = -0.49, -1.36  # its stones' faces; how far back the ring is taken: right before the grating
BARS, PLATE = -1.6, -1.8  # the grating's bars stand before the first, a closed plate behind them before the second
LAP = 0.05  # so far inside the groove the ring is cut
EDGE = 0.09  # how round its outer edge is made: at its top the gate's roll lay on it, and there was none


def reach(c, t):
    return sum(a * np.cos(k * t) for a, k in zip(c, WAVES))


def beyond(c, x, y):
    """how far a point lies outside an outline, about"""
    u, v = x - CX, y - CY
    up = np.hypot(u, v) - reach(c, np.arctan2(np.maximum(v, 0), u))
    return np.where(v > 0, up, np.abs(u) - np.where(u > 0, reach(c, 0.0), reach(c, np.pi)))


def crossed(s, f):
    """which triangles the line f = 0 runs through, or may: looked at in ten places"""
    b = np.array([(i, j, 3 - i - j) for i in range(4) for j in range(4 - i)], float) / 3
    d = f(*(np.einsum("bk,tk->tb", b, s.P[:, :, a].astype(float)) for a in (0, 1)))
    long = np.max(np.linalg.norm((s.P - s.P[:, [1, 2, 0]])[:, :, :2], axis=2), 1)
    return np.abs(d).min(1) < long / 6, long


def fine(s, f, step):
    """the triangles that the line f = 0 runs through, cut up along a net: only then does a cut along a curve follow it"""
    k, long = crossed(s, f)
    k &= long > step
    if not k.any():
        return s
    t = s.pick(k)
    lo, hi = t.box()
    for axis in (0, 1):
        for at in np.arange(lo[axis] + 0.37 * step, hi[axis], step):
            t = t.cut(axis, at, 1) + t.cut(axis, at, -1)
    a = np.linalg.norm(np.cross(t.P[:, 1] - t.P[:, 0], t.P[:, 2] - t.P[:, 0]), axis=1)
    return s.pick(~k) + t.pick(a > 1e-9)


def kept(s, f, side, step=0.25):
    """a soup without what lies inside the line f = 0 (side 1), or without what lies outside (-1)"""
    s = fine(s, f, step)
    return s.clip(f(s.P[:, :, 0].astype(float), s.P[:, :, 1].astype(float)).astype(np.float32) * side)


def flank(s, f, back, uv):
    """a strip of plain stone from the cut edge (f = 0) straight back to z = back"""
    P = s.P.reshape(-1, 3)
    _, i = np.unique(np.round(P / 0.0005).astype(np.int64), axis=0, return_inverse=True)
    T = np.arange(len(P)).reshape(-1, 3)
    E = np.concatenate([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]])
    _, k, c = np.unique(np.sort(i.reshape(-1)[E], 1), axis=0, return_index=True, return_counts=True)
    E = E[k[c == 1]]
    E = E[(np.abs(f(P[E, 0].astype(float), P[E, 1].astype(float))) < 0.004).all(1)]
    a, b = P[E[:, 0]], P[E[:, 1]]
    c, d = b.copy(), a.copy()
    c[:, 2], d[:, 2] = back, back
    v = np.concatenate([np.stack([a, b, c], 1), np.stack([a, c, d], 1)]).astype(np.float32)
    e = 1e-3
    x, y = v[:, :, 0].astype(float), v[:, :, 1].astype(float)
    n = np.stack([f(x + e, y) - f(x - e, y), f(x, y + e) - f(x, y - e), np.zeros_like(x)], 2)
    n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9)
    turn = (np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0]) * n.mean(1)).sum(1) < 0
    v[turn], n[turn] = v[turn][:, ::-1], n[turn][:, ::-1]
    return S.Soup(v, n.astype(np.float32), np.broadcast_to(np.float32(uv), (len(v), 3, 2)).copy())


def ends(s):
    """the lower ends of a grating's upright bars, which were cut open: one flat piece to each, as wide as the bar and as thick as both its halves"""
    low = s.box()[0][1] + 0.004
    p = s.P.reshape(-1, 3)
    p = p[p[:, 1] < low]
    x = np.sort(p[:, 0])
    cut = np.flatnonzero(np.diff(x) > 0.4)  # more than a bar is wide, less than two bars are apart
    out = []
    for a, b in zip(np.r_[x[0], x[cut + 1]], np.r_[x[cut], x[-1]]):
        z = p[(p[:, 0] >= a) & (p[:, 0] <= b), 2].max()
        q = np.float32([(a, low, z), (b, low, z), (b, low, 2 * BARS + 0.01 - z), (a, low, 2 * BARS + 0.01 - z)])
        out += [q[[0, 2, 1]], q[[0, 3, 2]]]
    v = np.stack(out)
    n = np.broadcast_to(np.float32([0, -1, 0]), v.shape).copy()
    dark = s.UV[int(np.argmin(np.abs(s.P[:, :, 1].mean(1) - low - 0.1)))].mean(0)
    v = np.where((np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0])[:, 1] > 0)[:, None, None], v[:, ::-1], v)
    return S.Soup(v, n, np.broadcast_to(dark, (len(v), 3, 2)).copy())


class Arch:
    """gate: the generated gate's soup. k: how many times as large; mid: x of its middle; foot, spring: the heights of its foot and of its springing (its
    lowest stones are drawn out between their two ends); front: z of its stones' faces; side: -1 = left for right, for the other end of a way that has
    one at either end: their openings are not quite even, and so they lie right behind each other. light: the far copy"""

    def __init__(self, gate, k, mid, foot, spring, front, side=1, light=False):
        self.gate, self.k, self.mid, self.foot, self.spring, self.front, self.side, self.light = gate, k, mid, foot, spring, front, side, light
        self.step = 0.7 if light else 0.4
        self.deep = front + (DEEP - FRONT) * k  # where the ring ends, behind

    def line(self, c, by=0.0):
        """an outline where the arch stands, `by` metres farther out -> f(x, y): how far a point lies outside it"""
        return lambda x, y: self.k * beyond(c, self.side * (x - self.mid) / self.k + CX, (y - self.spring) / self.k + CY) - by

    def hole(self, s, floor, under=0.15):
        """a face without the stones that would lie behind the arch, above the height `floor`: the rest runs on so far under its ring"""
        f = self.line(OUTER, -under)
        return kept(s, lambda x, y: np.maximum(f(x, y), floor - y), 1, 0.3)

    def way(self, by=0.0, n=48):
        """the inside of the way behind it, `by` wider than the ring: points (x, y) from its left foot up, over and down to its right foot"""
        t = np.linspace(np.pi, 0, n)
        r = reach(INNER, t) * self.k + by
        p = np.stack([self.mid + self.side * r * np.cos(t), self.spring + r * np.sin(t)], 1)[:: self.side]
        return np.concatenate([[(p[0, 0], self.foot)], p, [(p[-1, 0], self.foot)]])

    def sides(self):
        """x of its left and of its right side, at its foot"""
        a = [self.mid + self.side * c * self.k * (reach(OUTER, t) - LAP) for c, t in ((-1, np.pi), (1, 0.0))]
        return min(a), max(a)

    def gap(self):
        """the upright rectangle round the way through it, for the plain planes behind a wall's stones: all its edges lie behind the ring. -> x0, x1, top"""
        p = self.way(0.05)
        return p[:, 0].min(), p[:, 0].max(), p[:, 1].max()

    def put(self, s, stretched=True):
        k = self.k
        if stretched:
            a, b = FOOT + 0.25, CY - 0.2
            low = CY - (self.spring - self.foot) / k  # where its foot comes to lie, in the gate's own measure
            s = K.spread(s, 1, [FOOT, a, b, 9.0], [low, low + 0.25, b, 9.0])
        s = S.Soup(((s.P - [CX, CY, FRONT]) * k).astype(np.float32), s.N, s.UV)
        s = s if self.side > 0 else s.mirrored()
        return S.Soup(s.P + np.float32([self.mid, self.spring, self.front]), s.N, s.UV)

    def ring(self):
        """its stones, with the way's sides as far as the grating"""
        f = lambda x, y: beyond(OUTER, x, y) + LAP  # noqa: E731
        s = self.gate.slab(0, CX - 3.7, CX + 3.7).slab(1, FOOT, 7.3).cut(2, DEEP, 1)
        s = kept(s, f, -1, self.step)
        for at in () if self.light else (EDGE, 0.35 * EDGE):  # narrow bands along the edge, to be bent
            g = lambda x, y, at=at: f(x, y) + at  # noqa: E731
            s = kept(s, g, 1, self.step) + kept(s, g, -1, self.step)
        face = s.N.mean(1)[:, 2] > 0.97
        big = np.linalg.norm(np.cross(s.P[:, 1] - s.P[:, 0], s.P[:, 2] - s.P[:, 0]), axis=1) * face
        self.plain = s.UV[int(big.argmax())].mean(0)

        def round_(p):
            d = np.clip(-f(p[:, 0], p[:, 1]), 0, EDGE)
            return np.stack([p[:, 0], p[:, 1], p[:, 2] - (EDGE - np.sqrt(np.maximum(EDGE**2 - (EDGE - d) ** 2, 0)))], 1)

        near = s.P[:, :, 2].min(1) > FRONT - 0.35  # the way's sides stay as they are
        t = s.pick(near)
        t = t if self.light else t.moved(round_)
        return self.put(t + flank(t, f, -1.0, self.plain) + s.pick(~near) + self.heart())

    def heart(self, n=32):
        """plain stone right behind the ring's faces, so that a pinhole along a cut shows stone and not what lies behind the wall"""
        t = np.linspace(0, np.pi, n)
        a, b = (np.stack([CX + r * np.cos(t), CY + r * np.sin(t)], 1) for r in (reach(INNER, t) + 0.12, reach(OUTER, t) - 0.17))
        a, b = (np.concatenate([[(p[0, 0], FOOT)], p, [(p[-1, 0], FOOT)]]) for p in (a, b))
        a, b = (np.concatenate([p, np.full((len(p), 1), FRONT - 0.22)], 1) for p in (a, b))
        v = np.concatenate([np.stack([a[:-1], b[:-1], b[1:]], 1), np.stack([a[:-1], b[1:], a[1:]], 1)]).astype(np.float32)
        return S.Soup(v, np.broadcast_to(np.float32([0, 0, 1]), v.shape).copy(), np.broadcast_to(np.float32(self.plain), (len(v), 3, 2)).copy())

    def blind(self, s, low, n=24):
        """two plain dark sheets right behind the closed plate, one for either side: the generated plate has pinholes, and daylight twinkled in them"""
        t = s.pick(s.P[:, :, 2].max(1) < BARS)
        dark = t.UV[int(np.linalg.norm(np.cross(t.P[:, 1] - t.P[:, 0], t.P[:, 2] - t.P[:, 0]), axis=1).argmax())].mean(0)
        a = np.linspace(0, np.pi, n)
        r = reach(INNER, a) + 0.05
        rim = np.stack([CX + r * np.cos(a), CY + r * np.sin(a), np.full(n, PLATE)], 1)
        rim = np.concatenate([[(rim[0, 0], low, PLATE)], rim, [(rim[-1, 0], low, PLATE)]]).astype(np.float32)
        front = np.stack([np.broadcast_to(np.float32([CX, low, PLATE]), rim[1:].shape), rim[:-1], rim[1:]], 1)
        v = np.concatenate([front, front[:, ::-1] - np.float32([0, 0, 0.01])])
        m = np.repeat(np.float32([[0, 0, 1], [0, 0, -1]]), len(front), 0)[:, None]
        return S.Soup(v, np.broadcast_to(m, v.shape).copy(), np.broadcast_to(dark, (len(v), 3, 2)).copy())

    def grating(self, plate=True, foot=None, hangs=None):
        """the grating inside it. plate: with the closed plate behind its bars, else open to see through, with a back of its own. foot: where it begins, if not
        at the ring's. hangs: drawn up so far that its lower end hangs at this height"""
        k = self.k
        s = self.gate.slab(2, PLATE if plate else BARS, DEEP)
        if hangs is None:
            low = CY - (self.spring - (self.foot if foot is None else foot)) / k
            blind = self.blind(s, low) if plate else s.pick(slice(0))
            s = self.put(kept(s, lambda x, y: beyond(INNER, x, y) - 0.06, -1).cut(1, low, 1) + blind, False)
            return s + shell(self.way(0.02), self.front + (PLATE - FRONT) * k, self.deep + 0.06, self.plain, 0.25 * k)
        s = kept(s.cut(1, 0.2, 1).cut(1, 4.2, -1), lambda x, y: np.abs(x - CX) - 2.4, -1)
        back = S.Soup(
            np.where([0, 0, 1], 2 * BARS + 0.01 - s.P, s.P).astype(np.float32)[:, ::-1], (s.N * np.array([1, 1, -1], np.float32))[:, ::-1], s.UV[:, ::-1]
        )
        s = s + back + ends(s)
        up = (hangs - self.spring) / k + CY - s.box()[0][1]
        s = S.Soup(s.P + np.array([0, up, 0], np.float32), s.N, s.UV)
        return self.put(kept(s, lambda x, y: beyond(INNER, x, y) - 0.06, -1), False)


def shell(line, z0, z1, uv, rim=0.0):
    """plain stone round the inside of a way, from z0 to z1. line: points (x, y) from its left foot up, over and down to its right foot. rim: so far it
    turns outward at z1, behind the ring it stands in: its line and the ring's are not quite the same, and one would see out between them"""
    t = along(line)[1]
    m = np.stack([t[:, 1], -t[:, 0], np.zeros(len(t))], 1)  # to the right hand of who goes along it: the inside
    at = lambda i, z: np.concatenate([line[i], np.full((len(i), 1), z)], 1)  # noqa: E731
    i = np.arange(len(line) - 1)
    a, b, c, d = at(i, z0), at(i + 1, z0), at(i + 1, z1), at(i, z1)
    v = np.concatenate([np.stack([a, b, c], 1), np.stack([a, c, d], 1)]).astype(np.float32)
    n = np.concatenate([np.stack([m[i], m[i + 1], m[i + 1]], 1), np.stack([m[i], m[i + 1], m[i]], 1)]).astype(np.float32)
    if rim:
        e, f = c - np.float32(m[i + 1] * rim), d - np.float32(m[i] * rim)
        v = np.concatenate([v, np.stack([d, c, e], 1), np.stack([d, e, f], 1)]).astype(np.float32)
        n = np.concatenate([n, np.broadcast_to(np.float32([0, 0, 1]), (2 * len(i), 3, 3))])
    turn = (np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0]) * n.mean(1)).sum(1) < 0
    v[turn], n[turn] = v[turn][:, ::-1], n[turn][:, ::-1]
    return S.Soup(v, n, np.broadcast_to(np.float32(uv), (len(v), 3, 2)).copy())


def along(line):
    """how far along the line its points lie, and which way it runs there"""
    d = np.concatenate([[0], np.cumsum(np.hypot(*np.diff(line, axis=0).T))])
    t = np.gradient(line, d, axis=0)
    t[0], t[-1] = (0, 1), (0, -1)
    return d, t / np.linalg.norm(t, axis=1, keepdims=True)


def lined(row, line, z0, face, uv, deep=0.24, on=0.3):
    """a row of stones (x along it, y its height, their faces at z = face) laid round the inside of a way (shell's line); the row's lower edge comes to lie
    at z0, its upper one nearer to the viewer. `deep` behind them a shell of plain stone, `on` longer at both ends"""
    d, t = along(line)
    at = lambda v, u: np.stack([np.interp(u, d, v[:, i]) for i in (0, 1)], -1)  # noqa: E731
    P, N, U = [], [], []
    for a, b in zip(d, d[1:]):
        s = row.slab(0, a, b)
        if len(s):
            u, w = s.P[:, :, 0].astype(float), s.P[:, :, 2] - face
            c, e = at(line, u), at(t, u)
            e /= np.linalg.norm(e, axis=2, keepdims=True)
            m = np.stack([e[..., 1], -e[..., 0]], -1)
            q = c + m * w[..., None]
            P.append(np.stack([q[..., 0], q[..., 1], z0 + s.P[:, :, 1]], 2))
            n = e * s.N[:, :, :1] + m * s.N[:, :, 2:]
            N.append(np.stack([n[..., 0], n[..., 1], s.N[:, :, 1]], 2))
            U.append(s.UV)
    s = S.Soup(*(np.concatenate(a).astype(np.float32) for a in (P, N, U)))
    out = line - np.stack([t[:, 1], -t[:, 0]], 1) * deep
    return s + shell(out, z0 - on, z0 + float(row.box()[1][1]) + on, uv)
