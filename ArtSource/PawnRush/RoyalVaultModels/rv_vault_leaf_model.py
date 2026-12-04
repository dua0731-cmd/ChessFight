"""R1003 (2026-12-04) the finale's vault door as a bank vault's: a big round leaf swinging on a hinge (the user: "여기 금고실
문도 아주 크게 해서 지금은 굴러 가는데 실제 금고 같이 열리는 걸로 모델링이랑 연출을 해줘"; it swings out over the balcony, the door
and the way through both bigger, the balcony 3 m longer and the ramp 3 m shorter for it). RoyalVaultRules V10' (R1003) has
the numbers; they are copied below.

    blender -b --factory-startup --python rv_vault_leaf_model.py -- [stills] [export]

Three FBXs (never written while Unity is in Play):
  Finale/RvVaultDoor  built here, in the "RV vault door" root's frame (the hinge's axis at the floor; Blender x = the root's
                      x, y = its z, towards the wall, z = its y):
                      "RV9 door leaf"   the plate (DoorRadius 3.5, DoorLeafZ0..Z1 0.2..0.85, cut flat DoorFloorGap over the
                                        floor) with the D2 dial's rim (R1001, the user's pick) round a green face, two
                                        half-round bands with rivets between, ten bolt housings each with a keeper on the
                                        rim, a gold kick strip along the cut; the plug behind (DoorPlugRadius 3.12 tapering to
                                        2.95, to DoorPlugZ1 1.35) with its bolt work on the back (the walkway sees it while
                                        the leaf stands open); the hinge's two knuckles round the post and their straps.
                      "RV9 door wheel"  the handle wheel and its hub - 1.4 m round the centre at most, which stands 1.6 m over
                                        the floor, so it turns clear of it.
                      "RV9 door bolt 1".."10"  the bolts, locked (out, into their keepers).
                      RoyalVaultShow turns the wheel and draws the bolts DoorBoltTravel (0.32) in; the builder's plate and plug
                      prisms stay the colliders (the model keeps within them but for the edge band, 3 cm).
  Finale/RvFinale     door_src/RvFinale_r992.fbx (as R992 shipped it) with its door wall built anew round the bigger bore
                      (rv_v8_finale_model.py's wall() with R1003's numbers: the opening DoorOpeningRadius 3.2 round
                      DoorCentreAbove 1.6 over the floor; the frame ring 3.2..3.75 kept within 8.5 mm of the 10 cm the leaf's back
                      stands off the wall's south face; the square frame 4.9; the lamps' tubes 1 m over the bore; the countdown
                      plaques 5.9 m out; the old west hinges gone), the hinge's post and brackets (DoorHingeX 3.75, DoorHingeAhead
                      0.95 in front of the wall, DoorHingeTall 4.4) and the balcony 3 m longer to the south (its slab and band
                      stretched, its south rails moved with its edge, its crown medallion back in its middle).
  Mint/RvMint         door_src/RvMint_r992.fbx with the ramp 12 -> 9 m (on the slope z' = RampZ0 + (z - RampZ0) 3/4, past its
                      top 3 m south; heights kept, so everything on the slope lies on the new one), the hole frames at its top
                      moved with it and sheared onto the new slope, the grate at its foot sheared onto it, and the treasure
                      ledges either side shortened to fit (the slabs squeezed the same way, their piers, chests and bar piles
                      moved whole, one bar pile a ledge closer).
"stills": stills/r1003/*.png. "check" (always run): every leaf vertex swung 0..90 deg in 0.5 deg steps against the wall
round the bore, the post and the brackets.
"""
import math, os, sys
import bpy, bmesh
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
os.environ.setdefault("RCY_ROOT", ROOT)
sys.path.insert(0, os.path.join(HERE, "..", "CarriageYardModels"))
import rcy_kit   # noqa: E402  (metre UVs, a part at a time)
rcy_kit.RCY_UVS = True

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
SRC = os.path.join(HERE, "door_src")
MODELS = os.path.join(ROOT, "Assets", "Resources", "RoyalVault", "Models")
STILLS = os.path.join(HERE, "stills", "r1003")

# ------------------------------------------------------------------ RoyalVaultRules (R1003)
FLOOR, TERRACE = 9.6, 7.6                         # Finale, Terrace
WALL_Z0, WALL_Z1, WALL_X, WALL_TOP = 178.4, 179.4, 8.0, 17.6
OPEN_R, ABOVE = 3.2, 1.6                          # DoorOpeningRadius, DoorCentreAbove
DOOR_C = (0.0, FLOOR + ABOVE)                     # the bore's centre (x, height)
LEAF_R, THICK, GAP, FLOOR_GAP = 3.5, .65, .1, .03
PLUG_R, PLUG_BR = 3.12, 2.95
HX, HA, HR, HT = 3.75, .95, .25, 4.4              # DoorHingeX, DoorHingeAhead, DoorHingeRadius, DoorHingeTall
HZ = WALL_Z0 - HA                                 # DoorHingeZ 177.45
Y0, Y1 = HA - GAP - THICK, HA - GAP               # DoorLeafZ0 0.2, DoorLeafZ1 0.85 (the leaf root's frame)
YP = Y1 + .5                                      # DoorPlugZ1 1.35
BRACKET_TALL, BRACKET_W, BRACKET_E = .8, .1, .6   # RoyalVaultBuilder.Finale's DoorBracket*
RAMP_Z0, RAMP_OLD, RAMP_NEW = 160.9, 172.9, 169.9
SQUEEZE = (RAMP_NEW - RAMP_Z0) / (RAMP_OLD - RAMP_Z0)   # 3/4

LC = Vector((-HX, 0.0, ABOVE))                    # the leaf's centre (x, -, height) in the root's frame
# the leaf's face frame: local (u out of the face toward the balcony, c east, s up) -> the root's frame
M_FACE = Matrix(((0, 1, 0, LC.x), (-1, 0, 0, Y0), (0, 0, 1, LC.z), (0, 0, 0, 1)))
# its back: the plug's back face, u back into the vault (mirrored: outward() turns the faces)
M_BACK = M_FACE @ Matrix.Translation((-(YP - Y0), 0, 0)) @ Matrix.Diagonal((-1, 1, 1, 1))

