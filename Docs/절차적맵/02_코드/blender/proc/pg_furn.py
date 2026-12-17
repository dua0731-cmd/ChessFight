"""pg_furn: furniture by rule: the banquet table (posts, cloth, runner, places), the chair, carpets.

Design rules from the concept: timber is thick (posts 22 cm, rails 7 cm) with one wide cut-back edge; a table end is
two gabled posts with the purple runner hanging between them; cloth hangs straight in a few shallow folds with a
gold line and a purple hem; every seat gets the same place setting, shifted by a few millimetres, never perfectly
in line.
"""
import math
from pg_core import Part, Rng, T, Rz, Rx, Ry, S, TAU
import pg_props as PR


def post(part, x, y, rng, w=0.22, panels=True):
    """A gabled table post: foot, shaft with raised panels, neck, head block and a little roof."""
    h2 = w / 2
    part.box((x - h2 - 0.045, y - h2 - 0.045, 0), (x + h2 + 0.045, y + h2 + 0.045, 0.13), rng.tone())
    part.box((x - h2, y - h2, 0.135), (x + h2, y + h2, 0.97), rng.tone())
    part.box((x - h2 + 0.025, y - h2 + 0.025, 0.975), (x + h2 - 0.025, y + h2 - 0.025, 1.03), rng.tone())
    part.box((x - h2 - 0.03, y - h2 - 0.03, 1.035), (x + h2 + 0.03, y + h2 + 0.03, 1.19), rng.tone())
    r = h2 + 0.03
    part.prism([(x - r, 1.195), (x + r, 1.195), (x, 1.195 + r * 0.95)], y - r, y + r, axis='y', tone=rng.tone())
    if panels:
        t = rng.tone()
        for (dx, dy) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            if dx:
                part.box((x + dx * h2 - 0.004, y - h2 * 0.55, 0.24), (x + dx * (h2 + 0.014), y + h2 * 0.55, 0.87), t)
            else:
                part.box((x - h2 * 0.55, y + dy * h2 - 0.004, 0.24), (x + h2 * 0.55, y + dy * (h2 + 0.014), 0.87), t)


def _skirt(P, A, B, n, z_top, z_bot, rng, key='tcloth', hem=0.09, line=0.022, wave=1.0):
    """A hanging edge of cloth from A to B (xy), falling outward along n: white, a gold line, a purple hem.
    The folds are a few shallow waves that grow toward the foot."""
    ax, ay = A
    bx, by = B
    L = math.hypot(bx - ax, by - ay)
    cols = max(3, int(round(L / 0.03)) + 1)
    p1, p2 = rng.u(0, TAU), rng.u(0, TAU)
    l1, l2 = rng.u(0.23, 0.29), rng.u(0.10, 0.13)

    def pt(i, z):
        s = L * i / (cols - 1)
        t = (z_top - z) / (z_top - z_bot)
        fold = 0.034 * math.sin(TAU * s / l1 + p1) + 0.008 * math.sin(TAU * s / l2 + p2)
        off = 0.004 + (t ** 0.9) * wave * (0.034 + fold)
        return (ax + (bx - ax) * i / (cols - 1) + n[0] * off, ay + (by - ay) * i / (cols - 1) + n[1] * off, z)
    z1 = z_bot + hem + line
    z2 = z_bot + hem
    bands = [(z_top, z1, 7, 0.0), (z1, z2, 1, 2.0), (z2, z_bot, 2, 1.0)]
    tone = rng.tone()
    for (za, zb, rows, var) in bands:
        grid = [[pt(i, za + (zb - za) * j / rows) for j in range(rows + 1)] for i in range(cols)]
        P[key].sheet(grid, tone, var)


