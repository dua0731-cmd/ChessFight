"""The crown on the stand (R1123, 12-26): the user's Tripo model made clean ("살짝 뭉개졌는데 블렌더로 깔끔하게 다듬어줘").

    blender -b --factory-startup --python jw_crown.py -- <out.blend>
    blender -b --factory-startup --python jw_crown.py -- unity          -> Resources/RoyalJewelWorkshop/Models/Static/JW_Crown.fbx, LOD/

Tripo's crown (1 wide, 0.944 high, its band's front to -Y) was measured by rays - rims, arches, velvet, lilies, gems - and is
built again on those numbers with clean faces. The arrangement is the user's: six arches (the front two close together), one
big lily in front and nine small, twelve stones and the red lozenge; only made even - the same on the left and the right, the
lilies 36 degrees apart, the stones 360/13, blue and green in turn (the back ones had run into teal).
What Tripo had smeared away is back from the picture it was made of (AssetRefs/JW_CROWN_tripo.png): the beads along the band's
rims, the arches' raised edges, six pearls an arch, a small ruby in every lily. Its colours are plain (no tile: the
map's gold is made for bars and walls and blotches here); the stones are the map's own cut stones. WIDE metres across.
"""
import math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Matrix, Vector
import jw_kit as k

WIDE = 1.3
FRONT = -90.0
SEAT, TURN = (0, 128, 21.955), 95        # on the cushion (its top runs 21.94 to 22.01 under the band); the lozenge looks at who lands from prism 2 (east)
GOLD, VELVET = "crowngold", "crownvelvet"
ARCHES = (-135, -74, -20.5, 20.5, 74, 135)             # degrees from the front
LOBES = (5, 3, 3, 3, 3, 3)                          # the velvet's puffs: before the first arch (round the back), then between them
FINE = dict(band=72, lobe=6, rows=19, arch=24, ball=10, bezel=14, lily=11, tube=8, beads=86, full=True)
FAR = dict(band=26, lobe=3, rows=6, arch=9, ball=6, bezel=6, lily=5, tube=5, full=False)


