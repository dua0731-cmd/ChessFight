# The whole ROYAL PRECINCT as a plain block model, for concept art (the user, 2027-01-01): a castle is not one building. An
# outer wall with its gates runs round wide grounds, and in the very middle stands the king's palace. The mini-games' places of
# the outdoor maps lie OUTSIDE, before a gate of the outermost wall: the water garden's with its canals running into the
# moat, the carriage yard's with its road. Both pictures come out of this one model, so they agree with one another:
#   python precinct.py above,eye out_%.png 1672 941 32            (needs bpy, numpy; no Unity)
# The water garden's court lies exactly as in the game (greybox.py's floor, gates and players; x right, y up, z into the
# castle, the wall's face at z 24). The palace is only a group of masses: its design is open.
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import greybox as G
from court_kit import Hole, facing

SIDES, SIDE, FACE, THICK = 10, 106., 24.3, 5.                   # the outer wall: a ring of ten straight sides
APOTHEM = SIDE / 2 / math.tan(math.pi / SIDES)
CZ = FACE + APOTHEM                                              # the middle of the ring: the palace
MOAT, GROUND, WATER = 15., -1., -.95
HILL = 34.                                                       # so high stand the palace's grounds: it looks over the wall
TOP = 11.6                                                       # the wall walk, as high as the game's

COLOURS = {"stone": (.78, .76, .71), "trim": (.86, .84, .80), "roof": (.12, .20, .42), "water": (.10, .42, .52), "grass": (.30, .44, .18), "lawn": (.36, .52, .22),
           "paving": (.70, .64, .58), "road": (.66, .58, .46), "cobble": (.42, .39, .36), "leaf": (.13, .27, .09), "flower": (.72, .32, .34), "wood": (.28, .15, .08),
           "glass": (.35, .62, .62), "gold": (.75, .55, .16), "dark": (.10, .10, .11), "carpet": (.05, .12, .36), "hill": (.34, .47, .40), "coach": (.35, .07, .10)}
MESH = {}


