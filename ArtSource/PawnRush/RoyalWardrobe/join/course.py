"""The way through the hall and its machines: the terraces with their closets, the two lanes of jewel chests, the shears and the cutting table, the ironing board, the
round rails with the robes, the maids, the gate. What has a shape or a surface of its own is a generated piece (kit.py), in the form the concept art has it; the
straight joinery between them is made by rule (shapes.py).

Every model hangs on a grey object of the builder's (ROWS says which) and keeps to the shape that is judged: what is walked on, held or hit stays the grey box's
own; a model only lies over it.

MODELS holds a maker for every model, as in hall.py. Frame of a model: the grey object's own, seen by whoever looks north: x east, y up, z toward the viewer
(= - the game's z). Models of what never moves stand in the section's frame, each about a point of its own (`at`).
"""

import re

import atlas as A
import kit as K
import numpy as np
import quilt
from grey import Grey
from hall import BEAM, TOP, bar, closed, pier, trolley, use, whole  # noqa: F401
from shapes import METRES, about, arc, ball, board, fine, joined, level, near, ogee, put, rod, run, side, spun, total, tube, turned, wall

import soup as S

MODELS, ROWS = {}, []
LAMPS = {}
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


def fixed(model, at, hides, make=None, **more):
    """a model of what never moves, about `at` in the section (x east, y up, z north, as the builder counts)"""
    on("", model, make, at=(at[0], at[1], -at[2]), hides=hides, **more)


# ---------------------------------------------------------------- tools


def grid_uv(P, n, tile):
    """a tile laid on in metres, along the two axes a face lies in"""
    k = np.abs(n).argmax(-1)
    u = np.where((k == 0)[..., None], -P[..., 2:3], P[..., 0:1])
    v = np.where((k == 1)[..., None], -P[..., 2:3], P[..., 1:2])
    return np.concatenate([u, v], -1) / METRES[tile]


def skin(names, at, top=None, sides=None, under=None):
    """the grey solids' own faces with tiles on them: for floors, and the walls of the holes in them. names: a pattern for the whole name; at: the model's own
    middle in the section (x, y, z north)"""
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
        for tile, k in ((top, ny > 0.7), (sides, np.abs(ny) <= 0.7), (under, ny < -0.7)):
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


def both(parts):
    """front and back: the same once more, turned about y"""
    return parts + put(parts, turn=180.0)


def between(p, q, thick, tile="brass"):
    return rod(p, q, thick / 2, tile)


def cup(at, wide, tall):
    """a gold cup for a cue's light (a ball that floats over its place in the grey box); at: its foot"""
    r = wide / 2
    return turned([(0.42 * r, 0), (0.42 * r, 0.12 * tall), (0.26 * r, 0.3 * tall), (0.26 * r, 0.42 * tall), (0.7 * r, 0.62 * tall), (r, 0.94 * tall), (r, tall), (0.86 * r, tall), (0.6 * r, 0.8 * tall), (0.0, 0.72 * tall)], "brass", at, fine(18, 8))


def signal_post(at=(0, 0, 0), size=(1, 1, 1)):
    """a gold post for a signal's ball, a round dish on it: the edge of the generated cup is ragged where the generated ball was cut out, and many of these balls show only now and then"""
    dish = turned([(0.205, 1.715), (0.236, 1.735), (0.246, 1.765), (0.236, 1.795), (0.212, 1.8), (0.196, 1.786), (0.0, 1.786)], "brass", n=fine(28, 12))
    return use("signal_post", at=at, size=size) + put(dish, at, size=size)


# ---------------------------------------------------------------- joinery that comes more than once


def panelled(wide, y0, y1, n=None, foot=0.45, head=0.42, rows=1, z=0.0, tile="walnut"):
    """a walnut front `wide` across x from y0 to y1, on the plane z: raised fields between a skirting and a moulded top edge"""
    h, tall = wide / 2, y1 - y0
    foot, head = min(foot, tall * 0.2), min(head, tall * 0.2)
    n = n or max(1, int(round(wide / 2.2)))
    out = [(tile, wall(-h, h, y0, y1, z, tile))]
    a, b = y0 + foot, y1 - head
    for r in range(rows):
        lo, hi = a + (b - a) * r / rows, a + (b - a) * (r + 1) / rows
        for i in range(n):
            x0, x1 = -h + wide * i / n, -h + wide * (i + 1) / n
            k = min(0.16, 0.12 * (x1 - x0), 0.16 * (hi - lo))
            if near():  # the frame: rails and stiles, the field between them raised
                out += frame(x0 + 0.35 * k, x1 - 0.35 * k, lo + 0.35 * k, hi - 0.35 * k, k, z + 0.05, tile)
            out += board(x0 + 1.9 * k, x1 - 1.9 * k, lo + 1.9 * k, hi - 1.9 * k, z, z + 0.045, tile, 0.035)
    out += run([(z + 0.09, y0), (z + 0.09, a - 0.10)] + ogee((z + 0.09, a - 0.08), (z + 0.01, a), 6) + [(z, a)], -h, h, tile)
    return out + run([(z, b)] + ogee((z + 0.01, b), (z + 0.08, b + 0.6 * head), 6) + [(z + 0.095, b + 0.62 * head), (z + 0.095, y1 - 0.012), (z + 0.08, y1)], -h, h, tile)


def frame(x0, x1, y0, y1, wide, z, tile):
    """four boards round a field, their front at z"""
    d = 0.05
    out = board(x0, x1, y0, y0 + wide, z - d, z, tile, 0.02, hide="b") + board(x0, x1, y1 - wide, y1, z - d, z, tile, 0.02, hide="b")
    return out + board(x0, x0 + wide, y0 + wide, y1 - wide, z - d, z, tile, 0.02, True, "bud") + board(x1 - wide, x1, y0 + wide, y1 - wide, z - d, z, tile, 0.02, True, "bud")


def doors(wide, y0, y1, n=None, foot=0.28, z=0.0):
    """an ink-blue front with shut doors in pairs over a walnut skirting"""
    h = wide / 2
    n = n or 2 * max(1, int(round(wide / 2.3)))
    out = [("ink", wall(-h, h, y0, y1, z - 0.05, "ink"))]
    out += run([(z + 0.07, y0), (z + 0.07, y0 + foot - 0.09)] + ogee((z + 0.07, y0 + foot - 0.08), (z + 0.0, y0 + foot), 6), -h, h, "walnut")
    w, tall = wide / n, y1 - y0 - foot - 0.05
    for i in range(n):
        out += use("door", at=((i + 0.5 - n / 2) * w, y0 + foot + 0.02, z - 0.02), size=(w * 0.99 / 1.93, tall / 3.72, 0.55), flip=i % 2 == 1)
    return out


NOSE = 0.09  # how far an edge moulding stands out over what is walked on


def nose(long, y, tall=0.42, tile="walnut", out=NOSE):
    """the rounded walnut edge of a floor whose upper side lies at y: it runs along x, its face at z = 0"""
    r = min(0.11, tall * 0.3)
    p = [(-0.05, y - tall), (0.01, y - tall)] + ogee((0.01, y - tall + 0.01), (out - 0.03, y - 2 * r - 0.03), 6) + [(out - 0.02, y - 2 * r - 0.01)] + arc(out - r, y - r + 0.012, r, -80, 90, fine(8, 3)) + [(-0.25, y + 0.012), (-0.25, y - 0.004)]  # 12 mm over the floor beside it, so that neither flickers
    return run(p, -long / 2, long / 2, tile)


def slab(wide, deep, sides="swen", top="marble_cream", thick=0.42):
    """a floor wide x deep about its middle, y 0 its top, with a rounded walnut edge on the sides told (s toward the viewer)"""
    out = [(top, level(-wide / 2, wide / 2, -deep / 2, deep / 2, 0.0, top))]
    for k, long, at, turn in (("s", wide, (0, 0, deep / 2), 0.0), ("n", wide, (0, 0, -deep / 2), 180.0), ("e", deep, (wide / 2, 0, 0), 90.0), ("w", deep, (-wide / 2, 0, 0), -90.0)):
        if k in sides:
            out += put(nose(long, 0.0, thick), at, turn=turn)
    return out


RAIL = 1.2  # a railing's height


