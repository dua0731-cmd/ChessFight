# The places of the mini-games as GREY BOXES for concept art (the wardrobe's way: a grey box goes to the image model as its
# first picture and is painted over). The courts' own scripts build the castle and everything round the floor; the kit under
# them is swapped for one that leaves only the masses: no stones, no tiles, no plants' leaves, no gold, no studs. So every
# wall, tower, gate and roof stands exactly where it stands in the game.
#   python greybox.py <place> <view> <out.png> [width height samples]        (needs bpy, numpy; no Unity)
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import court_kit as K
import palace_front as P
from court_kit import Hole, facing, norm

WORK = os.environ.get("GREYBOX_WORK", "/tmp/gb/root")


class Grey(K.Kit):
    """The courts' kit with everything flush and plain."""

    def blocks(self, F, R, mat, depth=.05, r=.045, jitter=.012, puff=.22, tint=None, moss=0.):
        super().blocks(F, R, mat, depth, 0., 0., 0., .5)

    def cut_block(self, F, poly, worn, apex, mat, depth=.05, r=.045, puff=.22, tint=.5, moss=0.):
        super().cut_block(F, poly, worn, apex, mat, depth, 0., 0., .5)

    def drum(self, x, z, radius, y0, y1, mat, course=.65, block=1.1, depth=.05, r=.045, jitter=.012, puff=.12, top=None, arc=(0., 360.), moss=0.):
        full = abs(arc[1] - arc[0]) > 359.
        self.lathe(x, z, [(radius + depth, y0), ((radius if top is None else top) + depth, y1)], mat, n=40, arc=None if full else arc)

    def cbox(self, F, u0, u1, v0, v1, w0, w1, mat, r=.03, skip="", puff=.12, tint=None, moss=0., along=None):
        small, big = sorted((u1 - u0, v1 - v0, w1 - w0))[:2]
        if small < .1 and big < .3:                                        # irons, glazing bars, straps
            return
        super().cbox(F, u0, u1, v0, v1, w0, w1, mat, 0., skip, 0., .5)

    def arch(self, F, hole, ring, mat, n=11, front=.12, reveal=1., jamb=True, r=.05, course=.65, key=None, key_mat=None, soffit=None, back=0., tint=None, taper=0.):
        c = hole.curve(max(n, 15) | 1)
        o = self._offset(hole, c, ring)
        if jamb and hole.spring - hole.v0 > .05:
            c = np.vstack([[(hole.u - hole.half, hole.v0)], c, [(hole.u + hole.half, hole.v0)]])
            o = np.vstack([[(hole.u - hole.half - ring, hole.v0)], o, [(hole.u + hole.half + ring, hole.v0)]])
        mid = np.array([hole.u, (hole.v0 + hole.spring) / 2])
        def line(p, w):
            return F.at(p[:, 0], p[:, 1], w)
        self.grid(np.stack([line(c, front), line(o, front)]), mat, out=F.w)
        for p, w0, w1, sign in ((o, 0., front, 1), (c, -max(reveal, 0.), front, -1)):
            if w1 - w0 < .01:
                continue
            a, b = line(p, w0), line(p, w1)
            quad = np.stack([a[:-1], a[1:], b[1:], b[:-1]], 1)
            m = (p[:-1] + p[1:]) / 2 - mid
            self.faces(quad, mat, out=sign * (m[:, :1] * F.u + m[:, 1:] * F.v))

    def mould(self, path, profile, mat, y=0., closed=False, side=1, caps=True, tint=.5, moss=0., cut=0.):
        p = np.asarray(profile, float)
        out, lo, hi = p[:, 0].max(), p[:, 1].min(), p[:, 1].max()
        super().mould(path, [(0, lo), (out, lo), (out, hi), (0, hi)], mat, y, closed, side, caps)

    def cone(self, x, z, r, y, h, mat, rows=8, n=20, flare=.22, lip=.05, scallop=0., tip=.06):
        super().cone(x, z, r, y, h, mat, rows=10, n=40, flare=flare, lip=0., tip=tip)

    def slope(self, a, b, c, d, mat, rows=8, lip=.05, columns=1, under=None):
        a, b, c, d = (np.asarray(p, float) for p in (a, b, c, d))
        up = np.cross(b - a, d - a)
        if np.linalg.norm(up) < 1e-6:
            up = np.cross(b - a, c - a)
        self.faces([[a, b, c, d]], mat, out=up if up[1] > 0 else -up)
        if under:
            self.faces([[a, b, c, d]], under, out=-up if up[1] > 0 else up)

    def ridge(self, a, b, mat, r=.09, n=6):
        pass

    def finial(self, x, y, z, s, mat, n=10):
        self.lathe(x, z, [(.13 * s, 0), (.08 * s, .3 * s), (.01, s)], mat, y=y, n=10)

    def merlons(self, F, u0, u1, v, mat, **k):
        k["cap"] = None
        super().merlons(F, u0, u1, v, mat, **k)

    def round_merlons(self, *a, **k):
        k["cap"] = None
        super().round_merlons(*a, **k)

    def balustrade(self, a, b, y, mat, high=1.05, step=.42, pier=2.6, ball=None, ends=(True, True), rail=None):
        a, b = np.asarray(a, float), np.asarray(b, float)
        length = np.linalg.norm(b - a)
        d = (b - a) / length
        F = K.Frame((a[0], y, a[1]), (d[0], 0, d[1]), (0, 1, 0), (d[1], 0, -d[0]))
        k = max(1, int(round(length / pier)))
        for i in range(k + 1):
            if (i == 0 and not ends[0]) or (i == k and not ends[1]):
                continue
            s = length * i / k
            self.cbox(F, s - .3, s + .3, 0, high + .16, -.3, .3, mat)
        self.cbox(F, 0., length, 0, high, -.14, .14, mat)

    def doors(self, F, hole, wood, iron, thick=.14, planks=5, straps=3, w=0., ring=None, boss=None, split=True):
        super().doors(F, hole, wood, iron, thick, 1, 0, w, None, None, split)

    def ashlar(self, F, u0, u1, v0, v1, mat, course=.65, block=1.25, depth=.05, r=.045, jitter=.012, holes=(), **k):
        super().ashlar(F, u0, u1, v0, v1, mat, course, block, depth, r, jitter, [h for h in holes if not self.little(h)], **k)

    @staticmethod
    def little(hole):
        """A light too small for the plain wall to be cut for: its pane lies on the wall."""
        return hole.half < .6 and hole.v0 > 3.

    def window(self, F, hole, frame, glass, ring=.2, front=.08, deep=.35, **k):
        if self.little(hole):
            self.arch(F, hole, ring, frame, front=front + .1, reveal=-.06)
            return self.pane(F, hole, glass, .065)
        self.arch(F, hole, ring, frame, front=front, reveal=deep)
        self.pane(F, hole, glass, -deep)

    def pane(self, F, hole, mat, w):
        c = np.vstack([[(hole.u - hole.half, hole.v0)], hole.curve(13), [(hole.u + hole.half, hole.v0)]])
        rim, mid = F.at(c[:, 0], c[:, 1], w), F.at(hole.u, (hole.v0 + hole.spring) / 2, w)
        self.faces(np.array([[mid, rim[i], rim[(i + 1) % len(rim)]] for i in range(len(rim))]), mat, out=F.w)

    def shrub(self, x, y, z, rx, ry, rz, mats, **k):
        t = np.radians(np.linspace(-60, 90, 9))
        self.lathe(x, z, [(max(.01, rx * math.cos(a)), ry * math.sin(a)) for a in t], mats[0], y=y, n=18, crease=80)

    def hedge(self, x0, x1, y0, y1, z0, z1, mats, **k):
        self.box(x0, x1, y0, y1, z0, z1, mats[0])

    def cypress(self, x, y, z, h, r, mats, bark, seed=0):
        self.lathe(x, z, [(r * .2, 0), (r * .2, h * .06), (r * .8, h * .1), (r, h * .28), (r * .78, h * .6), (r * .35, h * .88), (.01, h)], mats[0], y=y, n=14, crease=70)

    def pole(self, x, z, y0, y1, r, mats, top, **k):
        self.lathe(x, z, [(r, y0), (r, y1)], mats[0], n=16)
        self.ball(x, y1 + r, z, r * 1.4, top)

    def nothing(self, *a, **k):
        pass
    leaves = vine = flower = stud = lantern = corbel = corbels = nothing


