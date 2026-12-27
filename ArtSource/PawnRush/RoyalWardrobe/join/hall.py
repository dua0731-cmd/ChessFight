"""The hall as a room: the walls' wardrobes and pillars, the balcony, the ink-blue upper storey with its arches, the cream vault, the floor. The generated pieces
(kit.py) stand where the concept art has them; the straight joinery between them is made by rule (shapes.py). The grey box (RoyalWardrobeBuilder.Hall.cs) says
where everything stands and how far it may come out.

MODELS holds a maker for every model: one mesh that the game puts in many places (RoyalWardrobeDressing.cs). made(name, which) gives it as [(material, soup)],
which: near or far. Frame of a wall's model: x to the right of whoever looks at the wall, y up from the hall's floor, z out of the wall's face into the hall.
The clothes hang in niches behind that face; behind the niches the room has an outer skin (skin).
"""

import math

import atlas as A
import kit as K
import numpy as np
from shapes import METRES, about, arc, arch, ball, band, board, caps, far, fine, flat, gateway, joined, level, moved, near, ogee, put, quads, rod, run, side, spun, total, tube, turned, wall

import soup as S

# ---- the grey box's own numbers (RoyalWardrobeRules.Hall.cs, RoyalWardrobeBuilder.Hall.cs)
PITCH, PIER = 9.314, 1.5  # from pier to pier; a pier's width
BALCONY, EDGE = 16.8, 1.3  # the balcony's floor, how far it comes out
CORNICE, COVE_Y, COVE_OUT, COVE_R, CEILING = 24.8, 26.4, 0.9, 3.6, 30.0
# ---- the concept's heights
PLINTH, COUNTER, SHELF, BEAM = 0.95, 5.3, 10.2, 14.95
RAILS = (9.5, 14.4)  # the two rails the clothes hang on
BACK, SKIN = -1.45, -1.7  # the niches' back, the outer skin
HALF, CROWN = 2.6, 24.0  # half of an arch's width, its top
SPRING = CROWN - HALF
FALL = 3.88  # kit.TALL: from a garment's foot up to its rail

MODELS = {}
LAMPS = {}  # model: where its picture lamps shine from, (x, y, z, how long): the preview and the game put their lights there
NICHES = {}  # model: where a light without a lamp to be seen burns over what hangs in an arch, (x, y, z)
_lamps, _niches, lacking = [], [], set()


def model(f):
    MODELS[f.__name__] = f
    return f


def use(piece, which=None, at=(0, 0, 0), size=1.0, flip=False, turn=0.0):
    """[(material, soup)] of a piece's copy: flipped left for right, scaled, turned about y (degrees; its front toward +x at 90), moved; [] when it is not made yet"""
    if not A.there(piece):
        lacking.add(piece)
        return []
    m, s = A.use(piece, which or ("near" if near() else "far"))
    return [(m, moved(s, at, size, flip, turn))]


def lit(piece, at=(0, 0, 0), size=1.0, flip=False, turn=0.0):
    """a piece with candles, a small flame on each of them; a flame's UV says how thick its candle is (whole millimetres) and which one it is (the rest), and how high
    up it a point lies (RoyalWardrobeFlame.shader)"""
    out = [(m + A.LIT, s) for m, s in use(piece)]
    if out:
        for i, (x, y, z, r) in enumerate(K.candles(piece)):
            for m, s in turned([(0, 0), (0.62 * r, 0.45 * r), (0.8 * r, 1.2 * r), (0.5 * r, 2.5 * r), (0, 4.4 * r)], "flame", (x, y - 0.1 * r, z), fine(8, 4)):
                up = (s.P[..., 1] - y + 0.1 * r) / (4.4 * r)
                out.append((m, S.Soup(s.P, s.N, np.stack([np.full_like(up, round(1000 * r * size) + 0.05 + 0.9 * (i * 0.618 % 1)), up], -1))))
    return put(out, at, size, flip, turn)


def bar(profile, x0, x1, tile):
    """a moulding with its two ends closed; its profile is a closed line"""
    return run(profile, x0, x1, tile, loop=True) + caps(profile, x0, tile, -1) + caps(profile, x1, tile, 1)


# ---------------------------------------------------------------- the lower storey: cupboards, the wardrobe over them


def base(h):
    """the cupboards from floor to counter, 2 h wide: plinth, doors in pairs, the counter's moulding"""
    n = 4 if h > 3.25 else 3
    wide = 2 * h / n
    out = bar([(-0.2, 0), (0.24, 0), (0.24, 0.55)] + arc(0.22, 0.63, 0.08, -80, 80) + [(0.2, 0.72)] + ogee((0.2, 0.72), (-0.02, 0.95)) + [(-0.2, 0.95)], -h, h, "walnut")
    out += [("ink", wall(-h, h, PLINTH, 4.75, -0.14, "ink"))] + cheeks(h, 0, COUNTER, -0.14)
    for i in range(n):
        out += use("door", at=((i - (n - 1) / 2) * wide, PLINTH, -0.1), size=(wide * 0.985 / 1.93, (4.72 - PLINTH) / 3.72, 1), flip=i % 2 == 1)
    out += bar(
        [(-0.2, 4.7), (0.02, 4.7)] + ogee((0.02, 4.74), (0.17, 4.92)) + arc(0.18, 4.99, 0.07, -80, 80) + [(0.26, 5.07), (0.27, 5.22)] + arc(0.21, 5.24, 0.06, 0, 90) + [(-0.2, COUNTER)], -h, h, "walnut"
    )
    return out + [("walnut", level(-h, h, BACK, -0.19, COUNTER, "walnut"))]


def cheeks(h, y0, y1, front, tile="ink"):
    """a bay's two outer sides: beside a pillar in its recess (pier) they are seen"""
    return [(tile, joined([side(-h, -0.66, front, y0, y1, tile, -1, True), side(h, -0.66, front, y0, y1, tile, 1, True)]))]


