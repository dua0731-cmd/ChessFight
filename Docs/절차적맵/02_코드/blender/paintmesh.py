"""Painted normals on the mesh itself (2026-11-26).

The dab layer (paintdabs.py + paintlayer.add_layer) lays flat dabs over a surface, but a dab that only leans a little
at random does not follow the form. A painted normal map does more: every brush dab takes ONE normal from the form
under it, so soft curved forms (pillowed block faces, the roll moulding, arch stones) break into planes that still obey
the light. This module does that on the generated mesh:

  mesh_attrs(mesh, tex_dir, tile_m)
      per vertex: which dab of the layout covers it (the same object-space box projection the shader uses), the mean
      form normal of all vertices under that dab (the facet), and a paint normal = the vertex normal pulled toward its
      facet. Vertices that turn away from their facet (rounded edges, the sides of a moulding) and vertices deep in a
      joint keep their own normal, so edges stay soft and joints stay crisp.
      Also stores the cavity (metres below / above a smoothed copy of the surface): positive in joints, negative on
      protruding edges.
        attributes: mk_paint_n (vector, object space), mk_cavity (float, metres)

  material(mat)
      wires them into a Principled material: the paint normal replaces the smooth form normal under the material's own
      normal-map detail; protruding edges get a pale warm glaze and a little polish, joints a warm darker glaze.

No form is added or moved. Runs in Blender's Python (numpy only).
"""
import math
import os

import numpy as np


def _smooth(vals, a, b, deg, iters, lam=0.5):
    n = len(vals)
    v = vals.copy()
    for _ in range(iters):
        acc = np.empty_like(v)
        for ax in range(v.shape[1]):
            acc[:, ax] = np.bincount(a, weights=v[b, ax], minlength=n) + np.bincount(b, weights=v[a, ax], minlength=n)
        v += lam * (acc / deg[:, None] - v)
    return v


