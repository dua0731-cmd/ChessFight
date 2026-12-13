"""Knight stables zone 3, R1072 (old R1095), 12-13: the stalls' straw made to look like straw, after the user saw it in Unity.

The user: "3. 말 쪽 건초를 사실적으로 묘사해줘" · "5. 건초 바닥을 좀더 짙은 색으로 해줘". Their picture: a lemon-yellow
slab whose straight side over the stone step reads as a box, and beside it a straw pile (the kit's Z3_A07) that reads as a
bunch of leaves. Both are rebuilt here; colliders, sizes and places stay (the C#'s "KS bucking stalls straw" box, the stone
steps, ks_dressing.json's places are untouched).

  Z3_A19_stall_straw   the straw floor (1): the slab's top as before, but its two ends over the stone steps no longer a
                       wall - a ragged slope spilling 12 cm onto the step - and a few thousand loose strands lying on it,
                       some sticking up, more of them spilling over the ends.
  Z3_A07_straw_pile    the straw pile (10): a low mound of the same bed under loose strands, the rim fraying out onto the
                       floor. 1.2 x 1.0 x 0.4 at scale 1 as the kit's (origin base centre), so its places stay.

Two pictures in each model folder, no _BaseColor (KnightStablesDressing.Pictures gives each slot the picture its material
is named for, R1095 Z1):
  z3_straw_bed.png     the Codex floor picture F3 (z3_r1095_floors.straw_bed, seam healed) taken darker and browner, to
                       the concept's straw (KSX_5 / KSX_6: an ochre bed with brown gaps, mean about sRGB .72 .49 .29), 2 m
                       a tile.
  z3_straw_strand.png  strands: u across one strand (dark edges, a light middle), v along; eight colour bands from pale
                       gold to brown, each strand in one band.

  blender -b --factory-startup --python z3_r1072_straw.py

Writing it removes the folders' old _BaseColor.png (+ .meta): A19's own (Blender, then Codex F3) and the kit's A07 one (git
has it). Re-running z3_r1095_models.py --build 1 or ks_unity_export.py would bring a _BaseColor back and undo this.
"""
import math
import os
import sys
import uuid

import bmesh
import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..'))
sys.path.insert(0, HERE)
import z3_layout as L  # noqa: E402
import z3_r1095_floors as F  # noqa: E402

OUT = os.path.join(REPO, 'Assets', 'Resources', 'KnightStables', 'Models', 'Z3')
META_FROM = os.path.join(OUT, 'Z3_A04_tack_rack_beam', 'Z3_A04_tack_rack_beam_BaseColor.png.meta')
BED, STRAND = 'z3_straw_bed', 'z3_straw_strand'
TILE = 2.0                       # metres one bed picture covers
BANDS = 8                        # strand colour bands along v
SEGS = int(os.environ.get('KS_STRAW_SEGS', '2'))   # pieces along a strand (3 before the R1072 lightening, 12-13)

# The bed's colours by brightness (sRGB): brown gaps, ochre, straw, a pale top - the concept's straw, darker than F3's.
BED_STOPS = ((0.00, (0.32, 0.19, 0.07)), (0.35, (0.60, 0.40, 0.15)), (0.62, (0.78, 0.56, 0.22)),
             (0.85, (0.90, 0.71, 0.32)), (1.00, (0.97, 0.84, 0.48)))
STRAND_COLS = ((0.95, 0.82, 0.47), (0.91, 0.75, 0.38), (0.86, 0.66, 0.30), (0.80, 0.59, 0.24),
               (0.74, 0.52, 0.20), (0.66, 0.45, 0.17), (0.57, 0.38, 0.14), (0.88, 0.72, 0.36))


# ---------------------------------------------------------------- pictures

def gradient(t, stops):
    t = np.clip(t, 0, 1)
    out = np.zeros(t.shape + (3,), np.float32)
    for (t0, c0), (t1, c1) in zip(stops[:-1], stops[1:]):
        m = (t >= t0) & (t <= t1)
        k = ((t[m] - t0) / (t1 - t0))[:, None]
        out[m] = np.array(c0, np.float32) * (1 - k) + np.array(c1, np.float32) * k
    return out


