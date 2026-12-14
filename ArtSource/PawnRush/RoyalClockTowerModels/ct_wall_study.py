"""Wall study (main chat, R1098, 2026-12-14; the user: "지금 다 벽들이 잘게 나눠져 있어 시트 벽 한 번 봐주고 어떻게 하면
이렇게 벽을 모양이랑 두께감을 낼 수 있는 지 생각해서 결론을 내려봐"). One A01 bay built the way the sheet draws it - a body
D deep (the sheet: ~1/3 of the bay), bands and the cap rounded as whole members (their nose and outer corners round,
the joints inside them thin lines), the sheet's measured heights - beside the sheet cell and ct-shell's current bay
(ct_z1_a01_bay.blend, read only), one camera. Not a model for the tower: a test of the method for ct_walls.py.

    blender -b --factory-startup --python ct_wall_study.py -- stills/wall_study [D]
"""
import math, os, random, sys
H_ = r"C:\Users\Makebot2\Documents\GitHub\ChessFight\ArtSource\PawnRush\RoyalClockTowerModels"
sys.path.insert(0, H_)
import ct_kit as k   # noqa: E402
import ct_walls as w   # noqa: E402
import bpy   # noqa: E402
from mathutils import Matrix   # noqa: E402

args = sys.argv[sys.argv.index("--") + 1:]
OUT = args[0]
D = float(args[1]) if len(args) > 1 else 2.8       # the wall's depth (the sheet: ~0.3-0.4 of the bay's width)
W, H = 8.6, 23.2
Q = .6                                            # a stone's depth into the wall (the quoins' return)
CAM = dict(target=(W * .5, 0.0, 11.6), yaw=26, pitch=20, dist=105, lens=85)
rng = random.Random(11)


import bmesh   # noqa: E402
from mathutils import Vector   # noqa: E402
MEMBER = "--member" in args or True                # round the member's outer edges, not every stone all round


def _key(e):
    a, b = e.verts[0].co, e.verts[1].co
    d = b - a
    ax = max(range(3), key=lambda i: abs(d[i]))
    if ax == 0:
        return ("x", round(a.y, 3), round(a.z, 3))
    if ax == 1:
        return ("y", round(a.x, 3), round(a.z, 3))
    return ("z", round(a.x, 3), round(a.y, 3))


def member_block(m, x0, x1, z0, z1, y0, y1, passes, small=.022, back=True):
    """A stone of a band / cap / corbel: the box, then each pass ([(axis, p, q), ...], radius, segments) rounds those
    edges (the member's nose and outer corners: a big round), then every edge still sharp gets `small` (a joint: a thin
    line, not a groove). UVs onto one drawn stone, as ct_walls.block."""
    bm, uvl = w._box_bm(x0, x1, y0, y1, z0, z1, w.STONE)
    for keys, r, seg in passes:
        ks = {(t, round(p, 3), round(q, 3)) for t, p, q in keys}
        bm.normal_update()
        es = [e for e in bm.edges if _key(e) in ks and e.is_manifold and e.calc_face_angle(0) > math.radians(60)]
        if es:
            bmesh.ops.bevel(bm, geom=es + list({v for e in es for v in e.verts}), offset=r, segments=seg, profile=.5,
                            affect="EDGES", clamp_overlap=True)
    bm.normal_update()
    es = [e for e in bm.edges if e.is_manifold and e.calc_face_angle(0) > math.radians(60)]
    if es and small > 0:
        bmesh.ops.bevel(bm, geom=es + list({v for e in es for v in e.verts}), offset=small, segments=2, profile=.5,
                        affect="EDGES", clamp_overlap=True)
    for f in bm.faces:
        f.material_index = w.STONE
        f.smooth = True
    bm.normal_update()
    if back:
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.normal.y > .5 and f.calc_center_median().y > y1 - .05],
                         context="FACES")
    w._uv_project(bm, uvl, bm.faces, Vector(((x0 + x1) * .5, (y0 + y1) * .5, (z0 + z1) * .5)), Vector((1, 0, 0)),
                  Vector((0, 0, 1)), Vector((0, 1, 0)), (x1 - x0, z1 - z0), rng.choice(w.STONE_RECTS), w.TILE[w.STONE])
    m.add(bm, uvl)


