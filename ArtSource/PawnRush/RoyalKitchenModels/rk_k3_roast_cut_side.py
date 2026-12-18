"""Royal kitchen K3 (R1097 12-17): the roast's pale side painted as cooked meat.

The user (a turned roast seen from above, pale side up): "흰색 부분 칠해주고". The game's roast albedo
(Assets/Art/RoyalKitchen/Textures/RK_Roast_Albedo.png, alpha = smoothness) had a band of cream fat in wavy layers on the
belly (rk_k3_roast.make_texture, sheet A07). This repaints only that cream (told by its blue: the crust and the meat
edge are mostly under .3, the cream and its blurred rim over .46) as the cut face of a roast - rosy brown with the same wavy grain - and leaves the
crust, the meat edge and the alpha as they were. A turned roast still reads apart from the crust (redder, matt), so the
wrong pick's trace stays.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python rk_k3_roast_cut_side.py
"""
import os

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
PNG = os.path.normpath(os.path.join(HERE, "..", "..", "..", "Assets", "Art", "RoyalKitchen", "Textures", "RK_Roast_Albedo.png"))
DARK, LIGHT = np.array([.56, .29, .20]), np.array([.76, .46, .35])   # #8F4A33 .. #C27559


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def run():
    im = bpy.data.images.load(PNG)
    im.colorspace_settings.name = "Non-Color"      # read and write the stored values as they are
    w, h = im.size
    px = np.array(im.pixels[:], np.float32).reshape(h, w, 4)
    rgb = px[..., :3]
    cream = smooth(.3, .46, rgb[..., 2])[..., None]
    lum = rgb.mean(axis=-1)
    t = np.clip((lum - .68) / .24, 0, 1)[..., None]
    cut = DARK + (LIGHT - DARK) * t
    px[..., :3] = rgb * (1 - cream) + cut * cream
    px[..., 3] = px[..., 3] * (1 - cream[..., 0]) + .32 * cream[..., 0]   # the cut face a little matt
    im.pixels.foreach_set(px.ravel())
    im.filepath_raw = PNG
    im.file_format = "PNG"
    im.save()
    print("[roast cut side] %d x %d, %d cream pixels repainted -> %s" % (w, h, int((cream[..., 0] > .5).sum()), PNG), flush=True)


if __name__ == "__main__":
    run()
