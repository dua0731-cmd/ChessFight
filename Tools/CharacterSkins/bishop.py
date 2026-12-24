"""The bishop, nearer to the first one that the game had (user, 2026-12-25: "전체적으로 첫 비숍이 더 비율이 좋아"), which was measured
at the present one's height.

Its head (chosen on 2026-12-24) is one round water drop that a slit parts in two, seen from the side. The back bulges as the front does,
both parts run up nearly straight into clear points, the ball is where it was. The slit comes down to the collar in one round line and
the drop is rounder at its lower end, both as on the first bishop. The eyes are the old ones, flat and a tenth larger; the cheeks are as
large as the first bishop's. Its body is new from the hem to the collar: the waist is longer than it was and shorter than the first
bishop's, the hem's lower edge is round, the collar is the first bishop's and a touch thinner. The mittens are as small as the first
bishop's. The arms and the mittens sit a little higher than they did, nearer to the collar. Its boots, the arms' thickness and every
place where they are joined stay.

This is the bishop that the user chose on 2026-12-25 ("아까 1번", picture 38), and may still change: two others are in instead.py."""
import json
import os

import numpy as np

import skin
from fbxbody import BODY, CHEEK, EYE, GLINT, LIMB
from normals import corner_normals, unit

LOWEST = .74                                         # the head's parts begin above this height, everything else below

# the turned body, from the hem's underside to the end of the collar inside the head: height, radius
TURNED = [
    (.1010, .1470), (.1030, .1980), (.1060, .2332), (.1103, .2558), (.1145, .2664), (.1185, .2720), (.1235, .2756), (.1290, .2769),
    (.1345, .2764), (.1410, .2737), (.1480, .2705), (.1565, .2661), (.1625, .2615), (.1665, .2553), (.1690, .2465), (.2074, .2310),
    (.2541, .2121), (.3009, .1932), (.3476, .1743), (.3943, .1554), (.4411, .1365), (.4878, .1176), (.5376, .0975), (.5400, .1026),
    (.5436, .1061), (.5482, .1084), (.5535, .1094), (.5597, .1094), (.5650, .1084), (.5696, .1061), (.5728, .1029), (.5750, .0980),
    (.5757, .0929), (.5879, .0926), (.6020, .0926), (.6161, .0926), (.6301, .0928), (.6431, .0941), (.6615, .0964), (.6695, .0996),
    (.6761, .1050), (.6809, .1120), (.6849, .1230), (.6890, .1420), (.6932, .1600), (.6981, .1730), (.7016, .1780), (.7054, .1806),
    (.7095, .1815), (.7139, .1806), (.7181, .1780), (.7227, .1735), (.7283, .1660), (.7349, .1560), (.7419, .1455), (.7502, .1342),
    (.7588, .1230), (.7700, .1090), (.7880, .0840)]

AROUND = 32
MITTEN = .1189                                       # how wide a mitten is
ARM = .0790, .2400, .2932                            # where an arm begins, where its cuff begins, and where the cuff ends in the mitten
RAISE = .0120                                        # how much higher the arms and the mittens sit than they did
SHOULDER = .0910                                     # where an arm's round end begins inside the body: the game turns the arm about this place
PALM = .0196                                         # how much thinner a mitten is than it was, from the palm to its middle

# the front part, bottom to point: height, half width, depth in front, where its flat back begins. Its skin is finer where the eyes lie:
# in the emotes they move over it, and where one dips in, a coarse skin would cut it off in teeth
FRONT = [
    (.750, .08634, .09021, .02620), (.762, .10666, .11077, .03660), (.780, .13045, .13525, .04880), (.791, .14204, .14712, .05488),
    (.802, .15194, .15721, .06000), (.815, .16228, .16775, .06493), (.828, .17112, .17676, .06880), (.843, .17983, .18570, .07219),
    (.858, .18692, .19296, .07450), (.875, .19302, .19906, .07597), (.892, .19750, .20337, .07640), (.910, .20112, .20664, .07601),
    (.928, .20320, .20820, .07480), (.946, .20348, .20770, .07283), (.964, .20222, .20566, .07030), (1.000, .19565, .19816, .06420),
    (1.040, .18175, .18473, .05720), (1.080, .16399, .16741, .05066), (1.122, .14454, .14944, .04381),
    (1.165, .12409, .13055, .03639), (1.208, .10179, .10946, .02830), (1.251, .07844, .08767, .02010),
    (1.294, .05354, .06341, .01142), (1.325, .03511, .04585, .00515), (1.345, .02300, .03450, .00110)]
