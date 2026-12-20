"""Z3 (ct-upper: the bell loft, the top, the noon chime hammers, the north dial, the bridge) - what this zone's model
scripts share (R1098, 2026-12-14). ct-upper's own file; ct_kit.py is read only.

    import ct_z3_common as z3      (from a script in this folder, under blender -b --factory-startup --python ...)

  - The builder's numbers (RoyalClockTowerBuilder*.cs, RoyalClockTowerTimes) in Blender's frame: x east, y north,
    z up (ct_kit.at: Blender (x, y, z) = Unity (x, z, y)); the yard floor at 0, the exit (0, 74, 8).
  - block / courses / voussoirs / tube / ball / lathe_into / rivets / merge: shapes (the kitchen's rk_k3_common tools,
    ported onto ct_kit).
  - uvs(obj) metre UVs (courses level), cyl_uvs for turned parts.
  - fresh(), collection("Z3 ..."), obj(), render(), save(), compare / compare3, crop().
Every collection is named "Z3 ..." and every object sits in the builder's coordinates, so the three zones assemble
into one scene without moving anything (the main chat, 12-14).
"""
import math, os, random, sys
import bpy, bmesh
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k   # noqa: E402

STILLS = os.path.join(HERE, "stills", "z3")
REF = os.path.join(STILLS, "ref")
FINAL = os.path.join(STILLS, "final")
for _d in (STILLS, REF, FINAL):
    os.makedirs(_d, exist_ok=True)

# ------------------------------------------------------------------ the builder's numbers (read, never changed)
SandY, MachineY, DeckY, LoftY, BeamY, NetY, TopY, BridgeY = -1.5, 7.5, 10.0, 13.5, 18.5, 19.0, 22.0, 8.0
ExitZ, Rail, Wall, WallTop = 74.0, 1.2, .5, 23.2
X0, X1, Z0, Z1 = -16.0, 16.0, 18.0, 54.0
# the bell loft
BeamW, BeamDeep, FrameX0, FrameX1, FrameZ0, FrameZ1, TieX1 = 1.2, 1.0, -14.6, -2.4, 21.4, 40.6, 7.4
BellX, BellZ, BellD, BellMouth, BellHead = -8.5, 31.0, 5.0, 15.6, 20.6
BracketX0, BracketX1, BracketZ1 = 4.6, 7.4, 21.6
LouvreX0, LouvreX1, SillZ0, LouvreZ1, TopGapZ1 = 4.0, 8.0, 16.5, 18.2, 19.0
BEAMS = [(FrameX0, FrameX0 + BeamW, 34.2, FrameZ1), (FrameX0, FrameX0 + BeamW, 28.2, 33.0),
         (FrameX0, FrameX0 + BeamW, FrameZ0, 27.0), (FrameX0 + BeamW, -9.1, FrameZ0, FrameZ0 + BeamW),
         (-7.9, FrameX1, FrameZ0, FrameZ0 + BeamW), (FrameX1, 1.4, FrameZ0, FrameZ0 + BeamW),
         (2.6, TieX1, FrameZ0, FrameZ0 + BeamW)]           # x0, x1, y0 (Unity z0), y1
BEAM_NAMES = ["west beam (north piece)", "west beam (middle piece)", "west beam (south piece)", "south beam (west piece)",
              "south beam (east piece)", "tie beam (west piece)", "tie beam (east piece)"]
# the top
WalkZ1, NorthWalkZ0, WellHalf, RoofTop = 23.5, 51.5, 2.0, 31.0
# RoyalClockTowerTimes
Tick, Step = 2.5, .4
Rows, LeverL, RowBeam, LeverW, LeverThick, LeverDrop = 5, 4.0, 2.0, .7, .4, 25.0
LeverX = (-1.0, 1.0)
StrikeEvery, NotchLift = 3, 12.0
LouvreAngle = 60.0
Ledges, DialY, DialR, NumR, HandL = 6, 14.0, 8.0, 6.8, 7.6


def row_start(row):
    return WalkZ1 + row * (LeverL + RowBeam)          # 23.5, 29.5, ...


