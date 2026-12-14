"""Royal portrait gallery G2: the keepers' eye-hole portraits - the gilt-framed paintings on the gallery's side and their
planked backs on the servants' passage side (main chat, 2026-12-12).

    blender -b --factory-startup --python pg_g2_eye_portraits.py -- [stills] [export]

Target pictures: PG_C3 (stills/g2/ref/C3_keeper_portraits.png: kings in ornate gilt frames, a shell crest, the eyes two
dark holes) and PG_A07 (A07_eyehole_portrait_back.png: a planked back, two battens, iron shutter plates beside the
holes, a gilt rim with a crest).

The grey box (PortraitGalleryBuilder.EyeHoleKeepers): five eyes, at z T.EyeZ (51.5, 55.5, 59.5, 63.5) eye height
StairY(z) + 1.9, the last at z LadderZ - 0.4 = 69.2, 9.1 m; each portrait 1.8 x 2.4 m on the gallery's face (x 10),
centred 0.4 m under the eyes; the two eyes at z +-0.22 (the glowing balls at x 9.92, the holes at x 10.53 - those stay
the grey box's: EyeHoles lights them).

Each painting is cropped from the canvas atlas so that the painted face's own eyes land on the holes: the eye spacing
measured in the atlas (pixels) is scaled to 0.44 m, the eyes put a third of the way down the canvas. Static, in the
section's frame: Resources/PortraitGallery/Models/g2/pg_eye_portraits.fbx.
"""
import math, os, sys
import bpy, bmesh
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k      # noqa: E402
import pg_parts         # noqa: E402
import pg_canvas        # noqa: E402
import pg_g2_door as door   # noqa: E402  (the crest and the tube)

OUT_BLEND = os.path.join(HERE, "pg_g2_eye_portraits.blend")
STILLS = os.path.join(HERE, "stills", "g2")
REF = os.path.join(STILLS, "ref")
COL = "PG G2 eye portraits"
VERSION = "v1"

HALL_X, PASS_X = 10.0, 10.5
CW, CH = 1.8, 2.4               # the canvas (the grey box picture)
EYE_DZ = .22
RAIL = .16
ATLAS = 4096

# (z, eye height, atlas painting, its two eyes measured in the atlas: (x_left, x_right, y) pixels, top-left origin)
EYES = [
    (51.5, 1.9 + (51.5 - 49) / 3, "rook",     (417, 583, 2140)),
    (55.5, 1.9 + (55.5 - 49) / 3, "knight",   (3525, 3660, 638)),
    (59.5, 1.9 + (59.5 - 49) / 3, "new_king", (1509, 1607, 2201)),
    (63.5, 1.9 + (63.5 - 49) / 3, "bishop",   (2395, 2514, 806)),
    (69.2, 9.1,                   "queen",    (1513, 1620, 615)),
]


def crop(eyes):
    """The atlas rectangle (x0, top, w, h in pixels) that puts the painted eyes on the holes."""
    xl, xr, y = eyes
    ppm = (xr - xl) / (2 * EYE_DZ)
    w, h = CW * ppm, CH * ppm
    x0 = (xl + xr) / 2 - w / 2
    top = y - (CH / 2 - .4) * ppm          # the eyes 0.4 m over the centre
    return x0, top, w, h


def _canvas_uvs(cv, rect):
    """Remap the canvas quad's 0..1 UVs (gilt_frame's, picture=None) onto the crop."""
    x0, top, w, h = rect
    uv = cv.data.uv_layers[0].data
    for l in uv:
        s, t = l.uv
        l.uv = ((x0 + s * w) / ATLAS, 1 - (top + (1 - t) * h) / ATLAS)


def _hole_discs(bm, centre_y, y, r=.055):
    """Two dark discs (the holes) on the frame's canvas plane; the frame faces -y, built in xz about its centre."""
    for dz in (-EYE_DZ, EYE_DZ):
        c = Vector((dz, y, centre_y))
        ring = [bm.verts.new(c + Vector((r * math.cos(2 * math.pi * i / 20), 0, r * math.sin(2 * math.pi * i / 20)))) for i in range(20)]
        f = bm.faces.new(ring)
        f.normal_update()
        if f.normal.y > 0:
            f.normal_flip()


def front(i, col):
    z, ey, name, eyes = EYES[i]
    fr = pg_parts.gilt_frame("PG eye portrait %d" % (i + 1), CW, CH, rail=RAIL, depth=.07, corners="scroll", canvas=True,
                             collection=col, picture=None)
    cv = fr.children[0]
    _canvas_uvs(cv, crop(eyes))
    bm = bmesh.new()
    door.crest(bm, CW + 2 * RAIL, CH / 2 + RAIL - .1, -.04, 1.25)
    door.crest(bm, CW + 2 * RAIL, CH / 2 + RAIL - .1, -.04, .8, down=-1)
    orn = k.new_object("PG eye portrait %d crest" % (i + 1), bm, col, ("gold",))
    orn.parent = fr
    bm = bmesh.new()
    _hole_discs(bm, .4, -.07 * .2 - .002)
    holes = k.new_object("PG eye portrait %d holes" % (i + 1), bm, col, ("ebony",))
    holes.parent = fr
    # on the gallery's wall: the back at x 10, facing -x, the canvas' +x (its right) towards -z (the viewer's right)
    fr.matrix_world = Matrix.Translation((HALL_X, z, ey - .4)) @ Matrix.Rotation(math.radians(-90), 4, "Z")
    return fr


