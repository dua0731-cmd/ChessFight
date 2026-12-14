# The royal vault's treasure arch under the guards (user 12-02, with a picture: a navy stone arch, dark inside, gold
# coins pouring out of it with chests and rubies - "경비병 쪽에 있는 밑에 아치문으로 해서 시트랑 최대한 똑같이 해주고
# 되면 아직 유니티에 넣지 말고 보여주면서 계속 다듬는다"). NOT in Unity yet: shown as stills and refined first.
#
# One door, built at its own origin: the floor (game y = RoyalVaultDressing.CutY, -9) under the middle of the opening, on
# the front of the hall's skirting (game x = -12.4 for the west wall: the cream wainscot's gold frames stand 0.55 m out of
# the navy wall at -12.95). +X points out of the wall into the pit, +Y along the wall, +Z up.
# 12-02 (2) the user: "아치를 더 크게 해주고 벽 안에 있는 게 아니라 벽을 뚫어서 자연스럽게" - so the door goes THROUGH the
# wall: its stones stand only FACE out of the skirting (and run BACK into the wall so no gap shows), and the dark
# barrel-vaulted mouth goes TUNNEL back behind them. The hall's wall needs a hole there (the stills cut it with a boolean;
# in Unity RvHall's wall and skirting must be cut the same way).
#   arch      navy stone: two jambs (plinth, impost), a ring of voussoirs in two steps and a keystone, the mouth
#   treasure  a heap of gold coins high at the back, pouring over the threshold and fanning out on the floor; single coins
#             on it, an open red chest full of gold, a small walnut chest, a closed walnut chest and a purple one outside,
#             a cluster of rubies, gold bars and loose gems
# Lights are not modelled (Unity code adds them, like every other room); the stills light it with a warm glow inside.
#
#   & "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup --python ArtSource/PawnRush/RoyalVaultModels/rv_guard_arch_model.py
# writes rv_guard_arch.blend next to this file (collection "RVG guard arch").
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix, Euler

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
TEX = os.path.join(ROOT, "Assets", "Art", "RoyalVault", "Textures")
OUT = os.path.join(HERE, "rv_guard_arch.blend")

# ---------------------------------------------------------------- measures (m)
HALF = 3.3          # half the opening's width (12-02 (2) bigger, was 1.9; (3) "더 크게": as wide as the bay allows,
                    # the ring 8.9 m across between pilaster bases 9.8 m apart)
SPRING = 6.2        # the arch springs this high (top of the impost); the crown is HALF higher
JAMB = 1.0          # a jamb's width
FACE = .3           # how far the stones stand out of the skirting
TUNNEL = 4.6        # how far the mouth goes back behind the origin, through the wall
RING_IN, RING_MID, RING_OUT = HALF, HALF + 0.5, HALF + 1.15   # the voussoirs' two steps
STEP_BACK = 0.18    # the inner step sits this far behind the outer one
VOUSSOIRS = 17
HEAP_BACK = 2.9     # the heap's height at the back of the mouth
SPILL = 4.6         # how far the coins pour out past the door's face
BACK = -1.0         # the stones' backs, behind the origin: into the wall (its navy face .55 back) on every door's scale
# The hole in the hall's wall (rv_guard_arch_unity.py cuts RvHall with the same outline, 12-02 (5) the user: "밖에서 보면
# 안채워져 있고 가까이 가보면 틈이 비어져 보여"): straight sides HOLE_HALF out to the springing, then an arc of HOLE_R
# (inside the voussoirs' outer edge, so no wall corner shows past the ring) in HOLE_ARC chords. Behind the stones a dark
# backing plate fills it round the mouth (the joints show it, not the outside); behind the wall the mouth is sleeved in
# the hall's navy wall from the wall's outer face (WALL_OUT: the navy face at -12.95 and RoyalVaultRules.WallThick 0.6
# behind it) back past the mouth's back, so outside the hall it reads as a solid body like every wall.
HOLE_HALF, HOLE_R, HOLE_ARC = HALF + .05, HALF + .6, 12
WALL_OUT = -1.15


def hole_outline():
    """The hole's outline (y, z), counterclockwise seen from the room: up the +Y side, over the arc, down the -Y side."""
    arc = [(HOLE_R * math.cos(math.pi * i / HOLE_ARC), SPRING + HOLE_R * math.sin(math.pi * i / HOLE_ARC)) for i in range(HOLE_ARC + 1)]
    return [(HOLE_HALF, 0.0), (HOLE_HALF, SPRING)] + arc + [(-HOLE_HALF, SPRING), (-HOLE_HALF, 0.0)]

