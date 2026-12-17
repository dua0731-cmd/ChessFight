"""G4 the store's two hall-side doorstep ledges (pg-air, 2026-12-12): "PG bridge doorstep W ledge" (under the bridge
doorway, top 9.5) and "PG beam doorstep W ledge" (under the beam doorway, top 14).

    blender -b --factory-startup --python pg_g4_ledges.py -- <version> [export]

Target: PG_C4 (the west doorway's honey timber sill standing out into the hall, iron corner plates) in the
construction of PG_A09 cell 5 the user confirmed for the 14 m step's face (pg_g4_rack.make_step_face): vertical honey
boards with blunt rounded edges, a bullnosed cap plank along the top front, laid planks behind it.

The grey box (PortraitGalleryBuilder.RackStore / WestWall, a Deck): x -10.5 .. -9.3 (the store's east wall block is
x -10.5 .. -10, so 0.7 m of the ledge stands in the hall), 1 m tall; bridge z 78 .. 82.5, y 8.5 .. 9.5; beam
z 102 .. 105.5, y 13 .. 14. Through the wall the store model's threshold boards already lie on it (pg_g4_store); this
part draws the 0.7 m in the hall: its top (planks 5 mm over the grey face, as the store's floor boards), its front,
both ends and its underside. A no-climb face (NoClimbSurface): smooth boards, no grips; the iron corner plates stand
8 mm proud. Frame: the section's (Blender x, y, z = Unity x, z, y); Dressing.Air.cs hangs pg_g4_ledges.fbx on Content
and covers the two grey ledges (their colliders stay).
"""
import math
import os
import random
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
_src = open(os.path.join(HERE, "pg_g4_rack.py"), encoding="utf-8").read()
assert _src.rstrip().endswith("main()")
_src = _src.rstrip()[:-len("main()")]
R = {"__file__": os.path.join(HERE, "pg_g4_rack.py"), "__name__": "pg_g4_rack"}
exec(compile(_src, R["__file__"], "exec"), R)
k, G = R["k"], R["G"]

STILLS = os.path.join(HERE, "stills", "g4")
REF = os.path.join(STILLS, "ref")
CONCEPT = os.path.join(HERE, "..", "..", "..", "Docs", "PawnRush", "ConceptArt", "PortraitGalleryConcept", "PG_C4_scaffold_seesaw.png")

X_WALL, X_FRONT = -10.0, -9.3           # the store wall's hall face, the ledge's front
LIFT = .005                            # the top over the grey walking face (the store floor boards' rule)
LEDGES = (("bridge", 78.0, 82.5, 8.5, 9.5), ("beam", 102.0, 105.5, 13.0, 14.0))
T, CAP = .06, .22                      # board thickness, the cap nose's height on the face


