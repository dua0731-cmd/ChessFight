"""Make a generated piece light enough for the game the way the map skill does it (references/modeling.md section 6, lighten-lod-export.md): weld, collapse to a
few triangles, a new UV, the generated colour and shape baked into two pictures. No light or shadow goes into the colour. Needs bpy.

How few: the carriage yard's castle, whose finish is the measure, has 11 to 26 triangles a square metre (gatehouse 15,000, a 7 m wall 4,792, a tower 2,106),
its pictures are 2048 (colour) and 1024 (normals), its LOD1 is half of that.
"""

import bpy
import numpy as np
import soup as S

import bmesh  # comes with bpy, after it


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


def _picture(name, size, srgb):
    im = bpy.data.images.new(name, size, size, alpha=False, float_buffer=not srgb)
    im.colorspace_settings.name = "sRGB" if srgb else "Non-Color"
    return im


def _pixels(im):
    a = np.empty(im.size[0] * im.size[1] * 4, np.float32)
    im.pixels.foreach_get(a)
    return (a.reshape(im.size[1], im.size[0], 4)[::-1, :, :3].clip(0, 1) * 255 + 0.5).astype(np.uint8)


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


FAR = 8.0  # a far copy's UV lies this many pictures to the right: the pictures repeat, so it looks the same, and who writes the models can tell it


def is_far(s):
    """which triangles of a soup come from a far copy: they are drawn without the normal picture"""
    return s.UV[:, :, 0].mean(1) > FAR / 2


def whole(colour, normal, s=None):
    """the empty ground of a baked piece's two pictures, and the few places of its own that no ray reached or that hit the wrong side of the dense model, take
    the nearest colour and shape that were baked. Else a triangle thinner than a dot of the picture looks up black, and the small copies of a picture,
    which the game draws from farther away, mix the black beside every piece into its seams: dashes and slits on the stones (PITFALLS 215).
    s: the piece's triangles; those thinner than a dot are told by their neighbours on the piece (untold), not by whatever lies near them in the picture"""
    from scipy.ndimage import distance_transform_edt

    def filled(pic, empty):
        return pic[tuple(distance_transform_edt(empty, return_distances=False, return_indices=True))] if empty.any() else pic

    n = normal.astype(np.float32) / 127.5 - 1
    empty = colour.max(-1) == 0
    pics = filled(colour, empty), filled(normal, (np.abs(np.linalg.norm(n, axis=-1) - 1) > 0.15) | (n[..., 2] < 0.1))
    return pics if s is None else untold(*pics, empty, s)


def spots(n):
    """points all over a triangle: the shares of its three corners"""
    q = [(i + 1 / 3, j + 1 / 3) for i in range(n) for j in range(n - i)] + [(i + 2 / 3, j + 2 / 3) for i in range(n - 1) for j in range(n - 1 - i)]
    return np.array([(a, b, n - a - b) for a, b in q], np.float32) / n


