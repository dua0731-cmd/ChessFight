"""Z1 (ct-shell): the whole zone in one scene - the tower's walls and top (ct_z1_tower), the bell roofs (ct_z1_roofs),
the clock yard (ct_z1_yard) - in the builder's coordinates, saved as ct_z1_all.blend (the zones are assembled in
Blender later without moving anything), and the finish's stills (PLAN.md 4):

    blender -b --factory-startup --python ct_z1_all.py [-- views ...]
      views: zone (the zone from the south-east, whole and cut open), parts (A01 cell | final), walls (A01 | concept A |
             final), ref (the grey box over the model), close (working close-ups)

stills/z1/final/*.png. Prints the triangles by collection (for RESULTS.md).
"""
import os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k  # noqa: E402
import ct_walls as w  # noqa: E402
import ct_z1_ref as ref  # noqa: E402
import ct_z1_tower as tower  # noqa: E402
import ct_z1_roofs as roofs  # noqa: E402
import ct_z1_yard as yard  # noqa: E402
import bpy  # noqa: E402

FINAL = os.path.join(HERE, "stills", "z1", "final")
REF = os.path.join(HERE, "stills", "z1", "ref")
WORK = os.path.join(HERE, "stills", "z1")


def build():
    w.clear_scene()
    return tower.build() + roofs.build() + yard.build()


def shot(path, target, yaw, pitch, dist, size=(1400, 1000), lens=40, samples=32):
    return w.render(path, target, yaw, pitch, dist, size=size, lens=lens, samples=samples)


def hide(names, on=True):
    for o in bpy.data.objects:
        if any(o.name.startswith(n) for n in names):
            o.hide_render = on


# the parts' views on the final model: (A01 cell, target, yaw, pitch, dist, lens, size, concept crop or None)
PARTS = {
    "wall_bay": ("a01_wall_bay", (16.5, 31.5, 11.0), 90 + 18, 12, 44, 50, (700, 900), "con_right_tower"),
    "corner_pier": ("a01_corner_pier", (17.2, 16.8, 18.0), 35, 10, 34, 50, (500, 900), "con_left_tower"),
    "battlement": ("a01_battlement", (16.6, 20.0, 24.0), 90 + 30, 20, 13, 50, (900, 600), "con_right_tower"),
    "spire": ("a01_spire", (16.8, 37.5, 34.5), 25, 14, 30, 50, (900, 900), "con_roofs"),
    "long_roof": ("a01_long_roof", (9.0, 30.0, 27.0), 200, 30, 36, 40, (900, 800), "con_roofs"),
    "inner_wall": ("a01_inner_wall", (16.0, 31.5, 14.0), 270, 4, 30, 40, (1100, 900), "con_inner_niches"),
    # one open window close: from outside (the east wall's second, seen through to the inside) and from inside
    "window": ("a01_wall_bay", (16.5, 31.5, 13.6), 90 + 24, 6, 17, 50, (800, 900), "con_right_tower"),
    "window_inside": ("a01_wall_bay", (16.0, 31.5, 13.6), 270 - 22, 2, 15, 50, (800, 900), None),
    # the north face: the thick flanks, the dial's recess between them (ct-upper's dial goes in it)
    "north": ("a01_wall_bay", (0.0, 55.0, 12.0), 180 + 30, 10, 62, 40, (1200, 900), "con_right_tower"),
    "door": ("con_ground_arches", (4.0, 17.5, 4.0), 20, 8, 22, 40, (900, 800), None),
    "louvre_bay": ("con_left_tower", (6.0, 17.0, 19.5), 25, 10, 18, 40, (800, 900), None),
    "yard": ("a02_causeway", (0.0, 9.0, 1.0), 20, 35, 48, 35, (1200, 900), None),
}


def parts(only=()):
    for name, (cell, t, yaw, pitch, dist, lens, size, con) in PARTS.items():
        if only and name not in only:
            continue
        png = os.path.join(FINAL, "%s_render.png" % name)
        hidden = []
        if name in ("inner_wall", "window_inside"):   # look from inside at the east wall: hide what stands between
            hidden = ["Z1 tower outer walls", "Z1 west wall", "Z1 bell roof", "Z1 spire"]
            hide(["Z1 west wall inside", "Z1 tower battlements", "Z1 tower corner piers", "Z1 bell"])
        shot(png, t, yaw, pitch, dist, size=size, lens=lens)
        if name in ("inner_wall", "window_inside"):
            hide(["Z1 west wall inside", "Z1 tower battlements", "Z1 tower corner piers", "Z1 bell"], False)
        cell_png = os.path.join(REF, cell + ".png")
        if con:
            w.compare3(cell_png, os.path.join(REF, con + ".png"), png, os.path.join(FINAL, "%s_compare.png" % name))
        else:
            w.compare2(cell_png, png, os.path.join(FINAL, "%s_compare.png" % name))


def zone():
    shot(os.path.join(FINAL, "zone_southeast.png"), (0.0, 30.0, 12.0), 35, 24, 120, size=(1600, 1100))
    hide(["Z1 south wall", "Z1 louvre", "Z1 tower battlements", "Z1 tower corner piers"])
    shot(os.path.join(FINAL, "zone_southeast_cut.png"), (0.0, 34.0, 12.0), 25, 18, 105, size=(1600, 1100))
    hide(["Z1 south wall", "Z1 louvre", "Z1 tower battlements", "Z1 tower corner piers"], False)
    w.compare2(k.CONCEPT, os.path.join(FINAL, "zone_southeast_cut.png"), os.path.join(FINAL, "zone_concept_compare.png"))


def grey():
    ref.build()
    shot(os.path.join(FINAL, "zone_greybox_overlay.png"), (0.0, 30.0, 12.0), 35, 24, 120, size=(1600, 1100))
    for o in list(bpy.data.collections["Z1 ref (grey box)"].objects):
        bpy.data.objects.remove(o, do_unlink=True)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    os.makedirs(FINAL, exist_ok=True)
    objs = build()
    total = 0
    for c in bpy.data.collections:
        if c.name.startswith("Z1 ") and not c.name.startswith("Z1 ref"):
            t = k.tris(list(c.objects))
            total += t
            print("Z1 tris", c.name, t)
            for o in c.objects:
                print("Z1 tris   ", o.name, k.tris([o]))
    print("Z1 tris TOTAL", total)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "ct_z1_all.blend"))
    views = [a for a in args if not a.startswith("part:")]
    only = [a[5:] for a in args if a.startswith("part:")]
    for v in (views or ["zone", "parts", "ref"]):
        if v == "zone":
            zone()
        elif v == "parts":
            parts(only)
        elif v == "ref":
            grey()
