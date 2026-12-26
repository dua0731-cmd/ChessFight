# R1192: the passage into the war room (passage.py): its pale stone and its teal beams shod with brass, the campaign's map and
# the king's shield in the niches, the rook's banners; and the wall round its entry, up to its own high beams.
#   python p3w_warroom.py
import math

import numpy as np

import passage as W
import upper_gate as U
from court_kit import facing
from passage import BOARD1, END, HIGH, NICHE, PLANE, SILL

STONE, TEAL, CLOTH, BANNER, MAP = "PRC_WarStone", "PRC_WarTeal", "PRC_WarCloth", "PRC_RookBanner", "PRC_CampaignMap"
BRASS, IRON, WOOD, PANE, STEEL = "PR_Cor_Brass", "PR_Cor_IronDark", "PR_Cor_Walnut", "PR_Cor_GlassWarm", "PRC_WindowSilver"
DEEP = .42
SIDE, TOP = 14.72, 12.22                # the war room's side walls and the foot of the stones over its entry
FLAG = [(0., 1.), (0., .17), (.5, .0), (1., .17), (1., 1.)]     # the banner's cloth in its picture
ROOK = [(-.30, -.5), (.30, -.5), (.30, -.4), (.22, -.36), (.16, .12), (.25, .2), (.25, .46), (.14, .46), (.14, .34), (.055, .34), (.055, .46),
        (-.055, .46), (-.055, .34), (-.14, .34), (-.14, .46), (-.25, .46), (-.25, .2), (-.16, .12), (-.22, -.36), (-.30, -.4)]


def sword(k, turn):
    """A sword's outline, its middle at the origin, turned from upright."""
    p = np.array([(-.035, -.44), (.035, -.44), (.035, -.34), (.13, -.34), (.13, -.28), (.045, -.28), (.045, .44), (.0, .54), (-.045, .44), (-.045, -.28), (-.13, -.28), (-.13, -.34), (-.035, -.34)]) * k
    c, s = math.cos(turn), math.sin(turn)
    return np.stack([p[:, 0] * c + p[:, 1] * s, -p[:, 0] * s + p[:, 1] * c], -1)


