"""The whole castle of the rampart walk out of the generated pieces, on the grey box's own numbers (RookRampartBuilder): every wall face, tower and
building as a named soup, for the look pictures (place.py) and for Unity (export.py).

Game frame of the numbers: x east, y up, z north. Frame of the soups: x east, y up, z south (the pieces' own: z toward a viewer who stands in the south).
Stones are laid by wall.lay: whole stones of the generated wall, never stretched to fill a gap by more than a few parts in a hundred.
"""

import numpy as np
import parts as K
import soup as S
import tower as T
import wall as W

FACE, ROLL = -0.28, 0.08  # prepare.py's
FOOT, COURSE, COLLAR, LIP = 1.08, 1.28, 0.72, 0.18  # heights: foot roll, a course, collar roll, the sill's slab over it
SILL, PARAPET, MERLON, PITCH = 1.1, 1.5, 2.44, 4.0
THICK = 10.5
MIDST = -0.73  # z where the two halves of a merlon meet
BEND, ROUND_ON = 0.16, 0.14  # how round a building's corners are; how far a row's last stone runs on past them, so that its own rounded end is cut away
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
KEEP = (-21.0, 21.0, 147.0, 44.0)  # x0, x1, z, top
BRIDGE = 3.0


def moved(s, x=0.0, y=0.0, z=0.0, k=1.0):
    """k: a change of height about y = 0"""
    return S.Soup(s.P * np.array([1, k, 1], np.float32) + np.array([x, y, z], np.float32), s.N, s.UV)


def joined(a):
    a = [s for s in a if s is not None and len(s)]
    return S.Soup(np.concatenate([s.P for s in a]), np.concatenate([s.N for s in a]), np.concatenate([s.UV for s in a])) if a else None


def both(a):
    return a + [r.turned() for r in a]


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


def capped(s, x, side, uv, e=0.004, axis=0):
    """the flat end of a roll that was cut at x: plain stone from its rim to the middle of its back. side: 1 = its right end. axis 1: the underside (side
    -1) of a stone that was cut at the height x, from its rim to its middle"""
    d = s.P[:, :, axis] - (x - side * e)
    k = (d.min(1) < 0) & (d.max(1) > 0)
    P, d = s.P[k], d[k]
    rim = []
    for i, j in ((0, 1), (1, 2), (2, 0)):
        t = d[:, i] / np.where(np.abs(d[:, i] - d[:, j]) < 1e-9, 1e-9, d[:, i] - d[:, j])
        rim.append(np.where(((d[:, i] < 0) != (d[:, j] < 0))[:, None], P[:, i] + (P[:, j] - P[:, i]) * t[:, None], np.nan))
    rim = np.stack(rim, 1)
    ok = np.isfinite(rim[:, :, 0])
    rim = rim[ok].reshape(-1, 2, 3)
    if not len(rim):
        return None
    lo, hi = rim.reshape(-1, 3).min(0), rim.reshape(-1, 3).max(0)
    c = [x - side * e, (lo[1] + hi[1]) / 2, lo[2]] if axis == 0 else [(lo[0] + hi[0]) / 2, x - side * e, (lo[2] + hi[2]) / 2]
    c = np.broadcast_to(np.float32(c), (len(rim), 3))
    T = np.stack([rim[:, 0], rim[:, 1], c], 1).astype(np.float32)
    turn = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])[:, axis] * side < 0
    T[turn] = T[turn][:, ::-1]
    N = np.broadcast_to(np.eye(3, dtype=np.float32)[axis] * side, T.shape).copy()
    return S.Soup(T, N, np.broadcast_to(np.float32(uv), (len(T), 3, 2)).copy())


def tucked(s, x, side, reach=3.4, deep=1.0):
    """the end of a face at x bent into the round tower that stands there (the line of the face only touches the tower's drum, so that a straight end would
    lie open before it). side: 1 = the right end. All of it lies inside the grey box's own cylinder"""
    if s is None or not side:
        return s
    a = x - side * reach
    out = [s.cut(0, a, -side)]
    n = 8  # a long triangle has to be cut to be bent
    for i in range(n):
        t = s.slab(0, *sorted((a + side * reach * i / n, a + side * (reach * (i + 1) / n + 9.0 * (i == n - 1)))))
        if len(t):

            def f(p):
                w = np.clip((p[:, 0] - a) * side / reach, 0, 1)
                return p - np.stack([0 * w, 0 * w, deep * w * w * (3 - 2 * w)], 1)

            out.append(t.moved(f))
    return joined(out)


