"""Royal clock tower Z2 (ct-lower, R1098, 12-14) to Unity: the lightened zone (ct_z2_all_lite.blend, ct_lighten.py lite z2)
out as FBX with their far halves, by ct_kit.export (PLAN.md 6; the user: "끝나면 보고하고 유니티에 조립해 느려지지 않게").

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python ct_z2_export.py

Models (Resources/RoyalClockTower/Models/z2/<model>.fbx, LOD/<model>_LOD1.fbx), hung by RoyalClockTowerDressing.Z2Lower.cs:
  - in the section's frame (builder coordinates, on Content): z2_ground_floor, z2_causeways, z2_weight_wall,
    z2_pendulum_suspension, z2_stair, z2_machine_room, z2_oil_store, z2_props;
  - in their device's frame (they ride it):
      z2_pendulum         "Z2 pendulum" + its lens, on "CT pendulum pivot" (TowerPendulum swings it);
      z2_drum_staves      drum 1's staves, on each "CT winding drum N staves" (WindingDrum turns them; the three are one
                          shape);
      z2_drum_core        drum 1's still core, on each "CT winding drum N";
      z2_weight           weight 1, on each "CT weight N" (lifted by WindingDrum);
      z2_crank_handle     handle 1, on each "CT crank handle N" (WindingDrum recolours the grey handle; the Z2 file
                          follows its warning).
Nothing of the scene is saved: the blend stays as lite wrote it.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy   # noqa: E402
import ct_kit as k   # noqa: E402

ZONE = "z2"
BLEND = os.path.join(HERE, "ct_z2_all_lite.blend")

# model -> object names (section frame)
STILL = {
    "z2_ground_floor": ["Z2 ground floor flagstones", "Z2 pit walls", "Z2 sand pit"],
    "z2_causeways": ["Z2 causeway (east)", "Z2 causeway (west)"],
    "z2_weight_wall": ["Z2 weight wall", "Z2 weight channels"],
    "z2_pendulum_suspension": ["Z2 pendulum suspension"],
    "z2_stair": ["Z2 stair flight 1", "Z2 stair flight 2", "Z2 stair flight 3", "Z2 stair landing A",
                 "Z2 stair machine room landing", "Z2 stair drums' south platform"],
    "z2_machine_room": ["Z2 drums' bearings and arbor", "Z2 drums' north platform", "Z2 clock shafts", "Z2 clockmakers' floor",
                        "Z2 clockmakers' rails", "Z2 escapement frame", "Z2 clockwork", "Z2 clockmakers' benches"],
    "z2_oil_store": ["Z2 oil store", "Z2 oiler's ladder 1", "Z2 oiler's ladder 2", "Z2 oil casks", "Z2 loft stair"],
    "z2_props": ["Z2 clockmakers' props", "Z2 oil store props"],
}
# model -> (object names, the object whose frame it is written in)
MOVING = {
    "z2_pendulum": (["Z2 pendulum", "Z2 pendulum lens"], "Z2 pendulum"),
    "z2_drum_staves": (["Z2 winding drum 1 staves"], "Z2 winding drum 1 staves"),
    "z2_drum_core": (["Z2 winding drum 1"], "Z2 winding drum 1"),
    "z2_weight": (["Z2 weight 1"], "Z2 weight 1"),
    "z2_crank_handle": (["Z2 crank handle 1"], "Z2 crank handle 1"),
    # 12-16: the running block - the drum's fall, the clock's fall (WindingDrum stretches and slides them), the sheave,
    # the clock barrel (it turns them) - and the crank with its pinion (WindingDrum turns it)
    "z2_weight_rope": (["Z2 weight 1 rope"], "Z2 weight 1 rope"),
    "z2_weight_clock_rope": (["Z2 weight 1 clock rope"], "Z2 weight 1 clock rope"),
    "z2_weight_sheave": (["Z2 weight 1 sheave"], "Z2 weight 1 sheave"),
    "z2_clock_barrel": (["Z2 clock barrel 1"], "Z2 clock barrel 1"),
    "z2_crank": (["Z2 crank 1"], "Z2 crank 1"),
}


def group(model, names):
    """A scratch collection holding the model's objects (they stay in their own collections too)."""
    col = bpy.data.collections.new("ct export " + model)
    bpy.context.scene.collection.children.link(col)
    for n in names:
        col.objects.link(bpy.data.objects[n])
    return col


def main():
    # -- model ...: export only those (12-20: the stair's slab stones; the other FBX stay as they were)
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    bpy.ops.wm.open_mainfile(filepath=BLEND)
    done = []
    for model, names in STILL.items():
        if only and model not in only:
            continue
        col = group(model, names)
        done += k.export(col.name, model, ZONE)
        bpy.data.collections.remove(col)
    for model, (names, frame) in MOVING.items():
        if only and model not in only:
            continue
        col = group(model, names)
        done += k.export(col.name, model, ZONE, pivot=bpy.data.objects[frame])
        bpy.data.collections.remove(col)
    used = {n for v in STILL.values() for n in v} | {n for v, _ in MOVING.values() for n in v}
    left = [o.name for o in bpy.context.scene.objects if o.type == "MESH" and not o.name.endswith("_LOD1")
            and o.name not in used and not o.name.startswith(("Z2 winding drum 2", "Z2 winding drum 3", "Z2 weight 2",
                                                               "Z2 weight 3", "Z2 crank handle 2", "Z2 crank handle 3",
                                                               "Z2 crank 2", "Z2 crank 3", "Z2 clock barrel 2",
                                                               "Z2 clock barrel 3"))]
    print("[ct_z2 export] %d files; not exported: %s" % (len(done), left or "none"), flush=True)


if __name__ == "__main__":
    main()
