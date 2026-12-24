"""The generated pieces made ready for joining, one by one: straightened, their colours brought to one set, cut to what can be seen, brought to their size in
the game, and made light (the map skill's reduction: fewer triangles, the generated colour and shape baked into pictures). Every piece gets two copies, a near
and a far one, each with pictures of its own, so that a far copy keeps its buttons and trims without the triangles for them.

    python kit.py [pieces]      the ones that changed (or are missing), four at a time; <work>/out/kit/<piece>.npz and <piece>.jpg to look at

Frame of a piece: x to the viewer's right, y up, z toward the viewer, metres of the game. Where its zero lies is said at each maker below.
"""

import hashlib
import inspect
import os
import subprocess
import sys

import glb
import numpy as np
import straight
import tone as C
import where
from PIL import Image
from where import GLB, out

import soup as S

MAKERS, SPEC = {}, {}


class Part:
    """near, far: soups; near_pics: (colour, normals); far_pics: colour"""

    def __init__(self, near, near_base, near_normal, far, far_base):
        self.near, self.near_base, self.near_normal, self.far, self.far_base = near, near_base, near_normal, far, far_base


def piece(near, far, px=1024, far_px=512, sources=None, **more):
    """registers a maker: near, far: triangles; px, far_px: how wide its pictures are; sources: the GLBs it takes (its own name otherwise)"""

    def take(f):
        MAKERS[f.__name__] = f
        SPEC[f.__name__] = dict(near=near, far=far, px=px, far_px=far_px, sources=sources or (f.__name__,), **more)
        return f

    return take


# ---------------------------------------------------------------- small tools for soups


def shift(s, d):
    return S.Soup(s.P + np.asarray(d, np.float32), s.N, s.UV)


def scaled(s, f):
    f = np.broadcast_to(np.asarray(f, float), 3)
    n = s.N / f
    n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9)
    s = S.Soup((s.P * f).astype(np.float32), n.astype(np.float32), s.UV)
    return s if f.prod() > 0 else S.Soup(s.P[:, ::-1], s.N[:, ::-1], s.UV[:, ::-1])


def total(soups):
    soups = list(soups)
    return S.Soup(*(np.concatenate([getattr(s, k) for s in soups]) for k in ("P", "N", "UV")))


def middle(s):
    lo, hi = s.box()
    return (lo + hi) / 2


def colours(p, s):
    """the picture's colour (bytes) under the middle of every triangle"""
    u = s.UV.mean(1)
    h, w = p.base.shape[:2]
    return p.base[np.clip(((1 - u[:, 1]) * h).astype(int), 0, h - 1), np.clip((u[:, 0] * w).astype(int), 0, w - 1)].astype(int)


# ---------------------------------------------------------------- clothes: their front halves, hanging. Zero: the neck's top, on the niche's back


def hung(p, tall, wide, deep, s=None):
    """a garment's front half, `tall` metres; wide, deep: how much of its own width and depth it keeps beside that"""
    s = s or p.soup
    lo, hi = s.box()
    k = tall / (hi - lo)[1]
    c = (lo + hi) / 2
    s = s.cut(2, c[2] - 0.12 * (hi - lo)[2], 1)
    back = s.box()[0][2]
    return scaled(shift(s, (-c[0], -hi[1], -back)), (k * wide, k, k * deep))


@piece(2200, 550)
def gown(p):
    return hung(p, 3.85, 0.70, 0.60)


@piece(2200, 550)
def robe(p):
    return hung(p, 3.80, 0.98, 0.75)


@piece(2200, 550)
def uniform(p):
    return hung(p, 3.80, 0.88, 0.90)


@piece(2000, 550)
def coat(p):
    return hung(p, 3.70, 1.10, 0.80)