def make_ledge(col, name, z0, z1, ybot, ytop, seed):
    rnd = random.Random(seed)
    vert = R["mat_pole_wood"]("PG | wood (step boards)", (7.0, 7.0, .45), True)
    along = R["mat_pole_wood"]("PG | wood (step cap)", (7.0, .45, 7.0), True)
    shade = k.slot("walnut")
    iron = G.mat_iron()
    P = []
    L, H, D = z1 - z0, ytop - ybot, X_FRONT - X_WALL
    top = ytop + LIFT
    zc = (z0 + z1) / 2
    # the backing in the grooves (front and both ends) and the underside
    hf = top - CAP - ybot
    P.append(G.box("ledge backing", (.02, L - .02, hf), (X_FRONT - T - .01, zc, ybot + hf / 2), 0, 1, shade, col))
    for ze in (z0 + T + .01, z1 - T - .01):
        hb = top - .08 - ybot
        P.append(G.box("ledge backing", (D - .02, .02, hb), (X_WALL + (D - .02) / 2, ze, ybot + hb / 2), 0, 1, shade, col))
    P.append(G.box("ledge soffit", (D - .02, L - .02, .03), (X_WALL + D / 2 - .01, zc, ybot + .015), .006, 2, shade, col))
    # the front: vertical boards .30 - .40 wide with a 12 mm gap, not all quite flush
    z = z0
    while z < z1 - .2:
        w = rnd.uniform(.30, .40)
        if z1 - (z + w) < .25:
            w = z1 - z
        h = top - CAP - ybot - .006
        P.append(G.box("ledge board", (T, w - .012, h), (X_FRONT - T / 2 - rnd.uniform(0, .005), z + w / 2, ybot + h / 2),
                       .024, 5, vert, col))
        z += w
    # the ends (the doorway's jamb lines): two boards each, the corner's round on the front one
    for ze, s in ((z0, 1), (z1, -1)):
        x = X_WALL
        # the one under the laid planks runs up to them, the one under the cap nose stops at the nose
        for w, h in ((D - .24, top - .08 - ybot - .006), (.24, top - CAP - ybot - .006)):
            P.append(G.box("ledge end board", (w - .012, T, h), (x + w / 2, ze + s * T / 2, ybot + h / 2), .024, 5, vert, col))
            x += w
    # the cap: a bullnosed plank along the front top, its top at the walking face, laid planks behind it to the wall
    P.append(G.box("ledge cap nose", (.24, L, CAP), (X_FRONT - .12, zc, top - CAP / 2), .07, 7, along, col))
    x = X_FRONT - .24
    while x > X_WALL + .02:
        w = min(rnd.uniform(.22, .26), x - X_WALL)
        P.append(G.box("ledge cap plank", (w - .01, L, .08), (x - w / 2, zc, top - .04), .022, 5, along, col))
        x -= w
    # the cap's ends over the end boards (the planks run the whole length; their end grain shows on the jamb lines)
    # iron corner plates (C4): an L on each front corner, top and bottom, two domed rivets a leg
    for ze, s in ((z0, 1), (z1, -1)):
        for yc, sy in ((ybot + .02, 1), (top - CAP - .02, -1)):
            P.append(G.box("corner plate", (.008, .17, .12), (X_FRONT + .004, ze + s * .085, yc + sy * .06), .003, 2, iron, col))
            P.append(G.box("corner plate", (.17, .008, .12), (X_FRONT - .085, ze - s * .004, yc + sy * .06), .003, 2, iron, col))
            for d in (.05, .125):
                P.append(G.dome("rivet", (X_FRONT + .008, ze + s * d, yc + sy * .06), (1, 0, 0), .014, iron, col))
                P.append(G.dome("rivet", (X_FRONT - d, ze - s * .008, yc + sy * .06), (0, -s, 0), .014, iron, col))
    ob = G.join(P, "pg_g4_ledge_" + name)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(30))
    return ob


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new("G4 ledges")
    bpy.context.scene.collection.children.link(col)
    obs = [make_ledge(col, n, z0, z1, y0, y1, i + 7) for i, (n, z0, z1, y0, y1) in enumerate(LEDGES)]
    for ob, (n, z0, z1, y0, y1) in zip(obs, LEDGES):
        vs = [ob.matrix_world @ v.co for v in ob.data.vertices]
        tri = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        print("LEDGE %s x %.3f..%.3f  z(unity) %.3f..%.3f  y(unity) %.3f..%.3f  tris %d" % (
            n, min(v.x for v in vs), max(v.x for v in vs), min(v.y for v in vs), max(v.y for v in vs),
            min(v.z for v in vs), max(v.z for v in vs), tri))
        print("LEDGE %s past the grey box: front %.3f  top %.3f  ends %.3f / %.3f" % (
            n, max(v.x for v in vs) - X_FRONT, max(v.z for v in vs) - y1, z0 - min(v.y for v in vs), max(v.y for v in vs) - z1))
    return col


def stills(col, ver):
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g4_ledges.blend"))
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g4_ledge_%s_hall.png" % ver)
    G.shoot(sc, cam, (-9.65, 80.25, 9.0), 6.0, (1100, 800), a, view=(1.0, -.55, .35))
    G.whiten(a)
    b = os.path.join(STILLS, "pg_g4_ledge_%s_corner.png" % ver)
    G.shoot(sc, cam, (-9.4, 78.15, 9.25), 1.1, (800, 800), b, view=(1.0, -.8, .55))
    G.whiten(b)
    c = os.path.join(STILLS, "pg_g4_ledge_%s_beam.png" % ver)
    G.shoot(sc, cam, (-9.65, 103.75, 13.5), 5.0, (1000, 800), c, view=(1.0, .5, -.25))
    G.whiten(c)
    G.side_by_side([os.path.join(REF, "pg_g4_ref_A09_5_step_face_14m.png"), a, b, c],
                   os.path.join(STILLS, "pg_g4_ledge_%s_cmp.png" % ver), h=700)


def export(col):
    keep = tuple(k.KEEP_UVS)
    for ob in col.all_objects:
        if ob.type != "MESH":
            continue
        for i, m in enumerate(ob.data.materials):
            base = m.name.split(".")[0]
            ob.data.materials[i] = k.slot(base if base in k.SLOTS else base.split(" (")[0])
        if any(m.name not in keep for m in ob.data.materials):
            k.surface_uvs(ob)
    return k.export(col.name, "pg_g4_ledges", "G4")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ver = argv[0] if argv else "v1"
    col = build()
    if "export" in argv:
        export(col)
    else:
        stills(col, ver)


main()
