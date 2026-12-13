"""Royal kitchen K2 (rk-mid, R1097, 2026-12-13): the cooks' middle dressed (A09) - the ham rack, garlic braids, dried
herbs, flour sacks, the vegetable and bread baskets, the wooden bucket, the copper pan rack, the pot shelf - and the
Knight Stables' barrel and crate re-used (read only, their materials swapped for the kitchen's oak and iron).

    blender -b --factory-startup --python rk_k2_props.py -- [stills]

Target pictures: stills/k2/ref/A09_* (one per prop), concept C's C_props_right / C_whole.
Pictures only: nothing here is in the builder (no collider). They stand on the cooks' floor, which is a 1.5 s floor in
the game (RoyalKitchenBuilder.Course: "the room's middle, out of the way"), against the worktable's south face, by the
range's south end and along the east wall; the racks and the shelf hang on the east wall's brick (face x 52) between
its piers, under its windows. Sizes: the sheet's props at the kitchen's scale (the worktable 4.4 m high: a flour sack
about half of it, as in concept C).
Each prop is one object with its pivot at its foot (hung ones: at the wall), placed as linked copies.
Model frame: the kitchen's (Blender x, y, z = Unity x, z, y).
"""
import math, os, random, sys
import bpy, bmesh
from mathutils import Euler, Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_k2_common as K   # noqa: E402
import rk_k2_food as F     # noqa: E402

OUT_BLEND = os.path.join(HERE, "rk_k2_props.blend")
COL = "RK K2 props"
KS = os.path.normpath(os.path.join(HERE, "..", "..", "..", "Assets", "Resources", "KnightStables", "Models", "Z1"))
BARREL_FBX = os.path.join(KS, "Z1_A08_barrel", "Z1_A08_barrel.fbx")
CRATE_FBX = os.path.join(KS, "Z1_A09_crate", "Z1_A09_crate.fbx")
EAST = K.RoomX1 - .1     # the east wall's face (its stones stand up to 0.14 proud; the brick about 0.05)


def M(at=(0, 0, 0), rot=(0, 0, 0), s=1.0):
    return Matrix.Translation(Vector(at)) @ Euler(rot).to_matrix().to_4x4() @ Matrix.Scale(s, 4)


def part(m, matrix, fn):
    """Build fn(bm) in its own frame (every primitive of m lands in it meanwhile), then lay it into m at `matrix`."""
    saved, saved_c, saved_uv = m.bm, m.bmc, m.uvc
    m.bm = bmesh.new()
    m.bmc = bmesh.new()
    m.uvc = m.bmc.loops.layers.uv.new("UVMap")
    fn(m.bm)
    tmp, tmpc = m.bm, m.bmc
    m.bm, m.bmc, m.uvc = saved, saved_c, saved_uv
    m.merge(tmp, matrix)
    m.merge(tmpc, matrix, m.bmc)          # the own-UV shapes too (the UV layer merges by its name)


def revolve(m, bm, fn, zs, slot, segs=24, cap_bottom=True, cap_top=False):
    """A surface of revolution about z whose radius fn(z, theta) may wobble round (ruffles, weave)."""
    mi = m.idx(slot)
    rings = []
    for z in zs:
        rings.append([bm.verts.new((fn(z, t) * math.cos(t), fn(z, t) * math.sin(t), z))
                      for t in (2 * math.pi * j / segs for j in range(segs))])
    for r0, r1 in zip(rings, rings[1:]):
        for j in range(segs):
            f = bm.faces.new((r0[j], r0[(j + 1) % segs], r1[(j + 1) % segs], r1[j]))
            f.material_index = mi
            f.smooth = True
    for ring, on, rev in ((rings[0], cap_bottom, True), (rings[-1], cap_top, False)):
        if on:
            c = bm.verts.new((0, 0, ring[0].co.z))
            for j in range(segs):
                q = (ring[j], ring[(j + 1) % segs], c)
                f = bm.faces.new(tuple(reversed(q)) if rev else q)
                f.material_index = mi
                f.smooth = True


def ball(m, bm, at, r, slot, squash=(1, 1, 1), segs=12, rings=7, rot=(0, 0, 0), noise=0.0, rnd=None):
    """A sphere scaled `squash`, optionally lumpy."""
    rnd = rnd or random
    tmp = bmesh.new()
    prof = [(r * math.sin(math.pi * i / rings) * (1 + (rnd.uniform(-noise, noise) if 0 < i < rings else 0)),
             -r * math.cos(math.pi * i / rings)) for i in range(rings + 1)]
    m.lathe(prof, (0, 0, 0), slot, segs=segs, bm=tmp, start=rnd.uniform(0, 30))
    bmesh.ops.scale(tmp, vec=Vector(squash), verts=tmp.verts)
    m.merge(tmp, M(at, rot))
    return bm



def ball_uv(m, at, r, slot, squash=(1, 1, 1), segs=12, rings=7, rot=(0, 0, 0), radial=None):
    """A sphere scaled `squash` with its own UVs (u round, v pole to pole): leaves, cabbages."""
    prof = [(r * math.sin(math.pi * i / rings), -r * math.cos(math.pi * i / rings)) for i in range(rings + 1)]
    mx = M(at, rot) @ Matrix.Diagonal((squash[0], squash[1], squash[2], 1.0))
    m.lathe_uv(prof, (0, 0, 0), slot, segs=segs, rot=mx, radial=radial)


# ------------------------------------------------------------------ hung things

