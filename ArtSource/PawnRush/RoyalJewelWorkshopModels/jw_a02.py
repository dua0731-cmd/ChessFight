"""Sheet A02: the lofts, their railing and brackets, the stand's top and the crown's cushion (R1123, 12-22)."""
import math
import jw_kit as k
from jw_kit import B, move, rot, arc, Vector
import jw_a01 as w


# ------------------------------------------------------------------ the loft

def lip(b, path, z, out=.13, closed=True, slot="gold"):
    """The gold rim round a slab, its top flush with the walking face: path CCW, the slab's edge."""
    # the sheet's full half-round, a fillet under it
    b.mould([(0, -.25), (out * .42, -.245), (out * .42, -.205), (out * .80, -.185), (out, -.145), (out * 1.02, -.10), (out * .92, -.055), (out * .66, -.02), (out * .30, -.004), (-.02, -.002)], path, slot, closed)


def inlay(b, path, inn=.32, closed=True, wd=.05, slot="gold"):
    """The gold line let into the floor along a slab's edge (the sheet's inner border)."""
    b.mould([(-inn, 0), (-inn - .006, .007), (-inn - wd + .006, .007), (-inn - wd, 0)], path, slot, closed)


def pier_block(b, x, y, z0, z1, hw=.47, slot="marble"):
    """The panelled block over a column where the slab's face passes it: a gold frame a side."""
    b.box((x, y, (z0 + z1) * .5), (hw * 2, hw * 2, z1 - z0), slot, .025)
    for q in range(4):
        with b.at(move(x, y, 0) @ rot(90 * q)):
            m = hw * .62
            bead(b, [(-m, z0 + .13), (m, z0 + .13), (m, z1 - .13), (-m, z1 - .13)], -hw - .002, .028)


def bead(b, pts, y=0.0, r=.022, slot="gold", dy=0):
    """A closed gold bead on a face at y, pts [(x, z)]."""
    b.tube([(x, y, z) for x, z in pts], r, slot, 6, closed=True)


def fascia(b, p, q, z0, z1, panels=None, slot="marble", inset=.045, frame=.14):
    """A panelled face from p to q (x, y), the outside to the right of the way; z0..z1. Raised frame, gold bead inside."""
    p, q = Vector((*p, 0)), Vector((*q, 0))
    L = (q - p).length
    h = z1 - z0
    n = panels or max(1, round(L / 2.2))
    with b.at(k.along(p, q - p)):                 # x along, y to the left (into the slab), z up
        b.quad([(0, inset, z0), (L, inset, z0), (L, inset, z1), (0, inset, z1)], slot)
        b.span((0, 0, z1 - frame), (L, inset + .02, z1), slot, .012, ("+y",))
        b.span((0, 0, z0), (L, inset + .02, z0 + frame), slot, .012, ("+y",))
        for i in range(n + 1):
            x = L * i / n
            a, c = max(0, x - frame * .7), min(L, x + frame * .7)
            b.span((a, .002, z0 + frame - .01), (c, inset + .02, z1 - frame + .01), slot, .012, ("+y",))
        for i in range(n):
            a, c = L * i / n + frame * .7 + .05, L * (i + 1) / n - frame * .7 - .05
            if i == 0: a += frame * 0
            zz0, zz1 = z0 + frame + .05, z1 - frame - .05
            if zz1 - zz0 > .06:
                bead(b, [(a, zz0), (c, zz0), (c, zz1), (a, zz1)], .03)


