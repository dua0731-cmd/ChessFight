# The small plates the lobby's pages are made of (NetworkHud.uss), drawn here so that they can be drawn again:
#   Cream.png  the picked card: warm cream, lighter at the top (JY's), with a hair of light along its upper edge
#   Glow.png   a soft round light, white: behind the goods on their cards, tinted by kind in the style sheet
import sys, os, zlib, struct
import numpy as np

def png(path, a):
    a = np.clip(np.round(a), 0, 255).astype(np.uint8)
    h, w, _ = a.shape
    raw = b"".join(b"\x00" + a[y].tobytes() for y in range(h))
    def chunk(t, d): return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xffffffff)
    open(path, "wb").write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))

out = sys.argv[1]
h = 128
t = np.linspace(0, 1, h)[:, None]
top, mid, low = np.array([255, 246, 222.]), np.array([252, 233, 192.]), np.array([240, 209, 146.])
c = np.where(t < .45, top + (mid - top) * (t / .45), mid + (low - mid) * ((t - .45) / .55))
a = np.concatenate([np.repeat(c[:, None, :], 8, 1), np.full((h, 8, 1), 255.)], 2)
a[0:2, :, :3] = 255
png(os.path.join(out, "Cream.png"), a)

n = 128
y, x = np.mgrid[0:n, 0:n]
r = np.hypot((x + .5) / n - .5, (y + .5) / n - .52) * 2
g = np.clip(1 - r, 0, 1) ** 1.6
a = np.dstack([np.full((n, n), 255.)] * 3 + [g * 255])
png(os.path.join(out, "Glow.png"), a)
