"""The generated pieces as they come from the 3D kit (<work>/glb/<take>.glb), mended and brought to their colours: every stuff (gold, walnut, claret, fur, ...)
is found by its colour and its middle put where the concept art has it, the same on all pieces, and every spot is told how much it is a metal and how rough it is.

Frame of a piece: x to the viewer's right, y up, z toward the viewer; its zero lies in the middle of its foot. No picture is painted here.
"""

import math
import os

import glb as G
import numpy as np
import tone as C
from PIL import Image
from scipy import ndimage
from where import FLECKS, GLB

import soup as S

# ---- the stuffs: hue from, to; strength; brightness; the middle it gets (None: its own); metal, roughness, sheen. Walnut, velvet and leather are darker than what
# one reads off the concept art: there they lie in full light. In the game's light its own middles came out flat and bright (first pictures, 2026-12-26)
STUFF = {
    "gold": ((28, 52, 0.42, 1.01, 0.38, 1.01), (232, 186, 106), 0.95, 0.27, 0.0),
    "thread": ((20, 52, 0.43, 1.01, 0.55, 1.01), (226, 178, 92), 0.95, 0.27, 0.0),  # the cape's gold came out more orange; its hanger is the darker brown
    "wood": ((8, 27, 0.42, 1.01, 0.12, 0.86), (97, 58, 38), 0.0, 0.24, 0.0),
    "edge": ((4, 23, 0.36, 0.67, 0.60, 1.01), (206, 157, 92), 0.95, 0.27, 0.0),  # the strip along the chest's lid and rim, metal that came out pink: brass
    "crimson": ((336, 364, 0.55, 1.01, 0.15, 0.95), (98, 21, 33), 0.0, 0.95, 0.7),
    "claret": ((318, 352, 0.50, 1.01, 0.08, 0.80), (112, 27, 58), 0.0, 0.95, 0.8),
    "ruby": ((338, 362, 0.60, 1.01, 0.25, 1.01), None, 0.0, 0.10, 0.0),
    "cream": ((8, 60, 0.0, 0.38, 0.55, 1.01), (240, 224, 202), 0.0, 0.75, 0.2),
    "ivory": ((8, 60, 0.0, 0.38, 0.55, 1.01), (228, 194, 149), 0.0, 0.75, 0.2),  # the bishop's
    "fur": ((8, 60, 0.0, 0.38, 0.55, 1.01), (243, 223, 188), 0.0, 1.0, 0.5),
    "ink": ((205, 250, 0.25, 1.01, 0.06, 0.70), (39, 63, 100), 0.0, 0.40, 0.0),
    "enamel": ((205, 255, 0.25, 1.01, 0.05, 0.75), (54, 66, 91), 0.0, 0.14, 0.0),
    "wool": ((205, 250, 0.20, 1.01, 0.06, 0.80), (56, 68, 104), 0.0, 0.9, 0.35),
    "grey": ((0, 360, 0.0, 0.36, 0.15, 0.95), (141, 138, 144), 0.0, 0.9, 0.3),
    "rose": ((330, 364, 0.10, 0.58, 0.45, 1.01), None, 0.0, 0.08, 0.0),
    "starch": ((0, 360, 0.0, 0.13, 0.55, 1.01), (244, 212, 198), 0.0, 0.8, 0.2),  # the maid's cap and apron
    "dress": ((222, 262, 0.10, 0.60, 0.07, 0.45), (40, 46, 84), 0.0, 0.85, 0.3),
    "enamel_red": ((336, 366, 0.60, 1.01, 0.15, 1.01), (132, 18, 36), 0.0, 0.16, 0.0),  # the orbs of the scepter and the staff
    "lustre": ((0, 62, 0.0, 0.24, 0.62, 1.01), (250, 230, 216), 0.35, 0.2, 0.0),  # pearls
    "hatbox_rose": ((322, 352, 0.25, 0.80, 0.30, 0.95), (196, 96, 126), 0.0, 0.5, 0.0),
    "hatbox_blush": ((335, 372, 0.18, 0.50, 0.60, 1.01), (226, 150, 152), 0.0, 0.5, 0.0),
    "board": ((8, 60, 0.0, 0.38, 0.55, 1.01), (238, 224, 204), 0.0, 0.5, 0.0),  # cream pasteboard
    "steel": ((190, 270, 0.0, 0.35, 0.25, 1.01), (186, 191, 204), 1.0, 0.3, 0.0),
    "plum": ((285, 335, 0.25, 1.01, 0.06, 0.70), (63, 23, 49), 0.0, 0.9, 0.4),  # most of its picture is the dark lining: outside this comes to 5B2348
    "check": ((325, 362, 0.40, 1.01, 0.12, 0.85), (112, 27, 54), 0.0, 0.9, 0.4),  # the herald's claret squares
    "blush": ((325, 368, 0.14, 0.62, 0.45, 1.01), (176, 96, 104), 0.0, 0.75, 0.3),
    "chestnut": ((6, 30, 0.35, 0.90, 0.10, 0.62), (110, 63, 44), 0.0, 0.85, 0.25),
    "leather": ((336, 366, 0.50, 1.01, 0.12, 0.90), (120, 26, 45), 0.0, 0.5, 0.0),  # the trunk's
    "marble": ((8, 62, 0.0, 0.34, 0.50, 1.01), (239, 219, 200), 0.0, 0.45, 0.0),  # the gate, the end blocks
    "wax": ((8, 60, 0.0, 0.36, 0.60, 1.01), (244, 232, 210), 0.0, 0.5, 0.0),
    "roll_rose": ((335, 366, 0.20, 0.70, 0.35, 0.95), (185, 106, 116), 0.0, 0.85, 0.2),
    "thread_claret": ((322, 362, 0.40, 1.01, 0.12, 0.90), (134, 34, 56), 0.0, 0.7, 0.2),
    "mirror": ((190, 250, 0.03, 0.40, 0.45, 1.01), (176, 190, 208), 0.95, 0.06, 0.0),
    "night": ((205, 250, 0.30, 1.01, 0.05, 0.60), (28, 38, 72), 0.0, 0.12, 0.0),
    "felt": ((205, 255, 0.25, 1.01, 0.05, 0.70), (42, 49, 84), 0.0, 0.95, 0.4),
    "plume": ((8, 62, 0.0, 0.34, 0.50, 1.01), (241, 231, 218), 0.0, 0.8, 0.4),
    "boot": ((345, 385, 0.20, 0.90, 0.05, 0.55), (72, 42, 38), 0.0, 0.4, 0.0),
    "pump": ((325, 362, 0.35, 0.90, 0.45, 1.01), (216, 104, 138), 0.0, 0.4, 0.0),
    "rose_wood": ((0, 27, 0.35, 1.01, 0.08, 0.80), (71, 44, 33), 0.0, 0.24, 0.0),  # a darker walnut: the maids' stool
}
# ---- piece: its takes, its stuffs in the order they are looked for, how the rest is (metal, roughness, sheen), turn about y
PIECES = {
    "chest": (["chest_a_trellis"], ("edge", "gold", "wood", "crimson"), (0, 0.8, 0.3), 0),
    "king_robe": (["king_robe_b_pixal", "king_robe_b_trellis"], ("thread", "claret", "fur"), (0, 0.8, 0.2), 0),
    "bishop_robe": (["bishop_robe_b_trellis", "bishop_robe_b_pixal"], ("gold", "ivory"), (0, 0.8, 0.2), 0),
    "knight_uniform": (["knight_uniform_b_trellis", "knight_uniform_b_pixal"], ("gold", "wool"), (0, 0.85, 0.2), 0),
    "rook_coat": (["rook_coat_b_pixal"], ("gold", "grey"), (0, 0.85, 0.2), 0),
    "iron": (["iron_a_trellis"], ("gold", "wood", "ruby", "enamel"), (0, 0.3, 0), 0),
    "bottle": (["bottle_b_trellis"], ("gold", "ruby", "rose"), (0, 0.3, 0), -90),
    "maid": (["maid_a_trellis", "maid_a_pixal"], ("starch", "dress"), (0, 0.42, 0.1), 0),
    "pillar": (["pillar_b_trellis"], ("wood",), (0, 0.36, 0), 0),
    "newel": (["newel_b_trellis"], ("gold", "wood"), (0, 0.36, 0), 0),
    "baluster": (["baluster_b_trellis"], ("wood",), (0, 0.36, 0), 0),
    "linen": (["linen_a_trellis"], (), (0, 0.9, 0.25), 0),
    "boxes": (["boxes_b_trellis", "boxes_a_trellis"], ("gold",), (0, 0.45, 0), 0),
    "door": (["door_a_trellis"], ("gold", "ink"), (0, 0.4, 0), 0),
    "tiara": (["tiara_b_trellis"], ("gold", "ruby"), (0.9, 0.26, 0), 0),
    # the lanes of chests
    "ring": (["ring2_a_trellis"], (), (0.95, 0.27, 0), 0),
    "hatbox_cream": (["hatbox_cream2_a_trellis"], ("gold", "board"), (0, 0.5, 0), 0),
    "hatbox_rose": (["hatbox_rose_a_trellis"], ("gold", "hatbox_rose"), (0, 0.5, 0), 0),
    "hatbox_post": (["hatbox_post_a_trellis"], ("gold", "hatbox_blush"), (0, 0.5, 0), 0),
    "ladder": (["ladder2_a_trellis"], ("wood",), (0, 0.38, 0), 0),
    "earring": (["earring2_a_trellis"], ("gold", "lustre"), (0.35, 0.2, 0), 0),
    "pearl_wall": (["pearl_wall2_a_trellis"], ("gold", "lustre", "crimson"), (0, 0.8, 0), 0),
    "scepter": (["scepter2_a_trellis"], ("gold", "enamel_red"), (0.95, 0.27, 0), 0),
    "staff": (["staff2_a_trellis"], ("gold", "enamel_red"), (0.95, 0.27, 0), 0),
    "earring_post": (["earring_post2_a_trellis"], ("gold", "wood"), (0, 0.36, 0), 0),
    "crown": (["crown2_a_trellis"], ("gold", "ruby", "crimson"), (0.95, 0.27, 0), 0),
    "trunk_wall": (["trunk_wall3_a_trellis"], ("gold", "leather"), (0, 0.55, 0), 0),
    "trunk_door": (["trunk_door3_a_trellis"], ("gold", "leather"), (0, 0.55, 0), 0),
    "staff_pivot": (["staff_pivot_a_trellis"], ("gold", "enamel_red", "wood"), (0, 0.36, 0), 0),
    # the shears, the table
    "shears_blade": (["shears_blade_a_trellis"], (), (1.0, 0.3, 0), 0),
    "shears_handle": (["shears_handle_a_trellis"], (), (0.95, 0.27, 0), 0),
    "shears_foot": (["shears_foot_a_trellis"], ("gold", "wood"), (0, 0.36, 0), 0),
    "signal_post": (["signal_post2_a_trellis"], ("gold",), (0, 0.3, 0), 0),
    "table": (["table2_a_trellis"], ("wood",), (0, 0.38, 0), 0),
    # clothes
    "chancellor": (["chancellor2_a_trellis"], ("gold", "wood", "plum"), (0, 0.9, 0.3), 0),
    "herald": (["herald2_a_trellis"], ("gold", "check", "cream"), (0, 0.85, 0.3), 0),
    "queen_gown": (["queen_gown_a_trellis"], ("gold", "blush"), (0, 0.75, 0.3), 0),
    "hunt": (["hunt2_a_trellis", "hunt2_a_pixal"], ("gold", "chestnut"), (0, 0.85, 0.2), 0),
    # the terraces
    "hatch": (["hatch_a_trellis"], ("gold", "wood"), (0, 0.38, 0), 0),
    "signal_lamp": (["signal_lamp_a_trellis"], ("gold", "cream"), (0, 0.4, 0), 0),
    # the robe chamber
    "collar": (["collar2_a_trellis"], ("fur",), (0, 1.0, 0.4), 0),
    "sleeve": (["sleeve2_a_trellis", "sleeve2_a_pixal"], ("claret", "fur"), (0, 0.95, 0.4), 0),
    "gold_button": (["gold_button2_a_trellis"], (), (0.95, 0.24, 0), 0),
    "board_legs": (["board_legs2_a_trellis"], ("wood",), (0, 0.38, 0), 0),
    "end_post": (["end_post2_a_trellis"], ("marble",), (0, 0.45, 0), 0),
    "hanger": (["hanger2_a_trellis"], ("gold", "wood"), (0, 0.38, 0), 0),
    "maid_stool": (["maid_stool2_a_trellis"], ("rose_wood",), (0, 0.36, 0), 0),
    "pump": (["pump2_a_trellis"], ("gold", "pump"), (0, 0.4, 0), 0),
    "rail_head": (["rail_head2_a_trellis"], ("gold", "wood"), (0, 0.36, 0), 0),
    "gate_frame": (["gate_frame_a_trellis"], ("gold", "marble"), (0, 0.45, 0), 0),
    # what stands about
    "cloth_rolls": (["cloth_rolls_a_trellis"], ("roll_rose", "cream"), (0, 0.85, 0.2), 0),
    "pincushion": (["pincushion_a_trellis"], ("gold", "lustre", "crimson"), (0, 0.8, 0.2), 0),
    "linen_cart": (["linen_cart_a_trellis"], ("gold", "wood", "starch"), (0, 0.6, 0.1), 0),
    "spool": (["spool_a_trellis"], ("gold", "thread_claret"), (0, 0.6, 0), 0),
    "button": (["button_a_trellis"], ("thread_claret",), (0, 0.35, 0), 0),
    "mirror": (["mirror_a_trellis"], ("gold", "mirror"), (0.6, 0.2, 0), 0),
    "hat": (["hat2_a_trellis"], ("gold", "wood", "felt", "plume"), (0, 0.8, 0.2), 0),
    "boots": (["boots2_a_trellis"], ("gold", "boot"), (0, 0.4, 0), 0),
    "mannequin": (["mannequin2_a_trellis"], ("gold", "wood", "cream"), (0, 0.8, 0.1), 0),
    # the room
    "round_window": (["round_window_a_trellis"], ("night", "marble"), (0, 0.45, 0), 0),
    "chandelier": (["chandelier_a_trellis"], ("gold", "wax"), (0.95, 0.27, 0), 0),
    "wall_light": (["wall_light_a_trellis"], ("gold", "wax"), (0.95, 0.27, 0), 0),
    "candelabra": (["candelabra_a_trellis"], ("gold", "wax"), (0.95, 0.27, 0), 0),
    "curtains": (["curtains_a_trellis", "curtains_a_pixal"], ("gold", "claret"), (0, 0.9, 0.4), 0),
    "drape": (["curtains_a_trellis", "curtains_a_pixal"], ("gold",), (0, 0.9, 0.3), 0),  # the same cloth, bleached: the cream curtain of the alcoves
}
# whose own picture of what is metal is not to be believed: the whole cape is marked, walnut and pearls are; and those whose gold has its colour already
NO_METAL = set(
    "king_robe shears_foot pearl_wall staff staff_pivot mannequin hat boots maid_stool pump linen_cart candelabra round_window rail_head hanger signal_post pincushion mirror "
    "cloth_rolls gold_button spool button table trunk_wall trunk_door hatch board_legs end_post shears_blade hatbox_rose hatbox_post".split()
)
PEARLS = []
JEWEL = {  # the tiara: colour, metal, roughness, how much of the picture's own light and dark stays
    "silver": ((244, 218, 200), 0.85, 0.32, 0.45),  # not a mirror: on the red velvet a flat mirror would only be red
    "gold": ((222, 170, 74), 1.0, 0.22, 0.45),
    "pearl": ((255, 219, 203), 0.45, 0.2, 0.1),  # half a metal: that is its lustre
    "ruby": ((150, 12, 50), 0.0, 0.06, 0.2),
}


