"""K3: cut this zone's sheet cells and concept C's parts into stills/k3/ref/ (PLAN.md 3 step 1).

    blender -b --factory-startup --python rk_k3_crops.py
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rk_k3_common as k3   # noqa: E402
k = k3.k

CELLS = {   # name: (sheet or "C", (x0, y0, x1, y1) in the 1536 x 1024 picture)
    "hearth": ("A07", (12, 398, 348, 645)),
    "spit_rack": ("A07", (362, 478, 622, 628)),
    "roast": ("A07", (628, 512, 848, 612)),
    "roast_flipped": ("A07", (852, 482, 1064, 620)),
    "spit_crank": ("A07", (1082, 402, 1252, 622)),
    "pot": ("A08", (18, 510, 188, 648)),
    "pot_stair": ("A08", (198, 340, 484, 648)),
    "serving_counter": ("A08", (468, 450, 798, 648)),
    "serving_lift": ("A08", (802, 292, 1052, 650)),
    "serving_rail": ("A08", (1060, 415, 1308, 640)),
    "cloche": ("A08", (1318, 485, 1520, 635)),
    "wall_bay": ("A01", (12, 122, 302, 850)),
    "column": ("A01", (312, 232, 478, 850)),
    "brick_arch": ("A01", (468, 370, 882, 850)),
    "exit_arch": ("A01", (882, 425, 1218, 850)),
    "corner": ("A01", (1222, 422, 1528, 850)),
    "vault": ("A02", (0, 405, 278, 648)),
    "plaster_wall": ("A02", (1312, 392, 1528, 645)),
    "serve_ledge": ("A02", (776, 440, 1054, 648)),
    "cooks": ("A10", (30, 225, 1510, 800)),
    "cook_rook_plates": ("A10", (38, 265, 258, 795)),
    "cook_knight_brush": ("A10", (262, 265, 482, 795)),
    "cook_rook_lift": ("A10", (482, 255, 712, 795)),
    "cook_bishop_cleaver": ("A10", (732, 280, 982, 795)),
    "cook_queen_ladle": ("A10", (996, 250, 1272, 795)),
    "cook_king_poker": ("A10", (1272, 225, 1505, 812)),
    # concept C (RK_C_old_cellar): the same parts as they stand in the kitchen
    "C_hearth": ("C", (240, 120, 690, 410)),
    "C_columns_vault": ("C", (0, 0, 1000, 250)),
    "C_column": ("C", (10, 20, 180, 420)),
    "C_north_wall": ("C", (240, 0, 700, 160)),
    "C_pot_stair_serving": ("C", (1130, 140, 1536, 440)),
    "C_exit": ("C", (1340, 0, 1536, 230)),
    "C_cooks": ("C", (380, 230, 1480, 650)),
    "C_spits": ("C", (270, 270, 620, 370)),
}

for name, (sheet, box) in CELLS.items():
    src = k.CONCEPT if sheet == "C" else k.sheet(sheet)
    k3.crop(src, box, os.path.join(k3.REF, name + ".png"))
    print("[k3 crops]", name)
