"""Where the wings' feathers part: main's eagle has them carved into one skin, and these are the borders between them, drawn on
two maps of each wing (from above and from below, 2 mm a point).

find        a few points put by eye on each carved feather of the left wing grow into its whole shape, up to the carving's steps
smooth      the borders between neighbours drawn as smooth lines
by_eye      the few borders that the search did not find
right_wing  the left wing's borders moved onto the right wing's own creases: the two are carved alike but for a centimetre or two

Writes labs_{L,R}_{top,bot}.npz: lab, which piece each point of the map is; T, B, Z, the triangle, the place in it and the height."""

import numpy as np
from scipy import ndimage as nd
from skimage.draw import line
from skimage.registration import optical_flow_tvl1
from skimage.segmentation import watershed

import work
from rast import raster

LO, HI, STEP = np.array((0.50, -1.02)), np.array((2.36, 0.30)), 0.002
SIDES = (("top", 1), ("bot", -1))
# Lines in the map's points: 1-9 the flight feathers from the leading one in, 11-15 the greater coverts, 34 a part of 14,
# 20 and more the arm with its lesser coverts.
SEEDS = {
    "top": {
        1: [(430, 168), (515, 130), (760, 36)],
        2: [(590, 212), (870, 125)],
        3: [(490, 315), (650, 300), (810, 280)],
        4: [(445, 372), (560, 390), (700, 405)],
        5: [(365, 415), (450, 465), (570, 500)],
        6: [(264, 465), (343, 526), (429, 557)],
        7: [(157, 497), (214, 552), (279, 586)],
        8: [(100, 497), (121, 543), (143, 579)],
        9: [(36, 521), (57, 586)],
        11: [(400, 236), (500, 236), (550, 222)],
        12: [(307, 300), (371, 336), (450, 336)],
        13: [(236, 326), (257, 371), (314, 421)],
        14: [(143, 366), (150, 421), (178, 455)],
        15: [(26, 400), (56, 478)],
        34: [(66, 395), (128, 457)],
        20: [(20, 230), (150, 200), (300, 90), (510, 45)],
        21: [(20, 340), (60, 350)],
        22: [(100, 310), (130, 335)],
        23: [(170, 270), (210, 320)],
        24: [(230, 230), (290, 280)],
        25: [(280, 180), (370, 220)],
        26: [(320, 150), (470, 140)],
    },
    "bot": {
        1: [(480, 135), (545, 125), (760, 40)],
        2: [(585, 210), (870, 125)],
        3: [(490, 285), (650, 275), (810, 265)],
        4: [(445, 345), (560, 390), (700, 405)],
        5: [(355, 385), (450, 455), (570, 500)],
        6: [(243, 445), (330, 515), (420, 550)],
        7: [(135, 480), (200, 535), (280, 580)],
        8: [(100, 470), (110, 530), (150, 580)],
        9: [(25, 500), (45, 580)],
        11: [(400, 193), (500, 193), (543, 214)],
        12: [(300, 271), (386, 307), (450, 314)],
        13: [(200, 312), (236, 343), (286, 393), (322, 395)],
        14: [(93, 357), (129, 414), (179, 436)],
        15: [(21, 357), (52, 452)],
        20: [(20, 230), (150, 180), (300, 90), (500, 45)],
        21: [(20, 310), (50, 325)],
        22: [(100, 290), (130, 300)],
        23: [(170, 240), (210, 285)],
        24: [(230, 200), (280, 245)],
        25: [(280, 150), (355, 185)],
        26: [(320, 120), (460, 110)],
    },
}
MORE = {
    "top": {
        12: [[(284, 322), (318, 352), (352, 374), (400, 372)]],
        13: [[(262, 322), (276, 345), (305, 370), (335, 397)], [(236, 326), (262, 322)]],
        6: [[(243, 466), (277, 507), (318, 545), (360, 560)]],
        7: [[(200, 482), (216, 478), (252, 520), (293, 548), (300, 586)], [(143, 492), (165, 530), (190, 562)]],
        8: [[(118, 494), (140, 535), (163, 566)]],
        11: [[(372, 262), (430, 285), (470, 290)]],
    },
    "bot": {
        11: [[(345, 235), (400, 258), (446, 270)]],
        12: [[(335, 243), (395, 272), (446, 288)], [(322, 246), (330, 243)]],
        13: [
            [(170, 330), (236, 307), (262, 284), (292, 262), (310, 252)],
            [(262, 284), (272, 305), (330, 352)],
            [(164, 352), (200, 395), (260, 415)],
        ],
        14: [[(143, 350), (170, 388), (196, 414)]],
        5: [[(362, 410), (405, 480), (450, 516)]],
        6: [[(343, 412), (352, 440), (384, 488), (430, 527)]],
        9: [[(20, 500), (36, 550), (57, 586)]],
        8: [[(46, 493), (72, 545), (110, 575)]],
        2: [[(560, 228), (650, 228), (735, 218), (790, 212)]],
        3: [[(500, 268), (560, 262), (650, 258), (735, 250), (790, 240)]],
        4: [[(470, 330), (560, 358), (660, 368)]],
    },
}
NEIGHBOURS = [(1, 2), (2, 3), (3, 4), (4, 5), (5, 6), (6, 7), (7, 8), (11, 12), (12, 13), (13, 14)]


