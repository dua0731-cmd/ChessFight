"""The Royal Chapel, 2026-12-24: pictures of the fifth round of ideas as a player would see them (R1131, proposal 3.14).

    blender --background --factory-startup --python chapel_ideas_v5_scenes.py -- <outdir> <width> <height> <quality> [scene ...]

Scenes: pinball, organ, cradle, ski, pipes, ship. Each gives <scene>.jpg and <scene>.json (where its label points fall on the
picture, 0..1 from the top left); chapel_ideas_v5.py puts the words on them. Simple shapes only: a sketch of the look and the
layout of chapel_ideas_v5_model.py, not models for the game, and no picture taken in it. x right, y away, z up, metres.
"""
import importlib.util
import json
import math
import os
import random
import sys

import bpy
from bpy_extras.object_utils import world_to_camera_view
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
_spec = importlib.util.spec_from_file_location("chapel_ideas_v5_model", os.path.join(HERE, "chapel_ideas_v5_model.py"))
N = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(N)

ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT, WIDE, HIGH, QUALITY = ARGS[0], int(ARGS[1]), int(ARGS[2]), int(ARGS[3])
WANT = ARGS[4:]

# name: colour, roughness, metal, own light, alpha
LOOK = {
    "stone": ("#efe6d6", .8, 0, 0, 1), "stone2": ("#dccfb8", .8, 0, 0, 1), "marble": ("#f7f3ec", .45, 0, 0, 1), "tile": ("#e3cfa6", .6, 0, 0, 1),
    "blue": ("#3d5ba6", .7, 0, .1, 1), "vault": ("#4766b4", .8, 0, .32, 1), "blue2": ("#b9c9e6", .6, 0, 0, 1), "gold": ("#e2a63a", .3, .55, .06, 1), "goldlit": ("#f5a623", .4, 0, .35, 1),
    "purple": ("#6d3f9c", .75, 0, .04, 1), "walnut": ("#8a5634", .6, 0, 0, 1), "walnut2": ("#6f4227", .6, 0, 0, 1), "oak": ("#c99a5f", .6, 0, 0, 1),
    "silver": ("#cfd8e3", .25, .5, .05, 1), "silver2": ("#aab6c6", .3, .5, 0, 1), "dark": ("#1b1620", .9, 0, 0, 1), "iron": ("#3f3b45", .5, .3, 0, 1),
    "white": ("#fdfaf2", .3, 0, .06, 1), "ebony": ("#201b22", .25, 0, 0, 1), "green": ("#48d07a", .5, 0, 1.6, 1), "red": ("#ee4b3a", .5, 0, 1.5, 1),
    "wax": ("#f2b74e", .35, 0, .08, 1), "wax2": ("#f9cf7d", .35, 0, .08, 1), "wax3": ("#e6a238", .35, 0, .06, 1), "cream": ("#fbefcf", .5, 0, .25, 1),
    "flame": ("#ffd34d", .5, 0, 3.2, 1), "ember": ("#ff5a12", .5, 0, .85, 1), "smoke": ("#ffffff", 1, 0, .55, .20), "ghost": ("#ffffff", .6, 0, .3, .30),
    "lead": ("#f4efe4", .8, 0, .1, 1), "greenlit": ("#3dbb68", .4, 0, .40, 1), "ruby": ("#d9303f", .15, 0, .30, 1), "ruby2": ("#ff6a5c", .15, 0, .75, 1), "sea": ("#2f6fd0", .15, 0, .30, 1),
    "sea2": ("#79b4ff", .15, 0, .7, 1), "leaf": ("#2f9a62", .15, 0, .30, 1), "leaf2": ("#7fe0a0", .15, 0, .65, 1), "amber": ("#e08a1e", .15, 0, .35, 1),
    "amber2": ("#ffc65c", .15, 0, .8, 1), "ivory": ("#ecdcc4", .55, 0, .05, 1), "slate": ("#4a5468", .5, 0, .03, 1), "limb": ("#2a252c", .5, 0, 0, 1),
    "limb2": ("#e8d9b5", .5, 0, .04, 1), "sky": ("#cfe2f7", 1, 0, .85, 1), "field": ("#a9d8a8", 1, 0, .5, 1),
    "g1": ("#e79bbd", 1, 0, .22, 1), "g2": ("#9adfc4", 1, 0, .22, 1), "g3": ("#b29ae6", 1, 0, .22, 1), "g4": ("#8bb8ee", 1, 0, .22, 1), "g5": ("#efd37a", 1, 0, .22, 1),
}


