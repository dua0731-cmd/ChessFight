"""Royal portrait gallery G8: the portraits hung on the hall's long walls (pg-floor, 2026-12-12, R1094 split).

    blender -b --factory-startup --python pg_g8_salon.py -- [stills] [export]

The grey box (PortraitGalleryBuilder.WallPictures): sixteen "PG gallery portrait" canvases with four "... frame" bars
each, on the side walls' faces (x -10 / 10), facing the hall:
  - seven small ones, canvas 2.4 x 3 m, centre 5.2 m up: west z 11, 21, 29, 37; east z 11, 21, 29 (over the workshop's
    frame doors and the store's wall);
  - nine big ones, canvas 4 x 5 m, centre 6 m up: west z 54, 64, 92, 120, 150; east z 86, 96, 140, 152.
The places are kept (the user's split, 12-12: "회색 상자 자리 그대로"): each canvas keeps the grey one's centre and size,
the frame goes round it. All are clear of pg-shell's pilasters (+-1.25 m round their centres) and stand on the long
walls' cloth (x +-9.90, pg-shell since 12-13; the wainscot tops at 1.2 m, the cornice's foot at 23.18 m).

Frames (G0 / G1, the user-confirmed ones): the big ones in the user's gilt frame (test_src/pg_user_frame_1212.glb, as the
standing portraits and the carried frames - pg_g1_standing_portraits.frame_gilt), the small ones in the A03 moulding
frame with its scroll corners (pg_parts.gilt_frame, as stills/g0/parts/frame_plain_compare.png). Both are pressed to
FRAME_DEEP from the wall so they hang flat on it. The paintings are the canvas atlas's portraits (pg_canvas), never the
new king (G5's) or the equestrian king (G7's north wall).

Slots: gold, canvas. One model in the section's frame (Models/G8/pg_g8_salon.fbx), hung by
PortraitGalleryDressing.Floor.cs (covers "PG gallery portrait" and "PG gallery portrait frame"). Pictures only: the grey
ones have no collider.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k                          # noqa: E402
import pg_canvas                            # noqa: E402
import pg_parts as pp                       # noqa: E402
import pg_g1_standing_portraits as sp       # noqa: E402

WALL_IN = 9.90                              # the cloth's face (pg-shell INSET 0.10, 12-13: 10 cm off the grey face)
FRAME_DEEP = .16                            # a frame's depth off the wall
SMALL = (2.4, 3.0, 5.2)                     # canvas w, h, centre height
BIG = (4.0, 5.0, 6.0)
# (side, z, size, painting): side -1 = the west wall (facing +x), +1 = the east wall (facing -x)
PLACES = [
    (-1, 11.0, SMALL, "queen"), (-1, 21.0, SMALL, "bishop"), (-1, 29.0, SMALL, "knight"), (-1, 37.0, SMALL, "rook"),
    (+1, 11.0, SMALL, "king_throne"), (+1, 21.0, SMALL, "crown"), (+1, 29.0, SMALL, "queen"),
    (-1, 54.0, BIG, "king_throne"), (-1, 64.0, BIG, "knight"), (-1, 92.0, BIG, "queen"), (-1, 120.0, BIG, "bishop"),
    (-1, 150.0, BIG, "rook"),
    (+1, 86.0, BIG, "crown"), (+1, 96.0, BIG, "bishop"), (+1, 140.0, BIG, "king_throne"), (+1, 152.0, BIG, "knight"),
]
BIG_ORN = 3.5                               # the user's frame's carving scale round a 4 x 5 canvas (carried 2.0,
                                            # standing 4.5): about 4.9 m across, clear of the pilasters' shafts (+-0.8 m)
BIG_TRIS = 6000


def _press(ob, deep):
    """Squash a frame made facing -y (its back at max y) to `deep` from its back; returns the back's y."""
    ys = [v.co.y for v in ob.data.vertices]
    back, front = max(ys), min(ys)
    s = deep / max(1e-6, back - front)
    for v in ob.data.vertices:
        v.co.y = back - (back - v.co.y) * s
    return back


def _canvas(w, h, picture, y, col, name):
    """The painting over the opening (w x h, centred on x 0, z 0), facing -y, at y."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    hw, hh = w / 2 + .03, h / 2 + .03
    f = bm.faces.new([bm.verts.new((x, y, z)) for x, z in ((-hw, -hh), (hw, -hh), (hw, hh), (-hw, hh))])
    f.normal_update()
    if f.normal.y > 0:
        f.normal_flip()
    for l in f.loops:
        s, t = (l.vert.co.x + hw) / (2 * hw), (l.vert.co.z + hh) / (2 * hh)
        l[uv].uv = pg_canvas.uv(picture, hw / hh, s, t)
    return k.new_object(name, bm, col, slots=("canvas",))


def big_frame(w, h):
    """The user's gilt frame round a w x h opening, centred on (0, 0) in xz, facing -y; (frame, back y)."""
    sp.CANVAS_W, sp.CANVAS_H, sp.ORN, sp.LEDGE, sp.TARGET_TRIS = w, h, BIG_ORN, 0.0, BIG_TRIS
    ob, z0, z1, _, _ = sp.frame_gilt()
    mid = (z0 + z1) / 2
    for v in ob.data.vertices:
        v.co.z -= mid
    back = _press(ob, FRAME_DEEP)
    return ob, back


