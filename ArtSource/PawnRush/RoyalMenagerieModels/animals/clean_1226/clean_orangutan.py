"""The clean orangutan (R1121, 2026-12-26), after rm_anim_orangutan.py prep rig export with TRIS 32000: the fur's weights smoothed
(the finer mesh tore at a few tufts when it moved), exported again. Once on each rig stage: it smooths what it finds.
    blender -b --factory-startup --python clean_orangutan.py -- <animal folder> <rm_anim work folder> <motion.npz>"""
import os
import sys
import bpy
import numpy as np

here, work, motion = sys.argv[sys.argv.index("--") + 1:]
sys.argv = sys.argv[:1]
sys.path[:0] = [os.path.dirname(os.path.abspath(__file__)), here]
import clean_weights as CW
import rm_anim_orangutan as R

bpy.context.preferences.filepaths.save_version = 0
assert os.path.normcase(os.path.normpath(R.work("rig"))).startswith(os.path.normcase(os.path.normpath(work))), R.work("rig")


# ---- the weights
bpy.ops.wm.open_mainfile(filepath=R.work("rig"))
low, arm = bpy.data.objects[R.NAME], bpy.data.objects[R.NAME + "_rig"]
names, W = R.weights_matrix(low)
mo = np.load(motion)
mn = list(mo["names"])
M = np.tile(np.eye(4), (len(mo["M"]), len(names), 1, 1))
for i, n in enumerate(names):
    if n in mn:
        M[:, i] = mo["M"][:, mn.index(n)]
assert max(float(np.linalg.norm(np.array(arm.matrix_world @ arm.data.bones[n].head_local) - mo["rest"][mn.index(n)])) for n in mn) < 1e-3
co = np.array([(low.matrix_world @ v.co)[:] for v in low.data.vertices])
ed = np.array([e.vertices[:] for e in low.data.edges])
W = W / W.sum(1, keepdims=True)
still = (W[:, names.index("head")] > .9) | (W[:, [i for i, n in enumerate(names) if n.startswith(("thumb", "index", "middle", "ring", "ball"))]].sum(1) > .02)
R.write_weights(low, names, CW.fit4(CW.smooth(W, co, ed, 3, still), co, M, ed, 6))
bpy.ops.wm.save_as_mainfile(filepath=R.work("rig"))
R.stage_export()
