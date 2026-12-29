"""The things that stand where the two lanes meet (R1202, the user's pick of 2026-12-27; dressed on their word of 12-29: "왕실 옷방 구조는 지금으로 가고, 아직
그래픽이 입혀지지 않은 곳만 입혀줘"): the dressing table's round tray with its powder jar, the two scent bottles, the jewel cushion, the scepters, the porches they
lie on, the screen on the earring chest and the boards over the chests' old notches.

    python meets.py     Assets/Resources/RoyalWardrobe/Models/meets.fbx, Models/LOD/meets_LOD1.fbx and their lines in dressing.txt

It needs bpy, numpy and scipy and nothing outside the repository: the scent bottle, its bulb, the scepter's rod and orb and the pearls' surface are taken out of the
room's own course.fbx (the generated pieces the user saw), the rest is joinery and turning by rule (shapes.py) with the room's tiles. The sizes are the grey box's
(RoyalWardrobeRules.Meets.cs, RoyalWardrobeBuilder.Meets.cs): what is walked on lies within 5 cm of the colliders.

Frame, as in unity.py: x east, y up, z south. A bottle's nozzle looks north (-z) in its own frame; so do the scepters' far ends.
"""

import math
import os
import tempfile

os.environ.setdefault("RW_WORK", os.path.join(tempfile.gettempdir(), "wardrobe_work"))  # where.py makes its folder there

import bpy
import numpy as np
from mathutils import Vector
from mathutils.geometry import tessellate_polygon

import soup as S
import unity_fbx as U
from shapes import METRES, about, arc, ball, board, caps, facing, far, fine, flat, level, near, put, run, spun, total, tube, turned
from where import REPO

GAME = os.path.join(REPO, "Assets/Resources/RoyalWardrobe")
TOP = 7.2
TRAY_Z, TRAY_R, TRAY_THICK, JAR_R, JAR_TALL = 41.2, 4.4, 0.4, 0.6, 0.95
CUSHION_Z, CUSHION_R, CUSHION_THICK = 62.4, 2.6, 0.8
BOTTLE_R, BOTTLE_TALL, BULB_UP, BULB_BACK, BULB_R = 0.45, 1.25, 0.36, 1.15, 0.36
LANE_X, CHEST_HALF, CHEST_IN, RIM, RIM_LOW, RAIL_THICK, END_THICK, DOOR, THIRD_DOOR = 7.5, 3.5, 3.1, 1.2, 0.35, 0.3, 0.4, 0.8, 0.95
Z1_SECOND, Z0_THIRD = (58.4, 56.9), (67.9, 64.9)  # west, east
PORCH_OUT, PORCH_IN, PORCH_DEEP, PORCH_THICK, SCREEN_Z0 = 1.7, 0.9, 1.7, 0.5, 54.8
ROD_R, ROD_Y, ROD_LONG, ROD_YAW = 0.75, 6.7, (5.526, 6.254), (65.77, -56.40)
OLD_NOTCH, OLD_PIT = 1.0, 2.45
MARK = "# written by ArtSource/PawnRush/RoyalWardrobe/join/meets.py from here on"

# ---------------------------------------------------------------- pieces out of the room's own models

_book = {}


def piece(name):
    """[(material, soup)] of a model of course.fbx, or of its far copy"""
    book = fine("course.fbx", "LOD/course_LOD1.fbx")
    if book not in _book:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=os.path.join(GAME, "Models", book))
        have = _book[book] = {}
        for o in bpy.data.objects:
            if o.type != "MESH" or o.name.split(".")[0] not in ("perfume", "bulb", "scepter_W", "earring"):
                continue
            me = o.data
            me.calc_loop_triangles()
            m = np.array(o.matrix_world)
            t = np.array([list(k.loops) for k in me.loop_triangles])
            vert = np.array([l.vertex_index for l in me.loops])
            co = np.array([v.co for v in me.vertices]) @ m[:3, :3].T + m[:3, 3]
            no = np.array([c.vector for c in me.corner_normals]) @ np.linalg.inv(m[:3, :3])
            no /= np.linalg.norm(no, axis=1, keepdims=True)
            uv = np.array([d.uv for d in me.uv_layers[0].data])
            turn = lambda v: np.stack([v[..., 0], v[..., 2], -v[..., 1]], -1).astype(np.float32)  # noqa: E731
            mi = np.array([me.polygons[k.polygon_index].material_index for k in me.loop_triangles])
            have[o.name.split(".")[0]] = [
                (mat.name.split(".")[0].replace("RW | ", "").replace(" ", "_"), S.Soup(turn(co[vert[t[mi == i]]]), turn(no[t[mi == i]]), uv[t[mi == i]].astype(np.float32)))
                for i, mat in enumerate(me.materials)
            ]
    return _book[book][name]


def plain(parts, slot, uv):
    """a shape by rule in one colour of a picture: every corner at the same place of it"""
    return [(slot, S.Soup(s.P, s.N, np.broadcast_to(np.float32(uv), s.UV.shape).copy())) for _, s in parts]


def spot(name, where_):
    """the place in the picture of the triangle of a piece that lies nearest to a point"""
    with far(False):
        slot, s = piece(name)[0]
    k = np.linalg.norm(s.P.mean(1) - np.array(where_), axis=1).argmin()
    return slot, s.UV[k].mean(0)


