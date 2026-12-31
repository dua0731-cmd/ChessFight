# Sword Fight, the rook's third skill 성채검 (R1229, SwordVariant.Trio): the keep that is built round his sword, part by
# part. Made after the design of his own sword (Resources/SwordFightSwords/Rook: a castle's battlements for a guard, a steel
# blade with a fuller, a spearhead): two round towers, a gatehouse on either face, four courses of wall in halves with a
# steel edge, a gold band over each joint, the spearhead. Standing up along +Z (the blade), wide along X, thick along Y, the
# hand at the origin; metres; the point 4.45 m up.
#
#   blender -b --factory-startup -P Tools/make-sword-keep.py -- <out folder> [preview folder]
#
# Writes RookKeep.fbx (an object a part, each with its own middle for its origin) and the pictures all of them share:
# RookKeep_White.png, RookKeep_Black.png (colour; alpha the order it burns in and away), RookKeep_MetalSmooth.png (R metal, A smooth), RookKeep_Normal.png.
# UV 0: the pictures. UV 1: x how far up the blade (m), y how much of the inner light shows there (1 a window or an inlay,
# 0.6 the mortar behind the stones, 0 none) - ChessFight/Sword Keep reads it.
import bpy, bmesh, sys, math, random, time
from mathutils import Vector, Matrix

args = sys.argv[sys.argv.index('--') + 1:]
OUT = args[0]
PREVIEW = args[1] if len(args) > 1 else None
SIZE = 2048
STONE, MORTAR, GOLD, STEEL, GLOW = range(5)
LIGHT = {STONE: 0.0, MORTAR: 0.6, GOLD: 0.0, STEEL: 0.0, GLOW: 1.0}
random.seed(7)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
began = time.time()


def note(what):
    print('== %5.1f s %s' % (time.time() - began, what), flush=True)


class Part:
    """Shapes gathered into one mesh."""
    def __init__(self, name):
        self.name, self.bm = name, bmesh.new()
        self.shade = self.bm.verts.layers.float.new('shade')   # each stone its own shade

    def add(self, bm, mat, bevel=0.0, shade=None, segments=1):
        if bevel > 0:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, offset_type='OFFSET', segments=segments, profile=0.5, affect='EDGES', clamp_overlap=True)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        s = random.random() if shade is None else shade
        new = {}
        for v in bm.verts:
            n = self.bm.verts.new(v.co)
            n[self.shade] = s
            new[v] = n
        for f in bm.faces:
            try:
                g = self.bm.faces.new([new[v] for v in f.verts])
                g.material_index = mat
            except ValueError:
                pass
        bm.free()

    def hexa(self, corners, mat, bevel=0.0, shade=None):
        """Eight corners: the four below going round, then the four above."""
        bm = bmesh.new()
        v = [bm.verts.new(c) for c in corners]
        for q in ((0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)):
            bm.faces.new([v[i] for i in q])
        self.add(bm, mat, bevel, shade)

    def box(self, x0, x1, y0, y1, z0, z1, mat, bevel=0.0, shade=None):
        self.hexa([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], mat, bevel, shade)

    def poly(self, bottom, top, mat, bevel=0.0, shade=None):
        """A solid between two outlines with as many points."""
        bm = bmesh.new()
        a, b = [bm.verts.new(p) for p in bottom], [bm.verts.new(p) for p in top]
        n = len(a)
        bm.faces.new(a)
        bm.faces.new(list(reversed(b)))
        for i in range(n):
            bm.faces.new([a[i], b[i], b[(i + 1) % n], a[(i + 1) % n]])
        self.add(bm, mat, bevel, shade)

    def arc(self, cx, a0, a1, r0, r1, z0, z1, mat, bevel=0.0, steps=2, shade=None):
        """A stone of a round tower: from angle a0 to a1, between two radii."""
        angles = [a0 + (a1 - a0) * i / steps for i in range(steps + 1)]
        def ring(z):
            return [(cx + math.cos(a) * r0, math.sin(a) * r0, z) for a in angles] + [(cx + math.cos(a) * r1, math.sin(a) * r1, z) for a in reversed(angles)]
        self.poly(ring(z0), ring(z1), mat, bevel, shade)

    def drum(self, cx, r0, r1, z0, z1, mat, bevel=0.0, sides=20, shade=None):
        """A round slab, r0 wide below and r1 above."""
        def ring(z, r):
            return [(cx + math.cos(i * math.tau / sides) * r, math.sin(i * math.tau / sides) * r, z) for i in range(sides)]
        self.poly(ring(z0, r0), ring(z1, r1), mat, bevel, shade)

    def finish(self):
        me = bpy.data.meshes.new(self.name)
        self.bm.normal_update()
        self.bm.to_mesh(me)
        self.bm.free()
        for m in MATS:
            me.materials.append(m)
        for p in me.polygons:
            p.use_smooth = True
        me.set_sharp_from_angle(angle=math.radians(38))
        ob = bpy.data.objects.new(self.name, me)
        scene.collection.objects.link(ob)
        return ob


