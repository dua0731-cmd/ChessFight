"""Builds the royal eagle (R1151) in Blender: one skinned mesh on one material, its skeleton, its textures.

  python eagle_build.py <out folder>       (needs the bpy module; no Blender window)

Writes TU_Eagle.blend, TU_Eagle.fbx and TU_EagleCarved_{BaseColor,Normal,MetalSmooth}.png: the names the game already
uses (Assets/Art/Tutorial), so putting them there swaps the model with its material and every reference kept.
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from PIL import Image
import eagle_gen as G
import eagle_tex as T


def head_place(parts):
    """The place on the bird of a point of the head's skin (u, v 0..1), for its paint."""
    p = next(q for q in parts if q.name == "HeadCore")
    us, vs, ps = [], [], []
    seen = {}
    for f, t in zip(p.f, p.uv):
        for i, c in zip(f, t):
            seen[(round(c[0], 5), round(c[1], 5))] = p.v[i]
    vv = sorted({k[1] for k in seen})
    rows = []
    grid_u = np.linspace(0, 1, 65)
    for v in vv:
        r = sorted((k[0], q) for k, q in seen.items() if k[1] == v)
        x = np.array([a for a, _ in r])
        y = np.array([b for _, b in r])
        rows.append(np.stack([np.interp(grid_u, x, y[:, i]) for i in range(3)], -1) if len(r) > 2 else np.repeat(y[:1], 65, 0))
    rows = np.array(rows)
    vv = np.array(vv)

    def place(u, v):
        j = np.clip(np.searchsorted(vv, v) - 1, 0, len(vv) - 2)
        t = np.clip((v - vv[j]) / (vv[j + 1] - vv[j]), 0, 1)[..., None]
        x = np.clip(u, 0, 1) * 64
        i = np.clip(x.astype(int), 0, 63)
        s = (x - i)[..., None]
        a = rows[j, i] * (1 - s) + rows[j, i + 1] * s
        b = rows[j + 1, i] * (1 - s) + rows[j + 1, i + 1] * s
        return a * (1 - t) + b * t
    return place


def merged(parts, uvrect):
    v, f, uv, w, at = [], [], [], {}, 0
    for p in parts:
        x, y, a, b = uvrect[p.island]
        v.append(p.v)
        f += [tuple(i + at for i in q) for q in p.f]
        uv += [tuple((x + min(max(c[0], 0), 1) * a, y + min(max(c[1], 0), 1) * b) for c in q) for q in p.uv]
        for bone, k in p.w.items():
            k = np.broadcast_to(np.asarray(k, dtype=float), (len(p.v),))
            w.setdefault(bone, []).append((at, k))
        at += len(p.v)
    return np.concatenate(v), f, uv, w


def paint(out):
    parts = G.build()
    skins = T.islands(head_place(parts))
    col, nor, met, uv, scale = T.sheet(skins)
    os.makedirs(out, exist_ok=True)
    Image.fromarray(col).save(os.path.join(out, "TU_EagleCarved_BaseColor.png"))
    Image.fromarray(nor).save(os.path.join(out, "TU_EagleCarved_Normal.png"))
    Image.fromarray(met, "RGBA").save(os.path.join(out, "TU_EagleCarved_MetalSmooth.png"))
    return parts, uv, scale


def material(out):
    import bpy
    m = bpy.data.materials.new("TU_EagleCarved")
    m.use_nodes = True
    n = m.node_tree
    b = n.nodes["Principled BSDF"]

    def tex(name, space):
        t = n.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(os.path.join(out, f"TU_EagleCarved_{name}.png"))
        t.image.colorspace_settings.name = space
        t.image.alpha_mode = "CHANNEL_PACKED"
        return t
    c, k, g = tex("BaseColor", "sRGB"), tex("Normal", "Non-Color"), tex("MetalSmooth", "Non-Color")
    n.links.new(c.outputs[0], b.inputs["Base Color"])
    nm = n.nodes.new("ShaderNodeNormalMap")
    n.links.new(k.outputs[0], nm.inputs[1])
    n.links.new(nm.outputs[0], b.inputs["Normal"])
    s = n.nodes.new("ShaderNodeSeparateColor")
    n.links.new(g.outputs[0], s.inputs[0])
    n.links.new(s.outputs[0], b.inputs["Metallic"])
    inv = n.nodes.new("ShaderNodeMath")
    inv.operation = "SUBTRACT"
    inv.inputs[0].default_value = 1.0
    n.links.new(g.outputs[1], inv.inputs[1])
    n.links.new(inv.outputs[0], b.inputs["Roughness"])
    # one-sided, as the game draws it
    m.use_backface_culling = True
    geo, clear, both = n.nodes.new("ShaderNodeNewGeometry"), n.nodes.new("ShaderNodeBsdfTransparent"), n.nodes.new("ShaderNodeMixShader")
    n.links.new(geo.outputs["Backfacing"], both.inputs[0])
    n.links.new(b.outputs[0], both.inputs[1])
    n.links.new(clear.outputs[0], both.inputs[2])
    n.links.new(both.outputs[0], n.nodes["Material Output"].inputs["Surface"])
    return m


def rig():
    import bpy
    arm = bpy.data.armatures.new("TU_Eagle_Rig")
    o = bpy.data.objects.new("TU_Eagle_Rig", arm)
    bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.mode_set(mode="EDIT")
    b = G.all_bones()
    for k, (h, t, _) in b.items():
        e = arm.edit_bones.new(k)
        e.head, e.tail = h, t
    for k, (_, _, p) in b.items():
        if p:
            arm.edit_bones[k].parent = arm.edit_bones[p]
    bpy.ops.object.mode_set(mode="OBJECT")
    return o


def scene(out, parts, uv):
    """The mesh on its skeleton, in the open Blender scene. Returns (mesh object, rig object)."""
    import bpy
    v, f, t, w = merged(parts, uv)
    me = bpy.data.meshes.new("TU_Eagle_Mesh")
    me.from_pydata(v.tolist(), [], f)
    layer = me.uv_layers.new(name="UVMap")
    layer.data.foreach_set("uv", [c for q in t for p in q for c in p])
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.materials.append(material(out))
    me.update()
    o = bpy.data.objects.new("TU_Eagle_Mesh", me)
    bpy.context.scene.collection.objects.link(o)
    for bone, runs in w.items():
        g = o.vertex_groups.new(name=bone)
        for at, k in runs:
            for i in np.nonzero(k > .01)[0]:
                g.add([int(at + i)], float(k[i]), "REPLACE")
    r = rig()
    o.parent = r
    mod = o.modifiers.new("Armature", "ARMATURE")
    mod.object = r
    return o, r


def export(out, o, r):
    import bpy
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    r.select_set(True)
    bpy.context.view_layer.objects.active = r
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, "TU_Eagle.fbx"), use_selection=True, axis_forward="-Z", axis_up="Y", apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=False, object_types={"ARMATURE", "MESH"}, mesh_smooth_type="OFF",
                             use_mesh_modifiers=True, use_armature_deform_only=True, path_mode="STRIP", add_leaf_bones=False, bake_anim=False)


if __name__ == "__main__":
    import bpy
    out = os.path.abspath(sys.argv[1])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    parts, uv, scale = paint(out)
    o, r = scene(out, parts, uv)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "TU_Eagle.blend"), compress=True)
    export(out, o, r)
    tri = sum(len(q.vertices) - 2 for q in o.data.polygons)
    print(f"{len(parts)} pieces, {len(o.data.vertices)} points, {tri} triangles, {len(r.data.bones)} bones; the sheet at x{scale:.2f}")
