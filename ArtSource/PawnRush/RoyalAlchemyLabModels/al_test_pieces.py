"""Royal alchemy lab (R1122), production step 5, 2026-12-28: the two test pieces the user asked for ("벽 한 조각, 길 한 조각만") -
one bay of the hall's wall (silver zone, niche, piers) and one length of the stem's walkway. Blender only, not in Unity.

    blender -b --factory-startup --python al_test_pieces.py -- wall|walk

Sizes are the builder's (RoyalAlchemyLabBuilder.cs): HallR 40, StemX +-3, StemThick .8. Stones are cut exactly where the baked
tile draws its joints (textures/library/al_cells.json), so a joint is never double; the blocks of piers, copings and arches take
their picture from inside ONE stone of the tile, so no stray joint runs over them.
"""
import json, math, os, sys
import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import al_textures as A          # noqa: E402
import pg_kit as k               # noqa: E402

CELLS = json.load(open(os.path.join(A.LIB, "al_cells.json")))
INFO = json.load(open(os.path.join(A.LIB, "al_textures.json"), encoding="utf-8"))
OUT = os.path.join(HERE, "stills", "t1")
R = 40.0


class Mesh:
    def __init__(self, place=None):
        self.v, self.n, self.f, self.uv, self.m = [], [], [], [], []
        self.lo = False                                           # the far model: plain blocks, no rounded edges
        self.mats, self.place = [], place or (lambda p, n: (p, n))

    def mat(self, name):
        if name not in self.mats:
            self.mats.append(name)
        return self.mats.index(name)

    def poly(self, pts, nrms, uvs, mat):
        i = len(self.v)
        for p, n in zip(pts, nrms):
            p, n = self.place(np.asarray(p, float), np.asarray(n, float))
            self.v.append(tuple(p))
            self.n.append(tuple(n / np.linalg.norm(n)))
        a, b, c = (np.array(self.v[i + j]) for j in range(3))
        order = list(range(i, i + len(pts)))
        if np.dot(np.cross(b - a, c - a), np.sum(self.n[i:], 0)) < 0:
            order, uvs = order[::-1], list(uvs)[::-1]
        self.f.append(order)
        self.uv += [tuple(u) for u in uvs]
        self.m.append(self.mat(mat))

    def box(self, centre, half, mat, rng=None, ch=.03, taper=1.0, turn=0.0, uv=None, skip=(), frame=None, front=False, sub=1, warp=None):
        """A chamfered block. centre / half in the piece's own axes (x along, y toward the viewer, z up); turn: about y (rad);
        taper: width at the top over the width at the bottom; uv: metres on the tile at the front face's centre (else the picture
        comes from inside one stone of the tile); skip: faces left out, of "x+ x- y+ y- z+ z-"; front: only the
        face toward the viewer and its chamfers (stones that lie side by side in a wall).
        ch: one chamfer, or one per axis; sub: lengths along x, so that the block bends
        with the hall; warp(p) -> (point, turn about y): bends it further (arch stones)."""
        h = np.array(half, float)
        ch = np.ones(3) * (0 if self.lo else ch)
        sub = min(sub, 2) if self.lo else sub
        ct, st = math.cos(turn), math.sin(turn)
        rot = np.array([[ct, 0, st], [0, 1, 0], [-st, 0, ct]])
        frame = frame if frame is not None else np.eye(3)
        cells = CELLS.get(mat)

        def emit(pts, ns, uvs, mt):
            """Local corners -> the mesh, cut into `sub` lengths where the face runs along x."""
            pts, ns, uvs = [np.asarray(q, float) for q in pts], [np.asarray(q, float) for q in ns], [np.asarray(q, float) for q in uvs]
            quads = [(pts, ns, uvs)]
            if sub > 1 and len(pts) == 4:
                k0 = max(range(4), key=lambda i: abs(pts[(i + 1) % 4][0] - pts[i][0]))
                if abs(pts[(k0 + 1) % 4][0] - pts[k0][0]) > h[0]:
                    i0, i1, i2, i3 = [(k0 + i) % 4 for i in range(4)]
                    mix = lambda q, a, b, t: q[a] * (1 - t) + q[b] * t
                    ts = np.linspace(0, 1, sub + 1)
                    quads = [tuple([mix(q, i0, i1, t0), mix(q, i0, i1, t1), mix(q, i3, i2, t1), mix(q, i3, i2, t0)] for q in (pts, ns, uvs)) for t0, t1 in zip(ts[:-1], ts[1:])]
            for q, n, u in quads:
                if warp:
                    w = [warp(e) for e in q]
                    n = [np.array((e[0] * math.cos(a) + e[2] * math.sin(a), e[1], e[2] * math.cos(a) - e[0] * math.sin(a))) for e, (_, a) in zip(n, w)]
                    self.poly([e for e, _ in w], n, u, mt)
                else:
                    self.poly([world(e) for e in q], [nw(e) for e in n], u, mt)

        def world(p):
            q = np.array(p, float)
            q[0] *= 1 + (taper - 1) * (q[2] / h[2] + 1) / 2
            return frame @ (rot @ q) + np.array(centre, float)
        faces, corner = [], {}
        for ax in range(3):
            for sg in (1, -1):
                o = [a for a in range(3) if a != ax]
                n = np.zeros(3)
                n[ax] = sg
                pts = []
                for s0, s1 in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                    p = np.zeros(3)
                    p[ax], p[o[0]], p[o[1]] = sg * h[ax], s0 * (h[o[0]] - ch[o[0]]), s1 * (h[o[1]] - ch[o[1]])
                    pts.append(p)
                    key = [0, 0, 0]
                    key[ax], key[o[0]], key[o[1]] = sg, s0, s1
                    corner.setdefault(tuple(key), {})[ax] = p
                faces.append((ax, sg, o, n, pts))
        maps = {}
        for ax, sg, o, n, pts in faces:
            w, t = 2 * h[o[0]], 2 * h[o[1]]
            if uv is not None or not cells:
                base = np.array(uv if uv is not None else (rng.uniform(0, 3), rng.uniform(0, 3)), float)
                maps[ax, sg] = (o, base, 1.0, False)
            else:                                                 # inside one stone, 2 cm clear of its joint
                spin = t > w * 1.15
                a, b = (t, w) if spin else (w, t)
                fit = [min((c[2] - .05) / a, (c[3] - .05) / b, 1.0) for c in cells]
                best = max(fit)
                c = cells[int(rng.choice([i for i, q in enumerate(fit) if q > best * .85]))]
                q = min((c[2] - .05) / a, (c[3] - .05) / b, 1.0)
                sx, sy = max(0.0, c[2] - .05 - a * q) / 2, max(0.0, c[3] - .05 - b * q) / 2
                maps[ax, sg] = (o, np.array((c[0] + c[2] / 2 + rng.uniform(-sx, sx), c[1] + c[3] / 2 + rng.uniform(-sy, sy))), q, spin)

        def tex(p, key):
            o, base, q, spin = maps[key]
            e = np.array((p[o[0]], p[o[1]]))
            return base + q * (e[::-1] if spin else e)
        names = "xyz"
        nw = lambda n: frame @ (rot @ n)
        gone = {(names.index(s[0]), 1 if s[1] == "+" else -1) for s in skip}
        for ax, sg, o, n, pts in faces:
            seams = getattr(self, "seams", None) if self.lo and (ax, sg) == (1, 1) else None
            if seams:                                             # the far model's joints: a thin dark strip along the right and the upper edge
                gx, gz = (min(g, h[a] * .5) for g, a in zip(seams, (0, 2)))
                x0, x1, z0, z1, y = -h[0], h[0], -h[2], h[2], h[1]
                for a, b, c, d, dark in ((x0, x1 - gx, z0, z1 - gz, 1), (x1 - gx, x1, z0, z1, .22), (x0, x1 - gx, z1 - gz, z1, .22)):
                    if b - a > 1e-6 and d - c > 1e-6:
                        i, q = len(self.v), [np.array(p) for p in ((a, y, c), (b, y, c), (b, y, d), (a, y, d))]
                        emit(q, [n] * 4, [tex(p, (ax, sg)) for p in q], mat)
                        if dark < 1:
                            self.dim = getattr(self, "dim", []) + [(i, len(self.v), dark)]
            elif (ax, sg) not in gone and (not front or (ax, sg) == (1, 1)):
                emit(pts, [n] * 4, [tex(p, (ax, sg)) for p in pts], mat)
        for a0, a1 in () if self.lo else ((0, 1), (0, 2), (1, 2)):                   # chamfers, shaded into both faces
            a2 = 3 - a0 - a1
            for s0 in (1, -1):
                for s1 in (1, -1):
                    if (a0, s0) in gone or (a1, s1) in gone or (front and (a0, s0) != (1, 1) and (a1, s1) != (1, 1)):
                        continue
                    pts, ns = [], []
                    for ax, s2 in ((a0, -1), (a0, 1), (a1, 1), (a1, -1)):
                        key = [0, 0, 0]
                        key[a0], key[a1], key[a2] = s0, s1, s2
                        pts.append(corner[tuple(key)][ax])
                        e = np.zeros(3)
                        e[ax] = s0 if ax == a0 else s1
                        ns.append(e)
                    if ch.max() < .05:
                        emit(pts, ns, [tex(p, (a1, s1)) for p in pts], mat)
                        continue
                    e0, e1 = ns[0], ns[2]                         # a truly round edge: two strips with a ridge on the ellipse
                    ridge = [pts[i] - ch[a0] * e0 + .7071 * (ch[a0] * e0 + ch[a1] * e1) for i in (0, 1)]
                    nr = (e0 + e1) * .7071
                    for q, n in (([pts[0], pts[1], ridge[1], ridge[0]], [e0, e0, nr, nr]), ([ridge[0], ridge[1], pts[2], pts[3]], [nr, nr, e1, e1])):
                        emit(q, n, [tex(p, (a1, s1)) for p in q], mat)
        for key, d in () if self.lo else corner.items():
            if not any((ax, key[ax]) in gone for ax in range(3)):
                pc, ec = [d[a] for a in range(3)], [np.eye(3)[a] * key[a] for a in range(3)]
                tris = [(pc, ec)]
                if ch.max() >= .05:
                    c = pc[0] - ch[0] * ec[0]
                    pm = [c + .7071 * (ch[i] * ec[i] + ch[(i + 1) % 3] * ec[(i + 1) % 3]) for i in range(3)]
                    em = [(ec[i] + ec[(i + 1) % 3]) * .7071 for i in range(3)]
                    tris = [([pc[i], pm[i], pm[i - 1]], [ec[i], em[i], em[i - 1]]) for i in range(3)] + [(pm, em)]
                for q, n in tris:
                    emit(q, n, [tex(p, (1, key[1])) for p in q], mat)


    def object(self, name):
        if getattr(self, "dim", None):
            c = np.ones(len(self.v)) if not len(getattr(self, "c", None) or []) else np.array(self.c, float)
            for i, j, k in self.dim:
                c[i:j] *= k
            self.c, self.dim = c.tolist(), None
        if len(self.v) and not os.environ.get("AL_HEAVY"):        # AL_HEAVY=1: as modelled, to compare
            import al_light
            al_light.apply(self, name)
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        lay = me.uv_layers.new(name="UVMap")
        lay.data.foreach_set("uv", np.array(self.uv, np.float32).ravel())
        for m in self.mats:
            me.materials.append(bpy.data.materials.get(m) or shaded(m))
        lay = me.color_attributes.new("Color", "FLOAT_COLOR", "POINT")            # the baked crevices (al_ao.py), white without
        c = np.ones((len(self.v), 4), np.float32)
        q = getattr(self, "c", None)
        q = np.array([1.0] * len(self.v) if q is None or not len(q) else q, np.float32)
        c[:, :3] = q if q.ndim == 2 else q[:, None]
        q = getattr(self, "glow", None)                                          # light of its own (al_crack.py)
        c[:, 3] = 0 if q is None else q
        lay.data.foreach_set("color", c.ravel())
        me.polygons.foreach_set("material_index", self.m)
        me.polygons.foreach_set("use_smooth", [True] * len(self.f))
        me.normals_split_custom_set_from_vertices(self.n)
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        me.calc_loop_triangles()
        print("AL_PIECE", name, "triangles", len(me.loop_triangles), "size", [round(d, 2) for d in ob.dimensions])
        return ob


