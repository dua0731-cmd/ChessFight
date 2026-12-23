"""R1121, 2026-12-23 (the user: "여전히 부자연스러워 특히 물고 같이 내려갈 때 데스롤 할 때 물과 상호작용이 안됨 등등"): what a crocodile does
from its bite on, made again. Before, it rose 0.6 m higher once its jaws had shut, turned 90 degrees in the air and sank; it let
go of the pawn before its one roll. Now: its weight pulls it back over the deck's edge the way it came, whoever it holds
dragged along the planks, its tail in first and then the rest; three turns about its own axis half under, the one in its jaws
going round with it, sinking as they slow; away under water. The bite at nothing: the same slide back, no roll.

    blender -b --factory-startup -P rm_bake_crocodile_catch.py -- [preview=<dir>] [export] [tables]

Works on the shipped model (Assets/Resources/RoyalMenagerie/Animals/RM_A_Crocodile.fbx; nothing in it is changed). Writes, with
`export`, RM_A_CrocodileCatch.fbx: the eight hunt clips under their own names, frame for frame the old ones up to the bite
(frame 38), which RoyalMenagerieDressing takes in place of the old ones; with `tables`, the root's way, its pitch and roll and
the jaws' grip point for RoyalMenagerieTimes.CrocodileCatch.cs. The device has the place and the yaw, the clip's root the pitch and
the roll, as before.
Frame of the tables (the hunt test's): x off the deck's edge, y back along the bridge, z over the water; yaw 0 along the bridge
(-y), -90 at the deck."""
import math, os, re, sys
import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, *[".."] * 5))
MODEL = os.path.join(REPO, "Assets/Resources/RoyalMenagerie/Animals/RM_A_Crocodile.fbx")
OUT_FBX = os.path.join(REPO, "Assets/Resources/RoyalMenagerie/Animals/RM_A_CrocodileCatch.fbx")
TIMES = os.path.join(REPO, "Assets/Scripts/PawnRush/RoyalMenagerieTimes.cs")
OUT_CS = os.path.join(REPO, "Assets/Scripts/PawnRush/RoyalMenagerieTimes.CrocodileCatch.cs")
OPT = dict((a.split("=", 1) + [True])[:2] for a in (sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []))
FPS, BITE = 30, 38
AXIS = .28                       # the trunk's axis over the root
DECK = 1.0

# ---- the motion: s seconds from the bite -------------------------------------------------------------------------------
# the slide back: s, x, z over the water, pitch (nose up); its first row is the bite's own (from the tables)
SLIDE = {
    "Hunt":      [(.10, .325, .805, 32), (.28, .60, .755, 32), (.46, 1.16, .52, 33), (.62, 1.70, .08, 27), (.78, 2.06, -.36, 12), (.94, 2.32, -.47, 1), (1.10, 2.42, -.42, -1)],
    "HuntDeep":  [(.10, -.125, .935, 13), (.28, .24, .88, 20), (.46, .92, .64, 29), (.62, 1.56, .17, 27), (.78, 2.00, -.32, 13), (.94, 2.30, -.47, 1), (1.10, 2.42, -.42, -1)],
    "Hunt_Miss": [(.10, .335, .80, 31), (.26, .66, .70, 30), (.42, 1.28, .46, 27), (.56, 1.74, .06, 18), (.70, 1.96, -.38, 6), (.84, 2.10, -.49, -2), (1.0, 2.16, -.40, -1)],
    "HuntDeep_Miss": [(.10, -.115, .93, 13), (.26, .26, .84, 19), (.42, 1.02, .62, 25), (.56, 1.62, .13, 18), (.70, 1.92, -.36, 7), (.84, 2.09, -.49, -2), (1.0, 2.16, -.40, -1)],
}
ROLL0, ROLL1, TURNS, ROLL_UP, ROLL_DOWN = .80, 3.35, 3, .40, .90     # the death roll: from, to, whole turns, its spin up and down
CATCH_END, MISS_END = 3.9, 2.1
LETGO = 3.30
# from the slide's end on: s, x, y, z, yaw
SWIM_OFF = {
    "catch": [(1.10, 2.42, .10, -.42, -90), (1.7, 2.46, .16, -.46, -74), (2.3, 2.50, .30, -.60, -48), (2.9, 2.54, .42, -.84, -20), (3.4, 2.56, .30, -1.02, -3), (3.9, 2.56, -.10, -.94, 0)],
    "miss":  [(1.0, 2.16, .06, -.40, -84), (1.25, 2.18, .12, -.36, -58), (1.5, 2.16, .10, -.375, -28), (1.8, 2.12, -.12, -.38, -5), (2.1, 2.10, -.42, -.38, 0)],
}

