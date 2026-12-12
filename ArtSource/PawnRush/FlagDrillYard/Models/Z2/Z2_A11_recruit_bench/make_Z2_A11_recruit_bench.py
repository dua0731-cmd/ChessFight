"""Z2_A11 recruits' bench, made by hand in Blender (no AI 3D; peer request 12-12, user "간단한 건 블렌더 복잡한건 3d로").

Like the picture Z2_A11_recruit_bench.png: a long honey bench, four seat slats on square legs, a back board between two
taller back posts, low stretchers, riveted iron corner caps. Size 4.0 x 0.9 x 1.0 (the C#'s picture box in TowerYard():
4 x .9 x 1 at (-8, .45, 104.5)). Origin at the bottom centre, the seat's front toward -y (south, the yard).

  blender -b --factory-startup --python make_Z2_A11_recruit_bench.py -- [--render 1]
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z2_make_common as C  # noqa: E402

NAME = 'Z2_A11_recruit_bench'
W, H, D = 4.0, 0.9, 1.0
SEAT = 0.45


def main():
    opt = C.args()
    C.reset()
    k = C.kit(HERE, NAME)
    p = C.Parts()
    wood, iron = k['wood'], k['iron']
    y0, y1 = -D / 2, 0.22           # the seat, front to back
    leg = 0.18
    # legs: front and back of the seat, near the ends
    for sx in (-1, 1):
        x = sx * (W / 2 - 0.2)
        p.box(wood, (x, y0 + 0.12, (SEAT - 0.08) / 2), (leg, leg, SEAT - 0.08), bevel=0.025)
        p.box(wood, (x, D / 2 - 0.11, H / 2), (0.2, 0.2, H), bevel=0.03)              # back post, full height
        p.box(wood, (x, (y0 + 0.12 + D / 2 - 0.11) / 2, 0.14), (0.1, D / 2 - 0.11 - y0 - 0.12, 0.09), bevel=0.015)   # side stretcher
    # seat slats along x
    n = 4
    step = (y1 - y0) / n
    for i in range(n):
        p.box(wood, (0.0, y0 + (i + 0.5) * step, SEAT - 0.04), (W - 0.1, step - 0.02, 0.08), bevel=0.02)
    # front stretcher, back board
    p.box(wood, (0.0, y0 + 0.12, 0.14), (W - 0.4, 0.09, 0.09), bevel=0.015)
    p.box(wood, (0.0, D / 2 - 0.11, H - 0.18), (W - 0.6, 0.08, 0.24), bevel=0.02)
    p.box(wood, (0.0, D / 2 - 0.11, SEAT + 0.02), (W - 0.6, 0.12, 0.1), bevel=0.02)  # the seat's back rail on the posts
    # iron corner caps on the seat's front corners and plates where the back board meets the posts
    for sx in (-1, 1):
        cx = sx * (W / 2 - 0.12)
        p.box(iron, (cx, y0 + 0.12, SEAT - 0.06), (0.26, 0.26, 0.14), bevel=0.01)
        for a in (-0.06, 0.06):
            p.rivet(iron, (cx + a, y0 + 0.12 - 0.13, SEAT - 0.06), (0, -1, 0), 0.016)
            p.rivet(iron, (cx + sx * 0.13, y0 + 0.12 + a, SEAT - 0.06), (sx, 0, 0), 0.016)
        p.plate(iron, iron, (sx * (W / 2 - 0.35), D / 2 - 0.16, H - 0.18), (0.16, 0.012, 0.18), (0, -1, 0), rivets=2, r=0.014)
        p.plate(iron, iron, (sx * (W / 2 - 1.2), y0 + 0.12 - 0.05, 0.14), (0.12, 0.012, 0.12), (0, -1, 0), rivets=1, r=0.016)
    ob = p.build(NAME)
    C.finish(ob, HERE, NAME, opt)


main()
