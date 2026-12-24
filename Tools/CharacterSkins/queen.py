"""The queen: the game's own outline, head and crown; its arms and boots grow out of the body (dy, 2026-12-24)."""
import numpy as np

import face
import pawn
from arms import Arm
from skin import BODY, AROUND, EYE, GLINT, LASH, LEFT, RIGHT, Skin, by_height, corners, curve, dome

ROUNDER = .9926      # as the pawn's: thirty-two sides where the old outline of sixteen ran on average

# height, radius: hem and skirt; the waist up to the collar with the belt round it, which the arms grow out of; collar and neck; head
SKIRT = [(.1200, .3373), (.1308, .3510), (.1698, .3510), (.1966, .3290), (.2531, .3290), (.2968, .2948), (.3405, .2605), (.3472, .2523),
         (.3943, .2523), (.4037, .2413)]
WAIST = np.vstack([
    curve([(.4158, .2303), (.4481, .2111), (.5019, .1892), (.5664, .1645), (.6310, .1398), (.6955, .1220), (.7601, .1097)], 6),
    [(.7856, .1097), (.7923, .1179), (.8071, .1206), (.8206, .1179)],
    curve([(.8273, .1124), (.8555, .1152), (.8784, .1206), (.8999, .1302), (.9214, .1412), (.9402, .1604), (.9497, .1727)], 6)])
COLLAR = [(.9846, .1727), (.9887, .1673), (.9913, .1124), (1.0620, .1124)]
HEAD = curve([(1.0828, .1344), (1.1151, .1563), (1.1473, .1714), (1.1904, .1823), (1.2334, .1906)], 2).tolist() + [(1.2415, .1919)]
BELLY = [.4158, .4320, .4481, .4750, .5019, .5340, .5664, .5990, .6310, .6630, .6955, .7220]
ARM_RINGS = [.7480, .7856, .7923, .8071, .8206, .8273, .8580]
CHEST = [.8784, .8890, .8999, .9110, .9214, .9310, .9402, .9497]

# the crown: its padded foot, how its wall flares, and its rim: eight tips and between them eight dips, height and radius
FOOT_RING = [(1.2428, .1963), (1.2536, .2084), (1.2657, .2111), (1.2764, .2084), (1.2858, .2004)]
FLARE = (1.3356, .2232)
RIM = [(1.4257, .2757), (1.4095, .2703), (1.3988, .2649), (1.4095, .2703)]
RIM_THICK = .0121
CAP = dome(1.3667, .1719, .1684, (-4.7, 6, 17, 28, 39, 50, 61))
KNOB, KNOB_WIDE, KNOB_HIGH = 1.5669, .0418, .0410
BALL_OUT, BALL_UP, BALL = .2525, 1.4405, .0336

# the bones by height. The shared file, and the Pawn Rush one
SHARED = [
    (.253, dict(Hips=1)), (.341, dict(Spine=.92, Spine1=.08)), (.347, dict(Spine=.84, Spine1=.16)),
    (.394, dict(Spine1=.92, Spine=.08)), (.404, dict(Spine1=.99, Spine=.01)), (.416, dict(Spine1=.99, Spine2=.01)),
    (.448, dict(Spine1=.63, Spine2=.37)), (.502, dict(Spine2=1)), (.566, dict(Spine2=.57, Head=.43)),
    (.631, dict(Head=.98, Spine2=.02)), (.696, dict(Head=1))]
PAWN_RUSH = [
    (.170, dict(Hips=1)), (.197, dict(Hips=.94, Spine=.06)), (.253, dict(Hips=.70, Spine=.27, Spine1=.03)),
    (.341, dict(Spine=.58, Hips=.30, Spine1=.12)), (.347, dict(Spine=.58, Spine1=.36, Hips=.06)),
    (.394, dict(Spine1=.71, Spine=.29)), (.404, dict(Spine1=.89, Spine=.08, Spine2=.03)),
    (.416, dict(Spine1=.84, Spine2=.15, Spine=.01)), (.448, dict(Spine1=.55, Spine2=.45)),
    (.502, dict(Spine2=.74, Spine1=.21, Head=.05)), (.566, dict(Spine2=.66, Head=.30, Spine1=.04)),
    (.631, dict(Head=.85, Spine2=.15)), (.696, dict(Head=1))]

SHOULDER = np.array([.1060, .0140, .8030])           # what the arm turns about, inside the body
WRIST = np.array([.1830, .0135, .8030])
FOOT = np.array([.1480, 0, .0708])
OPENING = .0520, .0560, .0560
DOOR = range(-2, 4), len(ARM_RINGS) - 1
ROUND_ARM = corners(*DOOR)


