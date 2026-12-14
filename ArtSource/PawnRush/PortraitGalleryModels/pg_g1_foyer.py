"""Royal portrait gallery G1: the foyer - its arch, its two walls and its carpet (pg-floor, 2026-12-12).

    blender -b --factory-startup --python pg_g1_foyer.py -- [stills] [export]

The grey box (PortraitGalleryBuilder.Hall): the foyer is a 12 m wide run (|x| < FoyerX = 6) from z = -1.5 to the gallery's
south wall (HallZ0 - .5 .. HallZ0 = 7.5 .. 8), whose 12 x 6 m hole lets the course in; its two walls are 6 m tall; the
carpet is 5 m wide from -1.5 to HallZ0 + 2.

The arch is PG_A01's, on the user's Tripo model of it (test_src/pg_user_arch_1212.glb, "이걸 써" 12-12): read at ONE
scale so its opening between the piers lands on the grey box's 12 m hole, then - its Tripo surface wobbled by several
centimetres at that size ("깔끔하게 다듬어") - built anew as clean stone on its measurements: two-order piers on a plinth,
an impost, three rings (a plain inner order, the voussoirs, a half-round moulding), a keystone with a gilt fleur-de-lis.
It springs 11 m up; the fleur's top is 22.1 m (the gallery is 24 m). It stands out of both faces of the 0.5 m wall. The
hole is 6 m tall: the arch's opening above it gets a stone lintel and a coursed tympanum on both faces.

Walls: the confirmed hall wall (pg_walls_tripo.wall_run, red cloth bays) 6 m tall. Carpet: "PG | carpet" with a gilt
braid down both edges.

One model in the section's frame (Models/g1/pg_g1_foyer.fbx); PortraitGalleryDressing.Floor.cs covers "PG foyer wall W",
"PG foyer wall E" and "PG foyer carpet". "PG gallery wall S" itself is pg-top's shell.
"""
import math, os, sys
import bpy, bmesh
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k   # noqa: E402
import pg_top_lighten  # noqa: E402  (12-13: pg-top's lightening, pg_top_lighten.LIGHT, applied at k.export)
pg_top_lighten.install(k)
import pg_walls_tripo as wt   # noqa: E402

SRC = os.path.join(HERE, "test_src", "pg_user_arch_1212.glb")
REF = os.path.join(HERE, "stills", "g1", "ref", "A01_foyer_arch.png")
OUT_BLEND = os.path.join(HERE, "pg_g1_foyer.blend")

# PortraitGalleryBuilder: FoyerX, HallZ0, the south wall HallZ0 - .5 .. HallZ0 = 7.5 .. 8, the foyer walls 6 m from -1.5
FOYER_X, WALL_S0, WALL_S1, WALL_H, FOYER_Z0, HOLE_H = 6.0, 7.5, 8.0, 6.0, -1.5, 6.0
CARPET_X, CARPET_Z1, CARPET_T = 2.5, 10.0, .025

# the source's arch (ray-cast on the welded model, front view): its island x -.37 .. .131, the opening between the piers
# x -.278 .. .032 (centre -.123), the piers' feet at z .006
SRC_X0, SRC_X1 = -.278, .032
SRC_CX, SRC_FOOT = (SRC_X0 + SRC_X1) / 2, .006
ORN = 2 * FOYER_X / (SRC_X1 - SRC_X0)          # one scale: the opening on the hole's 12 m
JOINT = .03


def block(bm, x0, x1, y0, y1, z0, z1, mat=0):
    r = bmesh.ops.create_cube(bm, size=1.0)
    for v in r["verts"]:
        v.co = Vector((x0 if v.co.x < 0 else x1, y0 if v.co.y < 0 else y1, z0 if v.co.z < 0 else z1))
    for f in {f for v in r["verts"] for f in v.link_faces}:
        f.material_index = mat


