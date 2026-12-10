"""pg_arch: architecture by rule, in wall space (u along the wall, z up, wall face y = 0, room on the -y side).

Design rules taken from the concept sheet (3페이즈 엔드게임) before any geometry:
  - a wall is a base course, a field of large cut stone, pilasters that carry an entablature, and openings;
  - every opening is a true arch on vertical jambs: equal wedge stones, a keystone, impost blocks at the springing;
  - everything stands on one course height (0.6 m), so base, sill, springing and entablature land on joints;
  - members are thick and plain, with one wide cut-back edge; joints are tight.
"""
import math
from pg_core import Part, Rng, arch_points, arch_z, T, Rz, Rx, Ry, TAU

COURSE = 0.6


class Parts:
    """The parts of one assembly, one mesh per material key."""

    def __init__(self, name):
        self.name = name
        self.d = {}

    def __getitem__(self, key):
        if key not in self.d:
            self.d[key] = Part('%s_%s' % (self.name, key))
        return self.d[key]

    def build(self, col, mats, finish, M=None, parent=None):
        out = []
        for key, part in self.d.items():
            if part.empty():
                continue
            f = dict(finish.get(key, finish.get('default', {})))
            mat = mats[f.pop('mat', key)]
            out.append(part.build(col, mat, M=M, parent=parent, **f))
        return out


def opening(u, w, z0, zs, rise=None, kind='window', **kw):
    d = {'u': u, 'w': w, 'z0': z0, 'zs': zs, 'rise': (w / 2 if rise is None else rise), 'kind': kind}
    d.update(kw)
    return d


def _arch(op, n=24):
    return arch_points(op['u'], op['w'] / 2, op['zs'], op['rise'], n)


def _top(op, x):
    return arch_z(x, op['u'], op['w'] / 2, op['zs'], op['rise'])


# ------------------------------------------------------------------ the wall face
def wall_face(P, length, height, ops, key='ashlar', n=24, u_start=0.0):
    """The stone field with its openings cut out. UVs are (u, z) in metres, so the walling drawn on it is continuous
    over the whole wall and its courses sit on the 0.6 m lines."""
    part = P[key]

    def quad(u0, u1, z0, z1):
        if u1 - u0 < 1e-5 or z1 - z0 < 1e-5:
            return
        part.poly([(u0, 0, z0), (u1, 0, z0), (u1, 0, z1), (u0, 0, z1)], uvs=[(u0, z0), (u1, z0), (u1, z1), (u0, z1)])
    cur = u_start
    for op in sorted(ops, key=lambda o: o['u']):
        a, b = op['u'] - op['w'] / 2, op['u'] + op['w'] / 2
        quad(cur, a, 0, height)
        quad(a, b, 0, op['z0'])
        pts = _arch(op, n)
        for i in range(n):
            (xa, za), (xb, zb) = pts[i], pts[i + 1]
            part.poly([(xb, 0, zb), (xa, 0, za), (xa, 0, height), (xb, 0, height)],
                      uvs=[(xb, zb), (xa, za), (xa, height), (xb, height)])
        cur = b
    quad(cur, u_start + length, 0, height)


def reveal(P, op, depth, key='trim', tone=0.5, n=24, back=None):
    """The inside faces of an opening, cut through the wall's thickness. back: a material key closes it as a blind
    arch (a shallow recess)."""
    part = P[key]
    a, b = op['u'] - op['w'] / 2, op['u'] + op['w'] / 2
    path = [(b, op['z0']), (b, op['zs'])] + _arch(op, n)[1:] + [(a, op['z0'])]
    if op['z0'] > 0:
        path.append((b, op['z0']))
    verts, faces = [], []
    for (x, z) in path:
        verts += [(x, 0.0, z), (x, depth, z)]
    for i in range(len(path) - 1):
        faces.append((2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1))
    part._add(verts, faces, tone, 0.0)
    if back is not None:
        bp = P[back]
        pts = _arch(op, n)
        bp.poly([(a, depth, op['z0']), (b, depth, op['z0']), (b, depth, op['zs']), (a, depth, op['zs'])],
                uvs=[(a, op['z0']), (b, op['z0']), (b, op['zs']), (a, op['zs'])])
        for i in range(n):
            (xa, za), (xb, zb) = pts[i], pts[i + 1]
            if abs(za - op['zs']) < 1e-6 and abs(zb - op['zs']) < 1e-6:
                continue
            bp.poly([(xb, depth, op['zs']), (xa, depth, op['zs']), (xa, depth, za), (xb, depth, zb)],
                    uvs=[(xb, op['zs']), (xa, op['zs']), (xa, za), (xb, zb)])


