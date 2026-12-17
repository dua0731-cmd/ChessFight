"""How much of the grey box's outline survives in the exact concept (a number for layout fidelity).

  blender -b --factory-startup --python edge_check.py -- <grey-box dir> <concept dir> <view> [<view> ...]

For each view: both pictures are reduced to 384 px wide; the grey box's strongest edges (top 6 % of its gradient) are
looked up in the concept's edge map (top 12 %, widened by 3 px). The score is the share of grey-box edge pixels that
have a concept edge nearby. The same grey box against the NEXT view's concept gives the chance level for comparison.
A check of outlines only: it does not see a wall drawn at the wrong height if its outline still falls on an edge.
"""
import os
import sys
import numpy as np
import bpy


def gray(path, w=384):
    im = bpy.data.images.load(path)
    h = int(round(im.size[1] * w / im.size[0]))
    im.scale(w, h)
    a = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)
    bpy.data.images.remove(im)
    return 0.2126 * a[..., 0] + 0.7152 * a[..., 1] + 0.0722 * a[..., 2]


def edges(g, top):
    gy, gx = np.gradient(g)
    m = np.hypot(gx, gy)
    return m > np.percentile(m, 100.0 - top)


def widen(e, r):
    out = e.copy()
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            if dx * dx + dy * dy <= r * r:
                out |= np.roll(np.roll(e, dy, axis=0), dx, axis=1)
    return out


def score(a, b):
    ea, eb = edges(gray(a), 6.0), widen(edges(gray(b), 12.0), 3)
    if ea.shape != eb.shape:
        h = min(ea.shape[0], eb.shape[0])
        ea, eb = ea[:h], eb[:h]
    return float(eb[ea].mean())


def main():
    argv = sys.argv[sys.argv.index('--') + 1:]
    base, concept, views = argv[0], argv[1], argv[2:]
    for i, v in enumerate(views):
        own = score(os.path.join(base, v + '.png'), os.path.join(concept, v + '.png'))
        other = views[(i + 1) % len(views)]
        chance = score(os.path.join(base, v + '.png'), os.path.join(concept, other + '.png'))
        print('EDGE %-16s kept %.0f%%   (against another view: %.0f%%)' % (v, own * 100, chance * 100))


main()
