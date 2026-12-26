"""Royal ice pond, zone Z4 (R1120 step 6, 2026-12-21): the Christmas market laid round the bowl - the snowy festival
ground outside the snow slopes' top (r 55, 10.4 m) and every confirmed part of ip_z4_market.py placed on it, a picture
with no colliders.

    blender -b --factory-startup --python ip_z4_layout.py -- [stills] [export]

Layout (builder: x east, y up, z north; Blender (x, y, z) = builder (x, z, y); the pond's centre C = (0, 64)):
  * the ground: a snow sheet from r 54.9 (a lip over the slopes' top) out to r 100, 10.4 m with soft drifts, cut to the
    section (z 0.5 .. 131.5), round the entry's cut (|x| < 18.5, z < 26) and the north yard (x -8.5 .. 24.5, z > 104.5).
  * the near row (r 58): lamps and candy-cane pillars in turn, small props (snowmen, gift piles, benches, fences) between.
  * the stall row (r 64): the stalls, gingerbread shops, cocoa carts, sleighs and three big Christmas trees, facing the pond.
  * the fir wood (r 71 .. 100): firs of 0.55 .. 1.0 scale.
Nothing on the bank or the slopes, nothing in the way's places: the entry's cut, the north yard and tower, the festival
slide's wedge (angles about 100 .. 120 to r 75) and the west windmill (170 .. 190 to r 62). Every part is one shared mesh
(its FBX from ip_z4_market.py export); `export` writes Resources/RoyalIcePond/Models/Z4/ip_z4_ground.fbx and the placements
Resources/RoyalIcePond/Models/Z4/ip_z4_layout.txt ("<part> <x> <y> <z> <yaw deg> <scale>", builder frame) that
RoyalIcePondDressing.Z4.cs reads.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ip_kit as k   # noqa: E402
import ip_parts as p   # noqa: E402
import ip_z4_market as m   # noqa: E402
import bpy, bmesh   # noqa: E402
from mathutils import Vector, noise   # noqa: E402

COL = "ip z4"
OUT = os.path.join(HERE, "stills", "z4", "layout")
MODELS = os.path.join(k.ROOT, "Assets", "Resources", "RoyalIcePond", "Models")
LAYOUT_TXT = os.path.join(MODELS, "Z4", "ip_z4_layout.txt")
C = (0.0, 64.0)
GROUND_Y = 10.4
R_IN, R_OUT = 54.9, 100.0

# the other zones' models, for the pictures only (each in the builder's frame)
CONTEXT = ["Bank/ip_bank", "Entry/ip_entry", "Entry/ip_yard", "Sled/ip_sled", "Ice/ip_ice", "Z2/ip_z2_pavilion",
           "Z2/ip_z2_windmill", "Z2/ip_z2_jetty", "Z2/ip_z2_mast", "Z2/ip_z2_carousel_base", "Z3/ip_z3_tower",
           "Z3/ip_z3_icehouse", "Z3/ip_z3_bridge", "Z3/ip_z3_yard"]

# footprint radius of each part (m), for keeping them apart and off the keep-clear places
FOOT = {"stall_berry": 1.8, "stall_mint": 1.8, "gingerbread": 1.6, "cocoa_cart": 1.2, "sleigh": 1.4, "xmas_tree": 2.4,
        "lamp": .5, "candy_cane": .5, "snowman": .8, "gift_pile": .8, "bench": 1.1, "fence": 1.2, "fir": 2.6}


def polar(r, a_deg):
    a = math.radians(a_deg)
    return C[0] + r * math.cos(a), C[1] + r * math.sin(a)


def angle_of(x, z):
    return math.degrees(math.atan2(z - C[1], x - C[0])) % 360.0


# Z1's stone retaining walls (12-21) where slopes of two heights meet: along 8 degrees from r 43.25 and along the ice
# house's two sides VA0 / VA1 from r 49.6, out to r 62.6 (a gold-ball pier to 63.4). The east bank's low 26-degree
# slope lies between 8 degrees and VA0 and from VA1 north to the yard's east wall; each wall stands on the high side.
VA0, VA1 = 33.03, 54.97
WALL_LINES = ((8.0, 43.25, 62.6), (VA0, 49.6, 62.6), (VA1, 49.6, 62.6))


def _seg_dist(x, z, a_deg, r0, r1):
    ux, uz = math.cos(math.radians(a_deg)), math.sin(math.radians(a_deg))
    t = max(r0, min(r1, (x - C[0]) * ux + (z - C[1]) * uz))
    return math.hypot(x - (C[0] + t * ux), z - (C[1] + t * uz))


def wall_dist(x, z):
    return min(_seg_dist(x, z, a, r0, r1) for (a, r0, r1) in WALL_LINES)


def east_side(a):
    """1 where the east bank's low slope carries on (8 .. VA0, VA1 .. the north yard's east wall), else 0: cut sharp on
    the wall lines (the walls hide the step)."""
    return 1.0 if (8.0 <= a <= VA0 or VA1 <= a <= 90.0) else 0.0


def free(x, z, rad):
    """Is a part of footprint `rad` at builder (x, z) clear of the way's places and inside the section?"""
    r = math.hypot(x - C[0], z - C[1])
    a = angle_of(x, z)
    if r - rad < 56.0 or z - rad < 1.0 or z + rad > 131.0:
        return False
    if on_east_slope(a) and r - rad < 62.5:                          # the east slope's foot: no flat ground yet
        return False
    if wall_dist(x, z) < 1.5 + rad:                                  # Z1's retaining walls and their piers
        return False
    if abs(x) < 18.5 + 2.0 + rad and z < 26.0 + 2.0 + rad:          # the entry's cut
        return False
    if -8.5 - 2.0 - rad < x < 24.5 + 2.0 + rad and z > 104.5 - 2.0 - rad:   # the north yard and the tower
        return False
    if 98.0 < a < 122.0 and r < 76.0:                               # the festival slide's wedge
        return False
    if 168.0 < a < 192.0 and r < 63.0:                              # the west windmill
        return False
    return True


