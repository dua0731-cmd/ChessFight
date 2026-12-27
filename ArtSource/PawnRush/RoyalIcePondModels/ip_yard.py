"""The royal ice pond's entry yard floor (입구 마당 바닥, R1120 step 6, zone 1, 2026-12-21, after the user's "확정, 다음" on
the ice band and saws): the pale pink flags of the exact concept IPX_01 (courses running across the yard, pillowed edges,
clear joints with a little snow caught in them), from the gate wall (z 0) out to the bank's coping (r 43.28), the same
flags as zone 3's north yard (ip_z3_yard: the confirmed wall's stone tile on every flag, the lime bed in the joints).

    blender -b --factory-startup --python ip_yard.py [-- stills] [-- export]

Covers (RoyalIcePondBuilder.EntryYard): "IP entry yard" (x -18 .. 18, z 0 .. 21) and its strips "IP entry yard (to the
bank's edge)". Their colliders stay. The flags stop at the coping (r 43.28), and skip what the sled hill stands on.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ip_kit as k   # noqa: E402
import ip_walls as w   # noqa: E402
import ip_parts as p   # noqa: E402
import ip_z3_kit as z   # noqa: E402
import ip_z3_yard as zy   # noqa: E402   (its flag laying: the north yard's flags, so both yards match)
import bpy, bmesh   # noqa: E402
from mathutils import Vector   # noqa: E402

COL = "ip yard"
p.DEFAULT = COL                     # ip_z3_yard set its own on import
zy.GAP = .05                        # IPX_01: wider, clear joints between pillowed flags
OUT = os.path.join(HERE, "stills", "z1", "yard")
BLEND = os.path.join(HERE, "ip_yard.blend")
MODELS = os.path.join(HERE, "..", "..", "..", "Assets", "Resources", "RoyalIcePond", "Models")

C = zy.C
BANK = 4.4
YX, Z0, Z1 = 18.0, 0.0, 26.0        # the yard (YardX), the gate wall's face .. past the bank's edge
R_COPE = 43.28                      # behind Z1's coping
HILL = (-4.5, 4.5, 12.0, 18.0)      # the sled hill's mass (HillX, HillZ0 .. HillZ1)
WALK_FOOT = (-2.65, 2.65, 5.1, 5.9)  # the ramp's foot and its piers (PIER1 2.6): from 10 cm past the ramp's foot (RampZ0
                                    # 5), the flags running under it (12-21, the user: "썰매 언덕 구간에도 사이 빈틈이 보여" -
                                    # from 4.7 it left a 0.3 m slot open to the sky in front of the ramp and its piers)
WALK = (-2.38, 2.38, 5.9, 12.0)     # the walk up and its walls: the flags 2 cm under the walls' outer faces (SIDE1 2.4;
                                    # at 2.65 a 0.25 m bare strip ran along them, hidden by the old snow bar until the
                                    # drifts broke it, 12-21)


def keep(poly, cen):
    for nrm, c in zy.box_planes(-YX, YX, Z0, Z1):
        poly = zy.clip(poly, nrm, c)
        if len(poly) < 3:
            return []
    poly = zy.ring_cut(poly, cen, R_COPE, True)
    if len(poly) < 3:
        return []
    out = [poly]
    for box in (HILL, WALK, WALK_FOOT):
        out = zy.outside(out, zy.box_planes(*box))
    return out


def cells(rng):
    """IPX_01: courses across the yard (east-west), flags about 1.25 x 0.85 m, each course its own joints."""
    out = []
    y = Z0
    while y < Z1 - 1e-6:
        h = rng.uniform(.78, .95)
        x = -YX - rng.uniform(0, 1.2)
        while x < YX - 1e-6:
            wd = rng.uniform(1.05, 1.5)
            out.append([(x, y), (x + wd, y), (x + wd, y + h), (x, y + h)])
            x += wd
        y += h
    return out


def to_box(q, box):
    x0, x1, y0, y1 = box
    return Vector((max(x0 - q.x, 0.0, q.x - x1), max(y0 - q.y, 0.0, q.y - y1))).length


def joint_snow(polys, rng, col):
    """A little snow caught in the joints (IPX_01's white threads), thicker towards the walls, the sled hill and the bank's
    edge where the wind drops it. (12-21, the user: "전체적인 눈 배치랑 눈 그래픽을 업그래이드 시켜 봐 사진같이 어색한 부분이 많아") the threads stood up as white ridges 3 - 6 cm high
    and read as broken teeth: now they lie in the joints, their crown 0 - 6 mm over the bed (the flags' tops stand 0 - 12
    mm over it), so the flags' pillowed edges cut them into white lines, their ends sinking into the joint; three in four
    within 2.5 m of a wall, the open yard swept nearly clean."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    n = 0
    for poly in polys:
        for a, b in zip(poly, poly[1:] + poly[:1]):
            a, b = Vector(a), Vector(b)
            e = b - a
            if e.length < .4:
                continue
            mid = (a + b) * .5
            edge = min(YX - abs(mid.x), mid.y - Z0, (mid - C).length - R_COPE,
                       to_box(mid, HILL), to_box(mid, WALK), to_box(mid, WALK_FOOT))
            chance = .06 + .74 * max(0.0, 1 - edge / 2.5)
            if rng.random() > chance * .5:                    # each joint is two flags' edges: half the chance each
                continue
            L = e.length * min(.9, rng.uniform(.2, .55) * (1.4 if edge < 1.5 else 1.0))
            s0 = rng.uniform(0, e.length - L)
            d = e.normalized()
            side = Vector((-d.y, d.x))
            wid, hi = rng.uniform(.1, .15), rng.uniform(.019, .026)
            steps = max(3, int(L / .1))
            rows = []
            for i in range(steps + 1):
                t = i / steps
                taper = math.sin(math.pi * t) ** .8
                q = a + d * (s0 + L * t)
                wob = .012 * math.sin(t * 9 + n)
                row = []
                for off, up in ((-1, 0), (-.5, .75), (0, 1), (.5, .75), (1, 0)):
                    pt = q + side * (off * wid * .5 * (.5 + .5 * taper) + wob)
                    row.append(bm.verts.new((pt.x, pt.y, BANK - .02 + up * hi * taper)))
                rows.append(row)
            for r0, r1 in zip(rows, rows[1:]):
                for j in range(4):
                    f = bm.faces.new((r0[j], r0[j + 1], r1[j + 1], r1[j]))
                    for lp in f.loops:
                        lp[uv].uv = (lp.vert.co.x * .5, lp.vert.co.y * .5)
            n += 1
    bm.normal_update()
    for f in bm.faces:                                       # every ridge faces up (the rows' order can wind them down)
        if f.normal.z < 0:
            f.normal_flip()
    ob = k.new_object("ip entry yard joint snow", bm, col, slots=("snow",))
    for poly in ob.data.polygons:
        poly.use_smooth = True
    return ob, n


def patches(rng, col):
    """(12-21, the user: "전체적인 눈 배치랑 눈 그래픽을 업그래이드 시켜 봐 사진같이 어색한 부분이 많아") low patches where nobody sweeps: in the yard's
    corners, at the feet of the gate's piers and the walk's piers, round the hill's corners, along the bank's edge, and a
    few out in the open (never on the way from the gate to the ramp)."""
    spots = []

    def add(x, y, r0, r1, h0, h1):
        rx = rng.uniform(r0, r1)
        spots.append((x, y, rx, rx * rng.uniform(.5, .9), rng.uniform(h0, h1), rng.uniform(0, math.pi)))
    for s in (-1, 1):
        add(s * 17.2, .9, .5, .8, .04, .06)                               # the corners by the corner piers
        add(s * 16.3, .5, .3, .5, .025, .04)
        add(s * 8.9, .55, .3, .5, .03, .045)                               # the gate piers' feet
        add(s * 2.2, 4.55, .25, .4, .025, .04)                             # the walk's piers' fronts
        add(s * 4.85, 11.7, .35, .55, .035, .05)                           # the hill's corners
        add(s * 4.9, 18.3, .3, .5, .03, .045)
    chute = (-2.0, 2.0, HILL[3], Z1)        # the chute's way over the yard to the bank (ip_sled CH 1.5 and its posts)
    for i in range(16):                                                    # along the bank's edge
        a = math.radians(rng.uniform(-155, -25))
        r = R_COPE + rng.uniform(.25, .9)
        x, y = C.x + r * math.cos(a), C.y + r * math.sin(a)
        if abs(x) < YX - .6 and y > Z0 + .5 and to_box(Vector((x, y)), chute) > .3:
            add(x, y, .2, .45, .02, .035)
    n = 0
    for i in range(600):                                                   # a few out in the open
        x, y = rng.uniform(-YX + 1, YX - 1), rng.uniform(1.0, 22.0)
        q = Vector((x, y))
        near = min(to_box(q, HILL), to_box(q, WALK), to_box(q, WALK_FOOT), to_box(q, chute))
        if (q - C).length < R_COPE + .5 or near < .6 or (abs(x) < 3.0 and y < 6.0):
            continue
        add(x, y, .12, .3, .015, .025)
        n += 1
        if n == 14:
            break
    return p.patch("ip entry yard snow patches", spots, BANK, 1203, col=col), len(spots)


def floors():
    col = z.collection(COL)
    rng = random.Random(1201)
    st, bed = w.Stones(), []
    n = zy.lay(st, bed, cells(rng), keep, rng)
    flags = st.obj("ip entry yard flags", col, bev=.075, seg=3)
    bed_ob = zy.bed_object(bed, "ip entry yard bed", col)
    snow, ns = joint_snow(bed, rng, col)
    spots, np_ = patches(random.Random(1204), col)
    print("IP_YARD flags", n, "snow threads", ns, "patches", np_)
    return [flags, bed_ob, snow, spots]


def context():
    c = z.collection("ip yard context")
    for rel in ("Entry/ip_entry.fbx", "Sled/ip_sled.fbx", "Bank/ip_bank.fbx", "Ice/ip_ice.fbx", "Z2/ip_z2_pavilion.fbx",
                "Z3/ip_z3_bridge.fbx"):
        path = os.path.join(MODELS, rel)
        if not os.path.exists(path):
            continue
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=path, axis_forward="-Z", axis_up="Y")
        for o in set(bpy.data.objects) - before:
            for cc in list(o.users_collection):
                cc.objects.unlink(o)
            c.objects.link(o)
    bpy.ops.mesh.primitive_cylinder_add(vertices=96, radius=42.8, depth=1.7, location=(C.x, C.y, -1.15))
    water = bpy.context.object
    water.name = "ctx water"
    for cc in list(water.users_collection):
        cc.objects.unlink(water)
    c.objects.link(water)
    water.data.materials.append(bpy.data.materials.get("IP | ice") or bpy.data.materials.new("IP | ice"))
    p.box("ctx festival ground", -80, 80, -80, 130, 10.3, 10.4, slot="snow", bev=0, col=c)
    p.box("ctx corridor", -6, 6, -14, 0, BANK - 1, BANK, slot="stone", bev=0, col=c)


def stills():
    os.makedirs(os.path.join(OUT, "ref"), exist_ok=True)
    context()
    for o in bpy.data.objects:                              # the festival ground only round the cut, not over the yard
        if o.name == "ctx festival ground":
            o.hide_render = True
    k.preview_materials()
    sc, cam = k.still_setup(1200, 800, 35)
    k.neutral_light(sc)
    shots = [
        ("from_the_entry", (0.0, -4.0, 7.0), (0.0, 60.0, 5.0), 22, (k.exact("01"), None)),
        ("floor_close", (8.0, 1.0, 6.0), (8.0, 9.0, 4.4), 24, (k.exact("01"), (0, 640, 1536, 1024))),
        ("yard_to_the_bank", (-12.0, 6.0, 7.2), (6.0, 24.0, 4.4), 22, None),
    ]
    for name, e, t_, lens, ref in shots:
        z.shoot(sc, cam, OUT, name, e, t_, lens, ref)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    parts = floors()
    print("IP_YARD", len(parts), "objects", k.tris(parts), "tris")
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    if "export" in args:
        print("IP_EXPORT", k.export(COL, "ip_yard", "Entry", lod=False))
    if "stills" in args:
        stills()


if __name__ == "__main__":
    main()
