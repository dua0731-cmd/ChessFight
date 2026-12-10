"""Numbers that describe a picture's look, to compare my drafts with JY's concept art.

  blender -b --factory-startup --python style_stats.py -- <label=path> [<label=path> ...]

Per picture (reduced to 640 px wide): luma mean and p10 / p50 / p90 (0-255, display values), mean saturation (0-100),
contrast (p90 - p10), detail (mean gradient of luma, x1000), and the share of strongly coloured pixels (saturation over
35 %) that are red, gold/orange, green, blue or violet, plus the share of all pixels that are strongly coloured.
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
    return a                                # byte images come back as stored (display values), no conversion


def stats(path):
    a = load(path)
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    luma = 0.2126 * r + 0.7152 * g + 0.0722 * b
    mx, mn = a.max(axis=2), a.min(axis=2)
    sat = np.where(mx > 1e-4, (mx - mn) / np.maximum(mx, 1e-4), 0.0)
    d = np.maximum(mx - mn, 1e-6)
    hue = np.where(mx == r, ((g - b) / d) % 6.0, np.where(mx == g, (b - r) / d + 2.0, (r - g) / d + 4.0)) * 60.0
    strong = sat > 0.35
    n = max(int(strong.sum()), 1)

    def share(lo, hi):
        if lo > hi:
            m = strong & ((hue >= lo) | (hue < hi))
        else:
            m = strong & (hue >= lo) & (hue < hi)
        return 100.0 * m.sum() / n
    gy, gx = np.gradient(luma)
    p10, p50, p90 = np.percentile(luma, [10, 50, 90]) * 255
    return dict(mean=luma.mean() * 255, p10=p10, p50=p50, p90=p90, contrast=p90 - p10, sat=sat.mean() * 100,
                detail=float(np.hypot(gx, gy).mean() * 1000), strong=100.0 * strong.mean(),
                red=share(340, 20), gold=share(20, 65), green=share(65, 170), blue=share(170, 260), violet=share(260, 340))


def main():
    argv = sys.argv[sys.argv.index('--') + 1:]
    print('STAT %-22s %5s %4s %4s %4s %5s %4s %6s %6s | %4s %4s %5s %4s %6s' % (
        'picture', 'luma', 'p10', 'p50', 'p90', 'contr', 'sat', 'detail', 'strong', 'red', 'gold', 'green', 'blue', 'violet'))
    for item in argv:
        label, path = item.split('=', 1)
        s = stats(path)
        print('STAT %-22s %5.0f %4.0f %4.0f %4.0f %5.0f %4.0f %6.1f %6.0f | %4.0f %4.0f %5.0f %4.0f %6.0f' % (
            label, s['mean'], s['p10'], s['p50'], s['p90'], s['contrast'], s['sat'], s['detail'], s['strong'],
            s['red'], s['gold'], s['green'], s['blue'], s['violet']))


main()
