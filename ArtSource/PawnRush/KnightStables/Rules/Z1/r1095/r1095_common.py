"""R1095 (12-13): zone 1's grey boxes that still showed after R1090 - shared pieces for the build scripts beside this file.

Frames (as z1_rules.py): numbers are read from the grey box's C# by ../z1_dims.py; a C# section point (x east, y up,
z north) is the Blender point (x, z, y) - see `v()`. Every asset here is built from the builder's own sizes, 1.5 - 2 cm
proud of the grey-box piece it dresses, so the piece is inside it (KnightStablesDressing then takes its mesh away; when it
does not, it still cannot show through).

Materials: one per texture, named as the texture file (z1_simple_wood -> z1_simple_wood.png). The model folder in Unity
gets those PNGs beside the FBX; KnightStablesDressing gives each material slot the texture of its name (R1095).
UVs: metres on each face's own plane divided by the texture's size in metres (TEX_M), U along the piece's long side.
"""
import json
import math
import os
import random
import shutil
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
Z1 = os.path.normpath(os.path.join(HERE, '..'))
sys.path.insert(0, Z1)
import z1_dims as D  # noqa: E402

C, T = D.C, D.T
REPO = os.path.normpath(os.path.join(Z1, '..', '..', '..', '..', '..'))
RES = os.path.join(REPO, 'Assets', 'Resources', 'KnightStables')
OUT_MODELS = os.path.join(RES, 'Models', 'Z1')
DRESSING_JSON = os.path.join(RES, 'ks_dressing.json')
ZONE_JSON = os.path.normpath(os.path.join(Z1, '..', 'unity', 'ks_Z1.json'))
TEX_DIR = os.path.join(HERE, 'textures')          # local only (.gitignore: Rules/**/*.png); make_textures() rebuilds it
PREVIEW = os.path.join(HERE, 'preview')           # local only
COMPARE = os.path.normpath(os.path.join(REPO, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesAssets',
                                        'Z1_gate_stalls_loft', 'r1095'))   # the JPG comparisons (kept in git)

# Textures from the R1090 hand-built props (their Unity copies are the only ones on this PC) and R1087's wall stone.
Z1RES = os.path.join(RES, 'Models', 'Z1')
SOURCES = {
    'z1_simple_wood': os.path.join(Z1RES, 'Z1_A06_water_trough', 'z1_simple_wood.png'),
    'z1_simple_wood_in': os.path.join(Z1RES, 'Z1_A06_water_trough', 'z1_simple_wood_in.png'),
    'z1_simple_iron': os.path.join(Z1RES, 'Z1_A06_water_trough', 'z1_simple_iron.png'),
    'z1_simple_hay': os.path.join(Z1RES, 'Z1_A02_hay_rack', 'z1_simple_hay.png'),
    'z1_simple_stone': os.path.join(Z1RES, 'Z1_A07_mounting_block', 'z1_simple_stone.png'),
    'z1_r1095_ashlar': os.path.join(REPO, 'Assets', 'Art', 'PawnRushMap', 'Textures', 'PR_CreamAshlar_Albedo.png'),
}
# Metres one repeat of each texture covers (U, V).
TEX_M = {
    'z1_simple_wood': (1.0, 1.0), 'z1_simple_wood_in': (1.0, 1.0), 'z1_simple_iron': (1.0, 1.0),
    'z1_simple_hay': (1.0, 1.0), 'z1_simple_stone': (1.0, 1.0),
    'z1_r1095_ashlar': (4.8, 2.4),                    # PR_CreamAshlar's _TileSize
    'z1_r1095_slate': (1.0, 1.0),                     # an atlas of 8 slate faces; each slate maps itself (Mesh.slates)
    'z1_r1095_boards': (1.0, 1.0),                    # the roofs' underside boarding
    'z1_r1095_timber': (1.0, 1.0), 'z1_r1095_planks': (1.0, 1.0), 'z1_r1095_straw': (1.0, 1.0),
    'z1_r1095_parapet': (1.0, 1.0), 'z1_r1095_straw_end': (1.0, 1.0), 'z1_r1095_twine': (1.0, 1.0),
}
ROUGH = {'z1_simple_wood': .72, 'z1_simple_wood_in': .8, 'z1_simple_iron': .45, 'z1_simple_hay': .92,
         'z1_simple_stone': .88, 'z1_r1095_ashlar': .9, 'z1_r1095_slate': .5, 'z1_r1095_boards': .8,
         'z1_r1095_timber': .7, 'z1_r1095_planks': .8, 'z1_r1095_straw': .92, 'z1_r1095_parapet': .75, 'z1_r1095_straw_end': .95,
         'z1_r1095_twine': .9}
METAL = {'z1_simple_iron': .7}
# The build scripts still say the R1090 props' wood; the R1095 pieces get KSX_1's own wood instead (12-13, the user:
# "재질과 텍스쳐를 시트랑 같게 사실적으로").
KIND_MAP = {'z1_simple_wood': 'z1_r1095_timber', 'z1_simple_wood_in': 'z1_r1095_planks', 'z1_simple_hay': 'z1_r1095_straw'}

PROUD = .015      # how far a model stands out of the grey-box piece it dresses
# Second pass (12-13, the user: "시트랑 비슷하게 ... 얇은 건 두툼하게"): KSX_1 / KSX_2's timber is chunky with soft
# edges - every timber box CHUNK bigger on each side than it was drawn (a 0.25 post reads 0.32) and rounded ROUND in
# two steps. A script turns it off where its piece is a floor (Mesh(..., chunk=0)).
CHUNK = .035
ROUND = .045

# The loft's yard face (12-13, the user's picture: the bales and the wall overlapped): KSX_2's plank parapet (B12) on
# the gallery beam, between the front posts, PARAPET high plus a CAP rail; B06's bales stand on it up to the wing's top.
PARAPET, CAP = 1.55, .14


def yard_bays():
    """The yard front's bays (C# z0, z1) between the front posts (B04: one at every truss, 0.39 wide), less A12's
    hay door frame (6.4 m wide round the door)."""
    door0, door1 = (C.DoorZ0 + C.DoorZ1) * .5 - 3.25, (C.DoorZ0 + C.DoorZ1) * .5 + 3.25
    out = []
    for a, b in zip(C.WingTrussZ, C.WingTrussZ[1:]):
        a, b = a + .21, b - .21
        for lo, hi in ((a, min(b, door0)), (max(a, door1), b)):
            if hi - lo > .4 and not (lo >= door0 and hi <= door1):
                out.append((lo, hi))
    return sorted(set(out))


def v(x, y, z):
    """C# section point -> Blender vector."""
    return Vector((x, z, y))


def opts():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    o = {}
    for i in range(0, len(a) - 1, 2):
        o[a[i].lstrip('-')] = a[i + 1]
    return o


# ---------------------------------------------------------------- textures

def hexc(h):
    h = h.lstrip('#')
    return [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]