def shaded(name):
    """The baked material, its colour multiplied by the mesh's own "Color"."""
    src = {"AL_SilverSheet": "AL_Argent", "AL_GoldSheet": "AL_Aurum", "AL_Verdigris": "AL_Emerald"}.get(name, name)      # al_mineral.py
    m = A.rk._material(bpy, src, INFO[src])
    m.name = name
    nt = m.node_tree
    p = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    at, mul = nt.nodes.new("ShaderNodeAttribute"), nt.nodes.new("ShaderNodeVectorMath")
    at.attribute_name, mul.operation = "Color", "MULTIPLY"
    nt.links.new(p.inputs["Base Color"].links[0].from_socket, mul.inputs[0])
    nt.links.new(at.outputs["Color"], mul.inputs[1])
    nt.links.new(mul.outputs[0], p.inputs["Base Color"])
    glow = {"AL_LeadSheet": (1.0, .36, .045), "AL_GoldSheet": (1.0, .36, .045), "AL_SilverSheet": (.55, .72, 1.0), "AL_Verdigris": (.05, 1.0, .28),
            "AL_FloorSilver": (.62, .78, 1.0), "AL_FloorGold": (1.0, .50, .07), "AL_FloorGreen": (.05, .80, .30)}.get(name)
    if glow:
        p.inputs["Emission Color"].default_value = (*glow, 1)
        nt.links.new(at.outputs["Alpha"], p.inputs["Emission Strength"])
    return m