rng = random.Random(20261202)

# ---------------------------------------------------------------- scene
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
col = bpy.data.collections.new("RVG guard arch")
scene.collection.children.link(col)


def image(name):
    """The vault's textures from Assets; this door's own (not in Unity yet) from ./textures (rv_guard_arch_textures.py)."""
    own = os.path.join(HERE, "textures", name)
    img = bpy.data.images.load(own if os.path.exists(own) else os.path.join(TEX, name), check_existing=True)
    img.alpha_mode = "CHANNEL_PACKED"   # A is smoothness, not coverage
    return img


def material(name, colour=(0.8, 0.8, 0.8), metallic=0.0, rough=0.5, albedo=None, normal=None, scale=1.0,
             transmission=0.0, emission=None, emission_strength=0.0, tint=None, noise=None, glow=0.0):
    """Preview materials: Unity's textures where the vault has them; the navy stone is procedural until it is baked."""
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
    uv = None
    if albedo or normal:
        tc = nt.nodes.new("ShaderNodeTexCoord")
        mp = nt.nodes.new("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = (scale, scale, scale)
        nt.links.new(tc.outputs["UV"], mp.inputs["Vector"])
        uv = mp.outputs["Vector"]
    if albedo:
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = image(albedo)
        nt.links.new(uv, t.inputs["Vector"])
        if tint:
            mix = nt.nodes.new("ShaderNodeMix")
            mix.data_type = "RGBA"
            mix.blend_type = "MULTIPLY"
            mix.inputs["Factor"].default_value = 1.0
            nt.links.new(t.outputs["Color"], mix.inputs["A"])
            mix.inputs["B"].default_value = (*tint, 1)
            nt.links.new(mix.outputs["Result"], b.inputs["Base Color"])
        else:
            nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
        if glow:
            nt.links.new(t.outputs["Color"], b.inputs["Emission Color"])
            b.inputs["Emission Strength"].default_value = glow
    if normal:
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = image(normal)
        t.image.colorspace_settings.name = "Non-Color"
        nt.links.new(uv, t.inputs["Vector"])
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(t.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], b.inputs["Normal"])
    if noise:
        # stone: two navy tones by a noise, a little bump; object coordinates so every block differs
        lo, hi, sc = noise
        tc = nt.nodes.new("ShaderNodeTexCoord")
        nz = nt.nodes.new("ShaderNodeTexNoise")
        nz.inputs["Scale"].default_value = sc
        nz.inputs["Detail"].default_value = 8
        nz.inputs["Roughness"].default_value = .62
        nt.links.new(tc.outputs["Object"], nz.inputs["Vector"])
        ramp = nt.nodes.new("ShaderNodeValToRGB")
        ramp.color_ramp.elements[0].position = .35
        ramp.color_ramp.elements[0].color = (*lo, 1)
        ramp.color_ramp.elements[1].position = .7
        ramp.color_ramp.elements[1].color = (*hi, 1)
        nt.links.new(nz.outputs["Fac"], ramp.inputs["Fac"])
        nt.links.new(ramp.outputs["Color"], b.inputs["Base Color"])
        bump = nt.nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = .25
        nt.links.new(nz.outputs["Fac"], bump.inputs["Height"])
        nt.links.new(bump.outputs["Normal"], b.inputs["Normal"])
    return m