# the ten bolts: symmetric about the top, the east ones clear of the hinge's straps (knuckles 1.2..1.7 and 2.9..3.4 over the
# floor); none in the cut-off foot
BOLT_DEG = [90 - d for d in (10, 30, 50, 77, 106)] + [90 + d for d in (10, 30, 50, 77, 106)]
BOLT_IN, BOLT_OUT, BOLT_U, BOLT_RAD, BOLT_TRAVEL = 2.62, 3.32, .11, .085, .32   # locked: r 2.62..3.32
KNUCKLES = ((1.2, 1.7), (2.9, 3.4))

PREVIEW = {   # (linear colour, metallic, roughness): stills only, Unity draws the library's
    "RV | vault_green": ((.004, .09, .022, 1), .35, .22), "RV | gold": ((.8, .5, .07, 1), 1.0, .2),
    "RV | piece_black": ((.008, .005, .004, 1), 0.0, .3), "RV | marble_cream": ((.81, .67, .50, 1), 0.0, .22),
    "RV | velvet_purple": ((.035, .003, .04, 1), 0.0, .8), "RV | gold_coin": ((.6, .35, .05, 1), 1.0, .25),
    "RV | walnut": ((.105, .022, .008, 1), 0.0, .38), "RV | marble_green": ((.009, .056, .033, 1), 0.0, .2),
    "RV | marble": ((.68, .68, .68, 1), 0.0, .2),
}
LEAF_SLOTS = ("RV | vault_green", "RV | gold", "RV | piece_black")
GREEN, GOLD, DARK = 0, 1, 2
WALL_SLOTS = ("RV | vault_green", "RV | gold", "RV | marble_cream", "RV | piece_black")


# ------------------------------------------------------------------ helpers
def material(name):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    p = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if p is not None and name in PREVIEW:
        col, metal, rough = PREVIEW[name]
        for link in list(p.inputs["Base Color"].links):
            m.node_tree.links.remove(link)
        p.inputs["Base Color"].default_value = col
        p.inputs["Metallic"].default_value = metal
        p.inputs["Roughness"].default_value = rough
        m.diffuse_color = col
    return m


def lathe(bm, prof, segs, mats, m=Matrix.Identity(4), closed=False, cap_end=False, start=0.0):
    """Revolve prof [(r, u)] about the local x axis (u along it), through m. r 0 makes one vertex (a fan)."""
    n = len(prof)
    if isinstance(mats, int):
        mats = [mats] * n
    rings = []
    for r, u in prof:
        if r < 1e-7:
            rings.append([bm.verts.new(m @ Vector((u, 0.0, 0.0)))] * segs)
            continue
        ring = []
        for i in range(segs):
            q = start + 2 * math.pi * i / segs
            ring.append(bm.verts.new(m @ Vector((u, r * math.cos(q), r * math.sin(q)))))
        rings.append(ring)
    pairs = [(j, j + 1) for j in range(n - 1)] + ([(n - 1, 0)] if closed else [])
    for j0, j1 in pairs:
        a, b = rings[j0], rings[j1]
        for i in range(segs):
            i1 = (i + 1) % segs
            vs = []
            for v in (a[i], a[i1], b[i1], b[i]):
                if not any(v is w for w in vs):
                    vs.append(v)
            if len(vs) < 3:
                continue
            try:
                f = bm.faces.new(vs)
            except ValueError:
                continue
            f.material_index = mats[j0]
    if cap_end and prof[-1][0] > 1e-7:
        bm.faces.new(rings[-1]).material_index = mats[-1]
    return rings


def dome(rad, height, base, steps):
    pts = []
    for s in range(steps + 1):
        t = math.radians(90 * s / steps)
        pts.append((max(rad * math.cos(t), rad * .06), base + height * math.sin(t)))
    return pts


def set_mat(verts, mat):
    for f in {f for v in verts for f in v.link_faces}:
        f.material_index = mat


def sphere(bm, centre, radius, useg, vseg, mat):
    got = bmesh.ops.create_uvsphere(bm, u_segments=useg, v_segments=vseg, radius=radius, matrix=Matrix.Translation(centre))
    set_mat(got["verts"], mat)


def cylinder(bm, p0, p1, radius, segs, mat):
    d = p1 - p0
    rot = d.to_track_quat("X", "Y").to_matrix().to_4x4()
    lathe(bm, [(0.0, 0.0), (radius, 0.0), (radius, d.length), (0.0, d.length)], segs, mat, m=Matrix.Translation(p0) @ rot)


def box(bm, lo, hi, mat=0, m=None):
    got = bmesh.ops.create_cube(bm, size=1.0)
    s = Vector(hi) - Vector(lo)
    c = (Vector(hi) + Vector(lo)) / 2
    t = Matrix.Translation(c) @ Matrix.Diagonal((s.x, s.y, s.z, 1))
    if m is not None:
        t = m @ t
    bmesh.ops.transform(bm, matrix=t, verts=got["verts"])
    set_mat(got["verts"], mat)
    return got


def prism_y(bm, outline, y0, y1, mat):
    """An outline [(x, height)] extruded along y from y0 to y1 (the wall's depth)."""
    n = len(outline)
    lo = [bm.verts.new((x, y0, z)) for x, z in outline]
    hi = [bm.verts.new((x, y1, z)) for x, z in outline]
    fs = [bm.faces.new((lo[i], lo[(i + 1) % n], hi[(i + 1) % n], hi[i])) for i in range(n)]
    fs += [bm.faces.new(lo), bm.faces.new(list(reversed(hi)))]
    for f in fs:
        f.material_index = mat


def sweep(bm, section, length, mat=0, m=None):
    """A closed section [(x, z)] swept along local +y from 0 to `length`, through m (rv_v7_mint_model's)."""
    pts = section
    n = len(pts)
    a = [bm.verts.new((x, 0.0, z)) for x, z in pts]
    b = [bm.verts.new((x, length, z)) for x, z in pts]
    fs = [bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i])) for i in range(n)]
    fs += [bm.faces.new(a), bm.faces.new(list(reversed(b)))]
    for f in fs:
        f.material_index = mat
    if m is not None:
        bmesh.ops.transform(bm, matrix=m, verts=a + b)


def add_bm(bm, sub):
    me = bpy.data.meshes.new("_add")
    sub.to_mesh(me)
    sub.free()
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)


