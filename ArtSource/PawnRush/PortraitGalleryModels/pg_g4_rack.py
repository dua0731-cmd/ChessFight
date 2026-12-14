"""G4 (pg-air): the picture store's hanging rack (PG_A09 cells 1, 2), on the grey box's measures.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python pg_g4_rack.py -- <ver>

Grey box (PortraitGalleryBuilder.Devices RackStore, PortraitGalleryTimes): the root at the panel's east edge on the store
floor; the mesh panel 4.5 (west, -x) x 3.6 tall x 0.1, its foot 0.05 over the floor (climbable: the climb holds are the
mesh); the carriage top 4.5 x 0.75 (north, +z Unity) x 0.2, its top - a floor - at 3.85; a picture each side (canvas
1.3 x 1.6, centre 1.9 up: the south one at x -1.6, the north one at x -3.4); the rack rail (a picture) up at the loft,
17.35 - the floor (gate 1: 9.75) = 7.6 over the root. Pictures only: the builder's colliders stay.

The model, read off A09: a riveted dark-iron frame (posts, head and foot rails, corner plates, brass rivets both faces),
a woven diamond wire mesh, the carriage on top - an iron box girder, plated, its top flat at 3.85 - and at its two ends
an iron strap up to a yoke round the rail with twin brass flanged wheels on the rail's bottom flange; the two pictures in
pg-floor's plain gilt frame (no carving - the user, 12-11), hung on hooks. Blender: x as Unity x, y = Unity z, z up.
Writes pg_g4_rack.blend and stills/g4/pg_g4_rack_<ver>_cmp.png.
"""
import math, os, sys
import bpy, bmesh
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
_keep = sys.argv
sys.argv = ["x", "--", "none", "x"]
import pg_g3_scaffold as G   # noqa: E402  (the shared shapes, materials and render helpers; importing it resets the scene)
sys.argv = _keep
import pg_kit as k           # noqa: E402
import pg_parts              # noqa: E402

STILLS = os.path.join(HERE, "stills", "g4")
REF = os.path.join(STILLS, "ref")
SHEET1 = os.path.join(REF, "pg_g4_ref_A09_1_rack_front.png")

PW, PH, PT, FOOT = 4.5, 3.6, 0.1, 0.05      # the mesh panel (PanelSlide, PanelH, thickness, its foot over the floor)
TOP_Z, TOP_D = 3.85, 0.75                   # the carriage top's floor and its depth (north)
CEIL = 7.75                                  # the bay ceiling (LoftY 17.5) over the root (gate 1: floor 9.75)
# The rail: an I-beam hung on short posts under the bay ceiling, its top HANG under it. Its wheels run inside its
# channel, on the bottom flange: a wheel cannot ride its top, the posts are there. Rail pivot = the grey box's rail
# centre (LoftY - .15): the ceiling at +.15, the beam's top at 0, its foot at -BEAM_H.
HANG, BEAM_H, BEAM_W, FL_T, WEB_T = .15, .42, .26, .03, .03
RAIL_LEN = 9.5                                # BayX0 .. StoreX1
RAIL_X = (-20.0 - 10.5) / 2 - (-14.5 - .6)    # the rail's centre in the rack root's x (-0.15)
BEAM_TOP = CEIL - HANG
BEAM_BOT = BEAM_TOP - BEAM_H
WHEEL_R = .16
WHEEL_Z = BEAM_BOT + FL_T + WHEEL_R           # the wheels' axle, over the root
CLIMB_T, CLIMB_H = .2, 3.5                   # the climbing rack: 0.2 thick, 3.5 tall (StoreY 10.5 .. BeamY 14)
CLIMB_CEIL = 17.5 - 10.5                      # the bay ceiling over its root (its floor is the store's 10.5)
POST = 0.20                                  # the frame's members (in the panel's face)


def mesh_wires(P, iron, coll, x0, x1, z0, z1, step=0.18, r=0.009):
    """The woven diamond mesh: two sets of diagonal wires, each set a hair in front of / behind the middle."""
    bm = bmesh.new()
    for sgn, dy in ((1, .012), (-1, -.012)):
        # lines x - sgn*z = c
        lo = x0 - sgn * (z1 if sgn > 0 else z0)
        hi = x1 - sgn * (z0 if sgn > 0 else z1)
        c = lo + (step - (lo % step))
        while c < hi:
            pts = []
            for (xa, za) in ((x0, (x0 - c) * sgn), (x1, (x1 - c) * sgn)):
                pts.append((xa, za))
            # clip to the rectangle
            seg = []
            for z_ in (z0, z1):
                x_ = c + sgn * z_
                if x0 <= x_ <= x1:
                    seg.append((x_, z_))
            for x_ in (x0, x1):
                z_ = (x_ - c) * sgn
                if z0 <= z_ <= z1:
                    seg.append((x_, z_))
            seg = sorted(set((round(a, 5), round(b, 5)) for a, b in seg))
            if len(seg) >= 2:
                a, b = Vector((seg[0][0], dy, seg[0][1])), Vector((seg[-1][0], dy, seg[-1][1]))
                d = b - a
                if d.length > .02:
                    m = Matrix.Translation((a + b) / 2) @ Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix().to_4x4()
                    bmesh.ops.create_cone(bm, cap_ends=False, segments=4 if G.LIGHT else 6, radius1=r, radius2=r, depth=d.length, matrix=m)
            c += step
    P.append(G._link("rack mesh", bm, iron, coll, (1, 0, 1)))