def post(x, tall=RAIL, wide=0.44, on_top=True, tile="walnut"):
    """a square post with a moulded cap and a gold ball, its foot at y 0"""
    h = wide / 2
    out = board(x - h, x + h, 0, tall, -h, h, tile, 0.025, True, "d")
    if near():
        for s in (0, 90, 180, 270):
            out += put(board(-h + 0.09, h - 0.09, 0.24, tall - 0.16, h - 0.01, h + 0.025, tile, 0.02, True), (x, 0, 0), turn=s)
    out += board(x - h - 0.04, x + h + 0.04, 0, 0.13, -h - 0.04, h + 0.04, tile, 0.03, False, "d")
    out += board(x - h - 0.05, x + h + 0.05, tall - 0.05, tall + 0.07, -h - 0.05, h + 0.05, tile, 0.035, False, "")
    if on_top:
        out += turned([(0.10, 0), (0.12, 0.02), (0.08, 0.05), (0.07, 0.08)], "brass", (x, tall + 0.07, 0), fine(16, 8)) + ball(0.19, (x, tall + 0.07 + 0.24, 0), "brass", fine(18, 8))
    return out


def balustrade(long, posts=(True, True), fill=0.55):
    """a railing 1.2 m high along x, both its sides the same, y 0 the floor: turned balusters between a foot and a hand rail; posts: at which ends it has one"""
    a, b = -long / 2 + (0.4 if posts[0] else 0), long / 2 - (0.4 if posts[1] else 0)
    foot = [(-0.13, 0), (0.13, 0), (0.13, 0.08)] + arc(0.07, 0.08, 0.06, 0, 90, 3) + [(-0.07, 0.14)] + arc(-0.07, 0.08, 0.06, 90, 180, 3)
    hand = [(-0.1, RAIL - 0.2), (0.1, RAIL - 0.2), (0.15, RAIL - 0.13)] + arc(0.07, RAIL - 0.09, 0.09, -20, 90, 5) + arc(-0.07, RAIL - 0.09, 0.09, 90, 200, 5) + [(-0.15, RAIL - 0.13)]
    out = run(foot, a, b, "walnut", loop=True) + run(hand, a, b, "walnut", loop=True)
    n = max(1, int(round((b - a) / fill)))
    k = (RAIL - 0.2 - 0.13) / 1.40
    for i in range(n):
        out += use("baluster", at=(a + (i + 0.5) * (b - a) / n, 0.13, 0), size=(k * 1.05, k, k * 1.05), turn=(i * 67) % 360 if near() else 0)
    for s, there in zip((-1, 1), posts):
        if there:
            out += post(s * (long / 2 - 0.2))
    return out


def pillar(tall, wide):
    """a walnut pillar all round, its foot at y 0: only its plain stretch is made longer or shorter"""
    k = wide / 1.5
    return stretched("column", (k, k, k), 6.0 * k, tall)


def stretched(piece, size, own, tall, lo=0.30, hi=0.62):
    """a piece at `size`, `own` metres high then, brought to `tall`: only the stretch between lo and hi (shares of its height) grows or shrinks"""
    out = []
    for m, s in use(piece, size=size):
        out.append((m, K.spread(s, 1, [0, lo * own, hi * own, own], [0, lo * own, max(lo * own + 0.02, hi * own + tall - own), tall])))
    return out


# ---------------------------------------------------------------- course 1: the terraces

STOREY = 2.4
CLOSETS = ((-10.5, -3.5, 3.5, 10.5), (-7.0, 0.0, 7.0), (-3.5, 3.5))
HALF, CLEAR, DEEP = 2.2, 2.2, 2.1  # a closet: half its width, its height, its depth
HOLE = (1.2, -1.1, -2.1)  # the hole in its ceiling: half its width, from, to
HUNG = ("ride_mantle", "ride_uniform", "ride_robe", "ride_cloak", "ride_plum", "ride_tabard", "ride_coat", "ride_gown")


def hung_here(x, i, s):
    """three garments on one side (s) of a closet's rail, each turned a little to whoever looks in. The round rails' whole ones, in their far copies: whoever climbs the
    ladder sees them from behind"""
    out, rail, foot = [], CLEAR - 0.13, 0.44
    for j, dx in enumerate((1.93, 1.55, 1.18)):
        name, z = HUNG[(i * 3 + j) % len(HUNG)], -0.55 - 0.05 * (j % 2)
        if not A.there(name):
            continue
        own = K.part(name).far.box()[1][1]
        top = rail + 0.02 if name == "ride_robe" else rail - 0.09  # the bishop's hangs by its cap's tip
        out += use(name, "far", (x + s * dx, foot, z), ({"ride_mantle": 0.57, "ride_gown": 0.55}.get(name, 0.475), (top - foot) / own, 0.46), turn=-s * (52 - 9 * j))
        if name != "ride_robe" and near():
            out += rod((x + s * dx, top - 0.03, z), (x + s * dx, rail - 0.045, z), 0.012, "brass")
            out += tube([(x + s * dx, rail + 0.05 * np.cos(t), -0.55 + 0.05 * np.sin(t)) for t in np.linspace(0, 2 * np.pi, 7)[:-1]], 0.012, "brass", closed=True, n=4)
    return out


def closet(x, i):
    """an open closet between two short pillars: its back, sides and ceiling with the hole for the hatch, a brass rail with garments on either side of the ladder.
    Dark inside, as in the concept art: before it the garments stand out, and the ladder one is to climb"""
    a, b, t = x - HALF, x + HALF, "walnut_dark"
    out = [(t, wall(a, b, 0, CLEAR, -DEEP, t))]
    w, z0, z1 = HOLE
    out.append((t, joined([
        side(a, -DEEP, 0, 0, CLEAR, t, 1, True), side(b, -DEEP, 0, 0, CLEAR, t, -1, True),
        level(a, b, z0, 0, CLEAR, t, up=False), level(a, x - w, z1, z0, CLEAR, t, up=False), level(x + w, b, z1, z0, CLEAR, t, up=False),
        wall(x - w, x + w, CLEAR, STOREY, z1, t), side(x - w, z1, z0, CLEAR, STOREY, t, 1), side(x + w, z1, z0, CLEAR, STOREY, t, -1),
    ])))  # fmt: skip
    if near():
        for n in range(3):
            u, v = a + 4.4 * n / 3, a + 4.4 * (n + 1) / 3
            out += board(u + 0.16, v - 0.16, 0.2, CLEAR - 0.18, -DEEP, -DEEP + 0.04, t, 0.03)
    out += rod((a, CLEAR - 0.13, -0.55), (b, CLEAR - 0.13, -0.55), 0.035, "brass")
    for s in (-1, 1):
        out += hung_here(x, i * 2 + (s > 0), s)
    # the lamp before the closet's head: its light is the grey box's own (Cue wardrobe), its shade takes that light's colour
    out += rod((x, CLEAR + 0.12, 0.0), (x, CLEAR + 0.12, 0.18), 0.03, "brass")
    return out


def shade():
    """the glass shade over a closet's signal, in the ball's own measure (it hangs on it); RoyalWardrobeDressing.cs gives it the ball's colour"""
    if K.ready("signal_shade") is None:
        return []
    part = K.part("signal_shade")
    return [("shade", part.near if near() else part.far)]


def storey(k):
    """a storey's front about its floor's middle: shut doors between the closets, short pillars at every opening, the gallery's walnut edge over them"""
    out = []
    xs = CLOSETS[k]
    edges = [-15.0] + [e for x in xs for e in (x - HALF, x + HALF)] + [15.0]
    for n, (a, b) in enumerate(zip(edges[::2], edges[1::2])):
        left, right = n > 0, n < len(xs)  # which of its ends stands beside a closet
        u, v = a + (0.44 if left else 0), b - (0.44 if right else 0)
        out += put(doors(v - u - 0.03, 0.0, CLEAR), ((u + v) / 2, 0, 0))
        for there, x, s in ((left, a, 1), (right, b, -1)):  # the pillar in its corner
            if there:
                p, q = sorted((x, x + s * 0.44))
                out += [("ink", joined([wall(p, q, 0, CLEAR, -0.44, "ink"), side(x + s * 0.44, -0.44, 0, 0, CLEAR, "ink", -s)]))]
                out += put(pillar(CLEAR, 0.46), (x + s * 0.2, 0, -0.15))
    for i, x in enumerate(xs):
        out += closet(x, 3 * k + i)
    return out + put(nose(30.0, STOREY, 0.24), (0, 0, 0))


for _k in range(3):
    fixed("storey_%d" % (_k + 1), (0, STOREY * _k, 8 + 3 * _k), ("RW storey %d pier" % (_k + 1), "RW wardrobe %d-\\d back" % (_k + 1), "RW hanging robe"), lambda k=_k: storey(k))
    for _i, _x in enumerate(CLOSETS[_k]):
        fixed("ladder", (_x, STOREY * _k, 8 + 3 * _k + 2.04), ("Climb ladder %d-%d" % (_k + 1, _i + 1),), lambda: use("ladder", size=(1, 0.98, 1)))  # its top ends inside the trapdoor
        fixed("signal_lamp", (_x, STOREY * _k + 1.96 + 0.56, 8 + 3 * _k - 0.18), (), lambda: use("signal_lamp"))
        on("RW wardrobe {0}-{1}/Cue wardrobe {0}-{1}".format(_k + 1, _i + 1), "signal_shade", shade)
