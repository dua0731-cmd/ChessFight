"""Royal clock tower Z2 (ct-lower, R1098): cut the zone's parts out of the Codex sheets and concept A into stills/z2/ref/.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python ct_z2_crop_refs.py

A rough box in the 1536 x 1024 sheet, trimmed to the part's own ink; concept crops keep their box.
"""
import os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k   # noqa: E402
import ct_z2_common as z   # noqa: E402

PARTS = [
    # A02: floors, stair, causeways, pit rims
    ("A02_floor", "A02", (10, 450, 300, 610), True),
    ("A02_stair", "A02", (296, 405, 530, 620), True),
    ("A02_landing", "A02", (555, 435, 775, 615), True),
    ("A02_rail", "A02", (780, 470, 965, 605), True),
    ("A02_causeway", "A02", (980, 445, 1228, 618), True),
    ("A02_rim_straight", "A02", (1226, 495, 1368, 602), True),
    ("A02_rim_corner", "A02", (1368, 480, 1530, 606), True),
    # A03: the pendulum and the weights
    ("A03_pendulum", "A03", (10, 190, 175, 780), True),
    ("A03_lens", "A03", (192, 480, 336, 785), True),
    ("A03_suspension", "A03", (380, 385, 745, 775), True),
    ("A03_weight", "A03", (750, 220, 885, 780), True),
    ("A03_weight_frame", "A03", (910, 255, 1255, 770), True),
    ("A03_weight_slot", "A03", (1260, 465, 1530, 780), True),
    # A04: drums, crank, well, bench
    ("A04_drum", "A04", (10, 390, 305, 660), True),
    ("A04_bearing", "A04", (320, 395, 495, 605), True),
    ("A04_crank_wheel", "A04", (525, 375, 715, 655), True),
    ("A04_crank_shaft", "A04", (715, 450, 965, 585), True),
    ("A04_well", "A04", (965, 395, 1210, 645), True),
    ("A04_bench", "A04", (1210, 380, 1535, 655), True),
    # A05: clockwork gears
    ("A05_centre_wheel", "A05", (5, 290, 345, 710), True),
    ("A05_escapement", "A05", (360, 320, 605, 710), True),
    ("A05_strike_cluster", "A05", (625, 285, 920, 710), True),
    ("A05_striking_wheel", "A05", (925, 285, 1235, 710), True),
    ("A05_spring_barrel", "A05", (1235, 325, 1532, 710), True),
    # A11: clockmaker props
    ("A11_oil_can", "A11", (5, 430, 195, 655), True),
    ("A11_oil_shelf", "A11", (190, 375, 418, 645), True),
    ("A11_toolbox", "A11", (415, 365, 648, 650), True),
    ("A11_gear_pile", "A11", (648, 420, 875, 650), True),
    ("A11_spring", "A11", (880, 460, 1102, 665), True),
    ("A11_key", "A11", (1100, 400, 1265, 665), True),
    ("A11_clock", "A11", (1280, 285, 1536, 650), True),
]

CONCEPT = [
    ("C_ground_floor", (150, 730, 1060, 1000)),
    ("C_pendulum", (520, 560, 840, 910)),
    ("C_pit", (340, 840, 1000, 990)),
    ("C_weights", (900, 730, 1060, 920)),
    ("C_stair", (130, 400, 420, 830)),
    ("C_machine_room", (300, 560, 1060, 750)),
    ("C_drums", (500, 590, 880, 730)),
    ("C_gears", (420, 570, 900, 680)),
    ("C_zone", (120, 380, 1070, 1000)),
]

if __name__ == "__main__":
    os.makedirs(z.REF, exist_ok=True)
    for name, sheet, box, do_trim in PARTS:
        z.crop(sheet, box, name, do_trim)
    for name, box in CONCEPT:
        z.crop(k.CONCEPT, box, name, False)
    print("[ct_z2] cropped", len(PARTS) + len(CONCEPT))
