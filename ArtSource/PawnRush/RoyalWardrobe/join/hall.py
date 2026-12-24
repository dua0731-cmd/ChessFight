"""The hall as a room, joined out of the generated pieces by rule: the walls' wardrobes and piers, the balcony, the upper storey with its windows and curtains,
the coved ceiling, the floor. The grey box (RoyalWardrobeBuilder.Hall.cs) says where everything stands and how far it may come out; the picked concept B
(mahogany and red velvet) says what it looks like.

MODELS holds a maker for every model: one mesh that the game puts in many places (RoyalWardrobeDressing.cs). made(name, which) gives it as
[(material, soup)], which: near or far. Frame of a wall's model: x to the right of whoever looks at the wall, y up from the hall's floor, z out of the wall's
face into the hall. The clothes hang in a niche behind that face; behind the niches the room has an outer skin (skin).
"""

import atlas as A
import flats as F
import kit as K
import numpy as np

import soup as S

# ---- the grey box's own numbers (RoyalWardrobeRules.Hall.cs, RoyalWardrobeBuilder.Hall.cs)
PITCH = 9.314  # from pier to pier
PIER = 1.5
BALCONY = 16.8
EDGE = 1.3  # how far the balcony comes out
CROWN_Y = 24.2  # the top of the arches' openings
HALF = 2.6  # half of an opening's width
COVE_Y, COVE_OUT, COVE_R = 26.4, 0.9, 3.6
CEILING = 30.0
# ---- the picture's heights
PLINTH, COUNTER, SHELF, BEAM = 0.95, 5.3, 10.2, 14.95
BACK = -1.45  # the niches' back
RAILS = (9.5, 14.4)  # the two rails the clothes hang on
NECK = 0.02  # how far above its rail a garment's neck ends
SKIN = -1.7  # the outer skin

MODELS = {}


def model(f):
    MODELS[f.__name__] = f
    return f


# ---------------------------------------------------------------- tools


SPARE = {"rosette", "rosette_flat", "cup"}  # what a model can do without; one that lacks any other piece is not made at all (made)
lacking = set()


def there(piece):
    if any(piece in v for v in A.GROUPS.values()) and piece in A.book(A.group_of(piece))[2]:
        return True
    lacking.add(piece)
    return False


def use(piece, which, at=(0, 0, 0), size=1.0, flip=False, turn=0.0):
    """[(material, soup)] of a piece's copy: flipped left for right, scaled, turned about y (degrees; its front toward +x at 90), moved; [] when it is not made yet"""
    if not there(piece):
        return []
    m, s = A.use(piece, which)
    return [(m, moved(s, at, size, flip, turn))]


def moved(s, at=(0, 0, 0), size=1.0, flip=False, turn=0.0):
    if flip:
        s = s.mirrored()
    if np.any(np.asarray(size) != 1.0):
        s = K.scaled(s, size)
    if turn:
        r = S.turn(turn).astype(np.float32)
        s = S.Soup(s.P @ r.T, s.N @ r.T, s.UV)
    return K.shift(s, at) if np.any(np.asarray(at) != 0) else s


def total(parts):
    """[(material, soup)] with one soup for every material"""
    have = {}
    for m, s in parts:
        if len(s):
            have.setdefault(m, []).append(s)
    return [(m, F.joined(v)) for m, v in have.items()]


def row(piece, which, length, own, frame, seam=0.0):
    """a long moulding: as many copies of a piece (its own length `own`, about x = 0) end to end as fill `length`, every other one turned over so that their ends
    meet; frame: (x, soup) -> soup puts a copy where it belongs"""
    if not there(piece):
        return []
    n = max(1, int(round(length / own)))
    k = length / n / own
    m, s = A.use(piece, which)
    out = []
    for i in range(n):
        out.append(moved(s, ((i - (n - 1) / 2) * length / n, 0, 0), (k + seam, 1, 1), flip=i % 2 == 1))
    return [(m, frame(F.joined(out)))]


BEAM_LONG = 3.2  # kit.beam: its length; its height and its depth are 1


def moulding(which, length, y0, y1, z0, z1, down=False):
    """a stretch of the moulded beam from y0 to y1, its back at z0 and its foremost board at z1; down: its boards below"""

    def frame(s):
        s = K.scaled(s, (1, -(y1 - y0) if down else y1 - y0, z1 - z0))
        return K.shift(s, (0, y1 if down else y0, z0))

    return row("beam", which, length, BEAM_LONG, frame)


