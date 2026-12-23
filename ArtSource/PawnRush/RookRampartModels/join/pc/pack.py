"""Run by Blender after export.py on the PC (rampart_make.ps1): packs what it wrote under RR_REPO into one zip for rampart_pass.ps1.

... --python export.py --python pack.py -- pieces.npz models <the zip to write> [banner=<Codex's picture of the king's banner>]
    [lawn=<the lawn's picture as it is> <r> <g> <b>]

r g b: how many times lighter the grass of that picture becomes in each colour (linear); its earth stays.
"""

import os
import sys
import zipfile

import bpy
import numpy as np

LAWN = "Assets/Art/RookRampart/Textures/RR_Lawn_Albedo.png"
BANNER = "Assets/Art/RookRampart/Textures/RR_Banner_Albedo.png"


def grass(path, to, times):
    im = bpy.data.images.load(path)
    a = np.empty(im.size[0] * im.size[1] * 4, np.float32)
    im.pixels.foreach_get(a)  # a picture of bytes: as it is stored, sRGB
    a = a.reshape(-1, 4)
    for i in range(0, len(a), 1 << 20):
        c = a[i : i + (1 << 20), :3]
        c = np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
        green = np.clip((c[:, 1] / np.maximum(c[:, 0], 1e-4) - 0.85) / 0.35, 0, 1)  # the grass has 1.4, the earth 0.65
        c = np.clip(c * (1 + (np.array(times, np.float32) - 1) * green[:, None]), 0, 1)
        a[i : i + (1 << 20), :3] = np.where(c <= 0.0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - 0.055)
    im.pixels.foreach_set(a.ravel())
    os.makedirs(os.path.dirname(to), exist_ok=True)
    im.filepath_raw, im.file_format = to, "PNG"
    im.save()


def banner(path, to):
    im = bpy.data.images.load(path)
    print("the banner's picture:", *im.size, flush=True)
    im.scale(1024, 2048)  # powers of two, for its smaller copies
    os.makedirs(os.path.dirname(to), exist_ok=True)
    im.filepath_raw, im.file_format = to, "PNG"
    im.save()


def pack(root, to):
    n = 0
    with zipfile.ZipFile(to, "w", zipfile.ZIP_DEFLATED, compresslevel=4) as z:
        for d, _, files in os.walk(os.path.join(root, "Assets")):
            for f in sorted(files):
                p = os.path.join(d, f)
                z.write(p, os.path.relpath(p, root).replace(os.sep, "/"))
                n += 1
    print("packed", n, "files,", round(os.path.getsize(to) / 1e6, 1), "MB", flush=True)


if __name__ == "__main__":
    repo = os.environ["RR_REPO"]
    to, *more = sys.argv[sys.argv.index("--") + 1 :][2:]
    for i, word in enumerate(more):
        if word.startswith("banner="):
            banner(word[7:], os.path.join(repo, BANNER))
        elif word.startswith("lawn="):
            grass(word[5:], os.path.join(repo, LAWN), [float(v) for v in more[i + 1 : i + 4]])
    pack(repo, to)
