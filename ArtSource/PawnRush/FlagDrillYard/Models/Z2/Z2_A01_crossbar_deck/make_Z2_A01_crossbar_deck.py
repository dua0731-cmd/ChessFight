"""Z2_A01 crossbar deck, made by hand in Blender (no AI 3D; peer request 12-12, user "간단한 건 블렌더 복잡한건 3d로").

Like the picture Z2_A01_crossbar_deck.png: honey planks running east-west, an iron band with rivets round the mast's
hole, riveted iron corner caps, two short bearers under it. Sizes from the C# (FlagDrillYardBuilder.Devices.cs
Crossbars()): 4 x 4 deck, 0.4 thick, the hole 0.8 square (Hole .4), the band 0.9 across the hole, 0.5 high, 5 cm proud of
the deck (here the band is wider outside, r 0.6, to cover the square hole's corners; its inside r 0.38 clears the mast
r 0.35).

Origin: the deck's BOTTOM centre on the mast's line (the json says "fit": "none"): z2_rules.py stands it at y 10.1, so its
top is the deck line 10.5. The bearers hang 0.2 under the collider (art only). No rails (the C# has none).

  blender -b --factory-startup --python make_Z2_A01_crossbar_deck.py -- [--render 1]
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z2_make_common as C  # noqa: E402

NAME = 'Z2_A01_crossbar_deck'
HALF, THICK, HOLE = 2.0, 0.4, 0.4


def main():
    opt = C.args()
    C.reset()
    k = C.kit(HERE, NAME)
    p = C.Parts()
    wood, iron = k['wood'], k['iron']
    # five planks along x, 0.8 wide; the middle one split round the hole
    edges = [-HALF + i * 0.8 for i in range(6)]
    for y0, y1 in zip(edges, edges[1:]):
        yc, w = (y0 + y1) / 2, y1 - y0 - 0.025
        if y0 < 0 < y1:
            for xa, xb in ((-HALF, -HOLE), (HOLE, HALF)):
                p.box(wood, ((xa + xb) / 2, yc, THICK / 2), (xb - xa - 0.02, w, THICK), bevel=0.03)
        else:
            p.box(wood, (0.0, yc, THICK / 2), (2 * HALF, w, THICK), bevel=0.03)
    # the iron band round the hole, rivets on it
    p.ring(iron, (0.0, 0.0), 0.38, 0.6, -0.05, THICK + 0.05, seg=48)
    for i in range(12):
        a = 2 * math.pi * (i + 0.5) / 12
        p.cyl(iron, (0.61 * math.cos(a), 0.61 * math.sin(a), THICK - 0.1), 0.035, 0.12, axis='z', seg=8)
    # riveted iron corner caps wrapping the four corners (a touch proud)
    s = 0.38
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * (HALF - s / 2 + 0.01), sy * (HALF - s / 2 + 0.01)
            p.box(iron, (cx, cy, THICK / 2), (s, s, THICK + 0.02), bevel=0.015)
            for a in (-0.09, 0.09):
                for zz in (0.12, 0.28):
                    p.rivet(iron, (cx + sx * s / 2, cy + a, zz), (sx, 0, 0), 0.022)
                    p.rivet(iron, (cx + a, cy + sy * s / 2, zz), (0, sy, 0), 0.022)
    # two bearers under it, along y
    for x in (-1.3, 1.3):
        p.box(wood, (x, 0.0, -0.1), (0.35, 3.3, 0.2), bevel=0.03)
    ob = p.build(NAME)
    C.finish(ob, HERE, NAME, opt, note='(origin = deck bottom; top 0.40, band top 0.45, bearers to -0.20)')


main()
