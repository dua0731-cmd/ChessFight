"""Royal clock tower wall module (R1098, ct-shell, 2026-12-14): the one source of the clock tower's stone - the tower's
walls, the yard's walls, the gate tower, the porch and the bridge's piers - so every wall reads as the same cream ashlar
(PLAN.md 2). ct-shell owns this file; ct-upper / ct-lower import it and ask ct-shell for changes.

    import sys; sys.path.insert(0, r"<this folder>"); import ct_walls as w

What it builds (read off CT_A01 and concept A; the sheet's windowed bay is ~8 m wide at the tower's scale):
  - every stone is its own rounded block (A01's puffed cream ashlar), standing a few cm proud of the wall face, its front
    UV'd onto one whole stone drawn in CT_Stone, so the tile's joints never cross a modelled stone.
  - facade(): an outer wall face: a foundation, a projecting plinth, the lower ashlar of big blocks, a string course, the
    upper ashlar of near-square stones with arched windows (honey-wood frame, opaque glass, a voussoir ring, a sill band),
    impost bands at the arches' springing, a cornice of corbels under a projecting cap - holes (doors, the dial) cut out.
  - battlement(): A01's third piece: a course, the gold band, merlons of four stones (both faces dressed).
  - corner_pier(): A01's second piece: a square pier of small interlocked courses, every fourth course big proud blocks,
    a plinth, a cap and the gold finial (finial() alone too).
  - inner_face(): the inside: flatter, bigger stones, a storey of recessed arched niches (concept A's cutaway floors),
    honey-wood posts, a beam and knee braces with gold studs (A01's sixth piece, frame_bay(); hook()).
  - door(): a doorway exactly the builder's opening: jamb quoins, a flat arch of voussoirs over it, a round relieving arch
    over that with a honey-wood tympanum; the threshold flush with the floor.
  - arch_window(): the A01 window (also alone, e.g. a gate tower's).
  - slates(): royal-blue slates on a sloped rectangle (A01's long roof); pyramid() the spire's four faces; crest() the
    gold ridge with finials.

Frames: a face is built in its own frame - x along the wall, z up (the builder's y), y = 0 the collider's face, the viewer
at -y, the wall body back to y = THICK. frame(p0, p1) puts it on the wall from p0 to p1 (Blender xy) with the viewer on the
run's right. Blender (x, y, z) = Unity (x, z, y) (ct_kit.at). Stones stand at most 0.06 m proud on faces beside a walk;
the string course, plinth and cornice of outer faces more (nobody walks there) - see each function.
"""
import json, math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k   # noqa: E402
import bpy, bmesh   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

# ------------------------------------------------------------------ the builder's sizes (RoyalClockTowerBuilder)
THICK = .5               # Wall
WALL_TOP = 23.2          # WallTop
DEEP = -2.5              # Deep (the walls' foot)
TOP_Y = 22.0             # TopY (the top walks)

# ------------------------------------------------------------------ the outer face's storeys (A01's bay at the tower)
# A01's bay is 2.4 times as tall as it is wide: at the tower's 23.2 m it is ~9.7 m wide (1 px of the cell = 0.047 m)
PLINTH = (0.0, 1.3)      # the projecting plinth course (A01: a course and a half, its top edge rounded)
LOWER = (1.3, 7.6)       # big blocks: courses of ~1.1 m, 1.5 .. 2.4 wide (A01: five courses, four across the bay)
LOWER_STONE = (1.1, 1.5, 2.4)
STRING = (7.6, 8.6)      # the string course (A01 between the plain lower wall and the windowed upper wall)
UPPER = (8.6, 20.0)      # smaller stones: courses of ~0.78 m, 0.9 .. 1.5 wide (A01: 13 courses string to cornice)
UPPER_STONE = (.78, .9, 1.5)
CORNICE = (20.0, WALL_TOP)   # corbels (the ends' bigger) under a thick projecting cap, a thin coping
WIN = dict(w=4.0, sill=9.5, spring=16.0, ring=.8, frame=.6, band=14.4)   # the A01 window at the tower (4 wide, 8.5 tall);
# band: the top of the impost band either side (A01: two thirds of the way from the sill to the springing, ~0.95 tall)
JOINT = .018             # the gap between two stones (A01's joints: hairlines, the stones nearly touching)
# 12-16: core()'s quads divide its metre UVs by the tile (3 m) and the Unity material divides by it again, so the core's
# drawn stones came out 3 m wide - they show round the inner faces' arches (between the ring and the next course) as giant
# pillows. Inner faces' cores now take plain metre UVs (the tile at its 3 m, drawn stones ~1 m like the wall's); the
# outer faces' cores are left as they are (they are in Unity and not re-exported).
INNER_CORE_UV = 1.0

SLOTS = ("stone", "wood", "gold", "glass", "iron", "slate", "brass", "sand", "walnut", "enamel", "bronze", "ivory",
         "rope", "ink", "mortar")   # every mesh's slot order (unused ones dropped)
STONE, WOOD, GOLD, GLASS, IRON, SLATE, BRASS, SAND, WALNUT, ENAMEL, BRONZE, IVORY, ROPE, INK, MORTAR = range(len(SLOTS))
_TILES = {}
try:
    _TILES.update({n: s["tile"] for n, s in json.load(open(os.path.join(k.LIB, "ct_textures.json"), encoding="utf-8")).items()})
except OSError:
    pass
TILE = {i: _TILES.get(k.SLOTS[k.slot_key(s)][0], 1.0) for i, s in enumerate(SLOTS)}   # metres a tile, by slot index


def _rects(px):
    """Pixel boxes of the 1024 tile (x0, y0 from the top, x1, y1) -> texture rects (u0, v0, u1, v1)."""
    return [(x0 / 1024.0, 1 - y1 / 1024.0, x1 / 1024.0, 1 - y0 / 1024.0) for x0, y0, x1, y1 in px]


# the whole stones drawn in CT_Stone_Albedo (inside their joints): a modelled stone's faces take one
STONE_RECTS = _rects([(30, 12, 354, 248), (372, 12, 694, 248), (714, 12, 1014, 248), (166, 268, 506, 504),
                      (524, 268, 832, 504), (26, 524, 354, 760), (370, 524, 686, 760), (704, 524, 1016, 760),
                      (156, 778, 476, 1014), (494, 778, 826, 1014)])
# the slates drawn in CT_Slate_Albedo (a modelled slate takes one, its rounded bottom at the rect's bottom)
SLATE_RECTS = _rects([(8, 8, 248, 160), (264, 8, 498, 160), (512, 8, 748, 160), (760, 8, 1016, 160),
                      (150, 178, 398, 330), (410, 178, 650, 330), (664, 178, 908, 330),
                      (10, 348, 256, 500), (268, 348, 506, 500), (518, 348, 764, 500), (776, 348, 1016, 500)])
RECT_SLOTS = (STONE, SLATE)


# ------------------------------------------------------------------ mesh building

class Mesh:
    """A bmesh being filled with pieces, each with its own UVs; .obj() makes the object."""

    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")

    def add(self, src, uv_src):
        vmap = {v: self.bm.verts.new(v.co) for v in src.verts}
        for f in src.faces:
            try:
                nf = self.bm.faces.new([vmap[v] for v in f.verts])
            except ValueError:
                continue
            nf.material_index = f.material_index
            nf.smooth = f.smooth
            for l0, l1 in zip(f.loops, nf.loops):
                l1[self.uv].uv = l0[uv_src].uv
        src.free()

    def transformed(self, matrix):
        self.bm.transform(matrix)
        return self

    def obj(self, name, collection=None, matrix=None, weighted=True):
        me = self.mesh(name)
        ob = bpy.data.objects.new(name, me)
        (collection or bpy.context.scene.collection).objects.link(ob)
        if matrix is not None:
            ob.matrix_world = matrix
        if weighted:
            _weighted(ob)
        return ob

    def mesh(self, name):
        """The mesh datablock with only the slots its faces use (in SLOTS order)."""
        used = sorted({f.material_index for f in self.bm.faces})
        remap = {u: i for i, u in enumerate(used)}
        for f in self.bm.faces:
            f.material_index = remap[f.material_index]
        me = bpy.data.meshes.new(name)
        self.bm.normal_update()
        self.bm.to_mesh(me)
        self.bm.free()
        for u in used:
            me.materials.append(k.slot(SLOTS[u]))
        return me


def _weighted(ob):
    if "WeightedNormal" not in ob.modifiers:
        m = ob.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
        m.keep_sharp = True
        m.weight = 100
    return ob


def _uv_project(bm, uvl, faces, centre, a_s, a_t, a_d, ext, rect, tile, fill=.96):
    """Box-project `faces` round `centre` on the piece's own axes (a_s across, a_t up, a_d depth) into one texture rect:
    the piece's ext (s, t) fills `fill` of the rect, its aspect kept within 1.5."""
    rw, rh = rect[2] - rect[0], rect[3] - rect[1]
    ks, kt = rw / max(ext[0], 1e-3) * fill, rh / max(ext[1], 1e-3) * fill
    if ks > kt * 1.5:
        ks = kt * 1.5
    if kt > ks * 1.5:
        kt = ks * 1.5
    cu, cv = (rect[0] + rect[2]) * .5, (rect[1] + rect[3]) * .5
    for f in faces:
        n = f.normal
        ds, dt, dd = abs(n.dot(a_s)), abs(n.dot(a_t)), abs(n.dot(a_d))
        for l in f.loops:
            p = l.vert.co - centre
            if dd >= ds and dd >= dt:
                s, t = p.dot(a_s), p.dot(a_t)
            elif ds >= dt:
                s, t = p.dot(a_d), p.dot(a_t)
            else:
                s, t = p.dot(a_s), p.dot(a_d)
            l[uvl].uv = ((cu + s * ks) * tile, (cv + t * kt) * tile)


def metre_uvs(bm, uvl, faces, origin=(0.0, 0.0, 0.0), grain=None):
    """Box-projected metre UVs (the library tiles are metre-tiled); grain: the axis the tile's u follows (CT_Wood's
    planks run along u) - a post's grain runs up, a beam's along."""
    o = Vector(origin)
    for f in faces:
        n = f.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        a, b = [i for i in range(3) if i != ax]
        if grain is not None and grain == b:
            a, b = b, a
        for l in f.loops:
            p = l.vert.co - o
            l[uvl].uv = (p[a], p[b])


def add_bm(m, bm, mat=None, matrix=None, uvs="metre", smooth=None, grain=None):
    """Merge a bmesh (ct_kit.lathe / prism / sweep ...) into Mesh m: transformed by `matrix`, all faces `mat` unless
    None, metre UVs (or its own layer when uvs is None)."""
    if matrix is not None:
        bm.transform(matrix)
    bm.normal_update()
    if mat is not None:
        for f in bm.faces:
            f.material_index = mat
    if smooth is not None:
        for f in bm.faces:
            f.smooth = smooth
    uvl = bm.loops.layers.uv.active or bm.loops.layers.uv.new("UVMap")
    if uvs == "metre":
        metre_uvs(bm, uvl, bm.faces, grain=grain)
    m.add(bm, uvl)


def _box_bm(x0, x1, y0, y1, z0, z1, mat):
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    vs = {(i, j, l): bm.verts.new((x, y, z)) for i, x in enumerate((x0, x1)) for j, y in enumerate((y0, y1))
          for l, z in enumerate((z0, z1))}
    for q in (((0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1)), ((1, 1, 0), (0, 1, 0), (0, 1, 1), (1, 1, 1)),
              ((0, 1, 0), (0, 0, 0), (0, 0, 1), (0, 1, 1)), ((1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1)),
              ((0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)), ((0, 1, 0), (1, 1, 0), (1, 0, 0), (0, 0, 0))):
        bm.faces.new([vs[c] for c in q]).material_index = mat
    return bm, uvl


def _finish(bm, bev, seg, rng, tilt, push, hide=None, profile=.5):
    """Bevel every edge (the puffed stone), a hand-set wobble, drop the hidden faces (hide(face) -> True)."""
    mat = next(iter(bm.faces)).material_index
    if bev > 1e-4:
        bmesh.ops.bevel(bm, geom=list(bm.verts) + list(bm.edges), offset=bev, offset_type="OFFSET", segments=seg,
                        profile=profile, affect="EDGES", clamp_overlap=True)
        for f in bm.faces:
            f.material_index = mat
    if rng is not None and (tilt or push):
        c = sum((v.co for v in bm.verts), Vector()) / len(bm.verts)
        r = (Matrix.Rotation(math.radians(rng.uniform(-tilt, tilt)), 3, "X") @
             Matrix.Rotation(math.radians(rng.uniform(-tilt * .5, tilt * .5)), 3, "Y") @
             Matrix.Rotation(math.radians(rng.uniform(-tilt, tilt)), 3, "Z"))
        dy = rng.uniform(-push, push)
        for v in bm.verts:
            v.co = c + r @ (v.co - c) + Vector((0, dy, 0))
    bm.normal_update()
    if hide is not None:
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if hide(f)], context="FACES")
    for f in bm.faces:
        f.smooth = True


