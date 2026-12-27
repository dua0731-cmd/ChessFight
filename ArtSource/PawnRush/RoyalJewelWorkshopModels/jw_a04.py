"""Sheet A04: saw carts, rails, the great saws, grindstones, troughs, ladders (R1123, 12-22)."""
import math, random
import jw_kit as k
from jw_kit import B, move, rot, arc, Vector
import jw_a01 as w
import jw_a02 as l
import jw_a03 as y3


def bolt(b, p, r, axis, slot="brass"):
    with b.at(k.axis_z(p, axis)):
        b.lathe([(r, 0), (r, r * .35), (r * .7, r * .7), (0, r * .8)], slot, 10)


def xbrace(b, p, q, wd, t, slot="steel"):
    p, q = Vector(p), Vector(q)
    with b.at(k.along(p, q - p)):
        b.box(((q - p).length * .5, 0, 0), ((q - p).length, t, wd), slot, min(wd, t) * .2)


# ------------------------------------------------------------------ rails (A04 2)

def rails(b, x0, x1, gauge=.6, h=.04, step=.9, pads=False):
    """Two steel rails with brass clips let into the floor (tops h over it), on marble sleepers flush with the deck.
    The track runs along x at y 0; the rail heads at y +-gauge. Over .1 high they show their whole I section (A04 2).
    pads: a short pad under each rail in place of a sleeper across (a wide track)."""
    n = max(1, round((x1 - x0) / step))
    full = h > .1
    for i in range(n):
        x = x0 + (x1 - x0) * (i + .5) / n
        if full:
            b.span((x - .30, -gauge - .5, -.24), (x + .30, gauge + .5, 0), "marble", .035)
        elif pads:
            for sg in (-1, 1):
                b.span((x - .17, sg * gauge - .205, -.02), (x + .17, sg * gauge + .205, .018), "marble", .012, ("-z",))
        else:
            b.span((x - .19, -gauge - .34, -.02), (x + .19, gauge + .34, .018), "marble", .012, ("-z",))
        for sg in (-1, 1):
            for q in (-1, 1):
                y = sg * gauge + q * (.17 if full else .13)
                t = .045 if full else .034
                b.span((x - .10, y - .075, .0), (x + .10, y + .075, t), "brass", .01, ("-z",))
                if full:
                    b.span((x - .055, y - q * .09 - .05, t * .6), (x + .055, y - q * .09 + .05, .10), "brass", .015)
                    b.cyl((x, y + q * .02, t), (x, y + q * .02, t + .05), .034, "brass", 6, .008)
    for sg in (-1, 1):
        y = sg * gauge
        if full:
            sec = [(-.115, 0), (.115, 0), (.115, .022), (.03, .045), (.024, h - .06), (.062, h - .045), (.062, h - .012), (.05, h), (-.05, h), (-.062, h - .012), (-.062, h - .045), (-.024, h - .06), (-.03, .045), (-.115, .022)]
            with b.at(k.along((x0, y, 0), (1, 0, 0)) @ rot(90) @ rot(90, "X")):
                b.plate([(-p, q) for p, q in sec], 0, x1 - x0, "steel", .006)
        else:
            b.span((x0, y - .085, -.02), (x1, y + .085, h * .55), "steel", .01, ("-z",))
            b.span((x0, y - .045, h * .4), (x1, y + .045, h), "sawsteel", .01, ("-z",))


# ------------------------------------------------------------------ the cart (A04 1) and its stone (A04 3)

RAIL_H, BLADE_D, BLADE_Z = .04, 2.6, 1.7                # the rails' heads over the deck; the saw's blade and its middle
SAW_IN = .05                                            # how far before the wall that middle is (= the builder's saw)

def wheel(b, x, y, z, r, wd=.16, slot="steel"):
    """A spoked cart wheel (A04 1), its axle along y: a steel tyre with a flange, eight spokes, a brass hub."""
    b.ring((x, y, z), (0, 1, 0), r * .90, r * .10, "sawsteel", 28, 6, (1, 1))
    for q in (-1, 1):
        b.ring((x, y + q * wd * .28, z), (0, 1, 0), r * .90, r * .09, "sawsteel", 28, 6)
    for i in range(8):
        a = math.radians(45 * i)
        c, s_ = math.cos(a), math.sin(a)
        b.tube([(x + c * r * .18, y, z + s_ * r * .18), (x + c * r * .84, y, z + s_ * r * .84)], [r * .075, r * .055], slot, 6)
    b.cyl((x, y - wd * .62, z), (x, y + wd * .62, z), r * .24, "brass", 16, .015)
    b.cyl((x, y - wd * .75, z), (x, y + wd * .75, z), r * .12, "brass", 12, .01)