# ---------------------------------------------------------------- the lower storey


def cupboard(which, span):
    n = 4 if span > 6.5 else 3
    wide = span / n
    out = []
    for i in range(n):
        out += use("door", which, ((i - (n - 1) / 2) * wide, PLINTH, -0.1), (wide / K.DOOR[0], (4.8 - PLINTH) / K.DOOR[1], 1), flip=i % 2 == 1)
    out += moulding(which, span + 0.1, 0.0, PLINTH, -0.3, 0.22, down=True)
    out += moulding(which, span + 0.1, 4.6, COUNTER, -0.3, 0.26)
    out.append(("mahogany", F.level(-span / 2, span / 2, BACK, 0.2, COUNTER - 0.02, "mahogany")))
    return out


def niche(span, y0, y1):
    h = span / 2 + 0.05
    boards = [
        F.side(-h, BACK, 0, y0, y1, "mahogany", 1, turn=True),
        F.side(h, BACK, 0, y0, y1, "mahogany", -1, turn=True),
        F.level(-h, h, BACK, 0, y1 - 0.1, "mahogany", up=False),  # its ceiling, behind the beam: without it the sky shows over the clothes
    ]
    return [("niche", F.wall(-h, h, y0, y1, BACK, "niche")), ("mahogany", F.joined(boards))]


def shelf(which, span, y, thick=0.36, front=-0.05):
    h = span / 2 + 0.05
    out = moulding(which, 2 * h, y - thick, y, front - 0.3, front)
    out.append(
        (
            "mahogany",
            F.joined([F.level(-h, h, BACK, front - 0.1, y - 0.01, "mahogany"), F.level(-h, h, BACK, front - 0.1, y - thick + 0.01, "mahogany", up=False)]),
        )
    )
    return out


def rail(which, span, y, z=-0.62):
    return use("rod", which, (0, y, z), ((span + 0.1) / K.ROD[0], 0.09 / K.ROD[1], 0.09 / K.ROD[1]))


def frame(which, span, hats):
    """the wardrobe between two piers without what is in it; hats: its upper tier has a shelf more instead of a rail"""
    out = cupboard(which, span) + niche(span, COUNTER - 0.1, BEAM + 0.2) + shelf(which, span, SHELF) + rail(which, span, RAILS[0])
    out += shelf(which, span, 12.55) if hats else rail(which, span, RAILS[1])
    return out


SPANS = {"wide": 7.814, "corner": 7.064, "step": 6.0, "north": 5.625}
for _n, _w in SPANS.items():
    for _h in (False, True):
        MODELS["bay_%s%s" % (_n, "_hats" if _h else "")] = lambda which, w=_w, h=_h: frame(which, w, h)


# what hangs and stands in the wardrobes, by turns, as on the picked concept's wall: a tier's clothes from the left to the right
LOW = [
    ("mantle", "coat", "gown", "mantle"),
    ("uniform", "robe", "uniform", "robe"),
    ("mantle", "gown", "coat", "mantle"),
    ("gown", "uniform", "mantle", "coat"),
    ("robe", "mantle", "uniform", "robe"),
    ("coat", "mantle", "gown", "uniform"),
]
HIGH = [("gown", "robe", "uniform", "gown"), ("gown", "coat", "robe", "uniform"), ("uniform", "gown", "coat", "gown"), ("robe", "uniform", "gown", "coat")]
LOW_NARROW = [("mantle", "gown", "mantle"), ("uniform", "robe", "coat")]
HIGH_NARROW = [("gown", "uniform", "robe"), ("robe", "gown", "uniform")]
#        on the upper shelf                             on the lower one: how many hat boxes on each other
HATS = [
    (("crown", "mitre", "pearl_crown"), (1, 2, 1)),
    (("mitre", "pearl_crown", "crown"), (2, 1, 1)),
    (("pearl_crown", "crown", "mitre"), (1, 1, 2)),
    (("mitre", "crown", "mitre"), (2, 1, 2)),
]
HATS_NARROW = [(("crown", "mitre"), (2, 1)), (("pearl_crown", "crown"), (1, 2))]


