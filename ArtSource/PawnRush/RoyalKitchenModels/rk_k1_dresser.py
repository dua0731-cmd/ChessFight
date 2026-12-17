"""Royal kitchen K1 (rk-west, R1097): ① the plate dresser (RoyalKitchenBuilder.Dresser + .Devices Racks), RK_A03.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python rk_k1_dresser.py

  - three tiers down from the gallery (tops 10 / 6.7 / 3.4, x -34..-28, z 8-12-16-20): oak plank tops (flush), plank risers
    with iron straps;
  - a plate rack on each tier's north edge (RK_A03's first piece): two rows of plates (1.35 m, 0.3 m apart) on a base and a
    shelf, curved side cheeks, front lips, iron corner straps - nothing over the two gap places (x -33.25..-31.75 and
    -30.25..-28.75), whose 1.5 x 2.8 m stay clear: the shelf, the lips, the back rails and the base stop at them, the top
    board is over 2.8;
  - the two handfuls of each rack (5 x 2 plates) as their own object with the builder's pivot (gap x, tier top, rack mid);
  - the side boards (RK_A03's second piece): the west board (x -38..-34, to 14) and the three east boards (to the tier + 4),
    vertical planks, iron straps with rivets, a cap;
  - the cubby fronts over racks 2 and 3 (RK_A03's third: planks, a hook rail, the builder's four hanging cups).
One rack mesh (three instances), one handful mesh (six). Writes rk_k1_dresser.blend, stills/k1/dresser_*.png.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_kit as k   # noqa: E402
import rk_walls as w   # noqa: E402
import rk_k1_ref as ref   # noqa: E402
import bpy, bmesh   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

OUT = os.path.join(HERE, "stills", "k1")
REF = os.path.join(OUT, "ref")
X0, X1 = ref.LaneX0, ref.LaneX1        # -34 .. -28
P = ref.Plate                          # 1.35
GAPS = [(g - ref.GapW * .5, g + ref.GapW * .5) for g in ref.GapX]
SOLID = [(X0, GAPS[0][0]), (GAPS[0][1], GAPS[1][0]), (GAPS[1][1], X1)]
PLANK = .7


def plank_face(m, rng, axis, at, out, a0, a1, z0, z1, depth=.09, gap=.035, straps=True, grain_up=True):
    """Vertical oak planks on a face: axis 'x' = the face is x = at (planks along y from a0 to a1), 'y' = y = at (along x);
    out = +1 / -1 the side they stand out to. Iron straps near the top and the foot with rivets (RK_A03's side board)."""
    n = max(1, int(round((a1 - a0) / PLANK)))
    wdt = (a1 - a0) / n
    lo, hi = (at, at + out * depth) if out > 0 else (at + out * depth, at)
    for i in range(n):
        b0, b1 = a0 + i * wdt + gap * .5, a0 + (i + 1) * wdt - gap * .5
        dz = rng.uniform(-.03, 0)
        if axis == "x":
            w.block(m, lo, hi, z0, z1 + dz, b0, b1, mat=w.OAK, bev=.012, seg=1, back=False, tilt=0)
        else:
            w.block(m, b0, b1, z0, z1 + dz, lo, hi, mat=w.OAK, bev=.012, seg=1, back=False, tilt=0)
    if not straps:
        return
    sl, sh = (hi - .005, hi + .03) if out > 0 else (lo - .03, lo + .005)
    for zc in ([z1 - .6] + ([z0 + .6] if z1 - z0 > 2.0 else [])):
        if axis == "x":
            w.block(m, sl, sh, zc - .3, zc + .3, a0 + .05, a1 - .05, mat=w.IRON, bev=.01, seg=1, back=False, tilt=0,
                    rects=[(0, 0, 1, 1)])
        else:
            w.block(m, a0 + .05, a1 - .05, zc - .3, zc + .3, sl, sh, mat=w.IRON, bev=.01, seg=1, back=False, tilt=0,
                    rects=[(0, 0, 1, 1)])
        r = int((a1 - a0) / .8)
        for j in range(r + 1):
            t = a0 + .15 + (a1 - a0 - .3) * j / max(1, r)
            nrm = (out, 0, 0) if axis == "x" else (0, out, 0)
            p = (sh if out > 0 else sl, t, zc) if axis == "x" else (t, sh if out > 0 else sl, zc)
            w.dome(m, p, nrm, .12, .07, seg=8)


def plate_bm():
    """A plate: a shallow glazed dish 1.35 across with a gold rim (RK_A03), turned round z, 0.075 thick."""
    r = P * .5
    prof = [(0, 0), (r * .62, 0), (r * .88, .028), (r * .985, .052), (r, .065), (r * .985, .078), (r * .9, .07),
            (r * .64, .036), (0, .036)]
    mats = [w.GLAZE, w.GLAZE, w.GLAZE, w.GOLD, w.GOLD, w.GOLD, w.GLAZE, w.GLAZE]
    return k.lathe(prof, segments=20, mat=mats, close_top=False, close_bottom=False)


def add_plate(m, x, y, zc, rng=None):
    """A plate standing on its rim, its face to +-x, centred (x, y, zc), a little leant."""
    lean = math.radians(rng.uniform(-3, 3)) if rng else 0.0
    mx = (Matrix.Translation((x, y, zc)) @ Matrix.Rotation(lean, 4, "Y") @ Matrix.Rotation(-math.pi * .5, 4, "Y") @
          Matrix.Translation((0, 0, -.036)))
    w.add_bm(m, plate_bm(), None, mx, smooth=True)


def cheek_bm(x0, x1, ys, top):
    """A rack's side cheek (RK_A03): straight back, a stepped scroll front - a prism in (y, z) through x0..x1."""
    pts = [(-.1, 0.0), (P + .1, 0.0), (P + .1, 2.98)]
    pts += [(P + .1 - .55 * t, 2.98 + .05 * math.sin(math.pi * t)) for t in (.33, .66, 1.0)]
    # the upper scroll down to the shelf, then the lower one out to the foot
    for t in [i / 8 for i in range(1, 9)]:
        pts.append((P - .45 - .55 * t + .12 * math.sin(math.pi * t), 2.98 - 1.36 * t))
    pts.append((-.02, 1.5))
    for t in [i / 6 for i in range(1, 7)]:
        pts.append((-.02 - .08 * math.sin(math.pi * t), 1.5 - 1.1 * t))
    pts.append((-.1, .3))
    bm = k.prism([(u, v) for u, v in pts], x0, x1)
    # prism is along z: map (u, v, w) -> (y, z, x)
    bm.transform(Matrix(((0, 0, 1, 0), (1, 0, 0, ys), (0, 1, 0, top), (0, 0, 0, 1))))
    return bm


def rack(rng):
    """One plate rack in a frame where the tier top is z 0 and the rack's south face y 0 (north y P); x is the kitchen's."""
    m = w.Mesh()
    t0, sh = 0.0, P                 # rows: plates z 0..P and P+0.1..2P+0.1
    for a, b in GAPS:   # a low threshold board through the gap places (the builder's base runs on under them)
        w.block(m, a, b, t0, t0 + .06, -.06, P + .06, mat=w.OAK, bev=.02, seg=1, back=False, tilt=0)
    for a, b in SOLID:
        w.block(m, a, b, t0, t0 + .16, -.06, P + .06, mat=w.OAK, bev=.03, seg=1, back=False, tilt=0)   # base
        w.block(m, a, b, sh, sh + ref.RackShelf, -.06, P + .06, mat=w.OAK, bev=.025, seg=1, back=False, tilt=0)   # shelf
        for zl in (t0 + .1, sh + .06):                                                         # front lips
            w.block(m, a, b, zl, zl + .22, -.12, .02, mat=w.OAK, bev=.03, seg=1, back=False, tilt=0)
        for zb in (.85, sh + ref.RackShelf + .85):                                             # back rails
            w.block(m, a, b, zb, zb + .2, P - .1, P + .04, mat=w.OAK, bev=.03, seg=1, back=False, tilt=0)
        plank_face(m, rng, "y", P - .02, +1, a, b, .16, ref.RackH, depth=.08, straps=False)   # back boards
    # the top board over everything (its underside at 2.8: the gaps keep their 2.8 m), iron caps on its four corners
    w.block(m, X0 - .1, X1 + .1, ref.RackH + .005, ref.RackH + .24, -.1, P + .12, mat=w.OAK, bev=.05, seg=2, back=False,
            tilt=0)
    for xc, sx in ((X0 - .1, 1), (X1 + .1, -1)):
        for yc, sy in ((-.1, 1), (P + .12, -1)):
            xa, xb = sorted((xc - sx * .02, xc + sx * .32))
            ya, yb = sorted((yc - sy * .02, yc + sy * .32))
            w.block(m, xa, xb, ref.RackH - .01, ref.RackH + .26, ya, yb, mat=w.IRON, bev=.02, seg=1, back=False, tilt=0)
            w.dome(m, ((xa + xb) * .5, yc - sy * .02, ref.RackH + .12), (0, -sy, 0), .05, .035, seg=6)
            w.dome(m, (xc - sx * .02, (ya + yb) * .5, ref.RackH + .12), (-sx, 0, 0), .05, .035, seg=6)
    # cheeks at both ends (inside the lane: the gap places start 0.75 m in): a scrolled side, a front post, iron corners
    for xa, xb in ((X0, X0 + .25), (X1 - .25, X1)):
        w.add_bm(m, cheek_bm(xa, xb, 0.0, 0.0), w.OAK, smooth=False)
        west = xa == X0
        w.block(m, xa, xb, 0.0, ref.RackH, -.1, .12, mat=w.OAK, bev=.04, seg=2, back=False, tilt=0)   # front post
        # L-shaped iron corners on the post (front face + outer side) at the foot, the shelf and under the top
        out = xa if west else xb
        for zc in (.18, P + .05, ref.RackH - .2):
            w.block(m, xa - .02, xb + .02, zc - .17, zc + .17, -.12, -.09, mat=w.IRON, bev=.012, seg=1, back=False, tilt=0)
            lo, hi = (out - .02, out + .002) if west else (out - .002, out + .02)
            w.block(m, lo, hi, zc - .17, zc + .17, -.12, .3, mat=w.IRON, bev=.012, seg=1, back=False, tilt=0)
            for xx in (xa + .07, xb - .07):
                w.dome(m, (xx, -.12, zc), (0, -1, 0), .045, .03, seg=6)
            for yy in (-.06, .2):
                w.dome(m, (lo if west else hi, yy, zc), (-1 if west else 1, 0, 0), .045, .03, seg=6)
        # the back corner strap up the cheek's rear edge
        lo, hi = (out - .02, out + .002) if west else (out - .002, out + .02)
        w.block(m, lo, hi, .05, ref.RackH - .05, P - .2, P + .06, mat=w.IRON, bev=.012, seg=1, back=False, tilt=0)
        for zz in (.4, 1.4, 2.4):
            w.dome(m, (lo if west else hi, P - .07, zz), (-1 if west else 1, 0, 0), .045, .03, seg=6)
    # the plates that stay
    for a, b in SOLID:
        x = a + ref.Slot * .5
        while x < b:
            for row in range(ref.RackRows):
                add_plate(m, x, P * .5, P * .5 + row * (P + ref.RackShelf) + .01, rng)
            x += ref.Slot
    return m


def handful(rng):
    """The handful the plate washer takes (five plates, two rows), its pivot (gap x, tier top, rack middle) at 0."""
    m = w.Mesh()
    for p in range(ref.HandfulPlates):
        add_plate(m, -2 * ref.Slot + p % 5 * ref.Slot, 0.0, P * .5 + p // 5 * (P + ref.RackShelf) + .01, rng)
    return m


def cup(m, x, y, zc, rail_z0):
    """A teacup hanging by its handle from an iron hook (RK_A03): glazed, a gold rim, in the builder's cylinder (0.45
    across, centred x, y, zc); hung by the handle at its top, its mouth out to the cooks and a little up."""
    prof = [(0, -.2), (.08, -.2), (.09, -.17), (.16, -.15), (.205, -.08), (.225, .04), (.228, .17), (.215, .17),
            (.2, .05), (.16, -.08), (0, -.12)]
    mats = [w.GOLD, w.GOLD, w.GLAZE, w.GLAZE, w.GLAZE, w.GLAZE, w.GOLD, w.GLAZE, w.GLAZE, w.GLAZE]
    tip = Matrix.Translation((x, y, zc)) @ Matrix.Rotation(math.radians(70), 4, "X")
    w.add_bm(m, k.lathe(prof, segments=14, mat=mats), None, tip, smooth=True)
    # the handle: a loop on the cup's top side
    ring = [tip @ Vector((0, .2 + .13 * math.sin(math.pi * i / 8), .12 * math.cos(math.pi * i / 8))) for i in range(9)]
    for p0, p1 in zip(ring, ring[1:]):
        w.cylinder(m, p0, p1, .03, mat=w.GLAZE, seg=6, caps=False)
    # the hook: down from the rail through the handle's loop, a curled tip
    eye = tip @ Vector((0, .25, 0))
    for p0, p1 in (((x, eye.y, rail_z0 + .02), (x, eye.y, eye.z - .05)),
                   ((x, eye.y, eye.z - .05), (x, eye.y - .08, eye.z + .02))):
        w.cylinder(m, p0, p1, .032, seg=6)
    w.dome(m, (x, eye.y, rail_z0), (0, 0, -1), .07, .04, seg=8)   # the hook's collar on the rail


def cubby_front(m, rng, r):
    """The board over rack r (r 1, 2): x -34..-28 from the rack's top to the rack above's top, its south face planked with
    a hook rail and the builder's cups (x -33.25 + 1.5 k, 0.6 over the board's foot, 0.25 south of it)."""
    top = ref.TierY[r]
    z1 = ref.RackZ[r]
    zs = z1 - P
    za, zb = top + ref.RackH, ref.TierY[r - 1] + ref.RackH
    w.block(m, X0, X1, za + .2, zb, zs + .09, z1, mat=w.OAK, bev=.05, seg=2, back=False, tilt=0)
    plank_face(m, rng, "y", zs + .09, -1, X0, X1, za + .2, zb - .3, straps=False)
    w.block(m, X0 - .05, X1 + .05, zb - .3, zb, zs - .1, z1 + .05, mat=w.OAK, bev=.04, seg=2, back=False, tilt=0)   # cap rail
    hz = top + ref.RackH + .6 + .55
    w.block(m, X0, X1, hz, hz + .28, zs - .24, zs + .09, mat=w.OAK, bev=.03, seg=1, back=False, tilt=0)   # hook rail
    x = X0 + .75
    while x < X1:
        cup(m, x, zs - .25, top + ref.RackH + .6, hz)
        x += 1.5


def tiers(m, rng):
    z = ref.DresserZ0
    for r in range(3):
        z1, top = ref.RackZ[r], ref.TierY[r]
        below = ref.TierY[r + 1]
        # the top: planks along x, flush (the walk), the rack stands on the north 1.35
        n = int(round((z1 - z) / .65))
        for i in range(n):
            ya, yb = z + (z1 - z) * i / n + .015, z + (z1 - z) * (i + 1) / n - .015
            w.block(m, X0, X1, top - .12, top, ya, yb, mat=w.OAK, bev=.02, seg=1, back=False, tilt=0)
        # the riser on the north face (open above the tier below)
        plank_face(m, rng, "y", z1 - .09, +1, X0, X1, below, top - .02)
        z = z1


def side_boards(m, rng):
    zt = ref.GalleryY + 4.0
    # the west board: its lane face, its south (gallery) and north (scullery) faces, a cap
    plank_face(m, rng, "x", X0 - .09, +1, ref.DresserZ0, ref.LaneZ0, ref.TierY[2], zt)
    plank_face(m, rng, "y", ref.DresserZ0 + .09, -1, ref.RoomX0, X0, ref.GalleryY, zt)
    plank_face(m, rng, "y", ref.LaneZ0 - .09, +1, ref.RoomX0, X0, ref.TableY, zt)
    w.block(m, ref.RoomX0, X0 + .12, zt, zt + .25, ref.DresserZ0 - .12, ref.LaneZ0 + .12, mat=w.OAK, bev=.05, seg=2,
            back=False, tilt=0)
    # the east boards, one a tier, the tier + 4 m: both faces (the lane's and the cooks')
    z = ref.DresserZ0
    for r in range(3):
        z1, top = ref.RackZ[r], ref.TierY[r]
        bt = top + 4.0
        xa, xb = X1, X1 + ref.Wall
        w.block(m, xa + .08, xb - .08, 0.0, bt, z + .02, z1 - .02, mat=w.OAK, bev=.0, seg=1, back=False, tilt=0)
        plank_face(m, rng, "x", xa + .09, -1, z, z1, top, bt)
        plank_face(m, rng, "x", xb - .09, +1, z, z1, 0.0, bt)
        plank_face(m, rng, "y", z1 - .09, +1, xa, xb, ref.TierY[r + 1], bt, depth=.09, straps=False)
        w.block(m, xa - .06, xb + .06, bt, bt + .22, z - .04, z1 + .04, mat=w.OAK, bev=.05, seg=2, back=False, tilt=0)
        z = z1


def build(collection=None):
    col = collection or bpy.data.collections.new("K1 dresser")
    if col.name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(col)
    rng = random.Random(41)
    objs = []
    body = w.Mesh()
    tiers(body, rng)
    side_boards(body, rng)
    for r in (1, 2):
        cubby_front(body, rng, r)
    objs.append(body.obj("RK dresser (tiers, boards, cubby fronts)", col))
    rm = rack(random.Random(5)).mesh("RK plate rack")
    hm = handful(random.Random(6)).mesh("RK plate handful")
    for r in range(3):
        ob = bpy.data.objects.new("RK plate rack %d" % (r + 1), rm)
        col.objects.link(ob)
        ob.matrix_world = Matrix.Translation((0.0, ref.RackZ[r] - P, ref.TierY[r]))
        objs.append(ob)
        for g, gx in enumerate(ref.GapX):
            h = bpy.data.objects.new("RK rack %d handful %d plates" % (r + 1, g + 1), hm)
            col.objects.link(h)
            h.matrix_world = Matrix.Translation((gx, ref.RackZ[r] - P * .5, ref.TierY[r]))   # the builder's pivot
            objs.append(h)
    for o in objs:
        w._weighted(o)
    return objs


def main():
    import rk_k1_room_walls as walls, rk_k1_gallery as gallery
    w.clear_scene()
    objs = build()
    uniq = {o.data.name: o for o in objs}
    print("[k1 dresser] %d objects, %d tris (unique)" % (len(objs), k.tris(uniq.values())))
    for name, o in uniq.items():
        print("   %-44s %6d tris" % (name, k.tris([o])))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rk_k1_dresser.blend"))
    # the rack alone, the sheet's view (from the front left, a little above)
    for o in objs:
        o.hide_render = not o.name.startswith("RK plate rack 1") and "rack 1 handful" not in o.name
    rr = w.render(os.path.join(OUT, "dresser_rack.png"), (-31.0, 11.3, 11.5), -32, 18, 15, size=(900, 720), lens=50)
    w.compare2(os.path.join(REF, "A03_dresser_tier.png"), rr, os.path.join(OUT, "dresser_rack_compare.png"))
    for o in objs:
        o.hide_render = False
    gallery.build()
    walls.build()
    ref.build(["dresser", "rack", "cubby"])
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rk_k1_dresser.blend"))
    a = w.render(os.path.join(OUT, "dresser_all.png"), (-31.0, 16.0, 6.0), 30, 50, 22, size=(1100, 1000), lens=40)
    w.compare_n((os.path.join(REF, "C_dresser.png"), a), os.path.join(OUT, "dresser_concept_compare.png"), trim_last=False)
    hidden = [o for o in bpy.data.objects if "rack 1" in o.name or o.name.startswith("RK plate rack 1")]
    for o in hidden:
        o.hide_render = True
    c = w.render(os.path.join(OUT, "dresser_cubby.png"), (-31.0, 14.6, 11.2), 0, 6, 10, size=(900, 700), lens=50)
    for o in hidden:
        o.hide_render = False
    w.compare2(os.path.join(REF, "A03_cubby_front.png"), c, os.path.join(OUT, "dresser_cubby_compare.png"))
    s = w.render(os.path.join(OUT, "dresser_side.png"), (-27.5, 10.0, 7.0), 90, 5, 17, size=(800, 900), lens=45)
    w.compare2(os.path.join(REF, "A03_side_board.png"), s, os.path.join(OUT, "dresser_side_compare.png"))


if __name__ == "__main__":
    main()
