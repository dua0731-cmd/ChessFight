"""Put zone 3's preview renders (z3_rules.py) on one labelled sheet: preview/z3_sheet.jpg.

  python z3_sheet.py [<preview dir>]
"""
import os
import sys
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
VIEWS = [('gallery', 'east band gallery (A04 band, R03 rails)'), ('arches', 'sabre arches = fdy_11 (A01, A02, R07)'),
         ('stand', 'stand and exit from above = fdy_12'), ('terrace', 'terrace: exit A08, king\'s pole A09 / R08 / A10, A05'),
         ('ramp', 'ramp up to the stand: sloped R03 rails'), ('top', 'from above (z 46 - 136)')]


def main():
    d = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, 'preview')
    shots = [(Image.open(os.path.join(d, 'z3_%s.png' % k)).convert('RGB'), t) for k, t in VIEWS
             if os.path.isfile(os.path.join(d, 'z3_%s.png' % k))]
    w, h = 960, 540
    cols = 2
    rows = (len(shots) + cols - 1) // cols
    sheet = Image.new('RGB', (cols * w, rows * (h + 34)), (245, 242, 235))
    draw = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype('arial.ttf', 22)
    except OSError:
        font = ImageFont.load_default()
    for i, (im, title) in enumerate(shots):
        x, y = (i % cols) * w, (i // cols) * (h + 34)
        sheet.paste(im.resize((w, h)), (x, y + 34))
        draw.text((x + 10, y + 6), 'Z3 %s' % title, fill=(40, 40, 40), font=font)
    out = os.path.join(d, 'z3_sheet.jpg')
    sheet.save(out, quality=88)
    print(out)


if __name__ == '__main__':
    main()
