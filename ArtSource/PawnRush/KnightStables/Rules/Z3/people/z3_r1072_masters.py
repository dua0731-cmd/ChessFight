"""Knight stables zone 3, R1072 (12-13): the two horse masters from the user's Tripo models, ready for the flag yard's rig.

    blender -b --factory-startup --python z3_r1072_masters.py -- <man.glb> <woman.glb>

The user made them in Tripo from the rig-friendly Codex pictures (Docs/.../Z3_tack_bridge_gate/r1072_masters/):
"explorer man 3d model.glb" and "female character 3d model.glb" (Downloads, 12-13 14:18), A-pose, front -Y, 1 m tall,
13-14 thousand triangles and 4096 px pictures each. For each one this:
  - scales it to H (a grown-up a little taller than the groom's 1.27 m), feet on the ground, centred,
  - decimates it to about TARGET triangles (the figures are seen from the course, 6 - 15 m away),
  - keeps its base colour only, 1024 px (people/<asset>/<asset>_BaseColor.png - the Unity copy is <asset>_rigged_BaseColor),
  - writes people/<asset>/<asset>.fbx (as z3_r1072_groom.py: front -Y, Z up, exported -Z forward, Y up) and <asset>.json,
    whose "rig" key holds the joints measured off a front render on a 5 cm grid (fractions of H; y 0 = the body's middle).
Then z3_r1072_rig.py rigs them ("clips": "master_man" / "master_woman").
"""
import json
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
H = 1.35
TARGET = 6000

# joints off the front render (Tripo's own 1 m height = fractions of H); the left side, mirrored by fdy_rig
MASTERS = {
    'Z3_A21_master_man': {
        'clips': 'master_man',
        'joints': {
            'pelvis': [0, 0, 0.44], 'waist': [0, 0, 0.55], 'chest': [0, 0, 0.65], 'neck': [0, 0, 0.735],
            'head': [0, 0, 0.757], 'head_top': [0, 0, 1.0],
            'clavicle': [0.028, 0, 0.73], 'shoulder': [0.085, 0, 0.716], 'elbow': [0.177, 0, 0.603],
            'wrist': [0.239, 0, 0.531], 'hand_tip': [0.306, -0.005, 0.474],
            'hip': [0.06, 0, 0.43], 'knee': [0.06, 0, 0.22], 'ankle': [0.06, 0, 0.057], 'toe': [0.06, -0.09, 0.02],
        },
        # the coat's body stays with the trunk (the arm bones dragged its shoulders and back out when the arms came down)
        'regions': [{'box': [-0.105, 0.105, -0.2, 0.2, 0.6, 0.725], 'bone': 'chest'},
                    {'box': [-0.11, 0.11, -0.2, 0.2, 0.5, 0.6], 'bone': 'spine'},
                    {'box': [-0.12, 0.12, -0.2, 0.2, 0.43, 0.5], 'bone': 'hips'}],
        'radius': {'upper_arm': 0.055, 'forearm': 0.05, 'hand': 0.04, 'thigh': 0.06, 'shin': 0.055, 'foot': 0.055,
                   'chest': 0.10, 'spine': 0.10, 'hips': 0.12, 'head': 0.16, 'neck': 0.05},
    },
    'Z3_A22_master_woman': {
        'clips': 'master_woman',
        'joints': {
            'pelvis': [0, 0, 0.44], 'waist': [0, 0, 0.53], 'chest': [0, 0, 0.635], 'neck': [0, 0, 0.71],
            'head': [0, 0, 0.735], 'head_top': [0, 0, 1.0],
            'clavicle': [0.023, 0, 0.716], 'shoulder': [0.075, 0, 0.70], 'elbow': [0.157, 0, 0.582],
            'wrist': [0.224, 0, 0.51], 'hand_tip': [0.28, -0.005, 0.459],
            'hip': [0.065, 0, 0.43], 'knee': [0.065, 0, 0.232], 'ankle': [0.065, 0, 0.057], 'toe': [0.065, -0.09, 0.02],
        },
        'regions': [{'box': [-0.095, 0.095, -0.2, 0.2, 0.6, 0.70], 'bone': 'chest'},
                    {'box': [-0.10, 0.10, -0.2, 0.2, 0.5, 0.6], 'bone': 'spine'},
                    {'box': [-0.11, 0.11, -0.2, 0.2, 0.46, 0.5], 'bone': 'hips'}],
        'radius': {'upper_arm': 0.055, 'forearm': 0.05, 'hand': 0.038, 'thigh': 0.06, 'shin': 0.052, 'foot': 0.052,
                   'chest': 0.10, 'spine': 0.10, 'hips': 0.12, 'head': 0.17, 'neck': 0.045},
    },
}


