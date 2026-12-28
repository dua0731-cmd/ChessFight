# R1192: the passage into 2-2 the royal clock tower (passage.py): its sandstone and oak, clockwork going behind the niches'
# glass, the yard's blue way out through a gatehouse with a clock.
#   python p22_clocktower.py
import math

import numpy as np

import c22_clocktower as tower
import passage as W
import upper_gate as U
from c22_clocktower import BRASS, GOLD, INK, IRON, IVORY, SLATE, STONE, WALNUT, WOOD, about, ringed, turned, wheel
from court_kit import Frame, Hole, facing
from passage import BOARD0, BOARD1, END, HEAD, HIGH, NICHE, PLANE, SILL

MODEL = "PawnRushCourts/P22_ClockTower/P22_ClockTower"
DEEP = .62
# the slates drawn in CT_Slate's picture (ct_walls.py SLATE_RECTS), and the metres that picture covers
SLATES = [(a / 1024., 1 - d / 1024., c / 1024., 1 - b / 1024.) for a, b, c, d in (
    (8, 8, 248, 160), (264, 8, 498, 160), (512, 8, 748, 160), (760, 8, 1016, 160), (150, 178, 398, 330), (410, 178, 650, 330),
    (664, 178, 908, 330), (10, 348, 256, 500), (268, 348, 506, 500), (518, 348, 764, 500), (776, 348, 1016, 500))]
SLATE_TILE = 2.4
TICK = 6.                               # degrees of the great wheel (60 teeth) on a tick: a tooth


def dial(q, F, u, v, r, w=0., face=IVORY):
    """A clock's face: a gold rim, twelve marks, a ring of minutes."""
    G = F.moved(u, v, w)
    turned(q, G, [(r + .1, -.04), (r + .1, .05), (r + .03, .1), (r - .03, .06), (r - .03, .03)], GOLD, n=40)
    turned(q, G, [(r, .03), (0., .03)], face, n=40)
    ringed(q, G, r * .6, r * .625, .034, GOLD, n=32)
    for i in range(12):
        t = 2 * math.pi * i / 12
        d = np.array([math.sin(t), math.cos(t)])
        s = np.array([d[1], -d[0]])
        w0 = r * (.05 if i % 3 else .085)
        quad = [d * r * .68 - s * w0 * .8, d * r * .9 - s * w0, d * r * .9 + s * w0, d * r * .68 + s * w0 * .8]
        q.faces([[G.at(p[0], p[1], .036) for p in quad]], INK, out=G.w)


def hand(q, F, long, wide):
    """A hand pointing up from the frame's origin."""
    W.plate(q, F, [(-wide, -long * .2), (wide, -long * .2), (wide * .5, long * .68), (wide * 1.7, long * .74), (0., long), (-wide * 1.7, long * .74), (-wide * .5, long * .68)], .018, 0., INK)
    turned(q, F, [(wide * 1.9, 0.), (wide * 1.9, .03), (0., .05)], GOLD, n=12)


