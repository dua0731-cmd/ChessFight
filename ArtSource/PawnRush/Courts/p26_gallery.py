# R1192: the passage into 2-6 the portrait gallery (passage.py): walnut and crimson cloth, the royal portraits in their gilt
# frames, the gallery's five metre carpet; and a ceiling over the gallery's foyer, which had none.
#   python p26_gallery.py
import numpy as np

import c26_gallery as gallery
import passage as W
import upper_gate as U
from c26_gallery import BISHOP, CANVAS, CLOTH, CROWN, GOLD, KING, KNIGHT, PAWN, PIER, PLASTER, QUEEN, ROOK, STONE, WALNUT
from court_kit import Frame, facing
from passage import BOARD1, HIGH, NICHE, PLANE, SILL

FOYER = (44.5, 53.0)                    # the gallery's foyer: its walls and carpet begin 1.5 m before its own entry, and end at the first picture walls
NICHED, HUNG = {1: KING, -1: QUEEN}, {1: BISHOP, -1: KNIGHT}
DEEP = .3
# the cornice of the gallery's walls (cut from its model): it begins with the passage's last bay
CORNICE = [(0., 5.2), (.03, 5.208), (.058, 5.225), (.072, 5.256), (.074, 5.322), (.059, 5.356), (.067, 5.391), (.072, 5.534), (.093, 5.597), (.141, 5.641), (.154, 5.716), (.182, 5.719), (.212, 5.753), (.214, 5.9),
           (.19, 5.967), (.034, 5.988), (0., 5.994)]