def numeral(kk):
    """Numeral kk's place on the dial (x, height): XII = 0, clockwise as seen from the bridge (down the west half)."""
    a = math.radians(30.0 * kk)
    return (-NumR * math.sin(a), DialY + NumR * math.cos(a))


# the dial and the bridge
DialZ0 = Z1 + Wall                                    # 54.5: the north wall's outer face
DialFace, LedgeHalf, LedgeThick, NoonHalf = .3, 1.0, .6, 1.0
LedgeZ1 = DialZ0 + 2.0                                # 56.5
PorchX0, PorchX1, PorchZ1, PorchEave, PorchRidge = -4.4, -2.4, 58.0, 10.0, 11.8
GateZ1, GateTop, GateRidge, BridgeX0, BridgeX1 = 61.0, 16.5, 21.0, -4.4, 4.0


# ------------------------------------------------------------------ scene

def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = "METRIC"
    return sc


def collection(name, parent=None):
    """A collection 'Z3 ...' (the prefix added if missing)."""
    if not name.startswith("Z3"):
        name = "Z3 " + name
    c = bpy.data.collections.get(name) or bpy.data.collections.new(name)
    par = parent or bpy.context.scene.collection
    if c.name not in par.children:
        par.children.link(c)
    return c


def obj(name, bm, col, slots, smooth=True):
    """bmesh -> object in col with the given slots (material index = position in slots)."""
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    col.objects.link(ob)
    for s in slots:
        me.materials.append(k.slot(s))
    if smooth:
        try:
            ob.data.shade_smooth()
        except AttributeError:
            for p in me.polygons:
                p.smooth = True
        w = ob.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
        w.keep_sharp = True
    return ob


def instance(src, name, col, matrix):
    """A copy sharing src's mesh (repeated parts: one mesh, many objects)."""
    o = bpy.data.objects.new(name, src.data)
    for m in src.modifiers:
        if m.type == "WEIGHTED_NORMAL":
            w = o.modifiers.new(m.name, "WEIGHTED_NORMAL")
            w.keep_sharp = True
    o.matrix_world = matrix
    col.objects.link(o)
    return o


def empty(name, col, loc, parent=None):
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = "PLAIN_AXES"
    e.empty_display_size = .5
    col.objects.link(e)
    e.location = loc
    if parent is not None:
        e.parent = parent
    return e


def parent_keep(child, par):
    mw = child.matrix_world.copy()
    child.parent = par
    child.matrix_parent_inverse = par.matrix_world.inverted()
    child.matrix_world = mw


def save(name):
    path = os.path.join(HERE, name + ".blend")
    bpy.ops.wm.save_as_mainfile(filepath=path, compress=True)
    return path


def render(out, target, yaw_deg, pitch_deg, dist, lens=50, w=1200, h=900, hide=(), samples=32):
    sc, cam = k.still_setup(w, h, lens)
    k.neutral_light(sc)
    k.preview_materials()
    cam.data.clip_end = 3000
    k.aim(cam, Vector(target), yaw_deg, pitch_deg, dist)
    saved = []
    for o in hide:
        saved.append((o, o.hide_render))
        o.hide_render = True
    try:
        sc.eevee.taa_render_samples = samples
    except AttributeError:
        pass
    sc.render.film_transparent = False
    sc.render.filepath = out
    bpy.ops.render.render(write_still=True)
    for o, v in saved:
        o.hide_render = v
    return out


def only(objs, fn):
    """Run fn() with every other mesh hidden from the render."""
    keep = set(objs)
    saved = [(o, o.hide_render) for o in bpy.data.objects if o.type in ("MESH", "CURVE")]
    for o, _ in saved:
        o.hide_render = o not in keep
    try:
        return fn()
    finally:
        for o, v in saved:
            o.hide_render = v


compare = k.compare


def tris_of(objs):
    return k.tris([o for o in objs if o.type == "MESH"])


def ref(name):
    return os.path.join(REF, name + ".png")


def still(name):
    return os.path.join(STILLS, name + ".png")


