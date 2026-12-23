"""The whole Royal Jewel Workshop in Blender, on the builder's own numbers (R1123, 12-22).

    blender -b --factory-startup --python jw_map.py -- save            -> jw_map.blend + jw_map_report.json
    blender -b --factory-startup --python jw_map.py -- shots a,b,c     -> stills/map/<name>.png
Blender (x, y, z) = builder (x, z, y). Static architecture is built in place (the walls' courses meet everywhere); what
repeats is one mesh, many objects; what moves is its own object with the builder's pivot. The crown's place is empty: it
is the user's Tripo model. No light, glow, dust or cloth here.
"""
import copy, json, math, os, random, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import jw_kit as k
from jw_kit import B, move, rot, arc, Vector, Matrix
import jw_a01 as w
import jw_a02 as l
import jw_a03 as y3
import jw_a04 as m4
import jw_a05 as d5
import jw_a06 as s6

# ------------------------------------------------------------------ the builder's numbers
X0, X1, Y0, Y1 = -32.0, 32.0, 0.0, 137.0
YARD, SAW, GRIND, POLISH, SHELF, STAND = 0.0, 4.4, 8.8, 13.2, 17.6, 20.0
VAT, VATF, CEIL, DECK = -1.5, -3.0, 38.0, .6
PITS = [(-26.7, -3.0, 0.0, 10.0), (-32.0, -25.0, 11.5, 30.6)]
HEAPS = [(-23.0, 6.0, 10.0, 29.5), (6.0, 32.0, 0.0, 29.5), (17.5, 32.0, 29.5, 34.0)]
SKY = (-20.0, 14.0, 37.0, 123.0)
PLATES = [((13, 32, 0), None, (27.5, 43.6, 4.4)), ((11, 63, 4.4), (8, 75, 11), (27.5, 75, 8.8)), ((1, 98, 8.8), (6, 110, 15.5), (27.5, 104.8, 13.2))]
TIER, TOP = 22.4, 35.2                      # the string course, the cornice shelf's top
ROOT = {}


def col(name):
    c = ROOT.get(name)
    if c is None:
        c = bpy.data.collections.new("JW " + name)
        bpy.context.scene.collection.children.link(c)
        ROOT[name] = c
    return c


MESH, MAKE = {}, {}
# The lightening (jw_lighten.py writes jw_light.json): mesh -> [sides' share, collapse ratio] of the near model, and of the
# far half. LEVEL None = the models as they were compared with the sheets (round 2), 0 = light, 1 = the far halves.
LEVEL = None
LIGHT = {}
ONE_OFF = [.65, 1.0]
FAR_SHARP = .065


def spec(name):
    if LEVEL is None:
        return 1.0, 1.0
    # what jw_lighten.py did not weigh: the small shared pieces stay, the one-off runs (walls, lofts, skylight) take ONE_OFF
    return LIGHT.get(name, {}).get("near far".split()[LEVEL], ([1.0, 1.0] if name in MAKE else ONE_OFF) if LEVEL == 0 else [.5, .5])


def make(name, d=1.0, ratio=1.0):
    """The shared mesh `name` built with d of its sides, then collapsed to ratio (its shading taken from the uncollapsed one)."""
    build, a, detail, kw = MAKE[name]

    def built(sharp):
        b, was = B(), (k.DETAIL, k.SHARP)
        k.DETAIL, k.SHARP = detail * d, sharp
        build(b, *copy.deepcopy(a), **copy.deepcopy(kw))
        k.DETAIL, k.SHARP = was
        return b.finish("JW " + name)
    me = built(0.0)
    if LEVEL == 1:                  # square edges, and no fewer triangles than jw_lighten.py weighed with the chamfers
        want = k.tri_count(me) * ratio
        bpy.data.meshes.remove(me)
        me = built(FAR_SHARP)
        ratio = min(1.0, want / max(1, k.tri_count(me)))
    return k.collapse(me, ratio) if ratio < .98 else me


def mesh(name, build, *a, detail=1.0, **kw):
    if name not in MESH:
        MAKE[name] = (build, copy.deepcopy(a), detail, copy.deepcopy(kw))   # a: a heap's dice, thrown the same way again
        MESH[name] = make(name, *spec(name))
    return MESH[name]


def part(name):
    """A one-off piece's builder, its round things with the level's share of sides."""
    k.DETAIL = spec(name)[0]
    k.SHARP = FAR_SHARP if LEVEL == 1 else 0.0
    return B()


def put(group, name, me, m=None):
    ob = bpy.data.objects.new("JW " + name, me)
    ob.matrix_world = m if m is not None else Matrix()
    col(group).objects.link(ob)
    return ob


def built(group, name, build, *a, **kw):
    b = part(name)
    build(b, *a, **kw)
    return put(group, name, b.finish("JW " + name))


WALL = {"west": move(X0, 0, 0) @ rot(90), "east": move(X1, Y1, 0) @ rot(-90), "north": move(0, Y1, 0), "south": move(0, 0, 0) @ rot(180)}


# ------------------------------------------------------------------ the hall

def window(b, half, sill, spring, depth=.32, bars=3):
    """The gold-traceried window (concept A's east wall): a frame, two mullions, transoms, round tracery, the glass."""
    cy = depth * .62
    top = arc(0, spring, half, 180, 0, 28)
    ring = [(-half, sill)] + top + [(half, sill)]
    b.tube([(x * .97, cy, sill + (z - sill) * .985 + .03) for x, z in ring], .13, "gold", 8, closed=True)
    R3 = half / 3
    for q in (-1, 1):
        b.box((q * R3, cy, (sill + spring) * .5), (.15, .17, spring - sill), "gold", .03)
    n = 3
    for i in range(1, n + 1):
        z = sill + (spring - sill) * i / (n + .0) if i < n else spring
        b.box((0, cy, z), (half * 2 - .1, .11, .10), "gold", .02)
    for q in (-1, 0, 1):                                   # three pointed lights, a big round eye, two small ones
        c = q * 2 * R3
        b.tube([(c + R3 * .94 * math.cos(math.radians(a)), cy, spring + R3 * .94 * math.sin(math.radians(a)) * 1.25) for a in range(0, 181, 15)], .06, "gold", 6)
        b.box((c, cy, (sill + spring) * .5), (.055, .07, spring - sill), "gold", .012)
    zc, rc = spring + half * .665, half * .285
    b.ring((0, cy, zc), (0, 1, 0), rc, .075, "gold", 28, 7)
    for i in range(6):
        a = math.radians(60 * i + 30)
        b.ring((rc * .50 * math.cos(a), cy, zc + rc * .50 * math.sin(a)), (0, 1, 0), rc * .40, .038, "gold", 14, 5)
    for q in (-1, 1):
        b.ring((q * half * .53, cy, spring + half * .50), (0, 1, 0), half * .17, .055, "gold", 20, 6)
        b.ball((q * half * .53, cy, spring + half * .50), .085, "gold", 8)
    b.ball((0, cy, zc), .11, "gold", 10)


def window_glass(b, half, sill, spring, depth=.32):
    y = depth * .7
    top = arc(0, spring, half, 180, 0, 24)
    b.quad([(-half, y, sill), (half, y, sill)] + [(x, y, z) for x, z in top[::-1]], "glass")


def wall_run(b, xs, low, kinds, half, sill, spring):
    """One long wall: bays between xs; low(x) = how far down it goes; kinds = 'arch' / 'window' / 'plain' a bay."""
    for (a, c), kind in zip(zip(xs, xs[1:]), kinds):
        m = (a + c) * .5
        z0 = low(m)
        b.quad([(a, 0, z0), (c, 0, z0), (c, 0, TIER - .1), (a, 0, TIER - .1)], "stone")
        if kind == "plain":
            b.quad([(a, 0, TIER), (c, 0, TIER), (c, 0, CEIL), (a, 0, CEIL)], "stone")
            continue
        with b.at(move(m, 0, 0)):
            w.face(b, a - m, c - m, TIER, CEIL, "stone", 0, (0, half, sill, spring))
            w.blind_arch(b, 0, half, sill, spring, .5 if kind == "window" else .34, .72, kind != "window")


def strings(b, x0, x1):
    """The string course at TIER and the marble-and-gold band under the cornice."""
    w.band(b, x0, x1, TIER - .75, [(0, 0), (.06, .02), (.08, .12), (.02, .16), (0, .16)], "gold")
    w.band(b, x0, x1, TIER - .60, [(0, 0), (.10, 0), (.12, .05), (.12, .30), (.20, .38), (.34, .46), (.34, .62), (.30, .66), (0, .66)], "marble")
    w.band(b, x0, x1, TIER + .06, [(0, 0), (.20, 0), (.24, .05), (.20, .10), (0, .10)], "gold")


def base_course(b, x0, x1, z, h=1.0):
    """The marble skirting with its gold line."""
    w.plinth(b, x0, x1, z, h, .09)


