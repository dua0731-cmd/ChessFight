# Rook emote preview: panic (paid) "와르르" - Docs/Project/EMOTE_SCRIPTS_ROOK.md section 3.4.
#
#   blender -b --factory-startup --python build_crumble.py -- <stills|video|blend> [out_dir] [views]
#
# The rook cracks, hides the cracks with its hands, loses a battlement, falls apart into a pile of bricks and is then
# rebuilt as if the film ran backwards. Devices and effects are simple stand-ins.
#
# Body swap: the tower is a 24-sided lathe shape, so it is rebuilt here from 29 solid bricks that use the rook's own
# material (all UVs on one body texel). Eyes, cheeks, hands, arms and feet are cut out of the rook mesh as loose
# parts. Assembled, they look like the rook; R.key_rook_visible switches between the two.

import math, os, random, sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rook_common as rc

import bmesh, bpy
from mathutils import Matrix, Quaternion, Vector

NAME = "rook_crumble"
LENGTH = 6.0

R = rc.setup(NAME)
rnd = random.Random(11)

# ------------------------------------------------------------------ beats (seconds)
T_STARTLE = 0.10      # spring up, "!"
T_CRACK1 = 0.30
T_SLAP1 = 0.84
T_CRACK2 = 1.04
T_SLAP2 = 1.24
T_LOOK = 1.34         # glance left / right
T_LOOSE = 1.90        # a battlement comes loose (the body swap happens here, hidden by the jolt)
T_LAND = 2.18         # it hits the floor
T_WEB = 2.36          # cracks spread over the whole body
T_HOLD = 2.78         # dead still
T_FALL = 2.88         # collapse
T_TOK = 3.42          # the last piece lands on top
T_HAND = 3.70         # a hand comes out of the pile
T_REWIND = 4.24
T_FIRST = 4.40        # first brick snaps back
T_DONE = 5.08         # last brick (the battlement, upside down) + flash
T_TAP = 5.48          # slap on the own flank
T_FIXED = 5.72        # the battlement lands the right way up -> real rook again


def track(t, keys):
    """keys = [(time, value[, ease])]; value number or tuple. ease of a key = how we ARRIVE at it."""
    if t <= keys[0][0]:
        return keys[0][1]
    for a, b in zip(keys, keys[1:]):
        if t <= b[0]:
            u = (t - a[0]) / (b[0] - a[0])
            e = b[2] if len(b) > 2 else "s"
            if e == "out":          # fast start, soft end
                u = 1 - (1 - u) ** 3
            elif e == "in":         # accelerates into a dead stop
                u = u ** 2.2
            elif e == "lin":
                pass
            elif e == "back":       # overshoots a little then sits
                v = u - 1
                u = 1 + v * v * (2.7 * v + 1.7)
            else:
                u = rc.smooth(u)
            if isinstance(a[1], tuple):
                return tuple(x + (y - x) * u for x, y in zip(a[1], b[1]))
            return a[1] + (b[1] - a[1]) * u
    return keys[-1][1]


REST_H = (rc.HAND_REST[0], rc.HAND_REST[1], rc.HAND_REST[2])
UP_H = (0.40, 0.04, 0.80)            # both hands flung up
COVER_R = (0.240, 0.198, 0.465)      # on the right flank crack
COVER_L = (0.200, 0.238, 0.465)      # on the left flank crack

HAND_R = [(0.0, REST_H), (0.07, (0.33, 0.02, 0.45)), (0.19, UP_H, "back"), (0.68, UP_H),
          (0.76, (0.47, 0.10, 0.60), "out"), (T_SLAP1, COVER_R, "in"), (2.78, COVER_R), (2.88, COVER_R),
          (5.08, REST_H), (5.34, REST_H), (5.42, (0.47, 0.03, 0.58), "out"), (T_TAP, (0.300, 0.075, 0.520), "in"),
          (5.58, (0.300, 0.075, 0.520)), (5.76, REST_H), (LENGTH, REST_H)]
HAND_L = [(0.0, REST_H), (0.07, (0.33, 0.02, 0.45)), (0.19, UP_H, "back"), (0.78, UP_H), (1.00, (0.40, 0.05, 0.70)),
          (1.15, (0.45, 0.14, 0.62), "out"), (T_SLAP2, COVER_L, "in"), (2.88, COVER_L), (5.08, REST_H),
          (5.70, REST_H), (5.82, (0.34, 0.04, 0.44)), (LENGTH, REST_H)]

SQUASH = [(0.0, 0.0), (0.08, 0.13, "out"), (0.17, -0.17, "out"), (0.25, -0.12), (0.72, -0.12),
          (T_SLAP1, 0.07, "in"), (0.96, -0.015), (1.04, 0.0), (1.09, -0.06, "out"), (T_SLAP2, 0.07, "in"),
          (1.36, 0.0), (1.89, 0.0), (1.94, -0.07, "out"), (2.02, 0.0), (2.62, 0.0), (T_HOLD, 0.03), (2.88, 0.05),
          (5.07, 0.0), (T_DONE + 0.03, 0.09, "out"), (5.20, -0.05), (5.30, 0.0), (T_TAP, 0.0),
          (5.52, 0.06, "out"), (5.62, 0.0), (T_FIXED, 0.0), (5.76, 0.08, "out"), (5.90, 0.06), (LENGTH, 0.0)]


# ---- Mixamo clips already in the repo (read only): only the TIMING CURVE is taken, as whole-body motion
MIXAMO = os.path.join(rc.REPO, "ArtSource", "Emotes", "Pawn", "Mixamo")