def _sstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def mesh_attrs(me, tex_dir, tile_m=2.4, flat=0.9, radius=0.03, n_radius=0.02, joint=0.005, cone=(12.0, 38.0),
               block_joint=0.003, min_block=150, seed=5, block_tilt=25.0, block_grow=12):
    """See the module notes. flat: how far a vertex normal is pulled to its dab's facet; radius: smoothing radius for
    the cavity (m); n_radius: for the form normal (m); joint: cavity depth (m) from which a vertex is left alone;
    cone: degrees between a vertex's form normal and its facet at which flattening starts to fade / is gone."""
    ids = np.load(os.path.join(tex_dir, 'stroke_id.npy'))
    N = ids.shape[0]
    n = len(me.vertices)
    co = np.empty(n * 3, dtype=np.float64)
    me.vertices.foreach_get('co', co)
    co = co.reshape(-1, 3)
    nr = np.empty(n * 3, dtype=np.float64)
    me.vertices.foreach_get('normal', nr)
    nr = nr.reshape(-1, 3)
    ed = np.empty(len(me.edges) * 2, dtype=np.int64)
    me.edges.foreach_get('vertices', ed)
    ed = ed.reshape(-1, 2)
    a, b = ed[:, 0], ed[:, 1]
    deg = np.maximum(np.bincount(ed.ravel(), minlength=n), 1).astype(np.float64)
    elen = float(np.median(np.linalg.norm(co[a] - co[b], axis=1)))
    it_c = int(math.ceil((radius / elen) ** 2 / 0.5))
    it_n = int(math.ceil((n_radius / elen) ** 2 / 0.5))
    sm = _smooth(co, a, b, deg, it_c)
    ns = _smooth(nr, a, b, deg, it_n)
    ns /= np.maximum(np.linalg.norm(ns, axis=1, keepdims=True), 1e-9)
    cav = ((sm - co) * ns).sum(1)                       # > 0: below the smoothed surface (a joint); < 0: a proud edge
    # ---- which dab covers each vertex (the shader's box projection: uv per dominant axis of the form normal)
    ax = np.argmax(np.abs(ns), axis=1)
    sg = np.sign(ns[np.arange(n), ax])
    sg[sg == 0] = 1.0
    px, py, pz = co[:, 0] / tile_m, co[:, 1] / tile_m, co[:, 2] / tile_m
    u = np.where(ax == 0, sg * py, np.where(ax == 1, -sg * px, sg * px))
    v = np.where(ax == 2, py, pz)
    iu, iv = np.floor(u).astype(np.int64), np.floor(v).astype(np.int64)
    col = np.clip(((u - iu) * N).astype(np.int64), 0, N - 1)
    row = N - 1 - np.clip(((v - iv) * N).astype(np.int64), 0, N - 1)
    did = ids[row, col].astype(np.int64)
    face = ax * 2 + (sg > 0)                            # 6 projection sides
    key = (((face * 4096 + (iu + 2048)) * 4096 + (iv + 2048)) * (int(ids.max()) + 2)) + (did + 1)
    free = (did < 0) | (cav > joint)
    uniq, inv = np.unique(key, return_inverse=True)
    w = (~free).astype(np.float64)
    facet = np.stack([np.bincount(inv, weights=ns[:, i] * w, minlength=len(uniq)) for i in range(3)], 1)
    ln = np.linalg.norm(facet, axis=1, keepdims=True)
    facet = np.where(ln > 1e-9, facet / np.maximum(ln, 1e-9), 0.0)
    fn = facet[inv]
    cosang = (ns * fn).sum(1)
    c0, c1 = math.cos(math.radians(cone[1])), math.cos(math.radians(cone[0]))
    f = flat * _sstep(c0, c1, cosang) * (~free)
    pn = (1 - f)[:, None] * nr + f[:, None] * fn
    pn /= np.maximum(np.linalg.norm(pn, axis=1, keepdims=True), 1e-9)
    # ---- blocks: patches of surface between joints; each gets one random number (a tone step per stone)
    keep = np.abs(nr).max(axis=1) >= math.cos(math.radians(block_tilt))   # on a flat face of the stone
    ok = keep[a] & keep[b]
    par = list(range(n))

    def find(x):
        while par[x] != x:
            par[x] = par[par[x]]
            x = par[x]
        return x
    for x, y in zip(a[ok].tolist(), b[ok].tolist()):
        rx, ry = find(x), find(y)
        if rx != ry:
            par[rx] = ry
    roots = np.fromiter((find(i) for i in range(n)), dtype=np.int64, count=n)
    size = np.bincount(roots, minlength=n)
    rnd = np.random.default_rng(seed).random(n)
    lab = np.where(keep & (size[roots] >= min_block), roots, -1)
    for _ in range(block_grow):                         # groove walls and edges take the tone of the block beside them
        ta = (lab[a] < 0) & (lab[b] >= 0)
        lab[a[ta]] = lab[b[ta]]
        tb = (lab[b] < 0) & (lab[a] >= 0)
        lab[b[tb]] = lab[a[tb]]
    blk = np.where(lab >= 0, rnd[np.maximum(lab, 0)], 0.5)
    big = np.unique(lab[lab >= 0])
    for name, kind in (('mk_paint_n', 'FLOAT_VECTOR'), ('mk_cavity', 'FLOAT'), ('mk_block', 'FLOAT')):
        if name in me.attributes:
            me.attributes.remove(me.attributes[name])
    ab = me.attributes.new('mk_block', 'FLOAT', 'POINT')
    ab.data.foreach_set('value', blk.astype(np.float32))
    at = me.attributes.new('mk_paint_n', 'FLOAT_VECTOR', 'POINT')
    at.data.foreach_set('vector', pn.astype(np.float32).ravel())
    ac = me.attributes.new('mk_cavity', 'FLOAT', 'POINT')
    ac.data.foreach_set('value', cav.astype(np.float32))
    me.update()
    turned = np.degrees(np.arccos(np.clip((pn * nr).sum(1), -1, 1)))
    return dict(verts=n, dabs=int(len(uniq)), blocks=int(len(big)), largest_block=float(size[big].max() / n) if len(big) else 0.0,
                flattened=float((f > 0.5).mean()), free=float(free.mean()),
                turn_deg_p50=float(np.percentile(turned, 50)), turn_deg_p95=float(np.percentile(turned, 95)),
                cavity_p5_p95_mm=[float(np.percentile(cav, 5) * 1000), float(np.percentile(cav, 95) * 1000)])