def cart(b, LX=5.0, LY=3.0, top=3.4, post=.30, stone=True, clear=.7, stop=2.6, shalf=2.05, sdep=1.8):
    """The gantry on wheels: four steel posts on two wheeled sills, a braced head with brass corner plates, the stone slung
    under it on chains. Local: x = the way it runs, y across, z 0 = the deck. The way under the stone stays clear.
    12-25 (the user, over a picture of it at the saw: "여기 부분 이상해서 자연스럽게 고쳐"): the braces ended in the air beside the
    posts, the sills ran 12 cm into the wall, the wheels stood beside the rails, the chains hung beside the sling's eyes and
    the saw's end was barred where the blade comes in. It carries its own shoes now, and its +x end is open for the blade."""
    X, Y = LX * .5, LY * .5
    r = .29
    zw = RAIL_H + r                                     # the wheels run on the rails' heads
    for sy in (-1, 1):
        y = sy * (Y - post * .5)
        # sill just over the wheels at the ends only (nothing to trip on between the posts)
        for sx in (-1, 1):
            x = sx * (X - post * .5)
            b.box((x - sx * .315, y, r * 2.55), (.87, post * .92, .24), "steel", .03)
            for q in (-1, 1):
                b.box((x - sx * .315, y + q * post * .44, r * 2.55), (.70, .04, .15), "brass", .012)
                for g in (-1, 0, 1):
                    bolt(b, (x - sx * .315 + g * .26, y + q * post * .505, r * 2.55), .03, (0, q, 0), "steel")
            b.box((x - sx * .70, y, r * 2.55), (.10, post * 1.02, .28), "brass", .025)
            wheel(b, x - sx * .25, y, zw, r, .13)
            for q in (-1, 1):                              # the guard the axle turns in
                b.box((x - sx * .25, y + q * .115, r * 1.62), (.20, .035, r * 1.7), "steel", .01)
                b.cyl((x - sx * .25, y + q * .10, zw), (x - sx * .25, y + q * .145, zw), .085, "brass", 14, .01)
            b.box((x, y, (top + r * 2.2) * .5), (post * .82, post * .82, top - r * 2.2), "steel", .03)
            for q in (-1, 1):
                b.box((x + q * post * .42, y, (top + r * 2.8) * .5), (.03, post * .34, top - r * 4), "brass", .008)
            for zz, hh in ((r * 3.4, .24), (top - .52, .34)):
                b.box((x, y, zz), (post * 1.04, post * 1.04, hh), "brass", .03)
                for q in (-1, 1):
                    bolt(b, (x + q * .08, y + sy * post * .52, zz + hh * .22), .032, (0, sy, 0))
                    bolt(b, (x + q * .08, y + sy * post * .52, zz - hh * .22), .032, (0, sy, 0))
        # head: two chords and a lattice
        for zz in (top - .10, top - .62):
            b.box((0, y, zz), (LX - .02, post * .72, .19), "steel", .025)
            b.box((0, y + sy * post * .37, zz), (LX - .04, .02, .06), "brass", .006)
        b.box((0, y, top - .36), (LX - 2 * post + .04, post * .34, .40), "brass", .012)
        for i in range(7):
            a = -X + post + .06 + (LX - 2 * post - .12) * i / 6
            b.box((a, y, top - .36), (.12, post * .50, .42), "steel", .015)
            for q in (-1, 1):
                for g in (-1, 1):
                    bolt(b, (a, y + q * post * .25, top - .36 + g * .13), .032, (0, q, 0))
        for sx in (-1, 1):                              # knee braces, from a shoe on the post to a shoe under the head
            xi, zi, zo, run = X - post * .91, top - 1.52, top - .72, .80
            xbrace(b, (sx * (xi + .06), y, zi - .06), (sx * (xi - run - .06), y, zo + .06), .13, .12)
            b.box((sx * (xi - .02), y, zi - .02), (.07, post * .86, .40), "brass", .018)
            b.box((sx * (xi - run + .02), y, zo - .02), (.40, post * .86, .07), "brass", .018)
            for q in (-1, 1):
                bolt(b, (sx * (xi - .055), y + q * .085, zi - .15), .030, (-sx, 0, 0), "steel")
                bolt(b, (sx * (xi - .055), y + q * .085, zi + .11), .030, (-sx, 0, 0), "steel")
                bolt(b, (sx * (xi - run - .11), y + q * .085, zo - .055), .030, (0, 0, -1), "steel")
                for u in (.20, .80):                    # a pin through each end of the brace
                    p = Vector((sx * (xi - run * u), y, zi + (zo - zi) * u))
                    bolt(b, (p.x, y + q * .058, p.z), .034, (0, q, 0))
    for sx in (-1, 0, 1):
        b.box((sx * (X - post * .5), 0, top - .10), (.22, LY - post, .19), "steel", .025)
        if sx < 0:
            b.box((sx * (X - post * .5), 0, top - .62), (.18, LY - post, .16), "steel", .025)
            for q in (-1, 1):
                xbrace(b, (sx * (X - post * .5), 0, top - .16), (sx * (X - post * .5), q * (Y - post), top - .58), .08, .08)
        elif sx:                                        # the saw's end: a yoke, open in the middle where the blade comes in
            x = X - post * .5
            for q in (-1, 1):
                b.box((x, q * (Y - post + .42) * .5, top - .62), (.18, Y - post - .42 + .04, .16), "steel", .025)
                b.box((x, q * .47, top - .36), (.15, .12, .60), "steel", .02)
                b.box((x, q * .46, top - .62), (.21, .10, .20), "brass", .02)
                bolt(b, (x - .105, q * .46, top - .62), .034, (-1, 0, 0), "steel")
                xbrace(b, (x, q * .52, top - .16), (x, q * (Y - post), top - .56), .08, .08)
    for sx in (-1, 1):                                  # the winch drums the chains come off
        x = sx * shalf * .55                            # over the sling's own eyes
        b.cyl((x, -LY * .5 + post, top - .28), (x, LY * .5 - post, top - .28), .15, "brass", 20, .02)
        for sy in (-1, 1):
            b.cyl((x, sy * sdep * .34 - .05, top - .28), (x, sy * sdep * .34 + .05, top - .28), .23, "brass", 20, .02)
            if stone:
                b.chain((x, sy * sdep * .34, top - .46), (x, sy * sdep * .34, stop + .06), "brass", .17, .026, 5, 8)
    if stone:
        slung_stone(b, 0, 0, clear, stop, shalf, sdep, kerf=(X - .05, BLADE_Z, BLADE_D * .5 + .035, .075))