M = {
    "stone": material("RVG | arch_stone", rough=.7, albedo="RV_ArchStone_Albedo.png", normal="RV_ArchStone_Normal.png", scale=.5),
    "stone_dark": material("RVG | arch_stone_inside", rough=.8, albedo="RV_ArchStone_Albedo.png", normal="RV_ArchStone_Normal.png",
                           scale=.5, tint=(.22, .22, .26)),
    "navy": material("RV | wall_navy", rough=.85, albedo="RV_WallNavy_Albedo.png", normal="RV_WallNavy_Normal.png", scale=.25),
    "gold": material("RV | gold", metallic=1, rough=.28, albedo="RV_Gold_Albedo.png", normal="RV_Gold_Normal.png"),
    "coin": material("RV | gold_coin", (.98, .66, .22), metallic=1, rough=.36),
    "heap": material("RV | coin_floor", metallic=.7, rough=.25, albedo="RV_CoinFloor_Albedo.png",
                     normal="RV_CoinFloor_Normal.png", scale=1.0, glow=.35),
    "walnut": material("RV | walnut", rough=.45, albedo="RV_Walnut_Albedo.png", normal="RV_Walnut_Normal.png"),
    "red_wood": material("RVG | chest_red", rough=.4, albedo="RV_Walnut_Albedo.png", normal="RV_Walnut_Normal.png",
                         tint=(2.6, .55, .45)),
    "purple": material("RV | velvet_purple", rough=.6, albedo="RV_VelvetPurple_Albedo.png", normal="RV_VelvetPurple_Normal.png"),
    "chest_dark": material("RVG | chest_inside", (.05, .02, .015), rough=.9),
    "ruby": material("RV | ruby", (.75, .02, .05), rough=.05, transmission=.6, emission=(.9, .05, .08), emission_strength=.4),
    "emerald": material("RV | emerald", (.02, .6, .2), rough=.05, transmission=.6, emission=(.05, .8, .25), emission_strength=.3),
    "sapphire": material("RVG | sapphire", (.05, .15, .8), rough=.05, transmission=.6, emission=(.1, .2, 1), emission_strength=.3),
    "amethyst": material("RVG | amethyst", (.45, .08, .7), rough=.05, transmission=.6, emission=(.5, .1, .8), emission_strength=.3),
    "diamond": material("RV | diamond", (.95, .97, 1), rough=.02, transmission=.9, emission=(1, 1, 1), emission_strength=.15),
}
GEMS = ["ruby", "ruby", "emerald", "sapphire", "amethyst", "diamond"]


class Builder:
    """Collects quads and triangles with a material each into one bmesh, then a mesh object."""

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

    def face(self, pts, key, uvs=None):
        vs = [self.bm.verts.new(p) for p in pts]
        f = self.bm.faces.new(vs)
        f.material_index = self.mat(key)
        if uvs is None:
            # box-ish projection on the face's main plane, 1 unit a metre
            n = (Vector(pts[1]) - Vector(pts[0])).cross(Vector(pts[2]) - Vector(pts[0]))
            ax = max(range(3), key=lambda i: abs(n[i]))
            a, b = [(1, 2), (0, 2), (0, 1)][ax]
            uvs = [(p[a], p[b]) for p in pts]
        for l, uv in zip(f.loops, uvs):
            l[self.uv].uv = uv
        f.smooth = False
        return f

    def face_to(self, pts, key, toward):
        """A face wound so its normal (Newell's, right for concave outlines too) points along `toward`: Unity draws one side."""
        n = Vector((0.0, 0.0, 0.0))
        for i, a in enumerate(pts):
            c = pts[(i + 1) % len(pts)]
            n += Vector(((a[1] - c[1]) * (a[2] + c[2]), (a[2] - c[2]) * (a[0] + c[0]), (a[0] - c[0]) * (a[1] + c[1])))
        return self.face(pts if n.dot(Vector(toward)) >= 0 else pts[::-1], key)

    def box(self, lo, hi, key, m=None):
        x0, y0, z0 = lo
        x1, y1, z1 = hi
        c = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
        if m is not None:
            c = [tuple(m @ Vector(p)) for p in c]
        for q in [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]:
            self.face([c[i] for i in q], key)

    def bevel_box(self, lo, hi, key, bev, m=None):
        """A box with its edges chamfered by `bev` (stone blocks, chest trim)."""
        bm2 = bmesh.new()
        bmesh.ops.create_cube(bm2, size=1.0)
        sx, sy, sz = (hi[i] - lo[i] for i in range(3))
        cx, cy, cz = ((hi[i] + lo[i]) / 2 for i in range(3))
        bmesh.ops.scale(bm2, vec=(sx, sy, sz), verts=bm2.verts)
        bmesh.ops.bevel(bm2, geom=list(bm2.edges), offset=bev, segments=1, affect="EDGES", profile=.5)
        mm = Matrix.Translation((cx, cy, cz))
        if m is not None:
            mm = m @ mm
        self.merge(bm2, key, mm)

    def merge(self, bm2, key, mm):
        idx = self.mat(key)
        vmap = {}
        for v in bm2.verts:
            vmap[v] = self.bm.verts.new(mm @ v.co)
        for f in bm2.faces:
            nf = self.bm.faces.new([vmap[v] for v in f.verts])
            nf.material_index = idx
            pts = [mm @ v.co for v in f.verts]
            n = f.normal
            ax = max(range(3), key=lambda i: abs(n[i]))
            a, b = [(1, 2), (0, 2), (0, 1)][ax]
            for l, p in zip(nf.loops, pts):
                l[self.uv].uv = (p[a], p[b])
            nf.smooth = f.smooth
        bm2.free()

    def done(self, parent=None):
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.mats:
            me.materials.append(m)
        ob = bpy.data.objects.new(self.name, me)
        col.objects.link(ob)
        return ob


