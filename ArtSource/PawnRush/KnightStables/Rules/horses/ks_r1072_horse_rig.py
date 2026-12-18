"""ks_r1072_horse_rig.py - the knight stables' two horse models with bones and clips (R1072, 12-17; the user, with a
picture of the aisle's lunging horses and one of the bridge's saddled horses: "다음은 입구 말과 안장말이야 시간 타이밍은
바꿔도 좋으니 애니메이션에 최적화스러운 움직임을 넣어줘").

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python ks_r1072_horse_rig.py
        -- [calm] [saddled] [--preview 0|1]

For each horse it reads the model the stables already lay (Assets/Resources/KnightStables/Models/<zone>/<asset>/<asset>.fbx,
not changed) and writes beside it <asset>_rigged.fbx: the same mesh where it was, skinned to a four-legged armature, one
take per clip (Unity: Legacy, every clip looping - KnightStablesModelImport.cs; KnightStablesHorse.cs samples them on the
devices' own clocks):

  calm (Z1_A04, the aisle; the six behind the stretching knights' half-doors are StallNeck's pictures, the rest stand)
    idle   6 s loop   breathing, a nod and a look aside, the ears flicking in turn, a tail swish, a hind leg resting
    snort  0.9 s      the warning: ears pinned, head thrown up, a fore hoof pawing, then back on its haunches, head low
    lunge  1.2 s      two bounding strides 3.9 m out into the aisle (the whole horse out of its stall), the fore hooves
                      folded up under it; keyed on the same distance curve StallNeck goes by (travel / KnightStablesTimes
                      .Travel: hard off the mark, a longer braking), so a hoof on the ground stands still there
    hold   0.6 s      out in the aisle: the weight settling forward, a stamp, the head tossed, the tail lashing
    back   3.3 s      backing into the stall in ten diagonal pairs (a fore and the hind across, the hind a moment first)

12-17 6th (the user: "애니메이션이 훨씬 좋아 졌는데 지금 움직임이 ai 스럽고 진짜 극 사실적인 움직임을 원해"): keyed curves
with smooth, eased tangents (curve, loop_curve) instead of sines and straight lines; held poses that flick to the next
(held) and slow drift (jit), so no two seconds repeat; breaths that draw in faster than they let out; every hoof lifted
and set down on its own beat at a spot worked out from the body's travel (Steps, place: lifted heel first, folded, a
breakover as it leaves); the neck, head, ears and tail are not keyed but follow through - springs driven by how the
withers or the croup speed up, slow down and turn, run over the clips in the order the game plays them (Timeline), so
they lag, overshoot and settle (the bucking neck held stiffer: driven).
  saddled (Z3_A01, the gatehouse bridge; BuckingKnights)
    idle   8 s loop   as the calm one's, its own times (the calm and the bucking knight of a row look the same)
    buck   1.0 s      under BuckingKnights' rump lift (the body itself, about the front hooves - BuckRump below is the
                      C#'s curve): the head down, both hind legs kicked out back and up, the tail up, down again, a shake
    fret   2.0 s      upset between bucks: ears pinned (red in Unity), stamping, the head tossed, the tail lashing
    bow    6 s loop   the calm one once crossed: its head lowered

The horse's frame (f, l, z): f forward (to its nose), l to its left, z up, metres, about the model's own origin. A clip
gives each bone degrees about those axes as its parent stands: p about l (seen from its left side with the nose on the
left, + is counter-clockwise: a leg's hoof back, the neck's nose down, the tail up, an ear forward), y about z (+ to its
left), r about f. A leg standing on the ground is solved in the side plane so its hoof stays where it stands (plant).

Also written: <asset>_hitbox.json beside the FBX (the horse's colliders, hitbox), stills/<horse>_rig.jpg (every vertex
coloured by its bone, from the left and from above), stills/<horse>_<clip>.jpg (the clip in frames from its left side),
stills/<horse>_rig.json (joints, clips).
"""
import json
import math
import os
import random
import shutil
import sys

import bpy
from mathutils import Matrix, Quaternion, Vector, kdtree

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, *[".."] * 5))
MODELS = os.path.join(ROOT, "Assets", "Resources", "KnightStables", "Models")
STILLS = os.path.join(HERE, "stills")
FPS = 30
# 12-17 5th (the user: "입구에 말이 더 깊숙히 돌진 해야 하고 ... 애니메이션을 좀 더 천천히 해서 사실적으로 해봐 지금 너무 빨라"): the
# whole horse comes out into the aisle - 3.9 m (KnightStablesTimes.LungeTravel; was 2.8, its front half), in two bounding
# strides over 1.0 s (was one leap in 0.4 s) - and backs in over 2.6 s in eight diagonal steps (was six in 1.1 s); its
# snort 0.9 s (was 0.6). SNORT_S, HOLD_S: the clips' lengths, KnightStablesTimes.Snort and NeckHold.
REACH = 3.9
# 12-17 6th (the user: "진짜 극 사실적인 움직임을 원해"): out over 1.2 s (3.9 m in 1.0 s asked for 1.6 g; a bolting horse
# manages about 1), held 0.6 s, back over 3.3 s (no faster than a hurried horse backs) - the cycle still 7 s. The clips'
# lengths are KnightStablesTimes.Snort, NeckOut, NeckHold and NeckBack; OUT_EASE and BACK_EASE its Travel's shares of
# speeding up and slowing down, out and back.
SNORT_S, OUT_S, HOLD_S, BACK_S = 0.9, 1.2, 0.6, 3.3
OUT_EASE, BACK_EASE = (0.38, 0.42), (0.18, 0.22)
FORE = ("UpperArm", "Forearm", "Cannon", "Pastern")
HIND = ("Thigh", "Gaskin", "HindCannon", "HindPastern")


# ---------------------------------------------------------------- the two horses (joints: f, z on the middle line; legs
# and ears also l), read off the meshes' slices (side profile, leg columns) and checked on stills/<horse>_rig.jpg

HORSES = {
    "calm": {
        "asset": "Z1/Z1_A04_calm_horse",
        "F": (0.0, -1.0, 0.0),
        "root": (-0.10, 1.25), "hip": (-0.62, 1.40), "chest": (0.40, 1.42),
        "neck": [(0.42, 1.50), (0.58, 1.92), (0.70, 2.24), (1.30, 1.88)],   # Neck1, Neck2, Head (the poll), the nose
        "ears": {"L": [(0.74, 0.17, 2.44), (0.76, 0.22, 2.61)], "R": [(0.86, -0.10, 2.44), (0.89, -0.13, 2.61)]},
        "ear_rule": ("near", 0.10, 2.45),     # a vertex over z 2.45 within 0.10 m (across) of an ear's line
        "tail": [(-0.92, 1.55), (-1.10, 1.22), (-1.18, 0.90), (-1.21, 0.55)],
        "fore": (0.28, [(0.50, 1.30), (0.52, 0.95), (0.56, 0.52), (0.57, 0.20), (0.62, 0.0)]),
        "hind": (0.31, [(-0.60, 1.38), (-0.52, 1.00), (-0.70, 0.55), (-0.64, 0.20), (-0.58, 0.0)]),
        "r_body": 0.30, "r_neck": 0.17, "r_head": 0.17, "r_tail": 0.07, "r_leg": 0.08, "r_ear": 0.03,
        "belly": 0.92, "neck_from": 0.12, "head_from": 0.45, "tail_before": -0.86, "tail_w": 0.27, "leg_f": 0.38,
    },
    "saddled": {
        "asset": "Z3/Z3_A01_saddled_horse",
        "F": (1.0, 0.0, 0.0),
        "root": (-0.95, 1.40), "hip": (-1.90, 1.58), "chest": (-0.20, 1.55),
        "neck": [(-0.40, 1.78), (-0.12, 2.20), (0.16, 2.50), (0.80, 1.98)],
        "ears": {"L": [(0.36, 0.14, 2.55), (0.40, 0.19, 2.79)], "R": [(0.36, -0.14, 2.55), (0.40, -0.19, 2.79)]},
        "ear_rule": ("material", "ears"),     # the ears are their own pieces (z3_split_horse.py), their own slot
        "tail": [(-2.20, 1.75), (-2.45, 1.40), (-2.60, 1.05), (-2.72, 0.72)],
        "fore": (0.35, [(-0.30, 1.45), (-0.22, 0.95), (-0.12, 0.55), (-0.13, 0.20), (-0.06, 0.0)]),
        "hind": (0.40, [(-1.85, 1.55), (-1.70, 1.05), (-1.95, 0.62), (-1.88, 0.20), (-1.82, 0.0)]),
        "r_body": 0.42, "r_neck": 0.20, "r_head": 0.20, "r_tail": 0.09, "r_leg": 0.10, "r_ear": 0.04,
        "belly": 0.90, "neck_from": -0.62, "head_from": -0.10, "tail_before": -2.18, "tail_w": 0.30, "leg_f": 0.42,
    },
}


# 12-17 5th (the user: "말 판정 맞춰주고" and, with a picture of a pawn standing in the air beside a saddled horse, "판정이
# 이상해 판정 제대로맞춰"): the horses' own colliders - <asset>_hitbox.json beside the rigged FBX; KnightStablesHorse.Solidify
# makes them, each on the bone it moves with, so they go where the skin goes in every clip. In the horse's frame: boxes (c
# centre, s size along f, l, z) and capsules (a to b, radius r); `floor`: a top to stand on (CourseFloor).
# The body is read off the mesh itself (trunk_boxes): seen from above, each part of it (TRUNK: the rump on the hips, the
# middle on the root, the chest on the chest) is a stack of boxes from the ground up, each as big as fits under the skin at
# its top - so no top stands out in the air beside the round of the back (the picture's pawn), and nobody slips under a
# belly. The neck and the head are capsules (NECK); not the ears, the tail, the stirrups.
TRUNK = {
    # (f from, f to, bone) along the body; the highest top (m); how far across to look (m)
    "calm": {"parts": [(-1.30, -0.75, "Hips", "rump"), (-0.75, 0.25, "Root", "middle"), (0.25, 0.75, "Chest", "chest")],
             "top": 1.75, "across": 0.60, "floor": False},
    "saddled": {"parts": [(-2.85, -2.05, "Hips", "rump"), (-2.05, -0.55, "Root", "middle"), (-0.55, 0.35, "Chest", "chest")],
                "top": 1.92, "across": 0.70, "floor": True},
}
NECK = {
    "calm": [
        {"name": "neck1", "bone": "Neck1", "kind": "capsule", "a": [0.22, 0.0, 1.42], "b": [0.56, 0.0, 1.95], "r": 0.30},
        {"name": "neck2", "bone": "Neck2", "kind": "capsule", "a": [0.56, 0.0, 1.95], "b": [0.72, 0.0, 2.25], "r": 0.27},
        {"name": "head", "bone": "Head", "kind": "capsule", "a": [0.78, 0.0, 2.18], "b": [1.12, 0.0, 1.94], "r": 0.24},
    ],
    "saddled": [
        {"name": "neck1", "bone": "Neck1", "kind": "capsule", "a": [-0.45, 0.0, 1.68], "b": [-0.10, 0.0, 2.22], "r": 0.28},
        {"name": "neck2", "bone": "Neck2", "kind": "capsule", "a": [-0.10, 0.0, 2.22], "b": [0.14, 0.0, 2.52], "r": 0.24},
        {"name": "head", "bone": "Head", "kind": "capsule", "a": [0.20, 0.0, 2.42], "b": [0.72, 0.0, 2.02], "r": 0.21},
    ],
}
STEP_F, STEP_L, STEP_Z = 0.05, 0.025, 0.05   # the look from above: grid across and along, heights tried
GIVE_L, GIVE_F = 0.05, 0.10                  # a box goes on up while it is no more than this narrower / shorter at its top
# the bones whose heads (at rest, in the horse's frame) tell the game how the frame stands in the scene
HITBOX_HEADS = ("Root", "Neck1", "UpperArm.L", "UpperArm.R", "Pastern.L")