def bed_picture():
    src = F.straw_bed()
    lum = src @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    lo, hi = np.percentile(lum, 2), np.percentile(lum, 99)
    t = (lum - lo) / (hi - lo)
    t = np.clip(t, 0, 1) ** 1.1                                       # more of the bed in the darker ochres, the gaps deeper
    out = gradient(t, BED_STOPS) * 0.88 + src * 0.12 * 0.75   # a little of the picture's own hue stays
    print('z3_r1072: bed mean sRGB %s (F3 %s)' % (np.round(out.reshape(-1, 3).mean(0), 3).tolist(),
                                                 np.round(src.reshape(-1, 3).mean(0), 3).tolist()))
    return out


def strand_picture(w=128, h=512, seed=5):
    rnd = np.random.default_rng(seed)
    u = (np.arange(w) + 0.5) / w
    across = 0.62 + 0.5 * np.sin(math.pi * u) ** 0.8                                 # dark edges, light middle
    across += 0.12 * np.exp(-((u - 0.38) / 0.06) ** 2)                               # a sheen line
    img = np.zeros((h, w, 3), np.float32)
    band = h // BANDS
    for b, col in enumerate(STRAND_COLS):
        rows = slice(b * band, (b + 1) * band)
        along = 1.0 + 0.06 * np.sin(np.linspace(0, 6.28 * 3, band) + rnd.random() * 6) + 0.04 * rnd.standard_normal(band)
        img[rows] = np.array(col, np.float32)[None, None, :] * along[:, None, None] * across[None, :, None]
        for k in range(3):                                                              # a few nodes / dark flecks
            r = b * band + int(rnd.random() * band)
            img[max(r - 1, 0):r + 2] *= 0.8
    return np.clip(img, 0, 1)


def write_meta(png):
    meta = png + '.meta'
    if os.path.isfile(meta):
        return
    text = open(META_FROM, encoding='utf-8', newline='').read()
    old = text.split('guid: ', 1)[1].split('\n', 1)[0].strip()
    open(meta, 'w', encoding='utf-8', newline='').write(text.replace(old, uuid.uuid4().hex))


def pictures(folder, bed, strand):
    os.makedirs(folder, exist_ok=True)
    for name in os.listdir(folder):
        if '_BaseColor.png' in name:
            os.remove(os.path.join(folder, name))
            print('z3_r1072: removed %s' % name)
    for stem, img in ((BED, bed), (STRAND, strand)):
        png = os.path.join(folder, stem + '.png')
        F.save(img, png)
        write_meta(png)


def material(stem, png):
    m = bpy.data.materials.new(stem)                 # the slot's name = the picture's (Dressing.Slot)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    bsdf.inputs['Roughness'].default_value = 0.85
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = bpy.data.images.load(png, check_existing=True)
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    return m


# ---------------------------------------------------------------- strands

class Mesh:
    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new('UVMap')

    def quad(self, vs, uvs, mat, facing=None):
        f = self.bm.faces.new([self.bm.verts.new(v) for v in vs])
        f.material_index = mat
        for lp, t in zip(f.loops, uvs):
            lp[self.uv].uv = t
        f.normal_update()
        if facing is not None and f.normal.dot(facing) < 0:
            f.normal_flip()
            # bmesh's flip reverses the loops; the uvs travel with them
        return f

    def strand(self, rnd, p0, d, length, width, arch=0.0, both=False, up=Vector((0, 0, 1)), segs=None):
        """A strand from p0 along d (unit), bent up by `arch` at its middle; one ribbon facing `up` (both: two faces).
        SEGS pieces along it (R1072 lightening, 12-13: 3 -> 2, a third fewer triangles; the random draws are the same, so
        every strand keeps its place, length, colour and twist)."""
        segs = SEGS if segs is None else segs
        side = up.cross(d)
        if side.length < 1e-4:
            side = Vector((1, 0, 0))
        side.normalize()
        normal = d.cross(side).normalized()
        if normal.dot(up) < 0:
            normal = -normal
        twist = rnd.uniform(-0.6, 0.6)
        b = int(rnd.integers(BANDS))
        v0 = (b + 0.1 + 0.6 * rnd.random()) / BANDS
        dv = 0.3 / BANDS
        pts = []
        for k in range(segs + 1):
            t = k / segs
            c = p0 + d * (length * t) + up * (arch * math.sin(math.pi * t))
            s = side * math.cos(twist * t) + normal * math.sin(twist * t)
            wt = width * (1.0 - 0.45 * t)                       # tapering to the tip
            pts.append((c - s * wt / 2, c + s * wt / 2, v0 + dv * t))
        for k in range(segs):
            (a0, a1, va), (b0, b1, vb) = pts[k], pts[k + 1]
            self.quad((a0, a1, b1, b0), ((0, va), (1, va), (1, vb), (0, vb)), 1, normal)
            if both:
                self.quad((a0, b0, b1, a1), ((0, va), (0, vb), (1, vb), (1, va)), 1, -normal)

    def finish(self, name, mats):
        self.bm.normal_update()
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in mats:
            me.materials.append(m)
        return bpy.data.objects.new(name, me)


