# The royal vault's hoard under the chess trap board (user 12-02, a picture looking down the board's shaft at the flat coin
# floor: "여기 금고실 문이 열리고 기물이 빠졌을 때 여기를 완전 금고 덩어리로 만들고 싶은데" -> "금괴·금고 더미로").
# NOT in Unity yet: shown as stills from the board and refined first, like the guard treasure arch.
#
# The shaft: x -6..6, game z BoardZ0..BoardZ1 (179.4..191.4), the floor at game y -9, the board at 9.6. Built at its own
# origin = the shaft floor's middle (game x 0, y -9, z 185.4); Blender x = game x, Blender y = game z - 185.4, Blender z =
# game y + 9. Everything stays inside +-FOOT (the walnut skirting's face is at 5.44) and under PEAK: RoyalVaultRules wants
# nothing flat within ClearBelow (12 m) under a path, the board at 9.6 -> game y -2.4 -> 6.6 here. A fall through the board
# ends in its kill volume (game y 4.6..5.6) long before it, so the hoard is pictures only (no colliders).
#   coins     a bed of gold coins wall to wall, highest in the middle, so no floor shows between the pieces
#   safes     green steel vault safes with gold edges, dials, wheel handles and hinges - big ones half sunk round a middle
#             stack of three, a few tipped over, two standing open with gold bars inside
#   bars      gold bars in brick stacks (layers crosswise), on and between the safes, and tumbled loose over the coins
#   gems      a few rubies, emeralds and sapphires among the bars for colour
#   & "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup --python ArtSource/PawnRush/RoyalVaultModels/rv_board_hoard_model.py
# writes rv_board_hoard.blend next to this file (collection "RVH board hoard").
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix, Euler

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
TEX = os.path.join(ROOT, "Assets", "Art", "RoyalVault", "Textures")
OUT = os.path.join(HERE, "rv_board_hoard.blend")

FOOT = 5.4          # half the hoard's footprint (the shaft is 12 x 12, its skirting 0.56 thick)
PEAK = 6.6          # nothing higher (game y -2.4: ClearBelow under the board)
BAR = (1.0, .48, .3)    # a gold bar (long, wide, high): far bigger than life, chunky, so it reads from the board, 18 m up (user 12-02: "금괴가 더 크고 우람했으면")

rng = random.Random(2026120204)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
col = bpy.data.collections.new("RVH board hoard")
scene.collection.children.link(col)


def image(name):
    own = os.path.join(HERE, "textures", name)
    img = bpy.data.images.load(own if os.path.exists(own) else os.path.join(TEX, name), check_existing=True)
    img.alpha_mode = "CHANNEL_PACKED"
    return img


def material(name, colour=(.8, .8, .8), metallic=0.0, rough=.5, albedo=None, normal=None, scale=1.0, tint=None,
             transmission=0.0, emission=None, emission_strength=0.0, glow=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*colour, 1)
    b.inputs["Metallic"].default_value = metallic
    b.inputs["Roughness"].default_value = rough
    if transmission:
        b.inputs["Transmission Weight"].default_value = transmission
        b.inputs["IOR"].default_value = 1.75
    if emission:
        b.inputs["Emission Color"].default_value = (*emission, 1)
        b.inputs["Emission Strength"].default_value = emission_strength
    if albedo or normal:
        tc = nt.nodes.new("ShaderNodeTexCoord")
        mp = nt.nodes.new("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = (scale, scale, scale)
        nt.links.new(tc.outputs["UV"], mp.inputs["Vector"])
    if albedo:
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = image(albedo)
        nt.links.new(mp.outputs["Vector"], t.inputs["Vector"])
        out = t.outputs["Color"]
        if tint:
            mix = nt.nodes.new("ShaderNodeMix")
            mix.data_type = "RGBA"
            mix.blend_type = "MULTIPLY"
            mix.inputs["Factor"].default_value = 1.0
            nt.links.new(out, mix.inputs["A"])
            mix.inputs["B"].default_value = (*tint, 1)
            out = mix.outputs["Result"]
        nt.links.new(out, b.inputs["Base Color"])
        if glow:
            nt.links.new(t.outputs["Color"], b.inputs["Emission Color"])
            b.inputs["Emission Strength"].default_value = glow
    if normal:
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = image(normal)
        t.image.colorspace_settings.name = "Non-Color"
        nt.links.new(mp.outputs["Vector"], t.inputs["Vector"])
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(t.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], b.inputs["Normal"])
    return m


