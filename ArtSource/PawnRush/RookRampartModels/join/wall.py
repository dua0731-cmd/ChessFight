"""The rule that makes long walls out of ONE generated slice of wall: pull its seams straight, take it apart along them, lay its stones on and on.

A slice has, from the ground up: a foot roll, some courses of blocks, a collar roll, merlons. Every stone in the finished wall is a stone of the generated
slice, whole and in its own size; the rule only chooses which one comes next. No stone is drawn, stretched to fill or cut in sight.
"""

import numpy as np
import seams as Q
import soup as S
from colour import LUM
from ground import linear

PX = 0.01
SEAM = -0.4  # how deep the seams between a wall's blocks go, whose faces lie at -0.28 (prepare.FACE)


def bend(s, at, to):
    """heights: at = one curve for every seam (functions of x), to = its height afterwards"""

    def f(p):
        a = np.stack([c(p[:, 0]) for c in at], 1)
        y, q = p[:, 1], p.copy()
        k = np.clip((y[:, None] >= a).sum(1) - 1, 0, len(at) - 2)
        i = np.arange(len(p))
        lo, hi = a[i, k], a[i, k + 1]
        t = (y - lo) / (hi - lo)
        T = np.asarray(to, float)
        q[:, 1] = T[k] + t * (T[k + 1] - T[k])
        return q

    return s.moved(f)


def flat(s, D, x, y, rows, at=0.0):
    """take a lean and a slow bow out of the front: the middle of the stones' faces between the heights rows[0] and rows[1] comes to lie at z = at"""
    X, Y = np.meshgrid(x, y)
    k = np.isfinite(D) & (Y > rows[0]) & (Y < rows[1])
    X, Y, Z = X[k], Y[k], D[k]
    A = lambda X, Y: np.stack([np.ones_like(X), X, X * X, Y], 1)  # noqa: E731
    w = np.ones(len(Z), bool)
    for _ in range(6):
        c = np.linalg.lstsq(A(X[w], Y[w]), Z[w], rcond=None)[0]
        r = Z - A(X, Y) @ c
        w = np.abs(r - np.median(r)) < 0.035
    m = np.median(r[w])

    def f(p):
        q = p.copy()
        q[:, 2] = p[:, 2] - A(p[:, 0], np.clip(p[:, 1], rows[0], rows[1])) @ c - m + at
        return q

    return s.moved(f)


class Run:
    """a row of stones side by side: soup from y 0 up, joints = x of every place where it may be cut. many: how many triangles each stone has, one stone
    after the other, if they are closed by themselves (net.py) and need no cut"""

    def __init__(self, s, joints, name, many=None):
        self.s, self.joints, self.name, self.many = s, np.asarray(joints, float), name, many

    def turned(self):
        s, many = self.s.mirrored(), self.many
        if many is not None:
            at = np.r_[0, np.cumsum(many)]
            s, many = s.pick(np.concatenate([np.arange(at[k], at[k + 1]) for k in range(len(many))[::-1]])), many[::-1]
        return Run(s, -self.joints[::-1], self.name + "'", many)

    def stones(self, a, b):
        if self.many is None:
            return self.s.slab(0, self.joints[a], self.joints[b])
        at = np.r_[0, np.cumsum(self.many)]
        return self.s.pick(slice(at[a], at[b]))


def row(s, y0, y1, name, least=0.012, apart=0.6, r=0.14, given=None):
    """the stones of a slice (seams level) between two heights, their upright seams pulled straight"""
    t = s.slab(1, y0, y1)
    D, x, y = S.front(t, PX)
    m = max(2, int(0.12 * len(y)))
    face = np.where(np.isfinite(D[m:-m]), D[m:-m], np.nan)
    J = Q.joints(D[m:-m], int(r / PX), least, int(apart / PX))[0] if given is None else [int(round((g - x[0]) / PX)) for g in given]
    curves = [x[0] + Q.upright(D, j, int(0.12 / PX), int(r / PX)) * PX for j in J]
    # the slice's own two ends: where its rounded corner lies as deep as a seam does
    deep = np.nanmedian(face) - 0.03
    ok = np.nanmean(face > deep, 0) > 0.5
    ends = x[np.where(ok)[0][[0, -1]]]
    at = [np.full(len(y), ends[0])] + curves + [np.full(len(y), ends[1])]
    keep = [0] + [k for k in range(1, len(at) - 1) if ends[0] + 0.35 < at[k].mean() < ends[1] - 0.35] + [len(at) - 1]
    at = [at[k] for k in keep]
    to = [c.mean() for c in at]

    def f(p):
        a = np.stack([np.interp(p[:, 1], y[::-1], c[::-1]) for c in at], 1)
        k = np.clip((p[:, :1] >= a).sum(1) - 1, 0, len(at) - 2)
        i, T = np.arange(len(p)), np.asarray(to)
        q = p.copy()
        q[:, 0] = T[k] + (p[:, 0] - a[i, k]) / (a[i, k + 1] - a[i, k]) * (T[k + 1] - T[k])
        q[:, 1] -= y0
        return q

    return Run(t.moved(f), to, name)


