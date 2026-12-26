"""Sheet A05: the light's devices - the jewel plate, hoops, hanging mirrors, prisms, polishing arms (R1123, 12-22).
Nothing here glows: the beam, its spots and rings of light are Unity's."""
import math, random
import jw_kit as k
from jw_kit import B, move, rot, arc, Vector
import jw_a01 as w
import jw_a02 as l
import jw_a03 as y3


# ------------------------------------------------------------------ the plate and its jewel (A05 1)

def light_plate(b, R=2.0, h=.06, plain=False):
    """The stepping plate, its top h over the floor: a marble disc in a brass rim, a brass star let into it."""
    b.lathe([(R + .04, 0), (R + .04, h * .22), (R - .01, h * .30), (R - .01, h * .72), (R + .03, h * .80), (R + .03, h * .94), (R + .01, h), (R - .09, h), (R - .11, h - .012)], "brass", 72)
    b.lathe([(R - .105, h - .012), (0, h - .012)], "marble", 72)
    if plain:
        return
    b.lathe([(R - .30, h - .012), (R - .305, h - .004), (R - .345, h - .004), (R - .35, h - .012)], "brass", 72)
    for i in range(8):
        a = math.radians(45 * i)
        L = R * (.62 if i % 2 == 0 else .42)
        with b.at(rot(45 * i)):
            b.plate([(.26, -.07), (L, 0), (.26, .07)], h - .014, h - .003, "brass", .003, bottom=False)
    b.lathe([(.30, h - .012), (.295, h - .003), (.235, h - .003), (.23, h - .012)], "brass", 40)


def jewel_stand(b, h=.75, d=.7):
    """The brass goblet the jewel sits on."""
    r = d * .5
    b.lathe([(r, 0), (r * 1.03, .02), (r * 1.03, .07), (r * .9, .10), (r * .86, .14), (r * .55, .20), (r * .34, .28), (r * .30, h * .50), (r * .42, h * .55), (r * .42, h * .60),
             (r * .30, h * .65), (r * .44, h * .80), (r * .80, h * .90), (r * .86, h * .94), (r * .86, h * 1.0), (r * .74, h * 1.0), (r * .6, h * .95), (0, h * .92)], "brass", 32, (True, False))


def jewel(b, d=.7, slot="amethyst", h=1.0, seg=8):
    """The big cut jewel (A05 1): its girdle d wide, its middle at the origin: a broad table, two rows of crown facets, a
    knife girdle, two rows of long pavilion facets."""
    r = d * .5
    pts = []
    for i in range(seg):
        a = 2 * math.pi * i / seg
        c = a + math.pi / seg
        for q, t, z in ((.52, c, .74), (.80, a, .50), (.94, c, .24), (1.0, a, .03), (1.0, c, -.03), (.70, a, -.44), (.42, c, -.76), (.30, a, -.80)):
            pts.append((r * q * math.cos(t), r * q * math.sin(t), r * z * h))
    b.hull(pts, slot)