def _save_png(name, rgb):
    """rgb: numpy (h, w, 3) in 0..1 sRGB, row 0 at the top."""
    import numpy as np
    h, w, _ = rgb.shape
    img = bpy.data.images.new(name, w, h, alpha=False)
    px = np.ones((h, w, 4), dtype=np.float32)
    px[:, :, :3] = np.clip(rgb[::-1], 0, 1)          # Blender's pixel rows start at the bottom
    img.pixels.foreach_set(px.ravel())
    os.makedirs(TEX_DIR, exist_ok=True)
    img.filepath_raw = os.path.join(TEX_DIR, name + '.png')
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)


def _box(a, r, axis):
    """Box blur of radius r along one axis, wrapping round (the textures tile)."""
    import numpy as np
    if r <= 0:
        return a
    n = a.shape[axis]
    p = np.concatenate([np.take(a, range(n - r, n), axis), a, np.take(a, range(0, r), axis)], axis)
    c = np.cumsum(p, axis, dtype=np.float64)
    z = np.zeros_like(np.take(c, [0], axis))
    c = np.concatenate([z, c], axis)
    hi = np.take(c, range(2 * r + 1, 2 * r + 1 + n), axis)
    lo = np.take(c, range(0, n), axis)
    return ((hi - lo) / (2 * r + 1)).astype(np.float32)


def _noise(rng, h, w, ry, rx=None):
    """Smooth tiling noise, about unit spread: white noise blurred twice, `ry` rows and `rx` columns."""
    import numpy as np
    rx = ry if rx is None else rx
    a = rng.rand(h, w).astype(np.float32)
    for _ in range(2):
        a = _box(_box(a, ry, 0), rx, 1)
    a = a - a.mean()
    return a / (a.std() + 1e-6)


def _blur(a, r):
    return _box(_box(a, r, 0), r, 1)


SLATE_CELLS = (4, 2)        # the slate atlas: 4 x 2 faces, each a whole slate (U across it, V up the roof)
SLATE_MARGIN = .07          # the band round each face that the slate's chamfers show


def make_slate():
    """KSX_1 / KSX_2's slates, eight faces in one 2048 x 1024 atlas, each mapped onto a whole slate by Mesh.slates.
    Read off the picture (12-13, the user's crop of KSX_1's east roof): violet-grey slabs, lit ones #9393AF, the darkest
    #474B64; pale streaks running up the slate, a soft mottling, a few dark pits, the lower edge and the left side worn
    lighter (the chamfers show that band), the top darker where the next course lies on it."""
    import numpy as np
    cw, ch = 512, 512
    nx, ny = SLATE_CELLS
    rng = np.random.RandomState(1095)
    out = np.zeros((ch * ny, cw * nx, 3), dtype=np.float32)
    dark, light = np.array(hexc('#43425E')), np.array(hexc('#6E6B88'))
    y, x = np.mgrid[0:ch, 0:cw].astype(np.float32)
    u, vv = (x + .5) / cw, 1.0 - (y + .5) / ch          # vv: 0 at the slate's foot
    m = SLATE_MARGIN
    for k in range(nx * ny):
        tone = (k + rng.uniform(.1, .9)) / (nx * ny)
        base = dark + (light - dark) * tone
        base = base + np.array([1.0, -.3, .4]) * rng.uniform(-.01, .02)          # a touch more or less violet
        blot = _noise(rng, ch, cw, 48) * .07 + _noise(rng, ch, cw, 12) * .03
        st = _noise(rng, ch, cw, 70, 8)                                         # broad soft streaks up the slate
        sh = rng.uniform(-.3, .3)                                             # leaning a little
        st = np.stack([np.roll(st[j], int(sh * j)) for j in range(ch)])
        streak = np.clip(st - .4, 0, None) * .11 - np.clip(-st - .6, 0, None) * .08
        grain = _noise(rng, ch, cw, 1) * .025
        pits = np.clip(_noise(rng, ch, cw, 2) - 2.4, 0, None) * .35
        grad = .05 * (1 - vv) - .16 * np.clip((vv - .78) / .22, 0, 1)
        du = np.minimum(u, 1 - u)
        band = (np.where(vv < m, .30 * (1 - vv / m) + .12, 0)
                + np.where((u < m) & (vv >= m), .16, 0) + np.where((u > 1 - m) & (vv >= m), .03, 0)
                + np.where(vv > 1 - m, -.06, 0))
        rim = np.clip(1 - np.minimum(du, vv) / (m * 2.2), 0, 1) * .05                # inside the band, a soft light
        f = 1 + blot + streak + grain + grad + band + rim - pits
        cell = base[None, None, :] * f[..., None]
        cx, cy = k % nx, k // nx
        out[(ny - 1 - cy) * ch:(ny - cy) * ch, cx * cw:(cx + 1) * cw] = cell
    _save_png('z1_r1095_slate', out)


def _wood(name, n, dark, mid, light, ring, seed, seams=0):
    """A tiling wood picture n x n, 1 m: the grain along U (rows of the picture), wavy dark lines between paler
    bands, long soft streaks, fine fibres and a knot or two; `seams` boards across the picture with dark joints."""
    import numpy as np
    rng = np.random.RandomState(seed)
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    warp = _noise(rng, n, n, 40, 200) * .45 + _noise(rng, n, n, 3, 60) * .08
    t = y / n * ring + warp                                       # ring count across the board
    lines = np.abs(((t % 1.0) - .5) * 2)                            # 1 at a line, 0 between
    lines = np.clip((lines - .80) / .20, 0, 1) ** 1.3
    band = .5 + .5 * np.sin(t * 2 * math.pi / 2.3 + _noise(rng, n, n, 30, 160) * 1.5)
    streak = _noise(rng, n, n, 3, 140) * .07
    fibre = _noise(rng, n, n, 0, 6) * .035 + _noise(rng, n, n, 1) * .02
    knots = np.zeros((n, n), np.float32)
    for _ in range(2):
        kx, ky, r = rng.uniform(0, n), rng.uniform(0, n), rng.uniform(.012, .022) * n
        dx = np.minimum(np.abs(x - kx), n - np.abs(x - kx)) / 2.6
        dy = np.minimum(np.abs(y - ky), n - np.abs(y - ky))
        d = np.sqrt(dx * dx + dy * dy) / r
        knots += np.clip(1 - d, 0, 1) * .55 + np.clip(1 - np.abs(d - 1.6) / .5, 0, 1) * .18
    dark, mid, light = (np.array(hexc(c), np.float32) for c in (dark, mid, light))
    col = mid + (light - mid) * (band * .8)[..., None]
    col = col * (1 + streak + fibre)[..., None]
    col = col + (dark - col) * np.clip(lines * .55 + knots, 0, 1)[..., None]
    if seams:
        rows = (y / n * seams) % 1.0
        joint = np.minimum(rows, 1 - rows) * n / seams
        col = col * np.where(joint < 2.5, .45, np.where(joint < 6, .85 + .03 * joint, 1.0))[..., None]
    _save_png(name, col)


