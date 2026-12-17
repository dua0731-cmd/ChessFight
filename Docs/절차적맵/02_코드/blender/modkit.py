"""Wall modules set end to end (2026-11-26).

Four generated architectural units (C:/cf-art/gen/models/modules, design in C:/cf-art/blender/walls/modules.md):
  A wall bay, B arch bay, C parapet (wall top), D pier (joint cover).
This module finds each one's real orientation from its shape (and, for D, from where the gold ring is), scales it to the
shared grid, trims its joint ends flat on exact planes and closes the cuts, and sets bays, piers and parapet units end
to end as one wall. Meshes are shared between copies.

Frame of a loaded module: width along +x (A, B, C from x = 0; D centred on x = 0), front toward -y, foot on z = 0.
  A, B: y = 0 is the wall field's front face (plinth, corbels, cornice stand out to negative y; the back is at +t).
  C:    y = 0 is its front face (merlons flush with it).
  D:    y = 0 is the shaft's front face.

  import modkit as MK
  kit = MK.kit()                       # loads, scales and trims all four once (about a minute)
  root = MK.wall(col, at=(0, 3.4, 0), yaw=0, bays='ABBA')
  MK.match_tone()
"""
import glob
import json
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C  # noqa: E402

ROOT = 'C:/cf-art/gen/models/modules/'
NAMES = {'A': 'mod_a_wall', 'B': 'mod_b_arch', 'C': 'mod_c_parapet', 'D': 'mod_d_pier'}
DESIGN = {'height': 4.5, 'pitch': 4.0, 'pier_proud': 0.45}   # modules.md: bay top at 4.5, shaft 0.35-0.45 m proud
AXIS_LIMIT = 0.12                                             # per-axis correction allowed on top of a uniform scale

_raw = {}      # kind -> dict(obj, pts, meas, orient)
_mods = {}     # kind -> Module
_plan = {}
LOG = {}


def say(*a):
    print('MODKIT', *a)


# ----------------------------------------------------------------------------------------------------------- helpers
def _pts(me):
    a = np.empty(len(me.vertices) * 3, dtype=np.float64)
    me.vertices.foreach_get('co', a)
    return a.reshape(-1, 3)


def _bins(v, lo, hi, n):
    return np.clip(((v - lo) / max(1e-9, hi - lo) * n).astype(int), 0, n - 1)


def _per_bin(key, val, n, fn):
    out = np.full(n, np.nan)
    order = np.argsort(key, kind='stable')
    k, v = key[order], val[order]
    cuts = np.searchsorted(k, np.arange(n + 1))
    for i in range(n):
        s = v[cuts[i]:cuts[i + 1]]
        if len(s):
            out[i] = fn(s)
    return out


