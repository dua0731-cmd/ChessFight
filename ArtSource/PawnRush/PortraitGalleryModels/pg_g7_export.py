"""G7 portrait rooms and balcony (pg-top, 2026-12-12): the user-confirmed parts of pg_g7_rooms.py out to Unity.

    blender -b --factory-startup --python pg_g7_export.py

Each model is built in the frame of the built object it hangs on (PortraitGalleryDressing.Top.cs), given metre UVs and
written by pg_kit.export to Assets/Resources/PortraitGallery/Models/G7/. Blender (x, y, z) = Unity (x, z, y) of that frame.
k = 2 p + d: partition p (0..4), its west (d 0) or east (d 1) portrait.

  pg_g7_partition_N     on Content: partition N's walnut wall, both faces (partition v4).
  pg_g7_canvas_k        on "PG portrait canvas" k: the shut portrait (hidden with it once judged).
  pg_g7_leaf            on each "PG hidden door leaf" hinge (index 2 k): the door's walnut leaf, gilt frame, iron hinges
                        (door v3); pg_g7_leaf_canvas_k on the same hinge: its painting, the same as canvas k.
  pg_g7_torn_k          on "PG torn canvas" k: the canvas torn through (torn v9), shown only once torn.
  pg_g7_hatches         on Content: the five rooms' trapdoor lids stood open against their rails, the holes' rims (hatch v4).
  pg_g7_balcony_rail    on Content over "PG balcony rail" (rail v2).

Never run while Unity is in Play (Editor.log).
"""
import os
import sys

import bpy
from mathutils import Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k  # noqa: E402

_src = open(os.path.join(HERE, "pg_g7_rooms.py"), encoding="utf-8").read().replace("\nmain()\n", "\n")
G = {"__file__": os.path.join(HERE, "pg_g7_rooms.py"), "__name__": "pg_g7_rooms"}
exec(compile(_src, G["__file__"], "exec"), G)

ZONE = "G7"
SKY = 18.5

# game budgets (triangles, the whole model)
BUDGET = {"partition": 34000, "leaf": 14000, "torn": 16000, "pg_g7_hatches": 30000, "pg_g7_balcony_rail": 34000}


def fresh(name):
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    return col


def tris(obs):
    return sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in obs if o.type == 'MESH')


def finish(col, model, budget=None, frame_name=None, frame_index=0):
    bpy.context.view_layer.update()                     # a location just set is not in matrix_world till then
    obs = [o for o in col.all_objects if o.type == 'MESH']
    for ob in obs:
        if ob.name.startswith("hole") or ob.name.startswith("preview"):
            raise RuntimeError("%s: a helper object left in: %s" % (model, ob.name))
        # the bevels etc. applied first, so the budget counts what goes out
        bpy.context.view_layer.objects.active = ob
        for m in list(ob.modifiers):
            bpy.ops.object.modifier_apply(modifier=m.name)
        # faces a boolean cutter left its own (empty) material on take the object's first slot
        mats = ob.data.materials
        good = [i for i, m in enumerate(mats) if m is not None and m.name in k.SLOTS]
        if good and len(good) < len(mats):
            for poly in ob.data.polygons:
                if poly.material_index not in good:
                    poly.material_index = good[0]
            for i in range(len(mats)):
                if i not in good:
                    mats[i] = mats[good[0]]
        if any(m is not None and m.name not in k.KEEP_UVS for m in ob.data.materials):
            k.surface_uvs(ob)
    have = tris(obs)
    if budget and have > budget:
        ratio = budget / have
        for ob in obs:
            if tris([ob]) < 60:
                continue
            d = ob.modifiers.new("budget", 'DECIMATE')
            d.ratio = ratio
            d.use_collapse_triangulate = True
            bpy.context.view_layer.objects.active = ob
            bpy.ops.object.modifier_apply(modifier=d.name)
    print("[g7] %s: %d -> %d tris" % (model, have, tris(obs)))
    k.export(col.name, model, ZONE, frame_name, frame_index)


def unparent_keep(ob):
    m = ob.matrix_world.copy()
    ob.parent = None
    ob.matrix_world = m


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    n = len(G["PARTITION_Z"])

    for p in range(n):
        col = fresh("partition %d" % (p + 1))
        obs, doors = G["make_partition"](col, p)
        bpy.context.view_layer.update()
        for ob in obs:
            if ob.parent is None:
                ob.matrix_world = Matrix.Translation((0, G["PARTITION_Z"][p], SKY)) @ ob.matrix_world
        finish(col, "pg_g7_partition_%d" % (p + 1), BUDGET["partition"])

    for kk in range(2 * n):
        p, d = divmod(kk, 2)
        col = fresh("canvas %d" % kk)
        G["make_canvas"](col, kk)                       # section coordinates
        finish(col, "pg_g7_canvas_%d" % kk, None, "PG portrait canvas", kk)

        col = fresh("torn %d" % kk)
        tc = G["make_torn"](col, kk)
        doors = (G["DOOR_WEST"][p], G["DOOR_EAST"][p])
        tc.location = (doors[d], G["PARTITION_Z"][p] + 0.06, SKY + 0.02 + G["CANVAS_H"] / 2)
        bpy.context.view_layer.update()
        finish(col, "pg_g7_torn_%d" % kk, BUDGET["torn"], "PG torn canvas", kk)   # the group sits at the section's origin

    # the leaf: one model for every door (in its hinge's frame), its painting apart (one per portrait)
    for kk in range(2 * n):
        col = fresh("leaf %d" % kk)
        obs = G["make_leaf"](col, kk)
        bpy.context.view_layer.update()
        pics = fresh("leaf canvas %d" % kk)
        for ob in list(col.all_objects):
            if ob.type == 'MESH' and [m.name for m in ob.data.materials if m is not None] == ["PG | canvas"]:
                unparent_keep(ob)
                col.objects.unlink(ob)
                pics.objects.link(ob)
        finish(pics, "pg_g7_leaf_canvas_%d" % kk)
        if kk == 0:
            finish(col, "pg_g7_leaf", BUDGET["leaf"])

    col = fresh("hatches")
    for kk in range(n):
        z0 = G["room_z0"](kk) + 0.3
        pose = Matrix.Translation(((G["HATCH_X0"] + G["HATCH_X1"]) / 2, z0 + 0.02, SKY)) @ Matrix.Rotation(1.5707963, 4, 'X')
        for ob in G["make_lid"](col):
            ob.matrix_world = pose @ ob.matrix_world
        G["make_hatch_rim"](col, kk)
    bpy.context.view_layer.update()
    finish(col, "pg_g7_hatches", BUDGET["pg_g7_hatches"])

    col = fresh("rail")
    G["make_balustrade"](col)
    finish(col, "pg_g7_balcony_rail", BUDGET["pg_g7_balcony_rail"])


main()
