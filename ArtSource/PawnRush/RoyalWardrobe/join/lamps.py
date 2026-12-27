"""The room's lamps: where they hang and how strong they shine, in the numbers of Unity's own lights. The one table for all who need it: the game
(Assets/Resources/RoyalWardrobe/lamps.txt, written by unity.py, read by RoyalWardrobeLighting.cs), the bounced light (bounce.py) and the pictures (quicklook.py).

Frame: the section's in python: x east, y up, z = - north. A light of strength I falls on a surface facing it at d metres with I / d², fading out at its range, and
within a spot's cone between its two angles, as URP reckons it (falls()). The first strengths, colours and the chests' own lamps are the light study's (2026-12-26),
fitted to the concept's six pictures.
"""

import math

import course as W
import hall as H
import numpy as np
import place as P  # noqa: F401  (hall.LAMPS is filled when the hall is laid out)
import quicklook as Q

# Light.color, sRGB: the chandeliers' and all that shines with them; the small lamps', redder than their light is to look: white cloth close to a lamp loses its red
# first (there is no more than 255 of it) and turns yellow
WARM, SMALL = (1.0, 0.775, 0.66), (1.0, 0.68, 0.49)
#             kind, strength, range, angle, inner angle, colour, casts shadows, lit only when the camera is nearer than that (0: always)
LAYERS = {
    "down": ("spot", 55.0, 42.0, 150.0, 95.0, WARM, 0, 0),  # under a chandelier, straight down on the ways
    # the same in the shears' hall, narrower: a wider cone lights the garments on the shelves flat from before them, and nothing is left for their own lamps to do.
    # On the floor below they count for more (RoyalWardrobeLighting.Far), and so in the robe chamber
    "shears": ("spot", 190.0, 42.0, 80.0, 20.0, WARM, 0, 0),
    "high": ("spot", 30.0, 42.0, 80.0, 20.0, WARM, 0, 0),  # the same in the robe chamber, where they hang three abreast (the robe takes only a tenth of it)
    "up": ("spot", 62.0, 22.0, 172.0, 110.0, (1.0, 0.65, 0.485), 0, 0),  # and up, for the cream vault round it; warmer than the vault is to look, for the shade on it is blue
    "door": ("spot", 300.0, 45.0, 130.0, 70.0, WARM, 1, 0),  # low from over the doorway on the closets and up the lanes
    "front": ("spot", 100.0, 34.0, 74.0, 34.0, WARM, 0, 0),  # on every chest from before it: quilting, pearls and stones stand out
    "across": ("spot", 24.0, 30.0, 80.0, 36.0, WARM, 0, 0),  # and from the other lane's side
    # far beyond the gate and straight through its wall, on the robe, its ermine and the irons alone (a rendering layer of their own) and only while the camera is
    # north of 118: hung inside the room (up to 12-26 11:30 at (-5, 17.5, -172), 1300) it burnt whoever ran below it white. Near the robe a lamp's light is uneven
    # from one end to the other, from there it is even; no shadow, the wall would keep all of it out.
    "board": ("spot", 14400.0, 300.0, 30.0, 20.0, WARM, 0, 0),
    "rail1": ("spot", 100.0, 48.0, 90.0, 50.0, WARM, 0, 0),  # the clothes hanging on the two round rails, from the runner's side
    "rail2": ("spot", 195.0, 48.0, 90.0, 50.0, WARM, 0, 0),  # two, from either side: one from the middle burnt whoever ran at the robe's far end white
    "maid": ("spot", 180.0, 40.0, 70.0, 40.0, WARM, 0, 0),  # on each of the four maids, from above the way before her
    "closet": ("point", 7.5, 6.0, 0.0, 0.0, SMALL, 0, 45),  # behind every closet's signal, on the garments and the ladder
    "candle": ("point", 1.9, 6.0, 0.0, 0.0, (1.0, 0.66, 0.40), 0, 0),  # the wall lights and the gate's
    # the brass picture lamps over the shelves: weak, for whoever stands before them has them all, and lit from as far away as one sees the shelves; at 21 and 32
    # the linens were burnt yellow from close by and grey from across the hall
    "shelf": ("point", 8.0, 4.5, 0.0, 0.0, SMALL, 0, 48),
    "niche": ("point", 4.8, 5.5, 0.0, 0.0, SMALL, 0, 48),  # over what hangs in the arches of the gallery and beside the chests
    "disc": ("spot", 170.0, 32.0, 24.0, 15.0, WARM, 0, 0),  # on the two big shears' brass discs alone, from right above: metal has no light of its own to stand out by;
    # whoever rides on them stands in it too: at 420 a white pawn burnt out there
}
# what comes back of a kind's light, against what bounce.py finds (linear): the vault's lamps are orange only because the shade on the vault is blue, and a room lit
# by it would be orange too; and the robe must not dye the chamber
BACK = {"up": (1.0, 1.2, 1.35), "board": (0.4, 0.4, 0.4)}
HANGS = 6.4  # how far under its hook a chandelier's light is: under the whole of it, or its own arms would shade the room
CHANDELIERS = ((82.0, "down"), (121.0, "shears"), (999.0, "high"))  # up to where (north) which of them hang
DOOR = ((0.0, 15.0, -0.8), (0.0, 3.0, -11.0))  # where it shines from, what it looks at
BOARD = ((-16.0, 36.5, -256.0), (0.0, 13.0, -152.0))
RAIL1 = ((0.0, 23.0, -112.0), (0.0, 10.0, -133.0))
RAIL2 = [((s * 9.0, 25.0, -160.0), (0.0, 15.0, -178.0)) for s in (-1, 1)]
CHESTS = ((25.25, 13.75), (51.75, 11.25), (72.5, 13.5))  # the middle of each pair of chests, how far before it their front lamps hang
DISCS = (94.75, 110.25)  # the shears' middles
SHELF = (0.0, -0.55, 0.85)  # a picture lamp's light: before the shelf and under its glass, or it would only burn a hole into the wall above
CANDLE = (0.0, 0.3, 0.27)  # a wall light's: a little over the flames, toward the room
CANDLES_NEAR = 1.5
# the depth between the two lanes, seen from above: dim, as in the concept art. (south, north, half its width, up to where), what stays of the chandeliers' light and of
# the room's own there
PIT = (17.5, 81.5, 5.5, 6.4, 0.10, 0.35)
MAID = ((0.0, 18.0, 9.0), 12.0, 9.5)  # her lamp: before and above her feet, so far to the south; how high her face is