def args():
    return sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def _load(p, height):
    import numpy as np
    im = bpy.data.images.load(p)
    w, h = im.size
    arr = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(arr)
    bpy.data.images.remove(im)
    arr = arr.reshape(h, w, 4)
    s = height / h
    yi = np.minimum((np.arange(height) / s).astype(int), h - 1)
    xi = np.minimum((np.arange(int(w * s)) / s).astype(int), w - 1)
    return arr[yi][:, xi]


def compare3(a, b, c, out, height=700):
    """Three pictures side by side (sheet cell | concept part | final)."""
    import numpy as np
    ps = [_load(p, height) for p in (a, b, c)]
    W = sum(p.shape[1] for p in ps) + 40
    canvas = np.ones((height, W, 4), np.float32)
    x = 0
    for p in ps:
        canvas[:, x:x + p.shape[1]] = p
        x += p.shape[1] + 20
    o = bpy.data.images.new(os.path.basename(out), W, height)
    o.pixels.foreach_set(np.ascontiguousarray(canvas).ravel())
    o.filepath_raw = out
    o.file_format = "PNG"
    o.save()
    bpy.data.images.remove(o)
    return out


def crop(src, box, out, pad=8):
    """Cut box (x0, y0, x1, y1 in image pixels, top-left origin) out of src into out (PNG)."""
    import numpy as np
    im = bpy.data.images.load(src)
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    a = a.reshape(h, w, 4)[::-1]
    x0, y0, x1, y1 = box
    x0, y0, x1, y1 = max(0, x0 - pad), max(0, y0 - pad), min(w, x1 + pad), min(h, y1 + pad)
    c = np.ascontiguousarray(a[y0:y1, x0:x1][::-1])
    o = bpy.data.images.new(os.path.basename(out), c.shape[1], c.shape[0])
    o.pixels.foreach_set(c.ravel())
    o.filepath_raw = out
    o.file_format = "PNG"
    o.save()
    bpy.data.images.remove(o)
    return out


# ------------------------------------------------------------------ UVs

# CT_Stone's drawn stones (pixels of the 1024 tile, top-left origin; the tile 3 m) - ct_z2_common's table
STONE_SLOT = "CT | stone"
_STONE_PX = [(30, 12, 355, 246), (372, 12, 697, 246), (712, 12, 1016, 246), (166, 268, 508, 503), (522, 268, 835, 503),
             (24, 522, 355, 758), (368, 522, 690, 758), (702, 522, 1016, 758), (154, 778, 480, 1013),
             (494, 778, 828, 1013)]
STONE_RECTS = [(x0 / 1024 * 3.0, (1 - y1 / 1024) * 3.0, x1 / 1024 * 3.0, (1 - y0 / 1024) * 3.0) for x0, y0, x1, y1 in _STONE_PX]


def stone_part_uvs(part, uv, mw, n3, rnd):
    """(12-20, the user: "여기 뭔가 텍스쳐만 붙여 놓은 것 같아") A stone part onto ONE drawn stone of CT_Stone, as the
    Z1 / Z2 stones are - not metre UVs, whose drawn joints and rims fell across the modelled stones. A block (a box up to
    1.3 m) takes the whole drawn stone, its rims on its own edges; a bigger or a shaped part (a slab, a scrolled corbel,
    a roll) only the drawn stone's middle, plain grain without a joint. Side faces keep v up (courses level)."""
    pts = [mw @ v.co for f in part for v in f.verts]
    lo = Vector([min(p[i] for p in pts) for i in range(3)])
    hi = Vector([max(p[i] for p in pts) for i in range(3)])
    ext = hi - lo
    area = sum(f.calc_area() for f in part) or 1.0
    square = sum(f.calc_area() for f in part if max(abs(c) for c in (n3 @ f.normal).normalized()) > .97)
    block = max(ext) <= 1.3 and square / area > .8
    fill = .94 if block else .5
    r = STONE_RECTS[rnd.randrange(len(STONE_RECTS))]
    flip = rnd.random() < .5
    for f in part:
        n = (n3 @ f.normal).normalized()
        ax = max(range(3), key=lambda i: abs(n[i]))
        if ax == 2:
            a, b = (0, 1) if ext[0] >= ext[1] else (1, 0)
        else:
            a, b = 1 - ax, 2
        for l in f.loops:
            p = mw @ l.vert.co
            s = (p[a] - lo[a]) / max(ext[a], 1e-6)
            tt = (p[b] - lo[b]) / max(ext[b], 1e-6)
            if flip:
                s = 1 - s
            s, tt = .5 + (s - .5) * fill, .5 + (tt - .5) * fill
            l[uv].uv = (r[0] + s * (r[2] - r[0]), r[1] + tt * (r[3] - r[1]))