def cut_floor(bm, z):
    """Everything below height z goes; each cut is capped (an open shell's - a band's - closed by its chord)."""
    geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
    res = bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-6, plane_co=(0, 0, z), plane_no=(0, 0, 1), clear_inner=True)
    cut = [e for e in res["geom_cut"] if isinstance(e, bmesh.types.BMEdge) and e.is_valid and len(e.link_faces) == 1]
    adj = {}
    for e in cut:
        a, b = e.verts
        adj.setdefault(a, []).append((b, e))
        adj.setdefault(b, []).append((a, e))
    done, made = set(), 0
    for start in list(adj):
        if start in done:
            continue
        comp, stack = {start}, [start]
        while stack:
            v = stack.pop()
            for w, _ in adj[v]:
                if w not in comp:
                    comp.add(w)
                    stack.append(w)
        done |= comp
        if any(len(adj[v]) > 2 for v in comp):
            print("[r1003] cut: a branching rim left open (%d verts)" % len(comp))
            continue
        ends = [v for v in comp if len(adj[v]) == 1]
        cur = ends[0] if ends else next(iter(comp))
        chain, prev, mats = [cur], None, {}
        while True:
            step = [(w, e) for w, e in adj[cur] if w is not prev and w not in chain]
            if not step:
                break
            w, e = step[0]
            mi = e.link_faces[0].material_index
            mats[mi] = mats.get(mi, 0) + 1
            prev, cur = cur, w
            chain.append(cur)
        if len(chain) < 3:
            continue
        try:
            f = bm.faces.new(chain)
        except ValueError:
            continue
        f.material_index = max(mats, key=mats.get) if mats else 0
        made += 1
    return made


def outward(bm):
    """Every connected part turned so that the integral of (p - c) . n over it is positive (rv_d2_vault_dial_model's)."""
    bm.faces.ensure_lookup_table()
    seen = set()
    for f0 in bm.faces:
        if f0.index in seen:
            continue
        stack, part = [f0], []
        seen.add(f0.index)
        while stack:
            f = stack.pop()
            part.append(f)
            for e in f.edges:
                for g in e.link_faces:
                    if g.index not in seen:
                        seen.add(g.index)
                        stack.append(g)
        area = sum(f.calc_area() for f in part)
        c = sum((f.calc_center_median() * f.calc_area() for f in part), Vector()) / max(area, 1e-9)
        if sum((f.calc_center_median() - c).dot(f.normal) * f.calc_area() for f in part) < 0:
            bmesh.ops.reverse_faces(bm, faces=part)
    bm.normal_update()


def finish(name, bm, col, slots, sharp=35.0, origin=None, weld=True):
    if weld:
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    outward(bm)
    rcy_kit.surface_uvs(bm)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    col.objects.link(ob)
    if origin is not None:
        me.transform(Matrix.Translation(-origin))
        ob.location = origin
    for s in slots:
        me.materials.append(material(s))
    for p in me.polygons:
        p.use_smooth = True
    me.set_sharp_from_angle(angle=math.radians(sharp))
    return ob


def tris(obs):
    return sum(len(p.vertices) - 2 for o in obs for p in o.data.polygons)


# ------------------------------------------------------------------ the leaf
def radial(q, back=False):
    """The frame at angle q (rad, from east, anticlockwise as the balcony sees it): local (u, radial, tangential)."""
    return (M_BACK if back else M_FACE) @ Matrix.Rotation(q, 4, "X")


def leaf_body(bm):
    """Plug and plate, one turned solid: the plug's back, its edge, the tapering plug, a gold lip, the plate's back ring, its
    edge with a gold band round it, the D2 dial's front rim (a thick rounded gold band, a groove, a thinner inner band),
    the green face."""
    body = [(0.0, -1.15), (2.88, -1.15), (2.95, -1.12), (3.08, -.72), (3.12, -.68), (3.12, -.65), (3.44, -.65), (3.5, -.61),
            (3.5, -.40), (3.53, -.38), (3.53, -.30), (3.5, -.28), (3.5, -.08), (3.5, .03), (3.48, .1), (3.42, .14), (3.35, .145),
            (3.32, .12), (3.3, .13), (3.24, .12), (3.2, .07), (3.19, 0.0), (0.0, 0.0)]
    mats = [GREEN, GOLD, GREEN, GOLD, GOLD, GREEN, GOLD, GREEN, GOLD, GOLD, GOLD, GREEN] + [GOLD] * 9 + [GREEN, GREEN]
    lathe(bm, body, 96, mats, m=M_FACE)
    for R in (2.0, 1.74):    # the two half-round bands (the D2's 2.51 / 2.27, in from the bolts)
        lathe(bm, [(R + .04, -.01), (R + .04, .012), (R + .028, .04), (R, .05), (R - .028, .04), (R - .04, .012), (R - .04, -.01)],
              80, GOLD, m=M_FACE)


def leaf_front(bm):
    # the rivets between the bands (none at the cut-off foot)
    for i in range(44):
        q = 2 * math.pi * (i + .5) / 44
        if LC.z + 1.87 * math.sin(q) < FLOOR_GAP + .09:
            continue
        lathe(bm, [(.05, -.01)] + dome(.045, .04, 0.0, 2), 6, GOLD, cap_end=True,
              m=M_FACE @ Matrix.Translation((0, 1.87 * math.cos(q), 1.87 * math.sin(q))))
    # the bolt housings: a dark channel between gold rails, a stop at its inner end; a keeper over the rim at its outer end
    # (the locked bolt runs 0.14 into it; drawn in it stands 0.18 clear) with a dark mouth where the bolt goes in
    for a in BOLT_DEG:
        H = radial(math.radians(a))
        box(bm, (-.01, 2.25, -.13), (.02, 3.19, .13), DARK, H)
        for t0, t1 in ((.12, .19), (-.19, -.12)):
            box(bm, (-.01, 2.25, t0), (.07, 3.17, t1), GOLD, H)
        box(bm, (-.01, 2.18, -.19), (.08, 2.25, .19), GOLD, H)
        box(bm, (0.0, 3.18, -.16), (.26, 3.44, .16), GOLD, H)
        box(bm, (.015, 3.172, -.1), (.205, 3.181, .1), DARK, H)
    # a gold kick strip along the cut, between the rim's cut ends
    half = math.sqrt(3.19 ** 2 - (ABOVE - FLOOR_GAP) ** 2)
    box(bm, (LC.x - half, Y0 - .05, FLOOR_GAP), (LC.x + half, Y0 + .01, FLOOR_GAP + .13), GOLD)