def pearl(r, at, n=None):
    slot, uv = spot("earring", (0.35, -0.2, 0.35))
    return plain(ball(r, at, "brass", n or fine(12, 6)), slot, uv)


def gem(r, at, n=None):
    slot, uv = spot("scepter_W", ORB_RED)
    return plain(ball(r, at, "brass", n or fine(10, 6)), slot, uv)


ORB_RED = (0.45, 0.55, -5.75)

# ---------------------------------------------------------------- flat round work


def ring_line(r, n, at=(0, 0), start=0.0):
    a = start + np.linspace(0, 2 * math.pi, n, endpoint=False)
    return [(at[0] + r * math.sin(t), at[1] + r * math.cos(t)) for t in a]


def plate(outline, holes, y, tile, up=True):
    """a level face of any outline (x, z) with holes"""
    rings = [outline] + list(holes)
    p = np.array([q for r in rings for q in r], float)
    t = np.array(tessellate_polygon([[Vector((x, z, 0)) for x, z in r] for r in rings]))
    P = np.stack([p[:, 0], np.full(len(p), y), p[:, 1]], 1)[t]
    n = np.float32([0, 1 if up else -1, 0])
    return [(tile, facing(S.Soup(P.astype(np.float32), np.broadcast_to(n, P.shape).copy(), (p[t] / METRES[tile]).astype(np.float32))))]


def annulus(r0, r1, y, tile, n):
    return plate(ring_line(r1, n), [ring_line(r0, n)], y, tile)


def star(points, out, inn, start=0.0):
    a = start + np.linspace(0, 2 * math.pi, 2 * points, endpoint=False)
    return [((out if i % 2 == 0 else inn) * math.sin(t), (out if i % 2 == 0 else inn) * math.cos(t)) for i, t in enumerate(a)]


def leg(top, flare):
    """a turned walnut leg with gilt rings from the hall's floor to `top`, as thick as the grey one"""
    knop = 0.55 * top
    out = turned(
        [(1.0, 0), (1.0, 0.16), (0.9, 0.24), (0.72, 0.3), (0.6, 0.42), (0.46, 0.62), (0.40, 0.9), (0.43, 1.6), (0.45, 2.4), (0.40, knop - 0.35), (0.44, knop - 0.12), (0.64, knop + 0.06), (0.70, knop + 0.25), (0.64, knop + 0.44)]
        + [(0.44, knop + 0.62), (0.38, knop + 0.85), (0.43, top - 1.5), (0.45, top - 0.75), (0.56, top - 0.52), (flare * 0.72, top - 0.28), (flare, top - 0.1), (flare, top)],
        "walnut", n=fine(28, 10),
    )
    for r, y, h in ((0.98, 0.17, 0.07), (0.47, 0.62, 0.05), (0.46, knop - 0.16, 0.05), (0.72, knop + 0.25, 0.05), (0.46, knop + 0.64, 0.05), (0.47, top - 0.74, 0.05)):
        out += hoop(r, y, h)
    return out


def hoop(r, y, h, tile="brass", n=None):
    """a gilt band round a turned thing"""
    return turned([(r - 0.05, y - h), (r + 0.02, y - 0.7 * h), (r + 0.035, y), (r + 0.02, y + 0.7 * h), (r - 0.05, y + h)], tile, n=n or fine(28, 10))


# ---------------------------------------------------------------- the tray


def tray():
    n = fine(96, 32)
    y, r = TOP, TRAY_R
    rose, band = star(8, 2.75, 1.25), (3.25, 3.32, 3.72, 3.79)
    # An eight-pointed star of blue lies round the jar, edged with brass, a blue band between two brass fillets round it: inlay, all in one plane.
    wide = star(8, 2.90, 1.30)
    out = plate(ring_line(band[0], n), [wide], y, "marble_cream") + plate(wide, [rose], y, "brass") + plate(rose, [], y, "ink")
    out += annulus(band[0], band[1], y, "brass", n) + annulus(band[1], band[2], y, "ink", n) + annulus(band[2], band[3], y, "brass", n) + annulus(band[3], 4.16, y, "marble_cream", n)
    # The gilt rim is level with the floor: a flat edge that rounds over, a hollow, a bead.
    prof = [(4.16, y), (4.36, y), (4.44, y - 0.03), (4.48, y - 0.09), (4.44, y - 0.15), (4.36, y - 0.18), (4.36, y - 0.24), (4.42, y - 0.28), (4.44, y - 0.33), (4.40, y - 0.38), (4.30, y - TRAY_THICK)]
    out += turned(prof[::-1], "brass", n=n, round_=False, crease=60)
    out += turned([(1.0, y - TRAY_THICK - 0.12), (2.6, y - TRAY_THICK - 0.06), (4.30, y - TRAY_THICK)], "walnut_dark", n=n, round_=False)
    out += leg(y - TRAY_THICK - 0.05, 1.1)
    # Pearls hang from the rim on little gold caps, small ones in swags between them.
    count = 32
    at = lambda a, rr, yy: (rr * math.sin(a), yy, rr * math.cos(a))  # noqa: E731
    for i in range(count):
        a, big = 2 * math.pi * i / count, i % 2 == 0
        size = 0.135 if big else 0.10
        drop = y - TRAY_THICK - (0.10 if big else 0.03)
        out += pearl(size, at(a, r - 0.06, drop - size))
        if near():
            out += turned([(0.075, -0.02), (0.06, 0.03), (0.022, 0.06), (0.02, 0.16)], "brass", at(a, r - 0.06, drop), 8)
        if near() and big:
            b = 2 * math.pi * (i + 2) / count
            line = [at(a + (b - a) * u, r - 0.02, y - 0.36 - 0.30 * 4 * u * (1 - u)) for u in np.linspace(0, 1, 9)]
            out += tube(line, 0.022, "brass", n=5)
    return out + jar()


