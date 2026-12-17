"""Paint layer: one authored stroke layout that drives albedo tint, normal and roughness together (2026-11-26).

The generated kit textures already look hand-painted in their albedo, but their normal maps are nearly flat and their
roughness is one value, so light never breaks along the painted strokes. This module

  1. lays brush strokes by rule (`make_strokes`): every stroke is a flat-brush dab with a place, a direction, a length,
     a width, a thickness that thins toward its end (a tilt), a cupped middle with a raised ridge along both edges and a
     small pile where the brush lifted, and bristle grooves along its length. Later strokes are laid over earlier ones.
     From that ONE layout come three tiling textures that agree stroke for stroke:
        stroke_normal.png  tangent-space normal (OpenGL, +Y up), 16 bit, from the strokes' own height (no picture input)
        stroke_rough.png   signed roughness change, 0.5 = none (ridges glossier, dab middles and grooves rougher)
        stroke_tint.png    albedo multiplier / 2, stored linear, 0.5 grey = no change (URP detail-albedo convention)
        stroke_height.png  the height the normal came from (16 bit, for reference or parallax)
  2. adds the layer on top of an existing Principled material (`add_layer`): triplanar (box) projection in OBJECT
     space, so strokes run across UV island borders, with the stroke normal applied around the material's own normal
     (UDN-style), one strength per channel.

No noise functions, no filters, nothing derived from picture brightness. Runs inside Blender's Python (numpy ships with
it); PNGs are written by a tiny writer here so values are exact (no colour management).
"""
import math
import os
import struct
import zlib

import numpy as np

# ---------------------------------------------------------------------------------------------------------------------
# 1. the stroke layout

DEFAULTS = dict(
    size=2048,          # texture pixels across the tile
    tile_m=1.6,         # metres of surface one tile covers
    length_m=0.50,      # stroke length on the surface (metres)
    width_m=0.18,       # stroke width (the flat brush's width)
    jitter=0.25,        # +- fraction on length and width
    angle_deg=28.0,     # the strokes' common lean in texture space (0 = along u, + = rising)
    spread_deg=16.0,    # +- random spread around the lean
    patch_deg=22.0,     # broad swing of the lean between areas of the tile (a smooth, tiling field, sampled per stroke)
    coverage=3.2,       # how many strokes lie over each spot on average
    relief_m=0.006,     # paint thickness of a full stroke (metres)
    tilt_deg=4.0,       # how much each stroke's top leans (thick start, thin end), degrees
    cup=0.30,           # middle sunk below the edges (fraction of thickness)
    ridge=0.35,         # ridge height along both edges (fraction of thickness)
    ragged=0.03,
    round=0.8, 
    narrow=0.25,        # width lost toward the stroke's end
            # how round the stroke ends are (x half width)
    bevel=0.50,         # soft outer wall of a stroke (fraction of half width)
           # how unevenly the bristles leave the stroke at its end (fraction of length)
    bristles=4,         # bristle grooves across a stroke
    groove=0.03,        # their depth (fraction of thickness)
    carry=0.35,         # how much a new stroke rides on the paint under it
    value=0.045,        # +- value step of a stroke's tint (fraction)
    hue=0.025,          # +- warm/cool lean of a stroke's tint
    broad=0.035,        # +- broad value drift between areas (sampled per stroke: whole strokes change, never pixels)
    seed=11,
)


def _field(n, rng, terms=3):
    """A smooth tiling scalar field over the unit square, as a function f(x, y) in [-1, 1] (few long sine waves)."""
    waves = [(rng.integers(1, 3), rng.integers(-2, 3), rng.uniform(0, 2 * math.pi), rng.uniform(0.5, 1.0)) for _ in range(terms)]
    tot = sum(w[3] for w in waves)

    def f(x, y):
        return sum(a * math.sin(2 * math.pi * (kx * x + ky * y) + ph) for kx, ky, ph, a in waves) / tot
    return f


