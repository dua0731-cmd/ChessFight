"""R1095 B05: the plank walls (KnightStablesBuilder 'Block's in slate): the stall partitions (12), the door passage's
walls through the south stalls (2), the walls of the stalls under the loft's hatches (4 each). Upright dark planks with
a honey top rail (KSX_1's stall walls), the grey-box wall 1.5 cm inside. Four assets, one per size, placed by rule.

    blender -b --factory-startup --python b05_plank_walls.py [-- --export 1 --preview 1]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r1095_common as K  # noqa: E402
from mathutils import Matrix  # noqa: E402

C, T = K.C, K.T
PART_S = [-33.5, -28.5, -23.5, -18.5, -13.5, -8.5]      # KnightStablesBuilder.SouthBar
PART_N = [-28.5, -23.5, -18.5, -13.5, -8.5, -3.5]


def at(x, y, z, along_z):
    """The place: bottom centre at C# (x, y, z), the wall's length along C# x, or along C# z when `along_z`."""
    m = Matrix.Translation(K.v(x, y, z))
    return m @ Matrix.Rotation(math.pi / 2, 4, 'Z') if along_z else m


def wall(name, length, height, thick, places, seed, top_rail=True):
    M = K.Mesh(name, seed=seed)
    K.plank_wall(M, length, height, thick, top_rail=top_rail)
    return (name, M.finish(), places)


def build():
    W, out = C.Wall, []
    s0, s1 = C.BarZ0 + W, C.AisleZ0 - .2
    n0, n1 = C.AisleZ1 + .2, C.BarZ1 - W
    places = [at(x, 0, (s0 + s1) * .5, True) for x in PART_S] + [at(x, 0, (n0 + n1) * .5, True) for x in PART_N]
    out.append(wall('Z1_B05a_stall_partition', s1 - s0, 2.6, .2, places, 1051))
    p0, p1 = C.BarZ0 + W, C.AisleZ0
    places = [at(-C.DoorX - .1, 0, (p0 + p1) * .5, True), at(C.DoorX + .1, 0, (p0 + p1) * .5, True)]
    out.append(wall('Z1_B05b_door_passage_wall', p1 - p0, 3.0, .2, places, 1052))
    roof = C.LoftY - C.LoftFloor
    side, end = [], []
    for h in T.HatchZ:
        z0, z1 = h - C.PitHalf, h + C.PitHalf
        side += [at(C.PitX0 - .1, 0, h, True), at(C.PitX1 + .1, 0, h, True)]
        end += [at((C.PitX0 + C.PitX1) * .5, 0, z0 - .1, False), at((C.PitX0 + C.PitX1) * .5, 0, z1 + .1, False)]
    out.append(wall('Z1_B05c_pit_wall_side', 2 * C.PitHalf + .4, roof, .2, side, 1053, top_rail=False))
    out.append(wall('Z1_B05d_pit_wall_end', C.PitX1 - C.PitX0, roof, .2, end, 1054, top_rail=False))
    return out


if __name__ == '__main__':
    import r1095_build
    r1095_build.run([build])
