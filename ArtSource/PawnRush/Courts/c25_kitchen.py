# R1178: the court at the end of 2-5 the royal kitchen: "왕실 배선 홀", the servery where the king's dishes wait to go up.
#   python c25_kitchen.py
#
# Through the kitchen's great doors its brick vaults go on over one wide hall: the same red brick between rubble quoins, barred
# windows high up, flagstones. On either side an arcade over a counter, and behind it what a palace eats: casks, hams and
# flour, copper, a roast before the fire, the lift that takes the dishes up. At its end the door they are carried through.
import math

import numpy as np

import court_kit as K
import palace_front as P
import rough as R
import upper_gate as U
from court_kit import Frame, Hole, facing, norm

COURT = "C25_Kitchen"
MODEL = "PawnRushCourts/%s/%s" % (COURT, COURT)
PROPS, SERVING, FLAG = "RoyalKitchen/Models/K2/RK_K2_Props", "RoyalKitchen/Models/K3/K3_serving", "RK_Flagstone"
STONE, BRICK, OAK, IRON, GOLD, BRASS, COPPER, SOOT, PLASTER, CHINA = "RK_Stone", "RK_Brick", "RK_Oak", "RK_Iron", "RK_Gold", "RK_Brass", "RK_Copper", "RK_Soot", "RK_Plaster", "RK_Glaze"
STYLE = U.Style(wall=BRICK, trim=STONE, plinth=STONE, band=STONE, accent=STONE, roof=U.NAVY, ridge=BRASS, gold=BRASS, wood=OAK, iron=IRON, glass="PRC_SkyPane", dark="PR_Cor_ShadeBrown",
                ceiling=PLASTER, cloth=U.NAVY, candle="BH_Wax", runner=(U.NAVY, BRASS), field=PLASTER, r=.05)
SIDE, BACK, ENTRY = 22.02, 26.2, .45     # the arcade's face, the rooms' back wall, the entry wall
BAYS, PIERS = (4.6, 12.3, 20.0), (.75, 8.45, 16.15, 23.85)
SPRING, RISE = U.CORNICE + U.HIGH, 7.6
CROSS = 7.5                              # where the arches across the vault stand
LIGHTS = ((-15., 9.0, 12.4), (15., 9.0, 12.4))
VAULTS = [R.Groin(a, b, ENTRY, U.FACE, SPRING, RISE) for a, b in ((-SIDE - .5, -CROSS), (-CROSS, CROSS), (CROSS, SIDE + .5))]


class Servery(U.Upper):
    def wall(self, F, u0, u1, v0, v1, holes=(), mat=None, course=None, block=None, **k):
        """Flat: brick and rubble have their joints in their pictures."""
        self.q.ashlar(F, u0, u1, v0, v1, mat or self.s.wall, course=1.6, block=3., depth=.0, r=.0, jitter=0., holes=holes, puff=0., pad=.03)

    def over(self, F, v):
        """The crown in its sun on a plastered field, under the middle vault."""
        q = self.q
        h = Hole(0., 3.3, SPRING + .1, SPRING + 1.5)
        q.arch(F, h, .7, STONE, n=15, front=.22, reveal=0., r=.05, course=.9, key=.12)
        U.lights(q, F, h, .04, PLASTER)
        q.cbox(F, -4.3, 4.3, SPRING - .06, SPRING + .16, -.1, .32, STONE, .05, skip="b")
        self.rays(F, 0., v + .3, .9, 2.75, .08, BRASS, n=21)
        self.crown(F, 0., v, 1.7, w=.12)


def ends(up, side, lo, hi):
    """Beside the teams' doors: brick between quoins, a barred window."""
    q, F = up.q, up.F
    h = Hole(side * 19.3, 1.35, 2.9, 4.7)
    up.wall(F, lo, hi, 0., SPRING, [h])
    R.barred(q, F, h, STONE, IRON, "PRC_SkyPane")
    for u in (16.75, 21.9):
        R.quoins(q, F, side * u, U.DADO, U.CORNICE, STONE)