def hall():
    H, SILL, SPRING = 2.6, 23.75, 30.45
    n = 16
    step = Y1 / n
    ys = [step * i for i in range(n + 1)]
    ns = [-32, -22.5, -13, 9.5, 20.75, 32]
    lowW = lambda s: (-8.3 if s < 34 else VATF)
    # west: local x = y
    b = part("wall west")
    with b.at(WALL["west"]):
        wall_run(b, ys, lowW, ["arch"] * n, H, SILL, SPRING)
        strings(b, 0, Y1)
        base_course(b, 10.0, 11.5, 0); base_course(b, 30.6, 34, 0); base_course(b, 34, Y1, VAT - .3, 1.1)
        base_course(b, 0, 10.0, 0)
    put("hall", "wall west", b.finish("JW wall west"))
    b = part("wall east")
    with b.at(WALL["east"]):
        wall_run(b, ys, lambda s: (-.3 if s > Y1 - 34 else VATF), ["window"] * n, H, SILL, SPRING)
        strings(b, 0, Y1)
        base_course(b, 0, Y1 - 34, VAT - .3, 1.1)
        for y0, y1, z in ((42, 66, SAW), (74, 78, GRIND), (97, 101, GRIND), (104, 119, POLISH), (125, 137, SHELF)):
            base_course(b, Y1 - y1, Y1 - y0, z, .55)
    put("hall", "wall east", b.finish("JW wall east"))
    b = part("wall north")
    with b.at(WALL["north"]):
        for a, c in zip(ns, ns[1:]):
            if a == -13:                                   # the exit's bay
                for p in ([(-13, VATF), (-10, VATF), (-10, CEIL), (-13, CEIL)], [(-10, VATF), (2, VATF), (2, STAND), (-10, STAND)], [(-10, 25), (2, 25), (2, CEIL), (-10, CEIL)], [(2, VATF), (9.5, VATF), (9.5, CEIL), (2, CEIL)]):
                    b.quad([(x, 0, z) for x, z in p], "stone")
            else:
                wall_run(b, [a, c], lambda s: VATF, ["arch"], H, SILL, SPRING)
        strings(b, -32, -11.2); strings(b, 3.2, 32)
        base_course(b, -32, 16, VAT - .3, 1.1); base_course(b, 16, 32, VAT - .3, 1.1)
        base_course(b, 16, 32, SHELF, .55); base_course(b, 3.0, 8, STAND, .55)
        with b.at(move(-4, 0, STAND)):
            w.exit_door(b, 6, 5, .35)
    put("hall", "wall north", b.finish("JW wall north"))
    b = part("wall south")
    sx = [-32, -23.25, -14.5, 14.5, 23.25, 32]
    with b.at(WALL["south"]):
        for a, c in zip(sx, sx[1:]):
            if a == -14.5:
                xs, zs = (-14.5, -6, 6, 14.5), None
                for p in ([(-14.5, -8.3), (-6, -8.3), (-6, CEIL), (-14.5, CEIL)], [(6, -8.3), (14.5, -8.3), (14.5, CEIL), (6, CEIL)], [(-6, 6), (6, 6), (6, CEIL), (-6, CEIL)]):
                    b.quad([(x, 0, z) for x, z in p], "stone")
            else:
                wall_run(b, [a, c], lambda s: -8.3, ["arch"], H, SILL, SPRING)
        strings(b, -32, 32)
        base_course(b, 26.7, 32, 0)
        w.entry_arch(b, 6, 6, .85, 1.5, .8)
    put("hall", "wall south", b.finish("JW wall south"))
    # windows
    f, g = mesh("window tracery", window, H, SILL, SPRING, .34), mesh("window glass", window_glass, H, SILL, SPRING, .34)
    for i in range(n):
        m = WALL["east"] @ move(step * (i + .5), 0, 0)
        put("hall", "window %02d" % i, f, m)
        put("hall", "window glass %02d" % i, g, m)
    # half columns on their corbels, the cornice in bays
    def pil(b):
        w.half_column(b, 0, 0, TOP - .54 - TIER - .16, .60, 1.0)
    hc = mesh("half column", pil, detail=.6)
    cb = mesh("corbel", lambda b: w.bracket(b, 0, 0, 1.7, 1.45, .95), detail=.6)
    br = mesh("cornice bracket", lambda b: w.bracket(b, 0, 0, 1.45, 1.3, .95), detail=.42)
    # flat stone piers under the corbels: the tall bare wall gets its bays (out of reach they stand out further)
    def pier(p, z0):
        def f(b):
            z1 = TIER - (.655 if p > .2 else .648)       # where its cap's chamfer is clear of the corbel's
            # far: a flat one's sides are under a pixel, sunlit against the shaded wall they only draw a dotted line
            b.span((-.80, -p, z0), (.80, .02, z1), "stone", .03, ("+y", "-z") + (("-x", "+x") if LEVEL == 1 and p < .1 else ()))
            b.span((-.92, -p - .05, z0), (.92, .02, z0 + (1.7 if z0 == GRIND - .7 else 1.0)), "marble", .03, ("+y", "-z"))
            b.span((-.90, -p - .05, z1 - .34), (.90, .02, z1), "stone", .04, ("+y",))
            b.span((-.84, -p - .02, z1 - .46), (.84, .02, z1 - .34), "gold", .02, ("+y",))
        return f
    def corn(L):
        def f(b):
            k.DETAIL *= .6
            w.cornice(b, -L / 2, L / 2, 0, 1.55, 99, railing=False)
            x = L / 2
            w.gallery_rail(b, [(-x, -1.30), (x, -1.30)], 0, .75, .06, L / 5, .17, last=False)
        return f
    for name, xs, skip in (("west", ys, ()), ("east", ys, ()), ("north", ns, ()), ("south", sx, ())):
        for i, x in enumerate(xs):
            xx = min(max(x, xs[0] + 1.25), xs[-1] - 1.25) if i in (0, len(xs) - 1) else x
            m = WALL[name] @ move(xx, 0, 0)
            if not (name in ("north", "south") and i in (0, len(xs) - 1)):
                put("hall", "half column %s %d" % (name, i), hc, m @ move(0, 0, TIER + .16))
                tight = name == "north" and xx > 8 or name == "east" and Y1 - xx > 118      # beside a light's way or a shelf: shallower
                put("hall", "corbel %s %d" % (name, i), cb, m @ move(0, 0, TIER - .62) @ (Matrix.Diagonal((.9, .5, .7, 1)) if tight else Matrix()))
                over = name == "west" and xx > 36 or name == "north" and xx < 9
                z0 = VAT - .3 if (name in ("west", "north") and xx > 34 or name == "north") else 0.0
                if name == "east":                          # on the lofts' side it stands on the floor of the loft there
                    by = Y1 - xx
                    z0 = next((z for y0, y1, z in ((0, 34, 1.0), (42, 66, SAW), (74, 101, GRIND), (104, 119, POLISH), (125, 137, SHELF)) if y0 - .8 < by < y1 + .8), VAT - .3)
                    if 78.5 < by < 97:                     # in the trough: its foot under the water
                        z0 = GRIND - .7
                if name == "west" and 11.5 - .9 < xx < 30.6 + .9:
                    z0 = -8.3
                if name == "south" and PITS[0][0] < -xx < PITS[0][1]:
                    z0 = -8.3
                if name == "north" and xx > 16:
                    z0 = SHELF
                p_ = .30 if over else .085
                put("hall", "pier %s %d" % (name, i), mesh("pier %.2f %.2f" % (p_, z0), pier(p_, z0)), m)
        for i, (a, c) in enumerate(zip(xs, xs[1:])):
            if name in ("north", "south"):                  # the long walls' shelves run into the corners
                a, c = (a + 1.5 if i == 0 else a), (c - 1.5 if i == len(xs) - 2 else c)
            L = c - a
            cnt = 3 if L > 12 else 1
            put("hall", "cornice %s %d" % (name, i), mesh("cornice %.3f" % L, corn(L)), WALL[name] @ (move((a + c) / 2, 0, TOP - .005) if name in ("north", "south") else
                # the long walls' end bays stand 3 cm into the end walls, not flush with them
                move((a + c) / 2 + (-.015 if i == 0 else .015 if i == len(xs) - 2 else 0), 0, TOP) @ Matrix.Diagonal((1 + (.03 / L if i in (0, len(xs) - 2) else 0), 1, 1, 1))))
            for q in range(2 * cnt):
                put("hall", "cornice bracket", br, WALL[name] @ move(a + L * (q + .5) / (2 * cnt), 0, TOP - .54))
    # the ceiling: coffers, and the skylight
    b = part("ceiling")
    xa = [X0 + 6 * i for i in range(2)] + [SKY[0] + 6.8 * i for i in range(5)] + [SKY[1] + 6 * i for i in range(4)]
    ya = [SKY[2] / 6 * i for i in range(6)] + [SKY[2] + (SKY[3] - SKY[2]) / 14 * i for i in range(14)] + [SKY[3] + 7 * i for i in range(3)]
    rosettes = []
    for i in range(len(xa) - 1):
        for j in range(len(ya) - 1):
            x_0, x_1, y_0, y_1 = xa[i], xa[i + 1], ya[j], ya[j + 1]
            if x_0 >= SKY[0] - .01 and x_1 <= SKY[1] + .01 and y_0 >= SKY[2] - .01 and y_1 <= SKY[3] + .01:
                continue
            r = .42
            o = [(x_0 + r, y_0 + r), (x_1 - r, y_0 + r), (x_1 - r, y_1 - r), (x_0 + r, y_1 - r)]
            O = [(x_0, y_0), (x_1, y_0), (x_1, y_1), (x_0, y_1)]
            Q = [(x_0 + r + .28, y_0 + r + .28), (x_1 - r - .28, y_0 + r + .28), (x_1 - r - .28, y_1 - r - .28), (x_0 + r + .28, y_1 - r - .28)]
            for q in range(4):
                p = (q + 1) % 4
                b.quad([(*O[p], CEIL - .45), (*O[q], CEIL - .45), (*o[q], CEIL - .45), (*o[p], CEIL - .45)], "stone")
                b.quad([(*o[p], CEIL - .45), (*o[q], CEIL - .45), (*o[q], CEIL - .20), (*o[p], CEIL - .20)], "stone")
                b.quad([(*o[p], CEIL - .20), (*o[q], CEIL - .20), (*Q[q], CEIL - .12), (*Q[p], CEIL - .12)], "gold")
                b.quad([(*Q[p], CEIL - .12), (*Q[q], CEIL - .12), (*Q[q], CEIL), (*Q[p], CEIL)], "marble")
            b.quad([(*Q[3], CEIL), (*Q[2], CEIL), (*Q[1], CEIL), (*Q[0], CEIL)], "marble")
            rosettes.append(((x_0 + x_1) / 2, (y_0 + y_1) / 2))
    c4 = [(SKY[0], SKY[2]), (SKY[1], SKY[2]), (SKY[1], SKY[3]), (SKY[0], SKY[3])]
    for q in range(4):                                      # the skylight's reveal
        p, r = c4[q], c4[(q + 1) % 4]
        b.quad([(*p, CEIL + 1), (*r, CEIL + 1), (*r, CEIL - .45), (*p, CEIL - .45)], "marble")
        s, e = Vector((*p, 0)), Vector((*r, 0))
    b.mould([(-.02, CEIL - .62), (.30, CEIL - .62), (.36, CEIL - .54), (.36, CEIL - .45)], c4, "gold")
    b.mould([(-.02, CEIL - .62), (-.02, CEIL - .40)][::-1], c4, "gold")
    put("hall", "ceiling", b.finish("JW ceiling"))
    def ros(b):
        with b.at(rot(180, "X")):
            b.lathe([(.80, 0), (.82, .06), (.70, .12), (.60, .10), (.52, .13), (.40, .26), (.22, .34), (0, .37)], "gold", 20)
    rm = mesh("ceiling rosette", ros, detail=.7)
    for i, (x, y) in enumerate(rosettes):
        put("hall", "ceiling rosette %d" % i, rm, move(x, y, CEIL))
    built("hall", "skylight", lambda b: w.skylight(b, *SKY, 4, 8, .34, 3, CEIL + .2, .55))
    # outside faces, so nothing is see-through from the course's other rooms
    b = part("outside")
    o = .5
    b.quad([(X0 - o, Y1 + o, -8.3), (X0 - o, -o, -8.3), (X0 - o, -o, CEIL + 1), (X0 - o, Y1 + o, CEIL + 1)], "stone")
    with b.at(WALL["east"]):
        for a, c in zip(ys, ys[1:]):
            m = (a + c) / 2
            with b.at(move(m, 0, 0)):
                b2 = B.quad
                t = arc(0, SPRING, H, 180, 0, 16)
                Q = lambda *p: b.quad([(x, o, z) for x, z in p][::-1], "stone")
                x_0, x_1 = a - m, c - m
                Q((x_0, -8.3), (x_1, -8.3), (x_1, SILL), (x_0, SILL)); Q((x_0, SILL), (-H, SILL), (-H, SPRING), (x_0, SPRING)); Q((H, SILL), (x_1, SILL), (x_1, SPRING), (H, SPRING))
                Q((x_0, SPRING), (-H, SPRING), (-H, CEIL + 1), (x_0, CEIL + 1)); Q((H, SPRING), (x_1, SPRING), (x_1, CEIL + 1), (H, CEIL + 1))
                for p, q in zip(t, t[1:]):
                    Q(p, q, (q[0], CEIL + 1), (p[0], CEIL + 1))
    for y, sg, holes in ((-o, 1, (-6, 6, 0, 6)), (Y1 + o, -1, (-10, 2, 20, 25))):
        a, c, z_0, z_1 = holes
        for p in ([(X0 - o, -8.3), (a, -8.3), (a, CEIL + 1), (X0 - o, CEIL + 1)], [(c, -8.3), (X1 + o, -8.3), (X1 + o, CEIL + 1), (c, CEIL + 1)], [(a, z_1), (c, z_1), (c, CEIL + 1), (a, CEIL + 1)], [(a, -8.3), (c, -8.3), (c, z_0), (a, z_0)]):
            f = [(x, y, z) for x, z in p]
            b.quad(f if sg > 0 else f[::-1], "stone")
        b.quad([(a, y, z_0), (c, y, z_0), (c, y + sg * o, z_0), (a, y + sg * o, z_0)][:: 1 if sg > 0 else -1], "floor")
    for x_0, x_1, y_0, y_1 in ((X0 - o, X1 + o, -o, SKY[2]), (X0 - o, X1 + o, SKY[3], Y1 + o), (X0 - o, SKY[0], SKY[2], SKY[3]), (SKY[1], X1 + o, SKY[2], SKY[3])):
        b.quad([(x_0, y_0, CEIL + 1), (x_1, y_0, CEIL + 1), (x_1, y_1, CEIL + 1), (x_0, y_1, CEIL + 1)], "marble")
    put("hall", "outside", b.finish("JW outside"))
    # the vat
    b = part("vat")
    n_ = 14
    b.quad([(X0, 34, VAT), (X1, 34, VAT), (X1, Y1, VAT), (X0, Y1, VAT)], "water")
    b.quad([(X0, 34, VATF), (X1, 34, VATF), (X1, Y1, VATF), (X0, Y1, VATF)], "marble")
    put("hall", "vat", b.finish("JW vat"))
    def vrim(b):
        b.span((X0, .06, VAT - .3), (X1, .34, VAT + .15), "steel", .04)
    v = mesh("vat rim", vrim)
    for i, y in enumerate(range(40, 133, 16)):
        put("hall", "vat rim %d" % i, v, move(0, y, 0))


