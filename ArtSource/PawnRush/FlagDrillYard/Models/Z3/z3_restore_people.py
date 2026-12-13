"""z3_restore_people.py - rebuild Z3's people source meshes (<asset>.fbx + textures/) from the game's rigged copies.

The kit's own FBX and textures stay on the PC that made them (.gitignore: ArtSource fbx/png, R1080 12-12 commit); the
game's copy (Assets/Resources/FlagDrillYard/Models/Z3/<asset>/<asset>_rigged.fbx) was exported by Rig/fdy_rig.py at
rest with the kit's axes, so its mesh at rest is the kit mesh. This takes that mesh (no armature, no weights) and writes
it back as ArtSource/PawnRush/FlagDrillYard/Models/Z3/<asset>/<asset>.fbx with the texture set in textures/, which is
what fdy_rig.py reads. (R1080, 12-13, the Z3 session; other zones can copy this for their own people.)

    blender -b --factory-startup --python z3_restore_people.py [-- <asset> ...]

CPU only. Checks the restored height against <asset>_rig.json.
"""
import json
import os
import shutil
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..'))
GAME = os.path.join(REPO, 'Assets', 'Resources', 'FlagDrillYard', 'Models', 'Z3')
PEOPLE = ['Z3_A01_royal_guard', 'Z3_A02_sabre_officer', 'Z3_A03_seated_officer', 'Z3_A04_band_drummer',
          'Z3_A05_trumpeter']


def restore(asset):
    src = os.path.join(GAME, asset, asset + '_rigged.fbx')
    folder = os.path.join(HERE, asset)
    if not os.path.isfile(src):
        print('z3_restore: no game copy', src)
        return
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    for o in list(bpy.data.objects):
        if o.type != 'MESH':
            bpy.data.objects.remove(o)
    ob = meshes[0]
    for o in meshes:
        o.modifiers.clear()
        o.vertex_groups.clear()
        o.parent = None
        o.shape_key_clear()
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = ob
    if len(meshes) > 1:
        bpy.ops.object.join()
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    ob.name = asset
    zs = [v.co.z for v in ob.data.vertices]
    H = max(zs) - min(zs)
    want = None
    rj = os.path.join(folder, asset + '_rig.json')
    if os.path.isfile(rj):
        with open(rj, encoding='utf-8') as f:
            want = json.load(f).get('height_m')
    # the texture set beside the FBX, as the kit had it
    tex = os.path.join(folder, 'textures')
    os.makedirs(tex, exist_ok=True)
    for f in os.listdir(os.path.join(GAME, asset)):
        if f.lower().endswith('.png'):
            shutil.copyfile(os.path.join(GAME, asset, f), os.path.join(tex, f))
    for img in bpy.data.images:
        if img.filepath:
            img.filepath = os.path.join(tex, os.path.basename(img.filepath.replace('\\', '/')))
            img.reload()
    bpy.ops.export_scene.fbx(filepath=os.path.join(folder, asset + '.fbx'), use_selection=True, object_types={'MESH'},
                             axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL',
                             mesh_smooth_type='FACE', path_mode='RELATIVE', bake_anim=False)
    print('z3_restore: %s H %.3f (rig.json %s), %d vertices, images %s'
          % (asset, H, want, len(ob.data.vertices), [os.path.basename(i.filepath) for i in bpy.data.images]))


def main():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    for asset in a or PEOPLE:
        restore(asset)


main()
