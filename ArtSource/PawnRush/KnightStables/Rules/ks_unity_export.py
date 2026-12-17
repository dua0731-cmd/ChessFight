"""Knight stables: every zone's chosen models to Unity, laid where the zone rules lay them (12-12, the user: "나이트 마구간
전부 유니티에 넣어줘").

Each zone's rules script (Z1/z1_rules.py, Z2/z2_rules.py, Z3/z3_rules.py) is run here without its previews, its
load_model wrapped so this script knows which mesh came from which model folder. After the rules have built the scene:
- every model as the rules use it (Z1: turned and fitted to its box, base centre at the origin; Z2: its <asset>.json
  turn / swing / stretch applied; Z3: the arch's middle opened) is written once as
  Assets/Resources/KnightStables/Models/<zone>/<asset>/<asset>.fbx with the kit's textures beside it (the flag yard's
  export settings: -Z forward, Y up, space transform baked; Unity's local frame is then Blender's turned half round,
  the front, Blender -Y, on Unity +Z - measured, see R below);
- every place the rules put it is written as a matrix in the section's frame (Unity: x east, y up, z north) to
  ArtSource/PawnRush/KnightStables/Rules/unity/ks_<zone>.json, and the three are merged into
  Assets/Resources/KnightStables/ks_dressing.json, which KnightStablesDressing lays over the grey box in Play.

    blender -b --factory-startup --python ks_unity_export.py -- --zone Z1      (then Z2, Z3; each merges what is there)

CPU only (Cycles is never started: the rules run with their previews off). Z1 reads its kit models from the .fbx (not the
.glb the rules prefer) so the exported materials name the texture files Unity is given.
"""
import json
import os
import re
import shutil
import sys

import bpy
from mathutils import Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, '..', '..', '..', '..'))
OUT_MODELS = os.path.join(REPO, 'Assets', 'Resources', 'KnightStables', 'Models')
OUT_JSON = os.path.join(REPO, 'Assets', 'Resources', 'KnightStables', 'ks_dressing.json')
PARTS = os.path.join(HERE, 'unity')
TMP = os.path.join(os.environ.get('TEMP', HERE), 'ks_unity_export')

ARGS = {
    'Z1': ['--out', TMP, '--render', '0', '--save', '0'],
    'Z2': ['--out', TMP, '--no-render', '1', '--save', '0'],
    'Z3': ['--out', TMP, '--render', '0', '--save', '0'],
}
S = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))   # Blender <-> game / Unity (y and z swapped)
# Unity brings these FBX in with Blender's x and y negated as well (12-12, checked in Unity: the split horse's body, Blender
# x -2.84 .. 0.33, comes in at x -0.33 .. 2.84): a model's own frame is the game frame turned half round about up, its
# front (Blender -Y) on Unity +Z. Each place's matrix takes that half turn back.
R = Matrix(((-1, 0, 0, 0), (0, 1, 0, 0), (0, 0, -1, 0), (0, 0, 0, 1)))


def opts():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    o = {}
    for i in range(0, len(a) - 1, 2):
        o[a[i].lstrip('-')] = a[i + 1]
    return o


def run_rules(zone, hook):
    path = os.path.join(HERE, zone, zone.lower() + '_rules.py')
    with open(path, encoding='utf-8') as f:
        src = f.read()
    src = re.sub(r'\nmain\(\)\s*$', '\n', src)          # Z1 and Z3 call main() at the bottom: called below instead
    sys.path.insert(0, os.path.dirname(path))
    ns = {'__name__': 'ks_rules_' + zone, '__file__': path}
    exec(compile(src, path, 'exec'), ns)
    hook(ns)
    sys.argv = [sys.argv[0], '--'] + ARGS[zone]
    os.makedirs(TMP, exist_ok=True)
    ns['main']()
    return ns


def unity_matrix(m):
    """A Blender world matrix (the rules' game frame with y, z swapped) as the rows of the Unity matrix, 3 x 4."""
    u = S @ m @ S @ R
    return [round(u[r][c], 5) for r in range(3) for c in range(4)]