def ham(m, bm, rnd):
    """A09's ham: a pear-shaped leg hanging from its long shank (pivot at the hook), its roasted skin, the cut face (the
    sheet's red meat, pale seams, the fat rind and the bone: one picture) on its round end's front (-y), twine wound
    thick round the shank."""
    L = 2.4
    prof = [(0.0, -L), (.3, -L + .04), (.58, -L + .18), (.74, -L + .45), (.76, -L + .75), (.66, -L + 1.1), (.46, -L + 1.45),
            (.27, -L + 1.75), (.18, -L + 1.95), (.15, -.15), (.12, 0.0), (0.0, .03)]
    tmp = bmesh.new()
    m.lathe(prof, (0, 0, 0), "k2 ham skin", segs=18, bm=tmp)
    bmesh.ops.scale(tmp, vec=Vector((1.0, .8, 1.0)), verts=tmp.verts)
    # the cut: the round end's front-bottom sliced flat (the skin pressed onto the cut's plane), the cut face on it
    R = Euler((math.radians(128), 0, 0)).to_matrix().to_4x4()
    n = (R @ Vector((0, 0, 1, 0))).to_3d().normalized()
    c = Vector((0, -.4, -L + .5))
    for v in tmp.verts:
        d = (v.co - c).dot(n)
        if d > -.012:
            v.co -= n * (d + .012)
    m.merge(tmp, M(), bm)
    rr = .6
    m.lathe_uv([(0.0, -.1), (rr, -.1), (rr, -.025), (rr - .025, 0.0), (0.0, .004)], c - n * .012,
               ["k2 ham skin", "k2 ham skin", "k2 ham skin", "k2 ham cut"], rot=R, segs=28,
               uv=["cap", "side", "side", "cap"])
    for i, z in enumerate((-.3, -.44, -.58, -.72)):
        m.ring((0, 0, z), (0, 0, 1), .17 + i * .012, .065, "plaster", segs=12, rsegs=6)


def hook(m, top, drop=.55):
    """An iron S-hook from a bar's underside down to `drop`."""
    x, y, z = top
    pts = [(x, y, z), (x, y, z - .15)]
    for i in range(9):
        a = math.pi * i / 8
        pts.append((x + .16 * math.sin(a), y, z - .15 - .16 + .16 * math.cos(a)))
    pts.append((x, y - .02, z - drop + .12))
    for i in range(7):
        a = math.pi * i / 6
        pts.append((x - .14 * math.sin(a), y, z - drop + .12 - .14 + .14 * math.cos(a) - .14))
    m.tube(pts, .05, "iron", segs=6)


def bar_with_caps(m, length, wood=(.55, .5), cap=.32, wood_slot="oak", cap_slot="iron"):
    """A09's rack bar: an oak (or iron) beam with iron end caps and a brass bolt in each (front -y)."""
    m.box((length, wood[0], wood[1]), (0, 0, 0), wood_slot, bevel=.1, segs=2)
    for s in (-1, 1):
        x = s * (length * .5 - cap * .5 + .02)
        m.box((cap, wood[0] + .1, wood[1] + .1), (x, 0, 0), cap_slot, bevel=.05, segs=2)
        m.rivet((x, -wood[0] * .5 - .05, 0), (0, -1, 0), r=.12, slot="brass", segs=10)


def ham_rack(col, rnd):
    """Three hams on S-hooks from an oak bar with iron caps; the bar's back on the wall (pivot), the room at -y."""
    m = K.Mesh()
    bar_with_caps(m, 4.2)
    for x in (-1.75, 1.75):       # iron brackets from the bar back to the wall
        m.box((.16, .62, .3), (x, .55, 0), "iron", bevel=.03, segs=1)
        m.box((.42, .06, .5), (x, .86, 0), "iron", bevel=.02, segs=1)
    for i, x in enumerate((-1.3, 0.0, 1.3)):
        hook(m, (x, 0, -.25), .7)
        part(m, M((x, 0, -.95), (0, 0, rnd.uniform(-.25, .25))), lambda bm: ham(m, bm, rnd))
    return m.obj("RK ham rack", col, origin=(0, .9, 0))


def garlic(m, bm, at, r, rnd, lean=(0.0, 0.0)):
    """A09's garlic bulb: its own picture (cream, faint purple veins, the neck), cloves pinched in, a big frayed root
    tuft; `lean` (about x, about y) tips its neck in to the braid so the roots face out, as the sheet hangs them."""
    prof = [(0.0, -r * .95), (r * .45, -r * .85), (r * .9, -r * .45), (r, 0.0), (r * .85, r * .45), (r * .45, r * .8),
            (r * .16, r * 1.05), (r * .1, r * 1.35), (0.0, r * 1.45)]
    mx = M(at, (lean[0] + rnd.uniform(-.2, .2), lean[1] + rnd.uniform(-.2, .2), 0)) @ \
        Euler((0, 0, rnd.uniform(0, 6))).to_matrix().to_4x4()
    m.lathe_uv(prof, (0, 0, 0), "k2 garlic", segs=24, rot=mx,
               radial=lambda t, h: 1 - .13 * abs(math.cos(4 * t)) ** 6)
    # the sheet's frayed golden root tuft under it
    foot = Vector((0, 0, -r * .9))
    for i in range(12):
        a = 2 * math.pi * i / 12 + rnd.uniform(-.3, .3)
        d = Vector((math.cos(a), math.sin(a), 0))
        L = r * rnd.uniform(.45, .65)
        pts = [foot + d * r * .1, foot + d * L * .5 + Vector((0, 0, -L * .5)), foot + d * L + Vector((0, 0, -L * .6))]
        m.tube([mx @ p for p in pts], [r * .08, r * .055, r * .02], "k2 cane", segs=4)


def garlic_braid(col, rnd, length=2.6):
    """A09's garlic braid: a plaited twine cord down from a loop, bulbs in pairs either side of it, pivot at the loop."""
    m = K.Mesh()
    pts_a, pts_b = [], []
    n = 22
    for i in range(n + 1):
        z = -length * i / n
        pts_a.append((.07 * math.sin(i * 1.4), .05 * math.cos(i * 1.4), z))
        pts_b.append((-.07 * math.sin(i * 1.4), -.05 * math.cos(i * 1.4), z))
    m.tube(pts_a, .06, "k2 cane", segs=6)
    m.tube(pts_b, .06, "k2 cane", segs=6)
    m.ring((0, 0, .12), (0, 1, 0), .14, .045, "k2 cane", segs=12, rsegs=5)
    z = -.35
    side = 1
    while z > -length + .1:
        r = rnd.uniform(.19, .23)
        garlic(m, None, (side * .22, -.1, z), r, rnd, lean=(-1.05, -.55 * side))
        side = -side
        z -= .2
    garlic(m, None, (0, -.08, -length - .1), .2, rnd, lean=(-.9, 0.0))
    return m.obj("RK garlic braid", col)


