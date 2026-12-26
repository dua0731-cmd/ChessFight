"""Zone 3's own helpers (R1120 step 6, 2026-12-21): the east and north of the royal ice pond - the slide tower, the ice
house, the glaze bridge and its carts, the east bank's way and the north yard. Walls and stone come from ip_walls /
ip_parts (the map's standard, the base zone's files); this file only adds what Z3's timber needs.

    import ip_z3_kit as z      # after sys.path.insert(0, HERE)

- plank_windows(): the painted planks of the baked IP_Wood tile (1.6 m, four planks), as V windows (metres) inside
  their joints, so a modelled board shows one whole painted plank across its width (no painted joint across a board).
- Timber: boards (boxes with their grain along one axis), logs (round bars), gold / iron bolt heads, in one mesh of the
  slots wood, gold, iron; a soft bevel rounds them.
- context(): grey stand-ins for the stills (never exported).

Coordinates: Blender (x, y, z) = builder (x, z, y) (ip_kit).
"""
import itertools, math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ip_kit as k   # noqa: E402
import bpy, bmesh   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

WOOD_TILE = 1.6
_PLANKS = []

SLOTS = ("wood", "gold", "iron")
WOOD, GOLD, IRON = 0, 1, 2


def plank_windows(margin=.03):
    """The tile's planks (v0, v1 in metres, 0..1.6) between its painted joints (the rows darker than the rest)."""
    if _PLANKS:
        return _PLANKS
    import numpy as np
    im = bpy.data.images.load(os.path.join(k.LIB, "IP_Wood_Albedo.png"))
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    lum = a.reshape(h, w, 4)[..., :3].mean(2).mean(1)
    sm = np.convolve(np.r_[lum[-4:], lum, lum[:4]], np.ones(9) / 9, "valid")
    dark = sm < sm.mean() - 1.3 * sm.std()
    joints, run = [], []
    for y in range(h):
        if dark[y]:
            run.append(y)
        elif run:
            joints.append(run[int(np.argmin(sm[run]))])
            run = []
    if run:
        joints.append(run[int(np.argmin(sm[run]))])
    px = WOOD_TILE / h
    js = sorted(joints)
    for j0, j1 in zip(js, js[1:] + [js[0] + h]):
        if (j1 - j0) * px > .2:
            _PLANKS.append((j0 * px + margin, j1 * px - margin))
    if not _PLANKS:
        _PLANKS.append((.05, .35))
    print("IP_Z3_PLANKS", [(round(a_, 3), round(b_, 3)) for a_, b_ in _PLANKS])
    return _PLANKS


def wide_planks(least=.38):
    """The painted planks at least `least` wide (a wide board stretches one across its width; the narrow ones stretch
    their knots too far)."""
    return [w_ for w_ in plank_windows() if w_[1] - w_[0] >= least] or plank_windows()


def frame_xy(p0, p1, z=0.0):
    """Local x along p0 -> p1 (Blender xy), z up, local +y to the run's left."""
    p0, p1 = Vector((p0[0], p0[1], z)), Vector((p1[0], p1[1], z))
    d = (p1 - p0).normalized()
    m = Matrix.Identity(4)
    m.col[0][:3] = d
    m.col[1][:3] = (-d.y, d.x, 0.0)
    m.col[2][:3] = (0.0, 0.0, 1.0)
    m.col[3][:3] = p0
    return m


I4 = Matrix.Identity(4)


