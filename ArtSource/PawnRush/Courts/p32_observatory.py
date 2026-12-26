# R1192: the passage into 3-2 the royal observatory (passage.py): navy enamel, gold and marble, the bridge's own carpet of star
# pictures come in as far as the round one; and the palace's wall the bridge springs from, which one sees looking back.
#   python p32_observatory.py
import math

import numpy as np

import palace_front as P
import passage as W
import upper_gate as U
from court_kit import Hole, facing, norm
from passage import BOARD1, EDGE, END, HEAD, HIGH, INNER, MIDDLE, NICHE, PLANE, RUNNER, SILL

NAVY, VIOLET, VELVET, GOLD, MARBLE, PEARL, MOTIF, BLACK, GLASS = "RO_NavyEnamel", "RO_VioletEnamel", "RO_Velvet", "RO_Gold", "RO_Marble", "PRC_Globe", "RO_Motif", "RO_BlackEnamel", "RO_Glass"
DEEP = .46
TILE = 2.76                             # the bridge's star pictures: 2.97 wide, 2.76 along the way, five rows from its foot (RoEntryWalk)
ROWS = [((2, 1), (0, 2)), ((3, 0), (1, 2)), ((0, 1), (0, 0)), ((3, 1), (1, 0))]      # those of the passage, from the bridge back: (column, row) in the sheet, left and right
STONE = P.Style(wall="PRC | DrillStone", trim="PRC | DrillHoney", plinth="PRC | DrillStone", band="GC | gate gold", accent="PRC | DrillHoney", roof="GC | gate blue", ridge="GC | gate gold",
                gold="GC | gate gold", glass="GC | gate blue dark", dark="GC | arch shade", course=.92, block=1.5, r=.075, depth=.07, jitter=.02, puff=.3, tiles=7, lip=.05)


def cell(c, r, x, y):
    """A point of a picture in the sheet of star motifs: x, y 0..1 in the cell (c, r), r from the top."""
    k = .012
    return (c + k + x * (1 - 2 * k)) / 4., 1. - (r + 1 - k - y * (1 - 2 * k)) / 5.


def motif(q, F, c, r, u0, u1, v0, v1, w):
    """One of the square star pictures."""
    q.faces([[F.at(u0, v0, w), F.at(u1, v0, w), F.at(u1, v1, w), F.at(u0, v1, w)]], MOTIF, out=F.w, uv=np.array([[cell(c, r, *p) for p in ((0, 0), (1, 0), (1, 1), (0, 1))]]))


def roundel(q, F, c, r, u, v, radius, w, n=36):
    """One of the round ones."""
    t = np.arange(n + 1) * 2 * math.pi / n
    X, Y = np.cos(t), np.sin(t)
    A, mid = F.at(u + X * radius, v + Y * radius, np.full(n + 1, w)), F.at(u, v, w)
    C = np.array([cell(c, r, .5 + x * .475, .5 + y * .475) for x, y in zip(X, Y)])
    q.faces([[mid, A[i], A[i + 1]] for i in range(n)], MOTIF, out=F.w, uv=np.array([[cell(c, r, .5, .5), C[i], C[i + 1]] for i in range(n)]))


def crescent(r=.5, n=18):
    a = np.radians(np.linspace(38, 322, n))
    outer = np.stack([np.cos(a) * r, np.sin(a) * r], -1)
    c, k = np.array([.24 * r, 0.]), .80 * r
    p, e = outer[-1] - c, outer[0] - c
    b = np.linspace(math.atan2(p[1], p[0]) % (2 * math.pi), math.atan2(e[1], e[0]) % (2 * math.pi), n)
    k = np.linspace(np.hypot(*p), np.hypot(*e), n) * 0 + np.hypot(*p)
    inner = c + np.stack([np.cos(b) * k, np.sin(b) * k], -1)
    return np.vstack([outer, inner[1:-1]])


