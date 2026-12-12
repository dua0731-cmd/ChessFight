"""Z2_A02 bridge ladder, made by hand in Blender (no AI 3D; peer request 12-12, user "간단한 건 블렌더 복잡한건 3d로").

Like the picture Z2_A02_bridge_ladder.png: two square honey posts with rounded tops, round rungs between them, riveted
iron bands at the posts' feet and near their tops. Size from the C# (FlagDrillYardBuilder.cs Bridge(): the climbed box
1.0 x 3.5 x 0.25, from the safety net 7 up to the deck 10.5). Origin at the bottom centre, the climbing face toward -y
(the game's -z; z2_rules.py turns the north ladders round). Fitted on every axis to the collider ("fit": "axes").

  blender -b --factory-startup --python make_Z2_A02_bridge_ladder.py -- [--render 1]
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z2_make_common as C  # noqa: E402

NAME = 'Z2_A02_bridge_ladder'
W, H, D = 1.0, 3.5, 0.25
POST = 0.2


def main():
    opt = C.args()
    C.reset()
    k = C.kit(HERE, NAME)
    p = C.Parts()
    wood, iron = k['wood'], k['iron']
    px = W / 2 - POST / 2
    for sx in (-1, 1):
        x = sx * px
        p.box(wood, (x, 0.0, H / 2), (POST, D - 0.03, H), bevel=0.035)
        for z in (0.07, H - 0.3):     # iron bands, rivets on the front and the outer side
            p.box(iron, (x, 0.0, z), (POST + 0.025, D - 0.005, 0.12), bevel=0.01)
            for a in (-0.06, 0.06):
                p.rivet(iron, (x + a, -(D - 0.005) / 2, z), (0, -1, 0), 0.018)
            p.rivet(iron, (x + sx * (POST + 0.025) / 2, 0.0, z), (sx, 0, 0), 0.018)
    n = 9
    for i in range(n):
        z = 0.38 + i * (H - 0.38 - 0.42) / (n - 1)
        p.cyl(wood, (0.0, -0.02, z), 0.045, 2 * px, axis='x', seg=14)
    ob = p.build(NAME)
    C.finish(ob, HERE, NAME, opt, view=(0.6, -1.0, 0.35))


main()
