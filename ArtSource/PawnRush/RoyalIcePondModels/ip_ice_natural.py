"""Natural (polar sea-ice) tops and edges for the royal ice pond's ice (R1120 2026-12-21). The user: "얼음판 지형이 딱
매끄럽고 딱 각이 져 있는 느낌이야 이 부분도 지형을 남극 빙판같은 느낌으로 경로를 해줘 단 지금 있는 경로는 틀어지면
안돼", then "재질이나 텍스쳐는 완벽해 바꿀 필요는 없어" - only the shape changes; the material slots stay ("ice", "snow").

Where pawns walk nothing moves: the top stays within 2 cm of the grey box's top (z 0), and the edge the eye reads (the
rounded lip) within a few centimetres of the grey box's edge - in by 0 - 10 cm, bitten up to 16 cm more here and there,
the corners rounded off (up to 0.3 m in). What changes is what nobody stands on:
- the top (Top): a sheet of old plates frozen together - each a few millimetres up or down, low pressure seams between
  some, a gentle swell - all within 2 cm, and flat towards a sawn cut (the saw's rails run there);
- a natural edge (facing the water): broken, not cut - its line wanders with bites out of it and its corners rounded
  off; the lip rounded over, the face in rough rounded facets, a notch at the waterline (the water stands 0.3 m under the
  top) and under the water a foot that runs out 0.1 - 1 m (seen through the solved water), then back under;
- a sawn edge (the saw strips; where the jetty is built on the band): square, with a 12 mm arris;
- brash: broken pieces floating off the natural edges (no colliders; the water's mask takes their waterlines, so the
  water and its slush go round them).
Used by ip_saws.py (the band, Z1); the same calls fit any slab with a top grid and a boundary loop (Z2's floes).
"""
import math
import random

from mathutils import Matrix, Vector

ZV = Vector((0.0, 0.0, 1.0))
WATER = -0.3            # the still water under the ice's top (RoyalIcePondTimes.WaterY in the builder's frame)
INSET = .05             # a natural edge's top line stands this far in from the grey box's edge, wandering 5 cm
ARRIS = .012            # a sawn edge's: its face is the grey box's
FALL = 1.6              # metres into the top over which an edge's inset fades (the largest inset stays far under it)


def _hash(ix, iy, seed):
    h = (ix * 374761393 + iy * 668265263 + seed * 1442695041) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((h ^ (h >> 16)) & 0xFFFFFF) / float(0xFFFFFF)


def noise2(x, y, seed=0):
    """Smooth value noise, 0 - 1."""
    ix, iy = math.floor(x), math.floor(y)
    fx, fy = x - ix, y - iy
    ux, uy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a, b = _hash(ix, iy, seed), _hash(ix + 1, iy, seed)
    c, d = _hash(ix, iy + 1, seed), _hash(ix + 1, iy + 1, seed)
    lo, hi = a + (b - a) * ux, c + (d - c) * ux
    return lo + (hi - lo) * uy


def noise1(s, seed=0):
    """Smooth noise along a line, -1 - 1."""
    return noise2(s, 7.31 + seed * .173, seed) * 2.0 - 1.0


