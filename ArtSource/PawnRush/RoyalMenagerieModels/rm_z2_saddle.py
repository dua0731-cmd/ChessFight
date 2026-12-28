"""The wall elephant's saddle and its five climbing ropes (R1121, 2026-12-28; the user, with a picture of the net and the red
box over the elephant's back: "이 부분 굵은 로프 줄로 5가닥으로 해서 로프 줄로 바꿔주고 블록아웃으로 된 부분 코끼리랑 자연스럽게 이어지도록 해줘").
All in the section's frame.

    blender -b --factory-startup --python rm_z2_saddle.py -- [material] [export] [carpets] [out=<folder>]
        (material: the cloth's quilted tile, RM_Saddle.mat, the slot table; export: RM_Z2_Net and RM_Z2_Saddle with their far
        halves; carpets: RM_Z6_Carpets (rm_z6_cage.py) without its blend; out: a trial into <folder>/Assets/Resources/...)

  ropes  - five laid ropes 16 cm thick from a wooden pole on the saddle's west edge to the floor, where the knotted net was;
           the held face is still the builder's box (31.55 .. 31.75, 4.4 high).
  saddle - a stuffed riding cloth instead of the builder's red box ("RM wall elephant's saddle": its collider, 4.0 x 3.3 m, top
           4.4, stays and is what is walked on). Its top lies on the box's; past the box's edges it comes down onto the
           elephant's own back and flanks (the Unity model's surface, read from RM_A_Elephant.fbx at rest) and hangs there in
           folds to a gold hem with a fringe; two girths go round the belly.
The elephant sways 5 - 8 cm as it stands, so what lies on its body goes with it: Unity binds the cloth to its back by how far a
point is from the box (RoyalMenagerieDressing.WallSaddle.cs), the top stays where it is walked on.
"""
import math, os, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh, bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
import rm_kit as k
import rm_t0_winch as w
import rm_z1_tigers as z1

ELEPHANT = os.path.join(k.ROOT, "Assets", "Resources", "RoyalMenagerie", "Animals", "RM_A_Elephant.fbx")
FEET = Vector((33.75, 58.6, -.02))              # where Dressing.Animals.cs stands it (its grey body's middle, its floor)
X0, X1, Y0, Y1, TOP = 31.7, 35.7, 57.0, 60.3, 4.4   # the walked box (RoyalMenagerieBuilder.WallElephant)
AX, AZ = 33.70, 2.75                            # the line the cloth's rounds are measured from (along y)
TIER_R = 35.93                                  # the tier's coping toward the pit (round the cage's middle (0, 54))
GAP = .050                                      # the cloth over the skin


def smooth(x):
    x = min(1.0, max(0.0, x))
    return x * x * x * (x * (6 * x - 15) + 10)


def wall_elephant():
    """The wall elephant's surface at rest where Unity stands it: (vertices, faces), Blender section frame."""
    before = set(bpy.data.objects)
    acts = set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=ELEPHANT)
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == "ARMATURE")
    arm.data.pose_position = "REST"
    bpy.context.view_layer.update()
    me = max((o for o in new if o.type == "MESH"), key=lambda o: len(o.data.vertices))
    e = me.evaluated_get(bpy.context.evaluated_depsgraph_get())
    m = e.to_mesh()
    vs = [e.matrix_world @ v.co for v in m.vertices]
    fs = [tuple(p.vertices) for p in m.polygons]
    e.to_mesh_clear()
    vs = [Vector((FEET.x - v.x, FEET.y - v.y, FEET.z + v.z)) for v in vs]       # it faces -y in its file, north here
    for o in new:
        bpy.data.objects.remove(o)
    for a in [a for a in bpy.data.actions if a not in acts]:
        bpy.data.actions.remove(a)
    return vs, fs


