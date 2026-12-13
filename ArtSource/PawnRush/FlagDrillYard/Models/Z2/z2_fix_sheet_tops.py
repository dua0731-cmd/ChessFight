"""z2_fix_sheet_tops.py - the sheet-wall tops of a built Z2 stone model, re-mapped without rebuilding it.

    blender -b --factory-startup --python z2_fix_sheet_tops.py -- <model .fbx> [<out .fbx>]

R1080 (12-13, HANDOFF §3 "보관소 문루 지붕 텍스처가 늘어나 보임"): z2_make_common.Parts._sheet_uv gave a face looking up
the U and V of the tile's WIDTH (x / w, y / w), so the 8.35 x 2.0 m wall tile and the 9.22 x 0.78 m plinth tile were
drawn 4 - 12 times too long across the tops of A05's and A06's walls, copings and merlons. The make scripts are fixed
(y / tile height) but need the asset pictures, which are not on every PC; this re-maps the tops of an exported FBX the
same way and writes it back (the same export settings as the make scripts).
"""
import bpy
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))


def main():
    a = sys.argv[sys.argv.index('--') + 1:]
    src = os.path.abspath(a[0])
    out = os.path.abspath(a[1]) if len(a) > 1 else src
    with open(os.path.join(HERE, '..', 'Z1', '_build', 'wall_tiles.json'), encoding='utf-8') as f:
        tiles = json.load(f)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src)
    done = 0
    for ob in [o for o in bpy.data.objects if o.type == 'MESH']:
        me = ob.data
        uv = me.uv_layers.active.data
        tile = {}
        for i, m in enumerate(me.materials):
            for kind in ('wallbase', 'wall'):
                if m is not None and m.name.startswith('fdy_sheet_' + kind):
                    tile[i] = tiles[kind]
                    break
        mw = ob.matrix_world
        rot = mw.to_3x3()
        for poly in me.polygons:
            t = tile.get(poly.material_index)
            if t is None:
                continue
            n = (rot @ poly.normal).normalized()
            if abs(n.z) < max(abs(n.x), abs(n.y)):
                continue
            for li in poly.loop_indices:
                c = mw @ me.vertices[me.loops[li].vertex_index].co
                uv[li].uv = (c.x / t[0], c.y / t[1])
            done += 1
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, path_mode='RELATIVE', apply_scale_options='FBX_SCALE_ALL',
                             mesh_smooth_type='FACE')
    print('z2_fix_sheet_tops:', os.path.basename(src), done, 'top faces re-mapped')


main()
