"""Royal kitchen K1 (rk-west, R1097): the pump between ② and ③ (RoyalKitchenBuilder.Devices Pump, the worktable's riser
pipe), RK_A05.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python rk_k1_pump.py

  - the pump on the sink (RK_A05's first piece): a stone seat in the basin, the riveted iron column in the builder's block
    (x -36.7..-35.3, y 54.3..55.7, up to 7.4), the spout out north with its downward elbow (RK_A05's elbow), the axle out
    east to the pivot over the lane;
  - the handle (its own object, the builder's pivot (-31, 55, 6.8), modelled level: Unity swings it from -64.7 degrees):
    an iron lever 5.2 m like RK_A05's, a knuckle on the axle, the crosshead and the held bar (the builder's "ring": 0.3
    thick, 3 m across, 0.2 under the lever's end) in leather grips, hung on two straps;
  - the riser pipe up the worktable's front (the held span x -33.8..-32.8, y 60.6..61): RK_A05's pipe - flanged iron with
    brackets wide as the span - then into the sink's end, and the pipe up the wall above it (the builder's picture at
    x -34.3, y 61.3, to 12.4) turning into the west wall.
No water: Unity's. Writes rk_k1_pump.blend, stills/k1/pump_*.png.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_kit as k   # noqa: E402
import rk_walls as w   # noqa: E402
import rk_k1_ref as ref   # noqa: E402
from rk_k1_scullery import arc_solid, along, sub, TAU   # noqa: E402
import bpy   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

OUT = os.path.join(HERE, "stills", "k1")
REF = os.path.join(OUT, "ref")
PX, PZ, PY = ref.PumpPivot            # Unity (x, y, z) = (-31, 6.8, 55): Blender (x, y = 55, z = 6.8)
CX, CY = -36.0, PY                    # the column's axis
TOP = PZ + .6                         # 7.4


def column(m):
    """The pump: its stone seat in the basin (floor at TableY - 0.8), the iron column with flanges and rivet bands, the
    head with the axle's bearing, the spout north."""
    rng = random.Random(21)
    floor = ref.TableY - .8
    for i, (xa, xb) in enumerate(((CX - .78, CX), (CX, CX + .78))):
        w.block(m, xa + .01, xb - .01, floor, ref.TableY + .05, CY - .78, CY + .78, mat=w.STONE, bev=.07, seg=2, rng=rng,
                back=False, tilt=.5)
    prof = [(.66, 0), (.66, .1), (.6, .16), (.5, .22), (.46, .3), (.46, 1.0), (.53, 1.03), (.53, 1.15), (.46, 1.18),
            (.44, 1.9), (.52, 1.93), (.52, 2.05), (.44, 2.08), (.47, 2.32), (.58, 2.36), (.58, 2.52), (.42, 2.56),
            (.3, 2.72), (.14, 2.8), (.14, 2.86), (.2, 2.9), (.16, 3.0), (0, 3.02)]
    z0 = ref.TableY + .05
    w.add_bm(m, k.lathe(prof, segments=24), w.IRON, Matrix.Translation((CX, CY, z0)), smooth=True)
    for zr, r, n in ((.05, .66, 16), (1.09, .53, 14), (1.99, .52, 14), (2.44, .58, 16)):
        for i in range(n):
            a = TAU * (i + .5) / n
            nn = Vector((math.cos(a), math.sin(a), 0))
            w.dome(m, Vector((CX, CY, z0 + zr + (.03 if zr < .1 else 0))) + nn * r, nn, .045, .03, seg=6)
    # the head's bearing for the axle (out east at PZ)
    sub(m, lambda t: arc_solid(t, 0, TAU, .1, .3, 0, .5, w.IRON, 16, bev=.03), along("x", (CX + .3, CY, PZ)))
    sub(m, lambda t: arc_solid(t, 0, TAU, .12, .4, 0, .22, w.IRON, 24, bev=.04), along("x", (CX + .42, CY, PZ)))
    for i in range(10):
        a = TAU * (i + .5) / 10
        w.dome(m, (CX + .64, CY + .31 * math.sin(a), PZ + .31 * math.cos(a)), (1, 0, 0), .04, .028, seg=6)
    # the spout: out north at TableY + 1.6 (the builder's 0.4 x 0.4 x 1.6 from y 55.3), a collar, the elbow down, its lip
    sz = ref.TableY + 1.6
    sub(m, lambda t: arc_solid(t, 0, TAU, .05, .2, 0, 1.2, w.IRON, 16), Matrix.Translation((CX, CY + .3, sz)))
    sub(m, lambda t: arc_solid(t, 0, TAU, .17, .27, 0, .18, w.IRON, 16, bev=.03), Matrix.Translation((CX, CY + .45, sz)))
    # the elbow: a quarter torus (r 0.32) from horizontal to straight down
    ec = Vector((CX, CY + 1.5, sz - .32))
    steps = 14
    for i in range(steps):
        a0, a1 = math.pi * .5 * i / steps, math.pi * .5 * (i + 1) / steps
        p0 = ec + Vector((0, .32 * math.sin(a0), .32 * math.cos(a0)))
        p1 = ec + Vector((0, .32 * math.sin(a1), .32 * math.cos(a1)))
        w.cylinder(m, p0, p1, .2, seg=16, caps=False)
    lip = ec + Vector((0, .32, 0))
    sub(m, lambda t: arc_solid(t, 0, TAU, .13, .26, -.25, 0, w.IRON, 16, bev=.03),
        Matrix.Translation(lip) @ Matrix.Rotation(math.pi * .5, 4, "X"))
    # the axle out east to the pivot (the builder's 0.35 across, x -36 .. -31) with a collar by the knuckle
    sub(m, lambda t: arc_solid(t, 0, TAU, .02, .175, 0, PX - CX + .15, w.IRON, 16), along("x", (CX, CY, PZ)))
    sub(m, lambda t: arc_solid(t, 0, TAU, .15, .26, 0, .14, w.IRON, 16, bev=.02), along("x", (PX - .75, CY, PZ)))