def smooth(e0, e1, x):
    t = min(max((x - e0) / (e1 - e0), 0.0), 1.0)
    return t * t * (3 - 2 * t)


# ---------------------------------------------------------------- Z3_A19: the straw floor

HX = (L.KN_STRAW_X1 - L.KN_STRAW_X0) / 2
HY = (L.BRIDGE_Z1 - L.BRIDGE_Z0 - 0.4) / 2
TOP = L.KN_FLOOR_H                 # 0.8 over the deck
STEP = L.KN_STONE_H                # the stone step's top, 0.4
SPILL = 0.12                       # how far the straw spills onto the step past the collider's end
PH = np.random.default_rng(19).random(8) * 6.3


def end_noise(y, side):
    return 0.05 * math.sin(5.1 * y + PH[5] + side) + 0.03 * math.sin(13.7 * y + PH[6] - side) + 0.015 * math.sin(29.0 * y + PH[7])


def a19_height(x, y):
    bump = (0.5 + 0.25 * math.sin(1.7 * x + PH[0]) * math.sin(1.3 * y + PH[1]) + 0.15 * math.sin(4.1 * x + PH[2] + 2.3 * y)
            + 0.1 * math.sin(7.3 * y + PH[3] - 3.1 * x)) * 0.05
    wall = HY - abs(y)                                              # banked against the linings (second pass)
    if wall > 0.05:
        bump += 0.1 * math.exp(-max(0.0, wall - 0.2) / 0.25) * (0.7 + 0.3 * math.sin(2.3 * x + PH[4]))
    side = 1.0 if x > 0 else -1.0
    d = HX - abs(x) + end_noise(y, side)                            # inside the collider's end; negative past it
    s = smooth(-SPILL, 0.32, d)
    s = s ** 0.8
    return STEP + (TOP + bump - STEP) * s


def a19_xs():
    xs, x = [], -HX - SPILL - 0.04
    while x < HX + SPILL + 0.04:
        xs.append(x)
        x += 0.06 if HX - abs(x) < 0.45 else 0.25
    xs.append(HX + SPILL + 0.04)
    return xs


