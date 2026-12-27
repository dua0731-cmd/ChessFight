"""The pieces' small pictures laid into a few big ones, so that a whole wall is one material: `cloth`, `wall`, `lanes`, `chamber`, `rails`, `things`, and for the far copies `far` (one for all
of them, without a relief). Every book has three pictures: colour; relief; what is metal (red) and how polished it is (alpha), the way Unity's Lit shader reads it, and for
the room's own shader (RoyalWardrobeLit.shader) what is velvet or wool (green) and what a stone, a pearl or glass (blue).

    python atlas.py            <work>/game/atlas/<name>.npz (the pictures, where each piece lies) and a .jpg to look at

use(piece, which) gives a piece's near or far copy with its UV in the big picture, and that picture's name.
"""

import os
import sys

import kit as K
import numpy as np
from PIL import Image
from where import out

import soup as S

#            piece: how wide its colour picture is in there
GROUPS = {
    "cloth": dict(
        mantle=1024, robe=1024, uniform=1024, coat=1024, gown=1024, tabard=1024, robe_plum=1024, cloak=1024, curtains=2048, drape=1024, linen=512, boxes=512
    ),
    "wall": dict(door=1024, pillar=1024, column=1024, chandelier=1024, newel=512, baluster=256, round_window=512, wall_light=512, candelabra=512),
    "lanes": dict(
        chest=2048, pearl_wall=1024, crown=1024, scepter=1024, linen_cart=1024, shears_foot=1024, table=1024, tiara=1024, ring=512, hatbox_post=512, hatbox_rose=512,
        hatbox_cream=256, staff=512, staff_pivot=512, earring=256, earring_post=512, trunk_wall=1024, trunk_door=512, ladder=512, hatch=512, signal_lamp=256, signal_post=256,
        shears_blade=512, shears_handle=512, small_maid=1024,
    ),
    "chamber": dict(
        maid=2048, bottle=1024, iron=1024, collar=1024, sleeve=1024, gate_frame=1024, maid_stool=1024, rail_head=512, bulb=512, board_legs=512, end_post=256, gold_button=256,
    ),
    "rails": dict(
        ride_mantle=1024, ride_robe=1024, ride_uniform=1024, ride_coat=1024, ride_plum=1024, ride_tabard=1024, ride_gown=1024, ride_cloak=1024, hanger=256,
    ),
    "things": dict(pincushion=1024, cloth_rolls=512, spool=512, button=512, mirror=512, hat=512, boots=512, mannequin=512),
}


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


def spread_out(pic, used):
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


def kinds(piece, how):
    """(metal, roughness, sheen) of a piece's picture -> metal, sheen, jewel, polish. A jewel is known by its polish (stuff.STUFF: ruby and rose glass are the smoothest);
    enamel and pearls have only a jewel's thin clear skin; gold and mirrors are none. The tiara's third number says where its rubies are, and it wears no velvet"""
    metal, rough, sheen = (how[..., k].astype(np.float32) / 255 for k in range(3))
    stone = np.interp(rough, (0, 0.105, 0.125, 0.165, 0.19, 0.21, 0.26, 1), (1, 1, 0.2, 0.2, 0.3, 0.3, 0, 0)) * np.clip((0.75 - metal) / 0.2, 0, 1)
    return (np.stack([metal, sheen * (piece != "tiara"), stone, 1 - rough], -1) * 255 + 0.5).astype(np.uint8)


def pack(name):
    far = name == "far"
    names = [n for g in GROUPS.values() for n in g] if far else list(GROUPS[name])
    names = [n for n in names if os.path.exists(out("kit/" + n + ".npz"))]
    if not names:
        return
    sizes = {n: K.SPEC[n]["far_px"] if far else GROUPS[name][n] for n in names}
    w, h, at = _laid(sizes)
    base = np.zeros((h, w, 3), np.uint8)
    normal = np.full((h // 2, w // 2, 3), (128, 128, 255), np.uint8)
    metal = np.zeros((h // 2, w // 2, 4), np.uint8)
    for n in names:
        p, s, (x, y) = K.part(n), sizes[n], at[n]
        full, how, soup = (p.far_base, p.far_how, p.far) if far else (p.near_base, p.near_how, p.near)
        used = covered(soup, full.shape[0]) & (full.max(-1) > 3)  # black: the baker did not get there
        base[y : y + s, x : x + s] = _fit(spread_out(full, used), s)
        how = _fit(spread_out(how, covered(soup, how.shape[0])), s // 2)
        cell = (slice(y // 2, (y + s) // 2), slice(x // 2, (x + s) // 2))
        metal[cell] = kinds(n, how)
        if not far:
            normal[cell] = _fit(p.near_normal, s // 2)
    cells = np.array([(at[n][0] / w, 1 - (at[n][1] + sizes[n]) / h, sizes[n] / w, sizes[n] / h) for n in names])
    np.savez(out("atlas/" + name + ".npz"), base=base, normal=normal, metal=metal, names=np.array(names), cells=cells)
    Image.fromarray(base).resize((w // 4, h // 4)).save(out("atlas/" + name + ".jpg"), quality=85)
    print("%-7s %5d x %d, %d pieces" % (name, w, h, len(names)), flush=True)


_have = {}


LIT = "_lit"  # what stands in its own candles' light (hall.lit): the same pictures, a material of its own


def behind(material):
    """the book of pictures a material shows, or None"""
    g = material[: -len(LIT)] if material.endswith(LIT) else material
    return g if g in GROUPS or g in ("far", "robe") else None


def book(name):
    """(colour, relief, metal, {piece: its cell})"""
    if name not in _have:
        z = np.load(out("atlas/" + name + ".npz"))
        _have[name] = (z["base"], z["normal"], z["metal"], dict(zip(z["names"].tolist(), z["cells"])))
    return _have[name]


def group_of(piece):
    return next((g for g, v in GROUPS.items() if piece in v), None)


def there(piece):
    g = group_of(piece)
    return bool(g) and os.path.exists(out("atlas/" + g + ".npz")) and piece in book(g)[3]


def use(piece, which):
    """(material, soup) of a piece's copy; which: near or far"""
    g = "far" if which == "far" else group_of(piece)
    x, y, w, h = book(g)[3][piece]
    s = getattr(K.part(piece), which)
    return g, S.Soup(s.P, s.N, s.UV * np.array([w, h], np.float32) + np.array([x, y], np.float32))


if __name__ == "__main__":
    for g in sys.argv[1:] or list(GROUPS) + ["far"]:
        pack(g)