class ClockTower(W.Passage):
    id = "P22_ClockTower"
    place = "왕실 시계탑으로 가는 통로"
    style = U.Style(wall=STONE, trim=STONE, plinth=WOOD, band=BRASS, accent=STONE, gold=GOLD, wood=WOOD, iron=IRON, ceiling=WOOD, cloth=U.NAVY, candle="BH_Wax", runner=(U.NAVY, GOLD), field=IVORY, ring=STONE,
                    course=.98, block=2.1, depth=.05, r=.045, jitter=.012, puff=.2)
    half, band = 1.68, .18
    to = END                            # the yard's own blue way begins there

    def runner(self):
        """The yard's blue way (ct_z1_yard.py: slates 1.5 x 1 in a gold border, a gold bar every 2 m) from the round carpet on;
        in the yard it turns by 13 degrees, and begins square to its own line: the wedge between the two."""
        q, up = self.q, facing("up", 0.)
        self.strip(-self.half + .05, self.half - .05, "CT_Mortar", .004)
        for a in (-1, 1):
            self.strip(*sorted((a * self.half, a * (self.half - self.band))), GOLD, .015)
        wide = self.half - self.band
        for k, z in enumerate(np.arange(35.2, END - .1, 1.)):
            for x0, x1 in ((-wide, 0.), (0., wide)) if k % 2 == 0 else ((-wide, -.75), (-.75, .75), (.75, wide)):
                self.slate(x0, x1, z, min(END, z + 1.))
            if k % 2 == 0 and k:
                q.panel(up, -wide, wide, z - .07, z + .07, GOLD, w=.018)
        c, t = math.cos(math.radians(13.)), math.sin(math.radians(13.))
        at = lambda s, x: (2. + t * s + c * x, END + 8.8 + c * s - t * x)           # the inlay's own frame
        A, B = at(-8.8, -wide), at(-8.8, -self.half)
        q.faces([[up.at(*p, .003) for p in ((-wide, END), (1.0, END), A)]], SLATE, out=(0, 1, 0), uv=np.array([[(.35, 2.05), (.55, 2.05), (.35, 2.25)]]))
        q.faces([[up.at(*p, .004) for p in ((-self.half, END), (-wide, END), A, B)]], GOLD, out=(0, 1, 0))
        k = lambda s: (8.8 + c * s) / t                                             # where the line s leaves the yard
        q.faces([[up.at(*p, .008) for p in (at(-8.87, -wide), at(-8.73, -wide), at(-8.73, k(-8.73)), at(-8.87, k(-8.87)))]], GOLD, out=(0, 1, 0))
        q.panel(facing("n", END), -self.half, self.half, -.01, .015, GOLD)

    def slate(self, x0, x1, z0, z1, joint=.015, worn=.015, y=.014):
        """One slab: its top takes one of the picture's drawn slates, as the yard's do."""
        q = self.q
        a, b, c, d = SLATES[q.rng.integers(len(SLATES))]
        g = joint / 2.
        P_ = lambda e, h: np.array([(x0 + e, h, z0 + e), (x1 - e, h, z0 + e), (x1 - e, h, z1 - e), (x0 + e, h, z1 - e)])
        top, foot = P_(g + (worn if not q.low else 0.), y), P_(g, y - .009)
        k = min((c - a) / (x1 - x0), (d - b) / (z1 - z0) * 1.5) * .96, min((d - b) / (z1 - z0), (c - a) / (x1 - x0) * 1.5) * .96
        uv = lambda P: (np.array([(a + c) / 2, (b + d) / 2]) + (P[:, (0, 2)] - ((x0 + x1) / 2, (z0 + z1) / 2)) * k) * SLATE_TILE
        q.faces([top], SLATE, out=(0, 1, 0), uv=uv(top)[None])
        if not q.low:
            for i in range(4):
                j = (i + 1) % 4
                quad = np.array([foot[i], foot[j], top[j], top[i]])
                q.faces([quad], SLATE, out=np.array([0, 1., 0]) + ((0, 0, -1), (1, 0, 0), (0, 0, 1), (-1, 0, 0))[i], uv=uv(quad)[None])

    def sign(self, F, u, v, k, w, mat, flat=False):
        """A clock's face at ten to two, a crown on its head."""
        q, r = self.q, .4 * k
        back = w if flat else w - .05
        w = w if flat else w + .05
        W.disc_plate(q, F, u, v - .08 * k, r * .84, r, w, back, mat, n=32)
        for i in range(12):
            t = 2 * math.pi * i / 12
            d, s = np.array([math.sin(t), math.cos(t)]), np.array([math.cos(t), -math.sin(t)])
            W.plate(q, F, np.array([d * r * .62 - s * r * .05, d * r * .78 - s * r * .05, d * r * .78 + s * r * .05, d * r * .62 + s * r * .05]) + (u, v - .08 * k), w, back, mat)
        for t, long in ((math.radians(-55), .4), (math.radians(60), .56)):
            d, s = np.array([math.sin(t), math.cos(t)]), np.array([math.cos(t), -math.sin(t)])
            W.plate(q, F, np.array([-d * r * .1 - s * r * .055, d * r * long - s * r * .03, d * r * long + s * r * .03, -d * r * .1 + s * r * .055]) + (u, v - .08 * k), w, back, mat)
        W.plate(q, F, np.array([(-.17, .36), (.17, .36), (.24, .6), (.11, .48), (0., .66), (-.11, .48), (-.24, .6)]) * k + (u, v), w, back, mat)

    # ------------------------------------------------------------------------------------------------ the niches
    def niche(self, F, **k):
        W.Passage.niche(self, F, back=WALNUT, inside=WALNUT, deep=DEEP)

    def content(self, F, u, v, deep):
        """A long-case clock's works: the dial over a pendulum (east), a train of wheels (west)."""
        q = self.q
        if F.w[0] < 0:
            q.cbox(F, u - .62, u + .62, v, v + .14, -deep, -.1, WALNUT, .03, skip="bd")
            dial(q, F, u, 3.86, .58, -.34)
        for a in (-1, 1):
            q.cbox(F, *sorted((u + a * .66, u + a * .74)), v, 4.0, -deep, -.16, BRASS, .015, skip="bdt")

    WHEELS = dict(a=(.66, 60, 0., 1.86), b=(.264, 24, 0., 0.), c=(.396, 36, 0., 0.))

    def works(self):
        """The things that move, each a part of its own about its own middle."""
        q = self.q
        E = facing("w", PLANE).moved(NICHE.u, 3.2, -.42)
        q.part("Pendulum")
        q.cbox(E, -.03, .03, -1.45, .1, -.02, .02, WOOD, .008)
        L = E.moved(0., -1.45, 0.)
        turned(q, L, [(0., -.09), (.13, -.08), (.23, -.03), (.25, 0.), (.23, .03), (.13, .08), (0., .09)], BRASS, n=28, crease=30)
        turned(q, L, [(.17, .06), (.17, .09), (.12, .1), (.12, .07)], GOLD, n=24)
        D = facing("w", PLANE).moved(NICHE.u, 3.86, -.29)
        q.part("HandHour")
        hand(q, D, .3, .024)
        q.part("HandMinute")
        hand(q, D.moved(w=.03), .46, .018)
        for name, (y, z, r, n, phase, step) in self.train().items():
            q.part(name)
            wheel(q, about("x", (-PLANE - .34, y, z)), n, r, .11, phase, mat=BRASS, spokes=6 if r > .5 else 5, rim=.07, hub=.07)

    @staticmethod
    def train():
        """Three wheels that mesh: name: y, z, radius, teeth, phase, degrees a tick (Train.mesh, a small module)."""
        m = .022
        out = {"Wheel0": (2.0, NICHE.u - .1, 30 * m, 60, 0., TICK)}
        y0, z0, r0, n0, p0, s0 = out["Wheel0"]
        for name, by, n, dy, way in (("Wheel1", "Wheel0", 28, .84, 1), ("Wheel2", "Wheel1", 40, .7, -1)):
            y, z, r, n0, phase, step = out[by]
            rr = n / 2. * m
            d = r + rr
            dz = way * math.sqrt(d * d - dy * dy)
            line = math.atan2(dz, dy)
            pa, pb = 2 * math.pi / n0, 2 * math.pi / n
            f = ((line - phase) / pa) % 1.
            out[name] = (y + dy, z + dz, rr, n, line + math.pi - (.5 - f) * pb, -step * n0 / n)
        return out

    # ------------------------------------------------------------------------------------------------ the last bay: a gatehouse
    def pier(self, F, z, half=.42, out=.22, top=None):
        q = self.q
        q.cbox(F, z - half, z + half, 0., 5.0, -.1, out, STONE, .05, skip="bdt")
        q.cbox(F, z - half - .1, z + half + .1, 0., .7, -.1, out + .1, STONE, .06, skip="bd")
        q.cbox(F, z - half - .08, z + half + .08, 4.62, 4.96, -.1, out + .08, STONE, .05, skip="b")

    def wall(self, F):
        q, z0, z1 = self.q, BOARD1 + .3, END
        self.up.wall(F, BOARD1, z1 - .3, SILL - .05, HIGH, mat=STONE, pad=.05)
        self.dado(F, z0, z1 - .7, w=.05)
        self.pier(F, END - .42)
        # an iron lantern between them, on a brass plate
        W.lantern(q, F, (z0 + z1 - .7) / 2, 3.4, IRON, "CT_Lens")

    def head(self):
        self.arch(wall=STONE, wide=.62, key=.1, gold=BRASS)

    def ceiling(self):
        """Oak planks on beams shod with brass, as under the tower's floors."""
        q = self.q
        q.panel(facing("down", HIGH), -6.1, 6.1, BOARD1, END - .4, WOOD, cut=2.)
        for z in (43.5, 44.75):
            q.box(-6.05, 6.05, HIGH - .42, HIGH + .02, z - .2, z + .2, WOOD, .04, skip="tlr")
            for a in (-1, 1):
                for x in (5.55, 2.0):
                    q.box(*sorted((a * x - .1, a * x + .1)), HIGH - .45, HIGH, z - .23, z + .23, BRASS, .015, skip="t")
        for x in (-4., 0., 4.):
            q.box(x - .13, x + .13, HIGH - .26, HIGH + .02, BOARD1 + .3, END - .4, WOOD, .03, skip="tfb")

    def door(self):
        """The gatehouse's front, on the yard: an arch between the yard's own gate piers, a clock in its gable, a slate roof."""
        q = self.q
        F = facing("n", END + .02)
        hole = self.ARCH
        S = facing("s", END - .7)
        for G, back in ((F, .36), (S, .36)):
            self.up.wall(G, -6.05, 6.05, 4.4, 9.0 if G is F else HIGH, [hole], mat=STONE, pad=.05)
            q.arch(G, hole, .62, STONE, n=19, front=.12, reveal=.36, jamb=False, r=.045, course=.8, key=.1, key_mat=BRASS)
        # the gable
        eave, top, wide = 8.0, 11.6, 6.9
        self.up.wall(F, -wide, -6.0, 7.4, 9.0, mat=STONE)
        self.up.wall(F, 6.0, wide, 7.4, 9.0, mat=STONE)
        q.panel(F, -5.0, 5.0, 8.95, 9.0, STONE, w=-.02)
        poly = [(-wide, eave), (wide, eave), (0., top)]
        W.plate(q, F.moved(w=-.03), [(-wide, 8.2), (wide, 8.2), (0., top)], .0, -.3, STONE)
        for a in (-1, 1):
            d = np.array([-a * wide, top - eave])
            d = d / np.hypot(*d)
            n = np.array([a * d[1] * a, abs(d[0])]) * (a, 1.)
            p0, p1 = np.array([a * (wide + .35), eave - .12]), np.array([0., top + .1])
            q._stone(F, np.array([p0, p1, p1 + (0., .42), p0 + (0., .42)]), .3, -.5, STONE, .04)
            q.ball(*F.at(a * (wide + .1), eave + .62, .0), .2, GOLD, n=12)
        q.lathe(0., END - .12, [(.26, 0), (.26, .12), (.12, .2), (.2, .42), (.2, .5), (.05, .62), (.1, .78), (.02, 1.1)], GOLD, y=top + .42, n=14)
        dial(q, F, 0., 9.35, .92, .06)
        T = math.radians(-60), math.radians(60)
        for t, long, wide_ in ((T[0], .46, .035), (T[1], .72, .028)):
            c, s_ = math.cos(t), math.sin(t)
            G = Frame(F.at(0., 9.35, .1), F.u * c - F.v * s_, F.u * s_ + F.v * c, F.w)
            hand(q, G, long, wide_)
        # its roof and its outside, seen over the yard's wall
        for a in (-1, 1):
            q.slope((a * (wide + .4), eave - .1, 37.2), (a * (wide + .4), eave - .1, END + .2), (0., top + .25, END + .2), (0., top + .25, 37.2), SLATE, 9)
            G = facing("e" if a > 0 else "w", a * 6.72)
            q.panel(G, 36.6, END, -.1, eave + .1, STONE, cut=3.)
            q.cbox(G, 36.6, END + .1, 7.4, 7.8, -.1, .2, STONE, .05, skip="b")
        q.ridge((0., top + .3, 37.2), (0., top + .3, END + .2), GOLD)

    def roof(self):
        pass

    def more(self):
        self.works()

    floor = dict(pattern="running", slab=[1.4, 1.0], joint=.015, bevel=.014, sink=.02, stones=["PawnRushCourts/Materials/" + STONE], grout="RoyalClockTower/Materials/CT_Mortar", uv=1.)
    slots = [{"slot": s, "file": "RoyalClockTower/Materials/" + s} for s in ("CT_Mortar", WOOD, WALNUT, BRASS, GOLD, IRON, IVORY, INK, SLATE, "CT_Lens")]

    def pieces(self):
        return []

    def layout(self, parts):
        out = W.Passage.layout(self, parts)
        spin = {name: ((-PLANE - .34, y, z), (1., 0., 0.), step, 0.) for name, (y, z, r, n, phase, step) in self.train().items()}
        spin["Pendulum"] = ((PLANE + .42, 3.2, NICHE.u), (1., 0., 0.), 0., 9.)
        spin["HandMinute"] = ((PLANE + .29, 3.86, NICHE.u), (1., 0., 0.), -30., 0.)
        spin["HandHour"] = ((PLANE + .29, 3.86, NICHE.u), (1., 0., 0.), -2.5, 0.)
        for p in out["pieces"]:
            if p["name"] in spin:
                at, axis, step, swing = spin[p["name"]]
                at = [round(float(c), 4) for c in at]
                p.update(at=at, pivot=at, axis=list(axis), step=round(step, 6), swing=swing, lod=.1)
        return out

    def lamps(self):
        out = []
        for a in (-1, 1):
            F = facing("w" if a > 0 else "e", a * PLANE)
            out.append(W.lantern_lamp(F, (BOARD1 + .3 + END - .7) / 2, 3.4))
            out.append({"at": [a * 5.5, 3.2, NICHE.u], "range": 5., "light": .9, "flame": 0., "color": [1., .88, .7]})
        return out


if __name__ == "__main__":
    W.make(ClockTower)