def spline(pts, n):
    """n + 1 points of a Catmull-Rom curve through pts (tuples of any length), evenly by parameter."""
    P = [Vector(p) for p in pts]
    P = [P[0] * 2 - P[1]] + P + [P[-1] * 2 - P[-2]]
    out = []
    for i in range(n + 1):
        t = i / n * (len(pts) - 1)
        j = min(int(t), len(pts) - 2)
        t -= j
        a, b, c, d = P[j:j + 4]
        out.append(.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return out


def polar(a, r, z):
    a = math.radians(a)
    return Vector((r * math.cos(a), r * math.sin(a), z))


def bezel(b, r, seg, up=.010, wide=1.42):
    """A gold collar round a stone or pearl r wide, on local z 0."""
    if seg < 8:
        b.lathe([(r * wide, -.016), (r * wide * .95, up * .8), (r * .97, up * .8)], GOLD, seg)
        return
    b.lathe([(r * wide + .002, -.016), (r * wide, up * .45), (r * (wide * .72 + .26), up), (r * 1.05, up * .85), (r * .97, up * .1)], GOLD, seg)


def band(b, q):
    prof = [(.405, .238), (.405, .0), (.450, .0), (.463, .008), (.470, .020), (.472, .032), (.468, .046), (.458, .056), (.445, .061), (.437, .068),
            (.436, .078), (.436, .172), (.437, .182), (.445, .189), (.458, .194), (.468, .203), (.472, .215), (.468, .227), (.456, .236), (.440, .240), (.405, .238)]
    b.lathe(prof, GOLD, q["band"])
    if q["full"]:                                  # the picture's row of beads inside each rim, which Tripo had smeared away
        for z in (.061, .189):
            for i in range(q["beads"]):
                a = 360 * (i + .5) / q["beads"]
                with b.at(k.axis_z(polar(a, .449, z), polar(a, 1, 0))):
                    b.lathe([(.0138, -.004), (.0122, .0065), (.0066, .0121), (0, .0138)], GOLD, 8)


def velvet(b, q):
    """A puffed cap: soft lobes, a seam under every arch."""
    prof = spline([(.388, .215), (.412, .30), (.434, .385), (.437, .47), (.410, .55), (.342, .603), (.232, .624), (.135, .620), (.05, .606)], q["rows"])
    cols = []
    for g, m in enumerate(LOBES):
        a0, a1 = ARCHES[g - 1] - (360 if g == 0 else 0), ARCHES[g]
        for i in range(m * q["lobe"]):
            x = i / (m * q["lobe"])
            cols.append((FRONT + a0 + (a1 - a0) * x, math.sqrt(math.sin(math.pi * x * m) ** 2 + .02) / 1.01))
    rows = []
    for j, p in enumerate(prof):
        t = j / (len(prof) - 1)
        deep = .052 * min(1, .25 + t * 2.4) * (1 + .5 * t)
        rows.append([b._v(polar(a, p.x * (1 - deep * (1 - f)), p.y - .010 * t * (1 - f))) for a, f in cols])
    n = len(cols)
    for r0, r1 in zip(rows, rows[1:]):
        for i in range(n):
            j = (i + 1) % n
            b.face([r0[i], r0[j], r1[j], r1[i]], VELVET)


ARCH = [(.408, .205), (.424, .285), (.445, .365), (.465, .445), (.478, .520), (.474, .592), (.444, .652), (.386, .686), (.308, .696), (.228, .677), (.150, .645), (.070, .604)]
WIDTH = [.030, .034, .045, .060, .072, .077, .073, .064, .054, .045, .037, .032]
THICK = .019


def arch_at(t):
    """The arch's middle line at t (0 foot .. 1 crown): r, z, half width, the outward way (r, z)."""
    pts = [(r, z, w) for (r, z), w in zip(ARCH, WIDTH)]
    n = 200
    c = spline(pts, n)
    i = min(n - 1, max(1, int(t * n)))
    d = c[i + 1] - c[i - 1]
    q = Vector((d.y, -d.x)).normalized()
    return c[i], q


def arch(b, a, q):
    n = q["arch"]
    pts = spline([(r, z, w) for (r, z), w in zip(ARCH, WIDTH)], n)
    side = Vector((-math.sin(math.radians(a)), math.cos(math.radians(a)), 0))
    out = Vector((math.cos(math.radians(a)), math.sin(math.radians(a)), 0))
    rings = []
    for i, p in enumerate(pts):
        d = pts[min(n, i + 1)] - pts[max(0, i - 1)]
        nr = Vector((d.y, -d.x)).normalized()
        w, t, c = p.z, THICK, .010
        # a strap with a raised rim along each edge
        h = t + .0065
        sec = [(-w + c, -t), (w - c, -t), (w - c * .3, -t + c * .3), (w, -t + c), (w, h - .006), (w - .004, h), (w - .011, h), (w - .016, t)]
        sec += [(-x, y) for x, y in sec[:1:-1]]
        o = out * p.x + Vector((0, 0, p.y))
        rings.append([b._v(o + side * s + (out * nr.x + Vector((0, 0, nr.y))) * h) for s, h in sec])
    m = len(rings[0])
    run = 0.0
    for i in range(n):
        nx = run + (Vector(pts[i + 1][:2]) - Vector(pts[i][:2])).length
        for j in range(m):
            h = (j + 1) % m
            b.face([rings[i][j], rings[i][h], rings[i + 1][h], rings[i + 1][j]], GOLD, [(run, j * .02), (run, j * .02 + .02), (nx, j * .02 + .02), (nx, j * .02)])
        run = nx
    b.face(rings[0], GOLD)
    b.face(rings[-1][::-1], GOLD)


def pearls(b, a, q):
    out = Vector((math.cos(math.radians(a)), math.sin(math.radians(a)), 0))
    for t, r in ((.27, .018), (.365, .020), (.46, .0215), (.555, .0215), (.65, .020), (.74, .018)):
        p, nr = arch_at(t)
        way = out * nr.x + Vector((0, 0, nr.y))
        with b.at(k.axis_z(out * p.x + Vector((0, 0, p.y)) + way * (THICK + .001), way)):
            bezel(b, r, q["bezel"], .008, 1.30)
            n = q["ball"] // 2
            b.lathe([(r * math.cos(math.radians(t)), .007 + r * math.sin(math.radians(t))) for t in [-12 + 102 * i / n for i in range(n)]] + [(0, .007 + r)], "pearl", q["ball"] + 2)


def strip(b, rows, t, full, s=GOLD):
    """A leaf standing in u (across), v (up), w (out): rows [(v, half width)], a ridge down its middle."""
    rings = []
    sec = [(-.9, -1), (-1, -.45), (-.97, .15), (-.74, .82), (-.38, 1.16), (0, 1.34)] if full else [(-.9, -1), (-1, -.3), (0, 1.34)]
    sec += [(-u, w) for u, w in sec[-2::-1]]
    for v, h in rows:
        g = min(1, h / .024)
        rings.append([b._v((u * h, v, w * t * (g if w > 0 else 1))) for u, w in sec])
    m = len(rings[0])
    for i in range(len(rings) - 1):
        for j in range(m):
            b.face([rings[i][j], rings[i][(j + 1) % m], rings[i + 1][(j + 1) % m], rings[i + 1][j]], s)
    b.face(rings[0][::-1], s)
    b.face(rings[-1], s)


def lily(b, a, size, q, R=.459, foot=.226):
    """A gold lily standing on the band's upper rim at angle a, bent round it."""
    b.bm.verts.ensure_lookup_table()
    n0 = len(b.bm.verts)
    n = q["lily"]
    strip(b, [tuple(p) for p in spline([(.010, .056), (.018, .046), (.032, .031), (.055, .022), (.085, .021)], max(4, n // 2))], .019, q["full"])
    strip(b, [tuple(p) for p in spline([(.066, .018), (.090, .030), (.118, .050), (.143, .060), (.168, .055), (.196, .037), (.224, .015), (.246, .003)], n)], .023, q["full"])
    for sg in (-1, 1):
        c = spline([(.010, .050, .014), (.024, .086, .020), (.050, .112, .025), (.084, .116, .0285), (.112, .097, .029), (.121, .067, .0265), (.109, .044, .0215), (.091, .040, .014), (.081, .046, .003)], n + 6)
        b.tube([(sg * p.x, p.y, .002) for p in c], [max(.0015, p.z) for p in c], GOLD, q["tube"])
    b.bm.verts.ensure_lookup_table()
    for v in b.bm.verts[n0:]:
        u, h, w = v.co * size
        v.co = polar(a + math.degrees(u / R), R + w - .10 * max(0, h - .10), foot + h)
    with b.at(k.axis_z(polar(a, R + .021 * size, foot + .058 * size), polar(a, 1, .08) )):
        bezel(b, .0165 * size, 10 if q["full"] else 5, .011 * size, 1.45)
        b.gem((0, 0, .006 * size), .0165 * size, "ruby", n=6 if q["full"] else 4)


def stones(b, q):
    for i in range(13):
        a = FRONT + 360 / 13 * i
        way = polar(a, 1, 0)
        if i == 0:
            with b.at(k.along(polar(a, .455, .125), (1, 0, 0), up=(0, -1, 0))):       # local x across, y up the band, z out
                lozenge(b)
            continue
        with b.at(k.axis_z(polar(a, .437, .125), way)):
            bezel(b, .0465, q["bezel"], .018, 1.36)
        b.gem(polar(a, .4465, .125), .046, "sapphire" if i % 2 else "emerald", n=8 if q["full"] else 6, up=way, h=1.05)


def lozenge(b):
    hx, hy = .090, .104
    def at(f, z):
        return [b._v((x * hx * f, y * hy * f, z)) for x, y in ((1, 0), (0, 1), (-1, 0), (0, -1))]
    rows = [at(1.03, -.05), at(1.0, .018), at(.93, .030), at(.80, .030), at(.75, .018), at(.75, -.02)]
    for r0, r1 in zip(rows, rows[1:]):
        for i in range(4):
            b.face([r0[i], r0[(i + 1) % 4], r1[(i + 1) % 4], r1[i]], GOLD, None, True)
    pts = [(x * hx * f, y * hy * f, z) for f, z in ((.765, .014), (.765, .006), (.52, .040)) for x, y in ((1, 0), (0, 1), (-1, 0), (0, -1))]
    b.hull(pts + [(0, 0, -.01)], "ruby")


def top(b, q):
    """Collar, orb and cross."""
    s = q["ball"] * 2
    orb = [(.067 * math.sin(math.radians(t)), .742 - .062 * math.cos(math.radians(t))) for t in range(30, 151, 12 if q["full"] else 30)]
    b.lathe([(.076, .584), (.088, .598), (.088, .632), (.074, .642), (.074, .668), (.080, .672), (.080, .684), (.074, .690), (.052, .691), (.034, .690)] + orb + [(.033, .800), (.030, .808)], GOLD, s, (True, True))
    arm = [(.022, .032), (.0235, .050), (.030, .070), (.043, .086)]
    arm = ([tuple(p) for p in spline(arm, 5)] if q["full"] else [arm[0], arm[3]]) + [(.043, .093), (.037, .097)]
    line = []
    for i in range(4):
        m = Matrix.Rotation(math.radians(-90 * i), 2)
        one = arm if i != 2 else [(.022 + .007 * (j / len(arm)) ** 2, .032 + .030 * j / (len(arm) - 1)) for j in range(len(arm))]            # the lower one is short: it stands on the orb
        line += [tuple(m @ Vector(p)) for p in [(-x, y) for x, y in one] + [(x, y) for x, y in one[::-1]]]
    with b.at(k.move(0, 0, .852) @ k.rot(90, "X")):
        cushioned(b, line, .029, len(arm), q["full"])
        for m in (k.move(0, 0, .027), k.rot(180, "Y") @ k.move(0, 0, .027)):
            with b.at(m):
                bezel(b, .023, q["bezel"], .011, 1.40)
                b.gem((0, 0, .006), .0228, "ruby", n=8 if q["full"] else 6)


def cushioned(b, line, h, m, full):
    """A plate h thick each way whose edges round over in steps (insets along the outline's own corners). The outline is
    four arms of 2 m points, up one side and down the other; the flat faces are laid arm by arm (one big face folds)."""
    n = len(line)
    P = [Vector(p) for p in line]
    if sum(P[i].cross(P[(i + 1) % n]) for i in range(n)) < 0:
        P.reverse()
    way = []
    for i in range(n):
        d0, d1 = (P[i] - P[i - 1]).normalized(), (P[(i + 1) % n] - P[i]).normalized()
        w = Vector((-d0.y - d1.y, d0.x + d1.x)).normalized()
        way.append(w / max(.6, w.dot(Vector((-d0.y, d0.x)))))
    steps = [(.013, 1.0), (.0055, .90), (.0012, .72), (0, .48)] if full else [(.008, 1.0), (0, .55)]
    rings = [[b._v((*(p + w * o), sg * z * h)) for p, w in zip(P, way)] for sg, st in ((-1, steps), (1, steps[::-1])) for o, z in st]
    for r0, r1 in zip(rings, rings[1:]):
        for i in range(n):
            b.face([r0[i], r0[(i + 1) % n], r1[(i + 1) % n], r1[i]], GOLD)
    for ring in (rings[0][::-1], rings[-1]):
        for a in range(4):
            for j in range(m - 1):
                b.face([ring[a * 2 * m + i] for i in (j, j + 1, 2 * m - 2 - j, 2 * m - 1 - j)], GOLD)
        b.face([ring[a * 2 * m + i] for a in range(4) for i in (0, 2 * m - 1)], GOLD)


def crown(q=FINE):
    b = k.B()
    band(b, q)
    velvet(b, q)
    for a in ARCHES:
        arch(b, FRONT + a, q)
        pearls(b, FRONT + a, q)
    for i in range(10):
        lily(b, FRONT + 36 * i, .72 if i else 1.0, q, .461 if i else .459)
    stones(b, q)
    top(b, q)
    for v in b.bm.verts:
        v.co *= WIDE
    return b


if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1]
    if out == "unity":
        import jw_export as x
        x.pg.ROOT = k.ROOT
        for far in (False, True):
            for o in list(bpy.data.objects):
                bpy.data.objects.remove(o)
            ob = bpy.data.objects.new("tmp", x.triangulated(crown(FAR if far else FINE).finish("JW_Crown" + ("_far" if far else ""))))
            bpy.context.scene.collection.objects.link(ob)
            ob.matrix_world = Matrix.Translation(SEAT) @ Matrix.Rotation(math.radians(TURN), 4, "Z")
            x.write("Static", "JW_Crown", [(ob, "crown")], far)
        sys.exit()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    ob = crown().object("JW_Crown")
    far = crown(FAR).object("JW_Crown_far")
    far.hide_render = True
    k.preview_materials()
    v = bpy.data.materials["JW | " + VELVET].node_tree                  # cloth: no grey sheen over the red (Unity: reflections off)
    next(n for n in v.nodes if n.type == "BSDF_PRINCIPLED").inputs["Specular IOR Level"].default_value = 0
    for g in ("ruby", "sapphire", "emerald"):                           # the light inside a cut stone, which JewelGem.shader draws in the game
        nt = bpy.data.materials["JW | " + g].node_tree
        n = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        nt.links.new(n.inputs["Base Color"].links[0].from_socket, n.inputs["Emission Color"])
        n.inputs["Emission Strength"].default_value = .9
    for o in (ob, far):
        print("CROWN", o.name, k.tri_count(o.data), [round(v, 3) for v in o.dimensions], [m.name for m in o.data.materials])
    bpy.ops.wm.save_as_mainfile(filepath=out)