# ------------------------------------------------------------------ the arch, rebuilt clean on the user's model
# The user's Tripo arch read at ONE scale (ORN, its opening on the 12 m hole) - its wobble grows to dents of several
# centimetres at that size (the user 12-12: "깔끔하게 다듬어"), so the stone is built anew as clean blocks on its own
# measurements (ray-cast on the welded model, source metres -> game metres x ORN from its feet), and only its gilt
# fleur-de-lis is taken from it. Game metres below; "proud" = how far a face stands out of the wall's face.
JAMB = FOYER_X                     # the opening's side (source x -.278 from the centre -.123: .155)
INNER = (JAMB, 6.7)                # the piers' inner strip (the sheet's narrow pilaster on the opening's side), recessed
OUTER = (6.7, 8.98)                # the pier itself, two blocks to a course
INNER_PROUD, OUTER_PROUD = .25, .45
PLINTH = ((0.0, .7, 9.25, .62), (.7, 1.3, 9.12, .55))   # (z0, z1, outer x, proud)
SHAFT_TOP = 9.3                    # source z .245
IMPOST = ((9.3, 9.75, 9.1, .52), (9.75, 10.3, 8.98, .42), (10.3, 11.0, 9.3, .62))   # band, neck, cap
SPRING = 11.0                      # the arch's centre height: on the impost cap
# PG_A01 (12-12, the user: "시트랑 모양이랑 텍스쳐도 달라"): a narrow inner ring, a wide ring of voussoirs, a thin
# moulded edge; the opening under the arch is empty on the sheet, so the wall closing it here is a plain recessed panel
RINGS = ((JAMB, 6.7, .3, "plain"), (6.7, 8.65, .45, "stones"), (8.65, 9.1, .55, "mould"))   # r0, r1, proud, kind
VOUSSOIRS = 13                     # in the middle band, the keystone in the middle
KEY = (.25, 6.5, 9.6, .7)         # the keystone: angular width (rad), r0, r1, proud
STONE_H = 1.35                     # the piers' courses
STONE_J = .04                      # the joint between two stones: a fine line, as the sheet's
BACK = .05                         # every order has a solid core this far behind its stones' faces: no joint looks through


def _wedge(bm, a0, a1, r0, r1, y0, y1, steps=6, mat=0):
    """A ring piece round (0, SPRING) in the wall's plane, angles a0 .. a1 (0 = +x), radii r0 .. r1, from y0 to y1."""
    pts = [(r1 * math.cos(a0 + (a1 - a0) * i / steps), r1 * math.sin(a0 + (a1 - a0) * i / steps)) for i in range(steps + 1)]
    pts += [(r0 * math.cos(a1 + (a0 - a1) * i / steps), r0 * math.sin(a1 + (a0 - a1) * i / steps)) for i in range(steps + 1)]
    lo = [bm.verts.new((x, y0, SPRING + z)) for x, z in pts]
    hi = [bm.verts.new((x, y1, SPRING + z)) for x, z in pts]
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((lo[i], lo[j], hi[j], hi[i])).material_index = mat
    bm.faces.new(lo).material_index = mat
    bm.faces.new(list(reversed(hi))).material_index = mat


def _mould(bm, r0, r1, y_face, out, proud):
    """The outer moulding: a half-round on a fillet, swept round the semicircle."""
    sec = [(r0, 0.0), (r0, proud * .55), (r0 + .12, proud * .6)]
    mid, rad = (r0 + r1 + .12) / 2, (r1 - r0 - .12) / 2
    for i in range(1, 10):
        t = math.pi * i / 10
        sec.append((mid - rad * math.cos(t), proud * .6 + (proud * .4) * math.sin(t)))
    sec += [(r1, proud * .6), (r1, 0.0)]
    steps = 72
    rings = []
    for i in range(steps + 1):
        a = math.pi * i / steps
        c, s_ = math.cos(a), math.sin(a)
        rings.append([bm.verts.new((r * c, y_face + out * d, SPRING + r * s_)) for r, d in sec])
    k_ = len(sec)
    for r0_, r1_ in zip(rings, rings[1:]):
        for j in range(k_ - 1):
            f = bm.faces.new((r0_[j], r1_[j], r1_[j + 1], r0_[j + 1]) if out > 0 else (r0_[j], r0_[j + 1], r1_[j + 1], r1_[j]))
            f.smooth = True
    for ring in (rings[0], rings[-1]):          # the feet: closed on the impost
        bm.faces.new(ring if out > 0 else list(reversed(ring)))


