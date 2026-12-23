"""The generated pieces' colours brought to the ones dy asked for (12-24: "살짝 더 흰색이나 회색에 가까웠으면 좋겠어. 지금은 너무 노란색이야"): the pictures' own light and dark
stay, only the hue and the strength of the colour change. No picture is painted here."""

import numpy as np
from ground import linear, srgb8

LUM = np.array([0.2126, 0.7152, 0.0722], np.float32)
STONE = "E0D1B7"  # what the stones' middle becomes: ivory leaning to grey
WOOD = "A8784C"  # the ladder's
KEEP = 0.22  # how much of a spot's own difference in hue stays


def of(code):
    return linear(np.array([int(code[i : i + 2], 16) for i in (0, 2, 4)], np.float32))


def toward(pic, code, keep=KEEP, contrast=1.0):
    """pic: (h, w, 3) sRGB bytes -> the same with its middle at `code`"""
    c = linear(pic)
    lum = c @ LUM
    used = lum > 0.004  # the empty ground of the picture
    mid = np.median(lum[used])
    hue = c / np.maximum(lum, 1e-5)[..., None]
    own = np.median(hue[used], 0)
    to = of(code)
    k = (np.maximum(lum, 1e-5) / mid) ** contrast
    out = to * k[..., None] * (1 + keep * (hue / own - 1)).clip(0.6, 1.6)
    return srgb8(out)