def _smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def make_strokes(**kw):
    """Lay the strokes. Returns dict of float32 arrays: height (m), normal (HxWx3, unit), rough (signed -1..1),
    tint (HxWx3 multiplier around 1), id (topmost stroke index)."""
    p = dict(DEFAULTS)
    p.update(kw)
    N = int(p['size'])
    px = p['tile_m'] / N                               # metres per pixel
    rng = np.random.default_rng(p['seed'])
    H = np.zeros((N, N), np.float32)                   # height, metres
    R = np.zeros((N, N), np.float32)                   # roughness change, signed
    T = np.ones((N, N, 3), np.float32)                 # tint multiplier
    ID = np.full((N, N), -1, np.int32)
    GX = np.zeros((N, N), np.float32)                  # slope dh/du (texture right)
    GY = np.zeros((N, N), np.float32)                  # slope dh/dv (texture up)
    L0, W0 = p['length_m'] / px, p['width_m'] / px
    count = int(p['coverage'] * (N * N) / (L0 * W0 * 0.85))
    lean_f = _field(N, rng)
    broad_f = _field(N, rng, terms=4)
    hue_f = _field(N, rng, terms=2)
    warm = np.array([1.0, 0.0, -1.0], np.float32)      # warm/cool axis (red up, blue down)
    tilt = math.tan(math.radians(p['tilt_deg']))
    for s in range(count):
        cx, cy = rng.uniform(0, N), rng.uniform(0, N)   # pixel coords: x right, y DOWN (image rows)
        L = L0 * rng.uniform(1 - p['jitter'], 1 + p['jitter'])
        W = W0 * rng.uniform(1 - p['jitter'], 1 + p['jitter'])
        ang = math.radians(p['angle_deg'] + p['patch_deg'] * lean_f(cx / N, cy / N) + rng.uniform(-p['spread_deg'], p['spread_deg']))
        if rng.random() < 0.5:
            ang += math.pi                              # brush pulled either way along the lean
        ca, sa = math.cos(ang), math.sin(ang)
        hw = W / 2
        reach = int(math.ceil(0.5 * math.hypot(L, W))) + 3
        xs = np.arange(int(cx) - reach, int(cx) + reach + 1)
        ys = np.arange(int(cy) - reach, int(cy) + reach + 1)
        dx = (xs[None, :] + 0.5 - cx).astype(np.float32)
        dy = -(ys[:, None] + 0.5 - cy).astype(np.float32)        # up-positive, so angles rise in texture space
        u = dx * ca + dy * sa + L / 2                              # 0 .. L along the stroke (pixels)
        v = -dx * sa + dy * ca                                     # across, pixels
        a = v / hw                                                 # -1 .. 1 across
        aa = np.abs(a)
        # ---- outline: square-ish start with rounded corners, ragged bristle end (authored per stroke, not noise)
        ph = rng.uniform(0, 2 * math.pi, 3)
        nb = p['bristles']
        endwave = 0.5 + 0.5 * (0.6 * np.cos(math.pi * 1.3 * a + ph[0]) + 0.4 * np.cos(math.pi * 2.9 * a + ph[1]))
        cap = 1 - np.sqrt(np.clip(1 - aa ** 2, 0, 1))                # round ends, like a well-loaded flat brush
        end_u = L * (1 - p['ragged'] * endwave) - p['round'] * hw * cap
        start_u = 0.3 * p['round'] * hw * cap                     # landing end squarer than the lifting end
        narrow = 1 - p['narrow'] * np.clip(u / L, 0, 1)          # the brush lifts: a little narrower toward the end
        a = a / narrow
        aa = np.abs(a)
        side = (1 - aa) * hw                                       # pixels in from the side edge
        alpha = np.clip(side / 1.2, 0, 1) * np.clip((end_u - u) / 1.5, 0, 1) * np.clip((u - start_u) / 1.2, 0, 1)
        if not alpha.any():
            continue
        un = np.clip(u / L, 0, 1)
        # ---- height profile (fraction of the thickness), then metres
        thick = rng.uniform(0.75, 1.15) * (1.0 - 0.6 * un)       # loaded start, thinner end
        prof = 1.0 - p['cup'] * (1 - np.clip(aa, 0, 1) ** 2)      # cupped middle
        prof += p['ridge'] * np.exp(-((aa - 0.70) / 0.16) ** 2)    # paint pushed up along both edges
        prof *= _smoothstep(1.0, 1.0 - p['bevel'], aa)             # soft rounded outer wall
        tail = _smoothstep(0, p['bevel'] * hw, end_u - u) * _smoothstep(0, 0.5 * p['bevel'] * hw, u - start_u)
        prof *= tail                                               # and at both ends
        lift = 0.45 * np.exp(-((end_u - u) / (0.07 * L)) ** 2)     # small pile where the brush lifted
        start = 0.25 * np.exp(-((u - start_u) / (0.05 * L)) ** 2)  # and a lip where it landed
        grooves = p['groove'] * (0.4 + 0.6 * un) * (0.6 * np.cos(math.pi * nb * a + ph[2]) + 0.4 * np.cos(math.pi * nb * 1.73 * a + ph[0]))
        shape = thick * (prof + lift + start) - grooves * _smoothstep(1.0, 0.8, aa)
        side_tilt = rng.uniform(-0.5, 0.5) * tilt                  # brush held a little on one side
        hp = p['relief_m'] * shape                                 # the dab's own relief (metres)
        # slope of THIS stroke in texture space (dh/du_tex, dh/dv_tex): its relief's gradient plus its tilted top.
        # Slopes, not heights, are laid over each other, so a stroke's edge shows only the walls the stroke itself has.
        gy_l, gx_l = np.gradient(hp, px)
        gy_l = -gy_l                                               # image rows run down; v runs up
        s_along, s_across = -tilt * thick, side_tilt               # thick start -> thin end
        gx = gx_l + s_along * ca - s_across * sa
        gy = gy_l + s_along * sa + s_across * ca
        h = hp
        # ---- tint: one value/hue step per stroke, a little lighter where the paint thins
        k = rng.uniform(-1, 1) * p['value'] + p['broad'] * broad_f(cx / N, cy / N)
        hu = p['hue'] * (0.6 * rng.uniform(-1, 1) + 0.4 * hue_f(cx / N, cy / N))
        tint = (1 + k) * (1 + hu * warm)
        tint_px = tint[None, None, :] * (1 + 0.025 * un[..., None])
        # ---- roughness: each stroke its own sheen; ridges and lift glossier, middles and grooves rougher
        rough = rng.uniform(-0.25, 0.25) \
            - 0.55 * np.exp(-((aa - 0.70) / 0.16) ** 2) - 0.4 * lift / 0.45 + 0.25 * (1 - np.clip(aa, 0, 1) ** 2) \
            + 1.2 * np.maximum(grooves, 0) * (aa < 0.8)
        # ---- lay it over what is there (wrapping, so the tile repeats)
        iy, ix = np.ix_(ys % N, xs % N)
        al = alpha.astype(np.float32)
        Hs = H[iy, ix]
        H[iy, ix] = Hs * (1 - al) + al * (h + p['carry'] * Hs)
        R[iy, ix] = R[iy, ix] * (1 - al) + al * rough
        GX[iy, ix] = GX[iy, ix] * (1 - al) + al * gx
        GY[iy, ix] = GY[iy, ix] * (1 - al) + al * gy
        T[iy, ix] = T[iy, ix] * (1 - al[..., None]) + al[..., None] * tint_px
        ID[iy, ix] = np.where(al > 0.5, s, ID[iy, ix])
    # ---- normal from the strokes' height (tangent space, OpenGL: x right = +u, y up = +v)
    for ax in (0, 1):                                              # light 1-2-1 blur (anti-aliasing), wrapping
        GX = 0.25 * np.roll(GX, 1, ax) + 0.5 * GX + 0.25 * np.roll(GX, -1, ax)
        GY = 0.25 * np.roll(GY, 1, ax) + 0.5 * GY + 0.25 * np.roll(GY, -1, ax)
    nrm = np.stack([-GX, -GY, np.ones_like(H)], -1)
    nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True)
    return dict(height=H, normal=nrm.astype(np.float32), rough=np.clip(R, -1, 1), tint=T, id=ID, params=p)


