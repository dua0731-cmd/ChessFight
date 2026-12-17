"""Z3_A09 king's flagpole foot, made in Blender after Z3_A09_kings_pole_foot.png: a two-step stone base of blocks, an
iron collar with rivets and four foot brackets, the timber pole's stub. On the C# judgment (FlagDrillYardBuilder.Stand():
the foot block 2.4 x 0.8 x 2.4, the pole 1.2 across): the two steps are 2.4 and 1.9 square, 0.4 each (= the 0.8 block),
the stub 1.2 across up to 2.8 m. z3_rules.py starts the rule shaft (R08) at the stub's top. Light timber on purpose
(DECISIONS.md: the king's pole differs from the forest's dark poles).

  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python Z3_A09_kings_pole_foot_make.py
"""
import os
import sys
import math

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z3_blender_common as C   # noqa: E402

STEP_H, LOW, HIGH = 0.4, 2.4, 1.9
POLE_R, TOP = 0.6, 2.8
COLLAR_R, COLLAR_H = 0.7, 0.5


def step(name, w, z0, n, k0):
    """A square course of n x n blocks, w across, from z0."""
    b = w / n
    for i in range(n):
        for j in range(n):
            C.box('%s%d%d' % (name, i, j), (-w / 2 + (i + 0.5) * b, -w / 2 + (j + 0.5) * b, z0 + STEP_H / 2),
                  (b - 0.02, b - 0.02, STEP_H - 0.02), C.STONES[(i + 2 * j + k0) % 3], 0.04)


def main():
    C.reset()
    step('low', LOW, 0.0, 3, 0)
    step('high', HIGH, STEP_H, 3, 1)
    base = 2 * STEP_H
    C.cylinder('stub', (0, 0, base), POLE_R, TOP - base, 'wood', seg=40)
    C.ring('collar', (0, 0, base), POLE_R - 0.01, COLLAR_R, COLLAR_H, 'iron')
    for k in range(12):
        a = 2 * math.pi * (k + 0.5) / 12
        C.ball('rivet%d' % k, (COLLAR_R * math.cos(a), COLLAR_R * math.sin(a), base + COLLAR_H * 0.55), 0.045, 'rivet', seg=12)
    for k in range(4):                                  # the brackets on the diagonals, bolted to the top step
        a = math.pi / 4 + k * math.pi / 2
        cx, cy = math.cos(a), math.sin(a)
        r = COLLAR_R + 0.13
        # built round the origin, turned to the diagonal, then moved out (the object's origin is the world's)
        ob = C.box('bracket_foot%d' % k, (0, 0, base + 0.03), (0.3, 0.22, 0.06), 'iron', 0.01)
        ob.rotation_euler, ob.location = (0, 0, a), (r * cx, r * cy, 0)
        ob = C.box('bracket_web%d' % k, (0, 0, base + 0.17), (0.2, 0.07, 0.28), 'iron', 0.01)
        ob.rotation_euler, ob.location = (0, 0, a), ((COLLAR_R + 0.08) * cx, (COLLAR_R + 0.08) * cy, 0)
        C.ball('bolt%d' % k, ((r + 0.06) * cx, (r + 0.06) * cy, base + 0.065), 0.04, 'rivet', seg=12)
    C.finish('Z3_A09_kings_pole_foot', HERE, cam=(0.6, -1.15, 0.75))


main()
