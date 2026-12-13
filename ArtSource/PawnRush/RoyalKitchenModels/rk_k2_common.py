"""Royal kitchen K2 (rk-mid, R1097, 2026-12-13): what the K2 part scripts share - a mesh builder over rk_kit's slots,
masonry laid on the baked tiles' own joints, the builder's K2 numbers, stills and compares.

    import rk_k2_common as K

Only rk-mid changes this file. rk_kit (slots, shapes, metre UVs, still_setup / aim / compare) is the main chat's and
is used unchanged.

Frames: Blender (x, y, z) = the builder's kitchen frame (Unity x, z, y): x east, y north, z up, the kitchen floor at 0.

Masonry (masonry()): the stone, flagstone, soot and brick tiles (rk_textures.py, confirmed by the user 12-13) already draw
their units and joints. A modelled block sits exactly on a drawn unit: cells() reads the units off the tile's albedo (the
joints are the dark lines - light mortar for brick), and masonry() raises one chamfered block per unit over a backing
face, its UVs the face's own metres, so the drawn joint falls in the modelled one.
"""
import math, os, random, sys
import bpy, bmesh
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_kit as k   # noqa: E402
import rk_k2_food as food   # noqa: E402  (the food's own slots, painted like the sheets)
food.register()

STILLS = os.path.join(HERE, "stills", "k2")
REF = os.path.join(STILLS, "ref")
FINAL = os.path.join(STILLS, "final")
BLENDER_PY = True

# ------------------------------------------------------------------ the builder's numbers (RoyalKitchenBuilder*.cs, RoyalKitchenTimes)
GalleryY, TableY, HobY, MantleY, ServeY, PitY = 10.0, 4.4, 7.4, 11.8, 16.2, -4.0
Rail, Wall, WallTop = 1.2, .5, 24.0
RoomX0, RoomX1, RoomZ1 = -38.0, 52.0, 112.0
GalleryX1, GalleryZ1 = 8.0, 8.0
LaneX0, LaneX1, ScreenX1, DresserZ0, LaneZ0, LaneZ1 = -34.0, -28.0, -27.0, 8.0, 20.0, 61.0
TableX0, TableX1, TableZ0, TableZ1 = -34.0, 28.0, 61.0, 69.0
ShelfX0, ShelfX1, ShelfZ1, ShelfH, BowlZ0, BowlX1, BowlH = -27.0, 20.0, 61.8, 3.0, 64.4, 19.0, 1.5
LaneZ = (ShelfZ1 + BowlZ0) * .5
PipeX0, PipeX1, PipeZ0 = -33.8, -32.8, 60.6
PitX0, PitX1, HobZ0, HobZ1, HobX1, StripX1, Guard, RailX1 = 28.0, 34.0, 56.0, 96.0, 50.0, 38.0, 1.0, 34.3
StepH, StepD, WoodZ0, PotStepD = .55, 1.2, 90.0, 1.25
WoodSteps, PotSteps = 8, 8
MantleZ0, MantleZ1, LandingX0, LandingX1 = 100.0, 104.0, 30.0, 38.0
LandingZ0 = WoodZ0 + WoodSteps * StepD
WestX0, WestX1, BreastX0, BreastX1 = -12.0, -8.0, -22.0, 38.0
ServeX0, ServeX1, ServeZ0 = -38.0, -22.0, 96.0
TierY = (10.0, 6.7, 3.4, 0.0)
# RoyalKitchenTimes
ChopX0 = (-20.0, -8.0, 4.0, 16.0)
ChopBlade, BladeH = 2.4, 1.2
BoardZ = (63.0, 67.0)
BoardX, BoardW, BoardDepth, BoardThick = 23.5, 4.0, 3.0, .3
Pots = ((44.0, 60.0), (44.0, 72.0))
PotR, PotRim = 3.8, 12.0
PanZ = (77.0, 82.5, 88.0)
PanX, PanD, PanRim = 36.0, 3.4, .6
DrumX = -31.0

# ------------------------------------------------------------------ the scene


def reset():
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    for m in list(bpy.data.meshes):
        bpy.data.meshes.remove(m)


def coll(name, parent=None):
    c = bpy.data.collections.get(name) or bpy.data.collections.new(name)
    if c.name not in (parent or bpy.context.scene.collection).children:
        (parent or bpy.context.scene.collection).children.link(c)
    return c