def mixamo_curve(clip, f0, f1, bone, what):
    """Samples one value of a clip on frames f0..f1: what = "height" of the bone or "yaw" of the bone (degrees)."""
    before, acts = set(bpy.data.objects), set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=os.path.join(MIXAMO, clip + ".fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == 'ARMATURE')
    pb = arm.pose.bones["mixamorig:" + bone]
    out = []
    for f in range(f0, f1 + 1):
        bpy.context.scene.frame_set(f)
        if what == "height":
            out.append((arm.matrix_world @ pb.head).z)
        else:
            now = (arm.matrix_world @ pb.matrix).to_3x3().normalized()
            rest = (arm.matrix_world @ pb.bone.matrix_local).to_3x3().normalized()
            v = now @ rest.inverted() @ Vector((0, -1, 0))
            out.append(math.degrees(math.atan2(v.x, -v.y)))
    for o in new:
        bpy.data.objects.remove(o, do_unlink=True)
    for a in set(bpy.data.actions) - acts:
        bpy.data.actions.remove(a)
    bpy.context.scene.render.fps = rc.FPS
    return out


def at(curve, u):
    """curve read at 0..1 (0 outside)."""
    if u < 0.0 or u > 1.0:
        return 0.0
    x = u * (len(curve) - 1)
    i = min(int(x), len(curve) - 2)
    return curve[i] + (curve[i + 1] - curve[i]) * (x - i)


_jump = mixamo_curve("StartleJump_JumpingJacks", 1, 16, "Hips", "height")
JUMP = [(z - _jump[0]) for z in _jump]
JUMP = [(z - JUMP[-1] * i / (len(JUMP) - 1)) for i, z in enumerate(JUMP)]       # end back on the floor
JUMP = [max(0.0, z) / max(JUMP) for z in JUMP]
_look = mixamo_curve("LookAround_Nervously", 1, 133, "Head", "yaw")
LOOK = [(y / max(_look) if y > 0 else y / -min(_look)) for y in _look]           # -1 .. 1, ends at 0
LOOK[0] = LOOK[-1] = 0.0
bpy.context.scene.frame_set(1)


def body(t):
    up = (0.09 * at(JUMP, (t - 0.07) / 0.26) + rc.hop(t, 1.05, 1.17, 0.025)
          + rc.hop(t, 1.90, 2.00, 0.02))
    x = 0.0
    # glance left - hold - whip right - hold - back: Mixamo "Look Around Nervously" head yaw, on the whole tower.
    # The clip's slow middle part (frames 88..133) is squeezed into the last sixth.
    u = track(t, [(T_LOOK, 0.0), (1.80, 88 / 132.0, "lin"), (1.89, 1.0, "lin")])
    yaw = 18.0 * at(LOOK, u) if T_LOOK < t < 1.89 else 0.0
    tilt_fwd =track(t, [(0.0, 0.0), (0.08, 3.0), (0.18, -6.0), (0.72, -6.0), (0.86, 0.0), (2.20, 0.0),
                         (2.36, 15.0, "back"), (2.56, 15.0), (2.70, 0.0), (5.14, 0.0), (5.24, -5.0, "back"),
                         (5.36, -5.0), (5.46, 0.0), (5.72, 0.0), (5.84, 4.0), (LENGTH, 0.0)])
    tilt_side = 3.0 * rc.settle(t, T_SLAP1, 6.0, 10.0) - 3.0 * rc.settle(t, T_SLAP2, 6.0, 10.0)
    tilt_side += -5.0 * rc.settle(t, T_CRACK2, 4.0, 9.0) + 4.0 * rc.settle(t, T_TAP, 5.5, 9.0)
    # cracking: a tremble that grows, then a dead stop before the fall
    if T_WEB <= t < T_HOLD:
        k = (t - T_WEB) / (T_HOLD - T_WEB)
        x += 0.016 * k * (1 if int(t * 30) % 2 else -1)
    if T_CRACK1 <= t < T_CRACK1 + 0.10:
        x += 0.010 * (1 if int(t * 30) % 2 else -1)
    squash = track(t, SQUASH)
    pivot = (0.0, 0.26) if tilt_fwd > 0.5 else (0.0, -0.2) if tilt_fwd < -0.5 else (0.0, 0.0)
    return rc.Body(x=x, up=up, yaw=yaw, tilt_fwd=tilt_fwd, tilt_side=tilt_side, pivot=pivot, squash=squash,
                   hands={"L": track(t, HAND_L), "R": track(t, HAND_R)})


R.bake(body, LENGTH)


def bm_of(t):
    return R.body_at(R.f(t)).matrix()


F0, F_END = 1, R.total


def frames(a, b):
    return range(R.f(a), R.f(b) + 1)


def show_between(obj, a, b):
    """Visible from time a (inclusive) to time b (exclusive)."""
    rc.key_show(obj, F0, False)
    rc.key_show(obj, R.f(a), True)
    rc.key_show(obj, R.f(b), False)


# ------------------------------------------------------------------ the rook's own colour
rook_me = R.mesh.data
rook_bm = bmesh.new()
rook_bm.from_mesh(rook_me)
rook_bm.verts.ensure_lookup_table()


def find_islands():
    seen, out = set(), []
    for v in rook_bm.verts:
        if v.index in seen:
            continue
        stack, comp = [v], []
        seen.add(v.index)
        while stack:
            a = stack.pop()
            comp.append(a.index)
            for e in a.link_edges:
                b = e.other_vert(a)
                if b.index not in seen:
                    seen.add(b.index)
                    stack.append(b)
        out.append(comp)
    return out


ISLANDS = []
names = {g.index: g.name.split(":")[-1] for g in R.mesh.vertex_groups}
for comp in find_islands():
    pts = [R.mesh.matrix_world @ rook_me.vertices[i].co for i in comp]
    g = rook_me.vertices[comp[0]].groups
    gname = names[max(g, key=lambda e: e.weight).group] if len(g) else ""
    c = sum(pts, Vector()) / len(pts)
    ISLANDS.append({"verts": set(comp), "n": len(comp), "c": c, "g": gname})
tower = max((i for i in ISLANDS if i["c"].z > 0.3 and abs(i["c"].x) < 0.03), key=lambda i: max(
    (R.mesh.matrix_world @ rook_me.vertices[k].co).z for k in i["verts"]))


def body_uv():
    """UV of one plain stone polygon on the back of the tower."""
    uv = rook_me.uv_layers.active.data
    best, best_uv = 9e9, (0.5, 0.5)
    for p in rook_me.polygons:
        if p.vertices[0] not in tower["verts"]:
            continue
        c = R.mesh.matrix_world @ p.center
        d = (c - Vector((0.0, 0.25, 0.6))).length
        if d < best:
            loops = [uv[i].uv for i in p.loop_indices]
            best, best_uv = d, (sum(u.x for u in loops) / len(loops), sum(u.y for u in loops) / len(loops))
    return best_uv


BODY_UV = body_uv()


def sample_albedo(uv):
    b = rc.bsdf(R.material)
    node = b.inputs["Base Color"].links[0].from_node
    img = node.image
    w, h = img.size
    x, y = int(uv[0] % 1 * (w - 1)), int(uv[1] % 1 * (h - 1))
    i = (y * w + x) * 4
    px = img.pixels[i:i + 3]

    def lin(v):
        return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    return tuple(lin(v) for v in px)


STONE_COL = sample_albedo(BODY_UV)
CUT = rc.mat("CutStone", tuple(c * 0.48 for c in STONE_COL), 0.95)

# ------------------------------------------------------------------ bricks
PROFILE = [(0.12, .305), (0.122, .315), (0.126, .325), (0.137, .341), (0.141, .343), (0.244, .319), (0.279, .285),
           (0.332, .277), (0.359, .255), (0.853, .229), (0.881, .228), (0.919, .285), (1.035, .292)]


def radius_at(z):
    if z <= PROFILE[0][0]:
        return PROFILE[0][1]
    for (z0, r0), (z1, r1) in zip(PROFILE, PROFILE[1:]):
        if z <= z1:
            return r0 + (r1 - r0) * (z - z0) / (z1 - z0)
    return PROFILE[-1][1]


def outer(z0, z1):
    return [(radius_at(z0), z0)] + [(r, z) for z, r in PROFILE if z0 < z < z1] + [(radius_at(z1), z1)]


class Part:
    """A loose part. rest = its centre in the standing rook; local mesh is centred there."""

    def __init__(self, obj, rest, name):
        self.obj, self.rest, self.name = obj, Vector(rest), name
        self.local = [v.co.copy() for v in obj.data.vertices]

    def floor_lift(self, m):
        """Raises a world matrix so the part never sinks into the floor."""
        low = min((m @ v).z for v in self.local)
        return Matrix.Translation((0, 0, -low)) @ m if low < 0 else m


def lathe_brick(name, prof, angles, skin_edges):
    """Solid sector: closed (r, z) polygon swept over the angles. skin_edges = profile edges that are outer skin."""
    verts, faces, mats = [], [], []
    n = len(prof)
    for a in angles:
        ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
        verts += [(r * ca, r * sa, z) for r, z in prof]
    for j in range(len(angles) - 1):
        for i in range(n):
            k = (i + 1) % n
            quad = [j * n + i, (j + 1) * n + i, (j + 1) * n + k, j * n + k]
            if prof[i][0] == 0 and prof[k][0] == 0:
                continue
            if prof[i][0] == 0:
                quad = [quad[0], quad[2], quad[3]]
            elif prof[k][0] == 0:
                quad = [quad[0], quad[1], quad[3]]
            faces.append(quad)
            mats.append(0 if i in skin_edges else 1)
    last = (len(angles) - 1) * n
    faces.append([i for i in range(n)])
    mats.append(1)
    faces.append([last + i for i in reversed(range(n))])
    mats.append(1)
    c = sum((Vector(v) for v in verts), Vector()) / len(verts)
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(Vector(v) - c) for v in verts], [], faces)
    me.materials.append(R.material)
    me.materials.append(CUT)
    uv = me.uv_layers.new(name="UVMap")
    for d in uv.data:
        d.uv = BODY_UV
    for p, mi in zip(me.polygons, mats):
        p.material_index = mi
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.update()
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return Part(o, c, name)


def span(a0, a1):
    n = int(round((a1 - a0) / 15.0))
    return [a0 + (a1 - a0) * i / n for i in range(n + 1)]