# the back part: height, half width, its flat front, how far back it bulges
BACK = [
    (.7570, .08000, .03560, .07819), (.7760, .10600, .05000, .11057), (.7960, .12720, .06140, .13483), (.8200, .14600, .07130, .15613),
    (.8500, .16320, .07830, .17571), (.8850, .17620, .08130, .19037), (.9220, .18450, .08220, .19920), (.9600, .18680, .08280, .20100),
    (.9980, .18160, .08360, .19958), (1.0360, .16764, .08520, .19304), (1.0740, .14664, .08820, .18382), (1.1100, .12168, .09293, .17278),
    (1.1430, .09534, .09752, .16117), (1.1720, .07059, .10153, .14947), (1.1970, .04783, .10506, .13836), (1.2160, .02959, .10783, .12943),
    (1.2290, .01594, .11010, .12327), (1.2365, .00700, .11195, .11989)]
BACK_POINT = (0, .1140, 1.2405)
EDGE = .018                                          # how round the parts' rims are
EDGE_BELOW = .020, .006                              # and below, where the slit is narrow: the front part's and the back part's
BALL, BALL_ROUND = np.array([0, 0, 1.3895]), .0575
HEAD, HEAD_FROM = 1, .7293                           # how large the whole head is, and the height in the collar that it grows from
EYES = 1.1                                           # over the size they were drawn with (bishop_eyes.json)
CHEEK_MIDDLE, CHEEK_OUTLINE = (.1150, .8292), skin.oval(.0300, .0238, 45)


def shape(body, emote=False):
    mittens(body, emote)
    shoulders(body)
    turned(body)                                     # these two put their parts at the end every time, so that a second run
    head(body)                                       # writes the same file


def mittens(body, emote=False):
    """Makes the mittens smaller, draws the arms out to them and raises both. In the emotes the palms do not draw back, so that two hands
    that met still meet; there the arms curve a little towards the palms."""
    begin, cuff, end = ARM
    for points, stripes, faces in body.parts():
        p, x = body.points[points], np.abs(body.points[points, 0])
        if stripes == {LIMB} and p[:, 2].min() > .3:
            middle, size = (p.min(0) + p.max(0)) / 2, MITTEN / np.ptp(x)
            if abs(size - 1) > 1e-6:                                             # else it is done already
                body.points[points] = middle + (p - middle) * size + [0, -PALM * emote, RAISE]
        elif stripes == {BODY} and x.min() > .05 and end - x.max() > 1e-6:
            more = (end - x.max()) / (cuff - begin)
            drawn = x + more * (np.clip(x, begin, cuff) - begin)
            along = (drawn - begin) / (end - begin)
            side, place = np.sign(p[:, 0]), dict(zip(points.tolist(), range(len(points))))
            for i in faces:
                k = [place[q] for q in body.faces[i]]
                n = body.normals[i] / np.c_[np.where(x[k] < cuff, 1 + more, 1), np.ones((len(k), 2))]
                n[:, 0] += side[k] * n[:, 1] * emote * PALM * 6 * along[k] * (1 - along[k]) / (end - begin)
                body.normals[i] = unit(n)
            body.points[points, 0] = side * drawn
            body.points[points, 1] -= emote * PALM * along ** 2 * (3 - 2 * along)
            body.points[points, 2] += RAISE


