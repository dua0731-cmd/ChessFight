# Sword skins Set2: what is special about each of the five swords - which first-pass parts are replaced by clean solids,
# where the sheets draw the pearls and stones, and what the blade's pixels are made of. Heights are sword lengths.
import numpy as np
hue = lambda p: (p.max(-1) - p.min(-1))
blue = lambda p: (p[..., 2] > p[..., 0] + .15) & (hue(p) > .22)
green = lambda p: p[..., 1] > np.maximum(p[..., 0], p[..., 2]) + .04
violet = lambda p: (p[..., 2] > p[..., 1] + .14) & (hue(p) > .20)
bright = lambda p: np.ones(p.shape[:2], bool)
BLADE = {"Queen": lambda p: np.where(hue(p) > .28, "enamel", "silver"), "Rook": lambda p: np.where(hue(p) > .28, "cobalt", np.where((p.min(-1) > .80) & (p[..., 0] >= p[..., 2] - .012), "white", "silver")),
         "King": lambda p: np.where(green(p), "emerald", np.where(p.mean(-1) < .42, "black", "chrome")), "Bishop": lambda p: np.where(violet(p), "amethyst", "silver"), "Knight": lambda p: np.where(blue(p), "enamel", "silver")}
# how deep (sheet pixels) the drawn lines are pressed into each material of the hilt
EMBOSS = {"lion": 1.1, "silver": .55, "chrome": .35, "white": .9, "pearl": 0, "nacre": 1.0, "ivory": .6, "marble": 0, "cobalt": .5, "lilac": .3, "enamel": .5}

SIDE_PEARLS = {"Queen": [(0, .3766, 12), (0, .3604, 12), (0, .3444, 12)]}      # (y, z, radius in pixels) on the side sheet

def queen(s):
    s.lathe(.0985, .264, [21, 34, 27, 26, 20, 29, 24, 32, 23, 5], caps=True); s.body(.04, .1005, 7); s.edge_pearls(SIDE_PEARLS["Queen"])
    s.balls([(0, .4206, 22, "side"), (0, .294, 22, "side"), (-.0483, .336, 20, 38), (.0478, .336, 20, 18), (-.1216, .3756, 11, 46), (-.1161, .360, 11, 46), (-.1089, .345, 11, 50), (.1155, .3756, 11, 33), (.1094, .360, 11, 33), (.1028, .345, 11, 33)])
    s.stones([dict(parts=(95, 96), z=(.315, .405), w=.034, test=blue, cls="sapphire", h=.0142, rim=15), dict(parts=(19, 22), z=(.008, .10), w=.026, test=blue, cls="sapphire", h=.0115, rim=5, lip=1.5, lean=(.010, .058, .012))])
    s.tripo({21, 34, 27, 26, 20, 29, 24, 32, 23, 5, 15, 17, 45, 46, 7, 33, 50, 51, 37, 18, 4, 38, 16, 35, 64, 95, 96, 19, 22})
def rook(s):
    ax = .1475; p = 1 / s.sc
    s.lathe(.1275, .374, [48, 24, 67, 55, 21, 14, 15, 40, 22, 37, 17, 0], n=260); s.core(.06, .115, .046, 1.0, "white")
    # the base: a drum with a rounded foot and a battlement; the sheets draw it from above, its front lower than its sides
    s.drum([0, 0, .0015, .0045, .0175, .0205, .0215, .080], [.0004, .068, .0728, .0752, .0752, .0735, .0708, .0708], "glaze", 780, k=17); s.crown(0, .0765, .0925, .1075, .0775, .0625, 10, 11.0, tag=790, k=17); s.drum([.0905, .0905], [.0635, .03], "white", 795); s.drum([.0895, .092, .097, .104, .111, .118, .1235, .1275, .130], [.044, .0475, .0508, .053, .0535, .0528, .0502, .0455, .038], "white", 796)
    for sd in (-1, 1):                                      # the two towers: turned about their own axis
        t = 740 + 20 * (sd > 0); x = sd * ax; s.cylinder(.5345, .6085, x, sd, "cobalt", t, 1.0, k=3); s.core2(x, .495, .54, .0275, "cobalt", t); s.cylinder(.374, .5035, x, sd, "glaze", t + 2, 1.06, k=3); s.crown(x, .5015, .5195, .5335, .0437, .0325, 6, 16.0, tag=t + 3, k=4)
    s.box(-.125, .125, .030, (lambda x: .3785 + .0065 * np.clip((np.abs(x) - .085) / .03, 0, 1) ** 2, .468), "glaze", 730)
    s.stones([dict(parts=(91, 92), z=(.375, .455), w=.036, test=blue, cls="sapphire", h=.010, dy=-.002, rim=9, lip=3)])
    s.tripo({1, 7, 8, 48, 24, 67, 55, 21, 14, 15, 40, 22, 37, 17, 91, 92, 20, 23, 5, 6, 47, 45, 43, 46, 38, 53, 42, 54, 72, 71, 82, 89, 68, 61, 69, 57, 9, 13, 76, 75, 74, 84, 77, 73, 87, 83, 86, 78, 80, 81, 79, 85, 0}, {}, 2.0)
def king(s):
    s.lathe(.1085, .300, [31, 38, 34, 32, 36, 37, 18, 19, 41, 43, 20, 52, 76, 87, 35]); s.core(.29, .325, .030)
    s.tripo({31, 38, 34, 32, 36, 37, 18, 19, 41, 43, 20, 52, 76, 87, 35})
def bishop(s):
    s.lathe(.0775, .1335, [14, 29, 10]); s.lathe(.1645, .231, [15, 11, 17, 31]); s.core(.07, .235, .021, .86, "ivory"); s.body(.006, .066, 4, "ivory", depth=5); s.gem_ring(.1338, .1642, 16)
    s.stones([dict(parts=(33, 32), z=(.355, .465), w=.032, test=violet, cls="amethyst", h=.016, cut="step"), dict(parts=(36, 40), z=(.238, .300), w=.032, test=violet, cls="amethyst", h=.007, cut="step"), dict(parts=(27, 26), z=(.012, .076), w=.028, test=violet, cls="amethyst", h=.012, cut="step", lean=(.010, .046, .011))])
    s.tripo({14, 29, 10, 15, 11, 17, 31, 8, 32, 33, 36, 40, 26, 27})
def knight(s):
    s.lathe(.136, .262, [7, 29, 31, 28, 5, 34, 25]); s.body(.113, .142, 15, "white"); s.drum([0, 0, .0015, .005, .016, .0195, .0225, .0225], [.0004, .046, .0500, .0518, .0518, .0495, .0465, .03], "silver", 780, k=12, ratio=.97)
    s.stones([dict(parts=(91, 92), z=(.285, .372), w=.038, test=lambda p: blue(p) & (p[..., 1] < .50), cls="sapphire", h=.010, rim=13, lip=3, grow=2.5)])
    s.tripo({29, 31, 28, 5, 34, 25, 91, 92, 9})
