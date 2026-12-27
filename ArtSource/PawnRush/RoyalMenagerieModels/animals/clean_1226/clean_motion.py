"""Step 1.5 (R1121, 2026-12-26): where every bone carries the skin over the animal's takes, for clean_weights.fit4.
    blender -b --factory-startup --python clean_motion.py -- <the animal's ..._anim.fbx> <out.npz> <samples a take>"""
import os
import sys
import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clean_weights as CW

src, out, per = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
names = [b.name for b in arm.data.bones]
M = CW.clip_matrices(arm, list(bpy.data.actions), names, int(per))
np.savez_compressed(out, names=np.array(names), M=M, rest=np.array([(arm.matrix_world @ b.head_local)[:] for b in arm.data.bones]))
print("[clean] motion", M.shape)
