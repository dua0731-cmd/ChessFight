"""R1095 B06: the loft's hay stacks (KnightStablesBuilder.WestWing 'KS loft hay stack W / W top / W cut / E / N', slate
blocks the bale courses stand on - their slate showed between the courses) as hay bodies, 2 cm proud of the blocks,
the west stack's 45-degree cut followed. Cut into closed 4 m pieces along the wing (KnightStablesDressing's cover test).
One mesh in the section's frame, placed once.

    blender -b --factory-startup --python b06_loft_hay.py [-- --export 1 --preview 1]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r1095_common as K  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

ASSET = 'Z1_B06_loft_hay'
C = K.C


def build():
    M = K.Mesh(ASSET, seed=106)
    H = 'z1_simple_hay'
    f, top, n = C.LoftY - C.LoftFloor, C.WingTop, C.WingZ1 - C.Wall
    # The west stack with its cut ("/" from the walkway at StackCutY up to StackCutX at the top).
    M.prism(H, [(C.InX0, f), (C.WalkX0, f), (C.WalkX0, C.StackCutY), (C.StackCutX, top), (C.InX0, top)],
            C.StackZ0, n, proud=.02, segment=4.0)
    box = [(C.WalkX1, f), (C.InX1, f), (C.InX1, top), (C.WalkX1, top)]
    M.prism(H, box, C.StackZ0, C.DoorZ0, proud=.02, segment=4.0)
    M.prism(H, box, C.DoorZ1, n, proud=.02, segment=4.0)
    M.prism(H, [(C.WalkX0, f), (C.WalkX1, f), (C.WalkX1, top), (C.WalkX0, top)], C.DoorZ1, n, proud=.02, segment=4.0)
    bales(M)
    return [(ASSET, M.finish(), [Matrix()])]


def bales(M):
    """Second pass (12-13): KSX_2's loft is stacked bales, not a mass - every face the walkway, the hay door or the yard
    sees gets a skin of bales 9 cm proud (K.bale_skin). The faces the stacks share with each other or the walls get none.
    The walkway's faces and the yard front (12-13, the user's picture: R1090's flat A01 courses over the stone wall
    "overlapped and looked odd") are B06's too now, bay by bay between the posts so no bale runs through a post: the
    walkway's faces between B04's loft posts, the yard front on B12's parapet between the front posts."""
    d = .02                                                   # the prisms' own proud
    lo, top, n = C.LoftY, C.WingTop, C.WingZ1 - C.Wall
    Bx, By, Bz = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))      # Blender: C# x, z, y

    def skin(origin, u, v, nrm, lu, lv, inside=None, **kw):
        K.bale_skin(M, K.v(*origin), u, v, nrm, lu, lv, inside=inside, **kw)
    def bays(z0, z1, posts, half=.2):
        cuts = [z for z in posts if z0 < z < z1]
        edges = [z0] + [e for z in cuts for e in (z - half, z + half)] + [z1]
        return [(a, b) for a, b in zip(edges[::2], edges[1::2]) if b - a > .4]
    inner = [z for z in C.WingTrussZ if C.StackZ0 < z < C.WingZ1 - C.Wall]
    # The walkway's faces: the west stack under its cut, the east stack south of the hay door's passage.
    for a, b in bays(C.StackZ0, C.DoorZ1, inner):
        skin((C.WalkX0 + d, lo, a), By, Bz, Bx, b - a, C.StackCutY - lo, out=.1, spread=.05, bevel=.08)
    for a, b in bays(C.StackZ0, C.DoorZ0, [z for z in inner if z < C.DoorZ0 or z > C.DoorZ1]):
        skin((C.WalkX1 - d, lo, a), By, Bz, -Bx, b - a, top - lo, out=.1, spread=.05, bevel=.08)
    yard(M)
    # The west stack: the cut, its top, its south end (cut at the corner).
    cut = Vector((C.StackCutX - C.WalkX0, 0, top - C.StackCutY))
    L = cut.length
    cut.normalize()
    nrm = Vector((cut.z, 0, -cut.x))
    skin((C.WalkX0 + nrm.x * d, C.StackCutY + nrm.z * d, C.StackZ0), By, cut, nrm, n - C.StackZ0, L)
    skin((C.InX0, top + d, C.StackZ0), By, Bx, Bz, n - C.StackZ0, C.StackCutX - C.InX0, detail=False)
    k = (C.StackCutX - C.WalkX0) / (top - C.StackCutY)

    def in_w(a, b):
        x, y = C.InX0 + a, lo + b
        return x <= C.WalkX0 and (y <= C.StackCutY or x <= C.WalkX0 + (y - C.StackCutY) * k)
    skin((C.InX0, lo, C.StackZ0 - d), Bx, Bz, -By, C.WalkX0 - C.InX0, top - lo, inside=in_w)
    # The east stacks: the tops, the south end and the end at the hay door.
    for z0, z1 in ((C.StackZ0, C.DoorZ0), (C.DoorZ1, n)):
        skin((C.WalkX1, top + d, z0), By, Bx, Bz, z1 - z0, C.InX1 - C.WalkX1, detail=False)
    skin((C.WalkX1, lo, C.StackZ0 - d), Bx, Bz, -By, C.InX1 - C.WalkX1, top - lo)
    skin((C.WalkX1, lo, C.DoorZ0 + d), Bx, Bz, By, C.InX1 - C.WalkX1, top - lo)
    # The north block's face across the walkway's end and the east stack's second part at the hay door, and the north
    # block's top.
    skin((C.WalkX0, lo, C.DoorZ1 - d), Bx, Bz, -By, C.InX1 - C.WalkX0, top - lo)
    skin((C.WalkX0, top + d, C.DoorZ1), By, Bx, Bz, n - C.DoorZ1, C.WalkX1 - C.WalkX0, detail=False)



