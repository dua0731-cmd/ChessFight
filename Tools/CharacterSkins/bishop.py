"""The bishop: the game's own outline below; the head is one round water drop that a slit parts in two, seen from the side (dy,
2026-12-24): the back bulges as the front does, both parts run up nearly straight into clear points, the eyes are a tenth larger."""
import numpy as np

import face
from skin import AROUND, BODY, CHEEK, CORNERS, EYE, GLINT, LEFT, LIMB, RIGHT, Skin, blend, boot_ring, by_height, circle

ROUNDER = .9926      # as the pawn's: thirty-two sides where the old outline of sixteen ran on average

# height, radius: hem, skirt and the ring under the neck; the neck, which the arms grow out of; the collar
SKIRT = np.array([
    (.0990, .2425), (.0980, .2475), (.1066, .2663), (.1180, .2727), (.1300, .2747), (.1520, .2675), (.1820, .2584), (.1944, .2428),
    (.2399, .2249), (.2854, .2070), (.3309, .1892), (.3764, .1713), (.4225, .1532), (.4686, .1351), (.5141, .1173), (.5596, .0994),
    (.5667, .1054), (.5761, .1090), (.5832, .1090), (.5921, .1036)])
NECK = np.array([(.5990, .0930), (.6168, .0928), (.6346, .0928), (.6524, .0932), (.6695, .1000)])
COLLAR = np.array([(.6748, .1060), (.6813, .1470), (.6990, .1843), (.7144, .1843), (.7500, .1333), (.7879, .0771)])

UNDER = [0, .1725, .2130, .2425], [.1000, .1050, .1050, .0990]
LEG_RINGS = [.0830, .1150, .1470, .1790, .2110]

SHARED = [
    (.1944, dict(Hips=1)), (.2854, dict(Hips=.626, Spine=.374)), (.3764, dict(Spine=.347, Spine1=.653)),
    (.4686, dict(Spine1=.306, Spine2=.694)), (.5596, dict(Spine2=.644, Head=.356)), (.5998, dict(Spine2=.229, Head=.771)),
    (.6482, dict(Head=1))]
PAWN_RUSH = [       # the head turns on 3 cm of the neck (R251)
    (.165, dict(Hips=1)), (.185, dict(Hips=.977, Spine=.023)), (.194, dict(Hips=.854, Spine=.108, Spine1=.038)),
    (.285, dict(Hips=.551, Spine=.234, Spine1=.171, Spine2=.044)), (.376, dict(Hips=.208, Spine=.230, Spine1=.338, Spine2=.224)),
    (.469, dict(Hips=.039, Spine=.103, Spine1=.279, Spine2=.579)), (.560, dict(Spine=.022, Spine1=.110, Spine2=.868)),
    (.567, dict(Spine1=.022, Spine2=.978)), (.576, dict(Spine2=.973, Head=.027)), (.583, dict(Spine2=.926, Head=.074)),
    (.592, dict(Spine2=.556, Head=.444)), (.600, dict(Spine2=.193, Head=.807)), (.610, dict(Head=1))]

SHOULDER = np.array([.0780, .0137, .6346])           # what the arm turns about, inside the neck
WRIST = np.array([.2944, .0137, .6346])
FOOT = np.array([.1480, 0, .0550])                   # and a boot
OPENING, ARM = (.0362, .0338), .0272                 # the arm's opening (half width, half height) and its radius there
ROOT, ROOT_SHARE = (.3, .6, .85, 1.0), (.20, .58, .90, 1.0)       # as the pawn's
SLEEVE = [(.1190, .0270), (.1340, .0273), (.1540, .0279), (.1790, .0289), (.2090, .0304), (.2390, .0326), (.2640, .0349), (.2810, .0368)]
HAND, HAND_ROUND = np.array([.3470, .0137, .6345]), .0646

BOOT = [  # height, middle, half width, half depth, how much it goes with the foot
    (.1016, .0288, .0662, .0706, .03), (.0992, .0262, .0686, .0760, .10), (.0955, .0212, .0766, .0880, .22),
    (.0903, .0156, .0838, .0988, .40), (.0832, .0112, .0894, .1080, .62), (.0742, .0072, .0938, .1140, .82),
    (.0640, .0040, .0976, .1185, .95), (.0510, .0008, .1010, .1215, 1), (.0330, -.0006, .1017, .1213, 1),
    (.0140, -.0011, .0975, .1163, 1), (.0040, -.0012, .0905, .1095, 1), (0, -.0020, .0800, .0995, 1), (0, -.0020, .0420, .0540, 1)]

