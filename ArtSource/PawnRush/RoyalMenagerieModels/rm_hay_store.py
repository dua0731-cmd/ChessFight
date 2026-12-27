"""The royal hay store on the east tier (R1121, 2026-12-27 night; the user, a picture of the bare yellow block that stood
there: "모델링 다시 해서 우리 게임의 분위기에 맞게 해주고 그래픽도 업그레이드 시킬 것"). It closes the tier's south part, which the way
does not use (bearings 96 .. 142, 2.8 m high: the graybox block and its collider stay as they are).

An arcade in the menagerie's own words (RM_A2, sheets A02 · A04 · A06): candy-striped columns with gold feet and heads,
marble arches between them, under them the hay - bales tied with twine, loose straw on top, behind low honey-wood lattice
gates - a cornice with a gold bead, and on the roof a terrace in chess squares of pink and cream marble behind a white
rail with gold balls, clipped bushes in gold-rimmed pots. The end the kangaroos' side looks at has a barn door. A sheet
of its own it never had."""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh
import bpy
from mathutils import Matrix, Vector

import rm_ashlar as ra
import rm_kit as k
import rm_rings as rr
import rm_t0_winch as w
import rm_z1_tigers as z1

B0, B1 = 96.0, 142.0
Y0, Y1 = rr.L1, rr.L1 + 2.8
FACE = rr.TIER_R0 - rr.PROUD
FOOT, SPRING, RISE, HEAD = .16, 1.42, .52, 2.12        # from Y0: the sill, where the arches begin, how far they rise, the lintel
DEEP = .42                                              # the arcade's thickness
UP = Vector((0, 0, 1))


def quick(name, bm, col, slots, at=(0, 0, 0), bev=None):
    """rm_t0_winch._obj without a scene update for every piece (1500 of them took a minute and a half)."""
    ob = k.new_object(name, bm, col, slots)
    ob.matrix_world = Matrix.Translation(Vector(at))
    k.surface_uvs(ob)
    if bev and bev >= .02:          # nobody comes nearer than 8 m: a finer edge than that is not seen (it cost half the triangles)
        k.bevel(ob, bev, 2 if bev > .03 else 1)
    return ob