def wob(k):
    return random.uniform(-k, k)


MATS = [bpy.data.materials.new(n) for n in ('Stone', 'Mortar', 'Gold', 'Steel', 'Glow')]


# ------------------------------------------------------------------ the parts

def tower(name, cx):
    p = Part(name)
    z0, row, rows, R = 0.10, 0.085, 6, 0.175
    p.drum(cx, 0.05, R - 0.012, -0.07, z0, STONE, 0.012)                       # hung from the wall: a cone below
    p.drum(cx, 0.03, 0.035, -0.115, -0.06, GOLD, 0.008, 10)
    p.drum(cx, R + 0.016, R + 0.016, z0 - 0.012, z0 + 0.022, GOLD, 0.007)
    p.drum(cx, R - 0.014, R - 0.014, z0, z0 + rows * row, MORTAR)
    for j in range(rows):
        n = 9
        for i in range(n):
            a = (i + (0.5 if j % 2 else 0.0)) * math.tau / n
            half = math.tau / n / 2 - 0.028
            # A window toward either face, two rows high.
            if j in (2, 3) and any(abs(math.atan2(math.sin(a - w), math.cos(a - w))) < 0.30 for w in (math.pi / 2, -math.pi / 2)):
                continue
            p.arc(cx, a - half, a + half, R - 0.05, R + wob(0.006), z0 + j * row + 0.005, z0 + (j + 1) * row - 0.005, STONE, 0.009)
    for s in (1, -1):
        zc = z0 + 3 * row
        def y(d): return sorted((s * 0.10, s * d))
        for x0, x1 in ((-0.052, -0.022), (0.022, 0.052)):
            p.box(cx + x0, cx + x1, *y(R + 0.012), zc - 0.095, zc + 0.085, GOLD, 0.006)
        p.box(cx - 0.052, cx + 0.052, *y(R + 0.014), zc + 0.075, zc + 0.103, GOLD, 0.006)
        p.box(cx - 0.024, cx + 0.024, *y(R - 0.008), zc - 0.09, zc + 0.08, GLOW)
    top = z0 + rows * row
    for k in range(3):                                                          # the corbels stepping out
        p.drum(cx, R - 0.004 + k * 0.017, R + 0.013 + k * 0.017, top + k * 0.022, top + (k + 1) * 0.022, STONE if k != 1 else GOLD, 0.005)
    deck = top + 0.066
    p.drum(cx, R + 0.045, R + 0.045, deck, deck + 0.05, STONE, 0.008)
    p.drum(cx, R - 0.03, R - 0.03, deck + 0.05, deck + 0.058, GLOW)            # light standing in the crown
    n = 7
    for i in range(n):
        a = i * math.tau / n
        half = math.tau / n / 2 * 0.60
        p.arc(cx, a - half, a + half, R - 0.014, R + 0.046, deck + 0.045, deck + 0.145, STONE, 0.010)
    # The wall to the gatehouse.
    side = 1 if cx > 0 else -1
    xa, xb = 0.20, abs(cx) - R + 0.03
    def span(a, b): return sorted((side * a, side * b))
    p.box(*span(xa, xb), -0.082, 0.082, 0.16, 0.47, MORTAR)
    for j in range(4):
        cut = [xa, xa + (0.06 if j % 2 else 0.11), xb]
        for a, b in zip(cut, cut[1:]):
            t = 0.096 + wob(0.005)
            p.box(*span(a + 0.004, b - 0.004), -t, t, 0.155 + j * 0.08 + 0.004, 0.155 + (j + 1) * 0.08 - 0.004, STONE, 0.009)
    p.box(*span(xa, xb), -0.112, 0.112, 0.472, 0.505, GOLD, 0.007)
    for a in (xa + 0.020, xa + 0.115):
        p.box(*span(a, a + 0.060), -0.10, 0.10, 0.50, 0.585, STONE, 0.010)
    return p.finish()