def herb_bundle(col, rnd, kind="green"):
    """A09's dried herbs: a spindle of stems tied near the top, pointed olive leaves with their veins layered down it
    (the green bunch) or lavender spikes of florets (the violet bunch), pivot at the tie's loop."""
    m = K.Mesh()
    green = kind == "green"
    m.ring((0, 0, .14), (0, 1, 0), .13, .045, "plaster", segs=12, rsegs=5)
    for z in (-.1, -.2, -.3):
        m.ring((0, 0, z), (0, 0, 1), .14, .055, "plaster", segs=12, rsegs=5)
    stem = "k2 herb leaf" if green else "leather"
    for i in range(6):
        a = 2 * math.pi * i / 6
        m.tube([(math.cos(a) * .05, math.sin(a) * .05, -.05), (math.cos(a) * .08, math.sin(a) * .08, .5)], .03, stem, segs=5)
    L = 2.2
    for i in range(9):
        a = 2 * math.pi * i / 9 + rnd.uniform(-.2, .2)
        sp = rnd.uniform(.2, .32)
        top = Vector((math.cos(a) * .06, math.sin(a) * .06, -.3))
        bot = Vector((math.cos(a) * sp * .5, math.sin(a) * sp * .4, -L))
        mid = Vector((math.cos(a) * sp, math.sin(a) * sp * .8, -L * .55))
        m.tube([top, mid, bot], .025, stem, segs=5)
        if green:
            for j in range(7):
                t = .1 + j * .13
                p = (top.lerp(mid, t * 2) if t < .5 else mid.lerp(bot, (t - .5) * 2))
                side = 1 if (i + j) % 2 else -1
                out = Vector((math.cos(a + side * .5), math.sin(a + side * .5) * .8, 0))
                ball_uv(m, p + out * .12 + Vector((0, 0, -.12)), .14, "k2 herb leaf", squash=(.55, .14, 1.6), segs=8, rings=5,
                        rot=(.45 * out.y * -1, .45 * out.x, a + side * .5 + math.pi * .5))
        else:
            for j in range(8):
                p = mid.lerp(bot, j / 8)
                m.cyl(.085, .18, p, "k2 lavender", axis="z", segs=8, bevel=.04)
    return m.obj("RK dried herbs" + ("" if green else " (lavender)"), col)


# ------------------------------------------------------------------ floor things

def flour_sack(col, rnd):
    """A09's flour sack: a tall burlap body fattest low down, tapering to a neck pinched by a rope tied in a bow, a
    big ruffled mouth with the flour in it (2.6 m high, the pivot at its foot); a heap of flour spilt in front (-y)."""
    m = K.Mesh()
    H = 2.6
    prof = [(0, .95), (.1, 1.12), (.35, 1.2), (.8, 1.17), (1.3, 1.02), (1.62, .78), (1.86, .48), (1.98, .38), (2.1, .45),
            (2.28, .64), (2.46, .78), (H, .74)]

    def base(z):
        for (z0, r0), (z1, r1) in zip(prof, prof[1:]):
            if z <= z1:
                u = (z - z0) / (z1 - z0)
                u = u * u * (3 - 2 * u)
                return r0 + (r1 - r0) * u
        return prof[-1][1]

    def r(z, t):
        ruff = .17 * max(0.0, (z - 2.0) / (H - 2.0)) ** 1.3 * math.sin(9 * t)
        crease = .035 * math.sin(5 * t + z * 2.2) * (z < 1.9)
        return max(.05, base(z) * (.84 if z < 1.95 else .9) + ruff + crease)
    zs = [i * H / 40 for i in range(41)]
    part(m, M(), lambda bm: revolve(m, bm, r, zs, "plaster", segs=40, cap_bottom=True, cap_top=False))
    # the mouth's inside and the flour in it
    part(m, M(), lambda bm: revolve(m, bm, lambda z, t: max(.05, base(z) * .9 - .07 + .15 * max(0.0, (z - 2.0) / (H - 2.0)) ** 1.3
                                                             * math.sin(9 * t)), [2.12, 2.3, 2.45, H - .02], "plaster",
                                    segs=40, cap_bottom=False))
    m.lathe([(.6, 0.0), (.45, .06), (.2, .12), (0.0, .14)], (0, 0, 2.12), "k2 flour", segs=20)
    # the rope round the neck and its bow
    m.ring((0, 0, 1.98), (0, 0, 1), .42, .08, "plaster", segs=20, rsegs=6)
    for s in (-1, 1):
        m.ring((s * .32, -.44, 2.02), (s * .3, -1, .2), .24, .065, "plaster", segs=14, rsegs=6)
        m.tube([(s * .08, -.45, 1.95), (s * .2, -.6, 1.62), (s * .3, -.62, 1.3)], .06, "plaster", segs=6)
    m.cyl(.11, .16, (0, -.46, 1.98), "plaster", axis="y", segs=8, bevel=.05)
    # spilt flour
    m.lathe([(1.0, 0.0), (.75, .05), (.4, .13), (.12, .2), (0.0, .22)], (.4, -1.75, 0), "k2 flour", segs=18)
    return m.obj("RK flour sack", col)


def twisted(m, path, n, strands, twists, off, rad, slot, ref, segs=6, closed=False):
    """Canes twisted round a centre line path(t) (t 0 .. 1, n steps): `strands` of radius rad, `off` from the line,
    `twists` turns along it; ref(t) a direction across the line (the strands' phase 0)."""
    cs = [Vector(path(i / n)) for i in range(n + (0 if closed else 1))]
    k = len(cs)
    out = [[] for _ in range(strands)]
    for i, c in enumerate(cs):
        a = cs[(i - 1) % k] if (closed or i > 0) else c
        b = cs[(i + 1) % k] if (closed or i < k - 1) else c
        T = (b - a).normalized()
        r = Vector(ref(i / n))
        N = (r - T * r.dot(T)).normalized()
        B = T.cross(N)
        for s in range(strands):
            ph = 2 * math.pi * (twists * i / n + s / strands)
            out[s].append(c + (N * math.cos(ph) + B * math.sin(ph)) * off)
    for pts in out:
        m.tube(pts, rad, slot, segs=segs, closed=closed)