def jar():
    """the powder jar in its middle: cream porcelain with gold bands and a wine-red one, a domed lid, a pearl for its knob"""
    y, r, b = TOP, JAR_R, JAR_TALL * 0.7
    m = fine(36, 14)
    out = turned([(r - 0.06, 0), (r, 0.05), (r + 0.015, 0.2), (r + 0.015, b - 0.16), (r - 0.01, b - 0.04), (r - 0.05, b)], "marble_cream", (0, y, 0), m)
    k = r + 0.018
    out += put(hoop(k, 0.05, 0.05, n=m) + hoop(k + 0.006, 0.20, 0.025, n=m) + hoop(k + 0.006, 0.48, 0.025, n=m), (0, y, 0))
    out += turned([(k, 0.22), (k + 0.012, 0.23), (k + 0.012, 0.45), (k, 0.46)], "claret", (0, y, 0), m, False)
    for i in range(12):
        a = 2 * math.pi * i / 12
        if near():
            out += put(ball(0.05, (0, 0, 0), "brass", 8), ((k + 0.01) * math.sin(a), y + 0.34, (k + 0.01) * math.cos(a)))
    h = JAR_TALL - b
    out += turned([(r + 0.03, 0), (r + 0.07, 0.03), (r + 0.06, 0.08), (r - 0.05, 0.13), (r - 0.22, 0.22), (0.2, h - 0.02), (0.0, h)], "marble_cream", (0, y + b, 0), m)
    out += put(hoop(r + 0.055, 0.05, 0.04, n=m), (0, y + b, 0))
    out += turned([(0.17, 0), (0.18, 0.03), (0.09, 0.05), (0.11, 0.09)], "brass", (0, y + JAR_TALL - 0.03, 0), fine(16, 8))
    return out + pearl(0.15, (0, y + JAR_TALL + 0.15, 0), fine(16, 8))


# ---------------------------------------------------------------- the scent bottles


def scent():
    """the maids' bottle (kit.py `bottle`) as big as the grey one, about its foot; its nozzle is drawn out so that one sees which way it blows"""
    k, tall = BOTTLE_R / 1.49, BOTTLE_TALL / 3.8
    out = [(m, s) for m, s in piece("perfume") if m != "brass"]  # the brass: a cup for a light it does not have here
    out = put(out, (0, 3.2 * tall, 0), (k, tall, k))
    out = [(m, S.Soup(s.P + np.float32([0, 0, -0.7 * k]), s.N, s.UV)) for m, s in out]  # its middle over the foot's
    y = NOZZLE[1]
    out += spun(turned([(0.05, 0), (0.05, 0.16), (0.075, 0.2), (0.06, 0.24), (0.085, 0.32), (0.13, 0.40), (0.135, 0.42), (0.10, 0.415), (0.04, 0.36), (0.0, 0.34)], "brass", n=fine(16, 8)), about("x", -90), (0, y, NOZZLE[2] + 0.40))
    return out


NOZZLE = (0, 1.06, -0.62)  # its mouth: the puff starts there (RoyalWardrobeDrops)


def scent_hose():
    """from the bulb up the back into the head: stands still while the bottle swells and the bulb is squeezed"""
    back, r = BULB_BACK - BULB_R, 0.05
    p = [np.array(q, float) for q in ((0, BULB_UP, back + 0.02), (0, BULB_UP + 0.02, back - 0.16), (0, 0.62, back - 0.24), (0, 0.98, back - 0.26), (0, 1.12, back - 0.42), (0, 1.07, 0.12))]
    line = [catmull(p, t) for t in np.linspace(0, len(p) - 1, fine(22, 8))]
    out = tube(line, r, "brass", n=fine(10, 5))
    return out + spun(hoop(0.085, 0, 0.05, n=fine(14, 6)), about("x", 90), (0, BULB_UP, back + 0.0))


def catmull(p, t):
    i = min(int(t), len(p) - 2)
    u = t - i
    a, b, c, d = p[max(i - 1, 0)], p[i], p[i + 1], p[min(i + 2, len(p) - 1)]
    return 0.5 * (2 * b + (c - a) * u + (2 * a - 5 * b + 4 * c - d) * u * u + (3 * b - a - 3 * c + d) * u**3)


def scent_bulb():
    k = BULB_R / 0.86
    return spun(put(piece("bulb"), (0, -0.03 * k, 0), k), about("x", -90))


# ---------------------------------------------------------------- the cushion


