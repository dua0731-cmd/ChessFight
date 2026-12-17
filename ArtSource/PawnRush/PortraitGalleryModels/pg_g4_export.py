"""G4 the picture store (pg-air, 2026-12-12): the user-confirmed parts of pg_g4_rack.py out to Unity.

    blender -b --factory-startup --python pg_g4_export.py

Each model is built in the frame of the built object it hangs on (PortraitGalleryDressing.Air.cs) and written by
pg_kit.export to Assets/Resources/PortraitGallery/Models/G4/. Blender (x, y, z) = Unity (x, z, y) of that frame.

  pg_g4_rack_gate1    on "PG hanging rack (gate 1)" (RackStore's root: the panel's east edge on the store floor 9.75;
                      HangingRack slides it out along x): the riveted mesh panel, the carriage, the yoke and wheels up to
                      its rail, the two pictures on their hooks.
  pg_g4_rack_gate2    on "PG hanging rack (gate 2)": the same rack on the floor 10.15, its straps 0.4 shorter.
  pg_g4_climbing_rack on "PG hanging rack (the climb)" (on the store floor 10.5, against the step's face).
  pg_g4_store         in the section's frame: the passage's west wall (A07 timber round the slots), the slots' iron
                      linings, its east wall round the two doorways, the two end walls, the ceiling, the floor boards
                      (doorstep, ramp, step foot, 14 m landing, the thresholds), the step's face, the three rack rails,
                      the closed rack bay behind the slots, the stored racks in it (their rods down from the bay's
                      ceiling; their frames decimated to 3000 triangles each: seen only through the slots) and the store keeper (pg_people_split's black rook) with his hook pole.

Kept grey on purpose, as G2 keeps its passage's wall blocks: the store's two wall blocks (their slots and doorways are
the holes; their gallery face is the G8 shell's) and the blocks behind the end walls - the wall models' plaster was
built 2 cm in front of their faces. The grey ceiling block, the walking masses and the bay's blocks are covered; the floor
boards ride 5 mm over the grey faces (the hall-side ledges stay grey under the thresholds).

The rack mesh (slot "PG | mesh") keeps its own UVs (turned 45 degrees: the tile draws diamonds); everything else gets
pg_kit's metre UVs. Never run while Unity is in Play (Editor.log).
"""
import math
import os
import sys

import bpy
from mathutils import Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
_src = open(os.path.join(HERE, "pg_g4_rack.py"), encoding="utf-8").read()
assert _src.rstrip().endswith("main()")
_src = _src.rstrip()[:-len("main()")]
R = {"__file__": os.path.join(HERE, "pg_g4_rack.py"), "__name__": "pg_g4_rack"}
exec(compile(_src, R["__file__"], "exec"), R)
k = R["k"]

ZONE = "G4"
PASS = (-14.5, 78.0, 0.0)            # the west wall's, ceiling's, floor's, end walls' and bay's frame: x + 14.5, z - 78
EAST = (-10.5, 78.0, 0.0)            # the east wall's: x + 10.5, z - 78
LIFT = .005                          # the floor boards over the grey walking faces
STORE_X0, BAY_X0, STORE_X1, LOFT_Y = -14.5, -20.0, -10.5, 17.5
GATE_Z, CLIMB_Z = (86.5, 90.5), 94.9
KEEP = tuple(k.KEEP_UVS) + ("PG | mesh",)
ALIAS = {"PG | step backing": "PG | walnut"}
# the stored racks are seen only through the 0.3 m slots: their riveted frames (3万 each, 26 of them) decimated
BUDGET = {"pg_g4_stored_rack_": 3000}


def store_floor(z):                  # PortraitGalleryBuilder.StoreFloor
    return 9.5 + min(1.0, max(0.0, (z - 84.0) / 10.0)) * 1.0


def fresh(name):
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    return col


def base_slot(name):
    if name.startswith("tripo_material") or name.startswith("PG | people"):
        return "PG | people"
    base = name.split(".")[0]
    if base in ALIAS:
        return ALIAS[base]
    if base in k.SLOTS:
        return base
    base = base.split(" (")[0]
    if base in k.SLOTS:
        return base
    raise RuntimeError("no slot for material %s" % name)