def ease(x): x = min(max(x, 0.0), 1.0); return x * x * (3 - 2 * x)

def spline(rows, v0=None, v1=None):
    """A cubic through rows (time first), its slope at the ends given (or free); f(t) -> values, held past the ends."""
    a = np.array(rows, float); t, y = a[:, 0], a[:, 1:]; n = len(t); h = np.diff(t)
    A = np.zeros((n, n)); B = np.zeros((n, y.shape[1])); s = np.diff(y, axis=0) / h[:, None]
    A[0, :2] = (1, 0) if v0 is not None else (2, 1); B[0] = v0 if v0 is not None else 3 * s[0]
    A[-1, -2:] = (0, 1) if v1 is not None else (1, 2); B[-1] = v1 if v1 is not None else 3 * s[-1]
    for i in range(1, n - 1):
        A[i, i - 1:i + 2] = (h[i], 2 * (h[i - 1] + h[i]), h[i - 1]); B[i] = 3 * (h[i] * s[i - 1] + h[i - 1] * s[i])
    m = np.linalg.solve(A, B)
    def f(x):
        x = min(max(x, t[0]), t[-1]); i = min(int(np.searchsorted(t, x, "right")) - 1, n - 2); k = (x - t[i]) / h[i]
        return ((1 + 2 * k) * (1 - k) ** 2 * y[i] + k * (1 - k) ** 2 * h[i] * m[i] + k * k * (3 - 2 * k) * y[i + 1] + k * k * (k - 1) * h[i] * m[i + 1])
    return f

def spin(s):
    """The roll (degrees) and how fast (degrees a second), s from the bite."""
    T = ROLL1 - ROLL0; w = 360.0 * TURNS / (T - .5 * ROLL_UP - .5 * ROLL_DOWN)
    def speed(x): return w * ease(x / ROLL_UP) * ease((T - x) / ROLL_DOWN) if 0 < x < T else 0.0
    n = max(1, int((s - ROLL0) / .002)); x = min(max(s - ROLL0, 0.0), T)
    tot = sum(speed((i + .5) * x / n) for i in range(n)) * x / n if x > 0 else 0.0
    return min(tot, 360.0 * TURNS) if s < ROLL1 else 360.0 * TURNS, speed(s - ROLL0), w