def linear(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return [x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in c]


def material(name):
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    colour, rough, metal, light, alpha = LOOK[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    p = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    rgb = linear(colour)
    p.inputs["Base Color"].default_value = (*rgb, 1)
    p.inputs["Roughness"].default_value = rough
    p.inputs["Metallic"].default_value = metal
    p.inputs["Emission Color"].default_value = (*rgb, 1)
    p.inputs["Emission Strength"].default_value = light
    p.inputs["Alpha"].default_value = alpha
    if alpha < 1 and hasattr(m, "surface_render_method"):
        m.surface_render_method = "BLENDED"
    return m


ONE = Matrix.Identity(4)


def at(x, y, z):
    return Matrix.Translation((x, y, z))


def turn(axis, degrees):
    return Matrix.Rotation(math.radians(degrees), 4, axis)


class Kit:
    """Shapes gathered by material, one mesh for each at the end."""

    def __init__(self):
        self.v, self.f = {}, {}
        self.marks = {}

    def put(self, m, verts, faces, T=None):
        v, f = self.v.setdefault(m, []), self.f.setdefault(m, [])
        base = len(v)
        T = ONE if T is None else T
        v.extend(tuple(T @ Vector(p)) for p in verts)
        f.extend(tuple(base + i for i in q) for q in faces)

    def box(self, m, x0, x1, y0, y1, z0, z1, T=None):
        v = [(x, y, z) for z in (z0, z1) for y in (y0, y1) for x in (x0, x1)]
        self.put(m, v, [(0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)], T)

    def quad(self, m, a, b, c, d, T=None):
        self.put(m, [a, b, c, d], [(0, 1, 2, 3)], T)

    def lathe(self, m, profile, T=None, n=32):
        """profile: (radius, height) from the bottom up, closed at both ends."""
        v = [(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n), z) for r, z in profile for i in range(n)]
        f = [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(len(profile) - 1) for i in range(n)]
        f.append(tuple(reversed(range(n))))
        f.append(tuple((len(profile) - 1) * n + i for i in range(n)))
        self.put(m, v, f, T)

    def tube(self, m, a, b, r0, r1=None, T=None, n=12):
        a, b = Vector(a), Vector(b)
        R = Vector((0, 0, 1)).rotation_difference(b - a).to_matrix().to_4x4()
        self.lathe(m, [(r0, 0), (r0 if r1 is None else r1, (b - a).length)], (ONE if T is None else T) @ Matrix.Translation(a) @ R, n)

    def ball(self, m, c, r, T=None, scale=(1, 1, 1), n=20, k=10):
        S = Matrix.Diagonal((*scale, 1))
        self.lathe(m, [(max(1e-4, r * math.sin(math.pi * j / k)), -r * math.cos(math.pi * j / k)) for j in range(k + 1)], (ONE if T is None else T) @ at(*c) @ S, n)

    def ring(self, m, R, r, T=None, n=36, k=8):
        v = [((R + r * math.cos(b)) * math.cos(a), (R + r * math.cos(b)) * math.sin(a), r * math.sin(b))
             for a in (2 * math.pi * i / n for i in range(n)) for b in (2 * math.pi * j / k for j in range(k))]
        f = [(i * k + j, ((i + 1) % n) * k + j, ((i + 1) % n) * k + (j + 1) % k, i * k + (j + 1) % k) for i in range(n) for j in range(k)]
        self.put(m, v, f, T)

    def disc(self, m, r, T=None, n=36, r0=0.0):
        if r0 <= 0:
            self.put(m, [(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n), 0) for i in range(n)], [tuple(range(n))], T)
            return
        v = [(q * math.cos(2 * math.pi * i / n), q * math.sin(2 * math.pi * i / n), 0) for q in (r0, r) for i in range(n)]
        self.put(m, v, [(i, n + i, n + (i + 1) % n, (i + 1) % n) for i in range(n)], T)

    def star(self, m, r, T=None, points=5, deep=.05):
        flat = [((r if i % 2 == 0 else r * .42) * math.sin(math.pi * i / points), (r if i % 2 == 0 else r * .42) * math.cos(math.pi * i / points)) for i in range(2 * points)]
        k = len(flat)
        v = [(x, 0, z) for x, z in flat] + [(x, -deep, z) for x, z in flat]
        self.put(m, v, [tuple(range(k)), tuple(reversed(range(k, 2 * k)))] + [(i, (i + 1) % k, k + (i + 1) % k, k + i) for i in range(k)], T)

    def mark(self, name, x, y, z, T=None):
        self.marks[name] = tuple((ONE if T is None else T) @ Vector((x, y, z)))

    def build(self, scene):
        for m, verts in self.v.items():
            me = bpy.data.meshes.new(m)
            me.from_pydata(verts, [], self.f[m])
            me.validate()
            me.shade_smooth()
            me.set_sharp_from_angle(angle=math.radians(34))
            me.materials.append(material(m))
            o = bpy.data.objects.new(m, me)
            scene.collection.objects.link(o)
            if m in ("white", "ebony", "walnut", "marble", "gold") and len(verts) < 60000:
                b = o.modifiers.new("edges", "BEVEL")
                b.width, b.segments, b.limit_method, b.angle_limit = .03, 2, "ANGLE", math.radians(50)
            if LOOK[m][4] < 1 or m == "vault":
                o.visible_shadow = False


# ---------------------------------------------------------------- a pawn
POSES = {
    #           hands (right, left)                    feet (right, left)                   forward lean
    "stand": (((.25, .04, .36), (-.25, .04, .36)), ((.1, 0, .06), (-.1, 0, .06)), 0),
    "run": (((.22, .22, .46), (-.24, -.16, .40)), ((.1, -.20, .16), (-.1, .22, .07)), 14),
    "hop": (((.34, .06, .90), (-.34, .06, .90)), ((.12, -.10, .10), (-.12, .06, .03)), 6),
    "shove": (((.16, .40, .56), (-.16, .40, .56)), ((.1, -.18, .06), (-.1, .10, .06)), 16),
    "dive": (((.16, .06, 1.16), (-.16, .06, 1.16)), ((.1, 0, .02), (-.1, 0, .02)), 82),
    "fall": (((.42, .02, .80), (-.40, .05, .66)), ((.2, .08, .05), (-.18, -.10, .10)), 0),
}


def pawn(k, x, y, z, yaw=0, pose="stand", team="ivory", tip=(0, 0), T=None, tall=1.0):
    """Feet at (x, y, z), facing yaw (0: away from us, 90: to the left). tip: a further tilt, degrees about its own x and y."""
    hands, feet, lean = POSES[pose]
    limb = "limb" if team == "ivory" else "limb2"
    B = (ONE if T is None else T) @ at(x, y, z) @ turn("Z", yaw)
    if pose == "dive":
        B = B @ at(0, -.45, .24) @ turn("X", -lean)
    elif pose == "fall":
        B = B @ at(0, 0, .5) @ turn("X", tip[0]) @ turn("Y", tip[1]) @ at(0, 0, -.5)
    else:
        B = B @ turn("X", -lean + tip[0]) @ turn("Y", tip[1])
    B = B @ Matrix.Scale(tall, 4)
    k.lathe(team, [(.001, .15), (.225, .15), (.245, .19), (.225, .27), (.165, .42), (.13, .54), (.12, .62), (.001, .62)], B, 24)
    k.lathe(team, [(.001, .57), (.185, .575), (.20, .60), (.12, .67), (.001, .67)], B, 24)
    k.ball(team, (0, 0, .82), .185, B, n=24, k=14)
    for side, (h, f) in enumerate(zip(hands, feet)):
        s = 1 if side == 0 else -1
        k.tube(team, (s * .13, 0, .56), h, .045, .04, B, 10)
        k.ball(limb, h, .068, B, n=12, k=8)
        k.tube(limb, (s * .09, 0, .2), f, .05, .045, B, 10)
        k.ball(limb, (f[0], f[1] + .03, f[2]), .08, B, (1, 1.5, .75), 12, 8)


# ---------------------------------------------------------------- the chapel round about
def glass(k, T, w, h, seed=0):
    """A stained-glass window with a pointed head, its sill's middle at T, standing in x and z."""
    rng = random.Random(seed)
    cols = max(3, round(w / .95))
    step = w / cols
    top = lambda x: h - (abs(x) / (w / 2)) ** 1.7 * w * .55
    k.box("marble", -w / 2 - .25, w / 2 + .25, -.02, .2, -.3, h * .72, T)
    ring = [(-w / 2 + i * w / 14) for i in range(15)]
    k.put("marble", [(x * 1.09, .02, -.3) for x in ring] + [(x * 1.09, .02, top(x) + .3) for x in ring], [(i, i + 1, 16 + i, 15 + i) for i in range(14)], T)
    for i in range(cols):
        for j in range(int(h / step) + 1):
            x, z = -w / 2 + (i + .5) * step, (j + .5) * step
            if z + step * .5 > top(x) - .05:
                continue
            c = rng.choice(("g1", "g2", "g3", "g4", "g5"))
            q, e = step * .43, step * .5
            k.quad(c, (x - q, -.05, z), (x, -.05, z - q), (x + q, -.05, z), (x, -.05, z + q), T)
            k.quad("lead", (x - e, -.03, z - e), (x + e, -.03, z - e), (x + e, -.03, z + e), (x - e, -.03, z + e), T)
            d, g = rng.choice(("g3", "g4")), step * .07
            for sx, sz in ((1, 1), (1, -1), (-1, -1), (-1, 1)):
                corner = [(x + sx * (e - g), -.04, z + sz * g), (x + sx * (e - g), -.04, z + sz * (e - g)), (x + sx * g, -.04, z + sz * (e - g))]
                k.put(d, corner if sx * sz > 0 else corner[::-1], [(0, 1, 2)], T)