def cushion():
    y, r, n = TOP, CUSHION_R, fine(48, 24)
    ends = [(x, CUSHION_Z - z) for x, z in (rod_at(lane, ROD_LONG[lane]) for lane in (0, 1))]
    out = []
    # The top: velvet quilted in squares set on their corners, a gold button wherever the seams cross; its crests on the floor one walks on, its seams 5 cm under it.
    wide, m = 0.74, fine(5, 2)
    c = int(math.ceil(2 * r / wide)) + 1
    g = np.arange(-c * m, c * m + 1) / m
    u, v = np.meshgrid(g, g, indexing="ij")
    x, z = (u - v) * wide / 2, (u + v) * wide / 2

    def height(x, z):
        a, b = (x + z) / wide, (z - x) / wide
        h = np.sqrt(np.abs(np.sin(math.pi * a) * np.sin(math.pi * b)))
        d = np.hypot(x, z)
        return y + 0.012 - 0.055 * (1 - h) * np.clip((r - d) / 0.25, 0, 1) - 0.05 * np.clip((d - (r - 0.22)) / 0.22, 0, 1) ** 2

    P = np.stack([x, height(x, z), z], -1)
    e = 0.02
    N = np.stack([(height(x - e, z) - height(x + e, z)) / (2 * e), np.ones_like(x), (height(x, z - e) - height(x, z + e)) / (2 * e)], -1)
    N /= np.linalg.norm(N, axis=-1, keepdims=True)
    # the lid's quilting tile holds one pillow, its button in the corners of the square on its corner (quilt.py): here as there
    T = np.stack([x / wide, z / wide], -1)
    q = lambda A: np.stack([A[:-1, :-1], A[1:, :-1], A[1:, 1:], A[:-1, 1:]], 2).reshape(-1, 4, A.shape[-1])[:, [0, 1, 2, 0, 2, 3]].reshape(-1, 3, A.shape[-1])  # noqa: E731
    s = facing(S.Soup(q(P).astype(np.float32), q(N).astype(np.float32), q(T).astype(np.float32)))
    a = 2 * math.pi * np.arange(n) / n
    for t in a:  # cut round: as many straight cuts as the side has faces
        s = s.clip(r * math.cos(math.pi / n) - (s.P[..., 0] * math.sin(t + math.pi / n) + s.P[..., 2] * math.cos(t + math.pi / n)))
    out.append(("quilt", s))
    if near():
        for i in range(-c, c + 1):
            for j in range(-c, c + 1):
                bx, bz = (i - j) * wide / 2, (i + j) * wide / 2
                if math.hypot(bx, bz) < r - 0.3 and not any(math.hypot(bx - e[0], bz - e[1]) < 0.86 for e in ends):
                    out += turned([(0.055, -0.03), (0.05, 0.0), (0.03, 0.02), (0.0, 0.026)], "brass", (bx, y - 0.04, bz), 7)
    # The side bulges, gathered into the cord round its middle.
    gathers = 36
    ruck = lambda p: p * np.stack([1 + 0.010 * np.cos(gathers * np.arctan2(p[:, 0], p[:, 2])) * np.clip((y - p[:, 1]) / 0.12, 0, 1)], 1) ** np.array([1, 0, 1])  # noqa: E731
    e0 = y - 0.038
    for prof in ([(r + 0.13, y - 0.42), (r + 0.17, y - 0.30), (r + 0.13, y - 0.14), (r + 0.06, y - 0.065), (r, e0)], [(r - 0.35, y - CUSHION_THICK), (r - 0.02, y - 0.74), (r + 0.13, y - 0.60), (r + 0.17, y - 0.48), (r + 0.13, y - 0.42)]):
        side = turned(prof, "claret", n=fine(gathers * 3, 24))
        out += [(k, s.moved(ruck)) for k, s in side] if near() else side
    out += rope(r + 0.17, y - 0.42, 0.058)
    out += rope(r + 0.045, y - 0.05, 0.03) if near() else []
    # A gilt dish carries it.
    out += turned([(0.7, y - 1.0), (1.9, y - 0.94), (2.36, y - 0.84), (2.42, y - 0.79), (2.36, y - 0.75), (2.2, y - 0.77)], "brass", n=fine(56, 20))
    out += leg(y - CUSHION_THICK - 0.18, 0.9)
    for i in range(4):
        t = math.pi * (0.25 + 0.5 * i)
        out += tassel(((r + 0.21) * math.sin(t), y - 0.46, (r + 0.21) * math.cos(t)))
    for lane in (0, 1):
        x, z = rod_at(lane, ROD_LONG[lane])
        out += spun(socket(), rod_turn(lane), (x, ROD_Y, CUSHION_Z - z))
    # What the signal gems by the scepters' far ends stand on.
    for lane in (0, 1):
        for s in (-1, 1):
            fx, fz = rod_at(lane, ROD_LONG[lane] - 0.1, s * 1.15)
            out += lamp_stand((fx, y - 0.03, CUSHION_Z - fz))
    return out


def rope(r, y, thick):
    """a gold cord of two strands laid round in a ring"""
    if not near():
        return tube([(r * math.sin(a), y, r * math.cos(a)) for a in np.linspace(0, 2 * math.pi, 24, endpoint=False)], thick, "brass", closed=True, n=5)
    out, twists, m = [], int(2 * math.pi * r / (thick * 7)), 5
    for k in (0, math.pi):
        a = np.linspace(0, 2 * math.pi, twists * m, endpoint=False)
        b = a * twists + k
        rr, yy = r + 0.5 * thick * np.cos(b), y + 0.5 * thick * np.sin(b)
        out += tube(np.stack([rr * np.sin(a), yy, rr * np.cos(a)], 1), 0.56 * thick, "brass", closed=True, n=5)
    return out


