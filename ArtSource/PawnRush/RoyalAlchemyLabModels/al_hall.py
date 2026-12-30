"""Royal alchemy lab (R1122), the hall's wall ring, 2026-12-28. Blender only, not in Unity yet.

    blender -b --factory-startup --python al_hall.py -- check|entry|exit|far

The confirmed bay (al_test_pieces.wall: "이 모양으로 확정") set round the hall in the concept's proportions (user 12-28: "꼭 블록아웃 치수로 안해도 돼"): 20 bays,
14 m storeys, wide deep niches, thick piers, high door arches. Kept from the builder, so that the way stays open: the doors' floors
(0 and 17.6), their 13 m width, the floor at -9 and the ceiling at 34 that the rods hang from.
Blender x = Unity x, y = Unity z, z = up; the origin is the hall's middle (Unity 0, 0, 40).
"""
import math, os, sys
import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import al_test_pieces as T        # noqa: E402
import al_ao                      # noqa: E402

FACE, BAYS = 40.5, 20                                             # the wall's face stands .5 m behind the collider's, so the piers come out little
STEP = 2 * math.pi / BAYS
BAY = FACE * STEP
STONE = "AL_WallOuter"
CELLAR, CEILING, ENTRY, EXIT = -9.0, 34.0, 0.0, 17.6
TALL = 14.0
PIER_W, PIER_D, NICHE_W, SILL, SPRING, DEEP, RING = 2.3, 1.15, 7.2, 2.6, 7.7, 2.5, .80
BASE, BAND = .5, (.95, .08)                                        # a storey line: the foot course over it, the band under it (from the storey's top)
FOOT = -7.4                                                       # the skirting's top
TIERS = (EXIT - 2 * TALL, EXIT - TALL, EXIT)                      # -10.4 (its foot is under the floor), 3.6, 17.6
TOP = EXIT + TALL                                                 # 31.6: above it the frieze under the ceiling
DOOR, SPRUNG, DRING = 7.0, 3.5, .95                               # a half circle on 3.5 m jambs: over the builder's 13 x 6 m opening
CROWN = SPRUNG + DOOR
ORDERS = ((0.0, -.45, .9), (.6, -.2, 1.8), (1.2, -.2, 2.7))       # the door's three steps: (wider by, back, front)
OUT = os.path.join(HERE, "stills", "hall")


def hall(p, n):
    a = p[0] / FACE
    c, s, r = math.cos(a), math.sin(a), FACE - p[1]
    return np.array((r * s, r * c, p[2])), np.array((n[0] * c - n[1] * s, -n[0] * s - n[1] * c, n[2]))


def flat(p, n):
    """A door's frame stands in one plane, not along the hall's curve: its two sides stay true."""
    return np.array((p[0], FACE - p[1], p[2])), np.array((n[0], -n[1], n[2]))


def new(lo):
    m = T.Mesh(hall)
    m.lo, m.seams = lo, (.035, 0)
    return m