def side_block(m, a, b, z0, z1, y0, y1, member=None, **kw):
    """A stone on the right side face (x = W): a .. b along the side from the front corner, y0 .. y1 into the wall."""
    t = w.Mesh()
    if member is not None:
        member_block(t, a, b, z0, z1, y0, y1, member, **kw)
    else:
        w.block(t, a, b, z0, z1, y0, y1, rng=rng, tilt=0, push=0, **kw)
    t.bm.transform(w.frame((W, 0.0), (W, D)))
    m.add(t.bm, t.uv)


def nose(x0, x1, z0, z1, y0, rt, rb, corner=None):
    """The passes of a member stone whose front is at y0: its front-top edge round rt, front-bottom rb; corner: the x of
    an outer corner of the member at this stone's end (its vertical edge and its top's return rounded too)."""
    top = [("x", y0, z1)]
    bot = [("x", y0, z0)]
    if corner is not None:
        top += [("z", corner, y0), ("y", corner, z1)]
        bot += [("y", corner, z0)]
    return [(top, rt, 4), (bot, rb, 3)]


def fill(a, b, cycle, start=0.0):
    """Joints from a to b with lengths taken in turn from `cycle`, the first one `start` shorter (half-bond); a stump
    under 45 % of a stone joins its neighbour."""
    xs, x, i = [a], a, 0
    first = True
    while True:
        L = cycle[i % len(cycle)] - (start if first else 0.0)
        first = False
        i += 1
        if b - (x + L) < .45 * cycle[i % len(cycle)]:
            break
        x += L
        xs.append(x)
    xs.append(b)
    return xs


def band(m, z0, z1, p, cycle, bev, seg=3, side_cycle=(1.5,)):
    """A projecting band (plinth step, string course, impost): its front from -p to W + p, `p` proud, and turned round
    the right corner back to the wall's back; long stones, a fat rounded nose."""
    d = p + .55
    xs = fill(-p, W + p, cycle, cycle[0] * .5)
    za, zb = z0 + .01, z1 - .01
    for x0, x1 in zip(xs, xs[1:]):
        a, b = x0 + .01, x1 - .01
        if MEMBER:
            member_block(m, a, b, za, zb, -p, -p + d, nose(a, b, za, zb, -p, bev, bev * .45,
                                                           corner=b if x1 >= W + p - 1e-6 else None))
        else:
            w.block(m, a, b, za, zb, -p, -p + d, bev=bev, seg=seg, rng=rng, tilt=0, push=0)
    ss = fill(-p + d, D, side_cycle)
    for s0, s1 in zip(ss, ss[1:]):
        if MEMBER:
            side_block(m, s0 + .01, s1 - .01, za, zb, -p, -p + d,
                       member=nose(s0 + .01, s1 - .01, za, zb, -p, bev, bev * .45))
        else:
            side_block(m, s0 + .01, s1 - .01, za, zb, -p, -p + d, bev=bev, seg=seg)


def field(m, z0, z1, n, cycle, side_cycle, holes=(), bev=None):
    """n courses from z0 to z1: the front face from 0 to W (stopping round the holes) and the right side from the
    corner to the back, the corner stones turning by turns (a quoin a course)."""
    ch = (z1 - z0) / n
    for i in range(n):
        za, zb = z0 + i * ch, z0 + (i + 1) * ch
        even = i % 2 == 0
        end = W if even else W - Q
        spans, x = [], 0.0
        for a, b in w._blocked(holes, za, zb):
            if a > x:
                spans.append((x, a))
            x = max(x, b)
        if end > x:
            spans.append((x, end))
        for a, b in spans:
            if b - a < .3:
                continue
            xs = fill(a, b, cycle, cycle[0] * .5 if i % 2 else 0.0) if b - a > cycle[0] * 1.2 else [a, b]
            for x0, x1 in zip(xs, xs[1:]):
                w.block(m, x0 + .009, x1 - .009, za + .009, zb - .009, 0.0, Q, bev=bev, rng=rng, tilt=0, push=0)
        ss = fill(Q if even else 0.0, D, side_cycle, 0.0 if even else side_cycle[0] * .3)
        for s0, s1 in zip(ss, ss[1:]):
            side_block(m, s0 + .009, s1 - .009, za + .009, zb - .009, 0.0, Q, bev=bev)