def spandrel(b, p, q, z, drop, t=.34, slot="marble", post=.0, rim=True):
    """A flat arch between two columns under the deck: from p to q (x, y), its top at z, `drop` deep at the columns."""
    p, q = Vector((*p, 0)), Vector((*q, 0))
    L = (q - p).length
    a = max(.02, post)
    span = L - 2 * a
    rise = drop - .16
    R = (span * span / 4 + rise * rise) / (2 * rise)
    n = 16
    half = math.asin(min(1, span / 2 / R))
    if rise > span / 2:
        half = math.pi - half
    low = [(L / 2 + R * math.sin(-half + 2 * half * i / n), z - .16 - R + R * math.cos(-half + 2 * half * i / n)) for i in range(n + 1)]
    with b.at(k.along(p, q - p)):
        for sy in (-1, 1):
            y = sy * t * .5
            for (x0, z0), (x1, z1) in zip(low, low[1:]):
                f = [(x0, y, z0), (x1, y, z1), (x1, y, z), (x0, y, z)]
                b.quad(f if sy < 0 else f[::-1], slot)
        for (x0, z0), (x1, z1) in zip(low, low[1:]):
            b.quad([(x0, -t * .5, z0), (x0, t * .5, z0), (x1, t * .5, z1), (x1, -t * .5, z1)], slot)
        if rim:
            for sy in (-1, 1):
                y = sy * (t * .5 + .004)
                b.tube([(x, y, zz + .06) for x, zz in low], .04, "gold", 6)
                for side in (low[:7], low[-7:][::-1]):      # the corner fields: a bead triangle each
                    tri = [(x + (.10 if side is low[:7] else 0), zz) for x, zz in side]
                    sg = 1 if side[0][0] < L / 2 else -1
                    x0 = side[0][0] + sg * .10
                    in_ = [(x + sg * .0, zz + .20) for x, zz in side if zz + .2 < z - .12 and (x - x0) * sg > .03]
                    if len(in_) > 2:
                        bead(b, [(x0, in_[0][1] + .0), *in_, (in_[-1][0], z - .10), (x0, z - .10)], y, .020)


def loft_column(b, x, y, z0, z1, r=.40, plinth=.5):
    """A marble column from a floor to the deck's underside."""
    b.box((x, y, z0 + plinth * .5), (r * 3.0, r * 3.0, plinth), "marble", .035)
    with b.at(move(x, y, 0)):
        w.column(b, r, z0 + plinth, z1, cap=r * 2.1, foot=r * 1.15, seg=24)


def deck(b, x0, y0, x1, y1, z, th=.6, top="floor", bottom="marble"):
    """A plain rectangular slab, its top the walking face."""
    b.quad([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], top)
    b.quad([(x0, y0, z - th), (x0, y1, z - th), (x1, y1, z - th), (x1, y0, z - th)], bottom)


# ------------------------------------------------------------------ railing (A02 3)

def baluster(b, x, z0, z1, r, slot="steel", seg=12):
    """A turned vase upright."""
    h = z1 - z0
    b.box((x, 0, z0 + h * .035), (r * 1.9, r * 1.9, h * .07), slot, r * .15)
    b.box((x, 0, z1 - h * .035), (r * 1.9, r * 1.9, h * .07), slot, r * .15)
    with b.at(move(x, 0, z0)):
        b.lathe([(r * .80, h * .07), (r * .86, h * .10), (r * .55, h * .14), (r * .72, h * .19), (r * 1.0, h * .30), (r * .96, h * .38), (r * .60, h * .55),
                 (r * .46, h * .66), (r * .70, h * .69), (r * .70, h * .73), (r * .46, h * .75), (r * .56, h * .86), (r * .84, h * .90), (r * .80, h * .93)], slot, seg)