BRICKS = {}


def add_ring(key, count, offset, z0, z1, inner):
    o = outer(z0, z1)
    prof = o + [(inner, z1), (inner, z0)]
    skin = set(range(len(o) - 1))
    if key == "a":
        skin.add(len(prof) - 1)        # underside of the skirt is visible when it lies on its side
    w = 360.0 / count
    for i in range(count):
        BRICKS["%s%d" % (key, i)] = lathe_brick("%s%d" % (key, i), prof, span(offset + i * w, offset + (i + 1) * w), skin)


add_ring("a", 6, 0, 0.12, 0.279, 0.15)       # skirt
add_ring("b", 6, 30, 0.279, 0.45, 0.13)
add_ring("c", 4, 45, 0.45, 0.77, 0.12)       # c2 is the front one (225..315): it carries the face
# crown ring: wall up to the gap floor plus the inner deck
crown_o = outer(0.77, 1.035)
crown_prof = crown_o + [(0.19, 1.035), (0.19, 1.002), (0.0, 1.002), (0.0, 0.95), (0.12, 0.90), (0.12, 0.77)]
crown_skin = set(range(len(crown_o) + 2))
for i in range(6):
    BRICKS["d%d" % i] = lathe_brick("d%d" % i, crown_prof, span(i * 60, (i + 1) * 60), crown_skin)
# battlements: cut straight out of the rook mesh above the gap floor, so the swap does not show
DARK_END = rc.mat("ToothRoot", tuple(c * 0.22 for c in STONE_COL), 0.95)
CUT_Z = 1.035


def cut_battlements():
    me = rook_me.copy()
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.index not in tower["verts"]], context='VERTS')
    bmesh.ops.transform(bm, matrix=R.mesh.matrix_world, verts=bm.verts)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, CUT_Z),
                           plane_no=(0, 0, 1), clear_inner=True)
    bm.to_mesh(me)
    bm.free()
    for i in range(6):
        centre = 270 + i * 60
        part = me.copy()
        pm = bmesh.new()
        pm.from_mesh(part)

        def outside(f):
            c = f.calc_center_median()
            d = (math.degrees(math.atan2(c.y, c.x)) - centre + 180) % 360 - 180
            return abs(d) > 30 or math.hypot(c.x, c.y) < 0.12
        bmesh.ops.delete(pm, geom=[f for f in pm.faces if outside(f)], context='FACES')
        bmesh.ops.delete(pm, geom=[v for v in pm.verts if not v.link_faces], context='VERTS')
        bmesh.ops.remove_doubles(pm, verts=pm.verts, dist=1e-5)
        part.materials.append(DARK_END)
        # the dark cut face underneath: what shows when it sits upside down
        rim = [v.co.copy() for v in pm.verts if abs(v.co.z - CUT_Z) < 0.002]
        mx, my = sum(v.x for v in rim) / len(rim), sum(v.y for v in rim) / len(rim)
        rim.sort(key=lambda v: -math.atan2(v.y - my, v.x - mx))           # clockwise from above = faces down
        keep = [v for i_, v in enumerate(rim) if (v - rim[i_ - 1]).length > 1e-4]
        root = pm.faces.new([pm.verts.new((v.x, v.y, CUT_Z - 0.0005)) for v in keep])
        root.material_index = len(part.materials) - 1
        pm.to_mesh(part)
        pm.free()
        mid = sum((v.co for v in part.vertices), Vector()) / len(part.vertices)
        part.transform(Matrix.Translation(-mid))
        o = bpy.data.objects.new("m%d" % i, part)
        bpy.context.scene.collection.objects.link(o)
        BRICKS["m%d" % i] = Part(o, mid, "m%d" % i)
        print("TOOTH", i, len(part.polygons), "root corners", len(keep))


cut_battlements()


def island_part(name, islands):
    keep = set()
    for i in islands:
        keep |= i["verts"]
    me = rook_me.copy()
    me.name = name
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.index not in keep], context='VERTS')
    bm.to_mesh(me)
    bm.free()
    MW = R.mesh.matrix_world
    me.transform(MW)
    c = sum((v.co for v in me.vertices), Vector()) / len(me.vertices)
    me.transform(Matrix.Translation(-c))
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return Part(o, c, name)


def side_of(i):
    return "L" if i["c"].x > 0 else "R"


face_isl = [i for i in ISLANDS if i is not tower and i["c"].y < -0.12 and i["c"].z > 0.5]
hand_isl = [i for i in ISLANDS if i["g"].endswith("Hand")]
arm_isl = [i for i in ISLANDS if i["g"].endswith("Arm") and not i["g"].endswith("ForeArm")]
foot_isl = [i for i in ISLANDS if i["g"].endswith("Foot")]
EYES = {s: island_part("Eye" + s, [i for i in face_isl if side_of(i) == s and i["c"].z > 0.66]) for s in "LR"}
CHEEKS = {s: island_part("Cheek" + s, [i for i in face_isl if side_of(i) == s and i["c"].z <= 0.66]) for s in "LR"}
HANDS = {s: island_part("Hand" + s, [i for i in hand_isl if side_of(i) == s]) for s in "LR"}
ARMS = {s: island_part("Arm" + s, [i for i in arm_isl if side_of(i) == s]) for s in "LR"}
FEET = {s: island_part("Foot" + s, [i for i in foot_isl if side_of(i) == s]) for s in "LR"}
rook_bm.free()

ALL_PARTS = list(BRICKS.values()) + [p for d in (EYES, CHEEKS, HANDS, ARMS, FEET) for p in d.values()]
FACE_BRICK = BRICKS["c2"]
LOOSE = BRICKS["m0"]          # the battlement that falls first and comes back upside down
TOPPER = BRICKS["m1"]         # the battlement that ends up on top of the pile
STRAY = BRICKS["m5"]          # the brick that rolled away and is pulled back by the hand


DEFORM = {}
_A = R.rook.matrix_world
_hand_bones = {(k, s): "mixamorig:%s%s" % ("Left" if s == "L" else "Right", k) for k in ("Hand", "Arm") for s in "LR"}
for _f in range(1, R.total + 1):
    bpy.context.scene.frame_set(_f)
    for key_, bone in _hand_bones.items():
        pb = R.rook.pose.bones[bone]
        DEFORM[key_ + (_f,)] = _A @ pb.matrix @ pb.bone.matrix_local.inverted() @ _A.inverted()
bpy.context.scene.frame_set(1)


def standing(part, t):
    """World matrix of a part while it belongs to the standing rook at time t."""
    for s in "LR":
        if part is HANDS[s]:
            return DEFORM[("Hand", s, R.f(t))] @ Matrix.Translation(part.rest)
        if part is ARMS[s]:
            return DEFORM[("Arm", s, R.f(t))] @ Matrix.Translation(part.rest)
    return R.body_at(R.f(t)).matrix() @ Matrix.Translation(part.rest)


# ------------------------------------------------------------------ the pile
def lie(part, pos, face_deg=None, tip=0.0, roll=0.0):
    """World matrix of a part lying in the pile: outer face toward face_deg (atan2 degrees; -90 = the rook's front),
    tip > 0 tips its top outward, roll turns it about that outward axis."""
    own = math.degrees(math.atan2(part.rest.y, part.rest.x))
    fa = own if face_deg is None else face_deg
    a = math.radians(fa)
    out = Vector((math.cos(a), math.sin(a), 0))
    tang = Vector((-math.sin(a), math.cos(a), 0))
    rot = (Matrix.Rotation(math.radians(roll), 4, out) @ Matrix.Rotation(math.radians(tip), 4, tang)
           @ Matrix.Rotation(math.radians(fa - own), 4, 'Z'))
    return part.floor_lift(Matrix.Translation(pos) @ rot)


PILE = {}


def put(name, pos, face=None, tip=0.0, roll=0.0):
    PILE[BRICKS[name]] = lie(BRICKS[name], pos, face, tip, roll)