def uvs(ob, salt=0, spread=3.7):
    """Metre UVs: vertical faces u along the face, v up (courses stay level); flat faces x, y. Each connected part gets
    its own offset so repeated blocks do not show the same grain."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    mw = ob.matrix_world
    uv = bm.loops.layers.uv.verify()
    bm.faces.ensure_lookup_table()
    seen = set()
    for f0 in bm.faces:
        if f0.index in seen:
            continue
        stack, part = [f0], []
        seen.add(f0.index)
        while stack:
            f = stack.pop()
            part.append(f)
            for e in f.edges:
                for g in e.link_faces:
                    if g.index not in seen:
                        seen.add(g.index)
                        stack.append(g)
        c = sum((mw @ f.calc_center_median() for f in part), Vector()) / len(part)
        r = random.Random(hash((round(c.x, 1), round(c.y, 1), round(c.z, 1), salt)))
        ou, ov = r.random() * spread, r.random() * spread
        mats = [m_.name if m_ else "" for m_ in me.materials]
        if all(f.material_index < len(mats) and mats[f.material_index] == STONE_SLOT for f in part):
            stone_part_uvs(part, uv, mw, mw.to_3x3(), r)
            continue
        for f in part:
            n = (mw.to_3x3() @ f.normal).normalized()
            if abs(n.z) > .72:
                for l in f.loops:
                    p = mw @ l.vert.co
                    l[uv].uv = (p.x + ou, p.y + ov)
            else:
                t = Vector((-n.y, n.x, 0.0))
                t = t.normalized() if t.length > 1e-6 else Vector((1, 0, 0))
                for l in f.loops:
                    p = mw @ l.vert.co
                    l[uv].uv = (p.dot(t) + ou, p.z + ov)
    bm.to_mesh(me)
    bm.free()
    return ob


def grain_uvs(ob, axis, salt=0):
    """Wood: the grain (u) along `axis` ('x', 'y' or 'z'), v across; each part its own offset."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    mw = ob.matrix_world
    uv = bm.loops.layers.uv.verify()
    ai = "xyz".index(axis)
    r = random.Random(salt)
    for f in bm.faces:
        n = (mw.to_3x3() @ f.normal).normalized()
        others = [i for i in range(3) if i != ai]
        # v: the other axis the face spreads in most (the one its normal is least along)
        o = min(others, key=lambda i: abs(n[i]))
        for l in f.loops:
            p = mw @ l.vert.co
            l[uv].uv = (p[ai] + r.random() * 0 + salt * .37, p[o])
    bm.to_mesh(me)
    bm.free()
    return ob


