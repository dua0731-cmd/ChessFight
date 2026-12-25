# R1178: the court at the end of 2-4 the grand banquet hall: "왕의 응접 홀", the king's withdrawing hall behind his dais.
#   python c24_banquet.py
#
# Through the arch between the two thrones the banquet hall simply goes on: the same walnut wainscot, arched windows, white
# banners and coffered ceiling at the same height (they are the hall's own models), a fire in each side wall, the king's
# plate on sideboards under the windows. At its far end the door to the upper palace, under the gold fan of the hall's arch.
import math

import numpy as np

import borrow
import court_kit as K
import palace_front as P
import upper_gate as U
from court_kit import Frame, Hole, facing

COURT = "C24_Banquet"
MODEL = "PawnRushCourts/%s/%s" % (COURT, COURT)
HALL = "BanquetHall/Models/"
WOOD, GOLD, STONE, MARBLE, LIGHT, DARK, WAX, CHINA = "BH_Walnut", "BH_Gold", "BH_Stone", "BH_Marble", "BH_FloorLight", "BH_FloorDark", "BH_Wax", "BH_China"
STYLE = U.Style(wall=STONE, trim=WOOD, plinth=WOOD, band=GOLD, accent=WOOD, roof=U.NAVY, ridge=GOLD, gold=GOLD, wood=WOOD, iron=GOLD, glass="PRC_SkyPane", dark="PR_Cor_ShadeBrown",
                ceiling=MARBLE, cloth=U.NAVY, candle=WAX, runner=("BH_Runner", GOLD), field=MARBLE, ring=MARBLE, r=.03)
SIDE = 22.9                 # the side walls' plane: the hall's piers (half as deep here) reach the body's face
ENTRY = .45                 # the wall one comes in by; the banquet hall's own wall bodies stand z 0..1 (GrandBanquetHall, "BH hall wall N")
TOP, HIGH = 16., 18.        # the frieze and the ceiling, as in the hall (its floor there is 16 m up, on the dais)
PIERS, WINDOW, HEARTH = (1.6, 12.6, 23.6), 7.1, 18.1
WIDER = 1.17                # the bays are this much wider than the hall's: its piers stand 9.94 m apart, these 11
LIGHTS = ((-11.1, 14.7, 12.7), (11.1, 14.7, 12.7))
# the hall's own parts: (names, the point of the hall that stands on the piece's `at`), each looking into the room along -x
BAY = (HALL + "Hall/bh_hall_walls", "BH hall window bay 018", (32., 16., 36.))
FIRE = (HALL + "Hall/bh_hall_fireplaces", "BH hall fireplace bay 002|BH hall fireplace bay logs 003", (32., 0., 16.114))
PIER = (HALL + "Hall/bh_hall_pilasters", "BH hall pilaster 093|BH hall pilaster capital 094", (32., 16., 50.914))
BISHOP = (HALL + "Hall/bh_hall_pilasters", "BH hall banner 090", (32., 16., 40.97))
KING = (HALL + "Hall/bh_hall_pilasters", "BH hall banner.001 097", (32., 16., 50.914))
CANDLES = (HALL + "B2/bh_table_ware", "BH0 candelabra E_LOD", (24.75, 4.42, 19.6))
GOBLET = (HALL + "B2/bh_table_ware", "BH0 goblet E_LOD", (23.9, 4.42, 22.6))
LUSTRE = (HALL + "Chandeliers/bh_chandelier_65", "", (0., 0., 0.))


