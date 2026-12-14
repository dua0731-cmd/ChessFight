"""Royal portrait gallery G8: the hall's ceiling and skylight (pg-air, 2026-12-12; the split after R1094: pg-shell has the
walls and their cornice, pg-air everything on and over the cornice's top).

    blender -b --factory-startup --python pg_g8_ceiling.py -- <part> <version> [export]
    parts: vault (A02a, as PG_C0: confirmed v6 12-13), frieze (A02d: confirmed v5 12-13), beams (A02c: confirmed v4 12-13)

Target pictures: PG_A02 (stills/g8/ref/pg_g8_ref_A02a_skylight_vault_bay.png, A02b ceiling edge band, A02c beam under the
skylight, A02d eave frieze), PG_C0 / C4 / C6 for where they sit.

The grey box (PortraitGalleryBuilder.Hall): the hall x -10 .. 10 (the walls' faces), z 8 .. 159.6, a flat slab "PG ceiling"
at 24 .. 24.3 and 18 panes "PG skylight pane" 8 x 6.5 m at z 14 + 8 n, just under it. No colliders up there: the ceiling
is a picture only. pg-shell's cornice (pg_g8_walls): 23.18 .. 24.0, its front at |x| 9.774; things set on it keep their
front at |x| >= 9.80 and their bottom at 24.0.

The ceiling's section (this file's layout, x from the middle):
  24.0 .. 25.0   A02d frieze: cream stone, standing on the cornice, front |x| 9.80
  25.0 .. 25.2   A02b edge band: a flat coffered stone ceiling from the frieze in to the vault's curb (|x| 4.6)
  25.2 ..        A02a vault: a half-round iron and glass barrel, radius 4.3 to the glass, along the whole hall
  under 25.0     A02c beams: honey timber across the hall at the panes' gaps (z 18 + 8 n), iron straps
Model frame: the section's (Blender x, y, z = Unity x, z, y).
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
_keep = sys.argv
sys.argv = ["x", "--", "none", "x"]
import pg_g3_scaffold as G   # noqa: E402  (pg-air's shared shapes: box, cyl, dome, join, stills; importing resets the scene)
sys.argv = _keep
import pg_kit as k           # noqa: E402

STILLS = os.path.join(HERE, "stills", "g8")
REF = os.path.join(STILLS, "ref")

Z0, Z1 = 8.0, 159.6                      # the hall's south and north walls' faces
Y_SPRING = 25.2                          # the vault's springing (on the frieze, over the cornice)
# The user (12-12): "폭 넓혀서 컨셉 처럼" - the vault spans the hall as in PG_C0 (from the frieze on one wall to the other),
# a half-ellipse: A across (to the glass), B the rise.
A_GLASS, B_GLASS = 9.3, 7.0
RIB_IN, RIB_OUT, RIB_W = -.22, .32, .44   # the ribs' depth inside and outside the glass, their width along the hall
RIB_STEP = 2.6                           # a rib every ~2.6 m
PURLIN_DEG = tuple(range(12, 180, 12))   # C0: a fine grid of glazing bars along the hall
CROSS_PER_BAY = 2                        # cross bars between two ribs
CURB_X0, CURB_X1, CURB_H = 8.95, 9.8, .5


def ell(t, d=0.0):
    """The vault's section at parameter t (radians, 0 = east, pi/2 = crown), d metres off the glass along its normal:
    (x, height over the springing)."""
    x, y = A_GLASS * math.cos(t), B_GLASS * math.sin(t)
    nx, ny = B_GLASS * math.cos(t), A_GLASS * math.sin(t)
    n = math.hypot(nx, ny)
    return x + d * nx / n, y + d * ny / n


def normal_angle(t):
    return math.atan2(A_GLASS * math.sin(t), B_GLASS * math.cos(t))


def _arc_lengths(ts, d):
    out, s = [0.0], 0.0
    for a, b in zip(ts, ts[1:]):
        (x0, y0), (x1, y1) = ell(a, d), ell(b, d)
        s += math.hypot(x1 - x0, y1 - y0)
        out.append(s)
    return out


def arch(name, d0, d1, z0, z1, a0, a1, segs, mat, coll, bevel=.02):
    """A rib (or a cross bar) following the vault's section from d0 to d1 off the glass, angles a0 .. a1 (degrees), z0 to z1
    along the hall (Blender y). Its UVs run along the arc (U = metres along the curve), so the wood's grain and the boards of
    the tile bend with the rib instead of cutting across it (the user, 12-12: "이어지게 자연스럽게")."""
    bm = bmesh.new()
    ts = [math.radians(a0 + (a1 - a0) * i / segs) for i in range(segs + 1)]
    rings = []
    for t in ts:
        ring = []
        for d in (d0, d1):
            x, y = ell(t, d)
            for z in (z0, z1):
                ring.append(bm.verts.new((x, z, Y_SPRING + y)))
        rings.append(ring)                           # 0 = in z0, 1 = in z1, 2 = out z0, 3 = out z1
    lay = bm.loops.layers.uv.verify()
    s_in, s_out = _arc_lengths(ts, d0), _arc_lengths(ts, d1)
    s_mid = _arc_lengths(ts, (d0 + d1) / 2)
    faces = []
    for i, (p, q) in enumerate(zip(rings, rings[1:])):
        for vs, us, vv in (((p[0], p[1], q[1], q[0]), (s_in[i], s_in[i], s_in[i + 1], s_in[i + 1]), (z0, z1, z1, z0)),
                           ((p[3], p[2], q[2], q[3]), (s_out[i], s_out[i], s_out[i + 1], s_out[i + 1]), (z1, z0, z0, z1)),
                           ((p[2], p[0], q[0], q[2]), (s_mid[i], s_mid[i], s_mid[i + 1], s_mid[i + 1]), (d1, d0, d0, d1)),
                           ((p[1], p[3], q[3], q[1]), (s_mid[i], s_mid[i], s_mid[i + 1], s_mid[i + 1]), (d0, d1, d1, d0))):
            f = bm.faces.new(vs)
            for lp, u, v in zip(f.loops, us, vv):
                lp[lay].uv = (u, v)
            faces.append(f)
    for r, sgn in ((rings[0], 1), (rings[-1], -1)):
        f = bm.faces.new((r[0], r[2], r[3], r[1]))
        for lp in f.loops:
            lp[lay].uv = (lp.vert.co.y * .3, lp.vert.co.z * .3)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel > 0:
        sharp = [e for e in bm.edges if e.is_manifold and e.calc_face_angle(0) > math.radians(45)]
        bmesh.ops.bevel(bm, geom=sharp, offset=bevel, segments=1, profile=.5, affect='EDGES', clamp_overlap=True)
    bm.normal_update()
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    ob["pg_own_uvs"] = 1
    me.materials.append(mat)
    coll.objects.link(ob)
    return ob


def shell(name, z0, z1, segs, mat, coll):
    """The glass: the half-ellipse surface both ways (two faces 6 mm apart, outward and inward)."""
    bm = bmesh.new()
    for d, out in ((.003, True), (-.003, False)):
        row0, row1 = [], []
        for i in range(segs + 1):
            x, y = ell(math.pi * i / segs, d)
            row0.append(bm.verts.new((x, z0, Y_SPRING + y)))
            row1.append(bm.verts.new((x, z1, Y_SPRING + y)))
        for i in range(segs):
            f = (row0[i], row0[i + 1], row1[i + 1], row1[i])
            bm.faces.new(f if not out else tuple(reversed(f)))
    bm.normal_update()
    return G._link(name, bm, mat, coll, Vector((0, 1, 0)))


def lunette(name, zf, mat_glass, mat_wood, coll):
    """An end of the vault, in its end rib's middle plane y = zf: the half-ellipse glazed and a grid of bars that stop at
    the rib's inner edge (they butt into it, nothing laid over the rib)."""
    P = []
    bm = bmesh.new()
    segs = 64
    for dz, flip in ((.003, False), (-.003, True)):
        c = bm.verts.new((0, zf + dz, Y_SPRING))
        rim = []
        for i in range(segs + 1):
            x, y = ell(math.pi * i / segs, RIB_IN + .02)
            rim.append(bm.verts.new((x, zf + dz, Y_SPRING + y)))
        for a, b in zip(rim, rim[1:]):
            bm.faces.new((c, b, a) if flip else (c, a, b))
    bm.normal_update()
    P.append(G._link(name + " glass", bm, mat_glass, coll, Vector((0, 1, 0))))
    ai, bi = A_GLASS + RIB_IN, B_GLASS + RIB_IN      # the rib's inner edge, near enough an ellipse
    for x in (-6.2, -3.1, 0.0, 3.1, 6.2):
        h = bi * math.sqrt(max(1 - (x / ai) ** 2, 0)) + .03
        P.append(G.box(name + " bar", (.2, .2, h), (x, zf, Y_SPRING + h / 2), .03, 3, mat_wood, coll))
    for y in (2.4, 4.7):
        w = 2 * ai * math.sqrt(max(1 - (y / bi) ** 2, 0)) + .06
        P.append(G.box(name + " bar", (w, .2, .2), (0, zf, Y_SPRING + y), .03, 3, mat_wood, coll))
    # the sill the uprights stand on: a beam across the end at the springing, from curb to curb
    P.append(G.box(name + " sill", (2 * CURB_X1, .36, .4), (0, zf, Y_SPRING + .1), .03, 3, mat_wood, coll))
    return P