def leaf_back(bm):
    """The plug's back: the bolt work - a cam in the middle, a rod out to each bolt's carriage, a band and a row of rivets
    round the edge. Within 0.12 of the back face and 2.85 of the axis (it swings clear of the bore: check)."""
    lathe(bm, [(0.0, -.01), (.72, -.01), (.72, .04), (.7, .06), (.6, .07), (.56, .1), (.3, .1), (.28, .12), (0.0, .12)], 48, GOLD,
          m=M_BACK)
    lathe(bm, [(1.44, -.01), (1.44, .012), (1.428, .04), (1.4, .05), (1.372, .04), (1.36, .012), (1.36, -.01)], 64, GOLD, m=M_BACK)
    for a in BOLT_DEG:
        q = math.radians(a)
        p0 = M_BACK @ Vector((.05, .68 * math.cos(q), .68 * math.sin(q)))
        p1 = M_BACK @ Vector((.05, 2.45 * math.cos(q), 2.45 * math.sin(q)))
        cylinder(bm, p0, p1, .045, 10, GOLD)
        box(bm, (-.01, 2.4, -.12), (.1, 2.7, .12), GOLD, radial(q, back=True))
    for i in range(36):
        q = 2 * math.pi * (i + .5) / 36
        if LC.z + 2.8 * math.sin(q) < FLOOR_GAP + .09:
            continue
        lathe(bm, [(.045, -.01)] + dome(.04, .035, 0.0, 2), 6, GOLD, cap_end=True,
              m=M_BACK @ Matrix.Translation((0, 2.8 * math.cos(q), 2.8 * math.sin(q))))


def leaf_hinge(bm):
    """The knuckles round the post (0.27..0.37, the post 0.25) and their straps onto the face: gold, turning with the leaf."""
    up = Matrix.Rotation(math.radians(-90), 4, "Y")          # local x -> up
    for h0, h1 in KNUCKLES:
        H = h1 - h0
        lathe(bm, [(.27, 0.0), (.34, 0.0), (.37, .03), (.37, H - .03), (.34, H), (.27, H)], 32, GOLD,
              m=Matrix.Translation((0, 0, h0)) @ up, closed=True)
        box(bm, (-1.2, 0.0, h0 + .03), (-.2, Y0 + .05, h1 - .03), GOLD)
        for x in (-1.05, -.8, -.55):
            sphere(bm, Vector((x, 0.0, (h0 + h1) / 2)), .05, 8, 4, GOLD)


def wheel_mesh():
    bm = bmesh.new()
    WR = 1.2
    ell = [(WR + .075 * math.cos(2 * math.pi * k / 12), .17 + .06 * math.sin(2 * math.pi * k / 12)) for k in range(12)]
    lathe(bm, ell, 72, GOLD, m=M_FACE, closed=True)
    for i in range(6):
        q = math.radians(90 + 60 * i)
        d = Vector((0, math.cos(q), math.sin(q)))
        base = Vector((.17, 0, 0))
        cylinder(bm, M_FACE @ (base + d * .45), M_FACE @ (base + d * (WR - .03)), .055, 12, GOLD)
        at = M_FACE @ Matrix.Translation(base + d * .62) @ d.to_track_quat("X", "Y").to_matrix().to_4x4()
        lathe(bm, [(.06, 0.0), (.1, .012), (.105, .07), (.09, .1), (.06, .105)], 12, GOLD, m=at)
        sphere(bm, M_FACE @ (Vector((.15, 0, 0)) + d * 1.27), .13, 16, 8, GOLD)
    hub = [(0.0, -.02), (.6, -.02), (.6, .15), (.59, .21), (.56, .245), (.51, .265), (.31, .265), (.29, .28), (.285, .315),
           (.265, .345), (.23, .35), (.2, .335), (0.0, .31)]
    lathe(bm, hub, 48, GOLD, m=M_FACE)
    return bm


def bolt_mesh(a):
    bm = bmesh.new()
    H = radial(math.radians(a)) @ Matrix.Translation((BOLT_U, 0, 0)) @ Matrix.Rotation(math.radians(90), 4, "Z")
    r = BOLT_RAD
    prof = [(0.0, BOLT_IN), (.045, BOLT_IN + .002), (.07, BOLT_IN + .015), (.082, BOLT_IN + .035), (r, BOLT_IN + .06),
            (r, BOLT_IN + .12), (r + .01, BOLT_IN + .13), (r + .01, BOLT_IN + .17), (r, BOLT_IN + .18), (r, BOLT_OUT), (0.0, BOLT_OUT)]
    lathe(bm, prof, 14, GOLD, m=H)
    return bm


def build_leaf(col):
    bm = bmesh.new()
    leaf_body(bm)
    print("[r1003] floor cut capped:", cut_floor(bm, FLOOR_GAP))
    leaf_front(bm)
    leaf_back(bm)
    swing_pts = [v.co.copy() for v in bm.verts]
    leaf_hinge(bm)
    leaf = finish("RV9 door leaf", bm, col, LEAF_SLOTS)
    wheel = finish("RV9 door wheel", wheel_mesh(), col, LEAF_SLOTS, origin=Vector((LC.x, Y0, LC.z)))
    bolts = []
    for i, a in enumerate(BOLT_DEG):
        bm = bolt_mesh(a)
        c = sum((v.co for v in bm.verts), Vector()) / len(bm.verts)
        b = finish("RV9 door bolt %d" % (i + 1), bm, col, LEAF_SLOTS, origin=c)
        bolts.append(b)
    low = min((o.matrix_basis @ v.co).z for o in [wheel] + bolts for v in o.data.vertices)
    print("[r1003] leaf %d tris, wheel %d, bolts %d; the wheel's and bolts' lowest point %.3f over the floor"
          % (tris([leaf]), tris([wheel]), tris(bolts), low))
    swing_check(swing_pts, "leaf")
    swing_check([o.matrix_basis @ v.co for o in [wheel] + bolts for v in o.data.vertices], "wheel and bolts")
    return leaf, wheel, bolts