# ---------------------------------------------------------------------------------------------------------------------
# PNG writer (exact values, no colour management)

def write_png(path, arr, bits=8):
    a = np.asarray(arr, np.float64)
    if a.ndim == 2:
        a = a[..., None]
    h, w, c = a.shape
    ctype = {1: 0, 3: 2, 4: 6}[c]
    mx = (1 << bits) - 1
    q = np.clip(np.round(a * mx), 0, mx).astype('>u2' if bits == 16 else np.uint8)
    raw = b''.join(b'\x00' + q[y].tobytes() for y in range(h))

    def chunk(tag, data):
        return struct.pack('>I', len(data)) + tag + data + struct.pack('>I', zlib.crc32(tag + data) & 0xffffffff)
    os.makedirs(os.path.dirname(path) or '.', exist_ok=True)
    with open(path, 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, bits, ctype, 0, 0, 0))
                + chunk(b'IDAT', zlib.compress(raw, 6)) + chunk(b'IEND', b''))


def save_textures(out_dir, **kw):
    """Make the strokes and write stroke_normal / stroke_rough / stroke_tint / stroke_height PNGs. Returns the dict."""
    d = make_strokes(**kw)
    write_png(os.path.join(out_dir, 'stroke_normal.png'), d['normal'] * 0.5 + 0.5, 16)
    write_png(os.path.join(out_dir, 'stroke_rough.png'), d['rough'] * 0.5 + 0.5, 8)
    write_png(os.path.join(out_dir, 'stroke_tint.png'), d['tint'] * 0.5, 8)        # linear, x2 = multiplier
    hh = d['height']
    write_png(os.path.join(out_dir, 'stroke_height.png'), (hh - hh.min()) / max(1e-9, np.ptp(hh)), 16)
    with open(os.path.join(out_dir, 'stroke_params.txt'), 'w') as f:
        for k, v in d['params'].items():
            f.write('%s = %r\n' % (k, v))
    return d