M = {
    "steel": material("RV | vault_green", metallic=.55, rough=.38, albedo="RV_VaultGreen_Albedo.png",
                      normal="RV_VaultGreen_Normal.png", scale=.5),
    "steel_dark": material("RVH | safe_inside", (.012, .02, .016), metallic=.3, rough=.7),
    "gold": material("RV | gold", metallic=1, rough=.26, albedo="RV_Gold_Albedo.png", normal="RV_Gold_Normal.png"),
    "bar": material("RVH | gold_bar", (.96, .56, .13), metallic=1, rough=.34),   # deep gold: a pale one burns white under the lamps
    "coin": material("RV | gold_coin", (.98, .66, .22), metallic=1, rough=.36),
    "heap": material("RV | coin_floor", metallic=.7, rough=.25, albedo="RV_CoinFloor_Albedo.png",
                     normal="RV_CoinFloor_Normal.png", glow=.35),
    "ruby": material("RV | ruby", (.75, .02, .05), rough=.05, transmission=.6, emission=(.9, .05, .08), emission_strength=.4),
    "emerald": material("RV | emerald", (.02, .6, .2), rough=.05, transmission=.6, emission=(.05, .8, .25), emission_strength=.3),
    "sapphire": material("RVG | sapphire", (.05, .15, .8), rough=.05, transmission=.6, emission=(.1, .2, 1), emission_strength=.3),
}


class Builder:
    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.mats = []
        self.uv = self.bm.loops.layers.uv.new("UVMap")

    def mat(self, key):
        m = M[key]
        if m not in self.mats:
            self.mats.append(m)
        return self.mats.index(m)

    def face(self, pts, key, uvs=None, smooth=False):
        f = self.bm.faces.new([self.bm.verts.new(p) for p in pts])
        f.material_index = self.mat(key)
        if uvs is None:
            n = (Vector(pts[1]) - Vector(pts[0])).cross(Vector(pts[2]) - Vector(pts[0]))
            ax = max(range(3), key=lambda i: abs(n[i]))
            a, b = [(1, 2), (0, 2), (0, 1)][ax]
            uvs = [(p[a], p[b]) for p in pts]
        for l, uv in zip(f.loops, uvs):
            l[self.uv].uv = uv
        f.smooth = smooth
        return f

    def merge(self, bm2, key, mm):
        idx = self.mat(key)
        vmap = {v: self.bm.verts.new(mm @ v.co) for v in bm2.verts}
        for f in bm2.faces:
            nf = self.bm.faces.new([vmap[v] for v in f.verts])
            nf.material_index = idx
            n = (mm.to_3x3() @ f.normal)
            ax = max(range(3), key=lambda i: abs(n[i]))
            a, b = [(1, 2), (0, 2), (0, 1)][ax]
            for l in nf.loops:
                l[self.uv].uv = (l.vert.co[a], l.vert.co[b])
            nf.smooth = f.smooth
        bm2.free()

    def box(self, lo, hi, key, m=Matrix.Identity(4), bev=0.0):
        bm2 = bmesh.new()
        bmesh.ops.create_cube(bm2, size=1.0)
        bmesh.ops.scale(bm2, vec=tuple(hi[i] - lo[i] for i in range(3)), verts=bm2.verts)
        if bev:
            bmesh.ops.bevel(bm2, geom=list(bm2.edges), offset=bev, segments=1, affect="EDGES", profile=.5)
        self.merge(bm2, key, m @ Matrix.Translation(tuple((hi[i] + lo[i]) / 2 for i in range(3))))

    def cyl(self, centre, radius, depth, key, m=Matrix.Identity(4), axis="Y", segs=20):
        """A cylinder along a local axis (dials, hinges, handle spokes)."""
        bm2 = bmesh.new()
        bmesh.ops.create_cone(bm2, cap_ends=True, segments=segs, radius1=radius, radius2=radius, depth=depth)
        rot = {"X": Matrix.Rotation(math.pi / 2, 4, "Y"), "Y": Matrix.Rotation(math.pi / 2, 4, "X"), "Z": Matrix.Identity(4)}[axis]
        for f in bm2.faces:
            f.smooth = True
        self.merge(bm2, key, m @ Matrix.Translation(centre) @ rot)

    def done(self):
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.mats:
            me.materials.append(m)
        me.validate()
        ob = bpy.data.objects.new(self.name, me)
        col.objects.link(ob)
        return ob


