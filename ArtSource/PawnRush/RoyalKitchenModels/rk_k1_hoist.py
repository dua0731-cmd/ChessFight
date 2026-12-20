"""Royal kitchen K1 (R1097, 2026-12-19): the plate racks' hoists - wire plate baskets let down on ropes from pulleys on
beams over the dresser - and one loose plate, for ① the plate racks' new staging.

The user, on the racks: "접시 꽂이는 연출 애니메이션 부터 다시 만들어야 해 지금 너무 부자연스러워". A washer's big hand on a
long arm came first (rk_k1_hand, gone): "아니 뭔 고무고무냐? ㅋㅋ" - the arm came down from the sky like a rubber man's.
Picked instead (12-19): "도르래 바구니" - a pulley over every gap lets a wire basket of wet plates down over the drop north
of it; the basket swings in against the rack and tips them into the gap; on the top row the empty basket comes down first
with a hook and pulls the dry handful out.

  rk_k1_basket  - a wire plate basket: oak tray and middle shelf (the rack's two rows, RoyalKitchenTimes.HandfulRest), iron
                  corner posts, wire sides and back, open to the south (the face it tips out of), a bail and a ring on top.
                  Frame: the built "RK rack R basket G" - the origin on the plates' foot middle, x east, y up, z north.
  rk_k1_hook    - the top row's hook: two iron arms from the basket's front top edge out and down to a bar across.
                  Frame: "RK rack 1 hook G", its hinge (PlateRacks folds it up when it is not pulling).
  rk_k1_rope    - one metre of hoist rope down -y from its origin (PlateRacks stretches it pulley to ring).
  rk_k1_sheave  - a pulley's wheel (12-20): grooved rim, five spokes, hub; origin on its axle, it turns about z.
                  Frame: "RK rack R sheave G" (PlateRacks turns it by the rope's run).
  rk_k1_hoist_1..3 - a row's hoist beam: an oak beam from the west wall out over the dresser to a post on the east board
                  (or the scullery's tiled screen), a knee brace at the wall, and the two gaps' pulley blocks.
                  Frame: "RK rack R hoist" - x and y the kitchen's, z from the row's hover line.
  rk_k1_plate   - one plate standing on its rim, its faces to +-x, centred: hung on every "RK moving plate".
  rk_k1_shard_<set>_<piece> - the pieces a plate breaks into on the scullery's flagstones (the user, 12-19: "최종 밑은
                  깨지게 해줘", then "종이가 찢어져 보이잖아 유리가 깨져 보이게"): three breaks of eight Voronoi pieces each,
                  closed where they broke, lying flat (face up, y), each about its own middle; their middles and reach in
                  the plate's flat frame are printed and kept in RoyalKitchenTimes.ShardMiddle / ShardReach.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python rk_k1_hoist.py

Writes Assets/Resources/RoyalKitchen/Models/K1/rk_k1_{basket,hook,rope,hoist_1,hoist_2,hoist_3,plate}.fbx and
stills/k1/hoist_*.png. Numbers below are RoyalKitchenTimes' / RoyalKitchenBuilder's (keep them together).
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_kit as k   # noqa: E402
import rk_walls as w   # noqa: E402
import rk_k1_ref as ref   # noqa: E402
import rk_k1_dresser as dresser   # noqa: E402

OUT = os.path.join(HERE, "stills", "k1")
P = ref.Plate
# the basket (RoyalKitchenTimes: BasketW, BasketBack, BasketFront, BasketTop, BasketRing; HookHinge, HookReach, HookDrop)
HALF_W, BACK, FRONT, TOP, RING = .82, .8, -.74, 2.92, 3.55
SHELF = P + ref.RackShelf            # the upper row's foot (1.45)
HOOK_REACH, HOOK_DROP, HOOK_HALF = .53, .3, .64
# the hoists (RoyalKitchenTimes: PulleyY; RoyalKitchenBuilder: RoomX0, LaneX1, the boards' tops)
WEST, BEAM_EAST, BEAM_Y0, BEAM_Y1, POST_X = -38.0, -27.35, 21.0, 21.6, -27.75
PULLEY_Y = 20.3                      # the sheave's axle: the rope leaves its rim here, level with it
GAP_X = (-32.5, -29.5)
# 12-20 (the user, on a close look up at a pulley: "접시 연결부 상호작용 하게 모델링 해"): the sheave was a slab wider
# than its cheeks with the rope poking out of its bottom. Now it is its own model (rk_k1_sheave, PlateRacks turns it by
# the rope's run), the rope comes off its rim straight down to the basket and over its top in the groove, and its tail runs
# under the beam to an eye: gap 1's west to the wall brace, gap 2's east to the post. (RoyalKitchenTimes: SheaveR, SheaveX)
SHEAVE_R = .24                       # the groove's bottom, where the rope lies
SHEAVE_SIDE = (-1, 1)                # the sheave's centre from the gap's line, in SHEAVE_R: gap 1 west of it, gap 2 east
TAIL_TO = (-35.0, POST_X - .22)      # where each tail ends
POST_FOOT = (10.7, 7.4, 4.4)         # east board 2 / 3 tops, the tiled screen's


def B(u):
    """A point of the Unity frame (x east, y up, z north) in Blender (x, z, y)."""
    return Vector((u[0], u[2], u[1]))


def box(m, lo, hi, mat, bev=.0):
    """An axis box between two Unity corners."""
    lo, hi = Vector(lo), Vector(hi)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    c, s = (lo + hi) * .5, hi - lo
    w.add_bm(m, bm, mat, Matrix.Translation(B(c)) @ Matrix.Diagonal(B(s).to_4d()), smooth=False)
    if bev:
        pass


def bar(m, a, b, r, mat=w.IRON, seg=8):
    w.cylinder(m, B(a), B(b), r, mat, seg)


def basket(m):
    # the oak tray under the lower row and the shelf under the upper one (slats with gaps for the drips)
    for y0, y1 in ((-.1, -.01), (SHELF - .09, SHELF - .005)):
        for i in range(5):
            x0 = -HALF_W + .02 + i * (2 * HALF_W - .04) / 5
            box(m, (x0 + .015, y0, FRONT), (x0 + (2 * HALF_W - .04) / 5 - .015, y1, BACK), w.OAK)
        bar(m, (-HALF_W, (y0 + y1) * .5, FRONT), (HALF_W, (y0 + y1) * .5, FRONT), .035)   # an iron edge on the open face
    # the corner posts and the top frame
    for x in (-HALF_W, HALF_W):
        for z in (FRONT, BACK):
            box(m, (x - .04, -.12, z - .04), (x + .04, TOP + .04, z + .04), w.IRON)
        bar(m, (x, TOP, FRONT), (x, TOP, BACK), .04)
    bar(m, (-HALF_W, TOP, BACK), (HALF_W, TOP, BACK), .04)
    bar(m, (-HALF_W, TOP, FRONT), (HALF_W, TOP, FRONT), .04)
    # wire sides and back: rails and uprights
    for y in (.45, SHELF - .05, 2.3):
        for x in (-HALF_W, HALF_W):
            bar(m, (x, y, FRONT), (x, y, BACK), .025)
        bar(m, (-HALF_W, y, BACK), (HALF_W, y, BACK), .025)
    for i in range(1, 6):
        z = FRONT + (BACK - FRONT) * i / 6
        for x in (-HALF_W, HALF_W):
            bar(m, (x, -.05, z), (x, TOP, z), .02)
    for i in range(1, 7):
        x = -HALF_W + 2 * HALF_W * i / 7
        bar(m, (x, -.05, BACK), (x, TOP, BACK), .02)
    # the bail: an arch from the sides' middles up to the ring
    zb = (FRONT + BACK) * .5
    pts = [Vector((HALF_W * math.cos(math.pi * t / 10), TOP + (RING - .12 - TOP) * math.sin(math.pi * t / 10), zb)) for t in range(11)]
    for a, b in zip(pts, pts[1:]):
        bar(m, a, b, .035, seg=6)
    ring = k.lathe([(.07, -.03), (.12, -.03), (.12, .03), (.07, .03)], segments=14, close_top=False, close_bottom=False)
    w.add_bm(m, ring, w.IRON, Matrix.Translation(B((0, RING, zb))) @ Matrix.Rotation(math.pi * .5, 4, "Y"), smooth=True)


def hook(m):
    for x in (-HOOK_HALF, HOOK_HALF):
        bar(m, (x, 0, 0), (x, .04, -HOOK_REACH * .6), .04)
        bar(m, (x, .04, -HOOK_REACH * .6), (x, -.05, -HOOK_REACH), .04)
        bar(m, (x, -.05, -HOOK_REACH), (x, -HOOK_DROP, -HOOK_REACH - .02), .04)
    bar(m, (-HOOK_HALF - .03, -HOOK_DROP, -HOOK_REACH - .02), (HOOK_HALF + .03, -HOOK_DROP, -HOOK_REACH - .02), .045)
    for x in (-HOOK_HALF, HOOK_HALF):   # the hinge eyes on the basket's top bar
        eye = k.lathe([(.05, -.04), (.08, -.04), (.08, .04), (.05, .04)], segments=10, close_top=False, close_bottom=False)
        w.add_bm(m, eye, w.IRON, Matrix.Translation(B((x, 0, 0))) @ Matrix.Rotation(math.pi * .5, 4, "Y"), smooth=True)


def rope(m):
    """One metre down -y: three twisted strands round a core (it is stretched, so the twist is gentle)."""
    bar(m, (0, 0, 0), (0, -1, 0), .03, w.LEATHER, seg=6)
    for s in range(3):
        pts = []
        for i in range(7):
            a = 2 * math.pi * (s / 3 + i / 6 * .5)
            pts.append(Vector((.022 * math.cos(a), -i / 6, .022 * math.sin(a))))
        for a, b in zip(pts, pts[1:]):
            bar(m, a, b, .018, w.LEATHER, seg=5)


def hoist(m, row):
    """A row's beam, brace, post and pulleys; z from the row's hover line."""
    box(m, (WEST, BEAM_Y0, -.25), (BEAM_EAST, BEAM_Y1, .25), w.OAK)
    # the knee brace into the wall and an iron strap over the beam's wall end
    a, b = Vector((WEST + .05, BEAM_Y0 - 2.6, 0)), Vector((WEST + 2.6, BEAM_Y0, 0))
    d = (b - a).normalized()
    n = Vector((-d.y, d.x, 0)) * .14
    bm = k.prism([(-.14, -.14), (.14, -.14), (.14, .14), (-.14, .14)], 0, (b - a).length)
    q = B(d).to_track_quat("Z", "Y")
    w.add_bm(m, bm, w.OAK, Matrix.Translation(B(a)) @ q.to_matrix().to_4x4(), smooth=False)
    box(m, (WEST, BEAM_Y0 - .05, -.3), (WEST + .7, BEAM_Y1 + .05, .3), w.IRON)
    # the post on the east board (or the screen), a cap where the beam rests
    box(m, (POST_X - .2, POST_FOOT[row], -.2), (POST_X + .2, BEAM_Y0, .2), w.OAK)
    box(m, (POST_X - .3, BEAM_Y0 - .25, -.3), (POST_X + .3, BEAM_Y0, .3), w.OAK)
    # the pulley blocks: an iron strap round the beam, a hook down to the block, the oak cheeks round the sheave (its own
    # model, rk_k1_sheave) with the axle bolt through them; the rope over the sheave's top in its groove, its tail along
    # the beam's underside to an eye
    cy = PULLEY_Y
    top = cy + SHEAVE_R + .03
    for gx, side, tail in zip(GAP_X, SHEAVE_SIDE, TAIL_TO):
        sx = gx + side * SHEAVE_R
        box(m, (sx - .3, BEAM_Y0 - .05, -.28), (sx - .22, BEAM_Y1 + .05, .28), w.IRON)
        box(m, (sx + .22, BEAM_Y0 - .05, -.28), (sx + .3, BEAM_Y1 + .05, .28), w.IRON)
        bar(m, (sx, BEAM_Y0 + .02, .2), (sx, cy + .4, .2), .04)
        bar(m, (sx, BEAM_Y0 + .02, -.2), (sx, cy + .4, -.2), .04)
        box(m, (sx - .1, cy + .36, -.22), (sx + .1, cy + .44, .22), w.IRON)
        for zs in (-1, 1):
            # an iron fork strap (narrow, so the turning spokes show from the side)
            cheek = k.prism([(-.06, -.1), (-.03, -.13), (.03, -.13), (.06, -.1), (.06, .42), (-.06, .42)], 0, .04)
            w.add_bm(m, cheek, w.IRON, Matrix.Translation(B((sx, cy, zs * .1 + (.04 if zs > 0 else 0)))) @
                     Matrix.Rotation(math.pi * .5, 4, "X"), smooth=False)
        bar(m, (sx, cy, -.17), (sx, cy, .17), .045)
        for zs in (-1, 1):
            nut = k.lathe([(.0, -.03), (.08, -.03), (.08, .03), (.0, .03)], segments=6, close_top=True, close_bottom=True)
            w.add_bm(m, nut, w.IRON, Matrix.Translation(B((sx, cy, zs * .17))) @ Matrix.Rotation(math.pi * .5, 4, "X"),
                     smooth=False)
        # the rope over the top: from the gap's side of the rim (level with the axle) up round to the top, in the groove
        pts = []
        for i in range(9):
            a = math.pi * .5 * i / 8
            pts.append((sx - side * SHEAVE_R * math.cos(a), cy + SHEAVE_R * math.sin(a), 0))
        for a, b in zip(pts, pts[1:]):
            bar(m, a, b, .03, w.LEATHER, seg=6)
        # ... and its tail under the beam to an eye bolt (gap 2's on the post's west face)
        ty = cy + SHEAVE_R
        bar(m, (sx, ty, 0), (tail, ty, 0), .03, w.LEATHER, seg=6)
        eye = k.lathe([(.05, -.03), (.09, -.03), (.09, .03), (.05, .03)], segments=10, close_top=False, close_bottom=False)
        w.add_bm(m, eye, w.IRON, Matrix.Translation(B((tail, ty, 0))) @ Matrix.Rotation(math.pi * .5, 4, "Y"), smooth=True)
        bar(m, (tail, ty + .05, 0), (tail, BEAM_Y0 + .02, 0) if side < 0 else (tail + .2, ty, 0), .025)


def sheave(m):
    """The pulley's wheel about its axle (origin), turning in its x-y plane (axis z): a grooved iron rim, five spokes, a hub."""
    R = SHEAVE_R
    rim = k.lathe([(R - .05, -.06), (R + .04, -.06), (R + .04, -.035), (R, -.01), (R, .01), (R + .04, .035), (R + .04, .06),
                   (R - .05, .06), (R - .05, -.06)], segments=24, close_top=False, close_bottom=False)
    w.add_bm(m, rim, w.IRON, Matrix.Rotation(math.pi * .5, 4, "X"), smooth=True)
    hub = k.lathe([(.0, -.07), (.08, -.07), (.08, .07), (.0, .07)], segments=12, close_top=True, close_bottom=True)
    w.add_bm(m, hub, w.IRON, Matrix.Rotation(math.pi * .5, 4, "X"), smooth=True)
    for s in range(5):
        a = 2 * math.pi * s / 5 + .3
        bar(m, (.07 * math.cos(a), .07 * math.sin(a), 0), ((R - .04) * math.cos(a), (R - .04) * math.sin(a), 0), .025)


