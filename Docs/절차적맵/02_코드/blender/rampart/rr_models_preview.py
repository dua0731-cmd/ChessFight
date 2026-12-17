"""Look at generated models before using them: size, triangle count, and a small picture from four sides and the top.

  blender -b --factory-startup --python rr_models_preview.py -- --models <dir> --out <dir> [--names a,b,c]

Each model is imported, joined to one object and stood on the ground at the origin WITHOUT turning it, so the
pictures show how the file itself is oriented: the "front" picture looks along +Y (the camera stands at -Y).
Prints one line a model: PREV name tris dims(x,y,z) materials images.
"""
import math
import os
import sys

import bpy
from mathutils import Vector

sys.path.append(r'C:\cf-art\blender\proc')
import pg_render as R      # noqa: E402
import pg_mats             # noqa: E402


def load(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == 'MESH']
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for o in new:
        if o != ob and o.name in bpy.data.objects:
            bpy.data.objects.remove(o, do_unlink=True)
    return ob


def bounds(ob):
    pts = [ob.matrix_world @ v.co for v in ob.data.vertices]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return lo, hi


def main():
    argv = sys.argv[sys.argv.index('--') + 1:]
    arg = dict(zip(argv[0::2], argv[1::2]))
    mdir, out = arg['--models'], arg['--out']
    names = [n for n in arg.get('--names', '').split(',') if n] or sorted(f[:-4] for f in os.listdir(mdir) if f.endswith('.glb'))
    os.makedirs(out, exist_ok=True)
    for name in names:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        sc = bpy.context.scene
        ob = load(os.path.join(mdir, name + '.glb'))
        lo, hi = bounds(ob)
        ob.location = (-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)
        d = hi - lo
        tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        imgs = sorted({n.image.name + ' %dx%d' % tuple(n.image.size) for m in ob.data.materials if m and m.use_nodes
                       for n in m.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image})
        print('PREV %-14s tris %7d dims %.3f %.3f %.3f mats %d %s' % (name, tris, d.x, d.y, d.z, len(ob.data.materials), '; '.join(imgs)), flush=True)
        sc.world = pg_mats.world(top='#9fc4ee', horizon='#e6eef7', ground='#cfcfcf', light=1.0, seen=1.0)
        R.sun('Sun', 50.0, 60.0, 3.0, colour=(1.0, 0.97, 0.92), angle_deg=3.0)
        R.cycles(420, 420, samples=24, exposure=0.0, bounces=2)
        r = max(d.x, d.y, d.z) * 1.9
        c = (0.0, 0.0, d.z / 2)
        views = {'front': (0, -r, d.z * 0.55), 'right': (r, 0, d.z * 0.55), 'back': (0, r, d.z * 0.55), 'left': (-r, 0, d.z * 0.55),
                 'top': (0.001, -0.001, r * 1.25)}
        for v, pos in views.items():
            cam = R.camera(v, pos, c, lens=50)
            sc.camera = cam
            R.render(os.path.join(out, '%s_%s.png' % (name, v)))


main()