class Place:
    """Masses in one frame: turned round the ring's middle by `turn` sides, or moved to (x, z) and lifted by y."""

    def __init__(self, turn=0., at=None, y=0., yaw=0.):
        self.turn, self.at, self.y, self.yaw = math.radians(360. / SIDES * turn), at, y, math.radians(yaw)

    def put(self, mat, verts, faces):
        v = np.asarray(verts, float).copy()
        if self.at is not None:
            c, s = math.cos(self.yaw), math.sin(self.yaw)
            x, z = v[:, 0].copy(), v[:, 2].copy()
            v[:, 0], v[:, 2] = self.at[0] + c * x + s * z, self.at[1] - s * x + c * z
        v[:, 1] += self.y
        if self.turn:
            c, s = math.cos(self.turn), math.sin(self.turn)
            x, z = v[:, 0].copy(), v[:, 2] - CZ
            v[:, 0], v[:, 2] = c * x - s * z, CZ + s * x + c * z
        V, F = MESH.setdefault(mat, ([], []))
        n = sum(len(a) for a in V)
        V.append(v)
        F.extend(tuple(n + i for i in f) for f in faces)

    def box(self, mat, x0, x1, y0, y1, z0, z1):
        v = [(x, y, z) for x in (x0, x1) for y in (y0, y1) for z in (z0, z1)]
        self.put(mat, v, [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)])

    def prism(self, mat, poly, y0, y1):
        n = len(poly)
        self.put(mat, [(x, y0, z) for x, z in poly] + [(x, y1, z) for x, z in poly],
                 [tuple(range(n)), tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)])

    def turned(self, mat, x, z, profile, n=32):
        """A turned body: (radius, height) from the foot up, closed at both ends."""
        a = np.linspace(0, 2 * math.pi, n, endpoint=False)
        v = [(x + max(r, .01) * math.cos(t), y, z + max(r, .01) * math.sin(t)) for r, y in profile for t in a]
        f = [(k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i) for k in range(len(profile) - 1) for i in range(n)]
        self.put(mat, v, f + [tuple(range(n)), tuple(range(len(v) - n, len(v)))])

    def dome(self, mat, x, z, r, y, h, n=32):
        t = np.radians(np.linspace(0, 90, 9))
        self.turned(mat, x, z, [(r * math.cos(a), y + h * math.sin(a)) for a in t], n)

    def roof(self, mat, x0, x1, z0, z1, y, h, inset=None, over=.6):
        """A hipped roof along its longer side (inset 0: gables)."""
        x0, x1, z0, z1 = x0 - over, x1 + over, z0 - over, z1 + over
        k = min(x1 - x0, z1 - z0) / 2
        i = k if inset is None else inset
        ridge = [((x0 + x1) / 2, y + h, z0 + i), ((x0 + x1) / 2, y + h, z1 - i)] if z1 - z0 > x1 - x0 else [(x0 + i, y + h, (z0 + z1) / 2), (x1 - i, y + h, (z0 + z1) / 2)]
        v = [(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)] + ridge
        f = [(0, 1, 4), (1, 2, 5, 4), (2, 3, 5), (3, 0, 4, 5)] if z1 - z0 > x1 - x0 else [(0, 1, 5, 4), (1, 2, 5), (2, 3, 4, 5), (3, 0, 4)]
        self.put(mat, v, f + [(0, 1, 2, 3)])

    def merlons(self, x0, x1, y, z, wide=1.7, gap=1.2, high=1.3, thick=.9, along="x"):
        n = max(1, int((x1 - x0 + gap) / (wide + gap)))
        step = (x1 - x0 + gap) / n
        for i in range(n):
            a = x0 + i * step
            self.box("stone", *((a, a + step - gap, y, y + high, z, z + thick) if along == "x" else (z, z + thick, y, y + high, a, a + step - gap)))

    def rook(self, x, z, r, y0, y1, head=1.22, n=8, top=None):
        """A round tower with the broad battlemented head of a chess rook."""
        h = r * .95
        self.turned("stone", x, z, [(r * 1.14, y0), (r * 1.1, y0 + 2.), (r, y0 + 3.), (r * .94, y1 - h * .6), (r * head, y1), (r * head, y1 + h * .7)])
        self.turned("trim", x, z, [(r * head + .25, y1 - .1), (r * head + .25, y1 + .55)])
        R = r * head
        for i in range(n):
            a = 2 * math.pi * (i + .5) / n
            w = math.pi * 2 * R / n * .56
            c, s = math.cos(a), math.sin(a)
            p = [(x + c * u - s * v, z + s * u + c * v) for u, v in ((R - .9, -w / 2), (R, -w / 2), (R, w / 2), (R - .9, w / 2))]
            self.prism("stone", p, y1 + h * .7, y1 + h * .7 + r * .34)
        if top:
            self.dome("roof", x, z, r * .9, y1 + h * .7, top)

    def tree(self, x, z, h=7., r=2.8, y=GROUND):
        self.turned("leaf", x, z, [(r * .12, y), (r * .12, y + h * .25), (r * .8, y + h * .32), (r, y + h * .55), (r * .75, y + h * .85), (.1, y + h)], 12)

    def cypress(self, x, z, h=9., y=GROUND):
        self.turned("leaf", x, z, [(.25, y), (1., y + h * .15), (1.1, y + h * .35), (.7, y + h * .7), (.02, y + h)], 10)

    def arch(self, mat, x, z, half, spring, out=.06, y=0.):
        """A gate's opening seen from afar: a dark arch on the wall's face."""
        t = np.linspace(math.pi, 0, 13)
        p = [(x - half, y)] + [(x + half * math.cos(a), y + spring + half * math.sin(a)) for a in t] + [(x + half, y)]
        self.put(mat, [(u, v, z - out) for u, v in p], [tuple(range(len(p)))])


def rise(r):
    """The grounds climb from the wall to the palace's platform."""
    return float(np.interp(r, [0., 62., 76., APOTHEM - 15., APOTHEM], [HILL, HILL, HILL - 3., -.1, -.1]))


