"""Royal portrait gallery G1: the big standing portraits on their easels (pg-floor, 2026-12-12).

    blender -b --factory-startup --python pg_g1_standing_portraits.py -- [stills] [export]

PG_A04's easel portrait (stills/g1/ref/A04_easel_portrait.png): a carved gilt frame on the ledge of a big walnut easel,
the mast showing over the crest. The grey box (PortraitGalleryBuilder.Workshop): "PG standing portraits" closes the
floor from wall to wall, x -10 .. 10, z 46 .. 49, 7 m tall, cannot be held; three portraits face south on it at x -6.5,
0, 6.5 (5.6 m wide). The builder keeps that block's collider; this model is what is seen.

The frame is the user's gilt frame (test_src/pg_user_frame_1212.glb, the one the carried frames use and the user
confirmed), cut and lofted the same way (pg_g1_carried_frame: its ornaments at one scale, clean rails between them), at
ORN 4.5 (chunky, as the sheet) round a 5.2 x 4.1 m canvas: 6.32 m across, so the three stand almost edge to edge
over the 20 m. The canvases are
the landscapes of the canvas atlas: the palace (west), the royal family (middle, as the sheet), the equestrian king
(east). Each stands on its easel's ledge 1.2 m up, the crest at 6.7 m, the mast to 7 m. The easel stands inside the
block: two tall legs splayed behind the frame up to the mast, the ledge in front on two splayed feet with a bolted
crossbar (the sheet's lower half; 1.2 m, too low for a piece to go under), a rear leg
reaching back to the block's north face (z 48.8) - the back of the block, seen from the gallery, is the easels' backs
and the canvases' linen with their stretchers.

Slots: gold (frames), canvas (paintings and linen, the atlas), walnut (easels), iron (bolts). One model in the section's
frame (Models/g1/pg_g1_standing_portraits.fbx); PortraitGalleryDressing.Floor.cs covers "PG standing portraits" and the
three "PG standing portrait" pictures.
"""
import math, os, sys
import bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k                 # noqa: E402
import pg_top_lighten  # noqa: E402  (12-13: pg-top's lightening, pg_top_lighten.LIGHT, applied at k.export)
pg_top_lighten.install(k)
import pg_canvas                   # noqa: E402
import pg_g1_carried_frame as cf   # noqa: E402

REF = os.path.join(HERE, "stills", "g1", "ref", "A04_easel_portrait.png")
OUT_BLEND = os.path.join(HERE, "pg_g1_standing_portraits.blend")

# PortraitGalleryBuilder: StandZ0 46, StandZ1 49, StandH 7; the portraits at x -6.5, 0, 6.5, 5.6 wide
FACE_Z, BACK_Z, BLOCK_H = 46.0, 49.0, 7.0
PORTRAITS = ((-6.5, "palace"), (0.0, "royal_family"), (6.5, "equestrian"))
CANVAS_W, CANVAS_H = 5.2, 4.1
ORN = 4.5                          # the carving's one scale (the carried frames: 2.0): chunky at 7 m, as the sheet
LEDGE = 1.2                        # the frame's foot, on the easel's ledge (the sheet's: a fifth up; too low to crawl under)
FRAME_FRONT = FACE_Z - .03         # the frame's face, just ahead of the block's (pieces never reach it)
TARGET_TRIS = 16000
WOOD_W, WOOD_D = .3, .2            # the easel's timbers


