"""Royal portrait gallery G2: the servants' low door - a closed door in the landing's east wall that goes nowhere (set
dressing; the user chose the place, 12-12) (main chat, 2026-12-12).

    blender -b --factory-startup --python pg_g2_low_door.py -- [stills] [export]

Target picture: PG_A07 (stills/g2/ref/A07_low_door.png): cream stone piers with plinths and a stone head, a two-board
honey timber cap, a timber door frame, a dark plank leaf with two arrow-ended iron strap hinges and a round iron knob.

The place: the passage's east wall (plaster face x 14.48, the grey box's wall x 14.5) over the landing (floor 6 m), in
the bay between the post at z 67.76 and the doorstep (z 69.6); under the sloped girt (9.12 m). Nothing walks there but
the wall; the door stands at most 0.24 m off the plaster (the posts stand 0.2).

Model frame: the section's (Blender x, y, z = Unity x, z, y), written to Resources/PortraitGallery/Models/g2/
pg_low_door.fbx.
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

OUT_BLEND = os.path.join(HERE, "pg_g2_low_door.blend")
STILLS = os.path.join(HERE, "stills", "g2")
REF = os.path.join(STILLS, "ref")
COL = "PG G2 low door"
VERSION = "v3"

WALL = 14.48                 # the plaster's face
FLOOR = 6.0
ZA, ZB = 67.95, 69.55        # the surround's ends along the wall
PIER = .24
HEAD0, HEAD1 = 8.0, 8.4     # the stone head
CAP1 = 8.66                  # the timber cap's top (the girt is from 9.12)
FR = .1                      # the timber frame's width
LEAF_TOP = 7.78                # a low door: a 1.5 m leaf
SILL_TOP = 6.24              # the passage's sill is the threshold


def X(d):
    """d metres off the plaster, into the passage."""
    return WALL - d


def build():
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    col = bpy.data.collections.new(COL)
    bpy.context.scene.collection.children.link(col)
    stone, wood, walnut, iron = k.slot("stone"), k.slot("wood"), k.slot("walnut"), k.slot("iron")

    # stone: two piers of three courses on plinths, the head over them
    S = []
    for z0, z1 in ((ZA, ZA + PIER), (ZB - PIER, ZB)):
        zc = (z0 + z1) / 2
        S.append(G.box("plinth", (.24, PIER + .06, .34), (X(.12), zc, FLOOR + .17), .03, 2, stone, col))
        h = (HEAD0 - FLOOR - .34) / 3
        for i in range(3):
            y = FLOOR + .34 + h * (i + .5)
            S.append(G.box("course", (.2, PIER - (.02 if i % 2 else 0), h - .012), (X(.1), zc, y), .03, 2, stone, col))
    S.append(G.box("head", (.21, ZB - ZA + .02, HEAD1 - HEAD0), (X(.105), (ZA + ZB) / 2, (HEAD0 + HEAD1) / 2), .03, 2, stone, col))
    G.join(S, "PG low door stone")

    # timber: the cap (two boards), the frame inside the piers
    T = []
    for i, (y0, y1, d) in enumerate(((HEAD1, HEAD1 + .11, .25), (HEAD1 + .11, CAP1, .23))):
        T.append(G.box("cap", (d, ZB - ZA + .12 - .04 * i, y1 - y0 - .005), (X(d / 2), (ZA + ZB) / 2, (y0 + y1) / 2), .02, 2, wood, col))
    fa, fb = ZA + PIER, ZB - PIER
    for zz in (fa + FR / 2, fb - FR / 2):
        T.append(G.box("frame jamb", (.17, FR, HEAD0 - SILL_TOP), (X(.085), zz, (HEAD0 + SILL_TOP) / 2), .015, 2, wood, col))
    T.append(G.box("frame head", (.17, fb - fa, LEAF_TOP - HEAD0 + .1 if False else HEAD0 - LEAF_TOP), (X(.085), (fa + fb) / 2, (HEAD0 + LEAF_TOP) / 2), .015, 2, wood, col))
    T.append(G.box("lintel", (.22, fb - fa + .14, .12), (X(.11), (fa + fb) / 2, HEAD0 - .02), .015, 2, wood, col))
    T.append(G.box("threshold", (.2, fb - fa, .05), (X(.1), (fa + fb) / 2, SILL_TOP + .025), .012, 2, wood, col))
    G.join(T, "PG low door frame")

    # the leaf: dark planks set in 0.12 m off the plaster
    la, lb = fa + FR, fb - FR
    L = []
    n = 5
    pw = (lb - la) / n
    for i in range(n):
        L.append(G.box("plank", (.05, pw - .008, LEAF_TOP - SILL_TOP - .05), (X(.12), la + pw * (i + .5), (LEAF_TOP + SILL_TOP + .05) / 2), .01, 2, walnut, col))
    G.join(L, "PG low door leaf")

    # iron: two arrow-ended strap hinges from the hinge side (the viewer's right, -y), their barrels, bolts; the knob
    I = []
    face = X(.12 + .025)
    for y in (SILL_TOP + .36, LEAF_TOP - .36):
        ln = (lb - la) * .62
        I.append(G.box("strap", (.016, ln, .09), (face - .008, la + ln / 2, y), .004, 1, iron, col))
        I.append(G.box("strap arrow", (.016, .11, .11), (face - .008, la + ln, y), .004, 1, iron, col, (0.785398, 0, 0)))
        I.append(G.cyl("barrel", 'Z', .035, .26, (face - .01, la - .015, y), 12, .004, iron, col))
        for t in (.12, .3, .48):
            I.append(G.dome("bolt", (face - .0165, la + ln * t / .62 * .62 + .02, y), (-1, 0, 0), .022, iron, col))
    I.append(G.cyl("knob neck", 'X', .022, .06, (face - .03, lb - .15, (SILL_TOP + LEAF_TOP) / 2 - .1), 12, 0, iron, col))
    I.append(G.dome("knob", (face - .06, lb - .15, (SILL_TOP + LEAF_TOP) / 2 - .1), (-1, 0, 0), .075, iron, col, height=.9))
    I.append(G.cyl("knob rose", 'X', .065, .012, (face - .006, lb - .15, (SILL_TOP + LEAF_TOP) / 2 - .1), 16, .003, iron, col))
    G.join(I, "PG low door iron")
    for ob in col.all_objects:
        k.surface_uvs(ob)
    return col


def stills(col):
    src = os.path.join(HERE, "pg_g2_passage.blend")
    with bpy.data.libraries.load(src) as (a, b):
        b.objects = [n for n in a.objects]
    for o in b.objects:
        if o is not None and o.type == "MESH":
            bpy.context.scene.collection.objects.link(o)
    k.preview_materials()
    sc, cam = k.still_setup(1000, 1100, 18)
    os.makedirs(STILLS, exist_ok=True)
    out = []
    for tag, eye, tgt, lens in (("front", (11.9, 68.75, 7.5), (14.5, 68.75, 7.55), 30),
                                ("landing", (11.2, 64.8, 7.9), (14.4, 68.9, 7.4), 20)):
        cam.location = Vector(eye)
        cam.rotation_euler = (Vector(tgt) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
        cam.data.lens = lens
        p = os.path.join(STILLS, "pg_g2_low_door_%s_%s.png" % (VERSION, tag))
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        out.append(p)
    k.compare(os.path.join(REF, "A07_low_door.png"), out[0], os.path.join(STILLS, "pg_g2_low_door_%s_cmp.png" % VERSION))


def main(args):
    col = build()
    meshes = [o for o in col.all_objects if o.type == "MESH"]
    print("[pg_g2_low_door] objects", len(meshes), "tris", k.tris(meshes))
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    if "export" in args:
        __import__("pg_lighten").lighten(COL, 3.0)   # lightening (pg-shell 12-13): see pg_lighten.py
        k.export(COL, "pg_low_door", "g2")
    if "stills" in args:
        stills(col)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