def column_tops(cfg, ob, f0, f1, across):
    """The skin's top over each point of a grid (f, |l|) from f0 to f1 and 0 to `across`: the lower of the two sides; 0
    where there is none. The ears are left out."""
    from mathutils.bvhtree import BVHTree
    me = ob.data
    mats = [m.name.lower() if m else "" for m in me.materials]
    polys = [tuple(p.vertices) for p in me.polygons if "ears" not in mats[p.material_index]]
    bvh = BVHTree.FromPolygons([tuple(v.co) for v in me.vertices], polys)
    F, L, U = frame(cfg)
    fs = [f0 + i * STEP_F for i in range(int(round((f1 - f0) / STEP_F)) + 1)]
    ls = [j * STEP_L for j in range(int(round(across / STEP_L)) + 1)]
    tops = []
    for f in fs:
        row = []
        for l in ls:
            h = 9.0
            for side in (1.0, -1.0):
                hit = bvh.ray_cast(world(cfg, f, side * l, 4.0), -U, 8.0)
                h = min(h, hit[0].dot(U) if hit[0] is not None else 0.0)
            row.append(h)
        tops.append(row)
    return fs, ls, tops


def biggest(fs, ls, tops, z):
    """The biggest box footprint (f from, f to, half across) whose every grid point has the skin at z or over."""
    best = None
    lowest = [list(r) for r in tops]
    for r in lowest:
        for j in range(1, len(r)):
            r[j] = min(r[j], r[j - 1])           # the lowest top from the middle out to this far across
    for j in range(1, len(ls)):
        run, start = 0, 0
        for i in range(len(fs) + 1):
            ok = i < len(fs) and lowest[i][j] >= z
            if ok:
                if run == 0:
                    start = i
                run += 1
                continue
            if run >= 3:
                area = (run - 1) * STEP_F * ls[j]
                if best is None or area > best[3] + 1e-9:
                    best = (fs[start], fs[start + run - 1], ls[j], area)
            run = 0
    return best


def trunk_boxes(cfg, kind, ob):
    spec = TRUNK[kind]
    out = []
    for f0, f1, bone, part in spec["parts"]:
        fs, ls, tops = column_tops(cfg, ob, f0, f1, spec["across"])
        boxes = []
        z, lo, low_box = STEP_Z, 0.0, None
        top = None
        while z <= spec["top"] + 1e-6:
            fp = biggest(fs, ls, tops, z)
            if fp is None or fp[2] < 0.08:
                break
            if low_box is None:
                low_box = fp
            elif fp[2] < low_box[2] - GIVE_L or fp[0] > low_box[0] + GIVE_F or fp[1] < low_box[1] - GIVE_F:
                boxes.append((lo, z - STEP_Z, top))   # the box from lo up to the last height that still fitted
                lo, low_box = z - STEP_Z, fp
            top = fp
            z += STEP_Z
        if top is not None:
            boxes.append((lo, z - STEP_Z, top))
        for k, (z0, z1, (a, b, w, _)) in enumerate(boxes):
            if z1 - z0 < 0.02:
                continue
            box = {"name": "%s %d" % (part, k + 1), "bone": bone, "kind": "box",
                   "c": [round((a + b) / 2, 3), 0.0, round((z0 + z1) / 2, 3)], "s": [round(b - a, 3), round(2 * w, 3), round(z1 - z0, 3)]}
            if spec["floor"] and k == len(boxes) - 1:
                box["floor"] = True
            out.append(box)
    return out


def hitbox(cfg, kind, ob):
    return trunk_boxes(cfg, kind, ob) + NECK[kind]


def write_hitbox(cfg, kind, shapes):
    name = cfg["asset"].split("/")[-1]
    path = os.path.join(MODELS, *cfg["asset"].split("/"), name + "_hitbox.json")
    heads = [{"bone": b[0], "at": list(b[2])} for b in bone_list(cfg) if b[0] in HITBOX_HEADS]
    with open(path, "w", encoding="utf-8", newline="\r\n") as f:
        json.dump({"asset": cfg["asset"], "frame": "f forward, l left, z up (m), the model's own; ks_r1072_horse_rig.py hitbox",
                   "heads": heads, "shapes": shapes}, f, indent=1)
    return path


def frame(cfg):
    F = Vector(cfg["F"]).normalized()
    U = Vector((0, 0, 1))
    return F, U.cross(F), U          # forward, left, up: F x L = U


def world(cfg, f, l, z):
    F, L, U = frame(cfg)
    return F * f + L * l + U * z


def local(cfg, w):
    F, L, U = frame(cfg)
    return Vector((w.dot(F), w.dot(L), w.dot(U)))


# ---------------------------------------------------------------- the mesh

def load_mesh(cfg):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    name = cfg["asset"].split("/")[-1]
    bpy.ops.import_scene.fbx(filepath=os.path.join(MODELS, *cfg["asset"].split("/"), name + ".fbx"))
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    for ob in meshes:
        if ob.name.endswith("_ears"):
            # The split horse's ears hang off the neck-and-head piece with their node turned a quarter about x (the FBX
            # round trip of z3_split_horse.py): they belong on top of the head, the neck's pivot their own.
            ob.matrix_world = Matrix.Rotation(math.radians(-90.0), 4, "X") @ ob.matrix_world
    bpy.context.view_layer.update()
    for ob in meshes:
        mw = ob.matrix_world.copy()
        ob.parent = None
        ob.data.transform(mw)
        ob.matrix_world = Matrix.Identity(4)
    for o in [o for o in bpy.context.scene.objects if o.type != "MESH"]:
        bpy.data.objects.remove(o)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in meshes:
        ob.select_set(True)
    body = max(meshes, key=lambda o: len(o.data.vertices))
    bpy.context.view_layer.objects.active = body
    if len(meshes) > 1:
        bpy.ops.object.join()
    body.name = cfg["asset"].split("/")[-1]
    return body


# ---------------------------------------------------------------- the armature

def bone_list(cfg):
    """(name, parent, head (f, l, z), tail (f, l, z)) in order."""
    rf, rz = cfg["root"]
    out = [("Root", None, (rf, 0, rz), (rf + 0.3, 0, rz)),
           ("Hips", "Root", (rf, 0, rz), (cfg["hip"][0], 0, cfg["hip"][1])),
           ("Chest", "Root", (rf, 0, rz), (cfg["chest"][0], 0, cfg["chest"][1]))]
    n = cfg["neck"]
    out += [("Neck1", "Chest", (n[0][0], 0, n[0][1]), (n[1][0], 0, n[1][1])),
            ("Neck2", "Neck1", (n[1][0], 0, n[1][1]), (n[2][0], 0, n[2][1])),
            ("Head", "Neck2", (n[2][0], 0, n[2][1]), (n[3][0], 0, n[3][1]))]
    for s in ("L", "R"):
        a, b = cfg["ears"][s]
        out.append(("Ear." + s, "Head", a, b))
    t = cfg["tail"]
    for i in range(3):
        out.append(("Tail%d" % (i + 1), "Hips" if i == 0 else "Tail%d" % i, (t[i][0], 0, t[i][1]), (t[i + 1][0], 0, t[i + 1][1])))
    for fore, names in ((True, FORE), (False, HIND)):
        w, js = cfg["fore" if fore else "hind"]
        for s, sl in (("L", 1.0), ("R", -1.0)):
            parent = "Chest" if fore else "Hips"
            for i, nm in enumerate(names):
                out.append((nm + "." + s, parent, (js[i][0], w * sl, js[i][1]), (js[i + 1][0], w * sl, js[i + 1][1])))
                parent = nm + "." + s
    return out


def build_rig(cfg):
    F, L, U = frame(cfg)
    arm = bpy.data.armatures.new("KS horse rig")
    rig = bpy.data.objects.new("Armature", arm)
    bpy.context.scene.collection.objects.link(rig)
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for name, parent, h, t in bone_list(cfg):
        eb = arm.edit_bones.new(name)
        eb.head = world(cfg, *h)
        eb.tail = world(cfg, *t)
        y = (eb.tail - eb.head).normalized()
        x = (L - y * L.dot(y)).normalized()       # the bone's x is the horse's left: p bends it in the side plane
        eb.align_roll(x.cross(y))
        if parent:
            eb.parent = arm.edit_bones[parent]
            eb.use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


# ---------------------------------------------------------------- weights

def seg_dist(p, a, b):
    ab = b - a
    k = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-9)))
    return (a + ab * k - p).length


def is_ear(cfg, ob, poly_mat, vi, p):
    rule = cfg["ear_rule"]
    if rule[0] == "material":
        return poly_mat.get(vi) == rule[1]
    _, r, z0 = rule
    if p.z < z0:
        return False
    for s in ("L", "R"):
        a = Vector(cfg["ears"][s][0])
        if math.hypot(p.x - a.x, p.y - a.y) < r:
            return True
    return False


# 12-17 5th (the user, a picture: "안장말 목 뒤쪽에 찢어졌고"): the neck and the head came in at a line (a vertex in front
# of neck_from moved with the neck, one behind it with the body), so a lifted or bowed neck tore the skin and the mane
# apart at the withers. They come in over a band now (gate: none at its start, all at its end), and the weights are
# smoothed over the space around each vertex too, not only along its edges (the mane and the neck are pieces of their own).
NECK_BAND, HEAD_BAND, NEAR = 0.40, 0.40, 0.08


def gate(x, a, b):
    """0 at a, 1 at b, smooth between."""
    return ss((x - a) / (b - a))


