"""Royal kitchen K1 (rk-west, R1097): cut the west zone's parts out of the Codex sheets and concept C into stills/k1/ref/.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python rk_k1_crop_refs.py

pg_crop_refs.cut (the portrait gallery's): a rough box in the 1536 x 1024 sheet, trimmed to the part's own ink when trim is
True; concept crops keep their box.
"""
import os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "PortraitGalleryModels"))
import pg_crop_refs as pc   # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
pc.SHEETS = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalKitchenAssets", "AssetRefs")
pc.CONCEPT = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalKitchenConcept")
B = pc.B
A01, A02, A03, A04, A05 = ("RK_A01_cellar_walls_arches.png", "RK_A02_floor_vault_rails.png",
                           "RK_A03_dresser_plate_racks.png", "RK_A04_steamer_drums_sink.png",
                           "RK_A05_pump_counter_knife.png")
CC = "RK_C_old_cellar.png"

PARTS = [
    # A01: the wall pieces (rk_walls.py)
    ("A01_wall_bay", A01, B(12, 145, 302, 852), True),
    ("A01_column", A01, B(312, 230, 478, 852), True),
    ("A01_brick_arch", A01, B(470, 340, 882, 852), True),
    ("A01_exit_arch", A01, B(884, 420, 1218, 852), True),
    ("A01_inner_corner", A01, B(1222, 420, 1528, 852), True),
    # concept C: the walls it shows (the north wall over the hearth, the east wall's arch, the vault's springing)
    ("C_wall_north", CC, B(150, 0, 790, 250), False),
    ("C_wall_north_window", CC, B(500, 0, 650, 130), False),
    ("C_wall_east", CC, B(1180, 0, 1536, 260), False),
    ("C_walls_band", CC, B(0, 0, 1536, 420), False),
    ("C_column_left", CC, B(0, 20, 190, 420), False),
    # A02: the gallery's rail and front edge, the stone stair
    ("A02_rail", A02, B(518, 418, 772, 632), True),
    ("A02_gallery_edge", A02, B(782, 440, 1078, 628), True),
    ("A02_stone_stair", A02, B(1052, 418, 1312, 628), True),
    ("A02_floor_drain", A02, B(278, 505, 518, 628), True),
    ("C_gallery", CC, B(0, 280, 370, 620), False),
    # A03: the plate dresser
    ("A03_dresser_tier", A03, B(8, 378, 368, 668), True),
    ("A03_side_board", A03, B(388, 383, 528, 652), True),
    ("A03_cubby_front", A03, B(546, 388, 918, 652), True),
    ("A03_plate", A03, B(928, 478, 1072, 658), True),
    ("A03_wet_handful", A03, B(1078, 452, 1322, 662), True),
    ("A03_plate_lying", A03, B(1338, 555, 1532, 645), True),
    ("C_dresser", CC, B(0, 460, 320, 1000), False),
    # A04: the scullery
    ("A04_drum", A04, B(2, 315, 482, 765), True),
    ("A04_cradle", A04, B(418, 530, 812, 722), True),
    ("A04_crank", A04, B(778, 415, 1052, 792), True),
    ("A04_brush", A04, B(980, 222, 1188, 802), True),
    ("A04_sink", A04, B(1178, 428, 1536, 792), True),
    ("C_drums", CC, B(320, 500, 1010, 990), False),
    ("C_sink", CC, B(930, 600, 1210, 940), False),
    # A05: the pump and its pipes
    ("A05_pump", A05, B(8, 340, 268, 642), True),
    ("A05_pipe", A05, B(252, 388, 322, 642), True),
    ("A05_elbow", A05, B(322, 515, 408, 612), True),
    ("C_pump", CC, B(920, 530, 1120, 760), False),
    # the whole zone as concept C shows it
    ("C_zone_west", CC, B(0, 250, 1100, 1024), False),
]


def main():
    folder = os.path.join(HERE, "stills", "k1", "ref")
    cache = {}
    for name, src, box, trim in PARTS:
        dst, size = pc.cut(name, src, box, trim, folder, cache)
        print(f"k1  {name:24s} {size[0]:5d} x {size[1]:<5d} {os.path.relpath(dst, HERE)}")


if __name__ == "__main__":
    main()
