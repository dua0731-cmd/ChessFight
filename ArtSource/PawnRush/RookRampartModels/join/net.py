"""The merlons, the rolls' stones, the towers' crowns and the far blocks once more, as an even net laid over the generated wall and tower themselves.

A light copy (light.lighten) spends its few triangles on the slow waves of a stone's face and cuts its round edges to corners. Its normal picture hides that on
the face, but not at the outline, and a runner passes these stones at arm's length. Here the lines of the net lie close together where a stone is round and far
apart where it is flat. Every point of it lies on the generated stone, its colour is the generated one's, looked up in the light copy's picture: fewer triangles
than before, round edges, and no normal picture needed (light.FAR). Only the bottom of the groove between two stones of a roll, where the bake left torn
streaks, is drawn on evenly from a hand's breadth beside it.
"""

import light as L
import numpy as np
import soup as S
import wall as W

MERLON, MIDST = 2.44, -0.73  # build.py's: how long a merlon is, z where its two halves meet
FOOT = -0.06  # the height at which a merlon's net begins: under the grooves of the stones it stands on
RIM = 0.2  # about how round a merlon's edges are
HIGH = dict(foot=1.08, collar=0.72)  # the rolls
COURSE, FACE = 1.28, -0.28  # how high a block is, where its face lies
EDGE = (0.0, 0.03, 0.11)  # a block's far copy: how far from its joint the lines of its round edge lie
LID, HANG = 0.12, 0.27  # a flat stone: how round its edges are, how far down its sides go
CRACK, TOE = 5e-4, 3e-3  # a stone ends a little before its joint, but deep in the groove a little behind it: nobody sees through between two
ALL = ("top", "front", "back", "right", "left")
AXIS = dict(collar=(0.36, -0.40), foot=(0.54, -0.45))  # (y, z) of the line that a roll is round about
TURNS = dict(collar=(-88, 80), foot=(-88, 74))  # from which direction to which (degrees, 0 = to the viewer, 90 = up) its surface goes
BACK = -0.62  # so far its top runs on back, under what lies on it
RING, FLOOR = (4.75, 0.98), 1.8  # a tower's crown: (r, y) of the circle that its ring is round about; where the stones on it begin, inside it
CLEAN, DEEP = 0.07, 0.085  # up to here from a joint the net draws the stone's end itself, so much deeper than there


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-20)


class Surface:
    """the generated piece, asked how far off it a point lies"""

    def __init__(self, dense):
        from scipy.spatial import cKDTree

        P = dense.P.astype(np.float64)
        f = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
        k = np.linalg.norm(f, axis=1) > 1e-12
        self.P, self.n = P[k], unit(f[k])
        self.tree = cKDTree(self.P.mean(1))

    def off(self, q, n, lo, hi, step=0.03, k=12):
        """how far (m, between lo and hi) from the points q along their directions n the outermost surface that faces the same way lies; nan: none"""
        best = np.full(len(q), -np.inf)
        k = min(k, len(self.P))
        d = np.broadcast_to(n[:, None], (len(q), k, 3))
        for at in np.arange(lo, hi + step, step):
            _, i = self.tree.query(q + n * at, k=k)
            a, e, f = self.P[i, 0], self.P[i, 1] - self.P[i, 0], self.P[i, 2] - self.P[i, 0]
            h = np.cross(d, f)
            det = (e * h).sum(2)
            det = np.where(np.abs(det) < 1e-14, 1e-14, det)
            o = q[:, None] - a
            u = (o * h).sum(2) / det
            w = np.cross(o, e)
            v, t = (d * w).sum(2) / det, (f * w).sum(2) / det
            ok = (u > -0.02) & (v > -0.02) & (u + v < 1.02) & (t >= lo) & (t <= hi) & ((self.n[i] * d).sum(2) > 0.2)
            best = np.maximum(best, np.where(ok, t, -np.inf).max(1))
        return np.where(np.isfinite(best), best, np.nan)


