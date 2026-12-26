"""Sheet A03: the yard - sieves on their shaft, the claw gantries, pits, raw stones, railings (R1123, 12-22)."""
import math, random
import jw_kit as k
from jw_kit import B, Matrix, move, rot, arc, Vector
import jw_a01 as w
import jw_a02 as l


def rivets(b, p, q, n, r, up, slot="brass"):
    p, q = Vector(p), Vector(q)
    for i in range(n):
        with b.at(k.axis_z(p.lerp(q, (i + .5) / n), up)):
            b.lathe([(r, 0), (r * .9, r * .45), (r * .5, r * .75), (0, r * .85)], slot, 8)


# ------------------------------------------------------------------ the sieve (A03 1)

def sieve_load(b, slot, seed, W=3.0, D=5.0, rim=.24):
    """What lies on one sieve (JWX_01: each its own colour). Since 12-25 every stone is a loose one (the user: "실제 보석도 흔들리게
    해줘"): Unity takes this mesh apart piece by piece and lets each slide, roll and knock about as the sieve swings
    (RoyalJewelWorkshopSieveGems.cs), so they lie here side by side, none through another, and none is taller than a pawn's
    ankle. Fewer and of clearer sizes than the bed of 160 bits before: a few long points, lumps, cut stones, bits."""
    rng = random.Random(seed)
    ix, iy = W * .5 - rim, D * .5 - rim
    laid = []

    def spot(r):
        for _ in range(4000):
            u, v = rng.uniform(-1, 1), rng.gauss(.25, .5)            # a drift towards one short end, open net at the other
            x, y = u * (ix - r), v * (iy - r)
            if abs(v) < 1 and all(math.hypot(x - q[0], y - q[1]) > r + q[2] for q in laid):
                laid.append((x, y, r))
                return x, y
        raise RuntimeError("no room on the sieve")
    for i in range(7):                                  # long points lying flat
        r = rng.uniform(.085, .13)
        L, t = r * rng.uniform(3.3, 4.0), rng.uniform(0, 6.28)
        x, y = spot(L * .52)
        b.crystal((x - math.cos(t) * L * .5, y - math.sin(t) * L * .5, r - .045), (math.cos(t), math.sin(t), 0), r, L, slot if i % 4 else "raw_clear", rng, 6, .34, .9)
    for i in range(15):
        c = rng.uniform(.16, .27)
        b.boulder((*spot(c * .56), c * .36 - .045), (c, c * .9, c * .76), slot if i % 5 else "raw_clear", rng, 12)
    cut = {"raw_rose": "rose", "raw_amethyst": "amethyst", "raw_aqua": "aqua", "raw_clear": "diamond", "raw_citrine": "diamond"}[slot]
    for i in range(6):
        r = rng.uniform(.07, .10)
        b.gem((*spot(r * 1.05), r * .82 - .045), r, cut, "round", 8)
    for i in range(30):
        c = rng.uniform(.07, .13)
        b.boulder((*spot(c * .56), c * .36 - .045), (c, c * .9, c * .76), slot if i % 6 else "raw_clear", rng, 8)


