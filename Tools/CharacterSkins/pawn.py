"""The pawn: the game's own outline and face; its arms and boots grow out of the body."""
import numpy as np

import face
from skin import AROUND, BODY, CHEEK, CORNERS, EYE, GLINT, LEFT, LIMB, RIGHT, Skin, blend, boot_ring, by_height, circle

ROUNDER = .9926      # the game's pawn has sixteen sides, this one thirty-two: the outline runs where the old one ran on average

# height, half width, half depth: the game's pawn, ring by ring
BODY_ROWS = np.array([
    (.1200, .0010, .0010), (.1250, .1728, .1721), (.1300, .2344, .2366), (.1370, .2548, .2571), (.1540, .2812, .2757),
    (.2330, .2722, .2616), (.2730, .2250, .2107), (.3210, .2036, .1932), (.3450, .1766, .1639), (.4400, .1470, .1355),
    (.5200, .1298, .1181), (.5520, .1270, .1146), (.5560, .1272, .1146), (.5620, .1448, .1327), (.5720, .1523, .1391),
    (.6150, .1518, .1391), (.6270, .1355, .1244), (.6280, .1076, .1103)])
HEAD_ROWS = np.array([
    (.6280, .10760, .11030), (.6433, .13219, .12978), (.6600, .15460, .14790), (.6810, .17129, .16259), (.7040, .18420, .17460),
    (.7276, .19408, .18404), (.7520, .20090, .19070), (.7774, .20505, .19440), (.8030, .20600, .19510), (.8283, .20313, .19261),
    (.8530, .19710, .18720), (.8770, .18844, .17911), (.9000, .17690, .16820), (.9219, .16231, .15434), (.9420, .14500, .13780),
    (.9594, .12512, .11855), (.9740, .10300, .09730), (.9856, .07880, .07475), (.9940, .05320, .05090), (.9986, .02681, .02573),
    (1.000, 0, 0)])

# the underside, by distance from the middle, and the rings a leg's opening lies in
UNDER = [0, .1725, .2355, .2560], [.1200, .1250, .1300, .1370]
LEG_RINGS = [.0830, .1150, .1470, .1790, .2110]
SKIRT = [.1300, .1370, .1540, .1900, .2330, .2730, .3210, .3450, .3780, .4120]
ARM_RINGS = [.4460, .4725, .4990, .5240, .5490]
COLLAR = [.5560, .5620, .5720, .5935, .6150, .6270]

# the bones by height. The shared file, and the Pawn Rush one (R251: the head turns on a short blend at the neck)
SHARED = [
    (.273, dict(Hips=1)), (.321, dict(Hips=.52, Spine=.48)), (.345, dict(Spine=.92, Hips=.08)), (.440, dict(Spine1=1)),
    (.520, dict(Spine2=.94, Spine1=.06)), (.552, dict(Spine2=1)), (.615, dict(Spine2=1)), (.627, dict(Head=.5, Spine2=.5)),
    (.628, dict(Head=1))]
PAWN_RUSH = [
    (.154, dict(Hips=1)), (.233, dict(Hips=.97, Spine=.03)), (.273, dict(Hips=.83, Spine=.17)),
    (.321, dict(Hips=.53, Spine=.41, Spine1=.06)), (.345, dict(Spine=.49, Spine1=.24, Hips=.21, Spine2=.06)),
    (.440, dict(Spine1=.42, Spine2=.28, Spine=.24, Hips=.06)), (.520, dict(Spine2=.68, Spine1=.26, Spine=.06)),
    (.552, dict(Spine2=.93, Spine1=.07)), (.556, dict(Spine2=1)), (.562, dict(Spine2=.94, Head=.06)),
    (.572, dict(Spine2=.64, Head=.36)), (.615, dict(Head=1))]

ARM_HEIGHT, ARM_ANGLE = .499, np.radians(11.25)      # where the arm leaves the body: a little behind its side
WRIST = np.array([.2240, .0140, .5076])
OPENING = .0565, .0495, .0570                        # its opening's half width, height up and down
ARM = .0475                                          # and its radius
ROOT = (.3, .6, .85, 1.0)                            # how far round each ring of the arm's root has turned from the body to the arm
ROOT_SHARE = (.20, .58, .90, 1.0)                    # and how much it goes with the arm
ROOT_SHARE_FILM = (.10, .34, .70, 1.0)

HAND = np.array([.3190, .0134, .5082])
HAND_WIDE, HAND_ROUND = .0752, .0806
CUFF = [(.2236, .0576), (.2288, .0602), (.2480, .0602), (.2530, .0577), (.2552, .0500)]

BOOT = [  # height, middle, half width, half depth, how much it goes with the foot
    (.1212, .0288, .0662, .0706, .03), (.1184, .0262, .0682, .0752, .10), (.1140, .0212, .0758, .0868, .22),
    (.1075, .0156, .0826, .0970, .40), (.0985, .0112, .0878, .1062, .62), (.0870, .0072, .0922, .1122, .82),
    (.0735, .0040, .0966, .1172, .95), (.0560, .0008, .1010, .1215, 1), (.0330, -.0006, .1017, .1213, 1),
    (.0140, -.0011, .0975, .1163, 1), (.0040, -.0012, .0905, .1095, 1), (0, -.0020, .0800, .0995, 1), (0, -.0020, .0420, .0540, 1)]