def _trim_ends(path, gap):
    """Pull both ends of a path in by gap / 2, to leave a joint between neighbouring stones."""
    import mathutils
    p = [mathutils.Vector(q) for q in path]
    if len(p) < 2:
        return path
    d0 = (p[1] - p[0])
    d1 = (p[-2] - p[-1])
    if d0.length > gap:
        p[0] = p[0] + d0.normalized() * gap / 2
    if d1.length > gap:
        p[-1] = p[-1] + d1.normalized() * gap / 2
    return [tuple(q) for q in p]


def surround(P, op, rng, width=0.26, proj=0.07, key='trim', voussoirs=7, jamb_stones=3, gap=0.005, keystone=None,
             impost=None, base=None, sink=0.02):
    """The stone frame of an opening: jamb stones, then equal wedge stones round the arch. keystone / impost / base:
    (extra width, extra projection) of those special stones, when the opening is grand enough to have them."""
    part = P[key]
    a, b = op['u'] - op['w'] / 2, op['u'] + op['w'] / 2
    z0, zs = op['z0'], op['zs']
    zb = z0
    if base is not None:                                   # base blocks under the jambs
        ew, ep = base
        h = COURSE
        for (x0, x1, d) in ((a, a, 1), (b, b, -1)):
            pass
        part.band(_trim_ends([(a, z0), (a, z0 + h)], gap), width + ew, proj + ep, rng.tone(), sink=sink)
        part.band(_trim_ends([(b, z0 + h), (b, z0)], gap), width + ew, proj + ep, rng.tone(), sink=sink)
        zb = z0 + h
    zt = zs
    if impost is not None:
        ew, ep = impost
        ih = 0.22
        zt = zs - ih
        part.band(_trim_ends([(a, zt), (a, zs)], gap), width + ew, proj + ep, rng.tone(), sink=sink)
        part.band(_trim_ends([(b, zs), (b, zt)], gap), width + ew, proj + ep, rng.tone(), sink=sink)
    for k in range(jamb_stones):                           # jambs: left goes up, right comes down (band on the left)
        za = zb + (zt - zb) * k / jamb_stones
        zc = zb + (zt - zb) * (k + 1) / jamb_stones
        part.band(_trim_ends([(a, za), (a, zc)], gap), width, proj, rng.tone(), sink=sink)
        part.band(_trim_ends([(b, zc), (b, za)], gap), width, proj, rng.tone(), sink=sink)
    m = 4
    pts = _arch(op, voussoirs * m)[::-1]                   # left springing -> crown -> right springing
    mid = voussoirs // 2
    for j in range(voussoirs):
        seg = pts[j * m:(j + 1) * m + 1]
        if keystone is not None and j == mid:
            ew, ep = keystone
            part.band(_trim_ends(seg, gap), width + ew, proj + ep, rng.tone(), sink=sink)
        else:
            part.band(_trim_ends(seg, gap), width, proj, rng.tone(), sink=sink)


def sill(P, op, depth, key='trim', tone=0.5, out=0.14, over=0.16, thick=0.14):
    a, b = op['u'] - op['w'] / 2, op['u'] + op['w'] / 2
    P[key].box((a - over, -out, op['z0'] - thick), (b + over, depth, op['z0']), tone)