class Hall(U.Upper):
    def __init__(self, kit):
        U.Upper.__init__(self, kit, STYLE, top=HIGH + .2)
        self.reach, self.beam = 3.3, False

    def wall(self, F, u0, u1, v0, v1, holes=(), mat=None, course=None, block=None, **k):
        """Flat: the hall's stone has its joints in its picture."""
        self.q.ashlar(F, u0, u1, v0, v1, mat or self.s.wall, course=1.6, block=3., depth=.0, r=.0, jitter=0., holes=holes, puff=0., pad=.03)

    def feet(self):
        for side in (-1, 1):
            lo, hi = sorted((side * 7.05, side * 9.44))
            self.dado(lo, hi)

    def over(self, F, v):
        """Over the royal door: the gold fan of the hall's own arch, the king's crown in it."""
        q = self.q
        y, r = U.CORNICE + U.HIGH + .1, 4.1
        h = Hole(0., r, y, y + .9)
        q.arch(F, h, .85, MARBLE, n=17, front=.26, reveal=.0, r=.05, course=1., key=.16, key_mat=GOLD)
        o = h.grown(.87)
        o.v0 = h.spring
        q.arch(F, h.grown(-.16), .17, GOLD, n=21, front=.2, reveal=0., r=.02, course=1.5)
        c = np.vstack([[(-r, h.v0)], h.curve(17), [(r, h.v0)]])
        A, mid = F.at(c[:, 0], c[:, 1], .05), F.at(0., y + .4, .05)
        q.faces(np.array([[mid, A[i], A[(i + 1) % len(A)]] for i in range(len(A))]), WOOD, out=F.w)
        q.cbox(F, -r - .95, r + .95, y - .14, y + .12, -.05, .34, WOOD, .04, skip="b")
        q.cbox(F, -r - .9, r + .9, y + .1, y + .18, -.05, .3, GOLD, .02, skip="b")
        # the fan: bars from the crown out to the rim, tied by two bows
        for i in range(11):
            a = math.pi * (i + .5) / 11
            d, m = np.array([math.cos(a), math.sin(a)]), np.array([-math.sin(a), math.cos(a)]) * .06
            quad = np.array([d * 1.25 - m, d * (r - .2) - m * 1.8, d * (r - .2) + m * 1.8, d * 1.25 + m]) + (0., h.spring)
            q._stone(F, quad, .19, .04, GOLD, .015)
            e = (r - .55) * d + (0., h.spring)
            q.ball(*F.at(e[0], e[1], .19), .13, GOLD, n=9)
        for k in (1.28, 2.55):
            a = np.linspace(0, math.pi, 21 if not q.low else 11)
            q.tube(F.at(np.cos(a) * k, h.spring + np.sin(a) * k, np.full(len(a), .14)), .075, GOLD, n=6)
        for s in (-1, 1):
            for k in (1.28, 2.55, r - .12):
                q.cbox(F, s * k - .06, s * k + .06, y + .1, h.spring, .04, .19, GOLD, .015, skip="bdt")
        self.crown(F, 0., y + .16, 1.7, w=.18)

    @staticmethod
    def emblem(q, F, v, size):
        """The upper gate's own crown, on any wall."""
        up = Hall.__new__(Hall)
        up.q, up.s = q, STYLE
        up.crown(F, 0., v, size, w=.12)


def front(q, up):
    """The wall over the teams' doors: their colours in an arch, a slim walnut pier at each end."""
    F = facing("s", U.FACE)
    for a in (-1, 1):
        x = a * P.GATE
        h = Hole(x, 1.75, 8.5, 11.6)
        q.arch(F, h, .5, MARBLE, n=13, front=.18, reveal=0., r=.04, course=.9, key=.1, key_mat=GOLD)
        q.arch(F, h.grown(-.1), .11, GOLD, n=15, front=.13, reveal=0., r=.012, course=1.2)
        c = np.vstack([[(x - 1.75, h.v0)], h.curve(13), [(x + 1.75, h.v0)]])
        A, mid = F.at(c[:, 0], c[:, 1], .04), F.at(x, 10.4, .04)
        q.faces(np.array([[mid, A[i], A[(i + 1) % len(A)]] for i in range(len(A))]), WOOD, out=F.w)
        q.cbox(F, x - 2.45, x + 2.45, 8.2, 8.5, -.05, .3, WOOD, .04, skip="b")
        q.cbox(F, x - 2.4, x + 2.4, 8.1, 8.2, -.05, .24, GOLD, .02, skip="b")
        # walnut piers up to the frieze: beside the great arch and at the hall's window
        for u, v0 in ((a * 7.35, 0.), (a * 15.3, 7.2)):
            U.pilaster(q, F, u, U.DADO if v0 == 0. else v0, TOP - .3, .36, .24, WOOD, GOLD, foot=v0 > 0.)
        q.cbox(F, *sorted((a * 7.0, a * 15.7)), TOP - .32, TOP + .3, -.05, .3, WOOD, .04, skip="b")
        q.cbox(F, *sorted((a * 7.0, a * 15.7)), TOP - .4, TOP - .3, -.05, .34, GOLD, .025, skip="b")


