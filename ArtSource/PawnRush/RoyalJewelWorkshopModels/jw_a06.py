"""Sheet A06: what stands about the workshop (R1123, 12-22)."""
import math, random
import jw_kit as k
from jw_kit import B, move, rot, arc, Vector
import jw_a01 as w
import jw_a02 as l
import jw_a04 as m4


def table_legs(b, W, D, h, r=.05, slot="brass", arch=True):
    """Four cabriole legs with ball knees and feet, thin arched stretchers between them; the frame's underside at h."""
    X, Y = W * .5 - r * 1.6, D * .5 - r * 1.6
    for sx in (-1, 1):
        for sy in (-1, 1):
            d = Vector((sx, sy, 0)).normalized()
            P = [(0, h), (.045, h * .88), (.055, h * .74), (.015, h * .50), (-.02, h * .30), (.005, h * .14), (.05, r * 1.4)]
            path = [(sx * X + d.x * o, sy * Y + d.y * o, z) for o, z in P]
            b.tube(path, [r * 1.25, r * 1.45, r * 1.2, r * .85, r * .72, r * .75, r * .9], slot, 10)
            b.ball((sx * X + d.x * .02, sy * Y + d.y * .02, h - r * .7), r * 1.75, slot, 12)
            b.ball((sx * X + d.x * .055, sy * Y + d.y * .055, r * 1.25), r * 1.3, slot, 12)
    if arch:
        for a, c in (((-X, -Y), (X, -Y)), ((X, -Y), (X, Y)), ((X, Y), (-X, Y)), ((-X, Y), (-X, -Y))):
            p, q = Vector((*a, 0)), Vector((*c, 0))
            L = (q - p).length
            rise = min(L * .26, h * .30)
            b.tube([p.lerp(q, i / 12) + Vector((0, 0, h * .30 + rise * math.sin(math.pi * i / 12) ** .8)) for i in range(13)], r * .52, slot, 7, squash=(1.25, .8))


def rim_frame(b, W, D, z0, z1, slot="brass"):
    b.mould([(-.05, z0), (.02, z0), (.035, z0 + (z1 - z0) * .3), (.035, z0 + (z1 - z0) * .7), (.02, z1), (-.05, z1)], [(-W * .5, -D * .5), (W * .5, -D * .5), (W * .5, D * .5), (-W * .5, D * .5)], slot)


def display_case(b, W=1.2, D=.85, leg=.75, H=.85, gems=("ruby", "sapphire", "diamond"), legs=True):
    """The glass case (A06 1): brass bars with balls on the corners, glass panes, a marble bed with cut stones."""
    if legs:
        table_legs(b, W, D, leg)
    z = leg
    rim_frame(b, W, D, z - .06, z + .06)
    b.quad([(-W * .5, -D * .5, z), (-W * .5, D * .5, z), (W * .5, D * .5, z), (W * .5, -D * .5, z)], "brass")
    b.box((0, 0, z + .06 + .12), (W * .86, D * .82, .24), "marble", .03)
    r = .042
    X, Y, T = W * .5 - r, D * .5 - r, z + H
    for sx in (-1, 1):
        for sy in (-1, 1):
            b.box((sx * X, sy * Y, (z + T) * .5), (r * 2, r * 2, T - z), "brass", .012)
            b.box((sx * X, sy * Y, T), (r * 3.0, r * 3.0, r * 2.6), "brass", r * .5)
            b.ball((sx * X, sy * Y, T + r * 2.3), r * 1.55, "brass", 14)
            b.box((sx * X, sy * Y, z + .08), (r * 2.8, r * 2.8, .10), "brass", r * .4)
    for sy in (-1, 1):
        b.box((0, sy * Y, T), (X * 2, r * 2, r * 2), "brass", .012)
    for sx in (-1, 1):
        b.box((sx * X, 0, T), (r * 2, Y * 2, r * 2), "brass", .012)
    for q in ([(-X, -Y, z), (X, -Y, z), (X, -Y, T), (-X, -Y, T)], [(X, -Y, z), (X, Y, z), (X, Y, T), (X, -Y, T)], [(X, Y, z), (-X, Y, z), (-X, Y, T), (X, Y, T)],
              [(-X, Y, z), (-X, -Y, z), (-X, -Y, T), (-X, Y, T)], [(-X, -Y, T), (X, -Y, T), (X, Y, T), (-X, Y, T)]):
        b.quad(q, "glass")
    n = len(gems)
    rng = random.Random(int(W * 100) + n)
    for i, g in enumerate(gems):
        x = (-.5 + (i + .5) / n) * W * .62
        s = min(.19, W * .30 / n * 1.6) * (1 if i < 2 else .82)
        b.gem((x, (.16 if i % 2 else -.14) * D, z + .30 + s * .62), s, g, "round", 8, 1, (rng.uniform(-.25, .25), -.45, 1), 1.0)


