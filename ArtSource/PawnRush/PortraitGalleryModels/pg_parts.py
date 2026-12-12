"""Royal portrait gallery common parts (G0, pg-floor, 2026-12-11): the gilt frame moulding every frame in the gallery shares
(hung portraits, the carried frames, the door wings, the portrait rooms, the equestrian portrait), and later the walnut
wainscot and the cream stone cornice. Only pg-floor changes this; the zones call it (PLAN.md 2).

    blender -b --factory-startup --python pg_parts.py -- [wall] [stills]   (no 'wall': the frame test)

Target pictures: PG_A03 (stills/g0/ref/A03_moulding_section.png - the section; A03_frame_medium_plain.png - the plain
frame with its corner scrolls). Sizes are a fraction of the rail width `rail` so one profile fits every frame.

Frames are built in Blender's xz plane facing -y (the front at y < 0, the back flat at y = 0, against the wall), centred on
the opening; the canvas (slot canvas, UV 0..1 over the opening - the atlas cell is the zone's) sits in the rabbet.
"""
import math, os, sys
import bpy, bmesh
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k   # noqa: E402

# The A03 section, (out, up) in rail widths: out 0 = the sight edge (the opening), 1 = the outer side; up = towards the
# viewer from the back. Read off A03_moulding_section: a flat back, the outer side up to a big rounded bead at the outer
# top, a deep cove falling inwards, a small round bead, a flat step, a fillet, and the sight edge's low lip.
PROFILE = [
    (1.00, .00), (1.00, .45), (.99, .56), (.96, .63), (.91, .67), (.85, .685), (.79, .67), (.75, .635), (.725, .59),
    (.70, .54), (.66, .51), (.60, .50), (.55, .51),                 # the outer bead, then the cove
    (.51, .54), (.47, .565), (.43, .565), (.40, .54), (.38, .50),   # the second bead
    (.375, .42), (.37, .33), (.355, .30), (.14, .30),               # a deep drop to the low inner step
    (.11, .29), (.08, .265), (.05, .22), (.03, .18), (.0, .17),     # the sight edge's lip, down to the rabbet
    (.0, .0),
]


RELIEF = .42   # the carved top's height in rail widths (the profile's crown); the rest of `depth` is the plain body below


def _section(rail, depth):
    """PROFILE on a body: the carved top is RELIEF x rail tall (its shape scaled with the rail), raised on a plain body to
    make `depth` in all (the A03 section stick is a tall block under the carving). A closed loop (the back closes it)."""
    relief = min(depth, RELIEF * rail)
    s, base = relief / .685, depth - relief
    pts = [(o * rail, (base + u * s) if u > 0 else 0.0) for o, u in PROFILE]
    return pts + [pts[0]]


def moulding(name, length, rail=.18, depth=.1, collection=None):
    """A straight stick of the moulding (the section's test piece): along x, centred, its end faces capped."""
    sec = _section(rail, depth)[:-1]
    bm = bmesh.new()
    rings = []
    for x in (-length / 2, length / 2):
        rings.append([bm.verts.new((x, o - rail / 2, u)) for o, u in sec])
    n = len(sec)
    for j in range(n):
        f = bm.faces.new((rings[0][j], rings[1][j], rings[1][(j + 1) % n], rings[0][(j + 1) % n]))
        f.smooth = True
    bm.faces.new(rings[1]).material_index = 1
    bm.faces.new(list(reversed(rings[0]))).material_index = 1   # the cut ends: bare wood (only the test stick shows them)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = k.new_object(name, bm, collection, ("gold", "wood"))
    _sharp_ends(ob)
    return ob


def _sharp_ends(ob, angle=50.0):
    ob.data.shade_smooth()
    for e in ob.data.edges:
        pass
    m = ob.modifiers.new("Smooth by angle", "WEIGHTED_NORMAL")
    m.keep_sharp = True
    try:
        ob.data.set_sharp_from_angle(angle=math.radians(angle))
    except AttributeError:
        pass


