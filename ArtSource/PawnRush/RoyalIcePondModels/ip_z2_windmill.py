"""Zone 2: the windmill on the west bank and the skating yard's mast (R1120 step 6, 2026-12-21) - sheet IP_A07 (the
round mill tower, the shingle cap with its gold axle boss, a striped sail with its ladder) and the exact concept IPX_04.

    blender -b --factory-startup --python ip_z2_windmill.py [-- stills] [-- export]

Builder numbers: the mill at P(48.5, 180) on the snow slope, its base y = BankY + (48.5 - 42.7) tan 26 = 7.229 (Z1: the
slope there is 7.2 - 7.4 with its snow lumps, so the tower's foot is buried from 1 m under it); the grey body a box
+-1.5 from -0.5 to +6, the roof a cone 4 wide and 2 high on +6; "IP windmill hub" at mill + (1.8, 5, 0) turned
Euler(0, 90, 0), "IP windmill sails" under it turns about its local z, four sails 0.8 x 4.6 centred 2.5 out. The mast
"IP skating yard mast" 0.3 square from the ice's 0 to 9 at P(36.5, 179.2), its brass lantern ring 1.2 wide at 5.4 (its
pennant is cloth: Unity later).

Models:
  ip_z2_windmill        (frame)                    the round stone tower, door, windows, the shingle cap, axle boss
  ip_z2_windmill_sails  on "IP windmill sails"     four sails: striped boards, ladders, wooden roots, the gold boss
  ip_z2_mast            (frame)                    the mast, its stone foot at the water, the gold ring and top
No lights or glass that glows: the windows are dark iron panes; the lantern ring carries unlit iron lanterns.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ip_kit as k   # noqa: E402
import ip_walls as w   # noqa: E402
import ip_parts as p   # noqa: E402
import ip_z2_common as z   # noqa: E402
import bpy, bmesh   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

COL, COL_SAILS, COL_MAST = "ip z2 windmill", "ip z2 windmill sails", "ip z2 mast"
p.DEFAULT = COL
BLEND = os.path.join(HERE, "ip_z2_windmill.blend")

MX, MY = -48.5, 64.0
BASEY = 4.4 + (48.5 - 42.7) * math.tan(math.radians(26.0))
RT = 1.5                       # the tower's face (the grey box's half width)
EAVE, ROOFH, ROOFR = BASEY + 6.0, 2.0, 1.7     # the cap stops inside the sails' sweep (x 1.73)
HUB = (MX + 1.8, BASEY + 5.0, MY)        # builder (x, y, z)
MAST = (36.5 * math.cos(math.radians(179.2)), 64.0 + 36.5 * math.sin(math.radians(179.2)))   # Blender (x, y)
MASTH = 9.0


def sails_frame():
    return z.host_frame(HUB, *z.yaw_axes(90.0))


def mill(dx, dy, h):
    """A point on the mill: dx east, dy north of its centre (Blender), h above its base."""
    return Vector((MX + dx, MY + dy, BASEY + h))


def tube(bm, a, b, r, segs=10):
    a, b = Vector(a), Vector(b)
    d = b - a
    c = bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r, radius2=r, depth=d.length)
    rot = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix().to_4x4()
    bmesh.ops.transform(bm, verts=c["verts"], matrix=Matrix.Translation((a + b) * .5) @ rot)


def annulus(bm, M, r0, r1, z0, z1, segs):
    """A flat ring r0..r1 about local z from z0 to z1 (closed, outward winding), transformed by M."""
    rings = []
    for r, zz in ((r1, z0), (r1, z1), (r0, z1), (r0, z0)):
        rings.append([bm.verts.new(M @ Vector((r * math.cos(2 * math.pi * i / segs), r * math.sin(2 * math.pi * i / segs), zz)))
                      for i in range(segs)])
    for j in range(4):
        A, Bq = rings[j], rings[(j + 1) % 4]
        for i in range(segs):
            n = (i + 1) % segs
            bm.faces.new((A[i], A[n], Bq[n], Bq[i]))


def ball(bm, c, r, u=12, v=8):
    s = bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v, radius=r)
    bmesh.ops.translate(bm, verts=s["verts"], vec=Vector(c))


def box(bm, lo, hi, m=None):
    """An axis box lo..hi (local), transformed by m."""
    b = bmesh.ops.create_cube(bm, size=1.0)
    lo, hi = Vector(lo), Vector(hi)
    mat = Matrix.Translation((lo + hi) * .5) @ Matrix.Diagonal((*(hi - lo), 1.0))
    if m is not None:
        mat = m @ mat
    bmesh.ops.transform(bm, verts=b["verts"], matrix=mat)


def face_matrix(deg, h, r):
    """Local frame on the tower's face at angle deg (0 = east, to the pond), height h, radius r: x across (to the
    left seen from outside), y up, z out."""
    a = math.radians(deg)
    out = Vector((math.cos(a), math.sin(a), 0))
    across = Vector((-math.sin(a), math.cos(a), 0))
    m = Matrix.Identity(4)
    m.col[0][:3] = across
    m.col[1][:3] = (0, 0, 1)
    m.col[2][:3] = out
    m.col[3][:3] = mill(0, 0, h) + out * r
    return m


def arch_outline(wd, h0, h1, n=10):
    """(x, y) of an arched opening wd wide from h0 to h1 (round head)."""
    rr = wd * .5
    pts = [(-rr, h0), (rr, h0)]
    for i in range(n + 1):
        t = math.pi * i / n
        pts.append((rr * math.cos(t), h1 - rr + rr * math.sin(t)))
    return pts


def arch_ring(rr, h0, sp, off0, off1, n_head, jambs=1):
    """Outlines of a band round an arched opening (half width rr, sill h0, spring sp): from off0 to off1 beyond the
    opening's edge; n_head pieces round the head (voussoirs), `jambs` pieces up each side."""
    out = []
    for i in range(n_head):
        t0, t1 = math.pi * i / n_head, math.pi * (i + 1) / n_head
        e = .006 if n_head < 10 else 0.0
        a, b = t0 + e, t1 - e
        out.append([((rr + off0) * math.cos(a), sp + (rr + off0) * math.sin(a)),
                    ((rr + off1) * math.cos(a), sp + (rr + off1) * math.sin(a)),
                    ((rr + off1) * math.cos(b), sp + (rr + off1) * math.sin(b)),
                    ((rr + off0) * math.cos(b), sp + (rr + off0) * math.sin(b))])
    for side in (-1, 1):
        for j in range(jambs):
            y0 = h0 + (sp - h0) * j / jambs + (.006 if jambs > 1 else 0.0)
            y1 = h0 + (sp - h0) * (j + 1) / jambs - (.006 if jambs > 1 else 0.0)
            x0, x1 = side * (rr + off0), side * (rr + off1)
            q = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
            out.append(q if side > 0 else list(reversed(q)))
    return out