class Body:
    """The elephant's body as rounds about the line (AX, AZ): r(y, th), th from the top, + to the east (radians)."""
    YS = np.arange(55.6, 61.9, .05)
    THS = np.radians(np.arange(-180, 180, 3.0))

    def __init__(self):
        vs, fs = wall_elephant()
        # the trunk of its body only: no ears, legs or tail in the rounds (they would throw the cloth out)
        self.tree = BVHTree.FromPolygons(vs, fs)
        a = np.full((len(self.YS), len(self.THS)), np.nan)
        for i, y in enumerate(self.YS):
            o = Vector((AX, y, AZ))
            for j, t in enumerate(self.THS):
                d = Vector((math.sin(t), 0, math.cos(t)))
                h = self.tree.ray_cast(o, d, 2.2)
                if h[0] is not None:
                    a[i, j] = h[3]
        for j in range(a.shape[1]):                                              # holes from their neighbours along the back
            c = a[:, j]
            ok = ~np.isnan(c)
            a[:, j] = np.interp(self.YS, self.YS[ok], c[ok]) if ok.any() else 1.3
        self.raw = a.copy()
        for _ in range(3):                                                       # a cloth bridges the small hollows
            a = (np.roll(a, 1, 1) + 2 * a + np.roll(a, -1, 1)) / 4
            b = np.vstack([a[:1], a, a[-1:]])
            a = (b[:-2] + 2 * b[1:-1] + b[2:]) / 4
        self.a = np.maximum(a, self.raw - .004)

    def r(self, y, th):
        fy = min(max((y - self.YS[0]) / .05, 0), len(self.YS) - 1.001)
        ft = (th - self.THS[0]) / math.radians(3.0) % len(self.THS)
        i, j = int(fy), int(ft)
        u, v = fy - i, ft - j
        j1 = (j + 1) % len(self.THS)
        a = self.a
        return (a[i, j] * (1 - u) + a[i + 1, j] * u) * (1 - v) + (a[i, j1] * (1 - u) + a[i + 1, j1] * u) * v


# ------------------------------------------------------------------ the five ropes

ROPE_R = .08
POLE = (31.60, 4.245, .065)                     # x, z, radius: against the saddle's west side, the ropes on it 6 cm over the walked top
HANG_X = 31.515                                 # the ropes' line, its thickness round the held face (31.55)


def rope_ys():
    ys = sorted(k.blender_matrix(n).to_translation().y for n in k.dump()["nodes"] if n["name"] == "RM net's rope")
    a, b = ys[0] + .02, ys[-1] - .02
    return [a + (b - a) * i / 4 for i in range(5)]


