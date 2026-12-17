"""Shared helpers for the art-style research scenes (Blender 5.x, headless).

Run a scene script with:
  "C:\\Program Files (x86)\\Steam\\steamapps\\common\\Blender\\blender.exe" -b --factory-startup --python <script.py> -- <args>
Names follow the team's Blender skill pack: COL_ collections, SM_ meshes, MAT_ materials, LGT_ lights, CAM_ cameras.
"""
import math
import os

import bpy
from mathutils import Vector


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = 'METRIC'
    return scene


def collection(name, parent=None):
    col = bpy.data.collections.get(name) or bpy.data.collections.new(name)
    parent = parent or bpy.context.scene.collection
    if col.name not in parent.children:
        parent.children.link(col)
    return col


def move_to(obj, col):
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    col.objects.link(obj)


def bounds(objs):
    """World-space min and max corners over mesh objects."""
    lo, hi = Vector((1e9, 1e9, 1e9)), Vector((-1e9, -1e9, -1e9))
    for o in objs:
        if o.type != 'MESH':
            continue
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            lo = Vector((min(lo.x, w.x), min(lo.y, w.y), min(lo.z, w.z)))
            hi = Vector((max(hi.x, w.x), max(hi.y, w.y), max(hi.z, w.z)))
    return lo, hi


def import_glb(path, name, col):
    """One GLB as one root empty named SM_<name> with its meshes under it, standing on z = 0 and centred in x and y."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == 'MESH']
    root = bpy.data.objects.new('SM_' + name, None)
    col.objects.link(root)
    for o in new:
        move_to(o, col)
        if o.parent is None:
            o.parent = root
    bpy.context.view_layer.update()
    lo, hi = bounds(meshes)
    centre = (lo + hi) / 2
    for o in new:
        if o.parent == root:
            o.location -= Vector((centre.x, centre.y, lo.z))
    for i, m in enumerate(meshes):
        m.name = 'SM_%s_%d' % (name, i) if len(meshes) > 1 else 'SM_%s_mesh' % name
    bpy.context.view_layer.update()
    return root, meshes


def stats(meshes):
    verts = sum(len(m.data.vertices) for m in meshes)
    tris = sum(sum(len(p.vertices) - 2 for p in m.data.polygons) for m in meshes)
    lo, hi = bounds(meshes)
    return {'verts': verts, 'tris': tris, 'size': [round(v, 3) for v in (hi - lo)]}


def fit_height(root, meshes, height):
    """Scale the root so the meshes are this tall; returns the factor."""
    bpy.context.view_layer.update()
    lo, hi = bounds(meshes)
    k = height / max(1e-6, hi.z - lo.z)
    root.scale = root.scale * k
    bpy.context.view_layer.update()
    return k


def fit_longest(root, meshes, length):
    bpy.context.view_layer.update()
    lo, hi = bounds(meshes)
    k = length / max(1e-6, max(hi.x - lo.x, hi.y - lo.y))
    root.scale = root.scale * k
    bpy.context.view_layer.update()
    return k


def srgb(hex_colour, alpha=1.0):
    """#rrggbb as the linear colour Blender wants."""
    h = hex_colour.lstrip('#')
    out = []
    for i in (0, 2, 4):
        c = int(h[i:i + 2], 16) / 255.0
        out.append(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4)
    return (out[0], out[1], out[2], alpha)


def sun(name, travel, strength, colour=(1.0, 0.95, 0.86), angle_deg=3.0, col=None):
    """A sun whose light travels along `travel` (a vector, need not be unit)."""
    data = bpy.data.lights.new(name, 'SUN')
    data.energy = strength
    data.color = colour
    data.angle = math.radians(angle_deg)
    obj = bpy.data.objects.new(name, data)
    (col or bpy.context.scene.collection).objects.link(obj)
    obj.rotation_euler = Vector(travel).normalized().to_track_quat('-Z', 'Y').to_euler()
    return obj


