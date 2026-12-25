# R1178: the court at the end of 1-1 the royal water garden: "성문 앞 물의 정원", the water garden before the palace gate.
#   python c11_garden.py
#
# The way out of the garden's gate goes on onto a terrace in the water, the palace over it. On both sides the terrace ends in
# an arcade grown with roses, beyond it the garden's lake runs along to the palace's foot: gondolas at their painted poles,
# cypresses, trees, and the garden's castle wall going on to the palace's corner towers.
import math

import numpy as np

import court_kit as K
import palace_front as P
from court_kit import Frame, Hole, facing

COURT = "C11_Garden"
GC = "PawnRushGardenConcept/Materials/"
MODEL = "PawnRushCourts/%s/%s" % (COURT, COURT)
STYLE = P.Style(wall="GC | castle stone", trim="GC | gate stone", plinth="GC | gate moss", band="GC | gate gold", accent="GC | rose stone", roof="GC | gate blue",
                ridge="GC | gate gold", gold="GC | gate gold", wood="GC | c walnut", iron="GC | c iron", glass="GC | gate blue dark", dark="GC | arch shade",
                course=.92, block=1.5, r=.075, depth=.07, jitter=.02, puff=.3, tiles=7, lip=.05,
                field="GC | cream stone pale", cloth="GC | royal blue", candle="GC | bird cream", runner=("GC | royal blue", "GC | gold"), apron="GC | cream stone warm")
LEAF = ["GC | leaf", "GC | leaf dark", "GC | leaf light"]
CYPRESS = ["GC | cypress", "GC | cypress light", "GC | cypress sun"]
FLOWERS = ["GC | flower pink", "GC | flower white", "GC | flower coral"]
HEART = "GC | flower heart"
LAWN, WATER, BED = -2.8, -3.35, -5.0            # the garden's own lawn (0), lake (-.55) and floor, from the exit's floor (2.8)
IN, OUT = 23.35, 32.6                            # the lake's two banks beside the court
OUTER = 42.4                                     # the corner towers


