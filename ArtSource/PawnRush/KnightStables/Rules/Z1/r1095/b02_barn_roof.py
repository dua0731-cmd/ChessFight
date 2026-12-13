"""R1095 B02: the west wing's barn roof (KnightStablesBuilder.WingBarn's 'KS west wing roof W / E' slabs) as slate
courses on boarding, and a ridge (KSX_2). One mesh in the section's frame, placed once.

    blender -b --factory-startup --python b02_barn_roof.py [-- --export 1 --preview 1]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r1095_common as K  # noqa: E402
from mathutils import Matrix  # noqa: E402

ASSET = 'Z1_B02_barn_roof'
C = K.C


def build():
    M = K.Mesh(ASSET, seed=102)
    mid, half = (C.WestX0 + C.WestX1) * .5, (C.WestX1 - C.WestX0) * .5
    k = (C.WingRidge - C.WingEave) / half
    z0, z1 = C.WingZ0 - C.WingOver, C.WingZ1 + C.WingOver
    zm, length = (z0 + z1) * .5, z1 - z0
    rows = []
    for s in (-1, 1):
        edge = mid + s * (half + C.WingOver)
        at = C.WingRidge - k * abs(edge - mid)
        rows.append(K.slate_roof(M, (edge, at, zm), (mid, C.WingRidge, zm), length, C.WingRoofT))
    # The ridge: a roll of dark slate along the top and a cap board either side over the last courses.
    top = C.WingRidge + K.PROUD + .05
    M.cyl('z1_r1095_slate', (mid, top + .02, z0 - .06), (mid, top + .02, z1 + .06), .11, segs=10)
    import math
    from mathutils import Vector
    ang = math.atan(k)
    caps = []
    for s in (-1, 1):
        b = Vector((-s * math.cos(ang), 0, math.sin(ang)))          # up the slope to the ridge
        c = Vector((s * math.sin(ang), 0, math.cos(ang)))           # out of the roof
        a = b.cross(c)
        n = max(1, round((length + .1) / .6))
        step = (length + .1) / n
        for i in range(n):
            z = z0 - .05 + (i + .5) * step
            caps.append((K.v(mid + s * math.cos(ang) * .17, top - .015 - math.sin(ang) * .17, z), a, b, c,
                         step - .025, .40, .085, M.rng.randrange(8), M.rng.random() < .5))
    M.slates(caps)
    print('B02 slate courses per side:', rows)
    return [(ASSET, M.finish(), [Matrix()])]


if __name__ == '__main__':
    import r1095_build
    r1095_build.run([build])
