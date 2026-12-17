"""G3 (pg-air): the portrait being restored under the scaffold bridge (PG_A03 cell 1, the large ornate frame).

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python pg_g3_portrait.py -- <ver>

The canvas is the grey box's: 6 x 4.6 m (PortraitGalleryBuilder.Devices ScaffoldBridge, Portrait(..., 6, 4.6, ..., 4)). The
frame is pg-floor's shared gilt moulding (pg_parts.gilt_frame, the A03 profile; corners=None) grown to a 0.8 m rail, with
this frame's own carving on top, read off A03 cell 1: at each corner two C-scrolls running out along the rails and rolling
in towards the picture, a fan of fluted leaves from a knob out to the corner; a fleur-de-lis on the top rail (beads, a
faceted middle petal, side petals rolling into eyes), a smaller one hanging from the bottom rail under a fluted shell; the
sides plain. Built like every
gallery frame: in Blender's xz plane facing -y, the back flat at y = 0, centred on the opening. Slots: gold, canvas.
Writes pg_g3_portrait.blend and stills/g3/pg_g3_portrait_<ver>_cmp.png (the canvas previews the sheet's painting).
"""
import math, os, sys
import bpy, bmesh
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k      # noqa: E402
import pg_parts         # noqa: E402

STILLS = os.path.join(HERE, "stills", "g3")
REF = os.path.join(STILLS, "ref", "pg_g3_ref_A03_1_large_frame_restored_portrait.png")
W, H = 6.0, 4.6          # the canvas (grey box)
RAIL, DEPTH = 0.80, 0.38     # chunky like A03 cell 1 (its rail is about a seventh of the canvas' width)


# ------------------------------------------------------------------ the carving (read off A03 cell 1, zoomed)
# Every piece is a band swept along a path in the frame's plane: a closed section with a flat back deep in the frame
# (so the lobes that overhang the rail's outer edge show a solid side) and a carved front - either a rounded band with a
# channel down its middle (the C-scrolls and the shell's flutes) or a sharp ridge (the lily's middle petal, faceted).

def band(bm, path, widths, heights, y_top, y_back, groove=0.0, ridge=False, M=10):
    """Sweep the section along `path` (Vectors in the xz plane). widths / heights per point; the front at y_top - h."""
    n = len(path)
    rings = []
    for i, P in enumerate(path):
        t = path[min(i + 1, n - 1)] - path[max(i - 1, 0)]
        t.y = 0.0
        t.normalize()
        nrm = Vector((t.z, 0.0, -t.x))
        w, h = max(widths[i], .006), heights[i]
        prof = [(-w / 2, y_back)]
        for j in range(M + 1):
            q = -1 + 2 * j / M
            if ridge:
                b = (1 - abs(q)) ** 1.1
            else:
                b = max(0.0, 1 - q * q) ** .45 - groove * math.exp(-(q / .38) ** 2)
            prof.append((q * w / 2, y_top - h * max(b, 0.0)))
        prof.append((w / 2, y_back))
        rings.append([bm.verts.new(Vector((P.x, 0.0, P.z)) + nrm * a + Vector((0, y, 0))) for a, y in prof])
    m = len(rings[0])
    for i in range(n - 1):
        for j in range(m):
            bm.faces.new((rings[i][j], rings[i + 1][j], rings[i + 1][(j + 1) % m], rings[i][(j + 1) % m]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])


def volute(bm, S, D, N, cu, cv, R0, wmax, hmax, y_top, y_back, turns=1.25, end=.3, bow=0.0, groove=.45):
    """A C-scroll: from S a band runs along D (bowing out against N by `bow`), then rolls toward N into a spiral round
    the eye at S + D*cu + N*cv, its radius R0 shrinking to R0*end over `turns`; a round button in the eye."""
    pts, ws = [], []
    A, B = Vector((0.0, 0.0)), Vector((cu, cv - R0))
    n1, n2 = 14, 48
    for i in range(n1):
        f = i / n1
        p = A.lerp(B, f)
        p.y -= bow * math.sin(math.pi * f)
        pts.append(p)
        ws.append(wmax * (.45 + .55 * math.sin(math.pi / 2 * f)))
    k_ = math.log(1 / end) / (turns * 2 * math.pi)
    for i in range(n2 + 1):
        ph = turns * 2 * math.pi * i / n2
        R = R0 * math.exp(-k_ * ph)
        pts.append(Vector((cu + R * math.sin(ph), cv - R * math.cos(ph))))
        ws.append(min(wmax, 1.35 * R))
    path = [S + D * p.x + N * p.y for p in pts]
    hs = [hmax * (w / wmax) ** .6 for w in ws]
    band(bm, path, ws, hs, y_top, y_back, groove)
    # the eye's button
    e = path[-1]
    r = ws[-1] * .78
    got = bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=10, radius=1.0)
    for v in got["verts"]:
        v.co = Vector((e.x + v.co.x * r, y_top - hs[-1] * .55 + v.co.y * r * .8, e.z + v.co.z * r))