def frame_gilt():
    """The user's frame at ORN, its opening CANVAS_W x CANVAS_H, centred on x 0, the opening's foot at LEDGE + its
    bottom carving; in Blender's xz plane facing -y (its back towards +y). Returns (object, opening z0, z1, back y)."""
    cf.ORN, cf.DEPTH = ORN, ORN
    xo, _ = cf._image(cf.X_KNOTS, cf.X_ORN, 0.0, cf.SRC_HOLE_X, CANVAS_W / 2)
    z0 = LEDGE + cf.SRC_HOLE_Z[0] * ORN                       # the opening's foot (inside the first carving)
    zo, _ = cf._image(cf.Z_KNOTS, cf.Z_ORN, LEDGE, cf.SRC_HOLE_Z[1], z0 + CANVAS_H)
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.gltf(filepath=cf.SRC)
    new = [o for o in bpy.context.scene.objects if o not in before]
    src = next(o for o in new if o.type == "MESH")
    me = src.data
    me.transform(src.matrix_world)
    for o in new:
        if o is not src:
            bpy.data.objects.remove(o)
    src.parent = None
    src.matrix_world = Matrix()
    sbm = bmesh.new()
    sbm.from_mesh(me)
    bmesh.ops.remove_doubles(sbm, verts=sbm.verts, dist=1e-5)
    holes = bmesh.ops.holes_fill(sbm, edges=[e for e in sbm.edges if e.is_boundary], sides=0)["faces"]
    bmesh.ops.triangulate(sbm, faces=holes)
    bmesh.ops.recalc_face_normals(sbm, faces=sbm.faces[:])
    tree = BVHTree.FromBMesh(sbm)
    rails = cf._rails(tree, xo, zo)                 # laid out as the carried frame's: (depth, across, up)
    for v in rails.verts:                           # -> (across, depth, up): a mirror, so the faces turn back out
        v.co = Vector((v.co.y, v.co.x, v.co.z))
    bmesh.ops.reverse_faces(rails, faces=rails.faces[:])
    for x in (cf.X_KNOTS[1], cf.X_KNOTS[2]):
        for sgn in (-1, 1):
            geom = sbm.verts[:] + sbm.edges[:] + sbm.faces[:]
            bmesh.ops.bisect_plane(sbm, geom=geom, plane_co=(sgn * x, 0, 0), plane_no=(1, 0, 0))
    for z in cf.Z_KNOTS[1:5]:
        geom = sbm.verts[:] + sbm.edges[:] + sbm.faces[:]
        bmesh.ops.bisect_plane(sbm, geom=geom, plane_co=(0, 0, z), plane_no=(0, 0, 1))
    XK, ZK, HX, HZ = cf.X_KNOTS, cf.Z_KNOTS, cf.SRC_HOLE_X, cf.SRC_HOLE_Z
    plain = lambda co: ((XK[1] < abs(co.x) < XK[2] and (co.z < HZ[0] + .01 or co.z > HZ[1] - .01))
                        or (abs(co.x) > HX - .01 and any(ZK[i] < co.z < ZK[i + 1] for i in (1, 3))))
    bmesh.ops.delete(sbm, geom=[f for f in sbm.faces if plain(f.calc_center_median())], context="FACES")
    bmesh.ops.delete(sbm, geom=[v for v in sbm.verts if not v.link_faces], context="VERTS")
    for v in sbm.verts:
        x, y, z = v.co
        v.co = Vector((math.copysign(float(np.interp(abs(x), XK, xo)), x), y * ORN, float(np.interp(z, ZK, zo))))
    sbm.to_mesh(me)
    sbm.free()
    me.update()
    if me.has_custom_normals:
        bpy.context.view_layer.objects.active = src
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    ratio = min(1.0, TARGET_TRIS / max(1, sum(len(p.vertices) - 2 for p in me.polygons)))
    dm = src.modifiers.new("decimate", "DECIMATE")
    dm.ratio = ratio
    bpy.context.view_layer.objects.active = src
    bpy.ops.object.modifier_apply(modifier=dm.name)
    jbm = bmesh.new()
    jbm.from_mesh(me)
    jbm.from_mesh(_mesh_of(rails))
    edge = [v for v in jbm.verts if v.is_boundary]
    bmesh.ops.remove_doubles(jbm, verts=edge, dist=.03)
    bmesh.ops.recalc_face_normals(jbm, faces=jbm.faces[:])
    print("JOINS: %d open edges left" % sum(e.is_boundary for e in jbm.edges))
    jbm.to_mesh(me)
    jbm.free()
    me.update()
    me.materials.clear()
    me.materials.append(k.slot("gold"))
    for p in me.polygons:
        p.use_smooth = True
    ys = [v.co.y for v in me.vertices]
    zs = [v.co.z for v in me.vertices]
    xs = [v.co.x for v in me.vertices]
    print("FRAME %.2f m across, %.2f .. %.2f m up, %.2f .. %.2f deep, %d tris" %
          (max(xs) - min(xs), min(zs), max(zs), min(ys), max(ys), k.tris([src])))
    return src, z0, z0 + CANVAS_H, min(ys), max(ys)