def _base_image(mat):
    if not mat or not mat.use_nodes:
        return None
    b = next((n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if not b or not b.inputs['Base Color'].is_linked:
        return None
    n = b.inputs['Base Color'].links[0].from_node
    seen = 0
    while n and n.type != 'TEX_IMAGE' and seen < 6:
        lk = next((i.links[0] for i in n.inputs if i.is_linked), None)
        n = lk.from_node if lk else None
        seen += 1
    return n.image if n and n.type == 'TEX_IMAGE' else None


def _loop_colours(me, step=7):
    """Albedo (linear RGB) under every `step`-th loop, and that loop's vertex index."""
    img = _base_image(me.materials[0])
    if img is None:
        return None, None
    w, h = img.size
    px = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)[:, :, :3]
    if img.colorspace_settings.name.lower().startswith('srgb'):
        px = np.where(px <= 0.04045, px / 12.92, ((px + 0.055) / 1.055) ** 2.4)
    uv = np.empty(len(me.loops) * 2, dtype=np.float32)
    me.uv_layers.active.data.foreach_get('uv', uv)
    uv = uv.reshape(-1, 2)[::step]
    vi = np.empty(len(me.loops), dtype=np.int64)
    me.loops.foreach_get('vertex_index', vi)
    vi = vi[::step]
    xs = np.clip((uv[:, 0] % 1.0) * w, 0, w - 1).astype(int)
    ys = np.clip((uv[:, 1] % 1.0) * h, 0, h - 1).astype(int)
    return px[ys, xs], vi


def _sat(rgb):
    mx, mn = rgb.max(axis=-1), rgb.min(axis=-1)
    return np.where(mx > 1e-6, (mx - mn) / np.maximum(mx, 1e-6), 0.0)


# ------------------------------------------------------------------------------------------- import and orientation
def _import(kind):
    path = os.environ.get('MK_ALT_' + kind) or glob.glob(ROOT + NAMES[kind] + '/tripo-out/*/model.glb')[0]   # MK_ALT_B=<glb> swaps one module (front faces +X)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path, merge_vertices=True)
    new = [o for o in bpy.data.objects if o not in before]
    bpy.context.view_layer.update()
    ob = next(o for o in new if o.type == 'MESH')
    me = ob.data
    me.transform(ob.matrix_world)
    ob.parent = None
    ob.matrix_world = Matrix.Identity(4)
    for o in new:
        if o is not ob:
            bpy.data.objects.remove(o)
    ob.name = 'SM_Mod_%s_src' % kind
    me.name = 'SM_Mod_%s' % kind
    if me.materials and me.materials[0]:
        me.materials[0].name = 'MAT_Mod_%s_Stone' % kind
    return ob


def _orient(kind, ob):
    """Find front and up from the shape (never from the file's axes), bake a rotation so width is x, front -y, up z."""
    me = ob.data
    p = _pts(me)
    lo, hi = p.min(0), p.max(0)
    size = hi - lo
    up = Vector((0, 0, 1))
    notes = []
    if kind == 'D':
        # square pier: up is the end with the gold ring (the most saturated height band)
        col, vi = _loop_colours(me)
        z = p[vi, 2]
        nb = 30
        b = _bins(z, lo[2], hi[2], nb)
        sat = _per_bin(b, _sat(col), nb, np.mean)
        ring = int(np.nanargmax(sat))
        notes.append('gold ring (most saturated band) at height %.2f of the raw z' % ((ring + 0.5) / nb))
        if ring < nb / 2:
            up = Vector((0, 0, -1))
        front = Vector((1, 0, 0))   # square in plan; all four faces are finished, take raw +x
        notes.append('square in plan (%.3f x %.3f): front taken as raw +x' % (size[0], size[1]))
    else:
        width_ax = 0 if size[0] > size[1] else 1
        depth_ax = 1 - width_ax
        nb = 40
        b = _bins(p[:, 2], lo[2], hi[2], nb)
        side_std = {}
        side_ext = {}
        for s in (1, -1):
            e = _per_bin(b, s * p[:, depth_ax], nb, np.max)
            side_ext[s] = e
            side_std[s] = np.nanstd(e[2:-2])
        if kind == 'C':
            top = p[(p[:, 2] - lo[2]) / size[2] > 0.6]
            bot = p[(p[:, 2] - lo[2]) / size[2] < 0.4]
            fl = {s: abs((s * top[:, depth_ax]).max() - (s * bot[:, depth_ax]).max()) for s in (1, -1)}
            s_front = 1 if fl[1] < fl[-1] else -1
            notes.append('merlons flush with raw %s%s (offset %.3f there, %.3f on the other side): that side is the front'
                         % ('+' if s_front > 0 else '-', 'xy'[depth_ax], fl[s_front], fl[-s_front]))
            # up: merlons on top means the top half covers less plan area than the bottom half
            if len(top) < 0.2 * len(p) and (top[:, width_ax].max() - top[:, width_ax].min()) > 0.95 * size[width_ax]:
                up = Vector((0, 0, -1))
        else:
            s_front = 1 if side_std[1] > side_std[-1] else -1
            notes.append('raw %s%s is the front (profile varies %.3f, the other side %.3f: flat back)'
                         % ('+' if s_front > 0 else '-', 'xy'[depth_ax], side_std[s_front], side_std[-s_front]))
            e = side_ext[s_front]
            if e[-2:].mean() < e[:2].mean():          # the cornice (top) projects more than the plinth
                up = Vector((0, 0, -1))
            notes.append('cornice end projects %.3f, plinth end %.3f: up is raw %sz'
                         % (max(e[-2:].mean(), e[:2].mean()), min(e[-2:].mean(), e[:2].mean()), '+' if up.z > 0 else '-'))
            if kind == 'B':
                mid = p[np.abs(p[:, width_ax] - (lo[width_ax] + hi[width_ax]) / 2) < 0.03 * size[width_ax]]
                zf = (mid[:, 2] - lo[2]) / size[2]
                notes.append('opening check: points in the centre column below 40%% height: %d, above 75%%: %d'
                             % ((zf < 0.4).sum(), (zf > 0.75).sum()))
        front = Vector((0, 0, 0))
        front[depth_ax] = s_front
    nx = (-front).cross(up)
    R = Matrix((nx, -front, up))
    me.transform(R.to_4x4())
    p = _pts(me)
    lo = p.min(0)
    me.transform(Matrix.Translation(Vector((-(p[:, 0].min() + p[:, 0].max()) / 2, 0, -lo[2]))))
    me.update()
    LOG.setdefault(kind, {})['orientation'] = notes + ['raw front %s, raw up %s' % (tuple(front), tuple(up))]
    say(kind, 'orientation:', ' | '.join(notes))
    return ob


# ------------------------------------------------------------------------------------------------------ measuring
def _measure_bay(p):
    """Lines of a bay in its oriented raw frame (front = min y)."""
    lo, hi = p.min(0), p.max(0)
    w, H = hi[0] - lo[0], hi[2] - lo[2]
    cx = (lo[0] + hi[0]) / 2
    nb = 60
    ax = np.abs(p[:, 0] - cx) / w
    zf = (p[:, 2] - lo[2]) / H

    def front(strip):
        s = (ax >= strip[0]) & (ax <= strip[1])
        return _per_bin(_bins(zf[s], 0, 1, nb), p[s, 1], nb, np.min)

    fe = front((0.38, 0.45))                     # near the ends: what meets at a joint
    fm = front((0.20, 0.30))
    zc = (np.arange(nb) + 0.5) / nb
    mid = (zc > 0.3) & (zc < 0.6)
    yF = float(np.nanmedian(fe[mid]))
    proj = yF - fe
    pP = float(np.nanmedian(proj[zc < 0.06]))
    plinth_top = float(zc[np.argmax((proj < pP / 2) & (zc > 0.03))] - 0.5 / nb)
    projm = yF - fm
    pC = float(np.nanmedian(projm[zc > 0.94]))
    run = np.where(projm > pC * 0.33)[0]
    k = nb - 1
    while k - 1 in run:
        k -= 1
    cornice_bottom = float(k / nb)
    s = (zf > 0.3) & (zf < 0.7)
    yB = float(np.percentile(p[s, 1], 99.5))
    # end planes: over heights 3 %..95 %, the least extreme end point (so the cut goes through solid everywhere)
    zb = _bins(zf, 0, 1, nb)
    keep = (zc > 0.03) & (zc < 0.95)
    right = _per_bin(zb, p[:, 0], nb, np.max)
    left = _per_bin(zb, p[:, 0], nb, np.min)
    xr = float(np.nanmin(right[keep]))
    xl = float(np.nanmax(left[keep]))
    bands = {}
    for name, (a, b) in (('plinth', (0.0, max(0.02, plinth_top - 0.02))), ('field', (plinth_top + 0.05, cornice_bottom - 0.05)),
                         ('cornice', (cornice_bottom + 0.01, 1.0))):
        sel = (zc >= a) & (zc <= b)
        bands[name] = (float(np.nanmax(right[sel]) - xr), float(xl - np.nanmin(left[sel])))
    return dict(lo=lo.tolist(), hi=hi.tolist(), H=float(H), w=float(w), yF=yF, yB=yB, t=yB - yF, plinth_proj=pP,
                plinth_top=plinth_top, cornice_proj=pC, cornice_bottom=cornice_bottom, cornice_front=yF - pC,
                xl=xl, xr=xr, cut_by_band=bands, ymin=float(lo[1]))


def _measure_c(p):
    lo, hi = p.min(0), p.max(0)
    H = hi[2] - lo[2]
    zf = (p[:, 2] - lo[2]) / H
    top = p[zf > 0.6]
    gapx = np.sort(top[:, 0])
    d = np.diff(gapx)
    i = int(np.argmax(d))
    split = (gapx[i] + gapx[i + 1]) / 2
    merlons = []
    for part in (top[top[:, 0] < split], top[top[:, 0] >= split]):
        merlons.append(dict(x=(float(part[:, 0].min()), float(part[:, 0].max())), y=(float(part[:, 1].min()), float(part[:, 1].max()))))
    base = p[zf < 0.45]
    mtop = float(lo[2] + H * 0.5)
    return dict(lo=lo.tolist(), hi=hi.tolist(), H=float(H), depth=float(hi[1] - lo[1]), merlons=merlons,
                base_x=(float(base[:, 0].min()), float(base[:, 0].max())), yfront=float(lo[1]), base_top=mtop - lo[2])


def _measure_d(p):
    lo, hi = p.min(0), p.max(0)
    H = hi[2] - lo[2]
    zf = (p[:, 2] - lo[2]) / H
    shaft = p[(zf > 0.35) & (zf < 0.65)]
    return dict(lo=lo.tolist(), hi=hi.tolist(), H=float(H), half=float(hi[0]), shaft_front=float(shaft[:, 1].min()),
                shaft_half=float(shaft[:, 0].max()), cap_front=float(lo[1]))


def _raw_load(kind, col):
    if kind in _raw:
        return _raw[kind]
    ob = _import(kind)
    C.move_to(ob, col)
    _orient(kind, ob)
    p = _pts(ob.data)
    meas = _measure_bay(p) if kind in 'AB' else _measure_c(p) if kind == 'C' else _measure_d(p)
    _raw[kind] = dict(obj=ob, meas=meas)
    LOG.setdefault(kind, {})['raw'] = meas
    say(kind, 'raw lines', json.dumps({k: (round(v, 4) if isinstance(v, float) else v) for k, v in meas.items()
                                       if k not in ('lo', 'hi')}))
    return _raw[kind]


# ------------------------------------------------------------------------------------------------------- the plan
def plan(col):
    """Scale factors for all four, worked out together so that A and B share pitch, top and plinth line."""
    if _plan:
        return _plan
    for k in 'ABCD':
        _raw_load(k, col)
    a, b = _raw['A']['meas'], _raw['B']['meas']
    H = DESIGN['height']
    wA, wB = a['xr'] - a['xl'], b['xr'] - b['xl']
    # A sinks into the floor by sA so that tops (4.5) and plinth tops both meet B's.
    R = (1 - b['plinth_top']) / (1 - a['plinth_top']) * (b['H'] / a['H']) * (wA / wB)
    rA = min(1 + AXIS_LIMIT, max(1 - AXIS_LIMIT, R))
    rB = max(1 - AXIS_LIMIT, min(1 + AXIS_LIMIT, rA / R))   # R = rA / rB
    kzB = H / b['H']
    kxB = kzB / rB
    P = wB * kxB
    kxA = P / wA
    kzA = rA * kxA
    HA = kzA * a['H']
    sA = HA - H
    kyB = kxB
    tB = b['t'] * kyB
    kyA = max(kxA * (1 - AXIS_LIMIT), min(kxA * (1 + AXIS_LIMIT), tB / a['t']))
    _plan['A'] = dict(k=(kxA, kyA, kzA), sink=sA, P=P)
    _plan['B'] = dict(k=(kxB, kyB, kzB), sink=0.0, P=P)
    _plan['P'] = P
    # cornice fronts (bay frame, y negative) and plinth tops after scaling
    cf = {k: _raw[k]['meas']['cornice_front'] * _plan[k]['k'][1] - _raw[k]['meas']['yF'] * _plan[k]['k'][1] for k in 'AB'}
    _plan['cornice_front'] = cf
    pt = {'A': a['plinth_top'] * HA - sA, 'B': b['plinth_top'] * H}
    cb = {'A': a['cornice_bottom'] * HA - sA, 'B': b['cornice_bottom'] * H}
    # C: one uniform factor so that its depth spans the bay's top (back of wall to cornice front)
    c = _raw['C']['meas']
    top_depth = np.mean([(_raw[k]['meas']['yB'] - _raw[k]['meas']['cornice_front']) * _plan[k]['k'][1] for k in 'AB'])
    kC = top_depth / c['depth']
    _plan['C'] = dict(k=(kC, kC, kC))
    # D: height to the bay top; plan shrunk by the allowed limit toward the design's slimmer pier
    d = _raw['D']['meas']
    kzD = H / d['H']
    kpD = kzD * (1 - AXIS_LIMIT) * DESIGN.get('pier_plan', 1.0)
    _plan['D'] = dict(k=(kpD, kpD, kzD))
    LOG['plan'] = dict(pitch=P, A=_plan['A'], B=_plan['B'], C=_plan['C'], D=_plan['D'], needed_rel_stretch=R,
                       plinth_top=pt, cornice_bottom=cb, cornice_front=cf, top_depth=float(top_depth),
                       wall_thickness={'A': a['t'] * kyA, 'B': tB})
    for k in 'ABCD':
        kk = _plan[k]['k']
        u = (kk[0] * kk[1] * kk[2]) ** (1 / 3)
        LOG[k]['factors'] = dict(uniform=u, per_axis=[v / u for v in kk], k=kk)
        say(k, 'scale x %.3f y %.3f z %.3f (uniform %.3f; per-axis %s)' % (kk[0], kk[1], kk[2], u,
            ' '.join('%+.1f%%' % (100 * (v / u - 1)) for v in kk)))
    say('pitch %.3f m; A sinks %.3f m; plinth tops A %.3f B %.3f; cornice bottoms A %.3f B %.3f; cornice fronts %s; wall '
        'thickness A %.3f B %.3f' % (P, sA, pt['A'], pt['B'], cb['A'], cb['B'], cf, a['t'] * kyA, tB))
    return _plan


# ----------------------------------------------------------------------------------------------------- the modules
class Module:
    def __init__(self, kind, obj, width, depth, height, sink=0.0):
        self.kind, self.obj, self.mesh = kind, obj, obj.data
        self.width, self.depth, self.height, self.sink = width, depth, height, sink
        self.trimmed = False


def load(name, col=None):
    """Import one module (kind 'A'..'D' or its folder name), orient it, scale it to the plan and place it in its frame."""
    kind = next((k for k, v in NAMES.items() if name in (k, v)), None)
    if kind in _mods:
        return _mods[kind]
    col = col or C.collection('COL_ModSource')
    pl = plan(col)
    r = _raw[kind]
    ob, m = r['obj'], r['meas']
    me = ob.data
    kx, ky, kz = pl[kind]['k']
    if kind in 'AB':
        # left cut plane to x = 0, wall field front to y = 0, foot to z = 0
        me.transform(Matrix.Translation(Vector((-m['xl'], -m['yF'], 0))))
        me.transform(Matrix.Diagonal((kx, ky, kz, 1.0)))
        mod = Module(kind, ob, pl['P'], m['t'] * ky, m['H'] * kz, sink=pl[kind]['sink'])
        mod.cut = (0.0, pl['P'])
    elif kind == 'C':
        me.transform(Matrix.Translation(Vector((0, -m['yfront'], 0))))
        me.transform(Matrix.Diagonal((kx, ky, kz, 1.0)))
        mod = Module(kind, ob, (m['hi'][0] - m['lo'][0]) * kx, m['depth'] * ky, m['H'] * kz)
    else:
        me.transform(Matrix.Translation(Vector((0, -m['shaft_front'], 0))))
        me.transform(Matrix.Diagonal((kx, ky, kz, 1.0)))
        mod = Module(kind, ob, (m['hi'][0] - m['lo'][0]) * kx, (m['hi'][1] - m['lo'][1]) * ky, m['H'] * kz)
        mod.cap_front = (m['cap_front'] - m['shaft_front']) * ky
        mod.centre_y = ((m['lo'][1] + m['hi'][1]) / 2 - m['shaft_front']) * ky   # the pier's own axis, for quarter turns
        mod.shaft_half = m['shaft_half'] * kx
        mod.half = m['half'] * kx
    me.update()
    ob.hide_render = True
    ob.hide_set(True)
    _mods[kind] = mod
    return mod


def _cut_and_cap(me, planes):
    """Cut the mesh on planes [(value, keep_sign, axis)] (axis 0 = x, 1 = y; keep_sign +1 keeps the side above the
    value), drop the outer part, close the openings.  Returns stats per plane: faces before/after, cap faces."""
    bm = bmesh.new()
    bm.from_mesh(me)
    uv = bm.loops.layers.uv.active
    out = []
    for pl in planes:
        x, keep = pl[0], pl[1]
        axis = pl[2] if len(pl) > 2 else 0
        no = Vector((0, 0, 0))
        no[axis] = -keep                    # bisect clears the side the normal points to
        co = Vector((0, 0, 0))
        co[axis] = x
        n0 = len(bm.faces)
        res = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-6,
                                     plane_co=co, plane_no=no, clear_outer=True, clear_inner=False)
        bnd = [e for e in res['geom_cut'] if isinstance(e, bmesh.types.BMEdge) and e.is_valid and e.is_boundary]
        cap = []
        if bnd:
            got = bmesh.ops.triangle_fill(bm, use_beauty=True, use_dissolve=False, edges=bnd, normal=no)
            cap = [f for f in got['geom'] if isinstance(f, bmesh.types.BMFace)]
        caps = set(cap)
        for f in cap:
            f.normal_update()
            if f.normal.dot(no) < 0:
                f.normal_flip()
            f.smooth = False
            if uv:
                for lp in f.loops:
                    other = next((o for o in lp.vert.link_loops if o.face not in caps), None)
                    if other:
                        lp[uv].uv = other[uv].uv
        out.append(dict(axis='xyz'[axis], at=x, faces_before=n0, faces_after=len(bm.faces) - len(cap), cap_faces=len(cap), open_edges=len(bnd)))
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    me.update()
    return out