def export(objects, zone, asset, src_folder):
    """Write objects (in the scene, their transforms in the model's own frame) as one FBX, the textures beside it."""
    folder = os.path.join(OUT_MODELS, zone, asset)
    os.makedirs(folder, exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    for ob in objects:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(folder, asset + '.fbx'), use_selection=True, object_types={'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_tspace=True,
                             add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False)
    tex = os.path.join(src_folder, 'textures')
    if os.path.isdir(tex):
        for f in os.listdir(tex):
            if f.lower().endswith('.png'):
                shutil.copyfile(os.path.join(tex, f), os.path.join(folder, f))
    tris = sum(sum(len(p.vertices) - 2 for p in ob.data.polygons) for ob in objects if ob.type == 'MESH')
    print('ks_unity_export: %s/%s  %d triangles' % (zone, asset, tris))


def export_mesh(me, zone, asset, src_folder):
    ob = bpy.data.objects.new(asset + '_export', me)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    export([ob], zone, asset, src_folder)
    bpy.context.scene.collection.objects.unlink(ob)
    bpy.data.objects.remove(ob)


def export_collection(lib, zone, asset, src_folder):
    bpy.context.scene.collection.children.link(lib)
    bpy.context.view_layer.update()
    export([o for o in lib.objects if o.type == 'MESH'], zone, asset, src_folder)
    bpy.context.scene.collection.children.unlink(lib)


def in_scene(ob):
    """In one of the scene's collections and rendered (the view layer's object list can lag behind the rules' last objects)."""
    cols, todo = set(), [bpy.context.scene.collection]
    while todo:
        c = todo.pop()
        cols.add(c.name)
        todo += list(c.children)
    return not ob.hide_render and any(c.name in cols for c in ob.users_collection)


def zone_z1():
    libs = {}

    def hook(ns):
        models = ns['MODELS']

        def model_file(name):
            p = os.path.join(models, name, name + '.fbx')
            return p if os.path.isfile(p) else None
        ns['model_file'] = model_file
        orig = ns['load_model']

        def load_model(key):
            me = orig(key)
            if me is not None:
                name = ns['ASSETS'][key][0]
                libs[me.as_pointer()] = (me, name, os.path.join(models, name))
            return me
        ns['load_model'] = load_model

    run_rules('Z1', hook)
    places = [{'m': 'Z1/' + libs[ob.data.as_pointer()][1], 'x': unity_matrix(ob.matrix_world)}
              for ob in bpy.data.objects if ob.type == 'MESH' and ob.data.as_pointer() in libs and in_scene(ob)]
    for me, name, src in libs.values():
        export_mesh(me, 'Z1', name, src)
    return places


def zone_z2():
    libs = {}

    def hook(ns):
        orig = ns['load_model']

        def load_model(name):
            ob = orig(name)
            if ob is not None:
                libs[ob.data.as_pointer()] = (ob, name, os.path.join(ns['MODELS'], name))
            return ob
        ns['load_model'] = load_model

    run_rules('Z2', hook)
    sources = {v[0].name for v in libs.values()}
    places = [{'m': 'Z2/' + libs[ob.data.as_pointer()][1], 'x': unity_matrix(ob.matrix_world)}
              for ob in bpy.data.objects
              if ob.type == 'MESH' and ob.data.as_pointer() in libs and ob.name not in sources and in_scene(ob)]
    for src_ob, name, src in libs.values():
        export_mesh(src_ob.data, 'Z2', name, src)
    return places


def zone_z3():
    libs = {}

    def hook(ns):
        orig = ns['load_model']

        def load_model(asset, path):
            lib, lo, hi = orig(asset, path)
            folder = os.path.dirname(path)
            libs[lib.name] = (lib, os.path.basename(folder), folder)
            return lib, lo, hi
        ns['load_model'] = load_model

    run_rules('Z3', hook)
    places = [{'m': 'Z3/' + libs[ob.instance_collection.name][1], 'x': unity_matrix(ob.matrix_world)}
              for ob in bpy.data.objects
              if ob.instance_type == 'COLLECTION' and ob.instance_collection and ob.instance_collection.name in libs]
    for lib, name, src in libs.values():
        export_collection(lib, 'Z3', name, src)
    return places


def merge():
    items = []
    for zone in ('Z1', 'Z2', 'Z3'):
        p = os.path.join(PARTS, 'ks_%s.json' % zone)
        if os.path.isfile(p):
            with open(p, encoding='utf-8') as f:
                items += json.load(f)['places']
    os.makedirs(os.path.dirname(OUT_JSON), exist_ok=True)
    with open(OUT_JSON, 'w', encoding='utf-8') as f:
        json.dump({'places': items}, f, separators=(',', ':'))
    print('ks_unity_export: %d places in %s' % (len(items), OUT_JSON))


def main():
    zone = opts().get('zone', 'Z1')
    places = {'Z1': zone_z1, 'Z2': zone_z2, 'Z3': zone_z3}[zone]()
    os.makedirs(PARTS, exist_ok=True)
    counts = {}
    for p in places:
        counts[p['m']] = counts.get(p['m'], 0) + 1
    with open(os.path.join(PARTS, 'ks_%s.json' % zone), 'w', encoding='utf-8') as f:
        json.dump({'zone': zone, 'counts': counts, 'places': places}, f, indent=0)
    print('ks_unity_export: %s %d places %s' % (zone, len(places), counts))
    merge()


main()
