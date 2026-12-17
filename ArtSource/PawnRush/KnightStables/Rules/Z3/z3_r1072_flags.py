"""Knight stables zone 3, R1072 (12-13): the zone's banners and the gatehouse towers' pennants as models wearing zone 2's
Codex cloth pictures (Docs/PawnRush/ConceptArt/KnightStablesAssets/Flags/: Z_FLAG_1_wall_banner, Z_FLAG_2_tower_pennant;
the user: "깃발 코덱스에 요청해서 모델링").

    blender -b --factory-startup --python z3_r1072_flags.py

The cloth is a finely divided panel whose outline is read off the picture itself (each row's left and right edge for a
banner - the V foot comes out of the picture - each column's top and bottom for a pennant), so the picture's border band
lies on the panel's edge; it sways in Unity (KnightStablesClothZ3.cs), nothing is baked. The pole is a gold rod with ball
ends. A model per banner size the builder uses in zone 3 (KnightStablesBuilder.Bridge / Gatehouse / GateTower: its
"KS banner" pieces, which KnightStablesClothZ3 switches off where these hang):

    Z3_B20_banner_lining   1.0 x 1.6   inside the bucking stalls, on the linings' faces (10)
    Z3_B20_banner_wall     1.1 x 1.8   outside, on the bridge walls' faces (10)
    Z3_B20_banner_gate     1.6 x 4.0   the gatehouse's north face (1)
    Z3_B20_banner_tower    1.3 x 2.2   the gatehouse towers (2)
    Z3_B20_banner_yard     1.0 x 1.8   the yard's north end walls (6: KnightStablesBuilder.Sheet, given to zone 3 by zone 2)
    Z3_B22_pennant         1.1 x 0.48  on each gatehouse tower's spire, two-sided, with its own thin pole (2)

Each banner's origin is the builder's banner centre, already 3 cm in front of the wall's (or lining's) face; the cloth
hangs from h/2 over it down to the V's tip 0.495 w under h/2 (the builder's diamond foot), the rod 5 cm in front of the
face. Writes Assets/Resources/KnightStables/Models/Z3/<model>/ (FBX + z3_flag_<cloth>.png + z3_flag_gold.png - the
dressing's Pictures(): one material per picture, named as it) and appends the places to ks_Z3.json / ks_dressing.json
(replacing earlier B20/B22 places, so a re-run does not double them).
"""
import json
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..'))
FLAGS = os.path.join(ROOT, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesAssets', 'Flags')
RES = os.path.join(ROOT, 'Assets', 'Resources', 'KnightStables')
OUT = os.path.join(RES, 'Models', 'Z3')
PART = os.path.join(HERE, '..', 'unity', 'ks_Z3.json')
MERGED = os.path.join(RES, 'ks_dressing.json')
sys.path.insert(0, HERE)
import z3_layout as L  # noqa: E402

S = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
R = Matrix(((-1, 0, 0, 0), (0, 1, 0, 0), (0, 0, -1, 0), (0, 0, 0, 1)))

TOWER_Y = L.TOWER_Y
ROWS_X = [27.7, 23.5, 19.3, 15.1, 10.9]              # KnightStablesMovers.RowsX
BRIDGE_Z0, BRIDGE_Z1, KN_LINING, BRIDGE_WALL_T = 94.0, 104.0, 0.15, 1.0
GATE_Z1, GATE_TOWER_X, GATE_TOWER_ZS, GATE_TOWER_ZN, GATE_TOWER_R, GATE_TOWER_TOP = 106.0, 5.5, 93.0, 104.0, 3.0, 7.5

SIZES = {'lining': (1.0, 1.6), 'wall': (1.1, 1.8), 'gate': (1.6, 4.0), 'tower': (1.3, 2.2), 'yard': (1.0, 1.8)}
YARD_Z1, WEST_X0 = 112.0, -40.0
GOLD = (0.93, 0.68, 0.16)


def args():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    return {a[i].lstrip('-'): a[i + 1] for i in range(0, len(a) - 1, 2)}


# ---------------------------------------------------------------- pictures

def load(path):
    im = bpy.data.images.load(path, check_existing=True)
    w, h = im.size
    px = np.array(im.pixels[:], np.float32).reshape(h, w, 4)[::-1, :, :3]   # row 0 = the picture's top
    return im, px


def mask_of(px):
    return (1.0 - px.min(axis=2)) > 0.06          # the cloth: anything not the pure white ground


def bbox(m):
    ys, xs = np.nonzero(m)
    return xs.min(), xs.max() + 1, ys.min(), ys.max() + 1


def save_picture(im, path, size=1024):
    c = im.copy()
    c.scale(size, size)
    c.filepath_raw = path
    c.file_format = 'PNG'
    c.save()


def save_gold(path):
    rng = np.random.default_rng(5)
    n = 64
    v = 0.92 + 0.08 * rng.random((n, n))
    rgb = np.stack([GOLD[0] * v, GOLD[1] * v, GOLD[2] * v], axis=2)
    im = bpy.data.images.new('gold', n, n)
    im.pixels[:] = np.concatenate([rgb, np.ones((n, n, 1))], axis=2)[::-1].reshape(-1)
    im.filepath_raw = path
    im.file_format = 'PNG'
    im.save()


# ---------------------------------------------------------------- meshes (Blender frame: x the figure's right... here:
# x along the cloth, z up, front -Y)

def material(name, png):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    t = m.node_tree.nodes.new('ShaderNodeTexImage')
    t.image = bpy.data.images.load(png, check_existing=True)
    m.node_tree.links.new(t.outputs['Color'], bsdf.inputs['Base Color'])
    return m


def banner_cloth(name, mask, size, w, h, cols=10, rows=26):
    """A banner panel: rows down its length, each row's width from the picture's mask (the V comes from it)."""
    H, W = mask.shape
    x0, x1, y0, y1 = bbox(mask)
    length = h + 0.495 * w
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new('UVMap')
    grid = []
    uvs = []
    for j in range(rows + 1):
        v = min(j / rows, 0.995)
        py = int(y0 + v * (y1 - y0 - 1))
        xs = np.nonzero(mask[py])[0]
        a, b = (xs.min(), xs.max() + 1) if len(xs) else ((x0 + x1) / 2, (x0 + x1) / 2 + 1)
        row, rowuv = [], []
        for i in range(cols + 1):
            px = a + (b - a) * i / cols
            u = (px - x0) / (x1 - x0)
            row.append(bm.verts.new(((u - 0.5) * w, 0.0, h / 2 - v * length)))
            rowuv.append((px / W, 1.0 - py / H))
        grid.append(row)
        uvs.append(rowuv)
    for j in range(rows):
        for i in range(cols):
            f = bm.faces.new((grid[j][i], grid[j + 1][i], grid[j + 1][i + 1], grid[j][i + 1]))
            for loop, (jj, ii) in zip(f.loops, ((j, i), (j + 1, i), (j + 1, i + 1), (j, i + 1))):
                loop[uv].uv = uvs[jj][ii]
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.normal_update()
    for f in bm.faces:                               # face the front (-Y)
        if f.normal.y > 0:
            f.normal_flip()
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    return ob


def pennant_cloth(name, mask, w, h, cols=22, rows=6):
    """A pennant panel: columns out from the pole, each column's height from the picture's mask; two-sided."""
    H, W = mask.shape
    x0, x1, y0, y1 = bbox(mask)
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new('UVMap')
    sides = []
    for side, dy in ((0, -0.001), (1, 0.001)):
        grid, uvs = [], []
        for i in range(cols + 1):
            u = min(i / cols, 0.995)
            px = int(x0 + u * (x1 - x0 - 1))
            ys = np.nonzero(mask[:, px])[0]
            a, b = (ys.min(), ys.max() + 1) if len(ys) else ((y0 + y1) / 2, (y0 + y1) / 2 + 1)
            col, coluv = [], []
            for j in range(rows + 1):
                py = a + (b - a) * j / rows
                v = (py - y0) / (y1 - y0)
                col.append(bm.verts.new((u * w, dy, (0.5 - v) * h)))
                coluv.append((px / W, 1.0 - py / H))
            grid.append(col)
            uvs.append(coluv)
        for i in range(cols):
            for j in range(rows):
                quad = [(i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j)]
                if side:
                    quad.reverse()
                f = bm.faces.new([grid[a][b] for a, b in quad])
                for loop, (a, b) in zip(f.loops, quad):
                    loop[uv].uv = uvs[a][b]
        sides.append(grid)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    return bpy.data.objects.new(name, me)


def rod(bm, a, b, r, segs=10):
    import mathutils
    a, b = mathutils.Vector(a), mathutils.Vector(b)
    d = b - a
    m = d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
    m.translation = (a + b) / 2
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r, radius2=r, depth=d.length, matrix=m)


