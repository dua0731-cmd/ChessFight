"""R1080 (12-17): clay pictures (no texture, a raking light) of a Tripo figure and its prepared game mesh side by side,
to find dents. blender -b --python clay_look.py -- <a.fbx> [<b.fbx> ...] --out <png> [--tex 1] [--views front,3q,back]"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

a = sys.argv[sys.argv.index('--') + 1:]
out = a[a.index('--out') + 1]
views = a[a.index('--views') + 1].split(',') if '--views' in a else ['front', '3q', 'back']
files = [x for x in a if x.lower().endswith('.fbx')]
# --nrm <fbx index>=<normal png>: that file's meshes get the normal map (as the game draws them)
NRM = dict(x.split('=', 1) for x in a[a.index('--nrm') + 1].split(';')) if '--nrm' in a else {}
SIZE = 640
YAW = {'front': 0, '3q': 35, 'side': 90, 'back': 180, '3qb': 145}
rows = []
for fi, f in enumerate(files):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    for e in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE'):
        try:
            sc.render.engine = e
            break
        except TypeError:
            pass
    sc.render.resolution_x = sc.render.resolution_y = SIZE
    sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND')
    bg.inputs[0].default_value = (0.75, 0.78, 0.82, 1); bg.inputs[1].default_value = 0.5
    bpy.ops.import_scene.fbx(filepath=f)
    ms = [o for o in bpy.data.objects if o.type == 'MESH']
    for o in list(bpy.data.objects):
        if o.type == 'MESH' and '_LOD' in o.name and not o.name.endswith('_LOD0'):
            o.hide_render = True
    clay = bpy.data.materials.new('clay'); clay.use_nodes = True
    b = next(n for n in clay.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = (0.8, 0.8, 0.8, 1); b.inputs['Roughness'].default_value = 0.45
    if str(fi) in NRM:
        t = clay.node_tree.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(NRM[str(fi)])
        t.image.colorspace_settings.name = 'Non-Color'
        nm = clay.node_tree.nodes.new('ShaderNodeNormalMap')
        clay.node_tree.links.new(t.outputs['Color'], nm.inputs['Color']); clay.node_tree.links.new(nm.outputs['Normal'], b.inputs['Normal'])
    for m in ms:
        m.data.materials.clear(); m.data.materials.append(clay)
        for p in m.data.polygons:
            p.use_smooth = True
    pts = [m.matrix_world @ Vector(c) for m in ms for c in m.bound_box]
    H = max(p.z for p in pts) - min(p.z for p in pts); z0 = min(p.z for p in pts)
    for yaw, power, el in ((-50, 4.0, 25), (80, 1.0, 40)):
        s = bpy.data.lights.new('s', 'SUN'); s.energy = power
        ob = bpy.data.objects.new('s', s); ob.rotation_euler = (math.radians(90 - el), 0, math.radians(yaw))
        sc.collection.objects.link(ob)
    cam = bpy.data.cameras.new('c'); cam.type = 'ORTHO'; cam.ortho_scale = H * 1.08
    co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co
    c = Vector((0, 0, z0 + H * 0.5))
    row = []
    for v in views:
        y = math.radians(YAW[v])
        d = Vector((math.sin(y), -math.cos(y), 0.05)).normalized()
        co.location = c + d * H * 4
        co.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        p = os.path.join(bpy.app.tempdir, 'clay.png'); sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(p)
        row.append(np.array(im.pixels[:], dtype=np.float32).reshape(SIZE, SIZE, 4)); bpy.data.images.remove(im)
    rows.append(np.concatenate(row, axis=1))
sheet = np.concatenate(rows[::-1], axis=0)
img = bpy.data.images.new('s', sheet.shape[1], sheet.shape[0], alpha=True)
img.pixels = sheet.ravel(); img.filepath_raw = out; img.file_format = 'PNG'; img.save()
print('CLAY', out)