def swing_check(pts, what):
    """Each point swung 0..90 deg about the hinge (Unity's +y by -a: x' = x cos a - z sin a, z' = x sin a + z cos a) against
    the door wall round the bore, the hinge's post and its brackets."""
    worst_bore, worst_post, worst_bracket, hits = 9.0, 9.0, 9.0, 0
    for k in range(181):
        a = math.radians(k * .5)
        c, s = math.cos(a), math.sin(a)
        for p in pts:
            x, z, h = p.x * c - p.y * s, p.x * s + p.y * c, p.z
            X, Z = HX + x, HZ + z
            if WALL_Z0 - .005 < Z < WALL_Z1 + .005 and h > -.01:
                room = OPEN_R - math.hypot(X - DOOR_C[0], h - ABOVE)
                worst_bore = min(worst_bore, room)
                if room < 0:
                    hits += 1
            if -.01 < h < HT + .01:
                worst_post = min(worst_post, math.hypot(x, z) - HR)
            if (h < BRACKET_TALL + .01 or HT - BRACKET_TALL - .01 < h < HT + .01) and 0 < z < HA:
                worst_bracket = min(worst_bracket, -BRACKET_W - x)
    print("[r1003] swing %s: room to the bore %.3f, the post %.3f, the brackets %.3f; %d points in the wall"
          % (what, worst_bore, worst_post, worst_bracket, hits))
    return hits


# ------------------------------------------------------------------ the door wall (rv_v8_finale_model.py's wall(), R1003)
def floor_cut_arc(r, n=48):
    cx, cy = DOOR_C
    a0 = math.asin((FLOOR - cy) / r)
    return [(cx + r * math.cos(a0 + (math.pi - 2 * a0) * i / n), cy + r * math.sin(a0 + (math.pi - 2 * a0) * i / n))
            for i in range(n + 1)]


def ring_outline(r0, r1, n=48):
    return floor_cut_arc(r1, n) + list(reversed(floor_cut_arc(r0, n)))


def crown_outline(w=.3, h=.24):
    return [(-w * .42, -h * .5), (w * .42, -h * .5), (w * .42, -h * .15), (w * .5, h * .38), (w * .2, 0), (0, h * .5),
            (-w * .2, 0), (-w * .5, h * .38), (-w * .42, -h * .15)]


def drop_wall_backs(bm):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    gone = [f for f in bm.faces if (abs(f.calc_center_median().y - WALL_Z0) < 2e-3 and f.normal.y > .9)
            or (abs(f.calc_center_median().y - WALL_Z1) < 2e-3 and f.normal.y < -.9)]
    bmesh.ops.delete(bm, geom=gone, context="FACES")


RING_IN, RING_OUT, RING_BOLT = OPEN_R, 3.75, 3.47
SQUARE = 4.9
LAMP_Y = FLOOR + ABOVE + OPEN_R + 1.0       # RoyalVaultBuilder.Cues: DoorLampOver 1 over the bore
COUNT_X, COUNT_Y = 5.9, FLOOR + 2.4         # DoorCountdownX, DoorCountdownY


