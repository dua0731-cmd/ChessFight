"""Put zone 1's preview renders (z1_<view>.png) on one labelled sheet, z1_sheet.jpg, in the same folder.

  <python with Pillow> z1_sheet.py [preview folder]
(the local 3D kit's python has Pillow: C:\\local3d\\ComfyUI_windows_portable\\python_embeded\\python.exe)
"""
import os
import sys

from PIL import Image, ImageDraw

ORDER = ['overview', 'gate', 'parade', 'balcony', 'fillers', 'drums', 'forest', 'halyards']


def main():
    folder = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), 'preview')
    shots = [(v, os.path.join(folder, 'z1_%s.png' % v)) for v in ORDER]
    shots = [(v, p) for v, p in shots if os.path.isfile(p)]
    if not shots:
        sys.exit('no z1_*.png in ' + folder)
    w, h = Image.open(shots[0][1]).size
    cols = 2
    rows = (len(shots) + cols - 1) // cols
    sheet = Image.new('RGB', (cols * w, rows * h), 'white')
    draw = ImageDraw.Draw(sheet)
    for i, (v, p) in enumerate(shots):
        x, y = (i % cols) * w, (i // cols) * h
        sheet.paste(Image.open(p).convert('RGB').resize((w, h)), (x, y))
        draw.rectangle((x, y, x + 9 * len(v) + 16, y + 22), fill='black')
        draw.text((x + 8, y + 5), v, fill='white')
    out = os.path.join(folder, 'z1_sheet.jpg')
    sheet.save(out, quality=88)
    print(out)


main()