def gate(name):
    """The gatehouse on the +Y face: an arched gate with the light behind its bars, battlements, a buttress on each side."""
    p = Part(name)
    y0, y1 = 0.105, 0.205
    p.box(-0.185, 0.185, y0 - 0.055, y1 - 0.052, 0.075, 0.70, MORTAR)
    rows, row, z0 = 7, 0.088, 0.08
    for j in range(rows):
        za, zb = z0 + j * row, z0 + (j + 1) * row
        cuts = [-0.19, -0.085, 0.0, 0.085, 0.19] if j % 2 else [-0.19, -0.125, -0.04, 0.045, 0.125, 0.19]
        # The gate's opening: straight sides, a round head.
        mid = (za + zb) / 2
        open_half = 0.10 if mid < 0.36 else math.sqrt(max(0.0, 0.11 ** 2 - (mid - 0.36) ** 2)) if mid < 0.46 else 0.0
        for a, b in zip(cuts, cuts[1:]):
            if open_half > 0:
                if b > 0 and a < open_half: a = open_half
                if a < 0 and b > -open_half: b = -open_half
                if b - a < 0.02: continue
            p.box(a + 0.004, b - 0.004, y0 - 0.03, y1 + wob(0.006), za + 0.004, zb - 0.004, STONE, 0.009)
    p.box(-0.10, 0.10, y0 - 0.03, y1 - 0.048, 0.09, 0.47, GLOW)
    for x in (-0.056, 0.0, 0.056):                                              # the portcullis
        p.box(x - 0.008, x + 0.008, y1 - 0.045, y1 - 0.022, 0.09, 0.46, GOLD, 0.003)
    for z in (0.17, 0.26, 0.35):
        p.box(-0.10, 0.10, y1 - 0.042, y1 - 0.025, z - 0.008, z + 0.008, GOLD, 0.003)
    n = 9                                                                       # its arch, stone by stone
    for i in range(n):
        a0, a1 = math.pi * i / n + 0.02, math.pi * (i + 1) / n - 0.02
        r0, r1 = 0.088, 0.130 if i != n // 2 else 0.152
        def at(a, r, y): return (math.cos(a) * r, y, 0.36 + math.sin(a) * r)
        f = y1 + 0.022
        p.hexa([at(a0, r0, y0), at(a0, r1, y0), at(a0, r1, f), at(a0, r0, f), at(a1, r0, y0), at(a1, r1, y0), at(a1, r1, f), at(a1, r0, f)],
               GOLD if i == n // 2 else STONE, 0.006)
    for s in (-1, 1):
        a, b = sorted((s * 0.165, s * 0.225))
        p.hexa([(a, y0 - 0.03, 0.03), (b, y0 - 0.03, 0.03), (b, y1 + 0.045, 0.03), (a, y1 + 0.045, 0.03),
                (a, y0 - 0.03, 0.62), (b, y0 - 0.03, 0.62), (b, y1 + 0.02, 0.62), (a, y1 + 0.02, 0.62)], STONE, 0.011)
        p.box(a - 0.008, b + 0.008, y0 - 0.03, y1 + 0.052, 0.60, 0.635, GOLD, 0.006)
        mx, my, e = (a + b) / 2, (y0 + y1 + 0.03) / 2, 0.006                    # a spire on it
        p.hexa([(a, y0, 0.635), (b, y0, 0.635), (b, y1 + 0.03, 0.635), (a, y1 + 0.03, 0.635),
                (mx - e, my - e, 0.80), (mx + e, my - e, 0.80), (mx + e, my + e, 0.80), (mx - e, my + e, 0.80)], STEEL, 0.004)
    p.box(-0.165, 0.165, y0 - 0.03, y1 + 0.028, 0.692, 0.722, GOLD, 0.007)
    for x in (-0.118, 0.0, 0.118):
        p.box(x - 0.036, x + 0.036, y0 - 0.01, y1 + 0.022, 0.718, 0.80, STONE, 0.010)
    p.box(-0.225, 0.225, y0 - 0.055, y1 + 0.02, 0.028, 0.078, GOLD, 0.009)
    return p.finish()


COURSES = [(0.70, 1.40, 0.465), (1.40, 2.10, 0.430), (2.10, 2.80, 0.395), (2.80, 3.48, 0.360)]


def half(name, z0, z1, wide):
    """One half (x > 0) of a course of the blade: the stones, a gold rail on either side of them, the steel edge."""
    p = Part(name)
    inner, stone = 0.062, wide - 0.180
    gap = 0.012
    a, b = z0 + gap, z1 - gap
    p.box(inner + 0.004, stone, -0.066, 0.066, a + 0.006, b - 0.006, MORTAR)
    p.box(inner - 0.016, inner + 0.020, -0.098, 0.098, a, b, GOLD, 0.008)       # along the fuller
    for s in (-1, 1):                                                           # its lit lip
        p.box(inner - 0.004, inner + 0.008, *sorted((s * 0.094, s * 0.1005)), a + 0.05, b - 0.05, GLOW)
    rows = 6
    row = (b - a) / rows
    lo, hi = inner + 0.024, stone
    for j in range(rows):
        za, zb = a + j * row + 0.004, a + (j + 1) * row - 0.004
        cut = lo + (hi - lo) * (0.36 if j % 2 else 0.64)
        for x0, x1 in ((lo, cut - 0.004), (cut + 0.004, hi)):
            t = 0.083 + wob(0.006)
            p.box(x0, x1, -t, t, za, zb, STONE, 0.010)
            if j == 3 and x1 - x0 > (hi - lo) * 0.5:
                xm = (x0 + x1) / 2
                for s in (-1, 1):                                               # an arrow slit on either face
                    p.box(xm - 0.012, xm + 0.012, *sorted((s * (t - 0.02), s * (t + 0.004))), za + 0.006, zb - 0.010, GLOW)
                    y = sorted((s * (t - 0.02), s * (t + 0.012)))
                    p.box(xm - 0.034, xm + 0.034, *y, zb - 0.014, zb + 0.004, GOLD, 0.004)
                    p.box(xm - 0.034, xm + 0.034, *y, za - 0.004, za + 0.012, GOLD, 0.004)
    # The rail the edge sits in, and the edge: two teeth a course, a nick between them.
    p.box(stone - 0.006, stone + 0.026, -0.090, 0.090, a, b, GOLD, 0.008)
    m = (a + b) / 2
    for e0, e1 in ((a, m - 0.012), (m + 0.012, b)):
        x0, x1, t = stone + 0.018, wide, 0.060
        ca, cb = 0.055, 0.020
        bm = bmesh.new()
        v = [bm.verts.new(q) for q in ((x0, -t, e0), (x0, t, e0), (x1, 0, e0 + ca), (x0, -t, e1), (x0, t, e1), (x1, 0, e1 - cb))]
        for f in ((0, 2, 1), (3, 4, 5), (0, 1, 4, 3), (1, 2, 5, 4), (2, 0, 3, 5)):
            bm.faces.new([v[i] for i in f])
        p.add(bm, STEEL, 0.005)
    for z in (a + 0.06, m, b - 0.06):                                           # studs on the rail
        for s in (-1, 1):
            def ring(r, y): return [(stone + 0.010 + math.cos(i * math.tau / 8) * r, s * y, z + math.sin(i * math.tau / 8) * r) for i in range(8)]
            p.poly(ring(0.013, 0.088), ring(0.007, 0.101), GOLD)
    return p.finish()


def band(name, z, wide):
    """A gold band over a joint: straight sides, corners cut, a lit stone on each face, a tooth out to either side."""
    p = Part(name)
    w, t, h, c = wide - 0.145, 0.128, 0.052, 0.045
    ring = [(w, -t + c), (w, t - c), (w - c, t), (-w + c, t), (-w, t - c), (-w, -t + c), (-w + c, -t), (w - c, -t)]
    inn = [(x * (1 - 0.034 / w), y * (1 - 0.034 / t)) for x, y in ring]
    n = len(ring)
    for i in range(n):
        j = (i + 1) % n
        p.hexa([(*inn[i], z - h), (*ring[i], z - h), (*ring[j], z - h), (*inn[j], z - h), (*inn[i], z + h), (*ring[i], z + h), (*ring[j], z + h), (*inn[j], z + h)], GOLD, 0.006, 0.5)
    for s in (-1, 1):
        for k, mat, d in ((1.0, GOLD, 0.018), (0.68, GLOW, 0.024)):
            r = 0.062 * k
            pts = [(r, 0), (0, r * 1.25), (-r, 0), (0, -r * 1.25)]
            p.poly([(x, s * (t - 0.01), z + q) for x, q in pts], [(x * 0.8, s * (t + d), z + q * 0.8) for x, q in pts], mat, 0.004 if mat == GOLD else 0.0)
        near, far = s * (w - 0.01), s * (w + 0.075)
        p.hexa([(near, -0.045, z - 0.036), (far, -0.032, z - 0.026), (far, 0.032, z - 0.026), (near, 0.045, z - 0.036),
                (near, -0.045, z + 0.036), (far, -0.032, z + 0.026), (far, 0.032, z + 0.026), (near, 0.045, z + 0.036)], STONE, 0.009)
    return p.finish()


def tip(name):
    """The spearhead: a rook's crown for a socket, a steel head with a lit fuller."""
    p = Part(name)
    z = 3.48
    p.box(-0.235, 0.235, -0.112, 0.112, z + 0.006, z + 0.05, GOLD, 0.010)
    p.box(-0.205, 0.205, -0.10, 0.10, z + 0.05, z + 0.14, STONE, 0.010)
    p.box(-0.225, 0.225, -0.118, 0.118, z + 0.13, z + 0.165, GOLD, 0.008)
    for x in (-0.175, -0.0585, 0.0585, 0.175):
        for s in (-1, 1):
            p.box(x - 0.036, x + 0.036, *sorted((s * 0.066, s * 0.116)), z + 0.16, z + 0.235, STONE, 0.009)
    base, shoulder, point = z + 0.12, z + 0.30, 4.45
    knee = shoulder + 0.30
    t = 0.088
    for s in (-1, 1):
        for q in (-1, 1):
            # From the ridge to the edge: in under the shoulder, out to the barb, up to the point.
            at = [(0, q * t, base), (0, q * t * 0.86, knee), (0, 0, point), (s * 0.265, 0, shoulder + 0.15), (s * 0.43, 0, shoulder - 0.075), (s * 0.17, 0, base)]
            v = [p.bm.verts.new(c) for c in at]
            for w in v: w[p.shade] = 0.5
            for f in ((0, 1, 4, 5), (1, 3, 4), (1, 2, 3)):
                g = p.bm.faces.new([v[i] for i in f])
                g.normal_update()
                if g.normal.y * q < 0: g.normal_flip()
                g.material_index = STEEL
    # The fuller: gold lips, the light between them, on both faces.
    def ridge(zz):
        return t + (t * 0.86 - t) * (zz - base) / (knee - base) if zz <= knee else t * 0.86 * (point - zz) / (point - knee)
    for q in (-1, 1):
        def lay(x, up, mat, za, zb):
            pts = [(-x, q * (ridge(za) + up), za), (x, q * (ridge(za) + up), za), (x * 0.6, q * (ridge(zb) + up), zb), (-x * 0.6, q * (ridge(zb) + up), zb)]
            p.poly([(a, b - q * 0.03, c) for a, b, c in pts], pts, mat)
        for za, zb in ((z + 0.24, knee - 0.01), (knee + 0.01, 4.17)):
            lay(0.030, 0.004, GOLD, za, zb)
            lay(0.015, 0.009, GLOW, za + 0.01, zb - 0.02)
    return p.finish()


# ------------------------------------------------------------------ the materials (what is baked)

COL = {   # White team: ivory stone, bright steel. Black team: near black stone, gold that stands out (their own swords' colours).
    'White': {STONE: ((0.62, 0.54, 0.42), (0.78, 0.71, 0.58)), MORTAR: ((0.20, 0.15, 0.10),) * 2, GOLD: ((0.74, 0.49, 0.17), (0.80, 0.55, 0.21)), STEEL: ((0.60, 0.64, 0.70), (0.66, 0.70, 0.76)), GLOW: ((0.9, 0.62, 0.3),) * 2},
    'Black': {STONE: ((0.035, 0.036, 0.042), (0.075, 0.074, 0.082)), MORTAR: ((0.012, 0.010, 0.010),) * 2, GOLD: ((0.60, 0.37, 0.09), (0.68, 0.44, 0.13)), STEEL: ((0.13, 0.14, 0.16), (0.17, 0.18, 0.21)), GLOW: ((0.9, 0.62, 0.3),) * 2},
}
METAL = {STONE: 0.0, MORTAR: 0.0, GOLD: 0.9, STEEL: 0.9, GLOW: 0.0}
SMOOTH = {STONE: 0.30, MORTAR: 0.08, GOLD: 0.56, STEEL: 0.62, GLOW: 0.3}


def nodes(mat, k, what, team, image):
    """The material as one bake wants it: an emission of the thing baked, or a bumped surface for the normals."""
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    N, L = nt.nodes.new, nt.links.new
    out = N('ShaderNodeOutputMaterial')
    tex = N('ShaderNodeTexImage'); tex.image = image; nt.nodes.active = tex
    geo = N('ShaderNodeTexCoord')
    noise = N('ShaderNodeTexNoise'); noise.inputs['Scale'].default_value = 26 if k in (STONE, MORTAR) else 60; noise.inputs['Detail'].default_value = 7
    L(geo.outputs['Object'], noise.inputs['Vector'])
    if what == 'normal':
        bump = N('ShaderNodeBump')
        bump.inputs['Strength'].default_value = {STONE: 0.45, MORTAR: 0.6, GOLD: 0.06, STEEL: 0.05, GLOW: 0.0}[k]
        bump.inputs['Distance'].default_value = 0.006
        L(noise.outputs[0], bump.inputs['Height'])
        b = N('ShaderNodeBsdfDiffuse')
        L(bump.outputs[0], b.inputs['Normal'])
        L(b.outputs[0], out.inputs[0])
        return
    em = N('ShaderNodeEmission')
    L(em.outputs[0], out.inputs[0])
    if what == 'metal':
        em.inputs[0].default_value = (METAL[k], METAL[k], METAL[k], 1)
        return
    if what == 'burn':
        noise.inputs['Scale'].default_value = 4.2; noise.inputs['Detail'].default_value = 2.5
        rng = N('ShaderNodeMapRange'); rng.inputs[1].default_value = 0.30; rng.inputs[2].default_value = 0.70; rng.inputs[3].default_value = 0.02; rng.inputs[4].default_value = 1.0
        L(noise.outputs[0], rng.inputs[0]); L(rng.outputs[0], em.inputs[0])
        return
    if what == 'smooth':
        ramp = N('ShaderNodeMath'); ramp.operation = 'MULTIPLY_ADD'; ramp.inputs[1].default_value = 0.16; ramp.inputs[2].default_value = SMOOTH[k] - 0.08
        L(noise.outputs[0], ramp.inputs[0])
        L(ramp.outputs[0], em.inputs[0])
        return
    lo, hi = COL[team][k]
    shade = N('ShaderNodeAttribute'); shade.attribute_name = 'shade'
    mix = N('ShaderNodeMix'); mix.data_type = 'RGBA'
    mix.inputs[6].default_value = (*lo, 1); mix.inputs[7].default_value = (*hi, 1)
    L(shade.outputs[2], mix.inputs[0])
    last = mix.outputs[2]
    def times(a, fac, lo_, hi_):
        rng = N('ShaderNodeMapRange'); rng.inputs[3].default_value = lo_; rng.inputs[4].default_value = hi_
        L(fac, rng.inputs[0])
        m = N('ShaderNodeVectorMath'); m.operation = 'SCALE'
        L(a, m.inputs[0]); L(rng.outputs[0], m.inputs['Scale'])
        return m.outputs[0]
    if k != GLOW:
        big = N('ShaderNodeTexNoise'); big.inputs['Scale'].default_value = 7; big.inputs['Detail'].default_value = 5
        L(geo.outputs['Object'], big.inputs['Vector'])
        last = times(last, noise.outputs[0], 0.84, 1.14)
        last = times(last, big.outputs[0], 0.80, 1.18)
        # Dark where things meet, worn pale along the corners.
        ao = N('ShaderNodeAmbientOcclusion'); ao.inputs['Distance'].default_value = 0.09; ao.samples = 12
        last = times(last, ao.outputs[1], 0.30, 1.05)
        edge = N('ShaderNodeAmbientOcclusion'); edge.inside = True; edge.inputs['Distance'].default_value = 0.014; edge.samples = 8
        rng = N('ShaderNodeMapRange'); rng.inputs[1].default_value = 0.35; rng.inputs[2].default_value = 0.85; rng.inputs[3].default_value = 0.6; rng.inputs[4].default_value = 0.0
        L(edge.outputs[1], rng.inputs[0])
        worn = N('ShaderNodeMix'); worn.data_type = 'RGBA'
        L(last, worn.inputs[6])
        worn.inputs[7].default_value = (*[min(1.0, v * (1.35 if team == 'White' else 2.4) + 0.05) for v in hi], 1)
        L(rng.outputs[0], worn.inputs[0])
        last = worn.outputs[2]
    L(last, em.inputs[0])


# ------------------------------------------------------------------ build, unwrap, bake

one = {'tower': tower('K0_TowerR', 0.545), 'gate': gate('K1_GateF')}
for i, (z0, z1, w) in enumerate(COURSES):
    one['half%d' % i] = half('K%d_HalfR' % (i + 2), z0, z1, w)
    if i < 3:
        one['band%d' % i] = band('K%d_Band' % (i + 2), z1, (w + COURSES[i + 1][2]) / 2)
one['tip'] = tip('K6_Tip')
parts = list(one.values())
note('built, %d faces' % sum(len(o.data.polygons) for o in parts))

for ob in parts:
    me = ob.data
    me.uv_layers.new(name='UVMap')
    g = me.uv_layers.new(name='Light')
    for poly in me.polygons:
        for li in poly.loop_indices:
            g.data[li].uv = (me.vertices[me.loops[li].vertex_index].co.z, LIGHT[poly.material_index])
    me.uv_layers.active_index = 0
    me.uv_layers[0].active_render = True

bpy.ops.object.select_all(action='DESELECT')
for ob in parts: ob.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.0, area_weight=0.0, scale_to_bounds=False)
bpy.ops.uv.select_all(action='SELECT')
bpy.ops.uv.average_islands_scale()
bpy.ops.uv.pack_islands(margin=0.0010, rotate=True, shape_method='AABB', margin_method='ADD')
bpy.ops.object.mode_set(mode='OBJECT')
note('unwrapped')

scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.use_denoising = False
scene.render.bake.margin = 6
scene.view_settings.view_transform = 'Standard'

# Apart from one another while they are baked, or each would darken the next.
for i, ob in enumerate(parts): ob.location = (i * 3.0, 0, 0)


def bake(what, team=None, data=False, samples=4):
    scene.cycles.samples = samples
    img = bpy.data.images.new('%s_%s' % (what, team), SIZE, SIZE, alpha=False, float_buffer=False)
    img.colorspace_settings.name = 'Non-Color' if data else 'sRGB'
    for k, m in enumerate(MATS): nodes(m, k, what, team, img)
    if what == 'normal':
        bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT')
    else:
        bpy.ops.object.bake(type='EMIT')
    note('baked %s %s' % (what, team or ''))
    return img


import numpy as np


def pixels(img):
    a = np.empty(SIZE * SIZE * 4, dtype=np.float32)
    img.pixels.foreach_get(a)
    return a.reshape(SIZE, SIZE, 4)


def save(a, name, data, size=None):
    img = bpy.data.images.new(name, SIZE, SIZE, alpha=True, float_buffer=False)
    img.colorspace_settings.name = 'Non-Color' if data else 'sRGB'
    img.alpha_mode = 'CHANNEL_PACKED'
    img.pixels.foreach_set(a.ravel())
    img.update()
    if size: img.scale(size, size)
    img.filepath_raw = OUT + '/' + name + '.png'
    img.file_format = 'PNG'
    img.save()
    return img