def basket(m, R=1.0, H=1.5, rnd=None):
    """A09's basket (the vegetables' and the bread's): golden wicker - flat weavers over and under upright stakes, the
    rows staggered, in the geometry and in its picture alike (rk_k2_food.weave) - a dark wooden foot ring, a flat
    leather strap under the rim with big brass studs and small rivets, a fat rim of two twisted canes, two big handles
    of twisted cane."""
    def rb(z):
        return R * (.84 + .16 * math.sin(z / H * math.pi * .5))
    nz = F.ROWS * 3
    prof = [(rb(H * i / nz), H * i / nz) for i in range(nz + 1)]
    acc = [0.0]
    for p0, p1 in zip(prof, prof[1:]):
        acc.append(acc[-1] + math.hypot(p1[0] - p0[0], p1[1] - p0[1]))
    vfrac = {h: a / acc[-1] for (r, h), a in zip(prof, acc)}

    def bulge(t, h):
        hw, hs = F.weave(t / (2 * math.pi), min(vfrac[h], .9999))
        return 1 + (.055 * max(float(hw), float(hs) * .95) - .03) / rb(h)
    m.lathe_uv(prof, (0, 0, 0), "k2 wicker", segs=F.STAKES * 3, radial=bulge)
    m.lathe_uv([(rb(z) - .08, z) for z in (.12, H * .5, H - .02)], (0, 0, 0), "k2 wicker", segs=48)
    part(m, M(), lambda bm: revolve(m, bm, lambda z, t: rb(z) - .05, [0.0, .12], "oak", segs=32, cap_bottom=True,
                                    cap_top=True))
    m.ring((0, 0, .05), (0, 0, 1), rb(.05) + .005, .05, "oak", segs=48, rsegs=6)                   # the foot ring
    zb, hb = H - .26, .11
    m.lathe([(rb(zb) - .01, zb - hb), (rb(zb) + .035, zb - hb + .02), (rb(zb) + .045, zb), (rb(zb) + .035, zb + hb - .02),
             (rb(zb) - .01, zb + hb)], (0, 0, 0), "leather", segs=64)
    for i in range(10):
        a = 2 * math.pi * (i + .5) / 10
        rr = rb(zb) + .04
        m.rivet((math.cos(a) * rr, math.sin(a) * rr, zb), (math.cos(a), math.sin(a), 0), r=.085, slot="brass", segs=10)
        a2 = a + math.pi / 10
        m.rivet((math.cos(a2) * rr, math.sin(a2) * rr, zb), (math.cos(a2), math.sin(a2), 0), r=.03, slot="iron", segs=6)
    rr = rb(H) - .02
    twisted(m, lambda t: (rr * math.cos(2 * math.pi * t), rr * math.sin(2 * math.pi * t), H + .04), 192, 2, 40, .06,
            .072, "k2 cane", lambda t: (math.cos(2 * math.pi * t), math.sin(2 * math.pi * t), 0), closed=True)
    for s in (-1, 1):
        def arc(t, s=s):
            th = math.pi * t
            return (s * (rb(H) - .02 + .3 * math.sin(th)), .5 * math.cos(th), H - .02 + .62 * math.sin(th))
        twisted(m, arc, 48, 2, 7, .05, .07, "k2 cane", lambda t, s=s: (.62, 0, -s * .3))


def onion(m, at, r, rnd, tilt=.35):
    """A09's onion: a round, slightly squat bulb, its shoulder drawing into a short neck that ends in a frayed dry tuft;
    its own picture (gold, glossy belly, fine lines root to neck, the papery neck)."""
    prof = [(0.0, -r * .8), (r * .22, -r * .82), (r * .62, -r * .7), (r * .9, -r * .42), (r, -r * .06), (r * .96, r * .26),
            (r * .8, r * .55), (r * .52, r * .8), (r * .26, r * .96), (r * .14, r * 1.08), (r * .1, r * 1.22),
            (r * .07, r * 1.33), (0.0, r * 1.38)]
    mx = M(at, (rnd.uniform(-tilt, tilt), rnd.uniform(-tilt, tilt), rnd.uniform(0, 6))) @ Matrix.Diagonal((1, 1, .93, 1))
    m.lathe_uv(prof, (0, 0, 0), "k2 onion", segs=20, rot=mx, radial=lambda t, h: 1 + .012 * math.sin(7 * t + h * 4))
    tip = Vector((0, 0, r * 1.3))
    for i in range(6):
        a = 2 * math.pi * i / 6 + rnd.uniform(-.4, .4)
        d = Vector((math.cos(a), math.sin(a), 0))
        L = r * rnd.uniform(.22, .34)
        pts = [tip, tip + d * L * .35 + Vector((0, 0, L * .55)), tip + d * L + Vector((0, 0, L * .6 - L * .3))]
        m.tube([mx @ p for p in pts], [r * .05, r * .035, r * .012], "k2 cane", segs=4)


def leaf_patch(m, prof, half, slot, mx, nu=10, ruffle=0.0, wave=9.0):
    """A leaf laid on a surface of revolution (its own UVs: u across, the midrib at .5; v stalk to tip): prof
    [(radius, height)] stalk to tip along its middle (on +x), half(v) its half width in radians there - an oval
    outline - and its edges ruffled in and out by `ruffle` (a share of the radius), growing to the tip and the rim."""
    bm, L = m.bmc, m.uvc
    acc = [0.0]
    for p0, p1 in zip(prof, prof[1:]):
        acc.append(acc[-1] + math.hypot(p1[0] - p0[0], p1[1] - p0[1]))
    tot = acc[-1]
    rows = []
    for (r, h), a in zip(prof, acc):
        v = a / tot
        w = half(v)
        row = []
        for j in range(nu + 1):
            s = -1 + 2 * j / nu
            th = s * w
            rr = r * (1 + ruffle * math.sin(wave * th + v * 5) * (v ** 1.5 + abs(s) ** 3) * .5)
            row.append((bm.verts.new(mx @ Vector((rr * math.cos(th), rr * math.sin(th), h + ruffle * r * .5 * abs(s) ** 2 * math.sin(wave * th)))), (j / nu, v)))
        rows.append(row)
    mi = m.idx(slot)
    for i in range(len(rows) - 1):
        for j in range(nu):
            q = (rows[i][j], rows[i][j + 1], rows[i + 1][j + 1], rows[i + 1][j])
            f = bm.faces.new([x[0] for x in q])
            f.material_index = mi
            f.smooth = True
            for lo, x in zip(f.loops, q):
                lo[L].uv = x[1]