# skirt pieces: the wide base of the heap
put("a0", (0.30, -0.10, 0.08), -15, 12, 6)
put("a1", (0.24, 0.25, 0.09), 50, -8, -10)
put("a2", (-0.06, 0.36, 0.08), 100, 10, 0)
put("a3", (-0.34, 0.16, 0.09), 160, -14, 8)
put("a4", (-0.27, -0.08, 0.08), -150, 6, -7)
put("a5", (0.17, -0.30, 0.08), -58, -12, 5)
# lower body
put("b0", (0.17, 0.08, 0.22), 25, 20, 14)
put("b1", (0.02, 0.20, 0.23), 95, -25, -8)
put("b2", (-0.19, 0.05, 0.23), 170, 18, -20)
put("b4", (0.13, -0.14, 0.19), -40, -38, 12)
put("b5", (-0.08, -0.13, 0.19), -112, -36, -14)
put("b3", (-0.25, 0.27, 0.10), 135, 62, 25)
# upper body
put("c0", (0.12, 0.14, 0.33), 60, 15, -22)
put("c1", (-0.14, 0.13, 0.32), 125, -12, 18)
put("c3", (0.26, -0.02, 0.29), 5, 42, 10)
put("c2", (0.0, 0.05, 0.47), -106, -7, 5)               # face brick, upright, looking out of the heap
# crown ring
put("d0", (0.27, 0.17, 0.22), 30, 55, -15)
put("d1", (0.02, 0.17, 0.43), 90, 18, 8)
put("d2", (-0.27, 0.06, 0.29), 160, 40, 18)
put("d3", (-0.39, 0.30, 0.09), 140, 85, 0)
put("d4", (0.44, 0.24, 0.09), 35, -80, 20)
put("d5", (-0.36, 0.22, 0.13), 150, -55, 22)
# battlements
put("m1", (-0.03, -0.035, 0.685), -106, -4, -9)          # TOPPER: sits on the face brick
put("m2", (0.46, -0.18, 0.06), -20, 90, 30)
put("m3", (0.30, 0.43, 0.06), 70, 75, -25)
put("m4", (-0.50, 0.05, 0.06), 185, -85, 15)
put("m5", (-0.505, -0.33, 0.06), -146, 88, 30)           # STRAY: rolled out to the front right
LOOSE_FLOOR = lie(LOOSE, (0.03, -0.53, 0.07), -84, 78, 16)
PILE[LOOSE] = LOOSE_FLOOR

face_delta = PILE[FACE_BRICK] @ Matrix.Translation(-FACE_BRICK.rest)
for s in "LR":
    PILE[EYES[s]] = face_delta @ Matrix.Translation(EYES[s].rest)
    PILE[CHEEKS[s]] = face_delta @ Matrix.Translation(CHEEKS[s].rest)
    PILE[FEET[s]] = FEET[s].floor_lift(Matrix.Translation(((0.13 if s == "L" else -0.13), -0.16, 0.06)))


def hidden_hand(s):
    sx = 1.0 if s == "L" else -1.0
    return (Matrix.Translation((sx * 0.10, 0.06, 0.20)), Matrix.Translation((sx * 0.08, 0.05, 0.20)))


PILE[HANDS["L"]], PILE[ARMS["L"]] = hidden_hand("L")
PILE[ARMS["L"]] = Matrix.Translation((0.40, 0.03, 0.14)) @ Matrix.Rotation(math.radians(25), 4, 'Y')
PILE[HANDS["L"]] = Matrix.Translation((0.50, 0.03, 0.10))

# the right hand: comes out of the heap, reaches for the stray brick, drags it in
HAND_IN = Vector((-0.14, -0.10, 0.22))
HAND_OUT = Vector((-0.30, -0.36, 0.37))
HAND_GRAB = Vector((-0.52, -0.41, 0.15))
HAND_HOME = Vector((-0.30, -0.33, 0.13))
STRAY_FAR = PILE[STRAY]
STRAY_NEAR = lie(STRAY, (-0.30, -0.24, 0.06), -142, 70, 8)
SLEEVE_ROOT = Vector((-0.17, -0.15, 0.20))
T_GRAB, T_PULLED = 3.98, 4.20


def pile_hand(t):
    p = Vector(track(t, [(T_HAND, tuple(HAND_IN)), (T_HAND + 0.10, tuple(HAND_OUT), "back"), (3.86, tuple(HAND_OUT)),
                         (T_GRAB, tuple(HAND_GRAB), "in"), (4.03, tuple(HAND_GRAB)),
                         (T_PULLED, tuple(HAND_HOME), "s"), (T_REWIND + 0.1, tuple(HAND_HOME))]))
    return p


def blend_matrix(m0, m1, u):
    l0, q0, s0 = m0.decompose()
    l1, q1, s1 = m1.decompose()
    if q0.dot(q1) < 0:
        q1.negate()
    return Matrix.LocRotScale(l0.lerp(l1, u), q0.slerp(q1, min(max(u, 0.0), 1.0)), s0.lerp(s1, u))


# fall timing: the skirt gives way first, the crown arrives last
FALL = {}
for p in ALL_PARTS:
    k = p.name[0]
    delay = {"a": 0.00, "b": 0.03, "c": 0.07, "d": 0.11, "m": 0.13}.get(k, 0.06) + rnd.uniform(0, 0.04)
    dur = {"a": 0.22, "b": 0.28, "c": 0.34, "d": 0.38, "m": 0.42}.get(k, 0.32) + rnd.uniform(-0.02, 0.03)
    FALL[p] = (T_FALL + delay, dur)
for p in [FACE_BRICK] + [d[s] for d in (EYES, CHEEKS) for s in "LR"]:
    FALL[p] = (T_FALL + 0.07, 0.34)

FALL[STRAY] = (T_FALL + 0.08, 0.55)

# rebuild order: bottom to top, each one faster than the one before
ORDER = ["a3", "a2", "a1", "a4", "a0", "a5", "b2", "b1", "b0", "b3", "b4", "b5", "c0", "c1", "c3", "c2",
         "d0", "d1", "d2", "d3", "d4", "d5", "m3", "m2", "m4", "m5", "m1", "m0"]
LANDS = {}
for i, n in enumerate(ORDER):
    LANDS[BRICKS[n]] = T_FIRST + (T_DONE - T_FIRST) * (i / (len(ORDER) - 1.0)) ** 0.72
for s in "LR":
    LANDS[EYES[s]] = LANDS[CHEEKS[s]] = LANDS[FACE_BRICK]
    LANDS[FEET[s]] = T_FIRST - 0.02
    LANDS[HANDS[s]] = LANDS[ARMS[s]] = LANDS[BRICKS["c3"]]


TIP_OUT = 40.0


def upside_down(t):
    """The front battlement put back the wrong way: flipped (its dark cut underside up), raised and crooked."""
    c = LOOSE.rest
    radial = Vector((math.cos(math.radians(270)), math.sin(math.radians(270)), 0))
    flip = Matrix.Rotation(math.radians(180 + 22), 4, radial)
    lean = Matrix.Rotation(math.radians(TIP_OUT), 4, 'X')        # tips the dark root toward the viewer
    return bm_of(t) @ Matrix.Translation(c + Vector((0.0, -0.035, 0.065))) @ lean @ flip


def loose_matrix(t):
    """The front battlement through the whole emote."""
    if t < T_LOOSE + 0.07:          # "덜컥": jerks up out of its seat and cocks
        u = (t - T_LOOSE) / 0.07
        return (standing(LOOSE, t) @ Matrix.Translation((0, -0.025 * u, 0.04 * u))
                @ Matrix.Rotation(math.radians(16 * u), 4, 'X'))
    if t < T_LAND:
        u = (t - (T_LOOSE + 0.07)) / (T_LAND - T_LOOSE - 0.07)
        start = (standing(LOOSE, T_LOOSE + 0.07) @ Matrix.Translation((0, -0.025, 0.04))
                 @ Matrix.Rotation(math.radians(16), 4, 'X'))
        m = blend_matrix(start, LOOSE_FLOOR, u)
        p0, p1 = start.translation, LOOSE_FLOOR.translation
        y = rc.lerp(p0.y, p1.y, 1 - (1 - u) ** 1.6)
        z = rc.lerp(p0.z, p1.z, u ** 2.2) + 0.08 * math.sin(math.pi * u) * (1 - u)
        m.translation = Vector((rc.lerp(p0.x, p1.x, u), y, z))
        return m
    bounce = rc.hop(t, T_LAND, T_LAND + 0.14, 0.07)
    return Matrix.Translation((0, 0, bounce)) @ LOOSE_FLOOR