def arch_face(bm, y_face, out):
    """The arch on one face of the south wall (y_face, facing `out`): piers, impost, three rings and the keystone."""
    ys = lambda d: tuple(sorted((y_face - out * .05, y_face + out * d)))
    for s in (-1, 1):
        def bx(x0, x1, d, z0, z1):
            a, b = sorted((s * x0, s * x1))
            block(bm, a, b, *ys(d), z0, z1)
        for z0, z1, xo, d in PLINTH:
            bx(JAMB, xo, d, z0, z1)
        for order, d, shift in ((INNER, INNER_PROUD, 0.0), (OUTER, OUTER_PROUD, STONE_H / 2)):
            bx(order[0], order[1], d - BACK, PLINTH[-1][1], SHAFT_TOP)          # the core
            z = PLINTH[-1][1]
            row = 0
            while z < SHAFT_TOP - .05:
                z1 = min(SHAFT_TOP, z + (STONE_H - shift if row == 0 and shift else STONE_H))
                cuts = [order[0], order[1]]
                if order is OUTER:                                              # two blocks, the joint staggered
                    cuts = [order[0], order[0] + (order[1] - order[0]) * (.42 if row % 2 else .58), order[1]]
                for c0, c1 in zip(cuts, cuts[1:]):
                    bx(c0 + STONE_J / 2, c1 - STONE_J / 2, d, z + STONE_J / 2, z1 - STONE_J / 2)
                z, row = z1, row + 1
        for z0, z1, xo, d in IMPOST:
            bx(JAMB - (.06 if d > .4 else 0.0), xo, d, z0, z1)
    r_in, r_mid, r_out = RINGS
    # the inner order: a plain ring, its stones jointed every 15 degrees
    _wedge(bm, 0.0, math.pi, r_in[0], r_in[1], *ys(r_in[2] - BACK), steps=72)        # the rings' cores
    _wedge(bm, 0.0, math.pi, r_mid[0], r_mid[1], *ys(r_mid[2] - BACK), steps=72)
    n = 16
    for i in range(n):
        a0, a1 = math.pi * i / n, math.pi * (i + 1) / n
        _wedge(bm, a0 + .003, a1 - .003, r_in[0], r_in[1], *ys(r_in[2]))
    # the voussoirs, the keystone wider and prouder
    span = (math.pi - KEY[0]) / (VOUSSOIRS - 1)
    a = 0.0
    for i in range(VOUSSOIRS):
        if i == VOUSSOIRS // 2:
            _wedge(bm, math.pi / 2 - KEY[0] / 2, math.pi / 2 + KEY[0] / 2, KEY[1], KEY[2], *ys(KEY[3]), steps=4)
            a = math.pi / 2 + KEY[0] / 2
            continue
        _wedge(bm, a + .0035, a + span - .0035, r_mid[0], r_mid[1], *ys(r_mid[2]))
        a += span
    _mould(bm, r_out[0], r_out[1], y_face, out, r_out[2])


FLEUR_H = 3.4                      # the gilt fleur-de-lis on the keystone, this tall


def _smooth_curve(pts, n=4):
    """A closed Catmull-Rom curve through pts (each segment n points)."""
    out = []
    m = len(pts)
    for i in range(m):
        p0, p1, p2, p3 = (Vector(pts[(i + j) % m]) for j in (-1, 0, 1, 2))
        for t in (j / n for j in range(n)):
            out.append(.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                             + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t))
    return [(q.x, q.y) for q in out]


# PG_A01's fleur in a unit box (x -.5 .. .5, z 0 .. 1), each piece a closed outline (right side; the left mirrors)
_PETAL_MID = [(0, 1.0), (.07, .9), (.13, .76), (.16, .62), (.14, .48), (.08, .38), (0, .34),
              (-.08, .38), (-.14, .48), (-.16, .62), (-.13, .76), (-.07, .9)]
_PETAL_SIDE = [(.08, .34), (.16, .44), (.25, .56), (.35, .63), (.44, .62), (.48, .54), (.45, .46), (.39, .44),
               (.35, .48), (.37, .53), (.33, .56), (.26, .52), (.19, .43), (.13, .34)]
_TAIL_MID = [(0, .3), (.06, .24), (.07, .15), (.03, .06), (0, .02), (-.03, .06), (-.07, .15), (-.06, .24)]
_TAIL_SIDE = [(.07, .27), (.14, .25), (.21, .2), (.24, .13), (.21, .08), (.16, .09), (.15, .14), (.18, .16),
              (.15, .2), (.1, .22), (.06, .23)]
_BAND = [(-.22, .26), (.22, .26), (.24, .3), (.22, .35), (-.22, .35), (-.24, .3)]