def rounded(s, x, side):
    """a row of blocks taken round the corner of a building: the last stone runs on round a quarter circle's first half, where the next face's first stone
    meets it. x: where the next face's blocks have their front; side: 1 = the corner is at the right end. The row must reach ROUND_ON past x"""
    m = x - side * BEND
    t = s.cut(0, m + side * BEND * np.pi / 4, -side)
    P, N = t.P.copy(), t.N.copy()
    k = (P[:, :, 0] - m) * side > 0
    a = np.where(k, (P[:, :, 0] - m) * side / BEND, 0.0)
    r = np.maximum(BEND + P[:, :, 2] - FACE, 0.02)
    P[:, :, 0] = np.where(k, m + side * r * np.sin(a), P[:, :, 0])
    P[:, :, 2] = np.where(k, FACE - BEND + r * np.cos(a), P[:, :, 2])
    c, d = np.cos(a), np.sin(a) * side
    N[:, :, 0], N[:, :, 2] = t.N[:, :, 0] * c + t.N[:, :, 2] * d, t.N[:, :, 2] * c - t.N[:, :, 0] * d
    return S.Soup(P.astype(np.float32), N.astype(np.float32), t.UV)


def mitred(s, x, side):
    """cut at the corner that lies at x, along the plane half way between this face and the next: side 1 keeps what lies right of it"""
    k = np.float32(side)
    t = S.Soup(s.P + s.P[:, :, 2:3] * np.array([k, 0, 0], np.float32), s.N, s.UV).cut(0, x, side)
    return S.Soup(t.P - t.P[:, :, 2:3] * np.array([k, 0, 0], np.float32), t.N, t.UV)


class Kit:
    """a wall kit (prepare.wall's parts) with its light copy (far): the same stones, a third of the triangles, for whatever nobody comes near"""

    def __init__(self, near, far):
        self.near, self.far = ({k: both(d[k]) for k in ("foot", "courses", "collar")} for d in (near, far))
        self.merlons, at = zip(*(evened(m) for m in near["merlons"]))
        self.merlons_far = [evened(m, a)[0] for m, a in zip(far["merlons"], at)]
        self.plain = plain(self.merlons[0])
        self.hearts = [self.filled(*heart(m)) for m in self.merlons]

    def filled(self, lo, hi):
        """the plain stone inside a merlon, and a flat one that fills the seam between its two halves up to its sides"""
        x = MERLON / 2 - 0.03
        return joined([core(lo, hi, self.plain), core((-x, 0.0, MIDST - 0.12), (x, hi[1] - 0.02, MIDST + 0.12), self.plain)])