def ball(bm, c, r):
    m = Matrix.Translation(c)
    bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=6, radius=r, matrix=m)


def gold_object(name, build):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    build(bm)
    uv = bm.loops.layers.uv.new('UVMap')
    for f in bm.faces:
        for loop in f.loops:
            loop[uv].uv = (0.5, 0.5)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    return bpy.data.objects.new(name, me)


def export(objs, name):
    folder = os.path.join(OUT, name)
    os.makedirs(folder, exist_ok=True)
    for o in objs:
        bpy.context.scene.collection.objects.link(o)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(folder, name + '.fbx'), use_selection=True, object_types={'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_tspace=True,
                             add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False)
    tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs)
    for o in objs:
        bpy.context.scene.collection.objects.unlink(o)
    print('z3_r1072_flags: %s  %d triangles' % (name, tris))
    return folder, tris


# ---------------------------------------------------------------- places (the game frame: x east, y up, z north)

def blender_matrix(pos, yaw):
    x, y, z = pos
    return Matrix.Translation((x, z, y)) @ Matrix.Rotation(-math.radians(yaw), 4, 'Z')


def unity_matrix(m):
    u = S @ m @ S @ R
    return [round(u[r][c], 5) for r in range(3) for c in range(4)]


# the model's front is Blender -Y = the game's -z (south) at yaw 0; a builder normal -> yaw
YAW = {(0, 0, -1): 0.0, (0, 0, 1): 180.0, (1, 0, 0): -90.0, (-1, 0, 0): 90.0}


