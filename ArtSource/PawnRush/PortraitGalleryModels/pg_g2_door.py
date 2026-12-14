"""Royal portrait gallery G2: the revolving portrait door's rotor (main chat, 2026-12-12).

    blender -b --factory-startup --python pg_g2_door.py -- [stills] [export]

Target pictures: PG_A06 (stills/g2/ref/A06_revolving_door.png, A06_door_wing.png, A06_axis_post.png) and PG_C2
(C2_door_niche.png). The grey box (PortraitGalleryBuilder.PortraitDoor, PortraitGalleryMovers.T): the rotor "PG door
rotor" at DoorC; a hub 0.3 m across, DoorH 3.2 m tall; four wings at yaw 45 + 90 k, each a 0.15 m board from r 0.15 to
2.45 m and 3.2 m tall (GrabOnly - held and pushed, never climbed, so the faces stay smooth); a portrait 1.8 x 2.5 m on
each face, its centre 1.75 m up and r 1.35. The lid over the drum is at 3.4 m.

The model is a picture only (the wings' colliders stay the builder's): honey wood stiles round a walnut board, a gilt
frame (pg_parts.gilt_frame, the gallery's one profile) with a painting of the canvas atlas on each face, black iron
corner caps and hinge straps, and a turned walnut post with gilt collars and an iron foot. It is written in the rotor's
own frame to Resources/PortraitGallery/Models/g2/pg_door_rotor.fbx, so it turns with it.
"""
import math, os, sys
import bpy, bmesh
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k      # noqa: E402
import pg_parts         # noqa: E402
import pg_canvas        # noqa: E402

OUT_BLEND = os.path.join(HERE, "pg_g2_door.blend")
STILLS = os.path.join(HERE, "stills", "g2")
REF = os.path.join(STILLS, "ref", "A06_revolving_door.png")
COL = "PG G2 door rotor"

# the grey box
DOOR_H, R0, R1, BOARD = 3.2, .15, 2.45, .15
PIC_W, PIC_H, PIC_Y, PIC_R = 1.8, 2.5, 1.75, 1.35
HUB_R = .15
LID = 3.4

EDGE = .11           # the wing's rounded walnut border (A06: a thick round-edged frame round the planks)
FACE = BOARD / 2     # the border's face (the collider's face): x = +-0.075
CORE = .05           # the planked board's half thickness (sunk 2.5 cm under the border)
PLANKS = 5           # A06: vertical planks with V joints
RAIL = .15           # the gilt frame's rail
FRAME_D = .05        # how far the gilt stands off the border
# A06: the frame fills the wing's width, its crest near the top, a pair of small raised panels below it
FR_W, FR_H, FR_Y = 1.34, 2.0, 1.86      # outer size, centre height (the grey box picture: 1.8 x 2.5 at 1.75)
PANEL_Z = (.22, .62)
VERSION = "v4"

# the paintings on the eight faces: (wing, side) -> canvas atlas cell (C2: the knight king and the queen face the gallery)
PICTURES = ["king_throne", "queen", "knight", "bishop", "rook", "new_king", "crown", "queen"]


def _box(bm, x0, x1, y0, y1, z0, z1, mat):
    k.prism([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], z0, z1, mat=mat, bm=bm)


# ------------------------------------------------------------------ gilt scrollwork (A06's crest and foot ornament)

def _tube(bm, pts, radii, mat=0, sides=6):
    """A round tube along pts [(x, y, z)] (in the frame's xz plane, y towards the back), radius per point, ends closed."""
    rings = []
    n = len(pts)
    for i in range(n):
        p = Vector(pts[i])
        t = (Vector(pts[min(i + 1, n - 1)]) - Vector(pts[max(i - 1, 0)])).normalized()
        nrm = Vector((-t.z, 0, t.x)).normalized()
        b = Vector((0, 1, 0))
        rings.append([bm.verts.new(p + radii[i] * (math.cos(2 * math.pi * j / sides) * nrm + math.sin(2 * math.pi * j / sides) * b))
                      for j in range(sides)])
    for i in range(n - 1):
        for j in range(sides):
            f = bm.faces.new((rings[i][j], rings[i][(j + 1) % sides], rings[i + 1][(j + 1) % sides], rings[i + 1][j]))
            f.material_index = mat
            f.smooth = True
    for ring, rev in ((rings[0], True), (rings[-1], False)):
        c = bm.verts.new(sum((v.co for v in ring), Vector()) / sides)
        for j in range(sides):
            vs = (ring[j], ring[(j + 1) % sides], c)
            f = bm.faces.new(tuple(reversed(vs)) if rev else vs)
            f.material_index = mat
            f.smooth = True