def slab(bm, outline, z0, z1, m):
    """An extruded flat outline (x, y) from local z0 to z1, transformed by m."""
    vs0 = [bm.verts.new(m @ Vector((x, y, z0))) for x, y in outline]
    vs1 = [bm.verts.new(m @ Vector((x, y, z1))) for x, y in outline]
    bm.faces.new(list(reversed(vs0)))
    bm.faces.new(vs1)
    n = len(outline)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((vs0[i], vs0[j], vs1[j], vs1[i]))


# ------------------------------------------------------------------ the tower

def tower():
    """The sheet's round mill: a plinth of whole stones from under the snow, the round tower in the map's wall standard
    (painted joints, 5 mm gaps), a cornice of whole stones under the cap."""
    rng = random.Random(48)
    st = w.Stones()
    z.drum(st, RT, BASEY - 1.0, BASEY + 5.74, rng, v0=BASEY - 1.0, centre=(MX, MY))
    z.ring_blocks(st, RT + .2, .4, BASEY - 1.0, BASEY + .42, rng, lo=.9, hi=1.3, centre=(MX, MY))
    z.ring_blocks(st, RT + .14, .34, BASEY + 5.72, BASEY + 6.02, rng, lo=.8, hi=1.2, centre=(MX, MY))
    out = [st.obj("ip z2 windmill tower", z.collection(COL), bev=w.TBEV)]
    # (12-21, the user via Z1 "눈 둔덕도 적용 해") the map's drift (p.drift's cross-section: a rounded shoulder leaning on
    # the wall, a tail feathering into the floor, h (1 - s)^2 (1 + 1.2 s)) laid round the tower, not in straight runs - the
    # rod of snow on the plinth's ledge is gone. Only the uphill half (100 - 245 degrees: where the wind piles it; the
    # downhill side's floor falls away), stopping short of the door (south); it rests on the plinth's ledge where that
    # shows and on the slope beyond, and swells and shrinks along the wall.
    from mathutils import noise
    bm = bmesh.new()
    a0, a1, H, reach = 100.0, 245.0, .42, .75
    na, ns = 74, 9
    rows = []
    for i in range(na + 1):
        a = a0 + (a1 - a0) * i / na
        t = math.radians(a)
        c, s_ = math.cos(t), math.sin(t)
        q = Vector((c * 2.0, s_ * 2.0, 5.3))
        sw = .75 + .45 * (.5 + .5 * noise.noise(q * 1.3))
        rw = .8 + .4 * (.5 + .5 * noise.noise(q * 1.1 + Vector((0, 0, 7))))
        e = min(1.0, (a - a0) / 14.0, (a1 - a) / 14.0)
        e = math.sin(.5 * math.pi * max(0.0, e))
        row = []
        for j in range(ns + 1):
            u = j / ns
            r = RT - .05 + (.2 + reach * rw * e) * u
            x, y = MX + r * c, MY + r * s_
            fl = max(slope_y(x, y), BASEY + .42 if r < 1.72 else -9.0)
            hh = H * sw * e * (1 - u) ** 2 * (1 + 1.2 * u)
            row.append(bm.verts.new((x, y, fl + hh - .015 + .01 * noise.noise(Vector((x, y, 0)) * 6.0))))
        rows.append(row)
    for A, Bq in zip(rows, rows[1:]):
        for j in range(ns):
            bm.faces.new((A[j], Bq[j], Bq[j + 1], A[j + 1]))
    p._up(bm)
    dob = k.new_object("ip z2 windmill foot drift", bm, z.collection(COL), slots=("snow",))
    dob.data.shade_smooth()
    p.world_uvs(dob)
    out.append(dob)
    # a few low patches of snow on the slope round it, each laid on the slope
    bm = bmesh.new()
    for j, (r, a, rx, ry, hh) in enumerate(((2.9, 150.0, .9, .5, .05), (3.4, 215.0, 1.1, .6, .045), (2.6, 60.0, .6, .4, .04),
                                            (3.1, 300.0, .7, .45, .035))):
        t = math.radians(a)
        cx, cy = MX + r * math.cos(t), MY + r * math.sin(t)
        tmp = bmesh.new()
        p.patch_into(tmp, 0.0, 0.0, 0.0, rx, ry, hh, 490 + j, angle=t + math.pi * .5)
        rad = Vector((cx, cy - 64.0, 0.0)).normalized()
        g = math.tan(math.radians(26.0))
        nrm = Vector((-g * rad.x, -g * rad.y, 1.0)).normalized()
        rot = Vector((0, 0, 1)).rotation_difference(nrm).to_matrix().to_4x4()
        bmesh.ops.transform(tmp, verts=tmp.verts, matrix=Matrix.Translation((cx, cy, slope_y(cx, cy))) @ rot)
        me = bpy.data.meshes.new("tmp patch")
        tmp.to_mesh(me)
        tmp.free()
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
    p._up(bm)
    pob = k.new_object("ip z2 windmill snow patches", bm, z.collection(COL), slots=("snow",))
    pob.data.shade_smooth()
    p.world_uvs(pob)
    out.append(pob)
    return out