class Islands:
    """where the surface of a light piece lies in its picture: every island there is the piece projected along one direction. inner: so many points of the
    picture an island's rim, where the grooves' shade lies, is left out"""

    def __init__(self, s, size=2048, least=300, inner=0):
        from scipy.ndimage import binary_fill_holes, distance_transform_edt, label
        from scipy.sparse import coo_matrix
        from scipy.sparse.csgraph import connected_components

        self.size = size
        uv = np.mod(s.UV.astype(np.float64), 1)
        _, v = np.unique(np.round(uv.reshape(-1, 2) * 1e5).astype(np.int64), axis=0, return_inverse=True)
        v = v.reshape(-1, 3)
        n = v.max() + 1
        _, of = connected_components(coo_matrix((np.ones(2 * len(v)), (np.r_[v[:, 0], v[:, 1]], np.r_[v[:, 1], v[:, 2]])), (n, n)), directed=False)
        of = of[v[:, 0]]
        f = np.cross(s.P[:, 1] - s.P[:, 0], s.P[:, 2] - s.P[:, 0]).astype(np.float64)
        self.maps = []
        for k in np.unique(of):
            t = of == k
            px = uv[t] * size
            mean = s.P[t].reshape(-1, 3).mean(0).astype(np.float64)
            X = np.linalg.lstsq(np.concatenate([s.P[t].reshape(-1, 3) - mean, np.ones((3 * t.sum(), 1))], 1), px.reshape(-1, 2), rcond=1e-4)[0]
            lo = np.floor(px.reshape(-1, 2).min(0)).astype(int) - 24
            w, h = np.ceil(px.reshape(-1, 2).max(0)).astype(int) + 24 - lo
            on = np.zeros((h, w), bool)
            for q in px - lo:
                a, b = np.floor(q.min(0)).astype(int), np.ceil(q.max(0)).astype(int) + 1
                x, y = np.meshgrid(np.arange(a[0], b[0]) + 0.5, np.arange(a[1], b[1]) + 0.5)
                e, g = q[1] - q[0], q[2] - q[0]
                det = e[0] * g[1] - e[1] * g[0]
                if abs(det) < 1e-9:
                    continue
                i, j = ((x - q[0, 0]) * g[1] - (y - q[0, 1]) * g[0]) / det, ((y - q[0, 1]) * e[0] - (x - q[0, 0]) * e[1]) / det
                on[a[1] : b[1], a[0] : b[0]] |= (i >= -0.01) & (j >= -0.01) & (i + j <= 1.01)
            if on.sum() < least:
                continue
            holes, n = label(binary_fill_holes(on) & ~on)
            on |= np.isin(holes, 1 + np.flatnonzero(np.bincount(holes.ravel(), minlength=n + 1)[1:] < 400))
            many = int(on.sum())
            if inner:
                deep = distance_transform_edt(on)
                on = deep > min(inner, 0.5 * deep.max())
            out, near = distance_transform_edt(~on, return_indices=True)
            self.maps.append(dict(mean=mean, X=X, lo=lo, out=out, near=near, way=unit(f[t].sum(0)), size=many))

    def __call__(self, P, N, group=None, least=0):
        """P (n, 3, 3): triangles, N (n, 3): where they look -> UV, each triangle in the island that shows it best, no corner of it outside that island.
        group (n,): triangles that stay together in one island, so that no saw teeth appear where two islands differ in colour. least: no smaller islands"""
        n, h = len(P), self.size
        group = np.arange(n) if group is None else np.unique(group, return_inverse=True)[1]
        many = np.bincount(group)
        cost, all_ = [], []
        maps = [m for m in self.maps if m["size"] >= least]
        for m in maps:
            q = np.concatenate([P.reshape(-1, 3) - m["mean"], np.ones((3 * n, 1))], 1) @ m["X"] - m["lo"]
            H, w = m["out"].shape
            x, y = q[:, 0].astype(int).clip(0, w - 1), q[:, 1].astype(int).clip(0, H - 1)
            far = m["out"][y, x] + np.maximum(np.abs(q - np.stack([x + 0.5, y + 0.5], 1)).max(1) - 1, 0)
            j, i = m["near"][:, y, x]
            q = np.where((far > 1.5)[:, None], np.stack([i + 0.5, j + 0.5], 1), q)
            all_.append((q + m["lo"]).reshape(n, 3, 2) / h)
            cost.append(np.bincount(group, 1 - (N * m["way"]).sum(1) + 0.02 * far.reshape(n, 3).mean(1)) / many)
        best = np.argmin(cost, 0)[group]
        return np.stack(all_)[best, np.arange(n)].astype(np.float32)