def shoulders(body):
    """Ends the arms in half a ball inside the body, where they were cut off flat, so that a turned arm shows a round shoulder and not the
    edge of the cut, and brings the roots, which lead from the arms' ends on into the body, up into the balls. None of it is seen while the
    arms are held out."""
    begin = ARM[0]
    for side in (skin.LEFT, skin.RIGHT):
        flat = [(points, faces) for points, stripes, faces in body.parts()
                if stripes == {BODY} and abs((side * body.points[points, 0]).min() - begin) < .001]
        for points, faces in flat:                                               # none where it is done already
            x = side * body.points[points, 0]
            ring, after = (points[np.abs(x - place) < .0005] for place in (x.min(), np.unique(np.round(x, 3))[1]))
            _root(body, side, _middle(body.points[ring]))
            _ball_end(body, side, ring, after, [i for i in faces if np.isin(body.faces[i], ring).all()])


def _middle(p):
    return (p.min(0) + p.max(0)) / 2


def _root(body, side, end):
    """What of a root hangs on the arm goes along with it, up to the arm's raised end, and a little narrower there to stay inside the ball."""
    arm = ("Left" if side == skin.LEFT else "Right") + "Arm"
    for points, stripes, _ in body.parts():
        x = side * body.points[points, 0]
        if stripes == {BODY} and x.min() > 0 and abs(x.max() - ARM[0]) < .001:
            tip = points[x > x.max() - .0005]
            middle = _middle(body.points[tip])
            body.points[points, 2] += (end - middle)[2] * np.array([body.hold[i].get(arm, 0) for i in points])
            middle = _middle(body.points[tip])
            body.points[tip] = middle + (body.points[tip] - middle) * .8


def _ball_end(body, side, ring, after, cut):
    """Half a ball instead of the flat cut: ring and after are the arm's first two rings of points, cut the faces that closed it."""
    def wide(points):
        p = body.points[points][:, 1:]
        return np.linalg.norm(p - p.mean(0), axis=1).mean()

    middle = _middle(body.points[ring])
    spokes = body.points[ring] - middle
    order = np.argsort(np.arctan2(spokes[:, 2], side * spokes[:, 1]))
    ring, spokes, n = ring[order], spokes[order] * [0, 1, 1], len(ring)
    far = (SHOULDER - ARM[0]) / (np.abs(body.points[after, 0]).mean() - ARM[0])
    size = wide(ring) + (wide(after) - wide(ring)) * far
    spokes *= size / wide(ring)
    middle[0] = side * SHOULDER
    body.points[ring] = middle + spokes
    more = [middle + spokes * np.cos(turn) - [side * size * np.sin(turn), 0, 0] for turn in np.radians((30, 60))]
    first, total = len(body.points), len(body.points) + 2 * n
    rows = [ring.tolist(), list(range(first, first + n)), list(range(first + n, total))]
    faces = [(a[(i + 1) % n], a[i], b[i], b[(i + 1) % n]) for a, b in zip(rows, rows[1:]) for i in range(n)]
    faces += [(rows[-1][(i + 1) % n], rows[-1][i], total) for i in range(n)]
    hold = body.hold[ring[0]]
    body.drop(cut)                                                               # every point of theirs is on the arm as well
    begin = len(body.faces)
    body.add(np.vstack([*more, middle - [side * size, 0, 0]]), [dict(hold) for _ in range(2 * n + 1)], faces, [BODY] * len(faces),
             [np.zeros((len(f), 3)) for f in faces])
    touched = [i for i, f in enumerate(body.faces) if i >= begin or np.isin(f, ring).any()]
    for i, normals in zip(touched, corner_normals(body.points, [body.faces[i] for i in touched])):
        for k, point in enumerate(body.faces[i]):
            if i >= begin or point in ring:                                      # on the arm itself, only where it meets the ball
                body.normals[i][k] = normals[k]


