"""The king: the game's own outline, head and crown; its arms and boots grow out of the body (dy, 2026-12-24)."""
import numpy as np

import face
import pawn
from arms import Arm
from skin import BODY, EYE, GLINT, LEFT, RIGHT, Skin, by_height, curve, dome

ROUNDER = .9926      # as the pawn's: thirty-two sides where the old outline of sixteen ran on average

# height, radius: hem and skirt; the trunk, which the arms grow out of; collar and neck
SKIRT = [(.1200, .3264), (.1328, .3411), (.1760, .3411), (.2192, .3411), (.2545, .3090), (.2897, .2769), (.3249, .2448),
         (.3297, .2399), (.3585, .2399), (.3873, .2399)]
TRUNK = curve([(.3937, .2350), (.4466, .1910), (.5106, .1681), (.5874, .1469), (.6835, .1338), (.7859, .1518)], 6)
COLLAR = [(.7859, .1518), (.8051, .2008), (.8195, .2187), (.8596, .2187), (.8692, .2073), (.8724, .1518), (.9514, .1518)]
BELLY = [.3937, .4200, .4466, .4786, .5106, .5490, .5874, .6300]
ARM_RINGS = [.6725, .7000, .7280, .7550, .7800]

HEAD = dome(1.1124, .2236, .2192, (-44, -33, -22, -11, 0, 13.5))
BAND = [(1.1637, .2416), (1.1701, .2497), (1.2437, .2497), (1.2501, .2448), (1.2501, .1718)]
CAP = dome(1.3638, .2073, .2033, (-22, -10, 2, 14, 26, 38, 50, 61, 71.2)) + [(1.5623, .0669)]
TOP = 1.5623

# one of the crown's four arches from the side, outside and inside the cap, and how wide it is
ARCH = [(.2417, 1.2405), (.2529, 1.2758), (.2673, 1.3110), (.2785, 1.3462), (.2817, 1.3782), (.2769, 1.4134), (.2657, 1.4422),
        (.2497, 1.4711), (.2273, 1.4967), (.1953, 1.5223), (.1601, 1.5399), (.1281, 1.5495), (.0576, 1.5543)]
WITHIN = [(.1489, 1.2405), (.1704, 1.2758), (.1835, 1.3110), (.1897, 1.3462), (.1900, 1.3782), (.1843, 1.4134), (.1748, 1.4422),
          (.1599, 1.4711), (.1411, 1.4967), (.1145, 1.5223), (.0888, 1.5399), (.0700, 1.5495), (.0416, 1.5383)]
ARCH_WIDE = .048
# the cross on top: half its thickness, and its corners; five blocks: the middle and the four arms
CROSS_THICK = .0224
CROSS = [(-.0528, 1.5511), (.0528, 1.5511), (.0400, 1.6199), (.1201, 1.5975), (.1201, 1.7016), (.0400, 1.6920),
         (.0528, 1.7640), (-.0528, 1.7640), (-.0400, 1.6920), (-.1201, 1.7016), (-.1201, 1.5975), (-.0400, 1.6199)]
BLOCKS = (0, 1, 2, 11), (2, 3, 4, 5), (5, 6, 7, 8), (8, 9, 10, 11), (11, 2, 5, 8)

# the bones by height. The shared file, and the Pawn Rush one
SHARED = [
    (.219, dict(Hips=1)), (.325, dict(Spine=1)), (.330, dict(Spine=1)), (.387, dict(Spine1=.83, Spine=.17)),
    (.394, dict(Spine1=.91, Spine=.09)), (.447, dict(Spine1=.65, Spine2=.35)), (.511, dict(Spine2=.99, Head=.01)),
    (.587, dict(Head=.65, Spine2=.35)), (.683, dict(Head=1))]
