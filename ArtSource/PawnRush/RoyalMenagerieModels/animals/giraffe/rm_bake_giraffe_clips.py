"""rm_bake_giraffe_clips.py - the giraffe's tested neck cycle (rm_motion_giraffe.py) baked into Unity clips (R1121, 12-22).

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_bake_giraffe_clips.py

Writes Giraffe_anim.fbx: the mesh and the rig as Giraffe_rig.fbx has them (its export settings) plus two takes, one per
giraffe, each one whole RoyalMenagerieTimes cycle (GirDown 4.2 + GirRise 1 + GirUp 4.8 + GirLower 1 = 11 s, 331 frames
at 30 fps, a loop):
  AN_Giraffe_Cycle_0   giraffe 0: its neck bones spaced x 0.911 (keyed: the clip carries its own neck length), lowered
                       to its own angles, turned 14 deg right, its head turned into the trough (rm_motion_giraffe.GIRAFFES;
                       NOTES.md '판정 맞춤 (12-22)')
  AN_Giraffe_Cycle_1   giraffe 1: x 1.091, its own lowered angles and head
Frame 0 = the cycle's start (the neck just lowered). GiraffeMotion samples the clip at Mod(clock - GirOff[i], GirCycle):
the neck follows NeckAngle exactly. In place: the body never moves. Then both FBX are read back and compared.
"""
import os
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(os.path.dirname(HERE), "elephant"))
_argv = sys.argv
sys.argv = _argv[:_argv.index("--")] if "--" in _argv else _argv
import rm_motion_giraffe as G                # noqa: E402
sys.argv = _argv
import rm_bake_eg_lib as E                   # noqa: E402
C = E.C

FBX_RIG = os.path.join(HERE, "Giraffe_rig.fbx")
FBX_OUT = os.path.join(HERE, "Giraffe_anim.fbx")


def main():
    rig, low = E.open_rig(os.path.join(HERE, "rm_anim_giraffe.blend"), "Giraffe")
    sk = G.Skel(rig)
    names = E.deform_bones(rig)
    frames = C.frames_for(G.CYCLE)
    got = {}
    for g in G.GIRAFFES:
        G.use(g)
        k = G.K_NECK

        def pose(f):
            G.pose(sk, G.CYCLE * f / frames[-1])
        got[g] = E.collect(rig, names, pose, frames)
        E.log("giraffe %d: %d frames posed (neck x %.3f)" % (g, len(frames), k))
    E.mute_constraints(rig)
    clips = [{"name": "AN_Giraffe_Cycle_%d" % g, "frames": frames, "loop": True, "bones": names,
              "basis": (lambda f, g=g: got[g][f])} for g in G.GIRAFFES]
    C.bake(rig, clips)
    E.export_like_rig(rig, low, FBX_OUT)
    C.verify(FBX_RIG, FBX_OUT, clips, root="root")


main()
