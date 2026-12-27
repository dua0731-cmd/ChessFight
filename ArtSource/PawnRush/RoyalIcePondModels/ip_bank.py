"""Z1 of the royal ice pond (R1120 step 6, 2026-12-21): the bank wall round the pond and the snow slopes over it, from
sheet IP_A01 (the curved wall, the piers) and the exact concepts IPX_02 / IPX_03 (the far bank from the yard and the
band): a stone wall from the water to the bank's floor (4.4) with a plinth course at the water line, long coping slabs,
the white pillow snow along its top, gold-ball piers standing out of the wall every 13.75 degrees, and behind them the
26-degree snow slope up to the festival ground (10.4).

    blender -b --factory-startup --python ip_bank.py [-- sample] [-- stills] [-- export]

`sample` builds the first piece the user judged (the west arc 160 - 215 degrees, seen from the band in IPX_03; 12-21
"전체" - confirmed, build it all); without it the whole ring (SEGMENTS) and the east bank's slopes. Covers (later): the builder's "IP bank wall" (a ring r 42.7 .. 43.2, y -1.2 ..
4.3, RoyalIcePondBuilder.Bowl) and "IP snow slope" (26 degrees from r 42.7 at 4.35 for 12.3 m, its line the top face).

How it is made: each arc is built straight in a frame of its own (x the metres along the wall's face, y into the wall,
z up; the viewer on the run's right, as ip_walls wants) with the confirmed wall of the entry (ip_walls.tiled_face /
tiled_pier, ip_parts.pier / coping / snow), then every vertex is bent onto the circle: x -> the angle, y -> the radius.
A stone is at most about 1.5 m long, so its face stays a flat chord 7 mm off the 42.7 m circle - as a real curved wall
of straight stones is. Long flat things (the mortar beds, the slope) are cut every metre before bending.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ip_kit as k   # noqa: E402
import ip_walls as w   # noqa: E402
import ip_parts as p   # noqa: E402
import bpy, bmesh   # noqa: E402
from mathutils import Vector, noise   # noqa: E402

C = (0.0, 64.0)                 # the pond's middle (RoyalIcePondTimes.C, builder x z = Blender x y)
RB = 42.7                       # the grey bank wall's pond face (T.RBank - 0.3)
BANK, RIM = 4.4, 10.4
WATER = -.3
SLOPE = math.tan(math.radians(26.0))
SLOPE_RUN = 12.3
PLINTH0, PLINTH1 = -.6, .45     # the water-line course
COPE0, COPE1 = 4.1, 4.4         # the coping slabs: their top is the bank's floor
PIER_W, PIER_OUT, PIER_IN, PIER_TOP = 1.6, .4, .7, 5.2   # the sheet's stout pier (IPX_03: about 2 m wide); 1.5+ m wide takes the 0.5 m ball
PIER_EVERY = 13.75              # degrees: 9.0 m at 42.7 m, the piers' rhythm in IPX_03
COL = "ip bank"
OUT = os.path.join(HERE, "stills", "z1")
BLEND = os.path.join(HERE, "ip_bank.blend")
p.DEFAULT = COL


def bend(objs, a0):
    """Every vertex of objs from the straight frame (x along the face from angle a0 clockwise, y into the wall, z up) onto
    the circle round C: the face y = 0 on radius RB. Clockwise keeps the pond (the viewer) on the run's right."""
    for ob in objs:
        for v in ob.data.vertices:
            x, y, z = v.co
            a = math.radians(a0) - x / RB
            r = RB + y
            v.co = Vector((C[0] + r * math.cos(a), C[1] + r * math.sin(a), z))
        ob.data.update()


def cut_every(bm, step=1.0, x0=-2.0, x1=400.0):
    """Cuts a straight-frame mesh across x every `step` metres, so it bends smoothly."""
    geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
    x = math.floor(x0)
    while x < x1:
        x += step
        res = bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(x, 0, 0), plane_no=(1, 0, 0))
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]