def filled(t, near):
    """the places where no surface was found take the mean of what was found at the nearest others. near (n, 3): where the points lie"""
    from scipy.spatial import cKDTree

    k = np.isfinite(t)
    if k.all():
        return t
    d, i = cKDTree(near[k]).query(near[~k], k=3)
    w = 1 / (d + 1e-3)
    out = t.copy()
    out[~k] = (t[k][i] * w).sum(1) / w.sum(1)
    return out


def facing(T):
    return unit(np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]))


def together(soups):
    return S.Soup(*(np.concatenate([getattr(s, k) for s in soups]) for k in ("P", "N", "UV")))


def quads(I, turned=False):
    """a net of point numbers (rows, columns) -> its triangles, each four points cut along the diagonal that starts at the first"""
    a, b, c, d = I[:-1, :-1].ravel(), I[:-1, 1:].ravel(), I[1:, 1:].ravel(), I[1:, :-1].ravel()
    t = np.concatenate([np.stack([a, b, c], 1), np.stack([a, c, d], 1)])
    return t[:, ::-1] if turned else t


def cage(X, Y, Z, faces):
    """an even net over the sides of a box, open where no face is named. X, Y, Z: the net's lines, rising -> (points, triangles, the face of each)"""
    x0, x1, z0, z1, y1 = X[0], X[-1], Z[0], Z[-1], Y[-1]
    made = dict(
        front=(X, Y, lambda u, v: (u, v, z1), False),
        back=(X[::-1], Y, lambda u, v: (u, v, z0), False),
        top=(X, Z[::-1], lambda u, v: (u, y1, v), False),
        right=(Z[::-1], Y, lambda u, v: (x1, v, u), False),
        left=(Z, Y, lambda u, v: (x0, v, u), False),
    )
    pts, tri, of = [], [], []
    for i, f in enumerate(faces):
        u, v, make, turned = made[f]
        tri.append(quads(np.arange(len(u) * len(v)).reshape(len(v), len(u)) + sum(map(len, pts)), turned))
        pts.append(np.array([make(a, b) for b in v for a in u], float))
        of.append(np.full(len(tri[-1]), i))
    return np.concatenate(pts), np.concatenate(tri), np.concatenate(of)


def lines(lo, hi, rim, steps, mids):
    """the net's lines from lo to hi: close together in the two round rims, `mids` between them"""
    e = rim * (1 - np.tan(np.pi / 4 * np.arange(steps, -1, -1) / steps))
    return np.r_[lo + e, np.linspace(lo + rim, hi - rim, mids + 2)[1:-1], hi - e[::-1]]