def candles(parts):
    """the middles of a model's groups of flames, what burns within CANDLES_NEAR metres of each other as one: a wall light, a chandelier"""
    pts = [s.P.reshape(-1, 3) for k, s in parts or [] if k == "flame"]
    left, groups = np.concatenate(pts) if pts else np.zeros((0, 3)), []
    while len(left):
        m = np.zeros(len(left), bool)
        m[0] = True
        while True:
            lo, hi = left[m].min(0) - CANDLES_NEAR, left[m].max(0) + CANDLES_NEAR
            more = ((left > lo) & (left < hi)).all(1)
            if more.sum() == m.sum():
                break
            m = more
        groups.append((left[m].min(0) + left[m].max(0)) / 2)
        left = left[~m]
    return groups


def table(g):
    """[(layer, place, way it looks)] of every lamp of the room; g: the grey box"""
    rows, burning, down = [], {}, np.array([0, -1.0, 0])

    def spot(layer, at, to):
        way = np.subtract(to, at)
        rows.append((layer, np.array(at, float), way / np.linalg.norm(way)))

    for name, book, turn, at in Q.rows(g):
        if name == "chandelier":
            here = at - (0, HANGS, 0)
            rows += [(next(k for z, k in CHANDELIERS if -at[2] < z), here, down), ("up", here, -down)]
            continue
        if name not in burning:
            burning[name] = candles(Q.copy(book, name, "near"))
        rows += [("candle", turn @ (c + CANDLE) + at, down) for c in burning[name]]
        rows += [("shelf", turn @ np.add(p[:3], SHELF) + at, down) for p in H.LAMPS.get(name, [])]
        rows += [("niche", turn @ np.array(p, float) + at, down) for p in H.NICHES.get(name, [])]
        if name == "maid":
            spot("maid", turn @ np.array(MAID[0]) + at + (0, 0, MAID[1]), at + (0, MAID[2], 0))
    for k, xs in enumerate(W.CLOSETS):
        rows += [("closet", np.array([x, W.STOREY * k + 2.00, -(8 + 3 * k) - 0.25]), down) for x in xs]
    spot("door", *DOOR)
    spot("board", *BOARD)
    spot("rail1", *RAIL1)
    for from_, to in RAIL2:
        spot("rail2", from_, to)
    for z in DISCS:
        spot("disc", (0.0, 26.0, -z), (0.0, 7.2, -z))
    for z, before in CHESTS:
        for side in (-1, 1):
            spot("front", (side * 3.5, 19.0, -(z - before)), (side * 10.5, 9.0, -z))
            spot("across", (-side * 2.5, 21.0, -(z + 1.0)), (side * 12.0, 10.0, -(z + 1.0)))
    return rows


def linear(c):
    c = np.asarray(c, float)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def power(layer):
    """how strong a lamp of this kind shines, in its colour (linear)"""
    return LAYERS[layer][1] * linear(LAYERS[layer][5])


def falls(layer, at, way, points, cone=None):
    """how much of a lamp's light reaches these places, whichever way they face (no shadows), and the ways to it: (n,), (n, 3); cone: another one than its own"""
    kind, strength, reach, angle, inner = LAYERS[layer][:5]
    angle, inner = cone or (angle, inner)
    v = np.asarray(at, np.float32) - points
    d2 = np.maximum((v * v).sum(1), 1e-4)
    to = v / np.sqrt(d2)[:, None]
    e = strength / d2 * np.clip(1 - (d2 / (reach * reach)) ** 2, 0, 1) ** 2
    if kind == "spot":
        c0, c1 = math.cos(math.radians(angle / 2)), math.cos(math.radians(inner / 2))
        e = e * np.clip((to @ -np.asarray(way, np.float32) - c0) / (c1 - c0), 0, 1) ** 2
    return e.astype(np.float32), to.astype(np.float32)


def text(g):
    """lamps.txt; Unity's frame: z north"""
    n3 = lambda v: "%.3f %.3f %.3f" % (v[0] + 0.0, v[1] + 0.0, -v[2] + 0.0)  # noqa: E731
    lines = ["# written by ArtSource/PawnRush/RoyalWardrobe/join/unity.py from lamps.py"]
    lines += ["layer %s %s %g %g %g %g %g %g %g %d %g" % (k, v[0], *v[1:5], *v[5], *v[6:]) for k, v in LAYERS.items()]
    return "\n".join(lines + ["lamp %s %s %s" % (k, n3(at), n3(way)) for k, at, way in table(g)]) + "\n"


if __name__ == "__main__":
    import collections

    from grey import Grey

    rows = table(Grey())
    print(dict(collections.Counter(r[0] for r in rows)))
    for r in rows:
        if r[0] not in ("shelf", "up", "closet"):
            print(r[0], np.round(r[1] * (1, 1, -1), 2), np.round(r[2] * (1, 1, -1), 2))