def sky_world(colour_hex, strength, horizon_hex=None):
    """A plain sky: one colour, or a soft gradient from the horizon colour up to it."""
    world = bpy.data.worlds.new('WORLD_Sky')
    bpy.context.scene.world = world
    world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputWorld')
    bg = nt.nodes.new('ShaderNodeBackground')
    bg.inputs['Strength'].default_value = strength
    nt.links.new(bg.outputs['Background'], out.inputs['Surface'])
    if horizon_hex:
        coord = nt.nodes.new('ShaderNodeTexCoord')
        sep = nt.nodes.new('ShaderNodeSeparateXYZ')
        ramp = nt.nodes.new('ShaderNodeValToRGB')
        ramp.color_ramp.elements[0].position = 0.0
        ramp.color_ramp.elements[0].color = srgb(horizon_hex)
        ramp.color_ramp.elements[1].position = 0.45
        ramp.color_ramp.elements[1].color = srgb(colour_hex)
        nt.links.new(coord.outputs['Generated'], sep.inputs['Vector'])
        nt.links.new(sep.outputs['Z'], ramp.inputs['Fac'])
        nt.links.new(ramp.outputs['Color'], bg.inputs['Color'])
    else:
        bg.inputs['Color'].default_value = srgb(colour_hex)
    return world


def camera(name, location, target, lens=35.0, col=None):
    data = bpy.data.cameras.new(name)
    data.lens = lens
    data.clip_end = 2000
    obj = bpy.data.objects.new(name, data)
    (col or bpy.context.scene.collection).objects.link(obj)
    obj.location = location
    empty = bpy.data.objects.new('EMPTY_CamTarget_' + name[4:], None)
    (col or bpy.context.scene.collection).objects.link(empty)
    empty.location = target
    track = obj.constraints.new('TRACK_TO')
    track.target = empty
    track.track_axis = 'TRACK_NEGATIVE_Z'
    track.up_axis = 'UP_Y'
    bpy.context.scene.camera = obj
    return obj


def cycles(scene, width, height, samples=96, view='Standard', look=None, exposure=0.0):
    scene.render.engine = 'CYCLES'
    scene.render.resolution_x, scene.render.resolution_y = width, height
    scene.render.resolution_percentage = 100
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    try:
        prefs = bpy.context.preferences.addons['cycles'].preferences
        for kind in ('OPTIX', 'CUDA'):
            try:
                prefs.compute_device_type = kind
                prefs.get_devices()
                on = [d for d in prefs.devices if d.type == kind]
                if on:
                    for d in prefs.devices:
                        d.use = d.type == kind
                    scene.cycles.device = 'GPU'
                    break
            except Exception:
                continue
    except Exception:
        pass
    vs = scene.view_settings
    try:
        vs.view_transform = view
    except Exception:
        vs.view_transform = 'Standard'
    if look:
        try:
            vs.look = look
        except Exception:
            pass
    vs.exposure = exposure
    scene.render.image_settings.file_format = 'PNG'
    scene.render.film_transparent = False


def render(path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def clay_wire(name='MAT_Check_ClayWire', clay='#c9c4bc', wire='#1a1a1a', size=0.9):
    """A grey clay with the mesh's edges drawn on it: for looking at topology."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes.get('Principled BSDF')
    bsdf.inputs['Roughness'].default_value = 0.8
    w = nt.nodes.new('ShaderNodeWireframe')
    w.use_pixel_size = True
    w.inputs['Size'].default_value = size
    mix = nt.nodes.new('ShaderNodeMix')
    mix.data_type = 'RGBA'
    mix.inputs['A'].default_value = srgb(clay)
    mix.inputs['B'].default_value = srgb(wire)
    nt.links.new(w.outputs['Fac'], mix.inputs['Factor'])
    nt.links.new(mix.outputs['Result'], bsdf.inputs['Base Color'])
    return m
