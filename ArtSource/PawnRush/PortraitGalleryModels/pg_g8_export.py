"""G8 hall shell (pg-top, 2026-12-12): the user-confirmed parts of pg_g8_shell.py out to Unity.

    blender -b --factory-startup --python pg_g8_export.py [-- pilasters | walls]

Written by pg_kit.export to Assets/Resources/PortraitGallery/Models/G8/, hung by PortraitGalleryDressing.Shell.cs.
Blender (x, y, z) = Unity (x, z, y) of the section.

  pg_g8_pilasters   on Content: the sandstone pilasters (v24, user-confirmed 12-12 "확정 모든 구간 유니티에 적용 시켜")
                    on the hall's side walls, wherever the wall behind runs solid from the floor to the ceiling and
                    nothing of the course stands within 0.8 m of it (PILASTERS below; found from pg_blockout.json, see
                    free_wall_runs). Pictures only: the builder's colliders stay.

  pg_g8_walls       on Content: the long walls (v4, user-confirmed 12-13), see walls().

Never run while Unity is in Play (Editor.log).
"""
import os
import sys

import bpy
from mathutils import Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k  # noqa: E402

_src = open(os.path.join(HERE, "pg_g8_shell.py"), encoding="utf-8").read().replace("\nmain()\n", "\n")
G = {"__file__": os.path.join(HERE, "pg_g8_shell.py"), "__name__": "pg_g8_shell"}
exec(compile(_src, G["__file__"], "exec"), G)

ZONE = "G8"
HALL_X = 10.0
PIL_TOP = 23.2              # under the hall wall's cornice (pg_walls_tripo: its foot at 24 - 0.8)

# (side, z): +1 the east wall (x 10), -1 the west wall (x -10). One per free run of the wall, on the 8 m beat between
# the skylight panes (z 18 + 8 n) where the run holds one, else the run's middle. The east wall z 108..131 is left to
# pg-air's pg_g5_east_upper (its open windows and doorways), the front z 8..40 is all niches and crates.
PILASTERS = [
    (+1, 38.05),   # the pier south of the portrait door (user 12-13 "확정, 유니티에")
    (+1, 66.5), (+1, 82.0), (+1, 90.0), (+1, 106.0), (+1, 134.0),
    (-1, 42.0), (-1, 50.5), (-1, 58.0), (-1, 74.0), (-1, 86.25), (-1, 98.0), (-1, 114.0), (-1, 130.0),
]
# Lightening (12-13, the user: "모양이 바뀌지 않는 선에서 경량화"): the faces against the wall (the pilaster stands on
# y 0, facing -y) dropped, faces in one plane within PIL_LIGHT degrees merged. 5 looked the same as none up close (base,
# capital arcade); only the stone tile's seams land elsewhere, its metre UVs laid on the merged faces. None = off.
PIL_LIGHT = 5.0


def lighten(ob, angle):
    import bmesh, math
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.transform(ob.matrix_world)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.normal.y > .7 and f.calc_center_median().y > .001], context="FACES")
    if angle:
        bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(angle), verts=bm.verts, edges=bm.edges, delimit={'MATERIAL'})
        bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.transform(ob.matrix_world.inverted())
    bm.to_mesh(ob.data)
    bm.free()


BUDGET = None               # the confirmed v24 as it is: a decimate tears its booleaned arcades (about 1만 tris a pilaster)


def tris(obs):
    return sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in obs if o.type == 'MESH')


def finish(col, model, budget=None):
    bpy.context.view_layer.update()
    obs = [o for o in col.all_objects if o.type == 'MESH']
    for ob in obs:
        bpy.context.view_layer.objects.active = ob
        for m in list(ob.modifiers):
            bpy.ops.object.modifier_apply(modifier=m.name)
        mats = ob.data.materials
        good = [i for i, m in enumerate(mats) if m is not None and m.name in k.SLOTS]
        if not good:
            raise RuntimeError("%s: %s has no kit material" % (model, ob.name))
        if len(good) < len(mats):
            for poly in ob.data.polygons:
                if poly.material_index not in good:
                    poly.material_index = good[0]
            for i in range(len(mats)):
                if i not in good:
                    mats[i] = mats[good[0]]
        if any(m.name not in k.KEEP_UVS for m in ob.data.materials):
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
    print("[g8] %s: %d -> %d tris" % (model, have, tris(obs)))
    k.export(col.name, model, ZONE, None, 0)