def untold(colour, normal, empty, s):
    """a triangle thinner than a dot was not baked at all. Its place in the picture takes the mean colour of the triangles round it on the piece and a level
    shape: what lies nearest in the picture may be another stone's edge, turned the other way, and draws a dark hair across a merlon's corner"""

    def dots(uv, shape, wide=0):
        h, w = shape[:2]
        x, y = (np.mod(uv[..., 0], 1) * w).astype(int), ((1 - np.mod(uv[..., 1], 1)) * h).astype(int)
        r = range(-wide, wide + 1)
        return np.stack([y + j for j in r for _ in r]).clip(0, h - 1), np.stack([x + i for _ in r for i in r]).clip(0, w - 1)

    at = lambda t, n: np.einsum("bk,tkc->tbc", spots(n), s.UV[t].astype(np.float64))  # noqa: E731
    bare = empty[dots(at(np.arange(len(s)), 7), empty.shape)][0].mean(1) > 0.95
    if not bare.any():
        return colour, normal
    _, corner = np.unique(np.round(s.P.reshape(-1, 3), 3), axis=0, return_inverse=True)
    corner = corner.reshape(-1, 3)
    told = np.flatnonzero(~bare)
    own = colour[dots(s.UV[told].mean(1), colour.shape)][0].astype(np.float32)
    colour, normal = colour.copy(), normal.copy()
    level = np.array([128, 128, 255], np.uint8)
    for t in np.flatnonzero(bare):
        n = int(np.clip(np.ptp(s.UV[t] % 1, 0).max() * empty.shape[0] * 2, 4, 60))  # so close that no dot under it is left out
        beside = np.isin(corner[told], corner[t]).any(1)
        for pic, value in ((colour, own[beside].mean(0) if beside.any() else None), (normal, level)):
            y, x = dots(at([t], n), pic.shape, 1)
            k = empty[y * (empty.shape[0] // pic.shape[0]), x * (empty.shape[1] // pic.shape[1])]
            if value is not None:
                pic[y[k], x[k]] = value
    return colour, normal


def true_normals(s, normal, n=5):
    """points all over a light soup with the dense model's own normals there, out of its normal picture -> (points, normals, the triangles' own directions)"""
    unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-20)  # noqa: E731
    B = spots(n)
    P, N, UV = (np.einsum("bk,tkc->tbc", B, a.astype(np.float64)) for a in (s.P, s.N, s.UV))
    N = unit(N)
    e, f, d, g = (np.asarray(a, np.float64) for a in (s.P[:, 1] - s.P[:, 0], s.P[:, 2] - s.P[:, 0], s.UV[:, 1] - s.UV[:, 0], s.UV[:, 2] - s.UV[:, 0]))
    side = np.where(d[:, 0] * g[:, 1] - d[:, 1] * g[:, 0] < 0, -1.0, 1.0)[:, None]
    T = np.repeat(((e * g[:, 1:2] - f * d[:, 1:2]) * side)[:, None], len(B), 1)
    T = unit(T - N * (N * T).sum(2, keepdims=True))
    h, w = normal.shape[:2]
    y, x = ((1 - np.mod(UV[..., 1], 1)) * h).astype(int).clip(0, h - 1), (np.mod(UV[..., 0], 1) * w).astype(int).clip(0, w - 1)
    m = normal[y, x].astype(np.float64) / 127.5 - 1
    out = unit(T * m[..., :1] + np.cross(N, T) * side[:, None] * m[..., 1:2] + N * m[..., 2:3])
    return P.reshape(-1, 3), out.reshape(-1, 3), np.repeat(unit(np.cross(e, f)), len(B), 0)


def told_anew(s, normal, N):
    """a light soup's normal picture as it has to be when its corners get other normals (N): every dot shows the same shape as before"""
    from scipy.ndimage import distance_transform_edt

    unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-20)  # noqa: E731
    h, w = normal.shape[:2]
    old, out, done = normal.astype(np.float64) / 127.5 - 1, np.zeros((h, w, 3)), np.zeros((h, w), bool)
    for P, A, C, UV in zip(s.P.astype(np.float64), s.N.astype(np.float64), N.astype(np.float64), s.UV.astype(np.float64)):
        q = np.stack([UV[:, 0] * w, (1 - UV[:, 1]) * h], 1) - 0.5  # in dots, their middles at whole numbers
        lo, hi = np.floor(q.min(0)).astype(int).clip(0, [w - 1, h - 1]), np.ceil(q.max(0)).astype(int).clip(0, [w - 1, h - 1])
        x, y = (a.ravel() for a in np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1)))
        (ax, ay), (bx, by) = q[1] - q[0], q[2] - q[0]
        d = ax * by - ay * bx
        if abs(d) < 1e-9:
            continue
        u, v = ((x - q[0, 0]) * by - (y - q[0, 1]) * bx) / d, ((y - q[0, 1]) * ax - (x - q[0, 0]) * ay) / d
        k = (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6)
        x, y, b = x[k], y[k], np.stack([1 - u - v, u, v], 1)[k]
        e, f, (gu, gv), (ku, kv) = P[1] - P[0], P[2] - P[0], UV[1] - UV[0], UV[2] - UV[0]
        side = -1.0 if gu * kv - gv * ku < 0 else 1.0
        along = (e * kv - f * gv) * side

        def frame(n):
            n = unit(b @ n)
            t = unit(along - n * (n @ along)[:, None])
            return t, np.cross(n, t) * side, n

        m = old[y, x]
        true = unit(sum(a * m[:, i : i + 1] for i, a in enumerate(frame(A))))
        out[y, x] = np.stack([(true * a).sum(1) for a in frame(C)], 1)
        done[y, x] = True
    out[..., 2] = out[..., 2].clip(0.1)
    out = unit(out)[tuple(distance_transform_edt(~done, return_distances=False, return_indices=True))]
    return ((out + 1) * 127.5 + 0.5).clip(0, 255).astype(np.uint8)