def back_plane():
    """The common back plane of A and B (bay frame y), used when the back is trimmed for back-to-back walls."""
    return min(_mods[k].depth for k in 'AB' if k in _mods)


def trim(module, merlons=3, back=False):
    """Cut the joint ends flat on exact planes and close them.  A, B: x = 0 and x = pitch (and, with back=True, the
    back on the common plane y = back_plane(), as modules.md's cut joint face for back-to-back walls).  C: one merlon
    unit of width pitch / merlons, the merlon centred, moved to x = 0..unit.  D is not trimmed (its back is buried)."""
    if module.trimmed or module.kind == 'D':
        return module
    me = module.mesh
    k = module.kind
    if k in 'AB':
        m = _raw[k]['meas']
        e = _plan.get('end_cut', 0.0)
        planes = [(e, 1), (module.width - e, -1)]
        if back:
            yb = back_plane()
            planes.append((yb, -1, 1))
            LOG[k]['back_cut_m'] = module.depth - yb
            module.depth = yb
        st = _cut_and_cap(me, planes)
        if e:
            me.transform(Matrix.Translation(Vector((-e, 0, 0))))
            me.update()
            module.width -= 2 * e
        kx = _plan[k]['k'][0]
        LOG[k]['trim'] = dict(planes=st, cut_m={band: [v * kx for v in vals] for band, vals in m['cut_by_band'].items()})
        say(k, 'trim (metres cut at right, left end per band):', {b: ['%.3f' % (v * kx) for v in vv] for b, vv in m['cut_by_band'].items()},
            'caps', [s['cap_faces'] for s in st], 'open edges', [s['open_edges'] for s in st])
    else:
        c = _raw['C']['meas']
        kx = _plan['C']['k'][0]
        unit = _plan['P'] / merlons
        cands = []
        for mm in c['merlons']:
            cx = (mm['x'][0] + mm['x'][1]) / 2 * kx
            lo_, hi_ = cx - unit / 2, cx + unit / 2
            margin = min(lo_ - c['base_x'][0] * kx, c['base_x'][1] * kx - hi_)
            others = [o for o in c['merlons'] if o is not mm]
            clash = any(o['x'][1] * kx > lo_ and o['x'][0] * kx < hi_ for o in others)
            if not clash and margin >= 0:
                cands.append((cx, mm, margin))
        if not cands:
            raise RuntimeError('no merlon unit of %.2f m fits in the parapet' % unit)
        spare = me.copy() if len(cands) > 1 else None
        units = []
        for i, (cx, mm, margin) in enumerate(cands[:2]):
            mesh = me if i == 0 else spare
            st = _cut_and_cap(mesh, [(cx - unit / 2, 1), (cx + unit / 2, -1)])
            mesh.transform(Matrix.Translation(Vector((-(cx - unit / 2), 0, 0))))
            mesh.update()
            mw = (mm['x'][1] - mm['x'][0]) * kx
            units.append(dict(unit=unit, merlon_width=mw, gap=unit - mw, planes=st, merlon_used=mm, margin=margin))
            if i == 0:
                module.width = unit
            else:
                mesh.name = 'SM_Mod_C2'
                ob = bpy.data.objects.new('SM_Mod_C2_src', mesh)
                module.obj.users_collection[0].objects.link(ob)
                ob.hide_render = True
                ob.hide_set(True)
                m2 = Module('C', ob, unit, module.depth, module.height)
                m2.trimmed = True
                _mods['C2'] = m2
        LOG['C']['trim'] = dict(units=units)
        say('C: %d unit(s) of %.3f m, merlon %.3f m wide (gap %.3f)' % (len(units), unit, units[0]['merlon_width'], units[0]['gap']))
    module.trimmed = True
    return module