def straw_floor(rnd):
    M = Mesh()
    xs = a19_xs()
    ny = int(round(2 * HY / 0.2))
    ys = [-HY + 2 * HY * j / ny for j in range(ny + 1)]
    grid = {}
    for i, x in enumerate(xs):
        for j, y in enumerate(ys):
            z = a19_height(x, y)
            if STEP + 0.01 < z < TOP - 0.05:
                z += rnd.uniform(-0.015, 0.015)                     # the slope ragged
            grid[i, j] = M.bm.verts.new((x, y, z))
    nx = len(xs) - 1
    for i in range(nx):
        for j in range(ny):
            f = M.bm.faces.new((grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1]))
            for lp in f.loops:
                lp[M.uv].uv = (lp.vert.co.x / TILE, lp.vert.co.y / TILE)
    ring = [grid[i, 0] for i in range(nx + 1)] + [grid[nx, j] for j in range(1, ny + 1)] + \
           [grid[i, ny] for i in range(nx - 1, -1, -1)] + [grid[0, j] for j in range(ny - 1, 0, -1)]
    low = [M.bm.verts.new((v.co.x, v.co.y, 0.0)) for v in ring]
    for k in range(len(ring)):
        a, b = ring[k], ring[(k + 1) % len(ring)]
        c, d = low[(k + 1) % len(ring)], low[k]
        f = M.bm.faces.new((b, a, d, c))
        f.normal_update()
        centre = f.calc_center_median()
        if f.normal.dot(Vector((centre.x, centre.y, 0.0))) < 0:
            f.normal_flip()
        horiz = abs(a.co.x - b.co.x) > abs(a.co.y - b.co.y)
        for lp in f.loops:
            lp[M.uv].uv = ((lp.vert.co.x if horiz else lp.vert.co.y) / TILE, lp.vert.co.z / TILE)
    corners = [low[0], low[nx], low[nx + ny], low[2 * nx + ny]]
    f = M.bm.faces.new(list(reversed(corners)))
    for lp in f.loops:
        lp[M.uv].uv = (lp.vert.co.x / TILE, lp.vert.co.y / TILE)
    base = len(M.bm.faces)

    # loose strands over the top: most lying, some arched, some sticking up (two-faced)
    for _ in range(4200):
        x, y = rnd.uniform(-HX + 0.1, HX - 0.1), rnd.uniform(-HY + 0.1, HY - 0.1)
        a = rnd.uniform(0, 2 * math.pi)
        poke = rnd.random() < 0.12
        tilt = rnd.uniform(0.35, 0.8) if poke else rnd.uniform(-0.05, 0.12)
        d = Vector((math.cos(a) * math.cos(tilt), math.sin(a) * math.cos(tilt), math.sin(tilt)))
        ln = rnd.uniform(0.14, 0.34)
        p0 = Vector((x, y, a19_height(x, y) + 0.006 - (0.04 if poke else 0.0)))
        M.strand(rnd, p0, d, ln, rnd.uniform(0.018, 0.03), arch=0.0 if poke else rnd.uniform(0.0, 0.03), both=poke)
    # the ends: strands spilling over the slope onto the step, pointing out and down
    for side in (-1.0, 1.0):
        for _ in range(420):
            y = rnd.uniform(-HY + 0.15, HY - 0.15)
            x = side * (HX - rnd.uniform(-0.02, 0.35))
            a = rnd.uniform(-0.75, 0.75)
            ln = rnd.uniform(0.15, 0.36)
            dx, dy = side * math.cos(a), math.sin(a)
            x1 = x + dx * ln
            fall = a19_height(x, y) - max(a19_height(x1, y + dy * ln), STEP + 0.01)
            tilt = -math.atan2(max(fall, 0.0), ln) * rnd.uniform(0.7, 1.0)
            d = Vector((dx * math.cos(tilt), dy * math.cos(tilt), math.sin(tilt)))
            p0 = Vector((x, y, a19_height(x, y) + 0.01))
            M.strand(rnd, p0, d, ln, rnd.uniform(0.018, 0.03), arch=rnd.uniform(0.01, 0.04), both=rnd.random() < 0.35)
        for _ in range(120):                                           # a few lying loose on the step
            y = rnd.uniform(-HY + 0.15, HY - 0.15)
            x = side * (HX + rnd.uniform(0.0, SPILL + 0.12))
            a = rnd.uniform(0, 2 * math.pi)
            d = Vector((math.cos(a), math.sin(a), 0.0))
            M.strand(rnd, Vector((x, y, STEP + 0.006)), d, rnd.uniform(0.1, 0.25), rnd.uniform(0.016, 0.026), arch=0.012)
    return M, base


# ---------------------------------------------------------------- Z3_A07: the straw pile

PA, PB, PH_ = 0.6, 0.5, 0.36       # the kit pile's half sizes and height (bounds 1.2 x 1.0 x 0.4)


def pile_height(r, th, ph):
    if r >= 1.0:
        return 0.0
    lump = 1.0 + 0.12 * math.sin(3 * th + ph[0]) + 0.08 * math.sin(5 * th + ph[1] + 4 * r) + 0.06 * math.sin(9 * th + ph[2])
    return PH_ * (1 - r * r) ** 0.75 * lump


