# Paints the swords of the black team's skill icons as the game's black-team swords (R226, Resources/SwordFightSwords/
# Team/<piece>_Black.mat: a black blade with gold on it, the honed edge bright, dark brass fittings; user 12-05
# "칼 색 바꿔줘", then "아직 칼 덜 된 부분이 있어 꼼꼼하게 해줘", then "칼 중앙에 아직 금색 남아있어": the blade is all
# dark steel, no gold line down its middle).
# Each blade is a polygon traced on the black outline (1024 px icon, read off gridded crops). Inside it every pixel but
# the ink line is repainted: dark steel by its old brightness, the brightest glints a lighter honed edge. Just outside
# it, steel-grey pixels the trace missed are repainted too. Silver fittings (guards, rings) inside the GUARDS boxes turn dark brass; cream and copper hilts
# (HILTS) turn dark brass with walnut grips; saturated gold fittings stay.
# With a base picture (the same icon after flatten.py) the shapes still come from <in.png>, where the outlines are
# whole, and the colours go onto the base, so the sword keeps exact colours and the base's flat tones.
# Usage: <blender python> -I black_sword.py <in.png> <out.png> <icon name> [debug.png or -] [base.png]
import os
import sys

import numpy as np

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', '..', 'Tools', 'SkillIcons'))
import pngio  # noqa: E402

# Blade outlines: base (by the guard) first, round to the tip and back. The tip is the vertex farthest from the base mid.
BLADES = {
    'King_F_Counter': [[(560, 428), (674, 338), (691, 333), (694, 354), (580, 450)]],
    'Queen_F_Skewer': [[(462, 556), (642, 457), (657, 451), (654, 469), (474, 588)]],
    'Rook_F_FileBarrage': [[(401, 724), (465, 899), (459, 920), (446, 902), (353, 734)]],
    'Bishop_F_TwinBladeX': [[(368, 342), (513, 289), (553, 290), (567, 305), (558, 317), (386, 387)],
                            [(787, 523), (657, 396), (662, 384), (693, 380), (820, 500)]],
    'Knight_F_ForkDive': [[(530, 456), (525, 592), (509, 631), (491, 592), (486, 456)]],
    'King_E_Return': [[(378, 314), (193, 414), (182, 428), (200, 433), (398, 344)],
                      [(692, 816), (776, 845), (782, 855), (774, 862), (691, 838)]],
    'Queen_E_CheckmateFlash': [[(540, 490), (660, 410), (673, 407), (667, 425), (555, 508)]],
    'Rook_E_WallCollapse': [[(463, 268), (445, 432), (440, 444), (435, 432), (410, 268)]],
    'Bishop_E_DiagonalSlide': [[(715, 466), (786, 534), (791, 545), (780, 546), (702, 493)]],
    'Knight_E_CliffReversal': [[(243, 514), (103, 441), (59, 435), (86, 463), (236, 540)]],
}
# A blade that runs into a glow fades out over this many pixels at its far end (its tip vertex) instead of stopping.
FADE = {('Bishop_F_TwinBladeX', 1): 26, ('Rook_F_FileBarrage', 0): 16, ('Rook_E_WallCollapse', 0): 14,
        ('King_E_Return', 1): 12}
# Boxes (x0, y0, x1, y1) round silver fittings: their steel-grey pixels (outside the blades) turn dark brass.
GUARDS = {
    'King_F_Counter': [(522, 412, 602, 512)],
    'Queen_F_Skewer': [(434, 552, 482, 622)],
    'Knight_F_ForkDive': [(436, 360, 584, 452)],
    'Queen_E_CheckmateFlash': [(526, 482, 562, 546)],
    'Rook_E_WallCollapse': [(392, 220, 494, 270)],
    'Knight_E_CliffReversal': [(232, 495, 305, 580)],
}
# Hilts drawn in cream and copper (not silver): each part is flooded from its seed points through everything but the
# black outline (darker than the copper shadows), inside its box, and repainted whole by brightness: 'walnut' grips,
# 'brass' guards and pommels.
HILTS = {
    'Bishop_F_TwinBladeX': [
        ('walnut', (255, 360, 345, 420), [(279, 393), (298, 386), (322, 378)]),
        ('brass', (215, 295, 400, 465), [(249, 404), (240, 415), (314, 317), (326, 333), (358, 368), (346, 357),
                                         (374, 416), (381, 439)]),
        ('walnut', (825, 535, 885, 605), [(844, 554), (860, 572), (872, 588)]),
        ('brass', (735, 475, 912, 650), [(753, 552), (765, 568), (781, 537), (816, 525), (844, 505), (856, 489),
                                         (888, 604), (891, 606)]),
    ],
    'Bishop_E_DiagonalSlide': [('brass', (680, 445, 730, 500), [(705, 469), (715, 457)]),
                               ('brass', (648, 430, 672, 455), [(659, 436), (653, 442), (665, 442), (659, 448)])],
    'Rook_F_FileBarrage': [('brass', (315, 680, 445, 790), [(332, 745), (352, 712), (379, 699), (412, 697)])],
    'Rook_E_WallCollapse': [('walnut', (420, 216, 462, 240), [(440, 222), (440, 230)]),
                            ('brass', (420, 180, 470, 216), [(447, 196), (440, 205), (440, 213)]),
                            ('brass', (418, 130, 478, 186), [(447, 157), (440, 150), (447, 172)])],
}


