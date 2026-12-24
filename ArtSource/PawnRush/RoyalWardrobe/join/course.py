"""The way through the hall and its machines: the terraces with their closets, the two lanes of jewel chests, the shears, the ironing board, the robe rails,
the maids. Every model hangs on a grey object of the builder's (ROWS says which) and keeps to the shape that is judged: what is walked on, held or hit stays
the grey box's own; a model only lies over it.

MODELS holds a maker for every model, as in hall.py: made(name, which) -> [(material, soup)]. Frame of a model: the grey object's own, seen by whoever looks
north: x east, y up, z toward the viewer (= - the game's z). Models of what never moves stand in the section's frame, each about a point of its own (`at`).
"""

import re

import atlas as A
import flats as F
import hall as H
import kit as K
import numpy as np
from grey import Grey
from hall import before, moved, moulding, total, use

import soup as S

MODELS, ROWS = {}, []
_grey = []


def grey():
    if not _grey:
        _grey.append(Grey())
    return _grey[0]


class Row:
    """anchor: the path of a grey object ("": the section itself; #n behind it: the n-th of that path, from 0); at, yaw (degrees), flip: how the model lies in
    its frame; hides: which grey objects' pictures it replaces (patterns that fit the whole name, but for a number at its end)"""

    def __init__(self, anchor, model, at=(0, 0, 0), yaw=0.0, flip=False, hides=()):
        self.anchor, self.model, self.at, self.yaw, self.flip = anchor, model, tuple(at), yaw, flip
        self.hides = (hides,) if isinstance(hides, str) else tuple(hides)


def on(anchor, model, make=None, **more):
    """hangs a model on a grey object; make: its maker, when it has not been given one yet"""
    if make is not None and model not in MODELS:
        MODELS[model] = make
    ROWS.append(Row(anchor, model, **more))


def fixed(model, at, hides, make):
    """a model of what never moves, about `at` in the section (x east, y up, z north, as the builder counts)"""
    on("", model, make, at=(at[0], at[1], -at[2]), hides=hides)


# ---------------------------------------------------------------- tools


def spun(parts, m, at=(0, 0, 0)):
    """parts turned by a rotation matrix and moved"""
    m = np.asarray(m, np.float32)
    return [(k, K.shift(S.Soup(s.P @ m.T, s.N @ m.T, s.UV), at)) for k, s in parts]


def about(axis, degrees):
    a = np.radians(degrees)
    c, s = np.cos(a), np.sin(a)
    return {
        "x": np.array([[1, 0, 0], [0, c, -s], [0, s, c]]),
        "y": np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]]),
        "z": np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]]),
    }[axis]


def put(parts, at=(0, 0, 0), size=1.0, flip=False, turn=0.0):
    return [(m, moved(s, at, size, flip, turn)) for m, s in parts]


def both(parts):
    """front and back: the same once more, turned about y"""
    return parts + put(parts, turn=180.0)


def grid_uv(P, n, tile):
    """a tile laid on in metres, along the two axes a face lies in"""
    k = np.abs(n).argmax(-1)
    u = np.where((k == 0)[..., None], -P[..., 2:3], P[..., 0:1])
    v = np.where((k == 1)[..., None], -P[..., 2:3], P[..., 1:2])
    return np.concatenate([u, v], -1) / F.METRES[tile]


def skin(names, at, top=None, sides=None, under=None, ends=None):
    """the grey solids' own faces with tiles on them: for floors, and the walls of the holes in them. names: a pattern for the whole name; at: the model's own
    middle in the section (x, y, z north); ends: (z, tile) for those of its sides that lie as far as that from the middle"""
    out = []
    want = re.compile(names)
    o3 = np.array([at[0], at[1], -at[2]], np.float32)
    for o in grey().objects:
        if o["mesh"] < 0 or not want.fullmatch(o["name"]):
            continue
        P, N, _ = grey().triangles(o)
        flip = np.array([1, 1, -1.0])
        P, N = (P * flip)[:, ::-1].astype(np.float32), (N * flip)[:, ::-1].astype(np.float32)
        ny = N[:, :, 1].mean(1)
        end = np.abs(np.abs(P[..., 2] - o3[2]) - ends[0]).max(1) < 0.02 if ends else np.zeros(len(P), bool)
        for tile, k in ((top, ny > 0.7), (sides, (np.abs(ny) <= 0.7) & ~end), (under, ny < -0.7), (ends and ends[1], (np.abs(ny) <= 0.7) & end)):
            if tile and k.any():
                p, n = P[k], N[k]
                m = np.repeat(n.mean(1, keepdims=True), 3, 1)
                out.append((tile, S.Soup(p - o3, n, grid_uv(p, m, tile).astype(np.float32))))
    return total(out)


def boxes(names):
    """[(name, lo, hi)] of the grey solids in the section (x east, y up, z north)"""
    out = []
    for o in grey().objects:
        if o["mesh"] >= 0 and re.fullmatch(names, o["name"]):
            P = grey().triangles(o)[0].reshape(-1, 3)
            out.append((o["name"], P.min(0), P.max(0)))
    return out


def facade(which, wide, y0, y1, rows=None, top=0.42, foot=0.45, out=0.07):
    """a panelled front `wide` across x from y0 to y1, on the plane z = 0: rows of shut doors between a skirting and a moulded top edge"""
    tall = y1 - y0
    foot, top = min(foot, tall * 0.18), min(top, tall * 0.2)
    rows = rows or max(1, int(round((tall - foot - top) / 3.4)))
    n = max(1, int(round(wide / (1.95 if tall > 3 else 1.5))))
    h = (tall - foot - top) / rows
    parts = [("mahogany", F.wall(-wide / 2, wide / 2, y0, y1, 0.0, "mahogany", turn=True))]
    for r in range(rows):
        for i in range(n):
            x, y = (i + 0.5 - n / 2) * wide / n, y0 + foot + r * h
            parts += before("door", which, (x, y), wide / n / K.DOOR[0] * (-1) ** (i % 2) * 0.985, h * 0.985 / K.DOOR[1], out, -0.08)
    return parts + moulding(which, wide, y0, y0 + foot, -0.08, out + 0.02, down=True) + moulding(which, wide, y1 - top, y1 - 0.01, -0.08, out + 0.03)