def places():
    p = {'lining': [], 'wall': [], 'gate': [], 'tower': [], 'yard': [], 'pennant': []}
    zs, zn = BRIDGE_Z0 + 0.2, BRIDGE_Z1 - 0.2
    for rx in ROWS_X:
        x = rx - 1.75
        p['lining'].append(((x, TOWER_Y + 3, zs + KN_LINING + 0.03), YAW[(0, 0, 1)]))
        p['lining'].append(((x, TOWER_Y + 3, zn - KN_LINING - 0.03), YAW[(0, 0, -1)]))
        p['wall'].append(((x, TOWER_Y + 2.6, zs - BRIDGE_WALL_T - 0.03), YAW[(0, 0, -1)]))
        p['wall'].append(((x, TOWER_Y + 2.6, zn + BRIDGE_WALL_T + 0.03), YAW[(0, 0, 1)]))
    p['gate'].append(((-4.5, TOWER_Y - 3, GATE_Z1 + 0.03), YAW[(0, 0, 1)]))
    # the yard's north end (KnightStablesBuilder.Sheet: zone 2 dresses that court's floor, zone 3 its banners - Z2's note
    # 12-13): four on the north wall, two on the west wall
    for x in (-32.0, -22.0, 22.0, 32.0):
        p['yard'].append(((x, 3.0, YARD_Z1 - 0.03), YAW[(0, 0, -1)]))
    for z in (90.0, 100.0):
        p['yard'].append(((WEST_X0 + 0.03, 3.0, z), YAW[(1, 0, 0)]))
    top = TOWER_Y + GATE_TOWER_TOP
    for z in (GATE_TOWER_ZS, GATE_TOWER_ZN):
        p['tower'].append(((GATE_TOWER_X + GATE_TOWER_R + 0.03, TOWER_Y + 5.2, z), YAW[(1, 0, 0)]))
        # the pennant: its pole at the tower's axis, the cloth flying outward - the south tower's south, the north tower's
        # north - so its faces (two-sided) look east and west, along the course: the builder's picture flew east and was
        # edge-on to the runners on the bridge (12-13 copy shot 20)
        p['pennant'].append(((GATE_TOWER_X, top + 7.6, z), 90.0 if z < (GATE_TOWER_ZS + GATE_TOWER_ZN) / 2 else -90.0))
    return p