def make_vault(coll, z0=Z0, z1=Z1, ends=True):
    """The skylight over the whole hall (or z0 .. z1 for the stills), as PG_C0: honey wood ribs every ~2.6 m standing on
    a curb along each frieze, square bosses at their feet, glazing bars along and across, the glass, the two ends."""
    # the user (12-12, with a crop of PG_C0): honey wood ribs and bars over pale sky glass, as the concept - not A02a's iron
    wood, glass = k.slot("wood"), k.slot("glass")
    P = []
    L = z1 - z0
    n = max(1, int(round(L / RIB_STEP)))
    step = L / n
    ribs = [z0 + RIB_W / 2 + .02] + [z0 + step * i for i in range(1, n)] + [z1 - RIB_W / 2 - .02]
    for zr in ribs:
        P.append(arch("vault rib", RIB_IN, RIB_OUT, zr - RIB_W / 2, zr + RIB_W / 2, 0, 180, 36, wood, coll))
        for sx in (-1, 1):
            bx0, bx1 = CURB_X0 - .05, CURB_X1
            P.append(G.box("rib boss", (bx1 - bx0, RIB_W + .16, .62), (sx * (bx0 + bx1) / 2, zr, Y_SPRING + .21), .04, 3, wood, coll))
    for sx in (-1, 1):
        P.append(G.box("vault curb", (CURB_X1 - CURB_X0, L, CURB_H), (sx * (CURB_X0 + CURB_X1) / 2, (z0 + z1) / 2, Y_SPRING + CURB_H / 2 - .1),
                       .03, 3, wood, coll))
    # glazing bars along the hall, square to the glass, and the glass itself: from the end rib to the end rib (they die
    # into the ribs' middles, so nothing pokes out past the half-moon ends)
    g0, g1 = ribs[0], ribs[-1]
    for deg in PURLIN_DEG:
        t = math.radians(deg)
        x, y = ell(t, -.02)
        phi = normal_angle(t)
        P.append(G.box("glazing bar", (.13, g1 - g0, .12), (x, (g0 + g1) / 2, Y_SPRING + y), .02, 2, wood, coll,
                       rot=(0, math.pi / 2 - phi, 0)))
    for za, zb in zip(ribs, ribs[1:]):
        for j in range(1, CROSS_PER_BAY + 1):
            zc = za + (zb - za) * j / (CROSS_PER_BAY + 1)
            P.append(arch("glazing cross bar", -.09, .04, zc - .055, zc + .055, 3, 177, 28, wood, coll, 0))
    P.append(shell("vault glass", g0, g1, 64, glass, coll))
    if ends:
        P += lunette("vault end S", ribs[0], glass, wood, coll)
        P += lunette("vault end N", ribs[-1], glass, wood, coll)
    glass_parts = [o for o in P if " glass" in o.name or o.name.startswith("vault glass")]
    wood_parts = [o for o in P if o not in glass_parts]
    ob = G.join(wood_parts, "pg_g8_vault_wood")
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(35))
    gl = G.join(glass_parts, "pg_g8_vault_glass")
    return ob, gl


