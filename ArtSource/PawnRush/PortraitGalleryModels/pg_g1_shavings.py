"""Royal portrait gallery G1: the workshop's shavings piles (pg-floor, 2026-12-12).

    blender -b --factory-startup --python pg_g1_shavings.py -- [stills] [export]

PG_A04's pile of curled plane shavings (stills/g1/ref/A04_shavings_pile.png), PLAN 2-2 G1 "대팻밥 더미(궤짝 옆만)": only
beside the crates, never in the run. The grey box has no piles; they stand against the crates' faces where the route
(portrait_gallery_layout.py WAY) does not pass: three on the first row's south face (the foyer side; the route runs from
the foyer's middle to the gap at x -7 .. -3), three on the last row's north face (the route leaves the gap at x 3 .. 7
for the door in the east wall). The carried frames' lanes (between the rows) stay clear.

Each shaving is a wide ribbon (as wide as its curl) rolled one and a half to two turns, tightening to a spiral's eye,
its outer end flicked out flat; 2 cm thick with rounded edges (both faces drawn: Unity culls back faces). A pile: nine
rolls on the floor, six on them, one or two big loops on top, small curls and flat flakes round its foot; 1.4 times the
sheet's proportions (about 2.7 x 1.2 m, its top loop 1.35 m up) so it reads beside a 2.6 m crate. Decoration only: no
collider.

Slot: "PG | shavings" (a pale planed-wood colour). One model in the section's frame (Models/g1/pg_g1_shavings.fbx);
PortraitGalleryDressing.Floor.cs hangs it, covering nothing.
"""
import math, os, random, sys
import bpy, bmesh
from mathutils import Vector, Matrix, Euler

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k   # noqa: E402
import pg_top_lighten  # noqa: E402  (12-13: pg-top's lightening, pg_top_lighten.LIGHT, applied at k.export)
pg_top_lighten.install(k)

REF = os.path.join(HERE, "stills", "g1", "ref", "A04_shavings_pile.png")

# PortraitGalleryBuilder: RowZ0[0] = 12 (the first row's south face), RowZ1[3] = 38.4 (the last row's north face)
# (Unity x, the crate face's z, which way out of the crate)
PILES = ((-8.7, 12.0, -1), (4.6, 12.0, -1), (8.4, 12.0, -1),
         (-8.8, 38.4, +1), (-5.0, 38.4, +1), (-1.4, 38.4, +1))
THICK = .02
S = 1.4                            # the pile's scale: the sheet's chunky curls, readable beside a 2.6 m crate


def shaving(bm, rng, R, W, turns, at, rot, flick=True):
    """One curled shaving, as the sheet's: a wide ribbon (width W about the radius R) rolled round a local x axis
    once or once and a half, tightening to .55 R, its outer end flicked out flat (it lies on the pile or the floor)."""
    n = max(14, int(turns * 22))
    T = turns * 2 * math.pi
    pitch = W * rng.uniform(.0, .25)                # nearly a plain roll, the turns side by side
    tail = rng.uniform(.22, .32) if flick else 0.0
    rings = []
    for i in range(n + 1):
        t = i / n
        a = t * T
        r = R * (1 - .62 * t)                        # tightening to a spiral's eye, as the sheet's
        if t < tail:                                 # the flick: the start opens out
            r *= 1 + 2.2 * (1 - t / tail) ** 2
        w = W * (.5 + .5 * math.sin(math.pi * min(1.0, .2 + t * .8)) - .2 * t * t)
        th = THICK * (.6 + .4 * (1 - t))
        nrm = Vector((0, math.cos(a), math.sin(a)))
        c = Vector((pitch * a / (2 * math.pi) - pitch * turns / 2, 0, 0)) + nrm * r
        ax = Vector((1, 0, 0))
        # a soft lens-shaped section: 6 points (the ribbon's two faces and its rounded edges)
        pts = (c - ax * w / 2, c - ax * w * .4 - nrm * th / 2, c + ax * w * .4 - nrm * th / 2,
               c + ax * w / 2, c + ax * w * .4 + nrm * th / 2, c - ax * w * .4 + nrm * th / 2)
        rings.append([bm.verts.new(at + rot @ p) for p in pts])
    m = 6
    for r0, r1 in zip(rings, rings[1:]):
        for j in range(m):
            f = bm.faces.new((r0[j], r0[(j + 1) % m], r1[(j + 1) % m], r1[j]))
            f.smooth = True
    bm.faces.new(rings[0][::-1])
    bm.faces.new(rings[-1])


def _roll(rng, yaw=None, tilt=.25):
    """A roll's orientation: its axis level (a little tilt), turned `yaw` about the vertical, its flicked end hanging down."""
    yaw = rng.uniform(0, 2 * math.pi) if yaw is None else yaw
    return (Euler((0, 0, yaw)).to_matrix() @ Euler((0, rng.uniform(-tilt, tilt), 0)).to_matrix()
            @ Euler((-math.pi / 2 + rng.uniform(-.7, .5), 0, 0)).to_matrix())   # the flicked end down, on the pile


def chip(bm, rng, at):
    """A flat flake lying on the floor (the sheet's loose chips)."""
    w, d = rng.uniform(.07, .12) * S, rng.uniform(.05, .08) * S
    rot = Euler((rng.uniform(-.15, .15), rng.uniform(-.15, .15), rng.uniform(0, math.pi))).to_matrix()
    r = bmesh.ops.create_cube(bm, size=1.0)
    for v in r["verts"]:
        v.co = at + rot @ Vector((v.co.x * w, v.co.y * d, v.co.z * THICK))


