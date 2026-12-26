"""The land round the castle, as concept A shows it from above: the rock the castle stands on, a river in its gorge on three sides, meadows with hills.

The grey box has only the castle's own ground. Beyond x +-69 and z -18 nothing was drawn, and from the walls one looked into the sky's grey lower half.
Everything here is a picture without a collider: whoever leaves the grey box's ground falls as before. So nothing that looks like firm ground lies beyond
that ground but a lip two feet wide, and the gorge begins right there.

Frame in here: x east, z north, metres; the soups come out in the pieces' frame (z to the viewer, south). A path has the open side, the gorge, on its
right hand: whoever looks at its rocks from there sees it run from left to right.
"""

import numpy as np
import soup as S

WATER, BED = -18.0, -20.5  # the river's surface; how deep the rocks go under it
DITCH, BAILEY = -6.0, 14.0
RIDGE, BEYOND = 29.6, 26.5  # the ground behind the keep, right under the next section's floor (30), and farther on, where others follow
CASTLE = (0.0, 60.0)
END = 1400.0  # the haze is whole there (GameSky.HazeEnd)
SIDE, SOUTH = 69.75, -18.75  # where the rock's edge runs: the grey box's ground ends at 69 and -18
COURT = (21.5, 157.8, 192.2)  # x to both sides, z: the next section (three courts, all 44 by 36 m) stands here; its moat is deeper than the ridge is high
FLAT = (67.5, -16.5, 157.0)  # the flat sheets of ground end here, x, south and north; what lies between them and the edge is made here
TOWERS = {-1: ((66.0, 42.0), (66.0, 81.0), (63.0, 100.5)), 1: ((66.0, 42.0), (66.0, 75.0), (63.0, 100.5))}  # x, z: those that stand over the edge
ROUND = 9.6  # how far the ground reaches round such a tower's middle
SLOW = (1.0, 190.0)  # the meadows' slow light and dark (place.SLOW), so many metres across
# the river's looks (PR_Water.shader): the concept's deep blue, waves 14 m long, hardly a glint; colours as Unity's materials have them (sRGB)
RIVER = dict(
    colours=dict(_DeepColor=(0.01, 0.24, 0.41, 1), _ShallowColor=(0.10, 0.47, 0.66, 1), _SkyColor=(0.33, 0.57, 0.82, 1)),
    floats=dict(_WaveScale=0.07, _WaveStrength=0.8, _WaveSpeed=0.035, _FresnelPower=4, _Glint=0.15, _GlintSharpness=320),
)


# ---------------------------------------------------------------- lines


