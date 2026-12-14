"""Royal portrait gallery G0: the workshop's picture crates (the G0 test piece; pg-floor, 2026-12-11).

    blender -b --factory-startup --python pg_g0_crates.py -- [stills] [export]

PG_A04's honey plank crate (stills/g1/ref/A04_crate_long.png, A04_crate_end.png; C1_crate_rows.png for the rows) built
to the grey box's crates (PortraitGalleryBuilder.Crates): 3 m deep, 2.6 m tall, 1.5 m or 2.6 m wide, four rows of them
with a gap to run through. Planks with rounded edges on every face, square corner posts, a rim round the top and the
foot, one rail round the middle, and a black iron bracket with rivets on each of the eight corners. Nothing stands out
of the grey box's collider by more than 4.5 cm (posts 3 cm, brackets 4.5 cm).

Slots: "PG | crate_wood" and "PG | crate_iron" (pg_crate_textures.py: PG_A04's colours, the grain along each board). The whole field of crates is one model in the section's
frame (Resources/PortraitGallery/Models/g0/pg_g0_crates.fbx); PortraitGalleryDressing.Floor.cs hangs it and covers
"PG picture crate" and "PG crate strap".
"""
import math, os, random, sys
import bpy, bmesh
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k   # noqa: E402
import pg_top_lighten  # noqa: E402  (12-13: pg-top's lightening, pg_top_lighten.LIGHT, applied at k.export)
pg_top_lighten.install(k)

REF = os.path.join(HERE, "stills", "g1", "ref", "A04_crate_long.png")
OUT_BLEND = os.path.join(HERE, "pg_g0_crates.blend")

# PortraitGalleryBuilder: RowZ0/RowZ1, GapX0/GapX1, HallX, CrateH; a row's crates are ceil(len / 2.6) even ones
ROW_Z0, ROW_Z1 = (12, 19.8, 27.6, 35.4), (15, 22.8, 30.6, 38.4)
GAP_X0, GAP_X1 = (-7, 3, -7, 3), (-3, 7, -3, 7)
HALL_X, H, D = 10.0, 2.6, 3.0

POST, POST_OUT = .21, .035         # the corner posts: square, standing out of the grey box's face this much
RIM = .13                          # the top and foot rims, the middle rail: this tall, flush with the grey box's face
RECESS, PLANK_T = .05, .07         # the boards sit this far in behind the rims (and the posts' further out)
BRACKET, PLATE_T, BRACKET_R = .36, .03, .12   # the iron corner plates: size, thickness, the inner corner's rounding


_rand = random.Random(1211)


def box(bm, x0, x1, y0, y1, z0, z1, mat=0):
    """An axis box; its UVs in metres with u along the box's longest side on each face (the board's length, so the
    crate wood's grain runs along every board), each box shifted on the tile so no two boards repeat."""
    r = bmesh.ops.create_cube(bm, size=1.0)
    vs = r["verts"]
    for v in vs:
        v.co = Vector((x0 if v.co.x < 0 else x1, y0 if v.co.y < 0 else y1, z0 if v.co.z < 0 else z1))
    uvl = bm.loops.layers.uv.verify()
    ext = (x1 - x0, y1 - y0, z1 - z0)
    long = max(range(3), key=lambda i: ext[i])
    off = (_rand.random() * 1.2, _rand.random() * 1.2)
    for f in {f for v in vs for f in v.link_faces}:
        f.material_index = mat
        f.normal_update()
        n = max(range(3), key=lambda i: abs(f.normal[i]))
        rest = [i for i in range(3) if i != n]
        u = long if long in rest else max(rest, key=lambda i: ext[i])
        w = next(i for i in rest if i != u)
        for lp in f.loops:
            lp[uvl].uv = (lp.vert.co[u] + off[0], lp.vert.co[w] + off[1])


def planks(bm, axis, fixed, c0, c1, z0, z1, n):
    """n boards one above the other on a vertical face, RECESS in from it: axis 'y' = a face at y = fixed, running
    along x (c0 .. c1); 'x' = a face at x = fixed, running along y."""
    s = 1 if fixed > 0 else -1
    a, b = sorted((fixed - s * RECESS, fixed - s * (RECESS + PLANK_T)))
    step = (z1 - z0) / n
    for i in range(n):
        lo, hi = z0 + i * step, z0 + (i + 1) * step
        if axis == "y":
            box(bm, c0, c1, a, b, lo, hi)
        else:
            box(bm, a, b, c0, c1, lo, hi)


