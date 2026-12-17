"""Royal kitchen K2 (rk-mid, R1097, 2026-12-13): the kitchen's flagstone floor (A02) with its iron drains.

    blender -b --factory-startup --python rk_k2_floor.py -- [stills]

Target pictures: stills/k2/ref/A02_flagstone_floor (worn grey-tan flagstones, an iron drain grate set in them),
concept C's C_floor / C_whole (small chunky stones, the wash lane by the drums darker and wet).

The grey box (RoyalKitchenBuilder.Ground): the floor's top is 0 over the whole room (x -38 .. 52, y 0 .. 112) but the
ash pit and the range (x 28 .. 50, y 56 .. 96), which this floor leaves open (its stones cut flush at the pit's edge;
the trench's curb stands on them). The stones' tops are at 0, their joints 0.08 below; nothing stands over 0.
Stones the builder's solid furniture hides completely (the gallery, the dresser, the sinks, the table, the serving
gallery, the chimney breast and its east cheek, the landing's pier, the firewood) are left out.
The wash lane (x -34 .. -27, y 20 .. 61: the drums, the pump) is laid in the wet stone.
Model frame: the kitchen's (Blender x, y, z = Unity x, z, y).
"""
import math, os, random, sys
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_k2_common as K   # noqa: E402

OUT_BLEND = os.path.join(HERE, "rk_k2_floor.blend")
COL = "RK K2 floor"

DEPTH, CHAMFER = .12, .12
SCALE = 2.0                  # the flagstone tile's 1 m stones drawn 2 m (concept C: a stone about a cook's stride)
LANE_SCALE = 2.6            # the wet stone's
ROOM = (K.RoomX0 - .5, -.5, K.RoomX1 + .5, K.RoomZ1 + .5)   # under the walls' faces by 0.5 (no slit at their foot)
PIT = (K.PitX0, K.HobZ0, K.HobX1, K.HobZ1)                       # the ash pit and the range: open
LANE = (K.LaneX0, K.LaneZ0, K.ScreenX1, K.LaneZ1)               # the wash lane: wet stone
COVERED = [
    (K.RoomX0, 0.0, K.GalleryX1, K.GalleryZ1),                  # the gallery
    (K.LaneX0, K.DresserZ0, K.LaneX1, K.LaneZ0),                # the dresser
    (K.RoomX0, K.LaneZ0, K.LaneX0, K.LaneZ1),                   # the sinks
    (K.TableX0, K.TableZ0, K.TableX1, K.TableZ1),               # the worktable
    (K.ServeX0, K.ServeZ0, K.ServeX1, K.RoomZ1),                # the serving gallery
    (K.BreastX0, K.MantleZ1, K.RoomX1, K.RoomZ1),               # the chimney breast
    (K.StripX1, K.HobZ1, K.RoomX1, K.RoomZ1),                   # its east cheek
    (K.LandingX0, K.MantleZ0, K.LandingX1, K.MantleZ1),         # the landing's pier
    (K.PitX1, K.HobZ1, K.StripX1, K.LandingZ0),                 # the firewood beyond the range
]
# drains: centre (x, y), long side along "x" or "y" (A02: an iron frame, bars across, a dark sump)
DRAINS = [((-30.5, 21.6), "x"), ((-30.5, 58.9), "x"),           # the wash lane, either end of the drums
          ((-12.0, 36.0), "y"), ((16.0, 26.0), "x"), ((40.0, 47.0), "x"),
          ((-14.0, 82.0), "x"), ((10.0, 88.0), "y"), ((6.0, 100.5), "x")]
DRAIN_L, DRAIN_W, FRAME = 1.9, 1.2, .2


def drain_rect(c, along):
    l, w = (DRAIN_L, DRAIN_W) if along == "x" else (DRAIN_W, DRAIN_L)
    return (c[0] - l * .5, c[1] - w * .5, c[0] + l * .5, c[1] + w * .5)


def overlap(a, b):
    return a[0] < b[2] and b[0] < a[2] and a[1] < b[3] and b[1] < a[3]


