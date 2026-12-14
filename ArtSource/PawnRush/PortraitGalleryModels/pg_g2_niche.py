"""Royal portrait gallery G2: the revolving door's niche - stone arch, drum wall, ceiling and bell (main chat, 2026-12-12).

    blender -b --factory-startup --python pg_g2_niche.py -- [stills] [export]

Target pictures: PG_A06 (stills/g2/ref/A06_niche_arch.png, A06_bell.png) and PG_C2 (C2_door_niche.png). The grey box
(PortraitGalleryBuilder.EastWall / PortraitDoor): the gallery's east wall face at x 10; the door's opening z 41.2 ..
44.9 under the lid at 3.4 m; the drum's closed arcs (yaw 45 .. 230 round DoorC (12.4, 0, 43), boxes 0.3 thick at r 2.75,
their inside face r 2.6); the bell at (9.75, 3.95, 43) on the gallery's side.

The wings sweep r 2.45 round DoorC, through the opening's plane (x 10 at z 43), so nothing may hang inside the opening
under the lid: the arch springs from imposts at 3.45 m and rises over the wall above the door, its half-round filled
with a sunk stone panel that carries the bell's bracket. The pilasters stand outside the opening, 0.25 m proud of the
wall. Everything static, written in the section's frame to Resources/PortraitGallery/Models/g2/pg_door_niche.fbx.
The bell model is its own object ("PG door bell model") so the Dressing can swing it when RevolvingDoor rings.
"""
import math, os, sys
import bpy, bmesh
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k      # noqa: E402

OUT_BLEND = os.path.join(HERE, "pg_g2_niche.blend")
STILLS = os.path.join(HERE, "stills", "g2")
REF_ARCH = os.path.join(STILLS, "ref", "A06_niche_arch.png")
REF_C2 = os.path.join(STILLS, "ref", "C2_door_niche.png")
COL = "PG G2 door niche"
VERSION = "v7"

# the grey box (Unity section frame; Blender = (x, z, y))
FACE_X = 10.0
OPEN_Z0, OPEN_Z1, LID = 41.2, 44.9, 3.4
DOOR_C = (12.4, 43.0)
DRUM_R = 2.6
BELL = (9.75, 3.95, 43.0)

PROUD = .25          # pilasters and arch stand off the wall
PIL_W = .68
SPRING = 3.47        # the arch's springing line (over the lid)
ZC = (OPEN_Z0 + OPEN_Z1) / 2
R_IN = (OPEN_Z1 - OPEN_Z0) / 2 + .02
R_MID, R_OUT = R_IN + .42, R_IN + .7


def B(x, y_up, z):
    """Unity (x, y, z) -> Blender."""
    return Vector((x, z, y_up))


def _block(bm, x0, x1, y0, y1, z0, z1, mat=0):
    """A box from Unity extents (x, up, z)."""
    k.prism([(x0, z0), (x1, z0), (x1, z1), (x0, z1)], y0, y1, mat=mat, bm=bm)


def pilasters(col):
    bm = bmesh.new()
    for za, zb in ((OPEN_Z0 - PIL_W, OPEN_Z0), (OPEN_Z1, OPEN_Z1 + PIL_W)):
        x0 = FACE_X - PROUD
        # plinth
        _block(bm, x0 - .07, FACE_X, 0, .36, za - .06, zb + .06)
        _block(bm, x0 - .04, FACE_X, .36, .44, za - .03, zb + .03)
        # shaft in courses (A06: four tall blocks)
        y = .44
        for h in (.68, .68, .68, .68):
            _block(bm, x0, FACE_X, y + .006, y + h - .006, za, zb)
            y += h
        # capital / impost: a necking, a wide abacus (C2: the stepped cap under the lintel)
        _block(bm, x0 - .03, FACE_X, y, y + .1, za - .03, zb + .03)
        _block(bm, x0 - .08, FACE_X, y + .1, SPRING, za - .08, zb + .08)
    ob = k.new_object("PG door niche pilasters", bm, col, ("stone",))
    k.bevel(ob, .025, 3)
    return ob


