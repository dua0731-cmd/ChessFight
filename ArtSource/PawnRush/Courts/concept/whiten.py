# The warm cast GPT lays over pale stone, taken back: only pale peach tones lose colour; wood, gold, roses, roofs and sky keep theirs.
#   python whiten.py <picture> <out> <share of the colour kept, .6 for the three places>        (needs numpy, Pillow)
import sys
import numpy as np
from PIL import Image, ImageFilter
src, out, keep = sys.argv[1], sys.argv[2], float(sys.argv[3])
im = Image.open(src).convert("RGB").resize((1672, 941), Image.LANCZOS)
c = np.asarray(im, float) / 255
lin = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
M = np.array([[.4124564, .3575761, .1804375], [.2126729, .7151522, .0721750], [.0193339, .1191920, .9503041]])
W = M.sum(1)
f = lambda t: np.where(t > .008856, np.cbrt(t), 7.787 * t + 16 / 116)
x = f(lin @ M.T / W)
L, a, b = 116 * x[..., 1] - 16, 500 * (x[..., 0] - x[..., 1]), 200 * (x[..., 1] - x[..., 2])
C, h = np.hypot(a, b), np.degrees(np.arctan2(b, a))
step = lambda v, lo, hi: np.clip((v - lo) / (hi - lo), 0, 1) ** 2 * (3 - 2 * np.clip((v - lo) / (hi - lo), 0, 1))
m = (1 - step(C, 20, 34)) * step(L, 30, 50) * step(h, 10, 25) * (1 - step(h, 85, 100))
m = np.asarray(Image.fromarray((m * 255).astype("uint8")).filter(ImageFilter.GaussianBlur(1.2)), float) / 255
k = 1 - (1 - keep) * m
a, b = a * k, b * k
fy = (L + 16) / 116
g = lambda t: np.where(t ** 3 > .008856, t ** 3, (t - 16 / 116) / 7.787)
xyz = np.stack([g(fy + a / 500), g(fy), g(fy - b / 200)], -1) * W
lin = np.clip(xyz @ np.linalg.inv(M).T, 0, 1)
o = np.where(lin <= .0031308, lin * 12.92, 1.055 * lin ** (1 / 2.4) - .055)
Image.fromarray((o * 255 + .5).astype("uint8")).save(out, quality=93)
