"""python look2.py out.jpg pose:view ..."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, bpy
from rlib import reset, studio, camera, shoot
import eagle_gen as G, pose as Q, look as K
from shapes import turn, V
def named(n):
    b = Q.Bird(); body = None
    if "+" in n:                                                    # (perch+angry: a face on a pose)
        n, face = n.split("+"); b, body = named(n); Q.show(b, face); return b, body
    if n.startswith("glide"): Q.glide(b); Q.legs(b, "tucked"); b["toes"] = 35
    elif n.startswith("beat"): Q.glide(b); Q.beat(b, float(n[4:]) / 100, 1); Q.legs(b, "tucked"); b["toes"] = 35
    elif n.startswith("fold"): Q.glide(b); Q.fold(b, float(n[4:] or 100) / 100); Q.legs(b, "stand"); body = turn(V(1, 0, 0), -0.0)
    elif n.startswith("perch"): Q.glide(b); Q.fold(b, 1); Q.legs(b, "stand"); body = turn(V(1, 0, 0), -20); b["neckPitch"] = 16; b["tailPitch"] = -4; b["tailSpread"] = -6 if G is Q.G else 0; [b.__setitem__(k, b[k] - 20) for k in ("thighL", "thighR")]
    return b, body
if __name__ == "__main__":
    out, items = sys.argv[1], sys.argv[2:]
    reset(); studio((960, 640), 8); P = G.build(); M = K.mats(); K.mesh_all(P, M); files = []; last = None
    for i, it in enumerate(items):
        ps, view = it.split(":")
        if ps != last:
            b, body = named(ps); D, J = Q.solve(b, body)
            for p, v in zip(P, Q.skinned(P, D, J)):
                me = bpy.data.objects[p.name].data; me.vertices.foreach_set("co", v.astype(np.float32).ravel()); me.update()
            last = ps
        e, a, l = K.VIEWS[view]; camera(e, a, l); f = f"/tmp/eagle/_w_{i}.png"; shoot(f); files.append(f)
    from PIL import Image
    n = len(files); c = 2 if n > 1 else 1
    S = Image.new("RGB", (960 * c, 640 * ((n + c - 1) // c)))
    for i, f in enumerate(files): S.paste(Image.open(f).convert("RGB"), ((i % c) * 960, (i // c) * 640))
    S.save(out, quality=88)
