"""Royal kitchen K2 (rk-mid, R1097, 2026-12-13): ③ the long worktable - the counter modules with their cupboard door
fronts, the stone top, the line of chopping boards, the spice shelf and its jars, the leek bowls and leeks, the rails at
its east end, and the choppers' cleavers (A05).

    blender -b --factory-startup --python rk_k2_worktable.py -- [stills]

Target pictures (stills/k2/ref): A05_counter_module, A05_spice_shelf, A05_chopping_board, A05_leek_bowl, A05_cleaver,
A06_iron_rail; concept C's C_worktable.

The grey box (RoyalKitchenBuilder.Worktable / Choppers):
  - the table x -34 .. 28, z 61 .. 69 (Unity), top 4.4; its front is not held (cupboard doors, nothing to grab);
  - the board lane x -34 .. 19, z 61.8 .. 64.4: the boards are 0.1 m proud of the table (the walking face stays 4.4 -
    the stone under the lane is 0.15 m lower so a board reads 0.25 m thick, A05's chunky block); README: A05's board is
    one block - here they are laid end to end along the lane;
  - the spice shelf x -27 .. 20, z 61 .. 61.8, 3 m high (not held: a closed oak rack, jars on its top);
  - the leek bowls' rims x -34 .. 19, z 64.4 .. 69, 1.5 m: nine bowls at the sliced leeks' x (-31 + 6 i), the gaps
    between them filled with whole leeks (the rims' collider is one block);
  - the rails x 20 .. 28 (south) and 19 .. 28 (north), 1.2 m: A06's iron rail;
  - the cleavers: the pivot (ChopX0, 4.4, LaneZ), blade 0.12 x 1.2 x 2.4 (z), its edge at the pivot, handle north.
Model frame: the kitchen's (Blender x, y, z = Unity x, z, y). The cleavers are their own objects, pivot at the mover's.
"""
import math, os, random, sys
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_k2_common as K   # noqa: E402

OUT_BLEND = os.path.join(HERE, "rk_k2_worktable.blend")
COL = "RK K2 worktable"

X0, X1, Y0, Y1, TOP = K.TableX0, K.TableX1, K.TableZ0, K.TableZ1, K.TableY
SLAB = .85
ZS = TOP - SLAB              # the slab's underside, 3.55
INS = .25                    # the body under the slab's overhang
LANE_DROP = .15              # the stone under the board lane
BOARD_TOP = TOP + .1         # the boards' top (0.1 m proud of the walking face)
NMOD = 8


# ------------------------------------------------------------------ the stone top

def slab(m, x0, x1, rnd, lane=True):
    rows = [(Y0, K.ShelfZ1), (K.ShelfZ1, K.BowlZ0), (K.BowlZ0, (K.BowlZ0 + Y1) * .5), ((K.BowlZ0 + Y1) * .5, Y1)]
    for ri, (ya, yb) in enumerate(rows):
        x = x0
        while x < x1 - .05:
            w = rnd.uniform(1.25, 1.9)
            if x1 - (x + w) < .9:
                w = x1 - x
            xb = x + w
            top = TOP
            if lane and ri == 1 and x < K.BowlX1:
                # the lane: the stone 0.15 m lower under the boards (split where the boards end)
                if xb > K.BowlX1 + .3:
                    xb = K.BowlX1
                top = TOP - LANE_DROP
            if ri == 0 and x0 < x < x1:
                pass
            h = top - ZS + rnd.uniform(-.015, .015)
            m.block((xb - x - .04, yb - ya - .04, h), ((x + xb) * .5, (ya + yb) * .5, ZS + h * .5), "stone",
                    "RK_Stone", bevel=.16, segs=2, rnd=rnd)
            x = xb


# ------------------------------------------------------------------ the oak body and its doors

