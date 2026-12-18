"""R1072 12-16 2nd (the user in Unity: "지금 건초가 너무 어두워 건초랑 ... 실제 건초 색으로 해"): the bales' straw
pictures (z1_r1095_straw, z1_r1095_straw_end; in Z1_A01_hay_bale, Z1_B06_loft_hay, Z1_B10_broom) taken from the 12-13 deep
amber (#B26A22 / #98641F mean) to real dry hay, warm gold (#D8AC53 / #BE974C in the picture; Unity's sky light cools it): each texel keeps its brightness against the mean
and a third of its own hue drift. make_straw's source picture is no longer on this PC, so this recolours the 12-13
pictures (B below: a copy of them as git had them before 12-16).

    blender -b --factory-startup --python recolor_hay_1216.py
"""
import bpy, numpy as np, os, shutil
REPO = r'C:/Users/Makebot2/Documents/GitHub/ChessFight'
Z1 = REPO + '/Assets/Resources/KnightStables/Models/Z1/'
def hexc(h): return np.array([int(h[i:i + 2], 16) / 255.0 for i in (1, 3, 5)], np.float32)
def load(p):
    im = bpy.data.images.load(p); w, h = im.size
    a = np.array(im.pixels[:], np.float32).reshape(h, w, 4); bpy.data.images.remove(im); return a
def save(a, p):
    h, w, _ = a.shape
    im = bpy.data.images.new('x', w, h, alpha=False)
    im.pixels.foreach_set(np.clip(a, 0, 1).ravel()); im.filepath_raw = p; im.file_format = 'PNG'; im.save(); bpy.data.images.remove(im)
LUM = np.array([.2126, .7152, .0722], np.float32)
def recolor(src, dst, target, contrast):
    a = load(src); rgb = a[..., :3]
    mean = rgb.reshape(-1, 3).mean(0)
    k = (rgb @ LUM) / float(mean @ LUM)                   # each texel's brightness against the mean
    k = 1 + (k - 1) * contrast
    tint = rgb / mean                                       # its own hue drift, kept a little
    tint = 1 + (tint - tint.reshape(-1, 3).mean(0)) * .35
    a[..., :3] = target * k[..., None] * tint
    save(a, dst)
    print('RECOLOR', os.path.basename(dst), '#%02X%02X%02X' % tuple(int(round(c * 255)) for c in np.clip(a[..., :3], 0, 1).reshape(-1, 3).mean(0)))
B = os.environ.get('HAY_SRC', r'C:/temp/hay_backup/')   # the 12-13 pictures
for name, target, contrast in (('z1_r1095_straw', hexc('#DDAA50'), .95), ('z1_r1095_straw_end', hexc('#C49248'), .9)):
    out = Z1 + 'Z1_A01_hay_bale/' + name + '.png'
    recolor(B + name + '.png', out, target, contrast)
    for other in ('Z1_B06_loft_hay', 'Z1_B10_broom'):
        d = Z1 + other + '/' + name + '.png'
        if os.path.exists(d): shutil.copyfile(out, d)