def _corner_fan(bm, px, pz, sx, sz, rail, depth):
    """The plain frame's corner ornament (A03 medium, zoomed): a raised quarter-round fan in the opening's corner, its
    arc bulging over the canvas, a crescent bead along the arc and a three-lobed leaf at the corner. (px, pz) = the
    opening's corner, sx, sz = +-1 its side."""
    s = (min(depth, RELIEF * rail)) / .685
    b0 = depth - min(depth, RELIEF * rail)
    R = rail * 1.25
    cx, cz = px + sx * rail * .12, pz + sz * rail * .12          # the fan's centre, a little into the rail
    pts = [(cx, cz)]
    for i in range(17):
        t = math.radians(90 * i / 16)
        pts.append((cx - sx * R * math.cos(t), cz - sz * R * math.sin(t)))
    y0, y1 = -(b0 + .20 * s), -(b0 + .52 * s)
    lo = [bm.verts.new((x, y0, z)) for x, z in pts]
    hi = [bm.verts.new((x, y1, z)) for x, z in pts]
    n = len(pts)
    for i in range(n):
        f = bm.faces.new((lo[i], lo[(i + 1) % n], hi[(i + 1) % n], hi[i]))
        f.smooth = i not in (0, n - 1)
    bm.faces.new(hi)
    bm.faces.new(list(reversed(lo)))
    # the crescent bead along the arc
    ring, tube, Rb = 10, rail * .13, R * .84
    cyc = []
    for i in range(15):
        t = math.radians(6 + 78 * i / 14)
        bx, bz = cx - sx * Rb * math.cos(t), cz - sz * Rb * math.sin(t)
        nx, nz = -sx * math.cos(t), -sz * math.sin(t)
        tt = tube * (.55 + .45 * math.sin(math.pi * i / 14))
        cyc.append([bm.verts.new((bx + nx * tt * math.cos(b), y1 - tt * math.sin(b) * .9, bz + nz * tt * math.cos(b)))
                    for b in (2 * math.pi * j / ring for j in range(ring))])
    for i in range(len(cyc) - 1):
        for j in range(ring):
            bm.faces.new((cyc[i][j], cyc[i + 1][j], cyc[i + 1][(j + 1) % ring], cyc[i][(j + 1) % ring])).smooth = True
    for c in (cyc[0], cyc[-1]):
        bm.faces.new(c).smooth = True
    # the leaf: three flattened lobes pointing into the fan
    for k_, ang in enumerate((20, 45, 70)):
        t = math.radians(ang)
        r = R * (.40 if k_ == 1 else .32)
        lx, lz = cx - sx * r * math.cos(t), cz - sz * r * math.sin(t)
        phi = math.atan2(-sz * math.sin(t), -sx * math.cos(t))
        got = bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=1.0,
                                        matrix=Matrix.Translation((lx, y1, lz)) @ Matrix.Rotation(-phi, 4, "Y")
                                        @ Matrix.Diagonal((rail * (.30 if k_ == 1 else .24), rail * .13, rail * .13, 1)))
        for v in got["verts"]:
            for f in v.link_faces:
                f.smooth = True


def gilt_frame(name, inner_w, inner_h, rail=.18, depth=.1, corners="scroll", canvas=True, collection=None,
               picture=None):
    """A gilt frame round an opening inner_w x inner_h (the canvas' size), the A03 profile mitred round it, the corner
    ornaments (corners = "scroll" | None), the canvas in the rabbet (slot 1). Outer size = inner + 2 rail.
    picture: a painting of the canvas atlas (pg_canvas.CELLS, e.g. "king_throne"); its middle is cropped to the opening's
    shape. None = the whole 0..1 square."""
    hw, hh = inner_w / 2, inner_h / 2
    path = [(-hw, -hh), (hw, -hh), (hw, hh), (-hw, hh)]
    sec = _section(rail, depth)
    bm = k.sweep(sec, path, closed=True, mat=0)
    if corners == "scroll":
        for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            _corner_fan(bm, sx * hw, sz * hh, sx, sz, rail, depth)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = k.new_object(name, bm, collection, ("gold", "canvas"))
    _sharp_ends(ob, 40.0)
    if canvas:
        cbm = bmesh.new()
        y = -depth * .2
        vs = [cbm.verts.new((x, y, z)) for x, z in ((-hw - .01, -hh - .01), (hw + .01, -hh - .01), (hw + .01, hh + .01), (-hw - .01, hh + .01))]
        f = cbm.faces.new(vs)
        f.normal_update()
        if f.normal.y > 0:
            f.normal_flip()
        uv = cbm.loops.layers.uv.new("UVMap")
        for l in f.loops:
            s, t = (l.vert.co.x + hw + .01) / (inner_w + .02), (l.vert.co.z + hh + .01) / (inner_h + .02)
            if picture:
                import pg_canvas
                l[uv].uv = pg_canvas.uv(picture, (inner_w + .02) / (inner_h + .02), s, t)
            else:
                l[uv].uv = (s, t)
        cv = k.new_object(name + " canvas", cbm, collection, ("canvas",))
        cv.parent = ob
    return ob


