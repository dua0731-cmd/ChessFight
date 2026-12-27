"""The wall tops' floor of rammed stone as a material of the game: its relief and its smoothness meet the game's own light, nothing of that is painted.

dy first got a painted picture of rammed stone up there and wanted "성위 바닥만 이제 그림 텍스처가 아니라 PBR? 근데 그림체는 스타일라이즈인 그런 느낌", a little less
brushed than that (12-25, 18:01), and took the softer of two reliefs (18:37, "그냥 약하기로 할게"). Three sheets of its stones were ordered, each as a clean
colour and as heights (concept/pieces.py, MAPS). The rules here make no stone: they take the ordered ones out of the sheets, each whole, lay them on a floor
that repeats every SPAN metres, some deeper in the mortar than others, and turn heights into what the game reads: slopes, how much of the sky a spot sees,
how smooth it is. The fine unevenness of the stones and the sand of the mortar are those of the ordered worn slab (worn_?_height.png).

    python3 rammed.py <folder with rammed_?.png, rammed_?_base.png, rammed_?_height.png, worn_?_height.png> [soft | strong]     writes rammed.pkl there

rammed.pkl: (colour, normal, mask) as bytes, SIZE points wide, the mask half of it: red = metal (none), green = how much of the sky a spot sees, alpha = how
smooth it is.
"""

import os
import pickle
import sys

import colour as C
import numpy as np
from ground import linear, srgb8
from paving import SPAN
from PIL import Image

SIZE = 2048
DOTS = SIZE / SPAN  # points to a metre of the floor
SHEET = 4.4  # metres: how wide a sheet was ordered
TAKES = dict(a=-1, b=0, c=-4)  # how many points the heights of a sheet lie below its colours
STONES = 0.72  # how large its stones lie here against that
SEED, COVER = 5, 0.46  # which floor of many; how much of it is stone
GROOVE = 26  # so far round a stone its groove is taken along (points of the sheet)
GAP = (7, 20)  # the least mortar between two stones, from the narrowest to the widest (points)
GRAVEL = 330  # how many small stones lie in the mortar, for stones 0.7 as large as ordered
COOL = np.array([1.0, 0.985, 0.93], np.float32)  # what the greyer ones among the stones lean to
# rise: how high a free stone stands over the mortar (metres), facet: how much of the ordered planes its worn top keeps, hand and grain: the unevenness of
# the stones and of the mortar's sand (metres), groove: how deep the mortar lies along a stone, even: over how many points heights are evened, contrast and
# keep: how much of the sheets' light and dark and of their hues stays, stain: how much of the painted floor's mottling, dark: how much darker a hollow is,
# gloss: how smooth mortar and stone are, sky: how much of the sky a hollow loses, rim: how much lighter a stone's edge is, tone and grey: how far one stone
# is lighter and greyer than the next
LOOKS = dict(
    soft=dict(
        **dict(rise=0.010, facet=0.055, hand=0.00045, grain=0.00016, groove=0.24, even=1.3, contrast=0.45, keep=0.30, stain=0.60, dark=0.08),
        **dict(gloss=(0.08, 0.26), sky=0.8, rim=0.02, tone=0.035, grey=0.10),
    ),
    strong=dict(
        **dict(rise=0.019, facet=0.12, hand=0.0009, grain=0.00042, groove=0.30, even=1.0, contrast=0.52, keep=0.42, stain=0.30, dark=0.14),
        **dict(gloss=(0.10, 0.40), sky=1.0, rim=0.04, tone=0.065, grey=0.22),
    ),
)
LOOK = "soft"


