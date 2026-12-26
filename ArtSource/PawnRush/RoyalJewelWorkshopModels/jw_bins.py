"""What lies in the yard's bins (R1123, 2026-12-25; the user, over a picture of the bins full to the brim: "세공실 보석이 너무
빼곡하게 있어서 디자인이 안이뻐").

Before: one packed heap every 2.7 m, 150 of them. Now the bins are a jeweller's sorting tray: marble dividers with a gold cap
make bays, each bay one colour - a drift of that colour's jewel dust (JWX_01's pit), one big group of raw points standing off
its middle, two smaller, a few loose stones and a trail of chips running off to one side, the rest of the bay left empty.
On the bins' rim a low glass front in gold: the builder's block is 2.5 m high, and with the stones gone from the edge nothing
else would show that nobody can step in there (its top is that height).

Blender axes as in jw_map.py: x east, y north, z up, metres.
"""
import math, random
import bpy
import jw_a01 as w
import jw_kit as k
from jw_kit import move, rot, Matrix, Vector

FLOOR, RIM, RAIL = 1.08, 1.30, 2.46          # the dust at the edges, the bins' rim, the glass front's top
# bays: x0, x1, y0, y1, colour, where its big group stands (shares of the bay), the way its chips run (degrees)
BAYS = [
    (-22.5, -17.9, 10.5, 29.0, "raw_citrine", (.52, .72), 250),
    (-17.9, -6.1, 10.5, 14.0, "raw_aqua", (.70, .45), 190),
    (-17.9, -6.1, 21.0, 29.0, "raw_rose", (.34, .56), 340),
    (-6.1, 5.8, 10.5, 19.6, "raw_amethyst", (.62, .60), 215),
    (-6.1, 5.8, 19.6, 29.0, "raw_clear", (.40, .52), 330),
    (6.2, 18.0, .4, 10.0, "raw_rose", (.62, .52), 200),
    (18.0, 31.8, .4, 10.0, "raw_aqua", (.52, .58), 205),
    (6.2, 18.0, 10.0, 19.6, "raw_citrine", (.44, .56), 320),
    (18.0, 31.8, 10.0, 19.6, "raw_amethyst", (.58, .48), 165),
    (6.2, 18.0, 19.6, 29.0, "raw_aqua", (.58, .46), 150),
    (18.0, 31.8, 19.6, 33.6, "raw_rose", (.50, .56), 230),
]
# the dividers: from, to (the big grindstone lies over the middle of the first bin: none under it)
DIVIDERS = [((-17.9, 10.4), (-17.9, 29.1)), ((-6.1, 10.4), (-6.1, 29.1)), ((-6.1, 19.6), (6.0, 19.6)), ((6.0, 10.2), (6.0, 29.1)),
            ((18.0, .3), (18.0, 29.4)), ((6.0, 10.0), (32.0, 10.0)), ((6.0, 19.6), (32.0, 19.6))]
STONE = (-18.0, -6.0, 13.4, 21.6)                        # the big grindstone on its cradle
KEEP_OUT = [STONE, (-23, -21.6, 14.9, 17.1), (-23, -21.6, 20.4, 22.6), (-23, -21.6, 25.9, 28.1), (-3.3, -1.4, 10, 12), (6, 7.6, 0, 10)]
LEGS = [(15.0, 17.0), (20.5, 22.5), (26.0, 28.0)]        # the claw gantries' feet on the west rim (y)
# the dust's own colour is JW_GemDust's: multiplied by these (linear)
SAND = {"raw_rose": (1.0, .60, .68), "raw_amethyst": (.60, .42, .92), "raw_aqua": (.46, .86, .88), "raw_clear": (.72, .90, 1.0), "raw_citrine": (1.0, .74, .32)}
CUT = {"raw_rose": "rose", "raw_amethyst": "amethyst", "raw_aqua": "aqua", "raw_clear": "diamond", "raw_citrine": "diamond"}
PLAIN = (.84, .88, .90)


def smooth(a, b, v):
    t = max(0.0, min(1.0, (v - a) / (b - a)))
    return t * t * (3 - 2 * t)


