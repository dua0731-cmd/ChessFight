"""Makes a generated piece light enough for the game the way the map skill does it (references/modeling.md section 6, lighten-lod-export.md): weld, collapse to a few
triangles, a new UV, the generated colour, shape and polish baked into pictures. No light or shadow goes into the colour. Needs bpy. (The rook rampart's light.py,
with one picture more: what is metal and how rough it is.)
"""

import bpy
import numpy as np
import soup as S
from scipy import ndimage, sparse
from scipy.sparse import csgraph


def _mesh(name, s, uv=True):
    n = len(s)
    me = bpy.data.meshes.new(name)
    v, idx = np.unique(np.round(s.P.reshape(-1, 3), 5), axis=0, return_inverse=True)
    t = idx.reshape(-1, 3)
    ok = (t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 2] != t[:, 0])
    t, n = t[ok], int(ok.sum())
    me.vertices.add(len(v))
    me.vertices.foreach_set("co", v.astype(np.float32).ravel())
    me.loops.add(3 * n)
    me.loops.foreach_set("vertex_index", t.astype(np.int32).ravel())
    me.polygons.add(n)
    me.polygons.foreach_set("loop_start", np.arange(0, 3 * n, 3, dtype=np.int32))
    if uv:
        me.uv_layers.new(name="UVMap").data.foreach_set("uv", s.UV[ok].astype(np.float32).ravel())
    me.update(calc_edges=True)
    me.validate()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    return o


def _only(*objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[-1]


def _floats(im):
    a = np.empty(im.size[0] * im.size[1] * 4, np.float32)
    im.pixels.foreach_get(a)
    return a.reshape(im.size[1], im.size[0], 4)[::-1, :, :3].copy()


def _srgb8(c):
    c = c.clip(0, 1)
    return (np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055) * 255 + 0.5).astype(np.uint8)


def _soup(o):
    me = o.data
    me.calc_loop_triangles()
    n = len(me.loop_triangles)
    tl, tv = np.empty(3 * n, np.int32), np.empty(3 * n, np.int32)
    me.loop_triangles.foreach_get("loops", tl)
    me.loop_triangles.foreach_get("vertices", tv)
    v = np.empty(3 * len(me.vertices), np.float32)
    me.vertices.foreach_get("co", v)
    uv = np.empty(2 * len(me.loops), np.float32)
    me.uv_layers[0].data.foreach_get("uv", uv)
    cn = np.empty(3 * len(me.loops), np.float32)
    me.corner_normals.foreach_get("vector", cn)
    return S.Soup(v.reshape(-1, 3)[tv].reshape(-1, 3, 3), cn.reshape(-1, 3)[tl].reshape(-1, 3, 3), uv.reshape(-1, 2)[tl].reshape(-1, 3, 2))


def _smooth(o, angle):
    o.data.polygons.foreach_set("use_smooth", np.ones(len(o.data.polygons), bool))
    o.data.set_sharp_from_angle(angle=np.radians(angle))


def _picture(name, a, srgb):
    im = bpy.data.images.new(name, a.shape[1], a.shape[0], alpha=False)
    im.colorspace_settings.name = "sRGB" if srgb else "Non-Color"
    px = np.ones((a.shape[0], a.shape[1], 4), np.float32)
    px[..., :3] = a[::-1].astype(np.float32) / 255
    im.pixels.foreach_set(px.ravel())
    im.pack()
    return im


def spots(tri, wide):
    """(rows, columns) of the spots of a picture `wide` across whose middles lie under a triangle given by its three (u, v)"""
    a, b, c = np.stack([tri[:, 0] * wide - 0.5, (1 - tri[:, 1]) * wide - 0.5], -1).astype(np.float64)
    x0, y0 = np.maximum(np.floor(np.minimum(np.minimum(a, b), c)).astype(int), 0)
    x1, y1 = np.minimum(np.ceil(np.maximum(np.maximum(a, b), c)).astype(int) + 1, wide)
    d = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
    if abs(d) < 1e-9 or x1 <= x0 or y1 <= y0:
        return np.empty(0, int), np.empty(0, int)
    X, Y = np.meshgrid(np.arange(x0, x1), np.arange(y0, y1))
    v = ((X - a[0]) * (c[1] - a[1]) - (Y - a[1]) * (c[0] - a[0])) / d
    w = ((b[0] - a[0]) * (Y - a[1]) - (b[1] - a[1]) * (X - a[0])) / d
    m = (v >= 0) & (w >= 0) & (v + w <= 1)
    return Y[m], X[m]


