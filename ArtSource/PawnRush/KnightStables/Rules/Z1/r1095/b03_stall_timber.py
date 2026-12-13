"""R1095 B03: the stall rows' timber frames (KnightStablesBuilder.StallRoof: eave beam, posts, rafters, the braces at
the rows' end posts where no A13 knee brace stands) in honey wood, each 1.5 cm proud of its grey-box piece (KSX_1).
One mesh in the section's frame, placed once.

    blender -b --factory-startup --python b03_stall_timber.py [-- --export 1 --preview 1]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r1095_common as K  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

ASSET = 'Z1_B03_stall_timber'
C, P = K.C, K.PROUD
ROWS = ((-1, C.InX0, [-C.DoorX, C.DoorX, -8.5, -13.5, -18.5, -23.5, -28.5, -33.5]),
        (1, C.InX1, [-3.5, -8.5, -13.5, -18.5, -23.5, -28.5]))      # KnightStablesBuilder.SouthBar's inner posts


def build():
    M = K.Mesh(ASSET, seed=103)
    for side, x0, inner in ROWS:
        back = C.BarZ0 + C.Wall if side < 0 else C.BarZ1 - C.Wall
        door = C.AisleZ0 if side < 0 else C.AisleZ1
        eave = door - side * C.StallRoofOver
        rise = (C.StallRoofBack - C.StallRoofEave) / abs(eave - back)

        def at(z):
            return C.StallRoofEave + rise * abs(eave - z)
        x1 = C.AisleEndX
        bz = door + side * .05
        top = at(bz) - C.StallRoofT * 1.15
        M.cbox('z1_simple_wood', x0, x1, top - .3, top, bz - .15, bz + .15, bevel=.03, proud=P)
        ends = [x0 + .15, x1 - .15]
        for x in inner + ends:
            M.cbox('z1_simple_wood', x - .125, x + .125, 0, top - .3, bz - .125, bz + .125, bevel=.03, proud=P)
            # KSX_1's iron plate and bolt where the post meets the eave beam, on the aisle's side (second pass).
            face = bz - side * (.15 + P + K.CHUNK)
            K.iron_plate(M, K.v(x, top - .15, face), Vector((0, -side, 0)), Vector((0, 0, 1)), size=.22, bolts=1)
            hi = (x, C.StallRoofBack - C.StallRoofT * 1.15 - .1, back)
            lo = (x, at(eave) - C.StallRoofT * 1.15 - .1, eave)
            M.slab('z1_simple_wood', hi, lo, .18, .2, bevel=.02, proud=P)
        # The braces at the end posts (the inner ones are A13's): 0.12 square, 0.75 long, 45 degrees about north.
        for x in ends:
            for s in (-1, 1):
                if not (x0 < x + s * .5 < x1):
                    continue
                cx, cy = x + s * .32, top - .62
                # Unity's Euler(0, 0, -s 45) turns the brace's long (y) axis to C# (s sin45, cos45, 0): up and away.
                d = Vector((s * math.sin(math.radians(45)), 0, math.cos(math.radians(45))))
                north = Vector((0, 1, 0))
                M.obox('z1_simple_wood', K.v(cx, cy, bz), (north, d.cross(north).normalized(), d),
                       (.12 + 2 * P, .12 + 2 * P, .75 + 2 * P), bevel=.02, ulong=2)
    return [(ASSET, M.finish(), [Matrix()])]


if __name__ == '__main__':
    import r1095_build
    r1095_build.run([build])
