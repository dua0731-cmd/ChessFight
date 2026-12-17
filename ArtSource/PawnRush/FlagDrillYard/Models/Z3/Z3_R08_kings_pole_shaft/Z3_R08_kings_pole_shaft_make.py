"""Z3_R08 king's flagpole shaft (NOTES 2, rule R08), made in Blender: the 24 m timber pole between the foot's stub (A09)
and the gold crown (A10). On the C# judgment (FlagDrillYardBuilder.Stand(): "FDY king's flagpole", a cylinder 1.2 across
from the stand's floor to 24 m, not climbable): the shaft is 1.2 across like the collider, from 2.75 m (5 cm inside the
stub's top at 2.8) to 24 m, with three riveted iron bands and an iron cap under the crown. Light timber, the stub's own
wood colour (DECISIONS.md: the king's pole differs from the forest's dark poles).

  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python Z3_R08_kings_pole_shaft_make.py
"""
import os
import sys
import math

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z3_blender_common as C   # noqa: E402

POLE_R = 0.6                  # = the C# cylinder (KingsPoleR 1.2 across)
FOOT, TOP = 2.75, 24.0        # from the stand's floor: 5 cm into A09's stub, the C# pole's top (A10 sits there)
BANDS = (8.0, 14.0, 20.0)     # R08: three iron bands
BAND_R, BAND_H = 0.64, 0.32
CAP_R, CAP_H = 0.63, 0.22


def band(name, z, r, h, rivets):
    C.ring(name, (0, 0, z - h / 2), POLE_R - 0.01, r, h, 'iron')
    for k in range(rivets):
        a = 2 * math.pi * (k + 0.5) / rivets
        C.ball('%s_rivet%d' % (name, k), (r * math.cos(a), r * math.sin(a), z), 0.035, 'rivet', seg=10)


def main():
    C.reset()
    length = TOP - FOOT
    C.cylinder('shaft', (0, 0, 0), POLE_R, length, 'wood', seg=40)
    for i, z in enumerate(BANDS):
        band('band%d' % i, z - FOOT, BAND_R, BAND_H, 10)
    # the cap under the crown: an iron collar flush with the top, a thin lip over it (A10's gold collar, 0.49 across
    # radius, stands on it)
    band('cap', length - CAP_H / 2, CAP_R, CAP_H, 10)
    C.cylinder('cap_lip', (0, 0, length - 0.01), CAP_R + 0.02, 0.04, 'iron', seg=40)
    C.finish('Z3_R08_kings_pole_shaft', HERE, cam=(0.25, -1.6, 0.35))


main()
