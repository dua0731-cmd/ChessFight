"""R1080 12-17 (the user, with a picture of today's mast: "2번 째 사진 모델링을 좀 더 시트처럼 해주고 텍스쳐를 그래픽 좋게
해봐"): the 24 masts of the flagpole forest made again as the overview panel FD_C1 draws them - a planed honey-coloured
round pole standing straight on the floor in a dark forged-iron shoe, one iron band up the pole, a dark iron cap at the
top with the pole's end grain showing (no stone plinth, no gilt ball) - with real PBR maps instead of build_z1.py's flat
Pillow pictures.

The three pieces keep their names, origins and spans, so FlagDrillYardDressing.Z1.cs places them as before (all yaw 180,
scale 1) and the halyard rig keeps its heights:
    Z1_A08_mast_foot    0 .. 2.1     the iron shoe (base plate, bolts, sleeve, rivets), the pole above it, the cleat at 1.6
    Z1_mast_shaft       2.1 .. 15.1  the pole, one iron band at 2/3 of the mast's height
    Z1_A09_mast_finial  15.1 .. 16.22 the iron cap (rings, rivets), the end grain on top, the halyard sheave on +X
The pole is the C#'s 0.7 across (the collider stays the builder's 16 m cylinder). Every wood band is laid out by its world
height (piece origin + z) and the same angle, so the grain runs on across the joints unbroken.

One 2048 texture set for all three (UV atlas): u 0 .. 0.5 the pole's side (2.2 m around x 4.4 m along, tiles in v - the
pole is cut every 4.4 m of height), u 0.5 .. 1 / v 0 .. 0.5 forged iron, u 0.5 .. 0.75 / v 0.5 .. 0.75 end grain. Written as
Z1_mast_shaft_BaseColor / _Normal / _MetallicSmoothness (FlagDrillYardDressing.Library's set; the foot and the cap read the
shaft's, MastTextures in FlagDrillYardDressing.cs). All noise is periodic, so each region tiles without a seam.

    blender -b --factory-startup --python mast_sheet.py [-- --preview 1]
writes ../<piece>/<piece>.fbx, ../Z1_mast_shaft/Z1_mast_shaft_{BaseColor,Normal,MetallicSmoothness}.png and, with
--preview, ../Z1_mast_shaft/mast_sheet_preview.png (the whole mast, textured, beside the concept's colours).
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.normpath(os.path.join(HERE, '..'))
RES = 2048
SEGS = 32
R = 0.35                       # the pole (FlagDrillYardBuilder.MastR)
WOOD_AROUND = 2 * math.pi * R  # metres around the pole = the wood region's width
WOOD_ALONG = 4.4               # metres of pole in the wood region's height (the pole is cut every 4.4 m)
IRON_AROUND, IRON_ALONG = 2.6, 1.3
PIECES = {'Z1_A08_mast_foot': 0.0, 'Z1_mast_shaft': 2.1, 'Z1_A09_mast_finial': 15.1}   # name -> world height of origin
TEX_OWNER = 'Z1_mast_shaft'


def opt(name, default):
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    return a[a.index('--' + name) + 1] if '--' + name in a else default


# ---------------------------------------------------------------- textures (numpy, every pattern periodic)

rng = np.random.default_rng(1080)


def grid(w, h):
    u = (np.arange(w) + .5) / w
    v = (np.arange(h) + .5) / h
    return np.meshgrid(u, v)          # [row = v, col = u]


def pnoise(u, v, octaves, fu, fv, amp=0.5, waves=6):
    """A sum of random plane waves with whole frequencies: tiles in u and v."""
    out = np.zeros_like(u)
    a = 1.0
    for o in range(octaves):
        for _ in range(waves):
            ku = rng.integers(-fu, fu + 1) * (2 ** o)
            kv = rng.integers(-fv, fv + 1) * (2 ** o)
            if ku == 0 and kv == 0:
                kv = 1
            out += a * np.sin(2 * np.pi * (ku * u + kv * v) + rng.uniform(0, 2 * np.pi))
        a *= amp
    return out / max(1e-6, np.abs(out).max())


def normal_from(hgt, strength):
    gx = (np.roll(hgt, -1, axis=1) - np.roll(hgt, 1, axis=1)) * .5
    gy = (np.roll(hgt, -1, axis=0) - np.roll(hgt, 1, axis=0)) * .5
    n = np.stack([-gx * strength, -gy * strength, np.ones_like(hgt)], axis=-1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return n * .5 + .5


def wood_side(w, h):
    """Planed pole along v: long fibres, flat-sawn grain bands drifting across u, two faint knots, a lacquer sheen."""
    u, v = grid(w, h)
    warp = .012 * pnoise(u, v, 2, 1, 2, waves=10) + .004 * pnoise(u, v, 2, 4, 3, waves=10)
    bands = np.sin(2 * np.pi * (14 * u + warp * 14))
    grain = np.clip(.5 + .5 * np.sign(bands) * np.abs(bands) ** .5, 0, 1)         # late-wood lines, straight up the pole
    fibre = pnoise(u, v, 3, 120, 1, .6, waves=24)                                    # fine fibres along v
    blot = pnoise(u, v, 2, 2, 1, .5, waves=10)                                       # slow colour drift
    knot = np.zeros_like(u)
    for cu, cv in ((.27, .3), (.71, .78)):
        du = (u - cu + .5) % 1 - .5
        dv = (v - cv + .5) % 1 - .5
        d = np.sqrt((du / .018) ** 2 + (dv / .05) ** 2)
        knot += np.exp(-d * d) * .9 + .25 * np.exp(-(d / 2.2) ** 2) * np.sin(d * 5)
    dark = np.clip(.42 * (1 - grain) + .12 * fibre + .14 * blot + .5 * knot + .1, -0.2, 1.2)
    light = np.array([.82, .60, .34])          # sRGB, the concept's honey wood
    deep = np.array([.55, .36, .18])
    col = light + (deep - light) * np.clip(dark, 0, 1)[..., None]
    col *= (1 + .05 * fibre)[..., None]
    hgt = -.35 * (1 - grain) - .3 * fibre - .8 * knot
    smooth = .42 - .12 * np.clip(dark, 0, 1)
    return np.clip(col, 0, 1), hgt, np.zeros_like(u), smooth


def end_grain(w, h):
    """The pole's top seen from above: growth rings round the pith, two checks, a darker sawn rim."""
    u, v = grid(w, h)
    x, y = u * 2 - 1, v * 2 - 1
    r = np.sqrt(x * x + y * y)
    a = np.arctan2(y, x)
    wob = .03 * np.sin(3 * a + 1) + .02 * np.sin(7 * a + 2)
    ring = (.5 + .5 * np.sin(2 * np.pi * (r + wob + .01 * np.sin(11 * a)) * 9)) ** 3
    crack = np.zeros_like(r)
    for a0 in (.6, 2.9):
        crack += np.exp(-((np.angle(np.exp(1j * (a - a0))) * r) / .012) ** 2) * (r > .15) * (r < .85)
    light, deep = np.array([.84, .63, .38]), np.array([.55, .36, .17])
    d = np.clip(.25 * ring + .45 * np.clip((r - .82) / .18, 0, 1) + .7 * crack + .1, 0, 1)
    col = light + (deep - light) * d[..., None]
    hgt = -.2 * ring - 1.0 * crack
    return np.clip(col, 0, 1), hgt, np.zeros_like(r), .3 - .1 * d