def spheres(s, r0=0.05, r1=0.2, least=0.35):
    """the pearls of a model, found by its faces' normals that meet in one point: (radius, x, y, z), the surest first"""
    Q = s.P.astype(float)
    n = np.cross(Q[:, 1] - Q[:, 0], Q[:, 2] - Q[:, 0])
    a = np.linalg.norm(n, axis=1) / 2
    n /= np.maximum(2 * a[:, None], 1e-12)
    c, found = Q.mean(1), []
    for r in np.arange(r0, r1, 0.002):
        q = c - r * n
        for off in (0, 0.5):
            _, inv = np.unique(np.floor(q / (r * 0.22) + off).astype(int), axis=0, return_inverse=True)
            inv = inv.ravel()
            w = np.bincount(inv, a) / (4 * np.pi * r * r)
            for i in np.flatnonzero(w > least):
                m = inv == i
                spread = 1 - np.linalg.norm(np.average(n[m], axis=0, weights=a[m]))
                if spread > 0.3:
                    found.append((w[i] * min(1, spread / 0.5), r, *np.average(q[m], axis=0, weights=a[m])))
    out = []
    for f in sorted(found, reverse=True):
        if all(math.dist(f[2:], o[1:]) > 0.8 * max(f[1], o[0]) for o in out):
            d = np.linalg.norm(c - f[2:], axis=1)
            out.append((float(np.average(d[abs(d - f[1]) < 0.2 * f[1]], weights=a[abs(d - f[1]) < 0.2 * f[1]])),) + f[2:])
    return out