def kit(col=None, merlons=3, back=False, pitch=None):
    """Load and trim all four once.  back=True also trims A and B's backs flat (for back-to-back walls).
    pitch: a shorter bay pitch in metres; the plain ends of A and B are cut back evenly to reach it."""
    col = col or C.collection('COL_ModSource')
    for k in 'ABCD':
        load(k, col)
    if pitch and 'end_cut' not in _plan and pitch < _plan['P']:
        _plan['end_cut'] = (_plan['P'] - pitch) / 2
        _plan['P_full'] = _plan['P']
        _plan['P'] = pitch
        LOG['pitch'] = dict(full=_plan['P_full'], used=pitch, end_cut=_plan['end_cut'])
        say('pitch %.3f m (ends cut back %.3f m each)' % (pitch, _plan['end_cut']))
    for k in 'ABC':
        trim(_mods[k], merlons=merlons, back=back)
    _plan['back_trimmed'] = back
    return _mods


def fill_pits(kinds=None, depth=0.004, radius=0.035, grow_m=0.02, max_area=0.02, relax_iters=90):
    """Close the small pits of the generated meshes (see patch notes in walls/patch_modkit4.py).
    depth: how far below the smoothed surface a vertex must lie to count as dented (metres); radius: the smoothing
    radius (metres); max_area: the largest dent patch that is still a pit (square metres of surface); grow_m: how far
    a pit patch is grown so that its rim lies on the true face.  Vertices on cut faces are never moved.
    Call after kit() and before share_top().  Returns per-module counts."""
    import time
    out = {}
    for k in (kinds or list(_mods.keys())):
        me = _mods[k].mesh
        t0 = time.time()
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
        el = np.linalg.norm(co[a] - co[b], axis=1)
        elen = float(np.median(el))
        par_ = np.empty(len(me.polygons), dtype=np.float64)
        me.polygons.foreach_get('area', par_)
        area = float(par_.sum())
        s_iters = int(math.ceil((radius / elen) ** 2 / 0.5))
        g_rings = max(1, int(math.ceil(grow_m / elen)))
        m_verts = int(max_area * n / max(area, 1e-6))
        r_iters = int(relax_iters * max(1.0, (0.0096 / elen) ** 2))
        # frozen: vertices on long edges (the flat caps of the cuts) and their neighbours
        frozen = np.zeros(n, dtype=bool)
        long_e = el > 5 * elen
        frozen[a[long_e]] = True
        frozen[b[long_e]] = True
        f2 = frozen.copy()
        f2[a[frozen[b]]] = True
        f2[b[frozen[a]]] = True
        frozen = f2

        def avg(pts, ea=a, eb=b):
            acc = np.empty_like(pts)
            for ax in range(3):
                acc[:, ax] = (np.bincount(ea, weights=pts[eb, ax], minlength=n)
                              + np.bincount(eb, weights=pts[ea, ax], minlength=n))
            return acc / deg[:, None]
        sm = co.copy()
        for _ in range(s_iters):
            sm += 0.5 * (avg(sm) - sm)
        dent = ((sm - co) * nr).sum(1)
        flag = (dent > depth) & ~frozen
        fe = ed[flag[a] & flag[b]]
        par = list(range(n))

        def find(x):
            while par[x] != x:
                par[x] = par[par[x]]
                x = par[x]
            return x
        for x, y in fe.tolist():
            rx, ry = find(x), find(y)
            if rx != ry:
                par[rx] = ry
        idx = np.nonzero(flag)[0]
        roots = np.fromiter((find(i) for i in idx.tolist()), dtype=np.int64, count=len(idx))
        size = np.bincount(roots, minlength=n)
        pit = np.zeros(n, dtype=bool)
        pit[idx] = size[roots] <= m_verts
        n_pits = int((size[np.unique(roots)] <= m_verts).sum())
        core = int(pit.sum())
        big = (flag & ~pit) | frozen
        for _ in range(g_rings):
            g = np.zeros(n, dtype=bool)
            g[a[pit[b]]] = True
            g[b[pit[a]]] = True
            pit |= g & ~big
        touch = pit[a] | pit[b]
        a2, b2 = a[touch], b[touch]
        pts = co.copy()
        for _ in range(r_iters):
            pts[pit] = avg(pts, a2, b2)[pit]
        moved = np.linalg.norm(pts - co, axis=1)
        me.vertices.foreach_set('co', pts.ravel())
        for name in ('custom_normal', 'sharp_edge'):
            if name in me.attributes:
                me.attributes.remove(me.attributes[name])
        me.update()
        out[k] = dict(verts=n, edge_m=elen, area_m2=area, smooth_iters=s_iters, rings=g_rings, max_verts=m_verts,
                      dented=int(flag.sum()), pits=n_pits, pit_verts=core, relaxed=int(pit.sum()),
                      max_move_m=float(moved.max()), seconds=round(time.time() - t0, 1))
        say(k, 'pits filled: %d patches (%d vertices, %d relaxed) of %d dented; edge %.1f mm, %d smoothing steps, '
               'pit limit %d vertices; largest move %.3f m; %.1f s' % (
                   n_pits, core, int(pit.sum()), int(flag.sum()), elen * 1000, s_iters, m_verts, float(moved.max()),
                   time.time() - t0))
    LOG['pits'] = dict(depth=depth, radius=radius, max_area=max_area, modules=out)
    return out


