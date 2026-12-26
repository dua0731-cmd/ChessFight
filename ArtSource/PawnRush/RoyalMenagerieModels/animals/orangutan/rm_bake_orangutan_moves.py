"""rm_bake_orangutan_moves.py - the orangutan's moves (rm_orang_moves.py, rm_orang_acts.py) baked into Unity's own model file
(R1121, 12-22, the user: "평소에 가만히 있는게 아니라 제자리에서 다리 손 몸 웃기게 움직이면서 ... 이 모든 것 지금방식대로 자연스럽게 연출 해",
"손가락 움직임도 다 계산해서 자연스럽게 해").

    python rm_bake_orangutan_moves.py [--only=Come1,Up1 | --redo=Come1,Up1] [--jobs=6] [--no-bake] [--install]

A plain Python with numpy runs it; Blender (found below, or $BLENDER) is only started to read and to write the FBX:
  1. the rig out of Assets/Resources/RoyalMenagerie/Animals/RM_A_Orangutan.fbx (mesh, weights, rest) - once, kept in the work folder;
  2. every move solved in numpy, 30 frames a second, and measured (the lines printed: what falls short, goes under the floor or into
     the body, moves too fast; nothing printed for a part that is right); then the moves against each other (JOIN: each begins where
     the ones before it end) and against the floor and the step beside the lane (UNDER);
  3. the same file written again with those takes (AN_Orangutan_<move>) in place of the ones it had, read back and compared: mesh,
     weights and rest as they were, every bone of every move where numpy put it;
  4. --install: over Unity's file (its .meta is not touched).
--redo solves only these again and takes the others from the last run: only when nothing those are made of has changed since.
The root bone carries the way it walks: Unity puts the model where the move starts (OrangutanMotion).
"""
import math
import os
import shutil
import subprocess
import sys
import tempfile
import time

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
ROOT = os.path.normpath(os.path.join(HERE, *[".."] * 5))
UNITY = os.path.join(ROOT, "Assets", "Resources", "RoyalMenagerie", "Animals", "RM_A_Orangutan.fbx")
WORK = os.path.join(tempfile.gettempdir(), "ChessFight_RM_anim")
RIG, MOVES, OUT = (os.path.join(WORK, n) for n in ("orangutan_rig.npz", "orangutan_moves.npz", "RM_A_Orangutan.fbx"))
SRC = os.path.join(WORK, "RM_A_Orangutan_source.fbx")          # the file the rig was read from: the one the takes go into
PREFIX = "AN_Orangutan_"
JOIN = .02                                                     # a joint from one move's end to the next one's start, m
UNDER = {"hand": .17, "arm": .12, "foot": .06}                 # its skin in the floor or in the step beside its lane, m (the most is hair)
FPS = 30

try:
    import bpy
except ImportError:
    bpy = None
import numpy as np                                                # noqa: E402


# ------------------------------------------------------------------------------------------------ in Blender

def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path, anim_offset=0.0)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    return arm, next(o for o in bpy.data.objects if o.type == "MESH")


def facts(arm, low):
    me = low.data
    bones = arm.data.bones
    names = [b.name for b in bones]
    n = len(me.vertices)
    v = np.zeros(n * 3)
    me.vertices.foreach_get("co", v)
    W = np.zeros((n, len(names)))
    gi = {g.index: names.index(g.name) for g in low.vertex_groups if g.name in names}
    for i, x in enumerate(me.vertices):
        for g in x.groups:
            if g.group in gi:
                W[i, gi[g.group]] = g.weight
    W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
    me.calc_loop_triangles()
    tri = np.zeros(len(me.loop_triangles) * 3, int)
    me.loop_triangles.foreach_get("vertices", tri)
    return dict(names=np.array(names), parent=np.array([names.index(b.parent.name) if b.parent else -1 for b in bones]),
                rest=np.array([[list(r) for r in b.matrix_local] for b in bones]), length=np.array([b.length for b in bones]),
                v=v.reshape(-1, 3), W=W, tri=tri.reshape(-1, 3), arm_world=np.array(arm.matrix_world), mesh_world=np.array(low.matrix_world))


def drop_actions(arm):
    arm.animation_data_clear()
    for a in list(bpy.data.actions):
        bpy.data.actions.remove(a)
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.matrix_basis.identity()
    bpy.context.view_layer.update()