def wall(col):
    """The door wall's two faces: green vault steel round the round bore, a gold frame ring (3.2 .. 3.75; on the south 5 + 2 cm
    proud, its bolts 8.5 cm: the leaf's back stands 10 cm off) on each face; on the south a gold square frame round it with
    crown plaques in its upper corners, the lamps' gold tubes in its parted top bar and a small round plate over them, blank
    plaques behind the countdown numbers; a gold skirting and cornice; the sill's marble; the hinge's post and brackets."""
    bm, soft = bmesh.new(), bmesh.new()
    arc = floor_cut_arc(OPEN_R, 40)
    outline = [(-WALL_X, FLOOR)] + list(reversed(arc)) + [(WALL_X, FLOOR), (WALL_X, WALL_TOP), (-WALL_X, WALL_TOP)]
    prism_y(bm, outline, WALL_Z0, WALL_Z1, 0)
    box(bm, (-WALL_X, WALL_Z0, -9.0), (WALL_X, WALL_Z1, FLOOR - 1.0), 0)
    for x0, x1 in ((-WALL_X, -OPEN_R), (OPEN_R, WALL_X)):
        box(bm, (x0, WALL_Z0, FLOOR - 1.0), (x1, WALL_Z1, FLOOR - .012), 0)
    box(bm, (-OPEN_R + .03, WALL_Z0, FLOOR - 1.0), (OPEN_R - .03, WALL_Z1, FLOOR - .004), 2)
    chord = math.sqrt(OPEN_R ** 2 - ABOVE ** 2)
    for x0, x1 in ((-chord - .05, -chord + .12), (chord - .12, chord + .05)):
        box(bm, (x0, WALL_Z0, FLOOR - .02), (x1, WALL_Z1, FLOOR + .008), 1)
    ring_floor = math.sqrt(RING_OUT ** 2 - ABOVE ** 2)
    for zf, out in ((WALL_Z0, -1), (WALL_Z1, 1)):
        za, zb = (zf - .05, zf) if out < 0 else (zf, zf + .05)
        prism_y(bm, ring_outline(RING_IN, RING_OUT, 40), za, zb, 1)
        prism_y(bm, ring_outline(3.32, 3.62, 40), za - .02 if out < 0 else zb, za if out < 0 else zb + .02, 1)
        for i in range(21):
            a = math.radians(-22 + 224 * i / 20)
            x, y = DOOR_C[0] + RING_BOLT * math.cos(a), DOOR_C[1] + RING_BOLT * math.sin(a)
            if y < FLOOR + .1:
                continue
            got = bmesh.ops.create_uvsphere(soft, u_segments=6, v_segments=3, radius=.04,
                                            matrix=Matrix.Translation((x, zf + out * .045, y)))
            set_mat(got["verts"], 1)
        for x0, x1 in ((-WALL_X, -ring_floor - .05), (ring_floor + .05, WALL_X)):
            box(bm, (x0, min(zf, zf + out * .03), FLOOR - .012), (x1, max(zf, zf + out * .03), FLOOR + .18), 1)
        box(bm, (-WALL_X, min(zf, zf + out * .06), WALL_TOP - .35), (WALL_X, max(zf, zf + out * .06), WALL_TOP), 1)
    # the south face's square frame of stepped gold bars (0.45 wide, 0.2 proud), its corner blocks, crown plaques
    zs, s, top = WALL_Z0, SQUARE, DOOR_C[1] + SQUARE
    bar = [(0, 0), (0, .12), (.05, .17), (.12, .2), (.33, .2), (.4, .15), (.45, .08), (.45, 0)]

    def frame_bar(start, along, across, length):
        X, Y = Vector(across), Vector(along)
        Z = X.cross(Y)
        m = Matrix(((X.x, Y.x, Z.x, start[0]), (X.y, Y.y, Z.y, zs), (X.z, Y.z, Z.z, start[1]), (0, 0, 0, 1)))
        sweep(bm, bar, length, 1, m)
    frame_bar((-s, FLOOR), (0, 0, 1), (1, 0, 0), top - FLOOR)
    frame_bar((s, top), (0, 0, -1), (-1, 0, 0), top - FLOOR)
    frame_bar((-s + .45, top), (1, 0, 0), (0, 0, -1), s - 1.55 - .45)
    frame_bar((1.55, top), (1, 0, 0), (0, 0, -1), s - 1.55 - .45)
    for cx, cy in ((-s + .22, top - .22), (s - .22, top - .22), (-s + .22, FLOOR + .3), (s - .22, FLOOR + .3)):
        box(bm, (cx - .34, zs - .27, cy - .34), (cx + .34, zs, cy + .34), 1)
        box(bm, (cx - .24, zs - .31, cy - .24), (cx + .24, zs - .27, cy + .24), 1)
    for sx in (-1, 1):
        cx, cy = sx * (s - 1.0), top - 1.0
        box(bm, (cx - .48, zs - .06, cy - .44), (cx + .48, zs, cy + .44), 1)
        box(bm, (cx - .4, zs - .09, cy - .36), (cx + .4, zs - .06, cy + .36), 0)
        prism_y(bm, [(cx + x * 1.5, cy - .02 + y * 1.5) for x, y in crown_outline(.38, .3)], zs - .16, zs - .09, 1)
        for x, y in ((-.285, .17), (0, .245), (.285, .17)):
            got = bmesh.ops.create_uvsphere(soft, u_segments=8, v_segments=4, radius=.05,
                                            matrix=Matrix.Translation((cx + x, zs - .13, cy + y)))
            set_mat(got["verts"], 1)
    # the countdown lamps' gold tubes (the cue lamps 0.6 round, 3 cm out: the tubes 5..15 cm out, a dark back 2 cm out)
    box(bm, (-1.55, zs - .012, LAMP_Y - .5), (1.55, zs, top), 1)
    for x in (-.9, 0.0, .9):
        lathe(soft, [(.33, 0.0), (.33, .13), (.36, .15), (.43, .15), (.45, .13), (.45, 0.0)], 20, 1,
              m=Matrix.Translation((x, zs, LAMP_Y)) @ Matrix.Rotation(math.radians(-90), 4, "Z"), closed=True)
        got = bmesh.ops.create_circle(soft, cap_ends=True, segments=20, radius=.325,
                                      matrix=Matrix.Translation((x, zs - .02, LAMP_Y)) @ Matrix.Rotation(math.radians(-90), 4, "X"))
        set_mat(got["verts"], 3)
    # a small round plate over the lamps (the old countdown plate's), a ring of beads
    pc = Vector((0, zs, 16.62))
    lathe(soft, [(0.0, 0.0), (.6, 0.0), (.6, .03), (.59, .07), (.56, .095), (.52, .085), (.5, .06), (.49, .05), (0.0, .05)],
          40, 1, m=Matrix.Translation(pc) @ Matrix.Rotation(math.radians(-90), 4, "Z"))
    for i in range(20):
        a = 2 * math.pi * i / 20
        got = bmesh.ops.create_uvsphere(soft, u_segments=6, v_segments=3, radius=.03,
                                        matrix=Matrix.Translation(pc + Vector((.44 * math.cos(a), -.055, .44 * math.sin(a)))))
        set_mat(got["verts"], 1)
    # the blank displays behind the countdown numbers (the cues 5 cm out at x -+5.9, 2.4 over the floor)
    for sx in (-1, 1):
        cx = sx * COUNT_X
        box(bm, (cx - .6, zs - .02, COUNT_Y - .55), (cx + .6, zs, COUNT_Y + .6), 3)
        for lo, hi in (((cx - .7, COUNT_Y - .65), (cx + .7, COUNT_Y - .55)), ((cx - .7, COUNT_Y + .6), (cx + .7, COUNT_Y + .7)),
                       ((cx - .7, COUNT_Y - .55), (cx - .6, COUNT_Y + .6)), ((cx + .6, COUNT_Y - .55), (cx + .7, COUNT_Y + .6))):
            box(bm, (lo[0], zs - .04, lo[1]), (hi[0], zs, hi[1]), 1)
    # the hinge (RoyalVaultBuilder.Finale's DoorHinge): the post, green between gold base and finial, gold collars where the
    # brackets hold it; the brackets green boxes back to the wall with a gold band round each
    up = Matrix.Translation((HX, HZ, FLOOR)) @ Matrix.Rotation(math.radians(-90), 4, "Y")
    post = [(0.0, 0.0), (.36, 0.0), (.36, .1), (.32, .14), (.29, .14), (.29, .2), (.25, .24), (.25, HT - .22), (.29, HT - .18),
            (.29, HT - .12), (.33, HT - .08), (.33, HT), (.28, HT + .04)] + dome(.24, .2, HT + .04, 4)[1:] + [(0.0, HT + .24)]
    mats = [1] * 6 + [0] + [1] * (len(post) - 7)
    lathe(soft, post, 32, mats, m=up)
    for h0, h1 in ((.14, BRACKET_TALL), (HT - BRACKET_TALL, HT - .22)):
        lathe(soft, [(.25, 0.0), (.3, 0.0), (.3, h1 - h0), (.25, h1 - h0)], 32, 1, m=up @ Matrix.Translation((h0, 0, 0)), closed=True)
    for h0 in (0.0, HT - BRACKET_TALL):
        box(bm, (HX - BRACKET_W, HZ, FLOOR + h0), (HX + BRACKET_E, WALL_Z0, FLOOR + h0 + BRACKET_TALL), 0)
        mid = FLOOR + h0 + BRACKET_TALL / 2
        box(bm, (HX - BRACKET_W - .02, HZ + .2, mid - .07), (HX + BRACKET_E + .02, WALL_Z0, mid + .07), 1)
    for b_ in (bm, soft):
        drop_wall_backs(b_)
    ob = finish("RV8 wall", bm, col, WALL_SLOTS, sharp=40.0, weld=False)
    bev = ob.modifiers.new("Bevel", "BEVEL")
    bev.width, bev.segments, bev.limit_method, bev.angle_limit = .01, 1, "ANGLE", math.radians(40)
    bev.harden_normals = True
    w = ob.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
    w.keep_sharp = True
    rnd = finish("RV8 wall round", soft, col, WALL_SLOTS, sharp=50.0, weld=False)
    return [ob, rnd]