def soft(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def length(p):
    return np.concatenate([[0], np.cumsum(np.hypot(*np.diff(p[:, :2], axis=0).T))])


def even(p, step):
    """a line with its points about `step` apart"""
    d = length(p)
    t = np.linspace(0, d[-1], max(2, int(round(d[-1] / step)) + 1))
    return np.stack([np.interp(t, d, p[:, i]) for i in range(p.shape[1])], 1)


def spline(points, step=1.0):
    """a smooth line through the points (Catmull-Rom, centripetal)"""
    p = np.asarray(points, float)
    p = np.concatenate([[2 * p[0] - p[1]], p, [2 * p[-1] - p[-2]]])
    out = []
    for a, b, c, d in zip(p, p[1:], p[2:], p[3:]):
        t = np.concatenate([[0], np.cumsum([max(np.linalg.norm(v), 1e-6) ** 0.5 for v in (b - a, c - b, d - c)])])
        u = np.linspace(t[1], t[2], 24, endpoint=False)[:, None]
        at = lambda i, j, v, w: ((t[j] - u) * v + (u - t[i]) * w) / (t[j] - t[i])  # noqa: E731
        ab, bc, cd = at(0, 1, a, b), at(1, 2, b, c), at(2, 3, c, d)
        out.append(at(1, 2, at(0, 2, ab, bc), at(1, 3, bc, cd)))
    return even(np.concatenate([*out, p[-2:-1]]), step)


def rounded(p, by):
    """a line with its corners softened over about `by` metres; its ends stay"""
    q = even(np.asarray(p, float), 0.25)
    n = int(by * 3 / 0.25)
    w = np.exp(-0.5 * (np.arange(-n, n + 1) * 0.25 / by) ** 2)
    ends = lambda e, o: 2 * e - o  # noqa: E731
    long = np.concatenate([ends(q[0], q[n:0:-1]), q, ends(q[-1], q[-2 : -n - 2 : -1])])
    return np.stack([np.convolve(long[:, i], w / w.sum(), "valid") for i in range(q.shape[1])], 1)


def right(p):
    """the way to the right hand at every point"""
    d = np.gradient(p[:, :2], axis=0)
    d /= np.maximum(np.linalg.norm(d, axis=1, keepdims=True), 1e-9)
    return np.stack([d[:, 1], -d[:, 0]], 1)


def wander(p, by, wide, seed):
    """pushed to and fro sideways by up to `by`, in waves about `wide` long"""
    s = length(p)
    a = np.random.default_rng(seed).uniform(0, 2 * np.pi, 3)
    w = 0.55 * np.sin(s * 2 * np.pi / wide + a[0]) + 0.3 * np.sin(s * 4.7 * np.pi / wide + a[1]) + 0.15 * np.sin(s * 11.0 * np.pi / wide + a[2])
    q = p.copy()
    q[:, :2] += right(p) * (w * by)[:, None]
    return q


def rim_of(side, z0, z1, towers, out=SIDE):
    """the castle rock's west (-1) or east (1) edge from z0 to z1, swinging out round the towers that stand over it"""
    z = np.arange(z0, z1 + 0.01, 0.25)
    x = np.full(len(z), out)
    for tx, tz in towers:
        x = np.maximum(x, tx + np.sqrt(np.maximum(ROUND**2 - (z - tz) ** 2, 0)) * (np.abs(z - tz) < ROUND))
    return np.stack([side * x, z], 1)


def mirrored(p):
    return p[::-1] * np.array([-1, 1] + [1] * (p.shape[1] - 2))


class Edges:
    """every line of rock: name -> points (x, z, top)"""

    def __init__(self):
        w, e = TOWERS[-1], TOWERS[1]
        flat = lambda p, y: np.concatenate([p, np.full((len(p), 1), y)], 1)  # noqa: E731
        # the lawn's: from inside the middle wall's west tower round the south to its east tower
        west = rim_of(-1, SOUTH + 6, 71.0, w[:1])[::-1]
        east = rim_of(1, SOUTH + 6, 65.0, e[:1])
        corner = [(-SIDE - 1.3, SOUTH + 1.5), (-SIDE - 0.2, SOUTH - 0.6), (-SIDE + 2.0, SOUTH - 1.0), (-SIDE + 7, SOUTH)]
        lawn = np.concatenate([[(-61.0, 76.0), (-66.0, 73.2)], west, corner, [(-x, z) for x, z in corner[::-1]], east, [(66.0, 67.2), (61.0, 70.0)]])
        self.lawn = flat(wander(even(rounded(lawn, 1.0), 1.0), 0.22, 9.0, 3), 0.0)
        # the bailey's, eight metres and more above the river's other rocks
        bailey = np.concatenate([[(61.0, 104.0), (66.5, 105.4)], rim_of(1, 108.0, 154.5, ()), [(66.0, 157.5), (48.0, 158.0)]])
        self.bailey_east = flat(wander(even(rounded(bailey, 1.0), 1.0), 0.22, 9.0, 4), BAILEY)
        self.bailey_west = flat(wander(even(rounded(mirrored(bailey), 1.0), 1.0), 0.22, 9.0, 5), BAILEY)
        # the ditch's mouths, the ledge below the bailey, and on along the river to the north
        arms = dict(
            east=((79.0, 172.0), (87.0, 196.0), (108.0, 221.0), (145.0, 240.0), (200.0, 250.0), (270.0, 247.0), (345.0, 232.0)),
            west=((-80.0, 176.0), (-93.0, 204.0), (-122.0, 233.0), (-168.0, 256.0), (-235.0, 276.0), (-310.0, 294.0), (-385.0, 306.0)),
        )
        for name, side, towers, start in (("east", 1, e[1:], 58.0), ("west", -1, w[1:], 63.0)):
            near = rim_of(side, start, 92.0, towers)
            near[:, 0] -= side * 1.6 * soft((start + 5 - near[:, 1]) / 5)  # it comes out from under the lawn's rock
            ledge = rim_of(side, 96.0, 152.0, (), SIDE + 5.0)
            p = rounded(np.concatenate([near, [(side * 71.5, 93.8)], ledge]), 1.4)
            arm = spline([(side * (SIDE + 5.0), 150.0), (side * 75.6, 160.0), *arms[name]], 1.0)
            p = even(np.concatenate([p[p[:, 1] < 150.0], arm]), 1.0)
            s = length(p)
            k = s[np.argmin(np.abs(p[:, 1] - 150.0) + 9 * (np.abs(p[:, 0]) > 77))]  # where the river leaves the castle
            top = DITCH + 7.0 * soft((s - k + 14) / 26) + 4.0 * soft((s - k - 20) / 60)
            p = wander(np.concatenate([p, top[:, None]], 1), 0.25, 9.0, 6 + side)
            setattr(self, name, p if side == 1 else p[::-1])
        # the river's other bank, from the north-east round the south to the north-west
        far = spline(
            [
                *((362.0, 214.0), (290.0, 211.0), (215.0, 212.0), (164.0, 202.0), (134.0, 180.0), (121.0, 148.0), (116.0, 108.0), (121.0, 66.0), (117.0, 24.0)),
                *((108.0, -18.0), (88.0, -49.0), (54.0, -64.0), (14.0, -61.0), (-26.0, -67.0), (-62.0, -63.0), (-94.0, -45.0), (-113.0, -10.0)),
                *((-116.0, 32.0), (-122.0, 74.0), (-117.0, 116.0), (-122.0, 152.0), (-139.0, 187.0), (-172.0, 214.0), (-225.0, 235.0), (-300.0, 256.0)),
                (-392.0, 284.0),
            ],
            1.0,
        )
        far = wander(wander(far, 2.2, 46.0, 11), 0.5, 13.0, 12)
        s = length(far)
        top = 0.9 * np.sin(s / 41.0) + 0.55 * np.sin(s / 17.3 + 1.2) + 0.3
        self.far = np.concatenate([far, top[:, None]], 1)
        # the rock behind the bailey, open to the south: the ridge goes on behind the keep, higher
        step = spline([(-67.0, 158.4), (-60.0, 156.2), (-48.0, 154.6), (-34.0, 154.9), (-19.0, 153.4), (19.0, 153.4), (33.0, 154.8), (47.0, 154.4), (60.0, 156.4), (67.0, 158.4)])
        self.step = np.concatenate([step, height(self, *step.T)[:, None]], 1)

    def banks(self):
        return self.far, self.west, self.east

    def rims(self):
        """the meadow's edges as the turf over them has its points: the far bank from the north-east to the north-west, the west arm down to the
        castle, the step behind the bailey, the east arm. One after the other they run once round everything that is not meadow"""
        return even(self.far, 1.6), even(self.west[self.west[:, 1] > 158.4], 1.6), even(self.step, 1.0), even(self.east[self.east[:, 1] > 158.4], 1.6)

    def hole(self):
        """the ring round everything that is not meadow: the river and the castle"""
        return np.concatenate(self.rims())[:, :2]


# ---------------------------------------------------------------- the meadows' shape


def hills():
    """x, z, how wide, how high: low ones near the river, high ones on the horizon"""
    r = np.random.default_rng(20)
    out = []
    for n, near, far, wide, high in ((11, 190, 330, (75, 125), (5, 12)), (15, 400, 700, (130, 230), (14, 27)), (22, 820, 1330, (220, 380), (34, 60))):
        for i in range(n):
            a = (i + r.uniform(0.15, 0.85)) / n * 2 * np.pi
            d = r.uniform(near, far)
            x, z = CASTLE[0] + d * np.sin(a), CASTLE[1] + d * np.cos(a)
            w = r.uniform(*wide)
            h = r.uniform(*high)
            if z > 150 and abs(x) < 95 + w * 0.7:  # the course goes on there, on the ridge
                continue
            out.append((x, z, w, h))
    return np.array(out)


HILLS = hills()


def nearest(x, z, lines):
    """-> metres to the nearest of the lines, that line's top there"""
    p = np.concatenate([q[::2] for q in lines])
    best, top = np.full(x.shape, np.inf), np.zeros(x.shape)
    fx, fz = x.ravel(), z.ravel()
    b, t = best.ravel(), top.ravel()
    for i in range(0, len(fx), 4000):
        d = np.hypot(fx[i : i + 4000, None] - p[:, 0], fz[i : i + 4000, None] - p[:, 1])
        k = d.argmin(1)
        b[i : i + 4000], t[i : i + 4000] = d[np.arange(len(k)), k], p[k, 2]
    return b.reshape(x.shape), t.reshape(x.shape)


def height(edges, x, z):
    """how high the meadow is"""
    x, z = np.asarray(x, float), np.asarray(z, float)
    d, top = nearest(x, z, edges.banks())
    q = np.zeros(x.shape)
    for hx, hz, w, h in HILLS:
        r = np.clip(((x - hx) ** 2 + (z - hz) ** 2) / w**2, 0, 1)
        q += (h * (1 - r) ** 2) ** 3
    roll = np.cbrt(q) + 0.8 + 0.7 * np.sin(x / 43.0 + 0.6) * np.cos(z / 57.0) + 0.5 * np.sin(z / 27.0 + x / 71.0)
    north = soft((z - 140) / 8)
    ridge = (RIDGE + (BEYOND - RIDGE) * soft((z - 205) / 50)) * (1 - soft((np.abs(x) - 40) / 80)) * north
    inner = north * soft((nearest(x, z, (edges.far,))[0] - d) / 6)  # on the castle's side of the river
    k = soft(d / (60 - 38 * inner * (1 - soft((z - 160) / 90))))
    return top * (1 - k) + np.maximum(roll, ridge) * k


# ---------------------------------------------------------------- meshes


def soup(p, n, t):
    """points (x, y, z north), normals, triangles -> a soup whose uv are metres"""
    turn = np.array([1, 1, -1.0])
    P, N = (p * turn)[t], (n * turn)[t]
    g = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
    k = (g * N.mean(1)).sum(1) < 0
    P[k], N[k] = P[k][:, ::-1], N[k][:, ::-1]
    return S.Soup(P.astype(np.float32), N.astype(np.float32), np.stack([P[..., 0], -P[..., 2]], -1).astype(np.float32))


def ribbon(rows, up=None):
    """rows of points side by side -> a skin over them; its normals from its own shape, or straight up"""
    p = np.stack(rows)  # rows, along, 3
    if up:
        n = np.broadcast_to([0, 1.0, 0], p.shape)
    else:
        a, b = np.gradient(p, axis=0), np.gradient(p, axis=1)
        n = np.cross(a, b)
        n /= np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-9)
        n *= np.where((n * [0, 1, 0]).sum(-1).mean() < 0, -1, 1)
    r, w = p.shape[:2]
    i = (np.arange(r - 1)[:, None] * w + np.arange(w - 1)).ravel()
    t = np.concatenate([np.stack([i, i + 1, i + w + 1], 1), np.stack([i, i + w + 1, i + w], 1)])
    return soup(p.reshape(-1, 3), n.reshape(-1, 3), t)