def arcade(q, side):
    """The terrace's edge: piers and round arches with a railing between them, roses on the piers. The mini-game's wall body
    stands in its plane."""
    s = STYLE
    inner, outer = facing("w" if side > 0 else "e", side * 22.09), facing("e" if side > 0 else "w", side * 22.78)
    base, top, first, step, n = .62, 5.6, .42, 3.86, 7
    piers = [first + step * i for i in range(n)]
    holes = [Hole((piers[i] + piers[i + 1]) / 2, 1.42, base, 3.35) for i in range(n - 1)]
    for F in (inner, outer):
        q.ashlar(F, 0., 24.2, base, top, s.wall, course=.83, block=1.2, depth=.06, r=.06, jitter=.015, holes=holes, puff=.3)
    for h in holes:
        q.arch(inner, h, .42, s.trim, n=9, front=.12, reveal=.72, r=.055, course=.68, key=.06, jamb=False)
        q.arch(outer, h, .42, s.trim, n=9, front=.12, reveal=0., r=.055, course=.68, key=.06, jamb=False)
        # the piers' cheeks in the opening
        for way, z in (("n", h.u - h.half), ("s", h.u + h.half)):
            q.panel(facing(way, z), *sorted((side * 22.08, side * 22.79)), base - .02, h.spring + .02, s.wall)
        # the railing in it
        x0, x1 = sorted((side * 22.2, side * 22.66))
        q.box(x0, x1, base - .02, base + .14, h.u - 1.5, h.u + 1.5, s.trim, .03, skip="dbf")
        q.box(x0 - .05, x1 + .05, base + .82, base + .98, h.u - 1.5, h.u + 1.5, s.trim, .035, skip="bf")
        for j in range(7):
            z = h.u - 1.42 + 2.84 * (j + .5) / 7
            q.lathe(side * 22.43, z, [(.08, 0), (.08, .05), (.05, .09), (.072, .16), (.095, .27), (.088, .37), (.055, .5), (.05, .57), (.08, .62), (.08, .7)] if not q.low else [(.08, 0), (.09, .27), (.05, .55), (.08, .7)],
                    s.trim, y=base + .12, n=8, crease=60)
    # the foot, down to the moat a drawbridge court has across it, and the wall into the lake
    q.box(*sorted((side * 22.03, side * 22.84)), -1.3, base - .22, 0., 24.2, s.plinth, .06, skip="dbf", moss=.3)
    q.box(*sorted((side * 21.99, side * 22.9)), base - .24, base, 0., 24.2, s.band, .05, skip="bf")
    G = facing("e" if side > 0 else "w", side * 22.86)
    q.ashlar(G, -.4, 24.6, BED, -.1, s.wall, course=.82, block=1.4, depth=.06, r=.06, moss=.35, puff=.3)
    q.box(*sorted((side * 22.8, side * 23.06)), -.42, -.08, -.4, 24.6, s.trim, .05, skip="bf")
    for i, z in enumerate(piers):
        for F in (inner, outer):
            q.cbox(F, z - .52, z + .52, 3.05, 3.42, -.1, .17, s.trim, .045, skip="b")
            q.cbox(F, z - .34, z + .34, base, 3.05, -.1, .1, s.trim, .05, skip="bdt")
            for e in (-1, 1):
                q.panel(F, *sorted((z + e * .32, z + e * .512)), base, 3.1, s.wall)     # the piers are too narrow for a stone beside it
            q.cbox(F, z - .44, z + .44, base - .02, base + .34, -.1, .15, s.trim, .045, skip="bd")
    # the cornice and what stands on it
    p = [(0, 0), (.1, .04), (.2, .2), (.28, .28), (.28, .46), (.18, .52)]
    q.mould([(side * 22.09, 0.), (side * 22.09, 24.2)], p, s.trim, y=top - .02, side=-side)
    q.mould([(side * 22.78, 0.), (side * 22.78, 24.2)], p, s.trim, y=top - .02, side=side)
    q.panel(facing("up", top + .5), min(side * 21.9, side * 22.97), max(side * 21.9, side * 22.97), 0., 24.2, s.trim)
    x = side * 22.43
    for i, z in enumerate(piers):
        y = top + .48
        if i % 2 == 0:
            q.lathe(x, z, [(.26, 0), (.26, .1), (.13, .18), (.13, .3), (.34, .52), (.5, .78), (.54, .92), (.46, .94), (.4, .84)], s.trim, y=y, n=14)
            q.shrub(x, y + .86, z, .5, .42, .5, LEAF, seed=60 + i, puff=.3, base=.1)
            rng = np.random.default_rng(80 + i)
            for k in range(0 if q.low else 9):
                a, b = rng.random() * 6.28, .3 + rng.random() * 1.1
                d = np.array([math.cos(a) * math.cos(b), math.sin(b), math.sin(a) * math.cos(b)])
                q.flower(np.array([x, y + .86, z]) + d * (.52, .44, .52), d, .17, FLOWERS[k % 3], HEART, seed=k)
        else:
            q.lathe(x, z, [(.2, 0), (.2, .08), (.1, .16), (.1, .24)], s.gold, y=y, n=12)
            q.ball(x, y + .5, z, .3, s.gold, n=14)
    # climbing roses
    for i, z in enumerate(piers):
        rng = np.random.default_rng(200 + i + (7 if side > 0 else 0))
        w = (rng.random() - .5) * .3
        q.vine(inner, [(z - .1 + w, .75), (z + .12 + w, 2.0), (z - .1 + w, 3.4), (z + .5 + w, 4.6), (z + 1.3, 5.25)], .62, 120, .24, LEAF, FLOWERS, HEART, seed=300 + i, bloom=9, w=.1)
        q.vine(outer, [(z, .75), (z - .1, 2.6), (z + .1, 4.4)], .55, 50, .26, LEAF, FLOWERS, HEART, seed=340 + i, bloom=4, w=.1)