# the head's front part, bottom to point: height, half width, depth in front, where its flat back begins
FRONT = [
    (.750, .09730, .09200, .01210), (.762, .11298, .10741, .01641), (.780, .13245, .12700, .02579), (.802, .15154, .14657, .04013),
    (.828, .16888, .16433, .05359), (.858, .18386, .18010, .06641), (.892, .19435, .19203, .07414), (.928, .20078, .19989, .07660),
    (.964, .20023, .19984, .07293), (1.000, .19423, .19470, .06454), (1.040, .18077, .18248, .05698), (1.080, .16369, .16694, .05066),
    (1.122, .14454, .14944, .04381), (1.165, .12409, .13055, .03639), (1.208, .10179, .10946, .02830), (1.251, .07844, .08767, .02010),
    (1.294, .05354, .06341, .01142), (1.325, .03511, .04585, .00515), (1.345, .02300, .03450, .00110)]
# its back part: height, half width, its flat front, how far back it bulges
BACK = [
    (.7570, .10800, .01350, .10400), (.7760, .12610, .01958, .12253), (.7960, .14358, .03156, .14210), (.8200, .15857, .04525, .15989),
    (.8500, .17198, .05770, .17685), (.8850, .18211, .06602, .19053), (.9220, .18860, .06955, .19920), (.9600, .18893, .07140, .20100),
    (.9980, .18231, .07474, .19958), (1.0360, .16764, .08127, .19304), (1.0740, .14664, .08768, .18382), (1.1100, .12168, .09293, .17278),
    (1.1430, .09534, .09752, .16117), (1.1720, .07059, .10153, .14947), (1.1970, .04783, .10506, .13836), (1.2160, .02959, .10783, .12943),
    (1.2290, .01594, .11010, .12327), (1.2365, .00700, .11195, .11989)]
BACK_POINT = (0, .1140, 1.2405)
EDGE = .019                                          # how round the parts' rims are
BALL, BALL_ROUND = np.array([0, 0, 1.3895]), .0575
EYES = 1.1
CHEEKS = np.array([.1150, .8292]), face.oval(.0300, .0238, 45)


def under(r):
    return float(np.interp(r, *UNDER))


def radius(z):
    rows = np.vstack([SKIRT, NECK, COLLAR])
    return float(np.interp(z, rows[:, 0], rows[:, 1])) * ROUNDER


def wall(across, up):
    """The neck's surface round the arm."""
    r, r0 = radius(SHOULDER[2] + up), radius(SHOULDER[2])
    a = np.arcsin(SHOULDER[1] / r0) + across / r
    return np.array([r * np.cos(a), r * np.sin(a), SHOULDER[2] + up])


def root_ring(f):
    """The arm's root: 0 on the neck, 1 on the arm, a quarter round between them."""
    turn = f * np.pi / 2
    half, high = OPENING
    out = []
    for c, s in zip(np.cos(CORNERS), np.sin(CORNERS)):
        lift = np.hypot((half - ARM) * c, (high - ARM) * s) * (1 - np.cos(turn)) + .002 * f
        out.append(wall((half + (ARM - half) * np.sin(turn)) * c, (high + (ARM - high) * np.sin(turn)) * s) + [lift, 0, 0])
    return np.array(out)


def build(pawn_rush=False):
    table = PAWN_RUSH if pawn_rush else SHARED
    weights = lambda z: by_height(table, z)
    skin = Skin()
    rows = [(under(.046), .046)] + [(under(r), r) for r in LEG_RINGS] + [(under(.2290), .2290)] + [tuple(q) for q in SKIRT]
    arms = len(rows)
    rows += [tuple(q) for q in np.vstack([NECK, COLLAR])]
    rims = skin.body([(z, r * ROUNDER, r * ROUNDER) for z, r in rows], weights, (1, arms), .0995, .7885)
    for side in (LEFT, RIGHT):
        _arm(skin, rims[arms, side], side, weights)
    opening = boot_ring(0, .0290, .0715, .0755, 2.0, .1465)
    opening[:, 2] = [under(np.hypot(x, y)) for x, y in opening[:, :2]]
    for side in (LEFT, RIGHT):
        skin.move_rim(rims[1, side], opening, side)
        skin.boot(rims[1, side], BOOT, side)
    front = _front(skin)
    _back(skin)
    _ball(skin)
    head = face.Head(skin.points, front)
    middle, eye = face.outline("bishop", "eye")
    spot, glint = face.outline("bishop", "glint")
    face.lay(skin, head, CHEEK, "cheek", *CHEEKS)
    face.lay(skin, head, EYE, "eye", middle, eye * EYES)
    face.lay(skin, head, GLINT, "glint", middle + (spot - middle) * EYES, glint * EYES)
    return skin.finish()


