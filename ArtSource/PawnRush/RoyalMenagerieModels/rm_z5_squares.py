"""Royal menagerie zone 5: the orangutans' squares on the chess table (R1121, 2026-12-22, the user: "타겟 구역까지 가면 오랑우탄이
가까이 가면서 올려주고").

    blender -b --factory-startup --python rm_z5_squares.py -- [stills] [export]

RM_Z5_Square - where to stand to be lifted: a lavender tile (the course's colour for what moves) in a honey-wood frame, let into
the marble and walnut chess board, with the print of the hand that comes in under it in walnut. One model for all eight squares
("RM orangutan <o>'s square <h>", RoyalMenagerieBuilder.Devices), written in the square's own frame (Blender x = its right, y =
ahead, from the ape's home toward the cage's middle, z = up; 0 = the step's floor). Covers "RM square's mat" and "RM square's
edge". The floor walked on stays the builder's (0): the board's own squares stand .025 over it, the tile .035, its frame .05.

The print is the hand as it lies when it has come in under somebody (move Up1 .34 s in, rm_orang_moves.py: joints from above,
palm up, so the thumb is on the right), PRINT times its size: PRINT_JOINTS, metres from the square's middle.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bmesh, bpy                       # noqa: E402
import rm_kit as k                      # noqa: E402
import rm_t0_winch as w                 # noqa: E402

COL = "RM Z5 square"
HALF, EDGE = .70, .11              # the mat (T.Palm / 2) and its frame's width
FIELD, PRINT_TOP, FRAME = .035, .043, .050
PRINT, MIDDLE, GAP = .42, (.33, -.85), .03   # the print's size against the hand's; the point of the hand laid on the square's middle
WRIST = (.64, -1.97)
PRINT_JOINTS = {                   # knuckle, two joints, tip; the finger's half width
    "thumb": (((.77, -1.60), (1.15, -1.21), (1.39, -.85), (1.60, -.47)), .24),
    "index": (((.73, -.35), (.51, .09), (.34, .32), (.14, .52)), .235),
    "middle": (((.31, -.65), (-.12, -.29), (-.39, -.10), (-.68, .08)), .25),
    "ring": (((.01, -.94), (-.46, -.84), (-.71, -.73), (-.95, -.63)), .23),
}


def rounded(half, r, n=6):
    """A square's outline with round corners, counter-clockwise."""
    out = []
    for cx, cy, a0 in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
        for j in range(n + 1):
            a = math.radians(a0 + 90 * j / n)
            out.append((cx * (half - r) + r * math.cos(a), cy * (half - r) + r * math.sin(a)))
    return out


def slab(name, col, slot, outline, z0, z1, bev):
    """An outline (x, y; counter-clockwise) from z0 up to z1, no underside."""
    bm = bmesh.new()
    lo = [bm.verts.new((x, y, z0)) for x, y in outline]
    hi = [bm.verts.new((x, y, z1)) for x, y in outline]
    bm.faces.new(hi)
    n = len(outline)
    for j in range(n):
        bm.faces.new((lo[j], lo[(j + 1) % n], hi[(j + 1) % n], hi[j]))
    rim = [e for e in bm.edges if all(v.co.z > z1 - 1e-6 for v in e.verts)]
    bmesh.ops.bevel(bm, geom=rim, offset=bev, segments=2, profile=.6, affect="EDGES")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return w._obj(name, bm, col, (slot,))


def ring(name, col, slot, outer, inner, z0, z1, bev):
    """Between two outlines of as many points, from z0 to z1, no underside."""
    bm = bmesh.new()
    n = len(outer)
    V = [[bm.verts.new((x, y, z)) for x, y in line] for line, z in ((outer, z0), (outer, z1), (inner, z1), (inner, z0))]
    for a, b in ((0, 1), (1, 2), (2, 3)):
        for j in range(n):
            bm.faces.new((V[a][j], V[a][(j + 1) % n], V[b][(j + 1) % n], V[b][j]))
    rims = [set(V[1]), set(V[2])]
    top = [e for e in bm.edges if any(e.verts[0] in s and e.verts[1] in s for s in rims)]
    bmesh.ops.bevel(bm, geom=top, offset=bev, segments=2, profile=.6, affect="EDGES")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return w._obj(name, bm, col, (slot,))


def sausage(line, radii, n=8):
    """The outline round a bent line of points, as wide (half) at each as `radii` says, its ends round; counter-clockwise."""
    pts, rad = [], []                                  # the line rounded at its corners first (a quadratic through each)
    for j in range(len(line)):
        if 0 < j < len(line) - 1:
            a, b, c = line[j - 1], line[j], line[j + 1]
            p, q = between(b, a, .45), between(b, c, .45)
            for t in (0, .25, .5, .75, 1):
                u = between(between(p, b, t), between(b, q, t), t)
                pts.append(u)
                rad.append(radii[j])
        else:
            pts.append(line[j])
            rad.append(radii[j])
    way = [math.atan2(b[1] - a[1], b[0] - a[0]) for a, b in zip(pts, pts[1:])]
    way = [way[0]] + [math.atan2(math.sin(p) + math.sin(q), math.cos(p) + math.cos(q)) for p, q in zip(way, way[1:])] + [way[-1]]
    side = lambda j, s: (pts[j][0] + s * rad[j] * math.sin(way[j]), pts[j][1] - s * rad[j] * math.cos(way[j]))
    cap = lambda j, a0: [(pts[j][0] + rad[j] * math.cos(way[j] + math.radians(a0 + 180 * k / n)), pts[j][1] + rad[j] * math.sin(way[j] + math.radians(a0 + 180 * k / n)))
                         for k in range(1, n)]
    m = len(pts)
    return [side(j, 1) for j in range(m)] + cap(m - 1, -90) + [side(j, -1) for j in reversed(range(m))] + cap(0, 90)


