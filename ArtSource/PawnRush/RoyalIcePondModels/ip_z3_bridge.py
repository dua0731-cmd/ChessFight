"""The royal ice pond's glazed arch bridge (빙판 다리, R1120 step 6, zone 3, 2026-12-21): the stone bridge from the pavilion
(r 5, 3.0 m) over the crown (r 22, 5.2 m) down to the east bank's coping (r 43.5, 4.4 m) on the radius at 14 deg - its
paving, its kerb stones that are also the deck's fascia, both side walls in the map's stone courses with five arches
over the water, the voussoir rings and a little snow on the kerbs - from sheet IP_A03 (the arch bridge) and the exact
concept IPX_07 (glaze bridge).

    blender -b --factory-startup --python ip_z3_bridge.py [-- stills] [-- export]

Covers the builder's (RoyalIcePondBuilder.Bridge) "IP bridge deck" (three slopes; their colliders stay) and the four
"IP bridge pier" pictures. Not here: the glaze patches (GlazeBridge switches them), the carts and their rails (the next
piece: they run beside the deck, r 14 .. 22).

Numbers (RoyalIcePondTimes): BridgeA 14, BridgeW 4, the deck's line (5, 3.0) (14, 3.8) (22, 5.2) (43.5, 4.4), 0.6 thick;
piers at r 9 18 27 36 (1.2 m along it); the water -0.3. The bank end lies on Z1's coping (4.4, r 42.62 .. 43.28) and
its wall face (r 42.65): the last arch springs from that face.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ip_kit as k   # noqa: E402
import ip_walls as w   # noqa: E402
import ip_parts as p   # noqa: E402
import ip_z3_kit as z   # noqa: E402
import bpy, bmesh   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

COL = "ip z3 bridge"
p.DEFAULT = COL
OUT = os.path.join(HERE, "stills", "z3", "bridge")
BLEND = os.path.join(HERE, "ip_z3_bridge.blend")
BANK_FBX = os.path.join(HERE, "..", "..", "..", "Assets", "Resources", "RoyalIcePond", "Models", "Bank", "ip_bank.fbx")

A = 14.0
HALF = 2.0                     # BridgeW / 2: the side walls' faces
KERB = .38                     # the kerb stones' width on the deck
DEEP = .62                     # the fascia under the deck's top
PROFILE = [(5.0, 3.0), (14.0, 3.8), (22.0, 5.2), (43.5, 4.4)]
WATER = -.3
SPRING = .12                   # the arches spring just over the water
RING = .45                     # the voussoirs' depth
PIERS = (9.0, 18.0, 27.0, 36.0)
BANK_FACE = 42.65
G = w.JOINT * .5

_t = math.radians(A)
DV = Vector((math.cos(_t), math.sin(_t), 0.0))
TV = Vector((-math.sin(_t), math.cos(_t), 0.0))
ZV = Vector((0.0, 0.0, 1.0))
O = Vector((0.0, 64.0, 0.0))


def pt(r, s=0.0, zz=0.0):
    return O + DV * r + TV * s + ZV * zz


def frame(c0, c1, c2, origin):
    m = Matrix.Identity(4)
    m.col[0][:3] = c0
    m.col[1][:3] = c1
    m.col[2][:3] = c2
    m.col[3][:3] = origin
    return m


BASE = frame(DV, TV, ZV, O)    # local (r along the bridge, across, height)


def top(r):
    for (r0, y0), (r1, y1) in zip(PROFILE, PROFILE[1:]):
        if r <= r1:
            return y0 + (y1 - y0) * max(0.0, (r - r0)) / (r1 - r0)
    return PROFILE[-1][1]


def under(r):
    return top(r) - DEEP


# ------------------------------------------------------------------ a stone of any outline

def prism(st, m, pts, y0, y1, rng, faces=(True, True)):
    """A stone in frame m whose outline pts [(x, z)] (counter-clockwise seen from -y) is pushed from y0 to y1; its two
    big faces (front -y, back +y) show one of the tile's stones, its sides a thin strip of it."""
    bm, uv = st.bm, st.uv
    u0, u1, v0, v1 = rng.choice(w.stone_windows())
    if rng.random() < .5:
        u0, u1 = u1, u0
    xs, zs = [q[0] for q in pts], [q[1] for q in pts]
    x0, x1, z0, z1 = min(xs), max(xs), min(zs), max(zs)
    dx, dz = max(1e-4, x1 - x0), max(1e-4, z1 - z0)

    def win(x, zz):
        return (u0 + (u1 - u0) * (x - x0) / dx, v0 + (v1 - v0) * (zz - z0) / dz)

    cen = Vector(((x0 + x1) * .5, (y0 + y1) * .5, (z0 + z1) * .5))
    tilt = Matrix.Rotation(math.radians(rng.uniform(-.15, .15)), 3, "Z") @ Matrix.Rotation(math.radians(rng.uniform(-.15, .15)), 3, "X")
    push = rng.uniform(-.004, .004)

    def at(x, y, zz):
        return m @ (cen + tilt @ (Vector((x, y + push, zz)) - cen))

    front = [bm.verts.new(at(x, y0, zz)) for x, zz in pts]
    back = [bm.verts.new(at(x, y1, zz)) for x, zz in pts]
    n = len(pts)
    if faces[0]:
        f = bm.faces.new(front)
        f.material_index = w.STONE
        for lp, q in zip(f.loops, pts):
            lp[uv].uv = win(*q)
    if faces[1]:
        f = bm.faces.new(list(reversed(back)))
        f.material_index = w.STONE
        for lp, q in zip(f.loops, list(reversed(pts))):
            lp[uv].uv = win(*q)
    for i in range(n):                                      # the sides: the tile in metres, along the edge and the depth
        j = (i + 1) % n
        f = bm.faces.new((front[i], front[j], back[j], back[i]))
        f.material_index = w.STONE
        e = math.hypot(pts[j][0] - pts[i][0], pts[j][1] - pts[i][1])
        for lp, (a_, t) in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
            lp[uv].uv = (min(u0, u1) + a_ * e, v0 + t * (y1 - y0))