def _scroll(bm, eye, r0, th0, th1, tube0, tube1, s, y, down=1, steps=14, grow=.22):
    """A C-scroll: from angle th0 round its eye to th1 (radians, CCW from +x), the radius shrinking towards the eye.
    s mirrors x, down = -1 mirrors z."""
    pts, rad = [], []
    for i in range(steps + 1):
        u = i / steps
        th = th0 + (th1 - th0) * u
        r = r0 * math.exp(-grow * abs(th - th0))
        pts.append((eye[0] * s + s * r * math.cos(th), y, (eye[1] + r * math.sin(th)) * down))
        rad.append(tube0 + (tube1 - tube0) * u)
    _tube(bm, pts, rad)


def _petal(bm, at, length, width, angle, y, thick):
    """A gilt leaf: a flattened ball, its long axis at `angle` from up (radians, + leans right)."""
    got = bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=5, radius=1.0)
    m = (Matrix.Translation((at[0], y, at[1])) @ Matrix.Rotation(-angle, 4, "Y")
         @ Matrix.Diagonal((width / 2, thick, length / 2, 1)) @ Matrix.Translation((0, 0, .9)))
    bmesh.ops.transform(bm, matrix=m, verts=got["verts"])
    for v in got["verts"]:
        for f in v.link_faces:
            f.smooth = True


def crest(bm, w, top, y, scale=1.0, down=1):
    """A06's crest on the frame's top rail (down=-1: the smaller foot ornament under the bottom rail): two C-scrolls
    rising to the middle, a fan of leaves between them, small curls running out along the rail."""
    c = scale
    for s in (-1, 1):
        # the big scroll: from the middle top, out over its eye, curling in under it
        _scroll(bm, (.17 * c, top + .14 * c), .13 * c, math.radians(150), math.radians(-250), .034 * c, .016 * c, s, y, down)
        # the tail along the rail outwards
        _scroll(bm, (.42 * c, top + .06 * c), .07 * c, math.radians(200), math.radians(-120), .026 * c, .012 * c, s, y, down)
        # a leaf over each scroll
        _petal(bm, (s * .3 * c, (top + .18 * c) * down), .16 * c, .07 * c, math.radians(55 * s * down), y, .025 * c)
    # the middle fan
    for a in (-38, -19, 0, 19, 38):
        _petal(bm, (0, (top + .08 * c) * down), (.26 if a == 0 else .2) * c, .075 * c,
               math.radians(a) if down > 0 else math.radians(180 - a), y, .028 * c)
    got = bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=.05 * c)
    bmesh.ops.translate(bm, vec=(0, y, (top + .07 * c) * down), verts=got["verts"])


def side_curls(bm, x, z, y, c=1.0):
    """A06: a small pair of curls on each side rail's middle."""
    for d in (-1, 1):
        pts, rad = [], []
        for i in range(13):
            u = i / 12
            th = math.radians(-90 + 300 * u) * d
            r = .07 * c * math.exp(-.3 * abs(th))
            pts.append((x + abs(x) / x * (-.03 + r * math.cos(th)), y, z + d * .07 * c + r * math.sin(th) * .9))
            rad.append(.022 * c * (1 - .5 * u))
        _tube(bm, pts, rad)


def ornate_frame(name, col, picture):
    """gilt_frame (the gallery's profile) with A06's crest, foot ornament and side curls; facing -y, centred."""
    iw, ih = FR_W - 2 * RAIL, FR_H - 2 * RAIL
    fr = pg_parts.gilt_frame(name, iw, ih, rail=RAIL, depth=FRAME_D, corners="scroll", canvas=True, collection=col,
                             picture=picture)
    bm = bmesh.new()
    y = -FRAME_D * .55
    crest(bm, FR_W, FR_H / 2 - RAIL * .7, y, 1.45)
    crest(bm, FR_W, FR_H / 2 - RAIL * .7, y, 1.15, down=-1)
    for s in (-1, 1):
        for z in (-.42, .42):
            side_curls(bm, s * (FR_W / 2 + .01), z, y, 1.5)
    orn = k.new_object(name + " ornament", bm, col, ("gold",))
    orn.parent = fr
    return fr


# ------------------------------------------------------------------ the wing

def _rounded_rect(x0, x1, z0, z1, r, n=6):
    pts = []
    for cx, cz, a0 in ((x1 - r, z0 + r, -90), (x1 - r, z1 - r, 0), (x0 + r, z1 - r, 90), (x0 + r, z0 + r, 180)):
        for i in range(n + 1):
            a = math.radians(a0 + 90 * i / n)
            pts.append((cx + r * math.cos(a), cz + r * math.sin(a)))
    return pts


