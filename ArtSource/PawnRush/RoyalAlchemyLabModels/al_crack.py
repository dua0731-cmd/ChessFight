"""Royal alchemy lab (R1122): the cauldron's dome, lead that cracks open and turns to gold (sheet A02), 2026-12-29.

Plates are a Voronoi net whose edges are shared, jagged paths: wide where lead meets gold, tapering into the lead, hair-thin
elsewhere. The melt in the cracks is a mesh of its own (AL_Melt, light of its own); its light on the plates' edges is the
vertex colour's alpha ("glow"), so that Unity can make both breathe together.
"""
import math
import numpy as np
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt

FRONT, GLOW, DARK = .150, .075, .024                                 # half the gap (m)
UPPER, DEEP = .085, -.16
MELT = -.012


class Dome:
    def __init__(self, c, body, waist, rise, r0, heart, seed):
        """heart: the bearing (degrees) of the golden half's middle."""
        self.c, self.body, self.waist, self.rise = c, body, waist, rise
        self.rs = body * np.cos(np.linspace(0, math.acos(r0 / body), 120))
        z = [self.height(r) for r in self.rs]
        self.arc = np.concatenate([[0], np.cumsum(np.hypot(np.diff(self.rs), np.diff(z)))])
        self.wide, self.high, self.heart = 2 * math.pi * 7.5, self.arc[-1], math.radians(heart)
        self.rng = np.random.default_rng(seed)
        self.net()

    def height(self, r):
        return self.waist + self.rise * math.sqrt(max(0.0, 1 - (r / self.body) ** 2))

    def on(self, p, up):
        """(metres round at r 7.5, metres up the meridian) -> the point, its normal, east and up along the skin."""
        r, a = float(np.interp(p[1], self.arc, self.rs)), p[0] / 7.5
        n = np.array((r / self.body ** 2 * self.rise ** 2 / max(.05, self.height(r) - self.waist), 1.0))
        n /= np.linalg.norm(n)
        out, east = np.array((math.cos(a), math.sin(a), 0)), np.array((-math.sin(a), math.cos(a), 0))
        nn = out * n[0] + np.array((0, 0, n[1]))
        return np.array((*self.c, self.height(r))) + out * r + nn * up, nn, east, np.cross(nn, east)

    def zone(self, a):
        """What the plate at the bearing a (rad) has turned to, the hall's way (12-29, the user: "왼쪽이 흰색 오른쪽이 금색 북쪽이 초록색으로",
        "여기도 그 구역에 맞춰서"): 0 silver in the west, 1 gold in the east, 2 green in the north; silver meets gold in front."""
        d = math.degrees(a) % 360
        return 2 if 48 < d < 132 else 0 if d < 270 and d > 90 else 1

    # ------------------------------------------------------------------ the net

    def net(self):
        rng, wide, high = self.rng, self.wide, self.high
        seeds = np.array([((i + .5 * (row % 2) + rng.uniform(-.3, .3)) * wide / n, high * (row + .5 + rng.uniform(-.28, .28)) / 4)
                          for row, n in enumerate((13, 12, 10, 8)) for i in range(n)])
        every = np.concatenate([seeds + (k * wide, 0) for k in (-1, 0, 1)])
        self.knots, self.cells, edges = [], [], {}
        for s in seeds:
            poly = [np.array(q, float) for q in ((s[0] - 7, 0), (s[0] + 7, 0), (s[0] + 7, high), (s[0] - 7, high))]
            for o in every:
                d = o - s
                l = np.linalg.norm(d)
                if 1e-6 < l < 14:
                    f, new = [np.dot(p - s, d / l) - l / 2 for p in poly], []
                    for i in range(len(poly)):
                        j = (i + 1) % len(poly)
                        if f[i] <= 0:
                            new.append(poly[i])
                        if (f[i] < 0) != (f[j] < 0):
                            new.append(poly[i] + (poly[j] - poly[i]) * f[i] / (f[i] - f[j]))
                    poly = new
            tidy = []                                             # no stubs between two corners
            for p in poly:
                k = self.knot(p)
                if not tidy or tidy[-1][0] != k:
                    tidy.append((k, p))
            if tidy[0][0] == tidy[-1][0]:
                tidy.pop()
            gold = self.zone(s[0] / 7.5)
            self.cells.append((s, tidy, gold))
            for (a, p), (b, q) in zip(tidy, tidy[1:] + tidy[:1]):
                e = edges.setdefault((min(a, b), max(a, b)), dict(side=[], rim=min(p[1], q[1]) > high - .02 or max(p[1], q[1]) < .02))
                e["side"].append(gold)
                e.setdefault("run", (q - p) * (1 if a < b else -1))
        self.edges = edges
        front = {k for k, e in edges.items() if len(set(e["side"])) == 2 and not e["rim"]}
        lit = dict.fromkeys((v for k in front for v in k), FRONT)
        for k in front:
            edges[k]["w"] = FRONT
        for k in front:
            edges[k]["lit"] = True
        met = {v for k in front for v in k}                       # each open crack stands alone, dying out at both ends
        for k, e in sorted(edges.items()):                        # here and there in the lead a crack has opened as far as the gold
            if "w" not in e and not e["rim"] and not any(e["side"]) and np.linalg.norm(e["run"]) > 1.3 and not met & set(k) and rng.random() < .45:
                e["w"], e["lit"] = GLOW, True
                met |= set(k)
        for k, e in sorted(edges.items()):
            e.setdefault("w", 0.0 if e["rim"] else DARK * (1.0 if any(e["side"]) else 1.25))
            l = np.linalg.norm(e["run"])
            n = np.array((-e["run"][1], e["run"][0])) / max(l, 1e-9)
            t, off = np.array([0.0, 1.0]), np.array([0.0, 0.0])
            for level in range(0 if e["rim"] else 3 if l > .7 else 2):
                tm = (t[1:] + t[:-1]) / 2 + rng.uniform(-.12, .12, len(t) - 1) * np.diff(t)
                om = (off[1:] + off[:-1]) / 2 + rng.uniform(-1, 1, len(t) - 1) * l * (.16, .09, .04)[level]
                t, off = np.insert(t, range(1, len(t)), tm), np.insert(off, range(1, len(off)), om)
            if not e["rim"]:                                      # soft bends, not a saw's teeth
                s = np.linspace(0, 1, 2 * len(t) - 1)
                rough = np.stack((np.interp(s, np.linspace(0, 1, len(t)), t), np.interp(s, np.linspace(0, 1, len(t)), off)))
                for _ in range(1):
                    rough[:, 1:-1] = rough[:, 1:-1] * .5 + (rough[:, 2:] + rough[:, :-2]) * .25
                t, off = rough
            e["path"] = e["run"][None] * t[:, None] + n[None] * off[:, None]
            wa, wb = (lit.get(v, DARK * 1.9) for v in k)
            fade = lambda d: np.exp(-d * l / (.22 if e["w"] < DARK * 2 else .5))
            w = e["w"] + (wa - e["w"]) * fade(t) + (wb - e["w"]) * fade(1 - t)
            e["half"] = [np.zeros(len(t)) if e["rim"] else np.maximum(w * (1 + np.interp(t, np.linspace(0, 1, 7), [0, *rng.uniform(-.6, .6, 5), 0])), .008) for _ in range(2)]

    def knot(self, p):
        for i, q in enumerate(self.knots):
            dx = (p[0] - q[0] + self.wide / 2) % self.wide - self.wide / 2
            if math.hypot(dx, p[1] - q[1]) < .10:
                return i
        self.knots.append(p)
        return len(self.knots) - 1

    def runs(self, cell):
        """The plate's outline: points, half gaps, all the way round (counter-clockwise)."""
        pts, half = [], []
        s, tidy, _ = self.cells[cell]
        for (a, p), (b, q) in zip(tidy, tidy[1:] + tidy[:1]):
            e = self.edges[min(a, b), max(a, b)]
            path, w = e["path"], e["half"][0 if a < b else 1]
            path, w = (path, w) if a < b else (path[::-1] - path[-1], w[::-1])
            keep = list(range(len(w) - 1))
            pts += [p + path[i] for i in keep]
            half += [w[i] for i in keep]
        return np.array(pts), np.array(half)

    # ------------------------------------------------------------------ the plates and what shows between them

    def plates(self, m, mats):
        rng = np.random.default_rng(5)
        for i, (s, _, golden) in enumerate(self.cells):
            mat = mats[golden]
            line, half = self.runs(i)
            top = inward(line, half)                              # corners the gap has eaten are left out
            top = top[[gap(p, line) > .72 * h for p, h in zip(top, half)]]
            rim = inward(top, np.full(len(top), .05))
            top = top[[gap(p, top) > .03 for p in rim]]
            if m.lo:
                top = fewer(top, .06)
            rim = inward(top, np.full(len(top), .05))
            shift = rng.uniform(0, 9, 2)
            lift = lambda p, d: UPPER + .03 * (1 - math.exp(-d / .35))
            put = lambda p, up: self.on(p, up)

            def quad(a, b, za, zb, na, nb):
                for j in range(len(a)):
                    k = (j + 1) % len(a)
                    q = [a[j], a[k], b[k], b[j]]
                    w = [put(p, z) for p, z in zip(q, (za, za, zb, zb))]
                    e = q[1] - q[0]
                    e = np.array((e[1], -e[0])) / max(1e-9, np.linalg.norm(e))
                    n = [x[1] * c + (x[2] * e[0] + x[3] * e[1]) * o for x, (c, o) in zip(w, (na, na, nb, nb))]
                    if np.linalg.norm(q[1] - q[0]) > 1e-6:
                        m.poly([x[0] for x in w], n, [p + shift for p in q], mat)
            quad(top, top, -.36 if m.lo else DEEP, UPPER - .045, (.15, 1), (.35, 1))
            quad(top, rim, UPPER - .045, UPPER, (.8, .75), (1, .12))
            extra = []
            for d in (.13,) if m.lo else (.13, .32):              # far too: keeps the dark and the light of the edge at the edge
                extra += list(inward(rim, np.full(len(rim), d))[:: 1 if d < .2 else 2])
            step = 1.3 if m.lo else .55
            grid = [(x, y) for x in np.arange(rim[:, 0].min(), rim[:, 0].max(), step) for y in np.arange(rim[:, 1].min(), rim[:, 1].max(), step)]
            take = []
            for p, least in [(e, .07) for e in extra] + [(np.array(g) + rng.uniform(-.1, .1, 2), .42 if not m.lo else .5) for g in grid]:
                if gap(p, rim) > least and all(np.hypot(*(p - q)) > .10 for q in take):
                    take.append(p)
            v, _, f, *_ = delaunay_2d_cdt([Vector(p) for p in [*rim, *take]], [], [list(range(len(rim)))], 1, 1e-6)
            v = [np.array(p) for p in v]
            w = [put(p, lift(p, max(0, gap(p, rim)))) for p in v]
            for q in f:
                m.poly([w[j][0] for j in q], [w[j][1] for j in q], [v[j] + shift for j in q], mat)
            if not m.lo:                                          # hair cracks that die out inside the plate
                for _ in range(rng.integers(1, 4)):
                    j = rng.integers(len(rim))
                    d = s - rim[j]
                    l = min(np.linalg.norm(d) * .8, rng.uniform(.5, 1.3))
                    a, p, path = math.atan2(d[1], d[0]) + rng.uniform(-.5, .5), top[j], [top[j]]
                    for _ in range(6):
                        a += rng.uniform(-.55, .55)
                        p = p + np.array((math.cos(a), math.sin(a))) * l / 6
                        path.append(p)
                    path = [p for p in path[1:] if gap(p, rim) > .03]
                    for t, (p, q) in enumerate(zip(path[:-1], path[1:])):
                        e = (q - p) / np.linalg.norm(q - p)
                        e = np.array((-e[1], e[0]))
                        r = [p - e * .012 * (1 - t / 7), p + e * .012 * (1 - t / 7), q + e * .012 * (1 - (t + 1) / 7), q - e * .012 * (1 - (t + 1) / 7)]
                        x = [put(c, lift(c, gap(c, rim)) + .012) for c in r]
                        m.poly([c[0] for c in x], [c[1] for c in x], r, "AL_Iron")

    def melt(self, m):
        """The gold that wells up in the open cracks: hottest along its middle. m.c is its light."""
        m.c = []
        HOT = np.array(((1.30, 1.55, 1.9), (1.9, 1.12, .30), (.60, 1.9, .70)))
        EDGE = np.array(((.42, .62, .95), (1.25, .40, .035), (.03, .85, .22)))

        def heat(p):                                              # the quarters' own melts, running into one another
            k = np.array([sum(self.zone(p[0] / 7.5 + d) == z for d in np.linspace(-.12, .12, 7)) for z in range(3)]) / 7
            return k @ HOT, k @ EDGE
        for (a, b), e in sorted(self.edges.items()):
            half = np.maximum(*e["half"])
            if not e.get("lit"):
                continue
            path = self.knots[a] + e["path"]
            d = np.gradient(path, axis=0)
            d /= np.linalg.norm(d, axis=1)[:, None]
            nor = np.stack((-d[:, 1], d[:, 0]), 1)
            step = 2 if m.lo else 1
            keep = sorted({*range(0, len(path), step), len(path) - 1})
            rows = []
            for i in keep:
                hot, edge = heat(path[i])
                if half[i] < .03:
                    rows.append(None)
                    continue
                g = min(1.0, half[i] / .10)
                sag = 0 if half[i] > .05 else (.05 - half[i]) * 1.2
                rows.append([(*self.on(path[i] + nor[i] * k * (half[i] + .05), MELT - sag - .035 * k * k)[:2], (hot * (1 - abs(k)) ** 1.3 + edge * (1 - (1 - abs(k)) ** 1.3)) * (.35 + .65 * g))
                             for k in ((-1, 0, 1) if m.lo else (-1, -.55, 0, .55, 1))])
            for r0, r1 in zip(rows[:-1], rows[1:]):
                if r0 and r1:
                    for k in range(len(r0) - 1):
                        q = (r0[k], r0[k + 1], r1[k + 1], r1[k])
                        m.poly([x[0] for x in q], [x[1] for x in q], [(0, 0)] * 4, "AL_Melt")
                        m.c += [x[2] for x in q]
        for v, p in enumerate(self.knots):                        # pools where the cracks meet
            w = max([max(e["half"][0][-i], e["half"][1][-i]) for k, e in self.edges.items() if v in k and e.get("w") == FRONT for i in [0 if k[0] == v else 1]] + [0])
            if w > .035 and .1 < p[1] < self.high - .1:
                ring = [self.on(p + (w + .06) * np.array((math.cos(t), math.sin(t))), MELT - .034) for t in np.linspace(0, 2 * math.pi, 9)]
                mid = self.on(p, MELT - .004)
                hot, edge = heat(p)
                for x, y in zip(ring[:-1], ring[1:]):
                    m.poly([mid[0], x[0], y[0]], [mid[1], x[1], y[1]], [(0, 0)] * 3, "AL_Melt")
                    m.c += [hot * .95, edge, edge]

    def light(self, m, mats):
        """After al_ao.bake: worn bright edges into m.c, the melt's light on what stands beside it into m.glow."""
        P, g, w = [], [], []
        for (a, b), e in self.edges.items():
            if e["rim"]:
                continue
            path, half = self.knots[a] + e["path"], np.maximum(*e["half"])
            for i in range(len(path) - 1):
                n = max(1, int(np.linalg.norm(path[i + 1] - path[i]) / .06))
                for t in np.arange(n) / n:
                    P.append(self.on(path[i] * (1 - t) + path[i + 1] * t, UPPER)[0])
                    w.append(half[i] * (1 - t) + half[i + 1] * t)
                    g.append(1.0 if e.get("lit") else 0.0)
        P, w = np.array(P), np.array(w)
        g = np.array(g) * np.clip((w - .03) / .05, 0, 1)
        V, c = np.array(m.v), np.array(m.c, float)
        kind = np.zeros(len(V), int)
        for f, mt in zip(m.f, m.m):
            kind[f] = {mats[0]: 1, mats[1]: 2, mats[2]: 2, "AL_Iron": 3}.get(m.mats[mt], 0)
        m.glow = np.zeros(len(V))
        on = np.where((kind > 0) & (V[:, 2] > self.waist + .1) & (np.hypot(V[:, 0] - self.c[0], V[:, 1] - self.c[1]) < self.body + .1))[0]
        for i in range(0, len(on), 2000):
            j = on[i:i + 2000]
            d = np.linalg.norm(V[j][:, None] - P[None], axis=2) - w[None]
            near = np.maximum(d, 0)
            warm = (g[None] * (.62 * np.exp(-near / .035) + .07 * np.exp(-near / .22) * np.clip(w[None] / .10, .35, 1))).max(1)
            if m.lo:                                              # its big triangles would smear the light over the plate
                warm = np.where(d.min(1) < .035, warm, 0)
            m.glow[j] = warm * np.where(kind[j] == 2, .6, 1.0)
            worn = np.exp(-(np.maximum(d.min(1), 0) / .07) ** 2) * (V[j][:, 2] > -99)
            tall = np.clip((V[j][:, 2] - self.waist) / (self.rise * .75), 0, 1)       # sooty toward its foot, as on the sheet
            c[j] = np.where(kind[j] == 3, .10, c[j] * (.62 + .48 * tall) * (1 + .75 * worn * (c[j] > .45)))
        m.c = c