def king(p):
    """the king's mantle without the stand it was generated on (the foot and the pole under the hem)"""
    s = p.soup
    lo, hi = s.box()
    c, m = (lo + hi) / 2, s.P.mean(1)
    r, h = np.hypot(m[:, 0] - c[0], m[:, 2] - c[2]), m[:, 1] - lo[1]
    dark = colours(p, s).max(1) < 75
    return s.pick(~((h < 0.42) | (dark & (h < 1.02) & (r < 0.75))))


@piece(2200, 600)
def mantle(p):
    return hung(p, 3.95, 0.72, 0.62, king(p))


# ---------------------------------------------------------------- the robes on the turning rails: as big as the box that is climbed, 1.6 x 3.2 x 1


@piece(1800, 500, 1024, 256, sources=("mantle",))
def cape(p):
    return stood(king(p), 1.6, 3.2, 1.0)


@piece(1800, 500, 1024, 256, sources=("gown",))
def ball_gown(p):
    return stood(p.soup, 1.6, 3.2, 1.0)


# ---------------------------------------------------------------- hats and boxes, for the shelves: about their foot's middle


def stood(s, wide=None, tall=None, deep=None):
    """on its foot, about its middle, brought to a size; what is not told keeps its proportion to the rest"""
    lo, hi = s.box()
    d = hi - lo
    have = [w / x for w, x in zip((wide, tall, deep), d) if w]
    k = [w / x if w else sum(have) / len(have) for w, x in zip((wide, tall, deep), d)]
    c = (lo + hi) / 2
    return scaled(shift(s, (-c[0], -lo[1], -c[2])), k)


def shelved(p, wide, tall, deep, keep=0.7):
    """on a shelf of a wardrobe: as deep as the shelf, without its back"""
    return stood(p.soup, wide, tall, deep).cut(2, deep * (0.5 - keep), 1)


@piece(1500, 560, 512, 256)
def crown(p):
    return shelved(p, 2.05, 1.40, 1.35)


@piece(1300, 480, 512, 256)
def mitre(p):
    return shelved(p, 1.65, 1.75, 1.25)


@piece(1500, 620, 512, 256)
def pearl_crown(p):
    return shelved(p, 2.05, 1.40, 1.35)


@piece(700, 260, 512, 256)
def hat_box(p):
    """round, 2.1 m wide (its knobs beside that) and 1.25 high"""
    s = p.soup
    lo, hi = s.box()
    k = 2.1 / (hi - lo)[0]
    return shift(scaled(shift(s, -(lo + hi) / 2), (k, 1.25 / (hi - lo)[1], k)), (0, 0.625, 0))


@piece(5000, 1800, 1024, 256)
def great_crown(p):
    """5.9 m wide over its foot's rim, an open ring"""
    return stood(p.soup, 5.9, 2.9, 5.9)


@piece(800, 330, 512, 128, sources=("crown",))
def crown_cap(p):
    """the front of the king's crown for the pillars' heads, 1.9 m wide; its back plane at z 0"""
    s = p.soup
    lo, hi = s.box()
    c, m, k = (lo + hi) / 2, s.P.mean(1), colours(p, s)
    r = np.hypot(m[:, 0] - c[0], m[:, 2] - c[2])
    s = s.pick((k[:, 1] > 0.5 * k[:, 0]) & (r < 0.95) & (r > 0.55)).cut(1, lo[1] + 0.72, 1).cut(2, c[2], 1)
    lo, hi = s.box()
    return scaled(shift(s, (-(lo + hi)[0] / 2, -lo[1], -lo[2])), (1.9 / (hi - lo)[0], 1.05 / (hi - lo)[1], 1.0))


# ---------------------------------------------------------------- the walls' parts

import parts as T  # noqa: E402