class Mason:
    """lays rows of stones. close: (from, to), the heights between which a player or the camera comes near (None: nowhere)"""

    def __init__(self, kit, seed, close=(-99.0, 99.0)):
        self.kit, self.rng, self.used, self.below, self.close, self.last = kit, np.random.default_rng(seed), [], (), close, -1

    def near(self, y):
        return self.close is not None and self.close[0] <= y <= self.close[1]

    def row(self, kind, x0, x1, y, high, corners=(False, False)):
        """stones from x0 to x1 between y and y + high. corners: does the wall turn there (then a row of blocks begins and ends with a whole stone,
        a roll is mitred), or go on into a tower"""
        runs, own = self.kit.near[kind], {"foot": FOOT, "courses": COURSE, "collar": COLLAR}[kind]
        light = None if self.near(y + high / 2) else {id(r): f for r, f in zip(runs, self.kit.far[kind])}
        roll = kind != "courses"
        used = () if roll else self.used
        a, b = (x0 - ROLL - 0.3 if corners[0] and roll else x0), (x1 + ROLL + 0.3 if corners[1] and roll else x1)
        whole = not roll and any(corners)
        if whole:  # x0 and x1 are where the next faces' blocks have their fronts
            a, b = a - ROUND_ON * corners[0], b + ROUND_ON * corners[1]
        best = None
        for _ in range(14 if whole else 1):
            laid, joints, mine = W.lay(runs, a, b, self.below, used, self.rng, whole=whole, tries=120)
            if not whole:
                best = (0, laid, joints, mine, 1.0)
                break
            for n in (len(laid), len(laid) - 1):
                if n < 1:
                    continue
                r, i, j, dx = laid[n - 1]
                k = (b - a) / (r.joints[j] + dx - a)
                if best is None or abs(k - 1) < best[0]:
                    best = (abs(k - 1), laid[:n], joints, mine, k)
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

    def face(self, x0, x1, y0, y1, corners=(False, False), foot=True, belts=()):
        """a whole face: foot roll, courses, a roll at the height of every belt"""
        out, y = [], y0
        if foot:
            out.append(self.row("foot", x0, x1, y, FOOT, corners))
            y += FOOT
        for b in list(belts) + [y1]:
            n = max(1, int(round((b - y) / COURSE)))
            h = (b - y) / n
            inset = [(-FACE if c else 0.0) for c in corners]
            for i in range(n):
                out.append(self.row("courses", x0 + inset[0], x1 - inset[1], y + i * h, h, corners))
            y = b
            if b != y1:
                out.append(self.row("collar", x0, x1, y, COLLAR, corners))
                y += COLLAR
        return joined(out)

    def edge(self, x0, x1, top, corners=(False, False), caps=False):
        """a roll whose top is the edge of a floor. caps: both its ends lie open"""
        s = self.row("collar", x0, x1, top - COLLAR, COLLAR, corners)
        return joined([s, capped(s, x0, -1, self.kit.plain), capped(s, x1, 1, self.kit.plain)]) if caps else s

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
        m = joined([m, capped(m, y0, -1, self.kit.plain, axis=1)])  # it stands out over the wall's face
        return moved(m, x - side * (wide / 2 - 0.02), 0, (z0 + z1) / 2)

    def inside(self, x0, x1, floor, deep=PARAPET, high=None, corners=(False, False)):
        """the roll on the parapet's inner side, from the floor up to the slab"""
        high = SILL - LIP if high is None else high
        s = self.row("collar", -x1, -x0, floor, high, corners)
        s = S.Soup(s.P * np.array([-1, 1, -1], np.float32), s.N * np.array([-1, 1, -1], np.float32), s.UV)
        return moved(s, 0, 0, -deep)

    def stops(self, x0, x1, free, y0, y1, deep):
        """the whole stones at the free ends (left, right) of a parapet between x0 and x1; -> them, and where its rows may end behind them"""
        out = [self.stop(x, side, y0, y1, 0.12, -deep - 0.12) for x, side, f in ((x0, -1, free[0]), (x1, 1, free[1])) if f]
        return out, x0 + 0.3 * free[0], x1 - 0.3 * free[1]

    def battlement(self, x0, x1, floor, merlons, corners=(False, False), free=(False, False)):
        """parapet between x0 and x1 on a wall whose walk lies at `floor`: collar, slab, merlons (their middles), the roll inside. free: which of its ends
        stand open beside a gap"""
        ends, x0, x1 = self.stops(x0, x1, free, floor - 0.02, floor + SILL + 0.14, PARAPET)
        out = ends + [self.row("collar", x0, x1, floor + SILL - LIP - COLLAR, COLLAR, corners), self.inside(x0, x1, floor)]
        x, y = x0, floor + SILL - LIP
        # what lies between the slab and the roll inside: the parapet's own top
        i = [(0.3 if c else 0.0) for c in corners]
        out.append(core((x0 + i[0], floor - 0.02, -PARAPET + 0.2), (x1 - i[1], y - 0.04, FACE - 0.1), self.kit.plain))
        out.append(core((x0 + i[0], floor - 0.02, -PARAPET + 0.08), (x1 - i[1], y - 0.13, -PARAPET + 0.3), self.kit.plain))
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


def walk(p, q, y, in0=PARAPET, in1=THICK, tile=4.0):
    """the slabs of a wall's walk, along it"""
    length, _ = along(p, q)
    s = flat(0, length, 0, 1, 0, 1)
    P = s.P * np.array([1, 0, in1 - in0], np.float32) + np.array([0, y, -in0], np.float32)
    uv = np.stack([P[:, :, 0], -P[:, :, 2]], -1) / tile
    return stand(S.Soup(P, s.N, uv.astype(np.float32)), p, q)


