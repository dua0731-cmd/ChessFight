"""Knight stables zone 3, R1095 (12-13): the grey boxes still showing after R1090, made by hand in Blender and laid in Unity.

The user: "나이트 마구간 작업 이어 갈건데 구역 세션 3개 해서 모델링 진행해". Each model only draws over the builder's grey box
(KnightStablesBuilder.Devices.cs: BuckingRows, IronBars, MiddleFence, Tack); colliders, sizes and devices stay the C#'s.

  Z3_A13_stall_divider    a stall divider (10): framed planks, X brace, iron straps          0.1 x 2.6 x 1.5 (collider)
  Z3_A14_stall_lining     the planks lining the bridge walls (2) with iron bands every 2.1 m  21.45 x 1.6 x 0.15
  Z3_A15_row_bars         a row's middle (5): two plank boards, iron bars with spear tips      1.7 x 3.0 x 0.6
  Z3_A16_fence_post       the middle fence's iron post (6): collar, diamond knobs, spear tip    0.14 x 3.8 (from the deck)
  Z3_A17_fence_end_post   its wooden end post (2), iron bands and cap                            0.3 x 3.8 + cap 0.2
  Z3_A18_groom_pole       the groom's pole (1, moves with TackWall): round shaft, iron hook     3.7 long
  Z3_A19_stall_straw      the straw floor under the five rows (1): a straw-textured slab       21.45 x 0.8 x 9.6

Second pass (12-13, the user: "시트랑 비슷하게 하기 위해 한 번더 돌린다 특히 얇은 건 두툼하게 진행"): the asset sheet's
colours (SHEET_*), stronger grain, every board, post, bar and the pole thicker with rounder edges (a few cm past the C#'s
boxes at most, never over a banner), straw banked against the linings. The places are the first pass's.

Every model is one mesh with one material and one texture <name>_BaseColor.png (KnightStablesDressing.Library makes one URP
Lit material per model folder and gives it to every slot, so a second material would get the first one's picture). The
wood and iron share one atlas: iron v 0.01 - 0.11, dark wood v 0.14 - 0.55, light wood v 0.58 - 0.99, the grain along u.
The wood and iron colours are read from Z3_A04_tack_rack_beam's texture, the straw's from Z3_A07_straw_pile's (Resources).

Model frame: Blender x = game x, Blender y = game z, Blender z = up; the front is Blender -y (game -z); origin as each place
below. FBX exported as ks_unity_export.py does (-Z forward, Y up, space transform baked) straight to
Assets/Resources/KnightStables/Models/Z3/<name>/. Places: the same matrices as ks_unity_export.unity_matrix (S m S R).

It also puts right Z3_A12_gatehouse_gate's place: R1090's export read the gate's instance before Blender had updated its
matrix (it is the last model the rules place), so the gate was laid at the section's origin, the course's entry.

  blender -b --factory-startup --python z3_r1095_models.py -- [--build 1] [--json 0|1] [--preview 0|1] [--samples 24]

--json 1 appends this script's places to Rules/unity/ks_Z3.json and Resources/KnightStables/ks_dressing.json (the other
zones' entries and Z3's earlier ones as they are; this script's own earlier entries replaced) and fixes A12 in both.
--preview 1 renders the zone with every Z3 model from Resources (the rules' walls round them) beside the exact concept.
CPU only.
"""
import json
import math
import os
import re
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..'))
sys.path.insert(0, HERE)
import z3_layout as L  # noqa: E402