def light_well(b):
    """Where the light comes in through the ceiling (12-25; the user, over a picture of a light starting bare out of a coffer's
    edge: "빛이 천장에 있을 때 디테일"): a marble drum with gold lips let into the ceiling, a sunburst round its mouth, and in the
    mouth a great cut stone held in eight claws like one in a ring, its point down: the light leaves by the point.
    The ceiling at z 0, everything under it; the point at z -1.62, the light's line down the middle."""
    with b.at(rot(180, "X")):                                  # from here z is down
        b.lathe([(1.50, 0), (1.50, .44)], "marble", 48)
        b.lathe([(1.50, .43), (1.56, .45), (1.58, .50), (1.56, .56), (1.50, .59), (1.42, .60), (1.40, .575)], "gold", 48)
        b.lathe([(1.41, .575), (1.13, .575)], "marble", 48)
        b.lathe([(1.14, .57), (1.13, .63), (1.08, .66), (1.02, .64), (.99, .56), (.98, .48)], "gold", 48)
        b.lathe([(.985, .485), (.0, .485)], "lamp", 32)           # the sky behind the stone (under the ribs, .45)
        for i in range(24):                                      # the sunburst, let into the marble
            with b.at(rot(15 * i)):
                q = 1.385 if i % 2 == 0 else 1.31
                b.plate([(1.155, -.050), (q, 0), (1.155, .050)], .570, .590, "gold", .004, bottom=False)
        for i in range(32):
            a = 2 * math.pi * i / 32
            b.ball((1.545 * math.cos(a), 1.545 * math.sin(a), .505), .038, "gold", 8)
        for i in range(8):                                       # the claws
            with b.at(rot(45 * i + 22.5)):
                b.tube([(1.03, 0, .58), (1.00, 0, .80), (.90, 0, .97), (.80, 0, 1.05)], [.055, .050, .042, .038], "gold", 8, squash=None)
                b.ball((.785, 0, 1.06), .060, "gold", 10)
    r = .82                                                    # the stone: its girdle at z -.95, its point at -1.62
    pts, n = [], 8                                             # (JewelGem.shader follows at most 128 facets)
    for i in range(n):
        a = 2 * math.pi * i / n
        c = a + math.pi / n
        for q, t, z in ((.54, c, .36), (.80, a, .24), (.95, c, .10), (1.0, a, .02), (1.0, c, -.02), (.80, a, -.20), (.56, c, -.42), (.30, a, -.62)):
            pts.append((r * q * math.cos(t), r * q * math.sin(t), -.95 + r * z))
    pts.append((0, 0, -1.62))
    b.hull(pts, "sunstone")


# ------------------------------------------------------------------ hoops (A05 2)