def where(s, h, w):
    """for every texel of a picture that a triangle covers: the place on the model (nan elsewhere)"""
    out = np.full((h, w, 3), np.nan, np.float32)
    uv = np.stack([s.UV[..., 0] * w - 0.5, (1 - s.UV[..., 1]) * h - 0.5], -1).astype(np.float64)
    for (a, b, c), P in zip(uv, s.P):
        x0, y0 = np.floor(np.minimum(np.minimum(a, b), c)).astype(int) - 1
        x1, y1 = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int) + 2
        x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, w), min(y1, h)
        d = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
        if abs(d) < 1e-9 or x1 <= x0 or y1 <= y0:
            continue
        X, Y = np.meshgrid(np.arange(x0, x1), np.arange(y0, y1))
        v = ((X - a[0]) * (c[1] - a[1]) - (Y - a[1]) * (c[0] - a[0])) / d
        q = ((b[0] - a[0]) * (Y - a[1]) - (b[1] - a[1]) * (X - a[0])) / d
        e = 1.2 / max(math.sqrt(abs(d)), 1.0)  # a texel over the edge
        m = (v >= -e) & (q >= -e) & (v + q <= 1 + e)
        out[y0:y1, x0:x1][m] = ((1 - v - q)[..., None] * P[0] + v[..., None] * P[1] + q[..., None] * P[2])[m]
    return out


