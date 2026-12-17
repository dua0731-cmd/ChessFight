"""G3 the restorer's seesaw scaffold (pg-air, 2026-12-12): the user-confirmed parts of pg_g3_scaffold.py and
pg_g3_portrait.py out to Unity.

    blender -b --factory-startup --python pg_g3_export.py

Each model is built in the frame of the built object it hangs on (PortraitGalleryDressing.Air.cs) and written by
pg_kit.export to Assets/Resources/PortraitGallery/Models/G3/. Blender (x, y, z) = Unity (x, z, y) of that frame.

  pg_g3_scaffold      on "PG scaffold bridge" (the Crossing: z along, east -z to west +z, y up, origin on the walking
                      level 9.5 over the hall's floor): the tower (its foot on the floor, 9.5 down), the two fixed boards
                      with their A-frame trestles, the portrait being restored and the painter's stool with the palette
                      at the east board's end (a picture: nothing to stand on).
  pg_g3_seesaw_plank  on "PG seesaw plank" (the turning body, its origin the pivot on the walking face).
  pg_g3_restorer      on "PG restorer" (on the plank, walked along it by SeesawPlank; origin at his feet): the bishop
                      restorer (pg_people_split) turned out over the +x edge, his blue and yellow buckets beside him.
  pg_g3_long_brush    on "PG restorer's brush" (shown while he paints): from his hands down past the plank's edge.

The portrait being restored: the confirmed frame (A03 profile, 0.8 m rail, no carving; 7.6 x 6.2 outside) does not fit
the room the grey box leaves it between the tower (to |z| 1.61, x -1.74) and the west trestle (z 8.3): its plane stays the
grey box's (x -0.6, facing -x), it hangs z 1.65 .. 7.8 as planned (pg_g3_scaffold.py) and is scaled to that (0.81).

Paint: the buckets, the palette's dabs and the brush's bristles take their colour from the mesh's "paint" colour
attribute. Unity's library material is one colour, so those faces go out as their own objects, one per colour, named
"... #RRGGBB" (sRGB); the dressing gives each that colour (a property block). Never run while Unity is in Play.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
_src = open(os.path.join(HERE, "pg_g3_scaffold.py"), encoding="utf-8").read()
assert _src.rstrip().endswith("main()")
_src = _src.rstrip()[:-len("main()")]
S = {"__file__": os.path.join(HERE, "pg_g3_scaffold.py"), "__name__": "pg_g3_scaffold"}
exec(compile(_src, S["__file__"], "exec"), S)
import pg_kit as k
import pg_parts

ZONE = "G3"
LEVEL = 9.5                                  # the bridge's origin over the hall's floor (BridgeY)
PORT_Y0, PORT_Y1 = 1.65, 7.8                 # the portrait's room along the bridge (clear of the tower and the trestle)
PORT_X, PORT_ZC = -0.6, -4.2                 # its plane and centre height in the bridge's frame (the grey box's)
STOOL_AT = (0.8, -10.2)                      # the stool at the east fixed board's end, by its edge (bridge x, z): where
                                             # the restorer paints (the plan offered "고정 판 끝에 장식으로")

# the "paint" colour attribute's slots: what each colour becomes (the attribute is linear)
PAINT_SLOTS = {"PG | paint": "PG | paint", "PG | bristle": "PG | shavings"}
# palette of the attribute's colours (pg_g3_scaffold: PAINT_RGB, the bristles' straw and blue)
PAINT_KEYS = {"blue": (0.02, 0.16, 0.80), "yellow": (1.0, 0.50, 0.006), "straw": (0.64, 0.455, 0.195)}


def fresh(name):
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    return col


def base_slot(name):
    if name.startswith("tripo_material") or name.startswith("PG | people"):
        return "PG | people"
    if name == "preview canvas":
        return "PG | canvas"
    base = name.split(".")[0]
    if base in PAINT_SLOTS:                          # an emptied paint slot left on the split object
        return PAINT_SLOTS[base]
    if base in k.SLOTS:
        return base
    base = base.split(" (")[0]
    if base in k.SLOTS:
        return base
    raise RuntimeError("no slot for material %s" % name)


def srgb(c):
    return c * 12.92 if c <= .0031308 else 1.055 * c ** (1 / 2.4) - .055


def split_paint(ob):
    """The faces whose material reads the "paint" attribute, out to one object per colour ("<name> #RRGGBB")."""
    me = ob.data
    idx = [i for i, m in enumerate(me.materials) if m is not None and m.name.split(".")[0] in PAINT_SLOTS]
    if not idx or "paint" not in me.color_attributes:
        return []
    at = me.color_attributes["paint"]
    per_face = {}
    for p in me.polygons:
        if p.material_index not in idx:
            continue
        if at.domain == 'POINT':
            cs = [at.data[v].color for v in p.vertices]
        else:
            cs = [at.data[l].color for l in p.loop_indices]
        c = Vector([sum(x[i] for x in cs) / len(cs) for i in range(3)])
        key = min(PAINT_KEYS, key=lambda n: (Vector(PAINT_KEYS[n]) - c).length)
        slot = PAINT_SLOTS[me.materials[p.material_index].name.split(".")[0]]
        per_face.setdefault((key, slot), []).append(p.index)
    out = []
    for (key, slot), faces in per_face.items():
        rgb = PAINT_KEYS[key]
        tag = "#%02X%02X%02X" % tuple(int(round(max(0, min(1, srgb(c))) * 255)) for c in rgb)
        piece = ob.copy()
        piece.data = me.copy()
        piece.name = piece.data.name = "%s %s %s" % (ob.name, key, tag)
        for c in ob.users_collection:
            c.objects.link(piece)
        bm = bmesh.new()
        bm.from_mesh(piece.data)
        keep = set(faces)
        bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index not in keep], context='FACES')
        bm.to_mesh(piece.data)
        bm.free()
        piece.data.materials.clear()
        piece.data.materials.append(k.slot(slot))
        for p in piece.data.polygons:
            p.material_index = 0
        out.append(piece)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index in idx], context='FACES')
    bm.to_mesh(me)
    bm.free()
    if not me.polygons:
        bpy.data.objects.remove(ob)
    return out


def finish(col, model):
    for ob in list(col.all_objects):
        if ob.type == "MESH":
            split_paint(ob)
    for ob in col.all_objects:
        if ob.type != "MESH":
            continue
        for i, m in enumerate(ob.data.materials):
            ob.data.materials[i] = k.slot(base_slot(m.name if m else "PG | plaster"))
        if any(m.name not in k.KEEP_UVS for m in ob.data.materials):
            k.surface_uvs(ob)
    return k.export(col.name, model, ZONE)


def append(blend, names, coll):
    with bpy.data.libraries.load(os.path.join(HERE, blend)) as (src, dst):
        dst.objects = [n for n in src.objects if n in names]
    for o in dst.objects:
        coll.objects.link(o)
    return {o.name: o for o in dst.objects}


def portrait(coll):
    """The confirmed frame (pg_g3_portrait.py v7: the A03 profile, 0.8 rail, 0.38 deep, no carving) round the king on
    his throne (the canvas atlas), turned to face -x, scaled into its room under the bridge."""
    W, H, RAIL, DEPTH = 6.0, 4.6, .80, .38
    fr = pg_parts.gilt_frame("pg_g3_restored_portrait", W, H, rail=RAIL, depth=DEPTH, corners=None, canvas=True,
                             collection=coll, picture="king_throne")
    s = (PORT_Y1 - PORT_Y0) / (W + 2 * RAIL)
    fr.scale = (s, s, s)
    fr.rotation_euler = (0, 0, -math.pi / 2)              # its front (-y) to -x; its across (x) along -z
    fr.location = (PORT_X, (PORT_Y0 + PORT_Y1) / 2, PORT_ZC)
    bpy.context.view_layer.update()
    vs = [fr.matrix_world @ v.co for v in fr.data.vertices]
    print("PORTRAIT scale %.3f  x %.2f..%.2f  along %.2f..%.2f  up %.2f..%.2f (abs %.2f..%.2f)" % (
        s, min(v.x for v in vs), max(v.x for v in vs), min(v.y for v in vs), max(v.y for v in vs),
        min(v.z for v in vs), max(v.z for v in vs), min(v.z for v in vs) + LEVEL, max(v.z for v in vs) + LEVEL))
    return fr


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)

    # the static scaffold in the bridge's frame
    col = fresh("scaffold")
    tower = S["make_tower"](col)
    tower.location = (0, 0, -LEVEL)
    west = S["make_fixed"](col)
    east = west.copy()
    east.data = west.data.copy()
    east.name = "pg_g3_fixed_board (east)"
    east.rotation_euler = (0, 0, math.pi)
    col.objects.link(east)
    portrait(col)
    stool = S["make_stool"](col)
    stool.location = (STOOL_AT[0], STOOL_AT[1], 0)
    stool.rotation_euler = (0, 0, math.radians(20))
    pal = S["make_palette"](col)
    pal.location = (STOOL_AT[0] + .02, STOOL_AT[1] - .03, .46)
    pal.rotation_euler = (0, 0, math.radians(-35))
    finish(col, "pg_g3_scaffold")

    # the plank, in its own turning frame
    col = fresh("plank")
    S["make_plank"](col)
    finish(col, "pg_g3_seesaw_plank")

    # the restorer and his buckets, origin at his feet (the restorer's grey box: on the walking face)
    col = fresh("restorer")
    got = append(os.path.join("people_src", "pg_people_split.blend"), ("PG person bishop restorer",), col)
    man = got["PG person bishop restorer"]
    man.rotation_mode = "XYZ"
    man.location = (0, 0, 0)
    man.rotation_euler = (0, 0, math.radians(90))          # his front (-y) out over the plank's +x edge
    bl = S["make_bucket"](col, "blue")
    bl.location = (0, .45, 0)
    ye = S["make_bucket"](col, "yellow")
    ye.location = (0, -.45, 0)
    ye.rotation_euler = (0, 0, math.radians(40))
    finish(col, "pg_g3_restorer")

    # the long brush (pg_g3_scaffold "restorer": from his hands down past the plank's edge)
    col = fresh("brush")
    br = S["make_brush"](col)
    hand = Vector((.32, .1, 1.15))
    tip = Vector((1.15, .3, -1.95))
    br.rotation_mode = "QUATERNION"
    br.rotation_quaternion = Vector((1, 0, 0)).rotation_difference((hand - tip).normalized())
    br.location = tip
    finish(col, "pg_g3_long_brush")


main()