def dump(src, out):
    arm, low = load(src)
    drop_actions(arm)
    np.savez(out, **facts(arm, low))
    print("[orangutan] rig read:", len(low.data.vertices), "points,", len(arm.data.bones), "bones")


def drop_scale_curves():
    """No scale key reaches Unity: the exporter keys every channel, the bones' scale only ever holds 1."""
    import io_scene_fbx.fbx_utils as FU
    cls = FU.AnimationCurveNodeWrapper
    orig = cls.get_final_data

    def get_final_data(self, scene, ref_id, force_keep=False):
        for item in orig(self, scene, ref_id, force_keep):
            if item[3] == "Lcl Scaling" and all(len(c[2][1]) == 0 or float(np.ptp(np.asarray(c[2][1], float))) < 1e-5 for c in item[2].values()):
                continue
            yield item
    cls.get_final_data = get_final_data


def take(arm, name, names, Q, L):
    """One action: every bone's turn and shift, a key a frame."""
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    slot = act.slots.new(id_type="OBJECT", name=arm.name)
    bag = act.layers.new("moves").strips.new(type="KEYFRAME").channelbag(slot, ensure=True)
    n = len(Q)
    Q = Q.copy()
    for k in range(1, n):                               # the nearer of the two quaternions for the same turn
        Q[k][(Q[k] * Q[k - 1]).sum(1) < 0] *= -1
    co = np.zeros(n * 2)
    co[0::2] = np.arange(n)
    for b, bone in enumerate(names):
        for path, V, m in (("rotation_quaternion", Q, 4), ("location", L, 3)):
            for c in range(m):
                fc = bag.fcurves.new('pose.bones["%s"].%s' % (bone, path), index=c, group_name=bone)
                fc.keyframe_points.add(n)
                co[1::2] = V[:, b, c]
                fc.keyframe_points.foreach_set("co", co)
                fc.keyframe_points.foreach_set("interpolation", np.ones(n, int))        # linear
                fc.update()
    return act, slot