def wall(k, T, long, high, windows, w=3.2, h=8.0, sill=3.0, seed=0):
    """A stone wall along x from T, windows' middles at `windows`, a blue band of stars under them."""
    k.box("stone", 0, long, 0, .6, 0, high, T)
    rng = random.Random(seed)
    for _ in range(int(long * high * .16)):
        x, z = rng.uniform(.3, long - 1.2), round(rng.uniform(.2, high - .6) / .5) * .5
        k.quad("stone2", (x, -.012, z), (x + .85, -.012, z), (x + .85, -.012, z + .42), (x, -.012, z + .42), T)
    k.quad("blue", (0, -.03, .9), (long, -.03, .9), (long, -.03, 2.0), (0, -.03, 2.0), T)
    for i in range(int(long / 1.6)):
        k.star("gold", .2, T @ at(.8 + i * 1.6, -.03, 1.45))
    for i, x in enumerate(windows):
        glass(k, T @ at(x, -.05, sill), w, h, seed + i)
    for x in [0] + [(a + b) / 2 for a, b in zip(windows, windows[1:])] + [long]:
        for dx in (-.32, 0, .32):
            k.tube("marble", (x + dx, -.22, 0), (x + dx, -.22, high), .24, None, T, 14)
        k.box("gold", x - .75, x + .75, -.62, 0, high * .62, high * .62 + .35, T)


def checker(k, x0, x1, y0, y1, z, a="marble", b="tile", size=1.5):
    k.box("stone2", x0, x1, y0, y1, z - .5, z - .01)
    for i in range(math.ceil((x1 - x0) / size)):
        for j in range(math.ceil((y1 - y0) / size)):
            u0, v0 = x0 + i * size, y0 + j * size
            u1, v1 = min(x1, u0 + size), min(y1, v0 + size)
            k.quad(a if (i + j) % 2 == 0 else b, (u0, v0, z), (u1, v0, z), (u1, v1, z), (u0, v1, z))


def vault(k, x0, x1, y0, y1, z, rise=5.0, ribs=4):
    n = 16
    for i in range(n):
        a, b = i / n, (i + 1) / n
        za, zb = z + rise * math.sin(math.pi * a), z + rise * math.sin(math.pi * b)
        k.quad("vault", (x0 + a * (x1 - x0), y0, za), (x0 + a * (x1 - x0), y1, za), (x0 + b * (x1 - x0), y1, zb), (x0 + b * (x1 - x0), y0, zb))
    rng = random.Random(5)
    for _ in range(170):
        a = rng.uniform(.03, .97)
        k.star("gold", .17, at(x0 + a * (x1 - x0), rng.uniform(y0, y1), z + rise * math.sin(math.pi * a) - .12) @ turn("X", 90))
    for r in range(ribs + 1):
        y = y0 + (y1 - y0) * r / ribs
        for i in range(n):
            a, b = i / n, (i + 1) / n
            k.tube("gold" if r % 2 else "marble", (x0 + a * (x1 - x0), y, z + rise * math.sin(math.pi * a) - .15), (x0 + b * (x1 - x0), y, z + rise * math.sin(math.pi * b) - .15), .2, n=8)


# ---------------------------------------------------------------- the organ: three keyboards, the front of pipes, the trumpets
def pipe(k, x, y, z, r, tall, T, lit=False, body="silver"):
    """An organ pipe as one knows it: a pointed foot, a mouth with gilt lips, a round body."""
    m = "greenlit" if lit else body
    foot = r * 3.2
    k.lathe(m, [(r * .22, 0), (r, foot), (r, tall)], T @ at(x, y, z), 20)
    k.box("dark", -r * .62, r * .62, -r * 1.03, -r * .6, foot + r * .25, foot + r * .75, T @ at(x, y, z))
    k.box("gold", -r * .72, r * .72, -r * 1.06, -r * .55, foot - r * .1, foot + r * .25, T @ at(x, y, z))
    k.box("gold", -r * .6, r * .6, -r * 1.06, -r * .55, foot + r * .75, foot + r * 1.25, T @ at(x, y, z))
    k.ring("gold", r * 1.02, r * .1, T @ at(x, y, z + tall), 20, 6)


def crown(k, T, r=1.0):
    k.lathe("gold", [(r * .7, 0), (r * .78, .25 * r), (r * .7, .3 * r)], T, 24)
    for i in range(8):
        a = 2 * math.pi * i / 8
        p = (r * .74 * math.cos(a), r * .74 * math.sin(a), .25 * r)
        q = (r * 1.0 * math.cos(a), r * 1.0 * math.sin(a), 1.0 * r)
        k.tube("gold", p, q, .17 * r, .04 * r, T, 8)
        k.ball("gold", q, .12 * r, T, n=10, k=6)


