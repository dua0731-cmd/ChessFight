"""R1095 B10: the loft hands' broom (KnightStablesBuilder.Hatches 'KS broom head' 3.6 x 0.2 x 0.25 and 'KS broom handle',
a 0.08 slab up to the hand on the west stack): a straw brush in a wooden back, a round handle (R12). Own frame = the
broom's root (the head's centre); placed on the four brooms at their reference pose (the dressing sweeps it with them).

    blender -b --factory-startup --python b10_broom.py [-- --export 1 --preview 1]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r1095_common as K  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

ASSET = 'Z1_B10_broom'
C, T, P = K.C, K.T, K.PROUD
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))


def build():
    M = K.Mesh(ASSET, seed=110)
    w = C.WalkX1 - C.WalkX0
    head = w - .4
    # Straw: a few uneven tufts under the back (the head's lower 0.15), the back on top.
    n = 9
    for i in range(n):
        x = -head * .5 - P + (i + .5) * (head + 2 * P) / n
        M.obox('z1_simple_hay', Vector((x, 0, -.035 + M.rng.uniform(-.008, .008))), (X, Y, Z),
               ((head + 2 * P) / n + .01, .25 + 2 * P + M.rng.uniform(0, .02), .16), bevel=.02, ulong=2)
    M.obox('z1_simple_wood', Vector((0, 0, .075)), (X, Y, Z), (head + 2 * P + .04, .21, .09), bevel=.02, ulong=0)
    tip = (-w * .5 - 1.65, C.WingTop - C.LoftY + .9, -.9)
    M.cyl('z1_simple_wood', (0, .1, 0), tip, .08, segs=10)      # second pass: thicker
    places = []
    for h in T.HatchZ:
        h0 = h - T.HatchL * .5
        places.append(Matrix.Translation(K.v((C.WalkX0 + C.WalkX1) * .5, C.LoftY + .12, h0 - T.SweepL - .3)))
    return [(ASSET, M.finish(), places)]


if __name__ == '__main__':
    import r1095_build
    r1095_build.run([build])
