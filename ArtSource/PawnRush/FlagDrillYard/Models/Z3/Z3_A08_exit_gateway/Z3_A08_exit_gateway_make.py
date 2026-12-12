"""Z3_A08 exit gateway, made in Blender after Z3_A08_exit_gateway.png: two posts of four stacked stone blocks, a flat
lintel of face blocks under a moulded cap, iron straps with two rivets over each post. Built on the C# judgment
(FlagDrillYardBuilder.Stand(): posts 0.6 x 4.5 x 0.6 at x +-6, z 135.4 .. 136; the lintel a picture 12.6 x 0.6 x 0.6
centred 4.8 over the deck): posts 0.7 square (5 cm proud of the judgment), lintel 4.5 .. 5.1, 13.2 wide. The opening
between the posts' faces is 11.3 m (the judgment's 11.4 less 5 cm a side), 4.5 high. Front = Blender -Y (south).

  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python Z3_A08_exit_gateway_make.py
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z3_blender_common as C   # noqa: E402

HALF, POST, POST_H = 6.0, 0.7, 4.5
W, LINTEL_D = 13.2, 0.7
CAP_Y, TOP = 4.95, 5.1
FACE_BLOCKS = 7


def main():
    C.reset()
    for s in (-1, 1):
        for i in range(4):
            h = POST_H / 4
            C.box('post%d_%d' % (s, i), (s * HALF, 0, i * h + h / 2), (POST, POST, h - 0.02), C.STONES[(i + (s > 0)) % 3], 0.04)
    # the lintel's face blocks (4.5 .. 4.95), the cap moulding over them (4.95 .. 5.1) with a small step
    bw = W / FACE_BLOCKS
    for i in range(FACE_BLOCKS):
        x = -W / 2 + (i + 0.5) * bw
        C.box('lintel%d' % i, (x, 0, POST_H + (CAP_Y - POST_H) / 2), (bw - 0.02, LINTEL_D, CAP_Y - POST_H), C.STONES[(i * 2) % 3], 0.035)
    C.box('cap', (0, 0, CAP_Y + 0.05), (W + 0.08, LINTEL_D + 0.08, 0.1), 'stone_b', 0.03)
    C.box('cap_step', (0, 0, TOP - 0.025), (W, LINTEL_D, 0.05), 'stone_a', 0.015)
    # iron straps over the lintel at each post, two rivets front and back
    for s in (-1, 1):
        x = s * (HALF + 0.05)
        C.box('strap%d' % s, (x, 0, POST_H + (TOP - POST_H) / 2), (0.32, LINTEL_D + 0.11, TOP - POST_H + 0.04), 'iron', 0.01)
        for y in (-1, 1):
            for z in (POST_H + 0.15, POST_H + 0.38):
                C.ball('rivet%d%d%.2f' % (s, y, z), (x, y * (LINTEL_D / 2 + 0.06), z), 0.045, 'rivet', seg=12)
    C.finish('Z3_A08_exit_gateway', HERE, cam=(0.35, -1.0, 0.35))


main()
