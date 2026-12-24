"""Pictures of the whole hall outside Unity: the joined models where the grey box has theirs, the grey box itself for what has no model yet.

python look.py VIEW[,VIEW...] [draft] [far] [holes]        <work>/out/look/<view>.jpg

Every view says how much of it shows nothing at all (where the game shows its sky): the way out is open, anything more is a hole in the room. The places are
magenta in <view>_holes.png; holes: only that picture.
"""

import sys
import time

import atlas as A
import bpy
import course as W
import flats as F
import hall as H
import numpy as np
import place as P
import plain as L
import tiles
import tone as C
from grey import Grey
from show import Show
from where import out


VIEWS = {  # eye, what it looks at, how wide (degrees)
    "hall": ((-6.4, 11.4, -31.5), (-3.6, 8.7, -64), 64),  # where the concept's picture of the hall was drawn from
    "entry": ((0, 6.0, -1.5), (0, 9.5, -60), 62),
    "lane": ((-7.5, 11.2, -24), (-3.0, 9.0, -60), 62),
    "wall": ((9.0, 12.5, -30), (-15, 13.5, -52), 60),
    "front": ((9.0, 13.0, -41.3), (-15, 13.0, -41.3), 66),
    "land": ((0, 11.0, -84), (0, 10.0, -130), 62),
    "table": ((5, 12.0, -121), (-14, 12.0, -150), 66),
    "above": ((0, 27.5, -70), (0, 5.0, -110), 70),
    "back": ((3, 18.5, -178), (0, 12.0, -120), 66),
    "ceiling": ((0, 9.0, -30), (0, 27.0, -52), 70),
}
FINISH = dict(
    mahogany=(0.6, 0.12),
    velvet=(0.95, 0.03),
    satin=(0.6, 0.15),
    plaster=(0.9, 0.05),
    niche=(0.95, 0.03),
    marble=(0.35, 0.25),
    marble_cream=(0.4, 0.22),
    sky=(1.0, 0.0),
    dress=(0.6, 0.15),
)
NICHE = (0.62, 0.50, 0.43)  # the niches' ivory lies in the shade


def material(show, m):
    """a material by its name, with the pictures it has in the game"""
    if m in A.GROUPS or m == "far":
        base, normal, _ = A.book(m)
        return show.material(base, None if m == "far" else normal, key=m, spec=0.12)
    base, normal = tiles.load("plaster" if m == "niche" else m)
    rough, spec = FINISH[m]
    return show.material(base, normal, rough, spec, key=m, tint=NICHE if m == "niche" else (1, 1, 1), glow=0.9 if m == "sky" else 0.0)


def scene(which="near", keep=None, grey=True, near=None):
    """keep(model, at): which of the placed models to draw; near(at): which are drawn near when `which` is far"""
    g, show, meshes, lacking, n = Grey(), Show(), {}, {}, [0, 0]
    rows = [(name, H, P.turned(yaw, flip), at) for name, at, yaw, flip in P.hall(g)]
    rows += [(name, W, *P.world(o, turn, at)) for name, o, turn, at in P.course(g)]
    for name, book, turn, at in rows:
        if keep and not keep(name, at):
            continue
        w = "near" if near and near(at) else which
        if (name, w) not in meshes:
            parts = book.made(name, w) if name in book.MODELS else []
            meshes[name, w] = [(show.mesh(s, material(show, m)), len(s)) for m, s in parts]
        if not meshes[name, w]:
            lacking[name] = lacking.get(name, 0) + 1
            continue
        for me, count in meshes[name, w]:
            show.hang(me, turn, at)
            n[0] += count
        n[1] += 1
    print("models placed: %d, triangles %d" % (n[1], n[0]))
    if lacking:
        print("no model yet:", ", ".join("%s x%d" % kv for kv in sorted(lacking.items())))
    if grey:
        gone = P.hidden(g, lambda model: model not in lacking)
        have = {}  # the grey pieces without a model, by what they are drawn with
        for i, o in enumerate(g.objects):
            if o["mesh"] < 0 or not o["shown"] or i in gone or "perfume mist" in o["name"]:  # the mist shows only while it is sprayed
                continue
            c = L.of(o["name"])
            s, kind = g.soup(lambda q, o=o: q is o)
            for k in np.unique(kind):
                have.setdefault(c[1 if k == 1 else 0] if c else int(k), []).append(s.pick(kind == k))
        for k, v in have.items():
            if isinstance(k, str):
                colour, gloss = L.COLOURS[k]
                show.add(F.joined(v), show.material(tuple(C.linear(colour)), rough=1 - gloss, spec=0.25, key="plain " + k))
            else:
                show.add(F.joined(v), show.material(((0.50, 0.485, 0.455), (0.155, 0.145, 0.135), (0.10, 0.62, 0.16))[k], rough=0.9, spec=0.05))
    return show


def light(show, sky=1.05, fill=1.0):
    show.lights(sky=sky, sun=0.0, fill=fill, skyc=(1, 0.97, 0.94))
    for z in range(13, 184, 19):  # the chandeliers' light, soft
        lamp = bpy.data.objects.new("c", bpy.data.lights.new("c", "AREA"))
        lamp.data.energy, lamp.data.size, lamp.data.color = 3600, 14, (1, 0.93, 0.84)
        lamp.location = (0, z, 25.5)
        show.S.collection.objects.link(lamp)


if __name__ == "__main__":
    views, draft = sys.argv[1].split(","), "draft" in sys.argv
    t = time.time()
    e = np.mean([VIEWS[v][0] for v in views], 0)
    show = scene("far", near=(lambda at: abs(at[2] - e[2]) < 25) if "far" not in sys.argv else None)
    light(show)
    print("built in %.1f s" % (time.time() - t))
    for v in views:
        t = time.time()
        eye, to, fov = VIEWS[v]
        print(v, "shows nothing in %.2f thousandths" % show.holes(out("look/" + v + "_holes.png"), eye, to, fov))
        if "holes" in sys.argv:
            continue
        show.shoot(out("look/" + v + ".jpg"), eye, to, fov=fov, size=(960, 540) if draft else (1440, 810), spp=16 if draft else 28)
        print(v, "%.1f s" % (time.time() - t))
