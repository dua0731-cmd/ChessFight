"""The royal ice pond's slide tower (R1120 step 6, zone 3, 2026-12-21): the way's end landmark on the north yard - the
planked body, the held lattice on its south face, the deck and the exit walkway, the rails, the four posts, the roof and
the flag pole - from sheet IP_A05 (frame, lattice, top deck, roof) and the exact concept IPX_09 (tower lattice).

    blender -b --factory-startup --python ip_z3_tower.py [-- stills] [-- export]

Covers the builder's (RoyalIcePondBuilder.Tower) "IP slide tower (planks, not held)" (+ top), "IP tower lattice (held)",
"IP exit walkway" (+ top), the four "IP tower rail (...)", "IP tower post", "IP tower roof beam", "IP tower roof" and
"IP tower flag pole"; their colliders stay. Not covered: the flag (cloth: Unity code) and "IP the festival slide
(picture)" (a question to the user, RESULTS.md).

In the builder's frame (Blender (x, y, z) = builder (x, z, y)): the body x -6..6, y 110..122, the walkway y 122..132, both
from the yard's floor (4.4) to the deck (8.8); the lattice x 2..5 on the south face, its held face at y 109.7 - nothing of
the model stands in front of it; rails 0.2 wide up to 10.0; posts 0.4 at the corners up to 14.5; the roof beam 14.5..15;
the roof a 14 m cone 3.2 high (here a square hip roof inside the same height); the pole x 0, y 116 from 18 to 21.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ip_kit as k   # noqa: E402
import ip_walls as w   # noqa: E402
import ip_parts as p   # noqa: E402
import ip_z3_kit as z   # noqa: E402
import bpy, bmesh   # noqa: E402
from mathutils import Vector   # noqa: E402

COL = "ip z3 tower"
p.DEFAULT = COL
OUT = os.path.join(HERE, "stills", "z3", "tower")
BLEND = os.path.join(HERE, "ip_z3_tower.blend")

BANK, DECK, RAIL, POST_TOP, TOP = 4.4, 8.8, 10.0, 14.5, 15.0
X0, X1, Y0, Y1, YEXIT = -6.0, 6.0, 110.0, 122.0, 132.0
LX0, LX1, LFACE = 2.0, 5.0, 109.7          # the held lattice and its face
PROUD = .04                                  # the boards' faces in front of the grey box
BOARD = .70                                  # a wall board's width (12-21, the user on IPX_09: "지금 시트는 간격이 넓은데 모델링은 좁아" - 0.3 -> 0.7)
APEX = 19.0          # (the grey cone's top is 18.2: a picture; 0.8 m higher for the sheet's steeper roof)


# ------------------------------------------------------------------ the body's walls

def wall_run(t, p0, p1, z0, z1, posts, recess=0.0, skip=()):
    """Vertical boards along p0 -> p1 (the viewer on the run's right: the grey face is local y 0, the boards stand PROUD in
    front of it), between the posts (local x positions, already built), from z0 to z1. `skip` = local x ranges left bare."""
    m = z.frame_xy(p0, p1)
    length = (Vector(p1) - Vector(p0)).length
    t.box((0.0, .04, z0), (length, .08, z1), long=0, m=m)                      # the backing behind the gaps
    cuts = sorted(set([0.0, length] + [q for a, b in posts for q in (a, b)]))
    spans = []
    for a, b in zip(cuts, cuts[1:]):
        if b - a < .05 or any(pa - 1e-4 <= a and b <= pb + 1e-4 for pa, pb in posts):
            continue
        if any(sa - 1e-4 <= a and b <= sb + 1e-4 for sa, sb in skip):
            continue
        spans.append((a, b))
    for a, b in spans:
        n = max(1, int(round((b - a) / BOARD)))
        wd = (b - a) / n
        for i in range(n):
            ga, gb = a + wd * i + .006, a + wd * (i + 1) - .006
            front = -PROUD + recess + t.rng.uniform(-.004, .004)
            t.box((ga, front, z0 + .01), (gb, front + .05, z1 - .01), long=2, m=m, tilt=.2, win=t.rng.choice(z.wide_planks()))
    return m, length


def body():
    """The planked body and walkway: a sill and a cap beam round them, corner and middle posts, vertical boards; the
    lattice's bay x 2..5 recessed behind the lattice."""
    t = z.Timber(seed=3)
    sill0, sill1, cap0, cap1 = BANK, BANK + .32, DECK - .30, DECK
    # south face (x -6 -> 6 at y 110, the viewer south)
    south = ((X0, Y0), (X1, Y0))
    posts_s = [(-.08, .46), (11.54, 12.08)]                         # local x of the corner posts (x -6.08..-5.54, 5.54..6.08)
    m, L = wall_run(t, *south, sill1, cap0, posts_s, skip=[(LX0 - X0, LX1 - X0)])
    # the lattice's bay: boards 6 cm further back, so the lattice's rungs stay behind its held face
    for i in range(4):
        a, b = LX0 - X0 + .75 * i + .006, LX0 - X0 + .75 * (i + 1) - .006
        t.box((a, .2, sill1 - .3), (b, .25, cap0 + .3), long=2, m=m, tilt=.2, win=t.rng.choice(z.wide_planks()))
    t.box((LX0 - X0, .25, sill0), (LX1 - X0, .3, cap1), long=0, m=m)              # behind the bay's gaps
    t.box((LX0 - X0, -.02, sill0), (LX1 - X0, .3, sill0 + .12), long=0, m=m)     # the bay's sill, behind the lattice
    for xa in (LX0 - X0 - .03, LX1 - X0 - .03):                                   # the bay's cheeks
        t.box((xa, -.01, sill0), (xa + .06, .25, cap0), long=2, m=m)
    # sill and cap beams, 6 cm proud of the grey face (the posts 8 cm, the boards 4 cm)
    for za, zb, proud in ((sill0, sill1, .06), (cap0, cap1, .06)):
        t.box((.5, -proud, za), (LX0 - X0 - .02, .12, zb), long=0, m=m)
        t.box((LX1 - X0 + .02, -proud, za), (L - .46, .12, zb), long=0, m=m)
    t.box((LX0 - X0 - .02, -.04, cap0 + .02), (LX1 - X0 + .02, .12, cap1), long=0, m=m)   # the lattice's head beam (behind the rungs)
    # west and east faces (y 110 -> 132), the viewer outside
    for s in (-1, 1):
        xs = X0 if s < 0 else X1
        p0, p1 = ((xs, YEXIT), (xs, Y0)) if s < 0 else ((xs, Y0), (xs, YEXIT))
        L = YEXIT - Y0
        def lx(y):
            return (YEXIT - y) if s < 0 else (y - Y0)
        posts = sorted([tuple(sorted((lx(a), lx(b)))) for a, b in
                        ((Y0 - .08, Y0 + .46), (Y1 - .46, Y1 + .08), (116.0 - .15, 116.0 + .15), (127.0 - .15, 127.0 + .15),
                         (YEXIT - .46, YEXIT))])
        m, L = wall_run(t, p0, p1, sill1, cap0, posts)
        for a, b in posts:
            if b - a < .4:                        # the middle studs (the corners are the roof posts)
                t.box((a, -PROUD - .06, sill1), (b, .05, cap0), long=2, m=m)
        t.box((-.02, -.06, sill0), (L + .02, .12, sill1), long=0, m=m)
        t.box((-.02, -.06, cap0), (L + .02, .12, cap1), long=0, m=m)
    # the four posts: x -6.04..-5.54 / 5.54..6.04 by y 109.96..110.46 / 121.54..122.04, the yard up to 14.5 (the grey
    # posts x -6..-5.6, 5.6..6 from the deck); the exit's end posts up to the rail
    for x0_, x1_ in ((X0 - .08, X0 + .46), (X1 - .46, X1 + .08)):
        for y0_, y1_ in ((Y0 - .08, Y0 + .46), (Y1 - .46, Y1 + .08)):
            t.box((x0_, y0_, BANK), (x1_, y1_, POST_TOP), long=2)
        t.box((x0_, YEXIT - .46, BANK), (x1_, YEXIT, RAIL + .06), long=2)
    ob = t.obj("ip tower body", z.collection(COL), bev=.018)
    return [ob]


