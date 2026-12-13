"""Z2_A21 the west gallery's north end over the net tower's lower landing, made by hand in Blender (R1080 12-13, the
parent session's go-ahead "네, 진행해" for the Z2 NOTES' leftovers: "the grey fragment at the gallery's north end").

The builder's gallery block (x -26 .. -18, 0 .. 9) ends at z 94; where the lower landing (x -19 .. -15, top 4.2) runs
past it, its end face x -19 .. -18, 4.2 .. 9 showed grey over the landing. This is that face in the arcade's sandstone
(z2_stone, the bay's big stones): courses level with the arcade bay's (4.75 / 5.0, the string course 6.9 .. 7.4, the
cornice 8.65 .. 9.05), so its string course and cornice turn the corner from the east face. 0.85 wide (from the
gantry's south post to the east arcade's corner pier), 4.85 high, 0.22 deep (string 0.3, cornice 0.36); the lower
landing's timber rail runs into its foot. No collider; the block behind it stays.

Origin: the back at the panel's middle, on the landing (game x -18.375, y 4.2, z 94 + 8.5 cm); front toward -y
(FlagDrillYardDressing.Z2 places it at yaw 180 - north).

  blender -b --factory-startup --python make_Z2_A21_gallery_north_end.py -- [--render 1]
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z2_make_common as C  # noqa: E402
import z2_stone as K  # noqa: E402

NAME = 'Z2_A21_gallery_north_end'
HW = 0.425
FOOT = 4.2          # the lower landing's top: the courses below count up from the ground (as the bay's)


def main():
    opt = C.args()
    C.reset()
    k = K.kit(HERE, NAME)
    p = C.Parts()
    m = K.Mason(p, k, seed=21)
    K.backing(p, k, -HW, HW, 0.0, 9.03 - FOOT)
    rows = [(4.2, 4.75, 0.22), (4.75, 5.0, 0.26), (5.0, 5.95, 0.22), (5.95, 6.9, 0.22), (6.9, 7.4, 0.30),
            (7.4, 8.65, 0.22), (8.65, 9.05, 0.36)]
    for i, (z0, z1, d) in enumerate(rows):
        if i in (2, 5):                         # a joint in the wider courses, the others one stone
            cut = 0.08 if i == 2 else -0.1
            m.stone(-HW, cut, z0 - FOOT, z1 - FOOT, 0.08, d)
            m.stone(cut, HW, z0 - FOOT, z1 - FOOT, 0.08, d)
        else:
            m.stone(-HW, HW, z0 - FOOT, z1 - FOOT, 0.08, d)
    ob = p.build(NAME)
    K.soft(ob)
    C.finish(ob, HERE, NAME, opt, view=(0.6, -1.0, 0.3))


main()
