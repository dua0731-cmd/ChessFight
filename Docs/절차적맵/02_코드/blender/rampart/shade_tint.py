"""The tint of shade and of light on near-neutral surfaces (stone, paving), to compare a picture with JY's sheets.

  blender -b --factory-startup --python shade_tint.py -- <label=path> [<label=path> ...] [--rows 0.4,1.0]

Per picture (reduced to 640 px wide), over the rows given as fractions of the height (default: the lower 60 %, which
leaves the sky out): pixels with a Lab chroma under 28 and a lightness of 30 to 96 are taken as stone-like. Their
darkest third is "shade", their lightest third "light". Printed for each: median colour as hex, lightness L, chroma C
and Lab hue angle h (0 red, 30-60 warm orange-brown, 90 yellow, 270 blue, 300-330 violet-mauve), and the share of the
shade pixels whose b is negative (bluish or violet).
Why: the main chat measured the outdoor sheet's shade as warm grey-brown at low chroma (hue 25 to 70), not blue-violet.
"""
import sys
import numpy as np
import bpy


def load(path, w=640):
    im = bpy.data.images.load(path)
    h = int(round(im.size[1] * w / im.size[0]))
    im.scale(w, h)
    a = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)[..., :3]
    bpy.data.images.remove(im)
    return a[::-1]                                  # top row first


def lab(rgb):
    lin = np.where(rgb <= 0.04045, rgb / 12.92, ((rgb + 0.055) / 1.055) ** 2.4)
    m = np.array([[0.4124564, 0.3575761, 0.1804375], [0.2126729, 0.7151522, 0.0721750], [0.0193339, 0.1191920, 0.9503041]])
    xyz = lin @ m.T / np.array([0.95047, 1.0, 1.08883])
    f = np.where(xyz > 0.008856, np.cbrt(xyz), 7.787 * xyz + 16.0 / 116.0)
    return np.stack([116.0 * f[..., 1] - 16.0, 500.0 * (f[..., 0] - f[..., 1]), 200.0 * (f[..., 1] - f[..., 2])], axis=-1)


def describe(rgb, labs):
    med = np.median(rgb, axis=0)
    L, a, b = np.median(labs, axis=0)
    hue = (np.degrees(np.arctan2(b, a)) + 360.0) % 360.0
    return '#%02x%02x%02x L%3.0f C%4.1f h%4.0f' % (*(int(round(v * 255)) for v in med), L, float(np.hypot(a, b)), hue)


def main():
    argv = sys.argv[sys.argv.index('--') + 1:]
    rows = (0.4, 1.0)
    if '--rows' in argv:
        i = argv.index('--rows')
        rows = tuple(float(v) for v in argv[i + 1].split(','))
        del argv[i:i + 2]
    print('TINT %-18s | %-26s | %-26s | bluish shade' % ('picture', 'shade (darkest third)', 'light (lightest third)'))
    for item in argv:
        label, path = item.split('=', 1)
        a = load(path)
        h = a.shape[0]
        a = a[int(h * rows[0]):int(h * rows[1])].reshape(-1, 3)
        la = lab(a)
        keep = (np.hypot(la[:, 1], la[:, 2]) < 28.0) & (la[:, 0] > 30.0) & (la[:, 0] < 96.0)
        a, la = a[keep], la[keep]
        lo, hi = np.percentile(la[:, 0], [33.3, 66.7])
        sh, li = la[:, 0] <= lo, la[:, 0] >= hi
        print('TINT %-18s | %s | %s | %3.0f %%' % (label, describe(a[sh], la[sh]), describe(a[li], la[li]),
                                                 100.0 * float((la[sh][:, 2] < 0).mean())))


main()