def _resample(pts, step):
    """Points along a Catmull-Rom curve through pts, about `step` m apart."""
    fine = []
    p = [pts[0] * 2 - pts[1]] + list(pts) + [pts[-1] * 2 - pts[-2]]
    for i in range(1, len(p) - 2):
        a, b, c, d = p[i - 1], p[i], p[i + 1], p[i + 2]
        for s in range(12):
            t = s / 12
            fine.append(.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    fine.append(pts[-1].copy())
    out, left = [fine[0]], step
    for a, b in zip(fine, fine[1:]):
        l = (b - a).length
        while l >= left:
            a = a + (b - a) * (left / l)
            out.append(a.copy())
            l -= left
            left = step
        left -= l
    return out


def ropes(col):
    px, pz, pr = POLE
    ys = rope_ys()
    parts = []
    # the pole: honey wood, a turned knob at each end
    y0, y1 = ys[0] - .42, ys[-1] + .42
    parts.append(w._rod("RM net bar", col, "wood", Vector((px, y0, pz)), Vector((px, y1, pz)), pr, 20))
    for y, s in ((y0, -1), (y1, 1)):
        parts.append(w._ball("RM net bar end", col, "gold", Vector((px, y + s * .035, pz)), .098, 16))
        parts.append(w._rod("RM net bar ferrule", col, "gold", Vector((px, y - s * .10, pz)), Vector((px, y - s * .03, pz)), pr + .012, 20))
    R = pr + ROPE_R * .92
    for n, y in enumerate(ys):
        # round the pole twice, over it from the saddle's side, then straight down: a round turn with the end tucked under it
        pts = []
        pts.append(Vector((px + R + .12, y + ROPE_R * 1.05, pz - .07)))   # the end, tucked in under the cloth
        for i in range(25):
            f = i / 24
            a = f * 3 * math.pi                                            # from the saddle's side over the top, once round, down the west
            pts.append(Vector((px + R * math.cos(a), y + ROPE_R * 1.9 * (.5 - f), pz + R * math.sin(a))))
        lean = .012 * math.sin(2.1 * n + .7)
        yy = y - ROPE_R * .95
        down = [Vector((HANG_X - .035, yy, pz - .20)), Vector((HANG_X, yy, pz - .45))]
        zs = [3.4, 2.8, 2.2, 1.6, 1.1, .74, .50, .27]
        for j, z in enumerate(zs):
            down.append(Vector((HANG_X + lean * math.sin(1.3 * j + n), yy + .016 * math.sin(.9 * j + 1.7 * n), z)))
        low = down[-1]
        line = _resample(pts + down, .042)
        parts.append(z1._laid_rope("RM net rope", col, line, ROPE_R, lay=.38, sides=6))
        # the knot at its foot, a hand over the floor, and the end below it opened out into a tuft
        z = .50
        knot = []
        s = .088
        for i in range(65):
            t = 2 * math.pi * i / 64
            cx, cy, cz = math.sin(t) + 2 * math.sin(2 * t), math.cos(t) - 2 * math.cos(2 * t), -math.sin(3 * t)
            c, d = math.cos(.9 * n), math.sin(.9 * n)
            u, v = cx * s * .52, cz * s * .80
            knot.append(Vector((low.x + u * c - v * d, low.y + u * d + v * c, z + cy * s * .55)))
        parts.append(z1._laid_rope("RM net knot", col, knot[:-1], ROPE_R * .82, lay=.34, sides=6, closed=True))
        whip = [Vector((low.x + (ROPE_R + .004) * math.cos(a), low.y + (ROPE_R + .004) * math.sin(a), .285 - .012 * a / math.pi)) for a in [2 * math.pi * i / 10 for i in range(10 * 4 + 1)]]
        parts.append(z1._tube("RM net whipping", col, "gold", whip, .012, 4))
        for i in range(15):                                                   # the frayed end: yarns spreading to the floor
            a = i * 2.399963
            q = math.sqrt((i + .5) / 15)
            o = Vector((math.cos(a), math.sin(a), 0))
            top = Vector((low.x, low.y, .29)) + o * ROPE_R * .78 * q
            tip = Vector((low.x, low.y, .035 + .03 * ((i * 7) % 5) / 5)) + o * (.055 + .125 * q)
            mid = top.lerp(tip, .55) + o * -.012
            parts.append(z1._tube("RM net tuft", col, "rope", _resample([top, mid, tip], .08), .027, 5, taper=lambda t: 1 - .45 * t))
    return parts


# ------------------------------------------------------------------ the saddle

TAPER_S, TAPER_N = .66, .24                     # how far past the box's south and north ends the cloth comes down onto the back
HEM = math.radians(103)                         # how far down the flanks it hangs


class Cloth:
    def __init__(self):
        self.body = Body()

    def east(self, y):
        """The cloth's half width to the east: up to the tier's coping."""
        return min(math.sqrt(TIER_R ** 2 - (y - 54) ** 2) - AX, 2.12)

    def point(self, y, th, over=0.0, folds=True):
        """The cloth at y, th from the top round to a flank."""
        body = self.body.r(y, th) + GAP
        side = abs(th)
        wx = self.east(min(max(y, Y0), Y1)) if th > 0 else AX - X0
        h = TOP - AZ
        # the walked box's outline with a rounded edge (r .13)
        s, c = math.sin(side), math.cos(side)
        flat = h / c if c > 1e-6 else 1e9
        wall = wx / s if s > 1e-6 else 1e9
        box = min(flat, wall)
        corner = math.atan2(wx, h)
        e = .13
        if abs(side - corner) < .25:                                            # the round of the edge
            cx, cz = wx - e, h - e
            b = cx * s + cz * c
            disc = b * b - (cx * cx + cz * cz - e * e)
            if disc > 0:
                hit = b + math.sqrt(disc)
                x, z = hit * s, hit * c
                if x > cx - 1e-6 and z > cz - 1e-6:
                    box = hit
        # below the edge it lets go of the box and swings in onto the flank
        fall = smooth((side - corner - math.radians(5)) / math.radians(34))
        box = box + (body - box) * fall
        # past the box's ends it comes down onto the back
        out = max((Y0 - y) / TAPER_S, (y - Y1) / TAPER_N, 0.0)
        lie = smooth(out)
        r = max(body, box + (body - box) * lie)
        # folds: hanging from the edge, deepest at the hem, none where it is stretched over the box
        if folds:
            hang = smooth((side - corner - math.radians(4)) / math.radians(40)) * (1 - .55 * lie)
            wave = math.sin(2 * math.pi * y / .47 + 1.1 * math.sin(1.7 * y) + (2.0 if th > 0 else 0)) * .5 + .5
            r += hang * .045 * wave ** 1.5
            # ... and where it comes down over the rump, soft ones running down with it
            slope = smooth(out * 1.5) * (1 - .4 * lie) * (1 if y < Y0 else .3)
            r += slope * .030 * (.5 + .5 * math.sin(th * 9 + .8 * math.sin(3 * th))) ** 1.5
        r += over
        x, z = AX + r * math.sin(th), AZ + r * math.cos(th)
        if x > AX and side < corner + .05:
            z = min(z, TOP + over)
        return Vector((x, y, z))


def _hem_y(th):
    """How far past the box's ends the cloth reaches at th: a little less toward the hem's corners (they are rounded)."""
    f = smooth((abs(th) - math.radians(72)) / (HEM - math.radians(72)))
    return Y0 - (TAPER_S + .06) + .42 * f ** 2, Y1 + (TAPER_N + .02) - .12 * f ** 2


def saddle(col):
    cl = Cloth()
    parts = []
    # the cloth: rounds of points closer together where it turns over the box's edge
    ths = set()
    for a in np.linspace(-1, 1, 63):
        ths.add(round(float(a) * HEM, 5))
    for y in (57.0, 58.6, 60.3):
        for wx, s in ((AX - X0, -1), (cl.east(y), 1)):
            c = math.atan2(wx, TOP - AZ)
            for d in (-.075, -.05, -.03, -.012, .006, .025, .045, .07):
                ths.add(round(s * (c + d), 5))
    ths = sorted(ths)
    ths = [t for i, t in enumerate(ths) if i == 0 or t - ths[i - 1] > .011]
    fs = np.unique(np.round(np.concatenate([np.linspace(0, .16, 12), np.linspace(.16, .885, 44), np.linspace(.885, 1, 11)]), 5))
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    grid = []
    for t in ths:
        a, b = _hem_y(t)
        grid.append([cl.point(a + (b - a) * float(f), t) for f in fs])
    rows = [[bm.verts.new(p) for p in g] for g in grid]
    under = [[bm.verts.new(cl.point(p.y, t, over=-.028)) for p in g] for t, g in zip(ths, grid)]
    n, m = len(rows), len(fs)
    # the tile's metres measured along the cloth itself from the middle of its top (down the flanks on the middle round), so the
    # quilt is not drawn out where the cloth comes down over the rump
    i0, j0 = min(range(n), key=lambda i: abs(ths[i])), m // 2
    ua, va = np.zeros((n, m)), np.zeros((n, m))
    for i in range(i0 + 1, n):
        ua[i] = ua[i - 1] + (grid[i][j0] - grid[i - 1][j0]).length
    for i in range(i0 - 1, -1, -1):
        ua[i] = ua[i + 1] - (grid[i][j0] - grid[i + 1][j0]).length
    for i in range(n):
        for j in range(j0 + 1, m):
            va[i, j] = va[i, j - 1] + (grid[i][j] - grid[i][j - 1]).length
        for j in range(j0 - 1, -1, -1):
            va[i, j] = va[i, j + 1] - (grid[i][j] - grid[i][j + 1]).length

    def face(vs, uv):
        f = bm.faces.new(vs)
        f.smooth = True
        for l, q in zip(f.loops, uv):
            l[uvl].uv = q
    for i in range(n - 1):
        for j in range(m - 1):
            q = [(ua[a, b], va[a, b]) for a, b in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))]
            face((rows[i][j], rows[i + 1][j], rows[i + 1][j + 1], rows[i][j + 1]), q)
    # its thickness at the hem, and a hand's breadth of its lining
    lip = 3
    for i in range(n - 1):
        for j0, j1, flip in ((0, lip, False), (m - 1 - lip, m - 1, False)):
            for j in range(j0, j1):
                face((under[i][j], under[i][j + 1], under[i + 1][j + 1], under[i + 1][j]), [(0, 0)] * 4)
        face((rows[i][0], under[i][0], under[i + 1][0], rows[i + 1][0]), [(0, 0)] * 4)
        face((rows[i][m - 1], rows[i + 1][m - 1], under[i + 1][m - 1], under[i][m - 1]), [(0, 0)] * 4)
    for i in (0, n - 1):
        for j in range(m - 1):
            vs = (rows[i][j], rows[i][j + 1], under[i][j + 1], under[i][j])
            face(vs if i == 0 else vs[::-1], [(0, 0)] * 4)
    for i0, i1 in ((0, lip), (n - 1 - lip, n - 1)):
        for i in range(i0, i1):
            for j in range(lip, m - 1 - lip):
                face((under[i][j], under[i][j + 1], under[i + 1][j + 1], under[i + 1][j]), [(0, 0)] * 4)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.normal_update()
    parts.append(k.new_object("RM saddle cloth", bm, col, ("saddle",)))

    # ---- gold along the hem: a cord on the edge, a flat braid a hand inside it
    def edge(inset):
        """The hem's line, `inset` m in from the edge, all round (Blender points on the cloth), and th, y of each."""
        t0, t1 = -HEM + inset / 1.45, HEM - inset / 1.45
        pts = []
        for t in np.linspace(t0, t1, 100):
            pts.append((float(t), _hem_y(float(t))[0] + inset))
        a, b = _hem_y(t1)
        for y in np.linspace(a + inset, b - inset, 56)[1:-1]:
            pts.append((t1, float(y)))
        for t in np.linspace(t1, t0, 100):
            pts.append((float(t), _hem_y(float(t))[1] - inset))
        a, b = _hem_y(t0)
        for y in np.linspace(b - inset, a + inset, 56)[1:-1]:
            pts.append((t0, float(y)))
        return pts

    def ring(name, slot, line, r):
        pts = [cl.point(y, t, over=r * .35) for t, y in line]
        pts.append(pts[0])
        parts.append(z1._tube(name, col, slot, pts, r, 7))
    ring("RM saddle cord", "gold", edge(.0), .026)

    # a thinner cord sewn round the edge of the walked top (sunk to half its thickness: 1 cm proud of the floor)
    pts = []
    cw, y0, y1 = math.atan2(AX - X0 - .05, TOP - AZ), Y0 + .03, Y1 - .03
    pts += [(-cw, float(y)) for y in np.linspace(y1, y0, 40)]
    ce = math.atan2(cl.east(y0) - .06, TOP - AZ)
    pts += [(float(t), y0) for t in np.linspace(-cw, ce, 40)[1:]]
    top_cord = [cl.point(y, t, over=.0, folds=False) for t, y in pts]
    parts.append(z1._tube("RM saddle piping", col, "gold", top_cord, .017, 6))
    ce = math.atan2(cl.east(y1) - .06, TOP - AZ)
    top_cord = [cl.point(y1, float(t), over=.0, folds=False) for t in np.linspace(-cw, ce, 40)]
    parts.append(z1._tube("RM saddle piping", col, "gold", top_cord, .017, 6))

    a, b = edge(.13), edge(.20)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    N = len(a)
    ra = [bm.verts.new(cl.point(y, t, over=.002)) for t, y in a]
    rb = [bm.verts.new(cl.point(a[i][1] * .8 + b[i][1] * .2, a[i][0] * .8 + b[i][0] * .2, over=.012)) for i in range(N)]
    rc = [bm.verts.new(cl.point(a[i][1] * .2 + b[i][1] * .8, a[i][0] * .2 + b[i][0] * .8, over=.012)) for i in range(N)]
    rd = [bm.verts.new(cl.point(y, t, over=.002)) for t, y in b]
    for p, q in ((ra, rb), (rb, rc), (rc, rd)):
        for i in range(N):
            f = bm.faces.new((p[i], p[(i + 1) % N], q[(i + 1) % N], q[i]))
            f.smooth = True
            for l, uv in zip(f.loops, ((i * .06, 0), (i * .06 + .06, 0), (i * .06 + .06, .07), (i * .06, .07))):
                l[uvl].uv = uv
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    probe = max(bm.faces, key=lambda f: f.calc_center_median().z)
    if probe.normal.z < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    parts.append(k.new_object("RM saddle braid", bm, col, ("gold",)))

    # ---- the fringe under the two flanks' hems: tassels as thick as a thumb, a big one at each corner
    for s in (-1, 1):
        a, b = _hem_y(s * HEM)
        count = 34
        for i in range(count + 1):
            y = a + .02 + (b - a - .04) * i / count
            p = cl.point(y, s * HEM, over=-.012)
            big = i in (0, count) or i % 17 == 0
            r, l = (.05, .26) if big else (.024, .125)
            if big:
                parts.append(w._ball("RM saddle tassel head", col, "gold", p + Vector((0, 0, -.045)), r * 1.15, 10))
            prof = [Vector((0, 0, -.02)), Vector((0, 0, -.05)), Vector((0, 0, -l * .7)), Vector((0, 0, -l))]
            shape = (lambda t: .55 + .55 * min(1, t * 2.2)) if not big else (lambda t: .6 + .75 * min(1, t * 1.6))
            parts.append(z1._tube("RM saddle tassel", col, "gold", [p + q for q in prof], r, 7 if big else 5, taper=shape))

    # ---- two girths round the belly, from hem to hem, a gold buckle on the west flank
    for y in (58.05, 59.25):
        bm = bmesh.new()
        uvl = bm.loops.layers.uv.new("UVMap")
        cols, d = [], 0.0
        ts = np.linspace(HEM - .10, 2 * math.pi - HEM + .10, 54)
        for t in ts:
            r = cl.body.r(y, float(t)) + .030
            row = []
            for dy, o in ((-.085, -.006), (-.075, .016), (.075, .016), (.085, -.006)):
                q = max(cl.body.r(y + dy, float(t)) + .030, r)
                row.append(bm.verts.new((AX + (q + o) * math.sin(t), y + dy, AZ + (q + o) * math.cos(t))))
            cols.append(row)
        for i in range(len(cols) - 1):
            for j in range(3):
                f = bm.faces.new((cols[i][j], cols[i][j + 1], cols[i + 1][j + 1], cols[i + 1][j]))
                f.smooth = True
                for l, uv in zip(f.loops, ((i * .08, j * .05), (i * .08, j * .05 + .05), (i * .08 + .08, j * .05 + .05), (i * .08 + .08, j * .05))):
                    l[uvl].uv = uv
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        low = min(bm.faces, key=lambda f: f.calc_center_median().z)
        if low.normal.z > 0:
            bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
        parts.append(k.new_object("RM saddle girth", bm, col, ("walnut",)))
        t = 2 * math.pi - HEM - .26
        r = cl.body.r(y, t) + .053
        out = Vector((math.sin(t), 0, math.cos(t)))
        down = Vector((math.cos(t), 0, -math.sin(t)))
        c = Vector((AX, y, AZ)) + out * r
        sq = [c + Vector((0, dy, 0)) + down * dz for dy, dz in ((-.12, -.08), (0, -.095), (.12, -.08), (.13, 0), (.12, .08), (0, .095), (-.12, .08), (-.13, 0), (-.12, -.08))]
        parts.append(z1._tube("RM saddle buckle", col, "gold", sq, .018, 7))
        parts.append(z1._tube("RM saddle buckle", col, "gold", [c - down * .09 + out * .01, c + down * .09 + out * .01], .012, 6))

    # ---- four straps over the pole of the ropes, sewn to the cloth's top
    px, pz, pr = POLE
    ys = rope_ys()
    for y in [(a + b) / 2 for a, b in zip(ys, ys[1:])]:
        prof = [Vector((X0 + .36, y, TOP + .003)), Vector((X0 + .22, y, TOP + .003)), Vector((X0 + .12, y, TOP + .003)),
                Vector((X0 + .035, y, TOP - .018))]
        for a in range(68, 262, 18):
            t = math.radians(a)
            prof.append(Vector((px + (pr + .010) * math.cos(t), y, pz + (pr + .010) * math.sin(t))))
        # ... and back under the pole onto the cloth's side
        prof.append(cl.point(y, -math.atan2(AX - X0, TOP - AZ) - .19, over=.012, folds=False))
        prof.append(cl.point(y, -math.atan2(AX - X0, TOP - AZ) - .27, over=.012))
        bm = bmesh.new()
        uvl = bm.loops.layers.uv.new("UVMap")
        rows_ = []
        for i, p in enumerate(prof):
            d = (prof[min(i + 1, len(prof) - 1)] - prof[max(i - 1, 0)]).normalized()
            nrm = Vector((-d.z, 0, d.x)) * -1
            if nrm.z < 0 and i < 4:
                nrm = -nrm
            rows_.append([bm.verts.new(p + Vector((0, dy, 0)) + nrm * o) for dy, o in ((-.062, 0), (-.054, .014), (.054, .014), (.062, 0))])
        for a, b in zip(rows_, rows_[1:]):
            for j in range(3):
                f = bm.faces.new((a[j], a[j + 1], b[j + 1], b[j]))
                f.smooth = True
                for l in f.loops:
                    l[uvl].uv = (l.vert.co.y, l.vert.co.z + l.vert.co.x)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        top = max(bm.faces, key=lambda f: f.calc_center_median().z)
        if top.normal.z < 0:
            bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
        parts.append(k.new_object("RM saddle strap", bm, col, ("walnut",)))
        for dx in (.31, .22):
            parts.append(w._ball("RM saddle stud", col, "gold", Vector((X0 + dx, y, TOP + .012)), .018, 8))
    return parts