def metal_uvs(ob, axis="z", centre=None, turns=3.0, tile=.8, v_scale=.35):
    """Turned metal (bells, drums): the library's brass / bronze tiles carry a baked cylinder highlight; spread so the
    circumference holds `turns` tiles (a few broad soft streaks, not many thin stripes), v squeezed along the axis."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    uv = bm.loops.layers.uv.verify()
    mw = ob.matrix_world
    ax = {"x": 0, "y": 1, "z": 2}[axis]
    oth = [i for i in range(3) if i != ax]
    c = centre or mw.translation
    for f in bm.faces:
        pts = [mw @ l.vert.co for l in f.loops]
        angs = [math.atan2(p[oth[1]] - c[oth[1]], p[oth[0]] - c[oth[0]]) for p in pts]
        base = angs[0]
        angs = [base + ((a - base + math.pi) % (2 * math.pi) - math.pi) for a in angs]
        for l, p, a in zip(f.loops, pts, angs):
            l[uv].uv = (a / (2 * math.pi) * turns * tile, p[ax] * v_scale)
    bm.to_mesh(me)
    bm.free()
    return ob


def cyl_uvs(ob, axis="z", centre=None, salt=0):
    """UVs for turned parts: u round the axis (metres of arc), v along it."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    uv = bm.loops.layers.uv.verify()
    mw = ob.matrix_world
    ax = {"x": 0, "y": 1, "z": 2}[axis]
    oth = [i for i in range(3) if i != ax]
    ou = random.Random(salt).random() * 3
    for f in bm.faces:
        pts = [mw @ l.vert.co for l in f.loops]
        c = centre or mw.translation
        angs = [math.atan2(p[oth[1]] - c[oth[1]], p[oth[0]] - c[oth[0]]) for p in pts]
        base = angs[0]
        angs = [base + ((a - base + math.pi) % (2 * math.pi) - math.pi) for a in angs]
        n = (mw.to_3x3() @ f.normal).normalized()
        for l, p, a in zip(f.loops, pts, angs):
            rad = math.hypot(p[oth[0]] - c[oth[0]], p[oth[1]] - c[oth[1]])
            if abs(n[ax]) > .8:
                l[uv].uv = (p[oth[0]] + ou, p[oth[1]])
            else:
                l[uv].uv = (a * max(rad, .3) + ou, p[ax])
    bm.to_mesh(me)
    bm.free()
    return ob


# ------------------------------------------------------------------ shapes

def _bevel_new(bm, new_faces, r, seg):
    if r <= 0:
        return
    es = {e for f in new_faces for e in f.edges}
    mat = new_faces[0].material_index
    res = bmesh.ops.bevel(bm, geom=list(es) + list({v for e in es for v in e.verts}), offset=r, offset_type="OFFSET",
                          segments=seg, profile=.5, affect="EDGES", clamp_overlap=True)
    for f in res["faces"]:
        f.material_index = mat


def block(bm, centre, size, r=.06, seg=2, mat=0, rot=0.0, matrix=None):
    """A rounded box (edges bevelled r, seg segments) centred at centre, size (x, y, z), turned rot about z (or placed by
    `matrix`, applied after the centring)."""
    hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
    r = min(r, hx * .45, hy * .45, hz * .45)
    res = bmesh.ops.create_cube(bm, size=1.0)
    vs = res["verts"]
    m = Matrix.Translation(Vector(centre)) @ Matrix.Rotation(rot, 4, "Z") @ Matrix.Diagonal((size[0], size[1], size[2], 1))
    if matrix is not None:
        m = matrix @ m
    bmesh.ops.transform(bm, matrix=m, verts=vs)
    faces = list({f for v in vs for f in v.link_faces})
    for f in faces:
        f.material_index = mat
    if seg > 0 and r > 0:
        _bevel_new(bm, faces, r, seg)
    return vs


def box(bm, x0, x1, y0, y1, z0, z1, r=.03, seg=1, mat=0):
    """A rounded box by its corners."""
    return block(bm, ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0), r, seg, mat)


def courses(bm, origin, u, n, width, height, row_h, unit=(1.2, 2.2), depth=.6, gap=.05, r=.07, seg=2, mat=0,
            seed=0, proud=.04, start_row=0, backing=True):
    """Ashlar courses on a face: origin = its lower left, u along it, n out of it; blocks `depth` deep behind the face
    (fronts proud up to `proud`), rows of row_h (a number or a list), lengths drawn in unit."""
    rnd = random.Random(seed)
    u, n = Vector(u).normalized(), Vector(n).normalized()
    up = Vector((0, 0, 1))
    rows, z, i = [], 0.0, 0
    while z < height - 1e-6:
        h = row_h[i % len(row_h)] if isinstance(row_h, (list, tuple)) else row_h
        h = min(h, height - z)
        rows.append((z, h))
        z += h
        i += 1
    for ri, (z, h) in enumerate(rows):
        x, first = 0.0, True
        while x < width - 1e-6:
            L = rnd.uniform(*unit)
            if first and (ri + start_row) % 2:
                L *= .5
            first = False
            if width - x - L < unit[0] * .45:
                L = width - x
            L = min(L, width - x)
            pr = rnd.uniform(0, proud)
            c = Vector(origin) + u * (x + L / 2) + up * (z + h / 2) - n * (depth / 2 - pr)
            block(bm, c, (L - gap, depth, h - gap), r, seg, mat, rot=math.atan2(u.y, u.x))
            x += L
    if backing:
        o = Vector(origin) - n * .06
        vs = [bm.verts.new(p) for p in (o, o + u * width, o + u * width + up * height, o + up * height)]
        f = bm.faces.new(vs)
        if f.normal.dot(n) < 0:
            f.normal_flip()
        f.material_index = mat


