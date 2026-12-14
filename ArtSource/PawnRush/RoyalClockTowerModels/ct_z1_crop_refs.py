"""Z1 (ct-shell) reference crops: A01's cells and concept A's matching parts (PLAN.md 3.1)."""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k  # noqa: E402
import bpy  # noqa: E402

OUT = os.path.join(HERE, "stills", "z1", "ref")
im = bpy.data.images.load(k.sheet("A01"))
print("A01 size", tuple(im.size))
im2 = bpy.data.images.load(k.CONCEPT)
print("concept size", tuple(im2.size))
s = im.size[0] / 1536.0
c = im2.size[0] / 1536.0
A01 = {   # boxes in 1536-wide pixels
    "a01_wall_bay": (20, 215, 250, 720),
    "a01_corner_pier": (268, 200, 405, 720),
    "a01_battlement": (412, 555, 662, 720),
    "a01_spire": (668, 380, 948, 705),
    "a01_long_roof": (972, 465, 1222, 720),
    "a01_inner_wall": (1255, 430, 1515, 720),
}
CON = {
    "con_left_tower": (130, 140, 420, 1000),
    "con_right_tower": (1010, 140, 1240, 980),
    "con_roofs": (330, 0, 1060, 210),
    "con_inner_niches": (400, 340, 1040, 560),
    "con_ground_arches": (40, 740, 560, 1000),
    "con_gate_tower": (1360, 260, 1536, 600),
    "con_south_base": (60, 860, 1260, 1024),
}
for name, (x0, y0, x1, y1) in A01.items():
    k.crop(k.sheet("A01"), (int(x0 * s), int(y0 * s), int(x1 * s), int(y1 * s)), os.path.join(OUT, name + ".png"))
for name, (x0, y0, x1, y1) in CON.items():
    k.crop(k.CONCEPT, (int(x0 * c), int(y0 * c), int(x1 * c), int(min(y1 * c, im2.size[1])) ), os.path.join(OUT, name + ".png"))
k.crop(k.sheet("A02"), (int(980 * s), int(440 * s), int(1230 * s), int(615 * s)), os.path.join(OUT, "a02_causeway.png"))
for t in ("A02", "T1"):
    print(t, k.sheet(t))
