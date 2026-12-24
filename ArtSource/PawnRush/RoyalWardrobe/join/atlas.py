"""The pieces' small pictures laid into a few big ones, so that a whole wall is one material: `cloth`, `wall`, `things`, and for the far copies `far` (one
picture for all of them, without normals).

    python atlas.py            <work>/out/atlas/<name>.npz (picture, normals, where each piece lies) and a .jpg to look at

use(piece, which) gives a piece's near or far copy with its UV in the big picture, and that picture's name.
"""

import os
import sys

import kit as K
import numpy as np
import tone as C
from PIL import Image
from where import out

import soup as S

#            piece: how wide its picture is in there
GROUPS = {
    "cloth": dict(
        gown=1024, robe=1024, uniform=1024, coat=1024, mantle=1024, curtain=1024, cape=512, ball_gown=512, crown=512, mitre=512, pearl_crown=512, hat_box=512
    ),
    "wall": dict(crown_cap=512, door=512, pillar=512, beam=512, window=512, arch=512, closet=512, baluster=256, newel=256, stand=256, ring_half=256),
    "things": dict(
        great_crown=1024,
        chest_end=512,
        chest_mid=512,
        lid_end=512,
        lid_mid=512,
        chandelier_stem=512,
        chandelier_arm=512,
        shear_blade=512,
        shear_handle=512,
        hanger=256,
        rod=128,
        ball=128,
        strap=128,
    ),
}
FAR = 256  # every far copy's picture, unless the maker's far_px is smaller


def _laid(sizes):
    """squares (powers of two wide) into a square as small as it goes or half of one: (width, height, {name: (x, y)}); along a Z-shaped curve"""
    names = sorted(sizes, key=lambda n: (-sizes[n], n))
    unit = min(sizes.values())
    total = sum((sizes[n] // unit) ** 2 for n in names)
    side = 1
    while side * side < total:
        side *= 2
    at, k = {}, 0
    for n in names:  # the biggest first, so that every square starts at a multiple of its own size on the curve
        x = sum(((k >> (2 * i)) & 1) << i for i in range(16))
        y = sum(((k >> (2 * i + 1)) & 1) << i for i in range(16))
        at[n] = (x * unit, y * unit)
        k += (sizes[n] // unit) ** 2
    half = max(at[n][1] + sizes[n] for n in names) <= side * unit // 2
    return side * unit, side * unit // (2 if half else 1), at


def _fit(pic, size):
    return pic if pic.shape[0] == size else np.asarray(Image.fromarray(pic).resize((size, size), Image.LANCZOS))


def spread_out(pic, used, times=6):
    """fills what no triangle uses with the colours beside it, so that the small copies of the picture (mips) do not mix in black"""
    c, w = pic.astype(np.float32) * used[..., None], used.astype(np.float32)
    levels = [(c, w)]
    while min(levels[-1][1].shape) > 1:
        c, w = levels[-1]
        c2 = (c[::2, ::2] + c[1::2, ::2] + c[::2, 1::2] + c[1::2, 1::2]) / 4
        w2 = (w[::2, ::2] + w[1::2, ::2] + w[::2, 1::2] + w[1::2, 1::2]) / 4
        levels.append((c2, w2))
    fill = levels[-1][0] / np.maximum(levels[-1][1], 1e-6)[..., None]
    for c, w in reversed(levels[:-1]):
        up = np.repeat(np.repeat(fill, 2, 0), 2, 1)
        k = np.clip(w * 4, 0, 1)[..., None]
        fill = c / np.maximum(w, 1e-6)[..., None] * k + up * (1 - k)
    return np.where(used[..., None], pic, (fill + 0.5).clip(0, 255).astype(np.uint8))


def covered(soup, size):
    """which texels of a picture (size x size) the triangles of a soup use, and a rim of three round them"""
    from PIL import ImageDraw, ImageFilter

    im = Image.new("L", (size, size))
    d = ImageDraw.Draw(im)
    for t in np.stack([soup.UV[..., 0] * size, (1 - soup.UV[..., 1]) * size], -1).reshape(-1, 6):
        d.polygon(t.tolist(), fill=255)
    return np.asarray(im.filter(ImageFilter.MaxFilter(7))) > 0


def pack(name):
    far = name == "far"
    names = [n for g in GROUPS.values() for n in g] if far else list(GROUPS[name])
    names = [n for n in names if os.path.exists(out("kit/" + n + ".npz"))]
    if not names:
        return
    sizes = {n: min(FAR, K.SPEC[n]["far_px"]) if far else GROUPS[name][n] for n in names}
    w, h, at = _laid(sizes)
    base = np.zeros((h, w, 4), np.uint8)
    normal = np.full((h // 2, w // 2, 3), (128, 128, 255), np.uint8)
    for n in names:
        p, s, (x, y) = K.part(n), sizes[n], at[n]
        full = p.far_base if far else p.near_base
        pic = spread_out(full, covered(p.far if far else p.near, full.shape[0]) & (full.max(-1) > 3))  # black: the baker did not get there
        pic = _fit(pic, s)
        base[y : y + s, x : x + s] = np.dstack([pic, C.gloss(pic)])
        if not far:
            normal[y // 2 : (y + s) // 2, x // 2 : (x + s) // 2] = _fit(p.near_normal, s // 2)
    cells = np.array([(at[n][0] / w, 1 - (at[n][1] + sizes[n]) / h, sizes[n] / w, sizes[n] / h) for n in names])
    np.savez(out("atlas/" + name + ".npz"), base=base, normal=normal, names=np.array(names), cells=cells)
    Image.fromarray(base[..., :3]).resize((w // 4, h // 4)).save(out("atlas/" + name + ".jpg"), quality=85)
    print("%-7s %5d x %d, %d pieces" % (name, w, h, len(names)), flush=True)


_have = {}


def book(name):
    if name not in _have:
        z = np.load(out("atlas/" + name + ".npz"))
        _have[name] = (z["base"], z["normal"], dict(zip(z["names"].tolist(), z["cells"])))
    return _have[name]


def group_of(piece):
    return next(g for g, v in GROUPS.items() if piece in v)


def use(piece, which):
    """(material, soup) of a piece's copy; which: near or far"""
    g = "far" if which == "far" else group_of(piece)
    x, y, w, h = book(g)[2][piece]
    s = getattr(K.part(piece), which)
    return g, S.Soup(s.P, s.N, s.UV * np.array([w, h], np.float32) + np.array([x, y], np.float32))


if __name__ == "__main__":
    for g in sys.argv[1:] or list(GROUPS) + ["far"]:
        pack(g)