def carcass(h, y0=COUNTER, y1=BEAM + 0.1, back="ink"):
    """the open wardrobe over the counter: its back, its two sides, its ceiling"""
    out = [(back, wall(-h, h, y0, y1, BACK, back)), ("walnut", level(-h, h, BACK, 0.0, y1, "walnut", up=False))] + cheeks(h, y0, y1, -0.04, "walnut")
    return out + board(-h, -h + 0.2, y0, y1, BACK, -0.04, "walnut", 0.03, True, "bldu") + board(h - 0.2, h, y0, y1, BACK, -0.04, "walnut", 0.03, True, "brdu")


def shelf(x0, x1, y, thick=0.36, front=-0.05, tile="walnut"):
    """a board through the niche, its upper face at y, with a rounded nose"""
    r = min(0.07, thick / 3)
    nose = [(front - r, y - thick)] + arc(front - r, y - thick + r, r, -90, 0, 4) + arc(front - r, y - r, r, 0, 90, 4)
    return run([(BACK, y - thick)] + nose + [(BACK, y)], x0, x1, tile)


def panels(x0, x1, y0, y1, n, z=BACK):
    """raised fields on a niche's back"""
    w = (x1 - x0) / n
    out = []
    for i in range(n):
        out += board(x0 + i * w + 0.28, x0 + (i + 1) * w - 0.28, y0 + 0.32, y1 - 0.32, z, z + 0.06, "ink", 0.05)
    return out if near() else []


def rail(x0, x1, y, z=-0.62):
    """a brass rail with a round plate at either end"""
    out = rod((x0, y, z), (x1, y, z), 0.075, "brass")
    if near():
        for x, s in ((x0, 1), (x1, -1)):
            out += rod((x, y, z), (x + s * 0.09, y, z), 0.19, "brass", 16, ends=True)
    return out


def lamp(x, y, long=1.7, z=-0.21):
    """a brass picture lamp under a board at the height y, its glass aglow"""
    a, b = x - long / 2, x + long / 2
    _lamps.append((round(x, 3), round(y - 0.2, 3), round(z, 3), long))
    if not near():
        return [("glow", wall(a, b, y - 0.2, y - 0.08, z + 0.05, "glow"))]
    shade = [(z - 0.1, y - 0.21)] + arc(z, y - 0.12, 0.12, -40, 130, 8) + [(z - 0.1, y - 0.03)]
    out = run(shade, a, b, "brass") + run(shade[::-1], a, b, "brass") + rod((x, y - 0.05, z - 0.05), (x, y + 0.02, z - 0.05), 0.04, "brass", 8)
    for q, s in ((a, -1), (b, 1)):
        out += rod((q - s * 0.03, y - 0.12, z), (q, y - 0.12, z), 0.125, "brass", 14, ends=True)
    return out + rod((a + 0.04, y - 0.15, z - 0.02), (b - 0.04, y - 0.15, z - 0.02), 0.055, "glow", 8)


def wardrobe(span):
    """cupboards, and over them two rows for clothes: the wall's plain bay"""
    h = span / 2
    out = base(h) + carcass(h) + shelf(-h + 0.19, h - 0.19, SHELF)
    for (y0, y1), y in zip(((COUNTER, SHELF - 0.36), (SHELF, BEAM)), RAILS):
        out += panels(-h, h, y0, y1, 3) + rail(-h + 0.2, h - 0.2, y)
        for s in (-1, 1):
            out += lamp(s * h / 2, y1)
    return out


def shelved(span):
    """the same with two rows of shelves for hats and boxes instead of the upper rail"""
    h = span / 2
    out = base(h) + carcass(h) + shelf(-h + 0.19, h - 0.19, SHELF) + shelf(-h + 0.19, h - 0.19, 12.55, 0.24, -0.12)
    out += panels(-h, h, COUNTER, SHELF - 0.36, 3) + rail(-h + 0.2, h - 0.2, RAILS[0])
    for y in (SHELF - 0.36, 12.31, BEAM):
        for s in (-1, 1):
            out += lamp(s * h / 2, y, z=-0.28 if y == 12.31 else -0.21)
    return out


def alcove(span):
    """ink-blue doors left and right, a small lit niche between them, over it a deep arched alcove with a drawn cream curtain: the walls beside the chests"""
    h, a, spring = span / 2, 1.72, 12.75
    out = base(h) + [("walnut", level(-h, h, BACK, 0.0, BEAM + 0.1, "walnut", up=False))]
    small = [(-1.72, 6.05), (1.72, 6.05), (1.72, 8.75), (-1.72, 8.75)]
    big = arch(a, SHELF + 0.05, spring)
    out += flat([(-h, COUNTER), (h, COUNTER), (h, BEAM + 0.1), (-h, BEAM + 0.1)], [small, big], -0.06, 0.4, "ink", 0.04, bare=edge(h)) + cheeks(h, COUNTER, BEAM + 0.1, -0.06)
    for s in (-1, 1):  # two doors over each other on either side
        for y0, y1 in ((COUNTER + 0.12, SHELF - 0.42), (SHELF + 0.12, BEAM - 0.12)):
            wide = h - a - 0.42
            out += use("door", at=(s * (a + 0.24 + wide / 2), y0, -0.03), size=(wide / 1.93, (y1 - y0) / 3.72, 1), flip=s > 0)
    ledge = [(-0.2, SHELF - 0.36), (0.02, SHELF - 0.34)] + ogee((0.03, SHELF - 0.32), (0.14, SHELF - 0.18)) + arc(0.13, SHELF - 0.08, 0.07, -60, 90) + [(-0.2, SHELF)]
    out += bar(ledge, -h, h, "walnut")
    # the small niche: frame, box, lamp
    out += frame([(x * 0.99, y + (0.015 if y < 7 else -0.015)) for x, y in small], 0.17, 0.03, "walnut")  # a little narrower than the hole, so that it covers its edge
    out += box(-1.72, 1.72, 6.05, 8.75, BACK, -0.44, "ink", "walnut") + lamp(0, 8.75, 1.5, -0.3)
    # the alcove: frame, back, curtain rail
    out += flat(band(a - 0.015, a + 0.2, SHELF, spring), [], 0.04, 0.16, "walnut", 0.05)
    out += box(-a - 0.02, a + 0.02, SHELF, spring + a, BACK, -0.44, "ink", "walnut")
    return out + rail(-a + 0.02, a - 0.02, 14.0, -0.86)