def tassel(at):
    m = fine(16, 7)
    out = ball(0.13, (at[0], at[1], at[2]), "brass", m)
    out += turned([(0.10, -0.12), (0.13, -0.18), (0.12, -0.26), (0.08, -0.29)][::-1], "claret", at, m)
    skirt = turned([(0.155, -1.02), (0.15, -0.95), (0.125, -0.6), (0.085, -0.28)], "brass", at, fine(24, 8), crease=10)
    if near():
        c = np.array(at)
        skirt = [(k, s.moved(lambda p: c + (p - c) * np.stack([1 + 0.09 * np.cos(8 * np.arctan2(p[:, 0] - c[0], p[:, 2] - c[2]))] * 3, 1) ** np.array([1, 0, 1]))) for k, s in skirt]
    out += skirt + turned([(0.0, -1.0), (0.15, -1.02)][::-1], "dark", at, fine(18, 8), False)
    return out


def lamp_stand(at):
    """a gold stand with a dish for a signal's ball of .3 m that floats .72 m up"""
    return turned([(0.13, 0), (0.12, 0.03), (0.05, 0.07), (0.035, 0.14), (0.035, 0.36), (0.055, 0.40), (0.035, 0.44), (0.05, 0.50), (0.12, 0.58), (0.135, 0.63), (0.10, 0.62), (0.0, 0.59)], "brass", at, fine(14, 7))


# ---------------------------------------------------------------- the scepters


def rod_near(lane):
    """where a scepter's near end lies (x east, z north)"""
    side = -1 if lane == 0 else 1
    return side * LANE_X - side * (PORCH_IN - 0.4), Z1_SECOND[lane] + 0.85


def rod_at(lane, along, across=0.0):
    x, z = rod_near(lane)
    a = math.radians(ROD_YAW[lane])
    return x + along * math.sin(a) + across * math.cos(a), z + along * math.cos(a) - across * math.sin(a)


def rod_turn(lane):
    """from a scepter's own frame (its far end toward -z) into the hall's"""
    c, s = math.cos(math.radians(ROD_YAW[lane])), math.sin(math.radians(ROD_YAW[lane]))
    return np.array([[c, 0, -s], [0, 1, 0], [s, 0, c]])


def bezel(line, thick, velvet):
    """what a scepter's end is let into a floor with: a gold cord along its outline, a roll of velvet outside it; line: (x, z) from one side round to the other"""
    p = np.array(line, float)
    d = np.gradient(p, axis=0)
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    out_ = np.stack([-d[:, 1], d[:, 0]], 1)
    if (out_ * (p - p.mean(0))).sum() < 0:
        out_ = -out_
    at = lambda q, y: [(x, y, z) for x, z in q]  # noqa: E731
    return tube(at(p + out_ * thick, 0.012), thick, "brass", n=fine(10, 5), ends=True) + tube(at(p + out_ * (2 * thick + velvet * 0.8), -0.25 * velvet), velvet, "claret", n=fine(12, 5), ends=True)


def socket():
    """what holds a scepter's far end at the cushion and stands still while it rolls (the user, 12-29: the two were stuck together awkwardly): a gilt sleeve with a
    bell mouth that goes in under the velvet, on two arms from the leg; the end itself lies in the velvet like a set jewel. About the rod's end, in the rod's frame"""
    n, x90 = fine(48, 16), about("x", 90)  # (a turned thing's up becomes +z, back along the rod)
    prof = [(0.70, -0.10), (0.785, -0.10), (0.80, 0.0), (0.785, 0.10), (0.785, 0.44), (0.80, 0.47), (0.835, 0.51), (0.845, 0.56), (0.835, 0.61), (0.795, 0.65), (0.78, 0.71), (0.785, 0.86), (0.80, 0.98), (0.835, 1.07), (0.85, 1.11), (0.84, 1.15), (0.80, 1.16), (0.765, 1.13), (0.75, 1.0)]
    out = spun(turned(prof, "brass", n=n, round_=False, crease=40), x90)
    # a wine-red enamel band with gold studs round it, where the sleeve is widest seen
    out += spun(turned([(0.782, 0.72), (0.796, 0.73), (0.796, 0.85), (0.782, 0.86)], "claret", n=n, round_=False), x90)
    if near():
        for i in range(16):
            a = 2 * math.pi * (i + 0.5) / 16
            out += ball(0.035, (0.795 * math.sin(a), 0.795 * math.cos(a), 0.79), "brass", 8)
    # The floor lies `up` over the rod's middle: the end's outline in it, a half circle that runs back along the sleeve and in behind its collar.
    up = TOP - ROD_Y
    w = math.sqrt(0.785**2 - up**2)
    e = math.sqrt(ROD_R**2 - up**2)
    a = np.linspace(-math.pi / 2, math.pi / 2, fine(22, 10))
    line = [(-w + 0.16, 0.585), (-w + 0.05, 0.52), (-w, 0.42), (-w, 0.2)] + [((e + (w - e) * abs(math.sin(t))) * math.sin(t), -e * math.cos(t)) for t in a] + [(w, 0.2), (w, 0.42), (w - 0.05, 0.52), (w - 0.16, 0.585)]
    out += put(bezel(line, 0.035, 0.085), (0, up, 0))
    # Two gilt arms carry it from the leg: they leave the shaft under the dish and take the sleeve from below.
    deep = 2.15 - 0.42  # from the end in to the leg
    for s in (-1, 1):
        p = [np.array(q, float) for q in ((s * 0.10, -1.95, -deep), (s * 0.22, -1.72, -deep + 0.5), (s * 0.34, -1.22, -0.55), (s * 0.40, -0.92, 0.1), (s * 0.40, -0.70, 0.56))]
        out += tube([catmull(p, t) for t in np.linspace(0, len(p) - 1, fine(18, 6))], 0.075, "brass", n=fine(10, 5), ends=True)
    return out