def laid(mat, x0, x1, z0, z1, off=(0.0, 0.0)):
    """The tile's stones that fall in x0..x1, z0..z1 (tile coordinate = position + off), clipped to it: (x0, x1, z0, z1)."""
    t = INFO[mat]["tile"]
    for cx, cy, w, h in CELLS[mat]:
        for i in range(math.floor((x0 + off[0] - cx - w) / t), math.ceil((x1 + off[0] - cx) / t) + 1):
            for j in range(math.floor((z0 + off[1] - cy - h) / t), math.ceil((z1 + off[1] - cy) / t) + 1):
                a, b = max(x0, cx + i * t - off[0]), min(x1, cx + i * t + w - off[0])
                c, d = max(z0, cy + j * t - off[1]), min(z1, cy + j * t + h - off[1])
                if b - a > .01 and d - c > .01:
                    yield a, b, c, d


def round_hall(p, n):
    """Wall coordinates (x along the arc, y into the hall, z up) onto the hall's circle; the middle of the bay at the origin."""
    a = p[0] / R
    c, s = math.cos(a), math.sin(a)
    r = R - p[1]
    return np.array((r * s, r * c - R, p[2])), np.array((n[0] * c - n[1] * s, -n[0] * s - n[1] * c, n[2]))


# ------------------------------------------------------------------ the wall bay