# the sizes the joining rules count on
DOOR = (1.95, 3.85)  # width, height
ROD = (3.0, 1.0)  # length, diameter
BALUSTER = 1.0  # height
PILLAR = (1.42, 14.2)  # the shaft's width, the height
HAT_BOX = (2.1, 1.25)  # diameter, height
# and the way's machines (course.py)
LAMP, CUP = (0.5, 1.6), (0.5, 0.2)  # a post with its cup, the cup alone: diameter, height
STAND, COLUMN = (1.9, 6.7), (1.1, 5.0)  # a mahogany post, a gold one: diameter, height
HUB, HUB_RING = (0.8, 0.62), (1.45, 0.4)  # the head a staff turns on, a collar: diameter, height
CHEST_END, CHEST_MID = 2.0, 3.0  # a jewel chest's end and a stretch of its middle: length
CHEST_OPEN, CHEST_FLOOR, CHEST_RIM = 1.26, 6.3, 7.9  # half of the opening in its end; the heights of its floor and of its gold rim's foot (it is 8.4 high)
LID_END, LID_MID = 2.0, 3.0
ROSETTE = 1.0  # diameter
LATTICE, STRAP = (4.95, 1.3), (0.5, 2.2)  # width, height
BOLSTER = (3.6, 0.5)  # length, thickness
SCEPTER_HEAD, SCEPTER_SHAFT = 1.6, 2.0  # how far the shaft on the orb reaches from the orb's middle; the length of a stretch of the shaft
MAID = 16.5  # height
TASSEL = 1.0  # height


FLAT = dict(straight=True)


def steps(s, axis, at, to):
    """a piece-wise change of size along one axis (parts.spread): what lies between two of its planes is stretched evenly"""
    return T.spread(s, axis, list(at), list(to))


@piece(380, 90, 512, 128, **FLAT)
def door(p):
    """a cupboard's door, its knob on the right. Zero: the middle of its foot, on the cupboard's face"""
    lo, hi = p.soup.box()
    s = shift(p.soup, (-(lo + hi)[0] / 2, -lo[1], -0.12))
    return scaled(s, (DOOR[0] / (hi - lo)[0], DOOR[1] / (hi - lo)[1], 1)).cut(2, -0.15, 1)


@piece(300, 70, 512, 128, **FLAT)
def pillar(p):
    """its front half; only the shaft is stretched. Zero: the middle of its foot"""
    s = steps(p.soup, 1, (0, 0.64, 4.03, 4.5), (0, 0.95, PILLAR[1] - 0.75, PILLAR[1]))
    return scaled(s, (PILLAR[0] / 0.87, 1, 1.36)).cut(2, 0.0, 1)


@piece(160, 44, 512, 128, **FLAT)
def beam(p):
    """a stretch of the moulded beam, 3.2 m long about x = 0, 1 high and 1 deep, without its ends and its back"""
    s = p.soup.slab(0, -1.6, 1.6)
    lo, hi = s.box()
    return scaled(shift(s, (0, -lo[1], -lo[2])), (1, 1 / (hi - lo)[1], 1 / (hi - lo)[2])).cut(2, 0.03, 1)


@piece(170, 84, 256, 128, reach=0.06)
def baluster(p):
    return stood(p.soup, tall=BALUSTER)


@piece(240, 100, 256, 128, reach=0.06)
def newel(p):
    return stood(p.soup, 0.62, 1.85, 0.62)


@piece(420, 110, 512, 128, **FLAT)
def arch(p):
    """round an opening of the upper storey (5.2 m wide, its half round from 4.8 m up), a little proud of its edge. Zero: the middle of its foot"""
    spring, r = 5.2, ((0, 2.08, 2.16, 2.96, 3.04, 3.14, 4.0), (0, 2.50, 2.54, 3.12, 3.17, 3.28, 4.14))

    def bend(q):
        x, y = q[:, 0], q[:, 1] - spring
        a, b = np.arctan2(np.maximum(y, 0), x), np.interp(np.hypot(x, np.maximum(y, 0)), *r)
        return np.stack([b * np.cos(a), np.where(y > 0, 4.8 + b * np.sin(a), q[:, 1] * 4.8 / spring), q[:, 2] * 0.55], 1)

    return p.soup.moved(bend).cut(2, -0.2, 1)


