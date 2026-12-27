# R1178: the door to the upper palace, where every court of the middle sections ends (Docs/PawnRush/SECTION_COURTS.md). One
# door in five halls: two navy leaves with the king's gold crown over them, shut, in the wall between the two teams' doors.
# Behind it the way goes on to the king. A hall hands over its own stone, wood and gold (palace_front.Style) and what stands
# in the wall's two ends; the hall round it (its side walls, ceiling, light) is the section's own file.
#
# The wall stands behind the mini-game's wall body (z 24..30): a dado at the body's face, the wall 40 cm behind it, so that
# nothing a pawn can reach stands out. The teams' doors are the games' own, as in palace_front.
import math

import numpy as np

import court_kit as K
import palace_front as P
from court_kit import Frame, Hole, facing, norm

GATE, HALF = P.GATE, P.HALF
FACE = 24.52                # the wall's plane
DADO = 1.12                 # its foot, out to the body's face
CORNICE, HIGH = 7.55, 1.05  # the beam that runs round the hall, over the columns of the middle
NAVY = "PR_Cor_NavyPaint"


class Style(P.Style):
    navy = NAVY
    column = None           # the columns' stone (none: the trim)
    ring = None             # the doors' arches (none: the trim)
    base = None             # what the columns stand on (none: the columns' stone)
    round_tops = True
    block, course, depth, r, jitter, puff = 1.9, .95, .03, .035, .006, .12


# ----------------------------------------------------------------------------------------------------- parts of a palace room
def column(q, x, z, y0, y1, r, stone, gold=None, flutes=14, foot=True):
    """A column: a base, a fluted shaft that swells a little, a capital of leaves under a square slab."""
    cap = r * 2.1
    if foot:
        q.box(x - r * 1.5, x + r * 1.5, y0, y0 + r * .38, z - r * 1.5, z + r * 1.5, stone, r * .08, skip="d")
        q.lathe(x, z, [(r * 1.42, r * .38), (r * 1.46, r * .5), (r * 1.4, r * .64), (r * 1.16, r * .7), (r * 1.14, r * .8), (r * 1.26, r * .88), (r * 1.22, r * 1.0), (r * 1.05, r * 1.06)], stone, y=y0, n=22)
    a, b = y0 + (r * 1.05 if foot else 0.), y1 - cap
    wave = (lambda t: 1 - .055 * np.clip(np.cos(t * flutes) * 1.6, 0, 1)) if not q.low else None
    q.lathe(x, z, [(r * 1.0, 0), (r * 1.02, (b - a) * .3), (r * .97, (b - a) * .65), (r * .88, b - a)], stone, y=a, n=flutes * 4 if not q.low else 16, wave=wave, crease=80)
    capital(q, x, z, b, r * .88, cap, stone, gold or stone)


def capital(q, x, z, y, r, h, stone, gold):
    q.lathe(x, z, [(r, -.02), (r * 1.14, .02 * h), (r * 1.14, .1 * h), (r * 1.0, .13 * h)], gold, y=y, n=20)
    q.lathe(x, z, [(r * .98, .1 * h), (r * 1.0, .45 * h), (r * 1.18, .72 * h), (r * 1.42, .86 * h)], stone, y=y, n=20)
    rows = ((0., .5, .34, 8), (.5, .8, .42, 8)) if not q.low else ((.5, .75, .4, 8),)
    for turn, top, out, n in rows:
        for i in range(n):
            t = 2 * math.pi * (i + turn) / n
            d = np.array([math.cos(t), 0., math.sin(t)])
            s = np.array([-d[2], 0., d[0]])
            c = np.array([x, y, z])
            w = r * .36
            p = [c + d * r * 1.0 + (0, h * .12, 0), c + d * r * 1.12 + (0, h * top * .6, 0), c + d * (r * (1.18 + out * .7)) + (0, h * top, 0), c + d * (r * (1.2 + out)) + (0, h * (top - .07), 0)]
            ww = [w, w * 1.1, w * .7, w * .12]
            for k in range(3):
                q.faces([[p[k] - s * ww[k], p[k] + s * ww[k], p[k + 1] + s * ww[k + 1], p[k + 1] - s * ww[k + 1]]], gold, out=d + (0, .5 if k > 1 else 0., 0))
            q.faces([[p[2] - s * ww[2], p[2] + s * ww[2], p[3] + s * ww[3], p[3] - s * ww[3]]], gold, out=-d - (0, 1., 0))
    k = r * 1.5
    q.box(x - k, x + k, y + h * .86, y + h, z - k, z + k, stone, h * .05)