# ---------------------------------------------------------------- the coin bed
def bed(x, y):
    """The coins' height: 0.7 at the walls, rising to 2.1 in the middle, a little lumpy."""
    r = max(abs(x), abs(y)) * .55 + math.hypot(x, y) * .45
    h = .7 + 1.4 * max(0.0, 1 - r / 6.2) ** 1.2
    h += .12 * math.sin(x * 1.7 + 1.1) * math.sin(y * 1.3 - .4) + .06 * math.sin(x * 4.1) * math.cos(y * 3.7)
    return h


def bed_normal(x, y):
    e = .05
    return Vector((-(bed(x + e, y) - bed(x - e, y)) / (2 * e), -(bed(x, y + e) - bed(x, y - e)) / (2 * e), 1)).normalized()


def build_bed():
    b = Builder("RVH coin bed")
    n = 72
    pts = {}
    for i in range(n + 1):
        for j in range(n + 1):
            x, y = -FOOT + 2 * FOOT * i / n, -FOOT + 2 * FOOT * j / n
            pts[i, j] = (x, y, bed(x, y))
    for i in range(n):
        for j in range(n):
            q = [pts[i, j], pts[i + 1, j], pts[i + 1, j + 1], pts[i, j + 1]]
            b.face(q, "heap", uvs=[(p[0] / 4, p[1] / 4) for p in q], smooth=True)
    # the bed's sides down to the floor along the skirting, so its edge never shows a gap
    for side in range(4):
        for k in range(n):
            if side == 0:
                a, c = pts[k, 0], pts[k + 1, 0]
            elif side == 1:
                a, c = pts[n, k], pts[n, k + 1]
            elif side == 2:
                a, c = pts[k + 1, n], pts[k, n]
            else:
                a, c = pts[0, k + 1], pts[0, k]
            b.face([(a[0], a[1], 0), (c[0], c[1], 0), c, a], "heap", uvs=[(a[0] / 4 + a[1] / 4, 0), (c[0] / 4 + c[1] / 4, 0), (c[0] / 4 + c[1] / 4, c[2] / 4), (a[0] / 4 + a[1] / 4, a[2] / 4)])
    return b.done()


