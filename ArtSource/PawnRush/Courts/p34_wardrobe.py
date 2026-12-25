# R1192: the passage into 3-4 the royal wardrobe (passage.py): cream panelling and brass, purple velvet drawn back from the
# way, robes on their rails, hat boxes, the king's gown on a tailor's form. (The wardrobe itself is still a grey box; its colours
# are those the third stage is to have, PAWN_RUSH_ART_PHASES.md: cream marble, a purple runner, velvet, ermine, dull brass.)
#   python p34_wardrobe.py
import math

import numpy as np

import passage as W
import upper_gate as U
from court_kit import facing
from passage import BOARD1, END, HIGH, NICHE, PLANE, SILL

CREAM, MARBLE, WALNUT, DARK, BRASS, PURPLE, NAVY = "PR_Cor_Plaster", "PR_Cor_MarbleCream", "PR_Cor_Walnut", "PR_Cor_WalnutDark", "PR_Cor_Brass", "PR_Cor_VelvetPurple", "PR_Cor_VelvetNavy"
ERMINE, SILVER = "PRC_CabinetPaper", "PRC_WindowSilver"
ROBES = [PURPLE, "PR_Cor_BookRed", NAVY, "PRC_WarCloth", ERMINE, "PRC_BookCloth", "PR_Cor_BookGreen", PURPLE, "PR_Cor_BookBlue", "PR_Cor_BookTan"]
DEEP = .5
GOWN = W._turned([(.30, -.5), (.36, -.44), (.26, -.2), (.12, .06), (.09, .14), (.15, .3), (.27, .22), (.32, .29), (.17, .46), (.09, .42)], [(0., .36)])