def loft_rail(b, p, q, z, h=1.0, bay=1.6, slot="gold", bar="steel", s=.12, ends=(True, True), per=4, seg=12):
    """Brass posts with balls, a brass handrail, turned blue-steel uprights on a blue-steel foot rail; p..q (x, y) at z."""
    p, q = Vector((*p, 0)), Vector((*q, 0))
    L = (q - p).length
    n = max(1, round(L / bay))
    k0 = h / 1.2
    with b.at(k.along(p, q - p)):
        for i in range(n + 1):
            x = L * i / n
            if (i == 0 and not ends[0]) or (i == n and not ends[1]):
                continue
            b.box((x, 0, z + .09 * k0), (.36 * k0, .36 * k0, .18 * k0), slot, .025)
            with b.at(move(x, 0, z + .18 * k0)):
                R = .115 * k0
                H = h - .34 * k0
                b.lathe([(R * 1.42, 0), (R * 1.46, H * .05), (R * 1.12, H * .09), (R * 1.22, H * .13), (R * 1.0, H * .17), (R * .94, H * .82), (R * 1.2, H * .86), (R * 1.0, H * .90), (R * 1.35, H * .97), (R * 1.35, H)], slot, 14)
            for q in range(8):
                a = math.radians(45 * q + 22.5)
                b.cyl((x + math.cos(a) * .108 * k0, math.sin(a) * .108 * k0, z + .24 * k0), (x + math.cos(a) * .10 * k0, math.sin(a) * .10 * k0, z + h - .24 * k0), .030 * k0, slot, 8, 0)
            b.box((x, 0, z + h - .08 * k0), (.33 * k0, .33 * k0, .16 * k0), slot, .025)
            with b.at(move(x, 0, z + h)):
                b.lathe([(s * .8, 0), (s * .8, s * .12), (s * .4, s * .3), (s * .42, s * .5)], slot, 12)
                b.ball((0, 0, s * 1.35), s, slot, 14)
        b.box((L * .5, 0, z + h - .075 * k0), (L, .20 * k0, .10 * k0), slot, .025)
        b.box((L * .5, 0, z + h - .14 * k0), (L, .13 * k0, .06 * k0), slot, .015)
        b.box((L * .5, 0, z + .10 * k0), (L, .22 * k0, .12 * k0), bar, .02)
        for i in range(n):
            for j in range(per):
                baluster(b, L * i / n + .26 * k0 + (L / n - .52 * k0) * (j + .5) / per, z + .16 * k0, z + h - .16 * k0, .085 * k0, bar, seg)


# ------------------------------------------------------------------ the S bracket (A02 4)

def spline(P, m=5):
    """A smooth line through points."""
    P = [Vector(p) for p in P]
    out = []
    for i in range(len(P) - 1):
        a, p, q, c = P[max(0, i - 1)], P[i], P[i + 1], P[min(len(P) - 1, i + 2)]
        for j in range(m):
            t = j / m
            out.append(.5 * ((2 * p) + (q - a) * t + (2 * a - 5 * p + 4 * q - c) * t * t + (3 * p - a - 3 * q + c) * t ** 3))
    return out + [P[-1]]