def cabbage(m, at, r, rnd, outer=0, yaw=0.0):
    """A09's cabbage: a tight pale-green head, oval leaves wrapped round it one over another (each its own picture: the
    white midrib down its middle, the veins branching up from it, deeper green edges), and for the big one dark ruffled
    outer leaves cupped out behind and round it."""
    ball_uv(m, at, r * .95, "k2 cabbage", segs=16, rings=9, squash=(1, 1, .96), rot=(0, 0, rnd.uniform(0, 6)),
            radial=lambda t, h: 1 + .04 * math.sin(5 * t + h * 9))
    for i in range(6):
        a = yaw + 2 * math.pi * i / 6 + rnd.uniform(-.3, .3)
        k = 1.0 + .02 * i
        top = rnd.uniform(.0, .12)          # how far over the crown this leaf closes
        prof = [(r * .3, -r * .88), (r * .74, -r * .64), (r * .99, -r * .18), (r * 1.0, r * .25), (r * .86, r * .6),
                (r * .6, r * .82), (r * (.34 - top), r * .93)]
        mx = M(at, (rnd.uniform(-.15, .15), rnd.uniform(-.15, .15), a)) @ Matrix.Diagonal((k, k, k * .94, 1))
        leaf_patch(m, prof, lambda v: .25 + 1.05 * math.sin(math.pi * (.08 + .8 * v)) ** .8, "k2 cabbage leaf", mx,
                   nu=12, ruffle=.025)
    for i in range(outer):
        a = yaw + math.pi * (-.46 + .92 * i / max(outer - 1, 1)) + rnd.uniform(-.08, .08)   # round its back (yaw)
        top = rnd.uniform(1.1, 1.3)
        prof = [(r * .4, -r * .7), (r * .98, -r * .4), (r * 1.1, r * .1), (r * 1.14, r * .55), (r * 1.2, r * (top - .3)),
                (r * 1.36, r * top), (r * 1.58, r * (top + .1))]
        mx = M(at, (rnd.uniform(-.08, .08), 0, a)) @ Euler((0, .2, 0)).to_matrix().to_4x4()
        leaf_patch(m, prof, lambda v: .15 + .6 * math.sin(math.pi * (.06 + .86 * v)) ** .7, "k2 cabbage outer", mx,
                   nu=14, ruffle=.11, wave=15)


def veg_basket(col, rnd):
    """A09's vegetable basket as the sheet piles it (front -y): golden onions over the left and front, a big cabbage in
    its dark outer leaves at the back, a small one front right, the heap well over the rim."""
    m = K.Mesh()
    basket(m, rnd=rnd)
    m.lathe([(0.0, 1.25), (.9, 1.25)], (0, 0, 0), "oak", segs=24)          # the heap's hidden floor
    cabbage(m, Vector((.16, .28, 2.14)), .62, rnd, outer=5, yaw=math.pi * .5)
    cabbage(m, Vector((.5, -.32, 1.78)), .44, rnd, yaw=-math.pi * .4)
    for (x, y, z, rr) in ((-.58, -.28, 1.72, .38), (-.12, -.5, 1.68, .36), (-.42, .3, 1.88, .34), (-.08, .02, 1.9, .33),
                          (-.72, .3, 1.55, .32), (.1, -.08, 1.5, .34)):
        onion(m, Vector((x, y, z)), rr, rnd)
    return m.obj("RK vegetable basket", col)


def loaf(m, at, L, rnd, lean):
    """A09's loaf (12-13 second pass, "빵도 다듬기"): a fat oval batard standing up its length (local z), its one long
    slash on its -y side cut into the shape and painted in the same place (rk_k2_food.score: the crumb inside, the
    lifted ear on one side); the crust's own picture (golden, browned, flour-dusted). lean = (back, right) radians."""
    R = .4 * L
    n = 16
    prof = []
    for i in range(n + 1):
        ph = -math.pi / 2 + math.pi * i / n
        prof.append((R * max(math.cos(ph), 0.0) ** .6, L * .5 * math.sin(ph)))
    prof[0], prof[-1] = (0.0, prof[0][1]), (0.0, prof[-1][1])
    acc = [0.0]
    for p0, p1 in zip(prof, prof[1:]):
        acc.append(acc[-1] + math.hypot(p1[0] - p0[0], p1[1] - p0[1]))
    vfrac = {h: a / acc[-1] for (r, h), a in zip(prof, acc)}

    def cut(t, h):
        x, w = F.score(t / (2 * math.pi), vfrac[h])
        x, w = float(x), float(w)
        if w < 1e-4:
            return 1.0
        if abs(x) < 1:
            return 1 - .11 * (1 - x * x)              # the open slash
        if 1 <= x < 1.7:
            return 1 + .04 * math.sin(math.pi * (x - 1) / .7)   # the ear, lifted
        return 1.0
    mx = M(at, (lean[0], lean[1], 0)) @ Euler((0, 0, rnd.uniform(-.15, .15))).to_matrix().to_4x4() @ \
        Matrix.Diagonal((1.0, .94, 1.0, 1.0))
    m.lathe_uv(prof, (0, 0, 0), "k2 crust", segs=56, rot=mx, radial=cut)


def bread_basket(col, rnd):
    """A09's bread basket as the sheet fills it (front -y): four big loaves standing tipped to the right and back, the
    two behind higher, their slashes facing out."""
    m = K.Mesh()
    basket(m, rnd=rnd)
    m.lathe([(0.0, 1.2), (.9, 1.2)], (0, 0, 0), "oak", segs=24)          # the heap's hidden floor
    loaf(m, (-.36, .34, 2.15), 1.32, rnd, (-.32, .3))
    loaf(m, (.46, .32, 2.05), 1.28, rnd, (-.3, .6))
    loaf(m, (-.48, -.32, 1.82), 1.25, rnd, (-.55, .66))
    loaf(m, (.42, -.44, 1.72), 1.25, rnd, (-.5, .85))
    return m.obj("RK bread basket", col)


