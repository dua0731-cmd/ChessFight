"""The bishop, nearer to the first one that the game had (user, 2026-12-25: "전체적으로 첫 비숍이 더 비율이 좋아"), which was measured
at the present one's height.

Its head (chosen on 2026-12-24) is one round water drop that a slit parts in two, seen from the side. The back bulges as the front does,
both parts run up nearly straight into clear points, the ball is where it was. The slit comes down to the collar in one round line and
the drop is rounder at its lower end, both as on the first bishop. The eyes are the old ones, flat and a tenth larger; the cheeks are as
large as the first bishop's. Its body is new from the hem to the collar, in the first bishop's proportions and a shade slimmer: a low
round hem, a longer waist than it had, a thin collar that is flat underneath. The arms are straight and come out right under the collar
and the mittens are as small, both as on the first bishop. The mittens' height stays, for the swords are held there, and so do the
boots."""
import json
import os

import numpy as np

import skin
from fbxbody import BODY, CHEEK, EYE, GLINT, LIMB
from normals import corner_normals

LOWEST = .74                                         # the head's parts begin above this height, everything else below

# the turned body, from the hem's underside to the end of the collar inside the head: height, radius. Where it turns by more than 30
# degrees from one step to the next, the game shows an edge
TURNED = [
    (.0910, .1440), (.0930, .1950), (.0960, .2300), (.1003, .2520), (.1045, .2625), (.1085, .2680), (.1135, .2716), (.1190, .2730),
    (.1245, .2723), (.1310, .2698), (.1380, .2665), (.1455, .2625), (.1510, .2582), (.1550, .2520), (.1572, .2430), (.2010, .2258),
    (.2480, .2073), (.2950, .1888), (.3420, .1704), (.3890, .1519), (.4360, .1334), (.4830, .1150), (.5376, .0935), (.5400, .0986),
    (.5436, .1022), (.5482, .1045), (.5535, .1055), (.5597, .1055), (.5650, .1045), (.5696, .1022), (.5728, .0989), (.5750, .0940),
    (.5757, .0890), (.5879, .0885), (.6010, .0885), (.6140, .0885), (.6270, .0885), (.6400, .0885), (.6530, .0886), (.6650, .0888),
    (.6745, .0894), (.6777, .0905), (.6799, .0929), (.6814, .0968), (.6829, .1030), (.6866, .1180), (.6906, .1340), (.6945, .1500),
    (.6985, .1660), (.7008, .1725), (.7035, .1768), (.7068, .1793), (.7098, .1801), (.7128, .1799), (.7157, .1785), (.7185, .1757),
    (.7265, .1648), (.7350, .1532), (.7435, .1415), (.7520, .1299), (.7600, .1190), (.7700, .1030), (.7880, .0790)]

AROUND = 32
MITTEN = .1189                                       # how wide a mitten is
ARM = .0790, .2400, .2932                            # where an arm begins, where its cuff begins, and where the cuff ends in the mitten
THICK = .0375, .0430                                 # how thick an arm is from its middle, where it begins and at its cuff
RISE = .0120                                         # how much higher than the mitten it begins, right under the collar
INSIDE = (.0620, .4), (.0450, 0.)                    # an arm goes on into the body: as far as this, and how much of it turns with the arm
PALM = .0196                                         # how much thinner a mitten is than it was, from the palm to its middle

