"""Royal kitchen K1 (rk-west, R1097): the servants' gallery along the south wall (RoyalKitchenBuilder.Gallery) - its
flagstone walk (flush, the builder's top 10), the cream stone front edge over corbels (RK_A02's gallery edge), the ashlar
face under it, the rail (RK_A02: oak posts with brass balls, turned balusters, iron straps and rivets) on the builder's
rail (x -28..8, z 7.7..8, 1.2 m), the shut east end (x 8..8.5, 4 m). The threshold and the door's arch are the south
wall's (rk_walls.door_bay in rk_k1_room_walls.py). RK_A02's stone stair has no place in the builder's kitchen: not built.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python rk_k1_gallery.py

Writes rk_k1_gallery.blend, stills/k1/gallery_*.png and gallery_rail_compare / gallery_edge_compare.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_kit as k   # noqa: E402
import rk_walls as w   # noqa: E402
import rk_k1_ref as ref   # noqa: E402
import bpy   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

OUT = os.path.join(HERE, "stills", "k1")
REF = os.path.join(OUT, "ref")
G = ref.GalleryY                     # the walk, 10
X0, X1 = ref.RoomX0, ref.GalleryX1   # -38 .. 8
RAIL_X0 = ref.LaneX1                 # -28: the rail from the dresser's east board to the shut east end
FRONT_Y = ref.GalleryZ1              # 8 (Blender y): the gallery's front face
EDGE_H, EDGE_OUT, EDGE_IN = .65, .15, 1.0   # the front edge stones: tall, proud of the face, deep into the walk
SECTION = 2.4                        # rail posts 2.4 m apart (fifteen sections from -28 to 8; A02: 5.5 posts' widths between)
POST, POST_H = .4, 1.42
FACE_IN = .35                        # the ashlar face set back into the collider, so the corbels and the edge overhang it


def front_edge(rng):
    """Edge stones, corbels and the ashlar face, in the front's frame (x 0 at the shut east end going west, -y north)."""
    m = w.Mesh()
    L = X1 - RAIL_X0
    xs = w._fill(rng, 0.0, L, 1.6, 2.5)
    for a, b in zip(xs, xs[1:]):
        # flush top (a small round only on the walk's edge), a big round nose over the drop
        w.block(m, a + w.JOINT * .3, b - w.JOINT * .3, G - EDGE_H, G, -EDGE_OUT, EDGE_IN, bev=.06, seg=3, rng=rng,
                tilt=0.0, back=False)
        w.block(m, a + w.JOINT * .3 + .02, b - w.JOINT * .3 - .02, G - EDGE_H - .12, G - EDGE_H + .2, -EDGE_OUT - .06,
                EDGE_IN - .2, bev=.1, seg=3, rng=rng, tilt=0.0, back=False)       # the nose's lower roll (A02)
    # corbels: a bracket of two rounded stones every 1.0 m (A02's row of scrolls) under the overhanging edge
    x = .5
    while x < L - .3:
        w.block(m, x - .27, x + .27, G - EDGE_H - .6, G - EDGE_H - .03, -.1, FACE_IN + .1, bev=.22, seg=3, rng=rng, tilt=0.0)
        w.block(m, x - .21, x + .21, G - EDGE_H - 1.1, G - EDGE_H - .55, .08, FACE_IN + .1, bev=.18, seg=3, rng=rng, tilt=0.0)
        x += 1.0
    # the ashlar face down to the kitchen floor
    w.ashlar(m, rng, 0.0, L, 0.0, G - EDGE_H - .12, front=FACE_IN - .03, stagger=0.0, ends=(0.0, L))
    w.quads(m, [[(0.0, 0.0), (L, 0.0), (L, G), (0.0, G)]], FACE_IN + .3, w.SOOT, scale=1.0)
    return m


