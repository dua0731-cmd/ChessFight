"""Royal portrait gallery walls from the user's Tripo wall bay (G0, pg-floor, 2026-12-11). The user, on the walnut
wainscot / stone cornice parts: "이거 써" with two GLBs - PG_A01's wall bay (cloth, wainscot, cornice) and its inner corner;
then "세로줄을 자연스럽게 해주고 높이도 맞춰", then "좀 더 깔끔하게 다듬어".

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python pg_walls_tripo.py -- [bake] [stills]

Cut-and-butt pieces of the two Tripo models left seams, a corner of another profile and colour, and Tripo's wobble. So the
wall is now one clean sweep (wall_run), built from the bay:
  - Section: the bay (wall_src/pg_wall_bay_tripo.glb) is ray-cast from the front on a fine grid; the median depth per
    height is its profile (cornice, cap rail, skirting, cloth), simplified to a clean polyline. Between the skirting and
    the cap rail (DADO) the panels' relief off that profile is kept as a height field.
  - wall_run(path, H): the section swept along a plan path (room on the right), mitred at every bend - so inner and outer
    corners and runs of any length come out of one piece with no butt joints. Heights are mapped piecewise at the bay's
    LANDMARKS: the cap rail always ends at WAINSCOT_H, the cornice always starts at H - CORNICE_H, the cloth between
    stretches (its weave with it, 2x at 9 m).
  - bake(): the Tripo bay's basecolor and normal baked onto the same sweep built straight at source scale (one repeat,
    REPEAT metres in the game). wall_run's u runs back and forth along the path (mirrored every REPEAT, with a vertex at
    every fold), so the weave and the panels run on without a seam, round the corners too.
The corner GLB (wall_src/pg_wall_corner_tripo.glb) is not built from any more: its corner is the bay's mitre.
Faces carry "PG | wall" (the baked maps, wall_src/pg_wall_basecolor.png and pg_wall_normal.png) and, on the cloth,
"PG | wall_cloth" (a seamless tile cut from the baked cloth, wall_src/pg_wall_cloth_*.png, laid in metres).
"""
import math, os, sys
import bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k   # noqa: E402

SRC_BAY = os.path.join(HERE, "wall_src", "pg_wall_bay_tripo.glb")
LANDMARKS = (.205, .872)                 # the bay's cap rail top and cornice foot (source z, measured 12-11 on its profile)
WAINSCOT_H, CORNICE_H = 1.2, .8          # metres in the game
# The stretch of the bay one repeat takes (source x): from the middle of the stile between its first two panels to the
# middle of its right end post (measured 12-11). Mirrored back and forth it gives post, four panels, post... and keeps
# off the bay's left end post, whose paint has a crack-like line.
BAY_X = (-.05, .1575)
S = WAINSCOT_H / LANDMARKS[0]            # metres per source unit across the wall (the dado keeps its proportions)
REPEAT = (BAY_X[1] - BAY_X[0]) * S       # metres of wall one mirrored repeat of the baked bay covers
DADO = (.06, .165)                       # source z between the skirting and the cap rail: the panels' relief
RELIEF_COLS, RELIEF_ROWS = 32, 14        # its height field per REPEAT
TOL = .0006                              # source units: the profile's simplification
BACK = -.1                               # metres: the sweep's back edge, behind the cloth (closes top, bottom, ends)
NX, NZ = 65, 1999                        # the ray-cast grid over the bay's front
# Bands of the baked maps evened out along the wall (each texel row -> its median across, by this much): Tripo's
# wobble and blotches off the cornice (stone) and the cap rail / skirting (wood, half: keep some grain). Source z.
EVEN = ((0.0, DADO[0], .5, 1.0), (DADO[1], LANDMARKS[0] + .012, .5, 1.0), (LANDMARKS[1] - .004, 1.0, 1.0, 1.0))
#        z from, z to, basecolor share, normal share
# The cloth is not mirrored with the bay (Tripo's creases and blotches made V shapes and stripes at every fold): a tile
# cut from the baked cloth, its blotches taken out (minus its blur over FLATTEN texels) and made seamless, laid in
# metres (CLOTH_TILE square) on the cloth faces - "PG | wall_cloth" - so it neither folds nor stretches with H.
CLOTH_Z = (LANDMARKS[0] - .003, LANDMARKS[1] + .003)    # source z of the cloth rows (and |y| < .002: on the cloth)
CLOTH_PX = 512
FLATTEN = 24
CLOTH_TILE_FILES = {"basecolor": os.path.join(HERE, "wall_src", "pg_wall_cloth_basecolor.png"),
                    "normal": os.path.join(HERE, "wall_src", "pg_wall_cloth_normal.png")}
