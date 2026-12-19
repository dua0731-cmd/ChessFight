"""Z1 (ct-shell): the clock tower's four walls inside and out, the top's battlements, the four corner piers with their
gold finials, the louvre window's bay (sill, kerb, cheeks, corbel) and the way out over XII - built with ct_walls (A01)
on the builder's boxes (RoyalClockTowerBuilder.Walls / Top; ct_z1_ref.py has the boxes).

    blender -b --factory-startup --python ct_z1_tower.py [-- still ...]

Collections: "Z1 tower outer walls", "Z1 tower inner walls", "Z1 tower top". The dial's circle on the north wall is left
flat stone for ct-upper's dial (A08); the louvres, the bracket, the stair and every floor are other zones'.
Frames: every face is ct_walls' frame (x along, y = 0 the collider's face, the viewer at -y) put on the wall with
ct_walls.frame(p0, p1); the "local x" of each wall is noted where it is built.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k  # noqa: E402
import ct_walls as w  # noqa: E402
import ct_z1_ref as ref  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

X0, X1, Z0, Z1, WALL = ref.X0, ref.X1, ref.Z0, ref.Z1, ref.WALL
S0, N1 = Z0 - WALL, Z1 + WALL                     # the walls' outer faces (17.5, 54.5)
OUT_X = X1 + WALL                                 # 16.5
PIER = 3.1                                        # the corner piers (A01's second piece): 0.6 out of the thick walls
EXT = 2.0                                         # the outer walls' modelled thickness out of the collider (12-14)
FLANK = 9.2                                       # north: thick only outside |x| 9.2 (the dial sits in the recess)
PIER_TOP = 25.9
LOUVRE_X0, LOUVRE_X1, SILL_Z0 = ref.LOUVRE_X0, ref.LOUVRE_X1, ref.SILL_Z0
WALK_Z1, NORTH_WALK_Z0 = ref.WALK_Z1, ref.NORTH_WALK_Z0
DIAL_HOLE = 8.6                                   # the dial (R 8 + its rim) and a margin


def _door_inner(x0, x1, z0, z1):
    """The door seen from inside: a honey-wood lintel with gold studs over the passage (a Hole with the passage)."""
    def make(m, rng):
        w.wood(m, x0 - .5, x1 + .5, z1, z1 + .7, -.04, .3, grain=0)
        for x in (x0 - .2, (x0 + x1) * .5, x1 + .2):
            w.stud(m, (x, -.04, z1 + .35), (0, -1, 0), .1, .06)
        for x, s in ((x0, -1), (x1, 1)):     # stone jambs, a little bigger stones
            for i in range(4):
                za, zb = z0 + i, z0 + i + 1
                wd = .9 if i % 2 == 0 else .6
                a, b = (x - wd, x) if s < 0 else (x, x + wd)
                w.block(m, a + .02, b - .02, za + .02, zb - .02, -.03, .3, rng=rng, bev=.05, back=True)
        return w.Hole(lambda z: (x0 - .95, x1 + .95) if z0 <= z <= z1 + .7 else None, passage=(x0, x1, z0, z1))
    return make


def outer_walls(col):
    objs = []
    # south: local x = X + 16, viewer south. The door (exactly the builder's 4 x 4), the bay's place cut out.
    fr = w.frame((X0, S0), (X1, S0))
    bay = w.rect_hole(LOUVRE_X0 - .3 + 16, LOUVRE_X1 + .3 + 16, 16.6, 99)
    # (option (나), 12-14: the yard runs to this face - below 4 m nothing more than 0.08 out inside |x| 14.5; thin, the
    # members only: string course, ears, corbels and the cap stand out above the yard)
    objs.append(w.facade("Z1 south wall outside", 32.0, windows=[4.0, 12.0, 28.0],
                         holes=[lambda m, rng: w.door(m, rng, ref.DOOR_X0 + 16, ref.DOOR_X1 + 16, 0.0, ref.DOOR_H), bay],
                         low=(16 - 14.5, 16 + 14.5), bays=[(0, 8), (8, 16), (16, 24), (24, 32)],
                         seed=11, collection=col, matrix=fr))
    # north: local x = 16 - X, viewer north. The dial's circle flat (ct-upper's dial in front), the way out over XII.
    fr = w.frame((X1, N1), (X0, N1))
    dial = w.circle_hole(16.0, ref.DIAL_Y, DIAL_HOLE)
    notch = w.rect_hole(16 - ref.NOON_HALF, 16 + ref.NOON_HALF, ref.TOP_Y - .02, 99)
    # thick flanks either side (EXT out, their inner ends turned round into the dial's recess), the middle thin with
    # the dial's circle, the ledges and the way out over XII; the bridge and porch (ct-upper) stand in front of it
    objs.append(w.facade("Z1 north wall outside (east flank)", 16 - FLANK, windows=[3.6], ext=EXT, returns=("right",),
                         bays=[(0, 16 - FLANK)], seed=12, collection=col, matrix=w.frame((X1, N1), (FLANK, N1))))
    objs.append(w.facade("Z1 north wall outside (west flank)", 16 - FLANK, windows=[16 - FLANK - 3.6], ext=EXT,
                         returns=("left",), bays=[(0, 16 - FLANK)], seed=15, collection=col,
                         matrix=w.frame((-FLANK, N1), (X0, N1))))
    L = 2 * FLANK
    dial_c = w.circle_hole(FLANK, ref.DIAL_Y, DIAL_HOLE)
    notch_c = w.rect_hole(FLANK - ref.NOON_HALF, FLANK + ref.NOON_HALF, ref.TOP_Y - .02, 99)
    ends = [w.rect_hole(-1, .8, 20.6, 99), w.rect_hole(L - .8, L + 1, 20.6, 99)]
    objs.append(w.facade("Z1 north wall outside", L, holes=[dial_c, notch_c], cap_cut=ends, bays=[(0, L)], seed=12,
                         collection=col, matrix=w.frame((FLANK, N1), (-FLANK, N1))))
    m = w.Mesh()   # the flat stone behind the dial: one face, its texture's stones at the wall's scale
    pts = [(16.0 + DIAL_HOLE * math.cos(2 * math.pi * i / 48), ref.DIAL_Y + DIAL_HOLE * math.sin(2 * math.pi * i / 48))
           for i in range(48)]
    # (12-19) its top (22.6) stood 0.6 m over the way out over XII: the notch is cut out of it, level with the walk
    top = pts.index(max(pts, key=lambda p: p[1]))
    pts[top:top + 1] = [(16.0 + ref.NOON_HALF, ref.TOP_Y - .02), (16.0 - ref.NOON_HALF, ref.TOP_Y - .02)]
    w.quads(m, [pts], .02, w.STONE, uv_scale=w.TILE[w.STONE])
    objs.append(m.obj("Z1 north wall outside (flat stone behind the dial)", col, fr))
    # east: local x = Z - 18, viewer east; west: local x = 54 - Z, viewer west. Four bays of 9 m, pilasters between.
    for name, p0, p1, seed in (("Z1 east wall outside", (OUT_X, Z0), (OUT_X, Z1), 13),
                               ("Z1 west wall outside", (-OUT_X, Z1), (-OUT_X, Z0), 14)):
        objs.append(w.facade(name, 36.0, windows=[4.5, 13.5, 22.5, 31.5], ext=EXT,
                             bays=[(0, 9), (9, 18), (18, 27), (27, 36)], seed=seed, collection=col,
                             matrix=w.frame(p0, p1)))
    return objs


def inner_walls(col):
    objs = []
    # four bays a wall, the outer windows in their middles: niches on the ground floor, A01's frame from the machine
    # room up to the top (its beam under the top walks), the windows inside the frame's bays
    low = [(0.0, 7.5, "niches", 4), (7.5, ref.TOP_Y, "frames", 4), (ref.TOP_Y, ref.WALL_TOP, "parapet", 0)]
    # south: local x = 16 - X, viewer north (inside). The door's passage, the louvres' opening above the sill.
    fr = w.frame((X1, Z0), (X0, Z0))
    # a passage (12-19, like the way out over XII): the wall's body behind the stones is cut too - it filled the way up
    # off the sill (the user: "여기 올라오는 구간도 마찬가지야")
    opening = w.rect_hole(16 - LOUVRE_X1, 16 - LOUVRE_X0, ref.TOP_Y - .02, 99, passage=True)
    objs.append(w.inner_face("Z1 south wall inside", 32.0, low, z0=0.0, seed=21, collection=col, matrix=fr,
                             windows=[4.0, 20.0, 28.0],
                             holes=[_door_inner(16 - ref.DOOR_X1, 16 - ref.DOOR_X0, 0.0, ref.DOOR_H), opening,
                                    # the louvre bay's small window seen from inside (open through)
                                    lambda m, rng: w.arch_window(m, rng, 16 - (LOUVRE_X0 + LOUVRE_X1) * .5, sill=19.1,
                                                                 w=1.9, spring=20.55, ring=.42, fr=.28, nv=9,
                                                                 inner=True, open_=True)]))
    # north: local x = X + 16, viewer south (inside). The way out over XII.
    fr = w.frame((X0, Z1), (X1, Z1))
    # a passage (12-19): the wall's body behind the stones (core) is cut too - it filled the way out 1.2 m over the walk
    # (the user: "여기로 내려가야 하는데 텍스쳐가 붕 떠보여")
    notch = w.rect_hole(16 - ref.NOON_HALF, 16 + ref.NOON_HALF, ref.TOP_Y - .02, 99, passage=True)
    objs.append(w.inner_face("Z1 north wall inside", 32.0, low, z0=0.0, seed=22, collection=col, matrix=fr,
                             windows=[16 - FLANK - 3.6, 16 + FLANK + 3.6],
                             holes=[notch]))
    # east (local x = 54 - Z) and west (local x = Z - 18): down to the sand (-1.5) along the pit; over the top walks a
    # parapet, between them the wall goes on up under the bell roof to 31.
    side = [(ref.DEEP + 1.0, 0.0, "plain", 0), (0.0, 7.5, "niches", 4), (7.5, ref.TOP_Y, "frames", 4)]
    for name, p0, p1, seed, walks in (
            ("Z1 east wall inside", (X1, Z1), (X1, Z0), 23, ((0.0, Z1 - NORTH_WALK_Z0), (Z1 - WALK_Z1, 36.0))),
            ("Z1 west wall inside", (X0, Z0), (X0, Z1), 24, ((0.0, WALK_Z1 - Z0), (NORTH_WALK_Z0 - Z0, 36.0)))):
        fr = w.frame(p0, p1)
        objs.append(w.inner_face(name, 36.0, side, z0=ref.DEEP + 1.0, top=ref.TOP_Y, seed=seed, collection=col,
                                 matrix=fr, windows=[4.5, 13.5, 22.5, 31.5]))
        for i, (a, b) in enumerate(walks):
            objs.append(w.inner_face("%s (parapet %d)" % (name, i + 1), b - a, [(ref.TOP_Y, ref.WALL_TOP, "parapet", 0)],
                                     z0=ref.TOP_Y, seed=seed + 5 + i, collection=col,
                                     matrix=fr @ Matrix.Translation((a, 0, 0))))
        a, b = walks[0][1], walks[1][0]
        objs.append(w.inner_face("%s (under the roof)" % name, b - a, [(ref.TOP_Y, ref.ROOF_TOP, "plain", 0)],
                                 z0=ref.TOP_Y, top=ref.ROOF_TOP, seed=seed + 9, collection=col,
                                 matrix=fr @ Matrix.Translation((a, 0, 0))))
    return objs


def top(col):
    objs = []
    rng = random.Random(31)
    # battlements on the wall tops, in each outer face's frame (the merlons stand over the collider's top, a picture)
    runs = [((X0, S0), (X1, S0), [(0.0, LOUVRE_X0 - .3 + 16), (LOUVRE_X1 + .3 + 16, 32.0)]),
            ((X1, N1), (X0, N1), [(0.0, 16 - ref.NOON_HALF), (16 + ref.NOON_HALF, 32.0)]),
            ((OUT_X, Z0), (OUT_X, Z1), [(0.0, WALK_Z1 - Z0), (NORTH_WALK_Z0 - Z0, 36.0)]),
            ((-OUT_X, Z1), (-OUT_X, Z0), [(0.0, Z1 - NORTH_WALK_Z0), (Z1 - WALK_Z1, 36.0)])]
    m = w.Mesh()
    for p0, p1, segs in runs:
        fr = w.frame(p0, p1)
        sub = w.Mesh()
        for a, b in segs:
            w.battlement(sub, rng, a, b, ref.WALL_TOP, front=-.04, depth=WALL, merlon=1.7, crenel=1.2, merlon_h=1.7)
        sub.bm.transform(fr)
        m.add(sub.bm, sub.uv)
    objs.append(m.obj("Z1 tower battlements", col))
    # the four corner piers (A01): outside both faces, their inner sides flush with the walls' inner faces
    m = w.Mesh()
    for sx in (-1, 1):
        for zs in (0, 1):
            xa, xb = (X1, X1 + PIER) if sx > 0 else (X0 - PIER, X0)
            ya, yb = (Z0 - PIER, Z0) if zs == 0 else (Z1, Z1 + PIER)
            w.corner_pier(m, rng, xa, xb, ya, yb, ref.DEEP, PIER_TOP, course=.62, band_every=4, finial_scale=1.7)
    objs.append(m.obj("Z1 tower corner piers", col))
    objs += louvre_bay(col)
    objs += way_out(col)
    return objs


def louvre_bay(col):
    """The louvre window's bay outside the south wall (x 4 .. 8, 1 m out): stepped corbel courses and two end brackets
    under it, a face of small stones with an A01 window, its two sides, the sill slab on top (its top exactly the
    builder's 22: where the climbers stand), the kerb and cheeks with a gold coping. Local x = X - 4, viewer south,
    y = 0 at z 16.5 (the bay's face), the wall's face at y = 1."""
    rng = random.Random(41)
    m = w.Mesh()
    W, D = LOUVRE_X1 - LOUVRE_X0, S0 - SILL_Z0      # 4 x 1
    zb, zt = ref.BEAM_Y, ref.TOP_Y                  # 18.5 .. 22
    # the corbel: three courses stepping back into the wall, brackets at the ends (A01's end corbels)
    for (za, zz, inset) in ((17.9, zb, 0.0), (17.3, 17.9, .3), (16.7, 17.3, .62)):
        xs = w._fill(rng, -.1 + inset, W + .1 - inset, .8, 1.3)
        for p, q in zip(xs, xs[1:]):
            w.block(m, p + w.JOINT * .5, q - w.JOINT * .5, za + w.JOINT * .4, zz - w.JOINT * .4, inset - .06,
                    D + .3, rng=rng, bev=.09, back=False)
    for x in (.05, W - .55):
        w.block(m, x, x + .5, 16.2, 17.9 - w.JOINT * .4, .08, D + .3, rng=rng, bev=.1, back=False)
        w.block(m, x + .08, x + .42, 15.7, 16.2 - w.JOINT * .4, .3, D + .3, rng=rng, bev=.08, back=False)
    # the face: small stones round an A01 window (1.9 wide), a band at the window's sill
    # open: its casing runs back through the bay to the tower's inner face, where the inside's window meets it
    hole = w.arch_window(m, rng, W * .5, sill=19.1, w=1.9, spring=20.55, ring=.42, fr=.28, nv=9, open_=True,
                         depth=D + w.THICK - .3)
    w.ashlar(m, rng, 0.0, W, zb, zt - .05, .58, .6, 1.0, front=0.0, holes=[hole], back=.4)
    w.core(m, 0.0, W, zb, zt, y=.12, holes=[hole])
    # the two sides (stones turned round the corners)
    for xs_, p0, p1 in ((0, (LOUVRE_X0, S0), (LOUVRE_X0, SILL_Z0)), (1, (LOUVRE_X1, SILL_Z0), (LOUVRE_X1, S0))):
        sm = w.Mesh()
        w.ashlar(sm, rng, -.02, D, zb, zt - .05, .58, .5, 1.0, front=0.0, back=.3)
        f = w.frame(p0, p1)
        sm.bm.transform(Matrix.Translation((-LOUVRE_X0, -SILL_Z0, 0)) @ f)
        m.add(sm.bm, sm.uv)
    # the sill: three slabs, their tops exactly 22 (a walked face: nothing stands proud)
    xs = [0.0, 1.35, 2.65, W]
    for p, q in zip(xs, xs[1:]):
        w.block(m, p + .02, q - .02, zt - .3, zt, -.12, D + .5, rng=rng, bev=.04, back=False, tilt=0, push=0)
    # kerb (front, 0.3 deep) and cheeks (the sides, 1 m), a metre high, a gold coping (A01's band)
    for (x0, x1, y0, y1) in ((0.0, W, -.02, .3), (-.3, 0.0, -.02, D), (W, W + .3, -.02, D)):
        long_ = x1 - x0 > 1
        cuts = w._fill(rng, x0, x1, .7, 1.2) if long_ else [x0, x1]
        for p, q in zip(cuts, cuts[1:]):
            w.block(m, p + .02, q - .02, zt + .02, zt + .74, y0, y1, rng=rng, bev=.05, back=False)
        gb, uvl = w._box_bm(x0 - .04, x1 + .04, y0 - .06, y1 + .02, zt + .74, zt + 1.0, w.GOLD)
        w._finish(gb, .07, 2, None, 0, 0)
        w.metre_uvs(gb, uvl, gb.faces, grain=0)
        m.add(gb, uvl)
    ob = m.obj("Z1 louvre window's bay", col, Matrix.Translation((LOUVRE_X0, SILL_Z0, 0)) @
               Matrix(((1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1))))
    return [ob]


def way_out(col):
    """The way out over XII: the north wall's top at 22 between x -1 and 1 - slabs whose tops are exactly the walked
    face, quoined cheeks either side up to the battlement."""
    rng = random.Random(43)
    m = w.Mesh()
    h = ref.NOON_HALF
    for (a, b) in ((-h, 0.0), (0.0, h)):
        w.block(m, a + .02, b - .02, ref.TOP_Y - .3, ref.TOP_Y, Z1 - .02, N1 + .1, rng=rng, bev=.04, back=False, tilt=0,
                push=0)
    for s in (-1, 1):   # cheeks: the wall's cut ends from 22 to the top, quoins (A01)
        x = s * h
        for i in range(2):
            za, zb = ref.TOP_Y + i * .6, ref.TOP_Y + (i + 1) * .6
            wd = .55 if i % 2 == 0 else .4
            a, b = (x - wd, x) if s < 0 else (x, x + wd)
            a, b = (x - wd - .02, x + .02) if s < 0 else (x - .02, x + wd + .02)
            w.block(m, a, b, za + .02, zb - .02, Z1 - .03, N1 + .05, rng=rng, bev=.06, back=False)
    return [m.obj("Z1 way out over XII", col)]


def build():
    out = w.collection("Z1 tower outer walls")
    inn = w.collection("Z1 tower inner walls")
    tp = w.collection("Z1 tower top")
    objs = outer_walls(out) + inner_walls(inn) + top(tp)
    return objs


STILLS = {
    # name: (target, yaw, pitch, dist, lens) - Blender: yaw 0 = from the south (-y)
    "south": ((0.0, 17.5, 12.0), 28, 12, 95, 40),
    "southeast": ((0.0, 36.0, 12.0), 38, 22, 120, 40),
    "north": ((0.0, 54.5, 12.0), 180 + 25, 12, 95, 40),
    "bay": ((6.0, 17.0, 20.0), 30, 14, 22, 40),
    "inside": ((-4.0, 36.0, 10.0), 160, 18, 40, 24),
    "top": ((0.0, 30.0, 23.0), 25, 38, 60, 35),
}

if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    w.clear_scene()
    objs = build()
    print("Z1 tower tris", k.tris(objs))
    for c in ("Z1 tower outer walls", "Z1 tower inner walls", "Z1 tower top"):
        print("  ", c, k.tris(list(bpy.data.collections[c].objects)))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "ct_z1_tower.blend"))
    for s in (args or ["south", "southeast"]):
        if s == "ref":
            ref.build()
            continue
        t, yaw, pitch, dist, lens = STILLS[s]
        w.render(os.path.join(HERE, "stills", "z1", "tower_%s.png" % s), t, yaw, pitch, dist, size=(1200, 900),
                 lens=lens, samples=24)
