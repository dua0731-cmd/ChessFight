"""rm_bake_tiger_clips.py - the tiger's tested gallop (rm_anim_tiger_run.py) baked into Unity clips (R1121).

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_bake_tiger_clips.py
        -- [--sheet] [--no-verify]

Writes Tiger_anim.fbx: the mesh and the rig as Tiger_rig.fbx has them (the same export settings, the same rest pose)
plus one take per clip, AN_Tiger_<act> (NLA strips: no "Tiger rig|" in front). 30 fps. In place: the rig object
never moves and the root keeps only the body's own bob and pitch - MeatLineTiger carries the tiger along its line and
pitches it with the ground. Then reads both FBX back and compares them (rm_clip_lib.verify).

The gait is the test's own (rotary gallop, NOTES.md "움직임 연구"), one stride a clip, on two grounds:
  AN_Tiger_Run        level ground                                 16 frames + the closing one, loop
  AN_Tiger_RunDown    the bank's straight slope (22.7 deg) in the slope's own frame: the paws land further ahead
                      of the hips, the hips lower, the stance longer (Maas et al. 2007), the head looking down the
                      slope; the slope's tilt itself is the mover's pitch
  ..._M               the same with the other lead (right hind first): the mirror image of the footfalls
12-25 (rm_anim_tiger_meal.py): AN_Tiger_RunUp (+_M), the gallop up, 16 frames a stride of 3.8 m; AN_Tiger_Spring, _Rail,
_Top (+_M), the spring down and the two meals, one movement each; of the clips of 12-22 only AN_Tiger_Wiggle is left.
The clip's phase is the run's distance (NOTES.md "Unity 클립"): frame 0 = the test's start (phase 0.55, the fore pair
about to land), so a Down run of 5 strides ends on the same frame it started.
"""
import math
import os
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
_argv = sys.argv
sys.argv = _argv[:_argv.index("--")] if "--" in _argv else _argv   # the run module reads its own options: none
import rm_anim_tiger_run as RUN              # noqa: E402
import rm_anim_tiger_bank as TOP             # noqa: E402
import rm_anim_tiger_meal as MEAL            # noqa: E402
sys.argv = _argv
import rm_anim_lib as L                      # noqa: E402
import rm_clip_lib as C                      # noqa: E402

import bpy                                   # noqa: E402
import numpy as np                           # noqa: E402
from mathutils import Matrix, Vector         # noqa: E402

OPT = {}
for _a in (_argv[_argv.index("--") + 1:] if "--" in _argv else []):
    _k, _, _v = _a.lstrip("-").partition("=")
    OPT[_k] = _v if _v else True

FBX_RIG = os.path.join(HERE, "Tiger_rig.fbx")
FBX_OUT = os.path.join(HERE, "Tiger_anim.fbx")
BAKE_BLEND = os.path.join(HERE, "rm_bake_tiger_clips.blend")
SHEET = os.path.join(HERE, "stills", "tiger_clips_sheet.png")

N_STRIDE = 16                                # frames a stride: 0.533 s at 30 fps (the test: 0.547 s at 8 m/s)
BANK = math.degrees(math.atan(RUN.BANK_SLOPE))
PH0 = RUN.PHI0 + 2.0                         # frame 0: two strides into a run that starts as the test's did
FOOT_LEAD = dict(RUN.FOOT)                   # left hind first (the test)
FOOT_MIRROR = {"RH": RUN.FOOT["LH"], "LH": RUN.FOOT["RH"], "LF": RUN.FOOT["RF"], "RF": RUN.FOOT["LF"]}


def use_gait(slope_deg, foot):
    """The run module on a plane of this slope (downhill along -Y) with these footfalls."""
    k = math.tan(math.radians(slope_deg))
    RUN.ground = lambda s, w=0.0: -k * s
    RUN._Z = np.array([RUN.ground(s) for s in RUN._S])
    sig = np.concatenate([[0.0], np.cumsum(np.hypot(np.diff(RUN._S), np.diff(RUN._Z)))])
    RUN._SIG = sig - np.interp(0.0, RUN._S, sig)
    RUN.FOOT = dict(foot)
    RUN.STANCES = {limb: RUN.stances(limb) for limb in RUN.FOOT}