@piece(900, 220, 512, 128, **FLAT)
def window(p):
    """in the same opening, without its back. Zero: the middle of its foot"""
    s = steps(p.soup, 1, (0, 4.53, 7.4), (0, 4.8, 7.42))
    return scaled(s, (2.62 / 2.87, 1, 0.42)).cut(2, -0.06, 1)


@piece(1500, 360, 1024, 256)
def curtain(p):
    """drawn to the sides, in the same opening (closed as it is: cut open, it would not become light)"""
    return scaled(steps(p.soup, 1, (0, 5.0, 7.4), (0, 4.85, 7.42)), (1.06, 1, 0.8))


@piece(500, 140, 256, 128)
def hanger(p):
    """its shoulders' foot at zero, its hook over a bar 1.55 m higher: the stem is stretched"""
    s = steps(p.soup, 1, (0, 0.55, 0.62, 1.1), (0, 0.38, 1.16, 1.60))
    return scaled(s, (1.52 / 1.82, 1, 0.9))


@piece(360, 100, 512, 128, **FLAT)
def closet(p):
    """the frame of a closet one climbs out of: 4.4 x 2.2 m clear, a thin head, hardly before the storey's face. Zero: the middle of its foot"""
    s = steps(p.soup, 1, (0, 1.97, 2.5), (0, 2.2, 2.4))
    return scaled(steps(s, 0, (-3.245, -2.57, 2.57, 3.245), (-2.55, -2.2, 2.2, 2.55)), (1, 1, 0.41)).cut(2, -0.06, 1)


# ---------------------------------------------------------------- the jewel chests and their lids: an end and a stretch of the middle

CHEST = 3.5 / 5.39  # the model is wider and longer than the game's chests


def turned(s, m):
    """turned by a matrix of whole quarter turns"""
    m = np.float32(m)
    assert np.isclose(np.linalg.det(m), 1)
    return S.Soup(s.P @ m.T, s.N @ m.T, s.UV)


def box(p, x0, x1):
    """a stretch of the chest's length, now along z (its east end toward the viewer), its heights the rules' ones, without the filling that shows as its floor"""
    k = colours(p, p.soup)
    floor = (k.min(1) > 150) & (k[:, 2] > 0.6 * k[:, 0]) & (p.soup.N.mean(1)[:, 1] > 0.5)
    s = p.soup.pick(~floor).slab(0, x0, x1)
    s = steps(s, 1, (0, 3.83, 6.97, 7.75, 8.5), (0, 4.0, CHEST_FLOOR, CHEST_RIM, 8.4))
    s = scaled(turned(s, [[0, 0, -1], [0, 1, 0], [1, 0, 0]]), (CHEST, 1, CHEST))
    out, inner = 3.5, 4.4 * CHEST
    return steps(s, 0, (-out, -inner, -1.65 * CHEST, 1.65 * CHEST, inner, out), (-out, -3.1, -CHEST_OPEN, CHEST_OPEN, 3.1, out))


@piece(900, 260, 512, 256, **FLAT)
def chest_end(p):
    """zero: the middle of its outer face's foot; it goes back to -CHEST_END"""
    s = shift(box(p, 10.69 - CHEST_END / CHEST, 11), (0, 0, -10.69 * CHEST))
    return steps(s, 2, (-CHEST_END, -1.04 * CHEST, 0), (-CHEST_END, -0.45, 0))


@piece(420, 120, 512, 128, **FLAT)
def chest_mid(p):
    """a gold strap in its middle"""
    return box(p, -CHEST_MID / 2 / CHEST, CHEST_MID / 2 / CHEST)


def dome(p):
    """the lid the right way up, its length along z, its rim on y = 0"""
    s = turned(p.soup, [[0, 0, 1], [0, -1, 0], [1, 0, 0]])
    return scaled(shift(s, (0, 2.5, 0)), (3.5 / 3.095, 2.4 / 2.5, 3.5 / 3.095))


