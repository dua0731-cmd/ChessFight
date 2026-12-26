# R1192: the passage into 2-4 the grand banquet hall (passage.py): the hall's walnut wainscot, cream panels in gold and
# coffers, the king's plate in the niches, his green runner over the landing and down the grand stair.
#   python p24_banquet.py
import numpy as np

import borrow
import c24_banquet as hall
import passage as W
import upper_gate as U
from c24_banquet import CHINA, DARK, GOLD, LIGHT, MARBLE, STONE, WAX, WOOD
from court_kit import facing
from passage import BOARD1, HIGH, MIDDLE, NICHE, PLANE, RUNNER, SILL

STAIR = (48., 16, .4375, .15)           # GrandBanquetHallBuilder.Entrance: from the landing's edge down, steps, tread, riser


class Banquet(W.Passage):
    id = "P24_Banquet"
    place = "대연회장으로 가는 통로"
    style = U.Style(wall=STONE, trim=WOOD, plinth=WOOD, band=GOLD, accent=WOOD, gold=GOLD, wood=WOOD, iron=GOLD, ceiling=MARBLE, cloth="BH_Runner", candle=WAX,
                    runner=("BH_Runner", W.THREAD), field=MARBLE, ring=MARBLE, navy="BH_Runner", r=.03)
    end = 45.12                         # the hall's own doorway stands z 45 .. 46.6
    to = STAIR[0] - .01

    def runner(self):
        W.Passage.runner(self)
        q, (z, n, tread, riser) = self.q, STAIR
        field, edge = self.s.runner
        up = 0.
        for x0, x1, mat, y in ((-self.half, self.half, field, RUNNER), (-self.half, -self.half + self.band, edge, W.EDGE), (self.half - self.band, self.half, edge, W.EDGE)):
            for i in range(n + 1):
                a, h = z + tread * i, -riser * i
                w = y - .002
                q.panel(facing("n", a), x0, x1, h - riser + y if i < n else h - .001, h + y, mat, w=w) if i < n else None
                b = a + tread + (0. if i < n else .25)
                if i < n:
                    q.panel(facing("up", h - riser), x0, x1, a + w, b + w, mat, w=y)
                else:
                    q.panel(facing("up", h), x0, x1, a + w, b, mat, w=y)
        self.fringe(z + tread * (n + 1) + .25, edge, y=-riser * n + RUNNER)

    def fringe(self, z, mat, x0=None, x1=None, y=RUNNER, long=.16):
        q = self.q
        x0, x1 = -self.half if x0 is None else x0, self.half if x1 is None else x1
        n = int(round((x1 - x0) / (.07 if not q.low else .28)))
        w = (x1 - x0) / n * .62
        P_ = [[(a, y, z - .01), (a + w, y, z - .01), (a + w * .8, y - .009, z + long), (a + w * .2, y - .009, z + long)] for a in x0 + (x1 - x0) * np.arange(n) / n]
        q.faces(P_, mat, out=(0, 1, 0))

    def niche(self, F, **k):
        W.Passage.niche(self, F, ring_mat=MARBLE, back=WOOD, inside=WOOD)

    def content(self, F, u, v, deep):
        """The king's plate: a shelf of it over the sill, on which his candelabrum stands (pieces)."""
        q = self.q
        shelf = 3.32
        q.cbox(F, u - NICHE.half + .01, u + NICHE.half - .01, shelf - .07, shelf, -deep, -.12, WOOD, .015, skip="blr")
        q.cbox(F, u - NICHE.half + .01, u + NICHE.half - .01, shelf - .1, shelf - .055, -.14, -.1, GOLD, .012, skip="blr")
        for x, r in ((u - .48, .27), (u, .36), (u + .48, .27)):
            hall.dish(q, F, x, shelf + r * .98, -deep + .06, r)

    def sign(self, F, u, v, k, w, mat, flat=False):
        """The king's goblet."""
        q = self.q
        v -= .17 * k                    # (the crown over it counts in)
        t = 0. if flat else .05
        half = [(.0, .5), (.30, .5), (.29, .3), (.22, .12), (.09, .02), (.05, -.06), (.09, -.12), (.05, -.18), (.05, -.32), (.14, -.4), (.24, -.44), (.24, -.5), (.0, -.5)]
        line = [(x, y) for x, y in half[1:-1]] + [(-x, y) for x, y in half[1:-1]][::-1]
        W.plate(q, F, np.array(line) * k + (u, v), w + t, w if flat else w - .05, mat, chamfer=.0 if flat else .02)
        # its rim and a crown over it
        W.plate(q, F, np.array([(-.33, .53), (.33, .53), (.33, .58), (-.33, .58)]) * k + (u, v), w + t, w if flat else w - .05, mat)
        crown = [(-.2, .62), (.2, .62), (.26, .84), (.12, .74), (0., .92), (-.12, .74), (-.26, .84)]
        W.plate(q, F, np.array(crown) * k + (u, v), w + t, w if flat else w - .05, mat, chamfer=.0 if flat else .012)

    # ------------------------------------------------------------------------------------------------ the last bay
    def pier(self, F, z, half=.42, out=.22, top=None):
        U.pilaster(self.q, F, z, 0., 6.44, half, out, WOOD, GOLD)

    def wall(self, F):
        q, z0, z1 = self.q, BOARD1 + .3, self.end
        q.panel(F, BOARD1, z1, 0., HIGH, STONE)
        self.dado(F, z0, z1, w=.05)
        W.panel(q, F, z0 + .3, z1 - .22, SILL + .3, 5.62, MARBLE, GOLD, w=.02, notch=.2, r=.04, inner=.16)
        q.cbox(F, z0, z1, 6.0, HIGH, -.05, .1, WOOD, .03, skip="blr")
        q.cbox(F, z0, z1, 5.94, 6.06, -.05, .16, GOLD, .03, skip="blr")
        q.cbox(F, z0, z1, 6.9, HIGH, -.05, .2, WOOD, .04, skip="blr")
        q.cbox(F, z0, z1, 6.84, 6.92, -.05, .24, GOLD, .02, skip="blr")
        self.up_sconce(F)

    def up_sconce(self, F):
        with self.q.apart(W.light_part(F)):
            U.sconce(self.q, F, (BOARD1 + self.end) / 2 + .2, 3.55, .03, GOLD, WAX, k=1.15)

    def ceiling(self):
        q = self.q
        self.coffers(BOARD1, self.end, 4, 1, WOOD, MARBLE, GOLD)
        if self.q.low:
            return

    def more(self):
        q = self.q
        q.part("Chandelier")
        with q.apart("Light_chandelier"):
            U.chandelier(q, 0., 5.12, 43.95, .95, HIGH - .3, GOLD, "BH_Crystal", WAX, rings=((1., 10, 0.), (.55, 5, .7)))

    floor = dict(pattern="grid", slab=[2.4, 2.4], joint=.012, bevel=.008, sink=.01, stones=["BanquetHall/Materials/" + LIGHT], border="BanquetHall/Materials/" + DARK, borderWidth=.5,
                 grout="BanquetHall/Materials/" + DARK, uv=1.)
    slots = [{"slot": "BH | " + a, "file": "BanquetHall/Materials/BH_" + b} for a, b in (("walnut", "Walnut"), ("gold", "Gold"), ("stone", "Stone"), ("marble", "Marble"), ("crystal", "Crystal"), ("wax", "Wax"),
                                                                                         ("piece_black", "Ebony"), ("emerald", "Emerald"), ("china", "China"))]

    def pieces(self):
        out = []
        for side, name, yaw in ((1, "E", 0.), (-1, "W", 180.)):
            out.append(hall.hall_piece("Candelabrum " + name, hall.CANDLES, (side * (PLANE + .17), SILL, NICHE.u), yaw, (.53, .53, .53), .2, .02))
        return out

    def lamps(self):
        out = []
        for side in (-1, 1):
            F = facing("w" if side > 0 else "e", side * PLANE)
            out += U.sconce_flames(F, (BOARD1 + self.end) / 2 + .2, 3.55, .03, k=1.15, light=.9, reach=8.)
            out.append({"at": [side * 5.6, 3.3, NICHE.u], "range": 5., "light": .7, "flame": 0., "color": [1., .84, .62]})
        out += U.chandelier_flames(0., 5.12, 43.95, .95, rings=((1., 10, 0.), (.55, 5, .7)), light=1.6, reach=12., flame=.2)
        # the candelabra's own flames
        wicks = borrow.wicks("Assets/Resources/" + hall.CANDLES[0] + ".fbx", "BH0 candelabra E_LOD0", "black")
        for side, yaw in ((1, 0.), (-1, 180.)):
            for w in wicks:
                p = hall.turned([(w[k] - hall.CANDLES[2][k]) * .53 for k in range(3)], yaw)
                out.append({"at": [round(side * (PLANE + .17) + p[0], 3), round(SILL + p[1] + .045, 3), round(NICHE.u + p[2], 3)], "range": 0., "light": 0., "flame": .15})
        return out


if __name__ == "__main__":
    W.make(Banquet)
