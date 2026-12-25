"""The whole castle of the rampart walk out of the generated pieces, on the grey box's own numbers (RookRampartBuilder): every wall face, tower and
building as a named soup, for the look pictures (place.py) and for Unity (export.py).

Game frame of the numbers: x east, y up, z north. Frame of the soups: x east, y up, z south (the pieces' own: z toward a viewer who stands in the south).
Stones are laid by wall.lay: whole stones of the generated wall, never stretched to fill a gap by more than a few parts in a hundred.
"""

import arch as A
import numpy as np
import parts as K
import soup as S
import tower as T
import wall as W

FACE, ROLL = -0.28, 0.08  # prepare.py's
FOOT, COURSE, COLLAR, LIP = 1.08, 1.28, 0.72, 0.18  # heights: foot roll, a course, collar roll, the sill's slab over it
SILL, PARAPET, MERLON, PITCH = 1.1, 1.5, 2.44, 4.0
THICK = 10.5
SUNK = 0.1  # how deep the roll inside a parapet stands in the floor
LEAN, TURN = 2.2, 0.3  # where a face that only touches a round tower turns into it, from the tower's middle; how round that corner is
MIDST = -0.73  # z where the two halves of a merlon meet
BEND, ROUND_ON = 0.16, 0.3  # how round a building's corners are; how far a row's last stone runs on past them, so that its own rounded, shaded end is cut away
W1, W2, W3, ROOF, DITCH, BAILEY = 6.0, 14.0, 22.0, 30.0, -6.0, 14.0
OUTER = {  # name: (outer face from, to, first merlon's middle)
    "outer W wing": ((-66.0, 37.5), (-36.0, 16.5), 2.0),
    "outer W": ((-36.0, 16.5), (0.0, 16.5), 0.0),
    "outer E": ((15.0, 16.5), (36.0, 16.5), 1.0),
    "outer E wing": ((36.0, 16.5), (66.0, 37.5), 2.0),
}
MIDDLE = {"middle W": ((-66.0, 76.5), (-17.4, 69.0), 2.0), "middle E": ((17.4, 57.0), (66.0, 70.5), 2.0)}
INNER = {"inner W": ((-63.0, 96.0), (-12.543, 105.461), 2.0), "inner E": ((12.543, 105.461), (63.0, 96.0), 4.5)}  # each runs 2.5 m into the gatehouse
DOOR = (-49.875, -31.875)  # the hoist door in the inner wall: no parapet between these x
BRIDGES = 30.9  # no merlons on the middle wall E west of this x: the siege towers' bridges come down there
TOWERS = [  # x, z, radius, top, foot
    (-36.0, 21.75, 6.3, 11.0, 0.0),
    (36.0, 21.75, 6.3, 11.0, 0.0),
    (-66.0, 42.0, 7.5, 12.0, 0.0),
    (66.0, 42.0, 7.5, 12.0, 0.0),
    (-66.0, 81.0, 7.5, 20.0, 0.0),
    (66.0, 75.0, 7.5, 20.0, 0.0),
    (-63.0, 100.5, 7.5, 28.0, DITCH),
    (63.0, 100.5, 7.5, 28.0, DITCH),
]
GATE = (0.0, 15.0, 4.5, 16.5, 8.4)
GREAT = (-17.4, 17.4, 53.1, 87.9, 15.4, 1.2)  # x0, x1, z0, z1, top of its parapet, how thick that is
GREAT_WAYS = dict(E=(61.5, 65.1), W=(72.3, 75.9))  # its two openings, z
HOUSE = (-15.0, 15.0, 105.0, 123.0)
HOUSE_TOWERS = [(-9.75, 105.0, 6.0, 33.5, DITCH), (9.75, 105.0, 6.0, 33.5, DITCH)]
BANNER = (107.9, 114.1)  # no parapet over the banner, z
GATE_BACK = (1.0, -0.05, 2.3)  # the gate seen from the passage behind it: as HOUSE_GATE
HOUSE_GATE = (1.0, 14.5, 17.94)  # the closed gate in its front: the arch's size against the outer gate's, the heights of its foot and of its springing
KEEP = (147.0, 150.0, 42.4)  # the last wall: z of its front and of its rear, both the grey box's; its walk, 1.6 m under the grey box's top
KEEP_TOWERS = [(-19.0, 147.0, 7.0, 48.5, BAILEY), (19.0, 147.0, 7.0, 48.5, BAILEY)]
KEEP_DOOR = (1.27, 29.95, 33.25)  # as HOUSE_GATE; its way is 6 m wide, as the grey box's door
PROUD = 0.14  # how far an arch stands out before the stones of its wall
HIGH = 1.4  # how large the last wall's parapet is, against the others': as large as its towers' own crowns
BIG = 1.6  # how large the high walls' stones are, against the outer wall's: with small ones a wall of 14 m and more looks like brickwork
BRIDGE = 3.0


def moved(s, x=0.0, y=0.0, z=0.0, k=1.0):
    """k: a change of height about y = 0"""
    return S.Soup(s.P * np.array([1, k, 1], np.float32) + np.array([x, y, z], np.float32), s.N, s.UV)


def larger(s, k):
    """a face laid out k times as small as it is to be: larger stones"""
    return S.Soup(s.P * np.float32(k), s.N, s.UV)


def joined(a):
    a = [s for s in a if s is not None and len(s)]
    return S.Soup(np.concatenate([s.P for s in a]), np.concatenate([s.N for s in a]), np.concatenate([s.UV for s in a])) if a else None


def both(a):
    return a + [r.turned() for r in a]


def opened(s, a, b, y):
    """a face without what stands above the height y between a and b"""
    up = s.cut(1, y, 1)
    return joined([s.cut(1, y, -1), up.cut(0, a, -1), up.cut(0, b, 1)])


def core(lo, hi, uv):
    """a plain box of one stone's colour (one point of the picture) inside a hollow piece, so that a gap shows stone and not the inside"""
    P = np.array([(x, y, z) for x in (lo[0], hi[0]) for y in (lo[1], hi[1]) for z in (lo[2], hi[2])], np.float32)
    quads = [
        ((0, 1, 3, 2), (-1, 0, 0)),
        ((4, 6, 7, 5), (1, 0, 0)),
        ((0, 4, 5, 1), (0, -1, 0)),
        ((2, 3, 7, 6), (0, 1, 0)),
        ((0, 2, 6, 4), (0, 0, -1)),
        ((1, 5, 7, 3), (0, 0, 1)),
    ]
    t = np.array([k for (a, b, c, d), _ in quads for k in ((a, b, c), (a, c, d))])
    n = np.repeat(np.array([n for _, n in quads], np.float32), 2, 0)
    return S.Soup(P[t], np.repeat(n[:, None], 3, 1), np.broadcast_to(np.float32(uv), (12, 3, 2)).copy())


def skirt(s, y0, y1, uv):
    """a shell of stones with a strip of plain stone hanging from its open edges above y0, down to y1, and facing back: where it stands higher than what
    lies behind it there is stone to see, not a slit"""
    P = s.P.reshape(-1, 3)
    _, i = np.unique(np.round(P / 0.001).astype(np.int64), axis=0, return_inverse=True)
    T = np.arange(len(P)).reshape(-1, 3)
    E = np.concatenate([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]])
    _, k, c = np.unique(np.sort(i.reshape(-1)[E], 1), axis=0, return_index=True, return_counts=True)
    E = E[k[c == 1]]
    E = E[(P[E, 1] > y0).all(1)]
    a, b = P[E[:, 0]], P[E[:, 1]]
    c, d = b.copy(), a.copy()
    c[:, 1], d[:, 1] = y1, y1
    v = np.concatenate([np.stack([a, b, c], 1), np.stack([a, c, d], 1)]).astype(np.float32)
    turn = np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0])[:, 2] > 0
    v[turn] = v[turn][:, ::-1]
    N = np.broadcast_to(np.array([0, 0.9, -0.436], np.float32), v.shape).copy()
    return joined([s, S.Soup(v, N, np.broadcast_to(np.float32(uv), (len(v), 3, 2)).copy())])