def make_timber():
    """KSX_1's posts, beams and rafters: honey wood (#AE6638 in the light, #E39151 on the lit faces, #703B19 the
    grain) - a little darker than the picture's lit side, Unity's sun lights it up."""
    _wood('z1_r1095_timber', 1024, '#8A4A22', '#BF7740', '#E09A58', 18, 21)


def make_planks():
    """KSX_1's stall walls inside: dark brown upright boards (#482E21, #2D1B10 the grain, #744326 the lighter)."""
    _wood('z1_r1095_planks', 1024, '#2E1C11', '#553522', '#74472B', 16, 22)


def make_boards():
    """The roofs' underside: the timber in boards 0.2 m wide, a dark joint between them, a little darker (in shade)."""
    _wood('z1_r1095_boards', 1024, '#6E3C1C', '#A0623A', '#C27E4A', 20, 23, seams=5)


def make_straw_end():
    """The bales' cut ends (third pass, 12-13): the straws seen end on - thousands of small pale stalk ends, each a
    ring round a dark hollow, packed over dark gold, with a few straws lying across. 1024 x 1024, 1 m."""
    import numpy as np
    n = 1024
    rng = np.random.RandomState(1097)
    img = np.zeros((n, n, 3), np.float32) + np.array(hexc('#4A2A08'), np.float32)
    pal = np.array([hexc(c) for c in ('#B8741E', '#C98A2C', '#D89C3C', '#A0621A', '#C2802A')], np.float32)
    for r_, count in ((5, 9000), (4, 14000), (3, 18000)):
        cx, cy = rng.randint(0, n, count), rng.randint(0, n, count)
        col = pal[rng.randint(0, len(pal), count)] * rng.uniform(.8, 1.1, (count, 1))
        for dy in range(-r_, r_ + 1):
            for dx in range(-r_, r_ + 1):
                d2 = dx * dx + dy * dy
                if d2 <= r_ * r_:
                    img[(cy + dy) % n, (cx + dx) % n] = col * (1.0 if d2 > (r_ - 2) ** 2 else .45)
    _strokes(img, rng, 1500, (30, 120), 2, 1.5, pal)
    _save_png('z1_r1095_straw_end', np.clip(img, 0, 1))


def make_parapet():
    """KSX_2's loft parapet: honey-yellow planks, lighter than the posts (#D9A24E, #A86E2C the grain, #F2C47A)."""
    _wood('z1_r1095_parapet', 1024, '#A86E2C', '#D9A24E', '#F2C47A', 18, 24)


def _strokes(img, rng, count, length, width, angle, cols, wiggle=1.5, edge=None):
    """Paints `count` straws on img (n x n x 3, tiling): each a line `length` (lo, hi) px long, `width` px, at an angle
    about `angle` (spread, radians) to U, coloured from `cols` (k x 3) with its tip a little lighter."""
    import numpy as np
    n = img.shape[0]
    P = 160
    x0, y0 = rng.rand(count) * n, rng.rand(count) * n
    L = rng.uniform(length[0], length[1], count)
    a = rng.normal(0, angle, count)
    c = cols[rng.randint(0, len(cols), count)] * rng.uniform(.85, 1.12, (count, 1))
    t = np.linspace(0, 1, P)[None, :]
    bend = np.sin(t * np.pi * rng.uniform(.5, 2, (count, 1)) + rng.rand(count, 1) * 6) * wiggle
    xs = x0[:, None] + np.cos(a)[:, None] * L[:, None] * t
    ys = y0[:, None] + np.sin(a)[:, None] * L[:, None] * t + bend
    shade = (.9 + .2 * t)[..., None]
    col = np.clip(c[:, None, :] * shade, 0, 1)
    if edge is not None:                               # a dark rim either side: each straw stands apart
        for w in (-1, width):
            img[(ys.astype(int) + w) % n, xs.astype(int) % n] = edge
    for w in range(width):
        img[(ys.astype(int) + w) % n, xs.astype(int) % n] = col
    return img


