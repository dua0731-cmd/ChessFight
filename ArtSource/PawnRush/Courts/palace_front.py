# R1178: the front of the palace, where every court of the early sections ends (Docs/PawnRush/SECTION_COURTS.md). One
# building, seen from another side in every section: the closed royal gate between two round towers, the two teams' gates in
# pavilions of their own beside it, the curtain wall out to the corner towers, and behind them the palace itself with its
# great tower - what the players have been running to. A section hands over its own stone, trim and roof (Style), so the
# palace is of the place it is seen from.
#
# The bodies are the mini-game's (MiniGameSectionBuilder.FloorsAndWalls): the wall z 24..30 with openings x 10..14, the
# gallery z 30..36 behind it, the way out |x| < 6 at z 36. What a pawn can reach stands on them: nothing below 3 m stands
# out of z 24 by more than 10 cm. The teams' doors are the games' own (their front at z 27): the front leaf of a gate (z 24..
# 26.6, its crown at 4.5) hides their corners, and they rise into the empty slot z 26.6..27.8.
import math

import numpy as np

import court_kit as K
from court_kit import Hole, facing

FACE = 24.12            # the pavilions' and the gatehouse's wall plane (their blocks stand 7 cm out of it)
WALL = 24.78            # the curtain wall's
GATE = 12.              # the teams' gates' middle
HALF, SPRING = 2., 2.5  # a team gate's opening
WALK = 11.6             # the wall walk
SHADE = 8.2             # what casts the front's shadow (SectionCourtKit.Shade): the sun is behind it, and the plaza is to be bright
# The sky on a wall behind the front (SectionCourtSky): the plain outside of whatever section comes next stood over the
# curtain walls. Behind all of the front's own, over the corridor's ceiling (7.8 m), and before the sections beyond, which
# reach back to z 44.5 (the portrait gallery's); as wide and as high as it takes to hide them from the far end of the
# section before.
SKIES = [{"min": [-90., 8.2, 44.4], "max": [90., 75., 44.4]}]

# The passage behind the gallery, into the next course (R1192, Docs/PawnRush/SECTION_PASSAGES.md). One thing changes at a step:
# the court's stones go on through the arch to the first piers (BOARD0), the next course's begin at the second ones (BOARD1);
# between them the two floors lie as a chessboard, and the next course's wainscot and niche stand in the court's wall. This
# file has the court's side of it (Front.way_on), passage.py the next course's; they meet at these lines, so any court goes
# with any course.
BOARD0, BOARD1 = 39.35, 42.45
PLANE = 5.98                                    # its walls (their bodies begin at |x| 6)
SILL = 1.12                                     # the line that runs through it all: the niches' sills, the wainscot's cap
NICHE = Hole(40.9, .82, SILL, 3.9)              # the opening in the court's wall that the next course fills
RUNNER = 1.3                                    # half the carpet from the teams' doors
DISC = 2.6                                      # the round one where the two ways meet, its middle 3 m before the arch
MIDDLE = 33.


class Style:
    wall = "PF | stone"
    trim = "PF | trim"
    plinth = "PF | plinth"
    band = "PF | gold"
    accent = "PF | accent"
    roof = "PF | roof"
    ridge = "PF | gold"
    gold = "PF | gold"
    wood = "PF | wood"
    iron = "PF | iron"
    glass = "PF | glass"
    dark = "PF | dark"
    inner = None            # the gallery's walls (none: the wall's)
    ceiling = None
    skirt = None            # the foot of its walls (none: the trim)
    cloth = None            # the ground of the arms in its blind arches (none: the roof's colour)
    candle = None
    field = None            # the shields' field (none: the trim)
    runner = None           # the gallery's carpet and its edge (none: no carpet)
    apron = None            # the strip of floor between the mini-game's and the palace's foot (none: the accent)
    course, block, r, depth, jitter, puff = .8, 1.35, .06, .07, .018, .26
    tiles = 8               # roof courses
    lip = .05

    def __init__(self, **k):
        for a, b in k.items():
            setattr(self, a, b)


