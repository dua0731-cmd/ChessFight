# R1192: the passage into 3-5 the king's cabinet (passage.py): slate blue walls, a registry of walnut drawers and rolled
# papers, the great quill and the seal, a crimson runner to its red vestibule; and the wall round that vestibule, 7 m wide
# where the corridor is 12, with the bodies that stand in it (there was nothing beside it to walk against).
#   python p35_cabinet.py
import math

import numpy as np

import passage as W
import upper_gate as U
from court_kit import facing
from passage import BOARD1, END, HIGH, NICHE, PLANE, SILL

SLATE, NAVY, WALNUT, DARK, BRASS, PAPER, RED, PLASTER, STONE = "PRC_CabinetWall", "PR_Cor_NavyPaint", "PR_Cor_Walnut", "PR_Cor_WalnutDark", "PR_Cor_Brass", "PRC_CabinetPaper", "PRC_CabinetCarpet", "PR_Cor_Plaster", "PRC_CabinetFloor"
IRON, PANE = "PR_Cor_IronDark", "PRC_Globe"
DEEP = .5
DOOR, LINTEL, ROOF = 3.52, 6.2, 9.15    # the vestibule's half width, the door's head, the vestibule's ceiling (9.0)


def feather(bend=.16, n=14):
    """A quill's outline, one long, its nib at the origin, its tip up."""
    t = np.linspace(.22, 1., n)
    mid = bend * (t ** 2) * .9
    wide = .115 * np.sin(np.clip((t - .2) / .8, 0, 1) ** .62 * math.pi) ** .8
    left, right = np.stack([mid - wide * 1.15, t], -1), np.stack([mid + wide, t], -1)
    cut = []
    for i, p in enumerate(left[::-1]):
        cut.append(p)
        if i in (4, 8):                                             # a split in the vane
            cut += [p + (.055, -.02), p + (-.004, -.035)]
    return np.vstack([[(-.008, .0), (.008, .0)], [(.016, .2)], right, cut, [(-.012, .2)]])