def make(name, fn, *args):
    col = bpy.data.collections.new("export " + name)
    bpy.context.scene.collection.children.link(col)
    m = w.Mesh()
    fn(m, *args)
    ob = m.obj(name, col)
    return col, ob


def plate(m):
    dresser.add_plate(m, 0.0, 0.0, 0.0, None)


# 12-19, the second go (the user: "왤케 대충 하는 거야 종이가 찢어져 보이잖아 유리가 깨져 보이게 해야지 이 기술 알아와서
# 연출해" - five pizza wedges, open where they were cut, read as torn paper). The games' way: a pre-fractured mesh (Voronoi
# cells clipped out of the whole plate, each piece closed where it broke with the unglazed body - here the plaster slot,
# matte against the glaze), small pieces round the point it hit and big ones away from it, a different break for
# neighbouring plates, and chips and dust thrown out as it breaks (RoyalKitchenFx). The plate lands on its rim: the
# point it hits is (R, 0) in the flat frame (PlateRacks stands the flat frame's +x down).
SHARD_SETS, SHARD_PIECES = 3, 8
SHARD_INFO = {}   # (set, piece) -> (x, z, size): its middle in the flat plate's frame (Unity x, z) and its reach


def plate_solid():
    """The plate (dresser.plate_bm's profile) turned finer, as one closed solid, lying flat, its bottom at z -0.036."""
    r = P * .5
    prof = [(0, 0), (r * .62, 0), (r * .88, .028), (r * .985, .052), (r, .065), (r * .985, .078), (r * .9, .07),
            (r * .64, .036), (0, .036)]
    mats = [w.GLAZE, w.GLAZE, w.GLAZE, w.GOLD, w.GOLD, w.GOLD, w.GLAZE, w.GLAZE]
    bm = k.lathe(prof, segments=56, mat=mats, close_top=False, close_bottom=False)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.transform(Matrix.Translation((0, 0, -.036)))
    return bm


