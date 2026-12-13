"""K3 ⑥ the pot stair and the serving gallery (R1097, rk-north, 2026-12-13): eight upturned copper pots stepping up from
the mantel's west end to the serving gallery, the stone pier they sit on, the serving gallery's plaster face and stone
ledge, its front rail (stone and oak, brass balls), the serving lift, a serving counter with cloches, the exit arch with
its open oak doors.

    blender -b --factory-startup --python rk_k3_serving.py [-- stills]

Sheets A08 (pot, pot stair, serving counter, serving lift, serving rail, cloche), A01 (exit arch), A02 (plaster wall,
ledge). The builder (RoyalKitchenBuilder.Serving): step k is x WestX0 - (k+1) * 1.25 .. WestX0 - k * 1.25, y 100 .. 104,
top 11.8 + (k+1) * 0.55 (README: the sheet's stair leans sideways - the steps are straight here). Each step's tread is
the flat bottom of an upturned pot, rounded-square in plan (3.4 x 3.9 m) so the visible 1.25 m strip of each pot's
bottom lies on its step; the pots overlap westward, each on the stone pier's own step, the hidden parts inside the
next pot. The gallery: x -38 .. -22, y 96 .. 112, top 16.2; rails 1.2 high, 0.3 thick (south, and east either side of
the stair's top). The lift: the builder's picture at (-35.5, 109), 5 x 6 x 6. The exit: 12 m wide, 5 m high, x -36 ..
-24 in the north wall (y 112 .. 112.5); the doors open outward (north), flat against the passage's sides.
Pictures only: the builder's colliders stay; the counter has none (a picture against the west wall, off the way).
"""
import math, os, random, sys
import bpy, bmesh
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rk_k3_common as k3   # noqa: E402
from rk_k3_common import *  # noqa: E402,F401,F403

SLOTS = ["copper", "brass", "stone", "plaster", "oak", "iron", "flagstone", "glaze", "gold", "soot", "blade"]
COPPER, BRASS, STONE, PLASTER, OAK, IRON, FLAG, GLAZE, GOLD, SOOT, STEEL = range(11)

POT_A, POT_B, POT_H = 1.7, 1.95, 1.4      # the pots' half sizes (x, y) and height
SUPER = 4.5                                # the plan's superellipse exponent: a rounded square


def step_x(k):
    """Step k's x range."""
    x1 = WestX0 - k * PotStepD
    return x1 - PotStepD, x1


def step_top(k):
    return MantleY + (k + 1) * StepH


def sup(t, a, b, n=SUPER):
    c, s = math.cos(t), math.sin(t)
    return (a * math.copysign(abs(c) ** (2 / n), c), b * math.copysign(abs(s) ** (2 / n), s))


def pot(bm, centre, a, b, H, seg=56, handles=True, rnd=None):
    """An upturned pot: its flat bottom up at centre.z + H, a rounded shoulder, slightly flared walls, the rim's bead at
    the base; brass loop handles on the y sides."""
    cx, cy, cz = centre
    prof = [(0.0, H), (.88, H), (.94, H - .02), (.975, H - .07), (.995, H - .17), (1.02, H * .6), (1.035, H * .35),
            (1.04, .24), (1.07, .2), (1.09, .14), (1.09, .06), (1.07, 0.0), (1.0, 0.0), (1.0, .12)]
    rings = []
    for i in range(seg):
        t = 2 * math.pi * i / seg
        px, py = sup(t, a, b)
        rings.append([bm.verts.new((cx + px * s, cy + py * s, cz + z)) for s, z in prof])
    centre_v = bm.verts.new((cx, cy, cz + H))
    fs = []
    for i in range(seg):
        r0, r1 = rings[i], rings[(i + 1) % seg]
        fs.append(bm.faces.new((centre_v, r1[1], r0[1])))
        for j in range(1, len(prof) - 1):
            fs.append(bm.faces.new((r0[j], r1[j], r1[j + 1], r0[j + 1])))
    for f in fs:
        f.material_index = COPPER
        f.smooth = True
    bmesh.ops.recalc_face_normals(bm, faces=fs)
    for f in fs[0::len(prof) - 1]:
        f.smooth = False
    if handles:
        for sy in (-1, 1):
            y = cy + sy * (b * 1.05)
            hz = cz + .55
            for dx in (-.55, .55):
                block(bm, (cx + dx, y + sy * .04, hz), (.3, .1, .4), .03, 1, IRON)          # the iron plate riveted on
                k3.rivets(bm, [(cx + dx, y + sy * .1, hz + dz) for dz in (-.12, .12)], (0, sy, 0), .045, BRASS, 6)
                tube(bm, (cx + dx, y + sy * .08, hz), (cx + dx, y + sy * .36, hz - .12), .07, 8, BRASS)
            tube(bm, (cx - .55, y + sy * .36, hz - .12), (cx + .55, y + sy * .36, hz - .12), .075, 10, BRASS)