LIP = ((0.0, 0.0), (0.3, -0.03), (0.52, -0.16), (0.64, -0.42), (0.6, -0.8), (0.4, -1.15))  # how the turf hangs over the rock: out, down


def turf(path, seed, step=None, inner=None):
    """the turf's edge along a line of rock: bent over it, here more, there less. inner: points where the flat ground ends, joined up to it;
    without a step the line's own points, which the meadow's edge has too"""
    p = even(path, step) if step else path
    r, s = right(p), length(p)
    a = np.random.default_rng(seed).uniform(0, 2 * np.pi, 4)
    k = 1 + 0.32 * np.sin(s * 1.1 + a[0]) + 0.22 * np.sin(s * 2.9 + a[1]) + 0.14 * np.sin(s * 5.3 + a[2])
    h = 1 + 0.3 * np.sin(s * 0.7 + a[3]) + 0.25 * np.sin(s * 2.3 + a[0])
    h *= 1 + 1.6 * np.abs(np.gradient(p[:, 2], s))  # as thick on a slope as on the level
    rows = [np.stack([p[:, 0] + r[:, 0] * o * k, p[:, 2] + y * h, p[:, 1] + r[:, 1] * o * k], 1) for o, y in LIP]
    out = ribbon(rows)
    if inner is not None:
        q = inner(p)
        out = out + ribbon([np.stack([q[:, 0], p[:, 2], q[:, 1]], 1), rows[0]], up=True)
    return out