def ring(m, centre, r, tube, rivets=8):
    """RK_A05's riveted iron ring, in the y-z plane round `centre`."""
    c = Vector(centre)
    sub(m, lambda t: arc_solid(t, 0, TAU, r - tube, r + tube, -tube, tube, w.IRON, 28, bev=.02), along("x", c))
    for i in range(rivets):
        a = TAU * (i + .5) / rivets
        n = Vector((0, math.sin(a), math.cos(a)))
        for sx in (-1, 1):
            w.dome(m, c + n * r + Vector((sx * tube, 0, 0)), (sx, 0, 0), .035, .025, seg=6)


def handle():
    """The pump handle in its own frame: the pivot at 0, the lever out along +y (level). RK_A05's lever: a slim riveted
    iron flat with a knuckle round the axle and bands; at its end a yoke across, RK_A05's riveted rings at the builder's
    strap places (x +-1.5), and through them the held bar (the builder's "ring": 0.3 thick, 3 m across, its axis 0.2
    under the lever's end) in leather grips."""
    m = w.Mesh()
    L = ref.HandleL
    W = ref.RingW * .5
    # knuckle with a riveted face
    sub(m, lambda t: arc_solid(t, 0, TAU, .18, .34, -.18, .18, w.IRON, 24, bev=.04), along("x", (0, 0, 0)))
    for i in range(8):
        a = TAU * i / 8
        w.dome(m, (.18, .27 * math.sin(a), .27 * math.cos(a)), (1, 0, 0), .035, .025, seg=6)
    # the lever: a flat (0.14 thick, 0.32 deep) easing to 0.26 at its end, edge-banded, riveted
    w.add_bm(m, k.prism([(-.07, .25), (.07, .25), (.07, L - .1), (-.07, L - .1)], -.16, .16), w.IRON,
             Matrix(((1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1))), smooth=False)
    for zz in (-.16, .14):   # raised edge bands top and bottom
        w.block(m, -.085, .085, zz, zz + .03, .3, L - .15, mat=w.IRON, bev=.01, seg=1, back=False, tilt=0)
    y = .8
    while y < L - .3:
        for sx in (-1, 1):
            w.dome(m, (sx * .07, y, 0), (sx, 0, 0), .04, .028, seg=6)
        y += .55
    for yb in (1.7, 3.5):   # bands
        w.block(m, -.11, .11, -.2, .2, yb - .08, yb + .08, mat=w.IRON, bev=.025, seg=1, back=False, tilt=0)
    # the yoke across the lever's end, the rings hanging from it at +-1.5, the held bar through them
    w.block(m, -.16, .16, -.2, .2, L - .25, L + .12, mat=w.IRON, bev=.04, seg=2, back=False, tilt=0)
    w.block(m, -W - .05, W + .05, .03, .17, L - .07, L + .07, mat=w.IRON, bev=.03, seg=1, back=False, tilt=0)
    for xs in (-W, W):
        ring(m, (xs, L, -.12), .32, .055)   # a shackle: the yoke through its top, the bar through its bottom
        w.dome(m, (xs + (.06 if xs > 0 else -.06), L, .1), (1 if xs > 0 else -1, 0, 0), .05, .035, seg=6)
    sub(m, lambda t: arc_solid(t, 0, TAU, .02, .13, -W - .12, W + .12, w.IRON, 16), along("x", (0, L, -.2)))
    for xs in (-W - .16, W + .12):   # the bar's end caps
        sub(m, lambda t: arc_solid(t, 0, TAU, .02, .17, 0, .06, w.IRON, 16, bev=.02), along("x", (xs, L, -.2)))
    for xa, xb in ((-W + .12, -.22), (.22, W - .12)):   # leather grips, wound
        sub(m, lambda t, xa=xa, xb=xb: arc_solid(t, 0, TAU, .1, .15, xa, xb, w.LEATHER, 16, bev=.02),
            along("x", (0, L, -.2)))
        x = xa + .1
        while x < xb - .05:
            sub(m, lambda t, x=x: arc_solid(t, 0, TAU, .14, .162, x - .02, x + .02, w.LEATHER, 16), along("x", (0, L, -.2)))
            x += .16
    return m