def shard_seeds(v):
    """The break's cell seeds (x, y): three small pieces round the point it hit, three middling, two big ones beyond."""
    import random
    rng = random.Random(97 + 31 * v)
    r = P * .5
    hit = Vector((r, 0.0))
    seeds = []
    for count, d0, d1, spread in ((3, .1, .26, 1.3), (3, .38, .62, 1.0), (2, .8, 1.1, .8)):
        base = rng.uniform(-.4, .4)
        for i in range(count):
            a = math.pi + base + spread * ((i + .5) / count - .5) * 2 + rng.uniform(-.15, .15)
            d = rng.uniform(d0, d1)
            q = hit + Vector((math.cos(a), math.sin(a))) * d
            if q.length > r * .93:
                q = q.normalized() * r * .93
            seeds.append(q)
    return seeds


def shard(m, v, j):
    """Piece j of break v: the plate clipped to its cell, every cut closed with the plaster (the unglazed body) at a
    slant (a ceramic break is never square), moved so its own middle is at the origin."""
    import random
    seeds = shard_seeds(v)
    rng = random.Random(1000 * v + 17 * j + 5)
    bm = plate_solid()
    si = seeds[j]
    for i, sj in enumerate(seeds):
        if i == j:
            continue
        d = (sj - si)
        mid = (si + sj) * .5
        # each pair's plane keeps its own slant, the same seen from both sides (so neighbours fit)
        pr = random.Random(5000 * v + 71 * min(i, j) + max(i, j))
        n = Vector((d.x, d.y, d.length * pr.uniform(-.45, .45))).normalized()
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        res = bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(mid.x, mid.y, 0.0), plane_no=n, clear_outer=True)
        edges = [e for e in res["geom_cut"] if isinstance(e, bmesh.types.BMEdge) and e.is_boundary]
        if edges:
            got = bmesh.ops.holes_fill(bm, edges=edges, sides=0)
            for f in got["faces"]:
                f.material_index = w.PLASTER
                f.smooth = False
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    vs = bm.verts
    mid = sum((x.co for x in vs), Vector()) / max(1, len(vs))
    mid.z = 0.0
    bm.transform(Matrix.Translation(-mid))
    reach = max(((x.co.x) ** 2 + (x.co.y) ** 2) ** .5 for x in vs)
    SHARD_INFO[(v, j)] = (round(mid.x, 3), round(mid.y, 3), round(reach, 3))
    bm.normal_update()
    w.add_bm(m, bm, None, None, smooth=None)