def face(m, rng, x0, x1, z0, z1, off, y0=0.0, hole=None):
    """The tile's own stones over x0..x1, z0..z1. hole = (half width, foot, top(x)): left open; its edge hides under blocks."""
    def quad(xa, xb, lo, hi, y):
        if max(hi[0] - lo[0], hi[1] - lo[1]) > 1e-3:
            q = [(xa, y, lo[0]), (xb, y, lo[1]), (xb, y, max(hi[1], lo[1])), (xa, y, max(hi[0], lo[0]))]
            m.poly(q, [(0, 1, 0)] * 4, [(p[0] + off[0], p[2] + off[1]) for p in q], STONE)

    def cut(a, b, c, d, y, n):
        h, foot, top = hole
        cuts = sorted({a, b, *[x for x in np.linspace(-h, h, n) if a < x < b]})
        for xa, xb in zip(cuts[:-1], cuts[1:]):
            if abs(xa + xb) / 2 > h:
                quad(xa, xb, (c, c), (d, d), y)
            else:
                ta, tb = top(xa), top(xb)
                if c < foot:
                    quad(xa, xb, (c, c), (min(d, foot),) * 2, y)
                quad(xa, xb, (max(c, ta), max(c, tb)), (max(d, ta), max(d, tb)) if d > min(ta, tb) else (c, c), y)
    if m.lo:
        xs = np.linspace(x0, x1, max(2, int(math.ceil((x1 - x0) / 2.6)) + 1))
        for a, b in zip(xs[:-1], xs[1:]):
            if hole and b > -hole[0] and a < hole[0]:
                cut(a, b, z0, z1, y0, 9)
            else:
                quad(a, b, (z0, z0), (z1, z1), y0)
        return
    for a, b, c, d in T.laid(STONE, x0, x1, z0, z1, off):
        y = y0 + rng.uniform(-.008, .008)
        if hole and b > -hole[0] and a < hole[0] and d > hole[1] and c < hole[2](0):
            cut(a, b, c, d, y, 25)
        else:
            m.box(((a + b) / 2, y - .1, (c + d) / 2), ((b - a) / 2, .1, (d - c) / 2), STONE, ch=.024,
                  uv=((a + b) / 2 + off[0], (c + d) / 2 + off[1]), skip=("y-",), front=True)
    xs = np.linspace(x0, x1, max(2, int((x1 - x0) / .5)))         # a backing, so that no joint shows daylight
    for a, b in zip(xs[:-1], xs[1:]):
        def plate(lo, hi):
            m.poly([(a, y0 - .05, lo), (b, y0 - .05, lo), (b, y0 - .05, hi), (a, y0 - .05, hi)], [(0, 1, 0)] * 4, [(1, 1), (1.05, 1), (1.05, 1.05), (1, 1.05)], STONE)
        if hole and b > -hole[0] and a < hole[0]:
            if hole[1] > z0:
                plate(z0, hole[1])
            plate(min(z1, hole[2](0)), z1)
        else:
            plate(z0, z1)


def run(m, rng, x0, x1, za, zb, y0, y1, n, ch, skip=("y-",), sub=4):
    w = (x1 - x0) / n
    for i in range(n):
        m.box((x0 + w * (i + .5), (y0 + y1) / 2, (za + zb) / 2), (w / 2, (y1 - y0) / 2, (zb - za) / 2), STONE, rng, ch, skip=skip, sub=sub)


def arch(m, rng, rm, thick, zc, half, count, yc, d, sub):
    """Bent arch stones: middle radius rm about (0, zc), over -half..half (rad), depth d about yc."""
    for i in range(count):
        t = half * (2 * (i + .5) / count - 1)

        def bend(p, t=t):
            a = t + p[0] / rm
            q = rm + p[2]
            return np.array((q * math.sin(a), yc + p[1], zc + q * math.cos(a))), a
        m.box((0, 0, 0), (rm * half / count, d, thick / 2), STONE, rng, (.028, .08, .08), sub=sub, warp=bend)


def feet(m, rng, x, tall=TALL, cope=True, cols=1):
    run(m, rng, -x, x, -.10, BASE, -.2, .32, 6 * cols, (.03, .07, .07))
    if cope:
        run(m, rng, -x, x, tall - .95, tall - .08, -.9, .62, 3 * cols, (.03, .11, .11), skip=(), sub=6)


def bay(lo, seed, niche, deep=DEEP, out=.45):
    """One bay between two piers, z 0..14."""
    m, rng, off = new(lo), np.random.default_rng(seed), (4.8 + 3.1 * seed, 2.4 * seed)
    hw, ring, sill, spring = NICHE_W / 2, RING, SILL, SPRING
    x1 = BAY / 2 - PIER_W / 2 + .1
    hc = hw + .2
    hole = (hc, sill - .1, lambda x: spring + math.sqrt(max(0.0, hc * hc - x * x))) if niche else None
    face(m, rng, -x1, x1, BASE - .05, TALL - .85, off, hole=hole)
    feet(m, rng, BAY / 2 - .3)
    if niche:
        face(m, rng, -hw - .3, hw + .3, sill - .1, spring + hw + .3, (2.1 + seed, 3.3), -deep)
        top_j, dj, yj = spring - .40, (deep + out) / 2, out - (deep + out) / 2
        for sg in (-1, 1):
            for i in range(2):
                hh = (top_j - sill) / 2
                m.box((sg * (hw + ring / 2), yj, sill + hh * (i + .5)), (ring / 2, dj, hh / 2), STONE, rng, (.07, .07, .022))
            m.box((sg * (hw + ring / 2 - .02), yj + .06, spring - .20), (ring / 2 + .11, dj + .06, .20), STONE, rng, .07)
        arch(m, rng, hw + ring / 2, ring, spring, math.pi / 2, 9, yj, dj, 5)
        sw = hw + ring + .32
        run(m, rng, -sw + .75, sw - .75, sill - .42, sill, -deep, out + .26, 3, (.025, .09, .09), skip=())
        for sg in (-1, 1):
            m.box((sg * (sw - .37), out + .3 - (deep + out + .3) / 2, sill - .2), (.38, (deep + out + .3) / 2, .25), STONE, rng, .08)
    return m