def rest(lane):
    """what a scepter's near end lies in at the porch: a gilt ring that holds it at the drawer's edge, the end's outline in the floor set in the same cord and velvet.
    In the porch's frame"""
    x, z = rod_near(lane)
    side = -1 if lane == 0 else 1
    up, r = TOP - ROD_Y, 0.735
    w = math.sqrt(r**2 - up**2)
    turn = rod_turn(lane)
    c, s = math.cos(math.radians(ROD_YAW[lane])), math.sin(math.radians(ROD_YAW[lane]))
    # from the end forward until the drawer's inner edge, which the rod crosses aslant, on either side of it
    gone = [(0.4 + side * v * c) / abs(s) for v in (-w, w)]
    line = [(-w, -max(gone[0] - 0.02, 0.2)), (-w, -0.16), (-w + 0.12, -0.07), (w - 0.12, -0.07), (w, -0.16), (w, -max(gone[1] - 0.02, 0.2))]
    dense = [tuple(np.array(a) + (np.array(b) - np.array(a)) * t) for a, b in zip(line, line[1:]) for t in np.linspace(0, 1, 4)[:-1]] + [line[-1]]
    out = put(bezel(dense, 0.03, 0.06), (0, up, 0))
    at = max(gone) - 0.02
    prof = [(0.68, -0.13), (0.745, -0.13), (0.79, -0.08), (0.80, 0.0), (0.79, 0.08), (0.745, 0.13), (0.68, 0.13)]
    out += spun(turned(prof, "brass", n=fine(48, 16), round_=False, crease=45), about("x", 90), (0, 0, -at))
    return spun(out, turn, (x - side * LANE_X, -up, Z1_SECOND[lane] - z))


def scepter(lane):
    """the rod of the old scepter without its long plain stretches, rolling about z; its far end is one round jewel that lies in the cushion (socket)"""
    L = ROD_LONG[lane]
    whole = [(m, s) for m, s in piece("scepter_W")]
    out = []
    cuts = (-5.70, -3.25, -1.0, 2.35)  # along it (north): the near end with its grooves; the wine-red bands
    first, bands = cuts[1] - cuts[0], cuts[3] - cuts[2]
    k = (L - 0.05) / (first + bands)
    fat = 0.95  # the bands stand 6 cm proud of the rod one runs on, the plain rod lies 6 cm under it
    for m, s in whole:
        for lo, hi, start in ((cuts[0], cuts[1], 0.0), (cuts[2], cuts[3], first)):
            p = s.cut(2, -hi, 1).cut(2, -lo, -1)
            out.append((m, S.Soup((p.P * np.float32([fat, fat, k]) + np.float32([0, 0, L / 2 + (lo - start) * k])).astype(np.float32), p.N, p.UV)))
    # Slimmer where it runs in the sleeve at the cushion and in the ring at the porch; the jewel; a collar where the two pieces meet.
    slim = lambda z: 1 - 0.075 * np.clip((-L / 2 + 1.35 - z) / 0.15, 0, 1) - 0.03 * np.clip((z - L / 2 + 1.0) / 0.2, 0, 1)  # noqa: E731
    out = [(m, S.Soup((s.P * np.stack([slim(s.P[..., 2])] * 2 + [np.ones(s.P.shape[:2])], -1)).astype(np.float32), s.N, s.UV)) for m, s in out]
    out += gem(ROD_R - 0.01, (0, 0, -L / 2), fine(32, 14))
    for z, r in ((L / 2 - first * k, ROD_R - 0.03),):
        out += spun(turned([(r - 0.12, -0.10), (r, -0.09), (r + 0.05, -0.04), (r + 0.05, 0.04), (r, 0.09), (r - 0.12, 0.10)], "brass", n=fine(28, 12)), about("x", 90), (0, 0, z))
    return out


# ---------------------------------------------------------------- the porches, the screen, the boards over the old notches