def balustrade(which, long, posts=(True, True)):
    """a rail 1.2 m high and .3 m thick along x, both its sides the same, y 0 the floor; posts: at which ends it has one"""
    foot, cap = 0.16, 0.2
    out = both(moulding(which, long, 0.0, foot, -0.02, 0.14) + moulding(which, long, 1.2 - cap, 1.2, -0.02, 0.15))
    n = max(1, int(round(long / 0.62)))
    for i in range(n):
        x = (i + 0.5 - n / 2) * long / n
        k = (1.2 - cap - foot + 0.03) / K.BALUSTER
        out += use("baluster", which, (x, foot - 0.015, 0), (k * 0.7, k, k * 0.7), turn=(i * 67) % 360)
    for side, there in zip((-1, 1), posts):
        if there:
            out += use("newel", which, (side * (long / 2 - 0.16), 0, 0), (0.62, 0.86, 0.62))
    return total(out)


def rod(which, length, thick, at=(0, 0, 0), along="x"):
    """a round gold bar about `at`"""
    p = use("rod", which, (0, 0, 0), (length / K.ROD[0], thick / K.ROD[1], thick / K.ROD[1]))
    if along != "x":
        p = spun(p, about("y", 90) if along == "z" else about("z", 90))
    return put(p, at)


def ball(which, thick, at):
    return use("ball", which, at, thick)


def cup(which, at, wide, tall):
    """a gold cup for a cue's light (a ball that floats over its place in the grey box); at: its foot"""
    return use("cup", which, at, (wide / K.CUP[0], tall / K.CUP[1], wide / K.CUP[0]))


def lamp(which, tall, wide=0.5, at=(0, 0, 0)):
    """a gold post with a cup, for a cue's light that stands free; at: its foot"""
    return use("lamp_post", which, at, (wide / K.LAMP[0], tall / K.LAMP[1], wide / K.LAMP[0]))


# ---------------------------------------------------------------- course 1: the terraces

STOREY = 2.4
CLOSETS = ((-10.5, -3.5, 3.5, 10.5), (-7.0, 0.0, 7.0), (-3.5, 3.5))
ROBES = ("mantle", "gown", "uniform", "robe", "coat")


def storey(which, k):
    """a storey's front: the closets with their ladders and robes, the panelled piers between them, the edge of the gallery over them. About its floor's middle
    on its front"""
    out = []
    y1, clear, deep = STOREY, STOREY - 0.2, 2.1
    xs = CLOSETS[k]
    edges = [-15.0] + [e for x in xs for e in (x - 2.2, x + 2.2)] + [15.0]
    for a, b in zip(edges[::2], edges[1::2]):
        if b - a > 0.3:
            out += put(facade(which, b - a, 0.0, clear, rows=1, top=0.2, foot=0.3), ((a + b) / 2, 0, 0))
    for i, x in enumerate(xs):
        out += use("closet", which, (x, 0, 0.0))
        out += [
            ("niche", F.wall(x - 2.2, x + 2.2, 0, clear, -deep, "niche")),
            (
                "mahogany",
                F.joined(
                    [
                        F.side(x - 2.2, -deep, 0, 0, clear, "mahogany", 1),
                        F.side(x + 2.2, -deep, 0, 0, clear, "mahogany", -1),
                        F.level(x - 2.2, x + 2.2, -deep + 0.96, 0, clear, "mahogany", up=False),
                    ]
                ),
            ),
        ]
        out += rod(which, 4.4, 0.07, (x, clear - 0.13, -0.5))
        for j, side in enumerate((-1.78, -1.28, 1.28, 1.78)):  # to the sides, so that the ladder shows
            g = ROBES[(3 * i + 2 * k + j) % len(ROBES)]
            out += use(g, "far", (x + side, clear - 0.13, -0.72), (0.40, 0.42, 0.40), turn=(-1 if side < 0 else 1) * -18.0)
    out += moulding(which, 30.0, y1 - 0.4, y1 - 0.005, -0.2, 0.09)
    return out


for _k in range(3):
    fixed(
        "storey_%d" % (_k + 1),
        (0, STOREY * _k, 8 + 3 * _k),
        ("RW storey %d pier \\d" % (_k + 1), "RW wardrobe %d-\\d back" % (_k + 1), "RW hanging robe"),
        lambda which, k=_k: storey(which, k),
    )
    for _i, _x in enumerate(CLOSETS[_k]):
        fixed("ladder", (_x, STOREY * _k, 8 + 3 * _k + 2.1), ("Climb ladder %d-%d" % (_k + 1, _i + 1),), lambda which: use("ladder", which))
fixed(
    "terraces",
    (0, 0, 8.5),
    ("RW doorway", "RW gallery .*", "RW storey \\d base"),
    lambda which: skin("RW doorway|RW gallery .*|RW storey \\d base", (0, 0, 8.5), top="marble_cream"),
)


def terraces_back(which):
    """what the top gallery stands on, seen from the lanes: panelled, with the two housings behind its closets. About the gallery's north edge on the ground"""
    out = put(facade(which, 30.0, 0.0, 7.2, rows=2), turn=180.0)
    for x in (-3.5, 3.5):
        out += put(facade(which, 4.4, 4.6, 7.2, rows=1), (x, 0, -1.5), turn=180.0)
        out += put(facade(which, 1.5, 4.6, 7.2, rows=1), (x - 2.2, 0, -0.75), turn=-90.0) + put(
            facade(which, 1.5, 4.6, 7.2, rows=1), (x + 2.2, 0, -0.75), turn=90.0
        )
        out += [
            ("mahogany", F.level(x - 2.2, x + 2.2, -1.5, 0, 4.6, "mahogany", up=False)),
            ("marble_cream", F.level(x - 2.2, x + 2.2, -1.5, 0, 7.2, "marble_cream")),
        ]
    return out


fixed("terraces_back", (0, 0, 17), ("RW wardrobe 3-\\d pile housing",), terraces_back)


def lane_board(which):
    """the board from the top gallery onto a lane's first chest, 6.2 x 1.5 m; about its middle, y 0 its top"""
    out = [("marble_cream", F.level(-3.1, 3.1, -0.75, 0.75, 0.0, "marble_cream")), ("mahogany", F.level(-3.1, 3.1, -0.75, 0.75, -1.0, "mahogany", up=False))]
    for turn, x in ((-90.0, -3.1), (90.0, 3.1)):
        out += put([("mahogany", F.wall(-0.75, 0.75, -1.0, 0, 0, "mahogany"))] + moulding(which, 1.5, -0.45, -0.005, -0.08, 0.06), (x, 0, 0), turn=turn)
    return out