# ---------------------------------------------------------------------------------------------------------------------
# 2. the Blender side: add the layer to a Principled material

class _G:
    """Tiny node-building helper for a node tree."""

    def __init__(self, nt):
        self.nt = nt

    def node(self, kind, **props):
        n = self.nt.nodes.new(kind)
        for k, v in props.items():
            setattr(n, k, v)
        return n

    def _in(self, sock, val):
        if hasattr(val, 'node'):
            self.nt.links.new(val, sock)
        else:
            sock.default_value = val

    def math(self, op, a, b=0.0, clamp=False):
        n = self.node('ShaderNodeMath', operation=op, use_clamp=clamp)
        self._in(n.inputs[0], a)
        self._in(n.inputs[1], b)
        return n.outputs[0]

    def vmath(self, op, a, b=None, scale=None):
        n = self.node('ShaderNodeVectorMath', operation=op)
        self._in(n.inputs[0], a)
        if b is not None:
            self._in(n.inputs[1], b)
        if scale is not None:
            self._in(n.inputs['Scale'], scale)
        return n.outputs['Value'] if op in ('DOT_PRODUCT', 'LENGTH', 'DISTANCE') else n.outputs['Vector']

    def xyz(self, x, y, z):
        n = self.node('ShaderNodeCombineXYZ')
        for i, v in enumerate((x, y, z)):
            self._in(n.inputs[i], v)
        return n.outputs[0]

    def sep(self, v):
        n = self.node('ShaderNodeSeparateXYZ')
        self._in(n.inputs[0], v)
        return n.outputs[0], n.outputs[1], n.outputs[2]

    def tex(self, image, vec, interp='Cubic'):
        n = self.node('ShaderNodeTexImage', interpolation=interp, extension='REPEAT')
        n.image = image
        self._in(n.inputs['Vector'], vec)
        return n.outputs['Color']

    def vtrans(self, v, frm, to):
        n = self.node('ShaderNodeVectorTransform', vector_type='NORMAL', convert_from=frm, convert_to=to)
        self._in(n.inputs['Vector'], v)          # Blender 5.3: inputs[0] is a new 'LightIndex' socket
        return n.outputs['Vector']