def pilaster(q, F, u, v0, v1, half, out, stone, gold=None, sunk=True, foot=True, back=-.1):
    """A flat pier on a wall: foot, a shaft with a sunk panel, a capital."""
    cap, gold = half * 1.35, gold or stone
    a = v0
    if foot:
        q.cbox(F, u - half * 1.25, u + half * 1.25, v0, v0 + half * .55, back, out + half * .25, stone, half * .1, skip="bd")
        q.cbox(F, u - half * 1.12, u + half * 1.12, v0 + half * .53, v0 + half * .8, back, out + half * .12, stone, half * .1, skip="bd")
        a = v0 + half * .78
    b = v1 - cap
    if sunk:
        w = half * .3
        for s in (-1, 1):
            lo, hi = sorted((u + s * half, u + s * (half - w)))
            q.cbox(F, lo, hi, a, b, back, out, stone, .018, skip="bdt")
        q.cbox(F, u - half, u + half, a, a + w, back, out, stone, .018, skip="bd")
        q.cbox(F, u - half, u + half, b - w, b, back, out, stone, .018, skip="bt")
        q.panel(F, u - half + w, u + half - w, a, b, stone, w=out - .05)
    else:
        q.cbox(F, u - half, u + half, a, b, back, out, stone, .03, skip="bdt")
    q.cbox(F, u - half * 1.08, u + half * 1.08, b, b + cap * .14, back, out + .035, gold, .012, skip="b")
    pts = [(half * .98, .14), (half * 1.04, .5), (half * 1.3, .86)]
    for (w0, h0), (w1, h1) in zip(pts, pts[1:]):
        A = [F.at(u - w0, b + cap * h0, out + (w0 - half)), F.at(u + w0, b + cap * h0, out + (w0 - half)), F.at(u + w1, b + cap * h1, out + (w1 - half)), F.at(u - w1, b + cap * h1, out + (w1 - half))]
        q.faces([A], stone, out=F.w - F.v * .3)
        for s in (-1, 1):
            q.faces([[F.at(u + s * w0, b + cap * h0, back), F.at(u + s * w0, b + cap * h0, out + (w0 - half)), F.at(u + s * w1, b + cap * h1, out + (w1 - half)), F.at(u + s * w1, b + cap * h1, back)]], stone, out=s * F.u - F.v * .3)
    if not q.low:
        for i in range(3):
            c = u + (i - 1) * half * .72
            w = half * .32
            p = [(b + cap * .16, out + .02, w), (b + cap * .5, out + .07, w * 1.1), (b + cap * .74, out + .2, w * .8), (b + cap * .66, out + .28, w * .15)]
            for (v0_, o0, w0), (v1_, o1, w1) in zip(p, p[1:]):
                q.faces([[F.at(c - w0, v0_, o0), F.at(c + w0, v0_, o0), F.at(c + w1, v1_, o1), F.at(c - w1, v1_, o1)]], gold, out=F.w + F.v * (.4 if v1_ > v0_ else -.6))
    k = half * 1.38
    q.cbox(F, u - k, u + k, b + cap * .86, v1, back, out + half * .4, stone, .025, skip="b")


ENTABLATURE = [(0, 0), (.03, 0), (.03, .16), (.07, .18), (.07, .34), (.12, .38), (.02, .42), (.02, .78), (.06, .8), (.1, .88), (.3, .94), (.34, 1.0), (.34, 1.08), (.42, 1.16), (.44, 1.24), (0, 1.26)]


def entablature(q, path, y, high, stone, gold=None, side=1, k=1.):
    """The three-part beam over columns: architrave, frieze, cornice (path: its wall line in plan)."""
    p = [(u * k, v * high / 1.26) for u, v in ENTABLATURE]
    q.mould(path, p, stone, y=y, side=side)
    if gold:
        q.mould(path, [(.075 * k, .345 * high / 1.26), (.15 * k, .355 * high / 1.26), (.15 * k, .39 * high / 1.26), (.075 * k, .4 * high / 1.26)], gold, y=y, side=side)


def tracery(q, F, hole, w, mat, r=.05):
    """The bars of a pointed window: three lights under little arches, an eye over them, cross bars."""
    n = 3
    step = 2 * hole.half / n
    spring = hole.spring - step * .4
    for i in range(1, n):
        u = hole.u - hole.half + i * step
        q.tube([F.at(u, hole.v0, w), F.at(u, spring + step * .1, w)], r, mat, n=5)
    for v in np.arange(hole.v0 + (spring - hole.v0) / 4, spring - .1, (spring - hole.v0) / 4):
        q.tube([F.at(hole.u - hole.half, v, w), F.at(hole.u + hole.half, v, w)], r * .7, mat, n=4)
    for i in range(n):
        u = hole.u - hole.half + (i + .5) * step
        a = np.linspace(math.pi, 0, 8 if not q.low else 5)
        q.tube(F.at(u + np.cos(a) * step * .5, spring + np.sin(a) * step * .62, np.full(len(a), w)), r, mat, n=5)
    top, low = hole.crown - .12, spring + step * .66
    a = np.linspace(0, 2 * math.pi, 13 if not q.low else 9)
    q.tube(F.at(hole.u + np.sin(a) * min(step * .42, hole.half * .4), (top + low) / 2 + np.cos(a) * (top - low) / 2, np.full(len(a), w)), r, mat, n=5)


def lights(q, F, hole, w, glass, n=11):
    """A pane that fills an opening, w out of the face."""
    c = hole.curve(n if not q.low else 6)
    poly = np.vstack([[(hole.u - hole.half, hole.v0)], c, [(hole.u + hole.half, hole.v0)]])
    A = F.at(poly[:, 0], poly[:, 1], w)
    mid = F.at(hole.u, (hole.v0 + hole.spring) / 2, w)
    q.faces(np.array([[mid, A[i], A[(i + 1) % len(A)]] for i in range(len(A))]), glass, out=F.w)