class Cabinet(W.Passage):
    id = "P35_Cabinet"
    place = "국왕 집무실로 가는 통로"
    style = U.Style(wall=SLATE, trim=NAVY, plinth=SLATE, band=BRASS, accent=NAVY, gold=BRASS, wood=NAVY, iron=IRON, ceiling=PLASTER, cloth=PAPER, candle="BH_Wax", runner=(RED, W.THREAD), field=PLASTER, ring=WALNUT, r=.03)
    half, band = 1.7, .12

    def runner(self):
        W.Passage.runner(self)
        for a in (-1, 1):
            self.strip(*sorted((a * (self.half - .24), a * (self.half - .28))), W.THREAD, W.EDGE)

    def sign(self, F, u, v, k, w, mat, flat=False):
        """A quill in its ink."""
        q = self.q
        back = w if flat else w - .05
        w = w if flat else w + .05
        G = W.turned(F, u - .12 * k, v - .3 * k, math.radians(-24))
        W.plate(q, G, feather() * k * .98, w, back, mat, chamfer=0. if flat else .01)
        W.plate(q, F, np.array([(-.3, -.5), (.12, -.5), (.16, -.42), (.12, -.24), (.02, -.17), (.02, -.12), (-.2, -.12), (-.2, -.17), (-.3, -.24), (-.34, -.42)]) * k + (u, v), w, back, mat)

    def arms(self):
        """The king's decrees: parchment in the arches, written in blue, sealed in red."""
        q = self.q
        s = self.s
        gold, s.gold = s.gold, NAVY
        W.Passage.arms(self)
        s.gold = gold
        F = facing("s", 35.98)
        for x in W.P.ARMS:
            G = F.moved(x, 1.66, .1)
            for a in (-1, 1):
                W.plate(q, G, np.array([(a * .02, 0.), (a * .16, -.03), (a * .24, -.44), (a * .15, -.39), (a * .08, -.47)]), .014, 0., RED)
            t = np.arange(18) * 2 * math.pi / 18
            r = .2 * (1 + .05 * np.sin(5 * t))
            W.plate(q, G, np.stack([np.cos(t) * r, np.sin(t) * r], -1), .06, .0, RED, chamfer=.02)
            W.P.crown_flat(q, G, 0., -.085, .24, .062, RED)
            if not q.low:
                for i, wide in enumerate((.62, .7, .56)):
                    q.cbox(F, x - wide, x + wide, 2.2 - i * .1, 2.215 - i * .1, .1, .106, NAVY, 0., skip="b")

    # ------------------------------------------------------------------------------------------------ the niches
    def niche(self, F, **k):
        W.Passage.niche(self, F, back=SLATE, inside=WALNUT, deep=DEEP)

    def content(self, F, u, v, deep):
        q = self.q
        G = F.moved(w=-deep)
        if F.w[0] < 0:
            # the king's quill in a brass well, a written sheet hanging over the sill
            p = G.at(u - .22, v, .24)
            q.lathe(p[0], p[2], [(.34, 0), (.36, .05), (.34, .1), (.3, .16), (.31, .34), (.22, .48), (.16, .52), (.16, .6), (.2, .64), (.2, .68), (.0, .68)], BRASS, y=p[1], n=20)
            H = W.turned(G.moved(0., 0., .24), u - .22, v + .42, math.radians(-15))
            W.plate(q, H, feather() * 2.5, .02, -.02, PAPER, chamfer=.01)
            shaft = np.linspace(0, .97, 9)
            q.tube(H.at(.16 * .9 * np.maximum(0., shaft) ** 2 * 2.5, shaft * 2.5, np.full(9, .02)), .018, BRASS, n=5)
            t = np.linspace(0, 1, 8)
            y = np.where(t < .55, .02, .02 - (t - .55) * 1.5)
            z = np.where(t < .55, .1 + t * .72, .1 + .55 * .72 + .205 + .02 * np.sin(t * 9))
            q.grid(np.stack([G.at(np.full(8, u + x), v + y, z) for x in (.12, .66)]), PAPER, out=G.v + G.w)
        else:
            # the rolls of the year in their basket, bundles of papers tied in red
            y = v
            for i, (half, high, turn) in enumerate(((.6, .2, .0), (.56, .16, .03), (.58, .22, -.03), (.5, .15, .02))):
                q.cbox(G, u + turn - half, u + turn + half, y, y + high, .05, .46, PAPER, .015, skip="b")
                for x in (-.3, .3):
                    q.cbox(G, u + turn + x - .03, u + turn + x + .03, y - .002, y + high + .004, .04, .468, RED, .0, skip="b")
                if not q.low:
                    for n in range(1, int(high / .035)):
                        q.cbox(G, u + turn - half + .01, u + turn + half - .01, y + n * .035, y + n * .035 + .006, .45, .462, "PR_Cor_BookTan", 0., skip="b")
                y += high
            rng = np.random.default_rng(35)
            for i in range(9):                                      # rolled plans standing on the pile
                x, h = -.44 + .11 * i, rng.uniform(.75, 1.35)
                lean = rng.uniform(-.07, .07)
                q.tube([G.at(u + x, y, .2 + .1 * (i % 2)), G.at(u + x + lean, y + h, .2 + .1 * (i % 2))], .05, PAPER, n=9)
                q.tube([G.at(u + x + lean * .55, y + h * .52, .2 + .1 * (i % 2)), G.at(u + x + lean * .6, y + h * .58, .2 + .1 * (i % 2))], .055, (RED, NAVY, BRASS)[i % 3], n=9)
            q.cbox(G, u - .56, u + .56, y - .0, y + .42, .06, .42, WALNUT, .03, skip="b")
            for k in (.05, .33):
                q.cbox(G, u - .58, u + .58, y + k, y + k + .05, .05, .44, BRASS, .012, skip="b")

    # ------------------------------------------------------------------------------------------------ the last bay
    def pier(self, F, z, half=.42, out=.22, top=None):
        U.pilaster(self.q, F, z, 0., top or HIGH - .02, half, out, NAVY, BRASS)

    def wall(self, F):
        """The registry: drawers with their labels, over them the pigeonholes full of rolls."""
        q, z0, z1 = self.q, BOARD1 + .3, END - .3
        side = 1 if F.w[0] < 0 else -1
        q.panel(F, BOARD1, END, SILL - .05, HIGH, SLATE, cut=3.)
        self.dado(F, z0, z1, w=.05)
        a, b = z0 + .26, z1 - .1
        G = F.moved(w=.02)
        foot, top, rows, cols = 1.2, 5.0, 8, 6
        q.cbox(G, a - .08, b + .08, SILL - .02, 6.3, -.1, .05, DARK, .02, skip="b")
        dw, dh = (b - a) / cols, (top - foot) / rows
        for i in range(cols):
            for j in range(rows):
                u0, u1, v0, v1 = a + dw * i + .025, a + dw * (i + 1) - .025, foot + dh * j + .025, foot + dh * (j + 1) - .025
                out = .10 if (i * 7 + j * 5 + (side > 0) * 3) % 11 else .24        # one stands open here and there
                q.cbox(G, u0, u1, v0, v1, .04, out, WALNUT, .012 if not q.low else 0., skip="b")
                if q.low:
                    continue
                m, h = (u0 + u1) / 2, (v0 + v1) / 2
                q.cbox(G, m - .1, m + .1, h + .03, h + .14, out - .005, out + .008, BRASS, 0., skip="b")
                q.faces([[G.at(m - .085, h + .045, out + .010), G.at(m + .085, h + .045, out + .010), G.at(m + .085, h + .125, out + .010), G.at(m - .085, h + .125, out + .010)]], PAPER, out=G.w)
                q.tube([G.at(m - .06, h - .06, out), G.at(m - .05, h - .075, out + .035), G.at(m + .05, h - .075, out + .035), G.at(m + .06, h - .06, out)], .011, BRASS, n=4)
        # the pigeonholes
        q.cbox(G, a - .08, b + .08, top + .02, top + .14, -.1, .16, BRASS, .02, skip="b")
        ph = (6.2 - top - .16) / 2
        for i in range(cols + 1):
            q.cbox(G, a + dw * i - .025, a + dw * i + .025, top + .14, 6.22, .0, .14, WALNUT, .01, skip="b")
        for j in range(3):
            q.cbox(G, a - .02, b + .02, top + .13 + ph * j, top + .17 + ph * j, .0, .14, WALNUT, .01, skip="b")
        rng = np.random.default_rng(350 + side)
        for i in range(cols):
            for j in range(2):
                r, y0 = .082, top + .17 + ph * j
                for x, y in ((-.095, r), (.095, r), (0., r * 2.72)) if rng.random() < .75 else ((-.095, r), (.095, r)):
                    c = a + dw * (i + .5) + x
                    W.disc_plate(q, G, c, y0 + y + .005, r * .5, r, .12 + rng.uniform(-.02, .03), .05, PAPER, n=10)
                    W.disc_plate(q, G, c, y0 + y + .005, 0., r * .5, .10, .05, (RED, NAVY, BRASS)[int(rng.integers(3))], n=8)
        # its cornice, a brass light over it
        q.cbox(G, z0, z1, 6.26, 6.44, -.1, .2, NAVY, .03, skip="blr")
        q.cbox(G, z0, z1, 6.42, 6.5, -.1, .26, BRASS, .015, skip="blr")
        W.picture_light(q, G.moved(w=.12), (a + b) / 2, 6.5, .62, BRASS)

    def head(self):
        """A slate beam with the royal seal on it."""
        q = self.q
        self.beam(BOARD1, 6.42, mat=NAVY, gold=BRASS)
        for way, z in (("s", BOARD1 - .36), ("n", BOARD1 + .36)):
            F = facing(way, z)
            t = np.arange(28) * 2 * math.pi / 28
            r = .6 * (1 + .035 * np.sin(7 * t))
            W.plate(q, F, np.stack([np.cos(t) * r, np.sin(t) * r + 6.72], -1), .14, .0, RED, chamfer=.05, rear=True)       # (it hangs below the beam)
            W.disc_plate(q, F, 0., 6.72, .40, .45, .165, .13, RED, n=30)
            W.P.crown_flat(q, F, 0., 6.5, .52, .14, RED)
            for a in (-1, 1):
                W.plate(q, F, np.array([(a * .4, 6.76), (a * 2.2, 6.86), (a * 2.05, 6.74), (a * 2.2, 6.62), (a * .4, 6.6)]), .05, 0., RED)

    def ceiling(self):
        self.coffers(BOARD1, END, 4, 2, NAVY, PLASTER, BRASS)

    # ------------------------------------------------------------------------------------------------ the vestibule's wall
    def door(self):
        """The wall across the corridor's end, a walnut door-case in it as wide as the vestibule behind."""
        q = self.q
        F, B = facing("s", END - .3), facing("n", END + .08)
        for a in (-1, 1):
            u0, u1 = sorted((a * DOOR, a * 6.05))
            q.panel(F, u0, u1, 0., HIGH, SLATE, cut=3.)
            self.dado(F, *sorted((a * 4.5, a * 5.9)), w=.05)
            W.panel(q, F, *sorted((a * 4.62, a * 5.74)), 1.4, 6.0, None, BRASS, w=.01, notch=.2, r=.03, inner=.08)
            q.panel(facing("e" if a < 0 else "w", a * DOOR), END - .3, END + .1, 0., LINTEL, WALNUT)
            U.pilaster(q, F, a * 3.98, 0., LINTEL + .02, .4, .2, WALNUT, BRASS)
            W.lantern(q, F.moved(w=.02), a * 5.18, 4.0, IRON, PANE, k=1.15)
        q.panel(F, -DOOR - .1, DOOR + .1, LINTEL, HIGH, SLATE, cut=3.)
        q.panel(facing("down", LINTEL), -DOOR, DOOR, END - .3, END + .1, WALNUT)
        q.panel(B, -DOOR - .1, DOOR + .1, LINTEL, ROOF, SLATE, cut=3.)
        q.cbox(B, -DOOR - .1, DOOR + .1, LINTEL, LINTEL + .3, -.1, .08, WALNUT, .02, skip="blr")
        for y0, y1, w, mat in ((LINTEL, LINTEL + .46, .2, WALNUT), (LINTEL + .14, LINTEL + .2, .23, BRASS), (LINTEL + .44, LINTEL + .6, .32, WALNUT), (LINTEL + .58, LINTEL + .66, .36, BRASS)):
            q.cbox(F, -4.5, 4.5, y0, y1, -.1, w, mat, .02, skip="b")

    floor = dict(pattern="grid", slab=[1.5, 1.5], joint=.012, bevel=.008, sink=.012, stones=["PawnRushCourts/Materials/PRC_CabinetFloor"], border="PawnRushCorridors/Materials/PR_Cor_NavyPaint", borderWidth=.4, grout="PawnRushCorridors/Materials/PR_Cor_NavyPaint", uv=1.)

    def layout(self, parts):
        out = W.Passage.layout(self, parts)
        for a, name in ((-1, "W"), (1, "E")):
            lo, hi = sorted((a * DOOR, a * 6.6))
            out["bodies"].append({"name": "Cabinet passage end " + name, "min": [lo, 0., END - .3], "max": [hi, 9., END + .2]})
        return out

    def lamps(self):
        out = []
        mid = (BOARD1 + END) / 2
        for a in (-1, 1):
            out.append({"at": [a * 4.9, 5.9, round(mid, 3)], "range": 7., "light": 1.2, "flame": 0., "color": [1., .88, .68]})
            out.append({"at": [a * 5.2, 3.9, NICHE.u], "range": 5., "light": 1., "flame": 0., "color": [1., .88, .7]})
            out.append(W.lantern_lamp(facing("s", END - .32), a * 5.18, 4.0, k=1.15, reach=8., light=1.2, color=(1., .84, .6)))
        return out


if __name__ == "__main__":
    W.make(Cabinet)