fixed("terraces", (0, 0, 8.5), ("RW gallery( .*)?", "RW storey \\d base", "RW doorway"), lambda: skin("RW gallery [12]( .*)?|RW storey [23] base", (0, 0, 8.5), top="walnut") + skin("RW gallery 3( .*)?", (0, 0, 8.5), top="marble_cream"))  # the first storey stands on the hall's own floor


def terraces_back():
    """what the top gallery stands on, seen from the lanes, with the two housings behind its closets. About the gallery's north edge on the ground"""
    out = put(panelled(30.0, 0.0, 7.2, rows=2, n=12), turn=180.0) + put(nose(30.0, 7.2), turn=180.0)
    for s in (-1, 1):
        x, a, b = 3.5 * s, *sorted((1.3 * s, 4.4 * s))  # from |x| 4.4 on the lane's board lies on it: that has the floor there
        out += put(panelled(4.4, 4.6, 7.2, n=2), (x, 0, -1.45), turn=180.0) + put(nose(3.0, 7.2), (2.8 * s, 0, -1.45), turn=180.0)
        out += put(panelled(1.45, 4.6, 7.2, n=1), (x - HALF, 0, -0.725), turn=-90.0) + put(panelled(1.45, 4.6, 7.2, n=1), (x + HALF, 0, -0.725), turn=90.0)
        out += [("walnut", level(x - HALF, x + HALF, -1.45, 0, 4.6, "walnut", up=False)), ("marble_cream", level(a, b, -1.45, 0, 7.2, "marble_cream", at=(x - HALF, -1.45)))]
    return out


fixed("terraces_back", (0, 0, 17), ("RW wardrobe 3-\\d pile housing",), terraces_back)


def lane_board():
    """the board from the top gallery onto a lane's first chest, 6.2 x 1.5 m; about its middle, y 0 its top"""
    out = [("marble_cream", level(-3.1, 3.1, -0.75, 0.75, 0.0, "marble_cream")), ("walnut", level(-3.1, 3.1, -0.75, 0.75, -1.0, "walnut", up=False))]
    for turn, x in ((-90.0, -3.1), (90.0, 3.1)):
        out += put([("walnut", wall(-0.75, 0.75, -1.0, 0, 0, "walnut"))] + nose(1.5, 0.0), (x, 0, 0), turn=turn)
    return out


for _s, _x in (("W", -7.5), ("E", 7.5)):
    fixed("lane_board", (_x, 7.2, 17.75), "RW lane board " + _s, lane_board)


def roof_door(toward):
    """the trapdoor in a gallery, 2.37 x .97 m in a hole of 2.4 x 1, hinged on its edge x = 0 (it lies toward -x), its top y 0: its panelled side looks down into the closet.
    The hinge's middle is 6 cm south of the hole's; toward: 1 where that is +z, -1 where the door is turned round"""
    out = use("hatch", at=(-1.2, -0.015, 0), size=0.975)  # a little inside the board over it, so that neither flickers
    a, b = sorted((-0.545 * toward, 0.425 * toward))
    return out + board(-2.385, -0.015, -0.1, 0.0, a, b, "walnut", 0.03, hide="")


for _k, _xs in enumerate(CLOSETS):
    for _s, _x in enumerate(_xs):
        _name, _way = ("roof_door_w", -1) if _x < -0.01 else ("roof_door", 1)
        on("RW roof door %d-%d" % (_k + 1, _s + 1), _name, lambda w=_way: roof_door(w), yaw=180.0 if _way < 0 else 0.0, hides="RW roof door board")


def pile():
    """hat boxes piled up behind a closet, 4.24 x 2.1 x 2.1 m: they come out of its back wall. About the wall's foot, toward the viewer in front of it"""
    out = []
    for r in range(3):
        for i in range(4):
            for d in range(2 if r == 2 else 1):
                name = ("hatbox_rose", "hatbox_cream")[(i + r + d) % 2]
                own = {"hatbox_rose": 0.68, "hatbox_cream": 0.60}[name]
                out += use(name, None if d == 0 else "far", ((i - 1.5) * 1.06 + 0.03 * (-1) ** r, 0.03 + r * 0.7, -0.15 - 0.53 - d * 1.05), (1.03, 0.7 / own, 1.03), turn=((i * 77 + r * 140) % 50) - 25)
    return out


for _k, _xs in enumerate(CLOSETS):
    for _s in range(len(_xs)):
        on("RW hat-box pile %d-%d" % (_k + 1, _s + 1), "pile", pile, hides=("RW hat-box pile body", "RW hat box"))


def rack():
    """the linen cart, 1.6 m long along x, and the little maid who pushes it"""
    return trolley() + use("small_maid", at=(-1.25, 0, 0), turn=90.0)


for _k in range(3):
    on("RW garment rack %d" % _k, "rack", rack, hides=("RW garment rack body", "RW rack rail", "RW rack maid", "RW rack maid head"))


# ---------------------------------------------------------------- course 2: the chests

FLOOR = 7.2  # the chests' floors, the landing, the table
INSIDE, OUTSIDE = 3.1, 3.5
#        from, to (z north), how high its walls rise over the floor; its south end, its north end: half of its opening (None: no wall over the floor), how high one walks in it
CHESTS = {
    "W1": (18.5, 35.5, 1.2, (None, FLOOR), (1.5, FLOOR)),
    "W2": (49.4, 58.4, 1.2, (None, 6.3), (0.8, 5.85)),  # the tray before the staff's pit; the notch a scepter's end lies in
    "W3": (67.9, 81.0, 1.2, (0.95, 5.6), (1.5, FLOOR)),
    "E1": (18.5, 33.0, 1.2, (None, FLOOR), (1.5, FLOOR)),
    "E2": (46.9, 56.9, 0.35, (1.5, FLOOR), (0.8, 5.85)),
    "E3": (64.9, 81.0, 0.0, (0.95, 5.6), (None, FLOOR)),
}
JOINED = (18.5, 81.0)  # where a chest's end lies against the terraces and against the landing
SUNK = 0.5  # how far the panel of the generated chest's end lies behind its corner posts
LANE = {"W": -7.5, "E": 7.5}
CHEST = 8.5  # the length of the generated half chest (kit.chest), its lid's rim and hinge, how far its end wall reaches in
END = 1.2


def back_to_front(s):
    """mirrored in z"""
    k = np.float32([1, 1, -1])
    return S.Soup((s.P * k)[:, ::-1], (s.N * k)[:, ::-1], s.UV[:, ::-1])


def opened(s, half, sill, top, z):
    """the end wall of a half chest (its inner side at z and beyond) without what lies within `half` of the lane's middle, from the sill to the walls' top"""
    whole = half is None
    if whole:
        half = INSIDE - 0.12  # the inner sides of the walls along the lane stay
    end, rest = s.cut(2, z, 1), s.cut(2, z, -1)
    low, high = end.cut(1, sill, -1) + end.cut(1, top, 1), end.slab(1, sill, top)
    lid = high.cut(0, OUTSIDE - 0.08, 1)  # the lid behind the hinge stays whole
    front = high.cut(0, OUTSIDE - 0.08, -1)
    aisle = front.cut(0, -half, -1)
    return rest + low + lid + front.cut(0, half, 1) + (aisle.cut(2, z + END - 0.6, -1) if whole else aisle)  # a post ends the wall there


VELVET = (7.83, 14.45, 0.9)  # what the border of the generated chest's lid holds: half its length, its top, its corners' radius


