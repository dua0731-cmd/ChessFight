"""rm_anim_lib.py - shared tools for the royal menagerie's rigged animals (R1121, 12-21): the tiger (rm_anim_tiger.py) and
the crocodile (../crocodile/rm_anim_crocodile.py import this file from here). Headless Blender 5.2 only.

The user gave each animal as one Tripo mesh (about 100k triangles, 1 m long, facing -Y, 4096 maps, no bones). Each
animal script runs the same road with its own numbers (a cfg dict):

  load       the Tripo mesh, world transform applied, its maps read from the .fbm folder beside it
  straighten a body bent in the top view (the tiger walks round a curve) mapped onto a straight middle line: every
             vertex keeps its distance across the line and its height, and goes as far along as its foot point is
             along the curve (legs, head and tail turn with the body; the rest pose is then symmetric)
  place      scaled to the map's size, the origin on the ground under the body's middle, nose to -Y
  low        decimated to about cfg tris, more triangles kept round the joints (a vertex group the decimation spares)
  mouth      the closed mouth cut open along its painted lip line (cut_mouth), a mouth pocket (palate, floor, cheeks,
             throat) built from the two lips inward (build_pocket), teeth and a tongue as pieces of their own
  uv / bake  fresh uvs for the skin in the left 93 % of the square, a palette strip on the right for the mouth's
             pieces (gum to throat, teeth, tongue); colour and roughness carried from the nearest point of the
             original surface (no bake rays to miss in the fur tufts' grooves - PITFALLS 153), the normal map baked
             (Cycles, selected to active) with the original's normal map in it
  rig        deform bones only (names lower_case with _l / _r, 'root' on the ground), bone heat weights, then fixed
             by rule where the heat cannot see (jaw, ears, mouth pieces), smoothed, four bones a vertex, and checked:
             every bone but root carries a weight over 0.05 somewhere (Unity strips a bone without one)
  poses      the bend test: rest | pose side by side on white (game distance and close)
  export     <Animal>_rig.fbx: mesh + deform bones, scale 1, no animation

Axes: Blender, the animal faces -Y, up +Z, its left is +X (bones '_l' on +X). Unity gets -Z forward / Y up (FBX).
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

BLENDER_LIB_VERSION = 1


def log(*a):
    print("[rm anim]", *a, flush=True)


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = "METRIC"
    sc.render.fps = 30
    return sc


def activate(ob, *others):
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")
    for o in others:
        o.select_set(True)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob


def tris(me):
    return sum(len(p.vertices) - 2 for p in me.polygons)


def vco(me):
    a = np.zeros(len(me.vertices) * 3)
    me.vertices.foreach_get("co", a)
    return a.reshape(-1, 3)


def set_vco(me, co):
    me.vertices.foreach_set("co", np.asarray(co, np.float64).ravel())
    me.update()


def smoothstep(x):
    x = np.clip(x, 0.0, 1.0)
    return x * x * (3 - 2 * x)


def gate(x, a, b):
    """0 at a, 1 at b, smooth between (a > b turns it round)."""
    return smoothstep((np.asarray(x, float) - a) / (b - a))


# ---------------------------------------------------------------------------------------------- load

def load_tripo(fbx):
    """The Tripo mesh with its world transform applied (Tripo: one mesh, 1 m long, feet on z 0), smooth shaded, and its
    four maps {basecolor, normal, roughness} from the .fbm folder (the metal map is left: animals are not metal)."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=fbx)
    new = [o for o in bpy.data.objects if o not in before]
    ob = next(o for o in new if o.type == "MESH")
    mw = ob.matrix_world.copy()
    ob.parent = None
    ob.data.transform(mw)
    ob.matrix_world = Matrix.Identity(4)
    for o in new:
        if o is not ob:
            bpy.data.objects.remove(o)
    for p in ob.data.polygons:
        p.use_smooth = True
    fbm = os.path.splitext(fbx)[0] + ".fbm"
    maps = {}
    for key in ("basecolor", "normal", "roughness"):
        f = next(os.path.join(fbm, n) for n in os.listdir(fbm) if n.endswith("_%s.jpg" % key))
        img = bpy.data.images.load(f, check_existing=True)
        img.colorspace_settings.name = "sRGB" if key == "basecolor" else "Non-Color"
        maps[key] = img
    log("loaded", os.path.basename(fbx), len(ob.data.vertices), "verts", tris(ob.data), "tris")
    return ob, maps


def image_pixels(img):
    w, h = img.size
    a = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(a)
    return a.reshape(h, w, 4)


def loop_uvs(me, layer=None):
    uvl = me.uv_layers[layer] if layer else me.uv_layers.active
    a = np.zeros(len(me.loops) * 2)
    uvl.data.foreach_get("uv", a)
    return a.reshape(-1, 2)


def bilinear(px, uv):
    h, w = px.shape[:2]
    x = uv[:, 0] * w - 0.5
    y = uv[:, 1] * h - 0.5
    x0 = np.floor(x).astype(int)
    y0 = np.floor(y).astype(int)
    fx = (x - x0)[:, None]
    fy = (y - y0)[:, None]
    xa, xb = np.clip(x0, 0, w - 1), np.clip(x0 + 1, 0, w - 1)
    ya, yb = np.clip(y0, 0, h - 1), np.clip(y0 + 1, 0, h - 1)
    return (px[ya, xa] * (1 - fx) * (1 - fy) + px[ya, xb] * fx * (1 - fy) + px[yb, xa] * (1 - fx) * fy
            + px[yb, xb] * fx * fy)


def vertex_colours(ob, img):
    """Each vertex's base colour (mean over its corners' texels) - for finding painted lines (lips) on the mesh."""
    me = ob.data
    px = image_pixels(img)
    uv = loop_uvs(me)
    lv = np.zeros(len(me.loops), np.int64)
    me.loops.foreach_get("vertex_index", lv)
    c = bilinear(px, uv)[:, :3]
    col = np.zeros((len(me.vertices), 3))
    cnt = np.zeros(len(me.vertices))
    np.add.at(col, lv, c)
    np.add.at(cnt, lv, 1)
    return col / np.maximum(cnt, 1)[:, None]


# ---------------------------------------------------------------------------------------------- straighten

