"""G5 (pg-air): the frame beam (PG_A10), on the grey box's measures.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python pg_g5_beam.py -- beam <ver>

Grey box (PortraitGalleryBuilder.Devices FrameBeam): a Crossing from BeamW (-10, 14, 104) to BeamE (10, 14, 110), its
frame's z along the beam (length 20.88), x across, y up, its origin on the beam's level (14). The boards (2 m wide,
0.12 thick, their tops 5 mm under 0) lie on "PG frame beam iron" - a picture, 0.45 x 0.76 x (length + 0.8), centre
y -0.5 (top -0.12, foot -0.88) - and "PG crews' rail", 0.08 square at x +1.25, y -0.75, the length. Pictures only: the
builder's colliders stay (a lifted board leaves a real gap).

The iron beam, read off A10 cell 1: a riveted lattice girder - top and bottom chords (flange plates on angles), the
two side webs laced with flat bars in a zigzag, end plates; the crews' rail a round bar on brackets off the beam's
north side. Model frame: Blender x = the crossing's x, y = its z (along), z = its y (up); origin = the crossing's.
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

STILLS = os.path.join(HERE, "stills", "g5")
REF = os.path.join(STILLS, "ref")

BEAM_W, BEAM_E = Vector((-10.0, 104.0, 14.0)), Vector((10.0, 110.0, 14.0))     # Unity (x, z, y) as Blender (x, y, z)
LENGTH = (BEAM_E - BEAM_W).length
GIRDER_W, GIRDER_TOP, GIRDER_BOT = .45, -.12, -.88
GIRDER_L = LENGTH + .8
RAIL_X, RAIL_Z = 1.25, -.75
BOARD_WIDE = 2.0


def iron_mat():
    # the sheet's smooth dark iron: little mottling, no streaks, hardly rusted, satin
    m = G._worn_metal("PG | iron (beam)", (0.13, 0.09, 0.062), (0.19, 0.135, 0.092), (0.14, 0.07, 0.035), (0.2, 0.1, 0.05),
                         0.7, 0.4, 1.0, 0.0, False)
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    for l in list(b.inputs["Roughness"].links):         # an even satin: patchy gloss mirrors the room in spots
        m.node_tree.links.remove(l)
    b.inputs["Roughness"].default_value = .48
    return m


def make_beam(coll):
    """A10 cell 1, chunky like the sheet: thick rounded top and bottom slabs, each side a W of broad flat bars with a
    round boss at every node, a dark web plate inside, end blocks with corner plates, a round side bar on stand-off
    collars along the south face, and the crews' rail on brackets off the north face (the grey box's place)."""
    iron, brass = iron_mat(), G.mat_brass()
    P = []
    L, hw = GIRDER_L, GIRDER_W / 2
    y0, y1 = -L / 2, L / 2
    T, B = GIRDER_TOP, GIRDER_BOT
    SL = .1                                             # the slabs' thickness
    P.append(G.box("top slab", (GIRDER_W + .05, L, SL), (0, 0, T - SL / 2), .03, 3, iron, coll))
    P.append(G.box("bottom slab", (GIRDER_W + .05, L, SL), (0, 0, B + SL / 2), .03, 3, iron, coll))
    for z in (T - SL - .03, B + SL + .03):              # a lip under/over each slab, inset: the slab reads as a plate on a flange
        P.append(G.box("slab lip", (GIRDER_W - .04, L - .1, .06), (0, 0, z), .012, 2, iron, coll))
    # the sides: a W of broad bars, one bay about the height, a boss at every node
    zt, zb = T - SL - .045, B + SL + .045
    m0, m1 = y0 + .35, y1 - .35
    n = max(2, int(round((m1 - m0) / .72)))
    ys = [m0 + (m1 - m0) * i / n for i in range(n + 1)]
    for sx in (-1, 1):
        x = sx * (hw - .035)
        for i in range(n):
            za, zb_ = (zb, zt) if i % 2 == 0 else (zt, zb)
            P.append(G.strut("lattice bar", (x, ys[i], za), (x, ys[i + 1], zb_), .12, .05, (sx, 0, 0), iron, coll, .016))
        for i, y in enumerate(ys):
            z = zb if i % 2 == 0 else zt
            P.append(G.cyl("node boss", 'X', .055, .03, (x + sx * .035, y, z), 16, .01, iron, coll))
            P.append(G.dome("node rivet", (x + sx * .05, y, z), (sx, 0, 0), .032, iron, coll, .6))
        for y in (y0 + .14, y1 - .14):                  # end posts
            P.append(G.box("end post", (.06, .16, T - B - 2 * SL), (x, y, (T + B) / 2), .018, 3, iron, coll))
    # the end blocks: a thick plate, four corner plates with a rivet each
    for y, sy in ((y0, -1), (y1, 1)):
        P.append(G.box("end block", (GIRDER_W + .09, .06, T - B + .04), (0, y + sy * .03, (T + B) / 2), .022, 3, iron, coll))
        for cx in (-1, 1):
            for cz in (-1, 1):
                px, pz = cx * (hw - .02), (T + B) / 2 + cz * ((T - B) / 2 - .02)
                P.append(G.box("corner plate", (.16, .02, .16), (px, y + sy * .07, pz), .008, 2, iron, coll))
                P.append(G.dome("corner rivet", (px, y + sy * .08, pz), (0, sy, 0), .035, brass, coll, .6))
        for sx in (-1, 1):                              # the slabs' corner plates on the sides too
            for cz in (-1, 1):
                pz = (T + B) / 2 + cz * ((T - B) / 2 - .05)
                P.append(G.box("side corner plate", (.02, .2, .14), (sx * (hw + .035), y - sy * .1, pz), .007, 2, iron, coll))
                for dy in (-.05, .05):
                    P.append(G.dome("rivet", (sx * (hw + .045), y - sy * .1 + dy, pz), (sx, 0, 0), .022, brass, coll, .6))
    # rivets along the slabs' side edges
    for sx in (-1, 1):
        for z in (T - SL / 2, B + SL / 2):
            for i in range(int(L / .9)):
                P.append(G.dome("rivet", (sx * (hw + .025), y0 + .6 + .9 * i, z), (sx, 0, 0), .02, iron, coll, .5))
    # the side bar on the south face (-x): round, on stand-off collars
    zr, xr = B + .24, -(hw + .12)
    P.append(G.cyl("side bar", 'Y', .04, L - .5, (xr, 0, zr), 16, .01, iron, coll))
    nc = 9
    for i in range(nc + 1):
        y = y0 + .45 + (L - .9) * i / nc
        P.append(G.cyl("stand-off", 'X', .028, .12, (-(hw + .06), y, zr), 12, .006, iron, coll))
        P.append(G.cyl("collar", 'Y', .058, .09, (xr, y, zr), 16, .012, iron, coll))
        P.append(G.box("stand-off foot", (.02, .12, .12), (-(hw + .035), y, zr), .006, 2, iron, coll))
    for y in (y0 + .25, y1 - .25):
        P.append(G.dome("bar end", (xr, y, zr), (0, 1 if y > 0 else -1, 0), .045, iron, coll, .8))
    # the crews' rail off the north face (+x), at the grey box's place
    nb = 8
    for i in range(nb + 1):
        y = y0 + .8 + (L - 1.6) * i / nb
        P.append(G.strut("rail bracket", (hw + .03, y, -.5), (RAIL_X, y, RAIL_Z), .08, .035, (0, 1, 0), iron, coll, .012))
        P.append(G.strut("rail bracket stay", (hw + .03, y, B + .12), (RAIL_X - .3, y, RAIL_Z), .06, .03, (0, 1, 0), iron, coll, .01))
        P.append(G.box("bracket foot", (.03, .18, .26), (hw + .035, y, -.52), .008, 2, iron, coll))
        P.append(G.cyl("rail collar", 'Y', .065, .09, (RAIL_X, y, RAIL_Z), 16, .012, iron, coll))
        for dz in (-.07, .07):
            P.append(G.dome("rivet", (hw + .05, y, -.52 + dz), (1, 0, 0), .022, brass, coll, .6))
    P.append(G.cyl("crews' rail", 'Y', .045, L - 1.2, (RAIL_X, 0, RAIL_Z), 16, .01, iron, coll))
    return G.join(P, "pg_g5_frame_beam")


def main_beam(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(STILLS, exist_ok=True)
    coll = bpy.data.collections.new("G5 frame beam")
    bpy.context.scene.collection.children.link(coll)
    beam = make_beam(coll)
    vs = [v.co for v in beam.data.vertices]
    tri = sum(len(p.vertices) - 2 for p in beam.data.polygons)
    top = max(v.z for v in vs if abs(v.x) < BOARD_WIDE / 2)
    print("BEAM  %.2f x %.2f x %.2f  tris %d  top under the boards %.3f (boards' foot -0.125)" % (
        beam.dimensions.x, beam.dimensions.y, beam.dimensions.z, tri, top))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g5_frame_beam.blend"))
    # the stills: a 3 m piece like the sheet's cell; the whole beam with the grey box's boards laid on it
    wood = k.slot("wood")
    k.preview_materials()
    n = 14
    l = LENGTH / n
    boards = []
    for j in range(n):
        if j in (5, 9):
            continue                                    # two lifted (a gap of one slot each)
        boards.append(G.box("grey box board", (BOARD_WIDE, l - .01, .12), (0, -LENGTH / 2 + l * (j + .5), -.065), .01, 1, wood, coll))
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g5_beam_%s_piece.png" % ver)
    for o in boards:
        o.hide_render = True
    G.shoot(sc, cam, (0, -GIRDER_L / 2 + 1.9, -.5), 4.6, (1100, 900), a, view=(-1.0, -.75, .55))
    G.whiten(a)
    for o in boards:
        o.hide_render = False
    b = os.path.join(STILLS, "pg_g5_beam_%s_whole.png" % ver)
    G.shoot(sc, cam, (0, 0, -.4), 23, (1600, 700), b, view=(-1.0, -.35, .35))
    G.whiten(b)
    for o in boards:
        o.hide_render = True
    c = os.path.join(STILLS, "pg_g5_beam_%s_end.png" % ver)
    G.shoot(sc, cam, (.6, GIRDER_L / 2, -.55), 2.4, (900, 900), c, view=(.6, 1.0, .25))
    G.whiten(c)
    G.side_by_side([os.path.join(REF, "pg_g5_ref_A10_1_iron_beam.png"), a, b, c],
                   os.path.join(STILLS, "pg_g5_beam_%s_cmp.png" % ver), h=640)


SLOTS = 14
BOARD_L = LENGTH / SLOTS - .01                          # 1.48 along the beam; the grey box: 2 x 0.12 x this, top 5 mm under 0


def make_board(coll, name="pg_g5_beam_board"):
    """A10 cell 2: three broad planks across the beam (the board's 2 m), an iron strap riveted over their ends at each
    side, the planks' ends rounded and a hair apart. Origin = the slot's centre on the beam's level, like the grey box's
    board; nothing above -0.002 (the straps), the planks' tops at -0.012, their feet at -0.125."""
    wood, iron = k.slot("wood"), iron_mat()
    P = []
    W, Lb = BOARD_WIDE, BOARD_L
    top, foot = -.03, -.125
    deep = -.22                                         # chunky like the sheet: the planks go on down beside the beam,
    saddle = (GIRDER_W + .05) / 2 + .025                # a channel under the middle where the beam's top slab sits
    n, gap = 3, .014
    pw = (Lb - gap * (n - 1)) / n
    planks = []
    for i in range(n):
        y = -Lb / 2 + pw / 2 + i * (pw + gap)
        planks.append(G.box("plank", (W - .02, pw, top - foot), (0, y, (top + foot) / 2), .03, 4, wood, coll))
        for sx in (-1, 1):
            xa, xb = saddle, W / 2 - .01
            planks.append(G.box("plank cheek", (xb - xa, pw, foot - deep + .03), (sx * (xa + xb) / 2, y, (foot + deep) / 2 + .015), .03, 4, wood, coll))
    for o in planks:                                    # the texture's boards about a plank wide, grain along the plank
        k.surface_uvs(o)
        for d in o.data.uv_layers[0].data:
            d.uv = d.uv * .42
    P += planks
    SW, ST = .17, .022
    for sx in (-1, 1):
        x = sx * (W / 2 - SW / 2 + .005)
        P.append(G.box("strap", (SW, Lb + .016, ST), (x, 0, top + ST / 2 - .004), .008, 3, iron, coll))
        P.append(G.box("strap wrap", (ST, Lb + .016, top - deep + .01), (sx * (W / 2 + .004), 0, (top + deep) / 2 + .003), .008, 3, iron, coll))
        for i in range(5):
            y = -Lb / 2 + .14 + (Lb - .28) * i / 4
            P.append(G.dome("strap rivet", (x, y, top + ST - .004), (0, 0, 1), .034, iron, coll, .4))
            P.append(G.dome("wrap rivet", (sx * (W / 2 + .015), y, (top + deep) / 2), (sx, 0, 0), .03, iron, coll, .45))
    return G.join(P, name)


def main_board(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G5 beam board")
    bpy.context.scene.collection.children.link(coll)
    bd = make_board(coll)
    vs = [v.co for v in bd.data.vertices]
    tri = sum(len(p.vertices) - 2 for p in bd.data.polygons)
    print("BOARD (saddle clear of the beam's slab: %.3f > %.3f)  %.3f x %.3f  z %.3f..%.3f  tris %d" % (min(abs(v.x) for v in vs if v.z < -.13), (GIRDER_W + .05) / 2, bd.dimensions.x, bd.dimensions.y, min(v.z for v in vs), max(v.z for v in vs), tri))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g5_beam_board.blend"))
    # on the beam: a run of boards, one slot empty, as in play
    beam = make_beam(coll)
    l = LENGTH / SLOTS
    for j in range(SLOTS):
        if j == 6:
            continue
        c = bd.copy(); coll.objects.link(c)
        c.location = (0, -LENGTH / 2 + l * (j + .5), 0)
    bd.hide_render = True
    k.preview_materials()
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g5_board_%s_one.png" % ver)
    for o in coll.objects:
        o.hide_render = o is not bd
    bd.hide_render = False
    bd.location = (0, 30, 0)
    G.shoot(sc, cam, (0, 30, -.06), 2.5, (1100, 900), a, view=(-.75, -1.0, .5))
    G.whiten(a)
    for o in coll.objects:
        o.hide_render = o is bd
    b = os.path.join(STILLS, "pg_g5_board_%s_run.png" % ver)
    G.shoot(sc, cam, (0, l * -.5, -.3), 6.5, (1300, 900), b, view=(-1.0, -.9, .7))
    G.whiten(b)
    G.side_by_side([os.path.join(REF, "pg_g5_ref_A10_2_beam_board.png"), a, b],
                   os.path.join(STILLS, "pg_g5_board_%s_cmp.png" % ver), h=640)


# The chain and hook (A10 cell 3): the grey box hangs the new king's portrait (8 x 6, centre 5.4 under the beam's
# level, its frame's top 2.27 under it) on two chains at +-3.5 along the beam. Origin = the beam's underside (z = 0
# here is the beam frame's -0.88), x across, y along; the hook's bowl down at about -1.3, round the frame's ring.
CHAIN_ZS = (-3.5, 3.5)
WIRE = .028
HOOK_SEAT = -1.266                                      # the bowl's inner bottom (beam frame -2.146): the frame's ring
                                                        # (top of the frame -2.27, the ring 0.07 round, 0.016 thick) sits on it


def loop_tube(name, pts, r, mat, coll, segs=12):
    """A closed round bar along a closed polyline (a chain link, a ring)."""
    bm = bmesh.new()
    pts = [Vector(p) for p in pts]
    n = len(pts)
    rings = []
    for i, p in enumerate(pts):
        t = (pts[(i + 1) % n] - pts[i - 1]).normalized()
        c = sum(pts, Vector()) / n
        u = (p - c)
        u = (u - t * u.dot(t)).normalized()
        v = t.cross(u)
        rings.append([bm.verts.new(p + (u * math.cos(2 * math.pi * q / segs) + v * math.sin(2 * math.pi * q / segs)) * r) for q in range(segs)])
    for i in range(n):
        a, b = rings[i], rings[(i + 1) % n]
        for q in range(segs):
            bm.faces.new((a[q], a[(q + 1) % segs], b[(q + 1) % segs], b[q]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = G._link(name, bm, mat, coll)
    for f in ob.data.polygons:
        f.use_smooth = True
    return ob


def tapered(name, pts, radii, mat, coll, segs=14):
    bm = bmesh.new()
    pts = [Vector(p) for p in pts]
    rings, prev = [], None
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        u = t.cross(Vector((0, 1, 0)))
        if u.length < 1e-4:
            u = t.cross(Vector((1, 0, 0)))
        u.normalize()
        if prev is not None and u.dot(prev) < 0:
            u = -u
        prev = u
        v = t.cross(u)
        rings.append([bm.verts.new(p + (u * math.cos(2 * math.pi * q / segs) + v * math.sin(2 * math.pi * q / segs)) * radii[i]) for q in range(segs)])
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


def link_pts(zc, A, B, turned, n=20):
    """A stadium-shaped link's centre line round (0, 0, zc): half-length A (up and down), half-width B, in the xz plane
    or (turned) the yz plane."""
    pts = []
    straight = A - B
    for i in range(n):
        a = 2 * math.pi * i / n
        x, z = B * math.cos(a), B * math.sin(a)
        z += straight if z > 0 else -straight
        pts.append((0, x, zc + z) if turned else (x, 0, zc + z))
    return pts


def make_chain(coll, name="pg_g5_portrait_chain"):
    iron, brass = iron_mat(), G.mat_brass()
    P = []
    # the clamp under the beam's bottom slab: a riveted saddle plate, two cheeks, a pin through an eye
    P.append(G.box("clamp plate", (.34, .22, .035), (0, 0, -.0175), .01, 3, iron, coll))
    for sy in (-1, 1):
        P.append(G.box("clamp cheek", (.12, .03, .13), (0, sy * .045, -.09), .012, 3, iron, coll))
        P.append(G.dome("pin head", (0, sy * .062, -.115), (0, sy, 0), .03, iron, coll, .6))
    P.append(G.cyl("clamp pin", 'Y', .016, .13, (0, 0, -.115), 12, .004, iron, coll))
    for sx in (-1, 1):
        for sy in (-1, 1):
            P.append(G.dome("clamp rivet", (sx * .13, sy * .07, -.035), (0, 0, -1), .024, brass, coll, .5))
    # the links: chunky like the sheet, alternating planes, each through the one above
    A, B, w = .09, .056, WIRE
    pitch = 2 * A - 2 * w - .006
    z = -.115 - (A - w)                                 # the first link hangs on the pin
    for i in range(6):
        P.append(loop_tube("link", link_pts(z, A, B, i % 2 == 0), w, iron, coll, 14))
        last = z
        z -= pitch
    # the swivel: a round disc on a pin through the last link's foot (the last link lies in the yz plane: the disc
    # turns about x), domed caps both faces; the hook's shank out of its foot through a collar
    zd = last - A + w
    P.append(G.cyl("swivel disc", 'X', .07, .07, (0, 0, zd - .02), 24, .016, iron, coll))
    for sx in (-1, 1):
        P.append(G.cyl("swivel cap", 'X', .036, .02, (sx * .045, 0, zd - .02), 16, .006, iron, coll))
        P.append(G.dome("swivel pin", (sx * .055, 0, zd - .02), (sx, 0, 0), .024, iron, coll, .6))
    P.append(G.cyl("swivel collar", 'Z', .05, .03, (0, 0, zd - .1), 18, .008, iron, coll))
    # the hook: its bowl's bottom right under the shank (the load hangs plumb), the shank swinging out into the bowl's
    # far side and round under to a blunt tip; heavy at the bottom, tapering to the tip
    R, HR = .12, .046
    zc = HOOK_SEAT + R - HR
    neck = zc + R + .05
    pts, rad = [], []
    top = zd - .1
    for i in range(4):
        pts.append((0, 0, top - (top - neck) * i / 4)); rad.append(.04)
    a0 = math.radians(160)
    end = Vector((R * math.cos(a0), 0, zc + R * math.sin(a0)))
    p0, c1 = Vector((0, 0, neck)), Vector((-R * 1.05, 0, zc + R * 1.05))
    for i in range(1, 9):                               # the neck: a bezier out to the bowl's far side
        t = i / 9
        q = (1 - t) ** 2 * p0 + 2 * (1 - t) * t * c1 + t * t * end
        pts.append(tuple(q)); rad.append(.04 + .006 * t)
    n = 34
    for i in range(n + 1):
        ang = a0 + math.radians(240) * i / n            # 160 -> 400 deg: down the far side, under, up to the tip
        pts.append((R * math.cos(ang), 0, zc + R * math.sin(ang)))
        u = i / n
        rad.append(HR if u < .45 else HR - .026 * ((u - .45) / .55) ** 1.2)
    last = Vector(pts[-1]); d = (last - Vector(pts[-2])).normalized(); re = rad[-1]
    for i in range(1, 6):
        ang = math.pi / 2 * i / 5
        pts.append(tuple(last + d * re * math.sin(ang))); rad.append(max(re * math.cos(ang), .0008))
    P.append(tapered("hook", pts, rad, iron, coll, 16))
    return G.join(P, name)


def main_chain(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G5 chain")
    bpy.context.scene.collection.children.link(coll)
    ch = make_chain(coll)
    vs = [v.co for v in ch.data.vertices]
    tri = sum(len(p.vertices) - 2 for p in ch.data.polygons)
    low = min(v.z for v in vs)
    seat = min(v.z for v in vs if abs(v.x) < .01 and v.z < HOOK_SEAT + .2) if False else None
    print("CHAIN  z %.3f..%.3f (beam frame: bottom %.3f; the seat %.3f)  tris %d" % (low, max(v.z for v in vs), low + GIRDER_BOT, HOOK_SEAT + GIRDER_BOT, tri))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g5_portrait_chain.blend"))
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g5_chain_%s_one.png" % ver)
    G.shoot(sc, cam, (.05, 0, (low + 0) / 2), 1.7, (700, 1000), a, view=(.35, -1.0, .15))
    G.whiten(a)
    # in place: under a piece of the beam, both chains, a gilt bar for the frame's top with a ring each
    beam = make_beam(coll)
    for y in CHAIN_ZS:
        c = ch.copy(); coll.objects.link(c); c.location = (0, y, GIRDER_BOT)
    ch.hide_render = True
    gold = k.slot("gold")
    import pg_canvas
    G.box("frame top (stand-in)", (.06, 8.3, .14), (0, 0, -2.27 - .07), .02, 2, gold, coll)
    for y in CHAIN_ZS:
        loop_tube("frame ring (stand-in)", [(0, y + .07 * math.cos(2 * math.pi * i / 20), HOOK_SEAT + GIRDER_BOT + .016 + .07 + .07 * math.sin(2 * math.pi * i / 20)) for i in range(20)],
                  .016, gold, coll)
        G.cyl("ring stem (stand-in)", 'Z', .022, -2.27 - (HOOK_SEAT + GIRDER_BOT + .016) + .02 if False else .1, (0, y, -2.27 + .045), 12, .005, gold, coll)
    p = next(nd for nd in gold.node_tree.nodes if nd.type == "BSDF_PRINCIPLED")
    p.inputs["Base Color"].default_value = (1.0, 0.62, 0.10, 1)
    b = os.path.join(STILLS, "pg_g5_chain_%s_place.png" % ver)
    G.shoot(sc, cam, (0, 0, -1.4), 9.5, (1300, 800), b, view=(-1.0, -.25, .1))
    G.whiten(b)
    c = os.path.join(STILLS, "pg_g5_chain_%s_hook.png" % ver)
    G.shoot(sc, cam, (0, 3.5, -2.1), .9, (800, 800), c, view=(-.7, -1.0, .2))
    G.whiten(c)
    G.side_by_side([os.path.join(REF, "pg_g5_ref_A10_3_chain_hook.png"), a, b, c],
                   os.path.join(STILLS, "pg_g5_chain_%s_cmp.png" % ver), h=640)


# The new king's portrait (A10 cell 4): two canvases back to back (the grey box: 8 x 6, facing +x and -x, centre 5.4
# under the beam's level), each in a heavy carved gilt frame (pg-floor's A03 profile and scroll corners, the rail
# thick like the sheet), a carved shell crest on the top and a smaller one under, a cartouche boss mid each side, and
# two iron rings on lugs at +-3.5 along, where the hooks take them. The frame's top stays at the grey box's -2.27, so
# the hooks' seat fits; the canvas shows the painting's crown-to-chest band.
PORT_W, PORT_H, PORT_RAIL, PORT_DEPTH = 7.0, 5.25, .58, .28   # outer 8.16 x 6.41: the grey box's 8.3 x 6.3
RING_R, RING_W = .12, .03
FRAME_TOP = HOOK_SEAT + GIRDER_BOT + RING_W - 2 * RING_R - RING_W - .06   # under the ring's foot and its lug's eye
PORT_ZC = FRAME_TOP - PORT_H / 2 - PORT_RAIL
BAND_T = .6                                             # the band's middle, up the painting (crown cross .85 .. clasp .35)


def shell(name, zc, r, up, mat, coll, ribs=9):
    """A carved shell fan in the yz plane at (0, 0, zc): ribs fanning out from a knot, rounded, a rolled lip, two
    volutes at its foot; up = +1 opening upward, -1 downward. Thickness in x: both faces."""
    P = []
    for i in range(ribs):
        a = math.radians(15 + 150 * i / (ribs - 1))
        tip = (0, r * math.cos(a), zc + up * r * math.sin(a))
        P.append(G.strut("shell rib", (0, 0, zc), tip, .09 * r / .5, .16, (1, 0, 0), mat, coll, .03))
        P.append(G.dome("rib end", tip, (0, math.cos(a), up * math.sin(a)), .05 * r / .5, mat, coll, .9))
    lip = [(0, (r + .03) * math.cos(math.radians(a)), zc + up * (r + .03) * math.sin(math.radians(a))) for a in range(10, 171, 8)]
    P.append(G.tube("shell lip", lip, .035 * r / .5, mat, coll, 10))
    for sy in (-1, 1):                                  # the volutes: a spiral curling in at each side of the foot
        pts = []
        for i in range(26):
            t = i / 25
            ang = math.pi * 2.2 * t
            rr = r * .38 * (1 - .75 * t)
            pts.append((0, sy * (r * .55 + rr * math.cos(ang)), zc + up * (-.02 + rr * math.sin(ang) * .8) - up * r * .1))
        P.append(G.tube("volute", pts, .045 * r / .5, mat, coll, 10))
    P.append(G.dome("shell knot", (0, 0, zc), (0, 0, -up), .09 * r / .5, mat, coll, .9))
    return G.join(P, name)


def make_portrait(coll, name="pg_g5_new_kings_portrait"):
    import pg_canvas
    gold, wood, iron = k.slot("gold"), k.slot("walnut"), iron_mat()
    P = []
    halves = []
    for side in (1, -1):                                # +1: the canvas faces +x
        f = pg_parts.gilt_frame(name + (" east" if side > 0 else " west"), PORT_W, PORT_H, PORT_RAIL, PORT_DEPTH,
                                "scroll", True, coll, "new_king")
        cv = f.children[0]
        # the band: shift the canvas' UVs up the painting to BAND_T
        aspect = (PORT_W + .02) / (PORT_H + .02)
        kk = pg_canvas.aspect_of("new_king") / aspect
        hw, hh = PORT_W / 2, PORT_H / 2
        for l in cv.data.loops:
            co = cv.data.vertices[l.vertex_index].co
            s_, t_ = (co.x + hw + .01) / (PORT_W + .02), (co.z + hh + .01) / (PORT_H + .02)
            cv.data.uv_layers[0].data[l.index].uv = pg_canvas.uv("new_king", aspect, s_, t_ + (BAND_T - .5) / kk)
        ys = [v.co.y for v in f.data.vertices]
        back = max(ys)                                  # the frame's back (its canvas faces -y)
        f.rotation_euler = (0, 0, math.radians(90 if side > 0 else -90))
        # -y turned to +x (east) / -x (west); its back then at x = -back (east) / +back (west): meet at the middle
        f.location = (side * (back + .03), 0, PORT_ZC)
        halves.append(f)
    # the backing between: walnut boards, closing the gap
    P.append(G.box("backing", (.06, PORT_W + .2, PORT_H + .2), (0, 0, PORT_ZC), .01, 1, wood, coll))
    # the crest on top, the small shell under, the cartouches mid each side (both faces: one carving through)
    ztop = PORT_ZC + PORT_H / 2 + PORT_RAIL
    zbot = PORT_ZC - PORT_H / 2 - PORT_RAIL
    th = 2 * PORT_DEPTH + .1
    crest = shell("crest", ztop + .02, .95, 1, gold, coll)
    crest.scale = (th / .16, 1, 1)
    under = shell("under shell", zbot - .02, .55, -1, gold, coll)
    under.scale = (th / .16, 1, 1)
    P += [crest, under]
    for sy in (-1, 1):
        P.append(G.cyl("cartouche", 'X', .26, th + .04, (0, sy * (PORT_W / 2 + PORT_RAIL * .55), PORT_ZC), 24, .05, gold, coll))
        P.append(G.cyl("cartouche ring", 'X', .34, th, (0, sy * (PORT_W / 2 + PORT_RAIL * .55), PORT_ZC), 24, .05, gold, coll))
        P.append(G.dome("cartouche jewel", (th / 2 + .03, sy * (PORT_W / 2 + PORT_RAIL * .55), PORT_ZC), (1, 0, 0), .1, gold, coll, .7))
        P.append(G.dome("cartouche jewel", (-th / 2 - .03, sy * (PORT_W / 2 + PORT_RAIL * .55), PORT_ZC), (-1, 0, 0), .1, gold, coll, .7))
    # the carving on both faces: a big C-scroll and a leaf at each corner, a pair of small scrolls each side of the
    # crest, the under shell and the cartouches
    bpy.context.view_layer.update()
    xf = max((halves[0].matrix_world @ v.co).x for v in halves[0].data.vertices)
    oy, oz = PORT_W / 2 + PORT_RAIL / 2, PORT_H / 2 + PORT_RAIL / 2

    def scroll(cy, cz, rad, dy, dz, turns=1.6, w=.07):
        for sx in (-1, 1):
            pts = []
            for i in range(30):
                t = i / 29
                ang = math.atan2(dz, dy) + math.pi * 2 * turns * t
                rr = rad * (1 - .8 * t)
                pts.append((sx * (xf + .02), cy + rr * math.cos(ang), PORT_ZC + cz + rr * math.sin(ang)))
            P.append(G.tube("scroll", pts, w, gold, coll, 10))

    # puffy like the sheet: a fat round roll along the outer edge and a bead round the opening, both faces
    ow, oh = PORT_W / 2 + PORT_RAIL - .1, PORT_H / 2 + PORT_RAIL - .1
    iw, ih = PORT_W / 2 + .05, PORT_H / 2 + .05

    def rect(hw, hh, x, rc):
        pts = []
        for cy, cz, a0 in ((hw - rc, hh - rc, 0), (-hw + rc, hh - rc, 90), (-hw + rc, -hh + rc, 180), (hw - rc, -hh + rc, 270)):
            for i in range(7):
                a = math.radians(a0 + 90 * i / 6)
                pts.append((x, cy + rc * math.cos(a), PORT_ZC + cz + rc * math.sin(a)))
        return pts + [pts[0]]

    for sx in (-1, 1):
        P.append(G.tube("outer roll", rect(ow, oh, sx * (xf - .04), .25), .16, gold, coll, 14))
        P.append(G.tube("opening bead", rect(iw, ih, sx * (xf - .1), .05), .06, gold, coll, 10))
    for sy in (-1, 1):
        for sz in (-1, 1):
            scroll(sy * (oy + .02), sz * (oz + .02), .5, -sy, -sz, 1.6, .1)
            for sx in (-1, 1):
                P.append(G.dome("corner leaf", (sx * (xf + .02), sy * (oy + .12), PORT_ZC + sz * (oz + .12)), (sx, 0, 0), .26, gold, coll, .7))
        scroll(sy * 1.4, oz, .3, sy, 0, 1.4, .08)
        scroll(sy * 1.0, -oz, .26, sy, 0, 1.4, .075)
        scroll(sy * oy, .85, .26, 0, 1, 1.4, .075)
        scroll(sy * oy, -.85, .26, 0, -1, 1.4, .075)
    # the rings: an iron lug plate on the frame's top, an eye, the ring hanging in the hook (its top wire on the seat)
    for y in CHAIN_ZS:
        P.append(G.box("ring lug plate", (th - .04, .3, .03), (0, y, ztop + .015), .008, 2, iron, coll))
        for dy in (-.1, .1):
            P.append(G.dome("lug rivet", (0, y + dy, ztop + .03), (0, 0, 1), .022, iron, coll, .5))
        rc = HOOK_SEAT + GIRDER_BOT + RING_W - RING_R      # its top wire on the hook's seat
        foot = rc - RING_R
        P.append(G.box("ring lug", (.06, .16, foot - ztop + .05), (0, y, (foot + ztop) / 2 + .02), .02, 3, iron, coll))
        P.append(G.cyl("lug eye", 'X', .055, .08, (0, y, foot), 16, .015, iron, coll))
        P.append(loop_tube("frame ring", [(0, y + RING_R * math.cos(2 * math.pi * i / 24), rc + RING_R * math.sin(2 * math.pi * i / 24))
                                          for i in range(24)], RING_W, iron, coll, 12))
    for f in halves:
        P.append(f)
        P.append(f.children[0])
    for o in P:
        o.select_set(False)
    for f in halves:                                    # the canvases stay their own objects (KEEP_UVS), under the frame
        for c in list(f.children):
            mw = c.matrix_world.copy(); c.parent = None; c.matrix_world = mw
    cvs = [f.children[0] if f.children else None for f in halves]
    canv = [o for o in coll.objects if o.name.endswith(" canvas")]
    for f in halves:
        bpy.context.view_layer.update()
    frame = G.join([o for o in P if not o.name.endswith(" canvas")], name)
    for c in canv:
        mw = c.matrix_world.copy(); c.parent = frame; c.matrix_world = mw
    return frame, canv


def main_portrait(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G5 portrait")
    bpy.context.scene.collection.children.link(coll)
    fr, canv = make_portrait(coll)
    bpy.context.view_layer.update()
    vs = [fr.matrix_world @ v.co for v in fr.data.vertices]
    tri = sum(len(p.vertices) - 2 for o in [fr] + canv for p in o.data.polygons)
    print("PORTRAIT  x %.2f..%.2f  y %.2f..%.2f  z %.2f..%.2f  tris %d" % (min(v.x for v in vs), max(v.x for v in vs),
          min(v.y for v in vs), max(v.y for v in vs), min(v.z for v in vs), max(v.z for v in vs), tri))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g5_new_kings_portrait.blend"))
    import pg_canvas
    g = k.slot("gold")
    pb = next(n for n in g.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    pb.inputs["Base Color"].default_value = (1.0, 0.62, 0.10, 1)
    pb.inputs["Metallic"].default_value = .65
    pb.inputs["Roughness"].default_value = .36
    k.preview_materials()
    pg_canvas.canvas_material_preview()
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g5_portrait_%s_front.png" % ver)
    G.shoot(sc, cam, (0, 0, PORT_ZC + .35), 9.6, (1100, 1000), a, view=(1.0, -.25, .05))
    G.whiten(a)
    # in place: under the beam on its chains
    beam = make_beam(coll)
    chain = make_chain(coll)
    for y in CHAIN_ZS:
        c = chain.copy(); coll.objects.link(c); c.location = (0, y, GIRDER_BOT)
    chain.hide_render = True
    b = os.path.join(STILLS, "pg_g5_portrait_%s_place.png" % ver)
    G.shoot(sc, cam, (0, 0, -4.2), 12.5, (1100, 1000), b, view=(1.0, -.6, .1))
    G.whiten(b)
    c = os.path.join(STILLS, "pg_g5_portrait_%s_top.png" % ver)
    G.shoot(sc, cam, (0, 3.3, -2.15), 1.6, (1000, 900), c, view=(1.0, -.7, .35))
    G.whiten(c)
    G.side_by_side([os.path.join(REF, "pg_g5_ref_A10_4_new_kings_portrait.png"), a, b, c],
                   os.path.join(STILLS, "pg_g5_portrait_%s_cmp.png" % ver), h=640)


# The upper windows (A10 cell 5): the grey box's "PG upper window" - a glass picture 6 m along z (117 .. 123), 19 .. 21
# high, on the east upper passage's west wall (its face x 10.5, looking into the passage, +x). Three arched walnut
# windows side by side, each with a sill on two brackets, a keystone and imposts, the glass set back. Model frame:
# x = Unity x - 10.5 (the wall's face at 0, the passage +x), y = Unity z - 120, z = Unity y (absolute).
WIN_YS = (-2.0, 0.0, 2.0)
WIN_W, WIN_SILL, WIN_SPRING = 1.3, 19.0, 20.45          # the opening: its sill, where the arch springs (top 21.1)
WIN_RAIL = .21
WIN_WALL = .5                                           # the wall's thickness (HallX 10 .. PassX0 10.5): open right through


def arch_path(hw, z0, zs, n=14):
    pts = [(-hw, z0), (hw, z0), (hw, zs)]
    for i in range(1, n):
        a = math.pi * i / n
        pts.append((hw * math.cos(a), zs + hw * math.sin(a)))
    pts.append((-hw, zs))
    return pts


def make_window(coll, name="pg_g5_upper_window"):
    walnut, glass = k.slot("walnut"), k.slot("glass")
    P = []
    hw = WIN_W / 2
    R_ = WIN_RAIL
    sec = [(0, 0), (R_, 0), (R_, .1), (R_ - .015, .125), (R_ - .04, .135), (.04, .135), (.015, .125), (0, .1), (0, 0)]
    bm = k.sweep(sec, arch_path(hw, WIN_SILL, WIN_SPRING), closed=True, mat=0)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    fr = k.new_object("window frame", bm, coll, ("walnut",))
    P.append(fr)
    # the same frame on the gallery's face (the sheet's window is open: seen from both sides)
    bm2 = k.sweep(sec, arch_path(hw, WIN_SILL, WIN_SPRING), closed=True, mat=0)
    bmesh.ops.remove_doubles(bm2, verts=bm2.verts, dist=1e-6)
    for v in bm2.verts:
        v.co.y = WIN_WALL - v.co.y
    bmesh.ops.reverse_faces(bm2, faces=bm2.faces)
    bmesh.ops.recalc_face_normals(bm2, faces=bm2.faces)
    P.append(k.new_object("window frame (gallery)", bm2, coll, ("walnut",)))
    # the joints at the spring (the sheet's: the arch a separate piece on the jambs), the reveal's lining
    for sx in (-1, 1):
        P.append(G.box("spring joint", (R_ + .004, .004, .006), (sx * (hw + R_ / 2), -.136, WIN_SPRING), 0, 1, k.slot("ebony"), coll))
    lin = k.sweep([(-.025, .01), (0, .01), (0, -WIN_WALL - .01), (-.025, -WIN_WALL - .01), (-.025, .01)], arch_path(hw, WIN_SILL, WIN_SPRING), closed=True, mat=0)
    bmesh.ops.remove_doubles(lin, verts=lin.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(lin, faces=lin.faces)
    P.append(k.new_object("window lining", lin, coll, ("walnut",)))
    # the sill on two brackets
    sw = WIN_W + 2 * R_ + .2
    P.append(G.box("sill", (sw, .32, .08), (0, -.16 + .02, WIN_SILL - .04), .02, 3, walnut, coll))
    P.append(G.box("sill nose", (sw - .04, .05, .03), (0, -.29, WIN_SILL - .095), .01, 2, walnut, coll))
    for sx in (-1, 1):
        x = sx * (hw + .02)
        P.append(G.box("bracket", (.11, .22, .14), (x, -.11, WIN_SILL - .15), .02, 3, walnut, coll))
        P.append(G.box("bracket foot", (.11, .12, .1), (x, -.06, WIN_SILL - .27), .02, 3, walnut, coll))
        P.append(G.cyl("bracket roll", 'X', .06, .11, (x, -.16, WIN_SILL - .23), 16, .01, walnut, coll))
    # the opening's floor: a walnut board through the wall at the sill (no glass: open, like the sheet)
    P.append(G.box("sill board", (WIN_W + .05, WIN_WALL, .04), (0, WIN_WALL / 2, WIN_SILL - .02), .008, 2, walnut, coll))
    ob = G.join(P, name)
    ob.rotation_euler = (0, 0, math.radians(90))          # its front (-y) to the passage (+x)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.transform_apply(rotation=True)
    return ob


def make_windows(coll):
    one = make_window(coll, "pg_g5_upper_window_one")
    out = []
    for y in WIN_YS:
        c = one.copy(); c.data = one.data.copy(); coll.objects.link(c); c.location = (0, y, 0)
        out.append(c)
    bpy.data.objects.remove(one)
    w = G.join(out, "pg_g5_upper_windows")
    bpy.context.view_layer.objects.active = w
    bpy.ops.object.transform_apply(location=True)
    return w


def main_window(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G5 upper windows")
    bpy.context.scene.collection.children.link(coll)
    w = make_windows(coll)
    for o in [w]:
        k.surface_uvs(o)
    vs = [v.co for v in w.data.vertices]
    tri = sum(len(p.vertices) - 2 for p in w.data.polygons)
    print("WINDOWS  x %.2f..%.2f  y %.2f..%.2f  z %.2f..%.2f  tris %d" % (min(v.x for v in vs), max(v.x for v in vs),
          min(v.y for v in vs), max(v.y for v in vs), min(v.z for v in vs), max(v.z for v in vs), tri))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g5_upper_windows.blend"))
    # the stills: a plaster wall face behind (stand-in for the passage wall), the ramp's floor under (17.5 .. 18.5)
    plaster = k.slot("plaster")
    wall = G.box("wall (stand-in)", (WIN_WALL, 8, 5), (-WIN_WALL / 2, 0, 20), 0, 1, plaster, coll)
    for y in WIN_YS:                                    # holes for the stills: the real wall is the grey box's (later)
        hb = bmesh.new()
        vs = [hb.verts.new((-1, y + x, z)) for x, z in arch_path(WIN_W / 2, WIN_SILL, WIN_SPRING)]
        f = hb.faces.new(vs)
        hb.faces.ensure_lookup_table()
        r = bmesh.ops.extrude_face_region(hb, geom=[f])
        for v in [e for e in r["geom"] if isinstance(e, bmesh.types.BMVert)]:
            v.co.x += 1.5
        bmesh.ops.recalc_face_normals(hb, faces=hb.faces)
        me = bpy.data.meshes.new("hole"); hb.to_mesh(me)
        cut = bpy.data.objects.new("hole", me); coll.objects.link(cut); cut.hide_render = True
        m = wall.modifiers.new("hole", "BOOLEAN"); m.object = cut; m.operation = 'DIFFERENCE'
    beyond = G.box("gallery beyond (stand-in)", (.05, 12, 8), (-6, 0, 19), 0, 1, k.slot("fabric"), coll)
    G.box("floor (stand-in)", (4, 8, .1), (2, 0, 17.95), 0, 1, k.slot("wood"), coll)
    k.preview_materials()
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g5_window_%s_one.png" % ver)
    G.shoot(sc, cam, (.1, 0, 20.1), 2.8, (900, 1000), a, view=(1.0, -.45, .12))
    G.whiten(a)
    b = os.path.join(STILLS, "pg_g5_window_%s_row.png" % ver)
    G.shoot(sc, cam, (1.0, 0, 19.6), 8.5, (1300, 900), b, view=(1.0, -.6, .05))
    G.whiten(b)
    beyond.hide_render = True
    c = os.path.join(STILLS, "pg_g5_window_%s_gallery.png" % ver)
    G.shoot(sc, cam, (-.5, 0, 20.1), 2.8, (900, 1000), c, view=(-1.0, -.45, .12))
    G.whiten(c)
    G.side_by_side([os.path.join(REF, "pg_g5_ref_A10_5_upper_window.png"), a, b, c],
                   os.path.join(STILLS, "pg_g5_window_%s_cmp.png" % ver), h=640)


# The upper ladder (A07 cell 3): the grey box's "PG upper ladder" - x 11.5 .. 13.5, its face on the ladder block's south
# face (z 114.6), 0.2 deep, from the beam's level 14 up to the loft's 17.5; rungs every 0.35 from 14.3 (pictures, just
# south of the span). Two honey-wood rails, flat rungs housed into them, an iron strap round the rails at every other
# rung, riveted. Model frame: x = Unity x - 12.5, y = Unity z - 114.6 (the block's face at 0, the ladder at -y),
# z = Unity y.
LAD_W, LAD_D, LAD_Y0, LAD_Y1 = 2.0, .2, 14.0, 17.5


def make_ladder(coll, name="pg_g5_upper_ladder"):
    wood, iron = k.slot("wood"), iron_mat()
    P = []
    RW, RD = .22, LAD_D                                  # a rail: two boards side by side, like the sheet's
    top = LAD_Y1 + .55                                  # the rails stand on up past the loft's edge: a hand-hold
    xs = (-LAD_W / 2 + RW / 2, LAD_W / 2 - RW / 2)
    for x in xs:
        for dx in (-RW / 4, RW / 4):
            P.append(G.box("rail board", (RW / 2 - .006, RD, top - LAD_Y0), (x + dx, -RD / 2, (top + LAD_Y0) / 2), .022, 3, wood, coll))
        P.append(G.box("rail cap", (RW - .03, RD - .03, .04), (x, -RD / 2, top + .01), .015, 3, wood, coll))
    zs = []
    z = LAD_Y0 + .3
    while z < LAD_Y1 - .1:
        zs.append(z)
        z += .35
    SW = .17                                            # the straps' height
    for i, z in enumerate(zs):
        P.append(G.box("rung", (LAD_W - 2 * RW + .08, .15, .14), (0, -.1, z), .025, 3, wood, coll))
        if i % 2 == 0:                                  # the straps: round each rail's front and outer side at the rung
            for sx, x in zip((-1, 1), xs):
                P.append(G.box("strap front", (RW + .1, .016, SW), (x - sx * .04, -RD - .008, z), .005, 2, iron, coll))
                P.append(G.box("strap side", (.016, RD + .02, SW), (x + sx * (RW / 2 + .008), -RD / 2 - .005, z), .005, 2, iron, coll))
                for dx in (-.06, .06):
                    P.append(G.dome("strap rivet", (x - sx * .04 + dx, -RD - .016, z), (0, -1, 0), .028, iron, coll, .5))
                P.append(G.dome("strap rivet", (x + sx * (RW / 2 + .016), -RD / 2, z), (sx, 0, 0), .024, iron, coll, .5))
    ob = G.join(P, name)
    k.surface_uvs(ob)
    return ob, zs


def main_ladder(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G5 upper ladder")
    bpy.context.scene.collection.children.link(coll)
    lad, zs = make_ladder(coll)
    vs = [v.co for v in lad.data.vertices]
    tri = sum(len(p.vertices) - 2 for p in lad.data.polygons)
    print("LADDER  x %.2f..%.2f  y %.3f..%.3f  z %.2f..%.2f  rungs %d (grey box: %s)  tris %d" % (min(v.x for v in vs), max(v.x for v in vs),
          min(v.y for v in vs), max(v.y for v in vs), min(v.z for v in vs), max(v.z for v in vs), len(zs), ", ".join("%.2f" % z for z in zs), tri))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g5_upper_ladder.blend"))
    # stand-ins: the ladder block behind (to 17.5), the floor it climbs from (14), the loft over it
    plaster, wd = k.slot("plaster"), k.slot("wood")
    G.box("ladder block (stand-in)", (4, 1.4, 3.5), (0, .7, 15.75), 0, 1, plaster, coll)
    G.box("upper floor (stand-in)", (4, 3, .1), (0, -1.5, 13.95), 0, 1, wd, coll)
    G.box("loft floor (stand-in)", (4, 1.4, .1), (0, .7, 17.45), 0, 1, wd, coll)
    k.preview_materials()
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g5_ladder_%s_front.png" % ver)
    G.shoot(sc, cam, (0, 0, 16.0), 4.6, (800, 1000), a, view=(.35, -1.0, .15))
    G.whiten(a)
    b = os.path.join(STILLS, "pg_g5_ladder_%s_close.png" % ver)
    G.shoot(sc, cam, (.85, -.1, 14.95), 1.1, (900, 900), b, view=(.8, -1.0, .35))
    G.whiten(b)
    G.side_by_side([os.path.join(REF, "pg_g5_ref_A07_3_ladder.png"), a, b],
                   os.path.join(STILLS, "pg_g5_ladder_%s_cmp.png" % ver), h=640)


# The east upper passage's walls (EastWall's upper storey: x 10.5 .. 14.5, z 108 .. 131, the ceiling 22): PG_A07's
# half-timbered wall, as confirmed for G4's store passage - two-board honey posts, a sill along the floor, a girt at the
# loft's line, a two-board top plate, knee braces housed in post and beam, iron bolts; one plaster face between, its
# holes cut. The west wall is open where the grey box's is (the beam's doorway z 108 .. 112, 14 .. 17.5; the skylight's,
# z 126 .. 130, 18.5 .. 22) and at the three windows (the user 12-12: open, like the sheet), the doorways cased through
# the 0.5 m wall. Model frame: x = Unity x - 10.5, y = Unity z - 108, z = Unity y. Each wall is built flat (x = into the
# passage, y = along it, z up) and turned into place.
UP_X0, UP_X1, UP_Z0, UP_Z1, UP_CEIL = 10.5, 14.5, 108.0, 131.0, 22.0
UP_GIRT = 17.62
WIN_ZC = tuple(120.0 + y for y in WIN_YS)


def up_floor(z):
    """The passage floor's height at Unity z: the east upper floor (14), the ladder block (17.5), the ramp, the
    skylight's doorstep (18.5)."""
    if z < 114.6: return 14.0
    if z < 116.0: return 17.5
    if z < 124.0: return 17.5 + (z - 116.0) / 8.0
    return 18.5


def knee_local(name, xc, t, up, vb, su, L, w, mat, coll, sink=.02):
    """knee() in a flat wall's frame (y along, z up): from the post's face (y = up) up to the beam's underside (vb)."""
    d = Vector((su * L, L)).normalized()
    n = Vector((-d.y, d.x))
    p0 = Vector((up, vb - L))
    pts = []
    for off in (w / 2, -w / 2):
        a = p0 + n * off
        pts.append((a + d * (((up - su * sink) - a.x) / d.x), a + d * (((vb + sink) - a.y) / d.y)))
    (a0, a1), (b0, b1) = pts
    ring = [a0, a1, b1, b0]
    bm = bmesh.new()
    lo = [bm.verts.new((xc - t / 2, q.x, q.y)) for q in ring]
    hi = [bm.verts.new((xc + t / 2, q.x, q.y)) for q in ring]
    bm.faces.new(lo)
    bm.faces.new(list(reversed(hi)))
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=.03, segments=min(4, G.BOX_SEGS_MAX), profile=.5, affect='EDGES', clamp_overlap=True)
    return G._link(name, bm, mat, coll, (0, d.x, d.y))


def a07_wall(coll, name, length, floor, posts, holes=(), arches=(), girt=None, reveal=()):
    """One flat A07 wall: y 0 .. length along, z from floor(y) to the ceiling, its timber proud into +x.
    holes: (y0, y1, z0, z1) rectangles open right through; arches: (yc, half-width, sill, spring) window openings;
    girt: (y0, y1) where a girt runs at UP_GIRT; reveal: holes (indices) cased in boards through the 0.5 m wall."""
    wood, iron = k.slot("wood"), G.mat_iron()
    P = []
    PW_, PT_, SH = .3, .2, .24
    for y in posts:
        f = floor(y)
        for sb in (-1, 1):
            P.append(G.box("post", (PT_, PW_ / 2, UP_CEIL - f), (PT_ / 2, y + sb * PW_ / 4, (UP_CEIL + f) / 2), .03, 5, wood, coll))
    # the sill along the floor, broken where an opening comes down to it
    br = sorted({0.0, length} | {b for b in (6.6, 8.0, 16.0) if 0 < b < length})
    stops = set(br)
    gaps = [(h[0], h[1]) for h in holes if h[2] <= floor((h[0] + h[1]) / 2) + .05]
    for g in gaps:
        stops |= {g[0], g[1]}
    stops = sorted(st for st in stops if 0 <= st <= length)
    for a, b in zip(stops, stops[1:]):
        if b - a < .05 or any(g[0] - 1e-4 <= a and b <= g[1] + 1e-4 for g in gaps):
            continue
        fa, fb = floor(a + 1e-4), floor(b - 1e-4)
        if abs(fa - fb) > .5 and abs(b - a) < 2.0:      # a riser (the ladder block's face): the girt line carries it
            continue
        P.append(G.strut("sill", (PT_ * .45, a, fa + SH / 2), (PT_ * .45, b, fb + SH / 2), SH, PT_ * .9, (1, 0, 0), wood, coll, .035))
    if girt:
        P.append(G.box("girt", (PT_ * .9, girt[1] - girt[0], .28), (PT_ * .45, (girt[0] + girt[1]) / 2, UP_GIRT), .04, 5, wood, coll))
    for hb in (0, 1):
        P.append(G.box("top plate", (PT_ * 1.1, length, .18), (PT_ * .55, length / 2, UP_CEIL - .09 - .18 * hb), .035, 5, wood, coll))
    # the reveals: boards round the doorways through the wall (jambs and head)
    for i in reveal:
        y0, y1, z0, z1 = holes[i]
        for yy, sy in ((y0, 1), (y1, -1)):
            P.append(G.box("door casing jamb", (.5, .05, z1 - z0), (-.25, yy + sy * .025, (z0 + z1) / 2), .015, 3, wood, coll))
        if z1 < UP_CEIL - .3:
            P.append(G.box("door casing head", (.5, y1 - y0, .05), (-.25, (y0 + y1) / 2, z1 - .025), .015, 3, wood, coll))
    # knee braces under the plate (and the girt), clear of every opening
    boxes = list(holes) + [(yc - hw - .3, yc + hw + .3, s0 - .4, sp + hw + .3) for yc, hw, s0, sp in arches]
    BR = .5
    for i, y in enumerate(posts):
        for su in (-1, 1):
            j = i + su
            yn = y + su * (PW_ / 2 + BR)
            if not (.05 < yn < length - .05):
                continue
            if 0 <= j < len(posts) and abs(posts[j] - y) < 2 * BR + .5:
                continue
            tops = [UP_CEIL - .36] + ([UP_GIRT - .14] if girt and girt[0] < y < girt[1] else [])
            for vt in tops:
                if vt - BR < floor(y) + 1.0:
                    continue
                y_lo, y_hi = min(y, yn), max(y, yn)
                if any(not (y_hi < h[0] - .1 or y_lo > h[1] + .1 or vt < h[2] or vt - BR > h[3] + .3) for h in boxes):
                    continue
                P.append(knee_local("knee brace", PT_ * .42, PT_ * .7, y + su * PW_ / 2, vt, su, BR, .18, wood, coll))
    for y in posts:
        vs = [UP_CEIL - .18, floor(y) + SH / 2] + ([UP_GIRT] if girt and girt[0] < y < girt[1] else [])
        for v in vs:
            P.append(G.cyl("bolt washer", 'X', .055, .012, (PT_ + .004, y, v), 16, .004, iron, coll))
            P.append(G.dome("bolt", (PT_ + .01, y, v), (1, 0, 0), .04, iron, coll, .6))
    frame = G.join(P, name)
    # the plaster: one slab just behind the timber (a single outline along the floor line, extruded 0.02), its holes cut
    ys = sorted({0.0, length} | {b for b in (6.6, 8.0, 16.0) if 0 < b < length})
    outline = []
    for i, y in enumerate(ys):
        if 0 < i < len(ys) - 1 and abs(floor(y - 1e-4) - floor(y + 1e-4)) > 1e-3:
            outline += [(y, floor(y - 1e-4)), (y, floor(y + 1e-4))]
        else:
            outline.append((y, floor(min(max(y, 1e-4), length - 1e-4))))
    outline += [(length, UP_CEIL), (0.0, UP_CEIL)]
    slab = bmesh.new()
    vs = [slab.verts.new((.02, y, z)) for y, z in outline]
    f = slab.faces.new(vs)
    r = bmesh.ops.extrude_face_region(slab, geom=[f])
    for v in [e for e in r["geom"] if isinstance(e, bmesh.types.BMVert)]:
        v.co.x = 0.0
    bmesh.ops.recalc_face_normals(slab, faces=slab.faces)
    pl = k.new_object(name + " plaster", slab, coll, ("plaster",))
    cutters = []
    for y0, y1, z0, z1 in holes:
        c = G.box("cut", (2, y1 - y0, z1 - z0 + (.2 if z1 >= UP_CEIL - 1e-4 else 0)), (0, (y0 + y1) / 2, (z0 + z1) / 2 + (.1 if z1 >= UP_CEIL - 1e-4 else 0)), 0, 1, wood, coll)
        cutters.append(c)
    for yc, hw, s0, sp in arches:
        hb = bmesh.new()
        vs = [hb.verts.new((-1, yc + x, z)) for x, z in arch_path(hw, s0, sp, 20)]
        f = hb.faces.new(vs)
        r = bmesh.ops.extrude_face_region(hb, geom=[f])
        for v in [e for e in r["geom"] if isinstance(e, bmesh.types.BMVert)]:
            v.co.x += 2
        bmesh.ops.recalc_face_normals(hb, faces=hb.faces)
        me = bpy.data.meshes.new("arch cut"); hb.to_mesh(me)
        c = bpy.data.objects.new("arch cut", me); coll.objects.link(c)
        cutters.append(c)
    for c in cutters:
        m = pl.modifiers.new("cut", "BOOLEAN"); m.object = c; m.operation = 'DIFFERENCE'; m.solver = 'EXACT'
    bpy.context.view_layer.objects.active = pl
    for m in list(pl.modifiers):
        bpy.ops.object.modifier_apply(modifier=m.name)
    for c in cutters:
        bpy.data.objects.remove(c)
    k.surface_uvs(pl)
    pl.parent = frame
    return frame, pl


def make_up_walls(coll):
    out = []
    zf = lambda y: up_floor(UP_Z0 + y)                  # west: y = Unity z - 108
    wholes = [(0.0, 4.0, 14.0, 17.5), (18.0, 22.0, 18.5, UP_CEIL)]
    arches = [(zc - UP_Z0, WIN_W / 2, WIN_SILL, WIN_SPRING) for zc in WIN_ZC]
    w, wp = a07_wall(coll, "pg_g5_upper_wall_west", 23.0, zf, [4.15, 6.4, 8.75, 15.25, 17.85, 22.15], wholes, arches,
                     (4.0, 8.0), (0, 1))
    out.append(w)
    ze = lambda y: up_floor(UP_Z1 - y)                  # east: y = 131 - Unity z (built from the north), turned 180
    e, ep = a07_wall(coll, "pg_g5_upper_wall_east", 23.0, ze, [.15, 2.3, 4.6, 6.9, 9.2, 11.5, 13.8, 16.1, 18.4, 20.7, 22.85],
                     (), (), (15.0, 23.0))
    e.rotation_euler = (0, 0, math.pi); e.location = (4.0, 23.0, 0)
    out.append(e)
    s_, sp_ = a07_wall(coll, "pg_g5_upper_wall_south", 4.0, lambda y: 14.0, [.15, 2.0, 3.85], (), (), (0.0, 4.0))
    s_.rotation_euler = (0, 0, math.pi / 2); s_.location = (4.0, 0, 0)
    out.append(s_)
    n_, np_ = a07_wall(coll, "pg_g5_upper_wall_north", 4.0, lambda y: 18.5, [.15, 2.0, 3.85])
    n_.rotation_euler = (0, 0, -math.pi / 2); n_.location = (0, 23.0, 0)
    out.append(n_)
    return out


def main_upwalls(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G5 upper walls")
    bpy.context.scene.collection.children.link(coll)
    walls = make_up_walls(coll)
    bpy.context.view_layer.update()
    tri = sum(len(p.vertices) - 2 for o in coll.objects if o.type == 'MESH' for p in o.data.polygons)
    for o in walls:
        vs = [o.matrix_world @ v.co for v in o.data.vertices]
        print("UPWALL %s  x %.2f..%.2f  y %.2f..%.2f  z %.2f..%.2f" % (o.name, min(v.x for v in vs), max(v.x for v in vs),
              min(v.y for v in vs), max(v.y for v in vs), min(v.z for v in vs), max(v.z for v in vs)))
    print("UPWALL tris %d" % tri)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g5_upper_walls.blend"))
    # stills: the windows in their holes, the ladder, the floor / ramp (stand-ins), seen from inside with the roof off
    win = make_windows(coll)
    win.location = (0, 12.0, 0)
    lad, _ = make_ladder(coll)
    lad.location = (2.0, 6.6, 0)
    wd = k.slot("wood")
    G.box("floor 14 (stand-in)", (4, 6.6, .1), (2, 3.3, 13.95), 0, 1, wd, coll)
    G.box("ladder block (stand-in)", (4, 1.4, 3.5), (2, 7.3, 15.75), 0, 1, k.slot("plaster"), coll)
    G.strut("ramp (stand-in)", (2, 8, 17.45), (2, 16, 18.45), 4, .1, (0, 0, 1), wd, coll, 0)
    G.box("doorstep (stand-in)", (4, 7, .1), (2, 19.5, 18.45), 0, 1, wd, coll)
    k.preview_materials()
    sc, cam = G.setup_scene()
    east = [o for o in coll.objects if o.name.startswith("pg_g5_upper_wall_east")]
    west = [o for o in coll.objects if o.name.startswith("pg_g5_upper_wall_west")]
    for o in east: o.hide_render = True
    a = os.path.join(STILLS, "pg_g5_upwalls_%s_west.png" % ver)
    G.shoot(sc, cam, (0, 11.5, 18), 25, (1600, 800), a, view=(1.0, -.05, .08))
    G.whiten(a)
    for o in east: o.hide_render = False
    for o in west + [win]: o.hide_render = True
    b = os.path.join(STILLS, "pg_g5_upwalls_%s_east.png" % ver)
    G.shoot(sc, cam, (4, 11.5, 18), 25, (1600, 800), b, view=(-1.0, .05, .08))
    G.whiten(b)
    for o in west + [win]: o.hide_render = False
    c = os.path.join(STILLS, "pg_g5_upwalls_%s_view.png" % ver)
    G.shoot(sc, cam, (2, 12, 17.5), 15, (1200, 1000), c, view=(.5, -1.0, .9))
    G.whiten(c)
    G.side_by_side([os.path.join(REF, "pg_g5_ref_A07_1_passage_wall_module.png"), a, b, c],
                   os.path.join(STILLS, "pg_g5_upwalls_%s_cmp.png" % ver), h=560)


# The east upper passage's floor and ceiling, as G4's confirmed store passage: honey boards along the passage, tops flush
# with the grey box's faces (14; the ladder block's top 17.5; the ramp 17.5 -> 18.5 with cross cleats; the skylight's
# doorstep 18.5), staggered joints, nails; thresholds through the west wall's two doorways (the beam's runs on over the
# ledge to x 9.3); the ladder block's south face boarded (the ladder stands on it); the ceiling at 22: two-board joists
# strapped to the top plates, plaster between. Model frame as the walls'.
import random as _random


def make_up_floor(coll):
    wood, iron, dark = k.slot("wood"), G.mat_iron(), k.slot("walnut")
    rnd = _random.Random(1212)
    P = []
    BW, BT, GAP = .3, .06, .014

    def run(name, za, zb, ya, yb, x0=0.0, x1=4.0, cleats=False, along=True):
        L = zb - za
        slope = (yb - ya) / L
        up = Vector((0, -slope, 1)).normalized()
        if not along:                                   # boards across x (thresholds)
            zz = za
            while zz < zb - .01:
                b = min(zb, zz + .22)
                P.append(G.box(name, (x1 - x0, b - zz - GAP, BT), ((x0 + x1) / 2, (zz + b) / 2 - UP_Z0, ya - BT / 2), .012, 3, wood, coll))
                for sx in (-1, 1):
                    P.append(G.cyl("nail", 'Z', .016, .008, ((x0 + x1) / 2 + sx * (x1 - x0) * .35, (zz + b) / 2 - UP_Z0, ya + .002), 6, 0, iron, coll))
                zz = b
            return
        nb = max(1, int(round((x1 - x0) / BW)))
        bw = (x1 - x0) / nb
        for i in range(nb):
            x = x0 + bw * (i + .5)
            cuts, c = [za], za + rnd.uniform(.3, 2.2)
            while c < zb - .6:
                cuts.append(c)
                c += rnd.uniform(1.8, 2.8)
            cuts.append(zb)
            for a, b in zip(cuts, cuts[1:]):
                dh = rnd.uniform(-.006, 0.0)
                ha, hb = ya + slope * (a - za) + dh, ya + slope * (b - za) + dh
                if slope == 0:
                    P.append(G.box(name, (bw - GAP, b - a - GAP, BT), (x, (a + b) / 2 - UP_Z0, ha - BT / 2), .024, 2, wood, coll))
                else:
                    pa = Vector((x, a - UP_Z0 + GAP / 2, ha)) - up * BT / 2
                    pb = Vector((x, b - UP_Z0 - GAP / 2, hb)) - up * BT / 2
                    P.append(G.strut(name, pa, pb, bw - GAP, BT, up, wood, coll, .024))
                if b - a > .3:
                    for e, h in ((a + .06, ha), (b - .06, hb)):
                        for sx in (-1, 1):
                            P.append(G.cyl("nail", 'Z', .016, .008, (x + sx * bw * .28, e - UP_Z0, ya + slope * (e - za) + dh + .002), 6, 0, iron, coll))
        if cleats:
            c = za + .3
            while c < zb - .2:
                h = ya + slope * (c - za)
                P.append(G.box("ramp cleat", (x1 - x0 - .3, .09, .035), ((x0 + x1) / 2, c - UP_Z0, h + .0175), .016, 3, wood, coll))
                for cx in (x0 + .35, (x0 + x1) / 2, x1 - .35):
                    P.append(G.cyl("cleat nail", 'Z', .016, .008, (cx, c - UP_Z0, h + .037), 6, 0, iron, coll))
                c += .5
        bm = bmesh.new()
        d = BT + .004
        vs = [bm.verts.new(c) for c in ((x0, za - UP_Z0, ya - d), (x1, za - UP_Z0, ya - d), (x1, zb - UP_Z0, yb - d), (x0, zb - UP_Z0, yb - d))]
        bm.faces.new(vs)
        P.append(G._link("under the boards", bm, dark, coll))

    run("floor boards", UP_Z0, 114.6, 14.0, 14.0)
    run("block top boards", 114.6, 116.0, 17.5, 17.5)
    run("ramp boards", 116.0, 124.0, 17.5, 18.5, cleats=True)
    run("doorstep boards", 124.0, UP_Z1, 18.5, 18.5)
    run("beam threshold", UP_Z0, 112.0, 14.0, 14.0, -1.2, 0.0, along=False)   # through the wall and over the ledge (x 9.3)
    # (the skylight doorway's threshold through the wall is pg-top's pg_g6_doorstep_E, x 8.8 .. 10.5)
    # the ladder block's south face (z 114.6, 14 .. 17.5): upright boards, a nosing along its top edge
    y = 114.6 - UP_Z0
    nb = 13
    for i in range(nb):
        x = 4.0 * (i + .5) / nb
        P.append(G.box("riser board", (4.0 / nb - GAP, .05, 3.5 - .02), (x, y - .025, 15.75 - .01), .018, 2, wood, coll))
        for zz in (14.3, 17.2):
            P.append(G.cyl("nail", 'Y', .016, .008, (x, y - .052, zz), 6, 0, iron, coll))
    P.append(G.box("block nosing", (4.0, .1, .08), (2.0, y - .02, 17.5 - .04), .03, 4, wood, coll))
    frame = G.join(P, "pg_g5_upper_floor")
    k.surface_uvs(frame)
    return frame


def make_up_ceiling(coll):
    wood, plaster, iron = k.slot("wood"), k.slot("plaster"), G.mat_iron()
    P = []
    W, JW, JD, plate_in = 4.0, .26, .3, .22
    zs = []
    z = UP_Z0 + .9
    while z < UP_Z1 - .5:
        zs.append(z)
        z += 1.45
    for z in zs:
        y = z - UP_Z0
        for sb in (-1, 1):
            P.append(G.box("joist", (W - .02, JW / 2, JD), (W / 2, y + sb * JW / 4, UP_CEIL - JD / 2), .03, 5, wood, coll))
        for xe, sx in ((0, 1), (W, -1)):
            P.append(G.box("joist strap", (.34, JW + .03, .012), (xe + sx * (plate_in + .1), y, UP_CEIL - JD - .006), .004, 2, iron, coll))
            P.append(G.box("joist strap", (.012, JW + .03, .5), (xe + sx * (plate_in + .006), y, UP_CEIL - JD - .006), .004, 2, iron, coll))
            for dx in (.07, .22):
                P.append(G.dome("bolt", (xe + sx * (plate_in + dx), y, UP_CEIL - JD - .012), (0, 0, -1), .03, iron, coll, .6))
            P.append(G.dome("bolt", (xe + sx * (plate_in + .012), y, UP_CEIL - JD - .16), (sx, 0, 0), .03, iron, coll, .6))
    frame = G.join(P, "pg_g5_upper_ceiling")
    bm = bmesh.new()
    vs = [bm.verts.new(c) for c in ((0, 0, UP_CEIL - .005), (0, UP_Z1 - UP_Z0, UP_CEIL - .005), (W, UP_Z1 - UP_Z0, UP_CEIL - .005), (W, 0, UP_CEIL - .005))]
    bm.faces.new(vs)
    bm.normal_update()
    for f in bm.faces:
        if f.normal.z > 0:
            f.normal_flip()
    pl = k.new_object("pg_g5_upper_ceiling plaster", bm, coll, ("plaster",))
    k.surface_uvs(pl)
    pl.parent = frame
    return frame, pl, zs


def main_upfloor(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G5 upper floor")
    bpy.context.scene.collection.children.link(coll)
    fl = make_up_floor(coll)
    ce, cp, zs = make_up_ceiling(coll)
    vs = [v.co for v in fl.data.vertices]
    tri = sum(len(p.vertices) - 2 for o in (fl, ce, cp) for p in o.data.polygons)
    from mathutils.bvhtree import BVHTree
    dg = bpy.context.evaluated_depsgraph_get()
    tree = BVHTree.FromObject(fl, dg)
    inv = fl.matrix_world.inverted()

    def top_at(z, x=2.0):
        hit = tree.ray_cast(inv @ Vector((x, z - UP_Z0, 30)), Vector((0, 0, -1)))
        return (fl.matrix_world @ hit[0]).z if hit[0] else -1.0
    print("UPFLOOR tris %d  joists %d  tops: z110 %.3f (14)  z115.3 %.3f (17.5)  z120 %.3f (18.0)  z128 %.3f (18.5)" % (
        tri, len(zs), top_at(110), top_at(115.3), top_at(120), top_at(128)))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g5_upper_floor.blend"))
    walls = make_up_walls(coll)
    win = make_windows(coll); win.location = (0, 12.0, 0)
    lad, _ = make_ladder(coll); lad.location = (2.0, 6.6, 0)
    k.preview_materials()
    sc, cam = G.setup_scene()
    east = [o for o in coll.objects if o.name.startswith("pg_g5_upper_wall_east")]
    for o in east + [ce, cp]:
        o.hide_render = True
    a = os.path.join(STILLS, "pg_g5_upfloor_%s_floor.png" % ver)
    G.shoot(sc, cam, (2, 11.5, 16.5), 17, (1500, 1000), a, view=(1.0, -.7, .9))
    G.whiten(a)
    b = os.path.join(STILLS, "pg_g5_upfloor_%s_ladder.png" % ver)
    G.shoot(sc, cam, (2, 6.6, 16), 6.5, (1100, 1000), b, view=(.5, -1.0, .25))
    G.whiten(b)
    for o in [ce, cp]:
        o.hide_render = False
    c = os.path.join(STILLS, "pg_g5_upfloor_%s_ceiling.png" % ver)
    G.shoot(sc, cam, (2, 17, 20), 9, (1100, 1000), c, view=(.6, -1.0, -.45))
    G.whiten(c)
    G.side_by_side([a, b, c], os.path.join(STILLS, "pg_g5_upfloor_%s_cmp.png" % ver), h=640)


# The spare boards (the grey box's "PG spare boards (west)" on the store's 14 m landing by the beam's west doorway,
# (-14, 14.3, 104.7), and "(east)" on the east upper floor by its doorway, (14, 14.3, 108.8)): a low pile 0.9 deep x 0.6
# high x 1.4 along the wall, exactly the grey box's block - the beam boards' own chunky honey planks, loose, laid in
# layers on two bearers, a couple askew on top, two iron bands round the lower layers (the boards' straps, riveted).
# Model frame: the wall's face at x = 0, the room +x, y along the wall (centred), z up from the floor (0).
def make_spare_boards(coll, name="pg_g5_spare_boards", seed=1212):
    wood, iron = k.slot("wood"), iron_mat()
    rnd = _random.Random(seed)
    P = []
    D, L = .9, 1.4
    PT, PWID = .09, .29
    for yb in (-.48, .48):
        P.append(G.box("bearer", (D - .04, .14, .1), (D / 2, yb, .05), .025, 3, wood, coll))
    z = .1
    layers = 5
    for li in range(layers):
        n = 3 if li < layers - 1 else 2
        for i in range(n):
            if li == layers - 1:
                x = .2 + i * .42 + rnd.uniform(-.03, .03)
            else:
                x = .02 + PWID / 2 + i * (PWID + .015) + rnd.uniform(-.012, .012)
            ln = L - rnd.uniform(0, .08)
            y = rnd.uniform(-.03, .03)
            b = G.box("plank", (PWID, ln, PT), (x, y, z + PT / 2 + rnd.uniform(0, .004)), .022, 3, wood, coll)
            b.rotation_euler = (rnd.uniform(-.006, .006), rnd.uniform(-.006, .006),
                                rnd.uniform(-.09, .09) if li == layers - 1 else rnd.uniform(-.012, .012))
            P.append(b)
        z += PT + .003 + (.03 if li == layers - 2 else 0)
    # two iron bands round the five lower layers (the top two loose planks lie on them), riveted on top and the room face
    top = .1 + 4 * (PT + .003)
    x0, x1 = 0.0, .96
    for yb in (-.42, .42):
        bw, bt = .11, .016
        P.append(G.box("band top", (x1 - x0 + 2 * bt, bw, bt), ((x0 + x1) / 2, yb, top + bt / 2), .004, 2, iron, coll))
        P.append(G.box("band bottom", (x1 - x0 + 2 * bt, bw, bt), ((x0 + x1) / 2, yb, .1 - bt / 2), .004, 2, iron, coll))
        for xs in (x0 - bt / 2, x1 + bt / 2):
            P.append(G.box("band side", (bt, bw, top - .1 + 2 * bt), (xs, yb, (top + .1) / 2), .004, 2, iron, coll))
        for c, n in (((.3, yb, top + bt), (0, 0, 1)), ((.66, yb, top + bt), (0, 0, 1)),
                     ((x1 + bt, yb, top - .08), (1, 0, 0)), ((x1 + bt, yb, .2), (1, 0, 0))):
            P.append(G.dome("band rivet", c, n, .036, iron, coll, .6))
    ob = G.join(P, name)
    k.surface_uvs(ob)
    return ob


def main_spare(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G5 spare boards")
    bpy.context.scene.collection.children.link(coll)
    sp = make_spare_boards(coll)
    vs = [v.co for v in sp.data.vertices]
    tri = sum(len(p.vertices) - 2 for p in sp.data.polygons)
    print("SPARE  x %.2f..%.2f  y %.2f..%.2f  z %.2f..%.2f  tris %d" % (min(v.x for v in vs), max(v.x for v in vs),
          min(v.y for v in vs), max(v.y for v in vs), min(v.z for v in vs), max(v.z for v in vs), tri))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g5_spare_boards.blend"))
    # in place on the east upper floor: against the east wall (x 14.5) at z 108.8, by the beam's doorway
    walls = make_up_walls(coll)
    fl = make_up_floor(coll)
    sp.rotation_euler = (0, 0, math.pi)                 # the room to -x here
    sp.location = (4.0, 108.8 - UP_Z0, 14.0)
    win = make_windows(coll); win.location = (0, 12.0, 0)
    lad, _ = make_ladder(coll); lad.location = (2.0, 6.6, 0)
    k.preview_materials()
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g5_spare_%s_one.png" % ver)
    for o in coll.objects:
        o.hide_render = o is not sp
    G.shoot(sc, cam, (3.55, .8, 14.3), 2.2, (1000, 900), a, view=(-1.0, -.7, .55))
    G.whiten(a)
    for o in coll.objects:
        o.hide_render = o.name.startswith("pg_g5_upper_wall_west") or o.name.startswith("pg_g5_upper_ceiling")
    b = os.path.join(STILLS, "pg_g5_spare_%s_place.png" % ver)
    G.shoot(sc, cam, (2.6, 2.6, 15.6), 7.5, (1200, 1000), b, view=(-1.0, 1.0, .7))
    G.whiten(b)
    G.side_by_side([os.path.join(REF, "pg_g5_ref_A10_2_beam_board.png"), a, b],
                   os.path.join(STILLS, "pg_g5_spare_%s_cmp.png" % ver), h=640)


# The white rook frame worker (PG_A13's first cell), not in the four-people Tripo model: the user made it in Tripo
# (12-12, people_src/pg_people_tripo_a13_rook_worker.glb, one mesh 1 m tall, its own 4K maps). As pg_people_split does:
# origin at the feet (the footprint's centre from the lowest 3 cm), facing -y, scaled to the knight worker's height.
# Writes people_src/pg_people_rook_worker.blend ("PG person rook worker", its maps packed).
ROOK_GLB = os.path.join(HERE, "people_src", "pg_people_tripo_a13_rook_worker.glb")
ROOK_BLEND = os.path.join(HERE, "people_src", "pg_people_rook_worker.blend")
WORKER_H = 1.69


def prep_rook_worker():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=ROOK_GLB)
    src = next(o for o in bpy.context.scene.objects if o.type == "MESH")
    me = src.data
    me.transform(src.matrix_world)
    for o in list(bpy.context.scene.objects):
        if o is not src:
            bpy.data.objects.remove(o)
    src.parent = None
    src.matrix_world = Matrix()
    co = [v.co.copy() for v in me.vertices]
    lo = min(v.z for v in co); hi = max(v.z for v in co)
    feet = [v for v in co if v.z < lo + .03]
    fx = (min(v.x for v in feet) + max(v.x for v in feet)) / 2
    fy = (min(v.y for v in feet) + max(v.y for v in feet)) / 2
    sc_ = WORKER_H / (hi - lo)
    me.transform(Matrix.Scale(sc_, 4) @ Matrix.Translation((-fx, -fy, -lo)))
    src.name = me.name = "PG person rook worker"
    src.data.materials[0].name = "PG | people_rook"
    for p_ in me.polygons:
        p_.use_smooth = True
    for im in bpy.data.images:
        if not im.packed_file:
            im.pack()
    bpy.ops.wm.save_as_mainfile(filepath=ROOK_BLEND)
    vs = [v.co for v in me.vertices]
    print("ROOK tris %d  height %.2f  x %.2f..%.2f  y %.2f..%.2f  scale %.3f" % (sum(len(q.vertices) - 2 for q in me.polygons),
          max(v.z for v in vs), min(v.x for v in vs), max(v.x for v in vs), min(v.y for v in vs), max(v.y for v in vs), sc_))


def load_rook_worker(coll):
    with bpy.data.libraries.load(ROOK_BLEND) as (data_from, data_to):
        data_to.objects = ["PG person rook worker"]
    w = data_to.objects[0]
    coll.objects.link(w)
    return w


# The hanging crews (the grey box's "PG hanging crew n": two standing workers at +-0.45 along the beam, their feet 2.05
# under the beam's level and 1.5 off its middle on the rail's side, facing the beam; the crew slides along the beam with
# its gap). They hang: a cradle rides the crews' rail on two iron trolleys (grooved wheels on top of the rail, cheek
# plates either side), flat iron hangers down to a plank footboard under their feet, a waist-high guard rail on the
# outer side. The people are the user's Tripo A13 workers (pg_people_split), never the banquet's. Model frame: the
# crew's own (origin at the feet's level under the crew's middle; x away from the beam, y along it, z up); the rail
# runs at (RAIL_X - 1.5, RAIL_Z + 2.05) here.
CREW_X, CREW_Z = BOARD_WIDE / 2 + .5, -2.05
FACE_BEAM = -math.pi / 2                            # the people's front (-y) turned to -x: facing the beam
PEOPLE_BLEND = os.path.join(HERE, "people_src", "pg_people_split.blend")


def make_cradle(coll, name="pg_g5_crew_cradle"):
    iron, wood = iron_mat(), k.slot("wood")
    P = []
    rx, rz = RAIL_X - CREW_X, RAIL_Z - CREW_Z
    FL, FD, FT = 1.7, .8, .08                           # the footboard: along, across, thick
    fx0, fx1 = rx - .12, rx - .12 + FD
    # the footboard: three planks along on two iron-shod bearers across, its top at 0 (the feet)
    for i in range(3):
        w = FD / 3
        P.append(G.box("foot plank", (w - .012, FL, FT), (fx0 + w * (i + .5), 0, -FT / 2), .02, 3, wood, coll))
    for y in (-FL / 2 + .18, FL / 2 - .18):
        P.append(G.box("bearer", (FD + .06, .14, .1), ((fx0 + fx1) / 2, y, -FT - .05), .025, 3, wood, coll))
        P.append(G.box("bearer shoe", (FD + .08, .16, .014), ((fx0 + fx1) / 2, y, -FT - .1 - .007), .004, 2, iron, coll))
    # a toe board round the outer side and both ends
    P.append(G.box("toe board", (.07, FL, .2), (fx1 - .035, 0, .1), .02, 3, wood, coll))
    for sy in (-1, 1):
        P.append(G.box("toe board", (FD, .07, .2), ((fx0 + fx1) / 2, sy * (FL / 2 - .035), .1), .02, 3, wood, coll))
    # the hangers: flat iron bars from each trolley down to the bearers' ends (both sides of the board)
    for sy in (-1, 1):
        y = sy * (FL / 2 - .18)
        top = (rx, y, rz - .16)
        for xe in (fx0 + .02, fx1 - .02):
            P.append(G.strut("hanger", (xe, y, -FT - .1), top, .11, .035, (0, 1, 0), iron, coll, .01))
            P.append(G.dome("hanger rivet", (xe, y - sy * .012 * 0, -FT - .05), (1 if xe > rx else -1, 0, 0), .04, iron, coll, .6))
        # the trolley: two grooved wheels on the rail, cheek plates either side, a yoke under the rail
        for dy in (-.14, .14):
            P.append(G.cyl("trolley wheel", 'X', .075, .07, (rx, y + dy, rz + .045 + .065), 20, .012, iron, coll))
            P.append(G.cyl("wheel boss", 'X', .03, .19, (rx, y + dy, rz + .045 + .065), 12, .006, iron, coll))
        for sx in (-1, 1):
            P.append(G.box("cheek plate", (.02, .44, .3), (rx + sx * .085, y, rz + .03), .01, 3, iron, coll))
            for dy in (-.14, .14):
                P.append(G.dome("axle nut", (rx + sx * .097, y + dy, rz + .11), (sx, 0, 0), .028, iron, coll, .7))
        P.append(G.box("yoke", (.2, .12, .06), (rx, y, rz - .13), .015, 3, iron, coll))
        P.append(G.cyl("yoke pin", 'Y', .025, .16, (rx, y, rz - .13), 12, .005, iron, coll))
    # the guard rail on the outer side: two posts off the toe board, a top rail and a mid rail
    gx = fx1 - .03
    for sy in (-1, 1):
        y = sy * (FL / 2 - .06)
        P.append(G.box("guard post", (.11, .11, 1.0), (gx, y, .5), .025, 4, wood, coll))
        P.append(G.box("post strap", (.12, .12, .06), (gx, y, .17), .008, 2, iron, coll))
        P.append(G.box("post strap", (.12, .12, .06), (gx, y, .85), .008, 2, iron, coll))
    P.append(G.cyl("guard rail", 'Y', .065, FL + .04, (gx, 0, 1.0), 20, .015, wood, coll))
    P.append(G.box("mid rail", (.08, FL - .1, .12), (gx, 0, .55), .025, 4, wood, coll))
    ob = G.join(P, name)
    k.surface_uvs(ob)
    return ob


def load_worker(coll, which="PG person knight worker"):
    with bpy.data.libraries.load(PEOPLE_BLEND) as (data_from, data_to):
        data_to.objects = [which]
    w = data_to.objects[0]
    w.data.materials.clear()
    w.data.materials.append(k.slot("people"))
    coll.objects.link(w)
    w.parent = None
    return w


def people_preview():
    m = k.slot("people")
    nt = m.node_tree
    p = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = bpy.data.images.load(os.path.join(HERE, "people_src", "pg_people_basecolor.png"))
    nt.links.new(t.outputs["Color"], p.inputs["Base Color"])


def main_crew(ver):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G5 hanging crew")
    bpy.context.scene.collection.children.link(coll)
    cr = make_cradle(coll)
    vs = [v.co for v in cr.data.vertices]
    tri = sum(len(p.vertices) - 2 for p in cr.data.polygons)
    print("CRADLE  x %.2f..%.2f  y %.2f..%.2f  z %.2f..%.2f  tris %d" % (min(v.x for v in vs), max(v.x for v in vs),
          min(v.y for v in vs), max(v.y for v in vs), min(v.z for v in vs), max(v.z for v in vs), tri))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g5_crew_cradle.blend"))
    # in place: the beam, a run of boards, the crew at the beam's middle with two knight workers facing the beam (-x)
    beam = make_beam(coll)
    bd = make_board(coll)
    l = LENGTH / SLOTS
    for j in range(SLOTS):
        if j == 7:
            continue
        c = bd.copy(); coll.objects.link(c)
        c.location = (0, -LENGTH / 2 + l * (j + .5), 0)
    bd.hide_render = True
    yc = -LENGTH / 2 + l * 7.5
    cr.location = (CREW_X, yc, CREW_Z)
    knight = load_worker(coll)
    rook = load_rook_worker(coll)
    ws = []
    for src_, dy in ((rook, -.45), (knight, .45)):
        w = src_.copy(); coll.objects.link(w)
        w.rotation_mode = 'XYZ'                         # glTF people come in quaternion mode
        w.rotation_euler = (0, 0, FACE_BEAM)
        w.location = (CREW_X, yc + dy, CREW_Z)
        ws.append(w)
    knight.hide_render = rook.hide_render = True
    bpy.context.view_layer.update()
    wv = [w.matrix_world @ v.co for v in ws[0].data.vertices]
    print("WORKER height %.2f  x %.2f..%.2f  head top %.2f (beam frame)" % (max(v.z for v in wv) - min(v.z for v in wv),
          min(v.x for v in wv), max(v.x for v in wv), max(v.z for v in wv)))
    k.preview_materials()
    people_preview()
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g5_crew_%s_cradle.png" % ver)
    for o in coll.objects:
        o.hide_render = o.name != cr.name
    G.shoot(sc, cam, (CREW_X - .1, yc, CREW_Z + .9), 3.4, (1000, 1000), a, view=(1.0, -.8, .45))
    G.whiten(a)
    for o in coll.objects:
        o.hide_render = o is bd or o is knight or o is rook
    b = os.path.join(STILLS, "pg_g5_crew_%s_place.png" % ver)
    G.shoot(sc, cam, (CREW_X * .5, yc, -1.0), 5.0, (1100, 1000), b, view=(1.0, -.7, .3))
    G.whiten(b)
    c = os.path.join(STILLS, "pg_g5_crew_%s_below.png" % ver)
    G.shoot(sc, cam, (.9, yc, -1.2), 5.5, (1300, 900), c, view=(-1.0, -.8, -.25))
    G.whiten(c)
    # the rook worker alone from the front, as the sheet's cell
    for o in coll.objects:
        o.hide_render = o is not ws[0]
    d = os.path.join(STILLS, "pg_g5_crew_%s_rook.png" % ver)
    G.shoot(sc, cam, (CREW_X, yc - .45, CREW_Z + .85), 2.0, (700, 1000), d, view=(-1.0, -.25, .05))
    G.whiten(d)
    G.side_by_side([os.path.join(REF, "pg_g5_ref_A13_1_beam_worker_rook.png"), d,
                    os.path.join(REF, "pg_g5_ref_A13_2_beam_worker_knight.png"), b, c],
                   os.path.join(STILLS, "pg_g5_crew_%s_cmp.png" % ver), h=640)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if argv and argv[0] == "rookprep":
        return prep_rook_worker()
    if argv and argv[0] == "crew":
        return main_crew(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "spare":
        return main_spare(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "upfloor":
        return main_upfloor(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "upwalls":
        return main_upwalls(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "ladder":
        return main_ladder(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "window":
        return main_window(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "portrait":
        return main_portrait(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "chain":
        return main_chain(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "board":
        return main_board(argv[1] if len(argv) > 1 else "v1")
    if argv and argv[0] == "beam":
        return main_beam(argv[1] if len(argv) > 1 else "v1")
    return main_beam("v1")


main()
