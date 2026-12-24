"""The rook: the game's own outline, face and battlement; its arms and boots grow out of the body (dy, 2026-12-24)."""
import numpy as np

import face
import pawn
from arms import Arm
from skin import CHEEK, EYE, GLINT, LEFT, RIGHT, Skin, by_height, corners

ROUNDER = .998       # the game's rook has twenty-four sides, this one thirty-two

# height, radius: hem and steps; the tower, which the arms grow out of; what carries the battlement
SKIRT = [(.1200, .2990), (.1225, .3149), (.1264, .3254), (.1329, .3368), (.1395, .3425), (.1916, .3309), (.2436, .3192), (.2787, .2849),
         (.3054, .2809), (.3321, .2768)]
TOWER = (.3588, .2548), (.8527, .2289)
FOOT_OF_TOWER = [.3588, .4050]
ARM_RINGS = [.4520, .4744, .4968, .5192, .5416, .5640]
FACE_RINGS = [.6120, .6600, .7080, .7560, .8040, .8527]
UNDER_BATTLEMENT = [(.8815, .2281), (.9189, .2849)]

# The battlement: a line from its outer wall over the top to the inner floor, (height, radius), for the middle of a merlon, for the
# merlon's edge and for the gap beside it; and where in a sixth of the round (degrees from a merlon's middle) each of them stands.
MERLON = [(1.0227, .2908), (1.1085, .2950), (1.1246, .2750), (1.1320, .2060), (1.1270, .1930), (1.1206, .1890), (1.0124, .1880)]
EDGE = [(1.0227, .2908), (1.1060, .2935), (1.1135, .2815), (1.1201, .2010), (1.1160, .1930), (1.1110, .1890), (1.0124, .1880)]
GAP = [(1.0227, .2908), (1.0275, .2880), (1.0346, .2790), (1.0400, .2050), (1.0400, .1980), (1.0330, .1890), (1.0124, .1880)]
SIXTH = [(-16.4, EDGE), (-13.6, MERLON), (-4.6, MERLON), (4.6, MERLON), (13.6, MERLON), (16.4, EDGE),
         (17.0, GAP), (25.7, GAP), (34.3, GAP), (43.0, GAP)]

# the bones by height. The shared file, and the Pawn Rush one
SHARED = [
    (.244, dict(Hips=1)), (.279, dict(Spine=.52, Hips=.48)), (.332, dict(Spine1=.90, Spine=.10)),
    (.359, dict(Spine1=.55, Spine2=.45)), (.853, dict(Head=1))]
PAWN_RUSH = [
    (.138, dict(Hips=1)), (.141, dict(Hips=.97, Spine=.03)), (.244, dict(Hips=.82, Spine=.13, Spine1=.05)),
    (.279, dict(Hips=.49, Spine=.25, Spine1=.24, Spine2=.02)), (.332, dict(Spine1=.53, Hips=.18, Spine=.18, Spine2=.11)),
    (.359, dict(Spine1=.42, Head=.36, Spine2=.17, Spine=.05)), (.853, dict(Head=1))]

SHOULDER = np.array([.2330, .0140, .5080])           # what the arm turns about, inside the body
WRIST = np.array([.2860, .0135, .5080])
FOOT = np.array([.1480, 0, .0708])
DOOR = range(-1, 3), len(ARM_RINGS) - 1
ROUND_ARM = corners(*DOOR)


def radius(z):
    return float(np.interp(z, *zip(*TOWER))) * ROUNDER


def under(r):
    return float(np.interp(r, [0, .1465, .2400, SKIRT[0][1]], [.1200, .1236, .1236, .1200]))


ARM = Arm(lambda z: [radius(z)] * 3, SHOULDER, (.0590, .0555, .0555), .0495, [(.2690, .0499, 0), (.2780, .0506, .4), (.2854, .0512, 1)], .2862, (.3795, .0135, .5080))


def build(pawn_rush=False):
    table = PAWN_RUSH if pawn_rush else SHARED
    weights = lambda z: by_height(table, z)
    skin = Skin()
    rows = [(under(r), r) for r in (.046, *pawn.LEG_RINGS, .2550)] + [(z, r * ROUNDER) for z, r in SKIRT] + [(z, radius(z)) for z in FOOT_OF_TOWER]
    arms = len(rows)
    rows += [(z, radius(z)) for z in ARM_RINGS + FACE_RINGS] + [(z, r * ROUNDER) for z, r in UNDER_BATTLEMENT]
    rims = skin.body([(z, r, r) for z, r in rows], weights, {1: (range(-1, 4), 4), arms: DOOR}, under(0))
    for side in (LEFT, RIGHT):
        ARM.grow(skin, rims[arms, side], side, weights, lambda f: ROUND_ARM)
    skin.boots(rims, 1, under, pawn.BOOT)
    front = [f for f in skin.faces if all(FOOT_OF_TOWER[0] - .001 < skin.points[i][2] < FACE_RINGS[-1] + .001 for i in f)]
    _battlement(skin, rims["top"], weights)
    head = face.Head(skin.points, front)
    for stripe, name in ((CHEEK, "cheek"), (EYE, "eye"), (GLINT, "glint")):
        face.lay(skin, head, stripe, name, *face.outline("rook", name), weights)
    return skin.finish()


def _battlement(skin, ring, weights):
    columns = [(np.radians(30 + 60 * k + turn), line) for k in range(6) for turn, line in SIXTH]
    rings = [[(r * np.cos(a), r * np.sin(a), z) for a, (z, r) in ((a, line[row]) for a, line in columns)] for row in range(len(MERLON))]
    first = [skin.point(p, weights(p[2]), "battlement") for p in rings[0]]
    skin.join(ring, first)
    skin.close(skin.rise(first, rings[1:], weights, "battlement"), (0, 0, MERLON[-1][0]), weights, "battlement")