for _s, _x in (("W", -7.5), ("E", 7.5)):
    fixed("lane_board", (_x, 7.2, 17.75), "RW lane board " + _s, lane_board)


def roof_door(which):
    """the trapdoor in a gallery, 2.36 x .84 m, hinged on its edge x = 0 (it lies toward -x), its top y 0; the same from below"""
    lay = lambda s: spun(s, about("z", 90))  # noqa: E731  (the door's height along -x)
    p = lay(before("door", which, (0, -1.18), 0.80 / K.DOOR[0], 2.36 / K.DOOR[1], 0.0, -0.1))
    up = spun(p, about("x", -90), (-1.2, 0, 0))
    down = spun(p, about("x", 90), (-1.2, -0.2, 0))
    rim = [
        ("mahogany", S.Soup(q.P, q.N, q.UV))
        for q in (
            F.wall(-2.38, -0.02, -0.2, 0, 0.4, "mahogany"),
            moved(F.wall(0.02, 2.38, -0.2, 0, 0.4, "mahogany"), turn=180.0),
            moved(F.wall(-0.4, 0.4, -0.2, 0, 2.38, "mahogany"), turn=-90.0),
            moved(F.wall(-0.4, 0.4, -0.2, 0, -0.02, "mahogany"), turn=90.0),
        )
    ]
    return up + down + rim


for _k, _xs in enumerate(CLOSETS):
    for _s, _x in enumerate(_xs):
        _west = _x < -0.01
        on("RW roof door %d-%d" % (_k + 1, _s + 1), "roof_door", roof_door, yaw=180.0 if _west else 0.0, hides="RW roof door board")


def pile(which):
    """hat boxes piled up behind a closet, 4.24 x 2.1 x 2.1 m: they come out of its back wall. About the wall's foot, toward the viewer in front of it"""
    out = []
    for r in range(3):
        for i in range(4):
            for d in range(2 if r == 2 else 1):
                size = 1.02 - 0.06 * ((i * 5 + r * 3) % 3)
                out += use(
                    "hat_box",
                    which if d == 0 else "far",
                    ((i - 1.5) * 1.06, 0.03 + r * 0.7, -0.15 - 0.53 - d * 1.05),
                    (size / K.HAT_BOX[0], 0.7 / K.HAT_BOX[1], size / K.HAT_BOX[0]),
                    turn=(i * 77 + r * 140) % 360,
                )
    return out


for _k, _xs in enumerate(CLOSETS):
    for _s in range(len(_xs)):
        on("RW hat-box pile %d-%d" % (_k + 1, _s + 1), "pile", pile, hides=("RW hat-box pile body", "RW hat box"))


def rack(which):
    """the rolling rack, 1.6 m long along x, and the little maid who pushes it"""
    return use("rack", which) + use("maid", which, (-1.27, 0, 0), 1.02 / K.MAID, turn=90.0)


for _k in range(3):
    on("RW garment rack %d" % _k, "rack", rack, hides=("RW garment rack body", "RW rack rail", "RW rack maid", "RW rack maid head"))


# ---------------------------------------------------------------- course 2: the chests

FLOOR = 7.2  # the chests' floors, the landing, the table
INSIDE, HALF = 3.1, 3.5
#        from, to (z north), how high its walls rise over the floor, half of the opening in its south end and in its north end (None: no end wall)
CHESTS = {
    "W1": (18.5, 35.5, 1.2, None, 1.5),
    "W2": (49.4, 58.4, 1.2, 1.5, 0.8),
    "W3": (67.9, 81.0, 1.2, 0.95, 1.5),
    "E1": (18.5, 33.0, 1.2, None, 1.5),
    "E2": (46.9, 56.9, 0.35, 1.5, 0.8),
    "E3": (64.9, 81.0, 0.0, None, None),
}
LANE = {"W": -7.5, "E": 7.5}


def back_to_front(s):
    """mirrored in z"""
    k = np.float32([1, 1, -1])
    return S.Soup((s.P * k)[:, ::-1], (s.N * k)[:, ::-1], s.UV[:, ::-1])


def lengthwise(which, end, mid, long, end_long, mid_long, ends=(None, None), shape=None, even=False):
    """a long thing along z out of its end (z = 0 its outer face, the rest toward -z) and a stretch of its middle (about z = 0), which is repeated, every
    second time back to front, so that what meets is the same cut; ends: what is done to the south end (at +z) and to the north end; shape: to all of it"""
    if not (H.there(end) and H.there(mid)):
        return []
    inner = long - 2 * end_long
    n = max(1, int(round(inner / mid_long)))
    if even:
        n = max(2, 2 * int(round(inner / mid_long / 2)))
    step = inner / n
    m, e = A.use(end, which)
    _, c = A.use(mid, which)
    out = []
    for north, change in enumerate(ends):
        s = change(e) if change else e
        s = K.shift(s, (0, 0, long / 2))
        out.append(back_to_front(s) if north else s)
    for i in range(n):
        s = K.scaled(c, (1, 1, step / mid_long * 1.002))
        out.append(K.shift(back_to_front(s) if i % 2 else s, (0, 0, long / 2 - end_long - (i + 0.5) * step)))
    s = F.joined(out)
    return [(m, shape(s) if shape else s)]


def open_end(half):
    """how a chest's end is changed so that its opening is `half` to either side"""
    o = 3.02 if half is None else half
    return lambda s: K.T.spread(s, 0, [-HALF, -INSIDE, -K.CHEST_OPEN, K.CHEST_OPEN, INSIDE, HALF], [-HALF, -INSIDE, -o, o, INSIDE, HALF])


