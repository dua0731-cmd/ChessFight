"""Where would a player see through the reception? The game draws a face from its front only, Blender from behind as well: a slit
between two shapes, or an inner side nobody made, is there in the game and in no preview.

    python holes.py --still still.bin --look <folder>                                    the shapes still.sh took
    python holes.py --still still.bin --look <folder> --baked Hall3_Regalia.cfhall       what the bake lost of them (bake.py's shed)

Rays over the whole view from some 1,500 places of the camera along the way. The first check counts those that meet the back of a face,
or nothing, where the hall as it came shows a front; the second those that meet a face of the shapes and pass through the baked file.
Prints them by part, the places with the most first. Not every line is a hole: a leaf's back with stone behind it is counted too.
Look at what is near and large.

--look as for bake.py. About half a minute on four cores.
"""
import argparse
import collections
import math
import multiprocessing
import os
import sys

import bpy  # noqa: F401 (brings mathutils)
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bake  # noqa: E402
import cfhall  # noqa: E402

# The floors of the way (StairHallRegalia's decks): from and to on the spiral (degrees), their heights there, how far a pawn may stand
# in and out from its middle.
DECKS = [('curving stair', 297, 372, 8, 10, 1.4), ('north landing', 440, 482, 11.5, 11.5, 1.5), ('dive 1', 500, 522, 14, 14, .9),
         ('dive 2', 533, 548, 14, 14, .9), ('dive 3', 560, 575, 14, 14, .9), ('windy way', 575, 640, 14, 14.8, .9), ('last stair', 640, 717, 14.8, 16, 1.)]
HUB, LANDING, DAIS = np.array([0, 0, 92.]), 8, 16
EYE = 2.35                                               # the camera over the floor the pawn stands on
SKEW = .02                                               # a face seen on edge is neither front nor back
GROWN = ('M3_Leaf', 'M3_Hedge', 'M3_Rose', 'M3_Blush')   # leaves and petals, open sheets that show their backs


def on_spiral(phi):
    """The way's middle, metres from the hub."""
    return 28.75 - 18.75 * (phi - 297) / 420


def views():
    """(name, eye, way) for every place and direction."""
    for name, a, b, low, high, aside in DECKS:
        for phi in np.arange(a + 1, b, 4.):
            w = math.radians(phi)
            out, on = np.array([math.cos(w), 0, math.sin(w)]), np.array([-math.sin(w), 0, math.cos(w)])
            floor, middle = low + (high - low) * (phi - a) / (b - a), on_spiral(phi)
            for r in (middle - aside, middle + aside):
                for to, way in (('on', on), ('back', -on), ('in', -out), ('out', out), ('on and in', on - out), ('on and out', on + out)):
                    yield '%s %.0f, %s' % (name, phi, to), HUB + out * r + [0, floor + EYE, 0], way - [0, .3 if to in ('on', 'back') else .5, 0]
    around = [np.array([math.cos(k * math.pi / 4), 0, math.sin(k * math.pi / 4)]) for k in range(8)]
    for x in np.arange(-13, 12.1, 3.1):
        for z in (52.5, 55.5, 59.5, 62.5, 65):
            if x > 8 and z < 56:
                continue                                 # in the flower bed
            for k, way in enumerate(around):
                yield 'landing %.0f, %.0f' % (x, z), np.array([x, LANDING + EYE, z]), way - [0, .3 + k % 2 * .3, 0]
    for turn in range(0, 360, 30):
        w = math.radians(turn)
        for r in (3, 6.8):
            for way in around[::2]:
                yield 'dais %d' % turn, HUB + [r * math.cos(w), DAIS + EYE, r * math.sin(w)], way - [0, .45, 0]
    for x in (-1.5, 1.5):
        for z in range(101, 126, 3):
            for way in around:
                yield 'glass bridge %d' % z, np.array([x, DAIS + EYE, z]), way - [0, .5, 0]


class Faces:
    """Triangles to shoot at, each with the name of what it belongs to."""

    def __init__(self, pieces):
        points, index, self.names, count = [], [], [], 0
        for name, P, I in pieces:
            points.append(np.asarray(P, float))
            index.append(np.asarray(I) + count)
            self.names += [name] * len(I)
            count += len(P)
        P, I = np.concatenate(points), np.concatenate(index)
        self.tree = BVHTree.FromPolygons([tuple(p) for p in P.tolist()], [tuple(i) for i in I.tolist()], all_triangles=True)
        n = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]])
        self.normals = n / (np.linalg.norm(n, axis=1, keepdims=True) + 1e-20)
        # a face that is there twice, once each way round (a leaf with a back), is seen from either side
        corners = np.sort((np.round(P[I] * 2000).astype(np.int64) * [73856093, 19349663, 83492791]).sum(2), 1)
        _, which, times = np.unique(corners, axis=0, return_inverse=True, return_counts=True)
        self.both = times[which.ravel()] > 1

    def meet(self, eye, way, far=120.):
        """Place, face, distance; face None for nothing."""
        at, _, face, distance = self.tree.ray_cast(eye, way, far)
        return at, face, distance

    def back(self, way, face):
        return not self.both[face] and float(np.dot(self.normals[face], way)) > SKEW


