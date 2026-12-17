"""K3 ⑤ the great hearth (R1097, rk-north, 2026-12-13): the chimney breast along the north wall, its firebox and brick arch,
the mantel cut into five spit racks (6 m gaps kept), the corbels, the spit forks, the ten roasts (brown back, pale belly),
the spit crank, the hearth's east cheek, the pot shelf with its copper pots.

    blender -b --factory-startup --python rk_k3_hearth.py [-- stills]

Sheet A07 (hearth, spit rack, roast, flipped roast, spit crank) - drawn as a small fireplace; the builder's hearth is the
north wall's 60 m chimney breast (BreastX0 .. BreastX1, front at MantleZ1 = 104), the mantel 4 m deep at 11.8 in pieces
(landing 30 .. 38, pieces 22 .. 24, 14 .. 16, 6 .. 8, -2 .. 0, west end -12 .. -8), so the sheet's shapes are dressed onto
those sizes: chunky soot ashlar, a red brick arch and firebox, two-course stone mantel shelf, S corbels (README: "A07 화덕이
작은 벽난로로 나왔다"). Pictures only - the builder's colliders stay; the mantel's top is at 11.8 exactly, nothing bridges a
gap, the roasts turn about their spit (the pivot = the object's origin: Unity's "RK roast <gap> front/back").
No fire, smoke or glow: the firebox stays empty (Unity adds the fire).
"""
import math, os, random, sys
import bpy, bmesh
from mathutils import Matrix, Vector, noise

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rk_k3_common as k3   # noqa: E402
from rk_k3_common import *  # noqa: E402,F401,F403

SLOTS = ["soot", "brick", "stone", "iron", "copper", "brass", "food", "ivory", "ivory", "oak"]
SOOT, BRICK, STONE, IRON, COPPER, BRASS, FOOD, IVORY, TWINE, OAK = range(10)

FACE = MantleZ1                    # the breast's face (Blender y)
FIRE_X0, FIRE_X1 = WestX0, LandingX0   # the firebox opening: -12 .. 30
SPRING, CROWN, RING = 4.6, 9.5, 1.3   # the arch: springing, intrados crown, ring depth (radial)
RECESS = 1.3                       # the firebox's back behind the face
SHELF_Z = 18.4                     # the pot shelf's top


def ellipse(t, rx, rz):
    return Vector((rx * math.cos(t), rz * math.sin(t)))


def ellipse_normal(t, rx, rz):
    return Vector((rz * math.cos(t), rx * math.sin(t))).normalized()


def arch_ring(bm, cx, cz, rx, rz, thick, depth, y_face, count, mat, gap=.05, r=.06, seg=2):
    """A semi-elliptic arch of wedge bricks: inner ellipse (rx, rz) round (cx, cz) in the x-z plane at y_face, each wedge
    offset along the ellipse's true normal (an even ring), `depth` deep into +y."""
    # equal arc-length steps along the inner ellipse
    ts = [math.pi * i / 2000 for i in range(2001)]
    pts = [ellipse(t, rx, rz) for t in ts]
    acc = [0.0]
    for a, b in zip(pts, pts[1:]):
        acc.append(acc[-1] + (b - a).length)
    total = acc[-1]

    def t_at(s):
        for i in range(1, len(acc)):
            if acc[i] >= s:
                f = (s - acc[i - 1]) / max(1e-9, acc[i] - acc[i - 1])
                return ts[i - 1] + (ts[i] - ts[i - 1]) * f
        return math.pi
    for i in range(count):
        s0, s1 = total * i / count + gap / 2, total * (i + 1) / count - gap / 2
        t0, t1 = t_at(s0), t_at(s1)
        key = 1.18 if i == count // 2 else (1.0 + .06 * ((i * 7) % 3))
        quad = []
        for t, outer in ((t0, False), (t0, True), (t1, True), (t1, False)):
            p = ellipse(t, rx, rz)
            if outer:
                p = p + ellipse_normal(t, rx, rz) * thick * key
            quad.append((cx + p.x, cz + p.y))
        front = [bm.verts.new((x, y_face, z)) for x, z in quad]
        back = [bm.verts.new((x, y_face + depth, z)) for x, z in quad]
        fs = [bm.faces.new(front), bm.faces.new(back[::-1])]
        for j in range(4):
            a, b = j, (j + 1) % 4
            fs.append(bm.faces.new((front[b], front[a], back[a], back[b])))
        for f in fs:
            f.material_index = mat
        bmesh.ops.recalc_face_normals(bm, faces=fs)
        k3._bevel_new(bm, fs, r, seg)


