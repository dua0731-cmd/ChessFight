"""Royal portrait gallery G1: the unpacked empty frames leaning by the side walls (pg-floor, 2026-12-12).

    blender -b --factory-startup --python pg_g1_leaning_frames.py -- [stills] [export]

The grey box (PortraitGalleryBuilder.Workshop): "PG leaning frame", two gilt pictures 2.4 x 1.8 m at x -9.4 and 9.4,
z 9.5, against the side walls just inside the hall's south wall. Here each is a pair of the user's gilt frame (the one
the carried frames and the standing portraits use; pg_g1_standing_portraits.frame_gilt), empty - just unpacked: a big
one leaning on the wall, a smaller one leaning on it. Both stand off the wall's face by 0.45 m at most (the hall wall's
wainscot), never past the grey box's x 9.35 into the floor; decoration only, no collider.

Slot: gold. One model in the section's frame (Models/g1/pg_g1_leaning_frames.fbx); PortraitGalleryDressing.Floor.cs
covers the two "PG leaning frame" pictures.
"""
import math, os, sys
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k                       # noqa: E402
import pg_top_lighten  # noqa: E402  (12-13: pg-top's lightening, pg_top_lighten.LIGHT, applied at k.export)
pg_top_lighten.install(k)
import pg_g1_standing_portraits as sp    # noqa: E402

WALL_X = 10.0                            # the hall's side walls' faces (PortraitGalleryBuilder.HallX)
OFF = .45                                # the frames' top rests this far out of the wall's face (over the wainscot)
Z_MID = 9.5
# (hole w, hole h, ORN, lean degrees, along z, how far out of the wall at the top, tris)
FRAMES = ((2.0, 1.3, 2.4, 11, .05, OFF, 9000), (1.2, .85, 1.7, 16, .85, OFF + .3, 7000))   # rails as chunky as the carried frames'


def frame(w, h, orn, tris):
    sp.CANVAS_W, sp.CANVAS_H, sp.ORN, sp.LEDGE, sp.TARGET_TRIS = w, h, orn, 0.0, tris
    ob, *_ = sp.frame_gilt()
    return ob


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new("PG leaning frames")
    bpy.context.scene.collection.children.link(col)
    protos = [frame(w, h, o, t) for w, h, o, _, _, _, t in FRAMES]
    made = []
    for side in (-1, 1):
        for i, (proto, (w, h, o, lean, dz, top_out, _)) in enumerate(zip(protos, FRAMES)):
            ob = proto.copy()
            ob.data = proto.data.copy()
            ob.name = "PG leaning frame %s %d" % ("W" if side < 0 else "E", i + 1)
            col.objects.link(ob)
            # facing the hall (away from its wall), leaning back onto the wall: the face -y turned to -side x, then
            # its top tipped towards the wall
            turn = Matrix.Rotation(-side * math.pi / 2, 4, "Z")
            tip = Matrix.Rotation(side * math.radians(lean), 4, "Y")          # about the wall's line: the top to +side x
            m = tip @ turn
            ob.data.transform(m)
            xs = [v.co.x for v in ob.data.vertices]
            zs = [v.co.z for v in ob.data.vertices]
            # the wall-most point onto the wall's face less top_out; the foot on the floor; along the wall at z
            wall_most = max(xs) if side > 0 else min(xs)
            ob.location = (side * (WALL_X - top_out) - wall_most, Z_MID + dz, -min(zs))
            k.surface_uvs(ob, salt=i + (side > 0) * 2)
            made.append(ob)
    for p in protos:
        bpy.data.objects.remove(p)
    bpy.context.view_layer.update()
    for ob in made:
        ws = [ob.matrix_world @ v.co for v in ob.data.vertices]
        print("%s x %.2f .. %.2f, z %.2f .. %.2f, up %.2f .. %.2f" % (ob.name, min(w.x for w in ws), max(w.x for w in ws),
              min(w.y for w in ws), max(w.y for w in ws), min(w.z for w in ws), max(w.z for w in ws)))
    print("TRIS %d" % k.tris(made))
    return col, made


def stills(made):
    out = os.path.join(HERE, "stills", "g1", "parts")
    import bmesh
    bm = bmesh.new()
    for x0, x1, y0, y1, z0, z1 in ((-12, 12, 6, 16, -.1, 0), (10, 10.5, 6, 16, 0, 6), (-10.5, -10, 6, 16, 0, 6),
                                   (-12, 12, 7.5, 8, 0, 6)):
        r = bmesh.ops.create_cube(bm, size=1.0)
        for v in r["verts"]:
            v.co = Vector(((x0 + x1) / 2 + v.co.x * (x1 - x0), (y0 + y1) / 2 + v.co.y * (y1 - y0), (z0 + z1) / 2 + v.co.z * (z1 - z0)))
    ctx = k.new_object("context (still only)", bm, None, slots=("plaster",))
    k.surface_uvs(ctx)
    k.preview_materials()
    sc, cam = k.still_setup(1200, 800, lens=40)
    k.aim(cam, (9.3, 9.5, 1.0), -120, 14, 6.5)
    sc.render.filepath = os.path.join(out, "leaning_east.png")
    bpy.ops.render.render(write_still=True)
    k.aim(cam, (-9.3, 9.5, 1.0), 120, 14, 6.5)
    sc.render.filepath = os.path.join(out, "leaning_west.png")
    bpy.ops.render.render(write_still=True)
    print("STILLS", out)


def main(args):
    col, made = build()
    if "export" in args:
        k.export(col.name, "pg_g1_leaning_frames", "g1")
    if "stills" in args:
        stills(made)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