def voussoirs(bm, centre, axis_u, n_out, r_in, r_out, depth, count, a0=0.0, a1=math.pi, gap=.04, r=.05, seg=1, mat=0,
              squash=1.0, keystone=0.0):
    """An arch ring of wedge stones in the plane of axis_u and up; depth along -n_out from the face."""
    u, n = Vector(axis_u).normalized(), Vector(n_out).normalized()
    up = Vector((0, 0, 1))
    c0 = Vector(centre)
    step = (a1 - a0) / count
    for i in range(count):
        t0, t1 = a0 + i * step + gap / (2 * r_in), a0 + (i + 1) * step - gap / (2 * r_in)
        ro = r_out + (keystone if i == count // 2 and count % 2 else 0.0)
        pts = [c0 + u * (rr * math.cos(tt)) + up * (rr * math.sin(tt) * squash) for rr, tt in ((r_in, t0), (ro, t0), (ro, t1), (r_in, t1))]
        front = [bm.verts.new(p) for p in pts]
        back = [bm.verts.new(p - n * depth) for p in pts]
        fs = [bm.faces.new(front[::-1]), bm.faces.new(back)]
        for j in range(4):
            a, b = j, (j + 1) % 4
            fs.append(bm.faces.new((front[a], front[b], back[b], back[a])))
        for f in fs:
            f.material_index = mat
        bmesh.ops.recalc_face_normals(bm, faces=fs)
        if seg > 0 and r > 0:
            _bevel_new(bm, fs, r, seg)


def tube(bm, a, b, radius, seg=12, mat=0, cap=True, radius2=None):
    """A cylinder (or cone, radius2) from a to b."""
    a, b = Vector(a), Vector(b)
    d = b - a
    q = d.normalized().to_track_quat("Z", "Y")
    res = bmesh.ops.create_cone(bm, cap_ends=cap, cap_tris=False, segments=seg, radius1=radius,
                                radius2=radius if radius2 is None else radius2, depth=d.length)
    m = Matrix.Translation((a + b) / 2) @ q.to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=m, verts=res["verts"])
    for f in {f for v in res["verts"] for f in v.link_faces}:
        f.material_index = mat
        f.smooth = True
    return res["verts"]


def ball(bm, c, radius, seg=16, rings=10, mat=0, scale=(1, 1, 1)):
    res = bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=radius)
    m = Matrix.Translation(Vector(c)) @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1))
    bmesh.ops.transform(bm, matrix=m, verts=res["verts"])
    for f in {f for v in res["verts"] for f in v.link_faces}:
        f.material_index = mat
        f.smooth = True
    return res["verts"]


def merge(bm, part, m=None):
    """Move everything of bmesh `part` (freed) into bm, through matrix m."""
    if m is not None:
        part.transform(m)
    me = bpy.data.meshes.new("_tmp")
    part.to_mesh(me)
    part.free()
    nv = len(bm.verts)
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)
    bm.verts.ensure_lookup_table()
    return bm.verts[nv:]


def axis_frame(origin, axis):
    """A matrix taking local z to `axis` ('x', 'y', 'z' or a vector) at origin."""
    if isinstance(axis, str):
        axis = {"x": (1, 0, 0), "y": (0, 1, 0), "z": (0, 0, 1)}[axis]
    q = Vector(axis).normalized().to_track_quat("Z", "Y")
    return Matrix.Translation(Vector(origin)) @ q.to_matrix().to_4x4()


