"""The game's own sky picture (TU_SkyClouds.exr), read without any library."""

import os
import struct
import zlib

import numpy as np
from paths import WORK, asset


def read(path):
    b = open(path, "rb").read()
    i = 8
    H = {}
    while b[i]:
        j = b.index(0, i)
        n = b[i:j].decode()
        k = b.index(0, j + 1)
        s = struct.unpack_from("<i", b, k + 1)[0]
        H[n] = b[k + 5 : k + 5 + s]
        i = k + 5 + s
    i += 1
    x0, y0, x1, y1 = struct.unpack("<4i", H["dataWindow"])
    W, h = x1 - x0 + 1, y1 - y0 + 1
    ch = []
    c = H["channels"]
    p = 0
    while c[p]:
        q = c.index(0, p)
        ch.append((c[p:q].decode(), struct.unpack_from("<i", c, q + 1)[0]))
        p = q + 17
    comp = H["compression"][0]
    rows = {0: 1, 2: 1, 3: 16}[comp]
    nb = (h + rows - 1) // rows
    off = struct.unpack_from(f"<{nb}Q", b, i)
    out = {n: np.zeros((h, W), np.float32) for n, _ in ch}
    for o in off:
        y, s = struct.unpack_from("<ii", b, o)
        d = b[o + 8 : o + 8 + s]
        r = min(rows, h - (y - y0))
        raw = sum((2 if t == 1 else 4) for _, t in ch) * W * r
        if s < raw:
            a = np.frombuffer(zlib.decompress(d), np.uint8).astype(np.int64)
            a = (np.cumsum(np.r_[a[:1], a[1:] - 128]) & 255).astype(np.uint8)
            m = (len(a) + 1) // 2
            z = np.empty(len(a), np.uint8)
            z[0::2] = a[:m]
            z[1::2] = a[m:]
            d = z.tobytes()
        p = 0
        for l in range(r):
            for n, t in ch:
                w = (2 if t == 1 else 4) * W
                out[n][y - y0 + l] = np.frombuffer(d, "<f2" if t == 1 else "<f4", W, p)
                p += w
    return np.dstack([out[k] for k in "RGB"])


def morning():
    """the round's own sky (Resources/Gfx/Sky/sky.exr, drawn with the game's sun), turned to this renderer's way round (skyrot -.25)"""
    f = os.path.join(WORK, "morning.npy")
    if not os.path.exists(f):
        np.save(f, read(asset("Assets/Resources/Gfx/Sky/sky.exr"))[::2, ::-2].astype(np.float32))
    return np.load(f)


def sky():
    """linear RGB, 768 x 1536, top row = straight up"""
    f = os.path.join(WORK, "sky.npy")
    if not os.path.exists(f):
        np.save(f, read(asset("Assets/Art/Tutorial/Textures/TU_SkyClouds.exr"))[::2, ::2].astype(np.float32))
    return np.load(f)