def block(m, x0, x1, z0, z1, y0, y1=THICK, mat=STONE, bev=None, seg=2, rng=None, tilt=.08, push=.003, back=True,
          rect=None, grain=None, profile=.5):
    """A rounded block into Mesh m: x0..x1 along, z0..z1 up, y0 (front) .. y1 (back). bev None: a stone's own round
    (13 % of its smaller face side, at most 0.12). back: drop the faces facing +y (into the wall). STONE / SLATE take one
    drawn stone / slate of their tile on their own axes; other slots metre UVs along `grain` (the longest side)."""
    if bev is None:
        bev = min(.065, .05 * min(x1 - x0, z1 - z0)) if mat == STONE else .03   # (A01: a small round, tight joints)
    bm, uvl = _box_bm(x0, x1, y0, y1, z0, z1, mat)
    b = min(bev, (x1 - x0) * .4, (z1 - z0) * .4, (y1 - y0) * .4)
    hide = (lambda f: f.normal.y > .5 and f.calc_center_median().y > y1 - b - .01) if back else None
    _finish(bm, b, seg, rng, tilt if mat == STONE else 0, push if mat == STONE else 0, hide, profile)
    if mat in RECT_SLOTS:
        rects = STONE_RECTS if mat == STONE else SLATE_RECTS
        r = rect or (rng or random).choice(rects)
        _uv_project(bm, uvl, bm.faces, Vector(((x0 + x1) * .5, (y0 + y1) * .5, (z0 + z1) * .5)), Vector((1, 0, 0)),
                    Vector((0, 0, 1)), Vector((0, 1, 0)), (x1 - x0, z1 - z0), r, TILE[mat])
    else:
        ext = (x1 - x0, y1 - y0, z1 - z0)
        metre_uvs(bm, uvl, bm.faces, grain=grain if grain is not None else max(range(3), key=lambda i: ext[i]))
    m.add(bm, uvl)


def wedge(m, outline, y0, y1, mat=STONE, bev=.08, seg=2, rng=None, axes=None, back=True, tilt=.2, rect=None):
    """A prism of the convex outline [(x, z), ...] from y0 to y1, rounded; UVs on its own axes (a_s, a_t) or x / z."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    n = len(outline)
    area = sum(outline[i][0] * outline[(i + 1) % n][1] - outline[(i + 1) % n][0] * outline[i][1] for i in range(n))
    pts = outline if area < 0 else list(reversed(outline))
    fr = [bm.verts.new((x, y0, z)) for x, z in pts]
    bk = [bm.verts.new((x, y1, z)) for x, z in pts]
    bm.faces.new(list(reversed(fr))).material_index = mat
    bm.faces.new(bk).material_index = mat
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((fr[i], fr[j], bk[j], bk[i])).material_index = mat
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    short = min((Vector(pts[i]) - Vector(pts[(i + 1) % n])).length for i in range(n))
    b = min(bev, short * .35, (y1 - y0) * .35)
    hide = (lambda f: f.normal.y > .5 and f.calc_center_median().y > y1 - b - .01) if back else None
    _finish(bm, b, seg, rng, tilt if mat == STONE else 0, .004 if mat == STONE else 0, hide)
    a_s, a_t = axes or (Vector((1, 0, 0)), Vector((0, 0, 1)))
    c2 = sum((Vector(p) for p in pts), Vector((0, 0))) / n
    c = Vector((c2.x, (y0 + y1) * .5, c2.y))
    es = max(abs((Vector((x, 0, z)) - c).dot(a_s)) for x, z in pts) * 2
    et = max(abs((Vector((x, 0, z)) - c).dot(a_t)) for x, z in pts) * 2
    if mat in RECT_SLOTS:
        r = rect or (rng or random).choice(STONE_RECTS if mat == STONE else SLATE_RECTS)
        _uv_project(bm, uvl, bm.faces, c, a_s, a_t, Vector((0, 1, 0)), (es, et), r, TILE[mat])
    else:
        metre_uvs(bm, uvl, bm.faces)
    m.add(bm, uvl)


def quads(m, polys, y, mat=STONE, flip=False, uv_scale=1.0):
    """Flat faces at depth y from [(x, z), ...] polygons, facing -y (flip: +y); metre UVs."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    for poly in polys:
        n = len(poly)
        area = sum(poly[i][0] * poly[(i + 1) % n][1] - poly[(i + 1) % n][0] * poly[i][1] for i in range(n))
        pts = poly if (area > 0) != flip else list(reversed(poly))
        try:
            f = bm.faces.new([bm.verts.new((x, y, z)) for x, z in pts])
        except ValueError:
            continue
        f.material_index = mat
        for l in f.loops:
            l[uvl].uv = (l.vert.co.x / uv_scale, l.vert.co.z / uv_scale)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    m.add(bm, uvl)


def cylinder(m, p0, p1, r, mat=GOLD, seg=10, caps=True):
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    q = d.to_track_quat("Z", "Y")
    rings = [[bm.verts.new(p + q @ Vector((r * math.cos(2 * math.pi * i / seg), r * math.sin(2 * math.pi * i / seg), 0)))
              for i in range(seg)] for p in (p0, p1)]
    for i in range(seg):
        j = (i + 1) % seg
        f = bm.faces.new((rings[0][i], rings[0][j], rings[1][j], rings[1][i]))
        f.material_index, f.smooth = mat, True
        for l, (u, v) in zip(f.loops, ((i, 0), (i + 1, 0), (i + 1, 1), (i, 1))):
            l[uvl].uv = (u * 2 * math.pi * r / seg, v * d.length)
    if caps:
        for ring in rings:
            f = bm.faces.new(ring)
            f.material_index = mat
            for l in f.loops:
                l[uvl].uv = (l.vert.co.x, l.vert.co.z)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    m.add(bm, uvl)


def stud(m, centre, normal, r=.07, h=.05, mat=GOLD, seg=8):
    """A round-headed stud (A01's gold rivets on the wood frame)."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    c, n = Vector(centre), Vector(normal).normalized()
    q = n.to_track_quat("Z", "Y")
    ring = [bm.verts.new(c + q @ Vector((r * math.cos(2 * math.pi * i / seg), r * math.sin(2 * math.pi * i / seg), 0)))
            for i in range(seg)]
    mid = [bm.verts.new(c + q @ Vector((r * .75 * math.cos(2 * math.pi * i / seg), r * .75 * math.sin(2 * math.pi * i / seg), h * .7)))
           for i in range(seg)]
    top = bm.verts.new(c + n * h)
    for i in range(seg):
        j = (i + 1) % seg
        bm.faces.new((ring[i], ring[j], mid[j], mid[i])).material_index = mat
        bm.faces.new((mid[i], mid[j], top)).material_index = mat
    for f in bm.faces:
        f.smooth = True
        for l in f.loops:
            l[uvl].uv = (l.vert.co.x, l.vert.co.z)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    m.add(bm, uvl)


def _arc(cx, cz, r, a0, a1, n):
    return [(cx + r * math.cos(a0 + (a1 - a0) * i / n), cz + r * math.sin(a0 + (a1 - a0) * i / n)) for i in range(n + 1)]


def frame(p0, p1, z=0.0):
    """The matrix putting a face's frame (x along, -y the viewer) on the wall from p0 to p1 (Blender xy), the viewer on
    the run's right."""
    p0, p1 = Vector((p0[0], p0[1], z)), Vector((p1[0], p1[1], z))
    x = (p1 - p0).normalized()
    y = Vector((0, 0, 1)).cross(x)
    return Matrix(((x.x, y.x, 0, p0.x), (x.y, y.y, 0, p0.y), (0, 0, 1, p0.z), (0, 0, 0, 1)))


# ------------------------------------------------------------------ holes: what the ashlar stops round

class Hole:
    """Something set in a wall (a window, a door, the dial): half(z) -> its blocked x span (xa, xb) at height z, or None.
    passage: an opening right through (the core behind the stones gets a hole too: rect (x0, x1, z0, z1)).
    opening: a round-headed opening right through (cx, half, z0, spring): the core is cut to it (an open window)."""

    def __init__(self, span, passage=None, opening=None):
        self.span = span
        self.passage = passage
        self.opening = opening


def rect_hole(x0, x1, z0, z1, passage=False):
    return Hole(lambda z: (x0, x1) if z0 <= z <= z1 else None, (x0, x1, z0, z1) if passage else None)


def arch_hole(cx, half, z0, spring, r_out, half_low=None, passage=None):
    """A round-headed hole: half wide from z0 to the springing (half_low under it if given), a circle r_out over it."""
    def span(z):
        if z < z0:
            return None
        if z <= spring:
            h = half if half_low is None else half_low
            return (cx - h, cx + h)
        d = z - spring
        if d >= r_out:
            return None
        h = math.sqrt(r_out * r_out - d * d)
        return (cx - h, cx + h)
    return Hole(span, passage)


def circle_hole(cx, cz, r):
    def span(z):
        d = z - cz
        if abs(d) >= r:
            return None
        h = math.sqrt(r * r - d * d)
        return (cx - h, cx + h)
    return Hole(span)


def _blocked(holes, za, zb, shrink=.1):
    """The holes' x spans over the band za..zb (sampled), merged, shrunk by `shrink` (stones tuck under the surrounds)."""
    out = []
    for h in holes:
        lo, hi = None, None
        for t in (.12, .5, .88):
            s = h.span(za + (zb - za) * t)
            if s:
                lo = s[0] if lo is None else min(lo, s[0])
                hi = s[1] if hi is None else max(hi, s[1])
        if lo is not None and hi - lo > 2 * shrink:
            out.append((lo + shrink, hi - shrink))
    out.sort()
    merged = []
    for a, b in out:
        if merged and a <= merged[-1][1]:
            merged[-1] = (merged[-1][0], max(merged[-1][1], b))
        else:
            merged.append((a, b))
    return merged


def _fill(rng, lo, hi, wmin, wmax, avoid=(), gap=.3, tries=12):
    """Joints filling lo..hi with stones wmin..wmax wide, no joint within `gap` of one in `avoid` (the course below)."""
    xs = [lo]
    x = lo
    while hi - x > wmax:
        w = wmin
        for _ in range(tries):
            w = rng.uniform(wmin, wmax)
            if hi - (x + w) < wmin * .7:
                continue
            if all(abs(x + w - a) > gap for a in avoid):
                break
        x += w
        xs.append(x)
    if hi - x < wmin * .5 and len(xs) > 1:
        xs.pop()
    xs.append(hi)
    return xs


def ashlar(m, rng, x0, x1, z0, z1, course, wmin, wmax, front=0.0, holes=(), back=.3, proud=.006, bev=None,
           first_joints=None, seg=2, joint=JOINT):
    """Courses of stones from z0 to z1 between x0 and x1 (course: the target height; the courses share z0..z1 evenly),
    joints broken course to course, stopping round the holes. front: the stones' face (-y = proud of the wall face)."""
    n = max(1, int(round((z1 - z0) / course)))
    ch = (z1 - z0) / n
    prev = list(first_joints or ())
    for i in range(n):
        za, zb = z0 + i * ch, z0 + (i + 1) * ch
        spans, x = [], x0
        for a, b in _blocked(holes, za, zb):
            if b <= x0 or a >= x1:
                continue
            if a > x:
                spans.append((x, a))
            x = max(x, b)
        if x1 > x:
            spans.append((x, x1))
        joints = []
        for a, b in spans:
            if b - a < .12:
                continue
            xs = _fill(rng, a, b, wmin, wmax, prev) if b - a > wmin * 1.2 else [a, b]
            joints += xs
            for p, q in zip(xs, xs[1:]):
                block(m, p + joint * .5, q - joint * .5, za + joint * .5, zb - joint * .5,
                      front - rng.uniform(0, proud), front + back, rng=rng, bev=bev, seg=seg)
        prev = joints