# ------------------------------------------------------------------ the held lattice

def lattice():
    """IPX_09's lattice: four round uprights and six rungs in front of them with a gold bolt at every crossing, a frame
    of logs round it. Every part stands behind the held face y 109.7 (the bolts' fronts at 109.705)."""
    t = z.Timber(seed=5)
    r_up, r_rung = .11, .11
    y_up, y_rung = 109.99, 109.835
    ups = [2.13, 3.08, 4.0, 4.87]
    for x in ups:
        t.log((x, y_up, BANK + .02), (x, y_up, DECK - .02), r_up if x not in (ups[0], ups[-1]) else .13, seg=12)
    rungs = [BANK + .6 + .92 * i for i in range(5)]     # (12-21) IPX_09's wider spacing: 0.73 -> 0.92 m
    for zz in rungs:
        t.log((LX0 + .04, y_rung, zz), (LX1 - .04, y_rung, zz), r_rung, seg=12)
        for x in ups:
            t.bolt((x, y_rung - r_rung + .004, zz), (0, -1, 0), r=.055, h=.02)
    ob = t.obj("ip tower lattice", z.collection(COL), bev=.02, angle=50)
    return [ob]


# ------------------------------------------------------------------ the deck and its rails

def deck():
    """Deck boards along the way (north), the walkway's and the tower's in one floor at 8.8."""
    t = z.Timber(seed=7)
    t.box((X0 + .02, Y0 + .02, DECK - .09), (X1 - .02, YEXIT - .02, DECK - .04), long=1)   # the bed under the gaps
    n = 40
    wd = (X1 - X0) / n
    for i in range(n):
        x0_, x1_ = X0 + wd * i + .006, X0 + wd * (i + 1) - .006
        # boards butt at y 121 and break at staggered places, two lengths each
        brk = Y0 + 6.0 + (i * 3.7) % 11.0
        for ya, yb in ((Y0 + .01, brk - .005), (brk + .005, YEXIT - .01)):
            t.box((x0_, ya, DECK - .055 + t.rng.uniform(-.003, 0)), (x1_, yb, DECK + .005), long=1, tilt=.05)
    return [t.obj("ip tower deck", z.collection(COL), bev=.01, seg=2)]


