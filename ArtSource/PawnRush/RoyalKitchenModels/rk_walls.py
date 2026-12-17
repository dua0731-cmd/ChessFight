"""Royal kitchen wall module (R1097, rk-west, 2026-12-13): the one source of the kitchen's walls, arches and corners, so the
three zones' walls read as one cellar (PLAN.md 2). rk-west owns this file; rk-mid / rk-north call it and ask rk-west for
changes.

    import sys; sys.path.insert(0, r"<this folder>"); import rk_walls as w

What it builds (read off RK_A01 at the builder's 24 m wall, 1 px of the sheet's bay = 0.0348 m, and checked against concept C):
  - a wall bay: rough ashlar base (courses 1.74 m, a few two-course blocks), a projecting string course (1 m), a brick upper
    wall (courses 0.63 m: the RK_Brick tile drawn 3.15 x larger, BRICK_SCALE), quoined piers at the bay ends, a stone
    coping (1.4 m) whose top is the builder's WallTop (24), and a round-headed window with a stone surround, a sill and an
    iron grille (the opening's back is the wall's dark core: no glass, no light - Unity adds light later).
  - wall_run(): bays along a line, the room on the run's right (walk it clockwise seen from above). Middle bays share one
    mesh (instances), so a run costs its first, middle and last bays' triangles only.
  - arch(): a brick (or stone) arch ring on two stone piers with impost caps (RK_A01's third piece); door_bay(): a doorway
    through a wall with a lintel and a relieving arch over it, the opening exactly the builder's.
  - corner_caps(): the L-shaped coping and string-course stones where two runs meet in an inside corner (RK_A01's fifth
    piece: the brick meets in the corner, the coping and the string course turn it).
  - compare3(): sheet cell | concept part | render, for the walls' three-way pictures.

Frames: a bay / arch is built in its own frame - x along the wall, z up (the kitchen floor 0), y = 0 the builder's wall face
(the collider), the room at -y; stones stand at most 0.14 m proud of the face (the sill 0.22, 16 m up), the wall body runs
back to y = THICK. Blender (x, y, z) = Unity (x, z, y) (rk_kit.at). Faces carry "RK | stone" / "brick" / "soot" / "iron".
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_kit as k   # noqa: E402
import bpy, bmesh   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

# ------------------------------------------------------------------ sizes (RoyalKitchenBuilder + RK_A01 at 24 m)
WALL_TOP = 24.0          # RoyalKitchenBuilder.WallTop
THICK = .5               # RoyalKitchenBuilder.Wall
BASE_TOP = 8.7           # top of the ashlar base (A01: 250 of 690 px)
STRING_H = 1.0           # the string course over it
COPING_H = 1.4           # the coping under the vault
COURSE = 1.74            # an ashlar course
QUOIN_COURSE = 1.84      # a quoin course in the brick wall
QUOIN_W = (2.6, 1.8)     # a pier's quoins, long and short (centred on the bay line); edge quoins 2.3 / 1.6
WIN_SILL = 16.2          # window: sill bottom; opening 2.6 wide, 2.5 to the springing, round head; surround 0.7
WIN_OPEN, WIN_JAMB, WIN_STRAIGHT, WIN_SILL_H = 2.6, .7, 2.5, .5
BRICK_SCALE = 3.0        # RK_Brick's 0.2 m courses drawn 0.6 m (A01: 0.63)
BRICK_Z0 = 9.7           # every wall's brick courses counted from here (the string course's top), so walls meeting agree
JOINT = .08              # the gap between two stones (A01's dark joints)
STONE_BEV, STONE_SEG = .2, 3   # A01's puffed, rounded stones
# how far each kind stands in front of the wall face (-y = into the room)
FRONT = {"base": -.05, "quoin": -.10, "string": -.14, "coping": -.14, "surround": -.09, "sill": -.22,
         "brick": 0.0, "core": .35, "pier": -.12, "lintel": -.12, "arch": -.12}

SLOTS = ("stone", "brick", "soot", "iron", "oak", "brass", "copper", "flagstone", "wetstone", "glaze", "gold", "plaster",
         "apron", "leather", "ivory", "food", "leek", "blade", "ebony")   # every mesh's slot order (unused ones dropped)
(STONE, BRICK, SOOT, IRON, OAK, BRASS, COPPER, FLAGSTONE, WETSTONE, GLAZE, GOLD, PLASTER, APRON, LEATHER, IVORY, FOOD, LEEK,
 BLADE, EBONY) = range(len(SLOTS))
_TILES = {"RK_Stone": 2.4, "RK_Brick": 2.0, "RK_Soot": 2.4, "RK_Iron": .8}
try:
    import json as _json
    _TILES.update({n: s["tile"] for n, s in _json.load(open(os.path.join(k.LIB, "rk_textures.json"), encoding="utf-8")).items()})
except OSError:
    pass
TILE = {i: _TILES.get(k.SLOTS[k.slot_key(s)][0], 1.0) for i, s in enumerate(SLOTS)}   # metres a tile, by slot index
RECT_SLOTS = (STONE, BRICK)   # stones and bricks take one drawn stone / brick of their tile; the rest metre UVs


def _rects(px):
    """Pixel boxes of the 1024 tile (x0, y0 from the top, x1, y1) -> texture rects (u0, v0, u1, v1)."""
    return [(x0 / 1024.0, 1 - y1 / 1024.0, x1 / 1024.0, 1 - y0 / 1024.0) for x0, y0, x1, y1 in px]


# the single stones drawn in RK_Stone_Albedo (inside their joints): a stone block takes one, so the tile's drawn joints
# never cross a modelled stone
STONE_RECTS = _rects([(318, 22, 982, 258), (18, 22, 272, 258), (18, 308, 322, 532), (368, 308, 648, 532),
                      (692, 308, 958, 532), (132, 582, 668, 998), (712, 582, 1006, 998)])
# A01's stones are warm sand: the tile's beige stones (the middle row's two, the big top one) drawn twice as often
STONE_RECTS = STONE_RECTS + [STONE_RECTS[3], STONE_RECTS[4], STONE_RECTS[0], STONE_RECTS[4], STONE_RECTS[3]]
# the single bricks of RK_Brick_Albedo (rows 102.4 px, bricks 256 px, every other row half a brick on)
BRICK_RECTS = _rects([(int(x0) + 8, int(10 + 102.4 * r) + 6, int(x0) + 228, int(10 + 102.4 * r) + 76)
                      for r in range(10) for x0 in ([10, 266, 522, 778] if r % 2 == 0 else [138, 394, 650])])


# ------------------------------------------------------------------ mesh building

class Mesh:
    """A bmesh being filled with blocks, each with its own UVs; .obj() makes the object."""

    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")

    def add(self, src, uv_src):
        """Copy bmesh `src` (with uv layer uv_src) into this one."""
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

    def obj(self, name, collection=None, weighted=True):
        me = self.mesh(name)
        ob = bpy.data.objects.new(name, me)
        (collection or bpy.context.scene.collection).objects.link(ob)
        if weighted:
            _weighted(ob)
        return ob

    def mesh(self, name):
        """The mesh datablock, only the slots its faces use (in SLOTS order)."""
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


def _uv_project(bm, uvl, faces, centre, a_s, a_t, ext, rect, tile, fill=.94):
    """Box-project `faces` round `centre` on the block's own axes (a_s across, a_t up, y in depth) into one texture rect:
    the block's ext (s, t extents) fills `fill` of the rect, its aspect kept within 1.4."""
    ry = Vector((0, 1, 0))
    rw, rh = rect[2] - rect[0], rect[3] - rect[1]
    ks, kt = rw / max(ext[0], 1e-3) * fill, rh / max(ext[1], 1e-3) * fill
    if ks > kt * 1.4:
        ks = kt * 1.4
    if kt > ks * 1.4:
        kt = ks * 1.4
    cu, cv = (rect[0] + rect[2]) * .5, (rect[1] + rect[3]) * .5
    for f in faces:
        n = f.normal
        ds, dt, dy = abs(n.dot(a_s)), abs(n.dot(a_t)), abs(n.y)
        for l in f.loops:
            p = l.vert.co - centre
            if dy >= ds and dy >= dt:
                s, t = p.dot(a_s), p.dot(a_t)
            elif ds >= dt:
                s, t = p.y, p.dot(a_t)
            else:
                s, t = p.dot(a_s), p.y
            l[uvl].uv = ((cu + s * ks) * tile, (cv + t * kt) * tile)