# ------------------------------------------------------------------ the ground


def _smooth(e0, e1, v):
    t = max(0.0, min(1.0, (v - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


def _rect_dist(x, z, x0, x1, z0, z1):
    dx = max(x0 - x, 0.0, x - x1)
    dz = max(z0 - z, 0.0, z - z1)
    return math.hypot(dx, dz)


def height(x, z, w=None):
    """The festival ground's height (builder y): 10.4 at the slopes' top, then rising outward like a bowl's rim (about
    2.3 m at r 64, 7 m at r 80, 12 m at r 100) so the market and the wood show over the slopes' top from the ice; flat
    10.4 again near the entry's cut, the north yard and the section's two ends (their walls stand to 10.4)."""
    r = math.hypot(x - C[0], z - C[1])
    u = max(0.0, r - 57.0)
    rise = (.34 * u - .0016 * u * u) * _smooth(57.0, 61.0, r)
    d = min(_rect_dist(x, z, -18.6, 18.6, -50.0, 26.2), _rect_dist(x, z, -8.6, 24.6, 104.4, 300.0), z - .5, 131.5 - z,
            wall_dist(x, z))
    rise *= _smooth(4.0, 22.0, d)
    q = Vector((x * .06, z * .06, 0))
    drift = _smooth(56.5, 64.5, r) * (.25 + .35 * noise.noise(q) + .12 * noise.noise(q * 3.1))
    y = GROUND_Y + rise + drift
    # Behind the east bank's stone strip the builder's snow slope runs only from r 50 and tops out at 7 m: there the
    # ground carries the same 26-degree slope on up to the north yard's east wall (Z1 12-21: cut sharp on the retaining
    # walls' lines, where rise is 0 within 4 m, so the low slope meets the flat at r 62.5, by the walls' end piers).
    a = angle_of(x, z)
    if w is None:
        w = east_side(a)
    if w > 0:
        east = 4.35 + (r - 50.0) * math.tan(math.radians(26.0)) - .05
        y = min(y, east)
    return y


def inner_dip(r, a, w):
    """How far the ground's inner edge goes down. West (101 .. 245), south-east (295 .. 368) and behind the ice house
    (VA0 .. VA1) it slips 0.3 m under Z1's round drift on the slopes' top (r <= 57, 10.2 at its foot), back to 0 by
    r 57.4; on the east bank's slope 0.2 under r 55.5 (the builder's slope ends at 55.3); elsewhere the old 0.15 / 0.05
    under the bank's edge."""
    if w > 0:
        return .2 if r < 55.5 else 0.0
    if 101.0 <= a <= 245.0 or a >= 295.0 or a <= 8.0 or VA0 <= a <= VA1:
        return .3 * (1.0 - _smooth(56.4, 57.4, r))
    return (.15 if r < 55.0 else 0.0) + (.05 if r < 55.5 else 0.0)


def on_east_slope(a):
    return 6.0 < a < 35.0 or 53.0 < a < 64.0


def ground():
    """The festival ground: a polar sheet r 54.9 .. 100 (rings finer near the slopes' top), 10.4 m, drifts rising
    softly outward; its inner edge dips 0.15 m to lie over the slopes' top. Cut by booleans to the section's band and
    round the entry's cut and the north yard."""
    bm = bmesh.new()
    rings = [54.9, 55.3, 55.8, 56.4, 56.9, 57.4, 58.2, 59, 60.5, 61.5, 62.5, 63.4, 64.5, 66, 68.5, 71, 74, 77, 80.5,
             84.5, 89, 94, 100]
    # columns: 288 even angles, plus each retaining wall's line twice (the low side's height and the high side's), so
    # the step stands exactly on the wall's low face instead of ramping across a 1.25-degree strip
    # (at 8 and VA1 the low, east side lies at the larger angle, at VA0 at the smaller: each pair in angle order)
    cols = [(360.0 * j / 288, None) for j in range(288)]
    for a in (8.0, VA0, VA1):
        cols += [(a, 1.0), (a, 0.0)] if a == VA0 else [(a, 0.0), (a, 1.0)]
    cols.sort(key=lambda c: c[0])           # stable: each pair keeps its order
    fixed = cols
    n = len(fixed)
    grid = []
    for r in rings:
        row = []
        for a, w in fixed:
            x, z = polar(r, a)
            ww = east_side(a) if w is None else w
            y = height(x, z, ww) - inner_dip(r, a, ww)
            row.append(bm.verts.new((x, z, y)))
        grid.append(row)
    for i in range(len(rings) - 1):
        for j in range(n):
            # counter-clockwise seen from above: the faces look up, so SOLIDIFY's offset -1 adds the metre below
            f = bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][(j + 1) % n], grid[i][(j + 1) % n]))
            f.smooth = True
    # where the two sides of a wall line come out level (past the walls' piers) the pair's strip has no area: merge it
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.001)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=.001)
    ob = k.new_object("ip z4 ground", bm, m.col(), slots=("snow",))
    # thickness, then the cuts (exact booleans against boxes in Blender coordinates)
    sol = ob.modifiers.new("solid", "SOLIDIFY")
    sol.thickness = 1.0
    sol.offset = -1.0
    cutters = []

    def box(name, x0, x1, y0, y1, z0, z1):
        b = bmesh.new()
        bmesh.ops.create_cube(b, size=1.0)
        for v in b.verts:
            v.co = Vector(((x0 + x1) / 2 + v.co.x * (x1 - x0), (y0 + y1) / 2 + v.co.y * (y1 - y0), (z0 + z1) / 2 + v.co.z * (z1 - z0)))
        me = bpy.data.meshes.new(name)
        b.to_mesh(me)
        b.free()
        o = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(o)
        cutters.append(o)
        return o

    for o, op in ((box("cut south", -200, 200, -200, .5, -20, 40), "DIFFERENCE"),
                  (box("cut north", -200, 200, 131.5, 300, -20, 40), "DIFFERENCE"),
                  (box("cut entry", -18.6, 18.6, -10, 26.2, -20, 40), "DIFFERENCE"),
                  (box("cut yard", -8.6, 24.6, 104.4, 300, -20, 40), "DIFFERENCE")):
        bo = ob.modifiers.new(o.name, "BOOLEAN")
        bo.operation = op
        bo.object = o
        bo.solver = "EXACT"
    k.apply_modifiers(ob)
    for o in cutters:
        bpy.data.objects.remove(o, do_unlink=True)
    for poly in ob.data.polygons:          # the cut faces come in with the cutters' (empty) slot
        poly.material_index = 0
    while len(ob.data.materials) > 1:
        ob.data.materials.pop()
    p.world_uvs(ob)
    return ob