def prepare(glb, asset):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=glb)
    ob = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]
    for o in list(bpy.context.scene.objects):
        if o is not ob:
            bpy.data.objects.remove(o)
    ob.parent = None
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    me = ob.data
    lo = Vector([min(v.co[i] for v in me.vertices) for i in range(3)])
    hi = Vector([max(v.co[i] for v in me.vertices) for i in range(3)])
    k = H / (hi.z - lo.z)
    mid = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    for v in me.vertices:
        v.co = (v.co - mid) * k
    # glTF splits the vertices at every UV seam: weld them first (the UVs stay per corner), or the decimation opens
    # cracks along each seam and the rig weighs the loose pieces apart (spikes off the man's coat, 12-13)
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(me)
    pieces_before = len(bm.verts)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005 * k)
    bm.to_mesh(me)
    bm.free()
    print('z3_r1072_masters: %s welded %d -> %d vertices' % (asset, pieces_before, len(me.vertices)))
    me.calc_loop_triangles()
    before = len(me.loop_triangles)
    dec = ob.modifiers.new('dec', 'DECIMATE')
    dec.ratio = min(1.0, TARGET / before)
    dec.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=dec.name)
    me.calc_loop_triangles()
    after = len(me.loop_triangles)
    for p in me.polygons:
        p.use_smooth = True

    out = os.path.join(HERE, asset)
    os.makedirs(out, exist_ok=True)
    mat = me.materials[0]
    base = next(n.image for n in mat.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image
                and 'basecolor' in n.image.name.lower())
    base.scale(1024, 1024)
    tex = os.path.join(out, asset + '_BaseColor.png')
    base.filepath_raw = tex
    base.file_format = 'PNG'
    base.save()
    # one plain material (the base colour only) named after the asset; Unity paints it from the picture
    m = bpy.data.materials.new(asset)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    t = m.node_tree.nodes.new('ShaderNodeTexImage')
    t.image = base
    m.node_tree.links.new(t.outputs['Color'], bsdf.inputs['Base Color'])
    me.materials.clear()
    me.materials.append(m)
    ob.name = asset
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, asset + '.fbx'), use_selection=True, object_types={'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                             mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
    spec = MASTERS[asset]
    cfg = {'made': 'tripo', 'source': os.path.basename(glb) + ' (user, 12-13)', 'height_m': H,
           'triangles': {'tripo': before, 'decimated': after},
           'rig': {'clips': spec['clips'], 'joints': spec['joints'], 'radius': spec['radius'],
                   'regions': spec['regions'], 'rip': True}}
    with open(os.path.join(out, asset + '.json'), 'w', encoding='utf-8') as f:
        json.dump(cfg, f, indent=1)
    size = [round((max(v.co[i] for v in me.vertices) - min(v.co[i] for v in me.vertices)), 3) for i in range(3)]
    print('z3_r1072_masters: %s H %.2f m, %d -> %d triangles, size %s' % (asset, H, before, after, size))


def main():
    a = sys.argv[sys.argv.index('--') + 1:]
    prepare(a[0], 'Z3_A21_master_man')
    prepare(a[1], 'Z3_A22_master_woman')


if __name__ == '__main__':
    main()