def wooden_border(parts):
    """the flat border round the velvet of the open lid, crimson as it was generated, in walnut as the concept art has it, mitred at its corners; the gold clasps on it
    stay, the velvet inside it goes: its quilting is finer in the concept art (quilt.py)"""
    long, top, r = VELVET
    out = []
    for m, s in parts:
        x, y, z = (s.P[..., i] for i in range(3))
        inside = quilt.inward(z, y, long)
        old = ((x > 2.3) & (x < 3.75)).all(1) & (inside > 0.04).any(1)
        s = s.pick(~old) + s.pick(old).clip(0.04 - inside[old])
        x, y, z = (s.P[..., i] for i in range(3))
        mouth = 3.05 - 0.17 * (y - 8.4)  # the mouth leans out over the lane
        f = np.cross(s.P[:, 1] - s.P[:, 0], s.P[:, 2] - s.P[:, 0])
        f /= np.maximum(np.linalg.norm(f, axis=1, keepdims=True), 1e-12)
        by = np.abs(np.abs(z) - 5.08)  # the clasps
        clasp = ((x < mouth - 0.09) & (by < 0.75)).any(1) | ((by < 0.68) & (y > 14.3)).all(1)
        a, b = np.abs(z) - (long - 0.33 * np.clip((11.0 - y) / 2.3, 0, 1) ** 1.5 - r), y - (top - r)
        off = np.hypot(np.maximum(a, 0), np.maximum(b, 0)) + np.minimum(np.maximum(a, b), 0) - r  # how far outside the velvet's edge
        # the border's face, and the short walls behind it that run back to the quilting: velvet
        lid = (y > 8.3).all(1) & (x > 1.0).all(1) & ~clasp
        face = lid & (f[:, 0] < -0.3) & (x < mouth + 0.5).all(1)
        wall = lid & ~face & (x < mouth + 1.4).all(1) & (off.mean(1) < 0.3) & ((f[:, 2] * np.sign(z.mean(1)) < -0.2) | (f[:, 1] < -0.2))
        k = face | wall
        out.append((m, s.pick(~k)))
        s, f, a, b, off = s.pick(k), np.abs(f[k]), a[k], b[k], off[k]
        off = np.minimum(off, -0.3 * (0.6 + s.N[..., 0]))  # where the border turns into the wall behind it
        for way, grain in ((0, (2, 1)), (1, (2, 0)), (2, (0, 1))):
            m1 = f.argmax(1) == way
            q = s.pick(m1).clip(-off[m1])
            out.append(("crimson", S.Soup(q.P, q.N, q.P[..., grain] / METRES["crimson"])))
        for toward, grain in ((b - a, (2, 1)), (a - b, (1, 2))):  # above, at the ends
            q = _between(s, off, toward)
            out.append(("walnut", S.Soup(q.P, q.N, q.P[..., grain] / METRES["walnut"])))
    return [(m, s) for m, s in out if len(s)]


def _between(s, a, b):
    """what lies where neither a nor b, given at the corners, is below 0"""
    both = S.Soup(s.P, s.N, np.concatenate([s.UV, b[..., None]], 2)).clip(a)
    q = both.clip(both.UV[..., 2])
    return S.Soup(q.P, q.N, q.UV[..., :2])


# where the generated chest's walls stand and where the grey box's do: across the lane (aisle side, lid side), and from the chest's end inward
ACROSS = ((-9.0, -3.36, -2.90, -2.2, 2.1, 2.79, 3.23, 4.4, 9.0), (-9.14, -3.50, -3.08, -2.2, 2.1, 3.08, 3.48, 4.4, 9.0))
INWARD = ((0, 0.13, 0.21, 0.48, 0.68, 1.10, 2.2, 99.0), (0, 0.06, 0.12, 0.32, 0.46, 0.50, 2.2, 99.0))
SKIN = 7.38  # the generated walls' inner sides end here: below it, down to the floor, the lining


def walls_out(s, half):
    """the generated chest's walls moved out to where one is stopped: as it was made they are thicker, and whoever leaned on them stood 20 to 70 cm deep in them. The lid keeps its place"""
    P = s.P.copy()
    x, y, e = P[..., 0], P[..., 1], half - P[..., 2]
    below = np.where(x > 0, np.clip((8.55 - y) / 0.3, 0, 1), 1.0)
    P[..., 0] = x + (np.interp(x, *ACROSS) - x) * below
    within = np.clip((3.30 - np.abs(P[..., 0])) / 0.2, 0, 1) * np.clip((y - 7.22) / 0.12, 0, 1)
    P[..., 2] += (e - np.interp(e, *INWARD)) * within * (e >= 0)
    return S.Soup(P, s.N, s.UV)


def chest_shell(name, lid=True):
    """the generated chest on its pedestal, as long as the grey box's, open where one goes in and out: two halves that mirror each other. East: its lid at +x"""
    z0, z1, rim, south, north = CHESTS[name]
    long, top = z1 - z0, FLOOR + rim
    out = []
    for m, s in wooden_border(use("chest")):
        s = walls_out(K.shift(s, (0, 0, long / 2 - CHEST)).cut(2, 0.0, 1), long / 2)
        if rim < 1.2:  # lower walls
            s = K.spread(s, 1, [4.0, FLOOR - 0.6, 8.4, 15.3], [4.0, FLOOR - 0.6, max(top, FLOOR - 0.55), top + 6.9])
        if not lid:  # only its body: boards make the rim
            s = s.cut(0, OUTSIDE + 0.12, -1).cut(1, FLOOR - 0.3, -1)
        for (half, sill), back in ((south, False), (north, True)):
            k = opened(s, half, sill - 0.02, top + 0.35, long / 2 - END)
            out.append((m, back_to_front(k) if back else k))
    return out + (quilt.lid(long, max(top, FLOOR - 0.55) - 8.4) if lid else [])


def brink(x0, x1, y, tall=0.34):
    """the edge of a floor that stands out over the sunken panel of a chest's end: a rounded walnut nose, a board under it. The end's plane: z = 0"""
    return put(nose(x1 - x0, y, tall), ((x0 + x1) / 2, 0, 0)) + board(x0, x1, y - tall, y - 0.01, -SUNK - 0.1, -0.04, "walnut", 0.0, hide="fbu")


def doorway(half, sill, top):
    """what finishes the opening in a chest's end: a sill, and on either side a board over the cut wall"""
    out = brink(-half - 0.14, half + 0.14, sill)
    for s in (-1, 1):
        a, b = sorted((s * (half - 0.012), s * (half + 0.15)))
        out += board(a, b, sill - 0.34, top, -SUNK - 0.12, -0.03, "walnut", 0.03, True, "db")
    return out


def pedestal(long):
    """what a chest stands on, from the hall's floor to 4 m; about its middle"""
    out = []
    for turn, wide, at in ((0, 6.4, (0, 0, long / 2 - 0.3)), (180, 6.4, (0, 0, -long / 2 + 0.3)), (90, long - 0.6, (3.2, 0, 0)), (-90, long - 0.6, (-3.2, 0, 0))):
        out += put(panelled(wide, 0.0, 4.0, n=max(2, int(round(wide / 2.4))), foot=0.7, head=0.5), at, turn=turn)
    return out


