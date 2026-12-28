# R1192: the passage into 3-6 the royal chapel (passage.py): its cream stone and white marble, blue strewn with gold stars, a
# window of coloured glass on either side, the font and the bell. The chapel's own look reads no light (ChapelLook): the last
# bay is made of it, what still stands in the court's light of plain stones of the same colours.
#   python p36_chapel.py
import math

import numpy as np

import palace_front as P
import passage as W
import upper_gate as U
from court_kit import Hole, facing
from passage import BOARD1, HEAD, HIGH, NICHE, PLANE, SILL

WALL, MARBLE, BLUE, VAULT, GOLD = "CL_Wall", "CL_Marble", "CL_Blue", "CL_Vault", "CL_Gold"
LIT_WALL, LIT_MARBLE, LIT_BLUE, CLOTH, LIT_GOLD, WATER = "PRC_ChapelWall", "PRC_ChapelMarble", "PRC_ChapelBlue", "PRC_ChapelCloth", "PRC_ChapelGold", "PRC_ChapelWater"
PANES = ["PRC_GlassBlue", "PRC_GlassAqua", "PRC_GlassBlue", "PRC_GlassRose", "PRC_GlassBlue", "PRC_GlassGold", "PRC_GlassAqua"]
LEAD = "PR_Cor_IronDark"
DEEP = .48