def mortar_bed(name, length, z0, z1, col):
    """The lime bed behind the stones (ip_walls' RECESS), cut every metre: tiled_face(bed=False) leaves it to us."""
    bm = bmesh.new()
    y = -w.STAND + w.RECESS
    vs = [bm.verts.new(c) for c in ((0, y, z0), (length, y, z0), (length, y, z1), (0, y, z1))]
    bm.faces.new(vs)
    cut_every(bm, 1.0, 0.0, length)
    ob = k.new_object(name, bm, col, slots=("mortar",))
    p.world_uvs(ob)
    return ob


BROW_R, BROW_END = 4.0, 57.0 - RB     # the brow's radius; it runs out to r 57 (y 14.3) and sinks there


def slope_profile(y, ya, z0, deg, brow):
    """The grey top's line at y (behind the wall's face): z0 up `deg` from ya; with `brow` it rounds over (radius BROW_R)
    into the festival ground's flat (RIM) instead of ending in the air at its top."""
    tan = math.tan(math.radians(deg))
    off = .3 if ya < 1 else 0.0
    line = z0 + (y - ya + off) * tan
    if not brow:
        return line
    yc = ya - off + (RIM - z0) / tan
    half = math.radians(deg) * .5
    lt = BROW_R * math.tan(half)
    y1, y2 = yc - lt * math.cos(math.radians(deg)), yc + lt
    if y <= y1:
        return line
    if y >= y2:
        return RIM
    return RIM - BROW_R + math.sqrt(max(0.0, BROW_R * BROW_R - (y - y2) ** 2))


def slope(name, length, seed, col, ya=.3, yb=SLOPE_RUN, z0=BANK - .05, deg=26.0, step=.5, bounds=None, brow=False):
    """A snow slope's face over the grey slabs (RoyalIcePondBuilder.SnowSlope, their line the top face): from y ya
    (metres behind the wall's face) at z0 up `deg` to yb, a grid 0.5 m along x and up, with broad soft lumps (the
    sheet's snow ground) that never sink under the grey top.
    (12-21, the user in Unity: "이런 부분이 아직 비어 보이고 지금 장터 쪽 눈이 떨어지는 구간이 자연스럽지 않아 구조적으로 잘
    설계해서 자연스럽게 해봐") `bounds(r)` -> (x0, x1) the straight frame's x span of the row at radius r: an end runs on
    round a corner to the wall it meets (the entry cut's and the north yard's walls stand on lines, not radii: their backs
    left open wedges to the sky) or stops on a wing wall. `brow`: past its top the slope rounds over (slope_profile) into
    the festival ground's flat and runs on under the ground's dipped inner edge to r 57, where it sinks under it - the
    ground's edge was a slab lying 1 m proud of the slope's top."""
    tan = math.tan(math.radians(deg))
    yend = BROW_END if brow else yb
    ys = [ya + i * .5 for i in range(int((yend - ya) / .5) + 1)]
    if brow:
        ys = [y for y in ys if y < yb - .6] + [yb - .6 + .25 * i for i in range(int((yend - yb + .6) / .25) + 1)]
    if yend - ys[-1] > .05:
        ys.append(yend)
    else:
        ys[-1] = yend
    spans = [bounds(RB + y) if bounds else (0.0, length) for y in ys]
    nx = max(2, int(max(b - a for a, b in spans) / step) + 1)
    bm = bmesh.new()
    grid = []
    for j, y in enumerate(ys):
        row = []
        xa, xb = spans[j]
        for i in range(nx):
            x = xa + (xb - xa) * i / (nx - 1)
            base = slope_profile(y, ya, z0, deg, brow)
            lump = noise.noise(Vector((x * .35, y * .5, seed))) * .5 + .5
            fine = noise.noise(Vector((x * 1.3, y * 1.6, seed + 9)))
            edge = min(1.0, (y - ya + .3) / 1.2)          # the foot meets the wall's cap smoothly
            z = base + .04 + (.16 * lump + .03 * fine) * edge
            if brow and y > BROW_END - .7:                  # sinks under the ground's edge (dipped 0.3 to r 56.4)
                f = (y - (BROW_END - .7)) / .7
                z = z * (1 - f) + (RIM - .2) * f
            row.append(bm.verts.new((x, y, z)))
        grid.append(row)
    for j in range(len(ys) - 1):
        for i in range(nx - 1):
            bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        if f.normal.z < 0:
            f.normal_flip()
    ob = k.new_object(name, bm, col, slots=("snow",))
    ob.data.shade_smooth()
    p.world_uvs(ob)
    for d in ob.data.uv_layers[0].data:          # the 3 m snow tile stretched to 9 m: over 12 m of slope it repeated
        d.uv = (d.uv[0] / 3.0, d.uv[1] / 3.0)
    return ob