def wing(i, col):
    """One wing along Blender +y (radial), thickness along x, standing on z 0; returns its objects."""
    objs = []
    W = R1 - R0
    # the rounded border: two stiles and two rails, their edges rounded hard (A06's soft thick edge)
    bm = bmesh.new()
    for y0, y1, z0, z1 in ((R0, R0 + EDGE, 0, DOOR_H), (R1 - EDGE, R1, 0, DOOR_H),
                           (R0 + EDGE - .001, R1 - EDGE + .001, 0, EDGE), (R0 + EDGE - .001, R1 - EDGE + .001, DOOR_H - EDGE, DOOR_H)):
        _box(bm, -FACE, FACE, y0, y1, z0, z1, 0)
    ob = k.new_object("PG door wing %d border" % (i + 1), bm, col, ("walnut",))
    k.bevel(ob, .03, 4, 30)
    objs.append(ob)
    # the planks (V joints) filling the border, sunk
    bm = bmesh.new()
    pw = (W - 2 * EDGE + .04) / PLANKS
    for p in range(PLANKS):
        y0 = R0 + EDGE - .02 + p * pw
        _box(bm, -CORE, CORE, y0 + .004, y0 + pw - .004, EDGE - .02, DOOR_H - EDGE + .02, 0)
    ob = k.new_object("PG door wing %d planks" % (i + 1), bm, col, ("walnut",))
    k.bevel(ob, .01, 2)
    objs.append(ob)
    # two raised panels below the frame on each face (A06_door_wing)
    bm = bmesh.new()
    pw2 = (W - 2 * EDGE - .12) / 2
    for s in (-1, 1):
        for j in range(2):
            y0 = R0 + EDGE + .04 + j * (pw2 + .04)
            x0, x1 = (CORE, FACE + .005) if s > 0 else (-FACE - .005, -CORE)
            _box(bm, x0, x1, y0, y0 + pw2, PANEL_Z[0], PANEL_Z[1], 0)
    ob = k.new_object("PG door wing %d panels" % (i + 1), bm, col, ("walnut",))
    k.bevel(ob, .02, 3)
    objs.append(ob)
    # iron hinges on the outer edge (A06): two leaves round the edge, a barrel, round-headed nails
    bm = bmesh.new()
    t = .01
    for z in (.62, DOOR_H - .62):
        for s in (-1, 1):
            x0, x1 = (FACE, FACE + t) if s > 0 else (-FACE - t, -FACE)
            _box(bm, x0, x1, R1 - .2, R1, z - .14, z + .14, 0)
            for zz in (z - .08, z + .08):
                got = bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=5, radius=.017)
                bmesh.ops.translate(bm, vec=(s * (FACE + t), R1 - .1, zz), verts=got["verts"])
        got = bmesh.ops.create_cone(bm, cap_ends=True, segments=14, radius1=.035, radius2=.035, depth=.34)
        bmesh.ops.translate(bm, vec=(0, R1 + .01, z), verts=got["verts"])
        for zz in (z - .17, z + .17):
            got = bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=6, radius=.03)
            bmesh.ops.translate(bm, vec=(0, R1 + .01, zz), verts=got["verts"])
    ob = k.new_object("PG door wing %d iron" % (i + 1), bm, col, ("iron",))
    objs.append(ob)
    # the two portraits
    for s in (-1, 1):
        name = PICTURES[2 * i + (0 if s < 0 else 1)]
        fr = ornate_frame("PG door wing %d portrait %s" % (i + 1, "L" if s < 0 else "R"), col, name)
        fr.matrix_world = (Matrix.Translation((s * FACE, R0 + W / 2, FR_Y)) @ Matrix.Rotation(math.radians(90 * s), 4, "Z"))
        objs.append(fr)
        objs.extend(fr.children)
    return objs