def splay(q, F, inner, outer, w0, w1, mat, n=13):
    """The slanting inside of a deep opening from `outer` at w0 to `inner` at w1."""
    n = n if not q.low else 7
    a, b = outer.curve(n), inner.curve(n)
    a = np.vstack([[(outer.u - outer.half, outer.v0)], a, [(outer.u + outer.half, outer.v0)]])
    b = np.vstack([[(inner.u - inner.half, inner.v0)], b, [(inner.u + inner.half, inner.v0)]])
    A, B = F.at(a[:, 0], a[:, 1], w0), F.at(b[:, 0], b[:, 1], w1)
    mid = F.at(outer.u, outer.spring * .5 + outer.v0 * .5, w1)
    for i in range(len(A) - 1):
        q.faces([[A[i], A[i + 1], B[i + 1], B[i]]], mat, out=mid - A[i])
    q.faces([[A[0], A[-1], B[-1], B[0]]], mat, out=F.v)


def vault(q, half, y0, rise, ribs, panels, stone, web, gold, glass=None, silver=None, rib=(.62, .42), purlin=(.4, .3), lit=(), seg=4, tail=0., rosette=True, z_end=None):
    """A barrel over the room along the way (an ellipse, half wide, `rise` high over y0), its ribs at z = ribs, `panels` coffers
    from side to side: gold frames and a flower in each, those named in `lit` a window to the sky."""
    def at(t, d=0.):
        """The curve at t (0 the east springing, 1 the west), d in from it."""
        a = math.pi * t
        n = norm(np.array([math.cos(a) / half, math.sin(a) / rise]))
        return np.array([half * math.cos(a), y0 + rise * math.sin(a)]) - n * d

    def sheet(t0, t1, z0, z1, d, mat, k=None, tint=.5):
        k = k or seg
        ts = np.linspace(t0, t1, (k if not q.low else max(2, k // 2)) + 1)
        p = np.array([at(t, d) for t in ts])
        n = np.array([(at(t, d + .1) - at(t, d)) / .1 for t in ts])
        G = np.stack([np.stack([p[:, 0], p[:, 1], np.full(len(p), z)], -1) for z in (z0, z1)])
        N = np.stack([np.stack([n[:, 0], n[:, 1], np.zeros(len(n))], -1)] * 2)
        run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])
        uv = np.stack([np.stack([run, np.full(len(run), z)], -1) for z in (z0, z1)])
        q.grid(G, mat, N=N, uv=uv, tint=tint)

    def edge(t0, t1, z, d0, d1, mat, way, k=None):
        k = k or seg
        ts = np.linspace(t0, t1, (k if not q.low else max(2, k // 2)) + 1)
        a, b = np.array([at(t, d0) for t in ts]), np.array([at(t, d1) for t in ts])
        G = np.stack([np.stack([p[:, 0], p[:, 1], np.full(len(p), z)], -1) for p in (a, b)])
        q.grid(G, mat, out=(0, 0, way))

    ts = np.linspace(0., 1., panels + 1)
    zs = list(ribs)
    wide, deep = rib
    full = seg * panels
    # the ribs across, with a gold bead at each side of their soffit
    for z in zs:
        sheet(0., 1., z - wide / 2, z + wide / 2, deep, stone, k=full)
        for s in (-1, 1):
            edge(0., 1., z + s * wide / 2, -.06, deep, stone, s, k=full)
            if gold and not q.low:
                a, b = sorted((z + s * (wide / 2 - .05), z + s * (wide / 2 - .13)))
                sheet(0., 1., a, b, deep + .02, gold, k=full)
    w, dp = purlin
    length = math.pi * math.sqrt((half * half + rise * rise) / 2)
    dt = w / length / 2
    ends = [(zs[i] + wide / 2, zs[i + 1] - wide / 2) for i in range(len(zs) - 1)]
    if z_end is not None:
        ends = [(z_end[0], zs[0] - wide / 2)] + ends + [(zs[-1] + wide / 2, z_end[1])]
    for z0, z1 in ends:
        if z1 - z0 < .05:
            continue
        small = z1 - z0 < 1.6
        # every face runs a little way into the next one: two edges of unlike cuts let the sky through
        y0_, y1_, over = z0 - .04, z1 + .04, dt * .3
        for i, t in enumerate(ts[1:-1]):
            sheet(t - dt, t + dt, y0_, y1_, dp, stone, k=1)
            for s in (-1, 1):
                a, b = at(t + s * dt, -.06), at(t + s * dt, dp)
                q.faces([[(a[0], a[1], z0), (a[0], a[1], z1), (b[0], b[1], z1), (b[0], b[1], z0)]], stone, out=np.append(at(t + s * dt * 2) - at(t), 0.))
        for i in range(panels):
            t0, t1 = ts[i] + (dt if i else 0.), ts[i + 1] - (dt if i < panels - 1 else 0.)
            if i in lit and glass and not small:
                sheet(t0 - over, t1 + over, y0_, y1_, 0., glass, k=2)
                n = max(2, int(round((z1 - z0) / 1.0)))
                for k in range(1, n):
                    z = z0 + (z1 - z0) * k / n
                    m = np.array([np.append(at(t, .08), z) for t in np.linspace(t0, t1, 4)])
                    q.tube(m, .045, silver, n=4)
                for f in (1 / 3., 2 / 3.):
                    p = at(t0 + (t1 - t0) * f, .08)
                    q.tube([(p[0], p[1], z0), (p[0], p[1], z1)], .045, silver, n=4)
                continue
            sheet(t0 - over, t1 + over, y0_, y1_, 0., web, tint=.4 + .2 * (i & 1))
            if small or q.low or not gold:
                continue
            m, g = .3, .07
            u = m / length
            sheet(t0 + u, t1 - u, z0 + m, z0 + m + g, .03, gold)
            sheet(t0 + u, t1 - u, z1 - m - g, z1 - m, .03, gold)
            sheet(t0 + u, t0 + u + g / length, z0 + m, z1 - m, .03, gold, k=1)
            sheet(t1 - u - g / length, t1 - u, z0 + m, z1 - m, .03, gold, k=1)
            if rosette:
                p, z = at((t0 + t1) / 2, 0.), (z0 + z1) / 2
                n = (at((t0 + t1) / 2, .1) - p) / .1
                tan = np.array([-n[1], n[0]])
                F = Frame((p[0], p[1], z), (0, 0, 1), (tan[0], tan[1], 0), (n[0], n[1], 0))
                flower(q, F, .26, gold)


def flower(q, F, r, mat, n=8):
    """A flat gold flower on a frame's origin."""
    for i in range(n):
        a = 2 * math.pi * i / n
        d, s = np.array([math.cos(a), math.sin(a)]), np.array([-math.sin(a), math.cos(a)])
        pts = [d * r * .15, d * r * .6 + s * r * .17, d * r, d * r * .6 - s * r * .17]
        q.faces([[F.at(p[0], p[1], .03 + .03 * (k == 2)) for k, p in enumerate(pts)]], mat, out=F.w)
    q.stud(F, 0., 0., .03, r * .2, mat)


def drop(q, p, r, h, mat):
    """A cut crystal: a long eight-sided double cone hanging from p."""
    x, y, z = p
    q.lathe(x, z, [(.004, -h), (r, -h * .55), (r * .5, -h * .22), (.004, 0)], mat, y=y, n=5, crease=5)


def chandelier(q, x, y, z, r, top, gold, crystal, wax, rings=((1., 12, 0.), (.62, 8, .75)), chain=True, high=None):
    """A crystal chandelier: y its lowest drop's tip, r its widest ring, top where its chain ends. Its candles' tips are where
    `chandelier_flames` says."""
    k = r / 1.6
    high = high or 2.6 * k
    c = y + .95 * k
    # the stem
    q.lathe(x, z, [(.02, -.5 * k), (.1 * k, -.42 * k), (.26 * k, -.22 * k), (.3 * k, 0), (.14 * k, .16 * k), (.08 * k, .3 * k), (.16 * k, .5 * k), (.2 * k, .72 * k), (.1 * k, .95 * k), (.07 * k, 1.2 * k),
                   (.15 * k, 1.36 * k), (.15 * k, 1.5 * k), (.06 * k, 1.66 * k), (.05 * k, 1.9 * k)], gold, y=c, n=12, crease=60)
    drop(q, (x, c - .48 * k, z), .11 * k, .46 * k, crystal)
    for f, n, up in rings:
        R, y0 = r * f, c + up * k
        a = np.linspace(0, 2 * math.pi, 25 if not q.low else 13)
        q.tube(np.stack([x + np.cos(a) * R, np.full(len(a), y0), z + np.sin(a) * R], -1), .035 * k, gold, n=5)
        for i in range(n):
            t = 2 * math.pi * i / n
            d = np.array([math.cos(t), 0, math.sin(t)])
            p = np.array([x, y0, z]) + d * R
            if i % 2 == 0 or not q.low:
                s = np.linspace(0, 1, 6 if not q.low else 4)
                arm = np.stack([x + d[0] * (.12 * k + (R - .12 * k) * s), y0 + .34 * k * (1 - s) ** 1.5 - .3 * k * np.sin(s * math.pi) * .8, z + d[2] * (.12 * k + (R - .12 * k) * s)], -1)
                q.tube(arm, .026 * k, gold, n=4)
            q.lathe(p[0], p[2], [(.02, -.02), (.05 * k, 0), (.13 * k, .07 * k), (.14 * k, .1 * k), (.05 * k, .1 * k)], gold, y=p[1], n=8)
            q.lathe(p[0], p[2], [(.045 * k, .09 * k), (.045 * k, .4 * k), (.008, .41 * k)], wax, y=p[1], n=6)
            drop(q, p - (0, .03, 0), .065 * k, .34 * k, crystal)
            if not q.low:
                for j in (1, 2, 3):
                    t2 = t + 2 * math.pi / n * j / 4
                    sag = .1 * k * (1 - abs(j - 2) * .45)
                    drop(q, (x + math.cos(t2) * R, y0 - sag * .4, z + math.sin(t2) * R), .036 * k, .16 * k + sag, crystal)
    # strings of glass from its crown
    if not q.low:
        for i in range(12):
            t = 2 * math.pi * i / 12
            d = np.array([math.cos(t), 0, math.sin(t)])
            for j in range(1, 7):
                s = j / 7.
                R = .14 * k + (r * rings[-1][0] - .14 * k) * s ** 1.6
                h = 1.5 * k - (1.5 - rings[-1][2]) * k * (1 - (1 - s) ** 1.7)
                q.lathe(x + d[0] * R, z + d[2] * R, [(.004, -.07 * k), (.045 * k, 0), (.004, .07 * k)], crystal, y=c + h, n=5, crease=5)
    if chain:
        q.tube([(x, c + 1.85 * k, z), (x, top, z)], .035, gold, n=6)
        q.lathe(x, z, [(.04, -.3), (.18, -.2), (.34, -.06), (.36, 0)], gold, y=top, n=12)


def chandelier_flames(x, y, z, r, rings=((1., 12, 0.), (.62, 8, .75)), light=2.2, reach=17., flame=.26, color=(1., .84, .62)):
    """Its lamps for the layout: one light in its middle, a flame on each candle."""
    k = r / 1.6
    c = y + .95 * k
    out = [{"at": [x, round(c + .1, 2), z], "range": reach, "light": light, "flame": 0., "color": list(color)}]
    for f, n, up in rings:
        for i in range(n):
            t = 2 * math.pi * i / n
            out.append({"at": [round(x + math.cos(t) * r * f, 3), round(c + up * k + .41 * k + flame * .42, 3), round(z + math.sin(t) * r * f, 3)], "range": 0., "light": 0., "flame": flame})
    return out


def sconce(q, F, u, v, w, gold, wax, k=1., arms=2):
    """A gilt wall light: a leaf plate, two curling arms, a candle on each. Its flames: sconce_flames."""
    q.cbox(F, u - .1 * k, u + .1 * k, v - .34 * k, v + .3 * k, w - .02, w + .05, gold, .025, skip="b")
    q.stud(F, u, v + .36 * k, w + .01, .1 * k, gold)
    q.stud(F, u, v - .02 * k, w + .05, .085 * k, gold)
    for s in ((-1, 1) if arms == 2 else (0,)):
        t = np.linspace(0, 1, 7 if not q.low else 4)
        q.tube(F.at(u + s * .3 * k * t, v - .06 * k - .2 * k * np.sin(t * math.pi), w + .04 + .34 * k * np.sin(t * math.pi / 2)), .026 * k, gold, n=5)
        p = F.at(u + s * .3 * k, v - .06 * k, w + .04 + .34 * k)
        q.lathe(p[0], p[2], [(.02, -.02), (.05 * k, 0), (.13 * k, .06 * k), (.14 * k, .1 * k), (.05 * k, .1 * k)], gold, y=p[1], n=10)
        q.lathe(p[0], p[2], [(.045 * k, .09 * k), (.045 * k, .36 * k), (.008, .37 * k)], wax, y=p[1], n=6)


def sconce_flames(F, u, v, w, k=1., arms=2, light=1.1, reach=9., flame=.24):
    out = []
    for i, s in enumerate((-1, 1) if arms == 2 else (0,)):
        p = F.at(u + s * .3 * k, v - .06 * k + .37 * k + flame * .42, w + .04 + .34 * k)
        out.append({"at": [round(float(c), 3) for c in p], "range": reach, "light": light if i == 0 else 0., "flame": flame})
    return out


# ----------------------------------------------------------------------------------------------------- the wall with the three doors
class Upper(P.Front):
    spring = 2.9

    def __init__(self, kit, style, top=9.6):
        P.Front.__init__(self, kit, style)
        self.top = top              # where the wall ends
        self.F = facing("s", FACE)
        self.reach = 4.4            # the team doors' wall, from the door's middle out to the hall's corner
        self.beam = True            # the cornice goes on over the teams' doors to the hall's corners

    def navy_leaves(self, F, hole, w):
        """The two leaves: navy panels in gold, studs, great rings, a gold sun over the transom."""
        q, s = self.q, self.s
        lights(q, F, hole, w, s.navy, n=17)
        c = hole.curve(19 if not q.low else 9) - (hole.u, hole.spring)
        k = (hole.half - .13) / hole.half
        rim = np.vstack([[(-hole.half * k, hole.v0 - hole.spring)], c * k, [(hole.half * k, hole.v0 - hole.spring)]]) + (hole.u, hole.spring)
        q.tube(F.at(rim[:, 0], rim[:, 1], w + .04), .075, s.gold, n=6)
        t = hole.spring
        q.cbox(F, hole.u - hole.half, hole.u + hole.half, t - .16, t + .16, w - .05, w + .16, s.gold, .035, skip="blr")
        q.cbox(F, hole.u - .11, hole.u + .11, hole.v0, t, w - .05, w + .13, s.gold, .03, skip="bd")
        # the sun
        q.cbox(F, hole.u - .62, hole.u + .62, t + .1, t + .3, w - .05, w + .2, s.gold, .03, skip="b")
        for i in range(9):
            a = math.pi * (i + .5) / 9
            d = np.array([math.cos(a), math.sin(a)])
            r1 = hole.half * k * .93
            m = np.array([-d[1], d[0]]) * .055
            quad = np.array([d * .62 - m, d * r1 - m * 1.9, d * r1 + m * 1.9, d * .62 + m]) * (1., hole.rise / hole.half) + (hole.u, t)
            q._stone(F, quad, w + .1, w, s.gold, .012)
        a = np.linspace(0, math.pi, 13 if not q.low else 7)
        half = np.stack([np.cos(a) * .6, np.sin(a) * .6], -1) + (hole.u, t + .06)
        T, B = F.at(half[:, 0], half[:, 1], w + .16), F.at(half[:, 0], half[:, 1], w)
        mid = F.at(hole.u, t + .24, w + .24)
        q.faces(np.array([[mid, T[i], T[i + 1]] for i in range(len(T) - 1)]), s.gold, out=F.w)
        q.grid(np.stack([B, T]), s.gold, N=np.stack([norm(np.cos(a)[:, None] * F.u + np.sin(a)[:, None] * F.v)] * 2))
        # each leaf's three panels
        for side in (-1, 1):
            lo, hi = sorted((hole.u + side * .24, hole.u + side * (hole.half - .34)))
            rows = np.array([hole.v0 + .28, hole.v0 + .28 + (t - hole.v0) * .26, hole.v0 + .28 + (t - hole.v0) * .74, t - .3])
            for i in range(3):
                a, b = rows[i] + (.09 if i else 0.), rows[i + 1] - (.09 if i < 2 else 0.)
                q.cbox(F, lo + .12, hi - .12, a + .12, b - .12, w, w + .06, s.navy, .05, skip="b")
                for u0, u1, v0, v1 in ((lo, hi, a, a + .07), (lo, hi, b - .07, b), (lo, lo + .07, a, b), (hi - .07, hi, a, b)):
                    q.cbox(F, u0, u1, v0, v1, w - .02, w + .085, s.gold, .018, skip="b")
                if i == 1:
                    G = Frame(F.at((lo + hi) / 2, (a + b) / 2, w + .06), F.u, F.v, F.w)
                    flower(q, G, min(hi - lo, b - a) * .3, s.gold, n=8)
            u = hole.u + side * .42
            v = hole.v0 + 1.35
            if not q.low:
                a = np.linspace(0, 2 * math.pi, 15)
                q.tube(F.at(u + np.cos(a) * .2, v - .2 + np.sin(a) * .2, np.full(15, w + .14)), .032, s.gold, n=6)
            q.stud(F, u, v, w + .1, .1, s.gold)

    def crown(self, F, u, v, k, w=0.):
        """The king's crown, a metre high at k = 1: a jewelled band, five leaves, two bows under an orb."""
        q, s = self.q, self.s
        D = lambda a, r: (math.sin(a) * r, math.cos(a) * r)
        n = 13 if not q.low else 7
        a = np.linspace(-math.pi / 2, math.pi / 2, n)
        def band(r0, y0, r1, y1, mat):
            A = np.array([F.at(u + math.sin(t) * r0 * k, v + y0 * k, w + math.cos(t) * r0 * k * .6) for t in a])
            B = np.array([F.at(u + math.sin(t) * r1 * k, v + y1 * k, w + math.cos(t) * r1 * k * .6) for t in a])
            N = np.array([math.sin(t) * F.u + math.cos(t) * F.w for t in a])
            q.grid(np.stack([A, B]), mat, N=np.stack([N, N]))
        band(.52, 0., .56, .05, s.gold); band(.56, .05, .56, .2, s.gold); band(.56, .2, .52, .25, s.gold)
        band(.5, .24, .47, .36, s.navy)
        for i in range(5):
            t = (i - 2) * math.pi / 5.2
            c = F.at(u + math.sin(t) * .53 * k, v, w + math.cos(t) * .53 * k * .6)
            nrm = norm(math.sin(t) * F.u + math.cos(t) * F.w)
            side = norm(math.cos(t) * F.u - math.sin(t) * F.w)
            h = (.62, .5, .74, .5, .62)[i]
            pts = [(-.11, .22), (.11, .22), (.15, .22 + h * .35), (.05, .22 + h * .55), (.09, .22 + h * .72), (0, .22 + h), (-.09, .22 + h * .72), (-.05, .22 + h * .55), (-.15, .22 + h * .35)]
            P_ = [c + side * p * k + F.v * y * k + nrm * (.02 + .1 * max(0., y - .4)) * k for p, y in pts]
            mid = c + F.v * (.22 + h * .4) * k + nrm * .09 * k
            q.faces(np.array([[mid, P_[j], P_[(j + 1) % 9]] for j in range(9)]), s.gold, out=nrm)
            q.faces(np.array([[mid - nrm * .12 * k, P_[j], P_[(j + 1) % 9]] for j in range(9)]), s.gold, out=-nrm)
            t_ = P_[5]
            q.ball(t_[0], t_[1] + .05 * k, t_[2], .06 * k, s.gold, n=8)
            q.stud(Frame(c, side, F.v, nrm), 0., .125 * k, .03 * k, .055 * k, s.navy if i % 2 else s.gold)
        for t in (-1, 1):
            b = np.linspace(0, math.pi / 2, 7)
            q.tube(F.at(u + t * np.cos(b) * .44 * k, v + (.36 + np.sin(b) * .62) * k, np.full(7, w + .1 * k)), .05 * k, s.gold, n=6)
        top = F.at(u, v + 1.02 * k, w + .1 * k)
        q.ball(top[0], top[1] + .07 * k, top[2], .11 * k, s.gold, n=12)
        q.cbox(F, u - .03 * k, u + .03 * k, v + 1.18 * k, v + 1.42 * k, w + .07 * k, w + .13 * k, s.gold, .01)
        q.cbox(F, u - .09 * k, u + .09 * k, v + 1.27 * k, v + 1.33 * k, w + .07 * k, w + .13 * k, s.gold, .01)

    def rays(self, F, u, v, r0, r1, w, mat, n=19, arc=(0., 180.)):
        """A sun of gold blades behind something."""
        q = self.q
        for i in range(n):
            a = math.radians(arc[0] + (arc[1] - arc[0]) * (i + .5) / n)
            d, m = np.array([math.cos(a), math.sin(a)]), np.array([-math.sin(a), math.cos(a)])
            e = r1 if i % 2 == 0 else r1 * .8
            h = math.radians((arc[1] - arc[0]) / n) * .36
            p = [d * r0 - m * r0 * h, d * e, d * r0 + m * r0 * h]
            q.faces([[F.at(u + p[0][0], v + p[0][1], w), F.at(u + p[1][0], v + p[1][1], w), F.at(u + d[0] * r0, v + d[1] * r0, w + .07)],
                     [F.at(u + p[1][0], v + p[1][1], w), F.at(u + p[2][0], v + p[2][1], w), F.at(u + d[0] * r0, v + d[1] * r0, w + .07)]], mat, out=F.w)

    def dado(self, x0, x1, F=None, mat=None, cap=None, high=DADO):
        """The wall's foot, out to the body's face: a plinth, sunk panels, a moulded top."""
        q, s = self.q, self.s
        F = F or facing("s", 24.06)
        mat, cap = mat or s.plinth, cap or s.band
        q.cbox(F, x0, x1, -.1, .2, -.3, .06, mat, .04, skip="bdlr")
        q.cbox(F, x0, x1, .18, high - .1, -.3, 0., mat, .02, skip="bdlr")
        n = max(1, int(round((x1 - x0) / 1.5)))
        for i in range(n if x1 - x0 > .7 else 0):
            a, b = x0 + (x1 - x0) * i / n + .16, x0 + (x1 - x0) * (i + 1) / n - .16
            for u0, u1, v0, v1 in ((a, b, .3, .35), (a, b, high - .27, high - .22), (a, a + .05, .3, high - .22), (b - .05, b, .3, high - .22)):
                q.cbox(F, u0, u1, v0, v1, -.02, .03, cap, .012, skip="b")
        q.cbox(F, x0, x1, high - .12, high, -.5, .08, cap, .035, skip="blr")

    def royal(self, holed=None):
        """The middle: the shut navy door between two pairs of columns, the crown in a gold sun over it."""
        q, s = self.q, self.s
        F = self.F
        W = 7.6
        hole = Hole(0., 2.75, 0., 4.3)
        self.wall(F, -W, W, 0., self.top, [hole] + (holed or []))
        q.arch(F, hole, .62, s.ring or s.trim, n=15, front=.2, reveal=1.2, r=.04, course=1.4, key=.18, key_mat=s.gold)
        outer = hole.grown(.64)
        outer.v0 = hole.spring
        q.arch(F, outer, .14, s.gold, n=19, front=.17, reveal=0., jamb=False, r=.02)
        self.navy_leaves(facing("s", FACE + 1.15), hole, 0.)
        stone, base = s.column or s.trim, s.base or s.column or s.trim
        y0, y1 = 1.25, CORNICE
        for a in (-1, 1):
            for x in (4.35, 6.35):
                q.box(a * x - .6, a * x + .6, 0., .3, 24.06, 25.2, base, .05, skip="df")
                q.box(a * x - .52, a * x + .52, .28, y0 - .16, 24.12, 25.1, base, .03, skip="dtf")
                q.box(a * x - .62, a * x + .62, y0 - .18, y0, 24.04, 25.2, base, .05, skip="f")
                q.cbox(facing("s", 24.12), a * x - .36, a * x + .36, .42, y0 - .3, 0., .02, s.gold, .015, skip="b")
                q.cbox(facing("s", 24.12), a * x - .31, a * x + .31, .47, y0 - .35, 0., .03, base, .015, skip="b")
                column(q, a * x, 24.62, y0, y1, .43, stone, s.gold)
            # the beam breaks forward over each pair
            lo, hi = sorted((a * 3.7, a * 7.0))
            entablature(q, [(lo, FACE), (lo, 24.14), (hi, 24.14), (hi, FACE)], y1, HIGH, s.trim, s.gold)
            q.panel(facing("down", y1), lo, hi, 24.1, FACE, s.trim)
            q.panel(facing("up", y1 + 1.0), lo, hi, 24.0, FACE + .1, s.trim)
            q.lathe(a * 5.35, 24.35, [(.42, 0), (.42, .12), (.2, .2), (.16, .34), (.42, .66), (.56, .98), (.5, 1.1), (.3, 1.14), (.34, 1.24), (.1, 1.36), (.12, 1.5), (.02, 1.6)], s.gold, y=y1 + 1.03, n=16)
        entablature(q, [(-3.7, FACE), (3.7, FACE)], y1, HIGH, s.trim, s.gold)
        self.over(F, y1 + 1.2)
        q.panel(facing("up", -.012), -7.1, 7.1, 23.7, 25.9, s.trim)
        # a gilt rail between the columns' feet keeps the steps
        self.rail(-3.7, 3.7, 24.2)

    def over(self, F, v):
        """Over the royal door: the crown in its sun."""
        self.rays(F, 0., v + .3, .9, 3.0, .06, self.s.gold, n=21)
        self.crown(F, 0., v, 1.75, w=.1)

    def rail(self, x0, x1, z, high=.98):
        q, s = self.q, self.s
        q.box(x0, x1, 0., .14, z - .12, z + .12, s.trim, .03, skip="dlr")
        q.box(x0, x1, high - .1, high, z - .09, z + .09, s.gold, .035, skip="lr")
        n = int((x1 - x0) / .34)
        for i in range(n):
            x = x0 + (x1 - x0) * (i + .5) / n
            q.lathe(x, z, [(.05, 0), (.03, .08), (.05, .22), (.062, .34), (.03, .52), (.024, .62), (.05, .72), (.05, .76)], s.gold, y=.13, n=7 if not q.low else 5, crease=60)

    def door(self, side):
        """A team's door: an arch between two pilasters under a beam, the hooks the games' boards hang on, the way behind."""
        q, s = self.q, self.s
        F, c = self.F, GATE * side
        hole = Hole(c, HALF, 0., self.spring)
        lo, hi = sorted((c - side * 4.4, c + side * self.reach))
        self.wall(F, lo, hi, 0., self.top, [hole])
        q.arch(F, hole, .52, s.ring or s.trim, n=13, front=.16, reveal=2.08, r=.04, course=1.1, key=.14, key_mat=s.gold)
        outer = hole.grown(.54)
        outer.v0 = self.spring
        q.arch(F, outer, .11, s.gold, n=15, front=.13, reveal=0., jamb=False, r=.018)
        for a in (-1, 1):
            self.pier(F, c + a * 3.35, DADO)
        entablature(q, [(c - 3.95, FACE), (c - 3.95, FACE - .3), (c + 3.95, FACE - .3), (c + 3.95, FACE)], 6.5, .72, s.trim, s.gold, k=.8)
        q.panel(facing("down", 6.5), c - 3.95, c + 3.95, FACE - .3, FACE, s.trim)
        q.panel(facing("up", 7.2), c - 3.95, c + 3.95, FACE - .4, FACE, s.trim)
        # what the games' progress bar and exit board hang on
        for a in (-1, 1):
            for y, u in ((6.2, 1.75), (5.55, 1.35)):
                q.box(c + a * u - .04, c + a * u + .04, y - .04, y + .04, 23.42, FACE, s.gold, .012, skip="f")
                q.stud(F, c + a * u, y, .02, .11, s.gold)
        self.passage(side)

    def pier(self, F, u, v0):
        pilaster(self.q, F, u, v0, 6.5, .42, .26, self.s.trim, self.s.gold)

    def passage(self, side):
        """palace_front's, its inside faces in this hall's stone."""
        P.Front.passage(self, side)

    def feet(self):
        """The dado between the openings and the columns."""
        for a, b in ((7.05, 9.44), (14.56, 22.)):
            for side in (-1, 1):
                lo, hi = sorted((side * a, side * b))
                self.dado(lo, hi)

    def build(self, ends=None, gallery=True):
        """ends(self, side, lo, hi): the wall from the teams' doors to the hall's corners."""
        q = self.q
        q.ledges = [0.]
        q.part("UG_Royal")
        self.royal()
        for side, name in ((-1, "W"), (1, "E")):
            q.part("UG_Door" + name)
            self.door(side)
            q.part("UG_End" + name)
            lo, hi = sorted((side * (GATE + self.reach), side * 22.6))
            (ends or Upper.end)(self, side, lo, hi)
        q.part("UG_Feet")
        self.feet()
        for side in (-1, 1):
            # the strip between the games' floors and the wall: seen past the doors' jambs
            q.panel(facing("up", -.02), *sorted((side * 5.9, side * 22.6)), 23.7, 25., self.s.plinth)
        if self.beam:
            for side in (-1, 1):
                lo, hi = sorted((side * 7.0, side * 22.6))
                z = FACE - max(.025, self.s.depth + self.s.jitter)     # its foot and frieze in front of the wall's stones
                entablature(q, [(lo, z), (hi, z)], CORNICE, HIGH, self.s.trim, self.s.gold)
        if gallery:
            q.part("UG_Gallery")
            self.gallery()
            with q.aside(1191):
                q.part("UG_Arms")
                self.gallery_arms()
                q.part("UG_WayOn")
                self.way_on()
        return q

    def end(self, side, lo, hi):
        self.wall(self.F, lo, hi, 0., self.top)