def table(P, rng, length=4.2, width=1.25, top=0.86, seats=4, lit=True, drop=0.56, ends=(1, 1), runner_w=0.72):
    """One banquet table along its own y axis, centred on the origin. ends: which ends (-y, +y) get the gabled posts
    and the hanging runner with the emblem; an end without them stands against a wall."""
    wd = P['wood']
    hx, hy = width / 2, length / 2
    px, py = hx + 0.115, hy - 0.08
    for si, sy in enumerate((-1, 1)):
        for sx in (-1, 1):
            if ends[si]:
                post(wd, sx * px, sy * py, rng)
            else:
                wd.box((sx * px - 0.08, sy * py - 0.08, 0), (sx * px + 0.08, sy * py + 0.08, top - 0.09), rng.tone())
        wd.box((-px + 0.11, sy * py - 0.04, 0.58), (px - 0.11, sy * py + 0.04, top - 0.09), rng.tone())
        wd.box((-px + 0.11, sy * py - 0.035, 0.15), (px - 0.11, sy * py + 0.035, 0.25), rng.tone())
    wd.box((-hx, -hy, top - 0.09), (hx, hy, top - 0.01), rng.tone())
    for sx in (-1, 1):
        wd.box((sx * (hx - 0.11) - 0.03, -py + 0.11, 0.62), (sx * (hx - 0.11) + 0.03, py - 0.11, top - 0.09), rng.tone())
        wd.box((sx * (hx - 0.18) - 0.07, -0.07, 0.10), (sx * (hx - 0.18) + 0.07, 0.07, top - 0.09), rng.tone())
        wd.box((sx * (hx - 0.18) - 0.11, -0.11, 0.0), (sx * (hx - 0.18) + 0.11, 0.11, 0.10), rng.tone())
    wd.box((-(hx - 0.18), -0.04, 0.17), ((hx - 0.18), 0.04, 0.26), rng.tone())
    # cloth: a top with a soft folded edge, then four hanging edges
    P['tcloth_top'].box((-hx - 0.010, -hy - 0.010, top - 0.008), (hx + 0.010, hy + 0.010, top + 0.006), 0.5)
    zt = top + 0.001
    for sx in (-1, 1):
        _skirt(P, (sx * (hx + 0.008), -py + 0.135), (sx * (hx + 0.008), py - 0.135), (sx, 0), zt, 0.42, rng.child('sk%d' % sx))
    rw0 = runner_w / 2 + 0.03
    for sy in (-1, 1):                                      # full folds beside the runner, a flat fall under it
        e = sy * (hy + 0.008)
        _skirt(P, (-px + 0.12, e), (-rw0, e), (0, sy), zt, 0.36, rng.child('ekl%d' % sy), wave=1.0)
        _skirt(P, (-rw0, e), (rw0, e), (0, sy), zt, 0.36, rng.child('ekm%d' % sy), wave=0.2)
        _skirt(P, (rw0, e), (px - 0.12, e), (0, sy), zt, 0.36, rng.child('ekr%d' % sy), wave=1.0)
    # runner: purple with gold edges along the table, hanging over each end with the emblem
    rw = runner_w / 2
    rt = P['runner_top']
    rt.box((-rw + 0.035, -hy - 0.014, top + 0.006), (rw - 0.035, hy + 0.014, top + 0.0115), 0.5, 0.0)
    for sx in (-1, 1):
        rt.box((sx * (rw - 0.035), -hy - 0.014, top + 0.006), (sx * rw, hy + 0.014, top + 0.0115), 0.5, 1.0)
    zb = top + 0.01 - drop
    for si, sy in enumerate((-1, 1)):
        if not ends[si]:
            continue
        ni, nj = 17, 9
        ph = rng.u(0, TAU)
        verts, uvs = [], []
        for i in range(ni):
            x = (-rw + 2 * rw * i / (ni - 1)) * (-sy)
            col = [(x, sy * (hy - 0.05), top + 0.012), (x, sy * (hy + 0.016), top + 0.009)]
            for j in range(1, nj + 1):
                t = j / nj
                z = top + 0.009 - (top + 0.009 - zb) * t
                yo = 0.05 + 0.04 * min(1.0, t * 3.0) + 0.009 * math.sin(7.0 * x / rw + ph) * t
                col.append((x, sy * (hy + yo), z))
            for v in col:
                verts.append(v)
                uvs.append(((v[0] * (-sy)) / (2 * rw) + 0.5, min(1.0, max(0.0, (v[2] - zb) / drop))))
        njj = nj + 2
        faces = [(i * njj + j, (i + 1) * njj + j, (i + 1) * njj + j + 1, i * njj + j + 1) for i in range(ni - 1) for j in range(njj - 1)]
        P['runner_drop']._add(verts, faces, rng.tone(), 0.0, None, uvs)
    # places: a plate and a goblet per seat on both sides, each a few millimetres off the line
    pitch = (length - 0.9) / seats
    zc = top + 0.006
    for k in range(seats):
        y = -(seats - 1) / 2 * pitch + k * pitch
        for sx in (-1, 1):
            r = rng.child('seat%d%d' % (k, sx))
            PR.plate(P, T(sx * (hx - 0.25) + r.u(-0.012, 0.012), y + r.u(-0.015, 0.015), zc), r)
            PR.goblet(P, T(sx * (hx - 0.44) + r.u(-0.01, 0.01), y + sx * 0.25 + r.u(-0.015, 0.015), zc) @ Rz(r.u(0, TAU)), r)
    # centre line: a candelabra in the middle, flowers a quarter of the way from each end
    zr = top + 0.0115
    PR.candelabra(P, T(0, 0, zr) @ Rz(math.radians(90 + rng.u(-6, 6))) @ S(1.22), rng.child('cand'), lit=lit)
    for sy in (-1, 1):
        r = rng.child('vase%d' % sy)
        PR.vase(P, T(r.u(-0.02, 0.02), sy * length * 0.285, zr) @ Rz(r.u(0, TAU)), r, heads=10)
    for sy in (-1, 1):
        r = rng.child('fruit%d' % sy)
        PR.fruit_bowl(P, T(r.u(-0.02, 0.02), sy * length * 0.135, zr) @ Rz(r.u(0, TAU)), r)
    return {'hx': hx, 'hy': hy, 'pitch': pitch, 'seats': seats}