def iron(w, h):
    """Dark forged iron: hammer dimples, a little rust in the low spots, worn brighter on the high ones."""
    u, v = grid(w, h)
    dimple = pnoise(u, v, 3, 10, 5, .5, waves=40)
    fine = pnoise(u, v, 2, 40, 20, .5, waves=40)
    rust = np.clip((pnoise(u, v, 3, 4, 2, .6, waves=16) - .35) * 2.5, 0, 1) * np.clip(.5 - dimple, 0, 1)
    base = np.array([.24, .25, .27])
    worn = np.array([.40, .41, .43])
    rusty = np.array([.36, .22, .13])
    hi = np.clip(dimple * .6 + .5, 0, 1)
    col = base + (worn - base) * (hi ** 3)[..., None]
    col = col + (rusty - col) * (rust * .7)[..., None]
    col *= (1 + .03 * fine)[..., None]
    hgt = .5 * dimple + .08 * fine
    metal = .8 - .5 * rust
    smooth = .55 - .25 * rust + .1 * hi
    return np.clip(col, 0, 1), hgt, metal, smooth


def atlas():
    col = np.zeros((RES, RES, 3))
    nrm = np.zeros((RES, RES, 3)) + [.5, .5, 1.0]
    met = np.zeros((RES, RES))
    smo = np.zeros((RES, RES)) + .4
    H = RES // 2
    # rows are v (0 at the bottom, as Blender's pixels), columns u
    for fn, (r0, r1, c0, c1), s in ((wood_side, (0, RES, 0, H), 5.0), (iron, (0, H, H, RES), 7.0),
                                    (end_grain, (H, H + H // 2, H, H + H // 2), 4.0)):
        c, hgt, m, sm = fn(c1 - c0, r1 - r0)
        col[r0:r1, c0:c1] = c
        nrm[r0:r1, c0:c1] = normal_from(hgt, s)
        met[r0:r1, c0:c1] = m
        smo[r0:r1, c0:c1] = sm
    # the spare corner (u .75 .. 1, v .5 .. 1 and u .5 .. .75, v .75 .. 1): iron, so a mip never fetches black
    ic, ih, im, ism = iron(H // 2, H // 2)
    for r0, c0 in ((H, H + H // 2), (H + H // 2, H), (H + H // 2, H + H // 2)):
        col[r0:r0 + H // 2, c0:c0 + H // 2] = ic
        nrm[r0:r0 + H // 2, c0:c0 + H // 2] = normal_from(ih, 7.0)
        met[r0:r0 + H // 2, c0:c0 + H // 2] = im
        smo[r0:r0 + H // 2, c0:c0 + H // 2] = ism
    return col, nrm, met, smo


def save(px3, path, colour, alpha=None):
    a = np.ones(px3.shape[:2]) if alpha is None else alpha
    px = np.concatenate([px3, a[..., None]], axis=-1).astype(np.float32)
    im = bpy.data.images.new(os.path.basename(path), RES, RES, alpha=True, float_buffer=False)
    im.colorspace_settings.name = 'sRGB' if colour else 'Non-Color'
    im.pixels = px.ravel()
    im.filepath_raw = path
    im.file_format = 'PNG'
    im.save()
    return im


# ---------------------------------------------------------------- geometry (lathed bands, UVs into the atlas)

class Mesh:
    def __init__(self, z0):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new('UVMap')
        self.z0 = z0          # the piece's origin height in the world (the wood's v)

    def _uv_side(self, kind, ang, z, zlo):
        e = 1.5 / RES                 # a pixel and a half inside the region's edge (no bleeding from the neighbour)
        if kind == 'wood':
            zw = self.z0 + z
            return (e + ang * (.5 - 2 * e), (zw - zlo) / WOOD_ALONG)
        return (.5 + e + ang * (.5 - 2 * e), e + ((z - zlo) / IRON_ALONG) * (.5 - 2 * e))

    def band(self, kind, r0, z0, r1, z1, segs=SEGS, cx=0.0, cy=0.0, zlo=None):
        """One lathed strip from (r0, z0) to (r1, z1), its own vertices (hard edges between strips)."""
        if zlo is None:
            zlo = z0
        ring0, ring1 = [], []
        for k in range(segs + 1):
            a = 2 * math.pi * k / segs
            ca, sa = math.cos(a), math.sin(a)
            ring0.append(self.bm.verts.new((cx + r0 * ca, cy + r0 * sa, z0)))
            ring1.append(self.bm.verts.new((cx + r1 * ca, cy + r1 * sa, z1)))
        flat = abs(z1 - z0) < 1e-6
        for k in range(segs):
            f = self.bm.faces.new((ring0[k], ring0[k + 1], ring1[k + 1], ring1[k]))
            f.smooth = True
            for lp in f.loops:
                co = lp.vert.co
                if flat:              # a cap: planar into the iron (or end-grain) square
                    if kind == 'end':
                        lp[self.uv].uv = (.5 + .25 * ((co.x - cx) / (2 * R) + .5), .5 + .25 * ((co.y - cy) / (2 * R) + .5))
                    else:
                        lp[self.uv].uv = (.5 + .5 * ((co.x - cx) / 1.2 + .5), .5 * ((co.y - cy) / 1.2 + .5))
                else:
                    k2 = list(f.verts).index(lp.vert)
                    kk = k if k2 in (0, 3) else k + 1
                    lp[self.uv].uv = self._uv_side(kind, kk / segs, co.z, zlo)
            f.material_index = 0
        return f

    def disc(self, kind, r, z, up=True, segs=SEGS, cx=0.0, cy=0.0):
        """A flat round lid: a fan of triangles."""
        c = self.bm.verts.new((cx, cy, z))
        ring = [self.bm.verts.new((cx + r * math.cos(2 * math.pi * k / segs), cy + r * math.sin(2 * math.pi * k / segs), z))
                for k in range(segs)]
        for k in range(segs):
            vs = (c, ring[k], ring[(k + 1) % segs]) if up else (c, ring[(k + 1) % segs], ring[k])
            f = self.bm.faces.new(vs)
            f.smooth = False
            for lp in f.loops:
                co = lp.vert.co
                if kind == 'end':
                    lp[self.uv].uv = (.5 + .25 * ((co.x - cx) / (2 * R) + .5), .5 + .25 * ((co.y - cy) / (2 * R) + .5))
                else:
                    lp[self.uv].uv = (.5 + .5 * ((co.x - cx) / 1.2 + .5), .5 * ((co.y - cy) / 1.2 + .5))

    def wood(self, za, zb):
        """The pole from za to zb (local), cut where the world height crosses a multiple of WOOD_ALONG."""
        wa, wb = self.z0 + za, self.z0 + zb
        cuts = [wa] + [WOOD_ALONG * k for k in range(int(wa // WOOD_ALONG) + 1, int(wb // WOOD_ALONG) + 1)
                       if wa < WOOD_ALONG * k < wb] + [wb]
        for a, b in zip(cuts, cuts[1:]):
            lo = WOOD_ALONG * math.floor(a / WOOD_ALONG + 1e-9)
            self.band('wood', R, a - self.z0, R, b - self.z0, zlo=lo)

    def collar(self, za, zb, r, lip=.012, chamfer=.012):
        """An iron ring round the pole from za to zb: chamfered top and bottom, the lips flat on top / under."""
        self.band('iron', R, za, r - chamfer, za, zlo=za)                      # under lip
        self.band('iron', r - chamfer, za, r, za + chamfer, zlo=za)
        self.band('iron', r, za + chamfer, r, zb - chamfer, zlo=za)
        self.band('iron', r, zb - chamfer, r - chamfer, zb, zlo=za)
        self.band('iron', r - chamfer, zb, R, zb, zlo=za)                      # top lip

    def rivets(self, z, r, n, size=.028, phase=0.0):
        for k in range(n):
            a = 2 * math.pi * (k + phase) / n
            cx, cy = r * math.cos(a), r * math.sin(a)
            # a little dome lying on the ring's face, pointing out: modelled as a short radial cylinder
            self.dome(cx, cy, z, a, size)

    def dome(self, cx, cy, z, a, s):
        bm = bmesh.new()
        uv = bm.loops.layers.uv.new('UVMap')
        res = bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=5, radius=s)
        bmesh.ops.scale(bm, vec=(1, 1, .55), verts=bm.verts)
        for f in bm.faces:
            f.smooth = True
            for lp in f.loops:
                lp[uv].uv = (.55 + .1 * (lp.vert.co.x / s + 1), .1 + .1 * (lp.vert.co.y / s + 1))
        # lay its axis along the radius (z of the dome -> outward)
        from mathutils import Matrix
        m = Matrix.Translation((cx, cy, z)) @ Matrix.Rotation(a, 4, 'Z') @ Matrix.Rotation(math.pi / 2, 4, 'Y')
        bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
        self.join(bm)

    def box(self, size, at, kind='iron', bevel=.01):
        bm = bmesh.new()
        uv = bm.loops.layers.uv.new('UVMap')
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=size, verts=bm.verts)
        if bevel:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1, affect='EDGES')
        bmesh.ops.translate(bm, vec=at, verts=bm.verts)
        for f in bm.faces:
            f.smooth = False
            n = f.normal
            ax = max(range(3), key=lambda i: abs(n[i]))
            a, b = [i for i in range(3) if i != ax]
            for lp in f.loops:
                c = lp.vert.co
                lp[uv].uv = (.75 + .4 * (c[a] - at[a]), .25 + .4 * (c[b] - at[b]))
        self.join(bm)

    def wheel(self, r, w, at):
        """The halyard sheave: a short cylinder on an x axis."""
        bm = bmesh.new()
        uv = bm.loops.layers.uv.new('UVMap')
        bmesh.ops.create_cone(bm, cap_ends=True, segments=16, radius1=r, radius2=r, depth=w)
        from mathutils import Matrix
        bmesh.ops.transform(bm, matrix=Matrix.Translation(at) @ Matrix.Rotation(math.pi / 2, 4, 'X'), verts=bm.verts)
        for f in bm.faces:
            f.smooth = len(f.verts) == 4
            for lp in f.loops:
                lp[uv].uv = (.6 + .1 * ((lp.vert.co.x - at[0]) / r + 1), .2 + .1 * ((lp.vert.co.z - at[2]) / r + 1))
        self.join(bm)

    def join(self, bm):
        me = bpy.data.meshes.new('tmp')
        bm.to_mesh(me)
        bm.free()
        self.bm.from_mesh(me)
        bpy.data.meshes.remove(me)

    def object(self, name):
        me = bpy.data.meshes.new(name)
        self.bm.normal_update()
        self.bm.to_mesh(me)
        self.bm.free()
        ob = bpy.data.objects.new(name, me)
        bpy.context.collection.objects.link(ob)
        return ob


def foot():
    """The iron shoe on the floor (FD_C1: the poles stand straight on the yard, a dark iron sleeve round each foot)."""
    m = Mesh(PIECES['Z1_A08_mast_foot'])
    # base flange: a round iron plate with a chamfered rim, eight bolt heads
    m.band('iron', .53, 0.0, .55, .015)
    m.band('iron', .55, .015, .55, .05)
    m.band('iron', .55, .05, .52, .07)
    m.band('iron', .52, .07, .43, .07)
    for k in range(8):                                   # the bolt heads sit on the flange: short hex-ish posts
        a = 2 * math.pi * (k + .5) / 8
        m.box((.07, .07, .05), (.48 * math.cos(a), .48 * math.sin(a), .095), bevel=.012)
    # the sleeve: flared foot, straight body, a rolled top lip; two rows of rivets
    m.band('iron', .43, .07, .41, .2)
    m.band('iron', .41, .2, .395, .26)
    m.band('iron', .395, .26, .395, .86)
    m.band('iron', .395, .86, .41, .88)
    m.band('iron', .41, .88, .41, .94)
    m.band('iron', .41, .94, .39, .96)
    m.band('iron', .39, .96, R, .96)
    m.rivets(.36, .395, 8)
    m.rivets(.76, .395, 8, phase=.5)
    m.wood(.96, 2.1)
    # the cleat for the halyard at 1.6 on +X (the old A08's place; the C#'s rope pivot is mx + MastR at 1.6)
    m.box((.05, .1, .34), (.37, 0, 1.6), bevel=.012)
    m.box((.09, .1, .05), (.41, 0, 1.76), bevel=.012)
    m.box((.09, .1, .05), (.41, 0, 1.44), bevel=.012)
    return m.object('Z1_A08_mast_foot')


def shaft():
    """The pole from 2.1 to 15.1 with one iron band at about 2/3 of the mast (FD_C1's middle bands)."""
    m = Mesh(PIECES['Z1_mast_shaft'])
    band_lo, band_hi = 10.6 - 2.1, 10.78 - 2.1
    m.wood(0.0, band_lo)
    m.collar(band_lo, band_hi, .372)
    m.rivets((band_lo + band_hi) / 2, .372, 6, size=.022)
    m.wood(band_hi, 13.0)
    return m.object('Z1_mast_shaft')


def cap():
    """The top: the pole into a dark iron cap (a sleeve with a rolled rim and rivets), the end grain proud of the rim,
    the halyard sheave on +X below the cap (the old A09's place)."""
    m = Mesh(PIECES['Z1_A09_mast_finial'])
    m.wood(0.0, .58)
    m.band('iron', R, .58, .395, .58)
    m.band('iron', .395, .58, .41, .6)
    m.band('iron', .41, .6, .41, .66)
    m.band('iron', .41, .66, .392, .68)
    m.band('iron', .392, .68, .392, 1.0)
    m.band('iron', .392, 1.0, .405, 1.02)
    m.band('iron', .405, 1.02, .405, 1.07)
    m.band('iron', .405, 1.07, .385, 1.09)
    m.band('iron', .385, 1.09, .335, 1.09)
    m.rivets(.84, .392, 8)
    # the end grain: a low chamfered wooden lid just above the rim
    m.band('wood', .335, 1.09, .335, 1.105, zlo=0.0)
    m.band('end', .335, 1.105, .315, 1.12)
    m.disc('end', .315, 1.12)
    # the halyard sheave in its iron cheeks on +X
    m.box((.05, .02, .2), (.385, -.045, .42), bevel=.006)
    m.box((.05, .02, .2), (.385, .045, .42), bevel=.006)
    m.wheel(.065, .05, (.4, 0, .4))
    return m.object('Z1_A09_mast_finial')


# ---------------------------------------------------------------- export and preview

def material(name, img_c, img_n, img_ms):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    tc = nt.nodes.new('ShaderNodeTexImage'); tc.image = img_c
    nt.links.new(tc.outputs['Color'], b.inputs['Base Color'])
    tn = nt.nodes.new('ShaderNodeTexImage'); tn.image = img_n
    nm = nt.nodes.new('ShaderNodeNormalMap')
    nt.links.new(tn.outputs['Color'], nm.inputs['Color']); nt.links.new(nm.outputs['Normal'], b.inputs['Normal'])
    tm = nt.nodes.new('ShaderNodeTexImage'); tm.image = img_ms
    sep = nt.nodes.new('ShaderNodeSeparateColor')
    nt.links.new(tm.outputs['Color'], sep.inputs['Color'])
    nt.links.new(sep.outputs[0], b.inputs['Metallic'])
    inv = nt.nodes.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1.0
    nt.links.new(tm.outputs['Alpha'], inv.inputs[1]); nt.links.new(inv.outputs[0], b.inputs['Roughness'])
    return mat


def preview(obs, path):
    sc = bpy.context.scene
    for e in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE'):
        try:
            sc.render.engine = e
            break
        except TypeError:
            pass
    sc.view_settings.view_transform = 'Standard'
    sc.render.resolution_x, sc.render.resolution_y = 900, 1400
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND')
    bg.inputs[0].default_value = (.62, .72, .86, 1); bg.inputs[1].default_value = .8
    s = bpy.data.lights.new('sun', 'SUN'); s.energy = 3.5
    so = bpy.data.objects.new('sun', s); so.rotation_euler = (math.radians(50), 0, math.radians(-40))
    sc.collection.objects.link(so)
    # two views side by side: the whole mast, and the top and the foot close up
    cam = bpy.data.cameras.new('c'); cam.type = 'ORTHO'
    co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co
    shots = []
    for name, zc, scale in (('whole', 8.2, 17.5), ('top', 15.6, 2.0), ('foot', 1.0, 2.6)):
        cam.ortho_scale = scale
        d = Vector((math.sin(math.radians(35)), -math.cos(math.radians(35)), .25)).normalized()
        co.location = Vector((0, 0, zc)) + d * 30
        co.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        p = os.path.join(bpy.app.tempdir, 'mast_%s.png' % name)
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(p)
        shots.append(np.array(im.pixels[:], dtype=np.float32).reshape(1400, 900, 4))
    sheet = np.concatenate(shots, axis=1)
    im = bpy.data.images.new('prev', sheet.shape[1], sheet.shape[0], alpha=True)
    im.pixels = sheet.ravel(); im.filepath_raw = path; im.file_format = 'PNG'; im.save()


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    out = os.path.join(MODELS, TEX_OWNER)
    col, nrm, met, smo = atlas()
    ms = np.stack([met, met, met], axis=-1)
    ic = save(col, os.path.join(out, TEX_OWNER + '_BaseColor.png'), True)
    inn = save(nrm, os.path.join(out, TEX_OWNER + '_Normal.png'), False)
    ims = save(ms, os.path.join(out, TEX_OWNER + '_MetallicSmoothness.png'), False, alpha=smo)
    mat = material('fdy_mast', ic, inn, ims)
    obs = []
    for make in (foot, shaft, cap):
        ob = make()
        ob.data.materials.append(mat)
        obs.append(ob)
        name = ob.name
        folder = os.path.join(MODELS, name)
        os.makedirs(folder, exist_ok=True)
        bpy.ops.object.select_all(action='DESELECT')
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.export_scene.fbx(filepath=os.path.join(folder, name + '.fbx'), use_selection=True, object_types={'MESH'},
                                 axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL',
                                 mesh_smooth_type='FACE', path_mode='STRIP')
        tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        zs = [v.co.z for v in ob.data.vertices]
        print('MAST', name, 'tris', tris, 'z %.3f .. %.3f' % (min(zs), max(zs)))
    if opt('preview', '0') == '1':
        for ob, z in zip(obs, PIECES.values()):
            ob.location.z = z
        preview(obs, os.path.join(out, 'mast_sheet_preview.png'))
        print('PREVIEW', os.path.join(out, 'mast_sheet_preview.png'))


main()