BAY, TALL = 2 * math.pi * R / 25, 11.2                             # 25 bays round the hall
PIER_W, PIER_D = 1.6, .75
NICHE_W, SILL, SPRING, DEEP = 4.6, 2.35, 6.2, 1.5
RING = .62


def wall(zone="AL_WallOuter", stone="AL_WallOuter"):
    rng = np.random.default_rng(5)
    m = Mesh(round_hall)
    off = (4.8, 0.0)
    hw, x1 = NICHE_W / 2, BAY / 2 - PIER_W / 2 + .1
    z0, z1 = .8, TALL - .85
    hc = hw + .2
    top = lambda x: SPRING + math.sqrt(max(0.0, hc * hc - x * x))
    # the face: the tile's own stones, each a few millimetres in or out
    for a, b, c, d in laid(zone, -x1, x1, z0, z1, off):
        y = rng.uniform(-.008, .008)
        reach = b > -hc and a < hc and d > (SILL - .1) and c < SPRING + hc
        if not reach:
            m.box(((a + b) / 2, y - .1, (c + d) / 2), ((b - a) / 2, .1, (d - c) / 2), zone, ch=.024,
                  uv=((a + b) / 2 + off[0], (c + d) / 2 + off[1]), skip=("y-",), front=True)
            continue
        cuts = sorted({a, b, *[x for x in (-hc, hc) if a < x < b], *[x for x in np.linspace(-hc, hc, 21) if a < x < b]})
        for xa, xb in zip(cuts[:-1], cuts[1:]):                   # round the niche; the cut edge is under the arch stones
            mid = (xa + xb) / 2
            if abs(mid) > hc:
                spans = [((c, c), (d, d))]
            else:
                ta, tb = top(xa), top(xb)
                spans = ([((c, c), (min(d, (SILL - .1)),) * 2)] if c < (SILL - .1) else []) + ([((max(c, ta), max(c, tb)), (d, d))] if d > min(ta, tb) else [])
            for lo, hi in spans:
                q = [(xa, y, lo[0]), (xb, y, lo[1]), (xb, y, max(hi[1], lo[1])), (xa, y, max(hi[0], lo[0]))]
                if max(q[2][2] - q[1][2], q[3][2] - q[0][2]) > 1e-3:
                    m.poly(q, [(0, 1, 0)] * 4, [(p[0] + off[0], p[2] + off[1]) for p in q], zone)
    # the niche: its back in the zone's stone, its cheeks and vault in blocks
    for a, b, c, d in laid(zone, -hw - .3, hw + .3, SILL - .1, SPRING + hw + .3, (2.1, 3.3)):
        m.box(((a + b) / 2, -DEEP - .1, (c + d) / 2), ((b - a) / 2, .1, (d - c) / 2), zone, ch=.024,
              uv=((a + b) / 2 + 2.1, (c + d) / 2 + 3.3), skip=("y-",), front=True)
    top_j = SPRING - .40                                          # plain jambs under an impost block, as on the sheet
    dj, yj = (DEEP + .2) / 2, .2 - (DEEP + .2) / 2
    for sg in (-1, 1):
        for i in range(2):
            hh = (top_j - SILL) / 2
            m.box((sg * (hw + RING / 2), yj, SILL + hh * (i + .5)), (RING / 2, dj, hh / 2), stone, rng, (.07, .07, .022))
        m.box((sg * (hw + RING / 2 - .02), yj + .06, SPRING - .20), (RING / 2 + .11, dj + .06, .20), stone, rng, .07)
    count = 7                                                     # arch stones bent to the true curve
    rm = hw + RING / 2
    for i in range(count):
        t = math.pi * (i + .5) / count - math.pi / 2

        def bend(p, t=t):
            a = t + p[0] / rm
            q = rm + p[2]
            return np.array((q * math.sin(a), yj + p[1], SPRING + q * math.cos(a))), a
        m.box((0, 0, 0), (rm * math.pi / count / 2, dj, RING / 2), stone, rng, (.028, .08, .08), sub=5, warp=bend)

    def run(x0, x1, za, zb, y0, y1, n, ch, skip=("y-",), sub=4):  # blocks along the hall's curve
        w = (x1 - x0) / n
        for i in range(n):
            m.box((x0 + w * (i + .5), (y0 + y1) / 2, (za + zb) / 2), (w / 2, (y1 - y0) / 2, (zb - za) / 2), stone, rng, ch, skip=skip, sub=sub)
    sw = hw + RING + .32
    run(-sw + .75, sw - .75, SILL - .42, SILL, -DEEP, .46, 3, (.025, .09, .09), skip=())
    for sg in (-1, 1):                                            # the sill's end blocks
        m.box((sg * (sw - .37), .5 - (DEEP + .5) / 2, SILL - .2), (.38, (DEEP + .5) / 2, .25), stone, rng, .08)
    run(-BAY / 2, BAY / 2, 0, .85, -.2, .32, 6, (.03, .07, .07))  # one base course, then the wall, then the coping right on it
    run(-BAY / 2 + .3, BAY / 2 - .3, TALL - .95, TALL - .08, -1.3, .62, 3, (.03, .11, .11), skip=(), sub=6)
    def back(xa, xb, za, zb, y):                                  # in short lengths: a long one would cut the hall's curve
        xs = np.linspace(xa, xb, max(2, int((xb - xa) / .5) + 1))
        for a, b in zip(xs[:-1], xs[1:]):
            m.poly([(a, y, za), (b, y, za), (b, y, zb), (a, y, zb)], [(0, 1, 0)] * 4, [(1, 1), (1.05, 1), (1.05, 1.05), (1, 1.05)], stone)
    # cores behind the corners where four blocks meet, so nothing shines through
    for sg in (-1, 1):
        m.box((sg * BAY / 2, PIER_D / 2 - .15, TALL / 2), (PIER_W / 2 - .06, PIER_D / 2 + .09, TALL / 2 - .3), stone, rng, .01, skip=("y-", "z+", "z-"))
        m.box((sg * (hw + RING / 2), -DEEP / 2, (SILL + SPRING) / 2), (RING / 2 - .06, DEEP / 2 + .08, (SPRING - SILL) / 2), stone, rng, .01, skip=("z+", "z-"))
        x = sg * (hw + RING - .05)
        back(min(x, sg * BAY / 2), max(x, sg * BAY / 2), 0, TALL - .3, -.05)
    back(-hw - RING, hw + RING, 0, SILL - .1, -.05)
    back(-hw - RING, hw + RING, SPRING + hw + .3, TALL - .3, -.05)
    back(-hw - .3, hw + .3, SILL - .1, SPRING + hw + .3, -DEEP - .05)
    # half a pier would do for the ring of bays; the test shows both
    for sg in (-1, 1):
        x = sg * BAY / 2
        w, d = PIER_W / 2, PIER_D
        def block(za, zb, gx, gy, ch, back=.2, skip=("y-",)):
            m.box((x, (d + gy - back) / 2, (za + zb) / 2), (w + gx, (d + gy + back) / 2, (zb - za) / 2), stone, rng, ch, skip=skip)
        soft = (.10, .10, .10)
        shaft = (.085, .085, .020)                                # the shaft reads as one post: round corners, hairline joints
        block(0, .98, .26, .26, soft)
        block(.98, 1.42, .13, .13, soft)
        for n, (za, zb) in ((3, (1.42, 4.95)), (3, (5.65, TALL - 1.38))):
            for i in range(n):
                block(za + (zb - za) * i / n, za + (zb - za) * (i + 1) / n, 0, 0, shaft)
        block(4.95, 5.65, .13, .13, soft)
        block(TALL - 1.38, TALL - .95, .13, .13, soft)
        block(TALL - .95, TALL + .15, .28, .28, (.13, .13, .13), 1.38, ())
    return [m.object("AL_WallBay")]