def _fleur_piece(bm, outline, y_face, out, thick):
    pts = [(x * FLEUR_H, z * FLEUR_H) for x, z in _smooth_curve(outline)]
    area = sum(pts[i][0] * pts[(i + 1) % len(pts)][1] - pts[(i + 1) % len(pts)][0] * pts[i][1] for i in range(len(pts)))
    if area < 0:
        pts = pts[::-1]
    base = SPRING + KEY[2] - FLEUR_H * .62          # over the keystone's top, as on the sheet
    lo = [bm.verts.new((x, y_face, base + z)) for x, z in pts]
    hi = [bm.verts.new((x, y_face + out * thick, base + z)) for x, z in pts]
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        f = bm.faces.new((lo[i], lo[j], hi[j], hi[i]) if out < 0 else (lo[i], hi[i], hi[j], lo[j]))
    bm.faces.new(lo if out > 0 else lo[::-1])
    bm.faces.new(hi[::-1] if out > 0 else hi)


def fleur(col):
    """The gilt fleur-de-lis (PG_A01, the user's model's keystone), drawn clean: smooth outlines, pillowed edges."""
    bm = bmesh.new()
    for y_face, out in ((WALL_S0 - KEY[3] + .02, -1), (WALL_S1 + KEY[3] - .02, +1)):
        _fleur_piece(bm, _PETAL_MID, y_face, out, .42)
        _fleur_piece(bm, _TAIL_MID, y_face, out, .34)
        _fleur_piece(bm, _BAND, y_face, out, .5)
        for side in (1, -1):
            _fleur_piece(bm, [(side * x, z) for x, z in _PETAL_SIDE], y_face, out, .34)
            _fleur_piece(bm, [(side * x, z) for x, z in _TAIL_SIDE], y_face, out, .28)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    ob = k.new_object("PG foyer arch fleur", bm, col, slots=("gold",))
    k.bevel(ob, width=.12, segments=3, angle=40)
    k.apply_modifiers(ob)
    k.surface_uvs(ob)
    zs = [v.co.z for v in ob.data.vertices]
    print("FLEUR %d tris, %.2f .. %.2f m up" % (k.tris([ob]), min(zs), max(zs)))
    return ob


def arch(col):
    bm = bmesh.new()
    arch_face(bm, WALL_S0, -1)      # the foyer side, walking in
    arch_face(bm, WALL_S1, +1)      # the gallery side, looking back
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])     # every stone's faces outward
    ob = k.new_object("PG foyer arch", bm, col, slots=("sandstone",))
    k.bevel(ob, width=.09, segments=3, angle=30)
    k.apply_modifiers(ob)
    k.surface_uvs(ob)
    xs = [v.co.x for v in ob.data.vertices]
    print("ARCH %.2f .. %.2f m across, %d tris" % (min(xs), max(xs), k.tris([ob])))
    # the arch's underside for the tympanum: the inner order's intrados
    intrados = [(x, SPRING + math.sqrt(max(0.0, JAMB ** 2 - x * x))) for x in np.linspace(-JAMB, JAMB, 81)]
    return ob, intrados


def tympanum(col, intrados):
    """The arch's opening over the 6 m hole, on both faces of the wall: a sandstone lintel over the hole and one plain
    plaster panel up to the arch's underside (the sheet's opening is empty: no stone courses to compete with the arch)."""
    bm = bmesh.new()
    peak = max(p[1] for p in intrados)
    for y_face, out in ((WALL_S0, -1), (WALL_S1, +1)):
        ys = lambda d: tuple(sorted((y_face - out * .02, y_face + out * d)))
        block(bm, -FOYER_X, FOYER_X, *ys(.24), HOLE_H - .05, HOLE_H + .5)             # the lintel
        # the panel: under the arch's curve, its edge tucked behind the inner ring
        pts = [(x, z) for x, z in intrados if z >= HOLE_H + .5]
        outline = [(-FOYER_X, HOLE_H + .5)] + [(x, z + .15) for x, z in pts] + [(FOYER_X, HOLE_H + .5)]
        yv0, yv1 = ys(.06)
        lo = [bm.verts.new((x, yv0, z)) for x, z in outline]
        hi = [bm.verts.new((x, yv1, z)) for x, z in outline]
        m = len(outline)
        faces = []
        for i in range(m):
            j = (i + 1) % m
            faces.append(bm.faces.new((lo[i], lo[j], hi[j], hi[i])))
        faces.append(bm.faces.new(lo[::-1]))
        faces.append(bm.faces.new(hi))
        for f in faces:
            f.material_index = 1
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    ob = k.new_object("PG foyer tympanum", bm, col, slots=("sandstone", "plaster"))
    k.bevel(ob, width=.03, segments=2, angle=30)
    k.apply_modifiers(ob)
    k.surface_uvs(ob)
    return ob


