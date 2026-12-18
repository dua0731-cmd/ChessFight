"""R1080 (12-17): first rig joints for the Tripo A-pose people, measured off the prepared mesh (prep_tripo.py).

Prints, as fractions of the height (x the figure's left, y back, z up, from its middle on the floor):
  arm: the points well clear of the body (|x| > ARM_X) fitted with a line; the hand tip is the arm's far end, the
       shoulder where the line meets the body's side (TORSO_X), elbow and wrist at fixed shares along it;
  legs: each side's middle just under the coat and above the boot, the toe the boot's front.
The spine's heights (pelvis .. head) are read off the slices by eye and kept in SPINE. fdy_rig --debug then shows them.
Run:
  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python fit_joints.py -- <asset>
"""
import json
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.normpath(os.path.join(HERE, '..', 'Models'))
ZONE = {'Z1_A14_hoister': 'Z1', 'Z1_A15_drill_instructor': 'Z1', 'Z3_A01_royal_guard': 'Z3'}
# pelvis (just under the coat), waist, chest, neck (the narrowest), head (the chin) - fractions of H, off the slices
SPINE = {
    'Z1_A14_hoister': (0.35, 0.43, 0.52, 0.635, 0.655),
    'Z1_A15_drill_instructor': (0.31, 0.40, 0.50, 0.685, 0.705),
    'Z3_A01_royal_guard': (0.30, 0.38, 0.46, 0.565, 0.59),
}
ARM_X = 0.17
# where each arm leaves the body (read off the front pictures: the armpit's height, the coat's side)
SHOULDER = {'Z1_A14_hoister': (0.115, 0.01, 0.59), 'Z1_A15_drill_instructor': (0.13, 0.0, 0.645),
            'Z3_A01_royal_guard': (0.115, 0.01, 0.535)}
ELBOW, WRIST = 0.47, 0.80          # shares of shoulder -> hand tip


def r(v):
    return [round(float(c), 3) for c in v]


asset = sys.argv[sys.argv.index('--') + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(MODELS, ZONE[asset], asset, asset + '.fbx'))
ob = next(o for o in bpy.data.objects if o.type == 'MESH')
P = np.array([tuple(ob.matrix_world @ v.co) for v in ob.data.vertices])
H = P[:, 2].max() - P[:, 2].min()
P = P / H
pelvis, waist, chest, neck, head = SPINE[asset]
J = {'pelvis': [0, 0, pelvis], 'waist': [0, 0, waist], 'chest': [0, 0, chest], 'neck': [0, 0, neck],
     'head': [0, 0, head]}
for s, side in ((1, '.L'), (-1, '.R')):
    arm = P[(s * P[:, 0] > ARM_X) & (P[:, 2] > pelvis) & (P[:, 2] < neck)]
    x, y, z = SHOULDER[asset]
    sh = np.array([s * x, y, z])
    if asset == 'Z1_A15_drill_instructor':                  # not the staff's own points (a ring 2.2 / 2.0 cm round)
        far = arm[np.argmax(s * arm[:, 0])]
        ring = np.linalg.norm(arm[:, :2] - far[:2], axis=1)
        arm = arm[(ring < 0.010) | (ring > 0.0135)]
    tip = arm[np.argmax(np.linalg.norm(arm - sh, axis=1))]     # the hand's far end
    J['shoulder' + side] = r(sh)
    J['clavicle' + side] = r([s * 0.035, 0, sh[2] + 0.01])
    J['elbow' + side] = r(sh + (tip - sh) * ELBOW)
    J['wrist' + side] = r(sh + (tip - sh) * WRIST)
    J['hand_tip' + side] = r(tip)
    leg = P[(s * P[:, 0] > 0.005)]
    hipb = leg[(leg[:, 2] > pelvis - 0.07) & (leg[:, 2] < pelvis - 0.02)]
    ank = leg[(leg[:, 2] > 0.06) & (leg[:, 2] < 0.10)]
    sole = leg[leg[:, 2] < 0.03]
    hip = [hipb[:, 0].mean(), 0.0, pelvis - 0.01]
    ankle = [ank[:, 0].mean(), ank[:, 1].mean(), 0.05]
    J['hip' + side] = r(hip)
    J['ankle' + side] = r(ankle)
    J['knee' + side] = r([(hip[0] + ankle[0]) / 2, ankle[1] - 0.01, (hip[2] + ankle[2]) / 2])
    J['toe' + side] = r([ankle[0], sole[:, 1].min() + 0.02, 0.02])
print('FIT', asset, 'H %.3f' % H, json.dumps(J))