def bucket(col, rnd):
    """A09's wooden bucket: tall tapered oak staves, two thick iron hoops with brass rivets, iron rings on its sides
    and a rope handle sagging across its front (-y)."""
    m = K.Mesh()
    H, R0, R1, n = 2.0, .72, .82, 14
    tilt = math.atan2(R1 - R0, H)
    for i in range(n):
        a = 2 * math.pi * i / n + rnd.uniform(-.01, .01)
        w = 2 * math.pi * R0 / n - .02
        rr = (R0 + R1) * .5
        m.box((.14, w, H + rnd.uniform(-.04, .06)), (math.cos(a) * rr, math.sin(a) * rr, H * .5), "oak", bevel=.03, segs=1,
              rot=Euler((0, 0, a)).to_matrix() @ Euler((0, tilt, 0)).to_matrix(), taper=(1.0, R1 / R0))
    m.cyl(R0 - .03, .12, (0, 0, .25), "oak", segs=24)
    m.cyl(R1 - .1, .05, (0, 0, H - .45), "wetstone", segs=24)

    def outer(z):
        return R0 + (R1 - R0) * z / H + .08
    for z in (.4, H - .42):
        rz = outer(z)
        m.lathe([(rz - .06, -.16), (rz + .02, -.16), (rz + .05, -.12), (rz + .05, .12), (rz + .02, .16), (rz - .06, .16)],
                (0, 0, z), "iron", segs=36)
        for i in range(7):
            a = 2 * math.pi * (i + .5) / 7 - math.pi * .5
            m.rivet((math.cos(a) * (rz + .05), math.sin(a) * (rz + .05), z), (math.cos(a), math.sin(a), 0), r=.07,
                    slot="brass", segs=8)
    zr = H - .42
    for s in (-1, 1):
        x = s * (outer(zr) + .1)
        m.ring((x + s * .08, 0, zr + .02), (0, 1, 0), .2, .06, "iron", segs=14, rsegs=6)
    # the rope: from one ring round the front to the other, sagging
    pts = []
    for i in range(15):
        t = i / 14
        a = math.pi + math.pi * t
        rr = outer(zr) + .32
        pts.append((math.cos(a) * rr, math.sin(a) * rr * .9, zr - .05 - .75 * math.sin(math.pi * t)))
    m.tube(pts, .09, "plaster", segs=8)
    for p in (pts[0], pts[-1]):
        m.ring(p, (0, 0, 1), .12, .05, "plaster", segs=10, rsegs=5)
    return m.obj("RK wooden bucket", col)


# ------------------------------------------------------------------ copper on the wall

def pan_shape(m, at, R, depth, handle, rnd, deep=False):
    """A copper pan / saucepan hanging by its handle (the handle up, the bowl's inside to the room, -y)."""
    def shape(bm):
        t = .06
        prof = [(0.0, 0.0), (R * .8, 0.0), (R * .95, depth * .2), (R, depth), (R + t * .6, depth + t * .4), (R - t, depth),
                (R * .93 - t, depth * .2 + t), (R * .78, t), (0.0, t)]
        m.lathe(prof, (0, 0, 0), "copper", segs=28)
        m.ring((0, 0, depth + t * .2), (0, 0, 1), R + .02, .05, "brass", segs=28, rsegs=5)
    part(m, M(at, (math.pi * .5, 0, 0)) @ M((0, -handle - R, 0)), shape)
    hx, hy, hz = at
    m.box((.2, .08, handle), (hx, hy + .04, hz - handle * .5), "iron", bevel=.025, segs=1)
    m.ring((hx, hy + .04, hz + .05), (0, 1, 0), .13, .045, "iron", segs=10, rsegs=5)
    for z in (hz - handle + .12, hz - handle + .35):
        m.rivet((hx, hy, z), (0, -1, 0), r=.06, slot="brass", segs=6)


def ladle(m, at, L, R, rnd, holes=False):
    hx, hy, hz = at
    m.box((.12, .06, L), (hx, hy, hz - L * .5), "copper", bevel=.02, segs=1)
    m.ring((hx, hy, hz + .05), (0, 1, 0), .1, .035, "copper", segs=10, rsegs=5)
    if holes:
        m.cyl(R, .06, (hx, hy - .02, hz - L - R * .9), "copper", axis="y", segs=20, bevel=.02)
        m.ring((hx, hy - .02, hz - L - R * .9), (0, 1, 0), R, .04, "copper", segs=20, rsegs=5)
        for i in range(12):
            a = 2 * math.pi * i / 12
            for rr in (R * .35, R * .7) if i % 2 == 0 else (R * .7,):
                m.cyl(.04, .07, (hx + math.cos(a) * rr, hy - .03, hz - L - R * .9 + math.sin(a) * rr), "iron", axis="y", segs=6)
    else:
        m.lathe([(0.0, -R), (R * .6, -R * .8), (R * .95, -R * .3), (R, 0.0), (R * 1.03, .03), (R * .97, .03), (R * .9, -R * .25),
                 (R * .55, -R * .7), (0.0, -R * .85)], (hx, hy - R * .6, hz - L - R * .5), "copper", segs=20)