def straightened(s, normal, round_=False):
    """a piece whose flat faces look straight ahead at every corner, with its normal picture told anew to match -> (soup, picture). Else its corners hold the
    rounded edges' normals and the picture takes them back: right as it was baked, but stretched to another shape (a floor of boards) that does not cancel
    out any more, and shade lies on the boards like clouds"""
    out = _shaded_as(s, s, round_, relief=normal, close=True)
    return out, told_anew(s, normal, out.N)


def _shaded_as(far, near, round_=None, k=8, relief=None, close=False):
    """the far copy's corners get the near one's normals, one for every point where the surface is smooth. A stone's flat face, which now runs to its
    rounded edge in one triangle, looks straight ahead instead: with the edge's normals at its corners every stone turns patchy. round_: False: straight
    ahead is one of the axes; True: out of a tower's middle, or up; None: nothing here is flat (rolls, roofs, figures).
    The far copy is drawn without the normal picture: that holds what the near copy's own triangles lack, and would show them on the far ones.
    relief: the near copy's normal picture, which tells what is flat better than its few corners do (without it a stone's face shows slanting shades)
    close: a rounded edge begins and ends with the normals of the flat faces beside it, so that nothing jumps where they meet"""
    from scipy.sparse import csr_matrix
    from scipy.spatial import cKDTree

    B = np.array([(1, 1, 1), (8, 1, 1), (1, 8, 1), (1, 1, 8), (4.5, 4.5, 1), (1, 4.5, 4.5), (4.5, 1, 4.5)], np.float32)
    B /= B.sum(1, keepdims=True)
    P, N = np.einsum("bk,tkc->tbc", B, near.P).reshape(-1, 3), np.einsum("bk,tkc->tbc", B, near.N).reshape(-1, 3)
    unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-20)  # noqa: E731
    F = np.repeat(unit(np.cross(near.P[:, 1] - near.P[:, 0], near.P[:, 2] - near.P[:, 0])), len(B), 0)
    g = np.cross(far.P[:, 1] - far.P[:, 0], far.P[:, 2] - far.P[:, 0])
    f = unit(g)
    tree = cKDTree(P)

    def look(q, f, least=0.3):
        d, i = tree.query(q, k=min(k, len(P)))
        w = np.clip((F[i] * f[:, None]).sum(2) - least, 0, 1) / (d + 1e-3) ** 2
        n = (N[i] * w[..., None]).sum(1)
        return np.where(np.linalg.norm(n, axis=1, keepdims=True) > 1e-9, unit(n), f)

    corner = look((far.P * 0.94 + far.P.mean(1, keepdims=True) * 0.06).reshape(-1, 3), np.repeat(f, 3, 0))
    # one normal for all the triangles round a point that do not turn away from each other
    _, v = np.unique(np.round(far.P.reshape(-1, 3), 4), axis=0, return_inverse=True)
    v, face = v.reshape(-1), np.repeat(f, 3, 0)
    at = csr_matrix((np.ones(len(v)), (np.arange(len(v)), v)))
    pair = (at @ at.T).tocoo()
    w = np.clip((face[pair.row] * face[pair.col]).sum(1) - 0.5, 0, 1) * np.repeat(np.linalg.norm(g, axis=1), 3)[pair.col]
    corner = unit(np.stack([np.bincount(pair.row, w * corner[pair.col, c], len(v)) for c in range(3)], 1) + corner * 1e-6).reshape(-1, 3, 3)
    if round_ is not None:
        B, least = np.array([(i, j, 6 - i - j) for i in range(1, 5) for j in range(1, 6 - i)], np.float32) / 6, 0.5
        if relief is not None:
            P, N, F = true_normals(near, relief)
            tree, k, least = cKDTree(P), 3, 0.3
            B = np.array([(i + 1 / 3, j + 1 / 3, 7 - i - j - 2 / 3) for i in range(7) for j in range(7 - i)], np.float32) / 7
        q = np.einsum("bk,tkc->tbc", B, far.P)
        inner = look(q.reshape(-1, 3), np.repeat(f, len(B), 0)).reshape(len(far), len(B), 3)
        one = np.eye(3)
        if round_:  # out of the axis, along the wall, up; every corner its own
            a = np.arctan2(far.P[:, :, 0], far.P[:, :, 2])
            z = np.zeros_like(a)
            ways = np.stack([np.stack([np.sin(a), z, np.cos(a)], -1), np.stack([np.cos(a), z, -np.sin(a)], -1), np.stack([z, z + 1, z], -1)], 2)
        else:
            ways = np.broadcast_to(one, (len(far), 3, 3, 3))
        ways = np.concatenate([ways, -ways], 2)  # triangles, corners, directions, xyz
        middle = unit(ways.mean(1))
        near_to = np.einsum("tbc,tdc->tbd", inner, middle)
        best = near_to.mean(1).argmax(1)
        flat = (np.take_along_axis(near_to, best[:, None, None], 2)[:, :, 0] > np.cos(np.radians(16))).mean(1) >= least
        corner[flat] = np.take_along_axis(ways, best[:, None, None, None], 2)[:, :, 0][flat]
        if close:
            c, of = corner.reshape(-1, 3), np.repeat(flat, 3)
            i = of[pair.col] & ~of[pair.row]
            a, b = pair.row[i], pair.col[i]
            near_to = (c[a] * c[b]).sum(1)
            i = np.lexsort((near_to, a))
            i = i[np.r_[a[i][1:] != a[i][:-1], True]] if len(i) else i  # of each corner's flat neighbours the one that looks its way most
            i = i[near_to[i] > np.cos(np.radians(60))]
            c[a[i]] = c[b[i]]
    return S.Soup(far.P, corner.astype(np.float32), far.UV)