def on_pearls(points, pearls):
    """which of the points lie on a pearl's skin"""
    m = np.zeros(points.shape[:-1], bool)
    for r, *c in pearls:
        d = np.linalg.norm(points - np.float32(c), axis=-1) / r
        m |= (d > 0.86) & (d < 1.1)
    return m


def rounded(s, pearls):
    """the pearls as true balls: their skin came out with faint flats"""
    P, N = s.P.copy(), s.N.copy()
    for r, *c in pearls:
        v = P - np.float32(c)
        d = np.linalg.norm(v, axis=-1, keepdims=True)
        m = ((d > 0.86 * r) & (d < 1.1 * r) & (v[..., 1:2] > -0.86 * r))[..., 0]  # not where it sits on its post
        P[m] = np.float32(c) + (v / d)[m] * r
        N[m] = (v / d)[m]
    return S.Soup(P, N, s.UV)


def jewel(base, pearl, places):
    """silver, gold, pearls and rubies told apart: rubies and gold by their colour, the pearls by the places on them; a ruby is dark above and at its edge and glows below, as in the concept art"""
    seen, c = C.hsv(base), C.linear(base)
    gold = share(seen, (22, 54, 0.47, 1.01, 0.30, 1.01)) * (1 - pearl)
    ruby = share(seen, (332, 370, 0.58, 1.01, 0.10, 1.01)) * (1 - gold) * (1 - pearl)
    clean = set_in(places, gold, ruby)
    odd = (np.abs(clean[0] - gold) > 0.5) | (np.abs(clean[1] - ruby) > 0.5)  # their own light and dark is the other stuff's
    gold, ruby = clean
    w = {"silver": np.clip(1 - pearl - gold - ruby, 0, 1), "gold": gold, "ruby": ruby, "pearl": pearl.astype(np.float32)}
    out, how = np.zeros_like(c), np.zeros(base.shape, np.float32)
    for k, m in w.items():
        to, metal, rough_, keep = JEWEL[k]
        on = m > 0.8
        if on.sum() < 200:
            continue
        light = np.where(odd, 1, c.mean(2) / max(float(np.median(c.mean(2)[on & (base.max(2) > 8)])), 1e-4))
        print("   %-7s %4.1f %%" % (k, 100 * on.mean()))
        tint = np.clip(light, 0.05 if k == "ruby" else 0.6, 2.5)[..., None] ** keep * C.linear(np.array(to))
        if k == "ruby":
            x, y = places[..., 0], places[..., 1]
            tint = aglow(tint, np.nan_to_num(across(x, x[on])), np.nan_to_num(across(y, y[on])))
        out += m[..., None] * tint
        how += m[..., None] * np.float32([metal, rough_, k == "ruby"])
    return C.srgb8(out), (np.clip(how, 0, 1) * 255 + 0.5).astype(np.uint8)


def set_in(places, gold, ruby):
    """(gold, ruby) of the tiara with clean edges, by its shape: a stone ends in the furrow before its ring, the ring on the plate it stands on. By their colours alone flecks of
    the one lie in the other there, and from near the ring looks like a saw"""
    gold, ruby = gold.copy(), ruby.copy()
    for side in (1, -1):
        z = np.nan_to_num(places[..., 2] * side, nan=-1.0)
        own = places[(ruby > 0.8) & (z > 0)][:, :2]
        lo, hi = np.percentile(own, (1, 99), axis=0)
        u = np.nan_to_num((places[..., :2] - (lo + hi) / 2) / ((hi - lo) / 2), nan=9.0)
        r, way = np.hypot(u[..., 0], u[..., 1]), np.arctan2(u[..., 1], u[..., 0])
        here = (z > 0) & (r < 1.7)
        plate = np.median(z[here & (r > 1.5) & (np.abs(way + math.pi / 2) > 1)])
        top = np.percentile(z[here & (gold > 0.8) & (r > 1.1) & (r < 1.3)], 99)  # below it the foot stands farther out, which is silver
        ends = []
        for of in (here & (r > 0.9) & (r < 1.15), here & (gold > 0.8) & (r > 1.15) & (z > plate + 0.01)):
            k = np.flatnonzero(of)
            q, h, bin_ = r.flat[k], z.flat[k], ((way.flat[k] + math.pi) / math.tau * 71.999).astype(int)
            end = [np.median(q[m][h[m] <= np.percentile(h[m], 6)]) if not ends else np.percentile(q[m], 98) for m in (bin_ == b for b in range(72))]
            a = np.arange(1, 5) * ((np.arange(72) + 0.5) / 72 * math.tau - math.pi)[:, None]
            fit = np.linalg.lstsq(np.hstack([np.ones((72, 1)), np.cos(a), np.sin(a)]), np.array(end), rcond=None)[0]
            a = np.arange(1, 5) * way[here][:, None]
            ends.append(np.hstack([np.ones((len(a), 1)), np.cos(a), np.sin(a)]) @ fit)
        stone = r[here] <= ends[0]
        ruby[here], gold[here] = stone, ~stone & (r[here] < ends[1] + 0.03) & (z[here] > plate + 0.004) & (z[here] < top + 0.003)
    return gold, ruby


def across(a, own):
    """-1 .. 1 from one end of a stone to the other"""
    lo, hi = np.nanpercentile(own, (1, 99))
    return (a - lo) / (hi - lo) * 2 - 1


def aglow(tint, u, v):
    """a ruby's colour at a place on it, u across and v up it: dark above and at its edge, a glow below"""
    glow = np.clip(1.15 - np.hypot(u / 0.75, (v + 0.62) / 0.62), 0, 1) ** 1.3
    shade = (1 - 0.45 * np.clip((v + 0.1) / 0.9, 0, 1)) * (1 - 0.5 * np.clip((np.hypot(u, v) - 0.72) / 0.28, 0, 1))
    return tint * shade[..., None] + glow[..., None] * C.linear(np.array((232, 80, 100)))