def plain_front():
    """The palace's front without its arms, string of little windows, quoins and lamps."""
    F = P.Front
    tower = F.tower
    def plain_tower(self, *a, **k):
        k["n"], k["rings"] = 0, ()
        return tower(self, *a, **k)
    F.tower = plain_tower
    F.crest = F.arms = F.dormers = F.bracket = F.runners = F.way_on = F.palace_back = lambda self, *a, **k: None
    def quoins(self, F_, u, v0, v1, side, front=.07, course=None, wide=(.62, .9), mat=None):
        a, b = (u, u + .75) if side > 0 else (u - .75, u)
        self.q.cbox(F_, a, b, v0, v1, -.25, self.s.depth + front, mat or self.s.trim)
    F.quoins = quoins
    def glass(self, F_, h, ring=.24):
        self.q.arch(F_, h, ring, self.s.trim, front=.2, reveal=-.03)
        self.q.pane(F_, h, self.s.glass, self.s.depth + .035)
    F._glass = glass
    def rose(self, F_, u, v, r):
        a = np.linspace(0, 2 * math.pi, 25)
        c = np.stack([np.cos(a), np.sin(a)], -1)
        rim = lambda R, w: F_.at(u + c[:, 0] * R, v + c[:, 1] * R, w)
        self.q.grid(np.stack([rim(r, .24), rim(r + .34, .24)]), self.s.trim, out=F_.w)
        self.q.grid(np.stack([rim(r, .0), rim(r, .24)]), self.s.trim)
    F.rose = rose