def edge(h):
    """for flat's `bare`: the edges of a wall at its two ends, its foot and its head"""
    end = lambda p: abs(abs(p[0]) - h) < 1e-6  # noqa: E731
    return lambda p, q: (end(p) and end(q)) or (abs(p[1] - q[1]) < 1e-6 and (end(p) or end(q)))


def frame(ring, wide, z, tile, deep=0.14):
    """a flat border round a rectangular opening"""
    (x0, y0), (x1, y1) = ring[0], ring[2]
    k = wide
    return flat([(x0 - k, y0 - k), (x1 + k, y0 - k), (x1 + k, y1 + k), (x0 - k, y1 + k)], [ring], z, deep, tile, 0.04)


def box(x0, x1, y0, y1, z0, z1, back, sides):
    """the inside of a recess: its back, two sides, floor and ceiling"""
    return [
        (back, wall(x0, x1, y0, y1, z0, back)),
        (sides, joined([side(x0, z0, z1, y0, y1, sides, 1, True), side(x1, z0, z1, y0, y1, sides, -1, True), level(x0, x1, z0, z1, y0, sides), level(x0, x1, z0, z1, y1, sides, up=False)])),
    ]


SPANS = {"wide": 7.814, "corner": 7.064, "step": 6.0, "north": 5.625}
for _n, _w in SPANS.items():
    MODELS["bay_" + _n] = lambda w=_w: wardrobe(w)
    MODELS["bay_%s_hats" % _n] = lambda w=_w: shelved(w)
MODELS["bay_wide_alcove"] = lambda: alcove(SPANS["wide"])

# ---------------------------------------------------------------- what hangs and stands in the wardrobes, by turns: a row from the left to the right
# a name: a garment on the rail; "linen", "boxes": a stack on the shelf below

LOW = [
    ("uniform", "robe", "robe_plum", "coat"),
    ("tabard", "cloak", "robe", "boxes"),
    ("robe_plum", "coat", "gown", "uniform"),
    ("linen", "coat", "tabard", "uniform"),
    ("mantle", "robe", "cloak", "robe_plum"),
    ("gown", "uniform", "linen", "coat"),
]
HIGH = [
    ("robe_plum", "coat", "uniform", "robe"),
    ("gown", "uniform", "robe", "robe_plum"),
    ("cloak", "tabard", "coat", "linen"),
    ("robe", "mantle", "uniform", "cloak"),
]
LOW_NARROW = [("uniform", "robe", "boxes"), ("coat", "robe_plum", "tabard")]
HIGH_NARROW = [("robe", "cloak", "uniform"), ("gown", "coat", "linen")]
#        what stands on the upper shelf, what on the lower one
HATS = [
    (("linen", "boxes", "linen"), ("boxes", "linen", "linen")),
    (("boxes", "linen", "linen"), ("linen", "linen", "boxes")),
    (("linen", "linen", "boxes"), ("boxes", "boxes", "linen")),
    (("boxes", "boxes", "linen"), ("linen", "boxes", "linen")),
]
HATS_NARROW = [(("linen", "boxes"), ("boxes", "linen")), (("boxes", "linen"), ("linen", "linen"))]
STAND = {"linen": dict(size=1.0, z=-0.72), "boxes": dict(size=0.92, z=-0.66)}  # what stands on a shelf


def stack(name, x, y, tall=9.0, i=0):
    """something on a shelf, not higher than `tall`"""
    k = STAND[name]
    high = {"linen": 1.0, "boxes": 1.75}[name]
    size = min(k["size"], tall / high)
    return use(name, at=(x, y, k["z"]), size=(size, size, min(size, 0.72)), flip=i % 2 == 1)


def hanging(names, y, span):
    out, n = [], len(names)
    for i, name in enumerate(names):
        x = (i + 0.5 - n / 2) * (span - 0.35) / n
        if name in STAND:
            out += stack(name, x, y - {RAILS[0]: RAILS[0] - COUNTER, RAILS[1]: RAILS[1] - SHELF}[y], 1.8, i)
            if name == "linen":
                out += stack(name, x, y - {RAILS[0]: RAILS[0] - COUNTER, RAILS[1]: RAILS[1] - SHELF}[y] + 1.0, 1.8, i + 1)
        else:
            out += use(name, at=(x, y - FALL, -0.62))
    return out


def on_shelves(upper, lower, span):
    out = []
    for names, y, room in ((upper, 12.55, 2.0), (lower, SHELF, 1.95)):
        for i, name in enumerate(names):
            out += stack(name, (i + 0.5 - len(names) / 2) * (span - 0.4) / len(names), y, room, i)
    return out


def in_alcove(i):
    """a garment in the arched alcove, the cream curtain drawn to one side of it, two or three hat boxes in the small niche"""
    name = ("uniform", "coat", "robe_plum", "cloak")[i]
    out = use(name, at=(0.42 * (-1) ** i, 14.0 - FALL * 0.93, -0.86), size=0.93)
    out += use("drape", at=(0, SHELF, -0.55), flip=i % 2 == 0)
    for k, x in enumerate((-0.95, 0.0, 0.95)):
        out += stack(("boxes", "linen", "boxes")[(k + i) % 3], x, 6.05, 1.5, k)
    _niches.append((0, 14.05, -0.5))
    return out


for _i, _n in enumerate(LOW):
    MODELS["low_%d" % (_i + 1)] = lambda n=_n: hanging(n, RAILS[0], 7.814)
for _i, _n in enumerate(LOW_NARROW):
    MODELS["low_narrow_%d" % (_i + 1)] = lambda n=_n: hanging(n, RAILS[0], 5.7)
for _i, _n in enumerate(HIGH):
    MODELS["high_%d" % (_i + 1)] = lambda n=_n: hanging(n, RAILS[1], 7.814)