def railing(long, y0, y1, thick, posts=(True, True), balls=True):
    """a walnut railing along x from y0 to y1: turned balusters between a foot and a hand rail, a post at the ends told, with a gold ball unless told otherwise"""
    h, w = long / 2, thick / 2
    a, b = -h + (thick if posts[0] else 0), h - (thick if posts[1] else 0)
    foot = [(-w + 0.02, y0), (w - 0.02, y0), (w - 0.02, y0 + 0.08), (w - 0.08, y0 + 0.13), (-w + 0.08, y0 + 0.13), (-w + 0.02, y0 + 0.08)]
    hand = [(-0.09, y1 - 0.18), (0.09, y1 - 0.18), (w, y1 - 0.11)] + arc(w - 0.08, y1 - 0.08, 0.08, -10, 90, 4) + arc(-w + 0.08, y1 - 0.08, 0.08, 90, 190, 4) + [(-w, y1 - 0.11)]
    out = run(foot, a, b, "walnut", loop=True) + run(hand, a, b, "walnut", loop=True)
    for e, there, way in ((a, posts[0], -1), (b, posts[1], 1)):
        if not there:
            out += caps(foot, e, "walnut", way) + caps(hand, e, "walnut", way)
    lo, hi = y0 + 0.13, y1 - 0.18
    t = hi - lo
    n = max(1, int(round((b - a) / 0.36)))
    prof = [(0.09, 0), (0.09, 0.05), (0.055, 0.09), (0.05, 0.14), (0.095, 0.26), (0.105, 0.36), (0.07, 0.52), (0.045, 0.66), (0.045, 0.78), (0.075, 0.84), (0.05, 0.89), (0.09, 0.95), (0.09, 1.0)]
    for i in range(n):
        at = (a + (i + 0.5) * (b - a) / n, lo, 0)
        out += turned([(r, q * t) for r, q in prof], "walnut", at, fine(12, 6))
        if near():
            out += put(hoop(0.066, 0.84 * t, 0.018, n=10), at)
    for s, there in zip((-1, 1), posts):
        if there:
            x = s * (h - w)
            out += board(x - w, x + w, y0, y1 + 0.03, -w, w, "walnut", 0.025, True, hide="d")
            out += board(x - w - 0.03, x + w + 0.03, y1 + 0.03, y1 + 0.08, -w - 0.03, w + 0.03, "brass", 0.02, hide="")
            if balls:
                out += turned([(0.07, 0), (0.05, 0.03), (0.09, 0.07), (0.115, 0.13), (0.08, 0.2), (0.0, 0.235)], "brass", (x, y1 + 0.08, 0), fine(14, 7))
    return out


def porch(lane):
    """a drawer drawn out of the chest's end, about the lane's middle at the chest's end wall (z north from there); railed on its outer side and to the north"""
    side = -1 if lane == 0 else 1
    x0, x1 = sorted((side * PORCH_OUT, -side * PORCH_IN))
    d, w = PORCH_DEEP + RAIL_THICK, RAIL_THICK
    lo = -PORCH_THICK
    out = [("crimson", level(x0 + 0.1, x1 - 0.1, -d + 0.1, 0.06, 0.004, "crimson"))]
    # the drawer's box, a gilt edge round its floor, a raised field and a pull on its front
    out += board(x0, x1, lo, -0.05, -d, 0.0, "walnut", 0.03, hide="")
    for a, b, c, e in ((x0, x1, -d, -d + 0.1), (x0, x0 + 0.1, -d + 0.1, 0.0), (x1 - 0.1, x1, -d + 0.1, 0.0)):
        out += board(a, b, -0.05, 0.006, c, e, "brass", 0.015, hide="d")
    mid = (x0 + x1) / 2
    out += board(x0 + 0.14, x1 - 0.14, lo + 0.08, -0.13, -d - 0.035, -d + 0.01, "walnut_dark", 0.03, hide="f")
    for s in (-1, 1):
        pull = turned([(0.09, 0), (0.09, 0.02), (0.04, 0.04), (0.04, 0.07), (0.075, 0.11), (0.06, 0.15), (0, 0.16)], "brass", n=fine(14, 7))
        out += spun(pull, about("x", -90), (mid + s * 0.62, lo + 0.25, -d - 0.03))
    # the railings
    long = d
    out += put(railing(long, 0.0, RIM, w, (True, False)), (side * (PORCH_OUT - w / 2), 0, -d / 2), turn=-90)
    across = (x1 - x0) - w
    out += put(railing(across, 0.0, RIM, w, (side > 0, side < 0)), ((x0 + x1) / 2 - side * w / 2, 0, -d + w / 2))
    # two scrolled brackets back to the chest
    for x in (x0 + 0.35, x1 - 0.35):
        out += bracket(x, lo, PORCH_DEEP - 0.3, 1.3)
    return out + rest(lane)


def bracket(x, y, reach, drop):
    """a scrolled bracket under a floor: its outline (z north, y) between two straight legs, .2 m thick"""
    t = np.linspace(0, 1, fine(14, 6))
    curve = [(reach * (1 - u) * (1 - 0.35 * math.sin(math.pi * u)) + 0.12 * u, y - 0.16 - (drop - 0.16) * u * (1 - 0.22 * math.sin(math.pi * u))) for u in t]
    line = [(0, y), (reach, y)] + curve + [(0, y - drop)]
    # flat() cuts boards in the x-y plane, front to +z: turned so that its x runs north and its front looks east
    out = flat(line, [], 0.1, 0.2, "walnut", 0.025, back=True)
    out = spun(out, np.array([[0, 0, 1], [0, 1, 0], [-1, 0, 0]]), (x, 0, 0))
    return out + turned([(0.05, -0.06), (0.1, 0.0), (0.05, 0.06)], "brass", (x, y - drop - 0.02, -0.1), fine(12, 6))


def screen():
    """on the earring chest's low rim, at its inner north corner: the same railing, .85 m high, about (lane's middle, the chest's north end)"""
    lo, w = RIM_LOW, CHEST_HALF - CHEST_IN
    long = Z1_SECOND[1] - SCREEN_Z0
    out = put(railing(long, lo, RIM, w, (True, True)), (-(CHEST_HALF - w / 2), 0, long / 2), turn=90)
    across = CHEST_IN - DOOR  # (no ball on its post: the signal's cup, cue_cup_40, stands there)
    return out + put(railing(across, lo, RIM, END_THICK, (False, True), False), (-(CHEST_IN + DOOR) / 2, 0, END_THICK / 2))