def render(path, target, yaw, pitch, dist):
    """w.render without the library tiles (not on this PC): the slots' preview colours."""
    sc, cam = k.still_setup(900, 900, 50)
    k.aim(cam, target, yaw, pitch, dist)
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    return path


def stills(objs):
    """The basket full of plates with its hook down, hung on its rope, from the north east and from the south."""
    os.makedirs(OUT, exist_ok=True)
    for ob in objs.values():
        ob.hide_render = True
    for name in ("rk_k1_basket", "rk_k1_hook"):
        objs[name].hide_render = False
    objs["rk_k1_hook"].location = B((0, TOP, FRONT))
    rope_ob = objs["rk_k1_rope"]
    rope_ob.hide_render = False
    rope_ob.location = B((0, RING + 3, (FRONT + BACK) * .5))
    rope_ob.scale = (1, 1, 3)
    scol = bpy.data.collections.new("still")
    bpy.context.scene.collection.children.link(scol)
    hm = w.Mesh()
    for p in range(ref.HandfulPlates):
        dresser.add_plate(hm, -2 * ref.Slot + p % 5 * ref.Slot, 0.0, P * .5 + p // 5 * SHELF)
    hm.obj("still handful", scol)
    a = render(os.path.join(OUT, "hoist_basket_ne.png"), (0.0, 0.0, 1.8), 40, 18, 10)
    b = render(os.path.join(OUT, "hoist_basket_s.png"), (0.0, 0.0, 1.8), 180, 12, 10)
    for ob in objs.values():
        ob.hide_render = True
    hm2 = objs["rk_k1_hoist_1"]
    hm2.hide_render = False
    for gx, side in zip(GAP_X, SHEAVE_SIDE):   # 12-20: the pulleys close up, from under, south west
        sv = objs["rk_k1_sheave"].copy()
        bpy.context.scene.collection.objects.link(sv)
        sv.location = B((gx + side * SHEAVE_R, PULLEY_Y, 0))
        sv.hide_render = False
    rp = objs["rk_k1_rope"].copy()
    bpy.context.scene.collection.objects.link(rp)
    rp.location, rp.scale, rp.hide_render = B((GAP_X[0], PULLEY_Y, 0)), (1, 1, 2.5), False
    d0 = render(os.path.join(OUT, "hoist_pulley.png"), (-32.6, 0.0, 20.3), 215, -18, 2.4)
    d1 = render(os.path.join(OUT, "hoist_pulley_2.png"), (-29.4, 0.0, 20.3), 160, 10, 2.4)
    c = render(os.path.join(OUT, "hoist_beam.png"), (-32.5, 0.0, 18.0), 30, 20, 22)
    hm2.hide_render = True
    bpy.data.objects["still handful"].hide_render = True
    for v in range(SHARD_SETS):   # each break laid out a little apart, as if just broken, side by side
        for j in range(SHARD_PIECES):
            ob = objs["rk_k1_shard_%d_%d" % (v + 1, j + 1)]
            ob.hide_render = False
            mx, mz, _ = SHARD_INFO[(v, j)]
            ob.location = (mx * 1.25 + (v - 1) * 1.9, mz * 1.25, 0.0)
    d = render(os.path.join(OUT, "hoist_shards.png"), (0.0, 0.0, 0.0), 25, 28, 3.6)
    print("[k1 hoist] stills", a, b, c, d0, d, flush=True)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    parts = [("rk_k1_basket", basket, ()), ("rk_k1_hook", hook, ()), ("rk_k1_rope", rope, ()), ("rk_k1_plate", plate, ()),
             ("rk_k1_sheave", sheave, ())]
    parts += [("rk_k1_hoist_%d" % (r + 1), hoist, (r,)) for r in range(3)]
    parts += [("rk_k1_shard_%d_%d" % (v + 1, j + 1), shard, (v, j)) for v in range(SHARD_SETS) for j in range(SHARD_PIECES)]
    cols, objs = {}, {}
    for name, fn, args in parts:
        cols[name], objs[name] = make(name, fn, *args)
        print("[k1 hoist] %s %d tris" % (name, k.tris([objs[name]])), flush=True)
    # RoyalKitchenTimes.ShardMiddle / ShardReach, pasted as they are
    print("[k1 hoist] ShardMiddle", "{ " + ", ".join("new[] { " + ", ".join("new Vector2(%gf, %gf)" % SHARD_INFO[(v, j)][:2]
          for j in range(SHARD_PIECES)) + " }" for v in range(SHARD_SETS)) + " }", flush=True)
    print("[k1 hoist] ShardReach", "{ " + ", ".join("new[] { " + ", ".join("%gf" % SHARD_INFO[(v, j)][2]
          for j in range(SHARD_PIECES)) + " }" for v in range(SHARD_SETS)) + " }", flush=True)
    if "--stills-only" not in sys.argv:
        for name, col in cols.items():
            for p in k.export(col.name, name, "K1", pivot=(0.0, 0.0, 0.0), lod=False):
                print("[k1 hoist] export", name, "->", p, flush=True)
    stills(objs)


if __name__ == "__main__":
    main()
