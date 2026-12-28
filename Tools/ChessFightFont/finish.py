"""The finishing pass every glyph of every script goes through: corners turned round, as a round pen leaves them.

Input and output are skia-pathops paths, y up, outer contours clockwise (TrueType). The letters written with the pen
(draw.line) are round already; this gives the reworked Han, the kana and the drawn marks the same ends.
"""
import math
from dataclasses import dataclass
import pathops
from pathops import Path, PathVerb


@dataclass
class Style:
    soft: float = 52       # how far from an outer corner the turn begins: half a stroke, so an end becomes round
    soft_share: float = .49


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
            k = min(st.soft, st.soft_share * la, st.soft_share * lb)
            if k > 1: trim[i] = k
        _emit(pen, c, trim, st, lens)
    return out


def _emit(pen, c, trim, st, lens=None):
    n = len(c); pieces = []
    for i, s in enumerate(c):
        before, after = trim.get((i - 1) % n), trim.get(i)
        t0 = before / lens[i] if before else 0
        t1 = 1 - after / lens[i] if after else 1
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
            at = s[-1]; c1, c2 = (tuple(q[j] + (corner[j] - q[j]) * .58 for j in (0, 1)) for q in (at, to))
            pen.curveTo(c1, c2, to)
    pen.closePath()


def finish(path, st):
    p = simplify(path)
    p = simplify(corners(p, st))
    return p if all(abs(c.area) >= 200 for c in p.contours) else _sum(c for c in p.contours if abs(c.area) >= 200)


def _sum(cs):
    out = Path(); pen = out.getPen(glyphSet=None)
    for c in cs: c.draw(pen)
    return out
