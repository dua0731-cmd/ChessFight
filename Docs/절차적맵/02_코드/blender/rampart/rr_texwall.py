"""Long walls: the form by rule, the stone surface from a free stylized material set on it in tiles (2026-12-03).

JY 2026-12-03: "제일 중요한 건 저 벽 시험때만큼의 벽 퀄리티가 나와야하고, 표면에 벽돌 패턴이 이상하거나 이어진 부분에 금이 보이거나 그런거
없이 자연스러웠으면 좋겠어", then "무료 애셋들을 찾아보고 적용하거나, 그걸 분석해서 참고해도 될 거 같아".

The stone is not mine: it is a seamless sculpted stone-wall material from FreeStylized.com (free for commercial use,
attribution not required; C:/cf-art/free/freestylized). What the rules here do:
  analyse(tex)      reads the material's height map once: where its bed joints and upright joints lie, so every stone of the
                    tile is known (centre, size). Writes a "stone map" (offset from every pixel to its stone's centre).
  tile_mesh(...)    one wall tile as real relief: a grid pushed in and out by the material's own height map. Tiles are
                    seamless, so a wall is the same mesh set side by side (shared, light) and no line shows between tiles.
  material(tex)     our stone tone (the wall-test modules' own, measured) under the material's own painted variation,
                    joints darkened by its occlusion map, its normal map kept exact, and a tone step per STONE that never
                    repeats along the wall (the stone's place in the world is the seed), so the tile does not read as a tile.
  build(...)        a run of wall from p to q up to a height: tiles cut on a bed joint at the top, the ends cut where a
                    tower or pier stands.
"""
import math
import os

import bmesh  # noqa: F401
import bpy
import numpy as np
from mathutils import Vector

FREE = 'C:/cf-art/free/freestylized/'
DERIVED = 'C:/cf-art/gen/rampart/texwall/'
STONE = (0.6845, 0.5105, 0.3605)       # the wall-test modules' albedo after their tone step (linear; modkit log, hsv .077 .473 .685)
COURSE_M = 2.0 / 3.0                   # a course of stone is two thirds of a metre: 9 courses to the 6 m walk, 21 to the 14 m one
JOINT_DEPTH = 0.070                    # how far the joints lie behind the stone faces (metres)
SHOULDER = (0.012, 0.022)              # metres: joints widened by this much, stone edges rounded over this much (as on the Tripo stones)
_cache = {}


def say(*a):
    print('TEXWALL', *a)


def _path(tex, kind):
    return '%s%s/%s_2k/%s_%s_2k.png' % (FREE, tex, tex, tex, kind)


def _image(path, space):
    img = bpy.data.images.load(path, check_existing=True)
    if img.colorspace_settings.name != space:
        img.colorspace_settings.name = space
        img.reload()
    return img


def _pixels(img):
    w, h = img.size
    ch = img.channels
    a = np.empty(w * h * ch, dtype=np.float32)
    img.pixels.foreach_get(a)
    a = a.reshape(h, w, ch)                         # row 0 is the bottom of the picture (v = 0)
    if ch < 3:
        a = np.repeat(a[:, :, :1], 4, axis=2)
    return a


def _blur(a, sigma):
    """Gaussian blur of a tile that repeats (so the tile still joins itself)."""
    fy = np.fft.fftfreq(a.shape[0])[:, None]
    fx = np.fft.rfftfreq(a.shape[1])[None, :]
    g = np.exp(-2.0 * (np.pi ** 2) * (sigma ** 2) * (fx ** 2 + fy ** 2))
    return np.fft.irfft2(np.fft.rfft2(a) * g, s=a.shape)


def _erode(a, r):
    """Smallest value within r pixels (square), on a tile that repeats."""
    out = a
    for ax in (0, 1):
        acc = out.copy()
        for k in range(1, r + 1):
            acc = np.minimum(acc, np.minimum(np.roll(out, k, ax), np.roll(out, -k, ax)))
        out = acc
    return out


def _float_image(name, arr, path=None):
    h, w = arr.shape[:2]
    img = bpy.data.images.new(name, w, h, alpha=True, float_buffer=True, is_data=True)
    px = np.ones((h, w, 4), np.float32)
    px[:, :, :3] = arr if arr.ndim == 3 else arr[:, :, None]
    img.pixels.foreach_set(px.ravel())
    if path:
        img.filepath_raw = path
        img.file_format = 'OPEN_EXR'
        img.save()
    img.pack()
    return img