def lake(q, side):
    """The garden's water along the terrace to the palace's foot, and the poles the gondolas lie at."""
    s = STYLE
    a, b = sorted((side * 22.9, side * OUT))
    G = facing("w" if side > 0 else "e", side * OUT)
    q.ashlar(G, -1., 24.4, BED, LAWN - .06, s.wall, course=.75, block=1.4, depth=.05, r=.05, moss=.5)
    q.box(*sorted((side * (OUT - .16), side * (OUT + .62))), LAWN - .1, LAWN + .14, -1., 24.5, "GC | cream stone warm", .04, skip="dbf")
    for way, z in (("n", -.95), ("s", 24.4)):
        q.ashlar(facing(way, z), a, b, BED, LAWN + .1 if way == "n" else 0., s.wall, course=.75, block=1.4, depth=.05, r=.05, moss=.5)
    q.box(a, b, LAWN - .1, LAWN + .14, -1.6, -.85, "GC | cream stone warm", .04, skip="dlr")
    q.panel(facing("up", BED), a, b, -1., 24.4, "GC | channel stone", cut=4.)
    q.panel(facing("up", WATER), a, b, -.96, 24.4, "GC | tier water", cut=1.1 if not q.low else 3.)
    for x, z in ((24.6, 4.2), (24.6, 11.4), (24.6, 18.4), (30.9, 14.6), (30.9, 7.6)):
        q.pole(side * x, z, BED, .35 if x < 28 else -.6, .15, ["GC | royal blue", "GC | cream stone pale"], s.gold, turns=2.6)
    rng = np.random.default_rng(17 if side > 0 else 18)
    for i in range(14):
        x, z, r = side * (26.4 + rng.random() * 5.4), 15.4 + rng.random() * 8., .3 + rng.random() * .3
        t = np.linspace(.25, 2 * math.pi - .25, 10) + rng.random() * 6
        rim = np.stack([x + np.cos(t) * r, np.full(10, WATER + .1), z + np.sin(t) * r], -1)
        c = np.array([x, WATER + .085, z])
        q.faces(np.array([[c, rim[k], rim[k + 1]] for k in range(9)]), "GC | lily pad", out=(0, 1, 0), tint=rng.random())
        if i % 3 == 0 and not q.low:
            for k, (tilt, size) in enumerate(((.35, .3), (.8, .24))):
                for j in range(7):
                    a_ = j * 6.283 / 7 + k * .4
                    d = np.array([math.cos(a_) * math.cos(tilt), math.sin(tilt), math.sin(a_) * math.cos(tilt)])
                    m = np.array([-math.sin(a_), 0, math.cos(a_)]) * size * .3
                    q.faces([[c + (0, .03, 0), c + d * size * .55 + m, c + d * size, c + d * size * .55 - m]], "GC | lotus pink" if i % 2 else "GC | lotus white", out=np.array([0, 1., 0]) - d * .3)


def grounds(q, side):
    """The lawn beyond the lake, its hedge and cypresses, and the castle wall that goes on from the garden's to the palace."""
    s = STYLE
    # the garden's shore terrace stops 18 cm short of the court's floor
    q.box(*sorted((side * 5.9, side * 22.4)), -.4, -.016, -.2, .06, s.apron, 0., skip="d")
    # its stairs are single stones with a finger's width between them: one saw the sky at the foot of each step
    q.faces([[(0., -.06, -4.47), (side * 5.97, -.06, -4.47), (side * 5.97, .73, -6.05), (0., .73, -6.05)]], "GC | cream stone warm", out=(0, .9, .45), tint=.3)
    lo, hi = sorted((side * (OUT + .3), side * 60.))
    q.panel(facing("up", LAWN), lo, hi, -1.02, 24.5, "GC | lawn", cut=9.)
    lo, hi = sorted((side * 22.5, side * 60.))
    q.panel(facing("up", LAWN), lo, hi, 24.5, 50., "GC | lawn", cut=9.)
    q.panel(facing("e" if side > 0 else "w", side * 60.), -1.02, 50., LAWN - .7, LAWN, "GC | lawn")
    q.panel(facing("n", 50.), *sorted((0., side * 60.)), LAWN - .7, LAWN, "GC | lawn")
    q.panel(facing("up", LAWN), *sorted((0., side * 22.5)), 45., 50., "GC | lawn")
    q.hedge(*sorted((side * (OUT + 1.0), side * (OUT + 1.8))), LAWN, LAWN + .95, .2, 20.5, LEAF, seed=5)
    rng = np.random.default_rng(9 if side > 0 else 10)
    for i in range(0 if q.low else 26):
        p = np.array([side * (OUT + 1.0 + rng.random() * .8), LAWN + .97, .4 + rng.random() * 19.8])
        q.flower(p, (rng.random() - .5, 1.5, rng.random() - .5), .2, FLOWERS[i % 3], HEART, seed=i)
    for i, z in enumerate((1.6, 6.4, 11.2, 16.0)):
        q.cypress(side * (OUT + 3.1), LAWN, z, 8.6 + 1.1 * ((i * 7) % 3) / 2, 1.05, CYPRESS, "GC | bark", seed=30 + i + (9 if side > 0 else 0))


