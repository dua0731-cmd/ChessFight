"""pg_render: camera, lights, Cycles settings, post (bloom) and picture statistics."""
import bpy
import os
import math
import subprocess
import numpy as np
from mathutils import Vector
from pg_core import srgb

FF = r'C:\Program Files\Krita (x64)\bin\ffmpeg.exe'


def cycles(width, height, samples=128, view='Khronos PBR Neutral', exposure=0.0, look=None, bounces=6, clamp=6.0):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.render.resolution_x, sc.render.resolution_y = width, height
    sc.render.resolution_percentage = 100
    c = sc.cycles
    c.samples = samples
    c.use_adaptive_sampling = True
    c.adaptive_threshold = 0.02
    c.use_denoising = True
    try:
        c.denoiser = 'OPENIMAGEDENOISE'
        c.denoising_use_gpu = True
    except Exception:
        pass
    c.max_bounces = bounces + 2
    c.diffuse_bounces = bounces
    c.glossy_bounces = 4
    c.transmission_bounces = 4
    c.sample_clamp_indirect = clamp
    c.caustics_reflective = False
    c.caustics_refractive = False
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
                    c.device = 'GPU'
                    break
            except Exception:
                continue
    except Exception:
        pass
    vs = sc.view_settings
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
    sc.render.image_settings.file_format = 'PNG'
    sc.render.film_transparent = False


def camera(name, location, target, lens=24.0, col=None, sensor=36.0, shift_y=0.0):
    data = bpy.data.cameras.new(name)
    data.lens = lens
    data.sensor_width = sensor
    data.clip_start = 0.05
    data.clip_end = 2000
    data.shift_y = shift_y
    obj = bpy.data.objects.new(name, data)
    (col or bpy.context.scene.collection).objects.link(obj)
    obj.location = location
    d = Vector(target) - Vector(location)
    obj.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    bpy.context.scene.camera = obj
    return obj


def sun(name, elev_deg, azim_deg, strength, colour=(1.0, 0.93, 0.80), angle_deg=1.2, col=None):
    """A sun. azim_deg: the compass direction the light TRAVELS toward, measured from +x toward +y; elev_deg: how
    high the sun stands."""
    data = bpy.data.lights.new(name, 'SUN')
    data.energy = strength
    data.color = colour
    data.angle = math.radians(angle_deg)
    obj = bpy.data.objects.new(name, data)
    (col or bpy.context.scene.collection).objects.link(obj)
    e, a = math.radians(elev_deg), math.radians(azim_deg)
    travel = Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), -math.sin(e)))
    obj.rotation_euler = travel.to_track_quat('-Z', 'Y').to_euler()
    return obj


def area(name, loc, size, strength, colour=(1, 1, 1), aim=(0, 0, -1), col=None, glossy=False, camera_visible=False):
    data = bpy.data.lights.new(name, 'AREA')
    data.shape = 'RECTANGLE'
    data.size, data.size_y = size
    data.energy = strength
    data.color = colour
    obj = bpy.data.objects.new(name, data)
    (col or bpy.context.scene.collection).objects.link(obj)
    obj.location = loc
    obj.rotation_euler = Vector(aim).to_track_quat('-Z', 'Y').to_euler()
    obj.visible_glossy = glossy
    obj.visible_camera = camera_visible
    return obj


def point(name, loc, strength, colour=(1.0, 0.72, 0.42), radius=0.06, col=None, glossy=False):
    data = bpy.data.lights.new(name, 'POINT')
    data.energy = strength
    data.color = colour
    data.shadow_soft_size = radius
    obj = bpy.data.objects.new(name, data)
    (col or bpy.context.scene.collection).objects.link(obj)
    obj.location = loc
    obj.visible_glossy = glossy
    return obj


def clay_override(mat):
    bpy.context.view_layer.material_override = mat


def render(path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    return path


def post(src, dst, bloom=0.25, threshold=0.80, sigma=14.0, saturation=1.0, contrast=1.0, gamma=1.0, brightness=0.0):
    """Bloom and a light grade, as the game's own post would add them (after the render, on the finished picture)."""
    chain = "[0:v]format=gbrp,split[base][b];[b]curves=all='0/0 %.3f/0 1/1',gblur=sigma=%.2f[glow];[base][glow]blend=all_mode=screen:all_opacity=%.3f" % (
        threshold, sigma, bloom)
    expr = r'clip(255*((pow(val/255\,%.4f)-0.5)*%.4f+0.5+%.4f)\,0\,255)' % (1.0 / max(0.05, gamma), contrast, brightness)
    chain += ',lutrgb=r=%s:g=%s:b=%s,format=yuv444p,hue=s=%.3f,format=rgb24' % (expr, expr, expr, saturation)
    subprocess.run([FF, '-y', '-loglevel', 'error', '-i', src, '-filter_complex', chain, dst], check=False)
    return dst if os.path.exists(dst) else src


def stats(path, box=None):
    """Mean colour, luma percentiles and saturation of a picture (box = x0, y0, x1, y1 in fractions, y from the top)."""
    img = bpy.data.images.load(path)
    w, h = img.size
    px = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(px)
    bpy.data.images.remove(img)
    rgb = px.reshape(h, w, 4)[::-1, :, :3]
    if box is not None:
        x0, y0, x1, y1 = box
        rgb = rgb[int(y0 * h):max(int(y0 * h) + 1, int(y1 * h)), int(x0 * w):max(int(x0 * w) + 1, int(x1 * w))]
    rgb = rgb[::2, ::2]
    lum = (0.2126 * rgb[..., 0] + 0.7152 * rgb[..., 1] + 0.0722 * rgb[..., 2]) * 255
    mx, mn = rgb.max(axis=2), rgb.min(axis=2)
    sat = np.where(mx > 1e-4, (mx - mn) / np.maximum(mx, 1e-4), 0) * 100
    mean = rgb.reshape(-1, 3).mean(axis=0) * 255
    return {'hex': '#%02x%02x%02x' % tuple(int(round(float(v))) for v in mean), 'luma': float(lum.mean()),
            'p10': float(np.percentile(lum, 10)), 'p50': float(np.percentile(lum, 50)), 'p90': float(np.percentile(lum, 90)),
            'sat': float(sat.mean()), 'white': float((lum > 250).mean() * 100)}


def fmt(s):
    return '%s luma %.0f (p10 %.0f, p50 %.0f, p90 %.0f) sat %.0f white %.1f%%' % (
        s['hex'], s['luma'], s['p10'], s['p50'], s['p90'], s['sat'], s['white'])
