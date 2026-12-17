"""The knight stables' far LOD (R1072, 12-13; the user: "경량화 ... LOD 진행해줘"). The portrait gallery's way (pg_lod.py,
PortraitGalleryDressing.Lod.cs): one far level per model; the Unity side is KnightStablesDressing.Lod.cs.

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup
        --python ArtSource/PawnRush/KnightStables/Rules/ks_lod.py -- <Zn>[/<asset>] ...

  Z1                 every model of zone 1 that is worth it (below)
  Z2/Z2_B03_forge    one model

For each model (Assets/Resources/KnightStables/Models/<Zn>/<asset>/<asset>.fbx, as Unity has it):
  - worth it: its placed triangles (its own times its places in ks_dressing.json) at least MIN_PLACED, and not in SKIP;
  - each object split into its connected pieces: pieces of BIG+ faces decimated to RATIO (collapse, triangulated, the
    material slots and UVs kept), the small pieces (loose straws, straw cards, bands) kept as they are - DROP can leave
    out those smaller than it across, off since zone 3's check at the switch distance;
  - written to <asset>/LOD/<asset>_LOD1.fbx with the same object names, places and material slots and the export settings
    of ks_unity_export.py / r1095_common.export (none when it keeps over MAX_KEEP of the triangles), then a .meta (a GUID from the path, the model's own importer settings,
    Unity's mesh LODs off) and the LOD folder's .meta; read back and each object's box compared.
Run it again after re-exporting or lightening a model: the LOD1 is not remade by those.

SKIP (no LOD1, so the dressing leaves them whole): rigged people (an armature: skipped anyway), cloth a script sways
vertex by vertex (KnightStablesSway: the banners, pennants), and any model a script repaints or switches piece by piece
inside the model itself. Parts the dressing hides with their grey-box piece (a hay column gone, a warning showing) are
fine: the far view follows its part's renderer (KnightStablesDressing.Lod.cs).
"""
import hashlib
import json
import math
import os
import sys

import bmesh
import bpy

RATIO = 0.5
BIG = 120                 # faces in a connected piece for it to be decimated
# metres across: smaller pieces of fewer than BIG faces left out of the far view. 0: none (12-13, zone 3's check at the
# switch - 20 m at bias 1, 2.1 cm a pixel - showed the loose straws, a pile's strands and a divider's iron bands missing:
# a straw is a pixel or two wide there, not nothing)
DROP = 0.0
MIN_PLACED = 12000        # the model's triangles times its places
SHARP_DEGREES = 30.0
MAX_KEEP = 0.8           # a far view keeping more than this share of the triangles is not worth a LOD group: none
# people, swaying cloth, water a script ripples; Z3's saddled horse: body > neck_head > ears, a script turns the pivots and
# paints the ears red, and a Blender round trip of its FBX moves the ears 2.5 m (zone 3 session, 12-13)
# Z3's straw pile, stall straw and stall divider: zone 3's check saw their far views pop (12-13)
SKIP = ('_rigged', '_cloth', 'pennant', 'Z3_B20_banner', 'ditch_water', 'Z3_A01_saddled_horse',
        'Z3_A07_straw_pile', 'Z3_A13_stall_divider', 'Z3_A19_stall_straw')

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
RES = os.path.join(ROOT, 'Assets', 'Resources', 'KnightStables')
MODELS = os.path.join(RES, 'Models')
REL = 'Assets/Resources/KnightStables/Models'


def guid(rel):
    return hashlib.md5(('chessfight:' + rel).encode()).hexdigest()


def write(path, text):
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        f.write(text)


def tris(me):
    return sum(len(p.vertices) - 2 for p in me.polygons)


def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    return [o for o in bpy.data.objects if o.type == 'MESH']


def boxes():
    out = {}
    for o in bpy.data.objects:
        if o.type != 'MESH':
            continue
        pts = [o.matrix_world @ v.co for v in o.data.vertices]
        if pts:
            out[o.name] = ([min(p[i] for p in pts) for i in range(3)], [max(p[i] for p in pts) for i in range(3)])
    return out


