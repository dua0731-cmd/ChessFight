import bpy, sys, math
argv = sys.argv[sys.argv.index("--") + 1:]
fbx = argv[0]; pairs = [p.split("+") for p in argv[1].split(",")]; t1 = float(argv[2])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
sc = bpy.context.scene
arm = next(o for o in sc.objects if o.type == "ARMATURE")
acts = {a.name: a for a in bpy.data.actions}
arm.animation_data_create()
find = lambda w: next(a for n, a in acts.items() if n.endswith("|" + w) or n == w)
for a, b in pairs:
    worst = (0, "", 0)
    for f in range(int(t1 * 30) + 1):
        arm.animation_data.action = find(a); sc.frame_set(f)
        qa = {pb.name: (pb.matrix_basis.to_quaternion(), pb.matrix_basis.to_translation()) for pb in arm.pose.bones}
        arm.animation_data.action = find(b); sc.frame_set(f)
        for pb in arm.pose.bones:
            g = math.degrees(qa[pb.name][0].rotation_difference(pb.matrix_basis.to_quaternion()).angle); g = min(g, 360 - g)
            if g > worst[0]: worst = (g, pb.name, f / 30.0)
    print("[early] %s + %s up to %.2f s: at most %.3f deg (%s at %.2f)" % (a, b, t1, worst[0], worst[1], worst[2]))