def smooth(e0, e1, x):
    t = min(1.0, max(0.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


class Top:
    """The ice's top over the builder's frame: z (metres, about 0) at (x, y) - plates frozen together, within 2 cm."""

    LOW, HIGH = -.02, .02

    def __init__(self, seeds, seed):
        rng = random.Random(seed)
        self.seed = seed
        self.plates = [(Vector((x, y, 0.0)), rng.uniform(-.007, .007)) for x, y in seeds]
        self.cell = 6.0
        self.grid = {}
        for q, (c, _) in enumerate(self.plates):
            self.grid.setdefault((math.floor(c.x / self.cell), math.floor(c.y / self.cell)), []).append(q)

    def _near(self, x, y):
        gx, gy = math.floor(x / self.cell), math.floor(y / self.cell)
        best = [(1e9, -1), (1e9, -1)]
        p = Vector((x, y, 0.0))
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                for q in self.grid.get((gx + dx, gy + dy), ()):
                    d = (self.plates[q][0] - p).length
                    if d < best[0][0]:
                        best = [(d, q), best[0]]
                    elif d < best[1][0]:
                        best[1] = (d, q)
        return best

    def z(self, x, y):
        sd = self.seed
        swell = (noise2(x / 4.3, y / 4.3, sd) - .5) * .014 + (noise2(x / 1.9, y / 1.9, sd + 1) - .5) * .008
        (d1, q1), (d2, q2) = self._near(x, y)
        if q1 < 0 or q2 < 0:
            return max(self.LOW, min(self.HIGH, swell))
        (c1, h1), (c2, h2) = self.plates[q1], self.plates[q2]
        seam = (d2 * d2 - d1 * d1) / (2.0 * max((c2 - c1).length, 1e-6))     # how far to the seam with the next plate
        t = smooth(0.0, .35, seam)
        plate = h1 * t + (h1 + h2) * .5 * (1 - t)
        ridge = 0.0
        if _hash(min(q1, q2), max(q1, q2), sd + 9) < .4:                  # a low pressure seam where they met
            ridge = .011 * math.exp(-(seam / .3) ** 2) * (.6 + .4 * noise1((x + y) / 1.7, sd + 3))
        return max(self.LOW, min(self.HIGH, swell + plate + ridge))


class Edge:
    """A closed boundary loop's look along its length s (metres): how natural each vertex is (0 sawn - 1 broken, fading
    in over a metre from a sawn stretch), how far its top line stands in from the grey box's edge (wander, bites, the
    natural corners rounded off), the foot's reach and the notch's depth."""

    def __init__(self, pts, kinds, seed, corners=()):
        n = len(pts)
        self.seed = seed
        self.s = [0.0]
        for q in range(1, n):
            self.s.append(self.s[-1] + (pts[q] - pts[q - 1]).xy.length)
        self.total = self.s[-1] + (pts[0] - pts[-1]).xy.length
        sawn = [self.s[q] for q in range(n) if kinds[q] == "s"]
        self.nat = [0.0 if kinds[q] == "s" else
                    smooth(.15, 1.0, min((self.dist(self.s[q], t) for t in sawn), default=1e9)) for q in range(n)]
        rng = random.Random(seed)
        self.bites = []
        t = rng.uniform(0, 4)
        while t < self.total:
            self.bites.append((t, rng.uniform(.8, 2.4), rng.uniform(.06, .16)))      # where, how long, how deep
            t += rng.uniform(2.0, 5.5)
        self.corners = [(self.s[q], 2.2, .24) for q in corners]                      # about a metre's round

    def dist(self, a, b):
        d = abs(a - b)
        return min(d, self.total - d)

    def _bump(self, s, bites):
        b = 0.0
        for c, ln, dp in bites:
            d = self.dist(s, c)
            if d < ln * .5:
                b = max(b, dp * math.cos(math.pi * d / ln) ** 2)
        return b

    def inset(self, q):
        a, s = self.nat[q], self.s[q]
        wander = .035 * noise1(s / 2.2, self.seed) + .015 * noise1(s / .7, self.seed + 5)
        return ARRIS + a * max(0.0, INSET - ARRIS + wander + self._bump(s, self.bites) + self._bump(s, self.corners))

    def inset_base(self, q):
        """The line the foot grows from: the corners rounded, no wander and no bites (the foot is whole under a bite)."""
        a, s = self.nat[q], self.s[q]
        return ARRIS + a * (INSET - ARRIS + self._bump(s, self.corners))

    def foot(self, q):
        s = self.s[q]
        return self.nat[q] * max(0.0, min(1.0, .5 + .45 * noise1(s / 2.7, self.seed + 20) + .2 * noise1(s / 1.1, self.seed + 21)))

    def notch(self, q):
        return .06 + .08 * (noise1(self.s[q] / 1.9, self.seed + 22) * .5 + .5)


def normals(pts, nominal, k=2):
    """Outward unit normals (horizontal) of a closed polyline, smoothed over k points each side; nominal[q] says which
    side is out."""
    n = len(pts)
    out = []
    for q in range(n):
        t = pts[(q + k) % n] - pts[(q - k) % n]
        t = Vector((t.x, t.y, 0.0))
        if t.length < 1e-6:
            out.append(nominal[q].normalized())
            continue
        t.normalize()
        o = Vector((t.y, -t.x, 0.0))
        out.append(o if o.dot(nominal[q]) >= 0 else -o)
    return out


# the rings under a top line: (out, z, from) natural / (out, z) sawn. "out" is from the top line (t, the lip and the face),
# halfway (m, the notch) or the base line (b, the foot and what is under it); the first RELATIVE rings' z are below the
# top's own height, the rest are heights
NATURAL = ((.035, -.018, "t"), (.055, -.06, "t"), (.06, -.12, "t"), (.02, -.21, "t"), ("notch", WATER, "m"),
           (-.04, -.37, "b"), ("foot", -.45, "b"), ("foot2", -.55, "b"), ("under", -.66, "b"))
SAWN = ((ARRIS, -ARRIS), (ARRIS, -.04), (ARRIS, -.12), (ARRIS, -.21), (ARRIS, WATER), (ARRIS, -.37),
        (ARRIS, -.45), (ARRIS, -.55), (ARRIS, -.6))
RELATIVE = 2


def hang(bm, edge, tops, bases, outs, seed):
    """The rings and faces under a closed loop of the top's boundary: tops[q] its BMVerts (already on the top line),
    bases[q] the base line's points, outs[q] the outward normals. The underside is closed with one face. Returns, per
    vertex, its column of verts (the top's first)."""
    n = len(tops)
    cols = []
    for q in range(n):
        a, s = edge.nat[q], edge.s[q]
        foot, notch = edge.foot(q), edge.notch(q)
        z0 = tops[q].co.z
        pt = Vector((tops[q].co.x, tops[q].co.y, 0.0))
        pb = Vector((bases[q].x, bases[q].y, 0.0))
        o = outs[q]
        col = [tops[q]]
        for kk, ((no, nz, frm), (so, sz)) in enumerate(zip(NATURAL, SAWN)):
            if no == "notch":
                no = -notch
            elif no == "foot":
                no = foot * .75 + .05
            elif no == "foot2":
                no = foot * .9 + .12
            elif no == "under":
                no = foot * .5
            if 1 <= kk <= 7:                                   # each ring wanders on its own: rough rounded facets
                no += .03 * noise1(s / (.5 + .12 * kk), seed + 30 + kk)
            if 2 <= kk <= 7:
                nz += .015 * noise1(s / .7, seed + 50 + kk)
            off = so + (no - so) * a
            zz = sz + (nz - sz) * a + (z0 if kk < RELATIVE else 0.0)
            p0 = pt if frm == "t" else (pb if frm == "b" else (pt + pb) * .5)
            col.append(bm.verts.new(tuple(p0 + o * off + ZV * zz)))
        cols.append(col)
    for q in range(n):
        c0, c1 = cols[q], cols[(q + 1) % n]
        sm = (edge.nat[q] + edge.nat[(q + 1) % n]) * .5 > .3
        for kk in range(len(NATURAL)):
            f = bm.faces.new((c0[kk], c1[kk], c1[kk + 1], c0[kk + 1]))
            f.smooth = sm
    f = bm.faces.new([c[-1] for c in cols])
    f.smooth = False
    return cols


def piece(bm, c, rx, ry, turn, rng):
    """One broken piece of brash floating at c (x, y): most worn round on top (7 - 10 sides, a rounded shoulder, shaded
    smooth), a third fresh angular shards (5 - 6 sides, flat); a sixth or so out of the water (2 - 9 cm, the bigger the
    higher), a little tipped. Returns its waterline's footprint (x, y, rx, ry, cos, sin) for the water's mask."""
    shard = rng.random() < .3
    sides = rng.randint(5, 6) if shard else rng.randint(7, 10)
    size = max(rx, ry)
    free = rng.uniform(.02, .035) + .055 * min(1.0, size / .7)
    top = WATER + free
    bottom = WATER - free * 5.0 - rng.uniform(.03, .08)
    tip = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), 0.0)) * (.06 * free / max(size, .1))
    rot = Matrix.Rotation(turn, 3, "Z")
    jit = [rng.uniform(-.3, .3) for _ in range(sides)]
    rad = [rng.uniform(.6, 1.25) if shard else rng.uniform(.72, 1.18) for _ in range(sides)]
    if shard:
        levels = ((top, rng.uniform(.9, .97)), (WATER - .02, 1.0), (bottom, rng.uniform(.6, .8)))
    else:
        levels = ((top + .008, rng.uniform(.45, .6)), (top, .84), (top - .022, .98), (WATER - .02, 1.0),
                  (bottom, rng.uniform(.55, .75)))
    rings = []
    for z, sc in levels:
        ring = []
        for q in range(sides):
            t = 2 * math.pi * (q + jit[q]) / sides
            p = rot @ Vector((math.cos(t) * rx * rad[q] * sc, math.sin(t) * ry * rad[q] * sc, 0.0))
            ring.append(bm.verts.new(tuple(Vector((c.x, c.y, 0.0)) + p + ZV * (z + tip.dot(p) + rng.uniform(-.004, .004)))))
        rings.append(ring)
    made = [(bm.faces.new(rings[0]), not shard), (bm.faces.new(list(reversed(rings[-1]))), False)]
    for k, (r0, r1) in enumerate(zip(rings, rings[1:])):
        for q in range(sides):
            q1 = (q + 1) % sides
            made.append((bm.faces.new((r0[q], r1[q], r1[q1], r0[q1])), not shard and k < 2))
    for f, sm in made:
        f.smooth = sm
    return (c.x, c.y, rx, ry, math.cos(turn), math.sin(turn))