def breast(col):
    """The chimney breast: soot ashlar over the mantel, the spandrels, the west return, the firebox and its arch."""
    bm = bmesh.new()
    # over the mantel: courses of chunky soot blocks, the whole breast (11.8 .. 24)
    courses(bm, (BreastX0, FACE, MantleY), (1, 0, 0), (0, -1, 0), BreastX1 - BreastX0, SHELF_Z - .6 - MantleY,
            [1.05, .85], unit=(1.6, 2.8), depth=.7, gap=.07, r=.09, seg=2, mat=SOOT, seed=11, proud=.05)
    courses(bm, (BreastX0, FACE, SHELF_Z + .02), (1, 0, 0), (0, -1, 0), BreastX1 - BreastX0, WallTop - SHELF_Z - .02,
            [1.0, .8], unit=(1.6, 2.8), depth=.7, gap=.07, r=.09, seg=1, mat=SOOT, seed=12, proud=.05, start_row=1)
    # the course behind the pot shelf's level (SHELF_Z - .6 .. + .02): seen past the shelf's ends
    courses(bm, (BreastX0, FACE, SHELF_Z - .6), (1, 0, 0), (0, -1, 0), BreastX1 - BreastX0, .62, [.62],
            unit=(1.6, 2.8), depth=.7, gap=.07, r=.09, seg=1, mat=SOOT, seed=16, proud=.05)
    # behind the pot stair (x -22 .. -12, the floor to the mantel's height)
    courses(bm, (BreastX0, FACE, 0.0), (1, 0, 0), (0, -1, 0), FIRE_X0 - BreastX0, MantleY, [1.05, .85],
            unit=(1.6, 2.8), depth=.7, gap=.07, r=.09, seg=1, mat=SOOT, seed=13, proud=.04)
    # the west return (x = -22, facing the serving gallery: y 104 .. 112)
    courses(bm, (BreastX0, RoomZ1, 0.0), (0, -1, 0), (-1, 0, 0), RoomZ1 - FACE, WallTop, [1.05, .85],
            unit=(1.6, 2.8), depth=.7, gap=.07, r=.09, seg=1, mat=SOOT, seed=14, proud=.04)
    # the east return (x = 38, over the east cheek's coping at 14: y 104 .. 112), seen from the hob strip
    courses(bm, (BreastX1, FACE, MantleY + 2.2), (0, 1, 0), (1, 0, 0), RoomZ1 - FACE, WallTop - MantleY - 2.2,
            [1.0, .8], unit=(1.6, 2.8), depth=.7, gap=.07, r=.09, seg=1, mat=SOOT, seed=15, proud=.04)
    # the jambs' quoins (the firebox's returns, x -12 and 30, the floor to the springing)
    for x, sgn in ((FIRE_X0, 1), (FIRE_X1, -1)):
        z, i = 0.0, 0
        while z < SPRING - .01:
            h = min(.95, SPRING - z)
            w = 1.5 if i % 2 == 0 else 1.1
            block(bm, (x + sgn * w / 2, FACE + RECESS / 2 - .03, z + h / 2), (w - .06, RECESS + .08, h - .06), .09, 2, SOOT)
            z += h
            i += 1
    # the spandrels between the arch's back and the mantel (flat soot, mostly behind the pieces)
    cx, rx = (FIRE_X0 + FIRE_X1) / 2, (FIRE_X1 - FIRE_X0) / 2
    rz = CROWN - SPRING
    out = []
    for i in range(65):
        t = math.pi * i / 64
        p = ellipse(t, rx, rz) + ellipse_normal(t, rx, rz) * RING
        out.append((cx + p.x, SPRING + p.y))
    # the outline: up the east jamb, along under the mantel, down the west jamb, then back east along the ring's back
    outline = [(FIRE_X1, SPRING), (FIRE_X1, MantleY), (FIRE_X0, MantleY), (FIRE_X0, SPRING)]
    ring_pts = [(x, z) for x, z in reversed(out) if FIRE_X0 + .05 < x < FIRE_X1 - .05]
    loop = outline + ring_pts
    vs = [bm.verts.new((x, FACE + .02, z)) for x, z in loop]
    try:
        f = bm.faces.new(vs)
        f.material_index = SOOT
        bmesh.ops.triangulate(bm, faces=[f], quad_method="BEAUTY", ngon_method="EAR_CLIP")
    except ValueError:
        pass
    ob = k3.obj("K3 chimney breast", bm, col, SLOTS)
    k3.uvs(ob, salt=1)

    # the firebox: brick back and returns, the soot hearthstone, the arch ring of red brick
    bm = bmesh.new()
    plate(bm, FIRE_X0, FIRE_X1, FACE + RECESS, FACE + RECESS + .3, 0.0, MantleY, BRICK)
    plate(bm, FIRE_X0, FIRE_X1, FACE - .02, FACE + RECESS, -.05, .35, SOOT)            # the hearthstone
    plate(bm, FIRE_X1 - .1, BreastX1, FACE - .02, FACE + RECESS + .3, 0.0, MantleY, SOOT)   # behind the landing pier
    arch_ring(bm, cx, SPRING, rx, rz, RING, RECESS, FACE - .01, 41, BRICK)
    # the soffit behind the ring: brick, so the arch reads deep
    ob2 = k3.obj("K3 firebox", bm, col, SLOTS)
    k3.uvs(ob2, salt=2)
    # fire dogs: low iron grates along the hearthstone (empty: no logs, no fire)
    bm = bmesh.new()
    for x in [FIRE_X0 + 4 + 8.5 * i for i in range(5)]:
        for dy in (.0, 1.0):
            tube(bm, (x - 2.6, FACE + .1 + dy, .75), (x + 2.6, FACE + .1 + dy, .75), .08, 8, IRON)
        for dx in (-2.4, -.8, .8, 2.4):
            tube(bm, (x + dx, FACE - .1, .75), (x + dx, FACE + 1.25, .75), .07, 8, IRON)
        for dx in (-2.5, 2.5):
            for dy in (-.15, 1.15):
                tube(bm, (x + dx, FACE + dy, .35), (x + dx, FACE + dy, 1.15), .09, 8, IRON)
            ball(bm, (x + dx, FACE - .15, 1.25), .17, 10, 6, BRASS)
    ob3 = k3.obj("K3 fire dogs", bm, col, SLOTS)
    k3.uvs(ob3, salt=3)
    return [ob, ob2, ob3]


