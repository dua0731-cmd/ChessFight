"""Royal kitchen K2 (rk-mid, R1097, 2026-12-13): the whole K2 zone put together for its pictures - the worktable, the
range and the trench, the firewood stair, the floor, the dressing and the east wall (rk_k2_*.blend, built first by
their scripts) - with the neighbours' pieces it meets read in for context only (rk-west's south wall, rk-north's
hearth and cooks; their files are not changed).

    blender -b --factory-startup --python rk_k2_zone.py

Writes stills/k2/final/: the whole zone (and beside concept C), the east wall's three-way (A01 | C | the wall in the
room) and its two corners, and copies each part's "sheet | render" compare there. Saves nothing else.
"""
import os, shutil, sys
import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_k2_common as K   # noqa: E402
import rk_walls as w       # noqa: E402

FINAL = K.FINAL
OURS = ["rk_k2_worktable.blend", "rk_k2_range.blend", "rk_k2_firewood.blend", "rk_k2_floor.blend", "rk_k2_east_wall.blend"]
NEIGHBOURS = {"rk_k1_room_walls.blend": ("RK south wall E",), "rk_k3_hearth.blend": None, "rk_k3_cooks.blend": None}
PARTS = [  # (final name, compare in stills/k2)
    ("01_worktable_module", "worktable_module_compare"), ("02_spice_shelf", "spice_shelf_compare"),
    ("03_chopping_board", "chopping_board_compare"), ("04_leek_bowl", "leek_bowl_compare"), ("05_cleaver", "cleaver_compare"),
    ("06_iron_rail", "iron_rail_compare"), ("07_carried_board", "carried_board_compare"), ("08_ash_trench", "ash_trench_compare"),
    ("09_range_block", "range_block_compare"), ("10_range_vs_concept", "range_vs_concept"), ("11_stock_pot", "stock_pot_compare"),
    ("12_pan", "pan_compare"), ("13_firewood_stair", "firewood_stair_compare"), ("14_flagstone_floor", "flagstone_floor_compare"),
    ("15_floor_vs_concept", "floor_vs_concept"), ("16_ham_rack", "ham_rack_compare"), ("17_garlic_braid", "garlic_braid_compare"),
    ("18_dried_herbs", "dried_herbs_compare"), ("19_flour_sack", "flour_sack_compare"),
    ("20_vegetable_basket", "vegetable_basket_compare"), ("21_bread_basket", "bread_basket_compare"), ("22_bucket", "bucket_compare"),
    ("23_copper_rack", "copper_rack_compare"), ("24_pot_shelf", "pot_shelf_compare"), ("25_barrel_reuse", "barrel_reuse_compare"),
    ("26_crate_reuse", "crate_reuse_compare"),
]


def append(path, names=None, collections=None):
    with bpy.data.libraries.load(path, link=False) as (src, dst):
        if collections:
            dst.collections = [c for c in src.collections if c in collections]
        else:
            dst.objects = [o for o in src.objects if names is None or any(o.startswith(n) for n in names)]
    col = K.coll(os.path.splitext(os.path.basename(path))[0])
    if collections:
        for c in dst.collections:
            if c is not None:
                col.children.link(c)
    else:
        for o in dst.objects:
            if o is not None:
                col.objects.link(o)
    return col


def unify_materials():
    """One material per slot: the appended files' "RK | oak.001" copies folded into "RK | oak"."""
    for ob in bpy.data.objects:
        for s in ob.material_slots:
            m = s.material
            if m and "." in m.name and m.name.startswith("RK | "):
                base = m.name.rsplit(".", 1)[0]
                b = bpy.data.materials.get(base)
                if b is None:
                    m.name = base
                else:
                    s.material = b


def main():
    K.reset()
    for f in OURS:
        append(os.path.join(HERE, f))
    append(os.path.join(HERE, "rk_k2_props.blend"), collections=["RK K2 props (placed)"])
    for f, names in NEIGHBOURS.items():
        p = os.path.join(HERE, f)
        if os.path.exists(p):
            append(p, names=names)
    unify_materials()
    K.preview()
    os.makedirs(FINAL, exist_ok=True)
    S = K.STILLS
    whole = K.render(os.path.join(FINAL, "00_zone_whole.png"), (12.0, 62.0, 4.0), -18, 30, 150, lens=32, w=1800, h=1100,
                     samples=64)
    K.compare("C_whole", whole, os.path.join(FINAL, "00_zone_vs_concept.png"))
    K.render(os.path.join(FINAL, "00_zone_from_east_wall.png"), (30.0, 66.0, 6.0), 62, 22, 85, lens=32, w=1600, h=1000)
    # the east wall in the room: a bay with the pot shelf, A01 | C | it
    bay = K.render(os.path.join(S, "east_wall_room_bay.png"), (52.0, 38.9, 12.0), -90, 4, 40, lens=40, w=700, h=1000)
    w.compare3(os.path.join(K.REF, "A01_wall_bay.png"), os.path.join(K.REF, "C_east_wall.png"), bay,
               os.path.join(FINAL, "27_east_wall_three_way.png"))
    se = K.render(os.path.join(S, "east_wall_se_room.png"), (51.0, 1.0, 12.0), -135, 6, 46, lens=40, w=800, h=1000)
    w.compare3(os.path.join(K.REF, "A01_inner_corner.png"), os.path.join(K.REF, "C_east_wall.png"), se,
               os.path.join(FINAL, "28_east_wall_se_corner.png"))
    ne = K.render(os.path.join(S, "east_wall_ne_room.png"), (51.0, 104.0, 16.0), -45, 6, 50, lens=40, w=800, h=1000)
    w.compare3(os.path.join(K.REF, "A01_inner_corner.png"), os.path.join(K.REF, "C_east_wall.png"), ne,
               os.path.join(FINAL, "29_east_wall_ne_corner.png"))
    for name, src in PARTS:
        p = os.path.join(S, src + ".png")
        if os.path.exists(p):
            shutil.copyfile(p, os.path.join(FINAL, name + ".png"))
        else:
            print("[k2 zone] missing", src)


if __name__ == "__main__":
    main()