# ------------------------------------------------------------------ the placements


def towards_pond(a_deg):
    """Yaw (deg about up) that turns a part's front (-y in Blender) to face the pond from angle a."""
    return a_deg - 90.0


def plan(seed=4):
    """[(part, x, y, z, yaw, scale)] in builder coordinates."""
    rng = random.Random(seed)
    out, taken = [], []

    def put(part, x, z, yaw, sc=1.0):
        rad = FOOT[part] * sc
        y = round(height(x, z) - .05, 3)
        if not free(x, z, rad):
            return False
        for (tx, tz, tr) in taken:
            if math.hypot(x - tx, z - tz) < rad + tr + .4:
                return False
        taken.append((x, z, rad))
        out.append((part, round(x, 3), y, round(z, 3), round(yaw % 360.0, 2), round(sc, 3)))
        return True

    # the stall row, r 64: walked round by arc length, a pattern of stalls and set pieces, big trees as landmarks
    pattern = ["xmas_tree", "stall_mint", "cocoa_cart", "stall_berry", "gingerbread", "stall_mint", "sleigh",
               "stall_berry", "stall_mint", "cocoa_cart", "stall_berry", "gingerbread", "stall_mint", "stall_berry"]
    r2 = 63.0
    a, i = -70.0, 0
    while a < 290.0:
        part = pattern[i % len(pattern)]
        w = FOOT[part] * 2 + 2.2
        da = math.degrees(w / r2)
        x, z = polar(r2 + (2.0 if part == "xmas_tree" else 0.0), a + da / 2)
        if put(part, x, z, towards_pond(a + da / 2) + rng.uniform(-4, 4)):
            i += 1
            a += da
        else:
            a += 1.0
    # the near row, r 58.5: lamps and candy canes in turn every 9 degrees, small props between
    small = ["snowman", "gift_pile", "bench", "fence", "gift_pile", "fence", "snowman", "bench"]
    r1 = 58.3
    j = 0
    for s in range(40):
        a = -68.0 + 9.0 * s
        x, z = polar(r1, a)
        put("lamp" if s % 2 == 0 else "candy_cane", x, z, towards_pond(a))
        am = a + 4.5
        x, z = polar(r1 + rng.uniform(-.3, .8), am)
        if put(small[j % len(small)], x, z, towards_pond(am) + rng.uniform(-12, 12)):
            j += 1
    # the fir wood, r 71 .. 100
    for _ in range(3000):
        r = math.sqrt(rng.uniform(71.0 ** 2, R_OUT ** 2))
        a = rng.uniform(0, 360)
        x, z = polar(r, a)
        sc = rng.uniform(.55, 1.0) if r > 78 else rng.uniform(.55, .75)
        put("fir", x, z, rng.uniform(0, 360), sc)
    # a few firs between the stalls' backs and the wood (r 67 .. 71), small
    for _ in range(400):
        r = rng.uniform(67.5, 71.0)
        a = rng.uniform(0, 360)
        x, z = polar(r, a)
        put("fir", x, z, rng.uniform(0, 360), rng.uniform(.45, .6))
    return out


