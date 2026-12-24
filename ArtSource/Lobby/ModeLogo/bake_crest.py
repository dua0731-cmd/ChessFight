# R1143: the relief of the two mode crests, for the shader that lights them (Assets/Resources/Menu/ModeCrest.shader).
# The shapes and colours are B1.dc.html's own (R797 ~ R801); nothing here is lit. Three 1024 x 1024 pictures a crest,
# framed as ModeLogo_*.png (B1's 560-unit page, 24 units off the left, 8 added on top, two pixels a unit):
#   ModeCrest_<mode>.png     colour of the material, alpha
#   ModeCrest_<mode>_N.png   normal x, normal y (up), height, metal
#   ModeCrest_<mode>_M.png   smoothness, open to the light (occlusion), under the glass, sun-rayed dial
# Usage: python bake_crest.py <out folder> [PawnRush | SwordFight]
import sys, os, math
import numpy as np, cv2

S = 4                      # baked at this many pixels a unit, halved at the end
W = 512 * S
OX, OY = -24.0, 8.0
yy, xx = np.mgrid[0:W, 0:W].astype(np.float32)
X, Y = (xx + .5) / S - OX, (yy + .5) / S - OY      # B1's page
rgb = lambda h: np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)], np.float32) / 255
HMAX = 64.0                # the height map's white, in units


def noise(shape, sx, sy, seed):
    r = np.random.default_rng(seed).random((max(2, int(shape[0] / sy)), max(2, int(shape[1] / sx))), np.float32)
    return cv2.resize(r, (shape[1], shape[0]), interpolation=cv2.INTER_CUBIC)


class Page:
    def __init__(self):
        self.colour = np.zeros((W, W, 3), np.float32)
        self.alpha = np.zeros((W, W), np.float32)
        self.n = np.zeros((W, W, 2), np.float32)
        self.h = np.zeros((W, W), np.float32)
        self.metal = np.zeros((W, W), np.float32)
        self.smooth = np.zeros((W, W), np.float32)
        self.glass = np.zeros((W, W), np.float32)
        self.dial = np.zeros((W, W), np.float32)

    # `mask` 0..1, `height` over the whole page; its slope is the layer's own, so no cliff shows at a layer's edge.
    def put(self, mask, height, colour, metal=0., smooth=.5, glass=0., dial=0., soft=.6):
        h = cv2.GaussianBlur(height.astype(np.float32), (0, 0), soft * S)
        gx = cv2.Sobel(h, cv2.CV_32F, 1, 0, ksize=3) / 8 * S
        gy = cv2.Sobel(h, cv2.CV_32F, 0, 1, ksize=3) / 8 * S
        k = 1 / np.sqrt(gx * gx + gy * gy + 1)
        m3 = mask[..., None]
        self.n = self.n * (1 - m3) + np.dstack([-gx * k, gy * k]) * m3
        self.colour = self.colour * (1 - m3) + (colour if getattr(colour, 'ndim', 1) == 3 else colour[None, None]) * m3
        for name, v in (('h', h), ('metal', metal), ('smooth', smooth), ('glass', glass), ('dial', dial)):
            setattr(self, name, getattr(self, name) * (1 - mask) + v * mask)
        self.alpha = np.maximum(self.alpha, mask)


def poly(points):
    m = np.zeros((W, W), np.uint8)
    p = (np.array(points, np.float64) + [OX, OY]) * S
    cv2.fillPoly(m, [np.round(p * 16).astype(np.int32)], 255, cv2.LINE_AA, 4)
    return m.astype(np.float32) / 255


def dist(mask):
    return cv2.distanceTransform((mask > .5).astype(np.uint8), cv2.DIST_L2, 5) / S


def grow(mask, by):
    d = cv2.distanceTransform((mask <= .5).astype(np.uint8), cv2.DIST_L2, 5) / S
    return np.clip((by - d) * S + .5, 0, 1).astype(np.float32)