def copper_rack(col, rnd):
    """A09's pan rack: an iron bar on two brackets, brass rings on it, a frying pan, a saucepan, a ladle, a skimmer and
    a small ladle on brass S-hooks (pivot at the bar's back on the wall, the room at -y)."""
    m = K.Mesh()
    L = 5.6
    m.cyl(.13, L, (0, -.55, 0), "iron", axis="x", segs=12)
    for s in (-1, 1):
        x = s * (L * .5 - .2)
        m.box((.22, .6, .22), (x, -.3, 0), "iron", bevel=.04, segs=1)
        m.box((.3, .08, .7), (x, -.02, 0), "iron", bevel=.03, segs=1)
        m.rivet((x, -.07, .22), (0, -1, 0), r=.07, slot="brass", segs=8)
        m.rivet((x, -.07, -.22), (0, -1, 0), r=.07, slot="brass", segs=8)
        m.lathe([(0.0, -.2), (.2, -.12), (.22, 0.0), (.2, .12), (0.0, .2)], (s * (L * .5 + .08), -.55, 0), "brass", axis="x", segs=12)
    xs = (-2.0, -.95, .1, 1.1, 2.05)
    for x in xs:
        m.ring((x, -.55, 0), (1, 0, 0), .2, .05, "brass", segs=12, rsegs=5)
        m.tube([(x, -.55, -.2), (x, -.55, -.42), (x + .1, -.55, -.55), (x, -.55, -.66)], .045, "brass", segs=6)
    pan_shape(m, (xs[0], -.6, -.7), 1.05, .32, 1.5, rnd)
    pan_shape(m, (xs[1], -.62, -.7), .78, .7, .9, rnd)
    ladle(m, (xs[2], -.58, -.7), 2.0, .5, rnd)
    ladle(m, (xs[3], -.58, -.7), 1.7, .52, rnd, holes=True)
    ladle(m, (xs[4], -.58, -.7), 1.5, .38, rnd)
    ob = m.obj("RK copper pan rack", col)
    big_hammer(ob, .45)
    return ob


def pot(m, at, R, H, rnd):
    """A09's lidded copper pot: hammered body, a rolled rim, a high domed lid with a brass ball knob, brass loop handles."""
    x, y, z = at
    prof = [(0.0, 0.0), (R * .85, 0.0), (R * .97, H * .08), (R, H * .4), (R * .98, H * .85), (R * .95, H), (R * 1.0, H + .05),
            (R * .9, H + .05)]
    m.lathe(prof, at, "copper", segs=28)
    m.lathe([(R * 1.0, 0.0), (R * .97, .15), (R * .78, .4), (R * .45, .56), (0.0, .6)], (x, y, z + H + .04), "copper", segs=28)
    m.ring((x, y, z + H + .06), (0, 0, 1), R * .99, .05, "brass", segs=28, rsegs=5)
    m.ring((x, y, z + H * .86), (0, 0, 1), R * .99, .045, "brass", segs=28, rsegs=5)
    m.lathe([(0.0, 0.0), (.14, 0.0), (.1, .1), (.24, .26), (.22, .44), (0.0, .5)], (x, y, z + H + .6), "brass", segs=12)
    for s in (-1, 1):
        m.ring((x + s * (R + .17), y, z + H * .72), (0, 1, 0), .24, .07, "brass", segs=14, rsegs=6)
        m.rivet((x + s * R * .99, y, z + H * .72), (s, 0, 0), r=.08, slot="brass", segs=8)


def pot_shelf(col, rnd):
    """A09's pot shelf: a thick oak board on two scrolled oak brackets, brass bolt heads, three tall lidded copper pots
    (pivot at the board's back on the wall, the room at -y)."""
    m = K.Mesh()
    L, D, T = 6.0, 2.1, .5
    m.box((L, D, T), (0, -D * .5, 0), "oak", bevel=.1, segs=2)
    for s in (-1, 1):
        x = s * (L * .5 - .9)
        # the scrolled bracket in the wall's normal plane: (y, z) from the wall's top corner
        outline = [(0, 0), (-1.9, 0), (-1.9, -.4), (-1.6, -.46), (-1.25, -.64), (-.92, -1.02), (-.65, -1.45), (-.42, -1.85),
                   (-.14, -2.05), (0, -2.05)]
        m.prism(outline, -.3, .3, "oak", at=(x, 0, -T * .5), rot=Matrix(((0, 0, 1), (1, 0, 0), (0, 1, 0))))
        m.rivet((x, -D - .01, 0), (0, -1, 0), r=.16, slot="brass", segs=10)
    pot(m, (-1.75, -1.05, T * .5), 1.05, 1.75, rnd)
    pot(m, (.5, -1.05, T * .5), .9, 1.45, rnd)
    pot(m, (2.25, -1.05, T * .5), .68, 1.15, rnd)
    ob = m.obj("RK pot shelf", col)
    big_hammer(ob, .45)
    return ob


def big_hammer(ob, k=.3):
    me = ob.data
    idx = {i for i, mm in enumerate(me.materials) if mm and mm.name == "RK | copper"}
    uv = me.uv_layers[0].data
    for p in me.polygons:
        if p.material_index in idx:
            for li in p.loop_indices:
                uv[li].uv = uv[li].uv * k


# ------------------------------------------------------------------ the Knight Stables' barrel and crate