class Way:
    """The root's place and turn from the bite on, of one clip pair."""
    def __init__(s, kind):
        s.kind, s.miss = kind, kind.endswith("Miss"); s.end = MISS_END if s.miss else CATCH_END
        p = table("Croc" + kind.replace("_Miss", "") + "Path", 4)
        if s.miss: p = table("Croc" + ("MissDeep" if "Deep" in kind else "Miss") + "Path", 4)
        s.before = p[:BITE + 1]
        g = table("CrocHuntDeepGrip" if "Deep" in kind else "CrocHuntGrip", 3); s.grip = g[:BITE + 1]
        x0, y0, z0, _ = p[BITE]; vx, vy, vz, _ = (p[BITE] - p[BITE - 1]) * FPS * .5
        p0 = 12.0 if "Deep" in kind else 32.0
        off = SWIM_OFF["miss" if s.miss else "catch"]
        s.t1 = off[0][0]
        rows = [(0, x0, z0, p0)] + [tuple(r) for r in SLIDE[kind]]
        nxt = (np.array(off[1]) - np.array(off[0])); vel = nxt[1:] / nxt[0]
        s.slide = spline(rows, (vx, vz, 0), (vel[0] * .6, vel[2] * .6, 0))
        s.off = spline(off, (vel[0] * .6, 0, vel[2] * .6, vel[3] * (.5 if not s.miss else 1)), (0, -1.0 if s.miss else -.9, 0 if s.miss else .2, 0))
        s.y0, s.y1, s.vy, s.w1 = y0, off[0][2], vy, off[0][4]
        s.yslide = spline([(0, y0, -90), (s.t1 * .5, (y0 + s.y1) / 2, -90), (s.t1, s.y1, s.w1)], (vy * .3, 0), (0, vel[3] * (.5 if not s.miss else 1)))
    def at(s, t):
        """x, y, z, yaw, pitch, roll"""
        if t <= s.t1:
            x, z, p = s.slide(t); y, w = s.yslide(t)
        else:
            x, y, z, w = s.off(t); p = s.slide(s.t1)[2] * (1 - ease((t - s.t1) / .5))
        r = 0.0
        if not s.miss:
            r, v, most = spin(t)
            z += .045 * (v / most) * math.cos(math.radians(2 * r))         # wider than deep: it bobs twice a turn
            p += 4 * (v / most) * math.sin(math.radians(r))                # and does not turn quite true
        return np.array([x, y, z, w, p, r])

# ---- the rig ------------------------------------------------------------------------------------------------------------
def load():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=MODEL, anim_offset=0.0)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE"); mesh = next(o for o in bpy.data.objects if o.type == "MESH")
    bpy.context.scene.render.fps = FPS
    acts = {a.name.split("|")[-1]: a for a in bpy.data.actions}
    return arm, mesh, acts

def use(arm, act):
    if not arm.animation_data: arm.animation_data_create()
    arm.animation_data.action = act
    if act is not None and act.slots: arm.animation_data.action_slot = act.slots[0]

def basis_at(arm, act, f):
    use(arm, act); fr = act.frame_range[0] + f; bpy.context.scene.frame_set(int(math.floor(fr)), subframe=fr - math.floor(fr))
    return {b.name: b.matrix_basis.copy() for b in arm.pose.bones}

def blend(a, b, k):
    out = {}
    for n in a:
        la, qa, _ = a[n].decompose(); lb, qb, _ = b[n].decompose()
        out[n] = Matrix.Translation(la.lerp(lb, k)) @ qa.slerp(qb, k).to_matrix().to_4x4()
    return out

class Rig:
    def __init__(s, arm):
        s.arm = arm; s.rest = {b.name: b.matrix_local.copy() for b in arm.data.bones}
        s.parent = {b.name: b.parent.name if b.parent else None for b in arm.data.bones}; s.order = []
        def walk(b): s.order.append(b.name); [walk(c) for c in b.children]
        for b in arm.data.bones:
            if b.parent is None: walk(b)
        s.local = {n: (s.rest[s.parent[n]].inverted() @ s.rest[n]) if s.parent[n] else s.rest[n] for n in s.order}
    def world(s, basis):
        m = {}
        for n in s.order: m[n] = (m[s.parent[n]] if s.parent[n] else Matrix.Identity(4)) @ s.local[n] @ basis[n]
        return m
    def basis(s, m):
        return {n: ((m[s.parent[n]] if s.parent[n] else Matrix.Identity(4)) @ s.local[n]).inverted() @ m[n] for n in s.order}
    def mirror(s, basis):
        S = Matrix.Diagonal((-1, 1, 1, 1)); m = s.world(basis); out = {}
        for n in s.order:
            o = n[:-2] + ("_r" if n.endswith("_l") else "_l") if n[-2:] in ("_l", "_r") else n
            out[n] = S @ m[o] @ s.rest[o].inverted() @ S @ s.rest[n]
        return s.basis(out)

def turn_about(m, at, axis, deg): return Matrix.Translation(at) @ Matrix.Rotation(math.radians(deg), 4, axis) @ Matrix.Translation(-at) @ m