class Front:
    spring = SPRING

    def __init__(self, kit, style, foot=0.):
        self.q, self.s, self.foot = kit, style, foot      # foot: the ground beside the court (the outer wall and the corner towers go down to it)

    # ------------------------------------------------------------------------------------------------ pieces
    def wall(self, F, u0, u1, v0, v1, holes=(), mat=None, course=None, block=None, **k):
        s = self.s
        self.q.ashlar(F, u0, u1, v0, v1, mat or s.wall, course=course or s.course, block=block or s.block, depth=s.depth, r=s.r, jitter=s.jitter, holes=holes, puff=s.puff, **k)

    def string(self, x0, x1, z, y, mat=None, out=.16, high=.3, ends=0.):
        """A string course along a wall looking -z (ends: how far it returns at its two ends)."""
        s = self.s
        p = [(0, 0), (out * .55, high * .12), (out, high * .45), (out, high * .72), (out * .6, high * .95), (0, high)]
        path = [(x0, z), (x1, z)]
        if ends:
            path = [(x0, z + ends)] + path + [(x1, z + ends)]
        self.q.mould(path, p, mat or s.trim, y=y, side=1)

    def quoins(self, F, u, v0, v1, side, front=.07, course=None, wide=(.62, .9), mat=None):
        """Long and short stones up a corner; side: 1 where the wall lies at greater u."""
        s = self.s
        n = max(1, int(round((v1 - v0) / (course or s.course))))
        h = (v1 - v0) / n
        for i in range(n):
            w = wide[i % 2]
            a, b = (u, u + w) if side > 0 else (u - w, u)
            self.q.cbox(F, a, b, v0 + i * h, v0 + (i + 1) * h, -.25, s.depth + front, mat or s.trim, s.r, skip="b")

    # ------------------------------------------------------------------------------------------------ the teams' gates
    def pavilion(self, side, top=12.2):
        q, s = self.q, self.s
        c = GATE * side
        F = facing("s", FACE)
        W = 3.05
        hole = Hole(c, HALF, 0., self.spring)
        high = Hole(c, .82, 8.0, 9.7)
        base = 1.05
        self.wall(F, c - W, c + W, base, top, [hole, high])
        for a in (-1, 1):
            G = facing("e" if a > 0 else "w", c + a * W)
            self.wall(G, FACE, WALL + .1, base, top, block=.7)
            self.quoins(F, c + a * W, base + .28, top, -a)
        # the plinth and its gold band stop at the opening
        for a, b in ((c - W, c - HALF - .78), (c + HALF + .78, c + W)):
            q.cbox(F, a - (.1 if a == c - W else 0.), b + (.1 if b == c + W else 0.), 0., base, -.3, .15, s.plinth, s.r * 1.4, skip="bd", moss=.25)
            q.cbox(F, a - (.14 if a == c - W else 0.), b + (.14 if b == c + W else 0.), base - .02, base + .26, -.3, .19, s.band, .06, skip="b")
        q.arch(F, hole, .78, s.trim, n=11, front=.165, reveal=2.48, r=s.r * 1.2, course=.83, key=.16, key_mat=s.gold)     # 1.5 cm before the plinth's face
        # an outer order in the accent stone
        outer = hole.grown(.80)
        outer.v0 = self.spring
        proud = s.depth + .05                                                  # well in front of the wall's own stones
        q.arch(F, outer, .34, s.accent, n=15, front=proud, reveal=0., jamb=False, r=.03)
        if not q.low:
            o = outer.grown(.17).curve(14)
            for u, v in o[1:-1]:
                if abs(u - c) > .5:
                    q.stud(F, u, v, proud, .075, s.gold)
        q.cbox(F, c - HALF - 1.2, c - HALF - .80, self.spring - .3, self.spring + .12, -.1, .16, s.trim, .05, skip="b")
        q.cbox(F, c + HALF + .80, c + HALF + 1.2, self.spring - .3, self.spring + .12, -.1, .16, s.trim, .05, skip="b")
        self.string(c - W, c + W, FACE, 6.95, out=.26, high=.42, ends=.7)
        q.arch(F, high, .3, s.trim, n=9, front=.14, reveal=.45, r=.03, course=.55)
        q.cbox(F, c - 1.18, c + 1.18, 7.78, 8.02, -.27, .26, s.trim, .035, skip="b")
        # what the games' progress bar and exit board hang on
        for a in (-1, 1):
            for y, u in ((6.2, 1.75), (5.55, 1.35)):
                q.box(c + a * u - .06, c + a * u + .06, y - .05, y + .05, 23.42, FACE, s.iron, .015, skip="f")
                q.cbox(F, c + a * u - .13, c + a * u + .13, y - .16, y + .16, .05, .12, s.iron, .02, skip="b")
        # its head: corbels, a slab, the parapet storey
        q.corbels(F, c - W + .1, c + W - .1, top + .02, s.trim, step=.78, wide=.36, high=.75, out=.62)
        q.box(c - W - .62, c + W + .62, top, top + .38, FACE - .72, 30.4, s.trim, .06)
        G = facing("s", FACE - .55)
        self.wall(G, c - W - .5, c + W + .5, top + .38, top + 1.75)
        for a in (-1, 1):
            self.wall(facing("e" if a > 0 else "w", c + a * (W + .5)), FACE - .55, 30.2, top + .38, top + 1.75)
        self.string(c - W - .5, c + W + .5, FACE - .55, top + 1.72, out=.16, high=.3, ends=5.5)
        # what the team's pennant hangs on, out before the slab: the cloth sways a hand's breadth back (the layouts' `pennant`)
        with q.aside(11):
            for a in (-1, 1):
                q.box(c + a * 1.42 - .035, c + a * 1.42 + .035, 14.015, 14.085, 23.17, 23.5, s.iron, .012, skip="f")
                q.cbox(G, c + a * 1.42 - .11, c + a * 1.42 + .11, 13.95, 14.17, .14, .2, s.iron, .02, skip="b")
        q.merlons(G, c - W - .5, c + W + .5, top + 2.0, s.wall, wide=.95, gap=.62, high=.95, thick=.6, cap=s.trim, r=s.r, w1=s.depth)
        for a in (-1, 1):
            q.merlons(facing("e" if a > 0 else "w", c + a * (W + .5)), FACE + .9, 30.2, top + 2.0, s.wall, wide=.95, gap=.62, high=.95, thick=.6, cap=s.trim, r=s.r, w1=s.depth)
        # its roof
        q.hip(c - W + .35, c + W - .35, FACE + .5, 29.9, top + 1.9, 6.2, s.roof, inset=2.6, over=.1, rows=s.tiles, ridge=s.ridge, lip=s.lip)
        for z in (FACE + 3.0, 27.4):
            q.finial(c, top + 1.9 + 6.15, z, 1.35, s.gold)
        self.passage(side)

    def light(self, side, slot):
        """What is in the opening over a team gate: a window, or (D: its chain runs in there) a dark slot with a roller."""
        q, s = self.q, self.s
        c = GATE * side
        F = facing("s", FACE)
        if slot:
            q.panel(facing("s", 25.4), c - 1., c + 1., 7.9, 10.8, s.dark)
            for a in (-1, 1):
                q.panel(facing("e" if a < 0 else "w", c + a * .82), FACE + .45, 25.4, 7.9, 10.8, s.dark)     # (from the window's reveal in)
            q.panel(facing("up", 8.), c - 1., c + 1., FACE + .4, 25.4, s.dark)
            return
        high = Hole(c, .82, 8.0, 9.7)
        poly = np.vstack([[(c - .82, 8.)], high.curve(9), [(c + .82, 8.)]])
        P = F.at(poly[:, 0], poly[:, 1], -.42)
        mid = F.at(c, 8.9, -.42)
        q.faces(np.array([[mid, P[i], P[(i + 1) % len(P)]] for i in range(len(P))]), s.glass, out=F.w)
        q.cbox(F, c - .045, c + .045, 8., 10.5, -.42, -.32, s.trim, .015, skip="bdt")
        for v in (8.55, 9.1, 9.7):
            q.cbox(F, c - .82, c + .82, v - .035, v + .035, -.42, -.35, s.trim, .012, skip="blr")

    def passage(self, side):
        """The way through under a pavilion: the slot the door rises into and the inner leaf."""
        q, s = self.q, self.s
        c = GATE * side
        q.panel(facing("up", -.015), c - HALF - .75, c + HALF + .75, 23.7, 30.2, s.trim)     # under the games' own thresholds
        for a in (-1, 1):
            q.panel(facing("e" if a < 0 else "w", c + a * (HALF + .32)), 26.55, 27.85, 0., 10.8, s.wall, tint=.3)
        for way, z in (("n", 26.6), ("s", 27.8)):
            q.panel(facing(way, z), c - HALF - .32, c + HALF + .32, self.spring + HALF + .02, 10.8, s.wall, tint=.2)
            F = facing(way, z)
            # (3 cm into the opening, over the chords of the arches' undersides: flush with them the sky showed along the curve)
            half = HALF - (.03 if not q.low else .06)
            for a in (-1, 1):
                q.panel(F, min(c + a * half, c + a * (HALF + .32)), max(c + a * half, c + a * (HALF + .32)), 0., self.spring + HALF + .02, s.wall, tint=.2)
            # the corners between the arch and the slot's square
            h = Hole(c, half, 0., self.spring)
            pts = h.curve(16 if not q.low else 8)
            for a in (-1, 1):
                p = [t for t in pts if (t[0] - c) * a >= -1e-6]
                if a > 0:
                    p = p[::-1]
                corner = (c + a * half, self.spring + HALF + .02)
                tri = [[F.at(*corner), F.at(*p[i]), F.at(*p[i + 1])] for i in range(len(p) - 1)]
                q.faces(tri, s.wall, out=F.w, tint=.2)
        q.panel(facing("down", 10.8), c - HALF - .32, c + HALF + .32, 26.55, 27.85, s.dark)
        inner = Hole(c, HALF, 0., self.spring)
        q.arch(facing("n", 30.), inner, .55, s.trim, n=11, front=.12, reveal=2.2, r=s.r, course=.8, key=.08)

    # ------------------------------------------------------------------------------------------------ the curtain wall
    def curtain(self, x0, x1, niches, foot=0., back=True, merlon=True):
        """The wall between the towers: tall blind arches with a window in each; foot: how far down it goes."""
        q, s = self.q, self.s
        F = facing("s", WALL)
        base = 1.05
        holes = [Hole(n, 1.75, base + .3, 6.6) for n in niches]
        self.wall(F, x0, x1, base, WALK, holes)
        if foot < 0:
            self.wall(F, x0, x1, foot, 0.)
            q.box(x0, x1, foot - .1, foot + .5, WALL - .3, WALL + .2, s.plinth, .08, skip="fdlr", moss=.4)
        q.cbox(F, x0, x1, 0., base, -.3, .15, s.plinth, s.r * 1.4, skip="bdlr", moss=.25)
        q.cbox(F, x0, x1, base - .02, base + .26, -.3, .19, s.band, .06, skip="blr")
        inner = facing("s", WALL + .55)
        for n in niches:
            h = Hole(n, 1.75, base + .3, 6.6)
            q.arch(F, h, .52, s.trim, n=11, front=.12, reveal=.58, r=s.r, course=.82, key=.1)
            w = Hole(n, .95, 3.7, 6.0)
            self.wall(inner, n - 1.8, n + 1.8, base + .3, 8.45, [w], block=1.2, pad=.05)
            q.window(inner, w, s.trim, s.glass, ring=.26, front=.12, deep=.35, bars=(1, 4))
            q.panel(facing("up", base + .3), n - 1.75, n + 1.75, WALL - .02, WALL + .56, s.trim)
            q.panel(facing("s", WALL - .02), n - 1.75, n + 1.75, base + .22, base + .3, s.trim)
            q.panel(facing("up", base + .3), n - 4., n + 4., WALL + .56, WALL + 2.2, s.trim)     # (one looks along it under the inner wall's lowest stones)
        self.string(x0, x1, WALL, 9.15, out=.2, high=.34)
        q.corbels(F, x0 + .1, x1 - .1, WALK + .02, s.trim, step=.8, wide=.34, high=.62, out=.5)
        q.box(x0, x1, WALK, WALK + .34, WALL - .6, 30.2, s.trim, .05, skip="lr")
        G = facing("s", WALL - .45)
        self.wall(G, x0, x1, WALK + .34, WALK + .95, course=.61)
        if merlon:
            q.merlons(G, x0 + .3, x1 - .3, WALK + .95, s.wall, wide=1.05, gap=.7, high=.95, thick=.6, cap=s.trim, r=s.r, w1=s.depth)
        q.panel(facing("n", WALL + .2), x0, x1, WALK + .34, WALK + .95, s.wall)
        if back:
            q.panel(facing("n", 30.2), x0, x1, foot, WALK, s.wall, cut=6.)

    # ------------------------------------------------------------------------------------------------ round towers
    def tower(self, x, z, r, y0, top, roof, plinth=True, windows=(), head=2.2, flare=.55, n=12, rings=(), moss=.25):
        """A round tower: a battered foot, the drum, a corbelled head with its windows, a tiled cone and a gold top."""
        q, s = self.q, self.s
        base = y0 + 1.05
        if plinth:
            q.lathe(x, z, [(r + .17, y0 - .1), (r + .17, base - .06), (r + .12, base)], s.plinth, n=20, moss=moss)
            q.lathe(x, z, [(r + .12, base - .02), (r + .22, base + .03), (r + .22, base + .2), (r + .16, base + .26), (r, base + .27)], s.band, n=20)
        else:
            base = y0
        q.drum(x, z, r, base, top, s.wall, course=s.course, block=s.block, depth=s.depth, r=s.r, jitter=s.jitter, puff=s.puff * .6)
        for y in rings:
            q.lathe(x, z, [(r + .05, y), (r + .2, y + .06), (r + .24, y + .18), (r + .2, y + .3), (r + .05, y + .36)], s.trim, n=20)
        R = r + flare
        # the corbels
        m = max(8, int(round(2 * math.pi * r / .8)))
        for i in range(m if not q.low else 0):
            a = 2 * math.pi * i / m
            F = K.Frame((x + math.cos(a) * r, 0, z + math.sin(a) * r), (-math.sin(a), 0, math.cos(a)), (0, 1, 0), (math.cos(a), 0, math.sin(a)))
            q.corbel(F, 0., top + .02, .34, .8, flare + .06, s.trim)
        if q.low:
            q.lathe(x, z, [(r - .35, top - .7), (r, top - .7), (R, top)], s.trim, n=16)
        # (this and the eaves reach into the wall: its many sides run a hand's breadth inside its round, and between them
        # one looked up through the tower at the sky)
        q.lathe(x, z, [(r - .35, top), (R + .1, top), (R + .16, top + .08), (R + .16, top + .26), (R + .08, top + .34), (R, top + .36)], s.trim, n=24)
        q.drum(x, z, R - .02, top + .36, top + head, s.wall, course=s.course, block=s.block, depth=s.depth, r=s.r, jitter=s.jitter, puff=s.puff * .6)
        # little windows round the head
        for i in range(n):
            a = 2 * math.pi * (i + .5) / n
            F = K.Frame((x + math.cos(a) * (R - .02), 0, z + math.sin(a) * (R - .02)), (-math.sin(a), 0, math.cos(a)), (0, 1, 0), (math.cos(a), 0, math.sin(a)))
            y = top + .36 + (head - .36) * .32
            q.cbox(F, -.2, .2, y, y + .62, .02, s.depth + .03, s.dark, .01, skip="b")
            if not q.low:
                q.cbox(F, -.3, .3, y + .6, y + .78, .0, s.depth + .1, s.trim, .03, skip="b")
                q.cbox(F, -.3, .3, y - .14, y + .02, .0, s.depth + .12, s.trim, .03, skip="b")
        for a, y, w, h in windows:
            a = math.radians(a)
            F = K.Frame((x + math.cos(a) * r, 0, z + math.sin(a) * r), (-math.sin(a), 0, math.cos(a)), (0, 1, 0), (math.cos(a), 0, math.sin(a)))
            hole = Hole(0., w, y, y + h - w)
            q.arch(F, hole, .22, s.trim, n=7, front=.2, reveal=-.02, r=.035, course=.5)
            c = hole.curve(6)
            poly = np.vstack([[(-w, y)], c, [(w, y)]])
            P = F.at(poly[:, 0], poly[:, 1], s.depth + .03)
            mid = F.at(0, y + h * .5, s.depth + .03)
            q.faces(np.array([[mid, P[i], P[(i + 1) % len(P)]] for i in range(len(P))]), s.glass, out=F.w)
            q.cbox(F, -.03, .03, y, y + h - .02, s.depth, s.depth + .09, s.trim, .01, skip="bdt")
            q.cbox(F, -w - .3, w + .3, y - .2, y + .02, .0, .3, s.trim, .035, skip="b")
        q.lathe(x, z, [(R - .35, top + head - .02), (R, top + head - .02), (R + .18, top + head + .06), (R + .24, top + head + .2), (R + .1, top + head + .3)], s.trim, n=24)
        h = roof
        q.cone(x, z, R + .55, top + head + .18, h, s.roof, rows=s.tiles, n=22, flare=.3, lip=s.lip)
        q.lathe(x, z, [(R + .12, top + head + .22), (R + .30, top + head + .12), (R + .62, top + head + .14), (R + .64, top + head + .28), (R + .52, top + head + .34)], s.gold, n=24)
        q.finial(x, top + head + .18 + h - .25, z, max(1.4, r * .75), s.gold, n=12)
        return top + head + h

    def dormers(self, x, z, r, y, n, s_=1., phase=0.):
        """Little gold-hooded lights on a round roof."""
        q, s = self.q, self.s
        for i in range(n):
            a = phase + 2 * math.pi * i / n
            F = K.Frame((x + math.cos(a) * r, y, z + math.sin(a) * r), (-math.sin(a), 0, math.cos(a)), (0, 1, 0), (math.cos(a), 0, math.sin(a)))
            hole = Hole(0., .26 * s_, 0., .34 * s_)
            q.arch(F, hole, .16 * s_, s.gold, n=7, front=.12 * s_, reveal=.5 * s_, r=.03, back=-.7 * s_)
            q.cbox(F, -.26 * s_, .26 * s_, 0, .6 * s_, -.7 * s_, -.02, s.dark, .01, skip="b")

    # ------------------------------------------------------------------------------------------------ the royal gate
    def gatehouse(self, tower_top=16.2, roof=8.6):
        q, s = self.q, self.s
        cx, cz, r = 6.35, 26.62, 2.42
        for side in (-1, 1):
            face = 270.
            top = self.tower(side * cx, cz, r, 0., tower_top, roof, windows=[(face, 6.2, .42, 1.9), (face, 10.6, .42, 1.9), (face + 42 * side, 13.2, .34, 1.3)], rings=(4.6, 9.4), n=12)
            self.dormers(side * cx, cz, r + .55 - .35, tower_top + 2.2 + 1.1, 5, 1.15, phase=math.radians(270))
        # the bay between them: the closed gate
        back = 25.55
        F = facing("s", back)
        W = cx - r + .35
        gate = Hole(0., 2.75, 0., 4.35)
        rose = Hole(0., .95, 12.0, 12.95, rise=.95)
        self.wall(F, -W, W, 0., 14.6, [gate])
        q.arch(F, gate, .85, s.trim, n=13, front=.2, reveal=1.05, r=s.r * 1.2, course=.87, key=.2, key_mat=s.gold)
        outer = gate.grown(.88)
        outer.v0 = gate.spring
        q.arch(F, outer, .4, s.accent, n=17, front=.12, reveal=0., jamb=False, r=.035)
        if not q.low:
            for u, v in outer.grown(.2).curve(16)[1:-1]:
                if abs(u) > .55:
                    q.stud(F, u, v, .12, .09, s.gold)
        D = facing("s", back + 1.05)
        q.doors(D, gate, s.wood, s.iron, planks=6, straps=4, ring=s.gold)
        self.crest(F.moved(v=0.), 0., 8.35, 1.0)
        # steps before it, shut off by a railing between the towers' feet
        for i in range(3):
            q.box(-W + .2, W - .2, .15 * i - .06, .15 * (i + 1), 24.62 + .32 * i, back + .1, s.trim, .035, skip="fd")     # (its foot under the step before it)
        # the balcony over it
        y = 9.35
        q.corbels(F, -2.9, 2.9, y + .02, s.trim, step=1.15, wide=.42, high=.95, out=1.05)
        q.box(-3.15, 3.15, y, y + .3, back - 1.2, back + .1, s.trim, .05, skip="f")
        q.balustrade((-3.0, back - 1.02), (3.0, back - 1.02), y + .3, s.trim, high=.98, step=.4, pier=1.5, ball=s.gold)
        for a in (-1, 1):
            q.balustrade((a * 3.0, back - 1.02), (a * 3.0, back + .02), y + .3, s.trim, high=.98, step=.4, pier=1.1, ends=(False, False))
        door = Hole(0., .85, y + .3, y + 2.0)
        for u in (-1.95, 0., 1.95):
            h = Hole(u, .62 if u else .8, y + .3, y + 2.1)
            self._glass(F, h)
        # its own head and roof
        q.corbels(F, -W + .1, W - .1, 14.62, s.trim, step=.8, wide=.36, high=.75, out=.55)
        q.box(-W, W, 14.6, 14.98, back - .65, 30.4, s.trim, .05, skip="lr")
        G = facing("s", back - .48)
        self.wall(G, -W, W, 14.98, 16.0, course=.51)
        q.merlons(G, -W + .1, W - .1, 16.0, s.wall, wide=.9, gap=.6, high=.9, thick=.55, cap=s.trim, r=s.r, w1=s.depth)
        q.hip(-W - .2, W + .2, back + .6, 32., 15.4, 6.6, s.roof, inset=2.9, over=0., rows=s.tiles, ridge=s.ridge, lip=s.lip)
        for x in (-W - .2 + 2.9, W + .2 - 2.9):
            q.finial(x, 21.9, (back + .6 + 32.) / 2, 1.5, s.gold)
        # the little walls between the towers and the pavilions
        for a in (-1, 1):
            lo, hi = sorted((a * (cx + r - .2), a * (GATE - 3.0)))
            self.wall(facing("s", WALL + .3), lo, hi, 0., WALK, block=.6)
            # on into the tower's round side, and a little into the pavilion: a hand's width of sky showed on either side of it
            with q.aside(26):
                lo, hi = sorted((a * (cx + r - .85), a * (cx + r - .2)))
                self.wall(facing("s", WALL + .3), lo, hi, 0., WALK, block=.6)
            lo, hi = sorted((a * (GATE - 3.0), a * (GATE - 2.35)))
            q.panel(facing("s", WALL + .27), lo, hi, 0., WALK, s.wall)

    def _glass(self, F, h, ring=.24):
        """A shallow window laid on a face (no hole in the wall behind it)."""
        q, s = self.q, self.s
        q.arch(F, h, ring, s.trim, n=9, front=.2, reveal=-.03, r=.035, course=.5)
        c = h.curve(8)
        poly = np.vstack([[(h.u - h.half, h.v0)], c, [(h.u + h.half, h.v0)]])
        P = F.at(poly[:, 0], poly[:, 1], s.depth + .035)
        mid = F.at(h.u, (h.v0 + h.spring) / 2, s.depth + .035)
        q.faces(np.array([[mid, P[i], P[(i + 1) % len(P)]] for i in range(len(P))]), s.glass, out=F.w)
        q.cbox(F, h.u - .04, h.u + .04, h.v0, h.crown - .02, s.depth, s.depth + .1, s.trim, .012, skip="bdt")
        if not q.low:
            for k in (1, 2):
                v = h.v0 + (h.spring - h.v0) * k / 2.
                q.cbox(F, h.u - h.half, h.u + h.half, v - .035, v + .035, s.depth, s.depth + .08, s.trim, .012, skip="blr")

    def crest(self, F, u, v, k):
        """The royal arms: a gold shield with a crown over it."""
        q, s = self.q, self.s
        t = np.linspace(0, 1, 9)
        right = [(.62, .55), (.66, .1), (.55, -.3), (.32, -.62), (0, -.85)]
        outline = [(-x, y) for x, y in right[:-1]] + right[::-1]
        outline = [(-.62, .55), (-.66, .1), (-.55, -.3), (-.32, -.62), (0, -.85), (.32, -.62), (.55, -.3), (.66, .1), (.62, .55), (.3, .62), (0, .56), (-.3, .62)]
        for scale, front, mat in ((1., .16, s.gold), (.82, .2, s.field or s.trim)):
            p = np.array(outline) * k * scale + (u, v)
            T = F.at(p[:, 0], p[:, 1], s.depth + front)
            B = F.at(p[:, 0], p[:, 1], 0.)
            mid = F.at(u, v, s.depth + front + .1 * k)
            n = len(p)
            q.faces(np.array([[mid, T[i], T[(i + 1) % n]] for i in range(n)]), mat, out=F.w)
            q.faces(np.array([[B[i], B[(i + 1) % n], T[(i + 1) % n], T[i]] for i in range(n)]), mat, out=np.array([(p[i] + p[(i + 1) % n]) / 2 - (u, v) for i in range(n)]) @ np.stack([F.u, F.v]))
        # the crown
        y = v + .74 * k
        q.cbox(F, u - .5 * k, u + .5 * k, y, y + .16 * k, 0., s.depth + .24 * k, s.gold, .02, skip="b")
        for i, h in ((-2, .36), (-1, .3), (0, .46), (1, .3), (2, .36)):
            x = u + i * .2 * k
            a = [F.at(x - .1 * k, y + .15 * k, s.depth + .2 * k), F.at(x + .1 * k, y + .15 * k, s.depth + .2 * k), F.at(x + (.05 * i) * k, y + (.15 + h) * k, s.depth + .22 * k)]
            b = [p - F.w * .18 * k for p in a]
            q.faces([[a[0], a[1], a[2]]], s.gold, out=F.w)
            q.faces([[a[1], b[1], b[2], a[2]], [b[0], a[0], a[2], b[2]]], s.gold, out=np.array([F.u, -F.u]))
            t = a[2]
            q.ball(t[0], t[1], t[2] - .05, .07 * k, s.gold, n=8)

    def barrier(self, x=3.75, z=24.28):
        """The railing that shuts the royal gate's steps off."""
        q, s = self.q, self.s
        q.balustrade((-x, z), (x, z), 0., s.trim, high=1.0, step=.42, pier=2.5, ball=s.gold, ends=(False, False))

    # ------------------------------------------------------------------------------------------------ the palace behind
    def apron(self):
        """The mini-game's floor (y .4) ends at z 24; the palace's plinths stand up to 60 cm behind it."""
        q, s = self.q, self.s
        mat = s.apron or s.accent
        for x0, x1 in ((-22.3, -GATE - 1.98), (-GATE + 1.98, -2.012), (GATE + 1.98, 22.3)):
            q.box(x0, x1, -.1, .388, 23.9, 24.95, mat, 0., skip="dbf")
        with q.aside(3):
            q.box(2.012, GATE - 1.98, -.1, .388, 23.9, 24.95, mat, 0., skip="dbf")
        # The strip between the two teams' floors lies at the section's own height (y 0) and ends at z 24 too: on to the steps.
        q.panel(facing("up", -.012), -2.05, 2.05, 23.9, 24.95, mat)

    def palace(self, y0=11.0, eave=21.5, ridge=31., half=21., keep=33., spire=17.):
        q, s = self.q, self.s
        z0, z1 = 32.6, 44.                                                     # (all of it before the wall with the sky on it, SKIES)
        F = facing("s", z0)
        course, block = s.course * 1.25, s.block * 1.35
        xs = [-18.4, -15.2, -12., -8.8, 8.8, 12., 15.2, 18.4]
        tall = [Hole(x, .85, 15.3, 18.0) for x in xs]
        self.wall(F, -half, half, y0, eave - .6, tall, course=course, block=block)
        for h in tall:
            q.window(F, h, s.trim, s.glass, ring=.3, front=.14, deep=.4, bars=(1, 3), n=9)
            self._glass(F, Hole(h.u, .42, 19.5, 20.1), ring=.2)
        for x in (-13.6, -10.4, 10.4, 13.6, -16.8, 16.8, -half + .35, half - .35):
            q.cbox(F, x - .32, x + .32, y0, eave - .6, -.1, .22, s.trim, .05, skip="bdt")
        self.string(-half, half, z0, 14.2, out=.22, high=.4, ends=10.)
        for side in (-1, 1):
            G = facing("e" if side > 0 else "w", side * half)
            side_h = [Hole(z, .85, 15.3, 18.0) for z in (35.4, 38.4, 41.4)]
            self.wall(G, z0, z1, 0., eave - .6, side_h, course=course, block=block)
            for h in side_h:
                q.window(G, h, s.trim, s.glass, ring=.3, front=.14, deep=.4, bars=(1, 3), n=9)
        q.panel(facing("n", z1), -half, half, 8., eave - .5, s.wall, cut=8.)
        # the cornice and the balustrade on it
        p = [(0, 0), (.12, .05), (.2, .25), (.42, .42), (.5, .5), (.5, .72), (.1, .78)]
        q.mould([(-half, z1), (-half, z0), (half, z0), (half, z1)], p, s.trim, y=eave - .75, side=1)
        q.hip(-half + .3, half - .3, z0 + .3, z1 - .3, eave, ridge - eave, s.roof, inset=5.6, over=.45, rows=s.tiles + 4, ridge=s.ridge, lip=s.lip * 1.2)
        for x in (-half + 5.5, half - 5.5):
            q.finial(x, ridge - .1, (z0 + z1) / 2, 2.0, s.gold)
        # dormers on the front slope
        for x in (-16.8, -12., 12., 16.8):
            self.dormer(x, z0 + .5, eave + .35)
        self.keep(keep, spire)
        for side in (-1, 1):
            self.tower(side * (half - .3), z0 + 1.2, 1.9, 9.5, eave + 1.4, 7.6, plinth=False, windows=[(270, 15.6, .36, 1.7)], rings=(14.2,), n=10, head=1.9, flare=.45)

    def palace_back(self, y0=3., eave=21.5, half=21., z1=44.02):
        """The palace's other side, seen over the walls of an open course that follows (the royal clock tower's yard): the front's
        windows, stones and cornice, the royal arms in the middle."""
        q, s = self.q, self.s
        F = facing("n", z1)
        xs = [a * x for x in (2.4, 5.6, 8.8, 12., 15.2, 18.4) for a in (-1, 1)]
        tall, low = [Hole(x, .85, 15.3, 18.0) for x in xs], [Hole(x, .8, 8.9, 11.2) for x in xs]
        course, block = s.course * 1.25, s.block * 1.35
        way, over = 6.7, 8.                                             # the passage goes through under it
        for a in (-1, 1):
            u0, u1 = sorted((a * way, a * half))
            q.panel(F, u0, u1, -.2, y0 + .1, s.wall, cut=8.)
            self.wall(F, u0, u1, y0, over, course=course, block=block)
        self.wall(F, -half, half, over, eave - .6, tall + low, course=course, block=block)
        for h in tall + low:
            q.window(F, h, s.trim, s.glass, ring=.3, front=.14, deep=.4, bars=(1, 3) if h.v0 > 14 else (1, 2), n=9)
        for x in [a * x for x in (4., 7.2, 10.4, 13.6, 16.8, half - .35) for a in (-1, 1)]:
            q.cbox(F, x - .32, x + .32, y0 if abs(x) > way else over, eave - .6, -.1, .22, s.trim, .05, skip="bdt")
        for y, out, high in ((14.2, .22, .4), (7.7, .26, .45)):
            p = [(0, 0), (out * .55, high * .12), (out, high * .45), (out, high * .72), (out * .6, high * .95), (0, high)]
            q.mould([(half, z1), (-half, z1)], p, s.trim, y=y, side=1)
        q.mould([(half, z1), (-half, z1)], [(0, 0), (.12, .05), (.2, .25), (.42, .42), (.5, .5), (.5, .72), (.1, .78)], s.trim, y=eave - .75, side=1)
        self.crest(F, 0., 17.3, 1.25)

    def dormer(self, x, z, y, w=1.05, h=2.2):
        """A gabled light standing out of the front roof slope."""
        q, s = self.q, self.s
        F = facing("s", z)
        hole = Hole(x, .5, y + .35, y + h - .75)
        self.wall(F, x - w, x + w, y - .5, y + h, [hole], course=.6, block=.8)
        q.window(F, hole, s.trim, s.glass, ring=.2, front=.12, deep=.2, bars=(1, 2), n=7)
        for a in (-1, 1):
            q.panel(facing("e" if a > 0 else "w", x + a * w), z, z + 3.2, y - .5, y + h, s.wall)
        top = y + h
        apex = top + 1.5
        q.faces([[(x - w - .2, top, z - s.depth), (x + w + .2, top, z - s.depth), (x, apex, z - s.depth)]], s.trim, out=(0, 0, -1))
        for a in (-1, 1):
            q.slope((x + a * (w + .3), top - .12, z - .25), (x + a * (w + .3), top - .12, z + 4.6), (x, apex + .05, z + 4.6), (x, apex + .05, z - .25), s.roof, rows=4, lip=s.lip, under=s.trim)
        q.ridge(np.array([x, apex + .1, z - .28]), np.array([x, apex + .1, z + 4.4]), s.ridge, r=.08)
        q.finial(x, apex + .05, z - .15, .9, s.gold, n=8)

    def keep(self, top=33., spire=17.):
        """The great tower over the middle of the palace: four sides, a corbelled head, a turret on each corner, a tall roof."""
        q, s = self.q, self.s
        h, zc = 4.6, 37.3
        y0 = 13.
        course, block = s.course * 1.25, s.block * 1.35
        for way, at, c in (("s", zc - h, 0.), ("n", zc + h, 0.), ("e", h, zc), ("w", -h, zc)):
            F = facing(way, at)
            holes = [Hole(c - 1.7, .7, 24.2, 27.0), Hole(c + 1.7, .7, 24.2, 27.0)] if way != "n" else []
            self.wall(F, c - h, c + h, y0, top, holes, course=course, block=block)
            for o in holes:
                q.window(F, o, s.trim, s.glass, ring=.28, front=.14, deep=.4, bars=(1, 3), n=9)
            if way != "n":
                # a clock-like rose light over them
                        self.rose(F, c, 30.4, 1.25)
            for a in (-1, 1):
                self.quoins(F, c + a * h, y0, top, -a, course=course, wide=(.8, 1.15))
            q.corbels(F, c - h + .1, c + h - .1, top + .02, s.trim, step=.95, wide=.42, high=.9, out=.7)
        q.box(-h - .75, h + .75, top, top + .42, zc - h - .75, zc + h + .75, s.trim, .06)
        H = h + .6
        p = [(0, 0), (0, 0)]
        for way, at, c in (("s", zc - H, 0.), ("n", zc + H, 0.), ("e", H, zc), ("w", -H, zc)):
            G = facing(way, at)
            self.wall(G, c - H, c + H, top + .42, top + 1.5, course=.54)
            q.merlons(G, c - H, c + H, top + 1.5, s.wall, wide=1.0, gap=.7, high=1.0, thick=.6, cap=s.trim, r=s.r, w1=s.depth)
        q.hip(-h + .5, h - .5, zc - h + .5, zc + h - .5, top + 1.2, spire, s.roof, inset=h - .55, over=.1, rows=s.tiles + 6, ridge=s.ridge, lip=s.lip * 1.2)
        q.finial(0., top + 1.2 + spire - .2, zc, 3.0, s.gold, n=12)
        for a in (-1, 1):
            for b in (-1, 1):
                self.tower(a * (h + .35), zc + b * (h + .35), 1.15, top - 5.2, top + 2.2, 5.4, plinth=False, n=8, head=1.5, flare=.3)
                q.lathe(a * (h + .35), zc + b * (h + .35), [(.05, top - 7.2), (.5, top - 6.6), (1.0, top - 5.7), (1.24, top - 5.3), (1.24, top - 5.1)], s.trim, n=14)

    def rose(self, F, u, v, r):
        """A round window: two rings and eight spokes."""
        q, s = self.q, self.s
        n = 16 if not q.low else 8
        a = np.arange(n + 1) * 2 * math.pi / n
        def ring(r0, r1, f0, mat):
            c = np.stack([np.cos(a), np.sin(a)], -1)
            for i in range(n):
                quad = np.array([c[i] * r0, c[i + 1] * r0, c[i + 1] * r1, c[i] * r1]) + (u, v)
                q._stone(F, quad, f0, 0., mat, .035)
        ring(r, r + .34, .24, s.trim)
        c = F.at(u + np.cos(a) * r * 1.01, v + np.sin(a) * r * 1.01, s.depth + .04)
        mid = F.at(u, v, s.depth + .04)
        q.faces(np.array([[mid, c[i], c[i + 1]] for i in range(n)]), s.glass, out=F.w)
        for i in range(8 if not q.low else 0):
            t = 2 * math.pi * i / 8
            d = np.array([math.cos(t), math.sin(t)])
            m = np.array([-d[1], d[0]]) * .045
            quad = np.array([d * .2 - m, d * r - m, d * r + m, d * .2 + m]) + (u, v)
            q._stone(F, quad, s.depth + .12, 0., s.gold, .01)
        q.stud(F, u, v, s.depth + .06, .26, s.gold)

    # ------------------------------------------------------------------------------------------------ the gallery behind the gates
    def gallery(self, high=7.4):
        """z 30..36 across the court: both teams come out here and go on through the middle, on into the palace."""
        q, s = self.q, self.s
        wall, ceil, foot_ = s.inner or s.wall, s.ceiling or s.wall, s.skirt or s.trim
        S, N = facing("n", 30.02), facing("s", 35.98)
        gates = [Hole(-GATE, HALF, 0., self.spring), Hole(GATE, HALF, 0., self.spring)]
        way = Hole(0., 6.0, 0., 4.7, rise=2.2, shape="round")
        self.wall(S, -22., 22., .55, high, gates, mat=wall)
        self.wall(N, -22., 22., .55, high, [way], mat=wall, pad=.05)
        q.arch(N, way, .6, s.trim, n=17, front=.14, reveal=.5, r=s.r, course=.8, key=.12, key_mat=s.gold)
        for a in (-1, 1):
            self.wall(facing("w" if a > 0 else "e", a * 21.98), 30., 36., .55, high, mat=wall)
            q.box(*sorted((a * 21.9, a * 22.1)), 0., .55, 30., 36., foot_, .05, skip="dbf")
        def foot(F, a, b):
            q.cbox(F, a, b, 0., .55, -.1, .1, foot_, .05, skip="bdlr")
        for a, b in ((-22., -14.6), (-9.4, 9.4), (14.6, 22.)):
            foot(S, a, b)
        for a, b in ((-22., -6.7), (6.7, 22.)):
            foot(N, a, b)
        # piers and beams, bay by bay
        bays_s, bays_n = (-20.6, -15.9, -8.2, -4.1, 0., 4.1, 8.2, 15.9, 20.6), (-20.6, -16.5, -12.4, -8.2, 8.2, 12.4, 16.5, 20.6)
        for F, bays in ((S, bays_s), (N, bays_n)):
            for x in bays:
                q.cbox(F, x - .42, x + .42, 0., high - .55, -.1, .22, s.trim, .05, skip="bdt")
                q.cbox(F, x - .52, x + .52, 0., .7, -.1, .32, s.trim, .05, skip="bd")
                q.cbox(F, x - .52, x + .52, high - .85, high - .5, -.1, .32, s.trim, .05, skip="b")
        # blind arches between them, a lamp bracket on every other pier; the arms in those that look at the teams' doors are a
        # part of their own (gallery_arms): the next course's hang there where one follows
        for F, spots in ((S, (-6.15, -2.05, 2.05, 6.15)), (N, ARMS)):
            for x in spots:
                h = Hole(x, 1.05, 1.1, 3.9)
                q.arch(F, h, .3, s.trim, n=9, front=.16, reveal=-.02, r=.04, course=.7, key=.05, key_mat=s.gold)
                q.cbox(F, x - 1.35, x + 1.35, .9, 1.12, .0, .24, s.trim, .035, skip="b")
                if F is S:
                    self.arms(F, x)
        for F, bays in ((S, (-15.9, -4.1, 4.1, 15.9)), (N, (-16.5, -8.2, 8.2, 16.5))):
            with q.apart("Light_Gallery"):
                for x in bays:
                    self.bracket(F, x, 3.55, .22)
        q.panel(facing("down", high), -22., 22., 30., 36., ceil, cut=3.)
        for x in np.arange(-20.6, 20.7, 4.12):
            q.box(x - .24, x + .24, high - .5, high + .02, 30.0, 36.0, s.wood, .04, skip="tbf")
        for z in (30.25, 33., 35.75):
            q.box(-22., 22., high - .34, high + .02, z - .2, z + .2, s.wood, .04, skip="tlr")
        q.panel(facing("up", high + .3), -22., 22., 29.9, 45., s.trim, cut=8.)
        if s.runner:
            self.runners()

    def runners(self):
        """The carpets from both teams' doors, and the round one they meet in, which is the court's colour outside and the king's
        crown in the middle (the next course's lies in it where one follows)."""
        q, s = self.q, self.s
        up, w, e, y = facing("up", 0.), RUNNER, .16, .010
        c0, c1, near = MIDDLE - w, MIDDLE + w, 2.1                          # they end under the round one's rim
        for a in (-1, 1):
            for x0, x1, z0, z1 in ((GATE - w, GATE + w, 27.9, c1), (near, GATE - w, c0, c1)):
                q.panel(up, *sorted((a * x0, a * x1)), z0, z1, s.runner[0], w=y)
            for x0, x1, z0, z1 in ((near, GATE - w, c0, c0 + e), (near, GATE + w, c1 - e, c1), (GATE + w - e, GATE + w, 27.9, c1 - e), (GATE - w, GATE - w + e, 27.9, c0 + e)):
                q.panel(up, *sorted((a * x0, a * x1)), z0, z1, s.runner[1], w=y + .004)
        for r0, r1, mat, h in ((0., DISC - .02, s.runner[0], .021), (DISC - .15, DISC, s.runner[1], .025), (1.80, 1.88, s.runner[1], .025)):
            ring(q, 0., MIDDLE, r0, r1, h, mat)
        for i in range(12):
            a = 2 * math.pi * (i + .5) / 12
            d, m = np.array([math.sin(a), math.cos(a)]), np.array([math.cos(a), -math.sin(a)])
            c = d * 2.17 + (0., MIDDLE)
            q.faces([[up.at(*(c + p), .025) for p in (d * .15, m * .09, -d * .15, -m * .09)]], s.runner[1], out=(0, 1, 0))
        crown_flat(q, up, 0., MIDDLE - .66, 1.6, .025, s.runner[1])

    def arms(self, F, x):
        """The royal arms on their cloth in a blind arch of the gallery."""
        q, s = self.q, self.s
        h = Hole(x, 1.05, 1.1, 3.9)
        poly = np.vstack([[(x - 1.05, 1.1)], h.curve(9), [(x + 1.05, 1.1)]])
        A, mid = F.at(poly[:, 0], poly[:, 1], s.depth + .03), F.at(x, 2.6, s.depth + .03)
        q.faces(np.array([[mid, A[i], A[(i + 1) % len(A)]] for i in range(len(A))]), s.cloth or s.roof, out=F.w)
        if not q.low:
            self.crest(F, x, 3.0, .82)

    def gallery_arms(self):
        """The arms in the arches one sees coming out of a team's door."""
        for x in ARMS:
            self.arms(facing("s", 35.98), x)

    def way_on(self, high=7.4):
        """The court's side of the passage into the next course: the back of the gallery's arch, the court's walls on to the next
        course's piers, its own pier and beams between them. The opening in the second bay (NICHE) is the next course's."""
        q, s = self.q, self.s
        wall, ceil, foot_ = s.inner or s.wall, s.ceiling or s.wall, s.skirt or s.trim
        B, start = facing("n", 36.5), 36.5
        way = Hole(0., 6.0, 0., 4.7, rise=2.2, shape="round")
        self.wall(B, -6.05, 6.05, 4.5, high, [way], mat=wall, pad=.05)
        q.arch(B, way, .6, s.trim, n=17, front=.14, reveal=.022, jamb=False, r=s.r, course=.8, key=.12, key_mat=s.gold)
        for a in (-1, 1):
            F = facing("w" if a > 0 else "e", a * PLANE)
            # the arch's respond, over the line where its jamb and the wall meet
            q.cbox(F, start - .1, start + .2, 0., 4.72, -.1, .11, s.trim, .03, skip="bd")
            q.cbox(F, start - .14, start + .22, 4.5, 4.78, -.1, .17, s.trim, .035, skip="b")
            q.cbox(F, start - .14, start + .22, 0., .55, -.1, .17, foot_, .035, skip="bd")
            self.wall(F, start, BOARD0 + .1, .55, high, mat=wall)
            self.wall(F, BOARD0 + .1, BOARD1, SILL - .06, high, [NICHE], mat=wall, pad=.05)
            for u0, u1, v0 in ((BOARD0, NICHE.u - NICHE.half - .03, SILL - .06), (NICHE.u + NICHE.half + .03, BOARD1, SILL - .06), (NICHE.u - NICHE.half - .03, NICHE.u + NICHE.half + .03, NICHE.crown + .04)):
                q.panel(F, u0, u1, v0, high, wall, w=-.012)                     # (behind the stones, where one beside the arch is too narrow to lay)
            q.cbox(F, start, BOARD0, 0., .55, -.1, .1, foot_, .05, skip="bdlr")
            # the bay: the arms once more
            x = (start + BOARD0 - .42) / 2 + .03
            h = Hole(x, .74, 1.1, 3.75)
            q.arch(F, h, .28, s.trim, n=9, front=.16, reveal=-.02, r=.04, course=.7, key=.05, key_mat=s.gold)
            q.cbox(F, x - 1.0, x + 1.0, .9, SILL, .0, .24, s.trim, .035, skip="b")
            poly = np.vstack([[(x - .74, 1.1)], h.curve(9), [(x + .74, 1.1)]])
            A, mid = F.at(poly[:, 0], poly[:, 1], s.depth + .03), F.at(x, 2.6, s.depth + .03)
            q.faces(np.array([[mid, A[i], A[(i + 1) % len(A)]] for i in range(len(A))]), s.cloth or s.roof, out=F.w)
            if not q.low:
                self.crest(F, x, 2.85, .6)
            # its last pier
            z = BOARD0
            q.cbox(F, z - .42, z + .42, 0., high - .55, -.1, .22, s.trim, .05, skip="bdt")
            q.cbox(F, z - .52, z + .52, 0., .7, -.1, .32, s.trim, .05, skip="bd")
            q.cbox(F, z - .52, z + .52, high - .85, high - .5, -.1, .32, s.trim, .05, skip="b")
            with q.apart("Light_WayOn"):
                self.bracket(F, z, 3.55, .22)
        q.panel(facing("down", high), -6.1, 6.1, 36.4, BOARD1, ceil, cut=3.)
        for z, w, h in ((36.72, .22, .34), (38.05, .2, .34), (BOARD0, .36, .52), (40.9, .2, .34)):
            q.box(-6.05, 6.05, high - h, high + .02, z - w, z + w, s.wood, .04, skip="tlr")
        # the roof and the walls' outsides keep the sun out: one goes on past the other, or its shadow is open along their edge
        q.panel(facing("up", high + .3), -7., 7., 36., BOARD1 + .2, s.trim, cut=8.)
        for a in (-1, 1):
            q.panel(facing("e" if a > 0 else "w", a * 6.62), 36., BOARD1 + .2, -.1, high + .36, s.trim, cut=8.)

    def bracket(self, F, u, v, w):
        """A wall lamp's iron: a plate, an arm, a cup with an empty candle (the flame is the lamp's, SectionCourtKit.Lamps)."""
        q, s = self.q, self.s
        q.cbox(F, u - .13, u + .13, v - .32, v + .32, w - .02, w + .05, s.iron, .02, skip="b")
        a = np.linspace(0, math.pi * .5, 6)
        q.tube(F.at(np.full(6, u), v - .22 + .3 * (1 - np.cos(a)) - .06, w + .04 + .42 * np.sin(a)), .035, s.iron, n=6)
        p = F.at(u, v + .02, w + .46)
        q.lathe(p[0], p[2], [(.02, -.08), (.09, -.04), (.15, .03), (.17, .1), (.15, .12)], s.gold, y=p[1], n=12)
        q.lathe(p[0], p[2], [(.055, .08), (.055, .32), (.01, .33)], s.candle or s.trim, y=p[1], n=8)

    # ------------------------------------------------------------------------------------------------ all of it
    def build(self, outer=33., niches=((18.5,), (25.6,)), palace=True, corner=True):
        q = self.q
        q.ledges = [0., 7.4, 12.6, 14.6]
        q.part("PF_Gatehouse")
        self.gatehouse()
        self.barrier()
        self.apron()
        for side, name in ((-1, "W"), (1, "E")):
            q.part("PF_Gate" + name)
            self.pavilion(side)
            q.part("PF_Light" + name)
            self.light(side, False)
            q.part("PF_Slot" + name)
            self.light(side, True)
            q.part("PF_Wall" + name)
            lo, hi = sorted((side * (GATE + 3.0), side * 22.6))
            self.curtain(lo, hi, [side * n for n in niches[0]])
            if corner:
                q.part("PF_Corner" + name)
                q.ledges = [self.foot, 0., 7.4]
                lo, hi = sorted((side * 22.6, side * (outer - 2.6)))
                self.curtain(lo, hi, [side * n for n in niches[1]], foot=self.foot)
                self.tower(side * outer, WALL + 2.4, 3.3, self.foot, 15.2, 9.6, windows=[(270 - 25 * side, 5.4, .45, 2.0), (270 - 25 * side, 10.4, .45, 2.0), (270 + 30 * side, 8., .4, 1.7)], rings=(4.4, 9.2), n=14, head=2.4, flare=.65, moss=.45)
                self.dormers(side * outer, WALL + 2.4, 3.3 + .65 - .4, 15.2 + 2.4 + 1.25, 6, 1.3, phase=math.radians(270))
                q.ledges = [0., 7.4, 12.6, 14.6]
        q.part("PF_Gallery")
        q.ledges = [0.]
        self.gallery()
        with q.aside(1191):
            q.part("PF_Arms")
            self.gallery_arms()
            q.part("PF_WayOn")
            self.way_on()
        if palace:
            q.part("PF_Palace")
            q.ledges = [11.9, 14.6]
            self.palace()
            with q.aside(1192):
                q.part("PF_Back_WayOn")
                q.ledges = [8.1, 14.6]
                self.palace_back()
        return q