for _i, _n in enumerate(HIGH_NARROW):
    MODELS["high_narrow_%d" % (_i + 1)] = lambda n=_n: hanging(n, RAILS[1], 5.7)
for _i, (_a, _b) in enumerate(HATS):
    MODELS["hats_%d" % (_i + 1)] = lambda a=_a, b=_b: on_shelves(a, b, 7.814)
for _i, (_a, _b) in enumerate(HATS_NARROW):
    MODELS["hats_narrow_%d" % (_i + 1)] = lambda a=_a, b=_b: on_shelves(a, b, 5.7)
for _i in range(4):
    MODELS["alcove_%d" % (_i + 1)] = lambda i=_i: in_alcove(i)


# ---------------------------------------------------------------- between two wardrobes


def pier(axis):
    """a turned pillar before an ink-blue board; axis: how far the pillar's middle lies before the wall's face (its half thickness is .75)"""
    h = PIER / 2 + 0.06
    out = board(-h, h, 0, BEAM + 0.1, axis - 0.2, axis + 0.01, "ink", 0.0, True, "blrdu")
    return out + use("pillar", at=(0, 0, axis))


MODELS["pier_35"] = lambda: pier(-0.41)
MODELS["pier_9"] = lambda: pier(-0.03)


@model
def strip():
    """beside the terraces, where pawns walk along the wall: a flat blue pilaster"""
    h = PIER / 2 + 0.02
    out = board(-h, h, 0, BEAM + 0.1, -0.2, 0.0, "ink", 0.0, True, "blrdu")
    out += board(-0.55, 0.55, PLINTH, BEAM - 0.6, 0.0, 0.07, "ink", 0.05, True) + board(-0.36, 0.36, PLINTH + 0.25, BEAM - 0.85, 0.05, 0.11, "ink", 0.04, True)
    out += skirting(-h, h)
    return out + board(-0.62, 0.62, BEAM - 0.55, BEAM - 0.25, 0.0, 0.12, "ink", 0.04) + board(-0.6, 0.6, BEAM - 0.66, BEAM - 0.57, 0.0, 0.1, "brass", 0.02)


def skirting(x0, x1):
    return run([(0.11, 0), (0.11, 0.6)] + ogee((0.11, 0.62), (0.02, 0.92)) + [(0.0, PLINTH)], x0, x1, "walnut")


def closed(span):
    """shut and flat, for the walls beside the terraces and the doorway: two rows of doors, over them tall fields with a two-armed light"""
    h = span / 2
    n = 4 if span > 6.5 else 3
    wide = 2 * h / n
    out = [("ink", wall(-h, h, 0, BEAM + 0.1, -0.06, "ink"))] + skirting(-h, h)
    for y0, y1 in ((PLINTH, 4.72), (COUNTER, 9.72)):
        for i in range(n):
            out += use("door", at=((i - (n - 1) / 2) * wide, y0, -0.06), size=(wide / 1.93, (y1 - y0) / 3.72, 0.72), flip=i % 2 == 1)
    for y in (4.72, 9.72):
        out += run([(-0.06, y), (0.05, y + 0.03)] + ogee((0.05, y + 0.06), (0.12, y + 0.22)) + arc(0.08, y + 0.32, 0.05, -40, 60, 5) + [(0.09, y + 0.42), (0.09, y + 0.5), (-0.06, y + 0.58)], -h, h, "walnut")
    m = 2 if span > 6.5 else 1
    w = 2 * h / m
    for i in range(m):  # tall fields: a border, a raised middle
        x = (i - (m - 1) / 2) * w
        out += flat(ringed(x, w / 2 - 0.18, 10.5, BEAM - 0.15), [ringed(x, w / 2 - 0.62, 10.94, BEAM - 0.59)], 0.05, 0.1, "ink", 0.05)
        out += board(x - w / 2 + 0.82, x + w / 2 - 0.82, 11.14, BEAM - 0.79, -0.06, 0.02, "ink", 0.05)
    return out + lit("wall_light", at=(0, 12.7, 0.05 if m == 2 else 0.02))


def ringed(x, h, y0, y1):
    return [(x - h, y0), (x + h, y0), (x + h, y1), (x - h, y1)]


for _n, _w in {"wide": 7.814, "side": 5.836, "south": 6.0}.items():
    MODELS["closed_" + _n] = lambda w=_w: closed(w)


@model
def entry_head():
    """over the doorway in the south wall (12 m wide, 7.5 high): its lintel, a row of tall fields"""
    out = [("ink", wall(-6, 6, 7.5, BEAM + 0.1, -0.05, "ink"))]
    out += bar([(-0.2, 7.36), (0.2, 7.36)] + arc(0.2, 7.46, 0.08, -90, 60) + ogee((0.18, 7.6), (0.28, 7.95)) + arc(0.24, 8.06, 0.06, -50, 90) + [(-0.2, 8.12)], -6, 6, "walnut")
    for i in range(4):
        x = (i - 1.5) * 3.0
        out += flat(ringed(x, 1.36, 8.35, BEAM - 0.15), [ringed(x, 0.95, 8.76, BEAM - 0.56)], 0.06, 0.12, "ink", 0.05) + board(x - 0.78, x + 0.78, 8.95, BEAM - 0.75, -0.06, 0.02, "ink", 0.05)
    return out


# ---------------------------------------------------------------- the balcony


def ledge(length):
    """the wardrobes' beam and over it the balcony's edge, and the balcony's floor"""
    h = length / 2
    p = [(BACK, BEAM), (0.06, BEAM), (0.08, 15.16)] + ogee((0.09, 15.18), (0.34, 15.46)) + arc(0.36, 15.54, 0.08, -80, 80) + [(0.58, 15.64), (0.62, 15.68), (0.62, 15.9)]
    p += arc(1.22, 15.9, 0.6, 180, 95, 10) + [(1.28, 16.5), (1.3, 16.54), (1.3, 16.72)] + arc(1.22, 16.72, 0.08, 0, 90)
    return run(p, -h, h, "walnut") + [("walnut", level(-h, h, -0.05, 1.23, BALCONY, "walnut"))]