def straw_pile(rnd):
    M = Mesh()
    ph = rnd.random(4) * 6.3
    rings, segs = 10, 36
    rows = []
    for i in range(rings + 1):
        r = 1.04 * i / rings
        row = []
        for k in range(segs):
            th = 2 * math.pi * k / segs
            rr = r * (1.0 + (0.05 * math.sin(7 * th + ph[3]) if i == rings else 0.0))
            z = max(pile_height(min(rr, 0.999), th, ph), 0.0) if i < rings else 0.0
            row.append(M.bm.verts.new((PA * rr * math.cos(th), PB * rr * math.sin(th), z + (0.0 if i == rings else 0.004))))
        rows.append(row)
    top = M.bm.verts.new((0, 0, pile_height(0, 0, ph)))
    for k in range(segs):
        f = M.bm.faces.new((top, rows[1][k], rows[1][(k + 1) % segs]))
        for lp in f.loops:
            lp[M.uv].uv = (lp.vert.co.x / TILE * 2, lp.vert.co.y / TILE * 2)
    for i in range(1, rings):
        for k in range(segs):
            f = M.bm.faces.new((rows[i][k], rows[i + 1][k], rows[i + 1][(k + 1) % segs], rows[i][(k + 1) % segs]))
            for lp in f.loops:
                lp[M.uv].uv = (lp.vert.co.x / TILE * 2, lp.vert.co.y / TILE * 2)
    M.bm.normal_update()
    for f in M.bm.faces:
        if f.normal.z < 0:
            f.normal_flip()
    base = len(M.bm.faces)

    def surf(r, th):
        return Vector((PA * r * math.cos(th), PB * r * math.sin(th), pile_height(r, th, ph)))

    for _ in range(520):
        r, th = math.sqrt(rnd.random()) * 0.97, rnd.uniform(0, 2 * math.pi)
        p0 = surf(r, th)
        # along the slope (down and round), a few across the top
        out = Vector((math.cos(th), math.sin(th), 0.0))
        round_ = Vector((-math.sin(th), math.cos(th), 0.0))
        mix = rnd.uniform(-1.0, 1.0)
        dirn = (out * (0.5 + 0.5 * rnd.random()) + round_ * mix).normalized()
        ln = rnd.uniform(0.12, 0.28)
        drop = p0.z - max(pile_height(min(r + ln / PA * 0.8, 0.999), th, ph), 0.0)
        dirn.z = -max(drop, 0.0) / ln * rnd.uniform(0.6, 1.0) + rnd.uniform(-0.05, 0.25)
        dirn.normalize()
        poke = rnd.random() < 0.18
        if poke:
            dirn = (dirn + Vector((0, 0, rnd.uniform(0.5, 1.0)))).normalized()
        M.strand(rnd, p0 + Vector((0, 0, 0.004 - (0.03 if poke else 0.0))), dirn, ln, rnd.uniform(0.016, 0.026),
                 arch=rnd.uniform(0.0, 0.025), both=poke or rnd.random() < 0.3, up=(out * 0.4 + Vector((0, 0, 1))).normalized())
    for _ in range(90):                                                # the rim fraying onto the floor
        th = rnd.uniform(0, 2 * math.pi)
        p0 = Vector((PA * 0.92 * math.cos(th), PB * 0.92 * math.sin(th), 0.006))
        a = th + rnd.uniform(-0.8, 0.8)
        d = Vector((math.cos(a), math.sin(a), 0.0))
        M.strand(rnd, p0, d, rnd.uniform(0.1, 0.22), rnd.uniform(0.016, 0.024), arch=0.015)
    return M, base


# ---------------------------------------------------------------- export (as z3_r1095_models.export)

def export(ob, name):
    folder = os.path.join(OUT, name)
    bpy.context.scene.collection.objects.link(ob)
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(folder, name + '.fbx'), use_selection=True, object_types={'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_tspace=True,
                             add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False)
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    print('z3_r1072: %s  %d triangles, size %s' % (name, tris, [round(v, 3) for v in ob.dimensions]))
    return tris


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bed, strand = bed_picture(), strand_picture()
    total = 0
    for name, build, seed in (('Z3_A19_stall_straw', straw_floor, 72), ('Z3_A07_straw_pile', straw_pile, 107)):
        folder = os.path.join(OUT, name)
        pictures(folder, bed, strand)
        mats = [material(BED, os.path.join(folder, BED + '.png')), material(STRAND, os.path.join(folder, STRAND + '.png'))]
        M, base = build(np.random.default_rng(seed))
        for f in list(M.bm.faces)[:base]:
            f.material_index = 0
        ob = M.finish(name, mats)
        total += export(ob, name) * (10 if 'A07' in name else 1)
    print('z3_r1072: done, %d triangles in the zone (A07 x 10)' % total)


main()
