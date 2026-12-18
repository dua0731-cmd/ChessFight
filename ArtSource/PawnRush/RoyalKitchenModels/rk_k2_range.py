"""Royal kitchen K2 (rk-mid, R1097, 2026-12-13): ③→④ and ④ - the two carried boards, the ash trench, the range (its
iron hob and burner rings, the hot front over the trench with its stoke holes, the front strip's plate, the strip rail
and the burners' guard), the two stock pots with their lids and the three pans (A06).

    blender -b --factory-startup --python rk_k2_range.py -- [stills]

Target pictures (stills/k2/ref): A06_carried_board, A06_ash_trench, A06_range_block, A06_pan, A06_stock_pot,
A06_iron_rail; concept C's C_range_pans and C_trench.

The grey box (RoyalKitchenBuilder.Range / Boards / Pans, RoyalKitchenTimes):
  - the trench x 28 .. 34, z 56 .. 96 (Unity), its floor at -4, walls 0.5 thick west / south / north; empty (the embers
    are Unity's): a soot floor, an iron grate, brick linings, a stone curb round its three floor edges;
  - the range x 34 .. 50, z 56 .. 96, top 7.4; its face over the trench is hot and not held (flat sooty ashlar, iron
    framed stoke holes with nothing in them); the front strip x 34.3 .. 38 to z 90 is the way (an iron plate, flush);
    the strip rail x 34 .. 34.3 and the burners' guard x 38 .. 38.3, 1 m (A06's iron rail); the strip's south end
    x 34 .. 38.3, z 55.5 .. 56, 2 m; burners at x 45 under the pots and one free (README: A06's range is a box - here a
    4 m strip and a 7.4 m high module);
  - the pots at (44, 60) and (44, 72), radius 3.8, rim 12: copper, a brass band, two brass handles on the north and
    south, the lid leaning on the east side; the soup is its own object (Unity's soup picture may replace it);
  - the boards: pivot the middle of the board's bottom at (23.5, 4.4, 63 / 67), 4 x 3 x 0.3; the far half's leek
    rings and a cleaver on it;
  - the pans: pivot the middle of the bottom at (36, 7.4, 77 / 82.5 / 88), 3.4 wide, rim 0.6; the handle west over the
    rail (between its bars) and the trench towards the saucier (README: A06's handle is short - here 4.6 m).
Model frame: the kitchen's (Blender x, y, z = Unity x, z, y). Boards and pans are their own objects at their pivots.
"""
import math, os, random, sys
import bpy, bmesh
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_k2_common as K   # noqa: E402
import rk_k2_worktable as WT   # noqa: E402  (the leek rings, the cleaver)

OUT_BLEND = os.path.join(HERE, "rk_k2_range.blend")
COL = "RK K2 range"
HOB = K.HobY
PX0, PX1, PY0, PY1, PIT = K.PitX0, K.PitX1, K.HobZ0, K.HobZ1, K.PitY
RX1 = K.HobX1
STRIP0, STRIP1 = K.RailX1, K.StripX1
BURNERS = ((45.0, 60.0), (45.0, 72.0), (45.0, 84.0))
STOKE = (60.0, 66.0, 72.0, 77.0, 82.5, 88.0)   # the stoke holes' y: under the pots' and pans' burners


def boolean(ob, cutters, col):
    """Cut the cutter meshes (bmesh builders: fn(bm)) out of ob, exact."""
    for i, fn in enumerate(cutters):
        bm = bmesh.new()
        fn(bm)
        me = bpy.data.meshes.new("cut")
        bm.to_mesh(me)
        bm.free()
        c = bpy.data.objects.new("cut", me)
        col.objects.link(c)
        mod = ob.modifiers.new("cut%d" % i, "BOOLEAN")
        mod.object = c
        mod.operation = "DIFFERENCE"
        mod.solver = "EXACT"
        mod.material_mode = "INDEX"
        ob.modifiers.move(len(ob.modifiers) - 1, 0)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.modifier_apply(modifier=mod.name)
        bpy.data.objects.remove(c)
    drop_empty_slots(ob)