# ------------------------------------------------------------------ the walls' mouldings: walnut wainscot, cream stone cornice
# Target pictures: PG_A01 (stills/g0/ref/A01_wall_bay_wainscot_cornice.png, A01_corner_wainscot_cornice.png). Both run
# along a wall's foot (wainscot) or top (cornice): a plan path [(x, y), ...] on the wall's face, the room to the path's
# right; sections are (out from the wall, up), closed on the wall (out 0).

WAINSCOT_H = 1.15   # the dado's height to the cap rail's top (A01: about a fifth of the bay; C2: hip-high on a rook)


def _wainscot_section(h):
    return [
        (0, 0), (.13, 0), (.13, .15), (.125, .17), (.11, .18), (.10, .195), (.095, .215),       # the tall skirting, its ogee
        (.075, .23), (.075, h - .17),                                                            # the panelled body
        (.09, h - .16), (.10, h - .15), (.11, h - .14), (.135, h - .12), (.15, h - .095),       # the cap rail's bed
        (.155, h - .06), (.152, h - .03), (.142, h - .01), (.125, h), (0, h),                    # its big rounded top
    ]


CORNICE_H = .80     # the crown's height (A01: the cap over the cloth, about two thirds of the dado)


def _cornice_section(h):
    """A01's crown: a rounded lower band, a fillet, a cove rolling out, the thick corona with rounded edges."""
    s = h / .80
    pts = [(0, 0), (.06, 0), (.075, .01), (.085, .03), (.09, .06), (.09, .17), (.085, .20), (.075, .215),   # the band
           (.07, .23), (.11, .245), (.12, .265), (.12, .29)]                                                # a fillet
    for i in range(1, 9):                                                                                   # the cove
        t = math.radians(90 * i / 8)
        pts.append((.12 + .15 * (1 - math.cos(t)), .29 + .17 * math.sin(t)))
    pts += [(.285, .465), (.30, .48), (.31, .50), (.315, .53), (.315, .72),                                 # the corona
            (.31, .755), (.30, .78), (.285, .795), (.265, .80), (0, .80)]
    return [(o * s, u * s) for o, u in pts]


def run(section, path, closed=False, mat=0, bm=None, caps=True, smooth=True):
    """A moulding along a wall: section [(out, up)] swept along a plan path [(x, y)], `out` to the path's right, mitred
    at the bends; open runs get their ends capped. Returns the bmesh."""
    bm = bm or bmesh.new()
    n = len(path)
    rings = []
    for i in range(n):
        p = Vector(path[i])
        a = Vector(path[i - 1]) if (closed or i > 0) else None
        b = Vector(path[(i + 1) % n]) if (closed or i < n - 1) else None
        d0 = (p - a).normalized() if a is not None else (b - p).normalized()
        d1 = (b - p).normalized() if b is not None else d0
        n0, n1 = Vector((d0.y, -d0.x)), Vector((d1.y, -d1.x))
        m = (n0 + n1).normalized()
        m = m / max(.2, m.dot(n0))
        rings.append([bm.verts.new((p.x + m.x * o, p.y + m.y * o, u)) for o, u in section])
    k_ = len(section)
    for i in range(n if closed else n - 1):
        r0, r1 = rings[i], rings[(i + 1) % n]
        for j in range(k_ - 1):
            f = bm.faces.new((r0[j], r0[j + 1], r1[j + 1], r1[j]))
            f.material_index = mat
            f.smooth = smooth
    if caps and not closed:
        for r, rev in ((rings[0], False), (rings[-1], True)):
            f = bm.faces.new(list(reversed(r)) if rev else r)
            f.material_index = mat
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def _panels(bm, path, h, mat=0, width=.8):
    """The wainscot's panels (A01): per straight run, as many as fit `width` apart, each a sunken field inside a raised,
    sloped moulding round it on the body."""
    z0, z1 = .33, h - .27
    body = .075
    for i in range(len(path) - 1):
        a, b = Vector(path[i]), Vector(path[i + 1])
        d = (b - a)
        L = d.length
        d.normalize()
        nrm = Vector((d.y, -d.x))
        cnt = max(1, round((L - .12) / width))
        w = (L - .12) / cnt
        for j in range(cnt):
            s0, s1 = .06 + j * w + .07, .06 + (j + 1) * w - .07

            def ring(ins, o):
                return [(a + d * s + nrm * o, z) for s, z in ((s0 + ins, z0 + ins), (s1 - ins, z0 + ins),
                                                              (s1 - ins, z1 - ins), (s0 + ins, z1 - ins))]
            rings = [ring(0, body), ring(.012, body + .022), ring(.03, body + .022), ring(.045, body - .012)]
            vs = [[bm.verts.new((q.x, q.y, z)) for q, z in r] for r in rings]
            for r in range(len(vs) - 1):
                for t in range(4):
                    f = bm.faces.new((vs[r][t], vs[r][(t + 1) % 4], vs[r + 1][(t + 1) % 4], vs[r + 1][t]))
                    f.material_index = mat
            bm.faces.new(vs[-1]).material_index = mat
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


