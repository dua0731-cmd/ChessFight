"""Z3_A08 gate tower top: its stone toward the towers' ashlar (R1095, 12-13; R1086 left "A08 돌 색이 탑 몸통보다 진함").

The kit model's stone (rim, merlons, the drum's top metre) is a warm tan, mean sRGB (0.71, 0.59, 0.50); the drum under it wears
R1087's cream ashlar, mean (0.92, 0.78, 0.72). Only the stone pixels move, AMOUNT of the way per channel (a gain): low
saturation, red over blue, not dark (the joints stay dark). The slate roof (blue over red) and the gold (saturated) stay.

The kit's own picture is kept once as ArtSource/PawnRush/KnightStables/Models/Z3/Z3_A08_gate_tower_top/
<name>_BaseColor_untinted.png (outside git, like the kit's files) and every run starts from it, so running again does not
tint twice. Without it (another PC): `git show <R1090 commit>:Assets/Resources/.../..._BaseColor.png` is the untinted one.

  blender -b --factory-startup --python z3_r1095_a08_tint.py -- [--amount 0.6]
"""
import os
import shutil
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..'))
NAME = 'Z3_A08_gate_tower_top_trellis_BaseColor'
LIVE = os.path.join(REPO, 'Assets', 'Resources', 'KnightStables', 'Models', 'Z3', 'Z3_A08_gate_tower_top', NAME + '.png')
KEEP = os.path.join(REPO, 'ArtSource', 'PawnRush', 'KnightStables', 'Models', 'Z3', 'Z3_A08_gate_tower_top', NAME + '_untinted.png')
ASHLAR = os.path.join(REPO, 'Assets', 'Art', 'PawnRushMap', 'Textures', 'PR_CreamAshlar_Albedo.png')


def load(path):
    img = bpy.data.images.load(path)
    img.colorspace_settings.name = 'Non-Color'        # the stored values, no conversion
    w, h = img.size
    px = np.array(img.pixels[:], np.float32).reshape(h, w, 4)
    bpy.data.images.remove(img)
    return px


def main():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    amount = float(dict(zip(a[::2], a[1::2])).get('--amount', 0.6))
    if not os.path.isfile(KEEP):
        os.makedirs(os.path.dirname(KEEP), exist_ok=True)
        shutil.copyfile(LIVE, KEEP)
        print('a08 tint: kept the kit picture as', KEEP)
    px = load(KEEP)
    rgb = px[..., :3].reshape(-1, 3)
    target = load(ASHLAR)[..., :3].reshape(-1, 3).mean(axis=0)
    sat = rgb.max(axis=1) - rgb.min(axis=1)
    lum = rgb @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    # soft masks: 1 for plain warm stone, fading out toward saturated (gold), bluish (slate) and dark (joints)
    m = np.clip((0.28 - sat) / 0.08, 0, 1) * np.clip((rgb[:, 0] - rgb[:, 2] + 0.02) / 0.06, 0, 1) * np.clip((lum - 0.22) / 0.1, 0, 1)
    stone = rgb[m > 0.99]
    gain = 1.0 + amount * (target / stone.mean(axis=0) - 1.0)
    out = rgb * (1.0 + (gain - 1.0) * m[:, None])
    print('a08 tint: stone %.1f%% of the picture, mean %s -> target %s, gain %s' % (
        100 * (m > 0.5).mean(), stone.mean(axis=0).round(3), target.round(3), gain.round(3)))
    px[..., :3] = np.clip(out, 0, 1).reshape(px.shape[0], px.shape[1], 3)
    h, w = px.shape[:2]
    img = bpy.data.images.new(NAME, w, h, alpha=True)
    img.colorspace_settings.name = 'Non-Color'
    img.pixels[:] = px.reshape(-1)
    img.filepath_raw = LIVE
    img.file_format = 'PNG'
    img.save()
    print('a08 tint: wrote', LIVE)


main()