def make_straw():
    """The bales' long faces (fourth pass, 12-13, the user in Unity: "계단 건초를 더 사실 적으로 묘사해줘" · "건초 바닥을
    좀더 짙은 색으로 해줘"): Codex's straw picture of KSX_1's straw (Docs/.../Floors/Z1/Z1_F2_stall_straw.png, painted, many
    straws crossing) twice over in half its height, so its straws lie mostly along the bale; its colour taken down to a
    deeper amber with more contrast, and a soft lighter / darker drift across the metre so each bale (each starts at its
    own place in the picture) reads a little different from its neighbours. 1024 x 1024, 1 m."""
    import numpy as np
    src = os.path.join(REPO, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesAssets', 'Floors', 'Z1', 'Z1_F2_stall_straw.png')
    im = bpy.data.images.load(src)
    w, h = im.size
    a = np.array(im.pixels[:], np.float32).reshape(h, w, 4)[::-1, :, :3]
    bpy.data.images.remove(im)
    n = 1024
    ys = (np.arange(n) * 2.0 * h / n).astype(int) % h
    xs = (np.arange(n) * 1.0 * w / n).astype(int) % w
    img = a[ys][:, xs]
    mean = img.reshape(-1, 3).mean(0)
    img = (img - mean) * 1.35 + mean                        # more contrast: dark gaps between the straws
    img = img * (np.array(hexc('#B26A22'), np.float32) / mean)  # the mean to a deep orange amber (Unity's sky light greens it)
    t = np.arange(n) / n * 2 * np.pi
    X, Y = np.meshgrid(t, t)
    drift = 1 + .09 * np.sin(X + 1.3) * np.sin(Y * 2 + .4) + .06 * np.sin(X * 2 + Y + 2.1)
    img = img * drift[..., None]
    _save_png('z1_r1095_straw', np.clip(img, 0, 1))


def make_twine():
    """The bales' twine (fourth pass): a dark brown cord, its fibres twisted across it. 256 x 256, 1 m."""
    import numpy as np
    n = 256
    rng = np.random.RandomState(1098)
    img = np.zeros((n, n, 3), np.float32) + np.array(hexc('#4E3418'), np.float32)
    pal = np.array([hexc(c) for c in ('#6E4C26', '#7E5A2E', '#5A3C1C', '#8A6634')], np.float32)
    _strokes(img, rng, 900, (8, 22), 2, .5, pal, wiggle=.6)
    _save_png('z1_r1095_twine', np.clip(img, 0, 1))


def make_textures(names=None):
    os.makedirs(TEX_DIR, exist_ok=True)
    for name, src in SOURCES.items():
        if names and name not in names:
            continue
        shutil.copyfile(src, os.path.join(TEX_DIR, name + '.png'))
    for name, fn in (('z1_r1095_slate', make_slate), ('z1_r1095_boards', make_boards),
                     ('z1_r1095_timber', make_timber), ('z1_r1095_planks', make_planks), ('z1_r1095_straw', make_straw),
                     ('z1_r1095_parapet', make_parapet), ('z1_r1095_straw_end', make_straw_end),
                     ('z1_r1095_twine', make_twine)):
        if not names or name in names:
            fn()


def tex_path(kind):
    return os.path.join(TEX_DIR, kind + '.png')


def material(kind):
    m = bpy.data.materials.get(kind)
    if m:
        return m
    m = bpy.data.materials.new(kind)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    tx = nt.nodes.new('ShaderNodeTexImage')
    tx.image = bpy.data.images.load(tex_path(kind), check_existing=True)
    nt.links.new(tx.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value = ROUGH.get(kind, .8)
    bsdf.inputs['Metallic'].default_value = METAL.get(kind, 0.0)
    return m


# ---------------------------------------------------------------- meshes

class Mesh:
    """One asset's mesh, built from parts; a material per texture kind."""

    def __init__(self, name, seed=0, chunk=CHUNK):
        self.name = name
        self.kinds = []
        self.bm = bmesh.new()
        self.rng = random.Random(seed)
        self.chunk = chunk            # timber: this much bigger on every side, rounder edges (second pass, see CHUNK)

    def _mi(self, kind):
        kind = KIND_MAP.get(kind, kind)
        if kind not in self.kinds:
            self.kinds.append(kind)
        return self.kinds.index(kind)

    def _merge(self, bm, kind):
        mi = self._mi(kind)
        for f in bm.faces:
            f.material_index = mi
        me = bpy.data.meshes.new('tmp')
        bm.to_mesh(me)
        bm.free()
        self.bm.from_mesh(me)
        bpy.data.meshes.remove(me)

    def quad(self, kind, pts):
        """One flat face through four C# points (the inside slices of a big block: never seen, only measured)."""
        bm = bmesh.new()
        bm.faces.new([bm.verts.new(v(*p)) for p in pts])
        bm.loops.layers.uv.verify()
        self._merge(bm, kind)

    def obox(self, kind, centre, axes, size, bevel=.02, ulong=None, uoff=None, vrange=None, jitter=0.0, world=False):
        """A box at Blender point `centre`, its edges along the unit Blender vectors axes = (a, b, c), size (la, lb, lc).
        UVs in metres on each face's plane / TEX_M[kind]; U along the face's longer side (or axis `ulong`, 0 - 2, when
        it lies in the face). vrange=(v0, v1): V of faces whose plane holds axis 1 runs v0..v1 across axis 1 (slates).
        world (axis boxes only): U level and V up in world metres, as the ashlar of the walls (ChessFight/WorldTiled)."""
        segs = 1
        if self.chunk and KIND_MAP.get(kind, kind) == 'z1_r1095_timber':
            size = tuple(s + 2 * self.chunk for s in size)
            bevel, segs = max(bevel, ROUND), 2
        la, lb, lc = size
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        for p in bm.verts:
            p.co = Vector((p.co.x * la, p.co.y * lb, p.co.z * lc))
        if bevel > 0:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(bevel, .3 * min(size)), segments=segs, profile=.5,
                            affect='EDGES', clamp_overlap=True)
        if jitter > 0:
            for p in bm.verts:
                p.co += Vector((self.rng.uniform(-1, 1), self.rng.uniform(-1, 1), self.rng.uniform(-1, 1))) * jitter
        su, sv = TEX_M.get(kind, (1.0, 1.0))
        off = uoff if uoff is not None else (self.rng.uniform(0, 7), self.rng.uniform(0, 7))
        uv = bm.loops.layers.uv.verify()
        bm.normal_update()
        for f in bm.faces:
            n = f.normal
            ax = max(range(3), key=lambda i: abs(n[i]))
            a, b = [i for i in range(3) if i != ax]
            if world:
                for lp in f.loops:
                    co = lp.vert.co
                    lp[uv].uv = ((co[a] + centre[a]) / su, (co[b] + centre[b]) / sv)
                continue
            if ulong is not None and ulong in (a, b):
                if b == ulong:
                    a, b = b, a
            elif size[b] > size[a]:
                a, b = b, a
            for lp in f.loops:
                co = lp.vert.co
                if vrange is not None and b == 1:
                    t = (co[1] + lb * .5) / lb
                    lp[uv].uv = (co[a] / su + off[0], vrange[0] + (vrange[1] - vrange[0]) * t)
                else:
                    lp[uv].uv = (co[a] / su + off[0], co[b] / sv + off[1])
        A, B, Cc = axes
        if A.cross(B).dot(Cc) < 0:                        # keep the turn proper (a mirror would turn the faces inside out)
            B = -B
        m = Matrix(((A.x, B.x, Cc.x, centre.x), (A.y, B.y, Cc.y, centre.y), (A.z, B.z, Cc.z, centre.z), (0, 0, 0, 1)))
        bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
        self._merge(bm, kind)

    def cbox(self, kind, x0, x1, y0, y1, z0, z1, bevel=.02, proud=0.0, **kw):
        """An axis box in C# coordinates, `proud` larger on every side."""
        x0, y0, z0 = x0 - proud, y0 - proud, z0 - proud
        x1, y1, z1 = x1 + proud, y1 + proud, z1 + proud
        centre = v((x0 + x1) * .5, (y0 + y1) * .5, (z0 + z1) * .5)
        self.obox(kind, centre, (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))),
                  (x1 - x0, z1 - z0, y1 - y0), bevel, **kw)

    def slab(self, kind, a, b, w, h, bevel=.02, proud=0.0, **kw):
        """A long piece from C# point a to b, `w` wide (level, across) and `h` high (square to it) - YardKit.Slab's frame
        (z1_rules.slab)."""
        A, B = v(*a), v(*b)
        d = B - A
        L = d.length
        d.normalize()
        side = Vector((0, 0, 1)).cross(d)
        side = side.normalized() if side.length > 1e-6 else Vector((1, 0, 0))
        upv = d.cross(side).normalized()
        self.obox(kind, (A + B) * .5, (d, side, upv), (L + 2 * proud, w + 2 * proud, h + 2 * proud), bevel, ulong=0, **kw)

    def slope_box(self, kind, frm, to, width, below, above, bevel=.02, proud=0.0, **kw):
        """CourseBuilder.SlopeBetween's box (C# points): the top line frm -> to, `width` across, `below` / `above` along its
        normal (Unity's LookRotation(d, up) frame)."""
        A, B = v(*frm), v(*to)
        d = B - A
        L = d.length
        d.normalize()
        right = Vector((0, 0, 1)).cross(d) * -1          # Unity's right = up x forward in a left-handed frame -> Blender
        right = right.normalized()
        nrm = right.cross(d).normalized() * -1
        if nrm.z < 0:
            nrm = -nrm
        centre = (A + B) * .5 + nrm * ((above - below) * .5)
        self.obox(kind, centre, (d, right, nrm), (L + 2 * proud, width + 2 * proud, above + below + 2 * proud), bevel,
                  ulong=0, **kw)

    def cyl(self, kind, a, b, r, segs=8, caps=True):
        """A round piece from C# point a to b."""
        self.cyl_b(kind, v(*a), v(*b), r, segs, caps)

    def cyl_b(self, kind, A, B, r, segs=8, caps=True):
        """A round piece from Blender point A to B."""
        d = B - A
        L = d.length
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=caps, segments=segs, radius1=r, radius2=r, depth=L)
        uv = bm.loops.layers.uv.verify()
        su, sv = TEX_M.get(kind, (1.0, 1.0))
        o = self.rng.uniform(0, 5)
        for f in bm.faces:
            for lp in f.loops:
                co = lp.vert.co
                lp[uv].uv = (co.z / su + o, math.atan2(co.y, co.x) * r / sv)
        q = Vector((0, 0, 1)).rotation_difference(d.normalized())
        m = Matrix.Translation((A + B) * .5) @ q.to_matrix().to_4x4()
        bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
        self._merge(bm, kind)

    def prism(self, kind, profile, z0, z1, proud=0.0, segment=0.0):
        """A closed prism: the C# (x, y) polygon `profile` (convex, any winding) from z0 to z1, `proud` out on every
        side; cut into closed pieces at most `segment` long (back-to-back caps inside: KnightStablesDressing's cover test
        sees surface within a few metres of every point of a long block)."""
        pts = [Vector((x, y)) for x, y in profile]
        if proud:
            pts = _offset(pts, proud)
            z0, z1 = z0 - proud, z1 + proud
        cuts = [z0]
        if segment > 0:
            n = max(1, int(math.ceil((z1 - z0) / segment)))
            cuts = [z0 + (z1 - z0) * i / n for i in range(n)]
        cuts.append(z1)
        su, sv = TEX_M.get(kind, (1.0, 1.0))
        for za, zb in zip(cuts[:-1], cuts[1:]):
            bm = bmesh.new()
            lo = [bm.verts.new(v(p.x, p.y, za)) for p in pts]
            hi = [bm.verts.new(v(p.x, p.y, zb)) for p in pts]
            n = len(pts)
            faces = [bm.faces.new(lo[::-1]), bm.faces.new(hi)]
            for i in range(n):
                j = (i + 1) % n
                faces.append(bm.faces.new((lo[i], lo[j], hi[j], hi[i])))
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            uv = bm.loops.layers.uv.verify()
            o = (self.rng.uniform(0, 5), self.rng.uniform(0, 5))
            for f in bm.faces:
                nrm = f.normal
                for lp in f.loops:
                    co = lp.vert.co
                    if abs(nrm.y) > .9:                    # the caps (Blender y = C# z)
                        lp[uv].uv = (co.x / su + o[0], co.z / sv + o[1])
                    else:                                  # along the prism: U along z, V round the profile
                        t = Vector((-nrm.z, nrm.x)) if abs(nrm.z) < .9 else Vector((1, 0))
                        lp[uv].uv = (co.y / su + o[0], (co.x * t.x + co.z * t.y) / sv + o[1])
            self._merge(bm, kind)

    def slates(self, items):
        """Single slates, all in one go (thousands per roof). Each item: (centre, a, b, c, w, d, t, cell, flip) - Blender
        centre of the slate's underside, unit a across it, b up the roof, c out of it; w x d its underside, t thick.
        A slab with its corners cut (the lower two more, KSX_1's rounded slates) whose top is SLATE's chamfer `e` in from
        the underside on every side; the back side under the next course is left open. The top shows atlas face `cell`
        (mirrored when flip) inside its band, the chamfers the band itself (the lighter worn edges)."""
        nx, ny = SLATE_CELLS
        m = SLATE_MARGIN
        bm = bmesh.new()
        uvl = bm.loops.layers.uv.verify()
        for centre, a, b, c, w, d, t, cell, flip in items:
            k1, k2, e = min(.055, w * .12), .035, min(.034, t * .42)
            ring = [(-w / 2 + k1, -d / 2), (w / 2 - k1, -d / 2), (w / 2, -d / 2 + k1), (w / 2, d / 2 - k2),
                    (w / 2 - k2, d / 2), (-w / 2 + k2, d / 2), (-w / 2, d / 2 - k2), (-w / 2, -d / 2 + k1)]
            top = _offset([Vector(p) for p in ring], -e)
            u0, v0 = (cell % nx) / nx, (cell // nx) / ny

            def uv(px, py, ww, dd, mm):
                U = mm + (1 - 2 * mm) * (px + ww / 2) / ww
                V = mm + (1 - 2 * mm) * (py + dd / 2) / dd
                return (u0 + (1 - U if flip else U) / nx, v0 + V / ny)

            lo = [bm.verts.new(centre + a * x + b * y) for x, y in ring]
            hi = [bm.verts.new(centre + a * p.x + b * p.y + c * t) for p in top]
            luv = [uv(x, y, w, d, 0.0) for x, y in ring]
            huv = [uv(p.x, p.y, w - 2 * e, d - 2 * e, m) for p in top]
            f = bm.faces.new(hi)
            for lp, q in zip(f.loops, huv):
                lp[uvl].uv = q
            # its underside too: past the boards (the verges, the eave) a slate is seen from below, and an open one showed
            # the sky through it (12-13, R1072, the user in Unity: "밑에서 보면 기와가 뚫려있어")
            f = bm.faces.new(lo[::-1])
            for lp, q in zip(f.loops, luv[::-1]):
                lp[uvl].uv = q
            for i in range(8):
                if i == 4:                                 # the back edge, under the next course
                    continue
                j = (i + 1) % 8
                f = bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
                for lp, q in zip(f.loops, (luv[i], luv[j], huv[j], huv[i])):
                    lp[uvl].uv = q
        self._merge(bm, 'z1_r1095_slate')

    def finish(self, collection=None):
        me = bpy.data.meshes.new(self.name)
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=1e-5)
        self.bm.to_mesh(me)
        self.bm.free()
        for k in self.kinds:
            me.materials.append(material(k))
        ob = bpy.data.objects.new(self.name, me)
        (collection or bpy.context.scene.collection).objects.link(ob)
        return ob