def pot_stair(col):
    """Eight upturned pots on the stone pier's steps (the pier: the builder's masses less the pots' height)."""
    bm = bmesh.new()
    rnd = random.Random(3)
    for k in range(PotSteps):
        x0, x1 = step_x(k)
        cx = x1 - POT_A                     # the pot's east edge on the step's east edge
        pot(bm, (cx, (MantleZ0 + MantleZ1) / 2, step_top(k) - POT_H), POT_A, POT_B, POT_H, rnd=rnd)
    ob = k3.obj("K3 pot stair pots", bm, col, SLOTS, smooth_angle=True)
    k3.uvs(ob, salt=21)

    # the pier: ashlar on its front (y 100) and its east end, the floor to the first pot; then a column per step
    bm = bmesh.new()
    base = step_top(0) - POT_H
    x_w, x_e = step_x(PotSteps - 1)[0], WestX0
    courses(bm, (x_w, MantleZ0, 0.0), (1, 0, 0), (0, -1, 0), x_e - x_w, base, [1.0, .8], unit=(1.3, 2.3),
            depth=MantleZ1 - MantleZ0, gap=.07, r=.1, seg=1, mat=STONE, seed=41, proud=.04)
    for k in range(1, PotSteps):
        x0, x1 = step_x(k)
        h = step_top(k) - POT_H - base
        courses(bm, (x0, MantleZ0, base), (1, 0, 0), (0, -1, 0), x1 - x0, h, [.55], unit=(1.25, 1.25),
                depth=MantleZ1 - MantleZ0, gap=.07, r=.08, seg=1, mat=STONE, seed=50 + k, proud=.03, backing=False)
    ob2 = k3.obj("K3 pot stair pier", bm, col, SLOTS)
    k3.uvs(ob2, salt=22)
    return [ob, ob2]


def serving_gallery(col):
    """The gallery's south and east faces as sheet A02's plaster cell: a base course of big puffed stones, quoin columns
    of long and short stones by turns (turning the south-east corner as true quoins), the cracked plaster panels set back
    between them, a ledge course with small corbels under the walk's lip; the flagstone top."""
    bm = bmesh.new()
    top = ServeY
    base_h, ledge_h = 2.4, 1.0
    q_long, q_short, q_proud, q_depth = 2.4, 1.65, .2, .8
    faces = [((ServeX0, ServeZ0), (1, 0, 0), (0, -1, 0), ServeX1 - ServeX0, (False, True)),     # south: corner at its end
             ((ServeX1, ServeZ0), (0, 1, 0), (1, 0, 0), MantleZ0 - ServeZ0, (True, False))]     # east: corner at its start
    zq0, zq1 = base_h, top - ledge_h
    nq = max(1, round((zq1 - zq0) / 1.9))
    qh = (zq1 - zq0) / nq
    for fi, ((ox, oy), u, n, width, corner) in enumerate(faces):
        u, n = Vector(u), Vector(n)
        o = Vector((ox, oy, 0))
        # the base course and the ledge course
        courses(bm, o, u, n, width, base_h, [base_h], unit=(2.6, 3.6), depth=.9, gap=.09, r=.22, seg=3, mat=STONE,
                seed=int(ox * 7 + oy) + 5, proud=.14)
        courses(bm, o + Vector((0, 0, top - ledge_h)), u, n, width, ledge_h, [ledge_h], unit=(1.4, 2.2), depth=.8,
                gap=.07, r=.12, seg=2, mat=STONE, seed=int(ox * 3 + oy), proud=.18)
        # quoin columns: the ends and between, panels about 8 m wide (A02: the panel twice a quoin's width and more)
        npan = max(1, round(width / 7.5))
        cols = [width * i / npan for i in range(npan + 1)]
        for ci, t in enumerate(cols):
            at_start, at_end = ci == 0, ci == len(cols) - 1
            for i in range(nq):
                longer = (i % 2 == 0) != (fi == 1 and at_start)      # the corner's courses alternate between its faces
                wq = q_long if longer else q_short
                if at_start:
                    a, b = t, t + wq
                elif at_end:
                    a, b = t - wq, t
                else:
                    a, b = t - wq / 2, t + wq / 2
                c = o + u * ((a + b) / 2) + Vector((0, 0, zq0 + (i + .5) * qh)) - n * (q_depth / 2 - q_proud)
                sx = (b - a - .07) if abs(u.x) > .5 else q_depth
                sy = q_depth if abs(u.x) > .5 else (b - a - .07)
                block(bm, c, (sx, sy, qh - .08), .22, 3, STONE)
        # the plaster, one plane over the whole face, set back behind the quoins' faces
        corners = [o + Vector((0, 0, zq0)), o + u * width + Vector((0, 0, zq0)), o + u * width + Vector((0, 0, zq1)),
                   o + Vector((0, 0, zq1))]
        vs = [bm.verts.new(c + n * .02) for c in corners]
        f = bm.faces.new(vs)
        if f.normal.dot(n) < 0:
            f.normal_flip()
        f.material_index = PLASTER
        # small corbels under the ledge every 2 m
        x = 1.0
        while x < width - .5:
            c = o + u * x + Vector((0, 0, top - ledge_h - .25)) - n * (-.12)
            block(bm, c, (.45 if abs(u.x) > .5 else .3, .3 if abs(u.x) > .5 else .45, .5), .06, 2, STONE)
            x += 2.0
    ob = k3.obj("K3 serving gallery faces", bm, col, SLOTS)
    k3.uvs(ob, salt=23)
    # the top: flagstones (the walk), a slab
    bm = bmesh.new()
    plate(bm, ServeX0, ServeX1, ServeZ0, RoomZ1, top - .25, top - .002, FLAG)
    ob2 = k3.obj("K3 serving gallery floor", bm, col, SLOTS)
    k3.uvs(ob2, salt=24)
    return [ob, ob2]