PAWN_RUSH = [
    (.120, dict(Hips=1)), (.133, dict(Hips=.94, Spine=.06)), (.219, dict(Hips=.71, Spine=.29)),
    (.325, dict(Spine=.65, Hips=.30, Spine1=.05)), (.330, dict(Spine=.69, Spine1=.25, Hips=.06)),
    (.387, dict(Spine1=.59, Spine=.38, Spine2=.03)), (.394, dict(Spine1=.72, Spine2=.14, Spine=.14)),
    (.447, dict(Spine1=.53, Spine2=.39, Head=.05, Spine=.03)), (.511, dict(Spine2=.54, Head=.25, Spine1=.21)),
    (.587, dict(Head=.71, Spine2=.29)), (.683, dict(Head=1))]

SHOULDER = np.array([.1280, .0140, .7280])           # what the arm turns about, inside the body
WRIST = np.array([.2490, .0135, .7280])
FOOT = np.array([.1480, 0, .0708])


def radius(z):
    return float(np.interp(z, TRUNK[:, 0], TRUNK[:, 1])) * ROUNDER


def under(r):
    return float(np.interp(r, [0, .1465, .2400, SKIRT[0][1]], [.1200, .1236, .1236, .1200]))


ARM = Arm(lambda z: [radius(z)] * 3, SHOULDER, (.0565, .0520, .0555), .0495,
          [(.1790, .0496, 0), (.2050, .0498, 0), (.2280, .0503, .1), (.2400, .0508, .4), (.2485, .0512, 1)], .2492, (.3425, .0135, .7280))


def build(pawn_rush=False):
    table = PAWN_RUSH if pawn_rush else SHARED
    weights = lambda z: by_height(table, z)
    skin = Skin()
    rows = [(under(r), r) for r in (.046, *pawn.LEG_RINGS, .2650)] + [(z, r * ROUNDER) for z, r in SKIRT] + [(z, radius(z)) for z in BELLY]
    arms = len(rows)
    rows += [(z, radius(z)) for z in ARM_RINGS] + [(z, r * ROUNDER) for z, r in COLLAR + HEAD + BAND + CAP]
    rims = skin.body([(z, r, r) for z, r in rows], weights, (1, arms), under(0), TOP)
    for side in (LEFT, RIGHT):
        ARM.grow(skin, rims[arms, side], side, weights)
    skin.boots(rims, 1, under, pawn.BOOT)
    front = [f for f in skin.faces if all(COLLAR[-1][0] - .001 < skin.points[i][2] < BAND[0][0] + .001 for i in f)]
    _crown(skin, weights)
    head = face.Head(skin.points, front)
    for stripe, name in ((EYE, "eye"), (GLINT, "glint")):
        face.lay(skin, head, stripe, name, *face.outline("king", name, HEAD[-1][0] - .0005))
    return skin.finish()


def _crown(skin, weights):
    outside, within = curve(ARCH, 2), curve(WITHIN, 2)
    for turn in np.radians((0, 90, 180, 270)):
        c, s = np.cos(turn), np.sin(turn)
        ring = None
        for (out, high), (deep, low) in zip(outside, within):
            corners = [(out, -ARCH_WIDE, high), (out, ARCH_WIDE, high), (deep, ARCH_WIDE, low), (deep, -ARCH_WIDE, low)]
            now = [skin.point((x * c - y * s, x * s + y * c, z), weights(z), "crown") for x, y, z in corners]
            if ring is None:
                skin.face(now, BODY)
            else:
                for k in range(4):
                    skin.face((ring[k], ring[(k + 1) % 4], now[(k + 1) % 4], now[k]), BODY)
            ring = now
        skin.face(ring, BODY)
    front, back = ([skin.point((x, y, z), weights(z), "crown") for x, z in CROSS] for y in (-CROSS_THICK, CROSS_THICK))
    for block in BLOCKS:
        skin.face([front[i] for i in block], BODY)
        skin.face([back[i] for i in block], BODY)
    for i in range(len(CROSS)):
        k = (i + 1) % len(CROSS)
        skin.face((front[i], front[k], back[k], back[i]), BODY)
