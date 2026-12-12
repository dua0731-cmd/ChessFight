"""G8 the gallery's shell (pg-top, 2026-12-12), part by part like G6 / G7.

    blender -b --factory-startup --python pg_g8_shell.py -- <part> [tag]

Parts (each compared with its PG_A01 / A02 / A03 cell in stills/g8/ref/, the user's OK before the next):
  pilaster        the cream stone pilaster (A01b): a two-block plinth, a step and a torus, an ashlar shaft (courses
                  of one block and of two, staggered), a scalloped capital under a two-step abacus; stands on the walls
                  between the cloth bays, its capital under the wall's cornice. (The Tripo sheet's pilaster, stretched
                  to 24 m, was tried and dropped by the user, 12-12.)

The cloth bays themselves (red cloth, walnut wainscot, cream cornice) are pg-floor's user-confirmed wall sweep
(pg_walls_tripo.wall_run, G0); the stills here set the pilaster on it.
Frame of a wall piece: the wall's face is y = 0, the hall at -y, x along the wall, z up from the hall floor (Unity y 0).
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k  # noqa: E402

STILLS = os.path.join(HERE, "stills", "g8")
REF = os.path.join(STILLS, "ref")

# the G6 / G7 helpers without running them
_src = open(os.path.join(HERE, "pg_g7_rooms.py"), encoding="utf-8").read().replace("\nmain()\n", "\n")
G7 = {"__file__": os.path.join(HERE, "pg_g7_rooms.py"), "__name__": "pg_g7_rooms"}
exec(compile(_src, G7["__file__"], "exec"), G7)
G6 = G7["G6"]
rounded_box, blob, arc_tube, mat = G6["rounded_box"], G7["blob"], G7["arc_tube"], G7["mat"]

CEIL = 24.0                    # PortraitGalleryBuilder.CeilY
CORNICE_H = 0.8                # pg_walls_tripo: the cornice's foot at H - 0.8
WAINSCOT_H = 1.2

# the pilaster (A01b), metres
PIL_W = 1.6                    # the shaft's width W (the capital 1.48 W, the base 1.26 W: A01b)
PIL_P = 0.42                   # the shaft proud of the cloth (deep, like A01b's near-square pier; user 12-12 "입체감")
COURSE = 0.85                  # an ashlar course
JOINT = 0.006


SAND_HEX = "#E6BE85"            # A01b's warm smooth sandstone (measured #F3D09E lit, #CCAB82 in shade); not the "stone" tile


def sandstone():
    """"PG | sandstone" (asked of pg-floor 12-12): the kit's slot once it exists, else a plain preview material."""
    if "PG | sandstone" in k.SLOTS:
        return k.slot("sandstone")
    m = bpy.data.materials.get("PG | sandstone")
    if m is None:
        m = bpy.data.materials.new("PG | sandstone")
        m.use_nodes = True
        bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        c = [int(SAND_HEX[i:i + 2], 16) / 255 for i in (1, 3, 5)]
        lin = [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c]
        bsdf.inputs["Base Color"].default_value = (*lin, 1)
        bsdf.inputs["Roughness"].default_value = 0.75
    return m


def stone(ob):
    for i, m in enumerate(ob.data.materials):
        ob.data.materials[i] = sandstone()
    return ob


def block(name, x0, x1, z0, z1, proud, coll, back=0.06, bevel=0.04):
    """A stone block from x0 to x1, z0 to z1, its face `proud` of the wall (into the wall `back`)."""
    return rounded_box(name, (x1 - x0, proud + back, z1 - z0), ((x0 + x1) / 2, (back - proud) / 2, (z0 + z1) / 2),
                       bevel, segs=2, mat=mat("stone"), coll=coll)


