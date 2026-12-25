"""The great gate's knights (R1136): the traced outline (R558) swelled into a relief, in place of a flat plate.

emboss(outline, wide, tall) -> points (x, z, how far it stands out), triangles: a turned foot pressed flat, a soft neck and
head with a combed mane, cheek, brow, eye, nostril and mouth. x = 0 is the outline's middle, z = 0 its foot, metres; the
rim goes back to 0, so that it can stand on a panel.
"""
import math

import bpy
import numpy as np
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def away(p, line, closed=False):
    """How far from a line of points, and how far along it the nearest place is."""
    a = np.asarray(line, float)
    b = np.roll(a, -1, 0) if closed else a[1:]
    a = a if closed else a[:-1]
    best, along, run = np.full(len(p), 1e9), np.zeros(len(p)), 0.0
    for q, r in zip(a, b):
        e = r - q
        n = math.hypot(*e)
        if n < 1e-9:
            continue
        t = np.clip(((p - q) @ e) / (n * n), 0, 1)
        d = np.hypot(*(p - q - t[:, None] * e).T)
        m = d < best
        best[m], along[m] = d[m], run + t[m] * n
        run += n
    return best, along


def curve(points, n=14):
    """A soft line through the points."""
    p = np.array(points, float)
    p = np.concatenate([[2 * p[0] - p[1]], p, [2 * p[-1] - p[-2]]])
    out = []
    for i in range(1, len(p) - 2):
        for t in np.arange(n) / n:
            out.append(.5 * (2 * p[i] + (p[i + 1] - p[i - 1]) * t + (2 * p[i - 1] - 5 * p[i] + 4 * p[i + 1] - p[i + 2]) * t ** 2
                             + (3 * p[i] - p[i - 1] - 3 * p[i + 1] + p[i + 2]) * t ** 3))
    return np.array(out + [p[-2]])


# drawn on the outline (1 wide, 1 high, the nose at +x)
MANE = curve([(.075, .955), (-.02, .885), (-.13, .80), (-.215, .69), (-.25, .57), (-.255, .47), (-.235, .40)])
CHEEK = curve([(.02, .655), (.10, .69), (.145, .745), (.135, .80)])
MOUTH = curve([(.41, .620), (.37, .645), (.315, .655)])
BROW = curve([(.115, .835), (.175, .848), (.235, .828)])
EYE, NOSE = (.175, .806), (.425, .688)


def height(uv, outline, size):
    """How far the knight stands out at these places (metres)."""
    p = uv * size
    d, _ = away(p, outline * size, True)
    lip = .020 + .022 * np.sin(np.pi / 2 * np.minimum(d / .016, 1))
    # the foot: as if turned, then pressed flat
    vs = np.linspace(0, .36, 73)
    half = []
    for v in vs:
        xs = [q[0] + (r[0] - q[0]) * (v - q[1]) / (r[1] - q[1]) for q, r in zip(outline, np.roll(outline, -1, 0)) if (q[1] > v) != (r[1] > v)]
        half.append((min(xs), max(xs)) if xs else (-.3, .3))
    half = np.array(half)
    lo, hi = np.interp(uv[:, 1], vs, half[:, 0]), np.interp(uv[:, 1], vs, half[:, 1])
    k = np.clip((uv[:, 0] - (lo + hi) / 2) / np.maximum((hi - lo) / 2, 1e-3), -1, 1)
    girth = np.interp(uv[:, 1], vs, half[:, 1] - half[:, 0])
    foot = (.035 + .105 * (girth - .55) / .45).clip(.02, .14) * np.sqrt(1 - k * k)
    # neck and head: a soft dome, the cheek a little higher; the mane in locks behind a parting
    dome = .100 * np.sin(np.pi / 2 * np.minimum(d / .20, 1)) ** .9
    at = lambda c, r: np.hypot(*((p - np.array(c) * size) / np.array(r)).T)
    dome += .020 * np.exp(-at((.055, .755), (.17, .20)) ** 4)
    back, run = away(p, MANE * size)
    side = np.where(uv[:, 0] < np.interp(uv[:, 1], MANE[::-1, 1], MANE[::-1, 0]), 1.0, -1.0)
    high = smooth(.36, .42, uv[:, 1])
    dome += smooth(-.01, .03, back * side) * high * (.016 * np.abs(np.sin((run + back * .75) * math.pi / .115)) ** .7 - .004)
    dome -= .018 * np.exp(-(back / .014) ** 2) * high
    for line, deep, wide in ((CHEEK, .012, .014), (MOUTH, .020, .012), (BROW, -.012, .018)):
        dome -= deep * np.exp(-(away(p, line * size)[0] / wide) ** 2)
    eye = at(EYE, (.040, .026))
    dome += .016 * np.exp(-eye ** 4) - .012 * np.exp(-((eye - 1.45) / .35) ** 2)
    dome -= .018 * np.exp(-at(NOSE, (.030, .020)) ** 4)
    t = smooth(.315, .350, uv[:, 1])
    return lip + foot * (1 - t) + dome * t