def arcade(q, up, side):
    """Three arches over a counter, a room behind each."""
    F = facing("w" if side > 0 else "e", side * SIDE)
    holes = [Hole(z, 2.7, 1.12, 3.75, rise=2.35) for z in BAYS]
    up.wall(F, ENTRY - .1, U.FACE + .1, 0., SPRING, holes)
    for h in holes:
        q.arch(F, h, .62, STONE, n=13, front=.1, reveal=.9, r=.06, course=.8, key=.1)
        a, b = h.u - h.half, h.u + h.half
        # the counter: oak doors with iron straps under a thick stone top
        q.cbox(F, a - .1, b + .1, .0, .16, -.8, .04, STONE, .03, skip="bd")
        q.cbox(F, a - .1, b + .1, .14, .98, -.8, -.02, OAK, .02, skip="bd")
        q.cbox(F, a - .1, b + .1, .96, 1.12, -.95, .08, STONE, .035, skip="b", puff=.2)
        n = 5
        for i in range(n):
            u0, u1 = a + (b - a) * i / n + .06, a + (b - a) * (i + 1) / n - .06
            q.cbox(F, u0, u1, .22, .9, -.05, .03, OAK, .025, skip="b")
            for v in (.34, .74):
                q.cbox(F, u0 + .04, u1 - .2, v, v + .07, .02, .05, IRON, .012, skip="b")
            q.stud(F, u1 - .12, .56, .03, .045, BRASS)
    for z in PIERS:
        R.quoins(q, F, z, 0., U.CORNICE, STONE, wide=(1.0, .72), sides=(z > 1., z < 23.))
    R.band(q, [(side * SIDE, ENTRY), (side * SIDE, U.FACE)], U.CORNICE, U.HIGH, STONE, side=-side)
    # the rooms: back wall, ends, ceiling of planks on two beams, floor
    B = facing("w" if side > 0 else "e", side * BACK)
    x0, x1 = sorted((side * (SIDE + .88), side * BACK))
    for h in holes:
        z0, z1 = h.u - 3.35, h.u + 3.35
        q.panel(B, z0, z1, -.05, 6.9, BRICK, cut=3.)
        for way, z in (("n", z0), ("s", z1)):
            q.panel(facing(way, z), x0 - .05, x1 + .05, -.05, 6.9, BRICK, cut=3.)
        q.panel(facing("up", .0), x0 - .2, x1 + .1, z0, z1, FLAG)
        q.panel(facing("down", 6.55), x0 - .2, x1 + .1, z0, z1, OAK)
        for z in (h.u - 1.7, h.u + 1.7):
            q.box(x0 - .1, x1 + .1, 6.2, 6.6, z - .16, z + .16, OAK, .03, skip="lrt")


def hearth(q):
    """The middle room of the east side: a chimney of sooty stone, its fire on iron dogs, a roast on the spit before it."""
    z, x = BAYS[1], BACK - 1.15
    F = facing("w", x)
    h = Hole(z, 1.55, .35, 1.5, rise=1.0)
    q.ashlar(F, z - 2.5, z + 2.5, 0., 6.5, SOOT, course=1.6, block=3., depth=0., r=0., jitter=0., holes=[h], puff=0., pad=.03)
    q.arch(F, h, .5, STONE, n=11, front=.14, reveal=1.0, r=.05, course=.7, key=.12, soffit=SOOT)
    q.panel(facing("w", BACK - .06), z - 1.7, z + 1.7, .2, 2.7, SOOT)
    q.box(x - .5, BACK, 0., .35, z - 2.0, z + 2.0, STONE, .05, skip="dr")
    q.box(x - .42, x + .1, 3.0, 3.3, z - 2.6, z + 2.6, STONE, .05, skip="r")
    for a in (-1, 1):
        q.cbox(facing("s", z - 2.5) if a < 0 else facing("n", z + 2.5), x, BACK, 0., 6.5, -.1, 0., SOOT, .02, skip="blrtd")
        q.box(x - .38, x + .05, 2.3, 3.0, z + a * 2.1 - .2, z + a * 2.1 + .2, STONE, .06, skip="rt")
        q.tube([(x - .75, .1, z + a * 1.55), (x - .75, 1.55, z + a * 1.55)], .05, IRON, n=6)
        q.tube([(x - .75, 1.5, z + a * 1.55), (x - .95, 1.62, z + a * 1.55)], .04, IRON, n=5)
    q.tube([(x - .82, 1.6, z - 1.9), (x - .82, 1.6, z + 1.9)], .035, IRON, n=6)
    # logs and the grate
    for i, (dx, dz, a) in enumerate(((.25, -.35, .2), (.5, .1, -.15), (.3, .45, .1), (.42, -.05, .5))):
        c, s = math.cos(a), math.sin(a)
        q.tube([(x + dx - s * .6, .52 + .13 * (i == 3), z + dz - c * .6), (x + dx + s * .6, .5 + .15 * (i == 3), z + dz + c * .6)], .1, OAK, n=7)