def rail_run(t, balls, p0, p1, line, posts_at, ball_ends=(True, True)):
    """A1-sheet top deck's rail along p0 -> p1 (Blender xy points on its middle line): posts at posts_at (distances along,
    the corners' roof posts excluded by the caller), a bottom rail, X panels and a top rail, inside the grey rail's 0.2 m."""
    m = z.frame_xy(p0, p1)
    L = (Vector(p1) - Vector(p0)).length
    hw = .12
    t.box((0.0, -hw, DECK), (L, hw, DECK + .18), long=0, m=m)                    # bottom rail
    t.box((-.02, -hw - .02, RAIL - .2), (L + .02, hw + .02, RAIL), long=0, m=m)    # top rail (14 cm wide each side 4 cm over the grey)
    stops = sorted(set([0.0, L] + list(posts_at)))
    for a in posts_at:
        t.box((a - .14, -.14, DECK), (a + .14, .14, RAIL + .08), long=2, m=m)
    for a, b in zip(stops, stops[1:]):
        a2, b2 = a + (.14 if a in posts_at else .02), b - (.14 if b in posts_at else .02)
        if b2 - a2 < .3:
            continue
        zl, zh = DECK + .18, RAIL - .2
        for (xa, za), (xb, zb) in (((a2, zl), (b2, zh)), ((a2, zh), (b2, zl))):
            dx, dz = xb - xa, zb - za
            ln = math.hypot(dx, dz)
            ang = math.atan2(dz, dx)
            # a flat bar 0.08 wide along the diagonal, 5 cm thick
            c = Vector(((xa + xb) * .5, 0.0, (za + zb) * .5))
            from mathutils import Matrix
            mm = m @ Matrix.Translation(c) @ Matrix.Rotation(-ang, 4, "Y")
            t.box((-ln * .5, -.04, -.065), (ln * .5, .04, .065), long=0, m=mm)
    for a, on in ((0.0, ball_ends[0]), (L, ball_ends[1])):
        if on:
            balls.append(m @ Vector((a, 0.0, RAIL + .08)))