# ---------------------------------------------------------------- the arch
def ring_point(r, a, x):
    """A point on the arch ring: radius r, angle a (0 = the +Y springing, pi = the -Y one), x out of the wall."""
    return (x, r * math.cos(a), SPRING + r * math.sin(a))


def build_arch():
    b = Builder("RVG arch")
    xf = FACE                      # the door's face
    # jambs: plinth, shaft, impost (both sides)
    for s in (-1, 1):
        y0, y1 = sorted((s * HALF, s * (HALF + JAMB)))
        b.bevel_box((BACK, y0 - .12 * (s < 0), 0), (xf + .14, y1 + .12 * (s > 0), .55), "stone", .05)          # plinth
        b.bevel_box((BACK, y0, .55), (xf, y1, SPRING - .38), "stone", .035)                                   # shaft
        b.bevel_box((BACK, y0 - .1 * (s < 0), SPRING - .38), (xf + .12, y1 + .1 * (s > 0), SPRING - .22), "stone", .03)
        b.bevel_box((BACK, y0 - .16 * (s < 0) - .02 * (s > 0), SPRING - .22), (xf + .18, y1 + .16 * (s > 0) + .02 * (s < 0), SPRING), "stone", .04)
        # the shaft's stone courses: thin dark grooves on the face
        for z in (2.0, 4.0):
            b.box((xf - .01, y0 + .02, z - .018), (xf + .006, y1 - .02, z + .018), "stone_dark")
    # voussoirs: the outer step (front at the face), the inner step set back, the keystone proud of both
    gap = .006
    for i in range(VOUSSOIRS):
        a0 = math.pi * i / VOUSSOIRS + gap
        a1 = math.pi * (i + 1) / VOUSSOIRS - gap
        key = i == VOUSSOIRS // 2
        r_out = RING_OUT + (.28 if key else 0)
        x_front = xf + (.1 if key else 0)
        voussoir(b, RING_MID, r_out, a0, a1, BACK, x_front)
        voussoir(b, RING_IN, RING_MID + .02, a0, a1, BACK, xf - STEP_BACK)
    # the mouth: side walls, barrel vault, back wall, all dark; a centimetre inside the stones' faces, which it hides
    # (12-02 (5) "가까이 가보면 틈이 비어져 보여": the vault's chords sagged inside the inner stones' round underside and
    # showed it as bright slivers; the vault's corners now sit just past the stones' radius, its chords' middles on it,
    # and it stops behind their front chamfer)
    n = 32
    R = HALF - .01
    Rv = HALF / math.cos(math.pi / (2 * n))
    xv = xf - STEP_BACK - .035
    def rv(i): return R if i in (0, n) else Rv
    for s in (-1, 1):
        y = s * R
        pts = [(-TUNNEL, y, 0), (xf - STEP_BACK, y, 0), (xf - STEP_BACK, y, SPRING), (-TUNNEL, y, SPRING)]
        b.face(pts if s > 0 else pts[::-1], "stone_dark")
    for i in range(n):
        a0, a1 = math.pi * i / n, math.pi * (i + 1) / n
        p = [ring_point(rv(i), a0, -TUNNEL), ring_point(rv(i + 1), a1, -TUNNEL), ring_point(rv(i + 1), a1, xv), ring_point(rv(i), a0, xv)]
        b.face(p[::-1], "stone_dark")               # facing down into the mouth (Unity culls the other side)
    back = [(-TUNNEL, -R, 0), (-TUNNEL, R, 0), (-TUNNEL, R, SPRING)] + [ring_point(rv(i), math.pi * i / n, -TUNNEL) for i in range(1, n)] + [(-TUNNEL, -R, SPRING)]
    b.face(back, "stone_dark")
    b.face([(-TUNNEL, -R, 0), (xf - STEP_BACK, -R, 0), (xf - STEP_BACK, R, 0), (-TUNNEL, R, 0)], "stone_dark")   # its floor, facing up
    # the threshold: one worn step across the mouth
    b.bevel_box((xf - STEP_BACK - .1, -HALF - .05, 0), (xf + .3, HALF + .05, .16), "stone", .04)
    return b.done()


