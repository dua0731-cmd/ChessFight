"""Royal portrait gallery G1: the carried frame (the G0 test piece; pg-floor, 2026-12-11).

    blender -b --factory-startup --python pg_g1_carried_frame.py -- [stills] [export]

The user's Tripo model of PG_A05's ornate frame (test_src/pg_user_tripo_1211.glb, 29,194 triangles, 1.0 x 0.66 m; the
user: "이걸 써") fitted onto the grey box's carried frame (PortraitGalleryBuilder.CarriedFrames: bars 0.15 m, 3.6 m across
the lane, 1.6 m tall from 0.03 m; the opening 3.3 x 1.3 m): the carving keeps its own proportions (one scale, ORN) and
only the plain stretches of the rails between the ornaments grow, so the scrolls are not smeared. The frame stands
across the lane (Blender y = Unity z), moving east (+x); two knight workers (pg_people_split, the user's Tripo people)
hold it at its ends, where the grey box's workers stand (|z| 2.1).

The gilt is the library's PG_Gold on metre UVs (the frames hung on the walls are the same gold). The model is written in
the frame's own grey-box object ("PG carried frame 1-1": every one of the nine shares the model) to
Resources/PortraitGallery/Models/g1/pg_carried_frame.fbx; PortraitGalleryDressing.Floor.cs hangs it on all nine.
"""
import math, os, sys
import bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k   # noqa: E402
import pg_top_lighten  # noqa: E402  (12-13: pg-top's lightening, pg_top_lighten.LIGHT, applied at k.export)
pg_top_lighten.install(k)

# the user's second frame (12-12, "이걸 써"; the first, test_src/pg_user_tripo_1211.glb, is no longer used)
SRC = os.path.join(HERE, "test_src", "pg_user_frame_1212.glb")
PEOPLE = os.path.join(HERE, "people_src", "pg_people_split.blend")
A05 = os.path.join(k.ROOT, "Docs", "PawnRush", "ConceptArt", "PortraitGalleryAssets", "AssetRefs", "PG_A05_carried_frame.png")
OUT_BLEND = os.path.join(HERE, "pg_g1_carried_frame.blend")

# the grey box (PortraitGalleryMovers.T): FrameW 3.6, FrameH 1.6, FrameLow .03, FrameBar .15
LOW, BAR, W, H = .03, .15, 3.6, 1.6
# The carving's one scale (source metres -> game metres). Fitted to the grey box's 15 cm bars the carving was too thin
# to read (the user 12-12: "장식이 잘 보이게 해 테가 지금 얇아"), so the frame keeps the grey box's opening width and top
# and grows outward from them: rails ~0.26 m wide, the crest and the corner scrolls 2x the source.
ORN = 2.0
DEPTH = 2.0                    # front to back (the source is 12.4 cm thick): 0.25 m
# source landmarks (ray-cast on the model, front view): hole x +-.376, z .132 .. .462; outer x +-.5, z 0 .. .641
SRC_HOLE_X, SRC_HOLE_Z = .376, (.132, .462)
OUT_X, TOP_Z = .5, .641
# Source zones: across (|x|) the crest and the bottom ornament reach .22, the corner scrolls start at .29; up (z) the
# bottom corners' scrolls reach .17, the side cartouche is .215 .. .36, the top corners come down to .43. Ornament zones
# keep ORN; the plain stretches between them are laid onto a clean rail swept from the source's own section (stretching
# Tripo's few centimetres many times over drew its waviness as streaks).
X_KNOTS, X_ORN = (0.0, .22, .29, OUT_X), (True, False, True)
Z_KNOTS, Z_ORN = (0.0, .17, .215, .36, .43, TOP_Z), (True, False, True, False, True)
TARGET_TRIS = 14000
WORKER_Z = 2.1                 # the grey box's workers: |z| = half + (lane - half) / 2
SECTION_N = 28