def organ(k, T, sunk=(None, None, None), glow=(None, None, None), detail=True):
    """Its left front corner at T. sunk[m], glow[m]: the key of keyboard m that has come down, that is about to."""
    W, D, S, n = N.KEY_WIDE, N.KEY_DEEP, N.STEP, N.KEYS
    long = n * W
    lit = {i for i in sunk if i is not None}
    for m in range(3):
        for i in range(n):
            down = sunk[m] == i
            top = m * S + .05 if down else (m + 1) * S
            y0, y1 = m * D, (m + 1) * D
            k.box("white", i * W + .03, (i + 1) * W - .03, y0 - (.12 if not down else -.02), y1, top - .42, top, T)
            if not down:
                k.box("walnut", i * W, (i + 1) * W, y0 + .04, y1, m * S - .4, top - .42, T)
                k.box("gold", i * W + .12, (i + 1) * W - .12, y0 + .01, y0 + .05, m * S + .25, m * S + .32, T)
            if glow[m] == i:
                k.box("goldlit", i * W + .05, (i + 1) * W - .05, y0 - .16, y0 - .11, top - .40, top - .02, T)
                k.box("goldlit", i * W + .05, (i + 1) * W - .05, y0 - .1, y0 + .12, top, top + .015, T)
            if down:
                for a, b in ((i * W + .03, i * W + .13), ((i + 1) * W - .13, (i + 1) * W - .03)):
                    k.box("green", a, b, y0 + .05, y1 - .05, top, top + .02, T)
                k.box("green", i * W + .03, (i + 1) * W - .03, y0 + .02, y0 + .12, top, top + .02, T)
            if i in N.BLACK_AFTER:
                x1 = (i + 1) * W - .05
                k.box("ebony", x1 - N.BLACK_WIDE + .06, x1, y1 - N.BLACK_DEEP, y1 - .02, top - .02, top + N.BLACK_TALL, T)
        for x0, x1 in ((-1.35, -.02), (long + .02, long + 1.35)):
            y0, z1 = m * D - .25, (m + 1) * S + .55
            k.box("walnut", x0, x1, y0, (m + 1) * D + .1, -.4, z1, T)
            k.box("gold", x0 - .05, x1 + .05, y0 - .06, (m + 1) * D + .1, z1, z1 + .1, T)
            if detail:
                for a in range(2):
                    for b in range(3):
                        c = (x0 + .36 + a * .62, y0, m * S + .72 + b * .78)
                        k.tube("gold", c, (c[0], c[1] - .28, c[2]), .07, None, T, 8)
                        k.tube("white", (c[0], c[1] - .28, c[2]), (c[0], c[1] - .42, c[2]), .23, .21, T, 18)
                        k.disc("purple" if (a + b) % 2 else "ruby", .12, T @ at(c[0], c[1] - .425, c[2]) @ turn("X", 90), 14)
    back, shelf = 3 * D, 3 * S
    k.box("walnut", -1.35, long + 1.35, back, back + 2.4, -.4, shelf, T)
    k.box("purple", -1.35, long + 1.35, back + .5, back + 1.6, shelf, shelf + .02, T)
    k.box("walnut", -1.6, long + 1.6, back + 2.4, back + 4, -.4, shelf + 1.5, T)
    k.box("gold", -1.7, long + 1.7, back + 2.3, back + 4, shelf + 1.5, shelf + 1.68, T)
    for i in range(6):
        k.star("gold", .26, T @ at(-.1 + i * (long + .2) / 5, back + 2.38, shelf + .85))
    mid, base = long / 2, shelf + 1.68
    for j in range(-7, 8):
        x = mid + j * .70
        key = round((x - W / 2) / W)
        pipe(k, x, back + 2.95, base, .32, 8.2 - abs(j) * .62, T, lit=key in lit and abs(x - (key + .5) * W) < .36)
    for s in (-1, 1):
        x0 = mid + s * 6.35
        k.box("walnut", x0 - .95, x0 + .95, back + 2.4, back + 4, shelf + 1.5, base + .8, T)
        for d in (-.6, 0, .6):
            pipe(k, x0 + d, back + 2.85, base + .8, .28, 7.6 - abs(d) * 1.4, T)
        k.box("gold", x0 - 1.0, x0 + 1.0, back + 2.3, back + 4, base + 8.7, base + 8.95, T)
    crown(k, T @ at(mid, back + 2.9, base + 8.9), .95)
    if detail:
        for i in range(13):
            a = math.radians(-78 + i * 13)
            k.tube("gold", (mid + 1.3 * math.sin(a), back + 3.4, base + 9.4 + 1.1 * math.cos(a)), (mid + (2.9 if i % 2 else 2.3) * math.sin(a), back + 3.4, base + 9.4 + (2.7 if i % 2 else 2.1) * math.cos(a)), .06, .02, T, 6)
    # the trumpets, out over the pit to the left
    k.box("walnut", -13.4, -1.6, back + .0, back + 4, -.4, shelf + 3.6, T)
    k.box("gold", -13.5, -1.6, back - .1, back + 4, shelf + 3.6, shelf + 3.8, T)
    for i in range(6):                       # panels, so that the case does not stand blank under them
        x = -13.0 + i * 1.92
        k.box("gold", x - .07, x + 1.57, back - .03, back + .1, .95, 5.75, T)
        k.box("walnut2", x, x + 1.5, back - .05, back + .1, 1.02, 5.68, T)
        k.star("gold", .34, T @ at(x + .75, back - .05, 3.4))
    for t in range(6):
        x, z = -2.75 - t * 1.72, shelf + .1 + t * .33
        y = back
        k.tube("gold", (x, y, z - .28), (x, y - 3.2, z - .28), .13, .30, T, 20)
        k.lathe("gold", [(.30, 0), (.38, .35), (.58, .75), (.80, .98), (.76, .98), (.50, .72), (.1, .5)], T @ at(x, y - 3.2, z - .28) @ turn("X", 90), 28)
        k.disc("dark", .44, T @ at(x, y - 3.2, z - .28) @ turn("X", 90) @ at(0, 0, .72), 28)
        k.box("gold", x - .60, x + .60, y - 3.75, y, z - .10, z, T)
        k.box("purple", x - .48, x + .48, y - 3.7, y, z, z + .025, T)
        for d in (-.36, 0, .36):
            pipe(k, x + d, y - .12, z + 1.0, .15, 1.75 - abs(d) * .9, T)


