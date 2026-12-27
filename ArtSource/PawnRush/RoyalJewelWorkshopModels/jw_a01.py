"""Sheet A01: the hall's walls, blind arch, half column, cornice, skylight, doorways (R1123, 12-22).
Local frame of a wall piece: x along the wall, the room at -y, z up; the wall's face at y 0. See jw_kit."""
import math
import jw_kit as k
from jw_kit import B, move, rot, arc, Vector


# ------------------------------------------------------------------ small shapes

def strap(b, path, y0, y1, t, s, ch=.25, taper=None):
    """A flat band along a path in local XZ, y0..y1 wide, t thick (one or one a point): scrolls, hoods, hoops of sheet.
    taper: the width's share kept at each point."""
    P = [Vector((p[0], 0, p[1])) for p in path]
    n = len(P)
    ts = t if isinstance(t, (list, tuple)) else [t] * n
    rings, ln = [], [0.0]
    for i in range(n):
        d = (P[min(i + 1, n - 1)] - P[max(i - 1, 0)]).normalized()
        nn = Vector((-d.z, 0, d.x))
        h, c = ts[i] * .5, min(ts[i], y1 - y0) * ch
        sec = [(y0 + c, -h), (y1 - c, -h), (y1, -h + c), (y1, h - c), (y1 - c, h), (y0 + c, h), (y0, h - c), (y0, -h + c)]
        if taper:
            m, g = (y0 + y1) * .5, taper[i]
            sec = [(m + (y - m) * g, o) for y, o in sec]
        rings.append([b._v((P[i].x + nn.x * o, y, P[i].z + nn.z * o)) for y, o in sec])
        if i:
            ln.append(ln[-1] + (P[i] - P[i - 1]).length)
    w = [0, y1 - y0, y1 - y0, y1 - y0 + ts[0], y1 - y0 + ts[0], 2 * (y1 - y0) + ts[0], 2 * (y1 - y0) + ts[0], 2 * (y1 - y0 + ts[0]), 2 * (y1 - y0 + ts[0])]
    for i in range(n - 1):
        for j in range(8):
            q = (j + 1) % 8
            b.face([rings[i][q], rings[i][j], rings[i + 1][j], rings[i + 1][q]], s, [(ln[i], w[j + 1]), (ln[i], w[j]), (ln[i + 1], w[j]), (ln[i + 1], w[j + 1])])
    b.face(rings[0], s)
    b.face(rings[-1][::-1], s)


def spiral(cx, cz, r0, r1, a0, turns, n=26):
    """Points of a volute from radius r0 at angle a0 (degrees) in to r1."""
    n = 26 if k.DETAIL >= .95 else 13
    out = []
    for i in range(n + 1):
        u = i / n
        r = r0 * (r1 / r0) ** u
        a = math.radians(a0 + 360 * turns * u)
        out.append((cx + r * math.cos(a), cz + r * math.sin(a)))
    return out


def finial(b, x, y, z, s, slot="gold", post=.0):
    """The gold ball on its little block (the walls' top, the railings): s = the ball's radius."""
    b.box((x, y, z + s * .55), (s * 2.3, s * 2.3, s * 1.1), slot, s * .18)
    with b.at(move(x, y, z + s * 1.1)):
        b.lathe([(s * .95, 0), (s * .95, s * .2), (s * .45, s * .45), (s * .38, s * .75), (s * .62, s * .95), (s * .5, s * 1.1)], slot, 14, (True, False))
        b.ball((0, 0, s * 2.0), s, slot, 16)
        b.lathe([(s * .34, s * 2.92), (s * .26, s * 3.04), (s * .2, s * 3.14), (0, s * 3.2)], slot, 10)


BELL = [(1.0, .11), (1.0, .16), (1.02, .30), (1.12, .55), (1.34, .76), (1.42, .84)]


def bell(u):
    """The bell's radius (x the shaft's) at height u (x the capital's)."""
    for (a, p), (c, q) in zip(BELL, BELL[1:]):
        if u <= q:
            return a + (c - a) * max(0, u - p) / (q - p)
    return BELL[-1][0]


def leaf(b, ang, r, h, u0, u1, wd, slot, curl=.30):
    """One acanthus leaf of a capital, u0..u1 of its height: it hugs the bell, swells, its tip rolls over outwards; a rib
    down its middle, a scalloped edge."""
    M = 9 if k.DETAIL >= .95 else 6
    c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang))
    side = Vector((-s, c, 0))
    ln = (u1 - u0) * h
    tip = [(0, 0, .74), (.02, .26, .98), (.05, .50, 1.0), (.12, .72, .92), (.26, .90, .78), (.46, .985, .64), (.66, .94, .50), (.76, .82, .36), (.70, .72, .16)]
    P, W = [], []
    for i in range(M + 1):
        q = i / M * (len(tip) - 1)
        j = min(int(q), len(tip) - 2)
        o, v, g = (tip[j][n] + (tip[j + 1][n] - tip[j][n]) * (q - j) for n in range(3))
        R = r * bell(min(u0 + (u1 - u0) * v, .84)) + r * .055 + ln * curl * o
        P.append(Vector((c * R, s * R, h * u0 + ln * v)))
        W.append(wd * g * (1.0 if i % 2 else .90))
    SEC = ((-1, -.30), (-.70, .60), (-.24, .25), (0, 1.0), (.24, .25), (.70, .60), (1, -.30), (0, -.70)) if M == 9 else ((-1, -.1), (-.5, .5), (0, .9), (.5, .5), (1, -.1), (0, -.5))
    rings = []
    for i, p in enumerate(P):
        d = (P[min(i + 1, M)] - P[max(i - 1, 0)]).normalized()
        nn = side.cross(d).normalized()
        th = wd * .27
        rings.append([b._v(p + side * x * W[i] + nn * y * th) for x, y in SEC])
    n = len(SEC)
    for i in range(M):
        for j in range(n):
            q = (j + 1) % n
            b.face([rings[i][j], rings[i][q], rings[i + 1][q], rings[i + 1][j]], slot)
    b.face(rings[0][::-1], slot)
    b.face(rings[-1], slot)


