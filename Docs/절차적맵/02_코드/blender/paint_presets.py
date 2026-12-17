"""Named stroke layouts for the module wall's paint pass (2026-12-02), run inside Blender's Python (headless):

  blender -b --factory-startup --python C:\\cf-art\\blender\\paint_presets.py -- <preset> [<preset> ...]

Random big facets that each lean a lot read as camouflage (tried with 7 and 10 degrees on 12-02); a stroke reads as a
stroke when it is long and thin, follows the courses and leans only a little.
  long   horizontal strokes about a metre by 16 cm and 60 by 11 cm, low lean, nearly no colour
  short  half-metre strokes, all the same way within an area, lean 2.4 degrees
"""
import os
import sys

sys.path.insert(0, 'C:/cf-art/blender')
import paintdabs as PD  # noqa: E402

PRESETS = {
    'long': dict(passes=((1.0, 0.16, 2.2), (0.6, 0.11, 0.9)), jitter=0.3, angle_deg=2.0, patch_deg=10.0, spread_deg=8.0,
                 lean_deg=3.0, curve=0.2, wobble=0.06, narrow=0.2, dry=0.05, streaks=4, value=0.010, hue=0.008,
                 broad=0.006, accent=0.04, sheen=0.4, tile_m=2.4),
    'short': dict(passes=((0.5, 0.2, 2.0), (0.3, 0.13, 0.9)), jitter=0.3, angle_deg=2.0, patch_deg=20.0, spread_deg=12.0,
                  lean_deg=2.4, curve=0.25, wobble=0.07, narrow=0.25, dry=0.06, streaks=4, value=0.010, hue=0.008,
                  broad=0.006, accent=0.04, sheen=0.4, tile_m=2.4),
}
args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
for name in args:
    out = 'C:/cf-art/gen/study/paintdabs/tex_%s' % name
    d = PD.save_textures(out, **PRESETS[name])
    PD.PL.sheet(d, 'C:/cf-art/gen/study/paintdabs/%s_textures.png' % name)
    print('PRESET %s: %d strokes, uncovered %.4f' % (name, d['params']['dabs'], d['params']['uncovered']))
