"""For the shallow/deep pair: per arm bone and frame, the gap split into swing (bone axis direction, parent space) and
twist (about the bone)."""
import bpy, sys, math
from mathutils import Vector
argv = sys.argv[sys.argv.index("--") + 1:]
fbx, a, b = argv[0], argv[1], argv[2]
bones = argv[3].split(",")
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
sc = bpy.context.scene
arm = next(o for o in sc.objects if o.type == "ARMATURE")
acts = {x.name: x for x in bpy.data.actions}
arm.animation_data_create()
find = lambda w: next(x for n, x in acts.items() if n.endswith("|" + w) or n == w)
def sample(act, n):
    arm.animation_data.action = act
    out = []
    for f in range(n + 1):
        sc.frame_set(f)
        out.append({k: arm.pose.bones[k].matrix_basis.to_quaternion() for k in bones})
    return out
A, B = find(a), find(b)
n = min(int(A.frame_range[1]), int(B.frame_range[1]))
sa, sb = sample(A, n), sample(B, n)
y = Vector((0, 1, 0))
for k in bones:
    rows = []
    for f in range(n + 1):
        qa, qb = sa[f][k], sb[f][k]
        g = math.degrees(qa.rotation_difference(qb).angle); g = min(g, 360 - g)
        sw = math.degrees((qa @ y).angle(qb @ y))
        rows.append((f / 30.0, g, sw))
    s = " ".join("%.2f:%.0f/%.0f" % r for r in rows if r[0] >= 0.9 and r[0] <= 2.0 and int(round(r[0] * 30)) % 2 == 0)
    print("[axis] %s total/swing: %s" % (k, s))
