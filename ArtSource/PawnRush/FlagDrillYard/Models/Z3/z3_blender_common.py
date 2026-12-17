"""Shared helpers for the Flag Drill Yard zone 3 assets made directly in Blender (user 12-12: "simple ones in Blender,
complex ones in 3D"): A06 balustrade bay, A07 balustrade post, A08 exit gateway, A09 king's pole foot.

Each asset's own script (<asset>/<asset>_make.py) builds the shape after its picture in
Docs/PawnRush/ConceptArt/FlagDrillYardAssets/Z3_band_stand_terrace/ at its real size (NOTES section 3 and the builder
constants), then calls finish(): joins it, puts the origin at the middle of the foot, exports <asset>.fbx with the
local 3D kit's FBX settings (so Unity and z3_rules.py read it like a kit model: real size, front at Blender -Y) and
renders <asset>_preview.jpg (white background, 3/4 view like the picture). CPU only.

  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python <asset>/<asset>_make.py

Surfaces are flat colours per block (three cream stone tones, dark iron, honey timber) - no textures; Unity can lay
the shared stone texture (R01) on later.
"""
import os
import math
import bpy
import bmesh
from mathutils import Vector

COLOURS = {   # sRGB hex, roughness, metallic: the asset pictures' palette
    'stone_a': ('#e9cfa6', 0.75, 0.0), 'stone_b': ('#f0dcbc', 0.75, 0.0), 'stone_c': ('#dfc199', 0.75, 0.0),
    'iron': ('#4b4744', 0.45, 0.7), 'rivet': ('#8c8782', 0.35, 0.85), 'wood': ('#d8883a', 0.6, 0.0),
}
STONES = ('stone_a', 'stone_b', 'stone_c')


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def material(key):
    m = bpy.data.materials.get(key)
    if m:
        return m
    h, rough, metal = COLOURS[key]
    rgb = [int(h[i:i + 2], 16) / 255.0 for i in (1, 3, 5)]
    lin = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in rgb]
    m = bpy.data.materials.new(key)
    m.use_nodes = True
    b = m.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (*lin, 1.0)
    b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = metal
    m.diffuse_color = (*lin, 1.0)
    return m


def _object(name, me, mat, bevel):
    me.materials.append(material(mat))
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    if bevel:
        mod = ob.modifiers.new('bevel', 'BEVEL')
        mod.width, mod.segments, mod.limit_method, mod.angle_limit = bevel, 2, 'ANGLE', math.radians(40)
    return ob


def box(name, centre, size, mat, bevel=0.02):
    """A box (Blender frame: x across, y depth, z up) centred at centre with size (sx, sy, sz)."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2])) + Vector(centre)
    bm.to_mesh(me)
    bm.free()
    return _object(name, me, mat, bevel)


def lathe(name, centre, profile, mat, seg=24, bevel=0.0):
    """A body of revolution about the vertical through centre: profile [(r, z), ...] bottom to top (z from centre's z),
    closed at both ends."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    cx, cy, cz = centre
    rings = []
    for r, z in profile:
        rings.append([bm.verts.new((cx + r * math.cos(2 * math.pi * k / seg), cy + r * math.sin(2 * math.pi * k / seg), cz + z))
                      for k in range(seg)])
    for a, b in zip(rings, rings[1:]):
        for k in range(seg):
            bm.faces.new((a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = len(p.vertices) == 4
    return _object(name, me, mat, bevel)


def cylinder(name, centre, r, h, mat, seg=32, bevel=0.0):
    """A closed cylinder standing on centre (its foot), radius r, height h."""
    return lathe(name, centre, [(r, 0.0), (r, h)], mat, seg, bevel)


def ring(name, centre, r_in, r_out, h, mat, seg=40):
    """A thick ring (tube) standing on centre."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    cx, cy, cz = centre
    loops = []
    for r, z in ((r_in, 0), (r_out, 0), (r_out, h), (r_in, h)):
        loops.append([bm.verts.new((cx + r * math.cos(2 * math.pi * k / seg), cy + r * math.sin(2 * math.pi * k / seg), cz + z))
                      for k in range(seg)])
    for i in range(4):
        a, b = loops[i], loops[(i + 1) % 4]
        for k in range(seg):
            bm.faces.new((a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    return _object(name, me, mat, 0.012)


def ball(name, centre, r, mat, seg=32):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=seg // 2, radius=r)
    for v in bm.verts:
        v.co += Vector(centre)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    return _object(name, me, mat, 0.0)


def finish(asset, here, cam=(0.55, -1.25, 0.6)):
    """Join every object into <asset>, apply the bevels, put the origin at the middle of the foot, export
    <asset>.fbx (the kit's settings) and render <asset>_preview.jpg. Returns the size (w, d, h) and triangles."""
    obs = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    bpy.ops.object.convert(target='MESH')          # applies the bevel modifiers
    bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = ob.data.name = asset
    xs = [v.co.x for v in ob.data.vertices]
    ys = [v.co.y for v in ob.data.vertices]
    zs = [v.co.z for v in ob.data.vertices]
    shift = Vector((-(min(xs) + max(xs)) / 2, -(min(ys) + max(ys)) / 2, -min(zs)))
    for v in ob.data.vertices:
        v.co += shift
    size = (max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs))
    bpy.ops.export_scene.fbx(filepath=os.path.join(here, asset + '.fbx'), use_selection=True, object_types={'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_tspace=True, add_leaf_bones=False,
                             bake_anim=False, path_mode='RELATIVE', embed_textures=False)
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    print('%s: %.3f x %.3f x %.3f m (w x d x h), %d tris' % (asset, size[0], size[1], size[2], tris))
    _preview(asset, here, size, cam)
    return size, tris


def _preview(asset, here, size, cam):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 24
    sc.cycles.use_denoising = True
    sc.render.resolution_x = sc.render.resolution_y = 768
    sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new('white')
    w.use_nodes = True
    nt = w.node_tree
    bg = nt.nodes['Background']
    bg.inputs['Color'].default_value = (1, 1, 1, 1)
    bg.inputs['Strength'].default_value = 0.35            # soft fill light on the model
    lit = nt.nodes.new('ShaderNodeBackground')
    lit.inputs['Color'].default_value = (1, 1, 1, 1)      # a white backdrop as seen by the camera
    path = nt.nodes.new('ShaderNodeLightPath')
    mix = nt.nodes.new('ShaderNodeMixShader')
    nt.links.new(path.outputs['Is Camera Ray'], mix.inputs[0])
    nt.links.new(bg.outputs[0], mix.inputs[1])
    nt.links.new(lit.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], nt.nodes['World Output'].inputs['Surface'])
    sc.world = w
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
    sun.data.energy = 3.0
    sc.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(45), 0, math.radians(-35))
    sx, sy, sz = size
    d = max(sx, sy, sz)
    target = Vector((0, 0, sz * 0.45))
    loc = Vector(cam) * d * 1.3 + target
    c = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    c.data.lens = 50
    sc.collection.objects.link(c)
    c.location = loc
    c.rotation_euler = (target - loc).to_track_quat('-Z', 'Y').to_euler()
    sc.camera = c
    sc.render.image_settings.file_format = 'JPEG'
    sc.render.filepath = os.path.join(here, asset + '_preview.jpg')
    bpy.ops.render.render(write_still=True)