def mantel(col):
    """The mantel pieces (two courses of stone blocks, top flush at 11.8), their S corbels, the landing's pier."""
    bm = bmesh.new()
    rnd = random.Random(5)
    pieces = [(LandingX0, LandingX1, LandingZ0)] + [(x0 - Piece, x0, MantleZ0) for x0 in RoastGapX0[:-1]] + \
             [(WestX0, WestX1, MantleZ0)]
    for x0, x1, z0 in pieces:
        # the top course: blocks laid across the shelf (front to back), 1 m to 1.4 m wide; top exactly at MantleY
        x = x0
        while x < x1 - 1e-6:
            w = min(rnd.uniform(1.0, 1.4), x1 - x)
            if x1 - x - w < .6:
                w = x1 - x
            block(bm, (x + w / 2, (z0 - .06 + FACE) / 2, MantleY - .26), (w - .05, FACE - z0 + .06, .52), .07, 2, STONE)
            x += w
        # the lower course: set back 0.1, longer blocks along the front
        x = x0
        while x < x1 - 1e-6:
            w = min(rnd.uniform(1.6, 2.4), x1 - x)
            if x1 - x - w < .8:
                w = x1 - x
            block(bm, (x + w / 2, (z0 + .1 + FACE) / 2, MantleY - .52 - .5), (w - .05, FACE - z0 - .1, 1.0), .08, 2, STONE)
            x += w
    ob = k3.obj("K3 mantel", bm, col, SLOTS)
    k3.uvs(ob, salt=4)

    # corbels: an S bracket under each piece's ends (sheet), from the face out to the front, kept inside the piece
    bm = bmesh.new()
    # (out from the face, z under the deck's underside): the sheet's scroll - a square head, an ogee back to the face
    prof = [(3.45, -.02), (3.45, -.55), (3.3, -.72), (2.95, -.8), (2.55, -.88), (2.2, -1.05), (1.95, -1.35),
            (1.75, -1.75), (1.5, -2.15), (1.15, -2.45), (.75, -2.62), (.35, -2.7), (0.0, -2.72), (0.0, -.02)]
    bottom = MantleY - 1.55

    def corbel(xc, w):
        top = [bm.verts.new((xc - w / 2, FACE - o, bottom + z)) for o, z in prof]
        bot = [bm.verts.new((xc + w / 2, FACE - o, bottom + z)) for o, z in prof]
        fs = [bm.faces.new(top), bm.faces.new(bot[::-1])]
        n = len(prof)
        for j in range(n):
            a, b = j, (j + 1) % n
            fs.append(bm.faces.new((top[a], top[b], bot[b], bot[a])))
        for f in fs:
            f.material_index = STONE
        bmesh.ops.recalc_face_normals(bm, faces=fs)
        k3._bevel_new(bm, fs, .06, 2)
    for x0, x1, z0 in pieces[1:]:
        if x1 - x0 <= 2.01:
            corbel((x0 + x1) / 2, 1.5)
        else:
            corbel(x0 + .9, 1.4)
            corbel(x1 - .9, 1.4)
    obc = k3.obj("K3 corbels", bm, col, SLOTS, smooth_angle=True)
    k3.uvs(obc, salt=5)

    # the landing's pier: stone ashlar under the landing (x 30 .. 38, y 100 .. 104, the floor to its underside)
    bm = bmesh.new()
    under = MantleY - 1.0
    courses(bm, (LandingX0, MantleZ0, 0.0), (1, 0, 0), (0, -1, 0), LandingX1 - LandingX0, under, [1.0, .8],
            unit=(1.3, 2.2), depth=FACE - MantleZ0, gap=.07, r=.09, seg=2, mat=STONE, seed=21, proud=.04)
    # its west face toward the firebox (x = 30) - the face's blocks already reach it; a quoin stack makes the corner
    obp = k3.obj("K3 landing pier", bm, col, SLOTS)
    k3.uvs(obp, salt=6)
    return [ob, obc, obp]