RES = os.path.join(REPO, 'Assets', 'Resources', 'KnightStables')
OUT = os.path.join(RES, 'Models', 'Z3')
PART = os.path.join(HERE, '..', 'unity', 'ks_Z3.json')
MERGED = os.path.join(RES, 'ks_dressing.json')
PREVIEW = os.path.join(HERE, 'preview')
CONCEPT = os.path.join(REPO, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesExact')

S = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
R = Matrix(((-1, 0, 0, 0), (0, 1, 0, 0), (0, 0, -1, 0), (0, 0, 0, 1)))

IRON, DARK, LIGHT = 0, 1, 2
BANDS = {IRON: (0.01, 0.11), DARK: (0.14, 0.55), LIGHT: (0.58, 0.99)}
FLOOR = L.TOWER_Y + L.KN_FLOOR_H            # the straw's top, 12.3
MID_Z = (L.LANES_Z[0] + L.LANES_Z[1]) / 2   # the middle fence, 99.0
FENCE_H = L.BOARD_H + 0.4                   # the bars' and posts' height over the straw, 3.0


def args():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    o = {'build': '1', 'json': '0', 'preview': '0', 'samples': '24'}
    for i in range(0, len(a) - 1, 2):
        o[a[i].lstrip('-')] = a[i + 1]
    return o


def srgb_to_lin(c):
    c = np.asarray(c, dtype=np.float32)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def lin_to_srgb(c):
    c = np.clip(np.asarray(c, dtype=np.float32), 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


def read_png(path):
    img = bpy.data.images.load(path)
    w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    bpy.data.images.remove(img)
    return px


def save_png(name, rgb, path):
    """rgb: (h, w, 3) sRGB values 0..1, row 0 = the bottom (Blender's order)."""
    h, w = rgb.shape[:2]
    img = bpy.data.images.new(name, w, h, alpha=False)
    img.pixels[:] = np.concatenate([np.clip(rgb, 0, 1), np.ones((h, w, 1), np.float32)], axis=2).reshape(-1)
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    return img


# ---------------------------------------------------------------- colours and textures

# Second pass (12-13, the user: "시트랑 비슷하게 하기 위해 한 번더 돌린다 특히 얇은 건 두툼하게 진행"): the wood, iron and
# straw colours are the asset sheet's (KnightStablesAssets/all_assets_sheet.jpg: Z3_A04 / A09 wood, Z3_A07 straw, measured
# 12-13 in sRGB), the wood grain stronger, every board and post thicker with rounder edges.
SHEET_WOOD = (np.array([0.46, 0.25, 0.11], np.float32), np.array([0.78, 0.45, 0.18], np.float32), np.array([0.90, 0.60, 0.33], np.float32))
SHEET_STRAW = (np.array([0.74, 0.49, 0.17], np.float32), np.array([0.90, 0.68, 0.28], np.float32), np.array([0.99, 0.82, 0.42], np.float32))
SHEET_IRON = np.array([0.31, 0.32, 0.36], np.float32)


def palette():
    """Second pass: the sheet's colours (SHEET_*). First pass: wood and iron from the rack beam's texture, straw from the
    straw pile's (palette_first, kept for the record)."""
    return SHEET_WOOD, SHEET_STRAW, SHEET_IRON


def palette_first():
    """Wood (dark, mid, light) and iron from the rack beam's texture; straw (dark, mid, light) from the straw pile's."""
    wood = read_png(os.path.join(OUT, 'Z3_A04_tack_rack_beam', 'Z3_A04_tack_rack_beam_BaseColor.png'))[..., :3].reshape(-1, 3)
    lum = wood @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    o = np.argsort(lum)
    band = lambda px, ord_, a, b: px[ord_[int(a * len(ord_)):int(b * len(ord_))]].mean(axis=0)
    w = (band(wood, o, 0.03, 0.2), band(wood, o, 0.4, 0.6), band(wood, o, 0.82, 0.97))
    straw = read_png(os.path.join(OUT, 'Z3_A07_straw_pile', 'Z3_A07_straw_pile_BaseColor.png'))[..., :3].reshape(-1, 3)
    ls = straw @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    os_ = np.argsort(ls)
    s = (band(straw, os_, 0.03, 0.2), band(straw, os_, 0.4, 0.6), band(straw, os_, 0.85, 0.98))
    iron = np.array([0.27, 0.28, 0.31], np.float32)          # the rack beam's flat iron (z3_rack_beam: grey, half its tint)
    return w, s, iron


def grain(res, dark, mid, light, seed):
    """A wood grain picture (res x res), the grain along u: wavy streaks, a few dark lines, soft noise (sRGB)."""
    rnd = np.random.default_rng(seed)
    u = (np.arange(res) + 0.5) / res
    U, V = np.meshgrid(u, u)
    wave = 0.0015 * np.sin(2 * math.pi * (2 * U + rnd.random())) + 0.0007 * np.sin(2 * math.pi * (7 * U + rnd.random()))
    w = V + wave
    t = np.zeros_like(U)
    for f, amp in ((13, 0.06), (31, 0.06), (67, 0.05), (139, 0.04)):
        t += amp * np.sin(2 * math.pi * (f * w + rnd.random()))
    lines = np.clip((np.abs(np.sin(2 * math.pi * 23 * w + 1.3)) - 0.9) * 10.0, 0, 1)
    streak = np.clip((np.abs(np.sin(2 * math.pi * 11 * w + 0.4)) - 0.94) * 12.0, 0, 1)   # the sheet's light streaks
    t = np.clip(0.55 + 1.3 * t - 0.4 * lines + 0.3 * streak, 0, 1)[..., None]
    col = np.where(t < 0.5, dark + (mid - dark) * (t / 0.5), mid + (light - mid) * ((t - 0.5) / 0.5))
    return (col + rnd.normal(0, 0.01, col.shape)).astype(np.float32)


def atlas(path, name, wood, iron, seed):
    """The wood-and-iron atlas: bands of v as BANDS (iron, dark wood, light wood), 512 x 512, seamless along u."""
    res = 512
    dark, mid, light = wood
    img = np.zeros((res, res, 3), np.float32)
    g_dark = grain(res, dark * 0.8, dark * 0.45 + mid * 0.55, mid * 0.95, seed)
    g_light = grain(res, dark * 0.3 + mid * 0.7, mid, light, seed + 1)
    rnd = np.random.default_rng(seed + 2)
    iron_px = iron + rnd.normal(0, 0.018, (res, res, 1)).astype(np.float32) * np.array([1, 1, 1], np.float32)
    v = (np.arange(res) + 0.5) / res
    for key, (lo, hi) in BANDS.items():
        rows = (v >= lo - 0.01) & (v <= hi + 0.01)
        img[rows] = {IRON: iron_px, DARK: g_dark, LIGHT: g_light}[key][rows]
    save_png(name + '_BaseColor', img, path)


def straw_picture(path, name, straw, seed=11, res=1024):
    """Loose straw seen from above, seamless: a dark bed under thousands of short strands, light along their middles."""
    dark, mid, light = straw
    rnd = np.random.default_rng(seed)
    img = np.empty((res, res, 3), np.float32)
    img[:] = dark * 0.7                                                    # second pass: a darker bed
    yy, xx = np.mgrid[0:res, 0:res].astype(np.float32) / res
    blot = sum(0.05 * np.sin(2 * math.pi * (f * xx * a + f * yy * b) + rnd.random() * 6)
               for f, a, b in ((2, 1, 0.3), (3, 0.2, 1), (5, 0.7, 0.7)))
    tuft = sum(0.06 * np.sin(2 * math.pi * (f * xx * a + f * yy * b) + rnd.random() * 6)       # second pass: tufts (~0.3 m)
               for f, a, b in ((6, 1, 0.4), (7, 0.3, 1), (9, 0.8, -0.6)))
    blot = blot + tuft
    img *= (1.0 + blot)[..., None]
    for layer, (n, length, cols) in enumerate(((5000, 0.06, (dark, mid)), (6000, 0.075, (mid, light)), (2500, 0.05, (light, light * 1.04)))):
        x0, y0 = rnd.random(n), rnd.random(n)
        ang = rnd.random(n) * math.pi
        ln = length * (0.5 + rnd.random(n))
        t = np.linspace(0, 1, 48)[None, :]
        px = ((x0[:, None] + np.cos(ang)[:, None] * ln[:, None] * t) * res).astype(np.int32) % res
        py = ((y0[:, None] + np.sin(ang)[:, None] * ln[:, None] * t) * res).astype(np.int32) % res
        mix = rnd.random(n)[:, None]
        base = cols[0][None, :] * (1 - mix) + cols[1][None, :] * mix
        for off, shade in ((-2, 0.72), (2, 0.72), (-1, 0.95), (1, 0.95), (0, 1.08)):   # a darker edge each side, the middle lighter
            qx = px
            qy = (py + off) % res
            c = np.repeat(base[:, None, :] * shade * (1.0 + 1.6 * tuft[py[:, 0], px[:, 0]])[:, None, None], 48, axis=1)   # lit with its tuft
            img[qy.reshape(-1), qx.reshape(-1)] = c.reshape(-1, 3)
    save_png(name + '_BaseColor', img, path)


# ---------------------------------------------------------------- building one mesh

class Parts:
    """One bmesh, every piece's UVs in its material's band of the atlas."""

    def __init__(self, seed=1):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new('UVMap')
        self.rnd = np.random.default_rng(seed)

    def add(self, bm, mat, along='x', rot=None, scale=0.35):
        inv = rot.inverted() if rot is not None else Matrix.Identity(3)
        k = {'x': 0, 'y': 1, 'z': 2}[along]
        bm.normal_update()
        me = bpy.data.meshes.new('tmp')
        bm.to_mesh(me)
        bm.free()
        start = len(self.bm.faces)
        self.bm.from_mesh(me)
        bpy.data.meshes.remove(me)
        self.bm.faces.ensure_lookup_table()
        lo, hi = BANDS[mat]
        uoff = self.rnd.random() * 7.0
        for f in self.bm.faces[start:]:
            nrm = inv @ f.normal
            ax = max(range(3), key=lambda i: abs(nrm[i]))
            others = [i for i in range(3) if i != ax]
            uax = k if k in others else others[0]
            vax = [i for i in others if i != uax][0]
            pts = [inv @ lp.vert.co for lp in f.loops]
            vs = [p[vax] * scale for p in pts]
            span = max(vs) - min(vs)
            room = (hi - lo) - 0.02
            sc = 1.0 if span <= room else room / span
            base = lo + 0.01 + self.rnd.random() * max(0.0, room - span * sc) - min(vs) * sc
            for lp, p, v in zip(f.loops, pts, vs):
                lp[self.uv].uv = (p[uax] * scale + uoff, base + v * sc) if mat != IRON else (p[uax] * 0.2 + uoff, (lo + hi) / 2)

    def box(self, mat, lo, hi, along='x', bevel=0.02, rot=None, pivot=None, segs=None):
        bm = bmesh.new()
        size = Vector(hi) - Vector(lo)
        bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation((Vector(lo) + Vector(hi)) / 2) @ Matrix.Diagonal(size.to_4d()))
        if bevel:
            if segs is None:
                segs = 2 if bevel >= 0.02 else 1                                         # wood: rounded edges
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(bevel, min(size) * 0.3), segments=segs, affect='EDGES', profile=0.5)
        if rot is not None:
            bmesh.ops.rotate(bm, verts=list(bm.verts), cent=pivot, matrix=rot)
        self.add(bm, mat, along, rot)

    def cyl(self, mat, centre, r, h, axis='z', segs=8, r2=None):
        """A cylinder (or cone when r2 is given) of height h, `centre` the middle of its axis."""
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r, radius2=r if r2 is None else r2, depth=h)
        rot = {'z': Matrix.Identity(4), 'x': Matrix.Rotation(math.pi / 2, 4, 'Y'), 'y': Matrix.Rotation(math.pi / 2, 4, 'X')}[axis]
        bmesh.ops.transform(bm, verts=list(bm.verts), matrix=Matrix.Translation(centre) @ rot)
        self.add(bm, mat, axis)

    def rod(self, mat, a, b, r, segs=8):
        """A round rod from a to b, the grain along it."""
        a, b = Vector(a), Vector(b)
        d = b - a
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r, radius2=r, depth=d.length)
        rot = d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
        bmesh.ops.transform(bm, verts=list(bm.verts), matrix=Matrix.Translation((a + b) / 2) @ rot)
        self.add(bm, mat, 'z', rot.to_3x3())

    def diamond(self, mat, centre, r, h):
        """An iron knob: an octahedron r wide, h tall, turned 45 degrees."""
        bm = bmesh.new()
        top, bot = bm.verts.new((0, 0, h / 2)), bm.verts.new((0, 0, -h / 2))
        ring = [bm.verts.new((r * math.cos(a), r * math.sin(a), 0)) for a in (math.pi / 4 + i * math.pi / 2 for i in range(4))]
        for i in range(4):
            bm.faces.new((ring[i], ring[(i + 1) % 4], top))
            bm.faces.new((ring[(i + 1) % 4], ring[i], bot))
        bmesh.ops.translate(bm, verts=list(bm.verts), vec=Vector(centre))
        self.add(bm, mat)

    def rivet(self, centre, r=0.018, facing='-y'):
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=6, v_segments=3, radius=r)
        sq = {'-y': (1, 0.5, 1), '+y': (1, 0.5, 1), '-x': (0.5, 1, 1), '+x': (0.5, 1, 1)}[facing]
        bmesh.ops.transform(bm, verts=list(bm.verts), matrix=Matrix.Translation(centre) @ Matrix.Diagonal((*sq, 1)))
        self.add(bm, IRON)

    def object(self, name):
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        for p in me.polygons:
            p.use_smooth = False
        return bpy.data.objects.new(name, me)