# where the rubies of the other pieces are, by their colour as in STUFF: the iron's came out as brick, the bottle's rubber bulb is nearly as red as its stones
RUBIES = {"iron": (345, 374, 0.60, 1.1, 0.30, 1.1), "bottle": (343, 366, 0.80, 1.1, 0.25, 1.1), "crown": (325, 372, 0.35, 1.1, 0.25, 1.1)}


def rubies(piece, base, new, how, places):
    """every ruby of a piece painted as the tiara's, whose look dy liked so much (2026-12-26), each by its own place and size: (colour, what it is)"""
    on = share(C.hsv(base), RUBIES[piece]) * ~np.isnan(places[..., 0])
    if piece == "crown":  # not the velvet in it, which is as red: only what is set into the gold's own skin (kit.crown)
        r, y = np.nan_to_num(np.hypot(places[..., 0], places[..., 2])), np.nan_to_num(places[..., 1] * 50).astype(int)
        on *= r > np.array([np.percentile(r[y == k], 99) if (y == k).any() else 0 for k in range(y.max() + 1)])[y] - 0.05
    m = on > 0.5
    spots = places[m]
    cells = ((spots - spots.min(0)) / 0.015).astype(int)
    grid = np.zeros(cells.max(0) + 1, bool)
    grid[tuple(cells.T)] = True
    which = ndimage.label(grid, np.ones((3, 3, 3)))[0][tuple(cells.T)]
    tint, found = np.zeros(spots.shape, np.float32), 0
    for k, n in zip(*np.unique(which, return_counts=True)):
        own = which == k
        p = spots[own] - spots[own].mean(0)
        face = np.linalg.eigh(np.cov(p.T) if n > 3 else np.eye(3))[1][:, 0]  # the way the stone looks
        up = np.float32([0, 1, 0]) if abs(face[1]) < 0.85 else np.float32([0, 0, 1])
        up = up - (up @ face) * face
        u, v = p @ np.cross(up, face), p @ up
        flat = min(np.ptp(u), np.ptp(v)) < 1e-4
        tint[own] = C.linear(np.array(JEWEL["ruby"][0])) if flat else aglow(C.linear(np.array(JEWEL["ruby"][0])), across(u, u), across(v, v))
        found += n > 150
    print("   rubies   %4.1f %%, %d stones" % (100 * m.mean(), found))
    out, what = C.linear(new), how.astype(np.float32)
    out[m] += (tint - out[m]) * on[m][:, None]
    what[m] += (np.float32(JEWEL["ruby"][1:3] + (0,)) * 255 - what[m]) * on[m][:, None]
    return C.srgb8(out), (what + 0.5).astype(np.uint8)


def glass(base, new, how, places, turns):
    """the scent bottle's rose glass as in the concept art: through its upper half one sees the dark room, below the lamps' light gathers in the scent; every facet shows
    another part of the room (turns: the way each place looks), and their edges are bright"""
    y, light = np.nan_to_num(places[..., 1], nan=9.0), C.linear(base).mean(-1)
    seen = C.hsv(base)
    # all there is under the neck but the brass and the stones: the generator's own white lights on the glass too, which are no rose to the eye
    on = (y < 0.62) * (1 - share(seen, STUFF["gold"][0])) * (1 - share(seen, (335, 372, 0.58, 1.1, 0.0, 1.1)))
    deep = np.clip((y / 0.57 - 0.28) / 0.5, 0, 1)
    deep = deep * deep * (3 - 2 * deep)
    x, u, z = np.moveaxis(np.nan_to_num(turns), -1, 0)
    facet = 0.5 + 0.5 * np.sin(11.0 * x + 5.0 * u + 1.0) * np.cos(9.0 * z - 4.0 * u)
    there = ~np.isnan(places[..., 0])
    round_it = ndimage.gaussian_filter(light * there, 14) / np.maximum(ndimage.gaussian_filter(there.astype(np.float32), 14), 1e-3)
    edge = np.clip((light / np.maximum(round_it, 1e-4) - 1.10) / 0.35, 0, 1)
    colour = C.linear(np.array((246, 156, 138))) * (1 - deep[..., None]) + C.linear(np.array((118, 60, 84))) * deep[..., None]
    colour = colour * (0.65 + 0.7 * facet + 1.0 * edge)[..., None]
    even = on[..., None]  # and polished alike all over: where the generator's white lights were, the stuffs above found neither rose nor glass
    how = (how * (1 - even) + np.float32([0, 255 * STUFF["rose"][3], 0]) * even + 0.5).astype(np.uint8)
    return C.srgb8(C.linear(new) * (1 - even) + colour * even), how


def share(seen, w):
    h, s, v = seen
    a, b, s0, s1, v0, v1 = w
    mid, half = (a + b) / 2, (b - a) / 2
    off = np.abs((h - mid + 180) % 360 - 180) - half
    ramp = lambda x, e: np.clip(0.5 - x / e, 0, 1)  # noqa: E731
    m = ramp(off, 3.0) if half < 180 else 1.0
    return (m * ramp(np.maximum(s0 - s, s - s1), 0.05) * ramp(np.maximum(v0 - v, v - v1), 0.04)).astype(np.float32)