def voussoir(b, r0, r1, a0, a1, x0, x1, segs=3):
    """One wedge stone between radii r0..r1 and angles a0..a1, from x0 (in the wall) to x1 (its face), edges chamfered."""
    ch = .035
    def ring(r, a): return (r * math.cos(a), SPRING + r * math.sin(a))
    angs = [a0 + (a1 - a0) * k / segs for k in range(segs + 1)]
    # front face (x1) chamfered: an inset ring at x1, the full ring at x1 - ch
    def outline(r_in, r_out, a_in0, a_in1):
        aa = [a_in0 + (a_in1 - a_in0) * k / segs for k in range(segs + 1)]
        return [ring(r_in, a) for a in aa] + [ring(r_out, a) for a in reversed(aa)]
    inner = outline(r0 + ch, r1 - ch, a0 + ch / r1, a1 - ch / r1)
    outer = outline(r0, r1, a0, a1)
    nI, nO = len(inner), len(outer)
    f_in = [(x1, y, z) for y, z in inner]
    f_mid = [(x1 - ch, y, z) for y, z in outer]
    f_back = [(x0, y, z) for y, z in outer]
    b.face(f_in[::-1], "stone")                     # the outline runs clockwise seen from the room: turned to face it
    for k in range(nO):
        k2 = (k + 1) % nO
        b.face([f_in[k], f_mid[k], f_mid[k2], f_in[k2]], "stone")
        b.face([f_mid[k], f_back[k], f_back[k2], f_mid[k2]], "stone")


def build_sleeve():
    """The backing plate behind the stones (dark, facing the room) and the navy sleeve round the mouth behind the wall."""
    b = Builder("RVG sleeve")
    R = HALF - .01                 # the mouth's radius (build_arch)
    # The plate stands just in front of the hall's wall (its navy face is .55 behind the origin; .5 in the model is
    # further forward still on the scaled-down doors) and reaches the outer stones' edge: every joint between the stones
    # shows it, dark like mortar, and it hides the hole's edge (HOLE_R) behind the stones.
    xp = -.5
    for i in range(VOUSSOIRS * 3):
        a0, a1 = math.pi * i / (VOUSSOIRS * 3), math.pi * (i + 1) / (VOUSSOIRS * 3)
        q = [ring_point(R, a0, xp), ring_point(RING_OUT - .01, a0, xp), ring_point(RING_OUT - .01, a1, xp), ring_point(R, a1, xp)]
        b.face_to(q, "stone_dark", (1, 0, 0))
    for s in (-1, 1):              # beside the mouth under the springing, behind the jambs
        b.face_to([(xp, s * R, 0), (xp, s * HOLE_HALF, 0), (xp, s * HOLE_HALF, SPRING), (xp, s * R, SPRING)], "stone_dark", (1, 0, 0))
    # the sleeve: the outline drawn back from the wall's outer face past the mouth's back, closed behind and under
    x0, x1 = WALL_OUT + .03, -TUNNEL - .3
    ol = hole_outline()
    for i in range(len(ol)):
        (y0, z0), (y1, z1) = ol[i], ol[(i + 1) % len(ol)]
        out = (0, z1 - z0, -(y1 - y0))   # counterclockwise outline: (dz, -dy) points out of it
        b.face_to([(x0, y0, z0), (x1, y0, z0), (x1, y1, z1), (x0, y1, z1)], "navy", out)
    b.face_to([(x1, y, z) for y, z in ol], "navy", (-1, 0, 0))
    return b.done()


# ---------------------------------------------------------------- the heap
def heap_height(x, y):
    """Height of the coin heap over the floor at (x out of the wall, y along it); 0 off the heap."""
    reach = TUNNEL + FACE + SPILL
    if x < -TUNNEL or x > FACE + SPILL:
        return 0.0
    t = (x + TUNNEL) / reach
    base = HEAP_BACK * (1 - t) ** 1.35
    # inside the mouth the walls hold it; outside it fans out
    half = HALF - .02 if x < FACE - STEP_BACK else HALF + (x - (FACE - STEP_BACK)) * .62
    u = abs(y) / half
    if u >= 1:
        return 0.0
    side = (1 - u * u) ** (.6 if x < FACE else 1.1)
    lumps = .09 * math.sin(x * 3.1 + y * 1.7) * math.sin(y * 2.3 - x * 1.1) + .05 * math.sin(x * 7.3 + 1.3) * math.cos(y * 6.1)
    h = base * side + lumps * min(1, base * 3)
    return max(0.0, h)


def heap_normal(x, y):
    e = .05
    dx = (heap_height(x + e, y) - heap_height(x - e, y)) / (2 * e)
    dy = (heap_height(x, y + e) - heap_height(x, y - e)) / (2 * e)
    return Vector((-dx, -dy, 1)).normalized()