def col(h):
    return np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)], np.float32) / 255


STEEL_D, STEEL_L, HONED = col('#1A1B20'), col('#454952'), col('#8C929C')
WALNUT_D, WALNUT_L = col('#24160C'), col('#6E472A')
BRASS_D, BRASS_M, BRASS_L = col('#3A2A12'), col('#7A5A2A'), col('#C99E55')


def inside(poly, x, y):
    # Even-odd rule over the grid.
    res = np.zeros(x.shape, bool)
    n = len(poly)
    for i in range(n):
        x0, y0 = poly[i]
        x1, y1 = poly[(i + 1) % n]
        if y0 == y1:
            continue
        cross = ((y0 <= y) & (y < y1)) | ((y1 <= y) & (y < y0))
        xi = x0 + (y - y0) * (x1 - x0) / (y1 - y0)
        res ^= cross & (x < xi)
    return res


def grow(m, r):
    out = m.copy()
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            if dx * dx + dy * dy <= r * r:
                out |= np.roll(np.roll(m, dy, 0), dx, 1)
    return out


def fill(seed, allowed):
    # Grows seed through 4-connected allowed pixels until it stops (worked in the pair's bounding box).
    ys, xs = np.nonzero(allowed)
    out = np.zeros_like(seed)
    if len(ys) == 0:
        return out
    y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
    a = allowed[y0:y1, x0:x1]
    r = seed[y0:y1, x0:x1] & a
    while True:
        n = r.copy()
        n[1:] |= r[:-1]
        n[:-1] |= r[1:]
        n[:, 1:] |= r[:, :-1]
        n[:, :-1] |= r[:, 1:]
        n &= a
        if n.sum() == r.sum():
            break
        r = n
    out[y0:y1, x0:x1] = r
    return out


def load(path):
    w, h, rows = pngio.read(path)
    img = np.frombuffer(b''.join(bytes(r) for r in rows), np.uint8).reshape(h, w, 4).astype(np.float32)
    rgb = img[..., :3] / 255
    mx, mn = rgb.max(-1), rgb.min(-1)
    sat = np.where(mx > 1e-4, (mx - mn) / np.maximum(mx, 1e-4), 0)
    return w, h, img, rgb, sat, rgb @ np.array([0.3, 0.59, 0.11], np.float32)


