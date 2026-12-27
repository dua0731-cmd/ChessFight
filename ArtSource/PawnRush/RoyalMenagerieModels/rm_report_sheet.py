"""Stack every zone's sheet | model compare pictures into one tall picture per zone, for the report (R1121 step 6,
12-21): stills/report/z<N>_all.png. No Blender scene: images only.

    blender -b --factory-startup --python rm_report_sheet.py -- 2 3 4 5 6
"""
import glob, os, sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
WIDTH = 1600


def load(path):
    im = bpy.data.images.load(path)
    w, h = im.size
    a = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1]   # top row first
    bpy.data.images.remove(im)
    return a


def fit(a, width):
    h, w = a.shape[:2]
    nh = max(1, int(round(h * width / w)))
    ys = (np.arange(nh) * h / nh).astype(int)
    xs = (np.arange(width) * w / width).astype(int)
    return a[ys][:, xs]


def save(a, path):
    h, w = a.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    im.pixels[:] = a[::-1].ravel()
    im.filepath_raw = path
    im.file_format = "PNG"
    im.save()
    bpy.data.images.remove(im)


def main(zones):
    out = os.path.join(HERE, "stills", "report")
    os.makedirs(out, exist_ok=True)
    for z in zones:
        files = sorted(glob.glob(os.path.join(HERE, "stills", "z%s" % z, "*_compare.png")))
        if not files:
            continue
        rows = []
        for f in files:
            rows.append(fit(load(f), WIDTH))
            rows.append(np.ones((14, WIDTH, 4), dtype=np.float32))
        save(np.concatenate(rows[:-1], 0), os.path.join(out, "z%s_all.png" % z))
        print("RM_REPORT", z, len(files), [os.path.basename(f) for f in files])


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["2", "3", "4", "5", "6"])