def game_draws():
    """What no file holds, the game drawing it: the glass stones and the floating stones' columns, roughly, seen from either side."""
    def prism(foot, corners, high):
        n = len(corners)
        P = np.array([foot + [x, y, z] for y in (0, high) for x, z in corners])
        I = np.array([t for k in range(n) for t in ((k, (k + 1) % n, n + k), ((k + 1) % n, n + (k + 1) % n, n + k))]
                     + [(0, k, k + 1) for k in range(1, n - 1)] + [(n, n + k, n + k + 1) for k in range(1, n - 1)])
        return P, np.concatenate([I, I[:, ::-1]])

    for row in range(7):
        for x in (-1.5, 1.5):
            yield 'a glass stone', *prism(np.array([x, 15.7, 101.95 + row * 2.85]), [(-.9, -.9), (.9, -.9), (.9, .9), (-.9, .9)], .3)
    around = [(.36 * math.cos(k * math.pi / 8), .36 * math.sin(k * math.pi / 8)) for k in range(16)]
    for k in range(8):
        w = math.radians(376.25 + 8.5 * k)
        yield 'a floating stone', *prism(HUB + [on_spiral(376.25 + 8.5 * k) * math.cos(w), -4, on_spiral(376.25 + 8.5 * k) * math.sin(w)], around, 13)


def hall(look):
    """The hall's faces as it came, and without those the reception stands in for."""
    whole, left = [], []
    for c in cfhall.read(os.path.join(look, 'Hall3.cfhall')):
        P, I, stays = c['P'], c['index'], np.ones(len(c['index']), bool)
        for k, name in enumerate(c['materials']):
            mine = c['material'] == k
            stays[mine] &= ~cfhall.stood_in(name, P[I[mine]])
        whole.append(('the hall', P, I))
        left.append(('the hall', P, I[stays]))
    return whole, left


def look_round(view):
    """What is wrong in one view: [(part, place, distance)]."""
    name, eye, way = view
    way = way / np.linalg.norm(way)
    right = np.cross([0, 1, 0], way)
    right /= np.linalg.norm(right)
    up, wide, high = np.cross(way, right), task.width, task.width * 9 // 16
    spread = math.tan(math.radians(31))
    shift = np.random.default_rng(abs(hash((round(eye[0], 3), round(eye[2], 3), round(way[0], 3)))) % 2 ** 32).random((wide * high, 2))
    y, x = np.mgrid[0:high, 0:wide]
    ways = way + ((x.ravel() + shift[:, 0]) / wide * 2 - 1)[:, None] * spread * 16 / 9 * right + (1 - (y.ravel() + shift[:, 1]) / high * 2)[:, None] * spread * up
    ways /= np.linalg.norm(ways, axis=1, keepdims=True)
    eye, found = Vector(eye.tolist()), []
    for d in ways:
        ray = Vector(d.tolist())
        at, face, distance = shapes.meet(eye, ray)
        if baked is not None:
            if face is not None and not shapes.back(d, face) and baked.meet(eye, ray, distance + .02)[1] is None:
                found.append((shapes.names[face], tuple(at), distance))
            continue
        if face is not None and not shapes.back(d, face):
            continue
        before, own, off = came.meet(eye, ray)
        if own is None or came.back(d, own):
            continue                                     # as it came
        found.append(('nothing', tuple(before), off) if face is None else (shapes.names[face], tuple(at), distance))
    return name, found


def report(results, rays):
    parts = collections.defaultdict(list)
    for view, found in results:
        for part, at, distance in found:
            parts[part].append((distance, at, view))
    print('%d rays, %d of them %s' % (rays, sum(map(len, parts.values())), 'through what the bake lost' if baked is not None else 'see a back or nothing'))
    for part, hits in sorted(parts.items(), key=lambda p: -len(p[1])):
        places = []
        for distance, at, view in sorted(hits):
            for p in places:
                if math.dist(p[1], at) < .6:
                    p[3] += 1
                    break
            else:
                places.append([distance, at, view, 1])
        print('%s: %d rays in %d places, the nearest %.1f m off' % (part, len(hits), len(places), min(hits)[0]))
        for distance, at, view, n in sorted(places, key=lambda p: -p[3])[:5]:
            print('  %4d rays, %4.1f m off, at (%.2f, %.2f, %.2f) from the %s' % (n, distance, *at, view))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('--still', required=True)
    parser.add_argument('--look', required=True)
    parser.add_argument('--baked')
    parser.add_argument('--width', type=int, default=80, help='rays across a view')
    task = parser.parse_args()
    whole, left = hall(task.look)
    left += game_draws()
    taken = [(p['name'], p['P'], p['I']) for p in bake.read_still(task.still) if p['group'] != bake.FAR and p['material'] not in GROWN]
    shapes, came, baked = Faces(taken + left), Faces(whole), None
    if task.baked:
        baked = Faces([(c['name'], c['P'], c['index']) for c in cfhall.read(task.baked) if not c['name'].startswith(bake.FAR)] + left)
    all_views = list(views())
    with multiprocessing.get_context('fork').Pool() as pool:
        report(pool.map(look_round, all_views, chunksize=8), len(all_views) * task.width * (task.width * 9 // 16))