def core(m, x0, x1, z0, z1, y=.16, holes=(), uv_scale=None):
    """The wall body behind the stones' joints (cream: A01's joints read light), with the passages cut out."""
    cuts = sorted([tuple(h.passage) + (None,) for h in holes if h.passage] +
                  [(o[0] - o[1], o[0] + o[1], o[2], o[3], o) for h in holes if getattr(h, "opening", None)
                   for o in [h.opening]], key=lambda c: c[0])
    polys = []
    x = x0
    for a, b, za, zb, arc in cuts:
        if a > x:
            polys.append([(x, z0), (a, z0), (a, z1), (x, z1)])
        if za > z0:
            polys.append([(a, z0), (b, z0), (b, za), (a, za)])
        if arc is None:
            if zb < z1:
                polys.append([(a, zb), (b, zb), (b, z1), (a, z1)])
        else:                 # over a round head: strips from the arc up to the top
            cx, r, _, sp = arc
            pts = _arc(cx, sp, r, math.pi, 0, 16)
            for (xa, za_), (xb, zb_) in zip(pts, pts[1:]):
                if z1 > max(za_, zb_):
                    polys.append([(xa, za_), (xb, zb_), (xb, z1), (xa, z1)])
        x = b
    if x1 > x:
        polys.append([(x, z0), (x1, z0), (x1, z1), (x, z1)])
    quads(m, polys, y, STONE, uv_scale=TILE[STONE] if uv_scale is None else uv_scale)


def core_cut(m, x0, x1, z0, z1, y=.16, holes=(), uv_scale=1.0):
    """core() for faces with holes stacked over one another (12-16: an inner face's niche under its window): the body
    in vertical strips between every hole edge (and the round heads' points), each strip with every hole that covers it
    cut out - core() takes one hole per x run. Same plane; metre UVs (see INNER_CORE_UV)."""
    cuts = []
    for h in holes:
        if h.passage:
            a, b, za, zb = h.passage
            cuts.append((a, b, za, lambda x, zb=zb: zb, ()))
        if getattr(h, "opening", None):
            cx, r, za, sp = h.opening
            pts = [p[0] for p in _arc(cx, sp, r, math.pi, 0, 16)]
            cuts.append((cx - r, cx + r, za,
                         lambda x, cx=cx, r=r, sp=sp: sp + math.sqrt(max(0.0, r * r - (x - cx) ** 2)), pts))
    xs = {x0, x1}
    for a, b, _, _, pts in cuts:
        xs.update(p for p in (a, b) + tuple(pts) if x0 < p < x1)
    xs = sorted(xs)
    polys = []
    for xa, xb in zip(xs, xs[1:]):
        if xb - xa < 1e-4:
            continue
        xm = (xa + xb) * .5
        spans = sorted((za, top(xa), top(xb)) for a, b, za, top, _ in cuts if a - 1e-6 <= xm <= b + 1e-6)
        ca = cb = z0
        for za, ta, tb in spans:
            za = min(za, z1)
            if za > max(ca, cb) + 1e-4:
                polys.append([(xa, ca), (xb, cb), (xb, za), (xa, za)])
            ca, cb = max(ca, min(ta, z1)), max(cb, min(tb, z1))
        if z1 > min(ca, cb) + 1e-4:
            polys.append([(xa, ca), (xb, cb), (xb, z1), (xa, z1)])
    quads(m, polys, y, STONE, uv_scale=uv_scale)


def course_row(m, rng, x0, x1, z0, z1, front, wmin, wmax, depth=None, bev=None, avoid=(), holes=(), back=True):
    """One course of long stones (a string course, a cap): x0..x1, front .. front + depth."""
    d = depth if depth is not None else THICK * .6 - front
    spans, x = [], x0
    for a, b in _blocked(holes, z0, z1, shrink=0.0):
        if b <= x0 or a >= x1:
            continue
        if a > x:
            spans.append((x, a))
        x = max(x, b)
    if x1 > x:
        spans.append((x, x1))
    out = []
    for a, b in spans:
        xs = _fill(rng, a, b, wmin, wmax, avoid) if b - a > wmin * 1.2 else [a, b]
        for p, q in zip(xs, xs[1:]):
            block(m, p + JOINT * .5, q - JOINT * .5, z0 + JOINT * .5, z1 - JOINT * .5, front, front + d, rng=rng,
                  bev=bev, back=back)
        out += xs
    return out


# ------------------------------------------------------------------ A01's pieces

def arch_window(m, rng, cx, sill=None, w=None, spring=None, ring=None, fr=None, sill_band=True, glass=True, nv=11,
                inner=False, open_=False, depth=.42):
    """The A01 window: an opening `w` wide from `sill` to the springing, round-headed; a honey-wood frame `fr` wide round
    it, opaque glass set back (a wall that is solid behind: never an opening the collider closes), a ring of nv voussoirs
    standing a little proud, a sill band of small stones under it. inner: the same window seen from inside the tower,
    nothing more than 0.06 proud (walks and floors run beside the inner faces).
    open_: A01's open window - no glass, the frame a casing `depth` deep (to the wall's back), a wood sill board, and the
    returned Hole carries `opening` so core() leaves the wall open behind it (the other face's window meets it).
    Returns the Hole for the ashlar round it."""
    k_ = .35 if inner else 1.0          # how far the pieces stand out
    w = w or WIN["w"]
    sill = WIN["sill"] if sill is None else sill
    spring = spring or WIN["spring"]
    ring = ring or WIN["ring"]
    fr = fr or WIN["frame"]
    r = w * .5
    ro = r + ring
    # voussoirs (A01: eleven, even, a little proud of the wall, rounded)
    for i in range(nv):
        a0, a1 = math.pi * i / nv + .01, math.pi * (i + 1) / nv - .01
        pts = [(cx + r * math.cos(a), spring + r * math.sin(a)) for a in (a0, a1)]
        pts += [(cx + ro * math.cos(a), spring + ro * math.sin(a)) for a in (a1, a0)]
        am = (a0 + a1) * .5
        wedge(m, pts, (-.05 - rng.uniform(0, .015)) * k_, .3, rng=rng, bev=.07,
              axes=(Vector((-math.sin(am), 0, math.cos(am))), Vector((math.cos(am), 0, math.sin(am)))))
    # springer stones under the ring's ends (A01: the ring sits on two stones level with the impost band)
    for s in (-1, 1):
        xa, xb = (cx - ro, cx - r) if s < 0 else (cx + r, cx + ro)
        block(m, xa + JOINT * .3, xb - JOINT * .3, spring - .75, spring - JOINT * .4, -.04 * k_, .3, rng=rng, bev=.07)
    # sill band: a projecting row of small stones under the opening, wider than the ring (A01)
    if sill_band:
        xs = _fill(rng, cx - ro - .35, cx + ro + .35, .7, 1.0)
        for p, q in zip(xs, xs[1:]):
            block(m, p + JOINT * .5, q - JOINT * .5, sill - .55, sill - .02, -.12 * k_ * .5, .3, rng=rng, bev=.08)
    # the honey-wood frame: a rectangle-section sweep round the opening (sill, jambs, the round head)
    path = [(cx - r + fr * .5, sill + fr * .5)]
    path += [(cx - r + fr * .5, spring)]
    path += _arc(cx, spring, r - fr * .5, math.pi, 0, 16)[1:]
    path += [(cx + r - fr * .5, sill + fr * .5)]
    sec = [(-fr * .5, -.16 * k_), (fr * .5, -.16 * k_), (fr * .5, depth), (-fr * .5, depth)]
    _frame_sweep(m, path, sec, WOOD)
    if open_:
        # the sill board: the casing's bottom, a little thicker and standing a little further out (A01)
        block(m, cx - r + .02, cx + r - .02, sill - .02, sill + fr * .95, -.26 * k_, depth, mat=WOOD, bev=.04,
              back=False, tilt=0, push=0)
        h = arch_hole(cx, r + .02, sill - .55, spring, ro, half_low=None)
        h.opening = (cx, r - fr * .5, sill + fr * .5, spring)
        return h
    # a lip of the frame showing the depth (the reveal), and the glass behind it
    if glass:
        g = [(cx - r + fr, sill + fr), (cx + r - fr, sill + fr)] + _arc(cx, spring, r - fr, 0, math.pi, 16)[1:-1] + \
            [(cx - r + fr, spring)]
        g = [(cx - r + fr, sill + fr), (cx + r - fr, sill + fr), (cx + r - fr, spring)] + \
            _arc(cx, spring, r - fr, 0, math.pi, 16)[1:-1] + [(cx - r + fr, spring)]
        quads(m, [g], .1, GLASS)
    return arch_hole(cx, r + .02, sill - .55, spring, ro, half_low=None)