BAKE = {"basecolor": os.path.join(HERE, "wall_src", "pg_wall_basecolor.png"),
        "normal": os.path.join(HERE, "wall_src", "pg_wall_normal.png")}
BAKE_PX = (1024, 4096)
CLOTH_TILE = CLOTH_PX / BAKE_PX[0] * REPEAT          # metres one cloth tile covers (its weave at the bay's own size)


def load_bay():
    """The Tripo bay as one object, transforms applied, centred in x, its cloth face at y = 0 (room at -y)."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=SRC_BAY)
    new = [o for o in bpy.data.objects if o not in before]
    ob = next(o for o in new if o.type == "MESH")
    ob.data.transform(ob.matrix_world)
    ob.parent = None
    ob.matrix_world = Matrix()
    for o in new:
        if o is not ob:
            bpy.data.objects.remove(o)
    ob.name = ob.data.name = "PG wall bay Tripo source"
    co = [v.co for v in ob.data.vertices if .4 < v.co.z < .6]
    xs = [c.x for c in co]
    off = Vector(((min(xs) + max(xs)) / 2, min(c.y for c in co), 0))
    ob.data.transform(Matrix.Translation(-off))
    for im in bpy.data.images:
        if not im.packed_file and im.filepath:
            im.pack()
    return ob


# --- the section -----------------------------------------------------------------------------------------------------

def _dp(pts, tol):
    """Douglas-Peucker on a 2D polyline (list of tuples)."""
    if len(pts) < 3:
        return list(pts)
    a, b = np.array(pts[0]), np.array(pts[-1])
    ab = b - a
    L = float(np.hypot(*ab))
    P = np.array(pts[1:-1])
    if L < 1e-12:
        d = np.hypot(P[:, 0] - a[0], P[:, 1] - a[1])
    else:
        d = np.abs(ab[0] * (P[:, 1] - a[1]) - ab[1] * (P[:, 0] - a[0])) / L
    i = int(np.argmax(d))
    if d[i] <= tol:
        return [pts[0], pts[-1]]
    return _dp(pts[:i + 2], tol)[:-1] + _dp(pts[i + 1:], tol)


def _median3(A):
    """3x3 median filter (edges repeated)."""
    P = np.pad(A, 1, mode="edge")
    st = np.stack([P[i:i + A.shape[0], j:j + A.shape[1]] for i in range(3) for j in range(3)])
    return np.median(st, axis=0)


class Section:
    """The bay's front, measured: rows (depth y, z, relief?, v) and the dado relief R(x, z), all in source units."""

    def __init__(self, src):
        bm = bmesh.new()
        bm.from_mesh(src.data)
        bvh = BVHTree.FromBMesh(bm)
        bm.free()
        self.xs = np.linspace(BAY_X[0], BAY_X[1], NX)
        zs = np.linspace(.0005, .9995, NZ)
        D = np.full((NX, NZ), np.nan)
        o, d = Vector((0, -1, 0)), Vector((0, 1, 0))
        for i, x in enumerate(self.xs):
            for j, z in enumerate(zs):
                o.x, o.z = x, z
                hit = bvh.ray_cast(o, d, 2.0)[0]
                if hit is not None:
                    D[i, j] = hit.y
        ok = np.sum(~np.isnan(D), axis=0) > NX // 2              # heights the bay covers across most of its width
        self.zs, D = zs[ok], D[:, ok]
        self.P = np.nanmedian(D, axis=0)                          # the profile: median depth per height
        self.R = np.clip(_median3(np.nan_to_num(D - self.P[None, :])), -.012, .012)
        z0, z1 = DADO

        def poly(lo, hi):
            m = (self.zs >= lo) & (self.zs <= hi)
            return _dp([(float(y), float(z)) for y, z in zip(self.P[m], self.zs[m])], TOL)
        lower, upper = poly(0, z0), poly(z1, 1)
        dado = [(float(np.interp(z, self.zs, self.P)), float(z)) for z in np.linspace(z0, z1, RELIEF_ROWS + 1)]
        back = -BACK / S
        rows = [(back, 0.0, False)]                               # the bottom, closed back to the wall
        rows += [(y, z, False) for y, z in lower[:-1]]
        rows += [(y, z, 0 < i < RELIEF_ROWS) for i, (y, z) in enumerate(dado)]
        rows += [(y, z, False) for y, z in upper[1:]]
        rows += [(back, upper[-1][1], False)]                     # the top, closed back to the wall
        arc = [0.0]
        for a, b in zip(rows, rows[1:]):
            arc.append(arc[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
        self.rows = [(y, z, r, s / arc[-1]) for (y, z, r), s in zip(rows, arc)]
        self.arc = arc[-1]
        self.cloth = {i for i, (y, z, r, v) in enumerate(self.rows) if CLOTH_Z[0] <= z <= CLOTH_Z[1] and abs(y) < .002}
        print("SECTION rows %d (dado %d), top %.4f, depth %.4f..%.4f" %
              (len(self.rows), RELIEF_ROWS + 1, upper[-1][1], self.P.min(), self.P.max()))

    def relief(self, x, z):
        """Bilinear R at source (x, z)."""
        fx = float(np.interp(x, self.xs, np.arange(len(self.xs))))
        fz = float(np.interp(z, self.zs, np.arange(len(self.zs))))
        i, j = min(int(fx), len(self.xs) - 2), min(int(fz), len(self.zs) - 2)
        tx, tz = fx - i, fz - j
        R = self.R
        return float((R[i, j] * (1 - tx) + R[i + 1, j] * tx) * (1 - tz) +
                     (R[i, j + 1] * (1 - tx) + R[i + 1, j + 1] * tx) * tz)


def zmap(H):
    """Source z -> metres for a wall H tall (piecewise at LANDMARKS)."""
    cap, foot = LANDMARKS
    top = H - CORNICE_H

    def f(z):
        if z <= cap:
            return z / cap * WAINSCOT_H
        if z <= foot:
            return WAINSCOT_H + (z - cap) / (foot - cap) * (top - WAINSCOT_H)
        return top + (z - foot) / (1.0 - foot) * CORNICE_H
    return f


def _tri(t):
    t = t % 2.0
    return t if t <= 1 else 2 - t


# --- the sweep -------------------------------------------------------------------------------------------------------

def wall_run(sec, path, H, name, origin=0, collection=None, scale=S, zf=None, repeat=REPEAT, closed=False, caps=True,
             cloth=True):
    """The wall along `path` (plan points, metres; the room on the right of the walking direction), H tall.
    u = 0 (a fold of the mirrored repeat) sits at path[origin]: put it on a corner. Open ends get caps (the section's
    outline). Returns the object."""
    zf = zf or zmap(H)
    pts = [Vector((p[0], p[1])) for p in path]
    n = len(pts)
    segs = list(range(n if closed else n - 1))
    cum = [0.0]
    for i in segs:
        cum.append(cum[-1] + (pts[(i + 1) % n] - pts[i]).length)
    d0 = cum[origin]

    def seg_dir(i):
        t = (pts[(i + 1) % n] - pts[i]).normalized()
        return t, Vector((t.y, -t.x))                         # the right-hand normal: the room side

    def vertex_frame(i):
        """The mitre direction at path vertex i and its stretch."""
        if closed:
            ins = [(i - 1) % len(segs), i % len(segs)]
        else:
            ins = [s for s in (i - 1, i) if 0 <= s < len(segs)]
        ns = [seg_dir(s)[1] for s in ins]
        if len(ns) == 1:
            return ns[0], 1.0
        m = (ns[0] + ns[1]).normalized()
        return m, 1.0 / max(.2, m.dot(ns[0]))

    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    rows = sec.rows
    step = repeat / RELIEF_COLS
    lo = [i for i, r in enumerate(rows) if r[1] <= DADO[0] + 1e-9]
    mid = [i for i, r in enumerate(rows) if DADO[0] - 1e-9 <= r[1] <= DADO[1] + 1e-9 and 0 < i < len(rows) - 1]
    hi = [i for i, r in enumerate(rows) if r[1] >= DADO[1] - 1e-9]
    end_cols = []
    for si in segs:
        a, b = pts[si], pts[(si + 1) % n]
        da, db = cum[si], cum[si + 1]
        t, nrm = seg_dir(si)
        ds = [da, db]
        kk = math.floor((da - d0) / step)
        while d0 + kk * step < db - 1e-6:
            d = d0 + kk * step
            if d > da + 1e-6:
                ds.append(d)
            kk += 1
        ds = sorted(ds)
        coarse = [d for d in ds if d in (da, db) or abs((d - d0) / repeat - round((d - d0) / repeat)) < 1e-6]
        fa, sa = vertex_frame(si)
        fb, sb = vertex_frame((si + 1) % n if closed else si + 1)

        def place(d):
            if abs(d - da) < 1e-9:
                return a, fa, sa
            if abs(d - db) < 1e-9:
                return b, fb, sb
            return a + t * (d - da), nrm, 1.0

        def build(stations, row_ids):
            grid = []
            for d in stations:
                p, f, s = place(d)
                u = _tri((d - d0) / repeat)
                xsrc = BAY_X[0] + u * (BAY_X[1] - BAY_X[0])
                col = []
                for ri in row_ids:
                    y, z, rel, v = rows[ri]
                    if rel:
                        y += sec.relief(xsrc, z)
                    q = p + f * (-y * scale * s)
                    col.append((bm.verts.new((q.x, q.y, zf(z))), (u, v)))
                grid.append(col)
            for c in range(len(grid) - 1):
                for r in range(len(row_ids) - 1):
                    quad = [grid[c][r], grid[c + 1][r], grid[c + 1][r + 1], grid[c][r + 1]]
                    face = bm.faces.new([q[0] for q in quad])
                    if cloth and row_ids[r] in sec.cloth and row_ids[r + 1] in sec.cloth:
                        face.material_index = 1                      # the cloth: the tile, in metres
                        uvs = [((stations[cc] - d0) / CLOTH_TILE, zf(rows[row_ids[rr]][1]) / CLOTH_TILE)
                               for cc, rr in ((c, r), (c + 1, r), (c + 1, r + 1), (c, r + 1))]
                    else:
                        uvs = [q[1] for q in quad]
                    for loop, uv in zip(face.loops, uvs):
                        loop[uvl].uv = uv
            return grid
        g = (build(coarse, lo), build(ds, mid), build(coarse, hi))
        if si == segs[0]:
            end_cols.append(([c[0] for c in g], -t))
        if si == segs[-1]:
            end_cols.append(([c[-1] for c in g], t))
    cap_uv = (.5, min(rows[1:-1], key=lambda r: abs(r[1] - .93))[3])
    if caps and not closed:
        for (cl, cm, ch), outward in end_cols:
            ring = [q[0] for q in cl] + [q[0] for q in cm[1:-1]] + [q[0] for q in ch]
            face = bm.faces.new(ring)
            face.normal_update()
            if face.normal.to_2d().dot(outward) < 0:
                face.normal_flip()
            for loop in face.loops:
                loop[uvl].uv = cap_uv                                  # the cornice's cream
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(wall_material())
    if cloth:
        me.materials.append(cloth_material())
    ob = bpy.data.objects.new(name, me)
    (collection or bpy.context.scene.collection).objects.link(ob)
    me.shade_smooth()
    try:
        me.set_sharp_from_angle(angle=math.radians(40))
    except AttributeError:
        pass
    return ob


# --- the bake --------------------------------------------------------------------------------------------------------

def bake(src, sec, force=False):
    """The Tripo bay's basecolor and tangent normal, baked onto the sweep built straight at source scale over one repeat
    (u 0..1 = BAY_X, v = along the section); then the EVEN bands evened out along the wall."""
    if not force and all(os.path.exists(f) for f in BAKE.values()):
        return
    card = wall_run(sec, [(BAY_X[0], 0), (BAY_X[1], 0)], 1.0, "PG wall bake card", origin=0,
                    scale=1.0, zf=lambda z: z, repeat=BAY_X[1] - BAY_X[0], caps=False, cloth=False)
    mat = bpy.data.materials.new("bake target")
    mat.use_nodes = True
    card.data.materials.clear()
    card.data.materials.append(mat)
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
    sc = bpy.context.scene
    try:
        sc.render.engine = "CYCLES"
    except TypeError:
        pass
    sc.cycles.samples = 4
    sc.cycles.device = "CPU"
    bk = sc.render.bake
    bk.use_selected_to_active = True
    bk.cage_extrusion = .01
    bk.max_ray_distance = .03
    bk.margin = 8
    hide = src.hide_render
    src.hide_render = False
    for kind, path in BAKE.items():
        img = bpy.data.images.new("wall " + kind, *BAKE_PX, alpha=False)
        if kind == "normal":
            img.colorspace_settings.name = "Non-Color"
        tex.image = img
        mat.node_tree.nodes.active = tex
        for o in bpy.context.view_layer.objects:
            o.select_set(False)
        src.select_set(True)
        card.select_set(True)
        bpy.context.view_layer.objects.active = card
        if kind == "basecolor":
            bk.use_pass_direct = bk.use_pass_indirect = False
            bk.use_pass_color = True
            bpy.ops.object.bake(type="DIFFUSE")
        else:
            bk.normal_space = "TANGENT"
            bpy.ops.object.bake(type="NORMAL")
        _cloth_tile(img, sec, kind)
        _even(img, sec, 2 if kind == "basecolor" else 3)
        img.filepath_raw = path
        img.file_format = "PNG"
        img.save()
        bpy.data.images.remove(img)
    src.hide_render = hide
    bpy.data.objects.remove(card)
    bpy.data.materials.remove(mat)
    print("BAKED", ", ".join(BAKE.values()))


def _even(img, sec, col):
    """Each texel row in the EVEN bands blended toward its median across the image (EVEN[col] of the way)."""
    w, h = img.size
    px = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)
    prof = [(z, v) for y, z, r, v in sec.rows[1:-1]]            # the profile rows (not the closures): z rises with v
    for band in EVEN:
        z0, z1, share = band[0], band[1], band[col]
        vs = [v for z, v in prof if z0 - 1e-9 <= z <= z1 + 1e-9]
        if not vs or share <= 0:
            continue
        v0 = min(vs) if z0 > 0 else 0.0
        v1 = max(vs) if z1 < 1 else 1.0
        r0, r1 = int(v0 * (h - 1)), int(math.ceil(v1 * (h - 1))) + 1
        blk = px[r0:r1, :, :3]
        med = np.median(blk, axis=1, keepdims=True)
        px[r0:r1, :, :3] = share * med + (1 - share) * blk
    img.pixels.foreach_set(px.ravel())


def _resample(a, h, w):
    """Bilinear resize of an (h0, w0, c) array."""
    y = np.linspace(0, a.shape[0] - 1, h)
    x = np.linspace(0, a.shape[1] - 1, w)
    a = np.stack([np.stack([np.interp(y, np.arange(a.shape[0]), a[:, j, c]) for j in range(a.shape[1])], 1)
                  for c in range(a.shape[2])], 2)
    return np.stack([np.stack([np.interp(x, np.arange(a.shape[1]), a[i, :, c]) for i in range(h)], 0)
                     for c in range(a.shape[2])], 2)


def _seamless(a):
    """Tileable: cross-faded with its half-turned copy, first across, then up."""
    for ax in (1, 0):
        n = a.shape[ax]
        t = np.sin(np.pi * (np.arange(n) + .5) / n) ** 2
        t = t.reshape((1, n, 1) if ax == 1 else (n, 1, 1))
        a = a * t + np.roll(a, n // 2, axis=ax) * (1 - t)
    return a


def _cloth_tile(img, sec, kind):
    """The cloth tile (CLOTH_TILE_FILES) cut from the middle of the baked cloth, square in metres."""
    w, h = img.size
    px = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)[:, :, :3]
    per_m_u = w / REPEAT                                          # texels per metre across
    per_m_v = (h - 1) / (sec.arc * S)                             # and up the cloth (the bay unstretched)
    cw = CLOTH_PX
    ch = int(round(CLOTH_TILE * per_m_v))
    zc = (LANDMARKS[0] + LANDMARKS[1]) / 2
    vc = min(sec.rows[1:-1], key=lambda r: abs(r[1] - zc))[3]
    r0 = int(vc * (h - 1)) - ch // 2
    c0 = (w - cw) // 2
    blk = px[r0:r0 + ch, c0:c0 + cw].copy()
    blk = blk - _blur(blk, FLATTEN) + blk.mean(axis=(0, 1), keepdims=True)
    blk = _seamless(_resample(blk, CLOTH_PX, CLOTH_PX))
    if kind == "normal":
        nv = blk * 2 - 1
        nv /= np.linalg.norm(nv, axis=2, keepdims=True) + 1e-6
        blk = nv * .5 + .5
    out = np.ones((CLOTH_PX, CLOTH_PX, 4), np.float32)
    out[:, :, :3] = np.clip(blk, 0, 1)
    tile = bpy.data.images.new("cloth tile " + kind, CLOTH_PX, CLOTH_PX, alpha=False)
    if kind == "normal":
        tile.colorspace_settings.name = "Non-Color"
    tile.pixels.foreach_set(out.ravel())
    tile.filepath_raw = CLOTH_TILE_FILES[kind]
    tile.file_format = "PNG"
    tile.save()
    bpy.data.images.remove(tile)


def _blur(a, r):
    """Box blur of an (h, w, c) block over (2r+1) texels, mirrored at its edges (as the repeat is)."""
    for ax in (0, 1):
        pad = [(0, 0)] * 3
        pad[ax] = (r + 1, r)
        c = np.cumsum(np.pad(a, pad, mode="reflect"), axis=ax)
        n = a.shape[ax]
        a = (np.take(c, range(2 * r + 1, 2 * r + 1 + n), axis=ax) - np.take(c, range(0, n), axis=ax)) / (2 * r + 1)
    return a


def cloth_material():
    """"PG | wall_cloth": the seamless cloth tile (repeating)."""
    m = k.slot("wall_cloth")
    nt = m.node_tree
    if any(nd.type == "TEX_IMAGE" for nd in nt.nodes) or not os.path.exists(CLOTH_TILE_FILES["basecolor"]):
        return m
    bsdf = next(nd for nd in nt.nodes if nd.type == "BSDF_PRINCIPLED")
    col = nt.nodes.new("ShaderNodeTexImage")
    col.image = bpy.data.images.load(CLOTH_TILE_FILES["basecolor"], check_existing=True)
    nt.links.new(col.outputs["Color"], bsdf.inputs["Base Color"])
    nrm = nt.nodes.new("ShaderNodeTexImage")
    nrm.image = bpy.data.images.load(CLOTH_TILE_FILES["normal"], check_existing=True)
    nrm.image.colorspace_settings.name = "Non-Color"
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(nrm.outputs["Color"], nm.inputs["Color"])
    nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    return m


def wall_material():
    """"PG | wall" with the baked maps (once they exist)."""
    m = k.slot("wall")
    nt = m.node_tree
    if any(nd.type == "TEX_IMAGE" for nd in nt.nodes) or not os.path.exists(BAKE["basecolor"]):
        return m
    bsdf = next(nd for nd in nt.nodes if nd.type == "BSDF_PRINCIPLED")
    col = nt.nodes.new("ShaderNodeTexImage")
    col.image = bpy.data.images.load(BAKE["basecolor"], check_existing=True)
    col.extension = "EXTEND"
    nt.links.new(col.outputs["Color"], bsdf.inputs["Base Color"])
    nrm = nt.nodes.new("ShaderNodeTexImage")
    nrm.image = bpy.data.images.load(BAKE["normal"], check_existing=True)
    nrm.image.colorspace_settings.name = "Non-Color"
    nrm.extension = "EXTEND"
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(nrm.outputs["Color"], nm.inputs["Color"])
    nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    return m


# --- the test wall and its stills ------------------------------------------------------------------------------------

def main(args):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new("PG G0 walls")
    bpy.context.scene.collection.children.link(col)
    src = load_bay()
    sec = Section(src)
    bake(src, sec, force="bake" in args)
    src.hide_render = True
    # The test wall, 9 m: five repeats along -x to an inner corner, three along -y from it (the room at -x -y), a
    # fold of the repeat (a post) on the corner.
    H = 9.0
    path = [(-5 * REPEAT, 0), (0, 0), (0, -3 * REPEAT)]
    wall = wall_run(sec, path, H, "PG wall 9m test", origin=1, collection=col)
    print("TEST wall: %d tris over %.1f m (%.0f tris per metre), repeat %.3f m" %
          (k.tris([wall]), 8 * REPEAT, k.tris([wall]) / (8 * REPEAT), REPEAT))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "wall_src", "pg_walls_tripo.blend"))
    if "stills" not in args:
        return
    out_dir = os.path.join(HERE, "stills", "g0", "parts")
    sc, cam = k.still_setup(1400, 1000, lens=50)
    k.aim(cam, (-2.6, -1.4, 4.2), -28, 8, 24)
    sc.render.filepath = os.path.join(out_dir, "walls_tripo_9m.png")
    bpy.ops.render.render(write_still=True)
    sc.render.resolution_x, sc.render.resolution_y = 900, 600
    for still, target, yaw, pitch, dist in (("walls_tripo_dado_full", (-2.2, -.6, .8), -35, 12, 4),
                                            ("walls_tripo_cornice_corner", (-.6, -.6, 8.4), -45, -14, 4),
                                            ("walls_tripo_dado_corner", (-.6, -.6, .7), -45, 18, 3.5)):
        k.aim(cam, target, yaw, pitch, dist)
        sc.render.filepath = os.path.join(out_dir, still + ".png")
        bpy.ops.render.render(write_still=True)
    for old in ("walls_tripo_9m_game.png", "walls_tripo_dado_game.png"):      # the cut-piece stills
        if os.path.exists(os.path.join(out_dir, old)):
            os.remove(os.path.join(out_dir, old))
    print("STILLS", out_dir)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