def rivet(bm, at, normal, r=.038):
    """A domed rivet head on a face (6 sides, two rings), standing along `normal`."""
    n = Vector(normal)
    u = n.orthogonal().normalized()
    v = n.cross(u)
    ts = [i * math.tau / 6 for i in range(6)]
    rings = [[bm.verts.new(Vector(at) + n * hgt + (u * math.cos(t) + v * math.sin(t)) * r * k) for t in ts]
             for hgt, k in ((0, 1.0), (.018, .7))]
    top = bm.verts.new(Vector(at) + n * .028)
    for r0, r1 in zip(rings, rings[1:]):
        for i in range(6):
            j = (i + 1) % 6
            bm.faces.new((r0[i], r0[j], r1[j], r1[i])).material_index = 1
    for i in range(6):
        bm.faces.new((rings[-1][i], rings[-1][(i + 1) % 6], top)).material_index = 1


def plate(bm, origin, U, V, N):
    """One iron corner plate lying on a face: (0, 0) at the crate's corner, U and V along the face away from it, N out
    of the face; a square of BRACKET with its inner corner rounded, PLATE_T thick, three rivets."""
    o, U, V, N = Vector(origin), Vector(U), Vector(V), Vector(N)
    S, R = BRACKET, BRACKET_R
    pts = [(0, 0), (S, 0)] + [(S - R + R * math.cos(t), S - R + R * math.sin(t))
                              for t in [i * (math.pi / 2) / 6 for i in range(7)]] + [(0, S)]
    lo = [bm.verts.new(o + U * a + V * b) for a, b in pts]
    hi = [bm.verts.new(o + U * a + V * b + N * PLATE_T) for a, b in pts]
    n = len(pts)
    f_hi = bm.faces.new(hi)
    f_lo = bm.faces.new(list(reversed(lo)))
    sides = [bm.faces.new((lo[i], lo[(i + 1) % n], hi[(i + 1) % n], hi[i])) for i in range(n)]
    for f in [f_hi, f_lo] + sides:
        f.material_index = 1
    if f_hi.normal_update() is None and f_hi.normal.dot(N) < 0:
        bmesh.ops.reverse_faces(bm, faces=[f_hi, f_lo] + sides)
    for a, b in ((.085, .085), (.25, .085), (.085, .25)):
        rivet(bm, o + U * a + V * b + N * PLATE_T, N)


def crate(w, name, col):
    """One crate, its origin at the middle of its foot; Blender x along the row, y across it (Unity z), z up."""
    wood = bmesh.new()
    hx, hy = w / 2, D / 2
    inner = RECESS + PLANK_T + .01
    # the boards: three on every side (as PG_A04) between the posts, the foot rim and the top rim, set in behind them
    for sgn in (-1, 1):
        planks(wood, "y", sgn * hy, -hx + POST - POST_OUT, hx - POST + POST_OUT, RIM, H - RIM, 3)
        planks(wood, "x", sgn * hx, -hy + POST - POST_OUT, hy - POST + POST_OUT, RIM, H - RIM, 3)
    # the lid: boards along the row, set down inside the top rim
    n_lid = 6
    for i in range(n_lid):
        y0 = -hy + RIM + (D - 2 * RIM) * i / n_lid
        y1 = -hy + RIM + (D - 2 * RIM) * (i + 1) / n_lid
        box(wood, -hx + RIM, hx - RIM, y0, y1, H - .1, H - .03)
    # the boards pillowed: a full round on every edge, so each one swells and the joints between are deep grooves
    ob = k.new_object(name, wood, col, slots=("crate_wood",))
    k.bevel(ob, width=.045, segments=2, angle=40)
    wood = bmesh.new()
    box(wood, -hx + inner, hx - inner, -hy + inner, hy - inner, 0, H - .04)     # the core behind (dark in the grooves)
    # the rims round the top and the foot (PG_A04 has no middle rail): flush with the grey box's face
    for z0, z1 in ((0, RIM), (H - RIM, H + .01)):
        for sgn in (-1, 1):
            box(wood, -hx + POST - POST_OUT, hx - POST + POST_OUT, *sorted((sgn * (hy - RIM), sgn * hy)), z0, z1)
            box(wood, *sorted((sgn * (hx - RIM), sgn * hx)), -hy + POST - POST_OUT, hy - POST + POST_OUT, z0, z1)
    ro = k.new_object(name + " rims", wood, col, slots=("crate_wood",))
    k.bevel(ro, width=.028, segments=2, angle=40)
    # the corner posts, their own round bevel (fuller than the boards')
    posts = bmesh.new()
    for sx in (-1, 1):
        for sy in (-1, 1):
            box(posts, *sorted((sx * (hx - POST + POST_OUT), sx * (hx + POST_OUT))),
                *sorted((sy * (hy - POST + POST_OUT), sy * (hy + POST_OUT))), 0, H + .02)
    po = k.new_object(name + " posts", posts, col, slots=("crate_wood",))
    k.bevel(po, width=.05, segments=3, angle=40)
    # the iron: on each of the eight corners a plate on the long face, one on the end, one on the lid or under the
    # foot's corner (the lid's only at the top), each wrapping the post
    iron = bmesh.new()
    e = POST_OUT
    for sx in (-1, 1):
        for sy in (-1, 1):
            for top in (False, True):
                zc, vz = (H + .02, -1) if top else (0.0, 1)
                cx, cy = sx * (hx + e), sy * (hy + e)
                plate(iron, (cx + sx * PLATE_T, cy, zc), (-sx, 0, 0), (0, 0, vz), (0, sy, 0))       # long face
                plate(iron, (cx, cy, zc), (0, -sy, 0), (0, 0, vz), (sx, 0, 0))                      # end
                if top:
                    plate(iron, (cx + sx * PLATE_T, cy + sy * PLATE_T, zc), (-sx, 0, 0), (0, -sy, 0), (0, 0, 1))
    me = bpy.data.meshes.new(name + " iron")
    iron.to_mesh(me)
    iron.free()
    io = k.new_object(name + " iron", me, col)
    me.materials.append(k.slot("crate_wood"))
    me.materials.append(k.slot("crate_iron"))
    k.bevel(io, width=.011, segments=2, angle=40)
    k.surface_uvs(io)
    return ob, ro, po, io