def weigh(cfg, ob, rig):
    """Each vertex to the bones it may move with (its side's legs, the neck in front, the tail behind, an ear), by 1/d^3 of
    its distance to each bone's segment past the bone's radius - the neck and the head coming in over a band (gate);
    smoothed along the edges and over the space around it, the same at every position (the split horse's seams stay
    shut), four at most."""
    bones = {b[0]: (Vector(b[2]), Vector(b[3])) for b in bone_list(cfg)}
    rad = {}
    for n in bones:
        rad[n] = (cfg["r_body"] if n in ("Hips", "Chest") else cfg["r_neck"] if n.startswith("Neck") else
                  cfg["r_head"] if n == "Head" else cfg["r_ear"] if n.startswith("Ear") else
                  cfg["r_tail"] if n.startswith("Tail") else cfg["r_leg"])
    me = ob.data
    mats = [m.name if m else "" for m in me.materials]
    poly_mat = {}
    for poly in me.polygons:
        tag = "ears" if "ears" in mats[poly.material_index].lower() else "body"
        for v in poly.vertices:
            poly_mat[v] = tag
    fore_f = cfg["fore"][1][4][0]
    hind_f = cfg["hind"][1][4][0]
    weights = []
    ears_at = set()
    for v in me.vertices:
        p = local(cfg, v.co)
        def inverse(names):
            ws = {}
            for n in names:
                a, b = bones[n]
                ws[n] = 1.0 / max(seg_dist(p, a, b) - rad[n], 0.006) ** 3
            tot = sum(ws.values())
            return {k: w / tot for k, w in ws.items()}

        def mix(lo, hi, k):
            return {n: (1.0 - k) * lo.get(n, 0.0) + k * hi.get(n, 0.0) for n in set(lo) | set(hi)}

        if is_ear(cfg, ob, poly_mat, v.index, p):
            side = "L" if p.y > 0 else "R"
            weights.append(inverse(["Ear." + side, "Head"]))
            ears_at.add(v.index)
            continue
        base = ["Hips", "Chest"]
        if p.x < cfg["tail_before"] and abs(p.y) < cfg["tail_w"]:
            base += ["Tail1", "Tail2", "Tail3"]
        side = "L" if p.y > 0 else "R"
        if abs(p.y) > 0.03 and p.z < cfg["belly"] + 0.45:
            if abs(p.x - fore_f) < cfg["leg_f"]:
                base += [n + "." + side for n in FORE]
            if abs(p.x - hind_f) < cfg["leg_f"]:
                base += [n + "." + side for n in HIND]
        ws = inverse(base)
        gn = gate(p.x, cfg["neck_from"], cfg["neck_from"] + NECK_BAND) * gate(p.z, cfg["belly"] + 0.2, cfg["belly"] + 0.5)
        if gn > 0.0:
            wn = inverse(base + ["Neck1", "Neck2"])
            gh = gate(p.x, cfg["head_from"], cfg["head_from"] + HEAD_BAND) * gate(p.z, cfg["belly"] + 0.45, cfg["belly"] + 0.75)
            if gh > 0.0:
                wn = mix(wn, inverse(base + ["Neck1", "Neck2", "Head"]), gh)
            ws = mix(ws, wn, gn)
        weights.append({k: w for k, w in ws.items() if w > 1e-6})
    # smoothing along the edges (a vertex keeps the bones its own rule allowed)
    nb = [[] for _ in me.vertices]
    for e in me.edges:
        a, b = e.vertices
        nb[a].append(b)
        nb[b].append(a)
    norm = []
    for ws in weights:
        tot = sum(ws.values())
        norm.append({k: w / tot for k, w in ws.items()})
    for _ in range(4):
        nxt = []
        for i, ws in enumerate(norm):
            out = dict(ws)
            if nb[i]:
                for k in out:
                    avg = sum(norm[j].get(k, 0.0) for j in nb[i]) / len(nb[i])
                    out[k] = 0.5 * ws[k] + 0.5 * avg
            tot = sum(out.values()) or 1.0
            nxt.append({k: w / tot for k, w in out.items()})
        norm = nxt
    # and over the space around each vertex (a piece of its own lying on another - the mane on the neck - moves with it);
    # a vertex keeps the bones it had, the ears keep theirs
    kd = kdtree.KDTree(len(me.vertices))
    for v in me.vertices:
        kd.insert(v.co, v.index)
    kd.balance()
    near = [[j for _, j, _ in kd.find_range(v.co, NEAR)] for v in me.vertices]
    for _ in range(3):
        nxt = []
        for i, ws in enumerate(norm):
            if i in ears_at or len(near[i]) < 2:
                nxt.append(ws)
                continue
            out = {k: 0.5 * w + 0.5 * sum(norm[j].get(k, 0.0) for j in near[i]) / len(near[i]) for k, w in ws.items()}
            tot = sum(out.values()) or 1.0
            nxt.append({k: w / tot for k, w in out.items()})
        norm = nxt
    # the same weights at the same position (pieces cut apart along a seam)
    at = {}
    for v in me.vertices:
        at.setdefault(tuple(round(c, 4) for c in v.co), []).append(v.index)
    for idx in at.values():
        if len(idx) < 2:
            continue
        acc = {}
        for i in idx:
            for k, w in norm[i].items():
                acc[k] = acc.get(k, 0.0) + w / len(idx)
        for i in idx:
            norm[i] = dict(acc)
    for g in list(ob.vertex_groups):
        ob.vertex_groups.remove(g)
    groups = {n: ob.vertex_groups.new(name=n) for n in bones if n != "Root"}
    for i, ws in enumerate(norm):
        top = sorted(ws.items(), key=lambda kv: -kv[1])[:4]
        tot = sum(w for _, w in top) or 1.0
        for k, w in top:
            if w / tot > 0.002:
                groups[k].add([i], w / tot, "REPLACE")
    ob.parent = rig
    mod = ob.modifiers.new("Armature", "ARMATURE")
    mod.object = rig


# ---------------------------------------------------------------- poses

def ss(k):
    k = max(0.0, min(1.0, k))
    return k * k * (3 - 2 * k)


def ramp(t, a, b):
    return ss((t - a) / (b - a)) if b > a else (1.0 if t >= b else 0.0)


def bump(t, a, b):
    if t <= a or t >= b:
        return 0.0
    return math.sin(math.pi * (t - a) / (b - a)) ** 2


def wave(t, a, b, cycles=1.0, phase=0.0):
    """A sine of `cycles` periods over a .. b, faded in and out."""
    if t <= a or t >= b:
        return 0.0
    u = (t - a) / (b - a)
    return math.sin(2 * math.pi * (cycles * u + phase)) * math.sin(math.pi * u)


def lerp(a, b, k):
    return a + (b - a) * k


class Pose:
    def __init__(self, ik=True):
        self.rot = {}
        self.loc = [0.0, 0.0, 0.0]
        self.ik = ik        # legs solved (plant); off while only the simulated bones are wanted

    def add(self, bone, p=0.0, y=0.0, r=0.0):
        a = self.rot.setdefault(bone, [0.0, 0.0, 0.0])
        a[0] += p
        a[1] += y
        a[2] += r
        return self

    def move(self, df=0.0, dl=0.0, dz=0.0):
        self.loc[0] += df
        self.loc[1] += dl
        self.loc[2] += dz
        return self

    def p(self, bone):
        return self.rot.get(bone, (0.0, 0.0, 0.0))[0]

    def mix(self, other, k):
        """This pose moved k of the way to `other`."""
        out = Pose(self.ik)
        for n in set(self.rot) | set(other.rot):
            a = self.rot.get(n, [0.0, 0.0, 0.0])
            b = other.rot.get(n, [0.0, 0.0, 0.0])
            out.rot[n] = [lerp(a[i], b[i], k) for i in range(3)]
        out.loc = [lerp(self.loc[i], other.loc[i], k) for i in range(3)]
        return out


def rot2(v, deg):
    a = math.radians(deg)
    return Vector((v.x * math.cos(a) + v.y * math.sin(a), -v.x * math.sin(a) + v.y * math.cos(a)))


def leg_names(fore, side):
    return [n + "." + side for n in (FORE if fore else HIND)]


def leg_joints(cfg, fore):
    return [Vector(j) for j in cfg["fore" if fore else "hind"][1]]


def leg_fk(cfg, P, fore, side, ps):
    """The leg's joints in the side plane (f, z) with its bones at `ps` (p, degrees) on the body as P holds it."""
    js = leg_joints(cfg, fore)
    c = Vector(cfg["root"])
    base = P.p("Root") + P.p("Chest" if fore else "Hips")
    j0 = c + Vector((P.loc[0], P.loc[2])) + rot2(js[0] - c, base)
    pts, cum = [j0], base
    for i in range(4):
        cum += ps[i]
        pts.append(pts[-1] + rot2(js[i + 1] - js[i], cum))
    return pts, base


def flat_last(base, ps):
    """The pastern turned back to stand as it stood (the hoof flat on the ground)."""
    ps[3] = -(base + ps[0] + ps[1] + ps[2])
    return ps


def plant(cfg, P, fore, side, target, w=1.0, flat=True):
    """Leg `side` (L, R) of the fore or hind pair: its hoof's tip to `target` (f, z in the horse's frame, the body as P holds
    it), bending the knee (fore) or the hock (hind) to its length and turning the whole leg about the shoulder or hip onto
    it; w 0 .. 1 of the way from the leg's free pose in P."""
    if w <= 0.0 or not P.ik:
        return
    names = leg_names(fore, side)
    free = [P.p(n) for n in names]
    target = Vector(target)
    flex = (0.0, -0.45, 1.0, 0.0) if fore else (0.0, 0.6, -1.0, 0.0)

    def chain(k, turn):
        ps = [free[i] + flex[i] * k for i in range(4)]
        ps[0] += turn
        pts, base = leg_fk(cfg, P, fore, side, ps)
        if flat:
            flat_last(base, ps)
            pts, base = leg_fk(cfg, P, fore, side, ps)
        return ps, pts

    turn = 0.0
    k = 0.0
    for _ in range(4):
        # the length: bisect the bend (straighter is longer)
        lo, hi = -25.0, 115.0
        j0 = chain(0.0, turn)[1][0]
        want = (target - j0).length
        for _ in range(28):
            mid = 0.5 * (lo + hi)
            ps, pts = chain(mid, turn)
            if (pts[-1] - pts[0]).length > want:
                lo = mid
            else:
                hi = mid
        k = 0.5 * (lo + hi)
        ps, pts = chain(k, turn)
        have = pts[-1] - pts[0]
        need = target - pts[0]
        turn += math.degrees(math.atan2(need.x, need.y) - math.atan2(have.x, have.y))
    ps, pts = chain(k, turn)
    for i, n in enumerate(names):
        a = P.rot.setdefault(n, [0.0, 0.0, 0.0])
        a[0] = lerp(free[i], ps[i], w)


def rest_toe(cfg, fore):
    return Vector(leg_joints(cfg, fore)[4])


def stand(cfg, P, legs=None, w=1.0):
    """Every leg (or those in `legs`: (fore, side) pairs) on its own spot."""
    for fore in (True, False):
        for side in ("L", "R"):
            if legs is None or (fore, side) in legs:
                plant(cfg, P, fore, side, rest_toe(cfg, fore), w)


def lift_leg(cfg, P, fore, side, k, ahead=0.0, high=0.22):
    """A hoof off the ground: k 0 .. 1 of the way up to `high` (m), `ahead` m forward of its spot."""
    toe = rest_toe(cfg, fore)
    plant(cfg, P, fore, side, (toe.x + ahead, toe.y + high * k), 1.0, flat=False)
    names = leg_names(fore, side)
    P.add(names[3], p=(35.0 if fore else 25.0) * k)       # the hoof hangs, toe down
    P.add(names[2], p=(25.0 if fore else -15.0) * k)


# ---------------------------------------------------------------- the clips

