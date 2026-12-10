"""A castle wall's FORM by rule, with the surface as a texture and a shader (2026-12-03).

JY: "쭉 이어진 벽 같은건 너가 적당히 형태만 절차적 기법으로 모델링하고, 그 외부의 질감은 텍스처로 구현하는게 나을거같은데?"
The form is one profile pushed along the wall's line: base standing proud, face, a proud band under the walk, the
parapet's sill; then merlons as bevelled blocks at a fixed rhythm. A wall of 70 m is about 400 triangles.
The surface is rr_walltex's two texture sets (the wall tile and the trim sheet) and one shader that keeps the tile
from showing as a tile: a different tone for every stone at every place, big soft stains, damp at the foot, streaks
under the band, moss.

Frame of a wall: x = s along the wall, y = depth (0 = the face, negative = proud, positive = inward), z up.
"""
import math
import os
import random

import bmesh
import bpy
from mathutils import Matrix, Vector

TILE_W, TILE_H = 16.0, 4.0
ROWS = dict(base=(0.0, 1.0), band=(1.0, 1.5), sill=(1.5, 2.4), block=(2.4, 3.4), plain=(3.4, 4.0))
MOSS_HEX = '#74873f'


def say(*a):
    print('FORM', *a, flush=True)


def _lin(hexcol):
    v = [int(hexcol[i:i + 2], 16) / 255.0 for i in (1, 3, 5)]
    return [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in v]