def merlon(surface, islands, steps=3, mids=1):
    """one merlon, MERLON long, its two halves alike, open below. steps: into how many parts half of a round edge is cut; mids: the lines across the middle
    of its faces"""
    q = surface.P.reshape(-1, 3)
    p = q[(q[:, 1] > 0.45) & (q[:, 1] < 1.1) & (q[:, 2] > MIDST + 0.02)]
    a, b = np.percentile(p[:, 0], [0.2, 99.8])
    front = np.percentile(p[:, 2], 99.5)
    top = np.percentile(q[(np.abs(q[:, 0]) < 0.8) & (q[:, 2] > MIDST + 0.02), 1], 99.5)
    Y = np.r_[FOOT, 0.3, lines(0.3 - RIM, top, RIM, steps, mids)[steps + 1 :]]  # its lower edge is no edge
    Z = np.r_[MIDST, lines(front - 2 * RIM, front, RIM, steps, 0)[steps + 1 :]]
    P, t, _ = cage(lines(a, b, RIM, steps, mids), Y, Z, ("front", "top", "right", "left"))
    c = np.clip(P, [a + RIM, -9, -9], [b - RIM, top - RIM, front - RIM])
    n = unit(P - c)
    P = c + RIM * n
    ask = P.copy()  # where the two halves meet and at the foot the generated one has no surface of its own
    ask[:, 2] = np.maximum(ask[:, 2], MIDST + 0.06)
    ask[:, 1] = np.maximum(ask[:, 1], 0.3)
    P = P + n * filled(surface.off(ask, n, -0.12, 0.12), ask)[:, None]
    P[:, 0] = (P[:, 0] - (a + b) / 2) * MERLON / (b - a)
    k = np.array([1, 1, -1.0])
    T = P[t]
    uv = islands(T * [(b - a) / MERLON, 1, 1] + [(a + b) / 2, 0, 0], facing(T))
    T = np.concatenate([T, (T * k + [0, 0, 2 * MIDST])[:, ::-1]]).astype(np.float32)
    return S.Soup(T, S.smooth_normals(T, 180), np.concatenate([uv, uv[:, ::-1]]) + np.float32([L.FAR, 0]))


def blocks(surface, run, islands):
    """a course's stones for their far copies: a flat face with two strips round it. Thinned out of the light ones (light.half) every stone had lost another
    piece of its round edges: all the seams of a far wall stood askew (12-25)"""
    e, soups = np.array(EDGE), []
    n = 2 * len(e)
    i, j = np.divmod(np.arange(n * n).reshape(n, n)[:-1, :-1].ravel(), n)
    a, b, c, d = (i * n + j, i * n + j + 1, (i + 1) * n + j + 1, (i + 1) * n + j)
    turn = ((i < len(e) - 1) != (j < len(e) - 1))[:, None]  # at a corner every triangle has a point on the stone itself, not three in the seam
    t = np.concatenate([np.where(turn, np.stack([a, b, d], 1), np.stack([a, b, c], 1)), np.where(turn, np.stack([b, c, d], 1), np.stack([a, c, d], 1))])
    for x0, x1 in zip(run.joints, run.joints[1:]):
        X, Y = np.meshgrid(np.r_[x0 + e, x1 - e[::-1]], np.r_[e, COURSE - e[::-1]])
        P = np.stack([X.ravel(), Y.ravel(), np.full(n * n, FACE)], 1)
        edge = (np.abs(P[:, 0] - (x0 + x1) / 2) > (x1 - x0) / 2 - 1e-6) | (np.abs(P[:, 1] - COURSE / 2) > COURSE / 2 - 1e-6)
        z = np.full(n * n, np.nan)
        z[~edge] = surface.off(P[~edge], np.broadcast_to([0, 0, 1.0], (sum(~edge), 3)), -0.15, 0.1)
        P[:, 2] += np.where(edge, W.SEAM - FACE, filled(z, P).clip(0.75 * (W.SEAM - FACE)))  # a wide groove takes nothing off the stone's own round edge
        P[:, 0] = P[:, 0].clip(x0 + 3e-5, x1 - 3e-5)  # no corner of it lies on the next stone's side of the joint
        T = P[t]
        uv = islands(T, np.broadcast_to([0, 0, 1.0], (len(T), 3)), np.zeros(len(T), int))
        T = T.astype(np.float32)
        soups.append(S.Soup(T, S.smooth_normals(T, 180), uv + np.float32([L.FAR, 0])))
    return W.Run(together(soups), run.joints, run.name, [len(s) for s in soups])