def hoop(b, R=1.25, tube=.085, feet=True, wd=.20, spread=.55):
    """A gold hoop standing on two feet; the light runs along local y, the hoop's lowest inside point on the floor's side.
    Its middle at the origin, the floor R + tube under it."""
    fl = -(R + tube * .6)
    pts = arc(0, 0, R, 0, 360, 64)
    w.strap(b, pts, -wd * .5, wd * .5, tube, "brass", .28)
    for sy in (-1, 1):
        b.ring((0, sy * wd * .5, 0), (0, 1, 0), R + tube * .1, .028, "brass", 64, 6)
    if feet:
        for sg in (-1, 1):
            a = math.radians(-90 + sg * 56)
            x, z = R * math.cos(a), R * math.sin(a)
            x *= 1.10
            b.cyl((x, -wd * .85, z), (x, wd * .85, z), .165, "brass", 24, .02)
            for q in (-1, 1):
                b.cyl((x, q * wd * .80, z), (x, q * wd * 1.0, z), .10, "brass", 20, .012)
            for q in (-1, 1):
                b.ball((x, q * wd * 1.0, z), .06, "brass", 10)
            w.strap(b, arc(0, 0, R + .02, -90 + sg * 42, -90 + sg * 80, 10), -wd * .66, wd * .66, .13, "brass", .25)
            H = z - fl
            with b.at(move(x, 0, fl)):
                b.span((-.27, -.26, 0), (.27, .26, .10), "brass", .02)
                b.span((-.22, -.21, .095), (.22, .21, .15), "brass", .02)
                P = [(.185, .14), (.165, .18), (.125, H * .42), (.105, H * .66), (.115, H * .80), (.135, H * .90), (.135, H)]
                rows = [[b._v((sx * r, sy * r * .9, z_)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for r, z_ in P]
                for A, C in zip(rows, rows[1:]):
                    for i in range(4):
                        b.face([A[i], A[(i + 1) % 4], C[(i + 1) % 4], C[i]], "brass")


# ------------------------------------------------------------------ hanging mirrors (A05 3)

def notched(hw, hh, c, n=5):
    """A rectangle with concave quarter-round corners, CCW (x, z)."""
    out = []
    for sx, sz, a0 in ((1, -1, 180), (1, 1, 270), (-1, 1, 360), (-1, -1, 90)):
        pts = arc(sx * hw, sz * hh, c, a0, a0 - 90, n)
        out += pts
    return out


def mirror(b, W=2.2, H=1.6, frame=.16, depth=.20):
    """The mirror's pane and frame: middle at the origin, the glass looking along -y, x its width."""
    hw, hh = W * .5 + frame * .55, H * .5 + frame * .55
    out = notched(hw, hh, .24)
    n = len(out)
    sec = [(-.075, -.16), (-.085, -.40), (-.05, -.56), (.02, -.62), (.075, -.50), (.10, -.20), (.10, .30), (.05, .44), (-.02, .44)]
    P = [Vector(p) for p in out]
    rows = []
    for i in range(n):
        d0, d1 = (P[i] - P[i - 1]).normalized(), (P[(i + 1) % n] - P[i]).normalized()
        n0, n1 = Vector((d0.y, -d0.x)), Vector((d1.y, -d1.x))
        m = n0 + n1
        m = m.normalized() / max(.55, m.normalized().dot(n0)) if m.length > 1e-6 else n0
        rows.append([b._v((P[i].x + m.x * o * frame / .16, y * depth, P[i].y + m.y * o * frame / .16)) for o, y in sec])
    for i in range(n):
        j = (i + 1) % n
        for q in range(len(sec) - 1):
            b.face([rows[i][q], rows[j][q], rows[j][q + 1], rows[i][q + 1]], "brass")
    b.face([r[0] for r in rows], "mirror", None, True)        # the pane and the back close the frame
    b.face([r[-1] for r in rows][::-1], "steel", None, True)
    for sx in (-1, 1):                                    # hanging eyes and side bosses
        x = sx * (W * .5 - .18)
        b.box((x, 0, hh + .04), (.18, .16, .12), "brass", .02)
        b.ring((x, 0, hh + .19), (0, 1, 0), .125, .045, "brass", 20, 8)
    with b.at(move(0, 0, -hh - .06)):                      # the ball weight under it
        b.lathe([(0, -.50), (.075, -.48), (.135, -.42), (.155, -.345), (.135, -.27), (.075, -.21), (.04, -.195), (.055, -.17), (.035, -.145), (.055, -.12), (.035, -.095), (.055, -.07), (.04, -.05), (.10, -.03), (.10, .0)], "brass", 20)
    # back braces
    for sg in (-1, 1):
        b.box((0, depth * .52, sg * H * .26), (W, .05, .10), "brass", .015)
    b.box((0, depth * .52, 0), (.12, .05, H), "brass", .015)


def pulley(b, W=1.84, r=.24):
    """The double pulley block the mirror's chains run over (A05 3): along x, its axle at the origin; each sheave a pair of
    grooved wheels between round-headed cheeks under the head bar."""
    b.box((0, 0, r * 1.75), (W + r * 2.0, r * 1.0, r * .42), "brass", .025)
    for sx in (-1, 1):
        x = sx * W * .5
        for q in (-1, 1):
            xx = x + q * r * .78
            b.box((xx, 0, r * .85), (.045, r * .85, r * 1.8), "brass", .012)
            b.cyl((xx - .024, 0, 0), (xx + .024, 0, 0), r * .52, "brass", 22, .008)
            b.cyl((xx + q * .02, 0, 0), (xx + q * .06, 0, 0), r * .30, "brass", 18, .01)
            with b.at(move(x + q * r * .30, 0, 0) @ rot(90, "Y")):
                e = r * .26
                b.lathe([(r * .3, -e), (r * 1.02, -e), (r * 1.05, -e * .8), (r * 1.02, -e * .6), (r * .84, -e * .2), (r * .84, e * .2), (r * 1.02, e * .6), (r * 1.05, e * .8), (r * 1.02, e), (r * .3, e)], "brass", 30)
        b.ball((x + sx * r * 1.08, 0, 0), r * .22, "brass", 10)
    b.cyl((-W * .5 - r * .9, 0, 0), (W * .5 + r * .9, 0, 0), r * .2, "brass", 14, .01)


def counterweight(b, W=.9, H=1.2, D=.9):
    """The mirror's counterweight: stacked brass-banded steel slabs with an eye."""
    n = 4
    for i in range(n):
        z = -H * .5 + H * (i + .5) / n
        b.box((0, 0, z), (W, D, H / n - .02), "steel", .035)
        b.box((0, 0, z), (W + .03, D + .03, H / n * .34), "brass", .02)
    b.cyl((0, 0, -H * .5 - .05), (0, 0, H * .5 + .08), .09, "brass", 14, .02)
    b.ring((0, 0, H * .5 + .17), (0, 1, 0), .11, .042, "brass", 18, 8)


# ------------------------------------------------------------------ prisms (A05 4, JWX_04)

def paw(b, r, z, s=1.0):
    """A lion's paw (A05 4) in the frame's xz plane: a furred thigh against radius r at height z, the ankle, four clawed
    toes on z 0 pointing along x."""
    with b.at(move(r, 0, z)):
        n, m = 16, 8
        rows = []
        for j in range(m + 1):
            t = math.pi * j / m
            rows.append([b._v((math.cos(t) * .10 * s - math.sin(t) * .02, math.sin(t) * math.cos(2 * math.pi * i / n) * .115 * s * (1 - .07 * (i % 2)), math.sin(t) * math.sin(2 * math.pi * i / n) * .125 * s * (1 - .07 * (i % 2)))) for i in range(n)] if 0 < j < m else b._v((math.cos(t) * .10 * s, 0, 0)))
        for j in range(m):
            for i in range(n):
                q = (i + 1) % n
                if j == 0:
                    b.face([rows[0], rows[1][q], rows[1][i]], "brass")
                elif j == m - 1:
                    b.face([rows[j][i], rows[j][q], rows[m]], "brass")
                else:
                    b.face([rows[j][i], rows[j][q], rows[j + 1][q], rows[j + 1][i]], "brass")
    b.tube([(r - .01, 0, z - .02), (r + .055 * s, 0, z * .62), (r + .06 * s, 0, z * .36), (r + .085 * s, 0, z * .20)], [.095 * s, .072 * s, .058 * s, .066 * s], "brass", 12)
    for q in (-1.5, -.5, .5, 1.5):                          # toes: a knuckle, the pad, the claw
        o = q * .038 * s
        x0 = r + .085 * s + (.012 if abs(q) < 1 else 0)
        b.tube([(x0 - .03, o * .8, z * .24), (x0 + .035 * s, o * 1.15, z * .22), (x0 + .085 * s, o * 1.35, z * .13), (x0 + .105 * s, o * 1.4, .028)], [.026 * s, .030 * s, .029 * s, .026 * s], "brass", 8)
        b.tube([(x0 + .105 * s, o * 1.4, .042), (x0 + .140 * s, o * 1.45, .034), (x0 + .160 * s, o * 1.48, .004)], [.015 * s, .012 * s, .003], "brass", 6)


def prism_stand(b, d=1.2, h=.7):
    """The brass drum the prism turns on (A05 4): a broad lipped plate over a plain drum on six lion's paws."""
    r = d * .5
    b.lathe([(r * .60, h * .42), (r * .82, h * .42), (r * .88, h * .45), (r * .88, h * .50), (r * .84, h * .53), (r * .84, h * .74), (r * .88, h * .77), (r * .96, h * .80), (r * 1.0, h * .84), (r * 1.0, h * .94),
             (r * .97, h * .985), (r * .92, h), (r * .74, h), (0, h - .004)], "brass", 48, (True, False))
    b.lathe([(r * .845, h * .56), (r * .865, h * .575), (r * .845, h * .59)], "brass", 48)
    for i in range(6):
        with b.at(rot(60 * i)):
            paw(b, r * .84, h * .50)


def prism_stone(b, W=.86, H=1.3, slot="prism"):
    """The crystal on it (A05 4): a six-sided obelisk, a short cut foot, straight tapering faces, a sharp pyramid head,
    standing on z 0; one face the way it throws (+x)."""
    r = W * .5
    rows = [(r * .97, 0), (r * 1.0, H * .10), (r * .62, H * .80), (0, H)]
    ph = [math.radians(60 * i + 30) for i in range(6)]
    v = [[b._v((q * math.cos(a), q * math.sin(a), z)) for a in ph] if q else b._v((0, 0, z)) for q, z in rows]
    for A, C in zip(v[:2], v[1:3]):
        for i in range(6):
            u = .13 * i
            b.face([A[i], A[(i + 1) % 6], C[(i + 1) % 6], C[i]], slot, [(u, .1), (u + .05, .1), (u + .05, .22), (u, .22)], True)
    for i in range(6):
        u = .13 * i + .06
        b.face([v[2][i], v[2][(i + 1) % 6], v[3]], slot, [(u, .4), (u + .05, .4), (u + .02, .5)], True)
    b.face(v[0][::-1], slot, None, True)


# ------------------------------------------------------------------ the jointed mirror (A05 5), the four-rod frame (A05 6)

def joint(b, p, r, wd, slot="brass"):
    """A knuckle, its pin along y: a drum, a stepped cap a side."""
    x, z = p
    b.cyl((x, -wd, z), (x, wd, z), r, slot, 24, .012)
    for sy in (-1, 1):
        b.cyl((x, sy * wd, z), (x, sy * (wd + .02), z), r * .66, slot, 20, .006)
        b.cyl((x, sy * (wd + .015), z), (x, sy * (wd + .04), z), r * .36, slot, 14, .006)


def bars(b, p, q, wd, t, o, slot="brass"):
    """Two flat links side by side from p to q (x, z)."""
    P, Q = Vector((p[0], 0, p[1])), Vector((q[0], 0, q[1]))
    for sy in (-1, 1):
        with b.at(k.along(P + Vector((0, sy * o, 0)), Q - P, (0, 1, 0))):
            b.box(((Q - P).length * .5, 0, 0), ((Q - P).length, wd, t), slot, .008)


def stand_mirror(b, s=1.0):
    """The workshop's jointed mirror (A05 5): a disc foot on four bent feet, two pairs of links zigzagging up, a yoke, the
    round glass tilted in it. About 1.9 s high, its links in the xz plane, the glass looking to -y and up."""
    with b.at(k.Matrix.Scale(s, 4)):
        b.lathe([(0, .13), (.22, .13), (.235, .15), (.235, .215), (.25, .23), (.25, .255), (.235, .27), (.12, .285), (.10, .33), (.07, .345), (0, .345)], "brass", 36)
        for i in range(4):
            with b.at(rot(90 * i + 45)):
                w.strap(b, [(.17, .20), (.27, .205), (.315, .16), (.335, .08), (.37, .035), (.44, .03)], -.05, .05, [.07, .07, .065, .055, .055, .055], "brass", .25)
        A, K, T = (0, .40), (-.17, .82), (.30, 1.18)
        joint(b, A, .075, .06)
        bars(b, A, K, .05, .035, .035)
        joint(b, K, .10, .075)
        bars(b, K, T, .06, .04, .040)
        joint(b, T, .085, .07)
        C, R = Vector((.12, -.02, 1.56)), .33
        side = Vector((.80, .60, 0)).normalized()               # the pivots' line
        n = Vector((-.42, -.80, .16))
        n = (n - side * n.dot(side)).normalized()
        up = n.cross(side).normalized()
        if up.z < 0:
            up = -up
        for sg in (-1, 1):                                      # the yoke
            e = C + side * sg * (R + .055)
            pts = [Vector((T[0], 0, T[1])), C + side * sg * R * .45 - Vector((0, 0, 1)) * R * 1.05 + n * -.06, C + side * sg * (R + .02) - Vector((0, 0, 1)) * R * .62 - n * .03, e]
            b.tube([tuple(p) for p in _curve(pts, 5)], .024, "brass", 8)
            with b.at(k.axis_z(e - side * sg * .05, side * sg)):
                b.lathe([(.055, 0), (.055, .07), (.065, .08), (.065, .11), (.04, .12), (.04, .14), (0, .145)], "brass", 18)
        with b.at(k.axis_z(C, n)):
            b.lathe([(R - .03, .008), (R - .02, .03), (R, .036), (R + .022, .028), (R + .03, 0), (R + .022, -.028), (R, -.036), (R - .03, -.034)][::-1], "brass", 48)
            b.lathe([(R - .025, .010), (0, .010)], "mirror", 48)
            b.lathe([(0, -.030), (R - .025, -.030)], "steel", 48)


def _curve(P, m):
    P = [Vector(p) for p in P]
    out = []
    for i in range(len(P) - 1):
        a, p, q, c = P[max(0, i - 1)], P[i], P[i + 1], P[min(len(P) - 1, i + 2)]
        out += [.5 * ((2 * p) + (q - a) * (j / m) + (2 * a - 5 * p + 4 * q - c) * (j / m) ** 2 + (3 * p - a - 3 * q + c) * (j / m) ** 3) for j in range(m)]
    return out + [P[-1]]


def rod_frame(b, W=1.3, D=1.3, h=.42, rod=.85):
    """The open frame (A05 6): a moulded square of brass on four flared feet, a slim rod with a ball at each corner."""
    X, Y = W * .5, D * .5
    P = [(-X, -Y), (X, -Y), (X, Y), (-X, Y)]
    b.mould([(-.13, h - .14), (-.02, h - .14), (0, h - .125), (0, h - .10), (-.015, h - .09), (-.015, h - .045), (.012, h - .035), (.012, h - .008), (0, h), (-.13, h), (-.14, h - .01), (-.14, h - .13), (-.13, h - .14)], P, "brass")
    for x, y in P:
        x, y = x - math.copysign(.075, x), y - math.copysign(.075, y)
        with b.at(move(x, y, 0)):
            b.box((0, 0, .025), (.20, .20, .05), "brass", .012)
            b.box((0, 0, .06), (.165, .165, .03), "brass", .01)
            rows = [[b._v((sx * r, sy * r, z)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for r, z in ((.062, .07), (.060, .11), (.075, h - .20), (.085, h - .17))]
            for A, C in zip(rows, rows[1:]):
                for i in range(4):
                    b.face([A[i], A[(i + 1) % 4], C[(i + 1) % 4], C[i]], "brass")
            b.box((0, 0, h - .155), (.19, .19, .035), "brass", .01)
            b.lathe([(.034, h - .002), (.034, h + .015), (.024, h + .03), (.030, h + .05), (.016, h + .07), (.016, h + rod - .05), (.024, h + rod - .04), (.016, h + rod - .03)], "brass", 12)
            b.ball((0, 0, h + rod), .042, "brass", 14)


# ------------------------------------------------------------------ polishing arms (A05 7)

def arm_head(b, wx=.9):
    """What the arm hangs from: the riveted steel beam piece and its brass fork, the pivot at the origin; the arm swings
    in the local xz plane."""
    b.box((0, 0, .46), (.34, 1.5, .34), "steel", .03)
    for sy in (-1, 1):
        b.box((0, sy * .62, .46), (.44, .30, .44), "steel", .03)
        for sx in (-1, 1):
            for sz in (-1, 1):
                with b.at(k.axis_z((sx * .22, sy * .62, .46 + sz * .13), (sx, 0, 0))):
                    b.lathe([(.05, 0), (.05, .02), (.03, .04), (0, .045)], "brass", 10)
    for sy in (-1, 1):
        b.box((0, sy * .15, .12), (.16, .07, .42), "brass", .02)
    b.cyl((0, -.24, 0), (0, .24, 0), .14, "brass", 22, .02)
    for sy in (-1, 1):
        b.ball((0, sy * .25, 0), .06, "steel", 10)


def arm(b, L=3.4, pad=(1.0, 1.0, .9)):
    """The swinging part (A05 7): the pivot at the origin, two pairs of links with a knuckle a little out of line, the brass
    bell and the fat round wool pad whose underside is L under the pivot (+ half its height)."""
    knee = (.17, -L * .50)
    foot = (0, -L + pad[2] * .5 + .20)
    bars(b, (0, 0), knee, .13, .055, .085)
    bars(b, knee, foot, .12, .055, .085)
    for (x, z), r in (((0, 0), .19), (knee, .23), (foot, .16)):
        joint(b, (x, z), r, .15)
    hx, hy = pad[0] * .5 * 1.17, pad[1] * .5 * 1.17
    zb, zt = -L - pad[2] * .5, -L + pad[2] * .24             # the wool's foot and top
    with b.at(move(0, 0, zt)):
        b.lathe([(.47, -.10), (.49, -.05), (.48, -.01), (.44, .015), (.25, .05), (.17, .11), (.14, .20), (.14, .28), (.10, .31), (0, .31)], "brass", 36)
    # tufts in staggered rows, each a low bump: a sheepskin tyre
    from mathutils import noise
    n, m = 72, 16
    zc, hz = (zb + zt) * .5, (zt - zb) * .5
    rows = []
    for j in range(m + 1):
        t = math.pi * j / m
        row = []
        for i in range(n):
            a = 2 * math.pi * i / n
            q = abs(math.sin(t)) ** .55
            tuft = abs(math.sin(a * 12 + (j // 2 % 2) * math.pi * .5)) ** .8 * abs(math.sin(math.pi * (j % 2 * .5 + .5))) ** 1.0
            lump = 1 - .045 + .060 * tuft * math.sin(t) + .035 * noise.noise(Vector((math.cos(a) * 3, math.sin(a) * 3, j * .6)))
            row.append((math.cos(a) * q * hx * lump, math.sin(a) * q * hy * lump, zc + hz * (1 if math.cos(t) > 0 else -1) * abs(math.cos(t)) ** .85 * (1 + .02 * tuft)))
        rows.append(row)
    V = [[b._v(p) for p in r] if 0 < j < m else b._v((0, 0, rows[j][0][2])) for j, r in enumerate(rows)]
    for j in range(m):
        for i in range(n):
            q = (i + 1) % n
            if j == 0:
                b.face([V[0], V[1][i], V[1][q]], "wool")
            elif j == m - 1:
                b.face([V[j][q], V[j][i], V[m]], "wool")
            else:
                b.face([V[j][q], V[j][i], V[j + 1][i], V[j + 1][q]], "wool")


# ------------------------------------------------------------------ cells

def cell_1(b):
    light_plate(b, 2.0, .16, True)
    with b.at(move(0, 0, .15)):
        b.lathe([(.60, 0), (.62, .03), (.62, .08), (.57, .11), (.54, .16), (.55, .19), (.60, .21), (.60, .27), (.52, .30), (.45, .28)], "brass", 44)
    with b.at(move(0, 0, 1.17)):
        jewel(b, 2.2)


def cell_2(b):
    hoop(b)


def cell_3(b):
    mirror(b, 1.15, 4.0)
    for sx in (-1, 1):
        b.chain((sx * .395, 0, 2.40), (sx * .395, 0, 3.75), "brass", .17, .030, 5, 8)
    with b.at(move(0, 0, 3.98)):
        pulley(b, .80, .30)


def cell_4(b):
    prism_stand(b, 1.2, .5)
    with b.at(move(0, 0, .5)):
        prism_stone(b, 1.0, 2.2)


def cell_5(b):
    stand_mirror(b)


def cell_6(b):
    rod_frame(b)


def cell_7(b):
    arm_head(b)
    arm(b, 3.5, (1.04, 1.04, .9))


CELLS = [("보석과 발판", (10, 505, 325, 745), cell_1, (0, 14)), ("고리", (312, 455, 510, 732), cell_2, (-26, 8)), ("매단 거울", (525, 180, 660, 742), cell_3, (12, 3)),
         ("프리즘", (655, 405, 860, 748), cell_4, (0, 10)), ("관절 거울", (858, 340, 1012, 735), cell_5, (0, 10)), ("네 기둥 틀", (1022, 480, 1282, 735), cell_6, (24, 20)),
         ("광택 팔", (1285, 245, 1530, 715), cell_7, (22, 8))]