def rail_run(bm, a, b, rnd):
    """A front rail from a to b (Blender xy): a stone kerb (0.6 high, two courses), oak posts every ~2.4 m with iron
    bands and rivets, a top rail and a middle rail, short struts between, brass balls on the posts (A08 rail cell);
    1.2 m high in all, the builder's 0.3 m thickness (the kerb 0.34)."""
    a, b = Vector((a[0], a[1], 0)), Vector((b[0], b[1], 0))
    d = b - a
    L = d.length
    u = d.normalized()
    n = Vector((-u.y, u.x, 0))
    ang = math.atan2(u.y, u.x)
    z0 = ServeY
    for zc, hh, lo, hi in ((z0 + .16, .32, .9, 1.3), (z0 + .46, .28, .6, 1.0)):
        x = 0.0
        while x < L - 1e-6:
            w = min(rnd.uniform(lo, hi), L - x)
            if L - x - w < .4:
                w = L - x
            block(bm, a + u * (x + w / 2) + Vector((0, 0, zc)), (w - .04, .36, hh - .03), .06, 2, STONE, rot=ang)
            x += w
    zk = z0 + .6
    npost = max(1, round(L / 2.4))
    for i in range(npost + 1):
        p = a + u * (L * i / npost)
        block(bm, p + Vector((0, 0, zk + .3)), (.3, .3, .6), .03, 2, OAK, rot=ang)
        for zz in (zk + .06, zk + .54):
            block(bm, p + Vector((0, 0, zz)), (.33, .33, .1), .01, 1, IRON, rot=ang)
            k3.rivets(bm, [p + n * s * .17 + Vector((0, 0, zz)) for s in (-1, 1)], n, .035, IRON, 6)
        tube(bm, p + Vector((0, 0, zk + .6)), p + Vector((0, 0, zk + .66)), .08, 10, BRASS)
        ball(bm, p + Vector((0, 0, zk + .8)), .16, 14, 8, BRASS)
    block(bm, (a + b) / 2 + Vector((0, 0, zk + .5)), (L, .2, .16), .03, 2, OAK, rot=ang)
    block(bm, (a + b) / 2 + Vector((0, 0, zk + .2)), (L, .16, .12), .03, 2, OAK, rot=ang)
    for i in range(npost):
        for f in (1 / 3, 2 / 3):
            p = a + u * (L * (i + f) / npost)
            block(bm, p + Vector((0, 0, zk + .3)), (.16, .14, .5), .02, 1, OAK, rot=ang)
            k3.rivets(bm, [p + n * .075 + Vector((0, 0, zk + zz)) for zz in (.2, .5)], n, .03, IRON, 6)


def rails(col):
    bm = bmesh.new()
    rnd = random.Random(7)
    rail_run(bm, (ServeX0 + .15, ServeZ0 + .15), (ServeX1 - .15, ServeZ0 + .15), rnd)            # south
    rail_run(bm, (ServeX1 - .15, ServeZ0 + .15), (ServeX1 - .15, MantleZ0), rnd)                  # east, south part
    rail_run(bm, (ServeX1 - .15, MantleZ1), (ServeX1 - .15, RoomZ1 - .1), rnd)                    # east, north part
    ob = k3.obj("K3 serving rails", bm, col, SLOTS, smooth_angle=True)
    k3.uvs(ob, salt=25)
    return ob