def slope_y(x, y):
    """The bank's snow slope (Z1): 26 degrees up from the bank's walk (r 42.7, 4.4) to the rim (r 55)."""
    return 4.4 + (min(math.hypot(x, y - 64.0), 55.0) - 42.7) * math.tan(math.radians(26.0))


def door_and_windows():
    """South (the snow level with the base): an arched plank door with a stone surround and a gold ring; two arched windows (dark iron
    panes, a wooden frame and cross) facing the pond, high."""
    wood, stone, gold, iron, frost = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()
    snow_sills = []
    face = RT + w.STAND
    m = face_matrix(-90.0, 0.0, face - .12)
    # the door: five planks in an arched outline
    wd, h0, h1 = 1.0, .42, 2.25
    slab(wood, arch_outline(wd, h0, h1, 12), 0.0, .17, m)
    for x in (-.3, -.1, .1, .3):                                         # the planks' seams
        box(iron, (x - .006, h0 + .04, .165), (x + .006, h1 - .16 - .2 * (abs(x) > .2), .172), m)
    ball(gold, m @ Vector((.3, h0 + .95, .22)), .05)
    tube(gold, m @ Vector((.3, h0 + .95, .2)), m @ Vector((.3, h0 + .95, .25)), .07, 12)
    # its stone surround: voussoirs round the head, jambs
    rr = wd * .5
    for i in range(7):
        t0, t1 = math.pi * i / 7, math.pi * (i + 1) / 7
        outline = []
        for t in (t0 + .02, t1 - .02):
            outline.append((rr * math.cos(t), h1 - rr + rr * math.sin(t)))
        for t in (t1 - .02, t0 + .02):
            outline.append(((rr + .2) * math.cos(t), h1 - rr + (rr + .2) * math.sin(t)))
        slab(stone, outline, 0.0, .2, m)
    for side in (-1, 1):
        for y0, y1 in ((h0, h0 + .62), (h0 + .64, h1 - rr - .02)):
            x0, x1 = side * rr, side * (rr + .2)
            box(stone, (min(x0, x1), y0, 0.0), (max(x0, x1), y1, .2), m)
    box(stone, (-rr - .25, h0 - .08, 0.0), (rr + .25, h0, .24), m)      # the step
    # the windows (12-21, the user: "창문 더 다듬어 안에 배경은 검은 색을 좀 더 다듬어"), as the sheet's: a stone
    # surround of voussoirs, jambs and a projecting sill; a stone reveal 0.16 deep; a wooden frame in the reveal with
    # a cross of glazing bars (one upright, two across); behind, each pane its own dark bevelled iron plate (the
    # glass, not lit) with a rim of frost in its lower corners, so the dark reads as panes set in a frame, not a hole
    for deg in (-25.0, 35.0):
        mw = face_matrix(deg, 0.0, face - .1)
        ww, w0, w1 = .62, 3.1, 4.1
        rr2 = ww * .5
        sp = w1 - rr2                                   # the arch's spring line
        F0, Z0 = .3, .12      # the window's front and its panes (local z; the stones' face is at .1, the stones are solid,
                              # so the window stands out of the face: a deep stone frame round panes laid on the wall)
        for piece in arch_ring(rr2, w0, sp, 0.0, .1, 7, jambs=2):          # the stone surround
            slab(stone, piece, .08, F0, mw)
        for piece in arch_ring(rr2, w0, sp, -.035, 0.0, 12, jambs=1):      # the reveal (the opening's sides)
            slab(stone, piece, Z0, F0, mw)
        box(stone, (-rr2 - .14, w0 - .1, .08), (rr2 + .14, w0, F0 + .08), mw)        # the sill
        for piece in arch_ring(rr2 - .035, w0, sp, -.05, 0.0, 12, jambs=1):  # the wooden frame
            slab(wood, piece, Z0 + .02, Z0 + .09, mw)
        ri = rr2 - .085
        bars_x, bars_y = (0.0,), (w0 + .32, w0 + .62)
        box(wood, (-.022, w0, Z0 + .03), (.022, sp + ri, Z0 + .075), mw)
        for y in bars_y:
            box(wood, (-ri, y - .02, Z0 + .03), (ri, y + .02, Z0 + .075), mw)
        opening = arch_outline(2 * ri, w0, sp + ri, 16)
        cells_y = [w0] + list(bars_y) + [sp + ri + .01]
        for xa, xb in ((-ri, 0.0), (0.0, ri)):
            for ya, yb in zip(cells_y, cells_y[1:]):
                cell = opening
                for fn in (lambda q, a=xa: q[0] - (a + .025), lambda q, b=xb: (b - .025) - q[0],
                           lambda q, a=ya: q[1] - (a + .025), lambda q, b=yb: (b - .025) - q[1]):
                    cell = z._clip(cell, fn)
                if len(cell) < 3:
                    continue
                slab(iron, cell, Z0 - .01, Z0 + .03, mw)
                # frost in the pane's lower outer corner: a small rounded wedge of snow
                cx_ = xb - .06 if xa == 0.0 else xa + .06
                if ya == w0:                             # the bottom panes only: a thin crust of frost in the corner
                    for (fx, fy, fr) in ((cx_, ya + .05, .05), (cx_ * .55, ya + .035, .035)):
                        sph = bmesh.ops.create_uvsphere(frost, u_segments=12, v_segments=6, radius=fr)
                        bmesh.ops.transform(frost, verts=sph["verts"], matrix=mw @ Matrix.Translation((fx, fy, Z0 + .03))
                                            @ Matrix.Diagonal((1.0, .8, .25, 1.0)))
        p_cs = [mw @ Vector((x, w0 + .005, F0 - .02)) for x in (-rr2 - .1, rr2 + .1)]
        out = mw.to_3x3() @ Vector((0, 0, 1))
        snow_sills.append((p_cs, out))
    return [z.obj("ip z2 windmill door", wood, COL, "wood", bev=.012),
            z.obj("ip z2 windmill surrounds", stone, COL, "stone", bev=.012, uvs="world"),
            z.obj("ip z2 windmill knob", gold, COL, "gold", uvs="world"),
            z.obj("ip z2 windmill irons", iron, COL, "iron", bev=.008, uvs="world"),
            z.obj("ip z2 windmill frost", frost, COL, "snow", uvs="world")] + [
            p.snow("ip z2 windmill sill snow %d" % i, a.to_2d(), b.to_2d(), .2, a.z, .07, 490 + i, col=z.collection(COL),
                   flush=True)  # (12-21, the user via Z1: "벽이랑 눈 라인을 맞춰") flush caps: they stand on their ledge, no overhang or curl under
            for i, ((a, b), o) in enumerate(snow_sills)]


