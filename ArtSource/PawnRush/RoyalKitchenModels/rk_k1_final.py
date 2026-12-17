"""Royal kitchen K1 (rk-west, R1097): the zone's hand-over pictures.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python rk_k1_final.py

Run after rk_k1_walls / rk_k1_room_walls / rk_k1_gallery / rk_k1_dresser / rk_k1_scullery / rk_k1_pump (their compare
pictures are copied here). Builds the whole zone in one scene (rk_k1_all.blend), renders it from concept C's side (the
south-east, high) beside concept C's west part, and fills stills/k1/final/ with every part's sheet | model picture.
"""
import os, shutil, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_kit as k   # noqa: E402
import rk_walls as w   # noqa: E402
import bpy   # noqa: E402

OUT = os.path.join(HERE, "stills", "k1")
REF = os.path.join(OUT, "ref")
FIN = os.path.join(OUT, "final")

PARTS = [   # (final name, compare picture made by the part's script)
    ("01_wall_A01_C_final", "room_walls_bay_compare.png"),
    ("02_wall_bay_A01", "walls_bay_compare.png"),
    ("03_wall_brick_arch_A01", "walls_arch_compare.png"),
    ("04_wall_inner_corner_A01", "walls_corner_compare.png"),
    ("05_wall_servants_door_A01", "walls_door_compare.png"),
    ("06_gallery_rail_A02", "gallery_rail_compare.png"),
    ("07_gallery_edge_A02", "gallery_edge_compare.png"),
    ("08_gallery_C", "gallery_concept_compare.png"),
    ("09_dresser_rack_A03", "dresser_rack_compare.png"),
    ("10_dresser_cubby_front_A03", "dresser_cubby_compare.png"),
    ("11_dresser_side_board_A03", "dresser_side_compare.png"),
    ("12_dresser_C", "dresser_concept_compare.png"),
    ("13_drum_A04", "scullery_drum_compare.png"),
    ("14_cradle_A04", "scullery_cradle_compare.png"),
    ("15_crank_A04", "scullery_crank_compare.png"),
    ("16_brush_A04", "scullery_brush_compare.png"),
    ("17_sink_A04", "scullery_sink_compare.png"),
    ("18_scullery_C", "scullery_concept_compare.png"),
    ("19_pump_A05", "pump_pump_compare.png"),
    ("20_riser_pipe_A05", "pump_pipe_compare.png"),
    ("21_pump_C", "pump_concept_compare.png"),
]


def main():
    import rk_k1_room_walls as walls, rk_k1_gallery as gallery, rk_k1_dresser as dresser
    import rk_k1_scullery as scullery, rk_k1_pump as pump
    os.makedirs(FIN, exist_ok=True)
    w.clear_scene()
    walls.build()
    gallery.build()
    dresser.build()
    scullery.build()
    pump.build()
    objs = [o for o in bpy.data.objects if o.type == "MESH"]
    uniq = {o.data.name: o for o in objs}
    print("[k1 all] %d objects, %d unique meshes, %d tris unique, %d tris placed"
          % (len(objs), len(uniq), k.tris(uniq.values()), k.tris(objs)))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rk_k1_all.blend"))
    z = w.render(os.path.join(FIN, "00_zone_from_concept_side.png"), (-30.0, 36.0, 3.0), 112, 30, 42, size=(1600, 1100),
                 lens=35)
    w.compare_n((os.path.join(REF, "C_zone_west.png"), z), os.path.join(FIN, "00_zone_C_final.png"), height=800,
                trim_last=False)
    for name, src in PARTS:
        p = os.path.join(OUT, src)
        if os.path.exists(p):
            shutil.copyfile(p, os.path.join(FIN, name + ".png"))
        else:
            print("[k1 final] missing", src)


if __name__ == "__main__":
    main()