def chest(name):
    """a jewel chest on its pedestal, about its middle on the hall's floor"""
    z0, z1, rim, south, north = CHESTS[name]
    long, mid = z1 - z0, (LANE[name[0]], 0, (z0 + z1) / 2)
    top = FLOOR + rim
    out = pedestal(long) + (put(chest_shell(name, name != "E3"), flip=name[0] == "W"))
    a, b, climbed = -long / 2 + SUNK + 0.08, long / 2 - SUNK - 0.08, name == "W2"
    # the lining of the walls below the floor, where a hole shows it; the pit's own floor
    out.append(("crimson", joined([side(-INSIDE + 0.012, a, b, 4.0, FLOOR + 0.02, "crimson", 1), side(INSIDE - 0.012, a, b, 4.0, FLOOR + 0.02, "crimson", -1)])))
    if rim >= 1.2:  # and at the walls' foot, up to where the generated ones begin
        foot, k = SKIN + 0.03, 0.455  # how far inside the chest's ends their lining stands; a strip of floor from there to where the floor begins
        c, d = (sign * (long / 2 - (0.02 if end[0] is None else k - 0.01)) for sign, end in ((-1, north), (1, south)))
        out.append(("crimson", joined([side(-INSIDE + 0.012, c, d, FLOOR - 0.01, foot, "crimson", 1), side(INSIDE - 0.012, c, d, FLOOR - 0.01, foot, "crimson", -1)])))
        for (half, _), turn in ((south, 180.0), (north, 0.0)):
            for x0, x1 in ((-INSIDE, -half - 0.1), (half + 0.1, INSIDE)) if half is not None else ():
                z = k - long / 2
                out += put([("crimson", joined([wall(x0, x1, FLOOR - 0.05, foot, z, "crimson"), level(x0, x1, z - 0.02, z + 0.07, FLOOR - 0.003, "crimson")]))], turn=turn)
    out.append(("dark", level(-INSIDE, INSIDE, a, b, 4.01, "dark")))
    for m, s in skin("RW chest %s (floor.*|notch)" % name + ("|RW staff tray" if climbed else ""), mid, top="crimson", sides="crimson"):
        x, z = s.P[:, :, 0], s.P[:, :, 2]
        shut = (x > INSIDE - 0.01).all(1) | (x < 0.01 - INSIDE).all(1) | (z > long / 2 - 0.04).all(1) | (z < 0.04 - long / 2).all(1)
        s, lim = s.pick(~shut), long / 2 - SUNK  # the floor's outer sides lie in the chest's walls
        out.append((m, s.slab(2, -lim, lim)))
        for (half, sill), side_ in ((south, 1), (north, -1)):  # before the sunken panel only what one walks on
            w = INSIDE if half is None or name == "E3" else half
            out.append((m, s.cut(2, side_ * lim, side_).slab(0, -w, w).cut(1, sill - 0.05, 1)))
    for (half, sill), z, turn in ((south, z0, 0.0), (north, z1, 180.0)):
        if name == "E3":
            continue
        if half is None and z not in JOINED:
            out += put(brink(-INSIDE, INSIDE, sill), (0, 0, long / 2), turn=turn)
        elif half is not None:
            out += put(doorway(half, sill, top + 0.03), (0, 0, long / 2 if not turn else -long / 2), turn=turn)
        if half is None and sill <= FLOOR and name != "E3":  # where the whole end is open, a block under the lid's corner: the end wall it stood on is gone
            s = 1 if name[0] == "E" else -1
            a, b = sorted((s * (INSIDE - 0.10), s * (OUTSIDE + 0.3)))
            c, d = sorted((s * (INSIDE + 0.04), s * (OUTSIDE + 0.34)))
            block = board(a, b, sill - 0.05, top + 0.50, -END - 0.28, 0.04, "walnut", 0.04, True, "d") + board(c, d, top + 0.48, top + 0.60, -END - 0.32, 0.08, "brass", 0.04)
            a, b = sorted((-s * (INSIDE - 0.05), -s * (OUTSIDE + 0.10)))  # and a lower one at the end of the wall across from it
            c, d = sorted((-s * (INSIDE - 0.09), -s * (OUTSIDE + 0.14)))
            block += board(a, b, sill - 0.05, top + 0.10, -0.64, 0.02, "walnut", 0.04, True, "d") + board(c, d, top + 0.08, top + 0.18, -0.68, 0.06, "brass", 0.04)
            for m, q in block:
                out += put([(m, q)], (0, 0, long / 2 if not turn else -long / 2), turn=0 if not turn else 180)
    if name == "E3":  # no walls round its porch: a walnut rim on the body
        half, sill = south
        out += put(doorway(half, sill, FLOOR + 0.012), (0, 0, long / 2))
        for s in (-1, 1):
            a, b = sorted((s * (half + 0.14), s * (OUTSIDE + NOSE)))
            out += put(brink(a, b, FLOOR), (0, 0, long / 2))
            out += put(nose(long, FLOOR, 0.34), (s * OUTSIDE, 0, 0), turn=s * 90.0)
            a, b = sorted((s * (INSIDE - 0.02), s * (OUTSIDE - 0.2)))
            out.append(("walnut", level(a, b, -long / 2, long / 2, FLOOR + 0.008, "walnut", turn=True)))
    if climbed:
        for s in (-1, 1):  # a gold rail with pegs along the walls that are climbed, and the ridge on them that nobody stands on
            x, y = s * (INSIDE - 0.045), FLOOR + 0.55
            out += rod((x, y, -3.9), (x, y, 3.9), 0.035, "brass")
            for i in range(15 if near() else 0):
                out += ball(0.065, (x - s * 0.02, y - 0.04, -3.7 + i * 7.4 / 14), "brass", 10)
            out += put(ridge(long), (s * (INSIDE + OUTSIDE) / 2, top, 0), turn=90.0)
    return out


def ridge(long):
    """a rounded brass bar on a wall's top: nobody finds a footing there"""
    return run([(-0.19, -0.02), (0.19, -0.02), (0.19, 0.03)] + arc(0.0, 0.05, 0.19, 0, 180, fine(12, 5)) + [(-0.19, 0.03)], -long / 2, long / 2, "brass", loop=True)


for _n in CHESTS:
    _z0, _z1 = CHESTS[_n][:2]
    _hide = ["RW chest %s( .*)?" % _n, "RW wall ridge \\(RW chest %s.*" % _n]
    if _n == "W2":
        _hide += ["Climb staff wall .", "RW staff wall hook( rail)?", "RW staff tray"]
    if _n != "E3":
        _hide += ["RW lid (plank|strap|end)"] if _n == "W1" else []
    fixed("chest_" + _n, (LANE[_n[0]], 0, (_z0 + _z1) / 2), _hide, lambda n=_n: chest(n))

# ---- west 1: the rings and the boards of pearls beside them


def ring():
    """turns about x on two gold pins, a small cup on it for its light"""
    return use("ring") + rod((-1.42, 0, 0), (-1.2, 0, 0), 0.08, "brass") + rod((1.2, 0, 0), (1.42, 0, 0), 0.08, "brass") + cup((0, 1.22, 0), 0.3, 0.1)


for _i in range(4):
    on("RW ring %d" % (_i + 1), "ring", ring, hides=("RW ring band", "RW ring pin", "RW ring setting"))


def pearl_wall():
    """the board of pearls beside a ring that turns in the west, between two walnut posts with gold caps, and the posts outside the chest's walls. About the chest's middle on its
    floor"""
    a, b = -0.5, INSIDE
    out = use("pearl_wall", at=((a + 0.4 + b) / 2, 0.02, 0), size=((b - a - 0.4) / 3.2, 1, 1))
    for x, wide in ((a + 0.2, 0.42), (b + 0.4, 0.8), (-b - 0.4, 0.8)):
        h = wide / 2
        out += board(x - h, x + h, 0, 2.4, -0.21, 0.21, "walnut", 0.03, True, "d")
        if near():
            out += both(put(board(-h + 0.08, h - 0.08, 0.14, 2.14, 0.2, 0.235, "walnut", 0.025, True), (x, 0, 0)))
        out += board(x - h - 0.03, x + h + 0.03, 2.28, 2.42, -0.24, 0.24, "brass", 0.03, hide="d")
    return out + cup((a + 0.2, 2.42, 0), 0.32, 0.1)


for _i, _z in enumerate((21.6, 25.4, 29.2, 33.0)):
    on("", "pearl_wall", pearl_wall, at=(-7.5, FLOOR, -_z), flip=_i % 2 == 1, hides=("RW ring wall .*",))

# ---- between the first chest and the second: hat boxes to jump on


def hat_step():
    """a hat box on a turned walnut stand; about the stand's foot"""
    return use("hatbox_post", at=(0, FLOOR - 1.02, 0)) + pillar(FLOOR - 1.0, 0.95)


for _n, _lo, _hi in boxes("RW hat box \\d"):
    _c = (_lo + _hi) / 2
    fixed("hat_step", (_c[0], 0, _c[2]), ("RW hat box \\d.*", "RW hat box (rim|ribbon|bow)"), hat_step)

# ---- west 2: the queen's staff over the pit


def staff():
    """turns about y; its orb to the north"""
    return use("staff")


on("RW staff", "staff", staff, hides=("RW staff (hub|hub jewel|shaft|band|collar|jewel|crown|point|tassel cord|tassel|orb|orb band|cross)",))
fixed("staff_pivot", (-7.5, 4.0, 53.6), ("RW staff spindle.*",), lambda: use("staff_pivot"))

# ---- the scepters that roll between the second chest and the third


def scepter(south, orb):
    """rolls about z; its orb's middle `orb` to the north, the rod's end `south` to the south"""
    out = []
    for m, s in use("scepter"):  # kit: the orb's middle at zero, the rod to z = 11.6
        out.append((m, K.shift(K.spread(s, 2, [0, 2.0, 9.6, 11.6], [0, 2.0, south + orb - 2.0, south + orb]), (0, 0, -orb))))
    return out


# R1202: the scepters are shorter, lie slantwise and end in the cushion, their orb small. Their models, with all else that stands
# where the lanes meet, are meets.py's since 2026-12-29 (run it after unity.py's `table`, which writes dressing.txt anew).
SCEPTERS_JOINED = False
for _s in "WE" if SCEPTERS_JOINED else "":
    _at = [o["m"][2, 3] for o in grey().objects if o["path"] == "RW scepter " + _s][0]
    _shaft = [b for b in boxes("RW scepter shaft") if (b[1][0] < 0) == (_s == "W")][0]
    _orb = [b for b in boxes("RW scepter orb") if (b[1][0] < 0) == (_s == "W")][0]
    on("RW scepter " + _s, "scepter_" + _s, lambda a=float(_at - _shaft[1][2]), o=float((_orb[1][2] + _orb[2][2]) / 2 - _at): scepter(a, o), hides=("RW scepter .*",))

