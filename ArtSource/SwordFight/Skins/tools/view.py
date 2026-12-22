# Sword skins Set1: the studio (the same light as Set3's pictures) and renders laid on the sheet's own pixels.
import bpy, os, mathutils
import numpy as np
from sheet import load, save

def studio():
    sc = bpy.context.scene
    for e in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try: sc.render.engine = e; break
        except TypeError: pass
    sc.view_settings.view_transform = 'Standard'; sc.view_settings.look = 'None'; sc.view_settings.exposure = 0; sc.view_settings.gamma = 1; sc.render.film_transparent = True
    sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'; sc.render.resolution_percentage = 100
    w = bpy.data.worlds.new("studio"); sc.world = w; w.use_nodes = True; nt = w.node_tree; bg = next(n for n in nt.nodes if n.type == 'BACKGROUND')
    # white room with a dark floor and two dark side cards: polished metal gets the sheet's dark reflections
    tc = nt.nodes.new("ShaderNodeTexCoord"); sp = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(tc.outputs["Generated"], sp.inputs[0])
    def ramp(src, stops):
        mr = nt.nodes.new("ShaderNodeMapRange"); mr.inputs["From Min"].default_value = -1; nt.links.new(src, mr.inputs[0])
        r = nt.nodes.new("ShaderNodeValToRGB"); nt.links.new(mr.outputs[0], r.inputs[0]); el = r.color_ramp.elements
        el[0].position, el[0].color = stops[0][0], (*(stops[0][1],) * 3, 1); el[1].position, el[1].color = stops[-1][0], (*(stops[-1][1],) * 3, 1)
        for p, v in stops[1:-1]: e = el.new(p); e.color = (v, v, v, 1)
        return r.outputs[0]
    a = ramp(sp.outputs["Z"], [(0.16, 0.80), (0.36, 0.87), (0.49, 0.95), (0.62, 1.05), (0.88, 0.92)]); b = ramp(sp.outputs["X"], [(0.04, 0.95), (0.16, 0.52), (0.36, 1.0), (0.58, 1.02), (0.80, 0.52), (0.96, 0.95)])
    mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = 'RGBA'; mx.blend_type = 'MULTIPLY'
    s = {i.identifier: i for i in mx.inputs}; s["Factor_Float"].default_value = 1; nt.links.new(a, s["A_Color"]); nt.links.new(b, s["B_Color"])
    nt.links.new(next(o for o in mx.outputs if o.identifier == "Result_Color"), bg.inputs[0]); bg.inputs[1].default_value = 1.15
    for i, (e, r) in enumerate(((2.3, (0.9, -0.15, -0.15)), (2.3, (-0.9, -0.15, 0.15)), (1.7, (0, 1.25, 0)), (1.7, (0, -1.25, 0)))):
        sun = bpy.data.objects.new(f"sun{i}", bpy.data.lights.new(f"sun{i}", 'SUN')); sc.collection.objects.link(sun); sun.data.energy = e; sun.data.specular_factor = 0.08; sun.data.angle = 0.15; sun.rotation_euler = r
    cd = bpy.data.cameras.new("cam"); cd.type = 'ORTHO'; cd.clip_end = 20; cam = bpy.data.objects.new("cam", cd); sc.collection.objects.link(cam); sc.camera = cam; return cam

DIR = {"f": (0, -1, 0), "b": (0, 1, 0), "s": (1, 0, 0), "l": (-1, 0, 0), "q": (0.66, -0.70, 0.27), "p": (-0.66, 0.70, 0.27)}
def shot(cam, d, centre, height, res, tmp, samples=16):
    """orthographic picture from direction d: centre = (across, z) of the picture's middle in model units; (rows, cols, 4), row 0 = top"""
    sc = bpy.context.scene; v = mathutils.Vector(DIR[d]).normalized(); q = (-v).to_track_quat('-Z', 'Y'); right = q @ mathutils.Vector((1, 0, 0)); up = q @ mathutils.Vector((0, 1, 0))
    sc.render.resolution_x, sc.render.resolution_y = res[1], res[0]; cam.data.sensor_fit = 'VERTICAL'; cam.data.ortho_scale = height; cam.rotation_euler = q.to_euler(); m = mathutils.Vector((0, 0, centre[1]))
    cam.location = m + right * centre[0] + v * 3; sc.eevee.taa_render_samples = samples; sc.render.filepath = tmp; bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(tmp, check_existing=False); a = np.empty(res[0] * res[1] * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); os.remove(tmp); return a.reshape(res[0], res[1], 4)[::-1].copy()
def over(a): return a[..., :3] * a[..., 3:] + (1 - a[..., 3:])
def on_sheet(cam, S, d, tmp, samples=10):
    """the model at the sheet's own pixels in the front sheet's frame (the back mirrored): colour over white, coverage"""
    ax = S.axis if d in "fb" else S.sx; across = (S.w / 2 - ax) / S.sc * (-1 if d in "bl" else 1); a = shot(cam, d, (across, (S.foot - S.h / 2) / S.sc), S.h / S.sc, (S.h, S.w), tmp, samples)
    if d in "bl": a = a[:, ::-1]                             # the cameras behind and on the left see the picture the other way round
    return over(a), a[..., 3]