def middle_line(co, bins=48, upper=0.55, sigma=1.6):
    """The body's middle line in the top view: for slices along y, the middle of the x span of the slice's upper part
    (z over `upper` of its top - the legs stay out), smoothed along y. Returns (ys, xs) samples."""
    lo, hi = co[:, 1].min(), co[:, 1].max()
    edges = np.linspace(lo, hi, bins + 1)
    ys, xs = [], []
    for a, b in zip(edges[:-1], edges[1:]):
        s = (co[:, 1] >= a) & (co[:, 1] < b)
        if s.sum() < 10:
            continue
        c = co[s]
        top = c[:, 2].max()
        u = c[c[:, 2] > top * upper] if top > 0 else c
        if len(u) < 5:
            u = c
        ys.append((a + b) / 2)
        xs.append((u[:, 0].min() + u[:, 0].max()) / 2)
    ys, xs = np.array(ys), np.array(xs)
    k = np.arange(-4, 5)
    g = np.exp(-0.5 * (k / sigma) ** 2)
    pad = np.concatenate([np.full(4, xs[0]), xs, np.full(4, xs[-1])])
    sm = np.array([(pad[i:i + 9] * g).sum() / g.sum() for i in range(len(xs))])
    return ys, sm


def straighten(ob, y_ref, bins=48, upper=0.55):
    """Maps the mesh's bent middle line (middle_line) onto the straight line x = 0: each vertex keeps its signed
    distance across the line and its height and moves to y_ref + (arc length from y_ref's foot point). Returns the
    largest sideways offset of the line before (m)."""
    me = ob.data
    co = vco(me)
    ys, xs = middle_line(co, bins, upper)
    t = np.linspace(co[:, 1].min() - 0.05, co[:, 1].max() + 0.05, 2000)
    c = np.interp(t, ys, xs)
    P = np.stack([c, t], 1)
    seg = np.diff(P, axis=0)
    arc = np.concatenate([[0.0], np.cumsum(np.linalg.norm(seg, axis=1))])
    arc -= np.interp(y_ref, t, arc)
    tang = np.gradient(P, axis=0)
    tang /= np.linalg.norm(tang, axis=1, keepdims=True)
    nrm = np.stack([tang[:, 1], -tang[:, 0]], 1)        # +x side of a curve heading +y
    out = co.copy()
    for s in range(0, len(co), 4000):
        q = co[s:s + 4000, :2]
        d2 = ((q[:, None, :] - P[None, :, :]) ** 2).sum(2)
        i = d2.argmin(1)
        # refine on the segment either side
        best = P[i]
        off = q - best
        along = (off * tang[i]).sum(1)
        side = (off * nrm[i]).sum(1)
        out[s:s + 4000, 0] = side
        out[s:s + 4000, 1] = y_ref + arc[i] + along
    set_vco(me, out)
    bend = float(np.abs(xs - np.interp(y_ref, ys, xs)).max())
    log("straightened: the middle line wandered %.3f (model units) from x at y_ref" % bend)
    return bend


def place(ob, scale, origin_xy, ground=None):
    """Scales about the world origin, then moves so origin_xy (the old units) is at x = y = 0 and the lowest point (or
    `ground`) at z = 0."""
    me = ob.data
    co = vco(me)
    z0 = co[:, 2].min() if ground is None else ground
    co[:, 0] -= origin_xy[0]
    co[:, 1] -= origin_xy[1]
    co[:, 2] -= z0
    set_vco(me, co * scale)


