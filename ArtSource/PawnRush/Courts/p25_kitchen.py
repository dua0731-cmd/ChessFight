# R1192: the passage into 2-5 the royal kitchen (passage.py): its brick and rubble, copper on oak shelves, an iron ring of
# candles, a coir mat to the servants' door.
#   python p25_kitchen.py
import math

import numpy as np

import c25_kitchen as kitchen
import palace_front as P
import passage as W
import rough as R
import upper_gate as U
from c25_kitchen import BRASS, BRICK, COPPER, FLAG, IRON, OAK, PLASTER, SOOT, STONE
from court_kit import Hole, facing
from passage import BOARD0, BOARD1, HEAD, HIGH, MIDDLE, NICHE, PLANE, SILL

MAT, NAVY, LINEN = "RK_K2_Wicker", U.NAVY, PLASTER
RING = (0., 5.75, 43.95, .95)           # the ring light: its middle, its radius


def pot(q, F, u, v, w, r, h, mat=COPPER, lid=False):
    """A copper pot on a shelf: two ears, or a lid with a knob."""
    p = F.at(u, v, w)
    q.lathe(p[0], p[2], [(r * .9, 0), (r, .04), (r, h - .03), (r * 1.08, h), (r * .94, h), (r * .9, h - .05)], mat, y=p[1], n=18)
    if lid:
        q.lathe(p[0], p[2], [(r * 1.04, h - .01), (r * .9, h + .06), (r * .3, h + .1), (.03, h + .11), (.05, h + .16), (.0, h + .19)], mat, y=p[1], n=18)
    else:
        q.lathe(p[0], p[2], [(r * .93, h - .06), (.0, h - .06)], SOOT, y=p[1], n=18)
    if not q.low:
        for a in (-1, 1):
            t = np.linspace(-math.pi / 2, math.pi / 2, 7)
            q.tube(F.at(u + a * (r + np.cos(t) * r * .28), np.full(7, v + h * .72), w + np.sin(t) * r * .3), .016, BRASS, n=5)


def pan(q, F, u, v, r, long):
    """A copper pan hung on the wall by its handle, its bottom to the room."""
    q.tube([F.at(u, v, .05), F.at(u, v - long, .06)], .018, IRON, n=5)
    q.stud(F, u, v, .0, .035, IRON)
    W.disc_plate(q, F, u, v - long - r, 0., r, .11, .02, COPPER, n=24)
    W.disc_plate(q, F, u, v - long - r, r * .72, r * .78, .118, .1, BRASS, n=20)


