"""rm_bake_eg_lib.py - the elephant's and the giraffe's tested motions baked into Unity clips (R1121, 12-22).

Shared by rm_bake_elephant_clips.py and giraffe/rm_bake_giraffe_clips.py. The tiger's rm_clip_lib does the keying, the
NLA strips and the read-back check; this adds what these two rigs need:

  collect(rig, pose, frames)   the test's pose functions write every bone's basis (the elephant's leg IK targets too);
                               what is keyed is each deform bone's *visual* pose (after the IK), read back as a local
                               basis - then the constraints are muted, so the keys alone give the same pose
  export_like_rig(...)         <Animal>_rig.fbx's own settings (rm_anim_<animal>.py stage_export: FBX_SCALE_NONE, unit
                               scale applied, -Z forward, Y up, primary bone axis Y, deform bones only, no mesh
                               modifiers) with the takes on (NLA strips, no "<rig>|" in front), no scale curves (drop_constant_scale_curves)
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(os.path.dirname(HERE), "tiger"))
import rm_clip_lib as C                      # noqa: E402

import bpy                                   # noqa: E402
from mathutils import Matrix                 # noqa: E402


def log(*a):
    print("[bake]", *a, flush=True)


def open_rig(blend, mesh_name):
    bpy.ops.wm.open_mainfile(filepath=blend)
    rig = bpy.data.objects["Armature"]
    low = bpy.data.objects[mesh_name]
    rig.data.pose_position = "POSE"
    C.prepare(rig)
    for pb in rig.pose.bones:
        for c in pb.constraints:
            c.mute = False
    return rig, low


def deform_bones(rig):
    return [b.name for b in rig.data.bones if b.use_deform]


def visual(rig, names):
    bpy.context.view_layer.update()
    out = {}
    for n in names:
        pb = rig.pose.bones[n]
        m = rig.convert_space(pose_bone=pb, matrix=pb.matrix, from_space="POSE", to_space="LOCAL")
        loc, rot, _ = m.decompose()              # no scale: only location and rotation are keyed
        out[n] = Matrix.LocRotScale(loc, rot, None)
    return out


def collect(rig, names, pose, frames):
    """{frame: {bone: basis}}: pose(f) sets the rig (through the test's own functions), the visual pose is read."""
    got = {}
    for f in frames:
        pose(f)
        got[f] = visual(rig, names)
    return got


def mute_constraints(rig):
    n = 0
    for pb in rig.pose.bones:
        for c in pb.constraints:
            c.mute = True
            n += 1
    C.reset(rig)
    log("constraints muted: %d (the keys carry the IK's result)" % n)


def drop_constant_scale_curves():
    """No scale keys at all: every Lcl Scaling curve that holds one value (the bones' 1s and the armature object's own
    unit scale) is left out; the node keeps that value as its static scale."""
    import numpy as np
    import io_scene_fbx.fbx_utils as FU
    cls = FU.AnimationCurveNodeWrapper
    if getattr(cls, "_rm_eg_patched", False):
        return
    orig = cls.get_final_data

    def get_final_data(self, scene, ref_id, force_keep=False):
        for item in orig(self, scene, ref_id, force_keep):
            if item[3] == "Lcl Scaling":
                vals = [np.asarray(c[2][1], dtype=float) for c in item[2].values()]
                if all(len(v) == 0 or float(np.ptp(v)) < 1e-6 for v in vals):
                    continue
            yield item
    cls.get_final_data = get_final_data
    cls._rm_eg_patched = True


def export_like_rig(rig, low, path):
    sc = bpy.context.scene
    sc.render.fps, sc.render.fps_base = C.FPS, 1.0
    rig.animation_data.action = None
    C.reset(rig)
    C.activate(rig, low)
    drop_constant_scale_curves()
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
                             use_mesh_modifiers=False, mesh_smooth_type="FACE", add_leaf_bones=False,
                             primary_bone_axis="Y", secondary_bone_axis="X", use_armature_deform_only=True,
                             path_mode="STRIP",
                             bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=True,
                             bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True,
                             bake_anim_step=1.0, bake_anim_simplify_factor=0.0)
    log("exported %s (%.0f KB)" % (path, os.path.getsize(path) / 1024))