def door(m, xa, xb, z0, z1, yf, s, hinge_left, rnd):
    """A plank door between xa .. xb on the face y = yf (s = -1: the south face, out towards -y)."""
    w, h = xb - xa, z1 - z0
    out = Vector((0, s, 0))
    st = .17
    # the frame: two stiles, top and bottom rails, proud of the infill
    for (cx, cz, sx, sz) in ((xa + st * .5, (z0 + z1) * .5, st, h), (xb - st * .5, (z0 + z1) * .5, st, h),
                             ((xa + xb) * .5, z1 - st * .5, w - 2 * st, st), ((xa + xb) * .5, z0 + st * .5, w - 2 * st, st)):
        m.box((sx - .01, .11, sz - .01), (cx, yf + s * .055, cz), "oak", bevel=.025, segs=1)
    # the infill: vertical planks, a little back
    n = 3
    pw = (w - 2 * st) / n
    for i in range(n):
        cx = xa + st + pw * (i + .5)
        m.box((pw - .03, .08, h - 2 * st + .02), (cx, yf + s * .03, (z0 + z1) * .5), "oak", bevel=.02, segs=1)
    # strap hinges from the hinge edge, a knuckle at the edge
    he = xa if hinge_left else xb
    dirx = 1 if hinge_left else -1
    for zz in (z1 - h * .2, z0 + h * .2):
        L = w * .7
        cx = he + dirx * L * .5
        m.box((L, .04, .22), (cx, yf + s * .125, zz), "iron", bevel=.015, segs=1)
        # the strap's spear end (a square turned 45 degrees)
        m.box((.24, .04, .24), (he + dirx * L, yf + s * .125, zz), "iron", bevel=.015, segs=1,
              rot=(0, math.radians(45), 0))
        m.cyl(.08, .42, (he, yf + s * .1, zz), "iron", segs=6)
        for t in (.3, .62, .97):
            m.rivet((he + dirx * L * t, yf + s * .147, zz), out, r=.045, segs=5)
    # the ring pull near the meeting edge
    pe = xb - .32 if hinge_left else xa + .32
    zr = z0 + h * .52
    pe = xb - .4 if hinge_left else xa + .4
    m.cyl(.12, .04, (pe, yf + s * .125, zr + .2), "iron", axis="y", segs=10)
    m.rivet((pe, yf + s * .145, zr + .2), out, r=.045, segs=5)
    m.ring((pe, yf + s * .19, zr - .1), (0, 1, 0), .28, .045, "iron", segs=12, rsegs=4)


def face_doors(m, ya, s, rnd, xs):
    """The doors, posts and rails of one long face: ya the face plane, s its outward sign."""
    xb0, xb1 = X0 + INS, X1 - INS
    mw = (xb1 - xb0) / NMOD
    zt0, zt1 = .4, ZS - .4
    for i in range(NMOD):
        xa = xb0 + i * mw
        xb = xa + mw
        a, b = xa + .25, xb - .25
        mid = (a + b) * .5
        halves = ((a, mid - .15), (mid + .15, b))
        for hi, (p, q) in enumerate(halves):
            c = (p + q) * .5
            door(m, p + .02, c - .03, zt0, zt1, ya, s, True, rnd)
            door(m, c + .03, q - .02, zt0, zt1, ya, s, False, rnd)
        # the middle post
        m.box((.3, .16, ZS - .02), (mid, ya + s * .06, ZS * .5), "oak", bevel=.03, segs=1)
    # posts at the modules' ends (pilasters), iron plates top and bottom
    for i in range(NMOD + 1):
        x = xb0 + i * mw
        cx = x + .25 if i == 0 else (x - .25 if i == NMOD else x)
        m.box((.5, .3, ZS), (cx, ya + s * .1, ZS * .5), "oak", bevel=.05, segs=2)
        for zz in (.62, ZS - .62):
            m.rivet((cx, ya + s * .25, zz), (0, s, 0), r=.09, segs=8)
    # the top rail and the plinth
    m.box((xb1 - xb0 - .02, .14, .38), ((xb0 + xb1) * .5, ya + s * .04, ZS - .19), "oak", bevel=.03, segs=1)
    m.box((xb1 - xb0 - .02, .2, .4), ((xb0 + xb1) * .5, ya + s * .07, .2), "oak", bevel=.04, segs=1)