def within(p, line):
    inside = np.zeros(len(p), bool)
    for (x0, y0), (x1, y1) in zip(line, np.roll(line, -1, 0)):
        c = (y0 > p[:, 1]) != (y1 > p[:, 1])
        inside ^= c & (p[:, 0] < (x1 - x0) * (p[:, 1] - y0) / (y1 - y0 + 1e-12) + x0)
    return inside


def emboss(outline, wide, tall, step=.0145, keep=.30):
    size = np.array([wide, tall])
    line = outline * size
    rim = [line[0]]                                                 # the trace's doubled points go, long edges are cut
    for q in list(line[1:]) + [line[0]]:
        n = np.linalg.norm(q - rim[-1])
        if n < .006:
            continue
        cut = int(n / .035) + 1
        rim += [rim[-1] + (q - rim[-1]) * (i / cut) for i in range(1, cut + 1)]
    rim = np.array(rim[:-1])
    a, b = rim, np.roll(rim, -1, 0)
    e = (b - a) / np.linalg.norm(b - a, axis=1, keepdims=True)
    area = .5 * (a[:, 0] * b[:, 1] - b[:, 0] * a[:, 1]).sum()
    ring = (a + b) / 2 + np.stack([-e[:, 1], e[:, 0]], 1) * np.sign(area) * .013
    lo, hi = rim.min(0), rim.max(0)
    xs, zs = np.arange(lo[0], hi[0], step), np.arange(lo[1], hi[1], step * .866)
    grid = np.stack(np.meshgrid(xs, zs), -1)
    grid[1::2, :, 0] += step / 2
    more = np.concatenate([ring, grid.reshape(-1, 2)])
    d = away(more, rim, True)[0]
    more = more[within(more, rim) & (d > np.where(np.arange(len(more)) < len(ring), .010, .021))]
    pts = np.concatenate([rim, more])
    n = len(rim)
    v, _, f, *_ = delaunay_2d_cdt([Vector(p) for p in pts], [(i, (i + 1) % n) for i in range(n)], [], 1, 1e-6)
    v = np.array([tuple(q) for q in v])
    out = height(v / size, rim / size, size)
    on_rim = away(v, rim, True)[0] < 1e-5
    # the rim's own wall down to the panel, then the whole thinned out where it is smooth
    co = [(x, -h, z) for (x, z), h in zip(v, out)]
    faces = [tuple(t) for t in f]
    use = {}
    for t in faces:
        for i in range(3):
            i0, i1 = t[i], t[(i + 1) % 3]
            use[(i0, i1)] = 1
    foot = {}
    for (i0, i1) in list(use):
        if (i1, i0) in use or not (on_rim[i0] and on_rim[i1]):
            continue
        for i in (i0, i1):
            if i not in foot:
                foot[i] = len(co)
                co.append((co[i][0], .002, co[i][2]))
        faces += [(i1, i0, foot[i0]), (i1, foot[i0], foot[i1])]
    me = bpy.data.meshes.new("knight")
    me.from_pydata(co, [], faces)
    o = bpy.data.objects.new("knight", me)
    bpy.context.scene.collection.objects.link(o)
    m = o.modifiers.new("Thin", "DECIMATE")
    m.ratio = keep
    bpy.context.view_layer.update()
    thin = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    got = [tuple(q.co) for q in thin.vertices], [tuple(q.vertices) for q in thin.polygons]
    bpy.data.objects.remove(o, do_unlink=True)
    print("knight: %d rim points, %d -> %d triangles, stands out %.3f m" % (n, len(faces), len(got[1]), out.max()))
    return got