def gem_tray(b, W=1.1, D=.8, h=.16, slots=("ruby", "sapphire", "emerald", "amethyst"), rows=3, feet=True):
    """The brass tray (A06 2): a splayed rim, dividers, a row of stones each colour. Stands on z 0."""
    f = .11 if feet else 0
    if feet:
        for sx in (-1, 1):
            for sy in (-1, 1):
                b.ball((sx * W * .43, sy * D * .42, f * .46), f * .48, "brass", 14)
                b.cyl((sx * W * .43, sy * D * .42, f * .8), (sx * W * .43, sy * D * .42, f * 1.25), f * .28, "brass", 12, .005)
    c = .075
    def octo(x, y):
        out = []                                    # concave notches, as the sheet's
        for sx, sy, a in ((1, -1, 180), (1, 1, 270), (-1, 1, 360), (-1, -1, 90)):
            out += arc(sx * x, sy * y, c, a, a - 90, 3)
        return out
    ix, iy = W * .45, D * .44
    b.plate(octo(ix, iy), f, f + .035, "brass", .008)
    b.mould([(-.01, f + .0), (.02, f + .0), (W * .036, f + h - .05), (W * .046, f + h - .035), (W * .068, f + h - .025), (W * .074, f + h), (W * .066, f + h + .018), (W * .040, f + h + .018), (W * .030, f + h), (W * .018, f + h - .02), (-.01, f + .035)], octo(ix, iy), "brass")
    n = len(slots)
    for i in range(1, n):
        b.box((-ix + 2 * ix * i / n, 0, f + .035 + h * .28), (.028, iy * 2, h * .62), "brass", .008)
    r = min(ix / n, iy / rows) * .92
    for i, s in enumerate(slots):
        for j in range(rows):
            p = (-ix + 2 * ix * (i + .5) / n, -iy + 2 * iy * (j + .5) / rows, f + .035 + r * .52)
            b.gem(p, r, s, "step" if s == "emerald" else "round", 8, .86 if s == "emerald" else 1, (0, 0, 1), .95)


def magnifier(b, h=.70, R=.31, swing=0):
    """The bench glass on its jointed post (A06 3), its foot on z 0."""
    b.lathe([(.18, 0), (.185, .02), (.185, .045), (.165, .06), (.155, .085), (.10, .11), (.065, .13), (.065, .155), (.046, .17), (.042, h * .78), (.058, h * .80), (.058, h * .84), (.040, h * .86), (.038, h * .92)], "brass", 22, (True, False))
    b.ball((0, 0, h * .97), .068, "brass", 14)
    b.cyl((0, -.085, h * .97), (0, .085, h * .97), .040, "brass", 14, .008)
    with b.at(rot(swing) @ move(0, 0, h * .97)):
        b.cyl((0, 0, 0), (.17, 0, .03), .034, "brass", 12, .004)
        b.ball((.17, 0, .03), .052, "brass", 12)
        c, up = Vector((.17 + R * .93, -.02, .17)), Vector((-.30, -.80, .62))
        with b.at(k.axis_z(c, up)):
            b.lathe([(R * .86, -.085), (R * .98, -.085), (R * 1.03, -.06), (R * 1.03, .04), (R * 1.06, .055), (R * 1.06, .085), (R * 1.0, .10), (R * .90, .10), (R * .86, .07), (R * .86, -.085)], "brass", 40)
            b.lathe([(0, -.03), (R * .5, -.022), (R * .9, 0)], "glass", 28)
            b.lathe([(R * .9, .02), (R * .5, .055), (0, .07)], "glass", 28)


