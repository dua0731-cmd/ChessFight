"""Royal alchemy lab (R1122), what stands in the wall's niches (sheet A05's lower rows), 2026-12-29. Blender only, not in Unity yet.

    blender -b --factory-startup --python al_props.py -- check (or near, far) | sheet | east | west | north | south | close (far_east ...)

Each prop once as a mesh, 0 = the middle of its foot, its face toward -y; SETS says what stands together in a niche, WHERE which niche has
which set (concept C: gold and sulphur north, cinnabar east, silver and salt west, lead south). The ingots, the stones and the glass are
one mesh each in several materials (KINDS). Everything is hard faces with worn, lighter edges, as on the sheet: their tone is the mesh's
own colour, on top of the crevices' shade.
"""
import math, os, sys
import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import al_test_pieces as T        # noqa: E402
import al_hall as H               # noqa: E402
import al_stem as S               # noqa: E402
import al_still as X              # noqa: E402
import al_tower as W              # noqa: E402
import al_pier as P               # noqa: E402
import al_flask as F              # noqa: E402
import al_gems as G               # noqa: E402
import al_ao                      # noqa: E402

UP, BRASS, IRON, LIGHT = (0, 0, 1), P.BRASS, "AL_IronSheet", P.LIGHT
CLEAR = "AL_ClearGlass"
for n_ in (CLEAR, *G.RAMPS):
    T.INFO.setdefault(n_, {"tile": 2.0})
OUT = os.path.join(HERE, "stills", "props")
BACK = 1.30                                                       # how far back from its middle a heap may reach
PARTS = {}


# ------------------------------------------------------------------ hard-faced solids

