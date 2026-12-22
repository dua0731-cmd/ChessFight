# Sword skins Set2: shared helpers - the three concept sheets of a piece (front / back / side) as arrays, and the map
# from the model's planes to sheet pixels. No bpy needed: pictures are read and written with OpenImageIO, so the scoring
# tools also run on Blender's own python alone. Row 0 is the BOTTOM of a picture everywhere in here.
# Model space: z 0 = the pommel's lowest point .. 1 = the blade's tip, x = width, y = thickness, front on -y.
import os
import numpy as np
import OpenImageIO as oiio
HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PIECES = ("King", "Queen", "Rook", "Bishop", "Knight")
STEM = {"King": "king_skin2_C", "Queen": "queen_skin2_A2", "Rook": "rook_skin2_B", "Bishop": "bishop_skin2_B", "Knight": "knight_skin2_A2"}
# the row (from the top) where each pommel ends: read off the enlarged sheets, because the soft contact shadow under it
# is as dark as silver
FOOT = {"King": (1501, 1501, 1489), "Queen": (1712, 1712, 1713), "Rook": (1550, 1552, 1549), "Bishop": (1484, 1484, 1484), "Knight": (1465, 1467, 1464)}
VIEWS = ("front", "back", "side")

def load(p, alpha=False):
    b = oiio.ImageBuf(p); a = np.asarray(b.get_pixels(oiio.FLOAT), np.float32)
    if a.shape[2] == 4 and not alpha: a = a[..., :3] * a[..., 3:] + (1 - a[..., 3:])
    return a[::-1].copy()
def save(p, a):
    a = np.clip(np.ascontiguousarray(a[::-1]), 0, 1); h, w, n = a.shape
    o = oiio.ImageOutput.create(p); o.open(p, oiio.ImageSpec(w, h, n, "uint8")); o.write_image((a * 255 + 0.5).astype(np.uint8)); o.close()
def resize(a, w, h):
    b = oiio.ImageBuf(np.ascontiguousarray(a.astype(np.float32)))
    r = oiio.ImageBufAlgo.resize(b, filtername="lanczos3", roi=oiio.ROI(0, int(w), 0, int(h), 0, 1, 0, a.shape[2])); return np.clip(r.get_pixels(oiio.FLOAT), 0, 1)

def blur(a, n):
    a = a.astype(np.float32)
    for _ in range(n):
        for ax in (0, 1): a = (np.roll(a, 1, ax) + 2 * a + np.roll(a, -1, ax)) / 4
    return a
def gb(a, sig):
    """wide gaussian blur (three box passes), any radius at the same cost; edges held"""
    a = a.astype(np.float32); r = max(int(round(sig)), 1)
    for ax in (0, 1):
        for _ in range(3):
            c = np.cumsum(np.concatenate([np.repeat(np.take(a, [0], ax), r + 1, ax), a, np.repeat(np.take(a, [-1], ax), r, ax)], ax), ax, dtype=np.float64); n = a.shape[ax]
            a = ((np.take(c, np.arange(n) + 2 * r + 1, ax) - np.take(c, np.arange(n), ax)) / (2 * r + 1)).astype(np.float32)
    return a
def flood(seed, allow):
    """pixels of `allow` reached from `seed` (row / column sweeps until nothing changes)"""
    r = seed & allow
    while True:
        n0 = r.sum()
        for ax in (0, 1):
            for fl in (False, True):
                a = np.flip(r, ax) if fl else r; al = np.flip(allow, ax) if fl else allow
                i = np.arange(a.shape[ax]); i = i[:, None] if ax == 0 else i[None, :]
                last_no = np.maximum.accumulate(np.where(al, -1, i), ax); last_yes = np.maximum.accumulate(np.where(a, i, -1), ax)
                a = al & (last_yes > last_no); r = r | (np.flip(a, ax) if fl else a)
        if r.sum() == n0: return r