def _mesh_of(bm):
    m = bpy.data.meshes.new("tmp")
    bm.to_mesh(m)
    bm.free()
    return m


def beam(bm, p0, p1, w, d, up=Vector((0, 0, 1)), mat=0):
    """A timber from p0 to p1, w wide (across `up` x the length) and d deep."""
    p0, p1 = Vector(p0), Vector(p1)
    ax = (p1 - p0).normalized()
    side = ax.cross(up)
    if side.length < 1e-4:
        side = ax.cross(Vector((0, 1, 0)))
    side.normalize()
    dep = side.cross(ax).normalized()
    vs = []
    for p in (p0, p1):
        for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            vs.append(bm.verts.new(p + side * a * w / 2 + dep * b * d / 2))
    lo, hi = vs[:4], vs[4:]
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((lo[i], lo[j], hi[j], hi[i])).material_index = mat
    bm.faces.new(lo[::-1]).material_index = mat
    bm.faces.new(hi).material_index = mat


def bolt(bm, at, normal, r=.045):
    """An iron bolt head: a short round boss on a face."""
    got = bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=r, radius2=r * .8, depth=.03,
                                matrix=Matrix.Translation(Vector(at) + Vector(normal) * .015)
                                @ Vector((0, 0, 1)).rotation_difference(Vector(normal)).to_matrix().to_4x4())
    for f in {f for v in got["verts"] for f in v.link_faces}:
        f.material_index = 1
        f.smooth = True


def easel(cx, back_y, col, name):
    """The walnut easel behind a frame centred on cx (the frame's back at back_y)."""
    bm = bmesh.new()
    my = back_y + .05 + WOOD_D / 2                   # the mast's middle, just behind the frame
    beam(bm, (cx, my + .12, 0), (cx, my, BLOCK_H - .05), WOOD_W, WOOD_D)                     # the mast
    beam(bm, (cx, my - .02, BLOCK_H - .05), (cx, my - .02, BLOCK_H), WOOD_W * 1.25, WOOD_D * 1.25)   # its cap
    top = Vector((0, my, BLOCK_H - .9))
    for s in (-1, 1):                                 # the front legs: splayed, behind the frame, the ledge on them
        beam(bm, (cx + s * 2.5, my + .02, 0), (cx + s * .38, my, top.z), WOOD_W, WOOD_D)
    beam(bm, (cx, my + .1, top.z + .2), (cx, BACK_Z - .25, 0), WOOD_W, WOOD_D)                # the rear leg
    beam(bm, (cx, my + .15, 2.6), (cx, my + .15 + (BACK_Z - .25 - my) * .62, 2.6), WOOD_W * .8, WOOD_D * .8)   # its brace
    # the ledge the frame stands on: a deep board, its lip in front of the frame, on two brackets
    ly0, ly1 = FRAME_FRONT - .14, my + .05
    r = bmesh.ops.create_cube(bm, size=1.0)
    for v in r["verts"]:
        v.co = Vector((cx + v.co.x * (CANVAS_W * 1.02), (ly0 + ly1) / 2 + v.co.y * (ly1 - ly0), LEDGE - .14 + v.co.z * .28))
    lip = bmesh.ops.create_cube(bm, size=1.0)
    for v in lip["verts"]:
        v.co = Vector((cx + v.co.x * (CANVAS_W * 1.02), ly0 + .05 + v.co.y * .1, LEDGE + .06 + v.co.z * .12))
    # under the ledge, as the sheet's: two splayed feet in front and a crossbar between them, bolted
    fy = ly0 + .18
    foot = lambda s_, z: cx + s_ * (1.75 + (2.35 - 1.75) * (1 - z / (LEDGE - .28)))
    for s_ in (-1, 1):
        beam(bm, (foot(s_, LEDGE - .28), fy, LEDGE - .28), (foot(s_, 0.0), fy, 0), WOOD_W, WOOD_D)
    zc = .45
    r = bmesh.ops.create_cube(bm, size=1.0)
    for v in r["verts"]:
        v.co = Vector((cx + v.co.x * (2 * (foot(1, zc) - cx) + .3), fy - WOOD_D / 2 - .07 + v.co.y * .14, zc + v.co.z * .22))
    for f in bm.faces:
        f.smooth = False
    for s_ in (-1, 1):
        bolt(bm, (cx + s_ * CANVAS_W * .42, ly0 - .001, LEDGE - .06), (0, -1, 0), r=.06)
        bolt(bm, (foot(s_, zc) - s_ * .02, fy - WOOD_D / 2 - .14 - .001, zc), (0, -1, 0))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])      # every timber's faces outward (beam() winds by direction)
    ob = k.new_object(name, bm, col, slots=("walnut", "iron"))
    k.bevel(ob, width=.025, segments=2, angle=30)
    k.apply_modifiers(ob)
    k.surface_uvs(ob)
    return ob


