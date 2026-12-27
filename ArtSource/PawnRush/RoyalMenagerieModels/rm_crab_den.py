"""The crabs' dens at the two ends of their beach (R1121, 2026-12-27 night; the user, a picture of a crab half in a rock
that hung out over the tier's wall: "게랑 돌이 튀어나오는 것"). The file of crabs is longer than the beach, so its inner end
walks out past the tier's edge. Until then a heap of boulders hung in the air there and the crabs walked through it. Now:

  - the tower: a round bastion of the tiers' laid marble, a chess rook's battlements on it, stands in the waterfall's pool
    against the wall and carries the end of the file on sand;
  - two dens: boulders behind the file and a flat slab lying on them over it, the front open - nothing of the crab (3.5 m
    along the file, 1.2 m before it, 1 m behind it, 1.13 m high; measured on its walks) touches a rock. The outer one ends
    at the bars.

Numbers: RoyalMenagerieTimes (CrabB, CrabR0, RockIn, RockOut), RoyalMenagerieBuilder.Devices Crabs(). Local frame: x
across the file (+ to the giraffes, the claws' side), r out from the cage's middle."""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh
import bpy
from mathutils import Matrix, Vector

import rm_ashlar as ra
import rm_kit as k
import rm_rings as rr
import rm_t0_winch as w

B, ROCK_IN, ROCK_OUT = 23.5, 38.0, 50.5
X0, R, RC = -.27, 1.9, 33.9              # the tower: its middle line, its half width, where its round end begins
FOOT = -1.8                              # the pool's floor
WALL = .28                               # the parapet's thickness
OUT = Vector((math.sin(math.radians(B)), math.cos(math.radians(B)), 0))
SIDE = Vector((OUT.y, -OUT.x, 0))
O = Vector((0, rr.CZ, 0))


def at(x, r, z=0.0):
    return O + OUT * r + SIDE * x + Vector((0, 0, z))


class Outline:
    """The tower's face, looking out: in along its -x side from the wall, round its end, back along its +x side."""
    seg = .42

    def __init__(self, r=R, wall=rr.TIER_R0 + .1):
        self.r, self.side, self.arc = r, wall - RC, math.pi * r
        self.length = 2 * self.side + self.arc

    def _d(self, u):
        if u <= self.side:
            return Vector((-1, 0, 0)), Vector((X0, RC + self.side - u, 0))
        if u >= self.side + self.arc:
            return Vector((1, 0, 0)), Vector((X0, RC + u - self.side - self.arc, 0))
        a = (u - self.side) / self.r
        return Vector((-math.cos(a), -math.sin(a), 0)), Vector((X0, RC, 0))

    def at(self, u, z, out):
        d, c = self._d(u)
        p = c + d * (self.r + out)
        return at(p.x, p.y, z)

    def normal(self, u):
        d, _ = self._d(u)
        return SIDE * d.x + OUT * d.y

    def along(self, u):
        n = self.normal(u)
        return Vector((n.y, -n.x, 0)) if (self.at(u + .01, 0, 0) - self.at(u, 0, 0)).dot(Vector((n.y, -n.x, 0))) > 0 else Vector((-n.y, n.x, 0))