def bar(line, x0, x1, uv):
    """a plain bar along x, for the inside of a row of stones that is seen from both sides: line = its outline (z, y) from behind over the top to the front"""
    q = np.float32(line)
    d = np.diff(q, axis=0)
    n = np.stack([-d[:, 1], d[:, 0]], 1) / np.hypot(*d.T)[:, None]
    m = np.concatenate([n[:1], n[:-1] + n[1:], n[-1:]])
    m /= np.hypot(*m.T)[:, None]
    at = lambda x, p: np.stack([np.full(len(p), x, np.float32), p[:, 1], p[:, 0]], 1)  # noqa: E731
    P = np.stack([at(x0, q[:-1]), at(x0, q[1:]), at(x1, q[1:]), at(x1, q[:-1])], 1)
    N = np.stack([at(0, m[:-1]), at(0, m[1:]), at(0, m[1:]), at(0, m[:-1])], 1)
    t = np.array([(0, 1, 2), (0, 2, 3)])
    return S.Soup(P[:, t].reshape(-1, 3, 3), N[:, t].reshape(-1, 3, 3), np.broadcast_to(np.float32(uv), (2 * len(d), 3, 2)).copy())


def plain(m):
    """a point of the picture in the middle of a merlon's face: nothing but stone"""
    front = m.N.mean(1)[:, 2] > 0.9
    c = m.P.mean(1)
    i = int(np.argmin(np.where(front, np.hypot(c[:, 0], c[:, 1] - 0.8), 99)))
    return m.UV[i].mean(0)


def sprinkled(m, n=12):
    """points all over a merlon's block, above its sill"""
    b = np.array([(i, j, n - i - j) for i in range(n + 1) for j in range(n + 1 - i)], np.float32) / n
    p = np.einsum("bk,tkc->tbc", b, m.P[np.abs(m.P[:, :, 0]).max(1) < MERLON / 2 + 0.1]).reshape(-1, 3)
    return p[p[:, 1] > LIP + 0.06]


def evened(m, at=None):
    """a merlon out of its front half and the same half turned round behind it: the generated one's halves (its middle was taken out: prepare.wall) are not
    as long as each other. at: where the front half's two sides stand (measured if not given); -> (merlon, at)"""
    a = MIDST + 0.055  # up to here the other half reaches into this one: that goes, and this one's straight sides are drawn on to the middle
    t = K.spread(m.cut(2, a, 1), 2, [a, a + 0.06, 1.0], [MIDST - 0.002, a + 0.06, 1.0])
    if at is None:
        p = sprinkled(t)
        p = p[(p[:, 1] > 0.45) & (p[:, 1] < 1.1), 0]
        at = (float(p.min()), float(p.max()))
    t = K.spread(t, 0, [-PITCH / 2, *at, PITCH / 2], [-PITCH / 2, -MERLON / 2, MERLON / 2, PITCH / 2])
    k = np.array([1, 1, -1], np.float32)
    back = S.Soup((t.P * k + np.array([0, 0, 2 * MIDST], np.float32))[:, ::-1], (t.N * k)[:, ::-1], t.UV[:, ::-1])
    return joined([t, back]), at


def heart(m, inset=0.13):
    """the box that lies `inset` deep inside a merlon wherever one looks at it: measured, because the generated stones are not quite even. -> (lo, hi)"""
    p = sprinkled(m)
    top = np.percentile([q[:, 1].max() for x in np.arange(-0.9, 0.95, 0.15) if len(q := p[np.abs(p[:, 0] - x) < 0.08])], 10)
    rows = [q for y in np.arange(LIP + 0.2, top - 0.2, 0.08) if len(q := p[np.abs(p[:, 1] - y) < 0.04]) > 9]
    side = lambda k, f, w: np.percentile([f(q[:, k]) for q in rows], w)  # noqa: E731
    lo = np.array([side(0, np.min, 90) + inset, 0.0, side(2, np.min, 90) + inset])
    hi = np.array([side(0, np.max, 10) - inset, top - inset, side(2, np.max, 10) - inset])
    return lo, hi


def along(p, q):
    """length and yaw of a face that runs from p to q (seen by who looks at it: left to right)"""
    d = np.array(q, float) - np.array(p, float)
    return float(np.hypot(*d)), float(np.degrees(np.arctan2(-d[1], d[0])))


def stand(s, p, q):
    """a face laid from x 0 along to its place"""
    _, yaw = along(p, q)
    M = S.turn(-yaw).astype(np.float32)
    return S.Soup(s.P @ M.T + np.array([p[0], 0, -p[1]], np.float32), s.N @ M.T, s.UV)


def outline(q):
    """the smallest convex outline round the points q (n, 2), counter-clockwise"""
    q = np.unique(np.round(np.float64(q), 4), axis=0)

    def half(points):
        h = []
        for c in points:
            while len(h) > 1 and (h[-1][0] - h[-2][0]) * (c[1] - h[-2][1]) - (h[-1][1] - h[-2][1]) * (c[0] - h[-2][0]) <= 0:
                h.pop()
            h.append(c)
        return h[:-1]

    return np.array(half(q) + half(q[::-1]))


def capped(s, x, side, uv, e=0.004, axis=0):
    """the flat end of a roll that was cut at x: one piece of plain stone inside the cut's outline (a triangle to every bit of the rim leaves hairlines
    between them). side: 1 = its right end. axis 1: the underside (side -1) of a stone that was cut at the height x"""
    d = s.P[:, :, axis] - (x - side * e)
    k = (d.min(1) < 0) & (d.max(1) > 0)
    P, d = s.P[k], d[k]
    rim = []
    for i, j in ((0, 1), (1, 2), (2, 0)):
        t = d[:, i] / np.where(np.abs(d[:, i] - d[:, j]) < 1e-9, 1e-9, d[:, i] - d[:, j])
        rim.append((P[:, i] + (P[:, j] - P[:, i]) * t[:, None])[(d[:, i] < 0) != (d[:, j] < 0)])
    rim = np.concatenate(rim)
    if not len(rim):
        return None
    u, v = [a for a in range(3) if a != axis]
    q = outline(rim[:, [u, v]])
    c = np.empty((len(q), 3), np.float32)
    c[:, axis], c[:, u], c[:, v] = x - side * e, q[:, 0], q[:, 1]
    i = np.arange(1, len(q) - 1)
    T = np.stack([np.repeat(c[:1], len(i), 0), c[i], c[i + 1]], 1)
    if np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])[:, axis].sum() * side < 0:
        T = T[:, ::-1]
    N = np.broadcast_to(np.eye(3, dtype=np.float32)[axis] * side, T.shape).copy()
    return S.Soup(T.copy(), N, np.broadcast_to(np.float32(uv), (len(T), 3, 2)).copy())


def tucked(s, x, side, deep=0.9):
    """the end of a face taken round a corner into the round tower whose middle lies at x: the line of the face only touches the tower's drum, and two
    faces that touch meet in a ragged line. side: 1 = the right end. All of it lies inside the grey box's own cylinder"""
    if s is None or not side:
        return s
    a, q = x - side * (LEAN + TURN), TURN * np.pi / 2
    at = [-99.0, *np.linspace(0, q, 5), q + deep - TURN]
    out = []
    for lo, hi in zip(at, at[1:]):
        t = s.slab(0, *sorted((a + side * lo, a + side * hi)))
        if len(t) and lo >= 0:
            P, N = t.P.copy(), t.N.copy()
            u = (P[:, :, 0] - a) * side
            w = np.clip(u / TURN, 0, np.pi / 2)
            r, c, d = np.maximum(TURN + P[:, :, 2] - FACE, 0.02), np.cos(w), np.sin(w) * side
            P[:, :, 0], P[:, :, 2] = a + r * d, FACE - TURN + r * c - np.maximum(u - q, 0)
            N[:, :, 0], N[:, :, 2] = t.N[:, :, 0] * c + t.N[:, :, 2] * d, t.N[:, :, 2] * c - t.N[:, :, 0] * d
            t = S.Soup(P.astype(np.float32), N.astype(np.float32), t.UV)
        out.append(t)
    return joined(out)


def rounded(s, x, side):
    """a row of blocks taken round the corner of a building: the last stone runs on round a quarter circle's first half, where the next face's first stone
    meets it. x: where the next face's blocks have their front; side: 1 = the corner is at the right end. The row must reach ROUND_ON past x"""
    m = x - side * BEND
    at = [m - side * 99, m, m + side * BEND * np.pi / 8, m + side * (BEND * np.pi / 4 + 0.012)]  # a finger into the next face's: no crack
    t = joined([s.slab(0, *sorted(e)) for e in zip(at, at[1:])])  # a triangle that ran on from the bend into the face would be shaded as if all of it were bent
    P, N = t.P.copy(), t.N.copy()
    k = (P[:, :, 0] - m) * side > 0
    a = np.where(k, (P[:, :, 0] - m) * side / BEND, 0.0)
    r = np.maximum(BEND + P[:, :, 2] - FACE, 0.02)
    P[:, :, 0] = np.where(k, m + side * r * np.sin(a), P[:, :, 0])
    P[:, :, 2] = np.where(k, FACE - BEND + r * np.cos(a), P[:, :, 2])
    c, d = np.cos(a), np.sin(a) * side
    N[:, :, 0], N[:, :, 2] = t.N[:, :, 0] * c + t.N[:, :, 2] * d, t.N[:, :, 2] * c - t.N[:, :, 0] * d
    return S.Soup(P.astype(np.float32), N.astype(np.float32), t.UV)