def between_grooves(r, roll, r_=0.14, reach=0.12, deep=0.11):
    """what a slice's rows need before they are laid: a slice ends in the building's own corners. A roll's last stone there is a third of a metre short, a
    course's rounds off where a seam should be. -> (the outermost joints moved to real grooves (rolls: past the short stones; courses: as `deep` as the
    seams between two stones), a change of shape that pulls a roll's bent grooves straight, for the far copy as well)"""
    D, x, y = S.front(r.s, PX)
    high = r.s.box()[1][1]
    mid = (y > 0.25 * high) & (y < 0.75 * high)
    J = [float(j) for j in r.joints]
    if not roll:
        z = np.nanmedian(np.where(np.isfinite(D[mid]), D[mid], np.nan), 0)
        on = np.where(z > np.nanmedian(z) - deep)[0]
        return [float(x[on[0]]) - PX / 2, *J[1:-1], float(x[on[-1]]) + PX / 2], lambda p: p
    V = np.median(Q.valley(D[mid], int(r_ / PX), 1), 0)
    for k, a, b in ((0, J[0] + 0.1, J[0] + 0.5), (-1, J[-1] - 0.5, J[-1] - 0.1)):
        i = np.where((x > a) & (x < b))[0]
        J[k] = float(x[i[V[i].argmax()]])
    bent = [x[0] + Q.upright(D, int(round((j - x[0]) / PX)), int(reach / PX), int(r_ / PX)) * PX for j in J]
    clear = (y > 0.1 * high) & (y < 0.9 * high)  # at its upper and lower edge a roll has no groove
    at = [np.interp(y, y[clear][::-1], c[clear][::-1]) for c in bent]
    to = np.array([c[clear].mean() for c in at])

    def f(p):
        a = np.stack([np.interp(p[:, 1], y[::-1], c[::-1]) for c in at], 1)
        q = p.copy()
        off = to - a  # beyond the outermost groove: moved with it
        k = np.clip((p[:, :1] >= a).sum(1) - 1, 0, len(at) - 2)
        i = np.arange(len(p))
        t = np.clip((p[:, 0] - a[i, k]) / (a[i, k + 1] - a[i, k]), 0, 1)
        q[:, 0] += off[i, k] * (1 - t) + off[i, k + 1] * t
        return q

    return to.tolist(), f


def rim(s, far=0.002):
    """which corners (n, 3) lie on an open edge of the soup"""
    p = s.P.reshape(-1, 3)
    _, i = np.unique(np.round(p / far).astype(np.int64), axis=0, return_inverse=True)
    T = i.reshape(-1, 3)
    E = np.concatenate([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]])
    e, c = np.unique(np.sort(E, 1), axis=0, return_counts=True)
    return np.isin(T, e[c == 1])


def envelope(at, z, near=0.03):
    """the edge of a stone as a curve over its length: where it lies at several depths, the one that is nearest to the viewer"""
    o = np.argsort(at)
    at, z = at[o], z[o]
    a, b = np.searchsorted(at, at - near), np.searchsorted(at, at + near, side="right")
    z = np.array([z[i:j].max() for i, j in zip(a, b)])
    return lambda q: np.interp(q, at, z)


def shade(pics, like=0.4, wide=9):
    """a place (u, v) of a wall's pictures that is evenly as dark as a seam, `like` against its stones, and level: the colour of what lies flat in a seam"""
    from scipy.ndimage import maximum_filter, minimum_filter

    light = linear(pics[0]) @ LUM
    k = light / np.median(light[light > 0.004])
    j = len(k) // len(pics[1])
    level = np.repeat(np.repeat(pics[1][..., 2] / 255.0, j, 0), j, 1)
    i = np.argmax(np.minimum(minimum_filter(k, wide) - like, like - maximum_filter(k, wide)) + minimum_filter(level, wide))
    y, x = np.unravel_index(i, k.shape)
    return np.float32([(x + 0.5) / k.shape[1], 1 - (y + 0.5) / k.shape[0]])