def rock(b, c, size, slot, seed=1, n=7, rough=.13, flat=None, box=.62):
    """A quarried lump (A04 3): a rounded block chipped all over in shallow scoops that meet in ridges; flat = '+x' ...:
    that side sawn clean, its edge left ragged."""
    from mathutils import noise
    n = max(n, 5)
    rng = random.Random(seed)
    off = Vector((rng.uniform(-50, 50), rng.uniform(-50, 50), rng.uniform(-50, 50)))
    ax = "xyz".index(flat[1]) if flat else -1
    sg = 1 if flat and flat[0] == "+" else -1
    f0 = 1.55 if n >= 10 else 1.15
    V = {}

    def at_(p):
        key = tuple(round(v, 5) for v in p)
        if key in V:
            return V[key]
        v = Vector(p)
        u = v.lerp(v.normalized() * 1.16, 1 - box)
        d, _ = noise.voronoi(v * f0 + off)
        scoop = 1 - min(1.0, d[0] / max(1e-4, d[1])) ** 1.5       # deepest over a cell's middle, 0 on the ridge
        u = u * (1 + .05 - rough * 1.15 * scoop) * (1 + rough * .75 * noise.noise(v * .9 + off))
        if n >= 10:
            d2, _ = noise.voronoi(v * f0 * 2.6 + off)
            u = u * (1 - rough * .16 * (1 - min(1.0, d2[0] / max(1e-4, d2[1])) ** 1.5))
        if flat and u[ax] * sg > .74:
            u[ax] = sg * .92
        for i in range(3):
            u[i] = max(-1, min(1, u[i]))
        V[key] = b._v((c[0] + u.x * size[0] * .5, c[1] + u.y * size[1] * .5, c[2] + u.z * size[2] * .5))
        return V[key]
    for a in range(3):
        i, j = (a + 1) % 3, (a + 2) % 3
        for s0 in (-1, 1):
            for q in range(n):
                for r in range(n):
                    f = []
                    for dq, dr in ((0, 0), (1, 0), (1, 1), (0, 1)):
                        p = [0, 0, 0]
                        p[a], p[i], p[j] = s0, -1 + 2 * (q + dq) / n, -1 + 2 * (r + dr) / n
                        f.append(at_(p))
                    if s0 < 0:
                        f.reverse()
                    if (f[0].co - f[2].co).length > (f[1].co - f[3].co).length:
                        f = f[1:] + f[:1]
                    fl = [tuple(w_.co) for w_ in f]
                    lo_ = c[ax] + sg * .915 * size[ax] * .5 if flat else 0
                    sawn = flat and all((q_[ax] - lo_) * sg > 0 for q_ in ((v_.co) for v_ in f)) and b.M == k.Matrix()
                    g = .10 if sawn else .24                      # the sawn face shows one calm patch of the tile, the rest its larger folds
                    uv = [(q_[i] * g + s0 * .3, q_[j] * g) for q_ in fl]
                    b.face([f[0], f[1], f[2]], slot, uv[:3])
                    b.face([f[0], f[2], f[3]], slot, [uv[0], uv[2], uv[3]])