# ------------------------------------------------------------------ the cloth's tile, the far halves, export

TILE, RED, SEAM, GOLD = .72, (0xA8, 0x30, 0x3C), (0x7E, 0x20, 0x2C), (0xF0, 0xB8, 0x3C)


def tile(size=1024):
    """Quilted velvet: lozenges 24 cm wide puffed up between two rows of stitches, a gold knot where the seams cross. Albedo
    (alpha: smoothness) and normal, metres / TILE."""
    g = (np.arange(size) + .5) / size
    u, v = np.meshgrid(g, g)                                         # v up, as the picture's rows run in Blender
    n = 3                                                            # lozenges a tile
    a, b = (u + v) * n, (u - v) * n
    da, db = np.abs(a - np.round(a)), np.abs(b - np.round(b))        # 0 on a seam, .5 in the middle
    d = np.minimum(da, db)
    puff = 1 - (1 - np.clip(da / .5, 0, 1)) ** 2.6
    puff = puff * (1 - (1 - np.clip(db / .5, 0, 1)) ** 2.6)
    across = TILE / n / math.sqrt(2)                                 # a lozenge's breadth (m)
    h = .016 * puff
    line = np.exp(-(d * across / .0032) ** 2)
    run = np.where(da < db, b, a) * across
    stitch = line * (np.sin(2 * math.pi * run / (across / 12)) > -.35)
    h += .0016 * stitch
    r = np.hypot(da, db) * across
    knot = np.clip((.0135 - r) / .003, 0, 1)
    h += .006 * np.sqrt(np.clip(1 - (r / .0135) ** 2, 0, 1))
    rng = np.random.default_rng(7)
    f = np.fft.rfft2(rng.normal(size=(size, size)))
    ky, kx = np.fft.fftfreq(size)[:, None] * size, np.fft.rfftfreq(size)[None] * size
    k2 = np.hypot(kx, ky)

    def noise(lo, hi):
        q = np.fft.irfft2(f * ((k2 >= lo) & (k2 < hi)), s=(size, size))
        return q / q.std()
    nap, cloud = noise(90, 240), noise(2, 9)                         # the pile, and where a hand has stroked it
    h += .00010 * nap
    px = TILE / size
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / (2 * px)
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / (2 * px)
    nn = np.dstack([-dx, -dy, np.ones_like(h)])
    nn /= np.linalg.norm(nn, axis=2, keepdims=True)
    red, seam, gold = (np.array(c) / 255 for c in (RED, SEAM, GOLD))
    dark = np.exp(-(d * across / .013) ** 2)[..., None]
    c = red * (1 - .75 * dark) + seam * .75 * dark
    c = c * (1 + .035 * cloud[..., None] + .02 * nap[..., None])
    c = c * (1 - .5 * stitch[..., None]) + gold * .82 * .5 * stitch[..., None]
    c = c * (1 - knot[..., None]) + gold * knot[..., None]
    smoothness = .22 + .03 * cloud - .08 * dark[..., 0]
    smoothness = smoothness * (1 - knot) + .5 * knot
    return np.clip(np.dstack([c, smoothness]), 0, 1), np.dstack([nn * .5 + .5, np.ones_like(h)])