def chest(which, name):
    """a jewel chest on its pedestal, about its middle on the hall's floor"""
    z0, z1, rim, south, north = CHESTS[name]
    long, mid = z1 - z0, (LANE[name[0]], 0, (z0 + z1) / 2)
    top = FLOOR + rim
    low = min(FLOOR, top - 0.05) - (0.0 if rim > 0.5 else 0.3)

    def shape(s):
        s = K.T.spread(s, 1, [0, 4.0, K.CHEST_FLOOR, K.CHEST_RIM, 8.4], [0, 4.0, low, max(low + 0.02, top - (8.4 - K.CHEST_RIM)), top])
        if name == "W2":  # its walls end in a ridge that nobody stands on
            y = s.P[..., 1]
            x = np.abs(np.abs(s.P[..., 0]) - (HALF + INSIDE) / 2) / 0.2
            s.P[..., 1] = np.where((y > top - 0.12) & (np.abs(s.P[..., 0]) > INSIDE - 0.05), y + 0.35 * np.clip(1 - x, 0, 1), y)
        return s

    out = lengthwise(which, "chest_end", "chest_mid", long, K.CHEST_END, K.CHEST_MID, (open_end(south), open_end(north)), shape)
    a, b = -long / 2 + 0.02, long / 2 - 0.02
    climbed = name == "W2"
    lining, high = ("velvet", top) if climbed else ("satin", FLOOR + 0.05)
    out.append((lining, F.joined([F.side(-INSIDE + 0.004, a, b, 4.0, high, lining, 1), F.side(INSIDE - 0.004, a, b, 4.0, high, lining, -1)])))
    out.append(("velvet", F.level(-INSIDE, INSIDE, a, b, 4.01, "velvet")))
    out += skin("RW chest %s (floor.*|notch)" % name + ("|RW staff tray" if climbed else ""), mid, top="satin", sides="satin", ends=(long / 2, "mahogany"))
    if name != "E3":  # its lock, on the side that looks to the middle of the hall
        side = 1 if name[0] == "W" else -1
        out += use("rosette_flat", which, (side * (HALF + 0.02), top - 0.5, 0), 0.9 / K.ROSETTE, turn=side * 90.0)
    if climbed:  # a rail with pegs along the walls that are climbed, and the low balusters beside the way in
        for side in (-1, 1):
            x, y = side * (INSIDE - 0.045), FLOOR + 0.55
            out += rod(which, 7.8, 0.07, (x, y, 0), "z")
            for i in range(15):
                out += ball(which, 0.13, (x - side * 0.015, y - 0.05, -3.7 + i * 7.4 / 14))
    return out


for _n in CHESTS:
    _z0, _z1 = CHESTS[_n][:2]
    _hide = ["RW chest %s( .*)?" % _n, "RW wall ridge \\(RW chest %s.*" % _n]
    if _n == "W2":
        _hide += ["Climb staff wall .", "RW staff wall hook( rail)?", "RW staff tray"]
    fixed("chest_" + _n, (LANE[_n[0]], 0, (_z0 + _z1) / 2), _hide, lambda which, n=_n: chest(which, n))


def lid(which, long):
    """a chest's lid in its hinge's frame, shut: from the hinge (x = 0) toward -x"""
    return put(lengthwise(which, "lid_end", "lid_mid", long, K.LID_END, K.LID_MID, even=True), (-HALF, 0, 0))


LIDS = ("RW lid plank", "RW lid strap", "RW lid end")
for _n in CHESTS:
    if _n != "E3":
        _long = CHESTS[_n][1] - CHESTS[_n][0]
        on("RW chest %s lid" % _n, "lid_%d" % round(_long * 1000), lambda which, w=_long: lid(which, w), yaw=180.0 if _n[0] == "W" else 0.0, hides=LIDS)

# ---- west 1: the rings and the strings of pearls beside them


def ring(which):
    return use("ring", which)


for _i in range(4):
    on("RW ring %d" % (_i + 1), "ring", ring, hides=("RW ring band", "RW ring pin", "RW ring setting"))


def pearl_wall(which):
    """the fence beside a ring that turns in the east: pearls on gold strings between a cushion and a bar, its post, the two wings outside the chest's walls.
    About the chest's middle on its floor"""
    a, b = -INSIDE, 0.5
    out = use("bolster", which, ((a + b) / 2, 0, 0), ((b - a) / K.BOLSTER[0], 0.45 / K.BOLSTER[1], 0.55 / K.BOLSTER[1]))
    out += rod(which, b - a, 0.14, ((a + b) / 2, 2.33, 0))
    x = a + 0.3
    while x < b - 0.1:
        out += rod("far", 1.9, 0.03, (x, 1.38, 0), "y")
        for i in range(6):
            out += use("pearl", which if which == "far" else "near", (x, 0.65 + 0.3 * i, 0), 0.2)
        x += 0.5
    for at, wide in ((b - 0.125, 0.4), (a - 0.4, 0.8), (-a + 0.4, 0.8)):
        out += both(before("pillar", which, (at, 0), wide / 1.86, 2.4 / K.PILLAR[1], 0.2, 0.0))
    return out + cup(which, (b - 0.12, 2.38, 0), 0.34, 0.1)


for _i, _z in enumerate((21.6, 25.4, 29.2, 33.0)):
    _west = _i % 2 == 0
    on("", "pearl_wall", pearl_wall, at=(-7.5, FLOOR, -_z), flip=_west, hides=("RW ring wall .*",))

# ---- between the first chest and the second: hat boxes to jump on


def hat_step(which):
    """a hat box on a stand; about the stand's foot"""
    k = 1.6 / K.HAT_BOX[0]
    out = use("hat_box", which, (0, FLOOR - 1.03, 0), (k, 1.03 / K.HAT_BOX[1], k))
    return out + use("stand", which, (0, 0, 0), (0.62 / K.STAND[0], (FLOOR - 1.0) / K.STAND[1], 0.62 / K.STAND[0]))


for _n, _lo, _hi in boxes("RW hat box [WE]\\d"):
    _c = (_lo + _hi) / 2
    fixed("hat_step", (_c[0], 0, _c[2]), ("RW hat box [WE]\\d.*", "RW hat box (rim|ribbon|bow)"), hat_step)

# ---- west 2: the queen's staff over the pit


def staff(which):
    """turns about y; its orb to the north, its crown to the south"""
    out = rod(which, 4.3, 0.24, along="z")
    out += put(use("staff_orb", which, (0, 0, -2.45)))
    out += use("staff_crown", which, (0, 0, 2.45))
    out += use("hub_head", which, (0, -0.2, 0), (0.8 / K.HUB[0], 0.62 / K.HUB[1], 0.8 / K.HUB[0]))
    for z in (-2.45, 2.45):
        out += use("tassel", which, (0, -0.42, z), 0.34 / K.TASSEL)
    return out


on("RW staff", "staff", staff, hides=("RW staff (hub|hub jewel|shaft|band|collar|jewel|crown|point|tassel cord|tassel|orb|orb band|cross)",))
fixed(
    "staff_spindle",
    (-7.5, 4.0, 53.6),
    ("RW staff spindle.*",),
    lambda which: use("stand", which, (0, 0, 0), (0.7 / K.STAND[0], 2.85 / K.STAND[1], 0.7 / K.STAND[0])),
)