def root_turn(p, r):
    """The root's pitch (nose up, about its own point) and its roll about the trunk's axis (the model faces -y)."""
    return Matrix.Rotation(math.radians(-p), 4, "X") @ Matrix.Translation((0, 0, AXIS)) @ Matrix.Rotation(math.radians(r), 4, "Y") @ Matrix.Translation((0, 0, -AXIS))

TAIL = ["tail_%02d" % i for i in range(1, 9)]

def pose(rig, way, t, bite, swims, jaw_bite):
    """The bones t s from the bite (basis): the bite's own pose let go into the swim's, the tail and the legs after the trunk."""
    x, y, z, w, p, r = way.at(t)
    miss = way.miss
    # the swim under it: its tail beats hard as it pushes off and rolls, slower as it dies down; whole beats at the end
    beats = 2.0 if miss else 5.0
    phase = beats * (t / way.end) ** (.85 if not miss else .9)
    sw = swims[int(round(phase * (len(swims) - 1))) % (len(swims) - 1)]
    k = ease((t - .12) / (.62 if not miss else .5))
    b = blend(bite, sw, k)
    # its jaws: shut on the one it holds, let go at LETGO, then as the swim's
    hold = 1 - (ease(t / .1) if miss else ease((t - LETGO) / .4))       # (at nothing: snapped shut)
    lj, qj, _ = b["jaw"].decompose(); qb = jaw_bite.to_quaternion()
    b["jaw"] = Matrix.Translation(lj) @ qj.slerp(qb, hold).to_matrix().to_4x4()
    b["root"] = rig.local["root"].inverted() @ root_turn(p, r) @ rig.local["root"]
    m = rig.world(b)
    R = root_turn(p, r).to_3x3()
    fwd, up, left = (R @ Vector((0, -1, 0))).normalized(), (R @ Vector((0, 0, 1))).normalized(), (R @ Vector((1, 0, 0))).normalized()
    v = 0.0 if miss else spin(t)[1] / 560.0
    e = .02
    pv = (way.at(t + e)[4] - way.at(max(t - e, 0))[4]) / (t + e - max(t - e, 0)) / 100.0
    zv = (way.at(t + e)[2] - way.at(max(t - e, 0))[2]) / (t + e - max(t - e, 0))
    def bend(chain, axis, each):
        for i, n in enumerate(chain):
            at = m[n].translation.copy(); d = each(i) if callable(each) else each
            for c in rig.order:
                q = c
                while q and q != n: q = rig.parent[q]
                if q == n: m[c] = turn_about(m[c], at, axis, d)
    # the tail: wrung after the trunk's roll, dragged up behind as the body drops, whipping from side to side in the roll
    if abs(v) > 1e-4: bend(TAIL, fwd, lambda i: 7.5 * v)
    if abs(v) > 1e-4: bend(TAIL, up, lambda i: 6.0 * v * math.sin(math.radians(r) * 1.0 - i * .45))
    lift = max(-1.0, min(1.0, -zv / 3.0)) * (1 - ease((t - .7) / .5))
    if abs(lift) > 1e-4: bend(TAIL, left, lambda i: -5.5 * lift)
    # its trunk curls into the roll, its head shakes who it holds
    if not miss:
        shake = v * 7 * math.sin(math.radians(r) + .6)
        bend(["spine_02", "spine_03", "neck_01"], up, lambda i: shake)
        jerk = math.exp(-((t - .17) / .07) ** 2)
        bend(["neck_01"], left, lambda i: 5 * jerk)
    else:
        toss = math.exp(-((t - .13) / .07) ** 2)
        bend(["neck_01", "head"], left, lambda i: 4 * toss)
    # its legs: thrown out by the roll, after the trunk; pushing at the deck as it slides
    for sd, sg in (("l", 1), ("r", -1)):
        push = math.sin(math.pi * min(max((t - .02) / .5, 0), 1))
        for n, a in (("upperarm_" + sd, 16), ("thigh_" + sd, 20)):
            if v > 1e-4:
                bend([n], fwd, lambda i: (-sg * a * v + 9 * v))
        if push > 1e-4: bend(["upperarm_" + sd], left, lambda i: -14 * push)
    return rig.basis(m), m, way.at(t)

