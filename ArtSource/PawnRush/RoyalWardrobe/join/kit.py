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


@piece(2200, 600)
def mantle(p):
    """the king's: without the stand it was generated on (the foot and the pole under the hem)"""
    s = p.soup
    lo, hi = s.box()
    c, m = (lo + hi) / 2, s.P.mean(1)
    r, h = np.hypot(m[:, 0] - c[0], m[:, 2] - c[2]), m[:, 1] - lo[1]
    dark = colours(p, s).max(1) < 75
    return hung(p, 3.95, 0.72, 0.62, s.pick(~((h < 0.42) | (dark & (h < 1.02) & (r < 0.75)))))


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
PILLAR = (1.36, 14.2)  # the shaft's width, the height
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
CAB = dict(sources=("wardrobe",), straight=True)


def slab(s, x=None, y=None, z=None):
    for axis, r in enumerate((x, y, z)):
        if r is not None:
            s = s.slab(axis, *r)
    return s


def doubled(s, at, left=True):
    """one half of a symmetrical piece and its mirror image, about x = at; zero there"""
    h = shift(s, (-at, 0, 0)).cut(0, 0, -1 if left else 1)
    return h + h.mirrored()


@piece(420, 90, 512, 128, **CAB)
def door(p):
    """a cupboard's door with its share of the frame, 1.95 x 3.85 m. Zero: the middle of its foot, on the cupboard's face"""
    s = slab(p.soup, x=(-0.1, 2.17), y=(0.95, 4.7), z=(-0.2, 9))
    lo, hi = s.box()
    s = shift(s, (-1.035, -lo[1], 0))
    s = scaled(s, (1.95 / 2.27, 3.85 / (hi - lo)[1], 1))
    return shift(T.spread(s, 2, [-0.2, 1.5, 2.4], [-1.0, 0, 0.3]).cut(2, -0.15, 1), (0, 0, 0))


@piece(420, 90, 512, 128, **CAB)
def pillar(p):
    s = doubled(slab(p.soup, x=(-6.6, -4.93), y=(-1, 13.05), z=(-1.7, 9)), -5.68)
    s = T.spread(s, 1, [0, 1.2, 4.4, 5.4, 12.3, 13.1], [0, 1.15, 4.6, 5.55, 13.4, 14.2])
    return T.spread(s, 2, [-1.7, 1.4, 2.3], [-1.5, -0.5, 0.33])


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
        d.update({which + "_" + k: getattr(soup, k) for k in ("P", "N", "UV")})
        d[which + "_base"] = b
        if which == "near":
            d["near_normal"] = held(n)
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