def chair(P, rng):
    """A chair facing +y: heavy legs, a low back under one rounded crest (no spikes: a row of chairs must not hide
    the table), purple pads on seat and back."""
    wd, cu = P['wood'], P['cushion']
    for sx in (-1, 1):
        wd.box((sx * 0.24 - 0.055, 0.165, 0), (sx * 0.24 + 0.055, 0.275, 0.44), rng.tone())
        wd.box((sx * 0.24 - 0.055, -0.285, 0), (sx * 0.24 + 0.055, -0.175, 0.95), rng.tone())
        wd.box((sx * 0.24 - 0.03, -0.175, 0.14), (sx * 0.24 + 0.03, 0.165, 0.215), rng.tone())
    wd.box((-0.30, -0.29, 0.39), (0.30, 0.28, 0.47), rng.tone())
    wd.box((-0.185, 0.19, 0.19), (0.185, 0.25, 0.265), rng.tone())
    wd.box((-0.185, -0.27, 0.55), (0.185, -0.19, 0.63), rng.tone())
    crest = [(-0.31, 0.945), (0.31, 0.945), (0.31, 1.02)]
    crest += [(0.31 * math.cos(math.pi * k / 10), 1.02 + 0.085 * math.sin(math.pi * k / 10)) for k in range(1, 10)]
    crest += [(-0.31, 1.02)]
    wd.prism(crest, -0.30, -0.165, axis='y', tone=rng.tone())
    wd.box((-0.185, -0.255, 0.63), (0.185, -0.21, 0.945), rng.tone())
    cu.box((-0.165, -0.222, 0.655), (0.165, -0.165, 0.925), 0.5)
    cu.box((-0.165, -0.30, 0.655), (0.165, -0.243, 0.925), 0.45)
    cu.box((-0.235, -0.165, 0.468), (0.235, 0.25, 0.545), 0.55)