@piece(900, 260, 512, 256)
def lid_end(p):
    s = dome(p)
    s = shift(s, (0, 0, -s.box()[1][2])).cut(2, -LID_END, 1)
    lo, hi = s.box()
    return scaled(s, (3.5 / hi[0], 2.4 / hi[1], 1))  # as high as the middle where they meet


@piece(420, 120, 512, 128)
def lid_mid(p):
    """about one of its straps: the half of it toward the lid's middle, and that half's mirror image"""
    s = shift(dome(p), (0, 0, -2.4 * 3.5 / 3.095)).slab(2, -LID_MID / 2, 0)
    k = np.float32([1, 1, -1])
    return s + S.Soup((s.P * k)[:, ::-1], (s.N * k)[:, ::-1], s.UV[:, ::-1])


for _f in ("chest_end", "chest_mid"):
    SPEC[_f]["sources"] = ("chest",)
for _f in ("lid_end", "lid_mid"):
    SPEC[_f]["sources"] = ("chest_lid",)


# ---------------------------------------------------------------- the chandeliers, the shears


@piece(700, 180, 512, 128)
def chandelier_stem(p):
    """5.2 m high, zero its foot: only the shaft is stretched"""
    return steps(p.soup, 1, (0, 1.62, 2.28, 3.0), (0, 1.62, 4.48, 5.2))


@piece(260, 80, 512, 128)
def chandelier_arm(p):
    """from the stem's axis (zero) out to x 2.36, its candle up"""
    s = scaled(turned(p.soup, np.diag([-1, 1, -1])), 0.84)
    lo, hi = s.box()
    return shift(s, (2.36 - hi[0], -0.535 * 0.84, 0))


@piece(400, 120, 512, 128)
def shear_blade(p):
    """as it lies in the right arm's frame (RoyalWardrobeRules.Shears.cs): the edge along x .03, from z -2.7 to the tip at -7.6; 1.27 m wide there, .97 here"""

    def lay(q):
        t = (q[:, 0] + 2.45) / 4.9
        wide = (0.595 - q[:, 2]) / np.interp(t, [0, 1], [1.19, 0.90])
        return np.stack([0.03 + wide * np.interp(t, [0, 1], [1.27, 0.97]), -q[:, 1] * 0.4 / 0.45, -2.7 - 4.9 * t], 1)

    return p.soup.moved(lay)


@piece(420, 120, 512, 128)
def shear_handle(p):
    """the same arm's shank and eye: from z 2.7 to 8.6; the shank beside the middle line, the eye 1.35 m from it"""

    def lay(q):
        z = q[:, 0] + 2.95 + 2.7
        t = np.clip((z - 2.7) / 3.0, 0, 1)
        return np.stack([-0.55 - 0.8 * t - q[:, 2] * np.interp(z, [2.7, 5.2], [1.0, 0.81]), (q[:, 1] - 0.45) * 0.39 / 0.45, z], 1)

    return p.soup.moved(lay)


# ---------------------------------------------------------------- small parts cut from the others


@piece(48, 20, 128, 64, sources=("chandelier_arm",))
def rod(p):
    """a round gold bar along x, 3 m long and 1 thick (its straight stretch before the bowl)"""
    s = p.soup.slab(0, 0.92, 1.12)
    lo, hi = s.box()
    return scaled(shift(s, -(lo + hi) / 2), (ROD[0], ROD[1], ROD[1]) / (hi - lo))


@piece(120, 48, 128, 64, sources=("chandelier_stem",))
def ball(p):
    """gold, 1 thick: the knob under the bowl, its lower half twice"""
    s = p.soup.cut(1, 0.145, -1)
    s = shift(s, (0, -0.145, 0))
    lo, hi = s.box()
    s = scaled(s, (1 / (hi - lo)[0], 0.5 / -lo[1], 1 / (hi - lo)[2]))
    return s + S.Soup((s.P * np.float32([1, -1, 1]))[:, ::-1], (s.N * np.float32([1, -1, 1]))[:, ::-1], s.UV[:, ::-1])