def save(path):
    food.apply()
    bpy.ops.wm.save_as_mainfile(filepath=path, compress=True)


def preview():
    """Stills' materials: rk_kit's library tiles, then the food's own pictures."""
    k.preview_materials()
    food.apply()


# ------------------------------------------------------------------ the mesh builder

class Mesh:
    """One model: faces in rk_kit slots. `bm` gets metre UVs (rk_kit.surface_uvs: one random offset per connected
    piece); `bmc` keeps the UVs given to it (masonry, labels). obj() makes the object (both joined)."""

    def __init__(self):
        self.bm = bmesh.new()
        self.bmc = bmesh.new()
        self.uvc = self.bmc.loops.layers.uv.new("UVMap")
        self.slots = []

    def idx(self, slot):
        s = k.slot_key(slot)
        if s not in self.slots:
            self.slots.append(s)
        return self.slots.index(s)

    # -- primitives (all return the new faces)
    def box(self, size, at, slot, bevel=.02, segs=2, rot=None, bm=None, taper=None):
        """A box `size` (x, y, z) centred on `at`, edges rounded `bevel` (0: sharp). rot: a Matrix (3x3 or 4x4) or
        euler tuple (radians). taper: (sx, sy) scale of the top face."""
        bm = bm or self.bm
        sx, sy, sz = (s * .5 for s in size)
        m = self._mat(at, rot)
        tx, ty = taper or (1.0, 1.0)
        pts = [(-sx, -sy, -sz), (sx, -sy, -sz), (sx, sy, -sz), (-sx, sy, -sz),
               (-sx * tx, -sy * ty, sz), (sx * tx, -sy * ty, sz), (sx * tx, sy * ty, sz), (-sx * tx, sy * ty, sz)]
        vs = [bm.verts.new(m @ Vector(p)) for p in pts]
        mi = self.idx(slot)
        fs = []
        for q in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
            f = bm.faces.new([vs[i] for i in q])
            f.material_index = mi
            fs.append(f)
        if bevel > 0:
            es = list({e for f in fs for e in f.edges})
            w = min(bevel, min(size) * .45)
            r = bmesh.ops.bevel(bm, geom=es + vs, offset=w, segments=segs, profile=.5, affect="EDGES",
                                clamp_overlap=True)
            # bevel rebuilds the box's faces: every face of the box now touches a new vertex
            fs = list({f for v in r.get("verts", []) for f in v.link_faces} | set(r.get("faces", [])))
        for f in fs:
            if f.is_valid:
                f.material_index = mi
        return [f for f in fs if f.is_valid]

    def cyl(self, r, h, at, slot, axis="z", segs=16, caps=True, bevel=0.0, r2=None, rot=None, bm=None, smooth=True):
        """A cylinder radius r (top radius r2) and length h along `axis`, centred on `at`. bevel rounds its rims."""
        r2 = r if r2 is None else r2
        if bevel > 0:
            b = min(bevel, r * .45, h * .45)
            prof = [(0, -h / 2), (r - b, -h / 2), (r - b * .3, -h / 2 + b * .3), (r, -h / 2 + b),
                    (r2, h / 2 - b), (r2 - b * .3, h / 2 - b * .3), (r2 - b, h / 2), (0, h / 2)]
            if not caps:
                prof = prof[1:-1]
        else:
            prof = [(0, -h / 2), (r, -h / 2), (r2, h / 2), (0, h / 2)] if caps else [(r, -h / 2), (r2, h / 2)]
        return self.lathe(prof, at, slot, axis=axis, segs=segs, rot=rot, bm=bm, smooth=smooth)

    def lathe(self, profile, at, slot, axis="z", segs=24, rot=None, bm=None, smooth=True, close_top=False,
              close_bottom=False, angle=360.0, start=0.0):
        """rk_kit.lathe (profile [(radius, height)] bottom up) turned to `axis` ('x', 'y', 'z' or a Vector) at `at`."""
        bm = bm or self.bm
        mat = [self.idx(x) for x in slot] if isinstance(slot, (list, tuple)) else self.idx(slot)
        t = k.lathe(profile, segments=segs, close_top=close_top, close_bottom=close_bottom, mat=mat,
                    smooth=smooth, angle=angle, start=start)
        return self.merge(t, self._mat(at, rot if rot is not None else _axis_rot(axis)), bm)

    def lathe_uv(self, profile, at, slot, axis="z", segs=24, rot=None, uv="side", start=0.0, angle=360.0, radial=None):
        """A lathe with its own UVs (in bmc): profile [(radius, height)] bottom up, a radius 0 a pole. Per segment (or
        one for all) a slot and a UV mode - "side": u round it (0 .. 1), v its length along the profile (0 .. 1);
        "cap": laid flat, the widest radius filling 0 .. 1 (a cut face's picture). radial(theta, h) -> a factor on the
        radius (cloves, lumps). rot may be a 4x4 Matrix (then `at` adds to it); angle < 360 an open arc."""
        m4 = self._mat(at, rot if rot is not None else _axis_rot(axis))
        bm, L = self.bmc, self.uvc
        n = len(profile)
        slots = list(slot) if isinstance(slot, (list, tuple)) else [slot] * (n - 1)
        modes = list(uv) if isinstance(uv, (list, tuple)) else [uv] * (n - 1)
        acc = [0.0]
        for p0, p1 in zip(profile, profile[1:]):
            acc.append(acc[-1] + math.hypot(p1[0] - p0[0], p1[1] - p0[1]))
        tot = acc[-1] or 1.0
        R = max(p[0] for p in profile) or 1.0
        full = angle >= 359.99
        cols = segs if full else segs + 1
        st, sw = math.radians(start), math.radians(angle)

        def th(c):
            return st + sw * c / segs
        rings = []
        for (r, h) in profile:
            if r < 1e-7:
                v = bm.verts.new(m4 @ Vector((0.0, 0.0, h)))
                rings.append([v] * cols)
            else:
                ring = []
                for c in range(cols):
                    t = th(c)
                    rr = r * (radial(t, h) if radial else 1.0)
                    ring.append(bm.verts.new(m4 @ Vector((rr * math.cos(t), rr * math.sin(t), h))))
                rings.append(ring)
        for i in range(n - 1):
            mi = self.idx(slots[i])
            for c in range(segs):
                c1 = (c + 1) % cols if full else c + 1
                corners = [(i, c, c), (i, c1, c + 1), (i + 1, c1, c + 1), (i + 1, c, c)]
                vs, keep = [], []
                for (ri, ci, ui) in corners:
                    v = rings[ri][ci]
                    if v in vs:
                        continue
                    vs.append(v)
                    keep.append((ri, ci, ui))
                if len(vs) < 3:
                    continue
                f = bm.faces.new(vs)
                f.material_index = mi
                f.smooth = True
                for lo, (ri, ci, ui) in zip(f.loops, keep):
                    r_, h_ = profile[ri]
                    if modes[i] == "cap":
                        t = th(ui)
                        lo[L].uv = (.5 + r_ * math.cos(t) / (2 * R), .5 + r_ * math.sin(t) / (2 * R))
                    else:
                        u = ui / segs if r_ > 1e-7 else (c + .5) / segs
                        lo[L].uv = (u, acc[ri] / tot)

    def prism(self, outline, z0, z1, slot, at=(0, 0, 0), rot=None, bm=None, cap=True):
        bm = bm or self.bm
        t = k.prism(outline, z0, z1, mat=self.idx(slot), cap=cap)
        return self.merge(t, self._mat(at, rot), bm)

    def tube(self, pts, r, slot, segs=10, closed=False, bm=None, caps=True):
        """A round bar through the points (Vectors / tuples), radius r (a float or one per point)."""
        bm = bm or self.bm
        pts = [Vector(p) for p in pts]
        rs = r if isinstance(r, (list, tuple)) else [r] * len(pts)
        mi = self.idx(slot)
        rings = []
        n = len(pts)
        prev_side = None
        for i, p in enumerate(pts):
            a = pts[i - 1] if (closed or i > 0) else p
            b = pts[(i + 1) % n] if (closed or i < n - 1) else p
            d = (b - a).normalized() if (b - a).length > 1e-9 else Vector((0, 0, 1))
            side = prev_side if prev_side is not None else (d.cross(Vector((0, 0, 1))) if abs(d.z) < .95 else d.cross(Vector((1, 0, 0))))
            side = (side - d * side.dot(d)).normalized()
            prev_side = side
            up = d.cross(side).normalized()
            rings.append([bm.verts.new(p + (side * math.cos(t) + up * math.sin(t)) * rs[i])
                          for t in (2 * math.pi * j / segs for j in range(segs))])
        fs = []
        for i in range(n if closed else n - 1):
            r0, r1 = rings[i], rings[(i + 1) % n]
            for j in range(segs):
                f = bm.faces.new((r0[j], r0[(j + 1) % segs], r1[(j + 1) % segs], r1[j]))
                f.material_index = mi
                f.smooth = True
                fs.append(f)
        if caps and not closed:
            for ring, rev in ((rings[0], True), (rings[-1], False)):
                f = bm.faces.new(list(reversed(ring)) if rev else ring)
                f.material_index = mi
                fs.append(f)
        return fs

    def block(self, size, at, slot, lib, bevel=.06, segs=2, rot=None, rnd=None, scale=1.0, taper=None):
        """A chunky block (a rounded box, the sheets' pillow stones) whose every face shows one drawn unit of `lib`'s
        tile and no joint: box-projected UVs, each projection centred in a unit picked at random among those it fits
        (shrunk into the biggest when none fits). In bmc."""
        bm = self.bmc
        fs = self.box(size, at, slot, bevel, segs, rot, bm=bm, taper=taper)
        m = self._mat(at, rot)
        mi = m.inverted()
        r3 = mi.to_3x3()
        T = tile(lib)
        units, jw = cells(lib)
        g = jw * T * 1.5
        rnd = rnd or random
        ext = {0: (size[1] / scale, size[2] / scale), 1: (size[0] / scale, size[2] / scale), 2: (size[0] / scale, size[1] / scale)}
        choice = {}
        for f in fs:
            f.normal_update()
            n = r3 @ f.normal
            a = max(range(3), key=lambda i: abs(n[i]))
            if a not in choice:
                eu, ev = ext[a]
                fit = [c for c in units if (c[2] - c[0]) * T - g >= eu and (c[3] - c[1]) * T - g >= ev]
                if fit:
                    c, s = rnd.choice(fit), 1.0
                else:
                    def sc(c):
                        return min(((c[2] - c[0]) * T - g) / eu, ((c[3] - c[1]) * T - g) / ev)
                    c = max(units, key=sc)
                    s = max(.2, sc(c))
                ru = max(0.0, ((c[2] - c[0]) * T - g - eu * s) * .5)
                rv = max(0.0, ((c[3] - c[1]) * T - g - ev * s) * .5)
                choice[a] = ((c[0] + c[2]) * .5 * T + rnd.uniform(-ru, ru), (c[1] + c[3]) * .5 * T + rnd.uniform(-rv, rv), s)
            cu, cv, s = choice[a]
            for lo in f.loops:
                p = mi @ lo.vert.co
                pu, pv = {0: (p.y, p.z), 1: (p.x, p.z), 2: (p.x, p.y)}[a]
                lo[self.uvc].uv = (cu + pu / scale * s, cv + pv / scale * s)
        return fs

    def planks(self, origin, U, V, W, H, thick, slot="oak", width=.5, gap=.03, bevel=.025, jitter=.01, rnd=None,
               along="V", out=None):
        """Boards side by side filling a W x H rectangle (U, V unit vectors; boards run along `along`), `thick` out of
        the face along out (default U x V). Widths `width` +- 15 %."""
        rnd = rnd or random
        U, V = Vector(U).normalized(), Vector(V).normalized()
        N = Vector(out).normalized() if out is not None else U.cross(V).normalized()
        O = Vector(origin)
        across, length, A, L = (W, H, U, V) if along == "V" else (H, W, V, U)
        n = max(1, round(across / width))
        ws = [rnd.uniform(.85, 1.15) for _ in range(n)]
        sw = sum(ws)
        ws = [w * across / sw for w in ws]
        rot = Matrix((A, L, N)).transposed()
        x = 0.0
        out_faces = []
        for w in ws:
            c = O + A * (x + w * .5) + L * (length * .5) + N * (thick * .5 + rnd.uniform(-jitter, jitter))
            out_faces += self.box((w - gap, length - .01, thick), c, slot, bevel, 1, rot=rot)
            x += w
        return out_faces

    def rivet(self, at, normal, r=.06, slot="iron", segs=8, bm=None):
        """A domed rivet head on a face (normal out of it)."""
        n = Vector(normal).normalized()
        prof = [(r, 0.0), (r * .92, r * .35), (r * .6, r * .62), (0.0, r * .72)]
        return self.lathe(prof, at, slot, axis=n, segs=segs, bm=bm)

    def ring(self, at, normal, R, r, slot="iron", segs=16, rsegs=6, up=None):
        """A torus (a ring pull, a pot's handle) round `normal` through `at`."""
        bm = bmesh.new()
        n = Vector(normal).normalized()
        mi = self.idx(slot)
        rings = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            c, s = math.cos(a), math.sin(a)
            rings.append([bm.verts.new(((R + r * math.cos(b)) * c, (R + r * math.cos(b)) * s, r * math.sin(b)))
                          for b in (2 * math.pi * j / rsegs for j in range(rsegs))])
        for i in range(segs):
            r0, r1 = rings[i], rings[(i + 1) % segs]
            for j in range(rsegs):
                f = bm.faces.new((r0[j], r1[j], r1[(j + 1) % rsegs], r0[(j + 1) % rsegs]))
                f.material_index = mi
                f.smooth = True
        q = n.to_track_quat("Z", "Y") if up is None else Matrix((Vector(up).cross(n).normalized(), Vector(up).normalized(), n)).transposed().to_quaternion()
        return self.merge(bm, Matrix.Translation(Vector(at)) @ q.to_matrix().to_4x4())

    def merge(self, other, matrix=None, bm=None):
        bm = bm or self.bm
        me = bpy.data.meshes.new("_k2tmp")
        other.to_mesh(me)
        other.free()
        if matrix is not None:
            me.transform(matrix)
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
        # (no faces returned: bmesh reuses freed slots, so "the faces after n0" is not "the new faces" - place a merged
        # shape with its matrix instead)
        return None

    @staticmethod
    def _mat(at, rot):
        m = Matrix.Translation(Vector(at))
        if rot is None:
            return m
        if isinstance(rot, Matrix):
            return m @ (rot.to_4x4() if len(rot) == 3 else rot)
        from mathutils import Euler
        return m @ Euler(rot).to_matrix().to_4x4()

    def transform(self, matrix, faces=None, bm=None):
        bm = bm or self.bm
        vs = {v for f in faces for v in f.verts} if faces else bm.verts
        for v in vs:
            v.co = matrix @ v.co

    def obj(self, name, col, smooth=True, weighted=True, origin=None, salt=0):
        """The object: metre UVs on bm's faces, bmc's own UVs kept; `origin` its pivot (world), default (0, 0, 0)."""
        objs = []
        for bm, custom in ((self.bm, False), (self.bmc, True)):
            if not len(bm.faces):
                bm.free()
                continue
            me = bpy.data.meshes.new(name + (" c" if custom else ""))
            bm.normal_update()
            bm.to_mesh(me)
            bm.free()
            ob = bpy.data.objects.new(me.name, me)
            col.objects.link(ob)
            for s in self.slots:
                me.materials.append(k.slot(s))
            if smooth:
                me.shade_smooth()
            if not custom:
                k.surface_uvs(ob, salt)
            objs.append(ob)
        if not objs:
            return None
        if len(objs) > 1:
            for o in objs:
                o.select_set(False)
            ob = k.join(objs, name)
        else:
            ob = objs[0]
            ob.name = name
        ob.data.name = name
        _compact(ob)
        if origin is not None:
            o = Vector(origin)
            ob.data.transform(Matrix.Translation(-o))
            ob.location = o
        if weighted:
            w = ob.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
            w.keep_sharp = True
            w.mode = "FACE_AREA"
        return ob