def leaf(bm, base, tip, wmax, h, y_top, y_back, groove=.55, ridge=False, bend=0.0, shape="leaf"):
    """A petal from base to tip: pointed at the tip; a fluted shell lobe (groove) or a faceted petal (ridge)."""
    d = tip - base
    side = Vector((d.z, 0, -d.x)).normalized()
    pts, ws = [], []
    n = 18
    for i in range(n + 1):
        f = i / n
        pts.append(base + d * f + side * (bend * math.sin(math.pi * f)))
        if shape == "lily":
            w = wmax * max(0.0, math.sin(math.pi * (.25 + .75 * f))) ** .8
        else:
            w = wmax * max(0.0, math.sin(math.pi * (.10 + .90 * f))) ** .38 * (1.0 - .1 * f)
        ws.append(w)
    hs = [h * (.35 + .65 * (w / wmax)) for w in ws]
    band(bm, pts, ws, hs, y_top, y_back, groove, ridge)


def knob(bm, c, r, y_top, lobes=3, flat=.7):
    got = bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=12, radius=1.0)
    for v in got["verts"]:
        a = math.atan2(v.co.z, v.co.x)
        s = 1 + .14 * math.cos(lobes * a)
        v.co = Vector((c.x + v.co.x * r * s, y_top - r * flat * .6 + v.co.y * r * flat, c.z + v.co.z * r * s))