def _offset(pts, d):
    """A convex polygon moved out by d (every edge parallel, corners re-met)."""
    n = len(pts)
    area = sum(pts[i].x * pts[(i + 1) % n].y - pts[(i + 1) % n].x * pts[i].y for i in range(n))
    sgn = 1 if area > 0 else -1                         # counter-clockwise: the outside is on the right
    lines = []
    for i in range(n):
        a, b = pts[i], pts[(i + 1) % n]
        e = (b - a).normalized()
        out = Vector((e.y, -e.x)) * sgn
        lines.append((a + out * d, e))
    res = []
    for i in range(n):
        p1, e1 = lines[i - 1]
        p2, e2 = lines[i]
        den = e1.x * e2.y - e1.y * e2.x
        if abs(den) < 1e-9:
            res.append(p2)
            continue
        t = ((p2.x - p1.x) * e2.y - (p2.y - p1.y) * e2.x) / den
        res.append(p1 + e1 * t)
    return res


# ---------------------------------------------------------------- to Unity

S = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
R = Matrix(((-1, 0, 0, 0), (0, 1, 0, 0), (0, 0, -1, 0), (0, 0, 0, 1)))   # ks_unity_export.py: Unity turns the FBX half round


def unity_matrix(m):
    u = S @ m @ S @ R
    return [round(u[r][c], 5) for r in range(3) for c in range(4)]