ARMS = (-18.55, -14.45, -10.3, 10.3, 14.45, 18.55)       # the gallery's arches that look at the teams' doors


def ring(q, x, z, r0, r1, y, mat, n=48):
    """A flat ring (or a disc) on a floor, looking up."""
    a = np.linspace(0, 2 * math.pi, (n if not q.low else n // 2) + 1)
    rows = [np.stack([x + np.sin(a) * r, np.full(len(a), y), z + np.cos(a) * r], -1) for r in (r0, r1)]
    q.grid(np.stack(rows), mat, N=np.broadcast_to((0., 1., 0.), (2, len(a), 3)), uv=np.stack([r[:, (0, 2)] for r in rows]))


def crown_flat(q, F, u, v, k, w, mat):
    """The king's crown as an inlay, k wide: three points and two between them, on a band."""
    quads = [[(-.42, 0.), (.42, 0.), (.42, .13), (-.42, .13)]]
    for x, h, lean in ((-.36, .46, -.1), (-.18, .34, -.03), (0., .56, 0.), (.18, .34, .03), (.36, .46, .1)):
        quads.append([(x - .1, .17), (x + .1, .17), (x + .02 + lean, .17 + h), (x - .02 + lean, .17 + h)])
    q.faces([[F.at(u + x * k, v + y * k, w) for x, y in quad] for quad in quads], mat, out=F.w)
    for x, h, lean in ((-.36, .46, -.1), (0., .56, 0.), (.36, .46, .1)):
        a = np.linspace(0, 2 * math.pi, 9)[:-1]
        c = np.array([x + lean, .17 + h + .04])
        q.faces([[F.at(u + (c[0] + math.cos(t) * .055) * k, v + (c[1] + math.sin(t) * .055) * k, w) for t in a]], mat, out=F.w)


def piece(model, part):
    """A part of a court's model as its layout lists it. Game D hoists its gates out of a slot, the others have a light over
    theirs. The palace casts no shadow of its own (SHADE)."""
    line = {"name": part, "model": model, "part": part, "lod": .3, "cull": .012}
    if part.startswith("PF_Light"):
        line["games"] = "-D"
    if part.startswith("PF_Slot"):
        line["games"] = "D"
    if part.startswith("PF_"):
        line["still"] = True
    return line


def gallery_lamps(light=1.5, reach=11., flame=.3):
    """The flames on the gallery's brackets (bracket's cups), every other one a light; and those on the passage's (way_on)."""
    out = [{"at": [a * (PLANE - .68), 4.0, BOARD0], "range": reach * .8, "light": light * .8, "flame": flame, "passage": 1} for a in (-1, 1)]
    for z, sign, xs in ((30.02, 1, (-15.9, -4.1, 4.1, 15.9)), (35.98, -1, (-16.5, -8.2, 8.2, 16.5))):
        for i, x in enumerate(xs):
            lit = (sign > 0) == (i % 2 == 0)
            out.append({"at": [x, 4.0, round(z + sign * .68, 2)], "range": reach, "light": light if lit else 0., "flame": flame})
    return out