def part_matrix(p, t):
    if t >= LANDS.get(p, 99):                   # back in place: rides on the rook again
        if p is LOOSE:
            if t < T_TAP + 0.03:
                return upside_down(t)
            u = min((t - T_TAP - 0.03) / (T_FIXED - T_TAP - 0.03), 1.0)      # knocked up, half turn, drops home
            radial = Vector((0, -1, 0))
            ang = (180 + 22) + (360 - 202) * rc.smooth(u)
            h = 0.065 * (1 - u) + 0.30 * math.sin(math.pi * min(u, 1.0)) ** 0.8
            return (bm_of(t) @ Matrix.Translation(p.rest + Vector((0, -0.035 * (1 - u), h)))
                    @ Matrix.Rotation(math.radians(TIP_OUT * (1 - rc.smooth(u))), 4, 'X')
                    @ Matrix.Rotation(math.radians(ang), 4, radial))
        m = standing(p, t)
        k = rc.bump(t, LANDS[p], LANDS[p] + 0.10)        # "착": a tiny swell on arrival
        if k > 0 and p.obj.name[0] in "abcdm":
            m = m @ Matrix.Scale(1 + 0.11 * k, 4)
        return m
    if t >= T_REWIND and p in LANDS:            # film runs backwards
        T1 = LANDS[p]
        dur = min(0.25, T1 - T_REWIND)
        t0 = T1 - dur
        src = STRAY_NEAR if p is STRAY else PILE.get(p)
        if p in HANDS.values() or p in ARMS.values():
            if p is HANDS["R"]:
                src = Matrix.Translation(HAND_HOME)
            elif p is ARMS["R"]:
                src = hand_arm_matrix(T_REWIND)
        if t < t0:                              # waiting: shivers in the pile
            j = 0.008 * (1 if int(t * 30) % 2 else -1)
            return Matrix.Translation((j, 0, abs(j))) @ src
        u = rc.smooth((t - t0) / dur) if dur > 0 else 1.0
        dst = upside_down(T1) if p is LOOSE else standing(p, T1)
        m = blend_matrix(src, dst, u)
        arc = math.sin(math.pi * u)
        out = Vector((dst.translation.x, dst.translation.y, 0))
        if out.length > 1e-4:
            out.normalize()
        m.translation = m.translation + out * 0.17 * arc + Vector((0, 0, 0.27 * arc))
        return m
    if p is LOOSE:
        return loose_matrix(t)
    if t < T_FALL:
        m = standing(p, t)
        if t >= T_HOLD + 0.05:                  # joints open a hair: the anticipation
            out = Vector((p.rest.x, p.rest.y, 0)) * 0.05
            m = Matrix.Translation(out + Vector((0, 0, (p.rest.z - 0.5) * 0.02))) @ m
        return m
    # collapse
    t0, dur = FALL[p]
    src = standing(p, T_FALL - 1.0 / rc.FPS)
    dst = PILE.get(p, None)
    if p is HANDS["R"]:
        dst = Matrix.Translation(HAND_IN)
    if p is ARMS["R"]:
        dst = Matrix.Translation(HAND_IN + Vector((0.1, 0.06, 0)))
    if p is TOPPER:
        # hangs on top for a moment, then drops last with a "톡"
        hover = Matrix.Translation((0.03, -0.06, 1.02)) @ Matrix.Rotation(math.radians(-25), 4, 'Y')
        if t < T_TOK - 0.18:
            u = rc.smooth((t - T_FALL) / (T_TOK - 0.18 - T_FALL))
            return blend_matrix(src, hover, u)
        if t < T_TOK:
            u = ((t - (T_TOK - 0.18)) / 0.18) ** 2
            return blend_matrix(hover, PILE[p], u)
        return Matrix.Translation((0, 0, rc.hop(t, T_TOK, T_TOK + 0.12, 0.06))) @ PILE[p]
    if p is STRAY and t > T_GRAB:
        u = rc.smooth((t - 4.03) / (T_PULLED - 4.03))
        return blend_matrix(STRAY_FAR, STRAY_NEAR, u)
    if p is HANDS["R"] and t >= T_HAND:
        return Matrix.Translation(pile_hand(t))
    if p is ARMS["R"] and t >= T_HAND:
        return hand_arm_matrix(t)
    if t <= t0:
        return src
    u = min((t - t0) / dur, 1.0)
    m = blend_matrix(src, dst, rc.smooth(u))
    p0, p1 = src.translation, dst.translation
    x = rc.lerp(p0.x, p1.x, 1 - (1 - u) ** 2)
    y = rc.lerp(p0.y, p1.y, 1 - (1 - u) ** 2)
    z = rc.lerp(p0.z, p1.z, u ** 2)             # gravity
    if p is STRAY and u < 1.0:                  # bounces and tumbles away from the heap
        z += 0.22 * abs(math.sin(u * math.pi * 2.5)) * (1 - u)
        m = m @ Matrix.Rotation(math.radians(720 * (1 - (1 - u) ** 2)), 4, 'X')
    if u >= 1.0:
        after = t - t0 - dur
        z += 0.05 * max(0.0, math.sin(after / 0.13 * math.pi)) * (1 if after < 0.13 else 0)
    m.translation = Vector((x, y, z))
    return p.floor_lift(m)


def hand_arm_matrix(t):
    """The arm stub behind the right hand in the pile: points from the heap toward the ball."""
    h = pile_hand(t)
    d = h - SLEEVE_ROOT
    rest_dir = ARMS["R"].rest - HANDS["R"].rest
    q = (-rest_dir).rotation_difference(d)
    return Matrix.Translation(h - d.normalized() * 0.11) @ q.to_matrix().to_4x4()


# a stretched sleeve so the reaching hand stays joined to the heap
SLEEVE = rc.cyl("Sleeve", 0.032, 1.0, material=rc.mat("SleeveStone", STONE_COL, 0.8))
show_between(SLEEVE, T_HAND, T_REWIND)
for f in frames(T_HAND, T_REWIND):
    t = R.t(f)
    a, b = SLEEVE_ROOT, pile_hand(t)
    d = b - a
    m = Matrix.LocRotScale((a + b) / 2, Vector((0, 0, 1)).rotation_difference(d), Vector((1, 1, d.length)))
    rc.key_matrix(SLEEVE, f, m)

# bricks and loose parts replace the rook between the falling battlement and the fix
for p in ALL_PARTS:
    show_between(p.obj, T_LOOSE, T_FIXED)
R.key_rook_visible(F0, True)
R.key_rook_visible(R.f(T_LOOSE), False)
R.key_rook_visible(R.f(T_FIXED), True)
for p in ALL_PARTS:
    for f in frames(T_LOOSE, T_FIXED):
        t = R.t(f)
        m = part_matrix(p, t)
        if p in EYES.values():                   # blinking eyes on the heap
            shut = max(rc.bump(t, 3.52, 3.66), rc.bump(t, 3.80, 3.92), rc.bump(t, 4.08, 4.18))
            if shut > 0:
                m = m @ Matrix.Diagonal((1, 1, 1 - 0.92 * min(1.0, shut * 1.6), 1))
        rc.key_matrix(p.obj, f, m)