def sieve(b, W=3.0, D=5.0, H=.30, rim=.24, chips=True):
    """One tray, its top at z 0 (the walking face): a brass rim with round corners, a bead at its top and foot, rivets round
    its outside, brass cross bars under the net, the net."""
    x, y = W * .5, D * .5
    c = .30                                             # the corner castings' reach
    for sg in (-1, 1):
        for p, q, wx, wy in (((sg * (x - rim * .5), 0), D - 2 * c, rim, 0), ((0, sg * (y - rim * .5)), W - 2 * c, 0, rim)):
            lx, ly = (wx or q), (wy or q)
            b.box((*p, -H * .5), (lx, ly, H), "brass", .03)
            for zz in (-.045, -H + .045):
                o = (sg * (rim * .5 + .004), 0) if wx else (0, sg * (rim * .5 + .004))
                b.box((p[0] + o[0], p[1] + o[1], zz), ((.03, q, .05) if wx else (q, .03, .05)), "brass", .012)
        rivets(b, (sg * x, -y + c, -H * .5), (sg * x, y - c, -H * .5), 7, .05, (sg, 0, 0))
        rivets(b, (-x + c, sg * y, -H * .5), (x - c, sg * y, -H * .5), 4, .05, (0, sg, 0))
        for sy in (-1, 1):
            e, r = .016, .20
            out = [(x + e, y - c - .02)] + [(x + e - r + r * math.cos(math.radians(a)), y + e - r + r * math.sin(math.radians(a))) for a in range(0, 91, 15)] + [(x - c - .02, y + e), (x - c - .02, y - rim - e), (x - rim - e, y - rim - e), (x - rim - e, y - c - .02)]
            b.plate([(px * sg, py * sy) for px, py in out], -H - .012, .012, "brass", .022)
            for a in (0, 90):
                with b.at(k.axis_z((sg * (x + e if a == 0 else x - .23), sy * (y - .23 if a == 0 else y + e), -H * .5), (sg if a == 0 else 0, sy if a else 0, 0))):
                    b.lathe([(.055, 0), (.05, .025), (.03, .04), (0, .045)], "brass", 10)
    ix, iy = x - rim, y - rim
    for i in range(1, 2):
        yy = -iy + 2 * iy * i / 2
        b.box((0, yy, -H * .62), (ix * 2 + .02, .09, .12), "brass", .02)
    b.box((0, 0, -H * .62), (.09, iy * 2 + .02, .12), "brass", .02)
    b.quad([(-ix, -iy, -.045), (ix, -iy, -.045), (ix, iy, -.045), (-ix, iy, -.045)], "mesh", [(-ix, -iy), (ix, -iy), (ix, iy), (-ix, iy)])
    for sg in (-1, 1):                                  # what holds the net down (12-25): a strip of blue steel along the rim, its screws
        b.box((sg * (ix - .035), 0, -.029), (.07, iy * 2, .020), "steel", .005)
        b.box((0, sg * (iy - .035), -.029), (ix * 2 - .14, .07, .020), "steel", .005)
        rivets(b, (sg * (ix - .035), -iy + .05, -.019), (sg * (ix - .035), iy - .05, -.019), 9, .016, (0, 0, 1))
        rivets(b, (-ix + .12, sg * (iy - .035), -.019), (ix - .12, sg * (iy - .035), -.019), 5, .016, (0, 0, 1))
    if chips:                                           # the sheet's drift of small chips over the net's middle
        rng = random.Random(int(D * 10))
        for i in range(230):
            a, q = i * 2.39996, ((i + .5) / 230) ** .60
            r = rng.uniform(.06, .16) * (1.15 - .5 * q)
            b.boulder((math.cos(a) * q * ix * .70, math.sin(a) * q * iy * .72, -.03 + r * .2), (r, r, r * .7), rng.choice(("raw_rose", "raw_amethyst", "raw_aqua", "raw_clear", "raw_rose", "raw_amethyst")), rng, 8)
    for sx in (-1, 1):                                  # the hanging eyes
        for sy in (-1, 1):
            p = (sx * (x - rim * .5), sy * (y - rim * .5))
            b.ring((*p, .13), (0, 1, 0), .095, .040, "brass", 16, 8)
            with b.at(move(*p, .0)):
                b.lathe([(.12, 0), (.12, .03), (.08, .05), (.06, .08)], "brass", 16)


def collar(b, x, y, z, r, wd=.40, slot="brass", eye=True):
    """A brass bearing on a shaft along x: a broad drum between round flanges, the lug its chains hang from."""
    b.cyl((x - wd * .5, y, z), (x + wd * .5, y, z), r * 1.70, slot, 26, .03)
    for sg in (-1, 1):
        b.cyl((x + sg * wd * .44 - .04, y, z), (x + sg * wd * .44 + .04, y, z), r * 2.0, slot, 26, .02)
        b.cyl((x + sg * wd * .5, y, z), (x + sg * (wd * .5 + .05), y, z), r * 1.40, slot, 22, .015)
    for i in range(6):
        a = math.radians(60 * i + 30)
        b.ball((x, y + math.cos(a) * r * 1.70, z + math.sin(a) * r * 1.70), r * .18, slot, 8)
    if eye:
        b.box((x, y, z - r * 1.75), (wd * .72, r * 2.3, r * .9), slot, .03)
        for sy in (-1, 1):
            b.ball((x, y + sy * r * 1.16, z - r * 1.8), r * .2, slot, 8)
        b.ring((x, y, z - r * 2.4), (1, 0, 0), r * .55, r * .21, slot, 14, 6)


def links(b, L, pitch, w, r, arc=5, sub=8, slot="brass", first=1):
    """Forged links along the local X from 0 to L: straight sides, round ends, each a quarter turned to the last; its section
    round enough (45 deg a side) that the kit shades it smooth (a five-sided one showed every edge)."""
    n = max(1, round(L / pitch))
    step = L / n
    half = step * .5 + r * 1.15
    for i in range(n):
        with b.at(move(step * (i + .5)) @ rot(90 * ((i + first) % 2), "X")):
            pts = [(half - w + w * math.sin(math.pi * j / arc), w * math.cos(math.pi * j / arc), 0) for j in range(arc + 1)]
            pts += [(-x, -y, 0) for x, y, _ in pts]
            b.tube(pts, r, slot, sub, closed=True)