def strips(q):
    """The strip of floor between the bodies' faces and the walls."""
    up = facing("up", -.006)
    for s in (-1, 1):
        q.panel(up, *sorted((s * 21.9, s * (SIDE + .5))), .4, 24.9, DARK, cut=4.)
        q.panel(up, *sorted((s * 14.4, s * 22.)), 23.8, 24.9, DARK, cut=4.)
        q.panel(up, *sorted((s * 5.9, s * SIDE)), .3, 1.1, DARK, cut=4.)


def corners(q):
    """The wall itself where the hall's bays and piers leave it bare: beside the piers and over the windows."""
    F, N = facing("s", U.FACE + .12), facing("n", ENTRY - .02)
    for s in (-1, 1):
        q.panel(F, *sorted((s * 22.4, s * (SIDE + .3))), -.1, HIGH + .2, STONE)
        q.panel(F, *sorted((s * 15.2, s * (SIDE + .3))), TOP - .3, HIGH + .2, WOOD)
        W = facing("w" if s > 0 else "e", s * (SIDE + .02))
        for z0, z1 in ((ENTRY - .1, 1.6), (12.0, 13.2), (23.0, U.FACE + .3)):
            q.panel(W, z0, z1, -.1, HIGH, WOOD)
        q.panel(W, ENTRY - .1, U.FACE + .3, TOP - .3, HIGH + .2, WOOD)
        for a, b in ((9.0, 10.2), (12.0, 13.3), (20.2, 21.4), (22.2, SIDE + .3)):
            q.panel(N, *sorted((s * a, s * b)), -.1, HIGH + .2, WOOD)
    q.panel(N, -SIDE - .3, SIDE + .3, TOP - .3, HIGH + .2, WOOD)


def arms(q, side):
    """The king's arms over each fire: a crown in a wreath, gold on the runner's green, in a gilt frame."""
    F = facing("w" if side > 0 else "e", side * (SIDE - .15)).moved(HEARTH)
    wide, v0, v1 = 2.05, 6.72, 12.6
    q.panel(F, -wide, wide, v0, v1, "BH_Runner")
    for grow, thick, proud, mat, r in ((.42, .26, .16, WOOD, .04), (.2, .24, .24, GOLD, .07), (-.02, .07, .1, GOLD, .02)):
        a, b, c, d = -wide - grow, wide + grow, v0 - grow, v1 + grow
        for box in ((a, b, c, c + thick), (a, b, d - thick, d), (a, a + thick, c, d), (b - thick, b, c, d)):
            q.cbox(F, *box, -.12, proud, mat, r, skip="b")
    for u in (-wide - .1, wide + .1):
        for v in (v0 - .1, v1 + .1):
            U.flower(q, Frame(F.at(u, v, .2), F.u, F.v, F.w), .3, GOLD)
    mid = (v0 + v1) / 2 - .15
    n = 12 if not q.low else 8
    for s in (-1, 1):
        a = np.radians(np.linspace(-84, 62, 17))
        q.tube(F.at(np.cos(a) * 1.42 * s, mid + np.sin(a) * 1.62, np.full(len(a), .07)), .045, GOLD, n=5)
        for i in range(n):
            b = math.radians(-76 + 136 * i / (n - 1))
            root = np.array([math.cos(b) * 1.42 * s, mid + math.sin(b) * 1.62])
            along = np.array([-math.sin(b) * 1.42 * s, math.cos(b) * 1.62])
            along /= np.linalg.norm(along)
            for lean in (-1, 1):
                out = np.array([along[1], -along[0]]) * lean
                d = along * .8 + out * .6
                m = np.array([-d[1], d[0]])
                leaf = np.array([root, root + d * .2 - m * .085, root + d * .46, root + d * .2 + m * .085])
                q._stone(F, leaf, .1, .03, GOLD, .015)
    q.ball(*F.at(0., mid - 1.62, .1), .15, GOLD, n=11)
    Hall.emblem(q, F, mid - .72, 1.55)