def lids(surface, run, islands, near=True):
    """a course's stones as flat stones that lie on something: x along the row, y up (their tops about 0), z from 0 back to -COURSE. Each keeps its length and
    the soft waves of its face; its edges are round. They stand out over the rolls: a runner at the wall's foot looks up at their undersides"""
    soups = []
    for x0, x1 in zip(run.joints, run.joints[1:]):
        steps, mids = (2, 1) if near else (1, 0)
        X, Y, Z = lines(x0, x1, LID, steps, mids), np.r_[-HANG, lines(-2 * LID, 0, LID, steps, 0)[steps + 1 :]], lines(-COURSE, 0, LID, steps, mids // 2)
        P, t, of = cage(X, Y, Z, ALL)
        c = np.clip(P, [x0 + LID, -9, LID - COURSE], [x1 - LID, -LID, -LID])
        n = unit(P - c)
        P = c + LID * n
        side = np.zeros(len(P), int)
        side[t] = of[:, None]  # each point belongs to one face
        round_ = n[:, 0] ** 2 / np.maximum(n[:, 0] ** 2 + n[:, 2] ** 2, 1e-12)
        look = wrapped(P, -P[:, 1], np.where(side == ALL.index("top"), round_, side >= ALL.index("right")), x0, x1)
        face = np.stack([P[:, 0].clip(x0 + 0.1, x1 - 0.1), -P[:, 2].clip(0.1 - COURSE, -0.1), np.full(len(P), FACE)], 1)  # the same place on the wall
        off = filled(surface.off(face, np.broadcast_to([0, 0, 1.0], P.shape), -0.1, 0.1), face)
        P[:, 1] += off * n[:, 1].clip(0, 1)
        toe = np.where(P[:, 1] < 0.01 - HANG, -TOE, CRACK)
        P[:, 0] = P[:, 0].clip(x0 + toe, x1 - toe) + np.where(P[:, 0] < x0 + 1e-6, np.minimum(toe, 0), np.where(P[:, 0] > x1 - 1e-6, np.maximum(-toe, 0), 0))
        T = P[t].astype(np.float32)
        low = beneath(P, len(X), len(Y), len(Z))
        q = low.reshape(-1, 3)
        under = wrapped(q, HANG + 2 * np.minimum(-q[:, 2], COURSE + q[:, 2]), 0, x0, x1).reshape(low.shape)  # the picture runs on: HANG, and so far in again
        ask = np.concatenate([look[t] + [0, 0, 1] * off[t][:, :, None], under])
        uv = islands(ask, np.broadcast_to([0, 0, 1.0], (len(ask), 3)), np.zeros(len(ask), int))
        T = np.concatenate([T, low])
        N = np.concatenate([S.smooth_normals(T[: len(t)], 180), np.broadcast_to(np.float32([0, -1, 0]), low.shape)])
        soups.append(S.Soup(T, N.astype(np.float32), uv.astype(np.float32) + np.float32([L.FAR, 0])))
    return W.Run(together(soups), run.joints, run.name, [len(s) for s in soups])


def wrapped(P, down, ends, x0, x1):
    """points of a flat stone -> the places of the block's face whose picture they show. The picture lies on the top, 0.1 m inside the face's rims, and is
    folded back over the edges, so that it runs on down the sides undistorted. down: how far below the top a point is, ends: which share of that lies round
    the stone's ends, the rest round its front or back"""
    at = []
    for p, size, d in ((P[:, 0] - x0, x1 - x0, down * ends), (-P[:, 2], COURSE, down * (1 - ends))):
        a = 0.1 + np.abs(np.minimum(p, size - p) - d) * (1 - 0.2 / size)
        at.append(np.where(p < size / 2, a, size - a))
    return np.stack([at[0] + x0, at[1], np.full(len(P), FACE)], 1)


def beneath(P, nx, ny, nz):
    """the underside of a flat stone whose net (cage of ALL) has nx, ny, nz lines"""
    at = nx * nz  # after the top's points come the front's, the back's, the right side's, the left side's, each from its lower edge up
    front, right, left = P[at : at + nx], P[at + 2 * nx * ny :][:nz], P[at + (2 * nx + nz) * ny :][:nz]
    ends = [e * [1, 1, 0] + [0, 0, -COURSE / 2] for e in (left[nz // 2], right[nz // 2])]  # one half; the other is its mirror image
    rim = np.concatenate([ends[:1], left[left[:, 2] > -COURSE / 2], front, right[right[:, 2] > -COURSE / 2], ends[1:]])
    rim = rim[np.r_[True, np.linalg.norm(np.diff(rim, axis=0), axis=1) > 1e-4]]
    T = np.stack([np.broadcast_to((ends[0] + ends[1]) / 2, (len(rim) - 1, 3)), rim[:-1], rim[1:]], 1)
    T = T if facing(T)[:, 1].sum() < 0 else T[:, ::-1]
    return np.concatenate([T, (T * [1, 1, -1] - [0, 0, COURSE])[:, ::-1]]).astype(np.float32)


def roll(surface, run, islands, kind, near=True):
    """a row's round stones (Run), every one of them ending round and closed in the groove"""
    (cy, cz), (a0, a1) = AXIS[kind], TURNS[kind]
    phi = np.radians(np.linspace(a0, a1, 10 if near else 6))
    way = np.stack([phi * 0, np.sin(phi), np.cos(phi)], 1)
    ends = np.array([0.0, 0.013, 0.035, CLEAN, 0.15, 0.32] if near else [0.0, 0.03, 0.14])
    own = np.maximum(ends, CLEAN)
    dip = DEEP * (1 - np.sqrt(1 - (1 - np.minimum(ends / CLEAN, 1)) ** 2))
    soups = []
    for x0, x1 in zip(run.joints, run.joints[1:]):
        inner = np.linspace(x0 + ends[-1], x1 - ends[-1], 2 + int((x1 - x0 - 2 * ends[-1]) / 1.0) if near else 2)[1:-1]
        x = np.r_[x0 + ends, inner, x1 - ends[::-1]]
        x[[0, -1]] += CRACK, -CRACK
        ask = np.r_[x0 + own, inner, x1 - own[::-1]]
        less = np.r_[dip, inner * 0, dip[::-1]]
        q = np.stack([np.repeat(ask, len(phi)), np.full(len(ask) * len(phi), cy), np.full(len(ask) * len(phi), cz)], 1)
        n = np.tile(way, (len(ask), 1))
        r = filled(surface.off(q, n, 0.25, 0.75), np.stack([q[:, 0], np.tile(phi, len(ask)) * 2, q[:, 2]], 1)).reshape(len(ask), len(phi))
        at = lambda r, x: np.stack([np.repeat(x, len(phi)), (cy + r * way[:, 1]).ravel(), (cz + r * way[:, 2]).ravel()], 1)  # noqa: E731
        told = at(r, ask)
        P = at(r - less[:, None], x)
        P[:, 1] = P[:, 1].clip(0, HIGH[kind])
        t = quads(np.arange(len(P)).reshape(len(x), len(phi)), True)
        middle = np.stack([np.zeros(len(t)), P[t].mean(1)[:, 1] - cy, P[t].mean(1)[:, 2] - cz], 1)
        cells = np.tile(np.tile(np.arange(len(phi) - 1), len(x) - 1), 2)  # quads() gives the first halves of all cells, then the second
        uv = islands(told[t], unit(middle), cells)
        T = P[t]
        assert ((facing(T) * middle).sum(1) > -0.2).mean() > 0.99, "the net stands inside out"
        brim = np.stack([P[len(phi) - 1 :: len(phi)], P[len(phi) - 1 :: len(phi)] * [1, 1, 0] + [0, 0, BACK]], 1)
        T = np.concatenate([T, brim.reshape(-1, 3)[quads(np.arange(2 * len(x)).reshape(len(x), 2), True)]])
        # the two ends, closed behind the groove
        last = []
        for i, side in ((0, -1), (len(x) - 1, 1)):
            rim = P[i * len(phi) : (i + 1) * len(phi)]
            c = np.array([[(x0, x1)[side > 0] + side * TOE, cy, cz]])
            f = np.stack([np.repeat(c, len(phi) - 1, 0), rim[:-1], rim[1:]], 1)
            last.append(f if np.cross(f[:, 1] - f[:, 0], f[:, 2] - f[:, 0])[:, 0].sum() * side > 0 else f[:, ::-1])
        spot = uv[np.argmin(np.linalg.norm(T[: len(t)].mean(1) - [(x0 + x1) / 2, cy, cz + 0.45], axis=1))].mean(0)
        E = np.concatenate(last)
        N = S.smooth_normals(T, 180)
        uv = np.concatenate([uv, np.broadcast_to(spot, (len(T) + len(E) - len(t), 3, 2))])
        T = np.concatenate([T, E]).astype(np.float32)
        N = np.concatenate([N, np.repeat(facing(E)[:, None], 3, 1).astype(np.float32)])
        soups.append(S.Soup(T, N, uv.astype(np.float32) + np.float32([L.FAR, 0])))
    return W.Run(together(soups), run.joints, run.name, [len(s) for s in soups])


def polar(a, y, r):
    """points of a tower: the angle a round its axis (0 = toward the viewer), the height y, r from the axis"""
    return np.stack(np.broadcast_arrays(np.sin(a) * r, y, np.cos(a) * r), -1)


def arcs(on):
    """a circle's bins that are taken -> their runs as angles (from, to; from the seam at the back on, `to` may lie behind it)"""
    n = len(on)
    first = int(np.flatnonzero(~on)[0])
    e = np.flatnonzero(np.diff(np.r_[0, np.roll(on, -first).astype(int), 0]))
    return [((first + a) / n * 2 * np.pi - np.pi, (first + b) / n * 2 * np.pi - np.pi) for a, b in zip(e[::2], e[1::2])]


def block(surface, a0, a1, r0, r1, top, rim, steps, mids, low):
    """a stone of a tower's crown, bent round the axis: a box from the angle a0 to a1, from r0 to r1, from FLOOR up to `top`, `rim` round. low: under this height
    the generated one has no surface of its own"""
    R, a = (r0 + r1) / 2, (a0 + a1) / 2
    w, d = (a1 - a0) / 2 * R, (r1 - r0) / 2
    P, t, of = cage(lines(-w, w, rim, steps, mids), np.r_[FLOOR, lines(top - 2 * rim, top, rim, steps, 0)[steps + 1 :]], lines(-d, d, rim, steps, 0), ALL)
    c = np.clip(P, [rim - w, -9, rim - d], [w - rim, top - rim, d - rim])
    n = unit(P - c)
    P = c + rim * n
    b = a + P[:, 0] / R
    n = n[:, :1] * polar(b + np.pi / 2, 0, 1) + n[:, 1:2] * [0, 1, 0] + n[:, 2:] * polar(b, 0, 1)
    ask = polar(b, np.maximum(P[:, 1], low), R + P[:, 2])
    return polar(b, P[:, 1], R + P[:, 2]) + n * filled(surface.off(ask, n, -0.12, 0.12), ask)[:, None], t, of


def crown(surface, islands, near=True):
    """a tower's crown (its lower edge at y 0): the ring, on it the merlons and the low stones between them, the floor inside"""
    p = surface.P.reshape(-1, 3)
    a, r, y = np.arctan2(p[:, 0], p[:, 2]), np.hypot(p[:, 0], p[:, 2]), p[:, 1]
    k = (y > 2.7) & (y < 3.5) & (r > 3.2)
    spans = arcs(np.bincount(((a[k] + np.pi) / (2 * np.pi) * 720).astype(int) % 720, minlength=720) > 0)
    made = []
    for (a0, a1), (b0, _) in zip(spans, spans[1:] + spans[:1]):
        for u, v, rim, steps in (
            (a0, a1, 0.36, 3 if near else 1),
            (a1, a1 + (b0 - a1) % (2 * np.pi), 0.1, 2 if near else 1),
        ):  # a merlon, the low stone after it
            q = np.abs(np.angle(np.exp(1j * (a - (u + v) / 2)))) < 0.4 * (v - u)
            top = np.percentile(y[q & (r > 4.1) & (r < 4.6)], 99)
            r0, r1 = np.percentile(r[q & (y > top - rim / 4)], [2, 98]) + [-rim / 2, rim / 2]  # its flat top, and half of what its edges are round
            made.append(block(surface, u, v, r0, r1, top, rim, steps, 3 if near else 1, top - (1.4 if rim > 0.1 else 0.15)))
    # the ring, up to the feet of what stands on it
    b, phi = np.linspace(-np.pi, np.pi, 49 if near else 25), np.radians(np.linspace(-96, 66, 10 if near else 6))
    b, f = (q.ravel() for q in np.meshgrid(b, phi, indexing="ij"))
    q, n = polar(b, RING[1], RING[0]), polar(b, 0, 1) * np.cos(f)[:, None] + np.sin(f)[:, None] * [0, 1, 0]
    P = q + n * filled(surface.off(q, n, 0.6, 1.15), q + n)[:, None]
    many = len(phi)
    P[-many:] = P[:many]
    inner = P[many - 1 :: many] * [0, 1, 0] + polar(b[::many], 0, r0 + 0.2)  # it runs on under what stands on it
    rows = np.concatenate([P.reshape(-1, many, 3), inner[:, None]], 1)
    t = quads(np.arange(rows.shape[0] * rows.shape[1]).reshape(rows.shape[:2]), True)
    ring = len(made)
    made.append((rows.reshape(-1, 3), t, np.arange(len(t)) % (len(t) // 2)))  # quads() gives the first halves of all cells, then the second
    # the floor
    b, out = np.linspace(-np.pi, np.pi, 25 if near else 13), np.r_[1e-3, np.linspace(0, r0 + 0.2, 4 if near else 2)[1:]]
    b, out = (q.ravel() for q in np.meshgrid(b, out, indexing="ij"))
    ask = polar(b, 2.2, out.clip(0.3, r0 - 0.25))
    P = polar(b, 2.2, out) + [0, 1, 0] * filled(surface.off(ask, np.broadcast_to([0, 1.0, 0], ask.shape), -0.3, 0.3), ask)[:, None]
    many = len(b) // (25 if near else 13)
    t = quads(np.arange(len(P)).reshape(-1, many))
    made.append((P, t, np.zeros(len(t), int)))
    soups = []
    for i, (P, t, of) in enumerate(made):
        T = P[t].astype(np.float32)
        k = np.linalg.norm(np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]), axis=1) > 1e-4
        uv = islands(T[k], facing(T[k]), of[k], 30000 if i == ring else 0)  # the ring's own great islands, not what is left beside a merlon's foot
        soups.append(S.Soup(T[k], S.smooth_normals(T[k], 180), uv + np.float32([L.FAR, 0])))
    return together(soups)


def even(parts, dense, shapes):
    """prepare.wall's light parts with their merlons and rolls laid anew, and the blocks as flat stones (lids) -> (those, their far copies and the
    blocks'). dense: the same parts of the generated wall itself; shapes: kind -> what else was done to each of the light rows (prepare.grooved)"""
    near, far = ({k: [] for k in ("foot", "collar", "merlons", "lids")} for _ in range(2))
    far["courses"] = []
    for kind in ("foot", "collar"):
        for run, whole, shape in zip(parts[kind], dense[kind], shapes[kind]):
            surface, islands = Surface(whole.s.moved(shape)), Islands(run.s)
            near[kind].append(roll(surface, run, islands, kind))
            far[kind].append(roll(surface, run, islands, kind, near=False))
    for run, whole in zip(parts["courses"], dense["courses"]):
        surface, islands = Surface(whole.s), Islands(run.s)
        near["lids"].append(lids(surface, run, islands))
        far["lids"].append(lids(surface, run, islands, near=False))
        far["courses"].append(blocks(surface, run, islands))
    for m, whole in zip(parts["merlons"], dense["merlons"]):
        surface, islands = Surface(whole), Islands(m.pick(np.abs(m.P[:, :, 0]).max(1) < MERLON / 2 + 0.06))
        near["merlons"].append(merlon(surface, islands))
        far["merlons"].append(merlon(surface, islands, steps=1, mids=0))
    return near, far