def flared(name, w0, w1, p0, p1, z0, z1, coll, back=0.06, bevel=0.03):
    """A block w0 wide and p0 proud at z0, widening to w1 and p1 at z1 (a corbel / a bell)."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        top = v.co.z > 0
        w, p = (w1, p1) if top else (w0, p0)
        v.co.x = v.co.x * w
        v.co.y = back if v.co.y > 0 else -p
        v.co.z = z1 if top else z0
    ob = k.new_object(name, bm, coll, ("stone",))
    if bevel:
        k.bevel(ob, width=bevel, segments=3, angle=30)
    return ob


def sweep(name, pts, r, coll):
    """A round tube r thick along a smooth curve through pts (x, y, z), its ends capped: one piece, no seams."""
    cu = bpy.data.curves.new(name, "CURVE")
    cu.dimensions = "3D"
    cu.bevel_depth = r
    cu.bevel_resolution = 3
    cu.resolution_u = 10
    cu.use_fill_caps = True
    sp = cu.splines.new("BEZIER")
    sp.bezier_points.add(len(pts) - 1)
    for bp, c in zip(sp.bezier_points, pts):
        bp.co = c
        bp.handle_left_type = bp.handle_right_type = "AUTO"
    tmp = bpy.data.objects.new(name, cu)
    coll.objects.link(tmp)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(tmp.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(tmp)
    bpy.data.curves.remove(cu)
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    me.materials.append(sandstone())
    for f in me.polygons:
        f.use_smooth = True
    return ob


def loft(name, W, P, prof, coll, back=0.06, rc=0.035):
    """A moulding run round a pilaster's three faces: prof lists (z, e) from the bottom up, e how far it oversails the
    shaft (W + 2e wide, P + e proud); a step is two points at one z. Its front corners rounded rc, its edges sharp
    where they turn more than 30 degrees, smooth elsewhere."""
    bm = bmesh.new()
    rings = []
    for z, e in prof:
        a, f = W / 2 + e, P + e
        pts = [(-a, back)]
        for j in range(4):
            t = math.pi + math.pi / 2 * j / 3
            pts.append((-a + rc + rc * math.cos(t), -f + rc + rc * math.sin(t)))
        for j in range(4):
            t = math.pi * 1.5 + math.pi / 2 * j / 3
            pts.append((a - rc + rc * math.cos(t), -f + rc + rc * math.sin(t)))
        pts.append((a, back))
        rings.append([bm.verts.new((x, y, z)) for x, y in pts])
    for r0, r1 in zip(rings, rings[1:]):
        for i in range(len(r0) - 1):
            bm.faces.new((r0[i], r0[i + 1], r1[i + 1], r1[i]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = k.new_object(name, bm, coll, ("stone",))
    for f in ob.data.polygons:
        f.use_smooth = True
    ob.data.set_sharp_from_angle(angle=math.radians(30))
    return ob


def make_pilaster(coll, H, name="pg_g8_pilaster"):
    """One pilaster H tall (its abacus' top at H), centred at x 0 on the wall face y 0, after A01b (the user chose it
    over the Tripo sheet's pilaster stretched to 24 m, 12-12). Every size is measured off the sheet in shaft widths W:
      base     a plinth 1.45 W wide, 0.45 W high, in two blocks (the joint right of the middle); a band 1.29 W wide whose
               top curves in (a cavetto) to a fat torus 1.19 W wide; a fillet; 1.03 W in all
      shaft    smooth ashlar courses 0.5 W high, a whole block then a pair, with thin shallow joints (user 12-12: the
               sheet's joints are fine lines, not grooves)
      capital  a round necking ring 1.1 W wide; a bell 1.14 W wide ringed on its three faces by a shallow arcade of
               round-headed cells; a band; an abacus 1.45 W wide with its top edge rounded; 1.07 W in all"""
    W, P = PIL_W, PIL_P
    obs = []
    hw = W / 2
    # the base
    jx = 0.27 * W
    for x0, x1 in ((-0.725 * W, jx), (jx, 0.725 * W)):
        obs.append(block(name + " plinth", x0 + JOINT / 2, x1 - JOINT / 2, 0.0, 0.45 * W, P + 0.225 * W, coll, bevel=0.03))
    prof = [(0.45, 0.145), (0.66, 0.145)]
    for j in range(1, 7):                           # the cavetto
        t = j / 6
        prof.append((0.66 + 0.16 * t, 0.06 + 0.085 * (1 - math.sin(t * math.pi / 2))))
    for j in range(1, 10):                          # the torus
        t = math.pi * j / 10
        prof.append((0.82 + 0.09 * (1 - math.cos(t)), 0.05 + 0.045 * math.sin(t)))
    prof += [(1.0, 0.05), (1.0, 0.02), (1.03, 0.02), (1.03, 0.0)]
    obs.append(loft(name + " base", W, P, [(z * W, e * W) for z, e in prof], coll))
    # the capital
    c0 = H - 1.07 * W
    prof = [(0.0, 0.0), (0.0, 0.02)]
    for j in range(0, 11):                          # the necking ring
        t = math.pi * j / 10
        prof.append((0.02 + 0.1 * (1 - math.cos(t)), 0.025 + 0.03 * math.sin(t)))
    prof += [(0.22, 0.02), (0.24, 0.02), (0.24, 0.07), (0.70, 0.07), (0.70, 0.095), (0.74, 0.12), (0.83, 0.12),
             (0.83, 0.165), (0.93, 0.165), (0.93, 0.225), (1.04, 0.225), (1.07, 0.2)]
    obs.append(loft(name + " capital", W, P, [(c0 + z * W, e * W) for z, e in prof], coll))
    # the arcade on the bell: a thin slab with round-headed cells cut through it, flat rims between
    bell0, bell1 = c0 + 0.24 * W, c0 + 0.70 * W
    deep, rim = 0.05, 0.045

    def cell(c, r, z0, z1):
        prof_ = []
        zs = z1 - r
        for j in range(13):
            t = math.pi * j / 12
            prof_.append((c + r * math.cos(t), zs + r * math.sin(t)))
        # down the sides, narrowing near the foot so the legs between widen like leaf tips; open at the foot
        zt = z0 + (zs - z0) * 0.4
        for u, z in ((-r, zt), (-r * 0.45, z0), (r * 0.45, z0), (r, zt)):
            prof_.append((c + u, z))
        bm = bmesh.new()
        f = bm.faces.new([bm.verts.new((u, -0.5, z)) for u, z in prof_])
        ex = bmesh.ops.extrude_face_region(bm, geom=[f])
        for v in ex["geom"]:
            if isinstance(v, bmesh.types.BMVert):
                v.co.y = 0.5
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        return k.new_object("cut", bm, coll, ("stone",))

    def arcade(span, nn, place):
        slab = block(name + " arcade", -span / 2, span / 2, bell0 + 0.01, bell1 - 0.01, deep, coll, back=0.03, bevel=0.004)
        aw = span / nn
        G6["boolean_cut"](slab, [cell(-span / 2 + aw * (i + 0.5), aw / 2 - rim, bell0 - 0.1, bell1 - rim * 1.5)
                                 for i in range(nn)])
        k.bevel(slab, width=0.028, segments=4, angle=30)     # rounded rims, like the sheet's rolled arches
        for m_ in list(slab.modifiers):
            bpy.context.view_layer.objects.active = slab
            bpy.ops.object.modifier_apply(modifier=m_.name)
        slab.data.transform(place)
        for v in slab.data.vertices:                # the arcade swells out toward its foot (the sheet's leaf tips), all
            t = max(0.0, min(1.0, (bell1 - v.co.z) / (bell1 - bell0))) ** 2    # three faces together so the corners hold
            v.co.x *= 1 + 0.06 * t / a
            v.co.y *= 1 + 0.06 * t / f
        stone(slab)
        obs.append(slab)

    a, f = hw + 0.07 * W, P + 0.07 * W
    arcade(2 * a, 4, Matrix.Translation((0, -f, 0)))
    ns = max(1, round(f / (2 * a / 4)))
    for sx in (-1, 1):
        arcade(f, ns, Matrix.Translation((sx * a, -f / 2, 0)) @ Matrix.Rotation(sx * math.pi / 2, 4, 'Z'))
    # the shaft: courses of a whole block, then a pair split two to one; thin shallow joints over a core just behind
    z0, z1 = 1.03 * W, c0
    nc = max(1, round((z1 - z0) / (0.5 * W)))
    hc = (z1 - z0) / nc
    for c in range(nc):
        a_, b_ = z0 + c * hc, z0 + (c + 1) * hc
        if c % 2 == 0:
            cuts = [(-hw, hw)]
        else:
            m = W / 6 if (c // 2) % 2 == 0 else -W / 6
            cuts = [(-hw, m), (m, hw)]
        for x0, x1 in cuts:
            obs.append(block(name + " ashlar", x0 + JOINT / 2, x1 - JOINT / 2, a_ + JOINT / 2, b_ - JOINT / 2, P, coll,
                             bevel=0.012))
    obs.append(block(name + " core", -hw + 0.01, hw - 0.01, z0, z1, P - 0.012, coll, bevel=0.002))
    for ob in obs:
        stone(ob)
    return obs


def wall_behind(coll, x0, x1, H):
    """pg-floor's wall sweep (cloth bay, wainscot, cornice) along the wall face from x0 to x1, for the stills."""
    import pg_walls_tripo as W
    src = W.load_bay()
    sec = W.Section(src)
    src.hide_render = True
    wall = W.wall_run(sec, [(x0, 0.0), (x1, 0.0)], H, "preview wall", origin=0, collection=coll)
    W.wall_material()
    W.cloth_material()
    return wall


# --- the hall's walls: the confirmed sweep (cloth bays, walnut wainscot, cream cornice) round all four walls -----------

HALL_X, HALL_Z0, HALL_Z1 = 10.0, 8.0, 159.6     # PortraitGalleryBuilder.HallX, HallZ0, NorthZ0
INSET = .02     # the cloth 2 cm in front of the grey faces: G2 / G4 keep their passage and store wall blocks drawing (their
                # inner plaster is theirs), and the niches' reveals stay the grey box's
# The pilasters (A01b v24) on the side walls - (side, z): +1 the east wall (x 10), -1 the west (x -10). Where the wall runs
# solid from the floor to the ceiling and nothing of the course stands within 0.8 m; pg_g8_export hangs them.
PILASTERS = [
    (+1, 66.5), (+1, 82.0), (+1, 90.0), (+1, 106.0), (+1, 134.0),
    (-1, 42.0), (-1, 50.5), (-1, 58.0), (-1, 74.0), (-1, 86.25), (-1, 98.0), (-1, 114.0), (-1, 130.0),
]
PIL_TOP = CEIL - CORNICE_H
# The openings in the hall's faces (measured on pg_blockout.json, 12-12): (wall, a0, a1, y0, y1) - a along the wall
# (Unity z on E / W, x on N / S), y up from the hall floor.
OPENINGS = [
    ("E", 15.0, 19.8, 0, 2.3), ("E", 22.8, 27.6, 0, 2.3), ("E", 30.6, 35.4, 0, 2.3),    # the frames' doors (NicheWall)
    ("E", 41.2, 44.9, 0, 3.7),            # the revolving door (G2's arch round it)
    ("E", 72.0, 76.5, 9.5, 13.0),         # the bridge's doorstep E (G2's servants' passage)
    ("E", 108.0, 131.0, -1.0, 25.0),      # the east upper floor: pg-air's own gallery face (pg_g5_export.gallery_face)
    ("W", 15.0, 19.8, 0, 2.3), ("W", 22.8, 27.6, 0, 2.3), ("W", 30.6, 35.4, 0, 2.3),
    ("W", 78.0, 82.5, 9.5, 13.0),         # the store's bridge doorway (G4)
    ("W", 102.0, 105.5, 14.0, 17.5),      # the store's beam doorway (G4)
    ("W", 131.5, 143.0, 18.5, 22.5),      # the west landing (G6 / G7)
    ("N", -2.5, 2.5, 18.5, 22.5),         # the exit, behind the portrait rooms
    ("S", -6.0, 6.0, 0.0, 6.0),           # the foyer's hole (G1's arch round it)
]


def hall_walls(coll, name="pg_g8_walls"):
    """pg_walls_tripo.wall_run round the hall (one closed loop, clockwise from above so the hall is on its right, a fold of
    the panels on the south-west corner), 24 m tall, its cornice's foot at 23.2 over the pilasters' capitals; then the
    openings cut through it. The cut faces: walnut in the wainscot, sandstone in the cornice, the cloth's red between."""
    import pg_walls_tripo as W
    src = W.load_bay()
    sec = W.Section(src)
    bpy.data.objects.remove(src)
    x, z0, z1 = HALL_X - INSET, HALL_Z0 + INSET, HALL_Z1 - INSET
    path = [(-x, z0), (-x, z1), (x, z1), (x, z0)]
    wall = W.wall_run(sec, path, CEIL, name, origin=0, collection=coll, closed=True)
    cut_mat = bpy.data.materials.new("g8 cut")
    cuts = bpy.data.collections.new("g8 cutters")
    bpy.context.scene.collection.children.link(cuts)
    for side, a0, a1, y0, y1 in OPENINGS:
        if side in "EW":
            s = 1 if side == "E" else -1
            size, at = (2.5, a1 - a0, y1 - y0), (s * (HALL_X - .25), (a0 + a1) / 2, (y0 + y1) / 2)
        else:
            s = 1 if side == "N" else -1
            face = HALL_Z1 if side == "N" else HALL_Z0
            size, at = (a1 - a0, 2.5, y1 - y0), ((a0 + a1) / 2, face - s * .25, (y0 + y1) / 2)
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=size, verts=bm.verts)
        bmesh.ops.translate(bm, vec=at, verts=bm.verts)
        me = bpy.data.meshes.new("cut")
        bm.to_mesh(me)
        me.materials.append(cut_mat)
        ob = bpy.data.objects.new("cut", me)
        cuts.objects.link(ob)
    m = wall.modifiers.new("openings", "BOOLEAN")
    m.operand_type = "COLLECTION"
    m.collection = cuts
    m.operation = "DIFFERENCE"
    m.solver = "EXACT"
    m.material_mode = "TRANSFER"
    bpy.context.view_layer.objects.active = wall
    bpy.ops.object.modifier_apply(modifier=m.name)
    for ob in list(cuts.objects):
        bpy.data.objects.remove(ob)
    bpy.data.collections.remove(cuts)
    # the cut faces to kit slots by height
    mats = wall.data.materials
    ci = next((i for i, mm in enumerate(mats) if mm == cut_mat), None)
    if ci is not None:
        want = {}
        for key in ("walnut", "fabric", "sandstone"):
            mt = sandstone() if key == "sandstone" else k.slot(key)
            if mt.name not in [mm.name for mm in mats]:
                mats.append(mt)
            want[key] = [mm.name for mm in mats].index(mt.name)
        for p in wall.data.polygons:
            if p.material_index == ci:
                zc = p.center.z
                p.material_index = want["walnut" if zc < WAINSCOT_H + .03 else
                                        "sandstone" if zc > CEIL - CORNICE_H - .03 else "fabric"]
        mats.pop(index=ci)
        for p in wall.data.polygons:
            if p.material_index > ci:
                p.material_index -= 1
    bpy.data.materials.remove(cut_mat)
    return wall


def place_pilasters(coll):
    """The 13 confirmed pilasters at PILASTERS (one object each; as pg_g8_export writes them)."""
    one = bpy.data.collections.new("one pilaster")
    bpy.context.scene.collection.children.link(one)
    make_pilaster(one, PIL_TOP, "pg_g8_pilaster")
    bpy.context.view_layer.update()
    for ob in one.all_objects:
        if ob.type == 'MESH':
            bpy.context.view_layer.objects.active = ob
            for m_ in list(ob.modifiers):
                bpy.ops.object.modifier_apply(modifier=m_.name)
    out = []
    for side, z in PILASTERS:
        place = Matrix.Translation((side * HALL_X, z, 0.0)) @ Matrix.Rotation(-side * math.pi / 2, 4, 'Z')
        parts = []
        for ob in one.all_objects:
            if ob.type != 'MESH':
                continue
            c = ob.copy()
            c.data = ob.data.copy()
            c.matrix_world = place @ ob.matrix_world
            coll.objects.link(c)
            parts.append(c)
        bpy.ops.object.select_all(action='DESELECT')
        for c in parts:
            c.select_set(True)
        bpy.context.view_layer.objects.active = parts[0]
        bpy.ops.object.join()
        parts[0].name = "pg_g8_pilaster %s %g" % ("E" if side > 0 else "W", z)
        out.append(parts[0])
    for ob in list(one.objects):
        bpy.data.objects.remove(ob)
    bpy.data.collections.remove(one)
    return out


def blockout_context(hide=("PG ceiling", "PG skylight pane", "PG Labels", "PG Course markers", "PG Concept art")):
    """pg_blockout.blend's grey box for the stills (the ceiling and panes off, so the sun comes in)."""
    path = os.path.join(HERE, "pg_blockout.blend")
    with bpy.data.libraries.load(path, link=False) as (src, dst):
        dst.collections = [c for c in src.collections if c == "PG Blockout"]
    top = dst.collections[0]
    bpy.context.scene.collection.children.link(top)

    def walk(c):
        if any(c.name.startswith(h) for h in hide):
            c.hide_render = True
            return
        for ch in c.children:
            walk(ch)
        for ob in c.objects:
            if any(ob.name.startswith(h) for h in hide):
                ob.hide_render = True
    walk(top)
    return top


def look_walls(tag):
    """Stills of the walls in the hall: two views down it, each long wall's elevation in two halves (an orthographic
    camera standing 1 m off the wall, so the course in front is clipped away), and the A01a cell beside a close bay."""
    sc, cam = k.still_setup(1600, 900, lens=22)
    for ob in list(sc.objects):
        if ob.type == 'MESH' and ob.data.materials and all(
                m is not None and m.name.startswith("PG | ") and m.name not in k.KEEP_UVS for m in ob.data.materials):
            k.surface_uvs(ob)
    k.preview_materials()
    cd = cam.data
    shots = []

    def shoot(suffix):
        out = os.path.join(STILLS, "pg_g8_walls_%s%s.png" % (tag, suffix))
        sc.render.filepath = out
        bpy.ops.render.render(write_still=True)
        shots.append(out)
        return out

    cd.type = 'PERSP'
    cd.clip_start, cd.clip_end = .1, 400
    k.aim(cam, (0, 60, 9), 180, -4, 52)          # from the foyer's arch, down the hall
    shoot("_hall_S")
    k.aim(cam, (0, 100, 9), 0, -4, 55)           # from the balcony's end, back south
    shoot("_hall_N")
    sc.render.resolution_x, sc.render.resolution_y = 1100, 900
    k.aim(cam, (-HALL_X, 66.5 - 4, 6.5), -55, -8, 13)   # a close bay: the west wall by the pilaster at z 58
    out = shoot("_bay")
    G6["side_by_side"](os.path.join(REF, "pg_g8_ref_A01a_fabric_wall_bay.png"), out, out.replace(".png", "_cmp.png"))
    cd.type = 'ORTHO'
    sc.render.resolution_x, sc.render.resolution_y = 2400, 760
    for side, s in (("E", 1), ("W", -1)):
        for half, (a, b) in (("1", (HALL_Z0 - 1, 84.0)), ("2", (84.0, HALL_Z1 + 1))):
            cd.ortho_scale = b - a
            cd.clip_start, cd.clip_end = .01, 3.0
            cam.location = (s * (HALL_X - 1.0), (a + b) / 2, 12.0)
            cam.rotation_euler = Vector((s, 0, 0)).to_track_quat('-Z', 'Y').to_euler()
            shoot("_%s%s" % (side, half))
    return shots


def look(tag, part, shots, ref):
    sc = bpy.context.scene
    G6["setup_render"](sc)
    for ob in list(sc.objects):
        if ob.type == 'MESH' and all(m is not None and m.name.startswith("PG | ") and m.name not in k.KEEP_UVS
                                     for m in ob.data.materials):   # (Tripo's own maps keep their UVs)
            k.surface_uvs(ob)
    k.preview_materials()
    cd = bpy.data.cameras.new("cam")
    cd.type = 'ORTHO'
    cam = bpy.data.objects.new("cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    for suffix, target, d3, scale, res in shots:
        sc.render.resolution_x, sc.render.resolution_y = res
        dd = Vector(d3).normalized()
        cd.ortho_scale = scale
        cam.location = Vector(target) + dd * 60
        cam.rotation_euler = (-dd).to_track_quat('-Z', 'Y').to_euler()
        out = os.path.join(STILLS, "pg_g8_%s_%s%s.png" % (part, tag, suffix))
        sc.render.filepath = out
        bpy.ops.render.render(write_still=True)
        if suffix == "" and ref:
            G6["side_by_side"](os.path.join(REF, ref), out, out.replace(".png", "_cmp.png"))


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    part = argv[0] if argv else "pilaster"
    tag = argv[1] if len(argv) > 1 else "v1"
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new(part)
    bpy.context.scene.collection.children.link(coll)
    if part == "walls":
        import time
        t0 = time.time()
        wall = hall_walls(coll)
        print("WALLS: %d tris, %.0f s" % (k.tris([wall]), time.time() - t0))
        place_pilasters(coll)
        blockout_context()
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g8_walls.blend"))
        if "nostills" not in argv:
            look_walls(tag)
        return
    if part == "pilaster":
        # the sheet's sample (its squat proportions: a short one far off to the side) and the real one on a 24 m wall
        sample = make_pilaster(coll, 9.0, "sample")
        for ob in sample:
            ob.matrix_world = Matrix.Translation((100.0, 0, 0)) @ ob.matrix_world
        real = make_pilaster(coll, CEIL - CORNICE_H)
        for ob in real:
            ob.matrix_world = Matrix.Translation((4.0, 0, 0)) @ ob.matrix_world
        wall = wall_behind(coll, -6.0, 14.0, CEIL)
        k.surface_uvs  # (the wall keeps its own UVs)
        rounded_box("preview floor", (22.0, 8.0, 0.4), (4.0, -4.0, -0.2), 0.002, segs=1, mat=mat("floor"), coll=coll)
        bpy.context.view_layer.update()
        ys = [(wall.matrix_world @ Vector(c)).y for c in wall.bound_box]
        print("PILASTER: %d objects, %d tris; the wall sweep from y %.3f (cornice out) to %.3f" %
              (len(real), sum(sum(len(f.vertices) - 2 for f in o.data.polygons) for o in real), min(ys), max(ys)))
        look(tag, "pilaster", (("", (100.0, -0.1, 4.5), (-0.5, -1.0, 0.25), 10.5, (700, 1000)),
                               ("_wall", (4.0, -0.1, 12.0), (-0.45, -1.0, -0.12), 25.0, (1000, 1200)),
                               ("_top", (4.0, -0.4, 22.2), (-0.55, -1.0, -0.3), 5.0, (900, 900)),
                               ("_foot", (4.0, -0.4, 1.0), (-0.55, -1.0, 0.3), 5.0, (900, 900))),
             "pg_g8_ref_A01b_stone_pilaster.png")
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g8_shell.blend"))


main()
