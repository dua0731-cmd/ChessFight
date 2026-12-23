"""The eagle's one texture set (R1151): every piece's skin painted from numbers into its place on one square sheet.

Carved and varnished wood, as the concept: a fine grain along each feather, one thin cut for its quill, its root in the shade of
the row above, its rim rubbed lighter. Colour, height and metal are painted piece by piece at their own size; the normal map
comes out of the height.
"""
import numpy as np
from PIL import Image

SIZE = 2048
PAD = 6


def noise(h, w, fy, fx, seed, wrap=False):
    """Smooth noise 0..1, fy by fx cells over the piece."""
    r = np.random.default_rng(seed)
    gy, gx = max(2, int(round(fy)) + 1), max(2, int(round(fx)) + 1)
    g = r.random((gy, gx)).astype(np.float32)
    if wrap:
        g[:, -1] = g[:, 0]
    return np.asarray(Image.fromarray(g, "F").resize((w, h), Image.BICUBIC), dtype=np.float32).clip(0, 1)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    return a + (b - a) * t[..., None]


def rgb(*c):
    return np.array(c, dtype=np.float32) / 255.0


BROWN = dict(dark=rgb(124, 53, 24), base=rgb(143, 64, 30), light=rgb(160, 77, 39), rim=rgb(190, 104, 60), line=rgb(92, 36, 15))
CHEST = dict(dark=rgb(140, 63, 29), base=rgb(161, 77, 37), light=rgb(179, 92, 47), rim=rgb(208, 124, 74), line=rgb(108, 45, 19))
BACK = dict(dark=rgb(114, 48, 22), base=rgb(132, 58, 27), light=rgb(149, 71, 36), rim=rgb(176, 95, 54), line=rgb(84, 33, 14))
CREAM = dict(dark=rgb(230, 203, 163), base=rgb(241, 219, 184), light=rgb(248, 231, 203), rim=rgb(255, 244, 224), line=rgb(196, 152, 104))
GOLD = dict(dark=rgb(186, 108, 12), base=rgb(238, 164, 28), light=rgb(252, 196, 66), rim=rgb(255, 212, 98))


def grain(h, w, seed, along=2.2, across=22, wrap=False):
    """Wood: long streaks down the piece (v), finer ones over them, a few dark pores. 0..1 about .5, and the pores."""
    n = .55 * noise(h, w, along, across, seed, wrap) + .30 * noise(h, w, along * 2.6, across * 2.3, seed + 1, wrap) + .15 * noise(h, w, along * 7, across * 4, seed + 2, wrap)
    p = noise(h, w, along * 1.7, across * 1.5, seed + 3, wrap)
    pore = np.clip(1 - np.abs(p - .5) / .035, 0, 1) * smooth(.45, .75, noise(h, w, 5, 6, seed + 4, wrap))
    return n, pore


class Skin:
    """One piece's skin: colour (sRGB 0..1), height (metres), metal, smoothness."""
    def __init__(self, w, h):
        self.w, self.h = w, h
        v, u = np.mgrid[0:h, 0:w].astype(np.float32)
        self.u, self.v = (u + .5) / w, 1 - (v + .5) / h              # (v = 0 at the bottom row: a feather's root)
        self.c = np.zeros((h, w, 3), np.float32)
        self.z = np.zeros((h, w), np.float32)
        self.m = np.zeros((h, w), np.float32)
        self.s = np.full((h, w), .42, np.float32)

    def wood(self, pal, seed, along=2.2, across=22, wrap=False, deep=1.0):
        n, pore = grain(self.h, self.w, seed, along, across, wrap)
        fine = noise(self.h, self.w, along * 5, across * 5, seed + 6, wrap)
        t = np.clip(.5 + (n - .5) * 1.35 + (fine - .5) * .5, 0, 1)
        c = mix(np.broadcast_to(pal["dark"], self.c.shape), np.broadcast_to(pal["base"], self.c.shape), smooth(.05, .5, t))
        c = mix(c, np.broadcast_to(pal["light"], self.c.shape), smooth(.5, .95, t))
        self.c = c * (1 - .05 * pore[..., None])
        self.z += (n * .0005 + fine * .0004 - pore * .0003) * deep
        self.s = .50 + .06 * n - .05 * pore
        return self