def end_panel(m, x, s, rnd):
    """A short end: corner posts, planks between, rails (s: the outward sign along x)."""
    ya, yb = Y0 + INS + .5, Y1 - INS - .5
    m.planks((x + s * .02, ya, .4), (0, 1, 0), (0, 0, 1), yb - ya, ZS - .8, .1, width=.55, rnd=rnd,
             out=(s, 0, 0))
    for zz, hh in ((ZS - .19, .38), (.2, .4)):
        m.box((.16, yb - ya, hh), (x + s * .08, (ya + yb) * .5, zz), "oak", bevel=.03, segs=1)
    # the frame's middle rail and stiles (A05's end: a framed plank panel)
    m.box((.16, yb - ya, .3), (x + s * .1, (ya + yb) * .5, ZS * .5), "oak", bevel=.03, segs=1)
    for yy in (ya + .15, yb - .15, (ya + yb) * .5):
        m.box((.16, .3, ZS - .8), (x + s * .1, yy, ZS * .5), "oak", bevel=.03, segs=1)


def body(m, rnd):
    xb0, xb1 = X0 + INS, X1 - INS
    yb0, yb1 = Y0 + INS, Y1 - INS
    # the dark core behind the doors
    m.box((xb1 - xb0 - .4, yb1 - yb0 - .4, ZS - .2), ((xb0 + xb1) * .5, (yb0 + yb1) * .5, ZS * .5), "oak", bevel=0)
    face_doors(m, yb0 + .12, -1, rnd, None)
    face_doors(m, yb1 - .12, 1, rnd, None)
    end_panel(m, xb0, -1, rnd)
    end_panel(m, xb1, 1, rnd)
    # corner posts (square), iron L plates
    for x, sx in ((xb0, 1), (xb1, -1)):
        for y, sy in ((yb0, 1), (yb1, -1)):
            m.box((.55, .55, ZS), (x + sx * .27, y + sy * .27, ZS * .5), "oak", bevel=.05, segs=2)
            for zz in (.62, ZS - .62):
                m.rivet((x - sx * .01, y + sy * .27, zz), (-sx, 0, 0), r=.09, segs=8)
                m.rivet((x + sx * .27, y - sy * .01, zz), (0, -sy, 0), r=.09, segs=8)


# ------------------------------------------------------------------ the boards, the shelf, the bowls

def chopping_board(m, x0, x1, y0, y1, rnd, top=BOARD_TOP, thick=.25):
    """A05's end-grain block: thick strips running across (y), deep grooves between, very round edges."""
    n = max(3, round((x1 - x0) / .55))
    w = (x1 - x0) / n
    for i in range(n):
        h = thick + rnd.uniform(-.008, .004)
        m.box((w - .018, y1 - y0 - rnd.uniform(.0, .015), h), (x0 + w * (i + .5), (y0 + y1) * .5, top - h * .5), "oak",
              bevel=.03, segs=2)


def board_lane(m, rnd):
    x = X0 + .04
    n = 16
    L = (K.BowlX1 - X0) / n
    for i in range(n):
        chopping_board(m, x + .05, x + L - .05, K.ShelfZ1 + .06, K.BowlZ0 - .06, rnd)
        x += L


JAR_R = (.33, .38, .4, .38, .36, .3)


