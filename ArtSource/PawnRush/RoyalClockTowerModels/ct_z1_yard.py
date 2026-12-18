"""Z1 (ct-shell): the clock yard (RoyalClockTowerBuilder.Yard) - its paving, the carpet's way as an inlaid floor
pattern (no cloth), the yard's walls and the gate's two piers.

    blender -b --factory-startup --python ct_z1_yard.py [-- still ...]

  - the paving: pale cream flags (A02's causeway paving), 1.4 x 1.0, every other row half a flag on, their tops exactly
    the yard's floor (0). The builder's carpet (3 m wide, 13 degrees, from the gate to the door) is an inlay: royal-blue
    slate flags in a gold border, gold bars across it every 2 m - flush with the paving.
  - the walls (4 m, 0.5 thick): A01 ashlar on both faces, a low plinth (0.08 proud in the yard, where people walk), and
    A01's battlement whose crenels' gold plates are the collider's top (4.0): the merlons stand over it, a picture.
  - the gate: A01 corner piers with gold finials at the gate walls' ends (x +-6 .. 7.2), outside the 12 m opening.
Collection "Z1 clock yard". The door's sill is the tower's door (ct_z1_tower, ct_walls.door's threshold).
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k  # noqa: E402
import ct_walls as w  # noqa: E402
import ct_z1_ref as ref  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

H, ZY, GATE, YW = ref.YARD_HALF, ref.YARD_Z1, ref.GATE_HALF, ref.YARD_WALL
CARPET_C, CARPET_YAW, CARPET_W, CARPET_L = (2.0, 8.8), 13.0, 3.0, 17.6     # the builder's carpet picture
BORDER = .18
# the flags' joints (12-16, the user: "바닥 사이 틈이 약간 넓어"): 4 cm with 3 cm rounds read ~10 cm wide - now the walls'
# hairline (ct_walls.JOINT ~1.5 cm) and 1.5 cm rounds, on a dark bed BED under the top
J, BEV, BED = .015, .015, .03


def _carpet_axes():
    a = math.radians(CARPET_YAW)
    d = (math.sin(a), math.cos(a))           # along (Unity yaw: z toward +x)
    n = (math.cos(a), -math.sin(a))          # across
    return d, n


def paving(col):
    rng = random.Random(71)
    m = w.Mesh()
    d, n = _carpet_axes()
    c = CARPET_C
    half = CARPET_W * .5 + BORDER
    rows = int(math.ceil(ZY / 1.0))
    for r in range(rows):
        y0, y1 = r * 1.0, min(ZY, (r + 1) * 1.0)
        off = .7 if r % 2 else 0.0
        x = -H - off
        while x < H:
            x0, x1 = max(-H, x), min(H, x + 1.4)
            x += 1.4
            if x1 - x0 < .1:
                continue
            g = J * .5
            rect = [(x0 + g, y0 + g), (x1 - g, y0 + g), (x1 - g, y1 - g), (x0 + g, y1 - g)]
            for side in (1, -1):     # the flag minus the carpet's band: the part either side of it
                p = (c[0] + side * n[0] * (half + g), c[1] + side * n[1] * (half + g))
                part = w.clip_halfplane(rect, p, (side * n[0], side * n[1]))
                if len(part) >= 3 and _area(part) > .02:
                    w.floor_stone(m, part, 0.0, .2, rng=rng, bev=BEV)
    # the joints' bed (12-16): the flags have no bottoms and the grey floor under them is not drawn, so the joints showed
    # the sky - a dark mortar sheet just under the flags' rounded edges, under the whole yard (carpet included)
    w.floor_stone(m, [(-H, 0.0), (H, 0.0), (H, ZY), (-H, ZY)], -BED, .02, bev=0.0, mat=w.MORTAR)
    objs = [m.obj("Z1 yard paving", col)]
    # the carpet's inlay: slate flags 1.5 x 1.0 along it, a gold border, gold bars across every 2 m
    m = w.Mesh()
    L = CARPET_L
    s0 = -L * .5

    def P(s, t):
        return (c[0] + d[0] * s + n[0] * t, c[1] + d[1] * s + n[1] * t)

    def inside(poly):
        poly = w.clip_halfplane(poly, (0, 0), (0, 1))
        poly = w.clip_halfplane(poly, (0, ZY), (0, -1))
        return poly
    k_ = 0
    s = s0
    while s < L * .5:
        s1 = min(L * .5, s + 1.0)
        for t0, t1 in ((-CARPET_W * .5, 0.0), (0.0, CARPET_W * .5)) if k_ % 2 == 0 else \
                ((-CARPET_W * .5, -.75), (-.75, .75), (.75, CARPET_W * .5)):
            g = J * .5
            poly = inside([P(s + g, t0 + g), P(s + g, t1 - g), P(s1 - g, t1 - g), P(s1 - g, t0 + g)])
            if len(poly) >= 3 and _area(poly) > .02:
                w.floor_stone(m, poly, 0.0, .2, rng=rng, bev=BEV, mat=w.SLATE)
        s = s1
        k_ += 1
    for t0, t1 in ((-CARPET_W * .5 - BORDER, -CARPET_W * .5), (CARPET_W * .5, CARPET_W * .5 + BORDER)):
        poly = inside([P(s0, t0), P(s0, t1), P(-s0, t1), P(-s0, t0)])
        w.floor_stone(m, poly, 0.0, .2, bev=.02, mat=w.GOLD)
    s = s0 + 1.0
    while s < L * .5 - .5:
        poly = inside([P(s - .07, -CARPET_W * .5), P(s - .07, CARPET_W * .5), P(s + .07, CARPET_W * .5),
                       P(s + .07, -CARPET_W * .5)])
        if len(poly) >= 3:
            w.floor_stone(m, poly, .004, .2, bev=.02, mat=w.GOLD)
        s += 2.0
    objs.append(m.obj("Z1 yard carpet inlay", col))
    return objs


def _area(poly):
    n = len(poly)
    return abs(sum(poly[i][0] * poly[(i + 1) % n][1] - poly[(i + 1) % n][0] * poly[i][1] for i in range(n))) * .5


def _wall_face(m, rng, length, inside, quoin_ends=()):
    """A yard wall face x 0..length: plinth, four courses of A01 ashlar to the battlement's foot (3.28)."""
    w.course_row(m, rng, 0.0, length, 0.0, .6, -.08 if inside else -.16, 1.3, 2.1, depth=.4, bev=.08)
    w.ashlar(m, rng, 0.0, length, .6, 3.28, .67, .9, 1.6, front=0.0, back=.3)
    for e in quoin_ends:
        a, b = (0.0, 1.0) if e == "left" else (length - 1.0, length)
        w.quoins(m, rng, a, b, .6, 3.28, course=.67, side=e, proud=.05)
    w.core(m, 0.0, length, -.3, 3.28)