def edt(mask, D):
    """distance (pixels, up to D) from every True pixel to the nearest False one"""
    h, w = mask.shape; idx = np.arange(w)[None, :]; off = ~mask
    a = np.maximum.accumulate(np.where(off, idx, -10**6), 1); b = np.minimum.accumulate(np.where(off, idx, 10**6)[:, ::-1], 1)[:, ::-1]
    d = np.minimum(np.minimum(idx - a, b - idx), D).astype(np.float32) ** 2; o = np.full(d.shape, float(D * D), np.float32)
    for k in range(-D, D + 1):
        s = np.roll(d, k, 0)
        if k > 0: s[:k] = D * D
        elif k < 0: s[k:] = D * D
        np.minimum(o, s + k * k, out=o)
    return np.sqrt(o)

# The game holds the swords by the first pass's own grip heights (GRIP_LOW in build_skin2.py), the sheets draw the grip's lower
# end a few pixels off them: the finished model is moved there row by row. (sheet's grip end, the game's, guard's lower end)
HAND = {"King": (.1235, .128, .300), "Queen": (.1125, .121, .264), "Rook": (.1205, .122, .366), "Bishop": (.0810, .082, .231), "Knight": (.1385, .136, .262)}
def to_hand(P, z): a, b, c = HAND[P]; return np.interp(z, [-1, 0, a, c, 1, 2], [-1, 0, b, c, 1, 2])
def unhand(P, S, img):
    """a picture of the finished model brought back to the sheet's own rows"""
    r = S.rb + to_hand(P, (np.arange(S.h) + .5 - S.rb) / S.sc) * S.sc - .5; r = np.clip(r, 0, S.h - 1.001); i = r.astype(int); f = (r - i)[:, None, None]; return (img[i] * (1 - f) + img[i + 1] * f).astype(np.float32)

class Sheet:
    """one sheet: px (sRGB, row 0 at the bottom), rb / rt (pommel end, tip), sc = pixels per sword length, cx = the grip's
    middle column, bg = the paper (with the drawn contact shadow), ink = the sword"""
    def __init__(s, piece, view="front"):
        s.piece, s.view = piece, view
        s.px = load(os.path.join(HERE, piece, "Tripo", f"{STEM[piece]}_{view}.png"))[..., :3]; s.h, s.w = s.px.shape[:2]
        s.rb = s.h - 1 - FOOT[piece][VIEWS.index(view)]; mn = s.px.min(2)
        s.rt = int(np.nonzero(((mn < 0.86).sum(1) >= 2) & (np.arange(s.h) < s.h - 6))[0].max()) + 1; s.sc = float(s.rt - s.rb)
        # the paper: bright and reached from the picture's border without squeezing through a gap in a drawn outline (white
        # porcelain is as bright as the paper)
        w = mn > 0.90; e = np.zeros_like(w); e[[0, -1]] = e[:, [0, -1]] = True; t = w.copy()
        for _ in range(2): t = np.logical_and.reduce([t] + [np.roll(t, d, x) for d in (1, -1) for x in (0, 1)])
        t = flood(e | t & e, t | e); s.bg = t
        for _ in range(3): s.bg = np.logical_or.reduce([s.bg] + [np.roll(s.bg, d, x) for d in (1, -1) for x in (0, 1)]) & w
        s.lum = s.px.mean(2); s.bg[:s.rb] = True; g = np.abs(np.roll(s.lum, -2, 1) - np.roll(s.lum, 2, 1)) > 0.10
        for r in range(s.rb, int(s.rb + 0.016 * s.sc)):     # beside the pommel's end lies its drawn shadow: soft, while the metal has a sharp edge
            c = np.nonzero(g[r])[0]
            if len(c): s.bg[r, :max(c.min() - 1, 0)] = True; s.bg[r, c.max() + 2:] = True
        s.ink = ~s.bg
        if view == "side" and piece in ("Rook", "Knight"):          # white porcelain as light as the paper: a side view has no gaps inside its outline
            m = s.ink; s.ink = (np.maximum.accumulate(m, 1) & np.maximum.accumulate(m[:, ::-1], 1)[:, ::-1]); s.bg = ~s.ink
        c = [np.nonzero(s.ink[r])[0] for r in range(int(s.rb + 0.15 * s.sc), int(s.rb + 0.24 * s.sc))]
        s.cx = float(np.median([(q.min() + q.max() + 1) / 2 for q in c if len(q)]))