# 12-17 6th (the user: "애니메이션이 훨씬 좋아 졌는데 지금 움직임이 ai 스럽고 진짜 극 사실적인 움직임을 원해"). What made it read as
# made up: every part moved on its own smooth curve at the same moment - sines and ease-in-outs, the head, the ears and
# the tail in step with the body, the hooves swung in even arcs, a body that sped up as gently as it stopped. Now:
#  - the clips are keyed the way an animator keys them (curve: values at times, a line through them that holds at its
#    turns), and the hooves fall in a horse's own order, hoof by hoof (Steps: when and where each lifts and lands - a hoof
#    on the ground stays where it is, its spot worked out from how far the body has gone);
#  - the neck, the head, the ears and the tail are not keyed straight on: they are simulated (FOLLOW, Timeline) - each
#    swings after where it is pulled, thrown by the body starting, stopping and pitching, and whips on to the next one;
#    over the clips played one after another (snort - lunge - hold - back; buck - fret) as one stretch of time, so a swing
#    carries on from one clip into the next;
#  - nothing comes round evenly: a breath is in quick and out slow, the ears flick and hold, a standing head drifts (jit:
#    smooth noise), each side keeps its own time;
#  - the lunge is a bolt (KnightStablesTimes.Travel: hard off the mark, a longer braking): the hinds drive, a moment in the
#    air, the fores land, again, and it props on its fores with its hinds under it; the backing is a diagonal two-beat of
#    low, short steps, no faster than a hurried horse backs (1.5 m/s at most; it was 2.2);
#  - the bucking one bucks as a horse does: its head snapped down between its fores, the back rounded, both hinds kicked out
#    (its head stays within 1.2 m of its fore hooves under the rump lift: KnNook's wall is 1.5 m before them).


def travel(k, up, down):
    """KnightStablesTimes.Travel: 0 .. 1 as k goes 0 .. 1 - the speed rising smoothly over the first `up` of it, steady,
    falling smoothly over the last `down` (no jolt at either end)."""
    k = max(0.0, min(1.0, k))
    v = 1.0 / (1.0 - 0.5 * up - 0.5 * down)

    def rise(x):                       # the ground a smoothstep speed-up covers by x (of 0.5 at x 1)
        return x * x * x - 0.5 * x * x * x * x
    if k < up:
        return v * up * rise(k / up)
    if k <= 1.0 - down:
        return v * (0.5 * up + k - up)
    return 1.0 - v * down * rise((1.0 - k) / down)


def out_at(t):
    """How far the lunging horse has come out (m) t s into its lunge (StallNeck: NeckReach on its mover, the rest on it)."""
    return REACH * travel(t / OUT_S, *OUT_EASE)


def in_at(t):
    """How far out it still is (m) t s into its backing."""
    return REACH * (1.0 - travel(t / BACK_S, *BACK_EASE))


def _slopes(ts, vs, i):
    """A key's slope: none at a turn or a hold (the curve holds there - Blender's auto clamped), else its neighbours'."""
    if i <= 0 or i >= len(ts) - 1:
        return 0.0
    a, b = vs[i] - vs[i - 1], vs[i + 1] - vs[i]
    if a * b <= 0.0:
        return 0.0
    return (vs[i + 1] - vs[i - 1]) / (ts[i + 1] - ts[i - 1])


def _hermite(t0, v0, m0, t1, v1, m1, t):
    h = t1 - t0
    u = (t - t0) / h
    u2, u3 = u * u, u * u * u
    return (2 * u3 - 3 * u2 + 1) * v0 + (u3 - 2 * u2 + u) * m0 * h + (-2 * u3 + 3 * u2) * v1 + (u3 - u2) * m1 * h


def curve(keys, t):
    """Keys [(t, v)] in order: the value at t on a smooth line through them, held before the first and after the last."""
    if t <= keys[0][0]:
        return keys[0][1]
    if t >= keys[-1][0]:
        return keys[-1][1]
    ts, vs = [k[0] for k in keys], [k[1] for k in keys]
    i = 0
    while ts[i + 1] < t:
        i += 1
    return _hermite(ts[i], vs[i], _slopes(ts, vs, i), ts[i + 1], vs[i + 1], _slopes(ts, vs, i + 1), t)


def loop_curve(keys, T, t):
    """As curve, round a loop of T s (keys within 0 .. T, the last going on into the first)."""
    t %= T
    ext = [(keys[-2][0] - T, keys[-2][1]), (keys[-1][0] - T, keys[-1][1])] + list(keys) + \
          [(keys[0][0] + T, keys[0][1]), (keys[1][0] + T, keys[1][1])]
    ts, vs = [k[0] for k in ext], [k[1] for k in ext]
    i = 1
    while ts[i + 1] < t:
        i += 1
    return _hermite(ts[i], vs[i], _slopes(ts, vs, i), ts[i + 1], vs[i + 1], _slopes(ts, vs, i + 1), t)


_JIT = {}


def jit(seed, T, t, every=0.8):
    """Smooth noise -1 .. 1, round a loop of T s: values at uneven times (about one each `every` s), the same each run."""
    key = (seed, T, every)
    if key not in _JIT:
        rnd = random.Random(seed)
        n = max(4, int(round(T / every)))
        ts = sorted(rnd.uniform(0.0, T) for _ in range(n))
        _JIT[key] = [(x, rnd.uniform(-1.0, 1.0)) for x in ts]
    return loop_curve(_JIT[key], T, t)


def held(events, t, move=0.12, T=None, start=0.0):
    """A value that holds, then goes quickly (over `move` s) to the next: events [(t, v)] in order - an ear flicked round
    and left there. With T a loop (before the first event: the last one's value), else `start` before the first."""
    if T is not None:
        t %= T
        cur = events[-1][1]
    else:
        cur = start
    out = cur
    for at, val in events:
        if t < at:
            break
        out = lerp(cur, val, ss((t - at) / move))
        cur = val
    return out


def breath(t, period, inhale=0.4):
    """0 .. 1 .. 0 each breath: in quickly (the first `inhale` of it), out slowly."""
    u = (t / period) % 1.0
    return ss(u / inhale) if u < inhale else 1.0 - ss((u - inhale) / (1.0 - inhale))


# ---- the hooves

class Steps:
    """One leg's footfalls on the ground the body goes over (`along`: t -> how far the body has gone, m along f): events
    [(lift, land, where)] in clip seconds. `where`: the spot it lands on (m along f from where it stood when `along` was
    0), ("ahead", m): that far ahead of its place under the body as it lands, or ("mid", None): half way between where
    the body is as it lands and as it lifts again (a step centred under it). A hoof on the ground stays on its spot."""

    def __init__(self, along, events, start=0.0):
        self.spots = []
        at = start
        for i, (lift, land, where) in enumerate(events):
            if isinstance(where, tuple) and where[0] == "ahead":
                to = along(land) + where[1]
            elif isinstance(where, tuple):
                again = events[i + 1][0] if i + 1 < len(events) else land
                to = 0.5 * (along(land) + along(again))
            else:
                to = where
            self.spots.append((lift, land, at, to))
            at = to
        self.start = start

    def at(self, t):
        """(spot, None) on the ground, or (from, to, k 0 .. 1 of its swing) in the air."""
        at = self.start
        for lift, land, a, b in self.spots:
            if t < lift:
                return at, None
            if t < land:
                return a, b, (t - lift) / (land - lift)
            at = b
        return at, None

    def to_lift(self, t):
        for lift, land, a, b in self.spots:
            if t < lift:
                return lift - t
        return None


# How a hoof folds through a swing (degrees more at its pastern, by how far through), how much it tips on its toe as it
# leaves the ground (the heel first), and when in the swing it is highest: a bound (high, folded right up under the
# forearm, reaching out flat to land) and a step (low and short, nearly dragged)
FOLD = {"bound": [(0.0, 0.0), (0.14, 34.0), (0.38, 58.0), (0.7, 20.0), (0.88, -8.0), (1.0, 0.0)],
        "step": [(0.0, 0.0), (0.2, 16.0), (0.5, 22.0), (0.82, 4.0), (1.0, 0.0)]}
BREAK = {"bound": 24.0, "step": 12.0}
PEAK = {"bound": (0.36, 0.44), "step": (0.45, 0.5)}


def plant_blend(cfg, P, fore, side, target, w, extra=0.0):
    """plant() to `target` with the hoof flat (w 0) or hanging as the leg carries it (w 1), and `extra` degrees more fold
    at its pastern (by w): a hoof leaving and meeting the ground without a jump."""
    names = leg_names(fore, side)
    keep = {n: list(P.rot.get(n, [0.0, 0.0, 0.0])) for n in names}
    plant(cfg, P, fore, side, target, 1.0, flat=True)
    flat = {n: P.p(n) for n in names}
    for n in names:
        P.rot[n] = list(keep[n])
    plant(cfg, P, fore, side, target, 1.0, flat=False)
    for n in names:
        P.rot[n][0] = lerp(flat[n], P.p(n), w)
    P.rot[names[3]][0] += extra * w


def place(cfg, P, fore, side, steps, t, along, high, style):
    """A leg on its Steps at t (the body `along` m on): standing on its spot, its heel coming up just before it lifts, or
    swinging to the next spot - off slowly, quickest past the middle, slowed and let down onto it - `high` m at most."""
    if not P.ik:
        return
    toe = rest_toe(cfg, fore)
    names = leg_names(fore, side)
    st = steps.at(t)
    if st[-1] is None:
        plant(cfg, P, fore, side, (toe.x + st[0] - along, toe.y), 1.0, flat=True)
        d = steps.to_lift(t)
        if d is not None and d < 0.07:
            P.add(names[3], p=BREAK[style] * ss(1.0 - d / 0.07))
        return
    a, b, k = st
    spot = lerp(a, b, ss((k - 0.06) / 0.84))
    pk = PEAK[style][0 if fore else 1]
    h = math.sin(0.5 * math.pi * k / pk) if k < pk else math.cos(0.5 * math.pi * (k - pk) / (1.0 - pk))
    w = ss(k / 0.2) * (1.0 - ss((k - 0.8) / 0.2))
    plant_blend(cfg, P, fore, side, (toe.x + spot - along, toe.y + high * h), w, (1.0 if fore else 0.7) * curve(FOLD[style], k))
    P.add(names[3], p=BREAK[style] * (1.0 - ss(k / 0.25)))


def hoof(cfg, P, fore, side, keys, t, fold=None):
    """A hoof on a path of its own (pawing, a stamp): keys [(t, f, z)] - m from its spot, up - held before and after; flat
    on the ground, hanging as it lifts, `fold` [(t, degrees)] more at its pastern."""
    if not P.ik:
        return
    toe = rest_toe(cfg, fore)
    f = curve([(k[0], k[1]) for k in keys], t)
    z = max(0.0, curve([(k[0], k[2]) for k in keys], t))
    plant_blend(cfg, P, fore, side, (toe.x + f, toe.y + z), ss(z / 0.05), curve(fold, t) if fold else 0.0)


def rest_hind(cfg, P, side):
    """A hind leg resting on its toe, the hip dropped over it (a horse standing at ease)."""
    P.add("Hips", r=-2.0 if side == "L" else 2.0)
    if not P.ik:
        return
    toe = rest_toe(cfg, False)
    plant(cfg, P, False, side, (toe.x + 0.06, toe.y + 0.05), 1.0, flat=False)
    P.add(leg_names(False, side)[3], p=28.0)


# ---- what swings by itself