def carpet(col):
    bm = bmesh.new()
    block(bm, -CARPET_X, CARPET_X, FOYER_Z0, CARPET_Z1, 0.0, CARPET_T)
    for s in (-1, 1):                         # the gilt braid down both edges
        x0, x1 = sorted((s * (CARPET_X - .14), s * (CARPET_X - .06)))
        block(bm, x0, x1, FOYER_Z0 + .03, CARPET_Z1 - .03, CARPET_T - .005, CARPET_T + .006, mat=1)
    ob = k.new_object("PG foyer carpet", bm, col, slots=("carpet", "gold"))
    k.bevel(ob, width=.008, segments=2, angle=40)
    k.apply_modifiers(ob)
    k.surface_uvs(ob)
    return ob


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new("PG G1 foyer")
    bpy.context.scene.collection.children.link(col)
    ar, intrados = arch(col)
    fl = fleur(col)
    ty = tympanum(col, intrados)
    sec = wt.Section(wt.load_bay())
    walls = [wt.wall_run(sec, [(-FOYER_X, FOYER_Z0), (-FOYER_X, WALL_S0 - OUTER_PROUD - .02)], WALL_H, "PG foyer wall W", origin=1, collection=col),
             wt.wall_run(sec, [(FOYER_X, WALL_S0 - OUTER_PROUD - .02), (FOYER_X, FOYER_Z0)], WALL_H, "PG foyer wall E", origin=0, collection=col)]
    keep = {o.name for o in col.objects}
    for o in list(bpy.context.scene.objects):
        if o.type == "MESH" and o.name not in keep:
            bpy.data.objects.remove(o)
    cp = carpet(col)
    print("TRIS fleur %d" % k.tris([fl]))
    print("TRIS arch %d, tympanum %d, walls %d, carpet %d" % (k.tris([ar]), k.tris([ty]), k.tris(walls), k.tris([cp])))
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    return col


def _context():
    """Still-only: the floor and the south wall's grey box round the hole (pg-top dresses it)."""
    bm = bmesh.new()
    block(bm, -16, 16, -2, 20, -.1, 0)
    for x0, x1 in ((-15, -FOYER_X), (FOYER_X, 15)):
        block(bm, x0, x1, WALL_S0, WALL_S1, 0, 24)
    block(bm, -FOYER_X, FOYER_X, WALL_S0, WALL_S1, HOLE_H, 24)
    return k.new_object("context (still only)", bm, None, slots=("plaster",))


def stills():
    out = os.path.join(HERE, "stills", "g1", "parts")
    os.makedirs(out, exist_ok=True)
    ctx = _context()
    k.preview_materials()
    for m in bpy.data.materials:
        m.use_backface_culling = True
    sc, cam = k.still_setup(1200, 900, lens=30)
    shots = (("foyer_arch_entering", (0, 7.5, 9.5), 0, 8, 30),       # walking in from the foyer
             ("foyer_arch_gallery", (0, 8, 10.0), 180, 4, 34),       # from the gallery, looking back south
             ("foyer_arch_player", (0, 7.5, 6.0), 0, 18, 9),         # a player's view under it
             ("foyer_arch_keystone", (0, 7.2, 19.5), 20, -8, 7),
             ("foyer_arch_pier", (-7.5, 8.2, 3.0), 200, 6, 8),
             ("foyer_carpet", (0, 4, 0), 25, 30, 9))
    for name, target, yaw, pitch, dist in shots:
        k.aim(cam, target, yaw, pitch, dist)
        sc.render.filepath = os.path.join(out, name + ".png")
        bpy.ops.render.render(write_still=True)
    k.compare(REF, os.path.join(out, "foyer_arch_entering.png"), os.path.join(out, "foyer_arch_compare.png"))
    bpy.data.objects.remove(ctx)
    print("STILLS", out)


def main(args):
    col = build()
    if "stills" in args:
        stills()
    if "export" in args:
        k.export(col.name, "pg_g1_foyer", "g1")


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