def under(uv, wide):
    """for every spot of a picture `wide` across the triangle it lies under, -1 where there is none"""
    m = np.full((wide, wide), -1, np.int32)
    for i, tri in enumerate(uv):
        m[spots(tri, wide)] = i
    return m


def layers(uv, wide=1024):
    """the projection now and then lays a fold over the rest of its own island (the lining at the back of a sleeve over the sleeve's front, both of which look forward): the layer
    each triangle has to go to so that none lies on another; neighbours stay together as far as they can"""
    edges = {}
    q = np.round(uv * 1e5).astype(np.int64)
    for i, (a, b, c) in enumerate(q.tolist()):
        for p, r in ((a, b), (b, c), (c, a)):
            edges.setdefault((min(tuple(p), tuple(r)), max(tuple(p), tuple(r))), []).append(i)
    beside = [[] for _ in uv]
    for v in edges.values():
        for i in v:
            beside[i] += [j for j in v if j != i]
    a, b = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
    size = np.abs(a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0])
    layer, taken = np.full(len(uv), -1), []
    for first in np.argsort(-size):
        line = [first] if layer[first] < 0 else []
        while line:
            i = line.pop(0)
            if layer[i] >= 0:
                continue
            at = spots(uv[i], wide)
            for k in range(len(taken) + 1):
                if k == len(taken):
                    taken.append(np.zeros((wide, wide), bool))
                if taken[k][at].sum() <= max(1, 0.05 * len(at[0])):
                    break
            taken[k][at] = True
            layer[i] = k
            line += [j for j in beside[i] if layer[j] < 0]
    return layer


def enlarged(o, centre, half, times):
    """the islands of an object's layout that lie mostly inside an ellipsoid (its middle and half sizes in the piece's own metres), made `times` as wide: that much finer
    a picture there, the packer makes room for them"""
    n = len(o.data.polygons)
    uv, at, P = np.empty(6 * n, np.float32), np.empty(3 * n, np.int32), np.empty(3 * len(o.data.vertices), np.float32)
    o.data.uv_layers[0].data.foreach_get("uv", uv)
    o.data.loops.foreach_get("vertex_index", at)
    o.data.vertices.foreach_get("co", P)
    uv, P = uv.reshape(-1, 3, 2), P.reshape(-1, 3)[at].reshape(-1, 3, 3)
    q = np.unique(np.round(uv.reshape(-1, 2) * 1e5).astype(np.int64), axis=0, return_inverse=True)[1].reshape(-1, 3)
    a, b = np.concatenate([q[:, 0], q[:, 1]]), np.concatenate([q[:, 1], q[:, 2]])
    island = csgraph.connected_components(sparse.coo_matrix((np.ones(len(a)), (a, b)), (q.max() + 1,) * 2), directed=False)[1][q[:, 0]]
    area = np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1)
    inside = np.linalg.norm((P.mean(1) - np.float32(centre)) / np.float32(half), axis=1) < 1
    wide = np.where(np.bincount(island, area * inside) > 0.5 * np.bincount(island, area), times, 1.0)[island]
    middle = np.stack([np.bincount(island, uv[..., k].mean(1)) for k in (0, 1)], 1)[island] / np.bincount(island)[island][:, None]
    uv = middle[:, None] + (uv - middle[:, None]) * wide[:, None, None]
    o.data.uv_layers[0].data.foreach_set("uv", uv.astype(np.float32).ravel())


def filled(a, known):
    """what is not known takes the nearest that is: no black from between the islands creeps into the smaller copies of a picture"""
    if known.all() or not known.any():
        return a
    y, x = ndimage.distance_transform_edt(~known, return_distances=False, return_indices=True)
    return a[y, x]


