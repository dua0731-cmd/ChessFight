"""Knight stables: a Blender preview of the stone-wall texture (wall_texture.py) as Unity lays it - in world space, one tile
4.8 x 2.4 m on every face - under a warm sun and a blue sky, so it can be set beside the concept sheet before Unity.

Two shots: `corner` (close, at a pawn's eye, into an inside corner - the view of the user's Unity screenshot of 12-12) and
`far` (a long wall from across a yard, as the sheet KSX_1 shows its end wall).
Run: blender -b --factory-startup -P wall_preview.py -- <height png from WALL_HEIGHT_OUT> <out dir> [tile width m] [height range m]
(wall_texture.py: 4.8 and 0.07, the defaults; wall_from_swatch.py: 3.0 and the range it prints)
"""
import math
import os
import sys

import bpy

args = sys.argv[sys.argv.index('--') + 1:]
HEIGHT_PNG, OUT = args[0], args[1]
TILE_W = float(args[2]) if len(args) > 2 else 4.8
BUMP_M = float(args[3]) if len(args) > 3 else 0.07
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..', '..'))
ALBEDO = os.path.join(ROOT, 'Assets', 'Art', 'PawnRushMap', 'Textures', 'PR_CreamAshlar_Albedo.png')

scene = bpy.context.scene
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)


def box(name, x0, x1, y0, y1, z0, z1, mat):
    bpy.ops.mesh.primitive_cube_add(size=1, location=((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))
    o = bpy.context.object
    o.name = name
    o.scale = (x1 - x0, y1 - y0, z1 - z0)
    bpy.ops.object.transform_apply(location=True, scale=True)   # object space = world space (the shader's world UVs)
    o.data.materials.append(mat)
    return o


def stone_material():
    m = bpy.data.materials.new('Ashlar')
    m.use_nodes = True
    nt = m.node_tree
    p = nt.nodes['Principled BSDF']
    p.inputs['Roughness'].default_value = 0.85
    tc = nt.nodes.new('ShaderNodeTexCoord')
    mp = nt.nodes.new('ShaderNodeMapping')
    mp.inputs['Scale'].default_value = (1 / TILE_W, 1 / TILE_W, 1 / 2.4)
    nt.links.new(tc.outputs['Object'], mp.inputs['Vector'])
    col = nt.nodes.new('ShaderNodeTexImage')
    col.image = bpy.data.images.load(ALBEDO)
    col.projection = 'BOX'
    col.projection_blend = 0.05
    nt.links.new(mp.outputs['Vector'], col.inputs['Vector'])
    nt.links.new(col.outputs['Color'], p.inputs['Base Color'])
    hgt = nt.nodes.new('ShaderNodeTexImage')
    hgt.image = bpy.data.images.load(HEIGHT_PNG)
    hgt.image.colorspace_settings.name = 'Non-Color'
    hgt.projection = 'BOX'
    hgt.projection_blend = 0.05
    nt.links.new(mp.outputs['Vector'], hgt.inputs['Vector'])
    bump = nt.nodes.new('ShaderNodeBump')
    bump.inputs['Distance'].default_value = BUMP_M
    nt.links.new(hgt.outputs['Color'], bump.inputs['Height'])
    nt.links.new(bump.outputs['Normal'], p.inputs['Normal'])
    return m


def flat(name, rgb):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (*rgb, 1)
    m.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = 0.9
    return m


stone = stone_material()
sand = flat('Sand', (0.55, 0.42, 0.28))
# An inside corner: a wall along x (face at y = 0 looking -y) meeting a wall along y (face at x = 0 looking -x), 7 m high,
# and a long wall across a yard for the far shot.
box('wall X', -14, 0.5, 0, 0.5, 0, 7, stone)
box('wall Y', 0, 0.5, -14, 0.5, 0, 7, stone)
box('far wall', -40, 40, 40, 40.5, 0, 7, stone)
box('ground', -60, 60, -60, 60, -1, 0, sand)

world = bpy.data.worlds.new('Sky')
scene.world = world
world.use_nodes = True
world.node_tree.nodes['Background'].inputs['Color'].default_value = (0.50, 0.66, 0.92, 1)
world.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.9
sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN'))
scene.collection.objects.link(sun)
sun.data.energy = 3.2
sun.data.color = (1.0, 0.93, 0.84)
sun.data.angle = math.radians(3)
sun.rotation_euler = (math.radians(50), 0, math.radians(-35))     # from the camera's side, left and high

scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 48
scene.cycles.use_denoising = True
scene.render.resolution_x, scene.render.resolution_y = 1280, 720
scene.view_settings.view_transform = 'AgX'
scene.view_settings.look = 'AgX - Medium High Contrast'


def shoot(name, at, look, lens):
    cam = bpy.data.objects.new(name, bpy.data.cameras.new(name))
    scene.collection.objects.link(cam)
    cam.data.lens = lens
    cam.location = at
    d = [look[i] - at[i] for i in range(3)]
    cam.rotation_euler = (math.atan2(math.hypot(d[0], d[1]), -d[2]), 0, math.atan2(d[1], d[0]) - math.pi / 2)
    scene.camera = cam
    scene.render.filepath = os.path.join(OUT, 'wall_' + name + '.png')
    bpy.ops.render.render(write_still=True)


shoot('corner', (-3.2, -4.5, 1.3), (-0.2, 0.2, 2.6), 24)
shoot('far', (-6, 14, 3), (-6, 40, 3.8), 32)
print('rendered to', OUT)
