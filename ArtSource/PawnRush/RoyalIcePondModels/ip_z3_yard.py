"""The royal ice pond's east bank way and north yard (동쪽 둑 길 · 북쪽 마당, R1120 step 6, zone 3, 2026-12-21): the
flagstones of the east bank's strip (r 43.3 .. 50 beside the ice house) and of the north yard round the slide tower, and
the north yard's three walls - the map's confirmed wall (ip_entry's cut wall: a plinth course, the baked-tile courses,
long coping slabs, the snow roll on top, a drift at the foot, gold-ball piers) - from the exact concept IPX_09 (the
yard's big pale flags, its walls and piers) and sheet IP_A01.

    blender -b --factory-startup --python ip_z3_yard.py [-- stills] [-- export]

Covers (RoyalIcePondBuilder.EastBank / NorthBank): "IP east bank strip" (two sectors, 8 .. VaultA0 and VaultA1 .. 72 deg),
"IP north yard" (x -8 .. 24, z 105 .. 132) and its pieces "to the bank's edge", the walls "IP north yard west wall"
(x -8.5 .. -8, z 101 .. 132.5), "... east wall" (x 24 .. 24.5, z 107.5 .. 132.5), "... far wall (west)" / "(east)"
(z 132 .. 132.5, x -8 .. -6 and 6 .. 24), all up to RimY 10.4 from 3.4. Their colliders stay.

The flags stop where others' pieces lie: Z1's coping (r < 43.28), the snow slopes (r > 50 off the yard), the slide tower
and its walkway (x -6 .. 6, z 110 .. 132), the bridge's end (14 deg, 2.06 m each side, r < 43.52) and the ice house.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ip_kit as k   # noqa: E402
import ip_walls as w   # noqa: E402
import ip_parts as p   # noqa: E402
import ip_z3_kit as z   # noqa: E402
from ip_parts import snow, coping, pier   # noqa: E402
from ip_z3_bridge import prism   # noqa: E402
import bpy, bmesh   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

COL = "ip z3 yard"
p.DEFAULT = COL
OUT = os.path.join(HERE, "stills", "z3", "yard")
BLEND = os.path.join(HERE, "ip_z3_yard.blend")
BANK_FBX = os.path.join(HERE, "..", "..", "..", "Assets", "Resources", "RoyalIcePond", "Models", "Bank", "ip_bank.fbx")
Z3_MODELS = os.path.join(HERE, "..", "..", "..", "Assets", "Resources", "RoyalIcePond", "Models", "Z3")

C = Vector((0.0, 64.0))
BANK, RIM = 4.4, 10.4
R_IN, R_OUT = 43.28, 50.0          # behind Z1's coping .. where the east bank's snow slope begins
FIELD = 46.5                        # the ice house's run (RoyalIcePondTimes.BankRun): its degrees are metres there
VAULT_A0, VAULT_A1 = 33.03, 54.97
END = math.degrees(.3 / FIELD)
YARD = (-8.0, 24.0, 105.0, 132.0)
TOWER = (-6.0, 6.0, 110.0, 132.0)
BRIDGE_A, BRIDGE_HALF, BRIDGE_END = 14.0, 2.06, 43.52
NORTH_A0 = 61.5
GAP = .02                           # the joints between flags (IPX_09: clear, rounded)
FLOOR = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, -1, 0, BANK), (0, 0, 0, 1)))   # local x = X, z = Y, -y = up


# ------------------------------------------------------------------ clipping a flag to where it may lie

def clip(poly, n, c):
    """Sutherland-Hodgman: the part of poly [(x, y)] with n . p >= c."""
    out = []
    for i in range(len(poly)):
        a, b = poly[i], poly[(i + 1) % len(poly)]
        da, db = n[0] * a[0] + n[1] * a[1] - c, n[0] * b[0] + n[1] * b[1] - c
        if da >= 0:
            out.append(a)
        if (da >= 0) != (db >= 0):
            t = da / (da - db)
            out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return out


def ring_cut(poly, cen, r, outside=True):
    """Keep the side of the circle r about the pond's middle (outside: r and beyond) - by the tangent at the flag's
    centre: a flag is never longer than 1.5 m, so the chord stays within 7 mm of the circle."""
    d = Vector(cen) - C
    if d.length < 1e-6:
        return poly
    nrm = d.normalized()
    s = 1 if outside else -1
    return clip(poly, (s * nrm.x, s * nrm.y), s * (nrm.dot(C) + r))


def ray_cut(poly, deg, keep_ccw):
    """Keep the side of the radius at deg: counter-clockwise of it (keep_ccw) or clockwise."""
    t = math.radians(deg)
    nrm = (-math.sin(t), math.cos(t)) if keep_ccw else (math.sin(t), -math.cos(t))
    return clip(poly, nrm, nrm[0] * C.x + nrm[1] * C.y)


def pieces(polys, cuts):
    """Split every polygon by each half-plane cut (n, c): keep both sides; then drop what `inside` (a list of half-planes
    that together make a convex hole) holds. Used to cut flags exactly round an axis box or the bridge's end."""
    for nrm, c in cuts:
        out = []
        for q in polys:
            a, b = clip(q, nrm, c), clip(q, (-nrm[0], -nrm[1]), -c)
            out += [x for x in (a, b) if len(x) >= 3]
        polys = out
    return polys


