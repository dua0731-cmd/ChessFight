"""Does stone stand where a court's team pennants hang and sway?

    python pennant_room.py [c22_clocktower ...]      (no names: all ten courts; exit code 1 if any is touched)

The game hangs the pennants itself (MiniGameFixtures.Pennant, places and sizes: "pennant" in the courts' layouts), so the models
know nothing of them. A ray along z goes through every spot of the cloth, the tassel under its point and the rod: a face in front of
it hides it, a face behind it nearer than the cloth sways back (.12 m at the hem) is swept through. The iron arms of the early
courts hold the rod, so the rod's own touches are only told, not counted.
"""
import importlib
import sys

import numpy as np

COURTS = ["c11_garden", "c12_yard", "c13_flagyard", "c14_stables", "c15_rampart", "c21_stairhall", "c22_clocktower", "c24_banquet",
          "c25_kitchen", "c26_gallery"]
SWAY, HEM, TASSEL, KNOT = .12, .55, .47, .065       # MiniGameFixtures.Pennant, SwayingCloth.Configure(crawl): metres
BEFORE, BEHIND = 1.2, .6                            # how far before and behind the pennant is looked at


def triangles(kit):
    tris, names = [], []
    for name, part in kit.parts.items():
        if not part.p:
            continue
        p = np.concatenate([np.asarray(a).reshape(-1, 3) for a in part.p])
        k = np.concatenate([np.asarray(a).ravel() for a in part.k])
        first = np.concatenate([[0], np.cumsum(k)[:-1]])
        for corners in (3, 4):
            i = first[k == corners]
            for j in range(corners - 2):
                if len(i):
                    tris.append(np.stack([p[i], p[i + j + 1], p[i + j + 2]], 1))
                    names += [name] * len(i)
    return np.concatenate(tris), names


def spots(x0, x1, y0, y1, step):
    x, y = np.meshgrid(np.arange(x0, x1 + 1e-6, step), np.arange(y0, y1 + 1e-6, step))
    return x.ravel(), y.ravel()


def check(module):
    m = importlib.import_module(module)
    kit = m.build(0)
    pennant = m.layout(list(kit.parts))["pennant"]
    (px, py, pz), w, h = pennant["at"], pennant["width"], pennant["height"]
    tris, names = triangles(kit)
    tip = py - .06 - h
    touched = 0
    for side, team in ((1, "black"), (-1, "white")):
        x, y = spots(-w / 2, w / 2, 0., h, .04)
        cloth = y >= HEM * 2 * np.abs(x) / w
        zones = [("cloth", x[cloth], y[cloth] + tip, SWAY * np.clip(1 - y[cloth] / h, 0, 1) ** 2)]
        x, y = spots(-KNOT, KNOT, -TASSEL, 0., .02)
        zones.append(("tassel", x, y + tip, np.full(len(x), SWAY + KNOT)))
        x, y = spots(-w / 2 - .4, w / 2 + .4, -.1, .1, .02)
        zones.append(("rod", x, y + py, np.full(len(x), .1)))
        for zone, x, y, back in zones:
            x = x + side * px
            low, high = np.array([x.min(), y.min(), pz - BEFORE]), np.array([x.max(), y.max(), pz + BEHIND])
            room, stone = 9., ""
            for i in np.nonzero(((tris.max(1) > low) & (tris.min(1) < high)).all(1))[0]:
                a, b, c = tris[i]
                d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
                if abs(d) < 1e-9:
                    continue
                u = ((x - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (y - a[1])) / d
                v = ((b[0] - a[0]) * (y - a[1]) - (x - a[0]) * (b[1] - a[1])) / d
                hit = (u >= 0) & (v >= 0) & (u + v <= 1)
                z = a[2] + u[hit] * (b[2] - a[2]) + v[hit] * (c[2] - a[2])
                gap = (z - pz - back[hit])[z > pz - BEFORE]
                if len(gap) and gap.min() < room:
                    room, stone = float(gap.min()), names[i]
            bad = room < 0
            touched += bad and zone != "rod"
            print("%-15s %-5s %-6s %s" % (module, team, zone, "TOUCHED by %s, %.0f cm" % (stone, -room * 100) if bad else "free, %s" %
                                          ("%s %.0f cm behind it" % (stone, room * 100) if stone else "nothing near")))
    return touched


if __name__ == "__main__":
    sys.exit(1 if sum([check(c) for c in sys.argv[1:] or COURTS]) else 0)