def _opening_centre(me, z0=1.2, z1=1.8):
    """x of the middle of the widest gap in the mesh between two heights (the arch opening of B)."""
    pts = _pts(me)
    s = (pts[:, 2] > z0) & (pts[:, 2] < z1)
    x = np.sort(pts[s, 0])
    i = int(np.argmax(np.diff(x)))
    return float((x[i] + x[i + 1]) / 2), float(x[i + 1] - x[i])


def share_top(z_band=3.60, z_field=3.66, corbel_from=3.05, corbel_back=0.012, corbels=False):
    """One wall top for every bay.  A's cornice band (everything from z_band up) becomes module 'T'; B is cut at
    z_field (a bed joint of its own, just behind the foot of A's roll moulding) and wears it.
    corbels=True: A keeps its end corbels and B gets a copy of them (module 'U': what stands in front of the field face
    between corbel_from and z_band).  corbels=False: nobody has them; A is cut at corbel_from and its field between
    there and z_band is kept from behind the corbels (module 'M').  Heights are in the wall's frame (floor = 0).
    Call after kit() (and fill_pits) and before wall()."""
    if 'T' in _mods:
        return _mods['T']
    a, b = _mods['A'], _mods['B']
    col = a.obj.users_collection[0]
    zs = a.sink
    stats = {}

    def piece(kind, planes):
        me = a.mesh.copy()
        me.name = 'SM_Mod_%s' % kind
        ob = bpy.data.objects.new('SM_Mod_%s_src' % kind, me)
        col.objects.link(ob)
        ob.hide_render = True
        ob.hide_set(True)
        stats[kind] = _cut_and_cap(me, planes)
        m = Module(kind, ob, a.width, a.depth, a.height, sink=a.sink)
        m.trimmed = True
        _mods[kind] = m
    piece('T', [(z_band + zs, 1, 2)])
    if corbels:
        piece('U', [(corbel_from + zs, 1, 2), (z_band + zs, -1, 2), (corbel_back, -1, 1)])
    else:
        piece('M', [(corbel_from + zs, 1, 2), (z_band + zs, -1, 2), (corbel_back, 1, 1)])
        stats['A'] = _cut_and_cap(a.mesh, [(corbel_from + zs, -1, 2)])
    stats['B'] = _cut_and_cap(b.mesh, [(z_field + b.sink, -1, 2)])
    b.height = z_field
    _plan['shared_top'] = 'corbels' if corbels else 'plain'
    LOG['shared_top'] = dict(z_band=z_band, z_field=z_field, corbel_from=corbel_from, corbel_back=corbel_back,
                             corbels=corbels, cuts=stats)
    say('shared top (%s): band from %.2f m, B cut at %.2f m' % (_plan['shared_top'], z_band, z_field))
    return _mods['T']