def _frame_sweep(m, path, sec, mat):
    """A rectangle section `sec` [(s, d)] (s across the path in the wall's plane, d = y depth) swept along an open
    polyline `path` [(x, z)] in the wall's plane; mitred corners."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    rings = []
    n = len(path)
    for i, (x, z) in enumerate(path):
        p = Vector((x, z))
        if i == 0:
            t = (Vector(path[1]) - p).normalized()
        elif i == n - 1:
            t = (p - Vector(path[i - 1])).normalized()
        else:
            t = ((p - Vector(path[i - 1])).normalized() + (Vector(path[i + 1]) - p).normalized()).normalized()
        nrm = Vector((-t.y, t.x))
        scale = 1.0
        if 0 < i < n - 1:
            t0 = (p - Vector(path[i - 1])).normalized()
            scale = 1.0 / max(.3, nrm.dot(Vector((-t0.y, t0.x))))
        rings.append([bm.verts.new((x + nrm.x * s * scale, d, z + nrm.y * s * scale)) for s, d in sec])
    ns = len(sec)
    length = 0.0
    for i in range(n - 1):
        seglen = (Vector(path[i + 1]) - Vector(path[i])).length
        for j in range(ns):
            jj = (j + 1) % ns
            f = bm.faces.new((rings[i][j], rings[i][jj], rings[i + 1][jj], rings[i + 1][j]))
            f.material_index = mat
            for l, (u, v) in zip(f.loops, ((length, j * .3), (length, (j + 1) * .3), (length + seglen, (j + 1) * .3),
                                            (length + seglen, j * .3))):
                l[uvl].uv = (u, v)
        length += seglen
    for ring in (rings[0], rings[-1]):
        f = bm.faces.new(ring)
        f.material_index = mat
        for l in f.loops:
            l[uvl].uv = (l.vert.co.x, l.vert.co.y)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=.025, segments=1, affect="EDGES", clamp_overlap=True)
    for f in bm.faces:
        f.material_index = mat
        f.smooth = False
    m.add(bm, uvl)


def _reveal(m, cx, z0, spring, r, y0, y1):
    """The inner faces of an arched opening from y0 to y1 (stone)."""
    pts = [(cx + r, z0), (cx + r, spring)] + _arc(cx, spring, r, 0, math.pi, 16)[1:] + [(cx - r, z0)]
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    a = [bm.verts.new((x, y0, z)) for x, z in pts]
    b = [bm.verts.new((x, y1, z)) for x, z in pts]
    for i in range(len(pts) - 1):
        f = bm.faces.new((a[i], a[i + 1], b[i + 1], b[i]))
        f.material_index = STONE
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:   # facing into the opening
        if f.normal.dot(Vector((cx, 0, spring)) - f.calc_center_median()) < 0 and f.calc_center_median().z > z0 + .01:
            f.normal_flip()
    metre_uvs(bm, uvl, bm.faces)
    m.add(bm, uvl)


def impost_band(m, rng, x0, x1, z, holes=(), proud=.34):
    """A short projecting band at the arches' springing (A01: either side of the window, as far as the bay's edge)."""
    course_row(m, rng, x0, x1, z - .95, z, -proud, 1.0, 1.9, depth=.4 + proud, bev=.12, holes=holes)


def quoins(m, rng, x0, x1, z0, z1, course=UPPER_STONE[0], holes=(), side=None, proud=.035, alternate=True):
    """A strip of quoins x0..x1 from z0 to z1 (A01's bay edges): one stone a course, long and short by turns (the short
    one stops short of the strip's inner side), standing `proud`."""
    n = max(1, int(round((z1 - z0) / course)))
    ch = (z1 - z0) / n
    for i in range(n):
        za, zb = z0 + i * ch, z0 + (i + 1) * ch
        if any(p < x1 and x0 < q for p, q in _blocked(holes, za, zb)):   # only what crosses the strip itself
            continue
        short = (x1 - x0) * .35 if i % 2 and alternate else 0.0
        a, b = x0, x1
        if side == "left":
            b -= short
        elif side == "right":
            a += short
        else:
            a += short * .5
            b -= short * .5
        block(m, a + JOINT * .5, b - JOINT * .5, za + JOINT * .5, zb - JOINT * .5, -proud - rng.uniform(0, .008),
              .3, rng=rng)


def cornice(m, rng, x0, x1, z0=CORNICE[0], z1=CORNICE[1], corbel_every=2.6, ends=True, holes=(), lips=False):
    """A01's top (measured on the cell): one course of big cap blocks (1.3 tall, about a metre wide, standing 0.45 out
    and turning round the ends), its top the wall's flat top; square corbels under it (1.1 wide, 1.0 tall); at the ends
    bigger consoles - a block under the cap, then a front that drops straight and sweeps back into the wall in a cove
    (1.75 tall in all). lips: the cap's two end blocks stand a little higher, front to back (the sheet's loose piece)."""
    zcap0 = z1 - 1.3
    ashlar(m, rng, x0, x1, z0, zcap0, UPPER_STONE[0], 1.4, 2.2, holes=holes)
    n = max(1, int(round((x1 - x0) / corbel_every)))
    step = (x1 - x0) / n
    for i in range(n + 1):
        end = i in (0, n)
        if end and not ends:
            continue
        hw = .72 if end else .55
        x = min(max(x0 + i * step, x0 + hw), x1 - hw)
        if any(h.span(z) and h.span(z)[0] - hw < x < h.span(z)[1] + hw for h in holes for z in (zcap0 - .5, zcap0 - 1.6)):
            continue
        if not end:
            block(m, x - hw, x + hw, zcap0 - 1.0, zcap0 - JOINT * .5, -.32 - rng.uniform(0, .01), .3, rng=rng, bev=.07)
            continue
        zt = zcap0 - .55
        block(m, x - hw, x + hw, zt + JOINT * .5, zcap0 - JOINT * .5, -.4, .3, rng=rng, bev=.07)
        _console(m, rng, x, hw - .06, zt - JOINT * .5, zt - 1.2, .4)
    # the cap: big blocks, out past the ends (they turn the corner)
    course_row(m, rng, x0 - .45, x1 + .45, zcap0, z1 if not lips else z1, -.45, .95, 1.35, depth=.45 + THICK, bev=.1,
               holes=holes)
    if lips:
        for a, b in ((x0 - .45, x0 + .55), (x1 - .55, x1 + .45)):
            block(m, a, b, z1 - .02, z1 + .28, -.45, THICK, rng=rng, bev=.09, back=False)


def _console(m, rng, xc, hw, zt, zb, out):
    """A console under a cornice: across xc +- hw, its front `out` proud from zt straight down, then rounding back
    into the wall in a big quarter round down to zb (A01's end corbels: the round reads from above, lit)."""
    R = (zt - zb) * .72
    prof = [(-.3, zt), (out, zt), (out, zb + R)]
    for i in range(1, 9):
        t = -math.pi * .5 * i / 8
        prof.append((out - R + R * math.cos(t), zb + R + R * math.sin(t)))
    if prof[-1][0] > -.3:
        prof.append((-.3, zb))
    sm = Mesh()
    wedge(sm, prof, -hw, hw, rng=rng, bev=.06, back=False, tilt=0)
    # profile (u = out of the wall, z) extruded along x: u -> -y, the extrusion -> x
    sm.bm.transform(Matrix(((0, 1, 0, xc), (-1, 0, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1))))
    m.add(sm.bm, sm.uv)


def battlement(m, rng, x0, x1, z0=WALL_TOP, *, merlon=1.3, crenel=.95, base_h=.4, band_h=.32, merlon_h=1.35,
               depth=THICK, front=-.04, holes=(), end_merlons=True):
    """A01's battlement on a wall top: a thin course, the thick rounded gold band standing out, gold plates over the
    crenels, merlons of a body (two stones) under a cap of four (two by two, a little wider); both faces dressed (the
    inner face is seen from the walks). Built over x0..x1 at z0 (the wall's top), y front .. depth."""
    back = depth - front * .5
    xs = _fill(rng, x0, x1, .8, 1.4)
    for p, q in zip(xs, xs[1:]):
        block(m, p + JOINT * .5, q - JOINT * .5, z0 + JOINT * .3, z0 + base_h - JOINT * .5, front, back,
              rng=rng, bev=.06, back=False)
    zb = z0 + base_h
    # the gold band: a thick rounded bar standing out of both faces (A01)
    gb, uvl = _box_bm(x0 - .06, x1 + .06, front - .14, back + .1, zb, zb + band_h, GOLD)
    _finish(gb, .1, 3, None, 0, 0)
    metre_uvs(gb, uvl, gb.faces, grain=0)
    m.add(gb, uvl)
    zm = zb + band_h
    n = max(1, int(round((x1 - x0 + crenel) / (merlon + crenel)))) if end_merlons else \
        max(1, int(round((x1 - x0 - crenel) / (merlon + crenel))))
    span = n * merlon + (n - 1) * crenel if end_merlons else n * merlon + (n + 1) * crenel
    sc = (x1 - x0) / span
    mw, cw = merlon * sc, crenel * sc
    x = x0 if end_merlons else x0 + cw
    for i in range(n):
        zh = zm + .35
        if not any(h.span(zh) and h.span(zh)[0] < x + mw and x < h.span(zh)[1] for h in holes):
            zcap = zm + merlon_h * .55
            cut = x + mw * rng.uniform(.45, .55)
            for p, q in ((x, cut), (cut, x + mw)):      # the body: two stones
                block(m, p + JOINT * .5, q - JOINT * .5, zm, zcap - JOINT * .4, front + .03, back - .03,
                      rng=rng, bev=.06, back=False)
            ym = (front + back) * .5                     # the cap: two by two, wider
            for p, q in ((x - .06, x + mw * .5), (x + mw * .5, x + mw + .06)):
                for c, d in ((front - .06, ym), (ym, back + .06)):
                    block(m, p + JOINT * .4, q - JOINT * .4, zcap, zm + merlon_h, c + JOINT * .4, d - JOINT * .4,
                          rng=rng, bev=.07, back=False)
        x += mw + cw
    # the crenels' floor: gold plates on the band (A01)
    x = x0 + (mw if end_merlons else 0)
    for i in range(n - 1 if end_merlons else n + 1):
        gb, uvl = _box_bm(x - .02, x + cw + .02, front - .02, back + .02, zm - .02, zm + .16, GOLD)
        _finish(gb, .04, 2, None, 0, 0)
        metre_uvs(gb, uvl, gb.faces, grain=0)
        m.add(gb, uvl)
        x += cw + mw


def finial(m, cx, cy, z0, scale=1.0, plinth=True):
    """A01's gold finial: a square gold plinth of two steps, a wide bun, a waist, a round bulb, a small knob."""
    s = scale
    if plinth:
        for (h0, h1, r) in ((0, .16, .62), (.16, .3, .46)):
            gb, uvl = _box_bm(cx - r * s, cx + r * s, cy - r * s, cy + r * s, z0 + h0 * s, z0 + h1 * s, GOLD)
            _finish(gb, .04 * s, 2, None, 0, 0)
            metre_uvs(gb, uvl, gb.faces)
            m.add(gb, uvl)
        z0 += .3 * s
    prof = [(.0, 0), (.36, 0), (.38, .05), (.34, .12), (.22, .18), (.18, .24), (.3, .3), (.44, .42), (.48, .56),
            (.45, .7), (.36, .82), (.22, .9), (.13, .95), (.11, 1.0), (.15, 1.04), (.15, 1.08), (.1, 1.12),
            (.13, 1.18), (.16, 1.28), (.13, 1.38), (.06, 1.44), (.0, 1.46)]
    bm = k.lathe([(r * s, z * s) for r, z in prof], segments=20, mat=0)
    add_bm(m, bm, GOLD, Matrix.Translation((cx, cy, z0)), smooth=True)


def corner_pier(m, rng, x0, x1, y0, y1, z0, z1, *, course=.56, band_every=4, cap=True, finial_scale=1.0, hide=()):
    """A01's corner pier: a square pier x0..x1, y0..y1 (Blender-frame box) from z0 to z1: a two-step plinth, small
    courses (two stones a face, joints alternating), every `band_every`th course big blocks standing 0.12 proud (A01's
    interlocked quoins), a projecting cap of two courses and the gold finial. hide: faces not built ('-x', '+x', '-y',
    '+y': where the pier meets a wall)."""
    w, d = x1 - x0, y1 - y0
    # plinth: two steps
    for (za, zb, out) in ((z0, z0 + .5, .18), (z0 + .5, z0 + .9, .09)):
        block(m, x0 - out, x1 + out, za + JOINT * .3, zb - JOINT * .3, y0 - out, y1 + out, rng=rng, bev=.08, back=False)
    zc = z1 - (1.0 if cap else 0)
    zs = z0 + .9
    n = max(1, int(round((zc - zs) / course)))
    ch = (zc - zs) / n
    for i in range(n):
        za, zb = zs + i * ch + JOINT * .4, zs + (i + 1) * ch - JOINT * .4
        big = band_every and (i % band_every == band_every - 1)
        out = .17 if big else 0.0
        if big:
            zb = zs + (i + 1) * ch - JOINT * .4
        # a course: stones round the pier, the corner stone alternating which face it runs along
        alt = i % 2
        if alt == 0:
            pieces = [(x0, x0 + w * .55, y0, y0 + d * .5), (x0 + w * .55, x1, y0, y0 + d * .45),
                      (x0, x0 + w * .45, y0 + d * .5, y1), (x0 + w * .45, x1, y0 + d * .45, y1)]
        else:
            pieces = [(x0, x0 + w * .45, y0, y0 + d * .55), (x0 + w * .45, x1, y0, y0 + d * .5),
                      (x0, x0 + w * .5, y0 + d * .55, y1), (x0 + w * .5, x1, y0 + d * .5, y1)]
        for (a, b, c, e) in pieces:
            o = out + rng.uniform(0, .015)
            ga = a - o if a == x0 else a + JOINT * .5
            gb_ = b + o if b == x1 else b - JOINT * .5
            gc = c - o if c == y0 else c + JOINT * .5
            ge = e + o if e == y1 else e - JOINT * .5
            if big:   # A01: the band's blocks are taller than a course, reaching into the course below
                block(m, ga, gb_, za - ch * .35, zb, gc, ge, rng=rng, bev=.1, back=False)
            else:
                block(m, ga, gb_, za, zb, gc, ge, rng=rng, bev=.06, back=False)
    if cap:
        block(m, x0 - .14, x1 + .14, zc + JOINT * .3, zc + .45, y0 - .14, y1 + .14, rng=rng, bev=.08, back=False)
        block(m, x0 - .06, x1 + .06, zc + .45 + JOINT * .3, z1, y0 - .06, y1 + .06, rng=rng, bev=.08, back=False)
        finial(m, (x0 + x1) * .5, (y0 + y1) * .5, z1, scale=finial_scale)


def hook(m, cx, z, y=-.02, s=1.0):
    """A01's gold wall hook: a round plate, a bar out and down, curling up in front."""
    cylinder(m, (cx, y + .02, z), (cx, y - .04 * s, z), .14 * s, GOLD, seg=14)
    pts = [(cx, y - .04 * s, z), (cx, y - .12 * s, z - .1 * s), (cx, y - .15 * s, z - .32 * s)]
    rr = .12 * s
    c = (y - .15 * s - rr, z - .32 * s)          # the curl's centre, in front of the bar
    for i in range(1, 9):
        a = math.pi * i / 8                       # from the back of the curl, under, to the front
        pts.append((cx, c[0] + rr * math.cos(a), c[1] - rr * math.sin(a)))
    pts.append((cx, pts[-1][1], pts[-1][2] + .1 * s))
    for p, q in zip(pts, pts[1:]):
        cylinder(m, p, q, .045 * s, GOLD, seg=8)
    stud(m, (cx, pts[-1][1], pts[-1][2]), (0, 0, 1), .06 * s, .05 * s)


def wood(m, x0, x1, z0, z1, y0, y1, bev=.035, grain=None):
    block(m, x0, x1, z0, z1, y0, y1, mat=WOOD, bev=bev, back=False, grain=grain)


def frame_bay(m, x0, x1, z0, z1, *, post=.55, beam=.72, y0=-.3, y1=.12, braces=True, studs=True, posts=(True, True)):
    """A01's inner wall frame: honey-wood posts at x0 / x1, a beam over them at z1, curved knee braces, gold studs where
    they meet (the stone between them is the inner face's own ashlar)."""
    for i, (x, on) in enumerate(((x0, posts[0]), (x1, posts[1]))):
        if on:
            a, b = (x, x + post) if i == 0 else (x - post, x)
            wood(m, a, b, z0, z1 - beam, y0, y1, grain=2)
            # a foot plate (A01: gold shoe at the post's foot)
            block(m, a - .05, b + .05, z0, z0 + .55, y0 - .05, y1, mat=GOLD, bev=.03, back=False)
            if studs:
                stud(m, ((a + b) * .5, y0 - .05, z0 + .28), (0, -1, 0), .11, .07)
    wood(m, x0 - .3, x1 + .3, z1 - beam, z1, y0 - .06, y1, grain=0)
    if studs:
        for x in (x0 + post * .5, x1 - post * .5):
            stud(m, (x, y0 - .06, z1 - beam * .5), (0, -1, 0), .13, .08)
    if braces:
        for s in (-1, 1):
            xc = x0 + post if s < 0 else x1 - post
            L = min(1.6, (x1 - x0) * .28)
            # a quarter-round knee brace from the post to the beam (A01's curved brace)
            path = []
            for i in range(9):
                a = math.pi * .5 * i / 8
                px = xc - s * L * (1 - math.cos(a))   # from the post out along the beam
                pz = z1 - beam - L * (1 - math.sin(a))
                path.append((px, pz))
            path = [(xc, z1 - beam - L)] + [(xc - s * L * (1 - math.cos(a)), z1 - beam - L + L * math.sin(a) * 1.0)
                                             for a in [math.pi * .5 * i / 8 for i in range(1, 9)]]
            # the brace's inner edge is the curve; give it a section .2 across, its outer edge to the corner
            sec = [(-.16, y0 + .04), (.16, y0 + .04), (.16, y1 - .02), (-.16, y1 - .02)]
            _frame_sweep(m, [(x - s * .0, z) for x, z in _brace_curve(xc, z1 - beam, L, s)], sec, WOOD)


def _brace_curve(xc, zt, L, s):
    """A quarter arc from the post (xc, zt - L) to the beam (xc - s L, zt), bowed into the corner's opposite."""
    pts = []
    for i in range(9):
        a = math.pi * .5 * i / 8
        pts.append((xc - s * L * math.sin(a) * 1.0 + (-s) * 0, zt - L * math.cos(a)))
    # bow: an arc centred at (xc - s L, zt - L): x = xc - sL + sL cos, z = zt - L + L sin
    return [(xc - s * L + s * L * math.cos(a), zt - L + L * math.sin(a)) for a in
            [math.pi * .5 * i / 8 for i in range(9)]]


def niche(m, rng, cx, w, z0, spring, depth=.24, ring=.4, nv=9, y_face=0.0, courses=None, widths=(1.0, 1.8)):
    """A recessed round-headed niche (concept A's cutaway floors): its back `depth` into the wall, a voussoir ring flush
    with the face (never proud: these are inner faces beside the walks), stone reveals. Returns its Hole.
    courses: (z_base, course height) of the wall round it - the back's courses then run on the wall's own lines.
    12-16 (the user: the arched niches suddenly looked odd): the back sat behind the wall's core (y .12), so what showed
    was the core's metre tile - its 1 m drawn stones blown up. The Hole now carries `opening`, so core() is cut to the
    niche, and a cream backing behind the back's joints keeps the sky out."""
    r = w * .5
    ro = r + ring
    for i in range(nv):
        a0, a1 = math.pi * i / nv + .012, math.pi * (i + 1) / nv - .012
        pts = [(cx + r * math.cos(a), spring + r * math.sin(a)) for a in (a0, a1)]
        pts += [(cx + ro * math.cos(a), spring + ro * math.sin(a)) for a in (a1, a0)]
        am = (a0 + a1) * .5
        wedge(m, pts, y_face - .03, y_face + .3, rng=rng, bev=.06,
              axes=(Vector((-math.sin(am), 0, math.cos(am))), Vector((math.cos(am), 0, math.sin(am)))))
    # the back: ashlar set in (on the wall's courses when given), its backing, and the reveal
    if courses:
        zb, ch = courses
        za_, zt_ = zb + ch * math.floor((z0 - zb) / ch + 1e-6), zb + ch * math.ceil((spring + r - zb) / ch - 1e-6)
        ashlar(m, rng, cx - r, cx + r, za_, zt_, ch, widths[0], widths[1], front=y_face + depth, back=.08, proud=.0,
               bev=.04, seg=1, joint=.015)
    else:
        ashlar(m, rng, cx - r, cx + r, z0, spring + r, .8, widths[0], widths[1], front=y_face + depth, back=.08,
               proud=.0, bev=.04, seg=1, joint=.015)
    quads(m, [[(cx - r, z0)] + [(cx + r, z0)] + _arc(cx, spring, r, 0, math.pi, 16)], y_face + depth + .05, STONE,
          uv_scale=INNER_CORE_UV)
    _reveal(m, cx, z0, spring, r, y_face, y_face + depth + .02)
    h = arch_hole(cx, ro if False else r + .02, z0, spring, ro, half_low=r + .02)
    h.opening = (cx, r, z0, spring)
    return h


def _outside_arch(cx, spring, r):
    """A Hole that blocks everything OUTSIDE a round head (for the niche's back ashlar)."""
    def span(z):
        if z <= spring:
            return None
        d = z - spring
        if d >= r:
            return (cx - r - 1, cx + r + 1)
        h = math.sqrt(r * r - d * d)
        return (cx + h, cx + r + 1) if False else None
    return Hole(span)


def door(m, rng, x0, x1, z0, z1, *, jamb=.9, arch_ring=.7, tympanum=True, depth=THICK, sill_depth=None):
    """A doorway exactly the builder's opening x0..x1, z0..z1 (never narrowed): jamb quoins (alternating long and short,
    0.08 proud), a flat arch of seven voussoirs over the opening, a round relieving arch springing from its top with a
    honey-wood tympanum (gold studs), the reveal through the wall, a flush stone threshold. Returns the Hole."""
    cx, hw = (x0 + x1) * .5, (x1 - x0) * .5
    # jambs
    nq = max(2, int(round((z1 - z0) / .8)))
    qh = (z1 - z0) / nq
    for i in range(nq):
        long_ = i % 2 == 0
        for s in (-1, 1):
            a, b = (x0 - (jamb + .25 if long_ else jamb), x0) if s < 0 else (x1, x1 + (jamb + .25 if long_ else jamb))
            block(m, a + JOINT * .4, b - (JOINT * .4 if s < 0 else -0.0), z0 + i * qh + JOINT * .4,
                  z0 + (i + 1) * qh - JOINT * .4, -.08 - rng.uniform(0, .01), depth, rng=rng, bev=.09, back=False)
    # the flat arch: radiating voussoirs from a centre under the opening
    zt = z1 + .95
    focus = Vector((cx, z1 - 2.2 * hw))
    xs = [x0 - .45 + (x1 - x0 + .9) * i / 7 for i in range(8)]
    for i, (a, b) in enumerate(zip(xs, xs[1:])):
        def at(xb, z):
            d = Vector((xb, z1)) - focus
            t = (z - z1) / d.y
            return (xb + d.x * t, z)
        pts = [(a + JOINT * .3, z1), (b - JOINT * .3, z1), at(b - JOINT * .3, zt + (.1 if i == 3 else 0)),
               at(a + JOINT * .3, zt + (.1 if i == 3 else 0))]
        wedge(m, pts, -.1 - (.04 if i == 3 else 0), depth, rng=rng, bev=.08, back=False)
    # relieving arch and tympanum
    r_in = hw - .25
    ro = r_in + arch_ring
    if tympanum:
        nv = 11
        for i in range(nv):
            a0, a1 = math.pi * i / nv + .01, math.pi * (i + 1) / nv - .01
            pts = [(cx + r_in * math.cos(a), zt + r_in * math.sin(a)) for a in (a0, a1)]
            pts += [(cx + ro * math.cos(a), zt + ro * math.sin(a)) for a in (a1, a0)]
            am = (a0 + a1) * .5
            wedge(m, pts, -.07 - (.03 if i == nv // 2 else 0), .3, rng=rng, bev=.07,
                  axes=(Vector((-math.sin(am), 0, math.cos(am))), Vector((math.cos(am), 0, math.sin(am)))))
        # honey-wood tympanum: vertical boards in the half round, a gold stud row and a gold boss
        nb = 7
        for i in range(nb):
            a, b = cx - r_in + 2 * r_in * i / nb, cx - r_in + 2 * r_in * (i + 1) / nb
            xm = max(abs(a - cx), abs(b - cx))
            top = zt + math.sqrt(max(0.0, r_in * r_in - (min(abs(a - cx), abs(b - cx))) ** 2))
            pts = [(a + .02, zt), (b - .02, zt)]
            for xx in (b - .02, a + .02):
                pts.append((xx, zt + math.sqrt(max(0.0, r_in * r_in - (xx - cx) ** 2)) - .02))
            wedge(m, pts, .1, .2, mat=WOOD, bev=.02, back=False)
        wood(m, cx - r_in, cx + r_in, zt - .02, zt + .22, .04, .2, grain=0)
        for i in range(5):
            a = math.pi * (i + .5) / 5
            stud(m, (cx + (r_in - .35) * math.cos(a), .1, zt + (r_in - .35) * math.sin(a)), (0, -1, 0), .08, .06)
        stud(m, (cx, .08, zt + .35), (0, -1, 0), .2, .12)
    # the reveal (the opening's sides and soffit through the wall)
    m_rev = bmesh.new()
    uvl = m_rev.loops.layers.uv.new("UVMap")
    for (a, b, c, d) in (((x0, 0, z0), (x0, depth, z0), (x0, depth, z1), (x0, 0, z1)),
                         ((x1, depth, z0), (x1, 0, z0), (x1, 0, z1), (x1, depth, z1)),
                         ((x0, 0, z1), (x0, depth, z1), (x1, depth, z1), (x1, 0, z1))):
        f = m_rev.faces.new([m_rev.verts.new(p) for p in (a, b, c, d)])
        f.material_index = STONE
    m_rev.normal_update()
    metre_uvs(m_rev, uvl, m_rev.faces)
    m.add(m_rev, uvl)
    # threshold: flush with the floor (nothing to trip on)
    block(m, x0, x1, z0 - .3, z0, -.25, depth, rng=rng, bev=.03, seg=1, back=False, tilt=0, push=0)
    top = zt + ro if tympanum else zt
    return Hole(lambda z: (x0 - jamb - .2, x1 + jamb + .2) if z0 <= z <= z1 else
                ((x0 - .4, x1 + .4) if z1 < z <= zt else
                 ((cx - math.sqrt(max(0.0, ro * ro - (z - zt) ** 2)), cx + math.sqrt(max(0.0, ro * ro - (z - zt) ** 2)))
                  if zt < z < zt + ro and tympanum else None)),
                passage=(x0, x1, z0, z1))


def plinth(m, rng, x0, x1, z0=PLINTH[0], z1=PLINTH[1], proud=.12, holes=(), foundation=DEEP):
    """The foot of the wall: rough foundation blocks under the ground line (DEEP .. z0, 0.04 proud), then the plinth
    course standing `proud`, long stones, its top edge rounded (A01)."""
    if foundation is not None and foundation < z0 - .2:
        ashlar(m, rng, x0, x1, foundation, z0, 1.25, 1.6, 2.6, front=-.04, holes=holes)
    zm = z0 + (z1 - z0) * .6
    course_row(m, rng, x0 - proud, x1 + proud, z0, zm, -proud, 1.6, 2.6, depth=proud + .35, bev=.13, holes=holes)
    course_row(m, rng, x0 - proud * .5, x1 + proud * .5, zm, z1, -proud * .55, 1.4, 2.4, depth=proud + .35, bev=.12,
               holes=holes)


def string_course(m, rng, x0, x1, z0=STRING[0], z1=STRING[1], proud=.3, holes=()):
    """A01's string course: a thick band of long stones standing well out, rounded."""
    course_row(m, rng, x0, x1, z0, z1, -proud, 2.0, 3.2, depth=proud + .35, bev=.14, holes=holes)


# ------------------------------------------------------------------ A01's members (12-14: the main chat's wall study)
# The sheet's wall reads as a few big members on a thick body: the foot's two steps, the string course, the impost
# ears, the corbels and the cap slab are each rounded as one whole - a fat round on the nose and the outer corners,
# hairline joints inside - while the field stones between them stay small blocks. Heights measured on A01 at 23.2 m.
FOOT = ((0.0, 1.05, .5), (1.05, 1.8, .25))         # the plinth's two steps: z0, z1, out
LOW_FIELD = (1.8, 7.3, 4)                           # the lower storey: four courses of ~1.37
STRING_BAND = (7.3, 8.6, .55)                       # the string course (the sheet's strongest line)
UP_FIELD = (8.6, 20.7, .8)                          # the upper storey: courses of ~0.8
EARS = (13.6, 14.7, .45)                            # the impost ears, casing to corner
CORBEL_ZONE = (18.9, 20.7)                          # end brackets (a rounded console) and square corbels
CAP = (20.7, 22.4, .8)                              # the cap slab, its stones laid front to back
COPING = (22.4, WALL_TOP)                           # the raised coping at the top's back
FIELD_Q = .6                                        # a field stone's depth into the wall
LOW_OUT = .08                                       # what may stand out where a floor runs to the face (the yard)


def _ekey(e):
    a, b = e.verts[0].co, e.verts[1].co
    d = b - a
    ax = max(range(3), key=lambda i: abs(d[i]))
    if ax == 0:
        return ("x", round(a.y, 3), round(a.z, 3))
    if ax == 1:
        return ("y", round(a.x, 3), round(a.z, 3))
    return ("z", round(a.x, 3), round(a.y, 3))


def member_block(m, rng, x0, x1, z0, z1, y0, y1, passes, small=.022, back=True):
    """A stone of a member (band, cap, corbel): the box; each pass ([(axis, p, q), ...], radius, segments) rounds those
    edges (the member's nose and outer corners: a big round); every edge still sharp gets `small` (a joint: a line,
    not a groove). UVs onto one drawn stone, as block()."""
    bm, uvl = _box_bm(x0, x1, y0, y1, z0, z1, STONE)
    for keys, r, seg in passes:
        ks = {(t, round(p, 3), round(q, 3)) for t, p, q in keys}
        bm.normal_update()
        es = [e for e in bm.edges if _ekey(e) in ks and e.is_manifold and e.calc_face_angle(0) > math.radians(60)]
        if es:
            r = min(r, (x1 - x0) * .45, (z1 - z0) * .45, (y1 - y0) * .45)
            bmesh.ops.bevel(bm, geom=es + list({v for e in es for v in e.verts}), offset=r, segments=seg, profile=.5,
                            affect="EDGES", clamp_overlap=True)
    bm.normal_update()
    es = [e for e in bm.edges if e.is_manifold and e.calc_face_angle(0) > math.radians(60)]
    if es and small > 0:
        bmesh.ops.bevel(bm, geom=es + list({v for e in es for v in e.verts}), offset=small, segments=2, profile=.5,
                        affect="EDGES", clamp_overlap=True)
    for f in bm.faces:
        f.material_index = STONE
        f.smooth = True
    bm.normal_update()
    if back:
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.normal.y > .5 and f.calc_center_median().y > y1 - .05],
                         context="FACES")
    _uv_project(bm, uvl, bm.faces, Vector(((x0 + x1) * .5, (y0 + y1) * .5, (z0 + z1) * .5)), Vector((1, 0, 0)),
                Vector((0, 0, 1)), Vector((0, 1, 0)), (x1 - x0, z1 - z0), rng.choice(STONE_RECTS), TILE[STONE])
    m.add(bm, uvl)