def lift(col, centre=(-35.5, 109.0)):
    """The serving lift (A08): stone footings under four oak corner posts and a flagstone floor between them, riveted iron
    angle plates at the posts' feet, iron caps on the top frame's corners, a plank roof, a planked back (against the north
    wall) and open sides, an iron axle on two side beams with two double brass pulleys, chains to a slatted oak cage with
    iron corner plates, a spoked iron crank wheel with a brass handle on the front east post; 5 x 6 m, 7.2 m over the
    gallery, its back to the north wall and its west side to the west wall."""
    bm = bmesh.new()
    cx, cy = centre
    z0 = ServeY
    W, D, H = 4.8, 5.6, 7.2
    P = .66                                   # the posts' section
    x0, x1, y0, y1 = cx - W / 2, cx + W / 2, cy - D / 2, cy + D / 2
    pxs, pys = (x0 + P / 2, x1 - P / 2), (y0 + P / 2, y1 - P / 2)
    zb, zt = z0 + .6, z0 + H                  # the posts' feet (on the footings), the top frame's middle

    def plate_on(c, n, w, h, rv=2, rh=2, t=.06):
        """An iron plate on a face (centre c on the face, outward n along x or y), w across, h up, with rivets."""
        n = Vector(n)
        size = (t, w, h) if abs(n.x) > .5 else (w, t, h)
        block(bm, Vector(c) + n * (t / 2), size, .015, 1, IRON)
        side = Vector((0, 1, 0)) if abs(n.x) > .5 else Vector((1, 0, 0))
        pts = []
        for i in range(rh):
            for j in range(rv):
                a = (i - (rh - 1) / 2) * (w - .2) / max(1, rh - 1) if rh > 1 else 0.0
                b = (j - (rv - 1) / 2) * (h - .2) / max(1, rv - 1) if rv > 1 else 0.0
                pts.append(Vector(c) + n * (t + .005) + side * a + Vector((0, 0, b)))
        k3.rivets(bm, pts, n, .055, IRON, 6)

    # the base: four rounded footings, a flagstone floor between them, kerb stones on the open sides
    for px in pxs:
        for py in pys:
            block(bm, (px, py, z0 + .3), (1.2, 1.2, .6), .16, 3, STONE)
    plate(bm, x0 + .3, x1 - .3, y0 + .3, y1 - .3, z0, z0 + .14, FLAG)
    for (a, b), y in (((x0 + 1.25, x1 - 1.25), y0 + .3),):
        n = 2
        for i in range(n):
            u0, u1 = a + (b - a) * i / n, a + (b - a) * (i + 1) / n
            block(bm, ((u0 + u1) / 2, y, z0 + .17), (u1 - u0 - .05, .55, .34), .1, 2, STONE)
    for x in (x0 + .3, x1 - .3):
        n = 3
        a, b = y0 + 1.25, y1 - 1.25
        for i in range(n):
            u0, u1 = a + (b - a) * i / n, a + (b - a) * (i + 1) / n
            block(bm, (x, (u0 + u1) / 2, z0 + .17), (.55, u1 - u0 - .05, .34), .1, 2, STONE)
    # posts, their feet's angle plates (on the two outward faces)
    for px in pxs:
        for py in pys:
            block(bm, (px, py, (zb + zt) / 2), (P, P, zt - zb), .06, 2, OAK)
            sx, sy = (1 if px > cx else -1), (1 if py > cy else -1)
            plate_on((px + sx * P / 2, py, zb + .45), (sx, 0, 0), P + .1, .8)
            plate_on((px, py + sy * P / 2, zb + .45), (0, sy, 0), P + .1, .8)
    # top frame: beams round the top, a plank roof, iron caps on the corners
    bh = .72
    for py in pys:
        block(bm, (cx, py, zt), (W, P - .04, bh), .05, 2, OAK)
    for px in pxs:
        block(bm, (px, cy, zt), (P - .04, D, bh), .05, 2, OAK)
    npl = 6
    for i in range(npl):
        xa = x0 + .1 + (W - .2) * i / npl
        xb = x0 + .1 + (W - .2) * (i + 1) / npl
        block(bm, ((xa + xb) / 2, cy, zt + bh / 2 + .08), (xb - xa - .05, D - .2, .16), .03, 1, OAK)
    for px in pxs:
        for py in pys:
            sx, sy = (1 if px > cx else -1), (1 if py > cy else -1)
            block(bm, (px + sx * .03, py + sy * .03, zt + bh / 2 + .12), (P + .12, P + .12, .5), .03, 1, IRON)
            k3.rivets(bm, [Vector((px + sx * (P / 2 + .095), py + d, zt + e)) for d in (-.2, .2) for e in (.48,)],
                      (sx, 0, 0), .055, IRON, 6)
            k3.rivets(bm, [Vector((px + d, py + sy * (P / 2 + .095), zt + e)) for d in (-.2, .2) for e in (.48,)],
                      (0, sy, 0), .055, IRON, 6)
            # the bracket under the beam on the front and the back
            plate_on((px, py + sy * P / 2, zt - bh / 2 - .45), (0, sy, 0), P - .06, .75, 2, 1)
    # the back: vertical planks between the back posts (gaps between them), two battens behind
    nb = 7
    for i in range(nb):
        xa = x0 + P + (W - 2 * P) * i / nb
        xb = x0 + P + (W - 2 * P) * (i + 1) / nb
        block(bm, ((xa + xb) / 2, y1 - .3, (zb + zt - bh / 2) / 2), (xb - xa - .06, .14, zt - bh / 2 - zb), .03, 1, OAK)
    for z in (zb + .9, zt - 1.3):
        block(bm, (cx, y1 - .17, z), (W - 2 * P + .1, .12, .4), .02, 1, OAK)
    # the axle on two side beams, two double pulleys
    za = zt - 1.25
    for px in pxs:
        block(bm, (px, cy, za), (P * .8, D - P, .5), .04, 2, OAK)
    tube(bm, (x0 + .15, cy, za), (x1 - .15, cy, za), .1, 12, IRON)
    for px in pxs:
        plate_on((px + (1 if px > cx else -1) * P * .4, cy, za), ((1 if px > cx else -1), 0, 0), .8, .7, 2, 2)
    pr = .82
    for x in (cx - .95, cx + .95):
        k3.lathe_into(bm, [(.1, -.3), (.22, -.3), (.22, .3), (.1, .3)], (x, cy, za), 16, BRASS, True, True, axis="x")
        for o in (-.15, .15):
            k3.lathe_into(bm, [(.2, -.06), (pr - .05, -.06), (pr, -.03), (pr, .03), (pr - .05, .06), (.2, .06)],
                          (x + o, cy, za), 32, BRASS, True, True, axis="x")
    # the cage: frame, plank floor, two rails a side, middle uprights, iron corner plates
    zc = z0 + 2.1
    cw, cd, ch = 2.9, 3.3, 1.9
    hx_, hy_ = cw / 2, cd / 2
    for i in range(5):
        ya = cy - hy_ + cd * i / 5
        block(bm, (cx, ya + cd / 10, zc + .07), (cw - .1, cd / 5 - .04, .14), .02, 1, OAK)
    for sx in (-1, 1):
        for sy in (-1, 1):
            block(bm, (cx + sx * (hx_ - .1), cy + sy * (hy_ - .1), zc + ch / 2), (.22, .22, ch), .03, 1, OAK)
    for zz in (zc + .2, zc + ch * .55, zc + ch - .08):
        for sy in (-1, 1):
            block(bm, (cx, cy + sy * (hy_ - .1), zz), (cw, .16, .17), .025, 1, OAK)
        for sx in (-1, 1):
            block(bm, (cx + sx * (hx_ - .1), cy, zz), (.16, cd, .17), .025, 1, OAK)
    for sy in (-1, 1):
        block(bm, (cx, cy + sy * (hy_ - .1), zc + ch / 2), (.16, .14, ch), .02, 1, OAK)
    for sx in (-1, 1):
        block(bm, (cx + sx * (hx_ - .1), cy, zc + ch / 2), (.14, .16, ch), .02, 1, OAK)
    for sx in (-1, 1):
        for sy in (-1, 1):
            for zz in (zc + .2, zc + ch - .1):
                plate_on((cx + sx * (hx_ - .1), cy + sy * hy_ - sy * .02, zz), (0, sy, 0), .5, .36, 1, 2, .04)
                plate_on((cx + sx * hx_ - sx * .02, cy + sy * (hy_ - .1), zz), (sx, 0, 0), .5, .36, 1, 2, .04)
    # chains: from each pulley's front and back down to the cage's top rails
    for x in (cx - .95, cx + .95):
        for sy in (-1, 1):
            p0 = Vector((x, cy + sy * pr * .92, za))
            p1 = Vector((x + (x - cx) * .25, cy + sy * (hy_ - .1), zc + ch))
            Ln = (p1 - p0).length
            nl = int(Ln / .3)
            for i in range(nl):
                p = p0 + (p1 - p0) * ((i + .5) / nl)
                part = k3.k.lathe([(.07, -.04), (.12, 0), (.07, .04), (.035, 0)], 8, mat=IRON)
                part.transform(Matrix.Diagonal((1.0, 1.7, 1, 1)))
                m = Matrix.Translation(p) @ Matrix.Rotation(math.pi / 2 * (i % 2), 4, "Z") @ Matrix.Rotation(math.pi / 2, 4, "X")
                k3.merge(bm, part, m)
    # the crank wheel on the front east post: a riveted bearing plate, a stub axle, the wheel, a brass handle
    wy, wz = pys[0] + .75, z0 + 3.5
    wx = x1 + .5
    plate_on((x1, wy, wz), (1, 0, 0), .9, 1.5, 2, 2, .08)
    tube(bm, (x1, wy, wz), (wx + .25, wy, wz), .1, 10, IRON)
    Rw = 1.15
    k3.lathe_into(bm, [(Rw - .2, -.09), (Rw, -.09), (Rw + .03, 0), (Rw, .09), (Rw - .2, .09)], (wx, wy, wz), 40, IRON,
                  False, False, axis="x")
    for i in range(6):
        a = math.pi * i / 3 + .3
        tube(bm, (wx, wy, wz), (wx, wy + math.cos(a) * (Rw - .15), wz + math.sin(a) * (Rw - .15)), .065, 6, IRON)
    k3.lathe_into(bm, [(0, -.22), (.26, -.22), (.3, 0), (.26, .22), (0, .22)], (wx, wy, wz), 16, IRON, True, True, axis="x")
    k3.lathe_into(bm, [(0, .2), (.12, .2), (.1, .3), (0, .32)], (wx, wy, wz), 12, BRASS, False, False, axis="x")
    ha = .3 + math.pi / 3 * 5
    hp = Vector((wx, wy + math.cos(ha) * (Rw - .05), wz + math.sin(ha) * (Rw - .05)))
    tube(bm, hp, hp + Vector((.5, 0, 0)), .07, 8, IRON)
    k3.lathe_into(bm, [(0, 0), (.14, .05), (.19, .25), (.14, .45), (0, .5)], tuple(hp + Vector((.45, 0, 0))), 14, BRASS,
                  False, False, axis="x")
    ob = k3.obj("K3 serving lift", bm, col, SLOTS, smooth_angle=True)
    k3.uvs(ob, salt=26)
    return ob