def export(ob, asset):
    """`ob` (its mesh in the model's own frame, the object at the origin) to Resources/KnightStables/Models/Z1/<asset>/,
    with ks_unity_export.py's settings, its textures beside it."""
    folder = os.path.join(OUT_MODELS, asset)
    os.makedirs(folder, exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(folder, asset + '.fbx'), use_selection=True, object_types={'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_tspace=True,
                             add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False)
    names = {m.name + '.png' for m in ob.data.materials}
    for f in os.listdir(folder):                           # textures this asset no longer uses (and their .meta)
        if f.lower().endswith(('.png', '.png.meta')) and f.split('.png')[0] + '.png' not in names:
            os.remove(os.path.join(folder, f))
    for m in ob.data.materials:
        shutil.copyfile(tex_path(m.name), os.path.join(folder, m.name + '.png'))
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    print('r1095 export: Z1/%s  %d triangles, materials %s' % (asset, tris, [m.name for m in ob.data.materials]))
    return tris


def write_places(places):
    """places: {asset: [Blender world matrices]}. Replaces those assets' entries (and only those) in ks_Z1.json and in
    ks_dressing.json, re-read just before writing: the Z2 / Z3 sessions append to ks_dressing.json too."""
    keys = {'Z1/' + a for a in places}
    new = [{'m': 'Z1/' + a, 'x': unity_matrix(m)} for a, ms in places.items() for m in ms]
    with open(ZONE_JSON, encoding='utf-8') as f:
        zone = json.load(f)
    zone['places'] = [p for p in zone['places'] if p['m'] not in keys] + new
    counts = {}
    for p in zone['places']:
        counts[p['m']] = counts.get(p['m'], 0) + 1
    zone['counts'] = counts
    with open(ZONE_JSON, 'w', encoding='utf-8') as f:
        json.dump({'zone': zone.get('zone', 'Z1'), 'counts': counts, 'places': zone['places']}, f, indent=0)
    with open(DRESSING_JSON, encoding='utf-8') as f:
        dressing = json.load(f)
    before = len(dressing['places'])
    dressing['places'] = [p for p in dressing['places'] if p['m'] not in keys] + new
    with open(DRESSING_JSON, 'w', encoding='utf-8') as f:
        json.dump(dressing, f, separators=(',', ':'))
    print('r1095 places: %d new (%s); ks_dressing.json %d -> %d' % (len(new), sorted(keys), before, len(dressing['places'])))


# ---------------------------------------------------------------- shared shapes

def slate_roof(M, frm, to, width, below, expose=.50, course=.58, thick=.085, lift=.09, over=.08, eave_over=.10,
               slate=.62, gap=.028):
    """A slate roof over CourseBuilder.SlopeBetween(frm, to, width, below, 0)'s slab (C# points, either end high): boards
    round the slab, 1.5 cm proud (the slab is inside them), then courses of single slates from the eave up, as KSX_1:
    each about `slate` across (10 % either way) with a dark `gap` between, `course` deep along the slope, its foot lifted
    `lift` so the courses step, a little thicker or thinner and turned a degree or so each, every other course half a
    slate on. Returns the number of courses."""
    M.slope_box('z1_r1095_boards', frm, to, width, below, 0.0, bevel=.02, proud=PROUD)
    hi, lo = (frm, to) if frm[1] > to[1] else (to, frm)
    A, B = v(*hi), v(*lo)
    up = (A - B)
    L = up.length
    up.normalize()
    across = Vector((0, 0, 1)).cross(up).normalized()
    n = across.cross(up).normalized()
    if n.z < 0:
        n = -n
    if across.cross(up).dot(n) < 0:
        across = -across
    r = M.rng
    end = width * .5 + over
    items = []
    s, row = -eave_over, 0
    while True:
        s = min(s, L - course)
        p0 = B + up * s + n * (PROUD + lift)
        p1 = B + up * (s + course) + n * PROUD
        b = (p1 - p0)
        depth = b.length
        b.normalize()
        c = across.cross(b).normalized()
        mid = (p0 + p1) * .5
        x = -end - (row % 2) * slate * .5 - r.uniform(0, .12)
        while x < end:
            w = slate * r.uniform(.9, 1.1)
            a0, a1 = max(x, -end), min(x + w, end)
            x += w
            if a1 - a0 < .14:
                continue
            ww = a1 - a0 - gap
            turn = Matrix.Rotation(math.radians(r.uniform(-1.3, 1.3)), 3, c)
            items.append((mid + across * ((a0 + a1) * .5) + c * r.uniform(0, .012), turn @ across, turn @ b, c,
                          ww, depth * r.uniform(.96, 1.0), thick * r.uniform(.8, 1.2), r.randrange(8),
                          r.random() < .5))
        if s >= L - course - 1e-6:
            break
        s += expose
        row += 1
    M.slates(items)
    # The ends closed (12-13, R1072, the user: "밑에서 보면 기와가 뚫려있어"): the courses step up `lift` at their feet and
    # stand `over` past the boards at the verges and `eave_over` at the eave, so from below or the side one looked through
    # the wedge under each course. A barge board along each verge and a fascia under the eave, from the boards' underside to
    # over the slates' feet, on the boards' ends so the slates still overhang them (never lower than the boards: the slab the judgment uses is inside them).
    bot, top = -below - PROUD, PROUD + lift + thick * 1.25
    s0, s1 = -eave_over - .03, L + .01
    for side in (-1, 1):
        M.obox('z1_r1095_boards', B + up * ((s0 + s1) * .5) + n * ((bot + top) * .5) + across * (side * (width * .5 + PROUD + .025)),
               (across, up, n), (.05, s1 - s0, top - bot), bevel=.012)
    M.obox('z1_r1095_boards', B + up * (-PROUD - .025) + n * ((bot + PROUD + lift) * .5), (across, up, n),
           (width + 2 * PROUD + .1, .05, PROUD + lift - bot), bevel=.012)
    return row + 1


def plank_wall(M, length, height, thick, plank=.22, top_rail=True):
    """A wall of upright planks in its own frame: X along the wall (length), Y through it (thick), Z up from 0; the
    grey-box wall (length x thick x height) inside it. KSX_1's stall walls: dark planks (z1_simple_wood_in), each its own
    depth a centimetre either way and chamfered deep so the joints read, 2.5 cm proud of each face; a chunky honey top rail
    and, on stall walls (top_rail), a honey middle rail as the sheet's (the pit walls under the hatches get neither: a
    rail there would read as a foothold)."""
    n = max(1, round(length / plank))
    w = (length + 2 * PROUD) / n
    t = thick + 2 * PROUD + .05
    for i in range(n):
        x = -length * .5 - PROUD + (i + .5) * w
        h = height + PROUD - (.0 if top_rail else M.rng.uniform(0, .03))
        M.obox('z1_simple_wood_in', Vector((x, M.rng.uniform(-.008, .008), (h - PROUD) * .5)),
               (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))), (w, t + M.rng.uniform(-.012, .012), h + PROUD),
               bevel=.03, ulong=2)
    if top_rail:
        M.obox('z1_simple_wood', Vector((0, 0, height + PROUD - .05)),
               (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))), (length + 2 * PROUD + .02, t + .03, .12),
               bevel=.015, ulong=0)
        M.obox('z1_simple_wood', Vector((0, 0, height * .42)),
               (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))), (length + 2 * PROUD, t + .02, .12),
               bevel=.015, ulong=0)