def s_bracket(b, x, y, z, h, d, wd, slot="gold"):
    """The big S console under a loft (A02 4), its top at z, against a face at y (the room at -y). One broad band: it rolls
    up at the front under the shelf, arches back to the wall, sweeps out and down to the front and rolls up again inwards at
    its foot. Raised ribs edge it and wind into the eyes; the corner behind the arch holds a leaf scroll."""
    fine = k.DETAIL >= .95
    m = 5 if fine else 3

    def pt(u, v):                                           # u out of the face, v down, as shares of d and h
        return Vector((-d * u, z - h * v))
    c1, r1 = pt(.79, .205), h * .083                        # the rolls: the big one on top, the foot's
    c2, r2 = pt(.80, .895), h * .072
    # the rib over the band's back: off the top roll, arching to the wall side, down the back into the foot
    rib = spline([Vector((c1.x, c1.y + r1)), pt(.58, .135), pt(.38, .165), pt(.21, .235), pt(.125, .335), pt(.155, .445), pt(.29, .555), pt(.47, .645), pt(.62, .725), pt(.695, .800), pt(.735, .862)], m)
    # the band's front edge: out of the top roll's throat, over, down the front, round under the foot
    front = spline([Vector((c1.x + r1 * .92, c1.y + r1 * .30)), pt(.50, .215), pt(.385, .275), pt(.350, .360), pt(.420, .465), pt(.590, .575), pt(.800, .675), pt(.955, .775), Vector((c2.x - r2 * 1.28, c2.y + r2 * .25)), Vector((c2.x - r2 * .95, c2.y - r2 * .78)), Vector((c2.x, c2.y - r2 * 1.14))], m)
    body = [tuple(p) for p in rib] + [tuple(c2)] + [tuple(p) for p in front[::-1]] + [tuple(c1)]
    turn = move(x, y, 0) @ rot(90)
    with b.at(move(x, y, 0) @ rot(90) @ rot(90, "X")):
        b.plate(body, -wd * .43, wd * .43, slot, h * .006)
        # the corner behind the arch, sunk; its edge on the wall
        wall = spline([pt(-.01, .09), pt(-.01, .22), pt(.0, .335), pt(.045, .420), pt(.135, .492), pt(.250, .545)], m)
        corner = [tuple(p) for p in rib[m:m * 6 + 1]] + [tuple(p) for p in wall[::-1]] + [tuple(pt(.60, .09))]
        b.plate(corner, -wd * .33, wd * .33, slot, h * .004)
    N = 26 if fine else 14
    with b.at(turn):
        s1 = [(c1.x + r1 * (.30 ** (i / N)) * math.cos(math.radians(90 + 560 * i / N)), c1.y + r1 * (.30 ** (i / N)) * math.sin(math.radians(90 + 560 * i / N))) for i in range(N + 1)]
        s2 = [(c2.x + r2 * 1.14 * (.28 ** (i / N)) * math.cos(math.radians(270 + 560 * i / N)), c2.y + r2 * 1.14 * (.28 ** (i / N)) * math.sin(math.radians(270 + 560 * i / N))) for i in range(N + 1)]
        back_edge = s1[::-1] + [tuple(p) for p in rib[1:]]
        front_edge = [tuple(p) for p in front] + s2[1:]
        nb, nf = len(back_edge), len(front_edge)
        tb = [h * (.012 + .010 * min(1, i / N)) if i <= N else h * (.022 - .006 * (i - N) / (nb - N)) for i in range(nb)]
        tf = [h * .022 if i < nf - N else h * (.022 - .010 * (i - nf + N) / N) for i in range(nf)]
        for sg in (-1, 1):
            e0, e1 = sorted((sg * wd * .36, sg * wd * .50))
            w.strap(b, back_edge, e0, e1, tb, slot, .3)
            w.strap(b, front_edge, e0, e1, tf, slot, .3)
            w.strap(b, [tuple(p) for p in wall], e0, e1, [h * (.018 - .012 * max(0, i / (len(wall) - 1) - .7) / .3) for i in range(len(wall))], slot, .3)      # the corner's own edge, into the band's back
            # a second rib along the band's flank, between the two
            lo = [p.lerp(q, .62) for p, q in zip(rib[m * 2:m * 8 + 1], front[m:m * 7 + 1])]
            if len(lo) > 3:
                b.tube([(p.x, sg * wd * .432, p.y) for p in lo], [h * (.003 + .009 * min(1, i / 4, (len(lo) - 1 - i) / 4)) for i in range(len(lo))], slot, 6)
            # the leaf scroll in the corner: a curl at the top by the wall, a stem down along it, leaves to the arch
            q0 = pt(.125, .165)
            cu = [(q0.x + h * .043 * (.30 ** (i / 14)) * math.cos(math.radians(-70 + 480 * i / 14)), q0.y + h * .043 * (.30 ** (i / 14)) * math.sin(math.radians(-70 + 480 * i / 14))) for i in range(15)]
            stem = [tuple(p) for p in spline([pt(.045, .455), pt(.045, .36), pt(.075, .27), Vector(cu[0])], 3)]
            line = stem[:-1] + cu
            b.tube([(p[0], sg * wd * .345, p[1]) for p in line], [h * (.008 + .006 * min(1, i / 6)) for i in range(len(line))], slot, 6)
            b.ball((q0.x, sg * wd * .345, q0.y), h * .015, slot, 8)
            for (u0, v0), (u1, v1), (u2, v2), g in (((.17, .125), (.27, .115), (.40, .135), 1.0), ((.17, .20), (.23, .19), (.31, .175), .9), ((.07, .27), (.115, .255), (.165, .245), .8),
                                                  ((.055, .33), (.085, .315), (.115, .30), .7), ((.05, .39), (.075, .385), (.105, .365), .6), ((.05, .44), (.08, .445), (.12, .43), .5)):
                A, M_, C = pt(u0, v0), pt(u1, v1), pt(u2, v2)
                b.tube([(A.x, sg * wd * .335, A.y), (M_.x, sg * wd * .355, M_.y), (C.x, sg * wd * .335, C.y)], [h * .008, h * .022 * g, h * .004], slot, 7)
        for c, r in ((c1, r1), (c2, r2 * 1.10)):
            b.cyl((c.x, -wd * .435, c.y), (c.x, wd * .435, c.y), r * .93, slot, 24, r * .05)
            for sg in (-1, 1):                              # the roll's face: two sunk lines, its eye
                b.cyl((c.x, sg * wd * .20, c.y), (c.x, sg * wd * .335, c.y), r * .985, slot, 24, r * .04)
                b.ball((c.x, sg * wd * .44, c.y), r * .27, slot, 12)
            b.cyl((c.x, -wd * .16, c.y), (c.x, wd * .16, c.y), r * 1.01, slot, 24, r * .05)
    # the shelf
    b.span((x - wd * .66, y - d * 1.04, z - h * .052), (x + wd * .66, y + .02, z), slot, .02, ("+y",))
    b.span((x - wd * .58, y - d * .98, z - h * .070), (x + wd * .58, y + .02, z - h * .050), slot, .008, ("+y",))
    b.span((x - wd * .53, y - d * .93, z - h * .096), (x + wd * .53, y + .02, z - h * .068), slot, .012, ("+y",))


