"""The Tripo cooks among the kitchen's own models, for checking where their hands land (R1097, 12-15).

The kitchen-frame FBXs (Resources/RoyalKitchen/Models: Blender x, y, z = Unity x, z, y) are imported as they hang; each
cook's role .blend (rk_k3_tripo_cooks.py roles) is appended at its place in the kitchen (rk_k3_cook_roles.PLACES).
Stills from beside each cook through his clip, and from the Unity play shots' eyes.

    blender -b --factory-startup --python rk_k3_cook_testbed.py -- top [role ...]     # the floor round each cook, from above
    blender -b --factory-startup --python rk_k3_cook_testbed.py -- views role ...     # stills/k3/testbed/<role>_{left,right,shot}.png
"""
import bpy
import math
import os
import sys
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
MODELS = os.path.join(ROOT, "Assets", "Resources", "RoyalKitchen", "Models")
OUT = os.path.join(HERE, "stills", "k3", "testbed")

import rk_k3_cook_roles as cr   # noqa: E402

KITCHEN = ["K1/rk_k1_scullery", "K1/rk_k1_dresser", "K1/rk_k1_gallery", "K1/rk_k1_pump", "K1/rk_k1_crank_stand",
           "K1/rk_k1_pump_post", "K2/RK_K2_Worktable", "K2/RK_K2_Range", "K2/RK_K2_Props", "K2/RK_K2_Floor",
           "K2/RK_K2_Firewood", "K3/K3_hearth", "K3/K3_serving"]

# Unity play-shot eyes and targets (RoyalKitchenPlayShots.cs rk_cook_*), Unity coordinates
SHOTS = {
    "washer": ((-14, 10, 11), (-23, 5.5, 15), 60),
    "scrubber": ((-14, 10, 34), (-22, 5, 40), 60),
    "pump": ((-16, 10, 50), (-23.5, 5.5, 55.5), 60),
    "chopper": ((-14, 11, 59), (-14, 5.5, 73), 72),
    "board": ((24, 11, 60), (24, 5.5, 74), 60),
    "saucier": ((31, 12, 88), (24, 5, 84), 60),
    "keeper": ((25, 10, 99), (20, 5, 95), 60),
}
# the builder's cook spots (RoyalKitchenBuilder.Cook): x, z, facing - the top views' middles
HOSTS = {
    "washer": [(-23, 15, 270)], "scrubber": [(-22, 40, 270)], "pump": [(-23.5, 55.5, 270)],
    "chopper": [(-20.9, 73, 180), (-8.9, 73, 180), (3.1, 73, 180), (15.1, 73, 180)],
    "board": [(21.5, 73, 180), (26.5, 74.5, 180)], "saucier": [(24, 84, 90)], "keeper": [(20, 95, 0)],
}
# per role: the close views' target in the cook's frame
FOCUS = {"washer": (0, 1.9, 3.0), "scrubber": (0, 1.2, 3.4), "pump": (.2, 1.4, 4.2), "chopper": (0, 1.8, 3.8),
         "board": (0, 1.8, 3.2), "saucier": (0, 1.6, 3.0), "keeper": (.3, 2.2, 2.6)}