def sieve_chains(b, cx, top, shaft_z, W=3.0, D=5.0, rim=.24, r=.175, off=.55, full=5.0):
    """The four chains from a tray's corners up to two collars on the shaft (x along it, y 0). From the tray up (12-25, the
    user: "흔들체 사슬이나 이런 부분도 디테일 넣어줘"): a bow shackle through the corner's eye with a blue steel pin, forged links
    for `full` metres (rounder below, where they are seen), a turnbuckle, a turned rod. Unity takes this mesh apart too
    and lets the links sway (RoyalJewelWorkshopSieveChains.cs), so no piece here is longer than the rod."""
    for sx in (-1, 1):
        for sy in (-1, 1):
            p = Vector((cx + sx * (W * .5 - rim * .5), sy * (D * .5 - rim * .5), top + .225))
            q = Vector((cx + sx * off, 0, shaft_z - r * 2.7))
            d = (q - p).normalized()
            L = (q - p).length
            side = (Vector((0, 1, 0)) - d * d.y).normalized()          # the bow stands across the eye's ring (which lies in x, z)
            M = Matrix((d, side, d.cross(side))).transposed().to_4x4()
            M.translation = p
            with b.at(M):
                R = .072
                bow = [(.17, R, 0), (.08, R * 1.06, 0)] + [(.02 + R * 1.12 * math.sin(a), R * 1.12 * math.cos(a), 0) for a in (math.radians(-20 - 28 * i) for i in range(6))]
                bow += [(.08, -R * 1.06, 0), (.17, -R, 0)]
                b.tube(bow, [.026, .027] + [.030] * 6 + [.027, .026], "brass", 8)
                for sg in (-1, 1):
                    b.cyl((.17, sg * .040, 0), (.17, sg * .108, 0), .050, "brass", 14, .010)
                    b.cyl((.17, sg * .106, 0), (.17, sg * .128, 0), .036, "steel", 6, .006)
                b.cyl((.17, -.112, 0), (.17, .112, 0), .021, "steel", 10, 0)
                a, m = .150, min(L - .2, full)
                low = min(m - a, 2.6)
                n = max(1, round(low / .235))
                links(b, low, low / n, .084, .027, 7, 8)
                if m - a > low + .3:
                    with b.at(move(a - .150 + low)):
                        links(b, m - low - a, .235, .084, .027, 5, 8, first=1 + n % 2)
                if L > full + .1:
                    # the turnbuckle: an eye round the last link, a barrel open at its sides, its two screws; then the rod
                    with b.at(move(m - a + .150 - .150)):
                        b.ring((.045, 0, 0), (0, 1, 0) if (n + max(1, round((m - low - a) / .235))) % 2 == 0 else (0, 0, 1), .058, .024, "brass", 14, 8)
                    with b.at(move(m - a) @ rot(90, "Y")):
                        b.lathe([(.020, .10), (.034, .11), (.034, .15), (.020, .16), (.020, .24)], "brass", 10)
                        b.lathe([(.020, .235), (.058, .24), (.066, .26), (.066, .30), (.052, .32), (.052, .62), (.066, .64), (.066, .68), (.058, .70), (.020, .705)], "brass", 12)
                        b.lathe([(.053, .44), (.060, .45), (.060, .49), (.053, .50)], "steel", 12)
                        b.lathe([(.020, .70), (.020, .78), (.040, .80), (.050, .84), (.040, .88), (.028, .90)], "brass", 10)
                    b.cyl((m - a + .89, 0, 0), (L, 0, 0), .028, "brass", 8, 0)
                    z = m - a + 1.9
                    while z < L - .5:                       # turned knops on the rod, a jewel band between two beads
                        with b.at(move(z) @ rot(90, "Y")):
                            b.lathe([(.028, -.09), (.044, -.075), (.028, -.055), (.050, -.03), (.056, 0), (.050, .03), (.028, .055), (.044, .075), (.028, .09)], "brass", 10)
                        z += 1.3


# ------------------------------------------------------------------ the shaft and its bearings (A03 2)

def pillow(b, x, y, z, r, foot, wd=.5, slot="brass"):
    """A round brass bearing over a shaft along x at (y, z), its stepped plate on z = foot (A03 2)."""
    R = r * 2.35
    b.cyl((x - wd * .36, y, z), (x + wd * .36, y, z), R, slot, 30, .03)
    b.cyl((x - wd * .22, y, z), (x + wd * .22, y, z), R * 1.05, slot, 30, .02)
    for sg in (-1, 1):
        for w0, w1, q in ((.34, .46, .86), (.44, .58, .68)):
            b.cyl((x + sg * wd * w0, y, z), (x + sg * wd * w1, y, z), R * q, slot, 26, .02)
        b.ring((x + sg * wd * .46, y, z), (1, 0, 0), R * .78, R * .06, slot, 28, 6)
        b.ball((x + sg * wd * .36, y - R * .55, foot + .30), .05, slot, 8)
        b.ball((x + sg * wd * .36, y + R * .55, foot + .30), .05, slot, 8)
    b.span((x - wd * .36, y - R, foot + .12), (x + wd * .36, y + R, z), slot, .03)
    b.span((x - wd * .62, y - R * 1.42, foot), (x + wd * .62, y + R * 1.42, foot + .10), slot, .025)
    b.span((x - wd * .52, y - R * 1.28, foot + .09), (x + wd * .52, y + R * 1.28, foot + .18), slot, .025)
    for sy in (-1, 1):
        for sx in (-1, 1):
            b.cyl((x + sx * wd * .40, y + sy * R * 1.14, foot + .16), (x + sx * wd * .40, y + sy * R * 1.14, foot + .235), .055, slot, 8, .012)
    b.cyl((x, y, z + R * .98), (x, y, z + R + .06), .10, slot, 14, .02)