def canvas_preview(obj, box_px, sheet):
    m = bpy.data.materials.new("preview " + obj.name)
    m.use_nodes = True
    nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tx = nt.nodes.new("ShaderNodeTexImage")
    tx.image = bpy.data.images.get(os.path.basename(sheet)) or bpy.data.images.load(sheet)
    tx.extension = 'CLIP'
    mp = nt.nodes.new("ShaderNodeMapping")
    iw, ih = tx.image.size
    x0, y0, x1, y1 = box_px
    mp.inputs["Scale"].default_value = ((x1 - x0) / iw, (y1 - y0) / ih, 1)
    mp.inputs["Location"].default_value = (x0 / iw, 1 - y1 / ih, 0)
    uv = nt.nodes.new("ShaderNodeUVMap")
    nt.links.new(uv.outputs["UV"], mp.inputs["Vector"])
    nt.links.new(mp.outputs["Vector"], tx.inputs["Vector"])
    nt.links.new(tx.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = .6
    obj.data.materials.clear()
    obj.data.materials.append(m)


def make_rack(coll, climb=False):
    """The hanging rack (PG_A09 cells 1, 2). climb: the climbing rack instead (RackStore's "the climb": 4.5 x 3.5 tall
    x 0.2 from the store's 10.5 floor to the 14 m landing, iron bars every half metre on its south face to climb by, no
    carriage and no pictures; it slides out across the step's face, its north face on it, so nothing on that side)."""
    g = globals()
    if climb:
        PT, FOOT, PH, TOP_Z, ceil = CLIMB_T, 0.0, CLIMB_H, CLIMB_H, CLIMB_CEIL
    else:
        PT, FOOT, PH, TOP_Z, ceil = g["PT"], g["FOOT"], g["PH"], g["TOP_Z"], CEIL
    BEAM_BOT = ceil - HANG - BEAM_H
    WHEEL_Z = BEAM_BOT + FL_T + WHEEL_R
    sides = (-1,) if climb else (-1, 1)
    iron = G._worn_metal("PG | iron (rack)", (0.075, 0.055, 0.04), (0.16, 0.12, 0.085), (0.16, 0.07, 0.03), (0.28, 0.13, 0.05),
                         0.75, 0.45, 1.0, 0.2)
    wire = G.mat_iron()
    brass = G.mat_brass()
    globals()['wire'] = wire
    P = []
    x0, x1 = -PW, 0.0
    z0, z1 = FOOT, FOOT + PH
    # the frame: two posts full height, head and foot rails between them; at each corner an L gusset plate on both
    # faces wrapping post and rail; a flat border bar round the mesh on both faces hiding the wires' ends
    P.append(G.box("rack post", (POST, PT, PH), (x0 + POST / 2, 0, (z0 + z1) / 2), .04, 5, iron, coll))
    P.append(G.box("rack post", (POST, PT, PH), (x1 - POST / 2, 0, (z0 + z1) / 2), .04, 5, iron, coll))
    P.append(G.box("rack rail", (PW - 2 * POST + .02, PT * .92, POST), ((x0 + x1) / 2, 0, z1 - POST / 2), .04, 5, iron, coll))
    P.append(G.box("rack rail", (PW - 2 * POST + .02, PT * .92, POST), ((x0 + x1) / 2, 0, z0 + POST / 2), .04, 5, iron, coll))
    PL = .016                                      # the plates' thickness
    def rivet(x, z, fy, off=0.0, r=.038):
        P.append(G.dome("rivet", (x, fy * (PT / 2 + off), z), (0, fy, 0), r, brass, coll, .6))
    for cx in (x0, x1):
        for cz in (z0, z1):
            sx, sz = (1 if cx == x0 else -1), (1 if cz == z0 else -1)
            for fy in sides:
                yy = fy * (PT / 2 + PL / 2)
                # the L: a leg along the rail, a leg along the post, one piece (overlapping boxes, the same face)
                P.append(G.box("corner gusset", (.5, PL, POST + .04), (cx + sx * .25, yy, cz + sz * (POST / 2)), .0075, 3, iron, coll))
                P.append(G.box("corner gusset", (POST + .04, PL, .5), (cx + sx * (POST / 2), yy, cz + sz * .25), .0075, 3, iron, coll))
                for (dx, dz) in ((POST / 2, POST / 2), (.4, POST / 2), (POST / 2, .4)):
                    rivet(cx + sx * dx, cz + sz * dz, fy, PL)
    for cx in (x0 + POST / 2, x1 - POST / 2):
        for i in range(8):
            z = z0 + .75 + (PH - 1.5) * i / 7
            for fy in sides:
                rivet(cx, z, fy)
    for cz in (z0 + POST / 2, z1 - POST / 2):
        for i in range(9):
            x = x0 + .75 + (PW - 1.5) * i / 8
            for fy in sides:
                if not (cz > z1 - POST and fy < 0):
                    rivet(x, cz, fy)
    bx0, bx1, bz0, bz1 = x0 + POST, x1 - POST, z0 + POST, z1 - POST
    for fy in sides:
        yy = fy * (.022)
        for (a, b, z) in ((bx0, bx1, bz0 + .025), (bx0, bx1, bz1 - .025)):
            P.append(G.box("mesh border", (b - a, .012, .05), ((a + b) / 2, yy, z), .004, 2, iron, coll))
        for x in (bx0 + .025, bx1 - .025):
            P.append(G.box("mesh border", (.05, .012, bz1 - bz0), (x, yy, (bz0 + bz1) / 2), .004, 2, iron, coll))
    mesh_wires(P, wire, coll, bx0 + .005, bx1 - .005, bz0 + .005, bz1 - .005)
    if not climb:
        # the carriage: an iron box girder on the head rail, plated, its top flat at TOP_Z (the floor people stand on);
        # angle irons riveted along the seam on the south face, knee braces under its north overhang
        cz = TOP_Z - .1
        gy0, gy1 = -PT / 2 - .005, TOP_D - .05
        P.append(G.box("carriage girder", (PW, gy1 - gy0, .2), ((x0 + x1) / 2, (gy0 + gy1) / 2, cz), .05, 5, iron, coll))
        for fy, yy in ((1, gy1),):
            P.append(G.box("carriage side plate", (PW, PL, .22), ((x0 + x1) / 2, yy + fy * PL / 2, cz - .01), .006, 2, iron, coll))
            for i in range(13):
                x = x0 + .2 + (PW - .4) * i / 12
                P.append(G.dome("carriage rivet", (x, yy + fy * PL, cz - .04), (0, fy, 0), .026, brass, coll, .6))
        # the seam on the south face: a riveted strap over girder plate and head rail
        # one band over the girder's face and the head rail: two rows of rivets, one into each
        P.append(G.box("seam band", (PW - 1.04, PL, .34), ((x0 + x1) / 2, gy0 - PL / 2, z1 + .02), .008, 2, iron, coll))
        for zr in (z1 + .1, z1 - .08):
            for i in range(10):
                x = x0 + .66 + (PW - 1.32) * i / 9
                P.append(G.dome("seam rivet", (x, gy0 - PL, zr), (0, -1, 0), .032, brass, coll, .6))
        # the north side: an angle under the overhang and knee braces down to the head rail's face
        P.append(G.box("north angle", (PW - .2, .3, PL), ((x0 + x1) / 2, PT / 2 + .15, z1 - PL / 2), .005, 2, iron, coll))
        P.append(G.box("north angle", (PW - .2, PL, .2), ((x0 + x1) / 2, PT / 2 + PL / 2, z1 - .1), .005, 2, iron, coll))
        for i in range(5):
            x = x0 + .45 + (PW - .9) * i / 4
            P.append(G.strut("knee brace", (x, PT / 2 + .01, z1 - .55), (x, gy1 - .08, z1 - .01), .07, .05, (1, 0, 0), iron, coll, .008))
            P.append(G.dome("brace rivet", (x, PT / 2 + PL, z1 - .5), (0, 1, 0), .028, brass, coll, .6))
    else:
        # the climbing holds: round bars on stand-off brackets on the south face, every half metre from 0.4 up
        z = .4
        while z < PH - .05:
            yb_ = -(PT / 2 + .055)
            P.append(G.cyl("climb bar", 'X', .025, PW - .3, ((x0 + x1) / 2, yb_, z), 16, .006, iron, coll))
            for bx in (x0 + .32, (x0 + x1) / 2 - .75, (x0 + x1) / 2 + .75, x1 - .32):
                P.append(G.box("bar bracket", (.06, .06, .07), (bx, -(PT / 2 + .03), z), .02, 4, iron, coll))
                P.append(G.dome("bracket rivet", (bx, -(PT / 2 + .006), z + .05), (0, -1, 0), .02, brass, coll, .6))
            z += .5
    # the hangers on the girder's two end faces (nothing on the walking top): a fish plate down the girder's end and
    # the post, the strap riveted on it up to a clevis head under the yoke round the rail; twin wheels on its flange
    # the climbing rack's north face lies on the step: its hangers centred on it and narrower
    HY, HW = (0.0, .18) if climb else (.08, .26)
    for hx, sx in ((x0, -1), (x1, 1)):
        ex = hx + sx * (PL / 2)
        P.append(G.box("fish plate", (PL, HW, .9), (ex, HY, TOP_Z - .4), .007, 3, iron, coll))
        sx2 = ex + sx * (PL / 2 + .025)
        top = BEAM_BOT - .09 - .1
        P.append(G.box("hanger strap", (.05, .16, top - (TOP_Z - .75)), (sx2, HY, (top + TOP_Z - .75) / 2), .022, 4, iron, coll))
        for i in range(4):
            P.append(G.dome("fish rivet", (sx2 + sx * .025, HY, TOP_Z - .7 + .25 * i), (sx, 0, 0), .03, brass, coll, .6))
        for i in range(7):
            zz = TOP_Z + .45 + (top - .3 - TOP_Z - .45) * i / 6
            P.append(G.dome("strap rivet", (sx2 + sx * .025, HY, zz), (sx, 0, 0), .026, brass, coll, .6))
        # the clevis head: the strap widens into a block, bolted up into the yoke bar
        P.append(G.box("strap head", (.11, HW, .14), (sx2, HY, top - .02), .045, 5, iron, coll))
        P.append(G.cyl("clevis bolt", 'Z', .03, .12, (sx2, HY, top + .07), 12, .005, brass, coll))
        # the yoke: a bar under the beam's foot, a cheek up each side outside the flanges to the wheels' axles; the
        # wheels run in the channel on the bottom flange, either side of the web, a guide flange outside its edge
        yb = BEAM_BOT - .09
        P.append(G.box("yoke bar", (.3, .48, .07), (sx2, 0, yb), .032, 5, iron, coll))
        for fy in (-1, 1):
            P.append(G.box("yoke cheek", (.3, .05, WHEEL_Z + .1 - (yb - .03)), (sx2, fy * .205, (WHEEL_Z + .1 + yb - .03) / 2), .023, 5, iron, coll))
            P.append(G.cyl("wheel axle", 'Y', .03, .16, (sx2, fy * .15, WHEEL_Z), 12, .004, iron, coll))
            P.append(G.dome("axle nut", (sx2, fy * .23, WHEEL_Z), (0, fy, 0), .05, brass, coll, .6))
            P.append(G.cyl("wheel", 'Y', WHEEL_R, .06, (sx2, fy * .09, WHEEL_Z), 32, .014, brass, coll))
            P.append(G.cyl("wheel flange", 'Y', WHEEL_R + .03, .012, (sx2, fy * .137, WHEEL_Z), 32, .004, brass, coll))
            P.append(G.cyl("wheel hub", 'Y', .06, .1, (sx2, fy * .1, WHEEL_Z), 16, .01, brass, coll))
            for zz in (yb + .1, WHEEL_Z - .12):
                P.append(G.dome("yoke rivet", (sx2 + .08, fy * .23, zz), (0, fy, 0), .026, brass, coll, .6))
                P.append(G.dome("yoke rivet", (sx2 - .08, fy * .23, zz), (0, fy, 0), .026, brass, coll, .6))
    rack = G.join(P, "pg_g4_climbing_rack" if climb else "pg_g4_hanging_rack")
    if climb:
        return rack, []
    # the two pictures on hooks: the south one (x -1.6) facing south (-y), the north one (x -3.4) facing north
    pics = []
    for name, x, face, painting in (("south", -1.6, -1, "rook"), ("north", -3.4, 1, "knight")):
        fr = pg_parts.gilt_frame("pg_g4_rack_picture_" + name, 1.3, 1.6, rail=.16, depth=.08, corners=None, canvas=True,
                                 collection=coll, picture=painting)
        fr.rotation_euler = (0, 0, 0 if face < 0 else math.pi)
        fr.location = (x, face * (PT / 2 + .07), 1.9)
        hk = []
        for hx in (-.45, .45):
            # a wire hook: from a ring on the frame's top rail up, over a mesh wire and down its far side
            base = Vector((x + hx, face * (PT / 2 + .07 - .02), 1.9 + .8 + .16 - .02))
            pts = [base, base + Vector((0, 0, .1))]
            for i in range(9):
                a_ = math.pi * i / 8
                pts.append(base + Vector((0, -face * (.035 - .035 * math.cos(a_)), .1 + .035 * math.sin(a_))))
            pts.append(pts[-1] + Vector((0, 0, -.05)))
            hk.append(G.tube("picture hook", pts, .01, wire, coll, 8))
            ring = bmesh.new()
            bmesh.ops.create_cone(ring, cap_ends=True, segments=12, radius1=.03, radius2=.03, depth=.012,
                                  matrix=Matrix.Translation(base) @ Matrix.Rotation(math.pi / 2, 4, "X"))
            hk.append(G._link("hook ring", ring, G.mat_brass(), coll))
        hk = G.join(hk, "picture hooks " + name)
        pics += [fr, hk]
    return rack, pics


def make_rail(coll):
    """The rack rail (PG_A09 cell 3) in its own frame: along x, RAIL_LEN long, its pivot the grey box's rail centre."""
    # the sheet's rail: a smooth bronze-brown iron, hardly rusted (long: blotches would repeat along it)
    iron = G._worn_metal("PG | iron (rail)", (0.10, 0.072, 0.05), (0.19, 0.14, 0.095), (0.16, 0.08, 0.035), (0.26, 0.13, 0.05),
                         0.8, 0.38, 1.0, 0.04)
    brass = G.mat_brass()
    P = []
    L = RAIL_LEN
    top, bot = 0.0, -BEAM_H
    P.append(G.box("rail top flange", (L, BEAM_W, FL_T), (0, 0, top - FL_T / 2), .014, 4, iron, coll))
    P.append(G.box("rail foot flange", (L, BEAM_W, FL_T), (0, 0, bot + FL_T / 2), .014, 4, iron, coll))
    P.append(G.box("rail web", (L - .02, WEB_T, BEAM_H - 2 * FL_T + .01), (0, 0, (top + bot) / 2), .013, 4, iron, coll))
    # fillets where web meets flanges (a rolled beam's), small wedges along
    for z, sz in ((top - FL_T, -1), (bot + FL_T, 1)):
        for fy in (-1, 1):
            P.append(G.box("rail fillet", (L - .05, .02, .02), (0, fy * (WEB_T / 2 + .006), z + sz * .006), .009, 3, iron, coll))
    # hangers: a ceiling plate (4 rivets), a square post, a saddle clamping the top flange (2 rivets each side)
    for hx in (-3.6, -1.2, 1.2, 3.6):
        P.append(G.box("ceiling plate", (.34, .34, .03), (hx, 0, HANG - .015), .013, 4, iron, coll))
        for dx in (-.11, .11):
            for dy in (-.11, .11):
                P.append(G.dome("plate rivet", (hx + dx, dy, HANG - .03), (0, 0, -1), .03, brass, coll, .6))
        P.append(G.box("hanger post", (.11, .11, HANG - .03 + .02), (hx, 0, (HANG - .03) / 2), .03, 4, iron, coll))
        P.append(G.box("saddle", (.2, BEAM_W + .04, .04), (hx, 0, .02 - .005), .018, 4, iron, coll))
        for fy in (-1, 1):
            P.append(G.box("saddle lip", (.2, .02, .07), (hx, fy * (BEAM_W / 2 + .01), -.02), .009, 3, iron, coll))
            for dx in (-.055, .055):
                P.append(G.dome("saddle rivet", (hx + dx, fy * (BEAM_W / 2 + .02), -.025), (0, fy, 0), .024, brass, coll, .6))
    # splice plates on the web where two lengths meet, and the end stops: a block across the foot flange, a wood buffer
    for sx in (0.0,):
        for fy in (-1, 1):
            P.append(G.box("splice plate", (.5, .014, BEAM_H - 2 * FL_T - .04), (sx, fy * (WEB_T / 2 + .007), (top + bot) / 2), .006, 3, iron, coll))
            for dx in (-.17, -.06, .06, .17):
                for dz in (-.09, .09):
                    P.append(G.dome("splice rivet", (sx + dx, fy * (WEB_T / 2 + .014), (top + bot) / 2 + dz), (0, fy, 0), .022, brass, coll, .6))
    for ex in (-1, 1):
        x = ex * (L / 2 - .06)
        for fy in (-1, 1):
            P.append(G.box("end stop", (.12, .07, .1), (x - ex * .04, fy * .09, bot + FL_T + .05), .03, 4, iron, coll))
            P.append(G.dome("stop bolt", (x - ex * .04, fy * .09, bot + FL_T + .1), (0, 0, 1), .025, brass, coll, .6))
    return G.join(P, "pg_g4_rack_rail")


def preview_mats():
    """Stills only: the gold slot's preview colour, the canvas slot showing pg-floor's atlas."""
    import pg_canvas
    g = k.slot("gold")
    p = next(n for n in g.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    p.inputs["Base Color"].default_value = (1.0, 0.62, 0.10, 1)
    p.inputs["Metallic"].default_value = .65
    p.inputs["Roughness"].default_value = .36
    pg_canvas.canvas_material_preview()


def main_rail(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G4 rack rail")
    bpy.context.scene.collection.children.link(coll)
    rail = make_rail(coll)
    vs = [v.co for v in rail.data.vertices]
    tri = sum(len(pp.vertices) - 2 for pp in rail.data.polygons)
    print("RAIL x %.2f..%.2f  y %.2f..%.2f  z %.2f..%.2f  tris %d" % (min(v.x for v in vs), max(v.x for v in vs),
          min(v.y for v in vs), max(v.y for v in vs), min(v.z for v in vs), max(v.z for v in vs), tri))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g4_rail.blend"))
    # the still: a 3 m piece like the sheet's cell, and the rack's carriage under it (gate 1, at rest) in a 2nd shot
    sc, cam = G.setup_scene()
    preview_mats()
    a = os.path.join(STILLS, "pg_g4_rail_%s_a.png" % ver)
    G.shoot(sc, cam, (-3.3, 0, -.12), 3.2, (1000, 560), a, view=(-0.9, -1.0, -0.12))
    G.whiten(a)
    c = os.path.join(STILLS, "pg_g4_rail_%s_c.png" % ver)
    G.shoot(sc, cam, (-4.55, 0, -.15), .9, (800, 700), c, view=(-1.0, -0.8, -0.25))
    G.whiten(c)
    rack, pics = make_rack(coll)
    rail.location = (0, 0, 0)
    rack.location = (-RAIL_X, 0, -(CEIL - HANG))
    for o in pics:
        o.location = o.location + rack.location
    vr = [rack.matrix_world @ v.co for v in rack.data.vertices]
    vl = [v.co for v in rail.data.vertices]
    # clearance: rack points inside the rail's beam box (outside the wheels' channel) should be none
    inside = sum(1 for v in vr if -RAIL_LEN / 2 < v.x < RAIL_LEN / 2 and abs(v.y) < BEAM_W / 2 - .002 and
                 (-FL_T + .002 < v.z < -.002 or -BEAM_H + .002 < v.z < -BEAM_H + FL_T - .002 or (abs(v.y) < WEB_T / 2 and -BEAM_H < v.z < 0)))
    print("RAIL rack points inside the beam's steel: %d" % inside)
    b_ = os.path.join(STILLS, "pg_g4_rail_%s_b.png" % ver)
    G.shoot(sc, cam, (-RAIL_X - .2, 0, -.25), 1.4, (900, 700), b_, view=(1.0, -0.75, 0.15))
    G.whiten(b_)
    G.side_by_side([os.path.join(REF, "pg_g4_ref_A09_3_ceiling_rail.png"), a, c, b_], os.path.join(STILLS, "pg_g4_rail_%s_cmp.png" % ver), h=520)


POLE_L, POLE_R = 2.0, .042                   # the store keeper's hook pole: shaft length to the ferrule, its radius


def tapered_tube(name, pts, radii, mat, coll, segs=14):
    """A round bar along a polyline, its radius per point; both ends capped."""
    bm = bmesh.new()
    pts = [Vector(p) for p in pts]
    rings = []
    prev_u = None
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        u = t.cross(Vector((0, 1, 0)))
        if u.length < 1e-4:
            u = t.cross(Vector((1, 0, 0)))
        u.normalize()
        if prev_u is not None and u.dot(prev_u) < 0:
            u = -u
        prev_u = u
        v = t.cross(u)
        rings.append([bm.verts.new(p + (u * math.cos(2 * math.pi * q / segs) + v * math.sin(2 * math.pi * q / segs)) * radii[i])
                      for q in range(segs)])
    for i in range(len(rings) - 1):
        for q in range(segs):
            bm.faces.new((rings[i][q], rings[i][(q + 1) % segs], rings[i + 1][(q + 1) % segs], rings[i + 1][q]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = G._link(name, bm, mat, coll, pts[-1] - pts[0])
    for f in ob.data.polygons:
        f.use_smooth = True
    return ob


def mat_pole_wood(name="PG | wood (pole)", grain=(60.0, 60.0, 1.2), knots=False):
    """The sheet's pole: a saturated honey-orange varnished wood, faint long grain (the mapping's short axis) (preview;
    slot: honey wood). knots: darker lens-shaped knots and flame figure (the step's boards)."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    L = nt.links
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = grain
    L.new(tc.outputs["Object"], mp.inputs["Vector"])
    nz = nt.nodes.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = 1.0
    nz.inputs["Detail"].default_value = 6.0
    L.new(mp.outputs["Vector"], nz.inputs["Vector"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = .35
    ramp.color_ramp.elements[0].color = (0.50, 0.19, 0.03, 1)
    ramp.color_ramp.elements[1].position = .65
    ramp.color_ramp.elements[1].color = (0.82, 0.40, 0.08, 1)
    if knots:
        # flame figure: a wave texture bent by the grain noise, a few dark lens knots (cells stretched along the grain)
        wv = nt.nodes.new("ShaderNodeTexWave")
        wv.inputs["Scale"].default_value = .35
        wv.inputs["Distortion"].default_value = 6.0
        L.new(mp.outputs["Vector"], wv.inputs["Vector"])
        mix = nt.nodes.new("ShaderNodeMath")
        mix.operation = "MULTIPLY_ADD"
        L.new(wv.outputs["Fac"], mix.inputs[0])
        mix.inputs[1].default_value = .06
        L.new(nz.outputs["Fac"], mix.inputs[2])
        L.new(mix.outputs[0], ramp.inputs["Fac"])
        ramp.color_ramp.elements[1].position = .9
        vo = nt.nodes.new("ShaderNodeTexVoronoi")
        vo.inputs["Scale"].default_value = .08
        L.new(mp.outputs["Vector"], vo.inputs["Vector"])
        kn = nt.nodes.new("ShaderNodeMapRange")
        kn.inputs["From Min"].default_value = .0
        kn.inputs["From Max"].default_value = .06
        kn.inputs["To Min"].default_value = 1.0
        kn.inputs["To Max"].default_value = 0.0
        L.new(vo.outputs["Distance"], kn.inputs["Value"])
        dk = nt.nodes.new("ShaderNodeMix")
        dk.data_type = "RGBA"
        dk.inputs["B"].default_value = (0.30, 0.10, 0.02, 1)
        L.new(kn.outputs["Result"], dk.inputs["Factor"])
        L.new(ramp.outputs["Color"], dk.inputs["A"])
        L.new(dk.outputs["Result"], b.inputs["Base Color"])
    else:
        L.new(nz.outputs["Fac"], ramp.inputs["Fac"])
        L.new(ramp.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = .38
    try:
        b.inputs["Coat Weight"].default_value = .4
        b.inputs["Coat Roughness"].default_value = .2
    except KeyError:
        pass
    return m


def make_hook_pole(coll):
    """PG_A09 cell 4: a honey-wood pole, its foot end rounded, an iron ferrule (two brass rivets) and a forged hook
    curling back over, its tip tapered and blunt. Stands on its foot at the origin, along +z."""
    wood = mat_pole_wood()
    iron = G._worn_metal("PG | iron (rail)", (0.10, 0.072, 0.05), (0.19, 0.14, 0.095), (0.16, 0.08, 0.035), (0.26, 0.13, 0.05),
                         0.8, 0.38, 1.0, 0.04)
    brass = G.mat_brass()
    P = []
    # the shaft: a rounded foot, a slight taper to the ferrule
    prof = [(0.0, 0.0)]
    for i in range(1, 7):
        a = math.pi / 2 * i / 6
        prof.append((POLE_R * math.sin(a), POLE_R * (1 - math.cos(a)) * .8))
    prof += [(POLE_R * .97, POLE_L * .5), (POLE_R * .92, POLE_L - .02), (POLE_R * .9, POLE_L + .06)]
    shaft = G.lathe_mesh("pole shaft", prof, wood, coll, 28)
    P.append(shaft)
    # the ferrule: a sleeve with rolled lips, a shoulder up into the hook's shank
    f0, f1 = POLE_L - .03, POLE_L + .07
    r = POLE_R + .007
    fprof = [(0.0, f0 - .001), (r - .005, f0), (r + .001, f0 + .005), (r + .002, f0 + .012), (r, f0 + .02), (r, f1 - .02)]
    for i in range(1, 8):                                # a rounded crown up to the hook's shank
        a = math.pi / 2 * i / 8
        fprof.append((.021 + (r - .021) * math.cos(a), f1 - .02 + .03 * math.sin(a)))
    fprof += [(.021, f1 + .02), (0.0, f1 + .02)]
    P.append(G.lathe_mesh("pole ferrule", fprof, iron, coll, 28))
    for a in (math.radians(-90 - 55), math.radians(-90 + 55)):
        n = Vector((math.cos(a), math.sin(a), 0))
        P.append(G.dome("ferrule rivet", tuple(n * (r + .001) + Vector((0, 0, (f0 + f1) / 2 + .01))), tuple(n), .011, brass, coll, .6))
    # the hook: up from the ferrule, curling back over toward -x and down, tapering to a blunt tip
    z0 = f1 + .005
    R0 = .065                                         # the bend's radius
    cx = -R0
    pts, radii = [], []
    for i in range(5):
        pts.append((0, 0, z0 + .07 * i / 4))
        radii.append(.02)
    zc = z0 + .07
    n = 28
    for i in range(1, n + 1):
        a = math.radians(205) * i / n                 # from pointing up, round over the top and down the far side
        pts.append((cx + R0 * math.cos(a), 0, zc + R0 * math.sin(a)))
        radii.append(.02 - .008 * (i / n) ** 1.3)
    # the blunt tip: a few short steps closing in
    last = Vector(pts[-1])
    d = (last - Vector(pts[-2])).normalized()
    re = radii[-1]
    for i in range(1, 7):                                 # a round blunt end
        a = math.pi / 2 * i / 6
        pts.append(tuple(last + d * (re * math.sin(a))))
        radii.append(max(re * math.cos(a), .0006))
    P.append(tapered_tube("pole hook", pts, radii, iron, coll))
    return G.join(P, "pg_g4_hook_pole")


def main_hook(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G4 hook pole")
    bpy.context.scene.collection.children.link(coll)
    pole = make_hook_pole(coll)
    vs = [v.co for v in pole.data.vertices]
    tri = sum(len(pp.vertices) - 2 for pp in pole.data.polygons)
    print("HOOK x %.3f..%.3f  y %.3f..%.3f  z %.3f..%.3f  tris %d" % (min(v.x for v in vs), max(v.x for v in vs),
          min(v.y for v in vs), max(v.y for v in vs), min(v.z for v in vs), max(v.z for v in vs), tri))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g4_hook_pole.blend"))
    sc, cam = G.setup_scene()
    # the sheet's view: the pole leaning, seen from the front a little above
    pole.rotation_euler = (0, math.radians(16), 0)
    a = os.path.join(STILLS, "pg_g4_hook_%s_a.png" % ver)
    G.shoot(sc, cam, (.3, 0, 1.12), 2.45, (500, 1000), a, view=(0.15, -1.0, 0.12))
    G.whiten(a)
    pole.rotation_euler = (0, 0, 0)
    b = os.path.join(STILLS, "pg_g4_hook_%s_b.png" % ver)
    G.shoot(sc, cam, (-.04, 0, POLE_L + .1), .34, (700, 700), b, view=(0.3, -1.0, 0.2))
    G.whiten(b)
    G.side_by_side([os.path.join(REF, "pg_g4_ref_A09_4_hook_pole.png"), a, b], os.path.join(STILLS, "pg_g4_hook_%s_cmp.png" % ver), h=700)


STEP_W, STEP_H = 4.0, 3.5                    # the 14 m step's face: StoreX0..StoreX1 wide, StoreY 10.5 .. BeamY 14 tall


def make_step_face(coll):
    """PG_A09 cell 5: the face of the store's 3.5 m step to the 14 m landing, clad in vertical honey boards with
    blunt rounded edges, a course of planks laid across the landing's front as its cap - flush with the floor and the
    face (the climbing rack slides 0.2 m in front of the face: nothing stands out of it). Frame: the face's bottom
    centre (Unity -12.5, 10.5, 95) at the origin, the face the plane y = 0 looking south (-y), the step behind (+y)."""
    vert = mat_pole_wood("PG | wood (step boards)", (7.0, 7.0, .45), True)
    across = mat_pole_wood("PG | wood (step cap)", (.45, 7.0, 7.0), True)
    shade = G._worn_metal("PG | step backing", (0.10, 0.04, 0.01), (0.14, 0.06, 0.015), (0.1, 0.04, 0.01), (0.12, 0.05, 0.01),
                          0.0, 0.7, 1.0, 0.0, False)
    P = []
    import random
    rnd = random.Random(5)
    CAP = .22                                    # the cap course's height on the face
    T = .06                                      # board thickness
    # the backing in the grooves
    P.append(G.box("step backing", (STEP_W, .02, STEP_H), (0, T + .01, STEP_H / 2), 0, 1, shade, coll))
    # the vertical boards: widths .30 - .40, a 12 mm gap, each with a big round edge
    x = -STEP_W / 2
    widths = []
    while x < STEP_W / 2 - .2:
        w = rnd.uniform(.30, .40)
        if STEP_W / 2 - (x + w) < .25:
            w = STEP_W / 2 - x
        widths.append((x, w))
        x += w
    for x, w in widths:
        h = STEP_H - CAP - .006
        dz = rnd.uniform(-.004, .004)
        dy = rnd.uniform(0, .006)               # boards not all quite flush: a hand-built face
        P.append(G.box("step board", (w - .012, T, h), (x + w / 2, T / 2 + dy, h / 2 + dz), .024, 5, vert, coll))
    # the cap: a bullnosed plank across the face's top, its top at the landing's floor, then laid planks behind it
    P.append(G.box("step cap nose", (STEP_W, .24, CAP), (0, .12, STEP_H - CAP / 2), .07, 7, across, coll))
    y = .24
    for i in range(3):
        w = rnd.uniform(.26, .32)
        P.append(G.box("step cap plank", (STEP_W, w - .01, .08), (0, y + w / 2, STEP_H - .04), .022, 5, across, coll))
        y += w
    # the sides: the end boards' outer edge (the corner's round) runs into the walls, nothing more
    ob = G.join(P, "pg_g4_step_face")
    # flat faces stay flat, only the rounds smooth (a fully smooth-shaded bevelled board reads as a round rod)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(30))
    return ob


def main_step(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G4 step face")
    bpy.context.scene.collection.children.link(coll)
    st = make_step_face(coll)
    vs = [v.co for v in st.data.vertices]
    tri = sum(len(pp.vertices) - 2 for pp in st.data.polygons)
    print("STEP x %.3f..%.3f  y %.3f..%.3f  z %.3f..%.3f  tris %d" % (min(v.x for v in vs), max(v.x for v in vs),
          min(v.y for v in vs), max(v.y for v in vs), min(v.z for v in vs), max(v.z for v in vs), tri))
    print("STEP points south of the face (y < -0.001): %d; over the floor (z > 3.5005): %d" % (
        sum(1 for v in vs if v.y < -.001), sum(1 for v in vs if v.z > STEP_H + .0005)))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g4_step_face.blend"))
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g4_step_%s_a.png" % ver)
    G.shoot(sc, cam, (0, .4, 1.9), 5.0, (1000, 900), a, view=(-0.55, -1.0, 0.5))
    G.whiten(a)
    b = os.path.join(STILLS, "pg_g4_step_%s_b.png" % ver)
    G.shoot(sc, cam, (-1.4, .2, 3.1), 1.3, (800, 800), b, view=(-0.6, -1.0, 0.45))
    G.whiten(b)
    G.side_by_side([os.path.join(REF, "pg_g4_ref_A09_5_step_face_14m.png"), a, b], os.path.join(STILLS, "pg_g4_step_%s_cmp.png" % ver), h=700)


def _append(blend, names, coll):
    with bpy.data.libraries.load(os.path.join(HERE, blend)) as (src, dst):
        dst.objects = [n for n in src.objects if n in names]
    for o in dst.objects:
        coll.objects.link(o)
    return {o.name: o for o in dst.objects}


def keeper_with_pole(coll):
    """PG_A13 cell 5 with the user's choice (12-11, "확정한 갈고리 장대"): pg-floor's split Tripo store keeper (black rook)
    without the brass crook staff he came with, holding the confirmed A09 hook pole in its place. The staff is not a
    loose part (Tripo's pieces follow its texture islands, the fist and the shaft share them): its axis is fitted from
    its foot and its upper shaft, every face near that axis goes (inside the fist too: the fist's skin is farther out),
    and the crook above the collar goes whole; the pole stands on the same axis, its foot on the floor, and fills the
    fist's holes. Returns (keeper, pole); the keeper's origin at his feet, his front -y."""
    got = _append(os.path.join("people_src", "pg_people_split.blend"), ("PG person rook storekeeper",), coll)
    got.update(_append("pg_g4_hook_pole.blend", ("pg_g4_hook_pole",), coll))
    man, pole = got["PG person rook storekeeper"], got["pg_g4_hook_pole"]
    man.location = (0, 0, 0)
    man.name = man.data.name = "pg_g4_store_keeper"
    me = man.data
    # the staff's axis: its foot (low, out at -x, in front) and its shaft between the fist and the crook's collar
    foot = [v.co.copy() for v in me.vertices if v.co.z < .30 and v.co.x < -.22 and v.co.y < -.08]
    upper = [v.co.copy() for v in me.vertices if 1.0 < v.co.z < 1.2 and v.co.x < -.33]
    a = sum(foot, Vector()) / len(foot)
    b = sum(upper, Vector()) / len(upper)
    d = (b - a).normalized()
    a = a - d * (a.z / d.z)                                   # down to the floor
    def dist(p):
        t = (p - a).dot(d)
        return (p - (a + d * t)).length, t
    rs = sorted(dist(v)[0] for v in foot)
    r_staff = rs[len(rs) // 2]
    R_CUT = r_staff + .014
    t_collar = (1.32 - a.z) / d.z                             # above this (the collar, the crook): everything of the staff
    bm = bmesh.new()
    bm.from_mesh(me)
    gone = []
    for f in bm.faces:
        c = f.calc_center_median()
        r, t = dist(c)
        if (r < R_CUT and t < t_collar) or (t >= t_collar and c.x < -.30 and c.z > 1.25 and r < .32 and c.y < .06 and
                                             not (c.x > -.33 and 1.36 < c.z < 1.645)):
            gone.append(f)
    bmesh.ops.delete(bm, geom=gone, context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    bm.to_mesh(me)
    bm.free()
    print("KEEPER staff axis foot (%.3f, %.3f) dir (%.3f, %.3f, %.3f), staff r %.3f: %d faces cut" % (a.x, a.y, d.x, d.y, d.z, r_staff, len(gone)))
    pole.parent = man
    pole.location = a
    pole.rotation_mode = 'QUATERNION'
    pole.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d)
    return man, pole


def main_keeper(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G4 store keeper")
    bpy.context.scene.collection.children.link(coll)
    man, pole = keeper_with_pole(coll)
    bpy.context.view_layer.update()
    print("KEEPER height %.2f m, pole top %.2f m, tris %d + %d" % (man.dimensions.z, max((pole.matrix_world @ v.co).z for v in pole.data.vertices),
          sum(len(pp.vertices) - 2 for pp in man.data.polygons), sum(len(pp.vertices) - 2 for pp in pole.data.polygons)))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g4_store_keeper.blend"))
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g4_keeper_%s_front.png" % ver)
    G.shoot(sc, cam, (-.15, 0, 1.05), 2.45, (700, 980), a, view=(0, -1, .1))
    G.whiten(a)
    b = os.path.join(STILLS, "pg_g4_keeper_%s_three.png" % ver)
    G.shoot(sc, cam, (-.15, 0, 1.05), 2.45, (700, 980), b, view=(-0.8, -1, .15))
    G.whiten(b)
    c = os.path.join(STILLS, "pg_g4_keeper_%s_hand.png" % ver)
    G.shoot(sc, cam, (-.36, -.05, .8), .55, (700, 700), c, view=(-0.4, -1, .2))
    G.whiten(c)
    G.side_by_side([os.path.join(REF, "pg_g4_ref_A13_5_store_keeper_black_rook.png"), a, b, c],
                   os.path.join(STILLS, "pg_g4_keeper_%s_cmp.png" % ver), h=700)


def main_climb(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G4 climbing rack")
    bpy.context.scene.collection.children.link(coll)
    rack, _ = make_rack(coll, climb=True)
    vs = [v.co.copy() for v in rack.data.vertices]
    tri = sum(len(pp.vertices) - 2 for pp in rack.data.polygons)
    print("CLIMB x %.2f..%.2f  y %.2f..%.2f  z %.2f..%.2f  tris %d" % (min(v.x for v in vs), max(v.x for v in vs),
          min(v.y for v in vs), max(v.y for v in vs), min(v.z for v in vs), max(v.z for v in vs), tri))
    # its north face lies on the step's face (Unity z 95 = its root + 0.1): nothing of it north of that
    print("CLIMB points north of the step's face (y > %.3f): %d" % (CLIMB_T / 2 + .001, sum(1 for v in vs if v.y > CLIMB_T / 2 + .001 and v.z < CLIMB_H)))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g4_climbing_rack.blend"))
    # the still: out (4.5 m east) across the step's face, under its rail
    preview_mats()
    got = _append("pg_g4_step_face.blend", ("pg_g4_step_face",), coll)
    got.update(_append("pg_g4_rail.blend", ("pg_g4_rack_rail",), coll))
    step, rail = got["pg_g4_step_face"], got["pg_g4_rack_rail"]
    step.location = (-12.5 - (-14.5 - .6), CLIMB_T / 2, 0)
    rail.location = (RAIL_X, 0, CLIMB_CEIL - HANG)
    rack.location = (PW, 0, 0)
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g4_climb_%s_out.png" % ver)
    G.shoot(sc, cam, (2.4, 0, 3.4), 8.4, (1000, 1000), a, view=(-0.35, -1.0, 0.18))
    G.whiten(a)
    rack.location = (0, 0, 0)
    b = os.path.join(STILLS, "pg_g4_climb_%s_close.png" % ver)
    G.shoot(sc, cam, (-.6, 0, 2.9), 1.8, (900, 900), b, view=(-0.5, -1.0, 0.25))
    G.whiten(b)
    G.side_by_side([os.path.join(REF, "pg_g4_ref_A09_1_rack_front.png"), a, b], os.path.join(STILLS, "pg_g4_climb_%s_cmp.png" % ver), h=700)


# The stored racks (RackStore's "PG stored rack": 4.4 x 3.4 x 0.05 pictures every 0.7 m in the bay, seen through the
# slots): the confirmed rack's look made light - a thinner riveted frame, the mesh one cut-out plane (slot "PG | mesh",
# its diamonds drawn by its UVs), 0 - 2 pictures a face; the hanger rods a separate unit-length model (Unity stretches
# it to the ceiling: the bay floor runs 9.5 .. 10.5). Pivot: the grey box's centre; faces north / south (y).
SR_W, SR_H, SR_T, SR_POST = 4.4, 3.4, .06, .15
SR_HANG = {"a": (), "b": (("south", "queen", 0.0, 0.0, 1.2, 1.5), ("north", "palace", 0.3, .1, 1.7, 1.13)),
           "c": (("south", "bishop", -1.05, .05, .9, 1.2), ("south", "crown", .95, -.1, .8, 1.05),
                 ("north", "new_king", -.6, 0.0, 1.0, 1.35))}


def mesh_plane(name, w, h, cell, coll):
    """One plane w x h (x, z) in the PG | mesh slot, UVs turned 45 degrees so the tile's square grid draws diamonds
    `cell` metres across (the tile holds 8 cells; pg_kit's previews read 1 UV unit as the tile's 0.4 m)."""
    bm = bmesh.new()
    vs = [bm.verts.new((x, 0, z)) for x, z in ((-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2))]
    f = bm.faces.new(vs)
    uv = bm.loops.layers.uv.new("UVMap")
    k_ = .4 / (8 * cell * math.sqrt(2))
    for l in f.loops:
        x, z = l.vert.co.x, l.vert.co.z
        l[uv].uv = ((x + z) * k_, (z - x) * k_)
    return k.new_object(name, bm, coll, ("mesh",))


def plate(name, outline, t, y, mat, coll, bev=.005, segs=3):
    """A flat plate: the closed outline [(x, z), ...] (any winding), t thick about the plane y, every edge rounded."""
    bm = bmesh.new()
    lo = [bm.verts.new((x, y - t / 2, z)) for x, z in outline]
    hi = [bm.verts.new((x, y + t / 2, z)) for x, z in outline]
    bm.faces.new(lo)
    bm.faces.new(list(reversed(hi)))
    n = len(outline)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bev > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bev, segments=segs, profile=.5, affect='EDGES', clamp_overlap=True)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    return G._link(name, bm, mat, coll, (1, 0, 0))


def make_stored_rack(coll, variant):
    iron = G._worn_metal("PG | iron (rack)", (0.075, 0.055, 0.04), (0.16, 0.12, 0.085), (0.16, 0.07, 0.03), (0.28, 0.13, 0.05),
                         0.75, 0.45, 1.0, 0.2)
    brass = G.mat_brass()
    P = []
    W, H, T, PO = SR_W, SR_H, SR_T, SR_POST
    x0, x1, z0, z1 = -W / 2, W / 2, -H / 2, H / 2
    P.append(G.box("stored post", (PO, T, H), (x0 + PO / 2, 0, 0), .028, 5, iron, coll))
    P.append(G.box("stored post", (PO, T, H), (x1 - PO / 2, 0, 0), .028, 5, iron, coll))
    P.append(G.box("stored rail", (W - 2 * PO + .02, T * .9, PO), (0, 0, z1 - PO / 2), .028, 5, iron, coll))
    P.append(G.box("stored rail", (W - 2 * PO + .02, T * .9, PO), (0, 0, z0 + PO / 2), .028, 5, iron, coll))
    PL = .012
    for cx in (x0, x1):
        for cz in (z0, z1):
            sx, sz = (1 if cx == x0 else -1), (1 if cz == z0 else -1)
            for fy in (-1, 1):
                yy = fy * (T / 2 + PL / 2)
                w_, l_ = PO + .03, .36                # one L plate over the post and the rail, its inner corner rounded
                ol = [(0, 0), (l_, 0), (l_, w_), (w_ + .03, w_)]
                for i in range(1, 6):                 # the fillet in the L's inside corner
                    a_ = math.pi / 2 * i / 6
                    ol.append((w_ + .03 - .03 * math.sin(a_), w_ + .03 - .03 * math.cos(a_)))
                ol += [(w_, w_ + .03), (w_, l_), (0, l_)]
                ol = [(cx + sx * u, cz + sz * v) for u, v in ol]
                P.append(plate("stored gusset", ol, PL, yy, iron, coll, .0055, 3))
                for dx, dz in ((PO / 2, PO / 2), (.29, PO / 2), (PO / 2, .29)):
                    P.append(G.dome("rivet", (cx + sx * dx, fy * (T / 2 + PL), cz + sz * dz), (0, fy, 0), .03, brass, coll, .6))
    for fy in (-1, 1):
        for cx in (x0 + PO / 2, x1 - PO / 2):
            for i in range(5):
                P.append(G.dome("rivet", (cx, fy * T / 2, z0 + .6 + (H - 1.2) * i / 4), (0, fy, 0), .03, brass, coll, .6))
        for cz in (z0 + PO / 2, z1 - PO / 2):
            for i in range(7):
                P.append(G.dome("rivet", (x0 + .6 + (W - 1.2) * i / 6, fy * T * .45, cz), (0, fy, 0), .03, brass, coll, .6))
    # a flat border bar round the opening on both faces: it covers the mesh's cut edge where it meets the frame
    bx0, bx1, bz0, bz1 = x0 + PO, x1 - PO, z0 + PO, z1 - PO
    for fy in (-1, 1):
        yy = fy * .011
        for z in (bz0 + .02, bz1 - .02):
            P.append(G.box("mesh border", (bx1 - bx0 + .01, .01, .045), (0, yy, z), .004, 2, iron, coll))
        for x in (bx0 + .02, bx1 - .02):
            P.append(G.box("mesh border", (.045, .01, bz1 - bz0 + .01), (x, yy, 0), .004, 2, iron, coll))
    # the head: two hanger eyes on the top rail (the rods' feet)
    for hx in (x0 + .3, x1 - .3):
        # the lug: a plate flaring into the rail (sunk into it), its top round; the rod's clevis over it on a bolt
        ol = [(-.11, -.03), (.11, -.03), (.065, .05), (.065, .1)]
        for i in range(1, 12):
            a_ = math.pi * i / 12
            ol.append((.065 * math.cos(a_), .1 + .065 * math.sin(a_)))
        ol.append((-.065, .1))
        ol.append((-.065, .05))
        P.append(plate("hanger lug", [(hx + u, z1 + v) for u, v in ol], .03, 0, iron, coll, .009, 4))
        for fy in (-1, 1):
            cl = [(-.05, .06)]
            for i in range(0, 13):
                a_ = math.pi * i / 12
                cl.append((.05 * math.cos(math.pi - a_), .11 + .05 * math.sin(math.pi - a_) * 0 + .06 * math.sin(a_)))
            cl.append((.05, .06))
            P.append(plate("clevis cheek", [(hx + u, z1 + v) for u, v in cl], .012, fy * .023, iron, coll, .004, 2))
            P.append(G.dome("clevis bolt", (hx, fy * .03, z1 + .1), (0, fy, 0), .024, brass, coll, .6))
        P.append(G.cyl("clevis bolt", 'Y', .016, .07, (hx, 0, z1 + .1), 12, .003, brass, coll))
        P.append(G.box("clevis head", (.1, .06, .05), (hx, 0, z1 + .19), .02, 4, iron, coll))
        P.append(G.cyl("rod collar", 'Z', .032, .04, (hx, 0, z1 + .23), 16, .008, iron, coll))
        P.append(G.cyl("rod stub", 'Z', .022, .14, (hx, 0, z1 + .31), 12, 0, iron, coll))
    # each picture's two wire hooks: from a brass ring on the frame's top over a mesh wire (as the confirmed rack's)
    wire = G.mat_iron()
    for face, painting, px, pz, w, h in SR_HANG[variant]:
        fy = -1 if face == "south" else 1
        cx = px if fy < 0 else -px
        for hx in (-w * .3, w * .3):
            base = Vector((cx + hx, fy * (T / 2 + .03), pz + h / 2 + .13 - .02))
            pts = [base, base + Vector((0, 0, .09))]
            for i in range(9):
                a_ = math.pi * i / 8
                pts.append(base + Vector((0, -fy * (.03 - .03 * math.cos(a_)), .09 + .03 * math.sin(a_))))
            pts.append(pts[-1] + Vector((0, 0, -.045)))
            P.append(G.tube("picture hook", pts, .009, wire, coll, 8))
            ring = bmesh.new()
            bmesh.ops.create_cone(ring, cap_ends=True, segments=12, radius1=.026, radius2=.026, depth=.01,
                                  matrix=Matrix.Translation(base) @ Matrix.Rotation(math.pi / 2, 4, "X"))
            P.append(G._link("hook ring", ring, brass, coll))
    rack = G.join(P, "pg_g4_stored_rack_" + variant)
    mp = mesh_plane("pg_g4_stored_rack_%s mesh" % variant, W - 2 * PO + .02, H - 2 * PO + .02, .18, coll)
    mp.parent = rack
    pics = []
    for face, painting, px, pz, w, h in SR_HANG[variant]:
        fy = -1 if face == "south" else 1
        fr = pg_parts.gilt_frame("pg_g4_stored_picture_%s_%s" % (variant, painting), w, h, rail=.13, depth=.06, corners=None,
                                 canvas=True, collection=coll, picture=painting)
        fr.rotation_euler = (0, 0, 0 if fy < 0 else math.pi)
        fr.location = (px if fy < 0 else -px, fy * (T / 2 + .05), pz)
        fr.parent = rack
        pics.append(fr)
    return rack, mp, pics


def make_stored_rods(coll):
    """The stored racks' hanger rods: two round iron rods 1 m long from the rack's top (z 0) up, at its eyes; Unity
    scales the model in height to the ceiling (they end in it)."""
    iron = G._worn_metal("PG | iron (rack)", (0.075, 0.055, 0.04), (0.16, 0.12, 0.085), (0.16, 0.07, 0.03), (0.28, 0.13, 0.05),
                         0.75, 0.45, 1.0, 0.2)
    P = [G.cyl("hanger rod", 'Z', .022, 1.0, (hx, 0, .5), 12, 0, iron, coll) for hx in (-SR_W / 2 + .3, SR_W / 2 - .3)]
    return G.join(P, "pg_g4_stored_rack_rods")


def mesh_cutout_preview():
    """Stills: the PG | mesh slot cut out where its tile is light (Unity: alpha cut-out, both sides)."""
    m = k.slot("mesh")
    nt = m.node_tree
    out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tex = next((n for n in nt.nodes if n.type == "TEX_IMAGE" and "Albedo" in n.image.name), None)
    if tex is None:
        return
    th = nt.nodes.new("ShaderNodeMath")              # the tile's alpha is the cut (its holes alpha 0)
    th.operation = "LESS_THAN"
    th.inputs[1].default_value = .5
    nt.links.new(tex.outputs["Alpha"], th.inputs[0])
    for l in list(nt.links):                          # its alpha is the cut here, not the smoothness
        if l.from_socket == tex.outputs["Alpha"] and l.to_node != th:
            nt.links.remove(l)
    bsdf.inputs["Roughness"].default_value = .5
    tr = nt.nodes.new("ShaderNodeBsdfTransparent")
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(th.outputs["Value"], mix.inputs["Fac"])
    nt.links.new(bsdf.outputs[0], mix.inputs[1])     # the wires (alpha 1)
    nt.links.new(tr.outputs[0], mix.inputs[2])       # the holes (alpha 0): Fac 1
    nt.links.new(mix.outputs[0], out.inputs["Surface"])
    m.use_backface_culling = False


def main_stored(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G4 stored racks")
    bpy.context.scene.collection.children.link(coll)
    made = {}
    for v in ("a", "b", "c"):
        made[v] = make_stored_rack(coll, v)
    rods = make_stored_rods(coll)
    for v, (r, mp, pics) in made.items():
        tri = sum(len(pp.vertices) - 2 for o in [r, mp] + pics for pp in o.data.polygons)
        print("STORED %s  %.2f x %.2f x %.2f  tris %d (with its pictures)" % (v, r.dimensions.x, r.dimensions.y, r.dimensions.z, tri))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g4_stored_racks.blend"))
    preview_mats()
    k.preview_materials()
    mesh_cutout_preview()
    # the bay's row: a, b, c, b, a at 0.7 m (the grey box's), rods up 3.3 m
    order = ("a", "b", "c", "b", "a")
    row = []
    for i, v in enumerate(order):
        if i < 3:
            r = made[v][0]
        else:
            r = made[v][0].copy()
            coll.objects.link(r)
            for ch in made[v][0].children:
                c2 = ch.copy()
                coll.objects.link(c2)
                c2.parent = r
                for gch in ch.children:               # the canvases (the frames' children)
                    g2 = gch.copy()
                    coll.objects.link(g2)
                    g2.parent = c2
        r.location = (0, i * .7, 0)
        rr = rods.copy() if i else rods
        if i:
            coll.objects.link(rr)
        rr.location = (0, i * .7, SR_H / 2 + .1)
        rr.scale = (1, 1, 3.3)
        rr.parent = r
        rr.location = (0, 0, SR_H / 2 + .36)
        row.append(r)
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g4_stored_%s_row.png" % ver)
    G.shoot(sc, cam, (0, 1.4, 1.2), 7.2, (1100, 1000), a, view=(1.0, -0.9, 0.25))
    G.whiten(a)
    # each variant alone, its south face, then b's north face
    shots = []
    for show, view, tag in ((1, (0.1, -1.0, 0.08), "b"), (2, (0.1, -1.0, 0.08), "c"), (1, (-0.1, 1.0, 0.08), "b_north")):
        for i, o in enumerate(row):
            for ob in [o] + list(o.children_recursive):
                ob.hide_render = i != show
        f = os.path.join(STILLS, "pg_g4_stored_%s_%s.png" % (ver, tag))
        G.shoot(sc, cam, (0, row[show].location.y, .2), 5.0, (1000, 900), f, view=view)
        G.whiten(f)
        shots.append(f)
    for i, o in enumerate(row):
        for ob in [o] + list(o.children_recursive):
            ob.hide_render = i != 0
    f = os.path.join(STILLS, "pg_g4_stored_%s_joint.png" % ver)
    G.shoot(sc, cam, (SR_W / 2 - .35, 0, SR_H / 2 - .05), 1.0, (900, 900), f, view=(0.35, -1.0, 0.25))
    G.whiten(f)
    shots.append(f)
    G.side_by_side([os.path.join(REF, "pg_g4_ref_A09_1_rack_front.png"), a] + shots, os.path.join(STILLS, "pg_g4_stored_%s_cmp.png" % ver), h=620)


# The slots in the store bay wall (WestWall's "PG store bay wall": 0.5 m thick, x -15 .. -14.5) the racks slide through:
# a gate slot 0.3 m wide, PanelH + .05 tall, with the carriage's slot 1.5 x 0.3 over it; the climb's slot 0.3 wide from
# StoreY to BeamY + .05. Lined in iron: channel jambs riveted to the passage face, a sill with brass guide rollers each
# side of the panel, a lintel band. Pivot: the passage face (x 0, the wall going -x), the slot's centre (y), its floor (z).
WALL_T, SLOT_W = .5, .3


def make_slot(coll, kind):
    iron = G._worn_metal("PG | iron (rack)", (0.075, 0.055, 0.04), (0.16, 0.12, 0.085), (0.16, 0.07, 0.03), (0.28, 0.13, 0.05),
                         0.75, 0.45, 1.0, 0.2)
    brass = G.mat_brass()
    P = []
    hw = SLOT_W / 2
    if kind == "gate":
        H, top_w, top_h = PH + .05, 1.5, .3
    else:
        H, top_w, top_h = CLIMB_H + .05, 0.0, 0.0
    FL, FT, LT = .14, .02, .012                        # face flange width, its thickness, the reveal liner
    # the reveals: an iron liner on each side of the slot through the wall, and its flange on the passage face
    for sy in (-1, 1):
        P.append(G.box("slot liner", (WALL_T, LT, H), (-WALL_T / 2, sy * (hw - LT / 2), H / 2), .004, 2, iron, coll))
        P.append(G.box("slot flange", (FT, FL, H + (0 if top_w else FL)), (FT / 2, sy * (hw + FL / 2 - .01), (H + (0 if top_w else FL)) / 2),
                       .008, 3, iron, coll))
        for i in range(7):
            z = .25 + (H - .5) * i / 6
            P.append(G.dome("rivet", (FT, sy * (hw + FL / 2), z), (1, 0, 0), .028, brass, coll, .6))
    # the sill: a worn iron plate across the slot's foot, two brass guide rollers each side of the panel at both faces
    P.append(G.box("slot sill", (WALL_T + .06, SLOT_W + 2 * FL - .02, .03), (-WALL_T / 2 + .03, 0, .015), .01, 3, iron, coll))
    for x in (-.08, -WALL_T + .08):
        for sy in (-1, 1):
            P.append(G.cyl("guide roller", 'Z', .04, .12, (x, sy * .095, .09), 16, .01, brass, coll))
            P.append(G.cyl("roller pin", 'Z', .014, .16, (x, sy * .095, .1), 8, .003, iron, coll))
    if top_w:
        # the carriage's slot: its own liner round the wide opening, the flange framing it on the passage face
        z0, z1, hw2 = H, H + top_h, top_w / 2
        for sy in (-1, 1):
            P.append(G.box("carriage liner", (WALL_T, LT, top_h), (-WALL_T / 2, sy * (hw2 - LT / 2), (z0 + z1) / 2), .004, 2, iron, coll))
            P.append(G.box("carriage flange", (FT, FL, top_h + FL), (FT / 2, sy * (hw2 + FL / 2 - .01), (z0 + z1 + FL) / 2), .008, 3, iron, coll))
            # the step where the narrow slot widens: a shoulder plate with a rounded inside corner
            P.append(G.box("slot shoulder", (FT, hw2 - hw, FL * .7), (FT / 2, sy * (hw + (hw2 - hw) / 2), z0 - FL * .35 + .01),
                           .008, 3, iron, coll))
            P.append(G.box("carriage ledge", (WALL_T, hw2 - hw, LT), (-WALL_T / 2, sy * (hw + (hw2 - hw) / 2), z0 - LT / 2), .004, 2, iron, coll))
            for i in range(3):
                P.append(G.dome("rivet", (FT, sy * (hw + .12 + (hw2 - hw - .24) * i / 2), z0 - FL * .35 + .01), (1, 0, 0), .026, brass, coll, .6))
        for a_, b_ in ((-top_w / 2, SLIT_GATE[0]), (SLIT_GATE[1], top_w / 2)):   # its top, open where the slit goes up
            P.append(G.box("carriage liner top", (WALL_T, b_ - a_, LT), (-WALL_T / 2, (a_ + b_) / 2, z1 + LT / 2), .004, 2, iron, coll))
        lw, lz = top_w + 2 * FL, z1
    else:
        lw, lz = SLOT_W + 2 * FL, H                    # its top is the slit's foot: open
    # the lintel: a riveted band over the whole opening, its ends rounded off
    sl = SLIT_GATE if top_w else SLIT_CLIMB            # the lintel in two, either side of the slit
    for a_, b_ in ((-(lw + .16) / 2, sl[0]), (sl[1], (lw + .16) / 2)):
        P.append(G.box("slot lintel", (FT * 1.5, b_ - a_, .2), (FT * .75, (a_ + b_) / 2, lz + .1), .012, 4, iron, coll))
        n = max(1, int((b_ - a_) / .3))
        for i in range(n):
            P.append(G.dome("rivet", (FT * 1.5, a_ + (b_ - a_) * (i + .5) / n, lz + .1), (1, 0, 0), .03, brass, coll, .6))
    return G.join(P, "pg_g4_slot_" + kind)


def main_slot(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G4 slots")
    bpy.context.scene.collection.children.link(coll)
    gate, climb = make_slot(coll, "gate"), make_slot(coll, "climb")
    for o in (gate, climb):
        tri = sum(len(pp.vertices) - 2 for pp in o.data.polygons)
        print("SLOT %s  %.2f x %.2f x %.2f  tris %d" % (o.name, o.dimensions.x, o.dimensions.y, o.dimensions.z, tri))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g4_slots.blend"))
    # the stills: each slot in a plaster wall (the grey box's), the confirmed racks through them half out
    got = _append("pg_g4_rack.blend", ("pg_g4_hanging_rack", "picture hooks south", "picture hooks north",
                                         "pg_g4_rack_picture_south canvas", "pg_g4_rack_picture_south",
                                         "pg_g4_rack_picture_north canvas", "pg_g4_rack_picture_north"), coll)
    got.update(_append("pg_g4_climbing_rack.blend", ("pg_g4_climbing_rack",), coll))
    rack, crack = got["pg_g4_hanging_rack"], got["pg_g4_climbing_rack"]
    preview_mats()
    k.preview_materials()
    plaster = k.slot("plaster")

    def wall(y0, y1, holes, at):
        # boxes round rectangular holes (y0, y1, z0, z1) in the wall x -0.5 .. 0, z 0 .. 5.5, shifted by at
        cuts = sorted({y0, y1} | {h[0] for h in holes} | {h[1] for h in holes})
        for a, c in zip(cuts, cuts[1:]):
            zs = [0.0]
            for h in sorted(holes, key=lambda h: h[2]):
                if h[0] <= a and c <= h[1]:
                    zs += [h[2], h[3]]
            zs.append(5.5)
            for z0, z1 in zip(zs[0::2], zs[1::2]):
                if z1 - z0 > .001:
                    G.box("wall", (WALL_T, c - a, z1 - z0), (at.x - WALL_T / 2, at.y + (a + c) / 2, at.z + (z0 + z1) / 2), 0, 1, plaster, coll)

    from mathutils import Vector as V_
    wall(-2.5, 2.5, [(-.15, .15, 0, PH + .05), (-.75, .75, PH + .05, PH + .35)], V_((0, 0, 0)))
    wall(-2.5, 2.5, [(-.15, .15, 0, CLIMB_H + .05)], V_((0, 7, 0)))
    G.box("floor", (6, 13, .1), (0, 3.5, -.05), 0, 1, plaster, coll)
    dark = bpy.data.materials.new("bay dark")
    dark.diffuse_color = (.04, .03, .025, 1)
    dark.use_nodes = True
    next(n for n in dark.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (.035, .028, .022, 1)
    G.box("the bay's dark", (.1, 13, 6), (-2.5, 3.5, 3), 0, 1, dark, coll)
    climb.location = (0, 7, 0)
    # the racks (their frame: x along the slide, the panel's mesh from x -PW to 0) half through, into the passage (+x)
    rack.location = (2.2, 0, FOOT * 0)
    crack.location = (2.2, 7, 0)
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g4_slot_%s_gate.png" % ver)
    G.shoot(sc, cam, (.6, 0, 2.3), 6.6, (1000, 1100), a, view=(1.0, -.7, .2))
    G.whiten(a)
    b = os.path.join(STILLS, "pg_g4_slot_%s_climb.png" % ver)
    G.shoot(sc, cam, (.6, 7, 2.1), 6.0, (900, 1100), b, view=(1.0, -.7, .2))
    G.whiten(b)
    rack.hide_render = True
    for ch in rack.children_recursive:
        ch.hide_render = True
    c = os.path.join(STILLS, "pg_g4_slot_%s_empty.png" % ver)
    G.shoot(sc, cam, (0, 0, 2.1), 4.8, (900, 1100), c, view=(1.0, -.15, .08))
    G.whiten(c)
    d = os.path.join(STILLS, "pg_g4_slot_%s_foot.png" % ver)
    G.shoot(sc, cam, (-.2, 0, .2), 1.0, (900, 900), d, view=(1.0, -.6, .7))
    G.whiten(d)
    G.side_by_side([os.path.join(REF, "pg_g4_ref_A09_1_rack_front.png"), a, b, c, d], os.path.join(STILLS, "pg_g4_slot_%s_cmp.png" % ver), h=640)


# The store passage's west wall (WestWall's "PG store bay wall", its passage face x = StoreX0 -14.5, z 78 .. 105.5, up to
# the store ceiling LoftY 17.5): PG_A07's half-timbered wall - honey timber posts, a sill on the floor (up the ramp), a
# girt over the slots' lintels and a top plate under the ceiling, knee braces, iron bolts; plaster between, holes where
# the slots are (the slot models line them). Model frame: x = Unity x + 14.5 (the face at 0, the passage +x), y = Unity z
# - 78, z = Unity y (heights absolute). Pictures only: nothing stands more than 0.12 m into the passage.
PZ0, PZ1, P_CEIL, GIRT_Y = 78.0, 105.5, 17.5, 14.55
GATE_Z, CLIMB_Z = (86.5, 90.5), 94.9


def pass_floor(z):
    if z < 84: return 9.5
    if z < 94: return 9.5 + (z - 84) / 10
    if z < 95: return 10.5
    return 14.0


def pass_holes():
    """The bay wall's slots as (z0, z1, y0, y1), Unity numbers (PortraitGalleryBuilder.WestWall)."""
    h = []
    for z in GATE_Z:
        f = pass_floor(z)
        h += [(z - .15, z + .15, f, f + PH + .05), (z - .75, z + .75, f + PH + .05, f + PH + .35)]
    h.append((CLIMB_Z - .15, CLIMB_Z + .15, 10.5, 14.05))
    return h + pass_slits()


SLIT_GATE, SLIT_CLIMB = (-.2, .26), (-.15, .15)        # about the slot's centre: the hangers (+0.08) and the rail


def pass_slits():
    """The slits up from each slot to the ceiling (12-12): a sliding rack's passage-side hanger and the rails cross the
    wall above the grey box's slots, so the dressing opens a narrow slit for them (the grey box wall stays behind)."""
    h = []
    for z in GATE_Z:
        f = pass_floor(z)
        h.append((z + SLIT_GATE[0], z + SLIT_GATE[1], f + PH + .35, P_CEIL))
    h.append((CLIMB_Z + SLIT_CLIMB[0], CLIMB_Z + SLIT_CLIMB[1], 14.05, P_CEIL))
    return h


def knee(name, xc, t, zp, yb, sz, L, w, mat, coll, sink=.02):
    """A timber knee brace in a wall (the wall's plane: Blender y = Unity z - PZ0, z up; t thick along x about xc), from
    the post's side face (Unity z = zp) up to the beam's underside (height yb), leaning sz (+-1) along z; its ends cut
    along the post's face and the beam's underside and sunk `sink` into them, so it sits housed in both (PG_A07)."""
    d = Vector((sz * L, L)).normalized()
    n = Vector((-d.y, d.x))
    p0 = Vector((zp, yb - L))
    pts = []
    for off in (w / 2, -w / 2):
        a = p0 + n * off
        t_post = ((zp - sz * sink) - a.x) / d.x          # where this edge meets the post's face (sunk into it)
        t_beam = ((yb + sink) - a.y) / d.y               # and the beam's underside
        pts.append((a + d * t_post, a + d * t_beam))
    (a0, a1), (b0, b1) = pts
    ring = [a0, a1, b1, b0]
    bm = bmesh.new()
    lo = [bm.verts.new((xc - t / 2, q.x - PZ0, q.y)) for q in ring]
    hi = [bm.verts.new((xc + t / 2, q.x - PZ0, q.y)) for q in ring]
    bm.faces.new(lo)
    bm.faces.new(list(reversed(hi)))
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=.03, segments=min(4, G.BOX_SEGS_MAX), profile=.5, affect='EDGES', clamp_overlap=True)
    return G._link(name, bm, mat, coll, (0, d.x, d.y))      # the grain along the brace


def make_west_wall(coll):
    wood, plaster = k.slot("wood"), k.slot("plaster")
    iron = G.mat_iron()
    P = []
    PW_, PT_ = .3, .2                                   # post width, how far the timber stands proud (A07's chunky timber)
    yz = lambda z: z - PZ0
    # posts: either side of every slot (clear of its flange and lintel), the ends, and between
    posts = [78.12, 80.4, 82.7, 84.4]
    for z in GATE_Z:
        posts += [z - 1.06, z + 1.06]
    posts += [CLIMB_Z - .5, CLIMB_Z + .5, 97.6, 100.2, 102.8, 105.38]
    posts = sorted(posts)

    def bottom(z):                                      # a post's foot: the floor, or the landing past the step
        return pass_floor(z)

    for z in posts:
        y0 = bottom(z)
        for sb in (-1, 1):
            P.append(G.box("post", (PT_, PW_ / 2, P_CEIL - y0), (PT_ / 2, yz(z) + sb * PW_ / 4, (P_CEIL + y0) / 2), .03, 5, wood, coll))
    # the sill, following the floor (flat, up the ramp, the step, the landing)
    SH = .24
    gaps = [(h[0] - .3, h[1] + .3) for h in pass_holes() if h[1] - h[0] < .5]   # the slots' feet (and their flanges)
    stops = sorted({78.0, 84.0, 94.0, 95.0} | {g[0] for g in gaps} | {g[1] for g in gaps})
    for za, zb in zip(stops, stops[1:]):
        if zb > 95.0 + 1e-4 or any(g[0] - 1e-4 <= za and zb <= g[1] + 1e-4 for g in gaps):
            continue
        fa, fb = pass_floor(za + 1e-4), pass_floor(zb - 1e-4)
        if 84 <= za and zb <= 94:
            fa, fb = 9.5 + (za - 84) / 10, 9.5 + (zb - 84) / 10
        P.append(G.strut("sill", (PT_ * .45, yz(za), fa + SH / 2), (PT_ * .45, yz(zb), fb + SH / 2), SH, PT_ * .9, (1, 0, 0), wood, coll, .035))
    L0 = CLIMB_Z + .45                                  # the landing's sill: clear of the climb slot's flange
    P.append(G.box("sill", (PT_ * .9, PZ1 - L0, SH), (PT_ * .45, yz((L0 + PZ1) / 2), 14.0 + SH / 2), .035, 4, wood, coll))
    # the girt (over every lintel) and the top plate (under the ceiling)
    runs = [PZ0]
    for h in pass_slits():
        runs += [h[0], h[1]]
    runs.append(PZ1)
    for za, zb in zip(runs[0::2], runs[1::2]):          # the girt and the plate stop at each slit, their ends shod in iron
        if zb - za < .05:
            continue
        P.append(G.box("girt", (PT_ * .9, zb - za, .28), (PT_ * .45, yz((za + zb) / 2), GIRT_Y), .04, 5, wood, coll))
        for hb in (0, 1):                               # the top plate: two boards, one over the other
            P.append(G.box("top plate", (PT_ * 1.1, zb - za, .18), (PT_ * .55, yz((za + zb) / 2), P_CEIL - .09 - .18 * hb), .035, 5, wood, coll))
    rk = G._worn_metal("PG | iron (rack)", (0.075, 0.055, 0.04), (0.16, 0.12, 0.085), (0.16, 0.07, 0.03), (0.28, 0.13, 0.05),
                       0.75, 0.45, 1.0, 0.2)
    brass = G.mat_brass()
    for h in pass_slits():
        z0, z1, y0, y1 = h
        for zz, sz in ((z0, -1), (z1, 1)):
            # a liner through the wall, a flange on the passage face over the cut timber's ends, rivets
            P.append(G.box("slit liner", (.5, .012, y1 - y0), (-.25, yz(zz) - sz * .006, (y0 + y1) / 2), .004, 2, rk, coll))
            P.append(G.box("slit flange", (.02, .1, y1 - y0), (PT_ * 1.1 + .01, yz(zz) + sz * .045, (y0 + y1) / 2), .007, 3, rk, coll))
            P.append(G.box("slit flange back", (PT_ * 1.1, .02, y1 - y0), (PT_ * .55, yz(zz) + sz * .01, (y0 + y1) / 2), .006, 2, rk, coll))
            n = max(2, int((y1 - y0) / .5))
            for i in range(n):
                P.append(G.dome("rivet", (PT_ * 1.1 + .02, yz(zz) + sz * .05, y0 + .2 + (y1 - y0 - .4) * i / (n - 1)), (1, 0, 0), .026, brass, coll, .6))
    # knee braces: under the top plate and under the girt, each side of each post (where the bay allows)
    holes = pass_holes()

    def clear(z0, z1, y0, y1):
        m = lambda h: .12 if h[3] >= P_CEIL - 1e-4 else .32          # a slit only needs room for its flange
        return all(z1 < h[0] - m(h) or z0 > h[1] + m(h) or y1 < h[2] or y0 > h[3] + .25 for h in holes)

    BR = .5
    for i, z in enumerate(posts):
        for sz in (-1, 1):
            zn = z + sz * (PW_ / 2 + BR)
            if not (PZ0 + .05 < zn < PZ1 - .05):
                continue
            nb = posts[i + sz] if 0 <= i + sz < len(posts) else None
            if nb is None or abs(nb - z) < 2 * BR + .5:
                continue
            for ytop in (P_CEIL - .36, GIRT_Y - .14):
                if ytop < bottom(z) + 1.2:
                    continue
                if not clear(min(z, zn), max(z, zn), ytop - BR, ytop):
                    continue
                a = (PT_ * .45, yz(z + sz * PW_ / 2), ytop - BR)
                b = (PT_ * .45, yz(zn), ytop)
                P.append(knee("knee brace", PT_ * .42, PT_ * .7, z + sz * PW_ / 2, ytop, sz, BR, .18, wood, coll))
    # bolts: where the girt, the plate and the sill cross each post
    for z in posts:
        for y in (P_CEIL - .15, GIRT_Y, bottom(z) + SH / 2):
            if y < bottom(z) + .05:
                continue
            P.append(G.cyl("bolt washer", 'X', .055, .012, (PT_ + .004, yz(z), y), 16, .004, iron, coll))
            P.append(G.dome("bolt", (PT_ + .01, yz(z), y), (1, 0, 0), .04, iron, coll, .6))
    frame = G.join(P, "pg_g4_store_wall_west")
    # the plaster: one face just behind the timber, cut round the slots; its bottom on the floor line
    bm = bmesh.new()
    cuts = sorted({PZ0, PZ1, 84.0, 94.0, 95.0} | {h[0] for h in holes} | {h[1] for h in holes})
    xs = .02
    for za, zb in zip(cuts, cuts[1:]):
        if zb - za < .001:
            continue
        zm = (za + zb) / 2
        spans = []
        y = None
        cover = sorted([h for h in holes if h[0] <= za + 1e-4 and zb <= h[1] + 1e-4], key=lambda h: h[2])
        lo_a, lo_b = pass_floor(za + 1e-4), pass_floor(zb - 1e-4)
        if za >= 95.0 - 1e-4:
            lo_a = lo_b = 14.0
        elif za >= 84 - 1e-4 and zb <= 94 + 1e-4:
            lo_a, lo_b = 9.5 + (za - 84) / 10, 9.5 + (zb - 84) / 10
        ya = (lo_a, lo_b)
        for h in cover:
            spans.append((ya, (h[2], h[2])))
            ya = (h[3], h[3])
        spans.append((ya, (P_CEIL, P_CEIL)))
        for (y0a, y0b), (y1a, y1b) in spans:
            if y1a - y0a < .001:
                continue
            vs = [bm.verts.new((xs, yz(za), y0a)), bm.verts.new((xs, yz(zb), y0b)),
                  bm.verts.new((xs, yz(zb), y1b)), bm.verts.new((xs, yz(za), y1a))]
            bm.faces.new(vs)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    pl = k.new_object("pg_g4_store_wall_west plaster", bm, coll, ("plaster",))
    k.surface_uvs(pl)
    pl.parent = frame
    return frame, pl, posts


def main_wall(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G4 store walls")
    bpy.context.scene.collection.children.link(coll)
    frame, pl, posts = make_west_wall(coll)
    tri = sum(len(pp.vertices) - 2 for o in (frame, pl) for pp in o.data.polygons)
    print("WALL west  %.2f x %.2f x %.2f  tris %d  posts %s" % (frame.dimensions.x, frame.dimensions.y, frame.dimensions.z, tri,
                                                                 ", ".join("%.2f" % z for z in posts)))
    # the check: no timber over a slot's opening (the racks run through them)
    bad = 0
    for v in frame.data.vertices:
        z, y = v.co.y + PZ0, v.co.z
        for h in pass_holes():
            if h[0] + .01 < z < h[1] - .01 and h[2] + .01 < y < h[3] - .01:
                bad += 1
    print("WALL timber verts in a slot:", bad)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g4_store_wall_west.blend"))
    # the stills: the wall with its slots, the racks in them and the step face, seen from the passage
    got = _append("pg_g4_slots.blend", ("pg_g4_slot_gate", "pg_g4_slot_climb"), coll)
    got.update(_append("pg_g4_step_face.blend", ("pg_g4_step_face",), coll))
    for z in GATE_Z:
        o = got["pg_g4_slot_gate"] if z == GATE_Z[0] else got["pg_g4_slot_gate"].copy()
        if o.name not in coll.objects:
            coll.objects.link(o)
        o.location = (0, z - PZ0, pass_floor(z))
    got["pg_g4_slot_climb"].location = (0, CLIMB_Z - PZ0, 10.5)
    st = got["pg_g4_step_face"]
    print("STEP dims", tuple(round(d, 2) for d in st.dimensions))
    preview_mats()
    k.preview_materials()
    plaster = k.slot("plaster")
    # the passage's floor, ramp, step and landing (grey box masses) and the far wall, plain
    G.box("floor", (4, 6, .1), (2, 3, 9.45), 0, 1, plaster, coll)
    G.strut("ramp", (2, 6, 9.5 - .05), (2, 16, 10.5 - .05), 4, .1, (0, 0, 1), plaster, coll, 0)
    G.box("step foot", (4, 1, .1), (2, 16.5, 10.45), 0, 1, plaster, coll)
    G.box("landing", (4, 10.5, 3.6), (2, 22.25, 12.2), 0, 1, plaster, coll)
    dark = bpy.data.materials.new("bay dark")
    dark.use_nodes = True
    next(n for n in dark.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (.035, .028, .022, 1)
    G.box("the bay's dark", (.1, 27.5, 8), (-.6, 13.75, 13.5), 0, 1, dark, coll)
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g4_wall_%s_long.png" % ver)
    G.shoot(sc, cam, (0, 13.5, 13.5), 29, (1600, 900), a, view=(1.0, -.08, .05))
    G.whiten(a)
    b = os.path.join(STILLS, "pg_g4_wall_%s_view.png" % ver)
    G.shoot(sc, cam, (0, 11, 12.5), 11, (1100, 1000), b, view=(1.0, -.75, .2))
    G.whiten(b)
    c = os.path.join(STILLS, "pg_g4_wall_%s_joint.png" % ver)
    G.shoot(sc, cam, (0, 8.5 - 1.06, 14.3), 2.2, (900, 900), c, view=(1.0, -.5, .2))
    G.whiten(c)
    ref = os.path.join(HERE, "stills", "g2", "ref", "A07_passage_wall.png")
    G.side_by_side([ref, a, b, c], os.path.join(STILLS, "pg_g4_wall_%s_cmp.png" % ver), h=640)


# The store passage's east wall (WestWall's "PG store wall E", its passage face x = StoreX1 -10.5, the hall's wall behind
# it): the same A07 timber and plaster as the confirmed west wall, round its two doorways - the bridge's (z 78 .. 82.5,
# 9.5 .. 13, a lintel over it) and the frame beam's (z 102 .. 105.5, 14 .. the ceiling); their reveals (0.5 m, to the
# hall's face) cased in boards. Model frame: x = Unity x + 10.5 (the face at 0, the passage -x), y = Unity z - 78, z = Unity y.
EAST_DOORS = ((78.0, 82.5, 9.5, 13.0), (102.0, 105.5, 14.0, P_CEIL))


def make_east_wall(coll):
    wood, plaster = k.slot("wood"), k.slot("plaster")
    iron = G.mat_iron()
    P = []
    PW_, PT_, SH = .3, .2, .24
    yz = lambda z: z - PZ0
    X = lambda d: -d                                    # the passage is -x here
    (b0, b1, by0, by1), (t0, t1, ty0, ty1) = EAST_DOORS
    posts = [b1 + PW_ / 2, 84.9, 87.2, 89.5, 91.8, 94.1, 96.4, 98.9, t0 - PW_ / 2]
    for z in posts:
        y0 = pass_floor(z)
        for sb in (-1, 1):
            P.append(G.box("post", (PT_, PW_ / 2, P_CEIL - y0), (X(PT_ / 2), yz(z) + sb * PW_ / 4, (P_CEIL + y0) / 2), .03, 5, wood, coll))
    # the sill, from the bridge doorway to the beam doorway, following the floor
    stops = [b1, 84.0, 94.0, 95.0, t0]
    for za, zb in zip(stops, stops[1:]):
        fa, fb = pass_floor(za + 1e-4), pass_floor(zb - 1e-4)
        if 84 <= za and zb <= 94:
            fa, fb = 9.5 + (za - 84) / 10, 9.5 + (zb - 84) / 10
        if za >= 95.0 - 1e-4:
            fa = fb = 14.0
        if za >= 94.0 - 1e-4 and zb <= 95.0 + 1e-4:
            continue                                    # the step's face (its own model) covers that foot
        P.append(G.strut("sill", (X(PT_ * .45), yz(za), fa + SH / 2), (X(PT_ * .45), yz(zb), fb + SH / 2), SH, PT_ * .9, (-1, 0, 0), wood, coll, .035))
    # the bridge doorway's lintel (over its opening, into the posts), the girt (stopping at the beam doorway), the top plate
    P.append(G.box("door lintel", (PT_ * 1.05, b1 - b0 + PW_ / 2 + .02, .32), (X(PT_ * .52), yz((b0 + b1 + PW_ / 2) / 2), by1 + .16), .045, 5, wood, coll))
    P.append(G.box("girt", (PT_ * .9, t0 - b0, .28), (X(PT_ * .45), yz((b0 + t0) / 2), GIRT_Y), .04, 5, wood, coll))
    for hb in (0, 1):
        P.append(G.box("top plate", (PT_ * 1.1, PZ1 - PZ0, .18), (X(PT_ * .55), yz((PZ0 + PZ1) / 2), P_CEIL - .09 - .18 * hb), .035, 5, wood, coll))
    # the reveals: boards cased round each doorway through the 0.5 m wall (jamb, and the bridge doorway's head)
    RT = .05
    P.append(G.box("door casing jamb", (.5, RT, by1 - by0), (.25, yz(b1) - RT / 2, (by0 + by1) / 2), .015, 3, wood, coll))
    P.append(G.box("door casing head", (.5, b1 - b0, RT), (.25, yz((b0 + b1) / 2), by1 - RT / 2), .015, 3, wood, coll))
    P.append(G.box("door casing jamb", (.5, RT, ty1 - ty0), (.25, yz(t0) + RT / 2, (ty0 + ty1) / 2), .015, 3, wood, coll))
    # knee braces under the top plate and the girt, as on the west wall (never over a doorway)
    BR = .5
    for i, z in enumerate(posts):
        for sz in (-1, 1):
            j = i + sz
            if not 0 <= j < len(posts):
                continue
            zn = z + sz * (PW_ / 2 + BR)
            for ytop in (P_CEIL - .36, GIRT_Y - .14):
                if ytop - BR < pass_floor(z) + 1.0:
                    continue
                if any(d[0] - .05 < zn < d[1] + .05 and ytop - BR < d[3] + .3 and ytop > d[2] for d in EAST_DOORS):
                    continue
                P.append(knee("knee brace", X(PT_ * .42), PT_ * .7, z + sz * PW_ / 2, ytop, sz, BR, .18, wood, coll))
    for z in posts:
        for y in (P_CEIL - .18, GIRT_Y, pass_floor(z) + SH / 2):
            if z > t0 - PW_ and y == GIRT_Y:
                continue
            P.append(G.cyl("bolt washer", 'X', .055, .012, (X(PT_ + .004), yz(z), y), 16, .004, iron, coll))
            P.append(G.dome("bolt", (X(PT_ + .01), yz(z), y), (-1, 0, 0), .04, iron, coll, .6))
    frame = G.join(P, "pg_g4_store_wall_east")
    # the plaster: the face just behind the timber, with the two doorways open
    bm = bmesh.new()
    cuts = sorted({PZ0, PZ1, 84.0, 94.0, 95.0, b1, t0})
    xs = -.02
    for za, zb in zip(cuts, cuts[1:]):
        lo_a, lo_b = pass_floor(za + 1e-4), pass_floor(zb - 1e-4)
        if 84 <= za and zb <= 94:
            lo_a, lo_b = 9.5 + (za - 84) / 10, 9.5 + (zb - 84) / 10
        if za >= 95.0 - 1e-4:
            lo_a = lo_b = 14.0
        spans = [((lo_a, lo_b), (P_CEIL, P_CEIL))]
        for d in EAST_DOORS:
            if d[0] - 1e-4 <= za and zb <= d[1] + 1e-4:
                spans = [((lo_a, lo_b), (d[2], d[2])), ((d[3], d[3]), (P_CEIL, P_CEIL))]
        for (y0a, y0b), (y1a, y1b) in spans:
            if y1a - y0a < .001:
                continue
            vs = [bm.verts.new((xs, yz(za), y0a)), bm.verts.new((xs, yz(za), y1a)),
                  bm.verts.new((xs, yz(zb), y1b)), bm.verts.new((xs, yz(zb), y0b))]
            bm.faces.new(vs)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    pl = k.new_object("pg_g4_store_wall_east plaster", bm, coll, ("plaster",))
    k.surface_uvs(pl)
    pl.parent = frame
    return frame, pl, posts


def main_east(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G4 store walls")
    bpy.context.scene.collection.children.link(coll)
    frame, pl, posts = make_east_wall(coll)
    tri = sum(len(pp.vertices) - 2 for o in (frame, pl) for pp in o.data.polygons)
    print("EAST  %.2f x %.2f x %.2f  tris %d" % (frame.dimensions.x, frame.dimensions.y, frame.dimensions.z, tri))
    bad = 0
    for v in frame.data.vertices:
        z, y = v.co.y + PZ0, v.co.z
        for d in EAST_DOORS:
            if d[0] + .06 < z < d[1] - .06 and d[2] + .06 < y < d[3] - .06:
                bad += 1
    print("EAST timber verts in a doorway:", bad, " proud max %.3f" % -min(v.co.x for v in frame.data.vertices))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g4_store_wall_east.blend"))
    got = _append("pg_g4_store_wall_west.blend", ("pg_g4_store_wall_west", "pg_g4_store_wall_west plaster"), coll)
    got.update(_append("pg_g4_step_face.blend", ("pg_g4_step_face",), coll))
    got["pg_g4_store_wall_west"].location = (-4.0, 0, 0)          # the west face is 4 m from the east one
    for o in (got["pg_g4_store_wall_west"], got["pg_g4_store_wall_west plaster"]):
        o.hide_render = True                                      # the camera stands in the passage, where it would be
    preview_mats()
    k.preview_materials()
    plaster = k.slot("plaster")
    G.box("floor", (4, 6, .1), (-2, 3, 9.45), 0, 1, plaster, coll)
    G.strut("ramp", (-2, 6, 9.5 - .05), (-2, 16, 10.5 - .05), 4, .1, (0, 0, 1), plaster, coll, 0)
    G.box("step foot", (4, 1, .1), (-2, 16.5, 10.45), 0, 1, plaster, coll)
    G.box("landing", (4, 10.5, 3.6), (-2, 22.25, 12.2), 0, 1, plaster, coll)
    G.box("bridge deck", (2, 4.5, .2), (1.3, 2.25, 9.4), 0, 1, plaster, coll)
    G.box("beam deck", (2, 3.5, .2), (1.3, 25.75, 13.9), 0, 1, plaster, coll)
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g4_east_%s_long.png" % ver)
    G.shoot(sc, cam, (0, 13.75, 13.5), 29, (1600, 900), a, view=(-1.0, .08, .05))
    G.whiten(a)
    b = os.path.join(STILLS, "pg_g4_east_%s_door.png" % ver)
    G.shoot(sc, cam, (0, 3, 11.8), 7.5, (1000, 1000), b, view=(-1.0, .6, .25))
    G.whiten(b)
    c = os.path.join(STILLS, "pg_g4_east_%s_top.png" % ver)
    G.shoot(sc, cam, (0, 24, 15.6), 7.5, (1000, 1000), c, view=(-1.0, -.6, .2))
    G.whiten(c)
    d = os.path.join(STILLS, "pg_g4_east_%s_joint.png" % ver)
    G.shoot(sc, cam, (0, 87.2 - PZ0, P_CEIL - .6), 1.6, (900, 900), d, view=(-1.0, .45, -.15))
    G.whiten(d)
    ref = os.path.join(HERE, "stills", "g2", "ref", "A07_passage_wall.png")
    G.side_by_side([ref, a, b, c, d], os.path.join(STILLS, "pg_g4_east_%s_cmp.png" % ver), h=640)


# The store passage's ceiling (WestWall's "PG store ceiling", its underside LoftY 17.5, x -14.5 .. -10.5, z 78 .. 105.5):
# timber joists across the passage resting on the two walls' top plates, plaster between, a riveted iron strap tying
# each joist's end to the plate; none within reach of the three rack rails' hangers (z 86.5, 90.5, 94.9). Model frame as
# the west wall's: x = Unity x + 14.5 (0 .. 4), y = Unity z - 78, z = Unity y.
RAIL_ZS = GATE_Z + (CLIMB_Z,)


def make_ceiling(coll):
    wood, plaster = k.slot("wood"), k.slot("plaster")
    iron = G.mat_iron()
    P = []
    W, JW, JD = 4.0, .26, .3
    plate_in = .22                                      # the top plates stand 0.22 m off each wall
    zs, z = [], PZ0 + .9
    while z < PZ1 - .5:
        if all(abs(z - r) > .55 for r in RAIL_ZS):
            zs.append(z)
            z += 1.45
        else:
            z += .1
    for z in zs:
        y = z - PZ0
        # the joist: two boards side by side (as the posts), its ends over the top plates
        for sb in (-1, 1):
            P.append(G.box("joist", (W - .02, JW / 2, JD), (W / 2, y + sb * JW / 4, P_CEIL - JD / 2), .03, 5, wood, coll))
        for xe, sx in ((0, 1), (W, -1)):
            # an iron strap down the joist's end onto the plate, two bolts in each
            P.append(G.box("joist strap", (.34, JW + .03, .012), (xe + sx * (plate_in + .1), y, P_CEIL - JD - .006), .004, 2, iron, coll))
            P.append(G.box("joist strap", (.012, JW + .03, .5), (xe + sx * (plate_in + .006), y, P_CEIL - JD - .006 - .0), .004, 2, iron, coll))
            for dx in (.07, .22):
                P.append(G.dome("bolt", (xe + sx * (plate_in + dx), y, P_CEIL - JD - .012), (0, 0, -1), .03, iron, coll, .6))
            P.append(G.dome("bolt", (xe + sx * (plate_in + .012), y, P_CEIL - JD - .16), (sx, 0, 0), .03, iron, coll, .6))
    frame = G.join(P, "pg_g4_store_ceiling")
    bm = bmesh.new()
    vs = [bm.verts.new(c) for c in ((0, 0, P_CEIL - .005), (0, PZ1 - PZ0, P_CEIL - .005), (W, PZ1 - PZ0, P_CEIL - .005), (W, 0, P_CEIL - .005))]
    bm.faces.new(vs)
    bm.normal_update()
    for f in bm.faces:
        if f.normal.z > 0:
            f.normal_flip()
    pl = k.new_object("pg_g4_store_ceiling plaster", bm, coll, ("plaster",))
    k.surface_uvs(pl)
    pl.parent = frame
    return frame, pl, zs


def main_ceiling(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G4 store ceiling")
    bpy.context.scene.collection.children.link(coll)
    frame, pl, zs = make_ceiling(coll)
    tri = sum(len(pp.vertices) - 2 for o in (frame, pl) for pp in o.data.polygons)
    print("CEIL  %.2f x %.2f x %.2f  tris %d  joists at %s" % (frame.dimensions.x, frame.dimensions.y, frame.dimensions.z, tri,
                                                               ", ".join("%.2f" % z for z in zs)))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g4_store_ceiling.blend"))
    got = _append("pg_g4_store_wall_west.blend", ("pg_g4_store_wall_west", "pg_g4_store_wall_west plaster"), coll)
    got.update(_append("pg_g4_store_wall_east.blend", ("pg_g4_store_wall_east", "pg_g4_store_wall_east plaster"), coll))
    got.update(_append("pg_g4_rail.blend", ("pg_g4_rack_rail",), coll))
    got["pg_g4_store_wall_east"].location = (4.0, 0, 0)
    # the slots and two racks: gate 1 half open (its passage-side hanger in the slit), the climbing rack in its place
    got.update(_append("pg_g4_slots.blend", ("pg_g4_slot_gate", "pg_g4_slot_climb"), coll))
    got.update(_append("pg_g4_rack.blend", ("pg_g4_hanging_rack", "picture hooks south", "picture hooks north",
                                            "pg_g4_rack_picture_south canvas", "pg_g4_rack_picture_south",
                                            "pg_g4_rack_picture_north canvas", "pg_g4_rack_picture_north"), coll))
    got.update(_append("pg_g4_climbing_rack.blend", ("pg_g4_climbing_rack",), coll))
    g2 = got["pg_g4_slot_gate"].copy()
    coll.objects.link(g2)
    for o, z in ((got["pg_g4_slot_gate"], GATE_Z[0]), (g2, GATE_Z[1])):
        o.location = (0, z - PZ0, pass_floor(z))
    got["pg_g4_slot_climb"].location = (0, CLIMB_Z - PZ0, 10.5)
    got["pg_g4_hanging_rack"].location = (-.6 + 2.2, GATE_Z[0] - PZ0, pass_floor(GATE_Z[0]))
    got["pg_g4_climbing_rack"].location = (-.6, CLIMB_Z - PZ0, 10.5)
    rail = got["pg_g4_rack_rail"]
    rails = [rail] + [rail.copy() for _ in RAIL_ZS[1:]]
    for r, z in zip(rails, RAIL_ZS):
        if r.name not in coll.objects:
            coll.objects.link(r)
        r.location = (-.75, z - PZ0, 17.5 - .15)
    preview_mats()
    k.preview_materials()
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g4_ceiling_%s_up.png" % ver)
    for o in (got["pg_g4_store_wall_east"], got["pg_g4_store_wall_east plaster"]):
        o.hide_render = True                            # the camera looks in from the east wall's side
    G.shoot(sc, cam, (1.6, 10, 15.2), 12, (1100, 1000), a, view=(.9, -1.0, -.5))
    G.whiten(a)
    b = os.path.join(STILLS, "pg_g4_ceiling_%s_end.png" % ver)
    G.shoot(sc, cam, (.4, zs[1] - PZ0, 16.9), 1.6, (900, 900), b, view=(.7, -.6, -.35))
    G.whiten(b)
    c = os.path.join(STILLS, "pg_g4_ceiling_%s_plan.png" % ver)
    G.shoot(sc, cam, (2, 13.75, 15), 28, (1600, 420), c, view=(0.001, 0.0, -1.0))
    G.whiten(c)
    ref = os.path.join(HERE, "stills", "g2", "ref", "A07_passage_wall.png")
    dark = bpy.data.materials.new("bay dark")
    dark.use_nodes = True
    next(n for n in dark.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (.035, .028, .022, 1)
    G.box("the bay's dark", (.1, 27.5, 9), (-5.8, 13.75, 13.5), 0, 1, dark, coll)
    G.box("the bay's dark", (6, 27.5, .1), (-3, 13.75, 17.6), 0, 1, dark, coll)
    e = os.path.join(STILLS, "pg_g4_ceiling_%s_slit.png" % ver)
    G.shoot(sc, cam, (.2, GATE_Z[0] - PZ0 + 1.5, 15.3), 6.5, (1000, 1100), e, view=(1.0, -.8, -.05))
    G.whiten(e)
    G.side_by_side([ref, a, e, b, c], os.path.join(STILLS, "pg_g4_ceiling_%s_cmp.png" % ver), h=640)


# The store passage's floor (WestWall's walking faces, x -14.5 .. -10.5): honey floor boards along the passage, their tops
# flush with the grey box's faces (the doorstep 9.5, the ramp 9.5 -> 10.5, the step's foot 10.5, the 14 m landing), so
# nobody walks higher or lower; staggered butt joints, two nails at each end, and on the ramp cross cleats for the feet.
# Thresholds through the east wall's two doorways. Model frame as the walls': x = Unity x + 14.5, y = Unity z - 78, z up.
import random as _random


def make_floor(coll):
    wood = k.slot("wood")
    iron = G.mat_iron()
    rnd = _random.Random(1211)
    P = []
    BW, BT, GAP = .3, .06, .014                         # board width, thickness, the gap between boards (A07's chunky boards)
    W = 4.0
    n = int(W / BW)

    def run(name, za, zb, ya, yb, x0=0.0, x1=W, cleats=False):
        """Boards from z = za to zb (Unity z), their tops rising from ya to yb (a straight slope), across x0 .. x1."""
        L = zb - za
        slope = (yb - ya) / L
        nb = int(round((x1 - x0) / BW))
        bw = (x1 - x0) / nb
        up = Vector((0, -slope, 1)).normalized()
        for i in range(nb):
            x = x0 + bw * (i + .5)
            cuts, c = [za], za + rnd.uniform(.3, 2.2)
            while c < zb - .6:
                cuts.append(c)
                c += rnd.uniform(1.8, 2.8)
            cuts.append(zb)
            for a, b in zip(cuts, cuts[1:]):
                dh = rnd.uniform(-.006, 0.0)                # each board a few mm lower or not: the floor's not a sheet
                ha, hb = ya + slope * (a - za) + dh, ya + slope * (b - za) + dh
                pa = Vector((x, a - PZ0 + GAP / 2, ha)) - up * BT / 2
                pb = Vector((x, b - PZ0 - GAP / 2, hb)) - up * BT / 2
                if slope == 0:
                    P.append(G.box(name, (bw - GAP, b - a - GAP, BT), (x, (a + b) / 2 - PZ0, ha - BT / 2), .024, 2, wood, coll))
                else:
                    P.append(G.strut(name, pa, pb, bw - GAP, BT, up, wood, coll, .024))
                for e, h in ((a + .06, ha), (b - .06, hb)):
                    if zb - za < .3:
                        continue
                    for sx in (-1, 1):
                        hh = ya + slope * (e - za) + dh
                        P.append(G.cyl("nail", 'Z', .016, .008, (x + sx * bw * .28, e - PZ0, hh + .002), 6, 0, iron, coll))
        if cleats:                                      # cross battens up the ramp, 0.45 m apart
            c = za + .3
            while c < zb - .2:
                h = ya + slope * (c - za)
                P.append(G.box("ramp cleat", (x1 - x0 - .3, .09, .035), ((x0 + x1) / 2, c - PZ0, h + .0175), .016, 3, wood, coll))
                for cx in (x0 + .35, (x0 + x1) / 2, x1 - .35):
                    P.append(G.cyl("cleat nail", 'Z', .016, .008, (cx, c - PZ0, h + .037), 6, 0, iron, coll))
                c += .5

    run("doorstep boards", PZ0, 84.0, 9.5, 9.5)
    run("ramp boards", 84.0, 94.0, 9.5, 10.5, cleats=True)
    run("step foot boards", 94.0, 95.0, 10.5, 10.5)
    run("landing boards", 95.0, PZ1, 14.0, 14.0)
    # thresholds through the east wall (0.5 m) under its two doorways: boards across, a worn oak sill at the hall's edge
    for d0, d1, dy, _ in EAST_DOORS:
        zz = d0
        while zz < d1 - .01:
            b = min(d1, zz + .22)
            P.append(G.box("threshold board", (.5, b - zz - GAP, BT), (W + .25, (zz + b) / 2 - PZ0, dy - BT / 2), .012, 3, wood, coll))
            zz = b
    # the dark under the boards' gaps (joists and shadow), one face per run
    dark = k.slot("walnut")
    for za, zb, ya, yb in ((PZ0, 84.0, 9.5, 9.5), (84.0, 94.0, 9.5, 10.5), (94.0, 95.0, 10.5, 10.5), (95.0, PZ1, 14.0, 14.0)):
        bm = bmesh.new()
        d = BT + .004
        vs = [bm.verts.new(c) for c in ((0, za - PZ0, ya - d), (W, za - PZ0, ya - d), (W, zb - PZ0, yb - d), (0, zb - PZ0, yb - d))]
        bm.faces.new(vs)
        P.append(G._link("under the boards", bm, dark, coll))
    frame = G.join(P, "pg_g4_store_floor")
    return frame


def main_floor(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G4 store floor")
    bpy.context.scene.collection.children.link(coll)
    fl = make_floor(coll)
    tri = sum(len(pp.vertices) - 2 for pp in fl.data.polygons)
    # the check: no board above the grey box's walking faces (the boards' tops are the floor)
    worst = 0.0
    for v in fl.data.vertices:
        z, y = v.co.y + PZ0, v.co.z
        if v.co.x > 4.0:
            continue
        top = pass_floor(z) if not (84 <= z <= 94) else 9.5 + (z - 84) / 10
        worst = max(worst, y - top)
    print("FLOOR  %.2f x %.2f x %.2f  tris %d  highest over the walking face %.3f (cleats 0.03)" % (
        fl.dimensions.x, fl.dimensions.y, fl.dimensions.z, tri, worst))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g4_store_floor.blend"))
    got = _append("pg_g4_store_wall_west.blend", ("pg_g4_store_wall_west", "pg_g4_store_wall_west plaster"), coll)
    got.update(_append("pg_g4_store_wall_east.blend", ("pg_g4_store_wall_east", "pg_g4_store_wall_east plaster"), coll))
    got.update(_append("pg_g4_step_face.blend", ("pg_g4_step_face",), coll))
    got.update(_append("pg_g4_slots.blend", ("pg_g4_slot_gate", "pg_g4_slot_climb"), coll))
    got["pg_g4_store_wall_east"].location = (4.0, 0, 0)
    g2 = got["pg_g4_slot_gate"].copy()
    coll.objects.link(g2)
    for o, z in ((got["pg_g4_slot_gate"], GATE_Z[0]), (g2, GATE_Z[1])):
        o.location = (0, z - PZ0, pass_floor(z))
    got["pg_g4_slot_climb"].location = (0, CLIMB_Z - PZ0, 10.5)
    st = got["pg_g4_step_face"]
    bb = [st.matrix_world @ Vector(c) for c in st.bound_box]
    st.location = (-min(v.x for v in bb), 95.0 - PZ0 - max(v.y for v in bb), 10.5 - min(v.z for v in bb))
    preview_mats()
    k.preview_materials()
    for o in (got["pg_g4_store_wall_east"], got["pg_g4_store_wall_east plaster"]):
        o.hide_render = True
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g4_floor_%s_view.png" % ver)
    G.shoot(sc, cam, (2, 13, 11.5), 17, (1200, 1000), a, view=(.9, -1.0, .75))
    G.whiten(a)
    b = os.path.join(STILLS, "pg_g4_floor_%s_ramp.png" % ver)
    G.shoot(sc, cam, (2, 9, 10.0), 3.2, (1000, 900), b, view=(.6, -1.0, .7))
    G.whiten(b)
    c = os.path.join(STILLS, "pg_g4_floor_%s_plan.png" % ver)
    G.shoot(sc, cam, (2.2, 13.75, 12), 28, (1600, 420), c, view=(0.001, 0.0, 1.0))
    G.whiten(c)
    ref = os.path.join(HERE, "stills", "g2", "ref", "A07_wooden_stair.png")
    G.side_by_side([ref, a, b, c], os.path.join(STILLS, "pg_g4_floor_%s_cmp.png" % ver), h=640)


# The store passage's two end walls (the west niche wall's end at z 78 over the doorstep, 9.5 .. 17.5; the wall north of
# the store at z 105.5 over the landing, 14 .. 17.5): the confirmed side walls' timber and plaster, posts at the thirds,
# the girt (south only: the north wall is a landing's 3.5 m), the top plate, knee braces, bolts. Built as a side wall
# (along y 0 .. 4, the face at x 0) and turned into place; model frame as the others'.


def _end_wall(coll, name, y0, girt):
    wood, plaster = k.slot("wood"), k.slot("plaster")
    iron = G.mat_iron()
    P = []
    PW_, PT_, SH, W = .3, .2, .24, 4.0
    posts = [W / 3, 2 * W / 3]
    for u in posts:
        for sb in (-1, 1):
            P.append(G.box("post", (PT_, PW_ / 2, P_CEIL - y0), (PT_ / 2, u + sb * PW_ / 4, (P_CEIL + y0) / 2), .03, 5, wood, coll))
    P.append(G.box("sill", (PT_ * .9, W - .44, SH), (PT_ * .45, W / 2, y0 + SH / 2), .035, 4, wood, coll))
    if girt:
        P.append(G.box("girt", (PT_ * .9, W - .44, .28), (PT_ * .45, W / 2, GIRT_Y), .04, 5, wood, coll))
    for hb in (0, 1):
        P.append(G.box("top plate", (PT_ * 1.1, W - .44, .18), (PT_ * .55, W / 2, P_CEIL - .09 - .18 * hb), .035, 5, wood, coll))
    BR = .5
    for u in posts:
        for su in (-1, 1):
            for ytop in ((P_CEIL - .36, GIRT_Y - .14) if girt else (P_CEIL - .36,)):
                P.append(knee("knee brace", PT_ * .42, PT_ * .7, PZ0 + u + su * PW_ / 2, ytop, su, BR, .18, wood, coll))
        for y in (P_CEIL - .18, y0 + SH / 2) + ((GIRT_Y,) if girt else ()):
            P.append(G.cyl("bolt washer", 'X', .055, .012, (PT_ + .004, u, y), 16, .004, iron, coll))
            P.append(G.dome("bolt", (PT_ + .01, u, y), (1, 0, 0), .04, iron, coll, .6))
    frame = G.join(P, name)
    bm = bmesh.new()
    vs = [bm.verts.new(c) for c in ((.02, 0, y0), (.02, W, y0), (.02, W, P_CEIL), (.02, 0, P_CEIL))]
    bm.faces.new(vs)
    pl = k.new_object(name + " plaster", bm, coll, ("plaster",))
    return frame, pl


def make_end_walls(coll):
    out = []
    for name, y0, girt, rot, at in (("pg_g4_store_wall_south", 9.5, True, math.pi / 2, (4.0, 0.0, 0.0)),
                                    ("pg_g4_store_wall_north", 14.0, False, -math.pi / 2, (0.0, PZ1 - PZ0, 0.0))):
        frame, pl = _end_wall(coll, name, y0, girt)
        M = Matrix.Translation(at) @ Matrix.Rotation(rot, 4, 'Z')
        for o in (frame, pl):
            o.data.transform(M)
        k.surface_uvs(pl)
        pl.parent = frame
        out.append((frame, pl))
    return out


def main_ends(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G4 store end walls")
    bpy.context.scene.collection.children.link(coll)
    ends = make_end_walls(coll)
    for f, pl in ends:
        tri = sum(len(pp.vertices) - 2 for o in (f, pl) for pp in o.data.polygons)
        lo = [min(v.co[i] for v in f.data.vertices) for i in range(3)]
        hi = [max(v.co[i] for v in f.data.vertices) for i in range(3)]
        print("END %s  x %.2f..%.2f  y %.2f..%.2f  z %.2f..%.2f  tris %d" % (f.name, lo[0], hi[0], lo[1], hi[1], lo[2], hi[2], tri))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g4_store_end_walls.blend"))
    got = _append("pg_g4_store_wall_west.blend", ("pg_g4_store_wall_west", "pg_g4_store_wall_west plaster"), coll)
    got.update(_append("pg_g4_store_wall_east.blend", ("pg_g4_store_wall_east", "pg_g4_store_wall_east plaster"), coll))
    got.update(_append("pg_g4_store_floor.blend", ("pg_g4_store_floor",), coll))
    got.update(_append("pg_g4_store_ceiling.blend", ("pg_g4_store_ceiling", "pg_g4_store_ceiling plaster"), coll))
    got.update(_append("pg_g4_step_face.blend", ("pg_g4_step_face",), coll))
    got["pg_g4_store_wall_east"].location = (4.0, 0, 0)
    st = got["pg_g4_step_face"]
    bb = [st.matrix_world @ Vector(c) for c in st.bound_box]
    st.location = (-min(v.x for v in bb), 95.0 - PZ0 - max(v.y for v in bb), 10.5 - min(v.z for v in bb))
    preview_mats()
    k.preview_materials()
    sc, cam = G.setup_scene()
    hide = lambda names, h: [setattr(got[n], "hide_render", h) for n in names]
    hide(("pg_g4_store_wall_east", "pg_g4_store_wall_east plaster", "pg_g4_store_ceiling", "pg_g4_store_ceiling plaster"), True)
    a = os.path.join(STILLS, "pg_g4_ends_%s_south.png" % ver)
    G.shoot(sc, cam, (2, 0, 13.5), 9.5, (1000, 1100), a, view=(.55, 1.0, .25))
    G.whiten(a)
    b = os.path.join(STILLS, "pg_g4_ends_%s_north.png" % ver)
    G.shoot(sc, cam, (2, PZ1 - PZ0, 15.6), 6.5, (1000, 900), b, view=(.55, -1.0, .3))
    G.whiten(b)
    c = os.path.join(STILLS, "pg_g4_ends_%s_corner.png" % ver)
    G.shoot(sc, cam, (.4, .4, 17.0), 1.8, (900, 900), c, view=(.8, 1.0, -.2))
    G.whiten(c)
    ref = os.path.join(HERE, "stills", "g2", "ref", "A07_passage_wall.png")
    G.side_by_side([ref, a, b, c], os.path.join(STILLS, "pg_g4_ends_%s_cmp.png" % ver), h=640)


# Gate 2's rack (12-12): the confirmed rack, its hangers 0.4 m shorter - its floor is 10.15 (StoreFloor(90.5)), gate 1's
# 9.75, and the rail hangs at the same height under the 17.5 ceiling. Everything else is the confirmed rack's.
GATE2_FLOOR = 9.5 + (90.5 - 84.0) / 10


def main_gate2(ver):
    global CEIL
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G4 hanging rack gate 2")
    bpy.context.scene.collection.children.link(coll)
    preview_mats()
    CEIL = 17.5 - GATE2_FLOOR
    rack, pics = make_rack(coll)
    for o in list(coll.objects):                        # the pictures and their hooks ride with the rack
        if o is not rack and o.parent is None:
            o.parent = rack
    for o in list(coll.objects):
        o.name = o.name.replace("pg_g4_hanging_rack", "pg_g4_hanging_rack_gate2") if "pg_g4_hanging_rack" in o.name else o.name + " (gate 2)"
    vs = [rack.matrix_world @ v.co for v in rack.data.vertices]
    tri = sum(len(pp.vertices) - 2 for o in coll.objects if o.type == 'MESH' for pp in o.data.polygons)
    print("GATE2 %s  z %.2f..%.2f (gate 1: up to %.2f)  tris %d" % (rack.name, min(v.z for v in vs), max(v.z for v in vs), 7.75, tri))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g4_rack_gate2.blend"))
    # beside gate 1's, both on their own floors under the one ceiling
    got = _append("pg_g4_rack.blend", ("pg_g4_hanging_rack", "picture hooks south", "picture hooks north",
                                         "pg_g4_rack_picture_south canvas", "pg_g4_rack_picture_south",
                                         "pg_g4_rack_picture_north canvas", "pg_g4_rack_picture_north"), coll)
    preview_mats()
    for o in got.values():
        if o.name != "pg_g4_hanging_rack" and o.parent is None:
            o.parent = got["pg_g4_hanging_rack"]
    got["pg_g4_hanging_rack"].location = (0, -1.2, 9.75)
    rack.location = (0, 1.2, GATE2_FLOOR)
    plaster = k.slot("plaster")
    k.preview_materials()
    G.box("ceiling", (6, 5, .05), (-PW / 2, 0, 17.525), 0, 1, plaster, coll)
    G.box("floor 1", (6, 1.2, .05), (-PW / 2, -1.2, 9.725), 0, 1, plaster, coll)
    G.box("floor 2", (6, 1.2, .05), (-PW / 2, 1.2, GATE2_FLOOR - .025), 0, 1, plaster, coll)
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g4_gate2_%s_both.png" % ver)
    G.shoot(sc, cam, (-PW / 2, 0, 13.6), 9.5, (1200, 1100), a, view=(1.0, -.35, .1))
    G.whiten(a)
    b = os.path.join(STILLS, "pg_g4_gate2_%s_front.png" % ver)
    got["pg_g4_hanging_rack"].hide_render = True
    for o in got["pg_g4_hanging_rack"].children_recursive:
        o.hide_render = True
    G.shoot(sc, cam, (-PW / 2, 1.2, 13.8), 8.6, (900, 1000), b, view=(0.25, -1.0, 0.12))
    G.whiten(b)
    G.side_by_side([SHEET1, a, b], os.path.join(STILLS, "pg_g4_gate2_%s_cmp.png" % ver), h=640)


# The rack bay (WestWall's closed room behind the slots: x -20 .. -15, z 81 .. 103, floor 9.5, ceiling 17.5), seen only
# through the slots and slits: plain, light - plaster walls and ceiling with a few timber posts and plates (the passage's
# A07 timber, single boards, no braces), board floor without nails; the back of the slot wall plastered round its
# slots and slits. Model frame as the passage's: x = Unity x + 14.5, y = Unity z - 78, z = Unity y.
BAY = (-20.0, -15.0, 81.0, 103.0, 9.5, 17.5)


def make_bay(coll):
    wood, plaster = k.slot("wood"), k.slot("plaster")
    X0, X1, Z0, Z1, F, C = BAY
    x0, x1, y0, y1 = X0 + 14.5, X1 + 14.5, Z0 - PZ0, Z1 - PZ0
    rnd = _random.Random(1212)
    P = []
    # the floor: boards along z, tops at 9.5
    BW, GAP = .3, .012
    nb = int(round((x1 - x0) / BW))
    bw = (x1 - x0) / nb
    for i in range(nb):
        x = x0 + bw * (i + .5)
        cuts, c = [y0], y0 + rnd.uniform(.4, 2.4)
        while c < y1 - .6:
            cuts.append(c)
            c += rnd.uniform(2.0, 3.0)
        cuts.append(y1)
        for a, b in zip(cuts, cuts[1:]):
            P.append(G.box("bay board", (bw - GAP, b - a - GAP, .05), (x, (a + b) / 2, F - .025 - rnd.uniform(0, .005)), .018, 2, wood, coll))
    # timber on the west wall: posts every ~2.2 m, a sill and a top plate (single boards)
    n = 10
    for i in range(n + 1):
        y = y0 + .15 + (y1 - y0 - .3) * i / n
        P.append(G.box("bay post", (.18, .26, C - F), (x0 + .09, y, (C + F) / 2), .03, 3, wood, coll))
    P.append(G.box("bay sill", (.16, y1 - y0, .22), (x0 + .08, (y0 + y1) / 2, F + .11), .03, 3, wood, coll))
    P.append(G.box("bay plate", (.2, y1 - y0, .3), (x0 + .1, (y0 + y1) / 2, C - .15), .03, 3, wood, coll))
    for yy, sy in ((y0, 1), (y1, -1)):                    # the end walls: a plate under the ceiling, two posts
        P.append(G.box("bay plate", (x1 - x0, .2, .3), ((x0 + x1) / 2, yy + sy * .1, C - .15), .03, 3, wood, coll))
        for xx in (x0 + (x1 - x0) / 3, x0 + 2 * (x1 - x0) / 3):
            P.append(G.box("bay post", (.26, .18, C - F), (xx, yy + sy * .09, (C + F) / 2), .03, 3, wood, coll))
    frame = G.join(P, "pg_g4_rack_bay")
    # the plaster: west, south, north walls, the ceiling, and the slot wall's back (x -0.5) round its holes
    bm = bmesh.new()

    def quad(cs):
        bm.faces.new([bm.verts.new(c) for c in cs])

    quad(((x0 + .002, y0, F), (x0 + .002, y1, F), (x0 + .002, y1, C), (x0 + .002, y0, C)))            # west, facing +x
    quad(((x0, y0 + .002, F), (x0, y0 + .002, C), (x1, y0 + .002, C), (x1, y0 + .002, F)))            # south, facing +y
    quad(((x0, y1 - .002, F), (x1, y1 - .002, F), (x1, y1 - .002, C), (x0, y1 - .002, C)))            # north, facing -y
    quad(((x0, y0, C - .002), (x0, y1, C - .002), (x1, y1, C - .002), (x1, y0, C - .002)))            # ceiling, facing down
    holes = [h for h in pass_holes()]
    xb = x1 - .002
    cuts = sorted({Z0, Z1} | {h[0] for h in holes} | {h[1] for h in holes})
    for za, zb in zip(cuts, cuts[1:]):
        if zb - za < .001 or za < Z0 - 1e-4 or zb > Z1 + 1e-4:
            continue
        cover = sorted([h for h in holes if h[0] <= za + 1e-4 and zb <= h[1] + 1e-4], key=lambda h: h[2])
        ya = F
        spans = []
        for h in cover:
            spans.append((ya, h[2]))
            ya = h[3]
        spans.append((ya, C))
        for lo, hi in spans:
            if hi - lo > .001:
                quad(((xb, za - PZ0, lo), (xb, za - PZ0, hi), (xb, zb - PZ0, hi), (xb, zb - PZ0, lo)))       # facing -x
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:                                  # every face looks into the room
        c = f.calc_center_median()
        mid = Vector(((x0 + x1) / 2, (y0 + y1) / 2, (F + C) / 2))
        if f.normal.dot(mid - c) < 0:
            f.normal_flip()
    pl = k.new_object("pg_g4_rack_bay plaster", bm, coll, ("plaster",))
    k.surface_uvs(pl)
    pl.parent = frame
    return frame, pl


def main_bay(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G4 rack bay")
    bpy.context.scene.collection.children.link(coll)
    frame, pl = make_bay(coll)
    tri = sum(len(pp.vertices) - 2 for o in (frame, pl) for pp in o.data.polygons)
    print("BAY  %.2f x %.2f x %.2f  tris %d" % (frame.dimensions.x, frame.dimensions.y, frame.dimensions.z, tri))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g4_rack_bay.blend"))
    # the stills: the stored racks hung in it (the grey box's places, rods to the ceiling), seen with back faces culled
    with bpy.data.libraries.load(os.path.join(HERE, "pg_g4_stored_racks.blend")) as (src, dst):
        dst.objects = [n for n in src.objects if n.startswith("pg_g4_stored_")]
    for o in dst.objects:
        if o.name not in coll.objects:
            coll.objects.link(o)
    racks = {v: bpy.data.objects["pg_g4_stored_rack_" + v] for v in "abc"}
    rods = bpy.data.objects["pg_g4_stored_rack_rods"]
    order = "abcbaacb"
    z, i = BAY[2] + .6, 0
    moving = GATE_Z + (CLIMB_Z,)
    while z <= BAY[3] - .4 + 1e-6:
        if all(abs(z - m) > .4 for m in moving):
            src_r = racks[order[i % len(order)]]
            r = src_r.copy()
            coll.objects.link(r)
            for ch in src_r.children:
                c2 = ch.copy(); coll.objects.link(c2); c2.parent = r
                for g in ch.children:
                    g2 = g.copy(); coll.objects.link(g2); g2.parent = c2
            fl = 9.5 + max(0.0, min(1.0, (z - 84) / 10))
            r.location = (BAY[0] + 2.6 + 14.5, z - PZ0, fl + 2)
            rr = rods.copy(); coll.objects.link(rr)
            top = fl + 2 + SR_H / 2 + .36
            rr.location = (BAY[0] + 2.6 + 14.5, z - PZ0, top)
            rr.scale = (1, 1, 17.5 - top)
            i += 1
        z += .7
    for v in "abc":                                      # the sources stay out of the picture
        for o in [racks[v]] + list(racks[v].children_recursive):
            o.hide_render = True
    rods.hide_render = True
    preview_mats()
    k.preview_materials()
    mesh_cutout_preview()
    for m in bpy.data.materials:
        m.use_backface_culling = True
    k.slot("mesh").use_backface_culling = False
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g4_bay_%s_inside.png" % ver)
    G.shoot(sc, cam, (-3.0, 12, 13.5), 15, (1100, 1000), a, view=(-1.0, -.55, .3))
    G.whiten(a)
    b = os.path.join(STILLS, "pg_g4_bay_%s_slot.png" % ver)
    G.shoot(sc, cam, (-1.5, GATE_Z[0] - PZ0 - .5, 12), 5.5, (1000, 1000), b, view=(1.0, -.3, .1))
    G.whiten(b)
    G.side_by_side([os.path.join(HERE, "stills", "g2", "ref", "A07_passage_wall.png"), a, b],
                   os.path.join(STILLS, "pg_g4_bay_%s_cmp.png" % ver), h=640)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if argv and argv[0] == "bay":
        return main_bay(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "gate2":
        return main_gate2(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "ends":
        return main_ends(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "floor":
        return main_floor(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "ceiling":
        return main_ceiling(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "east":
        return main_east(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "wall":
        return main_wall(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "slot":
        return main_slot(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "stored":
        return main_stored(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "climb":
        return main_climb(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "keeper":
        return main_keeper(argv[1] if len(argv) > 1 else "v2")
    if argv and argv[0] == "step":
        return main_step(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "hook":
        return main_hook(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "rail":
        return main_rail(argv[1] if len(argv) > 1 else "v1")
    ver = argv[0] if argv else "v1"
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(STILLS, exist_ok=True)
    coll = bpy.data.collections.new("G4 hanging rack")
    bpy.context.scene.collection.children.link(coll)
    preview_mats()
    rack, pics = make_rack(coll)
    tri = sum(len(pp.vertices) - 2 for o in coll.objects if o.type == 'MESH' for pp in o.data.polygons)
    vs = [rack.matrix_world @ v.co for v in rack.data.vertices]
    print("RACK x %.2f..%.2f  y %.2f..%.2f  z %.2f..%.2f  tris %d" % (min(v.x for v in vs), max(v.x for v in vs),
          min(v.y for v in vs), max(v.y for v in vs), min(v.z for v in vs), max(v.z for v in vs), tri))
    top = max(v.z for v in vs if -PW + .5 < v.x < -.5)
    print("RACK highest point over the carriage's walking top (away from the hangers): %.3f (<= %.2f)" % (top, TOP_Z))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g4_rack.blend"))
    sc, cam = G.setup_scene()
    front = os.path.join(STILLS, "pg_g4_rack_%s_front.png" % ver)
    G.shoot(sc, cam, (-PW / 2, 0, 3.9), 8.6, (900, 1000), front, view=(0.25, -1.0, 0.12))
    G.whiten(front)
    side = os.path.join(STILLS, "pg_g4_rack_%s_side.png" % ver)
    G.shoot(sc, cam, (-PW / 2, 0, 3.9), 8.6, (900, 1000), side, view=(1.0, -0.12, 0.08))
    G.whiten(side)
    close = os.path.join(STILLS, "pg_g4_rack_%s_close.png" % ver)
    G.shoot(sc, cam, (-.35, 0, 3.55), 1.5, (900, 900), close, view=(0.45, -1.0, 0.3))
    G.whiten(close)
    G.side_by_side([SHEET1, os.path.join(REF, "pg_g4_ref_A09_2_rack_side.png"), front, side, close],
                   os.path.join(STILLS, "pg_g4_rack_%s_cmp.png" % ver), h=620)


main()