def pieces(me):
    """Connected pieces of `me`: (face indices, size across in the object's frame)."""
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()
    seen = [False] * len(bm.faces)
    out = []
    for f in bm.faces:
        if seen[f.index]:
            continue
        piece, stack = [], [f]
        seen[f.index] = True
        while stack:
            g = stack.pop()
            piece.append(g.index)
            for e in g.edges:
                for h in e.link_faces:
                    if not seen[h.index]:
                        seen[h.index] = True
                        stack.append(h)
        pts = [v.co for i in piece for v in bm.faces[i].verts]
        size = max(max(p[k] for p in pts) - min(p[k] for p in pts) for k in range(3))
        out.append((piece, size))
    bm.free()
    return out


def select_faces(me, faces):
    """Select exactly `faces` (and their vertices and edges) for edit mode: an imported mesh comes in all selected,
    and edit mode reads the vertices' selection."""
    for v in me.vertices:
        v.select = False
    for e in me.edges:
        e.select = False
    for p in me.polygons:
        p.select = p.index in faces
        if p.select:
            for i in p.vertices:
                me.vertices[i].select = True
    for e in me.edges:
        e.select = me.vertices[e.vertices[0]].select and me.vertices[e.vertices[1]].select


def far(o):
    """o's far view in place: big pieces decimated, tiny ones out. Returns the triangles after."""
    name, mesh_name = o.name, o.data.name
    if o.data.users > 1:
        o.data = o.data.copy()
    scale = max(abs(s) for s in o.matrix_world.to_scale())
    big, drop = set(), set()
    for piece, size in pieces(o.data):
        if len(piece) >= BIG:
            big.update(piece)
        elif DROP > 0 and size * scale < DROP:
            drop.update(piece)
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    if drop:
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bm.faces.ensure_lookup_table()
        gone = [bm.faces[i] for i in drop]
        verts = {v for f in gone for v in f.verts}
        bmesh.ops.delete(bm, geom=gone, context='FACES_ONLY')
        bmesh.ops.delete(bm, geom=[v for v in verts if v.is_valid and not v.link_faces], context='VERTS')
        bm.to_mesh(o.data)
        bm.free()
        o.data.update()
        big = None
    if big is None:          # faces renumbered by the delete: find the big pieces again
        big = set()
        for piece, _ in pieces(o.data):
            if len(piece) >= BIG:
                big.update(piece)
    if big:
        custom = o.data.has_custom_normals
        select_faces(o.data, big)
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.separate(type='SELECTED')
        bpy.ops.object.mode_set(mode='OBJECT')
        parts = [x for x in bpy.context.selected_objects if x != o]
        for p in parts:
            mod = p.modifiers.new('LOD1', 'DECIMATE')
            mod.decimate_type = 'COLLAPSE'
            mod.ratio = RATIO
            mod.use_collapse_triangulate = True
            bpy.context.view_layer.objects.active = p
            bpy.ops.object.modifier_apply(modifier=mod.name)
        whole = len(o.data.polygons) == 0
        keep = parts[0] if whole else o
        bpy.ops.object.select_all(action='DESELECT')
        for x in parts + ([] if whole else [o]):
            x.select_set(True)
        bpy.context.view_layer.objects.active = keep
        if len(parts) + (0 if whole else 1) > 1:
            bpy.ops.object.join()
        if whole:
            bpy.data.objects.remove(o)
        o = keep
        o.name, o.data.name = name, mesh_name
        if custom and o.data.has_custom_normals:
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
            bpy.ops.object.shade_smooth_by_angle(angle=math.radians(SHARP_DEGREES))
    return o, tris(o.data)


def placed_counts():
    try:
        places = json.load(open(os.path.join(RES, 'ks_dressing.json'), encoding='utf-8'))['places']
    except OSError:
        return {}
    out = {}
    for p in places:
        out[p['m']] = out.get(p['m'], 0) + 1
    return out


def targets(args):
    out = []
    for a in args:
        if '/' in a:
            out.append(a)
            continue
        zone = os.path.join(MODELS, a)
        for asset in sorted(os.listdir(zone)):
            if os.path.isfile(os.path.join(zone, asset, asset + '.fbx')):
                out.append(a + '/' + asset)
    return out