def inside(a, b, tol=.05):
    return a[0] >= b[0] - tol and a[2] <= b[2] + tol and a[1] >= b[1] - tol and a[3] <= b[3] + tol


def cut(r, h):
    """The biggest of the four pieces of rectangle r left beside hole h (r overlaps h); None if r lies inside it."""
    pieces = [(r[0], r[1], h[0], r[3]), (h[2], r[1], r[2], r[3]), (r[0], r[1], r[2], h[1]), (r[0], h[3], r[2], r[3])]
    pieces = [p for p in pieces if p[2] - p[0] > 0 and p[3] - p[1] > 0]
    if not pieces:
        return None
    return max(pieces, key=lambda p: (p[2] - p[0]) * (p[3] - p[1]))


def minus(r, holes):
    """Rectangle r without the holes, as rectangles (the joint face under the stones)."""
    out = [r]
    for h in holes:
        nxt = []
        for a in out:
            if not overlap(a, h):
                nxt.append(a)
                continue
            if a[0] < h[0]:
                nxt.append((a[0], a[1], h[0], a[3]))
            if h[2] < a[2]:
                nxt.append((h[2], a[1], a[2], a[3]))
            x0, x1 = max(a[0], h[0]), min(a[2], h[2])
            if a[1] < h[1]:
                nxt.append((x0, a[1], x1, h[1]))
            if h[3] < a[3]:
                nxt.append((x0, h[3], x1, a[3]))
        out = nxt
    return out


def lay(m, region, lib, slot, holes, seed, scale=SCALE):
    """One region's stones (world rect), cut flush round the holes, the hidden ones left out; its joint face."""
    x0, y0 = region[0], region[1]
    W, H = region[2] - x0, region[3] - y0

    def world(a0, b0, a1, b1):
        return (x0 + a0, y0 + b0, x0 + a1, y0 + b1)

    def skip(a0, b0, a1, b1):
        r = world(a0, b0, a1, b1)
        return any(inside(r, c) for c in COVERED)

    def clip(a0, b0, a1, b1):
        r = world(a0, b0, a1, b1)
        for h in holes:
            if overlap(r, h):
                r = cut(r, h)
                if r is None:
                    return None
        return (r[0] - x0, r[1] - y0, r[2] - x0, r[3] - y0)

    K.masonry(m, (x0, y0, -DEPTH), (1, 0, 0), (0, 1, 0), W, H, lib, slot, depth=DEPTH, chamfer=CHAMFER,
              jitter=.03, off=(x0 + 100.0, y0), seed=seed, back=False, min_size=.25, tilt=.012, scale=scale,
              skip=skip, clip=clip, lite=True)
    # the joint face, under the stones, round the holes
    for r in minus(region, holes):
        a0, b0, a1, b1 = r[0] - x0, r[1] - y0, r[2] - x0, r[3] - y0
        K.masonry(m, (x0 + a0, y0 + b0, -DEPTH), (1, 0, 0), (0, 1, 0), a1 - a0, b1 - b0, lib, slot, depth=0,
                  off=(x0 + a0 + 100.0, y0 + b0), back=True, scale=scale, skip=lambda *a: True)


