"""R1148: the two halves of Sword Fight's last screen before the match (LoadingScreenView.Clash.cs), as one picture each:
the lobby's blurred hall with the arena's own board under it, ours lit warm and theirs sunk in the dark, darker toward the
top and the foot where the words stand.

Laid out in the stage's pixels (1280 x 720) and reaching past it on every side (WIDE x TALL from LEFT, TOP), so a 21:9 or a
4:3 window is full too; what lies past the two source pictures is their own mirror image.

  python ArtSource/Loading/SwordPick/Clash/clash_halls.py
reads Resources/Loading/HallBackdrop.jpg and arena_floor.jpg beside this file, writes ClashHallUs.jpg and
ClashHallThem.jpg into Resources/Loading/SwordPick. Needs numpy and Pillow.
"""
import os
import numpy as np
from PIL import Image

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', '..'))
RES = os.path.join(ROOT, 'Assets', 'Resources', 'Loading')
LEFT, TOP, WIDE, TALL = -640, -120, 2560, 960      # LoadingScreenView.Clash.cs: ClashPicture
SCALE = 0.8                                        # picture pixels to a stage pixel (2048 x 768)
BACK = np.array([12, 7, 5], float)


def placed(picture, x, y, w, h, crop_top=False):
    """`picture` cropped to cover w x h, its corner at (x, y) of the stage, mirrored on past its edges over the canvas."""
    image = Image.open(picture).convert('RGB')
    scale = max(w / image.width, h / image.height)
    image = image.resize((round(image.width * scale * SCALE), round(image.height * scale * SCALE)), Image.LANCZOS)
    pw, ph = round(w * SCALE), round(h * SCALE)
    left, top = (image.width - pw) // 2, 0 if crop_top else (image.height - ph) // 2
    part = np.asarray(image.crop((left, top, left + pw, top + ph)), float)
    cols = np.arange(round(WIDE * SCALE)) - round((x - LEFT) * SCALE)
    rows = np.arange(round(TALL * SCALE)) - round((y - TOP) * SCALE)
    mirror = lambda at, n: np.where((at // n) % 2 == 0, at % n, n - 1 - at % n)
    return part[mirror(rows, ph)][:, mirror(cols, pw)], rows / SCALE


def sepia(c, k):
    m = np.array([[.393, .769, .189], [.349, .686, .168], [.272, .534, .131]])
    return c * (1 - k) + c @ m.T * k


def saturate(c, k):
    grey = (c @ np.array([.213, .715, .072]))[..., None]
    return grey + (c - grey) * k


def ramp(y, a, b):
    return np.clip((y - a) / (b - a), 0, 1)


def half(name, hall_light, hall_colour, board_sepia, board_colour, board_light, quality):
    hall, _ = placed(os.path.join(RES, 'HallBackdrop.jpg'), -40, -130, 1360, 765)
    board, down = placed(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'arena_floor.jpg'), -40, 430, 1360, 340, crop_top=True)
    hall = np.clip(saturate(hall, hall_colour) * hall_light, 0, 255)
    board = np.clip(saturate(sepia(board, board_sepia), board_colour) * board_light, 0, 255)
    y = np.arange(round(TALL * SCALE)) / SCALE + TOP
    on = ramp(down, 0, 110)[:, None, None]
    c = hall * (1 - on) + board * on
    dark = np.maximum(.6 * (1 - ramp(y, 0, 180)), .86 * ramp(y, 610, 720))[:, None, None]
    c = c * (1 - dark) + BACK * dark
    out = os.path.join(RES, 'SwordPick', name + '.jpg')
    Image.fromarray(np.clip(c, 0, 255).astype('uint8')).save(out, quality=quality, subsampling=0)
    print(out, os.path.getsize(out) // 1024, 'KB')


half('ClashHallUs', 1.6, 1.05, .6, 1.35, 1.0, 84)
half('ClashHallThem', .72, 1.1, .6, 1.2, .48, 84)
