"""Z1 (ct-shell) into Unity (R1098, 2026-12-14; the user: "끝나면 보고하고 유니티에 조립해 느려지지 않게" - the lightened
models with their far LOD; PLAN.md 6).

Opens ct_z1_all_lite.blend (ct_lighten.py lite z1) and writes, through ct_kit.export, each Z1 collection to
Assets/Resources/RoyalClockTower/Models/Z1/<model>.fbx and its far half to .../Z1/LOD/<model>_LOD1.fbx. The blend is not
saved. Nothing of Z1 moves, so every model goes out in the section's frame (pivot None: Blender = the builder's
coordinates) and RoyalClockTowerDressing.Z1.cs hangs it on Content. One FBX per group of grey pieces it covers: the
tower's walls (outside, inside), its top (battlements, corner piers, the louvre window's bay, the way out over XII), the
two bell roofs with their spires, kerbs and rails, and the clock yard. Nothing is repeated as the same shape (the two
roofs are mirror images, the four piers one mesh), so no FBX is hung twice:

    blender -b --factory-startup --python ct_z1_export.py
"""
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k   # noqa: E402

# model, collection in ct_z1_all_lite.blend
MODELS = [
    ("ct_z1_walls_outside", "Z1 tower outer walls"),
    ("ct_z1_walls_inside", "Z1 tower inner walls"),
    ("ct_z1_top", "Z1 tower top"),
    ("ct_z1_roofs", "Z1 bell roofs"),
    ("ct_z1_yard", "Z1 clock yard"),
]


def main():
    # -- model ...: export only those (12-19: the inner walls alone, the others left as they were)
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, "ct_z1_all_lite.blend"))
    for model, col_name in MODELS:
        if only and model not in only:
            continue
        assert col_name in bpy.data.collections, col_name
        for path in k.export(col_name, model, "Z1"):
            print("[z1 export]", model, "->", path, flush=True)


if __name__ == "__main__":
    main()
