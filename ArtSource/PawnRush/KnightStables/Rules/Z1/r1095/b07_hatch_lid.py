"""R1095 B07: the loft hatch lid (KnightStablesBuilder.Hatches 'KS hatch lid plank', 3.94 x 0.05 x 1.24, on its hinge):
five boards across the walkway, two iron straps and a ring plate (R10 of the zone notes). Its own frame = the plank's
centre; placed on each of the four shut planks (the dressing then swings it with its hinge).

    blender -b --factory-startup --python b07_hatch_lid.py [-- --export 1 --preview 1]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r1095_common as K  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

ASSET = 'Z1_B07_hatch_lid'
C, T, P = K.C, K.T, K.PROUD
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))


def build():
    M = K.Mesh(ASSET, seed=107, chunk=0)     # a floor: not thicker upward (second pass: deeper joints, heavier iron)
    w, d, t = C.WalkX1 - C.WalkX0 - .06 + 2 * P, T.HatchL - .06 + 2 * P, .08   # the plank is 0.05 thick: +-0.04 holds it
    n = 5
    for i in range(n):
        y = -d * .5 + (i + .5) * d / n
        M.obox('z1_simple_wood', Vector((0, y, M.rng.uniform(-.026, -.018))), (X, Y, Z), (w, d / n, t + .04), bevel=.028, ulong=0)
    for sx in (-1.2, 1.2):                      # iron straps across the boards (z1_rules R10's hinge places)
        M.obox('z1_simple_iron', Vector((sx, 0, t * .5 + .009)), (X, Y, Z), (.13, d - .04, .022), bevel=.006)
        for sy in (-.45, 0, .45):
            M.cyl('z1_simple_iron', (sx, t * .5 + .015, sy), (sx, t * .5 + .036, sy), .026, segs=6)
    M.obox('z1_simple_iron', Vector((0, d * .5 - .14, t * .5 + .009)), (X, Y, Z), (.22, .16, .022), bevel=.006)
    M.cyl('z1_simple_iron', (-.08, t * .5 + .04, d * .5 - .14), (.08, t * .5 + .04, d * .5 - .14), .028, segs=8)
    places = []
    for h in T.HatchZ:
        h0 = h - T.HatchL * .5
        # The hinge at (mid, LoftY - .03, h0 + .02); the plank's centre .63 north of it.
        places.append(Matrix.Translation(K.v((C.WalkX0 + C.WalkX1) * .5, C.LoftY - .03, h0 + .02 + T.HatchL * .5 - .02)))
    return [(ASSET, M.finish(), places)]


if __name__ == '__main__':
    import r1095_build
    r1095_build.run([build])