def dish(q, F, u, v, w, r):
    """A plate stood on its edge against a wall: china, a gold rim, a gold flower in the well."""
    n = 26 if not q.low else 13
    a = np.linspace(0, 2 * math.pi, n + 1)
    ring = lambda k, d: F.at(u + np.cos(a) * r * k, v + np.sin(a) * r * k, np.full(n + 1, w + d))
    for k0, d0, k1, d1, mat in ((0., .02, .6, .025, CHINA), (.6, .025, .7, .06, CHINA), (.7, .06, .93, .1, CHINA), (.93, .1, 1., .115, GOLD)):
        q.grid(np.stack([ring(k0, d0), ring(k1, d1)]), mat, out=F.w)
    q.grid(np.stack([ring(1., .115), ring(.9, .0)]), GOLD, N=np.stack([np.cos(a)[:, None] * F.u + np.sin(a)[:, None] * F.v] * 2))
    U.flower(q, Frame(F.at(u, v, w + .02), F.u, F.v, F.w), r * .42, GOLD)


def sideboard(q, side):
    """A long walnut sideboard under the window, its front on the body's face, the king's plate on it."""
    F = facing("w" if side > 0 else "e", side * 22.02)
    z0, z1, high, back = 3.55, 10.65, 1.08, -.95
    q.cbox(F, z0 + .06, z1 - .06, -.05, .14, back, -.04, WOOD, .02, skip="bd")
    q.cbox(F, z0, z1, .12, high - .1, back, 0., WOOD, .03, skip="b")
    q.cbox(F, z0 - .05, z1 + .05, high - .1, high, back, .05, MARBLE, .03, skip="b")
    q.cbox(F, z0 - .02, z1 + .02, high - .15, high - .1, back, .03, GOLD, .015, skip="b")
    q.cbox(F, z0 - .02, z1 + .02, .12, .18, back, .03, GOLD, .015, skip="b")
    n = 6
    for i in range(n):
        a, b = z0 + (z1 - z0) * i / n + .1, z0 + (z1 - z0) * (i + 1) / n - .1
        for u0, u1, v0, v1 in ((a, b, .27, .32), (a, b, high - .28, high - .23), (a, a + .05, .27, high - .23), (b - .05, b, .27, high - .23)):
            q.cbox(F, u0, u1, v0, v1, -.02, .03, GOLD, .012, skip="b")
        q.stud(F, a + .16 if i % 2 else b - .16, .58, .0, .045, GOLD)
    mid = (z0 + z1) / 2
    for u, r in ((mid - 1.35, .42), (mid - .62, .5), (mid + .2 - .0, .56), (mid + 1.0, .5), (mid + 1.62, .42)):
        dish(q, F, u, high + r * .98, -.62, r)


def fender(q, side):
    """A brass rail before the fire."""
    x = side * 22.12
    for z in (HEARTH - 1.9, HEARTH, HEARTH + 1.9):
        q.lathe(x, z, [(.09, 0), (.09, .05), (.04, .1), (.035, .5), (.06, .56), (.02, .66)], GOLD, n=10)
    for y in (.12, .5):
        q.tube([(x, y, HEARTH - 1.9), (x, y, HEARTH + 1.9)], .028, GOLD, n=6)
    for i in range(12):
        z = HEARTH - 1.9 + 3.8 * (i + .5) / 12
        q.tube([(x, .12, z), (x, .5, z)], .014, GOLD, n=4)
    # The hall's mantel has its gilt lip and its walnut top on one plane: a thin board lies over both.
    F = facing("w" if side > 0 else "e", side * 23.2).moved(HEARTH)
    q.cbox(F, -3.3, 3.3, 4.545, 4.568, -.1, .665, WOOD, .008, skip="bd")


def entry(q):
    """Daylight behind the entry wall's windows (the banquet hall lies behind them), and the wall beside the arch one comes in by."""
    F, S = facing("n", ENTRY - .42), facing("s", .05)
    for a in (-1, 1):
        q.panel(F, a * 16.7 - 2., a * 16.7 + 2., 3.9, 13.2, "PRC_SkyPane")
        # the banquet hall's own end windows look out on the sky, as its others do, and not into this room
        q.panel(S, a * 15.55 - 2.05, a * 15.55 + 2.05, 3.9, 13.2, "PRC_SkyPane")
    # The arch is the hall's own exit, whose stone looks into the hall only: from here one saw past its ring (8 m, its middle at
    # 8.85 m) into the hall's roof. Up to the frieze, whose walnut goes over the whole wall.
    v = np.linspace(8.3, TOP - .28, 17 if not q.low else 9)
    ring = np.sqrt(7.9 ** 2 - np.maximum(0., v - 8.85) ** 2)
    N = facing("n", ENTRY + .05)
    for a in (-1, 1):
        rows = [np.stack([a * x, v], -1) for x in (ring, np.full(len(v), 9.35))]
        q.grid(np.stack([N.at(p[:, 0], p[:, 1], 0.) for p in rows]), STONE, out=(0, 0, 1), uv=np.stack(rows))