# ------------------------------------------------------------------ the yard

def ground_y(p, x, z):
    r = PITS[p]
    edge = min(x - r[0], r[1] - x, z - r[2], r[3] - z)
    bowl = 2.4 * (1 - max(0, min(1, edge / 3.5))) ** 2
    drift = 1.1 * (.5 * math.sin(x * .55 + z * .21 + p) + .3 * math.sin(z * .73 - x * .37 + 1.3) + .2 * math.sin((x + z) * 1.31 + .7))
    return min(-8 + bowl + drift, -5.5)


RAW = ("raw_rose", "raw_amethyst", "raw_aqua", "raw_clear", "raw_citrine")
SIEVE = ("raw_amethyst", "raw_aqua", "raw_citrine", "raw_rose", "raw_clear")      # the sieves' stones, east to west (JWX_01)


# the bins sorted by colour (indices into RAW), rows north to south, west to east
ZONE = {0: [(4, 0, 1, 2, 0), (1, 2, 4, 0, 1)], 1: [(4, 1, 2, 0), (0, 3, 4, 1), (2, 0, 1, 4)], 2: [(2, 0, 1)]}


def heap_mesh(i):
    slots = [(c,) * 9 + ("raw_clear",) for c in RAW][i]
    return mesh("raw heap %d" % i, y3.heap, 3.0, 2.8, 2.1, random.Random(20 + i), slots, 10, .52, 0)