def corbel(m, x0, x1, z0, z1, p, side=False):
    """A corbel: a smaller block under a bigger one, both standing out."""
    zm = z0 + (z1 - z0) * .45
    # the sheet's end brackets: a block, and under it a rounded console sweeping back into the wall
    lo = (x0 + .1, x1 - .1, z0, zm - .01, -p * .8, .3)
    hi = (x0, x1, zm, z1 - .01, -p, .3)
    lo_pass = [([("x", lo[4], lo[2])], (zm - z0) * .75, 5), ([("x", lo[4], lo[3])], .05, 2)]
    hi_pass = nose(hi[0], hi[1], hi[2], hi[3], hi[4], .12, .08)
    if side:
        side_block(m, *lo, member=lo_pass)
        side_block(m, *hi, member=hi_pass)
    else:
        member_block(m, *lo, lo_pass)
        member_block(m, *hi, hi_pass)


def build():
    col = w.collection("proto bay")
    m = w.Mesh()
    # the window: the sheet's casing 0.5 of the bay, sill 10.3, the ring's top under the corbels; a casing through the
    # whole depth (the reveal shows the wall's thickness)
    hole = w.arch_window(m, rng, W * .5, sill=10.3, w=4.2, spring=16.3, ring=.85, fr=.5, open_=True, depth=D - .05)
    # the foot: two steps, long stones, round noses (the sheet: 1.7 m and 0.7 m, 0.5 and 0.25 out)
    band(m, 0.0, 1.05, .5, (2.6, 2.2), .16, side_cycle=(1.7, 1.6))
    band(m, 1.05, 1.8, .25, (2.3, 2.0), .12, side_cycle=(1.6, 1.5))
    # the lower storey: four courses of big blocks
    field(m, 1.8, 7.3, 4, (2.3, 2.0), (1.5, 1.3), bev=.075)
    # the string course: one fat course 1.6 tall, 0.55 out, round-nosed (the sheet's strongest line)
    band(m, 7.3, 8.6, .55, (2.4, 2.1), .24, seg=4, side_cycle=(1.7, 1.6))
    # the upper storey: near-square stones, two either side of the window
    field(m, 8.6, 20.7, 15, (1.15, 1.0), (1.4, 1.3), holes=[hole], bev=.05)
    # the impost ears: from the casing to the corner and round it (the sheet: 1.2 tall, 0.45 out)
    r = 2.1 + .03
    for a, b in ((-.45, W * .5 - r), (W * .5 + r, W + .45)):
        xs = fill(a, b, (1.25, 1.05))
        for x0, x1 in zip(xs, xs[1:]):
            aa, bb = x0 + .01, x1 - .01
            member_block(m, aa, bb, 13.6, 14.7, -.45, .4,
                         nose(aa, bb, 13.6, 14.7, -.45, .2, .09, corner=bb if x1 >= W + .45 - 1e-6 else None))
    ss = fill(.4, D, (1.3, 1.2))
    for s0, s1 in zip(ss, ss[1:]):
        side_block(m, s0 + .01, s1 - .01, 13.6, 14.7, -.45, .4, member=nose(s0 + .01, s1 - .01, 13.6, 14.7, -.45, .2, .09))
    # the cornice: four corbels across the front (big end brackets, two square ones), one on the side
    corbel(m, 0.0, 1.3, 18.9, 20.69, .6)
    corbel(m, W - 1.3, W, 18.9, 20.69, .6)
    for cx in (W / 3, 2 * W / 3):
        member_block(m, cx - .5, cx + .5, 19.6, 20.68, -.5, .3, nose(cx - .5, cx + .5, 19.6, 20.68, -.5, .1, .1))
    corbel(m, D * .5 - .55, D * .5 + .55, 18.9, 20.69, .55, side=True)
    # the cap: one slab course 1.55 thick, 0.8 out on the front and the side, its stones laid front to back
    # (headers: the sheet's top shows joints running back); the slab's nose and corner round, the joints thin lines
    p = .8
    z0, z1 = 20.7, 22.4
    xs = fill(-p, W + p, (1.2, 1.05))
    for x0, x1 in zip(xs, xs[1:]):
        if x1 > W + p - .01:                       # the corner: split along the side (the sheet: 2-3 stones there)
            ys = fill(-p, D, (1.4, 1.3))
            for i, (y0, y1) in enumerate(zip(ys, ys[1:])):
                a, b, c0, c1 = x0 + .01, x1, y0 + .01, y1 - .01
                top = [("y", b, z1), ("z", b, c0)] if i == 0 else [("y", b, z1)]
                bot = [("y", b, z0)]
                if i == 0:
                    top += [("x", c0, z1), ("z", b, c0)]
                    bot += [("x", c0, z0)]
                member_block(m, a, b, z0, z1, c0, c1, [(top, .3, 4), (bot, .12, 3)], back=False)
        else:
            a, b = x0 + .01, x1 - .01
            member_block(m, a, b, z0, z1, -p, D, [([("x", -p, z1)], .3, 4), ([("x", -p, z0)], .12, 3)], back=False)
    # the coping at the back of the top (the sheet's raised strip)
    xs = fill(.2, W - .2, (2.0, 1.8))
    for x0, x1 in zip(xs, xs[1:]):
        a, b = x0 + .01, x1 - .01
        member_block(m, a, b, 22.4, 23.2, D * .45, D - .15, [([("x", D * .45, 23.2)], .14, 3)], back=False)
    # the body behind the joints, the window cut through it
    w.core(m, 0.0, W, 0.0, 22.4, y=.3, holes=[hole])
    ob = m.obj("proto bay", col)
    return ob