# A pillow: rises from the shape's edge over `r` units as a quarter circle to `top`.
def dome(mask, r, top):
    t = np.clip(dist(mask) / r, 0, 1)
    return top * np.sqrt(np.clip(1 - (1 - t) ** 2, 0, 1))


def quad(a, c, b, n=24):
    return [((1 - t) ** 2 * a[0] + 2 * t * (1 - t) * c[0] + t * t * b[0], (1 - t) ** 2 * a[1] + 2 * t * (1 - t) * c[1] + t * t * b[1])
            for t in np.linspace(0, 1, n)]


def rrect(x, y, w, h, r, n=8):
    out = []
    for cx, cy, a in ((x + w - r, y + r, -90), (x + w - r, y + h - r, 0), (x + r, y + h - r, 90), (x + r, y + r, 180)):
        out += [(cx + r * math.cos(math.radians(a + 90 * i / n)), cy + r * math.sin(math.radians(a + 90 * i / n))) for i in range(n + 1)]
    return out


def ellipse(cx, cy, rx, ry, n=72):
    return [(cx + rx * math.cos(i / n * 2 * math.pi), cy + ry * math.sin(i / n * 2 * math.pi)) for i in range(n)]


# An svg of B1's: its place on the page, the size of its view box, turned about its middle by `turn`.
def frame(left, top, w, h, vw, vh, turn=0.):
    s = min(w / vw, h / vh)
    a = math.radians(turn)
    def to(p):
        x = left + w / 2 + (p[0] - vw / 2) * s - (left + w / 2)
        y = (p[1] - vh / 2) * s
        return (left + w / 2 + x * math.cos(a) - y * math.sin(a), top + h / 2 + x * math.sin(a) + y * math.cos(a))
    return (lambda ps: [to(p) for p in ps]), s


PAWN = [[(38, 52)] + quad((38, 52), (38, 80), (25, 96)) + quad((75, 96), (62, 80), (62, 52)), rrect(29, 44, 42, 11, 5), ellipse(50, 26, 19, 19), rrect(16, 94, 68, 17, 6)]
ROOK = [[(22, 12), (36, 12), (36, 22), (44, 22), (44, 12), (56, 12), (56, 22), (64, 22), (64, 12), (78, 12), (78, 40), (22, 40)],
        [(30, 40), (70, 40), (66, 92), (34, 92)], rrect(26, 84, 48, 10, 4), rrect(18, 92, 64, 17, 6)]


def piece(p, parts, at, fill, ink, wire, base):
    to, s = at
    line = 2.25 * s
    colour, edge = rgb(fill), rgb(ink)
    shade = grow(np.clip(sum(poly(to(q)) for q in parts), 0, 1), line + 1.2)
    p.put(shade * .0, p.h, colour)
    for q in parts:
        m = poly(to(q))
        out, core = grow(m, line), np.clip((dist(m) - line) * S + .5, 0, 1).astype(np.float32)
        band = np.clip(1 - np.abs(np.where(m > .5, dist(m), -cv2.distanceTransform((m <= .5).astype(np.uint8), cv2.DIST_L2, 5) / S)) / line, 0, 1)
        # the outline: a raised wire of the crest's metal round the black piece, a dark lacquered one round the white
        p.put(out, base + 5 + line * .9 * np.sqrt(np.clip(1 - (1 - band) ** 2, 0, 1)), edge, wire, .86 if wire else .62, soft=.4)
        p.put(core, base + 3 + dome(core, 9 * s, 9.5), colour, 0, .84, soft=.8)