def _image(path):
    import bpy
    img = bpy.data.images.load(path, check_existing=True)
    img.colorspace_settings.name = 'Non-Color'
    return img


def build_group(tex_dir, name='NG_PaintLayer', sharp=6.0):
    """Node group: Base Color / Roughness / Normal (world) in, the same with the paint layer out.
    Inputs Tint, Normal Strength, Rough Strength (max roughness change), Tile (metres a tile covers)."""
    import bpy
    ng = bpy.data.node_groups.get(name)
    if ng:
        return ng
    ng = bpy.data.node_groups.new(name, 'ShaderNodeTree')
    I = ng.interface
    I.new_socket('Base Color', in_out='INPUT', socket_type='NodeSocketColor')
    I.new_socket('Roughness', in_out='INPUT', socket_type='NodeSocketFloat')
    I.new_socket('Normal', in_out='INPUT', socket_type='NodeSocketVector')
    for nm, dv in (('Tint', 1.0), ('Normal Strength', 1.0), ('Rough Strength', 0.2), ('Tile', 1.6)):
        s = I.new_socket(nm, in_out='INPUT', socket_type='NodeSocketFloat')
        s.default_value = dv
    I.new_socket('Base Color', in_out='OUTPUT', socket_type='NodeSocketColor')
    I.new_socket('Roughness', in_out='OUTPUT', socket_type='NodeSocketFloat')
    I.new_socket('Normal', in_out='OUTPUT', socket_type='NodeSocketVector')
    g = _G(ng)
    gi = g.node('NodeGroupInput')
    go = g.node('NodeGroupOutput')
    tc = g.node('ShaderNodeTexCoord')
    geo = g.node('ShaderNodeNewGeometry')
    P = tc.outputs['Object']
    Ng = g.vtrans(geo.outputs['Normal'], 'WORLD', 'OBJECT')        # smooth shading normal, object space: for weights
    Nb = g.vtrans(gi.outputs['Normal'], 'WORLD', 'OBJECT')         # the material's own (normal-mapped) normal
    Nb = g.vmath('NORMALIZE', Nb)
    px, py, pz = g.sep(g.vmath('SCALE', P, scale=g.math('DIVIDE', 1.0, gi.outputs['Tile'])))
    nx, ny, nz = g.sep(Ng)
    # blend weights |n|^k, normalised
    wx, wy, wz = (g.math('POWER', g.math('ABSOLUTE', c), sharp) for c in (nx, ny, nz))
    tot = g.math('ADD', g.math('ADD', wx, wy), g.math('ADD', wz, 1e-6))
    wx, wy, wz = (g.math('DIVIDE', w, tot) for w in (wx, wy, wz))
    sx, sy, sz = (g.math('SIGN', c) for c in (nx, ny, nz))
    # per projection: uv = (P.T, P.B); T x B = the outward axis
    uv_x = g.xyz(g.math('MULTIPLY', sx, py), pz, 0.0)                         # T=(0,s,0)  B=Z
    uv_y = g.xyz(g.math('MULTIPLY', g.math('MULTIPLY', sy, -1.0), px), pz, 0.0)  # T=(-s,0,0) B=Z
    uv_z = g.xyz(g.math('MULTIPLY', sz, px), py, 0.0)                         # T=(s,0,0)  B=Y
    imN = _image(os.path.join(tex_dir, 'stroke_normal.png'))
    imR = _image(os.path.join(tex_dir, 'stroke_rough.png'))
    imT = _image(os.path.join(tex_dir, 'stroke_tint.png'))

    def tri(img, interp='Cubic'):
        cs = [g.tex(img, uv, interp) for uv in (uv_x, uv_y, uv_z)]
        acc = None
        for c, w in zip(cs, (wx, wy, wz)):
            t = g.vmath('SCALE', c, scale=w)
            acc = t if acc is None else g.vmath('ADD', acc, t)
        return cs, acc
    # ---- normal: D = sum w_i (tx T_i + ty B_i); n = normalize(Nb + strength * D)
    cs, _ = tri(imN)
    D = None
    for c, w, s, axis in zip(cs, (wx, wy, wz), (sx, sy, sz), 'xyz'):
        t = g.vmath('SUBTRACT', g.vmath('SCALE', c, scale=2.0), (1.0, 1.0, 1.0))
        tx, ty, _ = g.sep(t)
        tx = g.math('MULTIPLY', tx, s)
        if axis == 'x':
            d = g.xyz(0.0, tx, ty)
        elif axis == 'y':
            d = g.xyz(g.math('MULTIPLY', tx, -1.0), 0.0, ty)
        else:
            d = g.xyz(tx, ty, 0.0)
        d = g.vmath('SCALE', d, scale=w)
        D = d if D is None else g.vmath('ADD', D, d)
    n = g.vmath('NORMALIZE', g.vmath('ADD', Nb, g.vmath('SCALE', D, scale=gi.outputs['Normal Strength'])))
    ng.links.new(g.vmath('NORMALIZE', g.vtrans(n, 'OBJECT', 'WORLD')), go.inputs['Normal'])
    # ---- roughness: base + strength * (2r - 1)
    _, r = tri(imR, 'Linear')
    r1, _, _ = g.sep(r)
    dr = g.math('MULTIPLY', g.math('SUBTRACT', g.math('MULTIPLY', r1, 2.0), 1.0), gi.outputs['Rough Strength'])
    ng.links.new(g.math('ADD', gi.outputs['Roughness'], dr, clamp=True), go.inputs['Roughness'])
    # ---- tint: base * (1 + s * (2t - 1))
    _, t = tri(imT, 'Linear')
    mult = g.vmath('ADD', (1.0, 1.0, 1.0), g.vmath('SCALE', g.vmath('SUBTRACT', g.vmath('SCALE', t, scale=2.0), (1.0, 1.0, 1.0)), scale=gi.outputs['Tint']))
    col = g.vmath('MULTIPLY', gi.outputs['Base Color'], mult)
    ng.links.new(col, go.inputs['Base Color'])
    return ng