def report(objs):
    if len(objs) > 4:
        print("CEIL %d pieces, %d tris" % (len(objs), sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs)))
        return
    for ob in objs:
        vs = [ob.matrix_world @ v.co for v in ob.data.vertices]
        tri = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        print("CEIL %s x %.2f..%.2f  z(unity) %.2f..%.2f  y(unity) %.2f..%.2f  tris %d" % (
            ob.name, min(v.x for v in vs), max(v.x for v in vs), min(v.y for v in vs), max(v.y for v in vs),
            min(v.z for v in vs), max(v.z for v in vs), tri))


def fresh(name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    return col


def clear_glass():
    """Stills only: the glass slot drawn see-through, pale blue-white like the sheet's panes."""
    m = k.slot("glass")
    p = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    p.inputs["Base Color"].default_value = (.62, .8, 1.0, 1)
    p.inputs["Alpha"].default_value = .22
    for s_ in ("Transmission Weight", "Transmission"):
        if s_ in p.inputs:
            p.inputs[s_].default_value = 0.0
    for attr, val in (("surface_render_method", "BLENDED"), ("blend_method", "BLEND")):
        try:
            setattr(m, attr, val)
        except (AttributeError, TypeError):
            pass


def stills_vault(ver):
    col = fresh("G8 vault still")
    clear_glass()
    objs = make_vault(col, 70.0, 80.4, ends=True)
    report(objs)
    k.preview_materials()                       # the wood draws the library's tile on metre UVs, as Unity will
    clear_glass()
    # (the joined wood keeps every piece's own grain UVs: G's boxes along their length, the arcs along the curve)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g8_vault.blend"))
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g8_vault_%s_sheet.png" % ver)
    G.shoot(sc, cam, (0, 75.2, Y_SPRING + 3.0), 26.0, (1000, 760), a, view=(-1.0, -1.25, .75))
    G.whiten(a)
    b = os.path.join(STILLS, "pg_g8_vault_%s_below.png" % ver)
    G.shoot(sc, cam, (0, 75.2, Y_SPRING + 3.5), 21.0, (1000, 760), b, view=(.12, -1.0, -.55))
    G.whiten(b)
    c = os.path.join(STILLS, "pg_g8_vault_%s_close.png" % ver)
    G.shoot(sc, cam, (5.6, 70.3, Y_SPRING + 3.6), 4.2, (760, 760), c, view=(.25, 1.0, -.3))
    G.whiten(c)
    G.side_by_side([os.path.join(REF, "pg_g8_ref_C0_vault.png"), b, a, c],
                   os.path.join(STILLS, "pg_g8_vault_%s_cmp.png" % ver), h=700)


# ------------------------------------------------------------------ A02d: the frieze on the cornice
# The band on all four walls from the cornice's top (24.0) to the vault's curb (25.1). In a wall's own terms: s along the
# wall, d out from the wall's grey face into the hall, h over 24.0. A02d: a plinth, a gold astragal, a flat cream face with
# swags hung from rosettes (a rosette under every rib), and a crowning ledge that reaches out under the vault's curb.
FRIEZE_FACE = .20            # the face's d: front at |x| 9.80 on the long walls, clear of pg-shell's cornice (front 9.694)
FRIEZE_TOP = 1.1             # 25.1: the curb's underside
FRIEZE_LOW = [False]         # export: fewer segments on the ornaments (seen from 20 m down; the stills keep them fine)
LEDGE_D = 1.15               # the crowning ledge reaches |x| 8.85, past the curb's inner edge (8.95)


def _fillet(pts, r, segs=3, skip=()):
    """Round a closed polygon's corners (the ones on the wall, index in `skip`, stay sharp): A02d's soft stone."""
    out = []
    n = len(pts)
    for i in range(n):
        p = Vector((*pts[i], 0))
        if i in skip:
            out.append(pts[i])
            continue
        a, b = Vector((*pts[i - 1], 0)), Vector((*pts[(i + 1) % n], 0))
        u, v = (a - p), (b - p)
        rr = min(r, u.length * .45, v.length * .45)
        if rr < 1e-4:
            out.append(pts[i])
            continue
        u.normalize(); v.normalize()
        p0, p1 = p + u * rr, p + v * rr
        for j in range(segs + 1):            # a quadratic curve from p0 through the corner to p1
            t = j / segs
            q = p0 * (1 - t) ** 2 + p * 2 * t * (1 - t) + p1 * t * t
            out.append((q.x, q.y))
    return out


def _profile():
    F = FRIEZE_FACE
    pts = [(0.0, 0.0), (F + .1, 0.0), (F + .1, .08)]                                     # the plinth, rounded over
    for i in range(1, 6):
        t = math.radians(90 * i / 6)
        pts.append((F + .1 - .1 * (1 - math.cos(t)), .08 + .06 * math.sin(t)))
    pts.append((F, .70))
    for i in range(1, 9):                                                                 # a fat round moulding
        t = math.radians(-90 + 180 * i / 8)
        pts.append((F + .055 * (1 + math.cos(t)) * .9, .745 + .045 * math.sin(t)))
    pts.append((F + .02, .80))
    for i in range(1, 7):                                                                 # a cyma up to the ledge
        t = i / 6
        pts.append((F + .02 + .12 * t, .80 + .06 * (t - math.sin(2 * math.pi * t) / (2 * math.pi))))
    for i in range(1, 9):                                                                 # the ledge's cove, out under it
        t = math.radians(90 * i / 8)
        pts.append((F + .18 + (LEDGE_D - .13 - F - .18) * (1 - math.cos(t)), .86 + .02 * math.sin(t)))
    c_d, c_h, r = LEDGE_D - .13, FRIEZE_TOP - .12, .12                                   # a thick bullnose
    for i in range(1, 8):
        t = math.radians(-90 + 180 * i / 8)
        pts.append((c_d + r * math.cos(t), c_h + r * math.sin(t)))
    pts += [(LEDGE_D - .13, FRIEZE_TOP), (0.0, FRIEZE_TOP)]
    return _fillet(pts, .03, 2, skip=(0, len(pts) - 1))


WALLS = {
    # name: (s0, s1, map (s, d, h) -> world)
    "E": (Z0, Z1, lambda s, d, h: (10.0 - d, s, 24.0 + h)),
    "W": (Z0, Z1, lambda s, d, h: (-10.0 + d, s, 24.0 + h)),
    "S": (-10.0, 10.0, lambda s, d, h: (s, Z0 + d, 24.0 + h)),
    "N": (-10.0, 10.0, lambda s, d, h: (s, Z1 - d, 24.0 + h)),
}


def _bm_link(name, bm, mat, coll):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    me.materials.append(mat)
    coll.objects.link(ob)
    return ob


def prism(name, W, s0, s1, prof, mat, coll):
    """A profile (d, h) run along a wall from s0 to s1, both ends capped."""
    bm = bmesh.new()
    a = [bm.verts.new(W(s0, d, h)) for d, h in prof]
    b = [bm.verts.new(W(s1, d, h)) for d, h in prof]
    m = len(prof)
    for i in range(m):
        j = (i + 1) % m
        bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(a)
    bm.faces.new(list(reversed(b)))
    return _bm_link(name, bm, mat, coll)


def bump(name, W, s, h, r, out, mat, coll, stretch=1.0, segs=14, rings=5, tilt=0.0):
    """A half-ellipsoid on the face (a rosette, a drop): radius r along the wall, r * stretch up, `out` proud."""
    if FRIEZE_LOW[0]:
        segs, rings = max(6, segs * 2 // 3), max(2, rings - 2)
    bm = bmesh.new()
    top = bm.verts.new(W(s, FRIEZE_FACE + out, h))
    rows = []
    for k_ in range(rings):
        phi = math.radians(90 * k_ / rings)
        row = []
        for i in range(segs):
            th = 2 * math.pi * i / segs
            rr = r * math.cos(phi)
            x_, y_ = rr * math.cos(th), rr * stretch * math.sin(th)
            x_, y_ = x_ * math.cos(tilt) - y_ * math.sin(tilt), x_ * math.sin(tilt) + y_ * math.cos(tilt)
            row.append(bm.verts.new(W(s + x_, FRIEZE_FACE - .005 + out * math.sin(phi), h + y_)))
        rows.append(row)
    for p, q in zip(rows, rows[1:]):
        for i in range(segs):
            j = (i + 1) % segs
            bm.faces.new((p[i], p[j], q[j], q[i]))
    last = rows[-1]
    for i in range(segs):
        bm.faces.new((last[i], last[(i + 1) % segs], top))
    bm.faces.new(list(reversed(rows[0])))
    return _bm_link(name, bm, mat, coll)


def swag(name, W, sa, sb, h_top, sag, mat, coll, n=18, m=8, r0=.05, r1=.11):
    """A garland hung between two rosettes: a tube along a sagging curve, fat in the middle, half sunk in the face."""
    if FRIEZE_LOW[0]:
        n, m = max(8, n // 2), max(4, m - 3)
    bm = bmesh.new()
    rings = []
    for i in range(n + 1):
        u = i / n
        s = sa + (sb - sa) * u
        h = h_top - sag * math.sin(math.pi * u)
        dh = -sag * math.pi * math.cos(math.pi * u) / (sb - sa)        # the curve's slope
        ln = math.hypot(1.0, dh)
        ts, th_ = 1 / ln, dh / ln                                       # tangent in (s, h)
        ns, nh = -th_, ts                                               # in-face normal
        rad = r0 + r1 * math.sin(math.pi * u) ** .7
        ring = []
        for j in range(m + 1):                                          # half a tube: from the face, out, back
            a = math.pi * j / m
            ring.append(bm.verts.new(W(s + ns * rad * math.cos(a), FRIEZE_FACE - .005 + rad * 1.3 * math.sin(a),
                                       h + nh * rad * math.cos(a))))
        rings.append(ring)
    for p, q in zip(rings, rings[1:]):
        for j in range(m):
            bm.faces.new((p[j], p[j + 1], q[j + 1], q[j]))
    return _bm_link(name, bm, mat, coll)


def rib_stations(s0, s1, step_hint):
    n = max(1, int(round((s1 - s0) / step_hint)))
    step = (s1 - s0) / n
    return [s0 + step * i for i in range(n + 1)]


def make_frieze(coll, z0=Z0, z1=Z1, walls=("E", "W", "S", "N")):
    stone, gold = k.slot("stone"), k.slot("gold")
    S, Gd = [], []
    prof = _profile()
    astragal = [(FRIEZE_FACE - .01, .15)] + [(FRIEZE_FACE + .05 * math.sin(math.radians(a)), .19 - .04 * math.cos(math.radians(a)))
                                             for a in range(0, 181, 20)] + [(FRIEZE_FACE - .01, .23)]
    for wname in walls:
        s0, s1, W = WALLS[wname]
        if wname in ("E", "W"):
            s0, s1 = max(s0, z0), min(s1, z1)
            # a rosette under every rib of the vault (the same stations as make_vault)
            st = rib_stations(Z0, Z1, RIB_STEP)
            # and one half way between: A02d's swags are short, about the band's height
            st = [a for p_, q_ in zip(st, st[1:]) for a in (p_, (p_ + q_) / 2)] + [st[-1]]
            st = [s for s in st[1:-1] if s0 - 1e-6 <= s <= s1 + 1e-6]
        else:
            st = rib_stations(-9.8, 9.8, 1.3)[1:-1]
        S.append(prism("frieze " + wname, W, s0, s1, prof, stone, coll))
        Gd.append(prism("frieze astragal " + wname, W, s0, s1, astragal, gold, coll))
        for s in st:
            S.append(bump("frieze rosette", W, s, .64, .14, .13, stone, coll))
            S.append(bump("frieze rosette eye", W, s, .64, .08, .2, stone, coll, segs=12, rings=4))
            # the drop: three leaves, the middle one long, two at its sides fanned out
            S.append(bump("frieze leaf", W, s, .4, .055, .11, stone, coll, stretch=2.4, segs=10, rings=4))
            for side in (-1, 1):
                S.append(bump("frieze leaf", W, s + side * .075, .42, .042, .095, stone, coll, stretch=2.3, segs=10, rings=4,
                              tilt=side * .5))
            S.append(bump("frieze leaf tip", W, s, .29, .035, .085, stone, coll, segs=10, rings=3))
        for sa, sb in zip(st, st[1:]):
            # two ropes of cloth, the lower one hanging deeper (A02d), clear of the gold strip
            S.append(swag("frieze swag", W, sa + .12, sb - .12, .64, .2, stone, coll, r0=.035, r1=.065))
            S.append(swag("frieze swag fold", W, sa + .14, sb - .14, .6, .26, stone, coll, n=16, m=7, r0=.025, r1=.045))
    ob = G.join(S, "pg_g8_frieze_stone")
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(50))
    gd = G.join(Gd, "pg_g8_frieze_gold")
    bpy.context.view_layer.objects.active = gd
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))
    for o in (ob, gd):
        k.surface_uvs(o)
    return ob, gd


