"""How much of each light, and its colour (R1136): shared by the pictures (hall_look.py) and the baked maps.

    python hall_mix.py IN.npz OUT.png [group=scale ...]   one picture with the game's own colours
    python hall_mix.py IN.npz OUT_DIR --layers            each group alone, brightened to be looked at
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from game_look import screen                                        # noqa: E402

# group: (colour, how much)
MIX = {
    "vault": (0xFFEBD8, .75),       # the evening sky through the vault, all but white: a cool one greyed the stone
    "window": (0xFFD8A4, 6.0),      # its glow in the side windows
    "patch": (0xFFAE62, 3.4),       # the low sun through them (WindowSunColor's warmth)
    "rose": (0xFFC98A, 3.0),        # HallSunColor
    "lamps": (0xFFB05A, 1.1),       # FFB45E lanterns
    "alcove": (0xFFC98A, 1.6),
    "front": (0xFFE4C8, 2.8),
    "self": (0xFFFFFF, 1.2),
}


def lin(h):
    c = np.array([(h >> s) & 255 for s in (16, 8, 0)], np.float32) / 255
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


def weight(group, scale=1.0):
    c, k = MIX[group]
    c = lin(c)
    return c / (c @ np.array([.2126, .7152, .0722])) * k * scale     # the colour keeps the brightness


WARM, DEEP, PIVOT = .5, 1.3, .5


def settle(light, warm=WARM, deep=DEEP):
    """The light as the picture takes it: its colour calmed (all lamps are warm, and so is the stone: together they turned
    it orange) and a little more between light and shade."""
    lum = (light @ np.array([.2126, .7152, .0722], np.float32))[..., None]
    return (lum + (light - lum) * warm) * (np.maximum(lum, 1e-4) / PIVOT) ** (deep - 1)


def mix(layers, scales=None):
    scales = scales or {}
    return sum(layers[g].astype(np.float32) * weight(g, scales.get(g, 1.0)).astype(np.float32) for g in layers if g in MIX and scales.get(g, 1.0) > 0)


def write(path, a):
    import OpenImageIO as oiio
    o = oiio.ImageOutput.create(path)
    o.open(path, oiio.ImageSpec(a.shape[1], a.shape[0], 3, "uint8"))
    o.write_image((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8))
    o.close()


if __name__ == "__main__":
    layers = dict(np.load(sys.argv[1]))
    if "--layers" in sys.argv:
        os.makedirs(sys.argv[2], exist_ok=True)
        for g in layers:
            write(os.path.join(sys.argv[2], g + ".png"), screen(layers[g].astype(np.float32) * weight(g) * 1.6, vignette=0))
    else:
        scales = dict((k, float(v)) for k, v in (s.split("=") for s in sys.argv[3:] if "=" in s))
        write(sys.argv[2], screen(mix(layers, scales)))