def wainscot(name, path, h=WAINSCOT_H, collection=None):
    """The walnut dado along a wall path (plan, room to the right): skirting, body, cap rail, raised panels."""
    bm = run(_wainscot_section(h), path, mat=0)
    _panels(bm, path, h)
    ob = k.new_object(name, bm, collection, ("walnut",))
    _sharp_ends(ob, 35.0)
    return ob


def cornice(name, path, z, h=CORNICE_H, collection=None):
    """The cream stone crown along a wall path, its foot at height z."""
    bm = run([(o, u + z) for o, u in _cornice_section(h)], path, mat=0)
    ob = k.new_object(name, bm, collection, ("stone",))
    _sharp_ends(ob, 35.0)
    return ob


def _cloth_wall(name, path, z0, z1, collection=None, thick=.25):
    """For the test pieces only (the bays are G8's): the crimson cloth face behind the mouldings."""
    sec = [(0, z0), (0, z1), (-thick, z1), (-thick, z0)]
    bm = run(sec + [sec[0]], path, mat=0)
    ob = k.new_object(name, bm, collection, ("fabric",))
    for p in ob.data.polygons:
        p.use_smooth = False
    return ob


def wall_main(args):
    _clear()
    out_dir = os.path.join(HERE, "stills", "g0", "parts")
    os.makedirs(out_dir, exist_ok=True)
    ref = os.path.join(HERE, "stills", "g0", "ref")
    col = bpy.data.collections.new("PG G0 wall mouldings")
    bpy.context.scene.collection.children.link(col)
    top = 4.6
    # the bay (A01 first cell): a straight 1.8 m stretch, ends capped
    bay = [(-.9, 0), (.9, 0)]
    pieces = [wainscot("PG wainscot bay", bay, collection=col), cornice("PG cornice bay", bay, top, collection=col),
              _cloth_wall("PG cloth test bay", bay, 0, top, col)]
    # the inner corner (A01 last cell): two 2.2 m walls meeting at the back, open towards the viewer (-y)
    corner = [(-2.0, -1.4), (0, 0), (2.0, -1.4)]
    off = Vector((6, 0, 0))
    cp = [wainscot("PG wainscot corner", corner, collection=col), cornice("PG cornice corner", corner, top, collection=col),
          _cloth_wall("PG cloth test corner", corner, 0, top, col)]
    for o in cp:
        o.location = off
    print("TRIS wainscot bay", k.tris(pieces[:1]), "cornice bay", k.tris(pieces[1:2]),
          "wainscot corner", k.tris(cp[:1]), "cornice corner", k.tris(cp[1:2]))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g0_wall_mouldings.blend"))
    if "stills" not in args:
        return
    sc, cam = k.still_setup(420, 1000, lens=85)
    tmp = os.path.join(out_dir, "_tmp.png")
    for o in cp:
        o.hide_render = True
    k.aim(cam, (0, 0, top * .5 + .2), -24, 6, 19.0)
    sc.render.filepath = tmp
    bpy.ops.render.render(write_still=True)
    k.compare(os.path.join(ref, "A01_wall_bay_wainscot_cornice.png"), tmp, os.path.join(out_dir, "wall_bay_compare.png"))
    for o in cp:
        o.hide_render = False
    for o in pieces:
        o.hide_render = True
    sc.render.resolution_x, sc.render.resolution_y = 900, 1000
    k.aim(cam, off + Vector((0, -.6, top * .5 + .1)), 0, 6, 17.0)
    bpy.ops.render.render(write_still=True)
    k.compare(os.path.join(ref, "A01_corner_wainscot_cornice.png"), tmp, os.path.join(out_dir, "wall_corner_compare.png"))
    # a close look at the dado and the crown (no sheet cell: their profiles)
    for o in pieces:
        o.hide_render = False
    sc.render.resolution_x, sc.render.resolution_y = 900, 600
    k.aim(cam, (0, 0, .6), -35, 12, 5.0)
    sc.render.filepath = os.path.join(out_dir, "wainscot_close.png")
    bpy.ops.render.render(write_still=True)
    k.aim(cam, (0, 0, top + .4), -35, -8, 5.0)
    sc.render.filepath = os.path.join(out_dir, "cornice_close.png")
    bpy.ops.render.render(write_still=True)
    os.remove(tmp)
    print("STILLS", out_dir)