def nose(z0, z1, y0, rt, rb, corners=()):
    """The passes of a member stone whose front is at y0: front-top edge round rt, front-bottom rb; corners: the x of
    the member's outer corners at this stone's ends (the vertical edge and the top's / bottom's return round too)."""
    top = [("x", y0, z1)]
    bot = [("x", y0, z0)]
    for c in corners:
        top += [("z", c, y0), ("y", c, z1)]
        bot += [("y", c, z0)]
    return [(top, rt, 4), (bot, rb, 3)]


def fill_cycle(a, b, cycle, start=0.0):
    """Joints from a to b, the lengths taken in turn from `cycle`, the first `start` shorter (half bond); a stump under
    45 % of a stone joins its neighbour."""
    xs, x, i, first = [a], a, 0, True
    while True:
        L = cycle[i % len(cycle)] - (start if first else 0.0)
        first = False
        i += 1
        if b - (x + L) < .45 * cycle[i % len(cycle)]:
            break
        x += L
        xs.append(x)
    xs.append(b)
    return xs


def _spans(holes, x0, x1, za, zb):
    spans, x = [], x0
    for a, b in _blocked(holes, za, zb, shrink=0.0):
        if b <= x0 or a >= x1:
            continue
        if a > x:
            spans.append((x, a))
        x = max(x, b)
    if x1 > x:
        spans.append((x, x1))
    return spans


