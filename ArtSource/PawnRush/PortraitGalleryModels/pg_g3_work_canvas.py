"""G3 the canvas the restorer works on (R1083, 2026-12-16): out to Unity as G3/pg_g3_work_canvas_a and _b.

    blender -b --factory-startup --python pg_g3_work_canvas.py

The user: "이제 모든 기물 애니메이션을 자기가 무슨 역할을 하는 지 알 수 있게 다듬어" - and of the restorer, "붓을 칠하는
동작 실제 손 위치". The portrait under the bridge hangs 1.9 m below the plank she walks, out of reach of a brush at a hand's
size, so her strokes went into the air. Now a small canvas hangs on two iron hooks from the plank's north edge at each
end, beside her bucket, half painted (bare primed canvas on one side, the painting coming in from the other), and her
strokes land on it. PortraitGalleryDressing.MotionAir.cs puts one at each end of the seesaw plank (visible only: no
collider, outside the plank where nobody walks).

R1083 12-16 (the user, again: "붓을 칠하는 과정이 자연스럽지 않아 붓이 좀 긴 것도 있고 페인트를 바르는게 좀 어색해"):
hung under the plank's edge it made her bend and reach down with a long brush. Now it stands up at the edge on a small
easel clamped to the plank, its face toward her at chest height, a little out past the edge (still outside where
anyone walks), and she paints it in front of her with a 0.8 m brush (pg_g3_hand_brush).

The model about the plank's top outer edge (the origin), the plank toward Blender +Y: the canvas's face toward +Y (her),
OUT beyond the edge, its bottom LIFT over the plank's top; two wood uprights behind it on two iron arms over the plank's
top, strapped down its face and under it. Slots wood (the easel, the stretcher), iron (the clamp), canvas (the painted
part: the atlas's painting, pg_canvas) and ivory (the bare part, primed).
"""
import os
import sys

import bmesh
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k  # noqa: E402
import pg_canvas  # noqa: E402

W, H = .62, .46          # the canvas
LIFT = .55               # its bottom over the plank's top
OUT = .3                 # its face out beyond the plank's edge
DEPTH = .028             # the stretcher's depth
PLANK = .2               # the plank's thickness (the clamp goes under it)
POST_X = .2              # the easel's uprights either side of the middle
BARE = .4                # the share of the width still bare (the left, seen from the front)
FACE_Y = -OUT            # where the face is (MotionAir.WorkCanvasOut: the brush's tip just off it)

VARIANTS = {"a": "queen", "b": "crown"}


def box(bm, x0, x1, y0, y1, z0, z1, mat):
    geom = bmesh.ops.create_cube(bm, size=1.0)
    vs = geom["verts"]
    for v in vs:
        v.co = Vector((x1 if v.co.x > 0 else x0, y1 if v.co.y > 0 else y0, z1 if v.co.z > 0 else z0))
    for f in {f for v in vs for f in v.link_faces}:
        f.material_index = mat


def make(variant, picture):
    col = bpy.data.collections.new("work canvas " + variant)
    bpy.context.scene.collection.children.link(col)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    z0, z1 = LIFT, LIFT + H
    y_face, y_back = FACE_Y, FACE_Y - DEPTH
    # the stretcher: four bars round the back of the face, a little proud of it at the edges (the canvas wraps them)
    bar = .035
    box(bm, -W / 2, W / 2, y_back, y_face - .004, z1 - bar, z1, 0)
    box(bm, -W / 2, W / 2, y_back, y_face - .004, z0, z0 + bar, 0)
    box(bm, -W / 2, -W / 2 + bar, y_back, y_face - .004, z0 + bar, z1 - bar, 0)
    box(bm, W / 2 - bar, W / 2, y_back, y_face - .004, z0 + bar, z1 - bar, 0)
    box(bm, -.02, .02, y_back, y_face - .006, z0 + bar, z1 - bar, 0)                   # the middle brace
    # the face, toward +Y (her): bare primed canvas on the left as she sees it (+X), the painting on the right
    split = W / 2 - BARE * W
    aspect = W / H
    for xa, xb, name in ((split, W / 2, None), (-W / 2, split, picture)):
        vs = [bm.verts.new((xa, y_face, z0)), bm.verts.new((xb, y_face, z0)),
              bm.verts.new((xb, y_face, z1)), bm.verts.new((xa, y_face, z1))]
        f = bm.faces.new(vs)
        f.material_index = 2 if name else 3
        if f.normal.y < 0:
            f.normal_flip()
        if name is None:
            continue
        for loop in f.loops:
            s = (W / 2 - loop.vert.co.x) / W
            t = (loop.vert.co.z - z0) / H
            loop[uvl].uv = pg_canvas.uv(name, aspect, s, t)
    # the easel: two uprights behind the stretcher from under the plank's edge to over the canvas, a ledge under it
    post = .045
    yb0, yb1 = y_back - post, y_back
    for px in (-POST_X, POST_X):
        box(bm, px - post / 2, px + post / 2, yb0, yb1, -PLANK - .02, z1 + .06, 0)
        box(bm, px - .016, px + .016, yb1 - .012, y_face + .01, z0 - .02, z0 - .006, 1)   # a shoe under the canvas
        # the clamp: an iron arm from the upright over the plank's top, down its face and a lip under it
        box(bm, px - .016, px + .016, yb0, .075, -.004, .006, 1)                            # over the top
        box(bm, px - .016, px + .016, -.012, 0.0, -PLANK - .012, .006, 1)                 # down the plank's face
        box(bm, px - .016, px + .016, -.012, .06, -PLANK - .012, -PLANK - .002, 1)        # its lip under the plank
        box(bm, px - .016, px + .016, yb0, -.012, -PLANK - .02, -PLANK - .006, 1)         # the foot back to the upright
    box(bm, -W / 2 - .03, W / 2 + .03, y_back - .01, y_face + .03, z0 - .045, z0 - .02, 0)   # the ledge
    box(bm, -POST_X, POST_X, yb0, yb1, z1 + .02, z1 + .05, 0)                               # the cross bar on top
    ob = k.new_object("pg_g3_work_canvas_" + variant, bm, col, ("wood", "iron", "canvas", "ivory"))
    k.surface_uvs(ob)
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    print("[pg_g3_work_canvas] %s (%s) tris %d" % (variant, picture, tris))
    k.export(col.name, "pg_g3_work_canvas_" + variant, "G3")


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for v, picture in VARIANTS.items():
        make(v, picture)


main()