def rail_section(rng):
    """One rail section, x 0..SECTION, a post at x 0 (the next section's post closes it); local -y = north (the drop)."""
    m = w.Mesh()
    post(m, 0.0)
    a, b = POST * .5, SECTION - POST * .5
    # top rail: oak cased in iron (A02: the dark band with rivets along the front, over the top); bottom rail oak
    w.block(m, a - .02, b + .02, G + .9, G + 1.18, -.15, .15, mat=w.IRON, bev=.03, seg=2, back=False, tilt=0, rects=[(0, 0, 1, 1)])
    w.block(m, a - .02, b + .02, G + .84, G + .92, -.12, .12, mat=w.OAK, bev=.02, seg=1, back=False, tilt=0)
    w.block(m, a - .02, b + .02, G + .02, G + .22, -.13, .13, mat=w.OAK, bev=.04, seg=2, back=False, tilt=0)
    n = 5
    for i in range(n):
        x = a + .25 + (b - a - .5) * i / (n - 1)
        for side in (-1, 1):
            w.dome(m, (x, side * .15, G + 1.04), (0, side, 0), .05, .035)
    # turned balusters (A02: a vase on a neck, square-ish ends)
    prof = [(.0, 0), (.088, 0), (.088, .08), (.06, .11), (.064, .16), (.09, .27), (.094, .33), (.072, .44), (.048, .5),
            (.055, .53), (.082, .55), (.082, .62), (0, .62)]
    nb = 5
    for i in range(nb):
        x = a + (b - a) * (i + .5) / nb
        bm = k.lathe(prof, segments=8, close_top=True, close_bottom=True)
        w.add_bm(m, bm, w.OAK, Matrix.Translation((x, 0, G + .22)) @ Matrix.Rotation(math.pi / 10, 4, "Z"))
    return m


def post(m, x):
    """A rail post at x: oak, a cap, a brass ball on a neck, iron straps round its top and foot with rivets."""
    h = POST * .5
    w.block(m, x - h, x + h, G, G + POST_H, -h, h, mat=w.OAK, bev=.04, seg=2, back=False, tilt=0)
    w.block(m, x - h - .04, x + h + .04, G + POST_H, G + POST_H + .08, -h - .04, h + .04, mat=w.OAK, bev=.025, seg=2,
            back=False, tilt=0)
    neck = [(0, 0), (.09, 0), (.07, .05), (.06, .08), (0, .08)]
    w.add_bm(m, k.lathe(neck, segments=12, close_bottom=True), w.BRASS, Matrix.Translation((x, 0, G + POST_H + .08)))
    ball = [(math.sin(math.pi * i / 10) * .19, .19 - math.cos(math.pi * i / 10) * .19) for i in range(11)]
    w.add_bm(m, k.lathe(ball, segments=16), w.BRASS, Matrix.Translation((x, 0, G + POST_H + .14)), smooth=True)
    for z0, z1 in ((G + 1.0, G + 1.2), (G + .1, G + .3)):
        w.block(m, x - h - .02, x + h + .02, z0, z1, -h - .02, h + .02, mat=w.IRON, bev=.01, seg=1, back=False, tilt=0,
                rects=[(0, 0, 1, 1)])
        for side in (-1, 1):
            w.dome(m, (x + side * .09, -h - .02, (z0 + z1) * .5), (0, -1, 0), .035, .025)
            w.dome(m, (x + side * .09, h + .02, (z0 + z1) * .5), (0, 1, 0), .035, .025)


def shut_end(rng):
    """The gallery's shut east end: a 4 m ashlar parapet with a coping on the walk (x 8..8.5), and the gallery's east face
    down to the floor. Frame: walking north along x 8, local -y = east."""
    m = w.Mesh()
    # parapet: two-sided (the walk and the kitchen see it)
    zc = G + 4.0 - .5
    for i, (z0, z1) in enumerate(((G, G + 1.75), (G + 1.75, zc))):
        xs = w._fill(rng, 0.0, ref.GalleryZ1, 1.4, 2.6)
        for a, b in zip(xs, xs[1:]):
            w.block(m, a + w.JOINT * .5, b - w.JOINT * .5, z0 + w.JOINT * .5, z1 - w.JOINT * .5, -.55, .05, rng=rng,
                    back=False)
    xs = w._fill(rng, 0.0, ref.GalleryZ1, 1.2, 1.8)
    for a, b in zip(xs, xs[1:]):
        w.block(m, a + w.JOINT * .5, b - w.JOINT * .5, zc + w.JOINT * .5, G + 4.0, -.65, .15, rng=rng, back=False)
    # the gallery's east face (x 8, z 0..10), seen from the kitchen floor
    w.ashlar(m, rng, 0.0, ref.GalleryZ1, 0.0, G, front=-.03, stagger=0.0, ends=(0.0, ref.GalleryZ1))
    return m


