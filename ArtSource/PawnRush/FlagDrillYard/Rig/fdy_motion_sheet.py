"""fdy_motion_sheet.py - label the motion preview fdy_rig.py made (plain Python + PIL, run after it).

    python fdy_motion_sheet.py <model folder>

Reads <asset>_rig.json and <asset>_motion.jpg in the folder; writes <asset>_motion_sheet.jpg: a title, and each clip's
row with its name, length and whether it loops.
"""
import json
import os
import sys

from PIL import Image, ImageDraw, ImageFont


def main():
    folder = os.path.abspath(sys.argv[1])
    asset = os.path.basename(folder.rstrip('\\/'))
    with open(os.path.join(folder, asset + '_rig.json'), encoding='utf-8') as f:
        rig = json.load(f)
    grid = Image.open(os.path.join(folder, asset + '_motion.jpg')).convert('RGB')
    clips = rig['clips']
    row_h = grid.height // len(clips)
    label_w, title_h = 300, 44
    out = Image.new('RGB', (grid.width + label_w, grid.height + title_h), (245, 242, 236))
    out.paste(grid, (label_w, title_h))
    d = ImageDraw.Draw(out)
    try:
        big = ImageFont.truetype('C:/Windows/Fonts/malgun.ttf', 24)
        small = ImageFont.truetype('C:/Windows/Fonts/malgun.ttf', 19)
    except OSError:
        big = small = ImageFont.load_default()
    d.text((12, 8), '%s - %d clips (%s), %d bones, not yet seen in Unity' % (asset, len(clips), rig['clip_set'], len(rig['bones'])),
           fill=(30, 30, 30), font=big)
    for i, c in enumerate(clips):
        y = title_h + i * row_h + row_h // 2 - 22
        d.text((12, y), c['name'], fill=(30, 30, 30), font=small)
        d.text((12, y + 24), '%.2f s, %s' % (c['seconds'], 'loop' if c['loop'] else 'once'), fill=(110, 110, 110), font=small)
        d.line([(0, title_h + i * row_h), (out.width, title_h + i * row_h)], fill=(220, 215, 205), width=1)
    path = os.path.join(folder, asset + '_motion_sheet.jpg')
    out.save(path, quality=90)
    print(path)


if __name__ == '__main__':
    main()