class Gallery(W.Passage):
    id = "P26_Gallery"
    place = "초상화 회랑으로 가는 통로"
    style = U.Style(wall=CLOTH, trim=WALNUT, plinth=WALNUT, band=GOLD, accent=WALNUT, gold=GOLD, wood=WALNUT, iron=GOLD, ceiling=PLASTER, cloth=CLOTH, candle="BH_Wax", runner=("PG_Carpet", GOLD), field=PLASTER, ring=PIER, r=.03)
    end = FOYER[0]
    half = 2.5
    to = FOYER[0]

    def runner(self):
        """On to the foyer's own carpet, whose gilt lines stand a hand in from its edge (pg_g1_foyer.py)."""
        self.strip(-self.half, self.half, "PG_Carpet", W.RUNNER)
        for a in (-1, 1):
            self.strip(*sorted((a * (self.half - .14), a * (self.half - .06))), GOLD, W.EDGE)

    def sign(self, F, u, v, k, w, mat, flat=False):
        """A gilt frame with the king's crown in it."""
        q = self.q
        back = w if flat else w - .05
        w = w if flat else w + .05
        a, b, c = .4, .5, .09
        for poly in ([(-a, -b), (a, -b), (a - c, -b + c), (-a + c, -b + c)], [(a, -b), (a, b), (a - c, b - c), (a - c, -b + c)], [(a, b), (-a, b), (-a + c, b - c), (a - c, b - c)], [(-a, b), (-a, -b), (-a + c, -b + c), (-a + c, b - c)]):
            W.plate(q, F, np.array(poly) * k + (u, v), w, back, mat)
        W.plate(q, F, np.array([(-.12, b + .01), (.12, b + .01), (.16, b + .13), (0., b + .22), (-.16, b + .13)]) * k + (u, v), w, back, mat)
        W.plate(q, F, np.array([(-.2, -.24), (.2, -.24), (.2, -.17), (-.2, -.17)]) * k + (u, v), w, back, mat)
        W.plate(q, F, np.array([(-.2, -.14), (.2, -.14), (.27, .16), (.13, .02), (0., .26), (-.13, .02), (-.27, .16)]) * k + (u, v), w, back, mat)

    def niche(self, F, **k):
        W.Passage.niche(self, F, back=CLOTH, inside=WALNUT, deep=DEEP)

    def content(self, F, u, v, deep):
        """The king (east) or the queen, half length in a gilt frame."""
        side = 1 if F.w[0] < 0 else -1
        gallery.picture(self.q, F.moved(w=-deep), u, 2.76, .3, NICHED[side])
        self.light(F.moved(w=-deep), u, 3.98, .5)

    def light(self, F, u, v, k):
        """A picture light, k times the gallery's."""
        W.picture_light(self.q, F, u, v, k, GOLD)

    def wall(self, F):
        q, z0, z1 = self.q, BOARD1 + .3, self.end
        q.panel(F, BOARD1, z1 + .1, 0., HIGH, CLOTH, cut=4.)
        self.dado(F, z0, z1, w=.05)
        side = 1 if F.w[0] < 0 else -1
        mid = (z0 + .12 + z1) / 2
        gallery.picture(q, F, mid, 3.35, .32, HUNG[side])
        self.light(F, mid, 4.62, .55)
        self.cornice(F, BOARD1, z1)
        over = F.moved(w=PLANE - 5.82)                  # (over the cornice the wall stands as it does over the foyer's)
        q.panel(over, BOARD1, z1, 5.97, HIGH, CLOTH, cut=4.)
        self.frieze(over, z0, z1)

    def cornice(self, F, u0, u1):
        """In the picture the gallery's own walls are painted with."""
        q = self.q
        at = np.array([y for _, y in CORNICE])
        v = np.interp(at, (5.2, 5.256, 5.391, 5.534, 5.641, 5.716, 5.753, 5.9, 5.95, 5.994), (.8385, .848, .8672, .8871, .9055, .9161, .9268, .9471, .9542, .962))
        k = 0
        for line, n in q._profile(CORNICE):
            rows = slice(k, k + len(line))
            k += len(line) - 1
            G = np.stack([F.at(np.full(len(line), u), line[:, 1], line[:, 0] + PLANE - 6.008) for u in (u0, u1)], 1)
            N = np.stack([F.v * b + F.w * a for a, b in n])
            q.grid(G, "PG_Wall", N=np.stack([N, N], 1), uv=np.stack([np.stack([np.full(len(line), u), v[rows]], -1) for u in (.15, .15 + .42 * (u1 - u0))], 1))

    def frieze(self, F, z0, z1):
        q = self.q
        q.cbox(F, z0, z1, 6.3, HIGH, -.05, .1, WALNUT, .03, skip="blr")
        q.cbox(F, z0, z1, 6.22, 6.34, -.05, .16, GOLD, .03, skip="blr")
        q.cbox(F, z0, z1, 7.0, HIGH, -.05, .2, WALNUT, .04, skip="blr")
        q.cbox(F, z0, z1, 6.94, 7.02, -.05, .24, GOLD, .02, skip="blr")

    def pier(self, F, z, half=.42, out=.22, top=None):
        U.pilaster(self.q, F, z, 0., 6.44, half, out, WALNUT, GOLD)

    def ceiling(self):
        """Plaster coffers in walnut, over the last bay and on over the gallery's foyer."""
        self.coffers(BOARD1, FOYER[1], 4, 4, WALNUT, PLASTER, GOLD)

    def roof(self):
        q = self.q
        q.panel(facing("up", HIGH + .32), -7., 7., BOARD1 + .1, FOYER[1] + .2, STONE, cut=8.)
        self.shell(FOYER[0] + .05)
        for a in (-1, 1):                               # over the foyer's own walls
            q.panel(facing("e" if a > 0 else "w", a * 6.24), FOYER[0], FOYER[1] + .1, 5.7, HIGH + .38, STONE, cut=8.)
            q.panel(facing("n", FOYER[0]), *sorted((a * 6.2, a * 6.62)), -.1, HIGH + .38, STONE)

    def door(self):
        """Over the foyer's own walls (6 m) up to the ceiling; its end toward the gallery."""
        q = self.q
        for a in (-1, 1):
            F = facing("w" if a > 0 else "e", a * 5.82)
            q.panel(F, FOYER[0], FOYER[1], 5.9, HIGH, CLOTH, cut=4.)
            self.frieze(F, FOYER[0], FOYER[1])
        F = facing("n", FOYER[1])
        q.cbox(F, -6.3, 6.3, 6.72, HIGH + .34, -.3, .0, WALNUT, .03, skip="b")
        q.cbox(F, -6.3, 6.3, 6.66, 6.76, -.3, .05, GOLD, .02, skip="b")
        q.cbox(F, -6.3, 6.3, HIGH + .1, HIGH + .4, -.3, .12, WALNUT, .04, skip="b")

    def sill(self):
        W.Passage.sill(self)
        for a in (-1, 1):                               # the feet of the foyer's last piers: the gallery's floor leaves a corner open there
            self.q.panel(facing("up", -.07), *sorted((a * 5.2, a * 7.4)), 52.6, 55., STONE)

    floor = dict(pattern="grid", slab=[2., 2.], joint=.012, bevel=.008, sink=.01, stones=["PortraitGallery/Materials/PG_Floor"], border="PortraitGallery/Materials/PG_FloorBorder", borderWidth=.5,
                 grout="PortraitGallery/Materials/PG_Walnut", uv=1., end=FOYER[0])
    slots = [{"slot": s, "file": "PortraitGallery/Materials/" + s} for s in (STONE, PIER, CLOTH, WALNUT, GOLD, PLASTER, CANVAS, "PG_Carpet", "PG_Wall")] + \
            [{"slot": "PG | " + a, "file": "PortraitGallery/Materials/PG_" + b} for a, b in (("gold", "Gold"), ("wood", "Wood"), ("canvas", "Canvas"), ("stone", "Stone"))]

    def pieces(self):
        out = []
        for a, name, yaw in ((1, "E", 0.), (-1, "W", 180.)):
            for title, x, y, z, k in (("Niche frame ", PLANE + DEEP, 2.76, NICHE.u, .3), ("Frame ", PLANE, 3.35, (BOARD1 + .42 + self.end) / 2, .32)):
                out.append({"name": title + name, "model": "PawnRushCourts/C26_Gallery/C26_Frame", "part": "Frame", "at": [round(a * x, 3), y, round(z, 3)], "yaw": yaw, "scale": [.5, k, k], "lod": .15, "cull": .02})
        return out

    def lamps(self):
        out = []
        for a in (-1, 1):
            for x, y, z in ((5.0, 4.2, NICHE.u), (4.6, 4.7, (BOARD1 + self.end) / 2)):
                out.append({"at": [a * x, y, round(z, 3)], "range": 6., "light": .7, "flame": 0., "color": [1., .86, .66]})
        for z in (46.6, 50.8):
            out.append({"at": [0., 6.2, z], "range": 10., "light": 1.4, "flame": 0., "color": [1., .9, .76]})
        return out


if __name__ == "__main__":
    W.make(Gallery)
