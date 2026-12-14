"""G6 skylight louvers (pg-top, 2026-12-11): the user-confirmed parts of pg_g6_louvers.py out to Unity.

    blender -b --factory-startup --python pg_g6_export.py

Each model is built in the frame of the built object it hangs on (PortraitGalleryDressing.Top.cs), given metre UVs and
written by pg_kit.export to Assets/Resources/PortraitGallery/Models/G6/. Blender (x, y, z) = Unity (x, z, y) of that frame.

  pg_g6_louver_slat     on each "PG louver N" hinge. The dressing lowers each hinge 6 cm (picture only: Louvers sets
                        only its rotation) so the slat turns on its pins; the slat's pins are this model's origin.
  pg_g6_louver_rails    on "PG skylight walk": both iron rails, centres at x +-2.13 (the stringers' +-2.06 moved out).
  pg_g6_louver_crank    on Content at (12.9, 18.5, 129.6): 30 cm west of the graybox crank, so the handwheel's grip
                        comes to the servant's hands (no collider either way).
  pg_g6_doorstep_E / _W on Content over "PG skylight doorstep E / W ledge" (8.8 .. 10.5 / -10 .. -8.8, top 18.5).
  pg_g6_landing_rail    on Content over "PG west landing rail": the user's Tripo A11e, one course (0.51 m tall).
  pg_g6_crank_servant   on "PG servant at the louvers' crank": the white knight worker painted black.

Never run while Unity is in Play (Editor.log).
"""
import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k  # noqa: E402
import pg_top_lighten  # noqa: E402  (12-13: pg-top's lightening, pg_top_lighten.LIGHT, applied at k.export)
pg_top_lighten.install(k)

_src = open(os.path.join(HERE, "pg_g6_louvers.py"), encoding="utf-8").read().replace("\nmain()\n", "\n")
G = {"__file__": os.path.join(HERE, "pg_g6_louvers.py"), "__name__": "pg_g6_louvers"}
exec(compile(_src, G["__file__"], "exec"), G)

ZONE = "G6"
CRANK_AT = (12.9, 129.6, 18.5)          # Blender section coordinates


def fresh(name):
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    return col


def to_slot(ob, old, new):
    """Faces of material `old` (by name start) drawn with slot `new`."""
    m = bpy.data.materials.get(new) or bpy.data.materials.new(new)
    for i, s in enumerate(ob.data.materials):
        if s is not None and s.name.startswith(old):
            ob.data.materials[i] = m


# game budgets (triangles): the slat repeats 21 times and turns in the middle of the hall's view - kept light
BUDGET = {"pg_g6_louver_slat": 2400, "pg_g6_louver_rails": 22000, "pg_g6_louver_crank": 12000,
          "pg_g6_doorstep_E": 4000, "pg_g6_doorstep_W": 4000}


def finish(col, model):
    for ob in col.all_objects:
        if ob.type == 'MESH':
            if any(m is not None and m.name not in k.KEEP_UVS for m in ob.data.materials):
                k.surface_uvs(ob)
            have = sum(len(p.vertices) - 2 for p in ob.data.polygons)
            if model in BUDGET and have > BUDGET[model]:
                d = ob.modifiers.new("budget", 'DECIMATE')
                d.ratio = BUDGET[model] / have
                d.use_collapse_triangulate = True
                bpy.context.view_layer.objects.active = ob
                bpy.ops.object.modifier_apply(modifier=d.name)
    k.export(col.name, model, ZONE)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)

    col = fresh("slat")
    ob = G["make_slat"](col)
    ob.data.transform(__import__("mathutils").Matrix.Translation((0, 0, G["PIVOT_DROP"])))   # pins on the origin
    finish(col, "pg_g6_louver_slat")

    col = fresh("rails")
    G["join"]([G["make_rail"](col, 21, 1), G["make_rail"](col, 21, -1)], "pg_g6_louver_rails")
    finish(col, "pg_g6_louver_rails")

    col = fresh("crank")
    ob = G["make_crank"](col)
    ob.location = CRANK_AT
    finish(col, "pg_g6_louver_crank")

    for side, out, at, yaw in (("E", 1.7, (10.5, 128.0, 18.5), 90), ("W", 1.2, (-10.0, 134.0, 18.5), -90)):
        col = fresh("step " + side)
        ob = G["make_doorstep"](col, out, 4.0, "pg_g6_doorstep_" + side)
        ob.rotation_euler = (0, 0, math.radians(yaw))     # its +Y (out into the hall) to -x (E) / +x (W)
        ob.location = at
        finish(col, "pg_g6_doorstep_" + side)

    col = fresh("landing rail")
    ob = G["stone_rail_tripo"](col, 1)[0]
    to_slot(ob, "tripo_material", "PG | stone")
    # the model's frame: +Y to the hall, X along the rail -> Unity +x to the hall, the rail along z
    ob.matrix_world = __import__("mathutils").Matrix.Translation((-10.0, 137.05, 18.5)) @ \
        __import__("mathutils").Matrix.Rotation(math.radians(-90), 4, 'Z') @ ob.matrix_world
    finish(col, "pg_g6_landing_rail")

    col = fresh("servant")
    ob = G["make_servant"](col)
    ob.rotation_euler = (0, 0, math.pi)                   # he faced -Y; the host's forward (Unity +z) is Blender +Y
    slot = "PG | people_dark" if "PG | people_dark" in k.SLOTS else "PG | people"
    ob.data.materials[0] = bpy.data.materials.get(slot) or bpy.data.materials.new(slot)
    finish(col, "pg_g6_crank_servant")


main()