def stills_frieze(ver):
    col = fresh("G8 frieze still")
    objs = make_frieze(col, 70.0, 80.4, walls=("E",))
    report(objs)
    vault = make_vault(col, 70.0, 80.4, ends=False)
    k.preview_materials()
    clear_glass()
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g8_frieze_%s_face.png" % ver)
    for o in vault:
        o.hide_render = True
    G.shoot(sc, cam, (9.6, 74.0, 24.6), 4.4, (1000, 760), a, view=(-1.0, -.7, -.15))
    G.whiten(a)
    for o in vault:
        o.hide_render = False
    b = os.path.join(STILLS, "pg_g8_frieze_%s_below.png" % ver)
    G.shoot(sc, cam, (8.0, 75.2, 26.0), 9.0, (1000, 760), b, view=(-1.0, -.45, -.55))
    G.whiten(b)
    c = os.path.join(STILLS, "pg_g8_frieze_%s_end.png" % ver)
    G.shoot(sc, cam, (9.3, 70.0, 24.9), 2.4, (760, 760), c, view=(-.4, -1.0, .1))
    G.whiten(c)
    G.side_by_side([os.path.join(REF, "pg_g8_ref_A02d_eave_frieze.png"), a, b, c],
                   os.path.join(STILLS, "pg_g8_frieze_%s_cmp.png" % ver), h=700)