def _image(knots, flags, anchor, at, value):
    """Knot images: ORN on flagged segments, the free ones stretched so that source `at` lands on `value`."""
    fixed = free = 0.0
    for i in range(len(knots) - 1):
        lo, hi = knots[i], min(knots[i + 1], at)
        if hi <= lo:
            break
        if flags[i]:
            fixed += (hi - lo) * ORN
        else:
            free += hi - lo
    stretch = (value - anchor - fixed) / free
    out = [anchor]
    for i in range(len(knots) - 1):
        out.append(out[-1] + (knots[i + 1] - knots[i]) * (ORN if flags[i] else stretch))
    return out, stretch


def _maps():
    xo, sx = _image(X_KNOTS, X_ORN, 0.0, SRC_HOLE_X, W / 2 - BAR)          # the hole's edge on the posts' inside
    zo, sz = _image(Z_KNOTS, Z_ORN, LOW, SRC_HOLE_Z[1], LOW + H - BAR)     # the foot on LOW, the hole's top on the bar
    return xo, sx, zo, sz


def _section(tree, axis, at, c0, c1):
    """The rail's section where it is plain: depth (front, back) against the cross coordinate c in c0..c1, the median of
    five cuts about `at` along the rail. axis 'x': a top / bottom rail (cut at x = at, c = z); 'z': a side (c = x)."""
    rows = []
    for d in (-.012, -.006, 0, .006, .012):
        row = []
        for c in np.linspace(c0, c1, SECTION_N):
            if axis == "x":
                p0, p1 = Vector((at + d, -1, c)), Vector((at + d, 1, c))
            else:
                p0, p1 = Vector((c, -1, at + d)), Vector((c, 1, at + d))
            f = tree.ray_cast(p0, Vector((0, 1, 0)), 3)[0]
            bk = tree.ray_cast(p1, Vector((0, -1, 0)), 3)[0]
            row.append((f.y, bk.y) if f is not None and bk is not None else (np.nan, np.nan))
        rows.append(row)
    sec = np.nanmedian(np.array(rows, float), 0)
    cs = np.linspace(c0, c1, SECTION_N)
    ok = ~np.isnan(sec[:, 0])
    return cs[ok], sec[ok]


def _end_section(tree, axis, at, c0, c1, n=SECTION_N):
    """The source's section right at a cut (one ray pair per sample): [(c, front, back) or None]. axis 'x': a top /
    bottom rail cut at x = at (c = z); 'z': a side cut at z = at (c = x)."""
    out = []
    for c in np.linspace(c0, c1, n):
        p0, p1 = (Vector((at, -1, c)), Vector((at, 1, c))) if axis == "x" else (Vector((c, -1, at)), Vector((c, 1, at)))
        f = tree.ray_cast(p0, Vector((0, 1, 0)), 3)[0]
        bk = tree.ray_cast(p1, Vector((0, -1, 0)), 3)[0]
        out.append((c, f.y, bk.y) if f is not None and bk is not None else None)
    return out


def _loft(bm, sec_a, sec_b, place, a, b, steps=8):
    """A clean rail between two cuts: the section at `a` turning evenly into the section at `b` (both measured on the
    source where the ornaments are cut, so the rail meets each ornament in its own shape). place(depth, c, along)."""
    keep = [i for i in range(len(sec_a)) if sec_a[i] and sec_b[i]]
    rings = []
    for t in range(steps + 1):
        u = t / steps
        along = a + (b - a) * u
        pts = []
        for i in keep:                                   # front, along c
            ca, fa, _ = sec_a[i]; cb, fb, _ = sec_b[i]
            pts.append(place(fa + (fb - fa) * u, ca, along))
        for i in reversed(keep):                         # back, back along c
            ca, _, ba = sec_a[i]; cb, _, bb = sec_b[i]
            pts.append(place(ba + (bb - ba) * u, ca, along))
        rings.append([bm.verts.new(q) for q in pts])
    n = len(rings[0])
    for r0, r1 in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((r0[i], r0[j], r1[j], r1[i]))