def iron_plate(M, centre, out, up, size=.24, thick=.03, bolts=2):
    """KSX_1 / KSX_2's joint plate: a square iron plate on a timber face (Blender point `centre` on the face, unit `out`
    away from it, `up` along it), `bolts` round bolt heads on it, all standing proud of the face."""
    out, up = out.normalized(), up.normalized()
    side = up.cross(out).normalized()
    M.obox('z1_simple_iron', centre + out * (thick * .5), (side, up, out), (size, size, thick), bevel=.008)
    spots = [(0, 0)] if bolts == 1 else [(0, size * .26), (0, -size * .26)] if bolts == 2 else \
        [(sx * size * .28, sy * size * .28) for sx in (-1, 1) for sy in (-1, 1)]
    for a, b in spots:
        p = centre + side * a + up * b + out * thick
        M.cyl_b('z1_simple_iron', p, p + out * .03, .032, segs=6)


def bale_skin(M, origin, u, v, n, lu, lv, out=.09, bale=1.1, high=.55, depth=.36, inside=None, spread=.025, bevel=.07, strands=12, detail=True):
    """Bales laid over a flat face of a hay stack (KSX_2's loft): the face's corner `origin` (Blender), unit `u` along it
    (lu long), unit `v` across it (lv), `n` out of it. Rows of bales `high` across v, each about `bale` long along u
    (running bond, a little uneven), standing `out` proud of the face and `depth` deep into it. inside(a, b) -> bool keeps
    only the bales whose centre is in the face (a cut stack's end). Rows are cut to the face's edges."""
    r = M.rng
    rows = max(1, round(lv / high))
    hh = lv / rows
    for j in range(rows):
        a = -r.uniform(0, bale) * (j % 2 + .5)
        while a < lu:
            L = bale * r.uniform(.85, 1.15)
            a0, a1 = max(a, 0.0), min(a + L, lu)
            a += L
            if a1 - a0 < .3:
                continue
            ca, cb = (a0 + a1) * .5, (j + .5) * hh
            if inside and not inside(ca, cb):
                continue
            o = out + r.uniform(-spread, spread)
            c = origin + u * ca + v * cb + n * (o - depth * .5)
            straw_bale(M, c, (u, v, n), ((a1 - a0) - .03, hh - .03, depth), R=bevel, back=False, bottom=False,
                       strands=strands, detail=detail)