# ------------------------------------------------------------------ the test scene and its compare stills

def _clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def _canvas_preview(path):
    """For the still only: the canvas slot shows the sheet's picture (the atlas is later)."""
    m = k.slot("canvas")
    nt = m.node_tree
    p = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = bpy.data.images.load(path)
    nt.links.new(t.outputs["Color"], p.inputs["Base Color"])
    p.inputs["Roughness"].default_value = .8


def main(args):
    _clear()
    out_dir = os.path.join(HERE, "stills", "g0", "parts")
    os.makedirs(out_dir, exist_ok=True)
    ref = os.path.join(HERE, "stills", "g0", "ref")
    col = bpy.data.collections.new("PG G0 frame")
    bpy.context.scene.collection.children.link(col)
    # A03's plain frame is about 1 : 1.6 (inside); built here at a hung portrait's size, 1.5 x 2.4 m inside.
    fr = gilt_frame("PG gilt frame plain", 1.5, 2.4, rail=.24, depth=.17, collection=col)
    st = moulding("PG gilt moulding test", .55, rail=.24, depth=.28, collection=col)
    st.location = (3.0, 0, 1.2)
    print("TRIS frame", k.tris([fr] + list(fr.children)), "moulding", k.tris([st]))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g0_frame.blend"))
    if "stills" not in args:
        return
    _canvas_preview(os.path.join(HERE, "..", "..", "..", "Docs", "PawnRush", "ConceptArt", "PortraitGalleryAssets",
                                 "AssetRefs", "PG_A03_frames_portraits.png"))
    m = k.slot("canvas")
    # crop the sheet's queen canvas into the UV: the medium frame's opening sits at x 458..640, y 360..662 of 1536 x 1024
    nt = m.node_tree
    tex = next(n for n in nt.nodes if n.type == "TEX_IMAGE")
    mp = nt.nodes.new("ShaderNodeMapping")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    x0, x1, y0, y1 = 458 / 1536, 640 / 1536, 1 - 662 / 1024, 1 - 360 / 1024
    mp.inputs["Scale"].default_value = (x1 - x0, y1 - y0, 1)
    mp.inputs["Location"].default_value = (x0, y0, 0)
    nt.links.new(tc.outputs["UV"], mp.inputs["Vector"])
    nt.links.new(mp.outputs["Vector"], tex.inputs["Vector"])

    sc, cam = k.still_setup(560, 860, lens=85)
    st.hide_render = True
    k.aim(cam, (0, 0, 0), -14, 4, 8.6)
    tmp = os.path.join(out_dir, "_tmp.png")
    sc.render.filepath = tmp
    bpy.ops.render.render(write_still=True)
    k.compare(os.path.join(ref, "A03_frame_medium_plain.png"), tmp, os.path.join(out_dir, "frame_plain_compare.png"))
    # the section: the stick seen from its end, a little above, as the sheet's
    st.hide_render = False
    fr.hide_render = True
    for c in fr.children:
        c.hide_render = True
    sc.render.resolution_x, sc.render.resolution_y = 600, 800
    end = st.matrix_world @ Vector((-.45, 0, 0))
    k.aim(cam, st.location + Vector((0, 0, .06)), -48, 28, 1.6)
    bpy.ops.render.render(write_still=True)
    k.compare(os.path.join(ref, "A03_moulding_section.png"), tmp, os.path.join(out_dir, "moulding_section_compare.png"))
    os.remove(tmp)
    print("STILLS", out_dir)


if __name__ == "__main__":
    _args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if "wall" in _args:
        wall_main(_args)
    else:
        main(_args)