def kerfed(b, build, c, r, half):
    """What build(b) makes with the saw's cut in it: a disc of radius r round c (x, z) in the xz plane, 2 half wide in y."""
    import bpy
    one = k.B()
    one.M = b.M.copy()
    build(one)
    one.bm.normal_update()
    me = bpy.data.meshes.new("whole")
    one.bm.to_mesh(me)
    cut = k.B()
    n = 72
    ring = [(c[0] + r * math.cos(2 * math.pi * i / n), c[1] + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    lo, hi = [cut._v((x, -half, z)) for x, z in ring], [cut._v((x, half, z)) for x, z in ring]
    s = one.slots[0]
    cut.face(lo, s, [(x * .10, z * .10) for x, z in ring])
    cut.face(hi[::-1], s, [(x * .10 + .31, z * .10) for x, z in ring[::-1]])
    for i in range(n):
        j = (i + 1) % n
        cut.face([lo[j], lo[i], hi[i], hi[j]], s, [(i * .01 + .01, 0), (i * .01, 0), (i * .01, half * .2), (i * .01 + .01, half * .2)])
    import bmesh
    bmesh.ops.recalc_face_normals(cut.bm, faces=cut.bm.faces[:])
    mc = bpy.data.meshes.new("cut")
    cut.bm.to_mesh(mc)
    a, d = bpy.data.objects.new("whole", me), bpy.data.objects.new("cut", mc)
    for o in (a, d):
        bpy.context.scene.collection.objects.link(o)
    m = a.modifiers.new("cut", "BOOLEAN")
    m.operation, m.solver, m.object = "DIFFERENCE", "MANIFOLD", d      # (EXACT left this stone whole, without a word)
    dg = bpy.context.evaluated_depsgraph_get()
    out = bpy.data.meshes.new_from_object(a.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    full, less = one.bm.calc_volume(), bmesh.new()
    less.from_mesh(out)
    assert less.calc_volume() < full - .02, "the saw's cut is not in the stone"
    less.free()
    was = len(b.bm.faces)
    b.bm.from_mesh(out)
    b.bm.faces.ensure_lookup_table()
    si = b._s(s)
    for f in b.bm.faces[was:]:
        f.material_index, f.smooth = si, True
        f[b.done] = 1
    for o in (a, d):
        bpy.data.objects.remove(o)
    for x in (me, mc, out):
        bpy.data.meshes.remove(x)
    one.bm.free()
    cut.bm.free()


def slung_stone(b, x, y, z0, z1, hx, dy, seed=4, sawn=1, kerf=None):
    """The raw aqua block in its sling: rough all round, the face the saw meets (+x when sawn = 1) cut flat.
    kerf: (x, z, radius, half width) of the cut the blade stands in when the cart is at the saw."""
    H, cz = z1 - z0, (z0 + z1) * .5
    def lump(o):
        rock(o, (x, y, cz), (hx * 2.06, dy, H), "raw_aqua", seed, 13, .16, ("+x" if sawn > 0 else "-x"), .72)
    if kerf:
        kerfed(b, lump, kerf[:2], kerf[2], kerf[3])
    else:
        lump(b)
    for sx in (-1, 1):                                  # the sling: a brass strap all round, twice
        xx = x + sx * hx * .55
        ry, rz = dy * .5 + .015, H * .5 + .02
        ch = .30
        loop = [(y - ry + ch, cz - rz), (y + ry - ch, cz - rz), (y + ry, cz - rz + ch), (y + ry, cz + rz - ch), (y + ry - ch, cz + rz), (y - ry + ch, cz + rz), (y - ry, cz + rz - ch), (y - ry, cz - rz + ch)]
        with b.at(move(xx, 0, 0) @ rot(90)):
            w.strap(b, loop + loop[:1], -.075, .075, .05, "brass")
        for sy in (-1, 1):
            b.box((xx, y + sy * dy * .34, z1 + .05), (.20, .22, .08), "brass", .02)


# ------------------------------------------------------------------ the great saw in the wall

def saw_blade(b, D=2.6, t=.07, teeth=36):
    """The blade (A04 1), its axle along local z at the origin: a steel disc cut into segments by narrow slots, a stepped
    brass hub with bolts."""
    R = D * .5
    out = []
    for i in range(teeth):
        a0 = 2 * math.pi * i / teeth
        da = 2 * math.pi / teeth
        for r_, u_ in ((R - .17, .0), (R - .03, .02), (R, .10), (R - .035, .74), (R - .17, .78)):
            out.append((r_ * math.cos(a0 + da * u_), r_ * math.sin(a0 + da * u_)))
    n = len(out)
    lo, hi = [b._v((x, y, -t * .5)) for x, y in out], [b._v((x, y, t * .5)) for x, y in out]
    ring = R - .23
    il, ih = [], []
    for x, y in out:
        a = math.atan2(y, x)
        il.append(b._v((ring * math.cos(a), ring * math.sin(a), -t * .5)))
        ih.append(b._v((ring * math.cos(a), ring * math.sin(a), t * .5)))
    for i in range(n):
        j = (i + 1) % n
        b.face([lo[i], lo[j], hi[j], hi[i]], "sawsteel")
        b.face([ih[i], hi[i], hi[j], ih[j]], "sawsteel")
        b.face([il[j], lo[j], lo[i], il[i]], "sawsteel")
    for sg in (-1, 1):
        prof = [(ring, t * .5), (R * .60, t * .5 + .002), (R * .30, t * .5 + .002)]
        m = rot(0) if sg > 0 else rot(180, "X")
        with b.at(m):
            b.lathe(prof, "sawsteel", 40)
            b.lathe([(R * .31, t * .5), (R * .31, t * .5 + .05), (R * .27, t * .5 + .08), (R * .16, t * .5 + .08), (R * .14, t * .5 + .17), (R * .08, t * .5 + .20), (0, t * .5 + .21)], "brass", 28)
            for i in range(6):
                a = math.radians(60 * i)
                bolt(b, (R * .22 * math.cos(a), R * .22 * math.sin(a), t * .5 + .08), .05, (0, 0, 1), "steel")


def saw_house(b, half=2.02, h=3.92, d=.30):
    """The saw's place in the wall: a marble frame wide and high enough for the cart's end to run into (its clear opening
    is 1.56 a side, 3.46 high). The wall at y 0, the room at -y. The blade stands along the cart's way (12-25; it stood across
    it and spun like a coin): its axle is in the wall, SAW_IN before it, and the blade comes out of a brass-lipped slot, under a
    short riveted guard, over a basin for what it grinds off."""
    op, oh = 1.56, 3.46
    for sg in (-1, 1):
        a, c = sorted((sg * op, sg * half))
        b.span((a, -d, 0), (c, 0, oh + .02), "marble", .035, ("+y",))
        b.span((a - .05, -d - .06, 0), (c + .05, 0, .34), "marble", .03, ("+y",))
        b.span((a - .03, -d - .035, .33), (c + .03, 0, .40), "brass", .02, ("+y",))
        l.bead(b, [(a + .11, .62), (c - .11, .62), (c - .11, oh - .22), (a + .11, oh - .22)], -d - .001, .02)
        # brass armour where the cart's end runs in
        b.span((sg * op - .02, -d + .03, .0), (sg * op + .02, 0, oh), "brass", .01, ("+y",))
    b.span((-half, -d, oh), (half, 0, h - .22), "marble", .03, ("+y",))
    b.span((-half - .04, -d - .05, h - .24), (half + .04, 0, h - .10), "brass", .035, ("+y",))
    b.span((-half - .09, -d - .12, h - .11), (half + .09, 0, h + .06), "marble", .035, ("+y",))
    # the back: a steel plate in a brass frame, riveted, the slot in its middle
    b.quad([(-op, -.012, 0), (op, -.012, 0), (op, -.012, oh), (-op, -.012, oh)], "steel")
    zc, R, s = BLADE_Z, BLADE_D * .5, .11
    lo, hi = zc - R - .10, zc + R + .10
    b.quad([(-s, -.02, lo), (s, -.02, lo), (s, -.02, hi), (-s, -.02, hi)], "dark")
    for sg in (-1, 1):
        b.span((sg * (s + .045) - .045, -.075, lo - .09), (sg * (s + .045) + .045, 0, hi + .09), "brass", .015, ("+y",))
        for i in range(8):
            bolt(b, (sg * (s + .05), -.075, lo + (hi - lo) * (i + .5) / 8), .024, (0, -1, 0), "steel")
        # the bearings' cheek plate with the axle's cap showing
        b.span((sg * .44 - .21, -.05, zc - .46), (sg * .44 + .21, 0, zc + .46), "steel", .02, ("+y",))
        b.span((sg * .44 - .235, -.032, zc - .49), (sg * .44 + .235, 0, zc + .49), "brass", .01, ("+y",))
        with b.at(k.axis_z((sg * .44, -.045, zc), (0, -1, 0))):
            b.lathe([(.165, 0), (.165, .03), (.145, .045), (.105, .045), (.095, .08), (.05, .10), (0, .105)], "brass", 24)
        for x in (-.15, .15):
            for z in (-.38, .38):
                bolt(b, (sg * .44 + x, -.05, zc + z), .032, (0, -1, 0))
        b.span((sg * 1.02 - .04, -.045, .06), (sg * 1.02 + .04, 0, oh - .06), "brass", .012, ("+y",))
        for z in (.30, 1.25, 2.15, 3.10):
            bolt(b, (sg * 1.29, -.012, z), .032, (0, -1, 0))
    b.span((-s - .09, -.075, hi), (s + .09, 0, hi + .09), "brass", .015, ("+y",))
    b.span((-s - .09, -.075, lo - .09), (s + .09, 0, lo), "brass", .015, ("+y",))
    # the guard over the teeth, short: the stone's top and the cart's head pass before and over it
    G, a0, a1, w_ = R + .10, 66, 93, .135
    with b.at(move(0, -SAW_IN, zc) @ rot(-90)):                # x' = out into the room, y' = across the blade
        w.strap(b, arc(0, 0, G, a0, a1, 8), -w_, w_, .04, "brass")
        for sg in (-1, 1):
            w.strap(b, arc(0, 0, G - .09, a0, a1, 8), sg * w_ - .014, sg * w_ + .014, .20, "brass")
            for q in range(3):
                g = math.radians(a0 + (a1 - a0) * (q + .4) / 3)
                bolt(b, (math.cos(g) * (G - .08), sg * (w_ + .014), math.sin(g) * (G - .08)), .024, (0, sg, 0), "steel")
        g = math.radians(a0)
        with b.at(move(math.cos(g) * (G - .08), 0, math.sin(g) * (G - .08)) @ rot(-a0, "Y")):
            b.box((0, 0, 0), (.24, w_ * 2 + .07, .06), "brass", .018)
    # the basin under it: the stone's own dust lies in it
    b.span((-.40, -.46, 0), (.40, 0, .20), "marble", .03, ("+y",))
    b.span((-.43, -.49, .19), (.43, 0, .245), "brass", .02, ("+y",))
    rng = random.Random(7)
    b.boulder((0, -.22, .235), (.66, .34, .13), "raw_aqua", rng, 26, k.Matrix())
    for i in range(7):
        b.boulder((rng.uniform(-.3, .3), rng.uniform(-.40, -.08), .27), (rng.uniform(.05, .10),) * 3, "raw_aqua", rng, 8)
    w.keystone(b, 0, oh - .02, .22, .46, y=-d - .02, d=.10)


# ------------------------------------------------------------------ grindstones (A04 4)

def grindstone(b, D=3.5, W=1.2, good=True):
    """One wheel, its axle along local x at the origin: a rough gritstone tread, brass bands, a hub with spokes; a green or
    red enamel ring says which way it helps."""
    R, h = D * .5, W * .5
    seg = 56
    with b.at(rot(90, "Y")):
        b.lathe([(R - .34, -h), (R - .16, -h), (R - .075, -h + .025), (R - .02, -h + .08), (R, -h + .16), (R, h - .16), (R - .02, h - .08), (R - .075, h - .025), (R - .16, h), (R - .34, h)], "whetstone", seg)
        for sg in (-1, 1):
            with b.at(rot(0) if sg > 0 else rot(180, "X")):
                b.lathe([(R - .335, h - .01), (R - .335, h + .035), (R - .37, h + .05), (R - .44, h + .05), (R - .47, h + .035), (R - .47, h - .05)], "brass", seg)
                b.lathe([(R - .47, h - .05), (R - .49, h - .03), (R - .72, h - .03), (R - .74, h - .05)], "green" if good else "red", seg)
                b.lathe([(R - .74, h - .05), (R - .745, h + .0), (R - .79, h + .0), (R - .80, h - .09)], "brass", seg)
                b.lathe([(R - .80, h - .09), (.44, h - .09)], "whetstone", seg)
                b.lathe([(.46, h - .10), (.46, h + .02), (.42, h + .05), (.30, h + .06), (.28, h + .14), (.24, h + .17), (.16, h + .18), (.15, h + .26), (.11, h + .29), (0, h + .30)], "brass", 28)
                for i in range(8):
                    a = math.radians(45 * i)
                    bolt(b, (.37 * math.cos(a), .37 * math.sin(a), h + .05), .04, (0, 0, 1), "steel")
                for i in range(6):                       # arrows of the way it turns
                    a = math.radians(60 * i)
                    with b.at(rot(math.degrees(a)) @ move(R - .605, 0, h - .03)):
                        b.plate([(-.075, -.10), (0, -.02), (.075, -.10), (.075, .0), (0, .10), (-.075, 0)] if sg > 0 else [(-.075, .10), (0, .02), (.075, .10), (.075, 0), (0, -.10), (-.075, 0)], 0, .016, "brass", .004)


def grind_bearing(b, x, y, z, foot, r=.11):
    """A brass pillow block (A04 4): axle along x at (y, z), its bolted plate standing on z = foot."""
    R = r * 2.2
    b.cyl((x - .10, y, z), (x + .10, y, z), R, "brass", 26, .03)
    for sg in (-1, 1):
        b.cyl((x + sg * .09, y, z), (x + sg * .125, y, z), R * .70, "brass", 22, .012)
    b.span((x - .10, y - R * .92, foot + .10), (x + .10, y + R * .92, z), "brass", .03)
    b.span((x - .13, y - r * 3.3, foot), (x + .13, y + r * 3.3, foot + .07), "brass", .02)
    b.span((x - .12, y - r * 2.9, foot + .06), (x + .12, y + r * 2.9, foot + .12), "brass", .02)
    for sy in (-1, 1):
        b.cyl((x, y + sy * r * 2.6, foot + .11), (x, y + sy * r * 2.6, foot + .175), .05, "brass", 6, .01)


def belt_pulley(b, R=.375, groove=.316, wd=.22):
    """A drive belt's pulley, its axle along local x at the origin (12-25: it turns in Unity, RoyalJewelWorkshopBelts.cs; the
    belt is laid there too): a flanged rim the belt runs in, five spokes and a bolted hub, open between so that it is seen to turn."""
    h = wd * .5
    with b.at(rot(90, "Y")):
        b.lathe([(groove - .045, -h + .015), (R - .012, -h), (R, -h + .012), (R, -h + .030), (groove, -h + .052), (groove, h - .052), (R, h - .030),
                 (R, h - .012), (R - .012, h), (groove - .045, h - .015), (groove - .045, -h + .015)], "brass", 40)
        b.lathe([(.10, -h - .005), (.165, -h - .005), (.175, -h + .008), (.175, h - .008), (.165, h + .005), (.10, h + .005)], "steel", 24)
    for i in range(5):
        with b.at(rot(72 * i, "X")):
            b.box((0, 0, .225), (wd * .42, .062, .14), "brass", .012)
        for sg in (-1, 1):
            a = math.radians(72 * i + 36)
            bolt(b, (sg * (h + .004), .138 * math.cos(a), .138 * math.sin(a)), .020, (sg, 0, 0), "brass")


def grind_pier(b, x, y, z0, z1, wx=.42, wy=.62):
    """The tapering marble block under a grindstone's bearing (A04 4)."""
    P = [(1.30, z0), (1.30, z0 + .20), (1.16, z0 + .24), (1.16, z0 + .36), (1.02, z0 + .42), (.78, z1 - .17), (.78, z1 - .12), (.92, z1 - .10), (.92, z1)]
    rows = [[b._v((x + sx * wx * q, y + sy * wy * q, z)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for q, z in P]
    for A, C in zip(rows, rows[1:]):
        for i in range(4):
            b.face([A[i], A[(i + 1) % 4], C[(i + 1) % 4], C[i]], "marble", None, True)
    b.face(rows[-1], "marble", None, True)
    b.face(rows[0][::-1], "marble", None, True)


def well(b, D=3.5, W=1.2, z=0.0, floor=-1.5):
    """What a wheel's underside runs in below its trough (JWX_02): a faceted crystal half-dome in a brass hoop; the axle
    along x at the origin, the trough's underside at z `floor`."""
    hx, hy, dz = W * .5 + .55, D * .5 + .10, 1.55
    n, lats = 14, (0, 24, 47, 68)
    rows = [[b._v((hx * math.cos(math.radians(a)) * math.cos(2 * math.pi * (i + .5 * (q % 2)) / n), hy * math.cos(math.radians(a)) * math.sin(2 * math.pi * (i + .5 * (q % 2)) / n), floor - dz * math.sin(math.radians(a)))) for i in range(n)] for q, a in enumerate(lats)]
    u = 0
    for q in range(len(rows) - 1):
        A, C = rows[q], rows[q + 1]
        for i in range(n):
            j = (i + 1) % n
            t = ([A[i], C[i], A[j]], [A[j], C[i], C[j]]) if q % 2 == 0 else ([A[i], C[i], C[j]], [A[i], C[j], A[j]])
            for f in t:
                u += .061
                b.face(f, "prism", [(u, 0), (u + .05, 0), (u + .02, .06)], True)
    b.face(rows[-1], "prism", None, True)
    m = 28
    path = [(hx * math.cos(2 * math.pi * i / m), hy * math.sin(2 * math.pi * i / m)) for i in range(m)]
    b.mould([(-.06, floor - .16), (.03, floor - .16), (.06, floor - .11), (.05, floor - .05), (.11, floor - .03), (.11, floor + .02)], path, "brass", True)


def step_block(b, wx, wy, z0, z1):
    """The stepping stone between two wheels: a marble block, a brass edge just under its top."""
    b.span((-wx * .5, -wy * .5, z0), (wx * .5, wy * .5, z1), "marble", .03)
    b.mould([(-.01, z1 - .15), (.035, z1 - .14), (.05, z1 - .10), (.035, z1 - .06), (-.01, z1 - .05)], [(-wx * .5, -wy * .5), (wx * .5, -wy * .5), (wx * .5, wy * .5), (-wx * .5, wy * .5)], "brass")


# ------------------------------------------------------------------ the trough (A04 5), the ladder (A04 7)

def trough(b, x0, x1, y0, y1, z0, z1, floor, water, t=.25, sides="nsew"):
    """The marble tub: the outside x0..x1, y0..y1, its walls t thick, z0 (underside) .. z1 (rim, the deck), a floor, the
    water's face. sides: the walls it has (n = +y, s = -y, e = +x, w = -x)."""
    ya, yb = y0 + (t if "s" in sides else 0), y1 - (t if "n" in sides else 0)
    W = {"n": ((x0, y1 - t), (x1, y1)), "s": ((x0, y0), (x1, y0 + t)), "e": ((x1 - t, ya), (x1, yb)), "w": ((x0, ya), (x0 + t, yb))}
    for q in sides:
        (a, c), (d, e) = W[q]
        b.span((a, c, z0), (d, e, z1), "marble", .02)
    b.quad([(x0, y0, floor), (x1, y0, floor), (x1, y1, floor), (x0, y1, floor)], "marble")
    b.quad([(x0, y0, z0 + .012), (x0, y1, z0 + .012), (x1, y1, z0 + .012), (x1, y0, z0 + .012)], "marble")
    b.quad([(x0, y0, water), (x1, y0, water), (x1, y1, water), (x0, y1, water)], "water")


def ladder(b, wd, z0, z1, top=.55, step=.42):
    """The brass ladder: against a wall at y 0 (the climber at -y), z0..z1 with hooped rails over the rim."""
    x = wd * .5 - .07
    y = -.10
    for sg in (-1, 1):
        r = .080
        pts = [(sg * x, y, z0), (sg * x, y, z1 + top * .5)] + [(sg * x, y + .17 - .17 * math.cos(math.radians(a)), z1 + top * .5 + .17 * math.sin(math.radians(a))) for a in (30, 60, 90, 120, 150, 180)] + [(sg * x, y + .34, z1 + .0)]
        b.tube(pts, r, "brass", 12)
        with b.at(move(sg * x, y, z0)):
            b.lathe([(.12, 0), (.12, .05), (.095, .08), (.08, .11)], "brass", 16)
        with b.at(move(sg * x, y + .34, z1)):
            b.lathe([(.12, 0), (.12, .05), (.095, .08), (.08, .11)], "brass", 16)
    n = max(1, int((z1 - z0 - .15) / step))
    for i in range(n + 1):
        z = z0 + .25 + (z1 - z0 - .30) * i / n
        b.cyl((-x, y, z), (x, y, z), .055, "brass", 12, 0)
        for sg in (-1, 1):
            b.cyl((sg * x, y, z - .085), (sg * x, y, z + .085), .097, "brass", 16, .012)
            b.cyl((sg * (x - .17), y, z), (sg * (x - .08), y, z), .070, "brass", 12, .01)


def pipe_rail(b, p, q, z, h=1.0, bay=3.6, ends=(True, True), slot="brass"):
    """The tub's thick brass handrail (A04 5): one bar between ball joints on stout posts in stepped sockets."""
    p, q = Vector((*p, 0)), Vector((*q, 0))
    L = (q - p).length
    n = max(1, round(L / bay))
    r = .080
    with b.at(k.along(p, q - p) @ move(0, 0, z)):
        for i in range(n + 1):
            if (i == 0 and not ends[0]) or (i == n and not ends[1]):
                continue
            with b.at(move(L * i / n, 0, 0)):
                b.lathe([(.18, 0), (.18, .05), (.155, .07), (.155, .11), (.125, .13), (.115, .20), (.095, .22), (r, .24), (r, h - .30), (.105, h - .29), (.105, h - .22), (r, h - .21), (r, h - .10)], slot, 18)
                b.ball((0, 0, h - .06), .145, slot, 18)
        b.cyl((0, 0, h - .06), (L, 0, h - .06), r * .86, slot, 14, 0)
        for i in range(n):
            for u in (.17, L / n - .17):
                b.cyl((L * i / n + u - .035, 0, h - .06), (L * i / n + u + .035, 0, h - .06), r * 1.2, slot, 16, .012)


def stool(b, h=.62, r=.34):
    """The jeweller's brass stool (A04 6): a riveted round seat, four splayed legs in socketed feet, a ring round them."""
    b.lathe([(0, h - .13), (r * .96, h - .13), (r, h - .115), (r, h - .02), (r * .97, h), (0, h)], "brass", 36)
    for i in range(12):
        a = math.radians(30 * i)
        bolt(b, (r * .84 * math.cos(a), r * .84 * math.sin(a), h - .002), .018, (0, 0, 1))
    zr = h * .36
    R = lambda z: r * (.74 + .42 * (1 - z / h))
    b.ring((0, 0, zr), (0, 0, 1), R(zr), .026, "brass", 40, 8)
    for i in range(4):
        a = math.radians(45 + 90 * i)
        c, s_ = math.cos(a), math.sin(a)
        P = lambda z: (c * R(z), s_ * R(z), z)
        b.cyl(P(.03), P(h - .10), .040, "brass", 14, 0)
        b.cyl(P(zr - .06), P(zr + .06), .054, "brass", 14, .008)
        b.cyl(P(h - .17), P(h - .12), .052, "brass", 14, .008)
        with b.at(move(*P(0))):
            b.lathe([(.068, 0), (.072, .015), (.068, .035), (.052, .05), (.050, .085), (.040, .09)], "brass", 16, (True, False))
        with b.at(rot(45 + 90 * i)):
            b.box((r * .985, 0, h - .07), (.05, .11, .10), "brass", .012)
            bolt(b, (r * 1.055, 0, h - .07), .016, (1, 0, 0))


# ------------------------------------------------------------------ cells

def cell_1(b):
    cart(b)


def cell_2(b):
    rails(b, -3.6, 3.6, .6, .20, .9)


def cell_3(b):
    rock(b, (0, 0, 1.3), (1.9, 2.0, 2.6), "raw_aqua", 4, 18, .17, "+x", .70)


def cell_4(b):
    with b.at(move(0, 0, 2.0)):
        grindstone(b)
    b.cyl((-1.55, 0, 2.0), (1.55, 0, 2.0), .13, "brass", 20, .02)
    for sg in (-1, 1):
        grind_pier(b, sg * 1.28, 0, 0, 1.45)
        grind_bearing(b, sg * 1.28, 0, 2.0, 1.45, .15)


def cell_5(b):
    def rr(x, y, r, n=6):
        out = []
        for cx, cy, a in ((x - r, -y + r, -90), (x - r, y - r, 0), (-x + r, y - r, 90), (-x + r, -y + r, 180)):
            out += arc(cx, cy, r, a, a + 90, n)
        return out
    o, i_ = rr(2.6, 1.25, .34), rr(2.16, .81, .12)
    b.mould([(.10, 0), (.10, .20), (.07, .25), (.03, .27), (0, .30), (0, 1.32), (.05, 1.37), (.09, 1.40), (.09, 1.56), (.06, 1.60), (-.02, 1.60)], o, "marble")
    n = len(o)
    A, C, D = [b._v((x * 1.0 - (.02 if x > 0 else -.02), y - (.02 if y > 0 else -.02), 1.60)) for x, y in o], [b._v((*p, 1.60)) for p in i_], [b._v((*p, .3)) for p in i_]
    for q in range(n):
        r = (q + 1) % n
        b.face([A[q], A[r], C[r], C[q]], "marble")
        b.face([C[q], C[r], D[r], D[q]], "marble")
    b.face([b._v((*p, 1.22)) for p in i_], "water")
    for sx in (-1, 1):
        for sy in (-1, 1):                                  # the corners' seams
            for x, y in ((sx * 2.18, sy * 1.254), (sx * 2.604, sy * .84)):
                b.span((x - .012, y - .012, .3), (x + .012, y + .012, 1.33), "marble", .004)
    pipe_rail(b, (-2.3, 1.03), (2.3, 1.03), 1.6, 1.1, 5.0)


def cell_6(b):
    stool(b)


def cell_7(b):
    ladder(b, 1.1, 0, 2.2)


def cell_8(b):
    saw_house(b)
    with b.at(move(0, -.45, 1.7) @ rot(90, "X")):
        saw_blade(b)


CELLS = [("톱 수레", (5, 308, 330, 730), cell_1, (-32, 12)), ("레일", (280, 460, 515, 730), cell_2, (-66, 34)),
         ("매단 원석", (485, 415, 705, 710), cell_3, (50, 14)), ("숫돌", (680, 365, 985, 720), cell_4, (30, 8)),
         ("물통", (975, 395, 1270, 725), cell_5, (-58, 24)), ("의자", (1260, 480, 1430, 700), cell_6, (10, 20)),
         ("사다리", (1420, 400, 1536, 695), cell_7, (-24, 8)), ("톱집(시트 밖)", (5, 308, 330, 730), cell_8, (-28, 8))]