def slope_arc(tag, a0, a1, ya, yb, z0, deg, seed, bounds=None, brow=False):
    """A snow slope alone (the east bank's behind its stone strip, the ice house's drift), bent like the wall."""
    length = math.radians(a0 - a1) * RB
    ob = slope("ip snow slope %s" % tag, length, seed, p.collection(COL), ya, yb, z0, deg,
               bounds=bounds(length) if bounds else None, brow=brow)
    bend([ob], a0)
    return [ob]


def arc(tag, a0, a1, seed, mode="slope", skip=(), bounds=None):
    """The wall from angle a0 to a1 (a0 > a1: clockwise), straight-built then bent. mode:
    "slope" - the 26-degree snow slope rises from the wall's top: gold-ball piers stand 0.8 m over the bank's floor
              (pictures), the tall pillow snow cap, the slope's face;
    "walk"  - a floor the way walks on meets the wall (the entry yard, the north yard, the east bank's strip): the piers
              are pilasters ending under the coping, a low drift on the coping only (feet go through it);
    "vault" - the ice house's pond wall (Z3) stands on it: the wall and its coping, a low drift, no piers.
    `skip`: angle ranges with no drift (the chute passes over the coping there)."""
    col = p.collection(COL)
    rng = random.Random(seed)
    length = math.radians(a0 - a1) * RB
    xs = []
    if mode != "vault":
        n0 = math.ceil(a1 / PIER_EVERY)
        n1 = math.floor(a0 / PIER_EVERY)
        xs = sorted(math.radians(a0 - n * PIER_EVERY) * RB for n in range(n0, n1 + 1))
        xs = [x for x in xs if 1.2 < x < length - 1.2]
    gaps, x = [], 0.0
    for c in xs:
        gaps.append((x, c - PIER_W * .5))
        x = c + PIER_W * .5
    gaps.append((x, length))
    objs = []
    st = w.Stones()
    for xa, xb in gaps:
        if xb - xa < .3:
            continue
        m = w.frame((xa, 0.0), (xb, 0.0))
        st.course_run(m, 0.0, xb - xa, PLINTH0, PLINTH1, rng, 1.4, 2.4, yf=-.1)
        w.tiled_face(st, (xa, 0.0), (xb, 0.0), PLINTH1, COPE0, rng, u0=xa, v0=PLINTH1, bed=False)
        if mode == "slope":
            p.coping(st, (xa, 0.0), (xb, 0.0), COPE0, COPE1, .08, .5, rng, lo=1.2, hi=1.8)
        else:                                              # 5 mm under the floor (z-fighting); back to r 43.31, 3 cm
            # under the yards' flags, which start at 43.28 (12-21, the user in Unity: "바닥과 벽 사이의 틈이 보여" - it
            # stopped at r 43.0 and left a 0.28 m slot down to the water)
            p.coping(st, (xa, 0.0), (xb, 0.0), COPE0, COPE1 - .005, .08, .53, rng, lo=1.2, hi=1.8)
    if mode == "walk":
        for c in xs:                                       # pilasters: interlocked stones, the plinth band, a coping block
            x0, x1 = c - PIER_W * .5, c + PIER_W * .5
            p.span_blocks(st, (x0, -PIER_OUT), (x1, -PIER_OUT), PLINTH0, PLINTH1, .06 + w.STAND, PIER_OUT + PIER_IN, rng)
            w.tiled_pier(st, x0, x1, -PIER_OUT, PIER_IN, PLINTH1, COPE0, rng, v0=PLINTH1)
            # back to r 43.3 like the coping (12-21: it stopped at r 42.85, a slot behind every pilaster)
            p.span_blocks(st, (x0, -PIER_OUT), (x1, -PIER_OUT), COPE0, COPE1 - .005, .06 + w.STAND, PIER_OUT + .53, rng)
    wall = st.obj("ip bank wall %s" % tag, col, bev=w.TBEV)
    objs.append(wall)
    objs.append(mortar_bed("ip bank wall %s bed" % tag, length, PLINTH0, COPE0, col))
    pb = mortar_bed("ip bank plinth %s bed" % tag, length, PLINTH0, PLINTH1, col)
    for v in pb.data.vertices:
        v.co.y -= .1 - w.STAND                  # -0.085: the plinth stones stand 0.1 out, their bed RECESS behind
    objs.append(pb)
    if mode == "slope":
        for i, c in enumerate(xs):
            objs += p.pier("ip bank pier %s %d" % (tag, i), c - PIER_W * .5, c + PIER_W * .5, -PIER_OUT, PIER_IN, PLINTH0,
                           PIER_TOP, seed * 10 + i, col=col, bands=((PLINTH0, PLINTH1, .06 + w.STAND),), v0=PLINTH1)
    # the snow along the wall's top between the piers: centred over the coping's front half (its back in the slope)
    tall = mode == "slope"
    runs = gaps if tall else [(0.0, length)]
    g = 0
    for xa, xb in runs:
        if xb - xa < .6:
            continue
        n = max(1, int((xb - xa) / .13))
        # (12-21 "벽이랑 눈 라인을 맞춰": flush caps) moved back so the front edge stands on the coping's (-0.08), not past it
        pts = [Vector((xa + (xb - xa) * t / n, .22 if tall else .14, COPE1)) for t in range(n + 1)]
        pieces, cur = [], []
        for q in pts:
            ang = a0 - math.degrees(q.x / RB)
            if any(lo <= ang % 360 <= hi for lo, hi in skip):
                if len(cur) > 4:
                    pieces.append(cur)
                cur = []
            else:
                cur.append(q)
        if len(cur) > 4:
            pieces.append(cur)
        if not tall:                                       # tufts, not one roll (12-21 Play: it read as a rope)
            rr = random.Random(seed * 13 + g)
            tufts = []
            for piece in pieces:
                i = 0
                while i < len(piece):
                    n_on = int(rr.uniform(1.2, 3.5) / .13)
                    if n_on > 4:
                        tufts.append(piece[i:i + n_on])
                    i += n_on + int(rr.uniform(.4, 1.8) / .13)
            pieces = [t for t in tufts if len(t) > 4]
        for piece in pieces:
            if tall:
                objs.append(p.snow_along("ip bank snow %s %d" % (tag, g), piece, [Vector((0, 0, 1))] * len(piece), (0, -1, 0),
                                         .56, .42, seed * 7 + g, droop=.22, over=.18, flush=True))
            else:
                objs.append(p.snow_along("ip bank drift %s %d" % (tag, g), piece, [Vector((0, 0, 1))] * len(piece), (0, -1, 0),
                                         .4, .13, seed * 7 + g, droop=.1, over=.08, flush=True))
            g += 1
    if tall:
        objs.append(slope("ip snow slope %s" % tag, length, seed, col, bounds=bounds(length) if bounds else None,
                          brow=True))
    bend(objs, a0)
    return objs