def faces_of(planes):
    """The convex solid n.p <= d of every plane: [(plane, its polygon, anticlockwise from outside)]."""
    out = []
    for i, (n, d) in enumerate(planes):
        u = np.cross(n, (0, 0, 1.0) if abs(n[2]) < .9 else (1.0, 0, 0))
        u /= np.linalg.norm(u)
        v = np.cross(n, u)
        q = [n * d + u * a * 30 + v * b * 30 for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        for j, (k, e) in enumerate(planes):
            if j == i or not q:
                continue
            s, new = [np.dot(k, p) - e for p in q], []
            for a in range(len(q)):
                b = (a + 1) % len(q)
                if s[a] <= 1e-7:
                    new.append(q[a])
                if (s[a] < -1e-7 and s[b] > 1e-7) or (s[a] > 1e-7 and s[b] < -1e-7):
                    new.append(q[a] + (q[b] - q[a]) * s[a] / (s[a] - s[b]))
            q = new
        q = [p for a, p in enumerate(q) if np.linalg.norm(p - q[a - 1]) > 1e-4]
        if len(q) > 2:
            out.append((i, q))
    return out


def solid(m, planes, mat, worn=.05, rng=None, bright=1.45, vary=.12, floor=True):
    """Planes [(normal, distance)] -> faces; every edge taken off `worn` wide and lighter (near model only)."""
    planes = [(np.array(n, float) / np.linalg.norm(n), d / np.linalg.norm(n)) for n, d in planes]
    count = len(planes)
    if floor:
        planes += [(np.array((0, 0, -1.0)), 0.0), (np.array((0, 1.0, 0)), BACK)]     # neither under the shelf nor into the wall behind
    if worn and not m.lo:
        got, extra = faces_of(planes), []
        for a in range(len(got)):
            for b in range(a + 1, len(got)):
                (i, p), (j, q) = got[a], got[b]
                if floor and max(i, j) >= count:
                    continue
                both = [x for x in p if min(np.linalg.norm(x - y) for y in q) < 1e-3]
                if len(both) >= 2 and np.linalg.norm(both[0] - both[1]) > worn * 1.5:
                    n = planes[i][0] + planes[j][0]
                    n /= np.linalg.norm(n)
                    extra.append((n, float(np.dot(n, (both[0] + both[1]) / 2)) - worn * .45))
        planes += extra
    shift = rng.uniform(0, 5, 2) if rng is not None else (0, 0)
    for i, q in faces_of(planes):
        n = planes[i][0]
        if floor and i in (count, count + 1):
            continue
        u = np.cross(n, (0, 0, 1.0) if abs(n[2]) < .9 else (1.0, 0, 0))
        u /= np.linalg.norm(u)
        v = np.cross(n, u)
        m.tone[tuple(np.round(n, 3))] = bright if i >= count else 1 + (rng.uniform(-vary, vary) if rng is not None else 0)
        m.poly(q, [n] * len(q), [(np.dot(p, u) + shift[0], np.dot(p, v) + shift[1]) for p in q], mat)


def turned_by(lean, spin, x, y, z):
    """A turn about z, then a lean (radians) toward (x, y); then moved to (x, y, z)."""
    c, s = math.cos(spin), math.sin(spin)
    r = np.array(((c, -s, 0), (s, c, 0), (0, 0, 1)))
    ax, ay = lean
    k = math.hypot(ax, ay)
    if k > 1e-6:
        a = np.array((-ay / k, ax / k, 0))
        K = np.array(((0, -a[2], a[1]), (a[2], 0, -a[0]), (-a[1], a[0], 0)))
        r = (np.eye(3) + math.sin(k) * K + (1 - math.cos(k)) * K @ K) @ r
    at = np.array((x, y, z))
    return lambda ps: [(r @ np.array(n, float), d + float(np.dot(r @ np.array(n, float), at))) for n, d in ps]


def prism(rng, r, h, sides=6):
    """A crystal: uneven sides, a point off its middle, a chip or two off its shoulders."""
    out = []
    a0 = rng.uniform(0, 6)
    way = rng.uniform(0, 6)
    tip = np.array((.26 * r * math.cos(way), .26 * r * math.sin(way), h))
    for i in range(sides):
        a = a0 + 2 * math.pi / sides * (i + rng.uniform(-.24, .24))
        out.append(((math.cos(a), math.sin(a), rng.uniform(.010, .065)), r * rng.uniform(.86, 1.10)))
        t = rng.uniform(.68, .90)
        n = np.array((math.cos(a + .12) * math.cos(t), math.sin(a + .12) * math.cos(t), math.sin(t)))
        out.append((n, float(np.dot(n, tip)) + (rng.uniform(.01, .04) * r if i % 3 == 1 else 0)))
    for _ in range(3):
        a, t = rng.uniform(0, 6), rng.uniform(.15, .5)
        n = np.array((math.cos(a) * math.cos(t), math.sin(a) * math.cos(t), math.sin(t)))
        out.append((n, max(float(np.dot(n, tip)) + .05 * r, float(np.dot(n, (0, 0, h * rng.uniform(.45, .72)))) + r * rng.uniform(.80, .90))))
    return out


def chunk(rng, size, count=14, rough=.12):
    """A broken stone inside the half axes `size`."""
    out, s = [], np.array(size, float)
    for i in range(count):
        z = 1 - 2 * (i + .5) / count
        a = i * 2.39996 + rng.uniform(-.35, .35)
        n = np.array((math.cos(a) * math.sqrt(1 - z * z), math.sin(a) * math.sqrt(1 - z * z), z)) + rng.uniform(-.34, .34, 3)
        n /= np.linalg.norm(n)
        out.append((n / s, rng.uniform(1 - rough * 2, 1) * .94))
    return out


def new(lo):
    m = S.new(lo)
    m.tone, m.grad = {}, None
    return m


# ------------------------------------------------------------------ the props

def ingots(lo=False):
    """Three, two and one: tapered bars, their ends to the hall."""
    m, rng = new(lo), np.random.default_rng(80)
    hx, hy, h = .86, 1.22, .92
    for k, n in enumerate((3, 2, 1)):
        for i in range(n):
            t = rng.uniform(-.035, .035)
            at = turned_by((0, 0), t, (i - (n - 1) / 2) * 1.80, rng.uniform(-.07, .07), k * (h + .004))
            slope, end = .24 / h, .20 / h
            solid(m, at([((1, 0, slope), hx), ((-1, 0, slope), hx), ((0, 1, end), hy), ((0, -1, end), hy), ((0, 0, 1), h), ((0, 0, -1), 0)]), "AL_LeadSheet", .10, rng, 1.75, .06, floor=False)
    return m


def rock(heap, rng, x, y, z, a, b, c, count, rough=.09, small=False, lean=(0, 0)):
    """A stone."""
    heap.add(turned_by(lean, rng.uniform(0, 6), x, y, z)(chunk(rng, (a, b, c), count, rough)), small)


def cinnabar(lo=False):
    m, rng, heap = new(lo), np.random.default_rng(81), G.Heap(BACK)
    for x, y, h, r, ax, ay, n in ((.02, .22, 4.75, .98, .055, -.03, 6), (-1.18, .20, 3.25, .64, -.15, -.02, 6), (1.36, .25, 2.95, .60, .20, .02, 6), (.74, -.58, 2.55, .58, .15, -.10, 6), (-1.92, -.05, 1.95, .43, -.17, -.05, 6),
                                  (2.08, .05, 1.60, .42, .20, -.04, 6), (-.42, .72, 3.15, .50, -.05, .05, 6)):
        heap.add(turned_by((ax, ay), 0, x, y, 0)(prism(rng, r, h, n)))
    for x, y, r, tall in ((-.88, -.72, .74, .86), (1.62, -.62, .72, .80), (.02, -1.02, .54, .62), (-2.32, -.42, .42, .42), (-1.72, -.90, .34, .36), (.74, -1.24, .30, .30), (1.12, -1.10, .34, .36), (2.40, -.42, .38, .40), (-.45, -1.32, .20, .20), (-2.62, -.72, .18, .18), (2.12, -1.00, .22, .22)):
        rock(heap, rng, x, y, tall * .30, r * 1.06, r * .90, tall * 1.05, 40 if r > .5 else 24, small=r < .28)
    G.mesh(m, heap, faces_of, ["AL_Cinnabar"], ((.12, -.45, 1.10), (.90, 1.3, 1.25), .08), .021, .34, (.05, .60))
    return m


def sulphur(lo=False):
    m, rng, heap = new(lo), np.random.default_rng(82), G.Heap(BACK)
    for x, y, z, a, b, c, lean in ((.55, .48, 1.42, 1.10, .92, 1.52, (.18, 0)), (-1.05, .30, 1.12, 1.18, .95, 1.22, (-.08, 0)), (.30, -.48, .86, 1.12, .82, 1.06, (.10, -.05)), (1.48, .02, .74, .86, .78, 1.00, (.2, 0)), (1.98, .42, .95, .66, .58, .82, (.1, 0)),
                                   (-2.15, .05, .46, .66, .56, .62, (0, 0)), (-1.22, -.74, .44, .80, .52, .62, (0, 0)), (1.92, -.62, .42, .66, .52, .60, (0, 0)), (2.52, -.10, .42, .44, .44, .52, (0, 0)), (-.32, -1.08, .28, .58, .36, .44, (0, 0)),
                                   (.52, -1.36, .13, .27, .20, .22, (0, 0)), (1.25, -1.16, .22, .46, .30, .32, (0, 0)), (-2.32, -.62, .16, .30, .24, .22, (0, 0)), (2.62, -.72, .12, .22, .20, .18, (0, 0)), (-2.72, -.20, .16, .24, .22, .24, (0, 0))):
        rock(heap, rng, x, y, z * (1.12 if a > .6 else .86), a * 1.07, b * 1.12, c * (1.36 if a > .6 else 1.08), 58 if a > .8 else 40 if a > .4 else 24, .065, a < .29, lean)
    G.mesh(m, heap, faces_of, ["AL_Sulphur", "AL_Ore"], ((.2, -.5, 1.2), (1.3, 1.5, 1.2), .08), .0115, .36, (.18, .46))
    return m


def salt(lo=False):
    """A heap of small blunt crystals grown into one another over a hidden core."""
    m, rng, heap = new(lo), np.random.default_rng(83), G.Heap(BACK)
    rock(heap, rng, 0, .20, .25, 1.40, .70, 1.95, 16, .05)
    n = 84
    for i in range(n):
        f = math.sqrt((i + .5) / n)
        a = i * 2.39996
        z = 3.45 * (1 - f ** 1.15) * rng.uniform(.88, 1.10)
        s = rng.uniform(.36, .60) * (1.12 - .36 * f)
        x, y = 2.42 * f * math.cos(a) * rng.uniform(.92, 1.06), .08 + 1.18 * f * math.sin(a)
        heap.add(turned_by((rng.uniform(-.5, .5), rng.uniform(-.5, .5)), rng.uniform(0, 6), x, y, z + s * .30)(chunk(rng, (s, s * .95, s * 1.04), 32, .045)), y > .55 or s < .44)
    for i in range(9):                                            # a few fallen off
        a = math.radians(190 + 160 * i / 8)
        s = rng.uniform(.15, .25)
        heap.add(turned_by((0, 0), rng.uniform(0, 6), 2.62 * math.cos(a), .05 + 1.38 * math.sin(a), s * .6)(chunk(rng, (s, s, s), 20, .05)), True)
    G.mesh(m, heap, faces_of, ["AL_SaltCrystal"], ((0, -.8, 1.4), (1.3, 1.4, 1.3), .20), .0095, .24, (.33, .26))
    m.soft = .26                                                  # light goes through it: its crevices stay pale
    return m


def strips(m, prof, seg, mat, warp=lambda a, r, z: (r, z), o=(0, 0, 0)):
    """prof = [[(radius, z) ...] ...]: each strip smooth in itself, an edge between two strips; warp bends the round (a spout)."""
    seg, o = seg // 2 if m.lo else seg, np.array(o, float)
    for strip in prof:
        q = strip[::2] + ([strip[-1]] if len(strip) % 2 == 0 else []) if m.lo and len(strip) > 4 else strip
        at = lambda r, z, t: (lambda w: np.array((w[0] * math.cos(t), w[0] * math.sin(t), w[1])))(warp(t, r, z))
        G = [[at(r, z, 2 * math.pi * k / seg) for k in range(seg + 1)] for r, z in q]
        N = []
        for i in range(len(q)):
            row = []
            for k in range(seg + 1):
                along = G[min(i + 1, len(q) - 1)][k] - G[max(i - 1, 0)][k]
                t = 2 * math.pi * k / seg
                w0, w1 = warp(t - .03, *q[i]), warp(t + .03, *q[i])
                rr = max(w0[0], 1e-3)
                rnd = np.array((max(w1[0], 1e-3) * math.cos(t + .03) - rr * math.cos(t - .03), max(w1[0], 1e-3) * math.sin(t + .03) - rr * math.sin(t - .03), w1[1] - w0[1]))
                n = np.cross(rnd, along)
                row.append(n / max(1e-9, np.linalg.norm(n)))
            N.append(row)
        long, s = 0.0, [0.0]
        for a, b in zip(q, q[1:]):
            long += math.hypot(b[0] - a[0], b[1] - a[1])
            s.append(long)
        wrap = max(1, round(2 * math.pi * max(r for r, _ in q) / T.INFO[mat]["tile"])) * T.INFO[mat]["tile"]
        for i in range(len(q) - 1):
            for k in range(seg):
                c = [(i, k), (i, k + 1), (i + 1, k + 1), (i + 1, k)]
                c = c[1:] if q[i][0] < 1e-6 else c[:3] if q[i + 1][0] < 1e-6 else c
                m.poly([G[a][b] + o for a, b in c], [N[a][b] for a, b in c], [(wrap * b / seg, s[a]) for a, b in c], mat)


def crucible(lo=False):
    """A thick clay pot with a poured lip, a heavy band, four block feet and two brass rings."""
    m, rng = new(lo), np.random.default_rng(84)
    clay, way = "AL_CrucibleClay", math.radians(236)

    def lip(a, r, z):
        d = (a - way + math.pi) % (2 * math.pi) - math.pi
        k = math.exp(-(d / .24) ** 2) * min(1, max(0, (z - 1.35) / .8)) if r > .3 else 0
        return r + .36 * k, z - .13 * k * (1 if z > 1.95 else 0)
    strips(m, [[(0, .26), (.70, .26)], [(.70, .26), (.78, .30)], [(.78, .30), (.98, .56), (1.09, .95), (1.13, 1.30), (1.12, 1.56)], [(1.12, 1.56), (1.22, 1.60)], [(1.22, 1.60), (1.27, 1.66)],
               [(1.27, 1.66), (1.31, 2.14)], [(1.31, 2.14), (1.25, 2.22)], [(1.25, 2.22), (1.02, 2.22)], [(1.02, 2.22), (.96, 2.15)], [(.96, 2.15), (.90, 1.5), (.78, .95), (.5, .62), (0, .55)]], 48, clay, lip)
    for k in range(4):
        d = 90 * k
        c = np.array(W.at(.90, d, .285))
        m.box(tuple(c), (.23, .20, .28), clay, rng, .05, frame=W.facing(d), taper=1.18)
    for sg in (-1, 1):
        m.box((sg * 1.33, 0, 1.66), (.10, .19, .27), BRASS, rng, .045)
        ring = [(sg * (1.45 + .05 * math.sin(t)), .26 * math.sin(t), 1.36 + .28 * math.cos(t), .062) for t in np.linspace(0, 2 * math.pi, 9 if lo else 21)]
        X.tube(m, ring, 10, BRASS, (sg * 1.0, 0, 0))
    return m


def mortar(lo=False):
    m, stone = new(lo), "AL_MortarStone"
    strips(m, [[(0, 0), (.80, 0)], [(.80, 0), (.86, .05)], [(.86, .05), (.86, .24)], [(.86, .24), (.80, .31), (.72, .36)], [(.72, .36), (.96, .60), (1.10, .92), (1.18, 1.30)], [(1.18, 1.30), (1.27, 1.33)], [(1.27, 1.33), (1.32, 1.39), (1.33, 1.62), (1.30, 1.74)],
               [(1.30, 1.74), (1.23, 1.79)], [(1.23, 1.79), (1.08, 1.79)], [(1.08, 1.79), (1.02, 1.73)], [(1.02, 1.73), (.92, 1.2), (.70, .80), (.35, .60), (0, .55)]], 44, stone)
    foot, way = np.array((-.30, -.05, .72)), np.array((.62, .10, 1.0))                # the pestle leans on the rim
    prof = [(0, 0), (.26, .03), (.38, .18), (.38, .42), (.33, .80), (.26, 1.50), (.23, 2.05), (.25, 2.16), (.34, 2.24), (.39, 2.40), (.36, 2.58), (.24, 2.72), (0, 2.76)]
    blown(m, [(*(foot + way / np.linalg.norm(way) * z), r) for r, z in X.curve(prof, 1 if lo else 3)], 24, stone, (0, 1.0, 0))
    return m


def drums(lo=False):
    """Three metal drums, one on two."""
    m, r, h = new(lo), 1.10, 1.78
    for x, z, y in ((-1.13, 0, 0), (1.13, 0, .06), (0, h + .012, .03)):
        o = (x, y, z)
        strips(m, [[(0, .07), (r - .05, .07)], [(r - .05, .07), (r - .05, h - .07)], [(r - .05, h - .07), (0, h - .07)]], 40, "AL_LeadSheet", o=o)
        for a, b, k in ((0, .11, .02), (h - .11, h, .02), (h / 2 - .06, h / 2 + .06, .0)):
            q = r + k
            strips(m, [[(r - .12, a), (q - .03, a)], [(q - .03, a), (q, a + .03)], [(q, a + .03), (q, b - .03)], [(q, b - .03), (q - .03, b)], [(q - .03, b), (r - .12, b)], [(r - .12, b), (r - .12, a)]], 40, LIGHT, o=o)
    return m


def blown(m, pts, seg, mat, u=(1.0, 0, 0)):
    """A skin round the line pts [(x, y, z, radius)], its normals true to the changing radius."""
    q = np.array(pts, float)
    seg = seg // 2 if m.lo else seg
    d = np.gradient(q[:, :3], axis=0)
    step = np.linalg.norm(d, axis=1)
    slope = np.gradient(q[:, 3]) / np.maximum(step, 1e-9)
    d /= np.maximum(step, 1e-9)[:, None]
    u, rows, s = np.array(u, float), [], 0.0
    for i in range(len(q)):
        u = u - d[i] * np.dot(u, d[i])
        u /= np.linalg.norm(u)
        v = np.cross(d[i], u)
        s += np.linalg.norm(q[i, :3] - q[i - 1, :3]) if i else 0
        k = 1 / math.sqrt(1 + slope[i] ** 2) if abs(slope[i]) < 40 else 0
        row = []
        for t in range(seg + 1):
            e = u * math.cos(2 * math.pi * t / seg) + v * math.sin(2 * math.pi * t / seg)
            n = e * k - d[i] * slope[i] * k if k else -d[i] * np.sign(slope[i])
            row.append((q[i, :3] + e * q[i, 3], n, (2 * t / seg, s)))
        rows.append(row)
    for i, (a, b) in enumerate(zip(rows[:-1], rows[1:])):
        for t in range(seg):
            c = [a[t], a[t + 1], b[t + 1], b[t]]
            c = c[1:] if q[i, 3] < 1e-6 else c[:3] if q[i + 1, 3] < 1e-6 else c
            m.poly([e[0] for e in c], [e[1] for e in c], [e[2] for e in c], mat)


def ball(c, r, a, b, n):
    """Points of a ball on an upright line, from a to b degrees off its foot."""
    return [(c[0], c[1], c[2] - r * math.cos(t), max(0.0, r * math.sin(t))) for t in np.radians(np.linspace(a, b, n))]


def retort(lo=False):
    """A blown ball whose neck bends over and down (clear glass)."""
    m = new(lo)
    c, r = (-.55, 0, 1.32), 1.25
    body = ball(c, r, 24, 140, 10 if lo else 24)
    neck = X.curve([body[-1], (-.535, 0, 2.50, .655), (-.47, 0, 2.76, .54), (-.33, 0, 3.08, .45), (-.10, 0, 3.46, .385), (.22, 0, 3.83, .34), (.62, 0, 4.09, .30), (1.06, 0, 4.14, .265), (1.50, 0, 3.98, .23), (1.80, 0, 3.45, .20), (1.92, 0, 2.90, .17)], 2 if lo else 5)[1:]
    blown(m, body + neck, 40, CLEAR)
    x, _, z, q = neck[-1]
    blown(m, [(x, 0, z + .02, q), (x + .01, 0, z - .01, q + .05), (x + .02, 0, z - .07, q + .05), (x + .025, 0, z - .10, q), (x + .02, 0, z - .06, q - .06)], 24, CLEAR)
    foot = r * math.sin(math.radians(24))
    strips(m, [[(foot - .02, .20), (foot + .14, .15), (foot + .20, .08), (foot + .16, .01), (0, .01)][::-1]], 40, CLEAR, o=(c[0], 0, 0))
    return m


def bottle(lo=False):
    """The great flask's little sister."""
    m, r = new(lo), 1.15
    c = (0, 0, 1.20)
    b = ball(c, r, 20, 152, 10 if lo else 24)
    at = lambda q, z: (0, 0, c[2] + z * r, q * r)
    blown(m, b + X.curve([b[-1], at(.33, .955), at(.25, 1.06), at(.218, 1.25), at(.212, 1.6), at(.212, 2.06)], 2 if lo else 4)[1:], 40, CLEAR)
    blown(m, [(0, 0, c[2] + 2.06 * r + .075 - .075 * math.cos(t), .212 * r + .01 + .08 * math.sin(t)) for t in np.radians(np.linspace(20, 180, 5 if lo else 9))] + [(0, 0, c[2] + 2.0 * r, .17 * r)], 28, CLEAR)
    foot = r * math.sin(math.radians(20))
    strips(m, [[(foot - .02, .16), (foot + .13, .12), (foot + .17, .06), (foot + .13, .01), (0, .01)][::-1]], 40, CLEAR)
    return m


def drink(lo=False):
    """The gold in a little flask."""
    g = F.gold(True, -.32)                                        # as it was before the great one was opened
    s = 1.15 / F.BALL_R
    m = new(lo)
    m.v, m.n, m.uv, m.f, m.m, m.c, m.mats = [(np.array(v) - F.BALL) * s * .985 + (0, 0, 1.20) for v in g.v], g.n, g.uv, g.f, g.m, g.c, g.mats
    return m


def pelican(lo=False, glass=True):
    """A flask that feeds itself: two arms from its neck back into its belly. Glass and brass are two meshes."""
    m = new(lo)
    c, r = (0, 0, 1.62), 1.18
    if glass:
        b = ball(c, r, 26, 140, 9 if lo else 22)
        blown(m, b + X.curve([b[-1], (0, 0, 2.72, .52), (0, 0, 3.00, .36), (0, 0, 3.40, .30), (0, 0, 3.95, .30)], 2 if lo else 4)[1:], 40, CLEAR)
        for sg in (-1, 1):
            blown(m, [(sg * x, 0, z, q) for x, z, q in X.curve([(.20, 3.38, .20), (.75, 3.42, .20), (1.28, 3.28, .20), (1.52, 2.85, .20), (1.55, 2.30, .20), (1.50, 1.75, .20), (1.30, 1.28, .20), (.92, 1.10, .20)], 2 if lo else 4)], 22, CLEAR, (0, 1.0, 0))
        return m
    strips(m, [[(0, 0), (1.02, 0)], [(1.02, 0), (1.08, .06)], [(1.08, .06), (1.05, .36)], [(1.05, .36), (.98, .43)], [(.98, .43), (.76, .46)], [(.76, .46), (.70, .56)], [(.70, .56), (.5, .56)]], 44, BRASS)
    strips(m, [[(.28, 3.90), (.42, 3.90)], [(.42, 3.90), (.46, 3.94)], [(.46, 3.94), (.46, 4.16)], [(.46, 4.16), (.42, 4.20)], [(.42, 4.20), (.26, 4.20)], [(.26, 4.20), (.22, 4.16)], [(.22, 4.16), (.22, 3.95)]], 32, BRASS)
    for sg in (-1, 1):
        S.lathe(m, (sg * 1.545, 0, 2.30), UP, [(.19, -.16), (.27, -.16), (.30, -.13), (.30, .13), (.27, .16), (.19, .16)], 24, BRASS)
    return m


MAKE = {"Ingots": ingots, "Cinnabar": cinnabar, "Sulphur": sulphur, "Salt": salt, "Crucible": crucible, "Mortar": mortar, "Drums": drums, "Retort": retort, "Bottle": bottle, "Drink": drink,
        "PelicanGlass": pelican, "PelicanBrass": lambda lo: pelican(lo, False)}
GLASSY = ("Retort", "Bottle", "Drink", "PelicanGlass")
# what stands in a niche: (mesh, material instead of its own)
KINDS = {"lead": [("Ingots", None)], "silver": [("Ingots", "AL_SilverSheet")], "gold": [("Ingots", "AL_GoldSheet")], "cinnabar": [("Cinnabar", None)], "sulphur": [("Sulphur", None)], "ore": [("Sulphur", "AL_Ore")],
         "salt": [("Salt", None)], "crucible": [("Crucible", None)], "mortar": [("Mortar", None)], "drums": [("Drums", None)], "retort": [("Retort", None)], "flask": [("Bottle", None)],
         "elixir": [("Bottle", F.GLASS), ("Drink", None)], "pelican": [("PelicanGlass", None), ("PelicanBrass", None)]}
# the hall's three quarters (12-29, the user: "벽 소품도 구역별로 색을 나눠주고"): what a mesh is made of in each, instead of its own
OF = {
    "west": {"Ingots": "AL_SilverSheet", "Cinnabar": "AL_Quartz", "Sulphur": "AL_Quartz", "Salt": "AL_SaltCrystal", "Drums": "AL_SilverSheet", "Retort": "AL_FlaskSilver", "Bottle": "AL_FlaskSilver", "Drink": "AL_DrinkSilver",
             "PelicanGlass": "AL_FlaskSilver", "PelicanBrass": "AL_SilverSheet"},
    "east": {"Ingots": "AL_GoldSheet", "Cinnabar": "AL_Topaz", "Sulphur": "AL_Sulphur", "Salt": "AL_Topaz", "Drums": "AL_GoldSheet", "Crucible": "AL_GoldSheet", "Retort": "AL_FlaskGlass", "Bottle": "AL_FlaskGlass", "PelicanGlass": "AL_FlaskGlass"},
    "north": {"Ingots": "AL_Verdigris", "Cinnabar": "AL_Vitriol", "Sulphur": "AL_Vitriol", "Salt": "AL_Vitriol", "Drums": "AL_Verdigris", "Retort": "AL_FlaskEmerald", "Bottle": "AL_FlaskEmerald", "Drink": "AL_DrinkEmerald",
              "PelicanGlass": "AL_FlaskEmerald"},
}
# a niche: [(kind, x, depth behind the wall's face, turn in degrees, size)]
SETS = {                                                          # a size below 0 = mirrored
    "GoldHoard": [("gold", -1.12, 1.05, 0, .88), ("elixir", 2.32, .95, 0, .92)], "GoldHoardB": [("gold", 1.12, 1.05, 0, -.88), ("elixir", -2.32, .95, 0, .92)],
    "Elixirs": [("pelican", -1.45, 1.05, 0, 1.05), ("elixir", 1.85, 1.10, 0, 1.10)], "Sulphur": [("sulphur", 0, 1.00, 0, 1.10)], "SulphurB": [("sulphur", 0, 1.00, 0, -1.02)],
    "Cinnabar": [("cinnabar", 0, 1.00, 0, 1.12)], "CinnabarB": [("cinnabar", -1.15, 1.00, 0, -.80), ("mortar", 2.32, .95, 200, .84)],
    "Melting": [("crucible", -1.45, .95, 0, 1.06), ("mortar", 1.85, 1.05, 0, 1.0)], "MeltingB": [("crucible", 1.62, 1.06, 25, 1.02), ("cinnabar", -1.80, 1.00, 0, .60)],
    "SilverHoard": [("silver", 1.12, 1.05, 0, -.88), ("flask", -2.32, .95, 0, .92)], "Glasses": [("retort", -1.05, 1.05, 0, 1.12), ("flask", 2.15, 1.10, 0, 1.0)], "GlassesB": [("pelican", 1.72, 1.05, 0, 1.0), ("retort", -1.98, 1.05, 0, .80)],
    "Salt": [("salt", 0, 1.00, 0, 1.12)], "SaltB": [("salt", 1.12, 1.00, 0, -.80), ("mortar", -2.34, .95, 0, .80)],
    "LeadHoard": [("lead", 0, 1.05, 0, 1.08)], "Drums": [("drums", -1.20, 1.10, 0, .98), ("ore", 2.36, .95, 0, .40)], "Ore": [("ore", 0, 1.00, 0, 1.08)], "OreB": [("ore", -1.25, 1.00, 0, -.76), ("lead", 2.32, 1.00, 0, .43)],
}
HEAPS = ("cinnabar", "sulphur", "ore", "salt")                                     # pressed a little flat, so that they end before the shelf does
TALL = {"cinnabar": 1.28, "salt": 1.12, "sulphur": 1.04}              # heaped higher in the niches than on the sheet (concept C fills them)
# by bay (0 = just east of north, clockwise, 18 degrees each) and storey (1 = floor 3.6 m, 2 = 17.6 m)
WHERE = {(1, 1): "GoldHoard", (2, 1): "Sulphur", (3, 1): "Elixirs", (4, 1): "Cinnabar", (5, 1): "Melting", (6, 1): "CinnabarB", (7, 1): "SaltB", (8, 1): "Drums",
         (18, 1): "GoldHoardB", (17, 1): "SilverHoard", (16, 1): "Elixirs", (15, 1): "Glasses", (14, 1): "Salt", (13, 1): "GlassesB", (12, 1): "LeadHoard", (11, 1): "Ore",
         (1, 2): "Elixirs", (2, 2): "GoldHoardB", (3, 2): "SulphurB", (4, 2): "MeltingB", (5, 2): "Cinnabar", (6, 2): "Melting", (7, 2): "OreB", (8, 2): "LeadHoard",
         (18, 2): "Sulphur", (17, 2): "GoldHoard", (16, 2): "SaltB", (15, 2): "SilverHoard", (14, 2): "Glasses", (13, 2): "Salt", (12, 2): "Drums", (11, 2): "OreB"}


# ------------------------------------------------------------------ the set

def clear_glass():
    """The amber glass's picture without its colour, and thinner."""
    path = os.path.join(HERE, "textures", CLEAR + ".png")
    img = F.paint(path, streaks=.35)
    n = img.size[0]
    a = np.empty(n * n * 4, np.float32)
    img.pixels.foreach_get(a)
    bpy.data.images.remove(img)
    a = a.reshape(n, n, 4)
    y, x = np.mgrid[-1:1:n * 1j, -1:1:n * 1j]
    r = np.hypot(x, y)
    lum = a[..., :3] @ np.array((.35, .50, .15), np.float32)
    shine = np.clip((lum - .84) * 9, 0, 1)
    lum = np.clip(.26 + .74 * lum, 0, 1)
    out = np.stack([lum * .985, lum * .97, lum * .99, np.clip(np.interp(r, (0, .5, .75, .88, .96, 1), (.34, .38, .52, .76, .88, .92)) + .6 * shine, 0, 1)], -1)
    pic = bpy.data.images.new(CLEAR, n, n, alpha=True)
    pic.alpha_mode = "CHANNEL_PACKED"
    pic.pixels.foreach_set(np.ascontiguousarray(np.clip(out, 0, 1), np.float32).ravel())
    pic.filepath_raw, pic.file_format = path, "PNG"
    pic.save()
    F.see_through(CLEAR, pic, (.90, .90, .92, 1))


def build(lo=False):
    """The meshes, each as a hidden object at 0."""
    PARTS.clear()
    if F.GLASS not in bpy.data.materials:
        F.stuff()
    clear_glass()
    made = {n: f(lo) for n, f in MAKE.items()}
    ground = S.new(lo)
    ground.poly([(-9, -9, 0), (9, -9, 0), (9, 9, 0), (-9, 9, 0)], [UP] * 4, [(0, 0)] * 4, "AL_WallOuter")
    dull = [n for n in made if n not in GLASSY]
    spot = {n: np.array((20.0 * i, 0, 0)) for i, n in enumerate(dull)}
    al_ao.bake([(made[n], spot[n]) for n in dull], "al_props_" + ("far" if lo else "near"), lo, [(ground, spot[n]) for n in dull], 1.0, .30)
    for n in dull:
        m = made[n]
        for j, c in enumerate(m.c):
            g = 1.0
            if m.grad:
                z0, z1, a, b = m.grad
                g = a + (b - a) * min(1, max(0, (m.v[j][2] - z0) / (z1 - z0)))
            m.c[j] = float(c ** getattr(m, "soft", 1.0) * g * m.tone.get(tuple(np.round(m.n[j], 3)), 1.0))
    for n, m in made.items():
        PARTS[n] = m.object("AL_Prop_" + n + ("_LOD1" if lo else ""))
        PARTS[n].hide_render = True


def put(kind, matrix):
    """One kind set down: linked copies, a changed material on the object (in the hall: its quarter's, OF)."""
    out = []
    x, y = matrix.translation[0], matrix.translation[1]
    here = None if math.hypot(x, y) < 30 else OF["north" if y > 19 else "west" if x < 0 else "east"]
    for mesh, mat in KINDS[kind]:
        mat = here.get(mesh, mat) if here else mat
        ob = bpy.data.objects.new(PARTS[mesh].name + "_" + kind, PARTS[mesh].data)
        bpy.context.scene.collection.objects.link(ob)
        ob.matrix_world = matrix
        if mat:
            ob.material_slots[0].link = "OBJECT"
            ob.material_slots[0].material = bpy.data.materials.get(mat) or (T.shaded(mat) if mat in T.INFO else bpy.data.materials.new(mat))      # a crystal or glass of al_mineral.py: only its name, for Unity
        out.append(ob)
    return out


def furnish():
    """Every niche: {(bay, storey): [[objects of one kind] ...]}."""
    from mathutils import Matrix
    out = {}
    for (i, t), name in WHERE.items():
        turn = Matrix.Rotation(-H.STEP * (i + .5), 4, "Z")
        out[i, t] = [put(k, turn @ Matrix.Translation((x, H.FACE + d + (.06 if k in HEAPS else 0), H.TIERS[t] + H.SILL + .004)) @ Matrix.Rotation(math.radians(a), 4, "Z") @ Matrix.Diagonal((s, abs(s) * (.86 if k in HEAPS else 1), abs(s) * TALL.get(k, 1), 1))) for k, x, d, a, s in SETS[name]]
    return out


# ------------------------------------------------------------------ checks and stills

def check(which):
    from mathutils.bvhtree import BVHTree

    def tree(obs):
        v, f = [], []
        for o in obs:
            o.data.calc_loop_triangles()
            f += [[len(v) + i for i in t.vertices] for t in o.data.loop_triangles]
            v += [o.matrix_world @ q.co for q in o.data.vertices]
        return BVHTree.FromPolygons(v, f)
    for lo in [q for q in (False, True) if which in ("check", "far" if q else "near")]:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        T.A.rk.LIB = T.A.LIB
        build(lo)
        tri = {n: (o.data.calc_loop_triangles(), len(o.data.loop_triangles))[1] for n, o in PARTS.items()}
        print("AL_PROPS", "far" if lo else "near", "meshes", sum(tri.values()), tri)
        sets = furnish()
        bpy.context.view_layer.update()
        obs = [o for s in sets.values() for k in s for o in k]
        print("AL_PROPS in the hall:", len(sets), "niches", len(obs), "objects", sum(len(o.data.loop_triangles) for o in obs), "triangles")
        if lo:
            continue
        H.ring(True)
        bpy.context.view_layer.update()
        hall = tree([o for o in bpy.context.scene.objects if o.type == "MESH" and o not in obs and o not in PARTS.values() and not o.hide_render])
        done = set()
        for key, kinds in sets.items():
            if WHERE[key] in done:
                continue
            done.add(WHERE[key])
            wall = [len(hall.overlap(tree(k))) for k in kinds]
            pair = len(tree(kinds[0]).overlap(tree(kinds[1]))) if len(kinds) > 1 else 0
            a = H.STEP * (key[0] + .5)
            out = max(H.FACE - (v.x * math.sin(a) + v.y * math.cos(a)) for k in kinds for o in k for v in (o.matrix_world @ q.co for q in o.data.vertices))
            print("AL_PROPS set", WHERE[key], "cuts the wall", wall, "one another", pair, "out of the wall's face", round(out, 2))


VIEWS = {"east": ((4.0, -17.0, 13.5), (38.5, -7.0, 14.5), 19), "west": ((-4.0, -17.0, 13.5), (-38.5, -7.0, 14.5), 19), "north": ((-6.0, 14.0, 19.0), (-19.5, 38.0, 14.0), 17), "northeast": ((6.0, 14.0, 19.0), (19.5, 38.0, 14.0), 17),
         "south": ((14.0, -6.0, 14.0), (26.0, -34.0, 14.0), 17), "close": ((22.5, -14.5, 11.0), (39.5, -15.0, 9.8), 21)}
# the sheet's own cells (left, top, right, bottom) of A05
CELLS = (("lead", (1235, 85, 1522, 338)), ("silver", (18, 395, 312, 640)), ("gold", (332, 395, 622, 640)), ("salt", (638, 405, 897, 630)), ("cinnabar", (930, 350, 1195, 632)), ("sulphur", (1232, 398, 1506, 622)),
         ("crucible", (30, 695, 308, 990)), ("mortar", (350, 690, 575, 980)), ("retort", (622, 672, 888, 980)), ("pelican", (930, 674, 1172, 982)), ("drums", (1218, 664, 1506, 984)))


def lit(sc):
    for way, watts in (((9, 13, -26), 3.4), ((14, 8, -10), 1.0)):
        s = bpy.data.lights.new("sun", "SUN")
        s.energy, s.angle = watts, .2
        o = bpy.data.objects.new("sun", s)
        sc.collection.objects.link(o)
        o.rotation_euler = Vector(way).to_track_quat("-Z", "Y").to_euler()


def pixels(path):
    img = bpy.data.images.load(path)
    w, h = img.size
    a = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(a)
    return a.reshape(h, w, 4)[::-1]


def sheet(lo):
    """Every cell of the sheet over its own render."""
    from mathutils import Matrix
    sc, cam = T.A.jw._studio(T.k, 400, 400)
    build(lo)
    W.lights(sc, ())
    lit(sc)
    page = pixels(os.path.join(os.path.dirname(T.A.T1), "AL_A05_circles_props.png"))
    tiles = []
    for kind, (x0, y0, x1, y1) in CELLS:
        obs = put(kind, Matrix.Rotation(math.radians({"lead": -40, "silver": -40, "gold": -40}.get(kind, 0)), 4, "Z"))
        bpy.context.view_layer.update()
        P_ = np.array([o.matrix_world @ v.co for o in obs for v in o.data.vertices])
        mid, size = (P_.min(0) + P_.max(0)) / 2, np.ptp(P_, 0)
        e = math.radians(24)
        cam.location = Vector(mid) + Vector((0, -math.cos(e), math.sin(e))) * 40
        cam.data.lens, cam.data.clip_end = 36 * 40 / (max(math.hypot(size[0], size[1] * .4), size[2] * math.cos(e) + size[1] * math.sin(e)) * 1.03), 400
        cam.rotation_euler = (Vector(mid) - cam.location).to_track_quat("-Z", "Y").to_euler()
        path = os.path.join(OUT, "_cell.png")
        sc.render.filepath = path
        bpy.ops.render.render(write_still=True)
        mine = pixels(path)[..., :3].copy()
        bpy.data.images.remove(bpy.data.images["_cell.png"])
        for o in obs:
            o.hide_render = True
        c = page[y0:y1, x0:x1, :3]
        k = 380 / max(c.shape[:2])
        h, w = int(c.shape[0] * k), int(c.shape[1] * k)
        ref = np.ones((400, 400, 3), np.float32)
        t, l = (400 - h) // 2, (400 - w) // 2
        ref[t:t + h, l:l + w] = c[(np.arange(h) / k).astype(int)][:, (np.arange(w) / k).astype(int)]
        tiles.append(np.concatenate([ref, mine], 0))
    os.remove(path)
    tiles.append(np.ones_like(tiles[0]))
    full = np.concatenate([np.concatenate(tiles[:6], 1), np.concatenate(tiles[6:], 1)], 0)
    h, w = full.shape[:2]
    img = bpy.data.images.new("sheet", w, h)
    img.pixels.foreach_set(np.ascontiguousarray(np.concatenate([full, np.ones((h, w, 1), np.float32)], -1)[::-1], np.float32).ravel())
    img.filepath_raw, img.file_format = os.path.join(OUT, ("far_" if lo else "") + "sheet.png"), "PNG"
    img.save()


def shoot(what):
    lo, what = what.startswith("far_"), what.replace("far_", "")
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    T.A.rk.LIB = T.A.LIB
    if what == "sheet":
        return sheet(lo)
    V = Vector
    sc, cam = T.A.jw._studio(T.k, 1400, 900)
    H.ring(True)
    for q in (X, S, W, P, F):
        q.build(True)
    build(lo)
    furnish()
    T.mood(sc)
    W.lights(sc, (((-34, -8, 22), (-22, 12, 4), (.78, .85, 1.0), 9000, 8), ((26, -20, 27), (20, -2, 12), (1.0, .74, .62), 9000, 8), ((14, 28, 20), (19, 12, 9), (1.0, .78, .60), 6500, 8),
                  ((-14, 6, 30), (-3, 20, 17), (1.0, .80, .52), 7000, 8), ((-9, 24, 27), (0, 37, 17), (1.0, .72, .38), 5000, 7), ((-8, 25, 8), (0, 35, 4), (1.0, .74, .42), 3500, 6),
                  ((-14, -14, 12), (-18, 0, 3), (.86, .88, 1.0), 3500, 6),
                  # the zones' light on the walls: silver west, red east, gold north, lead south
                  ((-10, -6, 24), (-38, -6, 13), (.80, .88, 1.0), 9000, 9), ((10, -6, 24), (38, -6, 13), (1.0, .66, .54), 9000, 9), ((-8, 18, 26), (-20, 38, 13), (1.0, .78, .42), 6500, 8), ((8, 18, 26), (20, 38, 13), (1.0, .76, .42), 6500, 8),
                  ((8, -12, 24), (24, -34, 13), (.92, .86, .92), 6000, 8)))
    bpy.ops.mesh.primitive_plane_add(size=86, location=(0, 0, F.FLOOR))
    ob = bpy.context.object
    for d in ob.data.uv_layers[0].data:
        d.uv = d.uv * 86
    ob.data.materials.append(T.A.rk._material(bpy, "AL_Slag", T.INFO["AL_Slag"]))
    eye, to, lens = VIEWS[what]
    cam.data.lens, cam.location = lens, V(eye)
    cam.rotation_euler = (V(to) - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, ("far_" if lo else "") + what + ".png")
    bpy.ops.render.render(write_still=True)
    if what == "close" and not lo:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "al_props.blend"), compress=True)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1]
    check(a) if a in ("check", "near", "far") else shoot(a)
