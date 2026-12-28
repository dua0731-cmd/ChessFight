# R1192: the passage behind a mini-game, the next course's side of it (Docs/PawnRush/SECTION_PASSAGES.md).
#
# Both teams come out of their doors into the gallery behind the court's front (palace_front.gallery) and go on together
# through its arch, ten metres of hall, into the next course. One thing changes at a step:
#   the arms over against the doors   the next course's emblem and colour
#   the round carpet in the middle    the court's runner ends in it, the next course's begins
#   z 36 .. BOARD0                    the court's stone, floor and beams go on
#   BOARD0 .. BOARD1                  the two floors as a chessboard; the next course's wainscot and one of its things in a
#                                     niche, in the court's wall
#   BOARD1 .. 46                      the next course's piers, walls, ceiling and floor, as its first room has them
# The court's side is in the court's own model (Front.way_on), this side a model of its own (P21 .. P36), so that any court
# goes with any course. Frame and rules as in court_kit: the court's frame, |x| 6 the corridor's bodies, pictures only.
import json
import math

import numpy as np

import court_kit as K
import palace_front as P
import upper_gate as U
from court_kit import Frame, Hole, facing, norm
from palace_front import BOARD0, BOARD1, DISC, MIDDLE, NICHE, PLANE, SILL, ring

HIGH = 7.4                      # the gallery's ceiling
END = 46.                       # the next course's entry
HEAD = 42.                      # where the next course's own pier begins (its middle on BOARD1)
UP, DOWN = facing("up", 0.), facing("down", HIGH)
RUNNER, EDGE = .012, .016       # the carpets' heights: over the floors, under the round one (.021)
THREAD = "PRC_SignGold"         # a runner's gold edge: woven. A course's polished gold, laid flat, mirrors one dark spot of the room all along one side
INNER = 1.76                    # the round carpet's middle, the next course's

Style = U.Style