# ---------------------------------------------------------------- one safe
def safe(b, size, m, door_open=0.0, bars_inside=False):
    """A vault safe at matrix m: its floor's middle at the origin, its door on -Y. size = (w, d, h)."""
    w, d, h = size
    edge = min(w, h) * .06
    b.box((-w / 2, -d / 2, 0), (w / 2, d / 2, h), "steel", m, bev=edge * .5)
    # gold edging round the front and back faces and up the corners
    t = .045
    for yy in (-d / 2 - t * .5, d / 2 + t * .5):
        b.box((-w / 2, yy - t / 2, h - edge), (w / 2, yy + t / 2, h), "gold", m)
        b.box((-w / 2, yy - t / 2, 0), (w / 2, yy + t / 2, edge), "gold", m)
        for xx in (-w / 2, w / 2 - edge):
            b.box((xx, yy - t / 2, 0), (xx + edge, yy + t / 2, h), "gold", m)
    # feet
    for sx in (-1, 1):
        for sy in (-1, 1):
            b.box((sx * w * .42 - .07, sy * d * .4 - .07, -.08), (sx * w * .42 + .07, sy * d * .4 + .07, 0), "gold", m)
    # the door: an inset panel hinged on the +X side
    dw, dh = w - 2 * edge - .06, h - 2 * edge - .06
    hinge_x, front = w / 2 - edge - .03, -d / 2
    if door_open:
        b.box((-w / 2 + edge + .03, front + .02, edge + .03), (w / 2 - edge - .03, front + .06, h - edge - .03), "steel_dark", m)
        if bars_inside:
            for k in range(int(dh / (BAR[2] + .01))):
                for j in range(max(1, int(dw / (BAR[1] + .02)))):
                    x = -dw / 2 + (j + .5) * dw / max(1, int(dw / (BAR[1] + .02)))
                    z = edge + .05 + k * (BAR[2] + .01)
                    bar(b, Vector((x, front + .07 + BAR[0] / 2, z)), math.pi / 2, m)
    dm = m @ Matrix.Translation((hinge_x, front, 0)) @ Matrix.Rotation(math.radians(door_open), 4, "Z") @ Matrix.Translation((-hinge_x, -front, 0))
    b.box((-dw / 2, front - .1, edge + .03), (dw / 2, front + (0 if door_open else .02), edge + .03 + dh), "steel", dm, bev=.02)
    b.box((-dw / 2 - .02, front - .12, edge + .01), (dw / 2 + .02, front - .09, edge + .05 + dh), "gold", dm)
    b.box((-dw / 2 + .04, front - .125, edge + .07), (dw / 2 - .04, front - .095, edge - .01 + dh), "steel", dm)
    # the dial, the wheel handle (three spokes) and the hinges
    cz = edge + .03 + dh * .55
    r = min(dw, dh) * .17
    b.cyl((-dw * .12, front - .16, cz), r, .08, "gold", dm, "Y", 24)
    b.cyl((-dw * .12, front - .21, cz), r * .55, .05, "steel", dm, "Y", 20)
    hx, hz = dw * .25, edge + .03 + dh * .3
    b.cyl((hx, front - .18, hz), .05, .12, "gold", dm, "Y", 10)
    for k in range(3):
        a = k * 2 * math.pi / 3 + .3
        sm = dm @ Matrix.Translation((hx, front - .22, hz)) @ Matrix.Rotation(a, 4, "Y")
        b.cyl((0, 0, r * .55), .025, r * 1.1, "gold", sm, "Z", 8)
    for z in (edge + dh * .2, edge + dh * .8):
        b.cyl((w / 2 - edge * .4, front - .05, z), .045, dh * .22, "gold", m, "Z", 10)
    # a crown boss over the dial
    b.cyl((-dw * .12, front - .135, cz + r * 1.6), r * .35, .04, "gold", dm, "Y", 6)


# ---------------------------------------------------------------- gold bars
def bar(b, at, yaw, m=Matrix.Identity(4), tilt=(0.0, 0.0), key="bar"):
    L, W, H = BAR
    top = .74
    mm = m @ Matrix.Translation(at) @ Euler((tilt[0], tilt[1], yaw)).to_matrix().to_4x4()
    bm2 = bmesh.new()
    p = [(-L / 2, -W / 2, 0), (L / 2, -W / 2, 0), (L / 2, W / 2, 0), (-L / 2, W / 2, 0),
         (-L / 2 * top, -W / 2 * top, H), (L / 2 * top, -W / 2 * top, H), (L / 2 * top, W / 2 * top, H), (-L / 2 * top, W / 2 * top, H)]
    v = [bm2.verts.new(q) for q in p]
    for qd in [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]:
        bm2.faces.new([v[i] for i in qd])
    b.merge(bm2, key, mm)