burn = pixels(bake('burn', None, True, 1))[..., 0].copy()
colour = {}
for team in ('White', 'Black'):
    a = pixels(bake('colour', team, samples=6)); a[..., 3] = burn
    colour[team] = save(a, 'RookKeep_' + team, False)
metal, smooth = pixels(bake('metal', None, True, 1)), pixels(bake('smooth', None, True, 2))
ms = metal.copy(); ms[..., 3] = smooth[..., 0]
msimg = save(ms, 'RookKeep_MetalSmooth', True, 1024)
a = pixels(bake('normal', None, True)); a[..., 3] = 1
nimg = save(a, 'RookKeep_Normal', True, 1024)

# ------------------------------------------------------------------ the mirrored ones, the origins, the export

for ob in parts: ob.location = (0, 0, 0)


def copy(ob, name, mirror):
    me = ob.data.copy(); me.name = name
    n = bpy.data.objects.new(name, me)
    scene.collection.objects.link(n)
    if mirror:
        me.transform(Matrix.Diagonal((-1, 1, 1, 1)))
        me.flip_normals()
    else:
        me.transform(Matrix.Rotation(math.pi, 4, 'Z'))
    return n


parts.append(copy(one['tower'], 'K0_TowerL', True))
parts.append(copy(one['gate'], 'K1_GateB', False))
for i in range(4): parts.append(copy(one['half%d' % i], 'K%d_HalfL' % (i + 2), True))