# ------------------------------------------------------------------ things stuck on the tower surface
def surf(a_deg, z, lift=0.0045):
    """Point on the faceted tower skin (atan2 angle in degrees), slightly lifted off it."""
    step = 15.0
    d = (a_deg % step) - step / 2
    r = radius_at(z) * math.cos(math.radians(step / 2)) / math.cos(math.radians(d)) + lift
    return Vector((r * math.cos(math.radians(a_deg)), r * math.sin(math.radians(a_deg)), z))


def ribbon(name, pts, width, material, lift=0.0055):
    """Jagged line drawn on the skin. pts = [(a_deg, z), ...]; tapers at both ends."""
    path = []
    for (a0, z0), (a1, z1) in zip(pts, pts[1:]):
        n = max(2, int(max(abs(a1 - a0) / 4.0, abs(z1 - z0) / 0.02)))
        path += [(a0 + (a1 - a0) * i / n, z0 + (z1 - z0) * i / n) for i in range(n)]
    path.append(pts[-1])
    P = [surf(a, z, lift) for a, z in path]
    verts, faces = [], []
    for i, p in enumerate(P):
        tan = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized()
        nrm = Vector((p.x, p.y, 0)).normalized()
        side = nrm.cross(tan).normalized()
        u = i / (len(P) - 1.0)
        w = width * (0.25 + 0.75 * math.sin(math.pi * min(max(u, 0.08), 0.92)))
        verts += [p + side * w / 2, p - side * w / 2]
    for i in range(len(P) - 1):
        faces.append((2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2))
    return rc.mesh_from(name, verts, faces, material)


def ride(obj, a, b):
    """Keeps a surface detail on the moving body from time a to b."""
    show_between(obj, a, b)
    for f in frames(a, b):
        rc.key_matrix(obj, f, bm_of(R.t(f)))


CRACK = rc.mat("Crack", (0.035, 0.025, 0.018), 1.0)


def zigzag(name, a, z, steps, width, t_on, t_off):
    pts = [(a, z)]
    for da, dz in steps:
        a, z = a + da, z + dz
        pts.append((a, z))
    o = ribbon(name, pts, width, CRACK)
    ride(o, t_on, t_off)
    return o


A_R, A_L = -140.0, -50.0           # the two flank cracks
for side, a, t_on in (("R", A_R, T_CRACK1), ("L", A_L, T_CRACK2)):
    m = 1 if side == "R" else -1
    zigzag("Crack%s0" % side, a + 4 * m, 0.605, [(-11 * m, -0.05), (12 * m, -0.04), (-13 * m, -0.05), (10 * m, -0.04),
                                                 (-7 * m, -0.045)], 0.026, t_on, T_FALL)
    zigzag("Crack%s1" % side, a - 7 * m, 0.555, [(-12 * m, 0.012), (-7 * m, -0.035)], 0.018, t_on + 0.03, T_FALL)
    zigzag("Crack%s2" % side, a + 1 * m, 0.465, [(13 * m, -0.008), (7 * m, -0.04)], 0.018, t_on + 0.03, T_FALL)
    zigzag("Crack%s3" % side, a - 4 * m, 0.42, [(-14 * m, -0.025), (-6 * m, 0.01)], 0.014, t_on + 0.05, T_FALL)

# the web: grows outward from the two cracks, around and up the tower
WEB = 0
spokes = [(-140, 0.60), (-140, 0.42), (-50, 0.60), (-50, 0.42), (-95, 0.50), (-180, 0.55), (-10, 0.55), (90, 0.50),
          (150, 0.45), (40, 0.55)]
for i, (a0, z0) in enumerate(spokes):
    for j, (da, dz) in enumerate([(-16, 0.17), (18, 0.15), (2, 0.20), (-22, -0.03), (20, -0.02), (6, -0.15)]):
        if (i + j) % 2 and i > 4:
            continue
        a, z = a0, z0
        pts = [(a, z)]
        for k in range(3):
            a += da / 2.0 + rnd.uniform(-7, 7)
            z += dz / 2.0 + rnd.uniform(-0.028, 0.028)
            # keep the face clean enough to read the eyes
            if -122 < a < -58 and 0.60 < z < 0.78:
                z = 0.585 if z < 0.70 else 0.79
            z = min(max(z, 0.14), 1.025)
            pts.append((a, z))
        t_on = T_LAND + 0.12 + 0.07 * (j % 3) + 0.03 * i + rnd.uniform(0, 0.04)
        ride(ribbon("Web%d" % WEB, pts, 0.011, CRACK), min(t_on, T_HOLD - 0.05), T_FALL)
        WEB += 1
for i, z in enumerate((0.30, 0.83, 0.95)):          # rings of the spider web
    a = -190.0
    pts = [(a, z)]
    while a < 30:
        a += rnd.uniform(14, 26)
        pts.append((a, z + rnd.uniform(-0.025, 0.025)))
    ride(ribbon("WebRing%d" % i, pts, 0.009, CRACK), T_WEB + 0.10 + 0.09 * i, T_FALL)

# ------------------------------------------------------------------ effects
EXCL = rc.mat("Excl", (1.0, 0.09, 0.03), 0.5, emission=1.1)
WHITE = rc.mat("BurstWhite", (1.0, 0.95, 0.65), 0.5, emission=2.2)
SWEAT = rc.mat("Sweat", (0.25, 0.62, 1.0), 0.15, emission=0.55)
TAG = rc.mat("Tag", rc.FLAG, 0.6, emission=0.35)


def aim(obj_dir):
    return Vector((0, 0, 1)).rotation_difference(obj_dir)


# name tag stand-in in the team colour: stays where it is the whole time, also over the pile (K5)
TAG_YAW = Matrix.Rotation(math.radians(-27), 4, 'Z')          # toward both preview cameras
plate = rc.box("NameTag", (0.34, 0.012, 0.085), (0, 0, 1.40), TAG)
plate.rotation_euler.z = math.radians(-27)
font_path = r"C:\Windows\Fonts\malgunbd.ttf"
curve = bpy.data.curves.new("NameTagText", 'FONT')
curve.body = "이름표"            # "name tag" stand-in
if os.path.exists(font_path):
    curve.font = bpy.data.fonts.load(font_path)
curve.size, curve.align_x, curve.align_y = 0.062, 'CENTER', 'CENTER'
curve.materials.append(rc.mat("TagText", (1, 1, 1), 0.6, emission=0.9))
label = bpy.data.objects.new("NameTagText", curve)
bpy.context.scene.collection.objects.link(label)
label.location = TAG_YAW @ Vector((0, -0.009, 1.40))
label.rotation_euler = (math.radians(90), 0, math.radians(-27))

# "!"
bar = rc.cyl("ExclBar", 0.028, 0.20, material=EXCL, cone_top=0.062)
dot = rc.ball("ExclDot", 0.045, material=EXCL)
for o, dz in ((bar, 0.17), (dot, 0.0)):
    show_between(o, 0.13, 0.80)
    for f in frames(0.13, 0.80):
        t = R.t(f)
        s = track(t, [(0.13, 0.2), (0.21, 1.35, "out"), (0.29, 1.0), (0.72, 1.0), (0.80, 0.05, "in")])
        rc.key(o, f, loc=(0.0, 0.0, 1.54 + dz * s + 0.05 * rc.settle(t, 0.21, 5, 8)), scale=s)


def burst(name, centre, t0, size=0.085, n=6, dur=0.17, out_bias=None, material=WHITE):
    """Short radiating strokes facing outward from the tower: the hit or the crack reads from far away."""
    centre = Vector(centre)
    nrm = out_bias or Vector((centre.x, centre.y, 0)).normalized()
    u = nrm.orthogonal().normalized()
    v = nrm.cross(u)
    for i in range(n):
        a = 2 * math.pi * i / n + 0.35
        d = (u * math.cos(a) + v * math.sin(a)).normalized()
        o = rc.box("%s%d" % (name, i), (0.016, 0.016, size), material=material)
        o.rotation_mode = 'QUATERNION'
        o.rotation_quaternion = aim(d)
        show_between(o, t0, t0 + dur)
        for f in frames(t0, t0 + dur):
            w = (R.t(f) - t0) / dur
            p = centre + nrm * 0.03 + d * (0.08 + 0.12 * w)
            o.location = p
            o.keyframe_insert("location", frame=f)
            o.scale = (1, 1, max(0.05, 1 - w * 0.8))
            o.keyframe_insert("scale", frame=f)