def capital(b, r, h, slot="gold", half=False, square=None):
    """The gold capital (A02 1): neck ring, a bell with two rows of leaves rolling over, a scroll on each corner, a boss a
    side, the hollow-sided abacus. Local origin = its foot's middle; r = the shaft's top radius; h = the whole height."""
    a = square or r * 1.5                       # the abacus' half width
    fine = k.DETAIL >= .95
    b.lathe([(r * .98, 0), (r * 1.14, h * .012), (r * 1.20, h * .035), (r * 1.20, h * .065), (r * 1.14, h * .09)] + [(r * p, h * q) for p, q in BELL], slot, 28 if fine else 24)
    for i in range(8):                            # the back row, tall, between the front ones
        leaf(b, 45 * i + 22.5, r, h, .13, .70, r * .30, slot, .26)
    for i in range(8):                            # the front row
        leaf(b, 45 * i, r * 1.05, h, .12, .47, r * .37, slot, .34)
    for i in range(4):                            # the corner scrolls
        with b.at(rot(45 + 90 * i)):
            R, cx, cz = r * .40, a * 1.18 - r * .22, h * .675
            m = 18 if fine else 11
            vol = [(cx + R * (.26 ** (j / m)) * math.cos(math.radians(100 - 470 * j / m)), cz + R * (.26 ** (j / m)) * math.sin(math.radians(100 - 470 * j / m))) for j in range(m + 1)]
            stem = _line([(r * 1.10, h * .40), (r * 1.16, h * .56), (r * 1.30, h * .72), vol[0]], 2)
            P = stem + vol[1:]
            t = [r * .10] * len(stem) + [r * (.12 - .05 * j / m) for j in range(1, m + 1)]
            strap(b, P, -r * .20, r * .20, t, slot, .3)
            b.cyl((cx, -r * .15, cz), (cx, r * .15, cz), R * .78, slot, 18, R * .06)
            for sg in (-1, 1):
                b.ball((cx, sg * r * .155, cz), R * .27, slot, 10)
    for i in range(4):                            # a boss in the middle of each side
        with b.at(rot(90 * i) @ move(a * .90, 0, h * .80)):
            b.ball((0, 0, 0), r * .19, slot, 12)
            for j in range(6):
                t = math.radians(60 * j + 30)
                b.ball((-r * .05, math.cos(t) * r * .20, math.sin(t) * r * .20), r * .085, slot, 6)

    def con(q):                                   # the abacus: a square with hollowed sides and cut corners
        out = []
        for i in range(4):
            c0, c1 = math.radians(45 + 90 * i), math.radians(45 + 90 * (i + 1))
            p0 = Vector((math.cos(c0), math.sin(c0))) * q * 1.414
            p1 = Vector((math.cos(c1), math.sin(c1))) * q * 1.414
            mid = Vector((math.cos((c0 + c1) / 2), math.sin((c0 + c1) / 2)))
            for t in (.07, .25, .5, .75, .93):
                p = p0.lerp(p1, t)
                out.append(p - mid * q * .13 * math.sin(math.pi * t))
        return [tuple(p) for p in out]
    b.plate(con(a * .95), h * .84, h * .90, slot, h * .012)
    b.plate(con(a * 1.06), h * .895, h, slot, h * .02)


def base_rings(b, r, h, slot="gold"):
    """The turned gold foot of a column (h tall), r = the shaft's radius."""
    b.lathe([(r * 1.42, 0), (r * 1.46, h * .06), (r * 1.46, h * .2), (r * 1.4, h * .26), (r * 1.3, h * .29), (r * 1.36, h * .36), (r * 1.38, h * .46),
             (r * 1.32, h * .55), (r * 1.14, h * .6), (r * 1.12, h * .7), (r * 1.2, h * .76), (r * 1.22, h * .84), (r * 1.17, h * .92), (r * 1.0, h)], slot, 32, (True, False))


def column(b, r, z0, z1, cap=None, foot=None, plinth=.0, seg=28, half=False):
    """A whole column z0..z1: marble plinth block, gold foot, marble shaft (a little entasis), gold capital."""
    cap = cap or r * 2.6
    foot = foot or r * 1.1
    if plinth:
        b.box((0, 0, z0 + plinth * .5), (r * 3.2, r * 3.2, plinth), "marble", .03)
    with b.at(move(0, 0, z0 + plinth)):
        base_rings(b, r, foot)
    a, c = z0 + plinth + foot, z1 - cap
    b.lathe([(r * 1.06, a - .01), (r, a + r * .25), (r * 1.0, a + (c - a) * .35), (r * .9, c - r * .2), (r * .95, c + .01)], "marble", seg)
    with b.at(move(0, 0, c)):
        capital(b, r * .92, cap, half=half)


# ------------------------------------------------------------------ mouldings along a wall

def band(b, x0, x1, z, section, s, y=0.0):
    """A moulding along the wall: section [(out into the room, up)] bottom to top, from the wall's face."""
    n = len(section)
    lo = [b._v((x0, y - o, z + u)) for o, u in section]
    hi = [b._v((x1, y - o, z + u)) for o, u in section]
    run = 0.0
    for j in range(n - 1):
        sl = s[j] if isinstance(s, (list, tuple)) else s
        d = math.dist(section[j], section[j + 1])
        g = k.draw(sl, x1 - x0)
        uv = [(x0 * g, run), (x1 * g, run), (x1 * g, run + d), (x0 * g, run + d)] if sl in k.METAL else None
        b.face([lo[j], hi[j], hi[j + 1], lo[j + 1]], sl, uv)
        run += d
    sl = s[0] if isinstance(s, (list, tuple)) else s
    b.face(lo[::-1], sl)
    b.face(hi, sl)


def plinth(b, x0, x1, z, h=.8, out=.08, y=0.0):
    """The marble skirting with its brass line (A01 1)."""
    band(b, x0, x1, z, [(0, 0), (out, 0), (out, h - .03), (out - .03, h), (0, h)], "marble", y)
    for x in (x0, x1):                            # its ends
        b.box((x, y - out * .52, z + h * .5), (.03, out * 1.04, h - .01), "marble", .005)
    band(b, x0, x1, z + h, [(0, 0), (out * .55, 0), (out * .8, .02), (out * .9, .05), (out * .8, .08), (out * .55, .1), (0, .1)], "gold", y)


COPING = [(0, 0), (.05, 0), (.05, .10), (.11, .16), (.17, .20), (.17, .27), (.24, .31), (.24, .53), (.21, .56), (0, .56)]