def plates(q, F, u, v, r):
    """A plate on its edge, china with a gold rim."""
    n = 18 if not q.low else 9
    a = np.linspace(0, 2 * math.pi, n + 1)
    ring = lambda k, d: F.at(u + np.cos(a) * r * k, v + np.sin(a) * r * k, np.full(n + 1, d))
    for k0, d0, k1, d1, mat in ((0., .03, .62, .03, CHINA), (.62, .03, .93, .09, CHINA), (.93, .09, 1., .1, GOLD)):
        q.grid(np.stack([ring(k0, d0), ring(k1, d1)]), mat, out=F.w)


def dresser(q, side, z):
    """Shelves to the ceiling with the palace's plates standing on them."""
    F = facing("w" if side > 0 else "e", side * (BACK - .62))
    w = 2.75
    for a in (-1, 1):
        q.cbox(F, *sorted((z + a * w, z + a * (w - .16))), 0., 5.9, -.6, .0, OAK, .025, skip="b")
    q.cbox(F, z - w - .12, z + w + .12, 5.85, 6.1, -.6, .12, OAK, .04, skip="b")
    q.cbox(F, z - w, z + w, .0, 1.5, -.6, .02, OAK, .025, skip="b")
    for i in range(4):
        u0, u1 = z - w + i * w / 2 + .08, z - w + (i + 1) * w / 2 - .08
        q.cbox(F, u0, u1, .2, 1.3, -.02, .06, OAK, .03, skip="b")
        q.stud(F, (u0 + u1) / 2, .78, .06, .05, BRASS)
    for j, v in enumerate((1.5, 2.95, 4.4)):
        q.cbox(F, z - w, z + w, v - .05, v + .05, -.6, .06, OAK, .02, skip="b")
        q.tube([F.at(z - w, v + .3, .0), F.at(z + w, v + .3, .0)], .022, BRASS, n=5)
        n = 5 if j else 4
        for i in range(n):
            plates(q, F.moved(w=-.36), z - w + 2 * w * (i + .5) / n, v + .62, .5 if j else .56)


def entry_wall(q, up):
    """Round the kitchen's own arch: brick, quoins, a barred window over each side, great leaves folded back."""
    F = facing("n", ENTRY)
    door = Hole(0., 7.35, 0., 3.4, rise=4.35)
    wins = [Hole(a * 15.2, 1.3, 4.6, 6.0) for a in (-1, 1)]
    up.wall(F, -SIDE - .9, SIDE + .9, 0., SPRING, [door] + wins)
    s = door.curve(17)
    G = np.stack([F.at(s[:, 0], s[:, 1], 0.), F.at(s[:, 0], s[:, 1], -.4)])
    q.grid(G, STONE, out=(0, -1, 0))
    for h in wins:
        R.barred(q, F, h, STONE, IRON, "PRC_SkyPane")
    for a in (-1, 1):
        for x in (11.0, 19.6):
            R.quoins(q, F, a * x, 0., U.CORNICE, STONE)
        R.quoins(q, F, a * 21.9, 0., U.CORNICE, STONE, sides=(a > 0, a < 0))
    R.band(q, [(SIDE, ENTRY), (-SIDE, ENTRY)], U.CORNICE, U.HIGH, STONE, side=-1)


def vaults(q):
    for g in VAULTS:
        g.webs(q, BRICK)
    for g in VAULTS:
        for way in (-1, 1):
            p, n = g.diagonal(way)
            R.rib(q, p, n, .26, .34, STONE, 24)
    for x in (-CROSS, CROSS):
        p, n = VAULTS[1].length(x)
        R.rib(q, p, n, .46, .5, STONE, 22)
    for x in (-SIDE - .35, SIDE + .35):
        p, n = VAULTS[1].length(x)
        R.rib(q, p, n, .4, .3, STONE, 20)
    for g in VAULTS:
        for z in (ENTRY + .15, U.FACE - .15):
            p, n = g.across(z)
            R.rib(q, p, n, .32, .28, STONE, 16)
        x, y, z = g.cx, g.y0 + g.rise, g.cz
        q.lathe(x, z, [(.05, -.75), (.3, -.7), (.42, -.55), (.62, -.42), (.66, -.2), (.5, .0)], STONE, y=y, n=14)
    # the stones the ribs stand on
    for x in (-SIDE - .1, -CROSS, CROSS, SIDE + .1):
        for z in (ENTRY, U.FACE):
            s = 1 if z < 10 else -1
            for k, (h, r) in enumerate(((.0, .75), (-.42, .55), (-.8, .34))):
                q.box(x - r, x + r, SPRING + h - .4, SPRING + h + .02, *sorted((z - s * .2, z + s * r * 1.05)), STONE, .06, skip="b" if s > 0 else "f")


