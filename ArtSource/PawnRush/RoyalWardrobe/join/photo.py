"""Finished pictures of the whole section outside Unity, to hold beside the concept art: quicklook.py's scene (hall, course, the grey box where nothing covers it
yet) with look.py's real light and shadow. Minutes a picture.

    python photo.py VIEW[,VIEW...] [draft]                      <work>/game/look/p_<view>.jpg

The light is this file's own guess at the concept's: warm white candles under a cream vault, daylight nowhere. The game's light is judged in the game.
"""

import math
import sys
import time

import bpy
import course as R
import hall as H
import look as L
import numpy as np
import place as P
import quicklook as Q
from grey import Grey
from mathutils import Vector
from where import out

CANDLES = (1.0, 0.88, 0.74)  # hardly warm: under a candle's own orange the claret and the crimson turn to plain red
HOOK = 30.0  # the chandeliers' hooks (RoyalWardrobeBuilder.Hall.cs): x 0 all along, x +-11.55 as well in the chamber
CHANDELIERS = [(0.0, 13.34 + 9.314 * n) for n in range(17)] + [(x, z) for z in (134.42, 153.05, 171.68) for x in (-11.55, 11.55)]
SKY = (((0, -1, 0), 0.30), ((0.35, -0.35, -1), 0.34), ((-0.8, -0.3, -0.5), 0.18), ((0.8, -0.3, -0.5), 0.18), ((0, 1, -0.2), 0.16))


def light(room):
    """under each chandelier a wide soft light down into the room and a small one up to the vault, as RoyalWardrobeLighting.cs has them; in every closet the warm light
    of its own lamp; the picture lamps close by; and an even share from everywhere without a shadow, the game's ambient light"""
    for x, z in CHANDELIERS:
        share = 0.55 if z > 121 and z < 180 else 1.0  # three abreast
        room.lamp("AREA", (x, HOOK - 6.6, -z), 1250 * share, 3.0, CANDLES, (x, 0, -z))
        room.lamp("POINT", (x, HOOK - 5.6, -z), 160 * share, 0.8, CANDLES)
    for k, xs in enumerate(R.CLOSETS):
        for x in xs:
            room.lamp("POINT", (x, R.STOREY * k + 1.70, -(8 + 3 * k) - 0.25), 130, 0.2, (1.0, 0.78, 0.52))
    room.lamp("AREA", (-5, 17.5, -172), 2300, 5.0, (1.0, 0.93, 0.86), (0, 12, -146))  # low over the ironing board from its far end: it draws the robe's folds
    room.lamp("AREA", (0, 15.0, -0.8), 1500, 5.0, (1.0, 0.90, 0.78), (0, 3.0, -11.0))  # from over the doorway onto the terraces (not in RoyalWardrobeLighting.cs yet)
    for way, share in SKY:
        d = bpy.data.lights.new("l", "SUN")
        d.energy, d.color, d.angle, d.use_shadow, d.specular_factor = 0.15 * share * math.pi, (0.80, 0.86, 1.0), 0.5, False, 0.2
        aimed(room, d, (0, 0, 0), way)
    for at, to, long in room.lamps:
        d = bpy.data.lights.new("l", "AREA")
        d.energy, d.color, d.shape, d.size, d.size_y = 30 * long, (1.0, 0.76, 0.48), "RECTANGLE", long, 0.12
        aimed(room, d, (at[0], at[1] - 0.06, at[2]), to, "X")


def aimed(room, lamp, at, way, up="Y"):
    o = bpy.data.objects.new("l", lamp)
    o.location = (at[0], -at[2], at[1])
    o.rotation_euler = Vector((way[0], -way[2], way[1])).to_track_quat("-Z", up).to_euler()
    room.S.collection.objects.link(o)


def scene(eye, near=34.0):
    g, room, meshes, lacking = Grey(), L.Room(), {}, {}
    n = 0
    for name, book, turn, at in Q.rows(g):
        which = "near" if Q.close(book, name, at, eye, near) else "far"
        if (name, which) not in meshes:
            parts = Q.copy(book, name, which)
            meshes[name, which] = (room.mesh(parts), len(parts)) if parts else None
        have = meshes[name, which]
        if not have:
            lacking[name] = lacking.get(name, 0) + 1
            continue
        room.hang(have[0], turn, at)
        n += 1
        if which == "near" and name in H.LAMPS:
            room.lamps += [(turn @ np.array(p[:3]) + at, turn @ np.array([0, -1.0, -0.35]), p[3]) for p in H.LAMPS[name]]
    for k, s in Q.left(g).items():
        room.hang(room.mesh([(k, s)]))
    if "shade" in room.mats:  # green for go, as the game gives it the signal's colour
        b = room.mats["shade"].node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = b.inputs["Emission Color"].default_value = (0.03, 0.42, 0.10, 1)
        b.inputs["Emission Strength"].default_value = 0.6
    print("%d models placed" % n, "| no model:" if lacking else "", ", ".join("%s x%d" % kv for kv in sorted(lacking.items())), flush=True)
    return room


def main(args):
    draft = "draft" in args
    for v in args[0].split(","):
        t = time.time()
        eye, to, fov, *cut = Q.VIEWS[v]
        room = scene(np.array(eye, float))
        light(room)
        size, spp = ((800, 450), 14) if draft else ((1600, 900), 26)
        room.shoot(out("look/p_" + v + ".jpg"), eye, to, fov, size, spp, exposure=-0.45, view="Standard", look=None, near=cut[0] if cut else 0.05)
        print("p_%s: %.0f s" % (v, time.time() - t), flush=True)


if __name__ == "__main__":
    main(sys.argv[1:])