# ------------------------------------------------------------------ the stand's top (A02 5) and the cushion (A02 6)

def stand_top(b, hw, hd, z0, z1, post=.34):
    """The marble box: a plinth, corner piers with gold caps and panels, a gold-beaded field a side, red velvet let into
    its top. Half sizes hw, hd (the graybox's); the mouldings stand under 10 cm out of it."""
    h = z1 - z0
    ix, iy = hw - .05, hd - .05
    b.span((-hw - .07, -hd - .07, z0), (hw + .07, hd + .07, z0 + h * .13), "marble", .03)
    b.span((-ix, -iy, z0 + h * .1), (ix, iy, z1 - .10), "marble", .01, ("-z",))
    rect = [(-ix, -iy), (ix, -iy), (ix, iy), (-ix, iy)]
    with b.at(move(0, 0, z0 + h * .13)):
        b.mould([(-.01, 0), (.05, 0), (.06, .025), (.045, .05), (.02, .07), (-.01, .075)], rect, "gold")
    with b.at(move(0, 0, z1 - .17)):
        b.mould([(-.01, 0), (.03, .0), (.05, .03), (.05, .06), (.085, .10), (.085, .145), (.06, .17), (-.02, .17)], rect, "gold")
    # the velvet: a low swell from its gold edge
    n = 14
    g = [[b._v(((-1 + 2 * i / n) * (ix - .02), (-1 + 2 * j / n) * (iy - .02), z1 - .02 + .085 * (max(0, (1 - abs(-1 + 2 * i / n) ** 4) * (1 - abs(-1 + 2 * j / n) ** 4)) ** .5))) for i in range(n + 1)] for j in range(n + 1)]
    for j in range(n):
        for i in range(n):
            b.face([g[j][i], g[j][i + 1], g[j + 1][i + 1], g[j + 1][i]], "velvet")
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * (hw - post * .5 + .035), sy * (hd - post * .5 + .035)
            b.span((x - post * .5 - .03, y - post * .5 - .03, z0), (x + post * .5 + .03, y + post * .5 + .03, z0 + h * .13), "marble", .02)
            b.box((x, y, (z0 + z1) * .5), (post, post, h - .1), "marble", .02)
            b.box((x, y, z0 + h * .19), (post + .08, post + .08, .13), "gold", .035)
            b.box((x, y, z1 - .22), (post + .05, post + .05, .10), "gold", .025)
            b.box((x, y, z1 - .125), (post + .11, post + .11, .07), "gold", .02)
            b.box((x, y, z1 - .04), (post + .07, post + .07, .13), "marble", .025)
            for q in range(4):
                with b.at(move(x, y, 0) @ rot(90 * q)):
                    e = post * .5 + .002
                    bead(b, [(-post * .3, z0 + h * .30), (post * .3, z0 + h * .30), (post * .3, z1 - .34), (-post * .3, z1 - .34)], -e, .030)
    for q in range(4):                                    # the side fields
        with b.at(rot(90 * q)):
            W, D = (ix, iy) if q % 2 == 0 else (iy, ix)
            x1 = W - post - .08
            za, zc = z0 + h * .30, z1 - .32
            c = .10
            bead(b, [(-x1 + c, za), (x1 - c, za), (x1 - c * .3, za + c * .3), (x1, za + c), (x1, zc - c), (x1 - c * .3, zc - c * .3), (x1 - c, zc), (-x1 + c, zc), (-x1 + c * .3, zc - c * .3), (-x1, zc - c), (-x1, za + c), (-x1 + c * .3, za + c * .3)], -D - .002, .02)