# The bones the simulation moves (Timeline): (bone, its own swing in Hz, damping, the bone it hangs on (None: the body - the
# withers for the neck, the croup for the tail), how much of its parent's turning it keeps out of (its whip), degrees it is
# thrown per m/s2 of the body speeding up forward and up). Pulled toward where the clip keys it; never more than 35 degrees
# from there.
FOLLOW = [
    ("Neck1", 1.9, 0.55, None, 0.35, (-0.22, 0.25)),
    ("Neck2", 2.5, 0.50, "Neck1", 0.30, (-0.10, 0.12)),
    ("Head", 3.2, 0.48, "Neck2", 0.40, (-0.05, 0.08)),
    ("Ear.L", 5.5, 0.42, "Head", 0.45, (0.0, 0.0)),
    ("Ear.R", 5.5, 0.42, "Head", 0.45, (0.0, 0.0)),
    ("Tail1", 2.0, 0.38, None, 0.45, (0.35, -0.55)),
    ("Tail2", 1.8, 0.32, "Tail1", 0.55, (0.25, -0.35)),
    ("Tail3", 1.6, 0.28, "Tail2", 0.65, (0.15, -0.25)),
]
SIM_HZ, PREROLL, SWING_MAX = 240, 1.0, 35.0


def body_points(cfg, P, along, tilt):
    """[(f, z, pitch, yaw)] of the withers and of the croup: where their joints are (m, the body carried `along` m on and
    turned `tilt` degrees nose down about its fore hooves - the C#'s rump lift) and how the body stands there (degrees)."""
    c = Vector(cfg["root"])
    pivot = rest_toe(cfg, True)
    out = []
    for key, bone in (("chest", "Chest"), ("hip", "Hips")):
        pitch = P.p("Root") + P.p(bone)
        v = c + Vector((P.loc[0], P.loc[2])) + rot2(Vector(cfg[key]) - c, pitch)
        if tilt:
            v = pivot + rot2(v - pivot, tilt)
        yaw = P.rot.get("Root", [0.0, 0.0, 0.0])[1] + P.rot.get(bone, [0.0, 0.0, 0.0])[1]
        out.append((v.x + along, v.y, pitch + tilt, yaw))
    return out


class Timeline:
    """Clips played one after another (or round as one loop) as one stretch of time: the FOLLOW bones are simulated over
    all of it - so a swing carries on from one clip into the next - and it is cut back into its clips. parts [(name,
    seconds, fn(cfg, t, ik))]; along(t): how far the body has gone (m along f); tilt(t): the C#'s rump lift (degrees);
    driven: the neck and the head held harder to where they are keyed (x their swing) - thrown by the horse itself, not
    swinging after it."""

    def __init__(self, parts, loop=False, along=None, tilt=None, driven=1.0):
        self.parts, self.loop, self.driven = parts, loop, driven
        self.along = along or (lambda t: 0.0)
        self.tilt = tilt or (lambda t: 0.0)
        self.length = sum(p[1] for p in parts)
        self.done = {}

    def find(self, name):
        a = 0.0
        for n, sec, fn in self.parts:
            if n == name:
                return a, sec, fn
            a += sec
        raise KeyError(name)

    def primary(self, cfg, t, ik):
        a = 0.0
        for i, (n, sec, fn) in enumerate(self.parts):
            if t < a + sec or i == len(self.parts) - 1:
                return fn(cfg, min(max(t - a, 0.0), sec), ik)
            a += sec

    def run(self, cfg):
        key = cfg["asset"]
        if key in self.done:
            return self.done[key]
        dt = 1.0 / SIM_HZ
        n = int(round(self.length * SIM_HZ))
        if self.loop:
            ts, keep = [(i % n) * dt for i in range(3 * n)], 2 * n     # round three times: the last is settled
        else:
            pre = int(round(PREROLL * SIM_HZ))
            ts, keep = [0.0] * pre + [i * dt for i in range(n + 1)], pre
        m = len(ts)
        poses = [self.primary(cfg, t, False) for t in ts]
        pts = [body_points(cfg, P, self.along(t), self.tilt(t)) for P, t in zip(poses, ts)]

        def acc(col, i):
            if self.loop:
                return (col[(i + 1) % m] - 2.0 * col[i] + col[i - 1]) / (dt * dt)
            if i == 0 or i == m - 1:
                return 0.0
            return (col[i + 1] - 2.0 * col[i] + col[i - 1]) / (dt * dt)
        body = []                     # [front, back]: forward and up acceleration, pitch and yaw turning (per s2)
        for b in (0, 1):
            cols = [[p[b][j] for p in pts] for j in range(4)]
            body.append([[acc(cols[j], i) for i in range(m)] for j in range(4)])
        parent = {f[0]: f[3] for f in FOLLOW}
        sim = {}
        for bone, hz, zeta, up, whip, (gf, gz) in FOLLOW:
            d = self.driven if bone in ("Neck1", "Neck2", "Head") else 1.0
            w = 2.0 * math.pi * hz * d
            if d > 1.0:               # held by its own muscles: thrown and whipped about no further than a loose one
                zeta, whip, gf, gz = max(zeta, 0.7), whip / (d * d), gf / (d * d), gz / (d * d)
            b = 1 if bone.startswith("Tail") else 0
            chain = []
            p = up
            while p:
                chain.append(p)
                p = parent[p]
            cols = []
            for ax in (0, 1):
                tg = [P.rot.get(bone, [0.0, 0.0, 0.0])[ax] for P in poses]
                above = [sim[c][ax] for c in chain]
                th, v, col = tg[0], 0.0, []
                for i in range(m):
                    turn = body[b][2 + ax][i] + sum(acc(c, i) for c in above)
                    thrown = gf * body[b][0][i] + gz * body[b][1][i] if ax == 0 else 0.0
                    a = w * w * (tg[i] + thrown - th) - 2.0 * zeta * w * v - whip * turn
                    v += a * dt
                    th += v * dt
                    if abs(th - tg[i]) > SWING_MAX:
                        th = tg[i] + math.copysign(SWING_MAX, th - tg[i])
                        v = 0.0
                    col.append(th)
                cols.append(col)
            sim[bone] = cols
        out = {bone: [col[keep:] for col in cols] for bone, cols in sim.items()}
        self.done[key] = (out, n)
        return self.done[key]

    def pose(self, cfg, name, t):
        a, sec, fn = self.find(name)
        t = min(max(t, 0.0), sec)
        P = fn(cfg, t, True)
        sim, n = self.run(cfg)
        x = (a + t) * SIM_HZ
        if self.loop:
            x %= n
        i = int(math.floor(x))
        k = x - i
        for bone, cols in sim.items():
            r = P.rot.setdefault(bone, [0.0, 0.0, 0.0])
            for ax in (0, 1):
                col = cols[ax]
                j0 = i % len(col) if self.loop else min(i, len(col) - 1)
                j1 = (i + 1) % len(col) if self.loop else min(i + 1, len(col) - 1)
                r[ax] = lerp(col[j0], col[j1], k)
        return P


# ---- poses shared by the clips

def ears(P, both=0.0, l=0.0, r=0.0, yl=0.0, yr=0.0):
    """+ forward (- pinned back), y + turned to its left."""
    P.add("Ear.L", p=both + l, y=yl)
    P.add("Ear.R", p=both + r, y=yr)


def tail(P, up=0.0, swish=0.0):
    """Keyed at its root: the simulation swings the rest of it after it."""
    P.add("Tail1", p=up, y=swish)
    P.add("Tail2", p=up * 0.4, y=swish * 0.4)
    P.add("Tail3", p=up * 0.2, y=swish * 0.2)


def head(P, down=0.0, turn=0.0, tuck=0.0, tilt=0.0):
    """down: + nose down (the neck bowed), - head thrown up; turn: + to its left."""
    P.add("Neck1", p=down * 0.5, y=turn * 0.3)
    P.add("Neck2", p=down * 0.3, y=turn * 0.35)
    P.add("Head", p=down * 0.2 + tuck, y=turn * 0.35, r=tilt)


def gathered(cfg, P, k):
    """Back on its haunches ready to spring: the body back and its rump down, the front up a little."""
    P.move(df=-0.12 * k, dz=-0.06 * k)
    P.add("Hips", p=-8.0 * k)
    P.add("Chest", p=-4.0 * k)


# ---- the calm horse (the aisle's lungers and the stalls' standers)

def calm_idle(cfg, t, ik=True, T=6.0, seed="calm"):
    """Standing alert in its stall: two breaths a loop (in quick, out slow - 20 a minute, a horse on edge), its weight
    back onto its hinds and forward again, a look to its left with the ears there first, a toss of the head, the ears
    each flicked round and left, a swish at a fly; drifting a little all the while."""
    P = Pose(ik)
    b = breath(t, T / 2.0)
    P.add("Chest", p=-0.9 * b)
    P.move(dz=0.005 * b)
    shift = loop_curve([(0.4, 0.0), (2.2, 0.0), (3.4, 1.0), (4.6, 1.0), (5.4, 0.0)], T, t)
    P.move(df=-0.025 * shift, dz=-0.004 * shift)
    P.add("Hips", p=-1.5 * shift)
    look = loop_curve([(0.0, 0.0), (1.95, 0.0), (2.3, 1.0), (3.3, 1.0), (3.75, 0.15), (4.4, 0.0)], T, t)
    toss = loop_curve([(4.55, 0.0), (4.7, -1.0), (4.92, 0.55), (5.2, 0.0)], T, t)
    head(P, down=2.5 * jit(seed + "d", T, t) + 9.0 * toss, turn=20.0 * look + 4.0 * jit(seed + "t", T, t),
         tilt=-4.0 * look + 2.0 * jit(seed + "r", T, t))
    ears(P, l=held([(0.3, 4.0), (1.75, -8.0), (2.6, 2.0), (4.1, -22.0), (4.5, 0.0)], t, 0.1, T),
         r=held([(0.9, -18.0), (1.25, 3.0), (3.0, -6.0), (5.1, 2.0)], t, 0.1, T),
         yl=held([(1.75, 30.0), (3.5, 4.0), (5.6, 12.0)], t, 0.14, T),
         yr=held([(0.9, -28.0), (2.0, 14.0), (3.6, -4.0)], t, 0.14, T))
    tail(P, up=2.0 * jit(seed + "tp", T, t),
         swish=loop_curve([(3.55, 0.0), (3.68, 30.0), (3.95, -10.0), (4.3, 2.0), (4.7, 0.0)], T, t) + 3.0 * jit(seed + "ty", T, t))
    stand(cfg, P)
    return P


def snort(cfg, t, ik=True):
    """SNORT_S, the warning: the snort itself (a jolt through the chest, the head jerked up and shaken), the ears pinned one
    after the other, a lash of the tail, the right fore pawing - up, struck down and dragged back over the ground - and
    back onto its haunches, head low and reaching (ends in gathered(1))."""
    P = Pose(ik)
    gathered(cfg, P, curve([(0.0, 0.0), (0.3, 0.15), (0.62, 0.85), (0.9, 1.0)], t))
    P.add("Chest", p=curve([(0.1, 0.0), (0.15, -2.5), (0.3, 0.0)], t))
    head(P, down=curve([(0.0, 0.0), (0.13, -24.0), (0.3, -16.0), (0.55, 8.0), (0.9, 18.0)], t),
         turn=curve([(0.12, 0.0), (0.17, 6.0), (0.23, -5.0), (0.3, 2.0), (0.5, -7.0), (0.72, 5.0), (0.9, 0.0)], t),
         tuck=curve([(0.0, 0.0), (0.13, -8.0), (0.4, 0.0)], t))
    ears(P, l=held([(0.03, -44.0)], t, 0.1), r=held([(0.07, -42.0)], t, 0.1))
    tail(P, up=curve([(0.0, 0.0), (0.3, 14.0), (0.9, 12.0)], t),
         swish=curve([(0.08, 0.0), (0.18, 30.0), (0.34, -22.0), (0.5, 6.0), (0.62, 0.0)], t))
    stand(cfg, P, legs=[(True, "L"), (False, "L"), (False, "R")])
    hoof(cfg, P, True, "R", [(0.06, 0.0, 0.0), (0.2, 0.16, 0.2), (0.3, 0.24, 0.18), (0.36, 0.21, 0.03), (0.38, 0.2, 0.0),
                             (0.56, 0.0, 0.0)], t, [(0.06, 0.0), (0.2, 45.0), (0.3, 20.0), (0.38, 0.0)])
    return P


