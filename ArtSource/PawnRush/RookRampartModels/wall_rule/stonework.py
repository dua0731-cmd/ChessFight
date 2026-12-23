"""Lay the library's stones by rule: courses of unequal height whose beds wander, uprights that lean, now and then a stone two courses tall
or a course split in two. A stone is stretched only in its middle, its rim and corners keep their size."""

import math
import pickle

import numpy as np

from paths import out as outfile

LIB = pickle.load(open(outfile("library.pkl"), "rb"))
ASP = np.array([math.log(s["w"] / s["h"]) for s in LIB])


def h01(*k):
    """the same 0..1 for the same whole numbers, everywhere"""
    x = 2166136261
    for v in k:
        x = ((x ^ (int(v) & 0xFFFFFFFF)) * 16777619) & 0xFFFFFFFF
        x ^= x >> 15
        x = (x * 2246822519) & 0xFFFFFFFF
        x ^= x >> 13
    return (x & 0xFFFFFF) / 16777216.0


def wave(s, seed, lam):
    """smooth, about -1..1"""
    return sum(
        a * np.sin(2 * np.pi * np.asarray(s) / (lam * f) + 6.283 * h01(seed, i)) for i, (a, f) in enumerate(((0.5, 1.0), (0.32, 0.57), (0.18, 0.31)))
    )


# The rule's numbers, metres on the wall. "How crooked" is jit, wander, lean, corner, stand, tall, split and wonk moved together.
P = dict(
    big=1.04,  # height of the course at the foot
    small=0.74,  # height of the course at the top
    jit=0.14,  # how unequal the courses are (share of their height)
    wander=0.055,  # how far a bed rises and falls along the wall
    lam=7.0,  # over what length it does
    lean=0.13,  # sideways lean of an upright, per metre of its height, at most
    wmin=0.52,  # narrowest stone
    wmean=1.18,  # usual stone
    wmax=2.3,  # widest stone
    off=0.24,  # an upright keeps at least this far from the one below
    tall=0.06,  # share of stones that reach up through the next course
    split=0.06,  # share of stones that become two flat ones
    stand=0.038,  # how far a stone stands out or in
    corner=0.024,  # how far a corner is off
    gap=0.011,  # half a joint
    wonk=1.0,  # the loose stones: teeth, coping, corbels
)
MORTAR = -0.074  # the joint's filling lies this deep
RIMS = (
    [0.0, 0.03, 0.09],
    [0.0, 0.014, 0.045, 0.10, 0.18],
    [0.0, 0.008, 0.02, 0.036, 0.056, 0.08, 0.11, 0.15, 0.20],
)  # grid lines near a stone's edge: far, middle, close
TONES = np.array(  # weight, then the colour a stone may have beside the wall's own
    [
        (0.46, 1.00, 1.00, 1.00),
        (0.16, 1.11, 1.11, 1.12),
        (0.13, 0.90, 0.95, 1.07),
        (0.11, 1.00, 0.92, 0.78),
        (0.07, 1.01, 0.94, 0.92),
        (0.07, 0.79, 0.78, 0.80),
    ]
)


def courses(y0, y1, seed, p=P):
    """bed heights from y0 up to y1: big stones at the foot, smaller ones above"""
    H = y1 - y0
    n = max(1, round(H / ((p["big"] + p["small"]) / 2)))
    w = np.array([p["big"] + (p["small"] - p["big"]) * (i / max(1, n - 1)) for i in range(n)]) * np.array(
        [1 + (h01(seed, 11, i) - 0.5) * 2 * p["jit"] for i in range(n)]
    )
    w *= H / w.sum()
    return list(np.r_[y0, y0 + np.cumsum(w)])


