"""R1080 (12-16): reference pictures of the four flag drill yard people whose arms are fused to the body.

User 12-16 picked new A-pose models (arms away from the body) for the hoister, the drill instructor, the royal guard
and the sabre officer. The pictures the kit models were made from live on another PC, so this renders the models in
the game (Assets/Resources/FlagDrillYard/Models/<zone>/<name>/<name>_rigged.fbx, bind pose, the 12-15 cloth colours)
from the front, the side, the back and three-quarters on white, and tiles them into one sheet per person:
refs/<name>_ref.png. Codex gets these as the "same person" reference (PROMPT.md beside this file).
Run:
  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python render_refs.py
"""
import math
import os

import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
MODELS = os.path.join(REPO, 'Assets', 'Resources', 'FlagDrillYard', 'Models')
OUT = os.path.join(HERE, 'refs')
PEOPLE = [('Z1', 'Z1_A14_hoister'), ('Z1', 'Z1_A15_drill_instructor'),
          ('Z3', 'Z3_A01_royal_guard'), ('Z3', 'Z3_A02_sabre_officer')]
VIEWS = [('front', 0), ('side', 90), ('back', 180), ('three_quarter', 35)]   # yaw from the model's front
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
    sc.render.film_transparent = False
    sc.view_settings.view_transform = 'Standard'
    world = bpy.data.worlds.new('white')
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND')
    bg.inputs[0].default_value = (1, 1, 1, 1)
    bg.inputs[1].default_value = 1.0
    sc.world = world
    return sc


def material(folder, name):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = bpy.data.images.load(os.path.join(folder, name + '_trellis_BaseColor.png'))
    nt.links.new(tex.outputs[0], bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value = 0.8
    return mat


def bounds(meshes):
    pts = [m.matrix_world @ Vector(c) for m in meshes for c in m.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return lo, hi


def render(zone, name):
    sc = reset()
    folder = os.path.join(MODELS, zone, name)
    bpy.ops.import_scene.fbx(filepath=os.path.join(folder, name + '_rigged.fbx'))
    for ob in bpy.data.objects:
        if ob.type == 'ARMATURE':
            ob.data.pose_position = 'REST'
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    mat = material(folder, name)
    for m in meshes:
        m.data.materials.clear()
        m.data.materials.append(mat)
    bpy.context.view_layer.update()
    lo, hi = bounds(meshes)
    centre = (lo + hi) / 2
    height = hi.z - lo.z
    # key and fill lights, soft
    for yaw, power in ((-40, 3.0), (60, 1.2)):
        sun = bpy.data.lights.new('sun', 'SUN')
        sun.energy = power
        sun.angle = math.radians(20)
        ob = bpy.data.objects.new('sun', sun)
        ob.rotation_euler = (math.radians(50), 0, math.radians(yaw))
        sc.collection.objects.link(ob)
    cam = bpy.data.cameras.new('cam')
    cam.type = 'ORTHO'
    cam.ortho_scale = height * 1.2
    cob = bpy.data.objects.new('cam', cam)
    sc.collection.objects.link(cob)
    sc.camera = cob
    tiles = []
    for view, yaw in VIEWS:
        # the kit models face -Y in Blender after the FBX import (Unity +Z forward)
        a = math.radians(yaw)
        tilt = math.radians(8 if view == 'three_quarter' else 0)
        d = Vector((math.sin(a) * math.cos(tilt), -math.cos(a) * math.cos(tilt), math.sin(tilt)))
        cob.location = centre + d * (height * 4)
        cob.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        path = os.path.join(OUT, '_%s_%s.png' % (name, view))
        sc.render.filepath = path
        bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(path)
        px = np.array(img.pixels[:], dtype=np.float32).reshape(SIZE, SIZE, 4)
        tiles.append(px)
        bpy.data.images.remove(img)
        os.remove(path)
    sheet = np.concatenate(tiles, axis=1)
    out = bpy.data.images.new(name + '_ref', SIZE * len(VIEWS), SIZE, alpha=True)
    out.pixels = sheet.ravel()
    out.filepath_raw = os.path.join(OUT, name + '_ref.png')
    out.file_format = 'PNG'
    out.save()
    print('REF', name, 'height %.2f' % height, out.filepath_raw)


os.makedirs(OUT, exist_ok=True)
for z, n in PEOPLE:
    render(z, n)