def seated(r, high, dark, seam=SEAM, reach=0.14):
    """a row of blocks, `high` high, taken apart at its joints, the edge of every stone in one plane. In the generated slice the seams go between a hand and
    half a metre deep, each in its own way: where the rules put two stones side by side that were no neighbours there, one looked through between them, and
    every seam was a ragged black line. dark: shade(), for the crossings"""
    out = []
    for a, b in zip(r.joints, r.joints[1:]):
        t = r.s.slab(0, a, b)
        P = t.P.reshape(-1, 3).astype(np.float64)
        x, y, z = P.T
        low, top = (rim(t).reshape(-1) & (np.abs(y - h) < 0.03) for h in (0, high))
        left, right = np.abs(x - a) < 1e-4, np.abs(x - b) < 1e-4
        pull = np.zeros(len(P))
        for on, along, away in ((left, y, x - a), (right, y, b - x), (low, x, y), (top, x, high - y)):
            u = np.clip(away / reach, 0, 1)
            pull = np.minimum(pull, np.minimum(seam - envelope(along[on], z[on])(along), 0) * (1 - u * u * (3 - 2 * u)))
        P[:, 2] = np.where(left | right | low | top, seam, np.maximum(z + pull, seam))
        P[left, 0], P[right, 0], P[low, 1], P[top, 1] = a, b, 0, high
        P = P.reshape(-1, 3, 3)
        flat = (P[:, :, 2] < seam + 1e-6).all(1)[:, None, None]  # what was deeper lies flat in the seam now and has no longer the light of a steep side
        out.append(S.Soup(P.astype(np.float32), np.where(flat, np.float32([0, 0, 1]), t.N), np.where(flat, dark, t.UV).astype(np.float32)))
    s = S.Soup(*(np.concatenate([getattr(t, k) for t in out]) for k in ("P", "N", "UV")))
    return Run(s, r.joints, r.name, [len(t) for t in out])


def lay(runs, x0, x1, below=(), used=(), rng=None, gap=0.32, again=8.0, tries=400, whole=False):
    """stones from x0 to x1: [(run, first joint, last joint, dx)], and the x of all their joints. below: the joints of the row under it, which no joint
    may come near; used: [(stone, x)] of the rows near by: no stone is seen twice within `again` metres"""
    rng = rng or np.random.default_rng(0)
    out, J, mine, x = [], [], [], x0 - (0.0 if whole else rng.uniform(0, 1.5))
    below = np.asarray(sorted(below))
    J.append(x)
    while x < x1:
        best = None
        for _ in range(tries):
            r = runs[rng.integers(len(runs))]
            a = int(rng.integers(len(r.joints) - 1))
            b = min(len(r.joints) - 1, a + int(rng.integers(1, 4)))
            at = r.joints[a + 1 : b + 1] - r.joints[a] + x
            near = np.abs(below[None] - at[:, None]).min() if len(below) else 9.0
            mid = (r.joints[a:b] + r.joints[a + 1 : b + 1]) / 2 - r.joints[a] + x
            names = [(r.name.rstrip("'"), k if not r.name.endswith("'") else len(r.joints) - 2 - k) for k in range(a, b)]
            twice = min([abs(m - u) for n, m in zip(names, mid) for q, u in list(used) + mine if q == n] or [99.0])
            score = min(near / gap, 1) * 3 + min(twice / again, 1) * 3 + 0.15 * (b - a) + 0.3 * rng.random()
            if best is None or score > best[0]:
                best = (score, r, a, b, at, list(zip(names, mid)))
        _, r, a, b, at, stones = best
        out.append((r, a, b, x - r.joints[a]))
        J += list(at)
        mine += stones
        x = at[-1]
    return out, J, mine


def build(rows, x0, x1):
    """one soup of all rows [(laid, height)], ends cut square at x0 and x1"""
    parts = []
    for laid, h in rows:
        for r, a, b, dx in laid:
            t = r.stones(a, b)
            t.P = t.P + np.array([dx, h, 0], np.float32)
            parts.append(t)
    s = parts[0]
    for t in parts[1:]:
        s = s + t
    return s.slab(0, x0, x1)