# ---------------------------------------------------------------- the models

def divider():
    """Z3_A13: the collider is 0.1 (x) x 2.6 (up) x 1.5 (z); framed planks, a brace, iron straps and caps; origin base centre.
    Second pass: posts 0.2 x 0.18 (5 cm past the collider each side), boards 0.12, rails 0.17, a rounded cap rail."""
    P = Parts(13)
    half, h, ri = 0.75, L.KN_DIVIDER_H, 0.57
    for s in (-1, 1):
        y = s * (half - 0.09)
        P.box(DARK, (-0.1, y - 0.09, 0.0), (0.1, y + 0.09, h - 0.02), 'z', 0.04)                       # the posts
        P.box(IRON, (-0.11, y - 0.1, h - 0.02), (0.11, y + 0.1, h + 0.05), bevel=0.015)                # their caps
        P.diamond(IRON, (0, y, h + 0.09), 0.07, 0.1)
        for z in (0.3, 1.25, 2.15):                                                                   # iron straps round them
            P.box(IRON, (-0.112, y - 0.102, z), (0.112, y + 0.102, z + 0.08), bevel=0.012)
            for sx in (-1, 1):
                P.rivet(Vector((sx * 0.116, y, z + 0.04)), 0.02, '+x' if sx > 0 else '-x')
    for z0, z1 in ((0.0, 0.16), (1.18, 1.34), (h - 0.18, h - 0.02)):                             # bottom, middle, top rails
        P.box(DARK, (-0.085, -ri - 0.02, z0), (0.085, ri + 0.02, z1), 'y', 0.035)
    n, gap = 4, 0.014
    w = (2 * ri - gap * (n - 1)) / n
    for i in range(n):                                                                            # the boards, upright
        y0 = -ri + i * (w + gap)
        P.box(LIGHT, (-0.06, y0, 0.14), (0.06, y0 + w, h - 0.16), 'z', 0.025)
    for s in (-1, 1):                                                                             # a brace each face, lower panel
        x0, x1 = (0.055, 0.1) if s > 0 else (-0.1, -0.055)
        a, b = Vector((0, -ri + 0.06, 0.2)), Vector((0, ri - 0.06, 1.14))
        mid, d = (a + b) / 2, b - a
        ang = math.atan2(d.z, d.y)
        ln = d.length
        P.box(DARK, (x0, mid.y - ln / 2, mid.z - 0.07), (x1, mid.y + ln / 2, mid.z + 0.07), 'y', 0.02,
              rot=Matrix.Rotation(ang, 3, 'X'), pivot=Vector(((x0 + x1) / 2, mid.y, mid.z)))
        for y in (-ri + 0.1, ri - 0.1):                                                           # iron corner plates + rivets
            for z in (0.08, 1.26, h - 0.1):
                xf = s * 0.085
                P.box(IRON, (min(xf, xf + s * 0.014), y - 0.08, z - 0.06), (max(xf, xf + s * 0.014), y + 0.08, z + 0.06), bevel=0.005)
                P.rivet(Vector((xf + s * 0.016, y, z)), 0.02, '+x' if s > 0 else '-x')
    return P.object('Z3_A13_stall_divider')