def outside(q):
    """What the windows beside the teams' doors look out on (12-25: one looked into the gallery behind the doors, whose walls
    have an inside only, and saw its lamps and beams stand in the air): the wing both teams go on through - its stone, a
    cornice, a window, a navy roof -, the passages to it and the terrace before it."""
    wall, eave = 29.97, 7.6
    S = facing("s", wall)
    for s in (-1, 1):
        q.panel(S, *sorted((s * 14.62, s * 22.2)), -.4, 7.5, STONE)
        q.panel(S, *sorted((s * 9.3, s * 14.62)), 6.1, 7.5, STONE)
        q.panel(facing("e" if s > 0 else "w", s * 14.62), 24.75, wall, -.4, 6.15, STONE)
        q.panel(facing("up", 6.15), *sorted((s * 9.3, s * 14.62)), 24.75, wall, MARBLE)
        q.cbox(S, *sorted((s * 14.58, s * 14.9)), 6.05, 6.3, 0., wall - 24.75, MARBLE, .03, skip="bf")
        q.cbox(S, *sorted((s * 9.3, s * 22.5)), 7.18, 7.7, -.05, .3, MARBLE, .05, skip="b")
        q.cbox(S, *sorted((s * 9.3, s * 22.4)), 7.0, 7.18, -.05, .16, MARBLE, .03, skip="b")
        for u in (15.35, 21.9):
            q.cbox(S, *sorted((s * u - .36, s * u + .36)), -.4, 7.0, -.05, .14, MARBLE, .04, skip="bdt")
        h = Hole(s * 18.62, .95, 2.7, 4.9)
        q.arch(S, h, .3, MARBLE, n=9, front=.14, reveal=0., r=.03, course=.55)
        U.lights(q, S, h, .02, U.NAVY)
        q.cbox(S, h.u - 1.3, h.u + 1.3, 2.5, 2.7, -.05, .22, MARBLE, .03, skip="b")
        q.cbox(S, h.u - .04, h.u + .04, 2.7, h.crown, .0, .07, GOLD, .015, skip="bdt")
        for v in (3.45, 4.2, 4.95):
            q.cbox(S, h.u - .95, h.u + .95, v - .035, v + .035, .0, .06, GOLD, .015, skip="blr")
        q.panel(facing("up", -.4), *sorted((s * 14.62, s * 32.)), 24.75, 36., STONE)
        # the roof's end
        q.slope((s * 22.7, eave, 29.55), (s * 22.7, eave, 35.95), (s * 19.6, eave + 2.7, 32.9), (s * 19.6, eave + 2.7, 32.9), U.NAVY, 6)
    for z in (29.55, 35.95):
        q.slope((-22.7, eave, z), (22.7, eave, z), (19.6, eave + 2.7, 32.9), (-19.6, eave + 2.7, 32.9), U.NAVY, 6)
    q.ridge((-19.6, eave + 2.76, 32.9), (19.6, eave + 2.76, 32.9), GOLD)
    for s in (-1, 1):
        for z in (29.55, 35.95):
            q.ridge((s * 22.7, eave + .04, z), (s * 19.6, eave + 2.76, 32.9), GOLD, r=.06)


def sign_post(q):
    """The game's name board: between two walnut posts with gold crowns, as the hall's banners hang."""
    for x in (-2.9, 2.9):
        q.box(x - .28, x + .28, -3.9, -3.72, -.28, .28, WOOD, .03, skip="d")
        q.box(x - .22, x + .22, -3.74, -3.4, -.22, .22, WOOD, .02, skip="d")
        q.box(x - .25, x + .25, -3.42, -3.34, -.25, .25, GOLD, .02)
        q.box(x - .13, x + .13, -3.36, .92, -.13, .13, WOOD, .02, skip="d")
        for y in (-1.2, .55):
            q.box(x - .16, x + .16, y, y + .08, -.16, .16, GOLD, .015)
        q.lathe(x, 0., [(.14, 0), (.24, .05), (.24, .12), (.12, .18), (.2, .34), (.2, .42), (.05, .5), (.09, .6), (.01, .7)], GOLD, y=.9, n=14)
    q.tube([(-2.85, .34, 0.), (2.85, .34, 0.)], .055, GOLD, n=8)
    for x in (-1.9, 1.9):
        q.box(x - .025, x + .025, -.95, .32, -.025, .025, GOLD, .008)