def jar(m, x, y, z, kind, rnd):
    """A05's spice jars: 0 cream stoneware, 1 terracotta, 2 hammered copper, 3 brass, 4 white with a gold rim, 5 small
    copper."""
    hs = (1.0, 1.15, 1.1, 1.3, 1.05, .8)[kind] * rnd.uniform(.95, 1.04) * 1.45
    r = JAR_R[kind] * 1.45
    slot = ("ivory", "copper", "copper", "brass", "glaze", "copper")[kind]
    prof = [(0, 0), (r * .8, 0), (r * .95, .04), (r, hs * .15), (r * 1.02, hs * .55), (r * .96, hs * .78), (r * .8, hs * .84),
            (r * .78, hs * .87), (r * .86, hs * .88), (r * .86, hs * .92), (r * .7, hs * .97), (r * .3, hs), (0, hs)]
    m.lathe(prof, (x, y, z), slot, segs=12)
    knob = .1 if kind != 5 else .08
    m.lathe([(0, 0), (knob * .4, 0), (knob * .45, knob * .5), (knob, knob * 1.2), (knob * .7, knob * 2), (0, knob * 2.1)],
            (x, y, z + hs - .01), "brass" if kind in (2, 3, 5) else slot, segs=10)
    if kind == 4:
        m.cyl(r * .88, .04, (x, y, z + hs * .9), "gold", segs=14)
    if kind in (2, 3):
        m.cyl(r * 1.04, .05, (x, y, z + hs * .3), "brass" if kind == 2 else "copper", segs=14)


def spice_shelf(m, rnd, x0=K.ShelfX0, x1=K.ShelfX1, jars=True):
    y0, y1, z0, z1 = Y0, K.ShelfZ1, TOP, TOP + K.ShelfH
    nseg = max(1, round((x1 - x0) / 5.875))
    sw = (x1 - x0) / nseg
    # the boards of both faces (horizontal), a dark core between
    m.box((x1 - x0 - .2, y1 - y0 - .2, z1 - z0 - .3), ((x0 + x1) * .5, (y0 + y1) * .5, (z0 + z1 - .3) * .5), "oak", bevel=0)
    for i in range(nseg):
        xa, xb = x0 + i * sw + .2, x0 + (i + 1) * sw - .2
        for yf, s in ((y0, -1), (y1, 1)):
            m.planks((xa, yf + s * .0, z0 + .05), (1, 0, 0), (0, 0, 1), xb - xa, z1 - z0 - .3, .09, width=.42,
                     rnd=rnd, along="U", out=(0, s, 0))
        # the front rail on the lane's side, rivets at its ends (A05's)
        m.box((xb - xa + .1, .16, .42), ((xa + xb) * .5, y1 + .1, z1 - .42), "oak", bevel=.04, segs=1)
        for xx in (xa + .22, xb - .22):
            m.rivet((xx, y1 + .18, z1 - .42), (0, 1, 0), r=.09, segs=8)
    # the shelf board on top
    m.box((x1 - x0 + .1, y1 - y0 + .16, .2), ((x0 + x1) * .5, (y0 + y1) * .5, z1 - .1), "oak", bevel=.04, segs=2)
    # the end boards (A05's: rounded tops, standing over the shelf), one at every segment's end
    for i in range(nseg + 1):
        x = x0 + i * sw
        x = min(max(x, x0 + .2), x1 - .2)
        # the end board over the shelf: a board with a round top (a box and a half-buried cylinder)
        yc = (y0 + y1) * .5
        m.box((.5, .9, 1.0), (x, yc, z1 + .25), "oak", bevel=.05, segs=2)
        m.cyl(.45, .5, (x, yc, z1 + .75), "oak", axis="x", segs=20, bevel=.05)
        m.box((.42, y1 - y0 + .02, K.ShelfH - .2), (x, (y0 + y1) * .5, z0 + (K.ShelfH - .2) * .5), "oak", bevel=.04, segs=1)
        for yy, s in ((y0, -1), (y1, 1)):
            m.rivet((x, yy + s * .01, z1 - .2), (0, s, 0), r=.05, segs=6)
    if jars:
        order = [0, 1, 2, 3, 4, 5]
        for i in range(nseg):
            xa, xb = x0 + i * sw + .5, x0 + (i + 1) * sw - .5
            rnd.shuffle(order)
            kinds = order[:4] if i % 2 else order[:5]
            widths = [JAR_R[kd] * 1.45 * 2 + .04 for kd in kinds]
            x = (xa + xb) * .5 - sum(widths) * .5
            for w, kd in zip(widths, kinds):
                jar(m, x + w * .5, (y0 + y1) * .5 + rnd.uniform(-.04, .04), z1, kd, rnd)
                x += w


