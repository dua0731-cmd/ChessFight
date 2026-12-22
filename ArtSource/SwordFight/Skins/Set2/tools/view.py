# Sword skins Set2: the studio of Set3 (same room; its suns at a quarter, so that a white surface that faces the camera
# comes out white at a white colour and no colour has to be painted darker) and its cameras on the pixel grid of the sheets.
import bpy, os, mathutils, tempfile
import numpy as np
from sheetlib import *

def studio():
    sc = bpy.context.scene
    for e in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try: sc.render.engine = e; break
        except TypeError: pass
    sc.view_settings.view_transform = 'Standard'; sc.eevee.taa_render_samples = 24
    w = bpy.data.worlds.new("studio"); sc.world = w; w.use_nodes = True; nt = w.node_tree; bg = next(n for n in nt.nodes if n.type == 'BACKGROUND')
    # white room with a dark floor and two dark side cards: polished silver gets the sheet's dark reflections
    tc = nt.nodes.new("ShaderNodeTexCoord"); sp = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(tc.outputs["Generated"], sp.inputs[0])
    def ramp(src, stops):
        mr = nt.nodes.new("ShaderNodeMapRange"); mr.inputs["From Min"].default_value = -1; nt.links.new(src, mr.inputs[0])
        r = nt.nodes.new("ShaderNodeValToRGB"); nt.links.new(mr.outputs[0], r.inputs[0]); el = r.color_ramp.elements
        el[0].position, el[0].color = stops[0][0], (*(stops[0][1],) * 3, 1); el[1].position, el[1].color = stops[-1][0], (*(stops[-1][1],) * 3, 1)
        for p, v in stops[1:-1]: e = el.new(p); e.color = (v, v, v, 1)
        return r.outputs[0]
    a = ramp(sp.outputs["Z"], [(0.16, 0.80), (0.36, 0.87), (0.49, 0.95), (0.62, 1.05), (0.88, 0.92)])
    b = ramp(sp.outputs["X"], [(0.04, 0.95), (0.16, 0.52), (0.36, 1.0), (0.58, 1.02), (0.80, 0.52), (0.96, 0.95)])
    mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = 'RGBA'; mx.blend_type = 'MULTIPLY'
    s = {i.identifier: i for i in mx.inputs}; s["Factor_Float"].default_value = 1; nt.links.new(a, s["A_Color"]); nt.links.new(b, s["B_Color"])
    nt.links.new(next(o for o in mx.outputs if o.identifier == "Result_Color"), bg.inputs[0]); bg.inputs[1].default_value = 1.15
    for i, (e, r) in enumerate(((.575, (0.9, -0.15, -0.15)), (.575, (-0.9, -0.15, 0.15)), (.425, (0, 1.25, 0)), (.425, (0, -1.25, 0)))):
        sun = bpy.data.objects.new(f"sun{i}", bpy.data.lights.new(f"sun{i}", 'SUN')); sc.collection.objects.link(sun)
        sun.data.energy = e; sun.data.specular_factor = 0.08; sun.data.angle = 0.15; sun.rotation_euler = r
    cd = bpy.data.cameras.new("cam"); cd.type = 'ORTHO'; cd.clip_end = 20; cam = bpy.data.objects.new("cam", cd); sc.collection.objects.link(cam); sc.camera = cam; return cam

DIR = {"front": (0, -1, 0), "back": (0, 1, 0), "side": (1, 0, 0), "left": (-1, 0, 0), "q": (0.66, -0.70, 0.27), "q2": (-0.66, 0.70, 0.27), "low": (0.5, -0.75, -0.42)}
def render(cam, d, W, H, scale, c, samples=None):
    """an orthographic picture: W x H pixels, `scale` sword lengths high, centred on c; rgba, row 0 at the bottom"""
    sc = bpy.context.scene; sc.render.film_transparent = True; sc.render.resolution_x, sc.render.resolution_y = W, H; cam.data.sensor_fit = 'VERTICAL'; cam.data.ortho_scale = scale
    d = mathutils.Vector(DIR[d] if isinstance(d, str) else d).normalized(); cam.location = mathutils.Vector(c) + d * 3; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    p = os.path.join(tempfile.gettempdir(), f"_s2_{os.getpid()}.png"); sc.render.filepath = p; n = sc.eevee.taa_render_samples; sc.eevee.taa_render_samples = samples or n
    bpy.ops.render.render(write_still=True); sc.eevee.taa_render_samples = n; a = load(p, alpha=True); os.remove(p); return a
def on_sheet(cam, S, g, samples=10):
    """the model at the sheet's own pixels (S = Sheet; g = (grip axis x, y) of the model)"""
    off = (S.w / 2 - S.cx) / S.sc; z = (S.h / 2 - S.rb) / S.sc
    c = {"front": (g[0] + off, 0, z), "back": (g[0] - off, 0, z), "side": (0, g[1] + off, z)}[S.view]
    return render(cam, S.view, S.w, S.h, S.h / S.sc, c, samples)
def over_white(a): return a[..., :3] * a[..., 3:] + (1 - a[..., 3:])