def ring(k, gate):
    """One side of the outer wall with its corner tower, moat and, if it has one, its gatehouse."""
    p = Place(k)
    z0, z1, h = FACE, FACE + THICK, SIDE / 2
    for a, b in (((-h, -16.), (16., h)) if gate else ((-h, h),)):
        p.box("stone", a, b, GROUND - .6, TOP, z0, z1)
        p.box("trim", a, b, TOP, TOP + .5, z0 - .5, z1 + .3)
        p.merlons(a + .3, b - .3, TOP + .5, z0 - .45)
        p.box("stone", a, b, GROUND - .6, .2, z0 - .7, z0)
    for x in ((-41., 41.) if gate else (-18., 18.)):
        p.rook(x, z0 + 2., 3.5, GROUND - .6, 14., n=8)
    p.rook(h, z0 + 2.2, 5.6, GROUND - .6, 17., n=10)
    w = MOAT * math.tan(math.pi / SIDES)
    p.prism("water", [(-h - w, z0 - MOAT), (h + w, z0 - MOAT), (h, z0), (-h, z0)], WATER - .3, WATER)
    for a, b in (((-h - w, -37.6), (-23.6, 23.6), (37.6, h + w)) if k == 0 else ((-h - w, h + w),)):   # the moat's outer bank (the garden's canals run into it)
        p.box("trim", a, b, GROUND - .2, GROUND + .5, z0 - MOAT - .8, z0 - MOAT)
    if gate:
        if k:
            p.box("stone", -16., 16., GROUND - .6, TOP + .2, z0 - .3, z1 + 3.)
            for x, a, b in ((-12., 2., 2.5), (0., 2.75, 4.35), (12., 2., 2.5)):
                p.arch("trim", x, z0 - .3, a + .7, b, .05)
                p.arch("wood" if x == 0. else "dark", x, z0 - .3, a, b, .12)
        p.box("trim", -16., 16., TOP, TOP + .6, z0 - .9, z1 + 3.)
        p.merlons(-15., 15., TOP + .6, z0 - .85)
        for s in (-1, 1):
            p.rook(s * 19.4, z0 + 3.7, 4., GROUND - .6, 16.4, n=10)


def avenue(k):
    """The road from a gate up to the palace, trees along it."""
    p = Place(k)
    rs = np.linspace(APOTHEM - THICK - 1., 60., 24)
    for a, b in zip(rs[:-1], rs[1:]):
        p.put("road", [(x, rise(r) + .2, CZ - r) for r in (a, b) for x in (-4.5, 4.5)], [(0, 1, 3, 2)])
    for r in np.arange(68., APOTHEM - 14., 8.5):
        for s in (-1, 1):
            p.cypress(s * 8., CZ - r, 8.5, rise(r) - .2)


YARDS = ((-1.1, 0., 112., "yard"), (2.15, 0., 112., "yard"), (-.62, 0., 104., "house"), (1.62, 0., 104., "house"), (.5, 0., 118., "house"))


def grounds():
    """The hill inside the wall, its trees and the small houses along the wall's inner side."""
    p = Place()
    t = np.linspace(0, APOTHEM, 40)
    p.turned("lawn", 0., CZ, [(r, rise(r)) for r in t[::-1]], 60)
    rng = np.random.default_rng(4)
    gates = (0, 1, 3, 5, 7)
    for i in range(330):
        a, r = rng.random() * 360., 70. + rng.random() * (APOTHEM - 90.)
        near = min(abs((a - 36. * g + 180.) % 360. - 180.) for g in gates)
        if math.radians(near) * r < 13. or min(math.hypot(r - u, math.radians(abs((a - 36. * g + 180.) % 360. - 180.)) * r) for g, _, u, _ in YARDS) < 21.:
            continue
        b = math.radians(a)
        p.tree(math.sin(b) * r, CZ - math.cos(b) * r, 6. + rng.random() * 3.5, 2.4 + rng.random() * 1.4, rise(r) - .3)
    for k, x, r, kind in YARDS:
        q, y = Place(k), rise(r) + .3                                            # two yards with their houses and two houses more: the grounds are lived in
        z = CZ - r
        if kind == "yard":
            q.box("paving", x - 17., x + 17., y - 9., y + 2., z - 11., z + 11.)
            for a, b, c, d in ((x - 17., x + 17., z + 6., z + 13.), (x - 17., x - 10., z - 11., z + 6.)):
                q.box("trim", a, b, y, y + 7.5, c, d)
                q.roof("roof", a, b, c, d, y + 7.5, 4., 2.5)
        else:
            q.box("trim", x - 9., x + 9., y - 6., y + 7., z - 4.5, z + 4.5)
            q.roof("roof", x - 9., x + 9., z - 4.5, z + 4.5, y + 7., 5., 3.)
    for k in range(SIDES):
        q = Place(k)
        for x, w, hh in ((-34., 17., 5.2), (33., 21., 6.)):
            z = FACE + THICK + 5.
            q.box("trim", x - w / 2, x + w / 2, -.6, hh, z, z + 9.)
            q.roof("roof", x - w / 2, x + w / 2, z, z + 9., hh, 4.4, 3.)