class WarRoom(W.Passage):
    id = "P3W_WarRoom"
    place = "작전 회의실로 가는 통로"
    style = U.Style(wall=STONE, trim=STONE, plinth=STONE, band=TEAL, accent=STONE, gold=BRASS, wood=TEAL, iron=IRON, ceiling=STONE, cloth=CLOTH, candle="BH_Wax", runner=(CLOTH, W.THREAD), field=TEAL,
                    ring=STONE, course=.86, block=1.8, depth=.03, r=.03, jitter=.005, puff=.12)
    half, band = 1.5, .12
    to = 50.5                           # to the compass in the war room's floor

    def runner(self):
        W.Passage.runner(self)
        for a in (-1, 1):
            self.strip(*sorted((a * (self.half - .22), a * (self.half - .25))), W.THREAD, W.EDGE)
        self.fringe(self.to, W.THREAD)

    def sign(self, F, u, v, k, w, mat, flat=False):
        """The king's rook over two crossed swords."""
        q = self.q
        back = w if flat else w - .05
        w = w if flat else w + .05
        for a in (-1, 1):
            W.plate(q, F, sword(k * 1.12, a * math.radians(48)) + (u, v), w - (0. if flat else .02), back, mat)
        W.plate(q, F, np.array(ROOK) * k * .82 + (u, v + .02 * k), w, back, mat, chamfer=0. if flat else .012)

    # ------------------------------------------------------------------------------------------------ the niches
    def niche(self, F, **k):
        W.Passage.niche(self, F, back=TEAL, inside=STONE, deep=DEEP)

    def content(self, F, u, v, deep):
        q = self.q
        G = F.moved(w=-deep)
        if F.w[0] < 0:
            # two halberds behind the king's shield
            for a in (-1, 1):
                lo, hi = np.array([u + a * .62, 1.3]), np.array([u - a * .52, 4.05])
                q.tube([G.at(*lo, .1), G.at(*hi, .1)], .028, WOOD, n=6)
                d = (hi - lo) / np.hypot(*(hi - lo))
                s = np.array([d[1], -d[0]]) * -a
                head = np.array([hi - d * .34 + s * .02, hi - d * .36 + s * .2, hi - d * .2 + s * .26, hi - d * .03 + s * .2, hi - d * .06 + s * .03, hi + d * .3, hi - d * .06 - s * .05, hi - d * .3 - s * .16, hi - d * .34 - s * .03])
                W.plate(q, G, head, .15, .09, STEEL, chamfer=.012)
            half = [(0., .62), (.32, .66), (.60, .56), (.60, .1), (.5, -.3), (.28, -.62), (0., -.82)]
            line = np.array(half + [(-x, y) for x, y in half[-2:0:-1]])
            W.plate(q, G, line + (u, 2.75), .24, .1, BRASS, chamfer=.03)
            W.plate(q, G, line * .86 + (u, 2.75), .27, .2, CLOTH, chamfer=.02)
            W.plate(q, G, np.array(ROOK) * .8 + (u, 2.78), .31, .26, BRASS, chamfer=.015)
        else:
            # the campaign: its map in a frame, its pieces on the shelf under it
            w0, h0, mid = 1.24, .86, 3.05
            W.picture(q, G, [(0., 0.), (1., 0.), (1., 1.), (0., 1.)], MAP, .07, (w0, h0), (u, mid + h0 / 2))
            for a in (-1, 1):
                q.cbox(G, *sorted((u + a * (w0 / 2 - .02), u + a * (w0 / 2 + .09))), mid - h0 / 2 - .09, mid + h0 / 2 + .09, 0., .12, WOOD, .02, skip="b")
                q.cbox(G, u - w0 / 2 - .09, u + w0 / 2 + .09, *sorted((mid + a * (h0 / 2 - .02), mid + a * (h0 / 2 + .09))), 0., .12, WOOD, .02, skip="blr")
                for b in (-1, 1):
                    q.cbox(G, *sorted((u + a * (w0 / 2 - .04), u + a * (w0 / 2 + .11))), *sorted((mid + b * (h0 / 2 - .04), mid + b * (h0 / 2 + .11))), 0., .14, BRASS, .015, skip="b")
            q.cbox(G, u - NICHE.half + .01, u + NICHE.half - .01, 1.9, 1.97, 0., .34, WOOD, .02, skip="blr")
            for x, mat, k in ((-.52, BRASS, 1.), (-.2, CLOTH, .8), (.1, CLOTH, .8), (.45, BRASS, 1.)):
                self.token(G.at(u + x, 1.97, .18), .3 * k, mat, k == 1.)
            for x, y, r in ((-.42, .1, .1), (-.12, .1, .1), (-.27, .27, .1), (.3, .12, .12)):        # rolled orders on the sill
                q.tube([G.at(u + x, SILL + y, .02), G.at(u + x, SILL + y, .4)], r, "PRC_CabinetPaper", n=9)
                W.disc_plate(q, G, u + x, SILL + y, 0., r * 1.05, .41, .385, WOOD, n=9)

    def token(self, p, h, mat, rook):
        """A piece on the campaign's map, h high."""
        q = self.q
        line = [(.3, 0), (.3, .08), (.22, .12), (.15, .2), (.13, .55), (.2, .62), (.2, .7)] if rook else [(.27, 0), (.27, .08), (.2, .12), (.1, .3), (.09, .5), (.17, .54), (.09, .58)]
        q.lathe(p[0], p[2], [(r * h, y * h) for r, y in line] + ([(.24 * h, .74 * h), (.24 * h, 1. * h), (.16 * h, 1. * h), (.16 * h, .9 * h), (0., .9 * h)] if rook else []), mat, y=p[1], n=12)
        if not rook:
            q.ball(p[0], p[1] + .76 * h, p[2], .19 * h, mat, n=10)

    # ------------------------------------------------------------------------------------------------ the last bay
    def pier(self, F, z, half=.42, out=.22, top=None):
        q = self.q
        U.pilaster(q, F, z, 0., 6.44, half, out, STONE, BRASS)
        q.cbox(F, z - half - .02, z + half + .02, SILL - .12, SILL + .02, -.1, out + .03, TEAL, .02, skip="b")

    def wall(self, F):
        q, z0, z1 = self.q, BOARD1 + .3, END
        self.up.wall(F, BOARD1, z1, SILL - .05, HIGH, mat=STONE, pad=.05)
        self.dado(F, z0, z1, w=.05)
        for v, high in ((5.7, .12), (3.9, .0)):
            if high:
                q.cbox(F, z0, z1, v, v + high, -.05, .1, TEAL, .02, skip="blr")
        mid = (z0 + z1) / 2 + .02
        W.rod(q, F, mid, 5.36, .17, .74, BRASS)
        W.picture(q, F, FLAG, BANNER, .17, (1.24, 2.7), (mid, 5.34))
        for z in (mid - 1.12, mid + 1.12):
            W.lantern(q, F.moved(w=.03), z, 3.6, IRON, PANE, k=.95)

    def head(self):
        self.beam(BOARD1, 6.42, mat=TEAL, gold=BRASS)
        q = self.q
        for a in (-1, 1):
            q.box(*sorted((a * 5.2, a * 5.42)), 6.38, HIGH, BOARD1 - .39, BOARD1 + .39, BRASS, .02, skip="t")
        self.sign(facing("s", BOARD1 - .36), 0., 6.93, .62, .02, BRASS)

    def ceiling(self):
        """Pale boards on teal beams with brass shoes and rivets, as the war room's."""
        q = self.q
        q.panel(facing("down", HIGH), -6.1, 6.1, BOARD1, END, STONE, cut=2.)
        q.box(-6.02, 6.02, HIGH - .05, HIGH + .12, END - .08, END + .06, TEAL, .015, skip="tlr")          # its last edge, up against the stones over the door
        for z in (44.0, 45.3):
            q.box(-6.05, 6.05, HIGH - .46, HIGH + .02, z - .17, z + .17, TEAL, .03, skip="tlr")
            for x in (-5.7, -2., 2., 5.7):
                q.box(x - .12, x + .12, HIGH - .49, HIGH, z - .2, z + .2, BRASS, .015, skip="t")
            if not q.low:
                for i in range(12):
                    q.stud(facing("s", z - .17), -5.5 + i, HIGH - .23, 0., .03, BRASS)
        for x in (-4., 0., 4.):
            q.box(x - .11, x + .11, HIGH - .2, HIGH + .02, BOARD1 + .3, END, TEAL, .025, skip="tfb")

    # ------------------------------------------------------------------------------------------------ the war room's own end wall
    def door(self):
        q = self.q
        F = facing("n", END + .04)
        for a in (-1, 1):
            u0, u1 = sorted((a * 5.98, a * (SIDE + .1)))
            self.up.wall(F, u0, u1, .5, TOP + .05, mat=STONE)
            q.cbox(F, u0, u1, 0., .55, -.1, .12, STONE, .04, skip="bd")
            U.pilaster(q, F, a * 6.62, 0., 7.55, .52, .3, STONE, BRASS)
            q.cbox(F, a * 6.62 - .55, a * 6.62 + .55, SILL - .12, SILL + .02, -.1, .34, TEAL, .02, skip="b")
            W.lantern(q, F.moved(w=.3), a * 6.62, 4.2, IRON, PANE, k=1.15)
            # the rook's great banner, a halberd to either side
            c = a * 10.7
            W.rod(q, F, c, 9.0, .3, 1.35, BRASS, r=.045)
            W.picture(q, F, FLAG, BANNER, .3, (2.3, 4.9), (c, 8.96))
        self.up.wall(F, -6.0, 6.0, HIGH + .02, TOP + .05, mat=STONE)
        # its lintel, and the king's rook over it
        q.cbox(F, -7.4, 7.4, 7.5, 8.05, -.1, .4, STONE, .04, skip="b")
        q.cbox(F, -7.4, 7.4, 7.68, 7.86, -.1, .43, TEAL, .02, skip="b")
        q.cbox(F, -7.55, 7.55, 8.03, 8.2, -.1, .52, STONE, .04, skip="b")
        W.disc_plate(q, F, 0., 10.1, 1.42, 1.62, .2, 0., BRASS, n=40)
        W.disc_plate(q, F, 0., 10.1, 0., 1.44, .14, 0., CLOTH, n=40)
        self.sign(F, 0., 10.1, 1.9, .16, BRASS)
        line = [(0, 0), (.1, .04), (.16, .14), (.16, .22), (.08, .28), (0, .3)]
        for a in (-1, 1):
            q.mould([(max(a * 7.2, a * SIDE), END + .04), (min(a * 7.2, a * SIDE), END + .04)], line, STONE, y=3.9, side=1)
        q.mould([(SIDE, END + .04), (-SIDE, END + .04)], line, STONE, y=11.78, side=1)

    floor = dict(pattern="grid", slab=[1.5, 1.5], joint=.014, bevel=.008, sink=.012, stones=["PawnRushCourts/Materials/PRC_WarFloor"], border="PawnRushCourts/Materials/PRC_WarStone", borderWidth=.5,
                 grout="PawnRushCourts/Materials/PRC_WarTeal", uv=1.)

    def lamps(self):
        out = []
        mid = (BOARD1 + .3 + END) / 2 + .02
        for a in (-1, 1):
            F = facing("w" if a > 0 else "e", a * PLANE).moved(w=.03)
            for i, z in enumerate((mid - 1.12, mid + 1.12)):
                out.append(W.lantern_lamp(F, z, 3.6, k=.95, reach=9., light=1.5, color=(1., .80, .55)))
            out.append({"at": [a * 5.3, 3.6, NICHE.u], "range": 5., "light": .9, "flame": 0., "color": [1., .86, .66]})
            out.append(W.lantern_lamp(facing("n", END + .34), a * 6.62, 4.2, k=1.15, reach=9., light=1.5, color=(1., .78, .52)))
        out.append({"at": [0., 8.75, END + 1.5], "range": 6.5, "light": 1.3, "flame": 0., "color": [1., .84, .62]})      # the crest over the entry
        for z in (NICHE.u + .6, END - .3, END + 3.):       # the hall's cool daylight comes in as far as the arch: teal is black by lantern light alone
            out.append({"at": [0., 5.6, z], "range": 9., "light": 1.7, "flame": 0., "color": [.66, .82, 1.]})
        return out


if __name__ == "__main__":
    W.make(WarRoom)
