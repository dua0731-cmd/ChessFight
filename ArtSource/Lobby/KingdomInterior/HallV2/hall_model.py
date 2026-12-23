"""The kingdom hall's model, second version (R1136, 2026-12-23). Headless:

    blender -b --factory-startup --python hall_model.py -- OLD_HALL.fbx OUT.blend

The shapes are still the R549 ... R593 ones: this runs Kit/stair_end.py's own builders (layout, sizes, mouldings
unchanged). What changes here:
  - every surface gets a material class (face attribute "cls") and texture coordinates in metres (UVMap), so the
    stone, marble, velvet and gold are tiling textures with relief instead of one flat bake a mesh;
  - the 2000 thin slabs that stood for wall stones are gone: the joints are in the wall's texture (they were a few
    centimetres deep, ran together into black lines and flickered at the lobby's distance);
  - carpets are one soft cloth over the steps with the gold woven in (the gold stripes were 3 cm boxes that
    flickered); the drapes, the windows' glass and the lanterns are made new;
  - the round window's tracery is thinned (60k -> 20k triangles), hidden faces go in hall_split.py;
  - new: a king's crest between two laurel branches on the alcove's back wall, a moulded stone foot under the armillary
    sphere, cut gold studs with a girdle, the gate's knights in relief (hall_knight.py; flat plates before), mortar in the
    joints of the gate's arch and of the ring round the rose; the vault's 40 m bars are cut up, so that their corners'
    light is their own.
What was traced from the asset sheet (balusters, crown pedestals, the gate's knights) is read back from the old FBX
(git show 5addd8601:Assets/Resources/Lobby/KingdomHall/Hall.fbx), as the sheet itself is not in the repository.
Axes: +Y towards the stairs, +Z up, x = 0 on the hall's axis; Unity's (x, y, z) is this (x, z, y).
"""
import builtins
import math
import os
import sys
import time

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

T0 = time.time()
argv = sys.argv[sys.argv.index("--") + 1:]
OLD, OUT = argv[0], argv[1]
HERE = os.path.dirname(os.path.abspath(__file__))
KIT = os.path.join(os.path.dirname(HERE), "Kit")
sys.path.insert(0, HERE)
import hall_knight                                                  # noqa: E402
import hall_seen                                                    # noqa: E402

CLASSES = ["blocks", "stone", "marble", "carpet", "velvet", "gold", "wood", "window", "lamp", "rose", "vault", "passage", "lead", "trim"]
CLS = {n: i for i, n in enumerate(CLASSES)}
GATE_WALL = -25.0

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=OLD)
old = {o.name: o for o in bpy.data.objects}


# ---------------------------------------------------------------- read back what the old model knows
def world_mesh(o):
    me = o.data
    co = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", co)
    m = np.array(o.matrix_world, np.float64)
    co = co.reshape(-1, 3) @ m[:3, :3].T + m[:3, 3]
    return co, [tuple(p.vertices) for p in me.polygons]


def islands(n, faces):
    par = list(range(n))

    def find(a):
        while par[a] != a:
            par[a] = par[par[a]]
            a = par[a]
        return a
    for f in faces:
        r = find(f[0])
        for v in f[1:]:
            q = find(v)
            if q != r:
                par[q] = r
    out = {}
    for f in faces:
        out.setdefault(find(f[0]), []).append(f)
    return list(out.values())


def island_points(co, isl):
    return co[sorted({v for f in isl for v in f})]


def baluster_profile():
    co, faces = world_mesh(old["Hall_Rails"])
    for isl in islands(len(co), faces):
        p = island_points(co, isl)
        size = p.max(0) - p.min(0)
        if abs(size[2] - .73) < .004 and size[0] < .45 and size[1] < .45 and abs(size[0] - size[1]) < .03:
            c = (p.max(0) + p.min(0)) / 2
            r = np.hypot(p[:, 0] - c[0], p[:, 1] - c[1])
            z = p[:, 2] - p[:, 2].min()
            keys = sorted(set(np.round(z, 4)))
            # rings at one height with two radii (steps) keep both, lower ring first
            prof = []
            for k in keys:
                rr = sorted(set(np.round(r[np.abs(z - k) < 2e-4], 4)))
                rr = [v for v in rr if v > .004]
                if not rr:
                    continue
                if len(rr) > 1 and prof and abs(prof[-1][0] - rr[-1]) < abs(prof[-1][0] - rr[0]):
                    rr = rr[::-1]
                prof += [(v, k) for v in (rr if len(rr) < 3 else (rr[0], rr[-1]))]
            print("baluster profile", len(prof), "rings, r", round(max(r), 3))
            return [(rr_ / (.73 * .8), z_ / .73) for rr_, z_ in prof]
    raise SystemExit("no baluster in the old hall")


def pedestal_parts():
    """The left stair pedestal in its own space (the kit's size, its foot at the origin): [(points, faces, gold)]."""
    co, faces = world_mesh(old["Hall_Decor"])
    out = []
    for isl in islands(len(co), faces):
        ids = sorted({v for f in isl for v in f})
        p = co[ids]
        c = (p.max(0) + p.min(0)) / 2
        if abs(c[0] + 5.55) > 1.0 or abs(c[1] - 7.85) > 1.0 or p[:, 2].min() < .5:
            continue
        q = (p - np.array([-5.55, 7.85, .54])) / 1.5
        at = {v: i for i, v in enumerate(ids)}
        ntri = sum(len(f) - 2 for f in isl)
        out.append((q, [tuple(at[v] for v in f) for f in isl], bool(q[:, 2].min() > 1.1 or ntri <= 12)))
    print("pedestal", len(out), "parts,", sum(1 for p in out if p[2]), "gold")
    return out


def knight_outline():
    """The gate knights' relief outline: [(u, w)] with the box's bottom middle at 0, 1 wide and 1 high (left leaf)."""
    co, faces = world_mesh(old["GateLeaf_L_Door"])
    best = None
    for isl in islands(len(co), faces):
        p = island_points(co, isl)
        s = p.max(0) - p.min(0)
        if abs(s[0] - 1.3) < .06 and abs(s[2] - 2.0) < .08 and .08 < s[1] < .2 and len(isl) > 40:
            best = isl
    if best is None:
        raise SystemExit("no knight on the old gate leaf")
    p = island_points(co, best)
    front = p[:, 1].max()                                          # the gate looks towards +Y here
    # the front cap's rim: edges used once among the faces lying in the front plane
    cap = [f for f in best if all(abs(co[v][1] - front) < .003 for v in f)]
    use = {}
    for f in cap:
        for a, b in zip(f, f[1:] + f[:1]):
            use[frozenset((a, b))] = use.get(frozenset((a, b)), 0) + 1
    nxt = {}
    for f in cap:
        for a, b in zip(f, f[1:] + f[:1]):
            if use[frozenset((a, b))] == 1:
                nxt[a] = b
    start = next(iter(nxt))
    loop, v = [start], nxt[start]
    while v != start and len(loop) < 5000:
        loop.append(v)
        v = nxt[v]
    pts = co[loop][:, [0, 2]]
    lo, hi = pts.min(0), pts.max(0)
    pts = (pts - np.array([(lo[0] + hi[0]) / 2, lo[1]])) / (hi - lo)
    print("knight outline", len(loop), "points")
    return pts


BAL = baluster_profile()
PEDESTAL = pedestal_parts()
KNIGHT = knight_outline()
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)