def off(r, x, y):
    """How far (x, y) is out of the box r."""
    return math.hypot(max(r[0] - x, 0, x - r[1]), max(r[2] - y, 0, y - r[3]))


def inside(b, x, y):
    return min(x - b[0], b[1] - x, y - b[2], b[3] - y)


def bay_at(x, y):
    return min(BAYS, key=lambda b: off(b, x, y))


def crest(b):
    return b[0] + (b[1] - b[0]) * b[5][0], b[2] + (b[3] - b[2]) * b[5][1]


def ground(x, y):
    """The drifts: each bay's heaped round its big group and falling off long to the way its chips run, flat at its walls."""
    b = bay_at(x, y)
    cx, cy = crest(b)
    a = math.radians(b[6])
    dx, dy = x - cx, y - cy
    u, v = dx * math.cos(a) + dy * math.sin(a), -dx * math.sin(a) + dy * math.cos(a)
    rx, ry = (4.6 if u > 0 else 2.6), 2.5
    h = .82 * math.exp(-(u / rx) ** 2 - (v / ry) ** 2)
    h += .13 * (math.sin(u * 1.15 + 1.1 * math.sin(v * .5)) * .5 + .5) + .05 * math.sin(x * 1.9 + y * 1.3) * math.sin(y * 1.7 - x * .6)
    return FLOOR + max(0.0, h * smooth(0, 1.7, inside(b, x, y)) * smooth(0, 1.4, off(STONE, x, y)))


def sand(feet):
    """The dust as one mesh, its colour in its corners: a bay's own, strongest on the drift, pale at the walls, darker in the
    stones' lee (feet: (x, y, radius) of what stands in it)."""
    me = bpy.data.meshes.new("JW jewel sand")
    vs, fs = [], []
    for x0, x1, y0, y1 in ((-22.7, 6.0, 10.3, 29.2), (6.0, 32.0, .2, 29.5), (17.8, 32.0, 29.5, 33.7)):
        nx, ny = math.ceil((x1 - x0) / .62), math.ceil((y1 - y0) / .62)
        o = len(vs)
        for j in range(ny + 1):
            for i in range(nx + 1):
                x, y = x0 + (x1 - x0) * i / nx, y0 + (y1 - y0) * j / ny
                vs.append((x, y, ground(x, y)))
        for j in range(ny):
            for i in range(nx):
                a = o + j * (nx + 1) + i
                x, y = x0 + (x1 - x0) * (i + .5) / nx, y0 + (y1 - y0) * (j + .5) / ny
                if off((-16.6, -7.4, 14.6, 20.4), x, y) > 0:           # nothing under the big grindstone
                    fs.append((a, a + 1, a + nx + 2, a + nx + 1))
    me.from_pydata(vs, [], fs)
    uv = me.uv_layers.new(name="UVMap")
    col = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    tint = []
    for x, y, z in vs:
        b = bay_at(x, y)
        s = (.66 + .34 * smooth(FLOOR + .02, FLOOR + .50, z)) * (.62 + .38 * smooth(-.2, .9, inside(b, x, y)))
        lee = 1.0
        for fx, fy, r in feet:
            d = math.hypot(x - fx, y - fy)
            if d < r * 1.7:
                lee = min(lee, .60 + .40 * smooth(r * .55, r * 1.7, d))
        tint.append([(p + (q - p) * s) * lee for p, q in zip(PLAIN, SAND[b[4]])])
    for l in me.loops:
        v = vs[l.vertex_index]
        uv.data[l.index].uv = (v[0] * .60 + v[1] * .14, v[1] * .60 - v[0] * .14)      # larger than the pits' and turned: its repeat does not show in rows
        col.data[l.index].color = (*tint[l.vertex_index], 1)
    me.shade_smooth()
    me.materials.append(k.slot("sand"))
    return me