# ------------------------------------------------------------------ the arches

class Arch:
    """An arch from xl to xr (r along the bridge) springing at SPRING: a semicircle where the deck leaves room, else a
    segment as high as it can rise under the deck with the ring."""

    def __init__(self, xl, xr):
        self.xl, self.xr = xl, xr
        self.xm = (xl + xr) * .5
        half = (xr - xl) * .5
        room = under(self.xm) - RING - .12 - SPRING
        self.h = h = min(half, room)
        self.R = (half * half + h * h) / (2 * h)
        self.zc = SPRING + h - self.R
        self.a0 = math.atan2(SPRING - self.zc, half)              # the right spring
        self.a1 = math.pi - self.a0                               # the left spring
        self.Ro = self.R + RING
        # where the ring's outer circle comes down to the springing line
        self.rx = math.sqrt(max(0.0, self.Ro ** 2 - (SPRING - self.zc) ** 2))

    def ext(self, x):
        """The ring's outer edge over x (None outside it)."""
        d = abs(x - self.xm)
        if d > self.rx:
            return None
        return self.zc + math.sqrt(max(0.0, self.Ro ** 2 - d * d))

    def voussoirs(self, st, rng):
        arc = self.R * (self.a1 - self.a0)
        n = max(5, int(round(arc / .52)))
        if n % 2 == 0:
            n += 1
        gap = G / self.R
        for i in range(n):
            t0 = self.a0 + (self.a1 - self.a0) * i / n + gap
            t1 = self.a0 + (self.a1 - self.a0) * (i + 1) / n - gap
            ro = self.Ro + (.06 if i == n // 2 else 0.0)            # the key stands a little proud of the ring
            pts = [(self.xm + self.R * math.cos(t0), self.zc + self.R * math.sin(t0)),
                   (self.xm + ro * math.cos(t0), self.zc + ro * math.sin(t0)),
                   (self.xm + ro * math.cos(t1), self.zc + ro * math.sin(t1)),
                   (self.xm + self.R * math.cos(t1), self.zc + self.R * math.sin(t1))]
            if i == 0:                                              # the springers come down to the springing line
                pts = [(self.xm + self.R * math.cos(self.a0) - .0, SPRING + G)] + \
                      [(self.xm + self.rx - G, SPRING + G)] + \
                      [(self.xm + self.Ro * math.cos(a), self.zc + self.Ro * math.sin(a))
                       for a in _between(math.atan2(SPRING - self.zc, self.rx), t1, 4)] + \
                      [(self.xm + self.R * math.cos(t1), self.zc + self.R * math.sin(t1))]
                pts = _ccw(pts)
            elif i == n - 1:
                pts = [(self.xm + self.R * math.cos(t0), self.zc + self.R * math.sin(t0))] + \
                      [(self.xm + self.Ro * math.cos(a), self.zc + self.Ro * math.sin(a))
                       for a in _between(t0, math.pi - math.atan2(SPRING - self.zc, self.rx), 4)] + \
                      [(self.xm - self.rx + G, SPRING + G), (self.xm - self.R * math.cos(self.a0), SPRING + G)]
                pts = _ccw(pts)
            else:
                pts = _ccw(pts)
            prism(st, BASE, pts, -HALF - .04, HALF + .04, rng)


def _between(a, b, n):
    return [a + (b - a) * i / n for i in range(n + 1)]


def _ccw(pts):
    area = sum(x0 * z1 - x1 * z0 for (x0, z0), (x1, z1) in zip(pts, pts[1:] + pts[:1]))
    return pts if area > 0 else list(reversed(pts))


def arches():
    ends = [5.25] + [q for r in PIERS for q in (r - .66, r + .66)] + [BANK_FACE]
    return [Arch(ends[i], ends[i + 1]) for i in range(0, len(ends), 2)]


# ------------------------------------------------------------------ the side walls (spandrels and piers in one)

def bands():
    out = [(-1.0, -.38), (-.38, SPRING)]
    zz, i = SPRING, 0
    heights = (.66, .58, .72, .62, .54, .7, .6)
    while zz < 5.2:
        out.append((zz, zz + heights[i % len(heights)]))
        zz += heights[i % len(heights)]
        i += 1
    return out


def side_walls(arch_list, rng):
    st = w.Stones()
    x_lo, x_hi = 5.0, 43.5
    step = .1
    for s in (-1, 1):
        y0, y1 = (-HALF, -HALF + .45) if s < 0 else (HALF - .45, HALF)
        for bi, (za, zb) in enumerate(bands()):
            def lo_hi(x):
                hi = min(zb, under(x))
                lo = za
                for a in arch_list:
                    if a.xl - 1e-6 <= x <= a.xr + 1e-6 and za < SPRING - 1e-6:
                        return None                                  # the opening, under the springing line
                    e = a.ext(x)
                    if e is not None and za >= SPRING - 1e-6:
                        lo = max(lo, e)
                if x > BANK_FACE - .02 and za < 4.4:                 # Z1's bank wall and coping there
                    return None
                return (lo, hi) if hi - lo > .07 else None

            xs = [x_lo + step * i for i in range(int((x_hi - x_lo) / step) + 1)]
            runs, cur = [], []
            for x in xs:
                if lo_hi(x) is None:
                    if len(cur) > 1:
                        runs.append(cur)
                    cur = []
                else:
                    cur.append(x)
            if len(cur) > 1:
                runs.append(cur)
            for run in runs:
                a, b = run[0], run[-1]
                cuts = [a]
                x = a + rng.uniform(.3, 1.2) * (1 if bi % 2 else .6)
                while x < b - .45:
                    cuts.append(x)
                    x += rng.uniform(.85, 1.45)
                cuts.append(b)
                for c0, c1 in zip(cuts, cuts[1:]):
                    c0g, c1g = c0 + G, c1 - G
                    if c1g - c0g < .12:
                        continue
                    samples = _between(c0g, c1g, max(1, int((c1g - c0g) / .2)))
                    edge = [lo_hi(x) or lo_hi(min(max(x, a), b)) for x in samples]
                    if any(e is None for e in edge):
                        continue
                    bottom = [(x, e[0] + G) for x, e in zip(samples, edge)]
                    upper = [(x, e[1] - G) for x, e in zip(samples, edge)]
                    pts = _ccw(bottom + list(reversed(upper)))
                    prism(st, BASE, pts, y0, y1, rng)
    # the joint bed behind the stones (a lime face where their gaps open)
    for s in (-1, 1):
        y = (-HALF + .03) if s < 0 else (HALF - .03)
        bm, uv = st.bm, st.uv
        xs = _between(5.0, 43.5, 385)
        prev = None
        for x in xs:
            lo = -1.0
            for a in arch_list:
                if a.xl <= x <= a.xr:
                    lo = max(SPRING, (a.ext(x) or SPRING) - .2)
            hi = under(x) + .02
            cur = (x, lo, hi)
            if prev is not None and prev[2] > prev[1] and hi > lo and x <= BANK_FACE:
                vs = [bm.verts.new(BASE @ Vector((q[0], y, zz))) for q, zz in
                      ((prev, prev[1]), (cur, cur[1]), (cur, cur[2]), (prev, prev[2]))]
                f = bm.faces.new(vs if s > 0 else list(reversed(vs)))
                f.material_index = w.MORTAR
                for lp, v in zip(f.loops, vs):
                    lp[uv].uv = ((BASE.inverted() @ v.co).x, v.co.z)
            prev = cur
    return st


# ------------------------------------------------------------------ the deck: paving and kerbs

def deck(rng):
    st = w.Stones()
    for i, ((ra, ya), (rb, yb)) in enumerate(zip(PROFILE, PROFILE[1:])):
        L = math.hypot(rb - ra, yb - ya)
        al = (DV * (rb - ra) + ZV * (yb - ya)) / L
        nn = (DV * (-(yb - ya)) + ZV * (rb - ra)) / L
        f = frame(al, -nn, TV, pt(ra, 0.0, ya))
        x = 0.0
        row = 0
        while x < L - 1e-6:
            nx = x + rng.uniform(.55, .85)
            if L - nx < .45:
                nx = L
            inner = HALF - KERB
            k_ = 4 if row % 2 else 3
            cuts = [-inner + 2 * inner * (j + rng.uniform(.3, .7)) / k_ for j in range(k_ - 1)] if k_ > 1 else []
            cuts = sorted(cuts)
            edges = [-inner] + cuts + [inner]
            for c0, c1 in zip(edges, edges[1:]):
                st.block(f, x + (G if x > 0 else 0), nx - (G if nx < L else 0), c0 + G, c1 - G, 0.0, .24, rng, tilt=.12,
                         push=.003)
            x = nx
            row += 1
        for s in (-1, 1):                                   # the kerbs: their outer faces are the deck's fascia
            gm = frame(al, -TV * s, nn, pt(ra, s * HALF, ya))
            st.course_run(gm, 0.0, L, -DEEP, .01, rng, 1.1, 1.7, yf=-.03, yb=KERB, back=True)
    return st


def kerb_snow():
    """Short low snow lying on the kerbs away from the glaze (A03's snow-edged bridge)."""
    rng = random.Random(431)
    parts = []
    spots = [(6.0, 7.6), (9.4, 10.6), (24.0, 25.8), (28.5, 29.6), (33.0, 34.9), (38.0, 39.3), (41.0, 42.4)]
    for n, (r0, r1) in enumerate(spots):
        for s in (-1, 1):
            if rng.random() < .35:
                continue
            a, b = r0 + rng.uniform(-.3, .3), r1 + rng.uniform(-.3, .3)
            m = max(2, int((b - a) / .2) + 1)
            rs = _between(a, b, m - 1)
            cs = [pt(r, s * (HALF - KERB * .5), top(r) + .01) for r in rs]
            parts.append(p.snow_along("ip bridge kerb snow %d %d" % (n, s), cs, [ZV] * len(cs), TV, KERB - .06, .07,
                                      441 + n * 3 + s, droop=.03, over=.02, flush=True))
    return parts


def build():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    rng = random.Random(401)
    col = z.collection(COL)
    arch_list = arches()
    for a in arch_list:
        print("IP_ARCH", round(a.xl, 2), round(a.xr, 2), "rise", round(a.h, 2), "R", round(a.R, 2))
    walls = side_walls(arch_list, rng).obj("ip bridge side walls", col, bev=w.TBEV)
    ring = w.Stones()
    for a in arch_list:
        a.voussoirs(ring, rng)
    rings = ring.obj("ip bridge arches", col, bev=w.TBEV)
    paving = deck(rng).obj("ip bridge deck", col, bev=w.TBEV)
    return [paving, walls, rings] + kerb_snow()


# ------------------------------------------------------------------ stills and export

def context():
    c = z.collection("ip z3 context")
    if os.path.exists(BANK_FBX):
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=BANK_FBX, axis_forward="-Z", axis_up="Y")
        for o in set(bpy.data.objects) - before:
            for cc in list(o.users_collection):
                cc.objects.unlink(o)
            c.objects.link(o)
    p.box("ctx water", -60, 60, 10.0, 118.0, -2.0, WATER, slot="ice", bev=0, col=c)
    p.box("ctx pavilion", -5, 5, 59.0, 69.0, -1.0, 3.0, slot="stone", bev=0, col=c)