# ---------------------------------------------------------------- a censer as one knows it
def censer(k, T, r=N.BALL_R, chain=9.0, smoke=6, seed=0, lean=0.0, solid=True, lid=3.3):
    """Its deck's middle at T: a round silver bowl, embers behind a pierced band, chains to one ring, the lid drawn up them."""
    rng = random.Random(seed)
    s = r / 1.5
    body, trim = ("silver", "gold") if solid else ("ghost", "ghost")
    deck, low = N.PLATE_R * s, -math.sqrt(max(0, r * r - (N.PLATE_R * s) ** 2))
    ball = [(r * math.sin(a), low - r * math.cos(a)) for a in (math.pi * j / 18 for j in range(2, 19)) if low - r * math.cos(a) < -.001]
    k.lathe(body, ball + [(deck, 0)], T, 40)
    if not solid:
        return
    k.lathe(trim, [(.34 * s, low - r * 1.02), (.62 * s, low - r * 1.22), (.70 * s, low - r * 1.22), (.70 * s, low - r * 1.30), (.001, low - r * 1.30)][::-1], T, 28)
    k.ring(trim, deck + .02, .10 * s, T, 40)
    k.ring(trim, r * 1.005, .085 * s, T @ at(0, 0, low), 44)
    k.ring(trim, r * .80, .06 * s, T @ at(0, 0, low - r * .61), 40)
    for i in range(16):                     # the pierced band: stars of ember light
        a = 2 * math.pi * i / 16
        for b, q in ((.33, .15), (.13, .07) if i % 2 else (.52, .07)):
            c = Vector((math.cos(a) * math.cos(b), math.sin(a) * math.cos(b), -math.sin(b)))
            R = Vector((0, 0, 1)).rotation_difference(c).to_matrix().to_4x4()
            k.disc("ember", q * s, T @ at(0, 0, low) @ Matrix.Translation(c * r * 1.004) @ R, 16)
    k.disc("iron", deck, T @ at(0, 0, -.02), 36)
    k.disc("purple", deck * .97, T @ at(0, 0, .012), 36, deck * .60)
    k.disc("ember", deck * .50, T @ at(0, 0, .010), 30)
    for i in range(5):
        q = -deck * .4 + i * deck * .2
        half = math.sqrt(max(0, (deck * .5) ** 2 - q * q))
        k.box("iron", q - .035, q + .035, -half, half, .01, .05, T)
        k.box("iron", -half, half, q - .035, q + .035, .01, .05, T)
    top = 5.3 * s
    for i in range(4):
        a = math.pi / 4 + i * math.pi / 2
        k.tube(trim, (deck * math.cos(a), deck * math.sin(a), 0), (.16 * math.cos(a), .16 * math.sin(a), top), .045 * s, None, T, 8)
    L = T @ at(0, 0, lid * s)
    k.lathe(body, [(.62 * s, 0), (.66 * s, .05 * s), (.60 * s, .30 * s), (.42 * s, .56 * s), (.16 * s, .70 * s), (.13 * s, .82 * s), (.001, .84 * s)], L, 32)
    k.ring(trim, .65 * s, .06 * s, L, 32)
    for i in range(8):
        a = 2 * math.pi * i / 8
        c = Vector((math.cos(a), math.sin(a), .24))
        R = Vector((0, 0, 1)).rotation_difference(c).to_matrix().to_4x4()
        k.disc("ember", .085 * s, L @ at(.638 * s * math.cos(a), .638 * s * math.sin(a), .19 * s) @ R, 14)
    crown(k, L @ at(0, 0, .80 * s), .26 * s)
    k.ring(trim, .22 * s, .06 * s, T @ at(0, 0, top + .1) @ turn("X", 90), 20)
    k.tube(trim, (0, 0, top + .3), (0, 0, chain), .06 * s, None, T, 8)
    links = int((chain - top - .3) / (.42 * s))
    for i in range(links):
        k.ring(trim, .13 * s, .04 * s, T @ at(0, 0, top + .4 + i * .42 * s) @ turn("Z", 90 * (i % 2)) @ turn("X", 90), 12, 5)
    for i in range(smoke):
        u = i / max(1, smoke)
        k.ball("smoke", (-lean * u * u * 4 + rng.uniform(-.25, .25), rng.uniform(-.3, .3), .9 * s + u * 4.2 * s), (.35 + u * .75) * s, T, (1, 1, .8), 14, 8)


# ---------------------------------------------------------------- the scenes
def pinball():
    k = Kit()
    tilt = math.degrees(N.TILT)
    P = turn("X", -tilt)                     # the slope: across, down along it, off it
    long, half = N.LONG, N.HALF
    k.quad("wax", (-half, 0, 0), (half, 0, 0), (half, long, 0), (-half, long, 0), P)
    rng = random.Random(8)
    for _ in range(70):
        u, w = rng.uniform(-half + .2, half - .7), rng.uniform(.2, long - 3.4)
        q, s = rng.uniform(.12, .42), rng.uniform(1.0, 3.2)
        n = 10
        pts = [(u + q * .5 + q * .5 * math.sin(math.pi * i / n) * (1 if side else -1), w + s * i / n, .006) for side in (0, 1) for i in (range(n + 1) if side else range(n, -1, -1))]
        k.put(rng.choice(("wax2", "wax2", "wax3")), pts, [tuple(range(len(pts)))], P)
    for s in (-1, 1):
        a, b = sorted((s * half, s * (half + .4)))
        k.box("marble", a, b, -.3, long, -.6, 1.35, P)
        k.box("gold", a - .05, b + .05, -.3, long, 1.35, 1.47, P)
    cups, holes = N.cups_and_holes()
    tints = ("ruby", "sea", "ruby", "amber", "leaf", "ruby", "sea", "amber", "ruby", "leaf", "ruby", "sea")
    for i, (u, w) in enumerate(cups):
        c = tints[i % len(tints)]
        base = P @ Vector((u, w, 0))
        T = at(*base)
        r = N.CUP_R
        k.lathe(c, [(r * .86, -.5), (r * .92, .1), (r * .97, .5), (r * .99, .74)], T, 36)
        k.lathe(c + "2", [(r * .99, .74), (r, .9), (r, N.CUP_TALL), (r * .9, N.CUP_TALL), (r * .9, 1.02)], T, 36)
        k.disc("cream", r * .9, T @ at(0, 0, 1.06), 30)
        k.tube("dark", (0, 0, 1.06), (0, 0, 1.24), .03, None, T, 6)
        k.ball("flame", (0, 0, 1.50), .15, T, (1, 1, 2.1), 14, 10)
        k.ring("gold", r * 1.02, .05, T @ at(0, 0, N.CUP_TALL), 36)
        k.ring("gold", r * 1.12, .09, P @ at(u, w, .04), 36)
    for u, w in holes:
        k.disc("dark", N.HOLE_R, P @ at(u, w, .014), 40)
        k.ring("gold", N.HOLE_R * 1.12, .09, P @ at(u, w, .04), 40)
        k.ring("red", N.HOLE_R * 1.0, .035, P @ at(u, w, .05), 40)
    # where one stands before it, and the nave below
    checker(k, -9, 9, -7.5, -.3, 0)
    checker(k, -15, 15, N.PLAN, 45, -N.DROP - .02, "marble", "blue2", 2.0)
    organ(k, at(-4.8, 36, -N.DROP), (2, None, None), (None, 5, None), False)
    wall(k, at(-15, 44.5, -N.DROP), 30, 26, [2.6, 27.4], 3.0, 12, 5, 3)
    wall(k, at(-15, 0, -N.DROP) @ turn("Z", 90), 45, 26, [6, 15, 24, 33, 41], 4.0, 13, 5.5, 20)
    wall(k, at(15, 0, -N.DROP) @ turn("Z", 90) @ Matrix.Scale(-1, 4, (0, 1, 0)), 45, 26, [6, 15, 24, 33, 41], 4.0, 13, 5.5, 40)
    vault(k, -15.4, 15.4, 0, 45, 14.5, 5.5, 5)
    # the pawns
    trace = None
    for seed in range(400):
        t = []
        sec, bumps, fell = N.slide(random.Random(seed), True, cups, holes, t, -.6)
        spread = max(p[0] for p in t) - min(p[0] for p in t)
        if not fell and bumps == 3 and spread > 4.5 and sec < 5.2:
            trace = t
            break
    way = [(u, w) for u, w, _, _ in trace]
    hits = [i for i in range(1, len(trace)) if trace[i][3] == "bump" and trace[i - 1][3] != "bump"]
    for i, p in enumerate(way[::4]):
        k.mark(f"way{i:03d}", p[0], min(p[1], long), .1, P)
    for n, i in enumerate(hits):
        k.mark(f"hit{n}", way[i][0], way[i][1], .7, P)
    k.mark("way_end", way[-1][0], long, .1, P)
    on = lambda u, w, h=0.0: P @ Vector((u, w, h))
    i = hits[0] + 9
    p = on(*way[i], .55)
    pawn(k, *p, -70 if trace[i][0] > trace[hits[0]][0] else 70, "fall", "ivory", (30, 25))
    u, w = 2.6, 13.4
    pawn(k, u, w, .02, 14, "dive", "slate", T=P)
    u, w = holes[0]
    pawn(k, *on(u + .1, w - .1, -.52), 160, "fall", "slate", (0, 12))
    k.mark("hole", u, w, .2, P)
    pawn(k, *on(-2.8, 9.4, 0), 12, "dive", "ivory", T=None)
    pawn(k, *on(-3.0, 20.4, .0), 0, "run", "slate")
    pawn(k, 2.0, 2.0, .02, 4, "dive", "ivory", T=P)
    k.mark("diver", 2.0, 2.4, .5, P)
    pawn(k, -.7, -1.0, 0, 6, "run", "ivory")
    pawn(k, 2.3, -.5, 0, 20, "stand", "slate")
    pawn(k, 3.2, -1.6, 0, 30, "run", "ivory")
    c = cups[1]
    k.mark("cup", c[0], c[1], 2.1, P)
    return k, (.9, -4.9, 6.2), (.1, 10.2, -5.0), 24