def _rails(tree, xo, zo, ext=0.0, inset=.0005):
    """The plain stretches, lofted from cut to cut: the top and bottom rails (both halves), the four side stretches."""
    bm = bmesh.new()
    zmap = lambda z: float(np.interp(z, Z_KNOTS, zo))
    xmap = lambda x: float(np.interp(abs(x), X_KNOTS, xo))
    x0, x1 = X_KNOTS[1], X_KNOTS[2]
    for c0, c1 in ((-.005, SRC_HOLE_Z[0] + .004), (SRC_HOLE_Z[1] - .004, TOP_Z + .005)):     # bottom rail, top rail
        sa = _end_section(tree, "x", x0 + inset, c0, c1)
        sb = _end_section(tree, "x", x1 - inset, c0, c1)
        for side in (-1, 1):
            _loft(bm, sa, sb, lambda d, c, y: Vector((d * DEPTH, y, zmap(c))),
                  side * (xo[1] - ext), side * (xo[2] + ext))
    for i in (1, 3):
        z0, z1 = Z_KNOTS[i], Z_KNOTS[i + 1]
        sa = _end_section(tree, "z", z0 + inset, -OUT_X - .005, -(SRC_HOLE_X - .004))
        sb = _end_section(tree, "z", z1 - inset, -OUT_X - .005, -(SRC_HOLE_X - .004))
        for side in (-1, 1):
            _loft(bm, sa, sb, lambda d, c, z, side=side: Vector((d * DEPTH, -side * xmap(c), z)),
                  zo[i] - ext, zo[i + 1] + ext)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def _facing(ob):
    """The person's forward in its own frame: where the hands are (the vertices at hand height, away from the body)."""
    vs = [v.co for v in ob.data.vertices]
    zmax = max(v.z for v in vs)
    mid = sum((v for v in vs), Vector()) / len(vs)
    hand = [v for v in vs if .45 * zmax < v.z < .6 * zmax]
    c = sum(hand, Vector()) / len(hand)
    d = Vector((c.x - mid.x, c.y - mid.y, 0))
    return d.normalized()


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new("PG carried frame")
    bpy.context.scene.collection.children.link(col)
    bpy.ops.import_scene.gltf(filepath=SRC)
    src = next(o for o in bpy.context.scene.objects if o.type == "MESH")
    me = src.data
    me.transform(src.matrix_world)
    for o in list(bpy.context.scene.objects):
        if o is not src:
            bpy.data.objects.remove(o)
    src.parent = None
    src.matrix_world = Matrix()
    xo, sx, zo, sz = _maps()
    print("FIT across: plain stretch x%.2f, outer half %.3f m; up: plain stretch x%.2f, %.3f .. %.3f m" %
          (sx, xo[-1], sz, zo[0], zo[-1]))
    from mathutils.bvhtree import BVHTree
    sbm = bmesh.new()
    sbm.from_mesh(me)
    # Tripo splits its vertices along every UV seam (4,330 open edges, 70 pieces): weld them first, or the decimation
    # tears the carving along the seams; its stored normals no longer fit once it is reshaped, so they go too.
    bmesh.ops.remove_doubles(sbm, verts=sbm.verts, dist=1e-5)
    holes = bmesh.ops.holes_fill(sbm, edges=[e for e in sbm.edges if e.is_boundary], sides=0)["faces"]
    bmesh.ops.triangulate(sbm, faces=holes)
    bmesh.ops.recalc_face_normals(sbm, faces=sbm.faces[:])
    tree = BVHTree.FromBMesh(sbm)
    rails = _rails(tree, xo, zo)
    # Cut the ornaments out at every zone border (plane cuts) and drop the plain stretches between them: nothing of the
    # Tripo mesh is stretched, every ornament keeps its own shape at one scale; the rails come in clean between them.
    for x in (X_KNOTS[1], X_KNOTS[2]):
        for sgn in (-1, 1):
            geom = sbm.verts[:] + sbm.edges[:] + sbm.faces[:]
            bmesh.ops.bisect_plane(sbm, geom=geom, plane_co=(sgn * x, 0, 0), plane_no=(1, 0, 0))
    for z in Z_KNOTS[1:5]:
        geom = sbm.verts[:] + sbm.edges[:] + sbm.faces[:]
        bmesh.ops.bisect_plane(sbm, geom=geom, plane_co=(0, 0, z), plane_no=(0, 0, 1))
    plain = lambda co: ((X_KNOTS[1] < abs(co.x) < X_KNOTS[2] and (co.z < SRC_HOLE_Z[0] + .01 or co.z > SRC_HOLE_Z[1] - .01))
                        or (abs(co.x) > SRC_HOLE_X - .01 and any(Z_KNOTS[i] < co.z < Z_KNOTS[i + 1] for i in (1, 3))))
    gone = [f for f in sbm.faces if plain(f.calc_center_median())]
    bmesh.ops.delete(sbm, geom=gone, context="FACES")
    bmesh.ops.delete(sbm, geom=[v for v in sbm.verts if not v.link_faces], context="VERTS")
    for v in sbm.verts:
        x, y, z = v.co
        # Blender: x = Unity x (the way it moves, the frame's thickness), y = Unity z (across the lane), z up
        v.co = Vector((y * DEPTH, math.copysign(float(np.interp(abs(x), X_KNOTS, xo)), x), float(np.interp(z, Z_KNOTS, zo))))
    # (x, y, z) -> (y, x', z) is a mirror: turn every face back out, or Unity (back faces culled) draws it inside out
    bmesh.ops.reverse_faces(sbm, faces=sbm.faces[:])
    sbm.to_mesh(me)
    sbm.free()
    me.update()
    if me.has_custom_normals:
        bpy.context.view_layer.objects.active = src
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    print("CUT %d plain faces out; ornaments %d tris" % (len(gone), sum(len(p.vertices) - 2 for p in me.polygons)))
    # down to the budget (nine of them in the hall)
    ratio = min(1.0, TARGET_TRIS / max(1, sum(len(p.vertices) - 2 for p in me.polygons)))
    dm = src.modifiers.new("decimate", "DECIMATE")
    dm.ratio = ratio
    bpy.context.view_layer.objects.active = src
    bpy.ops.object.modifier_apply(modifier=dm.name)
    rail_me = bpy.data.meshes.new("rails")
    rails.to_mesh(rail_me)
    rails.free()
    rail = bpy.data.objects.new("rails", rail_me)
    bpy.context.scene.collection.objects.link(rail)
    bpy.ops.object.select_all(action="DESELECT")
    rail.select_set(True)
    src.select_set(True)
    bpy.context.view_layer.objects.active = src
    bpy.ops.object.join()
    # Close the joins: each rail end's open ring snaps onto the ornament's cut edge it meets (they were measured on the
    # same plane), so no step or crack shows where a rail meets an ornament.
    jbm = bmesh.new()
    jbm.from_mesh(me)
    edge = [v for v in jbm.verts if v.is_boundary]
    bmesh.ops.remove_doubles(jbm, verts=edge, dist=.02)
    bmesh.ops.recalc_face_normals(jbm, faces=jbm.faces[:])
    print("JOINS: %d open edges left" % sum(e.is_boundary for e in jbm.edges))
    jbm.to_mesh(me)
    jbm.free()
    me.update()
    src.name = "PG carried frame gilt"
    for c in src.users_collection:
        c.objects.unlink(src)
    col.objects.link(src)
    me.materials.clear()
    me.materials.append(k.slot("gold"))
    for p in me.polygons:
        p.use_smooth = True
    k.surface_uvs(src)
    # the two knight workers at its ends, facing it
    with bpy.data.libraries.load(PEOPLE) as (data_from, data_to):
        data_to.objects = ["PG person knight worker"]
    knight = data_to.objects[0]
    knight.data.materials.clear()
    knight.data.materials.append(k.slot("people"))
    workers = []
    fwd = Vector((0, -1, 0))                                       # the people face -y (the A13 sheet's view)
    base = math.atan2(fwd.y, fwd.x)
    print("KNIGHT forward", tuple(round(c, 2) for c in fwd))
    for s in (-1, 1):
        w = knight.copy()
        w.name = "PG carried frame worker %s" % ("south" if s < 0 else "north")
        col.objects.link(w)
        w.parent = None
        want = -math.pi / 2 if s > 0 else math.pi / 2              # each looks at the frame (towards y = 0)
        w.matrix_world = Matrix.Translation((0, s * WORKER_Z, 0)) @ Matrix.Rotation(want - base, 4, "Z")
        workers.append(w)
    print("TRIS frame %d, workers %d each" % (k.tris([src]), k.tris(workers[:1])))
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    return col, src, workers