def gables(q):
    """The walls under the vaults: brick, windows with bars high in the two sides, the teams' colours over their doors."""
    S, N = facing("s", U.FACE), facing("n", ENTRY)
    for g in VAULTS:
        line = lambda u: g.along((u - g.cx) / g.hx) + .1
        for F in (S, N):
            R.gable(q, F, g.cx - g.hx, g.cx + g.hx, SPRING - .1, line, BRICK, w=-.004)      # behind the wall's own top
    for a in (-1, 1):
        h = Hole(a * P.GATE, 1.7, SPRING + .45, SPRING + 2.5)
        q.arch(S, h, .5, STONE, n=11, front=.16, reveal=0., r=.05, course=.8, key=.08)
        U.lights(q, S, h, .04, PLASTER)
        q.cbox(S, a * P.GATE - 2.4, a * P.GATE + 2.4, SPRING + .15, SPRING + .48, -.1, .28, STONE, .05, skip="b", puff=.3)
        F = facing("w" if a > 0 else "e", a * (SIDE + .3))
        g = VAULTS[1]
        R.gable(q, F, ENTRY, U.FACE, SPRING - .1, lambda u: g.along((u - g.cz) / g.hz) + .1, BRICK)
        for z, half, top in ((6.2, 1.15, 11.4), (g.cz, 1.5, 12.3), (18.6, 1.15, 11.4)):
            w = Hole(z, half, 9.6, top)
            R.barred(q, F.moved(w=.02), w, STONE, IRON, "PRC_SkyPane", deep=.0)


def ring_light(q, x, y, z, top):
    """An iron wheel of candles on chains, as over the kitchen's tables."""
    r = 1.55
    a = np.linspace(0, 2 * math.pi, 25 if not q.low else 13)
    for dy, k in ((0., .06), (.24, .045)):
        q.tube(np.stack([x + np.cos(a) * r, np.full(len(a), y + dy), z + np.sin(a) * r], -1), k, IRON, n=5)
    for i in range(12):
        t = 2 * math.pi * i / 12
        px, pz = x + math.cos(t) * r, z + math.sin(t) * r
        q.lathe(px, pz, [(.03, .2), (.16, .28), (.17, .34), (.06, .34)], IRON, y=y, n=9)
        q.lathe(px, pz, [(.055, .33), (.055, .72), (.01, .74)], "BH_Wax", y=y, n=6)
        if i % 3 == 0:
            q.tube([(px, y + .24, pz), (x, y + 2.2, z)], .028, IRON, n=4)
            q.tube([(px, y, pz), (2 * x - px, y, 2 * z - pz)], .04, IRON, n=4)
    q.ball(x, y + 2.2, z, .13, BRASS, n=9)
    q.tube([(x, y + 2.2, z), (x, top, z)], .04, IRON, n=5)


def ring_flames(x, y, z):
    r, out = 1.55, [{"at": [x, y + .5, z], "range": 18., "light": 2.5, "flame": 0., "color": [1., .8, .55]}]
    for i in range(12):
        t = 2 * math.pi * i / 12
        out.append({"at": [round(x + math.cos(t) * r, 3), round(y + .84, 3), round(z + math.sin(t) * r, 3)], "range": 0., "light": 0., "flame": .26})
    return out


def sign_post(q):
    """The game's board hung between two oak posts in stone feet, an iron strap at each end."""
    for x in (-2.9, 2.9):
        q.box(x - .34, x + .34, -3.9, -3.5, -.34, .34, STONE, .06, skip="d")
        q.box(x - .16, x + .16, -3.52, 1.0, -.16, .16, OAK, .03, skip="d")
        for y in (-3.2, -.8, .62):
            q.box(x - .19, x + .19, y, y + .12, -.19, .19, IRON, .015)
        q.box(x - .24, x + .24, .98, 1.1, -.24, .24, IRON, .03)
        q.ball(x, 1.24, 0., .15, BRASS, n=10)
    q.box(-2.9, 2.9, .26, .46, -.09, .09, OAK, .025, skip="lr")
    for x in (-1.9, 1.9):
        q.box(x - .03, x + .03, -.95, .3, -.03, .03, IRON, .008)


