"""R1001 the dial hammer's dial remodelled as a round vault door with a spoked handle wheel (sheet D2,
Docs/PawnRush/ConceptArt/R1000_VaultDialSheets/AssetRefs/RV_D2_vault_door_wheel.png; the user 12-04: "D2로 ... 왕관
장식은 지워주고" - the sheet's crown on the hub is left out).

    blender -b --factory-startup --python rv_d2_vault_dial_model.py -- [stills] [export]

The hammer head, axle and cranks are the shipped ones: d2_src/rv_hammer_r984.fbx is rv_hammer.fbx as R984 left it (the
crank pinned into the head, the LOD pass done: "RV3 hammer head_LOD0..2"); its old dial levels are dropped and only
"RV3 dial" is built here. "export" makes the dial's levels the vault's way (rv_v4_lod.py -> BanquetHall/bh_lod.py: LOD1 /
LOD2 within 12 / 40 mm, LOD0 the mesh itself when a quarter is not to be had) and writes Assets/.../Bridge/rv_hammer.fbx
with the head's levels and the dial's, each "<name>_LOD<k>" (Unity's importer makes the LODGroup from those names).
Frame (rv_v3_bridge_model.py's): "RV hammer n"'s, Blender x = Unity x (the axle), y = Unity z, z = Unity y.
The dial is a disc along x at DIAL_X - its front face toward +x (the bridge), RoyalVaultRules.DialDiameter 7,
DialThick 0.8. Room round it: behind the back face the post's ball (0.5 round on the axle) spins 0.05 away, its collars
0.13, the shaft 0.25 - the back stays nearly flat (bolts 0.13 proud, only past r 2.5). In front the crank collars stand
1.4 away; the sheet's front reaches 0.6 at most.

"stills": stills/d2/d2_compare.png - the sheet over the render, the same three views (front, 3/4, side).
"""
import math, os, sys
import bpy, bmesh
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
os.environ.setdefault("RCY_ROOT", ROOT)
sys.path.insert(0, os.path.join(HERE, "..", "CarriageYardModels"))
import rcy_kit   # noqa: E402  (metre UVs, the kit's surface_uvs)
rcy_kit.RCY_UVS = True

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
HEAD_SRC = os.path.join(HERE, "d2_src", "rv_hammer_r984.fbx")
FBX_OUT = os.path.join(ROOT, "Assets", "Resources", "RoyalVault", "Models", "Bridge", "rv_hammer.fbx")
SHEET = os.path.join(ROOT, "Docs/PawnRush/ConceptArt/R1000_VaultDialSheets/AssetRefs/RV_D2_vault_door_wheel.png")

DIAL_X, DIAL_R, DIAL_T = -5.5, 3.5, .8
FACE = DIAL_X + DIAL_T / 2            # the front face (u = 0); u runs along +x
HOLE = .27                            # the axle (0.25 round) runs through

# slot name -> preview colour (linear), metallic, roughness (rv_kit.SLOTS' values; Unity draws its library material)
# (preview only: Unity draws its own RV_VaultGreen / RV_Gold - these are tuned to read like the sheet in the stills)
SLOTS = {"RV | vault_green": ((.004, .09, .022, 1), 0.0, .22), "RV | gold": ((.8, .5, .07, 1), 1.0, .2)}
GREEN, GOLD = 0, 1

# the sheet, measured (front view: 305 px = 3.5 m)
RIM_IN = 3.19          # the gold rim's inside edge on the face
BOLT_R, BOLTS = 2.94, 16
BAND_OUT, BAND_IN, RIVET_R, RIVETS = 2.51, 2.27, 2.39, 48
WHEEL_R, WHEEL_U, KNOB_R, KNOB, SPOKE = 1.84, .22, 1.93, .28, .19