def metre_uvs(bm, uvl, faces, origin=(0.0, 0.0, 0.0), scale=1.0, grain=None):
    """Box-projected metre UVs (the library tiles are metre-tiled): each face on its dominant axis. grain: the axis (0 x,
    1 y, 2 z) the tile's u follows where the face allows it (RK_Oak's planks run along u) - a block's long axis, so
    a post's grain runs up and a rail's along."""
    o = Vector(origin)
    for f in faces:
        n = f.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        a, b = [i for i in range(3) if i != ax]
        if grain is not None and grain == b:
            a, b = b, a
        for l in f.loops:
            p = (l.vert.co - o) / scale
            l[uvl].uv = (p[a], p[b])


OAK_BANDS = ((.79, .95), (.47, .77), (.17, .445), (.005, .15))   # RK_Oak's four drawn planks, v as tile fractions


def _plank_uvs(bm, uvl, lo, ext, grain):
    """RK_Oak draws four planks across its tile: a modelled plank, rail or post (no wider than 1 m across its grain) takes
    one of them across its width, so no drawn seam runs down it; wider boards keep plain metre UVs. The plank and a u
    offset come from the block's place (not an rng: callers' random streams stay as they were)."""
    t = TILE[OAK]
    h = int(abs(lo[0] * 7.31 + lo[1] * 3.17 + lo[2] * 5.71) * 10)
    band, du = OAK_BANDS[h % len(OAK_BANDS)], (h % 97) / 97 * t
    for f in bm.faces:
        n = f.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        a, b = [i for i in range(3) if i != ax]
        if grain == b:
            a, b = b, a
        if ext[b] > 1.0 or ext[b] < 1e-4:
            continue
        k = max(1.0, ext[b] / ((band[1] - band[0]) * t))   # a plank wider than the drawn one: the grain grows with it
        for l in f.loops:
            p = l.vert.co
            s = min(max((p[b] - lo[b]) / ext[b], 0.0), 1.0)
            l[uvl].uv = (p[a] / k + du, (band[0] + s * (band[1] - band[0])) * t)


def add_bm(m, bm, mat=None, matrix=None, uvs="metre", smooth=None):
    """Merge a bmesh (rk_kit.lathe / prism / sweep ...) into Mesh m: transformed by `matrix`, all faces `mat` (a slot index)
    unless None, metre UVs (or keep its own layer when uvs is None)."""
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
        metre_uvs(bm, uvl, bm.faces)
    m.add(bm, uvl)


def _finish_block(bm, bev, seg, back_y, rng, tilt=.6, push=.012):
    if bev > 1e-4:
        mat = next(iter(bm.faces)).material_index
        bmesh.ops.bevel(bm, geom=list(bm.verts) + list(bm.edges), offset=bev, offset_type="OFFSET", segments=seg,
                        profile=.5, affect="EDGES", clamp_overlap=True)
        for f in bm.faces:   # the bevel's new faces come out as slot 0 (stone): every edge of iron or oak drew stone
            f.material_index = mat
    if rng is not None and (tilt or push):
        c = sum((v.co for v in bm.verts), Vector()) / len(bm.verts)
        r = (Matrix.Rotation(math.radians(rng.uniform(-tilt, tilt)), 3, "X") @
             Matrix.Rotation(math.radians(rng.uniform(-tilt, tilt)), 3, "Y") @
             Matrix.Rotation(math.radians(rng.uniform(-tilt * .5, tilt * .5)), 3, "Z"))
        dy = rng.uniform(-push, push)
        for v in bm.verts:
            v.co = c + r @ (v.co - c) + Vector((0, dy, 0))
    bm.normal_update()
    if back_y is not None:   # nothing sees a wall stone's back
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.normal.y > .5 and f.calc_center_median().y > back_y - bev - .01],
                         context="FACES")
    for f in bm.faces:
        f.smooth = True