# ---- west 3: the great crown that comes down


def open_shell(parts, thick=0.004):
    """both faces of a thin shell one can look into: its inner side is the outer one once more, seen from behind"""
    return parts + [(m, S.Soup((s.P - thick * s.N)[:, ::-1], -s.N[:, ::-1], s.UV[:, ::-1])) for m, s in parts]


def crown():
    out = open_shell(use("crown"))
    top = max([float(s.P[..., 1].max()) for _, s in out] or [4.6])
    return out + chain((0, top - 0.12, 0), (0, 26.6, 0), 0.16)


def chain(p, q, thick):
    """a gold chain from p up to q: links near, a plain rod far"""
    if not near():
        return rod(p, q, thick * 0.4, "brass")
    long, out = q[1] - p[1], []
    step = thick * 2.6
    a = np.linspace(0, 2 * np.pi, 11)[:-1]
    for i in range(int(long / step)):
        y = p[1] + (i + 0.5) * step
        w, h = 0.62 * thick, step * 0.62
        line = [(w * np.cos(t), h * np.sin(t)) for t in a]
        line = [(p[0] + u, y + v, p[2]) if i % 2 else (p[0], y + v, p[2] + u) for u, v in line]
        out += tube(line, thick * 0.2, "brass", closed=True, n=6)
    return out


on("RW crown", "crown", crown, hides=("RW crown .*",))

# ---- east 1: the tiaras

for _i in range(4):
    on("RW tiara %d" % (_i + 1), "tiara", lambda: use("tiara"), hides=("RW tiara .*",))


def tiara_bars():
    """the two thin gold bars every tiara slides on; about the lane's middle on the floor"""
    return [p for z in (-0.13, 0.13) for p in rod((-INSIDE, 0.05, z), (INSIDE, 0.05, z), 0.045, "brass")]


for _z in (21.4, 24.7, 28.0, 31.2):
    fixed("tiara_bars", (7.5, FLOOR, _z), (), tiara_bars)

# ---- east 2: the earrings

fixed("earring_post", (7.5, FLOOR, 51.9), ("RW earring pole.*",), lambda: use("earring_post"))


def earring_arms():
    """turns about y at the post's head: a gold collar with four curved arms"""
    out = turned([(0.40, -0.16), (0.52, -0.14), (0.56, -0.05), (0.56, 0.05), (0.52, 0.14), (0.40, 0.16)], "brass", n=fine(28, 12))
    for i in range(4):
        a = np.linspace(0, 1, 9)
        line = [(0.0, 0.34 * np.sin(np.pi * t) * (1 - 0.35 * t) - 0.06 * t, 0.5 + 0.36 * t) for t in a]
        out += put(tube(line, 0.06, "brass") + ball(0.1, line[-1], "brass", 12), turn=90.0 * i)
    return out


on("RW earring arms", "earring_arms", earring_arms, hides=("RW earring (hub|arm)",))


def earring_chain():
    """one metre long about its middle along z; the grey box stretches it as the drop swings out"""
    return rod((0, 0, -0.5), (0, 0, 0.5), 0.028, "brass")


for _i in range(4):
    on("RW earring %d" % (_i + 1), "earring", lambda: use("earring"), hides=("RW earring (ball|cap)",))
    on("RW earring chain %d" % (_i + 1), "earring_chain", earring_chain, hides=("RW earring chain link",))

# ---- east 3: the big trunk


TRUNK_POST = 1.62  # from the middle of the trunk's southern doorway (3 m wide) to its posts
# the cues' balls that would float beside what carries them now, and how far each goes (RoyalWardrobeDressing.cs moves them, only what is seen): the trunk's own from the
# doorway's walls onto its posts, the scepter's, which blink now and then, from its corners onto the walls beside; the earrings' down into the gold neck of their post
MOVED = {"Cue earrings": (0, -0.17, 0)}
for _s, _side in ((-1, "W"), (1, "E")):
    MOVED["RW trunk shell/Cue trunk S" + _side] = (-_s * (1.85 - TRUNK_POST), 0, 0)
    if SCEPTERS_JOINED:
        MOVED["Cue scepter NE" + _side] = (_s * 0.55, 0, 0)


def trunk():
    """the trunk's walls over its floor, that shake while it is shut; about the middle of its floor"""
    long, tall = 12.5, 2.2
    out = []
    for s in (-1, 1):
        out += both_walls(s)
        south, north = long / 2 - 0.2, -long / 2 + 0.2
        for x, z, high in ((TRUNK_POST, south, tall), (1.5, north, 1.3)):  # its ends beside the doorways: the south one whole, a gold post on its edge, the north one low
            out += put(leather(INSIDE - x, high), (s * (x + INSIDE) / 2, 0, z))
        out += signal_post((s * TRUNK_POST, 0, south), (1, 1.23, 1)) + cup((s * 1.85, tall - 0.02, north), 0.42, 0.1)  # each carries one of the trunk's lights
    return out


def both_walls(s):
    """a long wall, the generated piece outside and once more inside"""
    return put(use("trunk_wall", size=(1, 1, 0.55)), (s * (OUTSIDE - 0.11), 0, 0), turn=s * 90.0) + put(use("trunk_wall", size=(1, 1, 0.55)), (s * (INSIDE + 0.09), 0, 0), turn=-s * 90.0)


def leather(wide, tall, deep=0.4):
    """a short wall of the trunk: crimson leather in a gold frame, the same from both sides; its foot at y 0"""
    h, k = wide / 2, 0.16
    out = []
    for x in (-h + k / 2, h - k / 2):
        out += board(x - k / 2, x + k / 2, 0, tall, -deep / 2, deep / 2, "brass", 0.04, True, "d")
    for y0, y1 in ((0, 0.14), (tall - 0.18, tall)):
        out += board(-h, h, y0, y1, -deep / 2, deep / 2, "brass", 0.04, False, "")
    return out + both([("crimson", wall(-h + 0.1, h - 0.1, 0.1, tall - 0.1, deep / 2 - 0.06, "crimson"))])


on("RW trunk shell", "trunk", trunk, hides=("RW trunk (wall|end|strap|lock)",))


def straps(wide, tall, n):
    """gold-edged crimson straps one sees the next room of the trunk through, under a rolled bar; the same from both sides, its foot at y 0"""
    out = rod((-wide / 2, tall, 0), (wide / 2, tall, 0), 0.08, "brass")
    for i in range(n):
        x = (i + 0.5 - n / 2) * wide / n
        out += board(x - 0.11, x + 0.11, 0, tall, -0.03, 0.03, "crimson", 0.02, True, "ud")
        for s in (-1, 1):
            out += board(x + s * 0.11 - 0.025, x + s * 0.11 + 0.025, 0, tall, -0.045, 0.045, "brass", 0.015, True, "ud") if near() else []
    return out


def trunk_dividers():
    """drawn with the first gap to the east, which is the wrong way about (the builder's DividerSide: the first to the west): hung flipped, below"""
    out = []
    for i, z in enumerate((3.2, 6.2, 9.2)):
        out += put(straps(4.95, 1.3, 13), ((-1 if i % 2 == 0 else 1) * 0.625, 0, 6.25 - z))
    for s in (-1, 1):
        out += put(straps(INSIDE - 1.5, 0.9, 7), (s * (1.5 + INSIDE) / 2, 1.3, -6.05))
    return out


on("RW trunk shell", "trunk_dividers", trunk_dividers, flip=True, hides=("RW trunk (end strap|divider strap|divider roll)",))


def trunk_lid():
    """the generated chest's lid once more, in its hinge's frame, shut: from the hinge (x = 0) toward -x, a board for either doorway hanging from it"""
    out, long = [], 12.5
    for m, s in use("chest"):  # its lid stands open at a right angle, its mouth upright at x = 3.05 from the rim to 15.3; the velvet bulges .8 m out of it, over the heads of who is shut in: .15 here
        s = K.shift(s, (0, 0, long / 2 - CHEST)).cut(2, 0.0, 1).cut(1, 8.44, 1).cut(0, 0.0, 1)
        s = K.shift(K.spread(s, 0, [0.0, 3.05, 7.0], [2.5, 3.05, 6.6]), (-3.05, -8.44, 0))
        s = spun([(m, s)], about("z", 90.0))[0][1]
        out += [(m, s), (m, back_to_front(s))]
    for z in (6.05, -6.05):
        for turn in (0.0, 180.0):
            out += put(use("trunk_door", size=(1, 1, 0.55)), (-OUTSIDE, -2.2, z), turn=turn)
    return out


on("RW trunk lid", "trunk_lid", trunk_lid, hides=("RW lid (plank|strap|end)", "RW trunk door board"))