def dressed(base, stuffs, rest, shine=None):
    """(colour with every stuff's middle where STUFF has it, (metal, roughness, sheen) as bytes); shine: the model's own picture of what is metal, 0..1"""
    seen, c = C.hsv(base), C.linear(base)
    out, left = np.zeros_like(c), np.ones(base.shape[:2], np.float32)
    how = np.zeros(base.shape, np.float32)
    for k in stuffs:
        where, to, metal, rough, sheen = STUFF[k]
        w = share(seen, where)
        if k == "gold" and shine is not None:  # brass that came out brown is still metal
            w = np.maximum(w, np.clip((shine - 0.62) / 0.2, 0, 1) * share(seen, (2, 62, 0.25, 1.01, 0.25, 1.01)))
        if k == "edge":  # wood as pale as that is not metal
            w = w * np.clip((shine - 0.5) / 0.2, 0, 1)
        w = np.minimum(w, left)
        m = w > 0.7
        n = int(m.sum())
        if n < 200:
            continue
        mid = np.median(base[m][:: max(1, n // 60000)], 0)
        print("   %-8s %4.1f %%  #%02X%02X%02X" % ((k, 100 * m.mean()) + tuple(int(v) for v in mid)))
        out += w[..., None] * (c if to is None else C.linear(np.array(to)) * c / np.maximum(C.linear(mid), 1e-4))
        how += w[..., None] * np.float32([metal, rough, sheen])
        left -= w
    how += left[..., None] * np.float32(rest)
    return C.srgb8(out + left[..., None] * c), (np.clip(how, 0, 1) * 255 + 0.5).astype(np.uint8)


def bleached(base, new):
    """velvet as cream cloth: of its colour only the light and shade of the folds stay, softened; what is gold stays as it is"""
    light = C.linear(base) @ np.float32([0.3, 0.55, 0.15])
    gold = share(C.hsv(base), STUFF["gold"][0])[..., None]
    mid = np.median(light[light > 0.002])
    cream = C.linear(np.array((236, 224, 203))) * np.clip(light / mid, 0.04, 5)[..., None] ** 0.42
    return C.srgb8(cream * (1 - gold) + C.linear(new) * gold)


def rolled(base, new, places):
    """the two rolls of cloth, whose colours the kit let run into each other half way along: the front one rose, the one behind it cream"""
    light = C.linear(base).mean(-1)
    front = places[..., 2] > (np.nanmin(places[..., 2]) + np.nanmax(places[..., 2])) / 2
    for side, to in ((front, STUFF["roll_rose"][1]), (~front & ~np.isnan(places[..., 2]), STUFF["cream"][1])):
        shade = np.clip(light / np.median(light[side]), 0.1, 1.3)[side][:, None] ** 0.5
        new[side] = C.srgb8(C.linear(np.array(to)) * shade)
    return new


def rosy(base, new, places):
    """the maid's face and hands, nearer to the concept art's peach than to ivory; her two cheeks, which the generator left a pale lilac that the room's blue shade turns grey:
    the concept art's are a warm coral; and her eyes, tall ovals with a spot of light: the generator's came with a torn upper end. Both are painted by their place on the
    face, across the picture's seams"""
    seen = C.hsv(base)
    new = C.linear(new) * (1 - share(seen, (0, 70, 0.15, 0.5, 0.45, 1.01))[..., None] * np.float32([0.08, 0.36, 0.36]))
    h, s, v = seen
    lo, hi = np.nanmin(places, (0, 1)), np.nanmax(places, (0, 1))
    u = (places - lo) / (hi - lo)
    x, y, front = u[..., 0] - 0.5, u[..., 1], u[..., 2] > 0.5
    lilac = front & (y > 0.58) & (y < 0.72) & (np.abs(x) > 0.03) & (np.abs((h - 352 + 180) % 360 - 180) < 24) & (s > 0.1)
    dark = front & (y > 0.6) & (y < 0.85) & (np.abs(x) < 0.2) & (v < 0.35)

    def oval(spots, share_, grown):
        """(how far out from the middle of an oval every place lies, 1: at its edge) for the oval these spots fill"""
        (x0, x1), (y0, y1) = (np.percentile(a[spots], share_) for a in (x, y))
        mid, half = ((x0 + x1) / 2, (y0 + y1) / 2), ((x1 - x0) / 2 * grown, (y1 - y0) / 2 * grown)
        return lambda dx=0.0, dy=0.0, wide=1.0, high=1.0: np.nan_to_num(np.hypot((x - mid[0] - dx * half[0]) / (wide * half[0]), (y - mid[1] - dy * half[1]) / (high * half[1])), nan=9.0)

    cheeks = [oval(lilac & (x * side > 0), (3, 97), 1.14) for side in (-1, 1)]
    eyes = [oval(dark & (x * side > 0.02), (1.5, 98.5), 1.0) for side in (-1, 1)]
    # the skin's own colour round the eyes, smoothly carried on under them
    near_by = front & (np.min([e(wide=1.5, high=1.4) for e in eyes], 0) > 1) & (np.min([e(wide=3.0, high=2.0) for e in eyes], 0) < 1) & (np.min([c(wide=1.2, high=1.2) for c in cheeks], 0) > 1)
    form = lambda k: np.stack([np.ones(k.sum()), x[k], y[k], x[k] ** 2, y[k] ** 2], 1)  # noqa: E731
    fit = np.linalg.lstsq(form(near_by), new[near_by], rcond=None)[0]

    def paint(e, soft, to):
        on = np.clip((1 - e) / soft + 0.5, 0, 1) * front
        k = on > 0
        new[k] += (to(k) - new[k]) * on[k][:, None]

    plain = lambda *c: lambda k: C.linear(np.array(c))  # noqa: E731
    for e in eyes:
        paint(e(wide=1.4, high=1.28), 0.15, lambda k: form(k) @ fit)
    for c in cheeks:
        paint(c(), 0.22, plain(234, 112, 104))
    for e in eyes:
        paint(e(), 0.07, plain(22, 21, 33))
        paint(e(0.16, 0.52, 0.3, 0.17), 0.3, plain(255, 250, 244))
    return C.srgb8(new.clip(0, 1))


def turned(s, deg):
    if not deg:
        return s
    a = math.radians(deg)
    r = np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]], np.float32)
    return S.Soup(s.P @ r.T, s.N @ r.T, s.UV)


def at(base, uv):
    """the picture's colours at these places (v counts upwards, the picture's rows downwards)"""
    h, w = base.shape[:2]
    return base[np.clip(((1 - uv[..., 1]) * h).astype(int), 0, h - 1), np.clip((uv[..., 0] * w).astype(int), 0, w - 1)]


def upright(n):
    """a baked normal picture with its inverted stretches turned over: where the full model's skin faced the wrong way (Pixal3D's cloth) the kit baked the exact opposite, which looks black"""
    if n is None:
        return None
    v = n.astype(np.float32) / 127.5 - 1
    bad = v[..., 2] < 0
    if bad.mean() < 1e-4:
        return n
    print("   normals turned over on %.1f %% of the picture" % (100 * bad.mean()))
    v[bad] *= -1
    return np.clip((v + 1) * 127.5 + 0.5, 0, 255).astype(np.uint8)