def organ_scene():
    k = Kit()
    sunk, glow = (2, 5, None), (None, None, 3)
    organ(k, ONE, sunk, glow)
    W, D, S = N.KEY_WIDE, N.KEY_DEEP, N.STEP
    checker(k, -20, 18, -14, 0, 0, "marble", "blue2", 1.5)
    for i in range(16):                      # the pedals, on the floor before it
        x = .1 + i * .6
        k.box("oak", x, x + .42, -3.3, -.35, 0, .07)
        if i % 7 in (0, 1, 3, 4, 5):
            k.box("ebony", x + .40, x + .62, -1.7, -.35, .05, .16)
    k.box("dark", -13.4, -1.6, 2.2, 9, -.02, .03)            # the pit under the trumpets
    k.box("marble", -13.6, -1.45, 1.8, 2.2, 0, .9)
    k.box("gold", -13.6, -1.45, 1.75, 2.25, .9, 1.0)
    wall(k, at(-22, 13.0, 0), 46, 30, [4.2, 41.5], 4.6, 15, 4.5, 9)
    vault(k, -23, 25, -4, 13, 22, 6, 3)
    for m, i in enumerate(sunk):
        if i is None:
            continue
        x = (i + .5) * W
        k.mark(f"note{m}", x, m * D + 1.2, m * S + 2.2)
    k.mark("down", (sunk[0] + .5) * W, -.1, .1)
    k.mark("next", (glow[2] + .5) * W, 2 * D, 3 * S - .2)
    k.mark("lit", 5.5 * W, 3 * D + 2.6, 3 * S + 6)
    k.mark("trumpet", -7.0, 3 * D - 4.4, 3 * S + .5)
    k.mark("black", (5 + 1) * W - .3, 2 * D, 3 * S + .4)
    x = (sunk[0] + .5) * W
    pawn(k, x - .1, .9, .06, 10, "run", "ivory")
    pawn(k, x + .75, -1.0, .07, 25, "run", "slate")
    pawn(k, x - 1.5, -2.0, .07, -30, "run", "ivory")
    pawn(k, x + 2.6, -2.6, .07, 55, "run", "slate")
    x = (sunk[1] + .5) * W
    pawn(k, x - .28, D + .75, S + .06, -90, "shove", "ivory")
    pawn(k, x + .36, D + .85, S + .06, 90, "fall", "slate", (-16, 0))
    pawn(k, 1.6 * W, .55, S, -78, "run", "slate")
    pawn(k, 3.4 * W, .6, S, -80, "run", "ivory")
    pawn(k, 1.15 * W, D + .6, 2 * S, -84, "run", "ivory")
    pawn(k, 6.4 * W, 2 * D + .5, 3 * S, 80, "run", "slate")
    pawn(k, 2.4 * W, 2 * D + .45, 3 * S + .35, -70, "hop", "ivory")
    pawn(k, -4.45, 3 * D - 1.5, 3 * S + .46, 90, "hop", "ivory")
    pawn(k, -9.6, 3 * D - 1.9, 3 * S + 1.45, 85, "run", "slate")
    return k, (-.2, -21.0, 10.4), (-1.1, 6.0, 6.3), 24.5


def crossing(k):
    """The way over from the gallery to the altar's foot, x along it, the gallery's floor at 0."""
    span = N.SPAN
    for x0, x1, top in ((-9, 0, 0.0), (span, span + 12, 1.4)):
        k.box("stone", x0, x1, -7, 7, -15.4, top - .5)
        k.box("marble", x0, x1, -7, 7, top - .5, top - .01)
        k.box("blue", x0 + .3, x1 - .3, -7.03, -7, top - 1.8, top - .8)
        for i in range(int((x1 - x0) / 1.4)):
            k.star("gold", .22, at(x0 + .9 + i * 1.4, -7.03, top - 1.3))
        for i in range(math.ceil((x1 - x0) / 1.5)):
            for j in range(10):
                a, b = x0 + i * 1.5, -7 + j * 1.4
                k.quad("marble" if (i + j) % 2 else "tile", (a, b, top), (min(a + 1.5, x1), b, top), (min(a + 1.5, x1), b + 1.4, top), (a, b + 1.4, top))
    checker(k, 0, span, -7, 9, -15.4, "blue2", "marble", 2.2)
    wall(k, at(-9, 9, -15.4), 54, 34, [5, 14, 23, 32, 41, 49.5], 4.6, 16, 13.0, 60)
    for i in range(7):                       # the altar's steps, its curtains and crown
        k.box("marble", span + 5.2 + i * .55, span + 12, -3.4, 3.4, 1.4 + i * .3, 1.7 + i * .3)
        k.box("purple", span + 5.18 + i * .55, span + 5.75 + i * .55, -1.1, 1.1, 1.7 + i * .3, 1.72 + i * .3)
    for y in (-3.6, 3.6):
        k.tube("purple", (span + 9.6, y, 3.5), (span + 9.6, y, 11), .75, .5, n=14)
    crown(k, at(span + 9.6, 0, 11.2), 1.5)