def build_heap():
    b = Builder("RVG heap")
    reach = TUNNEL + FACE + SPILL
    step = .12
    nx, ny = int(reach / step) + 1, 90
    ymax = HALF + SPILL * .6
    grid = {}
    for i in range(nx + 1):
        for j in range(ny + 1):
            x, y = -TUNNEL + i * step, -ymax + 2 * ymax * j / ny
            h = heap_height(x, y)
            grid[i, j] = (x, y, h + .02 if h > 0 else -.08)
    for i in range(nx):
        for j in range(ny):
            q = [grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1]]
            if all(p[2] < 0 for p in q):
                continue
            f = b.face(q, "heap", uvs=[(p[0] / 4, p[1] / 4) for p in q])
            f.smooth = True
    return b.done()


# ---------------------------------------------------------------- coins, gems, bars
def coin_into(b, centre, normal, radius, spin, key="coin", thick=.028, segs=14):
    up = Vector(normal).normalized()
    q = up.to_track_quat("Z", "Y") @ Euler((0, 0, spin)).to_quaternion()
    m = Matrix.Translation(centre) @ q.to_matrix().to_4x4()
    bm2 = bmesh.new()
    bmesh.ops.create_cone(bm2, cap_ends=True, segments=segs, radius1=radius, radius2=radius, depth=thick)
    # a raised rim: inset the top cap and push its middle down a hair
    top = [f for f in bm2.faces if f.normal.z > .9]
    r = bmesh.ops.inset_region(bm2, faces=top, thickness=radius * .16, depth=-thick * .25)
    for f in bm2.faces:
        f.smooth = abs(f.normal.z) < .5
    b.merge(bm2, key, m)


def gem_into(b, centre, normal, size, spin, key):
    """A brilliant: an 8-sided girdle, a table on top and a point below."""
    up = Vector(normal).normalized()
    q = up.to_track_quat("Z", "Y") @ Euler((0, 0, spin)).to_quaternion()
    m = Matrix.Translation(centre) @ q.to_matrix().to_4x4()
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
    b.merge(bm2, key, m)


def bar_into(b, centre, yaw, tilt=0.0):
    m = Matrix.Translation(centre) @ Euler((tilt, 0, yaw)).to_matrix().to_4x4()
    bm2 = bmesh.new()
    L, W, H, top = .36, .16, .09, .72
    pts = [(-L / 2, -W / 2, 0), (L / 2, -W / 2, 0), (L / 2, W / 2, 0), (-L / 2, W / 2, 0),
           (-L / 2 * top, -W / 2 * top, H), (L / 2 * top, -W / 2 * top, H), (L / 2 * top, W / 2 * top, H), (-L / 2 * top, W / 2 * top, H)]
    v = [bm2.verts.new(p) for p in pts]
    for qd in [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]:
        bm2.faces.new([v[i] for i in qd])
    b.merge(bm2, "gold", m)


def on_heap(x, y, lift=0.0):
    return Vector((x, y, heap_height(x, y) + .02 + lift)), heap_normal(x, y)