def rails():
    t = z.Timber(seed=9)
    balls = []
    # west / east: y 110 -> 132 at x -5.9 / 5.9, between the corner posts (y 110..110.5, 121.5..122) and to the exit
    for s in (-1, 1):
        x = s * 5.9
        rail_run(t, balls, (x, Y0 + .46), (x, Y1 - .46), 0, [2.7, 5.4, 8.1], ball_ends=(False, False))
        rail_run(t, balls, (x, Y1 + .04), (x, YEXIT - .36), 0, [3.0, 6.3], ball_ends=(False, False))
        balls.append(Vector((x, YEXIT - .23, RAIL + .06)))
    # the south runs either side of the lattice's top-out: gold balls on the posts that flank it
    rail_run(t, balls, (X0 + .46, Y0 + .1), (LX0, Y0 + .1), 0, [2.6, LX0 - X0 - .46 - .14], ball_ends=(False, False))
    rail_run(t, balls, (LX1, Y0 + .1), (X1 - .46, Y0 + .1), 0, [.14], ball_ends=(False, False))
    balls += [Vector((LX0 - .14, Y0 + .1, RAIL + .08)), Vector((LX1 + .14, Y0 + .1, RAIL + .08))]
    parts = [t.obj("ip tower rails", z.collection(COL), bev=.012)]
    gold = [p.ball("ip tower rail ball %d" % i, b.x, b.y, b.z, r=.17) for i, b in enumerate(balls)]
    parts.append(k.join(gold, "ip tower rail balls"))
    # light snow on the top rails between the posts
    for s in (-1, 1):
        x = s * 5.9
        for ya, yb in ((Y0 + .55, Y1 - .55), (Y1 + .13, YEXIT - .45)):
            parts.append(p.snow("ip tower rail snow", (x, ya), (x, yb), .28, RAIL, .13, int(17 + ya + s), droop=.05, over=.04,
                                step=.16, flush=True))
    for xa, xb in ((X0 + .55, LX0 - .2), (LX1 + .2, X1 - .55)):
        parts.append(p.snow("ip tower rail snow", (xa, Y0 + .1), (xb, Y0 + .1), .28, RAIL, .13, int(23 + xa), droop=.05,
                            over=.04, step=.16, flush=True))
    return parts


# ------------------------------------------------------------------ the posts' heads, the frame, the roof

def frame_and_ceiling():
    """The roof frame (the grey 'roof beam' 14.5..15): perimeter beams on the posts, two cross beams, a board ceiling;
    gold caps on the posts' heads and gold bands at the rail height."""
    t = z.Timber(seed=11)
    zb0, zb1 = POST_TOP, TOP
    for y0_, y1_ in ((Y0 - .06, Y0 + .4), (Y1 - .4, Y1 + .06)):
        t.box((X0 - .3, y0_, zb0), (X1 + .3, y1_, zb1), long=0)
    for x0_, x1_ in ((X0 - .06, X0 + .4), (X1 - .4, X1 + .06)):
        t.box((x0_, Y0 + .4, zb0 + .05), (x1_, Y1 - .4, zb1 - .02), long=1)
    for yy in (114.0, 118.0):
        t.box((X0 + .4, yy - .14, zb0 + .14), (X1 - .4, yy + .14, zb1 - .04), long=0)
    for i in range(30):
        x0_, x1_ = X0 + .4 + .373 * i + .005, X0 + .4 + .373 * (i + 1) - .005
        t.box((x0_, Y0 + .4, zb1 - .09), (x1_, Y1 - .4, zb1 - .02), long=1)
    # gold caps under the beams and gold bands at the rail height
    for xc in (X0 + .19, X1 - .19):
        for yc in (Y0 + .19, Y1 - .19):
            for za, zb, hw in ((POST_TOP - .42, POST_TOP - .02, .31), (RAIL - .2, RAIL - .06, .3), (BANK, BANK + .16, .31)):
                t.box((xc - hw, yc - hw, za), (xc + hw, yc + hw, zb), long=2, mat=z.GOLD)
                for dx, dy in ((0, -1), (0, 1), (-1, 0), (1, 0)):
                    if za > BANK:
                        t.bolt((xc + dx * hw, yc + dy * hw, (za + zb) * .5), (dx, dy, 0), r=.035, h=.02, mat=z.IRON)
    return [t.obj("ip tower frame", z.collection(COL), bev=.014)]