def hanging(which, names, y, span):
    out = []
    for i, n in enumerate(names):
        x = (i + 0.5 - len(names) / 2) * span / len(names) * 0.985
        out += use(n, which, (x, y + NECK, BACK + 0.05))
    return out


def on_shelves(which, hats, boxes, span):
    out = []
    for i, n in enumerate(hats):
        out += use(n, which, ((i + 0.5 - len(hats) / 2) * span / len(hats), 12.55, -0.75))
    for i, n in enumerate(boxes):
        x, y = (i + 0.5 - len(boxes) / 2) * span / len(boxes), SHELF
        for k in range(n):
            size = (1.0, 0.70)[k] if n == 2 else 0.84
            tall = 0.80 if n == 2 and k == 0 else 1.0
            out += use("hat_box", which, (x, y, -0.75), (size, size * tall, min(size, 0.66)), flip=i % 2 == 1)  # no deeper than the shelf
            y += K.HAT_BOX[1] * size * tall
    return out


def _sets():
    for narrow, low, high, hats, span in (("", LOW, HIGH, HATS, 7.7), ("narrow_", LOW_NARROW, HIGH_NARROW, HATS_NARROW, 5.7)):
        for i, n in enumerate(low):
            MODELS["low_%s%d" % (narrow, i + 1)] = lambda which, n=n, w=span: hanging(which, n, RAILS[0], w)
        for i, n in enumerate(high):
            MODELS["high_%s%d" % (narrow, i + 1)] = lambda which, n=n, w=span: hanging(which, n, RAILS[1], w)
        for i, (a, b) in enumerate(hats):
            MODELS["hats_%s%d" % (narrow, i + 1)] = lambda which, a=a, b=b, w=span: on_shelves(which, a, b, w)


_sets()


def before(piece, which, at, wide, tall, front, back=None):
    """a piece standing before the wall (its own front at its greatest z): as wide and tall as told (factors), its foremost point `front` before the wall;
    back: where its z = 0 comes to lie, when it is to be made flatter or deeper for it"""
    out = []
    for m, s in use(piece, which):
        z = s.box()[1][2]
        deep = 1.0 if back is None else (front - back) / z
        out.append((m, moved(s, (at[0], at[1], front - z * deep), (wide, tall, deep))))
    return out


def board(half=0.85):
    """behind a pillar's head: the pillar ends below the beam, and between two niches nothing else stands before the outer skin"""
    return [("mahogany", F.wall(-half, half, 13.6, BEAM + 0.2, -0.06, "mahogany", turn=True))]


def pier(which, front, crown):
    """between two wardrobes: the pillar as far out as the grey box lets it, the king's crown for a capital"""
    out = before("pillar", which, (0, 0), 1, 1, front) + board()
    return out + (before("crown_cap", which, (0, 14.05), 1, 1, crown, crown - 0.6 if crown > 0.6 else 0.0) if crown else [])


MODELS["pier_35"] = lambda which: pier(which, 0.34, 0.34)
MODELS["pier_9"] = lambda which: pier(which, 0.72, 0.89)
MODELS["strip"] = lambda which: before("pillar", which, (0, 0), 1, 1, 0.13, -0.3) + board()  # beside the terraces, where pawns walk along the wall


def closed(which, span):
    """a wardrobe with its doors shut, flat, for the walls beside the terraces and the doorway: three rows of doors, a beam over each"""
    n = 4 if span > 6.5 else 3
    wide = span / n
    out = [("mahogany", F.wall(-span / 2 - 0.05, span / 2 + 0.05, 0.0, BEAM + 0.2, -0.05, "mahogany", turn=True))]
    for y0, y1 in ((PLINTH, 4.75), (5.3, 9.75), (10.3, BEAM - 0.05)):
        for i in range(n):
            out += before("door", which, ((i - (n - 1) / 2) * wide, y0), wide / K.DOOR[0] * (-1) ** (i % 2), (y1 - y0) / K.DOOR[1], 0.13, -0.05)
        out += moulding(which, span + 0.1, y1, y1 + 0.55, -0.1, 0.12)
    return out + moulding(which, span + 0.1, 0.0, PLINTH, -0.1, 0.13, down=True)