def _arm(skin, rim, side, weights):
    skin.move_rim(rim, root_ring(0), side, weights)
    neck, arm, hand = weights(SHOULDER[2]), {"*Arm": 1.0}, {"*Hand": 1.0}
    at = lambda x: SHOULDER * [0, 1, 1] + [x, 0, 0]
    rings = [(root_ring(f), blend(neck, arm, share), BODY) for f, share in zip(ROOT, ROOT_SHARE)]
    last = rings[-1][0]
    rings.append((circle(at(.1080), .0270) * .75 + (last + [.1080 - last[:, 0].mean(), 0, 0]) * .25, arm, BODY))
    rings += [(circle(at(x), r), arm, BODY) for x, r in SLEEVE]
    rings += [(circle(at(.2902), .0378), blend(arm, hand, .4), BODY), (circle(at(.2944), .0372), hand, BODY)]
    for turn in np.radians((38, 50, 63, 76, 90, 104, 117, 130, 143, 156, 168)):
        rings.append((circle(HAND - [HAND_ROUND * np.cos(turn), 0, 0], HAND_ROUND * np.sin(turn)), hand, LIMB))
    skin.tube(rim, rings, (HAND + [HAND_ROUND, 0, 0], hand, LIMB), side, "arm")


def _stack(skin, rings, bottom, top, front=0):
    """Rings of one height each, closed at both ends. Returns the faces of the first columns, as many as asked for."""
    weights, stripe = {"Head": 1.0}, BODY
    n, rows = len(rings[0]), [[skin.point(p, weights, "head") for p in ring] for ring in rings]
    seen = []
    for low, high in zip(rows, rows[1:]):
        for j in range(n):
            k = (j + 1) % n
            skin.face((low[j], low[k], high[k], high[j]), stripe)
            if j < front:
                seen.append(skin.faces[-1])
    for row, end in ((rows[0], bottom), (rows[-1], top)):
        middle = skin.point(np.mean([skin.points[i] for i in row], 0) if end is None else end, weights, "head")
        for j in range(n):
            skin.face((row[j], row[(j + 1) % n], middle), stripe)
    return seen


def _front(skin):
    """The face's part of the drop: round in front, its rim rounded, its back a little hollow. Returns the faces in front."""
    columns, across, rings = 30, 8, []
    for z, wide, deep, flat in FRONT:
        edge = min(EDGE, .30 * wide)
        flat -= .005 * np.clip((1.0 - z) / .06, 0, 1)
        end = np.pi / 2 + np.arcsin(np.clip((flat - edge) / deep, -1, 1))        # where the skin goes over into the rim
        out = [(wide * np.sin(a), -deep * np.cos(a)) for a in np.linspace(-end, end, columns + 1)]
        x = wide * np.sin(end) - edge * .95
        rim = [(x + edge * .95 * np.cos(q), flat - edge + edge * np.sin(q)) for q in np.radians((30, 60, 90))]
        hollow = .030 * np.clip((z - .93) / .10, 0, 1) * np.clip((1.33 - z) / .14, 0, 1)
        inner = [(x * u, flat - hollow * (1 - abs(u) ** 2.2)) for u in np.linspace(1, -1, across + 1)[1:-1]]
        rings.append([(x, y, z) for x, y in out + rim + inner + [(-x, y) for x, y in rim[::-1]]])
    return _stack(skin, rings, None, None, columns)


def _back(skin):
    """The drop's own round back, behind the slit."""
    columns, across, rings = 24, 6, []
    for z, wide, flat, deep in BACK:
        edge = min(EDGE * .9, .42 * wide, .34 * (deep - flat))
        k, way = np.clip((z - 1.0) / .2, 0, 1), .3
        for _ in range(12):                                                      # the oval that runs over into the rounding of the rim
            y = flat + edge * (1 + np.sin(way))
            middle = y * k
            b = deep - middle
            a = wide / np.sqrt(max(.04, 1 - ((y - middle) / b) ** 2))
            way = np.arctan2((y - middle) / b ** 2, wide / a ** 2)
        end = np.arcsin(np.clip(wide / a, -1, 1))
        out = [(-a * np.sin(q), middle + b * np.cos(q)) for q in np.linspace(-1, 1, columns + 1) * end]
        x, y = wide - edge * np.cos(way), y - edge * np.sin(way)
        rim = [(-(x + edge * np.cos(q)), y + edge * np.sin(q)) for q in np.linspace(way, -np.pi / 2, 5)[1:]]
        hollow = .012 * np.clip((z - .97) / .06, 0, 1) * np.clip((1.2 - z) / .08, 0, 1)
        inner = [(-x * u, y - edge + hollow * (1 - abs(u) ** 2.2)) for u in np.linspace(1, -1, across + 1)[1:-1]]
        rings.append([(x, y, z) for x, y in out + rim + inner + [(-x, y) for x, y in rim[::-1]]])
    _stack(skin, rings, None, BACK_POINT)


def _ball(skin):
    around = 2 * np.pi * np.arange(24) / 24
    rings = [BALL + BALL_ROUND * np.c_[np.sin(t) * np.cos(around), np.sin(t) * np.sin(around), np.full(24, -np.cos(t))]
             for t in np.radians((22, 40, 57, 74, 90, 106, 123, 140, 158))]
    _stack(skin, rings, BALL - [0, 0, BALL_ROUND], BALL + [0, 0, BALL_ROUND])