def roof():
    """A05's roof: a square hip roof of snow-capped shingle courses (IP_Shingle, a course of 0.4 m each, its painted
    bottoms on the steps), a fascia and soffit of boards, a snow roll along the eaves and the hips, a gold ball finial on a
    stepped plinth, the iron flag pole up to 21 with a gold knob."""
    col = z.collection(COL)
    parts = []
    H = 7.0                                  # the eave's half width (the grey cone's radius)
    ze = TOP + .16                           # the eave's top edge
    rise = APEX - ze
    L = math.hypot(H, rise)
    cy = (Y0 + Y1) * .5
    centre = Vector((0.0, cy, 0.0))
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    step = .055
    n = int(L / .4)
    edges = [L * i / n for i in range(n + 1)]
    for face in range(4):
        ang = math.pi * .5 * face
        out = Vector((math.sin(ang), -math.cos(ang), 0.0))        # face 0 looks south
        along = Vector((math.cos(ang), math.sin(ang), 0.0))
        down = (out * H + Vector((0, 0, -rise))).normalized()     # down the slope
        nrm = Vector((out.x * rise, out.y * rise, H)).normalized()

        def pt(s, u, off):
            hw = H * (1 - s / L)
            uu = max(-hw, min(hw, u))
            return centre + out * (H - H * s / L) + Vector((0, 0, ze + rise * s / L)) + along * uu + nrm * off
        for i in range(n):
            s0, s1 = edges[i], edges[i + 1]
            hw0, hw1 = H * (1 - s0 / L), H * (1 - s1 / L)
            lo = [bm.verts.new(pt(s0, -hw0, step)), bm.verts.new(pt(s0, hw0, step))]
            hi = [bm.verts.new(pt(s1, hw1, 0.0)), bm.verts.new(pt(s1, -hw1, 0.0))]
            f = bm.faces.new((lo[0], lo[1], hi[0], hi[1]))
            for lp, (u, s) in zip(f.loops, ((-hw0, s0), (hw0, s0), (hw1, s1), (-hw1, s1))):
                lp[uvl].uv = (u, s + .186)
            f.normal_update()
            if f.normal.dot(nrm) < 0:
                f.normal_flip()
            base = [bm.verts.new(pt(s0, -hw0, 0.0)), bm.verts.new(pt(s0, hw0, 0.0))]
            r = bm.faces.new((base[0], base[1], lo[1], lo[0]))
            for lp, (u, s) in zip(r.loops, ((-hw0, s0 - .03), (hw0, s0 - .03), (hw0, s0), (-hw0, s0))):
                lp[uvl].uv = (u, s + .186)
            r.normal_update()
            if r.normal.dot(down) < 0:
                r.normal_flip()
    sh = k.new_object("ip tower roof", bm, col, slots=("shingle",))
    sh.data.shade_flat()
    parts.append(sh)
    # fascia and soffit (boards) at the eaves, the ring between the beams (6) and the eave (7)
    t = z.Timber(seed=13)
    for face in range(4):
        ang = math.pi * .5 * face
        out = Vector((math.sin(ang), -math.cos(ang), 0.0))
        along = Vector((math.cos(ang), math.sin(ang), 0.0))
        from mathutils import Matrix
        m = Matrix.Identity(4)
        m.col[0][:3] = along
        m.col[1][:3] = -out
        m.col[2][:3] = (0, 0, 1)
        m.col[3][:3] = centre + out * H
        t.box((-H - .05, -.02, TOP - .12), (H + .05, .16, ze + .02), long=0, m=m)                 # fascia
        t.box((-H + .1, .16, TOP - .06), (H - .1, 1.06, TOP + .02), long=0, m=m)                    # soffit
    parts.append(t.obj("ip tower eaves", col, bev=.012))
    # snow: a thick roll on the eaves, rolls down the hips
    for face in range(4):
        ang = math.pi * .5 * face
        out = Vector((math.sin(ang), -math.cos(ang), 0.0))
        along = Vector((math.cos(ang), math.sin(ang), 0.0))
        nrm = Vector((out.x * rise, out.y * rise, H)).normalized()
        down = (out * H + Vector((0, 0, -rise))).normalized()
        cs, us = [], []
        for j in range(41):
            u = (-H + 2 * H * j / 40) * (1 - .32 / L) * .97
            cs.append(centre + out * (H - .32) + Vector((0, 0, ze + rise * .32 / L + .04)) + along * u)
            us.append(nrm)
        parts.append(p.snow_along("ip tower roof eave snow %d" % face, cs, us, down, .7, .44, 201 + face, droop=.22, over=.16))
        # (A05) the roof's snow lies in pillow tiers: three rolls up each face
        for ti, f_ in enumerate((.2, .38, .55, .7, .83)):
            hw = H * (1 - f_) - .25
            cs, us = [], []
            for j in range(31):
                u = -hw + 2 * hw * j / 30
                cs.append(centre + out * H * (1 - f_) + Vector((0, 0, ze + rise * f_ + .04)) + along * u)
                us.append(nrm)
            parts.append(p.snow_along("ip tower roof tier snow %d %d" % (face, ti), cs, us, down, .95, .42 - .04 * ti,
                                      231 + 7 * face + ti, droop=.24, over=.16))
    for face in range(4):
        ang = math.pi * .5 * face + math.pi * .25
        corner = Vector((math.sin(ang) * H * math.sqrt(2), -math.cos(ang) * H * math.sqrt(2), 0.0))
        side = Vector((math.cos(ang), math.sin(ang), 0.0))
        cs, us = [], []
        for j in range(41):
            s = .55 + (L - 1.0) * j / 40
            q = centre + corner * (1 - s / L) + Vector((0, 0, ze + rise * s / L + .05))
            cs.append(q)
            us.append(Vector((0, 0, 1)))
        parts.append(p.snow_along("ip tower roof hip snow %d" % face, cs, us, side, .5, .32, 221 + face, droop=.1, over=.08))
    # finial: a stepped gold plinth, the ball, the pole and its knob
    t = z.Timber(seed=17)
    t.box((-.42, cy - .42, APEX - .25), (.42, cy + .42, APEX + .08), long=2, mat=z.GOLD)
    t.box((-.3, cy - .3, APEX + .08), (.3, cy + .3, APEX + .22), long=2, mat=z.GOLD)
    parts.append(t.obj("ip tower finial plinth", col, bev=.03))
    parts.append(p.ball("ip tower finial", 0.0, cy, APEX + .22, r=.34))
    pb = k.lathe([(.0, APEX + 1.0), (.07, APEX + 1.0), (.06, 21.0), (.0, 21.0)], segments=10, close_bottom=True)
    for v in pb.verts:
        v.co.y += cy                    # (12-25: a lathe stands at the origin; the pole hung over the entry, 116 m from its flag)
    pole = k.new_object("ip tower flag pole", pb, col, slots=("iron",))
    p.world_uvs(pole)
    parts.append(pole)
    parts.append(p.ball("ip tower flag knob", 0.0, cy, 20.92, r=.12))
    return parts