# ------------------------------------------------------------------ the shipped models, edited
def import_fbx(name, col):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, name), axis_forward="-Z", axis_up="Y")
    got = [o for o in bpy.data.objects if o not in before]
    bpy.context.view_layer.update()
    obs = []
    for o in got:
        if o.type != "MESH":
            bpy.data.objects.remove(o)
            continue
        o.data.transform(o.matrix_world)
        o.parent = None
        o.matrix_world = Matrix.Identity(4)
        for c in o.users_collection:
            c.objects.unlink(o)
        col.objects.link(o)
        for i, m in enumerate(o.data.materials):
            if m is not None:
                base = m.name
                if len(base) > 4 and base[-4] == "." and base[-3:].isdigit():
                    base = base[:-4]
                o.data.materials[i] = material(base)
        obs.append(o)
    return {o.name: o for o in obs}


def parts(me):
    """Connected vertex sets of a mesh: lists of vertex indices."""
    link = [[] for _ in me.vertices]
    for e in me.edges:
        a, b = e.vertices
        link[a].append(b)
        link[b].append(a)
    seen, out = bytearray(len(me.vertices)), []
    for v0 in range(len(me.vertices)):
        if seen[v0]:
            continue
        seen[v0] = 1
        stack, part = [v0], []
        while stack:
            v = stack.pop()
            part.append(v)
            for w in link[v]:
                if not seen[w]:
                    seen[w] = 1
                    stack.append(w)
        out.append(part)
    return out


def renormal(o, keep=("RV | gold_coin",)):
    """After the vertices moved: metre UVs again (the decal slots keep theirs), the custom normals dropped, shading from the
    angle (30) and the weighted normals the kit's bevel gave."""
    me = o.data
    keep_idx = {i for i, m in enumerate(me.materials) if m is not None and m.name in keep}
    kept = {}
    if me.uv_layers:
        uv = me.uv_layers[0].data
        for p in me.polygons:
            if p.material_index in keep_idx:
                kept[p.index] = [tuple(uv[li].uv) for li in p.loop_indices]
    bm = bmesh.new()
    bm.from_mesh(me)
    rcy_kit.surface_uvs(bm)
    bm.to_mesh(me)
    bm.free()
    if kept:
        uv = me.uv_layers[0].data
        for pi, uvs in kept.items():
            for li, u in zip(me.polygons[pi].loop_indices, uvs):
                uv[li].uv = u
    if "custom_normal" in me.attributes:
        me.attributes.remove(me.attributes["custom_normal"])
    for p in me.polygons:
        p.use_smooth = True
    me.set_sharp_from_angle(angle=math.radians(30))
    w = o.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
    w.keep_sharp = True


def slope_old(y):
    return TERRACE + (FLOOR - TERRACE) * min(max((y - RAMP_Z0) / (RAMP_OLD - RAMP_Z0), 0.0), 1.0)


def slope_new(y):
    return TERRACE + (FLOOR - TERRACE) * min(max((y - RAMP_Z0) / (RAMP_NEW - RAMP_Z0), 0.0), 1.0)


def squeeze(y):
    """The ramp's run: kept before its foot, 3/4 along the slope, 3 m south past its old top."""
    if y <= RAMP_Z0:
        return y
    if y >= RAMP_OLD:
        return y - (RAMP_OLD - RAMP_NEW)
    return RAMP_Z0 + (y - RAMP_Z0) * SQUEEZE


def edit_finale(obs):
    floors = obs["RV8 floors"]
    me = floors.data
    moved = {"rails": 0, "medallion": 0, "slab": 0}
    for part in parts(me):
        ys = [me.vertices[i].co.y for i in part]
        y0, y1 = min(ys), max(ys)
        if y0 > 179.0:
            continue                                    # the runout
        if y1 < 173.2:                                  # the south rails (172.55..172.95)
            for i in part:
                me.vertices[i].co.y -= 3.0
            moved["rails"] += 1
        elif y0 > 173.5:                                # the crown medallion (175.65 -> 174.15, the builder's crown circle)
            for i in part:
                me.vertices[i].co.y -= 1.5
            moved["medallion"] += 1
        else:                                           # the slab and its band: the south end 3 m on
            for i in part:
                if me.vertices[i].co.y < 175.0:
                    me.vertices[i].co.y -= 3.0
            moved["slab"] += 1
    print("[r1003] balcony parts moved:", moved)
    renormal(floors)
    for n in ("RV8 wall", "RV8 wall round"):
        bpy.data.objects.remove(obs.pop(n))


