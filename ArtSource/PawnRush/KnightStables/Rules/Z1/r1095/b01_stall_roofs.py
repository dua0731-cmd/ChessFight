"""R1095 B01: the stall rows' two lean-to roofs (KnightStablesBuilder.StallRoof's 'KS stall roof S / N' slabs) as slate
courses on boarding (KSX_1). One mesh in the section's frame, placed once.

    blender -b --factory-startup --python b01_stall_roofs.py [-- --export 1 --preview 1]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r1095_common as K  # noqa: E402
from mathutils import Matrix  # noqa: E402

ASSET = 'Z1_B01_stall_roofs'
C = K.C


def roof_numbers(side):
    back = C.BarZ0 + C.Wall if side < 0 else C.BarZ1 - C.Wall
    door = C.AisleZ0 if side < 0 else C.AisleZ1
    eave = door - side * C.StallRoofOver
    return back, door, eave


def build():
    M = K.Mesh(ASSET, seed=101)
    rows = []
    # The north roof starts at the hay stair wall's east face (WestX1), not at InX1: the wall is only InX1..WestX1 thick,
    # so a roof from InX1 ran through it and its verge stood out on the stair's side (12-13, the user in Unity: "계단 쪽
    # 벽이랑 기와랑 겹쳐있어").
    for side, x0 in ((-1, C.InX0), (1, C.WestX1)):
        back, door, eave = roof_numbers(side)
        x1, xm = C.AisleEndX, (x0 + C.AisleEndX) * .5
        rows.append(K.slate_roof(M, (xm, C.StallRoofBack, back), (xm, C.StallRoofEave, eave), x1 - x0, C.StallRoofT))
    print('B01 slate courses per roof:', rows)
    return [(ASSET, M.finish(), [Matrix()])]


if __name__ == '__main__':
    import r1095_build
    r1095_build.run([build])