def stills(src, workers):
    out = os.path.join(HERE, "stills", "g1", "parts")
    os.makedirs(out, exist_ok=True)
    k.preview_materials()
    _cull_like_unity()
    m = k.slot("people")
    nt = m.node_tree
    p = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = bpy.data.images.load(os.path.join(HERE, "people_src", "pg_people_basecolor.png"))
    nt.links.new(t.outputs["Color"], p.inputs["Base Color"])
    sc, cam = k.still_setup(1300, 760, lens=60)
    for w in workers:
        w.hide_render = True
    k.aim(cam, (0, 0, .85), -90, 6, 9.2)       # the frame alone, from the east (its face), as the sheet
    tmp = os.path.join(out, "_tmp.png")
    sc.render.filepath = tmp
    bpy.ops.render.render(write_still=True)
    k.compare(A05, tmp, os.path.join(out, "carried_frame_compare.png"))
    os.remove(tmp)
    for w in workers:
        w.hide_render = False
    k.aim(cam, (0, 0, .95), -62, 14, 10.5)
    sc.render.filepath = os.path.join(out, "carried_frame_carriers.png")
    bpy.ops.render.render(write_still=True)
    k.aim(cam, (0, -1.3, 1.2), -105, 8, 4.2)
    sc.render.filepath = os.path.join(out, "carried_frame_close.png")
    bpy.ops.render.render(write_still=True)
    print("STILLS", out)