def patched(s, base):
    """holes in the generated skin closed: each gets the colour that lies most often round it"""
    import bpy  # noqa: F401  (brings bmesh with it)

    import bmesh

    P = s.P.reshape(-1, 3)
    size = np.ptp(P, axis=0).max()
    key, inv = np.unique(np.round(P / size * 2e4).astype(np.int64), axis=0, return_inverse=True)
    spot = np.zeros((len(key), 3), np.float32)
    spot[inv] = P
    bm = bmesh.new()
    vs = [bm.verts.new(v) for v in spot.tolist()]
    uv_of = {}
    for t, tri in enumerate(inv.reshape(-1, 3).tolist()):
        if len(set(tri)) < 3:
            continue
        try:
            bm.faces.new([vs[i] for i in tri])
        except ValueError:
            continue
        for c, i in enumerate(tri):
            uv_of.setdefault(i, s.UV[t, c])
    bm.verts.index_update()
    rim = [e for e in bm.edges if len(e.link_faces) == 1]
    old = set(bm.faces)
    made = bmesh.ops.holes_fill(bm, edges=rim, sides=400)["faces"]
    new = [f for f in made if f not in old and f.calc_area() > 2e-6 * size * size]
    if not new:
        bm.free()
        return s
    area = sum(f.calc_area() for f in new) / size ** 2
    print("   %d holes closed, %.4f of its size squared" % (len(new), area))
    Q, N, U = [], [], []
    mid = P.mean(0)
    for f in new:
        ids = [v.index for v in f.verts]
        uv = np.array([uv_of[i] for i in ids])
        px = at(base, uv).astype(float)
        u = uv[np.abs(px - np.median(px, 0)).sum(1).argmin()]
        n = sum((e.normal for v in f.verts for e in v.link_faces if e in old), f.normal * 0)
        n = f.normal if f.normal.dot(n) >= 0 else -f.normal
        for tri in f_tris(f):
            q = np.array([v.co[:] for v in tri], np.float32)
            if np.dot(np.cross(q[1] - q[0], q[2] - q[0]), n) < 0:
                q = q[::-1]
            Q.append(q)
            N.append(np.repeat(np.float32(n[:])[None], 3, 0))
            U.append(np.repeat(np.float32(u)[None], 3, 0))
    bm.free()
    return S.Soup(np.concatenate([s.P, np.array(Q)]), np.concatenate([s.N, np.array(N)]), np.concatenate([s.UV, np.array(U)]))


def f_tris(f):
    from mathutils.geometry import tessellate_polygon

    v = list(f.verts)
    return [[v[i] for i in t] for t in tessellate_polygon([[c.co for c in v]])]


