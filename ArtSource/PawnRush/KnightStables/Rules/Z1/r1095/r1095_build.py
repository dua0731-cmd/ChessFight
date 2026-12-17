"""R1095: build zone 1's new assets (b01 - b11 beside this file), write them to Unity, render them in place beside the
level-exact concept (Docs/PawnRush/ConceptArt/KnightStablesExact/KSX_*).

    blender -b --factory-startup --python r1095_build.py -- [--only b01,b05] [--export 1] [--preview 1] [--views aisle,barn]
                                                            [--res 1200x800] [--samples 16]

Each bNN_*.py also runs alone the same way (its own assets only).
--export 1: FBX + textures to Assets/Resources/KnightStables/Models/Z1/<asset>/, places into Rules/unity/ks_Z1.json and
            Assets/Resources/KnightStables/ks_dressing.json (only these assets' entries are replaced; see r1095_common).
            Never re-run ks_unity_export.py for this: the kit models it reads are not on this PC (R1090 .gitignore).
--preview 1: the zone in Blender - the rules' walls and floors (z1_rules.py --models 0), every R1090 model from
            Resources where ks_Z1.json lays it, the new assets - rendered on the CPU (Cycles) to r1095/preview/ and the
            concept comparisons to Docs/.../Z1_gate_stalls_loft/r1095/*.jpg.
"""
import importlib
import json
import os
import re
import sys

import bpy
from mathutils import Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import r1095_common as K  # noqa: E402

ALL = ['b01_stall_roofs', 'b02_barn_roof', 'b03_stall_timber', 'b04_barn_timber', 'b05_plank_walls', 'b06_loft_hay',
       'b07_hatch_lid', 'b08_ladder_hole_rail', 'b09_ramp', 'b10_broom', 'b11_feed_room', 'b12_loft_parapet', 'b13_hay_bale',
       'b14_aisle_straw', 'b15_aisle_banners']

VIEWS = {
    # name: (C# eye, C# target, lens mm, concept picture or None)
    'aisle': ((3.0, 8.8, 11.0), (-30.0, 1.0, 11.0), 19, 'KSX_1_stall_aisle.png'),
    'barn': ((-19.0, 11.5, 37.0), (-31.0, 7.0, 60.0), 17, 'KSX_2_loft_barn.png'),
    'overview': ((38.0, 52.0, -30.0), (-12.0, 2.0, 40.0), 30, 'KSX_0_overview.png'),
    'loft': ((-35.0, 8.4, 31.6), (-35.0, 7.0, 60.0), 20, None),
    'stalls': ((-12.0, 2.3, 12.4), (-19.0, 1.2, 6.0), 20, None),
    'feed': ((-6.0, 4.5, 11.0), (8.0, 3.5, 11.0), 22, None),
    'gate': ((0.0, 1.9, -11.0), (0.0, 3.6, 6.0), 24, None),             # R1086: A15's merlons under the wall's
    'court': ((0.0, 4.2, -9.5), (0.0, .4, 2.0), 18, None),              # R1086: the props' colours
    # Close to one asset each, for the second pass's "sheet | first | second" pictures (12-13).
    'roof': ((-8.0, 6.4, 11.0), (-17.0, 4.0, 15.5), 24, None),           # B01 slates, B03 eave beam
    'hatch': ((-33.4, 8.6, 31.4), (-35.6, 6.4, 37.5), 22, None),         # B07 lid, B08 rail, B10 broom, B06 hay
    'ramp': ((-5.0, 4.6, 60.0), (-22.0, 2.6, 67.5), 22, None),           # B09 rails and trestles
    # The loft's walls, redone after the user's picture (12-13: the bales and the wall overlapped).
    'yardwall': ((-24.5, 8.4, 39.0), (-30.0, 7.9, 47.5), 24, None),      # B12 parapet, B06 bales over it (yard face)
    'loftin': ((-35.0, 7.9, 33.0), (-35.6, 7.4, 45.0), 20, None),        # B06 bales on the walkway's faces
    'stair': ((-31.4, 3.6, 12.0), (-36.0, 2.0, 19.0), 24, None),          # B13: A01's bales on the hay stair
    'stairwall': ((-37.5, 6.5, 13.5), (-30.5, 4.6, 16.0), 26, None),    # B01's north roof end at the stair wall
    'aisle': ((-8.0, 1.5, 11.6), (-18.0, .2, 11.0), 26, None),         # B14: the aisle's straw floor
    'banner': ((-.5, 3.2, 12.4), (3.5, 4.0, 11.0), 30, None),          # B15: the aisle's east end banner
    'under1': ((1.0, 1.4, 11.0), (3.6, 3.9, 14.2), 30, None),          # B01's north roof's east verge from below
    'under2': ((-24.0, 1.6, 38.0), (-30.0, 11.0, 44.0), 30, None),     # B02's eave from the yard, below
    'under3': ((-26.0, 2.5, 86.0), (-31.0, 11.5, 81.5), 30, None),     # B02's north gable from below
}
# The sheet's part each view stands beside in the second pass (picture, crop x0 y0 x1 y1 as fractions, top-left 0).
SHEET = {
    'roof': ('KSX_1_stall_aisle.png', (.53, .30, 1.0, .75)),
    'aisle': ('KSX_1_stall_aisle.png', (0.0, 0.0, 1.0, 1.0)),
    'stalls': ('KSX_1_stall_aisle.png', (0.0, .45, .34, 1.0)),
    'barn': ('KSX_2_loft_barn.png', (0.0, 0.0, 1.0, 1.0)),
    'loft': ('KSX_2_loft_barn.png', (0.0, .30, .70, .80)),
    'hatch': ('KSX_2_loft_barn.png', (0.0, .36, .42, .74)),
    'ramp': ('KSX_2_loft_barn.png', (.62, .38, 1.0, .80)),
    'feed': ('KSX_1_stall_aisle.png', (.36, .18, .64, .62)),
    'yardwall': ('KSX_2_loft_barn.png', (0.0, .34, .45, .74)),
    'loftin': ('KSX_2_loft_barn.png', (.08, .36, .62, .60)),
}