def _axis_rot(axis):
    if axis == "z" or axis is None:
        return None
    if axis == "x":
        return Matrix.Rotation(math.pi / 2, 4, "Y")
    if axis == "y":
        return Matrix.Rotation(-math.pi / 2, 4, "X")
    v = Vector(axis).normalized()
    return v.to_track_quat("Z", "Y").to_matrix().to_4x4()


def _compact(ob):
    """Drop material slots no face uses."""
    me = ob.data
    used = sorted({p.material_index for p in me.polygons})
    if len(used) == len(me.materials):
        return
    remap = {o: i for i, o in enumerate(used)}
    mats = [me.materials[i] for i in used]
    for p in me.polygons:
        p.material_index = remap[p.material_index]
    me.materials.clear()
    for m in mats:
        me.materials.append(m)


# ------------------------------------------------------------------ masonry on the tiles' own joints

_cells = {}


def tile(lib):
    import json
    info = json.load(open(os.path.join(k.LIB, "rk_textures.json"), encoding="utf-8"))
    return info[lib]["tile"]


def cells(lib):
    """The units drawn in a library tile ("RK_Stone"): [(u0, v0, u1, v1)] in tile units (v up, as UVs; u1 may pass 1 -
    a unit across the tile's seam) and the joint's width (tile units)."""
    if lib in _cells:
        return _cells[lib]
    import numpy as np
    path = os.path.join(k.LIB, lib + "_Albedo.png")
    im = bpy.data.images.load(path)
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    a = a.reshape(h, w, 4)[:, :, :3]
    if lib == "RK_Brick":
        mx, mn = a.max(axis=2), a.min(axis=2)
        sat = (mx - mn) / np.maximum(mx, 1e-4)
        joint = (sat < .3) & (mx > .25)
    else:
        lum = a @ np.array([.3, .59, .11], np.float32)
        joint = lum < np.percentile(lum, 9)

    def bands(frac, thr):
        on = frac > thr
        if on.all() or not on.any():
            return []
        n = len(on)
        start = int(np.argmin(on))   # an off index
        out, i = [], 0
        while i < n:
            j = (start + i) % n
            if on[j]:
                s = i
                while i < n and on[(start + i) % n]:
                    i += 1
                c = (start + (s + i - 1) * .5) % n
                out.append((c / n, (i - s) / n))
            else:
                i += 1
        return sorted(out)

    rows = bands(joint.mean(axis=1), .55)
    out, widths = [], [b[1] for b in rows]
    for ri in range(len(rows)):
        v0 = rows[ri][0]
        v1 = rows[(ri + 1) % len(rows)][0] + (1.0 if ri + 1 == len(rows) else 0.0)
        ys = [int(((v0 + (v1 - v0) * t) % 1.0) * h) for t in np.linspace(.2, .8, 12)]
        cols = bands(joint[ys].mean(axis=0), .6)
        widths += [c[1] for c in cols]
        if not cols:
            out.append((0.0, v0, 1.0, v1))
            continue
        for ci in range(len(cols)):
            u0 = cols[ci][0]
            u1 = cols[(ci + 1) % len(cols)][0] + (1.0 if ci + 1 == len(cols) else 0.0)
            out.append((u0, v0, u1, v1))
    jw = float(np.median(widths)) if widths else .01
    _cells[lib] = (out, jw)
    return _cells[lib]


