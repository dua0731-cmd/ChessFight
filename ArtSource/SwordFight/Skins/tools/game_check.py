# Sword skins Set1: the painted model, the baked game model and what lies in Assets, under the same studio light: rows of
# <Piece>/check/game.png, each with the hilt from the front, from the front right and from the right, then the blade lying on
# its side; and the mean colour difference of the baked model from the painted one.
#   blender -b --python-exit-code 1 --python tools/game_check.py -- <Piece> ...
# The third row reads the .fbx and the textures of Assets/Art/SwordFightSkins themselves.
import bpy, os, re, sys
import numpy as np
HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); sys.path.insert(0, os.path.join(HERE, "tools"))
import view
from sheet import save
DST = os.path.abspath(os.path.join(HERE, *[".."] * 3, "Assets", "Art", "SwordFightSkins")); src = open(os.path.join(HERE, "build_skin.py"), encoding="utf-8").read()
NAME = dict(re.findall(r'"(\w+)": "(\w+Skin_\w+)"', src)); num = lambda t: {k: eval(v) for k, v in re.findall(r'"(\w+)": (\([^:]*?\)(?: / \d+)?)[,}]', src.split(t, 1)[1].split("[PIECE]", 1)[0])}; DEFAULT, LOW = num("DEFAULT = "), num("GRIP_LOW = "); TOP = {"King": .47, "Queen": .47, "Rook": .53, "Bishop": .47, "Knight": .44}       # the hilt's upper end, 0 pommel .. 1 tip
def box(ob):
    q = []
    for o in ob: a = np.empty(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get("co", a); m = np.array(o.matrix_world); q.append(a.reshape(-1, 3) @ m[:3, :3].T + m[:3, 3])
    q = np.concatenate(q); return q.min(0), q.max(0)
for P in sys.argv[sys.argv.index("--") + 1:]:
    out = os.path.join(HERE, P, "check"); tmp = os.path.join(out, "_shot.png"); rows = []; ref = None
    for kind in ("painted", "game", "unity"):
        n = NAME[P]
        if kind == "unity":
            f = os.path.join(DST, n + ".fbx")
            if not os.path.exists(f): continue
            bpy.data.objects.remove(bpy.data.objects[n]); bpy.ops.import_scene.fbx(filepath=f); o = next(o for o in bpy.context.scene.objects if o.type == 'MESH'); m = bpy.data.materials[n + ".game"]; o.data.materials.clear(); o.data.materials.append(m)
            for t in m.node_tree.nodes:
                if t.type == 'TEX_IMAGE': cs = t.image.colorspace_settings.name; im = bpy.data.images.load(os.path.join(DST, os.path.basename(bpy.path.abspath(t.image.filepath))), check_existing=False); im.colorspace_settings.name = cs; t.image = im
        else: bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, P, f"{P.lower()}_skin_{kind}.blend"))
        if kind == "game": bpy.data.materials[n].name = n + ".game"; bpy.data.materials[n + ".game"].use_fake_user = True
        ob = [o for o in bpy.context.scene.objects if o.type == 'MESH' and not o.hide_render]; bpy.context.view_layer.update(); lo, hi = box(ob)
        if kind == "painted": ref = lo, hi
        else:
            o = ob[0]; hand = DEFAULT[P][0] + DEFAULT[P][2]; k = (ref[1][2] - LOW[P]) / (DEFAULT[P][1] - hand); mid = (ref[0] + ref[1]) / 2 - k * (lo + hi) / 2; mid[2] = LOW[P] - k * hand            # the fit of build_skin.py backwards
            o.matrix_world = view.mathutils.Matrix.Translation(mid) @ view.mathutils.Matrix.Scale(k, 4) @ o.matrix_world; bpy.context.view_layer.update()
        for x in [x for x in bpy.data.objects if x.type in ('CAMERA', 'LIGHT')]: bpy.data.objects.remove(x)
        cam = view.studio(); H, t = 900, TOP[P]; hz = t + .04; c = (ref[0][0] + ref[1][0]) / 2; w = lambda a: int(H * a / hz)
        cells = [view.over(view.shot(cam, d, (x, hz / 2 - .02), hz, (H, w(a)), tmp, 32)) for d, x, a in (("f", c, .42), ("q", 0, .42), ("s", 0, .20))]
        bl = view.over(view.shot(cam, "f", (c * (P != "Rook"), (1.01 + t) / 2), 1.01 - t, (1100, 330 if P != "Knight" else 420), tmp, 32)); q = view.over(view.shot(cam, "q", (0, (1.01 + t) / 2), 1.01 - t, (1100, 330 if P != "Knight" else 420), tmp, 32)); pad = np.ones((H, 1100, 3), np.float32); sheet = np.concatenate([np.rot90(bl), np.rot90(q)], 0)[:H]; pad[:sheet.shape[0]] = sheet
        rows.append(cells + [pad])
        if kind == "game":
            d = [np.abs(a - b).mean(-1)[np.minimum(a, b).min(-1) < .97].mean() for a, b in zip(rows[0], rows[1])]; print("GAMEDIFF", P, "front %.4f oblique %.4f side %.4f blade %.4f" % tuple(d))
    save(os.path.join(out, "game.png"), np.concatenate([np.concatenate(r, 1) for r in rows], 0)); print("CHECK", P, len(rows), "rows")
