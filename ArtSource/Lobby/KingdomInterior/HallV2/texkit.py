"""Tileable noise, height -> normal / cavity, colour helpers for the kingdom hall's textures (R1136).

numpy only, run with Blender's own Python (never the system's `python`):
    "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" -I hall_textures.py OUT_DIR
Every field is periodic (made in the frequency domain), so every texture tiles without a seam.
"""
import numpy as np
import OpenImageIO as oiio


def rng(seed):
    return np.random.default_rng(seed)


def _freq(h, w):
    fy = np.fft.fftfreq(h)[:, None] * h
    fx = np.fft.rfftfreq(w)[None, :] * w
    return fy, fx


def noise(h, w, beta=2.0, lo=1.0, hi=None, seed=0, stretch=1.0, angle=0.0):
    """Periodic noise with a 1/f^beta power spectrum between lo and hi cycles per image, mean 0, deviation 1.
    stretch > 1 draws the grain out along `angle` (degrees up from the image's x axis)."""
    r = rng(seed)
    fy, fx = _freq(h, w)
    ca, sa = np.cos(np.radians(angle)), np.sin(np.radians(angle))
    along, across = fx * ca - fy * sa, fx * sa + fy * ca          # row 0 is the top: y runs down
    f = np.sqrt((along * stretch) ** 2 + across ** 2)
    a = np.zeros_like(f)
    m = f >= lo * .5
    a[m] = f[m] ** (-beta / 2)
    a *= 1 - np.exp(-(f / lo) ** 4)
    if hi is not None:
        a *= np.exp(-(f / hi) ** 4)
    a = a.astype(np.float32)
    p = np.empty(a.shape, np.complex64)
    p.real, p.imag = r.standard_normal(a.shape, np.float32) * a, r.standard_normal(a.shape, np.float32) * a
    n = np.fft.irfft2(p, s=(h, w)).astype(np.float32)
    n -= n.mean()
    return n / (n.std() + 1e-9)


def blur(a, sigma):
    """Periodic Gaussian blur (sigma in pixels)."""
    h, w = a.shape[:2]
    fy, fx = _freq(h, w)
    k = np.exp(-2 * (np.pi * sigma) ** 2 * ((fy / h) ** 2 + (fx / w) ** 2))
    k = k.astype(np.float32)
    if a.ndim == 2:
        return np.fft.irfft2(np.fft.rfft2(a.astype(np.float32)) * k, s=(h, w)).astype(np.float32)
    return np.stack([blur(a[..., i], sigma) for i in range(a.shape[2])], -1)


def smooth(a, lo, hi):
    t = np.clip((a - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def warp(a, dx, dy):
    """Read a (periodic) at each pixel moved by (dx, dy) pixels, bilinear."""
    h, w = a.shape[:2]
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    x = np.mod(x + dx, w)
    y = np.mod(y + dy, h)
    x0, y0 = np.floor(x).astype(np.int32), np.floor(y).astype(np.int32)
    fx, fy = x - x0, y - y0
    x0 %= w
    y0 %= h
    x1, y1 = (x0 + 1) % w, (y0 + 1) % h
    if a.ndim == 3:
        fx, fy = fx[..., None], fy[..., None]
    return (a[y0, x0] * (1 - fx) * (1 - fy) + a[y0, x1] * fx * (1 - fy) + a[y1, x0] * (1 - fx) * fy + a[y1, x1] * fx * fy)


def normal_map(height, metres_per_px, strength=1.0):
    """Tangent-space normal (OpenGL / Unity: +Y up the image) of a height field in metres. Row 0 is the image's top."""
    gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / (2 * metres_per_px)
    gy = (np.roll(height, 1, 0) - np.roll(height, -1, 0)) / (2 * metres_per_px)      # up the image
    n = np.stack([-gx * strength, -gy * strength, np.ones_like(gx)], -1)
    return n / np.linalg.norm(n, axis=-1, keepdims=True)


def cavity(height, metres_per_px, radii=(.004, .012, .035), depth=(.0015, .003, .006)):
    """Occlusion-like darkening of a height field: how far each point lies under its surroundings at a few sizes."""
    occ = np.ones_like(height)
    for r, d in zip(radii, depth):
        low = blur(height, r / metres_per_px) - height
        occ *= 1 - .55 * smooth(low, 0, d)
    return occ


def srgb(hexa):
    return np.array([(hexa >> 16) & 255, (hexa >> 8) & 255, hexa & 255], np.float32) / 255


def lin(c):
    c = np.asarray(c, np.float32)
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4).astype(np.float32)


def enc(c):
    c = np.clip(np.asarray(c, np.float32), 0, None)
    return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055).astype(np.float32)


def mix(a, b, t):
    t = np.asarray(t, np.float32)
    if t.ndim == 2:
        t = t[..., None]
    return a * (1 - t) + b * t


def save(path, a, dither=True, seed=1):
    """a: 0..1 floats, 1, 3 or 4 channels -> 8 bit PNG (dithered, so soft gradients do not band)."""
    a = np.asarray(a, np.float32)
    if a.ndim == 2:
        a = a[..., None]
    v = np.clip(a, 0, 1) * 255
    if dither:
        v = v + rng(seed).random(v.shape, np.float32) - .5
    v = np.clip(np.floor(v + .5), 0, 255).astype(np.uint8)
    spec = oiio.ImageSpec(v.shape[1], v.shape[0], v.shape[2], "uint8")
    spec.attribute("oiio:ColorSpace", "sRGB")
    spec.attribute("oiio:UnassociatedAlpha", 1)      # alpha is data: keep the colour as given
    spec.attribute("png:compressionLevel", 6)
    out = oiio.ImageOutput.create(path)
    out.open(path, spec)
    out.write_image(v)
    out.close()


def load(path):
    keep = oiio.ImageSpec()
    keep.attribute("oiio:UnassociatedAlpha", 1)      # alpha is data here: leave the colour alone
    b = oiio.ImageBuf(path, 0, 0, keep)
    return b.get_pixels(oiio.FLOAT)


def resize(a, w, h):
    a = np.asarray(a, np.float32)
    if a.ndim == 2:
        a = a[..., None]
    b = oiio.ImageBuf(oiio.ImageSpec(a.shape[1], a.shape[0], a.shape[2], oiio.FLOAT))
    b.set_pixels(oiio.ROI(), a)
    r = oiio.ImageBufAlgo.resize(b, "triangle", 0, oiio.ROI(0, w, 0, h, 0, 1, 0, a.shape[2]))
    return r.get_pixels(oiio.FLOAT)