def bar_stack(b, m, cols, rows, layers):
    """A brick stack: `layers` layers of cols x rows bars (long along Y), every other layer turned crosswise; m at its foot."""
    L, W, H = BAR
    for k in range(layers):
        mk = m @ Matrix.Rotation(math.pi / 2 * (k % 2), 4, "Z")
        for i in range(cols):
            for j in range(rows):
                bar(b, Vector(((i - (cols - 1) / 2) * (W + .02), (j - (rows - 1) / 2) * (L + .02), k * (H + .005))), math.pi / 2, mk)
    return layers * (H + .005)


def gem(b, at, size, key, spin):
    mm = Matrix.Translation(at) @ Matrix.Rotation(spin, 4, "Z")
    bm2 = bmesh.new()
    k = 8
    gir = [bm2.verts.new((size * math.cos(2 * math.pi * i / k), size * math.sin(2 * math.pi * i / k), 0)) for i in range(k)]
    tab = [bm2.verts.new((size * .55 * math.cos(2 * math.pi * (i + .5) / k), size * .55 * math.sin(2 * math.pi * (i + .5) / k), size * .42)) for i in range(k)]
    tip = bm2.verts.new((0, 0, -size * .75))
    bm2.faces.new(tab)
    for i in range(k):
        j = (i + 1) % k
        bm2.faces.new([gir[i], gir[j], tab[i]])
        bm2.faces.new([tab[i], gir[j], tab[j]])
        bm2.faces.new([gir[j], gir[i], tip])
    bmesh.ops.recalc_face_normals(bm2, faces=bm2.faces)
    b.merge(bm2, key, mm)


def place(x, y, sink, yaw, tilt=(0.0, 0.0), base=None):
    """A matrix standing a piece on the coin bed at (x, y), sunk `sink` into it, turned and tipped."""
    z = (bed(x, y) if base is None else base) - sink
    return Matrix.Translation((x, y, z)) @ Euler((tilt[0], tilt[1], yaw)).to_matrix().to_4x4()