@piece(170, 70, 256, 128, sources=("baluster",), reach=0.3)
def stand(p):
    """a turned mahogany leg"""
    return stood(p.soup, STAND[0], STAND[1], STAND[0])


@piece(60, 24, 128, 64, sources=("chest",))
def strap(p):
    """a gold band, its back on z 0. Zero: its foot"""
    k = colours(p, p.soup)
    m = p.soup.P.mean(1)
    s = p.soup.pick((k[:, 2] < 0.6 * k[:, 0]) & (k[:, 1] > 0.5 * k[:, 0]) & (np.abs(m[:, 0]) < 1.2) & (m[:, 2] > 5.0)).slab(1, 4.1, 7.5)
    lo, hi = s.box()
    return scaled(shift(s, (-(lo + hi)[0] / 2, -lo[1], -lo[2])), (STRAP[0] / (hi - lo)[0], STRAP[1] / (hi - lo)[1], 1))


@piece(140, 40, 256, 64, sources=("arch",))
def ring_half(p):
    """the arch's half round about zero, 1.05 m its inner radius, without its keystone"""

    def small(q):
        a, r = np.arctan2(q[:, 1] - 5.2, q[:, 0]), np.hypot(q[:, 0], q[:, 1] - 5.2)
        r = np.interp(r, [0, 2.13, 2.96, 3.2], [0, 1.03, 1.36, 1.38])
        return np.stack([r * np.cos(a), r * np.sin(a), q[:, 2] * 0.4], 1)

    s = p.soup.cut(1, 5.7, 1).moved(small)  # from over its imposts on; the last bit is stretched down to the middle line
    a = np.arcsin(0.5 / 2.6)

    def open_(q):
        t, r = np.arctan2(q[:, 1], q[:, 0]), np.hypot(q[:, 0], q[:, 1])
        t = (t - a) / (np.pi - 2 * a) * np.pi
        return np.stack([r * np.cos(t), r * np.sin(t), q[:, 2]], 1)

    return s.moved(open_).cut(2, 0.0, 1)


# ---------------------------------------------------------------- the work


def _files(name):
    return [os.path.join(GLB, n + ".glb") for n in SPEC[name]["sources"]]


def _key(name):
    h = hashlib.sha256()
    for f in _files(name):
        h.update(open(f, "rb").read())
    h.update(inspect.getsource(MAKERS[name]).encode())
    h.update(repr(sorted(SPEC[name].items())).encode())
    for f in ("glb.py", "straight.py", "tone.py", "../../RookRampartModels/join/light.py"):
        h.update(open(os.path.join(where.HERE, f), "rb").read())
    return h.hexdigest()


def _box(pics):
    """several pictures in one, side by side in squares; (picture, normals, moves: a function of UV for each)"""
    n = int(np.ceil(np.sqrt(len(pics))))
    side = pics[0][0].shape[0]
    base, normal = np.zeros((side * n, side * n, 3), np.uint8), np.full((side * n, side * n, 3), 128, np.uint8)
    normal[..., 2] = 255
    moves = []
    for i, (b, k) in enumerate(pics):
        r, c = divmod(i, n)
        put = lambda q: q if q.shape[0] == side else np.asarray(Image.fromarray(q).resize((side, side), Image.LANCZOS))  # noqa: E731
        base[r * side : (r + 1) * side, c * side : (c + 1) * side] = put(b)
        if k is not None:
            normal[r * side : (r + 1) * side, c * side : (c + 1) * side] = put(k)
        moves.append((c / n, (n - 1 - r) / n, 1 / n))
    return base, normal, moves