def palace():
    """The king's palace in the very middle: a court of honour, wings and a family of towers round the throne hall. MASSES ONLY."""
    p = Place(at=(0., CZ), y=HILL)
    p.box("trim", -58., 58., -6., 2., -46., 44.)
    p.box("paving", -56., 56., 2., 2.2, -44., 42.)
    for i in range(5):
        p.box("trim", -14. - i * 1.2, 14. + i * 1.2, -4., 2. - i * .9, -46. - 1.6 * (i + 1), -45.)
    def block(x0, x1, z0, z1, h, r, inset=None):
        p.box("stone", x0, x1, 2., h, z0, z1)
        p.box("trim", x0 - .5, x1 + .5, h - 1., h, z0 - .5, z1 + .5)
        p.roof("roof", x0, x1, z0, z1, h, r, inset)
    block(-34., 34., 6., 28., 27., 11.)                                          # the great house
    for s in (-1, 1):
        block(*sorted((s * 34., s * 50.)), -30., 20., 19., 8.)                   # the two wings round the court of honour
        block(*sorted((s * 32., s * 52.)), -42., -24., 25., 10.)                 # the pavilions at their ends
    block(-20., 20., 28., 44., 22., 9.)                                          # the banquet hall behind
    p.turned("stone", 0., 4., [(13., 2.), (13., 46.), (14.5, 48.), (14.5, 50.)], 40)   # the throne hall
    p.dome("roof", 0., 4., 13., 50., 13.)
    p.turned("trim", 0., 4., [(3.4, 61.5), (3.4, 67.), (4., 67.5)])
    p.dome("gold", 0., 4., 3.2, 67.5, 4.5)
    for s in (-1, 1):
        p.rook(s * 22., 8., 5., 2., 42., top=5.)
    p.box("stone", -45., -33., 2., 52., 18., 30.)                                # the clock tower
    p.box("trim", -46., -32., 50., 53., 17., 31.)
    p.roof("roof", -45., -33., 18., 30., 53., 12.)
    p.put("trim", [(-39. + 4. * math.cos(a), 44. + 4. * math.sin(a), 17.7) for a in np.linspace(0, 2 * math.pi, 24, endpoint=False)], [tuple(range(24))])
    p.turned("stone", 41., 24., [(8., 2.), (8., 36.), (9., 37.5)])               # the observatory
    p.dome("glass", 41., 24., 8., 37.5, 9.)