def banner_xs():
    """The inner bridge banners' x (KnightStablesBuilder.Bridge: RowsX - 1.75); each hangs 3 cm before the lining's face,
    its foot's tip 0.9 over the straw - so over 0.88 the lining stays within 2 cm of the C#'s face."""
    return [x - 1.75 for x in L.ROWS_X]


def lining():
    """Z3_A14: the planks along a bridge wall, 21.45 (x) x 1.6 (up) x 0.15 deep, the front on -y, origin base centre.
    Second pass: a wainscot - two courses of thick boards (front 15 cm out, 6.5 cm more than the C#'s face) under a round
    rail at the banners' foot height, two thinner courses over it (2 cm more, as the banners hang 3 cm before the face), a
    rounded cap, iron straps between the banners (never behind one)."""
    P = Parts(14)
    length = L.KN_STRAW_X1 - L.KN_STRAW_X0
    half = length / 2
    cx = L.KN_STRAW_X0 + half
    rnd = np.random.default_rng(14)
    courses = ((0.0, 0.39, -0.14), (0.4, 0.785, -0.14), (0.9, 1.195, -0.08), (1.205, 1.5, -0.08))
    for c, (z0, z1, front) in enumerate(courses):
        x = -half
        first = True
        while x < half - 0.01:
            seg = (rnd.uniform(1.4, 2.6) if first else rnd.uniform(3.0, 4.4))
            first = False
            x1 = min(half, x + seg)
            if half - x1 < 0.8:
                x1 = half
            f = front + (rnd.uniform(0.0, 0.012) if front < -0.1 else rnd.uniform(0.0, 0.006))
            P.box(LIGHT, (x + 0.008, f, z0), (x1 - 0.008, 0.075, z1), 'x', 0.03)
            x = x1
    P.box(DARK, (-half, -0.18, 0.78), (half, 0.075, 0.885), 'x', 0.04)                               # the rail at the banners' foot
    P.box(DARK, (-half, -0.085, 1.5), (half, 0.075, 1.6), 'x', 0.035)                               # the cap
    bx = banner_xs()[-1] + 1.05
    while bx < L.KN_STRAW_X1 - 0.2:                                                               # iron straps, between banners
        x = bx - cx
        P.box(IRON, (x - 0.08, -0.16, -0.02), (x + 0.08, -0.135, 0.79), bevel=0.008)
        P.box(IRON, (x - 0.08, -0.19, 0.77), (x + 0.08, -0.17, 0.895), bevel=0.008)
        P.box(IRON, (x - 0.08, -0.1, 0.89), (x + 0.08, -0.083, 1.61), bevel=0.006)
        for z, yf in ((0.18, -0.163), (0.58, -0.163), (1.05, -0.103), (1.4, -0.103)):
            P.rivet(Vector((x, yf, z)), 0.024)
        bx += 2.1
    return P.object('Z3_A14_stall_lining')


