# R1192: the passage into 2-1 the grand stair hall (passage.py): the hall's panels in gold and its coffered barrel, the king
# and the queen in the niches, its crimson carpet over porch and foyer to the foot of the grand stair. R1203: in the hall's
# white marble (court_materials.marble), as JY's picture of the hall has it since 2026-12-28; it was the older hall's cream.
#   python p21_stairhall.py
import numpy as np

import c21_stairhall as hall
import passage as W
import upper_gate as U
from c21_stairhall import GOLD, STONE, WALNUT, WAX, WEB
from court_kit import facing
from passage import BOARD1, HEAD, HIGH, NICHE, PLANE, SILL

RED = "PRC_HallCarpet"
MARBLE = "PawnRushCourts/Materials/PRC_HallMarble"      # what the models' STONE is in the game
FACE = {-1: ("Queen", 90.), 1: ("King", -90.)}


def crowned_steps(q, F, u, v, k, w, mat, flat=False):
    """The king's crown on three steps."""
    back = w if flat else w - .05
    w = w if flat else w + .05
    for i, half in enumerate((.5, .37, .24)):
        W.plate(q, F, np.array([(-half, -.5 + .13 * i), (half, -.5 + .13 * i), (half, -.39 + .13 * i), (-half, -.39 + .13 * i)]) * k + (u, v), w, back, mat)
    W.plate(q, F, np.array([(-.29, -.06), (.29, -.06), (.29, .04), (-.29, .04)]) * k + (u, v), w, back, mat)
    W.plate(q, F, np.array([(-.29, .08), (.29, .08), (.42, .47), (.2, .27), (.0, .56), (-.2, .27), (-.42, .47)]) * k + (u, v), w, back, mat)
    for x, y in ((-.43, .53), (0., .63), (.43, .53)):
        W.disc_plate(q, F, u + x * k, v + y * k, 0., .055 * k, w, back, mat, n=10)


class StairHall(W.Passage):
    id = "P21_StairHall"
    place = "대계단으로 가는 통로"
    style = U.Style(wall=STONE, trim=STONE, plinth=STONE, band=GOLD, accent=STONE, gold=GOLD, wood=WALNUT, iron=GOLD, ceiling=WEB, cloth=RED, candle=WAX, runner=(RED, GOLD), field=STONE, ring=STONE,
                    r=.03, course=9., block=9., depth=.0, jitter=0., puff=0.)
    end = 45.04                         # the hall's own arch stands z 45 .. 48.4
    half, band = 2.2, .2
    to = 69.9                           # over porch and foyer: the drain before the first step begins at 70.0

    def runner(self):
        W.Passage.runner(self)
        self.strip(-self.half + self.band, self.half - self.band, GOLD, W.EDGE, start=self.to - self.band)

    def sign(self, F, u, v, k, w, mat, flat=False):
        crowned_steps(self.q, F, u, v - .05 * k, k, w, mat, flat)

    def niche(self, F, **k):
        W.Passage.niche(self, F, back=STONE, inside=STONE, deep=.95)

    def content(self, F, u, v, deep):
        q = self.q
        p = F.at(u, v, -.42)
        q.lathe(p[0], p[2], [(.44, 0), (.44, .06), (.38, .1), (.38, .16), (0., .16)], STONE, y=v, n=18)

    def panels(self, F, z0, z1, foot, top):
        W.panel(self.q, F, z0, z1, foot, top, None, GOLD, w=.0, r=.035, inner=.14)

    def wall(self, F):
        q, z0, z1 = self.q, BOARD1 + .3, self.end
        q.panel(F, BOARD1, z1, 0., HIGH, STONE)
        self.dado(F, z0, z1, w=.05)
        self.panels(F, z0 + .28, z1 - .2, SILL + .28, 4.72)
        with q.apart(W.light_part(F)):
            U.sconce(q, F, (z0 + z1) / 2 + .04, 3.1, .02, GOLD, WAX, k=1.15)

    def head(self):
        self.arch(wall=STONE)
        F = facing("n", BOARD1 + .36)
        self.sign(facing("s", BOARD1 - .36), 0., 6.98, .52, .16, GOLD)
        self.sign(facing("n", BOARD1 - .47), 0., 6.98, .52, 0., GOLD, flat=True)          # (it hangs below the arch: its back, seen on the way out)

    def ceiling(self):
        self.barrel([BOARD1 + .54, self.end - .2], 7, STONE, WEB, GOLD)

    def door(self):
        """The hall's arch stands a metre wider on each side: a stone pier from this wall's end to its walnut."""
        q = self.q
        F = facing("n", self.end)
        # over the vault's end, up behind the hall's own vault, which is .6 higher (R1203: through the crescent between the two one
        # saw the palace's back and the sky); a hair behind the older hall's end wall, which begins at 6.5
        self.gable(44.89, 5.3, 8.9, STONE)
        for a in (-1, 1):
            q.cbox(F, *sorted((a * 5.95, a * 8.7)), -.1, 8.2, -.1, .04, STONE, .02, skip="bdt")
            q.cbox(F, *sorted((a * 5.93, a * 8.7)), -.05, .34, -.1, .1, STONE, .03, skip="bd")
            q.cbox(F, *sorted((a * 5.94, a * 8.7)), .32, .46, -.1, .075, STONE, .03, skip="bd")
            q.cbox(F, *sorted((a * 5.94, a * 8.7)), SILL - .1, SILL - .012, -.1, .08, GOLD, .02, skip="b")
            q.cbox(F, *sorted((a * 5.93, a * 8.7)), 5.0, 5.4, -.1, .1, STONE, .04, skip="b")
            q.cbox(F, *sorted((a * 5.94, a * 8.7)), 5.1, 5.16, -.1, .13, GOLD, .015, skip="b")
            for lo, hi in ((.6, .92), (SILL + .28, 4.72)):
                self.panels(F.moved(w=.04), *sorted((a * 6.14, a * 6.86)), lo, hi)
            q.panel(facing("up", .006), *sorted((a * 5.99, a * 7.05)), 45.5, 46., STONE)      # the threshold, on to the hall's own

    floor = dict(pattern="grid", slab=[2.2, 2.2], joint=.012, bevel=.01, sink=.012, stones=["PR_CalacattaOro"], border=MARBLE, borderWidth=.5, grout="PR_Travertine", uv=1.)
    slots = [{"slot": STONE, "file": MARBLE}, {"slot": WEB, "file": MARBLE, "tint": [.94, .947, .973]}]

    def pieces(self):
        return [{"name": FACE[a][0], "model": "PawnRushCourts/C21_StairHall/C21_Statues", "part": FACE[a][0], "at": [a * (PLANE + .42), SILL + .16, NICHE.u], "yaw": FACE[a][1], "scale": [.76] * 3, "lod": .2, "cull": .02} for a in (-1, 1)]

    def lamps(self):
        out = []
        for a in (-1, 1):
            F = facing("w" if a > 0 else "e", a * PLANE)
            out += U.sconce_flames(F, (BOARD1 + .3 + self.end) / 2 + .04, 3.1, .02, k=1.15, light=1., reach=8.)
            out.append({"at": [a * 5.5, 4.4, NICHE.u], "range": 5., "light": .8, "flame": 0., "color": [1., .88, .7]})
        return out


if __name__ == "__main__":
    W.make(StairHall)