def vise(b, s=1.0):
    """The bench vise (A06 3): its bolted base on z 0, a fixed and a sliding jaw, the screw along +x with its tommy bar."""
    with b.at(k.Matrix.Scale(s, 4)):
        b.box((0, 0, .016), (.26, .24, .032), "brass", .008)
        for sx in (-1, 1):
            for sy in (-1, 1):
                b.cyl((sx * .10, sy * .09, .03), (sx * .10, sy * .09, .046), .016, "brass", 6, .003)
        b.box((0, 0, .045), (.17, .16, .03), "brass", .01)
        b.box((0, 0, .10), (.10, .10, .10), "brass", .012)
        b.box((.0, 0, .165), (.26, .10, .05), "brass", .012)
        for x, wx in ((-.095, .12), (.075, .10)):
            b.box((x, 0, .225), (wx, .20, .10), "brass", .014)
            b.box((x, 0, .285), (wx, .20, .035), "brass", .010)
            b.box((x + (.055 if x < 0 else -.045), 0, .285), (.022, .19, .05), "sawsteel", .005)
        b.cyl((.10, 0, .215), (.30, 0, .215), .022, "brass", 12, .004)
        for i in range(7):
            b.ring((.14 + i * .017, 0, .215), (1, 0, 0), .023, .005, "brass", 12, 5)
        b.cyl((.265, 0, .215), (.325, 0, .215), .040, "brass", 16, .008)
        b.cyl((.30, -.02, .10), (.30, .02, .33), .013, "brass", 8, .003)
        for y, z in ((-.02, .10), (.02, .33)):
            b.ball((.30, y, z), .027, "brass", 10)


def workbench(b, W=1.3, D=.9, h=1.0, tools=True):
    """The jeweller's bench (A06 3): a thick marble top on brass cabriole legs, magnifier and vise on it; top at h."""
    table_legs(b, W, D, h - .24, .060)
    rim_frame(b, W - .04, D - .04, h - .27, h - .18)
    b.box((0, 0, h - .10), (W, D, .20), "marble", .045)
    if tools:
        with b.at(move(-W * .26, D * .14, h)):
            magnifier(b, .72, .30)
        with b.at(move(W * .20, -D * .14, h)):
            vise(b, 1.25)