def ground_frame(s_mid, slope_deg):
    """The ground under the body's middle: its point, ahead along it (-Y), its normal (+Z)."""
    return Matrix.Translation((0.0, -s_mid, RUN.ground(s_mid))) @ Matrix.Rotation(math.radians(slope_deg), 4, "X")


RECORD = {}                                  # (clip, frame) -> {limb: (toe joint in place, down?)}


def run_basis(ps, name, slope_deg, f):
    ph = PH0 + f / N_STRIDE
    s_mid = (ph - RUN.PHI0) * RUN.STRIDE
    basis, state, _ = RUN.pose_at(ps, s_mid / RUN.TIG_VDOWN)
    Fi = ground_frame(s_mid, slope_deg).inverted()
    rr = ps.rest["root"]
    basis["root"] = rr.inverted() @ Fi @ rr @ basis["root"]
    RECORD[(name, f)] = {limb: (Fi @ mtp, down) for limb, (mtp, down, _) in state.items()}
    return basis


def clip_list(ps, bank=None, ups=None):
    clips = []
    for act, slope in (("Run", 0.0), ("RunDown", BANK)):
        for suffix, foot in (("", FOOT_LEAD), ("_M", FOOT_MIRROR)):
            name = "AN_Tiger_%s%s" % (act, suffix)
            clips.append(dict(name=name, frames=list(range(N_STRIDE + 1)), loop=True, bones=TOP.ANIMATED,
                              setup=lambda slope=slope, foot=foot: use_gait(slope, foot),
                              basis=lambda f, name=name, slope=slope: run_basis(ps, name, slope, f)))
    # the gallop up (12-25, rm_anim_tiger_meal.py): one stride of 3.8 m a clip, on the ground's own plane
    for name, frames in (ups or {}).items():
        clips.append(dict(name=name, frames=list(range(len(frames))), loop=True, bones=TOP.ANIMATED,
                          basis=lambda f, frames=frames: frames[f]))
    # out of the runs: the wiggle (rm_anim_tiger_bank.py, 12-22), the spring and the two meals (rm_anim_tiger_meal.py,
    # 12-25: they took the place of the catch, eating and turning clips): posed beforehand, the rig free of actions
    for name, frames in (bank or {}).items():
        clips.append(dict(name=name, frames=list(range(len(frames))), loop=False, bones=TOP.ANIMATED,
                          basis=lambda f, frames=frames: frames[f]))
    return clips


# ------------------------------------------------------------------ checks in Blender (the rig's IK on)
TOE = {"LH": "toe_l", "RH": "toe_r", "LF": "finger_l", "RF": "finger_r"}
REACH = {"LH": ("shin_l", "ik_foot_l"), "RH": ("shin_r", "ik_foot_r"), "LF": ("forearm_l", "ik_hand_l"),
         "RF": ("forearm_r", "ik_hand_r")}


def mute_strips(rig, mute):
    for t in rig.animation_data.nla_tracks:
        t.mute = mute


def check(rig, clips):
    """Each paw's toe joint where the gait put it (the IK's reach), the paws in stance on the ground (z = PAD), and the
    stance paws sliding back at one speed (the in-place ground moving under them)."""
    sc = bpy.context.scene
    mute_strips(rig, True)
    for c in clips:
        C.assign(rig, bpy.data.actions[c["name"]])
        miss = {limb: 0.0 for limb in TOE}
        reach = {limb: 0.0 for limb in TOE}
        high = 0.0
        for f in c["frames"]:
            sc.frame_set(f)
            for limb, bone in TOE.items():
                want, down = RECORD[(c["name"], f)][limb]
                got = rig.pose.bones[bone].head
                miss[limb] = max(miss[limb], (got - want).length)
                end, tgt = REACH[limb]
                reach[limb] = max(reach[limb], (rig.pose.bones[end].tail - rig.pose.bones[tgt].head).length)
                if down:
                    high = max(high, abs(want.z - RUN.PAD))
        C.log("%-20s toe joints off the gait's (m): %s; the IK's reach misses (m): %s; stance paws off the ground "
              "plane %.4f m" % (c["name"], " ".join("%s %.3f" % (k, v) for k, v in miss.items()),
                                " ".join("%s %.3f" % (k, v) for k, v in reach.items()), high))
    C.assign(rig, None)
    mute_strips(rig, False)


