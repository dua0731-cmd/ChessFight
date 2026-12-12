"""Z2_A03 timber rail bay, made by hand in Blender (no AI 3D; peer request 12-12, user "간단한 건 블렌더 복잡한건 3d로").

Like the picture Z2_A03_timber_rail.png: two square honey posts with capped tops and riveted iron collars, three square
rails between them, a riveted iron plate where each rail meets a post. One bay 2.0 x 1.2 x 0.2 (NOTES §3; the C#'s rail
boxes are 1.2 high, 0.2 thick). z2_rules.py stretches it along its run ("fit": "run"), each bay its run's even split.
Origin at the bottom centre, front toward -y.

  blender -b --factory-startup --python make_Z2_A03_timber_rail.py -- [--render 1]
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z2_make_common as C  # noqa: E402

NAME = 'Z2_A03_timber_rail'
W, H, D = 2.0, 1.2, 0.2
POST = 0.18


def main():
    opt = C.args()
    C.reset()
    k = C.kit(HERE, NAME)
    p = C.Parts()
    wood, iron = k['wood'], k['iron']
    px = W / 2 - POST / 2
    for sx in (-1, 1):
        x = sx * px
        p.box(wood, (x, 0.0, (H - 0.06) / 2), (POST, POST, H - 0.06), bevel=0.025)
        p.box(wood, (x, 0.0, H - 0.04), (D, D, 0.08), bevel=0.03)                    # the cap
        p.box(iron, (x, 0.0, H - 0.13), (POST + 0.02, POST + 0.02, 0.09), bevel=0.008)  # the collar
        for a in (-0.05, 0.05):
            p.rivet(iron, (x + a, -(POST + 0.02) / 2, H - 0.13), (0, -1, 0), 0.015)
    for z in (0.3, 0.62, 0.94):
        p.box(wood, (0.0, -0.02, z), (2 * px, 0.09, 0.13), bevel=0.02)
        for sx in (-1, 1):
            p.plate(iron, iron, (sx * (px - POST / 2 - 0.07), -0.07, z), (0.14, 0.012, 0.15), (0, -1, 0), rivets=2, r=0.013)
    ob = p.build(NAME)
    C.finish(ob, HERE, NAME, opt, view=(0.7, -1.0, 0.35))


main()
