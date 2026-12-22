# Sword skins Set3: studio renders (front / back / side) beside the sheet, one PNG. shoot(piece, regions) with regions
# {"full": (z0, z1), "hilt": (0, .45)}.
import bpy, os, mathutils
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
    a = ramp(sp.outputs["Z"], [(0.16, 0.80), (0.36, 0.87), (0.49, 0.95), (0.62, 1.05), (0.88, 0.92)]); b = ramp(sp.outputs["X"], [(0.04, 0.95), (0.16, 0.52), (0.36, 1.0), (0.58, 1.02), (0.80, 0.52), (0.96, 0.95)])
    mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = 'RGBA'; mx.blend_type = 'MULTIPLY'
    s = {i.identifier: i for i in mx.inputs}; s["Factor_Float"].default_value = 1; nt.links.new(a, s["A_Color"]); nt.links.new(b, s["B_Color"])
    nt.links.new(next(o for o in mx.outputs if o.identifier == "Result_Color"), bg.inputs[0]); bg.inputs[1].default_value = 1.15
    for i, (e, r) in enumerate(((2.3, (0.9, -0.15, -0.15)), (2.3, (-0.9, -0.15, 0.15)), (1.7, (0, 1.25, 0)), (1.7, (0, -1.25, 0)))):
        sun = bpy.data.objects.new(f"sun{i}", bpy.data.lights.new(f"sun{i}", 'SUN')); sc.collection.objects.link(sun); sun.data.energy = e; sun.data.specular_factor = 0.08; sun.data.angle = 0.15; sun.rotation_euler = r
    cd = bpy.data.cameras.new("cam"); cd.type = 'ORTHO'; cd.clip_end = 20; cam = bpy.data.objects.new("cam", cd); sc.collection.objects.link(cam); sc.camera = cam; return cam
def front(cam, S, gs, out):
    """the front at the sheet's own pixels: colour over white and coverage, row 0 at the bottom"""
    sc = bpy.context.scene; sc.render.film_transparent = True; sc.render.resolution_x, sc.render.resolution_y = S.w, S.h; cam.data.sensor_fit = 'VERTICAL'; cam.data.ortho_scale = S.h / S.sc
    cam.location = ((S.w / 2 - gs) / S.sc, -3, (S.h / 2 - S.rb) / S.sc); cam.rotation_euler = (np.pi / 2, 0, 0); p = os.path.join(out, "_c.png"); sc.render.filepath = p; n = sc.eevee.taa_render_samples; sc.eevee.taa_render_samples = 10; bpy.ops.render.render(write_still=True); sc.eevee.taa_render_samples = n
    im = bpy.data.images.load(p, check_existing=False); a = np.array(im.pixels[:], np.float32).reshape(S.h, S.w, 4); bpy.data.images.remove(im); os.remove(p); return a[..., :3] * a[..., 3:] + (1 - a[..., 3:]), a[..., 3]
def shoot(piece, out, views, cam=None, S=None, size=1000):
    """views: list of (name, z0, z1, half width, sides); model units; sheet crop beside it at the same scale"""
    sc = bpy.context.scene; cam = cam or studio(); S = S or Sheet(piece); ms = [o for o in bpy.data.objects if o.type == 'MESH' and not o.hide_render]
    xs = [c[0] for o in ms for c in o.bound_box]; res = []
    g0 = bpy.context.scene.get("grip_x", 0.0); gs = bpy.context.scene.get("sheet_cx", S.w / 2)
    sc.render.film_transparent = True
    for name, z0, z1, hw, sides in views:
        H = size; Wd = int(round(H * 2 * hw / (z1 - z0))); tiles = []
        x_off = 0 if len([n for n in name if n == '@']) == 0 else float(name.split('@')[1]); nm = name.split('@')[0]
        # sheet crop
        yy = S.rb + (z0 + (np.arange(H) + 0.5) / H * (z1 - z0)) * S.sc; xx = gs + (x_off - hw + (np.arange(Wd) + 0.5) / Wd * 2 * hw) * S.sc
        tiles.append(S.px[np.clip(yy.astype(int), 0, S.h - 1)][:, np.clip(xx.astype(int), 0, S.w - 1)])
        for sd in sides:
            d = mathutils.Vector({"f": (0, -1, 0), "b": (0, 1, 0), "s": (1, 0, 0), "q": (0.66, -0.70, 0.27)}[sd]); w_ = Wd if sd != "s" or nm == "angle" else max(int(H * 0.21 / (z1 - z0)), 120) if z1 - z0 > .3 else Wd
            sc.render.resolution_x, sc.render.resolution_y = w_, H; cam.data.sensor_fit = 'VERTICAL'; cam.data.ortho_scale = z1 - z0
            cam.location = mathutils.Vector((g0 + (x_off if sd != 's' else 0), 0, (z0 + z1) / 2)) + d.normalized() * 3; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
            p = os.path.join(out, "_t.png"); sc.render.filepath = p; bpy.ops.render.render(write_still=True)
            im = bpy.data.images.load(p, check_existing=False); a = np.array(im.pixels[:], np.float32).reshape(H, w_, 4); bpy.data.images.remove(im)
            tiles.append(a[..., :3] * a[..., 3:] + (1 - a[..., 3:]))
        img = np.concatenate(tiles, 1); im = bpy.data.images.new(nm, img.shape[1], H); im.pixels[:] = np.dstack([img, np.ones(img.shape[:2])]).astype(np.float32).ravel()
        im.filepath_raw = os.path.join(out, nm + ".png"); im.file_format = 'PNG'; im.save(); bpy.data.images.remove(im)
    if os.path.exists(os.path.join(out, "_t.png")): os.remove(os.path.join(out, "_t.png"))
