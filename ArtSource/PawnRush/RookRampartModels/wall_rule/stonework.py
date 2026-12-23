"""Lay the cut stones by rule: courses of unequal height whose beds wander, uprights that lean, now and then a stone two
courses tall or a course split in two; every stone is one of the library's, stretched only in its middle, its edges kept."""

import math
import pickle

import numpy as np

from paths import out as outfile

LIB = [s for s in pickle.load(open(outfile("lib.pkl"), "rb")) if s["id"] not in (7, 8, 11, 15, 22, 24, 27, 28, 37, 39, 43, 52, 53, 56, 61)]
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


# The rule's numbers, metres on the wall. "How crooked" is jit, wander, lean, corner, stand and split (and `wonk` in stage.py) moved together.
P = dict(
    big=1.80,  # height of the course at the foot
    small=1.22,  # height of the course at the top
    jit=0.14,  # how unequal the courses are (share of their height)
    wander=0.085,  # how far a bed rises and falls along the wall
    lam=9.0,  # over what length it does
    lean=0.13,  # sideways lean of an upright, per metre of its height, at most
    wmin=1.0,  # narrowest stone
    wmean=2.15,  # usual stone
    wmax=4.0,  # widest stone
    off=0.40,  # an upright keeps at least this far from the one below
    split=0.05,  # share of tall stones that become two flat ones
    stand=0.05,  # how far a stone stands out or in
    corner=0.04,  # how far a corner is off
    gain=2.0,  # relief of the source stones, times this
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
    """The stones of a wall L long, as quads: 4 corners (s, y) anticlockwise from bottom left, and a key that never changes for that stone.
    beds: given bed heights instead of the rule's; loop: the wall closes on itself (a tower)."""
    Y = list(beds) if beds else courses(y0, y1, seed, p)
    n = len(Y) - 1

    def bed(k, s):
        if k in (0, n):  # the foot and the top are level
            return np.full_like(np.asarray(s, float), Y[k])
        a = min(p["wander"], 0.09 * (Y[min(k + 1, n)] - Y[k - 1]))
        return Y[k] + a * wave(s, seed * 7 + k, p["lam"])

    out, prev = [], []
    for k in range(n):
        cuts, s, i, hh = [0.0], 0.0, 0, Y[k + 1] - Y[k]
        while True:
            u = h01(seed, 21, k, i)
            g = h01(seed, 22, k, i)
            w = p["wmean"] * math.exp((u - 0.5) * 1.7) * (0.72 + 0.28 * hh / 1.4)
            if g < 0.08:
                w = p["wmin"] * (0.85 + 0.4 * u)
            s += min(max(w, p["wmin"] * 0.8), p["wmax"])
            i += 1
            if s > L - p["wmin"]:
                break
            cuts.append(s)
        cuts.append(L)
        for _ in range(3):  # no upright over an upright
            for j in range(1, len(cuts) - 1):
                for q in prev:
                    d = cuts[j] - q
                    if abs(d) < p["off"]:
                        cuts[j] = q + (p["off"] if d >= 0 else -p["off"])
        c2 = [cuts[0]]
        for c in cuts[1:-1]:
            if c - c2[-1] > p["wmin"] * 0.7 and L - c > p["wmin"] * 0.7:
                c2.append(c)
        cuts = c2 + [L]
        lean = [0.0] + [(h01(seed, 23, k, j) - 0.5) * 2 * p["lean"] * hh for j in range(1, len(cuts) - 1)] + [0.0]
        if loop:
            lean[0] = lean[-1] = (h01(seed, 24, k) - 0.5) * p["lean"] * hh
        for j in range(len(cuts) - 1):
            a, b, la, lb = cuts[j], cuts[j + 1], lean[j], lean[j + 1]
            sb, st = np.array([a - la / 2, b - lb / 2]), np.array([a + la / 2, b + lb / 2])
            lo, hi = bed(k, sb), bed(k + 1, st)
            q = [(sb[0], lo[0]), (sb[1], lo[1]), (st[1], hi[1]), (st[0], hi[0])]
            key = (seed, k, j)
            r = h01(seed, 25, k, j)
            if r < p["split"] and b - a > 1.3 and hh > 1.4:  # two flat stones instead of one
                t = 0.42 + 0.2 * h01(seed, 26, k, j)
                d = (h01(seed, 27, k, j) - 0.5) * 0.12
                ml = (sb[0] * (1 - t) + st[0] * t, lo[0] * (1 - t) + hi[0] * t + d)
                mr = (sb[1] * (1 - t) + st[1] * t, lo[1] * (1 - t) + hi[1] * t - d)
                out.append(dict(q=[q[0], q[1], mr, ml], key=key + (0,)))
                out.append(dict(q=[ml, mr, q[2], q[3]], key=key + (1,)))
            else:
                out.append(dict(q=q, key=key + (0,)))
        prev = cuts[1:-1]
    return out


class Work:
    """Collects stones as one mesh over the library's sheet."""

    def __init__(self):
        self.P, self.N, self.UV, self.C, self.T, self.n, self.recent, self.count = [], [], [], [], [], 0, [], 0

    def push(self, P, N, UV, C, T):
        self.P.append(P)
        self.N.append(N)
        self.UV.append(UV)
        self.C.append(C)
        self.T.append(T + self.n)
        self.n += len(P)

    def pick(self, asp, key):
        d = np.abs(ASP - math.log(asp)) + np.array([0.22 * h01(*key, 31, i) for i in range(len(LIB))])
        for a, i in enumerate(reversed(self.recent[-14:])):
            d[i] += 0.8 - 0.05 * a
        i = int(d.argmin())
        self.recent.append(i)
        return LIB[i]

    def tone(self, key, base, var=1.3):
        a, b, c = (h01(*key, 41 + i) - 0.5 for i in range(3))
        v = 1 + var * (0.12 * a + (0.07 if h01(*key, 45) > 0.86 else 0.0) - (0.10 if h01(*key, 46) > 0.88 else 0.0))
        return np.asarray(base) * v * np.array([1 + 0.045 * b * var, 1.0, 1 - 0.09 * b * var + 0.04 * c * var])

    @staticmethod
    def lines(w, step):
        m = min(0.30, 0.42 * w)
        e = [0.0, 0.035, 0.085, 0.16, 0.30]
        e = [x for x in e if x < m] + [m]
        n = max(1, round((w - 2 * m) / step))
        mid = np.linspace(m, w - m, n + 1)[1:-1]
        return np.array(e + list(mid) + [w - x for x in reversed(e)])

    def stone(self, q, key, place, base, p=P, step=0.55, stand=None, gap=0.012, floor=-0.17, gain=None, lift=0.0):
        """q: corners on the wall (s, y); place(s, y, d) -> world point, normal, along, up"""
        q = np.array(q, float)
        w = (np.linalg.norm(q[1] - q[0]) + np.linalg.norm(q[2] - q[3])) / 2
        h = (np.linalg.norm(q[3] - q[0]) + np.linalg.norm(q[2] - q[1])) / 2
        if w < 0.12 or h < 0.12:
            return
        g = p["gain"] if gain is None else gain
        st = self.pick(w / h, key)
        flip = h01(*key, 51) < 0.5
        lw, lh = self.lines(w, step), self.lines(h, step)
        U, V = np.meshgrid(lw / w, lh / h)

        def lib(x, W, Wl):  # metres on the wall -> share of the library stone: edges keep their size
            m = 0.34 * min(W, Wl)
            return np.where(x < m, x, np.where(x > W - m, Wl - (W - x), m + (x - m) * (Wl - 2 * m) / max(W - 2 * m, 1e-6))) / Wl

        lu, lv = lib(U * w, w, st["w"]), lib(V * h, h, st["h"])
        lu = 1 - lu if flip else lu
        R = st["rel"] * g + st["puff"]
        H, W = R.shape
        x = np.clip(lu * (W - 1), 0, W - 1.001)
        y = np.clip((1 - lv) * (H - 1), 0, H - 1.001)
        i, j = x.astype(int), y.astype(int)
        fx, fy = x - i, y - j
        rel = (R[j, i] * (1 - fx) + R[j, i + 1] * fx) * (1 - fy) + (R[j + 1, i] * (1 - fx) + R[j + 1, i + 1] * fx) * fy
        so = (h01(*key, 52) - 0.5) * 2 * p["stand"] if stand is None else stand
        tx, ty = ((h01(*key, 53 + a) - 0.5) * 0.05 for a in range(2))
        d = np.clip(rel, -0.16, 0.10) + so + lift + tx * (U - 0.5) * w * 0.6 + ty * (V - 0.5) * h * 0.6
        ed = (U <= 0) | (U >= 1) | (V <= 0) | (V >= 1)
        d = np.where(ed, floor, d)
        # pulled in by the joint, corners a little off
        cj = np.array([[(h01(*key, 60 + 2 * c + a) - 0.5) * 2 * p["corner"] * 0.5 for a in range(2)] for c in range(4)])
        c = q + np.array([[gap, gap], [-gap, gap], [-gap, -gap], [gap, -gap]]) + cj * 0.6
        X = (c[0][:, None, None] * (1 - U) + c[1][:, None, None] * U) * (1 - V) + (c[3][:, None, None] * (1 - U) + c[2][:, None, None] * U) * V
        Q = (q[0][:, None, None] * (1 - U) + q[1][:, None, None] * U) * (1 - V) + (q[3][:, None, None] * (1 - U) + q[2][:, None, None] * U) * V
        X = np.where(ed, Q, X)
        P3, N3 = place(X[0].ravel(), X[1].ravel(), d.ravel())
        u0, v0, du, dv = st["uv"]
        UV = np.stack([u0 + lu.ravel() * du, v0 + lv.ravel() * dv], 1)
        ny, nx = U.shape
        a = (np.arange(ny - 1)[:, None] * nx + np.arange(nx - 1)).ravel()
        T = np.concatenate([np.stack([a, a + 1, a + nx + 1], 1), np.stack([a, a + nx + 1, a + nx], 1)])
        col = np.where(ed.ravel()[:, None], self.tone(key, base) * 0.55, self.tone(key, base))
        self.push(P3, N3, UV, col, T)
        self.count += 1

    def block(self, c, ax, size, key, base, r=0.17, wonk=0.06, step=0.45, faces="+x-x+y-y+z", fat=0.03, var=1.3):
        """a loose rounded stone: centre c, axes ax (3 rows: along, up, out), size (along, up, out)"""
        hs = np.array(size) / 2.0
        ax = np.asarray(ax, float)
        r = min(r, 0.45 * min(size))
        jit = np.array(
            [
                [[[(h01(*key, 70 + 12 * i + 6 * j + 3 * k + a) - 0.5) * 2 * wonk for a in range(3)] for k in range(2)] for j in range(2)]
                for i in range(2)
            ]
        )
        tn = self.tone(key, base, var)
        ph = [6.283 * h01(*key, 99 + i) for i in range(6)]
        for f in range(0, len(faces), 2):
            sg = 1.0 if faces[f] == "+" else -1.0
            k = "xyz".index(faces[f + 1])
            i, j = {0: (2, 1), 1: (0, 2), 2: (0, 1)}[k]
            la, lb = (self._bl(2 * hs[t], r, step) - hs[t] for t in (i, j))
            A, B = np.meshgrid(la, lb)
            p = np.zeros(A.shape + (3,))
            p[..., i] = A
            p[..., j] = B
            p[..., k] = sg * hs[k]
            inn = np.clip(p, -(hs - r), hs - r)
            n = p - inn
            n /= np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-9)
            p = inn + n * r
            p = p + n * (
                fat * (np.sin(p[..., 0:1] * 2.1 + ph[0]) * np.sin(p[..., 1:2] * 2.6 + ph[1]) + 0.6 * np.sin(p[..., 2:3] * 3.1 + ph[2] + p[..., 0:1]))
            )
            t = np.clip(p / hs / 2 + 0.5, 0, 1)
            W = 0
            for a in range(2):
                for b in range(2):
                    for d in range(2):
                        W = (
                            W
                            + (
                                (t[..., 0:1] if a else 1 - t[..., 0:1])
                                * (t[..., 1:2] if b else 1 - t[..., 1:2])
                                * (t[..., 2:3] if d else 1 - t[..., 2:3])
                            )
                            * jit[a, b, d]
                        )
            p = p + W
            st = self.pick(size[i] / size[j], key + (f,))
            u0, v0, du, dv = st["uv"]
            mu, mv = 0.07, 0.09
            U = (A + hs[i]) / (2 * hs[i])
            V = (B + hs[j]) / (2 * hs[j])
            U = 1 - U if h01(*key, 98, f) < 0.5 else U
            P3 = np.asarray(c) + p.reshape(-1, 3) @ ax
            N3 = n.reshape(-1, 3) @ ax
            UV = np.stack([u0 + (mu + U.ravel() * (1 - 2 * mu)) * du, v0 + (mv + V.ravel() * (1 - 2 * mv)) * dv], 1)
            ny, nx = A.shape
            a = (np.arange(ny - 1)[:, None] * nx + np.arange(nx - 1)).ravel()
            T = np.concatenate([np.stack([a, a + 1, a + nx + 1], 1), np.stack([a, a + nx + 1, a + nx], 1)])
            self.push(P3, N3, UV, np.broadcast_to(tn, P3.shape).copy(), T)
        self.count += 1

    @staticmethod
    def _bl(L, r, step):
        n = max(1, round((L - 2 * r) / step))
        return np.r_[0.0, 0.3 * r, 0.62 * r, np.linspace(r, L - r, n + 1), L - 0.62 * r, L - 0.3 * r, L]

    def mesh(self):
        return np.concatenate(self.P), np.concatenate(self.T), np.concatenate(self.N), np.concatenate(self.UV), np.concatenate(self.C)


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