def block(m, x0, x1, z0, z1, y0, y1=THICK, mat=STONE, bev=None, seg=None, rng=None, rects=None, back=True, tilt=.6):
    """A bevelled stone (or brick) block into Mesh m, x0..x1 along, z0..z1 up, y0 (front) .. y1 (back). bev / seg None:
    the stones' own round (STONE_BEV, STONE_SEG), a brick's 0.05."""
    if bev is None:
        bev = STONE_BEV if mat == STONE else .05
    if seg is None:
        seg = STONE_SEG if mat == STONE else 2
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    vs = {(i, j, l): bm.verts.new((x, y, z)) for i, x in enumerate((x0, x1)) for j, y in enumerate((y0, y1))
          for l, z in enumerate((z0, z1))}
    for q in (((0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1)), ((1, 1, 0), (0, 1, 0), (0, 1, 1), (1, 1, 1)),
              ((0, 1, 0), (0, 0, 0), (0, 0, 1), (0, 1, 1)), ((1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1)),
              ((0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)), ((0, 1, 0), (1, 1, 0), (1, 0, 0), (0, 0, 0))):
        bm.faces.new([vs[c] for c in q]).material_index = mat
    b = min(bev, (x1 - x0) * .4, (z1 - z0) * .4, (y1 - y0) * .4)
    _finish_block(bm, b, seg, y1 if back else None, rng, tilt=tilt)
    if rects is None and mat not in RECT_SLOTS:
        ext = (x1 - x0, y1 - y0, z1 - z0)
        grain = max(range(3), key=lambda i: ext[i])
        metre_uvs(bm, uvl, bm.faces, grain=grain)
        if mat == OAK:
            _plank_uvs(bm, uvl, (x0, y0, z0), ext, grain)
    else:
        rects = rects or (STONE_RECTS if mat == STONE else BRICK_RECTS)
        rect = (rng or random).choice(rects)
        _uv_project(bm, uvl, bm.faces, Vector(((x0 + x1) * .5, (y0 + y1) * .5, (z0 + z1) * .5)), Vector((1, 0, 0)),
                    Vector((0, 0, 1)), (x1 - x0, z1 - z0), rect, TILE[mat])
    m.add(bm, uvl)


def wedge(m, outline, y0, y1, mat=BRICK, bev=.06, seg=2, rng=None, rects=None, axes=None, back=True, tilt=.3):
    """A prism of the outline [(x, z), ...] (convex) from y0 to y1, bevelled; UVs on its own axes (a_s, a_t) or x / z."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    n = len(outline)
    area = sum(outline[i][0] * outline[(i + 1) % n][1] - outline[(i + 1) % n][0] * outline[i][1] for i in range(n))
    pts = outline if area < 0 else list(reversed(outline))   # clockwise in (x, z) seen from -y = outward normals below
    fr = [bm.verts.new((x, y0, z)) for x, z in pts]
    bk = [bm.verts.new((x, y1, z)) for x, z in pts]
    bm.faces.new(list(reversed(fr))).material_index = mat
    bm.faces.new(bk).material_index = mat
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((fr[i], fr[j], bk[j], bk[i])).material_index = mat
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    short = min((Vector(pts[i]) - Vector(pts[(i + 1) % n])).length for i in range(n))
    _finish_block(bm, min(bev, short * .35, (y1 - y0) * .35), seg, y1 if back else None, rng, tilt=tilt, push=.006)
    a_s, a_t = axes or (Vector((1, 0, 0)), Vector((0, 0, 1)))
    c2 = sum((Vector(p) for p in pts), Vector((0, 0))) / n
    c = Vector((c2.x, (y0 + y1) * .5, c2.y))
    es = max(abs((Vector((x, 0, z)) - c).dot(a_s)) for x, z in pts) * 2
    et = max(abs((Vector((x, 0, z)) - c).dot(a_t)) for x, z in pts) * 2
    if rects is None and mat not in RECT_SLOTS:
        metre_uvs(bm, uvl, bm.faces)
    else:
        rects = rects or (BRICK_RECTS if mat == BRICK else STONE_RECTS)
        _uv_project(bm, uvl, bm.faces, c, a_s, a_t, (es, et), (rng or random).choice(rects), TILE[mat])
    m.add(bm, uvl)


def quads(m, polys, y, mat=BRICK, scale=None, origin=(0.0, 0.0), flip=False):
    """Flat faces at depth y from [(x, z), ...] polygons, facing -y; metre UVs (x, z) / scale (BRICK_SCALE for brick)."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    s = scale or (BRICK_SCALE if mat == BRICK else 1.0)
    for poly in polys:
        n = len(poly)
        area = sum(poly[i][0] * poly[(i + 1) % n][1] - poly[(i + 1) % n][0] * poly[i][1] for i in range(n))
        pts = poly if (area > 0) != flip else list(reversed(poly))   # CCW in (x, z) = facing -y
        try:
            f = bm.faces.new([bm.verts.new((x, y, z)) for x, z in pts])
        except ValueError:
            continue
        f.material_index = mat
        for l in f.loops:
            l[uvl].uv = ((l.vert.co.x - origin[0]) / s, (l.vert.co.z - origin[1]) / s)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    m.add(bm, uvl)


