"""Z3 6 the bridge to the upper palace (R1098, ct-upper, 2026-12-14): the porch under its eave, the gate tower, the
bridge's deck, parapets, arches and piers, the exit gate - sheet A09 (bridge span, pier, gate tower, porch, exit gate)
and concept A's bridge, built with ct-shell's wall module ct_walls (the same cream ashlar as the tower).

    blender -b --factory-startup --python ct_z3_bridge.py [-- stills]

The builder (RoyalClockTowerBuilder.Bridge), Blender frame (x, y = Unity z, z = Unity y):
  porch deck x -4.4 .. -2.4, y 56.5 .. 58, top 8 (0.5 thick); its walls x -4.6 .. -4.4 and -2.4 .. -2.2, z 7.5 .. 10;
  its eave two slabs from the walls' outer tops (z 10) to the ridge (x -3.4, z 11.8).
  gate tower: walls x -4.6 .. -4.4 and 4.0 .. 4.2 (z 7 .. 16.5), y 58 .. 61; the south wall y 58 .. 58.3 (x -2.4 .. 4 from
  8, over the porch from 10), the north wall over the arch y 60.7 .. 61 from 11.5 (the opening 8.4 x 3.5); its roof two
  slabs from the walls' tops (16.5) to the ridge (x -0.2, z 21).
  bridge deck x -4.4 .. 4.0, y 58 .. 74, top 8 (1 thick); rails x -4.6 .. -4.4 and 4.0 .. 4.2, y 61 .. 74, to 9.2.
  pictures: two piers (y 64, 70: x -3.9 .. 3.5, z -9 .. 7, 1.6 deep), the exit gate's posts and lintel at y 73.7.
Every collider face is kept: stones are added outward only (the tower's walls look 0.55 thick, the parapets 0.45),
nothing stands into the walk more than 0.06 except the exit gate's open leaves (0.10, pictures - RESULTS.md).
Collections "Z3 porch", "Z3 gate tower", "Z3 bridge", "Z3 bridge piers", "Z3 exit gate".
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k  # noqa: E402
import ct_walls as w  # noqa: E402
import ct_z3_common as z3  # noqa: E402
import bpy, bmesh  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

BY = z3.BridgeY                    # 8: the walks' top
PX0, PX1, PY0, PY1 = -4.4, -2.4, 56.5, 58.0          # the porch's walk
EAVE, RIDGE, RX = 10.0, 11.8, -3.4                    # the porch's eave
GY0, GY1, GTOP, GRIDGE, GRX = 58.0, 61.0, 16.5, 21.0, -.2
BX0, BX1, EXIT = -4.4, 4.0, 74.0                      # the bridge's walk
TX0, TX1 = -4.95, 4.55                                # the gate tower's outer faces (walls 0.55 thick, outward)
SX0, SX1 = -4.7, 4.3                                  # the bridge's side faces (spandrels, piers)
FOOT = -9.0                                           # the piers' foot (the builder's pier pictures)
CUT = FOOT + 2.0                                      # the cutwaters' top (their pyramid caps over it, A09: low)
# the arches: (south pier face, north pier face, springing) - the span's centre and radius follow
GATE_Y0, GATE_Y1 = 73.35, 74.4                        # the exit gate's depth
SPANS = [(61.0, 62.9, 5.05), (65.1, 68.9, 4.1), (71.1, 72.8, 5.15)]   # every crown at 6
PIERS = [(62.9, 65.1), (68.9, 71.1), (72.8, GATE_Y1)]    # the two piers (the builder's at 64 and 70, 2.2 thick) and the end
GATE_SPRING, GATE_R = 12.8, 4.4                      # the arch over x -4.6 .. 4.2 (the rails' outer faces)
GX0, GX1 = -4.6, 4.2
GATE_PIER = 2.6                                       # the gate's piers' width (A09: wide, outside the rails)


# ------------------------------------------------------------------ helpers

def _slab_bm(o, U, V, lu, lv, t, mat):
    """A board from origin o spanned by U * lu and V * lv (unit vectors), t thick down the normal."""
    o, U, V = Vector(o), Vector(U).normalized(), Vector(V).normalized()
    N = U.cross(V).normalized()
    if N.z < 0:
        N = -N
    bm = bmesh.new()
    pts = [o, o + U * lu, o + U * lu + V * lv, o + V * lv]
    lo = [bm.verts.new(p - N * t) for p in pts]
    hi = [bm.verts.new(p) for p in pts]
    bm.faces.new(hi)
    bm.faces.new(list(reversed(lo)))
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.material_index = mat
    return bm


def slab(m, o, U, V, lu, lv, t, mat, grain=None):
    w.add_bm(m, _slab_bm(o, U, V, lu, lv, t, mat), mat, grain=grain)


def ring(m, rng, cx, spring, r, ring_w, nv, y0, y1, a0=0.0, a1=math.pi, key=.04):
    """Voussoirs round an arch in a face frame (x along, z up, y depth: y0 the face, negative = proud)."""
    for i in range(nv):
        b0 = a0 + (a1 - a0) * i / nv + .008
        b1 = a0 + (a1 - a0) * (i + 1) / nv - .008
        pts = [(cx + r * math.cos(a), spring + r * math.sin(a)) for a in (b0, b1)]
        pts += [(cx + (r + ring_w) * math.cos(a), spring + (r + ring_w) * math.sin(a)) for a in (b1, b0)]
        am = (b0 + b1) * .5
        proud = key if i == nv // 2 else rng.uniform(0, .015)
        w.wedge(m, pts, y0 - proud, y1, rng=rng, bev=.06,
                axes=(Vector((-math.sin(am), 0, math.cos(am))), Vector((math.cos(am), 0, math.sin(am)))))


def arcade(m, x0, x1, z0, z1, d0, d1, op=.3, pillar=.22, spring_drop=.28):
    """A01/A09's pierced parapet panel: openings `op` wide with round heads between little pillars, x0 .. x1 in a face
    frame, from z0 to z1, d0 .. d1 deep - one welded piece (its stones drawn by the tile)."""
    L = x1 - x0
    n = max(1, int((L - pillar) / (op + pillar)))
    pil = (L - n * op) / (n + 1)
    r = op * .5
    sp = z1 - spring_drop                    # the openings' springing
    bm = bmesh.new()
    fronts = []
    x = x0
    for i in range(n + 1):
        fronts.append([(x, z0), (x + pil, z0), (x + pil, z1), (x, z1)])
        if i < n:
            a, b = x + pil, x + pil + op
            cx = (a + b) * .5
            arc = [(cx + r * math.cos(math.pi - math.pi * j / 8), sp + r * math.sin(math.pi - math.pi * j / 8))
                   for j in range(9)]
            for p, q in zip(arc, arc[1:]):
                fronts.append([p, q, (q[0], z1), (p[0], z1)])
        x += pil + op
    for poly in fronts:
        for d, rev in ((d0, False), (d1, True)):
            vs = [bm.verts.new((px, d, pz)) for px, pz in poly]
            bm.faces.new(list(reversed(vs)) if rev else vs)
    # the openings' inner faces and the panel's edges
    def strip(path):
        for p, q in zip(path, path[1:]):
            bm.faces.new([bm.verts.new((p[0], d0, p[1])), bm.verts.new((q[0], d0, q[1])),
                          bm.verts.new((q[0], d1, q[1])), bm.verts.new((p[0], d1, p[1]))])
    x = x0 + pil
    for i in range(n):
        a, b = x, x + op
        cx = (a + b) * .5
        arc = [(cx + r * math.cos(math.pi - math.pi * j / 8), sp + r * math.sin(math.pi - math.pi * j / 8))
               for j in range(9)]
        strip([(a, z0)] + arc + [(b, z0)])
        x += op + pil
    strip([(x0, z0), (x0, z1), (x1, z1), (x1, z0)])
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.material_index = w.STONE
    w.add_bm(m, bm, w.STONE)


def pyramid_rect(m, rng, x0, x1, y0, y1, z0, apex, sw=.6, exposure=.42):
    """A slated pyramid on a rectangle (the gate tower's roof: A09's pyramid on the builder's 9 x 3 m tower): four faces
    up to one apex over the centre, slate hip rolls, a gold collar and the finial."""
    cx, cy = (x0 + x1) * .5, (y0 + y1) * .5
    A = Vector((cx, cy, apex))
    corners = [Vector((x0, y0, z0)), Vector((x1, y0, z0)), Vector((x1, y1, z0)), Vector((x0, y1, z0))]
    for i in range(4):
        e0, e1 = corners[i], corners[(i + 1) % 4]
        U = (e1 - e0)
        hl = U.length * .5
        U.normalize()
        mid = (e0 + e1) * .5
        Vd = A - mid
        sl = Vd.length
        Vd.normalize()

        def bounds(v, hl=hl, sl=sl):
            h = max(0.0, hl * (1 - v / sl) - .14)          # the slates stop short of the hips' rolls
            return (hl - h, hl + h)
        w.slates(m, rng, e0, U, Vd, 2 * hl, sl - .3, w=sw, exposure=exposure, bounds=bounds)
    for c in corners:
        w.cylinder(m, c + Vector((0, 0, .1)), A - (A - c).normalized() * .35, .22, w.SLATE, seg=12)
    gb = bmesh.new()
    vs = [gb.verts.new(c + Vector((0, 0, -.02))) for c in corners]
    ap = gb.verts.new(A - Vector((0, 0, .05)))
    for i in range(4):
        gb.faces.new((vs[i], vs[(i + 1) % 4], ap))
    gb.faces.new(list(reversed(vs)))
    bmesh.ops.recalc_face_normals(gb, faces=gb.faces)
    w.add_bm(m, gb, w.INK)   # (12-19) the body under the slates: dark between them, not their light texture
    for (h0, h1, r) in ((-.9, -.35, .62), (-.35, -.1, .5), (-.1, .08, .36)):
        b, uvl = w._box_bm(cx - r, cx + r, cy - r, cy + r, apex + h0, apex + h1, w.GOLD)
        w._finish(b, .06, 2, None, 0, 0)
        w.metre_uvs(b, uvl, b.faces)
        m.add(b, uvl)
    w.finial(m, cx, cy, apex + .08, scale=1.35, plinth=False)


def paving(m, rng, x0, x1, y0, y1, row=.86, wmin=1.0, wmax=1.6):
    """Flags (A02 / A09's deck): rows across the walk, joints broken row to row, tops exactly the walk (8)."""
    n = max(1, int(round((y1 - y0) / row)))
    rh = (y1 - y0) / n
    prev = []
    for i in range(n):
        ya, yb = y0 + i * rh, y0 + (i + 1) * rh
        xs = w._fill(rng, x0, x1, wmin, wmax, prev)
        for a, b in zip(xs, xs[1:]):
            w.floor_stone(m, [(a + .025, ya + .025), (b - .025, ya + .025), (b - .025, yb - .025), (a + .025, yb - .025)],
                          BY, depth=.18, rng=rng, bev=.05)
        prev = xs
    # the bed under the flags' joints
    b, uvl = w._box_bm(x0, x1, y0, y1, BY - .3, BY - .14, w.STONE)
    w.metre_uvs(b, uvl, b.faces)
    m.add(b, uvl)


# ------------------------------------------------------------------ the gate tower

# the gate tower's storeys (A09): a plinth course over the bridge, the impost band at the arch's springing, the string
# course over the arch, a corbel table, the slotted parapet, the cap - the visual top over the builder's 16.5 (nobody
# reaches it: pictures over the roof's collider)
Z_PLINTH, Z_IMPOST, Z_SPRING = 8.7, (11.05, 11.5), 11.5
Z_STRING, Z_CORBEL, Z_PARAPET, Z_CAP = (16.35, 16.7), (16.7, 17.2), (17.2, 18.4), (18.4, 18.8)
ARCH_R, ARCH_RING = 4.2, .55


def tower_face(name, length, col, matrix, seed, holes=(), back=.3, arch=None, porch_hole=None):
    """One outer face of the gate tower (A09): the abutment's big stones down to the piers' foot, the plinth at the
    bridge and a proud base course, quoined corners, the impost band, the round arch (`arch`: 'open' - the north face,
    exactly the builder's 8.4 x 3.5 opening under it, its head open: nobody reaches 11.5 - or 'blind' - the south face's
    ring on the wall), a string course, the corbel table, the slotted parapet and the cap."""
    rng = random.Random(seed)
    m = w.Mesh()
    hs = [h(m, rng) if callable(h) else h for h in holes]
    cx = length * .5
    if arch:
        ring(m, rng, cx, Z_SPRING, ARCH_R, ARCH_RING, 15, -.14, back, key=.22)
        ro = ARCH_R + ARCH_RING
        if arch == "open":
            hs.append(w.Hole(lambda z: (cx - ARCH_R, cx + ARCH_R) if BY <= z <= Z_SPRING else
                             ((cx - math.sqrt(max(0.0, ro * ro - (z - Z_SPRING) ** 2)),
                               cx + math.sqrt(max(0.0, ro * ro - (z - Z_SPRING) ** 2))) if Z_SPRING < z < Z_SPRING + ro else None),
                             passage=(cx - ARCH_R, cx + ARCH_R, BY, Z_SPRING)))
            w._reveal(m, cx, BY, Z_SPRING, ARCH_R, -.02, back)
        else:
            hs.append(w.Hole(lambda z: (cx - math.sqrt(max(0.0, ro * ro - (z - Z_SPRING) ** 2)),
                                        cx - math.sqrt(max(0.0, ARCH_R ** 2 - (z - Z_SPRING) ** 2)) + .02)
                             if Z_SPRING < z < Z_SPRING + ARCH_R else None))
            hs.append(w.Hole(lambda z: (cx + math.sqrt(max(0.0, ARCH_R ** 2 - (z - Z_SPRING) ** 2)) - .02,
                                        cx + math.sqrt(max(0.0, ro * ro - (z - Z_SPRING) ** 2)))
                             if Z_SPRING < z < Z_SPRING + ARCH_R else None))
            hs.append(w.Hole(lambda z: (cx - math.sqrt(max(0.0, ro * ro - (z - Z_SPRING) ** 2)),
                                        cx + math.sqrt(max(0.0, ro * ro - (z - Z_SPRING) ** 2)))
                             if Z_SPRING + ARCH_R <= z < Z_SPRING + ro else None))
    if porch_hole:
        hs.append(porch_hole)
    w.ashlar(m, rng, 0.0, length, FOOT, 7.0, 1.0, 1.3, 2.2, front=-.02, holes=hs, back=back)
    w.plinth(m, rng, 0.0, length, 7.0, BY, proud=.15, holes=hs, foundation=None)
    # the base course over the bridge: big stones standing out, their top edge rounded (A09's foot)
    w.course_row(m, rng, -.12, length + .12, BY, Z_PLINTH, -.2, 1.0, 1.6, depth=.2 + back, bev=.12, holes=hs)
    ps = []
    for side, (a, b) in (("left", (0.0, .85)), ("right", (length - .85, length))):
        w.quoins(m, rng, a, b, Z_PLINTH, Z_STRING[0], course=.66, holes=hs, side=side, proud=.08)
        ps.append(w.rect_hole(a - (.3 if side == "right" else 0), b + (.3 if side == "left" else 0), Z_PLINTH - .01,
                              Z_STRING[0] + .01))
    w.ashlar(m, rng, 0.0, length, Z_PLINTH, Z_IMPOST[0], .66, .7, 1.2, holes=hs + ps, back=back, proud=.01)
    # the impost band (A09: it runs round the tower at the arch's springing, across the jambs)
    w.course_row(m, rng, -.16, length + .16, Z_IMPOST[0], Z_IMPOST[1], -.2, .8, 1.3, depth=.2 + back, bev=.08, holes=hs)
    w.ashlar(m, rng, 0.0, length, Z_IMPOST[1], Z_STRING[0], .66, .7, 1.2, holes=hs + ps, back=back, proud=.01)
    w.string_course(m, rng, -.18, length + .18, Z_STRING[0], Z_STRING[1], proud=.2, holes=())
    # the corbel table: small brackets under the parapet (A09), a course behind them
    w.course_row(m, rng, -.05, length + .05, Z_CORBEL[0], Z_CORBEL[1], -.02, 1.0, 1.6, depth=.02 + back, bev=.04)
    n = max(2, int(round(length / .8)))
    for i in range(n + 1):
        x = .2 + (length - .4) * i / n
        w.block(m, x - .14, x + .14, Z_CORBEL[0] + .12, Z_CORBEL[1], -.3, .05, rng=rng, bev=.05)
        w.block(m, x - .1, x + .1, Z_CORBEL[0], Z_CORBEL[0] + .14, -.18, .05, rng=rng, bev=.04)
    # the parapet: merlons and dark slots (A09's row of square openings), standing out over the corbels
    zp0, zp1 = Z_PARAPET
    w.course_row(m, rng, -.32, length + .32, zp0, zp0 + .22, -.32, .9, 1.4, depth=.32 + back, bev=.06)
    w.course_row(m, rng, -.32, length + .32, zp1 - .2, zp1, -.32, .9, 1.4, depth=.32 + back, bev=.06)
    nm = max(2, int(round((length + .64) / .95)))
    step = (length + .64) / nm
    for i in range(nm):
        x0 = -.32 + i * step
        w.block(m, x0 + .02, x0 + step * .5 - .02, zp0 + .22, zp1 - .2, -.3, back, rng=rng, bev=.05)
        w.quads(m, [[(x0 + step * .5, zp0 + .22), (x0 + step, zp0 + .22), (x0 + step, zp1 - .2),
                     (x0 + step * .5, zp1 - .2)]], .08, w.IRON)
    w.course_row(m, rng, -.45, length + .45, Z_CAP[0], Z_CAP[1], -.45, 1.1, 1.8, depth=.45 + back, bev=.1)
    # the wall's body (the arch's head left open)
    if arch == "open":
        w.core(m, 0.0, length, FOOT, BY, y=min(.16, back - .05))
        w.quads(m, [[(0, BY), (cx - ARCH_R, BY), (cx - ARCH_R, Z_CAP[0]), (0, Z_CAP[0])],
                    [(cx + ARCH_R, BY), (length, BY), (length, Z_CAP[0]), (cx + ARCH_R, Z_CAP[0])]],
                .16, w.STONE, uv_scale=w.TILE[w.STONE])
        back_fill(m, cx, ARCH_R, Z_SPRING, Z_CAP[0], .16)
    else:
        w.core(m, 0.0, length, FOOT, Z_CAP[0], y=min(.16, back - .05), holes=hs)
    return m.obj(name, col, matrix)


def gate_tower():
    col = w.collection("Z3 gate tower")
    objs = []
    L = TX1 - TX0
    # south: local x = X - TX0, viewer south; the porch's passage (x -4.4 .. -2.4, 8 .. 10), the blind arch, a window
    porch = w.rect_hole(PX0 - TX0, PX1 - TX0, BY, EAVE, passage=True)
    objs.append(tower_face("Z3 gate tower south face", L, col, w.frame((TX0, GY0), (TX1, GY0)), 31, arch="blind",
                           porch_hole=porch))
    # north: local x = TX1 - X (the opening x -4.4 .. 4.0 = local 0.55 .. 8.95), viewer north
    objs.append(tower_face("Z3 gate tower north face", L, col, w.frame((TX1, GY1), (TX0, GY1)), 32, arch="open"))
    # west / east: 3 m, their stones back to the collider's inner face (0.55)
    objs.append(tower_face("Z3 gate tower west face", GY1 - GY0, col, w.frame((TX0, GY1), (TX0, GY0)), 33,
                           back=BX0 - TX0))
    objs.append(tower_face("Z3 gate tower east face", GY1 - GY0, col, w.frame((TX1, GY0), (TX1, GY1)), 34,
                           back=TX1 - BX1))
    # inside: flat ashlar on the walls' inner faces (people pass beside them: 0.006 proud) up to the ceiling under the
    # roof, the north wall's inner face round the arch, the porch passage's lintel, a beamed ceiling
    rng = random.Random(35)
    m = w.Mesh()
    ZC = 16.2
    inner = [((BX0, GY0 + .3), (BX0, GY1), ()), ((BX1, GY1), (BX1, GY0 + .3), ()),
             ((BX1, GY0 + .3), (BX0, GY0 + .3), (w.rect_hole(BX1 - PX1, BX1 - PX0, BY, EAVE, True),))]
    for (p0, p1, holes) in inner:
        im = w.Mesh()
        Lf = (Vector(p1) - Vector(p0)).length
        w.ashlar(im, rng, 0.0, Lf, BY, ZC, .72, .8, 1.4, holes=holes, back=.15, proud=.004, bev=.04)
        w.core(im, 0.0, Lf, BY, ZC, y=.1, holes=holes)
        im.bm.transform(w.frame(p0, p1))
        m.add(im.bm, im.uv)
    # (12-20, the user's picture from inside the top: "여기 구조적으로 바닥이 보여") the attic over the ceiling, up to the
    # pyramid's foot (18.25), closed all round: the parapet's merlons and slots had no inner face, so a camera in there saw
    # the sky and the finials through them
    for (p0, p1) in (((BX0, GY0 + .3), (BX0, GY1 - .3)), ((BX0, GY1 - .3), (BX1, GY1 - .3)),
                     ((BX1, GY1 - .3), (BX1, GY0 + .3)), ((BX1, GY0 + .3), (BX0, GY0 + .3))):
        im = w.Mesh()
        Lf = (Vector(p1) - Vector(p0)).length
        w.ashlar(im, rng, 0.0, Lf, ZC, Z_CAP[0] - .1, .72, .8, 1.4, back=.15, proud=.004, bev=.04)
        w.core(im, 0.0, Lf, ZC, Z_CAP[0] - .1, y=.1)
        im.bm.transform(w.frame(p0, p1))
        m.add(im.bm, im.uv)
    im = w.Mesh()                     # the north wall from inside (viewer south): local x = X - BX0, its arch
    cxi = (TX1 + TX0) * .5 - BX0
    ring(im, rng, cxi, Z_SPRING, ARCH_R, ARCH_RING, 15, -.03, .2)
    w.ashlar(im, rng, 0.0, BX1 - BX0, Z_SPRING, ZC, .72, .8, 1.4, back=.15, proud=.004, bev=.04,
             holes=[w.arch_hole(cxi, ARCH_R, BY, Z_SPRING, ARCH_R + ARCH_RING)])
    back_fill(im, cxi, ARCH_R, Z_SPRING, ZC, .1)
    im.bm.transform(w.frame((BX0, GY1 - .3), (BX1, GY1 - .3)))     # viewer -y: inside the tower
    m.add(im.bm, im.uv)
    w.wood(m, PX0 - .12, PX1 + .12, EAVE, EAVE + .32, GY0 - .03, GY0 + .33, grain=0)
    rb = bmesh.new()
    for (a_, b_, c_, d_) in (((PX0, GY0, BY), (PX0, GY0 + .3, BY), (PX0, GY0 + .3, EAVE), (PX0, GY0, EAVE)),
                             ((PX1, GY0 + .3, BY), (PX1, GY0, BY), (PX1, GY0, EAVE), (PX1, GY0 + .3, EAVE))):
        rb.faces.new([rb.verts.new(p) for p in (a_, b_, c_, d_)])
    bmesh.ops.recalc_face_normals(rb, faces=rb.faces)
    w.add_bm(m, rb, w.STONE)
    for x in (-3.35, -1.25, .85, 2.95):
        w.wood(m, x - .16, x + .16, ZC, ZC + .42, GY0 + .3, GY1 - .3, grain=1)
        for y0, y1 in ((GY0 + .3, GY0 + .62), (GY1 - .62, GY1 - .3)):
            w.block(m, x - .2, x + .2, ZC - .35, ZC, y0, y1, rng=rng, bev=.05, back=False)
    for i in range(6):
        ya = GY0 + .3 + (GY1 - GY0 - .6) * i / 6
        yb = GY0 + .3 + (GY1 - GY0 - .6) * (i + 1) / 6
        w.wood(m, BX0, BX1, ZC + .42, ZC + .5, ya + .01, yb - .01, grain=0)
    objs.append(m.obj("Z3 gate tower inside", col))
    # the corners' gold finials on the cap, the roof (A09: a slated pyramid, a gold collar, the tall finial)
    m = w.Mesh()
    for x, y in ((TX0 - .1, GY0 - .1), (TX1 + .1, GY0 - .1), (TX0 - .1, GY1 + .1), (TX1 + .1, GY1 + .1)):
        w.finial(m, x + (.3 if x < 0 else -.3), y + (.3 if y < 59.5 else -.3), Z_CAP[1], scale=.75)
    pyramid_rect(m, random.Random(36), TX0 + .3, TX1 - .3, GY0 + .3, GY1 - .3, Z_CAP[0] - .15, 23.4)
    objs.append(m.obj("Z3 gate tower roof", col))
    return objs


# ------------------------------------------------------------------ the porch

def porch():
    """A09's porch: low stone walls, honey-wood posts, sills and wall plates (boarded between: the builder's walls are
    2 m high), a gable truss with king post and curved braces at the front, a slated roof on the builder's eave, a gold
    ridge with finials; the deck carried on stepped corbels out of the gate tower's south face."""
    col = w.collection("Z3 porch")
    rng = random.Random(41)
    m = w.Mesh()
    WX = ((-4.8, PX0), (PX1, -2.0))                     # the low walls (outward of the builder's walls)
    # the deck's body and its corbels
    w.block(m, -4.8, -2.0, 7.0, 7.82, PY0, PY1 + .2, rng=rng, bev=.06, back=False)
    for (z0, z1, y0) in ((6.4, 7.0, 56.8), (5.8, 6.4, 57.2), (5.2, 5.8, 57.6)):
        for a, b in ((-4.8, -3.45), (-3.35, -2.0)):
            w.block(m, a, b, z0 + .02, z1 - .02, y0, PY1 + .2, rng=rng, bev=.08, back=False)
    paving(m, rng, PX0, PX1, PY0, PY1, row=.75, wmin=.9, wmax=1.2)
    # the low stone walls: three courses and a coping (both faces dressed)
    for a, b in WX:
        for i, (z0, z1) in enumerate(((7.5, 8.0), (8.0, 8.45), (8.45, 8.9))):
            ys = w._fill(rng, PY0, PY1, .6, .9) if i % 2 else [PY0, PY0 + .7, PY1]
            for p, q in zip(ys, ys[1:]):
                w.block(m, a + .01, b - .01, z0 + .02, z1 - .02, p + .02, q - .02, rng=rng, bev=.06, back=False)
        w.block(m, a - .05, b + .05, 8.9, 9.02, PY0 - .05, PY1, rng=rng, bev=.04, back=False)
    # timber: posts at the walls' ends, sills, wall plates, boards between
    for a, b in WX:
        xc = (a + b) * .5
        for y0, y1 in ((PY0, PY0 + .34), (PY1 - .3, PY1)):
            w.wood(m, xc - .18, xc + .18, 9.02, EAVE, y0, y1, grain=2)
        w.wood(m, xc - .17, xc + .17, 9.02, 9.16, PY0, PY1, grain=1)
        w.wood(m, xc - .2, xc + .2, EAVE - .2, EAVE + .05, PY0 - .04, PY1, grain=1)
        n = 4
        for i in range(n):
            y0 = PY0 + .34 + (PY1 - .3 - PY0 - .34) * i / n
            y1 = PY0 + .34 + (PY1 - .3 - PY0 - .34) * (i + 1) / n
            w.wood(m, xc - .06, xc + .06, 9.16, EAVE - .2, y0 + .01, y1 - .01, grain=2)
        for y in (PY0 + .17, PY1 - .15):
            for s in (-1, 1):
                w.stud(m, (xc + s * .18, y, 9.6), (s, 0, 0), .07, .05)
    # the front gable (local x = X + 4.85 along the south face, viewer south): tie beam, king post, struts, braces
    fm = w.Mesh()
    L0 = -4.85
    rx = RX - L0
    w.wood(fm, .0, 2.9, EAVE + .02, EAVE + .3, -.08, .2, grain=0)
    w.wood(fm, rx - .12, rx + .12, EAVE + .3, RIDGE - .15, -.06, .18, grain=2)
    for s in (-1, 1):
        x_foot = rx + s * .95
        pts = [(x_foot, EAVE + .3), (rx + s * .12, RIDGE - .75)]
        w._frame_sweep(fm, pts, [(-.08, -.04), (.08, -.04), (.08, .16), (-.08, .16)], w.WOOD)
    for xc in (.4, 2.5):                       # curved braces from the posts up to the tie beam
        sgn = 1 if xc < 1 else -1
        path = [(xc + sgn * (.0 + .6 * (1 - math.cos(math.pi * .5 * t / 6))), EAVE - .55 + .55 * math.sin(math.pi * .5 * t / 6))
                for t in range(7)]
        w._frame_sweep(fm, path, [(-.08, -.04), (.08, -.04), (.08, .16), (-.08, .16)], w.WOOD)
    for x, z in ((rx, EAVE + .16), (rx, RIDGE - .5), (.4, EAVE + .16), (2.5, EAVE + .16)):
        w.stud(fm, (x, -.1, z), (0, -1, 0), .1, .07)
    fm.bm.transform(w.frame((L0, PY0 + .05), (L0 + 3.0, PY0 + .05)))
    m.add(fm.bm, fm.uv)
    # the roof: boards on the builder's slabs, slates over them, barge boards, the gold ridge
    over = .3
    for sx in (-1, 1):
        x_eave = (-4.6 if sx < 0 else -2.2)
        Vd = Vector((RX - x_eave, 0, RIDGE - EAVE)).normalized()
        o = Vector((x_eave, PY0 - over, EAVE)) - Vd * .3
        lv = (Vector((RX, 0, RIDGE)) - Vector((x_eave, 0, EAVE))).length + .3
        slab(m, o, (0, 1, 0), Vd, PY1 - PY0 + over, lv - .02, .1, w.WOOD, grain=1)
        w.slates(m, rng, o, (0, 1, 0), Vd, PY1 - PY0 + over, lv - .06, w=.46, exposure=.32, thick=.06)
        # barge board along the front rake
        nrm = Vector((-Vd.z, 0, Vd.x)) if sx < 0 else Vector((Vd.z, 0, -Vd.x))
        if nrm.z > 0:
            nrm = -nrm
        slab(m, o + Vector((0, -.03, 0)) + nrm * .02, Vd, nrm, lv, .2, .08, w.WOOD, grain=0)
    # the gold ridge (A09): a rounded bar, a big finial at each end, two gold balls between
    b, uvl = w._box_bm(RX - .15, RX + .15, PY0 - over - .05, PY1, RIDGE - .02, RIDGE + .2, w.GOLD)
    w._finish(b, .07, 3, None, 0, 0)
    w.metre_uvs(b, uvl, b.faces, grain=1)
    m.add(b, uvl)
    for y, sc in ((PY0 - over + .12, .42), (PY1 - .15, .42)):
        w.finial(m, RX, y, RIDGE + .2, scale=sc, plinth=False)
    for y in (PY0 + .25, PY0 + .85):
        bb = k.lathe([(.0, 0), (.09, .0), (.06, .04), (.14, .12), (.15, .2), (.12, .29), (.0, .33)], segments=16, mat=0)
        w.add_bm(m, bb, w.GOLD, Matrix.Translation((RX, y, RIDGE + .2)), smooth=True)
    return [m.obj("Z3 porch", col)]


# ------------------------------------------------------------------ the bridge

def side_face(name, col, sign, seed):
    """A bridge side: the spandrels over the arches (voussoir rings), the deck's string course under the parapet."""
    rng = random.Random(seed)
    m = w.Mesh()
    L = EXIT - GY1
    if sign < 0:            # west: local x = 74 - Y, viewer west
        loc = lambda Y: EXIT - Y
        fr = w.frame((SX0, EXIT), (SX0, GY1))
    else:                   # east: local x = Y - 61, viewer east
        loc = lambda Y: Y - GY1
        fr = w.frame((SX1, GY1), (SX1, EXIT))
    hs = []
    for (y0, y1, sp) in SPANS:
        cx, r = loc((y0 + y1) * .5), (y1 - y0) * .5
        rw = .5 if r < 1.5 else .62
        ring(m, rng, cx, sp, r, rw, 9 if r < 1.5 else 13, -.04, .35)
        hs.append(w.arch_hole(cx, r, -50, sp, r + rw))
        # the impost blocks at the springing (A09's arches spring from a projecting course)
    zt = 7.55
    w.ashlar(m, rng, 0.0, L, 3.8, zt, .72, .8, 1.5, holes=hs, back=.4, proud=.01)
    # the piers' sides above their cutwaters
    for (y0, y1) in PIERS:
        a, b = sorted((loc(y0), loc(y1)))
        top = min(sp for (y0_, y1_, sp) in SPANS if abs(y0_ - y1) < .01 or abs(y1_ - y0) < .01) - .05
        w.ashlar(m, rng, a, b, CUT, top - 1.15, .72, .7, 1.2, back=.4, proud=.01)
        # the capital (A09): a course standing a little out, a big chamfered block over it standing further
        w.course_row(m, rng, a - .1, b + .1, top - 1.15, top - .7, -.12, .8, 1.3, depth=.52, bev=.08)
        w.course_row(m, rng, a - .3, b + .3, top - .7, top, -.32, .9, 1.4, depth=.72, bev=.18)
    w.course_row(m, rng, -.1, L + .1, zt, BY, -.25, 1.4, 2.4, depth=.25 + .45, bev=.1)
    w.core(m, 0.0, L, 3.8, zt, y=.2, holes=hs)
    return m.obj(name, col, fr)


def vaults(m):
    """The arches' soffits: barrel vaults across the bridge (stone)."""
    for (y0, y1, sp) in SPANS:
        cy, r = (y0 + y1) * .5, (y1 - y0) * .5
        bm = bmesh.new()
        n = 18
        rows = []
        for i in range(n + 1):
            t = math.pi * i / n
            rows.append([bm.verts.new((x, cy + r * math.cos(t), sp + r * math.sin(t))) for x in (SX0 + .02, SX1 - .02)])
        for i in range(n):
            bm.faces.new((rows[i][0], rows[i][1], rows[i + 1][1], rows[i + 1][0]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        for f in bm.faces:            # facing down into the arch
            c = f.calc_center_median()
            if f.normal.dot(Vector((c.x, cy, sp)) - c) < 0:
                f.normal_flip()
        w.add_bm(m, bm, w.STONE)


def pier(m, rng, y0, y1, spring_s, spring_n, sx0=SX0, sx1=SX1):
    """A09's pier: a shaft of big stones on all four sides from the foot, a pointed cutwater (a stone prism with a
    pyramid cap) on each side face, an impost course where the arches spring."""
    for (yf, sp, sgn) in ((y0, spring_s, -1), (y1, spring_n, 1)):
        if sp is None:
            continue
        if sgn < 0:
            fr = w.frame((sx0, yf), (sx1, yf))
        else:
            fr = w.frame((sx1, yf), (sx0, yf))
        fm = w.Mesh()
        Lf = sx1 - sx0
        w.ashlar(fm, rng, 0.0, Lf, FOOT, sp - .45, .9, 1.1, 1.9, front=-.01, back=.5)
        w.course_row(fm, rng, -.1, Lf + .1, sp - .45, sp, -.14, 1.2, 2.0, depth=.6, bev=.08)
        w.core(fm, 0.0, Lf, FOOT, sp, y=.2)
        fm.bm.transform(fr)
        m.add(fm.bm, fm.uv)
    if sx0 < SX0 - .01:
        for fr, Lf in ((w.frame((sx0, y1), (sx0, y0)), y1 - y0), (w.frame((sx1, y0), (sx1, y1)), y1 - y0)):
            fm = w.Mesh()
            w.ashlar(fm, rng, 0.0, Lf, CUT, BY, .9, .8, 1.3, front=-.01, back=.5)
            w.course_row(fm, rng, -.15, Lf + .15, BY - .45, BY, -.2, .9, 1.4, depth=.7, bev=.08)
            fm.bm.transform(fr)
            m.add(fm.bm, fm.uv)
        for a_, b_ in ((sx0, SX0), (SX1, sx1)):
            fm = w.Mesh()
            w.ashlar(fm, rng, 0.0, b_ - a_, spring_s, BY, .9, .8, 1.3, front=-.01, back=.5)
            fm.bm.transform(w.frame((a_, y0), (b_, y0)))
            m.add(fm.bm, fm.uv)
    yc = (y0 + y1) * .5
    # the stepped base round the foot (A09): a wide course of big stones, a chamfered course over it
    for (za, zb, out, bev) in ((FOOT, FOOT + 1.1, .45, .1), (FOOT + 1.1, FOOT + 2.0, .25, .22)):
        xs = w._fill(rng, sx0 - out, sx1 + out, 1.4, 2.2)
        for p_, q_ in zip(xs, xs[1:]):
            w.block(m, p_ + .02, q_ - .02, za + .02, zb - .02, y0 - out, y1 + out, rng=rng, bev=bev, back=False)
    for sx, xf in ((-1, sx0), (1, sx1)):
        nose = xf + sx * 1.0
        for i in range(2):
            za, zb = FOOT + i * 1.0 + .02, FOOT + (i + 1) * 1.0 - .02
            for half in (0, 1):
                cut = .5 if i % 2 == 0 else .35
                # two back stones a course and the nose stone, joints alternating course to course
                if half == 0:
                    outline = [(xf, y0), (xf + sx * cut, y0 + (yc - y0) * cut), (xf + sx * cut, yc), (xf, yc)]
                else:
                    outline = [(xf, yc), (xf + sx * cut, yc), (xf + sx * cut, y1 - (y1 - yc) * cut), (xf, y1)]
                _prism(m, outline, za, zb, rng)
            # the nose stone
            _prism(m, [(xf + sx * cut, y0 + (yc - y0) * cut), (nose, yc), (xf + sx * cut, y1 - (y1 - yc) * cut)],
                   za, zb, rng)
        # the pyramid cap from the nose up to the side face
        bm = bmesh.new()
        A, B, C = Vector((xf, y0 - .05, CUT)), Vector((nose + sx * .08, yc, CUT)), Vector((xf, y1 + .05, CUT))
        T = Vector((xf, yc, CUT + 1.4))
        vs = [bm.verts.new(p) for p in (A, B, C, T)]
        bm.faces.new((vs[0], vs[1], vs[3]))
        bm.faces.new((vs[1], vs[2], vs[3]))
        bm.faces.new((vs[0], vs[2], vs[1]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bmesh.ops.bevel(bm, geom=[e for e in bm.edges], offset=.04, segments=1, affect="EDGES", clamp_overlap=True)
        w.add_bm(m, bm, w.STONE)
        # a course under the cap
        _prism(m, [(xf, y0 - .1), (nose + sx * .15, yc), (xf, y1 + .1)], CUT - .45, CUT, rng)


def _prism(m, outline, z0, z1, rng):
    """A stone course piece: the (x, y) outline from z0 to z1, rounded, one drawn stone on its outer faces."""
    n = len(outline)
    area = sum(outline[i][0] * outline[(i + 1) % n][1] - outline[(i + 1) % n][0] * outline[i][1] for i in range(n))
    pts = outline if area > 0 else list(reversed(outline))
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    lo = [bm.verts.new((x, y, z0)) for x, y in pts]
    hi = [bm.verts.new((x, y, z1)) for x, y in pts]
    bm.faces.new(hi)
    bm.faces.new(list(reversed(lo)))
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    for f in bm.faces:
        f.material_index = w.STONE
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    short = min((Vector(pts[i]) - Vector(pts[(i + 1) % n])).length for i in range(n))
    w._finish(bm, min(.08, short * .3, (z1 - z0) * .3), 2, rng, .05, .003, None)
    w.metre_uvs(bm, uvl, bm.faces)
    m.add(bm, uvl)


def parapet(m, rng, sign):
    """A09's parapet over the deck's string course: a base course, a pierced arcade, a coping, posts with caps and gold
    finials over the piers and between - its inner face the builder's rail face (x -4.4 / 4.0)."""
    if sign < 0:
        loc = lambda Y: GATE_Y0 - Y
        fr = w.frame((BX0 - .45, GATE_Y0), (BX0 - .45, GY1))
    else:
        loc = lambda Y: Y - GY1
        fr = w.frame((BX1 + .45, GY1), (BX1 + .45, GATE_Y0))
    pm = w.Mesh()
    posts = [(61.0, 61.75), (63.5, 64.5), (66.5, 67.5), (69.5, 70.5)]
    panels = [(61.75, 63.5), (64.5, 66.5), (67.5, 69.5), (70.5, GATE_Y0)]
    D = .45
    for (ya, yb) in posts:
        a, b = sorted((loc(ya), loc(yb)))
        w.block(pm, a + .02, b - .02, BY, 8.35, -.16, D + .05, rng=rng, bev=.07, back=False)
        w.block(pm, a + .06, b - .06, 8.35, 9.4, -.1, D + .05, rng=rng, bev=.07, back=False)
        w.block(pm, a - .06, b + .06, 9.4, 9.66, -.18, D + .06, rng=rng, bev=.07, back=False)
        w.finial(pm, (a + b) * .5, D * .5 - .06, 9.66, scale=.5)
    for (ya, yb) in panels:
        a, b = sorted((loc(ya), loc(yb)))
        xs = w._fill(rng, a, b, .7, 1.1)
        for p, q in zip(xs, xs[1:]):
            w.block(pm, p + .02, q - .02, BY + .01, 8.25, -.04, D, rng=rng, bev=.05, back=False)
        arcade(pm, a, b, 8.25, 8.9, .02, D - .02)
        xs = w._fill(rng, a - .02, b + .02, .8, 1.3)
        for p, q in zip(xs, xs[1:]):
            w.block(pm, p + .02, q - .02, 8.9, 9.2, -.07, D + .04, rng=rng, bev=.06, back=False)
    pm.bm.transform(fr)
    m.add(pm.bm, pm.uv)


def bridge():
    col = w.collection("Z3 bridge")
    pcol = w.collection("Z3 bridge piers")
    objs = []
    rng = random.Random(51)
    m = w.Mesh()
    paving(m, rng, BX0, BX1, GY0, EXIT)
    objs.append(m.obj("Z3 bridge deck", col))
    m = w.Mesh()
    parapet(m, random.Random(52), -1)
    parapet(m, random.Random(53), 1)
    objs.append(m.obj("Z3 bridge parapets", col))
    objs.append(side_face("Z3 bridge west side", col, -1, 54))
    objs.append(side_face("Z3 bridge east side", col, 1, 55))
    m = w.Mesh()
    vaults(m)
    objs.append(m.obj("Z3 bridge vaults", col))
    piers = []
    for i, (y0, y1) in enumerate(PIERS):
        m = w.Mesh()
        s_sp = SPANS[i][2]
        n_sp = SPANS[i + 1][2] if i + 1 < len(SPANS) else None
        if i < 2:
            pier(m, random.Random(60 + i), y0, y1, s_sp, n_sp)
        else:            # the end abutment: as wide as the exit gate it carries
            pier(m, random.Random(60 + i), y0, y1, s_sp, n_sp, GX0 - GATE_PIER, GX1 + GATE_PIER)
        piers.append(m.obj("Z3 bridge pier %d" % (i + 1) if i < 2 else "Z3 bridge end abutment", pcol))
    return objs, piers


# ------------------------------------------------------------------ the exit gate

def back_fill(m, cx, r, spring, ztop, y):
    """The wall's body behind a spandrel's stones (frame: x along, z up, facing -y at y): from the arch's extrados up
    to ztop, so no light shows through the joints."""
    polys = []
    arc = [(cx + r * math.cos(math.pi - math.pi * j / 16), spring + r * math.sin(math.pi - math.pi * j / 16))
           for j in range(17)]
    for p, q in zip(arc, arc[1:]):
        polys.append([p, q, (q[0], ztop), (p[0], ztop)])
    w.quads(m, polys, y, w.STONE, uv_scale=w.TILE[w.STONE])


def exit_gate():
    """A09's exit gate over the bridge's end: two wide piers outside the rails (a stepped chamfered plinth, plain
    courses, a corbelled cap of two courses and a gold onion finial), a round arch over the whole walk (voussoirs, a big
    keystone standing out), a row of corbels under the cornice, an attic course with two dark slots, the raised middle
    block and its tall finial; the two honey-wood leaves (round-topped at their free edges, two gold strap hinges with
    studs) open back flat against the parapets."""
    col = w.collection("Z3 exit gate")
    rng = random.Random(71)
    m = w.Mesh()
    cx = (BX0 + BX1) * .5
    Y0, Y1 = GATE_Y0, GATE_Y1
    Z_COR, Z_CORN, Z_ATT, Z_MID = 18.2, (18.6, 19.0), (19.0, 19.65), (19.65, 20.45)
    for x0, x1 in ((GX0 - GATE_PIER, GX0), (GX1, GX1 + GATE_PIER)):
        # the plinth: two chamfered steps (A09)
        for (za, zb, out, bev) in ((BY, BY + .6, .3, .16), (BY + .6, BY + 1.1, .15, .14)):
            a_, b_ = x0 - out, x1 + out
            a_, b_ = (max(a_, GX1 - .02), b_) if x0 >= GX1 else (a_, min(b_, GX0 + .02))   # never into the walk
            w.block(m, a_ + .02, b_ - .02, za + .02, zb - .02, Y0 - out, Y1 + out * .3, rng=rng, bev=bev, back=False)
        # the shaft: courses of two or three stones, joints alternating, standing a little proud by turns
        nc = int(round((Z_COR - BY - 1.1) / .72))
        ch = (Z_COR - BY - 1.1) / nc
        prev = []
        for i in range(nc):
            za = BY + 1.1 + i * ch
            xs = w._fill(rng, x0, x1, .8, 1.4, prev)
            for p_, q_ in zip(xs, xs[1:]):
                w.block(m, p_ + .022, q_ - .022, za + .022, za + ch - .022, Y0 - .03 - rng.uniform(0, .03), Y1,
                        rng=rng, bev=.07, back=False)
            prev = xs
        # the corbelled cap: a band standing out, the cap stone over it, the onion finial
        w.block(m, x0 - .15, x1 + .15, Z_COR, Z_CORN[1], Y0 - .18, Y1 + .1, rng=rng, bev=.1, back=False)
        w.block(m, x0 - .32, x1 + .32, Z_CORN[1], Z_ATT[1], Y0 - .32, Y1 + .18, rng=rng, bev=.14, back=False)
        w.block(m, x0 - .12, x1 + .12, Z_ATT[1], Z_ATT[1] + .3, Y0 - .1, Y1 + .02, rng=rng, bev=.1, back=False)
        on = k.lathe([(0, 0), (.42, 0), (.46, .06), (.36, .14), (.3, .2), (.52, .38), (.6, .58), (.55, .78), (.4, .94),
                      (.2, 1.04), (.12, 1.1), (.16, 1.18), (.1, 1.28), (.12, 1.36), (0, 1.46)], segments=24, mat=0)
        w.add_bm(m, on, w.GOLD, Matrix.Translation(((x0 + x1) * .5, (Y0 + Y1) * .5, Z_ATT[1] + .3)), smooth=True)
    # the arch and the wall over it
    ring(m, rng, cx, GATE_SPRING, GATE_R, .8, 13, Y0 - .06, Y1, key=.3)
    hole = w.arch_hole(cx, GATE_R, BY, GATE_SPRING, GATE_R + .8)
    w.ashlar(m, rng, GX0, GX1, GATE_SPRING, Z_COR, .72, .8, 1.4, front=Y0, holes=[hole], back=Y1 - Y0)
    w._reveal(m, cx, BY, GATE_SPRING, GATE_R, Y0, Y1)
    back_fill(m, cx, GATE_R, GATE_SPRING, Z_COR, Y0 + .2)
    # the corbels under the cornice, the cornice, the attic with its two slots, the raised middle
    n = 7
    for i in range(n):
        x = GX0 + .5 + (GX1 - GX0 - 1.0) * i / (n - 1)
        w.block(m, x - .2, x + .2, Z_COR + .1, Z_CORN[0], Y0 - .28, Y0 + .3, rng=rng, bev=.06, back=False)
        w.block(m, x - .14, x + .14, Z_COR - .12, Z_COR + .12, Y0 - .16, Y0 + .3, rng=rng, bev=.05, back=False)
    w.course_row(m, rng, GX0, GX1, Z_COR, Z_CORN[0], Y0 - .02, 1.1, 1.7, depth=Y1 - Y0, bev=.05)
    w.course_row(m, rng, GX0 - .1, GX1 + .1, Z_CORN[0], Z_CORN[1], Y0 - .36, 1.2, 1.9, depth=Y1 - Y0 + .5, bev=.1)
    xs = [GX0, cx - 1.6, cx - 1.05, cx - .3, cx + .3, cx + 1.05, cx + 1.6, GX1]
    for i, (p_, q_) in enumerate(zip(xs, xs[1:])):
        if i in (1, 5):              # the slots either side of the middle (A09)
            w.block(m, p_, q_, Z_ATT[0], Z_ATT[0] + .12, Y0 - .05, Y1, rng=rng, bev=.03, back=False)
            w.quads(m, [[(p_, Z_ATT[0] + .12), (q_, Z_ATT[0] + .12), (q_, Z_ATT[1]), (p_, Z_ATT[1])]], Y0 + .25, w.IRON)
            continue
        w.block(m, p_ + .02, q_ - .02, Z_ATT[0] + .02, Z_ATT[1] - .02, Y0 - .1, Y1, rng=rng, bev=.07, back=False)
    w.block(m, cx - 1.75, cx + 1.75, Z_ATT[1], Z_ATT[1] + .18, Y0 - .2, Y1 + .05, rng=rng, bev=.06, back=False)
    for p_, q_ in ((cx - 1.6, cx - .5), (cx - .5, cx + .5), (cx + .5, cx + 1.6)):
        w.block(m, p_ + .02, q_ - .02, Z_MID[0] + .18, Z_MID[1], Y0 - .14, Y1, rng=rng, bev=.16, back=False)
    on = k.lathe([(0, 0), (.5, 0), (.55, .08), (.42, .18), (.36, .26), (.62, .48), (.72, .74), (.66, .98), (.48, 1.18),
                  (.24, 1.3), (.15, 1.38), (.2, 1.48), (.13, 1.6), (.16, 1.7), (.08, 1.9), (0, 2.1)], segments=28, mat=0)
    w.add_bm(m, on, w.GOLD, Matrix.Translation((cx, (Y0 + Y1) * .5, Z_MID[1])), smooth=True)
    # the leaves: open back flat against the parapets' inner faces (pictures, 0.10 into the walk), round-topped at the
    # free edge as A09, two gold strap hinges, studs, a ring pull
    H, RC = 4.7, 1.5
    for sx, xh in ((-1, BX0), (1, BX1)):
        t0, t1 = (xh, xh + .07) if sx < 0 else (xh - .07, xh)
        ya, yb = Y0 - GATE_R, Y0 - .02                     # ya: the free edge, yb: the hinge
        L = yb - ya
        nb = 11

        def top(d):                                       # the leaf's top at d from the hinge
            if d < L - RC:
                return BY + H
            return BY + H - RC + math.sqrt(max(0.0, RC * RC - (d - (L - RC)) ** 2))
        pm = w.Mesh()                                     # built in (y, z) with x as depth, then swapped
        for i in range(nb):
            q = yb - L * i / nb - .012
            p = yb - L * (i + 1) / nb + .012
            out_ = [(p, BY + .06), (q, BY + .06)]
            for d in [L * (i + f) / nb for f in (0, .25, .5, .75, 1)]:
                yy = min(max(yb - d, p), q)
                out_.insert(2, (yy, top(yb - yy) if yb - yy > 0 else top(0)))
            out_ = [out_[0], out_[1]] + sorted(out_[2:], key=lambda t: -t[0])
            w.wedge(pm, out_, t0, t1, mat=w.WOOD, bev=.02, back=False)
        pm.bm.transform(Matrix(((0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1))))
        bmesh.ops.reverse_faces(pm.bm, faces=pm.bm.faces[:])
        w.metre_uvs(pm.bm, pm.uv, pm.bm.faces, grain=2)           # the grain up the boards
        m.add(pm.bm, pm.uv)
        face = t1 if sx < 0 else t0
        out = 1 if sx < 0 else -1
        lo, hi = (face, face + out * .025)
        for z in (BY + 1.0, BY + H - 1.1):
            w.block(m, min(lo, hi), max(lo, hi), z - .17, z + .17, yb - 3.0, yb - .05, mat=w.GOLD, bev=.03, back=False)
            w.cylinder(m, (face, yb - 3.0, z), (face + out * .03, yb - 3.0, z), .2, w.GOLD, seg=14)
            for j in range(3):
                w.stud(m, (face + out * .025, yb - .5 - 1.0 * j, z), (out, 0, 0), .09, .06)
        for j in range(9):                                # the studs round the free edge and the foot
            d = L * (j + .5) / 9
            w.stud(m, (face, yb - d, BY + .25), (out, 0, 0), .05, .035)
        for zz in (BY + .6, BY + 2.0, BY + 3.0):
            w.stud(m, (face, ya + .15, zz), (out, 0, 0), .05, .035)
        w.cylinder(m, (face, ya + .6, BY + 2.3), (face + out * .03, ya + .6, BY + 2.3), .13, w.GOLD, seg=12)
    return [m.obj("Z3 exit gate", col)]


# ------------------------------------------------------------------ main

def main():
    a = z3.args()
    z3.fresh()
    k.preview_materials()
    parts = {}
    parts["porch"] = porch()
    parts["gate_tower"] = gate_tower()
    parts["bridge"], parts["piers"] = bridge()
    parts["exit_gate"] = exit_gate()
    print("[ct_z3_bridge] tris", {n: z3.tris_of(o) for n, o in parts.items()})
    z3.save("ct_z3_bridge")
    if "stills" in a:
        S, R, F = z3.still, z3.ref, os.path.join(z3.STILLS, "final")
        allp = sum(parts.values(), [])
        z3.only(parts["porch"], lambda: w.render(S("porch"), (-3.4, 57.2, 9.9), -32, 12, 9.0, (900, 900), 50))
        w.compare2(R("porch"), S("porch"), S("porch_compare"))
        z3.only(parts["gate_tower"], lambda: w.render(S("gate_tower"), (-.2, 59.5, 15.6), 152, 4, 33, (800, 1150), 50))
        w.compare2(R("gate_tower"), S("gate_tower"), S("gate_tower_compare"))
        z3.only(parts["bridge"] + parts["piers"],
                lambda: w.render(S("bridge_span"), (0, 67.0, 5.5), 130, 26, 30, (1100, 800), 50))
        w.compare2(R("bridge_span"), S("bridge_span"), S("bridge_span_compare"))
        z3.only(parts["piers"] + parts["bridge"][2:5],
                lambda: w.render(S("pier"), (4.3, 64.0, -1.0), 62, 4, 30, (800, 1000), 50))
        w.compare2(R("pier"), S("pier"), S("pier_compare"))
        z3.only(parts["exit_gate"] + parts["bridge"][:2],
                lambda: w.render(S("exit_gate"), (-.2, 73.0, 14.0), 22, 4, 31, (1000, 1100), 50))
        w.compare2(R("exit_gate"), S("exit_gate"), S("exit_gate_compare"))
        z3.only(allp, lambda: w.render(S("bridge_all"), (0, 63.0, 6.0), 100, 6, 52, (1300, 900), 50))
        w.compare2(R("c_bridge"), S("bridge_all"), S("bridge_all_compare"))


main()
