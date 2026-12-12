"""Z3_A07 balustrade post, made in Blender after Z3_A07_balustrade_post.png: three stacked square stone blocks, an
overhanging cap slab, a small square plinth and the ball. 0.45 x 0.45 x 1.55 m (NOTES section 3): the cap's top meets
the A06 rail's 1.2 m, the ball stands over it. The shared standard with A06 (DECISIONS.md).

  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python Z3_A07_balustrade_post_make.py
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z3_blender_common as C   # noqa: E402

BLOCK_W, BLOCK_H = 0.36, 0.355       # three blocks: 0 .. 1.065
CAP_W, CAP_H = 0.45, 0.13            # 1.065 .. 1.195 (the rail's 1.2)
PLINTH_W, PLINTH_H = 0.2, 0.04
BALL_R = 0.158                       # 1.235 + 0.316 = 1.55


def main():
    C.reset()
    for i in range(3):
        C.box('block%d' % i, (0, 0, i * BLOCK_H + BLOCK_H / 2), (BLOCK_W, BLOCK_W, BLOCK_H - 0.01), C.STONES[(i + 1) % 3], 0.03)
    top = 3 * BLOCK_H
    C.box('cap', (0, 0, top + CAP_H / 2), (CAP_W, CAP_W, CAP_H), 'stone_b', 0.035)
    C.box('plinth', (0, 0, top + CAP_H + PLINTH_H / 2), (PLINTH_W, PLINTH_W, PLINTH_H), 'stone_a', 0.01)
    C.ball('ball', (0, 0, top + CAP_H + PLINTH_H + BALL_R), BALL_R, 'stone_b')
    C.finish('Z3_A07_balustrade_post', HERE)


main()