VAULT_HALF = math.degrees((5 * 3.4 + .8) * .5 / 46.5)     # RoyalIcePondTimes.VaultA0/A1 = 44 -+ Deg(Field / 2)
VA0, VA1 = 44.0 - VAULT_HALF, 44.0 + VAULT_HALF
SEGMENTS = [
    # (tag, from, to (clockwise), mode, seed, skip) - RoyalIcePondBuilder.Bowl / EntryYard / NorthYard / EastBank
    ("north", 101.0, VA1, "walk", 3, ()),
    ("vault", VA1, VA0, "vault", 5, ()),
    ("east", VA0, 8.0, "walk", 9, ((11.3, 16.7),)),   # 12-21 Z3: the glaze bridge's deck stones lie on the coping at 14 +- 2.7
    ("south_east", 8.0, -65.0, "slope", 11, ()),
    ("entry", -65.0, -115.0, "walk", 13, ((265.0, 275.0),)),
    ("west", 245.0, 101.0, "slope", 7, ()),
]


# ------------------------------------------------------------------ the rim's joints (12-21)
# The user in Unity (12-21): "이런 부분이 아직 비어 보이고 지금 장터 쪽 눈이 떨어지는 구간이 자연스럽지 않아 구조적으로 잘 설계해서
# 자연스럽게 해봐". The slopes ended on radii in the air: beside the entry cut's walls and the north yard's (which stand on
# lines x = const, so a wedge of sky opened behind each) and where a high slope met a low one (8 degrees: the south-east
# slope beside the east bank's strip; 33 and 55: the ice house's drift beside the east bank's slopes - open triangles up to
# 3.5 m). Now a slope's end runs round to the wall's back (bounds), and each step between two slopes is a stone wing wall
# (the bank's stone, a stepped coping with its snow, a gold-ball pier at its end on the festival ground).
YARD_BACK, NORTH_W_BACK, NORTH_E_BACK = 18.5, -8.4, 24.4    # inside the walls' stones: the snow ends in them
WING_T = .6                                                 # the wing walls' thickness, on their high side
WING_R1 = 62.6                                              # where the low side (26 degrees from r 50) reaches 10.4