# ---- the scepters that roll between the second chest and the third


def scepter(which, long, orb):
    """rolls about z; its orb in the north, `orb` from its middle; the shaft from -long / 2 to long / 2"""
    out = use("scepter_head", which, (0, 0, -orb))
    a, b = -orb + K.SCEPTER_HEAD, long / 2
    n = max(1, int(round((b - a) / K.SCEPTER_SHAFT)))
    for i in range(n):
        out += use("scepter_shaft", which, (0, 0, a + (i + 0.5) * (b - a) / n), (1, 1, (b - a) / n / K.SCEPTER_SHAFT * 1.002), flip=i % 2 == 1)
    return out


for _s in "WE":
    _at = [o["m"][2, 3] for o in grey().objects if o["path"] == "RW scepter " + _s][0]
    _shaft = [b for b in boxes("RW scepter shaft") if (b[1][0] < 0) == (_s == "W")][0]
    _orb = [b for b in boxes("RW scepter orb") if (b[1][0] < 0) == (_s == "W")][0]
    on(
        "RW scepter " + _s,
        "scepter_" + _s,
        lambda which, w=_shaft[2][2] - _shaft[1][2], o=(_orb[1][2] + _orb[2][2]) / 2 - _at: scepter(which, w, o),
        hides=("RW scepter .*",),
    )

# ---- west 3: the great crown that comes down


def crown(which):
    out = use("great_crown", which)
    up = 1.6 + 3.0
    for i in range(4):  # what it hangs on
        a = np.radians(90 * i + 45)
        p, q = np.array([2.77 * np.sin(a), 1.7, 2.77 * np.cos(a)]), np.array([0, up, 0])
        out += between(which, p, q, 0.09)
    return out + rod(which, 21.5, 0.14, (0, up + 10.75, 0), "y") + ball(which, 0.5, (0, up, 0))


def between(which, p, q, thick, piece="rod"):
    """a bar from p to q"""
    d = np.asarray(q, float) - p
    n = np.linalg.norm(d)
    x = d / n
    y = np.cross([0, 0, 1.0], x) if abs(x[2]) < 0.9 else np.cross([1.0, 0, 0], x)
    y /= np.linalg.norm(y)
    own = K.ROD if piece == "rod" else K.BEAD
    return spun(use(piece, which, (0, 0, 0), (n / own[0], thick / own[1], thick / own[1])), np.stack([x, y, np.cross(x, y)], 1), (np.asarray(p, float) + q) / 2)


on("RW crown", "crown", crown, hides=("RW crown .*",))

# ---- east 1: the tiaras

for _i in range(4):
    on("RW tiara %d" % (_i + 1), "tiara", lambda which: use("tiara", which), hides=("RW tiara .*",))

# ---- east 2: the earrings


def earring_pole(which):
    """about its foot on the chest's floor; 5 m high, a knob on it"""
    k = 0.7 / K.COLUMN[0]
    out = use("column", which, (0, 0, 0), (k, 5.0 / K.COLUMN[1], k))
    return out + ball(which, 0.8, (0, 5.3, 0)) + cup(which, (0, 5.62, 0), 0.5, 0.14)


fixed("earring_pole", (7.5, FLOOR, 51.9), ("RW earring pole.*",), earring_pole)


def earring_arms(which):
    out = use("hub_ring", which, (0, 0, 0), (1.1 / K.HUB_RING[0], 0.32 / K.HUB_RING[1], 1.1 / K.HUB_RING[0]))
    for i in range(2):
        out += put(rod(which, 1.6, 0.16), turn=90.0 * i)
    for i in range(4):
        out += put(ball(which, 0.24, (0, 0, 0.8)), turn=90.0 * i)
    return out


on("RW earring arms", "earring_arms", earring_arms, hides=("RW earring (hub|arm)",))
for _i in range(4):
    on("RW earring %d" % (_i + 1), "earring", lambda which: use("earring", which), hides=("RW earring (ball|cap)",))
    # its chain: one metre long about its middle along z, stretched by the grey box as the drop swings out (about 3 m)
    on("RW earring chain %d" % (_i + 1), "earring_chain", lambda which: earring_chain(which), hides=("RW earring chain link",))


def earring_chain(which):
    out = rod(which, 1.0, 0.05, along="z")
    for i in range(9):
        out += use("pearl", "far", (0, 0, -0.44 + i * 0.11), (0.13, 0.13, 0.13 / 3))
    return out


# ---- east 3: the big trunk


def trunk(which):
    """the trunk's walls over its floor, its dividers and straps, that shake while it is shut; about the middle of its floor"""
    long, tall = 12.5, 2.2
    out = []
    for side in (-1, 1):  # the long walls: the chest's box once more
        out += put(facade(which, long, 0.0, tall, rows=1, top=0.3, foot=0.05, out=0.05), (side * HALF, 0, 0), turn=side * 90.0)
        out.append(("satin", F.side(side * INSIDE, -long / 2, long / 2, 0, tall, "satin", -side)))
        out.append(("mahogany", F.level(min(side * INSIDE, side * HALF), max(side * INSIDE, side * HALF), -long / 2, long / 2, tall, "mahogany")))
        for k in range(4):
            out += put(strap(which, 0.5, tall + 0.06), (side * (HALF + 0.07), 0, long * ((k + 0.5) / 4 - 0.5)), turn=side * 90.0)
        for z, high in ((long / 2 - 0.2, tall), (-long / 2 + 0.2, 1.3)):  # its ends beside the doorways: the south one whole, the north one low
            x = side * (1.5 + INSIDE) / 2
            out += put(both(put(facade(which, INSIDE - 1.5, 0.0, high, rows=1, top=0.2, foot=0.05, out=0.0), (0, 0, 0.2))), (x, 0, z))
    out += use("rosette_flat", which, (-HALF - 0.12, tall - 0.6, 0), 1.2 / K.ROSETTE, turn=-90.0)
    for x in (-1.85, 1.85):
        for z in (-long / 2 + 0.2, long / 2 - 0.2):
            out += cup(which, (x, tall - 0.02, z), 0.42, 0.1)
    return out


def strap(which, wide, tall):
    """a gold band up a wall, about its foot, on the plane z = 0"""
    return use("strap", which, (0, 0, 0), (wide / K.STRAP[0], tall / K.STRAP[1], 1))


