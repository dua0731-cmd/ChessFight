"""Fastest bone turns (deg/s) of the shallow / deep hunt clips blended as Unity's mixer does (local rotations nlerped,
hemisphere-aligned; locations lerped), at weights d of the deep one - every 1/60 s."""
import bpy, sys, math
from mathutils import Quaternion, Vector, Matrix
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
fbx = argv[0]
pairs = [p.split("+") for p in argv[1].split(",")]
weights = [float(x) for x in argv[2].split(",")]
u_from = float(argv[3]) if len(argv) > 3 else 0.0
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
sc = bpy.context.scene
sc.render.fps = 30
arm = next(o for o in sc.objects if o.type == "ARMATURE")
acts = {a.name: a for a in bpy.data.actions}
arm.animation_data_create()


def find(want):
    return next(a for n, a in acts.items() if n.endswith("|" + want) or n == want)


def sample(act, steps):
    arm.animation_data.action = act
    out = []
    for f in steps:
        sc.frame_set(int(math.floor(f)), subframe=f - math.floor(f))
        out.append({pb.name: pb.matrix_basis.decompose() for pb in arm.pose.bones})
    return out


for a, b in pairs:
    A, B = find(a), find(b)
    f1 = min(int(A.frame_range[1]), int(B.frame_range[1]))
    steps = [i * 0.5 for i in range(int(u_from * 60), 2 * f1 + 1)]
    sa, sb = sample(A, steps), sample(B, steps)
    arm.animation_data.action = None
    for d in weights:
        prev = None
        top = []
        for i, f in enumerate(steps):
            for pb in arm.pose.bones:
                la, qa, ka = sa[i][pb.name]
                lb, qb, kb = sb[i][pb.name]
                if qa.dot(qb) < 0.0:
                    qb = -qb
                q = Quaternion((qa.w * (1 - d) + qb.w * d, qa.x * (1 - d) + qb.x * d, qa.y * (1 - d) + qb.y * d, qa.z * (1 - d) + qb.z * d)).normalized()
                pb.matrix_basis = Matrix.LocRotScale(la.lerp(lb, d), q, ka.lerp(kb, d))
            bpy.context.view_layer.update()
            cur = {pb.name: (arm.matrix_world @ pb.matrix).to_quaternion() for pb in arm.pose.bones}
            if prev:
                for n, q in cur.items():
                    ang = math.degrees(prev[n].rotation_difference(q).angle)
                    ang = min(ang, 360 - ang)
                    top.append((ang / (0.5 / 30.0), f / 30.0, n))
            prev = cur
        top.sort(reverse=True)
        seen, out = set(), []
        for r in top:
            if r[2] in seen:
                continue
            seen.add(r[2])
            out.append("%s %.0f at %.3f" % (r[2], r[0], r[1]))
            if len(out) >= 5:
                break
        print("[blend] %s + %s d %.2f: %s" % (a, b, d, "; ".join(out)))