def pier(lo, head=True):
    """The pier between two bays, z 0..14: one base, a shaft with one band, one head. The base and the head keep the heights of the
    wall's foot course and band (the user: "이런 부분도 깔끔하게 다듬어줘"). head=False: the exit's ledge lies on it instead."""
    m, rng = new(lo), np.random.default_rng(3)
    w, d = PIER_W / 2, PIER_D

    def block(za, zb, gx, gy, ch, back=.2, skip=("y-",)):
        m.box((0, (d + gy - back) / 2, (za + zb) / 2), (w + gx, (d + gy + back) / 2, (zb - za) / 2), STONE, rng, ch, skip=skip)
    lower, upper = TALL - BAND[0], TALL - BAND[1]
    block(-.10, BASE, .16, .16, .07)
    for za, zb in ((BASE, 6.3), (6.9, lower)):
        for i in range(3):
            block(za + (zb - za) * i / 3, za + (zb - za) * (i + 1) / 3, 0, 0, (.085, .085, .020))
    block(6.3, 6.9, .12, .12, .09)
    if head:
        block(lower, upper, .28, .28, .12, .9, ())
    if not lo:                                                    # a core behind the hairline joints
        m.box((0, d / 2 - .15, TALL / 2), (w - .06, d / 2 + .09, TALL / 2 - .3), STONE, rng, .01, skip=("y-", "z+", "z-"))
    return m


def plinth(lo, pier=True):
    """The skirting on the hall's floor, -9..-7.4, one bay with its pier's foot (at the bay's left end)."""
    m, rng = new(lo), np.random.default_rng(7)
    mid = CELLAR + .85
    run(m, rng, -BAY / 2, BAY / 2, CELLAR - .1, mid, -.2, .62, 6, (.03, .09, .09))
    run(m, rng, -BAY / 2, BAY / 2, mid, FOOT, -.2, .40, 6, (.03, .12, .12))
    if pier:
        m.box((-BAY / 2, .60, (CELLAR - .1 + FOOT) / 2 + .1), (PIER_W / 2 + .42, .95, (FOOT - CELLAR + .1) / 2 + .1), STONE, rng, .12, skip=("y-", "z-"))
    return m


def bracket(m, rng, x, w, z0, z1, out):
    """One stone bracket: a square head, then a hollow curve back to the wall."""
    head, n = z1 - (z1 - z0) * .34, 3 if m.lo else 8
    line = [(out, z1), (out, head)] + [(.12 + (out - .14) * (1 - math.sin(t)), z0 + (head - z0) * (math.cos(t))) for t in np.linspace(0, math.pi / 2, n)]
    line = [q for i, q in enumerate(line) if i == 0 or math.dist(q, line[i - 1]) > .005] + [(-.1, z0)]
    cells = sorted(T.CELLS[STONE], key=lambda c: -c[2] * c[3])[:4]
    c = cells[int(rng.integers(len(cells)))]
    long = sum(math.dist(a, b) for a, b in zip(line[:-1], line[1:]))
    fit = min(1.0, (c[2] - .06) / long, (c[3] - .06) / (2 * w))
    tex = lambda along, across: (c[0] + .03 + fit * along, c[1] + .03 + fit * across)
    s = 0.0
    for (ya, za), (yb, zb) in zip(line[:-1], line[1:]):
        d = math.dist((ya, za), (yb, zb))
        nr = np.array((0, za - zb, yb - ya)) / d
        m.poly([(x - w, ya, za), (x + w, ya, za), (x + w, yb, zb), (x - w, yb, zb)], [nr] * 4, [tex(s, 0), tex(s, 2 * w), tex(s + d, 2 * w), tex(s + d, 0)], STONE)
        s += d
        if za - zb > .002:
            for sg in (-1, 1):
                q = [(-.1, za), (ya, za), (yb, zb), (-.1, zb)]
                m.poly([(x + sg * w, *e) for e in q], [(sg, 0, 0)] * 4, [tex(z1 - e[1], min(2 * w, max(0.0, e[0] + .1))) for e in q], STONE)