def row_bars():
    """Z3_A15: a row's middle, x -0.85..0.85: plank boards at y +-0.14..0.32, iron bars between with spear tips, two rails.
    Second pass: boards 0.18 with rounded edges and a round cap, bars 7 cm, bigger tips and collars, rails 10 cm."""
    P = Parts(15)
    half = (L.KN_BLOCK_X - L.KN_BACK_X0) / 2
    h = L.BOARD_H
    for s in (-1, 1):
        y0, y1 = sorted((s * 0.14, s * 0.32))
        for z0, z1 in ((0.0, 0.85), (0.865, 1.715), (1.73, h - 0.12)):
            P.box(LIGHT, (-half + 0.13, y0 + 0.012, z0), (half - 0.13, y1 - 0.012, z1), 'x', 0.03)
        for x in (-half + 0.07, half - 0.07):                                                     # end posts of the board
            P.box(DARK, (x - 0.07, y0 - 0.005, 0.0), (x + 0.07, y1 + 0.005, h), 'z', 0.035)
        P.box(DARK, (-half, y0 - 0.025, h - 0.12), (half, y1 + 0.025, h + 0.04), 'x', 0.045)     # its cap
        for x in (-half + 0.07, half - 0.07):                                                     # iron straps over the cap ends
            P.box(IRON, (x - 0.055, y0 - 0.035, h - 0.17), (x + 0.055, y1 + 0.035, h + 0.055), bevel=0.01)
        yf = y0 - 0.002 if s < 0 else y1 + 0.002                                                  # an iron band across each board
        for z in (0.4, 1.95):
            P.box(IRON, (-half + 0.13, min(yf, yf + s * 0.02), z), (half - 0.13, max(yf, yf + s * 0.02), z + 0.09), bevel=0.006)
            for x in (-half + 0.3, 0.0, half - 0.3):
                P.rivet(Vector((x, yf + s * 0.022, z + 0.045)), 0.022, '+y' if s > 0 else '-y')
    t = 0.15
    while t < 2 * half:                                                                           # the bars
        x = -half + t
        P.cyl(IRON, (x, 0.0, FENCE_H / 2), 0.035, FENCE_H, 'z', 8)
        P.cyl(IRON, (x, 0.0, FENCE_H + 0.01), 0.055, 0.05, 'z', 8)                                # a collar
        P.diamond(IRON, (x, 0.0, FENCE_H + 0.15), 0.075, 0.27)                                    # the spear tip
        t += 0.3
    for z in (0.9, h - 0.2):                                                                      # the rails
        P.box(IRON, (-half, -0.05, z - 0.05), (half, 0.05, z + 0.05), bevel=0.015)
    return P.object('Z3_A15_row_bars')


def fence_post():
    """Z3_A16: the middle fence's iron post from the deck (origin) to 3.8 (0.8 of it in the straw), collar, knobs, tip.
    Second pass: 0.17 across (1.5 cm past the C#'s 0.14), a foot ring, bigger knobs and tip - the sheet's knobbed spine."""
    P = Parts(16)
    top = L.KN_FLOOR_H + FENCE_H
    P.cyl(IRON, (0, 0, top / 2), 0.09, top, 'z', 8)
    P.cyl(IRON, (0, 0, L.KN_FLOOR_H + 0.05), 0.125, 0.1, 'z', 8)                                  # the foot at the straw
    P.cyl(IRON, (0, 0, L.KN_FLOOR_H + 0.9), 0.135, 0.1, 'z', 8)                                   # the collar (the C#'s)
    for dz in (0.4, 1.4, 1.85, 2.3, 2.72):                                                        # knobs up the post (the sheet)
        P.diamond(IRON, (0, 0, L.KN_FLOOR_H + dz), 0.155, 0.3)
        P.cyl(IRON, (0, 0, L.KN_FLOOR_H + dz), 0.112, 0.06, 'z', 8)
    P.cyl(IRON, (0, 0, top + 0.02), 0.11, 0.05, 'z', 8)
    P.diamond(IRON, (0, 0, top + 0.21), 0.13, 0.38)                                               # the spear tip
    return P.object('Z3_A16_fence_post')


def fence_end_post():
    """Z3_A17: the middle fence's wooden end post, 0.3 square from the deck to 3.8, iron bands and a pointed iron cap.
    Second pass: 0.34 square with round edges (2 cm past the collider), three wide bands, a heavier cap."""
    P = Parts(17)
    top = L.KN_FLOOR_H + FENCE_H
    P.box(DARK, (-0.17, -0.17, 0.0), (0.17, 0.17, top), 'z', 0.06)
    for z in (L.KN_FLOOR_H + 0.1, L.KN_FLOOR_H + 1.3, top - 0.45):
        P.box(IRON, (-0.182, -0.182, z), (0.182, 0.182, z + 0.1), bevel=0.014)
        for s in (-1, 1):
            P.rivet(Vector((0.0, s * 0.186, z + 0.05)), 0.024, '-y' if s < 0 else '+y')
            P.rivet(Vector((s * 0.186, 0.0, z + 0.05)), 0.024, '-x' if s < 0 else '+x')
    P.box(IRON, (-0.23, -0.23, top), (0.23, 0.23, top + 0.09), bevel=0.018)                      # the cap's plate
    bm = bmesh.new()                                                                              # its pyramid
    bmesh.ops.create_cone(bm, cap_ends=True, segments=4, radius1=0.24, radius2=0.0, depth=0.22)
    bmesh.ops.transform(bm, verts=list(bm.verts), matrix=Matrix.Translation((0, 0, top + 0.2)) @ Matrix.Rotation(math.pi / 4, 4, 'Z'))
    P.add(bm, IRON)
    P.diamond(IRON, (0, 0, top + 0.34), 0.06, 0.12)
    return P.object('Z3_A17_fence_end_post')