# ------------------------------------------------------------------------------------------------------------ small things
def ears(p):
    """The triangles of a simple polygon (its corners' numbers)."""
    p = np.asarray(p, float)
    idx = list(range(len(p)))
    cross = lambda a, b, c: (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
    if sum(cross((0, 0), p[i], p[(i + 1) % len(p)]) for i in idx) < 0:
        idx.reverse()
    out, tries = [], 0
    while len(idx) > 3 and tries < 4 * len(p) * len(p):
        for n in range(len(idx)):
            tries += 1
            a, b, c = idx[n - 1], idx[n], idx[(n + 1) % len(idx)]
            if cross(p[a], p[b], p[c]) <= 1e-12:
                continue
            if any(cross(p[a], p[b], p[k]) > -1e-12 and cross(p[b], p[c], p[k]) > -1e-12 and cross(p[c], p[a], p[k]) > -1e-12 for k in idx if k not in (a, b, c)):
                continue
            out.append((a, b, c))
            idx.pop(n)
            break
        else:
            break
    out.append(tuple(idx[:3]))
    return out


def plate(q, F, poly, front, back, mat, chamfer=.0, rear=False):
    """A flat piece cut to any outline, its front at `front`, its sides down to `back`; an edge worn over `chamfer`.
    rear: one sees it from behind too."""
    p = np.asarray(poly, float)
    if sum(p[i][0] * p[(i + 1) % len(p)][1] - p[(i + 1) % len(p)][0] * p[i][1] for i in range(len(p))) < 0:
        p = p[::-1]
    n = len(p)
    d = norm(np.roll(p, -1, 0) - p)
    away = np.stack([d[:, 1], -d[:, 0]], -1)                        # out of each side
    top = p
    if chamfer > 0 and not q.low:
        m = norm(away + np.roll(away, 1, 0))
        k = np.maximum(.45, np.einsum("ij,ij->i", m, away))
        top = p - m * (chamfer / k)[:, None]
    T = F.at(top[:, 0], top[:, 1], front)
    q.faces([[T[i] for i in t] for t in ears(top)], mat, out=F.w)
    M = F.at(p[:, 0], p[:, 1], front - chamfer) if top is not p else T
    B = F.at(p[:, 0], p[:, 1], back)
    out = away[:, :1] * F.u + away[:, 1:] * F.v
    j = (np.arange(n) + 1) % n
    q.faces(np.stack([B, B[j], M[j], M], 1), mat, out=out)
    if rear:
        q.faces([[B[i] for i in t] for t in ears(p)], mat, out=-F.w)
    if top is not p:
        q.faces(np.stack([M, M[j], T[j], T], 1), mat, out=norm(out + F.w))


def disc_plate(q, F, u, v, r0, r1, front, back, mat, n=28):
    """A flat ring (r0 0: a disc) on a wall, standing `front` out."""
    a = np.linspace(0, 2 * math.pi, (n if not q.low else n // 2) + 1)
    at = lambda r, w: F.at(u + np.cos(a) * r, v + np.sin(a) * r, np.full(len(a), w))
    q.grid(np.stack([at(r0, front), at(r1, front)]), mat, out=F.w)
    away = np.cos(a)[:, None] * F.u + np.sin(a)[:, None] * F.v
    q.grid(np.stack([at(r1, back), at(r1, front)]), mat, N=np.stack([away, away]))
    if r0 > 0:
        q.grid(np.stack([at(r0, back), at(r0, front)]), mat, N=-np.stack([away, away]))


def star(r, points=5, inner=.42, turn=0.):
    a = np.pi / 2 + turn + np.arange(points * 2) * np.pi / points
    k = np.where(np.arange(points * 2) % 2 == 0, r, r * inner)
    return np.stack([np.cos(a) * k, np.sin(a) * k], -1)


def frame_line(u0, u1, v0, v1, notch=.0, n=4):
    """The outline of a panel, its corners cut in round (as the banquet hall's)."""
    if notch <= 0:
        return np.array([(u0, v0), (u1, v0), (u1, v1), (u0, v1)])
    out = []
    for (cu, cv), a0 in (((u0, v0), 90), ((u1, v0), 180), ((u1, v1), 270), ((u0, v1), 0)):
        t = np.radians(np.linspace(a0, a0 - 90, n + 1))
        out += [(cu + math.cos(x) * notch, cv + math.sin(x) * notch) for x in t]
    return np.array(out)


def bead(q, F, line, w, r, mat, n=5):
    """A gilt bead along an outline on a wall."""
    line = np.asarray(line, float)
    q.tube(F.at(line[:, 0], line[:, 1], np.full(len(line), w)), r, mat, n=n if not q.low else 3, closed=True)


def panel(q, F, u0, u1, v0, v1, field, gold, w=.0, notch=.0, r=.035, inner=.0):
    """A field in a gilt frame on a wall."""
    line = frame_line(u0, u1, v0, v1, notch)
    if field:
        A = F.at(line[:, 0], line[:, 1], np.full(len(line), w))
        q.faces([[A[i] for i in t] for t in ears(line)], field, out=F.w)
    bead(q, F, line, w + .01, r, gold)
    if inner > 0 and not q.low:
        bead(q, F, frame_line(u0 + inner, u1 - inner, v0 + inner, v1 - inner, notch), w + .005, r * .5, gold, n=4)


def _turned(side, top=()):
    return list(side) + list(top) + [(-x, y) for x, y in reversed(side)]


# The chessmen as flat signs, one high, their feet at -.5.
FOOT = [(.30, -.5), (.30, -.41), (.21, -.35)]
MEN = {
    "pawn": _turned(FOOT + [(.12, -.1), (.1, .06), (.2, .1), (.2, .16), (.13, .19)] + [(math.cos(a) * .19, .34 + math.sin(a) * .19) for a in np.radians(np.arange(-45, 90, 27))], [(0., .53)]),
    "rook": _turned(FOOT + [(.16, .12), (.26, .2), (.26, .48), (.15, .48), (.15, .36), (.055, .36), (.055, .48)]),
    "bishop": _turned(FOOT + [(.11, -.05), (.1, .06), (.21, .1), (.21, .16), (.11, .2), (.18, .29), (.18, .37), (.11, .48)], [(0., .58)]),
    "queen": _turned(FOOT + [(.12, .0), (.11, .1), (.22, .14), (.22, .19), (.13, .22), (.3, .52), (.15, .4), (.11, .56)], [(0., .4)]),
    "king": _turned(FOOT + [(.12, .0), (.11, .1), (.22, .14), (.22, .19), (.14, .22), (.24, .42), (.05, .46), (.05, .5), (.12, .5), (.12, .58), (.05, .58), (.05, .66)]),
    "knight": [(-.3, -.5), (.3, -.5), (.3, -.41), (.22, -.35), (.21, -.15), (.26, .06), (.23, .26), (.12, .4), (.03, .46), (.0, .57), (-.07, .46), (-.15, .4), (-.21, .3), (-.38, .12), (-.4, .02), (-.31, -.04), (-.2, .01), (-.1, .06), (-.02, .03), (-.11, -.1), (-.2, -.22), (-.21, -.35), (-.3, -.41)],
}


def man(q, F, name, u, v, k, front, back, mat, chamfer=0., flip=False):
    """A chessman's outline on a wall, k high, its middle at u, v."""
    plate(q, F, np.array(MEN[name]) * (-k if flip else k, k) + (u, v), front, back, mat, chamfer)


def turned(F, u, v, a):
    """A frame on the same wall, its middle at u, v, turned by the angle a (to the left)."""
    c, s = math.cos(a), math.sin(a)
    return Frame(F.at(u, v), F.u * c + F.v * s, F.v * c - F.u * s, F.w)


def oval(a, b, n=20):
    t = np.arange(n) * 2 * math.pi / n
    return np.stack([np.cos(t) * a, np.sin(t) * b], -1)


def books(q, F, u0, u1, v, high, back, front, mats, gold, seed):
    """A shelf of leather backs, the shelf's board at v; sets of one height and colour among single ones."""
    rng = np.random.default_rng(seed)
    u = u0 + .02
    while u < u1 - .08:
        count = int(rng.integers(3, 8)) if rng.random() < .55 else 1
        wide, tall, mat, lines = rng.uniform(.055, .105), high * rng.uniform(.66, .93), mats[int(rng.integers(len(mats)))], rng.random() < .75
        if u + wide > u1 - .02:
            break
        count = min(count, int((u1 - .02 - u) / wide))
        if q.low:
            q.cbox(F, u, u + wide * count, v, v + tall, back, front - .02, mat, 0., skip="bd")
            u += wide * count + .01
            continue
        for i in range(count):
            a, b, w = u + .002, u + wide - .002, front - rng.uniform(.0, .035)
            c = min(.016, wide * .25)
            line = [(a, back), (a, w - c), (a + c, w), (b - c, w), (b, w - c), (b, back)]
            P0 = F.at(np.array([p[0] for p in line]), v, np.array([p[1] for p in line]))
            P1 = F.at(np.array([p[0] for p in line]), v + tall, np.array([p[1] for p in line]))
            n = np.array([(-1, 0), (-.7, .7), (0, 1), (.7, .7), (1, 0)], float)
            q.faces(np.stack([P0[:-1], P0[1:], P1[1:], P1[:-1]], 1), mat, out=n[:, :1] * F.u + n[:, 1:] * F.w)
            q.faces([[P1[0], P1[1], P1[4], P1[5]], [P1[1], P1[2], P1[3], P1[4]]], mat, out=F.v)
            if lines:
                for k in (.14, .8):
                    y0, y1 = v + tall * k, v + tall * k + .022
                    q.faces([[F.at(a + c * .6, y0, w + .002), F.at(b - c * .6, y0, w + .002), F.at(b - c * .6, y1, w + .002), F.at(a + c * .6, y1, w + .002)]], gold, out=F.w)
            u += wide
        u += rng.uniform(.0, .03) if rng.random() < .8 else rng.uniform(.08, .16)


def light_part(F):
    """The part a wall's lamps go in, by the wall."""
    return "Light_" + ("W" if F.w[0] > .5 else "E" if F.w[0] < -.5 else "N")


def picture_light(q, F, u, v, k, mat):
    """A brass light on an arm over a picture or a case."""
    with q.apart(light_part(F)):
        q.tube(F.at(np.array([u, u, u]), np.array([v + .12 * k, v + .3 * k, v + .14 * k]), np.array([0., .3, .62]) * k), .025, mat, n=5)
        q.cbox(F, u - .7 * k, u + .7 * k, v + .02 * k, v + .16 * k, .5 * k, .7 * k, mat, .03, skip="")


def lantern(q, F, u, v, iron, pane, k=1.):
    """A six-sided lantern on an arm; its flame stands at F.at(u, v - .08 k, .48 k) (the layout's lamp)."""
    with q.apart(light_part(F)):
        q.cbox(F, u - .1 * k, u + .1 * k, v - .3 * k, v + .34 * k, 0., .1 * k, iron, .02, skip="b")
        t = np.linspace(0, 1, 6)
        q.tube(F.at(np.full(6, u), v + (.25 + .16 * np.sin(t * math.pi)) * k, (.08 + .4 * t) * k), .025 * k, iron, n=5)
        p = F.at(u, v - .26 * k, .48 * k)
        turn = lambda line: [(r * k, y * k) for r, y in line]
        q.lathe(p[0], p[2], turn([(.0, .34), (.2, .34), (.19, .38), (.05, .5), (.0, .52)]), iron, y=p[1], n=6, crease=5)
        q.lathe(p[0], p[2], turn([(.13, .02), (.16, .34)]), pane, y=p[1], n=6, crease=5)
        q.lathe(p[0], p[2], turn([(.0, -.1), (.05, -.06), (.16, .0), (.16, .04), (.0, .04)]), iron, y=p[1], n=6, crease=5)
        for i in range(6):
            a = 2 * math.pi * i / 6
            q.tube([p + np.array([math.cos(a) * .135, .03, math.sin(a) * .135]) * k, p + np.array([math.cos(a) * .165, .34, math.sin(a) * .165]) * k], .011 * k, iron, n=4)


def lantern_lamp(F, u, v, k=1., reach=9., light=1.5, color=(1., .82, .56)):
    p = F.at(u, v - .08 * k, .48 * k)
    return {"at": [round(float(c), 3) for c in p], "range": reach, "light": light, "flame": round(.2 * k, 3), "color": list(color)}


def picture(q, F, line, mat, w, size, at):
    """A picture cut to any outline: `line` its corners in the picture (0..1), `size` its width and height, `at` its middle top."""
    line = np.asarray(line, float)
    A = F.at(at[0] + (line[:, 0] - .5) * size[0], at[1] + (line[:, 1] - 1.) * size[1], np.full(len(line), w))
    q.faces([[A[i] for i in t] for t in ears(line)], mat, out=F.w, uv=np.array([[line[i] for i in t] for t in ears(line)]))


def rod(q, F, u, v, w, half, mat, r=.03):
    """The rod a cloth hangs from, a ball at each end."""
    q.tube([F.at(u - half, v, w), F.at(u + half, v, w)], r, mat, n=6)
    for a in (-1, 1):
        q.ball(*F.at(u + a * half, v, w), r * 2., mat, n=8)
        q.tube([F.at(u + a * half * .8, v, 0.), F.at(u + a * half * .8, v, w)], r * .7, mat, n=4)


# ------------------------------------------------------------------------------------------------------------ the passage
class Passage:
    """The next course's side. A course hands over its stones and colours (style), and what its walls, ceiling, carpet and
    first door are like."""
    id = ""
    place = ""
    style = Style()
    end = END                   # where its walls and ceiling stop: the course's own doorway stands there
    half = 1.3                  # its runner's half width
    band = .16                  # and that of the runner's edge
    to = END                    # how far the runner goes
    badge = THREAD              # the emblems' gold, on the flags and in the round carpet

    def __init__(self, kit):
        self.q, self.s = kit, self.style
        self.up = U.Upper(kit, self.style)

    # ------------------------------------------------------------------------------------------------ the floor
    def runner(self):
        """The next course's carpet, from under the round one to the course and into it."""
        q, s = self.q, self.s
        field, edge = s.runner
        self.strip(-self.half, self.half, field, RUNNER)
        self.strip(-self.half, -self.half + self.band, edge, EDGE)
        self.strip(self.half - self.band, self.half, edge, EDGE)

    def strip(self, x0, x1, mat, y, to=None, start=None):
        """A length of carpet along the way; its start follows the round one's rim, under it."""
        q, R, to = self.q, DISC - .1, self.to if to is None else to
        x = np.unique(np.concatenate([np.linspace(x0, x1, max(2, int((x1 - x0) / .3) + 1)), [k for k in (-R, R) if x0 < k < x1]]))
        z0 = np.full(len(x), start) if start is not None else MIDDLE + np.sqrt(np.maximum(0., R * R - x * x)) - .06
        zs = [np.minimum(z0, to)] + [np.full(len(x), z) for z in np.arange(math.ceil(z0.max() / 3 + .1) * 3, to - .5, 3.)] + [np.full(len(x), to)]
        G = np.stack([np.stack([x, np.full(len(x), y), z], -1) for z in zs])
        q.grid(G, mat, out=(0, 1, 0))

    def fringe(self, z, mat, x0=None, x1=None, y=RUNNER, long=.16):
        """The tassels at a carpet's end."""
        q = self.q
        x0, x1 = -self.half if x0 is None else x0, self.half if x1 is None else x1
        n = int(round((x1 - x0) / (.07 if not q.low else .28)))
        x = x0 + (x1 - x0) * np.arange(n) / n
        w = (x1 - x0) / n * .62
        P_ = [[(a, y - .004, z - .01), (a + w, y - .004, z - .01), (a + w * .8, .004, z + long), (a + w * .2, .004, z + long)] for a in x]
        q.faces(P_, mat, out=(0, 1, 0))

    def medal(self):
        """The middle of the round carpet: the next course's colour and emblem."""
        q, s = self.q, self.s
        ring(q, 0., MIDDLE, 0., INNER, .029, s.runner[0])
        ring(q, 0., MIDDLE, INNER - .07, INNER, .033, s.runner[1], n=40)
        self.sign(facing("up", .033).moved(0., MIDDLE), 0., 0., 2.0, 0., self.badge if s.runner[1] == s.gold else s.runner[1], flat=True)

    # ------------------------------------------------------------------------------------------------ the arms over against the doors
    def sign(self, F, u, v, k, w, mat, flat=False):
        """The course's emblem, about k high, its middle at u, v (flat: an inlay in a carpet)."""
        P.crown_flat(self.q, F, u, v - .3 * k, k, w, mat)

    def arms(self):
        """The next course's colours in the gallery's arches."""
        q, s = self.q, self.s
        F = facing("s", 35.98)
        for x in P.ARMS:
            h = Hole(x, 1.05, 1.1, 3.9)
            poly = np.vstack([[(x - 1.05, 1.1)], h.curve(9), [(x + 1.05, 1.1)]])
            A, mid = F.at(poly[:, 0], poly[:, 1], .128), F.at(x, 2.6, .128)         # (before the roughest court's stones)
            q.faces(np.array([[mid, A[i], A[(i + 1) % len(A)]] for i in range(len(A))]), s.cloth, out=F.w)
            if not q.low:
                line = np.vstack([[(x - .93, 1.24)], (h.curve(9) - (x, 3.9)) * .885 + (x, 3.9), [(x + .93, 1.24)]])
                bead(q, F, line, .138, .022, self.badge, n=4)
            self.sign(F, x, 2.95, 1.45, .128, self.badge)

    # ------------------------------------------------------------------------------------------------ the middle bay
    def dado(self, F, z0, z1, mat=None, cap=None, w=.02):
        """The next course's wainscot, up to the line of the niches' sills."""
        self.up.dado(z0, z1, F=F.moved(w=w), mat=mat or self.s.plinth, cap=cap or self.s.band, high=SILL - .012)      # (under the sills' tops)

    def niche(self, F, ring_mat=None, back=None, deep=.5, inside=None, n=11, front=.16, sill=.2):
        """The opening in the court's wall: the course's arch round it, a back; what stands in it is `content`."""
        q, s, h = self.q, self.s, NICHE
        ring_mat = ring_mat or s.ring or s.trim
        q.arch(F, h, .29, ring_mat, n=n, front=front, reveal=deep, r=.035, course=.7, key=.05, key_mat=s.gold, soffit=inside or ring_mat)
        poly = np.vstack([[(h.u - h.half, h.v0)], h.curve(13), [(h.u + h.half, h.v0)]])
        A, mid = F.at(poly[:, 0], poly[:, 1], -deep), F.at(h.u, 2.6, -deep)
        q.faces(np.array([[mid, A[i], A[(i + 1) % len(A)]] for i in range(len(A))]), back or s.cloth, out=F.w)
        q.cbox(F, h.u - 1.1, h.u + 1.1, SILL - .16, SILL, -deep, sill, ring_mat, .03, skip="b")
        self.content(F, h.u, SILL, deep)

    def content(self, F, u, v, deep):
        """What stands in the niche."""

    def middle(self, F):
        self.dado(F, BOARD0 + .3, HEAD + .1)
        self.niche(F)

    # ------------------------------------------------------------------------------------------------ the last bay
    def pier(self, F, z, half=.42, out=.22, top=None):
        U.pilaster(self.q, F, z, 0., top or HIGH - .02, half, out, self.s.trim, self.s.gold)

    def wall(self, F):
        """From the pier to the course's door."""

    def head(self):
        """What the last bay is entered under: a beam on the piers."""
        self.beam(BOARD1, 6.42)

    ARCH = Hole(0., 5.74, 0., 4.95, rise=2.05, shape="round")      # what the last bay is entered under, where it is an arch

    def arch(self, z=BOARD1, half=.36, hole=None, wall=None, ring_mat=None, gold=None, wide=.5, ways="sn", key=.14, course=.8, front=.1, top=HIGH, **k):
        """A wall across the way over the piers with a wide flat arch in it."""
        q, s, hole = self.q, self.s, hole or self.ARCH
        ring_mat, gold = ring_mat or s.ring or s.trim, gold or s.gold
        for way in ways:
            F = facing(way, z - half if way == "s" else z + half)
            self.up.wall(F, -6.05, 6.05, 4.4, top, [hole], mat=wall or s.wall, pad=.05)
            q.arch(F, hole, wide, ring_mat, n=19, front=front, reveal=half if len(ways) > 1 else 2 * half, jamb=False, r=s.r, course=course, key=key, key_mat=gold, **k)

    def beam(self, z, y, half=.36, mat=None, gold=None):
        q, s = self.q, self.s
        mat, gold = mat or s.wood, gold or s.gold
        q.box(-6.05, 6.05, y, HIGH + .02, z - half, z + half, mat, .03, skip="tlr")
        for a in (-1, 1):
            q.box(-6.0, 6.0, y + .1, y + .16, *sorted((z + a * half, z + a * (half + .03))), gold, .012, skip="lr")
            q.box(-6.0, 6.0, HIGH - .22, HIGH - .02, *sorted((z + a * half, z + a * (half + .09))), mat, .03, skip="lrt")

    def coffers(self, z0, z1, nx, nz, mat, field, gold, wide=.3, deep=.34, flower=True, y=HIGH):
        """A flat ceiling of beams both ways, each field a gilt panel."""
        q = self.q
        q.panel(facing("down", y), -6.1, 6.1, z0, z1, field, cut=3.)
        xs, zs = np.linspace(-6., 6., nx + 1), np.linspace(z0, z1, nz + 1)
        for x in xs[1:-1]:
            q.box(x - wide / 2, x + wide / 2, y - deep, y + .02, z0, z1, mat, .03, skip="tbf")
        for x, a in ((-6., 1), (6., -1)):
            q.box(*sorted((x, x + a * wide * .8)), y - deep, y + .02, z0, z1, mat, .03, skip="tbf")
        for i, z in enumerate(zs):
            a, b = (z - wide / 2, z + wide / 2) if 0 < i < nz else (z, z + wide * .6) if i == 0 else (z - wide * .6, z)
            q.box(-6.02, 6.02, y - deep * .96, y + .02, a, b, mat, .03, skip="tlr")
        if q.low:
            return
        F = facing("down", y)
        for i in range(nx):
            for j in range(nz):
                a = wide / 2 + .12
                u0, u1, v0, v1 = xs[i] + a, xs[i + 1] - a, zs[j] + a, zs[j + 1] - a
                bead(q, F, frame_line(u0, u1, v0, v1, .14), .012, .03, gold)
                if flower:
                    U.flower(q, F.moved((u0 + u1) / 2, (v0 + v1) / 2), .24, gold)

    def ceiling(self):
        """Over the last bay."""
        s = self.s
        self.coffers(BOARD1, self.end, 4, 2, s.wood, s.ceiling or s.wall, s.gold)

    def barrel(self, ribs, panels, stone, web, gold, foot=5.3, z0=None, z1=None, rib=(.36, .2), purlin=(.2, .14), **k):
        """A flat vault over the last bay, on a moulding at its foot."""
        q = self.q
        z0, z1 = BOARD1 if z0 is None else z0, self.end if z1 is None else z1
        U.vault(q, PLANE + .04, foot, HIGH - foot, ribs, panels, stone, web, gold, rib=rib, purlin=purlin, z_end=(z0, z1), **k)
        for a in (-1, 1):
            q.mould([(a * PLANE, z0), (a * PLANE, z1)], [(-.02, -.3), (.05, -.3), (.08, -.2), (.08, -.12), (.2, -.02), (.2, .08), (.0, .1)], stone, y=foot, side=-a)
            if gold:
                q.mould([(a * PLANE, z0 + .012), (a * PLANE, z1 - .012)], [(.07, -.18), (.12, -.17), (.12, -.13), (.07, -.12)], gold, y=foot, side=-a)

    def gable(self, z, foot, top, mat):
        """Over a vault's end, from its curve up to the course's own stones: from the course one looks up past the vault."""
        a = np.linspace(0, math.pi, 25 if not self.q.low else 13)
        x, y = np.cos(a) * (PLANE + .04), foot + np.sin(a) * (HIGH - foot)
        F = facing("n", z)
        self.q.grid(np.stack([F.at(x, y, 0.), F.at(x, np.full(len(x), top), 0.)]), mat, out=F.w)

    def door(self):
        """How it opens into the course."""

    def roof(self):
        """What keeps the day out."""
        self.q.panel(facing("up", HIGH + .32), -7., 7., BOARD1 + .1, self.end + .1, self.s.trim, cut=8.)
        self.shell(self.end)

    def shell(self, z1, high=HIGH + .38, x=6.62):
        """The outsides of the two walls and their ends: one sees the inside of a wall from one side only, and so does the sun."""
        for a in (-1, 1):
            self.q.panel(facing("e" if a > 0 else "w", a * x), BOARD1 - .2, z1, -.1, high, self.s.trim, cut=8.)
            self.q.panel(facing("n", z1), *sorted((a * PLANE, a * x)), -.1, high, self.s.trim)
            if self.proud:
                self.q.panel(facing("n", z1), *sorted((a * (PLANE - self.proud), a * PLANE)), 0., SILL - .02, self.s.plinth)

    proud = .05                 # how far its wainscot stands out where it ends
    under = .6                  # how far a plate reaches in under the course's first stones: their joints are open to the sky
    beneath = None              # what it is of

    def sill(self):
        q = self.q
        q.panel(facing("up", -.07), -6.3, 6.3, self.end - .3, self.end + self.under, self.beneath or self.s.trim, cut=8.)

    # ------------------------------------------------------------------------------------------------ all of it
    def build(self):
        q = self.q
        q.ledges = [0.]
        q.part("Carpet")
        self.runner()
        self.medal()
        q.part("Colours")
        self.arms()
        for side, name in ((-1, "W"), (1, "E")):
            F = facing("w" if side > 0 else "e", side * PLANE)
            q.part("Niche" + name)
            self.middle(F)
            q.part("Wall" + name)
            self.pier(F, BOARD1)
            self.wall(F)
        q.part("Head")
        self.head()
        q.part("Ceiling")
        self.ceiling()
        self.roof()
        q.part("Door")
        self.door()
        if self.under:
            q.part("Under")
            self.sill()
        self.more()
        return q

    def more(self):
        """Parts of its own."""

    # ------------------------------------------------------------------------------------------------ the layout
    floor = {}
    slots = []

    def pieces(self):
        """Things borrowed from the course's own models."""
        return []

    def lamps(self):
        return []

    def layout(self, parts):
        model = "PawnRushCourts/%s/%s" % (self.id, self.id)
        pieces = []
        for p in parts:
            line = {"name": p, "model": model, "part": p, "lod": .25, "cull": .01}
            if p in ("Carpet", "Colours", "Under"):
                line["still"] = True
            pieces.append(line)
        return {"id": self.id, "place": self.place, "indoor": True, "materials": self.slots, "pieces": pieces + self.pieces(), "bodies": [], "lamps": self.lamps(), "banners": self.banners(), "floor": self.floor}

    def banners(self):
        return []


def make(kind):
    """Builds a course's side of the passage: its model in two levels of detail, its layout."""
    kits = [K.Kit(0, seed=1191), K.Kit(1, seed=1191)]
    made = None
    for kit in kits:
        side = kind(kit)
        side.build()
        made = made or side
    count = K.save_fbx("%s/%s/%s.fbx" % (K.OUT, kind.id, kind.id), kits, colours=False)
    print("  ".join("%s %d" % i for i in count.items()))
    K.save_layout(kind.id, made.layout(list(kits[0].parts)))