def mirror_symmetry_error(co, tol=0.03):
    """How far the mesh is from its own mirror (x -> -x): median distance from each mirrored vertex to the nearest vertex."""
    from mathutils.kdtree import KDTree
    kd = KDTree(len(co))
    for i, p in enumerate(co):
        kd.insert(p, i)
    kd.balance()
    sample = co[:: max(1, len(co) // 3000)]
    d = [kd.find((-p[0], p[1], p[2]))[2] for p in sample]
    return float(np.median(d)), float(np.percentile(d, 95))


# ---------------------------------------------------------------------------------------------- decimate

def spare_group(ob, joints, radius, name="spare"):
    """A vertex group weighted 1 near each joint point (falling off to 0 at its radius) - the decimation keeps more
    triangles there, so the joints bend on rings of their own."""
    co = vco(ob.data)
    w = np.zeros(len(co))
    for p, r in zip(joints, radius):
        d = np.linalg.norm(co - np.asarray(p), axis=1)
        w = np.maximum(w, 1.0 - smoothstep(d / r))
    g = ob.vertex_groups.new(name=name)
    for i in np.flatnonzero(w > 0.01):
        g.add([int(i)], float(w[i]), "REPLACE")
    return g


def decimate_copy(hi, target, name, spare=None, spare_factor=1.0, symmetry=True):
    """A lightened copy of hi (collapse, triangulated). symmetry keeps the left and right halves alike (across x = 0).
    spare (a vertex group, weight 1 = keep): tried on the tiger 12-21 and dropped - weight 0 collapses hard, the body
    fell to a cone; the plain symmetric collapse kept the face, paws and ruff closest to the Tripo model."""
    me = hi.data.copy()
    low = bpy.data.objects.new(name, me)
    me.name = name
    bpy.context.scene.collection.objects.link(low)
    activate(low)
    before = tris(me)
    d = low.modifiers.new("lighten", "DECIMATE")
    d.ratio = min(1.0, target / before)
    d.use_collapse_triangulate = True
    if symmetry:
        d.use_symmetry = True
        d.symmetry_axis = "X"
    if spare:
        d.vertex_group = spare
        d.vertex_group_factor = spare_factor
        d.invert_vertex_group = True
    bpy.ops.object.modifier_apply(modifier=d.name)
    for g in list(low.vertex_groups):
        low.vertex_groups.remove(g)
    log("decimated %s: %d -> %d tris" % (name, before, tris(me)))
    return low


# ---------------------------------------------------------------------------------------------- pictures

def white_world(sc, colour=(1.0, 1.0, 1.0)):
    if sc.world is None:
        sc.world = bpy.data.worlds.new("w")
    sc.world.color = colour


def setup_workbench(res_x, res_y, colour_type="TEXTURE", light="STUDIO", shadows=True):
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sh = sc.display.shading
    sh.light = light
    sh.color_type = colour_type
    sh.show_shadows = shadows
    sh.shadow_intensity = 0.35
    sh.show_cavity = False
    try:
        sh.studio_light = "outdoor.sl" if light == "STUDIO" else sh.studio_light
    except TypeError:
        pass
    sc.render.resolution_x = res_x
    sc.render.resolution_y = res_y
    sc.render.resolution_percentage = 100
    sc.render.film_transparent = False
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    white_world(sc)
    return sc


def look_camera(target, direction, size=None, lens=None, dist=10.0, name="cam"):
    """A camera at target + direction * dist looking at target (up = +Z unless looking straight down/up). size: an
    orthographic width; lens: a perspective focal length (mm)."""
    sc = bpy.context.scene
    cam = bpy.data.objects.get(name)
    if cam is None:
        cam = bpy.data.objects.new(name, bpy.data.cameras.new(name))
        sc.collection.objects.link(cam)
    d = Vector(direction).normalized()
    up = Vector((0, 0, 1)) if abs(d.z) < 0.95 else Vector((0, 1, 0))
    z = d
    x = up.cross(z).normalized()
    y = z.cross(x)
    loc = Vector(target) + d * dist
    cam.matrix_world = Matrix(((x.x, y.x, z.x, loc.x), (x.y, y.y, z.y, loc.y), (x.z, y.z, z.z, loc.z), (0, 0, 0, 1)))
    if size is not None:
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = size
    else:
        cam.data.type = "PERSP"
        cam.data.lens = lens or 50
    cam.data.clip_start = 0.05
    cam.data.clip_end = 500
    sc.camera = cam
    return cam


def shoot(path):
    sc = bpy.context.scene
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    return path


def read_png(path):
    im = bpy.data.images.load(path)
    w, h = im.size
    a = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)
    bpy.data.images.remove(im)
    return a


def write_png(arr, path, colorspace="sRGB"):
    h, w = arr.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    im.colorspace_settings.name = colorspace
    a = arr
    if a.shape[2] == 3:
        a = np.concatenate([a, np.ones((h, w, 1), np.float32)], 2)
    im.pixels.foreach_set(a.astype(np.float32).ravel())
    im.filepath_raw = path
    im.file_format = "PNG"
    im.save()
    bpy.data.images.remove(im)


def sheet(paths, cols, out, gap=8, labels=None):
    """Images side by side (rows of `cols`), white gaps. Image rows are bottom-up in Blender: the first image is drawn
    top-left."""
    ims = [read_png(p) for p in paths]
    h = max(i.shape[0] for i in ims)
    w = max(i.shape[1] for i in ims)
    rows = (len(ims) + cols - 1) // cols
    big = np.ones((rows * h + (rows - 1) * gap, cols * w + (cols - 1) * gap, 4), np.float32)
    for k, a in enumerate(ims):
        r, c = divmod(k, cols)
        y0 = (rows - 1 - r) * (h + gap)
        x0 = c * (w + gap)
        big[y0:y0 + a.shape[0], x0:x0 + a.shape[1]] = a
    write_png(big, out)
    for p in paths:
        pass
    return out


# ---------------------------------------------------------------------------------------------- head straight

def turn_head(ob, pivot, y_from, y_to, search=12.0, step=0.5, sample_ymax=None):
    """Turns the head about a vertical axis through `pivot` (a vertex at y beyond y_to all the way, y_from none of it,
    smooth between) by the angle that makes the head most its own mirror (x -> -x): a Tripo animal looking a little to
    one side. Returns the angle (degrees)."""
    from mathutils.kdtree import KDTree
    me = ob.data
    co = vco(me)
    w = gate(co[:, 1], y_from, y_to)
    head = w > 0.999 if sample_ymax is None else (co[:, 1] < sample_ymax)
    H = co[head]
    px, py = pivot[0], pivot[1]

    def turned(P, ww, deg):
        a = np.radians(deg) * ww
        c, s = np.cos(a), np.sin(a)
        x, y = P[:, 0] - px, P[:, 1] - py
        out = P.copy()
        out[:, 0] = px + c * x - s * y
        out[:, 1] = py + s * x + c * y
        return out

    best = (1e9, 0.0)
    sample = np.arange(0, len(H), max(1, len(H) // 2500))
    for deg in np.arange(-search, search + 1e-6, step):
        T = turned(H, np.ones(len(H)), deg)
        kd = KDTree(len(T))
        for i, p in enumerate(T):
            kd.insert(p, i)
        kd.balance()
        err = np.median([kd.find((-T[i, 0], T[i, 1], T[i, 2]))[2] for i in sample])
        if err < best[0]:
            best = (err, deg)
    set_vco(me, turned(co, w, best[1]))
    log("head turned %.1f deg (mirror error %.4f)" % (best[1], best[0]))
    return best[1]


def sample_surface_colour(ob, img, mask_fn, n=16, seed=1):
    """Points sampled over the faces whose middle passes mask_fn(middles) and their base colour: (points, rgb)."""
    me = ob.data
    px = image_pixels(img)
    co = vco(me)
    me.calc_loop_triangles()
    tv = np.array([t.vertices[:] for t in me.loop_triangles])
    tl = np.array([t.loops[:] for t in me.loop_triangles])
    uv = loop_uvs(me)
    keep = mask_fn(co[tv].mean(1))
    tv, tl = tv[keep], tl[keep]
    rng = np.random.default_rng(seed)
    P, C = [], []
    for _ in range(n):
        b = rng.dirichlet((1, 1, 1), len(tv))
        P.append((co[tv] * b[:, :, None]).sum(1))
        C.append(bilinear(px, (uv[tl] * b[:, :, None]).sum(1))[:, :3])
    return np.concatenate(P), np.concatenate(C)


def fit_lip(points, prior_y, prior_z, band, y_lo, y_hi, step):
    """The lip line as z(y): the painted line's points within `band` of a rough prior line (prior_y, prior_z), both
    sides mirrored together, a median per step of y, smoothed. Returns (ys, zs, count per bin)."""
    pz = np.interp(points[:, 1], prior_y, prior_z)
    P = points[np.abs(points[:, 2] - pz) < band]
    ys = np.arange(y_lo, y_hi + 1e-9, step)
    zs, ns = [], []
    for y in ys:
        s = np.abs(P[:, 1] - y) < step * 0.75
        ns.append(int(s.sum()))
        zs.append(np.median(P[s, 2]) if s.sum() >= 4 else np.nan)
    zs = np.array(zs)
    ok = ~np.isnan(zs)
    zs = np.interp(ys, ys[ok], zs[ok])
    k = np.array([0.25, 0.5, 0.25])
    sm = zs.copy()
    sm[1:-1] = np.convolve(zs, k, "valid")
    return ys, sm, ns


# ---------------------------------------------------------------------------------------------- mouth

PART_SKIN, PART_POCKET, PART_TEETH, PART_TONGUE = 0, 1, 2, 3


def cut_mouth(ob, lip_y, lip_z, y_corner, xmax, band):
    """Opens the closed mouth: every edge in front of y_corner, within xmax across and `band` of the lip line, that
    crosses the lip surface z = lip(y) is split where it crosses, the crossings joined face by face into one chain from
    one corner round the front to the other, and the chain split apart (its two ends stay shared). Returns (upper,
    lower, normals): the two lips as vertex index lists from the +x corner to the -x corner (the same corners at both
    ends) and every vertex's smooth normal before the cut (for custom normals: the closed lips show no seam)."""
    me = ob.data
    me.update()
    normals_before = np.array([v.normal[:] for v in me.vertices])
    bm = bmesh.new()
    bm.from_mesh(me)
    F = lambda y: float(np.interp(y, lip_y, lip_z))

    def inside(v):
        return v.co.y < y_corner and abs(v.co.x) < xmax and abs(v.co.z - F(v.co.y)) < band

    def s(v):
        d = v.co.z - F(v.co.y)
        return d if abs(d) > 1e-6 else 1e-6

    cross = [e for e in bm.edges if inside(e.verts[0]) and inside(e.verts[1]) and s(e.verts[0]) * s(e.verts[1]) < 0]
    made = set()
    for e in cross:
        a, b = e.verts
        sa, sb = s(a), s(b)
        t = sa / (sa - sb)
        pa, pb = a.co.copy(), b.co.copy()
        ne, nv = bmesh.utils.edge_split(e, a, t)
        nv.co = pa.lerp(pb, t)
        made.add(nv)
    pairs = []
    for f in bm.faces:
        cv = [v for v in f.verts if v in made]
        if len(cv) == 2:
            pairs.append(cv)
    chain_edges = []
    for a, b in pairs:
        res = bmesh.ops.connect_verts(bm, verts=[a, b])
        chain_edges += res["edges"]
    # the chain: the biggest connected run of new edges, a simple path
    adj = {}
    for e in chain_edges:
        a, b = e.verts
        adj.setdefault(a, []).append(e)
        adj.setdefault(b, []).append(e)
    seen, comps = set(), []
    for v in adj:
        if v in seen:
            continue
        comp, stack = [], [v]
        seen.add(v)
        while stack:
            x = stack.pop()
            comp.append(x)
            for e in adj[x]:
                y = e.other_vert(x)
                if y not in seen:
                    seen.add(y)
                    stack.append(y)
        comps.append(comp)
    comp = max(comps, key=len)
    deg = {v: len(adj[v]) for v in comp}
    if max(deg.values()) > 2:
        raise SystemExit("mouth cut: the lip chain branches (%d)" % max(deg.values()))
    ends = [v for v in comp if deg[v] == 1]
    if len(ends) != 2:
        raise SystemExit("mouth cut: the lip chain is not a path (%d ends)" % len(ends))
    ends.sort(key=lambda v: -v.co.x)
    path = [ends[0]]
    prev_e = None
    while path[-1] is not ends[1]:
        x = path[-1]
        e = next(e for e in adj[x] if e is not prev_e)
        path.append(e.other_vert(x))
        prev_e = e
    edges = []
    for a, b in zip(path[:-1], path[1:]):
        edges.append(next(e for e in a.link_edges if e.other_vert(a) is b))
    log("mouth cut: %d crossing edges, chain of %d vertices from x %.3f to x %.3f (%d pieces dropped)" % (
        len(cross), len(path), ends[0].co.x, ends[1].co.x, len(comps) - 1))
    # where each chain vertex was (it gets two copies): its smooth normal from the uncut surface nearest it
    pos = [v.co.copy() for v in path]
    bmesh.ops.split_edges(bm, edges=edges)
    bm.verts.ensure_lookup_table()
    bm.verts.index_update()
    # the slit's boundary: walk both lips
    bnd = [e for e in bm.edges if e.is_boundary]
    badj = {}
    for e in bnd:
        for v in e.verts:
            badj.setdefault(v, []).append(e)
    A = min(badj, key=lambda v: (v.co - pos[0]).length)
    B = min(badj, key=lambda v: (v.co - pos[-1]).length)
    lips = []
    for first in badj[A]:
        run = [A]
        e = first
        while True:
            v = e.other_vert(run[-1])
            run.append(v)
            if v is B:
                break
            e = next(x for x in badj[v] if x is not e)
        lips.append(run)
    if len(lips) != 2 or len(lips[0]) != len(lips[1]):
        raise SystemExit("mouth cut: the lips do not pair up")

    def above(run):
        acc = 0.0
        for v in run[1:-1]:
            for f in v.link_faces:
                c = f.calc_center_median()
                acc += c.z - F(c.y)
        return acc

    upper, lower = (lips[0], lips[1]) if above(lips[0]) > above(lips[1]) else (lips[1], lips[0])
    ui = [v.index for v in upper]
    li = [v.index for v in lower]
    bm.to_mesh(me)
    bm.free()
    me.update()
    # smooth normals for the lip vertices from the surface before the cut (nearest of the old vertices)
    from mathutils.kdtree import KDTree
    return ui, li, normals_before


def resample_run(P, n):
    """A polyline P (k, 3) resampled to n points evenly by arc length."""
    d = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))])
    t = np.linspace(0, d[-1], n)
    return np.stack([np.interp(t, d, P[:, i]) for i in range(3)], 1)