def lay(L, y0, y1, seed, p=P, beds=None, loop=False):
    """The stones of a wall L long, as quads: 4 corners (s, y) anticlockwise from bottom left, a key that never changes for that stone, its
    course. beds: given bed heights instead of the rule's; loop: the wall closes on itself (a tower)."""
    Y = list(beds) if beds else courses(y0, y1, seed, p)
    n = len(Y) - 1

    def bed(k, s):
        if k in (0, n):  # the foot and the top are level
            return Y[k]
        a = min(p["wander"], 0.11 * (Y[min(k + 1, n)] - Y[k - 1]))
        return Y[k] + a * float(wave(s, seed * 7 + k, p["lam"]))

    out, below, taken = [], [], {}
    for k in range(n):
        hh = Y[k + 1] - Y[k]
        e = (h01(seed, 24, k) - 0.5) * p["lean"] * hh if loop else 0.0
        segs, left = [], (-e, e)  # free stretches of this course: between stones that come up from the one below
        for a, b in sorted(taken.get(k, [])):
            segs.append((left, a))
            left = b
        segs.append((left, (L - e, L + e)))
        tops, j = [], 0
        for g, (a, b) in enumerate(segs):
            s0, s1 = sum(a) / 2, sum(b) / 2
            if s1 - s0 < 0.12:
                continue
            cuts, s, i = [], s0, 0
            while True:
                u, v = h01(seed, 21, k, g, i), h01(seed, 22, k, g, i)
                w = p["wmean"] * math.exp((u - 0.5) * 1.55) * (0.7 + 0.3 * hh / 0.9)
                if v < 0.10:
                    w = p["wmin"] * (0.85 + 0.4 * u)
                s += min(max(w, p["wmin"] * 0.8), p["wmax"])
                i += 1
                if s > s1 - p["wmin"]:
                    break
                cuts.append(s)
            for _ in range(3):  # no upright over an upright
                for c in range(len(cuts)):
                    for q in below:
                        d = cuts[c] - q
                        if abs(d) < p["off"]:
                            cuts[c] = q + (p["off"] if d >= 0 else -p["off"])
            keep, last = [], s0
            for c in cuts:
                if c - last > p["wmin"] * 0.7 and s1 - c > p["wmin"] * 0.7:
                    keep.append(c)
                    last = c
            line = [a]
            for c in keep:
                d = (h01(seed, 23, k, j + len(line)) - 0.5) * p["lean"] * hh
                line.append((c - d, c + d))
            line.append(b)
            for l, r in zip(line[:-1], line[1:]):
                key, w = (seed, k, j), (sum(r) - sum(l)) / 2
                j += 1
                q = [(l[0], bed(k, l[0])), (r[0], bed(k, r[0])), (r[1], bed(k + 1, r[1])), (l[1], bed(k + 1, l[1]))]
                z = h01(*key, 25)
                near = any(l[1] - 0.7 < y[0] and x[0] < r[1] + 0.7 for x, y in taken.get(k + 1, []))
                if z < p["tall"] and 0.62 * hh < w < 2.1 * hh and 0 < k < n - 1 and not near and l[0] > 0.3 and r[0] < L - 0.3:
                    # this one reaches up through the next course too
                    f = lambda o: o[1] + (o[1] - o[0]) * 0.5
                    q2 = [q[0], q[1], (f(r), bed(k + 2, f(r))), (f(l), bed(k + 2, f(l)))]
                    at = lambda A, B, x: A[0] + (B[0] - A[0]) * (bed(k + 1, x) - A[1]) / (B[1] - A[1])
                    xl, xr = at(q2[0], q2[3], l[1]), at(q2[1], q2[2], r[1])
                    taken.setdefault(k + 1, []).append(((xl, f(l)), (xr, f(r))))
                    # its neighbours in this course end on its sides
                    out.append(dict(q=q2, key=key + (0,), k=k))
                elif z > 1 - p["split"] and w > 0.8 and hh > 0.78:  # two flat stones instead of one
                    t = 0.40 + 0.2 * h01(*key, 26)
                    d = (h01(*key, 27) - 0.5) * 0.10
                    mix = lambda A, B, o: (A[0] * (1 - t) + B[0] * t, A[1] * (1 - t) + B[1] * t + o)
                    ml, mr = mix(q[0], q[3], d), mix(q[1], q[2], -d)
                    out.append(dict(q=[q[0], q[1], mr, ml], key=key + (0,), k=k))
                    out.append(dict(q=[ml, mr, q[2], q[3]], key=key + (1,), k=k))
                else:
                    out.append(dict(q=q, key=key + (0,), k=k))
                tops.append(r[1])
        below = tops
    return out