# the front part, bottom to point: height, half width, depth in front, where its flat back begins
FRONT = [
    (.750, .08634, .09021, .02620), (.762, .10666, .11077, .03660), (.780, .13045, .13525, .04880), (.802, .15194, .15721, .06000),
    (.828, .17112, .17676, .06880), (.858, .18692, .19296, .07450), (.892, .19750, .20337, .07640), (.928, .20320, .20820, .07480),
    (.964, .20222, .20566, .07030), (1.000, .19565, .19816, .06420), (1.040, .18175, .18473, .05720), (1.080, .16399, .16741, .05066),
    (1.122, .14454, .14944, .04381), (1.165, .12409, .13055, .03639), (1.208, .10179, .10946, .02830), (1.251, .07844, .08767, .02010),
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
EYES = 1.1                                           # over the size they were drawn with (bishop_eyes.json)
CHEEK_MIDDLE, CHEEK_OUTLINE = (.1150, .8292), skin.oval(.0300, .0238, 45)


def shape(body, emote=False):
    held = holds(body)
    mittens(body, emote)
    arms(body, held, emote)
    turned(body, held)
    head(body)


def trunk(body):
    """The points and the faces of the body between the hem and the collar."""
    part, = [(points, faces) for points, stripes, faces in body.parts() if stripes == {BODY} and body.points[points, 2].min() < .3]
    return part


def holds(body):
    """How the body hangs on the bones: a function of the height."""
    points, _ = trunk(body)
    level = np.round(body.points[points, 2], 4)
    heights, bones = np.unique(level), sorted({bone for i in points for bone in body.hold[i]})
    shares = [[np.mean([body.hold[i].get(bone, 0) for i in points[level == z]]) for z in heights] for bone in bones]
    return lambda z: {bone: np.interp(z, heights, share) for bone, share in zip(bones, shares)}


def turned(body, held):
    """Puts the new body in the old one's place, from the hem to the collar. It hangs on the bones as the old one did at every height."""
    way, new = 2 * np.pi * (np.arange(AROUND) + .5) / AROUND, skin.Skin()
    _stack(new, [np.c_[r * np.sin(way), -r * np.cos(way), np.full(AROUND, z)] for z, r in TURNED], None, None)
    new.finish()
    body.drop(trunk(body)[1])
    first = len(body.points)
    body.add(new.points, [held(p[2]) for p in new.points], [[first + i for i in f] for f in new.faces], new.stripes,
             corner_normals(new.points, new.faces))


def mittens(body, emote=False):
    """Makes the mittens smaller about their own middles, by which the swords are held. In the emotes the palms stay where they were
    instead, so that two hands that met still meet."""
    for points, stripes, _ in body.parts():
        p = body.points[points]
        if stripes == {LIMB} and p[:, 2].min() > .3:
            middle, size = (p.min(0) + p.max(0)) / 2, MITTEN / np.ptp(p[:, 0])
            if abs(size - 1) > 1e-6:                                             # else it is done already
                body.points[points] = middle + (p - middle) * size - [0, PALM * emote, 0]


def arms(body, held, emote=False):
    """Draws the arms out to the smaller mittens, brings them up under the collar and lets them begin inside the body, where they hang
    on it, so that a turned arm bends there. The shoulders that the game turns them about stay where they were (PieceModelBaker keeps
    a piece's), and with them the mittens and the swords in them. In the emotes the arms curve a little towards the palms."""
    begin, cuff, end = ARM
    found = [(points, faces) for points, stripes, faces in body.parts()
             if stripes == {BODY} and np.abs(body.points[points, 0]).min() > begin - .001]
    caps, ends = [], []                                                          # none is found where it is done already
    for points, faces in found:
        p, x = body.points[points], np.abs(body.points[points, 0])
        middle = (p[:, 1:].min(0) + p[:, 1:].max(0)) / 2
        rings = np.unique(np.round(x[x < cuff + .018], 3))                       # as far as the cuff's first one
        thick = np.array([np.ptp(p[np.abs(x - ring) < .001, 2]) / 2 for ring in rings])
        wider = np.interp(x, rings, np.interp(thick, (thick[0], thick[-1]), THICK) / thick)
        far = np.clip((x - begin) / (cuff - begin), 0, 1)
        out = x + (end - x.max()) * far
        along = (out - begin) / (end - begin)
        body.points[points] = np.c_[np.sign(p[:, 0]) * out, middle + (p[:, 1:] - middle) * wider[:, None]
                                    + np.c_[-emote * PALM * along ** 2 * (3 - 2 * along), RISE * (1 - far)]]
        ends.append(points[x < begin + .001])
        caps += [i for i in faces if np.isin(body.faces[i], ends[-1]).all()]
    if found:
        body.drop(caps)                                                          # every point of theirs is on the arm as well
    for ring in ends:
        _further_in(body, ring, held)
        own, = [faces for points, _, faces in body.parts() if ring[0] in points]
        for i, normals in zip(own, corner_normals(body.points, [body.faces[i] for i in own])):
            body.normals[i] = normals


def _further_in(body, ring, held):
    """Leads an arm's inner end on into the body, from the ring that it ended with, and closes it there."""
    side, middle = np.sign(body.points[ring[0], 0]), body.points[ring].mean(0)
    around = (body.points[ring] - middle) * [0, side, 1]
    ring = ring[np.argsort(np.arctan2(around[:, 2], around[:, 1]))]
    arm, = [bone for bone in body.hold[ring[0]] if bone.endswith("Arm")]
    rows, points, hold, n = [ring.tolist()], [], [], len(ring)
    for x, share in INSIDE:
        rows.append([len(body.points) + len(points) + i for i in range(n)])
        share *= body.hold[ring[0]][arm]
        for _, y, z in body.points[ring]:
            points.append((side * x, y, z))
            hold.append({**{bone: part * (1 - share) for bone, part in held(z).items()}, arm: share})
    points.append((side * x, *middle[1:]))
    hold.append(held(middle[2]))
    faces = [(a[(i + 1) % n], a[i], b[i], b[(i + 1) % n]) for a, b in zip(rows, rows[1:]) for i in range(n)]
    faces += [(rows[-1][(i + 1) % n], rows[-1][i], len(body.points) + len(points) - 1) for i in range(n)]
    body.add(points, hold, faces, [BODY] * len(faces), [np.zeros((len(f), 3)) for f in faces])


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
    new = _drop()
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
    columns, across, rings = 30, 8, []
    for z, wide, deep, flat in FRONT:
        edge = min(_edge(z, EDGE_BELOW[0]), .30 * wide)
        end = np.pi / 2 + np.arcsin(np.clip((flat - edge) / deep, -1, 1))        # where the skin goes over into the rim
        out = [(wide * np.sin(a), -deep * np.cos(a)) for a in np.linspace(-end, end, columns + 1)]
        x = wide * np.sin(end) - edge * .95
        rim = [(x + edge * .95 * np.cos(q), flat - edge + edge * np.sin(q)) for q in np.radians((22.5, 45, 67.5, 90))]
        hollow = .030 * np.clip((z - .93) / .10, 0, 1) * np.clip((1.33 - z) / .14, 0, 1)
        inner = [(x * u, flat - hollow * (1 - abs(u) ** 2.2)) for u in np.linspace(1, -1, across + 1)[1:-1]]
        rings.append([(x, y, z) for x, y in out + rim + inner + [(-x, y) for x, y in rim[::-1]]])
    return _stack(new, rings, None, None, columns)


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