def floor(q, raised=True):
    """What every mini-game stands on: the section's floor, the two teams' floors 40 cm over it with a ramp each, the strip
    between them with its runner to the king's gate."""
    q.part("Floor")
    q.panel(facing("up", 0.), -22., 22., 0., 4., "floor")
    q.panel(facing("up", 0.), -2., 2., 4., 24.3, "floor")
    for a in (-1, 1):
        x0, x1 = sorted((a * 2., a * 22.))
        q.box(x0, x1, -.2, .4, 4., 24.3, "floor")
        r0, r1 = a * 12. - 2.4, a * 12. + 2.4
        q.faces([[(r0, 0, 2.2), (r1, 0, 2.2), (r1, .4, 4.), (r0, .4, 4.)]], "floor", out=(0, 1, 0))
        for x in (r0, r1):
            q.faces([[(x, 0, 2.2), (x, .4, 4.), (x, 0, 4.)]], "floor")
    q.part("Runner")
    q.box(-1.3, 1.3, 0., .03, -6., 24.3, "runner")


def pawn(q, x, z, y, h=1.5):
    """A player, to scale."""
    k = h / 1.5
    q.lathe(x, z, [(.34 * k, 0), (.38 * k, .1 * k), (.22 * k, .5 * k), (.16 * k, .78 * k), (.27 * k, .84 * k), (.27 * k, .9 * k), (.14 * k, .94 * k)], "pawn", y=y, n=20, crease=50)
    q.ball(x, y + 1.2 * k, z, .31 * k, "pawn", n=20)


def players(q):
    q.part("Players")
    for x, z in ((-.6, 11.8), (.6, 15.), (-8.6, 12.5), (-13.4, 9.4), (-11.2, 19.), (4.6, 16.4), (13.2, 18.4)):
        pawn(q, x, z, 0. if abs(x) < 2. else .4)


def pennants(q):
    """The two teams' cloths over their gates (the layouts' `pennant`)."""
    q.part("Pennants")
    for c in (-12., 12.):
        F = facing("s", 23.2)
        q.faces([[F.at(c + a, v) for a, v in ((-1.3, 14.05), (1.3, 14.05), (1.3, 12.8), (0., 12.25), (-1.3, 12.8))]], "pennant", out=F.w)