def crest(sword):
    p = Page()
    gold, ink = (rgb('#E2E6EC'), rgb('#1E1C1B')) if sword else (rgb('#FFD27A'), rgb('#2A1C0C'))
    hair = '#D4D8DE' if sword else '#E9C67A'
    r = np.hypot(X - 280, Y - 262)
    turn = np.arctan2(Y - 262, X - 280)
    disc = lambda a: np.clip((a - r) * S + .5, 0, 1).astype(np.float32)

    p.put(disc(190), np.full((W, W), 2, np.float32), ink, 0, .45)
    # the ring: a round rim outside, a groove, a row of beads inside
    rim = np.clip(1 - np.abs(r - 175.5) / 9.6, 0, 1)
    p.put(disc(185) * (1 - disc(165.6)), 7 + 11 * np.sqrt(np.clip(1 - (1 - rim) ** 2, 0, 1)), gold, 1, .80, soft=.5)
    lip = np.clip(1 - np.abs(r - 164.4) / 1.6, 0, 1)
    p.put(disc(166) * (1 - disc(153)), 4 + 1.5 * lip, gold * .55, 1, .55)
    beads, bead = 96, 4.9
    a = (turn / (2 * math.pi) * beads) % 1 - .5
    d = np.hypot(a * 2 * math.pi * 158.3 / beads, r - 158.3)
    p.put(np.clip((bead - d) * S + .5, 0, 1).astype(np.float32), 5 + 5 * np.sqrt(np.clip(1 - (d / 5.0) ** 2, 0, 1)), gold, 1, .86, soft=.35)

    # the dial under the glass
    p.put(disc(153), np.full((W, W), 0, np.float32), ink, 0, .4)
    e = np.clip(np.hypot(X - 280, (Y - (114 + 296 * .28))) / 213, 0, 1)
    stops = [rgb(c) for c in (('#5f6470', '#2a2d35', '#101116') if sword else ('#7a5a36', '#352414', '#140d07'))]
    dial = np.where(e[..., None] < .55, stops[0] + (stops[1] - stops[0]) * (e[..., None] / .55), stops[1] + (stops[2] - stops[1]) * ((e[..., None] - .55) / .45))
    p.put(disc(148), np.zeros((W, W), np.float32), dial, .35, .55, dial=1.)
    p.put(disc(148) * (1 - disc(144.6)), 1 + 2 * np.clip(1 - np.abs(r - 146.3) / 1.7, 0, 1), gold, 1, .85, soft=.35)
    p.put(disc(127) * (1 - disc(125.6)), np.zeros((W, W), np.float32), gold * .8, 1, .7)

    if sword:
        def blade(turned):
            to0, s = frame(172, 118, 216, 203, 160, 150)
            c, n = math.cos(math.radians(turned)), math.sin(math.radians(turned))
            to = lambda ps: to0([(80 + (x - 80) * c - (y - 75) * n, 75 + (x - 80) * n + (y - 75) * c) for x, y in ps])
            shapes = [([(80, 6), (88, 20), (88, 96), (72, 96), (72, 20)], '#EEF2F5', 1, .9, 4.5), (rrect(75, 102, 10, 22, 3), '#5A3D2A', 0, .5, 4),
                      (rrect(56, 93, 48, 9, 4), '#C9CED6', 1, .84, 4), (ellipse(80, 130, 7, 7), '#C9CED6', 1, .86, 9)]
            for q, colour, metal, smooth, bevel in shapes:
                m = poly(to(q))
                p.put(grow(m, 1.75 * s), np.full((W, W), 3, np.float32), ink, 0, .5)
                core = np.clip((dist(m) - 1.75 * s) * S + .5, 0, 1).astype(np.float32)
                # a blade is ground to a ridge down its middle: two flat faces that catch the light apart
                h = 5 + (np.minimum(dist(m), 9 * s) * .62 if q[0] == (80, 6) else dome(m, bevel * s, 6))
                p.put(core, h, rgb(colour), metal, smooth, soft=.45)
        blade(-42); blade(42)
        piece(p, ROOK, frame(158, 212, 112, 125, 100, 112, -6), '#FBEFD5', '#2A1C0C', 0, 5)
        piece(p, ROOK, frame(290, 212, 112, 125, 100, 112, 6), '#2A2530', '#D4D8DE', 1, 5)
    else:
        to, s = frame(150, 196, 60, 86, 70, 100)
        for x0, x1, y in ((12, 62, 22), (2, 58, 50), (16, 62, 78)):
            m = poly(to(rrect(x0 - 2.5, y - 2.5, x1 - x0 + 5, 5, 2.49)))
            p.put(m, 2 + dome(m, 2.2, 3), gold, 1, .85, soft=.3)
        piece(p, PAWN, frame(186, 172, 120, 134, 100, 112, 9), '#FBEFD5', '#2A1C0C', 0, 5)
        piece(p, PAWN, frame(270, 196, 120, 134, 100, 112, 9), '#2E2622', '#E9C67A', 1, 7)
    p.glass = disc(148)

    # ribbon and crown, each with its dark edge
    def edged(m, height):
        p.put(grow(m, 3), np.full((W, W), height, np.float32), ink, 0, .45)
    grain = noise((W, W), 2.2 * S, 60 * S, 7) * .6 + noise((W, W), 5 * S, 160 * S, 8) * .4
    def wood(hi, lo, top, high):
        t = np.clip((Y - top) / high, 0, 1)[..., None]
        return (rgb(hi) * (1 - t) + rgb(lo) * t) * (.72 + .56 * grain[..., None])
    def ribbon(points, height, hi, lo, top, high, trim):
        m = poly(points)
        edged(m, np.float32(24) if np.isscalar(height) else 24)
        p.put(m, height + dome(m, 5, 3), wood(hi, lo, top, high), 0, .60, soft=.7)
        if trim:
            d = dist(m)
            line = np.clip(1 - np.abs(d - 8.5) / 1.7, 0, 1)
            p.put(np.clip(line * 1.7 * S, 0, 1).astype(np.float32) * m, height + 3 + 1.8 * np.sqrt(np.clip(1 - (1 - line) ** 2, 0, 1)), gold, 1, .84, soft=.3)
    at = lambda l, t, w, h, ps: [(l + w * a / 100, t + h * b / 100) for a, b in ps]
    tail = lambda sign, x0: 24 + 5 * np.sin((X - x0) / 96 * math.pi * 1.5 * sign)
    ribbon(at(52, 380, 96, 72, [(100, 4), (0, 0), (26, 50), (0, 100), (100, 96)]), tail(1, 52), '#5f3a22', '#331d0f', 380, 72, True)
    ribbon(at(412, 380, 96, 72, [(0, 4), (100, 0), (74, 50), (100, 100), (0, 96)]), tail(-1, 508), '#5f3a22', '#331d0f', 380, 72, True)
    edge = [(0, 14)] + quad((0, 14), (25, 27), (50, 30)) + quad((50, 30), (75, 27), (100, 14)) + quad((100, 76), (75, 89), (50, 92)) + quad((50, 92), (25, 89), (0, 76))
    u = (X - 280) / 182
    ribbon(at(98, 352, 364, 92, edge), 30 + 13 * np.sqrt(np.clip(1.06 - u * u, 0, 1)), '#85552f', '#48290f', 364, 74, True)

    band = at(190, 22, 180, 92, [(4, 100), (4, 66), (0, 22), (22, 48), (32, 8), (44, 40), (50, 0), (56, 40), (68, 8), (78, 48), (100, 22), (96, 66), (96, 100)])
    m = poly(band)
    edged(m, 26)
    u = (X - 280) / 104
    d = dist(m)
    # rounded across, a cut edge all round, and the points creased down their middles
    h = 30 + 16 * np.sqrt(np.clip(1 - u * u * .92, 0, 1)) + 5.5 * np.clip(d / 5.5, 0, 1) + .32 * np.clip(d - 5.5, 0, 40)
    p.put(m, h, gold, 1, .82, soft=.45)
    for y, half, deep in ((87, 1.9, -2.6), (106, 1.9, -2.6)):
        line = np.clip(1 - np.abs(Y - y) / half, 0, 1)
        p.put(np.clip(line * half * S, 0, 1).astype(np.float32) * np.clip((d - 3) * S, 0, 1), h + deep * line, gold * .5, 1, .5, soft=.3)
    def ball(x, y, radius, colour, metal=0., smooth=.93, high=44):
        q = np.hypot(X - x, Y - y)
        p.put(np.clip((radius + 2.6 - q) * S + .5, 0, 1).astype(np.float32), np.full((W, W), high - 4, np.float32), ink, 0, .5)
        p.put(np.clip((radius - q) * S + .5, 0, 1).astype(np.float32), high + radius * np.sqrt(np.clip(1.02 - (q / radius) ** 2, 0, 1)), colour, metal, smooth, soft=.35)
    pearl, onyx = rgb('#FFF6E4'), rgb('#231d24')
    for x, y, c in ((248, 29, pearl), (280, 22, onyx), (312, 29, pearl), (190, 42, onyx), (370, 42, onyx)): ball(x, y, 6.6, c)
    for i, x in enumerate((222, 251, 280, 309, 338)): ball(x, 96.5, 3.9, pearl if i % 2 else onyx, high=52)
    def stud(x, y, size, colour, metal):
        q = (np.abs(X - x) + np.abs(Y - y)) / 1.414
        p.put(np.clip((size + 2.4 - q) * S + .5, 0, 1).astype(np.float32), np.full((W, W), 46, np.float32), ink, 0, .5)
        p.put(np.clip((size - q) * S + .5, 0, 1).astype(np.float32), 46 + np.clip(size - q, 0, size) * .75, colour, metal, .9, soft=.25)
    stud(280, 408, 7.6, gold, 1); stud(189.5, 403.5, 4.6, pearl, 0); stud(370.5, 403.5, 4.6, onyx, 0)
    p.glass *= (p.h < 23)
    return p