def clip(poly, window):
    """A convex pane cut to a convex window."""
    p = [np.asarray(a, float) for a in poly]
    n = len(window)
    for i in range(n):
        a, b = window[i], window[(i + 1) % n]
        side = lambda c: (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
        out = []
        for j in range(len(p)):
            c, d = p[j], p[(j + 1) % len(p)]
            sc, sd = side(c), side(d)
            if sc >= 0:
                out.append(c)
            if (sc > 0 > sd) or (sc < 0 < sd):
                out.append(c + (d - c) * sc / (sc - sd))
        p = out
        if len(p) < 3:
            return []
    return p


class Chapel(W.Passage):
    id = "P36_Chapel"
    place = "왕실 예배당으로 가는 통로"
    style = U.Style(wall=WALL, trim=MARBLE, plinth=LIT_BLUE, band=LIT_GOLD, accent=MARBLE, gold=LIT_GOLD, wood=MARBLE, iron=GOLD, ceiling=VAULT, cloth=CLOTH, candle="BH_Wax", runner=(CLOTH, LIT_GOLD), field=BLUE, ring=LIT_MARBLE, r=.03)
    end = 45.4
    half, band = 1.6, .12
    to = 51.

    def runner(self):
        W.Passage.runner(self)
        for a in (-1, 1):
            self.strip(*sorted((a * (self.half - .24), a * (self.half - .27))), LIT_GOLD, W.EDGE)
        self.fringe(self.to, LIT_GOLD)

    def sign(self, F, u, v, k, w, mat, flat=False):
        """The three stars of the banner over the chapel's door."""
        q = self.q
        back = w if flat else w - .05
        w = w if flat else w + .05
        W.plate(q, F, W.star(.36 * k, 5, .45) + (u, v + .03 * k), w, back, mat, chamfer=0. if flat else .014)
        for a in (-1, 1):
            W.plate(q, F, W.star(.15 * k, 5, .45) + (u + a * .42 * k, v - .12 * k), w, back, mat)
        W.plate(q, F, W.star(.11 * k, 4, .3) + (u, v + .5 * k), w, back, mat)

    def stars(self, F, places, size, mat=GOLD):
        if not self.q.low:
            for x, y, k in places:
                W.plate(self.q, F, W.star(size * k, 5, .45) + (x, y), .012, 0., mat)

    # ------------------------------------------------------------------------------------------------ the walls
    def dado(self, F, z0, z1, mat=None, cap=None, w=.02):
        """Blue panels, a gold star in each."""
        last = z0 > HEAD
        W.Passage.dado(self, F, z0, z1, mat=BLUE if last else None, cap=GOLD if last else None, w=w)
        n = max(1, int(round((z1 - z0) / 1.5)))
        for i in range(n):
            W.plate(self.q, F.moved(w=w), W.star(.2, 5, .45) + (z0 + (z1 - z0) * (i + .5) / n, .58), .03, 0., GOLD if last else LIT_GOLD)

    def niche(self, F, **k):
        W.Passage.niche(self, F, back=CLOTH, inside=LIT_MARBLE, deep=DEEP)
        self.stars(F.moved(NICHE.u, 0., -DEEP), [(-.5, 4.15, 1.), (.1, 4.4, .8), (.52, 4.0, 1.2), (-.62, 3.4, .8), (.64, 3.2, .8), (-.66, 2.5, 1.), (.66, 2.4, .9)], .075, LIT_GOLD)

    def content(self, F, u, v, deep):
        q = self.q
        G = F.moved(w=-deep)
        p = G.at(u, v, .28)
        if F.w[0] < 0:
            # the font, a gold star over its water
            q.lathe(p[0], p[2], [(.34, 0), (.34, .08), (.26, .13), (.13, .22), (.12, .62), (.2, .72), (.4, .84), (.47, 1.), (.47, 1.1), (.41, 1.1), (.38, 1.03)], LIT_MARBLE, y=p[1], n=24)
            q.lathe(p[0], p[2], [(.475, 1.02), (.49, 1.05), (.475, 1.08)], LIT_GOLD, y=p[1], n=24)
            q.lathe(p[0], p[2], [(.4, 1.055), (.0, 1.06)], WATER, y=p[1], n=24)
            q.lathe(p[0], p[2], [(.14, .36), (.17, .4), (.14, .44)], LIT_GOLD, y=p[1], n=16)
            W.plate(q, G, W.star(.36, 8, .5) + (u, v + 2.05), .1, .02, LIT_GOLD, chamfer=.03)
            W.disc_plate(q, G, u, v + 2.05, .42, .47, .06, 0., LIT_GOLD, n=30)
        else:
            # the noon bell on its beam, candles under it
            q.cbox(G, u - .82, u + .82, v + 2.62, v + 2.8, .1, .42, "PR_Cor_Walnut", .03, skip="b")
            m = v + 1.6
            q.lathe(p[0], p[2], [(.44, .0), (.46, .02), (.4, .1), (.32, .26), (.26, .5), (.23, .68), (.12, .82), (.0, .86)], LIT_GOLD, y=m, n=24)
            q.lathe(p[0], p[2], [(.42, .01), (.3, .2), (.0, .24)], "PR_Cor_Brass", y=m, n=24)
            q.lathe(p[0], p[2], [(.3, .33), (.325, .35), (.29, .39)], "PR_Cor_Brass", y=m, n=24)
            q.ball(p[0], m - .02, p[2], .07, "PR_Cor_Brass", n=10)
            q.tube([(p[0], m + .84, p[2]), (p[0], v + 2.66, p[2])], .06, "PR_Cor_Brass", n=8)
            for x, h in ((-.5, .34), (-.28, .22), (.3, .26), (.52, .4)):
                c = G.at(u + x, v, .3)
                q.lathe(c[0], c[2], [(.1, 0), (.1, .03), (.05, .05), (.05, .07)], LIT_GOLD, y=c[1], n=10)
                q.lathe(c[0], c[2], [(.05, .06), (.05, h), (.012, h + .01)], "BH_Wax", y=c[1], n=9)

    CANDLES = ((-.5, .34), (-.28, .22), (.3, .26), (.52, .4))

    def pier(self, F, z, half=.42, out=.22, top=None):
        U.pilaster(self.q, F, z, 0., top or HIGH - .02, half, out, MARBLE, GOLD)

    def wall(self, F):
        q, z0, z1 = self.q, BOARD1 + .3, self.end
        mid = (z0 + z1) / 2 + .05
        h = Hole(mid, .74, 1.5, 4.25)
        self.up.wall(F, BOARD1, z1 + .03, SILL - .05, HIGH, [h], mat=WALL, pad=.05)
        self.dado(F, z0, z1, w=.05)
        q.arch(F, h, .2, MARBLE, n=13, front=.14, reveal=.2, r=.02, course=.75, key=.05, key_mat=GOLD)
        q.cbox(F, mid - 1.02, mid + 1.02, h.v0 - .14, h.v0, -.2, .2, MARBLE, .03, skip="b")
        self.glass(F.moved(w=-.18), h)
        # a slender shaft on either side, a gold ring round it
        for a in (-1, 1):
            c = F.at(mid + a * 1.06, SILL + .02, .1)
            q.lathe(c[0], c[2], [(.13, 0), (.13, .06), (.08, .12), (.075, 1.5)], MARBLE, y=c[1], n=12)
            q.lathe(c[0], c[2], [(.08, 1.48), (.11, 1.52), (.11, 1.58), (.08, 1.62)], GOLD, y=c[1], n=12)
            q.lathe(c[0], c[2], [(.075, 1.6), (.075, 3.0), (.09, 3.04), (.15, 3.2), (.15, 3.26), (.0, 3.27)], MARBLE, y=c[1], n=12)
        F2 = F.moved(w=.01)
        for x, y, k in ((mid - .85, 5.15, 1.), (mid + .85, 5.15, 1.)):
            W.plate(q, F2, W.star(.13 * k, 5, .45) + (x, y), .05, 0., GOLD)

    def glass(self, F, h):
        """Coloured panes in a lattice of lead, three round pictures over them."""
        q = self.q
        line = np.vstack([[(h.u - h.half, h.v0)], h.curve(17), [(h.u + h.half, h.v0)]])
        if sum(line[i][0] * line[(i + 1) % len(line)][1] - line[(i + 1) % len(line)][0] * line[i][1] for i in range(len(line))) < 0:
            line = line[::-1]
        if q.low:
            A, mid = F.at(line[:, 0], line[:, 1], 0.), F.at(h.u, 3., 0.)
            q.faces([[mid, A[i], A[(i + 1) % len(A)]] for i in range(len(A))], PANES[0], out=F.w)
        else:
            a, b = .37, .52
            for i in range(-4, 5):
                for j in range(-1, int((h.crown - h.v0) / (b / 2)) + 2):
                    if (i + j) & 1:
                        continue
                    c = np.array([h.u + i * a / 2 * 1., h.v0 + j * b / 2 * 1.])
                    pane = clip([c + (-a / 2, 0), c + (0, -b / 2), c + (a / 2, 0), c + (0, b / 2)], line)
                    if len(pane) < 3:
                        continue
                    A = [F.at(*p, 0.) for p in pane]
                    q.faces([[A[0], A[k], A[k + 1]] for k in range(1, len(A) - 1)], PANES[(i * 3 + j * 2) % len(PANES)], out=F.w)
                    q.tube(F.at(np.array([p[0] for p in pane]), np.array([p[1] for p in pane]), np.full(len(pane), .004)), .009, LEAD, n=3, closed=True)
        for y, r, mat, what in ((h.v0 + .62, .36, "PRC_GlassRose", "star"), (h.v0 + 1.62, .42, "PRC_GlassBlue", "crown"), (h.v0 + 2.62, .36, "PRC_GlassRose", "star")):
            W.disc_plate(q, F, h.u, y, 0., r, .02, 0., mat, n=26)
            W.disc_plate(q, F, h.u, y, r - .03, r + .02, .035, 0., LEAD, n=26)
            W.disc_plate(q, F, h.u, y, r - .11, r - .06, .03, 0., "PRC_GlassPale", n=26)
            if what == "star":
                W.plate(q, F, W.star(r * .6, 8, .5) + (h.u, y), .034, .02, "PRC_GlassGold")
            else:
                P.crown_flat(q, F, h.u, y - .15, .42, .034, "PRC_GlassGold")

    # ------------------------------------------------------------------------------------------------ over head
    def head(self):
        """A white arch under a blue wall of stars."""
        q, h = self.q, self.ARCH
        self.arch(wall=BLUE, ring_mat=MARBLE, gold=GOLD, wide=.5, course=1.1, front=.12, key=.16)
        for way, z in (("s", BOARD1 - .36), ("n", BOARD1 + .36)):
            F = facing(way, z)
            for a in (-1, 1):
                self.stars(F, [(a * x, y, k) for x, y, k in ((5.6, 6.95, 2.2), (5.05, 7.18, 1.2), (5.75, 6.5, 1.2), (4.5, 7.2, 1.5))], .08)
            line = h.grown(.52).curve(33 if not q.low else 17)
            q.tube(F.at(line[:, 0], np.minimum(line[:, 1], HIGH - .04), np.full(len(line), .02)), .035, GOLD, n=5)

    def ceiling(self):
        self.barrel([BOARD1 + .55, self.end - .2], 5, MARBLE, VAULT, GOLD, foot=5.35, rib=(.3, .18), purlin=(.06, .05), rosette=False)
        self.gable(self.end + .02, 5.35, HIGH - .06, BLUE)

    def door(self):
        """Up to the lintel of the chapel's own doorway (7.5)."""
        q = self.q
        q.box(-6.05, 6.05, HIGH - .1, 7.56, self.end - .16, self.end + .06, MARBLE, .02, skip="tlr")

    floor = dict(pattern="grid", slab=[13., 6.], joint=.004, bevel=.0, sink=.002, stones=["ChapelLook/Floor"], border="ChapelLook/Marble", borderWidth=.45, grout="ChapelLook/Marble", board="ChapelLook/Marble", uv=1., end=45.4)
    slots = [{"slot": "CL_" + s, "file": "ChapelLook/" + s} for s in ("Wall", "Marble", "Blue", "Vault", "Gold")]

    def lamps(self):
        out = []
        for a in (-1, 1):
            out.append({"at": [a * 5.2, 3.9, NICHE.u], "range": 5.5, "light": 1.2, "flame": 0., "color": [1., .93, .8]})
            out.append({"at": [a * 4.9, 3.2, 44.1], "range": 7., "light": 1.1, "flame": 0., "color": [.86, .9, 1.]})
        G = facing("e", -PLANE).moved(w=-DEEP)
        for x, h in self.CANDLES:
            c = G.at(NICHE.u + x, SILL + h + .1, .3)
            out.append({"at": [round(float(i), 3) for i in c], "range": 0., "light": 0., "flame": .13})
        return out


if __name__ == "__main__":
    W.make(Chapel)
