"""Flag Drill Yard, zone 3: the chosen models copied to Unity (Assets/Resources/FlagDrillYard/Models/Z3/<name>/) for
FlagDrillYardDressing.Z3.cs (12-12, the user: "여태 작업한거 유니티에 적용 시켜").

Each still model goes through z3_rules.load_model, the same fixes the rules previews use (<name>.json: turn, cut_below /
cut_above, scale_xy; the foot moved to 0 and the middle over the origin), and is written as <name>.fbx, so Unity gets
the model the previews showed. A rigged person (<name>_rigged.fbx from Rig/fdy_rig.py) is copied as it is; its foot
and middle are measured and written to unity_sizes.json with every model's size, the numbers the C# fits with.
The kit's texture set (textures/*.png) is copied beside the FBX, where FlagDrillYardDressing makes its material.

    blender -b --factory-startup --python z3_unity_export.py [-- --people | -- NAME ...]

--people (R1080 12-13) copies only the rigged people (after Rig/fdy_rig.py re-rigged them). A model whose source is not on
this PC (the kit and Blender FBX stay on the PC that made them, .gitignore) keeps its Unity copy and its line in
unity_sizes.json as they were.

CPU only; nothing here changes the game's rules.
"""
import os
import sys
import json
import shutil
import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import z3_rules as R   # noqa: E402

OUT = os.path.join(R.REPO, 'Assets', 'Resources', 'FlagDrillYard', 'Models', 'Z3')
STILL = ['Z3_A06_balustrade_bay', 'Z3_A07_balustrade_post', 'Z3_A08_exit_gateway', 'Z3_A09_kings_pole_foot',
         'Z3_A10_kings_pole_finial', 'Z3_A01_royal_guard', 'Z3_A02_sabre_officer', 'Z3_A03_seated_officer',
         'Z3_A04_band_drummer', 'Z3_A05_trumpeter', 'Z3_R08_kings_pole_shaft']
RIGGED = ['Z3_A01_royal_guard', 'Z3_A02_sabre_officer', 'Z3_A03_seated_officer', 'Z3_A04_band_drummer', 'Z3_A05_trumpeter']


def export_still(name, sizes):
    model = R.load_model(name)
    if model is None:
        print('z3_unity_export: no model', name)
        return
    ob, size, fix = model
    bpy.context.scene.collection.objects.link(ob)
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    folder = os.path.join(OUT, name)
    os.makedirs(folder, exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(folder, name + '.fbx'), use_selection=True, object_types={'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_tspace=True,
                             add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False)
    bpy.context.scene.collection.objects.unlink(ob)
    sizes[name] = {'w': round(size.x, 4), 'd': round(size.y, 4), 'h': round(size.z, 4), 'fit': fix.get('fit', 'height'),
                   'lift': fix.get('lift', 0.0)}
    tex = os.path.join(R.MODELS, name, 'textures')
    if os.path.isdir(tex):
        for f in os.listdir(tex):
            if f.lower().endswith('.png'):
                shutil.copyfile(os.path.join(tex, f), os.path.join(folder, f))


def measure_rigged(name, sizes):
    src = os.path.join(R.MODELS, name, name + '_rigged.fbx')
    if not os.path.isfile(src):
        print('z3_unity_export: no rigged model', name)
        return
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=src)
    new = [o for o in bpy.data.objects if o not in before]
    pts = []
    for o in new:
        if o.type == 'MESH':
            pts += [o.matrix_world @ v.co for v in o.data.vertices]
    xs, ys, zs = [p.x for p in pts], [p.y for p in pts], [p.z for p in pts]
    # Blender x = the figure's left (Unity -x after the half turn), Blender -y = its front
    sizes[name + '_rigged'] = {'w': round(max(xs) - min(xs), 4), 'd': round(max(ys) - min(ys), 4),
                               'h': round(max(zs) - min(zs), 4), 'mid_x': round((min(xs) + max(xs)) / 2, 4),
                               'mid_y': round((min(ys) + max(ys)) / 2, 4), 'foot_z': round(min(zs), 4)}
    for o in new:
        bpy.data.objects.remove(o)
    folder = os.path.join(OUT, name)
    os.makedirs(folder, exist_ok=True)
    shutil.copyfile(src, os.path.join(folder, name + '_rigged.fbx'))


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    people_only = '--people' in args
    only = [a for a in args if not a.startswith('--')]     # names given: those stills only, the people left as they are
    sizes = {}
    keep = os.path.join(HERE, 'unity_sizes.json')
    if os.path.isfile(keep):
        with open(keep, encoding='utf-8') as f:
            sizes = json.load(f)
    if not people_only:
        for name in STILL:
            if not only or name in only:
                export_still(name, sizes)
    if not only:
        for name in RIGGED:
            measure_rigged(name, sizes)
    with open(os.path.join(HERE, 'unity_sizes.json'), 'w', encoding='utf-8') as f:
        json.dump(sizes, f, indent=1)
    for k, v in sizes.items():
        print('z3_unity_export:', k, v)


main()