def pipes(m):
    """The riser up the worktable's front (the held span x -33.8..-32.8, y 60.6..61, up to TableY) as RK_A05's pipe, its
    elbow into the sink's end; the pipe up the wall (the builder's picture: x -34.3, y 61.3, TableY .. TableY + 8) above
    the sink's end, turning west into the wall."""
    px, py, r = (ref.PipeX0 + ref.PipeX1) * .5, ref.PipeZ0 + .19, .19
    top = ref.TableY
    sub(m, lambda t: arc_solid(t, 0, TAU, .03, r, -.2, top - .3, w.IRON, 16), Matrix.Translation((px, py, 0)) @
        Matrix.Rotation(math.pi * .5, 4, "X"))
    z = .5
    while z < top - .3:
        sub(m, lambda t, z=z: arc_solid(t, 0, TAU, r - .02, r + .07, z - .07, z + .07, w.IRON, 16, bev=.02),
            Matrix.Translation((px, py, 0)) @ Matrix.Rotation(math.pi * .5, 4, "X"))
        for i in range(6):
            a = TAU * i / 6
            nn = Vector((math.cos(a), math.sin(a), 0))
            w.dome(m, Vector((px, py, z)) + nn * (r + .07), nn, .03, .02, seg=5)
        z += 1.05
    # RK_A05's brackets, as wide as the held span: a clamp band round the pipe, arms out to riveted square plates on the
    # table's front
    for zb in (1.0, 3.1):
        sub(m, lambda t, zb=zb: arc_solid(t, 0, TAU, r - .01, r + .06, zb - .09, zb + .09, w.IRON, 16, bev=.015),
            Matrix.Translation((px, py, 0)) @ Matrix.Rotation(math.pi * .5, 4, "X"))
        for xs in (-1, 1):
            xa, xb = sorted((px + xs * .2, px + xs * .4))
            w.block(m, xa, xb, zb - .06, zb + .06, py - .05, ref.TableZ0 - .04, mat=w.IRON, bev=.02, seg=1, back=False,
                    tilt=0)
            xa, xb = sorted((px + xs * .22, px + xs * .5))
            w.block(m, xa, xb, zb - .22, zb + .22, ref.TableZ0 - .05, ref.TableZ0, mat=w.IRON, bev=.015, seg=1, back=False,
                    tilt=0)
            for xx in (xa + .07, xb - .07):
                for zz in (zb - .15, zb + .15):
                    w.dome(m, (xx, ref.TableZ0 - .05, zz), (0, -1, 0), .035, .025, seg=6)
    # the elbow at the top, turning west, into the sink's end (its face at x -34) with a flange
    ez = top - .3
    steps = 14
    for i in range(steps):
        a0, a1 = math.pi * .5 * i / steps, math.pi * .5 * (i + 1) / steps
        c = Vector((px - .3, py, ez))
        p0 = c + Vector((.3 * math.cos(a0), 0, .3 * math.sin(a0)))
        p1 = c + Vector((.3 * math.cos(a1), 0, .3 * math.sin(a1)))
        w.cylinder(m, p0, p1, r, seg=16, caps=False)
    sub(m, lambda t: arc_solid(t, 0, TAU, .03, r, 0, -(-34.0 - (px - .3)) + .05, w.IRON, 16),
        along("x", (-34.05, py, ez + .3)))
    sub(m, lambda t: arc_solid(t, 0, TAU, r - .02, r + .14, 0, .06, w.IRON, 16, bev=.015), along("x", (-34.0, py, ez + .3)))
    # the pipe up the wall above the sink's end (8 m high): from its top up to TableY + 8, then west into the wall
    wx, wy, r2 = -34.3, 61.3, .25
    z0, z1 = 8.0, ref.TableY + 8.0
    sub(m, lambda t: arc_solid(t, 0, TAU, .03, r2, z0 - .05, z1 - .35, w.IRON, 16), Matrix.Translation((wx, wy, 0)) @
        Matrix.Rotation(math.pi * .5, 4, "X"))
    sub(m, lambda t: arc_solid(t, 0, TAU, r2 - .02, r2 + .14, z0, z0 + .08, w.IRON, 16, bev=.02),
        Matrix.Translation((wx, wy, 0)) @ Matrix.Rotation(math.pi * .5, 4, "X"))
    for i in range(steps):
        a0, a1 = math.pi * .5 * i / steps, math.pi * .5 * (i + 1) / steps
        c = Vector((wx - .35, wy, z1 - .35))
        p0 = c + Vector((.35 * math.cos(a0), 0, .35 * math.sin(a0)))
        p1 = c + Vector((.35 * math.cos(a1), 0, .35 * math.sin(a1)))
        w.cylinder(m, p0, p1, r2, seg=16, caps=False)
    sub(m, lambda t: arc_solid(t, 0, TAU, .03, r2, 0, (wx - .35) - ref.RoomX0 + .05, w.IRON, 16),
        along("x", (ref.RoomX0 - .05, wy, z1)))
    for xb in (-35.4, -36.9):
        sub(m, lambda t, xb=xb: arc_solid(t, 0, TAU, r2 - .02, r2 + .08, -.08, .08, w.IRON, 16, bev=.02),
            along("x", (xb, wy, z1)))
    sub(m, lambda t: arc_solid(t, 0, TAU, r2 - .02, r2 + .16, 0, .07, w.IRON, 16, bev=.015),
        along("x", (ref.RoomX0, wy, z1)))