def masonry(mesh, origin, U, V, W, H, lib, slot, depth=.06, chamfer=.05, jitter=.012, off=(0.0, 0.0), seed=0,
            back=True, edges_flush=True, min_size=.12, tilt=.006, scale=1.0, skip=None, clip=None, lite=False):
    """Blocks on a rectangle: from `origin` along unit vectors U (W metres) and V (H metres), the blocks standing out
    along U x V. One block per unit drawn in `lib`'s tile (scale > 1 draws bigger units: the tile and its UVs scaled),
    `off` the tile's offset in metres. `back`: the joint face under them. skip(s0, t0, s1, t1) -> True leaves a unit out;
    clip(s0, t0, s1, t1) -> a smaller (s0, t0, s1, t1) cuts a unit flush at a hole's edge (None: left out). lite: one
    chamfer band (a floor's thousands of stones).
    UVs: metres on the face (bmc), so the tile's drawn joint sits in the modelled one."""
    T = tile(lib) * scale
    units, jw = cells(lib)
    g = jw * T * .5
    U, V = Vector(U).normalized(), Vector(V).normalized()
    N = U.cross(V).normalized()
    O = Vector(origin)
    bm, uv = mesh.bmc, mesh.uvc
    mi = mesh.idx(slot)
    rnd = random.Random(seed)
    nfaces = 0

    def P(s, t, d):
        return O + U * s + V * t + N * d

    def quad(pts, uvs):
        nonlocal nfaces
        vs = [bm.verts.new(p) for p in pts]
        f = bm.faces.new(vs)
        f.material_index = mi
        for lo, q in zip(f.loops, uvs):
            lo[uv].uv = q
        nfaces += 1
        return f

    def UVs(s, t):
        return ((s + off[0]) / scale, (t + off[1]) / scale)

    if back:
        quad([P(0, 0, 0), P(W, 0, 0), P(W, H, 0), P(0, H, 0)], [UVs(0, 0), UVs(W, 0), UVs(W, H), UVs(0, H)])
    iu0, iu1 = int(math.floor(off[0] / T)) - 1, int(math.ceil((W + off[0]) / T)) + 1
    iv0, iv1 = int(math.floor(off[1] / T)) - 1, int(math.ceil((H + off[1]) / T)) + 1
    for iu in range(iu0, iu1):
        for iv in range(iv0, iv1):
            for (u0, v0, u1, v1) in units:
                s0, s1 = (u0 + iu) * T - off[0], (u1 + iu) * T - off[0]
                t0, t1 = (v0 + iv) * T - off[1], (v1 + iv) * T - off[1]
                a0, a1 = max(s0 + g, 0.0), min(s1 - g, W)
                b0, b1 = max(t0 + g, 0.0), min(t1 - g, H)
                if not edges_flush:
                    a0, a1, b0, b1 = max(s0 + g, g), min(s1 - g, W - g), max(t0 + g, g), min(t1 - g, H - g)
                if a1 - a0 < min_size or b1 - b0 < min_size:
                    continue
                if skip and skip(a0, b0, a1, b1):
                    continue
                if clip:
                    r = clip(a0, b0, a1, b1)
                    if r is None:
                        continue
                    a0, b0, a1, b1 = r
                    if a1 - a0 < min_size or b1 - b0 < min_size:
                        continue
                d = depth + rnd.uniform(-jitter, jitter)
                ts, tt = rnd.uniform(-tilt, tilt), rnd.uniform(-tilt, tilt)
                c = min(chamfer, (a1 - a0) * .3, (b1 - b0) * .3)
                # rings: the outer rect at 0 and at d - c, a mid ring, the top inset c at d
                sc, tc = (a0 + a1) * .5, (b0 + b1) * .5

                def ring(ins, dd):
                    return [(a0 + ins, b0 + ins, dd), (a1 - ins, b0 + ins, dd), (a1 - ins, b1 - ins, dd), (a0 + ins, b1 - ins, dd)]
                rs = [ring(0, 0.0), ring(0, d - c), ring(c, d)] if lite else \
                    [ring(0, 0.0), ring(0, d - c), ring(c * .29, d - c * .29), ring(c, d)]

                def Pt(s, t, dd):
                    return P(s, t, dd + (s - sc) * ts + (t - tc) * tt if dd > 0 else dd)
                for r0, r1 in zip(rs, rs[1:]):
                    for i in range(4):
                        p = [r0[i], r0[(i + 1) % 4], r1[(i + 1) % 4], r1[i]]
                        quad([Pt(*q) for q in p], [UVs(q[0], q[1]) for q in p])
                top = rs[-1]
                quad([Pt(*q) for q in top], [UVs(q[0], q[1]) for q in top])
    return nfaces