class Observatory(W.Passage):
    id = "P32_Observatory"
    place = "왕실 천문대로 가는 통로"
    style = U.Style(wall=NAVY, trim=MARBLE, plinth=NAVY, band=GOLD, accent=MARBLE, gold=GOLD, wood=NAVY, iron=GOLD, ceiling=NAVY, cloth=VELVET, candle=PEARL, runner=(VELVET, GOLD), field=NAVY, ring=MARBLE, r=.03)
    half = 3.
    proud = 0.
    under, beneath = 2.9, GOLD              # (the bridge's first carpet leaves a joint open along its gold edge)
    HALL, ROUND = 59.7, 50.3                # the hall's wall over its doors: how far off it stands, and round which circle

    def runner(self):
        """The bridge's own star pictures, on to the round carpet."""
        q, F = self.q, facing("up", 0.)
        for i, row in enumerate(ROWS):
            z1 = END - TILE * i
            for a, (c, r) in zip((-1, 1), row):
                motif(q, F, c, r, *sorted((a * .03, a * 2.97)), z1 - TILE + .035, z1 - .035, RUNNER)
        z0 = END - TILE * len(ROWS)
        self.strip(-3.1, 3.1, GOLD, RUNNER - .005, start=z0 - .1, to=END)
        for x0, x1 in ((-3.1, -2.95), (-.035, .035), (2.95, 3.1)):
            self.strip(x0, x1, GOLD, EDGE, start=z0 - .1, to=END)

    def medal(self):
        q = self.q
        roundel(q, facing("up", 0.), 1, 3, 0., MIDDLE, INNER, .029)
        P.ring(q, 0., MIDDLE, INNER - .07, INNER, .033, GOLD, n=40)

    def sign(self, F, u, v, k, w, mat, flat=False):
        """The moon with a star in its arms."""
        q = self.q
        back = w if flat else w - .05
        w = w if flat else w + .05
        W.plate(q, F, crescent(.52) * k + (u - .04 * k, v), w, back, mat, chamfer=0. if flat else .012)
        W.plate(q, F, W.star(.2 * k, 5, .4, .2) + (u + .17 * k, v), w, back, mat)

    def stars(self, F, places, w, size=.06):
        if not self.q.low:
            for x, y, k in places:
                W.plate(self.q, F, W.star(size * k, 4, .3) + (x, y), w + .006, w - .004, GOLD)

    def arms(self):
        W.Passage.arms(self)
        F = facing("s", 35.98)
        for x in P.ARMS:
            self.stars(F, [(x + a, v, k) for a, v, k in ((-.62, 4.15, 1.), (.5, 4.2, 1.5), (0., 4.6, 1.), (-.55, 1.75, 1.4), (.6, 1.7, 1.), (.1, 1.55, .8), (-.7, 3., .8), (.72, 3.4, .9))], .105)

    # ------------------------------------------------------------------------------------------------ the walls
    def dado(self, F, z0, z1, mat=None, cap=None, w=.02):
        """Navy panels in gold, a star in each."""
        W.Passage.dado(self, F, z0, z1, w=w)
        n = max(1, int(round((z1 - z0) / 1.5)))
        G = F.moved(w=w)
        for i in range(n):
            u = z0 + (z1 - z0) * (i + .5) / n
            W.plate(self.q, G, W.star(.23, 8, .42) + (u, .59), .022, 0., GOLD)

    def niche(self, F, **k):
        W.Passage.niche(self, F, back=NAVY, inside=MARBLE, deep=DEEP)
        self.stars(F.moved(NICHE.u, 0., -DEEP), [(-.55, 4.05, 1.5), (-.2, 4.35, 1.), (.3, 4.1, 1.2), (.6, 3.7, 1.), (-.65, 3.3, 1.), (.62, 2.9, 1.4), (-.6, 2.4, 1.2), (.66, 2.1, .9), (.05, 3.85, .8)], .01, .07)

    def content(self, F, u, v, deep):
        q = self.q
        G = F.moved(w=-deep)
        p = G.at(u, v, .29)
        if F.w[0] < 0:
            # the heavens as rings of gold round the world
            q.lathe(p[0], p[2], [(.34, 0), (.34, .1), (.27, .14), (.22, .3), (.22, .62), (.3, .68), (.3, .78), (.0, .78)], MARBLE, y=p[1], n=20)
            q.lathe(p[0], p[2], [(.2, .78), (.2, .82), (.06, .9), (.05, 1.02), (.09, 1.08), (.0, 1.1)], GOLD, y=p[1], n=12)
            m = p + (0, 1.66, 0)
            t = np.arange(28 if not q.low else 14) * 2 * math.pi / (28 if not q.low else 14)
            side = G.u
            for tilt, turn, r in ((90, 0, .56), (23, 25, .52), (0, 0, .48), (66, 120, .5)):
                a, b = math.radians(tilt), math.radians(turn)
                e1 = np.array([math.cos(b) * side[0], 0., math.cos(b) * side[2]]) + math.sin(b) * G.w
                e2 = np.cross(e1, (0, 1, 0)) * math.cos(a) + np.array((0, 1, 0)) * math.sin(a)
                q.tube(m + r * (np.cos(t)[:, None] * e1 + np.sin(t)[:, None] * e2), .022 if tilt != 90 else .032, GOLD, n=5, closed=True)
            q.tube([m + (-.16, -.58, 0), m + (.16, .58, 0)], .014, GOLD, n=5)
            q.ball(*m, .17, "RO_PlanetEarth", n=14)
        else:
            # the king's own telescope
            up = math.radians(34)
            d = G.u * math.cos(up) * .82 + np.array((0, 1, 0)) * math.sin(up) + G.w * .16
            d = d / np.linalg.norm(d)
            m = p + (0, 1.62, 0) - G.w * .02
            for a, b, r, mat in ((-.62, -.28, .06, GOLD), (-.3, .2, .085, NAVY), (.16, .66, .11, NAVY)):
                q.tube([m + d * a, m + d * b], r, mat, n=14)
            for s, r in ((-.64, .075), (-.3, .1), (.17, .126), (.64, .13)):
                q.tube([m + d * (s - .03), m + d * (s + .03)], r, GOLD, n=14)
            q.tube([m + d * .64, m + d * .675], .1, GLASS, n=14)
            q.lathe(p[0], p[2], [(.0, 1.2), (.05, 1.24), (.1, 1.34), (.07, 1.4), (.07, 1.58), (.0, 1.6)], GOLD, y=p[1], n=10)
            for a in (90, 215, 325):
                a = math.radians(a)
                foot = G.at(u + math.cos(a) * .44, v + .02, .29 + math.sin(a) * .22)
                q.tube([p + (0, 1.3, 0), foot], .032, "PR_Cor_Walnut", n=6)
                q.ball(*foot, .05, GOLD, n=8)

    def pier(self, F, z, half=.42, out=.22, top=None):
        U.pilaster(self.q, F, z, 0., top or HIGH - .02, half, out, MARBLE, GOLD)

    def wall(self, F):
        q, z0, z1 = self.q, BOARD1 + .3, END
        side = 1 if F.w[0] < 0 else -1
        q.panel(F, BOARD1, z1 + .05, SILL - .1, HIGH, NAVY, cut=3.)
        self.dado(F, z0, z1 - .4, w=.05)
        a, b = HEAD + .87, z1 - .62
        mid = (a + b) / 2
        W.panel(q, F, a + .16, b - .16, 1.42, 5.12, NAVY, GOLD, w=.02, notch=.22, r=.034, inner=.09)
        # a round star picture of the bridge's sheet in a gold ring
        G = F.moved(w=.03)
        roundel(q, G, *((3, 3) if side > 0 else (2, 3)), mid, 3.55, .84, .02)
        W.disc_plate(q, G, mid, 3.55, .82, .96, .06, 0., GOLD, n=32)
        W.disc_plate(q, G, mid, 3.55, .76, .79, .03, 0., GOLD, n=32)
        W.plate(q, G, W.star(.3, 8, .4) + (mid, 2.02), .03, 0., GOLD)
        self.stars(G, [(mid + x, y, k) for x, y, k in ((-.8, 4.75, 1.4), (.82, 4.8, 1.1), (0., 4.82, 1.), (-.85, 2.35, 1.), (.8, 2.5, 1.5), (-.55, 1.72, .9), (.62, 1.75, 1.1))], .0)
        self.pier(F, z1 - .32, half=.3, out=.225)
        for x in (BOARD1, z1 - .32):
            self.globe(F.moved(w=.22), x, 3.35)

    def globe(self, F, u, v, k=1., part=None):
        """A pearl globe on a gold arm."""
        q = self.q
        with q.apart(part or W.light_part(F)):
            q.cbox(F, u - .1 * k, u + .1 * k, v - .4 * k, v + .1 * k, 0., .05, GOLD, .02, skip="b")
            t = np.linspace(0, 1, 6)
            q.tube(F.at(np.full(6, u), v - .3 * k + .06 * np.sin(t * math.pi) * -k, .04 + .3 * t * k), .026 * k, GOLD, n=6)
            p = F.at(u, v - .3 * k, .34 * k)
            q.lathe(p[0], p[2], [(r * k, y * k) for r, y in ((.0, -.06), (.05, -.02), (.05, .05), (.12, .1), (.13, .14), (.0, .14))], GOLD, y=p[1], n=10)
            q.ball(p[0], p[1] + .29 * k, p[2], .17 * k, PEARL, n=14)

    # ------------------------------------------------------------------------------------------------ over head
    def head(self):
        """A marble arch with a gold sun on its key, stars over it."""
        q, h = self.q, self.ARCH
        self.arch(wall=NAVY, ring_mat=MARBLE, gold=GOLD, wide=.5, course=1.1, front=.12, key=.16)
        for way, z in (("s", BOARD1 - .36), ("n", BOARD1 + .36)):
            F = facing(way, z)
            for a in (-1, 1):
                self.stars(F, [(a * x, y, k) for x, y, k in ((5.6, 6.95, 2.2), (5.05, 7.18, 1.2), (5.75, 6.5, 1.2), (4.5, 7.2, 1.5))], .0)
            line = h.grown(.52).curve(33 if not q.low else 17)
            q.tube(F.at(line[:, 0], np.minimum(line[:, 1], HIGH - .04), np.full(len(line), .02)), .035, GOLD, n=5)

    def ceiling(self):
        """The night over the last bay: a flat vault of navy enamel between gold ribs, sown with stars."""
        q = self.q
        self.barrel([BOARD1 + .55, (BOARD1 + END) / 2 + .1, END - .22], 6, GOLD, NAVY, GOLD, foot=5.35, rib=(.26, .16), purlin=(.05, .05), rosette=False)
        self.gable(END - .045, 5.35, 6.95, NAVY)            # (the pilasters' ends stand at END - .02)
        for a in (-1, 1):
            self.stars(facing("n", END - .045), [(a * x, y, k) for x, y, k in ((5.42, 6.45, 2.4), (4.86, 6.7, 1.3), (5.7, 6.05, 1.3))], .0)
        if q.low:
            return
        rng = np.random.default_rng(32)
        half, rise = PLANE + .04, HIGH - 5.35
        spots = []
        for i in range(400):
            t, z, k = rng.uniform(.08, .92), rng.uniform(BOARD1 + .85, END - .5), rng.choice([.7, 1., 1., 1.5])
            if abs(z - (BOARD1 + END) / 2 - .1) < .3 or min(abs(t * 6 - j) for j in range(7)) < .16 or any(abs(t - s) * 14 + abs(z - y) < .62 for s, y, _ in spots):
                continue
            spots.append((t, z, k))
        for t, z, k in spots:
            a = math.pi * t
            p = np.array([math.cos(a) * half, 5.35 + math.sin(a) * rise, z])
            n = -norm(np.array([math.cos(a) / half, math.sin(a) / rise, 0.]))
            e = np.array([n[1], -n[0], 0.])
            G = W.Frame(p + n * .035, e, np.array((0., 0., 1.)), n)
            W.plate(q, G, W.star(.085 * k, 4, .3), .004, -.004, GOLD)

    # ------------------------------------------------------------------------------------------------ the palace's outer wall
    def door(self):
        """The bridge's foot: a gold sill, and round the way a gate of marble in the palace's wall, with its windows and towers."""
        q = self.q
        q.cbox(facing("up", 0.), -5.95, 5.95, END - .1, END + .05, -.08, .02, GOLD, .015, skip="b")
        F = facing("n", END + .02)
        front = P.Front(q, STONE)
        for a in (-1, 1):
            u0, u1 = sorted((a * 5.955, a * 6.9))
            q.cbox(F, u0, u1, 0., 6.9, -.3, .16, MARBLE, .04, skip="bd")
            q.cbox(F, *sorted((a * 5.93, a * 7.0)), -.6, .5, -.3, .26, MARBLE, .04, skip="b")
            q.cbox(F, *sorted((a * 6.14, a * 6.74)), .9, 6.4, .1, .19, NAVY, .02, skip="b")
            for v in np.arange(1.4, 6.3, .8):
                W.plate(q, F, W.star(.15, 8, .42) + (a * 6.44, v), .21, .18, GOLD)
            self.globe(F.moved(w=.2), a * 6.44, 4.2, k=1.35)
        q.cbox(F, -7.05, 7.05, 6.88, 7.12, -.3, .3, MARBLE, .04, skip="")
        q.cbox(F, -6.95, 6.95, 7.1, 7.9, -.3, .16, NAVY, .02, skip="")
        for x in np.arange(-6., 6.1, 1.5):
            W.plate(q, F, W.star(.2 if round(x / 1.5) % 2 else .27, 8, .42) + (x, 7.5), .18, .15, GOLD)
        q.cbox(F, -7.1, 7.1, 7.88, 8.12, -.3, .42, MARBLE, .05, skip="b")
        q.cbox(F, -7.0, 7.0, 7.06, 7.13, -.3, .34, GOLD, .015, skip="b")
        q.cbox(F, -7.15, 7.15, 8.1, 8.2, -.3, .46, GOLD, .02, skip="b")
        roundel(q, F, 1, 4, 0., 9.62, 1.25, .1)
        W.disc_plate(q, F, 0., 9.62, 1.22, 1.46, .2, 0., GOLD, n=40)
        # the palace's own stones round it, down past the bridge
        half, foot, eave = 21., -13., 15.2
        rows = [Hole(a * x, .85, 2.6, 5.0) for x in (9.6, 13., 16.4) for a in (-1, 1)] + [Hole(a * x, .85, 9.6, 12.0) for x in (3.0, 6.2, 9.6, 13., 16.4) for a in (-1, 1)]
        course, block = 1.32, 2.3
        for a in (-1, 1):
            u0, u1 = sorted((a * 6.7, a * half))
            front.wall(F, u0, u1, -3.2, 8.3, [h for h in rows if u0 < h.u < u1 and h.v0 < 8], course=course, block=block)
            q.panel(F, u0, u1, foot, -3.1, STONE.wall, cut=8.)
            q.cbox(F, u0, u1, -3.5, -3.1, -.1, .3, STONE.trim, .06, skip="blr")
            q.cbox(F, *sorted((a * 7.6, a * 8.2)), -3.1, eave - .7, -.1, .2, STONE.trim, .05, skip="bdt")
        q.panel(F, -6.8, 6.8, foot, -.6, STONE.wall, cut=8.)
        front.wall(F, -half, half, 8.2, eave - .6, [h for h in rows if h.v0 > 8], course=course, block=block)
        for h in rows:
            q.window(F, h, STONE.trim, STONE.glass, ring=.3, front=.14, deep=.4, bars=(1, 2), n=9)
        for y, out, high in ((8.12, .24, .42), (eave - .75, .5, .78)):
            p = [(0, 0), (out * .55, high * .12), (out, high * .45), (out, high * .72), (out * .6, high * .95), (0, high)]
            for a in (-1, 1) if y < 9 else (0,):
                line = [(half, END + .02), (-half, END + .02)] if not a else [(max(a * 7.1, a * half), END + .02), (min(a * 7.1, a * half), END + .02)]
                q.mould(line, p, STONE.trim, y=y, side=1)
        q.box(-half, half, eave - .05, eave + .02, END - 1.2, END + .3, STONE.trim, .02, skip="d")
        q.balustrade((half, END - .1), (-half, END - .1), eave, STONE.trim, high=1.0, step=.62, pier=3.4, ball=STONE.gold, ends=(False, False))
        for i, a in enumerate((-1, 1)):
            q.slope((max(a * half, 0.), eave - .3, END - 1.1), (min(a * half, 0.), eave - .3, END - 1.1), (min(a * (half - 3.), 0.), eave + 6.5, END - 8.), (max(a * (half - 3.), 0.), eave + 6.5, END - 8.), STONE.roof, rows=8, lip=.05, under=STONE.trim)
            front.tower(a * (half + 1.2), END - 1.6, 2.1, foot, eave + 2.4, 7.4, plinth=False, rings=(8.12, -3.4), moss=0., windows=())

        self.night()

    def night(self):
        """The wall over the hall's doors at the bridge's far end. The hall shows it to the bridge from behind, plain navy
        and in the dark a black hole over the way in: here it is the night sky, the round carpet's star large in its middle
        between two moons, pearl globes to light it. All of it lies on the hall's round."""
        q, at = self.q, facing("s", self.HALL)
        u, v = 0., 9.2
        with q.apart("Night"):
            roundel(q, at, 1, 3, u, v, 1.45, .1)
            W.disc_plate(q, at, u, v, 1.4, 1.62, .16, 0., self.badge, n=48)
            W.disc_plate(q, at, u, v, 1.78, 1.84, .07, 0., self.badge, n=48)
            for i in range(16):
                a = i * math.pi / 8
                d, e = np.array([math.sin(a), math.cos(a)]), np.array([math.cos(a), -math.sin(a)])
                long = 2.62 if i % 4 == 0 else 2.32 if i % 2 == 0 else 2.1
                W.plate(q, at, [d * 1.9 - e * .085, d * 1.9 + e * .085, d * long] + np.array([u, v]), .07, 0., self.badge)
            for a in (-1, 1):
                W.plate(q, at, crescent(.8) * (-a, 1.) + (a * 4.35, v), .09, 0., self.badge, chamfer=.02)
                W.plate(q, at, W.star(.3, 5, .42) + (a * 4.0, v), .08, 0., self.badge)
            for y in (6.42, 12.0):
                x = np.linspace(-8.7, 8.7, 41 if not q.low else 13)
                q.tube(at.at(x, np.full(len(x), y), np.full(len(x), .03)), .06, self.badge, n=6)
            rng, spots = np.random.default_rng(3), []
            for x, y, k in np.stack([rng.uniform(-8.3, 8.3, 900), rng.uniform(6.8, 11.6, 900), rng.choice([.55, .8, .8, 1.1, 1.7], 900)], -1):
                near = math.hypot(x - u, y - v) < 2.75 + .1 * k or abs(abs(x) - 4.35) < 1.05 and abs(y - v) < 1.05
                if not near and all(math.hypot(x - a, y - b) > .34 + .22 * (k + c) for a, b, c in spots):
                    spots.append((x, y, k))
            for x, y, k in spots if not q.low else spots[::2]:
                W.plate(q, at, W.star(.15 * k, 8 if k > 1.5 else 4, .36 if k > 1.5 else .3) + (x, y), .03, 0., self.badge)
        for a in (-1, 1):
            self.globe(at, a * 6.35, 7.6, k=2., part="Light_night")
        for name in ("Night", "Light_night"):
            for p in q.parts[name].p:
                p[:, 2] += self.ROUND - np.sqrt(self.ROUND ** 2 - p[:, 0] ** 2)

    floor = dict(pattern="grid", slab=[1.4, 1.533], joint=.05, bevel=.0, sink=.004, stones=["RoyalObservatory/Materials/RO_Marble"], border="RoyalObservatory/Materials/RO_Marble", borderWidth=.4, grout="RoyalObservatory/Materials/RO_Gold", uv=1.)
    slots = [{"slot": s, "file": "RoyalObservatory/Materials/" + s} for s in (NAVY, VIOLET, VELVET, GOLD, MARBLE, MOTIF, BLACK, GLASS, "RO_PlanetEarth")]

    def lamps(self):
        out = []
        for a in (-1, 1):
            F = facing("w" if a > 0 else "e", a * PLANE)
            for x, w in ((BOARD1, .22), (END - .32, .2)):
                p = F.at(x, 3.35, w + .34)
                out.append({"at": [round(float(c), 3) for c in p], "range": 7.5, "light": 1.3, "flame": 0., "color": [1., .86, .68]})
            out.append({"at": [a * 5.3, 3.9, NICHE.u], "range": 5., "light": .9, "flame": 0., "color": [.92, .88, 1.]})
            out.append({"at": [a * 6.44, 4.2, END + .7], "range": 7., "light": 1.2, "flame": 0., "color": [1., .86, .68]})
            out.append({"at": [a * 6.35, 7.9, self.HALL - .9], "range": 8.5, "light": 1.8, "flame": 0., "color": [1., .9, .74]})
        out.append({"at": [0., 8.2, self.HALL - 2.6], "range": 8., "light": 1.5, "flame": 0., "color": [.95, .9, 1.]})
        return out


if __name__ == "__main__":
    W.make(Observatory)
