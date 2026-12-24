"""The two models' colours brought to the art's: one brown wood for the body and the wings with the grain a little stronger, the cream less yellow, the gold less lemon."""
import numpy as np
lin = lambda c: np.where(c <= .04045, c / 12.92, ((np.maximum(c, 0) + .055) / 1.055) ** 2.4)
srgb = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - .055)
WOOD = np.array([160., 65., 18.]); MEAN = {"wing": np.array([171., 53., 13.]), "body": np.array([154., 43., 7.])}; GRAIN = 1.7
CREAM, CREAM_NOW = np.array([243., 192., 152.]), np.array([246., 199., 139.])
GOLD, GOLD_NOW = np.array([234., 143., 36.]), np.array([242., 160., 8.])
def wood(c, what):
    """c: sRGB 0..255 of brown wood -> the same grain in the common brown."""
    m, t = lin(MEAN[what] / 255), lin(WOOD / 255); l = lin(np.asarray(c, float) / 255); r = np.clip(l / m, .05, 20); y = (r * [.3, .5, .2]).sum(-1, keepdims=True)
    return srgb(np.clip(t * y ** GRAIN * np.clip(r / y, .8, 1.25) ** .6, 0, 1)) * 255
def gain(c, now, to, add=0.0): return srgb(np.clip(lin(np.asarray(c, float) / 255) * lin(to / 255) / lin(now / 255) + add, 0, 1)) * 255
def kinds(c):
    """How far a colour is brown wood, gold and cream (0..1 each)."""
    c = np.asarray(c, float); mx, mn = c.max(-1), c.min(-1); sat = (mx - mn) / np.maximum(mx, 1); hue = (c[..., 1] - c[..., 2]) / np.maximum(mx - mn, 1); s = lambda a, b, x: np.clip((x - a) / (b - a), 0, 1)
    red = 1 - s(.38, .52, hue); return s(.45, .62, sat) * red * s(45, 80, mx), s(.55, .72, sat) * (1 - red) * s(120, 170, mx), (1 - s(.50, .66, sat)) * s(130, 170, mx)
def brown(c): return kinds(c)[0]
def body(c):
    b, g, r = (k[..., None] for k in kinds(c)); c = np.asarray(c, float); rest = np.clip(1 - b - g - r, 0, 1); t = b + g + r + rest
    return (c * rest + wood(c, "body") * b + gain(c, GOLD_NOW, GOLD, .010 * np.array([0, 0, 1.])) * g + gain(c, CREAM_NOW, CREAM) * r) / t