# ------------------------------------------------------------------ shared K2 pieces


def iron_rail(mesh, a, b, z0, h, posts=None, bars=(.36, .8), post_r=.17, bar_r=.1, knob=.24, every=2.8):
    """A06's iron rail from a to b (x, y) standing on z0, `h` to the top of its posts: round iron posts on riveted
    foot flanges, iron collars where the bars meet them and under the brass ball on top, two round bars."""
    a, b = Vector((a[0], a[1], 0)), Vector((b[0], b[1], 0))
    d = b - a
    L = d.length
    ins = post_r + .06
    if isinstance(posts, (list, tuple)):
        xs = list(posts)          # the posts' distances from a
        n = len(xs)
    else:
        n = posts or max(2, int(round(L / every)) + 1)
        xs = [ins + (L - 2 * ins) * i / (n - 1) for i in range(n)]
    u = d.normalized()
    side = Vector((-u.y, u.x, 0))
    for x in xs:
        p = a + u * x
        P = Vector((p.x, p.y, z0))
        # foot flange, post, collars, knob
        mesh.cyl(post_r * 2.0, .09, P + Vector((0, 0, .045)), "iron", segs=16, bevel=.03)
        for j in range(5):
            t = 2 * math.pi * (j + .5) / 5
            mesh.rivet(P + Vector((math.cos(t) * post_r * 1.6, math.sin(t) * post_r * 1.6, .09)), (0, 0, 1), r=.035, segs=6, slot="brass")
        mesh.cyl(post_r, h - .1, P + Vector((0, 0, (h - .1) * .5 + .05)), "iron", segs=14)
        for zz in list(bars) + [h - .13]:
            mesh.cyl(post_r * 1.28, .16, P + Vector((0, 0, zz)), "iron", segs=14, bevel=.03)
            for j in range(4):
                t = 2 * math.pi * (j + .5) / 4
                s = side * math.cos(t) + u * math.sin(t)
                mesh.rivet(P + Vector((0, 0, zz)) + s * post_r * 1.28, s, r=.03, segs=6, slot="brass")
        mesh.cyl(post_r * .8, .07, P + Vector((0, 0, h - .03)), "brass", segs=14)
        mesh.lathe([(0, 0), (knob * .55, .01), (knob * .92, knob * .35), (knob, knob * .8), (knob * .85, knob * 1.3),
                    (knob * .45, knob * 1.62), (0, knob * 1.7)], P + Vector((0, 0, h - .02)), "brass", segs=14)
    for zz in bars:
        for i in range(n - 1):
            p0 = a + u * (xs[i] + post_r * 1.2)
            p1 = a + u * (xs[i + 1] - post_r * 1.2)
            mesh.tube([(p0.x, p0.y, z0 + zz), (p1.x, p1.y, z0 + zz)], bar_r, "iron", segs=10)