def maps_of(v, f, sign):
    """One wing (as a left one) seen from above (sign 1) or below: triangle, place in it, height, and how steep the carving is."""
    wing = (v[f][:, :, 0].min(1) > 0.45) & (v[f][:, :, 2].min(1) > -0.35)
    T, B, Z = raster(v, f, LO, HI, STEP, sign, wing)
    zf = filled(Z * sign, T >= 0)
    gy, gx = np.gradient(nd.gaussian_filter(zf, 1.0), STEP)
    return dict(T=T, B=B, Z=Z, g=np.hypot(gx, gy))


def filled(a, ok):
    """The map carried on past its edge."""
    return a[tuple(nd.distance_transform_edt(~ok, return_distances=False, return_indices=True))]


def biggest_patches(lab):
    """Each piece's largest patch alone, the rest 0."""
    keep = np.zeros_like(lab)
    for k in np.unique(lab[lab > 0]):
        L, n = nd.label(lab == k)
        size = nd.sum(np.ones_like(L), L, np.arange(1, n + 1))
        keep[L == 1 + int(np.argmax(size))] = k
    return keep


def voted(lab, ok, wide):
    """Every point given to the piece that has most of its surroundings: smooth outlines."""
    ks = np.unique(lab[ok & (lab > 0)])
    w = np.maximum(nd.gaussian_filter(ok.astype(float), wide), 1e-6)
    S = np.stack([nd.gaussian_filter((ok & (lab == k)).astype(float), wide) / w for k in ks])
    return np.where(ok, ks[S.argmax(0)], 0)


def find(q, side, sign):
    """Which piece each point of a left wing's map is."""
    ok, g = q["T"] >= 0, q["g"]
    zf = filled(q["Z"] * sign, ok)
    flat = np.zeros_like(zf)
    seeds = np.zeros(ok.shape, np.int32)
    for k, pts in list(SEEDS[side].items()) + [(k, p) for k, ps in MORE[side].items() for p in ps]:
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            r, c = line(y0, x0, y1, x1)
            on = ok[r, c]
            seeds[r[on], c[on]] = k
    lab = watershed(np.clip(nd.gaussian_filter(g, 0.8), 0, 2.0), seeds, mask=ok)
    lab[lab == 34] = 14
    lab[lab >= 20] = 20
    # a step's wall goes to the piece above it, down to its foot
    lab = watershed(-zf, np.where(g > 0.42, 0, lab), mask=ok)
    lab = voted(watershed(flat, biggest_patches(lab), mask=ok), ok, 5)
    lab[(lab == 9) | (lab == 15)] = 20
    return watershed(flat, biggest_patches(lab), mask=ok)


def smooth(lab, ok, degree=3, band=26):
    lab = lab.copy()
    yy, xx = np.mgrid[: lab.shape[0], : lab.shape[1]]
    for a, b in NEIGHBOURS:
        A, B = lab == a, lab == b
        r, c = np.nonzero((nd.binary_dilation(A) & B) | (nd.binary_dilation(B) & A))
        if len(r) < 20:
            print("no border between", a, b)
            continue
        P = np.stack([c, r], 1).astype(float)
        m = P.mean(0)
        t, n = np.linalg.svd(P - m, full_matrices=False)[2]
        x, y = (P - m) @ t, (P - m) @ n
        w = np.ones(len(x))
        for _ in range(8):
            q = np.polyfit(x, y, degree, w=w)
            w = 1 / np.maximum(np.abs(np.polyval(q, x) - y), 1.5)
        X, Y = (xx - m[0]) * t[0] + (yy - m[1]) * t[1], (xx - m[0]) * n[0] + (yy - m[1]) * n[1]
        D = Y - np.polyval(q, X)
        near = (np.abs(D) < band) & (X > x.min() - 3) & (X < x.max() + 3) & (A | B)
        side = np.sign(np.mean(D[A & near])) or 1.0
        lab[near & (np.sign(D) == side)] = a
        lab[near & (np.sign(D) == -side)] = b
    return joined_up(voted(lab, ok, 3), ok)


def joined_up(lab, ok):
    """Every piece in one patch, what lies apart from it given to its surroundings."""
    keep = biggest_patches(lab)
    return np.where(ok, filled(keep, keep > 0), 0)