# ------------------------------------------------------------------ the stem's walkway

LEN, HALF, THICK = 4.8, 3.0, .8


def lathe_y(m, prof, seg, mat, centre, tile_u, arc=(0.0, 360.0)):
    """prof: [(radius, y)] round the walkway's own axis (y along the way)."""
    n = seg
    for i in range(n):
        t0, t1 = (math.radians(arc[0] + (arc[1] - arc[0]) * j / n) for j in (i, i + 1))
        for (r0, y0), (r1, y1) in zip(prof[:-1], prof[1:]):
            sl = np.array((y1 - y0, r0 - r1)) / (math.hypot(y1 - y0, r0 - r1) or 1)
            pt = lambda r, y, t: (centre[0] + r * math.cos(t), y, centre[1] + r * math.sin(t))
            nm = lambda t: (sl[0] * math.cos(t), sl[1], sl[0] * math.sin(t))
            rm = tile_u / (2 * math.pi)
            uv = lambda y, t, r: (t * rm, y + (r - r0))
            q = [pt(r0, y0, t0), pt(r0, y0, t1), pt(r1, y1, t1), pt(r1, y1, t0)]
            m.poly(q, [nm(t0), nm(t1), nm(t1), nm(t0)], [uv(y0, t0, r0), uv(y0, t1, r0), uv(y1, t1, r1), uv(y1, t0, r1)], mat)