# ------------------------------------------------------------------ mesh helpers
def lathe(bm, prof, segs, mats, closed=False, cap_end=False, at=Matrix.Identity(4), start=0.0):
    """Revolve prof [(r, u)] about the local x axis (u along x). mats: one material per profile segment (or one int).
    closed: the last point joins the first. cap_end: an n-gon over the last ring (its r small, a dome's top)."""
    n = len(prof)
    if isinstance(mats, int):
        mats = [mats] * n
    rings = []
    for r, u in prof:
        ring = []
        for i in range(segs):
            q = start + 2 * math.pi * i / segs
            ring.append(bm.verts.new(at @ Vector((u, r * math.cos(q), r * math.sin(q)))))
        rings.append(ring)
    pairs = [(j, j + 1) for j in range(n - 1)] + ([(n - 1, 0)] if closed else [])
    for j0, j1 in pairs:
        a, b = rings[j0], rings[j1]
        for i in range(segs):
            i1 = (i + 1) % segs
            f = bm.faces.new((a[i], a[i1], b[i1], b[i]))
            f.material_index = mats[j0]
    if cap_end:
        f = bm.faces.new(rings[-1])
        f.material_index = mats[-1]
    return rings


def place(u, r, q):
    """A frame at radius r, angle q on the dial, u in front of the face, its x along the dial's axis."""
    return Matrix.Translation((FACE + u, r * math.cos(q), r * math.sin(q)))


def dome(rad, height, base, steps):
    """(r, u) points of a dome from its rim at u = base up to its top (a tiny ring there for the cap)."""
    pts = []
    for s in range(steps + 1):
        t = math.radians(90 * s / steps)
        pts.append((max(rad * math.cos(t), rad * .06), base + height * math.sin(t)))
    return pts


def sphere(bm, centre, radius, useg, vseg, mat):
    sub = bmesh.ops.create_uvsphere(bm, u_segments=useg, v_segments=vseg, radius=radius,
                                    matrix=Matrix.Translation(centre))
    for v in sub["verts"]:
        for f in v.link_faces:
            f.material_index = mat


def cylinder(bm, p0, p1, radius, segs, mat, caps=False):
    d = (p1 - p0)
    rot = d.to_track_quat("X", "Y").to_matrix().to_4x4()
    lathe(bm, [(radius, 0.0), (radius, d.length)], segs, mat, at=Matrix.Translation(p0) @ rot)


# ------------------------------------------------------------------ the dial
def dial_mesh():
    bm = bmesh.new()
    T = DIAL_T
    # the body, one closed solid round the axle hole: the green back, the back gold lip, the green edge, the front gold
    # rim (a thick rounded band, a groove, a thinner inner band), the green face, the gold bore
    body = [(HOLE, -T), (3.15, -T), (3.2, -T - .04), (3.3, -T - .07), (3.44, -T - .06), (3.5, -T - .01), (3.5, -T + .06),
            (3.47, -T + .08), (3.47, -.1), (3.5, -.08), (3.5, .03), (3.48, .1), (3.42, .14), (3.35, .145), (3.32, .12),
            (3.3, .13), (3.24, .12), (3.2, .07), (RIM_IN, 0.0), (HOLE, 0.0)]
    mats = [GREEN, GOLD, GOLD, GOLD, GOLD, GOLD, GOLD, GREEN, GOLD, GOLD, GOLD, GOLD, GOLD, GOLD, GOLD, GOLD, GOLD, GOLD,
            GREEN, GOLD]
    lathe(bm, body, 96, mats, closed=True, at=Matrix.Translation((FACE, 0, 0)))

    # sixteen locking bolts just inside the rim: a washer ring, a polished dome
    bolt = [(.265, -.02), (.265, .03), (.25, .05), (.235, .045), (.225, .035), (.22, .04)] + dome(.215, .19, .04, 4)[1:]
    for i in range(BOLTS):
        q = 2 * math.pi * i / BOLTS
        lathe(bm, bolt, 12, GOLD, cap_end=True, at=place(0, BOLT_R, q))
    # the two thin gold bands (half-round) with a row of small rivets between them
    for R in (BAND_OUT, BAND_IN):
        lathe(bm, [(R + .045, -.01), (R + .045, .015), (R + .032, .045), (R, .056), (R - .032, .045), (R - .045, .015),
                   (R - .045, -.01)], 72, GOLD, at=Matrix.Translation((FACE, 0, 0)))
    for i in range(RIVETS):
        q = 2 * math.pi * (i + .5) / RIVETS
        lathe(bm, [(.06, -.01)] + dome(.055, .05, 0.0, 2), 6, GOLD, cap_end=True, at=place(0, RIVET_R, q))

    # the handle wheel: a rounded rim, six spokes from the hub, a ball grip where each spoke meets the rim
    ell = [(WHEEL_R + .17 * math.cos(2 * math.pi * k / 12), WHEEL_U + .13 * math.sin(2 * math.pi * k / 12)) for k in range(12)]
    lathe(bm, ell, 72, GOLD, closed=True, at=Matrix.Translation((FACE, 0, 0)))
    for i in range(6):
        q = math.radians(90 + 60 * i)
        dirv = Vector((0, math.cos(q), math.sin(q)))
        base = Vector((FACE + WHEEL_U, 0, 0))
        cylinder(bm, base + dirv * .55, base + dirv * (WHEEL_R - .05), SPOKE, 12, GOLD)
        # a collar where the spoke leaves the hub
        rot = Matrix.Translation(base + dirv * .82) @ dirv.to_track_quat("X", "Y").to_matrix().to_4x4()
        lathe(bm, [(.17, 0), (.25, .02), (.26, .1), (.23, .15), (.17, .16)], 12, GOLD, at=rot)
        sphere(bm, Vector((FACE + WHEEL_U - .03, 0, 0)) + dirv * KNOB_R, KNOB, 16, 8, GOLD)

    # the hub: a broad flange on the face, a stepped drum, a lipped socket round the axle (no crown: the user's call)
    # (the sheet's: a wide drum with a flat front and a rolled edge, a raised ring round the socket)
    hub = [(HOLE, -.02), (.87, -.02), (.87, .22), (.85, .3), (.8, .35), (.73, .38), (.44, .38), (.42, .4), (.41, .45), (.38, .49),
           (.33, .5), (.29, .48), (HOLE, .44)]
    lathe(bm, hub, 48, GOLD, closed=True, at=Matrix.Translation((FACE, 0, 0)))

    # the back: low bolts behind the front ones (0.13 proud, clear of the post's shaft) and a thin plate round the bore
    back = Matrix.Translation((FACE - T, 0, 0)) @ Matrix.Diagonal((-1, 1, 1, 1))
    bolt_b = [(.22, -.02), (.22, .015), (.2, .03), (.18, .03)] + dome(.17, .1, .03, 2)[1:]
    for i in range(BOLTS):
        q = 2 * math.pi * i / BOLTS
        lathe(bm, bolt_b, 8, GOLD, cap_end=True, at=back @ Matrix.Translation((0, BOLT_R * math.cos(q), BOLT_R * math.sin(q))))
    lathe(bm, [(HOLE, -.01), (.74, -.01), (.74, .015), (.7, .03), (HOLE, .03)], 48, GOLD, closed=True, at=back)

    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    outward(bm)
    return bm