class Timber:
    """Boards, logs and bolt heads gathered into one mesh (slots wood, gold, iron)."""

    def __init__(self, seed=0):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.rng = random.Random(seed)

    def box(self, lo, hi, long=2, m=I4, mat=WOOD, win=None, uoff=None, tilt=0.0):
        """A board lo..hi (local corners in frame m), its grain along local axis `long`: the broad face shows one painted
        plank across its width, U along the grain in metres."""
        bm, uv, rng = self.bm, self.uv, self.rng
        lo, hi = Vector(lo), Vector(hi)
        dims = hi - lo
        others = [i for i in range(3) if i != long]
        wide = max(others, key=lambda i: dims[i])
        thin = others[0] if others[1] == wide else others[1]
        v0, v1 = win or rng.choice(plank_windows())
        uo = rng.uniform(0.0, WOOD_TILE) if uoff is None else uoff
        c = (lo + hi) * .5
        r = Matrix.Identity(3)
        if tilt:
            r = (Matrix.Rotation(math.radians(rng.uniform(-tilt, tilt)), 3, "X") @
                 Matrix.Rotation(math.radians(rng.uniform(-tilt, tilt)), 3, "Y"))
        vs = {}
        for idx in itertools.product((0, 1), repeat=3):
            co = Vector([(lo, hi)[idx[i]][i] for i in range(3)])
            vs[idx] = bm.verts.new(m @ (c + r @ (co - c)))
        dv = v1 - v0
        for a in range(3):
            b, cc = [i for i in range(3) if i != a]
            for s in (0, 1):
                ids = []
                for i_, j_ in ((0, 0), (1, 0), (1, 1), (0, 1)):
                    idx = [0, 0, 0]
                    idx[a], idx[b], idx[cc] = s, i_, j_
                    ids.append(tuple(idx))
                f = bm.faces.new([vs[i] for i in ids])
                f.material_index = mat
                for lp, idx in zip(f.loops, ids):
                    co = Vector([(lo, hi)[idx[i]][i] for i in range(3)])
                    if a == long:
                        uu = co[wide] - lo[wide]
                        vv = v0 + (co[thin] - lo[thin]) / max(dims[wide], 1e-6) * dv
                    elif a == thin:
                        uu = co[long] + uo
                        vv = v0 + (co[wide] - lo[wide]) / max(dims[wide], 1e-6) * dv
                    else:
                        uu = co[long] + uo
                        vv = v0 + (co[thin] - lo[thin]) / max(dims[wide], 1e-6) * dv
                    lp[uv].uv = (uu, vv)
        return self

    def log(self, p0, p1, r, seg=10, m=I4, mat=WOOD, win=None, ends=True):
        """A round bar of radius r from p0 to p1 (local, frame m), U along it, V round it into one plank window."""
        bm, uv = self.bm, self.uv
        p0, p1 = Vector(p0), Vector(p1)
        d = (p1 - p0)
        length = d.length
        d.normalize()
        a = d.orthogonal().normalized()
        b = d.cross(a)
        v0, v1 = win or self.rng.choice(plank_windows())
        uo = self.rng.uniform(0.0, WOOD_TILE)
        rings = []
        for t in (0.0, length):
            ring = []
            for i in range(seg):
                ang = 2 * math.pi * i / seg
                ring.append(bm.verts.new(m @ (p0 + d * t + (a * math.cos(ang) + b * math.sin(ang)) * r)))
            rings.append(ring)
        for i in range(seg):
            j = (i + 1) % seg
            f = bm.faces.new((rings[0][i], rings[0][j], rings[1][j], rings[1][i]))
            f.material_index = mat
            f.smooth = True
            for lp, (t, k_) in zip(f.loops, ((0, i), (0, i + 1), (length, i + 1), (length, i))):
                lp[uv].uv = (t + uo, v0 + (v1 - v0) * k_ / seg)
        if ends:
            for ring, rev in ((rings[0], True), (rings[1], False)):
                f = bm.faces.new(list(reversed(ring)) if rev else ring)
                f.material_index = mat
                for lp, i in zip(f.loops, range(seg)):
                    ang = 2 * math.pi * i / seg
                    lp[uv].uv = (.3 + .4 * r * math.cos(ang), (v0 + v1) * .5 + .4 * r * math.sin(ang))
        return self

    def bolt(self, c, n, r=.045, h=.025, m=I4, mat=GOLD, seg=8):
        """A domed bolt head at c (local) facing n."""
        bm, uv = self.bm, self.uv
        c, n = Vector(c), Vector(n).normalized()
        a = n.orthogonal().normalized()
        b = n.cross(a)
        rows = [(1.0, 0.0), (.92, .45), (.65, .82), (.3, .98)]
        rings = []
        for rr, hh in rows:
            rings.append([bm.verts.new(m @ (c + n * (h * hh) + (a * math.cos(2 * math.pi * i / seg) +
                                                               b * math.sin(2 * math.pi * i / seg)) * r * rr))
                          for i in range(seg)])
        top = bm.verts.new(m @ (c + n * h))
        for r0, r1 in zip(rings, rings[1:]):
            for i in range(seg):
                j = (i + 1) % seg
                f = bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
                f.material_index = mat
                f.smooth = True
        for i in range(seg):
            f = bm.faces.new((rings[-1][i], rings[-1][(i + 1) % seg], top))
            f.material_index = mat
            f.smooth = True
        f = bm.faces.new(list(reversed(rings[0])))
        f.material_index = mat
        for f in bm.faces:
            if f.material_index == mat:
                for lp in f.loops:
                    if lp[uv].uv.length == 0:
                        co = lp.vert.co
                        lp[uv].uv = (co.x * 2 + co.y, co.z * 2)
        return self

    def obj(self, name, col, bev=.015, seg=2, angle=40):
        # (12-21, Z1's audit) each closed piece outward by its own volume: recalc alone turned some small ones inside out
        outward(self.bm)
        ob = k.new_object(name, self.bm, col, slots=SLOTS)
        self.bm = None
        if bev:
            k.bevel(ob, bev, seg, angle=angle)
        return ob


