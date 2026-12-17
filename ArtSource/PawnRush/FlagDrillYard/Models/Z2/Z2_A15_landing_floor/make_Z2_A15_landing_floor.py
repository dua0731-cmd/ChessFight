"""Z2_A15 landing floor, made by hand in Blender (R1080 12-13, the user "남은 모델링 작업 이어가" - "구조적 모델링"): the net
tower's two landings were walked on a plain grey top ("FDY net tower lower / upper landing top", FlagDrillYardBuilder
.NetTower; the tower in concept FD_C1 is timber).

One 2 x 2 m square of plank floor: honey planks running east-west (the crossbar decks' timber), a dark joist edge where
two squares meet, a nail at each plank end. FlagDrillYardDressing.Z2 tiles the landings with it (lower 4 x 10 m, upper 8 x 10 m).

Origin: the landing's top at the square's middle; the walked top 1 cm over it, 6 cm deep (into the landing's block, whose
top stops showing under it).

  blender -b --factory-startup --python make_Z2_A15_landing_floor.py -- [--render 1]
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z2_make_common as C  # noqa: E402
import z2_floor as F  # noqa: E402

NAME = 'Z2_A15_landing_floor'
S = 2.0


def main():
    opt = C.args()
    C.reset()
    k = F.kit(HERE, NAME, beam=True)
    p = C.Parts()
    top = F.TOP
    # the dark bed the planks lie on (shows in the gaps)
    p.box(k['beam'], (0.0, 0.0, top - 0.045), (S, S, 0.03))
    n = 8
    for j in range(n):
        y = -S / 2 + (j + 0.5) * S / n
        # every other row's planks break at a different point, as laid planks do
        cut = -0.35 if j % 2 else 0.45
        for xa, xb in ((-S / 2, cut), (cut, S / 2)):
            p.box(k['plank'], ((xa + xb) / 2, y, top - 0.02 - (0.003 if (j + (xa > 0)) % 2 else 0.0)),
                  (xb - xa - 0.012, S / n - 0.014, 0.04), bevel=0.01)
            for xn in (xa + 0.08, xb - 0.08):          # a nail at each plank end
                p.cyl(k['iron'], (xn, y, top + 0.001), 0.01, 0.004, seg=6)
    ob = p.build(NAME)
    C.finish(ob, HERE, NAME, opt, view=(0.8, -1.0, 0.7))


main()