def rows():
    """(x0, x1, z0, z1) of every crate (Unity metres), as PortraitGalleryBuilder.Crates lays them."""
    out = []
    for r in range(4):
        for x0, x1 in ((-HALL_X, GAP_X0[r]), (GAP_X1[r], HALL_X)):
            n = max(1, math.ceil((x1 - x0) / 2.6 - 1e-6))
            w = (x1 - x0) / n
            for i in range(n):
                out.append((x0 + i * w, x0 + (i + 1) * w, ROW_Z0[r], ROW_Z1[r]))
    return out


def build(only_row=None):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new("PG crates")
    bpy.context.scene.collection.children.link(col)
    protos = {}
    placed = []
    for i, (x0, x1, z0, z1) in enumerate(rows()):
        if only_row is not None and z0 != ROW_Z0[only_row]:
            continue
        w = round(x1 - x0, 3)
        if w not in protos:
            protos[w] = crate(w, "PG crate %.2f" % w, col)
            for o in protos[w]:
                o.location = (0, 0, -100)      # the prototypes stay out of the way; copies stand in the rows
        for o in protos[w]:
            c = o.copy()
            c.data = o.data.copy()
            c.name = "%s #%d" % (o.name, i)
            col.objects.link(c)
            # Unity (x, y, z) -> Blender (x, z, y)
            c.location = k.at(((x0 + x1) / 2, 0, (z0 + z1) / 2))
            placed.append(c)
    for ps in protos.values():
        for o in ps:
            bpy.data.objects.remove(o)
    n = k.tris([o for o in placed if not o.name.startswith("x")])
    print("CRATES %d placed, %d tris (%d each on average)" % (len(placed) // 2, n, n // max(1, len(placed) // 2)))
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    return col, placed


def floor(z=0.0):
    bm = bmesh.new()
    box(bm, -12, 12, 8, 42, -.1, 0)
    return k.new_object("floor (still only)", bm, None, slots=("floor",))


def stills(placed):
    out = os.path.join(HERE, "stills", "g1", "parts")
    os.makedirs(out, exist_ok=True)
    fl = floor()
    k.surface_uvs(fl)
    k.preview_materials()
    sc, cam = k.still_setup(1300, 760, lens=50)
    # one crate from the front, as the sheet
    one = [o for o in placed if o.name.endswith("#3")]        # row 1's first 2.6 m crate (x -3 .. -0.4)
    c = one[0].location
    k.aim(cam, (c.x, c.y, 1.2), 215, 20, 10)
    for o in placed:
        o.hide_render = o not in one
    fl.hide_render = True
    tmp = os.path.join(out, "_tmp.png")
    sc.render.filepath = tmp
    bpy.ops.render.render(write_still=True)
    k.compare(REF, tmp, os.path.join(out, "crate_compare.png"))
    os.remove(tmp)
    for o in placed:
        o.hide_render = False
    fl.hide_render = False
    # the first row and its gap, from the start of the hall (as C1_crate_rows)
    k.aim(cam, (-1, 13.5, 1.0), -70, 28, 17)
    sc.render.filepath = os.path.join(out, "crate_row.png")
    bpy.ops.render.render(write_still=True)
    # a corner close up
    k.aim(cam, (-7.0, 12.0, 2.2), -60, 25, 2.6)
    sc.render.filepath = os.path.join(out, "crate_corner.png")
    bpy.ops.render.render(write_still=True)
    print("STILLS", out)


def main(args):
    col, placed = build(only_row=0 if "row" in args else None)
    if "stills" in args:
        stills(placed)
    if "export" in args:
        k.export(col.name, "pg_g0_crates", "g0")


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