def outside(polys, planes):
    """The parts of polys outside the convex region where every (n, c) of planes holds (n . p >= c): cut by each plane,
    then drop the pieces whose middle lies in the region."""
    polys = pieces(polys, planes)
    keep = []
    for q in polys:
        mx, my = sum(v[0] for v in q) / len(q), sum(v[1] for v in q) / len(q)
        if not all(n[0] * mx + n[1] * my >= c - 1e-6 for n, c in planes):
            keep.append(q)
    return keep


def box_planes(x0, x1, y0, y1):
    return [((1, 0), x0), ((-1, 0), -x1), ((0, 1), y0), ((0, -1), -y1)]


def polar(cen):
    d = Vector(cen) - C
    return d.length, math.degrees(math.atan2(d.y, d.x))


def in_yard(poly, cen):
    x0, x1, y0, y1 = YARD
    for nrm, c in box_planes(x0, x1, y0, y1):
        poly = clip(poly, nrm, c)
        if len(poly) < 3:
            return []
    poly = ring_cut(poly, cen, R_IN, True)
    r, a = polar(cen)
    if a < NORTH_A0 and len(poly) >= 3:
        poly = ring_cut(poly, cen, R_OUT, False)               # the east bank's snow slope there
    if len(poly) < 3:
        return []
    return outside([poly], box_planes(*TOWER))


def in_strip(poly, cen):
    r, a = polar(cen)
    lo, hi = (8.0, VAULT_A0 - END) if a < 44 else (VAULT_A1 + END, 80.0)
    for f in (lambda q: ray_cut(q, lo, True), lambda q: ray_cut(q, hi, False),
              lambda q: ring_cut(q, cen, R_IN, True), lambda q: ring_cut(q, cen, R_OUT, False)):
        poly = f(poly)
        if len(poly) < 3:
            return []
    x0, x1, y0, y1 = YARD                                      # the yard's own flags run square from y0 on
    polys = outside([poly], box_planes(x0, x1, y0, y1 + 10))
    t = math.radians(BRIDGE_A)                                 # the bridge's end
    dv, tv = Vector((math.cos(t), math.sin(t))), Vector((-math.sin(t), math.cos(t)))
    bridge = [((-dv.x, -dv.y), -(dv.dot(C) + BRIDGE_END)), ((tv.x, tv.y), tv.dot(C) - BRIDGE_HALF),
              ((-tv.x, -tv.y), -(tv.dot(C) + BRIDGE_HALF))]
    return outside(polys, bridge)


