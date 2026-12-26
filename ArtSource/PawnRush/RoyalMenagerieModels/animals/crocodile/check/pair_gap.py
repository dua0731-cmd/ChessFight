"""How far apart the shallow and deep clips' bones are (local rotation, degrees) frame by frame: over ~150 the mixer's
blend flips."""
import bpy, sys, math
argv = sys.argv[sys.argv.index("--") + 1:]
fbx = argv[0]
pairs = [p.split("+") for p in argv[1].split(",")]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
sc = bpy.context.scene
arm = next(o for o in sc.objects if o.type == "ARMATURE")
acts = {a.name: a for a in bpy.data.actions}
arm.animation_data_create()
find = lambda w: next(a for n, a in acts.items() if n.endswith("|" + w) or n == w)
def sample(act, n):
    arm.animation_data.action = act
    out = []
    for f in range(n + 1):
        sc.frame_set(f)
        out.append({pb.name: pb.matrix_basis.to_quaternion() for pb in arm.pose.bones})
    return out
for a, b in pairs:
    A, B = find(a), find(b)
    n = min(int(A.frame_range[1]), int(B.frame_range[1]))
    sa, sb = sample(A, n), sample(B, n)
    worst = {}
    for f in range(n + 1):
        for k in sa[f]:
            g = math.degrees(sa[f][k].rotation_difference(sb[f][k]).angle)
            g = min(g, 360 - g)
            if g > worst.get(k, (0, 0))[0]:
                worst[k] = (g, f / 30.0)
    top = sorted(worst.items(), key=lambda kv: -kv[1][0])[:12]
    print("[gap] %s + %s: %s" % (a, b, "; ".join("%s %.0f at %.2f" % (k, g, t) for k, (g, t) in top)))
    over = sorted({round(f / 30.0, 2) for f in range(n + 1) for k in sa[f] if min(math.degrees(sa[f][k].rotation_difference(sb[f][k]).angle), 360 - math.degrees(sa[f][k].rotation_difference(sb[f][k]).angle)) > 100})
    print("[gap>100] frames:", over[:40])