def ground(edges):
    """name -> [(material, soup)]: the strips between the castle's flat sheets of ground and the rock's edge, the turf bent over it"""
    x1, z0, z1 = FLAT
    # for a point of the edge the flat sheet's own nearest one
    lawn = lambda p: np.stack([np.clip(p[:, 0], -x1, x1), np.maximum(p[:, 1], z0)], 1)  # noqa: E731
    wall = lambda p: np.stack([np.clip(p[:, 0], -x1, x1), np.minimum(p[:, 1], z1 - 4)], 1)  # noqa: E731
    out = {"lawn edge": [("lawn", turf(edges.lawn, 21, 0.8, lawn))]}
    for i, (name, low, high) in enumerate((("west", edges.west, edges.bailey_west), ("east", edges.east, edges.bailey_east))):
        out["bailey edge " + name] = [("lawn", turf(high, 31 + i, 0.8, wall))]
        near = low[low[:, 1] < 162.0] if name == "east" else low[low[:, 1] < 162.0]
        mouth = near[:, 1] < 103.0
        out["ditch mouth " + name] = [("ditch", turf(near[mouth], 41 + i, 0.8, wall)), ("lawn", turf(near[~mouth], 43 + i, 0.8, wall))]
    return out


def spacing(d):
    """how far apart the meadow's points lie, d metres from the river"""
    return 5.0 + 0.085 * d