def leek_ring(m, at, ax, r, L):
    """A05's slice: a short tube, green skin outside, a pale cut face with the next layer and the heart inside."""
    prof = [(r, -L / 2), (r, L / 2), (r * .66, L / 2), (r * .66, L / 2 - .1), (r * .58, L / 2 - .1), (r * .58, L / 2 - .03),
            (r * .3, L / 2 - .03), (r * .3, L / 2 - .14), (0, L / 2 - .14)]
    # the skin round it (the leek's green), the cut face one picture of concentric rings laid flat over the steps
    # (a lighter slice - one step fewer, 10 round - was tried 12-13 for PLAN 5: its inner ring went, so it stays)
    m.lathe_uv(prof, at, ["k2 leek white"] + ["k2 leek cut"] * 7, axis=ax, segs=12, uv=["side"] + ["cap"] * 7)


def leek_rings(m, cx, cy, z, R, n, rnd):
    """Leek slices packed in a heap: two layers of standing rings, tipped every way, over a dark green mound."""
    rings = []
    tries = 0
    while len(rings) < n and tries < 4000:
        tries += 1
        a, rr = rnd.uniform(0, 2 * math.pi), R * math.sqrt(rnd.uniform(0, 1))
        r = rnd.uniform(.3, .4)
        x, y = cx + math.cos(a) * rr, cy + math.sin(a) * rr
        layer = 0 if len(rings) < n * .62 else 1
        if any(l == layer and math.hypot(x - px, y - py) < (r + pr) * .88 for px, py, pr, l in rings):
            continue
        rings.append((x, y, r, layer))
    for x, y, r, layer in rings:
        rr = math.hypot(x - cx, y - cy) / R
        L = rnd.uniform(.32, .46)
        zz = z + (1 - rr * rr) * .35 + layer * .32 + L * .3
        tilt = .25 + .5 * rr + layer * .2
        ax = Vector((rnd.uniform(-tilt, tilt), rnd.uniform(-tilt, tilt), 1)).normalized()
        leek_ring(m, (x, y, zz), ax, r, L)


def leek_bowl(m, cx, cy, z0, R, H, rnd):
    prof = [(0, .02), (R * .5, .0), (R * .56, .02), (R * .58, .16), (R * .64, .22), (R * .8, H * .3), (R * .93, H * .5),
            (R * .99, H * .72), (R, H * .9), (R * .995, H * .97), (R * .97, H), (R * .91, H), (R * .9, H * .93),
            (R * .88, H * .62), (R * .7, H * .35), (R * .3, H * .25), (0, H * .24)]
    m.lathe(prof, (cx, cy, z0), "oak", segs=32)
    # the darker band under the rim (A05)
    m.lathe([(R * .985, H * .74), (R * 1.015, H * .76), (R * 1.015, H * .84), (R * .995, H * .86)], (cx, cy, z0), "oak", segs=32)
    # the heap: a mound and rings on it
    m.lathe([(R * .9, H * .8), (R * .6, H * .98), (0, H * 1.08)], (cx, cy, z0), "k2 leek white", segs=24)
    leek_rings(m, cx, cy, z0 + H * .78, R * .74, 30, rnd)