def shaft_pier(b, x, y, z0, z1, wx=.7, wy=.95):
    """The marble pier under a bearing: a stone foot, a tapering shaft with a gold-beaded panel a side, a marble cap."""
    with b.at(move(x, y, 0)):
        b.span((-wx * .82, -wy * .82, z0), (wx * .82, wy * .82, z0 + .15), "stone", .035)
        b.span((-wx * .77, -wy * .77, z0 + .14), (wx * .77, wy * .77, z0 + .24), "stone", .035)
        b.span((-wx * .70, -wy * .70, z0 + .23), (wx * .70, wy * .70, z0 + .46), "marble", .035)
        b.span((-wx * .62, -wy * .62, z0 + .45), (wx * .62, wy * .62, z0 + .55), "brass", .03)
        a, c = z0 + .54, z1 - .30
        lo, hi = (wx * .57, wy * .57), (wx * .46, wy * .46)
        P = [[b._v((sx * q[0], sy * q[1], z)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for q, z in ((lo, a), (hi, c))]
        for i in range(4):
            b.face([P[0][i], P[0][(i + 1) % 4], P[1][(i + 1) % 4], P[1][i]], "marble")
        for q in range(4):
            W0, D0, W1, D1 = (*lo, *hi) if q % 2 == 0 else (lo[1], lo[0], hi[1], hi[0])
            with b.at(rot(90 * q)):
                pts = []
                for u, v in ((-.46, .09), (.46, .09), (.46, .115), (.60, .115), (.60, .885), (.46, .885), (.46, .91), (-.46, .91), (-.46, .885), (-.60, .885), (-.60, .115), (-.46, .115)):
                    hw, dd = W0 + (W1 - W0) * v, D0 + (D1 - D0) * v
                    pts.append((u * hw, -dd - .001, a + (c - a) * v))
                b.tube(pts, .02, "brass", 6, closed=True)
        b.span((-wx * .56, -wy * .56, z1 - .32), (wx * .56, wy * .56, z1 - .20), "brass", .03)
        b.span((-wx * .68, -wy * .68, z1 - .21), (wx * .68, wy * .68, z1), "marble", .035)


def shaft(b, x0, x1, y, z, r=.175):
    b.cyl((x0, y, z), (x1, y, z), r, "steel", 22, .02)


def crank(b, x, y, z, R=.8, side=1):
    """The hand wheel on the shaft's end: a rim, five curved arms, a hub, a knob."""
    b.ring((x, y, z), (1, 0, 0), R - .07, .075, "brass", 36, 8)
    b.ring((x, y, z), (1, 0, 0), R - .16, .03, "brass", 32, 6)
    b.cyl((x - .16, y, z), (x + .16, y, z), .20, "brass", 20, .03)
    b.ball((x + side * .18, y, z), .11, "brass", 12)
    for i in range(6):
        a = math.radians(60 * i)
        pts = []
        for j in range(6):
            u = j / 5
            aa = a + .35 * math.sin(math.pi * u)
            rr = .15 + (R - .24) * u
            pts.append((x, y + math.cos(aa) * rr, z + math.sin(aa) * rr))
        b.tube(pts, [.055, .05, .042, .038, .042, .05], "brass", 6)
    a = math.radians(40)
    b.cyl((x, y + math.cos(a) * (R - .07), z + math.sin(a) * (R - .07)), (x + side * .34, y + math.cos(a) * (R - .07), z + math.sin(a) * (R - .07)), .05, "brass", 12, .015)
    b.ball((x + side * .36, y + math.cos(a) * (R - .07), z + math.sin(a) * (R - .07)), .085, "ruby", 12)


# ------------------------------------------------------------------ the claw (A03 3)

def truss(b, x0, x1, y, z0, z1, wy=.6, step=1.0):
    """The blue-steel gantry beam along x: four chords, X bracing, brass corner plates."""
    n = max(2, round((x1 - x0) / step))
    c = .15
    for sy in (-1, 1):
        yy = y + sy * (wy * .5 - c * .5)
        for z in (z0 + c * .5, z1 - c * .5):
            b.span((x0, yy - c * .5, z - c * .5), (x1, yy + c * .5, z + c * .5), "steel", .018)
            b.span((x0, yy + sy * c * .5 - .012, z - .02), (x1, yy + sy * c * .5 + .012, z + .02), "brass", .006)
        for i in range(n):
            a, e = x0 + (x1 - x0) * i / n, x0 + (x1 - x0) * (i + 1) / n
            for p, q in ((((a, yy, z0 + c), (e, yy, z1 - c)),) if i % 2 == 0 else (((a, yy, z1 - c), (e, yy, z0 + c)),)):
                d = Vector(q) - Vector(p)
                with b.at(k.along(p, d)):
                    b.box((d.length * .5, 0, 0), (d.length, .08, .13), "steel", .018)
        for i in range(n + 1):
            a = x0 + (x1 - x0) * i / n
            end = i in (0, n)
            if end or i % 2 == 0:
                b.box((a, yy, (z0 + z1) * .5), (.12, c * .9, z1 - z0 - .02), "steel", .015)
            for zz in ((z0 + c * .5, z1 - c * .5) if end or i % 2 == 0 else ()):
                ww = .46 if end else .30
                aa = min(max(a, x0 + ww * .5 - .02), x1 - ww * .5 + .02)
                b.box((aa, yy + sy * .05, zz), (ww, .075, .23), "brass", .02)
                for q in ((-1, 1) if end else (0,)):
                    with b.at(k.axis_z((aa + q * ww * .30, yy + sy * .087, zz), (0, sy, 0))):
                        b.lathe([(.042, 0), (.038, .02), (.02, .035), (0, .038)], "brass", 8)
    for i in range(n + 1):
        a = x0 + (x1 - x0) * i / n
        b.box((a, y, z1 - c * .5), (.09, wy - c, .08), "steel", .012)
        b.box((a, y, z0 + c * .5), (.09, wy - c, .08), "steel", .012)


def truss_leg(b, x, y, z0, z1, wx=.62, wy=1.7, foot=.6, knee=0):
    """A gantry's A leg (A03 3): two braced steel posts on a stepped stone foot, riveted brass bands, brass knee braces
    towards knee * x."""
    b.span((x - wx * .80, y - wy * .77, z0), (x + wx * .80, y + wy * .77, z0 + foot * .55), "stone", .04)
    b.span((x - wx * .68, y - wy * .68, z0 + foot * .54), (x + wx * .68, y + wy * .68, z0 + foot), "stone", .05)
    for q in ((-1, 1) if knee else ()):
        for g in (0, 1):
            pa, pb = Vector((x + knee * .12, y + q * .22, z1 - 1.25 - g * .22)), Vector((x + knee * (.78 + g * .22), y + q * .22, z1 + .02))
            b.tube([pa, pb], .035, "brass", 8)
        b.box((x + knee * .90, y + q * .22, z1 - .01), (.42, .10, .10), "brass", .02)
        b.box((x + knee * .13, y + q * .22, z1 - 1.36), (.10, .12, .42), "brass", .02)
    top = .55
    for sy in (-1, 1):
        p, q = Vector((x, y + sy * wy * .46, z0 + foot)), Vector((x, y + sy * .24, z1))
        d = q - p
        with b.at(k.along(p, d, (1, 0, 0))):
            b.box((d.length * .5, 0, 0), (d.length, .24, .26), "steel", .025)
            b.box((d.length * .5, 0, .133), (d.length, .07, .02), "brass", .006)
            b.box((d.length * .5, 0, -.133), (d.length, .07, .02), "brass", .006)
        b.box((x, y + sy * wy * .46, z0 + foot + .06), (.44, .42, .20), "brass", .03)
    n = max(2, round((z1 - z0 - foot) / 1.9))
    prev = None
    for i in range(n + 1):
        u = i / n
        zz = z0 + foot + .1 + (z1 - z0 - foot - .3) * u
        half = wy * .46 + (.24 - wy * .46) * u
        if i:
            for sg in (-1, 1):
                p, q = Vector((x, y - sg * prev[1], prev[0])), Vector((x, y + sg * half, zz))
                with b.at(k.along(p, q - p, (1, 0, 0))):
                    b.box(((q - p).length * .5, 0, 0), ((q - p).length, .08, .09), "steel", .012)
        b.box((x, y, zz), (.13, half * 2, .13), "steel", .015)
        for sg in (-1, 1):
            b.box((x, y + sg * half, zz), (.33, .30, .30), "brass", .03)
            for sx in (-1, 1):
                for q in (-1, 1):
                    with b.at(k.axis_z((x + sx * .165, y + sg * half + q * .08, zz), (sx, 0, 0))):
                        b.lathe([(.038, 0), (.034, .02), (.018, .032), (0, .035)], "brass", 8)
        prev = (zz, half)
    b.box((x, y, z1 - .04), (.42, .78, .12), "brass", .025)


def trolley(b, x, y, z, wx=1.0, wy=.8, h=.5):
    """The carriage under the beam (A03 3): a bolted brass plate a side, two big stepped sheaves hanging in it, its middle
    at z."""
    b.box((x, y, z + h * .18), (wx * .94, wy * .52, h * .62), "steel", .03)
    b.box((x, y, z + h * .46), (wx * .98, wy * .70, h * .10), "brass", .02)
    for sy in (-1, 1):
        yy = y + sy * wy * .32
        b.box((x, yy, z + h * .27), (wx, .10, h * .42), "brass", .03)
        for sx in (-1, 1):
            cx, cz = x + sx * wx * .29, z - h * .12
            b.box((cx, yy, z + h * .02), (.34, .09, h * .30), "brass", .03)
            b.cyl((cx, yy - .05, cz), (cx, yy + sy * .02 + .05, cz), .255, "brass", 28, .02)
            b.cyl((cx, yy, cz), (cx, yy + sy * .105, cz), .19, "brass", 26, .02)
            b.cyl((cx, yy, cz), (cx, yy + sy * .135, cz), .115, "brass", 20, .02)
            b.ball((cx, yy + sy * .135, cz), .055, "brass", 10)
            with b.at(k.axis_z((x + sx * wx * .36, yy + sy * .05, z + h * .32), (0, sy, 0))):
                b.lathe([(.06, 0), (.055, .03), (.03, .05), (0, .055)], "brass", 10)
    for sx in (-1, 1):
        b.cyl((x + sx * wx * .29, y - wy * .3, z - h * .12), (x + sx * wx * .29, y + wy * .3, z - h * .12), .20, "steel", 22, .02)


JAW = 1.3


def claw_hub(b, x, y, z, wd=.9, h=.5):
    """The claw's crown (A03 3): a brass cap over a ribbed drum, three forked ears for the prongs, the eyes of its chains."""
    b.cyl((x, y, z + h * .10), (x, y, z + h * .34), wd * .42, "brass", 28, .03)
    b.cyl((x, y, z + h * .30), (x, y, z + h * .40), wd * .36, "brass", 28, .02)
    b.cyl((x, y, z - h * .60), (x, y, z + h * .14), wd * .33, "brass", 28, .04)
    b.cyl((x, y, z - h * .70), (x, y, z - h * .56), wd * .26, "brass", 24, .03)
    for i in range(12):
        a = math.radians(30 * i)
        b.box((x + math.cos(a) * wd * .33, y + math.sin(a) * wd * .33, z - h * .22), (.045, .045, h * .62), "brass", .012)
    for q in (-1, 0, 1):
        b.ring((x + q * .14, y, z + h * .52), (0, 1, 0), .065, .028, "brass", 14, 6)
    b.ring((x, y, z + h * .78), (1, 0, 0), .06, .026, "brass", 12, 6)
    for i in range(3):
        with b.at(move(x, y, z - h * .36) @ rot(120 * i)):
            for sy in (-1, 1):
                b.box((wd * .42, sy * .15, 0), (.24, .06, .26), "brass", .025)
                b.cyl((wd * .50, sy * .12, 0), (wd * .50, sy * .185, 0), .15, "brass", 20, .015)


def jaw_t(q):
    return max(.03, .19 + .07 * math.sin(math.pi * min(1, q * 1.5)) - .165 * q ** 3)


def jaw(b, L=JAW, wd=.22):
    """One prong hanging from its pin at the origin (A03 3): out in a wide shoulder, down, in to a point (towards -x); a
    raised spine down its back, a knuckle at its pin."""
    P = [(0, 0), (.17, -.07), (.31, -.22), (.39, -.45), (.38, -.72), (.29, -.96), (.17, -1.14), (.08, -1.26)]
    P = [(x * L / 1.30, z * L / 1.30) for x, z in P]
    pts = [tuple(p) for p in l.spline(P, 3)]
    n = len(pts)
    u = [i / (n - 1) for i in range(n)]
    w.strap(b, pts, -wd * .5, wd * .5, [jaw_t(q) for q in u], "brass", .3, [1.0 + .12 * math.sin(math.pi * q) - .84 * q ** 3 for q in u])
    back = []
    for i, p in enumerate(pts[1:-3], 1):
        d = Vector(pts[i + 1]) - Vector(pts[i - 1])
        d.normalize()
        t = jaw_t(u[i]) * .5
        back.append((p[0] - d.y * t, p[1] + d.x * t))
    w.strap(b, back, -wd * .15, wd * .15, .035, "brass", .3, [1 - .5 * i / len(back) for i in range(len(back))])
    b.cyl((0, -wd * .52, 0), (0, wd * .52, 0), .165, "brass", 24, .02)
    for sg in (-1, 1):
        b.cyl((0, sg * wd * .8, 0), (0, sg * wd * .95, 0), .085, "brass", 16, .012)
        b.ball((0, sg * wd * .95, 0), .045, "brass", 8)


def claw(b, x, y, z, spread=14, stone=True, rng=None):
    """The whole claw at rest, the hub's middle at z."""
    claw_hub(b, x, y, z)
    for i in range(3):
        with b.at(move(x, y, z - .18) @ rot(120 * i) @ move(.45, 0, 0) @ rot(-spread, "Y")):
            jaw(b)
    if stone:
        rng = rng or random.Random(3)
        b.boulder((x, y, z - .82), (.95, .72, .85), "raw_rose", rng, 18)


# ------------------------------------------------------------------ pits, raw stones (A03 4, 5)

def curb(b, path, z, wd=.42, h=.22, closed=True):
    """The marble coping round a pit: its inside edge is the path (CCW = the hole's own outline)."""
    b.mould([(0, -.0), (0, h - .03), (.03, h), (wd - .03, h), (wd, h - .03), (wd, 0)], path, "marble", closed)


def heap(b, w0, d0, h, rng, slots=("raw_rose", "raw_amethyst", "raw_aqua", "raw_clear"), n=16, big=.42, gravel=26):
    """A packed pile of fat raw points in a w0 x d0 footprint, the tallest about h: big ones standing in the middle and
    leaning out round it, stubs and lumps at the foot, small bits on the floor."""
    asp = max(w0, d0) / min(w0, d0)
    for i in range(n):
        u = (i + .35) / n
        a = i * 2.39996 + rng.uniform(-.2, .2)
        q = math.sqrt(u) * .80
        x, y = math.cos(a) * q * w0 * .5, math.sin(a) * q * d0 * .5
        L = h * (1.0 - .50 * u) * rng.uniform(.90, 1.08)
        r = min(big * rng.uniform(.90, 1.22) * (1.12 - .30 * u), L * .27)
        lean = .05 + .55 * u ** .8
        d = Vector((math.cos(a) * lean + rng.uniform(-.12, .12), math.sin(a) * lean + rng.uniform(-.12, .12), 1))
        b.crystal((x, y, -.12), d, r, L + .12, slots[(i * 3 + (i // 4)) % len(slots)], rng, 6, rng.uniform(.28, .36), .88, True)
    for i in range(n):
        a = 2 * math.pi * (i + rng.uniform(-.3, .3)) / n
        q = rng.uniform(.80, .98)
        s = big * rng.uniform(.5, .85)
        c = (math.cos(a) * q * w0 * .5, math.sin(a) * q * d0 * .5, s * .38)
        sl = slots[(i * 5 + 1) % len(slots)]
        if i % 2:
            b.crystal((c[0] * .93, c[1] * .93, -.05), (math.cos(a) * .9, math.sin(a) * .9, 1), s * .66, s * 1.7, sl, rng, 6, .40, .90, True)
        else:
            b.boulder(c, (s * 1.35, s * 1.2, s * 1.1), sl, rng, 24)
    for i in range(gravel):
        a = rng.uniform(0, 6.283)
        q = rng.uniform(.85, 1.14)
        s = rng.uniform(.06, .15)
        b.boulder((math.cos(a) * q * w0 * .5, math.sin(a) * q * d0 * .5, s * .3), (s, s, s * .8), rng.choice(slots), rng, 8)


# ------------------------------------------------------------------ the yard's railing (A03 6)

def yard_rail(b, p, q, z, h=1.2, bay=3.0, th=.25, ends=(True, True), per=8):
    """Marble posts with gold balls; between them slim ringed brass uprights from a low brass rail to a brass handrail."""
    p, q = Vector((*p, 0)), Vector((*q, 0))
    L = (q - p).length
    n = max(1, round(L / bay))
    pw = .40
    with b.at(k.along(p, q - p) @ move(0, 0, z)):
        b.span((0, -th * .40, h - .10), (L, th * .40, h), "brass", .035)
        b.span((0, -th * .28, h - .15), (L, th * .28, h - .09), "brass", .015)
        b.span((0, -th * .34, .16), (L, th * .34, .24), "brass", .025)
        b.span((0, -th * .24, .23), (L, th * .24, .28), "brass", .015)
        for i in range(n + 1):
            x = L * i / n
            if (i == 0 and not ends[0]) or (i == n and not ends[1]):
                continue
            x = min(max(x, pw * .5), L - pw * .5)
            b.box((x, 0, .17), (pw + .14, pw + .14, .34), "marble", .035)
            b.box((x, 0, .365), (pw + .07, pw + .07, .07), "brass", .025)
            b.box((x, 0, h * .5 - .01), (pw, pw, h - .03), "marble", .03)
            b.box((x, 0, h - .02), (pw + .07, pw + .07, .08), "brass", .025)
            b.box((x, 0, h + .07), (pw + .16, pw + .16, .12), "marble", .035)
            for q_ in range(4):
                with b.at(move(x, 0, 0) @ rot(90 * q_)):
                    l.bead(b, [(-pw * .28, .49), (pw * .28, .49), (pw * .28, h - .16), (-pw * .28, h - .16)], -(pw * .5 + .001), .018)
            with b.at(move(x, 0, h + .13)):
                b.lathe([(.15, 0), (.15, .03), (.08, .07), (.09, .10)], "brass", 16)
                b.ball((0, 0, .25), .17, "brass", 18)
        for i in range(n):
            for j in range(per):
                x, r, H = L * i / n + pw * .5 + .05 + (L / n - pw - .1) * (j + .5) / per, .029, h - .15 - .28
                with b.at(move(x, 0, .28)):
                    b.lathe([(r * 1.6, 0), (r * 1.6, H * .04), (r, H * .07), (r, H * .13), (r * 1.7, H * .145), (r * 1.9, H * .175), (r * 1.7, H * .205), (r, H * .22), (r, H * .78), (r * 1.7, H * .795), (r * 1.9, H * .825), (r * 1.7, H * .855), (r, H * .87), (r, H * .93), (r * 1.6, H * .96), (r * 1.6, H)], "brass", 8)


# ------------------------------------------------------------------ cells

def cell_1(b):
    sieve(b, 3.0, 4.0)
    shaft(b, -1.2, 1.2, 0, 3.6)
    for sx in (-1, 1):
        collar(b, sx * .75, 0, 3.6, .175)
    sieve_chains(b, 0, 0, 3.6, 3.0, 4.0, off=.75)


def cell_2(b):
    shaft(b, -2.0, 2.0, 0, 3.72, .2)
    for x in (-1.45, 1.45):
        shaft_pier(b, x, 0, 0, 3.1, .74, .74)
        pillow(b, x, 0, 3.72, .2, 3.1, .5)


def cell_3(b):
    truss(b, -3.2, 3.2, 0, 5.4, 6.0)
    for x in (-3.0, 3.0):
        truss_leg(b, x, 0, 0, 5.42, knee=-1 if x > 0 else 1)
    trolley(b, 0, 0, 5.15)
    for q in (-1, 0, 1):
        b.chain((q * .14, 0, 4.95), (q * .14, 0, 3.24), "brass", .20, .028, 5, 8)
    with b.at(rot(-68)):
        claw(b, 0, 0, 2.9, 10, False)


def wedge(R0, R1, a, half, z0, z1):
    return [(R0 * math.cos(math.radians(a - half)), R0 * math.sin(math.radians(a - half)))] + arc(0, 0, R1, a - half * R0 / R1 * 1.12, a + half * R0 / R1 * 1.12, 4) + arc(0, 0, R0, a + half, a - half, 4)


def cell_4(b):
    n = 48
    circ = [(2.2 * math.cos(2 * math.pi * i / n), 2.2 * math.sin(2 * math.pi * i / n)) for i in range(n)]
    with b.at(move(0, 0, 1.35)):
        curb(b, circ, -.03, .66, .22)
    b.mould([(.66, 0), (.66, .16), (.60, .22), (.60, .28), (.50, .34), (.46, .36), (.46, 1.14), (.54, 1.19), (.54, 1.36)], circ, "stone")
    for zz in (.75,):                                          # the courses' joints
        b.mould([(.455, zz - .012), (.47, zz), (.455, zz + .012)], circ, "stone")
    for r, z0, z1, o in ((2.2, .3, 1.35, 0), (2.09, .3, .56, 1), (2.13, 1.18, 1.35, 1)):
        b.lathe([(r, z1), (r, z0)], "stone", n)
        if o:
            b.lathe([(2.2, z1 + .05), (r, z1)] if z1 < 1 else [(r, z0), (2.2, z0 - .05)], "stone", n)
    b.lathe([(2.2, .3), (0, .3)][::-1], "dust", n)
    for i in range(6):
        a = 60 * i + 30
        b.plate(wedge(2.15, 2.99, a, 10.5, 0, 0), 1.27, 1.66, "marble", .04)
        for z0, z1, r0, r1, half in ((0, .28, 2.5, 2.95, 9.5), (.27, 1.29, 2.5, 2.80, 8.2), (1.14, 1.29, 2.5, 2.87, 9.0)):
            b.plate(wedge(r0, r1, a, half, 0, 0), z0, z1, "stone", .03)
        for z0, z1, r0, half in ((.3, .56, 2.02, 9.5), (.55, 1.29, 2.08, 8.2)):
            b.plate(wedge(r0, 2.21, a, half, 0, 0), z0, z1, "stone", .025)
    rng = random.Random(8)
    for i in range(70):
        a, q = i * 2.39996, ((i + .5) / 70) ** .5 * 1.8
        s = rng.uniform(.04, .12)
        b.boulder((math.cos(a) * q, math.sin(a) * q, .31), (s, s, s * .7), rng.choice(("raw_aqua", "raw_amethyst", "raw_rose", "raw_clear", "sapphire")), rng, 8)


def cell_5(b):
    heap(b, 2.6, 2.4, 2.1, random.Random(11), n=17, big=.44, gravel=110)


def cell_6(b):
    yard_rail(b, (-2.6, 0), (2.6, 0), 0, 1.2, 2.6)


CELLS = [("체", (5, 360, 255, 630), cell_1, (-20, 24)), ("축과 받침", (235, 390, 435, 635), cell_2, (18, 8)),
         ("집게", (415, 335, 755, 645), cell_3, (-20, 8)), ("구덩이 둘레", (735, 425, 1025, 645), cell_4, (0, 32)),
         ("원석 더미", (1010, 420, 1235, 635), cell_5, (0, 18)), ("마당 난간", (1215, 450, 1534, 620), cell_6, (-24, 12))]