def pile(bm, rng, x, z_face, out):
    """A heap of shavings against a crate face at Unity z z_face, its middle x, spreading `out` (+1 north / -1 south):
    a ring of rolls on the floor, a second layer on them, one or two big loops on top, flakes round the foot."""
    A, B = rng.uniform(.75, .9) * S, rng.uniform(.5, .6) * S     # half length along the crate, depth out of it
    y0 = z_face + out * .05

    def spot(u, v):                                       # u -1 .. 1 along the crate, v 0 .. 1 out of it
        return x + u * A, y0 + out * v * B

    for i in range(9):                                    # the floor layer
        u = -1 + 2 * (i + rng.uniform(.2, .8)) / 9
        v = rng.uniform(.2, .8) * (1 - .35 * abs(u))
        R = rng.uniform(.11, .15) * S
        px, py = spot(u * .85, v)
        shaving(bm, rng, R, rng.uniform(.13, .19) * S, rng.uniform(1.4, 2.0), Vector((px, py, R * .9)), _roll(rng, tilt=.15))
    for i in range(6):                                    # the second layer, on them
        u = -1 + 2 * (i + rng.uniform(.25, .75)) / 6
        v = rng.uniform(.15, .5)
        R = rng.uniform(.12, .16) * S
        px, py = spot(u * .62, v)
        shaving(bm, rng, R, rng.uniform(.14, .2) * S, rng.uniform(1.3, 1.8), Vector((px, py, .2 * S + R * .8)), _roll(rng, tilt=.3))
    for i in range(rng.choice((1, 2, 2))):                # the top: big loops
        R = rng.uniform(.15, .19) * S
        px, py = spot(rng.uniform(-.3, .3), rng.uniform(.1, .35))
        shaving(bm, rng, R, rng.uniform(.17, .22) * S, rng.uniform(1.1, 1.4), Vector((px, py, .38 * S + R * .7)), _roll(rng, tilt=.25))
    for _ in range(4):                                    # small curls lying round the foot
        a = rng.uniform(.15, math.pi - .15)
        d = rng.uniform(1.0, 1.2)
        R = rng.uniform(.05, .07) * S
        px, py = x + math.cos(a) * A * d, y0 + out * math.sin(a) * B * d
        shaving(bm, rng, R, rng.uniform(.07, .1) * S, rng.uniform(1.2, 1.6), Vector((px, py, R * .85)), _roll(rng, tilt=.05), flick=False)
    for _ in range(7):                                    # flakes
        a = rng.uniform(.1, math.pi - .1)
        d = rng.uniform(1.0, 1.45)
        chip(bm, rng, Vector((x + math.cos(a) * A * d, y0 + out * math.sin(a) * B * d, THICK / 2)))


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new("PG shavings")
    bpy.context.scene.collection.children.link(col)
    rng = random.Random(1212)
    obs = []
    for i, (x, zf, out) in enumerate(PILES):
        bm = bmesh.new()
        pile(bm, rng, x, zf, out)
        ob = k.new_object("PG shavings pile %d" % (i + 1), bm, col, slots=("shavings",))
        k.surface_uvs(ob)
        obs.append(ob)
    print("SHAVINGS %d piles, %d tris" % (len(obs), k.tris(obs)))
    return col, obs


def _crates_for_still():
    """Plain stand-ins for the crates behind the piles (stills only)."""
    bm = bmesh.new()
    for x0, x1, z0, z1 in ((-10, -7, 12, 15), (-3, 10, 12, 15), (-10, 3, 35.4, 38.4), (7, 10, 35.4, 38.4)):
        r = bmesh.ops.create_cube(bm, size=1.0)
        for v in r["verts"]:
            v.co = Vector(((x0 + x1) / 2 + v.co.x * (x1 - x0), (z0 + z1) / 2 + v.co.y * (z1 - z0), 1.3 + v.co.z * 2.6))
    ob = k.new_object("crates (still only)", bm, None, slots=("crate_wood",))
    k.surface_uvs(ob)
    bm = bmesh.new()
    r = bmesh.ops.create_cube(bm, size=1.0)
    for v in r["verts"]:
        v.co = Vector((v.co.x * 24, 25 + v.co.y * 40, -.05 + v.co.z * .1))
    fl = k.new_object("floor (still only)", bm, None, slots=("floor",))
    k.surface_uvs(fl)


def stills(obs):
    out = os.path.join(HERE, "stills", "g1", "parts")
    os.makedirs(out, exist_ok=True)
    _crates_for_still()
    k.preview_materials()
    sc, cam = k.still_setup(1100, 760, lens=50)
    # one pile close, as the sheet
    p = obs[1]
    c = sum((Vector(v) for v in p.bound_box), Vector()) / 8
    c = p.matrix_world @ c
    k.aim(cam, (c.x, c.y, .35), 0, 16, 3.6)
    tmp = os.path.join(out, "_tmp.png")
    sc.render.filepath = tmp
    bpy.ops.render.render(write_still=True)
    k.compare(REF, tmp, os.path.join(out, "shavings_compare.png"))
    os.remove(tmp)
    # the first row from the foyer, at a player's eye
    k.aim(cam, (6.4, 11.4, .4), -15, 18, 8)
    sc.render.filepath = os.path.join(out, "shavings_row_south.png")
    bpy.ops.render.render(write_still=True)
    # the last row's north side
    k.aim(cam, (-5, 39, .4), 180, 18, 10)
    sc.render.filepath = os.path.join(out, "shavings_row_north.png")
    bpy.ops.render.render(write_still=True)
    print("STILLS", out)


def main(args):
    col, obs = build()
    if "stills" in args:
        stills(obs)
    if "export" in args:
        k.export(col.name, "pg_g1_shavings", "g1")


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