def cradle_places():
    first = (N.SPAN - N.BALLS * 2 * N.BALL_R) / 2 + N.BALL_R
    return [first + 2 * N.BALL_R * i for i in range(N.BALLS)]


def swung(x, off, drop=0.0):
    """A censer's own frame, `off` along the way from its rest at x."""
    a = math.asin(off / N.CHAIN)
    return at(x, 0, N.CHAIN + drop) @ Matrix.Rotation(-a, 4, "Y") @ at(0, 0, -N.CHAIN)


def cradle():
    k = Kit()
    crossing(k)
    rest = -.35
    xs = cradle_places()
    off = [0.0] * N.BALLS
    off[-1] = 3.6
    for i, x in enumerate(xs):
        censer(k, swung(x, off[i], rest), chain=N.CHAIN, seed=i, smoke=7 if i in (0, N.BALLS - 1) else 4, lean=1.6 if i == N.BALLS - 1 else 0)
    k.box("walnut", 2, N.SPAN - 2, -.6, .6, N.CHAIN + rest, N.CHAIN + rest + .7)
    k.box("gold", 2, N.SPAN - 2, -.66, .66, N.CHAIN + rest + .62, N.CHAIN + rest + .78)
    spot = lambda i, dx=0.0, dy=0.0, h=0.0: tuple(swung(xs[i], off[i], rest) @ Vector((dx, dy, h)))
    pawn(k, *spot(1, -.2, -.2, .45), -90, "fall", "ivory", (-52, 0))
    pawn(k, *spot(2, .1, -.35, .72), -90, "hop", "slate")
    pawn(k, *spot(3, -.4, -.2, .80), -90, "hop", "ivory")
    pawn(k, *spot(3, .75, .1, .70), -95, "hop", "slate")
    pawn(k, *spot(4, .15, -1.75, .15), 200, "fall", "slate", (-20, 48))
    pawn(k, *spot(5, .0, -.1, .76), -90, "hop", "ivory")
    a = swung(xs[-1], off[-1], rest)
    pawn(k, -.35, -.3, .02, -90, "stand", "ivory", T=a)
    pawn(k, .60, .1, .02, 90, "shove", "slate", T=a)
    pawn(k, -1.0, -.8, 0, -90, "run", "slate")
    pawn(k, -2.5, .4, 0, -90, "stand", "ivory")
    pawn(k, -3.9, -1.2, 0, -90, "run", "ivory")
    pawn(k, N.SPAN + 1.6, -.4, 1.4, -90, "run", "slate")
    k.mark("hit", (xs[0] + xs[1]) / 2, -1.2, rest - .75)
    k.mark("first", *spot(0, 0, 0, 2.2))
    k.mark("last", *spot(N.BALLS - 1, 0, 0, 2.0))
    k.mark("off", *spot(4, .4, -1.9, .2))
    k.mark("hops", *spot(3, .1, 0, 2.0))
    k.mark("gallery", -3.0, -2, 1.9)
    k.mark("altar", N.SPAN + 4.6, -2, 3.4)
    for n in range(9):                       # the ways the two end censers swing
        for name, i, side in (("in", 0, -1), ("out", N.BALLS - 1, 1)):
            k.mark(f"{name}{n}", *(swung(xs[i], side * N.SWING * n / 8, rest) @ Vector((0, -1.5, -.75))))
    return k, (14.2, -26.0, 6.2), (15.8, 0, .5), 25.5


def ship():
    """The other way for the last course: one censer for everybody."""
    k = Kit()
    crossing(k)
    long, r = 18.0, 3.2
    N_CHAIN = N.CHAIN
    mid = N.SPAN / 2
    half = mid - r - .5
    low = -long * (1 - math.cos(math.asin(half / long)))
    a = math.radians(-24)
    T = at(mid, 0, low + long) @ Matrix.Rotation(-a, 4, "Y") @ at(0, 0, -long)
    censer(k, T, r=r, chain=long, seed=3, smoke=12, lean=-1.6, lid=3.6)
    rng = random.Random(4)
    for i in range(7):
        b = 2 * math.pi * i / 7 + .3
        q = 2.05
        pawn(k, q * math.cos(b), q * math.sin(b), .02, math.degrees(b) + (90 if i % 2 else -60), rng.choice(("stand", "shove", "run", "hop")), "ivory" if i % 2 else "slate", T=T)
    for n in range(13):
        b = math.asin(half / long) * (n / 6 - 1)
        k.mark(f"arc{n:02d}", mid + long * math.sin(b), -2.0, low + long * (1 - math.cos(b)) - 2.4)
    pawn(k, -1.0, -.8, 0, -90, "run", "slate")
    pawn(k, -2.4, .6, 0, -90, "stand", "ivory")
    k.mark("board", mid + long * math.sin(a), -3.4, low + long * (1 - math.cos(a)) + 1.2)
    return k, (15.3, -30.0, 3.0), (16.4, 0, .1), 25