def frieze(lo, pier=True):
    """Over the last storey, 31.6..34: a plain band, and one bracket every sixth of a bay under a cornice. The band's joints fall
    behind the brackets, the cornice's half-way between them. pier: the block that carries the pier up (at the bay's left end)."""
    m, rng = new(lo), np.random.default_rng(9)
    pitch = BAY / 6
    run(m, rng, -BAY / 2, BAY / 2, TOP - .15, CEILING - .70, -.2, .10, 6, .024)
    run(m, rng, -(BAY + pitch) / 2, (BAY - pitch) / 2, CEILING - .76, CEILING + .1, -.2, 1.25, 6, (.024, .11, .11))
    for i in range(6):
        x = -BAY / 2 + pitch * i
        if i == 0 and pier:
            m.box((x, .38, (TOP - .15 + CEILING - .74) / 2), (PIER_W / 2, .58, (CEILING - .74 - TOP + .15) / 2), STONE, rng, (.08, .08, .02), skip=("y-", "z+"))
        else:
            bracket(m, rng, x, .42, CEILING - 2.2, CEILING - .74, 1.0)
    return m


def coping(lo):
    """The ring's open top (12-29, the user: "지붕 없애주고"; concept C): cap stones from the cornice's edge over to the shell, and a higher
    one on each pier. All of them are whole blocks let 15 cm into the cornice, behind its rounded edge (12-30, the user: "밑에서 봤을 때 벽
    위에 구조가 없어보여": they had no underside and hung over the edge, so that from the floor the sky showed through them)."""
    m, rng = new(lo), np.random.default_rng(15)
    n, w = 5, (BAY - 2.6) / 5
    for i in range(n):
        m.box((-BAY / 2 + 1.3 + w * (i + .5), -1.44, CEILING + .355 + rng.uniform(-.015, .015)), (w / 2, 2.49, .405), STONE, rng, (.05, .07, .07), sub=2)
    m.box((-BAY / 2, -1.475, CEILING + .555), (1.3, 2.605, .605), STONE, rng, (.09, .09, .09), sub=2)
    m.box((-BAY / 2, -1.475, CEILING + 1.24), (1.02, 2.3, .14), STONE, rng, (.06, .06, .06), sub=2)
    return m