def strip(name, col, slot, fr, u0, u1, o0, o1, z0, z1_, bev=.02, seg=None):
    """A closed piece along a face: u0 .. u1, o0 .. o1 before it, z0 .. z1."""
    bm = bmesh.new()
    n = max(1, int(math.ceil((u1 - u0) / (seg or fr.seg) - .05)))
    ring = []
    for i in range(n + 1):
        u = u0 + (u1 - u0) * i / n
        ring.append([bm.verts.new(fr.at(u, z, o)) for o, z in ((o0, z0), (o1, z0), (o1, z1_), (o0, z1_))])
    for a, b in zip(ring, ring[1:]):
        for j in range(4):
            bm.faces.new((a[j], a[(j + 1) % 4], b[(j + 1) % 4], b[j]))
    bm.faces.new(list(reversed(ring[0])))
    bm.faces.new(ring[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return w._obj(name, bm, col, (slot,), (0, 0, 0), bev)


def lift(t):
    """The arch's curve over its opening, t 0 .. 1: a flat-topped oval."""
    x = abs(2 * t - 1)
    return (1 - x ** 2.4) ** (1 / 2.0)


def arch(col, fr, u0, u1):
    """The wall over one opening: from its arch up to the lintel, and a marble moulding with a gold key on its edge."""
    n, front, back = 14, .0, -DEEP
    bm = bmesh.new()
    rows = []
    for i in range(n + 1):
        t = i / n
        t = .5 - .5 * math.cos(math.pi * t)            # closer steps where it springs
        u, z = u0 + (u1 - u0) * t, Y0 + SPRING + RISE * lift(t)
        rows.append([bm.verts.new(fr.at(u, zz, o)) for zz, o in ((z, front), (Y0 + HEAD, front), (Y0 + HEAD, back), (z, back))])
    for a, b in zip(rows, rows[1:]):
        for j in range(4):
            bm.faces.new((a[j], a[(j + 1) % 4], b[(j + 1) % 4], b[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    parts = [w._obj("RM hay store arch", bm, col, ("panel",), (0, 0, 0), .012)]
    line = []
    for i in range(n + 1):
        t = .5 - .5 * math.cos(math.pi * i / n)
        line.append(fr.at(u0 + (u1 - u0) * t, Y0 + SPRING + RISE * lift(t), .015))
    parts.append(z1._tube("RM hay store arch moulding", col, "marble", line, .055, 6))
    um = (u0 + u1) / 2
    parts.append(strip("RM hay store key", col, "gold", fr, um - .10, um + .10, -.05, .085, Y0 + SPRING + RISE - .08, Y0 + HEAD + .03, .03))
    return parts


def column(col, fr, u):
    """A candy-striped column before a pier (sheet A03's post, sheet A06's gold foot and head)."""
    r, h = .135, HEAD - FOOT
    foot = fr.at(u, Y0 + FOOT, -.12)
    parts = [w._obj("RM hay store column foot", k.lathe([(0, 0), (.21, 0), (.21, .07), (.175, .12), (.185, .16), (.15, .2), (0, .2)], 20), col, ("gold",), foot)]
    ob = k.new_object("RM hay store column", k.lathe([(0, .18), (r, .18), (r * .94, h - .2), (0, h - .2)], 20, smooth=True), col, ("stripes",))
    ob.matrix_world = Matrix.Translation(foot)
    z1._striped_uvs(ob)
    k.surface_uvs(ob)
    parts.append(ob)
    cap = [(0, 0), (.14, 0), (.165, .03), (.14, .06), (.17, .13), (.215, .19), (.215, .25), (0, .25)]
    parts.append(w._obj("RM hay store column head", k.lathe(cap, 20), col, ("gold",), foot + UP * (h - .25)))
    return parts


def bale(col, fr, u0, u1, o0, o1, z0, z1_, rnd):
    """A bale: a soft block of straw, two twine bands sunk into it, stalks sticking out of its cut ends."""
    parts = [strip("RM hay bale", col, "straw", fr, u0, u1, o0, o1, z0, z1_, .07, seg=.8)]
    for f in (.26, .74):
        u, g = u0 + (u1 - u0) * f, .006
        loop = [fr.at(u, z0 - g, o1 - .06), fr.at(u, z0 + .05, o1 + g), fr.at(u, z1_ - .05, o1 + g), fr.at(u, z1_ + g, o1 - .06), fr.at(u, z1_ + g, o0 + .06)]
        parts.append(z1._tube("RM hay bale twine", col, "rope", loop, .019, 4))
    return parts


def straw(col, fr, u0, u1, o0, o1, z, count, rnd, size=.34):
    """Loose straw: a heap of flat curling stalks in one mesh."""
    bm = bmesh.new()
    for _ in range(count):
        base = fr.at(rnd.uniform(u0, u1), z + rnd.uniform(-.03, .05), rnd.uniform(o0, o1))
        a = rnd.uniform(0, 2 * math.pi)
        d = Vector((math.cos(a), math.sin(a), rnd.uniform(-.05, .75))).normalized()
        side = d.cross(UP).normalized() * rnd.uniform(.014, .024)
        ln, row = size * rnd.uniform(.5, 1.1), []
        for i in range(4):
            t = i / 3
            c = base + d * ln * t - UP * (ln * .55 * t * t)
            wd = side * (1 - .75 * t)
            row.append((bm.verts.new(c - wd), bm.verts.new(c + wd)))
        back = [(bm.verts.new(a.co - UP * .003), bm.verts.new(b.co - UP * .003)) for a, b in row]
        for p, q in zip(row, row[1:]):
            bm.faces.new((p[0], p[1], q[1], q[0])).smooth = True
        for p, q in zip(back, back[1:]):
            bm.faces.new((q[0], q[1], p[1], p[0])).smooth = True
    return w._obj("RM hay store straw", bm, col, ("straw",), (0, 0, 0), None)


def gate(col, fr, u0, u1):
    """A low lattice gate across an opening (sheet A06's trough): honey-wood frame, crossed laths, a gold hinge each side."""
    o, z0, z1_ = -.2, Y0 + FOOT + .05, Y0 + .82
    parts, t = [], .075
    for z in (z0 + t / 2, z1_ - t / 2):
        n = max(1, int(math.ceil((u1 - u0) / 1.4)))
        for i in range(n):
            parts.append(w._beam("RM hay store gate rail", col, "wood", fr.at(u0 + (u1 - u0) * i / n, z, o), fr.at(u0 + (u1 - u0) * (i + 1) / n, z, o), t, .012))
    for u in (u0 + .05, (u0 + u1) / 2, u1 - .05):
        parts.append(w._beam("RM hay store gate stile", col, "wood", fr.at(u, z0, o + .01), fr.at(u, z1_ + .03, o + .01), .09, .014))
    n = max(2, int(round((u1 - u0) / .42)))
    for i in range(n):
        a, b = u0 + (u1 - u0) * i / n, u0 + (u1 - u0) * (i + 1) / n
        for p, q, d in ((a, b, .012), (b, a, -.012)):
            parts.append(w._rod("RM hay store gate lath", col, "wood", fr.at(p, z0 + .05, o + d), fr.at(q, z1_ - .05, o + d), .024, 4))
    for u in (u0 + .05, u1 - .05):
        for z in (z0 + .16, z1_ - .16):
            parts.append(w._ball("RM hay store gate hinge", col, "gold", fr.at(u, z, o + .06), .035, 4))
    return parts


def barn_door(col, fr, u0, u1):
    """The big door in the middle of the north end: two honey-wood leaves filling the arch, planks, crossed braces, gold
    straps and rings."""
    parts, o = [], -.2
    um = (u0 + u1) / 2
    n = 12
    for i in range(n):
        a, b = u0 + (u1 - u0) * i / n, u0 + (u1 - u0) * (i + 1) / n
        t = ((a + b) / 2 - u0) / (u1 - u0)
        parts.append(strip("RM hay store door plank", col, "wood", fr, a + .006, b - .006, o - .05, o, Y0 + FOOT, Y0 + SPRING + RISE * lift(t) + .06, .02))
    for s in (-1, 1):
        a, b = (u0 + .06, um - .03) if s < 0 else (um + .03, u1 - .06)
        z0, z1_ = Y0 + FOOT + .12, Y0 + SPRING - .02
        for z in (z0, (z0 + z1_) / 2, z1_):
            parts.append(strip("RM hay store door ledge", col, "wood", fr, a, b, o, o + .05, z - .06, z + .06, .014))
        for lo, hi in ((z0, (z0 + z1_) / 2), ((z0 + z1_) / 2, z1_)):
            p, q = (a + .05, b - .05) if (s < 0) == (lo == z0) else (b - .05, a + .05)
            parts.append(w._beam("RM hay store door brace", col, "wood", fr.at(p, lo + .05, o + .022), fr.at(q, hi - .05, o + .022), .08, .012))
        for z in (z0, z1_):
            h = (a, a + .55) if s < 0 else (b - .55, b)
            parts.append(strip("RM hay store door strap", col, "gold", fr, h[0], h[1], o + .045, o + .068, z - .032, z + .032, .008))
        ring = um + s * .16
        circle = [fr.at(ring + .075 * math.sin(2 * math.pi * i / 16), Y0 + 1.02 + .075 * math.cos(2 * math.pi * i / 16), o + .075) for i in range(17)]
        parts.append(z1._tube("RM hay store door ring", col, "gold", circle, .014, 6))
    return parts


def arcade(col, fr, u0, u1, bays, rnd, door=None):
    """One side of the store: `bays` arches from u0 to u1, hay behind each (a barn door in bay `door`)."""
    parts, step, pier = [], (u1 - u0) / bays, .21
    parts.append(strip("RM hay store sill", col, "marble", fr, u0, u1, -DEEP, .05, Y0 - .01, Y0 + FOOT, .03))
    for i in range(bays + 1):
        u = u0 + step * i
        a, b = max(u0, u - pier), min(u1, u + pier)
        parts.append(strip("RM hay store pier", col, "marble", fr, a, b, -DEEP, -.03, Y0 + FOOT, Y0 + HEAD, .02))
        if 0 < i < bays:
            parts += column(col, fr, u)
    for i in range(bays):
        a, b = u0 + step * i + pier, u0 + step * (i + 1) - pier
        parts += arch(col, fr, a, b)
        if i == door:
            parts += barn_door(col, fr, a, b)
            continue
        parts += gate(col, fr, a, b)
        # the hay: a front row of bales two high, a third row set back, one lying askew, straw over them
        n, top = 2, Y0 + FOOT
        width = (b - a) / n
        for row in range(2):
            for j in range(n):
                cut = rnd.uniform(-.03, .03)
                parts += bale(col, fr, a + width * j + .015, a + width * (j + 1) - .015, -1.35, -.50 + cut, top + .53 * row, top + .53 * (row + 1) - .012, rnd)
        lean = rnd.uniform(.1, .45)
        parts += bale(col, fr, a + (b - a - width) * lean, a + (b - a - width) * lean + width, -1.5, -.78, top + 1.06, top + 1.56, rnd)
        parts.append(straw(col, fr, a + .05, b - .05, -1.2, -.42, top + 1.07, 44, rnd))
        parts.append(straw(col, fr, a + .1, b - .1, -.40, -.05, Y0 + FOOT + .01, 12, rnd, .26))
        parts.append(strip("RM hay store dark", col, "walnut", fr, a - pier, b + pier, -1.62, -1.54, Y0, Y0 + HEAD, .0))
    # the lintel, a gold bead, the cornice
    parts.append(strip("RM hay store lintel", col, "marble", fr, u0, u1, -DEEP, .025, Y0 + HEAD, Y0 + 2.36, .015))
    parts.append(strip("RM hay store bead", col, "gold", fr, u0, u1, -.1, .055, Y0 + 2.36, Y0 + 2.42, .022))
    parts.append(strip("RM hay store frieze", col, "panel", fr, u0, u1, -DEEP, .0, Y0 + 2.42, Y0 + 2.62, .01))
    parts.append(strip("RM hay store cornice", col, "marble", fr, u0, u1, -DEEP, .12, Y0 + 2.62, Y0 + 2.83, .04))
    return parts


def rail(col, fr, u0, u1, bays):
    """The roof's rail: sheet A04's white bars between striped posts with gold balls, over every pier."""
    parts, step, o, z = [], (u1 - u0) / bays, -.16, Y1 + .02
    for i in range(bays):
        a, b = u0 + step * i, u0 + step * (i + 1)
        m = max(1, int(math.ceil(step / 1.3)))
        for zz in (.12, .62):
            for j in range(m):
                parts.append(w._beam("RM hay store rail", col, "marble", fr.at(a + step * j / m, z + zz, o), fr.at(a + step * (j + 1) / m, z + zz, o), .07, .018))
        n = max(2, int(round(step / .3)))
        for j in range(1, n):
            u = a + step * j / n
            parts.append(w._rod("RM hay store baluster", col, "marble", fr.at(u, z + .12, o), fr.at(u, z + .62, o), .027, 4))
    for i in range(1, bays):
        parts += z1.candy_post(col, fr.at(u0 + step * i, z, o), .74, r=.075, base_r=.12, ball_r=.085, name="RM hay store post")
    return parts


def corner(col, b, r):
    """A square marble pier at the store's corner with a pink inset, a gold cap and a big gold ball."""
    n, t = rr.out_dir(b), Vector((rr.out_dir(b).y, -rr.out_dir(b).x, 0))
    turn = math.radians(-b)
    c = rr.P(b, r, Y0)
    parts = []
    for name, slot, half, z0, z1_, bev in (("foot", "marble", .36, -.01, .24, .035), ("shaft", "marble", .30, .22, 2.5, .03), ("cap", "marble", .38, 2.5, 2.72, .04),
                                           ("gold", "gold", .33, 2.72, 2.80, .02), ("block", "marble", .29, 2.80, 3.36, .035), ("plate", "gold", .23, 3.36, 3.42, .02)):
        ob = w._box("RM hay store corner " + name, col, slot, (half * 2, half * 2, z1_ - z0), c + UP * ((z0 + z1_) / 2), None, bev)
        ob.rotation_euler = (0, 0, turn)
        parts.append(ob)
    for d in (n, -n, t, -t):
        ob = w._box("RM hay store corner inset", col, "inset", (.34, .34, 1.7), c + d * .142 + UP * 1.36, None, .02)
        ob.rotation_euler = (0, 0, turn)
        parts.append(ob)
    parts.append(w._ball("RM hay store corner ball", col, "gold", c + UP * 3.6, .2, 24))
    return parts


def pot(col, at, rnd, size=.62):
    """A gold-rimmed fluted pot with a clipped round bush (sheet A07)."""
    import rm_z6_cage as z6
    parts = []
    s = size / .62
    prof = [(0, 0), (.30, 0), (.30, .06), (.2, .1), (.2, .15), (.40, .30), (.46, .48), (.42, .60), (.44, .62), (0, .62)]
    parts.append(w._obj("RM hay store pot", k.lathe([(a * s, b * s) for a, b in prof], 28), col, ("marble",), at))
    parts.append(rr.hring("RM hay store pot rim", col, "gold", .43 * s, .05 * s, at + UP * .62 * s, 28, 8))
    parts.append(rr.hring("RM hay store pot foot", col, "gold", .29 * s, .035 * s, at + UP * .04 * s, 24, 6))
    # (seen from 8 m and more: a small bush's leaves, drawn half as big again)
    c, grow = at + UP * (.62 + .44) * s, .56 * s / .32
    for ob in z6.bush(col, c, .32, rnd, (1.0, 1.0, 1.0)):
        ob.matrix_world = Matrix.Translation(c) @ Matrix.Scale(grow, 4)
        parts.append(ob)
    return parts


def terrace(col):
    """The roof: chess squares of pink and cream marble in a cream border, pots at the corners of a big middle board."""
    parts = []
    y, cell, edge = Y1, 1.9, .62
    lo, hi = B0 + math.degrees(edge / 45), B1 - math.degrees(edge / 45)
    r0, r1 = FACE + edge, rr.TIER_R1 - edge
    parts.append(rr.block("RM hay store roof", col, "marble", B0, B1, FACE + .05, rr.TIER_R1, y - .22, y + .012, seg=2.0, bev=.0))
    nr = int(round((r1 - r0) / cell))
    na = int(round(math.radians(hi - lo) * (r0 + r1) / 2 / cell))
    na += na % 2
    for i in range(nr):
        ra_, rb = r0 + (r1 - r0) * i / nr, r0 + (r1 - r0) * (i + 1) / nr
        for j in range(na):
            if (i + j) % 2:
                continue
            a0, a1 = lo + (hi - lo) * j / na, lo + (hi - lo) * (j + 1) / na
            parts.append(rr.block("RM hay store square", col, "inset", a0, a1, ra_, rb, y - .02, y + .028, seg=2.0, bev=None))
    for a, b, ra_, rb in ((lo, hi, r0 - .07, r0), (lo, hi, r1, r1 + .07)):
        parts.append(rr.block("RM hay store roof line", col, "gold", a, b, ra_, rb, y - .02, y + .03, seg=2.0, bev=.01))
    rnd = random.Random(8)
    for r, spots in ((r0 + .75, (.09, .37, .63, .91)), (r1 - .75, (.2, .8))):
        for f in spots:
            parts += pot(col, rr.P(lo + (hi - lo) * f, r, y + .02), rnd, .72)
    return parts


def store(col):
    old, w._obj = w._obj, quick
    try:
        parts = _store(col)
    finally:
        w._obj = old
    # its 1400 pieces' modifiers in one go (pg_kit.join works the whole scene out again for every single one)
    dg = bpy.context.evaluated_depsgraph_get()
    done = [bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg) for o in parts]
    for o, me in zip(parts, done):
        o.modifiers.clear()
        o.data = me
    kit = sys.modules[k.join.__module__]
    old, kit.apply_modifiers = kit.apply_modifiers, lambda o: o
    try:
        return [k.join(parts, "RM hay store")]
    finally:
        kit.apply_modifiers = old


def _store(col):
    rnd, parts = random.Random(12), []
    ring = ra.Ring(FACE, B0, 1)
    length = math.radians(B1 - B0) * FACE
    parts += arcade(col, ring, .3, length - .3, 8, rnd)
    parts += rail(col, ring, .3, length - .3, 8)
    deep = rr.TIER_R1 + rr.PROUD - FACE
    for b, way, door in ((B0, -1, 2), (B1, 1, None)):
        end = ra.End(FACE, b, way, .02)
        parts += arcade(col, end, .3, deep - .3, 5, rnd, door)
        parts += rail(col, end, .3, deep - .3, 5)
        for r in (FACE + .24, rr.TIER_R1 - .3):
            parts += corner(col, b - way * math.degrees(.24 / r), r)
    # the side to the bars (seen from outside only): plain panels
    parts.append(rr.block("RM hay store back", col, "panel", B0, B1, rr.TIER_R1 - .3, rr.TIER_R1 + rr.PROUD, Y0, Y1 - .15, seg=3.0, bev=.01))
    parts.append(rr.block("RM hay store back cornice", col, "marble", B0, B1, rr.TIER_R1 - .3, rr.TIER_R1 + rr.PROUD + .04, Y1 - .16, Y1 + .03, seg=3.0, bev=.03))
    parts += terrace(col)
    return parts


# ------------------------------------------------------------------ a look by itself

def look(out, only=None):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new("store")
    bpy.context.scene.collection.children.link(col)
    store(col)
    rr.tier_face(col, 84.0, 142.0, 0.0, rr.L1, face=False)
    hidden = bpy.data.collections.new("far")
    bpy.context.scene.collection.children.link(hidden)
    ra.tier_wall(6, [(142.0, 84.0, rr.L1, .14)], FACE, rr.TIER_R1 + rr.PROUD, ends=(None, None)).objects("RM z3 east wall", col, hidden)
    bpy.context.view_layer.update()
    by = {}
    dg = bpy.context.evaluated_depsgraph_get()
    for o in col.all_objects:
        me = o.evaluated_get(dg).data
        by[o.name.split(".")[0]] = by.get(o.name.split(".")[0], 0) + sum(len(p.vertices) - 2 for p in me.polygons)
    print("TRIS", sum(by.values()), sorted(by.items(), key=lambda a: -a[1])[:14], len(col.all_objects))
    k.preview_materials()
    sc, cam = k.still_setup(960, 540, lens=30)
    jobs = {"user": (rr.P(112, 40, 6.2), rr.P(88, 27, 10.0)), "front": (rr.P(106, 36, 5.8), rr.P(106, 28.5, 6.0)), "north": (rr.P(98, 44, 5.7), rr.P(84, 43, 6.6)), "top": (rr.P(117, 44, 6.6), rr.P(90, 36, 14.0))}
    for name, (to, frm) in jobs.items():
        if only and name not in only:
            continue
        cam.location = frm
        cam.rotation_euler = (to - frm).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = "%s/hay_%s.png" % (out, name)
        bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    look(a[0], a[1:])