plain = bpy.data.materials.new('RookKeep')
tris = 0
for ob in parts:
    me = ob.data
    me.materials.clear(); me.materials.append(plain)
    for p in me.polygons: p.material_index = 0
    if 'shade' in me.attributes: me.attributes.remove(me.attributes['shade'])
    lo = Vector([min(v.co[i] for v in me.vertices) for i in range(3)]); hi = Vector([max(v.co[i] for v in me.vertices) for i in range(3)])
    mid = (lo + hi) / 2
    me.transform(Matrix.Translation(-mid))
    ob.location = mid
    me.calc_loop_triangles()
    tris += len(me.loop_triangles)
    print('PART %-10s tris %5d  middle %.2f %.2f %.2f  size %.2f %.2f %.2f' % (ob.name, len(me.loop_triangles), *mid, *(hi - lo)))
print('TRIS', tris)

bpy.ops.object.select_all(action='DESELECT')
for ob in parts: ob.select_set(True)
bpy.ops.export_scene.fbx(filepath=OUT + '/RookKeep.fbx', use_selection=True, object_types={'MESH'}, mesh_smooth_type='OFF', use_mesh_modifiers=True,
                         apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, bake_anim=False, use_tspace=False)
note('exported')

# ------------------------------------------------------------------ a look at it

