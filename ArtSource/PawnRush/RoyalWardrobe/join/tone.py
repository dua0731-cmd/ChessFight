"""The pieces' colours brought to one set: every piece's wood, gold, velvet and ivory comes out of the generator a little different, and side by side on one wall that shows.
A picture's own light and dark stay; what moves is each stuff's middle. No picture is painted here."""

import numpy as np

# what each stuff's middle becomes (sRGB): the colours of the picked concept B, as its orders name them (../concept/pieces.py)
STUFF = dict(wood=(131, 51, 38), gold=(222, 163, 62), crimson=(134, 20, 42), ivory=(240, 217, 192), black=(38, 34, 36))
#              hue from, to (degrees, may run over 360), strength from, to, brightness from, to
WHERE = dict(
    wood=(2, 20, 0.5, 1.01, 0.15, 0.85),
    gold=(27, 52, 0.5, 1.01, 0.4, 1.01),
    crimson=(330, 362, 0.6, 1.01, 0.2, 0.9),
    ivory=(15, 60, 0.0, 0.4, 0.5, 1.01),
    black=(0, 360, 0.0, 1.01, 0.0, 0.22),
)
EDGE = (3.0, 0.05, 0.04)  # over how much of hue, strength and brightness a stuff fades out


def linear(c):
    c = np.asarray(c, np.float32) / 255
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def srgb8(c):
    c = np.clip(c, 0, 1)
    return (np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055) * 255 + 0.5).astype(np.uint8)


def hsv(pic):
    c = pic.astype(np.float32) / 255
    hi, lo = c.max(-1), c.min(-1)
    d = np.maximum(hi - lo, 1e-6)
    r, g, b = c[..., 0], c[..., 1], c[..., 2]
    h = np.where(hi == r, (g - b) / d % 6, np.where(hi == g, (b - r) / d + 2, (r - g) / d + 4)) * 60
    return h, (hi - lo) / np.maximum(hi, 1e-6), hi


def share(pic, stuff, seen=None):
    """how much of a stuff every texel is, 0 .. 1; seen: hsv(pic), when it is known"""
    h, s, v = seen or hsv(pic)
    a, b, s0, s1, v0, v1 = WHERE[stuff]
    mid, half = (a + b) / 2, (b - a) / 2
    off = np.abs((h - mid + 180) % 360 - 180) - half
    ramp = lambda x, e: np.clip(0.5 - x / e, 0, 1)  # noqa: E731
    w = ramp(off, EDGE[0]) if half < 180 else 1.0
    return w * ramp(np.maximum(s0 - s, s - s1), EDGE[1]) * ramp(np.maximum(v0 - v, v - v1), EDGE[2])


def middle(pic, used=None, skip=4):
    """{stuff: (share of the used texels, its middle)}, from every `skip`th texel"""
    pic = pic[::skip, ::skip]
    used = np.ones(pic.shape[:2], bool) if used is None else used[::skip, ::skip]
    seen, out = hsv(pic), {}
    for k in WHERE:
        m = (share(pic, k, seen) > 0.7) & used
        out[k] = (float(m.sum() / used.sum()), np.median(pic[m], 0) if m.sum() > 60 else None)
    return out


def tuned(pic, stuffs=("wood", "gold", "crimson", "ivory"), used=None, contrast=1.0, to=STUFF):
    """pic (h, w, 3) bytes -> the same with every stuff's middle where `to` has it"""
    mids = middle(pic, used)
    seen, c = hsv(pic), linear(pic)
    out, rest = np.zeros_like(c), np.ones(pic.shape[:2], np.float32)
    for k in stuffs:
        if mids[k][1] is None:
            continue
        w = np.minimum(share(pic, k, seen).astype(np.float32), rest)
        q = c / np.maximum(linear(mids[k][1]), 1e-5)
        out += w[..., None] * linear(np.array(to[k])) * (q if contrast == 1 else q**contrast)
        rest -= w
    return srgb8(out + rest[..., None] * c)


GLOSS = dict(gold=0.55, wood=0.38, crimson=0.08, ivory=0.10, black=0.14)  # how polished each stuff is (Unity's smoothness)


def gloss(pic, other=0.2):
    """how polished every texel is, as a byte: gold gleams, wood is waxed, cloth is dull; it goes into the picture's alpha"""
    seen, rest, g = hsv(pic), np.ones(pic.shape[:2], np.float32), np.zeros(pic.shape[:2], np.float32)
    for k, v in GLOSS.items():
        w = np.minimum(share(pic, k, seen).astype(np.float32), rest)
        g += w * v
        rest -= w
    return ((g + rest * other) * 255 + 0.5).astype(np.uint8)