def round_these(circles, n=40):
    """The outline round some circles ((x, y), radius) as a string pulled tight round them would lie; counter-clockwise."""
    pts = sorted({(c[0] + r * math.cos(2 * math.pi * j / n), c[1] + r * math.sin(2 * math.pi * j / n)) for c, r in circles for j in range(n)})
    cross = lambda o, a, b: (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    half = lambda q: [h for h in _tight(q, cross)][:-1]
    return half(pts) + half(pts[::-1])


def _tight(q, cross):
    out = []
    for p in q:
        while len(out) > 1 and cross(out[-2], out[-1], p) <= 1e-9:
            out.pop()
        out.append(p)
    return out


def off(p, outline):
    """How far a point is outside an outline (inside: 0)."""
    best, inside = 9e9, True
    for a, b in zip(outline, outline[1:] + outline[:1]):
        d = (b[0] - a[0], b[1] - a[1])
        t = max(0.0, min(1.0, ((p[0] - a[0]) * d[0] + (p[1] - a[1]) * d[1]) / max(1e-12, d[0] ** 2 + d[1] ** 2)))
        best = min(best, math.hypot(p[0] - a[0] - d[0] * t, p[1] - a[1] - d[1] * t))
        inside = inside and d[0] * (p[1] - a[1]) - d[1] * (p[0] - a[0]) >= 0
    return 0.0 if inside else best


def at(p):
    return ((p[0] - MIDDLE[0]) * PRINT, (p[1] - MIDDLE[1]) * PRINT)


def between(a, b, t):
    return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)


def build():
    col = bpy.data.collections.new(COL)
    bpy.context.scene.collection.children.link(col)
    slab("RM square field", col, "lavender", rounded(HALF + .01, .10), 0.0, FIELD, .004)
    ring("RM square frame", col, "wood", rounded(HALF + EDGE, .17), rounded(HALF, .09), 0.0, FRAME, .012)
    low = FIELD - .02
    # the palm in one broad piece: its heel, the ball of its thumb, the pads under its knuckles; each finger in one piece from GAP off it
    ks = {f: between(q[0], WRIST, .16) for f, (q, _r) in PRINT_JOINTS.items()}
    palm = round_these([(at(between(WRIST, ks["middle"], .20)), .34 * PRINT), (at(between(ks["thumb"], WRIST, .15)), .30 * PRINT)]
                       + [(at(ks[f]), .27 * PRINT) for f in ("index", "middle", "ring")])
    slab("RM square print palm", col, "walnut", palm, low, PRINT_TOP, .003)
    for f, (q, r) in PRINT_JOINTS.items():
        q = [at(p) for p in q]
        r *= PRINT
        line = [between(a, b, j / 40) for a, b in zip(q, q[1:]) for j in range(40)]
        first = next(j for j, p in enumerate(line) if all(off(z, palm) >= r + GAP for z in line[j:j + 8]))
        rest = [line[first]] + q[first // 40 + 1:]
        if math.dist(rest[0], rest[1]) < .3 * r:
            del rest[1]
        slab("RM square print " + f, col, "walnut", sausage(rest, [r] * (len(rest) - 1) + [r * .9]), low, PRINT_TOP, .003)
    # one mesh of three materials: it is drawn eight times
    parts = list(col.objects)
    with bpy.context.temp_override(active_object=parts[0], object=parts[0], selected_objects=parts, selected_editable_objects=parts):
        bpy.ops.object.join()
    parts[0].name = parts[0].data.name = "RM square"
    return col


def stills():
    """From above, from a pawn's eyes and close, let into the board's own squares."""
    sc, cam = k.still_setup(1100, 800, 50)
    k.neutral_light(sc)
    k.preview_materials()
    board = bpy.data.collections.new("RM square stills board")
    sc.collection.children.link(board)
    for a in range(-3, 4):
        for b in range(-3, 4):
            w._box("RM still board", board, "marble" if (a + b) % 2 == 0 else "walnut", (1.10, 1.10, .075), (a * 1.12 + .3, b * 1.12 + .2, -.0125), bev=.012)
    out = os.path.join(HERE, "stills", "z5_square")
    os.makedirs(out, exist_ok=True)
    for name, yaw, pitch, dist in (("above", 0, 89, 4.2), ("pawn", 12, 24, 4.4), ("near", 35, 38, 2.6)):
        k.aim(cam, (0, 0, 0), yaw, pitch, dist)
        sc.render.filepath = os.path.join(out, name + ".png")
        bpy.ops.render.render(write_still=True)
        print("[square] still", sc.render.filepath)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = build()
    print("[square] %d parts, %d triangles" % (len(col.objects), k.tris(col.objects)))
    if "export" in args:
        print("[square]", k.export(COL, "RM_Z5_Square", "Z5", lod=False))
    if "stills" in args:
        stills()