# ------------------------------------------------------------------ the flags

def lay(st, bed, cells, keep, rng):
    n = 0
    for cell in cells:
        cen = tuple(sum(q[i] for q in cell) / len(cell) for i in range(2))
        for poly in keep(cell, cen):
            n += put(st, bed, poly, rng)
    return n


def put(st, bed, poly, rng):
    if len(poly) < 3:
        return 0
    if True:
        area = abs(sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(poly, poly[1:] + poly[:1]))) * .5
        bed.append(poly)
        if area < .03:
            return 0
        shrunk = inset(poly, GAP * .5)
        if len(shrunk) >= 3:
            prism(st, FLOOR, [(x, y) for x, y in shrunk], rng.uniform(-.012, .0), .14, rng, faces=(True, False))
            return 1
    return 0


def inset(poly, d):
    """The polygon pulled in by d (a flag's half joint): each edge moved in, corners re-met."""
    area = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(poly, poly[1:] + poly[:1]))
    if area < 0:
        poly = list(reversed(poly))
    lines = []
    for a, b in zip(poly, poly[1:] + poly[:1]):
        e = Vector((b[0] - a[0], b[1] - a[1]))
        if e.length < 1e-5:
            continue
        nrm = Vector((-e.y, e.x)).normalized()                  # inward for a CCW polygon
        lines.append((Vector(a) + nrm * d, e))
    out = []
    for (p0, e0), (p1, e1) in zip(lines, lines[1:] + lines[:1]):
        den = e0.x * e1.y - e0.y * e1.x
        if abs(den) < 1e-9:
            out.append(tuple(p1))
            continue
        t = ((p1.x - p0.x) * e1.y - (p1.y - p0.y) * e1.x) / den
        q = p0 + e0 * t
        out.append((q.x, q.y))
    return out


def yard_cells(rng):
    """Square-ish flags in courses running east-west, every course its own joints (IPX_09)."""
    cells = []
    x0, x1, y0, y1 = YARD
    y = y0
    while y < y1 - 1e-6:
        h = rng.uniform(1.0, 1.4)
        if y1 - (y + h) < .5:
            h = y1 - y
        x = x0 - rng.uniform(0, 1.0)
        while x < x1 - 1e-6:
            wd = rng.uniform(1.0, 1.6)
            cells.append([(x, y), (x + wd, y), (x + wd, y + h), (x, y + h)])
            x += wd
        y += h
    return cells


def strip_cells(rng):
    """Flags in rings along the bank (three courses across the 6.7 m), their joints across each course staggered."""
    cells = []
    edges = [R_IN - .05, 45.5, 47.8, R_OUT + .05]
    for r0, r1 in zip(edges, edges[1:]):
        rm = (r0 + r1) * .5
        a = 7.0 - math.degrees(rng.uniform(0, 1.2) / rm)
        while a < 81.0:
            da = math.degrees(rng.uniform(1.1, 1.6) / rm)
            pts = []
            for rr, aa in ((r0, a), (r0, a + da * .5), (r0, a + da), (r1, a + da), (r1, a + da * .5), (r1, a)):
                t = math.radians(aa)
                pts.append((C.x + rr * math.cos(t), C.y + rr * math.sin(t)))
            cells.append(pts)
            a += da
    return cells