def ramp(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def blur(a, wide):
    from scipy.ndimage import gaussian_filter

    return gaussian_filter(a, wide, mode="wrap")


def outside(on):
    """how far every point lies from the nearest one that is on (points)"""
    from scipy.ndimage import distance_transform_edt

    return distance_transform_edt(~on)


def closed(a, wide=30):
    """a picture that nearly repeats, made to repeat: the step between its two ends is shared out over `wide` points on both sides"""
    for axis in (0, 1):
        q = np.moveaxis(a, axis, 0)
        step = q[:3].mean(0) - q[-3:].mean(0)
        step = blur(step, (4, 0) if step.ndim == 2 else 4)
        i, n = np.arange(len(q)), len(q)
        share = np.zeros(n, np.float32)
        share[:wide] = -0.5 * (1 - i[:wide] / wide)
        share[-wide:] = 0.5 * (1 - (n - 1 - i[-wide:]) / wide)
        a = np.moveaxis(q + share.reshape(-1, *[1] * (q.ndim - 1)) * step[None], 0, axis)
    return a.astype(np.float32)


def grey(path):
    return np.asarray(Image.open(path).convert("L")).astype(np.float32) / 255


# ---------------------------------------------------------------- the ordered stones


def sheet(folder, take, by):
    """a sheet -> its clean colour (logarithms), the mottling of its painted picture (the same, without what is painted along the stones' edges), its heights
    with the mortar at 0, and where it shows stone. by: how far the heights lie below the colours"""
    pic = lambda name: linear(np.asarray(Image.open(os.path.join(folder, "rammed_%s.png" % name)).convert("RGB")))  # noqa: E731
    base, painted = pic(take + "_base").astype(np.float32), pic(take) @ C.LUM
    high = np.roll(grey(os.path.join(folder, "rammed_%s_height.png" % take)), by, 0)
    light = base @ C.LUM
    mortar, stone = np.median(light[light < np.percentile(light, 45)]), np.median(light[light > np.percentile(light, 75)])
    on = blur((light - mortar) / (stone - mortar), 0.8) > 0.5
    free = outside(on) > 14
    level = blur(np.where(free, high, 0), 50) / np.maximum(blur(free.astype(np.float32), 50), 1e-4)  # the mortar's slow waves
    q = np.log(np.maximum(painted, 1e-4))
    far = ramp(6, 18, outside(on) + outside(~on))
    stain = np.zeros_like(q)
    for k in (on, ~on):
        mean = blur(np.where(k, q * far, 0), 45) / np.maximum(blur((k * far).astype(np.float32), 45), 1e-3)
        stain += np.where(k, (q - mean) * far, 0)
    return dict(colour=np.log(closed(base).clip(1e-3)), stain=stain.astype(np.float32), high=closed(high - level), on=on)


def stones(sheet, take):
    """every stone of a sheet, whole: layers (h, w, 6): colour (3), stain, height, how far inside its outline a point lies. The outline is that of its heights;
    the colours, whose stones lie a few points beside, are moved under it. Stones whose colour and heights do not agree are left out"""
    from scipy.ndimage import binary_fill_holes, distance_transform_edt, find_objects, gaussian_filter, label

    pad, side = 420, len(sheet["on"])
    colour, stain, high, on = (np.pad(sheet[k], ((pad, pad), (pad, pad)) + ((0, 0),) * (sheet[k].ndim - 2), "wrap") for k in ("colour", "stain", "high", "on"))
    names, _ = label(gaussian_filter(high, 1.2) > 0.055)
    out, lost = [], 0
    for i, (ys, xs) in enumerate(find_objects(names)):
        m = names[ys, xs] == i + 1
        area = int(m.sum())
        if area < 700 or min(ys.start, xs.start) < 40 or max(ys.stop, xs.stop) > len(high) - 40:
            continue
        cy, cx = ys.start + np.nonzero(m)[0].mean(), xs.start + np.nonzero(m)[1].mean()
        if not (pad <= cy < pad + side and pad <= cx < pad + side):
            continue
        e = GROOVE + 6
        Y, X = slice(ys.start - e, ys.stop + e), slice(xs.start - e, xs.stop + e)
        m = outside(binary_fill_holes(names[Y, X] == i + 1)) < 4.5  # that height lies a little inside the edge
        near, best = outside(m) < 12, (-1.0, 0, 0)
        moved = lambda dy, dx: (slice(Y.start + dy, Y.stop + dy), slice(X.start + dx, X.stop + dx))  # noqa: E731
        for dy in range(-9, 10):
            for dx in range(-9, 10):
                b = on[moved(dy, dx)]
                fits = (m & b).sum() / max((m | (b & near)).sum(), 1)
                if fits > best[0]:
                    best = (fits, dy, dx)
        if best[0] < 0.84:
            lost += 1
            continue
        at = moved(*best[1:])
        inside = distance_transform_edt(on[at] & near) > 1.5
        _, (iy, ix) = distance_transform_edt(~inside, return_indices=True)  # where the colour ends before the outline, its nearest goes on
        deep = gaussian_filter(distance_transform_edt(m) - distance_transform_edt(~m), 1.0)
        layers = [colour[at][iy, ix], stain[at][iy, ix][..., None], high[Y, X][..., None], deep[..., None]]
        out.append(dict(layers=np.concatenate(layers, -1).astype(np.float32), area=area, name="%s%d" % (take, i)))
    print("  sheet %s: %d stones, %d left out" % (take, len(out), lost))
    return out


def turned(stone, angle, flip, size):
    """a stone's layers turned by an angle and `size` times as large"""
    from scipy.ndimage import affine_transform, gaussian_filter

    p = stone["layers"][:, ::-1] if flip else stone["layers"]
    h, w = p.shape[:2]
    n = int(np.ceil(np.hypot(h, w) / 2 * size)) * 2 + 2
    c, s = np.cos(angle) / size, np.sin(angle) / size
    M = np.array([[c, -s], [s, c]])
    o = np.array([h / 2 - 0.5, w / 2 - 0.5]) - M @ np.array([n / 2 - 0.5] * 2)
    soft = max(0.0, (1 / size - 1) * 0.45)
    out = []
    for i in range(6):
        a = gaussian_filter(p[..., i], soft) if soft else p[..., i]
        out.append(affine_transform(a, M, o, (n, n), order=1, mode="constant" if i == 5 else "nearest", cval=-60.0))
    out = np.stack(out, -1)
    out[..., 5] *= size
    return out.astype(np.float32)


# ---------------------------------------------------------------- the floor


def places(bag, cover, seed, size, small=8):
    """where the stones lie on the repeating floor, the large ones first, each where the floor is emptiest so far: [(stone, angle, flip, y, x)]"""
    rng = np.random.default_rng(seed)
    n = SIZE // small
    taken, out, last = np.zeros((n, n), np.float32), [], {}
    full, want = sum(q["area"] for q in bag) * size * size, cover * SIZE * SIZE
    turns = int(np.ceil(want / full)) + 1
    line = [q for q in sorted(bag, key=lambda q: -q["area"]) for _ in range(turns)]
    line = [q for q in line if rng.random() < want / (full * turns) * 1.06]  # the shares of large and small stay the sheets'
    Y, X = np.mgrid[:n, :n]
    moved = lambda a, b: np.fft.irfft2(np.fft.rfft2(a) * np.conj(np.fft.rfft2(b)), s=(n, n))  # noqa: E731  how much of a lies under b wherever b goes
    for q in line:
        best = None
        wide, share = (22, 0.01) if q["area"] > 12000 else (9, 0.06) if q["area"] > 4000 else (6, 0.2)  # a large one the most strictly
        for _ in range(3):
            angle, flip = rng.uniform(0, 2 * np.pi), rng.random() < 0.5
            deep = turned(q, angle, flip, size)[..., 5][::small, ::small]
            gap, h = rng.uniform(*GAP), deep.shape[0]
            if h > n:
                continue
            m, body = np.zeros((n, n), np.float32), np.zeros((n, n), np.float32)
            m[:h, :h], body[:h, :h] = deep > -gap, deep > 0
            free = moved(taken, m) < 0.5
            if not free.any():
                continue
            w = np.where(free, 1 - moved(blur(taken, wide), body) / body.sum(), -1.0)
            for y, x in last.get(q["name"], ()):  # the same stone is not near itself
                dy, dx = np.abs((Y - y + n / 2) % n - n / 2), np.abs((X - x + n / 2) % n - n / 2)
                w = np.where(np.hypot(dy, dx) < n * 0.33, -1, w)
            if w.max() < 0:
                continue
            at = int(rng.choice(np.flatnonzero(w.ravel() >= np.quantile(w[w >= 0], 1 - share))))
            if best is None or w.ravel()[at] > best[0]:
                best = (w.ravel()[at], angle, flip, at // n, at % n, deep)
        if best is None:
            continue
        _, angle, flip, y, x, deep = best
        g = np.ix_((y + np.arange(len(deep))) % n, (x + np.arange(len(deep))) % n)
        taken[g] = np.maximum(taken[g], deep > 0)
        last.setdefault(q["name"], []).append((y, x))
        out.append((q, angle, flip, y * small, x * small))
    return out


def mortar(sheets, rng, size):
    """the ground between the stones: the sheets' own mortar (stain, height), laid in round patches turned over, taken only far from their stones"""
    out, W = np.zeros((SIZE, SIZE, 2), np.float32), np.full((SIZE, SIZE), 1e-3, np.float32)
    yy, xx = np.mgrid[:SIZE, :SIZE]
    for j in range(14):
        a = sheets[j % len(sheets)]
        q = np.stack([a["stain"], a["high"], ramp(14, 34, outside(a["on"])).astype(np.float32)], -1)
        q = np.rot90(q, int(rng.integers(4)))
        q = (q[:, ::-1] if rng.random() < 0.5 else q).copy()
        h = int(round(len(a["on"]) * size))
        q = np.stack([np.asarray(Image.fromarray(q[..., i]).resize((h, h), Image.BICUBIC)) for i in range(3)], -1)
        y, x = rng.integers(0, h, 2)
        q = np.tile(q, (int(np.ceil((SIZE + h) / h)) + 1,) * 2 + (1,))[y : y + SIZE, x : x + SIZE]
        cy, cx = rng.integers(0, SIZE, 2) if j > 8 else (np.array([(j // 3 + 0.5), (j % 3 + 0.5)]) * SIZE / 3).astype(int)
        d = np.hypot((yy - cy + SIZE / 2) % SIZE - SIZE / 2, (xx - cx + SIZE / 2) % SIZE - SIZE / 2)
        w = ((ramp(620, 300, d) * q[..., 2] + 1e-4 * ramp(700, 500, d)) ** 2).astype(np.float32)
        out += q[..., :2] * w[..., None]
        W += w
    return out / W[..., None]


class Floor:
    """what lies where: colour (logarithms, then linear), stain, height, how far inside or outside the nearest stone (points), how much of a stone shows,
    which stone"""

    def __init__(self, sheets, rng, size):
        ground = mortar(sheets, rng, size)
        self.ground = np.log(np.mean([np.exp(a["colour"][~a["on"]]).mean(0) for a in sheets], 0))
        self.colour = np.broadcast_to(self.ground, (SIZE, SIZE, 3)).astype(np.float32).copy()
        self.stain, self.high = ground[..., 0].copy(), blur(ground[..., 1], 7)
        self.near, self.shown = np.full((SIZE, SIZE), -99.0, np.float32), np.zeros((SIZE, SIZE), np.float32)
        self.which, self.deep, self.taken = np.zeros((SIZE, SIZE), np.int32), np.zeros((SIZE, SIZE), np.float32), np.zeros((SIZE, SIZE), bool)

    def at(self, y, x, n):
        return np.ix_((y + np.arange(n)) % SIZE, (x + np.arange(n)) % SIZE)

    def put(self, layers, y, x, size, sink, tone, name):
        """sink: how high the mortar stands over the stone's own edge (0: the whole stone lies free, 0.12: only its top shows)"""
        g, inner, e = self.at(y, x, len(layers)), layers[..., 5], GROOVE * size
        old, high = self.high[g], layers[..., 4] - sink
        free = max(0.0, 1 - sink / 0.05)  # the mortar laps over a sunk one: it has no groove of its own
        inside = (inner > 0) & (high > old - 0.02 * (sink > 0))
        groove = np.where(inner > 0, 0, np.minimum(layers[..., 4], 0) * ramp(-e, -e * 0.45, inner) * free)
        self.deep[g] = np.where(inside, 0, np.minimum(self.deep[g], groove))
        lift = np.where(inner > 0, high, -9.0)
        over = 1 / (1 + np.exp(-np.clip((lift - old) / 0.012, -30, 30))) if sink > 0.01 else ramp(-0.8, 0.8, inner)
        show = np.where(inner > -1.5, over, 0) * ramp(-1.2, 1.2, inner)
        clean = 1 - 0.45 * min(sink / 0.12, 1)  # a sunk one is dusted with mortar
        c = show[..., None]
        self.colour[g] = self.colour[g] * (1 - c) + ((layers[..., :3] + tone) * clean + self.ground * (1 - clean)) * c
        self.stain[g] = self.stain[g] * (1 - show) + layers[..., 3] * show
        self.shown[g] = np.maximum(self.shown[g] * (1 - show), show * clean)
        lies = np.maximum(old, 0) * (1 - show) + high * show if sink > 0.01 else high
        self.high[g] = np.where(inner > 0, lies, old * (1 - ramp(-e, -2, inner) * free))
        self.near[g] = np.maximum(self.near[g], inner)
        self.which[g] = np.where(inside, name, self.which[g])
        self.taken[g] |= inner > -4


def laid(folder, seed=SEED, cover=COVER, size=STONES):
    """the whole floor"""
    sheets = [sheet(folder, take, by) for take, by in TAKES.items()]
    bag = [q for a, take in zip(sheets, TAKES) for q in stones(a, take)]
    size = DOTS / (len(sheets[0]["on"]) / SHEET) * size
    where = places(bag, cover, seed, size)
    rng = np.random.default_rng(seed + 50)
    f = Floor(sheets, rng, size)
    for j, (q, angle, flip, y, x) in enumerate(where):
        r = rng.random()  # not quite half of them lie free, the others under more or less mortar
        sink = 0.0 if r < 0.45 else float(rng.uniform(0.02, 0.07)) if r < 0.8 else float(rng.uniform(0.07, 0.13))
        f.put(turned(q, angle, flip, size), y, x, size, sink, rng.normal(0, 0.035), j + 1)
    # gravel: the smallest of the stones once more, smaller still, in loose groups
    small, spots, n = [q for q in bag if 1200 < q["area"] < 6000], rng.integers(0, SIZE, (70, 2)), 0
    many = int(GRAVEL * (0.7 / STONES) ** 0.5)
    for _ in range(4000):
        if n >= many:
            break
        c = spots[rng.integers(len(spots))] if rng.random() < 0.7 else rng.integers(0, SIZE, 2)
        y, x = (c + rng.normal(0, 60, 2)).astype(int) % SIZE
        q = small[rng.integers(len(small))]
        k = float(np.clip(rng.lognormal(np.log(0.26), 0.35), 0.16, 0.5)) * np.sqrt(3000 / q["area"]) * size
        a = turned(q, 0.0, False, k)
        if (f.taken[f.at(y, x, len(a))] & (a[..., 5] > -5)).any():
            continue
        a = turned(q, rng.uniform(0, 6.28), rng.random() < 0.5, k)
        a[..., 4] *= 0.42  # a chip is as much lower as it is smaller
        f.put(a, y, x, k, 0.0, rng.normal(-0.04, 0.05), 900 + n)
        n += 1
    f.high += f.deep
    f.colour = np.exp(f.colour)
    print("  floor: %d stones and %d of gravel, %.0f%% of it stone" % (len(where), n, 100 * (f.shown > 0.3).mean()))
    return f


# ---------------------------------------------------------------- what the game reads


def worn(folder):
    """the heights of the ordered worn slab (three pictures, each two metres wide): its waves of 5 to 45 cm, and at a quarter of their strength what is finer"""
    out = []
    for take in "abc":
        a = closed(grey(os.path.join(folder, "worn_%s_height.png" % take)))
        dots = len(a) / 2.0
        low = blur(a, 0.05 * dots / 2)
        waves, fine = low - blur(a, 0.45 * dots / 2), a - low
        a = waves / waves.std() + fine / fine.std() * 0.28
        out.append(np.asarray(Image.fromarray(a).resize((len(a) // 2,) * 2, Image.LANCZOS)))
    return out


def uneven(pics, fine, broad, seed=3):
    """what the slab's heights (worn) hold between two sizes (points of the floor), its pits filled: spread 1. Laid in round patches of the three pictures,
    each turned another way, so that no patch of it comes back within the floor"""
    bands = []
    for a in pics:
        a = blur(a, fine) - blur(a, broad)
        bands.append(np.clip(a / (1.48 * np.median(np.abs(a - np.median(a)))), -1.8, 2.4))
    rng, n, r = np.random.default_rng(seed), 6, 300
    out, W = np.zeros((SIZE, SIZE), np.float32), np.zeros((SIZE, SIZE), np.float32)
    w = ramp(r, r * 0.35, np.hypot(*np.mgrid[-r:r, -r:r])).astype(np.float32)
    for i in range(n * n):
        a = np.rot90(bands[i % 3], int(rng.integers(4)))
        a = np.roll(a[:, ::-1] if rng.random() < 0.5 else a, rng.integers(0, len(a), 2), (0, 1))
        a = np.tile(a, (2, 2))[: 2 * r, : 2 * r]
        y, x = ((np.array([i // n, i % n]) + 0.5 + rng.uniform(-0.2, 0.2, 2)) * SIZE / n - r).astype(int)
        g = np.ix_((y + np.arange(2 * r)) % SIZE, (x + np.arange(2 * r)) % SIZE)
        out[g] += a * w
        W[g] += w * w  # as strong where two patches meet as in the middle of one
    return out / np.sqrt(np.maximum(W, 1e-6))


def relief(f, folder, k):
    """metres: a stone's edge, then its top of a few hewn planes, which feet have worn nearly level; between the stones the mortar, a little sandy"""
    t, on = blur(f.high, k["even"]), blur(f.shown, 2.0)
    up = np.maximum(t, 0)
    z = np.where(t > 0, 1 - np.exp(-up / 0.055), t / 0.15 * k["groove"]) * k["rise"]
    z = z + np.maximum(t - 0.05, 0) * k["facet"] * on
    slab = worn(folder)
    return z + uneven(slab, 2.2, 11.0) * k["hand"] * (0.35 + 0.65 * on) + uneven(slab, 0.7, 2.6) * k["grain"] * (1 - 0.55 * on)


def pictures(f, folder, look=LOOK):
    """the floor in one of the LOOKS -> colour, normal picture (green up the picture) and mask, bytes"""
    k = LOOKS[look]
    z, on = relief(f, folder, k), f.shown
    gy, gx = np.gradient(np.pad(z, 2, "wrap"))
    normal = np.stack([-gx[2:-2, 2:-2] * DOTS, gy[2:-2, 2:-2] * DOTS, np.ones_like(z)], -1)
    normal /= np.linalg.norm(normal, axis=-1, keepdims=True)
    hollow = sum(w * np.clip((blur(z, r * DOTS) - z) / k["rise"], 0, 1) for r, w in ((0.012, 0.5), (0.035, 0.7), (0.09, 0.5)))
    sky = np.clip(1 - k["sky"] * 0.55 * hollow, 0.25, 1)
    c = linear(C.toward(srgb8(f.colour.clip(0, 1)), C.FLOOR, keep=k["keep"], contrast=k["contrast"]))
    edge = ramp(1, 5, f.near) * ramp(16, 7, f.near)
    c = c * (np.exp(f.stain * k["stain"]) * (1 - k["dark"] * np.clip(hollow * 1.6, 0, 1)) * (1 + k["rim"] * edge))[..., None]
    # every stone a little lighter or darker and greyer than the next, the mortar a little greyer than its sheet
    rng, n = np.random.default_rng(11), int(f.which.max()) + 1
    tone, dull = np.exp(rng.normal(0, k["tone"], n)), rng.random(n) ** 1.5 * k["grey"]
    tone[0], dull[0] = 1, 0
    tone, dull = blur(tone[f.which], 0.8), np.maximum(blur(dull[f.which], 0.8), 0.12 * (1 - on))[..., None]
    c = (c * (1 - dull) + (c @ C.LUM)[..., None] * COOL / (COOL @ C.LUM) * dull) * tone[..., None]
    c = c * C.of(C.FLOOR) * np.array([0.996, 1.0, 1.02]) / c.reshape(-1, 3).mean(0)  # as light and as white on the whole as the castle's other floors
    smooth = k["gloss"][0] + (k["gloss"][1] - k["gloss"][0]) * on * (0.55 + 0.45 * ramp(0, 0.25, f.high))
    byte = lambda a: (a * 255 + 0.5).clip(0, 255).astype(np.uint8)  # noqa: E731
    lean = np.degrees(np.arccos(normal[::4, ::4, 2]))
    print("  %s: slopes of %.0f, %.0f and %.0f degrees at 50, 90 and 99%%" % (look, *np.percentile(lean, [50, 90, 99])))
    mask = np.stack([np.zeros_like(z), sky, np.zeros_like(z), smooth], -1).reshape(SIZE // 2, 2, SIZE // 2, 2, 4).mean((1, 3))
    return srgb8(c.clip(0, 1)), byte(normal * 0.5 + 0.5), byte(mask)


if __name__ == "__main__":
    to = sys.argv[1]
    with open(os.path.join(to, "rammed.pkl"), "wb") as out:
        pickle.dump(pictures(laid(to), to, sys.argv[2] if len(sys.argv) > 2 else LOOK), out)