# ------------------------------------------------------------------ A02c: the tie beams under the vault
# A honey timber beam across the hall under every third rib, tucked under the frieze's ledge; its ends stand on short posts
# against the frieze's face with curved knee braces, iron L straps riveted over the corners (A02c).
BEAM_EVERY = 3               # ribs
BEAM_W, BEAM_H = .36, .45    # along the hall, tall
BEAM_Y0 = .55                # its underside over 24.0
POST_X0, POST_X1 = 9.36, 9.74   # the posts' faces (in front of the frieze's plinth, 9.75)
BRACE_R = .45


def brace(name, sx, zb, mat, coll, segs=10):
    """A knee brace in the beam's plane: the corner between post and beam filled, its free edge a quarter circle."""
    y_beam = 24.0 + BEAM_Y0
    xp = sx * POST_X0
    pts = [(xp, y_beam)]
    cx, cy = xp - sx * BRACE_R, y_beam - BRACE_R
    for i in range(segs + 1):
        a = math.radians(90 * i / segs)
        pts.append((cx + sx * BRACE_R * math.cos(a) + 0.0, cy + BRACE_R * math.sin(a)))
    # the arc runs from the post (a = 0: (xp, cy)) to the beam (a = 90: (cx, y_beam)); it bulges into the corner
    bm = bmesh.new()
    t = .2
    lay = bm.loops.layers.uv.verify()
    A = [bm.verts.new((x, zb - t / 2, y)) for x, y in pts]
    B = [bm.verts.new((x, zb + t / 2, y)) for x, y in pts]
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((A[i], A[j], B[j], B[i]))
    bm.faces.new(A)
    bm.faces.new(list(reversed(B)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    sharp = [e for e in bm.edges if e.is_manifold and e.calc_face_angle(0) > math.radians(50)]
    bmesh.ops.bevel(bm, geom=sharp, offset=.015, segments=1, profile=.5, affect='EDGES', clamp_overlap=True)
    return G._link(name, bm, mat, coll, Vector((1, 0, 1)))


def rivet(name, at, normal, r, mat, coll, height=.7, segs=8):
    """A light domed rivet head (8 sides, two rings: ~40 tris; G.dome's is ~250, too many for 450 of them up here)."""
    n = Vector(normal).normalized()
    t = n.cross(Vector((0, 0, 1)) if abs(n.z) < .9 else Vector((1, 0, 0))).normalized()
    b = n.cross(t)
    c = Vector(at)
    bm = bmesh.new()
    rows = []
    for phi in (0.0, math.radians(50)):
        rows.append([bm.verts.new(c + (t * math.cos(2 * math.pi * i / segs) + b * math.sin(2 * math.pi * i / segs)) * r * math.cos(phi)
                                  + n * r * height * math.sin(phi)) for i in range(segs)])
    tip = bm.verts.new(c + n * r * height)
    for i in range(segs):
        j = (i + 1) % segs
        bm.faces.new((rows[0][i], rows[0][j], rows[1][j], rows[1][i]))
        bm.faces.new((rows[1][i], rows[1][j], tip))
    bm.faces.new(list(reversed(rows[0])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return G._link(name, bm, mat, coll, n)


def beam_stations(z0=Z0, z1=Z1):
    st = rib_stations(Z0, Z1, RIB_STEP)
    return [s for i, s in enumerate(st) if 0 < i < len(st) - 1 and i % BEAM_EVERY == 0 and z0 <= s <= z1]


def make_beams(coll, stations):
    # the user (12-13): the straps grey, as A02c - pg-floor's "PG | steel" slot once it is in pg_kit, PG | iron till then
    wood, iron = k.slot("wood"), k.slot("steel" if "PG | steel" in k.SLOTS else "iron")
    P = []
    y0, y1 = 24.0 + BEAM_Y0, 24.0 + BEAM_Y0 + BEAM_H
    for zb in stations:
        P.append(G.box("tie beam", (2 * 9.8, BEAM_W, BEAM_H), (0, zb, (y0 + y1) / 2), .03, 3, wood, coll))
        for sx in (-1, 1):
            P.append(G.box("tie post", (POST_X1 - POST_X0, BEAM_W - .02, BEAM_Y0 + .05), (sx * (POST_X0 + POST_X1) / 2, zb, 24.0 + (BEAM_Y0 + .05) / 2),
                           .03, 3, wood, coll))
            P.append(brace("knee brace", sx, zb, wood, coll))
            # A02c's iron L strap on both faces of the corner: a plate along the beam's end and one down the post, the
            # corner where they meet clipped round, big domed rivets
            xc = sx * (POST_X0 + POST_X1) / 2
            for sz in (-1, 1):
                zf = zb + sz * (BEAM_W / 2 + .007)
                P.append(G.box("beam strap", (.5, .014, .26), (xc - sx * .14, zf, y1 - .15), .006, 1, iron, coll))
                P.append(G.box("post strap", (.24, .014, .62), (xc, zf, y1 - .33), .006, 1, iron, coll))
                for px, py in ((xc - sx * .3, y1 - .08), (xc - sx * .3, y1 - .21), (xc, y1 - .14),
                               (xc, y1 - .38), (xc, y1 - .56)):
                    P.append(rivet("strap rivet", (px, zf + sz * .007, py), (0, sz, 0), .042, iron, coll, height=.7))
            # and a cap plate over the beam's top at the post
            P.append(G.box("cap strap", (.24, BEAM_W + .03, .014), (xc, zb, y1 + .007), .006, 1, iron, coll))
            for dz in (-.1, .1):
                P.append(rivet("strap rivet", (xc, zb + dz, y1 + .014), (0, 0, 1), .042, iron, coll, height=.7))
    wood_parts = [o for o in P if o.data.materials[0] == wood]
    iron_parts = [o for o in P if o not in wood_parts]
    ob = G.join(wood_parts, "pg_g8_beams_wood")
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(35))
    ir = G.join(iron_parts, "pg_g8_beams_iron")
    k.surface_uvs(ir)
    return ob, ir


def stills_beams(ver):
    col = fresh("G8 beams still")
    zb = rib_stations(Z0, Z1, RIB_STEP)[27]
    objs = make_beams(col, [zb])
    report(objs)
    make_frieze(col, zb - 4, zb + 4, walls=("E", "W"))
    make_vault(col, zb - 4, zb + 4, ends=False)
    k.preview_materials()
    clear_glass()
    if "PG | steel" not in k.SLOTS:             # stills only, until pg-floor's grey slot exists: A02c's grey steel
        m = k.slot("iron")
        nt = m.node_tree
        p_ = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        for l in list(p_.inputs["Base Color"].links):
            nt.links.remove(l)
        p_.inputs["Base Color"].default_value = (.26, .25, .24, 1)
        p_.inputs["Metallic"].default_value = .8
    sc, cam = G.setup_scene()
    a = os.path.join(STILLS, "pg_g8_beams_%s_end.png" % ver)
    G.shoot(sc, cam, (8.6, zb, 24.6), 2.6, (1000, 760), a, view=(-.8, -1.0, -.25))
    G.whiten(a)
    b = os.path.join(STILLS, "pg_g8_beams_%s_hall.png" % ver)
    G.shoot(sc, cam, (0, zb, 27.0), 21.0, (1000, 760), b, view=(.15, -1.0, -.35))
    G.whiten(b)
    G.side_by_side([os.path.join(REF, "pg_g8_ref_A02c_beam_under_skylight.png"), a, b],
                   os.path.join(STILLS, "pg_g8_beams_%s_cmp.png" % ver), h=700)


def export_beams():
    """The tie beams to Models/G8/pg_g8_beams.fbx (section frame)."""
    col = fresh("G8 beams")
    objs = split_along(make_beams(col, beam_stations()))
    report(objs)
    return k.export(col.name, "pg_g8_beams", "G8")


PIECE = 20.0     # the user (12-13, "LOD 넣어"): each LOD group needs a piece that gets small on screen; the hall is 152 m


def split_along(objs, step=PIECE):
    """Each object cut into ~`step` m pieces along the hall by its faces' centres (no face is cut: the same triangles,
    places and slots), named "<object> z<start>". Returns the new objects."""
    out = []
    for ob in objs:
        me = ob.data
        bands = {}
        for p in me.polygons:
            ys = [me.vertices[v].co.y for v in p.vertices]
            # a face longer than a piece (the frieze's runs, the glazing bars, the curbs: a few triangles each) goes to
            # one "long" piece of its own, so it does not stretch a piece of ornaments over the hall
            b = -1 if max(ys) - min(ys) > step else int(max(0.0, p.center.y - Z0) // step)
            bands.setdefault(b, []).append(p.index)
        if len(bands) < 2:
            out.append(ob)
            continue
        for b, faces in sorted(bands.items()):
            bm = bmesh.new()
            bm.from_mesh(me)
            keep = set(faces)
            bm.faces.ensure_lookup_table()
            bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index not in keep], context="FACES")
            m2 = bpy.data.meshes.new("%s long" % ob.name if b < 0 else "%s z%03d" % (ob.name, int(Z0 + b * step)))
            bm.to_mesh(m2)
            bm.free()
            for m in me.materials:
                m2.materials.append(m)
            o2 = bpy.data.objects.new(m2.name, m2)
            o2.matrix_world = ob.matrix_world.copy()
            for c in ob.users_collection:
                c.objects.link(o2)
            out.append(o2)
        bpy.data.objects.remove(ob)
    return out


def export_frieze():
    """The frieze on all four walls to Models/G8/pg_g8_frieze.fbx (section frame); the user confirmed v5 (12-13)."""
    col = fresh("G8 frieze")
    FRIEZE_LOW[0] = True
    objs = split_along(make_frieze(col))
    report(objs)
    return k.export(col.name, "pg_g8_frieze", "G8")


def export_vault():
    """The whole hall's vault to Models/G8/pg_g8_vault.fbx (section frame); the user confirmed v6 (12-13)."""
    col = fresh("G8 vault")
    objs = split_along(make_vault(col))
    report(objs)
    return k.export(col.name, "pg_g8_vault", "G8")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    part = argv[0] if argv else "vault"
    ver = argv[1] if len(argv) > 1 else "v1"
    if part == "beams":
        if "export" in argv:
            export_beams()
        else:
            stills_beams(ver)
    if part == "frieze":
        if "export" in argv:
            export_frieze()
        else:
            stills_frieze(ver)
    if part == "vault":
        if "export" in argv:
            export_vault()
        else:
            stills_vault(ver)


main()