def build(lod):
    q = K.Kit(lod)
    up = Hall(q)
    up.build(lambda self, side, lo, hi: None)
    q.part("Front")
    front(q, up)
    q.part("Strips")
    strips(q)
    q.part("Entry")
    entry(q)
    for side, name in ((-1, "W"), (1, "E")):
        q.part("Sideboard" + name)
        sideboard(q, side)
        fender(q, side)
        q.part("Arms" + name)
        arms(q, side)
    q.part("Corners")
    corners(q)
    q.part("Outside")
    outside(q)
    q.part("Rods")
    for x, y, z in LIGHTS:
        q.tube([(x, y - .1, z), (x, 17.8, z)], .05, GOLD, n=6)
        q.lathe(x, z, [(.05, -.5), (.3, -.36), (.62, -.12), (.66, .0)], GOLD, y=17.72, n=20)
    q.part("SignPost")
    sign_post(q)
    return q


def hall_piece(name, donor, at, yaw, scale, lod=.9, cull=.02):
    model, part, pivot = donor
    p = {"name": name, "model": model, "part": part, "at": list(at), "yaw": yaw, "scale": list(scale), "pivot": list(pivot), "lod": lod, "cull": cull}
    return {k: v for k, v in p.items() if v != ""}


def turned(p, yaw):
    """A point of a piece (after its scale) turned with it about y, as Unity turns."""
    a = math.radians(yaw)
    return p[0] * math.cos(a) + p[2] * math.sin(a), p[1], -p[0] * math.sin(a) + p[2] * math.cos(a)


