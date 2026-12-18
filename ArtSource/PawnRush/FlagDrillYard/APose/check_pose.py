"""R1080 (12-17): textured close pictures of a rigged A-pose person in chosen clip moments (a check sheet).

    blender -b --factory-startup --python check_pose.py -- <zone>/<asset> <clip>@<seconds> [<clip>@<seconds> ...]
            [--views front,3q,side] [--out name]

Imports ../Models/<zone>/<asset>/<asset>_rigged.fbx (what goes to Unity), paints it with <asset>_BaseColor, puts each
clip at its second and renders every view: one row a moment -> ../Models/<zone>/<asset>/<out or asset>_check.png.
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.normpath(os.path.join(HERE, '..', 'Models'))
SIZE = 420
VIEW = {'front': 0.0, '3q': 35.0, 'side': 90.0, 'back': 180.0, '3qr': -35.0}

a = sys.argv[sys.argv.index('--') + 1:]
key = a[0]
moments = [x for x in a[1:] if '@' in x]
views = ['front', '3q', 'side']
out_name = None
for i, x in enumerate(a):
    if x == '--views':
        views = a[i + 1].split(',')
    if x == '--out':
        out_name = a[i + 1]
zone, asset = key.split('/')
folder = os.path.join(MODELS, zone, asset)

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
bg.inputs[0].default_value = (0.82, 0.84, 0.86, 1)
bg.inputs[1].default_value = 0.9
bpy.ops.import_scene.fbx(filepath=os.path.join(folder, asset + '_rigged.fbx'))
sc.render.fps = 30
rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
for m in meshes:                           # only the full mesh (LOD0) is pictured
    if '_LOD' in m.name and not m.name.endswith('_LOD0'):
        m.hide_render = True
mat = bpy.data.materials.new('tex')
mat.use_nodes = True
nt = mat.node_tree
bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
tex = nt.nodes.new('ShaderNodeTexImage')
tex.image = bpy.data.images.load(os.path.join(folder, asset + '_BaseColor.png'))
nt.links.new(tex.outputs[0], bsdf.inputs['Base Color'])
bsdf.inputs['Roughness'].default_value = 0.75
for m in meshes:
    m.data.materials.clear()
    m.data.materials.append(mat)
H = max((m.matrix_world @ Vector(c)).z for m in meshes for c in m.bound_box)
for yaw, power in ((-40, 3.0), (70, 1.3)):
    s = bpy.data.lights.new('s', 'SUN')
    s.energy = power
    ob = bpy.data.objects.new('s', s)
    ob.rotation_euler = (math.radians(50), 0, math.radians(yaw))
    sc.collection.objects.link(ob)
cam = bpy.data.cameras.new('c')
cam.type = 'ORTHO'
cam.ortho_scale = H * 1.25
cob = bpy.data.objects.new('c', cam)
sc.collection.objects.link(cob)
sc.camera = cob
centre = Vector((0, 0, H * 0.5))
actions = {act.name.split('|')[-1]: act for act in bpy.data.actions}
rows = []
for mo in moments:
    clip, t = mo.split('@')
    act = actions.get(clip)
    if act is None:
        raise SystemExit('check_pose: no clip %r (%s)' % (clip, ', '.join(sorted(actions))))
    rig.animation_data.action = act
    sc.frame_set(int(round(float(t) * 30)) + int(act.frame_range[0]))
    row = []
    for v in views:
        y = math.radians(VIEW[v])
        d = Vector((math.sin(y), -math.cos(y), 0.12)).normalized()
        cob.location = centre + d * H * 4
        cob.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        p = os.path.join(bpy.app.tempdir, 'chk.png')
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(p)
        row.append(np.array(im.pixels[:], dtype=np.float32).reshape(SIZE, SIZE, 4))
        bpy.data.images.remove(im)
    rows.append(np.concatenate(row, axis=1))
sheet = np.concatenate(rows[::-1], axis=0)
img = bpy.data.images.new('sheet', sheet.shape[1], sheet.shape[0], alpha=True)
img.pixels = sheet.ravel()
img.filepath_raw = os.path.join(folder, (out_name or asset) + '_check.png')
img.file_format = 'PNG'
img.save()
print('CHECK', img.filepath_raw, moments)