def strip(name, col, slot, fr, u0, u1, o0, o1, z0, z1, bev=.025, seg=.3):
    """A closed piece along the outline: u0 .. u1, o0 .. o1 before its face, z0 .. z1."""
    bm = bmesh.new()
    n = max(1, int(math.ceil((u1 - u0) / seg)))
    ring = []
    for i in range(n + 1):
        u = u0 + (u1 - u0) * i / n
        ring.append([bm.verts.new(fr.at(u, z, o)) for o, z in ((o0, z0), (o1, z0), (o1, z1), (o0, z1))])
    for a, b in zip(ring, ring[1:]):
        for j in range(4):
            bm.faces.new((a[j], a[(j + 1) % 4], b[(j + 1) % 4], b[j]))
    bm.faces.new(list(reversed(ring[0])))
    bm.faces.new(ring[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return w._obj(name, bm, col, (slot,), (0, 0, 0), bev)


def tower_wall():
    """Its laid stones: the tiers' courses going on round it, down into the pool."""
    fr, wl = Outline(), ra.Wall(17)
    zs = [FOOT - .4] + [ra.COURSE * i for i in range(-1, 8)]
    for i, (z0, z1) in enumerate(zip(zs, zs[1:])):
        foot = i == 0
        wl.row(fr, i, 0.0, fr.length, z0, z1, length=1.5, out=.09 if foot else 0.0, slot=1 if foot else 0, chamfer=.03 if foot else ra.CHAMFER, wander=.08)
    return wl


def tower(col):
    fr, parts = Outline(), []
    L = fr.length
    top = rr.L2
    # the crown: a marble course, a gold bead, brackets, the parapet's band standing out on them, the battlements
    parts.append(strip("RM crab tower band", col, "marble", fr, 0, L, -.2, .07, 7.70, 7.86, .03))
    parts.append(strip("RM crab tower bead", col, "gold", fr, 0, L, -.1, .1, 7.86, 7.92, .025))
    parts.append(strip("RM crab tower neck", col, "panel", fr, 0, L, -.2, .015, 7.92, 8.36, .01))
    n = 15
    for i in range(n):
        u = L * (i + .5) / n
        parts.append(strip("RM crab tower bracket", col, "marble", fr, u - .11, u + .11, -.05, .19, 8.12, 8.38, .035))
        parts.append(strip("RM crab tower bracket", col, "marble", fr, u - .085, u + .085, -.05, .10, 7.95, 8.14, .03))
    parts.append(strip("RM crab tower parapet", col, "marble", fr, 0, L, -WALL, .22, 8.36, top + .16, .04))
    n = 9
    for i in range(n):
        u = L * (i + .5) / n
        parts.append(strip("RM crab tower merlon", col, "panel", fr, u - .36, u + .36, -WALL + .02, .2, top + .13, top + .5, .05))
        parts.append(strip("RM crab tower merlon cap", col, "marble", fr, u - .40, u + .40, -WALL - .02, .24, top + .48, top + .58, .035))
    # the sand it carries
    bm = bmesh.new()
    inner = Outline(R - WALL + .02, rr.TIER_R0 + .05)
    loop = [inner.at(inner.length * i / 48, 0, 0) for i in range(49)]
    lo = [bm.verts.new(p + Vector((0, 0, top - .3))) for p in loop]
    hi = [bm.verts.new(p + Vector((0, 0, top + .028))) for p in loop]
    bm.faces.new(hi)
    for i in range(48):
        bm.faces.new((lo[i], lo[i + 1], hi[i + 1], hi[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    parts.append(w._obj("RM crab tower sand", bm, col, ("sand",), (0, 0, 0), .0))
    return parts


# ------------------------------------------------------------------ the rocks

def _boulder(name, col, x, r, z, half, rnd, turn=0.0, tip=(0.0, 0.0), low=.42, cuts=26, near=(.76, .9)):
    """The sheet's chiselled boulder (rm_z4_pond.boulder), but lying as it is told: half sizes across the file, along it
    and up; its flat underside at z; `turn`, `tip`: degrees."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=4, radius=1.0)
    planes = [(Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1) * .7 + .25)).normalized(), rnd.uniform(*near)) for _ in range(cuts)]
    planes.append((Vector((0, 0, -1)), low))
    hull = bmesh.new()
    for v in bm.verts:
        d = v.co.normalized()
        hull.verts.new(d * min([1.0] + [h / n.dot(d) for n, h in planes if n.dot(d) > 1e-3]))
    bm.free()
    bmesh.ops.convex_hull(hull, input=hull.verts[:])
    bmesh.ops.dissolve_limit(hull, angle_limit=math.radians(4), verts=hull.verts[:], edges=hull.edges[:])
    bmesh.ops.remove_doubles(hull, verts=hull.verts[:], dist=.045)      # (a hair of an edge throws the bevel's corner metres off)
    bmesh.ops.convex_hull(hull, input=hull.verts[:])
    bmesh.ops.dissolve_limit(hull, angle_limit=math.radians(4), verts=hull.verts[:], edges=hull.edges[:])
    for v in hull.verts:
        v.co = Vector((v.co.x * half[0], v.co.y * half[1], (v.co.z + low) * half[2]))
    ob = w._obj(name, hull, col, ("rock",), at(x, r, z), .0)
    ob.rotation_euler = (math.radians(tip[0]), math.radians(tip[1]), math.radians(turn - B))
    m = k.bevel(ob, min(half) * .16, 3)
    m.angle_limit = math.radians(8)
    m.profile = .6
    return ob


def boulder(name, col, x, r, z, half, rnd, *args, **kw):
    """One without a splinter: the bevel now and then throws a corner far out, then another is cut."""
    for _ in range(12):
        ob = _boulder(name, col, x, r, z, half, rnd, *args, **kw)
        me = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
        if all(abs(v.co.x) < half[0] * 1.03 and abs(v.co.y) < half[1] * 1.03 and -.03 < v.co.z < half[2] * 1.5 for v in me.vertices):
            return ob
        bpy.data.objects.remove(ob)
    raise RuntimeError("no whole boulder")


UP = 1 / 1.22          # a boulder's half height for each metre it stands (flat at -.42, its top at .8)


def den(col, r0, r1, seed, room=1.45):
    """One den over the file from r0 to r1: a row of boulders behind it, `room` high, two flat slabs across them reaching out
    over the file to x .55, a few stones on top and at the back."""
    rnd, parts, n, top = random.Random(seed), [], "RM beach rock", rr.L2 + .02
    length = r1 - r0
    posts = max(2, int(round(length / 1.15)))
    for i in range(posts):
        r = r0 + length * (i + .5) / posts
        h = room + rnd.uniform(.25, .5)
        parts.append(boulder(n, col, -1.63 + rnd.uniform(-.04, .03), r, top, (.58, length / posts * .8, h * UP), rnd, rnd.uniform(-6, 6)))
    slabs = 2 if length > 4 else 1
    for i in range(slabs):
        half = length / slabs * .5
        r = r0 + half * (2 * i + 1)
        parts.append(boulder(n, col, -.76, r, top + room + .04 * i, (1.5, half * 1.2, .86 - .1 * i), rnd, rnd.uniform(-5, 5), (rnd.uniform(-2, 2), -4.0), low=.3, cuts=34, near=(.72, .93)))
    parts.append(boulder(n, col, -1.35, r0 + length * .62, top + room + .5, (.62, .7, .5), rnd, rnd.uniform(0, 90)))
    parts.append(boulder(n, col, -1.0, r0 + length * .30, top + room + .52, (.4, .46, .34), rnd, rnd.uniform(0, 90)))
    return parts


def dens(col):
    parts = den(col, rr.TIER_R0 - 3.35, ROCK_IN - .05, 21)
    parts += den(col, ROCK_OUT + .05, rr.TIER_R1 - .1, 34)
    return parts


# ------------------------------------------------------------------ the beach's edge

def coping(col, b0, b1):
    """The marble coping on the beach's pit edge as rm_rings.tier_face makes it, but not across the tower, where the file
    goes over."""
    rin, y0, y1 = rr.TIER_R0 - rr.PROUD, rr.L2 - .14, rr.L2 + .05
    more = math.degrees(rr.OVER / rin)
    gap = [B + math.degrees(math.atan2(X0 + s * (R - .02), rr.TIER_R0)) for s in (-1, 1)]
    parts = [rr.block("RM tier coping", col, "marble", lo, hi, rin - .06, rin + .34, y0, y1, bev=.03) for lo, hi in ((b0 - more, gap[0]), (gap[1], b1 + more))]
    for b, way in ((b0, -1), (b1, 1)):
        parts.append(rr.end_coping(col, b, way, rin + .345, rr.TIER_R1 + rr.PROUD, y0, y1))
    return parts


# ------------------------------------------------------------------ a look by itself

CRAB = (-.97, 1.22, 1.75, 1.13)


def look(out):
    """Pictures with the crab's room as a red see-through box, the file at each end of its walk."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new("den")
    bpy.context.scene.collection.children.link(col)
    hidden = bpy.data.collections.new("far")
    bpy.context.scene.collection.children.link(hidden)
    tower(col)
    dens(col)
    coping(col, 20.0, 28.0)
    rr.tier_face(col, 20.0, 28.0, 0.0, rr.L2, top_slot="sand", coping=False, face=False)
    tower_wall().objects("RM z4 crab tower wall", col, hidden)
    ra.tier_wall(4, [(28.0, 20.0, rr.L2, .14)], rr.TIER_R0 - rr.PROUD, rr.TIER_R1 + rr.PROUD, ends=(2.2, 5.5)).objects("RM z4 beach wall", col, hidden)
    bpy.context.view_layer.update()
    print("TRIS", k.tris(col.all_objects))
    k.preview_materials()
    m = bpy.data.materials.new("crab room")
    m.diffuse_color = (.9, .1, .05, 1)
    m.use_nodes = True
    next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs[0].default_value = (.8, .06, .03, 1)
    for i, r in enumerate((34.25, 38.75, 43.25, 52.25)):
        x0, x1, half, h = CRAB
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        ob = k.new_object("crab room", bm, col)
        ob.data.materials.append(m)
        ob.scale = (x1 - x0, half * 2, h)
        ob.rotation_euler = (0, 0, math.radians(-B))
        ob.location = at((x0 + x1) / 2, r, rr.L2 + .03 + h / 2)
    sc, cam = k.still_setup(760, 560, lens=32)
    for name, to, frm in (("side", at(0, 35.4, 9.2), at(7.5, 30.5, 11.6)), ("pool", at(0, 34.5, 6.5), at(-5, 22, 5.0)), ("giraffes", at(0, 37, 9.4), at(9, 40, 11.5)), ("outer", at(0, 51.5, 9.5), at(7.5, 46.5, 11.2))):
        cam.location = frm
        cam.rotation_euler = (to - frm).to_track_quat("-Z", "Y").to_euler()
        sc.render.resolution_x, sc.render.resolution_y = 960, 540
        sc.render.filepath = "%s/den_%s.png" % (out, name)
        bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    look(sys.argv[sys.argv.index("--") + 1])