def mitred(s, x, side, over=0.012):
    """cut at the corner that lies at x, along the plane half way between this face and the next: side 1 keeps what lies right of it. over: how far it
    runs on past that plane into the next face, whose stones are not cut at the very same heights: without it a crack stands open"""
    k = np.float32(side)
    t = S.Soup(s.P + s.P[:, :, 2:3] * np.array([k, 0, 0], np.float32), s.N, s.UV).cut(0, x - side * over, side)
    return S.Soup(t.P - t.P[:, :, 2:3] * np.array([k, 0, 0], np.float32), t.N, t.UV)


class Kit:
    """a wall kit (prepare.wall's parts) with its light copy (far): the same stones, a third of the triangles, for whatever nobody comes near"""

    def __init__(self, near, far):
        self.near, self.far = ({k: both(d[k]) for k in ("foot", "courses", "collar")} for d in (near, far))
        self.merlons, at = zip(*(evened(m) for m in near["merlons"]))
        self.merlons_far = [evened(m, a)[0] for m, a in zip(far["merlons"], at)]
        self.plain = plain(self.merlons[0])
        self.hearts = [self.filled(m, *heart(m)) for m in self.merlons]

    def filled(self, m, lo, hi):
        """the plain stone inside a merlon, narrower at the top, where the merlon is round, and a band close under the seam between its two halves"""
        a, b, top = (lo[0] + hi[0]) / 2, (hi[0] - lo[0]) / 2, hi[1]
        boxes = [
            core((a - b + i, 0.0, lo[2] + j), (a + b - i, top - k, hi[2] - j), self.plain)
            for i, j, k in ((0.0, 0.0, 0.26), (0.12, 0.05, 0.12), (0.26, 0.12, 0.0))
        ]
        p = sprinkled(m, 24)
        q = outline(p[np.abs(p[:, 2] - MIDST) < 0.05][:, :2])
        q = np.array([v for v, u in zip(q, np.roll(q, 1, 0)) if np.hypot(*(v - u)) > 0.03])
        d = np.roll(q, -1, 0) - q
        n = np.stack([d[:, 1], -d[:, 0]], 1) / np.hypot(*d.T)[:, None]
        k = n[:, 1] > -0.9  # not its underside
        at = lambda c, z, e: np.concatenate([(c - e * n)[k], np.full((k.sum(), 1), MIDST + z)], 1)  # noqa: E731
        T = []
        for (z, e), (y, g) in (((0.1, 0.045), (0.0, 0.015)), ((0.0, 0.015), (-0.1, 0.045))):  # deeper at its two edges: the merlon is round across as well
            a0, a1, b0, b1 = at(q, z, e), at(q, y, g), at(q + d, z, e), at(q + d, y, g)
            T += [np.stack([a0, a1, b1], 1), np.stack([a0, b1, b0], 1)]
        T = np.concatenate(T).astype(np.float32)
        N = np.repeat(np.tile(np.concatenate([n[k], np.zeros((k.sum(), 1))], 1), (4, 1))[:, None], 3, 1).astype(np.float32)
        turn = (np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]) * N[:, 0]).sum(1) < 0
        T[turn] = T[turn][:, ::-1]
        return joined(boxes + [S.Soup(T, N, np.broadcast_to(np.float32(self.plain), (len(T), 3, 2)).copy())])