def spit_forks(col):
    """The spit racks: an iron fork bolted to each gap's end faces at both lanes, the spit's cradle at SpitY (sheet A07's
    forked stands, here on the mantel's end faces; 0.32 m into the gap at most)."""
    bm = bmesh.new()
    for x0 in RoastGapX0:
        for xf, sgn in ((x0, 1), (x0 + RoastGap, -1)):
            for z in RoastLaneZ:
                # back plate on the end face
                plate(bm, xf + sgn * 0.0 - (0 if sgn > 0 else .06), xf + (.06 if sgn > 0 else 0), z - .42, z + .42,
                      SpitY - 1.7, SpitY + .3, IRON)
                k3.rivets(bm, [(xf + sgn * .07, z + dz, SpitY + dzz) for dz in (-.3, .3) for dzz in (-1.5, -.1)],
                          (sgn, 0, 0), .07, BRASS)
                # the upright and the fork (two prongs round the spit), from the plate out 0.2
                xo = xf + sgn * .2
                block(bm, (xo, z, SpitY - .75), (.22, .3, 1.5), .04, 1, IRON)
                for dz in (-1, 1):
                    tube(bm, (xo, z + dz * .2, SpitY - .25), (xo, z + dz * .22, SpitY + .05), .07, 8, IRON)
                    tube(bm, (xo, z + dz * .22, SpitY + .05), (xo, z + dz * .36, SpitY + .38), .065, 8, IRON)
                    ball(bm, (xo, z + dz * .37, SpitY + .41), .09, 8, 5, IRON)
                block(bm, (xo, z, SpitY - .2), (.22, .58, .14), .03, 1, IRON)
                # the diagonal brace back to the plate
                tube(bm, (xf + sgn * .04, z, SpitY - 1.6), (xo, z, SpitY - .9), .06, 8, IRON)
    ob = k3.obj("K3 spit forks", bm, col, SLOTS)
    k3.uvs(ob, salt=7)
    return ob


