"""The grain of the wood: the streaks of the ordered picture of light oak, laid along every board, post and beam.

The siege tower, the wheels and the boards were generated nearly plain, and the beams are the siege tower's own post drawn out to fifteen metres: beside the
concept, where every log shows its streaks, that looked like orange plastic (12-25). So every spot of their pictures gets the light and dark of the picture
of oak that was ordered for the carriage yard (Assets/Art/PawnRushCarriageYard/Textures/RCY_Oak_Albedo.png), at its true size on the wood, running along the
timber it belongs to; every board lies elsewhere on it and has a shade of its own. The beams wear the oak itself. Nothing is painted here: the rules only
say which spot of the ordered picture lies where. The generated ladder brought its own streaks along.
"""

import colour as C
import grain as GR
import numpy as np
from ground import linear, srgb8
from outfit import LONG, OAK, RAIL, STOUT, rungs

LIGHT, HUE = 1.6, 0.6  # how strong its light and dark and its turn of hue are against its own (tried beside the concept's ladders)
SOFT = 0.7  # the great knight's streaks against the others': it was ordered with softer ones
SHADE = 0.05  # how far a whole board is lighter or darker than its neighbours
PANEL = 0.84  # the siege tower's boards against the frame before them: in the concept they lie a good step darker
SIZES = dict(siege=4096, planks=2048, wheel=2048, ladder=2048, knight=2048)  # how wide their pictures become: their own are too coarse for a streak

# The siege tower (devices.siege's frame), measured on its own picture and depth. Its sides, seen from outside, b to the right: west, east, north, south
SIDES = ((0, -1, 2, 1), (0, 1, 2, -1), (2, -1, 0, -1), (2, 1, 0, 1))  # the axis it looks along, which way; the axis b runs along, which way
POST = (2.8, 2.8, 2.64, 2.64)  # from this |b| on a corner post
OUT = 3.155  # rails and posts stand out farther than this, boards and braces less
SEAMS = ((-1.93, -0.76, 0.79, 1.94), (-1.77, -0.61, 0.91, 2.04), (-1.25, 0.17, 1.56), ())  # b of the seams between a side's boards
BRACES = (2.2, 7.65)  # between these heights a side's boards wear two crossed braces, the one that rises to the right over the other
# b and height of a brace's middle, its slope (degrees), half its width
CROSS = (
    ((0.094, 4.9, 45.4, 0.467), (-0.062, 4.9, -44.9, 0.466)),
    ((0.034, 4.9, 44.0, 0.485), (-0.088, 4.9, -45.6, 0.451)),
    ((0.088, 4.8, 44.4, 0.503), (-0.017, 4.9, -44.6, 0.471)),
    (),
)
RAILS = (1.7, 8.05, 11.5, 14.85)  # how high its rails lie; the boards behind them end there
ROOF, ROOF_SEAMS = 17.04, (-2.13, -0.55, 1.0, 2.52)  # from this height on the roof, z of the seams between its boards
PITH = 4.0  # metres from the great knight's middle to the middle of its tree, along x and along z
DENT = ((-3.2, 15.7, -2.72), (-2.9, 17.03, -1.99))  # a board in whose relief the bake left a dent that is not there: a grey smear in the sun


def streaks(oak, dots):
    """the ordered picture (h, w, 3 bytes) as how far every spot is from its mean, in logarithms, `dots` to a metre of wood"""
    from PIL import Image

    n = min(int(round(OAK * dots)), len(oak))
    lap = 32  # it repeats, so it is made smaller together with its own other side
    k = len(oak) / n
    big = Image.fromarray(np.pad(oak, ((lap, lap), (lap, lap), (0, 0)), "wrap"))
    small = np.asarray(big.resize((n, n), Image.LANCZOS, box=(lap, lap, lap + n * k, lap + n * k)))
    c = np.log(np.maximum(linear(small), 1e-4))
    light = np.log(np.exp(c) @ GR.EYE)[..., None]
    hue = c - light
    return ((light - light.mean()) * LIGHT + (hue - hue.mean((0, 1))) * HUE).astype(np.float32)


