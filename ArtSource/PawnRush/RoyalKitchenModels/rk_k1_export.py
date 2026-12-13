"""K1 (rk-west) into Unity (R1097, 2026-12-14; the user: "오키 유니티에 넣어" - the lightened models with their far LOD).

Opens rk_k1_all_lite.blend (rk_lighten.py lite k1) and writes, through rk_kit.export, every K1 model to
Assets/Resources/RoyalKitchen/Models/K1/<model>.fbx and its far half to .../K1/LOD/<model>_LOD1.fbx. The blend is not saved.
Static parts go out in the kitchen's frame (pivot None: Blender = the builder's coordinates); a part that rides a device goes
out in that device's frame (its first object's place, which is the builder's pivot - checked when the parts were built) and
RoyalKitchenDressing.K1.cs hangs it on every object of that device:

    blender -b --factory-startup --python rk_k1_export.py
"""
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_kit as k   # noqa: E402

DRESSER = ["RK dresser (tiers, boards, cubby fronts)", "RK plate rack 1", "RK plate rack 2", "RK plate rack 3"]
SCULLERY = (["RK crank stand (wheel, gears, frame, shaft)", "RK drum cradle", "RK sink's end by the worktable"]
            + ["RK stone sink basin %d" % i for i in range(1, 6)] + ["RK tiled screen bay %d" % i for i in range(1, 11)])

# model, objects (or "col:<collection>"), pivot object name (None: the kitchen's frame)
MODELS = [
    ("rk_k1_walls", "col:K1 walls", None),
    ("rk_k1_gallery", "col:K1 gallery", None),
    ("rk_k1_dresser", DRESSER, None),
    ("rk_k1_handful", ["RK rack 1 handful 1 plates"], "RK rack 1 handful 1 plates"),
    ("rk_k1_scullery", SCULLERY, None),
    ("rk_k1_crank_handle", ["RK crank handle"], None),
    ("rk_k1_drum", ["RK pot drum 1"], "RK pot drum 1"),
    ("rk_k1_drum_bands", ["RK pot drum 1 bands"], "RK pot drum 1"),
    ("rk_k1_brush", ["RK scrubbing brush (gap 1)"], "RK scrubbing brush (gap 1)"),
    ("rk_k1_pump", ["RK pump (column, spout, axle)", "RK riser pipe and the pipe up the wall"], None),
    ("rk_k1_pump_handle", ["RK pump handle"], "RK pump handle"),
]


def main():
    bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, "rk_k1_all_lite.blend"))
    for model, objs, pivot in MODELS:
        if isinstance(objs, str):
            col_name = objs[4:]
        else:
            col = bpy.data.collections.new("export " + model)
            bpy.context.scene.collection.children.link(col)
            for name in objs:
                col.objects.link(bpy.data.objects[name])
            col_name = col.name
        p = bpy.data.objects[pivot] if pivot else None
        if p is not None:
            loc, rot, _ = p.matrix_world.decompose()
            assert rot.angle < 1e-6, "%s: a turned pivot" % pivot
        for path in k.export(col_name, model, "K1", pivot=p):
            print("[k1 export]", model, "->", path, flush=True)


if __name__ == "__main__":
    main()