def outward(bm):
    """recalc_face_normals guesses on open shells (12 of the 48 rivets came out turned in - Unity culls those): every
    connected part is turned so that the integral of (p - c) . n over it is positive - its volume for a closed part,
    whatever c is, and outward for a dome open underneath."""
    bm.faces.ensure_lookup_table()
    seen = set()
    flipped = 0
    for f0 in bm.faces:
        if f0.index in seen:
            continue
        stack, part = [f0], []
        seen.add(f0.index)
        while stack:
            f = stack.pop()
            part.append(f)
            for e in f.edges:
                for g in e.link_faces:
                    if g.index not in seen:
                        seen.add(g.index)
                        stack.append(g)
        area = sum(f.calc_area() for f in part)
        c = sum((f.calc_center_median() * f.calc_area() for f in part), Vector()) / max(area, 1e-9)
        if sum((f.calc_center_median() - c).dot(f.normal) * f.calc_area() for f in part) < 0:
            bmesh.ops.reverse_faces(bm, faces=part)
            flipped += 1
    bm.normal_update()
    print("[d2] parts turned outward:", flipped)


def material(name):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
    m.use_nodes = True
    p = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    if name in SLOTS:
        col, metal, rough = SLOTS[name]
        p.inputs["Base Color"].default_value = col
        p.inputs["Metallic"].default_value = metal
        p.inputs["Roughness"].default_value = rough
        m.diffuse_color = col
    m.use_backface_culling = True
    return m


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=HEAD_SRC, axis_forward="-Z", axis_up="Y")
    col = bpy.data.collections.new("RV3 hammer")
    bpy.context.scene.collection.children.link(col)
    for o in list(bpy.data.objects):
        if o.type != "MESH":
            bpy.data.objects.remove(o)
            continue
        if "dial" in o.name.lower():
            bpy.data.objects.remove(o)
            continue
        for c in o.users_collection:
            c.objects.unlink(o)
        col.objects.link(o)
    bpy.context.view_layer.update()
    for o in col.objects:                     # bake the importer's axis turn and scale into the mesh
        o.data.transform(o.matrix_world)
        o.matrix_world = Matrix.Identity(4)
    for o in col.objects:
        for i, m in enumerate(o.data.materials):
            # Blender's FBX import names them as written ("RV | gold"); keep them, preview colours set
            if m is not None:
                o.data.materials[i] = material(m.name)
    xs = [v.co.x for o in col.objects for v in o.data.vertices]
    zs = [v.co.z for o in col.objects for v in o.data.vertices]
    print("[d2] head from the fbx: x %.2f .. %.2f  z %.2f .. %.2f" % (min(xs), max(xs), min(zs), max(zs)))

    bm = dial_mesh()
    me = bpy.data.meshes.new("RV3 dial")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("RV3 dial", me)
    col.objects.link(ob)
    for s in SLOTS:
        me.materials.append(material(s))
    # metre UVs (the kit's), sharp past 35 deg, smooth inside
    b2 = bmesh.new()
    b2.from_mesh(me)
    rcy_kit.surface_uvs(b2)
    b2.to_mesh(me)
    b2.free()
    for p in me.polygons:
        p.use_smooth = True
    try:
        me.set_sharp_from_angle(angle=math.radians(35))
    except AttributeError:
        pass
    print("[d2] dial: %d tris" % sum(len(p.vertices) - 2 for p in me.polygons))
    us = [v.co.x - FACE for v in me.vertices]
    print("[d2] dial reach: front %.3f  back %.3f (past the back face)" % (max(us), -(min(us) + DIAL_T)))
    return col, ob