def cloche(bm, c, r, plate_r=None):
    """A brass cloche on a gold-rimmed white platter (A08's last cell)."""
    pr = plate_r or r * 1.32
    x, y, z = c
    k3.lathe_into(bm, [(0, 0), (pr * .7, 0), (pr * .97, .05), (pr, .09), (pr * .9, .09), (pr * .68, .035), (0, .035)],
                  (x, y, z), 40, GLAZE, False, False)
    k3.lathe_into(bm, [(pr * .9, .085), (pr * 1.0, .09), (pr * 1.005, .11), (pr * .9, .1)], (x, y, z), 40, GOLD, False,
                  False)
    k3.lathe_into(bm, [(r * 1.02, .04), (r * 1.05, .08), (r, .12), (r * .97, r * .35), (r * .85, r * .65), (r * .6, r * .88),
                       (r * .3, r * .98), (0, r)], (x, y, z), 40, BRASS, False, False)
    k3.lathe_into(bm, [(.0, r * .98), (r * .1, r * .98), (r * .07, r * 1.08), (r * .16, r * 1.18), (r * .12, r * 1.3),
                       (0, r * 1.33)], (x, y, z), 20, BRASS, False, False)


def counter(col, x0=-37.9, y0=97.4, length=7.0):
    """A serving counter against the west wall (A08): a stone base, oak panels in iron straps, a brass-edged top with
    cloches and empty platters."""
    bm = bmesh.new()
    z0 = ServeY
    dx, H = 1.8, 2.3
    x1 = x0 + dx
    y1 = y0 + length
    # stone base courses on the east face (the face seen)
    courses(bm, (x1, y1, z0), (0, -1, 0), (1, 0, 0), length, .7, [.7], unit=(.9, 1.4), depth=dx, gap=.05, r=.07, seg=2,
            mat=STONE, seed=61, proud=.02)
    for yy in (y0, y1):
        pass
    # oak panels and iron straps
    plate(bm, x0, x1 - .08, y0 + .08, y1 - .08, z0 + .7, z0 + H - .15, OAK)
    n = 4
    for i in range(n + 1):
        y = y0 + .1 + (length - .2) * i / n
        block(bm, (x1 - .04, y, z0 + .7 + (H - .85) / 2), (.08, .2, H - .85), .02, 1, IRON)
        k3.rivets(bm, [(x1 + .01, y, z0 + .85 + (H - 1.1) * t) for t in (0, .5, 1)], (1, 0, 0), .05, BRASS, 6)
    for i in range(n):
        y = y0 + .1 + (length - .2) * (i + .5) / n
        for dy in (-.4, 0, .4):
            block(bm, (x1 - .05, y + dy, z0 + .7 + (H - .85) / 2), (.04, .36, H - .95), .01, 1, OAK)
    # the top: a dark slab with a brass edge
    for yy in (y0 + .55, y1 - .55):            # stone end piers (two blocks a course)
        for j, zz in enumerate((.7, 1.25, 1.75)):
            block(bm, (x0 + dx / 2, yy, z0 + zz + .25), (dx - .02, 1.08, .5), .08, 2, STONE)
    block(bm, ((x0 + x1) / 2 + .05, (y0 + y1) / 2, z0 + H - .07), (dx + .14, length + .14, .14), .02, 1, STEEL)
    block(bm, ((x0 + x1) / 2 + .05, (y0 + y1) / 2, z0 + H - .12), (dx + .26, length + .26, .2), .02, 1, BRASS)
    k3.rivets(bm, [(x1 + .19, y0 + .3 + (length - .6) * i / 14, z0 + H - .12) for i in range(15)], (1, 0, 0), .045,
              BRASS, 6)
    zt = z0 + H
    cloche(bm, (x0 + dx / 2 + .05, y0 + 1.2, zt), .62)
    cloche(bm, (x0 + dx / 2 + .05, y0 + 5.8, zt), .55)
    for y in (y0 + 2.8, y0 + 4.15):          # empty platters, gold rims
        k3.lathe_into(bm, [(0, 0), (.48, 0), (.66, .06), (.7, .1), (.6, .1), (.44, .04), (0, .04)],
                      (x0 + dx / 2 + .05, y, zt), 36, GLAZE, False, False)
        k3.lathe_into(bm, [(.6, .095), (.7, .1), (.71, .12), (.6, .11)], (x0 + dx / 2 + .05, y, zt), 36, GOLD, False,
                      False)
    ob = k3.obj("K3 serving counter", bm, col, SLOTS, smooth_angle=True)
    k3.uvs(ob, salt=27)
    return ob