def build_loose():
    b = Builder("RVG coins and gems")
    reach = FACE + SPILL
    placed = 0
    tries = 0
    while placed < 480 and tries < 40000:
        tries += 1
        x = rng.uniform(-TUNNEL + .15, reach + .5)
        y = rng.uniform(-(HALF + SPILL * .65), HALF + SPILL * .65)
        h = heap_height(x, y)
        if x < FACE - STEP_BACK and abs(y) > HALF - .15:
            continue
        if h <= .01:
            # a few strays on the floor around the heap's foot
            if rng.random() > .08:
                continue
            if heap_height(x - .5, y) <= .01 and heap_height(x, y * .8) <= .01:
                continue
            p, n = Vector((x, y, .02 + .014)), Vector((rng.uniform(-.15, .15), rng.uniform(-.15, .15), 1))
        else:
            p, n = on_heap(x, y, .012)
            n = (n + Vector((rng.uniform(-.22, .22), rng.uniform(-.22, .22), 0))).normalized()
        coin_into(b, p, n, rng.uniform(.10, .135), rng.uniform(0, 6.3))
        placed += 1
    # a few coins standing on edge / leaning
    for _ in range(6):
        x, y = rng.uniform(FACE - .6, reach - .6), rng.uniform(-HALF - .6, HALF + .6)
        if heap_height(x, y) <= .05:
            continue
        p, n = on_heap(x, y, .09)
        side = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(.1, .5))).normalized()
        coin_into(b, p, side, rng.uniform(.11, .13), rng.uniform(0, 6.3))
    # loose gems among the coins
    for _ in range(28):
        x, y = rng.uniform(-TUNNEL + .4, reach - .3), rng.uniform(-HALF - 1, HALF + 1)
        if heap_height(x, y) <= .03 or (x < FACE - STEP_BACK and abs(y) > HALF - .2):
            continue
        p, n = on_heap(x, y, .03)
        gem_into(b, p, n + Vector((rng.uniform(-.4, .4), rng.uniform(-.4, .4), 0)), rng.uniform(.06, .1), rng.uniform(0, 6.3), rng.choice(GEMS))
    # the ruby cluster high on the heap (the picture's red heart) and its emerald neighbours
    cx, cy = -2.0, -1.0
    for k, (dx, dy, s) in enumerate([(0, 0, .3), (.26, .18, .22), (-.18, .24, .21), (.16, -.26, .2), (-.3, -.1, .17), (.05, .38, .15)]):
        p, n = on_heap(cx + dx, cy + dy, .06)
        gem_into(b, p, n + Vector((dx * 2, dy * 2, 0)), s, k * 1.3, "ruby")
    for dx, dy in [(.32, -.05), (-.05, -.32)]:
        p, n = on_heap(cx + dx, cy + dy, .04)
        gem_into(b, p, n, .1, 1.0, "emerald")
    # gold bars stacked at the back left
    for k, (dx, dy, dz, yaw) in enumerate([(0, 0, 0, .1), (0, .19, 0, .1), (.02, .095, .09, .1), (.35, -.1, 0, 1.6)]):
        x, y = -2.7 + dx, -1.7 + dy
        bar_into(b, Vector((x, y, heap_height(-2.7, -1.7) - .03 + dz)), yaw)
    return b.done()