class Work:
    """Collects stones as meshes over the library's sheet: `wall` stones (their whole relief in the normal picture) and `loose` ones."""

    def __init__(self, age=None):
        self.M = dict(wall=[], loose=[])
        self.n = dict(wall=0, loose=0)
        self.recent, self.count, self.age = [], 0, age

    def push(self, kind, P, N, UV, C, T):
        if self.age is not None:
            C = C * self.age(P, N)
        self.M[kind].append((P, N, UV, C, T + self.n[kind]))
        self.n[kind] += len(P)

    def pick(self, asp, key):
        d = np.abs(ASP - math.log(asp)) + np.array([0.25 * h01(*key, 31, i) for i in range(len(LIB))])
        for a, i in enumerate(reversed(self.recent[-18:])):
            d[i] += 0.9 - 0.045 * a
        i = int(d.argmin())
        self.recent.append(i)
        return LIB[i]

    @staticmethod
    def tone(key, base, var=1.0):
        r, i = h01(*key, 41), 0
        while i < len(TONES) - 1 and r > TONES[i, 0]:
            r -= TONES[i, 0]
            i += 1
        v = 1 + var * 0.15 * (h01(*key, 42) - 0.5)
        return np.asarray(base) * (1 + (TONES[i, 1:] - 1) * var) * v

    @staticmethod
    def lines(w, step, rim):
        m = min(rim[-1], 0.42 * w)
        e = [x for x in rim if x < m - 1e-4] + [m]
        n = max(1, round((w - 2 * m) / step))
        return np.array(e + list(np.linspace(m, w - m, n + 1)[1:-1]) + [w - x for x in reversed(e)])

    def stone(self, q, key, place, base, p=P, lod=2, stand=None, lift=0.0, var=1.0):
        """q: corners on the wall (s, y); place(s, y, d) -> world point, normal"""
        q = np.array(q, float)
        w = (np.linalg.norm(q[1] - q[0]) + np.linalg.norm(q[2] - q[3])) / 2
        h = (np.linalg.norm(q[3] - q[0]) + np.linalg.norm(q[2] - q[1])) / 2
        if w < 0.10 or h < 0.10:
            return
        st = self.pick(w / h, key)
        flip = h01(*key, 51) < 0.5
        step = (0.6, 0.3, 0.13)[lod]
        lw, lh = self.lines(w, step, RIMS[lod]), self.lines(h, step, RIMS[lod])
        U, V = np.meshgrid(lw / w, lh / h)

        def lib(x, W, Wl):  # metres on the wall -> share of the library stone: the rim keeps its size
            m = min(0.20, 0.36 * min(W, Wl))
            return np.where(x < m, x, np.where(x > W - m, Wl - (W - x), m + (x - m) * (Wl - 2 * m) / max(W - 2 * m, 1e-6))) / Wl

        lu, lv = lib(U * w, w, st["w"]), lib(V * h, h, st["h"])
        lu = 1 - lu if flip else lu
        R = st["z"]
        H, W = R.shape
        x = np.clip(lu * W - 0.5, 0, W - 1.001)
        y = np.clip((1 - lv) * H - 0.5, 0, H - 1.001)
        i, j = x.astype(int), y.astype(int)
        fx, fy = x - i, y - j
        rel = (R[j, i] * (1 - fx) + R[j, i + 1] * fx) * (1 - fy) + (R[j + 1, i] * (1 - fx) + R[j + 1, i + 1] * fx) * fy
        so = (h01(*key, 52) * 1.35 - 0.35) * p["stand"] if stand is None else stand  # out more than in: none sinks into the filling
        tx, ty = ((h01(*key, 53 + a) - 0.5) * p["stand"] * 1.5 for a in range(2))
        d = rel + so + lift + tx * (U - 0.5) * 2 + ty * (V - 0.5) * 2 + 0.7 * (abs(tx) + abs(ty))
        ed = (U <= 0) | (U >= 1) | (V <= 0) | (V >= 1)
        d = np.where(ed, -0.17, d)
        # pulled in by the joint, corners a little off
        cj = np.array([[(h01(*key, 60 + 2 * c + a) - 0.5) * 2 * p["corner"] for a in range(2)] for c in range(4)])
        g = p["gap"]
        g = np.array([[g, g], [-g, g], [-g, -g], [g, -g]])
        inw = np.sign(g)
        c = q + g + np.where(cj * inw > 0, cj, cj * 0.25)  # mostly inwards: a stone does not grow into its neighbour
        X = (c[0][:, None, None] * (1 - U) + c[1][:, None, None] * U) * (1 - V) + (c[3][:, None, None] * (1 - U) + c[2][:, None, None] * U) * V
        P3, N3 = place(X[0].ravel(), X[1].ravel(), d.ravel())
        u0, v0, du, dv = st["uv"]
        UV = np.stack([u0 + lu.ravel() * du, v0 + lv.ravel() * dv], 1)
        ny, nx = U.shape
        a = (np.arange(ny - 1)[:, None] * nx + np.arange(nx - 1)).ravel()
        T = np.concatenate([np.stack([a, a + 1, a + nx + 1], 1), np.stack([a, a + nx + 1, a + nx], 1)])
        self.push("wall", P3, N3, UV, np.broadcast_to(self.tone(key, base, var), P3.shape).copy(), T)
        self.count += 1

    def block(self, c, ax, size, key, base, r=0.055, wonk=0.02, step=0.22, faces="+x-x+y-y+z", fat=0.012, var=1.0, cuts=3, bite=1.0):
        """a loose stone: centre c, axes ax (3 rows: along, up, out), size (along, up, out); its edges rounded, some corners broken off"""
        hs = np.array(size) / 2.0
        ax = np.asarray(ax, float)
        r = min(r, 0.42 * min(size))
        jit = np.array(
            [
                [[[(h01(*key, 70 + 12 * i + 6 * j + 3 * k + a) - 0.5) * 2 * wonk for a in range(3)] for k in range(2)] for j in range(2)]
                for i in range(2)
            ]
        )
        ph = [6.283 * h01(*key, 99 + i) for i in range(6)]
        planes = []
        for i in range(cuts):  # what broke off: planes across a corner or along an edge
            sg = np.array([1.0 if h01(*key, 110 + i, a) < 0.5 else -1.0 for a in range(3)])
            sg[1] = 1.0 if h01(*key, 110 + i, 1) < 0.7 else -1.0
            sg[2] = 1.0 if h01(*key, 110 + i, 2) < 0.75 else -1.0
            n = np.array([0.25 + h01(*key, 120 + i, a) for a in range(3)])
            if h01(*key, 130 + i) < 0.45:
                n[int(3 * h01(*key, 131 + i)) % 3] *= 0.08
            n = n / np.linalg.norm(n) * sg
            corner = hs * sg
            planes.append((n, float(n @ corner) - bite * (0.035 + 0.07 * h01(*key, 140 + i) ** 1.5) * min(1.0, min(size) / 0.5)))
        tn = self.tone(key, base, var)
        seen = {}
        parts = []
        for f in range(0, len(faces), 2):
            sg = 1.0 if faces[f] == "+" else -1.0
            k = "xyz".index(faces[f + 1])
            i, j = {0: (2, 1), 1: (0, 2), 2: (0, 1)}[k]
            la, lb = (self._bl(2 * hs[t], r, step) - hs[t] for t in (i, j))
            A, B = np.meshgrid(la, lb)
            p = np.zeros(A.shape + (3,))
            p[..., i], p[..., j], p[..., k] = A, B, sg * hs[k]
            inn = np.clip(p, -(hs - r), hs - r)
            n = p - inn
            n /= np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-9)
            p = inn + n * r
            p = p + n * (
                fat * (np.sin(p[..., 0:1] * 3.4 + ph[0]) * np.sin(p[..., 1:2] * 4.1 + ph[1]) + 0.6 * np.sin(p[..., 2:3] * 4.6 + ph[2] + p[..., 0:1]))
            )
            t = np.clip(p / hs / 2 + 0.5, 0, 1)
            W = 0
            for a in range(2):
                for b in range(2):
                    for d in range(2):
                        W = (
                            W
                            + (t[..., 0:1] if a else 1 - t[..., 0:1])
                            * (t[..., 1:2] if b else 1 - t[..., 1:2])
                            * (t[..., 2:3] if d else 1 - t[..., 2:3])
                            * jit[a, b, d]
                        )
            broke = np.zeros(A.shape)
            for pn, pc in planes:
                o = p @ pn - pc
                p = p - np.maximum(o, 0)[..., None] * pn
                broke = np.maximum(broke, np.clip(o / 0.012, 0, 1))
            p = p + W
            ga, gb = np.gradient(p, axis=1), np.gradient(p, axis=0)
            nn = np.cross(ga, gb)
            nn /= np.maximum(np.linalg.norm(nn, axis=-1, keepdims=True), 1e-9)
            nn = np.where((nn * n).sum(-1, keepdims=True) < 0, -nn, nn)
            for v, m in zip(np.round(p.reshape(-1, 3), 4), nn.reshape(-1, 3)):
                seen[tuple(v)] = seen.get(tuple(v), 0) + m
            parts.append((f, k, i, j, A, B, p, broke))
        for f, k, i, j, A, B, p, broke in parts:
            st = self.pick(size[i] / size[j], key + (f,))
            u0, v0, du, dv = st["uv"]
            mu, mv = (min(0.075 / st[a], 0.22) for a in "wh")  # the face alone, not the painted rim
            U = (A + hs[i]) / (2 * hs[i])
            V = (B + hs[j]) / (2 * hs[j])
            U = 1 - U if h01(*key, 98, f) < 0.5 else U
            n = np.array([seen[tuple(v)] for v in np.round(p.reshape(-1, 3), 4)])
            n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
            P3, N3 = np.asarray(c) + p.reshape(-1, 3) @ ax, n @ ax
            UV = np.stack([u0 + (mu + U.ravel() * (1 - 2 * mu)) * du, v0 + (mv + V.ravel() * (1 - 2 * mv)) * dv], 1)
            ny, nx = A.shape
            a = (np.arange(ny - 1)[:, None] * nx + np.arange(nx - 1)).ravel()
            T = np.concatenate([np.stack([a, a + 1, a + nx + 1], 1), np.stack([a, a + nx + 1, a + nx], 1)])
            b = broke.reshape(-1, 1)
            self.push("loose", P3, N3, UV, tn * (1 + b * np.array([0.10, 0.09, 0.05])), T)
        self.count += 1

    @staticmethod
    def _bl(L, r, step):
        b = r + min(0.05, 0.12 * (L - 2 * r))
        n = max(1, round((L - 2 * b) / step))
        return np.r_[0.0, 0.29 * r, 0.62 * r, r, np.linspace(b, L - b, n + 1), L - r, L - 0.62 * r, L - 0.29 * r, L]

    def mesh(self, kind):
        return [np.concatenate([m[i] for m in self.M[kind]]) for i in range(5)] if self.M[kind] else None  # P, N, UV, C, T

    def tris(self):
        return sum(len(m[4]) for k in self.M.values() for m in k)


def flat(p, q):
    """a straight wall whose outer face runs p -> q (x, z), stones facing right of that line"""
    p, q = np.array(p, float), np.array(q, float)
    L = np.linalg.norm(q - p)
    d = (q - p) / L
    n = np.array([d[1], -d[0]])

    def place(s, y, o):
        return (
            np.stack([p[0] + d[0] * s + n[0] * o, y, p[1] + d[1] * s + n[1] * o], 1),
            np.broadcast_to(np.array([n[0], 0, n[1]]), (len(s), 3)).copy(),
        )

    return place, L, d, n