def radius(z):
    return float(np.interp(z, WAIST[:, 0], WAIST[:, 1])) * ROUNDER


def under(r):
    return float(np.interp(r, [0, .1465, .2400, SKIRT[0][1]], [.1200, .1236, .1236, .1200]))


def round_arm(f):
    """Where the points of the arm's root lie: on the body so that the belt's rings run straight into it, on the arm evenly."""
    way, wide = ROUND_ARM.copy(), len(DOOR[0]) - 1
    behind = np.arcsin((np.array(ARM_RINGS[1:-1]) - SHOULDER[2]) / OPENING[1])
    way[wide + 1:wide + DOOR[1]] = behind
    way[2 * wide + DOOR[1] + 1:] = np.pi - behind[::-1]
    return way + (ROUND_ARM - way) * f


ARM = Arm(lambda z: [radius(z)] * 3, SHOULDER, OPENING, .0480,
          [(.1500, .0486, 0), (.1650, .0494, .1), (.1745, .0504, .4), (.1822, .0512, 1)], .1832, (.2765, .0135, .8030))


def build(pawn_rush=False):
    table = PAWN_RUSH if pawn_rush else SHARED
    weights = lambda z: by_height(table, z)
    skin = Skin()
    rows = [(under(r), r) for r in (.046, *pawn.LEG_RINGS, .2700)] + [(z, r * ROUNDER) for z, r in SKIRT] + [(z, radius(z)) for z in BELLY]
    arms = len(rows)
    rows += [(z, radius(z)) for z in ARM_RINGS + CHEST] + [(z, r * ROUNDER) for z, r in COLLAR + HEAD]
    rims = skin.body([(z, r, r) for z, r in rows], weights, {1: (range(-1, 4), 4), arms: DOOR}, under(0))
    for side in (LEFT, RIGHT):
        ARM.grow(skin, rims[arms, side], side, weights, round_arm)
    skin.boots(rims, 1, under, pawn.BOOT)
    front = [f for f in skin.faces if all(COLLAR[-1][0] - .001 < skin.points[i][2] < HEAD[-1][0] + .001 for i in f)]
    _crown(skin, rims["top"], weights)
    head = face.Head(skin.points, front)
    for stripe, name in ((EYE, "eye"), (GLINT, "star"), (LASH, "brow"), (LASH, "lash"), (LASH, "tip")):
        face.lay(skin, head, stripe, name, *face.outline("queen", name, HEAD[-1][0] - .0005))
    return skin.finish()


def _crown(skin, ring, weights):
    way = 2 * np.pi * np.arange(AROUND) / AROUND
    level = lambda z, r: [(r * ROUNDER * np.cos(a), r * ROUNDER * np.sin(a), z) for a in way]
    wall = [curve([FOOT_RING[-1], FLARE, RIM[j % 4]], 2) for j in range(AROUND)]
    upright = lambda line: [(r * ROUNDER * np.cos(a), r * ROUNDER * np.sin(a), z) for a, (z, r) in zip(way, line)]
    outside = [upright(line) for line in np.swapaxes(wall, 0, 1)[1:]]
    inside = upright([(z, r - RIM_THICK) for z, r in (RIM[j % 4] for j in range(AROUND))])
    ring = skin.rise(ring, [level(*q) for q in FOOT_RING] + outside + [inside] + [level(*q) for q in CAP], weights, "crown")
    # the knob on top and the balls on the tips are small: they need fewer points around
    way = 2 * np.pi * np.arange(16) / 16
    knob = [level(*q) for q in dome(1.3667, .1719, .1684, (74,)) + dome(KNOB, KNOB_WIDE, KNOB_HIGH, (-54.5, -38, -20, -2, 16, 34, 52, 70))]
    first = [skin.point(p, weights(p[2]), "crown") for p in knob[0]]
    skin.join(ring, first)
    skin.close(skin.rise(first, knob[1:], weights, "crown"), (0, 0, KNOB + KNOB_HIGH), weights, "crown")
    around = 2 * np.pi * np.arange(14) / 14
    for turn in 2 * np.pi * np.arange(8) / 8:
        middle = np.array([BALL_OUT * np.cos(turn), BALL_OUT * np.sin(turn), BALL_UP])
        rings = [[middle + BALL * np.array([np.cos(t) * np.cos(a + turn), np.cos(t) * np.sin(a + turn), np.sin(t)]) for a in around]
                 for t in np.radians((-64, -38.4, -12.8, 12.8, 38.4, 64))]
        first = [skin.point(p, weights(p[2]), "crown") for p in rings[0]]
        skin.close(first, middle - [0, 0, BALL], weights, "crown")
        skin.close(skin.rise(first, rings[1:], weights, "crown"), middle + [0, 0, BALL], weights, "crown")
