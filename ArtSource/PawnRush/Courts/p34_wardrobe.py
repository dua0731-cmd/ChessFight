# R1192: the passage into 3-4 the royal wardrobe (passage.py), fitted to the room's own graphics (R1154) on 2026-12-26: a
# marble arch hung with claret velvet, as the wardrobe's own gate; behind it the room's cupboards begin - ink blue and walnut,
# their plinth, rail and doors at the room's heights -, the king's and the queen's clothes on a brass rail (the room's own
# models), a cream coffered ceiling, and the room's chequered marble floor, tile for tile as it goes on inside.
#   python p34_wardrobe.py     (the materials: plain_stone.py PRC_WardrobeSlate, court_materials.py)
import math

import numpy as np

import court_materials as M
import passage as W
import upper_gate as U
from court_kit import Frame, facing
from passage import BOARD1, END, HEAD, HIGH, NICHE, PLANE, SILL

INK, WALNUT, DARK, PLASTER, PALE, MARBLE, FLOOR, VELVET, PINK = ("PRC_Wardrobe" + n for n in ("Ink", "Walnut", "WalnutDark", "PlasterDeep", "Plaster", "Marble", "Floor", "Velvet", "Pink"))
BRASS, SILVER, ERMINE = "PR_Cor_Brass", "PRC_WindowSilver", "PRC_CabinetPaper"
DEEP = .5
GOWN = W._turned([(.30, -.5), (.36, -.44), (.26, -.2), (.12, .06), (.09, .14), (.15, .3), (.27, .22), (.32, .29), (.17, .46), (.09, .42)], [(0., .36)])
# The room's own lines (closed_south in its hall.fbx): the plinth's top, the rail over the lower doors, its top.
PLINTH, RAIL, UPPER = .95, 4.75, 5.22
POST = END - .38                    # the door's post begins
PRESS = (BOARD1 + .56, POST - .07)  # the open cupboard, from and to
BAR = 4.42                          # its brass rail
# The room's floor is one picture of eight by eight tiles, laid on its corner, from the middle of its doorway; and the room's
# own stuff for it, which the room's own light falls on (RoyalWardrobeLit.shader).
DOOR = M.DOORWAY
ROOM = "RW | floor"
# The room's clothes (course.fbx): name and how tall they are. Left the king's, right the queen's side.
CLOTHES = {-1: (("ride_robe", 3.55), ("ride_mantle", 3.13), ("ride_uniform", 3.11)), 1: (("ride_coat", 3.11), ("ride_gown", 3.26), ("ride_plum", 3.31))}
TALL = 2.08                         # how tall they hang here