on("RW trunk shell", "trunk", trunk, hides=("RW trunk (wall|end|strap|lock)",))


def trunk_dividers(which):
    """the straps one sees the next room of the trunk through, and those over its low north end"""
    out = []
    for i, z in enumerate((3.2, 6.2, 9.2)):
        out += use("lattice", which, ((-1 if i % 2 == 0 else 1) * 0.625, 0, 6.25 - z), (4.95 / K.LATTICE[0], 1.32 / K.LATTICE[1], 1))
    for side in (-1, 1):
        out += use("lattice", which, (side * (1.5 + INSIDE) / 2, 1.3, -6.05), ((INSIDE - 1.5) / K.LATTICE[0], 0.9 / K.LATTICE[1], 1))
    return out


on("RW trunk shell", "trunk_dividers", trunk_dividers, hides=("RW trunk (end strap|divider strap|divider roll)",))


def trunk_lid(which):
    """with a board for either doorway"""
    out = lid(which, 12.5)
    for z in (6.05, -6.05):
        for turn in (0.0, 180.0):
            for i in (-0.5, 0.5):
                out += put(
                    before("door", which, (i * 1.47, 0), 1.45 / K.DOOR[0] * (1 if i < 0 else -1), 2.2 / K.DOOR[1], 0.15, 0.0), (-HALF, -2.2, z), turn=turn
                )
    return out


on("RW trunk lid", "trunk_lid", trunk_lid, hides=LIDS + ("RW trunk door board",))


# ---------------------------------------------------------------- course 3: the landing, the shears, the cutting table


def slab(which, wide, deep, thick=0.45, sides="swen", top="marble_cream"):
    """a floor wide x deep about its middle, y 0 its top, with a moulded edge on the sides told (s toward the viewer)"""
    out = [(top, F.level(-wide / 2, wide / 2, -deep / 2, deep / 2, 0.0, top))]
    for side, long, at, turn in (
        ("s", wide, (0, 0, deep / 2), 0.0),
        ("n", wide, (0, 0, -deep / 2), 180.0),
        ("e", deep, (wide / 2, 0, 0), 90.0),
        ("w", deep, (-wide / 2, 0, 0), -90.0),
    ):
        if side in sides:
            out += put(moulding(which, long, -thick, -0.004, -0.1, 0.07), at, turn=turn)
    return out


def tongue(which, long):
    """the end of a floor that runs out under a rail, 6 m wide, a metre thick; `long` along z about its middle, y 0 its top"""
    out = slab(which, 6.0, long)
    out += [
        (
            "mahogany",
            F.joined(
                [
                    F.wall(-3, 3, -1, 0, long / 2, "mahogany"),
                    moved(F.wall(-3, 3, -1, 0, long / 2, "mahogany"), turn=180.0),
                    F.side(3, -long / 2, long / 2, -1, 0, "mahogany", 1),
                    F.side(-3, -long / 2, long / 2, -1, 0, "mahogany", -1),
                    F.level(-3, 3, -long / 2, long / 2, -1, "mahogany", up=False),
                ]
            ),
        )
    ]
    return out


def landing(which):
    """22 x 5 m, 7.2 high, where the two lanes end; about its middle on the hall's floor"""
    out = put(slab(which, 22.0, 5.0, sides=""), (0, FLOOR, 0))
    out += put(facade(which, 8.0, 0.0, FLOOR, rows=2), (0, 0, 2.5)) + put(facade(which, 22.0, 0.0, FLOOR, rows=2), (0, 0, -2.5), turn=180.0)
    for side in (-1, 1):
        out += put(facade(which, 5.0, 0.0, FLOOR, rows=2), (side * 11, 0, 0), turn=side * 90.0)
        out.append(("mahogany", F.wall(min(side * 4, side * 11), max(side * 4, side * 11), 0.0, FLOOR, 2.49, "mahogany")))
    return out


fixed("landing", (0, 0, 83.5), ("RW landing",), landing)


def table(which):
    """the cutting table, 14 x 5 m, 7.2 high; about its middle on the hall's floor"""
    out = put(slab(which, 14.0, 5.0, sides=""), (0, FLOOR, 0))
    for wide, x, z, turn in ((14.0, 0, 2.5, 0.0), (14.0, 0, -2.5, 180.0), (5.0, 7, 0, 90.0), (5.0, -7, 0, -90.0)):
        out += put(facade(which, wide, 0.0, FLOOR, rows=2), (x, 0, z), turn=turn)
    return out


fixed("table", (0, 0, 121.5), ("RW cutting table",), table)
fixed("tongue_2000", (0, FLOOR, 125.0), ("RW cutting table tongue N",), lambda which: tongue(which, 2.0))


def rails():
    """every railing of the grey box: (name, middle in the section, length, whether it runs along z)"""
    out = []
    for n, lo, hi in boxes("RW .* cap"):
        if "earring" in n or "chest" in n:
            continue
        size, c = hi - lo, (lo + hi) / 2
        out.append((n[:-4], np.array([c[0], hi[1] - 1.2, c[2]]), float(max(size[0], size[2])), size[2] > size[0]))
    return out


for _n, _c, _long, _z in rails():
    on(
        "",
        "rail_%d" % round(_long * 1000),
        lambda which, w=_long: balustrade(which, w),
        at=(_c[0], _c[1], -_c[2]),
        yaw=90.0 if _z else 0.0,
        hides=re.escape(_n) + " (foot|plinth|cap|baluster)",
    )


def shear_arm(which):
    """the right arm of a pair of shears about its screw, its blade to the north; it lies .4 m thick under y = 0"""
    return use("shear_blade", which) + use("shear_handle", which)


for _i in (1, 2):
    for _s in "RL":
        on("RW shears %d arm %s" % (_i, _s), "shear_arm", shear_arm, flip=_s == "L", hides=("RW shears (blade|shank|loop)",))


def shear_boss(which):
    """the round over the screw, six metres wide, on its post; about the post's foot"""
    out = use("shear_screw", which, (0, FLOOR + 0.02, 0))
    out += use("stand", which, (0, 0, 0), (1.9 / K.STAND[0], (FLOOR - 0.5) / K.STAND[1], 1.9 / K.STAND[0]))
    return out + lamp(which, 1.62, at=(0, FLOOR + 0.2, 0))


for _n, _lo, _hi in boxes("RW shears boss \\d"):
    _c = (_lo + _hi) / 2
    fixed("shear_boss", (0, 0, _c[2]), ("RW shears (boss \\d|screw post|screw head|screw lamp post)",), shear_boss)