def inward(line, half):
    """The closed outline moved in by half[i] at each point (it turns left)."""
    a, b, c = np.roll(line, 1, 0), line, np.roll(line, -1, 0)
    n0, n1 = (np.stack((-d[:, 1], d[:, 0]), 1) / np.maximum(1e-9, np.linalg.norm(d, axis=1))[:, None] for d in (b - a, c - b))
    n = n0 + n1
    n /= np.maximum(1e-9, np.linalg.norm(n, axis=1))[:, None]
    return line + n * (np.asarray(half) / np.clip((n * n1).sum(1), .62, 1))[:, None]


def fewer(ring, off):
    """The closed outline with only the points it needs to stay within off of itself."""
    def cut(a, b):
        if b - a < 2:
            return []
        p, q = ring[a], ring[b % len(ring)]
        d = q - p
        l = max(1e-9, np.hypot(*d))
        h = np.abs(d[0] * (ring[a + 1:b, 1] - p[1]) - d[1] * (ring[a + 1:b, 0] - p[0])) / l
        k = int(h.argmax())
        return [] if h[k] < off else cut(a, a + 1 + k) + [a + 1 + k] + cut(a + 1 + k, b)
    far = int(np.hypot(*(ring - ring[0]).T).argmax())
    return ring[[0, *cut(0, far), far, *cut(far, len(ring))]]


def gap(p, ring):
    """How far p lies inside the closed outline (negative outside)."""
    a, b = ring, np.roll(ring, -1, 0)
    d = b - a
    t = np.clip(((p - a) * d).sum(1) / np.maximum(1e-12, (d * d).sum(1)), 0, 1)
    far = np.linalg.norm(a + d * t[:, None] - p, axis=1).min()
    up = (a[:, 1] > p[1]) != (b[:, 1] > p[1])
    x = d[:, 0] * (p[1] - a[:, 1]) / np.where(d[:, 1] == 0, 1e-12, d[:, 1]) + a[:, 0]
    return far if np.count_nonzero(up & (p[0] < x)) % 2 else -far