def small_frame(w, h, col):
    """The A03 moulding frame (scroll corners) round a w x h opening, centred, facing -y; (frame, back y)."""
    ob = pp.gilt_frame("small frame", w, h, rail=.22, depth=.12, corners="scroll", canvas=False, collection=col)
    k.apply_modifiers(ob)
    back = _press(ob, FRAME_DEEP)
    return ob, back


def place(ob, side, z_along, centre_up, back):
    """From the local frame (facing -y, back at y = back, opening centred on 0) onto the wall."""
    turn = Matrix.Rotation(math.pi / 2 if side < 0 else -math.pi / 2, 4, "Z")   # -y -> +x (west) / -x (east)
    ob.data.transform(Matrix.Translation((0, -back, 0)))                       # the back onto y 0
    ob.data.transform(turn)
    ob.location = (side * WALL_IN, z_along, centre_up)


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new("PG G8 salon")
    bpy.context.scene.collection.children.link(col)
    protos = {}
    for size in (SMALL, BIG):
        w, h, _ = size
        if size is BIG:
            fr, back = big_frame(w, h)
            for c in list(fr.users_collection):
                c.objects.unlink(fr)
            col.objects.link(fr)
        else:
            fr, back = small_frame(w, h, col)
        protos[size] = (fr, back)
    made = []
    for i, (side, z, size, picture) in enumerate(PLACES):
        w, h, up = size
        fr, back = protos[size]
        ob = fr.copy()
        ob.data = fr.data.copy()
        ob.name = "PG salon frame %d" % (i + 1)
        col.objects.link(ob)
        place(ob, side, z, up, back)
        cv = _canvas(w, h, picture, back - FRAME_DEEP * .35, col, "PG salon canvas %d" % (i + 1))
        place(cv, side, z, up, back)
        made += [ob, cv]
    for fr, _ in protos.values():
        bpy.data.objects.remove(fr)
    for ob in made:
        if ob.name.startswith("PG salon frame"):
            k.surface_uvs(ob)
    bpy.context.view_layer.update()
    for ob in made[:2] + made[14:16]:
        ws = [ob.matrix_world @ v.co for v in ob.data.vertices]
        print("%s x %.2f .. %.2f, z %.2f .. %.2f, up %.2f .. %.2f" % (ob.name, min(p.x for p in ws), max(p.x for p in ws),
              min(p.y for p in ws), max(p.y for p in ws), min(p.z for p in ws), max(p.z for p in ws)))
    print("TRIS salon %d" % k.tris(made))
    return col, made


def stills():
    out = os.path.join(HERE, "stills", "g8")
    bm = bmesh.new()
    for s in (-1, 1):                                      # the long walls' cloth, 0 .. 24 m, z 8 .. 160 (still only)
        r = bmesh.ops.create_cube(bm, size=1.0)
        for v in r["verts"]:
            v.co = Vector((s * (WALL_IN + .25) + v.co.x * .5, 84 + v.co.y * 152, 12 + v.co.z * 24))
    walls = k.new_object("cloth walls (still)", bm, None, slots=("fabric",))
    k.surface_uvs(walls)
    bm = bmesh.new()
    r = bmesh.ops.create_cube(bm, size=1.0)
    for v in r["verts"]:
        v.co = Vector((v.co.x * 20, 84 + v.co.y * 152, -.05 + v.co.z * .1))
    k.new_object("floor (still)", bm, None, slots=("floor_border",))
    k.preview_materials()
    pg_canvas.canvas_material_preview()
    sc, cam = k.still_setup(1200, 900, lens=35)
    shots = (("pg_g8_salon_v1_big", (-9.9, 54.0, 6.0), 90, 4, 10.5, os.path.join(out, "ref", "pg_g8_ref_A03a_large_frame.png")),
             ("pg_g8_salon_v1_small", (-9.9, 21.0, 5.2), 90, 4, 6.5, os.path.join(out, "ref", "pg_g8_ref_A03b_medium_frame.png")),
             ("pg_g8_salon_v1_west", (-9.9, 36.0, 6.0), 135, 4, 22.0, None),
             ("pg_g8_salon_v1_east", (9.9, 108.0, 6.0), -145, 4, 21.0, None))
    for name, target, yaw, pitch, dist, ref in shots:
        k.aim(cam, target, yaw, pitch, dist)
        sc.render.filepath = os.path.join(out, name + ".png")
        bpy.ops.render.render(write_still=True)
        if ref:
            k.compare(ref, sc.render.filepath, os.path.join(out, name + "_cmp.png"))
    print("STILLS", out)


def main(args):
    col, made = build()
    if "stills" in args:
        stills()
    if "export" in args:
        __import__("pg_lighten").lighten(col.name, 3.0)   # lightening (pg-shell 12-13): see pg_lighten.py
        k.export(col.name, "pg_g8_salon", "G8")


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