class Kitchen(W.Passage):
    id = "P25_Kitchen"
    place = "왕궁 주방으로 가는 통로"
    style = U.Style(wall=BRICK, trim=STONE, plinth=STONE, band=STONE, accent=STONE, gold=COPPER, wood=OAK, iron=IRON, ceiling=BRICK, cloth=LINEN, candle="BH_Wax", runner=(MAT, NAVY), field=PLASTER, ring=STONE, r=.05,
                    course=1.6, block=3., depth=.0, jitter=0., puff=0.)
    end = 45.34                         # the kitchen's own front wall stands z 45.3 .. 46.6
    half, band = 1.3, .2
    to = 46.75
    beneath = FLAG

    def runner(self):
        W.Passage.runner(self)
        for x in (-.55, .55):
            self.strip(x - .05, x + .05, NAVY, W.EDGE)
        self.fringe(self.to, MAT)

    def arms(self):
        """The kitchen's linen: white with two navy stripes, the ladle and the whisk in copper."""
        W.Passage.arms(self)
        F = facing("s", 35.98)
        for x in P.ARMS:
            h = Hole(x, 1.05, 1.1, 3.9)
            for a in (-1, 1):
                x0, x1 = sorted((x + a * .66, x + a * .78))
                top = [h.v0 + (3.9 - h.v0) + math.sqrt(max(0., 1.05 ** 2 - (k - x) ** 2)) - .03 for k in (x0, x1)]
                self.q.faces([[F.at(x0, 1.12, .106), F.at(x1, 1.12, .106), F.at(x1, top[1], .106), F.at(x0, top[0], .106)]], NAVY, out=F.w)

    def sign(self, F, u, v, k, w, mat, flat=False):
        """A ladle and a whisk crossed under a cook's hat."""
        q = self.q
        back = w if flat else w - .05
        w = w if flat else w + .05
        for a in (-1, 1):
            t = math.radians(38 * a)
            d, s = np.array([math.sin(t), math.cos(t)]), np.array([math.cos(t), -math.sin(t)])
            at = lambda y, x: tuple(d * y * k + s * x * k + (u, v - .1 * k))
            h = w + (.012 if a > 0 and not flat else .0)
            if a < 0:
                # the ladle: its bowl up
                W.plate(q, F, [at(-.46, -.035), at(-.46, .035), at(.2, .028), at(.2, -.028)], h, back, mat)
                bowl = [at(.32 + math.sin(b) * .13, math.cos(b) * .17) for b in np.linspace(0, 2 * math.pi, 15)[:-1]]
                W.plate(q, F, bowl, h, back, mat)
            else:
                # the whisk: a handle, five wires
                W.plate(q, F, [at(-.46, -.045), at(-.46, .045), at(-.08, .04), at(-.08, -.04)], h, back, mat)
                for r in (.17, .1, .03):
                    b = np.linspace(0, math.pi, 9)
                    out = [(-.08 + math.sin(x) ** .7 * .56 * (1 if r else 1), math.cos(x) * r) for x in b]
                    inn = [(y - .025 * math.sin(x), z * max(0., 1 - .026 / max(r, .03))) for (y, z), x in zip(out, b)]
                    for i in range(8):
                        W.plate(q, F, [at(*out[i]), at(*out[i + 1]), at(*inn[i + 1]), at(*inn[i])], h, back, mat)
        hat = [(-.17, .36), (.17, .36), (.18, .5), (.28, .55), (.28, .68), (.16, .74), (.06, .7), (-.06, .74), (-.18, .73), (-.29, .66), (-.27, .54), (-.18, .5)]
        W.plate(q, F, np.array(hat) * k + (u, v - .06 * k), w, back, mat)

    # ------------------------------------------------------------------------------------------------ the middle bay
    def dado(self, F, z0, z1, mat=None, cap=None, w=.02):
        """Rubble to the sill under a stone course."""
        q = self.q
        q.cbox(F, z0, z1, -.05, SILL - .12, -.3, w + .02, STONE, .03, skip="bdlr", puff=.2)
        q.cbox(F, z0, z1, SILL - .14, SILL, -.3, w + .1, STONE, .04, skip="blr", puff=.2)

    def niche(self, F, **k):
        W.Passage.niche(self, F, back=BRICK, inside=STONE, deep=.62, sill=.185)

    def content(self, F, u, v, deep):
        """Oak shelves of copper and stoneware."""
        q = self.q
        for y in (2.15, 3.2):
            q.cbox(F, u - NICHE.half + .01, u + NICHE.half - .01, y - .08, y, -deep, -.1, OAK, .02, skip="blr")
        big = 1 if F.w[0] < 0 else -1
        pot(q, F, u - .36 * big, v, -.34, .3, .46, lid=True)
        pot(q, F, u + .4 * big, v, -.32, .23, .34)
        for i, r in enumerate((.17, .2, .17)):
            pot(q, F, u + (i - 1) * .5, 2.15, -.32, r, .3 + .1 * (i == 1), lid=i == 1)
        for i in range(3):
            kitchen.plates(q, F.moved(w=-deep + .1), u + (i - 1) * .47, 3.2 + (.27 if i != 1 else .36) * .98, .27 if i != 1 else .36)

    # ------------------------------------------------------------------------------------------------ the last bay
    def pier(self, F, z, half=.42, out=.22, top=None):
        q = self.q
        R.quoins(q, F.moved(w=out - .1), z, 0., 4.95, STONE, wide=(half * 2.3, half * 1.8))
        q.cbox(F, z - half - .14, z + half + .14, 4.7, 5.05, -.1, out + .14, STONE, .06, skip="b", puff=.3)

    def wall(self, F):
        q, z0, z1 = self.q, BOARD1 + .3, self.end
        q.panel(F, BOARD1, z1, 0., HIGH, BRICK)
        self.dado(F, z0, z1, w=.05)
        for z, r in ((43.45, .3), (44.05, .36), (44.72, .27)):
            pan(q, F, z, 3.55, r, .42)
        q.cbox(F, 43.05, 45.1, 3.5, 3.62, -.02, .05, OAK, .02, skip="b")

    def head(self):
        self.arch(wall=BRICK, wide=.7, key=.1, gold=STONE, course=.62, front=.12)

    def ceiling(self):
        self.barrel([BOARD1 + .6, self.end - .24], 5, STONE, BRICK, None, rib=(.44, .22), purlin=(.02, .01), rosette=False)
        # a row of dressed stones before the kitchen's own lintel, whose picture is drawn far too large on three blocks
        q, F = self.q, facing("s", 45.49)
        x = np.array([-6.6, -5.1, -3.75, -2.35, -.62, .62, 2.35, 3.75, 5.1, 6.6])
        for i, (a, b) in enumerate(zip(x, x[1:])):
            key = i == 4
            q.cbox(F, a + .015, b - .015, 5.0, 6.08, 0., .19 + .06 * key, STONE, .05, skip="b", puff=.22, moss=0.)

    def door(self):
        """The ring light over the last bay."""
        q = self.q.part("Light_ring")
        x, y, z, r = RING
        a = np.linspace(0, 2 * math.pi, 25 if not q.low else 13)
        for dy, k in ((0., .045), (.16, .035)):
            q.tube(np.stack([x + np.cos(a) * r, np.full(len(a), y + dy), z + np.sin(a) * r], -1), k, IRON, n=5)
        for i in range(8):
            t = 2 * math.pi * i / 8
            px, pz = x + math.cos(t) * r, z + math.sin(t) * r
            q.lathe(px, pz, [(.03, .14), (.12, .2), (.13, .25), (.05, .25)], IRON, y=y, n=8)
            q.lathe(px, pz, [(.045, .24), (.045, .52), (.01, .54)], "BH_Wax", y=y, n=6)
            if i % 2 == 0:
                q.tube([(px, y + .16, pz), (x, y + 1.05, z)], .02, IRON, n=4)
        for i in (0, 2):
            t = 2 * math.pi * i / 8
            q.tube([(x + math.cos(t) * r, y, z + math.sin(t) * r), (x - math.cos(t) * r, y, z - math.sin(t) * r)], .03, IRON, n=4)
        q.tube([(x, y + 1.05, z), (x, HIGH, z)], .03, IRON, n=5)

    def sill(self):
        W.Passage.sill(self)
        # the doorstep on both sides of the mat: worn slabs over the door's own one, which lies in one plane with the floor behind it
        up = facing("up", 0.)
        for x0, x1 in ((self.half + .01, 2.75), (2.75, 4.4), (4.4, 5.9)):
            for a, b in ((-x1, -x0), (x0, x1)):
                self.q.cbox(up, a + .008, b - .008, 45.47, 46.6, -.05, .02, STONE, .012, skip="b", puff=0.)
        self.q.panel(facing("up", -.07), -38.4, 17.5, 45.75, 47.6, FLAG, cut=8.)          # (the kitchen's floor stops a hand short of its own front wall)

    floor = dict(pattern="grid", slab=[3., 3.], joint=.01, bevel=.006, sink=.01, stones=["RoyalKitchen/Materials/" + FLAG], border="RoyalKitchen/Materials/" + STONE, borderWidth=.6, grout="RoyalKitchen/Materials/" + SOOT, uv=1., end=45.5)
    slots = [{"slot": s, "file": "RoyalKitchen/Materials/" + s} for s in (STONE, BRICK, OAK, IRON, "RK_Gold", BRASS, COPPER, SOOT, PLASTER, "RK_Glaze", FLAG)] + [{"slot": MAT, "file": "RoyalKitchen/Materials/" + MAT, "tile": [1., 2.]}]

    def lamps(self):
        x, y, z, r = RING
        out = [{"at": [x, y + .4, z], "range": 11., "light": 2.2, "flame": 0., "color": [1., .8, .55]}]
        for i in range(8):
            t = 2 * math.pi * i / 8
            out.append({"at": [round(x + math.cos(t) * r, 3), round(y + .62, 3), round(z + math.sin(t) * r, 3)], "range": 0., "light": 0., "flame": .2})
        for a in (-1, 1):
            out.append({"at": [a * 5.5, 3.4, NICHE.u], "range": 5., "light": 1., "flame": 0., "color": [1., .82, .58]})
        return out


if __name__ == "__main__":
    W.make(Kitchen)
