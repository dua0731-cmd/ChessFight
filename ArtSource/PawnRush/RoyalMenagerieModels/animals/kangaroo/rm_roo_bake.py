"""rm_roo_bake.py - the kangaroos' new hop (rm_roo_motion.py) baked into Unity clips (R1121, 2026-12-25).

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_roo_bake.py
        -- [folder of roo_motion.npz] [--no-verify]

Kangaroo_anim.fbx (= Unity's RM_A_Kangaroo.fbx): the mesh and the rig of rm_anim_kangaroo.blend (rm_kangaroo_pouch.py's; the
export settings of Kangaroo_rig.fbx) with one take per kangaroo, 60 keys a second:

  AN_Kangaroo_Cycle_0 .. _2   6.9 s = 414 frames + the closing one (= frame 0), loop

In place: every pose is relative to the device's own transform (RoyalMenagerieTimes.Roo, the same path from the same list of
stances), the model's origin 0.35 m ahead of it. While its feet stand the device stands, so a planted foot's keys do not
change at all.
"""
import os
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(os.path.dirname(HERE), "tiger"))
import rm_clip_lib as C                      # noqa: E402

import bpy                                   # noqa: E402
import numpy as np                           # noqa: E402
from mathutils import Matrix                 # noqa: E402

ARGV = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
FOLDER = next((a for a in ARGV if not a.startswith("--")), HERE)
BLEND, RIG_FBX, OUT = (os.path.join(HERE, f) for f in ("rm_anim_kangaroo.blend", "Kangaroo_rig.fbx", "Kangaroo_anim.fbx"))
FRAMES = 414
C.FPS = 60


def drop_constant_scale_curves():
    """No scale key that never changes goes into the file (rm_bake_kangaroo_clips.py's)."""
    import io_scene_fbx.fbx_utils as FU
    cls = FU.AnimationCurveNodeWrapper
    orig = cls.get_final_data

    def get_final_data(self, scene, ref_id, force_keep=False):
        for item in orig(self, scene, ref_id, force_keep):
            if item[3] == "Lcl Scaling":
                vals = [c[2][1] for c in item[2].values()]
                if all(len(v) == 0 or float(np.ptp(np.asarray(v, float))) < 1e-5 for v in vals):
                    continue
            yield item
    cls.get_final_data = get_final_data


def export(rig, low):
    sc = bpy.context.scene
    sc.render.fps, sc.render.fps_base = C.FPS, 1.0
    rig.animation_data.action = None
    C.reset(rig)
    drop_constant_scale_curves()
    sc.frame_set(-1000)          # the nodes' own pose in the file is the rest pose: before every strip
    C.activate(rig, low)
    bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={"ARMATURE", "MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y", use_mesh_modifiers=False,
                             mesh_smooth_type="FACE", add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
                             use_armature_deform_only=True, bake_anim=True, bake_anim_use_all_bones=True,
                             bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False,
                             bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.0,
                             path_mode="AUTO", embed_textures=False, colors_type="LINEAR")
    C.log("exported %s (%.0f KB)" % (OUT, os.path.getsize(OUT) / 1024))


def curves(action):
    if hasattr(action, "layers") and len(action.layers):
        for layer in action.layers:
            for strip in layer.strips:
                for bag in strip.channelbags:
                    yield from bag.fcurves
    else:
        yield from action.fcurves


def fix_signs():
    """Quaternions turned the short way from key to key."""
    for a in bpy.data.actions:
        if not a.name.startswith("AN_Kangaroo_"):
            continue
        by = {}
        for fc in curves(a):
            if fc.data_path.endswith("rotation_quaternion"):
                by.setdefault(fc.data_path, {})[fc.array_index] = fc
        for q in by.values():
            v = np.array([[k.co[1] for k in q[c].keyframe_points] for c in range(4)]).T
            s = np.cumprod(np.r_[1, np.where(np.einsum("ij,ij->i", v[1:], v[:-1]) < 0, -1, 1)])
            for c in range(4):
                for k, sign in zip(q[c].keyframe_points, s):
                    if sign < 0:
                        k.co[1] = -k.co[1]
                q[c].update()


def main():
    Z = np.load(os.path.join(FOLDER, "roo_motion.npz"))
    names = [str(n) for n in np.load(os.path.join(HERE, "roo_rig.npz"))["names"]]
    bpy.ops.wm.open_mainfile(filepath=BLEND)
    rig, low = bpy.data.objects["Kangaroo_rig"], bpy.data.objects["Kangaroo"]
    for o in list(bpy.data.objects):
        if o not in (rig, low):
            bpy.data.objects.remove(o, do_unlink=True)
    C.prepare(rig)
    for pb in rig.pose.bones:            # the control rig's leg IK would hold the legs over the baked poses
        for c in list(pb.constraints):
            pb.constraints.remove(c)
    rest = {b.name: np.array(b.matrix_local) for b in rig.data.bones}
    parent = {b.name: b.parent.name if b.parent else None for b in rig.data.bones}
    bones = [n for n in names if n in rest]
    ix = {n: i for i, n in enumerate(names)}
    clips = []
    for i in range(3):
        M = Z["M%d" % i].astype(float)
        assert len(M) == FRAMES
        B = {}
        for n in bones:
            p = parent[n]
            local = np.linalg.inv(rest[n]) @ rest[p] if p else np.linalg.inv(rest[n])
            own = np.linalg.inv(M[:, ix[p]]) @ M[:, ix[n]] if p else M[:, ix[n]]
            B[n] = local @ own
        clips.append(dict(name="AN_Kangaroo_Cycle_%d" % i, frames=list(range(FRAMES + 1)), loop=True, bones=bones,
                          basis=lambda f, B=B: {n: Matrix(B[n][f % FRAMES].tolist()) for n in bones}))
    C.bake(rig, clips)
    fix_signs()
    export(rig, low)
    if "--no-verify" not in ARGV:
        C.verify(RIG_FBX, OUT, clips)
        readback(Z, names)


def readback(Z, names):
    """The file's own takes against the poses they were made from: every bone's place, some frames."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    arm, _mesh, acts = C.import_fbx(OUT)
    sc = bpy.context.scene
    sc.render.fps, sc.render.fps_base = C.FPS, 1.0
    ad = arm.animation_data_create()
    for i in range(3):
        act = next(a for a in acts if a.name.endswith("Cycle_%d" % i))
        ad.action = act
        if act.slots:
            ad.action_slot = act.slots[0]
        M, worst = Z["M%d" % i], (0, 0, "")
        for f in range(0, FRAMES, 23):
            sc.frame_set(f)
            for n, name in enumerate(names):
                d = float(np.linalg.norm(np.array(arm.matrix_world @ arm.pose.bones[name].matrix)[:3, 3] - M[f][n][:3, 3]))
                worst = max(worst, (d, f, name))
        C.log("take %d read back: a bone at most %.5f m from its pose (frame %d, %s)" % ((i,) + worst))


main()