def member_band(m, rng, x0, x1, z0, z1, out, cycle, rt, rb, *, depth=None, holes=(), turn=(False, False),
                round_ends=(False, False), back=True):
    """A projecting band (a plinth step, the string course, impost ears, the coping): its front `out` proud from x0 to
    x1, long stones with a fat rounded nose. turn: at that end the band runs on `out` past the end and its corner
    rounds (it turns round onto a return face); round_ends: the end rounds where it stops (no turn)."""
    depth = out + .55 if depth is None else depth
    a0 = x0 - (out if turn[0] else 0.0)
    a1 = x1 + (out if turn[1] else 0.0)
    za, zb = z0 + .01, z1 - .01
    for sa, sb in _spans(holes, a0, a1, z0, z1):
        if sb - sa < .25:
            continue
        xs = fill_cycle(sa, sb, cycle, rng.uniform(0, cycle[0] * .5))
        for p, q in zip(xs, xs[1:]):
            a, b = p + .01, q - .01
            cs = []
            if p <= a0 + 1e-6 and (turn[0] or round_ends[0]):
                cs.append(a)
            if q >= a1 - 1e-6 and (turn[1] or round_ends[1]):
                cs.append(b)
            member_block(m, rng, a, b, za, zb, -out, -out + depth, nose(za, zb, -out, rt, rb, cs), back=back)


def _bracket(m, rng, x0, x1, z0, z1, out):
    """A01's end bracket: a block under the cap and under it a console whose foot rounds back into the wall."""
    zm = z0 + (z1 - z0) * .45
    member_block(m, rng, x0 + .1, x1 - .1, z0, zm - .01, -out * .8, .3,
                 [([("x", -out * .8, z0)], (zm - z0) * .75, 5), ([("x", -out * .8, zm - .01)], .05, 2)])
    member_block(m, rng, x0, x1, zm, z1 - .01, -out, .3, nose(zm, z1 - .01, -out, .12, .08))


def _ear_spans(length, windows, r):
    """The impost ears' runs: from the wall's ends and the windows' casings to the next casing."""
    edges = [0.0]
    for c in sorted(windows):
        edges += [c - r, c + r]
    edges.append(length)
    return [(edges[i], edges[i + 1]) for i in range(0, len(edges), 2)]


def _face(m, rng, length, D, *, z0, windows, hs, bays, turn, low, foundation, window_holes, cap_cut=()):
    """The members and field of one face (front frame: the front at y = 0, the viewer at -y, the body to y = D)."""
    holes = [h for h in hs if h not in window_holes]
    # the foot: two rounded steps (out LOW_OUT where a floor runs to the face below 4 m)
    if foundation:
        ashlar(m, rng, 0.0, length, z0, 0.0, 1.2, 1.8, 2.6, front=-.3, back=.6, holes=hs)
    for za, zb, out in FOOT:
        cuts = [0.0] + [v for v in (low or ()) if 0.0 < v < length] + [length]
        for a, b in zip(cuts, cuts[1:]):
            flush = low is not None and low[0] <= (a + b) * .5 <= low[1]
            o = LOW_OUT if flush else out
            big = not flush
            member_band(m, rng, a, b, za, zb, o, (2.6, 2.2), .16 if big else .03, .07 if big else .02, holes=hs,
                        depth=o + min(.55, D - .02),
                        turn=(turn[0] and a == 0.0 and big, turn[1] and b == length and big),
                        round_ends=(big and a > 0.0, big and b < length))
    ashlar(m, rng, 0.0, length, FOOT[-1][1], LOW_FIELD[1], (LOW_FIELD[1] - FOOT[-1][1]) / LOW_FIELD[2], 1.9, 2.6,
           back=min(FIELD_Q, D - .2), holes=hs)
    member_band(m, rng, 0.0, length, STRING_BAND[0], STRING_BAND[1], STRING_BAND[2], (2.4, 2.1), .24, .11,
                holes=holes, turn=turn, depth=STRING_BAND[2] + min(.55, D - .02))
    ashlar(m, rng, 0.0, length, STRING_BAND[1], UP_FIELD[1], UP_FIELD[2], 1.0, 1.4, back=min(FIELD_Q, D - .2), holes=hs)
    # the impost ears: casing to casing / to the ends, round the corners
    r = WIN["w"] * .5 + .03
    for a, b in _ear_spans(length, windows, r):
        if b - a > .6:
            member_band(m, rng, a, b, EARS[0], EARS[1], EARS[2], (1.25, 1.05), .2, .09, depth=EARS[2] + .4,
                        holes=holes, turn=(turn[0] and a == 0.0, turn[1] and b == length),
                        round_ends=(a > 0.0, b < length))
    # the corbels: a bracket on every bay line (the ends' flush with the corner), two square ones between
    za, zc = CORBEL_ZONE
    lines = sorted({x for a, b in bays for x in (a, b)})

    def free(x0, x1):
        return not any(h.span(z) and h.span(z)[0] < x1 + .1 and x0 - .1 < h.span(z)[1] for h in hs
                       for z in (za + .2, zc - .2))
    for x in lines:
        a = min(max(x - .65, 0.0), length - 1.3)
        if free(a, a + 1.3):
            _bracket(m, rng, a, a + 1.3, za, zc - .01, .6)
    for a, b in bays:
        for t in (1 / 3, 2 / 3):
            cx = a + (b - a) * t
            if free(cx - .5, cx + .5):
                member_block(m, rng, cx - .5, cx + .5, 19.6, zc - .02, -.5, .3, nose(19.6, zc - .02, -.5, .1, .1))
    # the cap: headers from the front (0.8 out) to the back, the nose and corners round; the coping behind on top
    p = CAP[2]
    a0 = -p if turn[0] else 0.0
    a1 = length + p if turn[1] else length
    for sa, sb in _spans(holes + list(cap_cut), a0, a1, CAP[0], CAP[1]):
        if sb - sa < .3:
            continue
        xs = fill_cycle(sa, sb, (1.2, 1.05), rng.uniform(0, .5))
        for x0, x1 in zip(xs, xs[1:]):
            a, b = x0 + .01, x1 - .01
            cs = ([a] if x0 <= a0 + 1e-6 and turn[0] else []) + ([b] if x1 >= a1 - 1e-6 and turn[1] else [])
            member_block(m, rng, a, b, CAP[0], CAP[1], -p, D, [([("x", -p, CAP[1])] +
                         [k_ for c in cs for k_ in (("z", c, -p), ("y", c, CAP[1]))], .3, 4),
                         ([("x", -p, CAP[0])] + [("y", c, CAP[0]) for c in cs], .12, 3)], back=False)
    yc = max(0.0, (D - THICK) * .55)
    for sa, sb in _spans(holes + list(cap_cut), .0, length, COPING[0], COPING[1]):
        if sb - sa < .3:
            continue
        xs = fill_cycle(sa, sb, (2.0, 1.8), rng.uniform(0, .6))
        for x0, x1 in zip(xs, xs[1:]):
            a, b = x0 + .01, x1 - .01
            member_block(m, rng, a, b, COPING[0], COPING[1], yc, D, [([("x", yc, COPING[1])], .14, 3)], back=False)