def walk():
    rng = np.random.default_rng(8)
    m = Mesh()
    rim = .16
    # slabs: flat on the walked face, exactly at 0; only their edges drop
    for a, b, c, d in laid("AL_Walkway", -HALF + rim, HALF - rim, 0, LEN):
        # box axes: x across, y along, z up; its top face carries the tile
        m.box(((a + b) / 2, (c + d) / 2, -.09), ((b - a) / 2, (d - c) / 2, .09), "AL_Walkway", ch=.012, uv=((a + b) / 2, (c + d) / 2), skip=("z-",))
    iron = "AL_Iron"
    for sg in (-1, 1):
        x = sg * (HALF - rim / 2)
        for i in range(2):                                        # the light-iron rim, flush with the slabs
            m.box((x, LEN * (i + .5) / 2, -.13), (rim / 2, LEN / 4 - .004, .13), "AL_IronLight", rng, .018)
        m.box((sg * (HALF - .10), LEN / 2, -.50), (.05, LEN / 2, .26), iron, rng, .012)           # the web of the side beam
        m.box((sg * (HALF - .09), LEN / 2, -.75), (.16, LEN / 2, .05), iron, rng, .015)           # its foot
        for i in range(6):                                        # ribs, and big flat rivets on the rim's side
            m.box((sg * (HALF - .055), LEN * (i + .5) / 6, -.49), (.055, .05, .215), iron, rng, .012)
        for i in range(12):
            y = LEN * (i + .5) / 12
            ring = [(math.cos(q) * .042, math.sin(q) * .042) for q in np.linspace(0, 2 * math.pi, 9)[:-1]]
            out = [(sg * HALF, y + p, -.13 + z) for p, z in ring]
            cap = [(sg * (HALF + .022), y + p * .6, -.13 + z * .6) for p, z in ring]
            m.poly(cap, [(sg, 0, 0)] * 8, [(p[1], p[2]) for p in cap], iron)
            for j in range(8):
                j2 = (j + 1) % 8
                q = [out[j], out[j2], cap[j2], cap[j]]
                e = lambda n_: (sg * .5, ring[n_][0] / .042, ring[n_][1] / .042)
                m.poly(q, [e(j), e(j2), e(j2), e(j)], [(p[1], p[2]) for p in q], iron)
    # the huge lead pipe that carries it, a banded joint at the length's start and middle
    r, zc = 2.15, -THICK - 1.55
    lathe_y(m, [(r, 0), (r, LEN)], 40, "AL_LeadGold", (0, zc), 12.0)
    for y, w, up in ((.32, .22, .16), (LEN - .32, .22, .16), (LEN / 2, .14, .09)):
        ro = r + up
        lathe_y(m, [(r - .02, y - w), (ro - .03, y - w), (ro, y - w + .03), (ro, y + w - .03), (ro - .03, y + w), (r - .02, y + w)], 40, iron, (0, zc), 14.0)
        if up > .1:
            for i in range(20):
                t = 2 * math.pi * (i + .5) / 20
                fr = np.stack([(-math.sin(t), 0, math.cos(t)), (0, 1, 0), (math.cos(t), 0, math.sin(t))], 1)
                m.box((ro * math.cos(t), y, zc + ro * math.sin(t)), (.055, .055, .05), iron, rng, .015, frame=fr, skip=("z-",))
    for y in (LEN * .27, LEN * .73):                              # saddles between beams and pipe
        m.box((0, y, -.72), (HALF - .2, .12, .10), iron, rng, .02)
        for sg in (-1, 1):
            m.box((sg * 1.75, y, -1.12), (.32, .10, .38), iron, rng, .02)
    return [m.object("AL_StemWalk")]