def write_places(models):
    entries = []
    for name, spots in models:
        for pos, yaw in spots:
            entries.append({'m': 'Z3/' + name, 'x': unity_matrix(blender_matrix(pos, yaw))})
    mine = lambda e: e['m'].startswith('Z3/Z3_B20_') or e['m'].startswith('Z3/Z3_B22_')
    with open(PART, encoding='utf-8', newline='') as f:
        raw = f.read()
    part = json.loads(raw)
    part['places'] = [e for e in part['places'] if not mine(e)] + entries
    part['counts'] = {}
    for e in part['places']:
        part['counts'][e['m']] = part['counts'].get(e['m'], 0) + 1
    txt = json.dumps(part, indent=0)
    if '\r\n' in raw:
        txt = txt.replace('\n', '\r\n')
    with open(PART, 'w', encoding='utf-8', newline='') as f:
        f.write(txt + raw[len(raw.rstrip('\r\n')):])
    with open(MERGED, encoding='utf-8') as f:             # read just before writing: the other zones append too
        merged = json.load(f)
    before = len(merged['places'])
    merged['places'] = [e for e in merged['places'] if not mine(e)] + entries
    with open(MERGED, 'w', encoding='utf-8') as f:
        json.dump(merged, f, separators=(',', ':'))
    print('z3_r1072_flags: %d places; ks_dressing.json %d -> %d' % (len(entries), before, len(merged['places'])))


# ---------------------------------------------------------------- main

def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    o = args()
    ban_im, ban_px = load(os.path.join(FLAGS, 'Z_FLAG_1_wall_banner.png'))
    pen_im, pen_px = load(os.path.join(FLAGS, 'Z_FLAG_2_tower_pennant.png'))
    ban_mask, pen_mask = mask_of(ban_px), mask_of(pen_px)
    p = places()
    total = 0
    models = []
    for key, (w, h) in SIZES.items():
        name = 'Z3_B20_banner_' + key
        folder = os.path.join(OUT, name)
        os.makedirs(folder, exist_ok=True)
        cloth_png = os.path.join(folder, 'z3_flag_banner.png')
        gold_png = os.path.join(folder, 'z3_flag_gold.png')
        save_picture(ban_im, cloth_png)
        save_gold(gold_png)
        cloth = banner_cloth(name + '_cloth', ban_mask, 1024, w, h)
        cloth.data.materials.append(material('z3_flag_banner', cloth_png))

        def pole(bm, w=w, h=h):
            y, z, half = -0.02, h / 2 + 0.05, (w + 0.3) / 2
            rod(bm, (-half, y, z), (half, y, z), 0.028)
            for s in (-1, 1):
                ball(bm, (s * (half + 0.035), y, z), 0.05)
                rod(bm, (s * (w / 2 - 0.08), y, z), (s * (w / 2 - 0.08), 0.03, z), 0.012, 6)   # the hooks back to the wall
        rodob = gold_object(name + '_pole', pole)
        rodob.data.materials.append(material('z3_flag_gold', gold_png))
        _, tris = export([cloth, rodob], name)
        total += tris * len(p[key])
        models.append((name, p[key]))
    # the pennant
    name = 'Z3_B22_pennant'
    folder = os.path.join(OUT, name)
    os.makedirs(folder, exist_ok=True)
    cloth_png = os.path.join(folder, 'z3_flag_pennant.png')
    gold_png = os.path.join(folder, 'z3_flag_gold.png')
    save_picture(pen_im, cloth_png)
    save_gold(gold_png)
    pw, ph = 1.1, 0.48
    cloth = pennant_cloth(name + '_cloth', pen_mask, pw, ph)
    cloth.location.x = 0.05
    cloth.data.materials.append(material('z3_flag_pennant', cloth_png))

    def pennant_pole(bm):
        rod(bm, (0, 0, -1.7), (0, 0, 0.45), 0.035)          # down into the A08 spire, up past the cloth
        ball(bm, (0, 0, 0.52), 0.075)
        for zz in (ph / 2 - 0.03, -ph / 2 + 0.03):          # the two rings the cloth hangs from
            bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=0.05, radius2=0.05, depth=0.04,
                                  matrix=Matrix.Translation((0, 0, zz)))
    pole = gold_object(name + '_pole', pennant_pole)
    pole.data.materials.append(material('z3_flag_gold', gold_png))
    bpy.context.scene.collection.objects.link(cloth)
    bpy.context.view_layer.objects.active = cloth
    cloth.select_set(True)
    bpy.ops.object.transform_apply(location=True)
    bpy.context.scene.collection.objects.unlink(cloth)
    _, tris = export([cloth, pole], name)
    total += tris * len(p['pennant'])
    models.append((name, p['pennant']))
    if o.get('write', '1') != '0':
        write_places(models)
    print('z3_r1072_flags: all flags %d triangles' % total)


if __name__ == '__main__':
    main()