def groom_pole():
    """Z3_A18: the groom's pole in its own frame (the C#'s 'KS groom's pole'): the hook at the origin, the shaft from
    game (0, 0.15, 0) to (0, 3.4, 1.8) - Blender (0, 0, 0.15) to (0, 1.8, 3.4).
    Second pass: shaft 0.1 across (the C#'s slab 0.07), iron rings along it, a heavier ferrule, hook and butt."""
    P = Parts(18)
    a, b = Vector((0, 0, 0.15)), Vector((0, 1.8, 3.4))
    d = (b - a).normalized()
    ln = (b - a).length
    P.rod(LIGHT, a + d * 0.02, b, 0.05, 10)
    P.rod(IRON, a - d * 0.03, a + d * 0.18, 0.064, 10)                                           # the ferrule
    for t in (0.55, ln - 0.6):                                                                    # iron rings (grips)
        P.rod(IRON, a + d * t, a + d * (t + 0.08), 0.06, 10)
    P.rod(IRON, b - d * 0.08, b + d * 0.02, 0.06, 10)                                            # the butt cap
    P.rod(IRON, a, Vector((0, 0, -0.05)), 0.026, 8)                                              # the hook: a stem ...
    pts = [Vector((0, -0.055 + 0.055 * math.cos(t), -0.05 - 0.055 * math.sin(t))) for t in np.linspace(0, math.pi, 7)]
    for p, q in zip(pts, pts[1:]):                                                                # ... a bend ...
        P.rod(IRON, p, q, 0.026, 8)
    P.rod(IRON, pts[-1], pts[-1] + Vector((0, 0, 0.1)), 0.026, 8)                                 # ... and its tip up
    P.diamond(IRON, pts[-1] + Vector((0, 0, 0.12)), 0.035, 0.06)
    return P.object('Z3_A18_groom_pole')


def straw_floor():
    """Z3_A19: the straw slab, 21.45 (x) x 9.6 (y) x 0.8, origin base centre; its top a little uneven (0 - 3 cm), a bottom
    face so the dressing sees the slab as solid."""
    hx = (L.KN_STRAW_X1 - L.KN_STRAW_X0) / 2
    hy = (L.BRIDGE_Z1 - L.BRIDGE_Z0 - 0.4) / 2
    top = L.KN_FLOOR_H
    nx, ny = int(round(2 * hx / 0.25)), int(round(2 * hy / 0.25))
    rnd = np.random.default_rng(19)
    ph = rnd.random(8) * 6.3
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new('UVMap')
    grid = {}
    for i in range(nx + 1):
        for j in range(ny + 1):
            x, y = -hx + 2 * hx * i / nx, -hy + 2 * hy * j / ny
            edge = min(i, j, nx - i, ny - j)
            bump = (0.5 + 0.25 * math.sin(1.7 * x + ph[0]) * math.sin(1.3 * y + ph[1]) + 0.15 * math.sin(4.1 * x + ph[2] + 2.3 * y)
                    + 0.1 * math.sin(7.3 * y + ph[3] - 3.1 * x)) * 0.05
            wall = hy - abs(y)                                                  # second pass: straw banked against the linings
            bump += 0.1 * math.exp(-max(0.0, wall - 0.2) / 0.25) * (0.7 + 0.3 * math.sin(2.3 * x + ph[4])) if wall > 0.05 else 0.0
            grid[i, j] = bm.verts.new((x, y, top + (bump if edge > 0 else 0.0)))
    tile = 2.0
    for i in range(nx):
        for j in range(ny):
            f = bm.faces.new((grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1]))
            for lp in f.loops:
                lp[uv].uv = (lp.vert.co.x / tile, lp.vert.co.y / tile)
    ring = [grid[i, 0] for i in range(nx + 1)] + [grid[nx, j] for j in range(1, ny + 1)] + \
           [grid[i, ny] for i in range(nx - 1, -1, -1)] + [grid[0, j] for j in range(ny - 1, 0, -1)]
    low = [bm.verts.new((v.co.x, v.co.y, 0.0)) for v in ring]
    for k in range(len(ring)):
        a, b = ring[k], ring[(k + 1) % len(ring)]
        c, d = low[(k + 1) % len(ring)], low[k]
        f = bm.faces.new((b, a, d, c))
        f.normal_update()
        centre = f.calc_center_median()
        if f.normal.dot(Vector((centre.x, centre.y, 0.0))) < 0:      # outward
            f.normal_flip()
        horiz = abs(a.co.x - b.co.x) > abs(a.co.y - b.co.y)
        for lp in f.loops:
            lp[uv].uv = ((lp.vert.co.x if horiz else lp.vert.co.y) / tile, lp.vert.co.z / tile)
    corners = [low[0], low[nx], low[nx + ny], low[2 * nx + ny]]
    f = bm.faces.new(list(reversed(corners)))                           # the bottom, facing down
    for lp in f.loops:
        lp[uv].uv = (lp.vert.co.x / tile, lp.vert.co.y / tile)
    bm.normal_update()
    me = bpy.data.meshes.new('Z3_A19_stall_straw')
    bm.to_mesh(me)
    bm.free()
    return bpy.data.objects.new('Z3_A19_stall_straw', me)


# ---------------------------------------------------------------- where they go (game frame: pos, yaw degrees as Unity)

def places():
    p = {}
    p['Z3_A13_stall_divider'] = []
    for x in L.ROWS_X:
        for lane, side in ((0, -1.0), (1, 1.0)):
            chest = L.LANES_Z[lane] + side * L.KN_BACK_HALF_Z
            wall = chest + side * L.KN_NOOK
            p['Z3_A13_stall_divider'].append(((x + L.KN_BACK_X0 - 0.05, FLOOR, (chest + wall) / 2), 0.0))
    mid_x = (L.KN_STRAW_X0 + L.KN_STRAW_X1) / 2
    zs, zn = L.BRIDGE_Z0 + 0.2 + L.KN_LINING / 2, L.BRIDGE_Z1 - 0.2 - L.KN_LINING / 2
    p['Z3_A14_stall_lining'] = [((mid_x, FLOOR, zs), 180.0), ((mid_x, FLOOR, zn), 0.0)]
    p['Z3_A15_row_bars'] = [((x + (L.KN_BACK_X0 + L.KN_BLOCK_X) / 2, FLOOR, MID_Z), 0.0) for x in L.ROWS_X]
    east, west = L.KN_STRAW_X1 + L.KN_STONE_D - 0.15, L.KN_STRAW_X0 - L.KN_STONE_D + 0.15
    posts = []
    rows = len(L.ROWS_X)
    for k in range(rows + 1):                                                   # the C#'s MiddleFence loop
        a = west if k == rows else L.ROWS_X[k] + L.KN_BLOCK_X
        c = east if k == 0 else L.ROWS_X[k - 1] + L.KN_BACK_X0
        n = max(1, int(math.floor((c - a) / L.KN_POST_GAP + 0.5)))
        for i in range(1, n):
            posts.append(((a + (c - a) * i / n, L.TOWER_Y, MID_Z), 0.0))
    p['Z3_A16_fence_post'] = posts
    p['Z3_A17_fence_end_post'] = [((east, L.TOWER_Y, MID_Z), 0.0), ((west, L.TOWER_Y, MID_Z), 0.0)]
    pitch = (L.TACK_X1 - L.TACK_X0) / L.TACK_COLS
    hook0 = (L.TACK_X0 + pitch * 0.5, L.ROOF_Y + L.ROW_H - 0.02 + 0.05, L.TOWER_Z0 - 0.1)   # Tack(): hooks[0]
    p['Z3_A18_groom_pole'] = [((hook0[0], hook0[1] + 0.1, hook0[2] - 0.35), 0.0)]
    p['Z3_A19_stall_straw'] = [((mid_x, L.TOWER_Y, (L.BRIDGE_Z0 + L.BRIDGE_Z1) / 2), 0.0)]
    return p