def walk():
    """The gallery's walk: flagstone, flush at 10 (the builder's top), to the edge stones; west of the rail to the face."""
    m = w.Mesh()
    bm = k.prism([(X0, 0.0), (X1, 0.0), (X1, FRONT_Y - EDGE_IN), (RAIL_X0, FRONT_Y - EDGE_IN), (RAIL_X0, FRONT_Y),
                  (X0, FRONT_Y)], G - .3, G)
    bmesh_drop_bottom(bm)
    w.add_bm(m, bm, w.FLAGSTONE, smooth=False)
    return m


def bmesh_drop_bottom(bm):
    import bmesh
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.normal.z < -.5], context="FACES")


def build(collection=None):
    col = collection or bpy.data.collections.new("K1 gallery")
    if col.name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(col)
    rng = random.Random(7)
    objs = [walk().obj("RK gallery walk", col)]
    fe = front_edge(rng).obj("RK gallery front edge", col)
    fe.matrix_world = w.run_frame((X1, FRONT_Y), (RAIL_X0, FRONT_Y))
    objs.append(fe)
    # the rail: one section mesh, ten instances, the last post on its own
    me = rail_section(random.Random(3)).mesh("RK gallery rail section")
    frame = w.run_frame((X1, FRONT_Y - .15), (RAIL_X0, FRONT_Y - .15))
    n = int(round((X1 - RAIL_X0) / SECTION))
    for i in range(n):
        ob = bpy.data.objects.new("RK gallery rail %d" % (i + 1), me)
        col.objects.link(ob)
        ob.matrix_world = frame @ Matrix.Translation((i * SECTION, 0, 0))
        w._weighted(ob)
        objs.append(ob)
    last = w.Mesh()
    post(last, 0.0)
    lo = last.obj("RK gallery rail end post", col)
    lo.matrix_world = frame @ Matrix.Translation((n * SECTION, 0, 0))
    objs.append(lo)
    se = shut_end(random.Random(9)).obj("RK gallery shut east end", col)
    se.matrix_world = w.run_frame((X1 + ref.Wall, 0.0), (X1 + ref.Wall, FRONT_Y)) if False else \
        w.run_frame((X1, 0.0), (X1, FRONT_Y))
    objs.append(se)
    return objs


def main():
    import rk_k1_room_walls as walls
    w.clear_scene()
    objs = build()
    uniq = {o.data.name: o for o in objs}
    print("[k1 gallery] %d objects, %d tris (unique)" % (len(objs), k.tris(uniq.values())))
    walls.build()
    ref.build(["gallery", "dresser tier 1"])
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rk_k1_gallery.blend"))
    r = w.render(os.path.join(OUT, "gallery_rail.png"), (-2.0, 7.85, 10.8), 160, 10, 9, size=(900, 700), lens=50)
    w.compare2(os.path.join(REF, "A02_rail.png"), r, os.path.join(OUT, "gallery_rail_compare.png"))
    e = w.render(os.path.join(OUT, "gallery_edge.png"), (-6.0, 7.0, 9.0), 150, 22, 14, size=(900, 650), lens=50)
    w.compare2(os.path.join(REF, "A02_gallery_edge.png"), e, os.path.join(OUT, "gallery_edge_compare.png"))
    a = w.render(os.path.join(OUT, "gallery_all.png"), (-12.0, 4.0, 10.0), 150, 18, 48, size=(1400, 900), lens=35)
    w.compare_n((os.path.join(REF, "C_gallery.png"), a), os.path.join(OUT, "gallery_concept_compare.png"), trim_last=False)


if __name__ == "__main__":
    main()