def material(trial=None):
    """The tile and RM_Saddle.mat into the project, and the slot table (nothing else of the library is touched)."""
    import rm_unity_materials as um
    root = um.ru.ROOT = trial or k.ROOT
    os.makedirs(os.path.join(root, um.TEX_REL), exist_ok=True)
    al, no = tile()
    for kind, a, normal in (("Albedo", al, False), ("Normal", no, True)):
        im = bpy.data.images.new("RM_Saddle_" + kind, a.shape[1], a.shape[0], alpha=True, float_buffer=False)
        im.colorspace_settings.name = "Non-Color"                    # the numbers as they are
        im.alpha_mode = "CHANNEL_PACKED"
        im.pixels.foreach_set(a.astype(np.float32).ravel())
        rel = "%s/RM_Saddle_%s.png" % (um.TEX_REL, kind)
        im.filepath_raw, im.file_format = os.path.join(root, rel), "PNG"
        im.save()
        if not os.path.exists(os.path.join(root, rel + ".meta")):
            um.ru.write(rel + ".meta", um.ru.texture_meta(um.ru.guid(rel), normal, 1024))
    ga, gn = (um.ru.guid("%s/RM_Saddle_%s.png" % (um.TEX_REL, kind)) for kind in ("Albedo", "Normal"))
    rel = um.MAT_REL + "/RM_Saddle.mat"
    um.ru.write(rel, um.ru.material("RM_Saddle", ga, gn, TILE, 0.0))
    um.mat_meta(rel)
    if trial is None:
        um.slots_table({key: row[0] for key, row in k.SLOTS.items()})