def U(x, y, z):
    """Unity point -> Blender."""
    return Vector((x, z, y))


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def import_fbx(rel, matrix=None):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(MODELS, rel + ".fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    if matrix is not None:
        for o in new:
            if o.parent is None:
                o.matrix_world = matrix @ o.matrix_world
    return new


def kitchen():
    for rel in KITCHEN:
        if os.path.exists(os.path.join(MODELS, rel + ".fbx")):
            import_fbx(rel)
    # the pump's drum rides the handle (its pivot); the crank wheel stands in the kitchen's frame
    for rel, M in (("K1/rk_k1_pump_drum", Matrix.Translation(U(*cr.PUMP_PIVOT)) @
                    Matrix.Rotation(math.radians(cr.PUMP_LOW_DEG), 4, "X")),
                   ("K1/rk_k1_crank_wheel", None)):
        if os.path.exists(os.path.join(MODELS, rel + ".fbx")):
            import_fbx(rel, M)
    # the scullery's own crank stand is switched off in Unity (the split stand and wheel stand in for it)
    for o in bpy.data.objects:
        if o.name.startswith("RK crank stand (wheel, gears, frame, shaft)"):
            o.hide_render = o.hide_viewport = True


def unity_yaw(f):
    """A Unity yaw (degrees, 0 faces +z) as a Blender rotation."""
    return Matrix.Rotation(-math.radians(f), 4, "Z")


def camera(eye, target, fov):
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    bpy.context.scene.collection.objects.link(cam)
    cam.location = U(*eye)
    d = U(*target) - U(*eye)
    cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    cam.data.angle = math.radians(fov)
    cam.data.clip_end = 400
    bpy.context.scene.camera = cam
    return cam


def look_setup(w=960, h=640):
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sh = sc.display.shading
    sh.light = "STUDIO"
    sh.color_type = "MATERIAL"
    sh.show_shadows = True
    sh.show_cavity = True
    sc.render.resolution_x, sc.render.resolution_y = w, h
    sc.render.image_settings.file_format = "PNG"
    for m in bpy.data.materials:   # textures that did not load show magenta: draw those flat
        if m.use_nodes and m.node_tree:
            for n in list(m.node_tree.nodes):
                if n.type == "TEX_IMAGE" and (n.image is None or (n.image.packed_file is None and not os.path.exists(
                        bpy.path.abspath(n.image.filepath, library=n.image.library)))):
                    m.node_tree.nodes.remove(n)


def render(path):
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("[testbed]", path)


def top(role):
    """From above, 26 m square round the cook's old spot."""
    x, z, _ = HOSTS[role][0]
    cam = bpy.data.objects.new("top", bpy.data.cameras.new("top"))
    bpy.context.scene.collection.objects.link(cam)
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 26
    cam.location = U(x, 60, z)
    cam.rotation_euler = (0, 0, 0)
    bpy.context.scene.camera = cam
    look_setup(800, 800)
    render(os.path.join(OUT, "top_%s.png" % role))
    bpy.data.objects.remove(cam)


# ------------------------------------------------------------------ the cooks in place

def cook_to_unity(role, p, i=0):
    """A point of the cook's frame (x right, y forward, z up) as a Unity point."""
    x0, z0, f, lift = cr.PLACES[role][i]
    a = math.radians(f)
    return (x0 + p[0] * math.cos(a) + p[1] * math.sin(a), lift + p[2], z0 - p[0] * math.sin(a) + p[1] * math.cos(a))


def place_role(role):
    """Every cook of the role at his place; returns their armatures."""
    path = os.path.join(HERE, "TripoCooks", "role_%s.blend" % role)
    arms = []
    for i, (x0, z0, f, lift) in enumerate(cr.PLACES[role]):
        with bpy.data.libraries.load(path) as (src, dst):
            dst.objects = list(src.objects)
        M = Matrix.Translation(U(x0, lift, z0)) @ unity_yaw(f)
        for o in dst.objects:
            if o is None:
                continue
            bpy.context.scene.collection.objects.link(o)
            if o.parent is None:
                o.matrix_world = M @ o.matrix_world
            if o.type == "ARMATURE":
                arms.append(o)
    return arms


# what a cook works at stays drawn even when it stands between the camera and him
KEEP = {"washer": (), "scrubber": ("RK crank",), "pump": ("RK pump", "rk_k1_pump"), "chopper": ("RK leek", "RK worktable top"),
        "board": ("RK carried board", "RK board"), "saucier": ("RK range", "RK pan"), "keeper": ("RK hearth", "K3 hearth")}


# the close views' eyes from the focus in the cook's frame: sideways, forward, up (in front of the scullery's cooks
# is their sink wall, so they are seen from beside and a little behind)
VIEW = {"scrubber": (9.0, -3.0, 3.0), "pump": (9.0, -1.0, 2.5), "washer": (8.5, 4.0, 3.0), "board": (9.5, 0.0, 3.5),
        "chopper": (9.5, 0.5, 3.0), "saucier": (9.0, -1.5, 3.0), "keeper": (9.0, 0.5, 3.0)}


def clear_view(eye, targets, keep=None, cooks=("K3 cook", "Rig")):
    """Kitchen pieces between the camera and the cook (rays to targets) are not drawn."""
    for o in bpy.data.objects:
        if o.type == "MESH":
            o.hide_viewport = o.hide_render = False
    eye = Vector(eye)
    if keep is None:
        keep = ()
    for _ in range(12):
        hit_any = False
        dg = bpy.context.evaluated_depsgraph_get()
        for tg in targets:
            d = Vector(tg) - eye
            ok, loc, nrm, idx, ob, M = bpy.context.scene.ray_cast(dg, eye, d.normalized(), distance=d.length - 1.0)
            if ok and ob is not None and not ob.name.startswith(cooks) and not ob.hide_viewport:
                ob = bpy.data.objects.get(ob.name, ob)
                if ob.name.startswith(tuple(keep)):
                    continue
                ob.hide_viewport = ob.hide_render = True
                print("[testbed] hidden for the view:", ob.name)
                hit_any = True
        if not hit_any:
            break


def strip_images(paths, out):
    import numpy as np
    ims = []
    for p in paths:
        im = bpy.data.images.load(p)
        a = np.empty(im.size[0] * im.size[1] * 4, dtype=np.float32)
        im.pixels.foreach_get(a)
        ims.append(a.reshape(im.size[1], im.size[0], 4))
        bpy.data.images.remove(im)
    row = np.ascontiguousarray(np.concatenate(ims, axis=1))
    h, w = row.shape[:2]
    im = bpy.data.images.new(os.path.basename(out), w, h, alpha=True)
    im.pixels.foreach_set(row.ravel())
    im.filepath_raw = out
    im.file_format = "PNG"
    im.save()
    for p in paths:
        os.remove(p)
    print("[testbed]", out)


def role_views(role, n=5, views=("left", "right")):
    """The role's cooks in the kitchen: n times through the clip from beside the first (his left and right, ahead)."""
    place_role(role)
    sc = bpy.context.scene
    sc.render.fps = 30
    length = cr.ROLES[role][2]
    look_setup(600, 680)
    sc.display.shading.color_type = "TEXTURE"
    fx, fy, fz = FOCUS[role]
    tgt = cook_to_unity(role, FOCUS[role])
    rays = [U(*cook_to_unity(role, p)) for p in ((fx - 1.2, fy - .8, fz + .6), (fx + 1.2, fy - .8, fz + .6),
                                                 (fx, fy - 1.2, fz + 2.5))]
    keep = KEEP.get(role, ())
    for view in views:
        side = -1 if view == "left" else 1
        sx, fwd, up = VIEW.get(role, (8.5, 9.0, 3.0))
        eye = cook_to_unity(role, (fx + side * sx, fy + fwd, fz + up))
        cam = camera(eye, tgt, 40)
        clear_view(U(*eye), rays, keep)
        paths = []
        for k in range(n):
            sc.frame_set(int(round(length * 30 * k / n)))
            pth = os.path.join(OUT, "_%s_%s_%d.png" % (role, view, k))
            render(pth)
            paths.append(pth)
        strip_images(paths, os.path.join(OUT, "%s_%s.png" % (role, view)))
        bpy.data.objects.remove(cam)


def play_eye(role, t=0.0):
    eye, tgt, fov = SHOTS[role]
    cam = camera(eye, tgt, fov)
    clear_view(U(*eye), [U(*cook_to_unity(role, FOCUS[role], i)) for i in range(len(cr.PLACES[role]))])
    look_setup(960, 540)
    bpy.context.scene.display.shading.color_type = "TEXTURE"
    bpy.context.scene.frame_set(int(round(t * 30)))
    render(os.path.join(OUT, "%s_shot.png" % role))
    bpy.data.objects.remove(cam)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    os.makedirs(OUT, exist_ok=True)
    roles = [a for a in args if a in SHOTS]
    if "top" in args:
        fresh()
        kitchen()
        for r in roles or list(SHOTS):
            top(r)
    if "views" in args:
        for r in roles:
            fresh()
            kitchen()
            role_views(r)
            play_eye(r)
