"""Royal portrait gallery G2: the ladder from the servants' stair's landing up to the bridge doorstep (main chat,
2026-12-12).

    blender -b --factory-startup --python pg_g2_ladder.py -- [stills] [export]

Target picture: PG_A07 (stills/g2/ref/A07_ladder.png): two square honey rails, flat board rungs, iron straps with
two bolts round the rails at every other rung.

The grey box (PortraitGalleryBuilder.Ladder "PG stair ladder"): the climbing plate x 11.5 .. 13.5, z 69.4 .. 69.6,
from the landing (6 m) to the doorstep's top (9.5 m), rungs on its south face every 0.35 m from 6.3. The climbing face
stays the builder's; the model sits on the plate (the rungs stand 4 cm proud of it, like the grey box's).

Model frame: the section's (Blender x, y, z = Unity x, z, y), written to Resources/PortraitGallery/Models/g2/
pg_ladder.fbx.
"""
import os, sys
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
_keep = sys.argv
sys.argv = ["x", "--", "none", "x"]
import pg_g3_scaffold as G   # noqa: E402  (importing resets the scene)
sys.argv = _keep
import pg_kit as k           # noqa: E402

OUT_BLEND = os.path.join(HERE, "pg_g2_ladder.blend")
STILLS = os.path.join(HERE, "stills", "g2")
REF = os.path.join(STILLS, "ref")
COL = "PG G2 ladder"
VERSION = "v4"

LX0, LX1 = 11.5, 13.5
LZ0, LZ1 = 69.4, 69.6
Y0, Y1 = 6.0, 9.5
RW = .24                     # the rails' width across
RUNG_H, RUNG_T = .16, .08
LEAN_FOOT = .6               # the user (12-12): the ladder leans like '/', its foot 0.6 m out on the landing    # a rung board's height and thickness


def build():
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    col = bpy.data.collections.new(COL)
    bpy.context.scene.collection.children.link(col)
    wood, iron = k.slot("wood"), k.slot("iron")
    P = []
    zc = (LZ0 + LZ1) / 2
    # the rails: two boards each (the sheet's split), a hair over the doorstep's lip at the top
    for xr in (LX0 + RW / 2, LX1 - RW / 2):
        for dx in (-RW / 4, RW / 4):
            P.append(G.box("rail", (RW / 2 - .004, LZ1 - LZ0, Y1 + .12 - Y0), (xr + dx, zc, (Y0 + Y1 + .12) / 2), .012, 2, wood, col))
    # the rungs, on the south face like the grey box's, housed a little into the rails
    ys = []
    y = Y0 + .3
    while y < Y1 - .1:
        ys.append(y)
        y += .35
    zr = LZ0 - RUNG_T / 2 + .02
    for i, y in enumerate(ys):
        P.append(G.box("rung", (LX1 - LX0 - .06, RUNG_T, RUNG_H), ((LX0 + LX1) / 2, zr, y), .012, 2, wood, col))
    wood_ob = G.join(P, "PG stair ladder model")
    # iron straps round the rails' fronts at every other rung (the first and the last kept), two bolts each
    P = []
    for i, y in enumerate(ys):
        if i % 2 and i != len(ys) - 1:
            continue
        for xr in (LX0 + RW / 2, LX1 - RW / 2):
            P.append(G.box("strap", (RW + .03, .015, .22), (xr, LZ0 - RUNG_T + .012, y), .004, 1, iron, col))
            for dy in (-.06, .06):
                P.append(G.dome("bolt", (xr, LZ0 - RUNG_T + .004, y + dy), (0, -1, 0), .026, iron, col))
    G.join(P, "PG stair ladder iron")
    # lean it: turn about the doorstep's lip (z 69.5, 9.5 m) so the foot stands LEAN_FOOT out from the plate
    import math
    from mathutils import Matrix
    a = -math.asin(LEAN_FOOT / (Y1 - Y0))
    pivot = Vector((0, zc, Y1))
    M = Matrix.Translation(pivot) @ Matrix.Rotation(a, 4, 'X') @ Matrix.Translation(-pivot)
    for ob in col.all_objects:
        ob.data.transform(M)
        # the rails' feet cut level on the landing
        for v in ob.data.vertices:
            v.co.z = max(v.co.z, Y0)
    for ob in col.all_objects:
        k.surface_uvs(ob)
    return col


def stills(col):
    # the passage round it (the confirmed v3), for context
    src = os.path.join(HERE, "pg_g2_passage.blend")
    with bpy.data.libraries.load(src) as (a, b):
        b.objects = [n for n in a.objects]
    for o in b.objects:
        if o is not None and o.type == "MESH":
            bpy.context.scene.collection.objects.link(o)
    k.preview_materials()
    sc, cam = k.still_setup(900, 1200, 18)
    os.makedirs(STILLS, exist_ok=True)
    out = []
    for tag, eye, tgt, lens in (("front", (12.5, 65.6, 7.6), (12.5, 69.5, 7.75), 24),
                                ("side", (14.1, 67.4, 6.8), (12.2, 69.5, 8.2), 18)):
        cam.location = Vector(eye)
        cam.rotation_euler = (Vector(tgt) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
        cam.data.lens = lens
        p = os.path.join(STILLS, "pg_g2_ladder_%s_%s.png" % (VERSION, tag))
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        out.append(p)
    k.compare(os.path.join(REF, "A07_ladder.png"), out[0], os.path.join(STILLS, "pg_g2_ladder_%s_cmp.png" % VERSION))


def main(args):
    col = build()
    meshes = [o for o in col.all_objects if o.type == "MESH"]
    print("[pg_g2_ladder] objects", len(meshes), "tris", k.tris(meshes))
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    if "export" in args:
        __import__("pg_lighten").lighten(COL, 3.0)   # lightening (pg-shell 12-13): see pg_lighten.py
        k.export(COL, "pg_ladder", "g2")
    if "stills" in args:
        stills(col)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
