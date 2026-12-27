"""rm_dump_hunt_path.py - the hunt test's root path (and the miss's, 12-22), 30 a second, for Unity (R1121).

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_dump_hunt_path.py

The hunt clips (AN_Crocodile_Hunt_R / _L) were baked in place: rm_bake_crocodile_clips.py took the test's root point and
yaw out of them. The user chose (12-22) to draw the hunt on the test's own path (the hitbox unchanged), so Unity needs that
path back. This runs the same raw bake and writes, per clip frame, the test's root point (x off the deck's edge, y along
the bridge against the first swim heading, z over the water) and its yaw (degrees, -90 = turned to the deck) to
hunt_path.json and as a C# array to hunt_path_cs.txt (pasted into RoyalMenagerieTimes.cs).
12-22, third pass: the deep bite's two (hunt_deep_path.json, miss_deep_path.json) as well, and for both hunts the jaws'
grip point per frame (gx, gy, gz in the same frame: where the jaws hold the pawn, 0.45 m in front of the hinge) and at the
bite's frame the head's base and the snout (the head bone's two ends) - BridgeCrocodile judges, shows its ring and carries
the caught one by the grip point; RoyalMenagerieValidation checks the model's head against the two ends.
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rm_bake_crocodile_clips as B          # noqa: E402

import bpy                                   # noqa: E402


def main():
    bpy.ops.wm.open_mainfile(filepath=B.S.RIG_BLEND)
    rig = bpy.data.objects["Crocodile rig"]
    B.C.prepare(rig)
    B.bake_hunt_raw(rig)
    B.bake_hunt_raw(rig, miss=True)
    B.bake_hunt_raw(rig, deep=True)
    B.bake_hunt_raw(rig, miss=True, deep=True)
    lines = []
    bite = int(round(B.H.U_DRAG * B.FPS))
    for table, name in ((B.HUNT, "hunt_path"), (B.MISS, "miss_path"), (B.HUNT_DEEP, "hunt_deep_path"),
                        (B.MISS_DEEP, "miss_deep_path")):
        rows = []
        for f in sorted(table):
            r = table[f][1]
            rows.append(dict(f=f, t=round(f / B.FPS, 4), x=round(r["O"].x, 4), y=round(r["O"].y, 4), z=round(r["O"].z, 4),
                             yaw=round(r["psi"], 3), pitch=round(r["theta"], 3), roll=round(r["phi"], 3),
                             gx=round(r["grip"].x, 4), gy=round(r["grip"].y, 4), gz=round(r["grip"].z, 4)))
        with open(os.path.join(HERE, name + ".json"), "w", encoding="utf-8") as fh:
            json.dump(dict(fps=B.FPS, frames=rows), fh, indent=1)
        lines.append("        // %s: x, y, z, yaw per frame (30 a second) - rm_dump_hunt_path.py" % name)
        for r in rows:
            lines.append("        %.4ff, %.4ff, %.4ff, %.3ff," % (r["x"], r["y"], r["z"], r["yaw"]))
        if "miss" not in name:
            lines.append("        // %s: the grip point gx, gy, gz per frame" % name)
            for r in rows:
                lines.append("        %.4ff, %.4ff, %.4ff," % (r["gx"], r["gy"], r["gz"]))
            r = table[bite][1]
            lines.append("        // %s at the bite (frame %d): grip %.4f %.4f %.4f, head base %.4f %.4f %.4f, snout %.4f %.4f %.4f,"
                         " root %.4f %.4f %.4f" % ((name, bite) + tuple(r["grip"]) + tuple(r["P1"]) + tuple(r["P0"]) + tuple(r["O"])))
        print("%s: %d frames, %.2f s" % (name, len(rows), rows[-1]["t"]))
    with open(os.path.join(HERE, "hunt_path_cs.txt"), "w", encoding="utf-8") as fh:
        fh.write("\n".join(lines) + "\n")


main()