def straw_bale(M, centre, axes, size, R=.07, bulge=.03, strands=16, back=True, bottom=True, kind='z1_simple_hay',
               end='z1_r1095_straw_end', detail=True, twine='z1_r1095_twine'):
    """A small square straw bale as KSX_2 (12-13, the user: "건초 모델링도 사실적으로"; fourth pass, the user in Unity:
    "계단 건초를 더 사실 적으로 묘사해줘"): a box `size` (length along axes[0], height along axes[1], depth along axes[2]) at
    Blender point `centre`, its edges rounded R, its long faces bulging `bulge` in the middle, lumpy (each bale its own
    centimetre or so of swell and hollow), pinched by two tied twines a quarter in from each end, the cut ends in their
    own straw-ends texture (`end`), loose straws bent out of the top's edges and the ends and lying across the top.
    back / bottom False leave out the face into a stack or on the course below (never seen).
    detail: 0 / False flat faces, no straws (stack tops never seen close); 1 / True the loft's faces; 2 a single bale
    (A01: the stair, the landing, the loose columns)."""
    r = M.rng
    lvl = 2 if detail == 2 else (1 if detail else 0)
    h = [s_ * .5 for s_ in size]
    R = min(R, .45 * min(h))
    cord, cw = .5, .045 / h[0]                                 # the twines at +-cord of the half length, their groove

    def steps(hh, k, extra=()):
        a0 = -1 + R / hh
        return sorted(set([-1.0, 1.0] + [round(a0 + 2 * (1 - R / hh) * q / k, 5) for q in range(k + 1)] +
                          [round(e, 5) for e in extra]))
    if lvl == 0:
        ts = [[-1, -1 + R / hh, 1 - R / hh, 1] for hh in h]
        strands = 0
    else:
        nl, nc = (10, 4) if lvl == 2 else (6, 2)
        ts = [steps(h[0], nl, (-cord - cw, -cord, -cord + cw, cord - cw, cord, cord + cw)), steps(h[1], nc), steps(h[2], nc)]
    sides, ends = bmesh.new(), bmesh.new()
    uvs, uve = sides.loops.layers.uv.verify(), ends.loops.layers.uv.verify()
    off = (r.uniform(0, 7), r.uniform(0, 7))
    lift = [r.uniform(-.012, .012) for _ in range(4)]          # each corner of the top a little up or down
    ph = [r.uniform(0, 6.3) for _ in range(5)]
    amp = (.013 if lvl == 2 else .009) if lvl else 0.0
    pinch = .016 if lvl else 0.0

    def lump(q):
        return amp * (math.sin(q[0] * 7.1 + ph[0]) * math.sin(q[1] * 9.3 + ph[1]) * .6
                      + math.sin(q[2] * 8.7 + ph[2] + q[0] * 3.1) * .5
                      + math.sin((q[0] + q[1]) * 17 + ph[3]) * math.sin(q[2] * 15 + ph[4]) * .35)

    def point2(p):
        q = [p[i] * h[i] for i in range(3)]
        inner = [max(-(h[i] - R), min(h[i] - R, q[i])) for i in range(3)]
        d = Vector([q[i] - inner[i] for i in range(3)])
        nrm = d.normalized() if d.length > 1e-9 else Vector((0, 1, 0))
        if d.length > 1e-9:
            d = d.normalized() * R
        q = [inner[i] + d[i] for i in range(3)]
        for i in (1, 2):                                       # the long faces bulge, the ends less
            j, k = [a for a in range(3) if a != i]
            q[i] += math.copysign(1, p[i]) * bulge * max(0.0, 1 - p[j] ** 2) * max(0.0, 1 - p[k] ** 2) * abs(p[i]) ** 4
        q[0] += math.copysign(1, p[0]) * bulge * .4 * max(0.0, 1 - p[1] ** 2) * max(0.0, 1 - p[2] ** 2) * abs(p[0]) ** 4
        if p[1] > 0:
            q[1] += lift[(p[0] > 0) + 2 * (p[2] > 0)] * (p[1] + 1) * .5
        base = Vector(q)
        if pinch:                                              # the twines pull the long faces in
            g = max(math.exp(-((p[0] - cord) / (cw * 1.2)) ** 2), math.exp(-((p[0] + cord) / (cw * 1.2)) ** 2))
            across = Vector((0, nrm[1], nrm[2]))
            if across.length > 1e-9:
                base -= across.normalized() * pinch * g
        return base + nrm * lump(q), nrm

    def point(p):
        return point2(p)[0]
    for i in range(3):
        j, k = (i + 1) % 3, (i + 2) % 3
        for s in (-1, 1):
            if (i == 2 and s < 0 and not back) or (i == 1 and s < 0 and not bottom):
                continue
            bm, uv = (ends, uve) if i == 0 else (sides, uvs)
            grid = {}
            for a, ta in enumerate(ts[j]):
                for b, tb in enumerate(ts[k]):
                    p = [0.0, 0.0, 0.0]
                    p[i], p[j], p[k] = s, ta, tb
                    grid[a, b] = (bm.verts.new(point(p)), p)
            for a in range(len(ts[j]) - 1):
                for b in range(len(ts[k]) - 1):
                    quad = [grid[a, b], grid[a + 1, b], grid[a + 1, b + 1], grid[a, b + 1]]
                    if s < 0:
                        quad.reverse()
                    f = bm.faces.new([g[0] for g in quad])
                    for lp, (vv, p) in zip(f.loops, quad):
                        co = vv.co
                        if i == 0:                             # the ends: straw ends across
                            lp[uv].uv = (co[2] + off[0], co[1] + off[1])
                        else:                                  # the long faces: straw along the bale
                            other = 2 if i == 1 else 1
                            lp[uv].uv = (co[0] + off[0], co[other] + off[1])
    # The two twines: a flat cord round the bale in each groove, over the faces that are drawn.
    cords = bmesh.new()
    uvc = cords.loops.layers.uv.verify()
    if lvl:
        per = [((1, t), True) for t in ts[2]]                                     # top, back to front
        per += [((t, 1), True) for t in reversed(ts[1][:-1])]                     # front, top to bottom
        per += [((-1, t), bottom) for t in reversed(ts[2][:-1])]                  # bottom, front to back
        per += [((t, -1), back) for t in ts[1][1:]]                               # back, bottom to top
        ww = .009 / h[0]
        for c0 in (-cord, cord):
            ring = []
            for (p1, p2), shown in per:
                pts = []
                for e in (-ww, ww):
                    P, nrm = point2([c0 + e, p1, p2])
                    pts.append(cords.verts.new(P + nrm * .007))
                ring.append((pts, shown))
            dist = 0.0
            for (pa, sa), (pb, sb) in zip(ring, ring[1:]):
                if not (sa and sb):
                    continue
                seg = (pb[0].co - pa[0].co).length
                f = cords.faces.new((pa[0], pb[0], pb[1], pa[1]))
                for lp, uvv in zip(f.loops, ((dist, 0), (dist + seg, 0), (dist + seg, .02), (dist, .02))):
                    lp[uvc].uv = uvv
                dist += seg
    # Loose straws: thin bent three-sided straws out of the top's edges and the ends, most leaning out and down.
    long_ = (.07, .22) if lvl == 2 else (.06, .16)
    for _ in range(strands):
        if r.random() < .55:
            px, pz = r.uniform(-.95, .95), r.choice((-1, 1)) * r.uniform(.6, 1.0)
            if not back and pz < 0:
                pz = -pz
            base = point([px, 1, pz]) - Vector((0, R * .3, 0))
            d = Vector((r.uniform(-.6, .6), r.uniform(-.1, .5), math.copysign(1, pz) * r.uniform(.4, 1)))
        else:
            sx = r.choice((-1, 1))
            base = point([sx, r.uniform(-.6, .9), r.uniform(-.8, .9)]) - Vector((sx * R * .3, 0, 0))
            d = Vector((sx, r.uniform(-.5, .4), r.uniform(-.5, .5)))
        d.normalize()
        L = r.uniform(*long_)
        mid = base + d * L * .5
        d2 = (d + Vector((r.uniform(-.4, .4), -r.uniform(.1, .6), r.uniform(-.4, .4)))).normalized()
        tip = mid + d2 * L * .5
        a = d.orthogonal().normalized() * .006
        b = d.cross(a).normalized() * .006
        vs = [sides.verts.new(base + a), sides.verts.new(base - a * .5 + b * .87), sides.verts.new(base - a * .5 - b * .87)]
        ms = [sides.verts.new(mid + (vv.co - base) * .6) for vv in vs]
        t = sides.verts.new(tip)
        u0 = r.uniform(0, 7)
        for x, y in ((0, 1), (1, 2), (2, 0)):
            f = sides.faces.new((vs[x], vs[y], ms[y], ms[x]))
            for lp, uv in zip(f.loops, ((u0, 0), (u0 + .02, 0), (u0 + .02, .08), (u0, .08))):
                lp[uvs].uv = uv
            f = sides.faces.new((ms[x], ms[y], t))
            for lp, uv in zip(f.loops, ((u0, .08), (u0 + .02, .08), (u0 + .01, .16))):
                lp[uvs].uv = uv
    # Straws lying across the top (a single bale seen from above: the stair's treads).
    for _ in range(strands // 2 if lvl == 2 else 0):
        c = point([r.uniform(-.85, .85), 1, r.uniform(-.85, .85)]) + Vector((0, .004, 0))
        ang = r.gauss(0, .5)
        d = Vector((math.cos(ang), 0, math.sin(ang))) * r.uniform(.05, .12)
        wv = Vector((-d.z, 0, d.x)).normalized() * .007
        q = [sides.verts.new(c - d - wv), sides.verts.new(c - d + wv), sides.verts.new(c + d + wv), sides.verts.new(c + d - wv)]
        q[2].co.y += r.uniform(0, .02)
        q[3].co.y = q[2].co.y
        f = sides.faces.new(q)
        f.normal_update()
        if f.normal.y < 0:
            f.normal_flip()
        u0 = r.uniform(0, 7)
        for lp, uv in zip(f.loops, ((u0, 0), (u0, .02), (u0 + .15, .02), (u0 + .15, 0))):
            lp[uvs].uv = uv
    A, B, Cc = axes
    if A.cross(B).dot(Cc) < 0:
        B = -B
    m = Matrix(((A.x, B.x, Cc.x, centre.x), (A.y, B.y, Cc.y, centre.y), (A.z, B.z, Cc.z, centre.z), (0, 0, 0, 1)))
    for bm, k in ((sides, kind), (ends, end), (cords, twine)):
        if not bm.faces:
            bm.free()
            continue
        bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
        bm.normal_update()
        M._merge(bm, k)