# ------------------------------------------------------------------ stills

def crop(path, box, out):
    c = A.rt.load_png(path)
    x0, y0, x1, y1 = box
    A.rt.save_png(np.ascontiguousarray(c[y0:y1, x0:x1]), out)


def shoot(what):
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    A.rk.LIB = A.LIB
    ob = (wall if what == "wall" else walk)()[0]
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "al_test_%s.blend" % what), compress=True)
    sc, cam = A.jw._studio(k, 1100, 1000)
    for l in bpy.data.lights:
        l.color = (1, 1, 1)
    for n in sc.world.node_tree.nodes:                            # neutral studio: the kit's warm one turns this stone pink
        if n.type == "VALTORGB":
            n.color_ramp.elements[0].color, n.color_ramp.elements[1].color = (.4, .4, .4, 1), (.9, .9, .9, 1)
    if what == "walk":                                            # three lengths in a row at the stem's slope, as it stands in the hall
        slope = math.atan2(4.4, 25.5)
        for i in (-1, 1):
            o = bpy.data.objects.new("again", ob.data)
            sc.collection.objects.link(o)
            o.location, o.rotation_euler = (0, i * LEN * math.cos(slope), i * LEN * math.sin(slope)), (slope, 0, 0)
        ob.rotation_euler = (slope, 0, 0)
    views = {"wall": [("front", (0, 0, 5.5), 22, 12, 27), ("close", (-.6, 0, 4.6), 30, 8, 12)],
             "walk": [("above", (.3, 3.0, -.6), -24, 33, 17), ("close", (2.4, 1.6, -.2), 42, 26, 6.5)]}[what]
    for tag, at, yaw, pitch, dist in views:
        k.aim(cam, at, yaw, pitch, dist)
        sc.render.filepath = os.path.join(OUT, "%s_%s.png" % (what, tag))
        bpy.ops.render.render(write_still=True)
    if what == "wall":                                            # the same against the hall's dark, as the concept shows it
        for n in sc.world.node_tree.nodes:
            if n.type == "MIX_RGB":
                n.inputs[2].default_value = (.012, .013, .017, 1)
        k.aim(cam, (0, 0, 5.5), -16, 9, 24)
        sc.render.filepath = os.path.join(OUT, "wall_dark.png")
        bpy.ops.render.render(write_still=True)
    docs = os.path.join(A.jw.ROOT, "Docs", "PawnRush", "ConceptArt")
    src, box = ((os.path.join(docs, "RoyalAlchemyLabAssets", "AssetRefs", "AL_A01_walls.png"), (312, 100, 604, 530)) if what == "wall" else
                (os.path.join(docs, "RoyalAlchemyLabConcept", "Exact", "ALX_01_lead_bellows.png"), (440, 280, 1240, 1024)))
    ref = os.path.join(OUT, "_ref_%s.png" % what)
    crop(src, box, ref)
    k.compare(ref, os.path.join(OUT, "%s_%s.png" % (what, "front" if what == "wall" else "above")), os.path.join(OUT, "%s_compare.png" % what))
    os.remove(ref)