TOP = BALCONY + 1.9  # the hand rail


def balustrade(length):
    """a foot rail, turned balusters, a hand rail; the posts stand with the pilasters"""
    h, z = length / 2, EDGE - 0.27
    foot = [(z - 0.2, BALCONY), (z + 0.2, BALCONY), (z + 0.2, BALCONY + 0.12)] + arc(z + 0.12, BALCONY + 0.12, 0.08, 0, 90, 4) + [(z - 0.12, BALCONY + 0.2), (z - 0.2, BALCONY + 0.12)]
    hand = [(z - 0.16, TOP - 0.34), (z + 0.16, TOP - 0.34), (z + 0.18, TOP - 0.26), (z + 0.26, TOP - 0.18)] + arc(z + 0.12, TOP - 0.14, 0.14, 0, 90) + arc(z - 0.12, TOP - 0.14, 0.14, 90, 180) + [(z - 0.26, TOP - 0.18), (z - 0.18, TOP - 0.26)]
    out = run(foot, -h, h, "walnut", loop=True) + run(hand, -h, h, "walnut", loop=True)
    inner = length - 0.9
    n = max(1, int(round(inner / 0.66)))
    for i in range(n):
        out += use("baluster", at=((i + 0.5 - n / 2) * inner / n, BALCONY + 0.19, z), turn=(i * 67) % 360 if near() else 0)
    return out


LEDGES = {"9314": 9.314, "8564": 8.564, "7500": 7.5, "7336": 7.336, "7125": 7.125, "13500": 13.5}
for _n, _w in LEDGES.items():
    MODELS["balcony_" + _n] = lambda w=_w: ledge(w) + balustrade(w)
for _n, _w in {"750": 0.75, "1000": 1.0, "2050": 2.05}.items():
    MODELS["ledge_" + _n] = lambda w=_w: ledge(w)


# ---------------------------------------------------------------- the upper storey


def cornice(x0, x1):
    """an ink-blue frieze with a brass line, over it the ceiling's cream moulding on a row of teeth"""
    y = CORNICE
    out = run([(0.0, y - 0.06), (0.1, y)] + ogee((0.1, y + 0.02), (0.3, y + 0.3)) + [(0.33, y + 0.34), (0.33, y + 0.62)], x0, x1, "ink")
    out += run([(0.33, y + 0.36), (0.37, y + 0.36), (0.37, y + 0.44), (0.33, y + 0.44)], x0, x1, "brass")
    out += run([(0.33, y + 0.6), (0.4, y + 0.6), (0.4, y + 0.95), (0.72, y + 0.95), (0.74, y + 1.05)] + ogee((0.75, y + 1.08), (0.97, y + 1.38)) + [(1.0, y + 1.42), (1.0, COVE_Y), (0.88, COVE_Y)], x0, x1, "plaster")
    n = max(1, round((x1 - x0) / 0.62))
    for i in range(n):
        x = x0 + (i + 0.5) * (x1 - x0) / n
        out += board(x - 0.17, x + 0.17, y + 0.63, y + 0.95, 0.38, 0.66, "plaster", 0.03, hide="bu")
    return out


def upper_wall(length):
    """the ink-blue wall with its arch, a moulded border round it with a brass line"""
    h = length / 2
    out = flat(gateway(-h, h, BALCONY, CORNICE + 0.05, HALF, SPRING), [], 0.0, 0.5, "ink", 0.04, bare=edge(h))
    out += flat(band(HALF - 0.04, HALF + 0.42, BALCONY, SPRING), [], 0.16, 0.3, "ink", 0.06)
    out += flat(band(HALF + 0.02, HALF + 0.10, BALCONY, SPRING), [], 0.2, 0.08, "brass", 0.02)
    out += board(-0.34, 0.34, CROWN - 0.12, CROWN + 0.62, 0.0, 0.28, "ink", 0.06, True)  # its keystone
    return out + cornice(-h, h)


def pane():
    """a dark window in brass"""
    out = flat(arch(HALF + 0.02, BALCONY + 0.0, SPRING), [arch(HALF - 0.3, BALCONY + 0.4, SPRING)], -0.28, 0.2, "brass", 0.05)
    out += [("night", wall(-HALF, HALF, BALCONY, CROWN, -0.5, "night"))]
    for x in (-1.15, 0, 1.15):
        out += board(x - 0.055, x + 0.055, BALCONY + 0.3, SPRING + math.sqrt((HALF - 0.1) ** 2 - x * x), -0.46, -0.36, "brass", 0.02, True, "bud")
    for y in (18.7, 20.2, 21.7):
        w = HALF - 0.1 if y < SPRING else math.sqrt((HALF - 0.1) ** 2 - (y - SPRING) ** 2)
        out += board(-w, w, y - 0.055, y + 0.055, -0.46, -0.36, "brass", 0.02, hide="blr")
    return out


def window(length):
    return upper_wall(length) + pane()


def recess(depth=-1.55):
    """behind an arch without a window"""
    h = HALF + 0.05
    return box(-h, h, BALCONY, CROWN + 0.05, depth, -0.45, "ink", "ink")


def curtained(length, i):
    """claret curtains tied to both sides, behind them hat boxes on each other (0, 1) or a garment on a rail (2, 3)"""
    out = upper_wall(length) + recess() + use("curtains", at=(0, BALCONY + 0.02, -0.5))
    _niches.append((0, CROWN - 0.7, -0.25))
    out += rod((-HALF - 0.02, CROWN - 1.35, -0.12), (HALF + 0.02, CROWN - 1.35, -0.12), 0.09, "brass") if i > 1 else []
    if i < 2:
        s = (-1) ** i
        out += use("boxes", at=(0.35 * s, BALCONY, -0.95), size=(1.5, 1.35, 0.72), flip=i == 1) + use("boxes", at=(0.2 * s, BALCONY + 2.33, -0.95), size=(1.05, 0.95, 0.6), flip=i == 0)
    else:
        name = ("uniform", "robe_plum")[i - 2]
        out += use(name, at=(0, CROWN - 1.45 - FALL * 1.25, -1.0), size=(1.25, 1.25, 0.9))
    return out