# ------------------------------------------------------------------ the scene for the pictures


def context():
    """The other zones' FBX, for the pictures (their slots drawn with the kit's materials)."""
    objs = []
    for rel in CONTEXT:
        path = os.path.join(MODELS, rel + ".fbx")
        if not os.path.exists(path):
            continue
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=path)
        new = [o for o in bpy.data.objects if o not in before]
        for o in new:
            if o.type == "MESH":
                for ms in o.material_slots:
                    if ms.material and ms.material.name.startswith("IP"):
                        key = ms.material.name.split(".")[0].replace("IP _ ", "IP | ")
                        try:
                            ms.material = k.slot(key)
                        except KeyError:
                            pass
            objs.append(o)
    # the water and the ice inside the bank (a flat disc), for reading
    bm = bmesh.new()
    bmesh.ops.create_circle(bm, cap_ends=True, segments=96, radius=43.0)
    me = bpy.data.meshes.new("pond")
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new("ip z4 ctx pond", me)
    o.location = (C[0], C[1], -.05)
    mat = bpy.data.materials.new("pond water")
    mat.use_nodes = True
    bs = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bs.inputs["Base Color"].default_value = (.35, .55, .7, 1)
    bs.inputs["Roughness"].default_value = .2
    me.materials.append(mat)
    bpy.context.scene.collection.objects.link(o)
    return objs


