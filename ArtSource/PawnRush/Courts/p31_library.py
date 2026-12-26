# R1192: the passage into 3-1 the royal library (passage.py): varnished walnut with a brass rail on a white marble foot, cases
# of leather backs, chessmen in black ovals; the wall over its entry, up to the reading room's own height.
#   python p31_library.py
import math

import numpy as np

import passage as W
import upper_gate as U
from court_kit import Hole, facing
from passage import BOARD1, HIGH, NICHE, PLANE, SILL

WALNUT, DARK, BRASS, MARBLE, CREAM, LEATHER, INK, PAGE = "RL_VarnishedWalnut", "RL_Walnut", "RL_Brass", "RL_Marble", "RL_CreamStone", "RL_RedLeather", "RL_InkGlass", "RL_Parchment"
BACKS = [LEATHER, "RL_LeatherSlate", "RL_LeatherTan", "RL_LeatherBrown", LEATHER, "PR_Cor_BookBlue", "PR_Cor_BookGreen", "RL_LeatherDark"]
DEEP = .46
CASES = ((42.98, 44.98), (45.72, 47.72))
LOW, TALL = 1.2, 4.9                    # a case's foot and top
SHOWN = {1: ("knight", "queen"), -1: ("rook", "bishop")}


class Library(W.Passage):
    id = "P31_Library"
    place = "왕실 서재로 가는 통로"
    style = U.Style(wall=WALNUT, trim=WALNUT, plinth=WALNUT, band=BRASS, accent=DARK, gold=BRASS, wood=WALNUT, iron=BRASS, ceiling=DARK, cloth=LEATHER, candle="BH_Wax", runner=("PRC_BookCloth", W.THREAD), field=DARK, ring=MARBLE, r=.03)
    end = 48.
    half, band = 1.6, .12
    to = 50.8
    under = 0.

    def runner(self):
        W.Passage.runner(self)
        for a in (-1, 1):
            self.strip(*sorted((a * (self.half - .22), a * (self.half - .26))), W.THREAD, W.EDGE)
        self.fringe(self.to, W.THREAD)

    def sign(self, F, u, v, k, w, mat, flat=False):
        """An open book."""
        q = self.q
        back = w if flat else w - .05
        w = w if flat else w + .05
        t = np.linspace(0, 1, 7)
        bend = .075 * np.sin(t * math.pi * .75)                       # a page's rise from the back to its edge
        for a in (-1, 1):
            x = a * (.02 + .54 * t)
            rows = [(-.34, -.30), (-.22, -.18), (-.10, -.06), (.02, .06), (.14, .18), (.26, .30)]
            for lo, hi in rows[1:-1]:
                W.plate(q, F, np.vstack([np.stack([x * .8 + a * .05, bend + lo], -1), np.stack([x * .8 + a * .05, bend + hi], -1)[::-1]]) * k + (u, v), w, back, mat)
            for lo, hi in (rows[0], rows[-1]):
                W.plate(q, F, np.vstack([np.stack([x, bend + lo], -1), np.stack([x, bend + hi], -1)[::-1]]) * k + (u, v), w, back, mat)
            for x0, x1 in ((.0, .035), (.52, .56)):
                b = bend[0 if x0 < .1 else -1]
                W.plate(q, F, np.array([(a * x0, b - .34), (a * x1, b - .34), (a * x1, b + .3), (a * x0, b + .3)]) * k + (u, v), w, back, mat)

    def arms(self):
        """Bound in the library's red leather, tooled in gold."""
        W.Passage.arms(self)
        q = self.q
        if q.low:
            return
        F = facing("s", 35.98).moved(w=.11)
        for x in W.P.ARMS:
            for v, k in ((1.62, .17), (4.32, .17)):
                W.plate(q, F, np.array([(0, -k), (k * .7, 0), (0, k), (-k * .7, 0)]) + (x, v), .012, 0., self.badge)
            for v in (1.62, 1.78):
                for a in (-1, 1):
                    q.cbox(F, *sorted((x + a * .2, x + a * .72)), v - .012, v + .012, 0., .012, self.badge, 0., skip="b")

    # ------------------------------------------------------------------------------------------------ the wainscot
    def dado(self, F, z0, z1, mat=None, cap=None, w=.02):
        """Walnut panels between a white foot and a brass rail."""
        W.Passage.dado(self, F, z0, z1, w=w)
        q = self.q
        q.cbox(F, z0, z1, -.05, .3, w - .1, w + .1, MARBLE, .03, skip="bdlr")

    def oval(self, F, u, v, k, name, w=.0, flip=False):
        """A chessman in a black oval, as over the library's arches."""
        q = self.q
        G = F.moved(u, v, w)
        W.plate(q, G, W.oval(.42 * k, .54 * k, 20 if not q.low else 12), .07, 0., MARBLE, chamfer=.02)
        W.plate(q, G, W.oval(.36 * k, .48 * k, 20 if not q.low else 12), .085, .06, INK)
        W.man(q, G, name, 0., -.02 * k, .62 * k, .12, .08, MARBLE, chamfer=.01, flip=flip)

    # ------------------------------------------------------------------------------------------------ the niches
    def niche(self, F, **k):
        W.Passage.niche(self, F, back=DARK, inside=MARBLE, deep=DEEP)
        self.oval(F, NICHE.u, 4.95, .62, "pawn", w=.15)

    def content(self, F, u, v, deep):
        q = self.q
        G = F.moved(w=-deep)
        if F.w[0] < 0:
            # a white knight on the great books of the game
            y = SILL
            for i, (half, high, mat) in enumerate(((.62, .2, LEATHER), (.55, .17, "PR_Cor_BookBlue"), (.5, .19, "RL_LeatherTan"))):
                turn = (.02, -.03, .025)[i]
                q.cbox(G, u - half + turn, u + half + turn, y, y + .035, .03, .5, mat, .012, skip="b")
                q.cbox(G, u - half + turn + .03, u + half + turn - .03, y + .035, y + high - .035, .05, .47, PAGE, .01, skip="btd")
                q.cbox(G, u - half + turn, u + half + turn, y + high - .035, y + high, .03, .5, mat, .012, skip="b")
                q.cbox(G, u - half + turn, u - half + turn + .05, y, y + high, .03, .505, mat, .012, skip="b")
                for x in (.25, -.25):
                    q.cbox(G, u + x * half * 2 - .02, u + x * half * 2 + .02, y + .02, y + .034, .49, .503, BRASS, 0., skip="b")
                y += high
            p = G.at(u, y, .27)
            q.lathe(p[0], p[2], [(.36, 0), (.36, .07), (.3, .1), (.31, .15), (.24, .2), (.0, .2)], MARBLE, y=p[1], n=20)
            W.man(q, G, "knight", u, y + .2 + .86, 1.72, .38, .15, MARBLE, chamfer=.045)
            e = G.at(u - .1, y + .2 + 1.32, .385)
            q.ball(*e, .045, INK, n=8)
        else:
            # the great book, open on its stand
            p = G.at(u, SILL, .27)
            q.lathe(p[0], p[2], [(.3, 0), (.3, .06), (.12, .12), (.07, .2), (.055, .5), (.1, .56), (.055, .62), (.05, 1.02), (.12, 1.1), (.0, 1.1)], BRASS, y=p[1], n=12)
            tilt = math.radians(58)
            H = W.Frame(G.at(u, SILL + 1.28, .27), G.u, G.v * math.sin(tilt) - G.w * math.cos(tilt), G.v * math.cos(tilt) + G.w * math.sin(tilt))
            q.cbox(H, -.72, .72, -.42, .42, -.05, .0, WALNUT, .02, skip="")
            q.cbox(H, -.72, .72, -.47, -.41, -.05, .09, BRASS, .015, skip="")
            q.cbox(H, -.68, .68, -.39, .4, .0, .025, LEATHER, .01, skip="b")
            t = np.linspace(0, 1, 7 if not q.low else 4)
            rise = .03 + .085 * np.sin(np.clip(t * 1.25 + .12, 0, 1) * math.pi) ** .8
            for a in (-1, 1):
                x = a * t * .64
                q.grid(np.stack([H.at(x, -.36, rise), H.at(x, .37, rise)]), PAGE, out=H.w)
                for y0, s in ((-.36, -1), (.37, 1)):
                    q.grid(np.stack([H.at(x, y0, np.full(len(x), .02)), H.at(x, y0, rise)]), PAGE, out=H.v * s)
                for i in range(9 if not q.low else 0):
                    y0 = .26 - i * .063
                    s = slice(1, 6)
                    q.grid(np.stack([H.at(x[s], y0, rise[s] + .003), H.at(x[s], y0 + .02, rise[s] + .003)]), INK, out=H.w)
            q.cbox(H, -.03, .03, -.62, .37, .035, .045, LEATHER, 0., skip="b")

    # ------------------------------------------------------------------------------------------------ the last bay
    def pier(self, F, z, half=.42, out=.22, top=None):
        q = self.q
        U.pilaster(q, F, z, .28, top or HIGH - .02, half, out, WALNUT, BRASS)
        q.cbox(F, z - half * 1.25 - .03, z + half * 1.25 + .03, -.05, .3, 0., out + half * .25 + .03, MARBLE, .03, skip="bd")

    def wall(self, F):
        q, z0, z1 = self.q, BOARD1 + .3, self.end
        side = 1 if F.w[0] < 0 else -1
        self.dado(F, z0, z1, w=.05)
        G = F.moved(w=.03)
        edges = [z0] + [e for c in CASES for e in c] + [z1]
        for i in range(0, len(edges), 2):                               # the wall between the cases
            q.cbox(G, edges[i], edges[i + 1], SILL - .04, TALL + .06, -.44, 0., WALNUT, .02, skip="bdt")
        for i, (a, b) in enumerate(CASES):
            q.panel(G, a, b, SILL - .02, TALL + .02, DARK, w=-.42)
            q.panel(W.facing("up", SILL + .03), *sorted((side * (PLANE - .03), side * (PLANE + .4))), a, b, WALNUT)
            q.panel(W.facing("down", TALL + .01), *sorted((side * (PLANE - .03), side * (PLANE + .41))), a, b, WALNUT)       # (from below one looks in over the books)
            q.cbox(G, a - .02, b + .02, SILL - .02, LOW, -.42, .03, WALNUT, .02, skip="b")
            step = (TALL - LOW) / 6
            for n in range(6):
                v = LOW + step * n
                if n:
                    q.cbox(G, a, b, v - .045, v, -.42, -.02, WALNUT, .012, skip="blr")
                W.books(q, G, a, b, v, step - .06, -.36, -.05, BACKS, BRASS, seed=3000 + 1000 * side + 100 * i + n)
            for u0, u1, v0, v1 in ((a - .02, a + .03, LOW, TALL), (b - .03, b + .02, LOW, TALL), (a, b, TALL - .02, TALL + .05)):
                q.cbox(G, u0, u1, v0, v1, -.02, .035, BRASS, .012, skip="b")
            W.picture_light(q, G.moved(w=.1), (a + b) / 2, 4.98, .52, BRASS)
        mid = (CASES[0][1] + CASES[1][0]) / 2
        U.pilaster(q, F, mid, 0., 5.42, .27, .16, WALNUT, BRASS)
        q.cbox(F, mid - .31, mid + .31, -.05, .3, 0., .24, MARBLE, .03, skip="bd")
        # the shelf over them, and the chessmen on the wall over that
        q.panel(F, z0, z1, TALL, HIGH, WALNUT, w=.03, cut=3.)
        q.cbox(F, z0, z1, 5.36, 5.5, -.05, .16, WALNUT, .03, skip="blr")
        q.cbox(F, z0, z1, 5.5, 5.62, -.05, .24, WALNUT, .035, skip="blr")
        q.cbox(F, z0, z1, 5.44, 5.52, -.05, .19, BRASS, .015, skip="blr")
        for i, (a, b) in enumerate(CASES):
            W.panel(q, F.moved(w=.03), a + .06, b - .06, 5.82, 7.0, DARK, BRASS, w=.004, notch=.16, r=.025)
            self.oval(F, (a + b) / 2, 6.41, 1., SHOWN[side][i], w=.03, flip=side > 0)

    def head(self):
        """The library's white arch, the chessmen in its stones."""
        q, h = self.q, self.ARCH
        self.arch(wall=WALNUT, ring_mat=MARBLE, gold=BRASS, wide=.62, course=.74, front=.14, key=.2)
        F = facing("s", BOARD1 - .36)
        line = h.grown(.3).curve(41)
        step = np.concatenate([[0], np.cumsum(np.hypot(*np.diff(line, axis=0).T))])
        for i, name in enumerate(("pawn", "rook", "knight", "bishop", "", "bishop", "knight", "rook", "pawn")):
            if not name:
                continue
            s = step[-1] * (i + .5) / 9
            p = np.array([np.interp(s, step, line[:, 0]), np.interp(s, step, line[:, 1])])
            d = np.array([np.interp(s + .1, step, line[:, 0]), np.interp(s + .1, step, line[:, 1])]) - p
            G = W.turned(F, *p, math.atan2(d[1], d[0]) - (math.pi if d[0] < 0 else 0))
            self.oval(G, 0., 0., .52, name, w=.11, flip=i > 4)

    def ceiling(self):
        self.coffers(BOARD1, self.end, 5, 2, WALNUT, DARK, BRASS)

    # ------------------------------------------------------------------------------------------------ the reading room's end wall
    def door(self):
        """The room's cream wall over the entry, a white knight's oval in it; a walnut frame round the way in."""
        q = self.q
        F = facing("n", self.end + .05)
        q.panel(F, -6.05, 6.05, HIGH - .1, 28.6, CREAM, cut=4.)
        q.cbox(F, -6.0, 6.0, 7.1, 8.1, -.1, .22, WALNUT, .04, skip="lr")
        q.cbox(F, -6.0, 6.0, 7.32, 7.42, -.1, .26, BRASS, .015, skip="blr")
        q.cbox(F, -6.0, 6.0, 8.06, 8.26, -.1, .36, WALNUT, .05, skip="blr")
        q.cbox(F, -6.0, 6.0, 8.24, 8.32, -.1, .4, BRASS, .015, skip="blr")
        for a in (-1, 1):
            q.cbox(F, *sorted((a * 5.62, a * 6.02)), 0., 7.14, -.1, .2, WALNUT, .03, skip="d")          # (one walks toward its back)
            q.cbox(F, *sorted((a * 5.58, a * 6.02)), -.05, .3, -.12, .26, MARBLE, .03, skip="d")
            W.panel(q, F, *sorted((a * 2.6, a * 5.6)), 8.9, 13.1, "", BRASS, w=.02, notch=.3, r=.04)
            self.oval(F, a * 4.1, 11., 1.9, "rook" if a < 0 else "bishop")
        self.oval(F, 0., 11.2, 3.4, "king")
        self.q.panel(facing("down", HIGH - .02), -6.02, 6.02, self.end - .1, self.end + .28, WALNUT)

    floor = dict(pattern="grid", slab=[2., 2.], joint=.012, bevel=.008, sink=.012, stones=["RoyalLibrary/Materials/RL_Marble"], border="RoyalLibrary/Materials/RL_VarnishedWalnut", borderWidth=.4, grout="RoyalLibrary/Materials/RL_Walnut", uv=1.)
    slots = [{"slot": s, "file": "RoyalLibrary/Materials/" + s} for s in (WALNUT, DARK, BRASS, MARBLE, CREAM, LEATHER, INK, PAGE, "RL_LeatherSlate", "RL_LeatherTan", "RL_LeatherBrown", "RL_LeatherDark")]

    def lamps(self):
        out = []
        for a in (-1, 1):
            for z in [sum(c) / 2 for c in CASES]:
                out.append({"at": [a * (PLANE - .75), 4.75, round(z, 3)], "range": 7., "light": .9, "flame": 0., "color": [1., .86, .64]})
            out.append({"at": [a * 5.2, 3.9, NICHE.u], "range": 5., "light": .8, "flame": 0., "color": [1., .88, .7]})
        return out


if __name__ == "__main__":
    W.make(Library)