EXIT_SPRING_H, EXIT_RZ, EXIT_IN, EXIT_OUT = 2.4, 3.9, .5, .85   # springing over the floor, rise, the two rings


def exit_arch(col):
    """The exit (A01 cell 4): a semi-elliptic arch of two rings - an inner band of small voussoirs through the wall's
    depth, an outer ring of big puffed voussoirs standing proud with a taller keystone - on quoined jambs (big and small
    stones by turns, a plinth stone at the foot), a threshold; two planked oak leaves, their tops cut to the arch, a
    frame of stiles and a bottom rail, long strap hinges with spear ends and rivets, open outward (north) as the sheet
    shows them. The builder's opening is 12 x 5 m (16.2 .. 21.2): the arch over 21.2 is picture only, out of reach;
    the outer ring's crown stays under the wall top (24)."""
    import rk_k3_hearth as hearth
    bm = bmesh.new()
    xa, xb = ExitX - ExitHalf, ExitX + ExitHalf
    z0 = ServeY
    yf, yb = RoomZ1, RoomZ1 + Wall
    spring, rx, rz = z0 + EXIT_SPRING_H, ExitHalf, EXIT_RZ
    ring = EXIT_IN + EXIT_OUT
    # jambs: big and small quoins by turns, as wide as the two rings at the springing, a plinth stone at the foot
    for x, s in ((xa, -1), (xb, 1)):
        block(bm, (x + s * (ring + .1) / 2, (yf - .42 + yb + .1) / 2, z0 + .3), (ring + .2, yb - yf + .52, .6), .12, 3,
              STONE)
        z, i = z0 + .6, 0
        while z < spring - .01:
            h = min(.62, spring - z)
            w = ring if i % 2 == 0 else ring * .68
            block(bm, (x + s * w / 2, (yf - .36 + yb + .1) / 2, z + h / 2), (w - .05, yb - yf + .46, h - .05), .13, 3,
                  STONE)
            z += h
            i += 1
    # the inner band (through the wall) and the outer ring (proud), then the keystone over the crown
    hearth.arch_ring(bm, ExitX, spring, rx, rz, EXIT_IN, yb - yf + .3, yf - .1, 23, STONE, gap=.05, r=.07, seg=2)
    hearth.arch_ring(bm, ExitX, spring, rx + EXIT_IN, rz + EXIT_IN, EXIT_OUT, .75, yf - .38, 13, STONE, gap=.06, r=.13,
                     seg=3)
    ztop = spring + rz + ring
    block(bm, (ExitX, yf - .1, ztop - EXIT_OUT / 2 + .08), (1.25, .9, EXIT_OUT + .3), .16, 3, STONE)
    block(bm, (ExitX, (yf + yb) / 2, z0 + .05), (xb - xa, yb - yf + .3, .1), .03, 1, STONE)
    ob = k3.obj("K3 exit arch", bm, col, SLOTS)
    k3.uvs(ob, salt=28)

    bm = bmesh.new()
    swap = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))   # (x, up, depth) -> (x, depth, up)

    def slab(part, outline, d0, d1, mat):
        """A board from an outline in (x, up), d0 .. d1 thick (local y)."""
        tmp = bmesh.new()
        k.prism(outline, d0, d1, mat, tmp)
        bmesh.ops.reverse_faces(tmp, faces=tmp.faces)
        k3.merge(part, tmp, swap)

    def leaf(hinge_x, s):
        part = bmesh.new()
        w = ExitHalf - .1

        def top(xl):          # the leaf's top at local x (0 at the hinge), under the arch's intrados
            xw = hinge_x + s * xl
            dx = min(1.0, abs(xw - ExitX) / rx)
            return EXIT_SPRING_H + rz * math.sqrt(max(0.0, 1 - dx * dx)) - .1
        n = 5
        for i in range(n):
            a, b = i * w / n + .025, (i + 1) * w / n - .025
            xs = [a + (b - a) * j / 4 for j in range(5)]
            outline = [(s * a, .06), (s * b, .06)] + [(s * x, top(x)) for x in reversed(xs)]
            slab(part, outline, -.12, .1, OAK)                 # the plank (a groove each side)
            slab(part, [(s * (a - .03), .06), (s * (b + .03), .06)] + [(s * x, top(x) - .02) for x in reversed(xs)],
                 .1, .2, OAK)                                  # the backing behind the grooves
        # the frame: hinge and meeting stiles, a bottom rail (proud on the outside, -y)
        for a, b in ((0.0, .38), (w - .38, w)):
            xs = [a + (b - a) * j / 2 for j in range(3)]
            slab(part, [(s * a, .06), (s * b, .06)] + [(s * x, top(x) - .03) for x in reversed(xs)], -.15, -.08, OAK)
        slab(part, [(0.0, .06), (s * w, .06), (s * w, .5), (0.0, .5)], -.15, -.08, OAK)
        # strap hinges (outside): a long strap, a spear end, a round boss at the hinge, rivets
        for zz in (.75, 1.75):
            Ls = min(w * .62, 3.6)
            block(part, (s * Ls / 2, -.18, zz), (Ls, .06, .26), .012, 1, IRON)
            tip = [(s * Ls, zz - .26), (s * (Ls + .42), zz), (s * Ls, zz + .26)]
            slab(part, tip, -.21, -.15, IRON)
            for xx, hh in ((Ls - .55, .5),):
                block(part, (s * xx, -.18, zz), (.14, .06, hh), .01, 1, IRON)
            k3.lathe_into(part, [(0, -.17), (.13, -.17), (.13, .17), (0, .17)], (0.0, -.16, zz), 12, IRON, True, True)
            k3.rivets(part, [(s * x, -.215, zz) for x in (.35, .9, 1.45, 2.0, 2.55, 3.1) if x < Ls - .1],
                      (0, -1, 0), .06, IRON, 6)
        # the battens inside, a ring pull outside on the meeting stile
        for zz in (.9, 1.9):
            block(part, (s * w / 2, .25, zz), (w - .6, .1, .3), .02, 1, OAK)
        k3.lathe_into(part, [(.2, -.03), (.25, 0), (.2, .03), (.16, 0)], (s * (w - .7), -.2, 1.5), 16, IRON, False,
                      False, axis="y")
        ang = s * math.radians(100)
        m = Matrix.Translation((hinge_x, yb + .14, z0)) @ Matrix.Rotation(ang, 4, "Z")
        k3.merge(bm, part, m)
    leaf(xa, 1)
    leaf(xb, -1)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob2 = k3.obj("K3 exit doors", bm, col, SLOTS)
    k3.uvs(ob2, salt=29)
    return [ob, ob2]