def water_garden():
    """Before the first gate. The court itself is greybox.py's; here is what lies round it: two canals that run along it into the moat."""
    p = Place()
    south = -118.
    for s in (-1, 1):                                                            # and on through the wall, under a water gate each
        p.arch("trim", s * 30.6, FACE, 4.1, 2.2, .08, GROUND)
        p.arch("dark", s * 30.6, FACE, 3.3, 2.2, .16, GROUND)
    p.box("stone", -23.4, 23.4, GROUND - .6, -.05, -16., FACE - .2)
    for s in (-1, 1):
        a, b = sorted((s * 23.6, s * 37.6))
        p.box("water", a, b, WATER - .3, WATER, south, FACE - MOAT + .2)
        p.box("trim", *sorted((s * 37.6, s * 38.4)), GROUND - .2, GROUND + .5, south, FACE - MOAT)
        p.box("trim", *sorted((s * 22.8, s * 23.6)), GROUND - .2, GROUND + .5, south, -16.)
        p.box("trim", *sorted((s * 22.3, s * 22.9)), -.1, .15, 12.4, 24.)           # the low railing before the wall: from the court one sees the canal go in
        p.box("trim", *sorted((s * 22.4, s * 22.8)), .9, 1.1, 12.4, 24.)
        for z in np.arange(12.6, 24., .55):
            p.box("trim", *sorted((s * 22.5, s * 22.7)), .1, .9, z, z + .16)
        for z in np.arange(south + 6., 6., 9.):
            p.cypress(s * 41.5, z, 9.)
        p.box("leaf", *sorted((s * 44.5, s * 46.)), GROUND, .6, south, 4.)
        for z, y in ((-4., 4.), (16., 30.)):                                     # gondolas
            x = s * (29. + y * .05)
            p.put("dark", [(x - .9, -.5, z - 3.), (x + .9, -.5, z - 3.), (x + .9, -.5, z + 3.), (x - .9, -.5, z + 3.), (x, .9, z - 4.6), (x, .9, z + 4.6), (x, -1., z)], [(0, 1, 2, 3), (0, 1, 4), (2, 3, 5), (0, 4, 6), (1, 4, 6), (2, 5, 6), (3, 5, 6), (0, 3, 6), (1, 2, 6)])
    for z in (-44., -88.):
        p.box("water", -23.6, 23.6, WATER - .3, WATER, z - 4., z + 4.)
        p.box("paving", -4., 4., GROUND, .2, z - 5., z + 5.)
    p.box("paving", -4.5, 4.5, GROUND, -.7, south, -16.)
    p.turned("trim", 0., -66., [(14.5, GROUND), (14.5, -.4), (13.5, -.4)], 48)
    p.turned("water", 0., -66., [(13.4, GROUND), (13.4, -.45)], 48)
    p.turned("paving", 0., -66., [(8.5, GROUND), (8.5, 0.)], 40)
    p.box("paving", -2.5, 2.5, GROUND, 0., -82., -50.)
    for a in np.linspace(0, 2 * math.pi, 8, endpoint=False):
        p.turned("trim", 6.6 * math.cos(a), -66. + 6.6 * math.sin(a), [(.5, 0.), (.5, 5.)], 10)
    p.turned("trim", 0., -66., [(7.4, 5.), (7.4, 6.)], 40)
    p.dome("glass", 0., -66., 7., 6., 5.5)
    p.turned("gold", 0., -66., [(.6, 11.3), (.9, 12.2), (.1, 13.6)], 12)
    for s in (-1, 1):
        for z0, z1 in ((-38., -18.), (-64., -50.), (-82., -68.), (-112., -94.)):
            a, b = sorted((s * 16.5, s * 20.5))
            p.box("leaf", a, b, GROUND, .3, z0, z1)
            a, b = sorted((s * 16.9, s * 20.1))
            p.box("flower", a, b, .25, .6, z0 + .4, z1 - .4)
        for z in (-22., -34., -98., -110.):
            p.tree(s * 11., z, 5.5, 2.4)


def carriage_yard():
    """Before the next gate: the paved yard, two long coach houses, the turning circle, the high road."""
    p = Place(1)
    p.box("stone", -23.4, 23.4, GROUND - .6, -.05, -4., FACE - .2)
    p.box("paving", -22., 22., -.1, .1, 4., 24.)
    p.box("road", -40., 40., GROUND - .2, -.5, -52., FACE - MOAT - .8)
    p.box("carpet", -1.3, 1.3, .05, .14, -4., 24.2)
    for s in (-1, 1):
        a, b = sorted((s * 26., s * 38.))
        p.box("trim", a, b, GROUND, 6.5, -46., 5.)
        p.roof("roof", a, b, -46., 5., 6.5, 5.5)
        for z in np.arange(-42., 3., 7.):
            x = s * 25.9
            p.put("dark", [(x, GROUND, z - 2.3), (x, GROUND, z + 2.3), (x, 3., z + 2.3), (x, 4.6, z + 1.2), (x, 5., z), (x, 4.6, z - 1.2), (x, 3., z - 2.3)], [tuple(range(7))])
    p.box("trim", -34., -30., 9., 16., -22., -18.)
    p.roof("roof", -34., -30., -22., -18., 16., 5.)
    p.turned("cobble", 0., -28., [(12.5, -.6), (12.5, -.42)], 48)
    p.turned("lawn", 0., -28., [(7., -.6), (7., -.2)], 40)
    for x, z, yaw in ((-15., -20., 15.), (15., -36., -20.), (-14., -40., 40.), (11.5, -14., 100.), (0., -62., 0.), (3., -96., 4.)):
        q = Place(1, at=(x, z), y=-.5, yaw=yaw)
        q.box("coach", -1.1, 1.1, .9, 3., -1.7, 1.7)
        q.box("dark", -.9, .9, 3., 3.5, -1.5, 1.5)
        for u in (-1.35, 1.35):
            for w in (-1.5, 1.5):
                q.box("wood", u - .12, u + .12, 0., 1.6, w - .8, w + .8)
        for u in (-.7, .7):
            q.box("trim", u - .35, u + .35, .9, 1.9, 3.4, 5.6)
            q.box("trim", u - .25, u + .25, 1.8, 2.9, 5.2, 5.9)
    p.box("road", -5., 5., GROUND - .1, -.85, -260., -52.)
    for z in np.arange(-240., -58., 11.):
        for s in (-1, 1):
            p.tree(s * 9., z, 7.5, 2.8)