def roasts(col, flipped=()):
    """Ten roasts on their pivots; `flipped` = (gap, lane) shown pale side up (the swung pose, for stills)."""
    obs = []
    import rk_k3_roast   # the real-looking roast (its own texture, user 12-13)
    src = rk_k3_roast.roast_mesh("K3 roast", col, 3)
    for g, x0 in enumerate(RoastGapX0):
        for lane, z in enumerate(RoastLaneZ):
            ob = src if (g, lane) == (0, 0) else src.copy()
            if ob is not src:
                col.objects.link(ob)
            ob.name = "K3 roast %d %s" % (g + 1, "front" if lane == 0 else "back")
            ob.location = (x0 + RoastGap / 2, z, SpitY)
            ob.rotation_euler = (math.pi if (g, lane) in flipped else 0.0, 0, 0)
            obs.append(ob)
    return obs


def crank(col, at=(31.0, 97.9), turn=.25):
    """The spit crank (sheet A07): a big spoked iron wheel on a horizontal axle (along x, toward the hearth's spits), its
    brass hub, a brass gear at the axle's other end, two riveted iron A frames of flat plate on a two-block stone base."""
    bm = bmesh.new()
    cx, cy = at
    ax_z = 4.0
    # stone base: two chunky pillowed blocks under each frame, a long one under both
    block(bm, (0, 0, .55), (3.6, 2.2, 1.1), .16, 2, STONE)
    block(bm, (-.85, 0, 1.45), (1.6, 1.9, .7), .14, 2, STONE)
    block(bm, (.9, 0, 1.45), (1.7, 1.9, .7), .14, 2, STONE)
    base = 1.8
    # two A frames (in the y-z plane) at x -0.6 and +0.6: flat iron legs, a foot plate, a bearing block, rivets
    for x in (-.6, .6):
        block(bm, (x, 0, base + .06), (.5, 1.9, .12), .02, 1, IRON)
        for sy in (-1, 1):
            a0, a1 = Vector((x, sy * .82, base + .1)), Vector((x, sy * .12, ax_z - .1))
            d = a1 - a0
            L = d.length
            c = (a0 + a1) / 2
            part = bmesh.new()
            bmesh.ops.create_cube(part, size=1.0)
            for f in part.faces:
                f.material_index = IRON
            ang = math.atan2(d.y, d.z)
            m = Matrix.Translation(c) @ Matrix.Rotation(-ang, 4, "X") @ Matrix.Diagonal((.16, .26, L, 1))
            k3.merge(bm, part, m)
            k3.rivets(bm, [a0 + d * t + Vector((math.copysign(.09, x), 0, 0)) for t in (.2, .45, .7)],
                      (math.copysign(1, x), 0, 0), .045, BRASS, 6)
        block(bm, (x, 0, ax_z), (.3, .55, .55), .05, 1, IRON)
        block(bm, (x, 0, base + 1.0), (.14, 1.1, .16), .02, 1, IRON)
    # axle, the wheel at +x (east), the gear at -x (toward the hearth)
    tube(bm, (-1.5, 0, ax_z), (1.55, 0, ax_z), .16, 14, IRON)
    wx, R = 1.25, 2.15
    k3.lathe_into(bm, [(R - .26, -.17), (R, -.17), (R + .03, -.1), (R + .03, .1), (R, .17), (R - .26, .17),
                       (R - .29, 0)], (wx, 0, ax_z), 56, IRON, False, False, axis="x")
    for i in range(6):
        a = turn + math.pi * 2 * i / 6
        dvec = Vector((0, math.cos(a), math.sin(a)))
        part = bmesh.new()
        bmesh.ops.create_cube(part, size=1.0)
        for f in part.faces:
            f.material_index = IRON
        m = Matrix.Translation(Vector((wx, 0, ax_z)) + dvec * (R / 2)) @ Matrix.Rotation(a, 4, "X") @ \
            Matrix.Diagonal((.12, R - .1, .16, 1))
        k3.merge(bm, part, m)
    k3.lathe_into(bm, [(.0, -.3), (.36, -.3), (.46, -.12), (.46, .12), (.36, .3), (.0, .3)], (wx, 0, ax_z), 20, IRON,
                  True, True, axis="x")
    k3.lathe_into(bm, [(.0, -.05), (.3, -.05), (.26, .12), (.14, .2), (.0, .22)], (wx + .3, 0, ax_z), 18, BRASS,
                  True, False, axis="x")
    k3.gear(bm, (-1.15, 0, ax_z), "x", 1.05, .26, 22, .2, BRASS)
    k3.lathe_into(bm, [(.0, -.2), (.34, -.2), (.34, .2), (.0, .2)], (-1.15, 0, ax_z), 16, BRASS, True, True, axis="x")
    k3.lathe_into(bm, [(.98, -.15), (1.0, -.15), (1.0, .15), (.98, .15)], (-1.15, 0, ax_z), 40, BRASS, False, False,
                  axis="x")
    ob = k3.obj("K3 spit crank", bm, col, SLOTS, smooth_angle=True)
    ob.location = (cx, cy, 0)
    ob.rotation_euler = (0, 0, math.pi)   # the wheel west, the gear east (the sheet seen from the south-west)
    k3.uvs(ob, salt=8)
    return ob