def closeups(src, workers):
    """Every ornament up close, front and back and edge-on, to look for broken carving."""
    out = os.path.join(HERE, "stills", "g1", "parts", "cf_cu")
    os.makedirs(out, exist_ok=True)
    k.preview_materials()
    _cull_like_unity()
    for w in workers:
        w.hide_render = True
    sc, cam = k.still_setup(640, 480, lens=60)
    xo, _, zo, _ = _maps()
    top, foot, edge = zo[-1] - .12, zo[0] + .1, xo[-1] - .12
    spots = [("crest", (0, 0, top), 1.6), ("corner_top", (0, -edge, top - .05), 1.3),
             ("corner_bottom", (0, -edge, foot + .05), 1.3), ("bottom", (0, 0, foot), 1.6),
             ("side", (0, -xo[-1] + .1, (zo[2] + zo[3]) / 2), 1.3),
             ("joint_top", (0, -xo[1], top - .05), 1.0), ("joint_side", (0, -xo[-1] + .1, zo[4]), 1.0)]
    files = []
    for name, at, dist in spots:
        for view, yaw, pitch in (("front", -90, 5), ("oblique", -40, 20), ("back", 90, 5)):
            k.aim(cam, at, yaw, pitch, dist)
            f = os.path.join(out, "%s_%s.png" % (name, view))
            sc.render.filepath = f
            bpy.ops.render.render(write_still=True)
            files.append(f)
    print("CLOSEUPS", out, len(files))


def _cull_like_unity():
    """Back faces not drawn, as in Unity: a face turned the wrong way shows as a hole in the stills too."""
    for m in bpy.data.materials:
        m.use_backface_culling = True


def main(args):
    col, src, workers = build()
    if "stills" in args or "closeups" in args:
        k.preview_materials()
        _cull_like_unity()
    if "stills" in args:
        stills(src, workers)
    if "closeups" in args:
        closeups(src, workers)
    if "export" in args:
        # built about the origin, already in the frame's own space (the grey box's root has no turn): no frame name,
        # or k.export takes "PG carried frame 1-1"'s place off a second time and the model hangs out in the void (12-12)
        k.export(col.name, "pg_carried_frame", "g1")


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