def country():
    p = Place()
    p.box("grass", -900., 900., GROUND - 2., GROUND - .01, -700., 1400.)
    rng = np.random.default_rng(11)
    for i in range(420):
        a, r = rng.random() * 360., APOTHEM + 40. + rng.random() ** 1.4 * 360.
        near = min(abs((a + 180.) % 360. - 180.) * (r / 57.3), abs((a - 36. + 180.) % 360. - 180.) * (r / 57.3))
        if near < 62. and r < 370.:
            continue
        b = math.radians(a)
        p.tree(math.sin(b) * r, CZ - math.cos(b) * r, 7. + rng.random() * 5., 3.2 + rng.random() * 2.2)
    for x, z, r, h in ((-520., 900., 330., 90.), (-60., 1050., 420., 120.), (430., 930., 360., 100.), (760., 560., 260., 70.), (-800., 480., 280., 80.)):
        p.dome("hill", x, z, r, GROUND - 4., h, 40)


def court(q):
    """The water garden's court with the game's own floor, gates and players, its arcades up to where the railing begins."""
    import c11_garden
    for side, name in ((-1, "W"), (1, "E")):
        q.part("Arcade" + name)
        c11_garden.arcade(q, side)
    q.part("Gates")
    F = facing("s", 24.)
    gates = [Hole(-12., 2., 0., 2.5), Hole(0., 2.75, 0., 4.35), Hole(12., 2., 0., 2.5)]
    q.ashlar(F, -16., 16., 0., TOP, "stone", holes=gates)
    for h in gates:
        q.arch(F, h, .7, "trim", front=.2, reveal=1.4)
        q.pane(F, h, "wood" if h.u == 0. else "dark", -1.4)
    for way, x in (("w", -16.), ("e", 16.)):
        q.panel(facing(way, x), 23.9, FACE + THICK + 3., 0., TOP, "stone")
    G.floor(q)
    G.players(q)