def cheek_and_shelf(col):
    """The hearth's east cheek (x 38 .. 52, y 96 .. 112, up to 14) in stone ashlar with a coping; the pot shelf on the
    breast (corbelled) and its copper pots."""
    bm = bmesh.new()
    top = MantleY + 2.2
    courses(bm, (StripX1, HobZ1, 0.0), (1, 0, 0), (0, -1, 0), RoomX1 - StripX1, top - .5, [1.0, .8], unit=(1.4, 2.4),
            depth=.8, gap=.07, r=.1, seg=1, mat=SOOT, seed=31, proud=.04)
    courses(bm, (StripX1, FACE, 0.0), (0, -1, 0), (-1, 0, 0), FACE - HobZ1, top - .5, [1.0, .8], unit=(1.4, 2.4),
            depth=.8, gap=.07, r=.1, seg=1, mat=SOOT, seed=32, proud=.04)
    # coping: big slabs overhanging 0.15 on the south and west
    x = StripX1 - .15
    rnd = random.Random(33)
    while x < RoomX1 - 1e-6:
        w = min(rnd.uniform(1.8, 2.6), RoomX1 - x)
        block(bm, (x + w / 2, (HobZ1 - .15 + RoomZ1) / 2, top - .25), (w - .05, RoomZ1 - HobZ1 + .15, .5), .08, 2, STONE)
        x += w
    plate(bm, StripX1 + .3, RoomX1, HobZ1 + .5, RoomZ1, 0.0, top - .5, SOOT)          # the core
    ob = k3.obj("K3 hearth east cheek", bm, col, SLOTS)
    k3.uvs(ob, salt=9)

    bm = bmesh.new()
    sx0, sx1 = FIRE_X0 + 1.0, FIRE_X1 + 5.0
    block(bm, ((sx0 + sx1) / 2, FACE - 1.1, SHELF_Z - .3), (sx1 - sx0, 2.2, .6), .1, 2, STONE)
    for x in [sx0 + 1.5 + 4.0 * i for i in range(int((sx1 - sx0 - 2) / 4.0) + 1)]:
        prof = [(2.05, -.02), (2.05, -.4), (1.8, -.55), (1.3, -.75), (.9, -1.1), (.55, -1.6), (.25, -2.0), (0.0, -2.1), (0.0, -.02)]
        a = [bm.verts.new((x - .5, FACE - o, SHELF_Z - .6 + z)) for o, z in prof]
        b = [bm.verts.new((x + .5, FACE - o, SHELF_Z - .6 + z)) for o, z in prof]
        fs = [bm.faces.new(a), bm.faces.new(b[::-1])]
        for j in range(len(prof)):
            p, q = j, (j + 1) % len(prof)
            fs.append(bm.faces.new((a[p], a[q], b[q], b[p])))
        for f in fs:
            f.material_index = STONE
        bmesh.ops.recalc_face_normals(bm, faces=fs)
        k3._bevel_new(bm, fs, .05, 2)
    obs = k3.obj("K3 pot shelf", bm, col, SLOTS)
    k3.uvs(obs, salt=10)

    # copper pots on the shelf (concept C): stock pots and saucepans with lids, brass knobs, side handles
    bm = bmesh.new()
    rnd = random.Random(41)
    x = sx0 + 1.0
    while x < sx1 - 1.0:
        r = rnd.uniform(.6, .95)
        h = r * rnd.uniform(1.0, 1.5)
        y = FACE - 1.12
        k3.lathe_into(bm, [(0, 0), (r - .05, 0), (r, .05), (r * 1.01, h * .9), (r * 1.06, h), (r * .98, h + .02),
                           (r * .96, h * .93), (0, h * .93)], (x, y, SHELF_Z), 20, COPPER, False, False)
        # lid
        k3.lathe_into(bm, [(r * 1.0, 0), (r * .9, .06), (r * .55, r * .28), (r * .15, r * .34), (0, r * .34)],
                      (x, y, SHELF_Z + h), 20, COPPER, False, False)
        ball(bm, (x, y, SHELF_Z + h + r * .4), .09, 10, 6, BRASS)
        for s in (-1, 1):
            tube(bm, (x + s * (r + .02), y, SHELF_Z + h * .72), (x + s * (r + .2), y, SHELF_Z + h * .72), .045, 8, BRASS)
            tube(bm, (x + s * (r + .2), y, SHELF_Z + h * .55), (x + s * (r + .2), y, SHELF_Z + h * .89), .045, 8, BRASS)
        x += 2 * r + rnd.uniform(.25, .9)
    obp = k3.obj("K3 shelf pots", bm, col, SLOTS, smooth_angle=True)
    k3.uvs(obp, salt=11)
    return [ob, obs, obp]