def build(lod):
    q = K.Kit(lod)
    up = Servery(q, STYLE, top=SPRING + .1)
    up.build(ends)
    for side, name in ((-1, "W"), (1, "E")):
        q.part("Arcade" + name)
        arcade(q, up, side)
    q.part("Hearth")
    hearth(q)
    q.part("Dresser")
    dresser(q, -1, BAYS[2])
    q.part("Entry")
    entry_wall(q, up)
    q.part("Vaults")
    vaults(q)
    q.part("Gables")
    gables(q)
    q.part("Rings")
    for x, y, z in LIGHTS:
        ring_light(q, x, y, z, SPRING + RISE - .6)
    q.part("SignPost")
    sign_post(q)
    return q


def prop(name, part, at, yaw, scale, pivot, model=PROPS, lod=0.):
    s = list(scale) if isinstance(scale, (tuple, list)) else [scale] * 3
    p = {"name": name, "model": model, "part": part, "at": list(at), "yaw": yaw, "scale": s, "pivot": list(pivot), "cull": .02}
    if lod:
        p["lod"] = lod
    return p


def stores():
    """What the kitchen's own models put into the rooms (each looks out of the kitchen's east wall, along -x)."""
    E, W, back = 0., 180., BACK - .02
    barrel = ("RK barrel (Knight Stables).001", (48.5, 0., 52.))
    crate, stack = ("RK crate (Knight Stables).001", (44.6, 0., 52.3)), ("RK crate (Knight Stables).002", (44.7, 2.4, 52.2))
    sacks = [("RK flour sack.00%d" % i, p) for i, p in ((1, (2.4, 0., 57.8)), (2, (4.45, 0., 58.1)), (3, (3.9, 0., 56.3)))]
    out = []
    # east 1: casks under the hams
    for i, (x, y, z, k) in enumerate(((24.9, 0., 2.6, .74), (25.1, 0., 4.6, .8), (24.8, 0., 6.7, .74), (25.2, 2.38, 3.6, .66))):
        out.append(prop("Cask %d" % i, barrel[0], (x, y, z), 40. * i, k, barrel[1]))
    out.append(prop("Hams", "RK ham rack.001", (back, 3.6, 5.6), E, .8, (51.9, 10.3, 4.2)))
    # east 2: the roast before the fire, copper over it
    out.append(prop("Roast", "", (BACK - 1.97, 1.6, BAYS[1]), 90., .42, (0., 0., 0.), "RoyalKitchen/Models/K3/K3_roast", .3))
    out.append(prop("Pots", "RK pot shelf.001", (BACK - 1.16, 3.5, BAYS[1]), E, .55, (51.9, 10.0, 38.85)))
    # east 3: copper pans, crates
    out.append(prop("Pans", "RK copper pan rack.001", (back, 2.9, BAYS[2]), E, .78, (51.9, 8.9, 65.0)))
    out.append(prop("Crate 0", crate[0], (24.9, 0., 18.3), 10., .62, crate[1]))
    out.append(prop("Crate 1", crate[0], (25.0, 0., 20.2), -8., .62, crate[1]))
    out.append(prop("Crate 2", stack[0], (24.95, 1.5, 19.2), 24., .56, stack[1]))
    out.append(prop("Basket", "RK vegetable basket.001", (24.8, 0., 22.0), 30., .5, (8.55, 0., 58.95)))
    # west 1: flour, herbs and garlic drying
    for i, (z, k) in enumerate(((3.0, .74), (4.7, .8), (6.3, .74))):
        out.append(prop("Flour %d" % i, sacks[i][0], (-24.7, 0., z), 180. + 25 * (i - 1), k, sacks[i][1]))
    out.append(prop("Herbs", "RK dried herbs.001|RK dried herbs (lavender).001|RK garlic braid.001", (-back, 3.3, BAYS[0] + 1.2), W, .95, (52.05, 10.9, 12.8)))
    out.append(prop("Hams W", "RK ham rack.002", (-back, 3.7, BAYS[0] - 1.6), W, .62, (51.9, 10.3, 21.5)))
    # west 2: the lift that takes the dishes up
    out.append(prop("Lift", "K3 serving lift", (-back, 0., BAYS[1]), E, (.5, .76, .8), (-38.2, 16.2, 109.), SERVING))
    # the covered dishes on the counters
    out.append(prop("Bread", "RK bread basket.001", (-24.0, 0., 7.0), 200., .42, (25., 0., 57.4)))
    return out


