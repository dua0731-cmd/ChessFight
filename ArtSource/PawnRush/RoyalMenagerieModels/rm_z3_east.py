"""Royal menagerie zone 3, the east side: the kangaroos' ha-ha and the giraffes' pen (R1121 step 6, 12-21, the user
asleep: "동물 애니메이션 넣기전까지 다 진행해주고 시트랑 비교해가면서 계속 다듬어 유니티에는 넣지 말고"). Sheets RM_A02 (tier walls,
the ha-ha), RM_A06 (the lattice trough), RM_A01 (white bars with gold balls), RM_A04 (hay).

    blender -b --factory-startup --python rm_z3_east.py -- [stills] [export]

Models, all in the section's frame (not exported to Unity yet - the user's word):
  RM_Z3_Tiers  - the east tier (4.4), the north-east tier (8.8, a mint band), the giraffes' pen floor (3.2, straw on top)
                 and the hay store on the east tier (stacked bales, straw on top): rings rebuilt smooth (rm_rings), covering
                 "RM east tier", "RM north-east tier", "RM giraffe pen's floor", "RM hay store" and their "top"s.
  RM_Z3_Haha   - the ha-ha's floor between the two tiers: sand with tufts of grass along the walls (no graybox piece: it
                 lies on the cage floor; its kill volume stays).
  RM_Z3_Pens   - the camel's and the komodo's pen bars: white iron bars, a gold-balled post at every graybox bar; covers
                 "RM camel pen bars (bars)", "RM komodo pen bars (bars)", "RM komodo pen's north bars (bars)".
  RM_Z3_Props  - the giraffes' two lattice troughs with greens (sheet A06) and the ha-ha's sign post; covers "RM giraffe's
                 trough", "RM giraffe's hay", "RM ha-ha's sign post".
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bmesh, bpy                       # noqa: E402
from mathutils import Matrix, Vector, noise    # noqa: E402
import rm_kit as k                      # noqa: E402
import rm_t0_winch as w                 # noqa: E402
import rm_z1_tigers as z1               # noqa: E402
import rm_rings as rr                   # noqa: E402

HAHA_B0, HAHA_B1 = 52.0, 62.0
PEN_B0, PEN_B1, PEN_FLOOR = 28.0, 41.0, 3.2
HAY_B0, HAY_B1 = 96.0, 142.0


def _nodes(name):
    return [n for n in k.dump()["nodes"] if n["name"] == name]


# ------------------------------------------------------------------ tiers

def bales(col, b0, b1, y0, y1, r=rr.TIER_R0):
    """The hay store's pit face: bales stacked in running bond, two twine bands round each (sheet A04's straw)."""
    parts = []
    rows = 3
    h = (y1 - y0) / rows
    arc = math.radians(b1 - b0) * r
    n = max(1, int(round(arc / 1.5)))
    step = (b1 - b0) / n
    for row in range(rows):
        z0, z1_ = y0 + row * h + .01, y0 + (row + 1) * h - .01
        shift = .5 * step if row % 2 else 0
        edges = [b0] + [b0 + shift + step * i for i in range(1, n + (1 if row % 2 else 0)) if b0 < b0 + shift + step * i < b1] + [b1]
        for a0, a1 in zip(edges, edges[1:]):
            parts.append(rr.block("RM hay bale", col, "hay", a0 + .02, a1 - .02, r - rr.PROUD - .1, r + .55, z0, z1_, seg=1.0, bev=.13))
            for f in (.27, .73):
                bb = a0 + (a1 - a0) * f
                band = [rr.P(bb, r - rr.PROUD - .115, z0 + .02), rr.P(bb, r - rr.PROUD - .115, z1_ - .02)]
                parts.append(z1._tube("RM hay bale twine", col, "rope", band, .016, 5))
    parts.append(rr.block("RM hay store top", col, "hay", b0, b1, r - rr.PROUD - .05, rr.TIER_R1 + rr.PROUD, y1 - .1, y1 + .03, seg=2.0, bev=.05))
    parts.append(rr.block("RM hay store back", col, "hay", b0, b1, rr.TIER_R1, rr.TIER_R1 + rr.PROUD, y0, y1, seg=3.0, bev=.01))
    for b, d in ((b0, -.08), (b1, .08)):
        parts.append(rr.block("RM hay store end", col, "hay", b, b + d, r - rr.PROUD - .1, rr.TIER_R1 + rr.PROUD, y0, y1, seg=1.0, bev=.03))
    return parts


def tiers(col):
    parts = []
    parts += rr.tier_face(col, HAHA_B1, 142.0, 0.0, rr.L1, ends=(True, False))           # the east tier (the camel pen's bars at 142)
    parts += rr.tier_face(col, PEN_B1, HAHA_B0, 0.0, rr.L2, band=.62, ends=(True, True))  # the north-east tier
    parts += rr.tier_face(col, PEN_B0, PEN_B1, 0.0, PEN_FLOOR, top_slot="hay", ends=(False, False))
    parts += bales(col, HAY_B0, HAY_B1, rr.L1, rr.L1 + 2.8)
    return parts


# ------------------------------------------------------------------ the ha-ha

def tuft(col, at, size, rnd, name="RM grass tuft"):
    """A tuft of grass (sheet A07): tapered blades fanning out of a point."""
    parts = []
    n = rnd.randint(9, 14)
    for i in range(n):
        ang = 2 * math.pi * i / n + rnd.uniform(-.3, .3)
        lean = rnd.uniform(.25, .7)
        ln = size * rnd.uniform(.6, 1.0)
        d = Vector((math.cos(ang) * lean, math.sin(ang) * lean, 1)).normalized()
        pts = [at + Vector((math.cos(ang), math.sin(ang), 0)) * .02]
        for s in range(1, 5):
            t = s / 4
            pts.append(pts[0] + d * ln * t + Vector((math.cos(ang), math.sin(ang), 0)) * ln * .35 * t * t - Vector((0, 0, ln * .25 * t * t)))
        parts.append(z1._tube(name, col, "grass", pts, .022 * size / .4, 4, taper=lambda t: 1 - .9 * t))
    return parts


def haha(col):
    parts = []
    parts.append(rr.block("RM ha-ha sand", col, "sand", HAHA_B0, HAHA_B1, rr.TIER_R0 - .2, rr.TIER_R1, -.02, .04, seg=1.0, bev=.02))
    # the far side a grass bank rising to the bars (sheet A02's ha-ha: sand floor, a grassy slope)
    bm = bmesh.new()
    nb, nr = 10, 8
    rows = []
    for i in range(nb + 1):
        b = HAHA_B0 + .05 + (HAHA_B1 - HAHA_B0 - .1) * i / nb
        row = []
        for j in range(nr + 1):
            t = j / nr
            r = 48.0 + (rr.TIER_R1 - 48.0) * t
            row.append(bm.verts.new(rr.P(b, r, .02 + 2.2 * (3 * t * t - 2 * t ** 3))))
        rows.append(row)
    for i in range(nb):
        for j in range(nr):
            bm.faces.new((rows[i][j], rows[i + 1][j], rows[i + 1][j + 1], rows[i][j + 1])).smooth = True
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=-.05)
    bank = k.new_object("RM ha-ha grass bank", bm, col, ("grass",))
    bpy.context.view_layer.update()
    k.surface_uvs(bank)
    parts.append(bank)
    rnd = random.Random(11)
    for i in range(16):
        side = i % 2
        b = (HAHA_B0 + .6) if side == 0 else (HAHA_B1 - .6)
        r = rnd.uniform(rr.TIER_R0 + 1.2, 47.5)
        parts += tuft(col, rr.P(b + rnd.uniform(-.3, .3) * (1 if side == 0 else -1), r, .03), rnd.uniform(.3, .5), rnd)
    for i in range(4):
        b = rnd.uniform(HAHA_B0 + 2, HAHA_B1 - 2)
        r = rnd.uniform(rr.TIER_R0 + 3, 47)
        parts += tuft(col, rr.P(b, r, .03), rnd.uniform(.25, .35), rnd)
    # a few pebbles (sheet A05's sand corner)
    for i in range(10):
        b = rnd.uniform(HAHA_B0 + .8, HAHA_B1 - .8)
        r = rnd.uniform(rr.TIER_R0 + 1, 47.5)
        s = rnd.uniform(.08, .2)
        ob = w._ball("RM ha-ha pebble", col, "stone", rr.P(b, r, .03), s, 10)
        ob.scale = (1.3, 1.0, .55)
        ob.rotation_euler = (0, 0, rnd.uniform(0, 3))
        parts.append(ob)
    return parts


# ------------------------------------------------------------------ pen bars

def pen_bars(col, prefix):
    """The pens' bars as sheet A01's rail made tall: a candy-striped post on a cream base with a gold ball at every
    second graybox bar, thick cream rails at the foot, the middle and the top, cream bars between them every 0.27 m."""
    parts = []
    for bars in z1._by_parent(prefix + " bar"):
        pts = []
        for n in bars:
            m = k.blender_matrix(n)
            c = m.to_translation()
            hgt = (m.to_3x3() @ Vector((0, 0, 1))).length
            pts.append((Vector((c.x, c.y, c.z - hgt / 2)), hgt))
        for z in (.16, None, -.12):
            line = [p + Vector((0, 0, (h * .52) if z is None else (z if z > 0 else h + z))) for p, h in pts]
            parts.append(z1._tube(prefix + " rail", col, "marble", line, .055, 10))
        for (p, h), (q, _) in zip(pts, pts[1:]):
            n = max(1, int(round((q - p).length / .27)))
            for j in range(1, n):
                f = p.lerp(q, j / n)
                parts.append(w._rod(prefix + " bar", col, "marble", f + Vector((0, 0, .16)), f + Vector((0, 0, h - .12)), .03, 8))
        for i, (p, h) in enumerate(pts):
            if i % 2 and i != len(pts) - 1:
                continue
            parts += z1.candy_post(col, p, h + .12, r=.11, base_r=.18, ball_r=.12, name=prefix + " post")
    return parts


def pens(col):
    parts = []
    for prefix in ("RM camel pen bars", "RM komodo pen bars", "RM komodo pen's north bars"):
        parts += pen_bars(col, prefix)
    return parts


# ------------------------------------------------------------------ props

def lattice_trough(col, n, greens=True):
    """A honey-wood lattice trough (sheet A06's planter): legs, rails, X slats on the sides, greens heaped in it; in the
    frame of the graybox box n (its size: Unity x across, y up, z along)."""
    m = k.blender_matrix(n)
    c = m.to_translation()
    R3 = m.to_3x3()
    X = (R3 @ Vector((1, 0, 0)))
    Y = (R3 @ Vector((0, 1, 0)))      # Unity local z
    sx, sy, sz = X.length, Y.length, (R3 @ Vector((0, 0, 1))).length
    X, Y = X.normalized(), Y.normalized()
    Z = Vector((0, 0, 1))
    base = c - Z * (sz / 2)

    def P(x, y, z):
        return base + X * x + Y * y + Z * z

    parts = []
    hx, hy, top = sx / 2, sy / 2, sz + .12
    B = lambda nm, a, b, t: parts.append(w._beam(nm, col, "wood", a, b, t, .015))  # noqa: E731
    for x in (-hx, hx):
        for y in (-hy, hy):
            B("RM trough leg", P(x * .92, y * .96, 0), P(x * .92, y * .96, top), .1)
    for z in (.12, top - .05):
        for x in (-hx, hx):
            B("RM trough rail", P(x * .92, -hy - .04, z), P(x * .92, hy + .04, z), .08)
        for y in (-hy, hy):
            B("RM trough rail", P(-hx - .04, y * .96, z), P(hx + .04, y * .96, z), .08)
    parts.append(w._board("RM trough floor", col, "wood", P(0, -hy, .2), P(0, hy, .2), sx * .9, .05, Z, .01))
    # a rounded rim on top (sheet A06), a dense lattice (two crossing slats a bay, four bays a side)
    rim = [P(-hx - .05, -hy - .05, top + .02), P(hx + .05, -hy - .05, top + .02), P(hx + .05, hy + .05, top + .02),
           P(-hx - .05, hy + .05, top + .02), P(-hx - .05, -hy - .05, top + .02)]
    for a, b in zip(rim, rim[1:]):
        parts.append(w._beam("RM trough rim", col, "wood", a, b, .12, .045))
    for x in (-hx, hx):
        bays = 4
        for i in range(bays):
            y0 = -hy * .94 + (2 * hy * .94) * i / bays + .03
            y1 = -hy * .94 + (2 * hy * .94) * (i + 1) / bays - .03
            for a, b in ((y0, y1), (y1, y0)):
                parts.append(w._board("RM trough slat", col, "wood", P(x * .97, a, .2), P(x * .97, b, top - .1), .07, .035, X, .012))
        parts.append(w._box("RM trough panel", col, "walnut", (.02, 2 * hy * .94, top - .3), P(x * .9, 0, .18 + (top - .3) / 2), _rot_of(X, Y), .0))
    for y in (-hy, hy):
        for a, b in ((-hx * .85, hx * .85), (hx * .85, -hx * .85)):
            parts.append(w._board("RM trough slat", col, "wood", P(a, y * .985, .2), P(b, y * .985, top - .1), .07, .035, Y, .012))
        parts.append(w._box("RM trough panel", col, "walnut", (2 * hx * .9, .02, top - .3), P(0, y * .93, .18 + (top - .3) / 2), _rot_of(X, Y), .0))
    # the soil (12-21, the user: "꽃 밑에 흙이 텍스쳐만 이어붙이는 느낌 현실감을 살려"): a heaped, lumpy bed of earth inside
    # the rim, higher in the middle, with clods and a few pebbles on it - not a flat textured board
    rnd_s = random.Random(int(abs(c.x) * 13))
    ex, ey = hx * .86, hy * .92
    nx, ny = max(6, int(2 * ex / .1)), max(8, int(2 * ey / .1))
    seed = Vector((rnd_s.uniform(0, 50), rnd_s.uniform(0, 50), 0))
    bm = bmesh.new()
    rows = []
    for i in range(nx + 1):
        row = []
        for j in range(ny + 1):
            u, v = -1 + 2 * i / nx, -1 + 2 * j / ny
            edge = min(1.0, (1 - abs(u)) * 5) * min(1.0, (1 - abs(v)) * 5)
            q = Vector((u * ex * 2, v * ey * 2, 0))
            h = .09 * edge * (1 - .4 * u * u - .2 * v * v) + .025 * edge * noise.noise(q * 2.5 + seed) + .01 * noise.noise(q * 10 + seed)
            row.append(bm.verts.new(P(u * ex, v * ey, top - .2 + h)))
        rows.append(row)
    for i in range(nx):
        for j in range(ny):
            bm.faces.new((rows[i][j], rows[i + 1][j], rows[i + 1][j + 1], rows[i][j + 1])).smooth = True
    soil = k.new_object("RM trough soil", bm, col, ("soil",))
    bpy.context.view_layer.update()
    k.surface_uvs(soil)
    parts.append(soil)
    for i in range(int(4 * ex * ey * 22)):
        q = P(rnd_s.uniform(-ex * .9, ex * .9), rnd_s.uniform(-ey * .9, ey * .9), top - .13 + rnd_s.uniform(0, .03))
        big = rnd_s.random() < .25
        parts.append(w._ball("RM trough clod", col, "stone" if big else rnd_s.choice(("soil", "walnut")), q,
                             rnd_s.uniform(.025, .045) if big else rnd_s.uniform(.012, .028), 6))
    if greens:
        rnd = random.Random(int(abs(c.x) * 10))
        n_pl = max(4, int(sy / .3))
        for i in range(n_pl):
            for j in (-1, 1):
                pb = P(j * hx * .4 + rnd.uniform(-.06, .06), -hy * .85 + (2 * hy * .85) * (i + .5) / n_pl, top - .12)
                parts += plant(col, pb, rnd)
    return parts


def leaf(col, base, d, ln, rnd):
    """A leaf (sheet A06's greens), 12-21 made real (the user: "현실감을 살려"): an egg-shaped blade, widest a third of the
    way up, with a pointed tip and a little round at the stalk, folded along its midrib (a V), its halves arching down
    to the edges, the whole bending down toward the tip and twisting a little. Plain glossy leaf green
    (`leaf`), no painted noise."""
    d = d.normalized()
    side = d.cross(Vector((0, 0, 1)))
    side = side.normalized() if side.length > 1e-4 else Vector((1, 0, 0))
    up = side.cross(d).normalized()
    twist = rnd.uniform(-.35, .35)
    fold = rnd.uniform(.16, .26)
    droop = rnd.uniform(.18, .32)
    bm = bmesh.new()
    nu, nv = 8, 5
    grid = []
    for i in range(nu + 1):
        t = i / nu
        wdt = ln * .44 * (math.sin(math.pi * t ** .85) ** .75) * (1 - .1 * t)     # broad and round (sheet A06), the tip pointed
        a = twist * t
        sd = side * math.cos(a) + up * math.sin(a)
        uu = up * math.cos(a) - side * math.sin(a)
        row = []
        for j in range(nv + 1):
            s_ = (j / nv) * 2 - 1
            lift = fold * ln * abs(s_) * (1 - .6 * abs(s_)) - .05 * ln * s_ * s_      # V along the midrib, edges arching down
            row.append(bm.verts.new(base + d * (t * ln) + sd * (s_ * wdt) + uu * (lift - droop * ln * t * t)))
        grid.append(row)
    for i in range(nu):
        for j in range(nv):
            bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1])).smooth = True
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=.008)
    return w._obj("RM trough leaf", bm, col, ("leaf",), (0, 0, 0), .0)


def plant(col, base, rnd):
    """A clump of leaves on curving green stems out of the trough's soil (12-21: leaves of different sizes and heights,
    the stems the leaves' green, bending outward, the young leaves in the middle more upright)."""
    parts = []
    n = rnd.randint(9, 12)
    for i in range(n):
        ang = 2 * math.pi * i / n + rnd.uniform(-.45, .45)
        inner = rnd.random() < .3
        h = rnd.uniform(.16, .3) if inner else rnd.uniform(.08, .2)
        out = rnd.uniform(.03, .06) if inner else rnd.uniform(.08, .16)
        dirn = Vector((math.cos(ang), math.sin(ang), 0))
        tip = base + dirn * out + Vector((0, 0, h))
        mid = base + dirn * out * .25 + Vector((0, 0, h * .65))
        parts.append(z1._tube("RM trough stem", col, "leaf", [base, mid, tip], .011, 5, taper=lambda t: 1 - .35 * t))
        d = dirn * (rnd.uniform(.35, .6) if inner else rnd.uniform(.7, 1.0)) + Vector((0, 0, rnd.uniform(.5, .9) if inner else rnd.uniform(.15, .45)))
        parts.append(leaf(col, tip, d, rnd.uniform(.18, .24) if inner else rnd.uniform(.24, .33), rnd))
    return parts


def _rot_of(X, Y):
    return Matrix((X, Y, X.cross(Y))).transposed()


def sign_post(col):
    n = _nodes("RM ha-ha's sign post")[0]
    m = k.blender_matrix(n)
    c = m.to_translation()
    h = (m.to_3x3() @ Vector((0, 0, 1))).length
    foot = c - Vector((0, 0, h / 2))
    parts = [w._rod("RM sign post", col, "wood", foot, foot + Vector((0, 0, h + .15)), .07, 12),
             w._ball("RM sign post ball", col, "gold", foot + Vector((0, 0, h + .25)), .1, 14)]
    # the board faces the pit (toward the middle)
    out = Vector((c.x, c.y - rr.CZ, 0)).normalized()
    side = Vector((0, 0, 1)).cross(out)
    rot = _rot_of(side, out)
    parts.append(w._box("RM sign board", col, "marble", (.9, .05, .5), foot + Vector((0, 0, h - .25)) - out * .09, rot, .02))
    parts.append(w._box("RM sign frame", col, "gold", (.98, .03, .58), foot + Vector((0, 0, h - .25)) - out * .07, rot, .015))
    return parts


def props(col):
    parts = []
    for n in _nodes("RM giraffe's trough"):
        parts += lattice_trough(col, n)
    parts += sign_post(col)
    return parts


# ------------------------------------------------------------------ build, stills, export

KEYS = ("tiers", "haha", "pens", "props")
MODELS = (("tiers", "RM_Z3_Tiers"), ("haha", "RM_Z3_Haha"), ("pens", "RM_Z3_Pens"), ("props", "RM_Z3_Props"))


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cols = {}
    for key in KEYS:
        cols[key] = bpy.data.collections.new("RM z3 " + key)
        bpy.context.scene.collection.children.link(cols[key])
    tiers(cols["tiers"])
    haha(cols["haha"])
    pens(cols["pens"])
    props(cols["props"])
    bpy.context.view_layer.update()
    for key, c in cols.items():
        k.join([o for o in c.all_objects if o.type == "MESH"], "RM z3 " + key)
    for key, c in cols.items():
        print("RM_Z3 tris", key, k.tris(c.all_objects), "objects", len(c.all_objects))
    return cols


def _cam(cam, target, frm):
    cam.location = Vector(frm)
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()


def stills(cols):
    k.preview_materials()
    out = os.path.join(HERE, "stills", "z3")
    os.makedirs(out, exist_ok=True)
    a02, a06, a01, a04 = (k.sheet(s) for s in ("A02", "A06", "A01", "A04"))
    trough = k.blender_matrix(_nodes("RM giraffe's trough")[0]).to_translation()
    jobs = (
        # name, sheet, crop, collections shown, target, camera
        ("tiers", a02, (1320, 245, 1505, 700), ("tiers",), rr.P(46, rr.TIER_R0, 4.5), rr.P(44, 22, 6.0)),
        ("east_tier", a02, (270, 480, 455, 700), ("tiers", "haha"), rr.P(70, rr.TIER_R0, 2.5), rr.P(64, 26, 4.5)),
        ("hay_store", a04, (900, 470, 1095, 620), ("tiers",), rr.P(112, rr.TIER_R0, 5.5), rr.P(110, 27, 6.5)),
        ("haha", a02, (995, 535, 1300, 700), ("tiers", "haha"), rr.P(57, 44, .5), rr.P(57, 30, 7.5)),
        ("pens", a01, (1185, 600, 1505, 765), ("pens",), rr.P(150, rr.TIER_R0, 1.7), rr.P(147, 31.5, 1.9)),
        ("trough", a06, (1040, 460, 1335, 620), ("props",), trough + Vector((0, 0, .3)), trough + Vector((-3.0, -1.2, 1.3))),
    )
    for name, sheet, box, shown, target, frm in jobs:
        sc, cam = k.still_setup(900, 760, lens=40)
        k.neutral_light(sc)
        for c in bpy.data.collections:
            c.hide_render = not any(c.name == "RM z3 " + s for s in shown)
        _cam(cam, target, frm)
        ref = k.crop(sheet, box, os.path.join(out, "_ref_%s.png" % name))
        tmp = os.path.join(out, "_tmp.png")
        sc.render.filepath = tmp
        bpy.ops.render.render(write_still=True)
        k.compare(ref, tmp, os.path.join(out, "%s_compare.png" % name))
        os.remove(tmp)
    for c in bpy.data.collections:
        c.hide_render = False
    print("STILLS", out)


def export(cols):
    for key, model in MODELS:
        print("RM_EXPORT", k.export(cols[key].name, model, "Z3", None, lod=False))


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    cols = build()
    if "stills" in args:
        stills(cols)
    if "export" in args:
        export(cols)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rm_z3_east.blend"))