def sheet(rig):
    """Workbench pictures of the two grounds' gallop at four moments of the stride, from the tiger's left."""
    sc = bpy.context.scene
    L.setup_workbench(480, 300, "TEXTURE", shadows=False)
    bpy.ops.mesh.primitive_plane_add(size=16.0, location=(0.0, 0.0, 0.0))
    plane = bpy.context.active_object
    plane.data.materials.append(RUN.image_material("sheet_ground", (0.70, 0.72, 0.64), (0.62, 0.65, 0.56), cells=8))
    cam = L.look_camera(Vector((0.0, -0.45, 0.75)), (1.0, -0.22, 0.20), lens=50, dist=8.5, name="sheet")
    sc.camera = cam
    mute_strips(rig, True)
    paths = []
    os.makedirs(os.path.join(HERE, "stills", "work"), exist_ok=True)
    for act, tilt in (("AN_Tiger_Run", 0.0), ("AN_Tiger_RunDown", BANK)):
        C.assign(rig, bpy.data.actions[act])
        rig.rotation_euler = (math.radians(tilt), 0.0, 0.0)
        plane.rotation_euler = (math.radians(tilt), 0.0, 0.0)
        for f in (0, 4, 8, 12):
            sc.frame_set(f)
            paths.append(L.shoot(os.path.join(HERE, "stills", "work", "tiger_clip_%s_%02d.png" % (act[9:], f))))
    L.sheet(paths, 4, SHEET)
    C.assign(rig, None)
    rig.rotation_euler = (0.0, 0.0, 0.0)
    mute_strips(rig, False)
    bpy.data.objects.remove(plane)
    bpy.data.objects.remove(cam)
    C.log("sheet", SHEET, "rows: Run, RunDown (tilted 22.7 deg as the mover tilts it); frames 0, 4, 8, 12")


def main():
    bpy.ops.wm.open_mainfile(filepath=RUN.RIG_BLEND)
    rig, low = bpy.data.objects["Tiger rig"], bpy.data.objects["Tiger"]
    C.log("objects in the rig file:", [o.name for o in bpy.data.objects])
    C.prepare(rig)
    ps = RUN.Poser(rig)
    TOP.CLIPS, TOP.FOLLOWS = TOP.CLIPS[:1], ()           # the wiggle; the others' places are the meals'
    bank = TOP.precompute(rig, low, log=C.log)
    meals, ups = MEAL.unity_clips(rig, TOP.Skin(rig, low))
    bank.update(meals)
    C.reset(rig)
    C.log("stride %.3f m (%.2f Hz at 8 m/s; the clip's own speed %.2f m/s), bank %.2f deg, phase at frame 0 %.2f" % (
        RUN.STRIDE, RUN.FREQ, RUN.STRIDE / (N_STRIDE / C.FPS), BANK, PH0 % 1.0))
    clips = clip_list(ps, bank, ups)
    C.bake(rig, clips)
    C.export_like_rig(rig, low, FBX_OUT)
    check(rig, [c for c in clips if (c["name"], 0) in RECORD])
    if "sheet" in OPT:
        sheet(rig)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=BAKE_BLEND, copy=True)
    C.log("saved", BAKE_BLEND)
    if "no-verify" not in OPT:
        C.verify(FBX_RIG, FBX_OUT, clips)


if __name__ == "__main__":
    main()