# ---------------------------------------------------------------- the kit's builders, a few of them replaced
K = {"__file__": os.path.join(KIT, "kit_build.py"), "__name__": "kit_build"}
exec(compile(open(K["__file__"], encoding="utf-8").read(), K["__file__"], "exec"), K)
builtins.KIT_G = K
G = {"__file__": os.path.join(KIT, "stair_end.py"), "__name__": "stair_end"}
exec(compile(open(G["__file__"], encoding="utf-8").read(), G["__file__"], "exec"), G)
MB, U, ccw = K["MB"], K["U"], K["ccw"]
GOLD, RED = 1, 2
TAU = 2 * math.pi
G["_PROF"]["bal"] = BAL
G["full_hall"](GATE_WALL)
G["stone_blocks"] = lambda *a, **k: None                           # the joints are the texture's now
LANTERNS = []                                                      # (location, turn, scale) of each lantern


def relief(mb, key, box, x0, z0, w, h, y_front, depth, mirror=False):
    """The gate's knight, swelled out of the leaf's panel (a flat plate in the kit); its own object, no bevel."""
    s = -1 if mirror else 1
    v, f = hall_knight.emboss(KNIGHT, w, h)
    kn = MB()
    kn.M, kn.mat = mb.M, GOLD
    kn.add([(x0 + s * x, y_front + y, z0 + z) for x, y, z in v], [t[::s] for t in f])
    finish(kn, f"GateLeaf_{'L' if mirror else 'R'} Knight", gate, bevel=0, sharp=50)


K["relief"] = relief
RINGS = []                                                         # (matrix, the arch as ellipse_ring() was asked for it)
_ellipse_ring = K["ellipse_ring"]


def ellipse_ring(mb, cx, spring, a_in, b_in, a_out, b_out, y0, y1, blocks=9, gap=1.0, n=6):
    _ellipse_ring(mb, cx, spring, a_in, b_in, a_out, b_out, y0, y1, blocks, gap, n)
    if blocks > 1:
        RINGS.append((mb.M.copy(), cx, spring, a_in, b_in, a_out, b_out, y0, y1, blocks, gap))


K["ellipse_ring"] = ellipse_ring


def mortar(col):
    """What lies in the joints of the gate's arch and of the ring round the rose: those went as deep as the stones, black
    lines from across the hall. A bed a little behind the faces, a middle column of corners out in the open."""
    mb = MB()
    for M, cx, spring, a_in, b_in, a_out, b_out, y0, y1, blocks, gap in RINGS:
        mb.M = M
        g = gap * U / (math.pi * (a_in + a_out) / 2)
        deep = .045                                                # past the stones' round arrises (4 cm)
        for i in range(1, blocks):
            at = lambda k, t: (cx + (a_in + deep + (a_out - a_in - deep - .02) * k) * math.cos(math.pi * (1 - t)),
                               spring + (b_in + deep + (b_out - b_in - deep - .02) * k) * math.sin(math.pi * (1 - t)))
            for k0, k1 in ((k / 5, (k + 1) / 5) for k in range(5)):  # short pieces: lit at their corners, no light map
                for t0, t1 in ((i / blocks - g, i / blocks), (i / blocks, i / blocks + g)):
                    for ya, yb in ((y0 + deep, y0 + .40), (y0 + .40, y1)):
                        mb.prism(ccw([at(k0, t0), at(k1, t0), at(k1, t1), at(k0, t1)]), ya, yb)
    finish(mb, "Gate Mortar", gate, bevel=0)
    mb = MB()
    r0, r1 = G["ROSE_VOUSSOIR"]
    y0, z, n = G["BACK_Y"], G["ROSE_Z"], 32                        # stair_end.back_wall()'s stones: 12 cm proud, keys 24
    half = lambda k: .085 if k % n in (0, 8, 24) else TAU / n / 2 - .006
    for k in range(n):
        a = math.pi / 2 + TAU * k / n + half(k)
        b = math.pi / 2 + TAU * (k + 1) / n - half(k + 1)
        for r, q in ((r0 + .012, (r0 + r1) / 2), ((r0 + r1) / 2, r1 - .012)):
            for t0, t1 in ((a, (a + b) / 2), ((a + b) / 2, b)):
                mb.prism(ccw([(e * math.cos(t), z + e * math.sin(t)) for e, t in ((r, t0), (q, t0), (q, t1), (r, t1))]), y0 - .106, y0 + .01)
    finish(mb, "Rose Mortar", col, bevel=0)


class _Verts:                                                      # what gate_end() / side_lanterns() measure of a kit part
    def __init__(self, pts):
        self.vertices = [type("V", (), {"co": Vector(p)})() for p in pts]


LT_AX = 577
LT_PTS = [((577 - 40 * math.cos(math.pi / 6)) * U, 0, 0), (625 * U, 0, 0), (577 * U, -40 * U, 0), (577 * U, 40 * U, 0), (577 * U, 0, (722 - 566.4) * U)]
_lx = [p[0] for p in LT_PTS]
_lc = (min(_lx) + max(_lx)) / 2
LT_BOX = [(x - _lc, y, z) for x, y, z in LT_PTS]
C1_ALL = np.concatenate([p for p, _, _ in PEDESTAL])


def kit_mesh(name):
    return _Verts(LT_BOX if name.startswith("LT") else [tuple(p) for p in C1_ALL])


def put_kit(name, col, loc, rz=0.0, s=1.0, label=None, hang=False):
    sv = s if isinstance(s, (tuple, list)) else (s, s, s)
    M = Matrix.LocRotScale(Vector(loc), Matrix.Rotation(rz, 3, "Z"), Vector(sv))
    if name.startswith("LT"):
        LANTERNS.append(M)
        return M
    stone, gold = MB(), MB()
    stone.M = gold.M = M
    gold.mat = GOLD
    for pts, faces, is_gold in PEDESTAL:
        (gold if is_gold else stone).add([tuple(p) for p in pts], faces)
    G["finish"](stone, (label or name), col, bevel=0, sharp=30)
    G["finish"](gold, (label or name) + " Crown", col, bevel=0, sharp=40)
    return M


G["kit_mesh"], G["put_kit"] = kit_mesh, put_kit
G["lt_lantern"] = lambda col, loc, rz, s, label: put_kit("LT Wall Lantern", col, loc, rz, s, label)

# softer, worn arrises where the lobby looks: (bevel cm, segments)
BEVEL = {"Base And Dais": (2.2, 3), "Flight L": (2.0, 3), "Flight R": (2.0, 3), "Balcony": (1.4, 2), "Corner Block L": (1.4, 2),
         "Corner Block R": (1.4, 2), "Stringer L": (1.4, 2), "Stringer R": (1.4, 2), "Posts L": (1.0, 2), "Posts R": (1.0, 2),
         "Side Bays": (1.2, 2), "Column Blocks": (1.6, 2), "Gate Stone": (1.4, 2), "Back Wall": (1.4, 2), "Side Windows": (0, 1)}


def finish(mb, name, col, bevel=1.2, sharp=35, segs=1):
    if not mb.v:
        return None
    b, n = BEVEL.get(name, (bevel, segs))
    o = mb.obj("SE " + name, col, bevel=b, segs=n, sharp=sharp)
    o.name = name
    return o


G["finish"] = finish


def stud(mb, c, w, h, depth, facing=Vector((0, -1, 0))):
    """The kit's flat gold pyramid as a cut stone: a steep girdle, a flatter table, so that it catches the light in eight."""
    f = facing.normalized()
    side, up, c = Vector((-f.y, f.x, 0)), Vector((0, 0, 1)), Vector(c)
    ring = lambda k, d: [c + f * d + side * (a * w * k) + up * (b * h * k) for a, b in ((-1, 0), (0, 1), (1, 0), (0, -1))]
    v = ring(1, 0) + ring(.62, depth * .70) + [c + f * depth, c - f * .02]
    faces = []
    for i in range(4):
        j = (i + 1) % 4
        faces += [(i, j, 4 + j, 4 + i), (4 + i, 4 + j, 8), (j, i, 9)]
    was, mb.mat = mb.mat, GOLD
    mb.add([tuple(p) for p in v], faces)
    mb.mat = was