def scene():
    import bmesh
    import bpy
    K = G.K
    K.Kit = G.Grey
    K.ROOT = G.WORK
    K.FBX_META = os.path.join(G.WORK, "meta.txt")
    os.makedirs(G.WORK, exist_ok=True)
    open(K.FBX_META, "w").write("a\nguid: 0\n")
    q = G.Grey(0)
    q.ledges = []
    court(q)
    K.save_fbx("Assets/precinct_court.fbx", [q], colours=False)
    for o in list(bpy.context.scene.objects):                                   # the arcades end where the low railing begins
        if o.type == "MESH" and o.name.startswith("Arcade"):
            b = bmesh.new()
            b.from_mesh(o.data)
            bmesh.ops.bisect_plane(b, geom=b.verts[:] + b.edges[:] + b.faces[:], plane_co=(0, 12.55, 0), plane_no=(0, 1, 0), clear_outer=True)
            b.to_mesh(o.data)
            b.free()
    for k in range(SIDES):
        ring(k, k in (0, 1, 3, 5, 7))
    for k in (0, 1, 3, 5, 7):
        avenue(k)
    grounds(), palace(), water_garden(), carriage_yard(), country()
    names = {"floor": "paving", "runner": "carpet", "pawn": "trim", "GC | leaf": "leaf", "GC | castle stone": "trim"}
    mats = {}
    for n, c in COLOURS.items():
        m = bpy.data.materials.new("C_" + n)
        m.use_nodes = True
        s = m.node_tree.nodes["Principled BSDF"]
        s.inputs["Base Color"].default_value = (*c, 1)
        s.inputs["Roughness"].default_value = 1.
        s.inputs["Specular IOR Level"].default_value = 0.
        mats[n] = m
    for o in bpy.context.scene.objects:
        if o.type == "MESH":
            for i, m in enumerate(o.data.materials):
                n = m.name.split(".")[0]
                o.data.materials[i] = mats[names.get(n, n if n in mats else "trim")]
    for n, (V, F) in MESH.items():
        me = bpy.data.meshes.new(n)
        v = np.concatenate(V)[:, (0, 2, 1)]
        me.from_pydata(v.tolist(), [], F)
        me.materials.append(mats[n])
        bpy.context.scene.collection.objects.link(bpy.data.objects.new("P_" + n, me))


def light():
    import bpy
    G.light()
    for o in bpy.context.scene.objects:                                         # G.light() paints all in clay: the block model keeps its colours
        if o.type == "MESH":
            for i, m in enumerate(o.data.materials):
                o.data.materials[i] = KEEP[o.name][i]
    sun = bpy.data.objects["Sun"]
    sun.rotation_euler = (math.radians(42), 0, math.radians(52))


def above(k=.5, far=452., high=204., ahead=66.):
    a = math.radians(36. * k)
    d = np.array([math.sin(a), -math.cos(a)])
    return ((d[0] * far, high, CZ + d[1] * far), (d[0] * ahead, 6., CZ + d[1] * ahead), 40.)


G.VIEWS["above"] = above()                                       # over the country before the wall, both outdoor maps in front
G.VIEWS["eye"] = ((0., 5., -12.), (0., 8.2, 24.), 62.)           # a player who has just come out of the garden
KEEP = {}

SPOTS = {"palace": (0., HILL + 46., CZ), "throne": (0., HILL + 60., CZ + 4.), "clock": (-39., HILL + 50., CZ + 24.), "observatory": (41., HILL + 42., CZ + 24.), "gate": (0., 5., FACE),
         "left gate": (-12., 2.5, FACE), "right gate": (12., 2.5, FACE), "left cloth": (-12., 8.2, FACE), "right cloth": (12., 8.2, FACE), "water gate W": (-30.6, 2., FACE), "water gate E": (30.6, 2., FACE),
         "court": (0., 0., 12.), "canal W": (-30.6, -1., -20.), "canal E": (30.6, -1., -20.), "pavilion": (0., 6., -66.)}


def turned(x, y, z, k=1.):
    """A point of the place before gate k, in the model's frame."""
    a = math.radians(360. / SIDES * k)
    return (math.cos(a) * x - math.sin(a) * (z - CZ), y, CZ + math.sin(a) * x + math.cos(a) * (z - CZ))


SPOTS.update({"yard": turned(0., 0., -20.), "yard court": turned(0., 0., 12.), "yard gate": turned(0., 5., FACE), "coach house W": turned(-32., 7., -22.), "coach house E": turned(32., 7., -22.),
              "turning circle": turned(0., 0., -28.), "high road": turned(0., 0., -80.), "wall W": turned(0., 8., FACE, -1.), "wall E": turned(0., 8., FACE, 2.), "grounds": (0., 10., CZ - 92.)})

if __name__ == "__main__":
    import bpy
    views, out = sys.argv[1:3]
    size = [int(a) for a in sys.argv[3:6]] or [1672, 941, 32]
    scene()
    KEEP.update({o.name: list(o.data.materials) for o in bpy.context.scene.objects if o.type == "MESH"})
    light()
    bpy.context.scene.view_layers[0].update()
    for v in views.split(","):
        G.shoot(v, out.replace("%", v), *size)
        cam = bpy.context.scene.camera
        cam.data.clip_end = 5000.