def turned(body):
    """Puts the new body in the old one's place, from the hem to the collar. It hangs on the bones as the old one did at every height."""
    (old, faces), = [(points, faces) for points, stripes, faces in body.parts() if stripes == {BODY} and body.points[points, 2].min() < .3]
    level = np.round(body.points[old, 2], 4)
    heights, bones = np.unique(level), sorted({bone for i in old for bone in body.hold[i]})
    shares = [[np.mean([body.hold[i].get(bone, 0) for i in old[level == z]]) for z in heights] for bone in bones]
    way, new = 2 * np.pi * (np.arange(AROUND) + .5) / AROUND, skin.Skin()
    _stack(new, [np.c_[r * np.sin(way), -r * np.cos(way), np.full(AROUND, z)] for z, r in TURNED], None, None)
    new.finish()
    body.drop(faces)
    first = len(body.points)
    body.add(new.points, [{bone: np.interp(p[2], heights, share) for bone, share in zip(bones, shares)} for p in new.points],
             [[first + i for i in f] for f in new.faces], new.stripes, corner_normals(new.points, new.faces))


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
    new, neck = _drop(), np.array([0, 0, HEAD_FROM])
    new.points = neck + (new.points - neck) * HEAD
    body.drop(old)
    first = len(body.points)
    body.add(new.points, [dict(hung[sheet]) if sheet else {"Head": 1.} for sheet in new.sheets],
             [[first + i for i in f] for f in new.faces], new.stripes, corner_normals(new.points, new.faces))


def _drop():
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


def _edge(z, below):
    return below + (EDGE - below) * np.clip((z - .94) / .14, 0, 1)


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
    ways, across, rings = np.r_[np.linspace(-1, -.4, 10), np.linspace(-.4, .4, 25)[1:-1], np.linspace(.4, 1, 10)], 8, []
    for z, wide, deep, flat in FRONT:
        edge = min(_edge(z, EDGE_BELOW[0]), .30 * wide)
        end = np.pi / 2 + np.arcsin(np.clip((flat - edge) / deep, -1, 1))        # where the skin goes over into the rim
        out = [(wide * np.sin(a), -deep * np.cos(a)) for a in ways * end]
        x = wide * np.sin(end) - edge * .95
        rim = [(x + edge * .95 * np.cos(q), flat - edge + edge * np.sin(q)) for q in np.radians((22.5, 45, 67.5, 90))]
        hollow = .030 * np.clip((z - .93) / .10, 0, 1) * np.clip((1.33 - z) / .14, 0, 1)
        inner = [(x * u, flat - hollow * (1 - abs(u) ** 2.2)) for u in np.linspace(1, -1, across + 1)[1:-1]]
        rings.append([(x, y, z) for x, y in out + rim + inner + [(-x, y) for x, y in rim[::-1]]])
    return _stack(new, rings, None, None, len(ways) - 1)


def _back(new):
    """The drop's own round back, behind the slit. Its front is a little hollow above; below, where the slit is narrow, it bulges
    against the other part, so that nobody looks through."""
    columns, across, rings = 24, 6, []
    for z, wide, flat, deep in BACK:
        edge = min(_edge(z, EDGE_BELOW[1]), .42 * wide, .34 * (deep - flat))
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
        rim = [(-(x + edge * np.cos(q)), y + edge * np.sin(q)) for q in np.linspace(way, -np.pi / 2, 7)[1:]]
        hollow = .012 * (np.clip((z - .97) / .06, 0, 1) * np.clip((1.2 - z) / .08, 0, 1) - np.clip((1.0 - z) / .05, 0, 1))
        inner = [(-x * u, y - edge + hollow * (1 - abs(u) ** 2.2)) for u in np.linspace(1, -1, across + 1)[1:-1]]
        rings.append([(x, y, z) for x, y in out + rim + inner + [(-x, y) for x, y in rim[::-1]]])
    _stack(new, rings, None, BACK_POINT)


def _ball(new):
    around = 2 * np.pi * np.arange(24) / 24
    rings = [BALL + BALL_ROUND * np.c_[np.sin(t) * np.cos(around), np.sin(t) * np.sin(around), np.full(24, -np.cos(t))]
             for t in np.radians((22, 40, 57, 74, 90, 106, 123, 140, 158))]
    _stack(new, rings, BALL - [0, 0, BALL_ROUND], BALL + [0, 0, BALL_ROUND])
