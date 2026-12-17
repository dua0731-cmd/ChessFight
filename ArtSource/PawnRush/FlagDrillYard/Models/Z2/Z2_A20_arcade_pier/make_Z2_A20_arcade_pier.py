"""Z2_A20 the corner pier at each end of the west gallery's arcade, made by hand in Blender (R1080 12-13, "직접 블렌더에서
만들어"; second make with the bay after "여기 벽을 실제 시트처럼 퀄리티를 훨씬 높여줘": sheet Z2_S2's stepped pier in the
bay's sandstone, z2_stone). 1.0 m along the wall, 9.1 high, stepping back twice as it rises (0.66 -> 0.6 -> 0.52 -> 0.46
off the wall) with a sloped weathering stone at each step, big quoin courses level with the bay's (one block, then two), its courses level with the
bay's, a plinth and a projecting cap; it stands over the end bay's half pilaster, flush with the gallery's end (z 48 by the
store house, z 94 by the tower).

Origin: the wall face at the pier's middle, on the ground; front toward -y (placed like Z2_A19).

  blender -b --factory-startup --python make_Z2_A20_arcade_pier.py -- [--render 1]
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z2_make_common as C  # noqa: E402
import z2_stone as K  # noqa: E402

NAME = 'Z2_A20_arcade_pier'
HW = 0.5
STAGES = [(0.0, 0.9, 0.66, 1), (1.05, 4.75, 0.60, 4), (5.0, 6.9, 0.52, 2), (7.4, 8.65, 0.46, 1)]   # the bay's courses


def main():
    opt = C.args()
    C.reset()
    k = K.kit(HERE, NAME)
    p = C.Parts()
    m = K.Mason(p, k, seed=20)
    Y0 = K.Y0
    K.backing(p, k, -HW, HW, 0.0, 9.0, d=0.08)
    prev = None
    for z0, z1, d, n in STAGES:
        if prev is not None:                      # the gap below a stage: a weathering stone, sloped back
            pz1, pd = prev
            h = z0 - pz1
            p.box(m.shade(), (0.0, Y0 - (0.08 + pd + 0.04) / 2, pz1 + h / 2), (2 * HW + 0.04, pd + 0.04 - 0.08, h - 0.01),
                  bevel=0.04)
            p.box(m.shade(), (0.0, Y0 - pd - 0.02, z0 - 0.01), (2 * HW + 0.02, 0.12, 0.08), bevel=0.03,
                  rot=C.Matrix.Rotation(math.radians(-25), 3, 'X'))
        hh = (z1 - z0) / n
        for i in range(n):
            za, zb = z0 + i * hh, z0 + (i + 1) * hh
            if i % 2 == 0:
                m.stone(-HW, HW, za, zb, 0.08, d)
            else:
                cut = 0.12 if i % 4 else -0.12
                m.stone(-HW, cut, za, zb, 0.08, d)
                m.stone(cut, HW, za, zb, 0.08, d)
        prev = (z1, d)
    p.box(m.shade(), (0.0, Y0 - (0.08 + 0.58) / 2, 8.87), (2 * HW + 0.14, 0.58 - 0.08, 0.44), bevel=0.06)
    ob = p.build(NAME)
    K.soft(ob)
    C.finish(ob, HERE, NAME, opt, view=(0.7, -1.0, 0.3))


main()
