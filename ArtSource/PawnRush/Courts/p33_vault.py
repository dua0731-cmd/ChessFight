# R1192: the passage into 3-3 the royal vault (passage.py): navy walls in gold frames, two round strong-room doors, the bars and
# the crown in the niches, white marble laid in gold; its crimson runner meets the vault's great carpet.
#   python p33_vault.py
import math

import numpy as np

import palace_front as P
import passage as W
import upper_gate as U
from court_kit import facing
from passage import BOARD1, END, HIGH, NICHE, PLANE, SILL

NAVY, CREAM, WHITE, GOLD, WORN, BAR, GREEN, RED, VELVET = "RV_WallNavy", "RV_MarbleCream", "RV_MarbleWhite", "RV_Gold", "RV_GoldWorn", "RV_GoldBar", "RV_VaultGreen", "RV_CarpetRed", "RV_VelvetPurple"
GEMS = ("RV_Ruby", "RV_Sapphire", "RV_Emerald", "RV_Diamond")
STEEL = "PRC_WindowSilver"
DEEP = .48


class Vault(W.Passage):
    id = "P33_Vault"
    place = "왕실 금고로 가는 통로"
    style = U.Style(wall=NAVY, trim=CREAM, plinth=NAVY, band=GOLD, accent=CREAM, gold=GOLD, wood=NAVY, iron=GOLD, ceiling=NAVY, cloth=RED, candle="BH_Wax", runner=(RED, W.THREAD), field=NAVY, ring=CREAM, r=.03)
    half, band = 1.7, .2
    to = 50.                            # the vault's great carpet begins there

    def runner(self):
        W.Passage.runner(self)
        for a in (-1, 1):
            self.strip(*sorted((a * (self.half - .32), a * (self.half - .35))), W.THREAD, W.EDGE)

    def sign(self, F, u, v, k, w, mat, flat=False):
        """Two crossed keys."""
        q = self.q
        back = w if flat else w - .05
        for i, a in enumerate((-1, 1)):
            at = w if flat else w + .035 + .02 * i
            G = W.turned(F, u, v, a * math.radians(42))
            W.disc_plate(q, G, 0., .36 * k, .085 * k, .17 * k, at, back, mat, n=20)
            W.plate(q, G, np.array([(-.035, -.5), (.035, -.5), (.035, .2), (-.035, .2)]) * k, at, back, mat)
            W.plate(q, G, np.array([(-.075, .1), (.075, .1), (.075, .16), (-.075, .16)]) * k, at, back, mat)
            for y0, y1, x in ((-.5, -.42, .19), (-.37, -.31, .15)):
                W.plate(q, G, np.array([(0., y0), (-a * x, y0), (-a * x, y1), (0., y1)]) * k, at, back, mat)

    # ------------------------------------------------------------------------------------------------ the walls
    def dado(self, F, z0, z1, mat=None, cap=None, w=.02):
        """Notched gold frames on navy, as round the vault."""
        q = self.q
        G = F.moved(w=w)
        q.panel(G, z0, z1, .1, SILL - .02, NAVY, cut=3.)
        q.cbox(G, z0, z1, -.05, .16, -.1, .06, GOLD, .025, skip="bdlr")
        q.cbox(G, z0, z1, SILL - .12, SILL - .012, -.3, .07, GOLD, .03, skip="blr")
        n = max(1, int(round((z1 - z0) / 1.5)))
        for i in range(n):
            a, b = z0 + (z1 - z0) * i / n + .13, z0 + (z1 - z0) * (i + 1) / n - .13
            W.panel(q, G, a, b, .27, .9, None, GOLD, notch=.1, r=.026)

    def niche(self, F, **k):
        W.Passage.niche(self, F, back=RED, inside=CREAM, deep=DEEP)

    def content(self, F, u, v, deep):
        q = self.q
        G = F.moved(w=-deep)
        p = G.at(u, v, .27)
        if F.w[0] < 0:
            # the king's gold, a ruby on top of it
            q.cbox(G, u - .72, u + .72, v, v + .46, .03, .5, CREAM, .03, skip="b")
            q.cbox(G, u - .76, u + .76, v + .44, v + .54, .0, .54, GOLD, .02, skip="b")
            y, wide, high = v + .54, .272, .135
            for row in range(5):
                n = 5 - row
                for i in range(n):
                    x = u + (i - (n - 1) / 2) * wide
                    a = np.array([(-.13, 0), (.13, 0), (.105, high), (-.105, high)])
                    W.plate(q, G, a + (x, y), .46 - row * .03, .08 + row * .03, BAR if (i + row) % 2 else GOLD, chamfer=.014)
                y += high
            self.gem(G.at(u, y + .13, .27), .15, GEMS[0])
        else:
            # the crown on its cushion
            q.lathe(p[0], p[2], [(.36, 0), (.36, .1), (.28, .15), (.23, .3), (.23, .86), (.31, .94), (.31, 1.04), (.0, 1.04)], CREAM, y=p[1], n=20)
            q.lathe(p[0], p[2], [(.3, .1), (.3, .14), (.26, .17)], GOLD, y=p[1], n=20)
            q.lathe(p[0], p[2], [(.0, 1.02), (.28, 1.03), (.38, 1.1), (.4, 1.17), (.36, 1.24), (.2, 1.29), (.0, 1.3)], VELVET, y=p[1], n=20)
            y, r = p[1] + 1.26, .26
            q.lathe(p[0], p[2], [(r - .02, .0), (r + .02, .0), (r + .035, .03), (r + .035, .13), (r + .02, .16), (r - .02, .16), (r - .02, .0)], GOLD, y=y, n=24)
            t = np.linspace(0, 1, 9)
            for i in range(8):
                a = 2 * math.pi * i / 8
                d = np.array([math.cos(a), 0., math.sin(a)])
                q.ball(*(np.array([p[0], y + .08, p[2]]) + d * (r + .035)), .035, GEMS[i % 4], n=8)
                e = np.array([-d[2], 0., d[0]])
                c = np.array([p[0], y + .15, p[2]]) + d * r
                H = W.Frame(c, e, np.array((0., 1., 0.)) + d * .25, d)
                W.plate(q, H, np.array([(-.075, 0), (.075, 0), (.045, .1), (.07, .17), (0., .27 if i % 2 else .2), (-.07, .17), (-.045, .1)]), .012, -.012, GOLD)
                if i % 2 == 0:
                    arc = np.array([p[0], y + .15, p[2]]) + np.stack([d[0] * r * (1.12 * np.cos(t * math.pi / 2) + .0), .4 * np.sin(t * math.pi / 2), d[2] * r * (1.12 * np.cos(t * math.pi / 2))], -1)
                    q.tube(arc, .022, GOLD, n=6)
            q.ball(p[0], y + .59, p[2], .06, GOLD, n=10)
            q.ball(p[0], y + .27, p[2], .2, VELVET, n=14)
            self.gem(np.array([p[0], y + .7, p[2]]), .06, GEMS[1])

    def gem(self, p, r, mat):
        """A cut stone."""
        self.q.lathe(p[0], p[2], [(.0, -r), (r, .0), (r * .98, .1 * r), (r * .55, r * .5), (.0, r * .5)], mat, y=p[1], n=8, crease=5)

    def pier(self, F, z, half=.42, out=.22, top=None):
        U.pilaster(self.q, F, z, 0., top or HIGH - .02, half, out, CREAM, GOLD)

    def wall(self, F):
        q, z0, z1 = self.q, BOARD1 + .3, END
        q.panel(F, BOARD1, z1 + .05, SILL - .05, HIGH, NAVY, cut=3.)
        self.dado(F, z0, z1 - .2, w=.05)
        mid = (z0 + z1) / 2 + .02
        W.panel(q, F, z0 + .22, z1 - .16, 1.36, 6.2, None, GOLD, w=.01, notch=.26, r=.04, inner=.1)
        self.strongroom(F, mid, 3.55, 1.12, 1 if F.w[0] < 0 else -1)
        q.cbox(F, z0, z1 - .2, 6.52, 6.72, -.05, .12, GOLD, .03, skip="blr")
        W.picture_light(q, F.moved(w=.02), mid, 5.55, .6, GOLD)

    def strongroom(self, F, u, v, r, hinge):
        """A round strong-room door, shut: green enamel and gold, its bolts and its wheel."""
        q = self.q
        n = 40 if not q.low else 22
        W.disc_plate(q, F, u, v, r + .02, r + .26, .12, 0., CREAM, n=n)
        W.disc_plate(q, F, u, v, r + .0, r + .09, .17, 0., GOLD, n=n)
        W.disc_plate(q, F, u, v, .0, r, .1, 0., GREEN, n=n)
        W.disc_plate(q, F, u, v, r * .80, r * .90, .15, .1, GOLD, n=n)
        W.disc_plate(q, F, u, v, .0, r * .34, .17, .1, GOLD, n=n // 2)
        W.disc_plate(q, F, u, v, .0, r * .25, .21, .17, GREEN, n=n // 2)
        for i in range(8):
            a = 2 * math.pi * (i + .5) / 8
            G = W.turned(F, u, v, a)
            q.cbox(G, r * .32, r * .82, -.05, .05, .09, .16, STEEL, .015, skip="b")
            q.cbox(G, r * .52, r * .62, -.085, .085, .09, .175, GOLD, .012, skip="b")
        if not q.low:
            for i in range(24):
                a = 2 * math.pi * i / 24
                q.stud(F, u + math.cos(a) * (r + .175), v + math.sin(a) * (r + .175), .12, .035, GOLD)
        c = F.at(u, v, .34)
        q.tube([F.at(u, v, .2), F.at(u, v, .4)], .06, GOLD, n=10)
        for i in range(5):
            a = 2 * math.pi * i / 5 + .3
            tip = F.at(u + math.cos(a) * .46, v + math.sin(a) * .46, .34)
            q.tube([c, tip], .024, GOLD, n=6)
            q.ball(*tip, .05, GOLD, n=8)
        t = np.arange(24) * 2 * math.pi / 24
        q.tube(F.at(u + np.cos(t) * .34, v + np.sin(t) * .34, np.full(24, .34)), .022, GOLD, n=5, closed=True)
        for y in (-.52, .52):
            x = u + hinge * (r + .1)
            q.cbox(F, x - .24, x + .24, v + y * r * 1.2 - .11, v + y * r * 1.2 + .11, .05, .22, STEEL, .03, skip="b")
            q.tube([F.at(x + hinge * .12, v + y * r * 1.2 - .17, .2), F.at(x + hinge * .12, v + y * r * 1.2 + .17, .2)], .06, GOLD, n=8)

    # ------------------------------------------------------------------------------------------------ over head
    def head(self):
        """The strong room's own ring: green enamel set with gold bolts."""
        q, h = self.q, self.ARCH
        self.arch(wall=NAVY, ring_mat=GREEN, gold=GOLD, wide=.56, course=1.4, front=.12, key=.18)
        for way, z in (("s", BOARD1 - .36), ("n", BOARD1 + .36)):
            F = facing(way, z)
            for by, r in ((.03, .04), (.55, .04)):
                line = h.grown(by).curve(37 if not q.low else 19)
                q.tube(F.at(line[:, 0], np.minimum(line[:, 1], HIGH - .04), np.full(len(line), .12 if by < .1 else .05)), r, GOLD, n=6)
            line = h.grown(.29).curve(61)
            step = np.concatenate([[0], np.cumsum(np.hypot(*np.diff(line, axis=0).T))])
            if not q.low:
                for i in range(22):
                    s = step[-1] * (i + .5) / 22
                    x, y = np.interp(s, step, line[:, 0]), np.interp(s, step, line[:, 1])
                    if abs(x) > .45:
                        q.stud(F, x, y, .12, .07, GOLD)

    def ceiling(self):
        self.coffers(BOARD1, END - .2, 4, 2, NAVY, NAVY, GOLD)          # (up to the lintel)
        q = self.q
        for z in np.linspace(BOARD1, END, 3)[1:]:
            q.box(-6.02, 6.02, HIGH - .38, HIGH - .32, z - .06 - (.09 if z > 45 else 0), z + .06 - (.09 if z > 45 else 0), GOLD, .012, skip="lr")

    def door(self):
        """The vault's opening is 7.2 m high; a gold lintel up to this ceiling, and one down each jamb."""
        q = self.q
        q.box(-6.05, 6.05, 7.04, HIGH + .02, END - .22, END + .02, GOLD, .03, skip="tlr")
        for a in (-1, 1):
            q.box(*sorted((a * 5.86, a * 6.05)), 0., 7.06, END - .22, END + .02, GOLD, .03, skip="td")

    floor = dict(pattern="grid", slab=[2., 2.], joint=.045, bevel=.0, sink=.004, stones=["RoyalVault/Materials/RV_MarbleWhite"], border="RoyalVault/Materials/RV_MarbleCream", borderWidth=.4, grout="RoyalVault/Materials/RV_Gold", uv=1.)
    slots = [{"slot": s, "file": "RoyalVault/Materials/" + s} for s in (NAVY, CREAM, WHITE, GOLD, WORN, BAR, GREEN, RED, VELVET) + GEMS]

    def lamps(self):
        out = []
        mid = (BOARD1 + .3 + END) / 2 + .02
        for a in (-1, 1):
            out.append({"at": [a * 5.0, 5.3, round(mid, 3)], "range": 7., "light": 1.2, "flame": 0., "color": [1., .88, .68]})
            out.append({"at": [a * 5.2, 3.9, NICHE.u], "range": 5., "light": 1., "flame": 0., "color": [1., .88, .68]})
        return out


if __name__ == "__main__":
    W.make(Vault)