def open_front(q):
    """The place without the castle, for a new one (the user, 2027-01-01): only the three ways through stay where the game has
    them, each in a bare block of wall: the two teams' doors at x -12 and 12 and the king's shut gate between them."""
    for part in [p for p in q.parts if p.startswith("PF_")]:
        q.parts.pop(part)
    q.part("Gates")
    F = facing("s", 24.12)
    for u, half, spring, wide, high in ((-12., 2., 2.5, 3.05, 6.2), (0., 2.75, 4.35, 3.9, 8.8), (12., 2., 2.5, 3.05, 6.2)):
        hole = Hole(u, half, 0., spring)
        q.ashlar(F, u - wide, u + wide, 0., high, "wall", holes=[hole])
        q.arch(F, hole, .6, "trim", front=.16, reveal=1.)
        q.pane(F, hole, "door", -1.)
        for way, x in (("w", u - wide), ("e", u + wide)):
            q.panel(facing(way, x), 24.1, 27., 0., high, "wall")
        q.panel(facing("up", high), u - wide, u + wide, 24.1, 27., "wall")
    q.panel(facing("up", -.02), -22.9, 22.9, 23.9, 60., "floor")


def scene(place):
    """The place's masses in Blender's scene, through the kit's own way out. ("1-1o": its front left open for a new castle.)"""
    bare, place = place.endswith("o"), place.rstrip("o")
    import importlib
    K.Kit = Grey
    plain_front()
    K.ROOT = WORK
    K.FBX_META = os.path.join(WORK, "meta.txt")
    os.makedirs(WORK, exist_ok=True)
    open(K.FBX_META, "w").write("a\nguid: 0\n")
    court = importlib.import_module({"1-1": "c11_garden", "1-2": "c12_yard", "1-5": "c15_rampart"}[place])
    tidy(court, place)
    q = court.build(0)
    for part in ("SignPost",):
        q.parts.pop(part, None)
    if bare:
        open_front(q)
    floor(q)
    extras(q, place)
    if not bare:
        pennants(q)
    players(q)
    K.save_fbx("Assets/grey_%s.fbx" % place, [q], colours=False)
    return q


def tidy(court, place):
    pass


def extras(q, place):
    """What the place's layout borrows from other models, as masses."""
    if place == "1-1":
        for side in (-1, 1):
            for x, z, r, h in ((39., 3.4, 2.6, 7.), (39.2, 13.8, 2.8, 7.4)):
                q.part("Trees")
                q.lathe(side * x, z, [(.3, 0), (.25, h * .5)], "tree", y=-2.8, n=10)
                q.shrub(side * x, -2.8 + h * .72, z, r, h * .36, r, ["tree"])
            for x, z in ((26.3, 7.8), (28.9, 11.4)):
                q.part("Boats")
                q.faces([[(side * x - .7, -2.9, z - 2.2), (side * x + .7, -2.9, z - 2.2), (side * x + .7, -2.9, z + 2.2), (side * x - .7, -2.9, z + 2.2)]], "boat", out=(0, 1, 0))
                q.box(side * x - .7, side * x + .7, -3.5, -2.9, z - 2.2, z + 2.2, "boat")
    if place == "1-2":
        for side in (-1, 1):
            x = side * 22.09
            q.part("Coaches")
            for z in (2.95, 11.95, 20.95):                                  # a coach in every other arch, its nose to the court
                near, far = sorted((x + side * 2.1, x + side * 4.5))
                q.box(near, far, .75, 1.75, z - .72, z + .72, "coach")
                q.box(near + .1, far - .1, 1.75, 2.25, z - .62, z + .62, "coach")
                q.box(*sorted((x + side * 1.3, x + side * 2.1)), .75, 1.25, z - .5, z + .5, "coach")
            q.part("Horses")
            for z in (6.5, 8.4):
                def part(d0, d1, y0, y1, w):
                    q.box(*sorted((x + side * d0, x + side * d1)), y0, y1, z - w, z + w, "horse")
                part(1.3, 2.7, .95, 1.6, .3)
                part(.95, 1.4, 1.3, 2.25, .17)
                part(.45, 1.15, 1.95, 2.3, .15)
                for d in (1.4, 2.5):
                    for dz in (-.2, .2):
                        q.box(*sorted((x + side * d, x + side * (d + .18))), 0., 1., z + dz - .08, z + dz + .08, "horse")
    if place == "1-5":
        x, z, y = -22.72, 12.4, 8.15                                        # the giant rook on its stand (the other side's knight is out of both views)
        q.part("Statue")
        q.lathe(x, z, [(1.15, 0), (1.15, .5), (.95, .7), (.78, 1.2), (.66, 2.6), (.74, 3.2), (.98, 3.45), (.98, 4.1)], "statue", y=y, n=30, crease=30)
        q.round_merlons(x, z, .98, y + 4.1, "statue", n=6, high=.55, thick=.35)
        q.part("Banners")
        for side in (-1, 1):
            F = facing("w" if side > 0 else "e", side * 21.96)
            q.faces([[F.at(z + a, v) for a, v in ((-.75, 5.9), (.75, 5.9), (.75, 2.9), (0., 2.4), (-.75, 2.9))]], "banner", out=F.w)