# ---------------------------------------------------------------- course 3: the landing, the shears, the cutting table


def tongue(long, wide=6.0, thick=1.0):
    """the end of a floor that runs out under a rail; `long` along z about its middle, y 0 its top"""
    out = slab(wide, long)
    h, d = wide / 2, long / 2
    return out + [("walnut", joined([wall(-h, h, -thick, 0, d, "walnut"), put([("walnut", wall(-h, h, -thick, 0, d, "walnut"))], turn=180.0)[0][1], side(h, -d, d, -thick, 0, "walnut", 1), side(-h, -d, d, -thick, 0, "walnut", -1),
                                     level(-h, h, -d, d, -thick, "walnut", up=False)]))]  # fmt: skip


def landing():
    """22 x 5 m, 7.2 high, where the two lanes end; about its middle on the hall's floor"""
    out = put(slab(22.0, 5.0, "ns"), (0, FLOOR, 0))
    out += put(panelled(8.0, 0.0, FLOOR - 0.3, rows=2, n=4), (0, 0, 2.5)) + put(panelled(22.0, 0.0, FLOOR - 0.3, rows=2, n=10), (0, 0, -2.5), turn=180.0)
    for s in (-1, 1):
        out += put(panelled(5.0, 0.0, FLOOR - 0.3, rows=2, n=2) + nose(5.0, FLOOR), (s * 11, 0, 0), turn=s * 90.0)
        out.append(("walnut", wall(min(s * 4, s * 11), max(s * 4, s * 11), 0.0, FLOOR, 2.49, "walnut")))
    return out


fixed("landing", (0, 0, 83.5), ("RW landing",), landing)


def table():
    """the cutting table, 14 x 5 m, 7.2 high, its top cream marble; about its middle on the hall's floor. Its plain panelled side looks to those who come"""
    return use("table", turn=180.0) + put(slab(14.0, 5.0), (0, FLOOR, 0))


fixed("table", (0, 0, 121.5), ("RW cutting table",), table)
fixed("tongue_2000", (0, FLOOR, 125.0), ("RW cutting table tongue N",), lambda: tongue(2.0))


def rails():
    """every railing of the grey box: (name, middle in the section, length, whether it runs along z)"""
    out = []
    for n, lo, hi in boxes("RW .* cap"):
        if "earring" in n or "pedestal" in n or "chest" in n:
            continue
        size, c = hi - lo, (lo + hi) / 2
        out.append((n[:-4], np.array([c[0], hi[1] - 1.2, c[2]]), float(max(size[0], size[2])), bool(size[2] > size[0])))
    return out


def corners():
    """where the railings along the section have a post: one that runs across and ends there does without its own"""
    return [np.array([c[0], c[1], c[2] + s * long / 2]) for _, c, long, along in rails() if along for s in (-1, 1)]


for _n, _c, _long, _z in rails():
    _own = tuple(_z or not any(np.linalg.norm(_c + (_s * _long / 2, 0, 0) - _q) < 0.6 for _q in corners()) for _s in (-1, 1))
    on("", "rail_%d%s" % (round(_long * 1000), "" if all(_own) else "_w" if _own[1] else "_e"), lambda w=_long, own=_own: balustrade(w, own), at=(_c[0], _c[1], -_c[2]), yaw=90.0 if _z else 0.0, hides=re.escape(_n) + " (foot|plinth|cap|baluster)")
for _n, _lo, _hi in boxes("RW chest W2 end S [WE] cap"):  # the low railing beside the way into the staff's pit
    _c = (_lo + _hi) / 2
    on("", "pit_rail", lambda: put(balustrade(1.6, (False, False)), size=(1, 1.75, 1)), at=(_c[0], 6.3, -_c[2]))


def shear_arm():
    """the right arm of a pair of shears about its screw, its blade to the north; it lies .4 m thick under y = 0"""
    return use("shears_blade") + use("shears_handle")


for _i in (1, 2):
    for _s in "RL":
        on("RW shears %d arm %s" % (_i, _s), "shear_arm", shear_arm, flip=_s == "L", hides=("RW shears (blade|shank|loop)",))


def shear_boss():
    """the round over the screw, six metres wide, on its walnut foot, a signal's post on it; about the foot. One walks on it: its top lies where the feet stand"""
    top = FLOOR + 0.03
    return put(use("shears_foot"), size=(1, top / 7.42, 1)) + signal_post((0, top, 0))


for _n, _lo, _hi in boxes("RW shears boss [0-9]+"):
    _c = (_lo + _hi) / 2
    fixed("shear_boss", (0, 0, _c[2]), ("RW shears (boss|screw post|screw head|screw lamp post)",), shear_boss)
for _n, _lo, _hi in boxes("RW shears lamp post"):
    _c = (_lo + _hi) / 2
    fixed("signal_post", (_c[0], _lo[1], _c[2]), ("RW shears lamp post",), signal_post)

# ---------------------------------------------------------------- course 4: the rails of robes, the ironing board between them


def robe_rail(n):
    """a round brass rail that climbs as it turns, its four spokes, its hub on the hall's floor: a turned walnut post with a gold ball; about the hub's foot"""
    bars = np.array([(lo + hi) / 2 for _, lo, hi in boxes("RW robe rail %d bar" % n)])
    hub = boxes("RW robe rail %d hub" % n)[0]
    c = np.array([(hub[1][0] + hub[2][0]) / 2, 0, (hub[1][2] + hub[2][2]) / 2])
    q = (bars - c) * [1, 1, -1]
    k = np.linalg.lstsq(np.stack([np.ones(len(q)), q[:, 0], q[:, 2]], 1), q[:, 1], rcond=None)[0]
    r = float(np.hypot(q[:, 0], q[:, 2]).mean())
    at = lambda a, d=r: (d * np.cos(a), k[0] + k[1] * d * np.cos(a) + k[2] * d * np.sin(a), d * np.sin(a))  # noqa: E731
    out = tube([at(a) for a in np.linspace(0, 2 * np.pi, fine(97, 33))[:-1]], 0.15, "brass", closed=True, n=fine(14, 6))
    for a in np.linspace(0, 2 * np.pi, 16, endpoint=False) if near() else ():
        out += tube([at(a + e) for e in (-0.02, 0.0, 0.02)], 0.22, "brass", n=16, ends=True)
    top = float(hub[2][1])
    for a in np.arange(4) * np.pi / 2 + np.pi / 4:
        out += rod(at(a, 0.3), at(a), 0.1, "brass")
    out += pillar(top - 0.9, 1.7) + use("rail_head", at=(0, top - 0.95, 0))
    return out + turned([(0.55, -0.42), (0.72, -0.35), (0.8, -0.2), (0.8, 0.2), (0.72, 0.35), (0.55, 0.42)], "brass", (0, k[0], 0))


for _i in (1, 2):
    _h = boxes("RW robe rail %d hub" % _i)[0]
    fixed("robe_rail_%d" % _i, (0, 0, (_h[1][2] + _h[2][2]) / 2), ("RW robe rail %d (bar|spoke|hub)" % _i,), lambda n=_i: robe_rail(n))


def hanger():
    """what rides on the rail; about the robe's hem (the robe is 3.2 m high, the rail at 4.75): the hanger, and a round eye about the rail for its hook"""
    a = np.linspace(0, 2 * np.pi, fine(21, 9))[:-1]
    return use("hanger") + tube([(0.24 * np.sin(t), 4.72 + 0.24 * np.cos(t), 0) for t in a], 0.05, "brass", closed=True, n=fine(10, 5))


RIDES = ("ride_mantle", "ride_robe", "ride_uniform", "ride_coat", "ride_plum", "ride_tabard", "ride_gown", "ride_cloak")
for _k in range(8):
    for _r in (1, 2):
        on("RW hanger %d-%d" % (_r, _k + 1), "hanger", hanger, hides=("RW hanger (trolley|hook|shoulder)",))
        _name = RIDES[(_k + 3 * _r) % 8]
        on("RW robe %d-%d" % (_r, _k + 1), _name, lambda n=_name: use(n), yaw=180.0, hides=("RW hanger shelf", "RW cape .*", "RW cape", "RW gown .*"))


def perfume():
    """a scent bottle, its nozzle's tip at zero, looking away from the viewer, a gold cup on it for its light"""
    return use("bottle") + cup((0, 0.40, 1.6), 0.62, 0.2)


for _r in (1, 2):
    for _s in "WE":
        on("RW perfume %d-%s" % (_r, _s), "perfume", perfume, hides=("RW perfume bottle",))
        # the concept's bottle carries its bulb behind the nozzle: there it is drawn, squeezed as the grey one in the maid's other hand is (BulbAt, Perfume.cs)
        on("RW perfume %d-%s/RW perfume bulb" % (_r, _s), "bulb", lambda: use("bulb"), at=(-2.3, 2.7, K.BULB - 2.3), hides=("RW perfume bulb",))