def build():
    col = k3.collection("K3 serving")
    pot_stair(col)
    serving_gallery(col)
    rails(col)
    lift(col)
    counter(col)
    exit_arch(col)
    return col


def stills():
    import rk_walls as w   # compare2: the render cut to its object, as the sheet cells are
    S, R, cmp = k3.STILLS, k3.REF, w.compare2
    col = bpy.data.collections["K3 serving"]
    allobs = list(col.all_objects)
    only = lambda *names: [o for o in allobs if o.name not in names]
    k3.render(os.path.join(S, "pot_stair.png"), (-17, 102, 13.5), 38, 16, 30, 40, 1100, 900,
              hide=only("K3 pot stair pots", "K3 pot stair pier"))
    cmp(os.path.join(R, "pot_stair.png"), os.path.join(S, "pot_stair.png"), os.path.join(S, "pot_stair_compare.png"))
    k3.render(os.path.join(S, "serving_lift.png"), (-35.5, 108.5, 20.4), 32, 8, 14, 45, 900, 1100,
              hide=only("K3 serving lift"))
    cmp(os.path.join(R, "serving_lift.png"), os.path.join(S, "serving_lift.png"), os.path.join(S, "serving_lift_compare.png"))
    k3.render(os.path.join(S, "serving_counter.png"), (-37, 101, 17.6), 62, 18, 13, 45, 1100, 800,
              hide=only("K3 serving counter"))
    cmp(os.path.join(R, "serving_counter.png"), os.path.join(S, "serving_counter.png"),
        os.path.join(S, "serving_counter_compare.png"))
    k3.render(os.path.join(S, "serving_rail.png"), (-29, 96.2, 16.8), -25, 12, 9, 45, 1100, 800,
              hide=only("K3 serving rails", "K3 serving gallery faces", "K3 serving gallery floor"))
    cmp(os.path.join(R, "serving_rail.png"), os.path.join(S, "serving_rail.png"), os.path.join(S, "serving_rail_compare.png"))
    k3.render(os.path.join(S, "serving_gallery.png"), (-30.5, 96, 8.4), -18, 4, 30, 40, 1000, 1100)
    cmp(os.path.join(R, "plaster_wall.png"), os.path.join(S, "serving_gallery.png"),
        os.path.join(S, "serving_gallery_compare.png"))
    import rk_k3_walls   # the exit's wall behind the arch (its joints show the wall, not the sky)
    wall = rk_k3_walls.north_wall_west(col)
    allobs = list(col.all_objects)
    only = lambda *names: [o for o in allobs if o.name not in names]
    k3.render(os.path.join(S, "exit_arch.png"), (-30, 111.5, 19.8), -14, 5, 22, 40, 1100, 900,
              hide=only("K3 exit arch", "K3 exit doors", "K3 north wall W"))
    cmp(os.path.join(R, "exit_arch.png"), os.path.join(S, "exit_arch.png"), os.path.join(S, "exit_arch_compare.png"))


if __name__ == "__main__":
    k3.fresh()
    col = build()
    for o in sorted(col.all_objects, key=lambda o: o.name):
        print("[k3 serving]", o.name, k3.k.tris([o]))
    print("[k3 serving] total", k3.tris_of(col))
    k3.save("rk_k3_serving")
    if "stills" in sys.argv:
        stills()