def outward(bm):
    """Every closed piece of bm turned so its signed volume is positive; open pieces keep what recalc_face_normals gave
    them. The volume is summed in doubles about the piece's own middle: in single floats at the pond's 60 - 100 m from
    the origin a 3 - 10 cm piece's volume drowns in rounding and comes out with either sign (12-21: ip_parts'
    outward_islands and the audit turned / flagged sound bolts and clips that way). Returns the pieces turned."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.faces.index_update()
    seen, turned = set(), 0
    for f in bm.faces:
        if f.index in seen:
            continue
        stack, isl = [f], []
        seen.add(f.index)
        while stack:
            g = stack.pop()
            isl.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h.index not in seen:
                        seen.add(h.index)
                        stack.append(h)
        if not all(len(e.link_faces) == 2 for g in isl for e in g.edges):
            continue
        pts = [tuple(float(c) for c in v.co) for g in isl for v in g.verts]
        mid = [sum(q[i] for q in pts) / len(pts) for i in range(3)]
        vol = 0.0
        for g in isl:
            vs = [[float(v.co[i]) - mid[i] for i in range(3)] for v in g.verts]
            a = vs[0]
            for i in range(1, len(vs) - 1):
                b, c = vs[i], vs[i + 1]
                vol += (a[0] * (b[1] * c[2] - b[2] * c[1]) + a[1] * (b[2] * c[0] - b[0] * c[2]) +
                        a[2] * (b[0] * c[1] - b[1] * c[0]))
        if vol < 0:
            bmesh.ops.reverse_faces(bm, faces=isl, flip_multires=False)
            turned += 1
    return turned


def collection(name):
    c = bpy.data.collections.get(name) or bpy.data.collections.new(name)
    if c.name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(c)
    return c


def shoot(sc, cam, out_dir, name, eye, target, lens, ref=None):
    """A render from eye to target; with ref = (png, crop box or None) the compare picture beside it."""
    cam.data.lens = lens
    cam.location = Vector(eye)
    cam.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
    render = os.path.join(out_dir, "render_%s.png" % name)
    sc.render.filepath = render
    bpy.ops.render.render(write_still=True)
    if ref is not None:
        png, box = ref
        if box is not None:
            png = k.crop(png, box, os.path.join(out_dir, "ref", "ref_%s.png" % name))
        k.compare(png, render, os.path.join(out_dir, "compare_%s.png" % name))
    print("IP_Z3_STILL", name)
    return render
