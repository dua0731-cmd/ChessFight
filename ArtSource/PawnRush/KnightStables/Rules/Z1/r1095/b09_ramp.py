"""R1095 B09: the ramp down from the hay door (KnightStablesBuilder.LoftRamp). The deck stays the grey box's blue (the
way-down colour); this dresses its two rails ('KS loft ramp rail', SlopeBetween 0.2 wide, 1 m over the deck's line)
as timber railings - posts every 2 m, a hand rail, a middle rail, a foot rail - and its three posts ('KS loft ramp
post', 0.4 x h x 2.4) as trestles - two posts, a cap, a sill, crossed braces - KSX_2. Two assets in the section's frame.

    blender -b --factory-startup --python b09_ramp.py [-- --export 1 --preview 1]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r1095_common as K  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

C, P = K.C, K.PROUD
W = 'z1_simple_wood'


def deck(x):
    return C.LoftY * (x - C.RampFootX) / (C.RampTopX - C.RampFootX)


def rails():
    M = K.Mesh('Z1_B09a_ramp_rails', seed=1091)
    run = C.RampTopX - C.RampFootX
    ang = math.atan2(C.LoftY, abs(run))
    for z in (C.DoorZ0 - .1, C.DoorZ1 + .1):
        frm, to = (C.RampTopX, C.LoftY, z), (C.RampFootX, 0.0, z)
        # Rails along the slope, inside the grey-box rail's 0.2 x 1.0 (their heights along its normal).
        for lo, hi, wdt in ((.0, .2, .2), (.45, .57, .14), (.88, 1.0, .22)):
            M.slope_box(W, frm, to, wdt + 2 * P, -lo, hi, bevel=.015, proud=0)
        n = int(abs(run) / 2.0)
        for i in range(n + 1):
            x = C.RampTopX + (C.RampFootX - C.RampTopX) * i / n
            x = min(max(x, C.RampTopX + .1), C.RampFootX - .1)
            M.cbox(W, x - .07, x + .07, deck(x) - .02, deck(x) + 1.0 / math.cos(ang) - .02, z - .1 - P, z + .1 + P, bevel=.02)
    return ('Z1_B09a_ramp_rails', M.finish(), [Matrix()])


def trestles():
    M = K.Mesh('Z1_B09b_ramp_trestles', seed=1092)
    zm = (C.DoorZ0 + C.DoorZ1) * .5
    for x in (-26.0, -20.0, -15.0):                 # KnightStablesBuilder.LoftRamp
        h = max(.1, deck(x) - 1.0)
        z0, z1 = zm - 1.2, zm + 1.2
        if h < .6:                                  # near the foot: a sleeper block
            M.cbox(W, x - .2, x + .2, 0, h, z0, z1, bevel=.02, proud=P)
            continue
        for zc in (z0 + .16, z1 - .16):
            M.cbox(W, x - .2, x + .2, 0, h, zc - .16, zc + .16, bevel=.03, proud=P)
        M.cbox(W, x - .2, x + .2, h - .28, h, z0, z1, bevel=.03, proud=P)
        M.cbox(W, x - .2, x + .2, 0, .22, z0, z1, bevel=.03, proud=P)
        M.cbox(W, x - .2, x + .2, h * .5 - .07, h * .5 + .07, z0, z1, bevel=.02, proud=P)
        for a, b in (((x, .22, z0 + .3), (x, h - .28, z1 - .3)), ((x, .22, z1 - .3), (x, h - .28, z0 + .3))):
            A, B = K.v(*a), K.v(*b)
            d = (B - A).normalized()
            east = Vector((1, 0, 0))
            M.obox(W, (A + B) * .5, (east, d.cross(east).normalized(), d), (.4 + 2 * P, .12, (B - A).length), bevel=.015, ulong=2)
    return ('Z1_B09b_ramp_trestles', M.finish(), [Matrix()])


def build():
    return [rails(), trestles()]


if __name__ == '__main__':
    import r1095_build
    r1095_build.run([build])