G["diamond"] = stud


# ---------------------------------------------------------------- cloth over the steps
def stair_carpet(col, s):
    """One velvet runner from the floor up the flight and round the turn: rounded over the nosings, tucked into the
    corners. u runs across it (0..1), v along it (1 = its own width), so the gold bands stay straight."""
    g = G
    half, cx = g["CARPET_HALF"], s * g["CARPET_X"]
    rise, tread, t = g["RISE"], g["TREAD"], .022
    nose, tuck = .036, .024
    across = [(-1.0, -t * .96), (-1.0, -t * .35), (-.985, 0.0), (-.60, 0.0), (0.0, 0.0), (.60, 0.0), (.985, 0.0), (1.0, -t * .35), (1.0, -t * .96)]
    c = g["turn_c"](s)
    r0 = g["R_IN"] + g["FL_OUT"] - g["CARPET_X"]                    # the lane's middle, round the turn
    rings = []                                                     # (point(u) -> Vector, normal in the walk plane)

    # the walk line: (how far along, height) with the outward normal, one step after another
    def step_line(zt, run, first=False):
        """Points of one riser and tread, relative to the riser's foot line: (ahead, up, n_ahead, n_up)."""
        out = []
        z0 = zt - rise
        for a in ((0, 35, 70) if not first else (90,)):            # out of the corner below
            r = math.radians(a)
            if first:
                break
            out.append((-t - tuck + tuck * math.sin(r), z0 + t + tuck - tuck * math.cos(r), -math.sin(r), math.cos(r)))
        if first:
            out.append((-t, z0, -1.0, 0.0))
        out.append((-t, z0 + rise * .5, -1.0, 0.0))
        for a in (0, 22, 45, 68, 90):                              # over the nosing
            r = math.radians(a)
            out.append((-t + nose - nose * math.cos(r), zt + t - nose + nose * math.sin(r), -math.cos(r), math.sin(r)))
        out.append((run * .55, zt + t, 0.0, 1.0))
        return out

    pts = []
    for k in range(2 + g["FL_N"]):
        y0 = g["BASE_Y0"] + k * tread
        for a, z, na, nz in step_line(rise * (k + 1), tread, first=k == 0):
            pts.append(("flat", y0 + a, z, na, nz))
    for k in range(g["TURN_N"]):
        a0 = k * g["TURN_DA"]
        run = r0 * g["TURN_DA"]
        for a, z, na, nz in step_line(g["LAND_Z"] + rise * (k + 1), run):
            pts.append(("turn", (a0, a), z, na, nz))
    a1 = math.pi
    pts.append(("turn", (a1, .0), g["GAL_Z"] + t, 0.0, 1.0))
    pts.append(("gal", .8, g["GAL_Z"] + t, 0.0, 1.0))               # out onto the corner gallery
    verts, uvs, prev, dist = [], [], None, 0.0
    for kind, where, z, na, nz in pts:
        row, mid = [], None
        for u, dn in [(0.0, 0.0)] + across:
            if kind == "flat":
                p = Vector((cx + u * half, where, z)) + Vector((0, na, nz)) * dn
            elif kind == "turn":
                a0, ahead = where
                r = r0 - u * half * s
                d = g["tdir"](s, a0)
                tn = Vector((s * math.sin(a0), math.cos(a0)))      # the way up the turn
                q = c + d * r + tn * (ahead + na * dn)
                p = Vector((q.x, q.y, z + nz * dn))
            else:
                d = g["tdir"](s, math.pi)
                r = r0 - u * half * s
                tn = Vector((0.0, -1.0))
                q = c + d * r + tn * where
                p = Vector((q.x, q.y, z + nz * dn))
            if mid is None:
                mid = p
            else:
                row.append(p)
        if prev is not None:
            dist += (mid - prev).length
        prev = mid
        verts.append(row)
        uvs.append(dist)
    n = len(across)
    me = bpy.data.meshes.new(f"Carpet {'L' if s < 0 else 'R'}")
    v = [tuple(p) for r in verts for p in r]
    f = []
    for i in range(len(verts) - 1):
        for j in range(n - 1):
            q = (i * n + j, i * n + j + 1, (i + 1) * n + j + 1, (i + 1) * n + j)
            f.append(q)
    me.from_pydata(v, [], f)
    uv = me.uv_layers.new(name="UVMap")
    ucross = [.004, .008, .012, .20, .5, .80, .988, .992, .996]
    for poly in me.polygons:
        for li in poly.loop_indices:
            vi = me.loops[li].vertex_index
            uv.data[li].uv = (ucross[vi % n], uvs[vi // n] / (2 * half))
    o = bpy.data.objects.new(me.name, me)
    col.objects.link(o)
    me.update()
    # outwards is up on a tread
    up = sum((p.normal.z * p.area for p in me.polygons), 0.0)
    if up < 0:
        me.flip_normals()
    me.shade_smooth()
    me.set_sharp_from_angle(angle=math.radians(50))
    return o


def runner(col, name, y0, y1, half=1.5, t=.016):
    """A flat carpet on the floor, 3 m wide."""
    x = [-half, -half + .004, -half + .02, half - .02, half - .004, half]
    z = [.001, t * .7, t, t, t * .7, .001]
    n = max(2, int(round((y1 - y0) / 1.0)) + 1)
    ys = [y0 + (y1 - y0) * i / (n - 1) for i in range(n)]
    me = bpy.data.meshes.new(name)
    v = [(a, y, b) for y in ys for a, b in zip(x, z)]
    f = [(i * 6 + j, i * 6 + j + 1, (i + 1) * 6 + j + 1, (i + 1) * 6 + j) for i in range(n - 1) for j in range(5)]
    me.from_pydata(v, [], f)
    uv = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        for li in poly.loop_indices:
            p = me.vertices[me.loops[li].vertex_index].co
            uv.data[li].uv = (min(max((p.x + half) / (2 * half), .004), .996), (p.y - y0) / (2 * half))
    o = bpy.data.objects.new(name, me)
    col.objects.link(o)
    me.shade_smooth()
    me.set_sharp_from_angle(angle=math.radians(60))
    return o


# ---------------------------------------------------------------- drapes
def _pleat(x):
    """One pleat a unit of x: round towards us, a narrow valley between."""
    c = .5 + .5 * math.cos(TAU * x)
    return c ** .62


def sheet(col, name, rows, closed=False):
    """A grid of points [(row of Vector)] as one smooth sheet, u across, v down, in metres."""
    n = len(rows[0])
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(p) for r in rows for p in r], [], [(i * n + j, i * n + j + 1, (i + 1) * n + j + 1, (i + 1) * n + j) for i in range(len(rows) - 1) for j in range(n - 1)])
    uv = me.uv_layers.new(name="UVMap")
    # lengths along the cloth, so the pile keeps its size in the folds
    lu = [[0.0] * n for _ in rows]
    lv = [[0.0] * n for _ in rows]
    for i, r in enumerate(rows):
        for j in range(n):
            if j:
                lu[i][j] = lu[i][j - 1] + (Vector(r[j]) - Vector(r[j - 1])).length
            if i:
                lv[i][j] = lv[i - 1][j] + (Vector(r[j]) - Vector(rows[i - 1][j])).length
    for poly in me.polygons:
        for li in poly.loop_indices:
            vi = me.loops[li].vertex_index
            uv.data[li].uv = (lu[vi // n][vi % n], -lv[vi // n][vi % n])
    o = bpy.data.objects.new(name, me)
    col.objects.link(o)
    me.shade_smooth()
    return o


def drapes(col):
    """The alcove's cloth: two drapes gathered by gold cords, a valance of three swags, tassels, gold fringe."""
    g = G
    yf = g["BAL_FRONT"] + .20                                      # inside the opening, behind its frame
    half, top, floor = g["AL_HALF"], g["AL_TOP"], 4 * g["RISE"]
    tie = floor + .62
    out = []
    for s in (-1, 1):
        rows, trims = [], []
        folds, n, m = 9, 118, 40
        for i in range(m + 1):
            v = i / m                                              # 0 at the top, 1 at the floor
            z = top + .02 - (top + .02 - floor - .012) * v
            # how far the inner edge comes in: full at the top, gathered at the tie, spreading again below
            dt = (z - tie)
            if dt > 0:
                w = 1.02 * (dt / (top - tie)) ** .72 + .30
            else:
                w = .30 + .27 * (1 - math.exp(3.1 * dt / (tie - floor)))
            depth = .040 + .042 * min(1.0, abs(dt) / .35)
            sway = .05 * math.exp(-(dt / .2) ** 2)
            row = []
            for j in range(n + 1):
                u = j / n                                          # 0 at the wall, 1 at the inner edge
                x = half + .03 - w * u
                y = yf - depth * _pleat(u * folds + .35 * math.sin(2.2 * v + 4 * u)) * (1.0 - .25 * u) - sway * math.sin(math.pi * u)
                x -= .012 * math.sin(TAU * (u * folds + .2))
                row.append(Vector((s * x, y, z - .03 * (dt > 0) * math.sin(math.pi * u) * math.exp(-dt / .5))))
            rows.append(row)
            trims.append(row[-1])
        out.append(sheet(col, f"Drape {'L' if s < 0 else 'R'}", rows))
        mb = MB()
        mb.mat = GOLD
        mb.tube([tuple(p + Vector((-s * .004, -.006, 0))) for p in trims], .013, 6)     # gold cord sewn to the edge
        # the tie: a cord round the gathered cloth, a tassel
        xw = half + .02
        ring = []
        for k in range(13):
            a = math.pi * k / 12
            ring.append((s * (xw - .17 - .17 * math.cos(a)), yf - .03 - .135 * math.sin(a), tie + .05 - .09 * math.sin(a) * .6 - .05 * k / 12))
        mb.tube(ring, .017, 8)
        mb.tube([(p[0], p[1] - .004, p[2] - .034) for p in ring], .015, 8)
        tx, ty = s * (xw - .25), yf - .165
        mb.tube([(tx, ty, tie - .02), (tx, ty - .006, tie - .12)], .009, 6)
        mb.lathe([(1e-4, tie - .11), (.026, tie - .12), (.03, tie - .14), (.02, tie - .165), (.028, tie - .175), (.036, tie - .30), (1e-4, tie - .30)], tx, ty - .006, 12)
        finish(mb, f"Drape Cords {'L' if s < 0 else 'R'}", col, bevel=0, sharp=50)
    # the valance: three swags, each a fan of folds between two gathers, fringe along the hem
    fringe = MB()
    fringe.mat = GOLD
    nsw = 3
    wsw = 2 * half / nsw
    for q in range(nsw):
        x0 = -half + q * wsw
        rows = []
        n, m = 30, 22
        for i in range(m + 1):
            v = i / m
            row = []
            for j in range(n + 1):
                u = j / n
                cat = 1 - (2 * u - 1) ** 2                          # hang between the two gathers
                cat = cat ** .85
                z = top + .03 - v * (.10 + .40 * cat)
                fold = _pleat(v * 4.2 + .1 * math.sin(math.pi * u))
                y = yf - .13 - .055 * cat - .040 * fold * (.35 + .65 * cat) - .03 * math.sin(math.pi * v)
                row.append(Vector((x0 + wsw * u, y, z)))
            rows.append(row)
        out.append(sheet(col, f"Swag {q}", rows))
        hem = rows[-1]
        fringe.tube([tuple(p + Vector((0, -.004, .004))) for p in hem], .010, 6)
        # the fringe itself: a thin hanging strip
        a = [tuple(p + Vector((0, -.004, 0))) for p in hem]
        b = [tuple(p + Vector((0, .004, -.055))) for p in hem]
        fringe.add(a + b, [(k, k + 1, len(a) + k + 1, len(a) + k) for k in range(len(a) - 1)])
    for q in range(nsw + 1):                                       # jabots: a gather and a tassel between the swags
        x = -half + q * wsw
        x = min(max(x, -half + .06), half - .06)
        fringe.lathe([(1e-4, top + .02), (.045, top + .01), (.05, top - .03), (.03, top - .06), (.036, top - .075), (.05, top - .22), (1e-4, top - .22)], x, yf - .20, 12)
    finish(fringe, "Drape Fringe", col, bevel=0, sharp=50)
    # the pole
    mb = MB()
    mb.mat = GOLD
    mb.tube([(-half, yf - .10, top - .005), (half, yf - .10, top - .005)], .024, 10)
    finish(mb, "Drape Pole", col, bevel=0, sharp=50)
    return out


# ---------------------------------------------------------------- the alcove's crest, the armillary's foot, the vault's bars
KING = [(.300, 0), (.300, .065), (.262, .095), (.262, .130), (.205, .165), (.150, .260), (.118, .400), (.110, .490), (.180, .520),
        (.180, .556), (.128, .580), (.136, .615), (.192, .745), (.158, .778), (.060, .806), (.036, .818)]      # half width, height; 1 with its cross


def crest(col):
    """On the alcove's back wall: a stone roundel with the king in gold, a laurel branch on either side, a raised frame."""
    yw, cz = G["AL_BACK"], 1.61
    stone, gold = MB(), MB()
    gold.mat = GOLD
    stone.M = Matrix.Translation((0, yw, cz)) @ Matrix.Rotation(math.pi / 2, 4, "X")     # its z: out of the wall
    stone.lathe([(1e-4, .012), (.268, .012), (.274, .020), (.282, .046), (.296, .056), (.314, .056), (.326, .044), (.332, .028), (.350, .026), (.360, .014), (.360, -.02)], 0, 0, 56)
    stone.M = Matrix.Identity(4)
    x1, z0, z1, w, d = 1.36, 1.095, 2.44, .06, .024                 # the frame round it all: seen between the drapes
    for s in (-1, 1):
        a, b = sorted((s * x1, s * (x1 - w)))
        stone.box(a, b, yw - d, yw + .01, z0, z1)
    stone.box(-x1 + w, x1 - w, yw - d, yw + .01, z0, z0 + w)
    stone.box(-x1 + w, x1 - w, yw - d, yw + .01, z1 - w, z1)
    finish(stone, "Crest Stone", col, bevel=.7, segs=2)
    gold.tube([(.270 * math.cos(TAU * k / 48), yw - .020, cz + .270 * math.sin(TAU * k / 48)) for k in range(49)], .009, 6, False)
    # the king: turned, then pressed flat
    tall, foot = .455, cz - .228
    gold.lathe([(max(r, 1e-4) * tall, foot + z * tall) for r, z in KING] + [(1e-4, foot + .820 * tall)], 0, yw - .010, 28, sy=.42)
    for hw, a, b, d in ((.030, .80, 1.0, .036), (.082, .875, .935, .032)):
        gold.box(-hw * tall, hw * tall, yw - d, yw - .004, foot + a * tall, foot + b * tall)
    # laurel: an oval sweep from under the roundel up its sides, leaves in pairs, smaller to the tip
    for s in (-1, 1):
        at = lambda t: Vector((s * .70 * math.sin(t), 0, cz - .405 * math.cos(t) + .02))
        way = [at(math.radians(5 + 118 * i / 60)) for i in range(61)]
        gold.tube([(p.x, yw - .016, p.z) for p in way[::3]], .0095, 6)
        run = np.concatenate([[0], np.cumsum([(b - a).length for a, b in zip(way, way[1:])])])
        n = 13
        for k in range(n + 1):
            i = int(np.clip(np.searchsorted(run, run[-1] * (k + .35) / (n + .35)), 1, 60))
            p, t = way[i], (way[i] - way[i - 1]).normalized()
            size = 1 - .42 * k / n
            for turn in ((0,) if k == n else (-1, 1)):
                a = math.radians(40) * turn
                u = Vector((t.x * math.cos(a) - t.z * math.sin(a), 0, t.x * math.sin(a) + t.z * math.cos(a)))
                v = Vector((-u.z, 0, u.x))
                long, wide = .145 * size, .062 * size
                q = lambda a_, b_, h: tuple(p + u * (a_ * long) + v * (b_ * wide) + Vector((0, yw - h, 0)))
                rim = [q(.02, 0, .012), q(.30, .5, .010), q(.68, .40, .013), q(1, 0, .020), q(.68, -.40, .013), q(.30, -.5, .010)]
                gold.add(rim + [q(.34, 0, .036), q(.72, 0, .038), q(.5, 0, -.01)],
                         [(0, 1, 6), (1, 2, 7, 6), (2, 3, 7), (3, 4, 7), (4, 5, 6, 7), (5, 0, 6)] + [((i_ + 1) % 6, i_, 8) for i_ in range(6)])
            if k % 3 == 1:
                gold.sphere((p.x - t.z * .034 * s, yw - .022, p.z + t.x * .034 * s), .017, 10, 6)
    finish(gold, "Crest Gold", col, bevel=0, sharp=40)


def armillary_foot(col):
    """A moulded foot round the plain blocks Armillary.fbx stands on (half .55 and .45 wide, .36 and .48 high)."""
    y, z = 12.6, G["LAND_Z"]
    mb = MB()
    for half, a, b in ((.70, -.01, .10), (.64, .10, .15), (.585, .15, .345), (.63, .345, .40), (.50, .40, .487)):
        mb.box(-half, half, y - half, y + half, z + a, z + b)
    finish(mb, "Armillary Foot", col, bevel=1.4, segs=2)


def cut_bars(o):
    """The purlins run the hall's whole length in one piece, their ends in the end walls: corners every 2 m, clear of the ribs."""
    p = G["bay_scale"]()[0]
    first = G["FRONT_COL"][1]
    ribs = [G["BACK_Y"] - .2, (G["BACK_Y"] + first) / 2] + [first - k * p / 2 for k in range(2 * G["BAYS"] + 1)]
    ribs = sorted(r for r in ribs if r > G["HALL_FRONT"] - .01)
    ys = [a + (b - a) * k for a, b in zip(ribs, ribs[1:]) for k in (.25, .75)]
    bm = bmesh.new()
    bm.from_mesh(o.data)
    before = len(bm.faces)
    for y in ys:
        faces = [f for f in bm.faces if min(v.co.y for v in f.verts) < y - .5 and max(v.co.y for v in f.verts) > y + .5]
        geom = set(faces)
        for f in faces:
            geom.update(f.verts)
            geom.update(f.edges)
        bmesh.ops.bisect_plane(bm, geom=list(geom), dist=1e-5, plane_co=(0, y, 0), plane_no=(0, 1, 0))
    print("VAULT bars cut at", len(ys), "places:", before, "->", len(bm.faces), "faces")
    bm.to_mesh(o.data)
    bm.free()
    o.data.update()


# ---------------------------------------------------------------- lanterns
def lanterns(col):
    """The kit's wall lantern (kit_build.part_LT), its solid middle left out: the glass is its own object with the
    flame's glow painted in Unity. The glass's uv: u round it (one pane each 1/6), v up it."""
    Z = lambda py: (722 - py) * U                                   # the part's foot at 0
    X = lambda px: px * U - _lc
    metal, glass_v, glass_f, glass_uv = MB(), [], [], []
    metal.mat = GOLD
    for M in LANTERNS:
        mb = metal
        mb.M = M
        ax = LT_AX
        mb.box(X(607), X(625), 2 * U, 8 * U, Z(722), Z(586))
        keep = mb.M
        mb.M = keep @ Matrix.Translation((X(616), 2 * U, Z(692.5))) @ Matrix.Diagonal((10 * U, 3 * U, 15.5 * U, 1))
        mb.sphere((0, 0, 0), 1.0, 16, 10)
        mb.M = keep
        arm = [(X(612), 0, Z(600))]
        for i in range(1, 13):
            t = i / 12
            arm.append((X(612 - 34 * t), 0, Z(600 - 18 * math.sin(math.pi * t * .8))))
        curl = [(X(574 + 9 * math.cos(a)), 0, Z(578 + 9 * math.sin(a))) for a in np.linspace(0, -1.6 * math.pi, 14)]
        mb.tube(arm + curl, 2.6 * U, 8, True)
        mb.tube([(X(ax), 0, Z(590)), (X(ax), 0, Z(598))], 2 * U, 8)
        mb.sphere((X(ax), 0, Z(596)), 4 * U, 10, 6)
        mb.lathe([(1e-4, Z(626)), (40 * U, Z(626)), (40 * U, Z(622)), (36 * U, Z(619)), (11 * U, Z(603)), (6 * U, Z(600)), (1e-4, Z(600))], X(ax), 0, 6, a0=math.pi / 6)
        for k in range(6):
            a = math.pi / 6 + k * math.pi / 3
            mb.tube([(X(ax) + 31.5 * U * math.cos(a), 31.5 * U * math.sin(a), Z(630)), (X(ax) + 22.5 * U * math.cos(a), 22.5 * U * math.sin(a), Z(680))], 2.2 * U, 6)
            b = a + math.pi / 3                                    # a bar across each pane, a third down
            q = lambda ang, f: (X(ax) + (22.5 + 9 * f) * U * math.cos(ang), (22.5 + 9 * f) * U * math.sin(ang), Z(680 - 50 * f))
            mb.tube([q(a, .70), q(b, .70)], .9 * U, 5)
        mb.lathe([(1e-4, Z(697)), (8 * U, Z(697)), (22 * U, Z(688)), (25 * U, Z(684)), (25 * U, Z(679)), (1e-4, Z(679))], X(ax), 0, 6, a0=math.pi / 6)
        mb.lathe([(1e-4, Z(706)), (3 * U, Z(704)), (3 * U, Z(697)), (1e-4, Z(697))], X(ax), 0, 10)
        mb.sphere((X(ax), 0, Z(713)), 6.5 * U, 12, 8)
        low = [(X(608), 0, Z(693))]
        for i in range(1, 11):
            t = i / 10
            low.append((X(608 - 31 * t), 0, Z(693 - 6 * math.sin(math.pi * t))))
        mb.tube(low, 2.4 * U, 8)
        for k in range(6):
            a, b = math.pi / 6 + k * math.pi / 3, math.pi / 6 + (k + 1) * math.pi / 3
            q = lambda ang, f: M @ Vector((X(ax) + (21.4 + 9 * f) * U * math.cos(ang), (21.4 + 9 * f) * U * math.sin(ang), Z(680 - 50 * f)))
            i0 = len(glass_v)
            glass_v += [tuple(q(a, 0)), tuple(q(b, 0)), tuple(q(b, 1)), tuple(q(a, 1))]
            glass_f.append((i0, i0 + 1, i0 + 2, i0 + 3))
            glass_uv += [(k / 6, 0), ((k + 1) / 6, 0), ((k + 1) / 6, 1), (k / 6, 1)]
    metal.M = Matrix.Identity(4)
    finish(metal, "Lantern Metal", col, bevel=0, sharp=40)
    me = bpy.data.meshes.new("Lantern Glass")
    me.from_pydata(glass_v, [], glass_f)
    uv = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        for li in poly.loop_indices:
            uv.data[li].uv = glass_uv[me.loops[li].vertex_index]
    o = bpy.data.objects.new("Lantern Glass", me)
    col.objects.link(o)
    # the flame's place in each lantern: Unity puts the flame, the halo and the flicker there
    for i, M in enumerate(LANTERNS):
        p = M @ Vector((X(LT_AX), 0, Z(657)))
        print("FLAME %d  unity (%.3f, %.3f, %.3f)  scale %.2f" % (i, p.x, p.z, p.y, M.to_scale().z))
    return o


# ---------------------------------------------------------------- the side windows' glass: one sheet a window
def window_sheets(col):
    g = G
    _, sh, sv = g["bay_scale"]()
    px, zr = (lambda n: n * sh), (lambda row: (g["REF_FLOOR"] - row) * sv)
    a, f = px(45), px(9)
    ai = a - f
    z0, z_apex = zr(506) + f, zr(251)
    z_sp = z_apex - a
    off = px(85)
    piers = g["bay_piers"]()
    bays = [(p, q) for p, q in zip([g["FRONT_COL"][1]] + piers[:-1], piers)]
    v, fc, uvs = [], [], []
    height = z_sp + ai - z0
    for s in (-1, 1):
        for y0, y1 in bays:
            uc = (y0 + y1) / 2
            for e in (-1, 1):
                cy = uc + e * off
                out = [(-ai, z0), (ai, z0)] + [(ai * math.cos(math.pi * i / 24), z_sp + ai * math.sin(math.pi * i / 24)) for i in range(25)]
                i0 = len(v)
                for dy, z in out:                                  # the picture holds two windows side by side
                    v.append((s * (g["SIDE_X"] + .087), cy + dy, z))
                    uvs.append(((dy / (2 * ai) + .5 + (e > 0)) / 2, (z - z0) / height))
                loop = list(range(i0, i0 + len(out)))
                fc.append(tuple(loop if s < 0 else loop[::-1]))
    me = bpy.data.meshes.new("Window Glass")
    me.from_pydata(v, [], fc)
    uv = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        for li in poly.loop_indices:
            uv.data[li].uv = uvs[me.loops[li].vertex_index]
    o = bpy.data.objects.new("Window Glass", me)
    col.objects.link(o)
    me.update()
    for p in me.polygons:
        want = -1 if p.center.x > 0 else 1
        if p.normal.x * want < 0:
            p.flip()
    print("WINDOW half %.3f  z %.3f..%.3f  spring %.3f  diamond w %.3f h %.3f  y %s" % (ai, z0, z_sp + ai, z_sp, ai, 42.5 * sv, [round((p + q) / 2, 2) for p, q in bays]))
    return o


# ---------------------------------------------------------------- build
G["clear_se"]()
_, root = G["se_scene"]()
bpy.context.scene.collection.children.link(root)
colr = lambda n: G["se_col"](n)
stair, shell, gate, vaultc, floorc = colr("Stair"), colr("Shell"), colr("Gate"), colr("Vault"), colr("Floor")
G["base_and_dais"](stair)
for s in (-1, 1):
    G["flights"](stair, s)
    G["railing"](stair, s)
    G["corner_block"](stair, s)
for n in ("Carpet L", "Carpet R"):
    bpy.data.objects.remove(bpy.data.objects[n], do_unlink=True)
for s in (-1, 1):
    stair_carpet(stair, s)
G["balcony"](stair)
drapes(stair)
crest(stair)
armillary_foot(stair)
G["back_wall"](stair)
G["side_walls"](shell)
for n in ("Window Glass Light", "Window Glass Blue"):
    bpy.data.objects.remove(bpy.data.objects[n], do_unlink=True)
window_sheets(shell)
G["vault"](vaultc)
cut_bars(bpy.data.objects["Vault Ribs"])
G["decor"](stair)
G["gate_end"](gate)
mortar(stair)
lanterns(shell)
mb = MB()
mb.add([(-9.5, -25.0, 0), (9.5, -25.0, 0), (9.5, 15.5, 0), (-9.5, 15.5, 0)], [(0, 1, 2, 3)])
finish(mb, "Floor", floorc, bevel=0)
runner(floorc, "Runner Gate", -23.86, -7.4)
runner(floorc, "Runner Stair", -1.5, 6.575)
# the rose's glass: one disc behind the tracery with the panes painted on it (HK_Rose), 20 000 triangles of panes before
panes = [bpy.data.objects[n] for n in ("Rose Glass Gold", "Rose Glass Red", "Rose Glass Blue", "Rose Glass Amber")]
glass_y = max((o.location + v.co).y for o in panes for v in o.data.vertices)
print("ROSE glass y %.3f" % glass_y)
for o in panes:
    bpy.data.objects.remove(o, do_unlink=True)
ROSE_HALF = 2.4984
me = bpy.data.meshes.new("Rose Glass")
ring = [(ROSE_HALF * 1.004 * math.cos(TAU * i / 64), ROSE_HALF * 1.004 * math.sin(TAU * i / 64)) for i in range(64)]
me.from_pydata([(0, glass_y, G["ROSE_Z"])] + [(a, glass_y, G["ROSE_Z"] + b) for a, b in ring], [], [(0, 1 + i, 1 + (i + 1) % 64) for i in range(64)])
uvl = me.uv_layers.new(name="UVMap")
for poly in me.polygons:
    for li in poly.loop_indices:
        c = me.vertices[me.loops[li].vertex_index].co
        uvl.data[li].uv = (c.x / (2 * ROSE_HALF) + .5, (c.z - G["ROSE_Z"]) / (2 * ROSE_HALF) + .5)
if me.polygons[0].normal.y > 0:
    me.flip_normals()
stair.objects.link(bpy.data.objects.new("Rose Glass", me))
# the tracery is seen from 28 m: a third of its triangles draw the same window
tr = bpy.data.objects["Rose Tracery"]
d = tr.modifiers.new("Thin", "DECIMATE")
d.ratio = .34

# every modifier applied, one mesh an object
def askew(was, me, limit, put=False, say=None):
    """Where a wall turns round an opening, Blender's bevel sets the wall's corner on the wrong side of the opening's edge: the
    edge then runs aslant, out of the pier that hides it, a dotted line on the pier's side. A bevelled face lies inside the
    face it came from ("src"), so a corner outside it goes back in. How many such corners there are; put: and put them back."""
    src = np.empty(len(me.polygons), np.int32)
    me.attributes["src"].data.foreach_get("value", src)
    bm = bmesh.new()
    bm.from_mesh(was)
    bm.faces.ensure_lookup_table()
    wrong = {}
    for f in me.polygons:
        g = bm.faces[src[f.index]]
        if g.normal.dot(f.normal) < .9995:                         # the strip along an edge
            continue
        for v in f.vertices:
            P = me.vertices[v].co
            l = min(g.loops, key=lambda l: (l.vert.co - P).length_squared)
            for m in (l, l.link_loop_prev):                        # the two edges of the old face that meet there
                if len(m.edge.link_faces) != 2 or m.edge.calc_face_angle(0) <= limit:
                    continue
                into = g.normal.cross(m.link_loop_next.vert.co - m.vert.co).normalized()
                off = into.dot(P - m.vert.co)
                if off < -2e-4:
                    wrong[(v, tuple(round(c, 3) for c in into))] = into * (-2 * off)
                    if say is not None:
                        say.append("%.2f %.2f %.2f by %.1f mm" % (*P, -2000 * off))
    if put:
        for (v, _), move in wrong.items():
            me.vertices[v].co += move
        me.update()
    bm.free()
    return len(wrong)


def run_on(o):
    """A wall built of boxes: where two of them stand side by side in one plane the wall runs on, and a worn edge there is a hair
    crack from the floor to the cornice, across every course. Those edges stay sharp."""
    b = next((m for m in o.modifiers if m.type == "BEVEL"), None)
    if b is None:
        return
    me = o.data
    tree = BVHTree.FromPolygons([v.co for v in me.vertices], [tuple(f.vertices) for f in me.polygons], epsilon=0.0)
    bm = bmesh.new()
    bm.from_mesh(me)
    worn, whole = np.zeros(len(me.edges), np.float32), 0
    for e in bm.edges:
        if len(e.link_faces) != 2 or e.calc_face_angle(0) <= b.angle_limit:
            continue
        worn[e.index] = 1
        for l in e.link_loops:
            n, a, c = l.face.normal, l.vert.co, l.link_loop_next.vert.co
            out = (c - a).cross(n).normalized() * .003
            for t in np.linspace(.04, .96, 12):
                at, k, g, _ = tree.find_nearest(a.lerp(c, float(t)) + out, 2e-4)
                if g is not None and g != l.face.index and k.dot(n) > .9995:
                    worn[e.index] = 0
        whole += worn[e.index] == 0
    bm.free()
    at = me.attributes.get("bevel_weight_edge") or me.attributes.new("bevel_weight_edge", "FLOAT", "EDGE")
    at.data.foreach_set("value", worn)
    b.limit_method = "WEIGHT"
    print("RUN ON %-20s %d edges left sharp" % (o.name, whole))


for n in ("Gate Wall", "Corner Block L", "Corner Block R"):
    run_on(bpy.data.objects[n])
bpy.context.view_layer.update()
dg = bpy.context.evaluated_depsgraph_get()
objs = [o for c in root.children for o in c.objects if o.type == "MESH"]
take = lambda o: bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
fresh = {}
for me in {o.data for o in objs if o.modifiers}:
    me.attributes.new("src", "INT", "FACE").data.foreach_set("value", np.arange(len(me.polygons), dtype=np.int32))
bpy.context.view_layer.update()
dg = bpy.context.evaluated_depsgraph_get()
for o in objs:
    if not o.modifiers and o.data.users <= 1:
        continue
    fresh[o] = take(o)
    b = next((m for m in o.modifiers if m.type == "BEVEL"), None)
    if b is None or o.name not in ("Gate Wall", "Corner Block L", "Corner Block R"):      # where it shows; elsewhere a moulding
        continue                                                   # lies against the slanting edge, and a gap would open beside it
    n = askew(o.data, fresh[o], b.angle_limit)
    if n and b.segments > 1:                                       # the round edge's middle would stay behind
        b.segments = 1
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get()
        fresh[o] = take(o)
    if n:
        where = []
        n = askew(o.data, fresh[o], b.angle_limit, True, where)
        print("ASKEW %-22s %d corners put back, %d left; %s" % (o.name, n, askew(o.data, fresh[o], b.angle_limit), " | ".join(where[:6])))
for o, me in fresh.items():
    if "src" in me.attributes:
        me.attributes.remove(me.attributes["src"])
    o.modifiers.clear()
    o.data = me


# ---------------------------------------------------------------- classes and texture coordinates
def faces_np(me):
    n = len(me.polygons)
    no, ce = np.empty(n * 3, np.float32), np.empty(n * 3, np.float32)
    me.polygons.foreach_get("normal", no)
    me.polygons.foreach_get("center", ce)
    mi = np.empty(n, np.int32)
    me.polygons.foreach_get("material_index", mi)
    ls, lt = np.empty(n, np.int32), np.empty(n, np.int32)
    me.polygons.foreach_get("loop_start", ls)
    me.polygons.foreach_get("loop_total", lt)
    return no.reshape(-1, 3), ce.reshape(-1, 3), mi, ls, lt


def face_islands(me):
    n = len(me.vertices)
    par = np.arange(n)
    e = np.empty(len(me.edges) * 2, np.int32)
    me.edges.foreach_get("vertices", e)
    e = e.reshape(-1, 2)
    while True:                                                    # pointer jumping
        a, b = par[e[:, 0]], par[e[:, 1]]
        lo = np.minimum(a, b)
        new = par.copy()
        np.minimum.at(new, a, lo)
        np.minimum.at(new, b, lo)
        new = new[new]
        if (new == par).all():
            break
        par = new
    v = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", v)
    ls = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("loop_start", ls)
    return np.unique(par[v[ls]], return_inverse=True)[1]


# ---------------------------------------------------------------- pieces turned inside out
# some sheets of the old kit look away from the hall (the game looks through them): pictures from all over the hall tell which
def turn_round(rounds=2):
    r = np.random.default_rng(5)
    eyes = [(-.28, -12.5, 1.72), (.47, -13.1, 1.8), (0, -4.45, 2.0), (0, -15, 2.4), (5, -9, 2.2), (-5, -9, 2.2), (0, -21, 1.8), (6, 2, 3), (-6, 2, 3), (0, 5, 4), (0, 8.6, 1.4), (0, -23, 3.5)]
    eyes += [(r.uniform(-6.5, 6.5), r.uniform(-20, 5), r.uniform(.4, 5)) for _ in range(8)]
    for k in range(rounds):
        pts, polys, own, isl, n = [], [], [], [], 0
        for o in objs:
            me = o.data
            co = np.empty(len(me.vertices) * 3, np.float32)
            me.vertices.foreach_get("co", co)
            m = np.array(o.matrix_basis)
            pts.append(co.reshape(-1, 3) @ m[:3, :3].T + m[:3, 3])
            polys += [tuple(v + n for v in p.vertices) for p in me.polygons]
            isl.append(face_islands(me))
            own.append(len(me.polygons))
            n += len(me.vertices)
        pic = hall_seen.Pictures(np.concatenate(pts), polys, cull=False)
        front, back = np.zeros(len(polys) + 1), np.zeros(len(polys) + 1)
        for e in eyes:
            f, b_ = pic.take(e, (1600, 800))
            c = np.bincount(f.ravel(), minlength=len(front))
            d = np.bincount(f.ravel(), b_.ravel(), len(front))
            front += c - d
            back += d
        pic.close()
        at = 1
        turned = 0
        for o, count, i in zip(objs, own, isl):
            fr, ba = np.bincount(i, front[at:at + count]), np.bincount(i, back[at:at + count])
            at += count
            wrong = (ba > fr) & (ba > 8)
            if not wrong.any():
                continue
            turned += int(wrong.sum())
            print("TURNED %-22s %d of %d pieces, %d pixels showed a back%s" % (o.name, wrong.sum(), len(fr), ba[wrong].sum(), " (own normals lost)" if o.data.has_custom_normals else ""))
            bm = bmesh.new()
            bm.from_mesh(o.data)
            bm.faces.ensure_lookup_table()
            bmesh.ops.reverse_faces(bm, faces=[bm.faces[q] for q in np.nonzero(wrong[i])[0]])
            bm.to_mesh(o.data)
            bm.free()
            o.data.update()
        print("ROUND %d: %d pieces turned, %d pixels showed a back, %.0f s" % (k, turned, back[1:].sum(), time.time() - T0))
        if not turned:
            break


turn_round()

WOOD = ("GateLeaf_L Door", "GateLeaf_R Door")
OWN_UV = ("Carpet", "Runner", "Drape L", "Drape R", "Swag", "Window Glass", "Lantern Glass", "Rose Glass")
_, _SH, _SV = G["bay_scale"]()
ZS = lambda row: (G["REF_FLOOR"] - row) * _SV
Y = lambda v, a: np.abs(v - a) < 2e-3
rngs = np.random.default_rng(1136)
report = {}
for o in objs:
    me = o.data
    name = o.name
    no, ce, mi, ls, lt = faces_np(me)
    cls = np.full(len(ce), CLS["stone"], np.int32)
    ax, ay, az = np.abs(ce[:, 0]), ce[:, 1], ce[:, 2]
    if name == "Back Wall":
        cls[Y(ay, 15.5) & (no[:, 1] < -.99)] = CLS["blocks"]
    elif name == "Side Walls":
        cls[Y(ax, 9.5) & (np.abs(no[:, 0]) > .99)] = CLS["blocks"]
    elif name.startswith("Corner Block"):
        in_h = (az > .5) & (az < 5.56)
        cls[in_h & (no[:, 1] < -.99) & (Y(ay, 9.0) | Y(ay, 9.5))] = CLS["blocks"]
        cls[in_h & (np.abs(no[:, 0]) > .99) & Y(ax, 7.0)] = CLS["blocks"]
    elif name == "Balcony":
        cls[(no[:, 1] < -.99) & (Y(ay, 11.0) | Y(ay, 12.0)) & (az < 3.2)] = CLS["blocks"]
    elif name.startswith("Flight Side"):
        cls[:] = CLS["blocks"]
    elif name == "Gate Wall":
        cls[(no[:, 1] > .99) & Y(ay, -25.0)] = CLS["blocks"]
    elif name == "Floor":
        cls[:] = CLS["marble"]
    elif name.startswith(("Carpet", "Runner")):
        cls[:] = CLS["carpet"]
    elif name.startswith(("Drape L", "Drape R", "Swag")):
        cls[:] = CLS["velvet"]
    elif name in WOOD:
        cls[:] = CLS["wood"]
    elif name == "Window Glass":
        cls[:] = CLS["window"]
    elif name == "Lantern Glass":
        cls[:] = CLS["lamp"]
    elif name.startswith("Rose Glass"):
        cls[:] = CLS["rose"]
    elif name == "Vault Glass":
        cls[:] = CLS["vault"]
    elif name == "Gate Passage End":
        cls[:] = CLS["passage"]
    mats = [m.name if m else "" for m in me.materials]
    for i, m in enumerate(mats):
        if m == "Paint Gold":
            cls[mi == i] = CLS["gold"]
        elif m == "Paint Red":
            cls[mi == i] = CLS["velvet"]
    if name.startswith("Drape") and "Cords" in name or name in ("Drape Fringe",):
        cls[:] = CLS["trim"]
    at = me.attributes.new("cls", "INT", "FACE")
    at.data.foreach_set("value", cls)
    # texture coordinates in metres
    if name.startswith(OWN_UV):
        me.uv_layers[0].name = "UVMap"
    else:
        while me.uv_layers:
            me.uv_layers.remove(me.uv_layers[0])
        uvl = me.uv_layers.new(name="UVMap")
        nl = len(me.loops)
        vi = np.empty(nl, np.int32)
        me.loops.foreach_get("vertex_index", vi)
        co = np.empty(len(me.vertices) * 3, np.float32)
        me.vertices.foreach_get("co", co)
        co = co.reshape(-1, 3)
        if any(abs(v) > 1e-6 for v in o.location):
            co = co + np.array(o.location, np.float32)
        p = co[vi]
        fi = np.repeat(np.arange(len(ce)), lt)
        n = no[fi]
        k = np.abs(n).argmax(1)
        s_ = np.sign(np.take_along_axis(n, k[:, None], 1)[:, 0])
        s_[s_ == 0] = 1
        u = np.where(k == 0, s_ * p[:, 1], np.where(k == 1, -s_ * p[:, 0], p[:, 0]))
        w = np.where(k == 2, p[:, 1], p[:, 2])
        c = cls[fi]
        if name.startswith("Flight Side"):                         # along the flight, then round the drum
            tc = G["turn_c"](-1 if name.endswith("L") else 1)
            ang = np.arctan2(p[:, 1] - tc.y, -np.sign(tc.x) * (p[:, 0] - tc.x))
            u = np.where(p[:, 1] > tc.y + 1e-4, tc.y + ang * G["R_IN"] * 1.0, p[:, 1])
            w = p[:, 2]
        elif name == "Columns":                                    # round the shaft: no seam between one flute and the next
            for side in (-1, 1):
                of = np.sign(p[:, 0]) == side
                mid = (p[of].min(0) + p[of].max(0)) / 2
                m = of & (np.abs(n[:, 2]) < .8)
                a, b = (np.arctan2(q[:, 1] - mid[1], -(q[:, 0] - mid[0]) * side) for q in (p[m], ce[fi][m]))
                u[m] = (b + (a - b + np.pi) % (2 * np.pi) - np.pi) * .56
                w[m] = p[m, 2]
        # the courses start on the moulding below them
        base = np.zeros(nl, np.float32)
        if name == "Back Wall":
            base = np.full(nl, 3.51)
        elif name.startswith("Corner Block"):
            base = np.full(nl, .58)
        elif name == "Balcony":
            base = np.full(nl, 1.08)
        elif name == "Side Walls":
            base = np.full(nl, ZS(551))
        elif name == "Gate Wall":
            base = np.full(nl, .70)
        block = c == CLS["blocks"]
        uv = np.stack([u, w], 1)
        uv[block, 1] -= base[block]
        isl = face_islands(me)
        cell = rngs.uniform(0, 1, (isl.max() + 1, 2)).astype(np.float32)
        plain = (c == CLS["stone"]) | (c == CLS["gold"]) | (c == CLS["velvet"]) | (c == CLS["trim"])
        uv[plain] += cell[isl[fi]][plain] * 2.0                       # each stone its own piece of rock
        tile = np.select([block, c == CLS["stone"], c == CLS["marble"], c == CLS["wood"]], [4.0, 2.0, 6.4, .9 * 2 ** .5], 1.0)
        uv = uv / tile[:, None]
        uvl.data.foreach_set("uv", uv.astype(np.float32).ravel())
    area = np.empty(len(ce), np.float32)
    me.polygons.foreach_get("area", area)
    tri = lt - 2
    for i, cn in enumerate(CLASSES):
        m = cls == i
        if m.any():
            r = report.setdefault(cn, [0, 0.0])
            r[0] += int(tri[m].sum())
            r[1] += float(area[m].sum())
    print("OBJ %-26s %7d tris  %s" % (name, int(tri.sum()), {CLASSES[i]: int((cls == i).sum()) for i in np.unique(cls)}))
for cn, (t, a) in report.items():
    print("CLASS %-8s %7d tris %8.1f m2" % (cn, t, a))
print("TRIS", sum(t for t, _ in report.values()))
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=OUT, compress=False)
print("WROTE", OUT, "in %.1f s" % (time.time() - T0))
