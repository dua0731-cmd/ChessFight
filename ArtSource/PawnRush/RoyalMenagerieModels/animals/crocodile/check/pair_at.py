import bpy, sys, math
argv = sys.argv[sys.argv.index("--") + 1:]
fbx = argv[0]; pairs = [p.split("+") for p in argv[1].split(",")]; frames = [int(x) for x in argv[2].split(",")]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
sc = bpy.context.scene
arm = next(o for o in sc.objects if o.type == "ARMATURE")
acts = {a.name: a for a in bpy.data.actions}
arm.animation_data_create()
find = lambda w: next(a for n, a in acts.items() if n.endswith("|" + w) or n == w)
for a, b in pairs:
    for fa in frames:
        fb = fa
        arm.animation_data.action = find(a); sc.frame_set(fa if fa >= 0 else int(find(a).frame_range[1]))
        qa = {pb.name: pb.matrix_basis.to_quaternion() for pb in arm.pose.bones}
        arm.animation_data.action = find(b); sc.frame_set(fb if fb >= 0 else int(find(b).frame_range[1]))
        top = sorted(((min(math.degrees(qa[pb.name].rotation_difference(pb.matrix_basis.to_quaternion()).angle), 360 - math.degrees(qa[pb.name].rotation_difference(pb.matrix_basis.to_quaternion()).angle)), pb.name) for pb in arm.pose.bones), reverse=True)[:4]
        print("[at] %s f%d vs %s f%d: %s" % (a, fa, b, fb, "; ".join("%s %.1f" % (n, g) for g, n in top)))