def build(flipped=((1, 0), (3, 1))):
    col = k3.collection("K3 hearth")
    obs = breast(col) + mantel(col) + [spit_forks(col)] + roasts(col, flipped) + [crank(col)] + cheek_and_shelf(col)
    return col


def stills():
    S, R, cmp = k3.STILLS, k3.REF, k3.compare
    col = bpy.data.collections["K3 hearth"]
    allobs = list(col.all_objects)
    k3.render(os.path.join(S, "hearth.png"), (9, 103, 10), -28, 12, 118, 40, 1400, 900)
    cmp(os.path.join(R, "hearth.png"), os.path.join(S, "hearth.png"), os.path.join(S, "hearth_compare.png"))
    k3.render(os.path.join(S, "hearth_bay.png"), (19, 102, 10.5), -30, 14, 26, 40, 1200, 900)
    cmp(os.path.join(R, "spit_rack.png"), os.path.join(S, "hearth_bay.png"), os.path.join(S, "spit_rack_compare.png"))
    cr = bpy.data.objects["K3 spit crank"]
    k3.render(os.path.join(S, "spit_crank.png"), cr.location + Vector((0, 0, 3.2)), -30, 12, 16, 50, 900, 900,
              hide=[o for o in allobs if o is not cr])
    cmp(os.path.join(R, "spit_crank.png"), os.path.join(S, "spit_crank.png"), os.path.join(S, "spit_crank_compare.png"))


if __name__ == "__main__":
    k3.fresh()
    col = build()
    for o in sorted(col.all_objects, key=lambda o: o.name):
        if o.type == "MESH" and not o.name.startswith("K3 roast "):
            print("[k3 hearth]", o.name, k3.k.tris([o]))
    print("[k3 hearth] roast", k3.k.tris([bpy.data.objects["K3 roast 1 front"]]), "x10; total", k3.tris_of(col))
    k3.save("rk_k3_hearth")
    if "stills" in sys.argv:
        stills()