def canvas(cx, picture, z0, z1, back_y, col, name):
    """The painting in the opening (facing south) and its linen back with the stretcher (facing north)."""
    hw = CANVAS_W / 2 + .05
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    y = FRAME_FRONT + .12
    vs = [bm.verts.new((cx + x, y, z)) for x, z in ((-hw, z0 - .05), (hw, z0 - .05), (hw, z1 + .05), (-hw, z1 + .05))]
    f = bm.faces.new(vs)
    aspect = (2 * hw) / (z1 - z0 + .1)
    for l in f.loops:
        s, t = (l.vert.co.x - cx + hw) / (2 * hw), (l.vert.co.z - z0 + .05) / (z1 - z0 + .1)
        l[uv].uv = pg_canvas.uv(picture, aspect, s, t)
    # the back: linen over the whole opening, facing north
    yb = back_y - .02
    vs = [bm.verts.new((cx + x, yb, z)) for x, z in ((hw, z0 - .05), (-hw, z0 - .05), (-hw, z1 + .05), (hw, z1 + .05))]
    f = bm.faces.new(vs)
    for l in f.loops:
        s, t = (cx + hw - l.vert.co.x) / (2 * hw), (l.vert.co.z - z0 + .05) / (z1 - z0 + .1)
        l[uv].uv = pg_canvas.uv("linen", 1.0, .1 + .8 * s, .1 + .8 * t)
    for f in bm.faces:
        f.normal_update()
    cv = k.new_object(name, bm, col, slots=("canvas",))
    # the stretcher on the back: a rim and a cross (walnut), seen from the gallery
    sb = bmesh.new()
    t, d = .16, .07
    yy = yb + d / 2
    for (x0, x1, za, zb) in ((-hw, hw, z0 - .05, z0 - .05 + t), (-hw, hw, z1 + .05 - t, z1 + .05),
                             (-hw, -hw + t, z0, z1), (hw - t, hw, z0, z1), (-t / 2, t / 2, z0, z1),
                             (-hw, hw, (z0 + z1) / 2 - t / 2, (z0 + z1) / 2 + t / 2)):
        r = bmesh.ops.create_cube(sb, size=1.0)
        for v in r["verts"]:
            v.co = Vector((cx + (x0 + x1) / 2 + v.co.x * (x1 - x0), yy + v.co.y * d, (za + zb) / 2 + v.co.z * (zb - za)))
    st = k.new_object(name + " stretcher", sb, col, slots=("walnut",))
    k.bevel(st, width=.015, segments=2, angle=30)
    k.apply_modifiers(st)
    k.surface_uvs(st)
    return cv, st


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new("PG standing portraits")
    bpy.context.scene.collection.children.link(col)
    gilt, z0, z1, fy0, fy1 = frame_gilt()
    shift = FRAME_FRONT - fy0                          # the frame's face onto FRAME_FRONT
    back_y = fy1 + shift
    made = []
    for i, (cx, pic) in enumerate(PORTRAITS):
        g = gilt.copy()
        g.data = gilt.data.copy()
        g.name = "PG standing portrait %d frame" % (i + 1)
        g.location = (cx, shift, 0)
        col.objects.link(g)
        k.surface_uvs(g, salt=i)
        cv, st = canvas(cx, pic, z0, z1, back_y, col, "PG standing portrait %d canvas" % (i + 1))
        ea = easel(cx, back_y, col, "PG standing portrait %d easel" % (i + 1))
        made += [g, cv, st, ea]
    bpy.data.objects.remove(gilt)
    print("OPENING %.2f .. %.2f m up; frame face %.2f, back %.2f (Unity z)" % (z0, z1, FRAME_FRONT, back_y))
    print("TRIS %d (a frame %d, an easel %d)" % (k.tris(made), k.tris(made[:1]), k.tris(made[3:4])))
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    return col, made


