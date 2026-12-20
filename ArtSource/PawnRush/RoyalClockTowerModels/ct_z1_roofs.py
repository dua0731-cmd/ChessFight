"""Z1 (ct-shell): the two bell roofs on the top (RoyalClockTowerBuilder.Top) - A01's long roof and spire.

    blender -b --factory-startup --python ct_z1_roofs.py [-- still ...]

Each side (west, east): the builder's 29 degree slab from the well's kerb (x +-2.15, 23.2) up to the outer wall
(x +-16, 31), z 23.5 .. 51.5 - modelled as royal-blue slates lying on its top face (at most 0.1 m over it: whoever gets
on it still slides back into the well, the roof is not held), honey-wood boards and rafters under it (seen from the
bell loft), a gold verge at its two ends; the well's kerb and the two rails beside the walks in stone with a gold
coping; the outer wall over the tower's cornice up to 31.2 (A01's ashlar, corbels and cap) with the gold crest and
finials on top (A01's long roof); in its middle, standing out over the wall's top, concept A's spire (A01's fourth
piece: a stone base, a slated pyramid, the gold collar and finial, a gold-framed dormer looking south). The spires and
the crest stand on no walk and over no held face. Collection "Z1 bell roofs".
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k  # noqa: E402
import ct_walls as w  # noqa: E402
import ct_z1_ref as ref  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

WT, RT, TY = ref.WALL_TOP, ref.ROOF_TOP, ref.TOP_Y
ZA, ZB = ref.WALK_Z1, ref.NORTH_WALK_Z0            # 23.5 .. 51.5
WELL = ref.WELL_HALF
SPIRE_Z = (ZA + ZB) * .5                         # 37.5
SPIRE_HALF, SPIRE_BASE0, SPIRE_BASE1, SPIRE_APEX = 1.9, 30.6, 33.0, 39.2


def roof_side(s, col):
    """One bell roof: s = -1 west, +1 east."""
    rng = random.Random(51 + s)
    objs = []
    eave = Vector((s * (WELL + .15), ZA, WT))
    ridge = Vector((s * ref.X1, ZA, RT))
    V = (ridge - eave)
    slope = V.length
    V.normalize()
    U = Vector((0, 1, 0))
    N = U.cross(V) if s > 0 else V.cross(U)
    if N.z < 0:
        N = -N
    # slates (A01's long roof)
    m = w.Mesh()
    w.slates(m, rng, eave, U, V, ZB - ZA, slope - .05, w=.95, exposure=.62, thick=.05, lift=.015, gap=.05,
             rise=.06, sink=.04)   # (12-19) a 5 cm step a row; slid on, so kept lower than the spires' (7 cm)
    objs.append(m.obj("Z1 bell roof slates (%s)" % ("west" if s < 0 else "east"), col))
    # under the roof: honey-wood boards on the slab's underside, rafters, a wall plate
    m = w.Mesh()
    th = .3
    bot0 = eave - N * th
    pts = [bot0, bot0 + U * (ZB - ZA), bot0 + U * (ZB - ZA) + V * slope, bot0 + V * slope]
    bm = w.bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    f = bm.faces.new([bm.verts.new(p) for p in pts])
    f.material_index = w.WOOD
    if f.normal.z > 0:
        f.normal_flip()
    for l in f.loops:
        p = l.vert.co - bot0
        l[uvl].uv = (p.dot(V), p.dot(U))
    m.add(bm, uvl)
    n = 13
    for i in range(n):
        z = ZA + .3 + (ZB - ZA - .6) * i / (n - 1)
        a = bot0 + U * (z - ZA) + V * .4
        b = bot0 + U * (z - ZA) + V * (slope - .3)
        _beam(m, a, b, U, -N, .32, .38)
    wp0 = Vector((s * (ref.X1 - .25), ZA, RT - th - .4))
    _beam(m, wp0, wp0 + U * (ZB - ZA), Vector((s, 0, 0)), Vector((0, 0, -1)), .5, .45)
    objs.append(m.obj("Z1 bell roof timbers (%s)" % ("west" if s < 0 else "east"), col))
    # gold verges along the roof's two ends, a gold eave band over the kerb
    m = w.Mesh()
    for z in (ZA, ZB):
        a = eave + U * (z - ZA) + N * .02
        _gold_bar(m, a, a + V * slope, N, .22, .3)
    _gold_bar(m, eave + N * .0 - V * .05, eave + U * (ZB - ZA) - V * .05, N, .3, .28, along=U)
    objs.append(m.obj("Z1 bell roof gold trims (%s)" % ("west" if s < 0 else "east"), col))
    # the well's kerb (x +-2 .. 2.3, 21.4 .. 23.2): stone on its well face, coping on top (in a frame along it)
    m = w.Mesh()
    xk = s * WELL                      # the kerb's well face
    fr = w.frame((xk, ZB), (xk, ZA)) if s > 0 else w.frame((xk, ZA), (xk, ZB))   # viewer in the well
    sub = w.Mesh()
    w.ashlar(sub, rng, 0.0, ZB - ZA, TY - .6, WT - .25, .62, .9, 1.5, front=0.0, back=.3)
    w.course_row(sub, rng, 0.0, ZB - ZA, WT - .25, WT, -.04, 1.2, 1.8, depth=.34, bev=.05, back=False)
    sub.bm.transform(fr)
    m.add(sub.bm, sub.uv)
    # the rails by the roof (0.15 thick, 22 .. 23.2): stones with a gold coping, both faces
    for (z0, z1) in ((ZA - .15, ZA), (ZB, ZB + .15)):
        xa, xb = (ref.X0, -WELL) if s < 0 else (WELL, ref.X1)
        sub = w.Mesh()
        xs = w._fill(rng, xa, xb, .9, 1.5)
        for course in range(2):
            za, zz = TY + course * .5, TY + (course + 1) * .5
            off = .45 if course else 0.0
            cuts = sorted(set([xa] + [min(max(x + off, xa), xb) for x in xs[1:-1]] + [xb]))
            for p, q in zip(cuts, cuts[1:]):
                if q - p > .1:
                    w.block(sub, p + .02, q - .02, za + .02, zz - .02, 0.0, .15, rng=rng, bev=.04, back=False)
        gb, uvl = w._box_bm(xa, xb, -.03, .18, TY + 1.0, WT, w.GOLD)
        w._finish(gb, .05, 2, None, 0, 0)
        w.metre_uvs(gb, uvl, gb.faces, grain=0)
        sub.add(gb, uvl)
        sub.bm.transform(Matrix(((1, 0, 0, 0), (0, 1, 0, z0), (0, 0, 1, 0), (0, 0, 0, 1))))
        m.add(sub.bm, sub.uv)
    # (12-19) not kept: the kerb and the rails are Z3's honey panel rails (ct_z3_hammers.kerbs_and_rails); this stone copy
    # stood in the same place and its stones came through their panels (the user: "벽돌이 나무 판을 뚫어버려"). Still
    # built above so the random stones of the outer wall below stay as they were.
    m.bm.free()
    # the outer wall over the cornice (23.2 .. 31.2): A01 ashlar, corbels and cap; its ends quoined
    x_out = s * (ref.X1 + ref.WALL)
    fr = w.frame((x_out, ZA), (x_out, ZB)) if s > 0 else w.frame((x_out, ZB), (x_out, ZA))
    L = ZB - ZA
    m = w.Mesh()
    zc = RT + .2
    spire = w.rect_hole(L * .5 - SPIRE_HALF - .1, L * .5 + SPIRE_HALF + .1, SPIRE_BASE0, 99)
    w.ashlar(m, rng, 0.0, L, WT, zc - 3.0, w.UPPER_STONE[0], *w.UPPER_STONE[1:])
    for e in ("left", "right"):
        a, b = (0.0, 1.15) if e == "left" else (L - 1.15, L)
        w.quoins(m, rng, a, b, WT, zc - 3.0, side=e)
    w.cornice(m, rng, 0.0, L, zc - 3.0, zc, holes=[spire])
    w.core(m, 0.0, L, WT, zc)
    objs.append(m.obj("Z1 bell roof outer wall (%s)" % ("west" if s < 0 else "east"), col, fr))
    # the outer wall's two ends (0.5 thick, seen from the walks)
    lo, hi = min(x_out, x_out - s * ref.WALL), max(x_out, x_out - s * ref.WALL)
    for (p0, p1) in (((lo, ZA), (hi, ZA)), ((hi, ZB), (lo, ZB))):
        m = w.Mesh()
        w.ashlar(m, rng, -.05, ref.WALL + .05, WT, zc, .62, .55, .55, front=-.02, back=.2)
        objs.append(m.obj("Z1 bell roof outer wall end", col, w.frame(p0, p1)))
    # the gold crest along the wall's top, either side of the spire (A01's long roof)
    m = w.Mesh()
    xc = s * (ref.X1 + ref.WALL * .5)
    for (a, b, nf) in ((ZA + .3, SPIRE_Z - SPIRE_HALF - .2, 3), (SPIRE_Z + SPIRE_HALF + .2, ZB - .3, 3)):
        w.crest(m, (xc, a), (xc, b), zc, h=.32, w=.42, finials=nf, finial_scale=.8)
    objs.append(m.obj("Z1 bell roof crest (%s)" % ("west" if s < 0 else "east"), col))
    objs += spire_on(s, col)
    return objs


def spire_on(s, col):
    """Concept A's spire over the outer wall's middle (A01's fourth piece): a stone base standing out of the wall's top,
    a slated pyramid, the dormer looking south."""
    rng = random.Random(61 + s)
    cx = s * (ref.X1 + ref.WALL * .5 + .3)
    cy = SPIRE_Z
    h = SPIRE_HALF
    m = w.Mesh()
    # the base: four faces of A01 ashlar with a band and a cap (A01's spire sits on two stone courses)
    for side in range(4):
        R = Matrix.Translation((cx, cy, 0)) @ Matrix.Rotation(math.pi * .5 * side, 4, "Z")
        sub = w.Mesh()
        w.ashlar(sub, rng, -h, h, SPIRE_BASE0, SPIRE_BASE1 - .5, .6, .6, 1.0, front=-.0, back=.4)
        w.course_row(sub, rng, -h - .2, h + .2, SPIRE_BASE1 - .5, SPIRE_BASE1, -.2, 1.0, 1.6, depth=.6, bev=.08,
                     back=False)
        sub.bm.transform(R @ Matrix.Translation((0, -h, 0)))
        m.add(sub.bm, sub.uv)
    # (12-20, the user's picture from the ground: "아니 여기 시계탑쪽 말고 외곽에" - the base hung 1.9 m out over the
    # wall's face with no underside, the slates and the sky showing through it from below) a stone soffit under the whole
    # base and stepped corbel courses carrying its overhang back into the wall, brackets at its two ends
    xo, xe = s * (ref.X1 + ref.WALL), cx + s * h           # the wall's outer face, the base's outer face
    out = abs(xe) - abs(xo)
    rs = random.Random(71 + s)                              # its own: the pyramid's slates stay as they were
    w.block(m, cx - h - .05, cx + h + .05, SPIRE_BASE0 - .32, SPIRE_BASE0 + .02, cy - h - .05, cy + h + .05,
            rng=rs, bev=.06, back=False)
    for (za, zz, reach, inset) in ((SPIRE_BASE0 - .92, SPIRE_BASE0 - .32, .7, .35),
                                   (SPIRE_BASE0 - 1.52, SPIRE_BASE0 - .92, .4, .65)):
        xa, xb = sorted((xo - s * .3, xo + s * out * reach))
        ys = w._fill(rs, cy - h + inset, cy + h - inset, .8, 1.3)
        for p, q in zip(ys, ys[1:]):
            w.block(m, xa, xb, za + w.JOINT * .4, zz - w.JOINT * .4, p + w.JOINT * .5, q - w.JOINT * .5, rng=rs,
                    bev=.08, back=False)
    for y in (cy - h + .02, cy + h - .5):
        for (za, zz, reach) in ((SPIRE_BASE0 - 1.52, SPIRE_BASE0 - .32, .95), (SPIRE_BASE0 - 2.2, SPIRE_BASE0 - 1.52, .55)):
            xa, xb = sorted((xo - s * .3, xo + s * out * reach))
            w.block(m, xa, xb, za + w.JOINT * .4, zz - w.JOINT * .4, y, y + .48, rng=rs, bev=.08, back=False)
    w.pyramid(m, rng, cx, cy, SPIRE_BASE1, h + .05, SPIRE_APEX, overhang=.3, dormer="-y")
    return [m.obj("Z1 spire (%s)" % ("west" if s < 0 else "east"), col)]


def _beam(m, a, b, side, down, wdt, dep, mat=None):
    """A rectangular timber from a to b, `wdt` across (along side), `dep` deep (along down)."""
    a, b = Vector(a), Vector(b)
    d = (b - a)
    L = d.length
    d.normalize()
    sd, dn = Vector(side).normalized(), Vector(down).normalized()
    bm = w.bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    corners = [(-.5, 0), (.5, 0), (.5, 1), (-.5, 1)]
    vs = [[bm.verts.new(p + sd * (cs * wdt) + dn * (cd * dep)) for cs, cd in corners] for p in (a, b)]
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((vs[0][i], vs[0][j], vs[1][j], vs[1][i]))
    bm.faces.new(vs[0])
    bm.faces.new(list(reversed(vs[1])))
    bmesh_ops = w.bmesh.ops
    bmesh_ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh_ops.bevel(bm, geom=list(bm.edges), offset=.03, segments=1, affect="EDGES", clamp_overlap=True)
    for f in bm.faces:
        f.material_index = w.WOOD if mat is None else mat
    for f in bm.faces:
        for l in f.loops:
            p = l.vert.co - a
            l[uvl].uv = (p.dot(d), p.dot(sd) + p.dot(dn))
    m.add(bm, uvl)


def _gold_bar(m, a, b, up, wdt, hgt, along=None):
    """A rounded gold bar from a to b, standing `hgt` along `up`, `wdt` across."""
    a, b = Vector(a), Vector(b)
    d = (b - a).normalized()
    upv = Vector(up).normalized()
    sd = d.cross(upv).normalized()
    _beam(m, a + upv * hgt, b + upv * hgt, sd, -upv, wdt, hgt, mat=w.GOLD)


def build():
    col = w.collection("Z1 bell roofs")
    return roof_side(-1, col) + roof_side(1, col)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    w.clear_scene()
    objs = build()
    print("Z1 roofs tris", k.tris(objs))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "ct_z1_roofs.blend"))
    shots = {"roofs": ((0.0, 37.0, 27.0), 30, 30, 75, 40), "spire": ((16.8, 37.5, 34.0), 25, 12, 26, 40),
             "under": ((-9.0, 37.0, 25.0), 90, -20, 20, 24)}
    for sname in (args or ["roofs", "spire"]):
        t, yaw, pitch, dist, lens = shots[sname]
        w.render(os.path.join(HERE, "stills", "z1", "roofs_%s.png" % sname), t, yaw, pitch, dist, size=(1200, 900),
                 lens=lens, samples=24)
