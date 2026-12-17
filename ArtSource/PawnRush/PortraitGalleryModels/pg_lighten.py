"""Portrait gallery lightening (12-13, pg-shell; the user: "하면서 모양이 바뀌지 않는 선에서 경량화 작업도 같이 하고
전이랑 후사진 비교해서 거기까지 경량화 작업도 실시해").

lighten(collection, angle) runs just before a part script's k.export: every mesh in the collection gets its modifiers
applied, then faces lying in one plane (within `angle` degrees) are merged - never across a material, a UV seam or a
UV break, a sharp-marked or a seam edge - so the silhouette, the rounded edges, the UVs (canvas, people, metre tiles)
and the slot names stay as they were; k.export triangulates the merged faces. Object names, origins and transforms are
untouched (the moving parts are found by name).

Each part script keeps its own angle next to its k.export call (picked by comparing stills before and after: the last
step before a difference shows). The environment variable PG_LIGHT overrides it for trying values.
"""
import math
import os

import bmesh
import bpy


def angle_for(default):
    v = os.environ.get("PG_LIGHT")
    return float(v) if v not in (None, "") else default


def lighten(collection, angle):
    col = bpy.data.collections[collection] if isinstance(collection, str) else collection
    angle = angle_for(angle)
    meshes = [o for o in col.all_objects if o.type == 'MESH']
    before = after = 0
    for ob in meshes:
        if ob.data.users > 1:
            ob.data = ob.data.copy()
        bpy.context.view_layer.objects.active = ob
        for m in list(ob.modifiers):
            if m.type == 'TRIANGULATE':
                continue
            bpy.ops.object.modifier_apply(modifier=m.name)
        custom = ob.data.has_custom_normals
        keep = None
        if custom:                       # a copy of the shading to carry back after the merge (bmesh drops it)
            keep = bpy.data.objects.new(ob.name + " normals", ob.data.copy())
            keep.matrix_world = ob.matrix_world
            bpy.context.scene.collection.objects.link(keep)
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        before += sum(len(f.verts) - 2 for f in bm.faces)
        if angle > 0:
            bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(angle), use_dissolve_boundaries=False,
                                     verts=bm.verts, edges=bm.edges, delimit={'MATERIAL', 'SEAM', 'SHARP', 'UV'})
        after += sum(len(f.verts) - 2 for f in bm.faces)
        bm.to_mesh(ob.data)
        bm.free()
        if keep is not None:             # the old shading, nearest face's interpolated normal, onto the merged faces
            dt = ob.modifiers.new("pg_lighten normals", 'DATA_TRANSFER')
            dt.object = keep
            dt.use_loop_data = True
            dt.data_types_loops = {'CUSTOM_NORMAL'}
            dt.loop_mapping = 'POLYINTERP_NEAREST'
            bpy.context.view_layer.objects.active = ob
            bpy.ops.object.modifier_apply(modifier=dt.name)
            me = keep.data
            bpy.data.objects.remove(keep)
            bpy.data.meshes.remove(me)
    print("[pg_lighten] %s: %d -> %d tris (planar within %.1f deg)" % (col.name, before, after, angle))
    return before, after