def held(normals, least=0.5):
    """a normal picture without the spots that look away from their own triangle (they would be drawn black): none leans farther than `least` (its z)"""
    n = normals.astype(np.float32) / 127.5 - 1
    n /= np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-6)
    low = n[..., 2] < least
    flat = n[..., :2] / np.maximum(np.linalg.norm(n[..., :2], axis=-1, keepdims=True), 1e-6) * np.sqrt(1 - least**2)
    n[low, :2], n[low, 2] = flat[low], least
    return ((n * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8)


def make(name):
    """one piece; runs Blender's baker, so in a process of its own"""
    import light as L

    spec = SPEC[name]
    have = []
    for f in _files(name):
        p = glb.load(f)
        p.base = C.tuned(p.base, **spec.get("tune", {}))
        if spec.get("straight", False):
            p.soup = straight.straight(p.soup)
        have.append(p)
    s = MAKERS[name](*have)
    if len(have) == 1:
        base, normal = have[0].base, have[0].normal
    else:  # the maker gives a list, a soup for every source
        base, normal, moves = _box([(p.base, p.normal) for p in have])
        s = total(S.Soup(q.P, q.N, q.UV * k + np.array([u, v], np.float32)) for q, (u, v, k) in zip(s, moves))
    base, normal = Image.fromarray(base), None if normal is None else Image.fromarray(normal)
    size = float(np.ptp(s.P.reshape(-1, 3), axis=0).max())
    reach = spec.get("reach", 0.015 * size)
    d = {}
    for which in ("near", "far"):
        r = reach * (1 if which == "near" else 1.6)
        size = spec["px"] if which == "near" else spec["far_px"]
        soup, b, n = L.lighten(s, base, spec[which], size=size, reach=r, relief=normal, again=4 * r, crease=spec.get("crease", 40))
        if soup.UV.max() > 1.001:  # the packer lets its islands and the rims between them run over the edge when the picture is too small for them
            raise SystemExit("%s: its layout does not fit into %d x %d (%s)" % (name, size, size, which))
        d.update({which + "_" + k: getattr(soup, k) for k in ("P", "N", "UV")})
        d[which + "_base"] = b
        if which == "near":
            d["near_normal"] = held(n)
    if len(d["far_P"]) > 0.8 * len(d["near_P"]):  # it does not become lighter: the same once more, with a smaller picture
        d.update({"far_" + k: d["near_" + k] for k in ("P", "N", "UV")})
        d["far_base"] = np.asarray(Image.fromarray(d["near_base"]).resize((spec["far_px"],) * 2, Image.LANCZOS))
    np.savez(out("kit/" + name + ".npz"), key=_key(name), **d)
    print(
        "%-16s %7d -> %5d and %4d triangles, %.2f x %.2f x %.2f m" % (name, len(s), len(d["near_P"]), len(d["far_P"]), *np.ptp(s.P.reshape(-1, 3), axis=0)),
        flush=True,
    )


_have = {}


def part(name):
    if name not in _have:
        z = np.load(out("kit/" + name + ".npz"))
        soup = lambda k: S.Soup(z[k + "_P"], z[k + "_N"], z[k + "_UV"])  # noqa: E731
        _have[name] = Part(soup("near"), z["near_base"], z["near_normal"], soup("far"), z["far_base"])
    return _have[name]


def ready(name):
    if not all(os.path.exists(f) for f in _files(name)):
        return None
    f = out("kit/" + name + ".npz")
    return os.path.exists(f) and str(np.load(f)["key"]) == _key(name)


def main(names):
    if len(names) == 2 and names[0] == "one":
        return make(names[1])
    names = names or list(MAKERS)
    lacking = [n for n in names if ready(n) is None]
    todo = [n for n in names if ready(n) is False]
    if lacking:
        print("no model yet:", *lacking)
    running = []
    while todo or running:
        while todo and len(running) < 4:
            running.append(
                subprocess.Popen([sys.executable, os.path.abspath(__file__), "one", todo.pop(0)], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
            )
        p = running.pop(0)
        text = p.communicate()[0]
        lines = text.splitlines() if p.returncode else [line for line in text.splitlines() if "triangles" in line]
        print("\n".join(lines[-25:]), flush=True)


if __name__ == "__main__":
    main(sys.argv[1:])