def _return(m, rng, side, L, ext, windows=()):
    """A return face where a thick wall's end shows (side 'left' at x = 0, 'right' at x = L), from the front corner
    back `ext` (to where the thinner wall beside carries on): the bands and the field turned round the corner (the
    front's corner stones already cover the first 0.55 / FIELD_Q)."""
    sm = Mesh()
    srng = random.Random(rng.random())
    # in the return's own frame: x from the back (0) to the front corner (ext) for the left, mirrored for the right,
    # so that the viewer stands outside the end in both; the front's corner stones reach in from the corner
    def run(a_from_corner, b_from_corner):
        return (ext - b_from_corner, ext - a_from_corner) if side == "left" else (a_from_corner, b_from_corner)
    for za, zb, out in FOOT:
        a, b = run(.55, ext)
        if b - a > .25:
            member_band(sm, srng, a, b, za, zb, out, (1.7, 1.5), .16, .07)
    for (za, zb, n) in ((FOOT[-1][1], LOW_FIELD[1], LOW_FIELD[2]), (STRING_BAND[1], UP_FIELD[1], 0)):
        a, b = run(FIELD_Q, ext)
        if b - a > .25:
            course = (zb - za) / n if n else UP_FIELD[2]
            ashlar(sm, srng, a, b, za, zb, course, 1.0, 1.5, back=FIELD_Q)
    for (za, zb, out, rt, rb) in ((STRING_BAND[0], STRING_BAND[1], STRING_BAND[2], .24, .11),
                                  (EARS[0], EARS[1], EARS[2], .2, .09)):
        a, b = run(.55 if zb < 9 else .4, ext)
        if b - a > .25:
            member_band(sm, srng, a, b, za, zb, out, (1.4, 1.2), rt, rb, depth=out + (.55 if zb < 9 else .4))
    a, b = run(0.0, ext)
    core(sm, a, b, 0.0, CAP[0], y=.3)
    if side == "left":       # x_f = y', y_f = ext - s'
        M = Matrix(((0, 1, 0, 0), (-1, 0, 0, ext), (0, 0, 1, 0), (0, 0, 0, 1)))
    else:                    # x_f = L - y', y_f = s
        M = Matrix(((0, -1, 0, L), (1, 0, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))
    sm.bm.transform(M)
    m.add(sm.bm, sm.uv)


def facade(name, length, *, z0=DEEP, windows=(), holes=(), ext=0.0, returns=(), bays=None, low=None,
           seed=0, collection=None, matrix=None, foundation=True, open_windows=True, cap_cut=(), **_old):
    """An outer wall face x 0..length in ct_walls' frame (y = 0 the collider's outer face, the viewer at -y), built
    A01's way: the foot's two steps, four courses of big blocks, the string course, the upper storey with `windows`
    (centres x; open, their casings through the whole depth) and the impost ears, the corbels on the `bays` lines
    ([(x0, x1)]; default bays of about 8.6 m), the cap slab and the coping. The members round as wholes.
    ext: the modelled wall stands that much out of the collider's face (the thickness the sheet shows - outward only;
    the collider stays 0.5). returns: 'left' / 'right' ends that show, turned round back to the collider's face.
    low: (x0, x1) where a floor runs to the face: below 4 m nothing stands more than LOW_OUT out there.
    holes: Holes / callables m, rng -> Hole (door, dial, ...); cap_cut: Holes only the cap and coping stop at."""
    rng = random.Random(seed * 7919 + int(length * 10))
    m = Mesh()
    D = ext + THICK
    hs = [h(m, rng) if callable(h) else h for h in holes]
    wh = []
    for cx in windows:
        wh.append(arch_window(m, rng, cx, open_=open_windows, depth=D - .08))
    hs += wh
    if bays is None:
        n = max(1, int(round(length / 8.6)))
        bays = [(length * i / n, length * (i + 1) / n) for i in range(n)]
    turn = ("left" in returns, "right" in returns)
    _face(m, rng, length, D, z0=z0, windows=windows, hs=hs, bays=bays, turn=turn, low=low, foundation=foundation,
          window_holes=wh, cap_cut=cap_cut)
    for side in returns:
        _return(m, rng, side, length, ext, windows)
    core(m, 0.0, length, z0 if foundation else 0.0, CAP[0], y=.3, holes=hs)
    m.bm.transform(Matrix.Translation((0.0, -ext, 0.0)))
    return m.obj(name, collection, matrix)


def inner_face(name, length, storeys, *, z0=DEEP, top=WALL_TOP, holes=(), windows=(), seed=0, collection=None,
               matrix=None, course=.9, hooks=True, open_windows=True):
    """An inner wall face x 0..length (frame: viewer at -y = inside the tower). storeys: [(z_a, z_b, kind, bays)]:
      'plain'   ashlar only;
      'niches'  a round-headed niche recessed in each bay (concept A's ground floor);
      'frames'  A01's sixth piece in every bay (concept A's machine room and bell loft): honey-wood posts on the bay
                lines with gold feet, a beam over them studded in gold, curved knee braces, a big recessed arch in the
                bay, now and then A01's gold hook;
      'parapet' ashlar under a coping (the top walks' side).
    windows: the outer face's windows as seen inside (centres x, A01's size). The stones are bigger and flatter than
    outside (A01's sixth piece) and nothing stands more than 0.08 proud: walks and floors run beside these faces.
    holes: Holes / callables m, rng -> Hole."""
    rng = random.Random(seed * 104729 + int(length * 10))
    m = Mesh()
    hs = [h(m, rng) if callable(h) else h for h in holes]
    for cx in windows:
        hs.append(arch_window(m, rng, cx, inner=True, open_=open_windows))

    def clash(x0, x1, z):
        return any(h.span(z) and h.span(z)[0] < x1 and x0 < h.span(z)[1] for h in hs)
    niches = []
    for za, zb, kind, bays in storeys:
        local = list(hs)
        if kind == "parapet":
            ashlar(m, rng, 0.0, length, za, zb - .3, .45, .8, 1.5, front=0.0, holes=local, proud=.005, bev=.04,
                   seg=1, joint=.015)
            course_row(m, rng, -.02, length + .02, zb - .3, zb, -.04, 1.2, 2.0, depth=THICK + .08, bev=.06, holes=hs,
                       back=False)
            continue
        if kind in ("niches", "frames") and bays:
            bw = length / bays
            post, beam = .85, .95    # heavy timbers: they must read from across the tower (concept A)
            ztop = zb - (beam + .08 if kind == "frames" else 0.0)
            for i in range(bays):
                cx = bw * (i + .5)
                if kind == "frames":
                    nw = min(bw - 2 * post - 1.0, 4.6)
                    spring = za + (ztop - za) * .5
                else:
                    nw = min(bw * .5, 3.4)
                    spring = za + (zb - za) * .58
                z_n = za + .45
                if clash(cx - nw * .5 - .5, cx + nw * .5 + .5, spring) or clash(cx - nw * .5 - .5, cx + nw * .5 + .5, z_n) \
                        or spring + nw * .5 + .45 > ztop - .1:
                    continue
                # the back on the storey's own courses and stone sizes (12-16, the user's (가): like the wall round it)
                ch = (zb - za) / max(1, int(round((zb - za) / course)))
                local.append(niche(m, rng, cx, nw, z_n, spring, depth=.2, ring=.42, courses=(za, ch),
                                   widths=(1.3, 2.2)))
                niches.append(local[-1])        # core() is cut to it
                if kind == "frames" and hooks and i % 3 == 1:
                    hook(m, cx + nw * .5 + .45 if cx + nw * .5 + .9 < bw * (i + 1) - post else cx, za + 2.0, y=-.0, s=1.2)
            if kind == "frames":
                ok = []
                for i in range(bays + 1):
                    x = min(max(bw * i, post * .5), length - post * .5)
                    a, b = x - post * .5, x + post * .5
                    if clash(a - .3, b + .3, (za + ztop) * .5) or clash(a - .3, b + .3, za + .3):
                        ok.append(None)
                        continue
                    ok.append(x)
                    wood(m, a, b, za, ztop, -.08, .12, grain=2)
                    block(m, a - .06, b + .06, za, za + .75, -.11, .12, mat=GOLD, bev=.04, back=False)
                    stud(m, (x, -.11, za + .37), (0, -1, 0), .14, .07)
                    # a capital block under the beam, wider than the post
                    wood(m, a - .3, b + .3, ztop - .4, ztop, -.1, .12, grain=0)
                    local.append(rect_hole(a - .02, b + .02, za, ztop))
                    for sgn in (-1, 1):        # knee braces both sides of the post, into the bays that are free
                        xn = x - sgn * bw * .6
                        if not (0 < xn < length) or clash(min(x, xn), max(x, xn), ztop - 1.0):
                            continue
                        xc = a if sgn > 0 else b
                        L = min(2.4, bw * .3)
                        _frame_sweep(m, _brace_curve(xc, ztop - .4, L, sgn), [(-.26, -.08), (.26, -.08), (.26, .1), (-.26, .1)],
                                     WOOD)
                # the beam over the posts, cut round what it would cross
                spans, x = [], -.02
                for p, q in _blocked(hs, ztop, zb - .08, shrink=0.0):
                    if p > x:
                        spans.append((x, p))
                    x = max(x, q)
                if length + .02 > x:
                    spans.append((x, length + .02))
                for p, q in spans:
                    if q - p > .3:
                        wood(m, p, q, ztop, zb - .08, -.08, .12, grain=0)
                for x in ok:
                    if x is not None:
                        stud(m, (x, -.08, (ztop + zb - .08) * .5), (0, -1, 0), .17, .08)
                local.append(rect_hole(-1, length + 1, ztop, zb - .08))
            if kind == "niches":
                pass
        ashlar(m, rng, 0.0, length, za, zb, course, 1.3, 2.2, front=0.0, holes=local, proud=.005, bev=.04, seg=1,
               joint=.015)
    if niches:
        core_cut(m, 0.0, length, z0, top, y=.12, holes=hs + niches, uv_scale=INNER_CORE_UV)
    else:
        core(m, 0.0, length, z0, top, y=.12, holes=hs, uv_scale=INNER_CORE_UV)
    return m.obj(name, collection, matrix)


def slates(m, rng, origin, u_dir, v_dir, length_u, length_v, *, w=.62, exposure=.42, thick=.07, lift=.02, gap=.04,
           clip=None, bounds=None, rise=.09, sink=.04, roll=.02):
    """Royal-blue slates on a sloped rectangle: origin (the eave's start), u_dir along the eave, v_dir up the slope
    (unit vectors), rows of slates `exposure` apart, each `w` wide with rounded lower corners, every other row half a
    slate on, each lying a little tilted on the one below (A01). clip(u, v) -> False drops a slate (a hip's triangle).
    bounds(v) -> (u_min, u_max): the row at v cut to that span (a hip's straight edge).
    (12-19, the user: "파란색 지붕으로 된 곳 전체가 입체감이 부족해 보여") Each slate is tipped: its lower edge `rise` over the
    plane, its head `sink` under it (hidden under the rows above), so a row stands about 0.53 x (rise + sink) proud of the
    one below and casts a shadow line; `roll` tilts each slate a little across (random, +-), so neighbours catch the light
    differently; the slates are flat-shaded (smooth shading bent the thin slab's top into its edges: no edge, no shadow).
    The slates' tops stay within `thick + lift + rise` of the plane."""
    o, U, V = Vector(origin), Vector(u_dir).normalized(), Vector(v_dir).normalized()
    N = U.cross(V).normalized()
    if N.z < 0:
        N = -N
    if bounds is None and clip is None:
        # (12-19) a dark underlay just over the plane: the gaps between the slates showed the roof boards or rafters
        # under them (orange) - slate roofs read dark between their slates (the hipped ones: their body is ink, pyramid())
        ub = bmesh.new()
        ul = ub.loops.layers.uv.new("UVMap")
        q = [o + N * .004, o + U * length_u + N * .004, o + U * length_u + V * length_v + N * .004, o + V * length_v + N * .004]
        f = ub.faces.new([ub.verts.new(p) for p in q])
        if f.normal.dot(N) < 0:
            f.normal_flip()
        f.material_index = INK
        m.add(ub, ul)
    rows = int(math.ceil(length_v / exposure))
    for r in range(rows):
        v0 = r * exposure
        off = (w * .5) if r % 2 else 0.0
        u = -off
        lo_u, hi_u = bounds(v0 + exposure * .5) if bounds else (0.0, length_u)
        while u < length_u - .02:
            a, b = max(0.0, u, lo_u), min(length_u, u + w, hi_u)
            if b - a > .12 and (clip is None or clip((a + b) * .5, v0 + exposure * .5)):
                _slate(m, rng, o, U, V, N, a + gap * .5, b - gap * .5, v0, min(length_v, v0 + exposure * 1.9), thick, lift,
                       rise, sink, roll)
            u += w


def _slate(m, rng, o, U, V, N, a, b, v0, v1, thick, lift, rise=.035, sink=0.0, roll=0.0):
    """One slate: a thin slab from v0 (its rounded lower edge) up to v1, tipped so its bottom stands proud."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    # outline in (u, v): rounded lower corners
    rr = min(.12, (b - a) * .25)
    pts = [(a, v1), (a, v0 + rr)]
    for i in range(1, 5):
        t = math.pi + math.pi * .5 * i / 4
        pts.append((a + rr + rr * math.cos(t), v0 + rr + rr * math.sin(t)))
    for i in range(0, 4):
        t = math.pi * 1.5 + math.pi * .5 * i / 4
        pts.append((b - rr + rr * math.cos(t), v0 + rr + rr * math.sin(t)))
    pts.append((b, v0 + rr))
    pts.append((b, v1))
    tip = rng.uniform(-.012, .012)
    tilt = rng.uniform(-roll, roll) / max(b - a, 1e-3)
    mid = (a + b) * .5
    def P(u, v, h):
        t = (v1 - v) / max(v1 - v0, 1e-3)
        return o + U * u + V * v + N * (h + lift + (rise + tip) * t - sink * (1 - t) + tilt * (u - mid) * t)
    bot = [bm.verts.new(P(u, v, 0)) for u, v in pts]
    topv = [bm.verts.new(P(u, v, thick)) for u, v in pts]
    bm.faces.new(list(reversed(bot)))
    bm.faces.new(topv)
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((bot[i], bot[j], topv[j], topv[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.material_index = SLATE
        f.smooth = False
    rect = rng.choice(SLATE_RECTS)
    rw, rh = rect[2] - rect[0], rect[3] - rect[1]
    for f in bm.faces:
        for l in f.loops:
            p = l.vert.co - o
            u = (p.dot(U) - a) / max(b - a, 1e-3)
            v = (p.dot(V) - v0) / max(min(v1 - v0, (b - a) * .7), 1e-3)
            l[uvl].uv = ((rect[0] + rw * u) * TILE[SLATE], (rect[1] + rh * min(v, 1.0)) * TILE[SLATE])
    m.add(bm, uvl)


def crest(m, p0, p1, z, *, h=.32, w=.34, finials=3, finial_scale=.7, end_finials=True):
    """A01's gold ridge: a rounded gold bar from p0 to p1 (Blender xy at height z) with finials along it."""
    p0, p1 = Vector((p0[0], p0[1], z)), Vector((p1[0], p1[1], z))
    d = p1 - p0
    L = d.length
    gb, uvl = _box_bm(0, L, -w * .5, w * .5, 0, h, GOLD)
    _finish(gb, .06, 2, None, 0, 0)
    metre_uvs(gb, uvl, gb.faces, grain=0)
    ang = math.atan2(d.y, d.x)
    gb.transform(Matrix.Translation(p0) @ Matrix.Rotation(ang, 4, "Z"))
    m.add(gb, uvl)
    n = finials
    for i in range(n):
        t = (i + .5) / n if not end_finials else (i / (n - 1) if n > 1 else .5)
        p = p0 + d * t
        finial(m, p.x, p.y, z + h, scale=finial_scale, plinth=False)


def pyramid(m, rng, cx, cy, z0, half, apex, *, overhang=.25, dormer=None):
    """A01's spire roof: four slated faces from a square eave (half + overhang) at z0 up to `apex`, slate hip rolls on
    the four hips, a gold collar at the top; dormer: the side ('-y', '+x' ...) with A01's arched dormer window."""
    hh = half + overhang
    H = apex - z0
    for side in range(4):
        rot = Matrix.Rotation(math.pi * .5 * side, 4, "Z")
        # the face: eave from (-hh, -hh) to (hh, -hh), apex at (0, 0, H)
        e0 = rot @ Vector((-hh, -hh, 0))
        e1 = rot @ Vector((hh, -hh, 0))
        ap = Vector((0, 0, H))
        U = (e1 - e0).normalized()
        mid = (e0 + e1) * .5
        Vd = (ap - mid)
        slope_len = Vd.length
        Vd.normalize()
        o = Vector((cx, cy, z0)) + e0

        def bounds(v, hh=hh, slope_len=slope_len):
            half_w = hh * (1 - v / slope_len)
            return (hh - half_w, hh + half_w)
        slates(m, rng, o, U, Vd, 2 * hh, slope_len - .25, w=.6, exposure=.42, bounds=bounds)
    # hip rolls (slate) and a gold collar near the apex
    for side in range(4):
        rot = Matrix.Rotation(math.pi * .5 * side + math.pi * .25, 4, "Z")
        c0 = Vector((cx, cy, z0)) + rot @ Vector((0, -hh * math.sqrt(2), .1))
        c1 = Vector((cx, cy, apex - .3))
        cylinder(m, c0, c1, .17, SLATE, seg=10)
    gb, uvl = _box_bm(cx - .45, cx + .45, cy - .45, cy + .45, apex - .5, apex - .1, GOLD)
    _finish(gb, .05, 2, None, 0, 0)
    metre_uvs(gb, uvl, gb.faces)
    m.add(gb, uvl)
    finial(m, cx, cy, apex - .1, scale=1.0, plinth=True)
    # the roof body under the slates (so no gap shows between them)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    base = [bm.verts.new((cx + x, cy + y, z0)) for x, y in ((-hh, -hh), (hh, -hh), (hh, hh), (-hh, hh))]
    ap = bm.verts.new((cx, cy, apex - .05))
    for i in range(4):
        bm.faces.new((base[i], base[(i + 1) % 4], ap))
    bm.faces.new(list(reversed(base)))
    for f in bm.faces:
        f.material_index = SLATE
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    metre_uvs(bm, uvl, bm.faces)
    m.add(bm, uvl)
    if dormer:
        _dormer(m, rng, cx, cy, z0, hh, H, dormer)


def _dormer(m, rng, cx, cy, z0, hh, H, side):
    """A01's dormer: a gold-framed arched window with glazing bars in a small gold-trimmed gable (slates over), on the
    pyramid's `side` face, low down."""
    rot = {"-y": 0, "+x": 1, "+y": 2, "-x": 3}[side]
    R = Matrix.Translation((cx, cy, z0)) @ Matrix.Rotation(math.pi * .5 * rot, 4, "Z")
    dm = Mesh()
    w, h = 1.7, 1.9
    zb = .35
    yv = -hh * (1 - (zb + .3) / H) - .25     # the dormer's face, just out of the slope
    # cheeks and body (slate-clad box back into the roof) - a gold frame on the front
    depth = 1.6
    block(dm, -w * .5, w * .5, zb, zb + h, yv + .05, yv + depth, mat=SLATE, bev=.04, back=False)
    # gold arched frame
    r = w * .5 - .12
    path = [(-r + .1, zb + .1), (-r + .1, zb + h - r - .1)] + _arc(0, zb + h - r - .1, r - .1, math.pi, 0, 12)[1:] + \
           [(r - .1, zb + .1)]
    _frame_sweep(dm, path + [path[0]], [(-.11, yv - .06), (.11, yv - .06), (.11, yv + .08), (-.11, yv + .08)], GOLD)
    g = [(-r + .2, zb + .2), (r - .2, zb + .2), (r - .2, zb + h - r - .1)] + _arc(0, zb + h - r - .1, r - .2, 0, math.pi, 12)[1:-1] + \
        [(-r + .2, zb + h - r - .1)]
    quads(dm, [g], yv + .02, GLASS)
    # glazing bars (gold): a cross
    block(dm, -.04, .04, zb + .2, zb + h - .3, yv - .02, yv + .03, mat=GOLD, bev=.015, back=False)
    block(dm, -r + .2, r - .2, zb + .85, zb + .93, yv - .02, yv + .03, mat=GOLD, bev=.015, back=False)
    # the hood: a half-round gold-trimmed cap over the window
    hood = _arc(0, zb + h - r - .1, r + .12, 0, math.pi, 12)
    outer = _arc(0, zb + h - r - .1, r + .34, math.pi, 0, 12)
    for i in range(12):
        pts = [hood[i], hood[i + 1], outer[11 - i], outer[12 - i]]
        wedge(dm, pts, yv - .12, yv + .2, mat=GOLD, bev=.03, back=False)
    for f in dm.bm.faces:
        pass
    dm.bm.transform(R)
    uvl = dm.uv
    m.add(dm.bm, uvl)


# ------------------------------------------------------------------ stills

def render(path, target, yaw, pitch, dist, size=(900, 900), lens=70, ortho=None, samples=48):
    """Bake the library's tiles on the slots and render the camera on `target` to path (the sheets' white studio)."""
    k.preview_materials()
    sc, cam = k.still_setup(size[0], size[1], lens)
    k.neutral_light(sc)
    _studio(sc)
    if ortho:
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = ortho
    else:
        cam.data.type = "PERSP"
    k.aim(cam, target, yaw, pitch, dist)
    cam.data.clip_end = 3000
    sc.render.filepath = path
    try:
        sc.eevee.taa_render_samples = samples
    except AttributeError:
        pass
    bpy.ops.render.render(write_still=True)
    return path


def _studio(sc, ambient=.62, key=4.0):
    """The sheets' light: the camera sees white, the stones are lit by a strong key and a dimmer surround (so the
    rounded edges and joints read as on the sheet)."""
    nt = sc.world.node_tree
    bg = next(n for n in nt.nodes if n.type == "BACKGROUND")
    if not bg.inputs[1].is_linked:
        lp = next(n for n in nt.nodes if n.type == "LIGHT_PATH")
        mr = nt.nodes.new("ShaderNodeMapRange")
        mr.inputs["To Min"].default_value, mr.inputs["To Max"].default_value = ambient, 1.0
        nt.links.new(lp.outputs["Is Camera Ray"], mr.inputs["Value"])
        nt.links.new(mr.outputs["Result"], bg.inputs[1])
    for o in sc.objects:
        if o.type == "LIGHT" and o.name == "pg key":
            o.data.energy = key
            o.rotation_euler = (math.radians(48), 0, math.radians(-38))
            o.data.angle = math.radians(8)


def trim(a, margin=16, bg=.86):
    import numpy as np
    ink = np.where(a[:, :, :3].min(axis=2) < bg)
    if not len(ink[0]):
        return a
    y0, y1 = max(0, ink[0].min() - margin), min(a.shape[0], ink[0].max() + 1 + margin)
    x0, x1 = max(0, ink[1].min() - margin), min(a.shape[1], ink[1].max() + 1 + margin)
    return a[y0:y1, x0:x1]


def compare_n(pngs, out_png, height=700, trim_last=True):
    """Pictures side by side (sheet cell | [concept part |] render), each `height` tall; the last (the render) trimmed."""
    import numpy as np
    imgs = []
    for idx, p in enumerate(pngs):
        a = k._pg._img(p)
        if trim_last and idx == len(pngs) - 1:
            a = trim(a)
        h, w = a.shape[:2]
        s = height / h
        yi = np.minimum((np.arange(height) / s).astype(int), h - 1)
        xi = np.minimum((np.arange(int(w * s)) / s).astype(int), w - 1)
        imgs.append(a[yi][:, xi])
    width = sum(i.shape[1] for i in imgs) + 20 * (len(imgs) - 1)
    c = np.ones((height, width, 4), np.float32)
    x = 0
    for i in imgs:
        c[:, x:x + i.shape[1]] = i
        x += i.shape[1] + 20
    o = bpy.data.images.new(os.path.basename(out_png), width, height)
    o.pixels.foreach_set(np.ascontiguousarray(c).ravel())
    o.filepath_raw = out_png
    o.file_format = "PNG"
    os.makedirs(os.path.dirname(out_png), exist_ok=True)
    o.save()
    bpy.data.images.remove(o)
    return out_png


def compare3(a_png, b_png, c_png, out_png, height=700):
    return compare_n((a_png, b_png, c_png), out_png, height)


def compare2(a_png, c_png, out_png, height=700):
    return compare_n((a_png, c_png), out_png, height)


def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)


