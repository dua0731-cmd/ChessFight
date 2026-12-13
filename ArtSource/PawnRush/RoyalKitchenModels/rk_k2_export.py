"""Royal kitchen K2 (rk-mid, R1097, 2026-12-14): the K2 models into Unity (the main, quoting the user: "오키 유니티에 넣어").

Reads the light copies (rk_k2_*_lite.blend, rk_lighten.py lite) and writes, through rk_kit.export, the FBX of each model
to Assets/Resources/RoyalKitchen/Models/K2/ and its far level (the "_LOD1" copies) to Models/K2/LOD/.
  - The section frame (pivot None): worktable, range, props (the placed copies only; the hidden pieces stay out),
    east wall, floor, firewood.
  - The models that ride a mover, each alone, in its mover's frame (a Unity point, no turn - the builder's roots have
    none): the four choppers' cleavers (ChopX0, TableY, LaneZ), the two carried boards (BoardX, TableY, BoardZ) and the
    three pans (PanX, HobY, PanZ).
The blends are not saved. Run: blender -b --factory-startup --python rk_k2_export.py
"""
import os, sys
import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_kit   # noqa: E402
import rk_k2_common as K   # noqa: E402

ZONE = "K2"


def open_blend(name):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, name))


def alone(obj_name, model, unity_pivot):
    """One object in a scratch collection, exported in its mover's frame; checks the object's origin is that pivot."""
    o = bpy.data.objects[obj_name]
    want = rk_kit.at(unity_pivot)
    miss = max(abs(a - b) for a, b in zip(o.matrix_world.translation, want))
    if miss > 1e-3:
        raise RuntimeError("%s: origin %s is not the mover's %s" % (obj_name, tuple(o.matrix_world.translation), want))
    tmp = bpy.data.collections.new("rk export " + model)
    bpy.context.scene.collection.children.link(tmp)
    tmp.objects.link(o)
    try:
        return rk_kit.export(tmp.name, model, ZONE, pivot=unity_pivot)
    finally:
        tmp.objects.unlink(o)
        bpy.data.collections.remove(tmp)


def main():
    out = []
    open_blend("rk_k2_worktable_lite.blend")
    cleavers = ["RK chopper %d cleaver" % (i + 1) for i in range(len(K.ChopX0))]
    col = bpy.data.collections["RK K2 worktable"]
    for n in cleavers:
        col.objects.unlink(bpy.data.objects[n])       # out of the section model (the blend is not saved)
    out += rk_kit.export("RK K2 worktable", "RK_K2_Worktable", ZONE)
    for i, n in enumerate(cleavers):
        out += alone(n, "RK_K2_ChopperCleaver%d" % (i + 1), (K.ChopX0[i], K.TableY, K.LaneZ))

    open_blend("rk_k2_range_lite.blend")
    col = bpy.data.collections["RK K2 range"]
    boards = ["RK carried board %d" % (i + 1) for i in range(len(K.BoardZ))]
    pans = ["RK pan %d" % (i + 1) for i in range(len(K.PanZ))]
    for n in boards + pans:
        col.objects.unlink(bpy.data.objects[n])
    out += rk_kit.export("RK K2 range", "RK_K2_Range", ZONE)
    for i, n in enumerate(boards):
        out += alone(n, "RK_K2_CarriedBoard%d" % (i + 1), (K.BoardX, K.TableY, K.BoardZ[i]))
    for i, n in enumerate(pans):
        out += alone(n, "RK_K2_Pan%d" % (i + 1), (K.PanX, K.HobY, K.PanZ[i]))

    for blend, col, model in (("rk_k2_props_lite.blend", "RK K2 props (placed)", "RK_K2_Props"),
                              ("rk_k2_east_wall_lite.blend", "RK K2 east wall", "RK_K2_EastWall"),
                              ("rk_k2_floor_lite.blend", "RK K2 floor", "RK_K2_Floor"),
                              ("rk_k2_firewood_lite.blend", "RK K2 firewood", "RK_K2_Firewood")):
        open_blend(blend)
        out += rk_kit.export(col, model, ZONE)
    print("[rk_k2_export] %d files:" % len(out))
    for p in out:
        print("[rk_k2_export]   " + p)


main()