# ------------------------------------------------------------------ stills: the sheet over the render
def studio(scene):
    for e in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "CYCLES"):
        try:
            scene.render.engine = e
            break
        except TypeError:
            continue
    if scene.render.engine == "CYCLES":
        scene.cycles.samples = 48
    w = bpy.data.worlds.new("studio")
    scene.world = w
    w.use_nodes = True
    nt = w.node_tree
    for n in list(nt.nodes):
        if n.type != "OUTPUT_WORLD":
            nt.nodes.remove(n)
    out = next(n for n in nt.nodes if n.type == "OUTPUT_WORLD")
    # white to the camera, a soft studio gradient (bright above, warm grey below) in the reflections
    lp = nt.nodes.new("ShaderNodeLightPath")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = .35
    ramp.color_ramp.elements[0].color = (.25, .2, .14, 1)
    ramp.color_ramp.elements[1].position = .75
    ramp.color_ramp.elements[1].color = (1.0, .97, .9, 1)
    mapr = nt.nodes.new("ShaderNodeMapRange")
    mapr.inputs["From Min"].default_value = -1
    bg_env = nt.nodes.new("ShaderNodeBackground")
    bg_env.inputs["Strength"].default_value = 1.2
    bg_cam = nt.nodes.new("ShaderNodeBackground")
    bg_cam.inputs["Color"].default_value = (1, 1, 1, 1)
    bg_cam.inputs["Strength"].default_value = 1.0
    mix = nt.nodes.new("ShaderNodeMixShader")
    L = nt.links
    L.new(tc.outputs["Generated"], sep.inputs[0])
    L.new(sep.outputs["Z"], mapr.inputs["Value"])
    L.new(mapr.outputs["Result"], ramp.inputs["Fac"])
    L.new(ramp.outputs["Color"], bg_env.inputs["Color"])
    L.new(lp.outputs["Is Camera Ray"], mix.inputs["Fac"])
    L.new(bg_env.outputs[0], mix.inputs[1])
    L.new(bg_cam.outputs[0], mix.inputs[2])
    L.new(mix.outputs[0], out.inputs["Surface"])
    scene.view_settings.view_transform = "Standard"
    for name, loc, energy, size in (("key", (-6, 18, 14), 9000, 8), ("fill", (14, 10, 4), 3000, 10), ("top", (0, 0, 20), 3000, 12)):
        ld = bpy.data.lights.new(name, "AREA")
        ld.energy, ld.size = energy, size
        lo = bpy.data.objects.new(name, ld)
        scene.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()