def points(edges, seed=5):
    """where the meadow gets its points: close together by the river, ever wider apart toward the horizon"""
    r = np.random.default_rng(seed)
    apart = spacing
    out = []
    c = spacing(0)
    while c < 160:
        half = END if c > 20 else 620.0
        n = int(half / c)
        i, j = np.meshgrid(np.arange(-n, n + 1), np.arange(-int(n * 1.16), int(n * 1.16) + 1))
        x = CASTLE[0] + (i + 0.5 * (j % 2)).ravel() * c + r.uniform(-0.2, 0.2, i.size) * c
        z = CASTLE[1] + (j * 0.8660254).ravel() * c + r.uniform(-0.2, 0.2, i.size) * c
        k = np.hypot(x - CASTLE[0], z - CASTLE[1]) < END - 0.5 * c
        x, z = x[k], z[k]
        d = nearest(x, z, edges.banks())[0]
        d = np.minimum(d, nearest(x, z, (edges.step,))[0])
        a = apart(d)
        k = (a >= c * 0.8) & (a < c * 1.6) & (d > 0.75 * a)
        out.append(np.stack([x[k], z[k]], 1))
        c *= 2
    a = np.arange(0, 2 * np.pi, 110.0 / END)
    out.append(np.stack([CASTLE[0] + END * np.sin(a), CASTLE[1] + END * np.cos(a)], 1))
    return np.concatenate(out)


def inside(p, ring):
    """which points lie within a closed line"""
    x, z = p[:, 0], p[:, 1]
    a, b = ring, np.roll(ring, -1, 0)
    out = np.zeros(len(p), bool)
    for (ax, az), (bx, bz) in zip(a, b):
        if az != bz:
            k = (az > z) != (bz > z)
            out ^= k & (x < (bx - ax) * (z - az) / (bz - az) + ax)
    return out