def ski():
    """The other way for the slide: the wax broken off, flown over with the slide's own speed."""
    k = Kit()
    tilt = math.degrees(N.TILT)
    for i, (y0, y1, z0, lift) in enumerate(((0, 9.5, 0, True), (16.4, 25.0, -4.6, False))):
        T = at(0, y0, z0) @ turn("X", -tilt)
        long = (y1 - y0) / math.cos(math.radians(tilt))
        shift = 0 if i == 0 else 1.6
        half = 4.2 if i == 0 else 2.6
        k.box("wax", shift - half, shift + half, 0, long, -.5, 0, T)
        for s in (-1, 1):
            a, b = sorted((shift + s * half, shift + s * (half + .35)))
            tall = .35 if s > 0 else 1.0                          # the near side low, to see in
            k.box("marble", a, b, 0, long, -.5, tall, T)
            k.box("gold", a - .04, b + .04, 0, long, tall, tall + .1, T)
        if lift:
            U = T @ at(0, long, 0) @ turn("X", 32)
            k.box("wax2", -half, half, -.1, 1.5, -.35, .02, U)
            k.mark("lip", 0, 1.5, .1, U)
        else:
            k.mark("spout", shift, 0, .1, T)
            for s in (-1, 1):
                for y in (.5, 7.5):
                    k.tube("gold", (shift + s * (half + .2), y, 1.0 - y * math.tan(N.TILT)), (shift + s * (half + .2), y, 14), .06, None, at(0, y0, z0), 8)
                    for z in range(3, 14):
                        k.ring("gold", .13, .04, at(shift + s * (half + .2), y0 + y, z0 + z) @ turn("X", 90) @ turn("Y", 90 * (z % 2)), 12, 5)
    checker(k, -9, 9, -6, 0, 0)
    checker(k, -13, 13, 0, 40, -11, "marble", "blue2", 2.0)
    for m, e, top in (("marble", .7, -9.9), ("gold", .5, -9.82), ("wax2", 0, -9.75)):       # a basin of wax under the gap
        k.box(m, -4 - e, 4.6 + e, 9.0 - e, 17.5 + e, -11, top)
    wall(k, at(-13, 40, -11), 26, 28, [4, 13, 22], 4.0, 13, 6, 3)
    wall(k, at(-13, 0, -11) @ turn("Z", 90), 40, 28, [6, 15, 24, 33], 4.0, 13, 6, 20)
    vault(k, -13.4, 13.4, 0, 40, 14, 5.5, 5)
    drop = lambda y: -y * math.tan(N.TILT)
    pawn(k, .4, 12.6, -1.75, 4, "dive", "ivory")
    pawn(k, 1.9, 14.6, -2.35, -6, "dive", "slate")
    pawn(k, -.4, 14.2, -5.6, 0, "fall", "ivory", (25, 40))
    pawn(k, 1.2, 6.3, drop(6.3) + .12, 2, "dive", "slate")
    pawn(k, 1.6, -.9, 0, 0, "run", "ivory")
    pawn(k, 2.6, -2.6, 0, 10, "run", "slate")
    for n in range(9):                       # the flight: off the lip at 9 m/s, 13 degrees up
        t = n / 8 * .84
        k.mark(f"fly{n}", .9, 10.9 + 8.9 * t, -2.6 + 2.1 * t - 4.905 * t * t)
    k.mark("gap", 1.0, 13.6, -4.4)
    k.mark("spout", 1.6, 20.5, -4.0)
    return k, (19.5, 3.5, 3.2), (.6, 12.2, -2.6), 25


def pipes():
    """The cheap way for the organ's first act: what stands there now, as pipes one knows."""
    k = Kit()
    S, wide, deep = N.STEP, 2.4, 2.2
    heights = {(0, 0): 0, (0, 1): 1, (0, 2): 0, (0, 3): .5, (1, 0): 0, (1, 1): 1, (1, 2): .3, (2, 0): .8, (2, 1): 0, (2, 2): 1, (2, 3): 0}
    for (rank, c), up in heights.items():
        n = 4 if rank != 1 else 3
        x, y = (c - (n - 1) / 2) * wide + 4.8, (rank + .5) * deep
        top = rank * S + .1 + up * S
        r = 1.05
        k.lathe("silver", [(r, -3), (r, top - .12), (r * 1.05, top - .1), (r * 1.05, top)], at(x, y, 0), 36)
        k.disc("white", r * .93, at(x, y, top + .01), 32)
        k.ring("gold" if up < .9 else "green", r * 1.04, .07, at(x, y, top), 36)
        z = max(rank * S * .55, top - 1.9)
        k.box("dark", -.62, .62, -r * 1.02, -r * .6, z, z + .42, at(x, y, 0))
        k.box("gold", -.75, .75, -r * 1.05, -r * .55, z - .22, z, at(x, y, 0))
        k.put("gold", [(-.7, -r * 1.04, z + .42), (.7, -r * 1.04, z + .42), (0, -r * 1.04, z + 1.25)], [(0, 1, 2)], at(x, y, 0))
    back = 3 * deep
    k.box("walnut", -1, 10.6, back, back + 2.4, -.4, 3 * S)
    k.box("walnut", -1.6, 11.2, back + 2.4, back + 4, -.4, 3 * S + 1.5)
    k.box("gold", -1.7, 11.3, back + 2.3, back + 4, 3 * S + 1.5, 3 * S + 1.7)
    for j in range(-7, 8):
        pipe(k, 4.8 + j * .74, back + 2.95, 3 * S + 1.7, .33, 8.2 - abs(j) * .62, ONE)
    checker(k, -12, 22, -14, 0, 0, "marble", "blue2", 1.5)
    wall(k, at(-14, 11.0, 0), 38, 30, [6, 32], 4.6, 15, 4.5, 9)
    vault(k, -15, 25, -4, 11, 22, 6, 3)
    pawn(k, 1.2 + 2.4, 1.0, S + .12, -40, "stand", "ivory")
    pawn(k, 4.8, 3.2, 2 * S + .12, 10, "hop", "slate")
    pawn(k, 1.2, 1.0, .12, 0, "run", "slate")
    pawn(k, 7.4, -1.2, 0, 30, "run", "ivory")
    return k, (10.6, -13.5, 7.4), (4.2, 4.0, 5.6), 25


SCENES = dict(pinball=pinball, organ=organ_scene, cradle=cradle, ski=ski, pipes=pipes, ship=ship)


def render(name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    k, eye, look, lens = SCENES[name]()
    k.build(scene)
    cam = bpy.data.objects.new("eye", bpy.data.cameras.new("eye"))
    cam.data.lens = lens
    cam.data.clip_end = 400
    cam.location = eye
    cam.rotation_euler = (Vector(look) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(cam)
    scene.camera = cam
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy, sun.data.angle = 1.9, math.radians(18)
    sun.rotation_euler = (math.radians(42), math.radians(-14), math.radians(-24))
    scene.collection.objects.link(sun)
    world = bpy.data.worlds.new("light")
    scene.world = world
    world.use_nodes = True
    back = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    back.inputs[0].default_value = (.80, .87, 1.0, 1)
    back.inputs[1].default_value = .72
    for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            scene.render.engine = engine
            break
        except TypeError:
            continue
    scene.eevee.taa_render_samples = 24
    scene.view_settings.view_transform = "Standard"
    scene.render.resolution_x, scene.render.resolution_y = WIDE, HIGH
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "JPEG"
    scene.render.image_settings.quality = QUALITY
    scene.render.filepath = os.path.join(OUT, name + ".jpg")
    bpy.context.view_layer.update()
    marks = {}
    for m, p in k.marks.items():
        q = world_to_camera_view(scene, cam, Vector(p))
        marks[m] = [round(q.x, 5), round(1 - q.y, 5), round(q.z, 3)]
    with open(os.path.join(OUT, name + ".json"), "w", encoding="utf-8") as f:
        json.dump(marks, f)
    bpy.ops.render.render(write_still=True)
    print("done", name, sum(len(v) for v in k.v.values()), "points", flush=True)


if __name__ == "__main__":            # chapel_stair_ideas_scenes.py borrows the shapes above
    for one in WANT or list(SCENES):
        render(one)