def outer_wall(q, side):
    """From the garden's corner tower (44.1, 49 there) to the palace's."""
    s = STYLE
    a, b = np.array([side * 44.6, -21.0]), np.array([side * (OUTER + 1.4), 24.6])
    d = (b - a) / np.linalg.norm(b - a)
    L = np.linalg.norm(b - a)
    inward = np.array([-d[1], d[0]]) * side
    F = Frame((a[0], 0, a[1]), (d[0], 0, d[1]), (0, 1, 0), (inward[0], 0, inward[1]))
    top = 8.2
    q.ashlar(F, 0., L, LAWN - .1, top, s.wall, course=.92, block=1.6, depth=.06, r=.07, puff=.3, moss=.15)
    B = Frame(F.at(0, 0, -1.2), F.u, F.v, -F.w)
    q.panel(B, 0., L, LAWN - .1, top + .9, s.wall, cut=8.)
    q.cbox(F, 0., L, top, top + .32, -1.2, .3, s.trim, .05, skip="lr")
    q.cbox(F, 0., L, LAWN - .1, LAWN + .55, -.2, .16, s.plinth, .08, skip="bdlr", moss=.5)
    q.merlons(F, .4, L - .4, top + .32, s.wall, wide=1.25, gap=.85, high=1.1, thick=.7, r=.07, w1=.22)
    # tall blind arches along it, as in the garden's walls
    for u in np.arange(5.5, L - 4., 8.):
        h = Hole(u, 1.5, LAWN + 1.4, 3.6)
        q.arch(F, h, .42, s.trim, n=9, front=.16, reveal=-.02, r=.06, course=.8, key=.08)
        c = h.curve(9)
        poly = np.vstack([[(u - 1.5, LAWN + 1.4)], c, [(u + 1.5, LAWN + 1.4)]])
        P = F.at(poly[:, 0], poly[:, 1], .1)
        mid = F.at(u, 1., .1)
        q.faces(np.array([[mid, P[i], P[(i + 1) % len(P)]] for i in range(len(P))]), "GC | leaf dark", out=F.w)
        if not q.low:
            rng = np.random.default_rng(int(u * 10))
            pts = np.array([(u + (rng.random() * 2 - 1) * 1.42, LAWN + 1.5 + rng.random() * 6.) for _ in range(240)])
            keep = np.array([h.width(v) is not None and abs(x - u) < h.width(v) - .05 for x, v in pts])
            pts = pts[keep]
            q.leaves(F.at(pts[:, 0], pts[:, 1], .14), F.w, .5, LEAF, seed=int(u))