# The lunge's footfalls (k: 0 .. 1 of OUT_S): the fores come off first (the right, leading, then the left), the hinds
# drive and leave the ground (the right a moment after the left), a moment with all four in the air, the left fore
# lands then the right, the hinds come in under the body; again; it props on both fores well ahead of it (braking) and
# brings its hinds in under it to stand square. Each hoof's spot: ("ahead", m) of its place under the body as it lands,
# or REACH (its place when it stands out in the aisle).
LUNGE_FEET = {
    (True, "L"): [(0.16, 0.36, ("ahead", 0.30)), (0.52, 0.70, REACH)],
    (True, "R"): [(0.12, 0.42, ("ahead", 0.30)), (0.56, 0.76, REACH)],
    (False, "L"): [(0.29, 0.46, ("ahead", 0.35)), (0.60, 0.80, REACH)],
    (False, "R"): [(0.31, 0.50, ("ahead", 0.32)), (0.64, 0.84, REACH)],
}
_STEPS = {}


def lunge_steps(fore, side):
    key = ("lunge", fore, side)
    if key not in _STEPS:
        _STEPS[key] = Steps(out_at, [(a * OUT_S, b * OUT_S, w) for a, b, w in LUNGE_FEET[(fore, side)]])
    return _STEPS[key]


def lunge(cfg, t, ik=True):
    """OUT_S, out into the aisle (out_at: the body carried REACH m on): down and back on its haunches, up as the hinds
    drive, over the top in the air, down onto the fores, again; sat back on its hinds as it stops, rocked forward over its
    propped fores and back. The head low and reaching as it goes, thrown up as it stops; ears pinned, tail up."""
    P = Pose(ik)
    k = t / OUT_S
    P.move(df=curve([(0.0, -0.12), (0.1, -0.16), (0.3, 0.0), (0.84, 0.0), (0.93, 0.05), (1.0, 0.03)], k),
           dz=curve([(0.0, -0.06), (0.09, -0.10), (0.22, 0.0), (0.33, 0.11), (0.40, 0.05), (0.47, -0.04), (0.56, 0.03),
                     (0.67, 0.09), (0.73, 0.01), (0.81, -0.06), (0.9, -0.08), (1.0, -0.03)], k))
    P.add("Root", p=curve([(0.0, 0.0), (0.1, -4.0), (0.22, -9.0), (0.33, -2.0), (0.40, 5.0), (0.48, 7.0), (0.57, -3.0),
                           (0.64, -6.0), (0.71, 0.0), (0.77, 4.0), (0.88, -6.0), (1.0, -3.0)], k))
    P.add("Hips", p=curve([(0.0, -8.0), (0.1, -12.0), (0.26, 2.0), (0.45, 0.0), (0.6, 3.0), (0.8, -6.0), (0.9, -10.0),
                           (1.0, -6.0)], k))
    P.add("Chest", p=curve([(0.0, -4.0), (0.15, -6.0), (0.3, 0.0)], k))
    head(P, down=curve([(0.0, 18.0), (0.12, 22.0), (0.3, 8.0), (0.41, 14.0), (0.55, 4.0), (0.66, 8.0), (0.77, 12.0),
                        (0.87, -10.0), (1.0, -14.0)], k),
         turn=curve([(0.0, 0.0), (0.3, 4.0), (0.62, -3.0), (1.0, 2.0)], k))
    ears(P, both=curve([(0.0, -43.0), (0.85, -43.0), (1.0, -38.0)], k), l=-1.0, r=1.0)
    tail(P, up=curve([(0.0, 12.0), (0.3, 26.0), (0.8, 22.0), (1.0, 16.0)], k),
         swish=curve([(0.6, 0.0), (0.75, 8.0), (0.9, -6.0), (1.0, 0.0)], k))
    along = out_at(t)
    for fore, side in LUNGE_FEET:
        place(cfg, P, fore, side, lunge_steps(fore, side), t, along, 0.42 if fore else 0.30, "bound")
    return P


def hold(cfg, t, ik=True):
    """HOLD_S out in the aisle: settling from the stop, blowing hard, the head tossed and swung, one ear flicked round, the
    tail lashing, a stamp of the left fore."""
    P = Pose(ik)
    b = breath(t, 0.75)
    P.move(df=curve([(0.0, 0.03), (0.22, 0.0)], t),
           dz=curve([(0.0, -0.03), (0.25, 0.0)], t) + 0.008 * b + curve([(0.27, 0.0), (0.3, -0.01), (0.4, 0.0)], t))
    P.add("Root", p=curve([(0.0, -3.0), (0.3, 0.0)], t))
    P.add("Hips", p=curve([(0.0, -6.0), (0.35, -2.0), (0.6, -1.0)], t))
    P.add("Chest", p=-1.4 * b)
    head(P, down=curve([(0.0, -14.0), (0.16, -26.0), (0.32, -4.0), (0.46, -16.0), (0.6, -12.0)], t),
         turn=curve([(0.0, 2.0), (0.18, -11.0), (0.4, 9.0), (0.6, -3.0)], t),
         tilt=curve([(0.0, 0.0), (0.18, -6.0), (0.4, 6.0), (0.6, 0.0)], t))
    ears(P, both=-38.0, r=held([(0.34, -14.0), (0.5, 0.0)], t, 0.08), yr=held([(0.34, -18.0)], t, 0.1))
    tail(P, up=curve([(0.0, 16.0), (0.6, 10.0)], t),
         swish=curve([(0.0, 0.0), (0.07, 32.0), (0.2, -26.0), (0.34, 10.0), (0.46, -4.0), (0.6, 0.0)], t))
    stand(cfg, P, legs=[(True, "R"), (False, "L"), (False, "R")])
    hoof(cfg, P, True, "L", [(0.06, 0.0, 0.0), (0.2, 0.04, 0.17), (0.27, 0.02, 0.05), (0.29, 0.0, 0.0)], t,
         [(0.06, 0.0), (0.2, 35.0), (0.29, 0.0)])
    return P


# The backing's footfalls: diagonal pairs - the left fore with the right hind, then the other two - the hind a moment
# before its fore; ten pair steps (five for each leg), slower to start and to stop as the body is (their times on a clock
# that is part the clip's time and part how far back it has come); each leg's step centred under the body.
BACK_PAIRS, BACK_SWING = 10, (0.22, 0.34)


def back_lifts():
    def clock(t):
        return 0.55 * travel(t / BACK_S, *BACK_EASE) + 0.45 * t / BACK_S
    out = []
    for j in range(BACK_PAIRS):
        want, lo, hi = (j + 0.35) / (BACK_PAIRS + 0.3), 0.0, BACK_S
        for _ in range(40):
            mid = 0.5 * (lo + hi)
            lo, hi = (mid, hi) if clock(mid) < want else (lo, mid)
        out.append(0.5 * (lo + hi))
    return out


def back_steps(fore, side):
    key = ("back", fore, side)
    if key not in _STEPS:
        lifts = back_lifts()
        first = 0 if (fore and side == "L") or (not fore and side == "R") else 1
        ev = []
        for j in range(first, BACK_PAIRS, 2):
            gap = (lifts[j + 1] if j + 1 < BACK_PAIRS else BACK_S) - lifts[j]
            sw = min(max(0.62 * gap, BACK_SWING[0]), BACK_SWING[1])
            a = lifts[j] - (0.0 if fore else 0.03)
            ev.append((a, a + sw, ("mid", None)))
        a, b, _ = ev[-1]
        ev[-1] = (a, b, 0.0)                  # the last onto its place in the stall
        _STEPS[key] = Steps(in_at, ev, REACH)
    return _STEPS[key]


def back_beat(t):
    """Where it is in its pair steps (each 1)."""
    lifts = back_lifts()
    if t < lifts[0]:
        return 0.0
    for j in range(len(lifts)):
        nxt = lifts[j + 1] if j + 1 < len(lifts) else BACK_S
        if t < nxt:
            return j + (t - lifts[j]) / (nxt - lifts[j])
    return float(len(lifts))


def back(cfg, t, ik=True):
    """BACK_S back into its stall (in_at): a hurried diagonal two-beat of low, short steps - lowest as one pair carries it,
    a little surge back with each push - the hindquarters let down to step under, the head up and its poll bent, a look
    round, the ears coming off its head and turned back to listen behind it; blowing less and less."""
    P = Pose(ik)
    beat = back_beat(t)
    env = ss(t / 0.35) * (1.0 - ss((t - (BACK_S - 0.35)) / 0.35))
    P.move(df=-0.012 * math.sin(2.0 * math.pi * beat) * env,
           dz=-0.012 * (0.5 - 0.5 * math.cos(2.0 * math.pi * beat)) * env)
    P.add("Hips", p=-4.0 * env)
    P.add("Root", p=-1.5 * env)
    P.add("Chest", p=-1.2 * breath(t, 0.95) * curve([(0.0, 1.0), (BACK_S, 0.5)], t))
    head(P, down=curve([(0.0, -12.0), (0.6, -15.0), (2.2, -8.0), (BACK_S, 0.0)], t) + 1.2 * math.sin(2.0 * math.pi * beat) * env,
         turn=curve([(0.0, -3.0), (0.9, 0.0), (1.3, 11.0), (2.0, 9.0), (2.5, 0.0)], t) + 2.0 * jit("back-t", BACK_S, t),
         tuck=curve([(0.0, 0.0), (0.6, 7.0), (2.6, 4.0), (BACK_S, 0.0)], t))
    ears(P, l=held([(0.5, -30.0), (1.3, -8.0), (2.4, -14.0), (3.0, -4.0)], t, 0.12, start=-38.0),
         r=held([(0.7, -26.0), (1.5, -10.0), (2.2, -2.0), (2.9, -8.0)], t, 0.12, start=-38.0),
         yl=held([(1.3, 35.0), (2.6, 10.0)], t, 0.15), yr=held([(1.6, -30.0), (2.8, -6.0)], t, 0.15, start=-18.0))
    tail(P, up=curve([(0.0, 10.0), (1.6, 0.0)], t), swish=curve([(1.8, 0.0), (1.92, -20.0), (2.15, 8.0), (2.5, 0.0)], t))
    along = in_at(t)
    for fore in (True, False):
        for side in ("L", "R"):
            place(cfg, P, fore, side, back_steps(fore, side), t, along, 0.09 if fore else 0.07, "step")
    return P


# ---- the saddled horse (the gatehouse bridge's knights)