def ornaments():
    bm = bmesh.new()
    r = RAIL
    front = -DEPTH * .96                                   # the carving stands on the moulding's crown
    back = -DEPTH * .35                                    # its flat back, deep enough to show a side past the rail
    ox, oz = W / 2 + r, H / 2 + r                          # the outer corner
    # the corner cartouches: two C-scrolls running out along the rails from the corner and rolling in towards the
    # picture, a fan of fluted leaves between them spreading from a knob near the inner corner out to the outer corner
    for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        O = Vector((sx * ox, 0, sz * oz))
        for D, N in ((Vector((-sx, 0, 0)), Vector((0, 0, -sz))), (Vector((0, 0, -sz)), Vector((-sx, 0, 0)))):
            S = O + D * (.18 * r) + N * (.14 * r)
            volute(bm, S, D, N, 1.3 * r, .44 * r, .42 * r, .5 * r, .3 * r, front, back, 1.05, .45, bow=.16 * r)
        K = O + Vector((-sx, 0, -sz)) * (.66 * r)
        out = Vector((sx, 0, sz)).normalized()
        for a, L in ((-50, .74), (-25, .9), (0, .98), (25, .9), (50, .74)):
            q = Matrix.Rotation(math.radians(a), 3, "Y") @ out
            leaf(bm, K, K + q * (L * r), .42 * r, .24 * r, front + .02, back, groove=.55)
        knob(bm, K, .27 * r, front - .07 * r)
    # the crests: a fleur-de-lis on the top rail (beads at its foot, a faceted middle petal rising past the frame, two
    # side petals rolling out and down into eyes); below, a smaller one hanging down with a fluted shell above it
    for oz_, sc, top in ((1, 1.0, True), (-1, .85, False)):
        o = Vector((0, 0, oz_))
        T0 = Vector((0, 0, oz_ * (H / 2 + .5 * r)))        # the rail's middle line
        Te = Vector((0, 0, oz_ * (H / 2 + r)))             # the rail's outer edge
        R = r * sc
        leaf(bm, T0 - o * (.05 * R), Te + o * ((.95 if top else .75) * R), .72 * R, .44 * R, front, back,
             groove=0.0, ridge=True, shape="lily")
        for sgn in (-1, 1):
            side = Vector((sgn, 0, 0))
            S = T0 + o * (.2 * R) + side * (.12 * R)
            volute(bm, S, side, -o, .82 * R, -.48 * R, .4 * R, .46 * R, .3 * R, front, back, 1.0, .45, bow=.1 * R)
        if top:
            for dx, rb in ((-.25, .17), (0, .2), (.25, .17)):
                knob(bm, T0 - o * (.14 * r) + Vector((dx * r, 0, 0)), rb * r, front - .02 * r, 5, .8)
        else:
            F = T0 + o * (.1 * R)
            for a, L in ((-60, .42), (-30, .52), (0, .56), (30, .52), (60, .42)):
                q = Matrix.Rotation(math.radians(a), 3, "Y") @ (-o)
                leaf(bm, F, F + q * (L * R), .32 * R, .2 * R, front + .02, back, groove=.55)
            knob(bm, F, .14 * R, front - .03 * r, 4, .8)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ver = argv[0] if argv else "v1"
    keep = sys.argv
    sys.argv = ["x", "--", "none", "x"]
    import pg_g3_scaffold as G                           # its render helpers (importing it resets the scene: first)
    sys.argv = keep
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G3 portrait being restored")
    bpy.context.scene.collection.children.link(coll)
    fr = pg_parts.gilt_frame("pg_g3_restored_portrait", W, H, rail=RAIL, depth=DEPTH, corners=None, canvas=True, collection=coll)
    CARVING = False                                      # the user (12-11): "그냥 장식 하지 말고" - the plain gilt frame only
    orn = k.new_object("pg_g3_restored_portrait carving", ornaments() if CARVING else bmesh.new(), coll, ("gold",))
    orn.data.shade_smooth()
    try:
        orn.data.set_sharp_from_angle(angle=math.radians(48))
    except AttributeError:
        pass
    canvas = next(o for o in coll.objects if o.name.endswith("canvas"))
    tri = sum(len(p.vertices) - 2 for o in (fr, orn, canvas) for p in o.data.polygons)
    print("PORTRAIT frame %.2f x %.2f  tris %d" % (W + 2 * RAIL, H + 2 * RAIL, tri))
    # preview the canvas with the sheet's painting (the atlas cell is pg-floor's; only for this still)
    cm = bpy.data.materials.new("preview canvas")
    cm.use_nodes = True
    nt = cm.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tx = nt.nodes.new("ShaderNodeTexImage")
    tx.image = bpy.data.images.load(REF)
    tx.extension = 'CLIP'
    mp = nt.nodes.new("ShaderNodeMapping")
    iw, ih = tx.image.size
    x0, y0, x1, y1 = 72, 92, 362, 348                    # the painting inside the sheet's frame (pixels, top-left origin)
    mp.inputs["Scale"].default_value = ((x1 - x0) / iw, (y1 - y0) / ih, 1)
    mp.inputs["Location"].default_value = (x0 / iw, 1 - y1 / ih, 0)
    uv = nt.nodes.new("ShaderNodeUVMap")
    nt.links.new(uv.outputs["UV"], mp.inputs["Vector"])
    nt.links.new(mp.outputs["Vector"], tx.inputs["Vector"])
    nt.links.new(tx.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = .6
    canvas.data.materials.clear()
    canvas.data.materials.append(cm)
    # gold preview: warmer and shinier than the slot's flat colour
    g = k.slot("gold")
    p = next(n for n in g.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    p.inputs["Base Color"].default_value = (1.0, 0.62, 0.10, 1)
    p.inputs["Metallic"].default_value = 0.65
    p.inputs["Roughness"].default_value = 0.36
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g3_portrait.blend"))
    # still: reuse the scaffold script's render helpers
    sc, cam = G.setup_scene()
    out = os.path.join(STILLS, "pg_g3_portrait_%s.png" % ver)
    G.shoot(sc, cam, (0, 0, 0), 9.4, (1000, 860), out, view=(0.12, -1.0, 0.1))
    G.whiten(out)
    close = os.path.join(STILLS, "pg_g3_portrait_%s_corner.png" % ver)
    G.shoot(sc, cam, (W / 2, 0, H / 2), 3.6, (800, 800), close, view=(0.35, -1.0, 0.25))
    G.whiten(close)
    G.side_by_side([REF, out, close], os.path.join(STILLS, "pg_g3_portrait_%s_cmp.png" % ver), h=600)


main()
