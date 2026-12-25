# R1178: lighter copies of models the sections already have, for the courts: a statue of eighty thousand triangles that
# stands in a niche needs eight. One FBX with a <name>_LOD0 / _LOD1 pair a thing, its foot on the origin.
import math
import os
import re

import court_kit as K


def lighten(rel, donor, picks, sharp=40.):
    """picks: {name: dict(nodes=(beginnings of the donor's node names), pivot=(x, y, z) of the donor (Blender's axes: z up)
    that becomes the origin, scale=, keep=(triangles near, far), slots={donor slot: new slot}, drop=(slots whose faces go))}"""
    import bpy
    import bmesh            # is there only once bpy is
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(K.ROOT, donor))
    source = [o for o in bpy.data.objects if o.type == "MESH"]
    made, count = [], {}
    for name, pick in picks.items():
        parts = [o for o in source if o.name.startswith(tuple(pick["nodes"])) and not o.name.startswith(tuple(pick.get("not", ("\0",))))]
        if not parts:
            raise SystemExit("no node of %s begins with %s" % (donor, pick["nodes"]))
        for level, keep in enumerate(pick["keep"]):
            copies = []
            for o in parts:
                c = o.copy()
                c.data = o.data.copy()
                bpy.context.scene.collection.objects.link(c)
                c.data.transform(c.matrix_world)
                c.parent = None
                c.matrix_world.identity()
                copies.append(c)
            bpy.ops.object.select_all(action="DESELECT")
            for c in copies:
                c.select_set(True)
            bpy.context.view_layer.objects.active = copies[0]
            if len(copies) > 1:
                bpy.ops.object.join()
            ob = bpy.context.view_layer.objects.active
            me = ob.data
            x, y, z = pick["pivot"]
            s = pick.get("scale", 1.)
            me.transform(__import__("mathutils").Matrix.Scale(s, 4) @ __import__("mathutils").Matrix.Translation((-x, -y, -z)))
            gone = [i for i, slot in enumerate(me.materials) if re.sub(r"\.\d+$", "", slot.name) in pick.get("drop", ())]
            if gone:
                b = bmesh.new()
                b.from_mesh(me)
                bmesh.ops.delete(b, geom=[f for f in b.faces if f.material_index in gone], context="FACES")
                b.to_mesh(me)
                b.free()
            tris = sum(len(p.vertices) - 2 for p in me.polygons)
            if tris > keep:
                m = ob.modifiers.new("Lighter", "DECIMATE")
                m.ratio = keep / tris
                bpy.ops.object.modifier_apply(modifier=m.name)
                me = ob.data
            if me.has_custom_normals:
                bpy.ops.mesh.customdata_custom_splitnormals_clear()
            me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
            me.set_sharp_from_angle(angle=math.radians(sharp))
            slots = pick.get("slots", {})
            for i, slot in enumerate(me.materials):
                old = re.sub(r"\.\d+$", "", slot.name)
                new = slots.get(old, old)
                me.materials[i] = bpy.data.materials.get(new) or bpy.data.materials.new(new)
            ob.name = "%s_LOD%d" % (name, level)
            me.name = ob.name
            made.append(ob)
            count[ob.name] = sum(len(p.vertices) - 2 for p in me.polygons)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in made:
        ob.select_set(True)
    K.folder(os.path.dirname(rel))
    path = os.path.join(K.ROOT, rel)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
                             bake_anim=False, use_mesh_modifiers=False, mesh_smooth_type="FACE", add_leaf_bones=False, path_mode="AUTO", embed_textures=False)
    if not os.path.exists(path + ".meta"):
        lines = open(K.FBX_META, encoding="utf-8").read().split("\n")
        lines[1] = "guid: " + K.guid(rel)
        K.write(rel + ".meta", "\n".join(lines))
    print("%s  %.1f MB  %s" % (rel, os.path.getsize(path) / 1e6, "  ".join("%s %d tris" % i for i in count.items())))


def wicks(donor, node, slot):
    """Where the candles of a model end: the tops of what is drawn in `slot`, in its hung frame (x, y up, z)."""
    import bpy
    import numpy as np
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(K.ROOT, donor))
    ob = bpy.data.objects[node]
    me = ob.data
    v = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", v)
    M = np.array(ob.matrix_world)
    v = v.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]
    mine = [i for i, m in enumerate(me.materials) if slot in m.name]
    v = v[sorted({k for p in me.polygons if p.material_index in mine for k in p.vertices})]
    tops = []
    for p in v[np.argsort(-v[:, 2])]:
        if all(math.hypot(p[0] - q[0], p[1] - q[1]) > .12 for q in tops):
            tops.append(p)
    return [(float(p[0]), float(p[2]), float(p[1])) for p in tops]


HALL = {"Statue_Marble": "PR_StatueMarble"}

if __name__ == "__main__":
    # the king and the queen of the grand stair, without their plinths, for the niches of the hall over it
    lighten("%s/C21_StairHall/C21_Statues.fbx" % K.OUT, "Assets/Resources/PawnRushGrandStairHall/StairStatuesV36.fbx", {
        "King": dict(nodes=("StairStatue_King",), drop=("Plinth_Marble", "Palace_Gold"), pivot=(15.2, 22.15, 4.1), scale=.5, keep=(9000, 2600), slots=HALL),
        "Queen": dict(nodes=("StairStatue_Queen",), drop=("Plinth_Marble", "Palace_Gold"), pivot=(-15.4, 22.15, 4.3), scale=.5, keep=(9000, 2600), slots=HALL),
    })
    # the gilt frame of the gallery's long walls, for the pictures of the hall behind it
    lighten("%s/C26_Gallery/C26_Frame.fbx" % K.OUT, "Assets/Resources/PortraitGallery/Models/G8/pg_g8_salon.fbx", {
        "Frame": dict(nodes=("PG salon frame 16",), pivot=(9.9, 152., 6.), keep=(3400, 900)),
    })