def drop_empty_slots(ob):
    """A boolean leaves the cutter's empty slot: its faces go to slot 0."""
    me = ob.data
    for i in reversed(range(len(me.materials))):
        if me.materials[i] is None:
            for p in me.polygons:
                if p.material_index == i:
                    p.material_index = 0
                elif p.material_index > i:
                    p.material_index -= 1
            me.materials.pop(index=i)


# ------------------------------------------------------------------ the carried board

def small_cleaver(m, at, L=2.2, H=.8):
    """The board's knife (the grey box's .08 x .8 x 2.2): a smaller A05 cleaver standing on its edge, along y."""
    at = Vector(at)
    fs = m.box((.08, L * .68, H), at + Vector((0, -L * .16, H * .5)), "blade", bevel=.02, segs=2)
    for v in {v for f in fs for v in f.verts}:
        z = v.co.z - at.z
        if z < H * .3:
            v.co.x = at.x + (v.co.x - at.x) * (.2 + .8 * z / (H * .3))
    m.box((.14, .1, .34), at + Vector((0, L * .2, H * .74)), "iron", bevel=.02, segs=1)
    m.box((.2, L * .3, .28), at + Vector((0, L * .4, H * .74)), "oak", bevel=.07, segs=2)
    for t in (.32, .46):
        for s in (-1, 1):
            m.rivet(at + Vector((s * .1, L * t, H * .74)), (s, 0, 0), r=.04, segs=6, slot="blade")