burst("BurstC1", surf(A_R, 0.50, 0.03), T_CRACK1, 0.11, 7, 0.24)
burst("BurstS1", surf(A_R, 0.48, 0.09), T_SLAP1, 0.07, 5, 0.12)
burst("BurstC2", surf(A_L, 0.50, 0.03), T_CRACK2, 0.11, 7, 0.24)
burst("BurstS2", surf(A_L, 0.48, 0.09), T_SLAP2, 0.07, 5, 0.12)
burst("BurstLoose", (0, -0.27, 1.12), T_LOOSE, 0.08, 6, 0.16)
burst("BurstTok", (0, -0.06, 0.78), T_TOK, 0.06, 5, 0.12, Vector((0, -1, 0.3)).normalized())
burst("BurstTap", (-0.36, -0.08, 0.52), T_TAP, 0.11, 7, 0.17)


def drop(name, a_deg, z0, z1, t0, t1, size=0.04):
    """A sweat drop that slides down beside the tower."""
    ball = rc.ball(name + "B", size, material=SWEAT)
    tip = rc.cyl(name + "T", size * 0.92, size * 1.8, material=SWEAT, cone_top=0.0)
    a = math.radians(a_deg)
    for o, dz in ((ball, 0.0), (tip, size * 1.15)):
        show_between(o, t0, t1)
        for f in frames(t0, t1):
            t = R.t(f)
            w = (t - t0) / (t1 - t0)
            s = rc.smooth((t - t0) / 0.07)
            z = rc.lerp(z0, z1, w * w)
            r = 0.335 + 0.03 * w
            p = Vector((r * math.cos(a), r * math.sin(a), z + dz * s))
            M = bm_of(t)
            flat = Matrix.Rotation(M.to_euler().z, 4, 'Z')
            rc.key(o, f, loc=flat @ p, scale=s)


drop("Sweat1", -160, 0.93, 0.70, T_LOOK, 1.88, 0.045)
drop("Sweat2", -18, 0.96, 0.76, T_LOOK + 0.20, 1.90, 0.040)
drop("Sweat3", -152, 0.80, 0.62, 2.40, 2.84, 0.034)

# stone crumbs that rain down while it cracks
CRUMB = rc.mat("Crumb", tuple(c * 0.7 for c in STONE_COL), 0.95)
for i in range(34):
    t0 = (rnd.uniform(T_LAND + 0.18, T_FALL - 0.02) if i < 24 else rnd.choice((T_CRACK1, T_CRACK2, T_LOOSE)))
    a = math.radians(rnd.uniform(-185, 5))
    z0 = rnd.uniform(0.45, 1.0) if i < 24 else (0.5 if t0 != T_LOOSE else 1.05)
    r0 = 0.30
    sz = rnd.uniform(0.016, 0.034)
    o = rc.box("Crumb%d" % i, (sz, sz * 1.3, sz * 0.8), material=CRUMB)
    fall = math.sqrt(2 * z0 / 9.0)
    t1 = min(t0 + fall + 0.25, T_REWIND)
    show_between(o, t0, t1)
    vr = rnd.uniform(0.15, 0.45)
    for f in frames(t0, t1):
        d = R.t(f) - t0
        dd = min(d, fall)
        r = r0 + vr * dd
        rc.key(o, f, loc=(r * math.cos(a), r * math.sin(a), max(sz / 2, z0 - 4.5 * dd * dd)),
               rot=(dd * 11 + i, dd * 7, i))


def soft_mat(name, color, glow):
    """See-through puff with soft edges. Returns (material, socket to key the opacity on)."""
    m = rc.mat(name, color, 1.0, emission=glow, alpha=0.99)
    nt = m.node_tree
    lw = nt.nodes.new("ShaderNodeLayerWeight")
    lw.inputs["Blend"].default_value = 0.5
    edge = nt.nodes.new("ShaderNodeMath")
    edge.operation = 'SUBTRACT'
    edge.inputs[0].default_value = 1.0
    nt.links.new(lw.outputs["Facing"], edge.inputs[1])
    mul = nt.nodes.new("ShaderNodeMath")
    mul.operation = 'MULTIPLY'
    nt.links.new(edge.outputs[0], mul.inputs[0])
    nt.links.new(mul.outputs[0], rc.bsdf(m).inputs["Alpha"])
    return m, mul.inputs[1]


def puff(name, start, vel, r0, r1, t0, dur, alpha=0.8, color=(0.74, 0.66, 0.52), rise=0.0, glow=0.28):
    m, opacity = soft_mat(name + "M", color, glow)
    o = rc.ball(name, 1.0, material=m)
    show_between(o, t0, t0 + dur)
    start, vel = Vector(start), Vector(vel)
    for f in frames(t0, t0 + dur):
        w = min(max((R.t(f) - t0) / dur, 0.0), 1.0)
        e = 1 - (1 - w) ** 2.5
        rad = rc.lerp(r0, r1, e)
        p = start + vel * e
        p.z = max(p.z + rise * w, rad * 0.55)
        rc.key(o, f, loc=p, scale=rad)
        opacity.default_value = min(1.0, alpha * 1.35) * (1 - rc.smooth((w - 0.35) / 0.65))
        opacity.keyframe_insert("default_value", frame=f)


# dust where the battlement lands
for i in range(7):
    a = 2 * math.pi * i / 7
    puff("LandDust%d" % i, (0.03 + 0.07 * math.cos(a), -0.53 + 0.07 * math.sin(a), 0.03),
         (0.12 * math.cos(a), 0.12 * math.sin(a), 0.02), 0.03, 0.07, T_LAND, 0.42, 0.9)
# the big cloud of the collapse: low ring round the heap so that the eyes and the top stay in the clear
for i in range(26):
    a = 2 * math.pi * i / 26 + rnd.uniform(-0.2, 0.2)
    near = rnd.uniform(0.22, 0.34)
    far = rnd.uniform(0.18, 0.40)
    front = -2.5 < math.atan2(math.sin(a), math.cos(a)) < -0.7      # in front of the eyes: keep it low
    size = rnd.uniform(0.10, 0.14) if front else rnd.uniform(0.15, 0.27)
    puff("Cloud%d" % i, (near * math.cos(a), near * math.sin(a), 0.07),
         (far * math.cos(a), far * math.sin(a), rnd.uniform(0.0, 0.09)), 0.05, size,
         T_FALL + 0.08 + rnd.uniform(0, 0.12), rnd.uniform(0.55, 0.85), rnd.uniform(0.45, 0.75),
         rise=0.03 if front else rnd.uniform(0.05, 0.22))
for i in range(9):       # a tall billow behind the heap
    a = math.radians(rnd.uniform(20, 160))
    puff("CloudHi%d" % i, (0.25 * math.cos(a), 0.25 * math.sin(a), 0.28),
         (0.32 * math.cos(a), 0.32 * math.sin(a), rnd.uniform(0.18, 0.42)), 0.08, rnd.uniform(0.18, 0.30),
         T_FALL + 0.18 + 0.015 * i, 0.70, 0.6)
# little "착" puffs while it rebuilds
for i, n in enumerate(ORDER[2::5]):
    p = BRICKS[n]
    a = math.atan2(p.rest.y, p.rest.x)
    c = surf(math.degrees(a), min(p.rest.z, 1.0), 0.03)
    burst("Snap%d_" % i, c, LANDS[p], 0.055, 4, 0.10)