def main():
    args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    if not args:
        print('ks_lod: name a zone (Z1) or a model (Z1/Z1_A04_calm_horse)')
        return
    counts = placed_counts()
    named = {a for a in args if '/' in a}
    report = []
    for key in targets(args):
        zone, asset = key.split('/')
        src = os.path.join(MODELS, zone, asset, asset + '.fbx')
        if any(s in asset for s in SKIP):
            report.append('%s: skipped (SKIP)' % key)
            continue
        meshes = load(src)
        if any(o.type == 'ARMATURE' for o in bpy.data.objects):
            report.append('%s: rigged, skipped' % key)
            continue
        total = sum(tris(o.data) for o in meshes)
        n = counts.get(key, 0)
        if key not in named and total * max(n, 1) < MIN_PLACED:
            continue
        original = boxes()
        outs, after = [], 0
        for o in meshes:
            o, t = far(o)
            outs.append(o)
            after += t
        folder = os.path.join(MODELS, zone, asset, 'LOD')
        rel = '%s/%s/%s/LOD/%s_LOD1.fbx' % (REL, zone, asset, asset)
        dst = os.path.join(ROOT, rel)
        if after > MAX_KEEP * total:
            # flat pieces already as few as they go (slates, boards): the far view would cost as much; an old one goes
            for f in (dst, dst + '.meta'):
                if os.path.exists(f):
                    os.remove(f)
            if os.path.isdir(folder) and not os.listdir(folder):
                os.rmdir(folder)
                if os.path.exists(folder + '.meta'):
                    os.remove(folder + '.meta')
            report.append('%s: %d -> %d triangles (%.0f %%), %d places, no LOD1 (over %.0f %%)' % (
                key, total, after, 100.0 * after / max(total, 1), n, 100 * MAX_KEEP))
            print('KSLOD', report[-1], flush=True)
            continue
        os.makedirs(folder, exist_ok=True)
        bpy.ops.object.select_all(action='DESELECT')
        for o in outs:
            o.select_set(True)
        bpy.context.view_layer.objects.active = outs[0]
        bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'MESH'},
                                 apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                                 axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_tspace=True,
                                 add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False)
        frel = '%s/%s/%s/LOD' % (REL, zone, asset)
        if not os.path.exists(folder + '.meta'):
            write(folder + '.meta', 'fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n'
                  '  userData: \n  assetBundleName: \n  assetBundleVariant: \n' % guid(frel))
        with open(src + '.meta', encoding='utf-8') as f:
            lines = f.read().replace('\r\n', '\n').split('\n')
        lines[1] = 'guid: ' + guid(rel)
        lines = [l.replace('generateMeshLods: 1', 'generateMeshLods: 0') for l in lines]
        write(dst + '.meta', '\n'.join(lines))
        load(dst)
        back = boxes()
        worst = 0.0
        for nm, (lo, hi) in original.items():
            if nm in back:
                b = back[nm]
                worst = max(worst, max(abs(lo[i] - b[0][i]) for i in range(3)), max(abs(hi[i] - b[1][i]) for i in range(3)))
        missing = [nm for nm in original if nm not in back]
        report.append('%s: %d -> %d triangles (%.0f %%), %d places, box drift %.3f m%s' % (
            key, total, after, 100.0 * after / max(total, 1), n, worst, (', MISSING ' + ', '.join(missing)) if missing else ''))
        print('KSLOD', report[-1], flush=True)
    path = os.path.join(HERE, 'ks_lod_report.txt')
    lines = {}
    if os.path.exists(path):
        for l in open(path, encoding='utf-8').read().splitlines()[1:]:
            if ':' in l:
                lines[l.split(':')[0]] = l
    for l in report:
        lines[l.split(':')[0]] = l
    write(path, 'ks_lod.py ratio %.2f on pieces of %d+ faces, pieces under %.2f m out, models of %d+ placed triangles\n' % (
        RATIO, BIG, DROP, MIN_PLACED) + '\n'.join(lines[k] for k in sorted(lines)) + '\n')


main()