# ------------------------------------------------------------------ the shader
def stone_material(name, tex_dir, prefix, tone=0.11, macro=0.07, stain=0.14, damp=0.17, streak=0.12, moss=0.8, edge=0.08, cavity=0.3):
    """Stone from a texture set, with the variation that hides the tiling. All of it is plain node maths, so the same
    graph can be rebuilt in Unity's Shader Graph."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    N, K = nt.nodes, nt.links
    bsdf = N['Principled BSDF']

    def img(kind, colorspace='Non-Color', interp='Linear'):
        n = N.new('ShaderNodeTexImage')
        n.image = bpy.data.images.load(os.path.join(tex_dir, '%s_%s.png' % (prefix, kind)), check_existing=True)
        n.image.colorspace_settings.name = colorspace
        n.image.alpha_mode = 'CHANNEL_PACKED'
        n.interpolation = interp
        return n

    def math_(op, a, b=None, clamp=False):
        n = N.new('ShaderNodeMath')
        n.operation = op
        n.use_clamp = clamp
        for i, v in enumerate((a, b)):
            if v is None:
                continue
            if isinstance(v, (int, float)):
                n.inputs[i].default_value = v
            else:
                K.new(v, n.inputs[i])
        return n.outputs[0]

    def ramp(v, lo, hi, out0=0.0, out1=1.0):
        n = N.new('ShaderNodeMapRange')
        n.interpolation_type = 'SMOOTHSTEP'
        n.inputs['From Min'].default_value, n.inputs['From Max'].default_value = lo, hi
        n.inputs['To Min'].default_value, n.inputs['To Max'].default_value = out0, out1
        K.new(v, n.inputs['Value'])
        return n.outputs['Result']

    def noise(vec, scale, detail=2.0, dims='3D'):
        n = N.new('ShaderNodeTexNoise')
        n.noise_dimensions = dims
        n.inputs['Scale'].default_value = scale
        n.inputs['Detail'].default_value = detail
        n.inputs['Roughness'].default_value = 0.5
        K.new(vec, n.inputs['Vector'])
        return n.outputs['Fac']

    def mul_col(col, fac):
        """colour x a value."""
        n = N.new('ShaderNodeVectorMath')
        n.operation = 'SCALE'
        K.new(col, n.inputs[0])
        if isinstance(fac, (int, float)):
            n.inputs['Scale'].default_value = fac
        else:
            K.new(fac, n.inputs['Scale'])
        return n.outputs['Vector']

    def mix_col(a, b, fac):
        n = N.new('ShaderNodeMix')
        n.data_type = 'RGBA'
        K.new(fac, n.inputs['Factor'])
        K.new(a, n.inputs['A'])
        if isinstance(b, (list, tuple)):
            n.inputs['B'].default_value = (b[0], b[1], b[2], 1.0)
        else:
            K.new(b, n.inputs['B'])
        return n.outputs['Result']

    uv = N.new('ShaderNodeUVMap')
    uv.uv_map = 'UVMap'
    aux = N.new('ShaderNodeUVMap')
    aux.uv_map = 'aux'                               # u = metres along the wall, v = metres below the band
    geo = N.new('ShaderNodeNewGeometry')
    col, nor, rgh, msk = img('color', 'sRGB'), img('normal'), img('rough'), img('mask')
    ids = img('mask', interp='Closest')              # the stone's own number must not be blended across a joint
    for n in (col, nor, rgh, msk, ids):
        K.new(uv.outputs['UV'], n.inputs['Vector'])
    sep = N.new('ShaderNodeSeparateColor')
    K.new(msk.outputs['Color'], sep.inputs['Color'])
    edge_m, cav_m, moss_m = sep.outputs['Red'], sep.outputs['Green'], sep.outputs['Blue']
    # 1. every stone its own tone, and a different one each time the tile repeats
    fl = N.new('ShaderNodeVectorMath')
    fl.operation = 'FLOOR'
    K.new(uv.outputs['UV'], fl.inputs[0])
    sx = N.new('ShaderNodeSeparateXYZ')
    K.new(fl.outputs['Vector'], sx.inputs[0])
    cx = N.new('ShaderNodeCombineXYZ')
    K.new(sx.outputs['X'], cx.inputs['X'])
    K.new(sx.outputs['Y'], cx.inputs['Y'])
    K.new(math_('ROUND', math_('MULTIPLY', ids.outputs['Alpha'], 255.0)), cx.inputs['Z'])
    wn = N.new('ShaderNodeTexWhiteNoise')
    wn.noise_dimensions = '3D'
    K.new(cx.outputs['Vector'], wn.inputs['Vector'])
    wsep = N.new('ShaderNodeSeparateColor')
    K.new(wn.outputs['Color'], wsep.inputs['Color'])
    r1, r2, r3 = wsep.outputs['Red'], wsep.outputs['Green'], wsep.outputs['Blue']
    v_tone = math_('ADD', 1.0, math_('MULTIPLY', math_('SUBTRACT', r1, 0.5), 2 * tone))
    odd = math_('MULTIPLY', ramp(r3, 0.86, 0.9), math_('SUBTRACT', r2, 0.62))       # one stone in eight clearly lighter or darker
    v_tone = math_('ADD', v_tone, math_('MULTIPLY', odd, 0.22))
    c = mul_col(col.outputs['Color'], v_tone)
    warm = N.new('ShaderNodeCombineXYZ')
    w = math_('MULTIPLY', math_('SUBTRACT', r2, 0.5), 0.07)
    K.new(math_('ADD', 1.0, w), warm.inputs['X'])
    warm.inputs['Y'].default_value = 1.0
    K.new(math_('SUBTRACT', 1.0, math_('MULTIPLY', w, 1.4)), warm.inputs['Z'])
    wm = N.new('ShaderNodeVectorMath')
    wm.operation = 'MULTIPLY'
    K.new(c, wm.inputs[0])
    K.new(warm.outputs['Vector'], wm.inputs[1])
    c = wm.outputs['Vector']
    # 2. painted light on the bevels, shade in the joints
    c = mul_col(c, math_('ADD', 1.0, math_('MULTIPLY', edge_m, edge)))
    c = mul_col(c, math_('SUBTRACT', 1.0, math_('MULTIPLY', cav_m, cavity)))
    # 3. the big picture: slow drift, stains, damp at the foot, streaks under the band
    pos = geo.outputs['Position']
    c = mul_col(c, math_('ADD', 1.0 - macro, math_('MULTIPLY', noise(pos, 0.11, 2.0), 2 * macro)))
    st = ramp(noise(pos, 0.36, 3.0), 0.50, 0.62)
    c = mul_col(c, math_('SUBTRACT', 1.0, math_('MULTIPLY', st, stain)))
    sz = N.new('ShaderNodeSeparateXYZ')
    K.new(pos, sz.inputs[0])
    edge_n = noise(pos, 0.7, 2.0)
    foot = ramp(math_('SUBTRACT', sz.outputs['Z'], math_('MULTIPLY', edge_n, 1.2)), 0.0, 1.1, 1.0, 0.0)
    c = mul_col(c, math_('SUBTRACT', 1.0, math_('MULTIPLY', foot, damp)))
    ax = N.new('ShaderNodeSeparateXYZ')
    K.new(aux.outputs['UV'], ax.inputs[0])
    lane = N.new('ShaderNodeCombineXYZ')             # streaks: narrow lanes along the wall, fading downward
    K.new(math_('MULTIPLY', ax.outputs['X'], 2.3), lane.inputs['X'])
    K.new(math_('MULTIPLY', ax.outputs['Y'], 0.12), lane.inputs['Y'])
    lanes = ramp(noise(lane.outputs['Vector'], 1.0, 3.0), 0.52, 0.64)
    below = math_('MULTIPLY', ramp(ax.outputs['Y'], 0.0, 0.15), ramp(ax.outputs['Y'], 0.4, 2.6, 1.0, 0.0))
    stk = math_('MULTIPLY', lanes, below)
    c = mul_col(c, math_('SUBTRACT', 1.0, math_('MULTIPLY', stk, streak)))
    # 4. moss: grows from the joints and the foot of the stones outward, where the wall is damp
    under = ramp(ax.outputs['Y'], 0.0, 0.9, 1.0, 0.0)
    under = math_('MULTIPLY', under, ramp(ax.outputs['Y'], -0.05, 0.02))
    patch = ramp(noise(pos, 0.42, 3.0), 0.52, 0.64)
    here = ramp(noise(pos, 0.9, 2.0), 0.40, 0.62)                    # moss comes in clumps about a metre across
    amount = math_('ADD', math_('MULTIPLY', foot, 0.9), math_('ADD', math_('MULTIPLY', under, 0.5), math_('MULTIPLY', patch, 0.45)))
    amount = math_('MULTIPLY', math_('MULTIPLY', amount, moss), here)
    mossy = ramp(math_('SUBTRACT', amount, moss_m), -0.03, 0.09)
    c = mix_col(c, _lin(MOSS_HEX), math_('MULTIPLY', mossy, 0.8))
    K.new(c, bsdf.inputs['Base Color'])
    rg = math_('ADD', rgh.outputs['Color'], math_('MULTIPLY', mossy, 0.08))
    rg = math_('SUBTRACT', rg, math_('MULTIPLY', foot, 0.07), clamp=True)
    K.new(rg, bsdf.inputs['Roughness'])
    nm = N.new('ShaderNodeNormalMap')
    nm.uv_map = 'UVMap'
    nm.inputs['Strength'].default_value = 1.0
    K.new(nor.outputs['Color'], nm.inputs['Color'])
    K.new(nm.outputs['Normal'], bsdf.inputs['Normal'])
    return m


def materials(tex_dir):
    return [stone_material('RR_stone_wall', tex_dir, 'wall'), stone_material('RR_stone_trim', tex_dir, 'trim', moss=0.6, streak=0.0)]


# ------------------------------------------------------------------ the form
def build_wall(p, q, walk, col, name, mats, seed=1, thick=10.5, par_t=1.5, base_h=1.0, band_h=0.5, sill_h=0.9, merlon_h=1.0,
               merlon_l=2.4, pitch=4.0, first=0.0, open_at=(), base_out=0.16, band_out=0.12, sill_out=0.05):
    """A wall from p to q (its outer face line on the ground; the wall lies to the left of p -> q), walk at `walk`."""
    rng = random.Random(seed)
    d = Vector((q[0] - p[0], q[1] - p[1]))
    length = d.length
    d.normalize()
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new('UVMap')
    auxl = bm.loops.layers.uv.new('aux')
    zb = walk - band_h                                   # the band's foot
    u0, v0 = rng.uniform(0, TILE_W), rng.uniform(0, TILE_H)
    t0 = rng.uniform(0, TILE_W)

    def quad(pts, uvs, mat, flip=False):
        vs = [bm.verts.new(c) for c in pts]
        f = bm.faces.new(vs if not flip else vs[::-1])
        f.material_index = mat
        order = list(zip(pts, uvs)) if not flip else list(zip(pts, uvs))[::-1]
        for loop, (co, uv) in zip(f.loops, order):
            loop[uvl].uv = uv
            loop[auxl].uv = (co[0], zb - co[2])
        return f

    def strip(y0, z0, y1, z1, kind, va, vb, inner=False):
        """One band of the profile, from s = 0 to s = length. kind: 'wall' (tile) or a row of the trim sheet."""
        if kind == 'wall':
            ua, ub = u0 / TILE_W, (u0 + length) / TILE_W
            ta, tb = (v0 + va) / TILE_H, (v0 + vb) / TILE_H
            mat = 0
        else:
            r0 = ROWS[kind][0]
            off = t0 + (3.1 if inner else 0.0)
            ua, ub = off / TILE_W, (off + length) / TILE_W
            ta, tb = (r0 + va) / TILE_H, (r0 + vb) / TILE_H
            mat = 1
        pts = [(0.0, y0, z0), (length, y0, z0), (length, y1, z1), (0.0, y1, z1)]
        uvs = [(ua, ta), (ub, ta), (ub, tb), (ua, tb)]
        quad(pts, uvs, mat, flip=inner)
    bo, ko, so = base_out, band_out, sill_out
    st = walk + sill_h
    strip(-bo, 0.0, -bo, base_h - 0.14, 'base', 0.0, base_h - 0.14)
    strip(-bo, base_h - 0.14, 0.0, base_h, 'base', base_h - 0.14, base_h)
    strip(0.0, base_h, 0.0, zb, 'wall', 0.0, zb - base_h)
    strip(0.0, zb, -ko, zb + 0.08, 'band', 0.0, 0.08)
    strip(-ko, zb + 0.08, -ko, walk - 0.08, 'band', 0.08, band_h - 0.08)
    strip(-ko, walk - 0.08, -so, walk, 'band', band_h - 0.08, band_h)
    strip(-so, walk, -so, st - 0.06, 'sill', 0.0, sill_h - 0.06)
    strip(-so, st - 0.06, 0.01, st, 'sill', sill_h - 0.06, sill_h)
    strip(0.01, st, par_t - 0.06, st, 'plain', 0.02, 0.58)                      # the sill's top
    strip(par_t - 0.06, st, par_t, st - 0.06, 'sill', sill_h, sill_h - 0.06, inner=False)
    strip(par_t, st - 0.06, par_t, walk, 'sill', sill_h - 0.06, 0.0)            # the sill's inner face
    strip(par_t, walk, thick, walk, 'wall', 0.0, thick - par_t)                 # the walk: the same stones laid flat, for now
    strip(thick, walk, thick, 0.0, 'wall', walk, 0.0)                           # the wall's inner face
    # merlons: bevelled blocks, two stones wide, every pitch; none where something arrives (a ladder)
    n_merlon = 0
    c = first
    row = ROWS['block']
    pl = ROWS['plain']
    while c < length + merlon_l:
        if 0.5 < c < length - 0.5 and not any(abs(c - o) < merlon_l * 0.5 + 0.4 for o in open_at):
            x0, x1, y0, y1, z0, z1 = c - merlon_l / 2, c + merlon_l / 2, -so, par_t, st - 0.02, st + merlon_h * rng.uniform(0.97, 1.04)
            mtx = Matrix.Translation(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)) @ Matrix.Diagonal((x1 - x0, y1 - y0, z1 - z0, 1.0))
            r = bmesh.ops.create_cube(bm, size=1.0, matrix=mtx)
            verts = r['verts']
            edges = list({e for v in verts for e in v.link_edges})
            rb = bmesh.ops.bevel(bm, geom=edges, offset=0.055, segments=2, profile=0.5, affect='EDGES')
            faces = list({f for v in rb['verts'] for f in v.link_faces} | {f for v in verts if v.is_valid for f in v.link_faces})
            cell = rng.randrange(0, 11)
            for f in faces:
                f.normal_update()
                f.material_index = 1
                n = f.normal
                for loop in f.loops:
                    co = loop.vert.co
                    if abs(n.y) > 0.9:                   # front or back: two single blocks of the sheet
                        k = cell if n.y < 0 else (cell + 2) % 11
                        u = (k * 1.2 + (co.x - x0)) / TILE_W
                        v = (row[0] + (co.z - z0) / (z1 - z0) * (row[1] - row[0])) / TILE_H
                    elif abs(n.z) > 0.5:                 # top: plain stone
                        u = (co.x + t0) / TILE_W
                        v = (pl[0] + 0.03 + (co.y - y0) / (y1 - y0) * (pl[1] - pl[0] - 0.06)) / TILE_H
                    else:                                # cheeks and bevels: plain stone
                        u = (co.y + co.x * 0.3 + t0) / TILE_W
                        v = (pl[0] + 0.03 + (co.z - z0) / (z1 - z0) * (pl[1] - pl[0] - 0.06)) / TILE_H
                    loop[uvl].uv = (u, v)
                    loop[auxl].uv = (co.x, zb - co.z)
            n_merlon += 1
        c += pitch
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    tris = sum(len(f.verts) - 2 for f in bm.faces)
    bm.to_mesh(me)
    bm.free()
    for m in mats:
        me.materials.append(m)
    ob = bpy.data.objects.new(name, me)
    col.objects.link(ob)
    ob.location = (p[0], p[1], 0.0)
    ob.rotation_euler = (0.0, 0.0, math.atan2(d.y, d.x))
    say('%-9s %5.1f m long, walk at %.1f m, %d merlons, %d triangles' % (name, length, walk, n_merlon, tris))
    return ob