class Mason:
    """lays rows of stones. close: (from, to), the heights between which a player or the camera comes near (None: nowhere)"""

    def __init__(self, kit, seed, close=(-99.0, 99.0)):
        self.kit, self.rng, self.used, self.below, self.close, self.last = kit, np.random.default_rng(seed), [], (), close, -1
        self.again = np.random.default_rng(seed + 7000)  # for second tries, so that one of them does not change every row above it

    def near(self, y):
        return self.close is not None and self.close[0] <= y <= self.close[1]

    def row(self, kind, x0, x1, y, high, corners=(False, False), free=(False, False)):
        """stones from x0 to x1 between y and y + high. corners: does the wall turn there (then a row of blocks begins and ends with a whole stone,
        a roll is mitred), or go on into a tower. free: which end of a roll is seen: it is a whole stone's own round end"""
        runs, own = self.kit.near[kind], {"foot": FOOT, "courses": COURSE, "collar": COLLAR}[kind]
        light = None if self.near(y + high / 2) else {id(r): f for r, f in zip(runs, self.kit.far[kind])}
        roll = kind != "courses"
        used = () if roll else self.used
        a, b = (x0 - ROLL - 0.3 if corners[0] and roll else x0), (x1 + ROLL + 0.3 if corners[1] and roll else x1)
        whole = any(free) or not roll and any(corners)
        if whole and not roll:  # x0 and x1 are where the next faces' blocks have their fronts
            a, b = a - ROUND_ON * corners[0], b + ROUND_ON * corners[1]
        a, b = a - 0.012 * free[0], b + 0.012 * free[1]  # it is cut a little before the bottom of the groove, where the cut is even
        best = None
        for turn in range(20 if whole or any(corners) else 1):
            laid, joints, mine = W.lay(runs, a, b, self.below, used, self.rng if whole or not turn else self.again, whole=whole, tries=120)
            if not whole:  # a roll's own joint does not lie on a corner, where the cut would run through its groove
                free = min([abs(j - x) for j in joints for x, corner in ((x0, corners[0]), (x1, corners[1])) if corner] or [9.0])
                if best is None or free > -best[0]:
                    best = (-free, laid, joints, mine, 1.0)
                if free > 0.6:
                    break
                continue
            for n in (len(laid), len(laid) - 1):
                if n < 1:
                    continue
                r, i, j, dx = laid[n - 1]
                k = (b - a) / (r.joints[j] + dx - a)
                # the outermost stones of a generated slice round off half a metre before their end: not at a corner, which has its own round
                off = abs(k - 1) + ((corners[0] or free[0]) and laid[0][1] == 0) + ((corners[1] or free[1]) and j == len(r.joints) - 1)
                if best is None or off < best[0]:
                    best = (off, laid[:n], joints, mine, k)
        _, laid, joints, mine, k = best
        self.below = [a + (j - a) * k for j in joints]
        if not roll:
            self.used = (self.used + mine)[-70:]
        out = []
        for r, i, j, dx in laid:
            t = (light[id(r)] if light else r).stones(i, j)
            p = t.P + np.array([dx, 0, 0], np.float32)
            p[:, :, 0] = a + (p[:, :, 0] - a) * k
            p[:, :, 1] = y + p[:, :, 1] * (high / own)
            out.append(S.Soup(p, t.N, t.UV))
        s = joined(out)
        for x, side, corner in ((x0, -1, corners[0]), (x1, 1, corners[1])):
            s = s.cut(0, x, -side) if not corner else mitred(s, x, -side) if roll else rounded(s, x, side)
        return s

    def face(self, x0, x1, y0, y1, corners=(False, False), foot=True):
        """a whole face: foot roll, courses"""
        out, y = [], y0
        if foot:
            out.append(self.row("foot", x0, x1, y, FOOT, corners))
            y += FOOT
        n = max(1, int(round((y1 - y) / COURSE)))
        h = (y1 - y) / n
        inset = [(-FACE if c else 0.0) for c in corners]
        for i in range(n):
            out.append(self.row("courses", x0 + inset[0], x1 - inset[1], y + i * h, h, corners))
        return joined(out)

    def tall(self, x0, x1, y0, y1, corners=(False, False), foot=True, belts=()):
        """a face of a high wall, as the concept has it: stones BIG times as large, on two rolls, the lower one standing out further, as the round towers
        stand (nobody gets down there), a roll at the height of every belt. The blocks have their fronts where the small ones have theirs"""
        k, close, out = BIG, self.close, []
        self.close = close and tuple(c / k for c in close)  # its rows are measured in stones

        def lay(kind, y, high, front):
            d = front - (FACE if kind == "courses" else ROLL) * k  # how far it has to come forward
            i = -FACE if kind == "courses" else -d  # at a corner: where the next face's blocks have their fronts, or where its rolls lie
            s = self.row(kind, (x0 + i * corners[0]) / k, (x1 - i * corners[1]) / k, y / k, high / k, corners)
            out.append(moved(larger(s, k), 0, 0, d))
            return y + high

        y = lay("collar", lay("foot", y0, FOOT * k, 0.4), COLLAR * k, 0.12) if foot else y0
        for b in [*belts, y1]:
            n = max(1, int(round((b - y) / (COURSE * k))))
            h = (b - y) / n
            for i in range(n):
                lay("courses", y + i * h, h, FACE)
            y = lay("collar", b, COLLAR * k, ROLL) if b != y1 else b
        self.close = close
        return joined(out)

    def edge(self, x0, x1, top, corners=(False, False), caps=False, whole=False):
        """a roll whose top is the edge of a floor. caps: both its ends lie open; whole: and are seen"""
        s = self.row("collar", x0, x1, top - COLLAR, COLLAR, corners, (whole, whole))
        return joined([s, capped(s, x0, -1, self.kit.plain), capped(s, x1, 1, self.kit.plain)]) if caps else s

    def feet(self, x0, x1, a, b, y, corners=(False, False)):
        """the roll at a wall's foot from x0 to x1, but for what lies between a and b: there it ends in whole stones"""
        l, r = (x0, a), (b, x1)
        out = [self.row("foot", *l, y, FOOT, (corners[0], False), (False, True)), self.row("foot", *r, y, FOOT, (False, corners[1]), (True, False))]
        return joined(out + [capped(out[0], a, 1, self.kit.plain), capped(out[1], b, -1, self.kit.plain)])

    def beam(self, x0, x1, y, high, which=0, end=0.42):
        """one long stone from x0 to x1: one of the wall's own longest, drawn out between its two ends, which keep their shape"""
        runs = self.kit.near["courses"]
        wide = sorted(((r.joints[j + 1] - r.joints[j], n, j) for n, r in enumerate(runs) for j in range(1, len(r.joints) - 2)), reverse=True)
        _, n, j = wide[which % len(wide)]
        a, b = runs[n].joints[j : j + 2]
        end = min(end, 0.4 * (x1 - x0), 0.4 * (b - a))
        r = runs[n] if self.near(y + high / 2) else self.kit.far["courses"][n]
        out = []
        for (u, v), (c, d) in zip(((a, a + end), (a + end, b - end), (b - end, b)), ((x0, x0 + end), (x0 + end, x1 - end), (x1 - end, x1))):
            t, k = r.s.slab(0, u, v), (d - c) / (v - u)
            P, N = t.P.copy(), t.N / np.array([k, 1, 1], np.float32)
            P[:, :, 0] = c + (P[:, :, 0] - u) * k
            P[:, :, 1] = y + P[:, :, 1] * (high / COURSE)
            out.append(S.Soup(P, N / np.linalg.norm(N, axis=2, keepdims=True), t.UV))
        return joined(out)

    def sill(self, x0, x1, y, high=LIP, deep=PARAPET, corners=(False, False)):
        """the plain slab on the collar"""
        if x1 - x0 < 0.02:
            return None
        M = self.kit.merlons if self.near(y) else self.kit.merlons_far
        m = M[int(self.rng.integers(len(M)))].slab(0, -PITCH / 2 + 0.02, -MERLON / 2 - 0.16).cut(1, LIP + 0.02, -1)
        lo, hi = m.box()
        a, b = (x0 - 0.3 if corners[0] else x0), (x1 + 0.3 if corners[1] else x1)
        s = K.spread(m, 0, [lo[0], hi[0]], [a, b])
        s = K.spread(s, 2, [-1.22, FACE], [-deep - FACE, FACE]) if abs(deep - PARAPET) > 0.01 else s
        s = moved(s, 0, y, 0, high / LIP)
        s = mitred(s, x0, 1) if corners[0] else s
        return mitred(s, x1, -1) if corners[1] else s

    def merlon(self, x, y, long=MERLON):
        """one merlon with the slab under it, its middle at x, and half a gap of slab on both sides"""
        M = self.kit.merlons if self.near(y) else self.kit.merlons_far
        k = int(self.rng.choice([j for j in range(2 * len(M)) if j != self.last]))
        self.last = k
        m = joined([M[k // 2], self.kit.hearts[k // 2]])
        m = m.mirrored() if k % 2 else m
        if abs(long - MERLON) > 0.02:
            m = K.spread(m, 0, [-PITCH / 2, -MERLON / 2, MERLON / 2, PITCH / 2], [-PITCH / 2, -long / 2, long / 2, PITCH / 2])
        return moved(m, x, y, 0)

    def stop(self, x, side, y0, y1, z0, z1, wide=0.72):
        """a whole stone at the free end of a parapet: a merlon's upper part turned across the wall. x: where the opening begins; side: 1 = the opening lies
        to the right"""
        M = self.kit.merlons if self.near(y0) else self.kit.merlons_far
        k = int(self.rng.integers(len(M)))
        m, heart = M[k].cut(1, LIP + 0.1, 1).slab(0, -1.32, 1.32), self.kit.hearts[k].cut(1, LIP + 0.1, 1)
        lo, hi = m.box()
        mid, h = np.float32([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2]), heart.box()[1][1] - lo[1]
        inset = np.float32([0.94, (h - 0.06) / h, 0.88])  # the turned stone is thinner: its plain inside must not show at the round corners
        m = joined([m, S.Soup((heart.P - mid) * inset + mid, heart.N, heart.UV)])
        n = (hi - lo).astype(float)
        m = m.moved(lambda p: (p - [(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2]) / n)  # 1 x 1 x 1, standing on y 0
        m = m.moved(lambda p: np.stack([p[:, 2] * side * wide, y0 + p[:, 1] * (y1 - y0), -p[:, 0] * side * abs(z1 - z0)], 1))  # a turn, never a mirror image
        # it stands out as far as the parapet's roll; below the roll it goes back to the wall's own face, or its underside would hang in the air
        deep, lap = abs(z1 - z0) / 2, y1 - 0.14 - LIP - COLLAR
        out = max(z0, z1) - FACE - 0.03

        def foot(p):
            w = np.clip((lap + 0.06 - p[:, 1]) / 0.24, 0, 1)
            z = np.where(p[:, 2] > 0, p[:, 2] * (1 - out / deep * w * w * (3 - 2 * w)), p[:, 2])
            return np.stack([p[:, 0], p[:, 1], z], 1)

        at = [y0 - 1, *np.linspace(lap - 0.18, lap + 0.06, 5), y1 + 1]  # a long triangle has to be cut to be bent
        m = joined([m.slab(1, *e) for e in zip(at, at[1:])]).moved(foot)
        m = joined([m, capped(m, y0, -1, self.kit.plain, axis=1)])
        return moved(m, x - side * (wide / 2 - 0.02), 0, (z0 + z1) / 2)

    def inside(self, x0, x1, floor, deep=PARAPET, high=None, corners=(False, False)):
        """the roll on the parapet's inner side, from the floor up to the slab. Its rounded foot lies under the floor, or what is behind it would show there
        as a band. corners: where the building turns it ends in the middle of the next face's parapet"""
        high = (SILL - LIP if high is None else high) + SUNK
        x0, x1 = x0 + deep / 2 * corners[0], x1 - deep / 2 * corners[1]
        s = self.row("collar", -x1, -x0, floor - SUNK, high)
        s = S.Soup(s.P * np.array([-1, 1, -1], np.float32), s.N * np.array([-1, 1, -1], np.float32), s.UV)
        return moved(s, 0, 0, -deep)

    def stops(self, x0, x1, free, y0, y1, deep):
        """the whole stones at the free ends (left, right) of a parapet between x0 and x1; -> them, and where its rows may end behind them"""
        out = [self.stop(x, side, y0, y1, 0.12, -deep - 0.12) for x, side, f in ((x0, -1, free[0]), (x1, 1, free[1])) if f]
        return out, x0 + 0.3 * free[0], x1 - 0.3 * free[1]

    def rail(self, x0, x1, floor, high, deep=0.6):
        """a low wall that stands free along a floor's edge: a roll on either side, both cut where they meet in its middle, before their dark seam begins,
        and a course under the outer one; the inner one goes down to the floor"""
        mid, belly, plain = -deep / 2, COLLAR / 2, self.kit.plain
        low = high - 0.7  # so high a roll stands at that cut
        top = floor + high
        half = lambda s: skirt(s.cut(2, mid, 1), top - 0.16, top - 0.18, plain)  # noqa: E731
        back = K.spread(self.row("collar", -x1, -x0, 0, COLLAR), 1, [0, belly, COLLAR], [floor - SUNK, floor + low + belly, floor + low + COLLAR])
        back, turn = half(back), np.array([-1, 1, -1], np.float32)
        # the plain stone inside, a little under both rolls' own round: (from the middle, height)
        ridge = [(0.0, low + 0.6), (0.1, low + 0.57), (0.2, low + 0.51), (0.27, low + 0.44), (0.3, low + 0.36)]
        inner = [(0.13, -0.02), (0.15, 0.17), (0.24, 0.35), (0.3, 0.58)]
        outer = [(0.3, low + 0.25), (0.24, low + 0.16), (0.15, low + 0.1), (-0.12, low + 0.06), (-0.12, -0.02)]
        line = [(mid - z, y) for z, y in inner + ridge[:0:-1]] + [(mid + z, y) for z, y in ridge + outer]
        return joined(
            [
                self.row("courses", x0, x1, floor - low, 2 * low).cut(2, 0.12 - deep, 1),  # the upper half of whole stones
                half(self.row("collar", x0, x1, floor + low, COLLAR)),
                moved(S.Soup(back.P * turn, back.N * turn, back.UV), 0, 0, -deep),
                bar([(z, floor + y) for z, y in line], x0 + 0.03, x1 - 0.03, plain),
            ]
        )

    def battlement(self, x0, x1, floor, merlons, corners=(False, False), free=(False, False)):
        """parapet between x0 and x1 on a wall whose walk lies at `floor`: collar, slab, merlons (their middles), the roll inside. free: which of its ends
        stand open beside a gap"""
        ends, x0, x1 = self.stops(x0, x1, free, floor - 0.02, floor + SILL + 0.14, PARAPET)
        out = ends + [self.row("collar", x0, x1, floor + SILL - LIP - COLLAR, COLLAR, corners), self.inside(x0, x1, floor, corners=corners)]
        x, y = x0, floor + SILL - LIP
        # what lies between the slab and the roll inside: the parapet's own top. At a corner it ends where the stones have turned away before it
        i = [(0.3 if c else 0.0) for c in corners]
        out.append(core((x0 + 1.5 * i[0], floor - 0.02, -PARAPET + 0.36), (x1 - 1.5 * i[1], y - 0.04, FACE - 0.1), self.kit.plain))
        out.append(core((x0 + i[0], y - 0.06, 2 * MIDST - FACE + 0.1), (x1 - i[1], y + 0.07, FACE - 0.1), self.kit.plain))  # and up into the slab
        m = [q for q in merlons if x0 + MERLON / 2 - 0.05 <= q <= x1 - MERLON / 2 + 0.05]
        for i, q in enumerate(m):
            a, b = max(q - PITCH / 2, x), min(q + PITCH / 2, x1)
            if a > x + 0.01:
                out.append(self.sill(x, a, y, corners=(corners[0] and x == x0, False)))
            u = self.merlon(q, y)
            u = u.slab(0, a, b)
            out.append(u)
            x = b
        if x < x1 - 0.01:
            out.append(self.sill(x, x1, y, corners=(False, corners[1])))
        return joined(out)


def flat(x0, x1, z0, z1, y, tile):
    """a floor (slabs): a rectangle at height y, in game coordinates; its picture repeats every `tile` metres"""
    P = np.array([(x0, y, -z0), (x1, y, -z0), (x1, y, -z1), (x0, y, -z1)], np.float32)
    uv = P[:, [0, 2]] * np.array([1, -1], np.float32) / tile
    t = np.array([(0, 1, 2), (0, 2, 3)])
    return S.Soup(P[t], np.broadcast_to(np.array([0, 1, 0], np.float32), (2, 3, 3)).copy(), uv[t].astype(np.float32))


# whole stones of the slabs' picture (x0, x1, y0, y1 in parts of it, y down), one for every square of the drill square
STONES = [(0.152, 0.722, 0.003, 0.192), (0.309, 0.783, 0.201, 0.392), (0.121, 0.576, 0.401, 0.592), (0.294, 0.724, 0.601, 0.793), (0.501, 0.905, 0.802, 0.993)]


def board(y=W2 + 0.012, n=9, size=3.6, x0=-16.2, z0=54.3, rim=0.12):
    """the drill square: every square one whole stone of the picture, its rounded edge kept `rim` wide -> [("board light", soup), ("board dark", soup)]"""
    rng = np.random.default_rng(4)
    out = {"board light": [], "board dark": []}
    for c in range(n):
        for r in range(n):
            a, b, u, v = STONES[int(rng.integers(len(STONES)))]
            fx, fy = (rng.integers(2, size=2) * 2 - 1).tolist()
            e = 0.011  # the stone's rounded edge in the picture
            X, Z = x0 + c * size + np.array([0, rim, size - rim, size]), z0 + r * size + np.array([0, rim, size - rim, size])
            U, V = np.array([a, a + e, b - e, b])[::fx], 1 - np.array([u, u + e, v - e, v])[::fy]
            for i in range(3):
                for j in range(3):
                    P = np.array([(X[i], y, -Z[j]), (X[i + 1], y, -Z[j]), (X[i + 1], y, -Z[j + 1]), (X[i], y, -Z[j + 1])], np.float32)
                    uv = np.array([(U[i], V[j]), (U[i + 1], V[j]), (U[i + 1], V[j + 1]), (U[i], V[j + 1])], np.float32)
                    t = np.array([(0, 1, 2), (0, 2, 3)])
                    up = np.broadcast_to(np.array([0, 1, 0], np.float32), (2, 3, 3)).copy()
                    out["board dark" if (c + r) % 2 == 0 else "board light"].append(S.Soup(P[t], up, uv[t]))
    return [(k, joined(v)) for k, v in out.items()]


def walk(p, q, y, in0=PARAPET, in1=THICK, tile=4.0, bent=0):
    """the slabs of a wall's walk, along it. bent: which end (-1, 1) turns into a round tower: from there on its edge keeps inside that tower"""
    length, _ = along(p, q)
    a, b = LEAN if bent < 0 else 0.0, length - LEAN if bent > 0 else length
    parts = []
    for x0, x1, near in ((a, b, in0), (0.0, a, in0 + 1.0), (b, length, in0 + 1.0)):
        if x1 > x0:
            s = flat(x0, x1, 0, 1, 0, 1)
            P = s.P * np.array([1, 0, in1 - near], np.float32) + np.array([0, y, -near], np.float32)
            parts.append(S.Soup(P, s.N, (np.stack([P[:, :, 0], -P[:, :, 2]], -1) / tile).astype(np.float32)))
    return stand(joined(parts), p, q)


def backing(length, y0, y1, deep=0.5, corners=(False, False)):
    """a dark plane behind a face, so that no joint is see-through. corners: where the building turns it ends behind the next face's stones"""
    a, b = 0.45 * corners[0], length - 0.45 * corners[1]
    P = np.array([(a, y0, -deep), (b, y0, -deep), (b, y1, -deep), (a, y1, -deep)], np.float32)
    t = np.array([(0, 1, 2), (0, 2, 3)])
    N = np.broadcast_to(np.array([0, 0, 1], np.float32), (2, 3, 3)).copy()
    return S.Soup(P[t], N, np.zeros((2, 3, 2), np.float32))


def pierced(s, x0, x1, y1, y0):
    """a plane without the upright rectangle between x0 and x1, y0 and y1"""
    m = s.slab(0, x0, x1)
    return joined([s.cut(0, x0, -1), s.cut(0, x1, 1), m.cut(1, y0, -1), m.cut(1, y1, 1)])


def behind(p, q, y0, y1, deep=0.5, corners=(False, False)):
    """such a plane between two places"""
    return stand(backing(along(p, q)[0], y0, y1, deep, corners), p, q)


def inward(p, q, d):
    """the line p -> q moved d metres to its left (into the wall)"""
    e = (np.array(q, float) - np.array(p, float)) / along(p, q)[0]
    n = np.array([-e[1], e[0]]) * d
    return tuple(np.array(p) + n), tuple(np.array(q) + n)


class Castle:
    """wall, tower, gate: prepare.py's; all() -> pieces: name -> (material, soup). light: the far copy (LOD1), the same stones in the same places"""

    def __init__(self, wall, tower, gate, light=False):
        self.kit = Kit(wall["far" if light else "parts"], wall["far"])
        self.tower, self.tower_far = tower["far" if light else "parts"], tower["far"]
        self.gate = gate["far" if light else "soup"] if gate else None
        self.light = light
        self.out = {}

    def add(self, name, material, s):
        if s is None or not len(s):
            return
        if name in self.out:
            self.out[name] = (material, self.out[name][1] + s)
        else:
            self.out[name] = (material, s)

    def curtain(
        self,
        name,
        p,
        q,
        first,
        bottom,
        floor,
        seed,
        inside_bottom,
        bank=None,
        gap=None,
        bare=None,
        close=(-99.0, 99.0),
        reach=(0.3, 0.3),
        stop=99.0,
        bent=0,
        turns=(False, False),
    ):
        """one curtain wall: its face from `bottom`, the parapet, the walk, the face to the yard behind it from `inside_bottom`.
        reach: how far the face under the parapet runs on at its two ends, into what stands there. stop: x where the next wall's parapet takes over.
        gap: x between which there is no parapet at all; bare: x west of which the parapet has no merlons. bent: which end (-1, 1) is bent into a tower.
        turns: does the side to the yard turn a corner at its left and right end, seen from there.
        bank: earth heaped against the face: how high, and between which metres along the wall nothing under it is seen. The walls higher than the outer one
        are laid of large stones"""
        length, _ = along(p, q)
        put = lambda s: stand(tucked(s, length if bent > 0 else 0.0, bent), p, q)  # noqa: E731
        e = (np.array(q) - np.array(p)) / length
        m = Mason(self.kit, seed, close)
        x0, x1 = -min(reach[0], 0.3), length + min(reach[1], 0.3)
        a, b = -reach[0], length + reach[1]
        high, low, y1 = floor > W1, floor - COLLAR, floor + SILL - LIP - COLLAR
        spans, doors = [(x0, x1)], []
        if gap:
            c, d = sorted(((gap[0] - p[0]) / e[0], (gap[1] - p[0]) / e[0]))
            spans, doors = [(x0, c), (d, x1)], [(c, d)]
        if bank:  # two rolls like the round towers' own foot: the upper one lies on the bank of earth, a hand deep in it, the lower one shows beside the bank
            top, earth0, earth1 = bank
            y = top - FOOT + 0.86
            under = [Mason(self.kit, seed + 60 + i, close).row("foot", *span, 0.0, y) for i, span in enumerate(((a, earth0), (earth1, b)))]
            s = joined([m.row("foot", a, b, y, FOOT), m.face(a, b, y + FOOT, low, foot=False), *under])
        elif high:  # up to the parapet's roll
            s = m.tall(a, b, bottom, y1)
            for c, d in doors:
                s = opened(s, c, d, low)
        else:
            s = m.face(a, b, bottom, low)
        self.add(name, "wall", put(s))
        merlons = np.arange(first, length - 1.2 + 0.01, PITCH)
        for a, b in spans:
            if not high:
                self.add(name, "wall", put(m.row("courses", -reach[0] if a == x0 else a, length + reach[1] if b == x1 else b, low, y1 - low)))
            mm = [x for x in merlons if not (bare is not None and p[0] + e[0] * x < bare)]
            free = (a != x0 or bent < 0, b != x1 or bent > 0)  # a whole stone at the tower the wall turns into
            a, b = (LEAN if a == x0 and bent < 0 else a), (length - LEAN if b == x1 and bent > 0 else min(b, stop))
            self.add(name, "wall", stand(m.battlement(a, b, floor, mm, free=free), p, q))
        for a, b in doors:
            self.add(name, "wall", stand(m.edge(a, b, floor, caps=True), p, q))
        # it runs on under the parapet; at a corner two walks lie over each other, one a finger lower
        self.add(name + " walk", "slabs", walk(p, q, floor + (0.0 if "wing" in name else 0.01), 0.35, bent=bent))
        deep = 0.62 if high else 0.5
        self.add(name + " back", "dark", put(backing(length, bottom - 1, floor + 0.9 if not gap else floor - 0.1, deep)))
        # the side to the yard
        b, a = inward(p, q, THICK)
        m = Mason(self.kit, seed + 100, (floor - 1.0, floor))
        x0, x1 = -0.3 * (not turns[0]), length + 0.3 * (not turns[1])
        s = joined([(m.tall if high else m.face)(x0, x1, inside_bottom, floor - COLLAR, turns), m.edge(x0, x1, floor, turns)])
        self.add(name + " inside", "wall", stand(s, a, b))
        self.add(name + " back", "dark", stand(backing(length, inside_bottom - 1, floor - 0.1, deep, turns), a, b))

    def round(self, name, x, z, r, top, foot, seed, drum=0.0, close=(-99.0, 99.0)):
        """drum: how far a plain drum goes down below its foot"""
        k = r / 6.3
        t, f = self.tower, self.tower_far
        near = lambda y: close[0] <= foot + y * k <= close[1]  # noqa: E731
        high = 1.25 if top > 2 * W1 else 1.0  # beside the high walls' large stones
        out = [T.stack(t["foot"], t["courses"], t["crown"], (top + 1.4 - foot) / k, seed, (f["foot"], f["courses"], f["crown"]), near, high)[0]]
        if drum:
            d, _ = T.stack(f["foot"], f["courses"], None, (drum + 0.6) / k / 1.06, seed=seed + 50)
            out.append(S.Soup(d.P * np.float32(1.06) + np.array([0, -drum / k, 0], np.float32), d.N, d.UV))
        s = joined(out)
        self.add(name, "tower", S.Soup(s.P * np.float32(k) + np.array([x, foot, -z], np.float32), s.N, s.UV))

    def arch(self, mid, k, foot, spring, side=1):
        """the gate's arch, to stand in a face: at `mid` along it, k times as large; foot, spring: its heights. -> (it, its ring of stones)"""
        a = A.Arch(self.gate, k, mid, foot, spring, FACE + PROUD, side, self.light)
        s = a.ring()
        return a, joined([s, *(capped(s.cut(0, mid, side), foot, -1, a.plain, axis=1) for side in (-1, 1))])

    def box(self, name, x0, x1, z0, z1, bottom, top, seed, belts=(), faces="SENW", close=None, back=None, round_=None, high=True, ways={}, low={}, gates={}):
        """the outside of a square building up to `top`; -> its masons, for what stands on it. The corners' stones go round in one. back: how high the
        dark plane behind it goes, if not as high. round_: face -> how it runs into round towers at its left and right end: a number = it ends so far
        before its corner, "bent" = tucked; "" = a corner. high: of large stones. ways: face -> (from, to, height above which it is open there).
        low: face -> its own bottom. gates: face -> the arch that stands in it"""
        at = dict(S=((x0, z0), (x1, z0)), E=((x1, z0), (x1, z1)), N=((x1, z1), (x0, z1)), W=((x0, z1), (x0, z0)))
        made = {}
        for i, f in enumerate("SENW"):
            if f not in faces:
                continue
            p, q = at[f]
            length, _ = along(p, q)
            m = Mason(self.kit, seed + i, close.get(f) if close else None)
            ends = (round_ or {}).get(f, ("", ""))
            a, b = (e if isinstance(e, float) else 0.0 for e in ends)
            put = lambda s, l=length, e=ends, p=p, q=q: stand(tucked(tucked(s, 0.0, -(e[0] == "bent")), l, int(e[1] == "bent")), p, q)  # noqa: E731
            corners, y = (ends[0] == "", ends[1] == ""), low.get(f, bottom)
            s = m.tall(a, length - b, y, top, corners, belts=belts) if high else m.face(a, length - b, y, top, corners)
            s = opened(s, *ways[f]) if f in ways else s
            dark = moved(backing(length - a - b, y - 1, back or top, 0.62 if high else 0.5, corners), a)
            if f in gates:
                s, dark = gates[f].hole(s, gates[f].foot), pierced(dark, *gates[f].gap(), gates[f].foot)
            self.add(name, "wall", put(s))
            self.add(name + " back", "dark", put(dark))
            made[f] = (m, put, length)
        return made

    def post(self, name, x, z, sx, sz, y0, y1, thick=0.5):
        """a square pillar of plain stone inside a building's corner (x, z), where the end stones of two faces leave a groove between them; sx, sz: which way
        the outside lies"""
        d = -FACE + 0.11
        a, b = sorted((x - sx * d, x - sx * (d + thick)))
        c, e = sorted((z - sz * d, z - sz * (d + thick)))
        self.add(name, "wall", core((a, y0, -e), (b, y1, -c), self.kit.plain))

    def outer(self):
        for i, (n, (p, q, first)) in enumerate(OUTER.items()):
            # the gate block's sides stand back from its rolls: the two walls beside it run on to them
            # and the wings end inside the round towers, before they would come out of them again
            reach = {"outer W": (0.3, 4.5), "outer E": (4.5, 0.3), "outer W wing": (0.3, -2.5), "outer E wing": (-2.5, 0.3)}[n]
            bent = {"outer W": -1, "outer E": 1}.get(n, 0)
            bank, stop = ((1.5, 6.8, 33.2), 34.0) if n == "outer W" else (None, 99.0)
            turns = {"outer W": (True, False), "outer E": (False, True)}.get(n, (False, False))  # into the passage behind the gate
            self.curtain(n, p, q, first, 0.0, W1, 11 + i, 0.0, bank=bank, reach=reach, stop=stop, bent=bent, turns=turns)
        # over the gate: the parapet before the trapdoors (from 2 m before it, so that the merlon at its corner is one piece), and the passage's walls
        # under them, in the first of which the closed gate shows its other side
        p, q = (-2.0, 16.5), (14.72, 16.5)
        m = Mason(self.kit, 21)
        s = m.battlement(0, 16.72, W1, [2.0, 6.0, 10.0, 14.0])
        self.add("outer gate parapet", "wall", stand(s, p, q))
        self.add("gate passage back", "dark", behind(p, q, 3.0, W1 + 0.8, 0.9))
        gate, ring = self.arch(7.5, *GATE_BACK) if self.gate is not None else (None, None)
        for i, (a, b, c) in enumerate(
            (((15.0, 18.0), (0.0, 18.0), (False, False)), ((0.0, 18.0), (0.0, 27.0), (False, True)), ((15.0, 27.0), (15.0, 18.0), (True, False)))
        ):
            m, d = Mason(self.kit, 25 + i), along(a, b)[0]  # who falls through the trapdoors stands before them
            x0, x1 = -0.55 * (not c[0]), d + 0.55 * (not c[1])  # in the two corners behind the gate each runs on behind the other's stones
            has = gate is not None and i == 0
            foot = m.feet(x0, x1, *gate.sides(), 0.0, c) if has else m.row("foot", x0, x1, 0.0, FOOT, c)
            s, dark = joined([m.face(x0, x1, FOOT, W1 - COLLAR, c, False), m.edge(x0, x1, W1, c)]), moved(backing(x1 - x0, -1, W1 - 0.1, 0.5, c), x0)
            if has:
                s, dark = gate.hole(s, gate.foot), pierced(dark, *gate.gap(), gate.foot)
                self.add("gate passage gate", "gate", stand(joined([ring, gate.grating()]), a, b))
            self.add("gate passage", "wall", stand(joined([foot, s]), a, b))
            self.add("gate passage back", "dark", stand(dark, a, b))
        self.add("gate passage floor", "slabs", flat(0.1, 14.9, 15.0, 17.0, 0.03, 4.0))  # before the wall no wider than the gate block
        self.add("gate passage floor", "slabs", flat(-0.3, 15.3, 17.0, 27.3, 0.03, 4.0))
        if self.gate is not None:  # its back reaches into the wall; what stands in there goes, or it would show through the closed gate's bars
            g = joined([self.gate.cut(2, -11.85, 1), self.gate.cut(2, -11.85, -1).cut(1, W1 - 0.1, 1)])
            c = g.P.mean(1)
            g = g.pick(~((c[:, 2] < -11.3) & (c[:, 1] < W1 - 0.2) & (np.abs(c[:, 0] - 7.5) < 6.9)))  # the bottoms of that side's joints
            z = np.where(g.P[:, :, 2] < -11.0, -11.0 + (g.P[:, :, 2] + 11.0) * 1.7, g.P[:, :, 2]).astype(np.float32)
            self.add("outer gate", "gate", moved(S.Soup(np.stack([g.P[:, :, 0], g.P[:, :, 1], z], 2), g.N, g.UV), GATE[0], 0, -GATE[2]))

    def middle(self):
        for i, (n, (p, q, first)) in enumerate(MIDDLE.items()):
            self.curtain(n, p, q, first, 0.0, W2, 31 + i, DITCH, bare=BRIDGES if n == "middle E" else None, close=(4.0, 99.0))
            # the walk is slanted: what of it would lie on the great tower's floor goes
            m, s = self.out[n + " walk"]
            self.out[n + " walk"] = (m, s.cut(0, GREAT[1] - 0.05, 1) if n == "middle E" else s.cut(0, GREAT[0] + 0.05, -1))

    def inner(self):
        for i, (n, (p, q, first)) in enumerate(INNER.items()):
            west = n == "inner W"
            self.curtain(n, p, q, first, DITCH, W3, 41 + i, BAILEY, gap=DOOR if west else None, close=(6.0 if west else 12.0, 99.0))

    def towers(self):
        for i, (x, z, r, top, foot) in enumerate(TOWERS):
            wall = W1 if z < 50 else W2 if foot > DITCH else W3  # the walk that runs up to it
            self.round("tower %d" % (i + 1), x, z, r, top, foot, 5 + i, drum=6.0 if z > 67.5 and foot > DITCH else 0.0, close=(wall - 10.0, 99.0))

    def great(self):
        x0, x1, z0, z1, top, rim = GREAT
        low = top - COLLAR - LIP
        made = self.box("great tower", x0, x1, z0, z1, 0.0, low, 51, close={f: (4.0, 99.0) for f in "SENW"}, back=W2 - 0.1)
        d = self.box("great tower foot", x0 - 0.3, x1 + 0.3, z0 + 6.0, z1 + 0.3, DITCH, -COLLAR, 61, faces="ENW")
        for m, put, length in d.values():
            self.add("great tower foot", "wall", put(m.edge(0, length, 0.0, (True, True))))
        parapet = []
        for f, (m, put, length) in made.items():
            ways = [(0.0, length)]
            if f in GREAT_WAYS:  # along the east face z grows with x, along the west face it falls
                a, b = GREAT_WAYS[f]
                a, b = (a - z0, b - z0) if f == "E" else (z1 - b, z1 - a)
                ways = [(0.0, a), (b, length)]
                # the way through the parapet: the floor's edge, its uneven top under the slabs
                self.add("great tower", "wall", put(m.edge(a, b, W2 - 0.05, caps=True)))
                u, v = GREAT_WAYS[f]
                x = (x1 - rim - 0.1, x1 + 0.9) if f == "E" else (x0 - 0.9, x0 + rim + 0.1)
                self.add("great tower ways", "slabs", flat(*x, u - 0.1, v + 0.1, W2 - 0.015, 4.0))  # a finger under the wall's own walk
            for a, b in ways:
                c = (a == 0.0, b == length)
                e = [(0.3 if q else 0.03) for q in c]
                ends, a, b = m.stops(a, b, (not c[0], not c[1]), W2 - 0.02, top + 0.12, rim)
                s = joined(
                    ends
                    + [
                        m.row("collar", a, b, low, COLLAR, c),
                        m.sill(a, b, low + COLLAR, top - low - COLLAR, rim, c),
                        m.inside(a, b, W2, rim, low + COLLAR - W2, c),
                        core((a + 1.5 * e[0], W2 - 0.02, -rim + 0.36), (b - 1.5 * e[1], low + COLLAR - 0.04, FACE - 0.1), self.kit.plain),
                        core((a + e[0], low + COLLAR - 0.04, -rim - FACE + 0.06), (b - e[1], top - 0.06, FACE - 0.06), self.kit.plain),
                    ]
                )
                parapet.append(put(s))
        _, s = self.out["great tower"]  # the two ways are cut through the rows under the roll
        for f, (a, b) in GREAT_WAYS.items():
            near = s.P.mean(1)
            k = (near[:, 0] > 16.0) if f == "E" else (near[:, 0] < -16.0)
            side, rest = s.pick(k), s.pick(~k)
            above = side.cut(1, W2 - 0.03, 1)
            s = joined([rest, side.cut(1, W2 - 0.03, -1), above.cut(2, -a, 1), above.cut(2, -b, -1)])
        self.out["great tower"] = ("wall", joined([s] + parapet))
        for x, z, sx, sz in ((x1, z0, 1, -1), (x1, z1, 1, 1), (x0, z1, -1, 1), (x0, z0, -1, -1)):
            self.post("great tower", x, z, sx, sz, low, low + COLLAR - 0.04)

    def house(self):
        x0, x1, z0, z1 = HOUSE
        close = dict(S=(14.0, 99.0), E=(22.0, 99.0), N=(22.0, 99.0), W=(19.0, 99.0))
        # its south corners stand inside the two round towers: the front ends in them, the sides are bent into them
        towers = dict(S=(5.25, 5.25), E=("bent", ""), W=("", "bent"))
        low, y = ROOF - COLLAR, ROOF + SILL - LIP - COLLAR
        ways = dict(W=(z1 - BANNER[1], z1 - BANNER[0], low), N=(x1 - BRIDGE - 0.4, x1 + BRIDGE + 0.4, low))  # no parapet over the banner and at the bridge
        gate, ring = self.arch(-x0, *HOUSE_GATE)
        front = lambda s: stand(s, (x0, z0), (x1, z0))  # noqa: E731
        made = self.box(
            "gatehouse", x0, x1, z0, z1, DITCH, y, 71, (W3 - COLLAR * BIG,), "SENW", close, low, towers, True, ways, dict.fromkeys("ENW", BAILEY), dict(S=gate)
        )
        self.add("gatehouse gate", "gate", front(joined([ring, gate.grating()])))
        sill = Mason(self.kit, 79, close["S"]).edge(gate.mid - 3.9, gate.mid + 3.9, gate.foot + 0.02, caps=True, whole=True)
        a, b, _ = gate.gap()
        self.add("gatehouse gate sill", "wall", front(joined([sill, core((a, gate.foot - 0.6, gate.deep - 0.4), (b, gate.foot, FACE + 0.1), self.kit.plain)])))
        for f, (m, put, length) in made.items():
            spans = [(5.25, length - 5.25) if f == "S" else (0.0, length)]
            if f in ways:
                spans = [(0.0, ways[f][0]), (ways[f][1], length)]
            for a, b in spans:
                c = (a == 0.0 and f != "E", b == length and f != "W")
                merlons = [1.5] + list(np.arange(5.25, length - 1.0, PITCH))
                o = [(0.4 if t else 0.03) for t in c]
                self.add(
                    "gatehouse top", "wall", put(core((a + o[0], low - 0.3, -0.9), (b - o[1], y + 0.05, FACE - 0.1), self.kit.plain))
                )  # over the dark plane's top
                p, q = dict(S=((x0, z0), (x1, z0)), E=((x1, z0), (x1, z1)), N=((x1, z1), (x0, z1)), W=((x0, z1), (x0, z0)))[f]
                if f == "W" and a > 0.0:  # between the banner and the round tower's crown there is room for one stone, not for a parapet
                    top = m.stop(a, -1, ROOF - 0.02, ROOF + SILL + 0.14, 0.12, -PARAPET - 0.12)
                elif f == "E":
                    top = m.battlement(LEAN, b, ROOF, merlons, c, (True, False))
                else:
                    top = m.battlement(a, b, ROOF, merlons, c, (a > 0.0 and f == "N", b < length))
                self.add("gatehouse top", "wall", stand(top, p, q))
            for (_, a), (b, _) in zip(spans, spans[1:]):  # the floor's edge, and what is seen through its joints
                back = core((a, low - 0.3, -0.9), (b, ROOF - 0.06, FACE - 0.1), self.kit.plain)
                self.add("gatehouse top", "wall", put(joined([m.edge(a, b, ROOF, caps=True), back])))
        for x, z, sx, sz in ((x1, z1, 1, 1), (x0, z1, -1, 1)):
            self.post("gatehouse top", x, z, sx, sz, low, ROOF + SILL - LIP - 0.04)
        turn = z0 + LEAN  # south of here the round towers stand in front of the sides
        self.add("gatehouse roof", "slabs", flat(x0 + 0.35, x1 - 0.35, turn, z1 - 0.35, ROOF + 0.02, 4.0))
        self.add("gatehouse roof", "slabs", flat(x0 + 1.4, x1 - 1.4, z0 + 0.35, turn, ROOF + 0.02, 4.0))
        self.add("gatehouse roof", "slabs", flat(-BRIDGE - 0.5, BRIDGE + 0.5, z1 - 0.35, z1 + 0.03, ROOF + 0.02, 4.0))  # the way to the bridge
        for i, (x, z, r, top, foot) in enumerate(HOUSE_TOWERS):
            self.round("gatehouse tower %d" % (i + 1), x, z, r, top, foot, 81 + i, close=(12.0, 99.0))

    def keep(self):
        """the last building: a wall of large stones between two rook towers, in its middle the way to the next section, under the gate's own arch on
        either side. It is as thick as the grey box's; behind it the way to the next section lies open to the sky (SectionCorridor, 10 m long). The two
        towers stand down in the bailey, where nobody gets to"""
        z, rear, floor = KEEP
        w, k, near = 15.0, HIGH, (26.0, 40.0)  # it ends inside the towers
        y1 = floor + (SILL - LIP - COLLAR) * k
        # its front stands a hand before the grey box's, or the floor and the walls of the way behind it would show in its joints
        for name, seed, low, belts, p, q in (
            ("keep", 91, BAILEY, (W3 - COLLAR * BIG,), (-w, z - 0.48), (w, z - 0.48)),
            ("keep rear", 93, ROOF - 3.0, (), (w, rear), (-w, rear)),
        ):
            front = name == "keep"
            m, (a, ring) = Mason(self.kit, seed, near), self.arch(w, *KEEP_DOOR, 1 if front else -1)
            put = lambda s, p=p, q=q: stand(s, p, q)  # noqa: E731
            self.add(name, "wall", put(a.hole(m.tall(0, 2 * w, low, y1, foot=front, belts=belts), ROOF - 0.05)))
            self.add(name + " back", "dark", put(pierced(backing(2 * w, low - 1, floor - 0.1, 0.62), *a.gap(), ROOF - 0.3)))
            self.add(name + " arch", "gate", put(ring))
            merlons = [w / k + PITCH * i for i in (-1.5, -0.5, 0.5, 1.5)] if front else []
            m.close = tuple(c / k for c in near)
            top = m.battlement(0, 2 * w / k, floor / k, merlons) if front else m.edge(0, 2 * w / k, floor / k)
            self.add(name, "wall", put(moved(larger(top, k), 0, 0, FACE * (1 - k))))
            if front:  # its grating is drawn up; behind it a row of stones laid round the way, a little narrower than the two arches, whose ends it hides
                self.add("keep arch", "gate", put(a.grating(False, hangs=ROOF + 4.5)))
                m.close = near
                self.add(name, "wall", put(m.edge(w - 5.1, w + 5.1, ROOF, caps=True, whole=True)))  # what the arch stands on, beside the bridge
                lap = 0.25  # so far it reaches into either of them: its stones are round at their edges
                z0 = -(rear - z + 0.48 + a.deep) - lap
                high, line = a.deep + lap - z0, a.way(-0.12)
                n = high / COURSE
                long, m.close = np.hypot(*np.diff(line, axis=0).T).sum(), (-99.0, 99.0)
                row = larger(m.row("courses", 0, long / n, 0, COURSE), n)
                self.add("keep way", "wall", put(A.lined(row, line, z0, FACE * n, self.kit.plain)))
        self.add("keep walk", "slabs", flat(-w, w, z + 0.6, rear - 0.35, floor + 0.01, 4.0))
        self.add("keep walk", "slabs", flat(1.0 - w, w - 1.0, rear - 0.5, rear + 4.2, ROOF - 0.06, 4.0))  # beside the way, as far as the rock behind it
        for i, (x, zt, r, top, low) in enumerate(KEEP_TOWERS):
            self.round("keep tower %d" % (i + 1), x, zt, r, top, low, 191 + i, close=(26.0, 99.0))
        # the bridge: its two sides with a roll as the floor's edge, the railings, which stand outside the walk, the piers
        zs, deep = (HOUSE[3], z), 0.6
        x = BRIDGE + deep + 0.04
        for k, (a, b) in enumerate((((-x, zs[1]), (-x, zs[0])), ((x, zs[0]), (x, zs[1])))):
            m = Mason(self.kit, 101 + k)
            d, on = along(a, b)[0], 0.35  # how far it runs on into the walls at its ends
            # the railings begin on the gatehouse's roof and end before the last building's arch
            ends, u, v = m.stops(0.0 if k else 0.24, d - 0.24 if k else d, (True, True), ROOF - 0.02, ROOF + 1.52, deep)
            s = joined(ends + [m.row("courses", -on, d + on, ROOF - 1.5, 1.5 - COLLAR), m.edge(-on, d + on, ROOF), m.rail(u, v, ROOF, 1.2, deep)])
            self.add("keep bridge", "wall", stand(s, a, b))
        self.add("keep bridge", "wall", core((0.5 - x, ROOF - 1.47, -zs[1] - 0.3), (x - 0.5, ROOF - 0.03, 0.3 - zs[0]), self.kit.plain))  # joints, underside
        self.add("keep bridge walk", "slabs", flat(0.25 - x, x - 0.25, zs[0], zs[1] + 3.0, ROOF + 0.015, 4.0))
        for k, zp in enumerate(np.arange(zs[0] + 6.0, zs[1] - 3.0, 9.0)):
            self.box("keep bridge pier %d" % (k + 1), -BRIDGE + 0.1, BRIDGE - 0.1, zp - 1.4, zp + 1.4, BAILEY, ROOF - 1.4, 111 + 4 * k, high=False)

    def all(self):
        self.outer()
        self.middle()
        self.inner()
        self.towers()
        self.great()
        self.house()
        self.keep()
        return self.out