def door(lo, floor, z0, z1):
    """A pair of bays with a door through them: three half-round orders, each wider and further out into the hall, on one ledge.
    All the orders share their joints (the user: "아치 문이 좀 더 깊숙했으면 좋겠어", then "이런 구조를 깔끔하게 다듬어줘")."""
    m, rng = new(lo), np.random.default_rng(21)
    x1 = BAY - PIER_W / 2 + .1
    spring, foot = floor + SPRUNG, floor - 1.0                    # the plates in front and behind are 1 m thick
    hc, wide = DOOR + .3, DOOR + ORDERS[2][0] + DRING
    open_ = z0 >= floor - .2
    face(m, rng, -x1, x1, z0, z1 - .85, (4.8, 1.2), hole=(hc, foot, lambda x: spring + math.sqrt(max(0.0, hc * hc - x * x))))
    run(m, rng, -BAY + .3, BAY - .3, z1 - .95, z1 - .08, -.6, .62, 6, (.03, .11, .11), skip=(), sub=6)
    if open_:
        for sg in (-1, 1):
            a, b = sorted((sg * wide, sg * (BAY - .3)))
            run(m, rng, a, b, z0 - .10, z0 + BASE, -.2, .32, 2, (.03, .07, .07))
    else:                                                         # the pier over the door stands on a bracket of its own
        m.box((0, (PIER_D + .28 - .2) / 2, z1 - sum(BAND) / 2), (PIER_W / 2 + .28, (PIER_D + .48) / 2, (BAND[0] - BAND[1]) / 2), STONE, rng, .12, skip=("y-",))
        bracket(m, rng, 0, PIER_W / 2, z1 - 2.4, z1 - .92, PIER_D)
    m.place = flat
    for wider, back, front in ORDERS:
        yc, d, x = (back + front) / 2, (front - back) / 2, DOOR + wider + DRING / 2
        base, cap = floor - .08, spring - .42
        for sg in (-1, 1):
            for i in range(2):
                za, zb = base + (cap - base) * i / 2, base + (cap - base) * (i + 1) / 2
                m.box((sg * x, yc, (za + zb) / 2), (DRING / 2, d, (zb - za) / 2), STONE, rng, (.07, .07, .022), skip=("y-",))
            m.box((sg * x, yc + .05, spring - .21), (DRING / 2 + .08, d + .05, .21), STONE, rng, .06, skip=("y-",))
        arch(m, rng, DOOR + wider + DRING / 2, DRING, spring, math.pi / 2, 13, yc, d, 5)
    reach = ORDERS[2][2]
    run(m, rng, -wide - .35, wide + .35, foot, floor - .06, -.95, reach + .3, 7, (.024, .10, .10), skip=("y-",), sub=1)
    run(m, rng, -wide - .12, wide + .12, foot - .42, foot + .02, -.2, reach + .02, 7, (.024, .10, .10), skip=("y-",), sub=1)
    if not open_:                                                 # the entry's ledge rests on two plain piers from the hall's floor
        for sg in (-1, 1):
            x, h, top = sg * (DOOR + wide) / 2, (wide - DOOR) / 2, foot - .4
            for i in range(4):
                za, zb = CELLAR + (top - CELLAR) * i / 4, CELLAR + (top - CELLAR) * (i + 1) / 4
                m.box((x, reach / 2 - .2, (za + zb) / 2), (h - .1, reach / 2, (zb - za) / 2), STONE, rng, (.08, .08, .022), skip=("y-",))
            m.box((x, reach / 2 - .1, CELLAR + .7), (h + .2, reach / 2 + .2, .8), STONE, rng, .12, skip=("y-", "z-"))
    return m


def shell(lo=True):
    """The outside: plain, so that nothing sees into the ring from behind. Cut flat where the neighbours stand (Unity z -1 and 81)."""
    m = T.Mesh()
    n, r = 96, 43.7
    pts = [(r * math.sin(2 * math.pi * (i + .5) / n), min(41.0, max(-41.0, r * math.cos(2 * math.pi * (i + .5) / n)))) for i in range(n)]
    u = 0.0
    for a, b in zip(pts, pts[1:] + pts[:1]):
        w = math.dist(a, b)
        nr = np.array((-(b[1] - a[1]), b[0] - a[0], 0)) / w
        nr = nr if nr[0] * a[0] + nr[1] * a[1] > 0 else -nr
        spans = [(CELLAR, CEILING)]
        if abs(a[0] + b[0]) / 2 < DOOR + DRING:
            f = ENTRY if a[1] < 0 else EXIT
            spans = [(CELLAR, f - 1.0), (f + CROWN + .4, CEILING)]
        for z0, z1 in spans:
            m.poly([(*a, z0), (*b, z0), (*b, z1), (*a, z1)], [nr] * 4, [(u, z0), (u + w, z0), (u + w, z1), (u, z1)], STONE)
        u += w
    return m


