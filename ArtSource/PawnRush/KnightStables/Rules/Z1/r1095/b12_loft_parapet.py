"""R1095 B12 (12-13, the user's picture of the loft's yard face: "더미랑 벽이랑 겹쳐져서 이상해 보여"): KSX_2's plank
parapet along the west wing's yard front. Five honey-yellow planks with dark joints between them and a cap rail, from
the gallery beam (B04) up K.PARAPET + K.CAP, in every bay between the front posts (K.yard_bays: A12's hay door frame
left out), standing in front of the stone wall's face (x WestX1) and behind the posts' faces; an iron plate and bolts
on every front post at the parapet's middle. B06's bales stand on the cap rail, behind it, up to the wing's top.
Visual only: the stone wall (KS west wing wall E) is the judgment, as before.

    blender -b --factory-startup --python b12_loft_parapet.py [-- --export 1 --preview 1]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r1095_common as K  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

ASSET = 'Z1_B12_loft_parapet'
C = K.C
PLANK = 'z1_r1095_parapet'


def build():
    M = K.Mesh(ASSET, seed=112, chunk=0)             # sizes below are already the chunky ones
    x0 = C.WestX1 + .02                              # the planks' back, just off the stone face
    base = C.LoftY + .04                             # on B04's gallery beam (its top: LoftY + 0.035)
    n, gap = 5, .035
    h = (K.PARAPET - (n - 1) * gap) / n
    for z0, z1 in K.yard_bays():
        zc, L = (z0 + z1) * .5, z1 - z0 + .06        # the planks run 3 cm into the posts either side
        for i in range(n):
            t = .16 + M.rng.uniform(-.012, .012)
            y = base + i * (h + gap)
            M.cbox(PLANK, x0, x0 + t, y, y + h, zc - L * .5, zc + L * .5, bevel=.03)
        top = base + K.PARAPET
        M.cbox('z1_simple_wood', x0 - .04, x0 + .26, top, top + K.CAP, zc - L * .5, zc + L * .5, bevel=.045)
    # KSX_2's plates on the posts, halfway up the parapet (B04 has them at the gallery beam and under the eave).
    face = C.WestX1 + .12 + .16 + K.PROUD + K.CHUNK
    door0, door1 = (C.DoorZ0 + C.DoorZ1) * .5 - 3.25, (C.DoorZ0 + C.DoorZ1) * .5 + 3.25
    for z in C.WingTrussZ:
        if not door0 - .2 < z < door1 + .2:
            K.iron_plate(M, K.v(face, base + K.PARAPET * .5, z), Vector((1, 0, 0)), Vector((0, 0, 1)), size=.24, bolts=2)
    return [(ASSET, M.finish(), [Matrix()])]


if __name__ == '__main__':
    import r1095_build
    r1095_build.run([build])