# ---- the flash when the last piece is in
GLOW = rc.mat("FlashGlow", (1.0, 0.92, 0.6), 0.5, emission=3.0, alpha=0.5)
halo = rc.ring("FlashRing", 0.34, 0.016, material=GLOW)
halo2 = rc.ring("FlashRing2", 0.34, 0.010, material=GLOW)
for o, z, dt in ((halo, 0.60, 0.0), (halo2, 0.25, 0.03)):
    show_between(o, T_DONE + dt, T_DONE + 0.26)
    for f in frames(T_DONE + dt, T_DONE + 0.26):
        w = (R.t(f) - T_DONE - dt) / (0.26 - dt)
        rc.key(o, f, loc=(0, 0, z), scale=(1 + 0.9 * w, 1 + 0.9 * w, 1.0))
        rc.key_alpha(GLOW, f, 0.95 * (1 - w))
for i in range(12):                                   # rays around the silhouette
    a = 2 * math.pi * i / 12 + 0.13
    o = rc.box("Ray%d" % i, (0.022, 0.012, 0.18 if i % 2 else 0.12), material=WHITE)
    d = Vector((math.cos(a), 0, math.sin(a)))
    o.rotation_mode = 'QUATERNION'
    o.rotation_quaternion = aim(d)
    show_between(o, T_DONE, T_DONE + 0.24)
    for f in frames(T_DONE, T_DONE + 0.24):
        w = (R.t(f) - T_DONE) / 0.24
        o.location = Vector((0, 0.05, 0.62)) + Vector((d.x * (0.52 + 0.22 * w), 0, d.z * (0.68 + 0.18 * w)))
        o.keyframe_insert("location", frame=f)
        o.scale = (1 - w * 0.7, 1, max(0.05, 1 - w * 0.7))
        o.keyframe_insert("scale", frame=f)
for f, s in ((R.f(T_DONE) - 1, 0.0), (R.f(T_DONE), 0.75), (R.f(T_DONE) + 2, 0.55), (R.f(T_DONE) + 7, 0.0),
             (F_END, 0.0)):
    rc.key_glow(R.material, f, s)
rc.key_glow(R.material, F0, 0.0)


def star(name, pos, t0, size=0.07, dur=0.3):
    v = [(0, 0, size), (size * .22, 0, size * .22), (size, 0, 0), (size * .22, 0, -size * .22), (0, 0, -size),
         (-size * .22, 0, -size * .22), (-size, 0, 0), (-size * .22, 0, size * .22)]
    o = rc.mesh_from(name, v, [tuple(range(8))], WHITE)
    show_between(o, t0, t0 + dur)
    for f in frames(t0, t0 + dur):
        w = (R.t(f) - t0) / dur
        rc.key(o, f, loc=pos, rot=(0, w * 1.6, 0), scale=max(0.05, math.sin(math.pi * min(0.95, w + 0.12))))


star("Star1", (-0.40, -0.22, 1.10), T_DONE + 0.02, 0.10)
star("Star2", (0.43, -0.15, 0.84), T_DONE + 0.07, 0.075)
star("Star3", (0.30, -0.20, 1.22), T_DONE + 0.12, 0.065)
star("Star4", (-0.10, -0.33, 1.20), T_FIXED, 0.075, 0.2)

# ---- the knock travels up the tower to the crooked battlement
SHOCK = rc.mat("Shock", (1.0, 0.85, 0.4), 0.5, emission=2.0)
for i, dt in enumerate((0.0, 0.05)):
    o = rc.ring("Shock%d" % i, 0.30, 0.011, material=SHOCK)
    t0 = T_TAP + dt
    show_between(o, t0, t0 + 0.13)
    for f in frames(t0, t0 + 0.13):
        w = (R.t(f) - t0) / 0.13
        z = rc.lerp(0.55, 1.03, w)
        s = (radius_at(z) + 0.05) / 0.30
        rc.key(o, f, loc=(0, 0, z), scale=(s, s, 1))

# ---- "휴": a breath let out beside the face, below eye level
for i in range(3):
    puff("Sigh%d" % i, (-0.25 - 0.03 * i, -0.26, 0.50 - 0.01 * i), (-0.17 - 0.05 * i, -0.10, -0.03 + 0.02 * i),
         0.035, 0.075 + 0.012 * i, 5.75 + 0.03 * i, 0.30, 0.95, color=(0.93, 0.95, 0.98), glow=0.25)

# ---- the plaster left on the right flank
PLASTER = rc.mat("Plaster", (0.78, 0.36, 0.17), 0.8, alpha=0.99)
PAD = rc.mat("PlasterPad", (0.92, 0.72, 0.50), 0.9, alpha=0.99)


def patch(name, a_c, z_c, length, width, turn, material, lift):
    """Rounded strip wrapped on the skin, turned by `turn` degrees on the surface."""
    r = radius_at(z_c)
    ct, st = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    nu, verts, faces = 16, [], []
    for i in range(nu + 1):
        u = (i / nu - 0.5) * length
        end = min(1.0, (length / 2 - abs(u)) / (width / 2))
        half = width / 2 * (0.35 + 0.65 * math.sqrt(max(0.0, 1 - (1 - end) ** 2)))
        for j in range(5):
            v = (j / 4 - 0.5) * 2 * half
            s, z = u * ct - v * st, u * st + v * ct
            verts.append(surf(a_c + math.degrees(s / r), z_c + z, lift))
    for i in range(nu):
        for j in range(4):
            k = i * 5 + j
            faces.append((k, k + 5, k + 6, k + 1))
    return rc.mesh_from(name, verts, faces, material)


plaster = [patch("Plaster", -128, 0.43, 0.23, 0.082, 32, PLASTER, 0.008),
           patch("PlasterPad", -128, 0.43, 0.082, 0.060, 32, PAD, 0.0105)]
holes = []
for k, (du, dv) in enumerate(((-0.082, 0.014), (-0.082, -0.014), (-0.060, 0.0), (0.060, 0.0), (0.082, 0.014),
                              (0.082, -0.014))):
    ct, st = math.cos(math.radians(32)), math.sin(math.radians(32))
    s, z = du * ct - dv * st, du * st + dv * ct
    holes.append(patch("PlasterDot%d" % k, -128 + math.degrees(s / radius_at(0.43)), 0.43 + z, 0.011, 0.011, 0,
                       CUT, 0.0115))
PL_OFF, PL_END = 5.80, 5.93
for o in plaster + holes:
    show_between(o, T_DONE, PL_END)
    for f in frames(T_DONE, PL_END):
        t = R.t(f)
        w = rc.ramp(t, PL_OFF, PL_END)
        drop_m = Matrix.Translation((-0.05 * w, -0.04 * w, -0.11 * w * w))
        rc.key_matrix(o, f, drop_m @ bm_of(t))
for f in frames(T_DONE, PL_END):
    w = rc.ramp(R.t(f), PL_OFF + 0.03, PL_END)
    rc.key_alpha(PLASTER, f, 0.99 * (1 - w))
    rc.key_alpha(PAD, f, 0.99 * (1 - w))

R.frame_stage(look_z=0.80, zoom=1.0)
print("PILE_TOP %.3f" % max((PILE[p] @ v).z for p in BRICKS.values() for v in p.local))
print("PILE_REACH %.3f" % max(math.hypot((PILE[p] @ v).x, (PILE[p] @ v).y) for p in BRICKS.values() for v in p.local))
STILLS = [-0.2, 0.07, 0.20, 0.37, 0.60, 0.77, 0.90, 1.07, 1.30, 1.47, 1.70, 1.93,
          2.07, 2.20, 2.33, 2.50, 2.67, 2.85, 2.97, 3.07, 3.20, 3.37, 3.47, 3.57,
          3.83, 3.97, 4.07, 4.20, 4.37, 4.50, 4.67, 4.83, 4.97, 5.10, 5.17, 5.30,
          5.43, 5.50, 5.60, 5.67, 5.77, 5.87, 6.00, 6.20]
if os.environ.get("CRUMBLE_STILLS"):
    STILLS = [float(s) for s in os.environ["CRUMBLE_STILLS"].split(",")]
R.finish(stills=STILLS, still_size=int(os.environ.get("CRUMBLE_SIZE", "360")))