# Snow blown against the market's feet (12-21, the user in Z1's chat: "눈 둔덕도 적용 해"; p.drift, Z1's tool): on the
# back (the uphill side) and the clockwise side of each stall and gingerbread house, against the back runner of a sleigh
# and the back wheels of a cocoa cart - one or two faces, as if the wind came round the bowl. Part-local wall feet
# (Blender x, y; front -y): ((x0, y0), (x1, y1), out (x, y), heap at start / end, reach, height).
DRIFT_FEET = {
    "stall_berry": [((-1.5, .93), (1.5, .93), (0, 1), (0, 1), .7, .24), ((1.5, .93), (1.5, -1.19), (1, 0), (1, 0), .7, .24)],
    "stall_mint": [((-1.5, .93), (1.5, .93), (0, 1), (0, 1), .7, .24), ((1.5, .93), (1.5, -1.18), (1, 0), (1, 0), .7, .24)],
    "gingerbread": [((-1.26, 1.0), (1.26, 1.0), (0, 1), (0, 1), .75, .26), ((1.26, 1.0), (1.26, -1.08), (1, 0), (1, 0), .75, .26)],
    "sleigh": [((-1.1, .6), (1.0, .6), (0, 1), (0, 0), .5, .16)],
    "cocoa_cart": [((-.85, .63), (.85, .63), (0, 1), (0, 0), .45, .15)],
}


def drifts(placements):
    """The DRIFT_FEET runs of every placement in world (Blender) coordinates on the festival ground, cut into pieces of at
    most 1 m so each follows height() (the ground rises outward); inner joins stay full (heap 1), so a run reads as one."""
    runs = {}
    for (part, x, y, z, yaw, sc) in placements:
        feet = DRIFT_FEET.get(part)
        if not feet:
            continue
        ca, sa = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))

        def world(lx, ly):
            return x + sc * (lx * ca - ly * sa), z + sc * (lx * sa + ly * ca)

        for (q0, q1, out, heap, reach, h) in feet:
            o = (out[0] * ca - out[1] * sa, out[0] * sa + out[1] * ca)
            L = math.hypot(q1[0] - q0[0], q1[1] - q0[1]) * sc
            n = max(1, math.ceil(L / 1.0))
            for i in range(n):
                t0, t1 = i / n, (i + 1) / n
                a0 = world(q0[0] + (q1[0] - q0[0]) * t0, q0[1] + (q1[1] - q0[1]) * t0)
                a1 = world(q0[0] + (q1[0] - q0[0]) * t1, q0[1] + (q1[1] - q0[1]) * t1)
                hp = (heap[0] if i == 0 else 1.0, heap[1] if i == n - 1 else 1.0)
                runs.setdefault((reach, h), []).append(
                    ((a0[0], a0[1], height(*a0)), (a1[0], a1[1], height(*a1)), o, hp))
    # p.drift lays each drift level out from its wall's line; the festival ground rises outward (up to a third), so the
    # tail of a drift off a stall's back sank into the hill (12-21 Play: hardly any drift showed). Each vertex is lifted
    # by the ground's rise between the wall's line and where it lies.
    bm = bmesh.new()
    for i, ((reach, h), rs) in enumerate(sorted(runs.items())):
        for j, (p0, p1, o, hp) in enumerate(rs):
            n0 = len(bm.verts)
            p.drift_into(bm, p0, p1, o, reach, h, 61 + 31 * i + j, heap=hp, pieces=False)
            bm.verts.ensure_lookup_table()
            a, b = Vector(p0), Vector(p1)
            d = (b - a).xy
            L2 = max(d.length_squared, 1e-9)
            for v in bm.verts[n0:]:
                t = min(1.0, max(0.0, (v.co.xy - a.xy).dot(d) / L2))
                v.co.z += height(v.co.x, v.co.y) - (a.z + (b.z - a.z) * t)
    p._up(bm)
    ob = k.new_object("ip z4 market drifts", bm, p.collection(COL), slots=("snow",))
    ob.data.shade_smooth()
    p.world_uvs(ob)
    return [ob]