def saddled_idle(cfg, t, ik=True, T=8.0, seed="saddled"):
    """Standing at ease under its saddle: the left hind resting on its toe, two slow breaths a loop, ears to the sides
    and flicking, a shake of the head at a fly, a look to its right, a swish; drifting a little all the while (the calm
    and the bucking knight of a row look the same)."""
    P = Pose(ik)
    b = breath(t, T / 2.0, 0.42)
    P.add("Chest", p=-0.7 * b)
    P.move(dz=0.004 * b)
    rest_hind(cfg, P, "L")
    look = loop_curve([(0.0, 0.0), (4.5, 0.0), (4.9, 1.0), (6.1, 1.0), (6.6, 0.0)], T, t)
    shake = loop_curve([(1.6, 0.0), (1.66, 1.0), (1.74, -1.0), (1.82, 0.8), (1.9, -0.5), (2.0, 0.0)], T, t)
    head(P, down=3.0 + 2.5 * jit(seed + "d", T, t), turn=-16.0 * look + 3.5 * jit(seed + "t", T, t) + 4.0 * shake,
         tilt=5.0 * look + 7.0 * shake)
    ears(P, both=-6.0, l=held([(0.8, 6.0), (1.6, -18.0), (2.2, -4.0), (5.0, 10.0), (6.9, -2.0)], t, 0.1, T),
         r=held([(1.2, -12.0), (3.4, 4.0), (4.7, 12.0), (6.4, -6.0)], t, 0.1, T),
         yl=held([(0.8, 22.0), (3.0, 34.0), (5.0, 8.0)], t, 0.14, T),
         yr=held([(1.2, -30.0), (4.7, -8.0), (6.4, -24.0)], t, 0.14, T))
    tail(P, up=1.5 * jit(seed + "tp", T, t),
         swish=loop_curve([(5.2, 0.0), (5.32, -28.0), (5.6, 9.0), (6.0, 0.0)], T, t) + 3.0 * jit(seed + "ty", T, t))
    stand(cfg, P, legs=[(True, "L"), (True, "R"), (False, "R")])
    return P


# The C#'s rump lift for a buck (KnightStablesBucking.BuckRump; degrees, u 0 .. 1 s): fast up as it kicks, held, down,
# a small bounce.
def buck_rump(u):
    if u < 0.16:
        k = u / 0.16
        return 32.0 * (1 - (1 - k) * (1 - k))
    if u < 0.34:
        return 32.0 + 3.0 * math.sin(math.pi * (u - 0.16) / 0.18)
    if u < 0.8:
        return 32.0 * (1.0 - ss((u - 0.34) / 0.46))
    if u < 1.0:
        return 3.0 * math.sin(math.pi * (u - 0.8) / 0.2)
    return 0.0


def buck(cfg, t, ik=True):
    """1.0 s under BuckingKnights' rump lift (buck_rump: the body itself turned about its front hooves, up to 35 degrees):
    the head snapped down between its fores and the back rounded, both hinds kicked out back and up (the left a moment
    first), folded and brought down under it as the rump comes down; it lands, throws its head up and shakes it. Ears
    pinned, tail flung up. Under the lift its head stays within 1.2 m of its fore hooves (KnNook's wall is 1.5 m before
    them; ks_r1072_horse_rig.py prints how far, `-- saddled`)."""
    P = Pose(ik)
    # the head goes down first (from the end of its fretting: BUCK_EARLY of the way), the face turned back in a moment
    # after it, so the nose never pokes forward; it sits back over its fores as it kicks (they stay where they stand)
    neck = curve([(0.0, BUCK_EARLY), (0.06, 1.0), (0.42, 0.95), (0.64, 0.4), (0.82, 0.0)], t)
    tuck = curve([(0.0, BUCK_EARLY), (0.12, 1.0), (0.42, 0.95), (0.6, 0.4), (0.8, 0.0)], t)
    P.add("Neck1", p=BUCK_NECK[0] * neck)
    P.add("Neck2", p=BUCK_NECK[1] * neck)
    P.add("Head", p=BUCK_NECK[2] * tuck)
    sit = curve([(0.0, BUCK_EARLY), (0.07, 1.0), (0.5, 0.8), (0.8, 0.0)], t)
    P.move(df=-BUCK_SIT * sit, dz=-0.04 * sit)
    head(P, down=curve([(0.7, 0.0), (0.86, -14.0), (1.0, -6.0)], t),
         turn=curve([(0.84, 0.0), (0.9, 7.0), (0.95, -6.0), (1.0, 0.0)], t))
    P.add("Hips", p=curve([(0.0, 0.0), (0.07, -6.0), (0.2, 4.0), (0.6, 0.0)], t))
    P.add("Chest", p=curve([(0.0, 0.0), (0.12, 3.0), (0.7, 0.0)], t))
    ears(P, both=-44.0)
    tail(P, up=curve([(0.0, 0.0), (0.12, 30.0), (0.4, 34.0), (0.8, 10.0), (1.0, 4.0)], t),
         swish=curve([(0.5, 0.0), (0.66, 12.0), (0.82, -10.0), (1.0, 0.0)], t))
    for side, lag in (("L", 0.0), ("R", 0.03)):
        kick = curve([(0.04 + lag, 0.0), (0.2 + lag, 1.0), (0.32 + lag, 0.95), (0.5 + lag, 0.35), (0.68 + lag, 0.08),
                      (0.76 + lag, 0.0)], t)
        fold = curve([(0.3 + lag, 0.0), (0.48 + lag, 1.0), (0.7 + lag, 0.0)], t)
        P.add("Thigh." + side, p=42.0 * kick - 12.0 * fold)
        P.add("Gaskin." + side, p=10.0 * kick + 22.0 * fold)
        P.add("HindCannon." + side, p=44.0 * kick - 30.0 * fold)
        P.add("HindPastern." + side, p=30.0 * kick + 25.0 * fold)
        down = 1.0 - ss((t - 0.04 - lag) / 0.06) + ss((t - 0.62 - lag) / 0.16)
        plant(cfg, P, False, side, rest_toe(cfg, False), max(0.0, min(1.0, down)))
    stand(cfg, P, legs=[(True, "L"), (True, "R")])
    return P


# The buck's bottom: the neck's two bones and the head (degrees), how far it sits back (m); how far down its head already is
# as its fretting ends
BUCK_NECK, BUCK_SIT, BUCK_EARLY = (62.0, 18.0, -52.0), 0.3, 0.45


def fret(cfg, t, ik=True):
    """2.0 s upset between bucks: blowing hard, rocking back and forward on its legs, the head flung up twice and swung,
    the tail lashing twice, the right fore pawing and the left stamping; ears pinned but for one flick."""
    P = Pose(ik)
    env = ss(t / 0.25) * (1.0 - ss((t - 1.75) / 0.25))
    P.add("Chest", p=-1.3 * breath(t, 0.8) * env)
    P.move(df=curve([(0.0, 0.0), (0.35, -0.04), (0.9, 0.02), (1.4, -0.03), (1.6, -0.01), (2.0, -BUCK_SIT * BUCK_EARLY)], t),
           dz=-0.04 * BUCK_EARLY * ss((t - 1.6) / 0.4))
    P.add("Hips", p=curve([(0.0, 0.0), (0.35, -3.0), (0.9, 1.0), (1.4, -3.0), (2.0, 0.0)], t),
          y=curve([(0.0, 0.0), (0.7, 1.5), (1.3, -1.5), (2.0, 0.0)], t))
    head(P, down=curve([(0.0, -6.0), (0.2, -8.0), (0.38, -28.0), (0.6, 6.0), (0.85, -4.0), (1.25, -10.0), (1.42, -24.0),
                        (1.62, 4.0), (2.0, 0.0)], t),
         turn=curve([(0.0, 0.0), (0.4, 10.0), (0.7, -8.0), (1.1, 6.0), (1.5, -12.0), (2.0, 0.0)], t) + 3.0 * jit("fret-t", 2.0, t) * env,
         tilt=curve([(0.0, 0.0), (0.4, -5.0), (0.7, 6.0), (1.5, -7.0), (2.0, 0.0)], t))
    early = curve([(1.6, 0.0), (2.0, BUCK_EARLY)], t)           # the head going down for the next buck
    P.add("Neck1", p=BUCK_NECK[0] * early)
    P.add("Neck2", p=BUCK_NECK[1] * early)
    P.add("Head", p=BUCK_NECK[2] * early)
    ears(P, both=-43.0, r=held([(0.95, -22.0), (1.15, 0.0)], t, 0.08))
    tail(P, up=curve([(0.0, 4.0), (0.5, 14.0), (1.5, 12.0), (2.0, 0.0)], t),
         swish=curve([(0.15, 0.0), (0.25, 30.0), (0.42, -26.0), (0.6, 8.0), (0.75, 0.0), (1.2, 0.0), (1.3, -30.0),
                      (1.48, 24.0), (1.66, -6.0), (1.8, 0.0)], t))
    stand(cfg, P, legs=[(False, "L"), (False, "R")])
    hoof(cfg, P, True, "R", [(0.3, 0.0, 0.0), (0.45, 0.14, 0.2), (0.55, 0.2, 0.16), (0.6, 0.17, 0.03), (0.62, 0.16, 0.0),
                             (0.82, 0.0, 0.0)], t, [(0.3, 0.0), (0.45, 42.0), (0.55, 18.0), (0.62, 0.0)])
    hoof(cfg, P, True, "L", [(1.28, 0.0, 0.0), (1.42, 0.03, 0.16), (1.48, 0.01, 0.04), (1.5, 0.0, 0.0)], t,
         [(1.28, 0.0), (1.42, 32.0), (1.5, 0.0)])
    return P


def bow(cfg, t, ik=True, T=6.0):
    """The calm one once crossed: its nose down in the straw - pushing through it, lifted to chew (2.4 - 4 s) and down
    again; the left hind resting, slow breaths, ears loose to the sides, one flick, one swish. 12-17: the neck forward and
    down from the withers (bent there, not at the shoulder: 45 degrees pinched the skin under the mane), the head hanging
    nose down - read from the bridge's east end as "this one is calm"."""
    P = Pose(ik)
    b = breath(t, 3.0, 0.42)
    P.add("Chest", p=-0.6 * b)
    P.move(dz=0.004 * b)
    rest_hind(cfg, P, "L")
    chew = loop_curve([(0.0, 0.0), (2.3, 0.0), (2.7, 1.0), (3.7, 1.0), (4.2, 0.0)], T, t)
    jaw = math.sin(2.0 * math.pi * 10.0 * t / T) * chew
    P.add("Neck1", p=34.0 - 9.0 * chew + 2.0 * jit("bow-n1", T, t) * (1.0 - chew), y=3.0 * jit("bow-y1", T, t))
    P.add("Neck2", p=18.0 - 3.0 * chew + 1.5 * jit("bow-n2", T, t), y=2.0 * jit("bow-y2", T, t))
    P.add("Head", p=-6.0 + 4.0 * chew + 1.4 * jaw, y=6.0 * jit("bow-h", T, t, 0.5) * (1.0 - chew), r=3.0 * jit("bow-r", T, t))
    ears(P, both=-16.0, l=held([(1.4, -30.0), (1.65, 0.0)], t, 0.08, T), yl=-30.0 + 6.0 * jit("bow-el", T, t),
         yr=30.0 + 6.0 * jit("bow-er", T, t))
    tail(P, swish=loop_curve([(4.4, 0.0), (4.52, 24.0), (4.8, -8.0), (5.2, 0.0)], T, t) + 2.0 * jit("bow-t", T, t))
    stand(cfg, P, legs=[(True, "L"), (True, "R"), (False, "R")])
    return P