def cushion(b, W, D, H, slot="velvet", seg=30, seat=None):
    """A plump cushion standing on z 0: pinched corners, a hollow where the crown sits, gold rope at the seam, tassels."""
    def pt(u, v, top):
        # u, v in -1..1: outline pulled in at the sides' middles, corners pointed
        k0 = 1 - .075 * (1 - abs(v) ** 2.0)
        k1 = 1 - .075 * (1 - abs(u) ** 2.0)
        x, y = u * W * .5 * k0, v * D * .5 * k1
        e = max(0.0, (1 - abs(u) ** 3.2) * (1 - abs(v) ** 3.2)) ** .34
        c = (abs(u) * abs(v)) ** 2
        seam = .44 + .20 * c
        if not top:
            return (x, y, H * max(0.0, seam - (.46 + .20 * c) * e))
        crease = (math.exp(-(u / .10) ** 2) * (1 - abs(v)) ** .6 + math.exp(-(v / .10) ** 2) * (1 - abs(u)) ** .6) * .075
        folds = .022 * math.sin(9 * math.atan2(v, u) * 2) * (1 - e) * max(abs(u), abs(v))
        dent = .20 * math.exp(-(u * u + v * v) * 9) if seat is None else (1.10 - seat / H) * math.exp(-(u * u + v * v) * 5.5)      # where the crown sits
        return (x, y, H * (seam + .78 * e - dent - crease * e + folds * (1 if e > 0 else 0)))
    for top in (True, False):
        g = [[b._v(pt(-1 + 2 * i / seg, -1 + 2 * j / seg, top)) for i in range(seg + 1)] for j in range(seg + 1)]
        for j in range(seg):
            for i in range(seg):
                q = [g[j][i], g[j][i + 1], g[j + 1][i + 1], g[j + 1][i]]
                b.face(q if top else q[::-1], slot)
    edge = []
    for s0, s1 in (((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1))):
        for i in range(10):
            t = i / 10
            edge.append(Vector(pt(s0[0] + (s1[0] - s0[0]) * t, s0[1] + (s1[1] - s0[1]) * t, True)))
    # rope: three strands wound round the seam
    fine = []
    n = len(edge)
    for i in range(n):
        for q in range(6):
            fine.append(edge[i].lerp(edge[(i + 1) % n], q / 6))
    m = len(fine)
    r = H * .075
    turns = 30
    for s in range(3):
        path = []
        for i in range(m):
            d = (fine[(i + 1) % m] - fine[i - 1]).normalized()
            sd = Vector((0, 0, 1)).cross(d).normalized()
            a = 2 * math.pi * (turns * i / m + s / 3)
            path.append(fine[i] + (sd * math.cos(a) + Vector((0, 0, 1)) * math.sin(a)) * r * .62)
        b.tube(path, r * .68, "gold", 5, closed=True)
    for sx in (-1, 1):
        for sy in (-1, 1):
            c = Vector(pt(sx, sy, True))
            d = Vector((sx, sy, 0)).normalized()
            p = c + d * H * .10
            b.ball(p, H * .13, "gold", 12)
            b.tube([p, p + d * H * .07 + Vector((0, 0, -H * .06)), p + d * H * .09 + Vector((0, 0, -H * .16))], H * .035, "gold", 6)
            q = p + d * H * .09 + Vector((0, 0, -H * .20))
            with b.at(k.axis_z(q, d * .10 + Vector((0, 0, -1)))):
                b.lathe([(H * .05, -H * .1), (H * .1, -H * .04), (H * .075, 0), (H * .11, H * .05), (H * .15, H * .28), (H * .165, H * .40), (H * .12, H * .41), (0, H * .39)], "gold", 14)
                for i in range(14):
                    a = 2 * math.pi * i / 14
                    b.tube([(math.cos(a) * H * .085, math.sin(a) * H * .085, H * .02), (math.cos(a) * H * .15, math.sin(a) * H * .15, H * .28), (math.cos(a) * H * .165, math.sin(a) * H * .165, H * .43)], H * .022, "gold", 4)