def plank(s, x0, x1, y0, y1, z, back=0.03):
    """a notch in a straight foot filled: a flush board from x0 to x1, its colour from the foot beside it (all in the generated model's own metres)"""
    c, n = s.P.mean(1), s.N.mean(1)
    side = (np.abs(c[:, 1] - (y0 + y1) / 2) < (y1 - y0) / 2) & (np.abs(c[:, 2] - z) < 0.02) & (n[:, 2] > 0.7) & ((c[:, 0] < x0) | (c[:, 0] > x1)) & (np.abs(c[:, 0] - (x0 + x1) / 2) < 3 * (x1 - x0))
    u = np.median(s.UV[side].mean(1), 0) if not side.any() else s.UV[np.flatnonzero(side)[np.abs(c[side][:, 1] - (y0 + y1) / 2).argmin()]].mean(0)
    f = [[(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], [(x0, y1, z), (x1, y1, z), (x1, y1, z - back), (x0, y1, z - back)]]
    P, N = [], []
    for q, m in zip(np.array(f, np.float32), np.float32([[0, 0, 1], [0, 1, 0]])):
        P += [q[[0, 1, 2]], q[[0, 2, 3]]]
        N += [np.repeat(m[None], 3, 0)] * 2
    P, N = np.array(P), np.array(N)
    return S.Soup(np.concatenate([s.P, P]), np.concatenate([s.N, N]), np.concatenate([s.UV, np.broadcast_to(np.float32(u), (len(P), 3, 2))]))


def squared(s):
    """a flat board that kept some of its picture's perspective: its sides made upright again"""
    q = s.P.reshape(-1, 3)
    lo, hi = q[:, 1].min(), q[:, 1].max()
    y = np.linspace(lo, hi, 25)
    a, b = [], []
    for v in y:
        x = q[np.abs(q[:, 1] - v) < 0.04 * (hi - lo), 0]
        a.append(x.min())
        b.append(x.max())
    ka, kb = np.polyfit(y[2:-2], a[2:-2], 1), np.polyfit(y[2:-2], b[2:-2], 1)
    l, r = np.polyval(ka, s.P[..., 1]), np.polyval(kb, s.P[..., 1])
    w = np.median(np.array(b) - a)
    P = s.P.copy()
    P[..., 0] = (s.P[..., 0] - (l + r) / 2) / (r - l) * w
    print("   sides made upright: %.3f wide below, %.3f above" % (np.polyval(kb, lo) - np.polyval(ka, lo), np.polyval(kb, hi) - np.polyval(ka, hi)))
    return S.Soup(P, s.N, s.UV)


def sill(s):
    """the tiara: a low step under the ruby's setting, before and behind, in the narrow gap that stayed dark between it and the foot"""
    q = s.P.mean(1)
    n = np.cross(s.P[:, 1] - s.P[:, 0], s.P[:, 2] - s.P[:, 0])
    flat = np.where((abs(q[:, 0]) > 0.25) & (abs(q[:, 0]) < 0.6) & (q[:, 1] > 0.2) & (q[:, 1] < 0.45), n[:, 2], 0)
    uv = s.UV[int(flat.argmax())].mean(0)  # plain silver
    P = []
    for side in (1, -1):
        a, b, h, z0, z1 = 0.135, 0.105, (0.13, 0.166), 0.085, (0.15, 0.118)
        c = [np.array(v) * (1, 1, side) for v in ((-a, h[0], z1[0]), (a, h[0], z1[0]), (b, h[1], z1[1]), (-b, h[1], z1[1]), (-a, h[0], z0), (a, h[0], z0), (b, h[1], z0), (-b, h[1], z0))]
        for i, j, k, l in ((0, 1, 2, 3), (3, 2, 6, 7), (1, 5, 6, 2), (4, 0, 3, 7)):
            P += [(c[i], c[j], c[k]), (c[i], c[k], c[l])] if side > 0 else [(c[k], c[j], c[i]), (c[l], c[k], c[i])]
    P = np.float32(P)
    N = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
    N = np.repeat((N / np.linalg.norm(N, axis=1, keepdims=True))[:, None], 3, 1)
    return s + S.Soup(P, N.astype(np.float32), np.broadcast_to(uv, (len(P), 3, 2)).astype(np.float32).copy())


def level(s):
    """a round thing that came out leaning, set upright: the lowest points round its rim lie in one plane"""
    v = s.P.reshape(-1, 3).astype(float)
    x, z = v[:, 0] - (v[:, 0].min() + v[:, 0].max()) / 2, v[:, 2] - (v[:, 2].min() + v[:, 2].max()) / 2
    rim, way = np.hypot(x, z) > 0.9 * np.hypot(x, z).max(), ((np.arctan2(z, x) + math.pi) / math.tau * 35.99).astype(int)
    low = np.array([np.flatnonzero(rim & (way == k))[np.argmin(v[rim & (way == k), 1])] for k in range(36) if (rim & (way == k)).any()])
    a, b, _ = np.linalg.lstsq(np.stack([x[low], z[low], np.ones(len(low))], 1), v[low, 1], rcond=None)[0]
    up = np.array([-a, 1, -b]) / math.sqrt(a * a + b * b + 1)
    side = np.cross(up, (0, 0, 1.0))
    side /= np.linalg.norm(side)
    turn = np.stack([side, up, np.cross(side, up)]).astype(np.float32)
    return S.Soup(s.P @ turn.T, s.N @ turn.T, s.UV)


MEND = {"tiara_b_trellis": sill, "pincushion_a_trellis": level, "chest_a_trellis": lambda s: plank(s, -0.77, -0.32, 0.0, 0.0475, 0.5068), "door_a_trellis": squared}


def picture(path, which="metallicRoughnessTexture"):
    """the metal and roughness picture inside a generated model file"""
    import io
    import json
    import struct

    b = open(path, "rb").read()
    n = struct.unpack("<I", b[12:16])[0]
    j = json.loads(b[20 : 20 + n])
    data = b[20 + n + 8 :]
    k = j["materials"][0]["pbrMetallicRoughness"].get(which)
    if not k:
        return None
    v = j["bufferViews"][j["images"][j["textures"][k["index"]]["source"]]["bufferView"]]
    a = v.get("byteOffset", 0)
    return np.array(Image.open(io.BytesIO(data[a : a + v["byteLength"]])).convert("RGB"))


def take(name):
    """the file of a piece: the first of its takes that is there"""
    return next((f for f in PIECES[name][0] if os.path.exists(os.path.join(GLB, f + ".glb"))), None)


class Piece:
    """soup; base (colour), normal (OpenGL, tangent space), how (metal, roughness, glow): pictures as bytes"""

    def __init__(self, soup, base, normal, how):
        self.soup, self.base, self.normal, self.how = soup, base, normal, how


def raw(name):
    """a piece mended and in its colours, turned to the viewer, its foot's middle at zero; None when it is not made yet"""
    f = take(name)
    if f is None:
        return None
    path = os.path.join(GLB, f + ".glb")
    p = G.load(path)
    a = picture(path)
    metal = None
    if a is not None and name not in NO_METAL:
        metal = np.array(Image.fromarray(a[..., 2]).resize(p.base.shape[1::-1], Image.BILINEAR)).astype(np.float32) / 255
    base, normal, tri = p.base, p.normal, None
    if os.path.exists(os.path.join(FLECKS, f + ".npz")):  # places of the picture painted over by hand: a few pale flecks on the cape above its fur hem
        k = np.load(os.path.join(FLECKS, f + ".npz"))
        base = base.copy()
        base[np.unpackbits(k["m"]).reshape(k["shape"]).astype(bool)] = k["mid"]
        if "tri" in k:  # and triangles of the outer skin that took the lining's colour: each looks at one good spot
            tri, spot = k["tri"], k["uv"]
    _, stuffs, rest, turn = PIECES[name]
    pearls = spheres(p.soup) if name == "tiara" else []
    s = p.soup
    if tri is not None:
        s = S.Soup(s.P, s.N, s.UV.copy())
        s.UV[tri] = spot
    if pearls:
        places = where(s, *base.shape[:2])
        normal = normal.copy()
        normal[on_pearls(where(s, *normal.shape[:2]), pearls)] = (128, 128, 255)
        s = rounded(s, pearls)
        new, how = jewel(base, on_pearls(places, pearls), places)
    else:
        new, how = dressed(base, stuffs, rest, metal)
    if name in RUBIES:
        new, how = rubies(name, base, new, how, where(s, *base.shape[:2]))
    if name == "bottle":
        face = np.cross(s.P[:, 1] - s.P[:, 0], s.P[:, 2] - s.P[:, 0])
        face = np.repeat((face / np.maximum(np.linalg.norm(face, axis=-1, keepdims=True), 1e-12))[:, None], 3, 1)
        new, how = glass(base, new, how, where(s, *base.shape[:2]), where(S.Soup(face, s.N, s.UV), *base.shape[:2]))
    if name == "drape":
        new = bleached(base, new)
    if name == "maid":
        new = rosy(base, new, where(s, *base.shape[:2]))
    if name == "cloth_rolls":
        new = rolled(base, new, where(s, *base.shape[:2]))
    s = turned(MEND.get(f, lambda q: q)(s), turn)
    s = patched(s, base)
    lo, hi = s.box()
    s = S.Soup(s.P - np.float32([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2]), s.N, s.UV)
    print("%s: %s, %d triangles, picture %d, size %.2f x %.2f x %.2f" % ((name, f, len(s.P), base.shape[0]) + tuple(hi - lo)))
    PEARLS[:] = [(r, x - (lo[0] + hi[0]) / 2, y - lo[1], z - (lo[2] + hi[2]) / 2) for r, x, y, z in pearls] or PEARLS
    return Piece(s, new, upright(normal), how)