def back(i, col):
    """A07: the painting's back seen from the passage - upright boards, two battens with bolts, iron shutter plates
    beside the holes, a gilt rim and crest - on the passage's face (x 10.5), facing +x."""
    z, ey, name, eyes = EYES[i]
    wood, iron, gold = "wood", "iron", "gold"
    bm = bmesh.new()
    n = 5
    bw = CW / n
    for j in range(n):
        x0 = -CW / 2 + j * bw
        k.prism([(x0 + .004, -.03), (x0 + bw - .004, -.03), (x0 + bw - .004, 0), (x0 + .004, 0)], -CH / 2, CH / 2, bm=bm)
    # the holes through the boards: dark discs on the face
    ob = k.new_object("PG eye back %d boards" % (i + 1), bm, col, ("wood",))
    k.bevel(ob, .008, 2)
    bm = bmesh.new()
    for hz in (CH / 2 - .38, -CH / 2 + .38):
        k.prism([(-CW / 2 + .06, -.065), (CW / 2 - .06, -.065), (CW / 2 - .06, -.03), (-CW / 2 + .06, -.03)], hz - .08, hz + .08, bm=bm)
    bat = k.new_object("PG eye back %d battens" % (i + 1), bm, col, ("wood",))
    k.bevel(bat, .012, 2)
    bm = bmesh.new()
    for hz in (CH / 2 - .38, -CH / 2 + .38):
        for sx in (-1, 1):
            got = bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=5, radius=.028)
            bmesh.ops.translate(bm, vec=(sx * (CW / 2 - .16), -.066, hz), verts=got["verts"])
    for sx in (-1, 1):                                   # the shutter plates, outside each hole
        k.prism([(sx * (EYE_DZ + .1), -.045), (sx * (EYE_DZ + .34), -.045), (sx * (EYE_DZ + .34), -.03), (sx * (EYE_DZ + .1), -.03)],
                .4 - .09, .4 + .09, bm=bm)
        got = bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=5, radius=.022)
        bmesh.ops.translate(bm, vec=(sx * (EYE_DZ + .28), -.046, .4), verts=got["verts"])
    ir = k.new_object("PG eye back %d iron" % (i + 1), bm, col, ("iron",))
    bm = bmesh.new()
    _hole_discs(bm, .4, -.031, r=.075)
    ho = k.new_object("PG eye back %d holes" % (i + 1), bm, col, ("ebony",))
    # the gilt rim round the back, and a small crest (A07)
    rim = pg_parts.gilt_frame("PG eye back %d rim" % (i + 1), CW, CH, rail=.09, depth=.06, corners=None, canvas=False,
                              collection=col)
    bm = bmesh.new()
    door.crest(bm, CW, CH / 2 + .02, -.035, .9)
    cr = k.new_object("PG eye back %d crest" % (i + 1), bm, col, ("gold",))
    parts = [ob, bat, ir, ho, rim, cr]
    # on the passage's face, facing +x: the frame's -y front turned to +x, its +x (across) towards +z
    M = Matrix.Translation((PASS_X, z, ey - .4)) @ Matrix.Rotation(math.radians(90), 4, "Z")
    for p in parts:
        p.matrix_world = M @ p.matrix_world
    return parts


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new(COL)
    bpy.context.scene.collection.children.link(col)
    for i in range(len(EYES)):
        front(i, col)
        back(i, col)
    for ob in col.all_objects:
        if ob.type == "MESH":
            k.surface_uvs(ob)
    return col


def check():
    for z, ey, name, eyes in EYES:
        x0, top, w, h = crop(eyes)
        ok = x0 >= 0 and top >= 0 and x0 + w <= ATLAS and top + h <= ATLAS
        print("[pg_g2_eye] %-9s crop x %.0f..%.0f y %.0f..%.0f  %.0f px/m  %s" % (name, x0, x0 + w, top, top + h, w / CW, "ok" if ok else "OUT"))


def stills(col):
    pg_canvas.canvas_material_preview()
    k.preview_materials()
    # a plain red wall behind (the gallery's), the passage's plaster behind the backs
    bm = bmesh.new()
    k.prism([(HALL_X, 48), (HALL_X + .5, 48), (HALL_X + .5, 72), (HALL_X, 72)], 0, 12, bm=bm)
    w = k.new_object("ctx wall", bm, None, ("fabric",))
    k.surface_uvs(w)
    sc, cam = k.still_setup(1400, 900, 30)
    os.makedirs(STILLS, exist_ok=True)
    out = []
    for tag, eye, tgt, lens in (("gallery", (4.5, 47.0, 2.5), (10, 58, 4.4), 24),
                                ("one", (7.4, 55.5, 4.0), (10, 55.5, 3.75), 40),
                                ("back", (13.6, 56.5, 4.6), (10.5, 59.5, 4.6), 26)):
        cam.location = Vector(eye)
        cam.rotation_euler = (Vector(tgt) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
        cam.data.lens = lens
        p = os.path.join(STILLS, "pg_g2_eye_%s_%s.png" % (VERSION, tag))
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        out.append(p)
    k.compare(os.path.join(REF, "C3_keeper_portraits.png"), out[0], os.path.join(STILLS, "pg_g2_eye_%s_cmp.png" % VERSION))
    k.compare(os.path.join(REF, "A07_eyehole_portrait_back.png"), out[2], os.path.join(STILLS, "pg_g2_eye_%s_cmp_back.png" % VERSION))


def main(args):
    col = build()
    meshes = [o for o in col.all_objects if o.type == "MESH"]
    print("[pg_g2_eye] objects", len(meshes), "tris", k.tris(meshes))
    check()
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    if "export" in args:
        __import__("pg_lighten").lighten(COL, 3.0)   # lightening (pg-shell 12-13): see pg_lighten.py
        k.export(COL, "pg_eye_portraits", "g2")
    if "stills" in args:
        stills(col)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