if PREVIEW:
    scene.render.engine = 'BLENDER_EEVEE'
    w = bpy.data.worlds.new('w'); scene.world = w; w.use_nodes = True
    w.node_tree.nodes['Background'].inputs[0].default_value = (.30, .32, .38, 1)
    for rot, e in (((50, 0, 35), 3.2), ((70, 0, 215), 0.9)):
        sun = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); sun.data.energy = e
        sun.rotation_euler = [math.radians(r) for r in rot]; scene.collection.objects.link(sun)
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); scene.collection.objects.link(cam); scene.camera = cam
    for team in ('White', 'Black'):
        plain.use_nodes = True
        nt = plain.node_tree; nt.nodes.clear()
        N, L = nt.nodes.new, nt.links.new
        out = N('ShaderNodeOutputMaterial'); b = N('ShaderNodeBsdfPrincipled'); L(b.outputs[0], out.inputs[0])
        t = N('ShaderNodeTexImage'); t.image = colour[team]; L(t.outputs[0], b.inputs['Base Color'])
        m = N('ShaderNodeTexImage'); m.image = msimg; L(m.outputs[0], b.inputs['Metallic'])
        inv = N('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1; L(m.outputs[1], inv.inputs[1]); L(inv.outputs[0], b.inputs['Roughness'])
        nn = N('ShaderNodeTexImage'); nn.image = nimg; nm = N('ShaderNodeNormalMap'); L(nn.outputs[0], nm.inputs['Color']); L(nm.outputs[0], b.inputs['Normal'])
        for name, d, at, far, res in (('whole', (0.55, -1, 0.12), (0, 0, 2.17), 7.4, (560, 1400)), ('guard', (0.5, -1, 0.35), (0, 0, 0.62), 2.5, (1100, 1000)), ('tip', (-0.6, -1, 0.1), (0, 0, 3.45), 2.8, (900, 1000))):
            d, at = Vector(d).normalized(), Vector(at)
            cam.location = at + d * far
            cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
            cam.data.angle = math.radians(42)
            scene.render.resolution_x, scene.render.resolution_y = res
            scene.render.filepath = PREVIEW + '/keep_%s_%s.png' % (team, name)
            bpy.ops.render.render(write_still=True)
    note('drawn')
