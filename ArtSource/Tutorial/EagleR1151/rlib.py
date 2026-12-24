# render helpers for bpy (Cycles CPU), shared by the look-see scripts
import bpy, math, sys, os
from mathutils import Vector, Matrix, Quaternion
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
def studio(res=(960,600), samples=16, sun=3.2, bg=(.78,.86,.95), strength=.9, transparent=False):
    s=bpy.context.scene
    s.render.engine='CYCLES'; s.cycles.device='CPU'; s.cycles.samples=samples
    s.cycles.use_denoising=True
    try: s.cycles.denoiser='OPENIMAGEDENOISE'
    except Exception as e: print(e)
    s.cycles.max_bounces=4; s.cycles.diffuse_bounces=2; s.cycles.glossy_bounces=2; s.cycles.use_adaptive_sampling=True
    s.render.resolution_x,s.render.resolution_y=res; s.render.resolution_percentage=100
    s.render.film_transparent=transparent
    s.view_settings.view_transform='AgX' if False else 'Standard'
    w=bpy.data.worlds.new('w'); s.world=w; w.use_nodes=True
    n=w.node_tree.nodes['Background'] if 'Background' in w.node_tree.nodes else w.node_tree.nodes.new('ShaderNodeBackground')
    n.inputs[0].default_value=(*bg,1); n.inputs[1].default_value=strength
    l=bpy.data.lights.new('sun','SUN'); l.energy=sun; l.angle=math.radians(6); l.color=(1,.95,.86)
    o=bpy.data.objects.new('sun',l); s.collection.objects.link(o); o.rotation_euler=(math.radians(48),math.radians(8),math.radians(35))
    l2=bpy.data.lights.new('fill','SUN'); l2.energy=.7; l2.angle=math.radians(40); l2.color=(.8,.88,1)
    o2=bpy.data.objects.new('fill',l2); s.collection.objects.link(o2); o2.rotation_euler=(math.radians(60),0,math.radians(-120))
    return s
def camera(eye, at, lens=50):
    s=bpy.context.scene
    c=bpy.data.cameras.get('cam') or bpy.data.cameras.new('cam')
    o=bpy.data.objects.get('cam')
    if o is None:
        o=bpy.data.objects.new('cam',c); s.collection.objects.link(o)
    c.lens=lens; c.clip_end=200
    o.location=eye; d=Vector(at)-Vector(eye); o.rotation_euler=d.to_track_quat('-Z','Y').to_euler()
    s.camera=o; return o
def shoot(path):
    s=bpy.context.scene; s.render.filepath=path; s.render.image_settings.file_format='PNG'; s.render.image_settings.compression=15
    bpy.ops.render.render(write_still=True)