def bake(src, moves, out):
    arm, low = load(src)
    before = facts(arm, low)
    drop_actions(arm)
    D = np.load(moves)
    names = [str(x) for x in D["bones"]]
    clips = [str(c) for c in D["clips"]]
    ad = arm.animation_data_create()
    for c in clips:
        act, slot = take(arm, PREFIX + c, names, D[c + "/Q"], D[c + "/L"])
        track = ad.nla_tracks.new()
        track.name = PREFIX + c
        strip = track.strips.new(PREFIX + c, 0, act)
        strip.name = PREFIX + c
        strip.action_slot = slot
        strip.extrapolation = "NOTHING"
    sc = bpy.context.scene
    sc.render.fps, sc.render.fps_base = FPS, 1.0
    sc.frame_start, sc.frame_end = 0, max(len(D[c + "/Q"]) for c in clips) - 1
    for pb in arm.pose.bones:
        pb.matrix_basis.identity()
    # the file's own node pose must be the rest (Unity's pose before any clip, and the light mesh is bound through it): the exporter
    # writes the pose of the current frame, so it is one before every take
    sc.frame_set(-1000)
    drop_scale_curves()
    bpy.ops.object.select_all(action="DESELECT")
    low.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y", use_mesh_modifiers=False,
                             mesh_smooth_type="FACE", add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
                             use_armature_deform_only=True, bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=True,
                             bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_step=1.0,
                             bake_anim_simplify_factor=0.0, path_mode="AUTO", embed_textures=False, colors_type="LINEAR")
    print("[orangutan] written %s (%.1f MB)" % (out, os.path.getsize(out) / 1e6))
    # read it back
    arm, low = load(out)
    after = facts(arm, low)
    bad = [k for k in ("names", "parent", "tri") if not np.array_equal(before[k], after[k])]
    far = {k: float(np.abs(before[k] - after[k]).max()) for k in ("v", "W", "rest", "arm_world", "mesh_world")}
    print("[orangutan] mesh and rig after against before:", {k: round(x, 6) for k, x in far.items()}, "not the same:", bad or "nothing")
    got = {a.name.split("|")[-1]: a for a in bpy.data.actions}
    ad = arm.animation_data_create()
    sc = bpy.context.scene
    worst = (0.0, "")
    for c in clips:
        a = got[PREFIX + c]
        ad.action = a
        if a.slots:
            ad.action_slot = a.slots[0]
        n = len(D[c + "/G"])
        for f in sorted({0, 1, n // 5, n // 3, n // 2, 2 * n // 3, 4 * n // 5, n - 1}):
            sc.frame_set(f)
            for b, bone in enumerate(names):
                m = arm.pose.bones[bone].matrix
                want = D[c + "/G"][f, b] @ before["rest"][b, :3, :3]
                e = max(float(np.abs(np.array(m.translation) - D[c + "/p"][f, b]).max()), float(np.abs(np.array(m.to_3x3()) - want).max()))
                if e > worst[0]:
                    worst = (e, "%s frame %d %s" % (c, f, bone))
        if int(round(a.frame_range[1])) != n - 1:
            bad.append("%s is %s frames long, not %d" % (c, a.frame_range[1], n - 1))
    print("[orangutan] %d takes read back: the farthest bone %.5f (%s)" % (len(clips), *worst))
    ok = not bad and worst[0] < 2e-3 and max(far.values()) < 1e-3 and len(got) == len(clips)
    print("[orangutan] CHECK", "OK" if ok else "FAILED " + str(bad))


# ------------------------------------------------------------------------------------------------ in Python

def blender():
    for p in (os.environ.get("BLENDER"), r"C:\Program Files\Blender Foundation\Blender 5.2\blender.exe", shutil.which("blender")):
        if p and os.path.exists(p):
            return p
    raise SystemExit("Blender not found: set BLENDER to its path")


def in_blender(*args):
    r = subprocess.run([blender(), "-b", "--factory-startup", "--python", os.path.abspath(__file__), "--", *args], capture_output=True, text=True,
                       encoding="utf-8", errors="replace")
    lines = [q for q in (r.stdout + r.stderr).splitlines() if "[orangutan]" in q or "Error" in q or "Traceback" in q or q.startswith("  File")]
    print("\n".join(lines))
    return "\n".join(lines)


def solve(name):
    import rm_orang_acts as A
    import rm_orang_move as M
    import rm_orang_moves as W
    import rm_orang_rig as O
    t0 = time.time()
    rig = M.prepare(O.Rig(RIG))
    m = {**W.ALL, **A.ACTS}[name](rig).run()
    B = [rig.basis_of(G, p) for G, p in zip(m.G, m.p)]
    out = {"Q": np.array([b[0] for b in B]), "L": np.array([b[1] for b in B]), "G": m.G, "p": m.p,
           "root": np.array([m.root(t) for t in m.ts]), "ground": np.array((m.R0 if m.R0 is not None else -1.0, m.left)), "T": np.array(m.T)}
    if m.pawn:
        out["pawn"] = np.array([[q(t) for q in m.pawn] for t in m.ts], float)
    return name, out, m.report() + "   (%.1f s)" % (time.time() - t0)


def joins(d):
    """Every move begins in the pose the ones that can come before it end in (RoyalMenagerieHands.cs, OrangutanBody): the pairs that
    do not, by more than JOIN. (12-22: Sit's last kick came after the step that puts the foot back, 1.18 m off: 71 m/s in the game.)"""
    acts = [n for n in map(str, d["clips"]) if n in ("Rest", "Scratch", "Drum", "Nose", "Disco", "Hula", "Peek", "Sit", "Roll", "Bum", "Hey")]
    back = ["BackWave", "BackMoon", "BackTurn", "BackLaugh"]
    far, near = (["%s%d" % (n, h) for n in ("Up", "Flat", "Down", "Miss")] for h in (1, 0))
    after = {n: acts + ["Come1", "Come0"] for n in acts + back}
    after.update({n: back + acts + ["Fwd", "Dip"] for n in far + near})
    after.update(Come1=far, Dip=far, Come0=near, Fwd=near)

    def pose(n, k):
        q = d[n + "/p"][k].copy()
        q[:, 1] += d[n + "/root"][k][1]                   # where it has walked to taken out
        return q
    bad, most = [], (0.0, "")
    for a, bs in after.items():
        for b in bs:
            off = np.linalg.norm(pose(a, -1) - pose(b, 0), axis=1)
            most = max(most, (float(off.max()), "%s, %s: %s" % (a, b, d["bones"][int(off.argmax())])))
            if off.max() > JOIN:
                bad.append("%s, %s: %s %.3f m" % (a, b, d["bones"][int(off.argmax())], off.max()))
    print("[orangutan] one move after another: %d pairs, at most %.4f m apart (%s)" % (sum(map(len, after.values())), *most))
    return bad


def under(name):
    """How deep the skin of its hands, arms and feet gets in the floor or in the side of the step beside its lane: (what, m, when)."""
    import rm_orang_move as M
    import rm_orang_rig as O
    rig, d = M.prepare(O.Rig(RIG)), np.load(MOVES)
    (r0, left), most = d[name + "/ground"], {}
    for k, (G, p) in enumerate(zip(d[name + "/G"], d[name + "/p"])):
        for part in ("hand_l", "hand_r", "arm_l", "arm_r", "foot_l", "foot_r"):
            v = rig.skin(G, p, rig.part[part])
            y = (r0 if r0 > 0 else 1e6) + v[:, 1]
            a, r = np.arctan2(-v[:, 0], y), np.hypot(v[:, 0], y)
            into = np.where(a > np.radians(M.EDGE_R), (a - np.radians(M.EDGE_R)) * r, 9.0)
            floor = np.where(a > np.radians(M.EDGE_R), M.STEP, np.where(a < -np.radians(M.EDGE_L), left, 0.0))
            deep = float(np.minimum(floor - v[:, 2], into).max())
            most[part] = max(most.get(part, (-9.0, 0.0)), (deep, k / FPS))
    return [(name, part, m, t) for part, (m, t) in most.items()]


def main():
    from multiprocessing import Pool

    import rm_orang_acts as A
    import rm_orang_moves as W
    opt = dict(a.lstrip("-").partition("=")[::2] for a in sys.argv[1:])
    os.makedirs(WORK, exist_ok=True)
    if not os.path.exists(RIG) or not os.path.exists(SRC):
        shutil.copyfile(UNITY, SRC)
        in_blender("dump", SRC, RIG)
    names = [n for n in (*W.ALL, *A.ACTS) if "only" not in opt or n in opt["only"].split(",")]
    import rm_orang_move as M
    import rm_orang_rig as O
    M.prepare(O.Rig(RIG))                       # (the grids of its body made once, before the others want them)
    d = {"bones": np.load(RIG)["names"], "clips": np.array(names), "fps": np.array(float(FPS))}
    todo = opt["redo"].split(",") if "redo" in opt else names
    if "redo" in opt:                           # (all the others as they were solved last: only when nothing they are made of has changed)
        d.update({k: v for k, v in np.load(MOVES).items() if k.split("/")[0] in names and k.split("/")[0] not in todo})
    with Pool(max(1, min(int(opt.get("jobs", 6)), len(todo), (os.cpu_count() or 4) - 2))) as pool:
        for name, out, text in pool.imap(solve, todo, chunksize=1):
            print(text, flush=True)
            d.update({name + "/" + k: v for k, v in out.items()})
    np.savez(MOVES, **d)
    print("%d moves, %d frames, %.1f s" % (len(names), sum(len(d[n + "/Q"]) for n in names), sum(float(d[n + "/T"]) for n in names)))
    with Pool(max(1, min(int(opt.get("jobs", 6)), len(names), (os.cpu_count() or 4) - 2))) as pool:
        deep = sorted((q for r in pool.imap(under, names, chunksize=1) for q in r), key=lambda q: -q[2])
    print("[orangutan] in the floor or the step beside: at most " + ", ".join("%s %.2f m (%s %.2f s)" % (k, *next((q[2], q[0], q[3]) for q in deep if q[1].startswith(k))) for k in UNDER))
    deep = [q for q in deep if q[2] > UNDER[q[1].split("_")[0]]]
    print("\n".join("[orangutan] UNDER %s, %s: %.2f m at %.2f s" % q for q in deep), end="\n" if deep else "")
    apart = joins(d) if "only" not in opt else []
    print("\n".join("[orangutan] JOIN " + q for q in apart), end="\n" if apart else "")
    if "no-bake" in opt:
        return
    text = in_blender("bake", SRC, MOVES, OUT)
    if "install" in opt:
        if "CHECK OK" not in text or "only" in opt or apart or deep:
            raise SystemExit("not put into Unity (the check failed, a move does not begin where the one before it ends, a part is in the floor, or not every move was baked)")
        shutil.copyfile(OUT, UNITY)
        print("put into Unity:", UNITY)


if __name__ == "__main__":
    if bpy is not None:
        a = sys.argv[sys.argv.index("--") + 1:]
        {"dump": dump, "bake": bake}[a[0]](*a[1:])
    else:
        main()