def sign_post(q):
    """The poles a mini-game's name board hangs between (the board's middle is the origin, the floor 3.9 under it)."""
    for x in (-2.86, 2.86):
        q.lathe(x, 0., [(.30, 0), (.30, .1), (.24, .16), (.24, .5), (.3, .56), (.3, .64), (.18, .7)], STYLE.trim, y=-3.9, n=14)
        q.pole(x, 0., -3.3, .78, .13, ["GC | royal blue", "GC | cream stone pale"], STYLE.gold, turns=2.4)
    for y in (.3, -.3):
        q.tube([(-2.8, y, .02), (2.8, y, .02)], .045, STYLE.iron, n=8)
    for x in (-1.9, 1.9):
        q.box(x - .03, x + .03, -.95, -.3, -.03, .03, STYLE.iron, .01)


def build(lod):
    q = K.Kit(lod)
    P.Front(q, STYLE, foot=LAWN).build(outer=OUTER, niches=((18.5,), (26.4, 31.4, 36.4)))
    for side, name in ((-1, "W"), (1, "E")):
        q.ledges = [0., -2.8, 6.1]
        q.part("Arcade" + name)
        arcade(q, side)
        q.part("Lake" + name)
        lake(q, side)
        q.ledges = [LAWN]
        q.part("Grounds" + name)
        grounds(q, side)
        q.part("OuterWall" + name)
        outer_wall(q, side)
    q.ledges = [-3.9]
    q.part("SignPost")
    sign_post(q)
    return q


def layout(parts):
    pieces = []
    for p in parts:
        if p == "SignPost":
            continue
        piece = P.piece(MODEL, p)
        pieces.append(piece)
    # the garden's own trees and gondolas
    trees = "PawnRushGardenConcept/GardenTrees"
    for i, (part, pivot, at, yaw) in enumerate((
            ("Garden tree E1", [27.3, 3.75, 55.6], [39.0, LAWN, 3.4], 0.), ("Garden tree W4", [-31., 3.75, 45.1], [39.4, LAWN, 13.4], 140.),
            ("Garden tree W1", [-20.6, 3.75, 57.4], [-39.2, LAWN, 4.4], 60.), ("Garden tree E4", [38.2, 3.75, 47.6], [-39.0, LAWN, 14.2], 200.))):
        pieces.append({"name": part, "model": trees, "part": part, "pivot": pivot, "at": at, "yaw": yaw, "cull": .03})
    for part, x, z, yaw in (("Boat 1-1", 26.3, 7.8, 90.), ("Boat 2-1", 28.9, 11.4, 84.)):
        for side in (-1, 1):
            pieces.append({"name": "Moored boat", "model": "PawnRushGardenConcept/GardenBoats", "part": part, "pivot": [-9.05, 3.0, 35.4 if part == "Boat 1-1" else 38.95],
                           "at": [side * x, WATER, z], "yaw": yaw * side, "cull": .02})
    floor = {"pattern": "grid", "slab": [88., 88.], "joint": 0., "bevel": .012, "sink": .02, "stones": [GC + "GC_floor_tile"],   # one sheet: the tiles are the picture's
             "border": GC + "GC_cream_stone_warm", "borderWidth": .5, "grout": GC + "GC_grout", "curb": GC + "GC_cream_stone", "pit": GC + "GC_castle_stone",
             "uv": .5, "curbUv": 1., "carpet": GC + "GC_royal_blue", "carpetEdge": GC + "GC_gold", "carpetHalf": 1.3, "carpetEdgeWidth": .16}
    posts = K.sign_posts(.16, 5.1, 2.86)
    lamps = P.gallery_lamps()
    return {"id": COURT, "place": "성문 앞 물의 정원", "indoor": False, "materials": [], "pieces": pieces, "bodies": posts, "lamps": lamps, "banners": [],
            "pennant": {"at": [12., 14.05, 23.45], "width": 2.6, "height": 1.7}, "floor": floor, "signPost": {"model": MODEL, "part": "SignPost"}, "shade": P.SHADE, "skies": P.SKIES}


if __name__ == "__main__":
    kits = [build(0), build(1)]
    count = K.save_fbx("%s/%s/%s.fbx" % (K.OUT, COURT, COURT), kits)
    print("  ".join("%s %d" % i for i in count.items()))
    K.save_layout(COURT, layout(list(kits[0].parts)))
