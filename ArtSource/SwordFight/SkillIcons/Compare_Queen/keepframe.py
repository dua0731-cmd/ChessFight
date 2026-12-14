# Puts the original steel frame back on a flattened icon: pixels outside the card's inner rounded rectangle.
import os, sys
import numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', '..', 'Tools', 'SkillIcons'))
import pngio
def load(p):
    w, h, r = pngio.read(p)
    return np.frombuffer(b''.join(bytes(x) for x in r), np.uint8).reshape(h, w, 4).copy()
a, b = load(sys.argv[1]), load(sys.argv[2])
h, w = a.shape[:2]
m, rr = int(sys.argv[4]) if len(sys.argv) > 4 else 46, 70
y, x = np.mgrid[0:h, 0:w]
cx, cy = np.clip(x, m + rr, w - 1 - m - rr), np.clip(y, m + rr, h - 1 - m - rr)
inside = (x >= m) & (x < w - m) & (y >= m) & (y < h - m) & ((x - cx) ** 2 + (y - cy) ** 2 <= rr * rr)
b[~inside] = a[~inside]
pngio.write(sys.argv[3], w, h, [bytearray(b[i].tobytes()) for i in range(h)])