def drain(m, c, along, rnd):
    """A02's drain: a flat iron frame flush with the stones, bars across its short side, a soot sump under it."""
    x0, y0, x1, y1 = drain_rect(c, along)
    cx, cy = c
    L, Wd = x1 - x0, y1 - y0
    top = -.015
    f = FRAME
    # the frame: four flat bars, their top just under the stones'
    m.box((L, f, .12), (cx, y0 + f * .5, top - .06), "iron", bevel=.02, segs=1)
    m.box((L, f, .12), (cx, y1 - f * .5, top - .06), "iron", bevel=.03, segs=1)
    m.box((f, Wd - 2 * f, .12), (x0 + f * .5, cy, top - .06), "iron", bevel=.03, segs=1)
    m.box((f, Wd - 2 * f, .12), (x1 - f * .5, cy, top - .06), "iron", bevel=.03, segs=1)
    for (x, y) in ((x0 + f * .5, y0 + f * .5), (x1 - f * .5, y0 + f * .5), (x1 - f * .5, y1 - f * .5), (x0 + f * .5, y1 - f * .5)):
        m.rivet((x, y, top), (0, 0, 1), r=.06, slot="iron", segs=6)
    # the bars across the opening's short side, a rib under them along its long side
    il, iw = (L, Wd) if along == "x" else (Wd, L)
    n = 6
    pitch = (il - 2 * f) / (n + 1)
    for i in range(n):
        s = -il * .5 + f + pitch * (i + 1)
        size = (.11, iw - 2 * f + .02, .12) if along == "x" else (iw - 2 * f + .02, .11, .12)
        at = (cx + s, cy, top - .07) if along == "x" else (cx, cy + s, top - .07)
        m.box(size, at, "iron", bevel=.015, segs=1)
    rib = (il - 2 * f + .02, .07, .07) if along == "x" else (.07, il - 2 * f + .02, .07)
    m.box(rib, (cx, cy, top - .16), "iron", bevel=.02, segs=1)
    # a soot collar under the stones' cut edges (the joint face stops at the drain)
    m.box((L + .3, Wd + .3, .04), (cx, cy, -DEPTH - .03), "soot", bevel=0)
    # the sump: soot walls and a dark bottom
    d = .9
    m.box((L - 2 * f, .06, d), (cx, y0 + f + .03, -d * .5 - .1), "soot", bevel=0)
    m.box((L - 2 * f, .06, d), (cx, y1 - f - .03, -d * .5 - .1), "soot", bevel=0)
    m.box((.06, Wd - 2 * f, d), (x0 + f + .03, cy, -d * .5 - .1), "soot", bevel=0)
    m.box((.06, Wd - 2 * f, d), (x1 - f - .03, cy, -d * .5 - .1), "soot", bevel=0)
    m.box((L - 2 * f, Wd - 2 * f, .06), (cx, cy, -d - .1), "soot", bevel=0)


def build(col):
    rnd = random.Random(2025)
    holes = [PIT, LANE] + [drain_rect(c, a) for c, a in DRAINS if not overlap(drain_rect(c, a), LANE)]
    lane_holes = [drain_rect(c, a) for c, a in DRAINS if overlap(drain_rect(c, a), LANE)]
    objs = []
    m = K.Mesh()
    lay(m, ROOM, "RK_Flagstone", "flagstone", holes, 11)
    objs.append(m.obj("RK kitchen floor", col, weighted=False))
    m = K.Mesh()
    lay(m, LANE, "RK_WetStone", "wetstone", lane_holes, 12, LANE_SCALE)
    objs.append(m.obj("RK kitchen floor (wash lane)", col, weighted=False))
    m = K.Mesh()
    for c, a in DRAINS:
        drain(m, c, a, rnd)
    objs.append(m.obj("RK kitchen drains", col))
    return objs


def stills(col):
    S = K.STILLS
    K.preview()
    K.render(os.path.join(S, "flagstone_floor_render.png"), (16.0, 26.0, 0), -28, 38, 9, w=900, h=640)
    K.compare("A02_flagstone_floor", os.path.join(S, "flagstone_floor_render.png"), os.path.join(S, "flagstone_floor_compare.png"))
    K.render(os.path.join(S, "floor_wide_render.png"), (-6.0, 40.0, 0), -20, 34, 60, w=1200, h=760)
    K.compare("C_floor", os.path.join(S, "floor_wide_render.png"), os.path.join(S, "floor_vs_concept.png"))
    K.render(os.path.join(S, "floor_plan_render.png"), (7.0, 56.0, 0), 0, 89.9, 200, w=900, h=1100, ortho=118)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    K.reset()
    col = K.coll(COL)
    objs = build(col)
    for o in objs:
        K.log(o.name, [o])
    if "stills" in argv:
        stills(col)
    K.save(OUT_BLEND)


if __name__ == "__main__":
    main()