def whole_leek(m, a, b, r, rnd):
    """A whole leek from its root end a to its leaf end b: roots, the white shaft, the green fanning leaves."""
    a, b = Vector(a), Vector(b)
    d = b - a
    L = d.length
    u = d.normalized()
    # the shaft: its own picture, white at the root through pale green to the leaves' green
    m.lathe_uv([(0.0, -.05), (r * .95, 0.0), (r, L * .42), (r * .98, L * .55)], (0, 0, 0), "k2 leek", segs=12,
               rot=Matrix.Translation(a) @ u.to_track_quat("Z", "Y").to_matrix().to_4x4())
    side = u.cross(Vector((0, 0, 1)))
    if side.length < .1:
        side = Vector((1, 0, 0))
    side.normalize()
    up = side.cross(u)
    for i, ang in enumerate((-.35, 0.0, .35)):
        dirn = (u * math.cos(ang * .5) + side * math.sin(ang * .5)).normalized()
        p0 = a + u * L * .5
        pts = [p0, p0 + dirn * L * .2 + up * r * .3, p0 + dirn * L * .4 + up * r * .1 * i]
        m.tube(pts, [r * .8, r * .7, r * .45], "k2 leek skin", segs=6)
    # the roots
    for j in range(5):
        t = 2 * math.pi * j / 5
        p = a + (side * math.cos(t) + up * math.sin(t)) * r * .5
        m.tube([p, p - u * .2 + (side * math.cos(t) + up * math.sin(t)) * .08], [.03, .015], "k2 leek white", segs=4)


def bowls(m, rnd):
    cy = (K.BowlZ0 + Y1) * .5
    R = 2.2
    xs = [-31 + 6 * i for i in range(9)]
    for x in xs:
        leek_bowl(m, x, cy, TOP, R, K.BowlH, rnd)
    # whole leeks heaped in the gaps between the bowls (the rims' collider is one block)
    gaps = [(X0 + .05, xs[0] - R - .05)] + [(xs[i] + R + .05, xs[i + 1] - R - .05) for i in range(len(xs) - 1)]
    for ga, gb in gaps:
        w = gb - ga
        if w < .3:
            continue
        r = min(.27, w / 4.2)
        cols = max(1, int(w / (2 * r)))
        for row in range(2 if w > .8 else 1):
            for c in range(cols - row):
                x = ga + r + c * 2 * r + row * r + rnd.uniform(-.03, .03)
                z = TOP + r + row * r * 1.7
                y0 = K.BowlZ0 + .15 + rnd.uniform(0, .3)
                whole_leek(m, (x, y0, z), (x + rnd.uniform(-.2, .2), Y1 - .1 - rnd.uniform(0, .2), z + .05), r, rnd)


def lane_leeks(m, rnd):
    """The leek each chopper slices on the lane (the grey box's picture: x ChopX0 - 1, 0.18 over the table)."""
    for x0 in K.ChopX0:
        cx = x0 - 1
        whole_leek(m, (cx - 1.3, K.LaneZ + .75, BOARD_TOP + .17), (cx + 1.3, K.LaneZ + .75, BOARD_TOP + .2), .18, rnd)


# ------------------------------------------------------------------ the cleaver