# ------------------------------------------------------------------ cells

def loft_piece(b, e, z, cols, arches, r=.34, th=.62, plinth_h=.6):
    """A loft on its columns: e = the slab's outline (CCW), cols [(x, y)], arches [(p, q)]."""
    b.face([b._v((x, y, z)) for x, y in e], "marble")
    b.face([b._v((x, y, z - .84)) for x, y in e][::-1], "marble")
    with b.at(move(0, 0, z)):
        lip(b, e, z, .13)
        inlay(b, e)
    n = len(e)
    for i in range(n):
        fascia(b, e[i], e[(i + 1) % n], z - .82, z - .19)
    with b.at(move(0, 0, z - .84)):
        b.mould([(-.1, 0), (.03, 0), (.05, .03), (.02, .07), (-.02, .08)], e, "gold")
    for p, q in arches:
        spandrel(b, p, q, z - .82, 1.15, .42, post=.02)
    for x, y in cols:
        loft_column(b, x, y, 0, z - 1.45, r, plinth_h)
        pier_block(b, x, y, z - .84, z - .22, .5)
        b.box((x, y, z - 1.12), (.62, .62, .68), "marble", .02)
        for q in range(4):
            with b.at(move(x, y, 0) @ rot(90 * q)):
                bead(b, [(-.2, z - 1.36), (.2, z - 1.36), (.2, z - .98), (-.2, z - .98)], -.312, .018)


def cell_1(b):
    e = [(-3.0, -1.1), (3.0, -1.1), (3.0, 1.1), (-3.0, 1.1)]
    loft_piece(b, e, 6.2, [(-2.55, -.65), (2.55, -.65)], [((-2.55, -.65), (2.55, -.65))], .27)


def cell_2(b):
    with b.at(rot(45)):
        e = [(-1.1, -3.6), (1.1, -3.6), (1.1, 1.1), (-3.6, 1.1), (-3.6, -1.1), (-1.1, -1.1)]
        loft_piece(b, e, 6.2, [(-.65, -3.15), (-3.15, -.65), (-.65, -.65)], [((-.65, -3.15), (-.65, -.65)), ((-3.15, -.65), (-.65, -.65))], .27)


def cell_3(b):
    loft_rail(b, (-2.7, 0), (2.7, 0), 0, 1.2, 1.8, s=.13)


def cell_4(b):
    s_bracket(b, 0, 0, 1.9, 1.9, 1.02, .40)


def cell_5(b):
    stand_top(b, 1.9, 1.2, 0, 1.2)


def cell_6(b):
    cushion(b, 1.6, 1.6, .74)


CELLS = [("다락 판", (5, 362, 282, 675), cell_1, (-32, 18)), ("다락 모서리", (268, 362, 530, 665), cell_2, (0, 16)),
         ("난간", (515, 455, 845, 670), cell_3, (-30, 10)), ("S 받침", (835, 400, 980, 640), cell_4, (62, 8)),
         ("관대 윗돌", (960, 400, 1330, 660), cell_5, (-35, 30)), ("방석", (1325, 465, 1536, 645), cell_6, (-32, 30))]


def detail_1(b):
    s_bracket(b, 0, 0, 1.9, 1.9, 1.02, .40)


def detail_2(b):
    w.capital(b, .40, .92)
    b.lathe([(.40, -.35), (.40, .01)], "marble", 28)
    b.box((0, 0, 1.05), (1.15, 1.15, .28), "marble", .02)


DETAILS = [("S 받침", (838, 408, 970, 632), detail_1, (62, 8)), ("다락 기둥머리", (28, 474, 82, 512), detail_2, (-35, 4))]