def carried_board(col, name, pivot, rnd):
    m = K.Mesh()
    W, D, T = K.BoardW, K.BoardDepth, K.BoardThick
    n = 4
    pw = D / n
    for i in range(n):
        m.box((W - .02, pw - .02, T - rnd.uniform(0, .01)), (0, -D * .5 + pw * (i + .5), T * .5), "oak", bevel=.045, segs=2)
    # the iron corner caps wrapping each corner (top, the two sides), three rivets each face
    c = .5
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * (W * .5 - c * .5 + .02), sy * (D * .5 - c * .5 + .02)
            m.box((c, c, T + .05), (cx, cy, T * .5), "iron", bevel=.02, segs=1)
            m.rivet((cx - sx * .08, cy - sy * .08, T + .025), (0, 0, 1), r=.05, segs=6, slot="brass")
            m.rivet((cx + sx * .1, cy - sy * .12, T + .025), (0, 0, 1), r=.05, segs=6, slot="brass")
            m.rivet((cx - sx * .12, cy + sy * .1, T + .025), (0, 0, 1), r=.05, segs=6, slot="brass")
            m.rivet((sx * (W * .5 + .045), cy, T * .5), (sx, 0, 0), r=.05, segs=6, slot="brass")
            m.rivet((cx, sy * (D * .5 + .045), T * .5), (0, sy, 0), r=.05, segs=6, slot="brass")
    ob = m.obj(name, col)
    # the two hand slots near the short ends (A06)

    def slot(x):
        def fn(bm):
            mat = Matrix.Translation((x, 0, T * .5))
            for dy in (-.35, .35):
                bmesh.ops.create_cone(bm, cap_ends=True, segments=16, radius1=.18, radius2=.18, depth=T + .4,
                                      matrix=mat @ Matrix.Translation((0, dy, 0)))
            bmesh.ops.create_cube(bm, size=1, matrix=mat @ Matrix.Diagonal((.36, .7, T + .4, 1)))
        return fn
    boolean(ob, [slot(-W * .5 + .55), slot(W * .5 - .55)], col)
    # the far half's leek rings (the grey box's picture 1.4 x 2.4 at x 1.2) and the knife at x 1.9
    m = K.Mesh()
    for i in range(16):
        x = .7 + (i % 3) * .38 + rnd.uniform(-.06, .06)
        y = -1.0 + (i // 3) * .42 + rnd.uniform(-.06, .06)
        layer = 1 if i % 4 == 0 else 0
        r = rnd.uniform(.17, .22)
        ax = Vector((rnd.uniform(-.35, .35), rnd.uniform(-.35, .35), 1)).normalized()
        WT.leek_ring(m, (x, y, T + .1 + layer * .16), ax, r, rnd.uniform(.16, .22))
    small_cleaver(m, (1.9, 0, T), 2.2, .8)
    extra = m.obj(name + " load", col)
    ob = K.k.join([ob, extra], name)
    ob.location = pivot
    return ob


# ------------------------------------------------------------------ the ash trench

def trench(m, rnd):
    # the soot floor, flagged
    K.masonry(m, (PX0, PY0, PIT), (1, 0, 0), (0, 1, 0), PX1 - PX0, PY1 - PY0, "RK_Soot", "soot", depth=.05, chamfer=.04,
              seed=11)
    # the brick linings: west face (out +x), south (out +y), north (out -y), and the range's foot under its front.
    # masonry() raises its blocks along U x V: 12-16 (R1097, the user's Unity picture of the pit's wall seen through)
    # the three were laid with U the other way, so they faced out of the pit - back faces from inside it. U is turned
    # here (the exported FBX was mended in place, the blends being gone: PLAN.md 9.1).
    low = lambda s0, t0, s1, t1: t1 < -PIT - 1.6   # noqa: E731  (below: the tile's drawn bricks, flat)
    K.masonry(m, (PX0, PY0, PIT), (0, 1, 0), (0, 0, 1), PY1 - PY0, -PIT, "RK_Brick", "brick", depth=.04, chamfer=.025,
              seed=12, skip=low)
    K.masonry(m, (PX1, PY0, PIT), (-1, 0, 0), (0, 0, 1), PX1 - PX0, -PIT, "RK_Brick", "brick", depth=.04, chamfer=.025,
              seed=13, skip=low)
    K.masonry(m, (PX0, PY1, PIT), (1, 0, 0), (0, 0, 1), PX1 - PX0, -PIT, "RK_Brick", "brick", depth=.04, chamfer=.025,
              seed=14, skip=low)
    # the iron grate: bars across (x) on two rails along, 0.5 over the floor
    for x in (PX0 + .8, PX1 - .8):
        m.box((.22, PY1 - PY0 - .4, .3), (x, (PY0 + PY1) * .5, PIT + .3), "iron", bevel=.03, segs=1)
    y = PY0 + .5
    while y < PY1 - .4:
        m.box((PX1 - PX0 - .5, .24, .2), ((PX0 + PX1) * .5, y, PIT + .55), "iron", bevel=.05, segs=1)
        y += .8
    # the stone curb round the three floor edges (A06's coping: chunky blocks), 0.3 over the floor
    curb_h, curb_w = .3, .9

    def run(a, b, fixed, along):
        t = a
        while t < b - .05:
            L = min(rnd.uniform(1.1, 1.7), b - t)
            if b - (t + L) < .5:
                L = b - t
            if along == "y":
                m.block((curb_w - .03, L - .04, .45 + curb_h), (fixed, t + L * .5, curb_h - (.45 + curb_h) * .5),
                        "stone", "RK_Stone", bevel=.09, segs=2, rnd=rnd)
            else:
                m.block((L - .04, curb_w - .03, .45 + curb_h), (t + L * .5, fixed, curb_h - (.45 + curb_h) * .5),
                        "stone", "RK_Stone", bevel=.09, segs=2, rnd=rnd)
            t += L
    run(PY0 - curb_w, PY1 + curb_w, PX0 - curb_w * .5, "y")
    run(PX0, PX1, PY0 - curb_w * .5, "x")
    run(PX0, PX1, PY1 + curb_w * .5, "x")


# ------------------------------------------------------------------ the range

def burner(m, x, y, z, R=1.5):
    """A06's burner: a brass ring round an iron ring round the dark hole (empty: the fire is Unity's)."""
    m.lathe([(R * .98, -.02), (R * 1.05, .02), (R * 1.05, .1), (R * .92, .14), (R * .86, .08), (R * .86, -.02)], (x, y, z),
            "brass", segs=40)
    m.lathe([(R * .62, -.02), (R * .7, .06), (R * .82, .06), (R * .86, -.02)], (x, y, z), "iron", segs=36)
    m.lathe([(R * .5, -.3), (R * .62, -.02)], (x, y, z), "soot", segs=32)
    m.cyl(R * .5, .04, (x, y, z - .3), "soot", segs=24)
    # the trivet's arms over the hole
    for a in (0, 60, 120):
        t = math.radians(a)
        m.box((R * 1.25, .12, .1), (x, y, z + .05), "iron", bevel=.02, segs=1, rot=(0, 0, t))


def range_body(m, rnd):
    top = HOB
    # the hot face over the trench (x = 34, out -x): flat sooty ashlar (not held: shallow joints, nothing to grip)
    holes = [(y, 2.6, 2.0, 1.5) for y in STOKE]

    def in_hole(s0, t0, s1, t1):
        for (y, zc, w, h) in holes:
            ys0, ys1 = PY1 - s1, PY1 - s0
            zs0, zs1 = PIT + t0, PIT + t1
            if ys1 > y - w * .5 - .25 and ys0 < y + w * .5 + .25 and zs1 > zc - h * .5 - .25 and zs0 < zc + h * .5 + .25:
                return True
        return False
    K.masonry(m, (PX1, PY1, PIT), (0, -1, 0), (0, 0, 1), PY1 - PY0, top - .55 - PIT, "RK_Soot", "soot", depth=.03,
              chamfer=.025, jitter=.004, tilt=0, seed=21, skip=in_hole)
    # the stoke holes (empty): iron frames, a dark mouth, little doors swung open, at the burners' and pans' y
    for (y, zc, w, h) in holes:
        # a heavy iron frame flush with the face, a lintel over it, a dark mouth 0.8 m deep (empty: the fire is Unity's)
        m.box((.16, w + .7, .35), (PX1 - .06, y, zc + h * .5 + .17), "iron", bevel=.04, segs=1)
        m.box((.16, w + .7, .3), (PX1 - .06, y, zc - h * .5 - .15), "iron", bevel=.04, segs=1)
        for s in (-1, 1):
            m.box((.16, .35, h), (PX1 - .06, y + s * (w * .5 + .17), zc), "iron", bevel=.04, segs=1)
            for dz in (-.45, .45):
                m.rivet((PX1 - .14, y + s * (w * .5 + .17), zc + dz), (-1, 0, 0), r=.06, segs=6, slot="brass")
        for dy in (-w * .35, 0, w * .35):
            m.rivet((PX1 - .14, y + dy, zc + h * .5 + .17), (-1, 0, 0), r=.06, segs=6, slot="brass")
        m.box((.8, w, h), (PX1 + .4, y, zc), "soot", bevel=0)
    # the iron cap band along the trench edge of the strip (under its plate), brass rivets
    m.box((.5, PY1 - PY0, .55), (PX1 - .2, (PY0 + PY1) * .5, top - .275), "iron", bevel=.04, segs=1)
    y = PY0 + .4
    while y < PY1:
        m.rivet((PX1 - .45, y, top - .275), (-1, 0, 0), r=.06, segs=6, slot="brass")
        y += 1.0
    # the outer faces: chunky stone blocks (A06), an iron band under the top
    K.masonry(m, (STRIP1 + .3, PY0, 0), (1, 0, 0), (0, 0, 1), RX1 - STRIP1 - .3, top - .55, "RK_Stone", "stone",
              depth=.08, chamfer=.07, seed=22)
    K.masonry(m, (RX1, PY0, 0), (0, 1, 0), (0, 0, 1), PY1 - PY0, top - .55, "RK_Stone", "stone", depth=.08, chamfer=.07,
              seed=23, off=(.7, 0))
    for (a, b, out) in (((STRIP1 + .3, PY0), (RX1, PY0), (0, -1)), ((RX1, PY0), (RX1, PY1), (1, 0))):
        a, b, out = Vector((*a, 0)), Vector((*b, 0)), Vector((*out, 0))
        d = b - a
        mid = (a + b) * .5 + out * .08
        size = (abs(d.x) + .16 if d.x else .2, abs(d.y) + .16 if d.y else .2, .55)
        m.box(size, (mid.x, mid.y, top - .275), "iron", bevel=.04, segs=1)
        n = int(d.length / 1.0)
        for i in range(n):
            p = a + d * ((i + .5) / n) + out * .19
            m.rivet((p.x, p.y, top - .275), out, r=.06, segs=6, slot="brass")
    # the strip's south end (x 34 .. 38.3, 2 m over the strip): stone blocks, an iron cap
    for i, (zb, zt) in enumerate(((top, top + 1.0), (top + 1.0, top + 1.75))):
        x = PX1
        while x < STRIP1 + .3 - .05:
            L = min(rnd.uniform(1.0, 1.6), STRIP1 + .3 - x)
            if STRIP1 + .3 - (x + L) < .5:
                L = STRIP1 + .3 - x
            m.block((L - .03, .5, zt - zb - .03), (x + L * .5, PY0 - .25, (zb + zt) * .5), "stone", "RK_Stone", bevel=.07,
                    segs=2, rnd=rnd)
            x += L
    m.box((STRIP1 + .4 - PX1, .62, .25), ((PX1 + STRIP1 + .3) * .5, PY0 - .25, top + 1.875), "iron", bevel=.04, segs=1)


def hob(m, rnd):
    top = HOB
    # the hob behind the guard: cast iron plates (4 m) with riveted seams, burner holes
    y = PY0
    while y < PY1 - .05:
        L = min(4.0, PY1 - y)
        m.box((RX1 - STRIP1 - .3, L - .04, .3), ((STRIP1 + .3 + RX1) * .5, y + L * .5, top - .15), "iron", bevel=.04, segs=1)
        for x in (STRIP1 + .7, RX1 - .4):
            for yy in (y + .4, y + L - .4):
                m.rivet((x, yy, top), (0, 0, 1), r=.07, segs=6, slot="brass")
        y += L
    for (bx, by) in BURNERS:
        burner(m, bx, by, top + .005)
    # the front strip's plate (the way: flush, 2 cm), riveted plates
    y = PY0
    while y < K.WoodZ0 - .05:
        L = min(4.25, K.WoodZ0 - y)
        m.box((STRIP1 - STRIP0, L - .03, .3), ((STRIP0 + STRIP1) * .5, y + L * .5, top - .14), "iron", bevel=.025, segs=1)
        for x in (STRIP0 + .25, STRIP1 - .25):
            for yy in (y + .3, y + L * .5, y + L - .3):
                m.rivet((x, yy, top + .015), (0, 0, 1), r=.05, segs=6)
        y += L
    for pz in K.PanZ:
        burner(m, K.PanX, pz, top + .02, R=(K.PanD - .4) * .5)
    # the strip rail (pit side) and the burners' guard: A06's rail, 1 m, posts clear of the pans' handles
    avoid = list(K.PanZ)

    def rail(x, a, b):
        ys = []
        y = a + .25
        while y < b - .1:
            ys.append(y)
            y += 2.8
        ys.append(b - .25)
        ys = [min(max(yy, a + .25), b - .25) for yy in ys]
        out = []
        for yy in ys:
            for p in avoid:
                if abs(yy - p) < .6:
                    yy = p - .6 if yy < p else p + .6
            out.append(yy)
        out = sorted(set(round(v, 3) for v in out))
        K.iron_rail(m, (x, a), (x, b), top, K.Guard, posts=[v - a for v in out], bars=(.3, .78), post_r=.13, bar_r=.08,
                    knob=.18)
    rail((PX1 + RailX1()) * .5, PY0, K.WoodZ0)
    rail(STRIP1 + .15, PY0, K.WoodZ0)
    # the back rail with brass knobs along the hob's east edge (A06's): posts and one bar, 1.6 m
    K.iron_rail(m, (RX1 - .35, PY0 + .4), (RX1 - .35, PY1 - .4), top, 1.6, bars=(1.25,), every=5.0)


def RailX1():
    return K.RailX1


# ------------------------------------------------------------------ the stock pots

def stock_pot(col, name, x, y, rnd):
    m = K.Mesh()
    R, z0, z1 = K.PotR, HOB, K.PotRim
    H = z1 - z0
    # the hammered copper body (a faint swell), the inside, the base ring
    prof = [(0, .0), (R * .94, 0), (R * .98, .1), (R, .35), (R * 1.01, H * .5), (R, H - .5), (R, H - .02),
            (R - .2, H - .02), (R - .2, .5), (R - .5, .32), (0, .3)]
    m.lathe(prof, (x, y, z0), "copper", segs=48)
    # the brass rim band (A06: a thick riveted band round the mouth) and a lower band
    for zb, hb in ((H - .55, .55), (.5, .3)):
        m.lathe([(R + .005, zb), (R + .1, zb + .04), (R + .1, zb + hb - .04), (R + .005, zb + hb)], (x, y, z0), "brass", segs=48)
        n = 28
        for i in range(n):
            t = 2 * math.pi * i / n
            d = Vector((math.cos(t), math.sin(t), 0))
            m.rivet(Vector((x, y, z0 + zb + hb * .5)) + d * (R + .1), d, r=.06, segs=6, slot="brass")
    m.lathe([(R - .22, H - .02), (R - .15, H + .06), (R + .12, H + .06), (R + .14, H - .02)], (x, y, z0), "brass", segs=48)
    # the handles: north and south, brass loops on iron brackets (A06)
    for s in (-1, 1):
        d = Vector((0, s, 0))
        base = Vector((x, y, z0 + H - 1.1)) + d * R
        for dx in (-.55, .55):
            m.box((.28, .35, .5), base + Vector((dx, 0, 0)) + d * .12, "iron", bevel=.05, segs=1)
            m.rivet(base + Vector((dx, 0, .1)) + d * .3, d, r=.06, segs=6, slot="brass")
        pts = [base + Vector((-.55, 0, 0)) + d * .3, base + Vector((-.6, 0, -.15)) + d * .75,
               base + Vector((-.45, 0, -.55)) + d * .95, base + Vector((.45, 0, -.55)) + d * .95,
               base + Vector((.6, 0, -.15)) + d * .75, base + Vector((.55, 0, 0)) + d * .3]
        m.tube(pts, .11, "brass", segs=10)
    body = m.obj(name, col)
    big_hammer(body)
    # the lid leaning on the east side (A06): dome, brass rim with rivets, a brass knob
    m = K.Mesh()
    LR = R + .12
    m.lathe([(0, 1.05), (LR * .3, 1.0), (LR * .6, .8), (LR * .85, .45), (LR, .1), (LR, 0), (LR * .9, .02), (0, .1)],
            (0, 0, 0), "copper", segs=48)
    m.lathe([(LR - .08, -.02), (LR + .06, .0), (LR + .06, .16), (LR - .1, .2)], (0, 0, 0), "brass", segs=48)
    for i in range(24):
        t = 2 * math.pi * i / 24
        d = Vector((math.cos(t), math.sin(t), 0))
        m.rivet(d * (LR + .06) + Vector((0, 0, .08)), d, r=.05, segs=6, slot="brass")
    m.lathe([(0, 1.0), (.32, 1.0), (.3, 1.25), (.8, 1.55), (.8, 2.05), (.4, 2.35), (0, 2.4)], (0, 0, 0), "brass", segs=20)
    lid = m.obj(name + " lid", col)
    big_hammer(lid)
    # a 7.8 m lid has no room on the hob: both lids stand on the floor on their rims, leaning on the range's south
    # face (its knob to the cooks' floor), the second in front of the first
    k = 0 if y < 66 else 1
    ang = math.radians(76 - 4 * k)
    lid.rotation_euler = (ang, 0, 0)
    lid.location = ((42.6, 46.4)[k], K.HobZ0 - LR * math.cos(ang) - .2 - .9 * k, LR * math.sin(ang) + .03)
    # the soup (its own object: Unity's picture may stand in for it)
    m = K.Mesh()
    m.cyl(R - .22, .1, (x, y, z1 - .7), "k2 soup", segs=40)
    # flat shaded: smooth shading bent the top's rim normals down the 0.1 m side, so the 40 wedges of the top each
    # caught the light differently (Unity 12-14: dark and orange triangles)
    soup = m.obj(name + " soup", col, smooth=False, weighted=False)
    # one flat picture over the whole surface (u, v = x, y in metres): surface_uvs lays the picture face by face, and
    # on the 40 wedges of the round top each wedge then showed its own piece (Unity 12-14: big orange triangles)
    uv = soup.data.uv_layers.active.data
    for p in soup.data.polygons:
        for li, vi in zip(p.loop_indices, p.vertices):
            co = soup.matrix_world @ soup.data.vertices[vi].co
            uv[li].uv = (co.x, co.y)
    return [body, lid, soup]


def big_hammer(ob, k=.3):
    """The pots' hammer marks at the sheet's size: their copper UVs scaled up (the tile drawn 1 / k times bigger)."""
    me = ob.data
    idx = {i for i, m in enumerate(me.materials) if m and m.name == "RK | copper"}
    uv = me.uv_layers[0].data
    for p in me.polygons:
        if p.material_index in idx:
            for li in p.loop_indices:
                uv[li].uv = uv[li].uv * k


# ------------------------------------------------------------------ the pans

def pan(col, name, pivot):
    """A06's pan over the grey box's: 3.4 wide, rim 0.6, bottom 0.1; the iron handle west, rising over the strip rail
    (between its bars) and the trench, a hanging hole at its end and two rivets at the joint."""
    m = K.Mesh()
    R, H = K.PanD * .5, K.PanRim
    prof = [(0, 0), (R * .82, 0), (R * .9, .03), (R * .93, .1), (R * .98, H * .7), (R, H - .04), (R + .02, H), (R - .05, H + .01),
            (R - .09, H - .04), (R * .9, .18), (R * .82, .12), (0, .11)]
    m.lathe(prof, (0, 0, 0), "iron", segs=48)
    # the handle: a flat iron bar from the rim, up over the rail, out over the trench
    L = 4.6
    p0 = Vector((-R + .05, 0, H - .02))
    pts = [p0, p0 + Vector((-.5, 0, .02)), p0 + Vector((-1.4, 0, .28)), p0 + Vector((-2.6, 0, .62)),
           p0 + Vector((-L + .3, 0, 1.0))]
    for i, (a, b) in enumerate(zip(pts, pts[1:])):
        d = b - a
        c = (a + b) * .5
        ang = math.atan2(d.z, -d.x)
        w = .3 + .06 * i
        m.box((d.length + .12, w, .13), c, "iron", bevel=.04, segs=1, rot=(0, ang, 0))
    end = pts[-1] + Vector((-.3, 0, .09))
    m.cyl(.3, .13, end, "iron", segs=20, bevel=.04, rot=(0, math.atan2(.38, 1.2), 0))
    # the joint: a riveted strap on the pan's wall
    m.box((.5, .32, .3), (-R + .08, 0, H - .2), "iron", bevel=.04, segs=1)
    for dy in (-.08, .08):
        m.rivet((-R - .18, dy, H - .2), (-1, 0, 0), r=.05, segs=6)
    for dx in (-.35, -.7):
        m.rivet((-R + dx, 0, H + .04 + (-dx - .35) * .05), (0, 0, 1), r=.05, segs=6)
    ob = m.obj(name, col)

    def hole(bm):
        bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=.1, radius2=.1, depth=.8,
                              matrix=Matrix.Translation(end) @ Matrix.Rotation(math.atan2(.38, 1.2), 4, "Y"))
    boolean(ob, [hole], col)
    ob.location = pivot
    return ob