for _n, _lo, _hi in boxes("RW shears lamp post"):
    _c = (_lo + _hi) / 2
    fixed("lamp", (_c[0], _lo[1], _c[2]), ("RW shears lamp post",), lambda which: lamp(which, 1.62))

# ---------------------------------------------------------------- course 4: the rails of robes, the ironing board between them


def robe_rail(which, n):
    """a round bar that climbs as it turns, its four spokes, its hub on the hall's floor; about the hub's foot"""
    bars = np.array([(lo + hi) / 2 for _, lo, hi in boxes("RW robe rail %d bar" % n)])
    hub = [b for b in boxes("RW robe rail %d hub" % n)][0]
    c = np.array([(hub[1][0] + hub[2][0]) / 2, 0, (hub[1][2] + hub[2][2]) / 2])
    q = (bars - c) * [1, 1, -1]
    ends = (q + np.roll(q, 1, 0)) / 2
    out = []
    for i in range(len(q)):
        a, b = ends[i], ends[(i + 1) % len(q)]
        d = (b - a) * 0.02
        out += between(which, a - d, b + d, 0.2)
    top = hub[2][1]
    k = 1.1 / K.COLUMN[0]
    out += use("column", which, (0, 0, 0), (k, (top - 0.6) / K.COLUMN[1], k)) + ball(which, 1.25, (0, top - 0.35, 0))
    for _, lo, hi in boxes("RW robe rail %d spoke" % n):
        m = ((lo + hi) / 2 - c) * [1, 1, -1]
        far = np.array([2 * m[0], m[1], 2 * m[2]])
        out += between(which, np.array([0, m[1], 0]), far, 0.18)
        out += use("hub_ring", which, (0, m[1], 0), (1.45 / K.HUB_RING[0], 0.4 / K.HUB_RING[1], 1.45 / K.HUB_RING[0]))
    return total(out)


for _i in (1, 2):
    _h = boxes("RW robe rail %d hub" % _i)[0]
    fixed("robe_rail_%d" % _i, (0, 0, (_h[1][2] + _h[2][2]) / 2), ("RW robe rail %d (bar|spoke|hub)" % _i,), lambda which, n=_i: robe_rail(which, n))


def hanger(which):
    """what rides on the bar; about the robe's hem (the robe is 3.2 m high, the bar at 4.75)"""
    return use("hanger", which, (0, 3.2, 0))


def robe_top(which):
    """the board on a robe's shoulders that a climber stands on, 1.6 x 1 m"""
    out = [("velvet", F.level(-0.8, 0.8, -0.5, 0.5, 3.2, "velvet"))]
    for wide, at, turn in ((1.6, (0, 3.2, 0.5), 0.0), (1.6, (0, 3.2, -0.5), 180.0), (1.0, (0.8, 3.2, 0), 90.0), (1.0, (-0.8, 3.2, 0), -90.0)):
        out += put(rod(which, wide, 0.12), (at[0], at[1] - 0.055, at[2]), turn=turn)
    return out


for _k in range(8):
    for _r, _what in ((1, "cape"), (2, "ball_gown")):
        on("RW hanger %d-%d" % (_r, _k + 1), "hanger", hanger, hides=("RW hanger (trolley|hook|shoulder)",))
        on(
            "RW robe %d-%d" % (_r, _k + 1),
            _what,
            lambda which, w=_what: use(w, which) + robe_top(which),
            yaw=180.0,
            hides=("RW hanger shelf", "RW cape .*", "RW cape", "RW gown .*"),
        )


def perfume(which):
    """a scent bottle with its hose, its nozzle's tip at zero, looking away from the viewer"""
    out = use("scent_bottle", which, (0, 0, 1.6))
    return out + cup(which, (0, 0.42, 1.6), 0.62, 0.2)


for _r in (1, 2):
    for _s in "WE":
        on("RW perfume %d-%s" % (_r, _s), "perfume", perfume, hides=("RW perfume bottle",))
        on("RW perfume %d-%s/RW perfume bulb" % (_r, _s), "bulb", lambda which: use("scent_bulb", which), hides=("RW perfume bulb",))


def board(which):
    """the ironing board, 18 x 26.8 m with its narrow nose to the north, 12 m up, on two pairs of crossed legs; about its middle on the hall's floor"""
    y, z0, nose, z1, half, tip = 12.0, 138.8, 159.6, 165.6, 9.0, 4.5
    mid = (z0 + z1) / 2
    p = lambda x, z: (x, mid - z)  # noqa: E731  (in the model's own x and z)
    around = [p(-half, z0), p(half, z0), p(half, nose), p(tip, z1), p(-tip, z1), p(-half, nose)]
    tri = np.array([[around[0], around[i], around[i + 1]] for i in range(1, 5)])
    P = np.stack([tri[..., 0], np.full(tri.shape[:2], y), tri[..., 1]], -1)
    up = np.broadcast_to(np.float32([0, 1, 0]), P.shape)
    out = [("velvet", F.facing(S.Soup(P.astype(np.float32), up.copy(), (tri / F.METRES["velvet"]).astype(np.float32))))]
    P2 = P - [0, 0.8, 0]
    out.append(("mahogany", F.facing(S.Soup(P2.astype(np.float32), -up, (tri / F.METRES["mahogany"]).astype(np.float32)))))
    for a, b in zip(around, around[1:] + around[:1]):
        a, b = np.array([a[0], y, a[1]]), np.array([b[0], y, b[1]])
        d = b - a
        long, turn = float(np.hypot(d[0], d[2])), np.degrees(np.arctan2(-d[2], d[0]))
        edge = [("mahogany", F.wall(-long / 2, long / 2, -0.8, 0, 0, "mahogany"))] + moulding(which, long, -0.8, -0.02, -0.1, 0.09, down=True)
        out += put(edge, (a + b) / 2, turn=turn)
    for z in (z0 + 5, nose - 2):
        for s in (-1, 1):
            foot, head = np.array([-s * 5.9, 0.1, mid - z - s * 0.35]), np.array([s * 5.9, 11.25, mid - z - s * 0.35])
            out += beam_between(which, foot, head, 0.62)
        for x in (-6, 6):
            out += use("stand", which, (x, 0, mid - z), (1.5 / K.STAND[0], 0.36 / K.STAND[1], 1.5 / K.STAND[0]))
    return out + between(which, np.array([0, 5.6, mid - z0 - 5]), np.array([0, 5.6, mid - nose + 2]), 0.4)