def yard():
    b = part("yard")
    def fl(x0, x1, y0, y1):
        b.quad([(x0, y0, 0), (x1, y0, 0), (x1, y1, 0), (x0, y1, 0)], "floor")
    fl(-6, -3, 0, 2.25); fl(-3, 6, 0, 10); fl(-32, -26.7, 0, 10); fl(-32, -23, 10, 11.5); fl(-25, -23, 11.5, 30.6); fl(-23, 17.5, 29.5, 34); fl(-32, -23, 30.6, 34)
    b.quad([(X0, 34, 0), (X1, 34, 0), (X1, 34, VATF), (X0, 34, VATF)], "stone")
    # pits
    for p, (x0, x1, y0, y1) in enumerate(PITS):
        nx, ny = math.ceil((x1 - x0) / .8), math.ceil((y1 - y0) / .8)
        g = [[b._v((x0 + (x1 - x0) * i / nx, y0 + (y1 - y0) * j / ny, ground_y(p, x0 + (x1 - x0) * i / nx, y0 + (y1 - y0) * j / ny))) for i in range(nx + 1)] for j in range(ny + 1)]
        for j in range(ny):
            for i in range(nx):
                b.face([g[j][i], g[j][i + 1], g[j + 1][i + 1], g[j + 1][i]], "dust")
        D = -8.3
        if p == 0:
            runs = [((x0, y0), (x0, y1)), ((x0, y1), (x1, y1)), ((x1, y1), (x1, 2.25)), ((-3, 2.25), (-6, 2.25)), ((-6, 2.25), (-6, 0))]
        else:
            runs = [((x0, y1), (x1, y1)), ((x1, y1), (x1, y0)), ((x1, y0), (x0, y0))]
        for (ax, ay), (cx, cy) in runs:                       # stone sides, a coping with a gold line, shallow piers
            s, e = Vector((ax, ay, 0)), Vector((cx, cy, 0))
            L = (e - s).length
            with b.at(k.along(s, e - s)):                      # the pit on the right (-y)
                b.quad([(0, 0, D), (L, 0, D), (L, 0, 0), (0, 0, 0)], "stone")
                w.band(b, 0, L, -.42, [(0, 0), (.05, .02), (.05, .08), (0, .10)], "gold")
                b.span((0, -.06, -.30), (L, .52, .025), "marble", .02)
                n = max(1, round(L / 3.4))
                for i in range(n + (1 if L > 3 else 0)):
                    x = min(max(L * i / n, .3), L - .3) if L > 3 else L / 2
                    b.span((x - .30, -.09, D), (x + .30, .02, -.42), "stone", .02, ("+y",))
                    b.span((x - .36, -.11, -.44), (x + .36, .02, -.29), "marble", .02, ("+y",))
    # gold diamonds let into the floor
    def dia(x, y, s=.24):
        b.quad([(x - s, y, .004), (x, y - s * .72, .004), (x, y, .022)], "gold", None, True); b.quad([(x, y - s * .72, .004), (x + s, y, .004), (x, y, .022)], "gold", None, True)
        b.quad([(x + s, y, .004), (x, y + s * .72, .004), (x, y, .022)], "gold", None, True); b.quad([(x, y + s * .72, .004), (x - s, y, .004), (x, y, .022)], "gold", None, True)
    for x in range(-30, 17, 4):
        if not (9 <= x <= 16):
            dia(x, 32)
    for y in (13, 17, 21, 25, 29):
        dia(-24, y)
    for x, y in ((-1, 8), (3, 8), (-1, 4), (3, 4), (-30, 2), (-28, 2), (-30, 6), (-28, 6)):
        dia(x, y)
    # the yard's edge over the vat
    w_ = [(-32, 34), (17.5, 34)]
    with b.at(move(0, 34, 0) @ rot(180)):
        w.band(b, -32, 32, -.34, [(0, 0), (.05, .02), (.09, .08), (.09, .30), (.06, .34), (0, .34)], "gold")
        w.band(b, -32, 32, -1.3, [(0, 0), (.05, 0), (.05, .94), (0, .94)], "marble")
    put("yard", "yard", b.finish("JW yard"))
    # spilt raw stones on the pits' ground, a cluster now and then
    def hsh(n):
        s = math.sin(n * 12.9898) * 43758.547
        return s - math.floor(s)
    def drift(b, slot, seed):
        s6.cluster(b, .75, 1.25, slot, seed, 10)
    for p, r in enumerate(PITS):                               # chips on the ground between them, each place its colour
        b, rng = B(), random.Random(90 + p)
        for i in range(230 if p == 0 else 130):
            x, y = rng.uniform(r[0] + .5, r[1] - .5), rng.uniform(r[2] + .5, r[3] - .5)
            q = min(4, int(((r[1] - x) / (r[1] - r[0]) if p == 0 else (y - r[2]) / (r[3] - r[2])) * 5 + rng.uniform(-.25, .25)))
            c = rng.uniform(.10, .38)
            b.boulder((x, y, ground_y(p, x, y) + c * .12), (c, c * .9, c * .7), (SIEVE if p == 0 else RAW)[max(0, q)], rng, 9)
        put("yard", "chips %d" % p, b.finish("JW chips %d" % p))
        n = 15 if p == 0 else 12
        for i in range(n):
            u, v, sz = hsh(p * 101 + i * 7 + 1), hsh(p * 101 + i * 7 + 2), 1.0 + .9 * hsh(p * 101 + i * 7 + 3)
            q = (i // 3 + .5 + (u - .5) * .7) / (n / 3)
            if p == 0:                                         # under each sieve its own colour
                x, y, sl = r[1] - (r[1] - r[0]) * q, r[2] + 1.9 + (r[3] - r[2] - 3.8) * (i % 3 + v) / 3, SIEVE[min(4, i // 3)]
            else:
                x, y, sl = r[0] + 1.6 + (r[1] - r[0] - 3.2) * (i % 3 + v) / 3, r[2] + (r[3] - r[2]) * q, RAW[(i // 3) % 5]
            put("yard", "spilt stones %d-%d" % (p, i), mesh("spilt " + sl, drift, sl, 40 + RAW.index(sl)), move(min(max(x, r[0] + 1.6), r[1] - 1.6), min(max(y, r[2] + 1.6), r[3] - 1.6), ground_y(p, x, y) - .12) @ rot(360 * v) @ Matrix.Scale(sz, 4))
    # the heaps: marble bins full of raw stones
    b = part("bins")
    H = 1.30
    sides = {0: [((-23, 10), (6, 10)), ((6, 29.5), (-23, 29.5)), ((-23, 29.5), (-23, 10))], 1: [((17.5, 29.5), (6, 29.5))], 2: [((17.5, 34), (17.5, 29.5)), ((32, 34), (17.5, 34))]}
    for h, rr in sides.items():
        for nth, (a, c) in enumerate(rr):
            s, e = Vector((*a, 0)), Vector((*c, 0))
            s, e = s.lerp(e, .006 / (e - s).length), e.lerp(s, .006 / (e - s).length)   # ends just inside the crossing bin's face
            L, H = (e - s).length, 1.30 + .005 * (nth % 2)
            with b.at(k.along(s, e - s)):                      # the bin on the left (+y), the way on the right
                b.span((0, .06, 0), (L, .44, H - .16), "marble", .02)
                b.span((0, .004, -.12), (L, .496, .24 + .005 * (nth % 2)), "stone", .03)
                w.band(b, 0, L, .24, [(-.05, 0), (.01, 0), (.02, .03), (.0, .07), (-.05, .08)], "gold")
                b.span((0, .0, H - .17), (L, .5, H), "marble", .035)
                w.band(b, 0, L, H - .24, [(-.06, 0), (-.03, 0), (.0, .03), (.0, .07), (-.06, .07)], "gold")
                n = max(1, round(L / 2.9))
                for i in range(n + 1):
                    x = min(max(L * i / n, .24), L - .24)
                    b.span((x - .24, .02, .2), (x + .24, .48, H - .1), "marble", .025)
                for i in range(n):
                    x_0, x_1 = L * i / n + .42, L * (i + 1) / n - .42
                    l.bead(b, [(x_0, .46), (x_1, .46), (x_1, H - .36), (x_0, H - .36)], .058, .02)
    # what the stones lie on
    for (x0, x1, y0, y1) in HEAPS:
        b.quad([(x0 + .3, y0 + .3, 1.0), (x1 - (.3 if x1 < 32 else 0), y0 + .3, 1.0), (x1 - (.3 if x1 < 32 else 0), y1 - .3, 1.0), (x0 + .3, y1 - .3, 1.0)], "dust")
    b.quad([(17.8, 29.2, .99), (32, 29.2, .99), (32, 29.8, .99), (17.8, 29.8, .99)], "dust")
    b.quad([(5.7, 10.3, .99), (6.3, 10.3, .99), (6.3, 29.2, .99), (5.7, 29.2, .99)], "dust")
    for x, y in ((6.28, 10.22),):                              # the corner where the counter meets the bins
        b.span((x - .34, y - .34, -.1), (x + .34, y + .34, 1.42), "marble", .03)
        b.span((x - .39, y - .39, 1.40), (x + .39, y + .39, 1.52), "marble", .03)
        b.span((x - .37, y - .37, 1.34), (x + .37, y + .37, 1.41), "gold", .02)
        with b.at(move(x, y, 1.51)):
            b.lathe([(.18, 0), (.18, .04), (.09, .09), (.10, .12)], "gold", 16)
            b.ball((0, 0, .29), .19, "gold", 18)
    put("yard", "bins", b.finish("JW bins"))
    rng = random.Random(7)
    i = 0
    for h, (x0, x1, y0, y1) in enumerate(HEAPS):
        nx, ny = max(1, round((x1 - x0) / 2.7)), max(1, round((y1 - y0) / 2.6))
        for a in range(nx):
            for c in range(ny):
                x, y = x0 + (x1 - x0) * (a + .5) / nx, y0 + (y1 - y0) * (c + .5) / ny
                if h == 0 and -18.6 < x < -5.4 and 13.2 < y < 21.8:
                    continue                                   # the big stone stands here
                if h == 1 and x < 9 and y < 10.4:
                    continue                                   # the counters
                x += rng.uniform(-.25, .25); y += rng.uniform(-.25, .25)
                edge = min(x - x0, y - y0, y1 - y, (x1 - x) if x1 < 32 else 99)
                sc = 1.0 if edge > 1.9 else .82
                kind = (ZONE[h][min(len(ZONE[h]) - 1, int((y1 - y) / (y1 - y0) * len(ZONE[h])))])
                kind = kind[min(len(kind) - 1, int((x - x0) / (x1 - x0) * len(kind)))]
                x = min(max(x, x0 + 1.65 * sc), x1 - 1.65 * sc); y = min(max(y, y0 + 1.6 * sc), y1 - 1.6 * sc)
                put("yard", "raw heap %d" % i, heap_mesh(kind), move(x, y, 1.0) @ rot(rng.uniform(0, 360)) @ Matrix.Diagonal((sc, sc, sc * rng.uniform(.85, 1.1), 1)))
                i += 1
    # the giant roller stone in its cradle
    def roller(b):
        R, W = 3.5, 10.0
        with b.at(rot(90, "Y")):
            z = -W / 2
            prof = [(R - .5, -W / 2), (R - .08, -W / 2), (R, -W / 2 + .08), (R, W / 2 - .08), (R - .08, W / 2), (R - .5, W / 2)]
            b.lathe(prof, "whetstone", 72)
            for u in (-.36, -.12, .12, .36):
                b.lathe([(R - .02, u * W - .16), (R + .05, u * W - .14), (R + .05, u * W + .14), (R - .02, u * W + .16)], "brass", 72)
            for sg in (-1, 1):
                with b.at(rot(0) if sg > 0 else rot(180, "X")):
                    h = W / 2
                    b.lathe([(R - .48, h - .01), (R - .48, h + .06), (R - .56, h + .08), (R - .72, h + .08), (R - .80, h + .05), (R - .80, h - .08)], "brass", 72)
                    b.lathe([(R - .80, h - .08), (.95, h - .08)], "whetstone", 72)
                    b.lathe([(1.0, h - .10), (1.0, h + .06), (.92, h + .12), (.6, h + .14), (.55, h + .30), (.45, h + .36), (.30, h + .38), (.28, h + .55), (.2, h + .6), (0, h + .62)], "brass", 36)
                    for i in range(8):
                        a = math.radians(45 * i)
                        c = (math.cos(a), math.sin(a))
                        with b.at(rot(45 * i)):
                            b.box(((R - .8 + .95) / 2, 0, h - .03), (R - 1.8, .26, .14), "brass", .03)
                        m4.bolt(b, (c[0] * .78, c[1] * .78, h + .12), .08, (0, 0, 1), "steel")
    put("yard", "big grindstone", mesh("big grindstone", roller), move(-12, 17.5, 1.5))
    def cradle(b):
        for sg in (-1, 1):
            x = sg * 5.36
            b.span((x - .42, -1.3, .95), (x + .42, 1.3, 1.45), "marble", .05)
            y3.pillow(b, x, 0, 1.5, .30, 1.3 - .3, .5, "brass") if False else None
            b.cyl((x - .22, 0, 1.5), (x + .22, 0, 1.5), .72, "brass", 28, .04)
            b.span((x - .22, -.72, 1.2), (x + .22, .72, 1.5), "brass", .04)
    put("yard", "big grindstone cradle", mesh("big grindstone cradle", cradle), move(-12, 17.5, 0))
    # counters by the way in, glass cases on them (concept A)
    def counter(b):
        b.span((0, 0, -.12), (1.25, 9.6, .16), "stone", .03)
        b.span((.05, .05, .15), (1.20, 9.55, .98), "marble", .02)
        b.span((-.0, .0, .96), (1.27, 9.6, 1.10), "marble", .03)
        with b.at(move(0, 9.6, 0) @ rot(-90)):
            w.band(b, 0, 9.6, .16, [(-.06, 0), (.0, 0), (.01, .04), (-.02, .08), (-.06, .09)], "gold")
            w.band(b, 0, 9.6, .88, [(-.06, 0), (-.03, 0), (.0, .03), (.0, .08), (-.06, .08)], "gold")
            for i in range(4):
                x_0, x_1 = 9.6 * i / 4 + .2, 9.6 * (i + 1) / 4 - .2
                l.bead(b, [(x_0, .34), (x_1, .34), (x_1, .80), (x_0, .80)], .048, .02)
    put("yard", "counter", mesh("counter", counter), move(6.0, 0, 0) @ Matrix.Diagonal((1, 10 / 9.6, 1, 1)))
    sets = [("ruby", "ruby", "rose", "ruby"), ("sapphire", "aqua", "sapphire", "sapphire"), ("emerald", "emerald", "aqua", "emerald"), ("diamond", "amethyst", "diamond", "amethyst")]
    for i, g in enumerate(sets):
        c = mesh("glass case %d" % i, s6.display_case, 1.95, .95, .06, .80, g, False)
        put("yard", "glass case %d" % i, c, move(6.66, 1.45 + 2.4 * i, 1.10) @ rot(-90))
    # railings
    rail = lambda L, h, th=.25, bay=3.0: (lambda b: y3.yard_rail(b, (0, 0), (L, 0), 0, h, bay, th))
    put("yard", "parapet west", mesh("rail 43", rail(43.0, 1.2, .25, 3.07)), move(-32, 33.875, 0))
    put("yard", "parapet east", mesh("rail 2.5", rail(2.5, 1.2, .25, 2.5)), move(15, 33.875, 0))
    put("yard", "apron rail", mesh("rail 3", rail(3.0, 1.4, .2, 3.0)), move(-6, 2.35, 0))


# ------------------------------------------------------------------ the lofts

def capital_mesh():
    return mesh("loft capital", w.capital, .42 * .92, .95, detail=.8)


def foot_mesh():
    def f(b):
        b.box((0, 0, .30), (1.26, 1.26, .60), "marble", .04)
        with b.at(move(0, 0, .60)):
            w.base_rings(b, .42, .50)
    return mesh("loft column foot", f, detail=.8)


def pillar(x, y, top, z0=VATF):
    """A column from the vat's floor to `top` (a spandrel block's underside)."""
    a, c = z0 + 1.45 + 1.10 - 1.10, top - .95
    base = VAT - .35                                            # its foot stands just out of the water
    put("lofts", "column foot", foot_mesh(), move(x, y, base))
    own = .03 if abs(top - 6.91) < .02 else 0                   # beside the troughs its abacus lay in their underside
    put("lofts", "column capital", capital_mesh(), move(x, y, c - own))
    h = c - (base + 1.10)
    def f(b):
        r = .42
        b.lathe([(r * 1.06, -.01), (r, .10), (r, h * .35), (r * .9, h - .08), (r * .95, h + .01)], "marble", 24)
    put("lofts", "column shaft", mesh("column shaft %.2f" % h, f), move(x, y, base + 1.10))


def loft(name, e, z, cols, runs, drop=1.05, th=DECK, top="floor", holes=(), lipped=None):
    """e = the slab's outline (CCW); cols [(x, y)]; runs [(p, q)] arches between columns; lipped = which edges are free."""
    b = part(name)
    from mathutils.geometry import tessellate_polygon
    tri = tessellate_polygon([[Vector((x, y, 0)) for x, y in e]])
    V = [b._v((x, y, z)) for x, y in e]
    U = [b._v((x, y, z - .84)) for x, y in e]
    for t in tri:
        f = [V[i] for i in t]
        nn = (f[1].co - f[0].co).cross(f[2].co - f[0].co)
        b.face(f if nn.z > 0 else f[::-1], top)
        f = [U[i] for i in t]
        b.face(f if (f[1].co - f[0].co).cross(f[2].co - f[0].co).z < 0 else f[::-1], "marble")
    n = len(e)
    free = lipped if lipped is not None else [i for i in range(n) if not (abs(e[i][0] - 32) < .01 and abs(e[(i + 1) % n][0] - 32) < .01 or abs(e[i][1] - 137) < .01 and abs(e[(i + 1) % n][1] - 137) < .01)]
    # free edges in runs, so the mouldings mitre at the corners
    chains, i = [], 0
    s = set(free)
    start = next((q for q in range(n) if q in s and (q - 1) % n not in s), None)
    if start is None:
        chains = [([e[q] for q in range(n)], True)]
    else:
        q = start
        cur = []
        for _ in range(n):
            if q in s:
                if not cur:
                    cur = [e[q]]
                cur.append(e[(q + 1) % n])
            elif cur:
                chains.append((cur, False)); cur = []
            q = (q + 1) % n
        if cur:
            chains.append((cur, False))
    for path, closed in chains:
        with b.at(move(0, 0, z)):
            l.lip(b, path, z, .10, closed)
            l.inlay(b, path, .32, closed)
        with b.at(move(0, 0, z - .852)):
            b.mould([(-.1, 0), (.03, 0), (.05, .03), (.02, .07), (-.02, .08)], path, "gold", closed)
    for q in free:
        l.fascia(b, e[q], e[(q + 1) % n], z - .82, z - .19)
    for p, q in runs:
        l.spandrel(b, p, q, z - .82, drop, .40, post=.02)
    for x, y in cols:
        l.pier_block(b, x, y, z - .845, z - .215)
        b.box((x, y, z - .82 - drop * .5 - .01), (.70, .70, drop + .06), "marble", .02)
        for q in range(4):
            with b.at(move(x, y, 0) @ rot(90 * q)):
                l.bead(b, [(-.22, z - .72 - drop), (.22, z - .72 - drop), (.22, z - 1.0), (-.22, z - 1.0)], -.352, .018)
        pillar(x, y, z - .84 - drop)
    put("lofts", name, b.finish("JW " + name))


def between(cs):
    return list(zip(cs, cs[1:]))


def lofts():
    i = .42
    # the cutting loft
    e = [(23, 42), (32, 42), (32, 66), (8, 66), (8, 60), (23, 60)]
    A = [(31.5, 42 + i), (23 + i, 42 + i), (23 + i, 48.0), (23 + i, 54.0), (23 + i, 60 + i), (15.9, 60 + i), (8 + i, 60 + i), (8 + i, 66 - i), (15.9, 66 - i), (23 + i, 66 - i), (31.5, 66 - i)]
    loft("cutting loft", e, SAW, A, between(A))
    # the grinding loft round its troughs
    e1 = [(23, 74), (32, 74), (32, 78), (23, 78)]
    C1 = [(31.5, 74 + i), (23 + i, 74 + i)]
    loft("grinding apron", e1, GRIND, C1, between(C1), lipped=[0, 3])
    e2 = [(23, 97), (32, 97), (32, 101), (23, 101)]
    C2 = [(31.5, 101 - i), (23 + i, 101 - i)]
    loft("grinding corner", e2, GRIND, C2, between(C2), lipped=[2])
    e3 = [(-3, 95), (4, 95), (4, 101), (-3, 101)]
    C3 = [(4 - i, 95 + i), (-3 + i, 95 + i), (-3 + i, 101 - i), (4 - i, 101 - i)]
    loft("grinding wing", e3, GRIND, C3, between(C3), lipped=[0, 2, 3])
    troughs()
    # the polishing loft
    e = [(23, 104), (32, 104), (32, 119), (19, 119), (19, 113), (23, 113)]
    A = [(31.5, 104 + i), (23 + i, 104 + i), (23 + i, 108.7), (23 + i, 113 + i), (19 + i, 113 + i), (19 + i, 119 - i), (25.5, 119 - i), (31.5, 119 - i)]
    loft("polishing loft", e, POLISH, A, between(A))
    # the north shelf
    e = [(16, 125), (32, 125), (32, 137), (16, 137)]
    A = [(31.5, 125 + i), (24, 125 + i), (16 + i, 125 + i), (16 + i, 131), (16 + i, 137 - i)]
    loft("north shelf", e, SHELF, A, between(A))
    stand()


def troughs():
    """The grindstones' two tubs let into the grinding loft, their water, railings, the ways out."""
    b = part("grinding troughs")
    F, LOW, WATER, t = 7.3, 6.8, 8.38, .25
    m4.trough(b, 23, 32, 78, 97, LOW, GRIND, F, WATER, t, "wsn")
    m4.trough(b, 4, 23, 95, 101, LOW, GRIND, F, WATER, t, "nsew")
    out = [((23, 97), (23, 78)), ((4, 95), (23, 95)), ((23, 101), (4, 101))]
    out = [((23, 95), (23, 78)), ((4, 95), (23, 95)), ((23, 101), (4, 101))]
    for p, q in out:
        s, e = Vector((*p, 0)), Vector((*q, 0))
        L = (e - s).length
        l.fascia(b, p, q, LOW - .02, GRIND - .19, round(L / 2.4), "marble", -.04, .16) if False else None
        with b.at(k.along(s, e - s)):
            n = round(L / 2.4)
            for i in range(n):
                x_0, x_1 = L * i / n + .22, L * (i + 1) / n - .22
                l.bead(b, [(x_0, LOW + .28), (x_1, LOW + .28), (x_1, GRIND - .46), (x_0, GRIND - .46)], -.004, .026)
            w.band(b, 0, L, LOW, [(0, 0), (.05, 0), (.07, .04), (.04, .10), (0, .12)], "gold")
        with b.at(move(0, 0, GRIND)):
            b.mould([(-.02, -.20), (.035, -.19), (.035, -.15), (.08, -.135), (.10, -.10), (.10, -.05), (.08, -.025), (-.02, -.02)], [p, q], "gold", False)
    cols = [(23.42, 84.3), (23.42, 90.7), (31.5, 84.3), (31.5, 90.7), (10.3, 95.42), (16.7, 95.42), (10.3, 100.58), (16.7, 100.58), (23.42, 95.42)]
    for p, q in (((23.42, 78.0), cols[0]), (cols[0], cols[1]), (cols[1], cols[8]), ((4.0, 95.42), cols[4]), (cols[4], cols[5]), (cols[5], cols[8]), ((4.0, 100.58), cols[6]), (cols[6], cols[7]), (cols[7], (23.42, 100.58))):
        l.spandrel(b, p, q, LOW, 1.0, .40, post=.02)
    for x, y in cols:
        b.box((x, y, LOW - .52), (.70, .70, 1.06), "marble", .02)
        pillar(x, y, LOW - 1.03)
    put("lofts", "grinding troughs", b.finish("JW grinding troughs"))
    r1 = mesh("trough rail 19", lambda b: m4.pipe_rail(b, (0, 0), (19, 0), 0, 1.0, 3.17))
    put("lofts", "trough 1 rail", r1, move(23.125, 78, GRIND) @ rot(90))
    put("lofts", "trough 2 rail south", r1, move(4, 95.125, GRIND))
    put("lofts", "trough 2 rail north", r1, move(4, 100.875, GRIND))
    ld = mesh("trough ladder", m4.ladder, 1.2, 0, 1.5)
    put("lofts", "trough 1 ladder", ld, move(24.8, 78.25, F) @ rot(180))
    put("lofts", "trough 2 ladder", ld, move(22.75, 99.8, F) @ rot(-90))


def stand():
    """The crown's stand: a red velvet deck in a gold rim on a marble tower, scrolls under it, slim columns at its corners."""
    e = [(-8, 123), (8, 123), (8, 137), (-10, 137), (-10, 131), (-8, 131)]
    i = .42
    loft("crown stand", e, STAND, [], [], top="carpet")
    b = part("stand tower")
    def ring8(q, ch=.42):                                      # the tower's section, q in from the grey box' faces
        x, y = 3 - q, 4 - q
        return [(-x + ch, 129 - y), (x - ch, 129 - y), (x, 129 - y + ch), (x, 129 + y - ch), (x - ch, 129 + y), (-x + ch, 129 + y), (-x, 129 + y - ch), (-x, 129 - y + ch)]
    lo, hi = [b._v((x, y, VATF)) for x, y in ring8(.55)], [b._v((x, y, 18.3)) for x, y in ring8(0)]
    for i in range(8):
        b.face([lo[i], lo[(i + 1) % 8], hi[(i + 1) % 8], hi[i]], "slab", None, True)
    b.mould([(0, VAT - .5), (.30, VAT - .5), (.33, VAT - .4), (.33, VAT + .30), (.24, VAT + .44), (.24, VAT + .62), (.12, VAT + .80), (.10, VAT + 1.0), (.02, VAT + 1.08), (-.1, VAT + 1.08)], ring8(.52), "gold")
    b.mould([(-.02, 18.02), (.05, 18.04), (.09, 18.12), (.05, 18.20), (.05, 18.30), (.16, 18.46), (.26, 18.58), (.30, 18.74), (.30, 18.90), (.22, 18.98), (.22, 19.17), (0, 19.17)], ring8(0), "gold")
    put("lofts", "stand tower", b.finish("JW stand tower"))
    s = mesh("stand scroll", l.s_bracket, 0, 0, 0, 2.7, 1.9, .72)
    for q, (d, xs) in enumerate(((4, (-2.2, 2.2)), (3, (-3.2, 3.2)), (4, (-2.2, 2.2)), (3, (-3.2, 3.2)))):
        for x in xs:
            put("lofts", "stand scroll", s, move(0, 129, STAND - .845) @ rot(90 * q) @ move(x, -d, 0))
    put("lofts", "crown pedestal", mesh("crown pedestal", l.stand_top, 1.2, 1.2, 0, 1.4), move(0, 128, STAND))
    put("lofts", "crown cushion", mesh("crown cushion", l.cushion, 1.6, 1.6, .52, "velvet", 30, .38), move(0, 128, STAND + 1.41))


# ------------------------------------------------------------------ the machines

def hanger(group, name, x, y, z0, z1, r=.085):
    """A steel rod from the ceiling with brass ferrules."""
    def f(b):
        L = z1 - z0
        b.cyl((0, 0, 0), (0, 0, L), r, "steel", 12, 0, None, (False, False))
        for z in (.0, L * .33, L * .66):
            b.cyl((0, 0, z), (0, 0, z + .22), r * 1.7, "brass", 14, .02)
        with b.at(move(0, 0, L - .5)):
            b.lathe([(r * 1.1, 0), (r * 2.0, .08), (r * 2.2, .2), (r * 4.4, .42), (r * 4.4, .5)], "brass", 18)
    put(group, name, mesh("hanger %.2f %.3f" % (z1 - z0, r), f), move(x, y, z0))


def machines():
    # the sieves
    S = 10.0
    def shaftb(b):
        y3.shaft(b, -31.9, -2.3, 5, S, .175)
        for xx in (-4.2, -25.9):
            pass
        y3.crank(b, -3.0 + .0, 5, S, .8)
        # the wall's bearing
        with b.at(move(-32, 5, S) @ k.along((0, 0, 0), (1, 0, 0))):
            b.span((0, -.55, -.75), (.10, .55, .75), "marble", .03)
            b.cyl((.08, 0, 0), (.62, 0, 0), .36, "brass", 26, .03)
            b.cyl((.10, 0, 0), (.20, 0, 0), .50, "brass", 26, .03)
    shaft = [None]
    put("machines", "sieve shaft", mesh("sieve shaft", shaftb))
    for kk in range(5):
        cx = -3 - (1.15 + 1.5 + kk * 4.6)
        def f(b):
            y3.sieve(b, chips=False)
            y3.sieve_chains(b, 0, 0, S)
        put("machines", "sieve %d" % (kk + 1), mesh("sieve", f), move(cx, 5, 0))
        put("machines", "sieve %d stones" % (kk + 1), mesh("sieve stones " + SIEVE[kk], y3.sieve_load, SIEVE[kk], 60 + kk), move(cx, 5, 0))
        def c(b):
            for sx in (-1, 1):
                y3.collar(b, sx * .55, 0, 0, .175)
        put("machines", "sieve collars %d" % (kk + 1), mesh("sieve collars", c), move(cx, 5, S))
    def frame(b):                                               # what carries the shaft's east end: a truss from heap 1 to the wall
        with b.at(move(-2.35, 0, 0) @ rot(90)):
            y3.truss(b, .0, 11.1, 0, S - 1.10, S - .50, .6, 1.1)
            y3.pillow(b, 0, 0, 0, .1, -.1) if False else None
        with b.at(move(-2.35, 5, 0)):
            b.span((-.36, -.62, S - .52), (.36, .62, S - .38), "brass", .03)
            y3.pillow(b, 0, 0, S, .175, S - .40, .5)
    put("machines", "sieve gantry", mesh("sieve gantry", frame))
    put("machines", "sieve gantry leg", mesh("truss leg 8.95", y3.truss_leg, 0, 0, 0, S - 1.08), move(-2.35, 10.95, 0) @ rot(90) if False else move(-2.35, 10.72, 0) @ rot(0) @ Matrix.Diagonal((.95, .40, 1, 1)))
    # the claws
    ZR = 8.55
    def gan(b):
        y3.truss(b, -31.95, -21.95, 0, ZR, ZR + .55, .6, 1.0)
        l.s_bracket(b, 0, 0, 0, 1, 1, .1) if False else None
    g = mesh("claw gantry", gan)
    leg = mesh("claw gantry leg", y3.truss_leg, 0, 0, 0, ZR + .02, .62, 1.7, .6, -1)
    wb = mesh("claw wall bracket", l.s_bracket, 0, 0, 0, 1.9, 1.3, .55)
    for i, y in enumerate((16.0, 21.5, 27.0)):
        put("machines", "claw gantry %d" % (i + 1), g, move(0, y, 0))
        put("machines", "claw gantry leg %d" % (i + 1), leg, move(-22.4, y, -.01))
        put("machines", "claw wall bracket %d" % (i + 1), wb, move(-32, y, ZR + .0) @ rot(90))
        put("machines", "claw trolley %d" % (i + 1), mesh("claw trolley", y3.trolley, 0, 0, 0), move(-24, y, 8.25))
        hz = [6.0, 4.6, 6.0][i]
        def ch(b, L=8.0 - hz - .30):
            for q in (-.15, 0, .15):
                b.chain((q, 0, 0), (q * .93, 0, -L), "brass", .20, .028, 5, 8)
        put("machines", "claw chain %d" % (i + 1), mesh("claw chain %.1f" % hz, ch), move(-24, y, 8.0))
        put("machines", "claw hub %d" % (i + 1), mesh("claw hub", y3.claw_hub, 0, 0, 0), move(-24, y, hz))
        for j in range(3):
            put("machines", "claw jaw %d-%d" % (i + 1, j + 1), mesh("claw jaw", y3.jaw), move(-24, y, hz - .18) @ rot(120 * j) @ move(.45, 0, 0) @ rot(8 if i != 1 else -10, "Y"))
        if i != 1:
            def st(b):
                m4.rock(b, (0, 0, 0), (.90, .78, .72), "raw_amethyst", 9, 7, .16)
            put("machines", "claw stone %d" % (i + 1), mesh("claw stone", st), move(-24, y, hz - .8))
        for q in range(4):                                      # the pile it picks from (walked through: low)
            def lump(b):
                s6.cluster(b, .34, .50, "raw_rose", 12, 7)
            put("machines", "claw pile %d-%d" % (i + 1, q), mesh("claw pile lump", lump), move(-24 + (q % 2 - .5) * .8, y + (q // 2 - .5) * .75, 0) @ rot(97 * q))
    # the saws and their carts
    def sr(b):
        m4.rails(b, 23.05, 31.6)
    for i, y in enumerate((49.0, 53.5, 58.0)):
        put("machines", "cart rails %d" % (i + 1), mesh("cart rails", sr), move(0, y, SAW))
        put("machines", "saw cart %d" % (i + 1), mesh("saw cart", m4.cart), move([25.5, 27.4, 25.5][i], y, SAW))
        M = move(32, y, SAW) @ rot(-90)
        put("machines", "saw housing %d" % (i + 1), mesh("saw housing", m4.saw_house), M)
        put("machines", "saw blade %d" % (i + 1), mesh("saw blade", m4.saw_blade), move(31.55, y, SAW + 1.7) @ rot(-90) @ rot(90, "X"))
    # the grindstones
    ZG = 7.25
    for i in range(10):
        good = i in (2, 7)
        me = mesh("grindstone " + ("with" if good else "against"), m4.grindstone, 3.5, 1.2, good)
        wl = mesh("grindstone well", m4.well, 3.5, 1.2, 0, 6.8 - ZG)
        if i < 5:
            x, y, r = 27.5, 78 + (i + .5) * 3.8, 0
        else:
            x, y, r = 23 - (i - 5 + .5) * 3.8, 98.0, 90
        put("machines", "grindstone %d" % (i + 1), me, move(x, y, ZG) @ rot(r))
        put("machines", "grindstone well %d" % (i + 1), wl, move(x, y, ZG) @ rot(r))
        def ax(b, good=good):
            b.cyl((-1.02, 0, 0), (1.02, 0, 0), .11, "brass", 16, .02)
            for sg in (-1, 1):
                if sg < 0:
                    m4.grind_bearing(b, sg * .95, 0, 0, 7.3 - ZG)
            with b.at(rot(90, "Y")):                            # the belt's pulley on the hub
                b.lathe([(.10, .74), (.36, .74), (.36, .78), (.31, .80), (.31, .90), (.36, .92), (.36, .96), (.10, .96)], "brass", 26)
            m4.grind_bearing(b, 1.12, 0, 0, 7.3 - ZG)
            for sg in (-1, 1):                                  # the belt up to the shaft
                top = (12.5 - ZG)
                s2 = -sg if good else sg
                a, c = Vector((.85, sg * .33, 0)), Vector((.85, s2 * .33, top))
                d = c - a
                with b.at(k.along(a, d, (1, 0, 0))):
                    b.box((d.length / 2, 0, 0), (d.length, .035, .11), "green" if good else "belt", .008)
            with b.at(move(0, 0, 12.5 - ZG) @ rot(90, "Y")):
                b.lathe([(.12, .74), (.36, .74), (.36, .78), (.31, .80), (.31, .90), (.36, .92), (.36, .96), (.12, .96)], "brass", 26)
        put("machines", "grindstone drive %d" % (i + 1), mesh("grindstone drive " + ("with" if good else "against"), ax), move(x, y, ZG) @ rot(r))
    def sh(b):
        b.cyl((0, -10.6, 0), (0, 10.6, 0), .15, "steel", 18, .02)
        for y in (-10.4, 10.4):
            with b.at(move(0, y, 0) @ rot(90)):
                b.cyl((-.16, 0, 0), (.16, 0, 0), .27, "brass", 22, .03)
                with b.at(rot(90 if y < 0 else -90, "Y") if False else rot(-90 if y < 0 else 90, "Y")):
                    b.lathe([(.20, .15), (.20, .24), (.16, .29), (.08, .31), (0, .32)], "brass", 22)
                b.span((-.12, -.16, 0), (.12, .16, .42), "brass", .03)
    put("machines", "grinding shaft 1", mesh("grinding shaft", sh), move(28.35, 87.5, 12.5))
    put("machines", "grinding shaft 2", MESH["grinding shaft"], move(13.5, 98.85, 12.5) @ rot(90))
    for q, (x, y) in enumerate(((28.35, 77.1), (28.35, 97.9), (3.1, 98.85), (23.9, 98.85))):
        hanger("machines", "grinding shaft hanger %d" % q, x, y, 12.9, CEIL, .10)
    s1 = mesh("step row", m4.step_block, 1.2, .9, 8.3, 8.95)
    for j in range(6):
        put("machines", "grindstone step 1-%d" % j, s1, move(27.5, 78 + j * 3.8, 0))
        put("machines", "grindstone step 2-%d" % j, s1, move(23 - j * 3.8, 98, 0) @ rot(90))


# ------------------------------------------------------------------ the light's devices

def light_ring(b, inside="mirror"):
    """The gold ring one steps into: D 1.6, .09 high."""
    b.lathe([(.80, 0), (.80, .06), (.775, .09), (.70, .09), (.655, .07), (.65, .05)], "gold", 48)
    b.lathe([(.655, .055), (0, .055)], inside, 48)
    for i in range(6):
        a = math.radians(60 * i)
        with b.at(rot(60 * i)):
            b.box((.70, 0, .085), (.14, .10, .045), "gold", .015)


def lights():
    from mathutils import Matrix as Mx
    for i, (pl, mi, fr) in enumerate(PLATES):
        P, F = Vector(pl), Vector(fr)
        end = F + Vector((0, 0, 1.1))
        aim = (Vector(mi) if mi else end) - P
        aim.z = 0
        aim.normalize()
        yaw = math.degrees(math.atan2(aim.y, aim.x))
        T = move(*P) @ rot(yaw)
        def pf(b):
            b.lathe([(1.98, 0), (2.0, .012), (2.0, .048), (1.97, .06), (1.84, .06), (1.82, .048)], "gold", 72)
            b.lathe([(1.825, .048), (0, .048)], "marble", 72)
            b.lathe([(1.70, .048), (1.695, .056), (1.655, .056), (1.65, .048)], "gold", 72)
            with b.at(move(.3, 0, .035)):
                light_ring(b, "marble")
                for q in range(8):
                    with b.at(rot(45 * q)):
                        b.plate([(.14, -.055), (.58 if q % 2 == 0 else .42, 0), (.14, .055)], .050, .068, "gold", .003, bottom=False)
        put("lights", "light %d plate" % (i + 1), mesh("light plate", pf), T)
        d = .9 if i == 0 else .7
        put("lights", "light %d jewel stand" % (i + 1), mesh("jewel stand %.1f" % d, d5.jewel_stand, .75, d), T @ move(-1.6, 0, .05) @ Mx.Diagonal((1, 1, .93, 1)))
        gem = ("amethyst", "emerald", "rose")[i]
        put("lights", "light %d jewel" % (i + 1), mesh("jewel " + gem, d5.jewel, .78, gem, 1.0), T @ move(-1.6, 0, 1.1))
        src = Vector(mi) if mi else P - aim * 1.6 + Vector((0, 0, 1.1))
        inw = end - src
        inw.z = 0
        yy = math.degrees(math.atan2(inw.y, inw.x)) - 90
        put("lights", "light %d end hoop" % (i + 1), mesh("end hoop", d5.hoop, 1.25), move(F.x, F.y, F.z + 1.30) @ rot(yy))
        if not mi:
            continue
        M = Vector(mi)
        J = P - aim * 1.6 + Vector((0, 0, 1.1))
        n = ((J - M).normalized() + (end - M).normalized()).normalized()
        # local -y = the glass's way
        yv = -n
        xv = yv.cross(Vector((0, 0, 1))).normalized()
        zv = xv.cross(yv).normalized()
        R = Matrix((xv, yv, zv)).transposed().to_4x4()
        put("lights", "mirror %d" % i, mesh("mirror", d5.mirror, 2.2, 1.6), move(*M) @ R)
        b = part("mirror %d hanging" % i)
        for sx in (-1, 1):
            eye = M + (R.to_3x3() @ Vector((sx * .92, 0, 1.08)))
            c = eye + Vector((0, 0, 4.6))
            b.chain(eye, c, "brass", .24, .034, 5, 8)
            topz = CEIL - (1.55 if i == 1 else .35)
            b.cyl(c, (c.x, c.y, topz), .045, "steel", 10, 0)
            b.ball(c, .10, "brass", 12)
        mid = M
        ex = R.to_3x3() @ Vector((1, 0, 0))
        ang = math.degrees(math.atan2(ex.y, ex.x))
        if i == 1:
            with b.at(move(M.x, M.y, CEIL - 1.3) @ rot(ang)):
                d5.pulley(b, 1.84, .34)
                b.box((0, 0, .95), (.5, .5, .72), "steel", .04)
            for q, o in ((0, 0),):
                b.cyl((M.x + 2.2, M.y, 21.6), (M.x + 2.2, M.y, CEIL - 1.0), .045, "steel", 10, 0)
                b.cyl((M.x + .9, M.y, CEIL - .95), (M.x + 2.2, M.y, CEIL - .95), .05, "steel", 10, .01)
                b.ball((M.x + 2.2, M.y, CEIL - .95), .12, "brass", 12)
                b.chain((M.x + 2.2, M.y, 20.25), (M.x + 2.2, M.y, 21.6), "brass", .24, .034, 5, 8)
        else:
            for sx in (-1, 1):
                p = M + ex * (sx * .92)
                with b.at(move(p.x, p.y, CEIL - .45)):
                    b.lathe([(.06, 0), (.14, .06), (.16, .2), (.34, .40), (.34, .45)], "brass", 18)
        put("lights", "mirror %d hanging" % i, b.finish("JW mirror %d hanging" % i))
        if i == 1:
            put("lights", "mirror counterweight", mesh("counterweight", d5.counterweight), move(M.x + 2.2, M.y, 19.4))
        for u in ((.35,) if i == 1 else (.35, .65)):
            on = M.lerp(end, u) + Vector((0, 0, .25))
            hub = on + Vector((0, 0, 3.4))
            dv = end - M
            H = move(*hub) @ rot(math.degrees(math.atan2(dv.y, dv.x)) - 90)          # local y = along the light, swings in xz
            put("lights", "polishing arm head", mesh("arm head", d5.arm_head), H)
            put("lights", "polishing arm", mesh("arm", d5.arm, 3.5, (1.04, 1.04, .9)), H @ rot({0: 0, 1: 18, 2: -14}[i if u < .5 else 1], "Y"))
            hanger("lights", "polishing arm rod", hub.x, hub.y, hub.z + .60, CEIL, .12)
    # the chain loop's sunk track on the polishing floor
    def loop(b):
        x0, x1, y0, y1 = 24, 31, 104.8, 107.4
        for p, q in (((x0, y0), (x1, y0)), ((x1, y0), (x1, y1)), ((x1, y1), (x0, y1)), ((x0, y1), (x0, y0))):
            s, e = Vector((*p, 0)), Vector((*q, 0))
            L = (e - s).length
            with b.at(k.along(s, e - s)):
                b.span((.2, -.13, 0), (L - .2, .13, .012), "steel", .004, ("-z",))
                for sg in (-1, 1):
                    b.span((.2, sg * .13 - .025, 0), (L - .2, sg * .13 + .025, .03), "brass", .008, ("-z",))
                n = round((L - .5) / .34)
                for i in range(n):
                    x = .25 + (L - .5) * (i + .5) / n
                    b.span((x - .12, -.055, .01), (x + .12, .055, .045), "brass", .012, ("-z",))
        for x in (x0, x1):
            for y in (y0, y1):
                b.lathe_at = None
                with b.at(move(x, y, 0)):
                    b.lathe([(.27, 0), (.27, .05), (.24, .08), (.10, .09), (.09, .12), (0, .125)], "brass", 24)
    put("lights", "chain loop", mesh("chain loop", loop), move(0, 0, POLISH))
    # the prisms
    for p, (c, rings, dirv) in enumerate((((26.5, 112.5, POLISH), [(22.5, 116.5), (26.5, 116.5), (30.5, 116.5)], (0, 1)), ((23, 131, SHELF), [(18.5, 127), (18.5, 131), (18.5, 135)], (-1, 0)))):
        put("lights", "prism %d stand" % (p + 1), mesh("prism stand", d5.prism_stand), move(*c))
        put("lights", "prism %d" % (p + 1), mesh("prism stone", d5.prism_stone, 1.06, 1.42), move(c[0], c[1], c[2] + .69) @ rot(math.degrees(math.atan2(dirv[1], dirv[0]))))
        for q, (x, y) in enumerate(rings):
            put("lights", "prism %d ring %d" % (p + 1, q + 1), mesh("prism ring", light_ring), move(x, y, c[2]))
            s, e = Vector((c[0], c[1], 0)), Vector((x, y, 0))
            d = (e - s)
            L = d.length
            def chn(b, L=L):
                a0, a1 = .66, L - .76
                b.span((a0, -.17, 0), (a1, .17, .02), "gold", .006, ("-z",))
                for sg in (-1, 1):
                    b.span((a0, sg * .145 - .035, .0), (a1, sg * .145 + .035, .05), "gold", .015, ("-z",))
                b.span((a0, -.08, .018), (a1, .08, .026), "prism", .003, ("-z",))
                for xx in (a0 + .06, a1 - .06):
                    b.box((xx, 0, .035), (.12, .42, .07), "gold", .02)
            put("lights", "prism %d channel %d" % (p + 1, q + 1), mesh("prism channel %.2f" % L, chn), k.along((c[0], c[1], c[2]), d))
    # the catching frames
    def cf(b):                                                   # the pivot at the floor's outer edge; -y = out
        b.span((-1.25, 0, -.30), (1.25, 1.2, -.02), "marble", .03)
        b.span((-1.12, .12, -.05), (1.12, 1.10, 0), "floor", .006)
        b.mould([(-.02, -.24), (.05, -.22), (.07, -.16), (.05, -.06), (-.02, 0), (-.10, 0)], [(-1.25, 0), (1.25, 0), (1.25, 1.2), (-1.25, 1.2)], "gold")
        for sg in (-1, 1):
            b.box((sg * 1.15, .15, .75), (.16, .16, 1.5), "gold", .025)
            b.box((sg * 1.15, .15, .08), (.26, .26, .16), "gold", .03)
            b.box((sg * 1.15, .15, 1.5), (.24, .24, .20), "gold", .03)
            b.ball((sg * 1.15, .15, 1.67), .085, "gold", 12)
        b.box((0, .15, 1.5), (2.3, .15, .15), "gold", .025)
        b.box((0, .15, .10), (2.3, .15, .12), "gold", .025)
        with b.at(move(0, .15, 1.56)):                           # the lamp's cup: the lamp itself is Unity's
            b.lathe([(.10, 0), (.09, .04), (.06, .07), (.13, .13), (.19, .20), (.205, .24), (.18, .24), (.12, .17), (0, .13)], "gold", 20)
    def cb(b):                                                   # the wall behind it: panes in a gold frame on the lip
        for sg in (-1, 1):
            b.box((sg * 1.18, 0, .70), (.14, .16, 1.40), "gold", .025)
            b.ball((sg * 1.18, 0, 1.44), .085, "gold", 12)
        b.box((0, 0, 1.335), (2.30, .13, .13), "gold", .025)
        b.box((0, 0, .07), (2.30, .13, .14), "gold", .025)
        b.box((0, 0, .70), (2.24, .035, 1.18), "glass", .004)
        for sg in (-1, 1):
            b.box((sg * .56, 0, .70), (.045, .07, 1.18), "gold", .012)
    f, wl = mesh("catching frame", cf), mesh("catching frame wall", cb)
    lamp = mesh("catching frame lamp", lambda b: b.ball((0, 0, 0), .2, "diamond", 18))
    for q, x in enumerate((22.5, 26.5, 30.5)):
        put("lights", "catching frame 1-%d" % (q + 1), f, move(x, 123.8, SHELF)); put("lights", "catching frame lamp", lamp, move(x, 123.95, SHELF + 1.80))
        put("lights", "catching frame wall 1-%d" % (q + 1), wl, move(x, 125.1, SHELF))
    for q, y in enumerate((127, 131, 135)):
        put("lights", "catching frame 2-%d" % (q + 1), f, move(9.2, y, STAND) @ rot(90)); put("lights", "catching frame lamp", lamp, move(9.05, y, STAND + 1.80))
        put("lights", "catching frame wall 2-%d" % (q + 1), wl, move(7.9, y, STAND) @ rot(90))


# ------------------------------------------------------------------ dressing

def dressing():
    def bench(b):
        s6.workbench(b, 2.4, .88, 1.0, False)
    bm = mesh("bench 2.4", bench)
    mg, vs = mesh("magnifier", s6.magnifier), mesh("vise", s6.vise, 1.25)
    tr = [mesh("gem tray %d" % i, s6.gem_tray, .95, .66, .14, sl) for i, sl in enumerate((("ruby", "sapphire", "emerald", "amethyst"), ("aqua", "diamond", "rose"), ("raw_rose", "raw_amethyst", "raw_clear")))]
    sc = mesh("balance", s6.scale, .85)
    for i, (y, z) in enumerate(((45.6, SAW), (109.2, POLISH), (114.2, POLISH))):
        M = move(31.55, y, z) @ rot(-90)
        put("dressing", "bench %d" % i, bm, M)
        if i == 0:
            put("dressing", "bench vise", vs, M @ move(.75, 0, 1.0)); put("dressing", "bench tray", tr[2], M @ move(-.55, 0, 1.0)); put("dressing", "bench glass", mg, M @ move(.18, .1, 1.0))
        elif i == 1:
            put("dressing", "bench glass", mg, M @ move(-.75, .08, 1.0)); put("dressing", "bench tray", tr[0], M @ move(.45, -.02, 1.0))
        else:
            put("dressing", "bench balance", sc, M @ move(-.62, 0, 1.0)); put("dressing", "bench tray", tr[1], M @ move(.52, 0, 1.0))
    # Solid since 12-22 (RoyalJewelWorkshopBuilder.Props has their boxes: move both together): none stands in a prism's
    # ring, by a ride's landing or against the first cart's lane.
    # out of the way: the corners by the east wall, over the bins
    bar = mesh("tumbling barrel", s6.barrel)
    put("dressing", "tumbling barrel 1", bar, move(31.2, 64.7, SAW) @ rot(-90) @ Matrix.Scale(.92, 4))
    put("dressing", "tumbling barrel 2", bar, move(31.2, 75.0, GRIND) @ rot(-90) @ Matrix.Scale(.92, 4))
    def block(b):
        s6.cell_6(b)
    cl = mesh("crystal block", block)
    put("dressing", "crystals 1", cl, move(31.5, 130.4, SHELF + .54) @ rot(-90))
    put("dressing", "crystals 2", cl, move(31.5, 135.9, SHELF + .54) @ rot(-90))
    put("dressing", "crystals 3", cl, move(31.5, 105.2, POLISH + .54 * .8) @ rot(-90) @ Matrix.Scale(.8, 4))
    st = mesh("stool", m4.stool)
    put("dressing", "stool 1", st, move(31.3, 43.8, SAW))
    put("dressing", "stool 2", st, move(31.3, 106.9, POLISH) @ rot(30))
    put("dressing", "jointed mirror", mesh("jointed mirror", d5.stand_mirror), move(31.3, 111.7, POLISH) @ rot(-60))
    case = mesh("display case", s6.display_case, 1.2, .85, .75, .85, ("ruby", "sapphire", "diamond"))
    put("dressing", "display case 1", case, move(31.4, 133.0, SHELF) @ rot(-90))
    put("dressing", "display case 2", case, move(4.0, 136.45, STAND))


def lighten(level):
    """Before build_all: 0 = the lightened models, 1 = their far halves, None = as compared with the sheets."""
    global LEVEL
    LEVEL = level
    LIGHT.clear()
    LIGHT.update(json.load(open(os.path.join(k.HERE, "jw_light.json"))))


def build_all(parts=None):
    t = time.time()
    for name, f in (("hall", hall), ("yard", yard), ("lofts", lofts), ("machines", machines), ("lights", lights), ("dressing", dressing)):
        if parts and name not in parts:
            continue
        f()
        print("PART", name, "%.1fs" % (time.time() - t), flush=True)
    k.preview_materials()


def report():
    out, tot, uniq = {}, 0, set()
    for g, c in ROOT.items():
        n = sum(k.tri_count(o.data) for o in c.objects)
        out[g] = {"objects": len(c.objects), "tris": n, "meshes": len({o.data.name for o in c.objects})}
        tot += n
        uniq |= {o.data.name for o in c.objects}
    out["total"] = {"tris": tot, "objects": sum(len(c.objects) for c in ROOT.values()), "meshes": len(uniq), "mesh_tris": sum(k.tri_count(bpy.data.meshes[n]) for n in uniq)}
    top = sorted(((sum(1 for c in ROOT.values() for o in c.objects if o.data.name == n) * k.tri_count(bpy.data.meshes[n]), n) for n in uniq), reverse=True)[:25]
    out["heaviest"] = [[n, t] for t, n in top]
    return out


# builder (x, y, z) pos -> look, fov (vertical)
VIEWS = {
    "jwx01": ((-4, 7, .8), (-17, -7, 7), 66), "jwx01b": ((-22, 7, 10), (-29, -7, 22), 66), "jwx02": ((18, 9, 57), (14, 8, 72), 70), "jwx03": ((31, 13.5, 72), (18, 8, 96), 66),
    "jwx04": ((27, 28, 119), (10, 19, 131), 60), "entry": ((4, 5.5, -4), (-16, -1, 14), 66), "claws": ((-15, 7, 7), (-25, 1, 24), 66), "saws": ((22, 9.5, 41), (28, 4.4, 56), 66),
    "row2": ((-4, 13, 92), (16, 13, 106), 70), "polish": ((12, 26, 104), (26, 15, 119), 60),
    "hall_south": ((-28, 30, 5), (14, 6, 90), 72), "hall_north": ((-26, 33, 132), (14, 4, 40), 72), "east_wall": ((-26, 16, 66), (32, 21, 78), 70), "yard": ((-28, 14, 33), (-2, 0, 8), 72),
    "crown": ((6, 24, 119), (0, 20.8, 129), 55), "start": ((0, 3.2, -3), (-3, 1.4, 12), 70),
    "sky": ((-3, 3, 45), (0, 38, 90), 80), "cushion": ((2.6, 23.2, 125.4), (0, 21.6, 128), 45), "cap": ((20.6, 3.2, 40.4), (23.4, 2.6, 42.4), 50), "lintel": ((-4, 22.2, 130), (-4, 23.4, 137), 75), "under": ((2, 1.5, 78), (18, 7, 96), 70), "wall": ((-20, 6, 52), (-32, 6, 60), 60), "sieve": ((-6, 3.2, 1.5), (-13, -.5, 7), 60), "arms": ((14, 13.5, 82), (18, 15, 94), 55),
    "mirror": ((14, 12, 68), (8, 11, 75), 50), "prism": ((22, 15.8, 108.5), (26.5, 13.6, 114.5), 60), "hoop": ((24, 6.2, 47), (30, 6, 53), 62), "pit2": ((-23.5, 2.2, 12), (-29, -6, 24), 70),
    "bench": ((27.5, 15.3, 111.5), (31.6, 14, 108.6), 55), "counter": ((1.0, 2.2, 8.5), (7, 1.2, 3.5), 55), "wells": ((14, 4.6, 88), (18, 6.5, 98), 60),
}


def interior_light(sc):
    """Plain daylight to look at the shapes by (the map's lighting is the user's later stage)."""
    k.neutral_light(sc, 1.0, 0, 0)
    nt = sc.world.node_tree
    ramp = next(n for n in nt.nodes if n.type == "VALTORGB")
    el = ramp.color_ramp.elements
    while len(el) > 2:
        el.remove(el[-1])
    el[0].position, el[0].color = .30, (.56, .50, .45, 1)
    el[1].position, el[1].color = .75, (1.02, .99, .97, 1)
    next(n for n in nt.nodes if n.type == "BACKGROUND").inputs[1].default_value = .74
    mix = next(n for n in nt.nodes if n.type in ("MIX_RGB", "MIX"))
    mix.inputs[2].default_value = (.40, .70, 1.22, 1)
    key = bpy.data.objects["pg key"]
    key.data.energy, key.data.color, key.data.angle = 4.2, (1, .91, .77), math.radians(1.0)
    key.rotation_euler = (math.radians(44), 0, math.radians(62))
    bpy.data.objects["pg fill"].data.energy = .35
    bpy.data.objects["pg fill"].data.use_shadow = False
    bpy.data.objects["pg fill"].rotation_euler = (math.radians(60), 0, math.radians(40))


def shoot(names, W=1536, H=1024, out="map", samples=24):
    t0 = time.time()
    sc, cam = k.still_setup(W, H, 50)
    interior_light(sc)
    print("SHOT setup %.1fs" % (time.time() - t0), flush=True)
    ev = sc.eevee
    ev.taa_render_samples = samples
    try:
        ev.use_raytracing = True
        ev.ray_tracing_method = "SCREEN"
    except Exception:
        pass
    for n in ("glass", "prism"):
        m = bpy.data.materials.get("JW | " + n)
        if m:
            m.use_transparent_shadow = True
    for o in bpy.data.objects:
        if "glass" in o.name or "outside" in o.name:
            o.visible_shadow = "outside" in o.name
    os.makedirs(os.path.join(k.STILLS, out), exist_ok=True)
    cam.data.sensor_fit = "VERTICAL"
    cam.data.clip_start, cam.data.clip_end = .05, 400
    for n in names:
        p, t, fov = VIEWS[n]
        p, t = Vector((p[0], p[2], p[1])), Vector((t[0], t[2], t[1]))
        cam.location = p
        cam.rotation_euler = (t - p).to_track_quat("-Z", "Y").to_euler()
        cam.data.angle_y = math.radians(fov)
        sc.render.filepath = os.path.join(k.STILLS, out, n + ".png")
        s = time.time()
        bpy.ops.render.render(write_still=True)
        print("SHOT", n, "%.1fs" % (time.time() - s), flush=True)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    if args[0] == "save":
        for o in list(bpy.data.objects):
            bpy.data.objects.remove(o)
        build_all()
        r = report()
        json.dump(r, open(os.path.join(k.HERE, "jw_map_report.json"), "w"), indent=1)
        print(json.dumps(r["total"]))
        for g in ("hall", "yard", "lofts", "machines", "lights", "dressing"):
            print(g, r[g])
        for n, t in r["heaviest"][:18]:
            print("  ", t, n)
        sc, cam = k.still_setup(1536, 1024, 50)
        interior_light(sc)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(k.HERE, "jw_map.blend"), compress=True)
    else:
        W, H = (int(v) for v in args[2].split("x")) if len(args) > 2 else (1536, 1024)
        shoot(args[1].split(","), W, H)