def by_eye(top, bot):
    """top, bot: the left wing's two maps {lab, T, ...}, changed in place."""
    yy, xx = np.mgrid[: top["lab"].shape[0], : top["lab"].shape[1]]
    across = lambda pts: np.interp(xx, [p[0] for p in pts], [p[1] for p in pts])

    def split(q, x0, x1, pts, upper, lower):
        """Between x0 and x1 the two pieces parted along pts: `upper` before it (smaller y), `lower` behind."""
        lab, edge = q["lab"], across(pts)
        m = np.isin(lab, (upper, lower)) & (xx >= x0) & (xx <= x1)
        lab[m & (yy < edge)] = upper
        lab[m & (yy >= edge)] = lower

    split(bot, 545, 785, [(545, 219), (560, 227), (593, 238.5), (633, 241), (673, 239), (713, 234), (757, 231), (785, 231)], 2, 3)
    split(bot, 330, 470, [(330, 224), (350, 233), (380, 246.7), (400, 255), (423, 265), (452, 276.7), (470, 283)], 11, 12)
    b, t = bot["lab"], top["lab"]
    b[(b == 14) & (xx > 149) & (yy < 326)] = 13
    b[(b == 8) & (xx < np.interp(yy, [486, 507, 532, 580, 600], [31, 36, 47, 79, 92]))] = 20
    b[(b == 11) & (yy > 226) & (xx > np.interp(yy, [226, 240, 257.5, 262], [551, 541, 524, 515]))] = 3
    t[(t == 1) & (xx < 487) & (yy < across([(380, 202.7), (400, 198.3), (435, 183.3), (462, 160), (480, 136.7), (487, 115)]))] = 20
    # the covert and the feather next to the body (15), behind the arm's own small coverts: they stay with the body, the arm slides over them
    t[(t == 20) & (yy > across([(0, 378), (13, 380), (40, 381), (66, 376), (89, 364), (100, 360)])) & (xx < 100)] = 15
    b[(b == 20) & (yy > across([(0, 335), (40, 339.6), (66, 334.6), (82.5, 330), (95, 326)])) & (xx < 100)] = 15
    for q in (top, bot):
        ok = q["T"] >= 0
        q["lab"] = joined_up(voted(q["lab"], ok, 2.5), ok)


def creases(q):
    """The carving alone: the skin's height without its broad form."""
    ok = q["T"] >= 0
    z = filled(q["Z"], ok)
    w = np.maximum(nd.gaussian_filter(ok.astype(float), 22), 1e-3)
    broad = nd.gaussian_filter(np.where(ok, z, 0), 22) / w
    return np.where(ok, np.clip((z - broad) / 0.035, -1, 1), -1.4), ok


def right_wing(left, right):
    """The pieces of the right wing's map (as in a mirror) from the left's."""
    a, oa = creases(left)
    b, ob = creases(right)
    a, b = nd.gaussian_filter(a, 1.5), nd.gaussian_filter(b, 1.5)
    v, u = optical_flow_tvl1(b[::2, ::2], a[::2, ::2], attachment=12, tightness=0.25, num_warp=8, num_iter=12, prefilter=False)

    def full(q):
        big = nd.gaussian_filter(np.kron(q, np.ones((2, 2)))[: b.shape[0], : b.shape[1]] * 2, 4)
        return np.pad(big, [(0, max(0, n - m)) for n, m in zip(b.shape, big.shape)], mode="edge")

    u, v = full(u), full(v)
    yy, xx = np.mgrid[: b.shape[0], : b.shape[1]].astype(float)
    lab = filled(left["lab"], left["lab"] > 0)
    ks = np.unique(lab)
    S = np.stack([nd.map_coordinates(nd.gaussian_filter((lab == k).astype(float), 2.0), [yy + v, xx + u], order=1, mode="nearest") for k in ks])
    same = nd.map_coordinates(a, [yy + v, xx + u], order=1, mode="nearest")
    print("the wings' carving differs by %.3f, moved %.3f" % (np.abs(a - b)[ob & oa].mean(), np.abs(same - b)[ob & oa].mean()))
    return np.where(ob, ks[S.argmax(0)], 0)


def main():
    d = np.load(work.at("v2.npz"))
    left = {}
    for side, sign in SIDES:
        q = left[side] = maps_of(d["v"], d["f"], sign)
        q["lab"] = smooth(find(q, side, sign), q["T"] >= 0)
    by_eye(left["top"], left["bot"])
    for side, sign in SIDES:
        np.savez(work.at(f"labs_L_{side}.npz"), **left[side])
        q = maps_of(d["v"] * np.array([-1.0, 1, 1]), d["f"][:, ::-1], sign)
        q["lab"] = right_wing(left[side], q)
        np.savez(work.at(f"labs_R_{side}.npz"), **q)


if __name__ == "__main__":
    main()