# --------------------------------------------------------------------------------------------------------- the wall
def _inst(mod, col, name, parent, loc):
    o = bpy.data.objects.new(name, mod.mesh)
    col.objects.link(o)
    o.parent = parent
    o.location = loc
    return o


def wall(col, at=(0, 0, 0), yaw=0.0, bays='ABBA', parapet=True, piers=True, merlons=3, double=False,
         back_parapet=False, name='Wall', pier_turns=None, mirror=False):
    """Bays end to end (centred on `at`, front face of the wall field through `at`, facing -y turned by `yaw` degrees),
    a pier on every joint and at both ends, parapet units on top (their front flush with the cornice front, a crenel
    centred over every pier).  double=True sets a second row of the same bays back to back (the kit must have been
    made with back=True), with its own piers; back_parapet adds a parapet there.  pier_turns: quarter turns per pier.
    mirror=True mirrors every second bay of a kind (render only: a mirrored instance must be flipped before export).
    Returns the root empty."""
    kit(merlons=merlons, back=double)
    if double and not _plan.get('back_trimmed'):
        raise RuntimeError('double walls need kit(back=True) before the first wall')
    seq = list(bays)
    P = _plan['P']
    root = bpy.data.objects.new('EMPTY_%s' % name, None)
    col.objects.link(root)
    root.location = at
    root.rotation_euler = (0, 0, math.radians(yaw))
    x0 = -len(seq) * P / 2
    yc = float(np.mean(list(_plan['cornice_front'].values())))
    top = _plan.get('shared_top')
    if top:
        yc = float(_plan['cornice_front']['A'])
    extra = {'A': ('M', 'T') if top == 'plain' else (),
             'B': ('T',) if top == 'plain' else (('T', 'U') if top else ())}
    T = back_plane() if double else 0.0
    sides = [(0, 1)] + ([(1, -1)] if double else [])
    for side, sgn in sides:
        tag = '' if side == 0 else 'Back'

        def put(m, nm, x, y, z, flip=False):
            # side 0: as given; side 1: turned half a turn, front facing +y, back on the shared back plane, same x span
            if side == 0:
                o = _inst(m, col, nm, root, (x + (m.width if flip else 0.0), y, z))
            else:
                w = 0.0 if m.kind == 'D' else m.width
                o = _inst(m, col, nm, root, (x + (0.0 if flip else w), 2 * T - y, z))
                o.rotation_euler = (0, 0, math.pi)
            if flip:
                o.scale = (-1, 1, 1)
            return o
        seen = {}
        for i, k in enumerate(seq):
            m = _mods[k]
            flip = bool(mirror) and seen.get(k, 0) % 2 == 1
            seen[k] = seen.get(k, 0) + 1
            parts = [put(m, 'SM_%s_%sBay%d_%s' % (name, tag, i, k), x0 + i * P, 0, -m.sink, flip)]
            for kk in extra.get(k, ()):
                tm = _mods[kk]
                parts.append(put(tm, 'SM_%s_%sTop%d_%s' % (name, tag, i, kk), x0 + i * P, 0, -tm.sink, flip))
            if k == 'B' and side == 1:
                if 'opening' not in _plan:
                    _plan['opening'] = _opening_centre(m.mesh)
                    say('B opening centre %.3f of %.3f (width %.3f)' % (_plan['opening'][0], P, _plan['opening'][1]))
                    LOG['opening'] = dict(centre=_plan['opening'][0], width=_plan['opening'][1])
                dx = (2 * _plan['opening'][0] - P) * (-1 if flip else 1)   # line the back opening up with the front
                for o in parts[:1]:
                    o.location.x += dx
        if piers:
            d = _mods['D']
            for j in range(len(seq) + 1):
                # pier_turns: quarter turns about the pier's own axis, so a different face shows on each joint
                q = (pier_turns[(j + (2 if side else 0)) % len(pier_turns)] if pier_turns else 0) % 4
                ang = q * math.pi / 2 + (math.pi if side else 0.0)
                cy = d.centre_y
                cyw = (-DESIGN['pier_proud'] + cy) if side == 0 else (2 * T + DESIGN['pier_proud'] - cy)
                o = _inst(d, col, 'SM_%s_%sPier%d' % (name, tag, j), root,
                          (x0 + j * P + cy * math.sin(ang), cyw - cy * math.cos(ang), 0))
                o.rotation_euler = (0, 0, ang)
        if parapet and (side == 0 or back_parapet):
            cs = [_mods['C']] + ([_mods['C2']] if 'C2' in _mods else [])
            for j in range(len(seq) * merlons):
                c = cs[j % len(cs)]
                put(c, 'SM_%s_%sParapet%02d' % (name, tag, j), x0 + j * c.width, yc, DESIGN['height'])
    bpy.context.view_layer.update()
    LOG['wall'] = dict(bays=''.join(seq), pitch=P, length=len(seq) * P, merlons_per_bay=merlons, double=double,
                       thickness=2 * T if double else _mods['A'].depth, parapet_front=yc, mirror=bool(mirror))
    return root


# --------------------------------------------------------------------------------------------------------- the tone
def _hsv(rgb):
    r, g, b = rgb
    mx, mn = max(rgb), min(rgb)
    v = mx
    s = 0 if mx <= 0 else (mx - mn) / mx
    if mx == mn:
        h = 0.0
    elif mx == r:
        h = ((g - b) / (mx - mn)) % 6
    elif mx == g:
        h = (b - r) / (mx - mn) + 2
    else:
        h = (r - g) / (mx - mn) + 4
    return h / 6.0, s, v


def _sock(node, name, kind, out=False):
    return next(s for s in (node.outputs if out else node.inputs) if s.name == name and s.type == kind)