# ---------------------------------------------------------------- chests
def chest(name, size, pos, yaw, body_key, open_deg=0.0, fill=False, sink=0.0, tilt=(0.0, 0.0)):
    """A treasure chest: a body, a round lid (open_deg back about its hinge), gold straps, corners and a lock plate."""
    w, d, h = size                    # w along its own X (long), d along Y (front is -Y), h the body's height
    b = Builder(name)
    t = .035                          # strap / trim thickness
    b.bevel_box((-w / 2, -d / 2, 0), (w / 2, d / 2, h), body_key, .02)
    # inside dark top when open
    if open_deg:
        b.box((-w / 2 + .04, -d / 2 + .04, h - .005), (w / 2 - .04, d / 2 - .04, h + .001), "chest_dark")
    # the lid: a half-cylinder along X, hinged at the back top edge
    r = d / 2
    hinge = Matrix.Translation((0, d / 2, h)) @ Matrix.Rotation(math.radians(-open_deg), 4, "X") @ Matrix.Translation((0, -d / 2, -h))
    n = 10
    prof = [(-r * math.cos(math.pi * i / n), r * math.sin(math.pi * i / n) * .75) for i in range(n + 1)]   # (y, z)
    for i in range(n):
        (y0, z0), (y1, z1) = prof[i], prof[i + 1]
        q = [(-w / 2, y0, h + z0), (w / 2, y0, h + z0), (w / 2, y1, h + z1), (-w / 2, y1, h + z1)]
        b.face([tuple(hinge @ Vector(p)) for p in q], body_key)
        if open_deg:   # an open lid shows its inside: a dark skin just within, facing in (Unity draws one side)
            qi = [(x, y * .97, h + z * .97) for x, y, z in ((p[0], p[1], p[2] - h) for p in q)]
            b.face([tuple(hinge @ Vector(p)) for p in qi[::-1]], "chest_dark")
    for s in (-1, 1):
        cap = [(s * w / 2, y, h + z) for y, z in prof]
        b.face([tuple(hinge @ Vector(p)) for p in (cap[::-1] if s > 0 else cap)], body_key)   # facing out of the lid's ends
    # straps around body and lid (three), gold
    for sx in (-w * .3, w * .3):
        b.box((sx - .045, -d / 2 - t, 0), (sx + .045, -d / 2, h), "gold")
        b.box((sx - .045, d / 2, 0), (sx + .045, d / 2 + t, h), "gold")
        for i in range(n):
            (y0, z0), (y1, z1) = prof[i], prof[i + 1]
            k0, k1 = 1 + t / r, 1 + t / r
            q = [(sx - .045, y0 * k0, h + z0 * k0), (sx + .045, y0 * k0, h + z0 * k0), (sx + .045, y1 * k1, h + z1 * k1), (sx - .045, y1 * k1, h + z1 * k1)]
            b.face([tuple(hinge @ Vector(p)) for p in q], "gold")
    # rims and corners
    b.box((-w / 2 - t, -d / 2 - t, 0), (w / 2 + t, d / 2 + t, .06), "gold")
    b.box((-w / 2 - t, -d / 2 - t, h - .05), (w / 2 + t, d / 2 + t, h), "gold")
    for sx in (-1, 1):
        for sy in (-1, 1):
            x0, x1 = sorted((sx * (w / 2 + t), sx * (w / 2 - .06)))
            y0, y1 = sorted((sy * (d / 2 + t), sy * (d / 2 - .06)))
            b.box((x0, y0, 0), (x1, y1, h), "gold")
    # lock plate
    b.box((-.09, -d / 2 - t - .02, h - .22), (.09, -d / 2 - t, h - .02), "gold")
    if open_deg:
        # gold heaped in the chest, spilling over the front
        hb = Builder(name + " gold")
        nxs, nys = 12, 8
        def hh(u, v):   # u -1..1 along w, v -1..1 along d
            return max(0, .26 * (1 - u * u * .7) * (1 - v * v * .8)) + .03 * math.sin(u * 7) * math.cos(v * 5)
        pts = {}
        for i in range(nxs + 1):
            for j in range(nys + 1):
                u, v = -1 + 2 * i / nxs, -1 + 2 * j / nys
                pts[i, j] = ((w / 2 - .04) * u, (d / 2 - .04) * v, h + hh(u, v))
        for i in range(nxs):
            for j in range(nys):
                q = [pts[i, j], pts[i + 1, j], pts[i + 1, j + 1], pts[i, j + 1]]
                f = hb.face(q, "heap", uvs=[(p[0] / 4, p[1] / 4) for p in q])
                f.smooth = True
        for _ in range(40):
            u, v = rng.uniform(-.9, .9), rng.uniform(-.9, .9)
            p = Vector(((w / 2 - .05) * u, (d / 2 - .05) * v, h + hh(u, v) + .015))
            coin_into(hb, p, Vector((rng.uniform(-.4, .4), rng.uniform(-.4, .4), 1)), rng.uniform(.09, .12), rng.uniform(0, 6.3))
        for k in range(5):
            u, v = rng.uniform(-.7, .7), rng.uniform(-.6, .6)
            gem_into(hb, Vector(((w / 2) * u, (d / 2) * v, h + hh(u, v) + .04)), Vector((0, 0, 1)), rng.uniform(.06, .09), k, rng.choice(GEMS))
        # a string of pearls / a necklace over the front edge: a chain of small gold beads
        for k in range(14):
            a = k / 13
            p = Vector((-w * .3 + w * .5 * a, -d / 2 - .02 - .12 * math.sin(math.pi * a), h - .05 - .18 * math.sin(math.pi * a)))
            gem_into(hb, p, Vector((0, -1, 0)), .025, k, "diamond")
        g = hb.done()
    ob = b.done()
    m = Matrix.Translation(pos) @ Euler((tilt[0], tilt[1], yaw)).to_matrix().to_4x4() @ Matrix.Translation((0, 0, -sink))
    ob.matrix_world = m
    if open_deg:
        g.matrix_world = m
    return ob


def build_chests():
    # the open red chest inside the mouth, right side, half sunk in the heap
    x, y = -1.9, 1.5
    chest("RVG chest red open", (2.1, 1.3, .94), Vector((x, y, heap_height(x, y) - .05)), math.radians(112), "red_wood",
          open_deg=105, fill=True, sink=.18, tilt=(0, math.radians(-6)))
    # a small walnut chest just inside the threshold, middle
    x, y = FACE - .6, -.2
    chest("RVG chest small", (1.25, .84, .7), Vector((x, y, heap_height(x, y) - .02)), math.radians(80), "walnut", sink=.1,
          tilt=(math.radians(-8), 0))
    # a closed walnut chest on the floor outside, front left, turned towards the way
    chest("RVG chest walnut", (2.2, 1.34, 1.08), Vector((FACE + 2.0, -HALF - .9, .02)), math.radians(62), "walnut")
    # the purple chest beside it, further along the wall
    chest("RVG chest purple", (1.8, 1.15, .9), Vector((FACE + 4.4, -HALF - 1.7, .02)), math.radians(100), "purple")


build_arch()
build_sleeve()
build_heap()
build_loose()
build_chests()

for ob in col.objects:
    ob.data.validate()

bpy.ops.wm.save_as_mainfile(filepath=OUT, compress=True)
print("[RVG] wrote", OUT, "objects", len(col.objects), "tris",
      sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in col.objects))
