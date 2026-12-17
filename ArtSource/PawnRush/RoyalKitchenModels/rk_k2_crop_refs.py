"""Royal kitchen K2 (rk-mid, R1097, 2026-12-13): cut each K2 part out of its Codex sheet into stills/k2/ref/<part>.png,
the picture each part's compare still is set against (PLAN.md 3 step 1). The east wall's concept C parts too.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python rk_k2_crop_refs.py

Uses the portrait gallery's cut() (Blender's image API; trim shrinks a rough box to the non-white pixels in it).
Boxes are read off the 1536 x 1024 sheets.
"""
import os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "PortraitGalleryModels"))
import pg_crop_refs as P   # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
P.SHEETS = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalKitchenAssets", "AssetRefs")
P.CONCEPT = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalKitchenConcept")
B = P.B

PARTS = [
    # A05: the worktable's module, the spice shelf and jars, the board, the leek bowl, the cleaver
    ("A05_counter_module", "RK_A05_pump_counter_knife.png", B(400, 425, 780, 645), True),
    ("A05_spice_shelf", "RK_A05_pump_counter_knife.png", B(772, 500, 1010, 620), True),
    ("A05_chopping_board", "RK_A05_pump_counter_knife.png", B(1020, 530, 1188, 620), True),
    ("A05_leek_bowl", "RK_A05_pump_counter_knife.png", B(1188, 515, 1302, 625), True),
    ("A05_cleaver", "RK_A05_pump_counter_knife.png", B(1302, 525, 1534, 625), True),
    # A06: the carried board, the ash trench, the range block, the pan, the stock pot with its lid, the iron rail
    ("A06_carried_board", "RK_A06_boards_trench_burners.png", B(10, 425, 272, 612), True),
    ("A06_ash_trench", "RK_A06_boards_trench_burners.png", B(262, 405, 498, 612), True),
    ("A06_range_block", "RK_A06_boards_trench_burners.png", B(496, 305, 772, 630), True),
    ("A06_pan", "RK_A06_boards_trench_burners.png", B(772, 378, 1022, 625), True),
    ("A06_stock_pot", "RK_A06_boards_trench_burners.png", B(1012, 395, 1300, 635), True),
    ("A06_iron_rail", "RK_A06_boards_trench_burners.png", B(1305, 405, 1530, 618), True),
    # A07: the firewood stair
    ("A07_firewood_stair", "RK_A07_hearth_mantel_roasts.png", B(1255, 395, 1534, 650), True),
    # A02: the flagstone floor with its drain
    ("A02_flagstone_floor", "RK_A02_floor_vault_rails.png", B(278, 505, 518, 648), True),
    # A09: the kitchen props, left to right
    ("A09_ham_rack", "RK_A09_kitchen_props.png", B(25, 390, 208, 640), True),
    ("A09_garlic_herbs", "RK_A09_kitchen_props.png", B(205, 400, 355, 635), True),
    ("A09_flour_sack", "RK_A09_kitchen_props.png", B(348, 410, 502, 648), True),
    ("A09_vegetable_basket", "RK_A09_kitchen_props.png", B(495, 415, 682, 642), True),
    ("A09_bread_basket", "RK_A09_kitchen_props.png", B(680, 410, 862, 642), True),
    ("A09_bucket", "RK_A09_kitchen_props.png", B(866, 445, 1012, 640), True),
    ("A09_copper_rack", "RK_A09_kitchen_props.png", B(1008, 415, 1258, 635), True),
    ("A09_pot_shelf", "RK_A09_kitchen_props.png", B(1258, 425, 1522, 620), True),
    ("A09_all", "RK_A09_kitchen_props.png", B(10, 380, 1530, 660), True),
    # A01: the wall bay and the inner corner (the east wall's module), the brick arch
    ("A01_wall_bay", "RK_A01_cellar_walls_arches.png", B(10, 115, 305, 855), True),
    ("A01_inner_corner", "RK_A01_cellar_walls_arches.png", B(1220, 420, 1530, 855), True),
    ("A01_brick_arch", "RK_A01_cellar_walls_arches.png", B(468, 280, 885, 855), True),
    # concept C: the room's east side (the right of the picture: stone below, brick and arches above, pans hung on it),
    # the far wall's windows and vault springing, the range with its pans and pots, the firewood
    ("C_east_wall", "RK_C_old_cellar.png", B(1300, 0, 1536, 470), False),
    ("C_back_wall_windows", "RK_C_old_cellar.png", B(420, 0, 1000, 240), False),
    ("C_range_pans", "RK_C_old_cellar.png", B(500, 280, 1000, 460), False),
    ("C_trench", "RK_C_old_cellar.png", B(440, 420, 1150, 560), False),
    ("C_worktable", "RK_C_old_cellar.png", B(780, 420, 1536, 760), False),
    ("C_firewood", "RK_C_old_cellar.png", B(660, 220, 830, 340), False),
    ("C_props_right", "RK_C_old_cellar.png", B(1180, 640, 1536, 1024), False),
    ("C_floor", "RK_C_old_cellar.png", B(180, 380, 560, 560), False),
    ("C_whole", "RK_C_old_cellar.png", B(0, 0, 1536, 1024), False),
]


def main():
    cache = {}
    folder = os.path.join(HERE, "stills", "k2", "ref")
    for name, src, box, trim in PARTS:
        dst, size = P.cut(name, src, box, trim, folder, cache)
        print(f"k2  {name:28s} {size[0]:5d} x {size[1]:<5d} {os.path.relpath(dst, HERE)}")


if __name__ == "__main__":
    main()