def arch(col):
    """Two rings of voussoirs over the springing line (A06), a keystone, and the sunk tympanum."""
    bm = bmesh.new()
    n_in, n_out = 11, 13
    for r0, r1, n, proud in ((R_IN, R_MID, n_in, PROUD), (R_MID, R_OUT, n_out, PROUD - .06)):
        for j in range(n):
            a0, a1 = math.pi * j / n, math.pi * (j + 1) / n
            g = .006 / r1
            m = 4
            pts = []
            for u in range(m + 1):
                a = a0 + g + (a1 - a0 - 2 * g) * u / m
                pts.append((r1 * math.cos(a), r1 * math.sin(a)))
            for u in range(m + 1):
                a = a1 - g - (a1 - a0 - 2 * g) * u / m
                pts.append((r0 * math.cos(a), r0 * math.sin(a)))
            # outline in (z offset, up) -> prism along x
            vs_lo, vs_hi = [], []
            for dz, up in pts:
                vs_lo.append(bm.verts.new(B(FACE_X - proud, SPRING + up, ZC + dz)))
                vs_hi.append(bm.verts.new(B(FACE_X, SPRING + up, ZC + dz)))
            L = len(pts)
            for i in range(L):
                bm.faces.new((vs_lo[i], vs_lo[(i + 1) % L], vs_hi[(i + 1) % L], vs_hi[i]))
            bm.faces.new(vs_lo)
            bm.faces.new(list(reversed(vs_hi)))
    # the keystone, proud of both rings
    kw = .2
    pts = [(-kw, R_IN - .04), (kw, R_IN - .04), (kw * 1.35, R_OUT + .1), (-kw * 1.35, R_OUT + .1)]
    vs_lo = [bm.verts.new(B(FACE_X - PROUD - .05, SPRING + up, ZC + dz)) for dz, up in pts]
    vs_hi = [bm.verts.new(B(FACE_X, SPRING + up, ZC + dz)) for dz, up in pts]
    for i in range(4):
        bm.faces.new((vs_lo[i], vs_lo[(i + 1) % 4], vs_hi[(i + 1) % 4], vs_hi[i]))
    bm.faces.new(vs_lo)
    bm.faces.new(list(reversed(vs_hi)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = k.new_object("PG door niche arch", bm, col, ("stone",))
    k.bevel(ob, .02, 3)
    # the tympanum: a sunk half-round panel, and the soffit band over the opening (the lid's front edge)
    bm2 = bmesh.new()
    m = 24
    rim = [bm2.verts.new(B(FACE_X - .04, SPRING + R_IN * math.sin(math.pi * u / m), ZC + R_IN * math.cos(math.pi * u / m)))
           for u in range(m + 1)]
    bm2.faces.new(list(reversed(rim)))
    _block(bm2, FACE_X - PROUD - .04, FACE_X, LID, SPRING, OPEN_Z0 - .08, OPEN_Z1 + .08)   # the lintel band at the lid
    bmesh.ops.recalc_face_normals(bm2, faces=bm2.faces)
    ty = k.new_object("PG door niche tympanum", bm2, col, ("stone",))
    k.bevel(ty, .015, 2)
    return ob, ty


def drum(col):
    """The drum's closed arcs: a curved plaster wall (r 2.6) with a stone skirting and a stone cornice under the ceiling;
    the ceiling under the lid; plaster jamb faces in the opening's sides."""
    cx, cz = DOOR_C
    bm = bmesh.new()
    y0, y1, steps = 45.0, 230.0, 37

    def ring(r, ya, yb, mat):
        vs = []
        for i in range(steps + 1):
            yaw = math.radians(y0 + (y1 - y0) * i / steps)
            p = (cx + r * math.sin(yaw), cz + r * math.cos(yaw))
            vs.append((bm.verts.new(B(p[0], ya, p[1])), bm.verts.new(B(p[0], yb, p[1]))))
        for i in range(steps):
            f = bm.faces.new((vs[i][0], vs[i][1], vs[i + 1][1], vs[i + 1][0]))
            f.material_index = mat
            f.smooth = True
        return vs
    ring(DRUM_R, .22, 3.2, 0)                       # plaster
    # skirting and cornice: thin stone bands (inside face + top / bottom lips)
    for ya, yb, d in ((0, .22, .035), (3.2, LID, .06)):
        a = ring(DRUM_R - d, ya, yb, 1)
        b_ = ring(DRUM_R, ya, yb, 1)
        for i in range(steps):
            for lo in (0, 1):
                f = bm.faces.new((a[i][lo], a[i + 1][lo], b_[i + 1][lo], b_[i][lo]))
                f.material_index = 1
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:   # the wall faces the drum's inside
        c = f.calc_center_median()
        toward = Vector((cx, cz, c.z)) - c
        if f.normal.dot(Vector((toward.x, toward.y, 0))) < -1e-4 and abs(f.normal.z) < .5:
            f.normal_flip()
    ob = k.new_object("PG door drum wall", bm, col, ("plaster", "stone"))
    # the ceiling: under the lid, from the wall's face over the drum (a rectangle to the lid's ends)
    bm = bmesh.new()
    _block(bm, FACE_X, cx + DRUM_R + .1, LID - .012, LID, 40.4, 45.75)
    ce = k.new_object("PG door niche ceiling", bm, col, ("plaster",))
    # a stone rose round the post's head (C2: the post runs into the ceiling)
    rose = k.lathe([(.0, LID - .07), (.22, LID - .07), (.3, LID - .04), (.34, LID - .012)], segments=32, close_bottom=False)
    for v in rose.verts:
        v.co = Vector((v.co.x + cx, v.co.y + cz, v.co.z))
    ro = k.new_object("PG door niche rose", rose, col, ("stone",))
    return ob, ce, ro


def bell(col):
    """A06_bell: a tall iron back plate with round ends and two bolts; a square arm out of it, curling down into a scroll
    whose lowest turn the bell's ring hangs from (the ring at right angles to the arm, hooked through it); a curved brace
    under the arm; a brass bell with a shoulder band and a heavy lip; a chain of links and a ball under the mouth."""
    import pg_g2_door as door
    bx, by, bz = BELL
    plate_x = FACE_X - .04
    DB = .25                      # the bell's axis out from the plate (the grey box bell: 0.21 + 4 cm)

    def P(d, h, z=0.0):
        return tuple(B(plate_x - d, by + h, bz + z))

    # the back plate: a tall slab, round ends, shoulders (A06), on the tympanum
    bm = bmesh.new()
    w, r = .065, .065
    h0, h1 = -.02, .66
    out = []
    for i in range(9):                                  # bottom round end
        t = math.pi + math.pi * i / 8
        out.append((w * math.cos(t), h0 + r + r * math.sin(t)))
    out += [(w, h0 + .2), (w - .015, h0 + .23), (w - .015, h1 - .23), (w, h1 - .2)]
    for i in range(9):                                  # top round end
        t = math.pi * i / 8
        out.append((w * math.cos(t), h1 - r + r * math.sin(t)))
    out += [(-w, h1 - .2), (-w + .015, h1 - .23), (-w + .015, h0 + .23), (-w, h0 + .2)]
    lo = [bm.verts.new(P(0, hh, zz)) for zz, hh in out]
    hi = [bm.verts.new(P(.028, hh, zz)) for zz, hh in out]
    n = len(out)
    for i in range(n):
        bm.faces.new((lo[i], lo[(i + 1) % n], hi[(i + 1) % n], hi[i]))
    bm.faces.new(lo)
    bm.faces.new(list(reversed(hi)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    plate = k.new_object("PG door bell plate", bm, col, ("iron",))
    k.bevel(plate, .008, 2, 30)

    bm = bmesh.new()
    for hh in (h0 + r, h1 - r):                         # the two round bolts
        got = bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=7, radius=.03)
        bmesh.ops.translate(bm, vec=B(plate_x - .03, by + hh, bz), verts=got["verts"])
    # a square collar where the arm leaves the plate
    _block(bm, plate_x - .06, plate_x - .02, by + .44, by + .54, bz - .035, bz + .035)
    # the arm: out of the collar, rising a little, then the scroll: over, out, down, round and in - its lowest turn
    # (the hook) at d = DB, h = HOOK
    HOOK = .245
    cd, ch, r0 = DB, HOOK + .05, .12
    pts, rad = [], []
    start = (.05, .49)
    top = (cd, ch + r0)
    for i in range(10):                                  # the arm: a gentle upward bow to the scroll's top
        u = i / 10
        pts.append(P(start[0] + (top[0] - start[0]) * u, start[1] + (top[1] - start[1]) * u + .03 * math.sin(math.pi * u)))
    for i in range(29):                                  # the scroll, clockwise seen from the side, tightening
        th = math.radians(90 - 400 * i / 28)
        rr = r0 * math.exp(-.33 * math.radians(400 * i / 28))
        rr = max(rr, .05) if i <= 13 else rr                 # keep the first turn round enough to reach the hook
        pts.append(P(cd + rr * math.cos(th), ch + rr * math.sin(th)))
    rad = [.032 - .018 * i / (len(pts) - 1) for i in range(len(pts))]
    door._tube(bm, pts, rad, sides=8)
    # the brace (A06): from low on the plate, hugging it, then sweeping out and up into the arm's underside
    bp = []
    for i in range(16):
        u = i / 15
        bp.append(P(.03 + .16 * u ** 1.8, .08 + .38 * u))
    door._tube(bm, bp, [.016] * len(bp), sides=8)
    arm = k.new_object("PG door bell bracket", bm, col, ("iron",))
    k.bevel(arm, .004, 1)

    # the bell (its own object: the Dressing swings it round the hook)
    hook_h = HOOK
    # the ring (radius .055) hangs on the scroll's lowest turn: the bar (radius ~.024 there) runs through the ring and
    # rests on the inside of its top
    ring_c = hook_h - .018
    top_h = ring_c - .045
    H = .3
    prof = [(.0, top_h), (.045, top_h - .004), (.07, top_h - .018), (.083, top_h - .04),    # the crown, a low dome
            (.088, top_h - .07), (.094, top_h - .12), (.104, top_h - .17),                  # the waist
            (.118, top_h - .2), (.128, top_h - .205), (.13, top_h - .215), (.124, top_h - .22),  # a band
            (.14, top_h - .245), (.162, top_h - .27), (.176, top_h - .285), (.178, top_h - .295),  # the flare and lip
            (.172, top_h - H), (.15, top_h - H + .006), (.13, top_h - .27), (.1, top_h - .22),   # inside the mouth
            (.0, top_h - .2)]
    bb = k.lathe(prof, segments=32)
    for v in bb.verts:
        v.co = v.co + B(plate_x - DB, by, bz)
    bl = k.new_object("PG door bell model", bb, col, ("brass",))

    bm = bmesh.new()
    # the ring, at right angles to the arm (in the wall's plane), through the hook
    door._tube(bm, [P(DB, ring_c + .055 * math.sin(math.radians(a)), .055 * math.cos(math.radians(a))) for a in range(0, 361, 15)],
               [.013] * 25, sides=8)
    # the chain: links turning a quarter each, then the ball
    link_h, y = .06, top_h - .2
    for i in range(6):
        cy = y - link_h / 2
        pts = []
        for a in range(0, 361, 30):
            t = math.radians(a)
            dz, dh = .016 * math.cos(t), (link_h / 2) * math.sin(t)
            pts.append(P(DB + (dz if i % 2 else 0), cy + dh, 0 if i % 2 else dz))
        door._tube(bm, pts, [.007] * len(pts), sides=6)
        y -= link_h - .012
    got = bmesh.ops.create_uvsphere(bm, u_segments=14, v_segments=9, radius=.045)
    bmesh.ops.translate(bm, vec=B(plate_x - DB, by + y - .035, bz), verts=got["verts"])
    ch_ob = k.new_object("PG door bell chain", bm, col, ("brass",))
    ch_ob.parent = bl
    return arm, bl


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new(COL)
    bpy.context.scene.collection.children.link(col)
    pilasters(col)
    arch(col)
    drum(col)
    bell(col)
    for ob in col.all_objects:
        if ob.type == "MESH":
            k.surface_uvs(ob)
    return col


def _context():
    """For stills only: the grey-box wall round the niche and the door rotor, so the arch reads in place."""
    sys.path.insert(0, HERE)
    with bpy.data.libraries.load(os.path.join(HERE, "pg_g2_door.blend")) as (src, dst):
        dst.objects = list(src.objects)
    rot = k.frame("PG door rotor")
    ctx = bpy.data.collections.new("context")
    bpy.context.scene.collection.children.link(ctx)
    for o in dst.objects:
        if o is None:
            continue
        ctx.objects.link(o)
        if o.parent is None:
            o.matrix_world = rot @ o.matrix_world
    # the gallery wall (red cloth) with the opening, the floor
    bm = bmesh.new()
    _block(bm, FACE_X, FACE_X + .5, 0, 7.5, 36.5, OPEN_Z0)
    _block(bm, FACE_X, FACE_X + .5, 0, 7.5, OPEN_Z1, 49.5)
    _block(bm, FACE_X, FACE_X + .5, LID, 7.5, OPEN_Z0, OPEN_Z1)
    k.new_object("ctx wall", bm, ctx, ("fabric",))
    bm = bmesh.new()
    _block(bm, 4, 15.5, -.1, 0, 36.5, 49.5)
    k.new_object("ctx floor", bm, ctx, ("floor",))
    for o in ctx.objects:
        if o.type == "MESH" and o.name.startswith("ctx"):
            k.surface_uvs(o)


def stills(col):
    import pg_canvas
    _context()
    k.preview_materials()
    pg_canvas.canvas_material_preview()
    sc, cam = k.still_setup(1100, 900, 32)
    os.makedirs(STILLS, exist_ok=True)
    out = []
    # from the gallery (C2's view), the arch straight on, the bell close
    for tag, tgt, yaw, pitch, dist in (("gallery", B(9.5, 2.6, 43), -90, 6, 11.0), ("arch", B(9.8, 3.4, 43), -90, 2, 13.0),
                                        ("bell", B(9.82, 4.0, 43), -158, 4, 2.4), ("inside", B(12.4, 1.8, 43), -90, 10, 4.0), ("hook", B(9.71, 4.2, 43), -150, 8, .9),
                                        ("hook_front", B(9.71, 4.2, 43), -95, 6, .9)):
        k.aim(cam, tgt, yaw, pitch, dist)
        cam.data.lens = 50 if tag in ("bell", "hook", "hook_front") else (18 if tag == "inside" else 32)
        p = os.path.join(STILLS, "pg_g2_niche_%s_%s.png" % (VERSION, tag))
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        out.append(p)
    k.compare(REF_C2, out[0], os.path.join(STILLS, "pg_g2_niche_%s_cmp.png" % VERSION))
    k.compare(REF_ARCH, out[1], os.path.join(STILLS, "pg_g2_niche_%s_cmp_arch.png" % VERSION))
    k.compare(os.path.join(STILLS, "ref", "A06_bell.png"), out[2], os.path.join(STILLS, "pg_g2_niche_%s_cmp_bell.png" % VERSION))


def main(args):
    col = build()
    meshes = [o for o in col.all_objects if o.type == "MESH"]
    print("[pg_g2_niche] objects", len(meshes), "tris", k.tris(meshes))
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    if "export" in args:
        __import__("pg_lighten").lighten(COL, 3.0)   # lightening (pg-shell 12-13): see pg_lighten.py
        k.export(COL, "pg_door_niche", "g2")
    if "stills" in args:
        stills(col)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
