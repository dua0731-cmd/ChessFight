"""A picture of the hall from the lobby's camera, one layer a light group (R1136). Headless:

    blender -b HALL.blend --python hall_look.py -- TEXTURES OUT.npz [width height samples view]

OUT.npz: one float16 image a group, neutral light. Add them up with hall_mix.py.
"""
import math
import os
import sys
import time

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hall_light as H                                              # noqa: E402

T0 = time.time()
a = sys.argv[sys.argv.index("--") + 1:]
TEXTURES, OUT = a[0], a[1]
W, HGT, SPP = (int(v) for v in (a[2:5] + ["960", "540", "96"][len(a[2:5]):]))
VIEW = a[5] if len(a) > 5 else "base"
# (eye, look direction yaw degrees from +Y towards +X, pitch up, vertical field of view)
VIEWS = {"base": ((-.28, -12.5, 1.72), 0, 2.5, 36), "gate": ((0, -15, 2.6), 180, 1.0, 36), "left": ((-.28, -12.5, 1.72), -38, 6, 40),
         "stair": ((-.28, -12.5, 1.72), -11, 0, 16), "right": ((.5, -13, 2.4), 95, 6, 50)}

sc = bpy.context.scene
H.dress(TEXTURES, True)
extra = bpy.data.collections.new("Extra")
sc.collection.children.link(extra)
H.board(extra)
H.armillary(extra, os.path.join(H.REPO, "Assets", "Resources", "Lobby", "KingdomHall", "Armillary.fbx"))
vl = bpy.context.view_layer
H.lights(vl)
eye, yaw, pitch, fov = VIEWS[VIEW]
cam = bpy.data.cameras.new("Lobby")
cam.sensor_fit = "VERTICAL"
cam.angle_y = math.radians(fov)
cam.clip_end = 200
co = bpy.data.objects.new("Lobby", cam)
y, p = math.radians(yaw), math.radians(pitch)
d = Vector((math.sin(y) * math.cos(p), math.cos(y) * math.cos(p), math.sin(p)))
co.matrix_world = Matrix.Translation(eye) @ d.to_track_quat("-Z", "Y").to_matrix().to_4x4()
sc.collection.objects.link(co)
sc.camera = co
w = bpy.data.worlds.new("Black")
w.use_nodes = True
w.node_tree.nodes["Background"].inputs[1].default_value = 0
sc.world = w
sc.render.engine = "CYCLES"
c = sc.cycles
c.device, c.samples, c.use_adaptive_sampling = "CPU", SPP, False
c.max_bounces, c.diffuse_bounces, c.glossy_bounces, c.transmission_bounces = 5, 4, 3, 0
c.sample_clamp_indirect, c.blur_glossy, c.caustics_reflective = 3.0, .5, False
c.use_denoising = False
sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = W, HGT, 100
sc.render.use_persistent_data = False
sc.render.film_transparent = False
exr = OUT[:-4] + ".exr"
im = sc.render.image_settings
im.media_type = "MULTI_LAYER_IMAGE" if hasattr(im, "media_type") else None
im.file_format = "OPEN_EXR_MULTILAYER"
im.color_depth, im.exr_codec = "16", "ZIP"
sc.render.filepath = exr
print("READY %.1f s" % (time.time() - T0), flush=True)
bpy.ops.render.render(write_still=True)
print("RENDER %.1f s" % (time.time() - T0), flush=True)
import OpenImageIO as oiio                                          # noqa: E402
f = oiio.ImageInput.open(exr)
out, sub = {}, 0
while f.seek_subimage(sub, 0):
    names = list(f.spec().channelnames)
    want = [(g, [next((i for i, n in enumerate(names) if n.endswith("Combined_%s.%s" % (g, k))), None) for k in "RGB"]) for g in H.GROUPS]
    want = [(g, ch) for g, ch in want if None not in ch]
    if want:
        px = f.read_image(sub, 0, 0, len(names), oiio.FLOAT)
        for g, ch in want:
            out[g] = px[:, :, ch].astype(np.float16)
    sub += 1
f.close()
if not out:
    print("no light group in the picture; channels:", names)
np.savez(OUT, **out)
os.remove(exr)
print("LAYERS", {g: [round(float(v), 3) for v in out[g].astype(np.float32).mean((0, 1))] for g in out})