UPPER = {"9314": 9.314, "8564": 8.564, "7500": 7.5, "7336": 7.336, "7125": 7.125}
for _n, _w in UPPER.items():
    MODELS["window_" + _n] = lambda w=_w: window(w)
    for _i in range(4):
        MODELS["curtain_%s_%d" % (_n, _i + 1)] = lambda w=_w, i=_i: curtained(w, i)


@model
def rose():
    """over the doorway: two windows side by side, a pilaster between them"""
    return put(window(6.75), (-3.375, 0, 0)) + put(window(6.75), (3.375, 0, 0)) + pilaster_()


def pilaster_():
    """the upper storey's flat pilaster with a brass line, slim, its head light"""
    y0, y1 = BALCONY, CORNICE + 0.02
    out = board(-0.62, 0.62, y0, y1, -0.1, 0.24, "ink", 0.05, True, "bdu") + board(-0.40, 0.40, y0 + 2.4, y1 - 0.7, 0.2, 0.29, "ink", 0.05, True)
    out += board(-0.68, 0.68, y0, y0 + 0.5, 0, 0.32, "ink", 0.05, hide="bd")
    for y, w, z in ((y1 - 0.5, 0.68, 0.30), (y1 - 0.12, 0.80, 0.42)):
        out += board(-w, w, y, y + 0.09, 0, z, "brass", 0.025, hide="b")
    return out + board(-0.74, 0.74, y1 - 0.41, y1 - 0.12, 0, 0.36, "ink", 0.05, hide="b")


@model
def pilaster():
    """over a pier: the pilaster, and the balustrade's post with its gold ball before it"""
    return pilaster_() + use("newel", at=(0, BALCONY, EDGE - 0.27))


MODELS["cornice_750"] = lambda: cornice(-0.375, 0.375) + [("ink", wall(-0.375, 0.375, BALCONY, CORNICE, 0.0, "ink"))]


@model
def portal():
    """round the gate in the north wall (6 m wide, 8 high, on the balcony's height): the wall, its cornice, blue fields on either side"""
    y, top = BALCONY, BALCONY + 8.0
    out = [("ink", joined([wall(-9, -3, y, CORNICE + 0.05, 0, "ink"), wall(3, 9, y, CORNICE + 0.05, 0, "ink")]))] + cornice(-9, 9)
    for s in (-1, 1):
        x = s * 6.55
        out += flat(ringed(x, 1.95, y + 0.6, top - 0.5), [ringed(x, 1.5, y + 1.05, top - 0.95)], 0.09, 0.1, "ink", 0.05) + board(x - 1.3, x + 1.3, y + 1.25, top - 1.15, 0, 0.06, "ink", 0.05)
        out += lit("wall_light", at=(x, y + 4.4, 0.06))
    return out


@model
def under_gate():
    """the north wall between its wardrobes, below the gate: shut doors in three rows"""
    out = []
    for x in (-5.4, 0.0, 5.4):
        out += put(closed(5.4), (x, 0, 0))
    return out


# ---------------------------------------------------------------- the ceiling


def cove(length):
    """from the cornice up to the flat ceiling"""
    return run(arc(COVE_OUT + COVE_R, COVE_Y, COVE_R, 180, 90, fine(18, 9)), -length / 2, length / 2, "plaster")


COVES = {"119853": 119.853, "65947": 65.947, "48000": 48.0, "30000": 30.0, "9000": 9.0}
for _n, _w in COVES.items():
    MODELS["cove_" + _n] = lambda w=_w: cove(w)


def bent(wide, deep, soft=0.12):
    """a flat band `wide` before the cove's curve, `deep` thick, along it"""
    cz, cy = COVE_OUT + COVE_R, COVE_Y
    a = np.radians(np.linspace(180, 90, fine(14, 7) + 1))
    side_ = [(-wide / 2, 0), (-wide / 2, deep - soft), (-wide / 2 + soft, deep), (wide / 2 - soft, deep), (wide / 2, deep - soft), (wide / 2, 0)]
    if not near():
        side_ = [(-wide / 2, 0), (-wide / 2, deep), (wide / 2, deep), (wide / 2, 0)]
    Q, N, T = [], [], []
    along = np.concatenate([[0], np.cumsum([math.dist(p, q) for p, q in zip(side_, side_[1:])])])
    for u, v in zip(a, a[1:]):
        for i, ((x0, d0), (x1, d1)) in enumerate(zip(side_, side_[1:])):
            nx, nd = -(d1 - d0), (x1 - x0)
            k = math.hypot(nx, nd)
            nx, nd = nx / k, nd / k
            pt = lambda t, x, d: (x, cy + (COVE_R - d) * math.sin(t), cz + (COVE_R - d) * math.cos(t))  # noqa: E731
            nn = lambda t: (nx, -nd * math.sin(t), -nd * math.cos(t))  # noqa: E731
            Q.append([pt(u, x0, d0), pt(u, x1, d1), pt(v, x1, d1), pt(v, x0, d0)])
            N.append([nn(u), nn(u), nn(v), nn(v)])
            s0, s1 = -u * COVE_R, -v * COVE_R
            T.append([(s0, along[i]), (s0, along[i + 1]), (s1, along[i + 1]), (s1, along[i])])
    return [("plaster", quads(np.array(Q), np.array(N), np.array(T) / 4.0))]


@model
def rib():
    """over a pier: a broad band with a narrower one on it, round the cove"""
    return bent(1.25, 0.2) + bent(0.8, 0.36)


def beam_across(length, deep, wide):
    """a beam along x under the ceiling (y 0), the same from both sides: a broad flat band, a narrower one below it"""
    h, out = length / 2, []
    for w, d in ((wide, deep * 0.55), (wide * 0.62, deep)):
        k = 0.06
        p = [(w / 2, 0), (w / 2, -d + k), (w / 2 - k, -d), (-w / 2 + k, -d), (-w / 2, -d + k), (-w / 2, 0)][::-1]
        out += run(p, -h, h, "plaster")
    return out