def yard(M):
    """The yard front over B12's parapet (KSX_2): three courses of bales in every bay, standing on the cap rail up to the
    wing's top, their faces 6 to 10 cm out of the stone wall (behind the parapet's face and the posts'), each a little
    longer or shorter, out or in, and turned a degree or two; the top course uneven in height, a bale missing here and
    there. Behind them a dark board (planks) on the stone face: what shows between the bales is shadow, not the wall."""
    r = M.rng
    y0 = C.LoftY + .04 + K.PARAPET + K.CAP
    rows = 3
    hh = (C.WingTop + .04 - y0) / rows
    up = Vector((0, 0, 1))
    for z0, z1 in K.yard_bays():
        M.cbox('z1_simple_wood_in', C.WestX1 + .005, C.WestX1 + .03, y0 - .02, C.WingTop + .02, z0 - .02, z1 + .02, bevel=0)
        for j in range(rows):
            a = z0 - r.uniform(0, 1.2) * (j % 2 + .5)
            while a < z1:
                L = 1.25 * r.uniform(.8, 1.2)
                a0, a1 = max(a, z0), min(a + L, z1)
                a += L
                if a1 - a0 < .35 or j == rows - 1 and r.random() < .2:
                    continue
                h = hh - .035 + (r.uniform(-.08, .04) if j == rows - 1 else r.uniform(-.03, .01))
                front = C.WestX1 + r.uniform(.07, .24)
                depth = .45
                turn = r.uniform(-.05, .05)
                u = Vector((0, math.cos(turn), 0)) + Vector((math.sin(turn), 0, 0))          # along z (Blender y)
                n = up.cross(u).normalized() * -1 if up.cross(u).x < 0 else up.cross(u).normalized()
                c = K.v(front - depth * .5, y0 + j * hh + h * .5, (a0 + a1) * .5)
                K.straw_bale(M, c, (u, up, n), ((a1 - a0) - .035, h, depth), R=.08, back=False, bottom=False,
                             strands=14)


if __name__ == '__main__':
    import r1095_build
    r1095_build.run([build])