def half(light, ratio=0.5, crease=40, weld=3e-4, round_=None, relief=None):
    """the far copy of a light soup (LOD1): half its triangles, its own UV and pictures kept (but FAR). weld: cuts leave points a hair apart, which would
    hold the mesh together like seams. round_, relief: _shaded_as's"""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    o = _mesh("far", light)
    b = bmesh.new()
    b.from_mesh(o.data)
    bmesh.ops.remove_doubles(b, verts=b.verts, dist=weld)
    bmesh.ops.dissolve_degenerate(b, edges=b.edges, dist=1e-4)
    bmesh.ops.triangulate(b, faces=b.faces)
    bmesh.ops.split_edges(b, edges=[e for e in b.edges if len(e.link_faces) > 2])  # where three faces meet nothing would be reduced
    b.to_mesh(o.data)
    b.free()
    _only(o)
    m = o.modifiers.new("d", "DECIMATE")
    m.ratio = ratio
    m.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier="d")
    _smooth(o, crease * 2)
    out = _shaded_as(_soup(o), light, round_, relief=relief)
    return S.Soup(out.P, out.N, out.UV + np.array([FAR, 0], np.float32))


def lighten(high, base, tris, size=2048, reach=0.05, crease=40, angle=66, samples=4, relief=None, again=None):
    """high: a dense soup with `base` (PIL) on it -> (light soup, colour picture, normal picture of half the size (OpenGL, tangent space)).
    relief: the high soup's own normal picture (PIL, OpenGL), when it is not dense itself but has been made light once already
    again: how far to look a second time for what lies out of `reach` (spots that would stay black)"""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = samples
    sc.cycles.use_denoising = False
    sc.view_settings.view_transform = "Standard"
    hi = _mesh("high", high)
    lo = _mesh("low", high, uv=False)
    _only(lo)
    m = lo.modifiers.new("d", "DECIMATE")
    m.ratio = tris / len(lo.data.polygons)
    m.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier="d")
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=np.radians(angle), island_margin=0.0, margin_method="SCALED")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(margin=6 / size, margin_method="FRACTION", rotate=True)
    bpy.ops.object.mode_set(mode="OBJECT")
    _smooth(hi, 180)
    _smooth(lo, crease * 2)
    im = bpy.data.images.new("base", base.width, base.height)
    im.pixels.foreach_set((np.asarray(base.convert("RGBA"), np.float32)[::-1] / 255).ravel())
    im.pack()
    mh = bpy.data.materials.new("high")
    mh.use_nodes = True
    nt = mh.node_tree
    nt.nodes.clear()
    t, e, out = nt.nodes.new("ShaderNodeTexImage"), nt.nodes.new("ShaderNodeEmission"), nt.nodes.new("ShaderNodeOutputMaterial")
    t.image = im
    nt.links.new(t.outputs[0], e.inputs[0])
    nt.links.new(e.outputs[0], out.inputs[0])
    if again:  # one more than the colour is, so that a spot no ray reached (0) is told from a black one
        k = nt.nodes.new("ShaderNodeVectorMath")
        k.inputs[1].default_value = (1, 1, 1)
        nt.links.new(t.outputs[0], k.inputs[0])
        nt.links.new(k.outputs[0], e.inputs[0])
    hi.data.materials.append(mh)
    ml = bpy.data.materials.new("low")
    ml.use_nodes = True
    lo.data.materials.append(ml)
    node = ml.node_tree.nodes.new("ShaderNodeTexImage")
    ml.node_tree.nodes.active = node
    _only(hi, lo)
    pics = []
    for kind, srgb in (("EMIT", True), ("NORMAL", False)):
        if kind == "NORMAL":  # the dense mesh's shape, not its flat emission
            b = nt.nodes.new("ShaderNodeBsdfDiffuse")
            nt.links.new(b.outputs[0], out.inputs[0])
            if relief is not None:
                r = bpy.data.images.new("relief", relief.width, relief.height)
                r.colorspace_settings.name = "Non-Color"
                r.pixels.foreach_set((np.asarray(relief.convert("RGBA"), np.float32)[::-1] / 255).ravel())
                r.pack()
                t2, k = nt.nodes.new("ShaderNodeTexImage"), nt.nodes.new("ShaderNodeNormalMap")
                t2.image = r
                nt.links.new(t2.outputs[0], k.inputs["Color"])
                nt.links.new(k.outputs[0], b.inputs["Normal"])

        def bake(reach):
            node.image = _picture(kind, size if srgb else size // 2, srgb and not again)
            bpy.ops.object.bake(type=kind, use_selected_to_active=True, cage_extrusion=reach, max_ray_distance=3 * reach, margin=8, margin_type="EXTEND")
            return node.image

        if not again:
            pics.append(_pixels(bake(reach)))
            continue
        near = _floats(bake(reach))
        if srgb:
            lost = near[..., 0] < 0.5
            if lost.any():
                near = np.where(lost[..., None], _floats(bake(again)), near)
            pics.append(_srgb8(near - 1))
        else:
            lost = lost[::2, ::2] | lost[1::2, ::2] | lost[::2, 1::2] | lost[1::2, 1::2]
            if lost.any():
                near = np.where(lost[..., None], _floats(bake(again)), near)
            pics.append((near.clip(0, 1) * 255 + 0.5).astype(np.uint8))
    return _soup(lo), *pics