def layout(parts):
    pieces = []
    for p in parts:
        if p == "SignPost":
            continue
        piece = {"name": p, "model": MODEL, "part": p, "lod": .3, "cull": .01}
        if p in ("Entry", "Strips", "Corners", "Outside", "Rods"):
            piece["still"] = True
        pieces.append(piece)
    # the hall's ceiling: six coffers by three
    pieces.append({"name": "Ceiling", "model": HALL + "Hall/bh_hall_ceiling", "part": "|".join("BH hall ceiling coffer %03d" % (9 * c + r) for c in range(1, 7) for r in (6, 7, 8)),
                   "at": [0., 0., .5], "scale": [.958, 1., 1.007], "pivot": [0., 16., 48.], "lod": .6, "still": True})
    for side, name, yaw in ((1, "E", 0.), (-1, "W", 180.)):
        x = side * SIDE
        pieces.append(hall_piece("Window " + name, BAY, (x, 0., WINDOW), yaw, (1., 1., WIDER), .7))
        pieces.append(hall_piece("Hearth " + name, FIRE, (x, 0., HEARTH), yaw, (1., 1., WIDER), .7))
        for i, z in enumerate(PIERS):
            pieces.append(hall_piece("Pier %s%d" % (name, i), PIER, (x, 0., z), yaw, (.5, 1., 1.)))
            pieces.append(hall_piece("Banner %s%d" % (name, i), KING if i == 1 else BISHOP, (x, 0., z), yaw, (.5, 1., 1.)))
        pieces.append(hall_piece("Front window " + name, BAY, (side * 18.95, 0., 24.62), -90., (.5, 1., 1.), .7))
        # as flat as the piers beside it: at .6 its back stood in the banquet hall's own end window, before the glass
        pieces.append(hall_piece("Entry window " + name, BAY, (side * 16.7, 0., ENTRY), 90., (.3, 1., 1.), .7))
        for i, u in enumerate((11.1, 22.3)):
            pieces.append(hall_piece("Entry pier %s%d" % (name, i), PIER, (side * u, 0., ENTRY), 90., (.3, 1., 1.)))
            pieces.append(hall_piece("Entry banner %s%d" % (name, i), KING if i == 0 else BISHOP, (side * u, 0., ENTRY), 90., (.3, 1., 1.)))
        for i, z in enumerate((4.35, 9.85)):
            pieces.append(hall_piece("Candelabra %s%d" % (name, i), CANDLES, (side * 22.47, 1.08, z), yaw, (.62, .62, .62), .2))
        for i, z in enumerate((5.35, 8.95)):
            pieces.append(hall_piece("Goblet %s%d" % (name, i), GOBLET, (side * 22.35, 1.08, z), yaw, (.5, .5, .5), .15))
    lamps = P.gallery_lamps()
    wicks = borrow.wicks("Assets/Resources/" + LUSTRE[0] + ".fbx", "BH chandelier 6.5 candles (lit).001 001_LOD0", "black")
    for i, (x, y, z) in enumerate(LIGHTS):
        pieces.append(dict(hall_piece("Chandelier %d" % i, LUSTRE, (x, y, z), 0., (1., 1., 1.), .35), still=True))
        lamps.append({"at": [x, y - 4.2, z], "range": 18., "light": 2.4, "flame": 0., "color": [1., .84, .62]})
        lamps += [{"at": [round(x + w[0], 3), round(y + w[1] + .07, 3), round(z + w[2], 3)], "range": 0., "light": 0., "flame": .24} for w in wicks]
    wicks = borrow.wicks("Assets/Resources/" + CANDLES[0] + ".fbx", "BH0 candelabra E_LOD0", "black")
    for side in (-1, 1):
        for i, z in enumerate((4.35, 9.85)):
            for j, w in enumerate(wicks):
                p = turned([(w[k] - CANDLES[2][k]) * .62 for k in range(3)], 0. if side > 0 else 180.)
                lamps.append({"at": [round(side * 22.47 + p[0], 3), round(1.08 + p[1] + .05, 3), round(z + p[2], 3)], "range": 8., "light": 1.2 if j == 0 and i == 1 else 0., "flame": .18})
    M = "BanquetHall/Materials/"
    floor = {"pattern": "grid", "slab": [2.4, 2.4], "joint": .012, "bevel": .008, "sink": .01, "stones": [M + LIGHT], "border": M + DARK, "borderWidth": .5, "grout": M + DARK, "curb": M + MARBLE,
             "pit": M + STONE, "uv": 1., "curbUv": 1., "carpet": M + "BH_Runner", "carpetEdge": M + GOLD, "carpetHalf": 1.6, "carpetEdgeWidth": .15}
    posts = K.sign_posts(.16, 5.1)
    slots = [{"slot": "BH | " + a, "file": M + "BH_" + b} for a, b in (("walnut", "Walnut"), ("gold", "Gold"), ("stone", "Stone"), ("marble", "Marble"), ("crystal", "Crystal"), ("linen", "Linen"), ("wax", "Wax"),
                                                                        ("piece_black", "Ebony"), ("emerald", "Emerald"), ("china", "China"))]
    return {"id": COURT, "place": "왕의 응접 홀", "indoor": True, "trims": [{"name": "BH hall window bay.002", "to": .35}],
            # the way out's stone behind its walnut, the balcony's foot under its marble
            "shifts": [{"name": "BH hall north exit back 044", "grow": [1.0012, 1.0012, 1.]}, {"name": "BH hall panel bay.003 043", "by": [0., -.004, 0.]}],
            "materials": slots, "pieces": pieces, "bodies": posts, "lamps": lamps,
            "fires": [{"at": [24.19, .45, HEARTH], "yaw": 0.}, {"at": [-24.19, .45, HEARTH], "yaw": 180.}],
            "banners": [], "pennant": {"at": [12., 13.0, 24.1], "width": 2.5, "height": 3.3}, "floor": floor, "signPost": {"model": MODEL, "part": "SignPost"},
            # out of the front windows, over the wing's roof (7.6 m), one sees the sky and not the next section's outside
            "skies": [{"min": [-90., 7.66, 36.3], "max": [90., 75., 36.3]}]}


if __name__ == "__main__":
    kits = [build(0), build(1)]
    count = K.save_fbx("%s/%s/%s.fbx" % (K.OUT, COURT, COURT), kits, colours=False)
    print("  ".join("%s %d" % i for i in count.items()))
    K.save_layout(COURT, layout(list(kits[0].parts)))