LUNGER = Timeline([("snort", SNORT_S, snort), ("lunge", OUT_S, lunge), ("hold", HOLD_S, hold), ("back", BACK_S, back)],
                  along=lambda t: out_at(t - SNORT_S) if t < SNORT_S + OUT_S else
                  (REACH if t < SNORT_S + OUT_S + HOLD_S else in_at(t - SNORT_S - OUT_S - HOLD_S)))
CALM_IDLE = Timeline([("idle", 6.0, calm_idle)], loop=True)
SADDLED_IDLE = Timeline([("idle", 8.0, saddled_idle)], loop=True)
BUCKING = Timeline([("buck", 1.0, buck), ("fret", 2.0, fret)], loop=True, tilt=lambda t: buck_rump(t) if t < 1.0 else 0.0,
                   driven=2.5)
BOWED = Timeline([("bow", 6.0, bow)], loop=True)


def clip(line, name):
    return lambda c, t: line.pose(c, name, t)


CLIPS = {
    "calm": [
        ("idle", 6.0, True, clip(CALM_IDLE, "idle")),
        ("snort", SNORT_S, False, clip(LUNGER, "snort")),
        ("lunge", OUT_S, False, clip(LUNGER, "lunge")),
        ("hold", HOLD_S, False, clip(LUNGER, "hold")),
        ("back", BACK_S, False, clip(LUNGER, "back")),
    ],
    "saddled": [
        ("idle", 8.0, True, clip(SADDLED_IDLE, "idle")),
        ("buck", 1.0, False, clip(BUCKING, "buck")),
        ("fret", 2.0, False, clip(BUCKING, "fret")),
        ("bow", 6.0, True, clip(BOWED, "bow")),
    ],
}


# ---------------------------------------------------------------- baking and export

def pose_quat(cfg, rest_q, prr):
    F, L, U = frame(cfg)
    p, y, r = (math.radians(a) for a in prr)
    q = Quaternion(U, y) @ Quaternion(F, r) @ Quaternion(L, p)
    return rest_q.inverted() @ q @ rest_q


def bake(cfg, rig, clips):
    F, L, U = frame(cfg)
    rest = {pb.name: pb.bone.matrix_local.to_quaternion() for pb in rig.pose.bones}
    rig.animation_data_create()
    made = []
    for name, seconds, loop, fn in clips:
        act = bpy.data.actions.new(name)
        act.use_fake_user = True
        rig.animation_data.action = act
        n = max(1, round(seconds * FPS))
        for i in range(n + 1):
            t = i / FPS * (seconds / (n / FPS))
            P = fn(cfg, 0.0 if (loop and i == n) else t) if loop else fn(cfg, min(t, seconds))
            for pb in rig.pose.bones:
                pb.rotation_mode = "QUATERNION"
                pb.rotation_quaternion = pose_quat(cfg, rest[pb.name], P.rot.get(pb.name, (0.0, 0.0, 0.0)))
                pb.keyframe_insert("rotation_quaternion", frame=1 + i)
                if pb.name == "Root":
                    lw = F * P.loc[0] + L * P.loc[1] + U * P.loc[2]
                    pb.location = rest["Root"].inverted() @ lw
                    pb.keyframe_insert("location", frame=1 + i)
        made.append({"name": name, "seconds": seconds, "frames": n + 1, "loop": loop})
    return made


def rest_pose(rig):
    if rig.animation_data:
        rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.rotation_quaternion = Quaternion()
        pb.location = Vector()


def export(cfg, rig, ob):
    name = cfg["asset"].split("/")[-1]
    path = os.path.join(MODELS, *cfg["asset"].split("/"), name + "_rigged.fbx")
    tm = ob.modifiers.new("triangulate", "TRIANGULATE")
    tm.quad_method = tm.ngon_method = "BEAUTY"
    tm.keep_custom_normals = True
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_move_to_index(modifier="triangulate", index=0)
    rest_pose(rig)
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
                             axis_forward="-Z", axis_up="Y", apply_scale_options="FBX_SCALE_ALL", add_leaf_bones=False,
                             bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_all_actions=True,
                             bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                             bake_anim_simplify_factor=0.0, path_mode="STRIP", mesh_smooth_type="FACE")
    ob.modifiers.remove(tm)
    return path


# ---------------------------------------------------------------- pictures

def preview_materials(cfg, ob):
    folder = os.path.join(MODELS, *cfg["asset"].split("/"))
    tex = [f for f in os.listdir(folder) if f.endswith("_BaseColor.png")]
    img = bpy.data.images.load(os.path.join(folder, tex[0])) if tex else None
    mat = bpy.data.materials.new("preview")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    if img:
        it = nt.nodes.new("ShaderNodeTexImage")
        it.image = img
        nt.links.new(it.outputs["Color"], bsdf.inputs["Base Color"])
    saved = [s.material for s in ob.material_slots]
    for s in ob.material_slots:
        s.material = mat
    return saved


def setup_render(res):
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light = "STUDIO"
    sc.display.shading.color_type = "TEXTURE"
    sc.display.shading.show_shadows = True
    sc.render.resolution_x = res
    sc.render.resolution_y = res
    sc.render.film_transparent = False
    sc.render.image_settings.file_format = "PNG"
    if sc.world is None:
        sc.world = bpy.data.worlds.new("w")
    sc.world.color = (0.92, 0.92, 0.94)


def camera(cfg, view, size, centre):
    F, L, U = frame(cfg)
    cam = bpy.data.cameras.new("cam")
    cam.type = "ORTHO"
    cam.ortho_scale = size
    ob = bpy.data.objects.new("cam", cam)
    bpy.context.scene.collection.objects.link(ob)
    d = {"left": L, "top": U * 1.0 + L * 0.0001, "three": (L * 0.8 + F * 0.6 + U * 0.35)}[view].normalized()
    ob.location = centre + d * 12.0
    ob.rotation_euler = (centre - ob.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = ob
    return ob


def grid(paths, cols, out):
    import numpy as np
    imgs = []
    for p in paths:
        im = bpy.data.images.load(p)
        w, h = im.size
        imgs.append(np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4))
        bpy.data.images.remove(im)
    h, w = imgs[0].shape[:2]
    rows = (len(imgs) + cols - 1) // cols
    big = np.ones((rows * h, cols * w, 4), dtype=np.float32)
    for i, a in enumerate(imgs):
        r, c = divmod(i, cols)
        big[(rows - 1 - r) * h:(rows - r) * h, c * w:(c + 1) * w] = a
    out_im = bpy.data.images.new("grid", cols * w, rows * h, alpha=False)
    out_im.pixels = big.ravel()
    out_im.filepath_raw = out
    out_im.file_format = "JPEG"
    out_im.save()
    bpy.data.images.remove(out_im)


def hsv(h, s, v):
    i = int(h * 6) % 6
    f = h * 6 - int(h * 6)
    p, q, t = v * (1 - s), v * (1 - f * s), v * (1 - (1 - f) * s)
    return [(v, t, p), (q, v, p), (p, v, t), (p, q, v), (t, p, v), (v, p, q)][i]


def bounds(cfg, ob):
    vs = [ob.matrix_world @ v.co for v in ob.data.vertices]
    lo = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
    hi = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    return lo, hi


def weight_picture(cfg, kind, ob, tmp):
    names = [b[0] for b in bone_list(cfg)]
    pal = {n: hsv((i * 0.381) % 1.0, 0.85, 0.95) for i, n in enumerate(names)}
    me = ob.data
    attr = me.color_attributes.new("bone", "FLOAT_COLOR", "POINT")
    gi = {g.index: g.name for g in ob.vertex_groups}
    for v in me.vertices:
        c = [0.0, 0.0, 0.0]
        for g in v.groups:
            col = pal[gi[g.group]]
            for i in range(3):
                c[i] += col[i] * g.weight
        attr.data[v.index].color = (*c, 1.0)
    sc = bpy.context.scene
    sc.display.shading.color_type = "VERTEX"
    me.color_attributes.active_color = attr
    lo, hi = bounds(cfg, ob)
    centre, size = (lo + hi) * 0.5, max(hi - lo) * 1.1
    shots = []
    for view in ("left", "top", "three"):
        cam = camera(cfg, view, size, centre)
        sc.render.filepath = os.path.join(tmp, "w_%s.png" % view)
        bpy.ops.render.render(write_still=True)
        shots.append(sc.render.filepath)
        bpy.data.objects.remove(cam)
    grid(shots, 3, os.path.join(STILLS, kind + "_rig.jpg"))
    sc.display.shading.color_type = "TEXTURE"


def clip_pictures(cfg, kind, rig, ob, made, tmp, frames=8):
    sc = bpy.context.scene
    lo, hi = bounds(cfg, ob)
    F, L, U = frame(cfg)
    reach = REACH if kind == "calm" else 0.0
    for clip in made:
        act = bpy.data.actions[clip["name"]]
        rig.animation_data.action = act
        shots = []
        for view in ("left", "three"):
            centre = (lo + hi) * 0.5
            size = max(hi - lo) * 1.35
            cam = camera(cfg, view, size, centre)
            for i in range(frames):
                f = 1 + round(i / (frames - 1) * (clip["frames"] - 1))
                sc.frame_set(f)
                sc.render.filepath = os.path.join(tmp, "c_%s_%d.png" % (view, i))
                bpy.ops.render.render(write_still=True)
                shots.append(sc.render.filepath)
            bpy.data.objects.remove(cam)
        grid(shots, frames, os.path.join(STILLS, "%s_%s.jpg" % (kind, clip["name"])))
    rest_pose(rig)


def main():
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    kinds = [x for x in a if x in HORSES] or list(HORSES)
    preview = "--preview" not in a or a[a.index("--preview") + 1] != "0"
    os.makedirs(STILLS, exist_ok=True)
    tmp = os.path.join(STILLS, "_tmp")
    os.makedirs(tmp, exist_ok=True)
    for kind in kinds:
        cfg = HORSES[kind]
        ob = load_mesh(cfg)
        shapes = hitbox(cfg, kind, ob)   # at rest, before the bones
        rig = build_rig(cfg)
        weigh(cfg, ob, rig)
        made = bake(cfg, rig, CLIPS[kind])
        path = export(cfg, rig, ob)
        tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        print("ks_horse_rig: %s -> %s (%d triangles, %d bones, clips %s)" %
              (kind, os.path.relpath(path, ROOT), tris, len(rig.data.bones), ", ".join(c["name"] for c in made)))
        print("ks_horse_rig: %s -> %s (%d shapes)" % (kind, os.path.relpath(write_hitbox(cfg, kind, shapes), ROOT), len(shapes)))
        with open(os.path.join(STILLS, kind + "_rig.json"), "w", encoding="utf-8", newline="\r\n") as f:
            json.dump({"asset": cfg["asset"], "fbx": os.path.relpath(path, ROOT).replace(os.sep, "/"),
                       "bones": [b[0] for b in bone_list(cfg)], "clips": made}, f, indent=1)
        if preview:
            setup_render(360)
            weight_picture(cfg, kind, ob, tmp)
            preview_materials(cfg, ob)
            clip_pictures(cfg, kind, rig, ob, made, tmp)
    shutil.rmtree(tmp, ignore_errors=True)   # the sheets' single frames


if __name__ == "__main__":
    main()
