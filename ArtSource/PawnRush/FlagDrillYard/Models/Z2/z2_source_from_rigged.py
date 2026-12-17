"""z2_source_from_rigged.py - get a person's kit model back from its Unity rigged copy, so fdy_rig.py can rig it again.

    blender -b --factory-startup --python z2_source_from_rigged.py -- <ArtSource model folder> <Resources model folder>

R1080 (12-13): the kit's own FBX (3d_out/flagyard/..., kept out of git) is not on every PC; the game's copy
Assets/Resources/FlagDrillYard/Models/<zone>/<asset>/<asset>_rigged.fbx holds the same mesh at rest. This imports it,
drops the armature (its vertex groups and modifier too; the first run keeps that FBX as <asset>_kit_rigged.fbx and
later runs read it, so the fixes are never applied twice) and writes <asset>.fbx into the ArtSource folder in the kit's
axes (front -Y, up +Z, feet at z 0) with the texture PNGs beside it - what fdy_rig.py reads. Any zone's person works.
If <asset>_fixed.py sits in the ArtSource folder it is run on the mesh before writing (the model fixes, e.g. A08's pole).
"""
import bpy
import os
import shutil
import sys


def main():
    a = sys.argv[sys.argv.index('--') + 1:]
    art, res = os.path.abspath(a[0]), os.path.abspath(a[1])
    asset = os.path.basename(art.rstrip('\\/'))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    # the kit's mesh as first rigged (kept beside the sources as <asset>_kit_rigged.fbx on the first run), never a copy
    # that already went through the fixes
    kit = os.path.join(art, asset + '_kit_rigged.fbx')
    if not os.path.isfile(kit):
        shutil.copy2(os.path.join(res, asset + '_rigged.fbx'), kit)
    bpy.ops.import_scene.fbx(filepath=kit)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    for o in list(bpy.data.objects):
        if o.type != 'MESH':
            bpy.data.objects.remove(o)
    for o in meshes:
        o.parent = None
        for m in list(o.modifiers):
            o.modifiers.remove(m)
        o.vertex_groups.clear()
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    fix = os.path.join(art, asset + '_fixed.py')
    ns = {}
    if os.path.isfile(fix):
        ns = {'__name__': 'z2_fix', '__file__': fix}
        exec(compile(open(fix, encoding='utf-8').read(), fix, 'exec'), ns)
        ns['fix'](meshes[0])
    for f in os.listdir(res):
        if f.lower().endswith('.png') and not os.path.isfile(os.path.join(art, f[:-4] + '_kit.png')):
            shutil.copy2(os.path.join(res, f), os.path.join(art, f))
    if os.path.isfile(fix) and 'fix_texture' in ns:     # the fixes' texture part (the kit's own kept as *_kit.png)
        base = next(f for f in os.listdir(art) if f.endswith('_BaseColor.png'))
        ns['fix_texture'](meshes[0], art, base)
    bpy.ops.export_scene.fbx(filepath=os.path.join(art, asset + '.fbx'), use_selection=True, object_types={'MESH'},
                             axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', path_mode='RELATIVE',
                             mesh_smooth_type='FACE')
    vs = [v.co for v in meshes[0].data.vertices]
    print('z2_source_from_rigged:', asset, len(vs), 'vertices, z %.3f .. %.3f' % (min(v.z for v in vs), max(v.z for v in vs)))


main()
