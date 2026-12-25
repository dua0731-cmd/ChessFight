"""The finished mesh with its skin and skeleton in poses: python look3.py <build folder> out.jpg pose:view ..."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, bpy
from mathutils import Matrix
from rlib import reset, studio, camera, shoot
import eagle_gen as G, pose as Q, look as K
from look2 import named
def apply(rig, D, P):
    """The solved pose on the Blender skeleton (each bone's turn from rest about the model's axes, its joint where solved)."""
    for pb in rig.pose.bones:
        h = Q.REST[pb.name][0]
        m = Matrix(D[pb.name].tolist()).to_4x4(); t = P[pb.name] - D[pb.name] @ h
        m.translation = t.tolist()
        pb.matrix = m @ pb.bone.matrix_local
        bpy.context.view_layer.update() if False else None
def fast(rig, D, P):
    # parents first, matrix_basis worked out here: no scene update for each bone
    for pb in rig.pose.bones:
        def W(n):
            h = Q.REST[n][0]; m = Matrix(D[n].tolist()).to_4x4(); m.translation = (P[n] - D[n] @ h).tolist(); return m @ rig.data.bones[n].matrix_local
        b = pb.bone
        if b.parent:
            rel = b.parent.matrix_local.inverted() @ b.matrix_local
            pb.matrix_basis = rel.inverted() @ (W(b.parent.name).inverted() @ W(b.name))
        else: pb.matrix_basis = b.matrix_local.inverted() @ W(b.name)
if __name__ == "__main__":
    folder, out, items = sys.argv[1], sys.argv[2], sys.argv[3:]
    bpy.ops.wm.open_mainfile(filepath=os.path.join(folder, "TU_Eagle.blend"))
    studio((960, 640), 16, sun=3.0, strength=.85); rig = bpy.data.objects["TU_Eagle_Rig"]; files = []; last = None
    for i, it in enumerate(items):
        ps, view = it.split(":")
        if ps != last:
            b, body = named(ps); D, J = Q.solve(b, body); fast(rig, D, J); last = ps
        e, a, l = K.VIEWS[view]; camera(e, a, l); f = out + f".{i}.png"; shoot(f); files.append(f)
    from PIL import Image
    n = len(files); c = 2 if n > 1 else 1
    S = Image.new("RGB", (960 * c, 640 * ((n + c - 1) // c)))
    for i, f in enumerate(files): S.paste(Image.open(f).convert("RGB"), ((i % c) * 960, (i // c) * 640))
    S.save(out, quality=88)