# ---------------------------------------------------------------- the zone around the new assets (preview only)

def rules_scene():
    """z1_rules.py without its previews or placeholders' models: walls, floors, the ramp deck, the preview lights and
    sky. Everything the R1090 models or the new assets stand for is taken away."""
    path = os.path.join(K.Z1, 'z1_rules.py')
    with open(path, encoding='utf-8') as f:
        src = re.sub(r'\nmain\(\)\s*$', '\n', f.read())
    ns = {'__name__': 'z1_rules_r1095', '__file__': path}
    exec(compile(src, path, 'exec'), ns)
    argv = sys.argv
    sys.argv = [argv[0], '--', '--render', '0', '--save', '0', '--models', '0', '--out', os.path.join(os.environ.get('TEMP', K.PREVIEW), 'r1095_rules')]
    ns['main']()
    sys.argv = argv
    keep = {'R01_walls', 'R03_floors', 'preview'}
    for ob in list(bpy.data.objects):
        cols = {c.name for c in ob.users_collection}
        if 'asset' in ob or not (cols & keep or ob.name.startswith('ramp deck')):
            bpy.data.objects.remove(ob, do_unlink=True)
    blue = bpy.data.materials.new('preview way down')
    blue.use_nodes = True
    next(n for n in blue.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'].default_value = (.23, .47, .83, 1)
    for ob in bpy.data.objects:
        if ob.name.startswith('ramp deck'):
            ob.data.materials.clear()
            ob.data.materials.append(blue)
    # The walls in the game's stone picture (R1087) on the rules' metre UVs.
    m = K.material('z1_r1095_ashlar').copy()          # its own copy: the new assets' UVs are already in tiles
    m.name = 'preview walls ashlar'
    for ob in bpy.data.objects:
        if any(c.name == 'R01_walls' for c in ob.users_collection):
            ob.data.materials.clear()
            ob.data.materials.append(m)
    nt = m.node_tree
    tx = next(n for n in nt.nodes if n.type == 'TEX_IMAGE')
    if not tx.inputs['Vector'].is_linked:
        uv, mp = nt.nodes.new('ShaderNodeUVMap'), nt.nodes.new('ShaderNodeMapping')
        mp.inputs['Scale'].default_value = (1 / 4.8, 1 / 2.4, 1)
        nt.links.new(uv.outputs['UV'], mp.inputs['Vector'])
        nt.links.new(mp.outputs['Vector'], tx.inputs['Vector'])
    return ns


def kit_material(folder, key):
    """KnightStablesDressing.Library's choice for a model folder: the kit's _BaseColor, else one picture per slot."""
    files = [f for f in os.listdir(folder) if f.lower().endswith('.png')]
    base = next((f for f in files if f[:-4].endswith('_BaseColor')), None)
    if base:
        m = bpy.data.materials.get('kit ' + key) or bpy.data.materials.new('kit ' + key)
        m.use_nodes = True
        nt = m.node_tree
        if not any(n.type == 'TEX_IMAGE' for n in nt.nodes):
            tx = nt.nodes.new('ShaderNodeTexImage')
            tx.image = bpy.data.images.load(os.path.join(folder, base), check_existing=True)
            nt.links.new(tx.outputs['Color'], next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'])
        return m, None
    return None, {f[:-4]: os.path.join(folder, f) for f in files}


def load_r1090(skip):
    """Every model ks_Z1.json lays (not `skip`), from its Unity copy, where Unity lays it."""
    with open(K.ZONE_JSON, encoding='utf-8') as f:
        places = json.load(f)['places']
    meshes = {}
    n = 0
    col = bpy.data.collections.new('R1090 models')
    bpy.context.scene.collection.children.link(col)
    for p in places:
        key = p['m']
        if key in skip:
            continue
        if key not in meshes:
            asset = key.split('/')[-1]
            folder = os.path.join(K.RES, 'Models', key)
            meshes[key] = import_model(os.path.join(folder, asset + '.fbx'), folder, key)
        me = meshes[key]
        if me is None:
            continue
        x = p['x']
        U = Matrix(((x[0], x[1], x[2], x[3]), (x[4], x[5], x[6], x[7]), (x[8], x[9], x[10], x[11]), (0, 0, 0, 1)))
        ob = bpy.data.objects.new(key.split('/')[-1], me)
        ob.matrix_world = K.S @ U @ K.R @ K.S
        col.objects.link(ob)
        n += 1
    print('r1095 preview: %d R1090 models (%d kinds)' % (n, len(meshes)))


def import_model(path, folder, key):
    """The FBX as Unity gets it, back in Blender as one mesh in the model's own (Blender) frame."""
    import bmesh
    if not os.path.isfile(path):
        return None
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    bm, mats = bmesh.new(), []
    for o in new:
        if o.type != 'MESH':
            continue
        me = o.data.copy()
        me.transform(o.matrix_world)
        off = len(mats)
        mats += list(me.materials)
        for poly in me.polygons:
            poly.material_index += off
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
    for o in new:
        bpy.data.objects.remove(o, do_unlink=True)
    me = bpy.data.meshes.new(key)
    bm.to_mesh(me)
    bm.free()
    one, per = kit_material(folder, key)
    for m in mats:
        if one is not None:
            me.materials.append(one)
            continue
        name = m.name if m else ''
        hit = next((t for t in per if name.startswith(t)), None) if per else None
        if hit is None and per:
            hit = sorted(per)[-1]
        if hit:
            mm = bpy.data.materials.get('pic ' + hit) or bpy.data.materials.new('pic ' + hit)
            mm.use_nodes = True
            nt = mm.node_tree
            if not any(nn.type == 'TEX_IMAGE' for nn in nt.nodes):
                tx = nt.nodes.new('ShaderNodeTexImage')
                tx.image = bpy.data.images.load(per[hit], check_existing=True)
                nt.links.new(tx.outputs['Color'], next(nn for nn in nt.nodes if nn.type == 'BSDF_PRINCIPLED').inputs['Base Color'])
            me.materials.append(mm)
        else:
            me.materials.append(m)
    return me


def camera(name, eye, target, lens):
    cam = bpy.data.cameras.new(name)
    cam.lens = lens
    cam.clip_start = .05
    ob = bpy.data.objects.new('r1095 cam ' + name, cam)
    ob.location = K.v(*eye)
    ob.rotation_euler = (K.v(*target) - ob.location).to_track_quat('-Z', 'Y').to_euler()
    bpy.context.scene.collection.objects.link(ob)
    return ob


def compare(name, render_path, concept):
    """Concept left, render right, same height, as a JPG for the notes."""
    import numpy as np

    def load(p):
        im = bpy.data.images.load(p)
        w, h = im.size
        a = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)
        bpy.data.images.remove(im)
        return a

    def fit(a, h):
        ys = (np.arange(h) * a.shape[0] / h).astype(int)
        w = int(a.shape[1] * h / a.shape[0])
        xs = (np.arange(w) * a.shape[1] / w).astype(int)
        return a[ys][:, xs]
    r = load(render_path)
    h = r.shape[0]
    parts = [fit(load(os.path.join(K.REPO, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesExact', concept)), h)] if concept else []
    parts.append(r)
    gap = np.ones((h, 12, 4), dtype=np.float32)
    row = parts[0]
    for p in parts[1:]:
        row = np.concatenate([row, gap, p], axis=1)
    img = bpy.data.images.new('compare ' + name, row.shape[1], h, alpha=False)
    img.pixels.foreach_set(row.ravel())
    os.makedirs(K.COMPARE, exist_ok=True)
    out = os.path.join(K.COMPARE, 'r1095_%s.jpg' % name)
    img.filepath_raw = out
    img.file_format = 'JPEG'
    bpy.context.scene.render.image_settings.quality = 88
    img.save()
    bpy.data.images.remove(img)
    print('r1095 compare:', out)


def triple(name, first, second, out_name='r1095_2nd_%s.jpg'):
    """The second pass's picture: the sheet's part | the first pass | the second pass, same height, labelled by order."""
    import numpy as np

    def load(p):
        im = bpy.data.images.load(p)
        w, h = im.size
        a = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)
        bpy.data.images.remove(im)
        return a

    def fit(a, h):
        ys = (np.arange(h) * a.shape[0] / h).astype(int)
        w = int(a.shape[1] * h / a.shape[0])
        xs = (np.arange(w) * a.shape[1] / w).astype(int)
        return a[ys][:, xs]
    pic, (x0, y0, x1, y1) = SHEET[name]
    s = load(os.path.join(K.REPO, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesExact', pic))
    H, W = s.shape[:2]
    s = s[int((1 - y1) * H):int((1 - y0) * H), int(x0 * W):int(x1 * W)]      # Blender's rows start at the bottom
    a, b = load(first), load(second)
    h = a.shape[0]
    gap = np.ones((h, 12, 4), dtype=np.float32)
    row = np.concatenate([fit(s, h), gap, a, gap, b], axis=1)
    img = bpy.data.images.new('triple ' + name, row.shape[1], h, alpha=False)
    img.pixels.foreach_set(row.ravel())
    out = os.path.join(K.COMPARE, out_name % name)
    img.filepath_raw = out
    img.file_format = 'JPEG'
    img.save()
    bpy.data.images.remove(img)
    print('r1095 triple:', out)


# ---------------------------------------------------------------- run

def run(builders):
    o = K.opts()
    preview = o.get('preview', '0') == '1'
    K.make_textures()
    if preview:
        rules_scene()
    built = []
    for b in builders:
        built += b()
    total = 0
    for asset, ob, places in built:
        tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        total += tris * len(places or [])
        print('r1095 built: %-28s %6d triangles x %s places' % (asset, tris, len(places) if places is not None else 'R1090\'s'))
    print('r1095 built: %d triangles laid in all' % total)
    if o.get('export', '0') == '1':
        for asset, ob, places in built:
            K.export(ob, asset)
        # places None (B13: A01 modelled again): its R1090 places stay as they are
        K.write_places({asset: places for asset, ob, places in built if places is not None})
    if not preview:
        return
    load_r1090({'Z1/' + a for a, _, p in built if p is not None})
    col = bpy.data.collections.new('R1095 models')
    bpy.context.scene.collection.children.link(col)
    for asset, ob, places in built:
        for m in places or []:
            inst = bpy.data.objects.new(asset, ob.data)
            inst.matrix_world = m
            col.objects.link(inst)
        ob.hide_render = True
        ob.hide_viewport = True
    sc = bpy.context.scene
    w, h = (int(t) for t in o.get('res', '1200x800').split('x'))
    sc.render.resolution_x, sc.render.resolution_y = w, h
    sc.cycles.samples = int(o.get('samples', '16'))
    tag = o.get('tag')                                # pass1 / pass2: renders kept apart, no single comparison
    folder = os.path.join(K.PREVIEW, tag) if tag else K.PREVIEW
    os.makedirs(folder, exist_ok=True)
    for name in o.get('views', ','.join(VIEWS)).split(','):
        eye, target, lens, concept = VIEWS[name]
        sc.camera = camera(name, eye, target, lens)
        sc.render.filepath = os.path.join(folder, 'r1095_%s.png' % name)
        bpy.ops.render.render(write_still=True)
        print('r1095 rendered', sc.render.filepath)
        if not tag:
            compare(name, sc.render.filepath, concept)
        elif tag == 'pass2' and name in SHEET:
            first = os.path.join(K.PREVIEW, 'pass1', 'r1095_%s.png' % name)
            if os.path.isfile(first):
                triple(name, first, sc.render.filepath)
        elif tag == 'pass3' and name in SHEET:              # the loft walls redone: sheet | second | third
            first = os.path.join(K.PREVIEW, 'pass2', 'r1095_%s.png' % name)
            if os.path.isfile(first):
                triple(name, first, sc.render.filepath, 'r1095_3rd_%s.jpg')
    if o.get('save', '0') == '1':
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(K.PREVIEW, 'r1095_preview.blend'))


def main():
    o = K.opts()
    names = o.get('only')
    mods = ALL if not names else [m for m in ALL if any(m.startswith(n) for n in names.split(','))]
    run([importlib.import_module(m).build for m in mods])


if __name__ == '__main__':
    main()