def feather(w, h, pal, seed, root=.34, shade=.52, quill=.8, barbs=0, tip=1.0):
    """A feather or a lock, as carved: one thin cut for its quill (quill: how far along it runs, 0 none), a few short cuts
    leaving it (barbs), its root in the shade of the row above, its rim rubbed lighter."""
    k = Skin(w, h)
    k.wood(pal, seed, along=2.0, across=15)
    x = k.u * 2 - 1
    t = np.abs(x)
    r = np.random.default_rng(seed + 50)
    if quill:
        px = 1.0 / w                                                    # (the cut two or three points wide, whatever the size)
        bend = .05 * np.sin(k.v * 2.4 + r.random() * 6)
        run = smooth(.10, .20, k.v) * (1 - smooth(quill - .14, quill, k.v))
        cut = np.exp(-((x - bend) / (3.4 * px)) ** 2) * run
        for i in range(barbs):
            for side in (-1, 1):
                v0 = .26 + (quill - .46) * (i + .5 + .3 * (r.random() - .5)) / barbs
                off = side * (x - bend)
                d = k.v - v0 - np.maximum(off, 0) * .30 * w / h
                on = smooth(0, .06, off) * (1 - smooth(.42, .66, off))
                cut = np.maximum(cut, .55 * np.exp(-(d / (2.4 / h)) ** 2) * on)
        k.c = mix(k.c, np.broadcast_to(pal["line"], k.c.shape), cut * .62)
        k.z -= cut * .0030
        lip_ = np.exp(-((t - 9 * px) / (4.5 * px)) ** 2) * run
        k.c = mix(k.c, np.broadcast_to(pal["rim"], k.c.shape), lip_ * .14)
    # carved, not flat: each half a shallow swell either side of the cut
    k.z += .0022 * np.sin(np.clip(t, 0, 1) * np.pi) * smooth(.05, .3, k.v)
    rim = smooth(.84, .97, t) * smooth(.12, .4, k.v) + smooth(.93, .985, k.v) * tip
    wear = .6 + .4 * noise(h, w, 9, 4, seed + 9)
    k.c = mix(k.c, np.broadcast_to(pal["rim"], k.c.shape), np.clip(rim, 0, 1) * .55 * wear)
    ao = 1 - shade * (1 - smooth(0.0, root, k.v))
    k.c = k.c * np.stack([ao ** .72, ao, ao ** 1.18], -1)
    return k


def gold(w, h, seed, metal=.92, wrap=False, pal=GOLD):
    k = Skin(w, h)
    n = .6 * noise(h, w, 5, 5, seed, wrap) + .4 * noise(h, w, 16, 16, seed + 1, wrap)
    c = mix(np.broadcast_to(pal["base"], k.c.shape), np.broadcast_to(pal["light"], k.c.shape), smooth(.5, .8, n) * .5)
    k.c = mix(c, np.broadcast_to(pal["dark"], k.c.shape), smooth(.5, .2, n) * .35)
    k.z = n * .0012
    k.m[:] = metal
    k.s = .66 + .08 * n
    return k