def decimate(ob, budget):
    have = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    if have <= budget:
        return
    d = ob.modifiers.new("budget", "DECIMATE")
    d.ratio = budget / have
    d.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier=d.name)


def finish(col, model):
    for ob in col.all_objects:
        if ob.type != "MESH":
            continue
        for key, b in BUDGET.items():
            if ob.name.startswith(key):
                decimate(ob, b)
        for i, m in enumerate(ob.data.materials):
            ob.data.materials[i] = k.slot(base_slot(m.name if m else "PG | plaster"))
        if any(m.name not in KEEP for m in ob.data.materials):
            k.surface_uvs(ob)
    return k.export(col.name, model, ZONE)


def placed(col, build, loc, rot=0.0):
    """Run build(); move what it made (its parentless objects) by loc, turned rot about z first."""
    before = set(col.all_objects)
    out = build()
    M = Matrix.Translation(loc) @ Matrix.Rotation(rot, 4, "Z")
    for o in col.all_objects:
        if o not in before and o.parent is None:
            o.matrix_world = M @ o.matrix_world
    return out


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)

    # the two gate racks, each in its root's frame (gate 1's ceiling 7.75 over its floor, gate 2's 7.35)
    for gate, floor in ((1, 9.75), (2, R["GATE2_FLOOR"])):
        R["CEIL"] = LOFT_Y - floor
        col = fresh("rack gate %d" % gate)
        R["make_rack"](col)
        finish(col, "pg_g4_rack_gate%d" % gate)
    R["CEIL"] = LOFT_Y - 9.75

    col = fresh("climbing rack")
    R["make_rack"](col, climb=True)
    finish(col, "pg_g4_climbing_rack")

    # the store, in the section's frame
    col = fresh("store")
    placed(col, lambda: R["make_west_wall"](col), PASS)
    for z in GATE_Z:
        placed(col, lambda: R["make_slot"](col, "gate"), (STORE_X0, z, store_floor(z)))
    placed(col, lambda: R["make_slot"](col, "climb"), (STORE_X0, CLIMB_Z, 10.5))
    placed(col, lambda: R["make_east_wall"](col), EAST)
    placed(col, lambda: R["make_end_walls"](col), PASS)
    placed(col, lambda: R["make_ceiling"](col), PASS)
    placed(col, lambda: R["make_floor"](col), (PASS[0], PASS[1], LIFT))
    placed(col, lambda: R["make_bay"](col), PASS)
    placed(col, lambda: R["make_step_face"](col), (-12.5, 95.0, 10.5))
    for z in GATE_Z + (CLIMB_Z,):
        placed(col, lambda: R["make_rail"](col), ((BAY_X0 + STORE_X1) / 2, z, LOFT_Y - .15))
    # the stored racks: RackStore's row every 0.7 m (not where a moving rack runs), a, b, c, b, a over and over
    order = ("a", "b", "c", "b", "a")
    n = 0
    z = 81.0 + .6
    while z < 103.0 - .4:
        moving = any(abs(z - g) < .5 for g in GATE_Z + (CLIMB_Z,))
        if not moving:
            v = order[n % len(order)]
            cy = store_floor(z) + 2.0
            placed(col, lambda: R["make_stored_rack"](col, v), (BAY_X0 + 2.6, z, cy))
            rods = placed(col, lambda: R["make_stored_rods"](col), (BAY_X0 + 2.6, z, cy + R["SR_H"] / 2))
            rods.scale = (1, 1, LOFT_Y - (cy + R["SR_H"] / 2))
            n += 1
        z += .7
    print("STORED racks", n)
    # the store keeper (RackStore: BayX0 + 0.4, the bay's floor 9.5, z 88.5, yaw 90: facing east, to the slots)
    man, pole = R["keeper_with_pole"](col)
    man.rotation_mode = "XYZ"
    man.rotation_euler = (0, 0, math.radians(90))
    man.location = (BAY_X0 + .4, 88.5, 9.5)
    finish(col, "pg_g4_store")


main()