def _context():
    """Floor and the hall's side walls (stills only)."""
    bm = bmesh.new()
    for x0, x1, y0, y1, z0, z1 in ((-12, 12, 30, 60, -.1, 0), (-10.5, -10, 30, 60, 0, 12), (10, 10.5, 30, 60, 0, 12)):
        r = bmesh.ops.create_cube(bm, size=1.0)
        for v in r["verts"]:
            v.co = Vector(((x0 + x1) / 2 + v.co.x * (x1 - x0), (y0 + y1) / 2 + v.co.y * (y1 - y0), (z0 + z1) / 2 + v.co.z * (z1 - z0)))
    ob = k.new_object("context (still only)", bm, None, slots=("plaster",))
    k.surface_uvs(ob)


def stills(made):
    out = os.path.join(HERE, "stills", "g1", "parts")
    os.makedirs(out, exist_ok=True)
    k.preview_materials()
    cm = bpy.data.materials.new("preview canvas")          # the atlas on the canvases (stills only)
    nt = cm.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tx = nt.nodes.new("ShaderNodeTexImage")
    tx.image = bpy.data.images.load(pg_canvas.ATLAS)
    nt.links.new(tx.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = .7
    for o in made:
        if o.name.endswith("canvas"):
            o.data.materials[0] = cm
    sc, cam = k.still_setup(900, 1100, lens=50)
    # the middle one alone, as the sheet
    mid = [o for o in made if " 2 " in o.name]
    for o in made:
        o.hide_render = o not in mid
    k.aim(cam, (0, 46, 3.6), 12, 6, 15)
    tmp = os.path.join(out, "_tmp.png")
    sc.render.filepath = tmp
    bpy.ops.render.render(write_still=True)
    k.compare(REF, tmp, os.path.join(out, "standing_compare.png"))
    os.remove(tmp)
    for o in made:
        o.hide_render = False
    _context()
    k.preview_materials()
    sc, cam = k.still_setup(1400, 800, lens=35)
    k.aim(cam, (0, 46, 3.4), 0, 6, 16)                 # from the last crates' north side
    sc.render.filepath = os.path.join(out, "standing_row.png")
    bpy.ops.render.render(write_still=True)
    k.aim(cam, (-3.3, 46, 1.2), -20, 10, 6.5)          # the foot: ledge, feet, crossbar
    sc.render.filepath = os.path.join(out, "standing_foot.png")
    bpy.ops.render.render(write_still=True)
    k.aim(cam, (0, 48, 3.2), 180, 18, 16)              # the backs, from the gallery
    sc.render.filepath = os.path.join(out, "standing_back.png")
    bpy.ops.render.render(write_still=True)
    print("STILLS", out)


def main(args):
    col, made = build()
    if "export" in args:                 # before the stills: they swap the canvases' material for a preview
        k.export(col.name, "pg_g1_standing_portraits", "g1")
    if "stills" in args:
        stills(made)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