def radii(z):
    rows = BODY_ROWS if z <= .628 else HEAD_ROWS
    return np.interp(z, rows[:, 0], rows[:, 1]) * ROUNDER, np.interp(z, rows[:, 0], rows[:, 2]) * ROUNDER


def under(r):
    return float(np.interp(r, *UNDER))


def wall(across, up):
    """The body's surface round the arm: a distance around it and up from the arm's middle."""
    wide, deep = radii(ARM_HEIGHT + up)
    a = ARM_ANGLE + across / ((wide + deep) / 2)
    return np.array([wide * np.cos(a), deep * np.sin(a), ARM_HEIGHT + up])


def root_ring(f):
    """The arm's root: 0 on the body, 1 on the arm, a quarter round between them."""
    turn = f * np.pi / 2
    half, up, down = OPENING
    out = []
    for c, s in zip(np.cos(CORNERS), np.sin(CORNERS)):
        high = up if s > 0 else down
        lift = np.hypot((half - ARM) * c, (high - ARM) * s) * (1 - np.cos(turn)) + .002 * f
        out.append(wall((half + (ARM - half) * np.sin(turn)) * c, (high + (ARM - high) * np.sin(turn)) * s) + np.array([1, -.1, .05]) * lift)
    return np.array(out)


def along(x):
    """The arm's middle line."""
    start = wall(0, 0)
    return start + (WRIST - start) * (x - start[0]) / (WRIST[0] - start[0])


def build(pawn_rush=False, film=False):
    """The shared body, the Pawn Rush one, or the one for the emote films: those bend the arm at an elbow of their own."""
    table = PAWN_RUSH if pawn_rush else SHARED
    weights = lambda z: by_height(table, z)
    skin = Skin()
    rows = [(under(.046), .046, .046)] + [(under(r), r, r) for r in LEG_RINGS] + [(z, *radii(z)) for z in SKIRT]
    arms = len(rows)
    rows += [(z, *radii(z)) for z in ARM_RINGS + COLLAR] + [(z, w * ROUNDER, d * ROUNDER) for z, w, d in HEAD_ROWS[:-1]]
    rims = skin.body(rows, weights, (1, arms), .1195, 1.0)
    for side in (LEFT, RIGHT):
        _arm(skin, rims[arms, side], side, weights, film)
    opening = boot_ring(0, .0290, .0715, .0755, 2.0, .1465)
    opening[:, 2] = [under(np.hypot(x, y)) for x, y in opening[:, :2]]
    for side in (LEFT, RIGHT):
        skin.move_rim(rims[1, side], opening, side)
        skin.boot(rims[1, side], BOOT, side)
    head = face.Head(skin.points, [f for f, s in zip(skin.faces, skin.stripes) if s == BODY and min(skin.points[i][2] for i in f) > .62])
    for stripe, name in ((CHEEK, "cheek"), (EYE, "eye"), (GLINT, "glint")):
        face.lay(skin, head, stripe, name, *face.outline("pawn", name))
    return skin.finish()


def _arm(skin, rim, side, weights, film):
    skin.move_rim(rim, root_ring(0), side, weights)
    chest, arm, hand = weights(ARM_HEIGHT), {"*Arm": 1.0}, {"*Hand": 1.0}
    rings = [(root_ring(f), blend(chest, arm, share), BODY) for f, share in zip(ROOT, ROOT_SHARE_FILM if film else ROOT_SHARE)]
    if film:      # close rings about the elbow, so that a stretched arm bends round
        fore = {"*ForeArm": 1.0}
        for x, r, t in ((.1560, .0476, 0), (.1625, .0478, .04), (.1675, .0480, .16), (.1710, .0482, .33), (.1745, .0483, .5),
                        (.1780, .0485, .67), (.1815, .0487, .84), (.1870, .0489, .96), (.1950, .0493, 1), (.2050, .0500, 1)):
            rings.append((circle(along(x), r), blend(arm, fore, t), BODY))
        rings.append((circle(along(.2150), .0506), blend(fore, hand, .4), BODY))
    else:
        last = rings[-1][0]
        between = circle(along(.1530), .0476) * .75 + (last + [.1530 - last[:, 0].mean(), 0, 0]) * .25
        rings.append((between, arm, BODY))
        rings += [(circle(along(x), r), arm, BODY) for x, r in ((.1690, .0480), (.1850, .0487), (.2010, .0496))]
        rings.append((circle(along(.2150), .0506), blend(arm, hand, .4), BODY))
    rings.append((circle(along(.2230), .0512), hand, BODY))
    rings += [(circle((x, .0134, .5078), r), hand, LIMB) for x, r in CUFF]
    for turn in np.radians((47, 62, 78, 94, 110, 126, 142, 157, 169)):
        rings.append((circle(HAND - [HAND_WIDE * np.cos(turn), 0, 0], HAND_ROUND * np.sin(turn)), hand, LIMB))
    skin.tube(rim, rings, (HAND + [HAND_WIDE, 0, 0], hand, LIMB), side, "arm")
