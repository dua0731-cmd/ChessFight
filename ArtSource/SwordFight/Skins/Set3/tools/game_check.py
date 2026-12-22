# Sword skins Set3: the game model beside the painted one, same studio light (<Piece>/check/game.png: top painted, bottom
# game; sheet, front, oblique of the hilt, then the blade turned on its side) and the mean difference of the front.
# blender -b --python tools/game_check.py -- <Piece> ...
import bpy, os, sys
import numpy as np
HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); sys.path.insert(0, os.path.join(HERE, "tools"))
import view, pieces
from sheetlib import *
def rd(p): im = bpy.data.images.load(p, check_existing=False); a = np.array(im.pixels[:], np.float32).reshape(im.size[1], im.size[0], 4)[..., :3]; bpy.data.images.remove(im); os.remove(p); return a
for P in sys.argv[sys.argv.index("--") + 1:]:
    out = os.path.join(HERE, P, "check"); tmp = os.path.join(out, "_game"); os.makedirs(tmp, exist_ok=True); S = Sheet(P); rows = []; box = None
    v = {w[0].split('@')[0]: w for w in getattr(pieces, P)["views"]}; views = [(*v["hilt"][:4], "fq"), (*v["blade"][:4], "f")]
    for kind in ("painted", "game"):
        bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, P, f"{P.lower()}_skin3_{kind}.blend"))
        ob = [o for o in bpy.context.scene.objects if o.type == 'MESH' and not o.hide_render]
        c = np.array([[*map(float, p)] for o in ob for p in o.bound_box]); lo, hi = c.min(0), c.max(0)
        if kind == "painted": box = lo, hi
        else:
            k = (box[1][2] - box[0][2]) / (hi[2] - lo[2]); o = ob[0]
            o.scale = (k,) * 3; o.location = (box[1] + box[0]) / 2 - k * (hi + lo) / 2; o.location.z = box[0][2] - k * lo[2]; bpy.context.view_layer.update()
        for x in [x for x in bpy.data.objects if x.type in ('CAMERA', 'LIGHT')]: bpy.data.objects.remove(x)
        view.shoot(P, tmp, views, cam=view.studio(), S=S, size=800)
        h, b = rd(os.path.join(tmp, "hilt.png")), rd(os.path.join(tmp, views[1][0].split('@')[0] + ".png")); rows.append((h, b))
    os.rmdir(tmp); d = [np.abs(a - b).mean(-1) for a, b in zip(*rows)]; w = d[0].shape[1] // 3
    ink = [(np.minimum(a, b).min(-1) < .97) for a, b in zip(*rows)]
    print("GAMEDIFF", P, "hilt front %.4f oblique %.4f blade %.4f" % (d[0][:, w:2 * w][ink[0][:, w:2 * w]].mean(), d[0][:, 2 * w:][ink[0][:, 2 * w:]].mean(), d[1][:, -d[1].shape[1] // 2:][ink[1][:, -d[1].shape[1] // 2:]].mean()))
    img = np.concatenate([np.concatenate([h, b], 1) for h, b in rows[::-1]], 0); im = bpy.data.images.new("g", img.shape[1], img.shape[0]); im.pixels[:] = np.dstack([img, np.ones(img.shape[:2])]).astype(np.float32).ravel()
    im.filepath_raw = os.path.join(out, "game.png"); im.file_format = 'PNG'; im.save()
