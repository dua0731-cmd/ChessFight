"""Z2_A18 the net tower's upper block in timber framing, with the gantry over the upper net, made by hand in Blender
(R1080 12-13, the user "시트 요청해" then "직접 블렌더에서 만들어": concept FD_C1's timber net tower; sheet Z2_S1's
planks, posts, X braces, rails and its gantry, built here at the block's size).

The builder's upper landing ("FDY net tower upper landing", FlagDrillYardBuilder.NetTower): x -27 .. -19, z 94 .. 104,
0 .. 8.4, a solid block that stays as it is - this dresses its sides 6 mm off them, two storeys (a rail at 4.2 where the
lower landing meets it): the west face and the north face whole, the south face's corner strip (x -27 .. -26.76, to the
west arcade's corner pier; the rest is behind the west gallery), the east face's strips beside the upper net (4.2 .. 8.4). Over the net, on the landing's
east edge, the gantry of the concept: two posts up from the lower landing (4.2) to 13, a crossbeam along the net, knee
braces, a pulley block in the middle - a look only (no collider), its beam 4.5 m over the landing (first made at 11: the
follow camera of someone going from net 2's top to the ramp passed through it - the parent session's check, 12-13).

Origin: the block's foot at its middle (game x -23, z 99, y 0); Blender x = game x, y = game z (placed at yaw 0).

  blender -b --factory-startup --python make_Z2_A18_tower_frame_upper.py -- [--render 1]
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z2_make_common as C  # noqa: E402
import z2_timber as T  # noqa: E402

NAME = 'Z2_A18_tower_frame_upper'
X0, X1, Y0, Y1, MID, H = -4.0, 4.0, -5.0, 5.0, 4.2, 8.4
NET = 4.0
SOUTH_U1 = -3.76    # the south face's corner strip ends at the west arcade's corner pier (Z2_A20, out to game x -26.75)
TOP = 13.0           # the beam's foot: over the follow camera's path from net 2's top to the ramp (5 m behind the pawn,
                    # up to ~12 m at a 35 degree look down); at 11 the camera passed through it


def main():
    opt = C.args()
    C.reset()
    k = T.kit(HERE, NAME)
    p = C.Parts()
    for h0, h1 in ((0.0, MID), (MID, H)):
        T.storey(p, k, 'y', X0, -1, Y0 + 0.17, Y1 - 0.17, h0, h1, [-3.0, -1.0, 1.0, 3.0])         # west
        T.storey(p, k, 'x', Y1, 1, X0, X1, h0, h1, T.posts_every(X0, X1))                         # north
        T.storey(p, k, 'x', Y0, -1, X0, SOUTH_U1, h0, h1, [X0], braces=False)                      # south corner strip
    for a, b, frame in ((Y0 + 0.2, -NET, -NET), (NET, Y1 - 0.2, NET)):                             # east, beside net 2
        T.storey(p, k, 'y', X1, 1, a, b, MID, H, [frame], braces=False)
    # the west corners' posts (the west face's planks stop short of them)
    for y in (Y0, Y1):
        T.post(p, k, 'y', X0, -1, y, 0.0, H)
    # the gantry: corner posts from the lower landing up to TOP, the crossbeam, knee braces, the pulley block
    gw = 0.4
    for y in (Y0, Y1):
        p.box(k['frame'], (X1, y, (MID + TOP) / 2), (gw, gw, TOP - MID), bevel=0.03)
        for hb in (MID + 0.4, H + 0.15, TOP - 0.55):
            p.box(k['iron'], (X1, y, hb), (gw + 0.025, gw + 0.025, 0.14), bevel=0.006)
    beam_h = 0.36
    p.box(k['frame'], (X1, 0.0, TOP + beam_h / 2 - 0.05), (gw + 0.04, Y1 - Y0 + 0.9, beam_h), bevel=0.035)
    for s in (-1, 1):
        T.brace(p, k, 'y', X1 - 0.11, 1, s * (Y1 - gw / 2), s * (Y1 - 1.3), TOP - 1.1, TOP - 0.05)
        p.box(k['iron'], (X1, s * (Y1 - 0.05), TOP + 0.13), (gw + 0.07, 0.5, beam_h + 0.03), bevel=0.006)
    # pulley: an iron strap round the beam, the block, its wheel (axis along the beam's width)
    p.box(k['iron'], (X1, 0.0, TOP + 0.13), (gw + 0.07, 0.12, beam_h + 0.03), bevel=0.006)
    p.box(k['iron'], (X1, 0.0, TOP - 0.2), (0.06, 0.08, 0.32))
    p.box(k['frame'], (X1, 0.0, TOP - 0.5), (0.24, 0.3, 0.36), bevel=0.04)
    p.cyl(k['iron'], (X1, 0.0, TOP - 0.52), 0.13, 0.27, axis='x', seg=16)
    ob = p.build(NAME)
    C.finish(ob, HERE, NAME, opt, view=(1.0, -0.9, 0.5))


main()