def window_frame(P, op, y, rng, key='frame', bar=0.07, columns=2, row=0.78):
    """The window's own frame and glazing bars: an upright every column, a cross bar every `row` metres, each bar
    stopped by the arch."""
    part = P[key]
    a, b = op['u'] - op['w'] / 2, op['u'] + op['w'] / 2
    z0, zs = op['z0'], op['zs']
    h = bar / 2
    path = [(b, z0), (b, zs)] + _arch(op, 24)[1:] + [(a, z0)]
    part.band(path, bar, bar, 0.5, base=y + h)
    part.box((a, y - h, z0), (b, y + h, z0 + bar), 0.5)
    for c in range(1, columns):
        x = a + (b - a) * c / columns
        part.box((x - h * 0.9, y - h * 0.9, z0 + bar * 0.5), (x + h * 0.9, y + h * 0.9, _top(op, x) - bar * 0.5), 0.5)
    z = z0 + bar + row
    crown = _top(op, op['u'])
    while z < crown - 0.35:
        if z <= zs:
            x0, x1 = a, b
        else:
            lo, hi = 0.0, op['w'] / 2                      # half width of the arch at this height
            for _ in range(30):
                midw = (lo + hi) / 2
                if _top(op, op['u'] + midw) > z:
                    lo = midw
                else:
                    hi = midw
            x0, x1 = op['u'] - lo, op['u'] + lo
        part.box((x0 + bar * 0.3, y - h * 0.85, z - h * 0.9), (x1 - bar * 0.3, y + h * 0.85, z + h * 0.9), 0.5)
        z += row


# ------------------------------------------------------------------ members
def pilaster(P, u, z_top, rng, width=0.72, depth=0.15, key='trim', base_h=COURSE, block=1.2, gap=0.005, sink=0.03):
    """A flat column against the wall: stepped base, a shaft of a few tall stones, a three-step capital."""
    part = P[key]
    w2 = width / 2
    part.box((u - w2 - 0.09, -depth - 0.08, 0), (u + w2 + 0.09, sink, base_h), rng.tone())
    part.box((u - w2 - 0.045, -depth - 0.04, base_h + gap), (u + w2 + 0.045, sink, base_h + 0.13), rng.tone())
    cap_h = 0.44
    z0, z1 = base_h + 0.13 + gap, z_top - cap_h
    n = max(1, round((z1 - z0) / block))
    for k in range(n):
        za = z0 + (z1 - z0) * k / n
        zb = z0 + (z1 - z0) * (k + 1) / n
        part.box((u - w2, -depth, za + gap / 2), (u + w2, sink, zb - gap / 2), rng.tone())
    part.box((u - w2 - 0.035, -depth - 0.03, z1 + gap), (u + w2 + 0.035, sink, z1 + 0.09), rng.tone())
    part.box((u - w2 - 0.10, -depth - 0.09, z1 + 0.09 + gap), (u + w2 + 0.10, sink, z1 + 0.30), rng.tone())
    part.box((u - w2 - 0.16, -depth - 0.14, z1 + 0.30 + gap), (u + w2 + 0.16, sink, z_top - gap), rng.tone())


def entablature(P, u0, u1, z, rng, key='trim', piece=2.4, gap=0.004, scale=1.0, dentils=True):
    """The band the pilasters carry: architrave, frieze and a stepped cornice, cut into stones along its length.
    Returns its height."""
    s = scale
    prof = [(0.03, 0.0), (-0.10 * s, 0.0), (-0.10 * s, 0.30 * s), (-0.06 * s, 0.30 * s), (-0.06 * s, 0.62 * s),
            (-0.14 * s, 0.62 * s), (-0.14 * s, 0.70 * s), (-0.25 * s, 0.70 * s), (-0.25 * s, 0.84 * s),
            (-0.31 * s, 0.84 * s), (-0.31 * s, 0.92 * s), (0.03, 0.92 * s)]
    poly = [(y, z + dz) for (y, dz) in prof]
    n = max(1, round((u1 - u0) / piece))
    for k in range(n):
        a = u0 + (u1 - u0) * k / n
        b = u0 + (u1 - u0) * (k + 1) / n
        P[key].prism(poly, a + gap / 2, b - gap / 2, axis='x', tone=rng.tone())
    if dentils:                                            # a row of small blocks under the cornice
        d = 0.09 * s
        m = max(2, int((u1 - u0 - 0.2) / (d * 1.9)))
        step = (u1 - u0 - 0.2) / m
        t = rng.tone()
        for k in range(m):
            x = u0 + 0.1 + (k + 0.5) * step
            P[key].box((x - d / 2, -0.06 * s - d * 0.8, z + 0.62 * s - d), (x + d / 2, 0.0, z + 0.62 * s - 0.004), t)
    return 0.92 * s


