"""Royal clock tower Z2 (ct-lower, R1098): every Z2 part in one scene, in builder coordinates (ct_kit.at), each in its
own "Z2 ..." collection, so ct-shell's and ct-upper's zones assemble with it without moving. PLAN 4's finish:

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python ct_z2_final.py

Writes ct_z2_all.blend and stills/z2/final/: the whole zone from the south-east, high, beside concept A's part
(zone_compare), the architecture three ways (A01's wall bay | concept A | the store and the pit walls), the ground floor
and the machine room in place, and each part's latest sheet | model still copied in (part_*.png).
"""
import os, shutil, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k   # noqa: E402
import ct_z2_common as z   # noqa: E402
import ct_z2_ground as ground   # noqa: E402
import ct_z2_pendulum as pendulum   # noqa: E402
import ct_z2_stair as stair   # noqa: E402
import ct_z2_machine as machine   # noqa: E402
import ct_z2_oilstore as oilstore   # noqa: E402
import ct_z2_props as props   # noqa: E402
from mathutils import Vector   # noqa: E402

FINAL = os.path.join(z.OUT, "final")
PARTS = ["ground_rim_straight", "ground_rim_corner", "ground_causeway", "ground_weight_slot", "ground_weight_frame",
         "pendulum_pendulum", "pendulum_suspension", "pendulum_lens", "pendulum_weight",
         "stair_stair", "stair_landing", "stair_rail", "stair_floor",
         "machine_drum", "machine_bearing", "machine_crank_wheel", "machine_crank_shaft", "machine_well", "machine_bench",
         "gears_centre_wheel", "gears_escapement", "gears_strike_cluster", "gears_striking_wheel", "gears_spring_barrel",
         "props_oil_can", "props_oil_shelf", "props_toolbox", "props_gear_pile", "props_spring", "props_key",
         "props_clock", "oilstore_loft_stair"]


def build_all():
    z.clear_scene()
    objs = []
    objs += ground.build()
    objs += pendulum.build()
    objs += stair.build()
    objs += machine.build()
    objs += oilstore.build()
    objs += props.place(z.collection("props"))
    return objs


def stills():
    os.makedirs(FINAL, exist_ok=True)
    k.preview_materials()
    out = lambda n: os.path.join(FINAL, n + ".png")
    # concept A is a section seen from the south with the near wall taken away: the same here (the walls are ct-shell's)
    z.still(out("zone_south"), Vector((0, 36, 8)), 0, 6, 70, size=(1600, 1000), lens=35)
    z.compare(os.path.join(z.REF, "C_zone.png"), out("zone_south"), out("zone_compare"))
    z.still(out("zone_se"), Vector((0, 36, 8)), 30, 14, 72, size=(1600, 1000), lens=35)
    # the floors one at a time, the floors over them left out (as the concept's section shows them)
    z.only("ground floor", "pendulum")
    z.still(out("ground_floor"), Vector((0, 36, 0)), 40, 30, 46, size=(1600, 900), lens=35)
    z.compare(os.path.join(z.REF, "C_ground_floor.png"), out("ground_floor"), out("ground_floor_compare"))
    z.only("machine room", "pendulum", "props")
    # the concept shows the drums side on: from the west here (the drums run north - south)
    z.still(out("machine_room"), Vector((2, 36, 9)), -90, 18, 40, size=(1600, 900), lens=35)
    z.compare(os.path.join(z.REF, "C_machine_room.png"), out("machine_room"), out("machine_room_compare"))
    z.only("oil store")
    z.still(out("architecture"), Vector((-12, 47, 6)), 35, 12, 34, size=(1100, 1100), lens=35)
    z.show_all()
    z.compare_n([os.path.join(HERE, "stills", "z1", "ref", "a01_wall_bay.png"), os.path.join(z.REF, "C_ground_floor.png"),
                 z.trim(out("architecture"))], out("architecture_compare"))
    for p in PARTS:
        src = os.path.join(z.OUT, p + "_compare.png")
        if os.path.exists(src):
            shutil.copyfile(src, out("part_" + p))


if __name__ == "__main__" and "--stills" in sys.argv:     # re-shoot from the saved scene
    import bpy
    bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, "ct_z2_all.blend"))
    stills()
elif __name__ == "__main__":
    objs = build_all()
    for o in objs:
        print("   ", o.name, k.tris([o]))
    z.report(objs, "Z2 all")
    stills()
    z.save("ct_z2_all.blend")