def laid(look, along, across):
    """the streaks at these places (metres along and across the grain), between its dots"""
    n = len(look)
    x, y = along / OAK * n - 0.5, across / OAK * n - 0.5
    i, j = np.floor(x).astype(np.int64), np.floor(y).astype(np.int64)
    f, g = (x - i)[:, None].astype(np.float32), (y - j)[:, None].astype(np.float32)
    at = lambda b, a: look[b % n, a % n]  # noqa: E731
    return (at(j, i) * (1 - f) + at(j, i + 1) * f) * (1 - g) + (at(j + 1, i) * (1 - f) + at(j + 1, i + 1) * f) * g


def siege(P, N, _):
    """-> along and across the grain (metres), which timber (whole numbers), how light: of points on the siege tower"""
    x, y, z = P.T
    along, across = y.copy(), np.abs(z) - np.abs(x)  # a corner post: up it, and round its edge
    which = (x > 0) + 2 * (z > 0)
    light = np.ones(len(P), np.float32)
    level = np.abs(N[:, 1]) > 0.6
    rung, floor = np.abs(y[:, None] - np.array(RAILS)).argmin(1), np.searchsorted(RAILS, y)
    for i, (a, way, c, right) in enumerate(SIDES):
        b, out = P[:, c] * right, P[:, a] * way
        here = (out >= np.abs(b)) & (np.abs(b) < POST[i]) & (y < ROOF)
        cross = np.zeros(len(P), bool)
        for j in range(len(CROSS[i]))[::-1]:  # the upper brace last
            b0, y0, slope, half = CROSS[i][j]
            sin, cos = np.sin(np.radians(slope)), np.cos(np.radians(slope))
            k = here & (y > BRACES[0]) & (y < BRACES[1]) & (np.abs((b - b0) * sin - (y - y0) * cos) < half)
            along[k], across[k], which[k] = ((b - b0) * cos + (y - y0) * sin)[k], ((b - b0) * sin - (y - y0) * cos)[k], 4 + 2 * i + j
            cross |= k
        rail = here & ((out > OUT) | (level & ~cross))
        along[rail], across[rail], which[rail] = b[rail], (y + out)[rail], 12 + 4 * i + rung[rail]
        board = here & ~rail & ~cross
        across[board], which[board], light[board] = b[board], 30 + 5 * (5 * i + floor[board]) + np.searchsorted(SEAMS[i], b[board]), PANEL
    flat = (y > ROOF) | (level & (np.abs(x) < POST[0]) & (np.abs(z) < POST[2]) & (y < 1.4))  # the roof, and the floor under it all
    edge = flat & (np.abs(N[:, 0]) > 0.6)
    along[flat], across[flat], which[flat] = x[flat], (z + y)[flat], 130 + np.searchsorted(ROOF_SEAMS, z[flat])
    along[edge], across[edge], which[edge] = z[edge], y[edge], 135 + (x[edge] > 0)
    return along, across, which, light


def planks(P, N, _):
    """the same of points on the set of six boards, 1 x 1: as large as it lies on a siege tower's floor or a trap"""
    x, y, z = P.T
    end = np.abs(N[:, 0]) > 0.6  # a board's ends show no streaks
    return np.where(end, np.nan, x * 3.6), z * 2.2 + y, np.floor((z + 0.5) * 6).clip(0, 5).astype(int) + 6 * (N[:, 1] < -0.3), np.ones(len(P), np.float32)


def wheel(P, N, _):
    """the same of points on the wheel, 4 m across, its axle along x: round the rim, out along the spokes, across the drum's slats"""
    x, y, z = P.T
    r, a = np.hypot(y, z), np.arctan2(y, z)
    along, across = a / (2 * np.pi) * 4 * OAK, r + x  # the picture four times round: it meets itself
    which = (x > 0).astype(int)
    hub, spoke = r < 0.5, (r > 0.5) & (r < 1.42)
    along[hub] = a[hub] / (2 * np.pi) * OAK
    k = np.round(a / (np.pi / 4)).astype(int)
    along[spoke], across[spoke], which[spoke] = r[spoke], (r * np.sin(a - k * np.pi / 4) + x)[spoke], 2 + k[spoke] % 8
    slat = (np.abs(N[:, 0]) < 0.5) & (r > 1.94) & (np.abs(x) < 0.4)
    along[slat], across[slat], which[slat] = x[slat], a[slat] * 2.0, 10 + np.floor(a[slat] / np.radians(18)).astype(int) % 20
    return along, across, which, np.ones(len(P), np.float32)