CHUNK = 24.0                # the walls cut into bands this long along the hall (Unity z), one object each, for culling


def walls():
    """pg_g8_walls on Content: the confirmed long walls (v4, user 12-13 "확정, 유니티에") - pg_g8_shell.hall_walls (the G0
    sweep along both long walls, 10 cm off the grey faces, the openings cut, the south returns) and its architraves -
    cut into CHUNK bands. Pictures only."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new("walls")
    bpy.context.scene.collection.children.link(col)
    wall = G["hall_walls"](col)
    G["architraves"](col)
    G["niche_linings"](col)      # the six frames' doors, lined (v4, user 12-13 "확정, 유니티에")
    import bmesh
    bands = {}
    for p in wall.data.polygons:
        bands.setdefault(int(p.center.y // CHUNK), []).append(p.index)
    for b, faces in sorted(bands.items()):
        bm = bmesh.new()
        bm.from_mesh(wall.data)
        keep = set(faces)
        bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index not in keep], context="FACES")
        me = bpy.data.meshes.new("pg_g8_walls z%03d" % int(b * CHUNK))
        bm.to_mesh(me)
        bm.free()
        for m in wall.data.materials:
            me.materials.append(m)
        ob = bpy.data.objects.new(me.name, me)
        col.objects.link(ob)
    bpy.data.objects.remove(wall)
    finish(col, "pg_g8_walls")


def pilasters():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if "PG | sandstone" not in k.SLOTS:
        raise RuntimeError("the kit has no 'sandstone' slot yet (pg-floor's)")
    col = bpy.data.collections.new("pilasters")
    bpy.context.scene.collection.children.link(col)
    one = bpy.data.collections.new("one")
    bpy.context.scene.collection.children.link(one)
    G["make_pilaster"](one, PIL_TOP, "pg_g8_pilaster")
    bpy.context.view_layer.update()
    for ob in one.all_objects:                      # the bevels applied once, before the copies
        if ob.type == 'MESH':
            bpy.context.view_layer.objects.active = ob
            for m in list(ob.modifiers):
                bpy.ops.object.modifier_apply(modifier=m.name)
            if PIL_LIGHT is not None:
                lighten(ob, PIL_LIGHT)
    per = tris([o for o in one.all_objects if o.type == 'MESH'])
    print("[g8] one pilaster: %d tris" % per)
    for i, (side, z) in enumerate(PILASTERS):
        # the pilaster stands on the wall face y 0, facing -y: turn it to face the hall; one object each
        place = Matrix.Translation((side * HALL_X, z, 0.0)) @ Matrix.Rotation(-side * 1.5707963, 4, 'Z')
        parts = []
        for ob in one.all_objects:
            if ob.type != 'MESH':
                continue
            c = ob.copy()
            c.data = ob.data.copy()
            c.matrix_world = place @ ob.matrix_world
            col.objects.link(c)
            parts.append(c)
        bpy.ops.object.select_all(action='DESELECT')
        for c in parts:
            c.select_set(True)
        bpy.context.view_layer.objects.active = parts[0]
        bpy.ops.object.join()
        parts[0].name = "pg_g8_pilaster %s %g" % ("E" if side > 0 else "W", z)
    bpy.data.collections.remove(one)
    finish(col, "pg_g8_pilasters", BUDGET)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parts = argv or ["pilasters", "walls"]
    if "pilasters" in parts:
        pilasters()
    if "walls" in parts:
        walls()


main()