def lathe_into(bm, profile, centre, segments=32, mat=0, close_top=True, close_bottom=True, axis="z", smooth=True):
    """k.lathe into bm at centre; axis 'z' (up), 'x', 'y' or a vector."""
    src = k.lathe(profile, segments, close_top=close_top, close_bottom=close_bottom, mat=mat, smooth=smooth)
    return merge(bm, src, axis_frame(centre, axis))


def rivets(bm, pts, n_out, radius=.06, mat=0, seg=8):
    """Domed rivet heads at pts, facing n_out."""
    n = Vector(n_out).normalized()
    q = n.to_track_quat("Z", "Y").to_matrix().to_4x4()
    for p in pts:
        res = bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=4, radius=radius)
        bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(p)) @ q @ Matrix.Diagonal((1, 1, .55, 1)), verts=res["verts"])
        for f in {f for v in res["verts"] for f in v.link_faces}:
            f.material_index = mat
            f.smooth = True


def finial(bm, base, scale=1.0, mat=0, seg=20):
    """The sheets' gold finial (A01/A09): a square-ish plinth ring, an onion and a small spike - from base up."""
    s = scale
    prof = [(0, 0), (.34 * s, 0), (.34 * s, .1 * s), (.22 * s, .14 * s), (.17 * s, .22 * s), (.3 * s, .42 * s),
            (.33 * s, .55 * s), (.27 * s, .7 * s), (.12 * s, .82 * s), (.07 * s, .9 * s), (.1 * s, .96 * s),
            (.06 * s, 1.02 * s), (.025 * s, 1.2 * s), (0, 1.24 * s)]
    lathe_into(bm, prof, base, seg, mat)


def knob(bm, base, r=.12, mat=0, seg=16):
    """A gold ball knob on a short neck (rail posts, A02/A09)."""
    prof = [(0, 0), (r * .8, 0), (r * .8, r * .25), (r * .45, r * .45), (r * .5, r * .65)]
    for i in range(1, 9):
        t = math.pi * i / 9
        prof.append((r * math.sin(t), r * .65 + r - r * math.cos(t)))
    prof.append((0, r * .65 + 2 * r))
    lathe_into(bm, prof, base, seg, mat)


def planks(bm, x0, x1, y0, y1, top, thick, along="x", width=(.38, .52), length=(2.4, 4.2), gap=.03, r=.025, mat=0,
           seed=0, lift=.008):
    """A plank floor (A02's wood floor): boards along `along`, staggered ends, rounded edges; tops at `top` (a few mm
    jitter up to `lift`), `thick` deep."""
    rnd = random.Random(seed)
    if along == "x":
        a0, a1, b0, b1 = x0, x1, y0, y1
    else:
        a0, a1, b0, b1 = y0, y1, x0, x1
    b = b0
    while b < b1 - 1e-6:
        w = min(rnd.uniform(*width), b1 - b)
        if b1 - b - w < width[0] * .5:
            w = b1 - b
        a = a0 - rnd.uniform(0, length[0])
        while a < a1 - 1e-6:
            L = rnd.uniform(*length)
            s, e = max(a, a0), min(a + L, a1)
            if e - s > .05:
                t = top - rnd.uniform(0, lift)
                if along == "x":
                    box(bm, s + gap / 2, e - gap / 2, b + gap / 2, b + w - gap / 2, t - thick, t, r, 1, mat)
                else:
                    box(bm, b + gap / 2, b + w - gap / 2, s + gap / 2, e - gap / 2, t - thick, t, r, 1, mat)
            a += L
        b += w


WOOD_SLOTS = ("CT | wood", "CT | walnut", "CT | rope")
METAL_SLOTS = ("CT | brass", "CT | gold", "CT | bronze", "CT | iron")


