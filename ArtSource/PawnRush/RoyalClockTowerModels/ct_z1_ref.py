"""Z1 (ct-shell) grey box reference: the builder's boxes of the yard, the tower's walls, the louvre bay, the top's walls
and the bell roofs (RoyalClockTowerBuilder.Yard / Walls / Top, constants copied, 2026-12-14), in Blender (x, y = Unity z,
z = Unity y), for overlay stills only (PLAN.md 0: sizes come from the builder; a model is a picture only).

    import ct_z1_ref as ref; ref.build()   -> the "Z1 ref (grey box)" collection, half-transparent boxes
"""
import math
import bpy
from mathutils import Matrix, Vector

# RoyalClockTowerBuilder
X0, X1, Z0, Z1 = -16.0, 16.0, 18.0, 54.0
WALL, WALL_TOP, DEEP, TOP_Y, BEAM_Y = .5, 23.2, -2.5, 22.0, 18.5
YARD_HALF, YARD_Z1, GATE_HALF, YARD_WALL, DOOR_X0, DOOR_X1, DOOR_H = 14.0, 17.5, 6.0, 4.0, 2.0, 6.0, 4.0
LOUVRE_X0, LOUVRE_X1, SILL_Z0 = 4.0, 8.0, 16.5
NOON_HALF, WALK_Z1, NORTH_WALK_Z0, WELL_HALF, ROOF_TOP = 1.0, 23.5, 51.5, 2.0, 31.0
DIAL_Y, DIAL_R = 14.0, 8.0           # RoyalClockTowerTimes


def boxes():
    """(name, (x0, x1, y0, y1, z0, z1) in Unity axes, kind) - kind 'walk' for walked tops, 'wall' otherwise."""
    s0, n1 = Z0 - WALL, Z1 + WALL
    b = [
        ("yard floor", (-YARD_HALF, YARD_HALF, -1, 0, 0, YARD_Z1), "walk"),
        ("door sill", (DOOR_X0, DOOR_X1, -1, 0, YARD_Z1, Z0), "walk"),
        ("yard wall W", (-YARD_HALF - WALL, -YARD_HALF, 0, YARD_WALL, 0, YARD_Z1), "wall"),
        ("yard wall E", (YARD_HALF, YARD_HALF + WALL, 0, YARD_WALL, 0, YARD_Z1), "wall"),
        ("gate wall W", (-YARD_HALF, -GATE_HALF, 0, YARD_WALL, 0, WALL), "wall"),
        ("gate wall E", (GATE_HALF, YARD_HALF, 0, YARD_WALL, 0, WALL), "wall"),
        ("west wall", (X0 - WALL, X0, DEEP, WALL_TOP, s0, n1), "wall"),
        ("east wall", (X1, X1 + WALL, DEEP, WALL_TOP, s0, n1), "wall"),
        ("south wall W", (X0, DOOR_X0, DEEP, WALL_TOP, s0, Z0), "wall"),
        ("south over door W", (DOOR_X0, LOUVRE_X0, DOOR_H, WALL_TOP, s0, Z0), "wall"),
        ("south over door", (LOUVRE_X0, DOOR_X1, DOOR_H, BEAM_Y, s0, Z0), "wall"),
        ("south under window", (DOOR_X1, LOUVRE_X1, DEEP, BEAM_Y, s0, Z0), "wall"),
        ("south wall E", (LOUVRE_X1, X1, DEEP, WALL_TOP, s0, Z0), "wall"),
        ("louvre sill", (LOUVRE_X0, LOUVRE_X1, BEAM_Y, TOP_Y, SILL_Z0, Z0), "walk"),
        ("sill kerb", (LOUVRE_X0, LOUVRE_X1, TOP_Y, TOP_Y + 1, SILL_Z0, SILL_Z0 + .3), "wall"),
        ("sill cheek W", (LOUVRE_X0 - .3, LOUVRE_X0, TOP_Y, TOP_Y + 1, SILL_Z0, s0), "wall"),
        ("sill cheek E", (LOUVRE_X1, LOUVRE_X1 + .3, TOP_Y, TOP_Y + 1, SILL_Z0, s0), "wall"),
        ("north wall W", (X0, -NOON_HALF, DEEP, WALL_TOP, Z1, n1), "wall"),
        ("north over XII", (-NOON_HALF, NOON_HALF, DEEP, TOP_Y, Z1, n1), "walk"),
        ("north wall E", (NOON_HALF, X1, DEEP, WALL_TOP, Z1, n1), "wall"),
    ]
    for s in (-1, 1):
        xa = -WELL_HALF - .3 if s < 0 else WELL_HALF
        far0, far1 = (X0, -WELL_HALF) if s < 0 else (WELL_HALF, X1)
        side = "W" if s < 0 else "E"
        b += [("well kerb " + side, (xa, xa + .3, TOP_Y - .6, WALL_TOP, WALK_Z1, NORTH_WALK_Z0), "wall"),
              ("south rail " + side, (far0, far1, TOP_Y, WALL_TOP, WALK_Z1 - .15, WALK_Z1), "wall"),
              ("north rail " + side, (far0, far1, TOP_Y, WALL_TOP, NORTH_WALK_Z0, NORTH_WALK_Z0 + .15), "wall")]
        wx = X0 - WALL if s < 0 else X1
        b.append(("roof outer wall " + side, (wx, wx + WALL, WALL_TOP, ROOF_TOP + .2, WALK_Z1, NORTH_WALK_Z0), "wall"))
    return b