def instances(placements, masters):
    made = []
    for (part, x, y, z, yaw, sc) in placements:
        o = bpy.data.objects.new("ip z4 %s" % part, masters[part].data)
        o.location = (x, z, y)
        o.rotation_euler = (0, 0, math.radians(yaw))
        o.scale = (sc,) * 3
        m.col().objects.link(o)
        made.append(o)
    return made


def shots():
    os.makedirs(OUT, exist_ok=True)
    k.preview_materials()
    sc, cam = k.still_setup(1600, 1000, 35)
    k.neutral_light(sc)
    sc.view_settings.exposure = -.35
    sc.camera = cam
    cam.data.clip_end = 1000
    views = {
        # top view (orthographic), the whole section
        "top": None,
        # eye height on the ice (1.7 m), looking out
        "ice_east": ((20, 64, 1.7), (70, 64, 11)),
        "ice_northwest": ((-10, 58, 1.7), (-55, 105, 12)),
        "ice_southwest": ((-12, 70, 1.7), (-55, 30, 12)),
        # the entry yard (6.1 m), looking north-east over the bank
        "entry_yard": ((10, 18, 6.1), (55, 50, 12)),
        # the slide tower's deck (10.5 m), looking west and south-east
        "tower_west": ((-2, 116, 12.5), (-70, 80, 10)),
        "tower_east": ((2, 116, 12.5), (70, 70, 10)),
    }
    for tag, v in views.items():
        if v is None:
            cam.data.type = "ORTHO"
            cam.data.ortho_scale = 230
            cam.location = (0, 64, 200)
            cam.rotation_euler = (0, 0, 0)
            sc.render.resolution_x, sc.render.resolution_y = 1400, 1400
        else:
            cam.data.type = "PERSP"
            cam.data.lens = 24
            sc.render.resolution_x, sc.render.resolution_y = 1600, 900
            eye, tgt = Vector(v[0]), Vector(v[1])
            cam.location = eye
            cam.rotation_euler = (tgt - eye).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(OUT, "layout_%s.png" % tag)
        bpy.ops.render.render(write_still=True)
        print("IP_Z4_SHOT", tag)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    placements = plan()
    counts = {}
    for pl in placements:
        counts[pl[0]] = counts.get(pl[0], 0) + 1
    print("IP_Z4_COUNTS", counts)
    g = ground()
    print("IP_Z4_GROUND", k.tris([g]), "tris")
    dr = drifts(placements)
    print("IP_Z4_DRIFTS", len(dr), "objects", k.tris(dr), "tris")
    if "export" in args:
        os.makedirs(os.path.dirname(LAYOUT_TXT), exist_ok=True)
        with open(LAYOUT_TXT, "w", encoding="utf-8", newline="\n") as f:
            f.write("# part x y z yaw scale (builder frame; ip_z4_layout.py)\n")
            for pl in placements:
                f.write("%s %.3f %.3f %.3f %.2f %.3f\n" % pl)
        print("IP_Z4_LAYOUT", LAYOUT_TXT, len(placements))
        print("IP_Z4_GROUND_FBX", k.export(COL, "ip_z4_ground", "Z4", lod=False))
    if "stills" in args:
        masters = {}
        hide = bpy.data.collections.new("ip z4 masters")
        bpy.context.scene.collection.children.link(hide)
        for part in sorted(counts):
            obs = m.PARTS[part]()
            ob = obs[0] if len(obs) == 1 else m.join(obs, "ip z4 " + part)
            for c in ob.users_collection:
                c.objects.unlink(ob)
            hide.objects.link(ob)
            ob.hide_render = True
            masters[part] = ob
        made = instances(placements, masters)
        total = sum(k.tris([masters[pl[0]]]) for pl in placements)
        print("IP_Z4_TOTAL", total, "tris in", len(made), "placements (+ ground)")
        context()
        shots()


if __name__ == "__main__":
    main()