# ------------------------------------------------------------------ build

def build(col, rnd):
    objs = []
    for i, bz in enumerate(K.BoardZ):
        objs.append(carried_board(col, "RK carried board %d" % (i + 1), (K.BoardX, bz, K.TableY), random.Random(40 + i)))
    m = K.Mesh()
    trench(m, rnd)
    objs.append(m.obj("RK ash trench", col))
    m = K.Mesh()
    range_body(m, rnd)
    objs.append(m.obj("RK range body", col))
    m = K.Mesh()
    hob(m, rnd)
    objs.append(m.obj("RK range hob, strip and rails", col))
    for i, (px, py) in enumerate(K.Pots):
        objs += stock_pot(col, "RK stock pot %d" % (i + 1), px, py, rnd)
    for i, pz in enumerate(K.PanZ):
        objs.append(pan(col, "RK pan %d" % (i + 1), (K.PanX, pz, HOB)))
    return objs


def stills(col, objs):
    S = K.STILLS
    K.preview()

    def solo(names):
        keep = set(names)
        for o in col.objects:
            o.hide_render = not any(o.name.startswith(n) for n in keep)

    solo(["RK carried board 1"])
    K.render(os.path.join(S, "carried_board_render.png"), (K.BoardX, K.BoardZ[0], K.TableY + .2), -35, 32, 13, w=800, h=600)
    K.compare("A06_carried_board", os.path.join(S, "carried_board_render.png"), os.path.join(S, "carried_board_compare.png"))
    solo(["RK pan 1"])
    K.render(os.path.join(S, "pan_render.png"), (K.PanX - 1.6, K.PanZ[0], HOB + .8), -150, 26, 13, w=800, h=700)
    K.compare("A06_pan", os.path.join(S, "pan_render.png"), os.path.join(S, "pan_compare.png"))
    solo(["RK stock pot 1"])
    K.render(os.path.join(S, "stock_pot_render.png"), (43.0, 57.0, 6.0), -38, 20, 30, w=900, h=760)
    K.compare("A06_stock_pot", os.path.join(S, "stock_pot_render.png"), os.path.join(S, "stock_pot_compare.png"))
    solo(["RK ash trench"])
    K.render(os.path.join(S, "ash_trench_render.png"), (31, 62, -1.5), -40, 38, 26, w=800, h=700)
    K.compare("A06_ash_trench", os.path.join(S, "ash_trench_render.png"), os.path.join(S, "ash_trench_compare.png"))
    solo(["RK range", "RK stock pot 1", "RK ash trench"])
    K.render(os.path.join(S, "range_block_render.png"), (42, 62, 4), -35, 24, 42, w=800, h=900)
    K.compare("A06_range_block", os.path.join(S, "range_block_render.png"), os.path.join(S, "range_block_compare.png"))
    solo(["RK"])
    K.render(os.path.join(S, "range_render.png"), (40, 76, 4), -62, 26, 80, lens=50, w=1400, h=800)
    K.compare("C_range_pans", os.path.join(S, "range_render.png"), os.path.join(S, "range_vs_concept.png"))
    for o in col.objects:
        o.hide_render = False


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    K.reset()
    rnd = random.Random(4097)
    col = K.coll(COL)
    objs = build(col, rnd)
    for o in objs:
        K.log(o.name, [o])
    K.log("range total", objs)
    if "stills" in argv:
        stills(col, objs)
    K.save(OUT_BLEND)


if __name__ == "__main__":
    main()