def mood(sc):
    """The chosen concept's light: gold from the hall's middle, a violet dusk in the shade, nothing white."""
    for o in [o for o in sc.objects if o.type == "LIGHT"]:
        bpy.data.objects.remove(o)
    nt = sc.world.node_tree
    for n in nt.nodes:
        if n.type == "VALTORGB":
            n.color_ramp.elements[0].color, n.color_ramp.elements[1].color = (.10, .08, .09, 1), (.11, .11, .16, 1)
        if n.type == "MIX_RGB":
            n.inputs[2].default_value = (.012, .012, .018, 1)
    for at, colour, watts, size in (((-6, -7, 15), (1.0, .93, .92), 2300, 3), ((5, -5, -1), (1.0, .55, .16), 420, 2), ((9, -10, 6), (.62, .58, 1.0), 350, 6)):
        l = bpy.data.lights.new("mood", "AREA")
        l.color, l.energy, l.size = colour, watts, size
        o = bpy.data.objects.new("mood", l)
        sc.collection.objects.link(o)
        o.location = at
        o.rotation_euler = (k.Vector((0, 0, 4)) - o.location).to_track_quat("-Z", "Y").to_euler()


def shoot_mood(what):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    A.rk.LIB = A.LIB
    ob = (wall() if what in ("one", "sheet") else wall("AL_WallSilver") if what == "zone" else walk())[0]
    sc, cam = A.jw._studio(k, 1100, 1000)
    if what == "sheet":                                           # the sheet's own view and soft grey light
        for n in sc.world.node_tree.nodes:
            if n.type == "VALTORGB":
                n.color_ramp.elements[0].color, n.color_ramp.elements[1].color = (.22, .22, .23, 1), (.55, .55, .57, 1)
        for l in bpy.data.lights:
            l.color = (1, 1, 1)
            l.energy *= .8
        k.aim(cam, (.2, .4, 5.3), -36, 24, 23)
        out = os.path.join(OUT, "sheet_view.png")
        sc.render.filepath = out
        bpy.ops.render.render(write_still=True)
        k.compare(os.path.join(OUT, "sheet_wall_x3.png"), out, os.path.join(OUT, "sheet_compare.png"), 1000)
        return
    mood(sc)
    at, yaw, pitch, dist = ((0, 2.4, -.6), 38, 30, 14) if what == "road" else ((0, 0, 5.5), 20, 14, 25)
    k.aim(cam, at, yaw, pitch, dist)
    out = os.path.join(OUT, "mood_%s.png" % what)
    sc.render.filepath = out
    if what == "road":
        sc.view_settings.exposure = .5                            # the road stands in the hall's middle, nearer the light
    bpy.ops.render.render(write_still=True)
    if what == "one":
        src = os.path.join(A.jw.ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalAlchemyLabConcept", "AL_C_lead_into_gold.png")
        h, w = A.rt.load_png(src).shape[:2]
        ref = os.path.join(OUT, "_ref_mood.png")
        crop(src, [int(v) for v in (.03 * w, .02 * h, .30 * w, .42 * h)], ref)
        k.compare(ref, out, os.path.join(OUT, "mood_compare.png"))
        os.remove(ref)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1]
    (shoot_mood if a in ("one", "zone", "road", "sheet") else shoot)(a)