def side_by_side(pngs, out_png, height=760):
    """The sheet cell, then the renders trimmed to their content, each `height` tall, 24 px apart."""
    import numpy as np
    imgs = []
    for i, p in enumerate(pngs):
        a = k._pg._img(p)
        if i:
            a = w.trim(a)
        h, wd = a.shape[:2]
        s = height / h
        yi = np.minimum((np.arange(height) / s).astype(int), h - 1)
        xi = np.minimum((np.arange(int(wd * s)) / s).astype(int), wd - 1)
        imgs.append(a[yi][:, xi])
    width = sum(i.shape[1] for i in imgs) + 24 * (len(imgs) - 1)
    c = np.ones((height, width, 4), np.float32)
    x = 0
    for i in imgs:
        c[:, x:x + i.shape[1]] = i
        x += i.shape[1] + 24
    o = bpy.data.images.new(os.path.basename(out_png), width, height)
    o.pixels.foreach_set(np.ascontiguousarray(c).ravel())
    o.filepath_raw = out_png
    o.file_format = "PNG"
    o.save()
    bpy.data.images.remove(o)


def shot(png):
    c = CAM
    w.render(png, c["target"], c["yaw"], c["pitch"], c["dist"], size=(700, 900), lens=c["lens"])


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    # 1. the current bay (ct-shell's), the same camera
    bpy.ops.wm.open_mainfile(filepath=os.path.join(H_, "ct_z1_a01_bay.blend"))
    for o in list(bpy.data.objects):
        if o.type in ("CAMERA", "LIGHT"):
            bpy.data.objects.remove(o, do_unlink=True)
    shot(os.path.join(OUT, "bay_current.png"))
    # 2. the test bay
    bpy.ops.wm.read_factory_settings(use_empty=True)
    ob = build()
    print("PROTO tris", k.tris([ob]), "D", D)
    shot(os.path.join(OUT, "bay_proto.png"))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "proto_bay.blend"))
    ref = os.path.join(H_, "stills", "z1", "ref", "a01_wall_bay.png")
    side_by_side([ref, os.path.join(OUT, "bay_current.png"), os.path.join(OUT, "bay_proto.png")],
                 os.path.join(OUT, "bay_three.png"))
    print("PROTO done")