def carpet(P, w, l, M=None, thick=0.022, fringe=True, rng=None):
    """A carpet w by l centred on the origin: a thick body with a soft edge, a top face that carries the drawn
    border, and a fringe of gold thread on the two short ends."""
    import mathutils
    M = M or mathutils.Matrix.Identity(4)
    P['carpet_body'].box((-w / 2, -l / 2, 0.0), (w / 2, l / 2, thick), 0.5, M=M)
    e = 0.016
    z = thick + 0.0006
    pts = [(-w / 2 + e, -l / 2 + e, z), (w / 2 - e, -l / 2 + e, z), (w / 2 - e, l / 2 - e, z), (-w / 2 + e, l / 2 - e, z)]
    uv = [(e / w, e / l), (1 - e / w, e / l), (1 - e / w, 1 - e / l), (e / w, 1 - e / l)]
    P['carpet'].poly(pts, 0.5, 0.0, M, uv)
    if fringe:                                              # flat strands, close together, a little uneven
        n = int(w / 0.024)
        for k in range(n):
            x = -w / 2 + (k + 0.5) * w / n
            for sy in (-1, 1):
                ln = 0.085 + (rng.u(-0.012, 0.012) if rng else 0.0)
                y0, y1 = sorted((sy * (l / 2 - 0.006), sy * (l / 2 + ln)))
                P['fringe'].box((x - 0.008, y0, 0.003), (x + 0.008, y1, 0.009), (rng.tone() if rng else 0.5), M=M)


# ------------------------------------------------------------------ floor
def _clip(poly, x0, y0, x1, y1):
    """Clip a convex outline to a rectangle."""
    def cut(pts, inside, inter):
        out = []
        for i in range(len(pts)):
            a, b = pts[i], pts[(i + 1) % len(pts)]
            ia, ib = inside(a), inside(b)
            if ia:
                out.append(a)
            if ia != ib:
                out.append(inter(a, b))
        return out

    def ix(x):
        return lambda a, b: (x, a[1] + (b[1] - a[1]) * (x - a[0]) / (b[0] - a[0]))

    def iy(y):
        return lambda a, b: (a[0] + (b[0] - a[0]) * (y - a[1]) / (b[1] - a[1]), y)
    for inside, inter in ((lambda p: p[0] >= x0, ix(x0)), (lambda p: p[0] <= x1, ix(x1)),
                          (lambda p: p[1] >= y0, iy(y0)), (lambda p: p[1] <= y1, iy(y1))):
        if not poly:
            return []
        poly = cut(poly, inside, inter)
    return poly


def _inset(poly, g):
    """Move every edge of a convex counter-clockwise outline inward by g."""
    n = len(poly)
    lines = []
    for i in range(n):
        (x0, y0), (x1, y1) = poly[i], poly[(i + 1) % n]
        dx, dy = x1 - x0, y1 - y0
        ln = math.hypot(dx, dy)
        if ln < 1e-7:
            continue
        nx, ny = -dy / ln, dx / ln
        lines.append((x0 + nx * g, y0 + ny * g, dx / ln, dy / ln))
    out = []
    m = len(lines)
    for i in range(m):
        ax, ay, adx, ady = lines[i - 1]
        bx, by, bdx, bdy = lines[i]
        den = adx * bdy - ady * bdx
        if abs(den) < 1e-9:
            out.append((bx, by))
            continue
        t = ((bx - ax) * bdy - (by - ay) * bdx) / den
        out.append((ax + adx * t, ay + ady * t))
    return out


def _area(poly):
    return 0.5 * sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1] for i in range(len(poly)))


