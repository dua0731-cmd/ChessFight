"""Make a generated piece light enough for the game the way the map skill does it (references/modeling.md section 6, lighten-lod-export.md): weld, collapse to a
few triangles, a new UV, the generated colour and shape baked into two pictures. No light or shadow goes into the colour. Needs bpy.

How few: the carriage yard's castle, whose finish is the measure, has 11 to 26 triangles a square metre (gatehouse 15,000, a 7 m wall 4,792, a tower 2,106),
its pictures are 2048 (colour) and 1024 (normals), its LOD1 is half of that.
"""

import bpy
import numpy as np
import soup as S
from scipy.spatial import cKDTree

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


def _shaded_as(far, near, k=8):
    """the far copy's corners get the near one's normals: the normal picture was baked over those. A stone's flat face, which now runs to its rounded edge
    in one triangle, gets one normal instead: with the edge's at its corners every stone turns patchy"""
    B = np.array([(1, 1, 1), (8, 1, 1), (1, 8, 1), (1, 1, 8), (4.5, 4.5, 1), (1, 4.5, 4.5), (4.5, 1, 4.5)], np.float32)
    B /= B.sum(1, keepdims=True)
    P, N = np.einsum("bk,tkc->tbc", B, near.P).reshape(-1, 3), np.einsum("bk,tkc->tbc", B, near.N).reshape(-1, 3)
    unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-20)  # noqa: E731
    F = np.repeat(unit(np.cross(near.P[:, 1] - near.P[:, 0], near.P[:, 2] - near.P[:, 0])), len(B), 0)
    f = unit(np.cross(far.P[:, 1] - far.P[:, 0], far.P[:, 2] - far.P[:, 0]))
    tree = cKDTree(P)

    def look(q, f):
        d, i = tree.query(q, k=min(k, len(P)))
        w = np.clip((F[i] * f[:, None]).sum(2) - 0.3, 0, 1) / (d + 1e-3) ** 2
        n = (N[i] * w[..., None]).sum(1)
        return np.where(np.linalg.norm(n, axis=1, keepdims=True) > 1e-9, unit(n), f)

    corner = look((far.P * 0.94 + far.P.mean(1, keepdims=True) * 0.06).reshape(-1, 3), np.repeat(f, 3, 0)).reshape(-1, 3, 3)
    B = np.array([(i, j, 6 - i - j) for i in range(1, 5) for j in range(1, 6 - i)], np.float32) / 6
    inner = look(np.einsum("bk,tkc->tbc", B, far.P).reshape(-1, 3), np.repeat(f, len(B), 0)).reshape(len(far), len(B), 3)
    mid = unit(np.median(inner, 1))
    same = (inner * mid[:, None]).sum(2) > np.cos(np.radians(12))
    flat = same.mean(1) >= 0.5
    corner[flat] = unit((inner * same[..., None]).sum(1))[flat][:, None]
    return S.Soup(far.P, corner.astype(np.float32), far.UV)


def half(light, ratio=0.5, crease=40, weld=3e-4):
    """the far copy of a light soup (LOD1): half its triangles, its own UV and pictures kept. weld: cuts leave points a hair apart, which would hold
    the mesh together like seams"""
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
    return _shaded_as(_soup(o), light)


def lighten(high, base, tris, size=2048, reach=0.05, crease=40, angle=66, samples=4):
    """high: a dense soup with `base` (PIL) on it -> (light soup, colour picture, normal picture of half the size (OpenGL, tangent space))"""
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
    hi.data.materials.append(mh)
    ml = bpy.data.materials.new("low")
    ml.use_nodes = True
    lo.data.materials.append(ml)
    node = ml.node_tree.nodes.new("ShaderNodeTexImage")
    ml.node_tree.nodes.active = node
    _only(hi, lo)
    pics = []
    for kind, srgb in (("EMIT", True), ("NORMAL", False)):
        node.image = _picture(kind, size if srgb else size // 2, srgb)
        if kind == "NORMAL":  # the dense mesh's shape, not its flat emission
            b = nt.nodes.new("ShaderNodeBsdfDiffuse")
            nt.links.new(b.outputs[0], out.inputs[0])
        bpy.ops.object.bake(type=kind, use_selected_to_active=True, cage_extrusion=reach, max_ray_distance=3 * reach, margin=8, margin_type="EXTEND")
        pics.append(_pixels(node.image))
    return _soup(lo), *pics