def stills(col, dial):
    scene = bpy.context.scene
    studio(scene)
    for o in col.objects:
        o.hide_render = True
    # three copies of the dial standing in a row as on the sheet; the camera looks along +y
    s = 7.1 / 610.0
    views = (("front", 318, -90), ("three_quarter", 950, -90 - 38), ("side", 1400, 180))
    # the axle as the game shows it: through the bore (into the socket) and out of the back toward the post
    ab = bmesh.new()
    lathe(ab, [(.2, -DIAL_T - .6), (.25, -DIAL_T - .55), (.25, .4), (.2, .42)], 24, 0, cap_end=True, at=Matrix.Translation((FACE, 0, 0)))
    am = bpy.data.meshes.new("preview axle")
    ab.to_mesh(am)
    ab.free()
    am.materials.append(material("RV | gold"))
    for p in am.polygons:
        p.use_smooth = True
    for name, px, turn in views:
        c = bpy.data.objects.new("view " + name, dial.data)
        scene.collection.objects.link(c)
        a = bpy.data.objects.new("axle " + name, am)
        scene.collection.objects.link(a)
        a.parent = c
        # the dial's own centre (DIAL_X - its axis) to the origin, then turned so its front faces the way wanted
        c.matrix_world = (Matrix.Translation(((px - 768) * s, 0, -(495 - 512) * s)) @
                          Matrix.Rotation(math.radians(turn), 4, "Z") @ Matrix.Rotation(math.radians(-2 if name == "three_quarter" else 0), 4, "Y")
                          @ Matrix.Translation((-DIAL_X, 0, 0)))
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 1536 * s
    cam.location = (0, -60, 0)
    cam.rotation_euler = (math.radians(90), 0, 0)
    scene.render.resolution_x, scene.render.resolution_y = 1536, 1024
    out = os.path.join(HERE, "stills", "d2")
    os.makedirs(out, exist_ok=True)
    render = os.path.join(out, "d2_render.png")
    scene.render.filepath = render
    bpy.ops.render.render(write_still=True)
    stack(SHEET, render, os.path.join(out, "d2_compare.png"))


def stack(top, bottom, path):
    import numpy as np
    ims = []
    for p in (top, bottom):
        im = bpy.data.images.load(p)
        w, h = im.size
        a = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, im.channels)
        if im.channels == 3:
            a = np.concatenate([a, np.ones((h, w, 1), np.float32)], 2)
        ims.append(a)
    both = np.concatenate([ims[1], ims[0]], 0)        # pixel rows run bottom-up: the render first puts it below
    o = bpy.data.images.new("cmp", both.shape[1], both.shape[0], alpha=True)
    o.pixels = both.ravel()
    o.filepath_raw = path
    o.file_format = "PNG"
    o.save()
    print("[d2] still", path)


def export(col, dial):
    sys.path.insert(0, os.path.join(HERE, "..", "BanquetHall"))
    import bh_lod as L
    heads = sorted((o for o in col.objects if o is not dial), key=lambda o: o.name)
    names = sorted(o.name for o in heads)
    if names != ["RV3 hammer head_LOD%d" % k for k in range(3)]:
        raise RuntimeError("the head's levels are not what R984 shipped: %s" % names)
    levels, info, _ = L.levels_for(dial.data, dial.matrix_world, "RV3 dial")
    print("[d2] dial levels tris", info["tris"])
    lods = []
    for k, me in enumerate(levels):
        o = bpy.data.objects.new("RV3 dial_LOD%d" % k, me)
        col.objects.link(o)
        lods.append(o)
    col.objects.unlink(dial)
    meshes = heads + lods
    tri = []
    for o in meshes:
        tm = o.modifiers.new("export triangulate", "TRIANGULATE")
        tm.quad_method, tm.ngon_method, tm.keep_custom_normals = "BEAUTY", "BEAUTY", True
        tri.append((o, tm))
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.hide_render = False
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=FBX_OUT, use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
                             bake_anim=False, use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False,
                             path_mode="AUTO", embed_textures=False, colors_type="LINEAR")
    for o, tm in tri:
        o.modifiers.remove(tm)
    for o in lods:
        col.objects.unlink(o)
    col.objects.link(dial)
    print("[d2] exported", FBX_OUT, [o.name for o in meshes])


def main():
    col, dial = build()
    if "export" in ARGS:
        export(col, dial)
    if "stills" in ARGS:
        stills(col, dial)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rv_d2_vault_dial.blend"))


if __name__ == "__main__":
    main()
