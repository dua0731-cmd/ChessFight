"""Fastest bone turns (deg/s) of the baked hunt clips, frame to frame at 30 a second and at 60 (subframes) - Unity's P37
measures each bone's world rotation per rendered frame."""
import bpy, sys, math
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
fbx = argv[0]
names = argv[1].split(",")
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
sc = bpy.context.scene
sc.render.fps = 30
arm = next(o for o in sc.objects if o.type == "ARMATURE")
acts = {a.name: a for a in bpy.data.actions}
print("actions:", sorted(acts)[:30])
for want in names:
    act = next((a for n, a in acts.items() if n.endswith(want) or n == want or ("|" + want) in n), None)
    if act is None:
        print("no action", want); continue
    arm.animation_data_create(); arm.animation_data.action = act
    f0, f1 = map(int, act.frame_range)
    for step in (1.0, 0.5):
        prev = None; top = []
        f = float(f0)
        while f <= f1 + 1e-6:
            sc.frame_set(int(math.floor(f)), subframe=f - math.floor(f))
            cur = {pb.name: (arm.matrix_world @ pb.matrix).to_quaternion() for pb in arm.pose.bones}
            if prev:
                for n, q in cur.items():
                    a = math.degrees(prev[n].rotation_difference(q).angle)
                    a = min(a, 360 - a)
                    top.append((a / (step / 30.0), f / 30.0, n))
            prev = cur
            f += step
        top.sort(reverse=True)
        seen = set(); out = []
        for r in top:
            if r[2] in seen: continue
            seen.add(r[2]); out.append("%s %.0f at %.3f" % (r[2], r[0], r[1]))
            if len(out) >= 6: break
        print("[turn] %s step 1/%d: %s" % (act.name, int(30 / step), "; ".join(out)))