def rail(b, x0, x1, y, z, step=2.8, s=.13):
    """The low gold rail and balls on a wall's top (A01 1, 2)."""
    n = max(1, round((x1 - x0) / step))
    for i in range(n + 1):
        finial(b, x0 + (x1 - x0) * i / n, y, z, s)
    b.tube([(x0, y, z + s * .8), (x1, y, z + s * .8)], s * .36, "gold", 8)


# ------------------------------------------------------------------ wall panels

def face(b, x0, x1, z0, z1, s="stone", y=0.0, hole=None):
    """The wall's face; hole = (cx, half width, sill, spring) of an arched opening (radius = half width)."""
    if hole is None:
        b.quad([(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], s)
        return
    cx, w, sill, spring = hole
    a, c = cx - w, cx + w
    Q = lambda *p: b.quad([(px, y, pz) for px, pz in p], s)
    if sill > z0:
        Q((x0, z0), (x1, z0), (x1, sill), (x0, sill))
    Q((x0, sill), (a, sill), (a, spring), (x0, spring))
    Q((c, sill), (x1, sill), (x1, spring), (c, spring))
    top = arc(cx, spring, w, 180, 0, 24)
    Q((x0, spring), (a, spring), (a, z1), (x0, z1))
    Q((c, spring), (x1, spring), (x1, z1), (c, z1))
    for p, q in zip(top, top[1:]):
        Q(p, q, (q[0], z1), (p[0], z1))


def rosette(b, x, y, z, r, slot="gold"):
    with b.at(k.axis_z((x, y, z), (0, -1, 0))):
        b.lathe([(r * 1.0, 0), (r * 1.02, r * .15), (r * .82, r * .26), (r * .72, r * .2), (r * .66, r * .24), (r * .5, r * .56), (r * .28, r * .74), (0, r * .8)], slot, 18)


def blind_arch(b, cx, half, sill, spring, depth=.28, fr=.62, back=True):
    """The recess and its frame (A01 2): stone jambs, a stepped archivolt, gold imposts with rosettes, the gold keystone.
    The frame stands .07 - .1 out of the face; the back is `depth` in. fr = the frame's width."""
    # the recess
    a, c = cx - half, cx + half
    top = arc(cx, spring, half, 180, 0, 24)
    ring = [(a, sill)] + top + [(c, sill)]
    for p, q in zip(ring, ring[1:]):
        b.quad([(p[0], 0, p[1]), (p[0], depth, p[1]), (q[0], depth, q[1]), (q[0], 0, q[1])], "stone")
    b.quad([(a, 0, sill), (c, 0, sill), (c, depth, sill), (a, depth, sill)], "stone")
    for p, q in zip(top, top[1:]) if back else ():
        b.quad([(p[0], depth, sill), (q[0], depth, sill), (q[0], depth, q[1]), (p[0], depth, p[1])], "stone")
    # the archivolt: three steps, swept round the opening
    sec = [(0, 0), (0, .085), (fr * .03, .11), (fr * .14, .11), (fr * .17, .085), (fr * .20, .085), (fr * .22, .15), (fr * .25, .165), (fr * .60, .165), (fr * .63, .125), (fr * .67, .125), (fr * .70, .20), (fr * .76, .25), (fr * .88, .255), (fr * .97, .21), (fr, .15), (fr, 0)]
    n = 24 if k.DETAIL >= .95 else 20
    rows = []
    for i in range(n + 1):
        t = math.radians(180 - 180 * i / n)
        rows.append([b._v((cx + (half + o) * math.cos(t), -u, spring + (half + o) * math.sin(t))) for o, u in sec])
    for p, q in zip(rows, rows[1:]):
        for j in range(len(sec) - 1):
            b.face([p[j], q[j], q[j + 1], p[j + 1]], "stone")
    # jambs under the imposts, the sill block
    for sg in (-1, 1):
        x = cx + sg * (half + fr * .5)
        b.span((x - fr * .5, -.15, sill), (x + fr * .5, .02, spring), "stone", .015, ("+y",))
        b.span((x - fr * .30, -.172, sill + .25), (x + fr * .30, -.14, spring - .80), "stone", .02, ("+y",))
        w = fr * .72                            # the gold impost
        b.span((x - w * .84, -.20, spring - .66), (x + w * .84, .02, spring - .10), "gold", .02, ("+y",))
        with b.at(move(x, 0, 0)):                 # its cap: three steps flaring out
            for g, u, z0, z1 in ((.92, .225, -.14, -.075), (1.02, .26, -.08, -.01), (1.18, .315, -.015, .15)):
                b.span((-w * g, -u, spring + z0), (w * g, .02, spring + z1), "gold", .022, ("+y",))
        b.span((x - w * .93, -.235, spring - .74), (x + w * .93, .02, spring - .64), "gold", .02, ("+y",))
        with b.at(k.axis_z((x, -.20, spring - .38), (0, -1, 0))):
            b.lathe([(.185, -.01), (.185, .035), (.16, .05), (.135, .03)], "gold", 20)
            b.ball((0, 0, .035), .125, "gold", 14)
    b.span((cx - half - fr * 1.10, -.17, sill - .42), (cx + half + fr * 1.10, .02, sill - .10), "stone", .03, ("+y",))
    b.span((cx - half - fr * 1.22, -.25, sill - .13), (cx + half + fr * 1.22, .02, sill), "stone", .035, ("+y",))
    keystone(b, cx, spring + half - .16, fr * .60, fr + .34, -.10, .32)


def keystone(b, x, z, w, h, y=-.05, d=.2):
    """The gold keystone (A01 2): a wedge narrowing down, a lipped head flaring over it, a ball in a ring."""
    with b.at(move(x, y + .1, z) @ rot(90, "X")):
        b.plate([(-w * .60, 0), (w * .60, 0), (w * .84, h * .80), (-w * .84, h * .80)], .02, d, "gold", .022)
        b.plate([(-w * .84, h * .78), (w * .84, h * .78), (w * 1.06, h * .90), (w * 1.06, h), (-w * 1.06, h), (-w * 1.06, h * .90)], .02, d + .07, "gold", .022)
    with b.at(k.axis_z((x, y + .1 - d, z + h * .42), (0, -1, 0))):
        b.lathe([(w * .52, -.01), (w * .52, w * .08), (w * .45, w * .11), (w * .38, w * .06)], "gold", 20)
        b.ball((0, 0, w * .10), w * .34, "gold", 16)


def stone_wall(b, x0, x1, z0, z1, hole=None, t=.5, outside=True):
    face(b, x0, x1, z0, z1, "stone", 0, hole)
    if outside:
        b.quad([(x1, t, z0), (x0, t, z0), (x0, t, z1), (x1, t, z1)], "stone")


# ------------------------------------------------------------------ half column (A01 3)

def scroll_capital(b, r, h, slot="gold"):
    """The half column's capital (A01 3): a thick neck ring, a fluted bell, two big scrolls that roll outwards beside an egg
    in its frame, a lipped slab on top. Local origin = its foot's middle, the room at -y; r = the shaft's top radius."""
    fine = k.DETAIL >= .95
    b.lathe([(r * .98, 0), (r * 1.16, h * .010), (r * 1.22, h * .025), (r * 1.265, h * .048), (r * 1.275, h * .068), (r * 1.25, h * .092), (r * 1.18, h * .112), (r * 1.06, h * .125), (r * 1.02, h * .135), (r * .99, h * .17), (r * 1.0, h * .42), (r * 1.10, h * .62), (r * 1.26, h * .80), (r * 1.30, h * .86)], slot, 28)
    n = 11 if fine else 7                                   # the flutes' ridges, a rounded tongue each
    for i in range(n):
        a = math.radians(188 + 164 * i / (n - 1))
        c, s_ = math.cos(a), math.sin(a)
        tall = .44 if i % 2 else .52
        b.tube([(c * r * .97, s_ * r * .97, h * .13), (c * r * 1.0, s_ * r * 1.0, h * .30), (c * r * 1.05, s_ * r * 1.05, h * tall), (c * r * 1.13, s_ * r * 1.13, h * (tall + .05))], [r * .125, r * .125, r * .12, r * .05], slot, 6, squash=(1, .8))
    y0, y1 = -r * 1.34, r * .20
    R, cx, cz = r * .50, r * 1.34, h * .655
    m = 22 if fine else 13
    for sg in (-1, 1):
        # the scroll's roll, back to the wall
        b.cyl((sg * cx, y0 + r * .05, cz), (sg * cx, y1, cz), R * .90, slot, 22, R * .08)
        b.cyl((sg * cx, y0 * .45, cz), (sg * cx, y0 * .20, cz), R * .97, slot, 22, R * .06)
        # its band: up the bell, over the top, round into the eye
        up = [(r * .50, h * .16), (r * .54, h * .34), (r * .64, h * .52), (r * .84, h * .70), (r * 1.08, h * .80)]
        vol = [(cx + R * (.24 ** (i / m)) * math.cos(math.radians(100 - 500 * i / m)), cz + R * (.24 ** (i / m)) * math.sin(math.radians(100 - 500 * i / m))) for i in range(m + 1)]
        P = [tuple(p) for p in _line(up + [vol[0]], 3)] + vol[1:]
        t = [r * (.10 + .05 * min(1, i / 8)) for i in range(len(P) - m)] + [r * (.15 - .07 * i / m) for i in range(1, m + 1)]
        strap(b, [(sg * p, q) for p, q in P], y0, y0 + r * .34, t[:len(P)], slot, .3)
        # a second ridge inside it, and the web between the band and the bell
        q2 = _line([(r * .30, h * .16), (r * .33, h * .36), (r * .42, h * .50)], 3)
        strap(b, [(sg * p[0], p[1]) for p in q2], y0 + r * .10, y0 + r * .36, r * .07, slot, .3)
        web = [(r * .42, h * .15)] + [(p[0] + r * .02, p[1]) for p in _line(up, 3)] + [(cx, cz + R * .7), (cx - R * .8, cz - R * .1), (r * 1.02, h * .44), (r * .96, h * .15)]
        with b.at(rot(90, "X")):
            b.plate([(sg * p, q) for p, q in web], r * .55, -y0 - r * .26, slot, r * .02)
        for q in range(3):
            u = (q + .8) / 3
            line = [(r * (.54 + .40 * u), h * .15), (r * (.58 + .40 * u), h * .34), (r * (.68 + .36 * u), h * (.50 - .02 * u)), (r * (.86 + .22 * u), h * (.66 - .08 * u)), (cx - R * (.30 + .1 * u), cz + R * (.45 - .55 * u))]
            b.tube([(sg * p, y0 + r * (.26 + .10 * u), zz) for p, zz in _line(line, 3)], [r * .085] * 9 + [r * .07, r * .055, r * .04, r * .03], slot, 7)
        with b.at(k.axis_z((sg * cx, y0 + r * .04, cz), (0, -1, 0))):
            b.ball((0, 0, 0), R * .30, slot, 14)
    # the egg in its frame
    e = r * .37
    with b.at(move(0, -r * 1.12, h * .66)):
        N = 12
        b.lathe([(e * math.sin(math.pi * i / N) * (1 + .10 * math.cos(math.pi * i / N) * -1), -e * 1.22 * math.cos(math.pi * i / N)) for i in range(N + 1)], slot, 20)
        fr = [(math.sin(math.radians(a)) * e * 1.22, -r * .10, -math.cos(math.radians(a)) * e * 1.52 + e * .05) for a in range(-140, 141, 20)]
        b.tube(fr, r * .06, slot, 8)
        b.ball((0, -r * .06, e * 1.62), r * .11, slot, 10)
    for q, zz in ((0, .385), (-.24, .40), (.24, .40)):
        b.ball((q * r, -r * 1.14 + abs(q) * r * .12, h * zz), r * .095, slot, 10)
    for q in (-.62, .62):
        b.ball((q * r, -r * 1.22, h * .80), r * .09, slot, 8)
    # the slab
    for w0, z0, z1 in ((1.42, .855, .90), (1.68, .895, .985), (1.60, .98, 1.0)):
        b.box((0, -r * .36, h * (z0 + z1) * .5), (r * w0 * 2, r * (w0 * 2 - .72), h * (z1 - z0)), slot, h * .012)


def _line(P, m):
    """A smooth line through points."""
    P = [Vector(p) for p in P]
    out = []
    for i in range(len(P) - 1):
        a, p, q, c = P[max(0, i - 1)], P[i], P[i + 1], P[min(len(P) - 1, i + 2)]
        out += [tuple(.5 * ((2 * p) + (q - a) * (j / m) + (2 * a - 5 * p + 4 * q - c) * (j / m) ** 2 + (3 * p - a - 3 * q + c) * (j / m) ** 3)) for j in range(m)]
    return out + [tuple(P[-1])]


def half_column(b, x, z0, z1, r=.5, w=None):
    """A marble three-quarter column on a stone backing strip, gold foot and capital (z0..z1)."""
    w = w or r * 1.62
    b.span((x - w, -.16, z0), (x + w, .02, z1 - r * .5), "stone", .02, ("+y",))
    b.span((x - w * 1.16, -r * 2.15, z0), (x + w * 1.16, .02, z0 + r * .95), "stone", .035, ("+y",))
    with b.at(move(x, -.16 - r * .42, 0)):
        a, c = z0 + r * 2.15, z1 - r * .5 - r * 2.55
        with b.at(move(0, 0, z0 + r * .95)):
            base_rings(b, r, r * 1.2)
        b.lathe([(r * 1.06, a - .01), (r, a + r * .25), (r, a + (c - a) * .35), (r * .92, c - r * .2), (r * .95, c + .01)], "marble", 28)
        with b.at(move(0, 0, c)):
            scroll_capital(b, r * .94, r * 2.55)
    b.span((x - w * 1.10, -r * 2.2, z1 - r * .5), (x + w * 1.10, .02, z1 - r * .12), "stone", .03, ("+y",))
    b.span((x - w * 1.18, -r * 2.36, z1 - r * .14), (x + w * 1.18, .02, z1), "stone", .02, ("+y",))


# ------------------------------------------------------------------ cornice (A01 4)

def bracket(b, x, z, h, d, w, slot="gold"):
    """The scroll bracket under a shelf (A01 4): its top at z, h tall, d deep into the room, w wide. A fat roll lies across
    its front, an eye in a rolled rim at each end; under it the body curls back to a fluted stem on the wall, a collar, a
    ball and its drop under the stem."""
    fine = k.DETAIL >= .5
    r = h * .150                                            # the end discs
    cy, cz = -d * .72, z - h * .055 - r * 1.12
    H = w * .5
    D = -cy + r * 1.12                                      # the top plate ends over the roll's front
    b.span((x - w * .52, -D, z - h * .035), (x + w * .52, .02, z), slot, h * .012, ("+y",))
    b.span((x - w * .44, -D * .94, z - h * .060), (x + w * .44, .02, z - h * .03), slot, h * .015, ("+y",))
    with b.at(move(x, cy, cz) @ rot(90, "Y")):
        P = [(r * .62, .93), (r * .74, .97), (r * .90, 1.0), (r * 1.02, .985), (r * 1.06, .93), (r * 1.0, .86), (r * .88, .82), (r * .86, .58), (r * .96, .555), (r * 1.10, .545), (r * 1.14, .51), (r * 1.09, .475), (r * 1.16, .43), (r * 1.29, .30), (r * 1.36, .14), (r * 1.38, 0)]
        half = [(q, -s_ * H) for q, s_ in P]
        b.lathe(half + [(q, -s_) for q, s_ in half[-2::-1]], slot, 24)
        for sg in (-1, 1):
            b.lathe([(0, sg * H * .92), (r * .64, sg * H * .92)][::-1 if sg > 0 else 1], slot, 24)
            b.ball((0, 0, sg * H * .93), r * .43, slot, 14)
    # the body: a tongue under the roll, sweeping back into the stem's foot
    sy = -h * .20                                           # the stem's axis off the wall
    zf = z - h * .60
    path = [Vector((x, cy - r * .10, cz - r * .75)), Vector((x, cy * .72 + sy * .28, cz - r * 1.25)), Vector((x, cy * .38 + sy * .62, cz - r * 1.65)), Vector((x, sy * 1.15, zf - h * .01))]
    b.tube(path, [r * .92, r * .86, r * .70, r * .52], slot, 14, squash=(.80, 1.12))
    b.span((x - w * .20, cy, z - h * .30), (x + w * .20, sy, z - h * .08), slot, h * .02)
    for sg in (-1, 1):                                      # the scroll's two edges, from the shelf over the roll's neck down to the foot
        X = x + sg * w * .235
        e = [(X, sy * .6, z - h * .11), (X, sy * 1.25, z - h * .24), (X, sy * 1.7, cz - r * .60), (X, cy * .55 + sy * .45, cz - r * 1.05), (X, cy * .36 + sy * .64, cz - r * 1.55), (x + sg * w * .14, sy * 1.2, zf + h * .02)]
        b.tube(e, [h * .030, h * .034, h * .036, h * .040, h * .036, h * .026], slot, 8)
    # the stem, fluted, flaring to the shelf
    with b.at(move(x, sy, 0)):
        b.lathe([(h * .135, zf - h * .01), (h * .128, z - h * .42), (h * .138, z - h * .26), (h * .170, z - h * .15), (h * .215, z - h * .09)], slot, 18)
        for i in range(9 if fine else 5):
            a = math.radians(180 + 180 * (i + .5) / (9 if fine else 5))
            c, s_ = math.cos(a), math.sin(a)
            b.tube([(c * h * .130, s_ * h * .130, zf), (c * h * .124, s_ * h * .124, z - h * .42), (c * h * .136, s_ * h * .136, z - h * .26), (c * h * .174, s_ * h * .174, z - h * .145)], [h * .022, h * .022, h * .024, h * .029], slot, 6)
        rb = h * .172
        zb = z - h + h * .068 + rb
        b.lathe([(0, z - h), (h * .045, z - h + h * .006), (h * .078, z - h + h * .030), (h * .086, z - h + h * .056), (h * .080, z - h + h * .080), (h * .090, z - h + h * .096),
                 (rb * .80, zb - rb * .60), (rb * .94, zb - rb * .34), (rb, zb), (rb * .95, zb + rb * .31), (rb * .84, zb + rb * .54), (rb * .86, zb + rb * .60), (rb * .98, zb + rb * .64), (rb * .98, zb + rb * .80), (rb * .84, zb + rb * .86), (h * .140, zb + rb * .98), (h * .135, zf + h * .02)], slot, 24)
    b.span((x - h * .135, -h * .07, zb - rb * .2), (x + h * .135, .02, z - h * .08), slot, h * .02, ("+y",))


def gallery_rail(b, pts, z, h=.62, r=.05, step=1.0, s=.125, slot="gold", posts=None, last=True):
    """The low gold rail on a shelf or a wall: a ball post at every corner of pts [(x, y)], turned uprights between."""
    for x, y in pts if last else pts[:-1]:
        with b.at(move(x, y, z)):
            b.lathe([(.165, 0), (.170, .02), (.165, .05), (.125, .075), (.110, .10), (.108, h - .14), (.135, h - .12), (.135, h - .08), (.115, h - .06), (.115, h - .03), (.155, h - .01), (.155, h + .04), (0, h + .045)], slot, 18)
        finial(b, x, y, z + h + .02, s, slot)
    for p, q in zip(pts, pts[1:]):
        p, q = Vector((*p, 0)), Vector((*q, 0))
        for u in (.42, .90):
            b.tube([p + Vector((0, 0, z + h * u)), q + Vector((0, 0, z + h * u))], r, slot, 8)
        n = max(1, round((q - p).length / step))
        for i in range(1, n):
            c = p.lerp(q, i / n)
            with b.at(move(c.x, c.y, z)):
                b.lathe([(r * 2.4, 0), (r * 2.4, r * .6), (r * 1.7, r * 1.2), (r * 1.35, r * 1.7), (r * 1.25, h * .72), (r * 1.7, h * .75), (r * 1.7, h * .82), (r * 1.4, h * .84), (r * 1.9, h * .87), (r * 1.9, h * .97), (r * 1.3, h * 1.01), (0, h * 1.02)], slot, 12)


def cornice(b, x0, x1, z, d=.9, step=3.2, railing=True, ends=False, uprights=1.1):
    """The shelf along a wall's top (A01 4): gold bed mould, marble shelf, gold rail with balls on it, scroll brackets.
    z = the shelf's top; d = how far it stands into the room."""
    band(b, x0 + .04, x1 - .04, z - .54, [(0, 0), (d * .72, 0), (d * .76, .04), (d * .86, .06), (d * .92, .13), (d * .96, .13), (d * .96, .19), (0, .19)], "gold")
    band(b, x0, x1, z - .35, [(0, 0), (d * .97, 0), (d, .03), (d, .32), (d * .97, .35), (0, .35)], "marble")
    n = max(1, round((x1 - x0) / step))
    for i in range(n if step < 6 else 0):
        bracket(b, x0 + (x1 - x0) * (i + .5) / n, z - .54, 1.12, d * .86, .44)
    if railing:
        y = -d * .84
        xs = [min(max(x0 + (x1 - x0) * i / n, x0 + .18), x1 - .18) for i in range(n + 1)]
        pts = [(x, y) for x in xs]
        if ends:
            pts = [(xs[0], -.18)] + pts + [(xs[-1], -.18)]
        gallery_rail(b, pts, z, step=uprights, r=.055)


# ------------------------------------------------------------------ skylight (A01 5): local XY = the ceiling's plane, z up

def skylight(b, x0, x1, y0, y1, nx, ny, bar=.3, sub=2, z=0.0, frame=.5):
    """Brass ribs (nx by ny main panes, each split `sub` by thin glazing bars), a ball at every crossing, panes of glass."""
    def beam(p, q, w, h, zz):
        b.box(((p[0] + q[0]) * .5, (p[1] + q[1]) * .5, zz), (abs(q[0] - p[0]) + (w if p[0] == q[0] else 0), abs(q[1] - p[1]) + (w if p[1] == q[1] else 0), h), "brass", min(w, h) * .22)
    X = [x0 + (x1 - x0) * i / nx for i in range(nx + 1)]
    Y = [y0 + (y1 - y0) * i / ny for i in range(ny + 1)]
    for i, x in enumerate(X):
        edge = i in (0, nx)
        w = frame if edge else bar
        beam((x, y0), (x, y1), w, bar * 1.3, z)
        beam((x, y0), (x, y1), w * .55, bar * .5, z - bar * .8)
    for i, y in enumerate(Y):
        edge = i in (0, ny)
        w = frame if edge else bar
        beam((x0, y), (x1, y), w, bar * 1.26, z)
        beam((x0, y), (x1, y), w * .55, bar * .46, z - bar * .8)
    for x in X:
        for y in Y:
            b.ball((x, y, z - bar * .95), bar * .72, "brass", 14)
            with b.at(move(x, y, z - bar * .6)):
                b.lathe([(bar * .95, 0), (bar * .95, bar * .2), (bar * .6, bar * .3)], "brass", 14, (True, False))
    for i in range(nx):
        for j in range(ny):
            for q in range(1, sub):
                xx = X[i] + (X[i + 1] - X[i]) * q / sub
                yy = Y[j] + (Y[j + 1] - Y[j]) * q / sub
                beam((xx, Y[j]), (xx, Y[j + 1]), bar * .36, bar * .5, z)
                beam((X[i], yy), (X[i + 1], yy), bar * .36, bar * .48, z)
    b.quad([(x0, y0, z + .02), (x0, y1, z + .02), (x1, y1, z + .02), (x1, y0, z + .02)], "glass")


# ------------------------------------------------------------------ the way in (A01 6)

def entry_arch(b, half, h, rise=1.35, pier=1.5, d=.8):
    """The flat-arched way in (A01 6): marble piers, a gold band with raised edges down to the floor, cut stones round it,
    one stone hood that runs level over the piers and turns up into the arch, the gold keystone. The opening is 2 * half
    wide, h high at its middle; the wall's face at y 0, d = how far the hood stands out."""
    spring = h - rise
    R = (half * half + rise * rise) / (2 * rise)
    cz = h - R
    t = math.degrees(math.asin(half / R))
    n = 28 if k.DETAIL >= .95 else 18

    def on(r, a):
        return (r * math.sin(math.radians(a)), cz + r * math.cos(math.radians(a)))
    inner = [on(R, -t + 2 * t * i / n) for i in range(n + 1)]
    bw = min(.50, half * .13)                               # the gold band
    fw = bw + .66                                           # the cut stones' ring, the gold band's .34 included
    top = cz + math.sqrt((R + fw) ** 2 - half * half)       # the hood turns level right over the jambs
    tv = math.degrees(math.asin(half / (R + fw)))
    # the wall behind: its reveal and its outer face over the arch
    path = [on(R - .02, t - 2 * t * i / n) for i in range(n + 1)]
    with b.at(rot(90, "X")):
        b.mould([(.20, -.5), (.20, -.04), (0, -.04), (0, -.5)], path, "marble", False)
    for (x_0, z_0), (x_1, z_1) in zip(inner, inner[1:]):
        b.quad([(x_1, .5, z_1 - .03), (x_0, .5, z_0 - .03), (x_0, .5, h), (x_1, .5, h)], "stone")
    # the gold band: jamb, arch, jamb in one sweep; a raised roll along both edges, a sunk flat between
    e = d * .40
    sec = [(0, -.06), (0, e + .03), (.015, e + .055), (.045, e + .06), (.075, e + .04), (.095, e), (bw - .115, e), (bw - .095, e + .05), (bw - .055, e + .08), (bw - .018, e + .06), (bw, e + .02), (bw, -.06)][::-1]            # (mould wants the outer side first)
    with b.at(rot(90, "X")):
        b.mould(sec, path, "gold", False)
        for sg in (-1, 1):
            line = [(sg * half, .5), (sg * half, spring + .02)]
            b.mould(sec, line if sg > 0 else line[::-1], "gold", False)
    # the cut stones: seven round the arch, one square one a side under the level hood
    R0, R1 = R + bw - .02, R + fw
    zb = spring - .02
    m = 7
    with b.at(rot(90, "X")):
        for i in range(m):
            a0, a1 = -tv + 2 * tv * i / m, -tv + 2 * tv * (i + 1) / m
            g = math.degrees(.015 / R1)
            ar = lambda r, p, q: [on(r, p + (q - p) * j / 5) for j in range(6)]
            b.plate(ar(R0, a0 + g, a1 - g) + ar(R1 + .02, a1 - g, a0 + g), -.05, d * .34, "stone", .016, bottom=False)
        for sg in (-1, 1):
            x1 = half + pier
            foot = [on(R0, tv + (t - tv) * j / 5) for j in range(6)]
            pts = [on(R1 + .02, tv)] + foot + [(half + bw - .01, zb), (x1, zb), (x1, top + .02)]
            pts[0] = (pts[0][0] + .011, pts[0][1])
            pts[1] = (pts[1][0] + .011, pts[1][1])
            b.plate([(sg * x, z) for x, z in pts], -.05, d * .34, "stone", .016, bottom=False)
        # the hood: bed mould and coping, cut into stones
        line = [(half + pier + .02, top)] + [on(R1, tv - 2 * tv * j / 20) for j in range(21)] + [(-half - pier - .02, top)]
        bed = [(-.03, -.02), (-.03, d * .42), (.05, d * .42), (.07, d * .50), (.14, d * .50), (.17, d * .60), (.17, -.02)][::-1]
        b.mould(bed, line, "stone", False)
        cope = [(.165, -.02), (.165, d * .74), (.185, d * .77), (.40, d * .77), (.47, d * .68), (.47, -.02)][::-1]
        b.mould([(o - .012 if o > .3 else o + .012, u - .012 if u > 0 else u) for o, u in cope], line, "stone", False)
        b.mould(cope, [(half + pier + .02, top), (half + .02 + pier * .5, top)], "stone", False)
        b.mould(cope, [(-half - .02 - pier * .5, top), (-half - pier - .02, top)], "stone", False)
        b.mould(cope, [(half + pier * .5, top)] + [on(R1, tv - 2 * tv * j / 20) for j in range(3)], "stone", False)
        b.mould(cope, [on(R1, -tv + 2 * tv * j / 20) for j in (2, 1, 0)] + [(-half - pier * .5, top)], "stone", False)
        for i in range(4):
            aa = [tv - 2 * tv * (2 + 4 * i + 4 * j / 4) / 20 for j in range(5)]
            g = math.degrees(.010 / R1)
            aa[0] -= g
            aa[-1] += g
            b.mould(cope, [on(R1, a) for a in aa], "stone", False)
        for sg in (-1, 1):                                  # the coping's outer returns
            x = half + pier + .02
            for o0, o1, u0 in ((-.03, .17, .50), (.165, .47, .77)):
                b.plate([(sg * (x - .01), top + o0), (sg * (x + (.05 if u0 < .6 else .13)), top + o0), (sg * (x + (.05 if u0 < .6 else .13)), top + o1), (sg * (x - .01), top + o1)], -.02, d * u0, "stone", .02, bottom=False)
    for sg in (-1, 1):
        x0, x1 = sorted((sg * half, sg * (half + bw + .01)))
        b.span((x0 + (.02 if sg > 0 else 0), .05, 0), (x1 - (0 if sg > 0 else .02), .5, spring + .04), "marble", .01, ("+y",))
        b.span((x0 - .03, -e - .13, 0), (x1 + .03, .08, .50), "gold", .03, ("+y",))          # the band's shoe
        b.span((x0 - .01, -e - .10, .49), (x1 + .01, .08, .56), "gold", .02, ("+y",))
        with b.at(k.axis_z((sg * (half + bw * .5), -e + .01, spring + .02), (0, -1, 0))):        # the boss at the spring
            q = bw / .35
            b.lathe([(.225 * q, -.04), (.225 * q, .08), (.205 * q, .11), (.18 * q, .11), (.165 * q, .08), (.135 * q, .08)], "gold", 28)
            b.ball((0, 0, .085), .130 * q, "gold", 18)
        a, c = sorted((sg * (half + bw - .01), sg * (half + pier)))
        z = .8
        rows = max(1, round((zb - z) / 1.0))
        for i in range(rows):                                                               # marble courses on the pier
            z0, z1 = z + (zb - z) * i / rows, z + (zb - z) * (i + 1) / rows
            b.span((a, -d * .34, z0 + .006), (c, .02, z1 - .006), "marble", .018, ("+y",))
        b.span((a - .06, -d * .56, 0), (c + .06, .02, .8), "stone", .03, ("+y",))
    # the keystone: a flared wedge with a lipped head, a ball in a sunk ring
    z0, z1, y = h - .10, h + fw + .02, d * .34
    with b.at(rot(90, "X")):
        b.plate([(-.30, z0), (.30, z0), (.43, z1 - .20), (-.43, z1 - .20)], -.02, y + .18, "gold", .03)
        b.plate([(-.43, z1 - .22), (.43, z1 - .22), (.53, z1 - .06), (.53, z1 + .04), (-.53, z1 + .04), (-.53, z1 - .06)], -.02, y + .25, "gold", .03)
        b.plate([(-.27, z0 - .06), (.27, z0 - .06), (.30, z0 + .05), (-.30, z0 + .05)], -.02, y + .13, "gold", .02)
    with b.at(k.axis_z((0, -y - .175, (z0 + z1) * .5 - .08), (0, -1, 0))):
        b.lathe([(.27, -.02), (.27, .035), (.235, .05), (.205, .03), (.17, .02)], "gold", 24)
        b.ball((0, 0, .05), .17, "gold", 18)


def exit_door(b, half, h, d=.35):
    """The way out (JWX_04): marble jambs, a gold lintel in three steps with a keystone and end blocks."""
    for sg in (-1, 1):
        a, c = sorted((sg * half, sg * (half + .7)))
        b.span((a, -d * .5, 0), (c, .5, h - .02), "marble", .03, ("+y",))
        b.span((a - .05, -d * .75, 0), (c + .05, .02, .55), "marble", .03, ("+y",))
        x = sg * (half + .06)
        b.span((x - .05, -d * .62, .55), (x + .05, .5, h - .01), "gold", .02, ("+y",))
    w = half + .95
    b.span((-w + .2, -d * .7, h - .4), (w - .2, .5, h), "gold", .03, ("+y",))
    band(b, -w, w, h, [(0, 0), (d * .75, 0), (d * .9, .05), (d * .9, .28), (d * 1.1, .36), (d * 1.25, .42), (d * 1.25, .56), (d * 1.15, .6), (0, .6)], "gold")
    keystone(b, 0, h - .42, .42, 1.2, y=-d * .8, d=.2)
    for sg in (-1, 1):
        rosette(b, sg * (w - .5), -d * .7, h - .2, .15)


# ------------------------------------------------------------------ the sheet's six cells

def coped(b, X):
    """A sample wall's skirting and coping carried round its corners."""
    r = [(-X, 0), (X, 0), (X, .5), (-X, .5)]
    b.mould([(0, 0), (.08, 0), (.08, .77), (.05, .80), (0, .80)], r, "marble")
    b.mould([(0, .80), (.045, .80), (.065, .82), (.072, .85), (.065, .88), (.045, .90), (0, .90)], r, "gold")
    with b.at(move(0, 0, 7.44)):
        b.mould(COPING, r, "stone")
    b.quad([(-X - .22, -.22, 8.0), (X + .22, -.22, 8.0), (X + .22, .72, 8.0), (-X - .22, .72, 8.0)], "stone")
    for x in (-X, X):
        b.quad([(x, 0, .8), (x, .5, .8), (x, .5, 7.5), (x, 0, 7.5)][:: 1 if x > 0 else -1], "stone")


def cell_1(b):
    stone_wall(b, -2.5, 2.5, .8, 7.45)
    coped(b, 2.5)
    rail(b, -2.35, 2.35, .12, 8.0, 2.35, .17)


def cell_2(b):
    stone_wall(b, -2.4, 2.4, .8, 7.45, hole=(0, 1.32, 1.55, 5.1))
    blind_arch(b, 0, 1.32, 1.55, 5.1, .42, .5)
    coped(b, 2.4)
    rail(b, -2.25, 2.25, .12, 8.0, 2.25, .17)


def cell_3(b):
    b.span((-.80, -.02, .4), (.80, .3, 7.7), "stone", .02)
    half_column(b, 0, 0, 7.6, .48)


def cell_4(b):
    b.span((-3.0, 0, -1.3), (3.0, .5, -.3), "stone", .03)
    b.span((-3.05, -.02, -.35), (3.05, .5, 0), "marble", .03)
    cornice(b, -3.05, 3.05, 0, 1.25, 6.1, ends=True, uprights=1.5)
    for x in (-2.1, 2.1):
        bracket(b, x, -.54, 1.55, 1.16, 1.0)


def cell_5(b):
    skylight(b, -2.4, 2.4, -2.4, 2.4, 3, 3, .17, 1, 0, .30)
    for x in (-2.4, -.8, .8, 2.4):
        for y in (-2.4, -.8, .8, 2.4):
            with b.at(move(x, y, .10)):
                b.lathe([(.185, 0), (.185, .05), (.150, .065), (.150, .10)], "brass", 20)
                b.ball((0, 0, .13), .155, "brass", 20)


def cell_6(b):
    entry_arch(b, 3.5, 5.3, 2.2, 1.35, 1.0)
    for sg in (-1, 1):
        a, c = sorted((sg * 3.84, sg * 4.85))
        b.span((a, 0, 0), (c, .5, 4.85), "marble", .02)


CELLS = [("벽 모듈", (5, 260, 240, 675), cell_1, (-30, 9)), ("막힌 아치 벽", (245, 260, 455, 675), cell_2, (-30, 9)),
         ("붙임기둥", (465, 265, 570, 665), cell_3, (-24, 6)), ("처마", (560, 385, 862, 575), cell_4, (-24, 24)),
         ("천창", (845, 405, 1130, 595), cell_5, (-47, 34)), ("입구 아치", (1110, 305, 1530, 670), cell_6, (-22, 8))]


def detail_1(b):
    bracket(b, 0, 0, 1.20, 1.10, .84)


def detail_2(b):
    with b.at(move(0, 0, 0)):
        scroll_capital(b, .45, 1.2)
    b.lathe([(.44, -.5), (.44, .01)], "marble", 28)


def detail_3(b):
    entry_arch(b, 3.5, 5.3, 2.2, 1.35, 1.0)


DETAILS = [("까치발", (600, 508, 654, 563), detail_1, (-24, 14)), ("반기둥 머리", (474, 283, 566, 366), detail_2, (-14, 4)), ("입구 아치", (1110, 305, 1530, 670), detail_3, (-22, 8))]
