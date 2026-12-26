"""The finishing pass every glyph of every script goes through: plinth feet, one blade cut, soft corners.

Input and output are skia-pathops paths, y up, outer contours clockwise (TrueType). What makes the scripts one
family is here, not in the drawings: a Hangul, a Cyrillic and a Han stem get the same foot and the same cut.
"""
import math
from dataclasses import dataclass
import pathops
from pathops import Path, PathVerb


@dataclass
class Style:
    cut: float = 60        # the blade cut across an upper left corner (sword)
    cut_share: float = .38 # never more than this share of an edge
    soft: float = 17       # rounding of every other outer corner (turned wood)
    soft_share: float = .30
    foot: float = .15     # how far a stem's foot steps out, in stem widths (Staunton base)
    foot_max: float = 28
    foot_high: float = .52
    foot_base: float = .17
    stem_min: float = 62
    stem_max: float = 220
    gap: float = 30        # white a foot must leave to its neighbour


def simplify(path):
    p = Path(path)
    p.simplify(fix_winding=True, keep_starting_points=False, clockwise=True)
    return p


def contours(path):
    out, cur, start, at = [], None, None, None
    for verb, pts in path:
        if verb == PathVerb.MOVE:
            cur, start, at = [], pts[0], pts[0]
        elif verb == PathVerb.CLOSE:
            if at != start: cur.append((at, start))
            if cur: out.append(cur)
            cur = None
        else:
            if verb == PathVerb.CONIC: raise ValueError("conic")
            if pts[-1] != at or len(pts) > 1:
                cur.append((at,) + tuple(pts))
            at = pts[-1]
    return out


def _len(s):
    if len(s) == 2: return math.dist(s[0], s[1])
    n, prev, total = 8, s[0], 0
    for i in range(1, n + 1):
        q = _at(s, i / n); total += math.dist(prev, q); prev = q
    return total


def _at(s, t):
    pts = list(s)
    while len(pts) > 1:
        pts = [(a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t) for a, b in zip(pts, pts[1:])]
    return pts[0]


def _split(s, t):
    left, right, pts = [], [], list(s)
    while True:
        left.append(pts[0]); right.append(pts[-1])
        if len(pts) == 1: break
        pts = [(a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t) for a, b in zip(pts, pts[1:])]
    return tuple(left), tuple(reversed(right))


def _dir(a, b):
    d = math.dist(a, b) or 1
    return ((b[0] - a[0]) / d, (b[1] - a[1]) / d)


def _out(s):
    for q in s[1:]:
        if math.dist(s[0], q) > .5: return _dir(s[0], q)
    return _dir(s[0], s[-1])


def _in(s):
    for q in reversed(s[:-1]):
        if math.dist(q, s[-1]) > .5: return _dir(q, s[-1])
    return _dir(s[0], s[-1])


def _clean(c):
    """Joins straight runs and drops specks, so a corner sees its whole edge."""
    c = [s for s in c if _len(s) > 1.2] or c
    # close the holes the specks left
    c = [((c[i - 1][-1],) + s[1:]) for i, s in enumerate(c)]
    i = 0
    while i < len(c) and len(c) > 3:
        a, b = c[i - 1], c[i]
        if len(a) == 2 and len(b) == 2:
            u, v = _dir(*a), _dir(*b)
            if u[0] * v[0] + u[1] * v[1] > .9995:
                c[i] = (a[0], b[1]); del c[i - 1]; i = max(0, i - 1); continue
        i += 1
    return c