def blender_matrix(pos, yaw, scale=1.0):
    x, y, z = pos
    return Matrix.Translation((x, z, y)) @ Matrix.Rotation(-math.radians(yaw), 4, 'Z') @ Matrix.Diagonal((scale, scale, scale, 1.0))


def unity_matrix(m):
    u = S @ m @ S @ R
    return [round(u[r][c], 5) for r in range(3) for c in range(4)]


def blender_from_unity(x):
    u = Matrix(((x[0], x[1], x[2], x[3]), (x[4], x[5], x[6], x[7]), (x[8], x[9], x[10], x[11]), (0, 0, 0, 1)))
    return S @ u @ R @ S


# ---------------------------------------------------------------- export

def export(ob, name):
    folder = os.path.join(OUT, name)
    os.makedirs(folder, exist_ok=True)
    bpy.context.scene.collection.objects.link(ob)
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(folder, name + '.fbx'), use_selection=True, object_types={'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_tspace=True,
                             add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False)
    bpy.context.scene.collection.objects.unlink(ob)
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    print('z3_r1095: %s  %d triangles, size %s' % (name, tris, [round(v, 3) for v in ob.dimensions]))
    return tris


def material(name, png):
    m = bpy.data.materials.new('MAT_' + name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    bsdf.inputs['Roughness'].default_value = 0.75
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = bpy.data.images.load(png, check_existing=True)
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    return m


def build_all():
    wood, straw, iron = palette()
    print('z3_r1095 colours (sRGB): wood %s, straw %s, iron %s' % ([np.round(c, 3).tolist() for c in wood],
                                                                  [np.round(c, 3).tolist() for c in straw], iron.tolist()))
    built = {}
    for i, fn in enumerate((divider, lining, row_bars, fence_post, fence_end_post, groom_pole)):
        ob = fn()
        name = ob.name
        folder = os.path.join(OUT, name)
        os.makedirs(folder, exist_ok=True)
        png = os.path.join(folder, name + '_BaseColor.png')
        atlas(png, name, wood, iron, 30 + i)
        ob.data.materials.append(material(name, png))
        built[name] = (ob, export(ob, name))
    ob = straw_floor()
    folder = os.path.join(OUT, ob.name)
    os.makedirs(folder, exist_ok=True)
    png = os.path.join(folder, ob.name + '_BaseColor.png')
    straw_picture(png, ob.name, straw)
    ob.data.materials.append(material(ob.name, png))
    built[ob.name] = (ob, export(ob, ob.name))
    return built


# ---------------------------------------------------------------- the gatehouse gate's place (R1090's slip)

def import_fbx(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    bpy.context.view_layer.update()
    return new


def bounds(objs):
    pts = [o.matrix_world @ Vector(c) for o in objs if o.type == 'MESH' for c in o.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return lo, hi


def gate_place():
    """As z3_rules.place_models: the stand-in (0, 0, GATE_Z0 - 0.2), 6 high, yaw 0, the model scaled to its height."""
    objs = import_fbx(os.path.join(OUT, 'Z3_A12_gatehouse_gate', 'Z3_A12_gatehouse_gate.fbx'))
    lo, hi = bounds(objs)
    for o in objs:
        bpy.data.objects.remove(o)
    k = 6.0 / (hi.z - lo.z)
    print('z3_r1095: A12 model bounds %s .. %s, scale %.5f' % ([round(v, 3) for v in lo], [round(v, 3) for v in hi], k))
    return unity_matrix(blender_matrix((0.0, 0.0, L.GATE_Z0 - 0.2), 0.0, k))


# ---------------------------------------------------------------- the json

def mine():
    out = {}
    for name, ps in places().items():
        out[name] = [{'m': 'Z3/' + name, 'x': unity_matrix(blender_matrix(pos, yaw))} for pos, yaw in ps]
    return out


def fixer(gate):
    """Items -> (the items with this script's places in and A12 put right, how many A12 entries were fixed)."""
    m = mine()
    new_keys = {'Z3/' + n for n in m}
    add = [e for v in m.values() for e in v]

    def fix(items):
        out, fixed = [], 0
        for e in items:
            if e['m'] in new_keys:
                continue                                    # this script's own earlier entries: replaced below
            if e['m'] == 'Z3/Z3_A12_gatehouse_gate':
                e = {'m': e['m'], 'x': gate}
                fixed += 1
            out.append(e)
        return out + add, fixed
    return fix, m


def write_json(gate):
    fix, m = fixer(gate)
    with open(PART, encoding='utf-8') as f:
        part = json.load(f)
    part['places'], f1 = fix(part['places'])
    part['counts'] = {}
    for e in part['places']:
        part['counts'][e['m']] = part['counts'].get(e['m'], 0) + 1
    with open(PART, 'w', encoding='utf-8') as f:
        json.dump(part, f, indent=0)
    with open(MERGED, encoding='utf-8') as f:            # read just before writing: the other zones append too
        merged = json.load(f)
    before = len(merged['places'])
    merged['places'], f2 = fix(merged['places'])
    with open(MERGED, 'w', encoding='utf-8') as f:
        json.dump(merged, f, separators=(',', ':'))
    print('z3_r1095: ks_Z3.json %d places (A12 fixed %d); ks_dressing.json %d -> %d places (A12 fixed %d); added %s'
          % (len(part['places']), f1, before, len(merged['places']), f2, {k: len(v) for k, v in m.items()}))


# ---------------------------------------------------------------- preview: the zone from Resources beside the concept

VIEWS = {   # game frame eye, target, vertical field of view (as the Unity checks' shots), the concept to put beside it
    'bridge': ((34.0, 17.8, 99.0), (4.0, 15.5, 99.0), 55, 'KSX_6_bridge.png'),
    'stall': ((33.0, 15.4, 99.0), (27.7, 13.2, 97.0), 60, 'KSX_6_bridge.png'),
    'above': ((19.0, 34.0, 82.0), (19.0, 11.5, 99.0), 55, 'KSX_6_bridge.png'),
    'tack': ((35.0, 8.6, 74.0), (35.0, 9.5, 82.0), 60, 'KSX_5_tack_wall.png'),
    'gate_south': ((6.0, 5.0, 74.0), (0.0, 4.0, 90.0), 45, 'KSX_0_overview.png'),
}


def context():
    """The rules' tower, bridge walls and gatehouse (z3_rules.py without its stalls - the new models are those)."""
    path = os.path.join(HERE, 'z3_rules.py')
    with open(path, encoding='utf-8') as f:
        src = re.sub(r'\nmain\(\)\s*$', '\n', f.read())
    ns = {'__name__': 'z3_rules_ctx', '__file__': path}
    exec(compile(src, path, 'exec'), ns)
    ns['tower']()
    ns['bridge']()
    ns['gatehouse']()
    ns['S'].finish(ns['collection']('COL_Z3_rules'))
    sc = bpy.context.scene.collection
    for name in ('COL_Z3_standins', 'COL_Z3_judgment', 'COL_Z3_unity'):
        col = bpy.data.collections.get(name)
        if col and col.name in sc.children:
            sc.children.unlink(col)
    return ns


def preview(built, samples, gate, views):
    ns = context()
    with open(PART, encoding='utf-8') as f:
        part = json.load(f)
    part['places'], _ = fixer(gate)[0](part['places'])
    libs = {}
    for name, (ob, _) in built.items():
        lib = bpy.data.collections.new('LIB_' + name)
        lib.objects.link(ob)
        libs['Z3/' + name] = lib
    for e in part['places']:
        key = e['m']
        if key not in libs:
            path = os.path.join(OUT, key.split('/')[1], key.split('/')[1] + '.fbx')
            if not os.path.isfile(path):
                print('z3_r1095 preview: no', path)
                libs[key] = None
                continue
            objs = import_fbx(path)
            lib = bpy.data.collections.new('LIB_' + key)
            for o in objs:
                for c in list(o.users_collection):
                    c.objects.unlink(o)
                lib.objects.link(o)
            libs[key] = lib
        if libs[key] is None:
            continue
        inst = bpy.data.objects.new('MDL_' + key, None)
        inst.instance_type = 'COLLECTION'
        inst.instance_collection = libs[key]
        inst.matrix_world = blender_from_unity(e['x'])
        bpy.context.scene.collection.objects.link(inst)
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.view_settings.view_transform = 'Standard'
    sc.render.resolution_x, sc.render.resolution_y = 1536, 1024
    world = bpy.data.worlds.new('W')
    world.use_nodes = True
    world.node_tree.nodes['Background'].inputs['Color'].default_value = (0.45, 0.62, 0.9, 1)
    world.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.9
    sc.world = world
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
    sun.data.energy = 3.5
    sun.data.angle = math.radians(6)
    sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(140))
    sc.collection.objects.link(sun)
    ground = bpy.data.objects.new('ground', bpy.data.meshes.new('ground'))
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=120.0, matrix=Matrix.Translation((10, 80, -0.01)))
    bm.to_mesh(ground.data)
    bm.free()
    ground.data.materials.append(ns['material']('ground'))
    sc.collection.objects.link(ground)
    os.makedirs(PREVIEW, exist_ok=True)
    for v in views:
        eye, target, fov, concept = VIEWS[v]
        cam = bpy.data.objects.new('CAM_' + v, bpy.data.cameras.new('CAM_' + v))
        cam.data.sensor_fit = 'VERTICAL'
        cam.data.angle = math.radians(fov)
        sc.collection.objects.link(cam)
        e, t = Vector((eye[0], eye[2], eye[1])), Vector((target[0], target[2], target[1]))
        cam.location = e
        cam.rotation_euler = (t - e).to_track_quat('-Z', 'Y').to_euler()
        sc.camera = cam
        shot = os.path.join(PREVIEW, 'r1095_%s.png' % v)
        sc.render.filepath = shot
        bpy.ops.render.render(write_still=True)
        side_by_side(os.path.join(CONCEPT, concept), shot, os.path.join(PREVIEW, 'r1095_compare_%s.png' % v))


def side_by_side(left, right, out):
    """The concept (left) and the render (right), each 1152 x 768."""
    def fit(path, w=1152, h=768):
        px = read_png(path)[..., :3]
        ys = (np.arange(h) * px.shape[0] / h).astype(int)
        xs = (np.arange(w) * px.shape[1] / w).astype(int)
        return px[ys][:, xs]
    a, b = fit(left), fit(right)
    gap = np.ones((a.shape[0], 12, 3), np.float32)
    save_png('cmp', np.concatenate([a, gap, b], axis=1), out)
    print('z3_r1095: compare', out)


def main():
    opt = args()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = 'METRIC'
    built = build_all() if opt['build'] == '1' else {}
    gate = gate_place()
    if opt['json'] == '1':
        write_json(gate)
    if opt['preview'] == '1':
        preview(built, int(opt['samples']), gate, opt.get('views', ','.join(VIEWS)).split(','))


main()