def reuse(path, name, height, col):
    """Import a Knight Stables FBX (read only), scale it to `height`, its foot at 0, its wood and iron materials
    swapped for the kitchen's oak and iron."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == "MESH"]
    for o in new:
        for c in list(o.users_collection):
            c.objects.unlink(o)
        col.objects.link(o)
    bpy.context.view_layer.update()
    for o in meshes:
        o.data.transform(o.matrix_world)
        o.parent = None
        o.matrix_world = Matrix.Identity(4)
    for o in new:
        if o.type != "MESH":
            bpy.data.objects.remove(o)
    ob = K.k.join(meshes, name) if len(meshes) > 1 else meshes[0]
    ob.name = ob.data.name = name
    vs = [v.co for v in ob.data.vertices]
    lo = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
    hi = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    s = height / (hi.z - lo.z)
    ob.data.transform(Matrix.Scale(s, 4) @ Matrix.Translation(Vector((-(lo.x + hi.x) * .5, -(lo.y + hi.y) * .5, -lo.z))))
    for i, mat in enumerate(ob.data.materials):
        n = (mat.name if mat else "").lower()
        ob.data.materials[i] = K.k.slot("iron" if ("iron" in n or "metal" in n) else "oak")
    # metre UVs like the kitchen's own (the stables' UVs drew their own simple tiles)
    K.k.surface_uvs(ob, 3)
    return ob, (hi - lo) * s


# ------------------------------------------------------------------ the dressing

def place(proto, col, at, yaw=0.0, name=None):
    o = proto.copy()
    o.name = name or proto.name
    col.objects.link(o)
    o.location = Vector(at)
    o.rotation_euler = (0, 0, yaw)
    return o


def east(y, z):
    """A hung prop's pivot on the east wall's face (its -y turned to the room, -x)."""
    return (EAST, y, z), -math.pi * .5


def build(col):
    rnd = random.Random(909)
    protos = col_protos = K.coll("RK K2 props (pieces)", col)
    P = {
        "ham": ham_rack(protos, rnd),
        "garlic": garlic_braid(protos, rnd),
        "herbs": herb_bundle(protos, rnd),
        "lavender": herb_bundle(protos, rnd, "lavender"),
        "sack": flour_sack(protos, rnd),
        "veg": veg_basket(protos, rnd),
        "bread": bread_basket(protos, rnd),
        "bucket": bucket(protos, rnd),
        "rack": copper_rack(protos, rnd),
        "shelf": pot_shelf(protos, rnd),
    }
    P["barrel"], bdim = reuse(BARREL_FBX, "RK barrel (Knight Stables)", 3.2, protos)
    P["crate"], cdim = reuse(CRATE_FBX, "RK crate (Knight Stables)", 2.4, protos)
    for o in P.values():
        o.location = (0, 0, 0)
    # the pieces' collection is the parts list (kept out of the dressed scene's renders)
    lay = K.coll("RK K2 props (placed)", col)
    # east wall, between its piers (rk_k2_east_wall: lines 112.15 .. 78 in four bays, 78 .. -0.15 in nine), under its
    # windows (sill 16.2), over its string course (9.7): hams and garlic, the pot shelf, two pan racks behind the range
    for key, y, z, off in (("ham", 4.19, 13.6, 0), ("garlic", 11.3, 13.8, .35), ("herbs", 12.9, 13.8, .2),
                           ("lavender", 14.4, 13.8, .2), ("ham", 21.56, 13.6, 0), ("shelf", 38.92, 12.3, 0),
                           ("rack", 64.98, 13.3, 0), ("rack", 73.66, 13.3, 0), ("garlic", 89.9, 13.8, .35),
                           ("herbs", 91.6, 13.8, .2)):
        at, yaw = east(y, z)
        place(P[key], lay, (at[0] - off, at[1], at[2]), yaw)
    # in front of the worktable (its south face y 61): sacks, the baskets, a bucket by the wash lane
    for key, x, y, yaw in (("sack", 2.0, 58.6, .3), ("sack", 4.6, 59.0, -.4), ("sack", 3.0, 56.4, 1.2),
                           ("veg", 8.6, 58.8, .2), ("bread", 25.0, 57.4, -.3), ("veg", -8.5, 58.8, 1.0),
                           ("bucket", -24.6, 58.2, .4), ("bucket", -23.4, 55.6, 2.0),
                           ("veg", -14.0, 78.0, .5), ("sack", -17.6, 78.6, .1), ("bread", 12.0, 92.0, .7)):
        place(P[key], lay, (x, y, 0), yaw)
    # barrels and crates: by the range's south end and along the east wall's south part
    for key, x, y, yaw in (("barrel", 48.5, 52.0, 0), ("barrel", 48.6, 48.2, 1.1), ("crate", 44.6, 52.3, .05),
                           ("crate", 44.7, 52.2, -.1), ("barrel", 49.4, 10.0, .3), ("crate", 49.2, 14.4, 0),
                           ("barrel", 49.4, 33.0, 2.0), ("bucket", 46.4, 31.2, 0), ("sack", 49.2, 37.0, .8)):
        o = place(P[key], lay, (x, y, 0), yaw)
    # the second crate stacked on the first
    stack = [o for o in lay.objects if o.name.startswith("RK crate")][1]
    stack.location.z = cdim.z
    return P, lay


def stills(P, lay, col):
    S = K.STILLS
    K.preview()
    pieces = K.coll("RK K2 props (pieces)", col)
    lay_hidden = (lay, pieces)

    def solo(o, ref, out, yaw=-25, pitch=12, dist=None, target=None):
        for x in pieces.objects:
            x.hide_render = x is not o
        lay.hide_render = True
        vs = [o.matrix_world @ Vector(c) for c in o.bound_box]
        lo = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
        hi = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
        c = target or (lo + hi) * .5
        d = dist or max((hi - lo).length * 2.1, 3.0)
        K.render(os.path.join(S, out + "_render.png"), c, yaw, pitch, d, w=700, h=700)
        K.compare(ref, os.path.join(S, out + "_render.png"), os.path.join(S, out + "_compare.png"))
    # the hung ones face -y in their own frame
    solo(P["ham"], "A09_ham_rack", "ham_rack", yaw=-15)
    solo(P["garlic"], "A09_garlic_herbs", "garlic_braid", yaw=-10)
    solo(P["herbs"], "A09_garlic_herbs", "dried_herbs", yaw=-10)
    solo(P["sack"], "A09_flour_sack", "flour_sack", yaw=-20, pitch=14)
    solo(P["veg"], "A09_vegetable_basket", "vegetable_basket", yaw=-15, pitch=22)
    solo(P["bread"], "A09_bread_basket", "bread_basket", yaw=-15, pitch=22)
    solo(P["bucket"], "A09_bucket", "bucket", yaw=-15, pitch=14)
    solo(P["rack"], "A09_copper_rack", "copper_rack", yaw=-15, pitch=8)
    solo(P["shelf"], "A09_pot_shelf", "pot_shelf", yaw=-15, pitch=14)
    solo(P["barrel"], "A09_all", "barrel_reuse", yaw=-20, pitch=14)
    solo(P["crate"], "A09_all", "crate_reuse", yaw=-25, pitch=18)
    for x in pieces.objects:
        x.hide_render = True
    lay.hide_render = False
    K.render(os.path.join(S, "props_placed_render.png"), (30.0, 40.0, 4.0), -40, 22, 60, w=1200, h=760)
    for x in pieces.objects:
        x.hide_render = False


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    K.reset()
    col = K.coll(COL)
    P, lay = build(col)
    for key, o in P.items():
        K.log(o.name, [o])
    if "stills" in argv:
        stills(P, lay, col)
    # the parts list stays in the file, out of the way of the dressed room
    pieces = K.coll("RK K2 props (pieces)", col)
    pieces.hide_viewport = pieces.hide_render = True
    for o in pieces.objects:          # each object too: rk_lighten counts and lightens what renders, object by object
        o.hide_render = True
    K.save(OUT_BLEND)


if __name__ == "__main__":
    main()