def group(b, h, rng, slot, big):
    """Raw points grown out of one foot, h high: one tall, its companions leaning out round three sides (the fourth, -x, left
    open), stubs and tumbled lumps at the foot, half sunk. big: also cut stones on the open side."""
    clear = "raw_clear" if slot != "raw_clear" else "raw_aqua"
    b.crystal((0, 0, -.25), (.10, .05, 1), h * .185, h + .25, slot, rng, 6, .27, .86)
    n = 6 if big else 4
    for i in range(n):
        a = math.radians(-105 + 210 * (i + rng.uniform(-.2, .2)) / (n - 1))
        L = h * (.74 if i % 2 else .52) * rng.uniform(.88, 1.1)
        q, lean = h * rng.uniform(.17, .23), rng.uniform(.30, .52)
        b.crystal((math.cos(a) * q, math.sin(a) * q, -.2), (math.cos(a) * lean, math.sin(a) * lean, 1), L * rng.uniform(.19, .23), L + .2,
                  clear if i == n - 2 else slot, rng, 6, rng.uniform(.26, .34), .86)
    for i in range(n):
        a = math.radians(-130 + 260 * (i + rng.uniform(-.3, .3)) / (n - 1))
        L, q = h * rng.uniform(.20, .32), h * rng.uniform(.36, .46)
        b.crystal((math.cos(a) * q, math.sin(a) * q, -.12), (math.cos(a) * .9, math.sin(a) * .9, 1), L * .27, L + .1, slot, rng, 6, .36, .9)
    for i in range(5 if big else 3):
        a, q, s = rng.uniform(0, 6.283), h * rng.uniform(.48, .72), h * rng.uniform(.09, .15)
        b.boulder((math.cos(a) * q, math.sin(a) * q, s * .2), (s * 1.4, s * 1.2, s), slot if i % 3 else clear, rng, 12)
    if big:
        for i in range(3):
            a, r = math.radians(150 + 32 * i), h * rng.uniform(.065, .085)
            b.gem((math.cos(a) * h * .55, math.sin(a) * h * .55, r * .35), r, CUT[slot], "round", 8, 1.0, (rng.uniform(-.5, .5), rng.uniform(-.5, .5), 1))


def loose(b, rng, slot):
    """Three stones lying by themselves, a point among them."""
    b.crystal((0, 0, .08), (.9, .35, .16), .15, .62, slot, rng, 6, .32, .92)
    b.boulder((.10, .46, .07), (.34, .28, .24), slot, rng, 14)
    b.gem((-.30, .22, .05), .13, CUT[slot], "round", 8, 1.0, (.3, -.4, 1))