def build(collection=None):
    col = collection or bpy.data.collections.new("K1 pump")
    if col.name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(col)
    objs = []
    cm = w.Mesh()
    column(cm)
    objs.append(cm.obj("RK pump (column, spout, axle)", col))
    h = handle().obj("RK pump handle", col)
    h.matrix_world = Matrix.Translation((PX, PY, PZ))
    objs.append(h)
    pm = w.Mesh()
    pipes(pm)
    objs.append(pm.obj("RK riser pipe and the pipe up the wall", col))
    return objs


def main():
    import rk_k1_room_walls as walls, rk_k1_scullery as scullery
    w.clear_scene()
    objs = build()
    print("[k1 pump] %d objects, %d tris" % (len(objs), k.tris(objs)))
    for o in objs:
        print("   %-46s %6d tris" % (o.name, k.tris([o])))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rk_k1_pump.blend"))
    for o in objs:
        o.hide_render = "riser" in o.name
    r = w.render(os.path.join(OUT, "pump_pump.png"), (-33.5, 55.5, 6.0), 135, 12, 14, size=(900, 800), lens=50)
    w.compare2(os.path.join(REF, "A05_pump.png"), r, os.path.join(OUT, "pump_pump_compare.png"))
    for o in objs:
        o.hide_render = "riser" not in o.name
    r = w.render(os.path.join(OUT, "pump_pipe.png"), (-33.3, 60.8, 2.3), -25, 6, 7.5, size=(700, 1000), lens=45)
    w.compare2(os.path.join(REF, "A05_pipe.png"), r, os.path.join(OUT, "pump_pipe_compare.png"))
    for o in objs:
        o.hide_render = False
    walls.build()
    for o in scullery.build():
        o.hide_render = "drum" in o.name and "drum 5" not in o.name
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rk_k1_pump.blend"))
    a = w.render(os.path.join(OUT, "pump_all.png"), (-34.0, 57.0, 5.5), 120, 22, 18, size=(1100, 900), lens=40)
    w.compare_n((os.path.join(REF, "C_pump.png"), a), os.path.join(OUT, "pump_concept_compare.png"), trim_last=False)


if __name__ == "__main__":
    main()