def backing(length, y0, y1, deep=0.5, corners=(False, False)):
    """a dark plane behind a face, so that no joint is see-through. corners: where the building turns it ends behind the next face's stones"""
    a, b = 0.45 * corners[0], length - 0.45 * corners[1]
    P = np.array([(a, y0, -deep), (b, y0, -deep), (b, y1, -deep), (a, y1, -deep)], np.float32)
    t = np.array([(0, 1, 2), (0, 2, 3)])
    N = np.broadcast_to(np.array([0, 0, 1], np.float32), (2, 3, 3)).copy()
    return S.Soup(P[t], N, np.zeros((2, 3, 2), np.float32))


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
        belts=(),
        inside_belts=(),
        bank=None,
        gap=None,
        bare=None,
        close=(-99.0, 99.0),
        reach=(0.3, 0.3),
        stop=99.0,
        bent=0,
    ):
        """one curtain wall: its face from `bottom`, the parapet, the walk, the face to the yard behind it from `inside_bottom`.
        reach: how far the face under the parapet runs on at its two ends, into what stands there. stop: x where the next wall's parapet takes over.
        gap: x between which there is no parapet at all; bare: x west of which the parapet has no merlons. bent: which end (-1, 1) is bent into a tower"""
        length, _ = along(p, q)
        put = lambda s: stand(tucked(s, length if bent > 0 else 0.0, bent), p, q)  # noqa: E731
        e = (np.array(q) - np.array(p)) / length
        m = Mason(self.kit, seed, close)
        x0, x1 = -min(reach[0], 0.3), length + min(reach[1], 0.3)
        a, b = -reach[0], length + reach[1]
        low = floor - COLLAR
        if bank:  # the foot roll lies on the bank of earth, a hand deep in it
            under = m.row("courses", length - 1.6, b, 0.0, bank - FOOT + 0.86) if reach[1] > 1 else None  # where the bank ends beside the gate
            s = joined([under, m.row("foot", a, b, bank - FOOT + 0.86, FOOT), m.face(a, b, bank + 0.86, low, foot=False, belts=belts)])
        else:
            s = m.face(a, b, bottom, low, belts=belts)
        self.add(name, "wall", put(s))
        spans, doors = [(x0, x1)], []
        if gap:
            a, b = sorted(((gap[0] - p[0]) / e[0], (gap[1] - p[0]) / e[0]))
            spans, doors = [(x0, a), (b, x1)], [(a, b)]
        merlons = np.arange(first, length - 1.2 + 0.01, PITCH)
        for a, b in spans:
            y = floor + SILL - LIP - COLLAR
            s = [m.row("courses", -reach[0] if a == x0 else a, length + reach[1] if b == x1 else b, low, y - low)]
            mm = [x for x in merlons if not (bare is not None and p[0] + e[0] * x < bare)]
            s.append(m.battlement(a, min(b, stop), floor, mm, free=(a != x0, b != x1)))
            self.add(name, "wall", put(joined(s)))
        for a, b in doors:
            self.add(name, "wall", stand(m.edge(a, b, floor, caps=True), p, q))
        # it runs on under the parapet; at a corner two walks lie over each other, one a finger lower
        self.add(name + " walk", "slabs", walk(p, q, floor + (0.0 if "wing" in name else 0.01), 0.35))
        self.add(name + " back", "dark", put(backing(length, bottom - 1, floor + 0.9 if not gap else floor - 0.1)))
        # the side to the yard
        b, a = inward(p, q, THICK)
        m = Mason(self.kit, seed + 100, (floor - 1.0, floor))
        s = joined([m.face(-0.3, length + 0.3, inside_bottom, floor - COLLAR, belts=inside_belts), m.edge(-0.3, length + 0.3, floor)])
        self.add(name + " inside", "wall", stand(s, a, b))
        self.add(name + " back", "dark", stand(backing(length, inside_bottom - 1, floor - 0.1), a, b))

    def round(self, name, x, z, r, top, foot, seed, drum=0.0, close=(-99.0, 99.0)):
        """drum: how far a plain drum goes down below its foot"""
        k = r / 6.3
        t, f = self.tower, self.tower_far
        near = lambda y: close[0] <= foot + y * k <= close[1]  # noqa: E731
        out = [T.stack(t["foot"], t["courses"], t["crown"], (top + 1.4 - foot) / k, seed=seed, far=(f["foot"], f["courses"], f["crown"]), near=near)[0]]
        if drum:
            d, _ = T.stack(f["foot"], f["courses"], None, (drum + 0.6) / k / 1.06, seed=seed + 50)
            out.append(S.Soup(d.P * np.float32(1.06) + np.array([0, -drum / k, 0], np.float32), d.N, d.UV))
        s = joined(out)
        self.add(name, "tower", S.Soup(s.P * np.float32(k) + np.array([x, foot, -z], np.float32), s.N, s.UV))

    def box(self, name, x0, x1, z0, z1, bottom, top, seed, belts=(), faces="SENW", foot=True, close=None, back=None, round_=None):
        """the outside of a square building up to `top`; -> its masons, for what stands on it. The corners' stones go round in one. back: how high the
        dark plane behind it goes, if not as high. round_: face -> how it runs into round towers at its left and right end: a number = it ends so far
        before its corner, "bent" = tucked; "" = a corner"""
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
            corners = (ends[0] == "", ends[1] == "")
            self.add(name, "wall", put(m.face(a, length - b, bottom, top, corners, belts=belts, foot=foot)))
            self.add(name + " back", "dark", put(moved(backing(length - a - b, bottom - 1, back or top, corners=corners), a)))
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
            reach = {"outer W": (0.3, 1.4), "outer E": (1.4, 0.3), "outer W wing": (0.3, -2.5), "outer E wing": (-2.5, 0.3)}[n]
            bent = {"outer W": -1, "outer E": 1}.get(n, 0)
            bank, stop = (1.5, 34.0) if n == "outer W" else (None, 99.0)
            self.curtain(n, p, q, first, 0.0, W1, 11 + i, 0.0, bank=bank, reach=reach, stop=stop, bent=bent)
        # over the gate: the parapet before the trapdoors (from 2 m before it, so that the merlon at its corner is one piece), and the passage's walls
        # under them
        p, q = (-2.0, 16.5), (14.72, 16.5)
        m = Mason(self.kit, 21)
        s = m.battlement(0, 16.72, W1, [2.0, 6.0, 10.0, 14.0])
        self.add("outer gate parapet", "wall", stand(s, p, q))
        self.add("gate passage back", "dark", behind(p, q, 3.0, W1 + 0.8, 0.9))
        for i, (a, b) in enumerate((((15.0, 18.0), (0.0, 18.0)), ((0.0, 18.0), (0.0, 27.0)), ((15.0, 27.0), (15.0, 18.0)))):
            m = Mason(self.kit, 25 + i)  # who falls through the trapdoors stands before them
            d = along(a, b)[0]
            self.add("gate passage", "wall", stand(joined([m.face(0, d, 0.0, W1 - 0.25 - COLLAR), m.edge(0, d, W1 - 0.25)]), a, b))
            self.add("gate passage back", "dark", behind(a, b, -1, W1 - 0.3))
        self.add("gate passage floor", "slabs", flat(-0.3, 15.3, 15.0, 27.3, 0.03, 4.0))
        if self.gate is not None:  # its back reaches into the wall
            g = self.gate
            z = np.where(g.P[:, :, 2] < -11.0, -11.0 + (g.P[:, :, 2] + 11.0) * 1.7, g.P[:, :, 2]).astype(np.float32)
            self.add("outer gate", "gate", moved(S.Soup(np.stack([g.P[:, :, 0], g.P[:, :, 1], z], 2), g.N, g.UV), GATE[0], 0, -GATE[2]))

    def middle(self):
        belt = (6.2,)
        for i, (n, (p, q, first)) in enumerate(MIDDLE.items()):
            self.curtain(
                n, p, q, first, 0.0, W2, 31 + i, DITCH, belts=belt, inside_belts=(0.0, 6.2), bare=BRIDGES if n == "middle E" else None, close=(9.0, 99.0)
            )
            # the walk is slanted: what of it would lie on the great tower's floor goes
            m, s = self.out[n + " walk"]
            self.out[n + " walk"] = (m, s.cut(0, GREAT[1] - 0.05, 1) if n == "middle E" else s.cut(0, GREAT[0] + 0.05, -1))

    def inner(self):
        for i, (n, (p, q, first)) in enumerate(INNER.items()):
            west = n == "inner W"
            self.curtain(n, p, q, first, DITCH, W3, 41 + i, BAILEY, belts=(0.0, 7.0, 14.0), gap=DOOR if west else None, close=(9.5 if west else 21.0, 99.0))

    def towers(self):
        for i, (x, z, r, top, foot) in enumerate(TOWERS):
            wall = W1 if z < 50 else W2 if foot > DITCH else W3  # the walk that runs up to it
            self.round("tower %d" % (i + 1), x, z, r, top, foot, 5 + i, drum=6.0 if z > 67.5 and foot > DITCH else 0.0, close=(wall - 6.0, 99.0))

    def great(self):
        x0, x1, z0, z1, top, rim = GREAT
        low = W2 + 0.4
        made = self.box("great tower", x0, x1, z0, z1, 0.0, low, 51, belts=(6.2,), close={f: (13.0, 99.0) for f in "SENW"}, back=W2 - 0.1)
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
                        m.inside(a, b, W2, rim, low + COLLAR - W2, (False, False)),
                        core((a + e[0], W2 - 0.02, -rim + 0.2), (b - e[1], low + COLLAR - 0.04, -0.2), self.kit.plain),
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
        close = dict(S=(29.0, 99.0), E=(29.0, 99.0), N=(28.0, 99.0), W=(19.0, 99.0))
        # its south corners stand inside the two round towers: the front ends in them, the sides are bent into them
        towers = dict(S=(5.25, 5.25), E=("bent", ""), W=("", "bent"))
        made = self.box("gatehouse", x0, x1, z0, z1, DITCH, ROOF - COLLAR, 71, belts=(0.0, 7.0, 14.0, 21.28), close=close, round_=towers)
        y = ROOF + SILL - LIP - COLLAR
        for f, (m, put, length) in made.items():
            spans = [(5.25, length - 5.25) if f == "S" else (0.0, length)]
            if f == "W":  # from the north end southward: nothing over the banner
                spans = [(0.0, z1 - BANNER[1]), (z1 - BANNER[0], length)]
            if f == "N":
                spans = [(0.0, x1 - BRIDGE - 0.4), (x1 + BRIDGE + 0.4, length)]
            for a, b in spans:
                c = (a == 0.0 and f != "E", b == length and f != "W")
                merlons = [1.5] + list(np.arange(5.25, length - 1.0, PITCH))
                i = [(-FACE if t else 0.0) for t in c]
                o = [(0.4 if t else 0.03) for t in c]
                fill = core((a + o[0], ROOF - COLLAR - 0.3, -0.9), (b - o[1], y + 0.05, FACE - 0.1), self.kit.plain)  # over the dark plane's top
                free = (a > 0.0 and f == "N", b < length and f in "WN")
                if f == "W" and a > 0.0:  # before the round tower, into which the rest of it is bent: this stone stands straight
                    t = moved(m.stop(a, -1, ROOF - 0.02, ROOF + SILL + 0.14, 0.12, -PARAPET - 0.12), z=-0.14)
                    self.add("gatehouse top", "wall", stand(t, (x0, z1), (x0, z0)))
                s = [fill, m.row("courses", a + i[0], b - i[1], ROOF - COLLAR, y - ROOF + COLLAR, c), m.battlement(a, b, ROOF, merlons, c, free)]
                self.add("gatehouse top", "wall", put(joined(s)))
            for (_, a), (b, _) in zip(spans, spans[1:]):
                self.add("gatehouse top", "wall", put(m.edge(a, b, ROOF, caps=True)))
        for x, z, sx, sz in ((x1, z1, 1, 1), (x0, z1, -1, 1)):
            self.post("gatehouse top", x, z, sx, sz, ROOF - COLLAR, ROOF + SILL - LIP - 0.04)
        self.add("gatehouse roof", "slabs", flat(x0 + 0.35, x1 - 0.35, z0 + 0.35, z1 - 0.35, ROOF + 0.02, 4.0))
        self.add("gatehouse roof", "slabs", flat(-BRIDGE - 0.5, BRIDGE + 0.5, z1 - 0.35, z1 - 0.02, ROOF + 0.02, 4.0))  # the way to the bridge
        for i, (x, z, r, top, foot) in enumerate(HOUSE_TOWERS):
            self.round("gatehouse tower %d" % (i + 1), x, z, r, top, foot, 81 + i, close=(20.0, 99.0))

    def keep(self):
        x0, x1, z, top = KEEP
        p, q = (x0, z), (x1, z)
        m = Mason(self.kit, 91, (27.0, 37.0))
        s = joined([m.face(0, x1 - x0, BAILEY, top - COLLAR, (True, True), belts=(ROOF - COLLAR, 36.6)), m.edge(0, x1 - x0, top, (True, True))])
        s = stand(s, p, q)
        # the door: 6 m wide, 5 m high over the bridge
        c = s.P.mean(1)
        door = (np.abs(c[:, 0]) < 9) & (c[:, 1] > 26) & (c[:, 1] < 40)
        a, rest = s.pick(door), s.pick(~door)
        side = [a.cut(0, -BRIDGE, -1), a.cut(0, BRIDGE, 1)]
        mid = a.slab(0, -BRIDGE, BRIDGE)
        self.add("keep", "wall", joined([rest, *side, mid.cut(1, ROOF + 5.0, 1), mid.cut(1, ROOF - 0.02, -1)]))
        for i, (a, b) in enumerate((((x0, z), (-BRIDGE - 0.4, z)), ((BRIDGE + 0.4, z), (x1, z)))):
            self.add("keep back", "dark", behind(a, b, BAILEY - 1, top - 0.2, corners=(i == 0, i == 1)))
        self.add("keep back", "dark", behind((-BRIDGE - 0.4, z), (BRIDGE + 0.4, z), ROOF + 5.4, top - 0.2))
        self.add("keep back", "dark", behind((-BRIDGE - 0.4, z), (BRIDGE + 0.4, z), BAILEY, ROOF - 0.4))
        # its two sides, 3 m deep, and the way in
        for i, (a, b) in enumerate((((x1, z), (x1, z + 6.0)), ((x0, z + 6.0), (x0, z)))):
            m = Mason(self.kit, 95 + i, None)
            c = (i == 0, i == 1)
            self.add("keep", "wall", stand(joined([m.face(0, 6.0, BAILEY, top - COLLAR, c, belts=(ROOF - COLLAR, 36.6)), m.edge(0, 6.0, top, c)]), a, b))
        for i, (a, b) in enumerate((((-BRIDGE, z), (-BRIDGE, z + 3.0)), ((BRIDGE, z + 3.0), (BRIDGE, z)))):
            m = Mason(self.kit, 97 + i, None)
            self.add("keep", "wall", stand(m.face(0, 3.0, ROOF, ROOF + 5.0, foot=False), a, b))
        # the bridge: its two sides with a roll as the floor's edge, the railings, the piers
        zs = (123.0, z)
        for i, (a, b) in enumerate((((-BRIDGE, zs[1]), (-BRIDGE, zs[0])), ((BRIDGE, zs[0]), (BRIDGE, zs[1])))):
            m = Mason(self.kit, 101 + i)
            d = along(a, b)[0]
            ends, u, v = m.stops(0, d, (i == 1, i == 0), ROOF - 0.02, ROOF + 0.3 + COLLAR + 0.32, 0.6)  # where they begin on the gatehouse's roof
            s = joined(
                ends
                + [
                    m.row("courses", 0, d, ROOF - 1.5, 1.5 - COLLAR),
                    m.edge(0, d, ROOF),
                    m.row("courses", u, v, ROOF, 0.3),
                    m.row("collar", u, v, ROOF + 0.3, COLLAR),
                    m.sill(u, v, ROOF + 0.3 + COLLAR, 0.18, 0.6),
                    m.inside(u, v, ROOF, 0.6, 0.3 + COLLAR),
                    core((u + 0.03, ROOF - 0.02, -0.52), (v - 0.03, ROOF + 0.3 + COLLAR + 0.08, FACE - 0.06), self.kit.plain),
                ]
            )
            self.add("keep bridge", "wall", stand(s, a, b))
        self.add("keep bridge walk", "slabs", flat(-BRIDGE + 0.3, BRIDGE - 0.3, zs[0], zs[1] + 3.0, ROOF + 0.015, 4.0))
        under = flat(-BRIDGE + 0.4, BRIDGE - 0.4, zs[1], zs[0], ROOF - 1.4, 1.0)  # seen from below
        self.add("keep bridge back", "dark", S.Soup(under.P, -under.N, under.UV))
        for i, zp in enumerate(np.arange(zs[0] + 6.0, zs[1] - 3.0, 9.0)):
            self.box("keep bridge pier %d" % (i + 1), -BRIDGE + 0.1, BRIDGE - 0.1, zp - 1.4, zp + 1.4, BAILEY, ROOF - 1.4, 111 + 4 * i)

    def all(self):
        self.outer()
        self.middle()
        self.inner()
        self.towers()
        self.great()
        self.house()
        self.keep()
        return self.out