def build_pocket(ob, upper, lower, throat, rings=5, reach=0.93, dome=0.0, dip=0.0, lip_band=0.0):
    """The inside of the mouth, from the two lips (cut_mouth) inward: a roof under the upper lip and a floor over the
    lower one, each `rings` rows that close in on `throat` (a point at the back of the mouth: row k of lip point p is
    p + (throat - p) * reach * k / rings), sharing the two cheek columns (from the corners) and the last row (the throat)
    - one bag, open only along the lips. The roof bulges up by `dome`, the floor sinks by `dip` (m, most in the middle),
    so the closed mouth's two sheets lie apart inside the head. Writes the face attribute 'part' (PART_POCKET) and the
    vertex attributes 'jaw' (0 the head .. 1 the jaw: the roof 0, the floor 1, the cheeks and the throat between) and
    'pal' (0 at the lips .. 1 at the throat: the palette's gradient). Returns the new vertices' indices."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    # layers first: adding one reallocates the elements (references taken before it die)
    jaw_l = bm.verts.layers.float.get("jaw") or bm.verts.layers.float.new("jaw")
    pal_l = bm.verts.layers.float.get("pal") or bm.verts.layers.float.new("pal")
    part_l = bm.faces.layers.int.get("part") or bm.faces.layers.int.new("part")
    bm.verts.ensure_lookup_table()
    U = [bm.verts[i] for i in upper]
    D = [bm.verts[i] for i in lower]
    n = len(U)
    T = Vector(throat)
    R = [v.co.copy() for v in U]
    for v in bm.verts:
        v[jaw_l] = -1.0
    for v in U:
        v[jaw_l], v[pal_l] = 0.0, 0.0
    for v in D[1:-1]:
        v[jaw_l], v[pal_l] = 1.0, 0.0
    U[0][jaw_l] = U[-1][jaw_l] = 0.5

    def at(i, k, sign):
        g = reach * k / rings
        p = R[i] + (T - R[i]) * g
        wi = math.sin(math.pi * i / (n - 1))
        bulge = math.sin(math.pi * min(1.0, k / max(rings - 1, 1)))
        p.z += (dome if sign > 0 else -dip) * bulge * wi
        return p

    roof = [U]
    floor = [D]
    new = []
    for k in range(1, rings + 1):
        rr, fr = [], []
        for i in range(n):
            share = i == 0 or i == n - 1 or k == rings
            if share:
                v = bm.verts.new(at(i, k, 0) if k == rings else R[i] + (T - R[i]) * (reach * k / rings))
                v[jaw_l] = 0.5
                v[pal_l] = k / rings
                rr.append(v)
                fr.append(v)
                new.append(v)
            else:
                a = bm.verts.new(at(i, k, 1))
                b = bm.verts.new(at(i, k, -1))
                cheek = min(i, n - 1 - i) / 3.0
                a[jaw_l] = 0.5 - 0.5 * min(1.0, cheek) * (1.0 - (k / rings) ** 2)
                b[jaw_l] = 0.5 + 0.5 * min(1.0, cheek) * (1.0 - (k / rings) ** 2)
                a[pal_l] = b[pal_l] = k / rings
                rr.append(a)
                fr.append(b)
                new += [a, b]
        roof.append(rr)
        floor.append(fr)
    faces = []
    for rows, want in ((roof, -1.0), (floor, 1.0)):
        made = []
        for k in range(rings):
            for i in range(n - 1):
                q = [rows[k][i], rows[k][i + 1], rows[k + 1][i + 1], rows[k + 1][i]]
                if len(set(q)) < 4:
                    q = list(dict.fromkeys(q))
                    if len(q) < 3:
                        continue
                try:
                    f = bm.faces.new(q)
                except ValueError:
                    continue
                f[part_l] = PART_POCKET
                made.append(f)
        # roof faces look down into the mouth, the floor's up
        bm.normal_update()
        score = sum(f.normal.z for f in made)
        if score * want < 0:
            bmesh.ops.reverse_faces(bm, faces=made)
        faces += made
    for f in faces:
        f.smooth = True
    bm.normal_update()
    bm.verts.index_update()
    ids = [v.index for v in new]
    bm.to_mesh(me)
    bm.free()
    me.update()
    log("mouth pocket: %d lip points, %d rings, %d faces" % (n, rings, len(faces)))
    return ids


def add_cone(bm, base, direction, length, radius, bend=0.0, bend_dir=None, sides=8, rows=4, part=PART_TEETH, jaw=0.0,
             flat=1.0):
    """A tooth: a cone from `base` along `direction` (length, base radius), curving toward bend_dir by `bend` (m at the
    tip); flat < 1 squashes it across bend_dir (a blade). Palette v runs 0 at the root to 1 at the tip."""
    jaw_l = bm.verts.layers.float.get("jaw")
    pal_l = bm.verts.layers.float.get("pal")
    part_l = bm.faces.layers.int.get("part")
    d = Vector(direction).normalized()
    side = Vector(bend_dir).normalized() if bend_dir is not None else d.orthogonal().normalized()
    side = (side - d * side.dot(d)).normalized()
    other = d.cross(side).normalized()
    ringsv = []
    for r in range(rows):
        t = r / rows
        c = Vector(base) + d * (length * t) + side * (bend * t * t)
        rad = radius * (1.0 - t) ** 0.85
        ring = []
        for s in range(sides):
            a = 2 * math.pi * s / sides
            v = bm.verts.new(c + other * (math.cos(a) * rad) + side * (math.sin(a) * rad * flat))
            v[jaw_l], v[pal_l] = jaw, t
            ring.append(v)
        ringsv.append(ring)
    tip = bm.verts.new(Vector(base) + d * length + side * bend)
    tip[jaw_l], tip[pal_l] = jaw, 1.0
    made = []
    for r in range(rows - 1):
        for s in range(sides):
            made.append(bm.faces.new([ringsv[r][s], ringsv[r][(s + 1) % sides], ringsv[r + 1][(s + 1) % sides],
                                      ringsv[r + 1][s]]))
    for s in range(sides):
        made.append(bm.faces.new([ringsv[-1][s], ringsv[-1][(s + 1) % sides], tip]))
    made.append(bm.faces.new(list(reversed(ringsv[0]))))
    for f in made:
        f[part_l] = part
        f.smooth = True
    bm.normal_update()
    # outward: the first side face's normal away from the axis
    f0 = made[0]
    c = f0.calc_center_median()
    axis = Vector(base) + d * (c - Vector(base)).dot(d)
    if f0.normal.dot(c - axis) < 0:
        bmesh.ops.reverse_faces(bm, faces=made)
    return made


def add_tongue(bm, points, widths, lift, thick, jaw=1.0, sides=10):
    """A tongue lying along `points` (tip first, on the mouth's floor): an arched top whose edges tuck under by `thick`
    (m) - open below, inside the floor. widths: the half width at each point; lift: how high its middle stands."""
    jaw_l = bm.verts.layers.float.get("jaw")
    pal_l = bm.verts.layers.float.get("pal")
    part_l = bm.faces.layers.int.get("part")
    P = [Vector(p) for p in points]
    rows = []
    for k, (p, w) in enumerate(zip(P, widths)):
        fwd = (P[min(k + 1, len(P) - 1)] - P[max(k - 1, 0)]).normalized()
        across = fwd.cross(Vector((0, 0, 1))).normalized()
        up = across.cross(fwd).normalized()
        if up.z < 0:
            up = -up
        row = []
        for s in range(sides + 1):
            a = math.pi * s / sides
            x = -math.cos(a)
            h = math.sin(a) * lift - (1.0 - math.sin(a)) * thick
            v = bm.verts.new(p + across * (x * w) + up * h)
            v[jaw_l], v[pal_l] = jaw, k / (len(P) - 1)
            row.append(v)
        rows.append(row)
    made = []
    for k in range(len(rows) - 1):
        for s in range(sides):
            made.append(bm.faces.new([rows[k][s], rows[k][s + 1], rows[k + 1][s + 1], rows[k + 1][s]]))
    for f in made:
        f[part_l] = PART_TONGUE
        f.smooth = True
    bm.normal_update()
    if sum(f.normal.z for f in made) < 0:
        bmesh.ops.reverse_faces(bm, faces=made)
    return made


def lip_normals(ob, upper, lower, normals_before, old_count):
    """Custom normals: every skin corner keeps its vertex's smooth normal, the two lips' vertices the normal of the uncut
    surface where they are (the closed lips show no seam); the mouth's pieces keep their own face-smooth normals."""
    me = ob.data
    me.update()
    from mathutils.kdtree import KDTree
    part = np.zeros(len(me.polygons), np.int64)
    me.attributes["part"].data.foreach_get("value", part)
    vn = np.array([v.normal[:] for v in me.vertices])
    lipset = set(upper) | set(lower)
    # the lips' vertices: new (made by the cut) or old; for new ones, the old surface's normal at the nearest old vertex
    old = np.array([v.co[:] for v in me.vertices])[:len(normals_before)]
    kd = KDTree(len(old))
    for i, p in enumerate(old):
        kd.insert(p, i)
    kd.balance()
    for i in lipset:
        j = kd.find(me.vertices[i].co)[1]
        vn[i] = normals_before[j] if j < len(normals_before) else vn[i]
    # skin-only smooth normal per vertex (the pocket faces at the lips leave it out)
    skin_n = np.zeros((len(me.vertices), 3))
    for p in me.polygons:
        if part[p.index] == PART_SKIN:
            for v in p.vertices:
                skin_n[v] += np.array(p.normal[:]) * p.area
    pocket_n = np.zeros((len(me.vertices), 3))
    for p in me.polygons:
        if part[p.index] != PART_SKIN:
            for v in p.vertices:
                pocket_n[v] += np.array(p.normal[:]) * p.area
    loops = []
    for p in me.polygons:
        for li, v in zip(p.loop_indices, p.vertices):
            if part[p.index] == PART_SKIN:
                n = vn[v] if v in lipset else skin_n[v]
            else:
                n = pocket_n[v]
            l = np.linalg.norm(n)
            loops.append(n / l if l > 1e-12 else np.array([0, 0, 1.0]))
    me.normals_split_custom_set([tuple(n) for n in loops])


# ---------------------------------------------------------------------------------------------- jaw

def jaw_rule(co, lip_y, lip_z, corner, back=0.25, slope=0.35, soft=0.06):
    """The skin's jaw weight (0 the head .. 1 the jaw) by where it is: in front of the mouth corner, 1 under the lip line
    and 0 over it, a clean step (the cut lips part there); behind the corner the line goes on sloping down (`slope` m
    a metre) and the step softens (`soft` m across it) and fades out over `back` m - the cheek skin behind the corner
    stretches as the jaw opens instead of tearing."""
    y, z = co[:, 1], co[:, 2]
    lz_c = float(np.interp(corner, lip_y, lip_z))
    line = np.where(y <= corner, np.interp(y, lip_y, lip_z), lz_c - slope * (y - corner))
    s = np.maximum(soft * gate(y, corner - 0.05, corner + 0.03), 1e-4)
    w = gate(z, line + s, line - s)
    return w * gate(y, corner + back, corner)


def mouth_parts(me):
    """(skin vertex mask, part per face, jaw attribute per vertex) - the mouth's pieces carry their own jaw value."""
    part = np.zeros(len(me.polygons), np.int64)
    me.attributes["part"].data.foreach_get("value", part)
    jaw = np.zeros(len(me.vertices))
    me.attributes["jaw"].data.foreach_get("value", jaw)
    skin = np.zeros(len(me.vertices), bool)
    for p in me.polygons:
        if part[p.index] == PART_SKIN:
            skin[list(p.vertices)] = True
    return skin, part, jaw


def open_jaw_preview(ob, weights, hinge, degrees):
    """Moves the vertices about the hinge (an axis along x) by weights * degrees, the front going down - a look at the
    opened mouth before there is a rig."""
    co = vco(ob.data)
    a = np.radians(degrees) * weights
    dy, dz = co[:, 1] - hinge[1], co[:, 2] - hinge[2]
    c, s = np.cos(a), np.sin(a)
    out = co.copy()
    out[:, 1] = hinge[1] + dy * c - dz * s
    out[:, 2] = hinge[2] + dy * s + dz * c
    set_vco(ob.data, out)


# ---------------------------------------------------------------------------------------------- uv and bake
# (after the eagle's tu_eagle_v2.py: unwrap, uv_overlaps, nearest_on_high, grow)

SKIN_UV = 0.95          # the skin's uvs fill [0, SKIN_UV] square; the mouth's palette strip is u in [STRIP_U0, STRIP_U1]
STRIP_U0, STRIP_U1 = 0.956, 0.994
STRIP_BANDS = {PART_POCKET: (0.02, 0.38), PART_TEETH: (0.42, 0.62), PART_TONGUE: (0.68, 0.96)}


def _fan(me, mask):
    """(face index, loop triangle) for the faces in mask, each polygon cut as a fan."""
    out = []
    for p in me.polygons:
        if mask[p.index]:
            li = list(p.loop_indices)
            for k in range(1, len(li) - 1):
                out.append((p.index, (li[0], li[k], li[k + 1])))
    return out


def uv_overlaps(me, mask, res=1024):
    """Faces (a mask) in `mask` whose uv lies over another face's (each face's inside, off its own edges, drawn on a
    res x res grid; a texel belongs to the first face drawn there)."""
    uv = loop_uvs(me) * res
    owner = -np.ones((res, res), np.int64)
    bad = np.zeros(len(me.polygons), bool)
    for f, (a_, b_, c_) in _fan(me, mask):
        a, b, c = uv[a_], uv[b_], uv[c_]
        lo = np.maximum(np.floor(np.minimum(np.minimum(a, b), c)).astype(int), 0)
        hi = np.minimum(np.ceil(np.maximum(np.maximum(a, b), c)).astype(int), res - 1)
        xs, ys = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
        xs, ys = xs.ravel(), ys.ravel()
        den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(den) < 1e-12:
            continue
        px, py = xs + 0.5, ys + 0.5
        l1 = ((b[1] - c[1]) * (px - c[0]) + (c[0] - b[0]) * (py - c[1])) / den
        l2 = ((c[1] - a[1]) * (px - c[0]) + (a[0] - c[0]) * (py - c[1])) / den
        inside = (l1 > 0.02) & (l2 > 0.02) & (1.0 - l1 - l2 > 0.02)
        xs, ys = xs[inside], ys[inside]
        hit = owner[ys, xs]
        hit_other = hit[(hit >= 0) & (hit != f)]
        if len(hit_other):
            bad[f] = True
            bad[np.unique(hit_other)] = True
        owner[ys[hit < 0], xs[hit < 0]] = f
    return bad


def unwrap_pieces(ob, mask, min_faces=120, rounds=12):
    """Fresh uvs for the faces in `mask` as a few large pieces (an automatic projection cuts fur tufts into hundreds of
    crumbs, each a seam): every face labelled with the one of six directions it faces most, the labels smoothed over
    the surface, pieces under min_faces joined to the neighbour they share most edge with, seams between pieces (and
    round the mask), each piece flattened with little stretch and packed into the unit square; pieces lying over
    themselves are cut out with three rings round them and the whole laid out again. Faces outside mask keep their uvs."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()
    nf = len(bm.faces)
    normal = np.array([f.normal[:] for f in bm.faces])
    axes = np.array([(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)], float)
    fit = normal @ axes.T
    label = fit.argmax(1)
    label[~mask] = 6
    pairs = np.array([(e.link_faces[0].index, e.link_faces[1].index) for e in bm.edges if len(e.link_faces) == 2])
    pm = mask[pairs[:, 0]] & mask[pairs[:, 1]]
    sp = pairs[pm]
    for _ in range(rounds):
        votes = 1.6 * fit.copy()
        np.add.at(votes, (sp[:, 0], label[sp[:, 1]]), 1.0)
        np.add.at(votes, (sp[:, 1], label[sp[:, 0]]), 1.0)
        new = votes.argmax(1)
        label = np.where(mask, new, 6)
    nbr = [[] for _ in range(nf)]
    for a, b in sp:
        nbr[a].append(b)
        nbr[b].append(a)

    def pieces(label):
        piece = -np.ones(nf, int)
        k = 0
        for f in range(nf):
            if piece[f] >= 0 or not mask[f]:
                continue
            stack = [f]
            piece[f] = k
            while stack:
                x = stack.pop()
                for y in nbr[x]:
                    if piece[y] < 0 and label[y] == label[x]:
                        piece[y] = k
                        stack.append(y)
            k += 1
        return piece, k

    piece, k = pieces(label)
    for _ in range(8):
        size = np.bincount(piece[piece >= 0], minlength=k)
        small = size < min_faces
        if not small.any():
            break
        border = {}
        for a, b in sp:
            pa, pb = piece[a], piece[b]
            if pa != pb:
                for p_, q_ in ((pa, pb), (pb, pa)):
                    if small[p_]:
                        border[(p_, q_)] = border.get((p_, q_), 0) + 1
        best = {}
        for (p_, q_), n in border.items():
            if p_ not in best or n > best[p_][1] or (n == best[p_][1] and size[q_] > size[best[p_][0]]):
                best[p_] = (q_, n)
        new_label = label.copy()
        for p_, (q_, _) in best.items():
            new_label[piece == p_] = label[np.nonzero(piece == q_)[0][0]]
        label = new_label
        piece, k = pieces(label)
    for e in bm.edges:
        lf = e.link_faces
        e.seam = bool(len(lf) != 2 or mask[lf[0].index] != mask[lf[1].index]
                      or (mask[lf[0].index] and piece[lf[0].index] != piece[lf[1].index]))
    for f in bm.faces:
        f.select = bool(mask[f.index])
    bm.to_mesh(me)
    bm.free()
    log("uv pieces", k, "largest", sorted(np.bincount(piece[piece >= 0]).tolist(), reverse=True)[:10])
    activate(ob)
    for attempt in range(7):
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.reveal(select=False)
        bpy.ops.mesh.select_mode(type="FACE")
        bpy.ops.mesh.select_all(action="DESELECT")
        bme = bmesh.from_edit_mesh(me)
        bme.faces.ensure_lookup_table()
        for f in bme.faces:
            f.select = bool(mask[f.index])
        bme.select_flush_mode()
        bmesh.update_edit_mesh(me)
        bpy.ops.mesh.hide(unselected=True)      # the ops below see the masked faces only
        try:
            bpy.ops.uv.unwrap(method="MINIMUM_STRETCH", margin=0.004, fill_holes=True)
        except TypeError:
            bpy.ops.uv.unwrap(method="ANGLE_BASED", margin=0.004)
        bpy.ops.uv.select_all(action="SELECT")
        bpy.ops.uv.average_islands_scale()
        bpy.ops.uv.pack_islands(margin=0.005, rotate=True)
        bpy.ops.mesh.reveal(select=False)
        bpy.ops.object.mode_set(mode="OBJECT")
        bad = uv_overlaps(me, mask)
        log("uv overlaps: faces lying over another", int(bad.sum()))
        if not bad.any() or attempt == 6:
            break
        cut = bad.copy()
        for _ in range(3):
            g = cut.copy()
            g[sp[cut[sp[:, 0]], 1]] = True
            g[sp[cut[sp[:, 1]], 0]] = True
            cut = g & mask
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.faces.ensure_lookup_table()
        for e in bm.edges:
            if len(e.link_faces) == 2 and cut[e.link_faces[0].index] != cut[e.link_faces[1].index]:
                e.seam = True
        bm.to_mesh(me)
        bm.free()
        log("uv: cut out", int(cut.sum()), "faces round them")


def squeeze_uvs(me, mask, scale):
    """The faces in mask: their uvs scaled into [0, scale] (the palette strip keeps the rest)."""
    uv = loop_uvs(me)
    lm = np.zeros(len(me.loops), bool)
    for p in me.polygons:
        if mask[p.index]:
            lm[list(p.loop_indices)] = True
    uv[lm] *= scale
    me.uv_layers.active.data.foreach_set("uv", uv.ravel())


def palette_uvs(me, part, half_width):
    """The mouth's pieces onto the strip: u across the strip by x (-half_width .. half_width), v by the piece's band and
    its 'pal' value (pocket lips -> throat, teeth root -> tip, tongue tip -> back)."""
    pal = np.zeros(len(me.vertices))
    me.attributes["pal"].data.foreach_get("value", pal)
    co = vco(me)
    uv = loop_uvs(me)
    for p in me.polygons:
        k = int(part[p.index])
        if k == PART_SKIN:
            continue
        v0, v1 = STRIP_BANDS[k]
        for li, vi in zip(p.loop_indices, p.vertices):
            u = STRIP_U0 + (STRIP_U1 - STRIP_U0) * float(np.clip((co[vi, 0] + half_width) / (2 * half_width), 0, 1))
            uv[li] = (u, v0 + (v1 - v0) * float(np.clip(pal[vi], 0, 1)))
    me.uv_layers.active.data.foreach_set("uv", uv.ravel())


def bake_setup(samples=1):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = samples
    try:
        sc.cycles.device = "CPU"
    except Exception:
        pass
    sc.render.bake.margin = 0
    return sc


def emit_material(name, build):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(build(nt), em.inputs[0])
    nt.links.new(em.outputs[0], out.inputs[0])
    return m


def float_image(name, size):
    img = bpy.data.images.get(name)
    if img:
        bpy.data.images.remove(img)
    return bpy.data.images.new(name, size, size, alpha=True, float_buffer=True)


def corner_attr(me, name, values):
    old = me.color_attributes.get(name)
    if old:
        me.color_attributes.remove(old)
    a = me.color_attributes.new(name, "FLOAT_COLOR", "CORNER")
    rgba = np.concatenate([values, np.ones((len(values), 1), np.float32)], 1).astype(np.float32)
    a.data.foreach_set("color", rgba.ravel())
    return a


def attr_material(name):
    def build(nt):
        n = nt.nodes.new("ShaderNodeAttribute")
        n.attribute_name = name
        return n.outputs["Color"]
    return emit_material("bake_" + name, build)


def bake_into(ob, mat, img, margin=0, kind="EMIT", **kw):
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    node = mat.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = img
    mat.node_tree.nodes.active = node
    activate(ob)
    bpy.context.scene.render.bake.margin = margin
    bpy.ops.object.bake(type=kind, **kw)
    w, h = img.size
    a = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(a)
    return a.reshape(h, w, 4)


def barycentric(p, a, b, c):
    v0, v1, v2 = b - a, c - a, p - a
    d00, d01, d11 = (v0 * v0).sum(1), (v0 * v1).sum(1), (v1 * v1).sum(1)
    d20, d21 = (v2 * v0).sum(1), (v2 * v1).sum(1)
    den = d00 * d11 - d01 * d01
    den = np.where(np.abs(den) < 1e-20, 1e-20, den)
    v = (d11 * d20 - d01 * d21) / den
    w = (d00 * d21 - d01 * d20) / den
    out = np.clip(np.stack([1.0 - v - w, v, w], 1), 0.0, 1.0)
    return out / np.maximum(out.sum(1, keepdims=True), 1e-9)


def nearest_on_high(low, high, size):
    """Every covered texel of low's active uv carried to the nearest point of high's surface (a bake ray from the low
    surface finds the wrong side in deep grooves - the fur tufts, the eye sockets). Returns (covered mask (size, size),
    high uv at each covered texel, the texel's point in space (size, size, 3))."""
    me = low.data
    lv = np.zeros(len(me.loops), np.int64)
    me.loops.foreach_get("vertex_index", lv)
    co = vco(me)
    lo, hi = co.min(0) - 0.01, co.max(0) + 0.01
    corner_attr(me, "pos01", ((co[lv] - lo) / (hi - lo)).astype(np.float32))
    corner_attr(me, "covered", np.ones((len(lv), 3), np.float32))
    keep = list(me.materials)
    pos = bake_into(low, attr_material("pos01"), float_image("pos01", size), use_selected_to_active=False)[..., :3]
    cov = bake_into(low, attr_material("covered"), float_image("covered", size), use_selected_to_active=False)[..., 0] > 0.5
    me.materials.clear()
    for m in keep:
        me.materials.append(m)
    P = pos[cov] * (hi - lo) + lo
    hm = high.data
    hm.calc_loop_triangles()
    hco = vco(hm)
    tv = np.array([t.vertices[:] for t in hm.loop_triangles])
    tl = np.array([t.loops[:] for t in hm.loop_triangles])
    find = BVHTree.FromPolygons(hco.tolist(), tv.tolist(), all_triangles=True).find_nearest
    loc = np.zeros((len(P), 3))
    tri = np.zeros(len(P), np.int64)
    dist = np.zeros(len(P))
    for s in range(0, len(P), 200000):
        hits = [find(p) for p in P[s:s + 200000].tolist()]
        loc[s:s + len(hits)] = [h[0][:] for h in hits]
        tri[s:s + len(hits)] = [h[2] for h in hits]
        dist[s:s + len(hits)] = [h[3] for h in hits]
    log("texels %d; to the high surface: median %.4f m, 99%% %.4f, max %.4f" % (
        len(P), np.median(dist), np.percentile(dist, 99), dist.max()))
    w = barycentric(loc, hco[tv[tri, 0]], hco[tv[tri, 1]], hco[tv[tri, 2]])
    huv = loop_uvs(hm)
    uv = sum(w[:, [i]] * huv[tl[tri, i]] for i in range(3))
    where = np.zeros((size, size, 3))
    where[cov] = P
    return cov, uv, where


def blur(img, sigma):
    r = int(3 * sigma)
    k = np.exp(-0.5 * (np.arange(-r, r + 1) / sigma) ** 2)
    k /= k.sum()
    out = img
    for axis in (0, 1):
        pad = [(0, 0)] * img.ndim
        pad[axis] = (r, r)
        p = np.pad(out, pad, mode="edge")
        acc = np.zeros_like(out)
        for i, wk in enumerate(k):
            sl = [slice(None)] * img.ndim
            sl[axis] = slice(i, i + out.shape[axis])
            acc += wk * p[tuple(sl)]
        out = acc
    return out


def grow(img, cov, rounds=10):
    """The islands' edge texels pushed out over the gutters (no dark rims when Unity mips the maps)."""
    m = cov.astype(np.float32)
    out = img.copy()
    for _ in range(rounds):
        den = blur(m, 2.0)
        num = blur(out * (m[..., None] if out.ndim == 3 else m), 2.0)
        fill = num / np.maximum(den[..., None] if out.ndim == 3 else den, 1e-6)
        new = (den > 0.01) & (m < 0.5)
        out[new] = fill[new]
        m[new] = 1.0
    return out


def bake_normal(low, high, normal_img, size, cage=0.03, ray=0.08):
    """The tangent-space normal of high (its own normal map in it) onto low's active uv (Cycles, selected to active)."""
    hm = bpy.data.materials.new("hi normal")
    hm.use_nodes = True
    nt = hm.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tn = nt.nodes.new("ShaderNodeTexImage")
    tn.image = normal_img
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(tn.outputs[0], nm.inputs["Color"])
    nt.links.new(nm.outputs[0], bsdf.inputs["Normal"])
    high.data.materials.clear()
    high.data.materials.append(hm)
    high.hide_render = False
    high.hide_set(False)
    sc = bpy.context.scene
    bk = sc.render.bake
    bk.use_selected_to_active = True
    bk.cage_extrusion = cage
    bk.max_ray_distance = ray
    bk.margin = 16
    try:
        bk.margin_type = "EXTEND"
    except (TypeError, AttributeError):
        pass
    tgt = bpy.data.materials.new("bake target")
    tgt.use_nodes = True
    img = bpy.data.images.new("normal bake", size, size, alpha=False, float_buffer=True)
    img.colorspace_settings.name = "Non-Color"
    node = tgt.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = img
    tgt.node_tree.nodes.active = node
    keep = list(low.data.materials)
    low.data.materials.clear()
    low.data.materials.append(tgt)
    activate(low, high)
    bpy.ops.object.bake(type="NORMAL", normal_space="TANGENT", use_selected_to_active=True)
    a = np.empty(size * size * 4, np.float32)
    img.pixels.foreach_get(a)
    low.data.materials.clear()
    for m in keep:
        low.data.materials.append(m)
    bk.use_selected_to_active = False
    high.hide_render = True
    return a.reshape(size, size, 4)


def wire_material(ob, name, albedo, normal, rough):
    """A Principled material from the three saved maps (for the pictures and the .blend)."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    for path, socket, cs in ((albedo, "Base Color", "sRGB"), (rough, "Roughness", "Non-Color")):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(path, check_existing=True)
        t.image.colorspace_settings.name = cs
        nt.links.new(t.outputs[0], bsdf.inputs[socket])
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = bpy.data.images.load(normal, check_existing=True)
    t.image.colorspace_settings.name = "Non-Color"
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(t.outputs[0], nm.inputs["Color"])
    nt.links.new(nm.outputs[0], bsdf.inputs["Normal"])
    try:
        bsdf.inputs["Metallic"].default_value = 0.0
    except KeyError:
        pass
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    return mat
