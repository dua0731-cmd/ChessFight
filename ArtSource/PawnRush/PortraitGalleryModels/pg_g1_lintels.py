"""Royal portrait gallery G1: the gilt lintels over the frames' doors and the iron hanging rails in the east niches
(pg-floor, 2026-12-13; the user: "새로 만들어").

    blender -b --factory-startup --python pg_g1_lintels.py -- [stills] [export]

The grey box (PortraitGalleryBuilder.CarriedFrames), one of each per lane (lanes z 15 .. 19.8, 22.8 .. 27.6, 30.6 .. 35.4):
  - "PG store door lintel" (west, x -10.05) and "PG hanging place lintel" (east, x 10.05): gilt bars 0.1 x 0.2 x 4.8 at
    2.3 .. 2.5 m over the 2.3 m doors. pg-shell's sandstone architraves (pg_g8_shell.architraves: 0.25 m wide, 0.10 proud
    of the cloth at x +-9.90, the head 2.3 .. 2.55 m) now frame these doors, so the lintel is a gilt crown on the
    architrave's head: a bead, a cyma and a flat cap from 2.55 to 2.82 m, reaching 0.08 past the architrave's sides, and a
    small cartouche (a shield in a scroll) in its middle - C1's gilt-and-cream look.
  - "PG hanging place bracket" (east, x 11.7, 1.8 m up, 3 m long, iron): the rail the carried frames come to in the
    niche's back wall (x 11.8). An iron rail on two wall brackets after A05's handle bracket (a back plate with two
    rivets, an arm, a hook cup), and four S-hooks hanging off it.
Pictures only: none of the grey ones has a collider, and nothing here reaches the frames' way (they stop at x 10.6).

Slots: gold (lintels), stone is pg-shell's, iron (rails). One model in the section's frame:
Models/g1/pg_g1_lintels.fbx, hung by PortraitGalleryDressing.Floor.cs (covers the three names above).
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
import pg_top_lighten  # noqa: E402  (12-13: pg-top's lightening, pg_top_lighten.LIGHT, applied at k.export)
pg_top_lighten.install(k)

LANES = ((15.0, 19.8), (22.8, 27.6), (30.6, 35.4))
CLOTH = 9.90                         # pg-shell's cloth face (INSET 0.10)
ARCH_W, ARCH_P, HEAD_TOP = .25, .10, 2.55   # pg-shell's architrave: width on the wall, proud of the cloth, head's top
NICHE_BACK = 11.8                    # HallX + NicheD
RAIL_X, RAIL_Y, RAIL_L = 11.7, 1.8, 3.0


def box(bm, x0, x1, y0, y1, z0, z1):
    """An axis box in Blender coordinates: x east, y along the course (Unity z), z up."""
    r = bmesh.ops.create_cube(bm, size=1.0)
    for v in r["verts"]:
        v.co = Vector(((x0 + x1) / 2 + v.co.x * (x1 - x0), (y0 + y1) / 2 + v.co.y * (y1 - y0),
                       (z0 + z1) / 2 + v.co.z * (z1 - z0)))
    return r["verts"]


def tube(bm, pts, radii, seg=8):
    """A round tube through the points (Vectors), its radius per point; capped ends."""
    rings = []
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        a = d.cross(Vector((1, 0, 0))) if abs(d.x) < .9 else d.cross(Vector((0, 0, 1)))
        a.normalize()
        b = d.cross(a)
        rings.append([bm.verts.new(p + (a * math.cos(2 * math.pi * j / seg) + b * math.sin(2 * math.pi * j / seg)) * radii[i])
                      for j in range(seg)])
    for r0, r1 in zip(rings, rings[1:]):
        for j in range(seg):
            bm.faces.new((r0[j], r0[(j + 1) % seg], r1[(j + 1) % seg], r1[j]))
    for r in (rings[0], rings[-1]):
        bm.faces.new(r)


def lintel(bm, side, a0, a1):
    """The gilt crown over a door (side -1 west, +1 east): steps outwards going up, a cartouche in the middle."""
    face = side * CLOTH
    out = lambda d: face - side * d                     # d metres in front of the cloth
    b0, b1 = a0 - ARCH_W - .08, a1 + ARCH_W + .08
    # (from y, to y, depth off the cloth, how far past the architrave's ends) - a bead, a cove, a cyma, the cap
    for z0, z1, d, ext in ((HEAD_TOP, HEAD_TOP + .05, ARCH_P + .02, -.04), (HEAD_TOP + .05, HEAD_TOP + .12, ARCH_P + .05, 0.0),
                           (HEAD_TOP + .12, HEAD_TOP + .20, ARCH_P + .10, .04), (HEAD_TOP + .20, HEAD_TOP + .27, ARCH_P + .14, .08)):
        x0, x1 = sorted((face, out(d)))
        box(bm, x0, x1, b0 + .08 - ext, b1 - .08 + ext, z0, z1)
    # the cartouche: a shield on the cap's front, a scroll each side, a little crest on top
    mid, top = (a0 + a1) / 2, HEAD_TOP + .27
    d = ARCH_P + .18
    x0, x1 = sorted((out(ARCH_P + .06), out(d)))
    shield = bmesh.ops.create_circle(bm, cap_ends=True, segments=20, radius=.2)["verts"]
    for v in shield:
        u, w = v.co.x, v.co.y
        w = w * 1.25 - (.06 if w < 0 else 0) * (1 - abs(u) / .2)        # a pointed foot
        v.co = Vector((0, mid + u, top + .14 + w))
    ext = bmesh.ops.extrude_face_region(bm, geom=[f for f in {f for v in shield for f in v.link_faces}])
    moved = [e for e in ext["geom"] if isinstance(e, bmesh.types.BMVert)]
    for v in shield:
        v.co.x = x0 if side > 0 else x1
    for v in moved:
        v.co.x = x1 if side > 0 else x0
    # the shield's raised rim and boss
    rim = [Vector((out(d + .015), mid + .19 * math.cos(2 * math.pi * i / 24),
                   top + .14 + .19 * 1.25 * math.sin(2 * math.pi * i / 24)
                   - (.06 * (1 - abs(math.cos(2 * math.pi * i / 24))) if math.sin(2 * math.pi * i / 24) < 0 else 0)))
           for i in range(25)]
    tube(bm, rim, [.022] * 25)
    boss = bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=.07)["verts"]
    for v in boss:
        v.co = Vector((out(d) + v.co.x * .5, mid + v.co.y, top + .12 + v.co.z))
    for s in (-1, 1):                                    # the scrolls: a C-scroll lying on the cap, curling in at its end
        pts, rr = [], []
        for i in range(22):
            t = i / 21
            ang = math.pi * (.0 + 2.2 * t)
            r = .16 * (1 - .7 * t)
            pts.append(Vector((out(ARCH_P + .1), mid + s * (.2 + .3 * t + r * math.sin(ang) * .6),
                               top + .03 + r * (1 - math.cos(ang)) * .55)))
            rr.append(.04 * (1 - .55 * t))
        tube(bm, pts, rr)
    # the crest: a little fleur-bud sitting on the shield's top
    crest = bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=8, radius=.06)["verts"]
    for v in crest:
        v.co = Vector((out(d - .02) + v.co.x * .7, mid + v.co.y, top + .14 + .25 + .05 + v.co.z * 1.4))


def rail(bm, a0, a1):
    """An iron hanging rail on the niche's back wall: two A05 brackets, the round bar in their cups, four S-hooks."""
    mid = (a0 + a1) / 2
    y0, y1 = mid - RAIL_L / 2, mid + RAIL_L / 2
    bar = bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=.035, radius2=.035, depth=RAIL_L)["verts"]
    for v in bar:
        v.co = Vector((RAIL_X + v.co.x, mid + v.co.z, RAIL_Y + v.co.y))
    for e in (-1, 1):                                    # finials: a knob each end
        kn = bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=8, radius=.06)["verts"]
        for v in kn:
            v.co = Vector((RAIL_X + v.co.x, mid + e * (RAIL_L / 2 + .04) + v.co.y, RAIL_Y + v.co.z))
    for yb in (y0 + .35, y1 - .35):
        box(bm, NICHE_BACK - .03, NICHE_BACK, yb - .07, yb + .07, RAIL_Y - .25, RAIL_Y + .12)          # back plate
        for zr in (RAIL_Y - .17, RAIL_Y + .05):                                                         # rivets
            rv = bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=6, radius=.028)["verts"]
            for v in rv:
                v.co = Vector((NICHE_BACK - .03 + v.co.x * .6, yb + v.co.y, zr + v.co.z))
        box(bm, RAIL_X, NICHE_BACK - .03, yb - .03, yb + .03, RAIL_Y - .07, RAIL_Y - .03)              # arm
        cup = bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=.06, radius2=.06, depth=.06)["verts"]
        for v in cup:
            v.co = Vector((RAIL_X + v.co.x, yb + v.co.z, RAIL_Y - .01 + v.co.y * .9))
    for i in range(4):                                   # S-hooks: two loops off the bar
        yh = y0 + .65 + i * (RAIL_L - 1.3) / 3
        pts = []                                         # an S: over the bar, down, a hook curled up at the foot
        for i in range(17):
            a = math.pi * (1 - i / 16)
            pts.append(Vector((RAIL_X, yh + .045 * math.cos(a), RAIL_Y + .045 * math.sin(a))))
        for i in range(1, 6):
            pts.append(Vector((RAIL_X, yh - .045, RAIL_Y - .03 * i)))
        for i in range(1, 15):
            a = math.pi * i / 14
            pts.append(Vector((RAIL_X, yh - .045 + .04 * (1 - math.cos(a)), RAIL_Y - .15 - .04 * math.sin(a))))
        tube(bm, pts, [.009] * len(pts), seg=6)


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new("PG G1 lintels")
    bpy.context.scene.collection.children.link(col)
    gb, ib = bmesh.new(), bmesh.new()
    for a0, a1 in LANES:
        lintel(gb, -1, a0, a1)
        lintel(gb, +1, a0, a1)
        rail(ib, a0, a1)
    bmesh.ops.remove_doubles(gb, verts=gb.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(gb, faces=gb.faces[:])
    bmesh.ops.recalc_face_normals(ib, faces=ib.faces[:])
    gold = k.new_object("PG door lintels", gb, col, slots=("gold",))
    k.bevel(gold, width=.012, segments=2, angle=40)
    iron = k.new_object("PG hanging rails", ib, col, slots=("iron",))
    k.bevel(iron, width=.006, segments=1, angle=40)
    for ob in (gold, iron):
        k.apply_modifiers(ob)
        for p in ob.data.polygons:
            p.use_smooth = True
        k.surface_uvs(ob)
    print("TRIS lintels %d, rails %d" % (k.tris([gold]), k.tris([iron])))
    return col, gold, iron


def _context():
    """Still-only: the cloth wall with the door holes, pg-shell's architraves (plain), the niche's back, the floor."""
    sb, cb, fb = bmesh.new(), bmesh.new(), bmesh.new()
    for s in (-1, 1):
        edges = [8.0]
        for a0, a1 in LANES:
            edges += [a0, a1]
        edges.append(40.0)
        x0, x1 = sorted((s * CLOTH, s * (CLOTH + .1)))
        for i in range(0, len(edges), 2):
            box(cb, x0, x1, edges[i], edges[i + 1], 0, 8)
        for a0, a1 in LANES:
            box(cb, x0, x1, a0, a1, 2.3, 8)
            ax0, ax1 = sorted((s * CLOTH, s * (CLOTH - ARCH_P)))
            box(sb, ax0, ax1, a0 - ARCH_W, a0, 0, HEAD_TOP)
            box(sb, ax0, ax1, a1, a1 + ARCH_W, 0, HEAD_TOP)
            box(sb, ax0, ax1, a0, a1, 2.3, HEAD_TOP)
            box(cb, s * NICHE_BACK, s * (NICHE_BACK + .1), a0, a1, 0, 2.3)
    box(fb, -12, 12, 8, 40, -.1, 0)
    k.new_object("cloth (still)", cb, None, slots=("fabric",))
    k.new_object("architraves (still)", sb, None, slots=("stone",))
    k.new_object("floor (still)", fb, None, slots=("floor_border",))
    for ob in bpy.data.objects:
        if ob.name.endswith("(still)"):
            k.surface_uvs(ob)


def stills():
    out = os.path.join(HERE, "stills", "g1")
    _context()
    k.preview_materials()
    sc, cam = k.still_setup(1200, 900, lens=35)
    shots = (("pg_g1_lintels_v1_east", (9.8, 25.2, 1.8), -90, 8, 7.0),        # the east hanging place, from the hall
             ("pg_g1_lintels_v1_lintel", (9.8, 25.2, 2.7), -80, 4, 2.6),      # the crown and its cartouche close up
             ("pg_g1_lintels_v1_rail", (11.5, 25.2, 1.7), -70, 10, 2.8),      # the rail in the niche
             ("pg_g1_lintels_v1_west", (-9.8, 17.4, 1.8), 90, 8, 7.0))        # a store door, west
    for name, target, yaw, pitch, dist in shots:
        k.aim(cam, target, yaw, pitch, dist)
        sc.render.filepath = os.path.join(out, name + ".png")
        bpy.ops.render.render(write_still=True)
    print("STILLS", out)


def main(args):
    col, _, _ = build()
    if "stills" in args:
        stills()
    if "export" in args:
        k.export(col.name, "pg_g1_lintels", "g1")


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