BOARD = dict(y=12.0, z0=138.8, nose=159.6, z1=165.6, half=9.0, tip=4.5, thick=0.8)


def iron_board():
    """the ironing board under the king's robe: 18 x 26.8 m with its narrow nose to the north, 12 m up, a walnut rim round it, two pairs of crossed legs; about its middle on
    the hall's floor"""
    B = BOARD
    mid, y = (B["z0"] + B["z1"]) / 2, B["y"]
    p = lambda x, z: (x, mid - z)  # noqa: E731  (in the model's own x and z)
    around = [p(-B["half"], B["z0"]), p(B["half"], B["z0"]), p(B["half"], B["nose"]), p(B["tip"], B["z1"]), p(-B["tip"], B["z1"]), p(-B["half"], B["nose"])]
    tri = np.array([[around[0], around[i], around[i + 1]] for i in range(1, 5)])
    P = np.stack([tri[..., 0], np.full(tri.shape[:2], y - B["thick"]), tri[..., 1]], -1).astype(np.float32)
    from shapes import facing

    out = [("walnut", facing(S.Soup(P, np.broadcast_to(np.float32([0, -1, 0]), P.shape).copy(), (tri / METRES["walnut"]).astype(np.float32))))]
    P = np.stack([tri[..., 0], np.full(tri.shape[:2], y + 0.004), tri[..., 1]], -1).astype(np.float32)  # its linen cover: seen only beside the robe's round corners
    out.append(("plaster", facing(S.Soup(P, np.broadcast_to(np.float32([0, 1, 0]), P.shape).copy(), (tri / METRES["plaster"]).astype(np.float32)))))
    for a, b in zip(around, around[1:] + around[:1]):
        a, b = np.array([a[0], 0, a[1]]), np.array([b[0], 0, b[1]])
        d = b - a
        long, turn = float(np.hypot(d[0], d[2])), np.degrees(np.arctan2(-d[2], d[0]))
        out += put(nose(long + 0.12, y - 0.02, B["thick"]), (a + b) / 2, turn=turn)
    for z in (B["z0"] + 5, B["nose"] - 2):
        out += use("board_legs", at=(0, 0, mid - z)) + use("board_legs", at=(0, 0, mid - z - 0.55), flip=True)
    return out + rod((0, 5.785, mid - B["z0"] - 5), (0, 5.785, mid - B["nose"] + 2), 0.2, "brass")


fixed("iron_board", (0, 0, 152.2), ("RW ironing board( nose| leg| foot| bar| cover)?",), iron_board)
fixed("tongue_3400", (0, 12.0, 137.1), ("RW ironing board tongue S",), lambda: tongue(3.4))
fixed("tongue_2000", (0, 12.0, 166.6), ("RW ironing board tongue N",), lambda: tongue(2.0))


def robe_trim():
    """what does not move of the king's robe: the fur along its edge, the ermine collar, the two sleeves over the board's sides, the buttons; in the section's frame"""
    import robe

    return robe.fur_edge() + robe.collar() + robe.sleeves() + robe.buttons()


def robe_cloth():
    """only for the previews: in the game RoyalWardrobeRobe.cs lays the cloth"""
    import robe

    return robe.at(0.0)


PREVIEW = {"robe_cloth"}  # models that do not go into the game
fixed("robe_trim", (0, 0, 0), ("RW dress (cloth|trim|seams)", "RW ridge body"), robe_trim)
fixed("robe_cloth", (0, 0, 0), (), robe_cloth)
for _i in range(3):
    on("RW iron %d" % (_i + 1), "iron", lambda: use("iron"), hides=("RW iron (body|nose|sole|handle|handle post)",))

# ---------------------------------------------------------------- the last platform and the gate


def last_platform():
    """16 x 6.6 m and 16.8 high, clad as the walls are beside the terraces: ink-blue doors, over them tall fields with a light, turned pillars between them, a walnut beam
    under the floor's edge; about its middle on the hall's floor"""
    y, foot = 16.8, BEAM + 0.05
    out = put(slab(16.0, 6.6, "swe"), (0, y, 0))
    beam = [(-0.06, foot), (0.05, foot)] + ogee((0.05, foot + 0.05), (0.11, foot + 0.35)) + [(0.11, foot + 0.4), (0.06, foot + 0.45), (0.06, y - 0.72)] + ogee((0.06, y - 0.7), (0.09, y - 0.44)) + [(-0.06, y - 0.4)]
    out += put(bar(beam, -8.11, 8.11, "walnut"), (0, 0, 3.3))
    for x in (-3.595, 3.595):
        out += put(closed(5.7), (x, 0, 3.3))
    for x in (-7.19, 0.0, 7.19):
        out += put(pier(-0.03), (x, 0, 3.3))
    for s in (-1, 1):
        out += put(closed(6.6) + bar(beam, -3.3, 3.3, "walnut"), (s * 8, 0, 0), turn=s * 90.0)
    return out


fixed("last_platform", (0, 0, 183.7), ("RW last platform",), last_platform)
fixed("tongue_3400", (0, 16.8, 178.7), ("RW last platform tongue S",), lambda: tongue(3.4))

def gate():
    """a pair of tied curtains in its opening (6 x 8 m), as in the concept art, and behind them a pair of cream ones with the warm light of what lies beyond in them: one
    goes through between them, and no sky looks in. The crown over the arch stands on a round shelf before the ceiling's cornice, which would hide it"""
    out = use("gate_frame") + use("curtains", at=(0, 0, -0.5), size=(1.3, 1.157, 1.0)) + [("ink", wall(-3.05, 3.05, 7.45, 8.05, -0.02, "ink"))]  # behind the arch's shoulders
    for s in (-1, 1):
        out += [(m + A.LIT, p) for m, p in use("drape", at=(-0.6 * s, 0, -0.85 - 0.04 * s), size=(1.75, 1.8, 0.7), flip=s > 0)]
    out += turned([(0.0, 7.8), (0.3, 7.8)] + ogee((0.34, 7.84), (1.1, 8.04)) + [(1.16, 8.06), (1.16, 8.16), (0.0, 8.16)], "marble_cream", (0, 0, 0.62), fine(28, 12))
    return out + use("crown", at=(0, 8.15, 1.08), size=(0.42, 0.31, 0.2))


on("RW gate", "gate", gate, hides=("RW gate frame .",))

# ---------------------------------------------------------------- the maids beside the rails

for _i in range(4):
    on("RW hall/RW hall maids/RW hall maid#%d" % _i, "maid", lambda: use("maid"), yaw=180.0, hides=("RW hall maid",))
for _i in range(2):
    on("RW hall/RW hall maids/RW hall maid stool#%d" % _i, "stool", lambda: use("maid_stool"), hides=("RW hall maid stool",))

# ---------------------------------------------------------------- the cues that float over what they belong to: a gold cup under each

for _o in grey().objects:
    _n = _o["path"]
    if not _n.startswith("Cue ") or "/" in _n or (_n.startswith("Cue scepter N") and not SCEPTERS_JOINED):
        continue
    _P = grey().triangles(_o)[0].reshape(-1, 3)
    _c, _wide = (_P.min(0) + _P.max(0)) / 2, float(np.ptp(_P[:, 0]))
    if _n.startswith("Cue scepter SE") and _c[0] > 7.5:  # over the low wall of the earrings' chest: on a post (the other one: over the screen, R1202)
        fixed("cue_post", (_c[0], 7.55, _c[2]), (), lambda: signal_post(size=(0.8, 0.56, 0.8)))
    elif _n.startswith("Cue scepter NE"):  # on the trunk's wall, beside the post that carries the trunk's own light
        fixed("cue_cup_small", tuple(_c + MOVED[_n]), (), lambda: cup((0, -0.32, 0), 0.30, 0.2))
    elif _n.startswith(("Cue scepter", "Cue crown")):
        fixed("cue_cup_%d" % round(_wide * 100), (_c[0], _c[1], _c[2]), (), lambda w=_wide: cup((0, -w / 2 - 0.12, 0), w * 1.05, 0.2))


def made(name, which):
    return whole(MODELS[name], which)


if __name__ == "__main__":
    from hall import lacking

    print(len(MODELS), "models on", len(ROWS), "places")
    for n in MODELS:
        print("%-22s near %6d  far %6d" % (n, *(sum(len(s) for _, s in made(n, w)) for w in ("near", "far"))))
    print("not made yet:", *sorted(lacking))