for _n, _w in {"wide": 7.814, "side": 5.836, "south": 6.0}.items():
    MODELS["closed_" + _n] = lambda which, w=_w: closed(which, w)


@model
def entry_head(which):
    """over the doorway in the south wall (12 m wide, 7.5 high): its lintel, two rows of shut doors"""
    out = [("mahogany", F.wall(-6, 6, 7.5, BEAM + 0.2, -0.05, "mahogany"))] + moulding(which, 12.0, 7.36, 8.2, -0.1, 0.28)
    for y0, y1 in ((8.25, 11.3), (11.85, BEAM - 0.05)):
        for i in range(6):
            out += before("door", which, ((i - 2.5) * 2.0, y0), 2.0 / K.DOOR[0] * (-1) ** (i % 2), (y1 - y0) / K.DOOR[1], 0.13, -0.05)
    return out + moulding(which, 12.0, 11.3, 11.85, -0.1, 0.12)


# ---------------------------------------------------------------- the balcony


def ledge(which, length):
    """the wardrobes' beam and over it the balcony's edge, and the balcony's floor"""
    h = length / 2
    out = moulding(which, length, BEAM, 15.9, -0.15, 0.62) + moulding(which, length, 15.9, BALCONY, 0.2, EDGE)
    return out + [("mahogany", F.level(-h, h, -0.05, EDGE - 0.06, BALCONY, "mahogany"))]


def balustrade(which, length):
    """between two posts: a foot rail, turned balusters, a hand rail"""
    z, foot, top = EDGE - 0.17, 0.16, 0.24
    inner = length - 0.6
    out = moulding(which, inner, BALCONY, BALCONY + foot, z - 0.17, z + 0.17)
    out += moulding(which, inner, BALCONY + 1.1 - top, BALCONY + 1.1, z - 0.19, z + 0.19)
    n = max(1, int(round(inner / 0.75)))
    for i in range(n):
        x = (i + 0.5 - n / 2) * inner / n
        out += use("baluster", which, (x, BALCONY + foot - 0.02, z), (1.1 - top - foot + 0.04) / K.BALUSTER, turn=(i * 67) % 360)
    return out


LEDGES = {"9314": 9.314, "8564": 8.564, "7500": 7.5, "7336": 7.336, "7125": 7.125, "13500": 13.5}
for _n, _w in LEDGES.items():
    MODELS["balcony_" + _n] = lambda which, w=_w: ledge(which, w) + balustrade(which, w)
for _n, _w in {"750": 0.75, "1000": 1.0, "2050": 2.05}.items():
    MODELS["ledge_" + _n] = lambda which, w=_w: ledge(which, w)


# ---------------------------------------------------------------- the upper storey


def cornice(which, length):
    return moulding(which, length, 24.8, 25.6, -0.05, 0.5) + moulding(which, length, 25.6, COVE_Y, 0.2, 0.98)


def opening(which, length, deep):
    """the ivory wall of the upper storey with its arch"""
    h, spring = length / 2, CROWN_Y - HALF
    out = [
        ("plaster", F.arched_wall(-h, h, BALCONY, 25.0, HALF, BALCONY, spring, 0.0, "plaster")),
        ("plaster", F.reveal(HALF, BALCONY, spring, deep, 0.0, "plaster")),
    ]
    return out + use("arch", which, (0, BALCONY, 0)) + cornice(which, length)