def lay(put, mesh, part):
    """Everything in the bins. put, mesh, part: jw_map.py's own."""
    rng, feet, placed = random.Random(25), [], []

    def free(x, y, r, b):
        return (inside(b, x, y) > r * .75 + .15 and all(off(q, x, y) > r * .8 for q in KEEP_OUT)
                and all(math.hypot(x - px, y - py) > r + pr for px, py, pr in placed))

    def stand(name, me, x, y, r, turn, sc, foot):
        up = Vector((ground(x - .4, y) - ground(x + .4, y), ground(x, y - .4) - ground(x, y + .4), 1.6)).normalized()   # leaning a little with the drift
        tilt = Vector((0, 0, 1)).rotation_difference(up).to_matrix().to_4x4()
        put("gems", name, me, move(x, y, ground(x, y) - .03) @ tilt @ rot(turn) @ Matrix.Scale(sc, 4))
        placed.append((x, y, r))
        feet.append((x, y, foot))

    chips = part("bin chips")
    for i, b in enumerate(BAYS):
        c = b[4]
        narrow = min(b[1] - b[0], b[3] - b[2]) < 5
        cx, cy = crest(b)
        h = 1.75 if narrow else 2.6 * (1, .92, 1.05)[i % 3]
        # the open side of the group to the way its chips run
        stand("group %d" % i, mesh("gem group " + c, group, 2.0, random.Random(11 + len(c)), c, True), cx, cy, h * .62, b[6] + 180, h / 2.0, h * .55)
        for q in range(1 if b[3] - b[2] < 5 else 2 if narrow else 4):
            for _ in range(300):
                a = math.radians(b[6] + 180 + (75, -80, 150, -145)[q] + rng.uniform(-30, 30))
                d = h * (rng.uniform(1.05, 1.6) if q < 2 else rng.uniform(1.6, 2.4))
                x, y, s = cx + math.cos(a) * d, cy + math.sin(a) * d, rng.uniform(.95, 1.2) * (1.35, 1.0, .85, .6)[q]
                if free(x, y, s * .75, b):
                    stand("small group %d-%d" % (i, q), mesh("small gem group " + c, group, 1.15, random.Random(31 + len(c)), c, False), x, y, s * .75, rng.uniform(0, 360), s, s * .6)
                    break
        for q in range(4 if narrow else 7):
            for _ in range(200):
                a = math.radians(b[6] + rng.uniform(-70, 70))
                d = h * rng.uniform(.9, 2.7)
                x, y = cx + math.cos(a) * d, cy + math.sin(a) * d
                if free(x, y, .6, b):
                    stand("loose stones %d-%d" % (i, q), mesh("loose gems " + c, loose, random.Random(5), c), x, y, .6, rng.uniform(0, 360), rng.uniform(.8, 1.35), .3)
                    break
        for q in range(60 if narrow else 120):          # the chips: thick at the group's open side, thinning out along the way they run
            t = rng.random() ** 1.6
            d = h * (.50 + 2.2 * t)
            a = math.radians(b[6]) + rng.gauss(0, .30 + .15 * t)
            x, y = cx + math.cos(a) * d, cy + math.sin(a) * d
            if inside(b, x, y) < .35 or any(off(r, x, y) < .1 for r in KEEP_OUT):
                continue
            s = rng.uniform(.08, .30) * (1.15 - .5 * t)
            chips.boulder((x, y, ground(x, y) + s * .12), (s, s * .9, s * .7), c if q % 6 else "raw_clear", rng, 8)
    put("gems", "bin chips", chips.finish("JW bin chips"))
    put("gems", "jewel sand", sand(feet))
    # the dividers
    b = part("bin dividers")
    for n, (p, q) in enumerate(DIVIDERS):
        s, e = Vector((*p, 0)), Vector((*q, 0))
        L, z = (e - s).length, .004 * n                         # crossing caps a hair apart in height
        with b.at(k.along(s, e - s)):
            b.span((0, -.13, .9), (L, .13, 1.25 + z), "marble", .02)
            b.span((0, -.16, 1.24 + z), (L, .16, 1.31 + z), "gold", .02)
    # the marble skirting along the walls the bins stand against: with the heaps gone the piers' feet stood there alone
    for wall, x0, x1 in ((move(32, 137, 0) @ rot(-90), 137 - 33.6, 136.9), (rot(180), -31.88, -7.7)):
        with b.at(wall):
            w.plinth(b, x0, x1, .95, .92, .12)
    put("gems", "bin dividers", b.finish("JW bin dividers"))
    # the glass front on the rim, bay by bay as the bins' panels
    b = part("bin glass")
    for p, q in (((-23, 10), (6, 10)), ((17.5, 29.5), (-23, 29.5)), ((-23, 29.5), (-23, 10)), ((17.5, 34), (17.5, 29.5))):
        s, e = Vector((*p, 0)), Vector((*q, 0))
        L = (e - s).length
        n = max(1, round(L / 2.9))
        west = p[0] == q[0] == -23
        stop = [west and any(y0 < 29.5 - L * i / n and 29.5 - L * (i + 1) / n < y1 for y0, y1 in LEGS) for i in range(n)]
        with b.at(k.along(s, e - s)):
            for i in range(n + 1):
                if (i == 0 or stop[i - 1]) and (i == n or stop[i]):
                    continue
                x = min(max(L * i / n, .25), L - .25)
                b.span((x - .045, .205, RIM - .01), (x + .045, .295, RAIL + .02), "gold", .012)
                b.span((x - .08, .17, RIM - .01), (x + .08, .33, RIM + .06), "gold", .015)
                b.ball((x, .25, RAIL + .06), .07, "gold", 10)
            for i in range(n):
                if stop[i]:
                    continue
                x0, x1 = max(L * i / n, .25) + .045, min(L * (i + 1) / n, L - .25) - .045
                b.span((x0, .225, RAIL - .05), (x1, .275, RAIL), "gold", .012)
                b.span((x0, .23, RIM + .05), (x1, .27, RIM + .085), "gold", .01)
                b.span((x0, .243, RIM + .085), (x1, .257, RAIL - .05), "glass", 0)
    put("gems", "bin glass", b.finish("JW bin glass"))