def ring(lo=False):
    """Every module once as a mesh, set round the hall as linked copies. Returns {module: (triangles, copies)}. The crevices'
    shade (al_ao.py) is taken where the module stands farthest from the two doors, on the middle storey (the lowest piers' feet are sunk
    in the plinth), with every other one in its place."""
    sc = bpy.context.scene
    made, at = {}, {}

    def put(key, make, angle, z=0.0):
        if key not in made:
            made[key], at[key] = make(), []
        at[key].append((np.array((0, 0, z)), 1.0, -angle))
    for i in range(BAYS):
        a, at_pier = STEP * (i + .5), STEP * i                    # angle 0 = north (the exit), pi = south (the entry)
        north, south = i in (0, BAYS - 1), i in (BAYS // 2 - 1, BAYS // 2)
        v = i % 2
        at_door = i == BAYS // 2
        put("PlinthDoor" if at_door else "Plinth", lambda: plinth(lo, not at_door), a)
        put("Frieze" if i else "FriezeDoor", lambda: frieze(lo, i > 0), a)
        put("Coping", lambda: coping(lo), a)
        for t, z in enumerate(TIERS):
            if not (north and t == 2) and not (south and t < 2):
                kind = "Plain" if t == 0 else "Niche"
                shallow = (north and t == 1) or (south and t == 2)     # the neighbours stand right behind: a blind arch
                if shallow:
                    put("Blind", lambda: bay(lo, 2, True, .45, .95), a, z)
                else:
                    put(kind + "AB"[v], lambda: bay(lo, v, t > 0), a, z)
            if not (i == 0 and t == 2) and not (i == BAYS // 2 and t < 2):
                under = i == 0 and t == 1
                put("PierDoor" if under else "Pier", lambda: pier(lo, not under), at_pier, z)
    put("DoorExit", lambda: door(lo, EXIT, TIERS[2], TOP), 0.0)
    put("DoorEntry", lambda: door(lo, ENTRY, TIERS[0], TIERS[2]), math.pi)
    put("Shell", shell, 0.0)
    first = {k: max(range(len(q)), key=lambda i: (round(abs(math.sin(q[i][2])), 3), -abs(q[i][0][2] - TIERS[1]))) for k, q in at.items()}
    inner = [k for k in made if k != "Shell"]
    al_ao.bake([(made[k], *at[k][first[k]]) for k in inner], "al_hall_" + ("far" if lo else "near"), lo,
               [(made[k], *q) for k in inner for i, q in enumerate(at[k]) if i != first[k]], 1.0, .36)
    count = {}
    for key, m in made.items():
        ob = m.object("AL_Hall_" + key + ("_LOD1" if lo else ""))
        for i, (loc, _, turn) in enumerate(at[key]):
            if i:
                ob = bpy.data.objects.new(ob.name, ob.data)
                sc.collection.objects.link(ob)
            ob.location, ob.rotation_euler = loc, (0, 0, turn)
        count[key] = (len(ob.data.loop_triangles), len(at[key]))
    return count


# ------------------------------------------------------------------ checks and stills

def check(which):
    from mathutils import Vector
    for lo in [q for q in (False, True) if which in ("check", "far_check" if q else "near_check")]:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        T.A.rk.LIB = T.A.LIB
        c = ring(lo)
        print("AL_HALL", "far" if lo else "near", "drawn", sum(a * b for a, b in c.values()), "unique", sum(a for a, _ in c.values()), c)
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get()
        rng, holes, back = np.random.default_rng(1), [], 0
        for eye in ((0, -36, 2), (0, 10, 19.5), (-22, 10, 6.5), (22, -4, 15), (0, 0, -7), (0, 36, 19.5)):
            for _ in range(5000):
                th, h = rng.uniform(0, 2 * math.pi), rng.uniform(CELLAR + .05, CEILING - .05)
                goal = Vector((40.4 * math.sin(th), 40.4 * math.cos(th), h))
                d = (goal - Vector(eye)).normalized()
                hit, p, n, *_ = bpy.context.scene.ray_cast(dg, eye, d)
                f = EXIT if goal.y > 0 else ENTRY
                at_door = abs(goal.x) < DOOR + 1.6 and f - 1.6 < h < f + CROWN + 1.5
                if not at_door and (not hit or n.dot(d) > 0 or p.xy.length > 43.6):
                    holes.append(tuple(round(v, 2) for v in goal))
        print("AL_HALL holes", len(holes), "of 30000", holes[:8])
        inward, blocked = 99.0, []
        for ob in bpy.context.scene.objects:
            for v in ob.data.vertices:
                w = ob.matrix_world @ v.co
                f = EXIT if w.y > 0 else ENTRY
                if CELLAR < w.z:
                    inward = min(inward, w.xy.length)
                if abs(w.x) < 6.5 and f + .01 < w.z < f + 6 and abs(w.y) > 37:
                    blocked.append((ob.name, tuple(round(q, 2) for q in w)))
        print("AL_HALL nearest to the middle", round(inward, 2), "in the doors' clear space", len(blocked), blocked[:4])


def shoot(what):
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    T.A.rk.LIB = T.A.LIB
    ring(what == "far")
    sc, cam = T.A.jw._studio(T.k, 1400, 900)
    T.mood(sc)
    for o in [o for o in sc.objects if o.type == "LIGHT"]:
        bpy.data.objects.remove(o)
    V = T.k.Vector
    # the four zones by light alone, down along the wall: gold north, red east, lead south, silver west (degrees from north)
    zones = [(0, (1.0, .68, .30), 5200), (45, (1.0, .60, .34), 3600), (90, (1.0, .36, .24), 3800), (135, (.72, .55, .75), 2600),
             (180, (.50, .56, .85), 2600), (225, (.62, .70, .95), 2800), (270, (.80, .88, 1.0), 4000), (315, (.98, .82, .60), 3800)]
    for deg, colour, watts in zones:
        a = math.radians(deg)
        for rad, h, foot, k in ((31, 31, 2, 1.0), (14, 4, 12, .55)):   # from above, and a weak one from the hall's middle, off to the side
            l = bpy.data.lights.new("zone", "AREA")
            l.color, l.energy, l.size, l.spread = colour, watts * k, 5, math.radians(140)
            o = bpy.data.objects.new("zone", l)
            sc.collection.objects.link(o)
            b = a + (.30 if h < 10 else 0)
            at, to = V((rad * math.sin(b), rad * math.cos(b), h)), V((41 * math.sin(a), 41 * math.cos(a), foot))
            o.location = at
            o.rotation_euler = (to - at).to_track_quat("-Z", "Y").to_euler()
    lid = bpy.data.materials.new("lid")
    lid.diffuse_color = (.02, .02, .025, 1)
    lid.use_nodes = True
    n = next(n for n in lid.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    n.inputs["Base Color"].default_value, n.inputs["Roughness"].default_value = (.02, .02, .025, 1), 1.0
    for z, name in ((CELLAR, "AL_Slag"), (CEILING, STONE)):       # stand-ins, not models: the floor and the lid
        bpy.ops.mesh.primitive_plane_add(size=86, location=(0, 0, z))
        ob = bpy.context.object
        for d in ob.data.uv_layers[0].data:
            d.uv = d.uv * 86
        ob.data.materials.append(lid if z == CEILING else bpy.data.materials.get(name) or T.A.rk._material(bpy, name, T.INFO[name]))
    eye, to = {"door": ((9, 12, 20), (0.5, 40, 22)), "entry": ((0, -37, 2.4), (0, 40, 13)), "far": ((0, -37, 2.4), (0, 40, 13)), "exit": ((6, 2, 23), (-15, 40, 16)), "joint": ((-13, 19, 20), (-24.5, 33, 17.6)), "trim": ((5, 18, 26.5), (-7, 40, 31.6)), "south": ((7, -8, 2), (0, -40, 3.5))}[what]
    cam.data.lens = {"exit": 26, "trim": 34, "joint": 34}.get(what, 22)
    if what == "trim":                                            # under the cornice the zone lights do not reach
        l = bpy.data.lights.new("trim", "AREA")
        l.energy, l.size, l.color = 2600, 4, (1.0, .84, .62)
        o = bpy.data.objects.new("trim", l)
        sc.collection.objects.link(o)
        o.location = (-16, 24, 26)
        o.rotation_euler = (V((-4, 40, 32)) - V(o.location)).to_track_quat("-Z", "Y").to_euler()
    cam.location = eye
    cam.rotation_euler = (V(to) - V(eye)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, what + ".png")
    bpy.ops.render.render(write_still=True)
    if what == "entry":
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "al_hall.blend"), compress=True)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1]
    check(a) if a.endswith("check") else shoot(a)
