"""Z3 references (R1098, ct-upper): the cells of sheets A06 - A09 (and A01 / A02 cells the zone's parts follow) and the
parts of concept A, cut into stills/z3/ref/.

    blender -b --factory-startup --python ct_z3_crops.py
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ct_z3_common as z3   # noqa: E402
import ct_kit as k          # noqa: E402

CELLS = {
    # A06: great bell, bell frame, frame beam, iron-capped beam, louvres open, louvres shut
    "A06": {"great_bell": (15, 330, 272, 630), "bell_frame": (288, 360, 566, 618), "frame_beam": (578, 425, 806, 622),
            "capped_beam": (804, 425, 1028, 622), "louvre_open": (1048, 338, 1282, 628), "louvre_shut": (1300, 338, 1532, 628)},
    # A07: chime bell, lever, struck lever, catches, rope beam, net frame
    "A07": {"chime_bell": (18, 432, 164, 604), "lever": (178, 468, 470, 562), "lever_struck": (470, 410, 716, 612),
            "catches": (742, 466, 904, 604), "rope_beam": (910, 470, 1200, 562), "net_frame": (1214, 424, 1516, 604)},
    # A08: dial, numeral ledge, minute hand, spade, hour hand, surround wall
    "A08": {"dial": (24, 292, 402, 712), "ledge": (414, 394, 676, 702), "minute_hand": (712, 254, 790, 712),
            "spade": (842, 544, 962, 712), "hour_hand": (1008, 368, 1112, 712), "dial_wall": (1152, 298, 1516, 706)},
    # A09: bridge span, pier, gate tower, porch, exit gate
    "A09": {"bridge_span": (24, 418, 412, 668), "pier": (430, 372, 628, 698), "gate_tower": (644, 170, 878, 702),
            "porch": (880, 394, 1178, 702), "exit_gate": (1188, 302, 1512, 702)},
    # A02: the wood floor and the rail the top's walks follow (ct-lower's sheet, read only)
    "A02": {"wood_floor": (16, 434, 296, 600), "rail": (788, 480, 958, 600)},
    # A01: wall bay, battlement (the gate tower's and the surround's stone)
    "A01": {"wall_bay": (26, 222, 244, 712), "battlement": (418, 562, 656, 712)},
}
CONCEPT = {
    "c_bell_loft": (395, 330, 1040, 560), "c_hammers": (420, 210, 1000, 345), "c_louvre": (205, 235, 330, 345),
    "c_dial": (1025, 250, 1235, 630), "c_bridge": (1180, 260, 1536, 880), "c_gate_tower": (1360, 255, 1530, 600),
    "c_top": (330, 120, 1060, 360), "c_zone": (330, 100, 1536, 900),
}

if __name__ == "__main__":
    for sheet, cells in CELLS.items():
        for name, box in cells.items():
            z3.crop(k.sheet(sheet), box, z3.ref(name))
    for name, box in CONCEPT.items():
        z3.crop(k.CONCEPT, box, z3.ref(name))
    print("[ct_z3_crops] done", sum(len(c) for c in CELLS.values()) + len(CONCEPT))