def build():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    parts = []
    parts += body()
    parts += lattice()
    parts += deck()
    parts += rails()
    parts += frame_and_ceiling()
    parts += roof()
    return parts


# ------------------------------------------------------------------ stills and export

def context():
    """For stills only: the north yard's floor and walls, the bank's edge and the water, a snow ground."""
    c = z.collection("ip z3 context")
    p.box("ctx north yard", -8.0, 24.0, 98.0, 132.0, BANK - 1, BANK, slot="stone", bev=0, col=c)
    p.box("ctx west wall", -8.5, -8.0, 100.0, 132.5, BANK - 1, 10.4, slot="stone", bev=0, col=c)
    p.box("ctx east wall", 24.0, 24.5, 107.5, 132.5, BANK - 1, 10.4, slot="stone", bev=0, col=c)
    p.box("ctx far wall west", -8.0, -6.0, 132.0, 132.5, BANK - 1, 10.4, slot="stone", bev=0, col=c)
    p.box("ctx far wall east", 6.0, 24.0, 132.0, 132.5, BANK - 1, 10.4, slot="stone", bev=0, col=c)
    p.box("ctx ice", -60, 60, 0.0, 107.0, -.5, 0.0, slot="ice", bev=0, col=c)


def stills():
    os.makedirs(os.path.join(OUT, "ref"), exist_ok=True)
    context()
    k.preview_materials()
    sc, cam = k.still_setup(1200, 900, 35)
    k.neutral_light(sc)
    a05 = k.sheet("A05")
    shots = [
        ("lattice_ipx09", (4.2, 99.0, 6.6), (2.2, 116.0, 10.2), 20, (k.exact("09"), None)),
        ("frame", (11.0, 101.0, 7.5), (0.0, 116.0, 7.0), 30, (a05, (12, 350, 255, 750))),
        ("lattice", (3.5, 104.0, 6.6), (3.5, 110.0, 6.6), 35, (a05, (268, 370, 470, 745))),
        ("deck_rails", (9.0, 104.0, 13.5), (0.0, 116.0, 9.0), 26, (a05, (476, 540, 765, 750))),
        ("roof", (14.0, 96.0, 16.0), (0.0, 116.0, 15.5), 30, (a05, (770, 365, 1085, 752))),
        ("whole", (24.0, 90.0, 12.0), (0.0, 118.0, 10.0), 24, (a05, (12, 350, 1085, 752))),
    ]
    for name, eye, target, lens, ref in shots:
        z.shoot(sc, cam, OUT, name, eye, target, lens, ref)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parts = build()
    print("IP_Z3_TOWER", len(parts), "objects", k.tris(parts), "tris")
    for o in parts:
        print("  ", o.name, k.tris([o]))
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    if "export" in args:
        print("IP_EXPORT", k.export(COL, "ip_z3_tower", "Z3", lod=False))
    if "stills" in args:
        stills()


if __name__ == "__main__":
    main()