def edit_mint(obs):
    ramp = obs["RV7 ramp"].data
    for v in ramp.vertices:
        v.co.y = squeeze(v.co.y)
    renormal(obs["RV7 ramp"])
    frames = obs["RV7 ramp frames"].data
    for v in frames.vertices:                         # moved 3 m south whole, sheared onto the new slope
        y = v.co.y
        v.co.z += slope_new(y - 3.0) - slope_old(y)
        v.co.y = y - 3.0
    renormal(obs["RV7 ramp frames"])
    grate = obs["RV7 grate"].data
    for v in grate.vertices:
        v.co.z += slope_new(v.co.y) - slope_old(v.co.y)
    renormal(obs["RV7 grate"])
    ledges = obs["RV7 ledges"].data
    for part in parts(ledges):
        ys = [ledges.vertices[i].co.y for i in part]
        y0, y1 = min(ys), max(ys)
        if y1 - y0 > 2.0:                             # a ledge's slab: squeezed
            for i in part:
                ledges.vertices[i].co.y = squeeze(ledges.vertices[i].co.y)
        else:                                         # a pier: moved whole with its middle
            d = squeeze((y0 + y1) / 2) - (y0 + y1) / 2
            for i in part:
                ledges.vertices[i].co.y += d
    renormal(obs["RV7 ledges"])
    # the props on the ledges (each ledge's old start 162.37 / 167.37, 4.06 long -> 3.045): the chest at the ledge's start,
    # the two straight bar piles and the turned one after it, all whole, fitted in (the outer pile 0.1 further out)
    for name, o in obs.items():
        if not name.startswith(("RV7 chest", "RV7 bars")):
            continue
        me = o.data
        xs = [v.co.x for v in me.vertices]
        ys = [v.co.y for v in me.vertices]
        cy = (min(ys) + max(ys)) / 2
        start_old = 162.37 if cy < 167.0 else 167.37
        start_new = squeeze(start_old)
        ax = min(abs(min(xs)), abs(max(xs)))
        if name.startswith("RV7 chest"):
            rel, dx = .58, 0.0
        elif ax > 6.5:                                 # the outer pile (|x| 6.8..7.4)
            rel, dx = 1.72, .1
        elif max(ys) - min(ys) > .9:                   # the turned pile
            rel, dx = 2.48, 0.0
        else:                                          # the inner straight pile
            rel, dx = 1.62, 0.0
        sx = 1.0 if min(xs) > 0 else -1.0
        d = Vector((sx * dx, start_new + rel - cy, 0.0))
        me.transform(Matrix.Translation(d))
        print("[r1003] %-14s y %.2f..%.2f -> %.2f..%.2f" % (name, min(ys), max(ys), min(ys) + d.y, max(ys) + d.y))


# ------------------------------------------------------------------ build, stills, export
def collection(name):
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    return col


def export(col, path):
    meshes = [o for o in col.objects if o.type == "MESH"]
    tri = []
    for o in meshes:
        tm = o.modifiers.new("export triangulate", "TRIANGULATE")
        tm.quad_method, tm.ngon_method, tm.keep_custom_normals = "BEAUTY", "BEAUTY", True
        tri.append((o, tm))
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.hide_set(False)
        o.hide_render = False
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
                             bake_anim=False, use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False,
                             path_mode="AUTO", embed_textures=False, colors_type="LINEAR")
    for o, tm in tri:
        o.modifiers.remove(tm)
    print("[r1003] exported", path, len(meshes), "objects", tris(meshes), "tris")


def studio(scene, world=(.55, .5, .45)):
    for e in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "CYCLES"):
        try:
            scene.render.engine = e
            break
        except TypeError:
            continue
    w = bpy.data.worlds.new("w")
    scene.world = w
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs["Color"].default_value = (*world, 1)
    bg.inputs["Strength"].default_value = 1.0
    scene.view_settings.view_transform = "Standard"
    for name, rot, energy in (("sun", (50, 0, 160), 3.5), ("fill", (60, 0, 20), 1.2)):
        ld = bpy.data.lights.new(name, "SUN")
        ld.energy = energy
        lo = bpy.data.objects.new(name, ld)
        scene.collection.objects.link(lo)
        lo.rotation_euler = [math.radians(a) for a in rot]
    for name, loc, energy, size in (("key", (-4, 168, 16), 6000, 6), ("lamp", (6, 172, 13), 3000, 4)):
        ld = bpy.data.lights.new(name, "AREA")
        ld.energy, ld.size = energy, size
        lo = bpy.data.objects.new(name, ld)
        scene.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = (Vector((0, 178, 11)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()


def shoot(scene, name, loc, look, lens=30, res=(1280, 720)):
    cam = scene.camera
    if cam is None:
        cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
        scene.collection.objects.link(cam)
        scene.camera = cam
    cam.location = loc
    cam.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = lens
    cam.data.clip_end = 500
    scene.render.resolution_x, scene.render.resolution_y = res
    os.makedirs(STILLS, exist_ok=True)
    scene.render.filepath = os.path.join(STILLS, name + ".png")
    bpy.ops.render.render(write_still=True)
    print("[r1003] still", scene.render.filepath)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    door = collection("RvVaultDoor")
    leaf, wheel, bolts = build_leaf(door)
    finale = collection("RvFinale")
    fin = import_fbx("RvFinale_r992.fbx", finale)
    edit_finale(fin)
    wall(finale)
    mint = collection("RvMint")
    mn = import_fbx("RvMint_r992.fbx", mint)
    edit_mint(mn)
    print("[r1003] RvFinale %d tris, RvMint %d tris" % (tris(finale.objects), tris(mint.objects)))
    leaf_objs = [leaf, wheel] + bolts
    rest = {o: o.matrix_basis.copy() for o in leaf_objs}
    if "export" in ARGS:
        export(door, os.path.join(MODELS, "Finale", "RvVaultDoor.fbx"))
        export(finale, os.path.join(MODELS, "Finale", "RvFinale.fbx"))
        export(mint, os.path.join(MODELS, "Mint", "RvMint.fbx"))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rv_vault_leaf.blend"))
    if "stills" in ARGS:
        scene = bpy.context.scene
        studio(scene)
        def pose(deg):
            m = Matrix.Translation((HX, HZ, FLOOR)) @ Matrix.Rotation(math.radians(deg), 4, "Z")
            for o in leaf_objs:
                o.matrix_basis = m @ rest[o]
        pose(0)
        shoot(scene, "door_shut_balcony", (0.5, 167.0, 12.3), (0.3, 178.4, 11.4), lens=28)
        shoot(scene, "door_shut_close", (-2.5, 172.0, 11.4), (-.2, 178.0, 11.2), lens=30)
        pose(45)
        shoot(scene, "door_half_balcony", (-1.5, 167.0, 12.3), (1.0, 176.0, 11.0), lens=24)
        pose(90)
        shoot(scene, "door_open_balcony", (-1.5, 167.0, 12.3), (1.0, 176.0, 11.0), lens=24)
        shoot(scene, "door_open_back", (-3.5, 171.0, 11.2), (2.8, 174.5, 11.0), lens=24)
        shoot(scene, "door_open_hinge", (7.0, 171.5, 13.0), (3.3, 175.5, 11.0), lens=24)
        pose(0)
        shoot(scene, "ramp_side", (24.0, 166.0, 15.0), (0.0, 168.0, 9.0), lens=28)
        shoot(scene, "ramp_down", (0.0, 154.0, 16.0), (0.0, 170.0, 9.5), lens=24)
        shoot(scene, "balcony_top", (0.0, 172.0, 42.0), (0.0, 172.5, 9.6), lens=30)


main()
