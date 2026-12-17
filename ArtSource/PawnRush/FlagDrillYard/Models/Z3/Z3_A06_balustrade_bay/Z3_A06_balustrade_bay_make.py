"""Z3_A06 stone balustrade bay, made in Blender after Z3_A06_balustrade_bay.png: a plain plinth, six turned balusters
(each on a square foot, under a square head), a rounded cap rail. 2.0 x 0.3 x 1.2 m (NOTES section 3; the C# parapet is
1.2 high, 0.2 thick - z3_rules.py fits each bay to its run, 0.24 deep). The shared standard for every stone rail of the
Flag Drill Yard (DECISIONS.md), zone 2 included. No end plate: the A07 posts close each bay.

  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python Z3_A06_balustrade_bay_make.py
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z3_blender_common as C   # noqa: E402

W, D, H = 2.0, 0.3, 1.2
PLINTH_H, CAP_H = 0.24, 0.18
N = 6
# The baluster's turned body over its foot block (r, z from the top of the foot): a ring, the low bulb, the neck, a collar.
TURNED = [(0.085, 0.0), (0.085, 0.03), (0.072, 0.045), (0.095, 0.08), (0.118, 0.16), (0.115, 0.24), (0.095, 0.31),
          (0.066, 0.37), (0.055, 0.41), (0.078, 0.44), (0.082, 0.47), (0.064, 0.49), (0.068, 0.52)]
FOOT_W, FOOT_H, HEAD_W = 0.24, 0.08, 0.22


def main():
    C.reset()
    C.box('plinth', (0, 0, PLINTH_H / 2), (W, D, PLINTH_H), 'stone_a', 0.025)
    C.box('cap', (0, 0, H - CAP_H / 2), (W, D + 0.02, CAP_H), 'stone_b', 0.035)
    span = H - CAP_H - PLINTH_H                      # 0.78
    head_h = span - FOOT_H - TURNED[-1][1]           # what is left under the cap
    pitch = W / N
    for i in range(N):
        x = -W / 2 + (i + 0.5) * pitch
        C.box('foot%d' % i, (x, 0, PLINTH_H + FOOT_H / 2), (FOOT_W, FOOT_W, FOOT_H), C.STONES[i % 3], 0.015)
        C.lathe('baluster%d' % i, (x, 0, PLINTH_H + FOOT_H), TURNED, C.STONES[(i + 1) % 3], seg=24)
        C.box('head%d' % i, (x, 0, H - CAP_H - head_h / 2), (HEAD_W, HEAD_W, head_h), C.STONES[i % 3], 0.012)
    C.finish('Z3_A06_balustrade_bay', HERE)


main()