def _dips(sig, min_gap, depth=0.35):
    """Where a circular signal dips (joints): local minima well below the median, no two closer than min_gap."""
    n = len(sig)
    s = (np.roll(sig, 1) + sig + np.roll(sig, -1)) / 3.0
    med, lo = float(np.median(s)), float(s.min())
    thr = med - depth * (med - lo)
    cand = [i for i in range(n) if s[i] < thr and s[i] <= s[(i - 1) % n] and s[i] <= s[(i + 1) % n]]
    out = []
    for i in sorted(cand, key=lambda i: s[i]):
        if all(min((i - j) % n, (j - i) % n) >= min_gap for j in out):
            out.append(i)
    return sorted(out)


def analyse(tex, n=512, n_map=1024, course_m=None, chunky=True):
    """Joints and stones of one material tile, from its height map. Returns a dict and writes the stone map.
    chunky: the stones' edges are rounded wider and the joints opened a little (SHOULDER), so the relief is as bold as
    on the wall-test stones; the stones themselves, their layout and their surface stay the material's own."""
    course_m = course_m or COURSE_M
    if tex in _cache:
        return _cache[tex]
    h = _pixels(_image(_path(tex, 'height'), 'Non-Color'))[:, :, 0].astype(np.float64)
    size = h.shape[0]
    f = size // n
    hm = h.reshape(n, f, n, f).mean((1, 3))
    sig, src = hm, 'height'
    beds = _dips(sig.mean(1), n // 14)
    if len(beds) < 5:                               # joints that are steps, not grooves: read them from the occlusion map
        ao = _pixels(_image(_path(tex, 'ambient_occlusion'), 'Non-Color'))[:, :, 0].astype(np.float64)
        sig, src = ao.reshape(n, f, n, f).mean((1, 3)), 'occlusion'
        beds = _dips(sig.mean(1), n // 14)
    bands = []                                      # (row0, row1 (may exceed n: the band wraps), [upright joints], ...)
    stones = []
    for b, r0 in enumerate(beds):
        r1 = beds[(b + 1) % len(beds)]
        if r1 <= r0:
            r1 += n
        rows = np.arange(r0 + 2, r1 - 1) % n
        ups = _dips(sig[rows, :].mean(0), n // 10, depth=0.30) or [0]
        bands.append((r0, r1, ups))
        for k, c0 in enumerate(ups):
            c1 = ups[(k + 1) % len(ups)]
            if c1 <= c0:
                c1 += n
            stones.append(dict(band=b, u=((c0 + c1) / 2.0 + 0.5) / n, v=((r0 + r1) / 2.0 + 0.5) / n,
                               w=(c1 - c0) / n, h=(r1 - r0) / n))
    # the stone map: for every pixel, the way to its stone's centre (tile units) and a number of its own
    m = n_map
    sc = m / n
    du = np.zeros((m, m), np.float32)
    dv = np.zeros((m, m), np.float32)
    rnd = np.zeros((m, m), np.float32)
    rng = np.random.default_rng(11)
    cols = (np.arange(m) + 0.5) / m
    idx = 0
    for b, (r0, r1, ups) in enumerate(bands):
        rr = np.arange(int(round(r0 * sc)), int(round(r1 * sc)))
        vv = (rr + 0.5) / m                           # unwrapped v of these rows
        vc = ((r0 + r1) / 2.0 + 0.5) / n
        for k, c0 in enumerate(ups):
            c1 = ups[(k + 1) % len(ups)]
            if c1 <= c0:
                c1 += n
            cc = np.arange(int(round(c0 * sc)), int(round(c1 * sc)))
            uc = ((c0 + c1) / 2.0 + 0.5) / n
            uu = (cc + 0.5) / m
            R, Cc = np.meshgrid(rr % m, cc % m, indexing='ij')
            du[R, Cc] = (uc - uu)[None, :]
            dv[R, Cc] = (vc - vv)[:, None]
            rnd[R, Cc] = rng.random()
            idx += 1
    os.makedirs(DERIVED, exist_ok=True)
    img = bpy.data.images.new('RR_stonemap_' + tex, m, m, alpha=True, float_buffer=True, is_data=True)
    px = np.stack([du, dv, rnd, np.ones_like(du)], axis=-1)
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw = DERIVED + tex + '_stonemap.exr'
    img.file_format = 'OPEN_EXR'
    img.save()
    img.pack()
    # what a stone face and a joint floor read on the height map, for the relief's depth
    face = float(np.percentile(hm, 62))
    floor = float(np.percentile(hm, 1.5))
    tile_m = len(beds) * course_m
    px_m = tile_m / size
    hn = np.maximum((h - floor) / max(1e-6, face - floor), 0.0)        # 0 = joint floor, 1 = face level, above 1 = a stone standing proud
    normal_img = ao_img = None
    ao_mean = None
    if chunky and src == 'height':
        r = max(1, int(round(SHOULDER[0] / px_m)))
        env = np.clip(_blur(_erode((hn > 0.45).astype(np.float64), r), SHOULDER[1] / px_m), 0.0, 1.0) ** 1.3
        hn = hn * env                                                  # faces keep their own surface, edges roll off into wider joints
        z = hn * JOINT_DEPTH
        nx = -(np.roll(z, -1, 1) - np.roll(z, 1, 1)) / (2.0 * px_m)
        ny = -(np.roll(z, -1, 0) - np.roll(z, 1, 0)) / (2.0 * px_m)
        an = _pixels(_image(_path(tex, 'normal_gl'), 'Non-Color'))[:, :, :2].astype(np.float64) * 2.0 - 1.0
        nx += an[:, :, 0] - _blur(an[:, :, 0], 4.0)                    # the material's own fine marks (chips, scratches) stay
        ny += an[:, :, 1] - _blur(an[:, :, 1], 4.0)
        nz = 1.0 / np.sqrt(1.0 + nx * nx + ny * ny)
        normal_img = _float_image('RR_normal_' + tex, (np.stack([nx * nz, ny * nz, nz], -1) * 0.5 + 0.5).astype(np.float32),
                                  DERIVED + tex + '_normal.exr')
        t = np.clip(hn / 0.5, 0.0, 1.0)
        ao = _blur(t * t * (3.0 - 2.0 * t), 1.5)                       # dark only in the bottom of a joint; the rounded edges stay in the light
        ao_img = _float_image('RR_ao_' + tex, ao.astype(np.float32))
        ao_mean = float(ao.mean())
        h, face, floor = hn, 1.0, 0.0
    col = _pixels(_image(_path(tex, 'color'), 'sRGB'))[:, :, :3].astype(np.float64)
    lin = np.where(col <= 0.04045, col / 12.92, ((col + 0.055) / 1.055) ** 2.4)
    rough = float(_pixels(_image(_path(tex, 'roughness'), 'Non-Color'))[:, :, 0].mean())
    if ao_mean is None:
        ao_mean = float(_pixels(_image(_path(tex, 'ambient_occlusion'), 'Non-Color'))[:, :, 0].mean())
    info = dict(tex=tex, n=n, beds=[(r + 0.5) / n for r in beds], bands=bands, stones=stones, face=face, floor=floor,
                tile_m=tile_m, joints_from=src, ao_mean=ao_mean, normal_img=normal_img, ao_img=ao_img,
                height=h, mean_lin=lin.reshape(-1, 3).mean(0).tolist(), rough=rough, stonemap=img)
    _cache[tex] = info
    say('%s (joints read from %s): %d courses (bed joints at v %s), stones per course %s, %d stones; height face %.3f joint %.3f; mean colour %s' % (
        tex, src, len(beds), ' '.join('%.3f' % v for v in info['beds']), [len(b[2]) for b in bands], len(stones), face, floor,
        ' '.join('%.3f' % c for c in info['mean_lin'])))
    return info


def tile_mesh(tex, u0=0.0, u1=1.0, v0=0.0, v1=1.0, n=512, tile_m=None, depth=JOINT_DEPTH):
    """One tile (or a part of it) as relief: x = u * tile, z = v * tile, the stone faces on y = 0, joints behind (+y)."""
    info = analyse(tex)
    tile_m = tile_m or info['tile_m']
    key = (tex, round(u0, 4), round(u1, 4), round(v0, 4), round(v1, 4), n, tile_m)
    if key in _cache:
        return _cache[key]
    h = info['height']
    size = h.shape[0]
    f = size // n
    # heights on the (n + 1) x (n + 1) vertex lattice: the mean of the block round each vertex, wrapped (edges meet exactly)
    hw = np.roll(np.roll(h, f // 2, 0), f // 2, 1).reshape(n, f, n, f).mean((1, 3))
    hv = np.concatenate([hw, hw[:1, :]], 0)
    hv = np.concatenate([hv, hv[:, :1]], 1)
    i0, i1 = int(round(u0 * n)), int(round(u1 * n))
    j0, j1 = int(round(v0 * n)), int(round(v1 * n))
    sub = hv[j0:j1 + 1, i0:i1 + 1]
    nu, nv = i1 - i0, j1 - j0
    us = np.arange(i0, i1 + 1) / n
    vs = np.arange(j0, j1 + 1) / n
    U, V = np.meshgrid(us, vs)
    y = -(sub - info['face']) / max(1e-6, info['face'] - info['floor']) * depth
    co = np.stack([U * tile_m, y, V * tile_m], -1).reshape(-1, 3)
    a = (np.arange(nv)[:, None] * (nu + 1) + np.arange(nu)[None, :]).ravel()
    faces = np.stack([a, a + 1, a + nu + 2, a + nu + 1], 1)          # counter-clockwise seen from -y
    me = bpy.data.meshes.new('RR_tile_%s_%d' % (tex, len(_cache)))
    me.from_pydata(co.tolist(), [], faces.tolist())
    me.polygons.foreach_set('use_smooth', np.ones(len(faces), bool))
    uvl = me.uv_layers.new(name='UVMap')
    uv = np.stack([U.ravel(), V.ravel()], 1)[faces.ravel()]
    uvl.data.foreach_set('uv', uv.ravel())
    me.update()
    me.validate()
    _cache[key] = me
    return me


# ---------------------------------------------------------------------------------------------------- the material
class _N:
    def __init__(self, nt):
        self.nt = nt

    def node(self, kind, **props):
        n = self.nt.nodes.new(kind)
        for k, v in props.items():
            setattr(n, k, v)
        return n

    def put(self, sock, val):
        if isinstance(val, bpy.types.NodeSocket):
            self.nt.links.new(val, sock)
        elif val is not None:
            sock.default_value = val

    def math(self, op, a, b=None, c=None, clamp=False):
        n = self.node('ShaderNodeMath', operation=op, use_clamp=clamp)
        for s, v in zip(n.inputs, (a, b, c)):
            self.put(s, v)
        return n.outputs[0]

    def vmath(self, op, a, b=None, scale=None):
        n = self.node('ShaderNodeVectorMath', operation=op)
        self.put(n.inputs[0], a)
        if b is not None:
            self.put(n.inputs[1], b)
        if scale is not None:
            self.put(n.inputs['Scale'], scale)
        return n.outputs['Value'] if op in ('LENGTH', 'DOT_PRODUCT') else n.outputs['Vector']

    def xyz(self, x, y, z):
        n = self.node('ShaderNodeCombineXYZ')
        for s, v in zip('XYZ', (x, y, z)):
            self.put(n.inputs[s], v)
        return n.outputs[0]

    def sep(self, v):
        n = self.node('ShaderNodeSeparateXYZ')
        self.put(n.inputs['Vector'], v)
        return n.outputs

    def tex(self, img, vec, interp='Cubic'):
        n = self.node('ShaderNodeTexImage', image=img, interpolation=interp)
        self.put(n.inputs['Vector'], vec)
        return n.outputs['Color']

    def mix(self, fac, a, b, kind='RGBA', blend='MIX'):
        n = self.node('ShaderNodeMix', data_type=kind)
        if kind == 'RGBA':
            n.blend_type = blend
        self.put(n.inputs['Factor'], fac)
        self.put(n.inputs['A' if kind != 'RGBA' else 6], a)
        self.put(n.inputs['B' if kind != 'RGBA' else 7], b)
        return n.outputs['Result' if kind != 'RGBA' else 2]


def material(tex, tile_m=None, paint=0.30, joints=0.75, tone=0.05, step=0.07, rough=0.68, paint_layer=None, stone=STONE, hue_keep=0.5):
    """The wall's stone: see the module text. paint_layer: (tex_dir, tile_m, tint, normal, rough) for paintlayer.add_layer."""
    info = analyse(tex)
    tile_m = tile_m or info['tile_m']
    key = ('mat', tex, tile_m, tuple(round(c, 4) for c in stone), bool(paint_layer), paint, hue_keep)
    if key in _cache:
        return _cache[key]
    mat = bpy.data.materials.new('RR_stone_' + tex)
    mat.use_nodes = True
    nt = mat.node_tree
    N = _N(nt)
    bsdf = nt.nodes['Principled BSDF']
    uv = N.node('ShaderNodeTexCoord').outputs['UV']
    colour = N.tex(_image(_path(tex, 'color'), 'sRGB'), uv)
    normal = N.tex(info['normal_img'] or _image(_path(tex, 'normal_gl'), 'Non-Color'), uv)
    occl = N.tex(info['ao_img'] or _image(_path(tex, 'ambient_occlusion'), 'Non-Color'), uv)
    rgh = N.tex(_image(_path(tex, 'roughness'), 'Non-Color'), uv)
    smap = N.tex(info['stonemap'], uv, interp='Closest')
    # this pixel's stone: its centre in the world (depth dropped), snapped, as the seed of the stone's own tone
    geo = N.node('ShaderNodeNewGeometry')
    vt = N.node('ShaderNodeVectorTransform', vector_type='POINT', convert_from='WORLD', convert_to='OBJECT')
    N.put(vt.inputs['Vector'], geo.outputs['Position'])
    px, py, pz = N.sep(vt.outputs[0])
    sr, sg, sb = N.sep(smap)
    centre = N.xyz(N.math('ADD', px, N.math('MULTIPLY', sr, tile_m)), 0.0, N.math('ADD', pz, N.math('MULTIPLY', sg, tile_m)))
    vw = N.node('ShaderNodeVectorTransform', vector_type='POINT', convert_from='OBJECT', convert_to='WORLD')
    N.put(vw.inputs['Vector'], centre)
    snap = N.vmath('SNAP', N.vmath('ADD', vw.outputs[0], (0.0131, 0.0173, 0.0117)), (0.06, 0.06, 0.06))
    wn = N.node('ShaderNodeTexWhiteNoise', noise_dimensions='3D')
    N.put(wn.inputs['Vector'], snap)
    r1, r2, r3 = N.sep(wn.outputs['Color'])
    # tone: a little per stone, and now and then a stone a step darker or paler (the measure sheets' tone steps)
    val = N.math('ADD', 1.0, N.math('MULTIPLY', N.math('SUBTRACT', r1, 0.5), 2.0 * tone))
    val = N.math('MULTIPLY', val, N.math('SUBTRACT', 1.0, N.math('MULTIPLY', N.math('GREATER_THAN', r2, 0.88), step)))
    val = N.math('MULTIPLY', val, N.math('ADD', 1.0, N.math('MULTIPLY', N.math('LESS_THAN', r2, 0.10), step * 0.6)))
    sat = N.math('SUBTRACT', 1.0, N.math('MULTIPLY', N.math('ADD', N.math('GREATER_THAN', r2, 0.88), N.math('LESS_THAN', r2, 0.10)), 0.14))
    hue = N.math('ADD', 0.5, N.math('MULTIPLY', N.math('SUBTRACT', r3, 0.5), 0.014))
    # the material's own painted variation, relative to its mean, laid over our stone tone
    rel = N.vmath('DIVIDE', colour, tuple(max(1e-4, c) for c in info['mean_lin']))
    bw = N.node('ShaderNodeRGBToBW')
    N.put(bw.inputs['Color'], rel)
    rel = N.mix(hue_keep, N.xyz(bw.outputs['Val'], bw.outputs['Val'], bw.outputs['Val']), rel)     # its colour patches, at half their hue
    rel = N.mix(paint, (1.0, 1.0, 1.0, 1.0), rel)
    # the occlusion map darkens the joints; the faces keep the stone tone (the mean stays where it was)
    lift = 1.0 / max(0.5, 1.0 - joints + info['ao_mean'] * joints)
    base = N.vmath('MULTIPLY', rel, tuple(c * lift for c in stone))
    hs = N.node('ShaderNodeHueSaturation')
    N.put(hs.inputs['Hue'], hue)
    N.put(hs.inputs['Saturation'], sat)
    N.put(hs.inputs['Value'], val)
    N.put(hs.inputs['Color'], base)
    # joints: darker and a little warmer where the occlusion map is dark
    ao = N.math('ADD', 1.0 - joints, N.math('MULTIPLY', occl, joints))
    j = N.node('ShaderNodeHueSaturation')
    N.put(j.inputs['Saturation'], N.math('ADD', 1.0, N.math('MULTIPLY', N.math('SUBTRACT', 1.0, occl), 0.35)))
    N.put(j.inputs['Value'], ao)
    N.put(j.inputs['Color'], hs.outputs['Color'])
    nt.links.new(j.outputs['Color'], bsdf.inputs['Base Color'])
    N.put(bsdf.inputs['Roughness'], N.math('ADD', rough, N.math('MULTIPLY', N.math('SUBTRACT', rgh, info['rough']), 0.4), clamp=True))
    # the material's own normal map, exact: read against the flat wall face (not the relief, which would count it twice)
    nx, ny, nz = N.sep(N.vmath('SUBTRACT', N.vmath('SCALE', normal, scale=2.0), (1.0, 1.0, 1.0)))
    n_obj = N.vmath('NORMALIZE', N.xyz(nx, N.math('MULTIPLY', nz, -1.0), ny))
    nw = N.node('ShaderNodeVectorTransform', vector_type='NORMAL', convert_from='OBJECT', convert_to='WORLD')
    N.put(nw.inputs['Vector'], n_obj)
    nt.links.new(nw.outputs[0], bsdf.inputs['Normal'])
    if paint_layer:
        import paintlayer as PL
        d, tm, ti, no, ro = paint_layer             # tm: how many paint tiles across one wall tile (whole number: no break between tiles)
        PL.add_layer(mat, d, tile_m=tile_m / tm, tint=ti, normal=no, rough=ro)
    _cache[key] = mat
    return mat


# ---------------------------------------------------------------------------------------------------- a run of wall
def build(col, name, p, q, height, tex, mat=None, tile_m=None, z0=-0.6, start=0.0, parent=None, cut_ends=True):
    """Wall face from p to q (plan points, metres), its top on a bed joint at `height`, reaching down to z0.
    start: metres into the material's tile at p (so two runs do not begin on the same stones). Returns the objects."""
    info = analyse(tex)
    tile_m = tile_m or info['tile_m']
    mat = mat or material(tex, tile_m)
    d = Vector((q[0] - p[0], q[1] - p[1]))
    length = d.length
    yaw = math.atan2(d.y, d.x)
    root = bpy.data.objects.new('EMPTY_' + name, None)
    col.objects.link(root)
    root.parent = parent
    root.location = (p[0], p[1], 0.0)
    root.rotation_euler = (0.0, 0.0, yaw)
    # rows: the top row ends on the bed joint nearest the middle of the tile's height, at z = height
    vb = min(info['beds'], key=lambda v: abs(v - 0.5))
    top0 = height - vb * tile_m                     # z of the top row's v = 0
    rows = []
    z = top0
    rows.append((z, 0.0, vb))
    while z > z0:
        z -= tile_m
        rows.append((z, max(0.0, (z0 - z) / tile_m) if z < z0 else 0.0, 1.0))
    u_start = start / tile_m
    n_cols = int(math.ceil((length + start) / tile_m - 1e-6))
    made = []
    for i in range(n_cols):
        ua = max(0.0, u_start - i) if cut_ends else 0.0     # cut_ends=False: whole tiles, the ends run on into a tower or a gate
        ub = min(1.0, (length + start) / tile_m - i) if cut_ends else 1.0
        if ub - ua < 0.004:
            continue
        for (zr, va, vbb) in rows:
            me = tile_mesh(tex, ua, ub, va, vbb, tile_m=tile_m)
            if not me.materials:
                me.materials.append(mat)
            o = bpy.data.objects.new('SM_%s_%02d' % (name, len(made)), me)
            col.objects.link(o)
            o.parent = root
            o.location = (i * tile_m - start, 0.0, zr)
            made.append(o)
    say('%s: %.1f m long, top at %.2f, %d tile pieces of %s (bed joint at v %.3f on top)' % (name, length, height, len(made), tex, vb))
    return root, made


# ---------------------------------------------------------------------------------------------------- the parapet
def _piece(units, k, lo, hi):
    """Parapet unit k, or the part of it between lo and hi (unit lengths 0..1), cut flat and closed."""
    if lo <= 1e-3 and hi >= 1.0 - 1e-3:
        return units[k]
    key = ('piece', units[k].name, round(lo, 3), round(hi, 3))
    if key not in _cache:
        import modkit as MK                           # only for its cut-and-close helper
        me = units[k].copy()
        xs = [v.co.x for v in me.vertices]
        x0, unit = min(xs), max(xs) - min(xs)
        MK._cut_and_cap(me, [(x0 + lo * unit, 1), (x0 + hi * unit, -1)])
        _cache[key] = me
    return _cache[key]


def parapet_run(col, name, p, q, top, units, pitch, first=None, gap=0.05, joint_mat=None, flip=0):
    """The wall-test parapet units (Tripo) along a run, their front on the wall face.
    first: where the first unit begins along the run in metres (may be negative: that unit is then cut at p; the last
    one is cut at q); None fits whole units between p and q.
    Two units meet on flat cut faces, which would show as a hairline. So they stand `gap` apart with a darker filler set
    back behind the gap: the place reads as a joint between two stones, like the unit's own joints."""
    d = Vector((q[0] - p[0], q[1] - p[1]))
    length = d.length
    d.normalize()
    yaw = math.atan2(d.y, d.x)
    inward = Vector((-d.y, d.x))
    vs = units[0].vertices
    xs = [v.co.x for v in vs]
    x_lo, unit = min(xs), max(xs) - min(xs)
    depth = max(v.co.y for v in vs)
    end = [v.co for v in vs if v.co.x < x_lo + 0.03 * unit]      # the unit's end: the band between two merlons
    band_top = max(c.z for c in end)
    face_y = min(c.y for c in end)                               # the band's own front there (it stands back from the merlon's)
    if first is None:
        n = max(1, int(round(length / pitch)))
        pitch, s0 = length / n, 0.0
    else:
        s0 = first
        n = int(math.ceil((length - s0) / pitch - 1e-6))
    k = (pitch - gap) / unit
    if 'joint_fill' not in _cache:
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        me = bpy.data.meshes.new('RR_joint_fill')
        bm.to_mesh(me)
        bm.free()
        _cache['joint_fill'] = me
    made, last = 0, False
    for j in range(n):
        a = s0 + j * pitch
        lo, hi = max(0.0, -a / pitch), min(1.0, (length - a) / pitch)
        if hi - lo < 0.06:
            last = False
            continue
        o = bpy.data.objects.new('%s_parapet_%02d' % (name, j), _piece(units, (j + flip) % len(units), lo, hi))
        col.objects.link(o)
        along = a + gap / 2.0
        o.location = (p[0] + d.x * along, p[1] + d.y * along, top)
        o.rotation_euler = (0.0, 0.0, yaw)
        o.scale = (k, k, k)
        if last and lo <= 1e-3 and joint_mat is not None:        # the joint to the unit before this one
            f = bpy.data.objects.new('%s_joint_%02d' % (name, j), _cache['joint_fill'])
            col.objects.link(f)
            sy, sz = (depth - face_y) * k - 0.11, band_top * k - 0.05
            c = Vector((p[0], p[1])) + d * a + inward * (face_y * k + 0.055 + sy / 2.0)
            f.location = (c.x, c.y, top + sz / 2.0)
            f.rotation_euler = (0.0, 0.0, yaw)
            f.scale = (gap + 0.012, sy, sz)
            if not f.data.materials:
                f.data.materials.append(joint_mat)
        last = hi >= 1.0 - 1e-3
        made += 1
    return made, unit