def feet(path, st):
    """A small stepped base under every free standing stem, like the foot of a chess piece."""
    cs = [_clean(c) for c in contours(path)]
    edges = []
    for c in cs:
        for s in c:
            if len(s) == 2: edges.append(s)
            else:
                q = [_at(s, k / 4) for k in range(5)]
                edges += list(zip(q, q[1:]))
    boxes = [(min(a[0], b[0]), min(a[1], b[1]), max(a[0], b[0]), max(a[1], b[1])) for a, b in edges]

    def ink(x0, y0, x1, y1):
        return any(b[0] < x1 and b[2] > x0 and b[1] < y1 and b[3] > y0 for b in boxes)

    add = []
    for c in cs:
        n = len(c)
        for i, s in enumerate(c):
            if len(s) != 2: continue
            w = _len(s)
            if not st.stem_min <= w <= st.stem_max: continue
            d = _dir(*s)
            if d[0] > -.993: continue
            a, b = c[i - 1], c[(i + 1) % n]
            if len(a) != 2 or len(b) != 2: continue
            u, v = _dir(*a), _dir(*b)
            if u[1] > -.985 or v[1] < .985 or min(_len(a), _len(b)) < w * .75: continue
            f = min(st.foot_max, w * st.foot)
            xr, xl, y = s[0][0], s[1][0], min(s[0][1], s[1][1])
            hi, lo = w * st.foot_high, w * st.foot_base
            if ink(xl + 4, y + 3, xr - 4, y + w): continue     # a small letter's own base, not a stem
            right = not ink(xr + 2, y - 8, xr + f + st.gap, y + hi)
            left = not ink(xl - f - st.gap, y - 8, xl - 2, y + hi)
            if not (right or left): continue
            fr, fl = (f if right else 0), (f if left else 0)
            p = Path(); pen = p.getPen(glyphSet=None)
            pen.moveTo((xl, y + hi)); pen.lineTo((xr, y + hi))
            if fr: pen.qCurveTo((xr, y + lo + (hi - lo) * .25), (xr + fr, y + lo)); pen.lineTo((xr + fr, y))
            else: pen.lineTo((xr, y))
            if fl: pen.lineTo((xl - fl, y)); pen.lineTo((xl - fl, y + lo)); pen.qCurveTo((xl, y + lo + (hi - lo) * .25), (xl, y + hi))
            else: pen.lineTo((xl, y))
            pen.closePath(); add.append(p)
    if not add: return path
    res = path
    for p in add: res = pathops.op(res, p, pathops.PathOp.UNION, fix_winding=True)
    return simplify(res)


def corners(path, st):
    out = Path(); pen = out.getPen(glyphSet=None)
    for c in contours(path):
        c = _clean(c); n = len(c)
        if n < 2:
            _emit(pen, c, {}, st); continue
        lens = [_len(s) for s in c]
        trim = {}
        for i in range(n):
            a, b = c[i], c[(i + 1) % n]
            u, v = _in(a), _out(b)
            cross, dot = u[0] * v[1] - u[1] * v[0], u[0] * v[0] + u[1] * v[1]
            turn = math.degrees(math.atan2(-cross, dot))   # clockwise contour: a right turn is an outer corner
            if turn < 32: continue
            la, lb = lens[i], lens[(i + 1) % n]
            face = math.degrees(math.atan2(u[1] - v[1], u[0] - v[0])) % 360
            if 55 <= turn <= 125 and 112 <= face <= 160:
                k = min(st.cut, st.cut_share * la, st.cut_share * lb); kind = 'cut'
            else:
                k = min(st.soft, st.soft_share * la, st.soft_share * lb); kind = 'soft'
            if k > 1: trim[i] = (k, kind)
        _emit(pen, c, trim, st, lens)
    return out


def _emit(pen, c, trim, st, lens=None):
    n = len(c); pieces = []
    for i, s in enumerate(c):
        before, after = trim.get((i - 1) % n), trim.get(i)
        t0 = before[0] / lens[i] if before else 0
        t1 = 1 - after[0] / lens[i] if after else 1
        if t1 < 1: s = _split(s, t1)[0]
        if t0 > 0: s = _split(s, t0 / t1)[1]
        pieces.append((s, c[i][-1], after))
    pen.moveTo(pieces[0][0][0])
    for i, (s, corner, after) in enumerate(pieces):
        if len(s) == 2: pen.lineTo(s[1])
        elif len(s) == 3: pen.qCurveTo(*s[1:])
        else: pen.curveTo(*s[1:])
        if after:
            to = pieces[(i + 1) % n][0][0]
            if after[1] == 'cut': pen.lineTo(to)
            else: pen.qCurveTo(corner, to)
    pen.closePath()


def finish(path, st):
    p = simplify(path)
    p = simplify(corners(feet(p, st), st))
    return p if all(abs(c.area) >= 200 for c in p.contours) else _sum(c for c in p.contours if abs(c.area) >= 200)


def _sum(cs):
    out = Path(); pen = out.getPen(glyphSet=None)
    for c in cs: c.draw(pen)
    return out