def bake(arm):
    rig = Rig(arm); acts = ACTS; out = {}
    sw = acts["AN_Crocodile_Swim"]; n = int(round(sw.frame_range[1] - sw.frame_range[0]))
    swims = [basis_at(arm, sw, f) for f in range(n + 1)]
    for kind in SLIDE:
        way = Way(kind); base = "AN_Crocodile_" + kind.replace("_Miss", ""); tail = "_Miss" if way.miss else ""
        old = acts[base + "_R" + tail]
        first = [basis_at(arm, old, f) for f in range(BITE + 1)]; bite = first[BITE]
        firstL = [basis_at(arm, acts[base + "_L" + tail], f) for f in range(BITE + 1)]
        N = int(round(way.end * FPS))
        poses, worlds, ways = [], [], []
        # the grip point rides on the head bone from the bite on
        mb = rig.world(bite); O = Matrix.Translation((way.before[BITE][0], way.before[BITE][1], way.before[BITE][2])) @ Matrix.Rotation(math.radians(-90), 4, "Z")
        gl = (O @ mb["head"]).inverted() @ Vector(way.grip[BITE]); grips = []
        for f in range(1, N + 1):
            b, m, a = pose(rig, way, f / FPS, bite, swims, bite["jaw"])
            poses.append(b); worlds.append(m); ways.append(a)
            O = Matrix.Translation(a[:3]) @ Matrix.Rotation(math.radians(a[3]), 4, "Z"); grips.append(O @ m["head"] @ gl)
        # onto the swim's first frame at the end
        for i in range(6):
            j = N - 6 + i; k = ease((i + 1) / 6); poses[j] = blend(poses[j], swims[0], k)
        out[kind] = dict(way=way, first=first, firstL=firstL, poses=poses, posesL=[rig.mirror(b) for b in poses], ways=ways, grips=grips, worlds=worlds)
        d = np.array([a for a in ways]); v = np.diff(d[:, :3], axis=0) * FPS; ac = np.diff(v, axis=0) * FPS
        print("%s: %d frames after the bite; root at most %.1f m/s, %.0f m/s2; rolls %.0f deg; ends at %s" % (kind, N, np.linalg.norm(v, axis=1).max(), np.linalg.norm(ac, axis=1).max(), d[-1, 5], np.round(d[-1], 2)))
    return rig, out

# ---- the preview --------------------------------------------------------------------------------------------------------
def material(name, c):
    m = bpy.data.materials.new(name); m.diffuse_color = c; return m