# eye, target (x, y up, z forward), vertical field of view
VIEWS = {
    "load": ((18.6, 8.6, 1.4), (-4., 3.9, 25.), 62.),          # the game's own picture of the place
    "place": ((19.6, 9., 1.), (-4.4, 6., 26.3), 60.),          # the same corner, with the towers' tops: the concept's picture
    "near": ((16., 7.8, .8), (-6.5, 5.8, 24.), 62.),
    "front": ((0., 5.4, .6), (0., 8.6, 24.), 64.),
    "whole": ((0., 9., -14.), (0., 10.5, 24.), 62.),            # the front to its tips and both sides at once: for how front and sides go together
    "side": ((6.4, 6.7, 2.3), (-12.8, 5.7, 20.4), 62.),         # nearer, so that the map's own side fills half of it: the orders' picture
}


def light():
    import bpy
    s = bpy.context.scene
    clay = bpy.data.materials.new("Clay")
    clay.use_nodes = True
    b = clay.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (.56, .56, .53, 1)
    b.inputs["Roughness"].default_value = 1.
    b.inputs["Specular IOR Level"].default_value = 0.
    strip = clay.copy()                                                       # the runner to the king's gate, a shade darker
    strip.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.16, .16, .16, 1)
    for o in s.objects:
        if o.type == "MESH":
            for i, m in enumerate(o.data.materials):
                o.data.materials[i] = strip if m and "runner" in m.name.lower() else clay
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy, sun.data.angle = 3.5, math.radians(1.)
    sun.rotation_euler = (math.radians(34), 0, math.radians(60))             # morning, over the players' right shoulder: on the front and the far side
    s.collection.objects.link(sun)
    w = bpy.data.worlds.new("World")
    s.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (.62, .70, .80, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = .5
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.cycles.use_denoising = True
    s.cycles.max_bounces = 3
    s.view_settings.view_transform = "Standard"
    s.render.image_settings.file_format = "PNG"


def shoot(view, out, width=1536, height=1024, samples=32):
    import bpy
    from mathutils import Vector
    s = bpy.context.scene
    eye, target, fov = VIEWS[view]
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    s.collection.objects.link(cam)
    cam.location = (eye[0], eye[2], eye[1])
    cam.rotation_euler = (Vector((target[0], target[2], target[1])) - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle = math.radians(fov)
    cam.data.clip_end = 5000.
    s.camera = cam
    s.cycles.samples = samples
    s.render.resolution_x, s.render.resolution_y, s.render.resolution_percentage = width, height, 100
    s.render.filepath = out
    bpy.ops.render.render(write_still=True)


def where(view, points, aspect=1672 / 941):
    """Where points (x, y up, z forward) come out in a view's picture, in percent from its top left corner: for the order."""
    eye, target, fov = (np.asarray(a, float) for a in VIEWS[view])
    f = norm(target - eye)
    r = norm(np.cross((0., 1., 0.), f))
    u = np.cross(f, r)
    t = math.tan(math.radians(float(fov)) / 2)
    out = {}
    for name, p in points.items():
        d = np.asarray(p, float) - eye
        out[name] = (round(50 + 50 * d @ r / (d @ f) / (t * aspect)), round(50 - 50 * d @ u / (d @ f) / t))
    return out


if __name__ == "__main__":
    place, views, out = sys.argv[1:4]
    size = [int(a) for a in sys.argv[4:7]] or [1536, 1024, 32]
    scene(place)
    light()
    for v in views.split(","):
        shoot(v, out.replace("%", v), *size)