def sky(i):
    """the view through a window: one of eight cuts out of the four painted views (two each), every second eight turned left for right"""
    view, cut, flip = i % 4, i // 4 % 2, i // 8 % 2
    x0 = (0.02, 0.51)[cut]
    wide = 0.47  # of the view's width: 5.4 m of window
    cx, cy = (view % 2) * 0.5, 0.5 - (view // 2) * 0.5

    def uv(x, y):
        u = (x / 5.6 + 0.5).clip(0, 1)
        u = x0 + wide * (1 - u if flip else u)
        v = ((y - BALCONY) / 7.6).clip(0, 1)
        return np.stack([cx + 0.5 * u, cy + 0.5 * (0.02 + 0.96 * v)], -1)

    return uv


def windowed(which, length, i):
    return (
        opening(which, length, -0.95) + use("window", which, (0, BALCONY, -0.5)) + [("sky", F.arched_panel(HALF + 0.2, BALCONY, CROWN_Y - HALF, -0.94, sky(i)))]
    )


def curtained(which, length):
    out = opening(which, length, -1.5) + use("curtain", which, (0, BALCONY, -0.62))
    out.append(("velvet", F.arched_panel(HALF + 0.1, BALCONY, CROWN_Y - HALF, -1.48, lambda x, y: np.stack([x, y], -1) / F.METRES["velvet"])))
    return out + use("gown", which, (0, BALCONY + 4.75, -0.55), 1.22)


UPPER = {"9314": 9.314, "8564": 8.564, "7500": 7.5, "7336": 7.336, "7125": 7.125}
for _n, _w in UPPER.items():
    for _i in range(8 if _n == "9314" else 2):
        MODELS["window_%s_%d" % (_n, _i + 1)] = lambda which, w=_w, i=_i: windowed(which, w, i)
    MODELS["curtain_" + _n] = lambda which, w=_w: curtained(which, w)


@model
def rose(which):
    """over the doorway: two windows side by side, a pilaster between them"""
    out = [(m, K.shift(s, (x, 0, 0))) for x, i in ((-3.375, 2), (3.375, 5)) for m, s in windowed(which, 6.75, i)]
    return out + use("pillar", which, (0, BALCONY, -0.45), (0.92, 8.0 / K.PILLAR[1], 0.92))


@model
def portal(which):
    """round the gate in the north wall (6 m wide, 8 high, on the balcony's height): the wall, two pilasters, the cornice, a curtain on either side"""
    y, top = BALCONY, BALCONY + 8.0
    out = [("plaster", F.joined([F.wall(-9, -3, y, 25.0, 0, "plaster"), F.wall(3, 9, y, 25.0, 0, "plaster"), F.wall(-3, 3, top, 25.0, 0, "plaster")]))]
    for x in (-3.85, 3.85):
        out += before("pillar", which, (x, y), 0.92, 8.0 / K.PILLAR[1], 0.45)
    return out + cornice(which, 18.0)


@model
def gate_crown(which):
    """the great crown over the gate"""
    out = []
    for m, s in use("great_crown", which):
        lo, hi = s.box()
        k = 3.9 / (hi - lo)[0]
        out.append((m, K.shift(K.scaled(K.shift(s, (-(lo + hi)[0] / 2, -lo[1], -(lo + hi)[2] / 2)), k), (0, 25.65, 1.25))))
    return out


MODELS["cornice_750"] = lambda which: cornice(which, 0.75) + [("plaster", F.wall(-0.375, 0.375, BALCONY, 25.0, 0.0, "plaster"))]


@model
def pilaster(which):
    """over a pier: the upper storey's pilaster and the balustrade's post before it"""
    return use("pillar", which, (0, BALCONY, -0.45), (0.92, 8.0 / K.PILLAR[1], 0.92)) + use("newel", which, (0, BALCONY, EDGE - 0.17))


# ---------------------------------------------------------------- the ceiling


def rib(which, wide=0.9):
    """over a pier: the beam bent round the cove"""
    if not there("beam"):
        return []
    n = 4 if which == "near" else 2
    m, s = A.use("beam", which)
    arc = COVE_R * np.pi / 2
    out = []
    for i in range(n):
        q = moved(s, ((i + 0.5) * arc / n, 0, 0), (arc / n / BEAM_LONG, 0.34, wide / 2), flip=i % 2 == 1)
        for turned in (False, True):  # its two sides, back to back
            t = q
            if turned:
                t = S.Soup((q.P * np.float32([1, 1, -1]))[:, ::-1], (q.N * np.float32([1, 1, -1]))[:, ::-1], q.UV[:, ::-1])
            out.append(t)
    s = F.joined(out)
    r = COVE_R + 0.03

    def bend(p):  # along the beam: up the cove; its boards against the cove, its foot toward the room
        a = p[:, 0] / COVE_R
        d = r - (0.34 - p[:, 1])
        return np.stack([p[:, 2], COVE_Y + d * np.sin(a), COVE_OUT + COVE_R - d * np.cos(a)], 1)

    return [(m, F.facing(s.moved(bend)))]


MODELS["rib"] = rib


def beam_across(which, length, deep=0.42, wide=0.95):
    """a ceiling beam `length` long along x, hanging `deep` under the ceiling (y 0), the same from both sides"""
    if not there("beam"):
        return []
    n = max(1, int(round(length / BEAM_LONG)))
    m, s = A.use("beam", which)
    out = []
    for i in range(n):
        q = moved(s, ((i - (n - 1) / 2) * length / n, -deep, 0), (length / n / BEAM_LONG, deep, wide / 2), flip=i % 2 == 1)
        out += [q, moved(q, turn=180.0)]
    return [(m, F.joined(out))]


def turned(parts):
    """from along x to along z"""
    return [(m, moved(s, turn=90.0)) for m, s in parts]


LINES = {"hall": (0, 5.25, 10.5), "chamber": (0, 3.85, 7.7, 11.55, 15.5, 19.5)}  # where the beams along the hall run, to either side


def coffers(which, deep, room, whole):
    """a bay of the flat ceiling (y 0 the ceiling, z along the hall): boards, beams along the hall, one across its middle, a gold rosette in every coffer"""
    xs = sorted({s * x for x in LINES[room] for s in (-1, 1)})
    out = [("mahogany", F.level(xs[0] - 0.4, xs[-1] + 0.4, -deep / 2, deep / 2, 0.0, "mahogany", up=False))]
    for x in xs:
        out += [(m, K.shift(s, (x, 0, 0))) for m, s in turned(beam_across(which, deep, 0.34, 0.7))]
    if whole:
        out += [(m, s) for m, s in beam_across(which, xs[-1] - xs[0], 0.30, 0.6)]
        for a, b in zip(xs, xs[1:]):
            for z in (-deep / 4, deep / 4):
                out += [(m, K.shift(s, ((a + b) / 2, 0, z))) for m, s in use("rosette", which)]
    return out


for _room, _deeps in (("hall", (9.314, 3.586)), ("chamber", (9.314, 5.564))):
    for _d in _deeps:
        MODELS["ceiling_%s_%d" % (_room, round(_d * 1000))] = lambda which, d=_d, r=_room: coffers(which, d, r, d > 9)
    MODELS["beam_" + _room] = lambda which, r=_room: beam_across(which, 2 * LINES[r][-1] + 0.6, 0.45, 0.95)


@model
def eye(which):
    """a bull's eye in the cove: two of the arch's half rounds make its ring, the sky is in it"""
    a = np.radians(45)
    c = np.array([0, COVE_Y + COVE_R * np.sin(a), COVE_OUT + COVE_R * (1 - np.cos(a))])
    out = list(use("ring_half", which)) + [(m, moved(s, turn=0.0)) for m, s in half_turned(use("ring_half", which))]
    out.append(("sky", F.disc(1.05, 0.12, lambda x, y: np.stack([0.25 + 0.12 * x / 1.05, 0.88 + 0.09 * y / 1.05], -1), 20)))
    r = np.array([[1, 0, 0], [0, np.cos(a), np.sin(a)], [0, -np.sin(a), np.cos(a)]], np.float32)  # its front (z) toward the hall's middle and down
    return [(m, S.Soup((s.P @ r.T + c).astype(np.float32), s.N @ r.T, s.UV)) for m, s in out]


def half_turned(parts):
    k = np.float32([-1, -1, 1])
    return [(m, S.Soup(s.P * k, s.N * k, s.UV)) for m, s in parts]


@model
def chandelier(which):
    """hanging from y 0: a gold stem and eight arms with ivory candles"""
    out = use("chandelier_stem", which, (0, -5.2, 0))
    n = 8
    for i in range(n):
        out += use("chandelier_arm", which, (0, -4.35, 0), turn=360 * i / n)
    return out


@model
def chamber_arch(which):
    """where the hall opens into the wider chamber: a deep beam across, y 0 the ceiling"""
    out = [(m, K.shift(s, (0, -3.0, 0))) for m, s in beam_across(which, 30.0, 1.4, 1.6)]
    out += [("mahogany", F.wall(-15, 15, -3.1, 0, 0.5, "mahogany")), ("mahogany", moved(F.wall(-15, 15, -3.1, 0, 0.5, "mahogany"), turn=180.0))]
    return out + beam_across(which, 30.0, 0.5, 1.4)


# ---------------------------------------------------------------- the floor and the outer skin


def runner(which, long):
    """the carpet down the middle, its rim gold; along z"""
    w, y = 3.2, 0.05
    out = [("velvet", F.level(-w, w, -long / 2, long / 2, y, "velvet"))]
    for x in (-w, w):
        out += turned_at(use("rod", which, (0, 0, 0), (long / K.ROD[0], 0.08, 0.26)), (x, y, 0))
    for z in (-long / 2, long / 2):
        out += use("rod", which, (0, y, z), ((2 * w + 0.26) / K.ROD[0], 0.08, 0.26))
    return out


def turned_at(parts, at):
    return [(m, K.shift(s, at)) for m, s in turned(parts)]


for _n, _w in {"626": 62.6, "316": 31.6}.items():
    MODELS["runner_" + _n] = lambda which, w=_w: runner(which, w)
MODELS["floor"] = lambda which: [("marble", F.joined([F.level(-15, 15, -120.45, 0, 0, "marble"), F.level(-24, 24, -186.4, -120.45, 0, "marble")]))]


@model
def skin(which):
    """the room's outside, round the niches: nobody sees through them from without. In the hall's own frame: x east, z = - north"""
    a, b, foot, top = 15 - SKIN, 24 - SKIN, -1.0, CEILING + 0.9
    turn, end = -(120.45 + SKIN), -187.0
    t = "plaster"
    out = [
        F.side(-a, turn, 0, foot, top, t, -1),
        F.side(a, turn, 0, foot, top, t, 1),
        F.side(-b, end, turn, foot, top, t, -1),
        F.side(b, end, turn, foot, top, t, 1),
    ]
    out += [F.wall(-b, -a, foot, top, turn, t), F.wall(a, b, foot, top, turn, t)]  # the step, seen from the south
    out += [F.wall(-a, -6, foot, top, 0, t), F.wall(6, a, foot, top, 0, t), F.wall(-6, 6, 7.5, top, 0, t)]  # the south wall and its doorway
    north = [
        F.wall(-b, -3, foot, top, 187.0, t),
        F.wall(3, b, foot, top, 187.0, t),
        F.wall(-3, 3, foot, BALCONY, 187.0, t),
        F.wall(-3, 3, BALCONY + 8, top, 187.0, t),
    ]
    out += [moved(w, turn=180.0) for w in north]
    # the thickness of the walls in the two openings
    out += [F.side(-6, -0.6, 0, 0, 7.5, t, 1), F.side(6, -0.6, 0, 0, 7.5, t, -1), F.level(-6, 6, -0.6, 0, 7.5, t, up=False)]
    out += [
        F.side(-3, -187, -186.4, BALCONY, BALCONY + 8, t, 1),
        F.side(3, -187, -186.4, BALCONY, BALCONY + 8, t, -1),
        F.level(-3, 3, -187, -186.4, BALCONY + 8, t, up=False),
    ]
    return [(t, F.joined(out))]


@model
def roof(which):
    """over the skin; a model of its own, because it throws no shadow: the sun lights the hall through it"""
    a, b, top, turn = 15 - SKIN, 24 - SKIN, CEILING + 0.9, -(120.45 + SKIN)
    return [("plaster", F.joined([F.level(-a, a, turn, 0, top, "plaster"), F.level(-b, b, -187.0, turn, top, "plaster")]))]


COVES = {"119853": 119.853, "65947": 65.947, "48000": 48.0, "30000": 30.0, "9000": 9.0}
for _n, _w in COVES.items():
    MODELS["cove_" + _n] = lambda which, w=_w: [("mahogany", F.cove(-w / 2, w / 2, COVE_Y, COVE_OUT, COVE_R, "mahogany", 10 if which == "near" else 6))]


def whole(maker, which):
    """what a maker gives; nothing when one of its pieces is not made yet: the grey box stays there, in its plain colours (plain.py)"""
    lacking.clear()
    parts = maker(which)
    return [] if lacking - SPARE else total(parts)


def made(name, which):
    return whole(MODELS[name], which)


if __name__ == "__main__":
    print(len(MODELS), "models")
    for n in MODELS:
        print("%-22s near %6d  far %6d" % (n, *(sum(len(s) for _, s in made(n, w)) for w in ("near", "far"))))