LINES = {"hall": (0.0, 10.3), "chamber": (0.0, 9.75, 19.3)}  # where the beams along the hall run, to either side


def coffers(deep, room, whole):
    """a bay of the flat ceiling (y 0 the ceiling, z along the hall): beams along the hall, a raised border in every field"""
    lines = sorted({s * x for x in LINES[room] for s in (-1, 1)})
    out = [("plaster_deep", level(lines[0] - 0.55, lines[-1] + 0.55, -deep / 2, deep / 2, 0.0, "plaster_deep", up=False))]  # the fields a tone deeper than the beams
    for x in lines:
        out += put(beam_across(deep, 0.34, 1.0), (x, 0, 0), turn=90.0)
    if whole:
        for a, b in zip(lines, lines[1:]):
            x, w, d = (a + b) / 2, (b - a) / 2 - 0.5 - 0.55, deep / 2 - 0.5 - 0.55
            r = flat(ringed(0, w, -d, d), [ringed(0, w - 0.34, -d + 0.34, d - 0.34)], 0.13, 0.14, "plaster", 0.05)
            r += flat(ringed(0, w - 0.5, -d + 0.5, d - 0.5), [ringed(0, w - 0.62, -d + 0.62, d - 0.62)], 0.07, 0.08, "plaster", 0.03) if near() else []
            out += spun(r, np.array([[1, 0, 0], [0, 0, -1], [0, 1, 0]]), (x, 0, 0))  # its front looks down
    return out


for _room, _deeps in (("hall", (9.314, 3.586)), ("chamber", (9.314, 5.564))):
    for _d in _deeps:
        MODELS["ceiling_%s_%d" % (_room, round(_d * 1000))] = lambda d=_d, r=_room: coffers(d, r, d > 9)
    MODELS["beam_" + _room] = lambda r=_room: beam_across(2 * LINES[r][-1] + 1.0, 0.36, 1.25)


@model
def eye():
    """a round window in the cove, where it is still steep: its front (z) toward the hall's middle and a little down"""
    a = np.radians(38)
    c = (0, COVE_Y + COVE_R * np.sin(a), COVE_OUT + COVE_R * (1 - np.cos(a)))
    r = np.array([[1, 0, 0], [0, np.cos(a), -np.sin(a)], [0, np.sin(a), np.cos(a)]])
    glass = spun(turned([(0.86, 0), (0, 0)], "night", n=fine(28, 12), round_=False), about("x", 90), (0, 0, 0.175))
    return spun(use("round_window", at=(0, 0, 0.14), size=0.84) + glass, r, c)


MODELS["chandelier"] = lambda: lit("chandelier")


@model
def chamber_arch():
    """where the hall opens into the wider chamber: a deep beam across, y 0 the ceiling"""
    h = 15.0
    p = [(0.8, 0), (0.8, -2.6)] + ogee((0.8, -2.65), (0.62, -2.95)) + [(0.6, -3.0), (0.6, -3.5), (0.5, -3.6), (-0.5, -3.6), (-0.6, -3.5), (-0.6, -3.0)] + ogee((-0.62, -2.95), (-0.8, -2.65)) + [(-0.8, -2.6), (-0.8, 0)]
    out = run(p[::-1], -h, h, "plaster")
    for s in (0, 180):
        for i in range(3):
            x = (i - 1) * 9.6
            out += put(flat(ringed(x, 4.4, -2.3, -0.75), [ringed(x, 4.1, -2.0, -1.05)], 0.86, 0.08, "plaster", 0.04), turn=s)
    return out


# ---------------------------------------------------------------- what stands about on the floor: pictures only, nobody bumps into them. As in the concept art: hat boxes,
# spools, buttons, a pincushion, rolls of cloth between the machines; dress forms, mirrors, towers of boxes and linen carts along the walls


def trolley(size=1.0, turn=0.0):
    """the concept's linen cart, 1.6 m long along x, 1.35 high and .8 deep, its handle at -x: two walnut shelves between four posts in brass sleeves, a bent brass handle,
    brass wheels, on each shelf two of the generated stacks of linen"""
    x, z, r = 0.66, 0.31, 0.15
    out = []
    lies = np.array([[1.0, 0, 0], [0, 0, -1], [0, 1, 0]])  # a turned shape's axis along z
    for a in (-x, x):
        for b in (-z, z):
            out += turned([(0.055, 0.36), (0.055, 1.0)], "walnut", (a, 0, b), fine(14, 6), False)
            for y in (0.31, 0.79):
                out += turned([(0.055, y - 0.02), (0.075, y - 0.01), (0.082, y + 0.01), (0.082, y + 0.13), (0.075, y + 0.15), (0.055, y + 0.16)], "brass", (a, 0, b), fine(16, 6), False)
            wheel = turned([(0, -0.055), (0.05, -0.055), (0.055, -0.045), (r - 0.02, -0.045), (r, -0.03), (r, 0.03), (r - 0.02, 0.045), (0.055, 0.045), (0.05, 0.055), (0, 0.055)], "brass", n=fine(24, 10), round_=False)
            out += spun(wheel, lies, (a, r + 0.01, b))
        if a > 0:
            for b in (-z, z):
                out += turned([(0.06, 0.94), (0.075, 0.97), (0.06, 1.01)], "brass", (a, 0, b), fine(14, 6), False) + ball(0.075, (a, 1.06, b), "brass", fine(14, 6))
    for y in (0.36, 0.84):
        out += board(-x - 0.02, x + 0.02, y, y + 0.07, -z - 0.07, z + 0.07, "walnut", 0.015, hide="") + board(-x - 0.032, x + 0.032, y + 0.025, y + 0.045, -z - 0.082, z + 0.082, "brass", 0.006, hide="")
        for s in (-1, 1):
            out += use("linen", at=(s * 0.33, y + 0.07, 0), size=(0.36, 0.37 if y < 0.5 else 0.40, 0.46))
    half = [(-x, 0.95, -z), (-x, 1.10, -z), (-x - 0.03, 1.22, -z), (-x - 0.09, 1.31, -z + 0.03), (-x - 0.13, 1.345, -z + 0.12)]
    out += tube(half + [(-x - 0.13, 1.35, 0.0)] + [(a, y, -b) for a, y, b in half[::-1]], 0.04, "brass")
    return put(out, (0, 0, 0), size, False, turn)