# ------------------------------------------------------------------ the cap

T_EDGES = (1.3, .92, .55)


def cap_z(r):
    """The cap: a cone from the eave (r 1.85) to the top, with the sheet's three overlapping shingle steps."""
    base = EAVE + .05 + (ROOFR - r) / ROOFR * ROOFH
    step = sum(.085 * max(0.0, min(1.0, (e - r) / .04 + .5)) for e in T_EDGES)
    return base + step


def cap():
    """The shingle cone (IP | shingle) in 16 sectors (u across a sector, v down the slope: the scallops hang down), a
    thin wooden eave ring, the gold finial; the gold axle boss on the east side where the sails' shaft comes out."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    rs = [.12 + .1 * i for i in range(18)] + [ROOFR]
    for e in T_EDGES:
        rs += [e - .04 + .02 * i for i in range(5)]
    rs = sorted(set(round(r, 3) for r in rs if .12 <= r <= ROOFR))
    slope = math.hypot(1.0, ROOFH / ROOFR)
    for j in range(16):
        a0, a1 = 22.5 * j, 22.5 * (j + 1)
        ac = math.radians((a0 + a1) * .5)
        grid = []
        for r in rs:
            row = []
            for i in range(5):
                a = math.radians(a0 + (a1 - a0) * i / 4)
                q = Vector((MX + r * math.cos(a), MY + r * math.sin(a), cap_z(r)))
                row.append((bm.verts.new(q), ((a - ac) * r * .9, (ROOFR - r) * slope * .9)))
            grid.append(row)
        for ri in range(len(rs) - 1):
            for i in range(4):
                q = (grid[ri][i], grid[ri][i + 1], grid[ri + 1][i + 1], grid[ri + 1][i])
                f = bm.faces.new([v for v, _ in q])
                for lp, (_, t) in zip(f.loops, q):
                    lp[uvl].uv = t
    bm.normal_update()
    for f in bm.faces:
        if f.normal.z < 0:
            f.normal_flip()
    roof = k.new_object("ip z2 windmill cap", bm, z.collection(COL), slots=("shingle",))
    roof.data.shade_smooth()
    bm = bmesh.new()
    z.arc_band(bm, RT - .05, ROOFR, EAVE - .02, EAVE + .06, segs=64, centre=(MX, MY))
    eave = z.obj("ip z2 windmill eave", bm, COL, "wood", bev=.015)
    top = cap_z(.12)
    prof = [(0.0, top - .1), (.34, top - .1), (.36, top - .04), (.3, top + .02), (.2, top + .04), (.2, top + .1),
            (.14, top + .14), (.1, top + .2), (.13, top + .25), (.13, top + .29), (.08, top + .32), (.1, top + .36),
            (.18, top + .42), (.22, top + .52), (.21, top + .62), (.16, top + .7), (.08, top + .75), (0.0, top + .76)]
    bm = k.lathe(prof, segments=20)
    bmesh.ops.translate(bm, verts=bm.verts, vec=Vector((MX, MY, 0)))
    # the axle boss (sheet: a gold collar on the cap's side with the axle coming out): a plate on the tower, a housing
    hub = z.B(HUB)
    tube(bm, mill(RT - .25, 0, 5.0), hub - Vector((.45, 0, 0)), .24, 20)
    tube(bm, mill(RT - .05, 0, 5.0), mill(RT + .12, 0, 5.0), .46, 24)
    for i in range(10):
        t = 2 * math.pi * i / 10
        ball(bm, mill(RT + .13, .37 * math.cos(t), 5.0 + .37 * math.sin(t)), .035, 8, 5)
    tube(bm, hub - Vector((.5, 0, 0)), hub - Vector((.4, 0, 0)), .3, 20)
    tube(bm, hub - Vector((.42, 0, 0)), hub - Vector((.1, 0, 0)), .1, 16)
    fin = z.obj("ip z2 windmill gold", bm, COL, "gold", uvs="world")
    return [roof, eave, fin]


# ------------------------------------------------------------------ the sails (built in the sails' own frame)

def sails():
    """Four sails as the sheet's: a striped board (IP | stripe, rigid - not cloth), a wooden ladder along its leading
    edge, a wooden root with gold rivets, and the gold boss in the middle. Built in "IP windmill sails"' frame (sail k
    along local y turned 90 k about local z, front = local +z = east)."""
    F = sails_frame()
    U = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))   # Unity-local (x, y, z) -> the frame's (x, z, y)
    board, wood, gold = bmesh.new(), bmesh.new(), bmesh.new()
    uvl = board.loops.layers.uv.new("UVMap")
    for kk in range(4):
        R = F @ Matrix.Rotation(math.radians(90.0 * kk), 4, "Y") @ U
        # the board, wider at the tip, its stripes across it
        y0, y1 = .62, 4.8
        pts = [(-.21, y0, .45), (.1, y0, .45), (.46, y1, .52), (-.21, y1, .52)]   # the sheet's taper: narrow at the root
        for zf in (.0,):
            vs_f = [board.verts.new(R @ Vector((x, y, .03))) for x, y, _ in pts]
            vs_b = [board.verts.new(R @ Vector((x, y, -.03))) for x, y, _ in pts]
            uvs = [(y * .42, x * .5) for x, y, _ in pts]     # about four pink bands down a sail, as the sheet
            fa = board.faces.new(vs_f)
            fb = board.faces.new(list(reversed(vs_b)))
            for f, vs in ((fa, vs_f), (fb, list(reversed(vs_b)))):
                for lp in f.loops:
                    i = (vs_f if f is fa else vs_b).index(lp.vert)
                    lp[uvl].uv = uvs[i]
            for i in range(4):
                j = (i + 1) % 4
                f = board.faces.new((vs_f[i], vs_b[i], vs_b[j], vs_f[j]))
                for lp, q in zip(f.loops, (uvs[i], uvs[i], uvs[j], uvs[j])):
                    lp[uvl].uv = (q[0], q[1] + .05)
        # the ladder: two rails and rungs on the leading edge, from the board's foot
        for x0 in (-.4, -.24):
            box(wood, (x0, .6, -.05), (x0 + .06, 4.85, .05), R)
        for i in range(14):
            y = .75 + .3 * i
            box(wood, (-.36, y - .025, -.03), (-.22, y + .025, .03), R)
        # (12-21, the user: "여기 모양이 부자연스러워" - four square roots met in a block) the stock: one wooden beam behind
        # the board from inside the round hub to near the tip, and at the board's foot the sheet's gold bracket with rivets
        box(wood, (-.19, .25, -.11), (-.03, 4.5, -.03), R)
        box(gold, (-.42, .56, -.12), (.12, .66, .055), R)
        for x in (-.33, -.11, .05):
            ball(gold, R @ Vector((x, .61, .06)), .025, 8, 5)
    # the hub: a round wooden drum the stocks run into, a gold rim, the gold boss with rivets and a ball
    FU = F @ U
    tube(wood, FU @ Vector((0, 0, -.16)), FU @ Vector((0, 0, .02)), .46, 28)
    for z0_, z1_ in ((-.17, -.11), (-.01, .05)):                       # gold hoops round the drum's edges
        annulus(gold, FU, .4, .49, z0_, z1_, 32)
    for kk in range(12):
        a = math.radians(15 + 30 * kk)
        ball(gold, FU @ Vector((.445 * math.cos(a), .445 * math.sin(a), .05)), .024, 8, 5)
    tube(gold, FU @ Vector((0, 0, 0)), FU @ Vector((0, 0, .14)), .28, 24)
    tube(gold, FU @ Vector((0, 0, .14)), FU @ Vector((0, 0, .24)), .2, 20)
    ball(gold, FU @ Vector((0, 0, .29)), .12, 14, 9)
    for kk in range(8):
        a = math.radians(22.5 + 45 * kk)
        ball(gold, FU @ Vector((.24 * math.cos(a), .24 * math.sin(a), .14)), .025, 8, 5)
    board.normal_update()
    z.outward(board, recalc=False)
    sob = k.new_object("ip z2 windmill sail boards", board, z.collection(COL_SAILS), slots=("stripe",))
    return [sob, z.obj("ip z2 windmill sail ladders", wood, COL_SAILS, "wood", bev=.01),
            z.obj("ip z2 windmill sail gold", gold, COL_SAILS, "gold", uvs="world")]


# ------------------------------------------------------------------ the mast

def mast():
    """The skating yard's mast (IPX_04's pole at the lane): a round wooden pole over the grey 0.3 square, tapering, with
    iron bands; a stone foot at the water; the gold ring at 5.4 (the grey's 1.2 wide) on four spokes with six small
    unlit iron lanterns; a gold collar and ball on top (the pennant's hoist stays grey: cloth)."""
    cx, cy = MAST
    rng = random.Random(36)
    st = w.Stones()
    for z0, z1, a in ((-.9, -.4, 0.0), (-.4, .1, 25.0)):      # two courses of whole round stones (too small for the tile)
        z.ring_blocks(st, .46, .3, z0, z1, rng, lo=.5, hi=.7, a_start=a, centre=(cx, cy))
    z.ring_blocks(st, .56, .34, .1, .3, rng, lo=.45, hi=.65, centre=(cx, cy))
    foot = st.obj("ip z2 mast foot", z.collection(COL_MAST), bev=w.TBEV)
    wood, iron, gold = bmesh.new(), bmesh.new(), bmesh.new()
    pole = k.lathe([(0.0, .28), (.19, .28), (.18, 3.0), (.165, 6.0), (.15, 8.7), (0.0, 8.7)], segments=16)
    bmesh.ops.translate(pole, verts=pole.verts, vec=Vector((cx, cy, 0)))
    for y in (.6, 2.2, 3.8, 7.0):
        r = .19 - .04 * y / 8.7 + .015
        tube(iron, (cx, cy, y - .06), (cx, cy, y + .06), r, 16)
    ring_y = MASTH * .6
    bm = bmesh.new()
    z.arc_band(bm, .54, .62, ring_y - .06, ring_y + .06, segs=48, centre=(cx, cy))
    tube(gold, (cx, cy, ring_y - .12), (cx, cy, ring_y + .12), .2, 16)
    for d in range(4):
        a = math.radians(45 + 90 * d)
        tube(gold, (cx, cy, ring_y), (cx + .58 * math.cos(a), cy + .58 * math.sin(a), ring_y), .025, 8)
    for d in range(6):
        a = math.radians(60 * d)
        q = Vector((cx + .58 * math.cos(a), cy + .58 * math.sin(a), ring_y))
        tube(iron, q, q - Vector((0, 0, .14)), .012, 6)
        box(iron, (-.07, -.07, -.36), (.07, .07, -.14), Matrix.Translation(q))
        tube(gold, q - Vector((0, 0, .14)), q - Vector((0, 0, .1)), .09, 10)
        tube(gold, q - Vector((0, 0, .4)), q - Vector((0, 0, .36)), .09, 10)
    tube(gold, (cx, cy, 8.62), (cx, cy, 8.82), .2, 16)
    ball(gold, (cx, cy, 9.0), .2, 16, 10)
    parts = [foot, z.obj("ip z2 mast pole", pole, COL_MAST, "wood"),
             z.obj("ip z2 mast irons", iron, COL_MAST, "iron", uvs="world"),
             z.obj("ip z2 mast ring", bm, COL_MAST, "gold", uvs="world"),
             z.obj("ip z2 mast gold", gold, COL_MAST, "gold", uvs="world")]
    return parts


def build():
    z.clear()
    stat = tower() + door_and_windows() + cap()
    sl = sails()
    ms = mast()
    return stat, sl, ms


def slope_context():
    """Stills only: the snow slope from the bank's walk (r 42.7, 4.4) up 26 degrees to the rim (r 55), the water."""
    z.context(band=False, ground=False)
    c = z.collection("ip z2 context")
    prof = []
    bm = bmesh.new()
    rows = []
    for r in (42.7, 55.0, 80.0):
        y = 4.4 + (min(r, 55.0) - 42.7) * math.tan(math.radians(26.0))
        rows.append([bm.verts.new((r * math.cos(math.radians(a)), 64 + r * math.sin(math.radians(a)), y)) for a in range(120, 241, 4)])
    for A, Bq in zip(rows, rows[1:]):
        for i in range(len(A) - 1):
            bm.faces.new((A[i], A[i + 1], Bq[i + 1], Bq[i]))
    ob = k.new_object("ctx slope", bm, c, slots=("snow",))
    p.world_uvs(ob)


def stills():
    slope_context()
    sc, cam = z.setup(1200, 900, 35)
    a07 = k.sheet("A07")
    shots = [
        ("windmill_sheet", mill(10.0, -6.5, 4.0), mill(0, 0, 4.2), 32, a07, (760, 380, 1536, 800)),
        ("windmill_front", mill(1.5, -7.5, 2.0), mill(0, 0, 2.4), 35, None, None),
        ("window_close", mill(4.2 * math.cos(math.radians(30)), 4.2 * math.sin(math.radians(30)), 3.7),
         mill(1.5 * math.cos(math.radians(35)), 1.5 * math.sin(math.radians(35)), 3.6), 40, a07, (790, 210, 1000, 340)),
        ("sail_sheet", mill(16.0, 0.0, 5.0), mill(1.8, 0, 5.0), 40, a07, (1290, 180, 1510, 790)),
        ("sail_hub", mill(5.6, -1.6, 5.4), mill(1.8, 0, 5.0), 45, None, None),
        ("foot_drift", mill(-6.0, 3.5, 5.2), mill(-1.2, 0.0, .9), 35, None, None),
        ("mast", Vector((MAST[0] + 9.0, MAST[1] - 9.5, 3.0)), Vector((MAST[0], MAST[1], 4.4)), 30, None, None),
        ("concept_04_mill", Vector((-27.5 + 12.5, 64 - 7.5, 3.4)), Vector((-29.5, 65.0, 2.0)), 26, k.exact("04"), None),
    ]
    for name, eye, target, lens, ref, box_ in shots:
        z.shoot(sc, cam, name, eye, target, lens, ref, box_)


def main():
    a = z.args()
    stat, sl, ms = build()
    print("IP_Z2_WINDMILL static", k.tris(stat), "sails", k.tris(sl), "mast", k.tris(ms))
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    if "export" in a:
        print("IP_EXPORT", k.export(COL, "ip_z2_windmill", z.ZONE, lod=False))
        print("IP_EXPORT", k.export(COL_SAILS, "ip_z2_windmill_sails", z.ZONE, pivot=sails_frame(), lod=False))
        print("IP_EXPORT", k.export(COL_MAST, "ip_z2_mast", z.ZONE, lod=False))
    if "stills" in a:
        stills()


if __name__ == "__main__":
    main()