def bed_object(polys, name, col):
    """The lime bed under the flags (shows in their joints), 2 cm under their tops."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    for poly in polys:
        if len(poly) < 3:
            continue
        area = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(poly, poly[1:] + poly[:1]))
        pts = poly if area > 0 else list(reversed(poly))
        f = bm.faces.new([bm.verts.new((x, y, BANK - .02)) for x, y in pts])
        f.material_index = 0
        for lp in f.loops:
            lp[uv].uv = (lp.vert.co.x, lp.vert.co.y)
    return k.new_object(name, bm, col, slots=("mortar",))


def floors():
    col = z.collection(COL)
    rng = random.Random(901)
    st, bed = w.Stones(), []
    n_yard = lay(st, bed, yard_cells(rng), in_yard, rng)
    flags_yard = st.obj("ip north yard flags", col, bev=.035)
    bed_yard = bed_object(bed, "ip north yard bed", col)
    st, bed = w.Stones(), []
    n_strip = lay(st, bed, strip_cells(rng), in_strip, rng)
    flags_strip = st.obj("ip east bank flags", col, bev=.035)
    bed_strip = bed_object(bed, "ip east bank bed", col)
    print("IP_Z3_FLAGS yard", n_yard, "strip", n_strip)
    return [flags_yard, bed_yard, flags_strip, bed_strip]


def strip_drifts():
    """(12-21, "눈 둔덕도 적용 해") Drifts at the foot of the east bank's snow slope (r 50), in pieces 1.8 - 4.5 m with bare
    gaps, each a straight chord of the arc (5 cm off it at most): the slope's snow blown down onto the strip's edge."""
    runs = []
    rng = random.Random(971)
    for a0, a1 in ((8.3, VAULT_A0 - .6), (VAULT_A1 + .6, NORTH_A0 - .3)):
        a = a0 + math.degrees(rng.uniform(0, .5) / R_OUT)
        while True:
            b = a + math.degrees(rng.uniform(1.8, 4.5) / R_OUT)
            if b > a1:
                break
            ta, tb, tm = math.radians(a), math.radians(b), math.radians((a + b) * .5)
            runs.append(((C.x + R_OUT * math.cos(ta), C.y + R_OUT * math.sin(ta), BANK),
                         (C.x + R_OUT * math.cos(tb), C.y + R_OUT * math.sin(tb), BANK),
                         (-math.cos(tm), -math.sin(tm)), (0.0, 0.0)))
            a = b + math.degrees(rng.uniform(.2, .6) / R_OUT)
    return [p.drift("ip east bank drift", runs, .7, .22, 973, col=z.collection(COL), pieces=False)]


def tower_drifts():
    """(12-21) Drifts against the slide tower's planks where they meet the yard: its east face, its west face in the
    alley by the west wall, its south face either side of the lattice (the lattice's foot stays clear for the hands);
    piled where they meet the far wall and the corners."""
    x0, x1, y0, y1 = TOWER
    runs = [((x1, y0, BANK), (x1, y1, BANK), (1, 0), (0.0, 1.4)),
            ((x0, y0, BANK), (x0, y1, BANK), (-1, 0), (0.0, 1.4)),
            ((x0, y0, BANK), (1.6, y0, BANK), (0, -1), (0.0, 0.0)),
            ((5.4, y0, BANK), (x1, y0, BANK), (0, -1), (0.0, 0.0))]
    return [p.drift("ip slide tower foot drift", runs, .7, .22, 977, col=z.collection(COL))]


def patches():
    """(12-21, Z1's p.patch) Low snow patches where nobody sweeps: the yard's corners, the piers' feet, along the bank's
    edge and the strip's outer edge; the middle of the yard and the way stay nearly clean."""
    rng = random.Random(991)
    spots = []

    def add(x, y, r0, r1, h0, h1):
        rx = rng.uniform(r0, r1)
        spots.append((x, y, rx, rx * rng.uniform(.5, .9), rng.uniform(h0, h1), rng.uniform(0, math.pi)))
    for x, y in ((-7.0, 130.9), (22.9, 130.9), (7.6, 131.0), (22.9, 109.6)):          # the corners, past the drifts' heaps
        add(x, y, .5, .8, .04, .06)
    for x, y in ((-7.1, 119.6), (23.0, 120.2), (15.2, 131.0), (-7.2, 108.2), (23.1, 109.0)):   # the piers' feet
        add(x, y, .3, .5, .03, .045)
    n = 0
    for i in range(200):                                                             # along the bank's edge
        t = math.radians(rng.uniform(8, 112))
        r = R_IN + rng.uniform(.25, .9)
        x, y = C.x + r * math.cos(t), C.y + r * math.sin(t)
        if TOWER[0] - .4 < x < TOWER[1] + .4 and y > TOWER[2] - .4:
            continue
        if abs(math.degrees(t) - BRIDGE_A) < 4 or VAULT_A0 - 1 < math.degrees(t) < VAULT_A1 + 1:
            continue
        add(x, y, .2, .45, .02, .035)
        n += 1
        if n == 12:
            break
    n = 0
    for i in range(200):                                                             # the strip's outer edge
        t = math.radians(rng.choice((rng.uniform(9, VAULT_A0 - 1), rng.uniform(VAULT_A1 + 1, NORTH_A0 - 1))))
        r = R_OUT - rng.uniform(.9, 1.6)
        add(C.x + r * math.cos(t), C.y + r * math.sin(t), .2, .4, .02, .03)
        n += 1
        if n == 7:
            break
    return [p.patch("ip z3 yard snow patches", spots, BANK, 1301, col=z.collection(COL))]


# ------------------------------------------------------------------ the walls

def wall(tag, inner, outer, length, seed, out_from=3.4, heap=(0.0, 1.6)):
    """One wall of the yard as ip_entry's cut wall: inner = the yard face's run (the yard on its right), outer = the far
    face's run (0.62 m behind); plinth course, the tile's courses, coping slabs 10.1 .. 10.4, the snow roll and the foot
    drift."""
    rng = random.Random(seed)
    plinth_top, cope = 4.85, 10.1
    st = w.Stones()
    st.course_run(w.frame(*inner), 0.0, length, BANK - .02, plinth_top, rng, 1.6, 2.6, yf=-.1)
    st.slab(w.frame(*inner), 0.0, length, BANK - .02, plinth_top, -.1 + w.RECESS, .1)
    w.tiled_face(st, inner[0], inner[1], plinth_top, cope, rng)
    w.tiled_face(st, outer[0], outer[1], out_from, cope, rng, u0=1.3, v0=plinth_top)
    coping(st, inner[0], inner[1], cope, RIM, .08, .62, rng)
    parts = [st.obj("ip north yard %s wall" % tag, z.collection(COL), bev=w.TBEV)]
    a, b = Vector(inner[0]), Vector(inner[1])
    d = (b - a).normalized()
    right = Vector((d.y, -d.x))                                 # toward the yard
    mid0, mid1 = a - right * .3, b - right * .3
    parts.append(snow("ip north yard %s wall snow" % tag, tuple(mid0), tuple(mid1), .76, RIM, .5, seed + 3, droop=.24,
                      over=.2, taper=(False, False), flush=True))   # (12-21, the user via Z1: "벽이랑 눈 라인을 맞춰")
    # (12-21, the user via Z1: "눈 둔덕도 적용 해") drifts blown against the foot, piled into the inside corners (heap),
    # bare between - no longer one 0.17 m bar
    parts.append(p.drift("ip north yard %s wall drift" % tag, [((a.x, a.y, BANK), (b.x, b.y, BANK), tuple(right), heap)],
                         .8, .26, seed + 5, col=z.collection(COL)))
    return parts


def walls():
    parts = []
    # the west wall: yard face x -8 from the bank (the grey box starts at z 101, over the water: told Z1), far face x -8.62
    parts += wall("west", ((-8.0, 107.4), (-8.0, 131.9)), ((-8.62, 131.9), (-8.62, 107.4)), 24.5, 921, heap=(0.0, 1.6))
    # the east wall: yard face x 24 (z 107.5 .. 132)
    parts += wall("east", ((24.0, 131.9), (24.0, 108.6)), ((24.62, 108.6), (24.62, 131.9)), 23.3, 931, heap=(1.6, 0.0))
    # the far walls: yard face z 132, either side of the tower's way out
    parts += wall("far east", ((6.6, 132.0), (23.9, 132.0)), ((23.9, 132.62), (6.6, 132.62)), 17.3, 941, heap=(1.0, 1.6))
    piers = [  # (name, x0, x1, y0, y1)
        ("ip north yard pier (west, at the bank)", -8.72, -7.9, 106.3, 107.4),
        ("ip north yard pier (west, middle)", -8.72, -7.9, 119.1, 120.2),
        ("ip north yard pier (north-west corner)", -8.72, -5.95, 131.9, 132.72),
        ("ip north yard pier (east, at the bank)", 23.9, 24.72, 107.5, 108.6),
        ("ip north yard pier (east, middle)", 23.9, 24.72, 119.7, 120.8),
        ("ip north yard pier (north-east corner)", 23.9, 24.72, 131.9, 132.72),
        ("ip north yard pier (by the way out)", 5.95, 6.7, 131.9, 132.72),
        ("ip north yard pier (far, middle)", 14.7, 15.8, 131.9, 132.72),
    ]
    for i, (name, x0, x1, y0, y1) in enumerate(piers):
        parts += pier(name, x0, x1, y0, y1, BANK - .02, 10.85, 951 + i, col=z.collection(COL), v0=4.85)
    return parts


# ------------------------------------------------------------------ stills and export

def context():
    c = z.collection("ip z3 context")
    for path in (BANK_FBX, os.path.join(Z3_MODELS, "ip_z3_tower.fbx"), os.path.join(Z3_MODELS, "ip_z3_icehouse.fbx"),
                 os.path.join(Z3_MODELS, "ip_z3_bridge.fbx")):
        if not os.path.exists(path):
            continue
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=path, axis_forward="-Z", axis_up="Y")
        for o in set(bpy.data.objects) - before:
            for cc in list(o.users_collection):
                cc.objects.unlink(o)
            c.objects.link(o)
    bpy.ops.mesh.primitive_cylinder_add(vertices=96, radius=42.8, depth=1.7, location=(C.x, C.y, -1.15))
    water = bpy.context.object
    water.name = "ctx water"
    for cc in list(water.users_collection):
        cc.objects.unlink(water)
    c.objects.link(water)
    water.data.materials.append(bpy.data.materials.get("IP | ice") or bpy.data.materials.new("IP | ice"))
    p.box("ctx festival ground", -60, 60, 132.6, 170.0, RIM - 1, RIM, slot="snow", bev=0, col=c)


def stills():
    os.makedirs(os.path.join(OUT, "ref"), exist_ok=True)
    context()
    k.preview_materials()
    sc, cam = k.still_setup(1200, 700, 35)
    k.neutral_light(sc)
    shots = [
        ("yard_ipx09", (8.6, 104.2, 6.3), (2.6, 112.0, 6.4), 17, (k.exact("09"), None)),
        ("yard_west", (22.0, 106.5, 7.5), (-8.0, 112.0, 5.5), 18, None),
        ("yard_far_wall", (12.0, 120.5, 6.2), (17.0, 132.0, 7.0), 22, (k.sheet("A01"), (10, 400, 380, 660))),
        ("strip_south", (45.8, 72.1, 6.2), (41.06, 85.8, 4.6), 22, None),
        ("strip_north", (14.37, 108.2, 6.2), (24.64, 103.43, 4.5), 22, None),
    ]
    for name, e, t_, lens, ref in shots:
        z.shoot(sc, cam, OUT, name, e, t_, lens, ref)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    parts = floors() + walls() + strip_drifts() + tower_drifts() + patches()
    print("IP_Z3_YARD", len(parts), "objects", k.tris(parts), "tris")
    for o in parts[:4]:
        print("   ", o.name, k.tris([o]))
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    if "export" in args:
        print("IP_EXPORT", k.export(COL, "ip_z3_yard", "Z3", lod=False))
    if "stills" in args:
        stills()


if __name__ == "__main__":
    main()