def eye(w, h):
    k = Skin(w, h)
    x, y = k.u * 2 - 1, k.v * 2 - 1
    r, a = np.hypot(x, y), np.arctan2(y, x)
    ray = noise(1, w, 1, 60, 5)[0]
    streak = ray[np.clip(((a / (2 * np.pi) + .5) * (w - 1)).astype(int), 0, w - 1)]
    iris = mix(np.broadcast_to(rgb(255, 188, 38), k.c.shape), np.broadcast_to(rgb(214, 104, 8), k.c.shape), np.clip(smooth(.80, .50, r) * .55 + y * .28 + (streak - .5) * .35, 0, 1))
    k.c[:] = rgb(58, 24, 10)
    k.c = mix(k.c, iris, 1 - smooth(.790, .815, r))
    k.c = mix(k.c, np.broadcast_to(rgb(40, 14, 4), k.c.shape), smooth(.735, .775, r) * (1 - smooth(.83, .87, r)))
    k.c = mix(k.c, np.broadcast_to(rgb(16, 9, 8), k.c.shape), 1 - smooth(.505, .530, r))
    hi = 1 - smooth(.130, .155, np.hypot(x + .20, y - .24))
    lo = 1 - smooth(.045, .070, np.hypot(x - .22, y + .24))
    k.c = mix(k.c, np.broadcast_to(rgb(255, 252, 244), k.c.shape), np.clip(hi + lo * .75, 0, 1))
    k.s[:] = .90
    return k


def beak(w, h, seed, jaw=False):
    k = gold(w, h, seed, metal=0.0, wrap=True, pal=dict(dark=rgb(206, 118, 8), base=rgb(247, 172, 26), light=rgb(255, 202, 66), rim=rgb(255, 214, 96)))
    k.s = np.full_like(k.s, .68)
    n, pore = grain(h, w, seed + 7, along=2.5, across=26, wrap=True)
    k.c *= (1 - .10 * (n - .5)[..., None] * 2)
    k.c = mix(k.c, np.broadcast_to(rgb(196, 106, 6), k.c.shape), smooth(.70, 1.0, k.v) * .55)       # the hook darker
    if not jaw:
        # u runs from the top round the left side: .5 is underneath. Its lower edge a groove, its roof dark red.
        und = np.abs(k.u - .5)
        k.c = mix(k.c, np.broadcast_to(rgb(118, 26, 20), k.c.shape), (1 - smooth(.150, .185, und)) * (1 - smooth(.55, .75, k.v)))
        k.c *= (1 - .30 * np.exp(-((und - .215) / .016) ** 2) * (1 - smooth(.6, .85, k.v)))[..., None]
    else:
        top = np.minimum(k.u, 1 - k.u)
        k.c = mix(k.c, np.broadcast_to(rgb(118, 26, 20), k.c.shape), 1 - smooth(.115, .150, top))
    k.c *= (1 - .30 * (1 - smooth(0, .13, k.v)))[..., None]
    k.z += n * .0006
    return k