def save(p, out, name):
    half = lambda a: cv2.resize(a, (1024, 1024), interpolation=cv2.INTER_AREA)
    alpha = half(p.alpha)
    # the colour runs on past the edge, so that no dark fringe is blended in
    weight = cv2.GaussianBlur(p.alpha, (0, 0), 6) + 1e-4
    spread = cv2.GaussianBlur(p.colour * p.alpha[..., None], (0, 0), 6) / weight[..., None]
    colour = half(np.where(p.alpha[..., None] > .5, p.colour, spread))
    h = p.h * p.alpha
    # how open a place is to the light: lower than what is round it, near and far
    open_ = np.ones_like(h)
    for s, k in ((2.5, .055), (8, .035), (22, .016)):
        around = cv2.GaussianBlur(h, (0, 0), s * S)
        open_ *= np.exp(-np.clip(around - h, 0, 60) * k)
    eight = lambda *c: np.clip(np.dstack(c) * 255 + .5, 0, 255).astype(np.uint8)
    def write(tag, r, g, b, a): cv2.imwrite(os.path.join(out, 'ModeCrest_' + name + tag + '.png'), eight(b, g, r, a), [cv2.IMWRITE_PNG_COMPRESSION, 9])
    write('', colour[..., 0], colour[..., 1], colour[..., 2], alpha)
    write('_N', half(p.n[..., 0]) * .5 + .5, half(p.n[..., 1]) * .5 + .5, half(h) / HMAX, half(p.metal))
    write('_M', half(p.smooth), half(open_), half(p.glass), half(p.dial))


if __name__ == '__main__':
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    if len(sys.argv) > 2: save(crest(sys.argv[2] == 'SwordFight'), out, sys.argv[2])
    else:   # the two side by side
        import subprocess
        for job in [subprocess.Popen([sys.executable, __file__, out, name]) for name in ('PawnRush', 'SwordFight')]: job.wait()