def floor_diamond(P, rect, rng, tile=0.85, border=0.6, joint=0.004, thick=0.03, centre=None, figure=None, key='marble',
                  tilt=0.10, line=0.05):
    """A stone floor: square tiles laid on the diagonal inside a border of long slabs, with a thin inlaid line
    between them. figure(i, j) -> variant picks the stone of tile (i, j) counted from the centre tile, so an inlaid
    figure is a rule on two whole numbers. Every tile is a real piece with its own tone and a hair of tilt, so the
    mirror of the windows breaks from tile to tile as it does on a hand-laid floor."""
    x0, y0, x1, y1 = rect
    fx0, fy0, fx1, fy1 = x0 + border + line, y0 + border + line, x1 - border - line, y1 - border - line
    cx, cy = centre if centre else ((x0 + x1) / 2, (y0 + y1) / 2)
    h = tile * math.sqrt(0.5)
    part = P[key]
    span = int(max(x1 - x0, y1 - y0) / h) + 4
    count = 0
    for i in range(-span, span + 1):
        for j in range(-span, span + 1):
            px, py = cx + (i - j) * h, cy + (i + j) * h
            if px + h < fx0 or px - h > fx1 or py + h < fy0 or py - h > fy1:
                continue
            poly = _clip([(px + h, py), (px, py + h), (px - h, py), (px, py - h)], fx0, fy0, fx1, fy1)
            if len(poly) < 3:
                continue
            poly = _inset(poly, joint / 2)
            if len(poly) < 3 or _area(poly) < 0.004:
                continue
            var = figure(i, j) if figure else float((i + j) % 2)
            r = rng.child('t%d_%d' % (i, j))
            M = T(px, py, 0) @ Rx(math.radians(r.u(-tilt, tilt))) @ Ry(math.radians(r.u(-tilt, tilt))) @ T(-px, -py, 0)
            part.prism(poly, -thick, 0.0, axis='z', tone=r.tone(), var=var, M=M)
            count += 1
    # the inlaid line and the border slabs
    g = joint / 2
    for (a0, b0, a1, b1) in ((fx0 - line, fy0 - line, fx1 + line, fy0), (fx0 - line, fy1, fx1 + line, fy1 + line),
                             (fx0 - line, fy0, fx0, fy1), (fx1, fy0, fx1 + line, fy1)):
        part.box((a0 + g, b0 + g, -thick), (a1 - g, b1 - g, 0.0), 0.5, 3.0)

    def run(a, b, fixed0, fixed1, along_x):
        n = max(1, int(round((b - a) / 1.7)))
        for k in range(n):
            s0, s1 = a + (b - a) * k / n + g, a + (b - a) * (k + 1) / n - g
            if along_x:
                part.box((s0, fixed0 + g, -thick), (s1, fixed1 - g, 0.0), rng.tone(), 2.0)
            else:
                part.box((fixed0 + g, s0, -thick), (fixed1 - g, s1, 0.0), rng.tone(), 2.0)
    run(x0, x1, y0, y0 + border, True)
    run(x0, x1, y1 - border, y1, True)
    run(y0 + border, y1 - border, x0, x0 + border, False)
    run(y0 + border, y1 - border, x1 - border, x1, False)
    P['joint'].poly([(x0, y0, -0.011), (x1, y0, -0.011), (x1, y1, -0.011), (x0, y1, -0.011)])
    return count


def floor_square(P, rect, rng, tile=1.2, border=0.0, joint=0.004, thick=0.03, key='marble', tilt=0.10, figure=None,
                 bands=()):
    """A floor of square slabs laid straight. bands: [(x0, y0, x1, y1, variant)] rectangles of another stone
    (inlaid bands); slabs under a band take its variant."""
    x0, y0, x1, y1 = rect
    part = P[key]
    nx = max(1, int(round((x1 - x0) / tile)))
    ny = max(1, int(round((y1 - y0) / tile)))
    g = joint / 2
    for i in range(nx):
        for j in range(ny):
            a0, a1 = x0 + (x1 - x0) * i / nx, x0 + (x1 - x0) * (i + 1) / nx
            b0, b1 = y0 + (y1 - y0) * j / ny, y0 + (y1 - y0) * (j + 1) / ny
            r = rng.child('s%d_%d' % (i, j))
            var = figure(i, j) if figure else 0.0
            cxm, cym = (a0 + a1) / 2, (b0 + b1) / 2
            for (bx0, by0, bx1, by1, bv) in bands:
                if bx0 <= cxm <= bx1 and by0 <= cym <= by1:
                    var = bv
            M = T(cxm, cym, 0) @ Rx(math.radians(r.u(-tilt, tilt))) @ Ry(math.radians(r.u(-tilt, tilt))) @ T(-cxm, -cym, 0)
            part.box((a0 + g, b0 + g, -thick), (a1 - g, b1 - g, 0.0), r.tone(), var, M=M)
    P['joint'].poly([(x0, y0, -0.011), (x1, y0, -0.011), (x1, y1, -0.011), (x0, y1, -0.011)])
    return nx * ny