def material(mat, edge_value=0.07, joint_value=0.07, edge_sat=0.12, joint_sat=0.10, edge_hue=0.006,
             edge_polish=0.10, joint_rough=0.05, nmap=0.35, edge_mm=(1.5, 6.0), joint_mm=(2.0, 10.0),
             block_value=0.055, block_hue=0.007, block_sat=0.06, block_rough=0.05):
    """Wire mk_paint_n and mk_cavity into a Principled material (see the module notes). nmap: how much of the
    material's own normal-map detail is kept on top of the paint normal."""
    import bpy  # noqa: F401
    nt = mat.node_tree
    if nt.nodes.get('PM_PaintNormal'):
        return False
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')

    def node(kind, **props):
        nd = nt.nodes.new(kind)
        for k, v in props.items():
            setattr(nd, k, v)
        return nd

    def math_(op, x, y=None, z=None, clamp=False):
        nd = node('ShaderNodeMath', operation=op, use_clamp=clamp)
        for i, val in enumerate((x, y, z)):
            if val is None:
                continue
            if hasattr(val, 'node'):
                nt.links.new(val, nd.inputs[i])
            else:
                nd.inputs[i].default_value = val
        return nd.outputs[0]

    def ramp(val, lo, hi):
        nd = node('ShaderNodeMapRange', interpolation_type='SMOOTHSTEP')
        nt.links.new(val, nd.inputs['Value'])
        nd.inputs['From Min'].default_value, nd.inputs['From Max'].default_value = lo, hi
        nd.inputs['To Min'].default_value, nd.inputs['To Max'].default_value = 0.0, 1.0
        return nd.outputs['Result']

    def vmath(op, x, y=None, scale=None):
        nd = node('ShaderNodeVectorMath', operation=op)
        for i, val in enumerate((x, y)):
            if val is None:
                continue
            if hasattr(val, 'node'):
                nt.links.new(val, nd.inputs[i])
            else:
                nd.inputs[i].default_value = val
        if scale is not None:
            if hasattr(scale, 'node'):
                nt.links.new(scale, nd.inputs['Scale'])
            else:
                nd.inputs['Scale'].default_value = scale
        return nd.outputs['Vector']

    # ---- normal: paint normal + what the material's own normal map adds to the smooth form normal
    an = node('ShaderNodeAttribute', attribute_name='mk_paint_n')
    an.name = 'PM_PaintNormal'
    vt = node('ShaderNodeVectorTransform', vector_type='NORMAL', convert_from='OBJECT', convert_to='WORLD')
    nt.links.new(an.outputs['Vector'], vt.inputs['Vector'])
    pn = vmath('NORMALIZE', vt.outputs['Vector'])
    ns = bsdf.inputs['Normal']
    if ns.is_linked and nmap > 0:
        geo = node('ShaderNodeNewGeometry')
        detail = vmath('SUBTRACT', ns.links[0].from_socket, geo.outputs['Normal'])
        pn = vmath('NORMALIZE', vmath('ADD', pn, vmath('SCALE', detail, scale=nmap)))
    nt.links.new(pn, ns)
    # ---- cavity masks
    ca = node('ShaderNodeAttribute', attribute_name='mk_cavity')
    cav = ca.outputs['Fac']
    edge = ramp(math_('MULTIPLY', cav, -1.0), edge_mm[0] / 1000, edge_mm[1] / 1000)
    joint = ramp(cav, joint_mm[0] / 1000, joint_mm[1] / 1000)
    # ---- one tone step per block of stone (mk_block: one random number per patch between joints)
    ba = node('ShaderNodeAttribute', attribute_name='mk_block')
    t1 = math_('MULTIPLY_ADD', ba.outputs['Fac'], 2.0, -1.0)                                   # -1 .. 1
    t2 = math_('MULTIPLY_ADD', math_('FRACT', math_('MULTIPLY', ba.outputs['Fac'], 7.31)), 2.0, -1.0)
    t3 = math_('MULTIPLY_ADD', math_('FRACT', math_('MULTIPLY', ba.outputs['Fac'], 13.7)), 2.0, -1.0)
    # ---- albedo: pale warm glaze on proud edges, warm darker glaze in joints
    bc = bsdf.inputs['Base Color']
    if bc.is_linked:
        hs = node('ShaderNodeHueSaturation')
        hs.name = 'PM_Glaze'
        nt.links.new(math_('ADD', math_('MULTIPLY_ADD', edge, edge_hue, 0.5), math_('MULTIPLY', t2, block_hue)),
                     hs.inputs['Hue'])
        nt.links.new(math_('ADD', math_('ADD', math_('MULTIPLY_ADD', edge, -edge_sat, 1.0), math_('MULTIPLY', joint, joint_sat)),
                           math_('MULTIPLY', t3, block_sat)), hs.inputs['Saturation'])
        nt.links.new(math_('ADD', math_('ADD', math_('MULTIPLY_ADD', edge, edge_value, 1.0), math_('MULTIPLY', joint, -joint_value)),
                           math_('MULTIPLY', t1, block_value)), hs.inputs['Value'])
        nt.links.new(bc.links[0].from_socket, hs.inputs['Color'])
        nt.links.new(hs.outputs['Color'], bc)
    # ---- roughness: edges a little polished, joints a little rougher
    rs = bsdf.inputs['Roughness']
    base = rs.links[0].from_socket if rs.is_linked else rs.default_value
    r = math_('ADD', math_('ADD', math_('MULTIPLY_ADD', edge, -edge_polish, base), math_('MULTIPLY', joint, joint_rough)),
              math_('MULTIPLY', t3, block_rough), clamp=True)
    nt.links.new(r, rs)
    return True
