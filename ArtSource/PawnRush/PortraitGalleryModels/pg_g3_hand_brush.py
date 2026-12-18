"""G3 the restorer's brush, at a hand's size (R1083, 2026-12-16): out to Unity as G3/pg_g3_hand_brush.

    blender -b --factory-startup --python pg_g3_hand_brush.py

The user, of the restorer painting with the 3.2 m long brush (pg_g3_long_brush, a 30 cm head): "붓을 칠 할 때 또 붓이
너무 커서 이질감이 느껴지고 붓을 칠하는 동작 실제 손 위치". This one is a long-handled sash brush a painter on a scaffold
would use: an ash handle, a brass ferrule and a flat head 7.5 cm wide, its tip dipped blue. She holds it in both
hands; PortraitGalleryDressing.MotionAir.cs places it every frame (on her shoulder as she walks, into the bucket at the
plank's end, out over the edge for the strokes) and puts her hands on it.

The brush about its bristles' tip (the origin): the handle up Blender +Z (Unity +Y) to LENGTH, the head's width along
Blender X. Slots wood, brass, ivory (the bristles) and paint (the dipped tip, its own object "... #276FE7": the dressing
colours it).

R1083 12-16, again (the user: "붓이 좀 긴 것도 있고 페인트를 바르는게 좀 어색해"): 1.63 m -> 0.8 m, an easel painter's
long brush: she paints the work canvas standing at the plank's edge in front of her (pg_g3_work_canvas) and carries
the brush upright in her right hand as she walks.
"""
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k  # noqa: E402

LENGTH = .8        # m, tip to the handle's end (MotionAir.BrushLength)
HEAD = .085        # the bristles' length
FERRULE = .05


def rod(bm, a, b, r0, r1, sides, mat_index):
    a, b = Vector(a), Vector(b)
    d = b - a
    geom = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=sides, radius1=r0, radius2=r1, depth=d.length)
    vs = geom["verts"]
    rot = d.to_track_quat("Z", "Y").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation((a + b) / 2) @ rot, verts=vs)
    for f in {f for v in vs for f in v.link_faces}:
        f.material_index = mat_index
        f.smooth = True


def block(bm, z0, z1, w0, t0, w1, t1, mat_index):
    """A flat block from z0 to z1, w x t at the bottom tapering to w1 x t1 at the top."""
    geom = bmesh.ops.create_cube(bm, size=1.0)
    vs = geom["verts"]
    for v in vs:
        top = v.co.z > 0
        w, t = (w1, t1) if top else (w0, t0)
        v.co = Vector((v.co.x * w, v.co.y * t, z1 if top else z0))
    for f in {f for v in vs for f in v.link_faces}:
        f.material_index = mat_index


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new("hand brush")
    bpy.context.scene.collection.children.link(col)

    bm = bmesh.new()
    block(bm, .028, HEAD, .072, .016, .075, .024, 2)                          # the bristles above the dipped tip
    block(bm, HEAD, HEAD + FERRULE, .08, .028, .05, .03, 1)                   # the ferrule, flat to round
    rod(bm, (0, 0, HEAD + FERRULE - .005), (0, 0, LENGTH - .03), .013, .016, 10, 0)   # the handle
    rod(bm, (0, 0, LENGTH - .035), (0, 0, LENGTH), .018, .012, 10, 0)        # its rounded end
    ob = k.new_object("pg_g3_hand_brush", bm, col, ("wood", "brass", "ivory"))
    k.surface_uvs(ob)

    tip = bmesh.new()
    block(tip, 0.0, .03, .066, .008, .072, .016, 0)                           # the tip, wet with blue
    tob = k.new_object("pg_g3_hand_brush tip #276FE7", tip, col, ("paint",))
    k.surface_uvs(tob)

    tris = sum(len(p.vertices) - 2 for o in (ob, tob) for p in o.data.polygons)
    print("[pg_g3_hand_brush] tris", tris)
    k.export("hand brush", "pg_g3_hand_brush", "G3")


main()