def barrel(b, s=1.0):
    """The tumbling barrel (A06 4) on its steel A frames, a crank at +x; stands on z 0, about 1.9 s high: twelve flat staves
    behind two riveted hoops, ribs over the joints of every other stave, stepped heads."""
    with b.at(k.Matrix.Scale(s, 4)):
        R, L, z = .52, .96, 1.28
        with b.at(move(0, 0, z) @ rot(90, "Y") @ rot(15)):
            seg = 12
            b.lathe([(R * .90, -L * .5), (R * .97, -L * .485), (R * .97, L * .485), (R * .90, L * .5)], "brass", seg, (True, True), True)
            for x in (-.36, .36):
                b.lathe([(R * .96, x * L - .055), (R * 1.035, x * L - .050), (R * 1.035, x * L + .050), (R * .96, x * L + .055)], "brass", seg)
            for sg in (-1, 1):
                b.lathe([(R * .96, sg * L * .47), (R * 1.03, sg * L * .475), (R * 1.03, sg * L * .505), (R * .97, sg * L * .515), (R * .84, sg * L * .515), (R * .82, sg * L * .497)][:: 1 if sg > 0 else -1], "brass", seg)
            for i in range(0, seg, 2):
                with b.at(rot(360 * i / seg)):
                    b.box((R * 1.0, 0, 0), (.045, .075, L * .96), "brass", .012)
                    for x in (-.455, -.36, .36, .455):
                        b.ball((R * 1.045, 0, x * L), .030, "brass", 8)
            for sg in (-1, 1):
                b.lathe([(R * .46, sg * L * .497), (R * .44, sg * (L * .5 + .03)), (R * .30, sg * (L * .5 + .035)), (R * .28, sg * (L * .5 + .07)), (R * .20, sg * (L * .5 + .08)), (.085, sg * (L * .5 + .13))][:: 1 if sg > 0 else -1], "brass", 28)
                for i in range(6):
                    a = math.radians(60 * i)
                    b.ball((R * .68 * math.cos(a), R * .68 * math.sin(a), sg * L * .5), .022, "brass", 8)
        b.cyl((-L * .5 - .26, 0, z), (L * .5 + .34, 0, z), .055, "brass", 14, .01)
        for sg in (-1, 1):
            x = sg * (L * .5 + .17)
            b.cyl((x - .07, 0, z), (x + .07, 0, z), .155, "steel", 24, .02)
            b.cyl((x + sg * .06, 0, z), (x + sg * .10, 0, z), .095, "brass", 20, .012)
            for sy in (-1, 1):
                m4.xbrace(b, (x, sy * .075, z - .03), (x + sg * .03, sy * .47, .10), .15, .12)
                b.box((x + sg * .03, sy * .48, .05), (.27, .24, .10), "steel", .025)
                b.box((x + sg * .03, sy * .455, .15), (.19, .16, .13), "steel", .025)
                m4.bolt(b, (x + sg * .095, sy * .385, .38), .042, (sg, 0, 0))
                m4.bolt(b, (x + sg * .125, sy * .455, .16), .036, (sg, 0, 0))
            b.box((x + sg * .02, 0, .42), (.11, .72, .13), "steel", .02)
        for sy in (-1, 1):
            b.box((0, sy * .36, .42), (L + .34, .10, .13), "steel", .02)
        x = L * .5 + .36
        b.ball((x, 0, z), .075, "brass", 14)
        b.tube([(x, 0, z), (x + .015, 0, z - .14), (x + .04, 0, z - .28), (x + .05, 0, z - .36)], [.045, .036, .034, .042], "brass", 10)
        b.ball((x + .05, 0, z - .37), .055, "brass", 12)
        with b.at(k.axis_z((x + .05, 0, z - .37), (1, 0, 0))):
            b.lathe([(.024, .03), (.036, .06), (.055, .10), (.066, .19), (.058, .28), (.035, .32), (0, .33)], "steel", 16)