def meadow(edges):
    """name -> [(material, soup)]: the meadows and hills out to the haze, the turf over the river's rocks"""
    import bpy  # noqa: F401  (outside Blender it is what brings mathutils)
    from mathutils import Vector
    from mathutils.geometry import delaunay_2d_cdt

    rims = edges.rims()
    ring, tops = (np.concatenate(rims)[:, i] for i in ([0, 1], 2))
    cx, z0, z1 = COURT
    hole = even(np.array([(-cx, z0), (cx, z0), (cx, z1), (-cx, z1), (-cx, z0)]), 7.0)[:-1]
    free = points(edges)
    x, z = free.T
    free = free[~inside(free, ring) & ((np.abs(x) > cx + 2) | (z < z0 - 2) | (z > z1 + 2))]
    p = np.concatenate([ring, hole, free])
    n, m = len(ring), len(hole)
    closed = [(i, (i + 1) % n) for i in range(n)] + [(n + i, n + (i + 1) % m) for i in range(m)]
    v, _, t, own, *_ = delaunay_2d_cdt([Vector(q) for q in p], closed, [], 0, 1e-4, True)
    v, t = np.array([tuple(q) for q in v]), np.array(t)
    mid = v[t].mean(1)
    t = t[~inside(mid, ring) & ~inside(mid, hole)]
    x, z = v.T
    y = height(edges, x, z)
    for i, q in enumerate(own):  # on the edge just the turf's own points: no gap between the two
        if q and min(q) < n:
            y[i] = tops[min(q)]
    e = 0.35 * spacing(nearest(x, z, edges.banks())[0])
    normal = np.stack([(height(edges, x - e, z) - height(edges, x + e, z)) / (2 * e), np.ones(len(x)), (height(edges, x, z - e) - height(edges, x, z + e)) / (2 * e)], 1)
    normal /= np.linalg.norm(normal, axis=1, keepdims=True)
    q = np.stack([x, y, z], 1)
    mid = v[t].mean(1)
    north = (mid[:, 1] > 150) & (np.abs(mid[:, 0]) < 60 + (mid[:, 1] - 150) * 1.4)
    parts = dict(north=north, south=~north & (mid[:, 1] < -20) & (np.abs(mid[:, 0]) < 60 - mid[:, 1]))
    rest = ~parts["north"] & ~parts["south"]
    parts.update(west=rest & (mid[:, 0] < 0), east=rest & (mid[:, 0] >= 0))
    out = {"meadow " + k: [("meadow", soup(q, normal, t[i]))] for k, i in parts.items()}
    out["bank"] = [("meadow", turf(rims[0], 51))]
    out["bank by the ridge"] = [("meadow", turf(rims[1], 52) + turf(rims[3], 53) + turf(rims[2], 54))]
    return out


def river(edges):
    """the water between the rocks: one sheet that runs on under both banks"""
    a = even(edges.far, 1.0)
    inner = np.concatenate([edges.west[edges.west[:, 1] > 78.0], edges.lawn[(edges.lawn[:, 1] < 60.0)], edges.east[edges.east[:, 1] > 72.0]])
    n = 170
    f = np.linspace(0, 1, n)
    pick = lambda p, t: np.stack([np.interp(t, length(p) / length(p)[-1], p[:, i]) for i in (0, 1)], 1)  # noqa: E731
    b = pick(inner[::-1], f)  # from the north-east too
    # the far bank's point opposite each point of the castle's side: along equal shares of the way, set right by nearness
    t = f.copy()
    for _ in range(3):
        d = np.hypot(*(pick(a, np.linspace(0, 1, 1200))[None] - b[:, None]).transpose(2, 0, 1))
        t = np.maximum.accumulate(0.5 * t + 0.5 * np.linspace(0, 1, 1200)[d.argmin(1)])
    c = pick(a, t)
    away = (c - b) / np.linalg.norm(c - b, axis=1, keepdims=True)
    rows = [np.stack([q[:, 0], np.full(n, WATER), q[:, 1]], 1) for q in (b - away * 7, b + away * 2, (b + c) / 2, c - away * 2, c + away * 7)]
    return {"river": [("river", ribbon(rows, up=True))]}


def all_(edges=None):
    edges = edges or Edges()
    return {**ground(edges), **meadow(edges), **river(edges)}


if __name__ == "__main__":
    import time

    t0 = time.time()
    made = all_()
    for k, v in made.items():
        for m, s in v:
            lo, hi = s.box()
            print("%-20s %-7s %6d triangles  x %.0f..%.0f  y %.1f..%.1f  z %.0f..%.0f" % (k, m, len(s), lo[0], hi[0], lo[1], hi[1], -hi[2], -lo[2]))
    print("%.1f s" % (time.time() - t0))