def cleaver(col, name, pivot):
    """A05's cleaver over the grey box's knife: blade 0.12 x 1.2 x 2.4 (y), its edge on the pivot, the hole near the
    far top corner, an iron bolster and an oak handle (three rivets) to the north."""
    m = K.Mesh()
    T, L, H = .12, K.ChopBlade, K.BladeH
    fs = m.box((T, L, H), (0, 0, H * .5), "blade", bevel=.03, segs=2)
    # thin the edge: the lower quarter tapers to a 2 cm edge; the far top corner a little rounded off
    for v in {v for f in fs for v in f.verts}:
        z = v.co.z
        if z < H * .3:
            k = .18 + .82 * (z / (H * .3))
            v.co.x *= k
        if v.co.y < -L * .5 + .25 and z > H - .25:
            dy, dz = v.co.y - (-L * .5 + .25), z - (H - .25)
            if dy < 0 and dz > 0:
                rr = math.hypot(dy, dz)
                if rr > .25:
                    v.co.y = -L * .5 + .25 + dy * .25 / rr
                    v.co.z = H - .25 + dz * .25 / rr
    # the bolster and the handle
    m.box((T + .1, .16, .5), (0, L * .5 + .05, H * .74), "iron", bevel=.03, segs=2)
    m.box((.3, 1.2, .42), (0, L * .5 + .74, H * .76), "oak", bevel=.1, segs=3)
    m.box((.32, .34, .52), (0, L * .5 + 1.27, H * .71), "oak", bevel=.14, segs=3, rot=(math.radians(-14), 0, 0))
    for t in (.38, .72, 1.06):
        for s in (-1, 1):
            m.rivet((s * .15, L * .5 + t, H * .76), (s, 0, 0), r=.065, segs=8, slot="blade")
    ob = m.obj(name, col)
    # the hole near the far top corner
    cut = bpy.data.objects.new("cut", bpy.data.meshes.new("cut"))
    import bmesh
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=16, radius1=.13, radius2=.13, depth=.6,
                          matrix=Matrix.Translation((0, -L * .5 + .38, H - .32)) @ Matrix.Rotation(math.pi / 2, 4, "Y"))
    bm.to_mesh(cut.data)
    bm.free()
    col.objects.link(cut)
    bo = ob.modifiers.new("hole", "BOOLEAN")
    bo.object = cut
    bo.operation = "DIFFERENCE"
    bo.solver = "EXACT"
    bo.material_mode = "INDEX"
    ob.modifiers.move(len(ob.modifiers) - 1, 0)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier="hole")
    bpy.data.objects.remove(cut)
    me = ob.data
    for i in reversed(range(len(me.materials))):
        if me.materials[i] is None:
            for p in me.polygons:
                if p.material_index == i:
                    p.material_index = 0
                elif p.material_index > i:
                    p.material_index -= 1
            me.materials.pop(index=i)
    ob.location = pivot
    return ob


# ------------------------------------------------------------------ build

def build(col, rnd):
    objs = []
    m = K.Mesh()
    slab(m, X0, X1, rnd)
    objs.append(m.obj("RK worktable top", col))
    m = K.Mesh()
    body(m, rnd)
    objs.append(m.obj("RK worktable body", col))
    m = K.Mesh()
    board_lane(m, rnd)
    lane_leeks(m, rnd)
    objs.append(m.obj("RK worktable board lane", col))
    m = K.Mesh()
    spice_shelf(m, rnd)
    objs.append(m.obj("RK spice shelf", col))
    m = K.Mesh()
    bowls(m, rnd)
    objs.append(m.obj("RK leek bowls", col))
    m = K.Mesh()
    K.iron_rail(m, (K.ShelfX1, Y0 + .15), (X1 - .1, Y0 + .15), TOP, K.Rail)
    K.iron_rail(m, (K.BowlX1, Y1 - .15), (X1 - .1, Y1 - .15), TOP, K.Rail)
    objs.append(m.obj("RK worktable rails", col))
    knife = cleaver(col, "RK chopper 1 cleaver", (K.ChopX0[0], K.LaneZ, TOP))
    objs.append(knife)
    for i in range(1, 4):
        o = knife.copy()
        o.name = "RK chopper %d cleaver" % (i + 1)
        o.location = (K.ChopX0[i], K.LaneZ, TOP)
        col.objects.link(o)
        objs.append(o)
    return objs


def solo(name, objs_fn):
    """A part alone in its own collection (for its compare still), the others hidden from the render."""
    for c in bpy.data.collections:
        c.hide_render = True
    c = K.coll(name)
    c.hide_render = False
    objs = objs_fn(c)
    return c, objs