# how far out the baker's rays start (in reaches), and whether only a skin that looks at them counts: where a thin garment's light skin sinks under the dense one they
# would find its lining from behind; the last two are for places whose skin came inside out
LOOKS = ((1, True), (2, True), (4, True), (1, False), (4, False))


def lighten(high, base, normal, how, tris, size=1024, reach=0.05, crease=40, angle=66, samples=4, shape=True, light=None, relief_of=None, finer=None):
    """high: a dense soup; base, normal, how: its pictures (bytes; colour, OpenGL normals or None, metal and polish) -> (light soup, colour, normals, how): the
    colour `size` wide, the others half of it; shape: whether the normal picture is wanted; light: a soup to be reduced in place of the dense one; relief_of: a soup close
    round it whose shape the normal picture shows, in place of the dense one's; finer: (middle, half sizes, times) of a part that gets a finer picture"""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = samples
    sc.cycles.use_denoising = False
    sc.view_settings.view_transform = "Standard"
    hi, lo = _mesh("high", high), _mesh("low", light or high, uv=False)
    _only(lo)
    wide = float(np.ptp(high.P.reshape(-1, 3), axis=0).max())
    for weld in (0, 0.001, 0.002, 0.004, 0.008, 0.014, 0.02):  # a skin of many loose shreds does not collapse any further: then its points are drawn together first
        if len(lo.data.polygons) <= 1.15 * tris:
            break
        if weld:
            m = lo.modifiers.new("w", "WELD")
            m.merge_threshold = weld * wide
            bpy.ops.object.modifier_apply(modifier="w")
        m = lo.modifiers.new("d", "DECIMATE")
        m.ratio = min(1, tris / len(lo.data.polygons))
        m.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier="d")
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=np.radians(angle), island_margin=0.0, margin_method="SCALED")
    bpy.ops.object.mode_set(mode="OBJECT")
    uv = np.empty(2 * len(lo.data.loops), np.float32)
    lo.data.uv_layers[0].data.foreach_get("uv", uv)
    lay = layers(uv.reshape(-1, 3, 2))
    if lay.any():
        print("   %d of %d triangles lay on others of their island: laid beside it" % ((lay > 0).sum(), len(lay)))
        lo.data.uv_layers[0].data.foreach_set("uv", (uv.reshape(-1, 3, 2) + np.float32([1.5, 0]) * lay[:, None, None]).astype(np.float32).ravel())
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    if finer:
        bpy.ops.object.mode_set(mode="OBJECT")
        enlarged(lo, *finer)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.uv.select_all(action="SELECT")
    for rim in (6, 4, 3, 2, 1.5, 1):  # the packer runs over the picture's edge when islands and rims are too many for it: then narrower rims
        bpy.ops.uv.pack_islands(margin=rim / size, margin_method="FRACTION", rotate=True)
        bpy.ops.object.mode_set(mode="OBJECT")
        uv = np.empty(2 * len(lo.data.loops), np.float32)
        lo.data.uv_layers[0].data.foreach_get("uv", uv)
        if uv.max() < 1.0005 and uv.min() > -0.0005:
            break
        bpy.ops.object.mode_set(mode="EDIT")
    _smooth(hi, 180)
    _smooth(lo, crease * 2)
    mh = bpy.data.materials.new("high")
    mh.use_nodes = True
    nt = mh.node_tree
    nt.nodes.clear()
    t, k, e, out = (nt.nodes.new("ShaderNode" + n) for n in ("TexImage", "VectorMath", "Emission", "OutputMaterial"))
    k.inputs[1].default_value = (1, 1, 1)  # one more than the colour is, so that a spot no ray reached (0) is told from a black one
    side = nt.nodes.new("ShaderNodeNewGeometry")
    nt.links.new(t.outputs[0], k.inputs[0])
    nt.links.new(k.outputs[0], e.inputs[0])
    nt.links.new(e.outputs[0], out.inputs[0])
    hi.data.materials.append(mh)
    ml = bpy.data.materials.new("low")
    ml.use_nodes = True
    lo.data.materials.append(ml)
    node = ml.node_tree.nodes.new("ShaderNodeTexImage")
    ml.node_tree.nodes.active = node
    _only(hi, lo)

    def bake(kind, wide, reach):
        im = bpy.data.images.new(kind, wide, wide, alpha=False, float_buffer=True)
        im.colorspace_settings.name = "Non-Color"
        node.image = im
        bpy.ops.object.bake(type=kind, use_selected_to_active=True, cage_extrusion=reach, max_ray_distance=3 * reach, margin=8, margin_type="EXTEND")
        return _floats(im)

    laid, way = np.empty(2 * len(lo.data.loops), np.float32), np.empty(3 * len(lo.data.polygons), np.float32)
    lo.data.uv_layers[0].data.foreach_get("uv", laid)
    lo.data.polygons.foreach_get("normal", way)
    laid, way = laid.reshape(-1, 3, 2), way.reshape(-1, 3)

    def looked(wide):
        """a picture of the dense mesh's own (one more than it is), and at which look each of its spots was found"""
        a, step, tri, got = np.zeros((wide, wide, 3), np.float32), np.full((wide, wide), -1), under(laid, wide), {}
        for i, (far, only) in enumerate(LOOKS):
            lost = (tri >= 0) & (step < 0)
            if not lost.any():
                break
            if far not in got:
                got[far] = bake("EMIT", wide, far * reach)
            new = lost & (got[far].max(-1) > 0.5)
            if only:
                k.inputs[1].default_value = (2, 2, 2)
                nt.links.new(side.outputs["True Normal"], k.inputs[0])
                n = bake("EMIT", wide, far * reach) - 2
                k.inputs[1].default_value = (1, 1, 1)
                nt.links.new(t.outputs[0], k.inputs[0])
                new &= (n * way[tri]).sum(-1) > 0.1
            a[new], step[new] = got[far][new], i
        return a, step

    t.image = _picture("base", base, True)
    a, step = looked(size)
    colour = filled(_srgb8(a - 1), step >= 0)
    t.image = _picture("how", how, False)
    a, step = looked(size // 2)
    polish = filled(((a - 1).clip(0, 1) * 255 + 0.5).astype(np.uint8), step >= 0)
    relief = None
    if shape:
        b = nt.nodes.new("ShaderNodeBsdfDiffuse")  # the dense mesh's shape, not its flat emission
        nt.links.new(b.outputs[0], out.inputs[0])
        if normal is not None:
            t2, k2 = nt.nodes.new("ShaderNodeTexImage"), nt.nodes.new("ShaderNodeNormalMap")
            t2.image = _picture("normal", normal, False)
            nt.links.new(t2.outputs[0], k2.inputs["Color"])
            nt.links.new(k2.outputs[0], b.inputs["Normal"])
        if relief_of is not None:
            fine = _mesh("fine", relief_of, uv=False)
            _smooth(fine, 180)
            fine.data.materials.append(ml)
            _only(fine, lo)
            step[:] = 0
        relief = np.full((size // 2, size // 2, 3), (0.5, 0.5, 1.0), np.float32)
        for far in sorted({LOOKS[i][0] for i in np.unique(step[step >= 0])}):  # every spot at the look that found its colour
            m = np.isin(step, [i for i, (f, _) in enumerate(LOOKS) if f == far])
            relief[m] = bake("NORMAL", size // 2, far * reach)[m]
        relief[np.abs(np.linalg.norm(relief * 2 - 1, axis=-1) - 1) > 0.3] = (0.5, 0.5, 1.0)
        relief = held((filled(relief, step >= 0).clip(0, 1) * 255 + 0.5).astype(np.uint8))
    return _soup(lo), colour, relief, polish


def held(normals, least=0.5):
    """a normal picture without the spots that look away from their own triangle (they would be drawn black): none leans farther than `least` (its z)"""
    n = normals.astype(np.float32) / 127.5 - 1
    n /= np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-6)
    low = n[..., 2] < least
    level = n[..., :2] / np.maximum(np.linalg.norm(n[..., :2], axis=-1, keepdims=True), 1e-6) * np.sqrt(1 - least**2)
    n[low, :2], n[low, 2] = level[low], least
    return ((n * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8)