def clean_albedo(kinds='ABCD', dark=0.92, lift=0.7, grey=(0.50, 0.62), gold=(0.76, 0.84), sat_cap=0.07):
    """Tone rules on the generated albedo, before match_tone (they change no form):
    - every module: painted darkness (pit and joint paint) is lifted toward the stone.  Values under dark x the
      module's median value move `lift` of the way up to that floor.
    - D: the greyer patch blocks (saturation under grey[0]..grey[1], measured in linear HSV) take the stone's own
      saturation and value.
    The gold ring's mask (saturation over gold[0]..gold[1]) is kept for keep_gold()."""
    table = {}
    for k in kinds:
        me = _mods[k].mesh
        col, vi = _loop_colours(me, step=9)
        mx, mn = col.max(1), col.min(1)
        sat = np.where(mx > 1e-6, (mx - mn) / np.maximum(mx, 1e-6), 0)
        main = sat >= grey[1]
        hue_all = np.where(mx - mn > 1e-6, ((col[:, 1] - col[:, 2]) / np.maximum(mx - mn, 1e-6)) / 6.0, 0.0)
        h_main = float(np.median(hue_all[main & (col[:, 0] >= col[:, 1]) & (col[:, 1] >= col[:, 2])]))
        v_med = float(np.median(mx))
        s_main, v_main = float(np.median(sat[main])), float(np.median(mx[main]))
        low = (sat >= grey[0] - 0.08) & (sat < grey[0] + 0.04)
        v_low = float(np.median(mx[low])) if low.sum() > 50 else v_main
        mat = me.materials[0]
        nt = mat.node_tree
        b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
        sock = b.inputs['Base Color']
        src = sock.links[0].from_socket
        sep = nt.nodes.new('ShaderNodeSeparateColor')
        sep.mode = 'HSV'
        sep.name = 'MODKIT_CleanSplit'
        nt.links.new(src, sep.inputs[0])
        H, S, V = sep.outputs[0], sep.outputs[1], sep.outputs[2]

        def math_(op, a, b_, c=None):
            n = nt.nodes.new('ShaderNodeMath')
            n.operation = op
            for i, v in enumerate((a, b_, c)):
                if v is None:
                    continue
                if isinstance(v, (int, float)):
                    n.inputs[i].default_value = v
                else:
                    nt.links.new(v, n.inputs[i])
            return n.outputs[0]

        def ramp(val, lo, hi, a, b_):
            n = nt.nodes.new('ShaderNodeMapRange')
            n.interpolation_type = 'SMOOTHSTEP'
            nt.links.new(val, n.inputs['Value'])
            n.inputs['From Min'].default_value, n.inputs['From Max'].default_value = lo, hi
            n.inputs['To Min'].default_value, n.inputs['To Max'].default_value = a, b_
            return n.outputs['Result']

        s2, v2, h2 = S, V, H
        g = None
        if k == 'D' and gold:
            # the gold ring: very saturated AND inside the ring's own height band (pit paint is as saturated)
            z = _pts(me)[vi, 2]
            hot = z[sat > (gold[0] + gold[1]) / 2]
            hist, edges = np.histogram(hot, bins=int(max(4, (z.max() - z.min()) / 0.04)), range=(z.min(), z.max()))
            pk = int(np.argmax(hist))
            lo_i = hi_i = pk
            while lo_i > 0 and hist[lo_i - 1] > 0.3 * hist[pk]:
                lo_i -= 1
            while hi_i < len(hist) - 1 and hist[hi_i + 1] > 0.3 * hist[pk]:
                hi_i += 1
            zr = (float(edges[lo_i]), float(edges[hi_i + 1]))
            tc = nt.nodes.new('ShaderNodeTexCoord')
            sp = nt.nodes.new('ShaderNodeSeparateXYZ')
            nt.links.new(tc.outputs['Object'], sp.inputs[0])
            band = math_('MULTIPLY', ramp(sp.outputs['Z'], zr[0] - 0.04, zr[0], 0.0, 1.0),
                         ramp(sp.outputs['Z'], zr[1], zr[1] + 0.04, 1.0, 0.0))
            g = math_('MULTIPLY', ramp(S, gold[0], gold[1], 0.0, 1.0), band)
            g.node.name = 'MODKIT_GoldMask'
        if k == 'D' and grey:
            m = ramp(S, grey[0], grey[1], 1.0, 0.0)
            s2 = math_('MULTIPLY_ADD', math_('SUBTRACT', s_main, S), m, S)
            v2 = math_('MULTIPLY', V, math_('MULTIPLY_ADD', m, v_main / max(1e-4, v_low) - 1.0, 1.0))
            h2 = math_('MULTIPLY_ADD', math_('SUBTRACT', h_main, H), m, H)
        floor = dark * v_med
        v3 = math_('MULTIPLY_ADD', math_('MAXIMUM', math_('SUBTRACT', floor, v2), 0.0), lift, v2)
        dk = ramp(v2, 0.55 * floor, floor, 1.0, 0.0)                    # 1 in the painted darks
        s2 = math_('MULTIPLY_ADD', math_('SUBTRACT', s_main, s2), math_('MULTIPLY', dk, lift), s2)
        comb = nt.nodes.new('ShaderNodeCombineColor')
        comb.mode = 'HSV'
        comb.name = 'MODKIT_CleanJoin'
        h2 = math_('MAXIMUM', h2, h_main - 0.006)                                # nothing pinker than the stone
        over = math_('MAXIMUM', math_('SUBTRACT', s2, s_main + sat_cap), 0.0)   # nothing more saturated than the stone
        if g is not None:
            over = math_('MULTIPLY', over, math_('SUBTRACT', 1.0, g))             # ... except the gold
        s2 = math_('SUBTRACT', s2, over)
        nt.links.new(h2, comb.inputs[0])
        nt.links.new(s2, comb.inputs[1])
        nt.links.new(v3, comb.inputs[2])
        nt.links.new(comb.outputs[0], sock)
        table[k] = dict(v_median=v_med, floor=floor, lift=lift, s_main=s_main, v_main=v_main, v_low=v_low)
        if k == 'D' and gold:
            table[k]['gold_share'] = float(((sat > (gold[0] + gold[1]) / 2) & (z >= zr[0]) & (z <= zr[1])).mean())
            table[k]['gold_band_m'] = zr
            table[k]['h_main'] = h_main
        say(k, 'clean: median value %.3f floor %.3f lift %.2f%s' % (v_med, floor, lift, (
'; grey blocks to sat %.3f, value x%.3f; gold share %.3f in band %s' % (s_main, v_main / max(1e-4, v_low), table[k].get('gold_share', 0), table[k].get('gold_band_m')))
            if k == 'D' else ''))
    LOG['clean'] = table
    return table