def course(P, u0, u1, z0, z1, rng, proj=0.07, key='trim', piece=(1.2, 2.4), gap=0.005, skip=(), sink=0.03):
    """A projecting course of stones (base course, string course) from u0 to u1, left out where `skip` says
    [(a, b), ...] (doors, pilaster bases)."""
    spans, cur = [], u0
    for (a, b) in sorted(skip):
        if a > cur:
            spans.append((cur, min(a, u1)))
        cur = max(cur, b)
    if cur < u1:
        spans.append((cur, u1))
    for (a, b) in spans:
        x = a
        while x < b - 1e-6:
            ln = rng.u(*piece)
            if b - (x + ln) < piece[0] * 0.6:
                ln = b - x
            P[key].box((x + gap / 2, -proj, z0), (x + ln - gap / 2, sink, z1), rng.tone())
            x += ln


def door_leaves(P, op, rng, y=0.30, thick=0.10, planks=5, wood='door', metal='gold', frame=0.13, straps=(0.52, 1.72, 2.66)):
    """A double door of upright planks under the arch, with a timber frame, three strap hinges a leaf, round bosses,
    rivets and ring handles. Built from the opening alone."""
    a, b, cu = op['u'] - op['w'] / 2, op['u'] + op['w'] / 2, op['u']
    wd, gd = P[wood], P[metal]
    path = [(b, 0.0), (b, op['zs'])] + _arch(op, 24)[1:] + [(a, 0.0)]
    wd.band(path, frame, 0.16, rng.tone(), base=y + 0.02)                   # timber frame inside the stone
    inner = dict(op)
    inner['w'] = op['w'] - 2 * frame
    inner['rise'] = op['rise'] - frame * 0.6
    for side in (-1, 1):
        x_out = cu + side * (op['w'] / 2 - frame - 0.004)
        x_in = cu + side * 0.006
        for k in range(planks):
            xa = x_out + (x_in - x_out) * k / planks
            xb = x_out + (x_in - x_out) * (k + 1) / planks
            lo, hi = min(xa, xb) + 0.003, max(xa, xb) - 0.003
            xm = (lo + hi) / 2
            poly = [(lo, 0.02), (hi, 0.02), (hi, _top(inner, hi) - 0.004), (xm, _top(inner, xm) - 0.004), (lo, _top(inner, lo) - 0.004)]
            wd.prism(poly, y, y + thick, axis='y', tone=rng.tone())
        for zc in straps:                                                    # strap hinges with a boss and rivets
            x0 = x_out - side * 0.02
            x1 = x_in + side * 0.34
            gd.box((min(x0, x1), y - 0.035, zc - 0.085), (max(x0, x1), y + 0.01, zc + 0.085), rng.tone())
            gd.lathe([(0.0, 0.0), (0.155, 0.0), (0.155, 0.03), (0.11, 0.055), (0.0, 0.055)], seg=8,
                     tone=rng.tone(), M=T(x1, y - 0.03, zc) @ Rx(math.radians(90)) @ Rz(math.radians(22.5)))
            for r in range(4):
                xr = x0 + (x1 - x0) * (0.12 + 0.2 * r)
                gd.lathe([(0.0, 0.0), (0.03, 0.0), (0.026, 0.014), (0.014, 0.024), (0.0, 0.027)], seg=10, tone=0.5,
                         M=T(xr, y - 0.035, zc) @ Rx(math.radians(90)))
            gd.lathe([(0.0, -0.13), (0.045, -0.13), (0.045, 0.13), (0.0, 0.13)], seg=12, tone=rng.tone(),
                     M=T(x_out + side * 0.01, y - 0.03, zc))                 # hinge barrel on the jamb side
        zc = straps[1]                                                       # ring handle on the middle strap
        xh = x_in + side * 0.34
        ring = [(xh + 0.115 * math.sin(TAU * i / 20), y - 0.085, zc - 0.13 + 0.115 * math.cos(TAU * i / 20)) for i in range(21)]
        gd.tube(ring, 0.02, seg=8, tone=0.6, caps=False)
        gd.lathe([(0.0, 0.0), (0.045, 0.0), (0.04, 0.03), (0.0, 0.05)], seg=12, tone=0.6, M=T(xh, y - 0.085, zc - 0.02) @ Rx(math.radians(90)))
    gd.box((cu - 0.04, y - 0.03, 0.02), (cu + 0.04, y + 0.01, _top(inner, cu) - 0.01), rng.tone())   # meeting strip


def beam(P, u0, u1, z, y0, y1, rng, key='wood'):
    P[key].box((u0, y0, z), (u1, y1, z + 0.45), rng.tone())
