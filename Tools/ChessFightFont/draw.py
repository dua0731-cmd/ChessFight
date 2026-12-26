"""Small drawing kit: shapes as pathops paths, y up."""
import math
import pathops
from pathops import Path, PathOp, LineCap, LineJoin
K = .60   # a little squarer than a circle (.5523)


def poly(*pts):
    p = Path(); n = p.getPen(glyphSet=None)
    n.moveTo(pts[0])
    for q in pts[1:]: n.lineTo(q)
    n.closePath(); return p


def rect(x0, y0, x1, y1): return poly((x0, y0), (x0, y1), (x1, y1), (x1, y0))


def rr(x0, y0, x1, y1, rx, ry=None, k=K, only=None):
    """Rounded rectangle; only = which corners are round ('tl tr br bl')."""
    ry = rx if ry is None else ry
    rx, ry = max(0, min(rx, (x1 - x0) / 2)), max(0, min(ry, (y1 - y0) / 2))
    on = lambda c: only is None or c in only.split()
    p = Path(); n = p.getPen(glyphSet=None)
    n.moveTo((x0, (y0 + y1) / 2))
    def corner(c, a, mid, b):
        if on(c) and rx > 1 and ry > 1:
            n.lineTo(a)
            n.curveTo((a[0] + (mid[0] - a[0]) * k, a[1] + (mid[1] - a[1]) * k), (b[0] + (mid[0] - b[0]) * k, b[1] + (mid[1] - b[1]) * k), b)
        else: n.lineTo(mid)
    corner('tl', (x0, y1 - ry), (x0, y1), (x0 + rx, y1))
    corner('tr', (x1 - rx, y1), (x1, y1), (x1, y1 - ry))
    corner('br', (x1, y0 + ry), (x1, y0), (x1 - rx, y0))
    corner('bl', (x0 + rx, y0), (x0, y0), (x0, y0 + ry))
    n.closePath(); return p


def U(*ps):
    out = None
    for p in ps:
        if p is None: continue
        if isinstance(p, (list, tuple)): p = U(*p)
        out = p if out is None else pathops.op(out, p, PathOp.UNION, fix_winding=True)
    return out


def D(a, *bs):
    for b in bs: a = pathops.op(a, b, PathOp.DIFFERENCE, fix_winding=True)
    return a


def I(a, b): return pathops.op(a, b, PathOp.INTERSECTION, fix_winding=True)


def ring(x0, y0, x1, y1, v, h, r=.5, ry=None, only=None):
    """A bowl: v = side weight, h = top and bottom weight, r = outer corner as a share of the width/height."""
    w, t = x1 - x0, y1 - y0
    RX, RY = w * r, t * (r if ry is None else ry)
    return D(rr(x0, y0, x1, y1, RX, RY, only=only), rr(x0 + v, y0 + h, x1 - v, y1 - h, RX - v * .82, RY - h * .82, only=only))


def bar(x0, y0, x1, y1, w):
    """A diagonal whose ends are level: w = its width measured along x."""
    return poly((x0 - w / 2, y0), (x1 - w / 2, y1), (x1 + w / 2, y1), (x0 + w / 2, y0))


def stroke(pts, w, cap=LineCap.BUTT_CAP, join=LineJoin.ROUND_JOIN):
    """pts: start, then points (line) or 2-tuples of ... ((c1),(c2),(p)) cubic."""
    p = Path(); n = p.getPen(glyphSet=None)
    n.moveTo(pts[0])
    for q in pts[1:]:
        if isinstance(q[0], tuple): n.curveTo(*q)
        else: n.lineTo(q)
    n.endPath()
    p.stroke(w, cap, join, 4); p.convertConicsToQuads(); p.simplify(fix_winding=True)
    return p


def move(p, dx=0, dy=0, sx=1, sy=1): return p.transform(sx, 0, 0, sy, dx, dy)


def dot(cx, cy, r): return rr(cx - r, cy - r, cx + r, cy + r, r, r, k=.5523)


# ---- the hand: every letter is a pen line of one weight with round ends
PEN = 120                                    # the pen of letters and figures


def line(d, w=PEN):
    """A pen line along an SVG path (y up), round ends and joins."""
    from fontTools.svgLib.path import parse_path
    p = Path(); parse_path(d, p.getPen(glyphSet=None))
    p.stroke(w, LineCap.ROUND_CAP, LineJoin.ROUND_JOIN, 4); p.convertConicsToQuads(); p.simplify(fix_winding=True)
    return p


def bend(pts, r, w=PEN, close=False):
    """A pen line through points, its corners turned with radius r (never more than .48 of an arm)."""
    n = len(pts); d = ''
    for i, q in enumerate(pts):
        if not close and i in (0, n - 1): d += f"{'L' if i else 'M'}{q[0]} {q[1]}"; continue
        a, b = pts[i - 1], pts[(i + 1) % n]; la, lb = math.dist(a, q), math.dist(q, b)
        k = min(r, la * .48, lb * .48)
        s = [q[j] + (a[j] - q[j]) * k / la for j in (0, 1)]; e = [q[j] + (b[j] - q[j]) * k / lb for j in (0, 1)]
        c1 = [s[j] + (q[j] - s[j]) * .58 for j in (0, 1)]; c2 = [e[j] + (q[j] - e[j]) * .58 for j in (0, 1)]
        d += f"{'L' if i else 'M'}{s[0]} {s[1]}C{c1[0]} {c1[1]} {c2[0]} {c2[1]} {e[0]} {e[1]}"
    return line(d + ('Z' if close else ''), w)


def loop(x0, y0, x1, y1, w=PEN):
    """A round ring; the box is the pen's centre line."""
    cx, cy, a, b, k = (x0 + x1) / 2, (y0 + y1) / 2, (x1 - x0) / 2, (y1 - y0) / 2, .57
    return line(f'M{x0} {cy}C{x0} {cy + b * k} {cx - a * k} {y1} {cx} {y1}S{x1} {cy + b * k} {x1} {cy}S{cx + a * k} {y0} {cx} {y0}S{x0} {cy - b * k} {x0} {cy}Z', w)


def pawn(x, top, foot, w=PEN, grow=.20):
    """An upright like a pawn's body: a round neck that widens a little to its base. top, foot = where the ink ends."""
    a, b = w * (1 - grow * .35) / 2, w * (1 + grow) / 2
    return U(dot(x, top - a, a), dot(x, foot + b, b), poly((x - a, top - a), (x + a, top - a), (x + b, foot + b), (x - b, foot + b)))