def keep_gold(kind='D', metallic=1.0, roughness=0.42, colour=(1.0, 0.78, 0.36), own=0.12):
    """After match_tone (and again after a paint layer): the gold ring (clean_albedo's mask) reads as metal: its
    colour is `colour` mixed with `own` of the texture's own, and it keeps the form's own normal (no dab facets)."""
    mat = _mods[kind].mesh.materials[0]
    nt = mat.node_tree
    mask = nt.nodes.get('MODKIT_GoldMask')
    split = nt.nodes.get('MODKIT_CleanSplit')
    if not mask or not split:
        return False
    b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    raw = split.inputs[0].links[0].from_socket
    sock = b.inputs['Base Color']
    mix = nt.nodes.new('ShaderNodeMix')
    mix.data_type = 'RGBA'
    gold = nt.nodes.new('ShaderNodeMix')
    gold.data_type = 'RGBA'
    _sock(gold, 'Factor', 'VALUE').default_value = own
    _sock(gold, 'A', 'RGBA').default_value = (colour[0], colour[1], colour[2], 1.0)
    nt.links.new(raw, _sock(gold, 'B', 'RGBA'))
    nt.links.new(mask.outputs[0], _sock(mix, 'Factor', 'VALUE'))
    nt.links.new(sock.links[0].from_socket, _sock(mix, 'A', 'RGBA'))
    nt.links.new(_sock(gold, 'Result', 'RGBA', out=True), _sock(mix, 'B', 'RGBA'))
    nt.links.new(_sock(mix, 'Result', 'RGBA', out=True), sock)
    ns = b.inputs['Normal']
    if ns.is_linked:
        geo = nt.nodes.new('ShaderNodeNewGeometry')
        nm = nt.nodes.new('ShaderNodeMix')
        nm.data_type = 'VECTOR'
        nt.links.new(mask.outputs[0], _sock(nm, 'Factor', 'VALUE'))
        nt.links.new(ns.links[0].from_socket, _sock(nm, 'A', 'VECTOR'))
        nt.links.new(geo.outputs['Normal'], _sock(nm, 'B', 'VECTOR'))
        nt.links.new(_sock(nm, 'Result', 'VECTOR', out=True), ns)
    for name, value in (('Metallic', metallic), ('Roughness', roughness)):
        s = b.inputs[name]
        mx = nt.nodes.new('ShaderNodeMix')
        mx.data_type = 'FLOAT'
        nt.links.new(mask.outputs[0], _sock(mx, 'Factor', 'VALUE'))
        a = _sock(mx, 'A', 'VALUE')
        if s.is_linked:
            nt.links.new(s.links[0].from_socket, a)
        else:
            a.default_value = s.default_value
        _sock(mx, 'B', 'VALUE').default_value = value
        nt.links.new(_sock(mx, 'Result', 'VALUE', out=True), s)
    say(kind, 'gold ring keeps its colour; metallic %.2f roughness %.2f' % (metallic, roughness))
    return True


def describe_materials(kinds='ABCD'):
    """What the generated materials carry (which Principled inputs have a texture), for the log."""
    out = {}
    for k in kinds:
        mat = _mods[k].mesh.materials[0]
        b = next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
        d = {}
        for name in ('Base Color', 'Metallic', 'Roughness', 'Normal'):
            s = b.inputs[name]
            d[name] = ('linked from ' + s.links[0].from_node.type) if s.is_linked else (
                'value %s' % (round(s.default_value, 3) if isinstance(s.default_value, float) else 'colour'))
        imgs = [(n.image.name, tuple(n.image.size), n.image.colorspace_settings.name) for n in mat.node_tree.nodes
                if n.type == 'TEX_IMAGE' and n.image]
        out[k] = dict(inputs=d, images=imgs)
        say(k, 'material:', d, imgs)
    LOG['materials'] = out
    return out


def match_tone(target=None, kinds='ABCD', shift=(0.0, 1.0, 1.0)):
    """Measure each module's mean albedo (texture under its surface), then add a hue/saturation/value node per material
    so all meet the target (default: the mean of the four, then moved by shift = (hue offset, saturation factor,
    value factor), e.g. toward the scene's other painted stone).  Returns the table."""
    table = {}
    for k in kinds:
        me = _mods[k].mesh
        col, vi = _loop_colours(me, step=5)
        mean = col.mean(0)
        table[k] = dict(mean_linear=mean.tolist(), hsv=_hsv(mean.tolist()))
    if target is None:
        hs = np.array([table[k]['hsv'] for k in kinds])
        target = (float(hs[:, 0].mean()), float(hs[:, 1].mean()), float(hs[:, 2].mean()))
    target = (target[0] + shift[0], target[1] * shift[1], min(1.0, target[2] * shift[2]))
    if os.environ.get('MK_TARGET_HSV'):                                # the final tone of an earlier run, so a swapped module does not move the others
        target = tuple(float(v) for v in os.environ['MK_TARGET_HSV'].split(','))
    for k in kinds:
        mat = _mods[k].mesh.materials[0]
        h, s, v = table[k]['hsv']
        nt = mat.node_tree
        b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
        sock = b.inputs['Base Color']
        src = sock.links[0].from_socket
        fl = float(os.environ.get('MK_FLAT_' + k, '0') or 0)            # 0..1: how far the generated colour is pulled to its mean
        if fl > 0:
            mx = nt.nodes.new('ShaderNodeMix')
            mx.data_type = 'RGBA'
            mx.inputs['Factor'].default_value = fl
            mx.inputs['B'].default_value = tuple(table[k]['mean_linear']) + (1.0,)
            nt.links.new(src, mx.inputs['A'])
            src = mx.outputs['Result']
        hs = nt.nodes.new('ShaderNodeHueSaturation')
        hs.name = 'MODKIT_Tone'
        hs.inputs['Hue'].default_value = 0.5 + (target[0] - h)
        hs.inputs['Saturation'].default_value = target[1] / max(1e-4, s)
        hs.inputs['Value'].default_value = target[2] / max(1e-4, v)
        nt.links.new(src, hs.inputs['Color'])
        nt.links.new(hs.outputs['Color'], sock)
        table[k]['node'] = dict(hue=0.5 + (target[0] - h), sat=target[1] / max(1e-4, s), val=target[2] / max(1e-4, v))
        say(k, 'albedo mean (linear) %s  hsv %.3f %.3f %.3f -> hue %+.3f sat x%.3f val x%.3f' % (
            ' '.join('%.3f' % c for c in table[k]['mean_linear']), h, s, v, target[0] - h,
            table[k]['node']['sat'], table[k]['node']['val']))
    LOG['tone'] = dict(target_hsv=target, shift=shift, modules=table)
    return table


def save_log(path):
    os.makedirs(os.path.dirname(path), exist_ok=True)

    def clean(o):
        if isinstance(o, dict):
            return {str(k): clean(v) for k, v in o.items()}
        if isinstance(o, (list, tuple)):
            return [clean(v) for v in o]
        if isinstance(o, (np.floating, float)):
            return round(float(o), 4)
        return o
    json.dump(clean(LOG), open(path, 'w'), indent=1)
