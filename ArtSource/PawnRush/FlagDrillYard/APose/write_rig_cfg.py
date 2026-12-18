"""R1080 (12-17): the "rig" key of the three Tripo A-pose people's <asset>.json (what Rig/fdy_rig.py reads).

The old kit figures' settings (arms fused to the coat: rip cuts, joined bones, fist boxes) no longer fit: these figures
stand in an A-pose with every limb clear, so the skin is weighted plainly (no rip, no joined) and the joints come from
fit_joints.py (its FIT lines in fit_out.txt). The instructor's two staffs (prep_tripo.py) ride his hands rigidly.
Run with any python 3:  python write_rig_cfg.py
"""
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.normpath(os.path.join(HERE, '..', 'Models'))
FIT = {}
with open(os.path.join(HERE, 'fit_out.txt'), encoding='utf-8') as f:
    for line in f:
        m = re.match(r'FIT (\S+) H [\d.]+ (\{.*\})', line.strip())
        if m:
            FIT[m.group(1)] = json.loads(m.group(2))

RADIUS = {'hips': 0.10, 'spine': 0.10, 'chest': 0.11, 'neck': 0.05, 'head': 0.12, 'shoulder': 0.04,
          'upper_arm': 0.04, 'forearm': 0.037, 'hand': 0.04, 'thigh': 0.05, 'shin': 0.045, 'foot': 0.05}

PEOPLE = {
    'Z1_A14_hoister': {
        'zone': 'Z1', 'clips': 'hoister', 'height': 2.30, 'lod': [0.3, 0.1],
        'regions': [{'box': [-0.2, 0.2, -0.3, 0.3, 0.645, 1.01], 'bone': 'head'}],
    },
    'Z1_A15_drill_instructor': {
        'zone': 'Z1', 'clips': 'instructor', 'height': 1.75,
        # the staffs: upright through the fists (x 0.311 H, z 0.334 .. 0.791 H), each on its hand alone
        'regions': [{'box': [0.285, 0.34, -0.035, 0.035, 0.33, 0.80], 'bone': 'hand.L', 'rigid': True},
                    {'box': [-0.34, -0.285, -0.035, 0.035, 0.33, 0.80], 'bone': 'hand.R', 'rigid': True},
                    {'box': [-0.2, 0.2, -0.3, 0.3, 0.695, 1.01], 'bone': 'head'}],
    },
    'Z3_A01_royal_guard': {
        'zone': 'Z3', 'clips': 'guard', 'height': 2.30,
        'regions': [{'box': [-0.2, 0.2, -0.3, 0.3, 0.58, 1.01], 'bone': 'head'}],
    },
}

ONLY = sys.argv[sys.argv.index('--only') + 1] if '--only' in sys.argv else None   # 12-17: one asset (the guard remade)

for asset, p in PEOPLE.items():
    if ONLY and asset != ONLY:
        continue
    path = os.path.join(MODELS, p['zone'], asset, asset + '.json')
    with open(path, encoding='utf-8') as f:
        doc = json.load(f)
    doc['made_by'] = 'tripo'
    doc['source'] = ('ArtSource/PawnRush/FlagDrillYard/APose/tripo/ (the user\'s Tripo A-pose model, 12-17) via '
                     'APose/prep_tripo.py: %.2f m, 4,000 triangles, Tripo textures (2048; the guard remade 12-17: 4096) as <asset>_BaseColor / _Normal / '
                     '_MetallicSmoothness' % p['height'])
    doc['note'] = ('R1080 12-17: the A-pose remake (arms and legs clear of the body) replaces the kit figure whose arms '
                   'were fused to the coat. Front at -Y, middle on x 0, feet on z 0.')
    rig = {'clips': p['clips'], 'joints': FIT[asset], 'radius': RADIUS, 'regions': p['regions'], 'rip': False,
           'smooth': 3,
           'note': 'R1080 12-17: joints from APose/fit_joints.py (shoulders read off the front pictures); plain weights '
                   '- nothing touches that is not jointed, so no rip / joined.'}
    if 'lod' in p:
        rig['lod'] = p['lod']
    doc['rig'] = rig
    with open(path, 'w', encoding='utf-8') as f:
        json.dump(doc, f, indent=1)
    print('wrote', path)
