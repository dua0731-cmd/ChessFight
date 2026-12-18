"""G5 the crews' hook pole (R1083, 2026-12-16): out to Unity as G5/pg_g5_hook_pole.

    blender -b --factory-startup --python pg_g5_hook_pole.py

The user, of the hanging crews' workers holding their hands up at nothing ("그냥 만세 하는 느낌이야 ... 목적과 역할을
부여해 더 실사 적인 애니메이션을 만들어"): the boards they move are 2 m above their cradle, out of a chibi arm's reach, so
each worker works one with a hook pole - hooks the board's near edge, heaves it up off the beam, guides it over and lays
it in its next slot (PortraitGalleryDressing.MotionAir.cs places the pole and the hands on it every frame). The same
tool as the store keeper's (an iron hook on an ash shaft).

The pole about its own foot: the shaft up Blender +Z (Unity +Y) to the hook's root at LENGTH, the hook's prong bent
toward Blender +X, an iron shoe at the foot. Slots wood and iron.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k  # noqa: E402

LENGTH = 1.9       # m, foot to the hook's root (MotionAir.PoleLength): its foot clears the cradle floor
R = .021


def rod(bm, a, b, r, sides, mat_index):
    a, b = Vector(a), Vector(b)
    d = b - a
    geom = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=sides, radius1=r, radius2=r, depth=d.length)
    vs = geom["verts"]
    rot = d.to_track_quat("Z", "Y").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation((a + b) / 2) @ rot, verts=vs)
    for f in {f for v in vs for f in v.link_faces}:
        f.material_index = mat_index
        f.smooth = True


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new("hook pole")
    bpy.context.scene.collection.children.link(col)
    bm = bmesh.new()
    rod(bm, (0, 0, .02), (0, 0, LENGTH), R, 12, 0)                     # the shaft
    rod(bm, (0, 0, 0), (0, 0, .09), R + .005, 12, 1)                    # the shoe
    rod(bm, (0, 0, LENGTH - .1), (0, 0, LENGTH + .02), R + .006, 12, 1)   # the hook's collar
    rod(bm, (0, 0, LENGTH), (0, 0, LENGTH + .2), .011, 8, 1)             # the straight point
    a = Vector((0, 0, LENGTH + .04))
    rod(bm, a, a + Vector((.13, 0, .05)), .011, 8, 1)                    # the prong, out
    b = a + Vector((.13, 0, .05))
    rod(bm, b, b + Vector((.015, 0, -.07)), .010, 8, 1)                 # and turned down: the hook
    ob = k.new_object("pg_g5_hook_pole", bm, col, ("wood", "iron"))
    k.surface_uvs(ob)
    print("[pg_g5_hook_pole] tris", sum(len(p.vertices) - 2 for p in ob.data.polygons))
    k.export("hook pole", "pg_g5_hook_pole", "G5")


main()