def add_layer(mat, tex_dir, tile_m=1.6, tint=1.0, normal=0.65, rough=0.2):
    """Put the paint layer between a Principled material's own maps and its BSDF. The material's albedo, roughness and
    normal map stay underneath. Returns the group node (its inputs are the per-channel strengths)."""
    import bpy
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    ng = build_group(tex_dir)
    gn = nt.nodes.new('ShaderNodeGroup')
    gn.node_tree = ng
    gn.name = gn.label = 'PaintLayer'
    for sock_name in ('Base Color', 'Roughness', 'Normal'):
        bin_ = bsdf.inputs[sock_name]
        if bin_.links:
            src = bin_.links[0].from_socket
            nt.links.remove(bin_.links[0])
            nt.links.new(src, gn.inputs[sock_name])
        elif sock_name == 'Normal':
            geo = nt.nodes.new('ShaderNodeNewGeometry')
            nt.links.new(geo.outputs['Normal'], gn.inputs['Normal'])
        else:
            dv = bin_.default_value
            gn.inputs[sock_name].default_value = dv
        nt.links.new(gn.outputs[sock_name], bin_)
    gn.inputs['Tint'].default_value = tint
    gn.inputs['Normal Strength'].default_value = normal
    gn.inputs['Rough Strength'].default_value = rough
    gn.inputs['Tile'].default_value = tile_m
    return gn


def sheet(d, path, panel=680):
    """The three stroke textures side by side (one tile each, scaled down), tint shown with its contrast x4."""
    def down(a):
        n = a.shape[0]
        k = n // panel
        a = a[:panel * k, :panel * k]
        return a.reshape(panel, k, panel, k, -1).mean((1, 3))
    nrm = down(d['normal'] * 0.5 + 0.5)
    rgh = np.repeat(down(d['rough'][..., None] * 0.5 + 0.5), 3, -1)
    tnt = np.clip(0.5 + 4 * (down(d['tint']) - 1) * 0.5, 0, 1) ** (1 / 2.2)
    gap = np.ones((panel, 12, 3))
    write_png(path, np.concatenate([nrm, gap, rgh, gap, tnt], 1), 8)