def main(src, dst, name, debug=None, base_path=None):
    w, h, img, rgb, sat, lum = load(src)
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    ink = lum < 0.2
    steelish = (sat < 0.24) & (lum > 0.34)
    out = rgb.copy()
    blade_all = np.zeros((h, w), bool)
    keep = np.zeros((h, w), np.float32)   # 1 = leave the old pixel (the fading end)
    tips = np.zeros((h, w), bool)
    for k, poly in enumerate(BLADES.get(name, [])):
        core = inside(poly, x + 0.5, y + 0.5)
        base = ((poly[0][0] + poly[-1][0]) / 2, (poly[0][1] + poly[-1][1]) / 2)
        tip = max(poly, key=lambda p: (p[0] - base[0]) ** 2 + (p[1] - base[1]) ** 2)
        # Flood the blade from the inside of the trace out to its ink outline, so nothing the trace missed stays
        # pale; it may not spread more than 10 px past the trace (where an outline has a gap, as into a glow), and
        # not past it at all within 24 px of the tip, where the outline thins out into the hit's flash.
        # Strongly coloured pixels (the gold and red glows round a blade) never belong to it.
        near_tip = np.hypot(x - tip[0], y - tip[1]) < 24
        tips |= near_tip
        rim = fill(core & ~grow(~core, 3), ~ink & (sat < 0.45) & grow(core, 10) & (core | ~near_tip))
        # Everything well inside the trace is blade whatever its colour (a glow tinting the steel near a hit is
        # still steel); the flood only adds what lies between the trace and the outline.
        rim |= core & ~grow(~core, 2)
        blade_all |= rim
        if (name, k) in FADE:
            L = FADE[(name, k)]
            ux, uy = tip[0] - base[0], tip[1] - base[1]
            n = (ux * ux + uy * uy) ** 0.5
            along = ((x - tip[0]) * -ux + (y - tip[1]) * -uy) / n   # distance back from the tip
            keep = np.maximum(keep, rim * np.clip(1 - along / L, 0, 1))
    paint = blade_all & ~ink
    grip = np.zeros((h, w), bool)
    hilt_brass = np.zeros((h, w), bool)
    fit_box = np.zeros((h, w), bool)   # where fittings may be, for the flattened outline's slack below
    for kind, (x0, y0, x1, y1), seeds in HILTS.get(name, []):
        box = (x >= x0) & (x < x1) & (y >= y0) & (y < y1)
        fit_box |= box
        seed = np.zeros((h, w), bool)
        for sx, sy in seeds:
            if lum[sy, sx] < 0.12:
                print(f'{name}: seed {sx},{sy} is on the outline')
            seed[sy, sx] = True
        part = fill(seed, (lum >= 0.12) & box & ~blade_all & ~grip)
        if kind == 'walnut':
            grip |= part
        else:
            hilt_brass |= part
    guard = np.zeros((h, w), bool)
    for x0, y0, x1, y1 in GUARDS.get(name, []):
        guard |= (x >= x0) & (x < x1) & (y >= y0) & (y < y1)
    fit_box |= guard
    guard &= steelish & ~blade_all & ~grip
    guard |= hilt_brass & ~grip
    if base_path:
        # Colours from the flattened picture. Its outline can sit a pixel or two off the original one: blade-grey
        # pixels just outside the blade are taken in (not at the tips or the fading ends), its dark outline is kept.
        w, h, img, rgb, sat, lum = load(base_path)
        out = rgb.copy()
        near = grow(paint, 2) & ~paint & ~grip & ~guard & ~tips & ~grow(keep > 0, 3) & (sat < 0.3) & (lum > 0.4)
        paint = (paint | near) & (lum >= 0.2)
        guard |= grow(guard, 2) & fit_box & ~paint & ~grip & (sat < 0.3) & (lum > 0.4)
    t = np.clip((lum - 0.3) / 0.62, 0, 1)[..., None]
    steel = STEEL_D + (STEEL_L - STEEL_D) * t
    steel = steel + (HONED - steel) * np.clip((lum[..., None] - 0.9) / 0.08, 0, 1) * (sat[..., None] < 0.2)
    new = np.where(paint[..., None], steel, out)
    out = new * (1 - keep[..., None]) + out * keep[..., None]
    tg = np.clip((lum - 0.22) / 0.7, 0, 1)[..., None]
    out = np.where(grip[..., None], WALNUT_D + (WALNUT_L - WALNUT_D) * tg, out)
    tb = np.clip((lum - 0.34) / 0.6, 0, 1)[..., None]
    brass = np.where(tb < 0.5, BRASS_D + (BRASS_M - BRASS_D) * tb * 2, BRASS_M + (BRASS_L - BRASS_M) * (tb - 0.5) * 2)
    out = np.where(guard[..., None], brass, out)
    res = np.concatenate([np.clip(out * 255 + 0.5, 0, 255).astype(np.uint8), img[..., 3:4].astype(np.uint8)], -1)
    pngio.write(dst, w, h, [bytearray(res[i].tobytes()) for i in range(h)])
    if debug and debug != '-':
        dbg = (rgb * 255).astype(np.uint8)
        dbg[paint] = (255, 0, 255)
        dbg[guard] = (0, 255, 0)
        dbg[grip] = (0, 255, 255)
        dbg = np.concatenate([dbg, img[..., 3:4].astype(np.uint8)], -1)
        pngio.write(debug, w, h, [bytearray(dbg[i].tobytes()) for i in range(h)])


if __name__ == '__main__':
    main(*sys.argv[1:4], sys.argv[4] if len(sys.argv) > 4 else None, sys.argv[5] if len(sys.argv) > 5 else None)