def hub(col):
    """A06_axis_post: a turned walnut column, a gilt collar foot on an iron plate, a gilt capital and a ball finial."""
    prof = [(0.0, 0.0), (.32, 0.0), (.32, .02), (.30, .035),                          # iron plate
            (.28, .035), (.285, .07), (.27, .1), (.24, .12), (.255, .16), (.23, .2),   # gilt foot
            (.21, .22), (.25, .26), (.25, .3), (.225, .33),                              # walnut base moulding
            (.215, .36), (.205, 1.6), (.215, 2.75),                                    # the shaft (a slight swell)
            (.23, 2.78), (.23, 2.82),                                                  # a walnut ring
            (.24, 2.84), (.25, 2.87), (.24, 2.9), (.27, 2.93), (.28, 2.98), (.26, 3.02),  # gilt capital
            (.19, 3.05), (.13, 3.08), (.1, 3.12),                                     # its neck
            (.115, 3.16), (.12, 3.2), (.115, 3.25), (.095, 3.29), (.06, 3.32), (.0, 3.34)]   # the ball finial (lid 3.4)
    mats = []
    for j in range(len(prof) - 1):
        z = (prof[j][1] + prof[j + 1][1]) / 2
        mats.append(0 if z < .035 else 1 if (z < .22 or z > 2.83) else 2)
    bm = k.lathe(prof, segments=32, mat=mats)
    return k.new_object("PG door hub", bm, col, ("iron", "gold", "walnut"))


# ------------------------------------------------------------------ the drum's floor (A06: cream stone rings) - static

FLOOR_COL = "PG G2 door floor"
FLOOR_R = 2.58       # inside the drum wall's face (2.75 - 0.15)


def floor(col):
    """Cream stone flags in rings round the post, flush with the gallery floor (top at +5 mm: nothing to trip on)."""
    bm = bmesh.new()
    rings = ((.34, .95, 6), (.95, 1.75, 12), (1.75, FLOOR_R, 18))
    for r0, r1, n in rings:
        for j in range(n):
            a0, a1 = 2 * math.pi * j / n + .004 / r1 * 2, 2 * math.pi * (j + 1) / n - .004 / r1 * 2
            m = 6
            out = [(r1 - .006) * Vector((math.cos(a0 + (a1 - a0) * u / m), math.sin(a0 + (a1 - a0) * u / m), 0)) for u in range(m + 1)]
            inn = [(r0 + .006) * Vector((math.cos(a1 - (a1 - a0) * u / m), math.sin(a1 - (a1 - a0) * u / m), 0)) for u in range(m + 1)]
            k.prism([(v.x, v.y) for v in out + inn], -.08, .005, mat=0, bm=bm)
    ob = k.new_object("PG door floor", bm, col, ("stone",))
    k.bevel(ob, .012, 2, 30)
    return ob


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new(COL)
    bpy.context.scene.collection.children.link(col)
    hub(col)
    fcol = bpy.data.collections.new(FLOOR_COL)
    bpy.context.scene.collection.children.link(fcol)
    floor(fcol)
    for i in range(4):
        theta = 45 + 90 * i
        rot = Matrix.Rotation(math.radians(-theta), 4, "Z")
        for ob in wing(i, col):
            if ob.parent is None:
                ob.matrix_world = rot @ ob.matrix_world
    for ob in list(col.all_objects) + list(fcol.all_objects):
        if ob.type == "MESH" and not any(m.name in k.KEEP_UVS for m in ob.data.materials if m):
            k.surface_uvs(ob)
    return col


def stills(col):
    k.preview_materials()
    pg_canvas.canvas_material_preview()
    sc, cam = k.still_setup(900, 1000, 55)
    os.makedirs(STILLS, exist_ok=True)
    shots = (("whole", (0, 0, 1.55), 20, 28, 9.0), ("face", (0, 0, 1.6), 45, 8, 6.5), ("post", (0, 0, 2.6), 0, 10, 3.2))
    out = []
    for tag, tgt, yaw, pitch, dist in shots:
        k.aim(cam, tgt, yaw, pitch, dist)
        p = os.path.join(STILLS, "pg_g2_door_%s_%s.png" % (VERSION, tag))
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        out.append(p)
    k.compare(REF, out[0], os.path.join(STILLS, "pg_g2_door_%s_cmp.png" % VERSION))


def main(args):
    col = build()
    meshes = [o for o in col.all_objects if o.type == "MESH"]
    fl = [o for o in bpy.data.collections[FLOOR_COL].all_objects if o.type == "MESH"]
    print("[pg_g2_door] floor tris", k.tris(fl))
    print("[pg_g2_door] objects", len(meshes), "tris", k.tris(meshes))
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    if "stills" in args:
        stills(col)
    if "export" in args:
        __import__("pg_lighten").lighten(COL, 3.0)   # lightening (pg-shell 12-13): see pg_lighten.py
        k.export(COL, "pg_door_rotor", "g2")         # built about the door's centre already: the rotor's own frame
        __import__("pg_lighten").lighten(FLOOR_COL, 3.0)   # lightening (pg-shell 12-13): see pg_lighten.py
        k.export(FLOOR_COL, "pg_door_floor", "g2")   # likewise, the door root's frame


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