def roofs():
    """The two bell roofs as Blender (from, to, width along y, thickness): the slab's top face runs from -> to."""
    out = []
    for s in (-1, 1):
        zc = (WALK_Z1 + NORTH_WALK_Z0) * .5
        out.append(((s * (WELL_HALF + .15), zc, WALL_TOP), (s * X1, zc, ROOF_TOP), NORTH_WALK_Z0 - WALK_Z1, .3))
    return out


def _mat(name, rgba):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    p = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    p.inputs["Base Color"].default_value = rgba
    p.inputs["Alpha"].default_value = rgba[3]
    try:
        m.surface_render_method = "BLENDED"
    except (AttributeError, TypeError):
        pass
    return m


def build(name="Z1 ref (grey box)", alpha=.35):
    col = bpy.data.collections.get(name) or bpy.data.collections.new(name)
    if col.name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(col)
    wall = _mat("Z1 ref wall", (.45, .5, .62, alpha))
    walk = _mat("Z1 ref walk", (.3, .75, .35, alpha))
    objs = []
    for nm, (x0, x1, y0, y1, z0, z1), kind in boxes():
        me = bpy.data.meshes.new("ref " + nm)
        vs = [(x, z, y) for x in (x0, x1) for z in (z0, z1) for y in (y0, y1)]
        fs = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
        me.from_pydata(vs, [], fs)
        me.materials.append(walk if kind == "walk" else wall)
        ob = bpy.data.objects.new("ref " + nm, me)
        col.objects.link(ob)
        objs.append(ob)
    for f, t, wd, th in roofs():
        f, t = Vector(f), Vector(t)
        d = t - f
        me = bpy.data.meshes.new("ref bell roof")
        L = d.length
        a = math.atan2(d.z, d.x)
        vs = []
        for u in (0, L):
            for v in (-wd * .5, wd * .5):
                for h in (-th, 0):
                    vs.append((u, v, h))
        me.from_pydata(vs, [], [(0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)])
        me.materials.append(wall)
        ob = bpy.data.objects.new("ref bell roof", me)
        ob.matrix_world = Matrix.Translation(f) @ Matrix.Rotation(-a, 4, "Y") if d.x > 0 else \
            Matrix.Translation(f) @ Matrix.Rotation(math.pi, 4, "Z") @ Matrix.Rotation(-math.atan2(d.z, -d.x), 4, "Y")
        col.objects.link(ob)
        objs.append(ob)
    return objs