def preview(arm, mesh, rig, out, where):
    os.makedirs(where, exist_ok=True)
    sc = bpy.context.scene
    bpy.ops.mesh.primitive_cube_add(size=1, location=(-1.4, 0, DECK - .12), scale=(2.8, 9, .24)); bpy.context.object.data.materials.append(material("deck", (.55, .35, .18, 1)))
    bpy.ops.mesh.primitive_plane_add(size=1, location=(3, 0, 0)); w = bpy.context.object; w.scale = (12, 14, 1); w.data.materials.append(material("water", (.1, .4, .5, .55)))
    bpy.ops.mesh.primitive_uv_sphere_add(radius=.16, location=(0, 0, 0)); pawn = bpy.context.object; pawn.data.materials.append(material("pawn", (.95, .9, .8, 1)))
    pawn.scale = (1, 1, 2.4)
    mesh.data.materials.clear(); mesh.data.materials.append(material("croc", (.25, .5, .2, 1)))
    # belly pale: by the rest pose's normals
    mesh.data.materials.append(material("belly", (.9, .8, .4, 1)))
    for poly in mesh.data.polygons: poly.material_index = 1 if poly.normal.z < -.45 else 0
    use(arm, None)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens_unit = "FOV"; cam.data.angle = math.radians(52)
    sc.render.engine = "BLENDER_WORKBENCH"; sc.display.shading.color_type = "MATERIAL"; sc.display.shading.show_shadows = True
    sc.render.resolution_x, sc.render.resolution_y = 320, 210
    sc.render.image_settings.file_format = "PNG"
    kinds = OPT.get("kinds", "Hunt").split(","); step = int(OPT.get("step", 2))
    for kind in kinds:
        o = out[kind]; frames = list(range(0, BITE + len(o["poses"]) + 1))[BITE - 4::step]
        frames = frames[:int(OPT.get("most", 48))]
        deepest = 0
        for view in OPT.get("views", "side,low").split(","):
            shots = []
            for f in frames:
                if f <= BITE: b, a, g = o["first"][f], np.r_[o["way"].before[f], 0, 0], o["way"].grip[f]
                else: b, a, g = o["poses"][f - BITE - 1], o["ways"][f - BITE - 1], o["grips"][f - BITE - 1]
                arm.matrix_world = Matrix.Translation(a[:3]) @ Matrix.Rotation(math.radians(a[3]), 4, "Z") @ BASE
                for pb in arm.pose.bones: pb.matrix_basis = b[pb.name]
                rr = Matrix.Rotation(math.radians(a[3]), 4, "Z") @ Matrix.Rotation(math.radians(a[5]), 4, "Y")
                pawn.hide_render = kind.endswith("Miss"); pawn.rotation_mode = "QUATERNION"; pawn.location = Vector(g) + rr @ Vector((0, 0, -.1)); pawn.rotation_quaternion = rr.to_quaternion()
                eye, look = (Vector((3.6, -5.2, 2.4)), Vector((1.2, 0, .3))) if view == "side" else (Vector((6.6, 1.4, .8)), Vector((1.2, 0, .35)))
                cam.location = eye; cam.rotation_mode = "QUATERNION"; cam.rotation_quaternion = (look - eye).to_track_quat("-Z", "Y")
                sc.render.filepath = os.path.join(where, "_f.png"); bpy.ops.render.render(write_still=True)
                im = bpy.data.images.load(sc.render.filepath, check_existing=False); px = np.empty(320 * 210 * 4, np.float32); im.pixels.foreach_get(px); bpy.data.images.remove(im)
                shots.append(px.reshape(210, 320, 4)[::-1])
                if view == "side" and f > BITE:
                    ev = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get()); co = np.empty(len(ev.data.vertices) * 3, np.float32); ev.data.vertices.foreach_get("co", co)
                    co = co.reshape(-1, 3) @ np.array(ev.matrix_world.to_3x3()).T + np.array(ev.matrix_world.translation)
                    inn = co[(co[:, 0] < -.02) & (co[:, 2] < DECK) & (co[:, 2] > DECK - .24)]
                    if len(inn): print("  %s s %.2f: %d corners in the deck, %.2f deep" % (kind, (f - BITE) / FPS, len(inn), DECK - inn[:, 2].min()))
            cols = 6; rows = -(-len(shots) // cols); sheet = np.ones((rows * 210, cols * 320, 4), np.float32)
            for i, s in enumerate(shots): sheet[i // cols * 210:(i // cols + 1) * 210, i % cols * 320:(i % cols + 1) * 320] = s
            im = bpy.data.images.new("sheet", cols * 320, rows * 210); im.pixels.foreach_set(sheet[::-1].ravel()); im.filepath_raw = os.path.join(where, "%s_%s.png" % (kind, view)); im.file_format = "PNG"; im.save()
    if os.path.exists(os.path.join(where, "_f.png")): os.remove(os.path.join(where, "_f.png"))

# ---- out ----------------------------------------------------------------------------------------------------------------
def table(name, k):
    """A table's rows, from the file they are in now (the new ones begin with the same frames up to the bite)."""
    for path in (OUT_CS, TIMES):
        if not os.path.exists(path): continue
        m = re.search(r"float\[\] " + name + r"\s*=\s*\{(.*?)\};", open(path, encoding="utf-8-sig").read(), re.S)
        if m: return np.array([float(x) for x in re.findall(r"(-?\d+\.\d+)f", m.group(1))]).reshape(-1, k)
    raise KeyError(name)

def tables(out):
    rows = {}
    for kind, name in (("Hunt", "CrocHuntPath"), ("Hunt_Miss", "CrocMissPath"), ("HuntDeep", "CrocHuntDeepPath"), ("HuntDeep_Miss", "CrocMissDeepPath")):
        o = out[kind]; rows[name] = [tuple(r) for r in o["way"].before] + [tuple(a[:4]) for a in o["ways"]]
        if "Miss" not in kind:
            rows[name.replace("Path", "Grip")] = [tuple(g) for g in o["way"].grip] + [tuple(g) for g in o["grips"]]
    rows["CrocCatchTurn"] = [(0.0, 0.0)] * (BITE + 1) + [(a[4], a[5]) for a in out["Hunt"]["ways"]]
    what = dict(CrocHuntPath="the shallow bite's root: x, y, z, yaw", CrocMissPath="the shallow bite's at nothing", CrocHuntDeepPath="the deep bite's root",
                CrocMissDeepPath="the deep bite's at nothing", CrocHuntGrip="the jaws' grip point, the shallow bite: x, y, z", CrocHuntDeepGrip="the deep bite's",
                CrocCatchTurn="pitch (nose up; from the bite on) and roll (toward its left with the deck on its right ahead) of the catch")
    t = ["namespace ChessFight.PawnRush", "{", "    // Written by ArtSource/PawnRush/RoyalMenagerieModels/animals/crocodile/rm_bake_crocodile_catch.py (R1121, 12-23): what a",
         "    // crocodile does h s into its hunt, %d frames a second - up to the bite (frame %d) the hunt test's own (hunt_path.json," % (FPS, BITE),
         "    // miss_path.json: 12-22), from it on the slide back into the water, the death roll and its way off. The test's frame:", "    // x off the deck's edge, y back along the bridge, z over the water; yaw 0 along the bridge, -90 at the deck.",
         "    public static partial class RoyalMenagerieTimes", "    {",
         "        public const float CrocLetGoH = %.3ff;    // the jaws let go" % (BITE / FPS + LETGO), ""]
    for name, r in rows.items():
        t += ["        // " + what[name], "        public static readonly float[] %s =" % name, "        {"]
        t += ["            " + " ".join(("%.3ff," if i == 3 or len(q) == 2 else "%.4ff,") % (v + 0.0) for i, v in enumerate(q)) for q in r] + ["        };", ""]
    t[-1:] = ["    }", "}", ""]
    open(OUT_CS, "w", encoding="utf-8", newline="").write("\r\n".join(t)); print("wrote", OUT_CS)

def export(arm, mesh, out):
    sys.path.insert(0, os.path.join(HERE, "..", "tiger"))
    import rm_clip_lib as C
    for a in list(bpy.data.actions): a.use_fake_user = False
    use(arm, None)
    for t in list(arm.animation_data.nla_tracks): arm.animation_data.nla_tracks.remove(t)
    for a in list(bpy.data.actions): bpy.data.actions.remove(a)
    for pb in arm.pose.bones: pb.rotation_mode = "QUATERNION"
    names = [b.name for b in arm.data.bones]; clips = []
    for kind, o in out.items():
        tail = "_Miss" if o["way"].miss else ""
        for sd, first, rest in (("_R", o["first"], o["poses"]), ("_L", o["firstL"], o["posesL"])):
            seq = first + rest; last = {}
            for b in seq:                                      # quaternions the short way from frame to frame
                for n in names:
                    q = b[n].to_quaternion()
                    if n in last and q.dot(last[n]) < 0: q.negate()
                    last[n] = q
            clips.append(dict(name="AN_Crocodile_" + kind.replace("_Miss", "") + sd + tail, frames=list(range(len(seq))), loop=False, bones=names, basis=lambda f, seq=seq: seq[f]))
    C.bake(arm, clips)
    # beside the bones an empty where the model has its mesh: with one node alone Unity would fold it into the file's own, and
    # the clips' paths would no longer be the model's
    keep = bpy.data.objects.new("", None); nm = mesh.name; mesh.name = nm + ".mesh"; keep.name = nm
    bpy.context.scene.collection.objects.link(keep); keep.matrix_world = mesh.matrix_world
    C.activate(arm, keep); C.drop_unit_scale_curves(); arm.animation_data.action = None
    bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, object_types={"ARMATURE", "EMPTY"}, axis_forward="-Z", axis_up="Y",
                             apply_scale_options="FBX_SCALE_ALL", add_leaf_bones=False, use_armature_deform_only=True, path_mode="STRIP",
                             bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False,
                             bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.0)
    print("exported %s (%.0f KB)" % (OUT_FBX, os.path.getsize(OUT_FBX) / 1024))

def read_back(out):
    """The new file against the model: the same nodes at rest, the same bones up to the bite."""
    from io_scene_fbx import parse_fbx
    def nodes(path):
        root, _ = parse_fbx.parse(path); got = {}
        ob = next(e for e in root.elems if e.id == b"Objects")
        for e in ob.elems:
            if e.id != b"Model": continue
            pr = next(x for x in e.elems if x.id == b"Properties70")
            got[e.props[1].split(b"\x00")[0].decode()] = {q.props[0].decode(): [float(v) for v in q.props[4:7]] for q in pr.elems if q.props[0] in (b"Lcl Translation", b"Lcl Scaling", b"PreRotation")}
        return got
    a, b = nodes(MODEL), nodes(OUT_FBX); worst = 0.0
    print("nodes in the model and not here:", sorted(set(a) - set(b)), "; here and not there:", sorted(set(b) - set(a)))
    for n in set(a) & set(b):
        for k in set(a[n]) | set(b[n]):
            d = max(abs(x - y) for x, y in zip(a[n].get(k, [0, 0, 0] if "Scal" not in k else [1, 1, 1]), b[n].get(k, [0, 0, 0] if "Scal" not in k else [1, 1, 1])))
            if d > .01 and n not in ("Crocodile",): print("  ", n, k, a[n].get(k), b[n].get(k))
    arms = []
    for path in (MODEL, OUT_FBX):
        bpy.ops.wm.read_factory_settings(use_empty=True); bpy.context.scene.render.fps = FPS
        bpy.ops.import_scene.fbx(filepath=path, anim_offset=0.0)
        arm = next(o for o in bpy.data.objects if o.type == "ARMATURE"); acts = {x.name.split("|")[-1]: x for x in bpy.data.actions if x.name.startswith("Crocodile rig|")}; got = {}
        for n in ("AN_Crocodile_Hunt_R", "AN_Crocodile_HuntDeep_L", "AN_Crocodile_Hunt_L_Miss"):
            use(arm, acts[n]); f0 = acts[n].frame_range[0]; got[n, "len"] = acts[n].frame_range[1] - f0
            for f in (0, 20, 38, 60, 100):
                bpy.context.scene.frame_set(int(f0) + f); bpy.context.view_layer.update()
                got[n, f] = {p.name: np.array(arm.matrix_world @ p.matrix) for p in arm.pose.bones}
        arms.append(got)
    for k in arms[0]:
        if k[1] == "len": print(k[0], "frames", arms[0][k], "->", arms[1][k]); continue
        print("  ", k, "bones at most %.4f off the model's old clip" % max(np.abs(arms[0][k][n] - arms[1][k][n]).max() for n in arms[0][k]))

if __name__ == "__main__":
    ARM, MESH, ACTS = load()
    BASE = ARM.matrix_world.copy()
    RIG, CLIPS = bake(ARM)
    if "tables" in OPT: tables(CLIPS)
    if "preview" in OPT: preview(ARM, MESH, RIG, CLIPS, OPT["preview"])
    if "export" in OPT:
        export(ARM, MESH, CLIPS); read_back(CLIPS)