def scale(b, h=1.0):
    """The balance (A06 5), its foot on z 0: a turned post, a double-curved beam with ball ends, broad pans on chains."""
    s = h
    b.lathe([(.255 * s, 0), (.265 * s, .02 * s), (.265 * s, .045 * s), (.235 * s, .06 * s), (.215 * s, .085 * s), (.15 * s, .11 * s), (.085 * s, .15 * s), (.055 * s, .20 * s), (.075 * s, .225 * s), (.055 * s, .245 * s), (.085 * s, .29 * s), (.095 * s, .33 * s),
             (.075 * s, .375 * s), (.055 * s, .395 * s), (.068 * s, .41 * s), (.050 * s, .43 * s), (.044 * s, .68 * s), (.066 * s, .695 * s), (.066 * s, .725 * s), (.046 * s, .74 * s), (.050 * s, .86 * s), (.072 * s, .88 * s), (.045 * s, .90 * s), (.066 * s, .94 * s), (.055 * s, .98 * s), (.022 * s, 1.02 * s), (.026 * s, 1.035 * s), (0, 1.06 * s)], "brass", 26, (True, False))
    b.cyl((0, -.085 * s, .81 * s), (0, .085 * s, .81 * s), .062 * s, "brass", 18, .01)
    for sy in (-1, 1):
        b.ball((0, sy * .085 * s, .81 * s), .030 * s, "brass", 10)
    A = .46 * s
    for sg in (-1, 1):
        P = [Vector((sg * x * A, 0, z * s)) for x, z in ((0, .815), (.18, .845), (.38, .875), (.58, .862), (.78, .812), (.92, .790), (1.0, .812))]
        path = l.spline(P, 4)
        b.tube([tuple(p) for p in path], [s * (.050 - .024 * i / (len(path) - 1)) for i in range(len(path))], "brass", 10, squash=(1, .62))
        b.ball((sg * A, 0, .815 * s), .046 * s, "brass", 14)
        b.ring((sg * A, 0, .755 * s), (0, 1, 0), .018 * s, .007 * s, "brass", 12, 5)
        z = .30 * s
        for i in range(3):
            a = 2 * math.pi * i / 3 + math.pi / 2
            b.chain((sg * A, 0, .745 * s), (sg * A + math.cos(a) * .205 * s, math.sin(a) * .205 * s, z + .02 * s), "brass", .042 * s, .0072 * s, 4, 6)
        with b.at(move(sg * A, 0, z)):
            b.lathe([(0, -.085 * s), (.045 * s, -.082 * s), (.10 * s, -.062 * s), (.200 * s, -.012 * s), (.222 * s, .010 * s), (.236 * s, .014 * s), (.236 * s, .030 * s), (.217 * s, .030 * s), (.190 * s, .004 * s), (.09 * s, -.045 * s), (0, -.062 * s)], "brass", 28)


def cluster(b, r=.35, h=.7, slot="raw_amethyst", seed=1, n=13):
    """A crystal cluster (A06 6) standing on z 0: one tall six-sided point, two rings of stout ones round it, rounded nubs
    at the foot."""
    rng = random.Random(seed)
    b.crystal((0, 0, -.02), (rng.uniform(-.04, .04), rng.uniform(-.04, .04), 1), r * .34, h, slot, rng, 6, .24, 1.0)
    m = max(4, n * 2 // 5)
    for i in range(n):
        first = i < m
        a = 2 * math.pi * ((i + rng.uniform(-.12, .12)) / m if first else (i - m + .5 + rng.uniform(-.15, .15)) / (n - m))
        q, t = (r * .34, .34) if first else (r * .56, .62)
        ln = h * ((.66 if first else .42) * rng.uniform(.86, 1.14))
        b.crystal((math.cos(a) * q, math.sin(a) * q, -.03), (math.cos(a) * t, math.sin(a) * t, 1), r * rng.uniform(.20, .25) * (1 if first else .86), ln, slot, rng, 6, .27, 1.0)
    for i in range(14):
        a = 2 * math.pi * i / 14 + rng.uniform(-.12, .12)
        s = r * rng.uniform(.24, .36)
        b.boulder((math.cos(a) * r * .86, math.sin(a) * r * .86, s * .22), (s, s, s * .95), slot, rng, 16)


# ------------------------------------------------------------------ cells

def cell_1(b):
    display_case(b)


def cell_2(b):
    gem_tray(b)


def cell_3(b):
    workbench(b)


def cell_4(b):
    barrel(b)


def cell_5(b):
    scale(b)


def cell_6(b):
    b.box((0, 0, -.27), (1.5, .8, .54), "marble", .05)
    with b.at(move(-.32, -.05, 0)):
        cluster(b, .34, .66, "raw_rose", 3)
    with b.at(move(.28, .05, 0)):
        cluster(b, .38, .92, "raw_amethyst", 5)


CELLS = [("진열장", (10, 348, 248, 682), cell_1, (22, 16)), ("보석 쟁반", (248, 485, 498, 668), cell_2, (24, 34)), ("작업대", (492, 328, 738, 684), cell_3, (22, 14)),
         ("굴림통", (732, 358, 1034, 684), cell_4, (30, 14)), ("저울", (1016, 348, 1270, 664), cell_5, (-4, 10)), ("수정 무더기", (1298, 438, 1532, 668), cell_6, (24, 18))]
