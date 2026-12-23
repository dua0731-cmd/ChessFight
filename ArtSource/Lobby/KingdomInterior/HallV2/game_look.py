"""The lobby's screen look in numpy, to judge light in Blender with the game's own colours (R1136).

URP's HDR grading as the lobby has it: Settings/GameLook.asset (ACES, exposure +0.6) under GameLook.cs "soft"
(contrast 4, saturation 5, vignette .08), bloom threshold 1.2, intensity .3, scatter .6.
Ported from URP LutBuilderHdr.shader and Core RP Color.hlsl / ACES.hlsl (the fitted ACES curve, not the full one).
"""
import numpy as np

SRGB_AP0 = np.array([[0.4397010, 0.3829780, 0.1773350], [0.0897923, 0.8134230, 0.0967616], [0.0175440, 0.1115440, 0.8707040]], np.float32)
AP0_AP1 = np.array([[1.4514393161, -0.2365107469, -0.2149285693], [-0.0765537734, 1.1762296998, -0.0996759264], [0.0083161484, -0.0060324498, 0.9977163014]], np.float32)
AP1_AP0 = np.array([[0.6954522414, 0.1406786965, 0.1638690622], [0.0447945634, 0.8596711185, 0.0955343182], [-0.0055258826, 0.0040252103, 1.0015006723]], np.float32)
AP1_XYZ = np.array([[0.6624541811, 0.1340042065, 0.1561876870], [0.2722287168, 0.6740817658, 0.0536895174], [-0.0055746495, 0.0040607335, 1.0103391003]], np.float32)
D60_D65 = np.array([[0.98722400, -0.00611327, 0.0159533], [-0.00759836, 1.00186000, 0.0053302], [0.00307257, -0.00509595, 1.0816800]], np.float32)
XYZ_709 = np.array([[3.2409699419, -1.5373831776, -0.4986107603], [-0.9692436363, 1.8759675015, 0.0415550574], [0.0556300797, -0.2039769589, 1.0569715142]], np.float32)
AP1_Y = np.array([0.272229, 0.674082, 0.0536895], np.float32)
MIDGRAY = 0.4135884


def _to_cc(x):
    return np.where(x < 0.00003051757, (np.log2(0.00001525878 + np.maximum(x, 0) * .5) + 9.72) / 17.52, (np.log2(np.maximum(x, 1e-10)) + 9.72) / 17.52)


def _from_cc(x):
    return np.where(x < -0.3013698630, (np.exp2(x * 17.52 - 9.72) - 0.00001525878) * 2, np.exp2(np.minimum(x, 1.468) * 17.52 - 9.72))


def aces(a):
    """Core RP's fitted AcesTonemap, ACES AP0 in, linear Rec.709 out."""
    mx, mn = np.maximum(a.max(-1), 1e-10), np.maximum(a.min(-1), 1e-10)
    sat = (mx - mn) / np.maximum(mx, 1e-2)
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    chroma = np.sqrt(np.maximum(b * (b - g) + g * (g - r) + r * (r - b), 0))
    yc = (b + g + r + 1.75 * chroma) / 3
    x = (sat - .4) / .2
    t = np.maximum(1 - np.abs(x / 2), 0)
    s = (1 + np.sign(x) * (1 - t * t)) / 2
    gain, mid = .05 * s, .08
    glow = np.where(yc <= 2 / 3 * mid, gain, np.where(yc >= 2 * mid, 0, gain * (mid / np.maximum(yc, 1e-6) - .5)))
    a = a * (1 + glow)[..., None]
    hue = np.degrees(np.arctan2(np.sqrt(3) * (g - b), 2 * r - g - b))
    hue = np.where(hue < 0, hue + 360, hue)
    centred = np.where(hue > 180, hue - 360, hue)
    w = np.clip(1 - np.abs(2 * centred / 135), 0, 1)
    w = (w * w * (3 - 2 * w)) ** 2
    a = a.copy()
    a[..., 0] += w * sat * (.03 - a[..., 0]) * (1 - .82)
    c = np.maximum(a @ AP0_AP1.T, 0)
    y = (c @ AP1_Y)[..., None]
    c = y + (c - y) * .96
    p = (c * (c + .0245786) - .000090537) / (c * (.983729 * c + .4329510) + .238081)
    p = np.maximum(p, 0)
    xyz = p @ AP1_XYZ.T                                            # dark to dim surround
    Y = np.clip(xyz[..., 1], 1e-6, None)
    p = p * (Y ** .9811 / Y)[..., None]
    y = (p @ AP1_Y)[..., None]
    p = y + (p - y) * .93
    return (p @ AP1_XYZ.T) @ D60_D65.T @ XYZ_709.T