def stills(objs):
    rnd = random.Random(7)
    S = K.STILLS
    K.preview()
    # the whole table from the south-west, like concept C's view of the counter
    K.render(os.path.join(S, "worktable_render.png"), (0, 65, 3), -28, 22, 95, lens=50, w=1400, h=700)
    # one module alone (A05's counter)
    xm = (X1 - X0 - 2 * INS) / NMOD + 2 * INS

    def module(c):
        m = K.Mesh()
        slab(m, 0, xm, rnd, lane=False)
        objs = [m.obj("module top", c)]
        m = K.Mesh()
        global X0, X1, NMOD
        keep = (X0, X1, NMOD)
        X0, X1, NMOD = 0.0, xm, 1
        body(m, rnd)
        X0, X1, NMOD = keep
        objs.append(m.obj("module body", c))
        for o in objs:
            o.location.y -= 300
        return objs
    c, mo = solo("solo module", module)
    K.preview()
    K.render(os.path.join(S, "worktable_module_render.png"), (xm * .5, 65 - 300, 2.0), -22, 18, 24, w=900, h=560)
    K.compare("A05_counter_module", os.path.join(S, "worktable_module_render.png"), os.path.join(S, "worktable_module_compare.png"))

    def shelf(c):
        m = K.Mesh()
        spice_shelf(m, random.Random(3), 0, 5.875 * 1.0, True)
        o = m.obj("shelf", c)
        o.location.y -= 400
        return [o]
    solo("solo shelf", shelf)
    K.preview()
    K.render(os.path.join(S, "spice_shelf_render.png"), (2.9, 61.4 - 400, 6.6), 172, 14, 22, w=900, h=460)
    K.compare("A05_spice_shelf", os.path.join(S, "spice_shelf_render.png"), os.path.join(S, "spice_shelf_compare.png"))

    def board(c):
        m = K.Mesh()
        chopping_board(m, 0, 3.3, 0, 2.6, random.Random(5), top=.25)
        o = m.obj("board", c)
        o.location.y -= 500
        return [o]
    solo("solo board", board)
    K.preview()
    K.render(os.path.join(S, "chopping_board_render.png"), (1.65, 1.3 - 500, .1), -10, 30, 9, w=800, h=440)
    K.compare("A05_chopping_board", os.path.join(S, "chopping_board_render.png"), os.path.join(S, "chopping_board_compare.png"))

    def bowl(c):
        m = K.Mesh()
        leek_bowl(m, 0, 0, 0, 2.2, K.BowlH, random.Random(9))
        o = m.obj("bowl", c)
        o.location.y -= 600
        return [o]
    solo("solo bowl", bowl)
    K.preview()
    K.render(os.path.join(S, "leek_bowl_render.png"), (0, -600, .8), 0, 32, 10, w=700, h=680)
    K.compare("A05_leek_bowl", os.path.join(S, "leek_bowl_render.png"), os.path.join(S, "leek_bowl_compare.png"))

    def knife(c):
        o = cleaver(c, "knife", (0, -700, 0))
        o.rotation_euler = (0, 0, math.radians(-90))
        return [o]
    solo("solo knife", knife)
    K.preview()
    K.render(os.path.join(S, "cleaver_render.png"), (0.0, -700, .7), -8, 8, 7.5, w=900, h=400)
    K.compare("A05_cleaver", os.path.join(S, "cleaver_render.png"), os.path.join(S, "cleaver_compare.png"))

    def rail(c):
        m = K.Mesh()
        K.iron_rail(m, (0, -800), (2.6, -800), 0, K.Rail, posts=2)
        return [m.obj("rail", c)]
    solo("solo rail", rail)
    K.preview()
    K.render(os.path.join(S, "iron_rail_render.png"), (1.3, -800, .65), -25, 12, 6.5, w=700, h=660)
    K.compare("A06_iron_rail", os.path.join(S, "iron_rail_render.png"), os.path.join(S, "iron_rail_compare.png"))
    for c in [c for c in bpy.data.collections if c.name.startswith("solo")]:
        for o in list(c.objects):
            bpy.data.objects.remove(o)
        bpy.data.collections.remove(c)
    for c in bpy.data.collections:
        c.hide_render = False


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    K.reset()
    rnd = random.Random(2512)
    col = K.coll(COL)
    objs = build(col, rnd)
    for o in objs:
        K.log(o.name, [o])
    K.log("worktable total", objs)
    if "stills" in argv:
        stills(objs)
    K.save(OUT_BLEND)


if __name__ == "__main__":
    main()