def cylinder(m, p0, p1, r, mat=IRON, seg=8, caps=True):
    """A round bar from p0 to p1 (grille bars, rivets)."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    q = d.to_track_quat("Z", "Y")
    rings = []
    for p in (p0, p1):
        rings.append([bm.verts.new(p + q @ Vector((r * math.cos(2 * math.pi * i / seg), r * math.sin(2 * math.pi * i / seg), 0)))
                      for i in range(seg)])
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


def dome(m, centre, normal, r, h, mat=IRON, seg=8):
    """A rivet head: a low dome on `normal`."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    c, n = Vector(centre), Vector(normal).normalized()
    q = n.to_track_quat("Z", "Y")
    ring = [bm.verts.new(c + q @ Vector((r * math.cos(2 * math.pi * i / seg), r * math.sin(2 * math.pi * i / seg), 0)))
            for i in range(seg)]
    mid = [bm.verts.new(c + q @ Vector((r * .7 * math.cos(2 * math.pi * i / seg), r * .7 * math.sin(2 * math.pi * i / seg), h * .75)))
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


# ------------------------------------------------------------------ the pieces of a bay

def _fill(rng, lo, hi, wmin, wmax, avoid=(), gap=.45, tries=10):
    """Widths filling lo..hi, no joint within `gap` of a joint in `avoid`; returns the joints' x."""
    xs = [lo]
    x = lo
    while hi - x > wmax:
        for _ in range(tries):
            w = rng.uniform(wmin, wmax)
            if hi - (x + w) < wmin:
                continue
            if all(abs(x + w - a) > gap for a in avoid):
                break
        x += w
        xs.append(x)
    if hi - x < wmin * .6 and len(xs) > 1:
        xs.pop()
    xs.append(hi)
    return xs


def ashlar(m, rng, x_lo, x_hi, z0, z1, front=FRONT["base"], stagger=0.0, doubles=True, ends=(None, None)):
    """Rough ashlar from z0 to z1 between x_lo and x_hi: courses ~COURSE, joints broken, a few two-course stones.
    stagger: courses alternate their end joints +stagger / -stagger (so instanced bays interlock); ends: (start, end) x
    that are fixed (a run's ends) instead of staggered."""
    n = max(1, int(round((z1 - z0) / COURSE)))
    ch = (z1 - z0) / n
    reserved = {i: [] for i in range(n)}
    if doubles and n >= 2:
        for i in range(0, n - 1, 2):
            if rng.random() < .75:
                w = rng.uniform(2.4, 3.1)
                a = rng.uniform(x_lo + 1.8, max(x_lo + 1.9, x_hi - w - 1.8))
                reserved[i].append((a, a + w))
                reserved[i + 1].append((a, a + w))
                block(m, a + JOINT * .5, a + w - JOINT * .5, z0 + i * ch + JOINT * .5, z0 + (i + 2) * ch - JOINT * .5,
                      front + rng.uniform(-.015, .0), rng=rng)
    prev = []
    for i in range(n):
        s = stagger if i % 2 == 0 else -stagger
        lo = ends[0] if ends[0] is not None else x_lo + s
        hi = ends[1] if ends[1] is not None else x_hi + s
        cuts = sorted(reserved[i])
        spans, x = [], lo
        for a, b in cuts:
            if a > x:
                spans.append((x, a))
            x = max(x, b)
        if hi > x:
            spans.append((x, hi))
        joints = []
        for a, b in spans:
            xs = _fill(rng, a, b, 1.3, 3.2, prev) if b - a > 1.3 else [a, b]
            joints += xs
            for p, q in zip(xs, xs[1:]):
                hgt = ch
                zt = z0 + (i + 1) * ch
                # now and then a stone split into two low ones (A01's small blocks)
                if q - p < 2.2 and rng.random() < .18:
                    zm = z0 + i * ch + ch * rng.uniform(.42, .58)
                    block(m, p + JOINT * .5, q - JOINT * .5, z0 + i * ch + JOINT * .5, zm - JOINT * .5, front, rng=rng)
                    block(m, p + JOINT * .5, q - JOINT * .5, zm + JOINT * .5, zt - JOINT * .5, front, rng=rng)
                    continue
                block(m, p + JOINT * .5, q - JOINT * .5, zt - hgt + JOINT * .5, zt - JOINT * .5,
                      front + rng.uniform(-.02, .005), rng=rng)
        prev = joints


def course_row(m, rng, x_lo, x_hi, z0, z1, front, wmin, wmax, bev=.11, prev=()):
    xs = _fill(rng, x_lo, x_hi, wmin, wmax, prev)
    for p, q in zip(xs, xs[1:]):
        block(m, p + JOINT * .5, q - JOINT * .5, z0 + JOINT * .5, z1 - JOINT * .5, front, rng=rng, bev=bev)
    return xs


def pier(m, rng, x, z0, z1, kind="centre", front=FRONT["quoin"]):
    """Quoins from z0 to z1: kind 'centre' = centred on x (between two bays), 'left' = from x rightwards (a wall's left end),
    'right' = from x leftwards."""
    n = max(1, int(round((z1 - z0) / QUOIN_COURSE)))
    ch = (z1 - z0) / n
    for i in range(n):
        if kind == "centre":
            w = QUOIN_W[i % 2]
            a, b = x - w * .5, x + w * .5
        else:
            w = (2.3, 1.6)[i % 2]
            a, b = (x, x + w) if kind == "left" else (x - w, x)
        block(m, a + JOINT * .5, b - JOINT * .5, z0 + i * ch + JOINT * .5, z0 + (i + 1) * ch - JOINT * .5,
              front + rng.uniform(-.015, .005), rng=rng, bev=.22)


def _arc(cx, cz, rx, rz, a0, a1, n):
    return [(cx + rx * math.cos(a0 + (a1 - a0) * i / n), cz + rz * math.sin(a0 + (a1 - a0) * i / n)) for i in range(n + 1)]


def window(m, rng, cx, zb=WIN_SILL):
    """A round-headed window: sill (zb .. zb + 0.5), jamb stones, seven voussoirs and a keystone, an iron grille (3 upright
    round bars, 3 flat cross bars, rivets); the opening shows the wall's dark core behind it. Returns the hole for the brick
    as an outline [(x, z), ...] (the surround's outside)."""
    hw = WIN_OPEN * .5
    zs = zb + WIN_SILL_H
    zp = zs + WIN_STRAIGHT
    ro = hw + WIN_JAMB
    f = FRONT["surround"]
    # sill: two stones, projecting
    block(m, cx - ro - .3, cx - .05, zb, zs - JOINT * .4, FRONT["sill"], rng=rng, bev=.15)
    block(m, cx + .05, cx + ro + .3, zb, zs - JOINT * .4, FRONT["sill"], rng=rng, bev=.15)
    # jambs: two stones a side, the lower one wider (A01)
    zj = zs + WIN_STRAIGHT * .48
    for side in (-1, 1):
        for (a, b), extra in (((zs, zj), .22), ((zj, zp), 0.0)):
            x0, x1 = (cx - ro - extra, cx - hw) if side < 0 else (cx + hw, cx + ro + extra)
            block(m, x0 + JOINT * .3, x1, a + JOINT * .5, b - JOINT * .5, f, rng=rng, bev=.15)
    # voussoirs: 7, the middle one the keystone (taller)
    nv = 7
    for i in range(nv):
        a0 = math.pi * i / nv + .012
        a1 = math.pi * (i + 1) / nv - .012
        r1 = ro + (.25 if i == nv // 2 else 0.0)
        pts = [(cx + hw * math.cos(a), zp + hw * math.sin(a)) for a in (a0, a1)]
        pts += [(cx + r1 * math.cos(a), zp + r1 * math.sin(a)) for a in (a1, a0)]
        am = (a0 + a1) * .5
        wedge(m, pts, f - (.03 if i == nv // 2 else 0), THICK, mat=STONE, bev=.13, rng=rng,
              axes=(Vector((-math.sin(am), 0, math.cos(am))), Vector((math.cos(am), 0, math.sin(am)))))
    # the reveal's back: the core shows through (dark). Grille in the opening, set back.
    yb = .04
    for dx in (-.65, 0.0, .65):
        ztop = zp + math.sqrt(max(0.0, hw * hw - dx * dx)) + .05
        cylinder(m, (cx + dx, yb, zs - .05), (cx + dx, yb, ztop), .095, seg=8)
    for zc in (zs + .85, zs + 1.75, zp + .05):
        block(m, cx - hw - .05, cx + hw + .05, zc - .1, zc + .1, yb - .1, yb - .02, mat=IRON, bev=.025, seg=1, rng=None,
              back=False, rects=[(0, 0, 1, 1)])
        for dx in (-.65, 0.0, .65):
            dome(m, (cx + dx, yb - .1, zc), (0, -1, 0), .085, .06)
    hole = [(cx - ro, zb), (cx + ro, zb)] + _arc(cx, zp, ro, ro, 0, math.pi, 16)
    return hole


def brick_panel(m, x0, x1, z0, z1, holes=(), y=FRONT["brick"], origin=(0.0, 0.0)):
    """The brick wall x0..x1, z0..z1 with arched holes (window outlines: a bottom edge, then an arc over it). Built as
    strips round each hole (holes sorted along x, not overlapping)."""
    polys = []
    x = x0
    for h in sorted(holes, key=lambda h: h[0][0]):
        hx0, hx1, hb = h[0][0], h[1][0], h[0][1]
        arc = h[2:]                       # from the right springing round to the left
        top = max(p[1] for p in arc)
        if hx0 > x:
            polys.append([(x, z0), (hx0, z0), (hx0, z1), (x, z1)])
        if hb > z0:
            polys.append([(hx0, z0), (hx1, z0), (hx1, hb), (hx0, hb)])
        # the straight sides under the arc's springing, then the arc's top quads up to z1
        zsp = arc[0][1]
        pts = list(reversed(arc))          # left springing -> right springing
        for (ax, az), (bx, bz) in zip(pts, pts[1:]):
            polys.append([(ax, az), (bx, bz), (bx, z1), (ax, z1)])
        if zsp > hb + 1e-4 and False:
            pass
        x = hx1
        assert top <= z1 + 1e-6, "a hole over the panel's top"
    if x1 > x:
        polys.append([(x, z0), (x1, z0), (x1, z1), (x, z1)])
    quads(m, polys, y, BRICK, origin=origin)


def core(m, x0, x1, z0, z1):
    """The dark wall body behind the stones' joints and the window openings."""
    quads(m, [[(x0, z0), (x1, z0), (x1, z1), (x0, z1)]], FRONT["core"], SOOT, scale=1.0)


# ------------------------------------------------------------------ a bay and a run of bays

def bay(width, *, z0=0.0, base_top=BASE_TOP, window_at=.5, has_window=True, pier_left="centre", pier_right=None,
        start=False, end=False, stagger=.6, seed=0, base=True):
    """One wall bay as a Mesh (x 0..width). pier_left / pier_right: 'centre' (a pier centred on the bay line, shared with
    the neighbour), 'edge' (a free end's quoins, RK_A01's piece), None. start / end: the bay is a run's first / last, its
    courses stop at x 0 / width instead of interlocking with the next bay. z0: where the wall starts (10 over the gallery);
    base_top: the ashlar's top there."""
    rng = random.Random(seed * 7919 + int(width * 100))
    m = Mesh()
    lo, hi = 0.0, width
    e0 = 0.0 if start else None
    e1 = width if end else None
    st_top = base_top + STRING_H
    co_z = WALL_TOP - COPING_H
    if base and base_top > z0 + .3:
        ashlar(m, rng, lo, hi, z0, base_top, stagger=stagger, ends=(e0, e1))
    # string course and coping: long / short stones, their own stagger so their joints never meet the bay line
    s0 = 0.0 if start else -1.1
    s1 = width if end else width - 1.1
    course_row(m, rng, s0, s1, base_top, st_top, FRONT["string"], 2.2, 3.6, bev=.17)
    c0 = 0.0 if start else .7
    c1 = width if end else width + .7
    course_row(m, rng, c0, c1, co_z, WALL_TOP, FRONT["coping"], 1.3, 2.0, bev=.22)
    # piers in the brick wall
    if pier_left:
        pier(m, rng, 0.0, st_top, co_z, "centre" if pier_left == "centre" else "left")
    if pier_right:
        pier(m, rng, width, st_top, co_z, "centre" if pier_right == "centre" else "right")
    holes = []
    if has_window:
        holes.append(window(m, rng, width * window_at))
    brick_panel(m, 0.0, width, st_top, co_z, holes, origin=(0.0, BRICK_Z0))
    # in an inside corner the core runs on behind the other wall (no slit where the two meet)
    core(m, -THICK if (start and not pier_left) else 0.0, width + THICK if (end and not pier_right) else width, z0, WALL_TOP)
    return m


def run_frame(p0, p1, z=0.0):
    """The matrix putting a bay's frame (x along, -y the room) on the wall from p0 to p1 (Blender xy), the room on the
    run's right."""
    p0, p1 = Vector((p0[0], p0[1], z)), Vector((p1[0], p1[1], z))
    x = (p1 - p0).normalized()
    zz = Vector((0, 0, 1))
    y = zz.cross(x)            # into the wall; the room is at -y
    return Matrix(((x.x, y.x, 0, p0.x), (x.y, y.y, 0, p0.y), (0, 0, 1, p0.z), (0, 0, 0, 1)))


def wall_run(name, p0, p1, bays, *, z0=0.0, base_top=BASE_TOP, windows=True, first_pier=False, last_pier=False,
             seed=0, variants=2, collection=None):
    """Bays along the wall from p0 to p1 (Blender xy, the room on the right), `bays` equal bays. The first and last bays
    are their own meshes (their courses end square), the middle ones share `variants` meshes. first_pier / last_pier: a
    pier on the run's ends ('centre' half-hidden in a corner, 'edge' a free end, False none). Returns the objects."""
    length = (Vector(p1) - Vector(p0)).length
    wdt = length / bays
    col = collection or bpy.context.scene.collection
    frame = run_frame(p0, p1)
    meshes = {}
    objs = []
    for i in range(bays):
        first, last = i == 0, i == bays - 1
        key = ("first" if first else "") + ("last" if last else "") or "mid%d" % (i % variants)
        if key not in meshes:
            m = bay(wdt, z0=z0, base_top=base_top, has_window=windows,
                    pier_left=(first_pier if first else "centre") or None,
                    pier_right=(last_pier or None) if last else None,
                    start=first, end=last, seed=seed + (0 if first else 50 if last else 100 + i % variants))
            meshes[key] = m.mesh("%s %s" % (name, key))
        ob = bpy.data.objects.new("%s bay %d" % (name, i + 1), meshes[key])
        col.objects.link(ob)
        ob.matrix_world = frame @ Matrix.Translation((i * wdt, 0, 0))
        _weighted(ob)
        objs.append(ob)
    return objs


# ------------------------------------------------------------------ arches

def stone_pier(m, rng, x0, x1, z0, z1, y0, y1, cap=True, courses=None):
    """A square stone pier (RK_A01's arch legs): a plinth, ashlar courses, an impost cap of two steps."""
    w = x1 - x0
    plinth = min(.9, (z1 - z0) * .18)
    capH = .9 if cap else 0.0
    block(m, x0 - .08, x1 + .08, z0, z0 + plinth - JOINT * .5, y0 - .08, y1 + .08, rng=rng, bev=.16)
    n = courses or max(2, int(round((z1 - z0 - plinth - capH) / 1.2)))
    ch = (z1 - z0 - plinth - capH) / n
    for i in range(n):
        za, zb = z0 + plinth + i * ch, z0 + plinth + (i + 1) * ch
        if w > 1.6 and i % 2 == 1:      # every other course two stones (A01)
            xm = x0 + w * rng.uniform(.45, .55)
            block(m, x0, xm - JOINT * .5, za + JOINT * .5, zb - JOINT * .5, y0, y1, rng=rng, bev=.16, back=False)
            block(m, xm + JOINT * .5, x1, za + JOINT * .5, zb - JOINT * .5, y0, y1, rng=rng, bev=.16, back=False)
        else:
            block(m, x0, x1, za + JOINT * .5, zb - JOINT * .5, y0, y1, rng=rng, bev=.16, back=False)
    if cap:
        zc = z1 - capH
        block(m, x0 - .06, x1 + .06, zc + JOINT * .5, zc + capH * .45, y0 - .06, y1 + .06, rng=rng, bev=.2, back=False)
        block(m, x0 - .2, x1 + .2, zc + capH * .45 + JOINT * .3, z1, y0 - .2, y1 + .2, rng=rng, bev=.16, back=False)


def arch_ring(m, rng, cx, zs, rx, rz, ring, y0, y1, mat=BRICK, n=None, rows=2, key=False, legs=0.0):
    """The ring of an arch: voussoirs between the intrados (rx, rz: an ellipse, rx = rz a round arch) and `ring` thick,
    springing at zs (straight legs of brick `legs` tall under the springing first). rows: concentric rings of bricks
    (RK_A01's brick arch has two); mat STONE for a stone arch (one row, a keystone)."""
    rw = ring / rows
    # the mortar core the bricks are set in: dark, a little inside the ring, so the joints read dark (never see-through)
    nc = 32
    for i in range(nc):
        a0, a1 = math.pi * i / nc, math.pi * (i + 1) / nc
        ai, bi, ao, bo = rx + .05, rz + .05, rx + ring - .08, rz + ring - .08
        pts = [(cx + ai * math.cos(a), zs + bi * math.sin(a)) for a in (a0, a1)]
        pts += [(cx + ao * math.cos(a), zs + bo * math.sin(a)) for a in (a1, a0)]
        wedge(m, pts, y0 + .07, y1 - .07, mat=SOOT, bev=0.0, rng=None, back=False, rects=[(0, 0, 1, 1)])
    if legs > 0:
        for side in (-1, 1):
            x_a, x_b = (cx - rx - ring + .08, cx - rx - .05) if side < 0 else (cx + rx + .05, cx + rx + ring - .08)
            block(m, x_a, x_b, zs - legs, zs + .02, y0 + .07, y1 - .07, mat=SOOT, bev=0.0, back=False, tilt=0,
                  rects=[(0, 0, 1, 1)])
    # bricks along the depth: A01's soffit shows courses of bricks (about 1 m), every other one half a brick on
    nd = max(1, int(round((y1 - y0) / 1.0))) if mat == BRICK else 1
    def splits(par):
        if nd == 1:
            return [(y0, y1)]
        d = (y1 - y0) / nd
        cut = [y0] + [y0 + d * (j + (.5 if par else 0.0)) for j in range(1, nd)] + [y1]
        if par:
            cut = [y0, y0 + d * .5] + [y0 + d * (j + .5) for j in range(1, nd)] + [y1]
        return [(a + (JOINT * .3 if a > y0 else 0), b - (JOINT * .3 if b < y1 else 0)) for a, b in zip(cut, cut[1:])]
    for r in range(rows):
        a_in, b_in = rx + r * rw, rz + r * rw
        a_out, b_out = rx + (r + 1) * rw - JOINT * .3, rz + (r + 1) * rw - JOINT * .3
        per = math.pi * (a_in + a_out) * .5
        cnt = n or max(7, int(round(per / (.62 if mat == BRICK else 1.25))))
        if r % 2 == 1 and mat == BRICK:
            cnt += 1
        for i in range(cnt):
            g = .006 * (1.0 if mat == BRICK else 1.5)
            a0, a1 = math.pi * i / cnt + g, math.pi * (i + 1) / cnt - g
            outer = 1.0 + (.12 if key and i == cnt // 2 else 0.0)
            pts = [(cx + a_in * math.cos(a), zs + b_in * math.sin(a)) for a in (a0, a1)]
            pts += [(cx + a_out * outer * math.cos(a), zs + b_out * outer * math.sin(a)) for a in (a1, a0)]
            am = (a0 + a1) * .5
            t = Vector((-a_in * math.sin(am), 0, b_in * math.cos(am))).normalized()
            rr = Vector((t.z, 0, -t.x))
            for ya, yb in splits((i + r) % 2 == 1):
                wedge(m, pts, ya - (.04 if key and i == cnt // 2 and ya <= y0 else 0.0), yb, mat=mat,
                      bev=.05 if mat == BRICK else .1, rng=rng,
                      axes=(t, -rr if rr.dot(Vector((math.cos(am), 0, math.sin(am)))) < 0 else rr), back=False)
        # straight legs under the springing (A01: the brick goes on down to the imposts)
        if legs > 0:
            nl = max(1, int(round(legs / .63)))
            lh = legs / nl
            for side in (-1, 1):
                x_a, x_b = (cx - a_out, cx - a_in) if side < 0 else (cx + a_in, cx + a_out)
                for j in range(nl):
                    za, zb = zs - legs + j * lh, zs - legs + (j + 1) * lh
                    for ya, yb in splits((j + r) % 2 == 1):
                        block(m, x_a, x_b, za + JOINT * .3, zb - JOINT * .3, ya, yb, mat=mat, rng=rng, bev=.05,
                              back=False, tilt=.3)


def arch(name, span, *, pier_w=1.6, pier_h=6.0, depth=1.8, ring=1.3, rise=None, legs=1.4, mat=BRICK, seed=0,
         collection=None):
    """RK_A01's freestanding arch: two stone piers pier_w square-ish (depth deep) pier_h tall with impost caps, an arch
    ring (brick, two rows; or stone, one row with a keystone) over `span` (clear between the piers), round or (rise)
    elliptical, on straight brick legs. Built in its own frame: x across (0 = the middle), y depth from -depth/2, z up."""
    rng = random.Random(seed + 11)
    m = Mesh()
    y0, y1 = -depth * .5, depth * .5
    hs = span * .5
    stone_pier(m, rng, -hs - pier_w, -hs, 0.0, pier_h, y0, y1)
    stone_pier(m, rng, hs, hs + pier_w, 0.0, pier_h, y0, y1)
    zs = pier_h + legs
    rz = rise if rise else hs
    arch_ring(m, rng, 0.0, zs, hs, rz, ring, y0 + .05, y1 - .05, mat=mat, rows=2 if mat == BRICK else 1,
              key=mat == STONE, legs=legs)
    return m.obj(name, collection)


def door_bay(name, width, opening, z_floor, z_top, *, seed=0, collection=None, frame=None):
    """A doorway bay of `width` (the opening `opening` wide in its middle, z_floor .. z_top exactly the builder's - the
    picture never narrows it): stone jamb piers either side (proud of the face 0.12), a stone lintel over the opening, a
    brick relieving arch (two rows, elliptical) over the lintel, the brick wall round it, string course stones stopped by
    the piers, the coping. In a bay frame (x 0..width)."""
    rng = random.Random(seed + 23)
    m = Mesh()
    cx = width * .5
    ho = opening * .5
    pw = 1.5
    co_z = WALL_TOP - COPING_H
    # jamb piers outside the opening, through the wall's depth (their insides are the reveal)
    for x0, x1 in ((cx - ho - pw, cx - ho), (cx + ho, cx + ho + pw)):
        stone_pier(m, rng, x0, x1, z_floor, z_top, FRONT["pier"], THICK, cap=True, courses=3)
    # lintel: three stones, a flat arch (the middle one a key)
    zl = z_top + .9
    xs = [cx - ho - pw - .2, cx - ho * .36, cx + ho * .36, cx + ho + pw + .2]
    for i, (a, b) in enumerate(zip(xs, xs[1:])):
        block(m, a + JOINT * .5, b - JOINT * .5, z_top + JOINT * .3, zl + (.12 if i == 1 else 0), FRONT["lintel"], THICK,
              rng=rng, bev=.2, back=False)
    # relieving arch over the lintel: elliptical (the wall's top is 24, the coping from 22.6)
    rx = ho - .3
    rz = min(rx * .62, co_z - zl - 1.5)
    ring = 1.1
    arch_ring(m, rng, cx, zl, rx, rz, ring, -.3, THICK, mat=BRICK, rows=2)
    ro_x, ro_z = rx + ring, rz + ring
    hole = [(cx - ro_x, zl), (cx + ro_x, zl)] + _arc(cx, zl, ro_x, ro_z, 0, math.pi, 24)
    # the tympanum (inside the arch, set back) and the wall round the arch
    tym = _arc(cx, zl, rx, rz, 0, math.pi, 24)
    polys = []
    for (ax, az), (bx, bz) in zip(reversed(tym[1:]), reversed(tym[:-1])):
        polys.append([(ax, zl), (bx, zl), (bx, bz), (ax, az)])
    quads(m, polys, .3, BRICK, origin=(0.0, BRICK_Z0))
    brick_panel(m, 0.0, width, zl, co_z, [hole], origin=(0.0, BRICK_Z0))
    # quoins on the bay's edges over the lintel: the brick of the walls either side meets them, not this brick
    edge_w = cx - ro_x - .05                       # between the bay edge and the arch's springing
    z_q = zl + ro_z * math.sqrt(max(0.0, 1 - ((cx - 2.4) / ro_x) ** 2)) + .1   # over the arch where the quoins are 2.3 wide
    for x, kind in ((0.0, "left"), (width, "right")):
        a, b = (x, x + edge_w) if kind == "left" else (x - edge_w, x)
        zm = (zl + z_q) * .5
        for za, zb in ((zl, zm), (zm, z_q)):
            block(m, a + JOINT * .5, b - JOINT * .5, za + JOINT * .5, zb - JOINT * .5, FRONT["quoin"], rng=rng)
        pier(m, rng, x, z_q, co_z, kind)
    course_row(m, rng, 0.0, width, co_z, WALL_TOP, FRONT["coping"], 1.3, 2.0, bev=.22)
    # threshold: a flush stone sill under the opening (its top the floor: nothing to trip on)
    block(m, cx - ho, cx + ho, z_floor - .3, z_floor, -.6, THICK, rng=rng, bev=.03, seg=1, back=False, tilt=0)
    core(m, 0.0, width, zl, WALL_TOP)
    ob = m.obj(name, collection)
    if frame is not None:
        ob.matrix_world = frame
    return ob


def inner_corner(name, corner, toward_a, toward_b, wing_a, wing_b, *, bays_a=1, bays_b=1, z0=0.0, base_top=BASE_TOP,
                 windows=False, free_ends=True, seed=0, collection=None):
    """An inside corner (RK_A01's fifth piece): wall A arrives at `corner` from toward_a (a unit xy direction pointing
    away from the corner along A), wall B leaves it towards toward_b. The brick meets in the corner with no quoin; the
    base, the string course and the coping run square into the corner, where the two walls' end stones overlap (each
    run's courses stop exactly on the corner line). free_ends: 'edge' quoins on the wings' far ends (the sheet's piece)."""
    c = Vector(corner)
    pa = c + Vector(toward_a) * wing_a
    pb = c + Vector(toward_b) * wing_b
    end = "edge" if free_ends else False
    a = wall_run(name + " A", tuple(pa), tuple(c), bays_a, z0=z0, base_top=base_top, windows=windows, first_pier=end,
                 seed=seed, collection=collection)
    b = wall_run(name + " B", tuple(c), tuple(pb), bays_b, z0=z0, base_top=base_top, windows=windows, last_pier=end,
                 seed=seed + 5, collection=collection)
    return a + b


# ------------------------------------------------------------------ stills

def render(path, target, yaw, pitch, dist, size=(900, 900), lens=70, ortho=None):
    """Bake the library's tiles on the slots and render the camera on `target` to path."""
    k.preview_materials()
    sc, cam = k.still_setup(size[0], size[1], lens)
    if ortho:
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = ortho
    else:
        cam.data.type = "PERSP"
    k.aim(cam, target, yaw, pitch, dist)
    cam.data.clip_end = 2000
    sc.render.filepath = path
    try:
        sc.eevee.taa_render_samples = 48
    except AttributeError:
        pass
    bpy.ops.render.render(write_still=True)
    return path


def trim(a, margin=16, bg=.86):
    """A render cut to what is not its white ground (plus a margin), as the sheet cells are."""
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
    o.save()
    bpy.data.images.remove(o)
    return out_png


def compare3(a_png, b_png, c_png, out_png, height=700):
    """Sheet cell | concept part | render (trimmed), each `height` tall."""
    return compare_n((a_png, b_png, c_png), out_png, height)


def compare2(a_png, c_png, out_png, height=700):
    """Sheet cell | render (trimmed): rk_kit.compare with the render cut to its object."""
    return compare_n((a_png, c_png), out_png, height)


def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