THINGS = {
    0: lambda: use("boxes", size=1.4, at=(-1.2, 0, 0)) + use("hatbox_rose", size=2.2, at=(1.3, 0, 0.3), turn=25.0) + use("hatbox_cream", size=1.7, at=(1.2, 1.49, 0.25), turn=-20.0),
    1: lambda: use("button", size=0.5),
    2: lambda: use("linen", size=1.7),
    3: lambda: use("spool", size=1.6),
    5: lambda: use("spool", size=2.4) + use("spool", size=1.9, at=(-0.4, 0, 2.6), turn=70.0),
    6: lambda: lain(use("spool", size=2.0), 1.0),
    7: lambda: use("pincushion", size=3.5),
    8: lambda: use("button", size=0.42, at=(-1.1, 0, 0)) + use("button", size=0.31, at=(1.2, 0, 0.9), turn=80.0),
    10: lambda: use("cloth_rolls", size=1.1),
    11: lambda: use("hatbox_rose", size=2.0) + use("hatbox_rose", size=1.5, at=(0.1, 1.35, 0), turn=33.0),
    12: lambda: use("mannequin", size=4.6),
    13: lambda: use("mirror", size=4.3, at=(-0.5, 0, 0)) + use("boots", size=1.3, at=(1.7, 0, 0.7), turn=-20.0),
    14: lambda: use("boxes", size=1.9) + use("hat", size=1.5, at=(0.05, 3.3, 0), turn=15.0),
    15: lambda: use("mirror", size=4.4),
    16: lambda: trolley(1.9, 12.0),
}


def lain(parts, r):
    """a round thing standing on its foot laid on its side: its axis along x, `r` its radius"""
    m = np.array([[0.0, 1, 0], [-1, 0, 0], [0, 0, 1]])
    return spun(parts, m, (0, r, 0))


for _i in range(17):
    MODELS["floor_thing_%d" % _i] = THINGS.get(_i, lambda: [])


# ---------------------------------------------------------------- the floor and the outer skin


@model
def floor():
    """its squares laid cornerwise, as in the concept art: a quarter of the pillars' pitch from corner to corner; larger ones in the wide rooms beyond the landing, under
    which the two meet"""
    out = []
    for size, parts in ((1.0, [(-15, 15, -83.5, 0)]), (1.6, [(-15, 15, -120.45, -83.5), (-24, 24, -186.4, -120.45)])):
        s = joined([level(*p, 0, "floor") for p in parts])
        x, z = s.P[..., 0], s.P[..., 2]
        out.append(S.Soup(s.P, s.N, np.stack([x + z, z - x], -1) / (2**0.5 * size * METRES["floor"])))
    return [("floor", joined(out))]


@model
def skin():
    """the room's outside, round the niches: nobody sees through them from without. In the hall's own frame: x east, z = - north"""
    a, b, foot, top = 15 - SKIN, 24 - SKIN, -1.0, CEILING + 0.9
    turn, end = -(120.45 + SKIN), -187.0
    t = "plaster"
    out = [side(-a, turn, 0, foot, top, t, -1), side(a, turn, 0, foot, top, t, 1), side(-b, end, turn, foot, top, t, -1), side(b, end, turn, foot, top, t, 1)]
    out += [wall(-b, -a, foot, top, turn, t), wall(a, b, foot, top, turn, t)]  # the step, seen from the south
    out += [wall(-a, -6, foot, top, 0, t), wall(6, a, foot, top, 0, t), wall(-6, 6, 7.5, top, 0, t)]  # the south wall and its doorway
    north = [wall(-b, -3, foot, top, 187.0, t), wall(3, b, foot, top, 187.0, t), wall(-3, 3, foot, BALCONY, 187.0, t), wall(-3, 3, BALCONY + 8, top, 187.0, t)]
    out += [moved(w, turn=180.0) for w in north]
    # the thickness of the walls in the two openings
    out += [side(-6, -0.6, 0, 0, 7.5, t, 1), side(6, -0.6, 0, 0, 7.5, t, -1), level(-6, 6, -0.6, 0, 7.5, t, up=False)]
    out += [side(-3, -187, -186.4, BALCONY, BALCONY + 8, t, 1), side(3, -187, -186.4, BALCONY, BALCONY + 8, t, -1), level(-3, 3, -187, -186.4, BALCONY + 8, t, up=False)]
    # its inside, dark: a hair's breadth between two wardrobes, a corner behind them shows this and not the sky
    from_within = [S.Soup((s.P - 0.02 * s.N)[:, ::-1], -s.N[:, ::-1], s.UV[:, ::-1]) for s in out]  # 2 cm inside: Blender keeps only one of two faces in one place
    return [(t, joined(out)), ("dark", joined(from_within))]


@model
def roof():
    """over the skin; a model of its own, because it throws no shadow"""
    a, b, top, turn = 15 - SKIN, 24 - SKIN, CEILING + 0.9, -(120.45 + SKIN)
    return [("plaster", joined([level(-a, a, turn, 0, top, "plaster"), level(-b, b, -187.0, turn, top, "plaster")]))]


def whole(maker, which):
    """what a maker gives in a near or a far copy: one soup for every material"""
    with far(which == "far"):
        return total(maker())


def made(name, which):
    _lamps.clear()
    _niches.clear()
    out = whole(MODELS[name], which)
    LAMPS[name], NICHES[name] = list(_lamps), list(_niches)
    return out


if __name__ == "__main__":
    print(len(MODELS), "models")
    for n in MODELS:
        print("%-22s near %6d  far %6d" % (n, *(sum(len(s) for _, s in made(n, w)) for w in ("near", "far"))))
    print("not made yet:", *sorted(lacking))