def beam_between(which, p, q, thick):
    """a square mahogany bar from p to q (in a plane z = const), the same from the front and the back"""
    d = q - p
    long, a = float(np.linalg.norm(d)), np.degrees(np.arctan2(d[1], d[0]))
    bar = both(moulding(which, long, -thick / 2, 0.0, -0.02, thick / 2, down=True) + moulding(which, long, 0.0, thick / 2, -0.02, thick / 2))
    return spun(bar, about("z", a), (p + q) / 2)


fixed("board", (0, 0, 152.2), ("RW ironing board( nose| leg| foot| bar| cover)?",), board)
fixed("tongue_3400", (0, 12.0, 137.1), ("RW ironing board tongue S",), lambda which: tongue(which, 3.4))
fixed("tongue_2000", (0, 12.0, 166.6), ("RW ironing board tongue N",), lambda which: tongue(which, 2.0))


def gown_on_board(which):
    import dress

    s = dress.load()
    return [("dress", K.shift(s, (0, 0, 151.8)))]


fixed("dress", (0, 12.0, 151.8), ("RW dress .*",), gown_on_board)
for _r in range(6):
    for _c in range(9):
        on("RW ridge %d-%d" % (_r + 1, _c + 1), "wrinkle", lambda which: use("wrinkle", which), flip=(_r + _c) % 2 == 1, hides=("RW ridge body",))
for _i in range(3):
    on("RW iron %d" % (_i + 1), "iron", lambda which: use("iron", which), hides=("RW iron (body|nose|sole|handle|handle post)",))

# ---------------------------------------------------------------- the last platform and the gate


def last_platform(which):
    """16 x 6.6 m and 16.8 high: its front is two of the walls' wardrobes; about its middle on the hall's floor"""
    y = 16.8
    out = put(slab(which, 16.0, 6.6, sides=""), (0, y, 0))
    front = (
        [("mahogany", F.wall(-8, 8, 15.2, y, 0, "mahogany"))]
        + moulding(which, 16.0, 14.95, 15.9, -0.15, 0.06)
        + moulding(which, 16.0, 15.9, y - 0.004, -0.1, 0.09)
    )
    for x in (-7.25, 0, 7.25):
        front += put(H.MODELS["pier_35"](which), (x, 0, -0.26))
    for i, x in enumerate((-3.625, 3.625)):
        for name in ("bay_north", "low_narrow_%d" % (1 + i), "high_narrow_%d" % (2 - i)):
            front += put(H.MODELS[name](which), (x, 0, -0.18), (5.75 / 5.625, 1, 1))
    out += put(front, (0, 0, 3.3))
    for side in (-1, 1):
        out += put(facade(which, 6.6, 0.0, y, rows=4), (side * 8, 0, 0), turn=side * 90.0)
    return out


fixed("last_platform", (0, 0, 183.7), ("RW last platform",), last_platform)
fixed("tongue_3400", (0, 16.8, 178.7), ("RW last platform tongue S",), lambda which: tongue(which, 3.4))


def gate(which):
    """the gate's gold frame, 6 m wide and 8 high, about its sill's middle on the wall's face, and what its cue hangs on; toward the viewer in the hall"""
    out = []
    for x in (-3.15, 3.15):
        out += rod(which, 8.0, 0.28, (x, 4.0, 0.15), "y") + ball(which, 0.5, (x, 0.2, 0.15)) + ball(which, 0.5, (x, 8.0, 0.15))
    out += rod(which, 6.6, 0.28, (0, 8.1, 0.15))
    return out + rod(which, 0.5, 0.07, (0, 7.9, 0.4), "y")


on("RW gate", "gate", gate, hides=("RW gate frame .",))

# ---------------------------------------------------------------- the maids beside the rails

for _i in range(4):
    on("RW hall/RW hall maids/RW hall maid#%d" % _i, "maid", lambda which: use("maid", which), yaw=180.0, hides=())


def stool(which):
    """a maid's stool, 9.2 m wide and 4.8 high: eight sides of shut doors under a round top; about its foot"""
    out, r = [], 4.25
    wide = 2 * r * np.tan(np.pi / 8)
    for i in range(8):
        out += put(put(facade(which, wide, 0.0, 4.8, rows=1, top=0.5, foot=0.5, out=0.05), (0, 0, r)), turn=45.0 * i)
    a = np.radians(np.arange(9) * 45 + 22.5)
    R = r / np.cos(np.pi / 8)
    tri = np.array([[(0, 0), (R * np.cos(a[i]), R * np.sin(a[i])), (R * np.cos(a[i + 1]), R * np.sin(a[i + 1]))] for i in range(8)])
    P = np.stack([tri[..., 0], np.full(tri.shape[:2], 4.79), tri[..., 1]], -1).astype(np.float32)
    out.append(("velvet", F.facing(S.Soup(P, np.broadcast_to(np.float32([0, 1, 0]), P.shape).copy(), (tri / F.METRES["velvet"]).astype(np.float32)))))
    return out


for _i in range(2):
    on("RW hall/RW hall maids/RW hall maid stool#%d" % _i, "stool", stool, hides=())

# ---------------------------------------------------------------- the cues that float over what they belong to: a gold cup under each

for _o in grey().objects:
    _n = _o["path"]
    if not _n.startswith("Cue ") or "/" in _n:
        continue
    _P = grey().triangles(_o)[0].reshape(-1, 3)
    _c, _wide = (_P.min(0) + _P.max(0)) / 2, float(np.ptp(_P[:, 0]))
    if _n.startswith("Cue scepter SE"):  # over the low wall of the earrings' chest: on a post
        fixed("cue_post", (_c[0], 7.55, _c[2]), (), lambda which: lamp(which, 0.98, 0.42))
    elif _n.startswith(("Cue scepter", "Cue crown")):
        fixed("cue_cup_%d" % round(_wide * 100), (_c[0], _c[1], _c[2]), (), lambda which, w=_wide: cup(which, (0, -w / 2 - 0.12, 0), w * 1.05, 0.2))


def made(name, which):
    return H.whole(MODELS[name], which)


if __name__ == "__main__":
    print(len(MODELS), "models on", len(ROWS), "places")
    for n in MODELS:
        print("%-22s near %6d  far %6d" % (n, *(sum(len(s) for _, s in made(n, w)) for w in ("near", "far"))))