def ladder(P, N, piece):
    """the same of points on the long ladder, as large as outfit.stout makes it. The picture goes once along each of its middles, so that it meets itself
    wherever one of them is left out"""
    x, y, z = P.T
    way = np.where(x > 0, 1, -1)
    mid = piece["soup"].P[:, :, 2]
    z = z - (mid.min() + mid.max()) / 2
    r = (piece["soup"].box()[1][0] - RAIL) / 2
    along, across = y / LONG[1] * OAK, np.arctan2(x * way - RAIL - r, z) * r * STOUT * way
    which = (x > 0).astype(int)
    lo, hi = rungs(piece["soup"])
    i = np.abs(y[:, None] - (lo + hi) / 2).argmin(1)
    k = np.abs(x) < RAIL
    along[k], across[k], which[k] = x[k], (np.arctan2(y - (lo + hi)[i] / 2, z) * (hi - lo)[i] / 2 * STOUT)[k], 2 + i[k]
    return along, across, which, np.ones(len(P), np.float32)


def knight(P, N, _):
    """the same of points on the great knight, which was ordered as carved from one big block: its streaks run up through it, and round the middle of the tree
    beside it, so that they turn to rings where it was cut across. The block's wood is twice as broad as a board's"""
    x, y, z = P.T
    return y / 2, np.hypot(x + PITH, z + PITH) / 2, np.zeros(len(P), int), np.ones(len(P), np.float32)


LIES = dict(siege=siege, planks=planks, wheel=wheel, ladder=ladder, knight=knight)
DOTS = dict(siege=110, planks=300, wheel=200, ladder=230, knight=390)  # about how many dots of their pictures lie on a metre of oak in the game


def over(pics, have, oak):
    """pics: material -> (colour, normal) -> the same with the grain on the wood, and "timber", what the beams wear (outfit.grained lays it on them).
    have: the prepared pieces, oak: the ordered picture (h, w, 3), bytes"""
    from PIL import Image
    from scipy.ndimage import distance_transform_edt

    nearest = lambda x, k: x[tuple(distance_transform_edt(~k, return_distances=False, return_indices=True))]  # noqa: E731
    out = dict(pics)
    for i, (name, rule) in enumerate(LIES.items()):
        c, normal = pics[name]
        n = SIZES[name]
        P, N, _, done = GR.told([(s, lambda p: np.zeros(len(p), np.int64)) for s in (have[name]["soup"], have[name]["far"])], n)
        along, across, which, light = rule(P[done], N[done], have[name])
        rng = np.random.default_rng(5 + i)
        off = rng.uniform(0, OAK, (which.max() + 1, 2)).astype(np.float32)
        own = np.exp(rng.uniform(-1, 1, which.max() + 1) * SHADE).astype(np.float32)
        plain = np.isnan(along)
        g = laid(streaks(oak, DOTS[name]), np.where(plain, 0, along) + off[which, 0], across + off[which, 1])
        whole = np.ones((n, n, 3), np.float32)
        whole[done] = np.exp(np.where(plain[:, None], 0, g) * (SOFT if name == "knight" else 1)) * (light * own[which])[:, None]
        big = np.asarray(Image.fromarray(c).resize((n, n), Image.BICUBIC))
        strong = (big.max(-1).astype(np.float32) - big.min(-1)) / np.maximum(big.max(-1), 1)
        wood = np.clip((strong - 0.25) / 0.2, 0, 1)
        if name == "siege":
            q = P[:: n // len(normal), :: n // len(normal)]
            normal = np.where(
                (done[:: n // len(normal), :: n // len(normal)] & ((q > DENT[0]) & (q < DENT[1])).all(-1))[..., None], np.uint8([128, 128, 255]), normal
            )
        out[name] = (srgb8(linear(big) * (nearest(whole, done) * wood[..., None] + 1 - wood[..., None])), normal)
    out["timber"] = (np.rot90(srgb8(C.of(C.WOOD) * np.exp(streaks(oak, 1e9)))).copy(), None)  # its streaks run upwards
    return out