def medal(w, h):
    k = gold(w, h, 77)
    x, y = k.u * 2 - 1, k.v * 2 - 1
    r = np.hypot(x, y)
    # a pawn, raised, in a ring of beads: the eagle serves the pawns
    k.z += .010 * (1 - smooth(.74, .77, r)) * 0
    body = np.zeros_like(r)
    yy = -y                                                              # (the piece's v runs down the medallion)
    body = np.maximum(body, 1 - smooth(.150, .170, np.hypot(x, yy - .34)))
    neck = (np.abs(x) < (.075 + .16 * np.clip((.16 - yy) / .52, 0, 1) ** 1.6)) & (yy < .24) & (yy > -.36)
    collar = (np.abs(x) < .150) & (np.abs(yy - .165) < .035)
    base = (np.abs(x) < .30) & (yy <= -.34) & (yy > -.47)
    p = np.maximum(body, (neck | collar | base).astype(np.float32))
    p = np.asarray(Image.fromarray(p.astype(np.float32), "F").resize((w // 2, h // 2), Image.BILINEAR).resize((w, h), Image.BICUBIC)).clip(0, 1)
    k.z += .012 * p
    a = np.arctan2(y, x)
    bead = np.exp(-((r - .74) / .035) ** 2) * (.5 + .5 * np.cos(a * 28)) ** .6
    k.z += .006 * bead
    k.c = mix(k.c, np.broadcast_to(GOLD["dark"], k.c.shape), (1 - p) * (1 - smooth(.62, .70, r)) * .55)
    k.c = mix(k.c, np.broadcast_to(GOLD["rim"], k.c.shape), np.clip(p * .5 + bead * .4, 0, 1))
    return k


def head_core(w, h, place):
    """The head's bare parts: face, brow, throat. place(u, v) gives each point's place on the bird, for the shade round
    the eyes, the beak and under the locks."""
    k = Skin(w, h)
    k.wood(CREAM, 301, along=5, across=34, wrap=True, deep=.6)
    k.c = mix(k.c, np.broadcast_to(CREAM["base"], k.c.shape), np.full((h, w), .45, np.float32))
    p = place(k.u, k.v)
    q = np.stack([np.abs(p[..., 0]), p[..., 1], p[..., 2]], -1)
    d = np.linalg.norm(q - np.array([.200, -1.03, .632]), axis=-1)
    k.c = mix(k.c, np.broadcast_to(rgb(150, 96, 52), k.c.shape), (1 - smooth(.095, .165, d)) * .60)
    b = np.linalg.norm((q - np.array([.0, -1.06, .565])) / np.array([.185, .16, .150]), axis=-1)
    k.c = mix(k.c, np.broadcast_to(rgb(176, 122, 72), k.c.shape), (1 - smooth(.95, 1.35, b)) * .50)
    ao = 1 - .32 * (1 - smooth(.24, .44, p[..., 2]))
    k.c *= np.stack([ao ** .72, ao, ao ** 1.18], -1)
    return k


def plain(w, h, pal, seed, shade=0.0, wrap=True, along=4, across=26):
    k = Skin(w, h)
    k.wood(pal, seed, along=along, across=across, wrap=wrap)
    if shade:
        k.c *= np.array([(1 - shade) ** .72, 1 - shade, (1 - shade) ** 1.18], np.float32)
    return k


def lip(w, h):
    k = beak(w, h, 41)
    k.c = np.broadcast_to(rgb(242, 166, 24), k.c.shape).copy()
    k.c *= (1 - .18 * noise(h, w, 6, 4, 3))[..., None]
    return k


def flat(w, h, c, s=.4, m=0.0):
    k = Skin(w, h)
    k.c[:] = c
    k.s[:] = s
    k.m[:] = m
    return k


def arm(w, h, seed):
    k = Skin(w, h)
    k.wood(BROWN, seed, along=2.4, across=20, wrap=True)
    return k


def islands(place):
    """{name: Skin}: every piece's skin, at the size it needs on the sheet (about 500 points a metre)."""
    o = {}
    for i in range(3):
        o[f"prim{i}"] = feather(136, 560, BROWN, 10 + i * 7, root=.30, quill=.88, barbs=4)
        o[f"sec{i}"] = feather(128, 420, BROWN, 40 + i * 7, root=.42, quill=.84, barbs=3)
        o[f"back{i}"] = feather(184, 220, BACK, 100 + i * 7, root=.40, quill=.70)
        o[f"tail{i}"] = feather(144, 460, CREAM, 130 + i * 7, root=.38, quill=.86, barbs=3, shade=.40)
        o[f"arm{i}"] = arm(200, 220, 160 + i * 7) if i < 3 else None
    for i in range(4):
        o[f"cov{i}"] = feather(132, 256, BROWN, 70 + i * 7, root=.36, quill=.76)
        o[f"chest{i}"] = feather(196, 224, CHEST, 190 + i * 7, root=.42, quill=0 if i % 2 else .62)
    for i in range(5):
        o[f"lock{i}"] = feather(172, 256, CREAM, 220 + i * 7, root=.36, quill=0 if i % 2 else .66, shade=.34)
    o["brow"] = feather(128, 256, CREAM, 270, root=.10, quill=0, shade=.12)
    o["head"] = head_core(640, 420, place)
    o["body"] = plain(256, 256, CHEST, 310, shade=.45)
    o["thigh"] = plain(160, 160, CHEST, 317, shade=.35)
    o["lid"] = plain(128, 96, dict(dark=rgb(168, 116, 68), base=rgb(214, 170, 116), light=rgb(230, 192, 140), rim=rgb(238, 205, 160)), 324, wrap=False)
    o["eye"] = eye(224, 224)
    o["beak"] = beak(300, 300, 331)
    o["jaw"] = beak(200, 160, 338, jaw=True)
    o["lip"] = lip(64, 64)
    o["mouth"] = flat(48, 48, rgb(196, 66, 58), .55)
    o["dark"] = flat(24, 24, rgb(96, 46, 4), .3)
    g = gold(256, 256, 345)
    # the claws' ends darker, a little shade where the joints meet (v .45-.75: one toe joint along)
    g.c *= (1 - .28 * smooth(.86, 1.0, g.v))[..., None]
    jt = np.clip((g.v - .45) / .30, 0, 1)
    edge = np.where((g.v > .44) & (g.v < .76), np.maximum(np.exp(-(jt / .10) ** 2), np.exp(-((1 - jt) / .10) ** 2)), 0)
    g.c *= (1 - .32 * edge)[..., None]
    o["gold"] = g
    o["collar"] = gold(48, 560, 352, wrap=False)
    o["medal"] = medal(224, 224)
    return {k: v for k, v in o.items() if v is not None}


def pack(skins, size=SIZE):
    """Each skin's corner on the sheet: rows of equal height, tallest first. Also how much they are all scaled to fill it."""
    names = sorted(skins, key=lambda n: (-skins[n].h, -skins[n].w, n))

    def place(scale):
        x = y = row = 0
        at = {}
        for n in names:
            w, h = int(round(skins[n].w * scale)), int(round(skins[n].h * scale))
            if x + w + 2 * PAD > size:
                x, y, row = 0, y + row, 0
            if y + h + 2 * PAD > size:
                return None
            at[n] = (x + PAD, y + PAD, w, h)
            x += w + 2 * PAD
            row = max(row, h + 2 * PAD)
        return at
    lo, hi = .5, 3.0
    for _ in range(18):
        m = (lo + hi) / 2
        lo, hi = (m, hi) if place(m) else (lo, m)
    return place(lo), lo


def sheet(skins, size=SIZE):
    """The sheet's three pictures (colour, normal, metal + smoothness in alpha; uint8) and each skin's place in UV."""
    at, scale = pack(skins, size)
    col = np.zeros((size, size, 3), np.uint8)
    nor = np.zeros((size, size, 3), np.uint8)
    nor[:] = (128, 128, 255)
    met = np.zeros((size, size, 4), np.uint8)
    col[:] = (133, 60, 26)
    uv = {}
    for n, (x, y, w, h) in at.items():
        k = skins[n]

        def big(a):
            return np.asarray(Image.fromarray(a.astype(np.float32), "F").resize((w, h), Image.BICUBIC), np.float32)
        c = np.stack([big(k.c[..., i]) for i in range(3)], -1).clip(0, 1)
        z, m, s = big(k.z), big(k.m).clip(0, 1), big(k.s).clip(0, 1)
        gy, gx = np.gradient(z * 520 * scale * 1.15)                      # (points a metre: the height's true slope, a little over)
        nn = np.stack([-gx, gy, np.ones_like(z)], -1)
        nn /= np.linalg.norm(nn, axis=-1, keepdims=True)
        blocks = ((col, (c * 255 + .5).astype(np.uint8)), (nor, ((nn * .5 + .5) * 255 + .5).clip(0, 255).astype(np.uint8)),
                  (met, np.stack([m * 255, np.zeros_like(m), np.zeros_like(m), s * 255], -1).astype(np.uint8)))
        for img, b in blocks:
            img[y - PAD:y + h + PAD, x - PAD:x + w + PAD] = np.pad(b, ((PAD, PAD), (PAD, PAD), (0, 0)), "edge")   # (bled past the edge)
        uv[n] = (x / size, 1 - (y + h) / size, w / size, h / size)
    return col, nor, met, uv, scale