def collection(name):
    c = bpy.data.collections.get(name) or bpy.data.collections.new(name)
    if c.name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(c)
    return c


# ------------------------------------------------------------------ floors

def floor_stone(m, outline, z_top, depth=.18, rng=None, bev=.035, mat=STONE, rect=None):
    """A flat paving stone: the convex outline [(x, y), ...] (Blender xy) from z_top - depth to z_top (its top exactly
    the walked face), its top edges rounded; its top UV'd onto one drawn stone (or a metre tile for other slots)."""
    n = len(outline)
    area = sum(outline[i][0] * outline[(i + 1) % n][1] - outline[(i + 1) % n][0] * outline[i][1] for i in range(n))
    pts = outline if area > 0 else list(reversed(outline))
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    lo = [bm.verts.new((x, y, z_top - depth)) for x, y in pts]
    hi = [bm.verts.new((x, y, z_top)) for x, y in pts]
    top = bm.faces.new(hi)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    for f in bm.faces:
        f.material_index = mat
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    short = min((Vector(pts[i]) - Vector(pts[(i + 1) % n])).length for i in range(n))
    b = min(bev, short * .3, depth * .4)
    if b > 1e-4:
        bmesh.ops.bevel(bm, geom=[e for e in top.edges], offset=b, offset_type="OFFSET", segments=2, profile=.5,
                        affect="EDGES", clamp_overlap=True)
    for f in bm.faces:
        f.material_index = mat
        f.smooth = True
    bm.normal_update()
    if mat in RECT_SLOTS:
        xs = [p[0] for p in pts]
        ys = [p[1] for p in pts]
        c = Vector(((min(xs) + max(xs)) * .5, (min(ys) + max(ys)) * .5, z_top))
        r = rect or (rng or random).choice(STONE_RECTS if mat == STONE else SLATE_RECTS)
        _uv_project(bm, uvl, bm.faces, c, Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1)),
                    (max(xs) - min(xs), max(ys) - min(ys)), r, TILE[mat])
    else:
        metre_uvs(bm, uvl, bm.faces)
    m.add(bm, uvl)


def clip_halfplane(poly, p, n):
    """The part of the convex polygon [(x, y)] on the side n . (q - p) >= 0 (Sutherland-Hodgman)."""
    out = []
    def side(q):
        return (q[0] - p[0]) * n[0] + (q[1] - p[1]) * n[1]
    for i in range(len(poly)):
        a, b = poly[i], poly[(i + 1) % len(poly)]
        sa, sb = side(a), side(b)
        if sa >= 0:
            out.append(a)
        if (sa >= 0) != (sb >= 0):
            t = sa / (sa - sb)
            out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return out
