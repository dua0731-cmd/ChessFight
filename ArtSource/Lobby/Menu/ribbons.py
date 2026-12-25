# R1135: the lobby nameplates' cloth ribbons (Resources/Menu/Ribbon_Me.png, Ribbon_Party.png; NetworkHud.uss .rb-me, .rb-party).
# Run with Blender's own Python (numpy, no Blender needed):
#   "C:\Program Files\Blender Foundation\Blender 5.2\5.2\python\bin\python.exe" -I ribbons.py <out folder>
# Three picture pixels a menu unit; the ends (END units) keep their size and the middle stretches, so nothing in it may
# change along x.
import sys, zlib, struct
import numpy as np
OUT = sys.argv[1]
K, SS = 3, 4          # pixels a unit, samples a pixel each way

def png(path, a):
    h, w, _ = a.shape
    raw = b''.join(b'\0' + a[y].tobytes() for y in range(h))
    def chunk(t, d): return struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    open(path, 'wb').write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))

def lin(c): c = np.asarray(c, float) / 255; return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
def srgb(c): c = np.clip(c, 0, 1); return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)
def smooth(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def mix(a, b, t): return a + (b - a) * t[..., None]

def ribbon(name, W, H, band, tail, end, cloth, dark, light, trim, trim_dark, seed):
    """band: x0, y0, y1 of the band's left end; tail: how far out, down and how deep its cut."""
    n = K * SS
    X, Y = np.meshgrid((np.arange(W * n) + .5) / n, (np.arange(H * n) + .5) / n)
    x0, y0, y1 = band; out, drop, notch, tuck = tail
    mx = np.minimum(X, W - X)                       # both ends alike
    cloth, dark, light, trim, trim_dark = map(lin, (cloth, dark, light, trim, trim_dark))
    col = np.zeros(X.shape + (3,)); a = np.zeros(X.shape)
    # -- the tails, behind the band and lower
    t0, t1 = y0 + drop, y1 + drop
    mid = (t0 + t1) / 2; half = (t1 - t0) / 2
    left = (x0 - out) + notch * np.clip(1 - np.abs(Y - mid) / half, 0, 1)
    inside = (mx >= left) & (mx <= x0 + tuck) & (Y >= t0) & (Y <= t1)
    v = (Y - t0) / (t1 - t0)
    shade = .50 + .20 * smooth(0, .3, v) - .22 * smooth(.5, 1, v)
    # it bends away under the band: darkest at the fold
    shade = shade * (1 - .55 * smooth(x0 - 5, x0 + tuck, mx)) + .10 * np.exp(-((mx - (x0 - out * .55)) / 3.0) ** 2)
    tc = cloth * shade[..., None]
    edge = np.minimum.reduce([Y - t0, t1 - Y])
    line = (edge > 2.0) & (edge < 3.0)
    tc = np.where(line[..., None], trim_dark * (.55 + .5 * (1 - smooth(x0 - 5, x0 + 2, mx)))[..., None], tc)
    col[inside] = tc[inside]; a[inside] = 1
    # -- the fold: the dark back of the cloth between the band's end and its tail
    fy = (Y - y1) / drop
    fold = (Y >= y1) & (mx >= x0 + tuck * fy) & (mx <= x0 + tuck)
    col[fold] = (cloth * .16)[None]; a[fold] = 1
    # -- the band
    inside = (mx >= x0) & (Y >= y0) & (Y <= y1)
    v = (Y - y0) / (y1 - y0)
    satin = .70 + .27 * np.exp(-((v - .28) / .34) ** 2) - .24 * smooth(.45, 1.0, v)
    bc = np.where((satin < .8)[..., None], mix(dark, cloth, np.clip((satin - .3) / .5, 0, 1)), mix(cloth, light, np.clip((satin - .8) / .35, 0, 1)))
    bend = 1 - .30 * np.exp(-((mx - x0) / 5.0) ** 2) + .05 * np.exp(-((mx - x0 - 10) / 6.0) ** 2)   # it turns back at its ends
    bc = bc * bend[..., None]
    e = np.minimum(Y - y0, y1 - Y)
    top = Y < (y0 + y1) / 2
    gold = np.where(top[..., None], trim, mix(trim, trim_dark, np.full(X.shape, .45)))
    bc = np.where(((e > 1.9) & (e < 3.0))[..., None], gold * bend[..., None], bc)
    bc = np.where((e < .45)[..., None], dark * .45, bc)
    bc = np.where(((e >= 3.0) & (e < 3.7))[..., None], bc * .62, bc)         # the trim's own shade on the cloth
    col[inside] = bc[inside]; a[inside] = 1
    # -- down to pixels (premultiplied), and a soft shade under it all
    def down(z): return z.reshape(H * K, SS, W * K, SS, -1).mean((1, 3))
    pm = down(col * a[..., None]); al = down(a[..., None])[..., 0]
    sh = np.pad(al, 24)
    sh = np.roll(sh, 2 * K, 0)
    for _ in range(3):
        k = 2 * K + 1
        for ax in (0, 1):
            c = np.cumsum(sh, ax); sh = (np.roll(c, -(k // 2), ax) - np.roll(c, k // 2 + 1, ax)) / k
    sh = np.clip(sh[24:-24, 24:-24], 0, 1) * .55
    A = al + sh * (1 - al)
    rgb = np.where(A[..., None] > 1e-4, pm / np.maximum(A[..., None], 1e-4), 0)
    img = np.dstack([srgb(rgb), A])
    # nothing may change along the middle: take one column for all of it
    img[:, end * K:(W - end) * K] = img[:, (end * K):(end * K + 1)]
    png(OUT + '/' + name + '.png', (np.clip(img, 0, 1) * 255 + .5).astype(np.uint8))
    print(name, W * K, H * K)

GOLD, OLD = (232, 190, 108), (150, 102, 44)
ribbon('Ribbon_Me', 120, 48, (17, 5, 36), (14, 6, 6, 9), 42, (150, 30, 38), (92, 12, 22), (206, 62, 62), GOLD, OLD, 1)
ribbon('Ribbon_Party', 96, 38, (13, 4, 28), (10, 5, 4.5, 7), 34, (66, 45, 31), (34, 22, 15), (104, 74, 50), (206, 166, 96), (120, 84, 42), 2)