# ------------------------------------------------------------------ stills


def render(path, target, yaw, pitch, dist, lens=70, w=900, h=900, ortho=None, samples=48):
    sc, cam = k.still_setup(w, h, lens)
    if ortho:
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = ortho
    else:
        cam.data.type = "PERSP"
    cam.data.clip_end = 2000
    cam.data.clip_start = .05
    k.aim(cam, target, yaw, pitch, dist)
    try:
        sc.eevee.taa_render_samples = samples
        sc.eevee.use_shadows = True
        sc.eevee.use_raytracing = True
    except AttributeError:
        pass
    os.makedirs(os.path.dirname(path), exist_ok=True)
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    return path


def compare(ref, render_png, out):
    os.makedirs(os.path.dirname(out), exist_ok=True)
    return k.compare(os.path.join(REF, ref + ".png") if not os.path.isabs(ref) else ref, render_png, out)


def compare3(paths, out, height=700, gap=20):
    """Pictures side by side, all `height` tall (the wall's three-way compare)."""
    import numpy as np
    parts = []
    for p in paths:
        a = k._pg._img(p)
        hh, ww = a.shape[:2]
        s = height / hh
        yi = np.minimum((np.arange(height) / s).astype(int), hh - 1)
        xi = np.minimum((np.arange(int(ww * s)) / s).astype(int), ww - 1)
        parts.append(a[yi][:, xi])
    width = sum(p.shape[1] for p in parts) + gap * (len(parts) - 1)
    c = np.ones((height, width, 4), np.float32)
    x = 0
    for p in parts:
        c[:, x:x + p.shape[1]] = p
        x += p.shape[1] + gap
    o = bpy.data.images.new(os.path.basename(out), width, height)
    o.pixels.foreach_set(np.ascontiguousarray(c).ravel())
    o.filepath_raw = out
    o.file_format = "PNG"
    o.save()
    bpy.data.images.remove(o)
    return out


def tris_of(objs):
    return k.tris([o for o in objs if o.type == "MESH"])


def log(name, objs, extra=""):
    print("[k2] %s: %d objects, %d tris %s" % (name, len(objs), tris_of(objs), extra))
