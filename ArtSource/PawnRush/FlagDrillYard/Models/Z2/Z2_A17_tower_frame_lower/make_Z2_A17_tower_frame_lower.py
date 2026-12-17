"""Z2_A17 the net tower's lower block in timber framing, made by hand in Blender (R1080 12-13, the user "시트 요청해" then
"직접 블렌더에서 만들어": concept FD_C1 draws the net tower as a timber-framed tower; sheet Z2_S1's planks, posts, X
braces and rails, built here at the block's size).

The builder's lower landing ("FDY net tower lower landing", FlagDrillYardBuilder.NetTower): x -19 .. -15, z 94 .. 104,
0 .. 4.2, a solid block (its collider, its stone) that stays as it is - this dresses its sides 6 mm off them: south and
north framed plank faces (posts every 2 m, an X brace in every other bay), and on the east face the strips beside the net
(z 94 .. 95, 103 .. 104) with a post framing each side of the net. The south face stops at the west gallery's corner
pier (x -17.28); west of it the gallery stands against it. The west side is the upper block's (Z2_A18), which
also carries the posts on the shared edge.

Origin: the block's foot at its middle (game x -17, z 99, y 0); Blender x = game x, y = game z (placed at yaw 0).

  blender -b --factory-startup --python make_Z2_A17_tower_frame_lower.py -- [--render 1]
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z2_make_common as C  # noqa: E402
import z2_timber as T  # noqa: E402

NAME = 'Z2_A17_tower_frame_lower'
X0, X1, Y0, Y1, H = -2.0, 2.0, -5.0, 5.0, 4.2
NET = 4.0           # the net's half width (z 95 .. 103)
SOUTH_U0 = -0.28    # the south face starts east of the west gallery's corner pier (Z2_A20, out to game x -17.3)


def main():
    opt = C.args()
    C.reset()
    k = T.kit(HERE, NAME)
    p = C.Parts()
    T.storey(p, k, 'x', Y1, 1, X0, X1, 0.0, H, [0.0, X1])     # north face (no post on the west edge: the upper block's)
    T.storey(p, k, 'x', Y0, -1, SOUTH_U0, X1, 0.0, H, [SOUTH_U0 + 0.17, X1])  # south face, east of the gallery's end pier
    for a, b, frame in ((Y0, -NET, -NET), (NET, Y1, NET)):  # east strips beside the net, a post framing the net
        T.storey(p, k, 'y', X1, 1, a + 0.17 if a == Y0 else a, b - 0.17 if b == Y1 else b, 0.0, H, [frame], braces=False)
    ob = p.build(NAME)
    C.finish(ob, HERE, NAME, opt, view=(1.0, -0.8, 0.45))


main()