def walls(col):
    rng = random.Random(73)
    objs = []
    W = ref.WALL
    faces = [
        # (name, p0, p1, inside?, quoin ends) - frames: the viewer on the run's right
        ("Z1 yard wall west (yard side)", (-H, 0.0), (-H, ZY), True, ()),
        ("Z1 yard wall west (outside)", (-H - W, ZY), (-H - W, 0.0), False, ("right",)),
        ("Z1 yard wall east (yard side)", (H, ZY), (H, 0.0), True, ()),
        ("Z1 yard wall east (outside)", (H + W, 0.0), (H + W, ZY), False, ("left",)),
        ("Z1 gate wall west (yard side)", (-GATE, W), (-H, W), True, ()),
        ("Z1 gate wall west (outside)", (-H - W, 0.0), (-GATE, 0.0), False, ("left",)),
        ("Z1 gate wall east (yard side)", (H, W), (GATE, W), True, ()),
        ("Z1 gate wall east (outside)", (GATE, 0.0), (H + W, 0.0), False, ("right",)),
    ]
    for name, p0, p1, inside, ends in faces:
        m = w.Mesh()
        L = (Vector(p1) - Vector(p0)).length
        _wall_face(m, rng, L, inside, ends)
        objs.append(m.obj(name, col, w.frame(p0, p1)))
    # battlements over both faces (built in the outside frames, depth = the wall's thickness)
    m = w.Mesh()
    for p0, p1 in (((-H - W, ZY), (-H - W, 0.0)), ((H + W, 0.0), (H + W, ZY)), ((-H - W, 0.0), (-GATE - .2, 0.0)),
                   ((GATE + .2, 0.0), (H + W, 0.0))):
        sub = w.Mesh()
        L = (Vector(p1) - Vector(p0)).length
        w.battlement(sub, rng, 0.0, L, 3.28, front=-.06, depth=W + .04, merlon=1.3, crenel=1.0, merlon_h=1.3)
        sub.bm.transform(w.frame(p0, p1))
        m.add(sub.bm, sub.uv)
    objs.append(m.obj("Z1 yard battlements", col))
    # the gate's piers (A01's corner pier) at the gate walls' ends
    m = w.Mesh()
    for s in (-1, 1):
        xa, xb = (GATE, GATE + 1.2) if s > 0 else (-GATE - 1.2, -GATE)
        w.corner_pier(m, rng, xa, xb, -.25, .95, 0.0, 5.8, course=.5, band_every=4, finial_scale=1.15)
    objs.append(m.obj("Z1 yard gate piers", col))
    return objs


def build():
    col = w.collection("Z1 clock yard")
    return paving(col) + walls(col)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    w.clear_scene()
    objs = build()
    print("Z1 yard tris", k.tris(objs))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "ct_z1_yard.blend"))
    shots = {"yard": ((0.0, 9.0, 1.0), 20, 35, 48, 35), "gate": ((6.5, 0.5, 3.0), 200, 15, 14, 35)}
    for sname in (args or ["yard", "gate"]):
        t, yaw, pitch, dist, lens = shots[sname]
        w.render(os.path.join(HERE, "stills", "z1", "yard_%s.png" % sname), t, yaw, pitch, dist, size=(1200, 900),
                 lens=lens, samples=24)