def auto_uvs(ob, salt=0):
    """Per connected part, by its slot: wood / walnut / rope - the grain (texture u) along the part's long axis;
    brass / gold / bronze / iron - the tile's baked highlight laid lengthwise (texture v along the long axis, u across
    fitted to about one tile); stone and the rest - uvs() (courses level). The long axis: the part's principal axis."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    mw = ob.matrix_world
    n3 = mw.to_3x3()
    uv = bm.loops.layers.uv.verify()
    mats = [m.name if m else "" for m in me.materials]
    bm.faces.ensure_lookup_table()
    seen = set()
    rnd = random.Random(salt)
    for f0 in bm.faces:
        if f0.index in seen:
            continue
        stack, part = [f0], []
        seen.add(f0.index)
        while stack:
            f = stack.pop()
            part.append(f)
            for e in f.edges:
                for g in e.link_faces:
                    if g.index not in seen:
                        seen.add(g.index)
                        stack.append(g)
        verts = list({v for f in part for v in f.verts})
        pts = [mw @ v.co for v in verts]
        c = sum(pts, Vector()) / len(pts)
        # principal axis (power iteration on the covariance)
        cov = Matrix(((0, 0, 0), (0, 0, 0), (0, 0, 0)))
        for p in pts:
            d = p - c
            for i in range(3):
                for j in range(3):
                    cov[i][j] += d[i] * d[j]
        ax = Vector((1, .3, .1))
        for _ in range(20):
            ax = cov @ ax
            if ax.length < 1e-9:
                ax = Vector((1, 0, 0))
                break
            ax.normalize()
        ou, ov = rnd.random() * 3, rnd.random() * 3
        perp = ax.orthogonal().normalized()
        pw = max(max(abs((p - c).dot(perp)) for p in pts) * 2, .05)
        flat = len(part) <= 64 and all(abs((n3 @ f.normal).normalized().dot(ax)) < .05 or
                                       abs(abs((n3 @ f.normal).normalized().dot(ax)) - 1) < .05 for f in part[:1])
        flat = len(part) < 90
        if all(f.material_index < len(mats) and mats[f.material_index] == STONE_SLOT for f in part):
            stone_part_uvs(part, uv, mw, n3, rnd)
            continue
        for f in part:
            name = mats[f.material_index] if f.material_index < len(mats) else ""
            n = (n3 @ f.normal).normalized()
            if name in WOOD_SLOTS or name in METAL_SLOTS:
                a = ax - n * ax.dot(n)
                if a.length < .3:            # an end face: the grain across it
                    a = n.orthogonal()
                a.normalize()
                b = n.cross(a).normalized()
                bs = [(mw @ l.vert.co - c).dot(b) for l in f.loops]
                b0, b1 = min(bs), max(bs)
                ext = max(b1 - b0, 1e-4)
                for l in f.loops:
                    p = mw @ l.vert.co - c
                    if name in WOOD_SLOTS:
                        # a narrow face (a timber's side) inside one of the tile's 0.4 m boards, not across its seams
                        vv = .03 + (p.dot(b) - b0) / ext * .34 if ext < 1.3 else p.dot(b)
                        l[uv].uv = (p.dot(a) + ou, vv + (0 if ext < 1.3 else ov) + (round(ov / .4) * .4 if ext < 1.3 else 0))
                    elif flat:
                        # a flat-sided part: one tile across the face, one soft lengthwise highlight
                        l[uv].uv = ((p.dot(b) - b0) / ext * .8 if ext < 3 else p.dot(b) * .8 / 3, p.dot(a) * .25 + ov)
                    else:
                        # a turned part: one fixed direction across the whole part (no seam per facet)
                        l[uv].uv = (p.dot(perp) / pw * .8 + .4, p.dot(ax) * .25 + ov)
            else:
                if abs(n.z) > .72:
                    for l in f.loops:
                        p = mw @ l.vert.co
                        l[uv].uv = (p.x + ou, p.y + ov)
                else:
                    t = Vector((-n.y, n.x, 0.0))
                    t = t.normalized() if t.length > 1e-6 else Vector((1, 0, 0))
                    for l in f.loops:
                        p = mw @ l.vert.co
                        l[uv].uv = (p.dot(t) + ou, p.z + ov)
    bm.to_mesh(me)
    bm.free()
    return ob


def rod(bm, pts, radius, seg=10, mat=0):
    """A bent rod through pts (tube segments with a ball at every joint)."""
    pts = [Vector(p) for p in pts]
    for a, b in zip(pts, pts[1:]):
        tube(bm, a, b, radius, seg, mat, cap=False)
    for p in pts:
        ball(bm, p, radius, seg, max(4, seg // 2), mat)