def notch(half, long, front):
    """the floor over a notch the old, longer scepter lay in: crimson like the chest's with a gilt line round it, a walnut front below it. About the middle of the
    chest's end; the chest lies to z = -front * long"""
    z = sorted((0.0, -front * long))
    e = 0.05
    out = [("crimson", level(-half + e, half - e, z[0] + e, z[1] - e, 0.018, "crimson"))]
    for a, b, c, d in ((-half, half, z[0], z[0] + e), (-half, half, z[1] - e, z[1]), (-half, -half + e, z[0] + e, z[1] - e), (half - e, half, z[0] + e, z[1] - e)):
        out += board(a, b, -0.03, 0.022, c, d, "brass", 0.008, hide="d")
    f = front * 0.03
    out += board(-half, half, -1.6, -0.03, min(-front * 0.12, f), max(-front * 0.12, f), "walnut", 0.02, hide="")
    s = front * 0.055
    return out + board(-half + 0.14, half - 0.14, -1.42, -0.2, min(f - front * 0.01, s), max(f - front * 0.01, s), "walnut", 0.03, hide="")


# ---------------------------------------------------------------- all of them, and where they stand

MODELS = dict(
    meet_tray=tray, meet_cushion=cushion, meet_scent=scent, meet_scent_hose=scent_hose, meet_scent_bulb=scent_bulb,
    meet_scepter_W=lambda: scepter(0), meet_scepter_E=lambda: scepter(1), meet_porch_W=lambda: porch(0), meet_porch_E=lambda: porch(1),
    meet_screen=screen, meet_notch_2=lambda: notch(DOOR, OLD_NOTCH, -1), meet_notch_3=lambda: notch(THIRD_DOOR, OLD_PIT, 1),
)
# A ring of the grey box is a row of boxes with numbers behind their names: " #" (RoyalWardrobeDressing.Numberless).
GREY = dict(
    meet_tray="RW tray|RW tray rim #|RW tray bead|RW tray jar|RW tray jar lid|RW tray jar knob|RW tray foot|RW tray leg|RW tray leg knop|RW tray leg flare",
    meet_cushion="RW cushion|RW cushion side #|RW cushion cord #|RW cushion tassel knot|RW cushion tassel|RW cushion foot|RW cushion leg|RW cushion leg knop|RW cushion leg flare|RW scepter lamp post",
    meet_scent="RW scent flask|RW scent flask shoulder|RW scent head|RW scent stopper|RW scent nozzle|RW scent nozzle ring #", meet_scent_hose="RW scent hose",
    meet_scent_bulb="RW scent bulb ball|RW scent bulb band #", meet_scepter_W="RW scepter shaft|RW scepter orb|RW scepter rib|RW scepter gem|RW scepter ring #",
    meet_porch_W="|".join("RW chest W2 porch" + q for q in ("", " rail side plinth", " rail side cap", " rail side baluster", " rail N plinth", " rail N cap", " rail N baluster", " bracket")),
    meet_porch_E="|".join("RW chest E2 porch" + q for q in ("", " rail side plinth", " rail side cap", " rail side baluster", " rail N plinth", " rail N cap", " rail N baluster", " bracket")),
    meet_screen="|".join("RW chest E2 screen " + q for q in ("side plinth", "side cap", "side baluster", "end plinth", "end cap", "end baluster")), meet_notch_2="RW notch cover",
)


def table():
    """the lines of dressing.txt"""
    at = lambda name, x, y, z, path="-": "model %s %.4f %.4f %.4f 0 0 1 %s" % (name, x, y, z, path)  # noqa: E731
    out = [at("meet_tray", 0, 0, TRAY_Z), at("meet_cushion", 0, 0, CUSHION_Z)]
    for s in "WE":
        root = "RW scent/RW scent bottle " + s
        out += [at("meet_scent", 0, 0, 0, root + "/RW scent body"), at("meet_scent_hose", 0, 0, 0, root), at("meet_scent_bulb", 0, 0, 0, root + "/RW scent bulb " + s)]
    for i, s in enumerate("WE"):
        x = (-1, 1)[i] * LANE_X
        out += [at("meet_scepter_" + s, 0, 0, 0, "RW scepter " + s), at("meet_porch_" + s, x, TOP, Z1_SECOND[i])]
        out += [at("meet_notch_2", x, TOP, Z1_SECOND[i]), at("meet_notch_3", x, TOP, Z0_THIRD[i])]
    out.append(at("meet_screen", LANE_X, TOP, Z1_SECOND[1]))
    return out + ["grey %s %s" % (m, g) for m, names in GREY.items() for g in names.split("|")]


def main():
    count = {}
    for path, off in (("Assets/Resources/RoyalWardrobe/Models/meets.fbx", False), ("Assets/Resources/RoyalWardrobe/Models/LOD/meets_LOD1.fbx", True)):
        with far(off):
            made = {n: total(f()) for n, f in MODELS.items()}
        for n, k in U.fbx(path, made).items():
            count.setdefault(n, []).append(k)
    for n, k in count.items():
        print("%-18s %6d %6d" % (n, *k))
    text = os.path.join(GAME, "dressing.txt")
    old = open(text, encoding="utf-8").read().split(MARK)[0].rstrip("\n")
    open(text, "w", encoding="utf-8", newline="\n").write(old + "\n" + MARK + "\n" + "\n".join(table()) + "\n")


if __name__ == "__main__":
    main()