def _x_at(a0, a_deg):
    return math.radians(a0 - a_deg) * RB


def _wing_in(r):
    return (WING_T - .08) * RB / r                         # a wing wall's thickness in the straight frame's x


def bounds_west(length):
    """The west slope (245 -> 101): from the entry cut's west wall's back (x -18.5) to the north yard's west wall's (-8.4)."""
    return lambda r: (_x_at(245.0, 180.0 + math.degrees(math.acos(YARD_BACK / r))),
                      _x_at(245.0, min(101.0, math.degrees(math.acos(NORTH_W_BACK / r)))))


def bounds_south_east(length):
    """The south-east slope (8 -> -65): from the 8-degree wing wall to the entry cut's east wall's back (x 18.5)."""
    return lambda r: (_wing_in(r), _x_at(8.0, -math.degrees(math.acos(YARD_BACK / r))))


def bounds_drift(length):
    """The ice house's drift (VA1 -> VA0) between its two wing walls."""
    return lambda r: (_wing_in(r), length - _wing_in(r))


def bounds_east_north(length):
    """The east bank's north slope (61.5 -> VA1): from the north yard's east wall's back (x 24.4)."""
    return lambda r: (_x_at(61.5, math.degrees(math.acos(NORTH_E_BACK / r))), length)


def high_top(r, ya, z0, deg):
    """The top of the snow on a wing wall's high side at r: the slope with its brow (and lumps), then the ground's."""
    y = r - RB
    z = slope_profile(y, ya, z0, deg, True) + .23 if y >= ya else z0
    if r > 56.0:
        z = max(z, RIM + .72 * max(0.0, min(1.0, (r - 56.5) / 8.0)))
    return z


