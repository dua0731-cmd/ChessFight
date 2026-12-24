"""The bishop's head (chosen by the user, 2026-12-24): one round water drop that a slit parts in two, seen from the side. The back
bulges as the front does, both parts run up nearly straight into clear points, the ball is where it was. The eyes are the old ones,
flat and a tenth larger; the cheeks are as large as on the first bishop. Its body, arms, hands and boots stay."""
import json
import os

import numpy as np

import skin
from fbxbody import BODY, CHEEK, EYE, GLINT
from normals import corner_normals

LOWEST = .74                                         # the head's parts begin above this height, everything else below

# the front part, bottom to point: height, half width, depth in front, where its flat back begins
FRONT = [
    (.750, .09730, .09200, .01210), (.762, .11298, .10741, .01641), (.780, .13245, .12700, .02579), (.802, .15154, .14657, .04013),
    (.828, .16888, .16433, .05359), (.858, .18386, .18010, .06641), (.892, .19435, .19203, .07414), (.928, .20078, .19989, .07660),
    (.964, .20023, .19984, .07293), (1.000, .19423, .19470, .06454), (1.040, .18077, .18248, .05698), (1.080, .16369, .16694, .05066),
    (1.122, .14454, .14944, .04381), (1.165, .12409, .13055, .03639), (1.208, .10179, .10946, .02830), (1.251, .07844, .08767, .02010),
    (1.294, .05354, .06341, .01142), (1.325, .03511, .04585, .00515), (1.345, .02300, .03450, .00110)]
# the back part: height, half width, its flat front, how far back it bulges
BACK = [
    (.7570, .10800, .01350, .10400), (.7760, .12610, .01958, .12253), (.7960, .14358, .03156, .14210), (.8200, .15857, .04525, .15989),
    (.8500, .17198, .05770, .17685), (.8850, .18211, .06602, .19053), (.9220, .18860, .06955, .19920), (.9600, .18893, .07140, .20100),
    (.9980, .18231, .07474, .19958), (1.0360, .16764, .08127, .19304), (1.0740, .14664, .08768, .18382), (1.1100, .12168, .09293, .17278),
    (1.1430, .09534, .09752, .16117), (1.1720, .07059, .10153, .14947), (1.1970, .04783, .10506, .13836), (1.2160, .02959, .10783, .12943),
    (1.2290, .01594, .11010, .12327), (1.2365, .00700, .11195, .11989)]
BACK_POINT = (0, .1140, 1.2405)
EDGE = .019                                          # how round the parts' rims are
BALL, BALL_ROUND = np.array([0, 0, 1.3895]), .0575
EYES = 1.1                                           # over the size they were drawn with (bishop_eyes.json)
CHEEK_MIDDLE, CHEEK_OUTLINE = (.1150, .8292), skin.oval(.0300, .0238, 45)


def head(body):
    """Puts the new head in the old one's place. The parts of the new face hang on the bones that the old ones hung on: on the head's
    in a match, on bones of their own in the emotes, which make them blink."""
    old, hung = [], {}
    for points, stripes, faces in body.parts():
        if body.points[points, 2].min() < LOWEST:
            continue
        old += faces
        if stripes != {BODY}:
            hung[(*stripes, int(np.sign(body.points[points, 0].mean())))] = body.hold[points[0]]
    new = shape()
    body.drop(old)
    first = len(body.points)
    body.add(new.points, [dict(hung[sheet]) if sheet else {"Head": 1.} for sheet in new.sheets],
             [[first + i for i in f] for f in new.faces], new.stripes, corner_normals(new.points, new.faces))


def shape():
    new = skin.Skin()
    seen = _front(new)
    front = skin.Front(new.points, seen)
    _back(new)
    _ball(new)
    with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "bishop_eyes.json"), encoding="utf-8") as file:
        drawn = json.load(file)
    eye, glint = (np.array(drawn[part]["middle"]) for part in ("eye", "glint"))
    skin.lay(new, front, CHEEK, CHEEK_MIDDLE, CHEEK_OUTLINE)
    skin.lay(new, front, EYE, eye, np.array(drawn["eye"]["points"]) * EYES)
    skin.lay(new, front, GLINT, eye + (glint - eye) * EYES, np.array(drawn["glint"]["points"]) * EYES)
    return new.finish()


def _stack(new, rings, bottom, top, front=0):
    """Rings of one height each, closed at both ends. Returns the faces of the first columns, as many as asked for."""
    n, rows = len(rings[0]), [[new.point(p) for p in ring] for ring in rings]
    seen = []
    for low, high in zip(rows, rows[1:]):
        for j in range(n):
            k = (j + 1) % n
            new.face((low[j], low[k], high[k], high[j]), BODY)
            if j < front:
                seen.append(new.faces[-1])
    for row, end in ((rows[0], bottom), (rows[-1], top)):
        middle = new.point(np.mean([new.points[i] for i in row], 0) if end is None else end)
        for j in range(n):
            new.face((row[j], row[(j + 1) % n], middle), BODY)
    return seen


def _front(new):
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
    return _stack(new, rings, None, None, columns)


def _back(new):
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
    _stack(new, rings, None, BACK_POINT)


def _ball(new):
    around = 2 * np.pi * np.arange(24) / 24
    rings = [BALL + BALL_ROUND * np.c_[np.sin(t) * np.cos(around), np.sin(t) * np.sin(around), np.full(24, -np.cos(t))]
             for t in np.radians((22, 40, 57, 74, 90, 106, 123, 140, 158))]
    _stack(new, rings, BALL - [0, 0, BALL_ROUND], BALL + [0, 0, BALL_ROUND])