# ---------------------------------------------------------------- the hoard
def build_hoard():
    sb = Builder("RVH safes")
    gb = Builder("RVH gold bars")
    # the middle stack: a big safe, a smaller one turned on it, a small open one on top spilling bars
    m0 = place(0.2, -0.1, .35, math.radians(8))
    safe(sb, (2.3, 1.9, 2.1), m0)
    m1 = m0 @ Matrix.Translation((-.15, .1, 2.1)) @ Matrix.Rotation(math.radians(-24), 4, "Z")
    safe(sb, (1.7, 1.4, 1.55), m1)
    m2 = m1 @ Matrix.Translation((.2, -.05, 1.55)) @ Matrix.Rotation(math.radians(35), 4, "Z") @ Matrix.Rotation(math.radians(6), 4, "X")
    safe(sb, (1.1, .95, 1.0), m2, door_open=105, bars_inside=True)
    # the ring of big safes, half sunk, turned every way, some tipped over
    ring = [(-3.4, -3.2, 2.0, 30, (0, 0), 0), (3.3, -3.3, 1.9, -20, (0, math.radians(-12)), 0), (3.3, 3.3, 2.0, 205, (0, 0), 0),
            (-3.3, 3.4, 1.8, 150, (math.radians(14), 0), 0), (0.0, -3.8, 1.6, 170, (math.radians(8), 0), 95),
            (3.9, 0.1, 1.5, -90, (0, 0), 0), (-3.8, -0.2, 1.6, 90, (0, math.radians(90)), 0), (0.3, 3.9, 1.6, 180, (0, 0), 0)]
    for x, y, s, yaw, tilt, door in ring:
        m = place(x, y, .45 * s * .4, math.radians(yaw), tilt)
        safe(sb, (s, s * .82, s * .92), m, door_open=door, bars_inside=door > 0)
        # a stack of bars on some of them
        if (x + y) % 2 > .6 and not tilt[1]:
            bar_stack(gb, m @ Matrix.Translation((0, 0, s * .92)) @ Matrix.Rotation(math.radians(rng.uniform(-30, 30)), 4, "Z"),
                      2, 1, rng.randint(2, 3))
    # brick stacks of bars between them, on the coins
    # (big 4 x 2 stacks, two metres square, in the corners kept square to the walls; 2 x 1 ones elsewhere)
    for x, y, layers in [(-1.9, -2.0, 5), (2.0, -1.8, 4), (2.1, 2.0, 6), (-2.0, 2.1, 4), (-1.8, 4.6, 3), (1.9, -4.6, 3),
                         (4.6, 1.9, 3), (-4.6, 2.0, 2)]:
        m = place(x, y, .2, math.radians(rng.uniform(0, 90)))
        bar_stack(gb, m, 2, 1, layers)
    for x, y, layers in [(-4.25, 4.25, 3), (4.25, -4.25, 3), (-4.25, -4.25, 2), (4.25, 4.25, 3)]:
        m = place(x, y, .25, math.radians(rng.uniform(-6, 6)))
        bar_stack(gb, m, 4, 2, layers)
    # loose bars tumbled over the coins
    loose = 0
    while loose < 50:
        x, y = rng.uniform(-FOOT + .7, FOOT - .7), rng.uniform(-FOOT + .7, FOOT - .7)
        if abs(x) < 1.6 and abs(y) < 1.4:
            continue
        n = bed_normal(x, y)
        tilt = (math.atan2(-n.y, n.z) + rng.uniform(-.25, .25), math.atan2(n.x, n.z) + rng.uniform(-.25, .25))
        bar(gb, Vector((x, y, bed(x, y) - .04)), rng.uniform(0, 6.3), tilt=tilt)
        loose += 1
    # loose coins on the bed for relief
    cb = Builder("RVH coins and gems")
    for _ in range(260):
        x, y = rng.uniform(-FOOT + .2, FOOT - .2), rng.uniform(-FOOT + .2, FOOT - .2)
        n = (bed_normal(x, y) + Vector((rng.uniform(-.3, .3), rng.uniform(-.3, .3), 0))).normalized()
        q = n.to_track_quat("Z", "Y") @ Euler((0, 0, rng.uniform(0, 6.3))).to_quaternion()
        bm2 = bmesh.new()
        r = rng.uniform(.12, .16)
        bmesh.ops.create_cone(bm2, cap_ends=True, segments=14, radius1=r, radius2=r, depth=.035)
        cb.merge(bm2, "coin", Matrix.Translation((x, y, bed(x, y) + .02)) @ q.to_matrix().to_4x4())
    for _ in range(36):
        x, y = rng.uniform(-FOOT + .3, FOOT - .3), rng.uniform(-FOOT + .3, FOOT - .3)
        gem(cb, Vector((x, y, bed(x, y) + .05)), rng.uniform(.09, .15), rng.choice(["ruby", "ruby", "emerald", "sapphire"]), rng.uniform(0, 6))
    sb.done()
    gb.done()
    cb.done()


build_bed()
build_hoard()
hi = max(max((o.matrix_world @ Vector(c)).z for c in o.bound_box) for o in col.objects)
xy = max(max(max(abs((o.matrix_world @ Vector(c)).x), abs((o.matrix_world @ Vector(c)).y)) for c in o.bound_box) for o in col.objects)
bpy.ops.wm.save_as_mainfile(filepath=OUT, compress=True)
print("[RVH] wrote", OUT, "tris", sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in col.objects),
      "highest %.2f (limit %.1f)" % (hi, PEAK), "widest %.2f (limit %.1f)" % (xy, FOOT))
for o in col.objects:
    for p in o.data.polygons:
        for v in p.vertices:
            w = o.matrix_world @ o.data.vertices[v].co
            if max(abs(w.x), abs(w.y)) > FOOT + .05:
                print("[RVH] past the foot:", o.name, tuple(round(c, 2) for c in w))
                break
        else:
            continue
        break