def low_top(r):
    """The floor on a wing wall's low side: the east bank's strip (4.4) to r 50, then its 26-degree slope."""
    return BANK if r < 50.0 else BANK - .05 + (r - 50.0) * SLOPE


def wing_wall(tag, a, side, r0, ya, z0, deg, seed, start_pier):
    """A stone wing wall on the radius at angle a, from r0 to WING_R1 and its end pier: its low face on the line, WING_T
    thick towards `side` (-1 the clockwise side, +1 the other), a coping stepped every 1.5 m 0.25 m over the high side's
    snow with the bank's pillow on each step, the low side's foot drift. Built along x (r - r0) and turned onto the radius."""
    col = p.collection(COL)
    rng = random.Random(seed)
    y_lo, y_hi = 0.0, side * WING_T
    ylo_v, yhi_v = -side, side                            # where each face's viewer stands (y)
    parts = []
    x0 = .85 if start_pier else 0.0
    length = WING_R1 - r0
    n = max(1, int(round((length - x0) / 1.5)))
    xs = [x0 + (length - x0) * i / n for i in range(n + 1)]
    st = w.Stones()

    def face(pa, pb, za, zb, viewer, u0):
        if zb - za < .1:
            return
        d = Vector(pb) - Vector(pa)
        if d.y * viewer[0] - d.x * viewer[1] < 0:      # the viewer must stand on the run's right
            pa, pb = pb, pa
        while True:                                     # no last sliver under 0.15 m (the bottoms are buried: go lower)
            cs = [za + w.ROWS[i % 4] + 3.0 * (i // 4) for i in range(40)]
            last = max(c for c in cs if c < zb - 1e-6)
            if cs.index(last) == 0 or zb - last >= .15:
                break
            za -= .05
        w.tiled_face(st, pa, pb, za, zb, rng, u0=u0)

    tops = []
    for i in range(n):
        xa, xb = xs[i], xs[i + 1]
        rs = [r0 + xa + (xb - xa) * t / 6.0 for t in range(7)]
        top = math.ceil((max(high_top(r, ya, z0, deg) for r in rs) + .25) / .3) * .3   # whole 0.3 m steps
        tops.append(top)
        lo = min(low_top(r) for r in rs) - .12
        hi = min(high_top(r, ya, z0, deg) for r in rs) - .5
        face((xa, y_lo), (xb, y_lo), lo, top - .25, (0.0, ylo_v), xa)
        face((xa, y_hi), (xb, y_hi), max(lo, hi), top - .25, (0.0, yhi_v), xa + .7)
        pa, pb = ((xb, y_lo), (xa, y_lo)) if side < 0 else ((xa, y_lo), (xb, y_lo))   # the low side on the right
        p.coping(st, pa, pb, top - .25, top, .08, WING_T, rng, lo=1.1, hi=1.6)
        if i > 0 and top > tops[i - 1] + .02:          # the riser over the step below, facing the pond
            face((xa, y_lo), (xa, y_hi), tops[i - 1] - .25, top - .25, (-1.0, 0.0), 0.0)
        elif i > 0 and top < tops[i - 1] - .02:
            face((xa, y_lo), (xa, y_hi), top - .25, tops[i - 1] - .25, (1.0, 0.0), 0.0)
    if not start_pier:                                  # the end against the ice house's back
        face((x0, y_lo), (x0, y_hi), low_top(r0) - .12, tops[0] - .25, (-1.0, 0.0), 0.0)
    parts.append(st.obj("ip wing wall %s" % tag, col, bev=w.TBEV))
    ym = (y_lo + y_hi) * .5
    for i in range(n):
        parts.append(p.snow("ip wing wall %s snow %d" % (tag, i), (xs[i] + .05, ym), (xs[i + 1] - .05, ym), WING_T + .16,
                            tops[i], .3, seed * 11 + i, droop=.14, over=.12, col=col, flush=True))
    py0, py1 = sorted((y_lo - side * .2, y_hi + side * .2))
    zf = low_top(WING_R1) - .12
    parts += p.pier("ip wing wall %s pier" % tag, length, length + .85, py0, py1, zf, tops[-1] + .45, seed * 3, col=col,
                    v0=zf)
    if start_pier:
        parts += p.pier("ip wing wall %s bank pier" % tag, 0.0, .85, py0, py1, BANK - .02, tops[0] + .45, seed * 3 + 1,
                        col=col, v0=BANK - .02)
    # the low side's foot: drifts against the wall, on the strip (4.4) and up the 26-degree slope
    runs = []
    if r0 < 50.0:
        runs.append(((x0 + .1, y_lo, BANK), (50.0 - r0, y_lo, BANK), (0, ylo_v), (1.2 if start_pier else 0, 0)))
    xs50 = max(x0, 50.0 - r0)
    runs.append(((xs50, y_lo, low_top(r0 + xs50)), (length - .1, y_lo, low_top(WING_R1 - .1)), (0, ylo_v), (0, 1.4)))
    parts.append(p.drift("ip wing wall %s drift" % tag, runs, .6, .2, seed * 5, col=col))
    t = math.radians(a)
    ca, sa = math.cos(t), math.sin(t)
    for ob in parts:
        for v in ob.data.vertices:
            x, y, z = v.co
            r = r0 + x
            v.co = Vector((C[0] + r * ca - y * sa, C[1] + r * sa + y * ca, z))
        ob.data.update()
    return parts


SLOPE_BOUNDS = {"west": bounds_west, "south_east": bounds_south_east}


def build_ring():
    parts = []
    for tag, a0, a1, mode, seed, skip in SEGMENTS:
        parts += arc(tag, a0, a1, seed, mode, skip, bounds=SLOPE_BOUNDS.get(tag))
    # behind the east bank's stone strip (r 50 on: y 7.3) and the ice house's drift (35 degrees from its roof, 6.6)
    y50 = 50.0 - RB
    parts += slope_arc("east bank south", VA0, 8.0, y50, y50 + SLOPE_RUN - 7.0, BANK - .05, 26.0, 21)
    parts += slope_arc("east bank north", 61.5, VA1, y50, y50 + SLOPE_RUN - 7.0, BANK - .05, 26.0, 23,
                       bounds=bounds_east_north)
    parts += slope_arc("ice house drift", VA1, VA0, y50, y50 + 5.0, 6.6 - .05, 35.0, 25, bounds=bounds_drift, brow=True)
    # the wing walls: on the clockwise side of 8 (the south-east slope's end), inside the drift at VA0 and VA1
    parts += wing_wall("8", 8.0, -1, RB + .55, .3, BANK - .05, 26.0, 71, True)
    parts += wing_wall("vault south", VA0, 1, 49.6, y50, 6.6 - .05, 35.0, 73, False)
    parts += wing_wall("vault north", VA1, -1, 49.6, y50, 6.6 - .05, 35.0, 75, False)
    return parts


# ------------------------------------------------------------------ stills

def context():
    """For stills only: the water, the ice band (r 20 - 35) as plain ice, the festival ground at the rim."""
    c = p.collection("ip context")
    bm = bmesh.new()
    bmesh.ops.create_circle(bm, cap_ends=True, segments=128, radius=60)
    bmesh.ops.translate(bm, verts=bm.verts, vec=Vector((C[0], C[1], WATER)))
    water = k.new_object("ctx water", bm, c, slots=("ice",))
    mat = bpy.data.materials.new("ctx water")
    mat.use_nodes = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (.01, .11, .17, 1)
    bsdf.inputs["Roughness"].default_value = .08
    water.data.materials[0] = mat
    bm = bmesh.new()
    segs = 80
    for i in range(segs):
        for ra, rb in ((20, 35),):
            a = math.radians(150 + 122 * i / segs)
            b = math.radians(150 + 122 * (i + 1) / segs)
            vs = [bm.verts.new((C[0] + r * math.cos(t), C[1] + r * math.sin(t), 0.0)) for r, t in ((ra, a), (rb, a), (rb, b), (ra, b))]
            bm.faces.new(vs)
    band = k.new_object("ctx band", bm, c, slots=("ice",))
    p.world_uvs(band)
    bm = bmesh.new()                              # the festival ground: a ring from the slope's top out (not over the pond)
    ring = []
    for i in range(128):
        t = 2 * math.pi * i / 128
        ring.append([bm.verts.new((C[0] + r * math.cos(t), C[1] + r * math.sin(t), RIM + .02)) for r in (RB + SLOPE_RUN - .2, 120)])
    for i in range(128):
        a, b = ring[i], ring[(i + 1) % 128]
        bm.faces.new((a[0], a[1], b[1], b[0]))
    ground = k.new_object("ctx ground", bm, c, slots=("snow",))
    p.world_uvs(ground)


def polar(r, deg, z):
    a = math.radians(deg)
    return (C[0] + r * math.cos(a), C[1] + r * math.sin(a), z)


def stills():
    os.makedirs(OUT, exist_ok=True)
    context()
    k.preview_materials()
    sc, cam = k.still_setup(1200, 900, 35)
    k.neutral_light(sc)
    sheet = k.sheet("A01")
    shots = [
        # (name, eye, target, lens, reference (png, crop box or None))
        ("bank_from_the_band", polar(27.5, 238.0, 2.4), polar(43.0, 186.0, 3.0), 24, (k.exact("03"), None)),
        ("bank_wall_close", polar(33.0, 200.0, 2.0), polar(43.0, 190.0, 2.6), 30, (sheet, (10, 400, 370, 660))),
        ("bank_pier_close", polar(37.0, 182.0, 3.2), polar(43.0, 179.4, 3.6), 32, (sheet, (1070, 340, 1265, 660))),
        ("bank_from_the_ice_far", polar(8.0, 215.0, 3.0), polar(43.0, 175.0, 4.0), 30, (k.exact("03"), None)),
        # the whole ring (12-21 "전체"): from over the entry, the north yard's edge, the east strip, the ice house's front
        ("ring_from_the_entry", (0.0, 8.0, 14.0), (0.0, 80.0, 2.0), 22, (k.exact("02"), None)),
        ("north_yard_edge", polar(47.0, 100.0, 6.2), polar(43.0, 62.0, 4.4), 26, (k.exact("02"), None)),
        ("east_strip_and_vault", polar(46.5, 4.0, 6.4), polar(45.0, 40.0, 4.0), 24, (k.exact("08"), None)),
    ]
    for name, eye, target, lens, ref in shots:
        cam.data.lens = lens
        cam.location = Vector(eye)
        cam.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
        render = os.path.join(OUT, "render_%s.png" % name)
        sc.render.filepath = render
        bpy.ops.render.render(write_still=True)
        png, crop_box = ref
        if crop_box is not None:
            png = k.crop(png, crop_box, os.path.join(OUT, "ref_%s.png" % name))
        k.compare(png, render, os.path.join(OUT, "compare_%s.png" % name))
        print("IP_STILL", name)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    if "sample" in args:
        parts = arc("west", 215.0, 160.0, 7)
    else:
        parts = build_ring()
    print("IP_BANK", len(parts), "objects", k.tris(parts), "tris")
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    if "export" in args:
        print("IP_EXPORT", k.export(COL, "ip_bank", "Bank", lod=False))
    if "stills" in args:
        stills()


if __name__ == "__main__":
    main()
