"""R1080 (12-17): first look at the user's Tripo A-pose people (tripo/<name>/*.fbx).

Prints each model's objects, triangles, size, armature (if any), texture sizes, and renders front + side on white
to tripo/<name>/_look.png. Run:
  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python inspect_tripo.py
"""
import glob
import math
import os

import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
SIZE = 768


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    for engine in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE'):
        try:
            sc.render.engine = engine
            break
        except TypeError:
            continue
    sc.render.resolution_x = sc.render.resolution_y = SIZE
    sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new('w')
    sc.world = w
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND')
    bg.inputs[0].default_value = (1, 1, 1, 1)
    return sc


for fbx in sorted(glob.glob(os.path.join(HERE, 'tripo', '*', '*.fbx'))):
    sc = reset()
    bpy.ops.import_scene.fbx(filepath=fbx)
    name = os.path.basename(os.path.dirname(fbx))
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    tris = sum(sum(len(p.vertices) - 2 for p in m.data.polygons) for m in meshes)
    pts = [m.matrix_world @ Vector(c) for m in meshes for c in m.bound_box]
    lo = Vector([min(p[i] for p in pts) for i in range(3)])
    hi = Vector([max(p[i] for p in pts) for i in range(3)])
    print('TRIPO', name, 'objects', [(o.name, o.type) for o in bpy.data.objects], 'tris', tris,
          'size', tuple(round(v, 3) for v in hi - lo), 'lo', tuple(round(v, 3) for v in lo))
    for im in bpy.data.images:
        print('TRIPO', name, 'image', im.name, tuple(im.size))
    for m in meshes:
        print('TRIPO', name, 'mesh', m.name, 'mats', [s.material.name if s.material else None for s in m.material_slots],
              'uv', [u.name for u in m.data.uv_layers], 'verts', len(m.data.vertices))
    for o in bpy.data.objects:
        if o.type == 'ARMATURE':
            print('TRIPO', name, 'bones', [b.name for b in o.data.bones])
    for yaw, power in ((-40, 3.0), (60, 1.2)):
        s = bpy.data.lights.new('s', 'SUN')
        s.energy = power
        ob = bpy.data.objects.new('s', s)
        ob.rotation_euler = (math.radians(50), 0, math.radians(yaw))
        sc.collection.objects.link(ob)
    cam = bpy.data.cameras.new('c')
    cam.type = 'ORTHO'
    h = max(hi - lo)
    cam.ortho_scale = h * 1.15
    cob = bpy.data.objects.new('c', cam)
    sc.collection.objects.link(cob)
    sc.camera = cob
    centre = (lo + hi) / 2
    tiles = []
    for d in (Vector((0, -1, 0)), Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((-1, 0, 0))):
        cob.location = centre + d * h * 4
        cob.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        p = os.path.join(HERE, 'tripo', name, '_v.png')
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(p)
        tiles.append(np.array(im.pixels[:], dtype=np.float32).reshape(SIZE, SIZE, 4))
        bpy.data.images.remove(im)
        os.remove(p)
    out = bpy.data.images.new('o', SIZE * 4, SIZE, alpha=True)
    out.pixels = np.concatenate(tiles, axis=1).ravel()
    out.filepath_raw = os.path.join(HERE, 'tripo', name, '_look.png')
    out.file_format = 'PNG'
    out.save()