def layout(parts):
    pieces = []
    for p in parts:
        if p == "SignPost":
            continue
        piece = {"name": p, "model": MODEL, "part": p, "lod": .3, "cull": .01}
        if p in ("Vaults", "Entry", "Gables", "Rings"):
            piece["still"] = True
        pieces.append(piece)
    pieces += stores()
    lamps = P.gallery_lamps()
    for x, y, z in LIGHTS:
        lamps += ring_flames(x, y, z)
    lamps.append({"at": [BACK - 1.6, 1.4, BAYS[1]], "range": 13., "light": 3.2, "flame": 0., "color": [1., .55, .25]})
    for x, z in ((24.4, BAYS[0]), (24.4, BAYS[2]), (-24.4, BAYS[0]), (-24.0, BAYS[1]), (-24.0, BAYS[2])):
        lamps.append({"at": [x, 4.9, z], "range": 7., "light": 1.6, "flame": 0., "color": [1., .78, .52]})
    M = "RoyalKitchen/Materials/"
    floor = {"pattern": "grid", "slab": [3., 3.], "joint": .01, "bevel": .006, "sink": .01, "stones": [M + FLAG], "border": M + STONE, "borderWidth": .6, "grout": M + SOOT, "curb": M + STONE,
             "pit": M + STONE, "uv": 1., "curbUv": 1.}
    # the kitchen's own north wall reaches z .4, so the way in is deeper than the games' own
    bodies = [{"name": "Court entry", "min": [min(a, b), -1., -.9], "max": [max(a, b), 12., ENTRY], "when": 1} for a, b in ((-22.9, -6.), (6., 22.9))]
    bodies += [{"name": "Sign post", "min": [x - .2, .3, 4.0], "max": [x + .2, 5.1, 4.4], "unseen": True, "when": 1} for x in (-14.9, -9.1, 9.1, 14.9)]
    names = {"stone": "Stone", "brick": "Brick", "oak": "Oak", "iron": "Iron", "gold": "Gold", "brass": "Brass", "copper": "Copper", "soot": "Soot", "plaster": "Plaster", "glaze": "Glaze", "flagstone": "Flagstone",
             "leather": "Leather", "twine": "Twine", "roast": "Roast", "wetstone": "WetStone", "blade": "Blade", "leek": "Leek", "food": "Food", "k2 wicker": "K2_Wicker", "k2 cane": "K2_Cane", "k2 crust": "K2_Crust",
             "k2 flour": "K2_Flour", "k2 garlic": "K2_Garlic", "k2 ham skin": "K2_HamSkin", "k2 ham cut": "K2_HamCut", "k2 herb leaf": "K2_HerbLeaf", "k2 lavender": "K2_Lavender", "k2 cabbage": "K2_Cabbage",
             "k2 cabbage leaf": "K2_CabbageLeaf", "k2 cabbage outer": "K2_CabbageOuter", "k2 onion": "K2_Onion", "k2 leek": "K2_Leek", "k2 leek white": "K2_LeekWhite", "k2 leek cut": "K2_LeekCut", "k2 leek skin": "K2_LeekSkin"}
    slots = [{"slot": s, "file": M + s} for s in (STONE, BRICK, OAK, IRON, GOLD, BRASS, COPPER, SOOT, PLASTER, CHINA, FLAG)] + [{"slot": "RK | " + a, "file": M + "RK_" + b} for a, b in names.items()]
    return {"id": COURT, "place": "왕실 배선 홀", "indoor": True, "opens": ["K3 exit doors"], "materials": slots, "pieces": pieces, "bodies": bodies, "lamps": lamps, "banners": [],
            "fires": [{"at": [BACK - .72, .42, BAYS[1]], "yaw": 0.}],
            "pennant": {"at": [12., SPRING + 3.85, 24.1], "width": 2.2, "height": 2.9}, "floor": floor, "signPost": {"model": MODEL, "part": "SignPost"}}


if __name__ == "__main__":
    kits = [build(0), build(1)]
    count = K.save_fbx("%s/%s/%s.fbx" % (K.OUT, COURT, COURT), kits, colours=False)
    print("  ".join("%s %d" % i for i in count.items()))
    K.save_layout(COURT, layout(list(kits[0].parts)))