class Wardrobe(W.Passage):
    id = "P34_Wardrobe"
    place = "왕실 옷방으로 가는 통로"
    style = U.Style(wall=INK, trim=MARBLE, plinth=INK, band=WALNUT, accent=MARBLE, gold=BRASS, wood=PALE, iron=BRASS, ceiling=PLASTER, cloth=VELVET, candle="BH_Wax", runner=(VELVET, W.THREAD), field=INK, ring=MARBLE, navy=VELVET, r=.03)
    half, band = 1.6, .1
    to = 49.6

    def runner(self):
        W.Passage.runner(self)
        for a in (-1, 1):
            self.strip(*sorted((a * (self.half - .3), a * (self.half - .36))), W.THREAD, W.EDGE)
        self.fringe(self.to, W.THREAD)

    def sign(self, F, u, v, k, w, mat, flat=False):
        """A royal gown, the crown over it."""
        q = self.q
        back = w if flat else w - .05
        w = w if flat else w + .05
        W.plate(q, F, np.array(GOWN) * k * .82 + (u, v - .12 * k), w, back, mat, chamfer=0. if flat else .012)
        crown = [(-.13, 0), (.13, 0), (.17, .17), (.08, .09), (0., .2), (-.08, .09), (-.17, .17)]
        W.plate(q, F, np.array(crown) * k + (u, v + .32 * k), w, back, mat)

    def hatbox(self, p, r, h, mat, lid):
        q = self.q
        q.lathe(p[0], p[2], [(r, 0), (r, h * .72)], mat, y=p[1], n=18)
        q.lathe(p[0], p[2], [(r * .97, h * .7), (r + .02, h * .7), (r + .02, h), (0., h + .01)], lid, y=p[1], n=18)
        q.lathe(p[0], p[2], [(r + .024, h * .70), (r + .03, h * .75), (r + .024, h * .8)], BRASS, y=p[1], n=18)

    def crown(self, F, p, r=.23):
        """The king's crown as one can walk round it: a jewelled band, eight leaves, two bows under an orb, its velvet cap."""
        q = self.q
        q.lathe(p[0], p[2], [(r * .98, 0), (r + .022, .012), (r + .022, .04), (r, .05), (r, .105), (r + .022, .115), (r + .022, .14), (r * .98, .152)], BRASS, y=p[1], n=24)
        q.lathe(p[0], p[2], [(r * .96, .1), (r * .97, .2), (r * .86, .3), (r * .55, .37), (0., .39)], VELVET, y=p[1], n=20)
        leaf = np.array([(-.034, 0), (.034, 0), (.03, .05), (.07, .085), (.062, .125), (.028, .115), (0, .185), (-.028, .115), (-.062, .125), (-.07, .085), (-.03, .05)])
        for i in range(8):
            a = i * math.pi / 4
            out = math.sin(a) * F.u + math.cos(a) * F.w
            L = Frame(p + out * r, math.cos(a) * F.u - math.sin(a) * F.w, F.v, out)
            W.plate(q, L, leaf * (1., 1. if i % 2 else 1.25) + (0, .14), .02, -.004, BRASS, chamfer=.006, rear=True)
            q.ball(*L.at(0, .078, .004), .026, (SILVER, VELVET)[i % 2], n=8)
        t = np.linspace(0, math.pi, 13 if not q.low else 7)
        for a in (0, math.pi / 2):
            d = math.sin(a) * F.u + math.cos(a) * F.w
            q.tube([p + d * r * .97 * math.cos(x) + F.v * (.2 + .27 * math.sin(x)) for x in t], .02, BRASS, n=6)
        q.ball(*(p + F.v * .52), .05, BRASS, n=12)
        for u0, u1, v0, v1 in ((-.014, .014, .55, .69), (-.046, .046, .61, .64)):
            q.cbox(Frame(p, F.u, F.v, F.w), u0, u1, v0, v1, -.012, .012, BRASS, .004)

    # ------------------------------------------------------------------------------------------------ the niches
    def middle(self, F):
        self.dado(F, W.BOARD0 + .3, HEAD + .1)
        self.niche(F)

    def niche(self, F, **k):
        # ink blue on both sides: the mantle is claret and the crown on it brass, and on claret both of them were lost
        W.Passage.niche(self, F, back=INK, inside=WALNUT, deep=DEEP)

    def content(self, F, u, v, deep):
        q = self.q
        G = F.moved(w=-deep)
        p = G.at(u, v, .29)
        if F.w[0] < 0:
            # what the king's mantle hangs on (the mantle: pieces), his crown over it
            q.lathe(p[0], p[2], [(.46, 0), (.46, .07), (.42, .1), (.12, .13), (.05, .2)], WALNUT, y=p[1], n=24)
            q.tube([p + (0, .15, 0), p + (0, 2.36, 0)], .045, WALNUT, n=8)
            q.lathe(p[0], p[2], [(.05, 2.24), (.085, 2.3), (.085, 2.36), (.06, 2.4), (.06, 2.48), (.1, 2.53), (.19, 2.55), (.19, 2.58), (.0, 2.58)], BRASS, y=p[1], n=16)
            self.crown(G, p + (0, 2.57, 0))
        else:
            # a tall glass in a gold frame, the hat boxes before it
            m = v + 1.62
            W.plate(q, G, W.oval(.6, 1.02, 32 if not q.low else 18) + (u, m), .16, .05, BRASS, chamfer=.03)
            W.plate(q, G, W.oval(.5, .92, 32 if not q.low else 18) + (u, m), .165, .15, SILVER)
            W.bead(q, G, W.oval(.51, .93, 32 if not q.low else 18) + (u, m), .17, .022, BRASS)
            W.plate(q, G, np.array([(-.13, 0), (.13, 0), (.17, .17), (.08, .09), (0., .2), (-.08, .09), (-.17, .17)]) * 1.3 + (u, m + 1.0), .15, .06, BRASS, chamfer=.01)
            for a in (-1, 1):
                q.tube([G.at(u + a * .62, v + .03, .12), G.at(u + a * .62, m + .1, .12)], .03, BRASS, n=8)
                q.ball(*G.at(u + a * .62, m + .14, .12), .055, BRASS, n=8)
                q.tube([G.at(u + a * .62, v + .04, .02), G.at(u + a * .62, v + .04, .4)], .03, BRASS, n=6)
            for x, y, r, h, i in ((-.34, 0., .22, .26, 0), (.36, 0., .24, .22, 1), (-.32, .27, .17, .2, 1), (.36, .23, .17, .24, 0)):
                self.hatbox(G.at(u + x, v + y, .27), r, h, (PINK, ERMINE)[i], (PINK, ERMINE)[i])

    # ------------------------------------------------------------------------------------------------ the last bay
    def leaf(self, F, u0, u1, v0, v1, grip):
        """A cupboard door as the room's: a flat frame, a raised field, a long brass handle on its `grip` side."""
        q = self.q
        q.cbox(F, u0, u1, v0, v1, -.02, .035, INK, .012, skip="b")
        q.cbox(F, u0 + .1, u1 - .1, v0 + .1, v1 - .1, .0, .02, INK, .0, skip="bdtlr" if q.low else "b")
        if not q.low:
            W.bead(q, F, W.frame_line(u0 + .1, u1 - .1, v0 + .1, v1 - .1), .035, .018, INK, n=4)
        q.cbox(F, u0 + .16, u1 - .16, v0 + .16, v1 - .16, .0, .06, INK, .025, skip="b")
        u, m = (u1 - .055 if grip > 0 else u0 + .055), (v0 + v1) / 2
        long = min(.42, (v1 - v0) * .3)
        q.tube([F.at(u, m - long * .5, .075), F.at(u, m + long * .5, .075)], .013, BRASS, n=5)
        for a in (-1, 1):
            W.plate(q, F, W.oval(.032, long * .2, 12 if not q.low else 8) + (u, m + a * long * .5), .09, .05, BRASS)
            q.tube([F.at(u, m + a * long * .42, .03), F.at(u, m + a * long * .42, .07)], .012, BRASS, n=4)

    def plinth(self, F, u0, u1, out=0., drawers=0, back=-.5, open="lr"):
        """The walnut foot all the room's cupboards stand on; open = its ends nobody sees."""
        q = self.q
        q.cbox(F, u0, u1, -.05, PLINTH - .08, back, .03 + out, WALNUT, .02, skip="bdt" + open)
        q.cbox(F, u0, u1, -.05, .2, max(back, -.1), .08 + out, WALNUT, .025, skip="bd" + open)
        q.cbox(F, u0, u1, .65, .71, max(back, -.1), .065 + out, WALNUT, .015, skip="b" + open)
        q.cbox(F, u0, u1, PLINTH - .09, PLINTH, back, .1 + out, WALNUT, .025, skip="b" + open)
        for i in range(drawers):
            a, b = u0 + (u1 - u0) * i / drawers + .07, u0 + (u1 - u0) * (i + 1) / drawers - .07
            q.cbox(F, a, b, .25, .6, .0, .065 + out, WALNUT, .02, skip="b")
            q.ball(*F.at((a + b) / 2, .425, .095 + out), .035, BRASS, n=8)

    def wall(self, F):
        """The room's cupboards: an open one with the clothes on its rail, a row of small doors over it, walnut between."""
        q = self.q
        side = 1 if F.w[0] < 0 else -1
        G = F.moved(w=.03)
        z0, (a, b) = BOARD1 + .3, PRESS
        self.plinth(G, z0, POST + .02, drawers=3)
        # the press: ink blue without, walnut within
        for u0, u1 in ((z0, a), (b, POST + .02)):
            q.cbox(G, u0, u1, PLINTH - .01, RAIL + .02, -.5, .0, INK, .02, skip="bdt")
        for u, s in ((a, 1), (b, -1)):
            q.cbox(G, *sorted((u - s * .01, u + s * .04)), PLINTH - .02, RAIL + .02, -.48, .02, WALNUT, .012, skip="bdt")
        q.panel(G, a, b, PLINTH - .02, RAIL + .02, DARK, w=-.47)
        if not q.low:
            for u in np.linspace(a, b, 8)[1:-1]:
                q.cbox(G, u - .012, u + .012, PLINTH - .02, RAIL, -.48, -.455, WALNUT, .0, skip="bdt")
        q.panel(facing("down", RAIL - .02), *sorted((side * (PLANE - .05), side * (PLANE + .46))), a, b, DARK)
        q.cbox(G, a, b, 1.93, 2.0, -.48, -.015, WALNUT, .012, skip="blr")
        q.tube([G.at(a, BAR, -.22), G.at(b, BAR, -.22)], .03, BRASS, n=8 if not q.low else 5)
        for u, s in ((a + .04, 1), (b - .04, -1)):
            q.tube([G.at(u, BAR, -.22), G.at(u + s * .035, BAR, -.22)], .065, BRASS, n=10 if not q.low else 6)
        for u, top in self.places():
            q.tube([G.at(u, BAR - .025, -.22), G.at(u, top - .02, -.22)], .012, BRASS, n=4)
        # hat boxes under the clothes
        x = np.linspace(a + .3, b - .3, 5)
        for i, u in enumerate(x):
            r, h = (.21, .23, .2, .22, .21)[i], (.42, .3, .4, .32, .38)[i]
            first = (i + (side > 0)) % 2
            p = G.at(u, PLINTH, -.24)
            self.hatbox(p, r, h, (PINK, ERMINE)[first], (PINK, ERMINE)[first])
            if h > .35:
                self.hatbox(p + (0, h + .012, 0), r * .8, h * .8, (ERMINE, PINK)[first], (ERMINE, PINK)[first])
        # the rail over it, the small doors, the cornice (each up to the door case's own bands, or the two share their planes)
        q.cbox(G, z0, POST - .02, RAIL, UPPER, -.5, .05, WALNUT, .02, skip="blr")
        q.cbox(G, z0, POST - .02, RAIL, RAIL + .08, -.1, .09, WALNUT, .02, skip="blr")
        q.cbox(G, z0, POST - .02, UPPER - .1, UPPER, -.1, .12, WALNUT, .025, skip="blr")
        q.cbox(G, z0, POST + .02, UPPER - .02, 6.7, -.5, .0, INK, .02, skip="bdtlr")
        n, u0, u1 = 4, a - .1, POST - .05
        for i in range(n):
            self.leaf(G, u0 + (u1 - u0) * i / n + .012, u0 + (u1 - u0) * (i + 1) / n - .012, UPPER + .07, 6.6, 1 if i % 2 == 0 else -1)
        q.cbox(G, z0, POST - .02, 6.66, 6.78, -.5, .08, WALNUT, .02, skip="blr")
        q.cbox(G, z0, POST + .02, 6.76, 6.98, -.5, .04, INK, .015, skip="blr")
        q.cbox(G, z0, POST - .02, 6.96, 7.08, -.5, .16, WALNUT, .03, skip="blr")
        q.panel(F, z0, END + .05, 7.0, HIGH, PLASTER)
        # a brass light over the clothes
        W.picture_light(q, G.moved(w=.05), (a + b) / 2, RAIL + .12, .8, BRASS)

    def places(self):
        """Where the clothes hang along the rail, and how high their tops are."""
        a, b = PRESS
        return [(u, BAR - .14) for u in np.linspace(a + .56, b - .56, 3)]

    def pieces(self):
        """The room's own clothes: on the rail (flat, for the cupboard is not deep), and the king's mantle in the niche."""
        out = []
        def hang(name, part, x, y, z, side, wide, tall, deep):
            out.append({"name": name, "model": "RoyalWardrobe/Models/course", "part": part, "at": [round(float(c), 4) for c in (x, y, z)], "yaw": 90. * side,
                        "scale": [round(float(c), 4) for c in (wide, tall, deep)], "cull": .02, "still": True})
        for side in (-1, 1):
            for i, ((u, top), (part, high)) in enumerate(zip(self.places(), CLOTHES[side])):
                hang("Clothes %s%d" % ("W" if side < 0 else "E", i + 1), part, side * (PLANE - .03 + .22), top - TALL, u, side, .62, TALL / high, .4)
        hang("King's mantle", "ride_mantle", PLANE + DEEP - .3, SILL + .14, NICHE.u, 1, .8, 2.42 / 3.13, .5)
        return out

    slots = [{"slot": "RW | rails", "file": "PawnRushCourts/Materials/PRC_WardrobeGarments"}, {"slot": ROOM, "file": "RoyalWardrobe/Materials/RW_Floor"}]

    def head(self):
        """An arch hung with velvet, drawn back to either side."""
        q, h = self.q, self.ARCH
        self.arch(wall=INK, ring_mat=MARBLE, gold=BRASS, wide=.5, course=1.2, front=.1, key=.16)
        for way, z in (("s", BOARD1 - .36), ("n", BOARD1 + .36)):
            F = facing(way, z)
            line = h.grown(.52).curve(33 if not q.low else 17)
            q.tube(F.at(line[:, 0], np.minimum(line[:, 1], HIGH - .04), np.full(len(line), .02)), .035, BRASS, n=5)
        with q.apart("Curtain"):
            for a in (-1, 1):
                self.curtain(a)

    def curtain(self, a):
        """One of the two: gathered along the arch, held by a gold band at the pier, falling open to the floor."""
        q, h = self.q, self.ARCH
        m, n = (26, 22) if not q.low else (13, 9)
        s = np.linspace(0., 1., m)                                      # across, from the middle of the arch to its side
        top = h.grown(-.03)
        x0 = .35 + (5.62 - .35) * s
        y0 = np.interp(x0, *(lambda c: (c[c[:, 0] >= 0][:, 0][np.argsort(c[c[:, 0] >= 0][:, 0])], c[c[:, 0] >= 0][:, 1][np.argsort(c[c[:, 0] >= 0][:, 0])]))(top.curve(81)))
        tie, low = 3.05, .06
        rows = []
        for t in np.linspace(0, 1, n):
            if t < .62:                                                 # from the arch to the band
                k = t / .62
                e = k ** 1.0
                sag = math.sin(k * math.pi) * .42 * (1 - s) ** 1.3
                x = x0 * (1 - e) + (5.34 + .26 * s) * e
                y = y0 * (1 - e) + tie * e
                x, y = x + sag * .25, y - sag
                fold = .055 + .05 * math.sin(k * math.pi)
            else:                                                       # and on to the floor
                k = (t - .62) / .38
                x = 5.34 + .26 * s - (.36 * (1 - s)) * math.sin(min(1., k * 1.6) * math.pi / 2)
                y = np.full(m, tie + (low - tie) * k)
                fold = .055 + .04 * k
            z = BOARD1 + .02 + fold * np.sin(s * math.pi * 11.) + .02 * np.sin(s * 23. + t * 5)
            rows.append(np.stack([a * x, y, z], -1))
        G = np.stack(rows)
        dz = np.array([0., 0., .012])
        q.grid(G - dz, VELVET, out=(0, 0, -1))
        q.grid(G + dz, VELVET, out=(0, 0, 1))
        for z in (-.016, .016):                                          # its hem, the edge toward the way
            E = G[:, :2] + (0, 0, z)
            E = np.stack([E[:, 0], E[:, 0] * .55 + E[:, 1] * .45 + (0, 0, z * .2)], 1)
            q.grid(E, BRASS, out=(0, 0, 1 if z > 0 else -1))
        q.grid(np.stack([G[:, 0] - (0, 0, .016), G[:, 0] + (0, 0, .016)], 1), BRASS, out=(-a, -.3, 0))          # and across, or one looks in between its two sides
        t = np.arange(16) * 2 * math.pi / 16
        q.tube(np.stack([a * (5.47 + .2 * np.cos(t)), np.full(16, tie) + .03 * np.cos(t), BOARD1 + .02 + .14 * np.sin(t)], -1), .045, BRASS, n=6, closed=True)
        for i in (-1, 1):
            q.lathe(a * 5.27, BOARD1 + .02 + i * .13, [(.0, -.42), (.06, -.4), (.035, -.16), (.05, -.12), (.03, -.05), (.0, .0)], BRASS, y=tie, n=8)

    def ceiling(self):
        self.coffers(BOARD1, END - .2, 4, 2, PALE, PLASTER, BRASS)        # (up to the lintel)

    def door(self):
        """The room's doorway in its walnut case: a post on either side, the lintel, the lining of its wall (0.6 m)."""
        q = self.q
        for a in (-1, 1):
            F = facing("w" if a > 0 else "e", a * PLANE).moved(w=.03)
            self.plinth(F, POST, END + .72, out=.1, back=-.16, open="")      # (round the wall's corner, to the room's own)
            q.cbox(F, POST, END, PLINTH - .01, 7.0, -.3, .1, WALNUT, .025, skip="bdt")
            for v0, v1 in ((PLINTH + .2, RAIL - .2), (UPPER + .2, 6.46)):
                q.cbox(F, POST + .08, END - .08, v0, v1, .05, .115, INK, .012, skip="b")
                W.bead(q, F, W.frame_line(POST + .08, END - .08, v0, v1), .11, .012, BRASS, n=4)
            for v0, v1, w in ((RAIL, RAIL + .08, .19), (RAIL, UPPER, .15), (UPPER - .1, UPPER, .22), (6.66, 6.78, .18), (6.96, 7.08, .26)):
                q.cbox(F, POST - .02, END + .01, v0, v1, -.1, w, WALNUT, .02, skip="b")
            q.panel(facing("n", END + .62), *sorted((a * (PLANE - .13), a * (PLANE + .02))), 0., 7.5, WALNUT)
            q.box(*sorted((a * (PLANE - .13), a * (PLANE + .012))), -.02, 7.5, END - .01, END + .62, WALNUT, .02, skip="df" + ("r" if a > 0 else "l"))
        q.box(-6.05, 6.05, 7.08, 7.54, END - .24, END + .02, WALNUT, .03, skip="tlr")          # (up to the wall over the opening, 7.5)
        q.box(-6.05, 6.05, 7.16, 7.22, END - .28, END - .2, BRASS, .015, skip="lr")
        q.panel(facing("down", 7.45), -PLANE, PLANE, END, END + .4, WALNUT)                    # (its own moulding is there from .4 on)

    # ------------------------------------------------------------------------------------------------ the floor
    # The chessboard's squares are laid in the game (SectionCourtFloor.Passage); the last bay's floor is here: a marble sill
    # under the arch, then the room's own, tile for tile. The room is lit by itself and may be far darker than the passage, so
    # two floors lie over each other: the room's, and as the passage's light shows it, thinner and thinner toward the doorway
    # (court_materials.py `doorway`).
    floor = dict(pattern="model", slab=[1., 1.], joint=.012, bevel=.008, sink=.012, stones=["PawnRushCourts/Materials/PRC_WardrobeSlate"], uv=1.)

    def more(self):
        q = self.q
        q.part("Floor")
        z = BOARD1 + .36
        q.box(-6.1, 6.1, -.12, -.003, BOARD1, z, MARBLE, .006, skip="dlr")
        for z0 in (BOARD1 - .005, z - .035):
            q.panel(facing("up", .0), -6.1, 6.1, z0, z0 + .04, BRASS)
        # (they go in under the room's, or one looks in between the two)
        far, a, k = DOOR["door"] + DOOR["under"], DOOR["half"], DOOR["laid"]
        for y, mat in ((-.008, ROOM), (-.002, FLOOR)):
            P = np.array([(-a, y, DOOR["start"]), (a, y, DOOR["start"]), (a, y, far), (-a, y, far)])
            uv = [(k * (x - (d - END)), k * (-x - (d - END))) for x, _, d in P] if mat == ROOM else [(0, 0), (1, 0), (1, 1), (0, 1)]
            q.faces([P], mat, out=(0, 1, 0), uv=[uv])

    def layout(self, parts):
        out = W.Passage.layout(self, parts)
        for p in out["pieces"]:
            if p["name"] == "Floor":
                p["still"] = True
        return out

    def lamps(self):
        out = []
        mid = (PRESS[0] + PRESS[1]) / 2
        for a in (-1, 1):
            out.append({"at": [a * 5.3, 4.5, round(mid, 3)], "range": 5., "light": 1.2, "flame": 0., "color": [1., .84, .62]})
            out.append({"at": [a * 4.4, 6.2, round(mid, 3)], "range": 6., "light": .7, "flame": 0., "color": [1., .88, .7]})
            out.append({"at": [a * 5.2, 3.9, NICHE.u], "range": 5., "light": 1., "flame": 0., "color": [1., .88, .7]})
        return out


if __name__ == "__main__":
    W.make(Wardrobe)