class Wardrobe(W.Passage):
    id = "P34_Wardrobe"
    place = "왕실 옷방으로 가는 통로"
    style = U.Style(wall=CREAM, trim=MARBLE, plinth=CREAM, band=BRASS, accent=MARBLE, gold=BRASS, wood=CREAM, iron=BRASS, ceiling=CREAM, cloth=PURPLE, candle="BH_Wax", runner=(PURPLE, BRASS), field=CREAM, ring=MARBLE, r=.03)
    half, band = 1.6, .1
    to = 49.6

    def runner(self):
        W.Passage.runner(self)
        for a in (-1, 1):
            self.strip(*sorted((a * (self.half - .3), a * (self.half - .36))), BRASS, W.EDGE)
        self.fringe(self.to, BRASS)

    def sign(self, F, u, v, k, w, mat, flat=False):
        """A royal gown, the crown over it."""
        q = self.q
        back = w if flat else w - .05
        w = w if flat else w + .05
        W.plate(q, F, np.array(GOWN) * k * .82 + (u, v - .12 * k), w, back, mat, chamfer=0. if flat else .012)
        crown = [(-.13, 0), (.13, 0), (.17, .17), (.08, .09), (0., .2), (-.08, .09), (-.17, .17)]
        W.plate(q, F, np.array(crown) * k + (u, v + .32 * k), w, back, mat)

    # ------------------------------------------------------------------------------------------------ clothes
    def robe(self, F, u, v, long, mat, trim, wide=.13, rail=.24):
        """A robe on the rail as one sees it from the room: its edge, a sleeve down it; v the rail, long how far it hangs."""
        q = self.q
        rows = [(0., .03, .10), (.05, .045, .19), (.14, .055, .225), (.45, .05, .20), (.75, .06, .235), (1., .068, .25)]
        t = np.array([r[0] for r in rows])
        h, d = np.array([r[1] for r in rows]) / .068 * wide / 2, np.array([r[2] for r in rows])
        y = v - .05 - t * long
        n = 7 if not q.low else 4
        a = np.linspace(0, math.pi, n)
        G = np.stack([F.at(u + np.cos(a) * h[i] * (1 + .06 * np.sin(9 * a + u * 40)), y[i], rail + np.sin(a) * d[i]) for i in range(len(rows))])
        q.grid(G, mat, out=F.w)
        if trim and not q.low:
            i = len(rows) - 1
            k = .93
            low = [F.at(u + np.cos(a) * (h[i] * z + .004), v - .05 - s * long, rail + np.sin(a) * (d[i] * (z ** .3) + .006)) for s, z in ((k, .98), (1.002, 1.))]
            q.grid(np.stack(low), trim, out=F.w)

    def rail(self, F, u0, u1, v, long, seed):
        q = self.q
        q.tube([F.at(u0, v, .24), F.at(u1, v, .24)], .022, BRASS, n=6)
        rng = np.random.default_rng(seed)
        u, last = u0 + .1, -1
        while u < u1 - .07:
            i = int(rng.integers(len(ROBES)))
            i = (i + 1) % len(ROBES) if i == last else i
            last = i
            wide = rng.uniform(.13, .175)
            self.robe(F, u, v, long * rng.uniform(.84, 1.), ROBES[i], (BRASS, ERMINE, None)[int(rng.integers(3))] if ROBES[i] != ERMINE else BRASS, wide=wide)
            u += wide + rng.uniform(-.005, .02)

    def hatbox(self, p, r, h, mat, lid):
        q = self.q
        q.lathe(p[0], p[2], [(r, 0), (r, h * .72)], mat, y=p[1], n=18)
        q.lathe(p[0], p[2], [(r * .97, h * .7), (r + .02, h * .7), (r + .02, h), (0., h + .01)], lid, y=p[1], n=18)
        q.lathe(p[0], p[2], [(r + .024, h * .70), (r + .03, h * .75), (r + .024, h * .8)], BRASS, y=p[1], n=18)

    # ------------------------------------------------------------------------------------------------ the niches
    def niche(self, F, **k):
        W.Passage.niche(self, F, back=PURPLE if F.w[0] < 0 else CREAM, inside=MARBLE, deep=DEEP)

    def content(self, F, u, v, deep):
        q = self.q
        G = F.moved(w=-deep)
        p = G.at(u, v, .29)
        if F.w[0] < 0:
            # the king's state gown on a tailor's form, ermine at its hem and shoulders
            q.lathe(p[0], p[2], [(.44, 0), (.44, .07), (.4, .1), (.0, .1)], MARBLE, y=p[1], n=24)
            fold = lambda a: 1. + .045 * np.sin(9 * a)
            q.lathe(p[0], p[2], [(.40, .10), (.41, .16), (.40, .28)], ERMINE, y=p[1], n=36, wave=fold)
            q.lathe(p[0], p[2], [(.395, .27), (.37, .5), (.30, .9), (.21, 1.2), (.145, 1.38)], ERMINE if False else "PRC_BookCloth", y=p[1], n=36, wave=fold)
            q.lathe(p[0], p[2], [(.15, 1.36), (.155, 1.4), (.15, 1.44)], BRASS, y=p[1], n=18)
            q.lathe(p[0], p[2], [(.145, 1.42), (.17, 1.56), (.2, 1.72), (.19, 1.84), (.12, 1.94)], "PRC_BookCloth", y=p[1], n=18)
            q.lathe(p[0], p[2], [(.27, 1.68), (.275, 1.74), (.24, 1.86), (.14, 1.96), (.09, 1.97)], ERMINE, y=p[1], n=18)
            q.lathe(p[0], p[2], [(.075, 1.95), (.07, 2.04), (.085, 2.07), (.0, 2.12)], WALNUT, y=p[1], n=12)
            for x in (-.17, .17):
                q.tube([G.at(u + x * .5, v + 1.4, .29 + .15), G.at(u + x * .8, v + .95, .29 + .29), G.at(u + x, v + .32, .29 + .37)], .018, BRASS, n=5)
            q.ball(*(p + G.w * .2 + (0, 1.62, 0)), .04, "RV_Ruby", n=8)
        else:
            # a tall glass in a gold frame, the hat boxes before it
            m = v + 1.62
            W.plate(q, G, W.oval(.6, 1.02, 32 if not q.low else 18) + (u, m), .16, .05, BRASS, chamfer=.03)
            W.plate(q, G, W.oval(.5, .92, 32 if not q.low else 18) + (u, m), .165, .15, SILVER)
            W.bead(q, G, W.oval(.51, .93, 32 if not q.low else 18) + (u, m), .17, .022, BRASS)
            W.plate(q, G, np.array([(-.13, 0), (.13, 0), (.17, .17), (.08, .09), (0., .2), (-.08, .09), (-.17, .17)]) * 1.3 + (u, m + 1.0), .15, .06, BRASS, chamfer=.01)
            for a in (-1, 1):
                q.tube([G.at(u + a * .62, v + .03, .12), G.at(u + a * .62, m + .1, .12)], .03, BRASS, n=8)
                q.ball(*G.at(u + a * .62, m + .14, .12), .055, BRASS, n=8)
                q.tube([G.at(u + a * .62, v + .04, .02), G.at(u + a * .62, v + .04, .4)], .03, BRASS, n=6)
            for x, y, r, h, i in ((-.34, 0., .22, .26, 0), (.36, 0., .24, .22, 2), (-.32, .27, .17, .2, 3), (.36, .23, .17, .24, 1)):
                self.hatbox(G.at(u + x, v + y, .27), r, h, (PURPLE, "PRC_BookCloth", ERMINE, "PRC_WarCloth")[i], (ERMINE, ERMINE, PURPLE, ERMINE)[i])

    # ------------------------------------------------------------------------------------------------ the last bay
    def pier(self, F, z, half=.42, out=.22, top=None):
        U.pilaster(self.q, F, z, 0., top or HIGH - .02, half, out, MARBLE, BRASS)

    def wall(self, F):
        """An open press of robes in two tiers, drawers under it, the hat boxes over it."""
        q, z0, z1 = self.q, BOARD1 + .3, END
        side = 1 if F.w[0] < 0 else -1
        a, b = z0 + .34, z1 - .3
        G = F.moved(w=.03)
        q.panel(F, BOARD1, z1 + .05, 6.62, HIGH, CREAM, cut=3.)
        for u0, u1 in ((z0 - .1, a), (b, z1 + .02)):
            q.cbox(G, u0, u1, 0., 6.7, -.5, .0, CREAM, .02, skip="bdt")
            q.cbox(G, u0, u1, -.05, .2, -.1, .07, MARBLE, .02, skip="bdlr")
            c = u0 if u0 > z0 else a
            q.cbox(G, *sorted((c - .0, c + (.07 if c == u0 else -.07))), 1.12, 6.0, -.02, .05, BRASS, .015, skip="b")
        # the drawers
        q.cbox(G, a - .06, b + .06, 0., SILL - .02, -.5, .02, CREAM, .02, skip="bdlrt")          # (past the posts' cut edges)
        q.cbox(G, z0, z1, SILL - .1, SILL, -.5, .1, MARBLE, .03, skip="blr")
        q.cbox(G, a - .06, b + .06, -.05, .16, -.1, .08, MARBLE, .02, skip="bdlr")
        n = 3
        for i in range(n):
            u0, u1 = a + (b - a) * i / n + .06, a + (b - a) * (i + 1) / n - .06
            for v0, v1 in ((.24, .58), (.64, .98)):
                q.cbox(G, u0, u1, v0, v1, .0, .055, CREAM, .02, skip="b")
                q.ball(*G.at((u0 + u1) / 2, (v0 + v1) / 2, .075), .035, BRASS, n=8)
        # the press
        q.panel(G, a, b, SILL - .02, 6.02, DARK, w=-.48)
        q.panel(facing("down", 5.98), *sorted((side * (PLANE - .03), side * (PLANE + .46))), a, b, CREAM)
        for v0 in (3.1, 5.06):
            q.cbox(G, a, b, v0, v0 + .07, -.48, -.03, CREAM, .015, skip="blr")
        H = G.moved(w=-.42)
        self.rail(H, a + .04, b - .04, 3.02, 1.72, 41 + side)
        self.rail(H, a + .04, b - .04, 4.98, 1.68, 43 + side)
        for i, x in enumerate(np.linspace(a + .3, b - .3, 4)):
            r = (.24, .2, .25, .22)[i]
            p = G.at(x, 5.13, -.24)
            self.hatbox(p, r, .36, (PURPLE, "PRC_WarCloth", "PRC_BookCloth", NAVY)[i], ERMINE if i % 2 else BRASS if False else ERMINE)
            if i % 2 == 0:
                self.hatbox(p + (0, .37, 0), r * .78, .28, ("PRC_BookCloth", PURPLE, NAVY, PURPLE)[i], ERMINE)
        # its cornice, the king's crown on it
        q.cbox(G, z0, z1, 6.0, 6.14, -.5, .1, BRASS, .02, skip="blr")
        q.cbox(G, z0, z1, 6.12, 6.5, -.1, .06, CREAM, .02, skip="blr")
        q.cbox(G, z0, z1, 6.48, 6.66, -.1, .2, MARBLE, .04, skip="blr")
        mid = (a + b) / 2
        W.P.crown_flat(q, G.moved(w=.05), mid, 6.12, .62, .03, BRASS)

    def head(self):
        """An arch hung with velvet, drawn back to either side."""
        q, h = self.q, self.ARCH
        self.arch(wall=CREAM, ring_mat=MARBLE, gold=BRASS, wide=.5, course=1.2, front=.1, key=.16)
        for way, z in (("s", BOARD1 - .36), ("n", BOARD1 + .36)):
            F = facing(way, z)
            line = h.grown(.52).curve(33 if not q.low else 17)
            q.tube(F.at(line[:, 0], np.minimum(line[:, 1], HIGH - .04), np.full(len(line), .02)), .035, BRASS, n=5)
        with q.apart("Curtain"):
            for a in (-1, 1):
                self.curtain(a)

    def curtain(self, a):
        """One of the two: gathered along the arch, held by a gold band at the pier, falling open to the floor."""
        q, h = self.q, self.ARCH
        m, n = (26, 22) if not q.low else (13, 9)
        s = np.linspace(0., 1., m)                                      # across, from the middle of the arch to its side
        top = h.grown(-.03)
        x0 = .35 + (5.62 - .35) * s
        y0 = np.interp(x0, *(lambda c: (c[c[:, 0] >= 0][:, 0][np.argsort(c[c[:, 0] >= 0][:, 0])], c[c[:, 0] >= 0][:, 1][np.argsort(c[c[:, 0] >= 0][:, 0])]))(top.curve(81)))
        tie, low = 3.05, .06
        rows = []
        for t in np.linspace(0, 1, n):
            if t < .62:                                                 # from the arch to the band
                k = t / .62
                e = k ** 1.0
                sag = math.sin(k * math.pi) * .42 * (1 - s) ** 1.3
                x = x0 * (1 - e) + (5.34 + .26 * s) * e
                y = y0 * (1 - e) + tie * e
                x, y = x + sag * .25, y - sag
                fold = .055 + .05 * math.sin(k * math.pi)
            else:                                                       # and on to the floor
                k = (t - .62) / .38
                x = 5.34 + .26 * s - (.36 * (1 - s)) * math.sin(min(1., k * 1.6) * math.pi / 2)
                y = np.full(m, tie + (low - tie) * k)
                fold = .055 + .04 * k
            z = BOARD1 + .02 + fold * np.sin(s * math.pi * 11.) + .02 * np.sin(s * 23. + t * 5)
            rows.append(np.stack([a * x, y, z], -1))
        G = np.stack(rows)
        dz = np.array([0., 0., .012])
        q.grid(G - dz, PURPLE, out=(0, 0, -1))
        q.grid(G + dz, PURPLE, out=(0, 0, 1))
        for z in (-.016, .016):                                          # its hem, the edge toward the way
            E = G[:, :2] + (0, 0, z)
            E = np.stack([E[:, 0], E[:, 0] * .55 + E[:, 1] * .45 + (0, 0, z * .2)], 1)
            q.grid(E, BRASS, out=(0, 0, 1 if z > 0 else -1))
        q.grid(np.stack([G[:, 0] - (0, 0, .016), G[:, 0] + (0, 0, .016)], 1), BRASS, out=(-a, -.3, 0))          # and across, or one looks in between its two sides
        t = np.arange(16) * 2 * math.pi / 16
        q.tube(np.stack([a * (5.47 + .2 * np.cos(t)), np.full(16, tie) + .03 * np.cos(t), BOARD1 + .02 + .14 * np.sin(t)], -1), .045, BRASS, n=6, closed=True)
        for i in (-1, 1):
            q.lathe(a * 5.27, BOARD1 + .02 + i * .13, [(.0, -.42), (.06, -.4), (.035, -.16), (.05, -.12), (.03, -.05), (.0, .0)], BRASS, y=tie, n=8)

    def ceiling(self):
        self.coffers(BOARD1, END - .2, 4, 2, CREAM, CREAM, BRASS)        # (up to the lintel)

    def door(self):
        """The wardrobe's opening is a little lower than this ceiling."""
        q = self.q
        q.box(-6.05, 6.05, 7.18, 7.54, END - .2, END + .02, MARBLE, .03, skip="tlr")         # (up to the wall over the opening, 7.5)
        q.box(-6.05, 6.05, 7.1, 7.2, END - .24, END + .02, BRASS, .015, skip="lr")

    floor = dict(pattern="grid", slab=[1.5, 1.5], joint=.012, bevel=.008, sink=.012, stones=["PawnRushCorridors/Materials/PR_Cor_MarbleCream", "PawnRushCorridors/Materials/PR_Cor_MarbleShade"], border="PawnRushCorridors/Materials/PR_Cor_MarbleCream", borderWidth=.5,
                 grout="PawnRushCorridors/Materials/PR_Cor_Brass", uv=1.)
    slots = [{"slot": "RV_Ruby", "file": "RoyalVault/Materials/RV_Ruby"}]

    def lamps(self):
        out = []
        mid = (BOARD1 + END) / 2 + .3
        for a in (-1, 1):
            out.append({"at": [a * 4.6, 5.6, round(mid, 3)], "range": 7., "light": 1.1, "flame": 0., "color": [1., .9, .74]})
            out.append({"at": [a * 4.6, 2.6, round(mid, 3)], "range": 4.5, "light": .6, "flame": 0., "color": [1., .9, .74]})
            out.append({"at": [a * 5.2, 3.9, NICHE.u], "range": 5., "light": 1., "flame": 0., "color": [1., .9, .74]})
        return out


if __name__ == "__main__":
    W.make(Wardrobe)