MODELS = (("net", "RM_Z2_Net"), ("saddle", "RM_Z2_Saddle"))


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cols = {}
    for key, _ in MODELS:
        cols[key] = bpy.data.collections.new("RM z2 " + key)
        bpy.context.scene.collection.children.link(cols[key])
    ropes(cols["net"])
    saddle(cols["saddle"])
    bpy.context.view_layer.update()
    for key, c in cols.items():
        k.join([o for o in c.all_objects if o.type == "MESH"], "RM z2 " + key)
    return cols


def far_halves(cols):
    """A half of each beside it, hidden ("<name>_LOD1", rm_lighten.lite's way)."""
    far = bpy.data.collections.new("z2 saddle LOD1")
    bpy.context.scene.collection.children.link(far)
    for key, c in cols.items():
        o = next(o for o in c.all_objects if o.type == "MESH")
        h = o.copy()
        h.data = o.data.copy()
        h.name = o.name + "_LOD1"
        far.objects.link(h)
        d = h.modifiers.new("LOD1", "DECIMATE")
        d.decimate_type, d.ratio, d.use_collapse_triangulate = "COLLAPSE", .4 if key == "net" else .5, True
        with bpy.context.temp_override(object=h, active_object=h, selected_objects=[h], selected_editable_objects=[h]):
            bpy.ops.object.modifier_apply(modifier=d.name)
        print("RM_Z2 tris", key, k.tris([o]), "->", k.tris([h]))
        h.hide_render = h.hide_viewport = True


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    trial = None
    for a in args:
        if a.startswith("out="):
            trial = k._pg.ROOT = os.path.abspath(a[4:])
    if "material" in args:
        material(trial)
    if "carpets" in args:                                            # the way's carpets again, their start on the saddle moved in
        import rm_export as ex
        import rm_z6_cage as z6
        bpy.ops.wm.read_factory_settings(use_empty=True)
        c = bpy.data.collections.new("RM z6 carpets")
        bpy.context.scene.collection.children.link(c)
        z6.carpets(c)
        bpy.context.view_layer.update()
        o = k.join([o for o in c.all_objects if o.type == "MESH"], "RM z6 carpets")
        ex.split(o, "RM z6 carpets")
        bpy.context.view_layer.update()
        print("RM_EXPORT", k.export(c.name, "RM_Z6_Carpets", "Z6", None, lod=True), k.tris([o for o in c.all_objects if o.type == "MESH"]))
    if "export" in args:
        cols = build()
        far_halves(cols)
        for key, model in MODELS:                                    # whole, not in cells: each is a few metres big
            print("RM_EXPORT", k.export(cols[key].name, model, "Z2", None, lod=True))