def stills():
    os.makedirs(os.path.join(OUT, "ref"), exist_ok=True)
    context()
    k.preview_materials()
    sc, cam = k.still_setup(1200, 700, 35)
    k.neutral_light(sc)
    a03 = k.sheet("A03")

    def P(r, deg, y):
        t = math.radians(deg)
        return (r * math.cos(t), 64.0 + r * math.sin(t), y)

    shots = [
        ("glaze_ipx07", P(9, 30, 8), P(22, 14, 4), 22, (k.exact("07"), None)),
        ("side_a03", tuple(pt(24, -34, 3.5)), tuple(pt(24, 0, 2.2)), 30, (a03, (15, 430, 360, 610))),
        ("arch_close", tuple(pt(12, -9, 1.2)), tuple(pt(13.5, 0, 1.6)), 30, (a03, (15, 430, 360, 610))),
        ("crown_deck", tuple(pt(26, 0, 6.9)), tuple(pt(14, 0, 4.0)), 26, None),
        ("bank_end", tuple(pt(34, 6, 6.5)), tuple(pt(42.5, 0, 4.2)), 26, None),
    ]
    for name, e, t_, lens, ref in shots:
        z.shoot(sc, cam, OUT, name, e, t_, lens, ref)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parts = build()
    print("IP_Z3_BRIDGE", len(parts), "objects", k.tris(parts), "tris")
    for o in parts[:3]:
        print("   ", o.name, k.tris([o]))
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    if "export" in args:
        print("IP_EXPORT", k.export(COL, "ip_z3_bridge", "Z3", lod=False))
    if "stills" in args:
        stills()


if __name__ == "__main__":
    main()