def _half(a):
    h, w = a.shape[0] // 2 * 2, a.shape[1] // 2 * 2
    a = a[:h, :w]
    return (a[0::2, 0::2] + a[1::2, 0::2] + a[0::2, 1::2] + a[1::2, 1::2]) / 4


def _soft(a):
    k = np.array([1, 4, 6, 4, 1], np.float32) / 16
    for ax in (0, 1):
        p = np.pad(a, [(2, 2) if i == ax else (0, 0) for i in range(3)], mode="edge")
        a = sum(k[i] * np.take(p, range(i, i + a.shape[ax]), axis=ax) for i in range(5))
    return a


def _up(a, h, w):
    y = np.clip((np.arange(h) + .5) * a.shape[0] / h - .5, 0, a.shape[0] - 1)
    x = np.clip((np.arange(w) + .5) * a.shape[1] / w - .5, 0, a.shape[1] - 1)
    y0, x0 = np.floor(y).astype(int), np.floor(x).astype(int)
    y1, x1 = np.minimum(y0 + 1, a.shape[0] - 1), np.minimum(x0 + 1, a.shape[1] - 1)
    fy, fx = (y - y0)[:, None, None].astype(np.float32), (x - x0)[None, :, None].astype(np.float32)
    top = a[y0][:, x0] * (1 - fx) + a[y0][:, x1] * fx
    low = a[y1][:, x0] * (1 - fx) + a[y1][:, x1] * fx
    return top * (1 - fy) + low * fy


def bloom(c, threshold=1.2, intensity=.3, scatter=.6):
    """URP's bloom: soft knee, a chain of halves, each blurred and laid over the finer one."""
    t = threshold ** 2.2 if False else threshold                   # URP's threshold is in gamma space, 1.2 -> linear
    t = float(np.where(t > .04045, ((t + .055) / 1.055) ** 2.4, t))
    knee = t * .5
    b = c.max(-1)
    soft = np.clip(b - t + knee, 0, 2 * knee)
    soft = soft * soft / (4 * knee + 1e-4)
    m = np.maximum(b - t, soft) / np.maximum(b, 1e-4)
    a = _soft(_half(np.minimum(c, 65472) * m[..., None]))
    chain = [a]
    while min(chain[-1].shape[:2]) > 8 and len(chain) < 7:
        chain.append(_soft(_half(chain[-1])))
    u = chain[-1]
    for fine in chain[-2::-1]:
        u = fine * (1 - (.05 + .9 * scatter)) + _up(u, *fine.shape[:2]) * (.05 + .9 * scatter)
    return c + _up(u, *c.shape[:2]) * intensity


def screen(c, exposure=.6, contrast=4, saturation=5, vignette=.08, glow=True):
    """Linear scene colour (H, W, 3) -> what the lobby shows, sRGB 0..1."""
    c = np.maximum(np.asarray(c, np.float32), 0)
    if glow:
        c = bloom(c)
    if vignette > 0:                                               # URP's: darkens towards the corners
        h, w = c.shape[:2]
        dy = np.abs((np.arange(h) + .5) / h - .5)[:, None] * vignette * 3
        dx = np.abs((np.arange(w) + .5) / w - .5)[None, :] * vignette * 3
        v = np.clip(1 - dx * dx - dy * dy, 0, 1) ** (.35 * 5)
        c = c * v[..., None]
    c = c * 2 ** exposure
    a = c @ SRGB_AP0.T
    cc = (_to_cc(a) - MIDGRAY) * (1 + contrast / 100) + MIDGRAY
    c = np.maximum(_from_cc(cc) @ AP0_AP1.T, 0)
    y = (c @ AP1_Y)[..., None]
    c = np.maximum(y + (c - y) * (1 + saturation / 100), 0)
    c = np.clip(aces(c @ AP1_AP0.T), 0, 1)
    return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)


if __name__ == "__main__":
    for v in (.02, .05, .1, .18, .3, .5, .8, 1.2, 2, 4):
        g = np.full((16, 16, 3), v, np.float32)
        s = np.array([[[.445, .332, .25]]], np.float32) * v * np.ones((16, 16, 1), np.float32)
        print("%.2f  grey %s  stone %s" % (v, (screen(g, glow=False, vignette=0)[8, 8] * 255).astype(int), (screen(s, glow=False, vignette=0)[8, 8] * 255).astype(int)))
