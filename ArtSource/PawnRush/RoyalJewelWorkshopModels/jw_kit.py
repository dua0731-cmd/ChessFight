"""Royal jewel workshop modelling kit (R1123, 2026-12-22): what every model script of the map shares.

    import sys; sys.path.insert(0, r"<this folder>"); import jw_kit as k

The ice pond's ip_kit.py (from ct_kit / rk_kit / pg_kit) with this map's slots, plus one mesh builder, B, that all parts
are written with. Axes: the builder's frame (RoyalJewelWorkshopBuilder.FrameName: x east, y up, z north, metres) ->
Blender (x, z up, y north): Blender (x, y, z) = builder (x, z, y); at() swaps. Parts are built in Blender axes.
Walking faces and colliders stay the builder's - a model is a picture.

B (one mesh):  b = B(); b.box(...); ob = b.object("name")
  - with b.at(matrix): everything inside is placed by it (stacked).
  - box / slab (chamfered), cyl, lathe, tube, ring, mould (a profile along a path, mitred), ball, chain, gem, crystal.
  - UVs are metres: round shapes along themselves, flat faces by their main axis in the builder's own place (so the wall's
    courses meet across objects). Metals run their brushing along a bar's length.
  - gem faces stay flat; other edges over 35 degrees are sharp; normals are area weighted (a chamfer reads as a round).
export() is not here on purpose: the user (12-22) wants the models kept out of Unity for now.
"""
import contextlib, json, math, os, random, sys
import bpy, bmesh
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "PortraitGalleryModels"))
import pg_kit as _pg   # noqa: E402
from pg_kit import still_setup, aim, compare   # noqa: E402,F401

_lin = _pg._lin
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
LIB = os.path.join(HERE, "textures", "library")
ASSETS = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalJewelWorkshopAssets")
REFS = os.path.join(ASSETS, "AssetRefs")
CONCEPT_DIR = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalJewelWorkshopConcept")
CONCEPT = os.path.join(CONCEPT_DIR, "JW_A_jewellers_hall.png")
EXACT = os.path.join(CONCEPT_DIR, "Exact")
STILLS = os.path.join(HERE, "stills")

# slot -> (library tile, preview colour, metallic, roughness)
SLOTS = {
    "stone": ("JW_Stone", "#DEC1B3", 0, .88), "marble": ("JW_Marble", "#DDDEDF", 0, .28), "floor": ("JW_Floor", "#C0C1C4", 0, .38),
    "brass": ("JW_Brass", "#C09738", 1, .3), "gold": ("JW_Gold", "#E2B535", 1, .2), "steel": ("JW_Steel", "#41566D", .9, .35),
    "whetstone": ("JW_Whetstone", "#D5D3D4", 0, .88), "crystal": ("JW_Crystal", "#B3809E", 0, .3), "ruby": ("JW_Ruby", "#7B071A", 0, .1),
    "slab": ("JW_Marble", "#DDDEDF", 0, .28), "carpet": ("JW_Velvet", "#62020B", 0, .92),      # the same tiles, laid larger on big faces
    "water": ("JW_Water", "#9BCCC7", 0, .05), "dust": ("JW_GemDust", "#D3C3C4", 0, .45), "velvet": ("JW_Velvet", "#62020B", 0, .92),
    "lamp": (None, "#FFF1D2", 0, .3), "sunstone": ("JW_Diamond", "#FFF6E4", 0, .08),      # lit from within: the pit's lamps, the stones the light comes in by
    "sand": ("JW_GemDust", "#D3C3C4", 0, .5),                 # the bins' drifts: the dust times the mesh's own colours (jw_bins.py)
    "amethyst": ("JW_Amethyst", "#7A34AE", 0, .1), "sapphire": ("JW_Sapphire", "#2550A8", 0, .1), "emerald": ("JW_Emerald", "#1A7F4C", 0, .1),
    "diamond": ("JW_Diamond", "#E4E9F0", 0, .08), "rose": ("JW_RoseGem", "#E48BA8", 0, .1), "aqua": ("JW_AquaGem", "#66BDCF", 0, .1),
    "prism": ("JW_Prism", "#E2EDF6", 0, .05),
    "raw_rose": ("JW_RawRose", "#EBBAC4", 0, .3), "raw_amethyst": ("JW_RawAmethyst", "#8C64B6", 0, .3), "raw_aqua": ("JW_RawAqua", "#AAD6D3", 0, .3),
    "raw_clear": ("JW_RawClear", "#E2E4EA", 0, .25), "raw_citrine": ("JW_RawCitrine", "#E6BE70", 0, .3),
    "sawsteel": ("JW_SawSteel", "#A9ABAE", .95, .32), "wool": ("JW_Wool", "#EFE7D6", 0, .95), "belt": ("JW_Belt", "#8C5C34", 0, .65),
    "mesh": ("JW_Mesh", "#A89F8A", .8, .45),
    # plain: no tile
    "glass": (None, "#DDEBF2", 0, .03), "mirror": (None, "#D5DBE2", 1, .06), "dark": (None, "#2A2623", .3, .6),
    "green": (None, "#1F8A56", 0, .3), "red": (None, "#A3262C", 0, .3), "pearl": (None, "#CFC5BA", 0, .18), "crowngold": (None, "#FFB81C", 1, .26), "crownvelvet": (None, "#8C0A12", 0, .9), "sky": (None, "#7DB6EE", 0, 1),
}
METAL = {"brass", "gold", "steel", "sawsteel"}
# the metal tiles carry a painted highlight band across the brushing: along the brushing (u) they are stretched, so a bar
# shows one slow sheen and not a stripe every .8 m
# cut stones: each facet shows one small patch of the tile (its own place), so the facets read and not the painted ones
FACET = {"amethyst": .10, "sapphire": .10, "emerald": .10, "ruby": .10, "diamond": .10, "sunstone": .10, "rose": .10, "aqua": .16, "prism": .07,
         "raw_rose": .42, "raw_amethyst": .42, "raw_aqua": .42, "raw_clear": .42, "raw_citrine": .42}
METAL_UV = {"brass": (.10, .9, .16), "steel": (.10, .9, .12), "sawsteel": (.12, .9, .16), "gold": (.5, .5, .0), "velvet": (.38, .38, .1), "slab": (.36, .36, .0), "carpet": (.16, .16, .0)}
TINT = {"water": (.22, .66, .68)}             # the tile's tint in the material (the concept's deep teal)
# the far halves: chamfers up to this wide are left out (under a pixel from 20 m, they only draw dotted lines)
SHARP = 0.0
DETAIL = 1.0                                  # how many sides round things get (far ones fewer)


def draw(s, length):
    """Long gold bars: the tile drawn out along them, one slow sheen instead of a blotch every metre."""
    return min(1.0, 2.2 / length) if s == "gold" and length > 2.2 else 1.0


def sides(n, low=6):
    return max(min(n, low), int(round(n * DETAIL)))


def slot(name):
    m = bpy.data.materials.get("JW | " + name)
    if m is None:
        _, colour, metal, rough = SLOTS[name]
        m = bpy.data.materials.new("JW | " + name)
        m.use_nodes = True
        p = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        p.inputs["Base Color"].default_value = _lin(colour)
        p.inputs["Metallic"].default_value = metal
        p.inputs["Roughness"].default_value = rough
        m.diffuse_color = _lin(colour)
        if name in ("glass", "prism"):
            p.inputs["Alpha"].default_value = .16 if name == "glass" else .60
            m.surface_render_method = "BLENDED"
            m.use_transparency_overlap = False
    return m


def preview_materials():
    """The baked tiles on the slots, as Unity will draw them (albedo, alpha = smoothness, normal; the net also cut out)."""
    info = {}
    for f in ("jw_textures.json", "jw_extra.json"):
        info.update(json.load(open(os.path.join(LIB, f), encoding="utf-8")))
    for name, row in SLOTS.items():
        m = bpy.data.materials.get("JW | " + name)
        spec = info.get(row[0]) if row[0] else None
        if m is None or spec is None:
            continue
        nt = m.node_tree
        p = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        for n in [n for n in nt.nodes if n.type not in ("BSDF_PRINCIPLED", "OUTPUT_MATERIAL")]:
            nt.nodes.remove(n)
        tc, mp = nt.nodes.new("ShaderNodeTexCoord"), nt.nodes.new("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = (1.0 / spec["tile"],) * 3
        nt.links.new(tc.outputs["UV"], mp.inputs["Vector"])

        def img(kind, colour):
            path = os.path.join(LIB, "%s_%s.png" % (row[0], kind))
            im = bpy.data.images.get(os.path.basename(path)) or bpy.data.images.load(path)
            im.alpha_mode = "CHANNEL_PACKED"
            if not colour:
                im.colorspace_settings.name = "Non-Color"
            t = nt.nodes.new("ShaderNodeTexImage")
            t.image = im
            nt.links.new(mp.outputs["Vector"], t.inputs["Vector"])
            return t
        a = img("Albedo", True)
        if name in TINT:
            mul = nt.nodes.new("ShaderNodeMixRGB")
            mul.blend_type, mul.inputs[0].default_value, mul.inputs[2].default_value = "MULTIPLY", 1, (*TINT[name], 1)
            nt.links.new(a.outputs["Color"], mul.inputs[1])
            nt.links.new(mul.outputs[0], p.inputs["Base Color"])
        elif name == "sand":
            mul, own = nt.nodes.new("ShaderNodeMixRGB"), nt.nodes.new("ShaderNodeVertexColor")
            mul.blend_type, mul.inputs[0].default_value, own.layer_name = "MULTIPLY", 1, "Col"
            nt.links.new(a.outputs["Color"], mul.inputs[1])
            nt.links.new(own.outputs["Color"], mul.inputs[2])
            nt.links.new(mul.outputs[0], p.inputs["Base Color"])
        else:
            nt.links.new(a.outputs["Color"], p.inputs["Base Color"])
        inv = nt.nodes.new("ShaderNodeMath")
        inv.operation, inv.inputs[0].default_value = "SUBTRACT", 1.0
        nt.links.new(a.outputs["Alpha"], inv.inputs[1])
        nt.links.new(inv.outputs["Value"], p.inputs["Roughness"])
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.inputs["Strength"].default_value = {"gold": .4, "carpet": .5, "water": .6}.get(name, 1.0)      # Unity: the slot's normal scale
        nt.links.new(img("Normal", False).outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], p.inputs["Normal"])
        p.inputs["Metallic"].default_value = spec["metallic"]
        if spec.get("cutout"):
            nt.links.new(img("Mask", False).outputs["Color"], p.inputs["Alpha"])


# ------------------------------------------------------------------ transforms

def at(builder_xyz):
    x, y, z = builder_xyz
    return Vector((x, z, y))


def move(x=0, y=0, z=0):
    return Matrix.Translation((x, y, z))


def rot(deg, axis="Z"):
    return Matrix.Rotation(math.radians(deg), 4, axis)


def along(p, d, up=(0, 0, 1)):
    """A frame at p whose local X runs along d, Z as near `up` as it can."""
    x = Vector(d).normalized()
    u = Vector(up)
    if abs(x.dot(u)) > .999:
        u = Vector((0, 1, 0))
    y = u.cross(x).normalized()
    z = x.cross(y)
    m = Matrix((x, y, z)).transposed().to_4x4()
    m.translation = Vector(p)
    return m


def axis_z(p, d):
    """A frame at p whose local Z runs along d (for lathes)."""
    q = Vector((0, 0, 1)).rotation_difference(Vector(d).normalized())
    m = q.to_matrix().to_4x4()
    m.translation = Vector(p)
    return m


def arc(cx, cy, r, a0, a1, n):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


# ------------------------------------------------------------------ the mesh builder

class B:
    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.done = self.bm.faces.layers.int.new("uvdone")
        self.slots = []
        self.M = Matrix()

    @contextlib.contextmanager
    def at(self, m):
        keep = self.M
        self.M = keep @ m
        try:
            yield self
        finally:
            self.M = keep

    def _s(self, name):
        if name not in self.slots:
            if name not in SLOTS:
                raise KeyError(name)
            self.slots.append(name)
        return self.slots.index(name)

    def _v(self, p):
        return self.bm.verts.new(self.M @ Vector(p))

    def face(self, verts, s, uvs=None, flat=False):
        try:
            f = self.bm.faces.new(verts)
        except ValueError:
            return None
        f.material_index = self._s(s)
        f.smooth = not flat
        if uvs is not None:
            for l, u in zip(f.loops, uvs):
                l[self.uv].uv = u
            f[self.done] = 1
        return f

    def quad(self, pts, s, uvs=None, flat=False):
        return self.face([self._v(p) for p in pts], s, uvs, flat)

    # -------------------------------------------------------------- flat-sided
    def box(self, c, size, s, ch=.012, open_faces=()):
        """A chamfered box: centre, size, slot, chamfer. open_faces: any of '-x +x -y +y -z +z' left out."""
        h = [abs(v) * .5 for v in size]
        c = Vector(c)
        ch = 0.0 if ch <= SHARP else min(ch, min(h) * .45)
        L = max(range(3), key=lambda i: h[i])
        V = {}
        for sx in (-1, 1):
            for sy in (-1, 1):
                for sz in (-1, 1):
                    sg = (sx, sy, sz)
                    if ch <= 1e-5:                  # square: one corner for its three faces
                        p = [sg[i] * h[i] for i in range(3)]
                        one = (self._v(c + Vector(p)), p)
                        for a in range(3):
                            V[(sg, a)] = one
                        continue
                    for a in range(3):
                        p = [sg[i] * (h[i] if i == a else h[i] - ch) for i in range(3)]
                        V[(sg, a)] = (self._v(c + Vector(p)), p)
        metal = s in METAL

        def put(keys, n):
            vs = [V[q][0] for q in keys]
            ps = [Vector(V[q][1]) for q in keys]
            if (ps[1] - ps[0]).cross(ps[2] - ps[0]).dot(n) < 0:
                vs.reverse(); ps.reverse()
            uvs = None
            if metal:
                a = max(range(3), key=lambda i: abs(n[i]))
                u = L if L != a else max((i for i in range(3) if i != a), key=lambda i: h[i])
                w = 3 - a - u
                uvs = [((p[u] + c[u]) * draw(s, h[u] * 2), p[w] + c[w]) for p in ps]
            self.face(vs, s, uvs)
        for a in range(3):
            i, j = [q for q in range(3) if q != a]
            for sa in (-1, 1):
                if ("-" if sa < 0 else "+") + "xyz"[a] in open_faces:
                    continue
                keys = []
                for si, sj in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                    sg = [0, 0, 0]
                    sg[a], sg[i], sg[j] = sa, si, sj
                    keys.append((tuple(sg), a))
                n = Vector((0, 0, 0)); n[a] = sa
                put(keys, n)
        if ch > 1e-5:
            for a in range(3):          # edges along a
                i, j = [q for q in range(3) if q != a]
                for si in (-1, 1):
                    for sj in (-1, 1):
                        lo, hi = [0, 0, 0], [0, 0, 0]
                        lo[a], hi[a] = -1, 1
                        lo[i] = hi[i] = si
                        lo[j] = hi[j] = sj
                        n = Vector((0, 0, 0)); n[i], n[j] = si, sj
                        put([(tuple(lo), i), (tuple(hi), i), (tuple(hi), j), (tuple(lo), j)], n)
            for sx in (-1, 1):
                for sy in (-1, 1):
                    for sz in (-1, 1):
                        sg = (sx, sy, sz)
                        put([(sg, 0), (sg, 1), (sg, 2)], Vector(sg))

    def span(self, lo, hi, s, ch=.012, open_faces=()):
        lo, hi = Vector(lo), Vector(hi)
        self.box((lo + hi) * .5, hi - lo, s, ch, open_faces)

    def plate(self, outline, z0, z1, s, ch=.012, side=None, bottom=True):
        """An outline (x, y) (any simple polygon) z0..z1 with chamfered top and bottom edges; side: its sides' slot."""
        side = side or s
        ch = 0.0 if ch <= SHARP else ch
        a = sum(outline[i][0] * outline[(i + 1) % len(outline)][1] - outline[(i + 1) % len(outline)][0] * outline[i][1] for i in range(len(outline)))
        pts = [Vector(p) for p in (outline if a > 0 else outline[::-1])]
        n = len(pts)

        def inset(d):
            out = []
            for i in range(n):
                e0, e1 = (pts[i] - pts[i - 1]).normalized(), (pts[(i + 1) % n] - pts[i]).normalized()
                n0, n1 = Vector((-e0.y, e0.x)), Vector((-e1.y, e1.x))
                m = n0 + n1
                m = m.normalized() / max(.35, m.normalized().dot(n0)) if m.length > 1e-6 else n0
                out.append(pts[i] + m * d)
            return out
        inn = inset(ch) if ch > 0 else pts
        rows = [(inn, z0), (pts, z0 + ch), (pts, z1 - ch), (inn, z1)] if ch > 0 else [(pts, z0), (pts, z1)]
        vs = [[self._v((p.x, p.y, z)) for p in ring] for ring, z in rows]
        for r in range(len(rows) - 1):
            u = 0.0
            for i in range(n):
                j = (i + 1) % n
                ln = (pts[j] - pts[i]).length
                uv = [(u, rows[r][1]), (u + ln, rows[r][1]), (u + ln, rows[r + 1][1]), (u, rows[r + 1][1])] if side in METAL else None
                self.face([vs[r][i], vs[r][j], vs[r + 1][j], vs[r + 1][i]], side, uv)
                u += ln
        self.face(vs[-1], s)
        if bottom:
            self.face(vs[0][::-1], s)

    # -------------------------------------------------------------- round
    def lathe(self, profile, s, seg=24, caps=(False, False), smooth=True, squash=1.0):
        """Turned round local Z: profile [(r, z)] from the bottom up; s: a slot or one per step."""
        seg = sides(seg)
        rows = []
        for i in range(seg):
            t = 2 * math.pi * i / seg
            rows.append([self._v((r * math.cos(t), r * math.sin(t) * squash, z)) if r > 1e-6 else None for r, z in profile])
        poles = {j: self._v((0, 0, z)) for j, (r, z) in enumerate(profile) if r <= 1e-6}
        R = max(r for r, _ in profile)
        run = [0.0]
        for j in range(1, len(profile)):
            run.append(run[-1] + math.dist(profile[j], profile[j - 1]))
        for i in range(seg):
            a, b = rows[i], rows[(i + 1) % seg]
            u0, u1 = R * 2 * math.pi * i / seg, R * 2 * math.pi * (i + 1) / seg
            for j in range(len(profile) - 1):
                sl = s[j] if isinstance(s, (list, tuple)) else s
                lo, hi = j in poles, j + 1 in poles
                if lo and hi:
                    continue
                if lo:
                    self.face([poles[j], b[j + 1], a[j + 1]], sl, [(u0, run[j]), (u1, run[j + 1]), (u0, run[j + 1])], not smooth)
                elif hi:
                    self.face([a[j], b[j], poles[j + 1]], sl, [(u0, run[j]), (u1, run[j]), (u0, run[j + 1])], not smooth)
                else:
                    self.face([a[j], b[j], b[j + 1], a[j + 1]], sl, [(u0, run[j]), (u1, run[j]), (u1, run[j + 1]), (u0, run[j + 1])], not smooth)
        for on, j in ((caps[0], 0), (caps[1], len(profile) - 1)):
            if on and j not in poles:
                ring = [r[j] for r in rows]
                sl = (s[min(j, len(s) - 1)] if isinstance(s, (list, tuple)) else s)
                uv = [(v.co.x, v.co.y) for v in ring]
                self.face(ring if j else ring[::-1], sl, uv if j else uv[::-1])

    def cyl(self, p0, p1, r, s, seg=16, ch=.01, r1=None, caps=(True, True)):
        p0, p1 = Vector(p0), Vector(p1)
        h = (p1 - p0).length
        r1 = r if r1 is None else r1
        ch = min(ch, h * .3, r * .4)
        prof = [(r - ch, 0), (r, ch), (r1, h - ch), (r1 - ch, h)] if ch > 0 else [(r, 0), (r1, h)]
        with self.at(axis_z(p0, p1 - p0)):
            self.lathe(prof, s, seg, caps)

    def tube(self, path, r, s, seg=10, closed=False, caps=True, squash=None):
        """A round bar along a path; r: one radius or one per point; squash = (a, b) scales its section."""
        seg = sides(seg, 5)
        P = [Vector(p) for p in path]
        n = len(P)
        rs = r if isinstance(r, (list, tuple)) else [r] * n
        T = []
        for i in range(n):
            a = P[i - 1] if (closed or i) else P[i]
            b = P[(i + 1) % n] if (closed or i < n - 1) else P[i]
            T.append((b - a).normalized())
        ref = Vector((0, 0, 1)) if abs(T[0].z) < .9 else Vector((1, 0, 0))
        N = (ref - T[0] * ref.dot(T[0])).normalized()
        rings, ln = [], [0.0]
        for i in range(n):
            if i:
                q = T[i - 1].rotation_difference(T[i])
                N = q @ N
                N = (N - T[i] * N.dot(T[i])).normalized()
                ln.append(ln[-1] + (P[i] - P[i - 1]).length)
            BN = T[i].cross(N)
            sa, sb = squash or (1, 1)
            rings.append([self._v(P[i] + (N * math.cos(2 * math.pi * k / seg) * sa + BN * math.sin(2 * math.pi * k / seg) * sb) * rs[i]) for k in range(seg)])
        total = ln[-1] + (P[0] - P[-1]).length
        g = draw(s, total)
        ln, total = [v * g for v in ln], total * g
        off = 0
        if closed:                       # untwist the last joint
            d = [(rings[0][k].co - rings[-1][0].co).length for k in range(seg)]
            off = d.index(min(d))
        for i in range(n if closed else n - 1):
            j = (i + 1) % n
            u0, u1 = ln[i], ln[j] if j else total
            sh = off if (closed and j == 0) else 0
            for k in range(seg):
                w0, w1 = 2 * math.pi * rs[i] * k / seg, 2 * math.pi * rs[i] * (k + 1) / seg
                self.face([rings[i][k], rings[i][(k + 1) % seg], rings[j][(k + 1 + sh) % seg], rings[j][(k + sh) % seg]], s,
                          [(u0, w0), (u0, w1), (u1, w1), (u1, w0)])
        if caps and not closed:
            self.face(rings[0][::-1], s)
            self.face(rings[-1], s)

    def ring(self, c, axis, R, r, s, seg=32, sub=10, squash=None, a0=0, a1=360):
        """A torus (or an arc of one) round `axis`."""
        with self.at(axis_z(c, axis)):
            full = abs(a1 - a0 - 360) < 1e-6
            seg = sides(seg, 8)
            n = seg if full else seg + 1
            pts = [(R * math.cos(math.radians(a0 + (a1 - a0) * i / seg)), R * math.sin(math.radians(a0 + (a1 - a0) * i / seg)), 0) for i in range(n)]
            self.tube(pts, r, s, sub, closed=full, squash=squash)

    def ball(self, c, r, s, seg=16):
        k = max(4, sides(seg) // 2)
        with self.at(move(*c)):
            self.lathe([(r * math.sin(math.pi * i / k), -r * math.cos(math.pi * i / k)) for i in range(k + 1)], s, seg)

    # -------------------------------------------------------------- a moulding: a section along a path in local XY
    def mould(self, section, path, s, closed=True, smooth=True, caps=True):
        """section [(out, up)] bottom to top (out = to the right of the way the path runs: outwards on a CCW loop),
        path [(x, y)]; s: a slot or one per step of the section."""
        P = [Vector(p) for p in path]
        n = len(P)
        rings, ln = [], [0.0]
        for i in range(n):
            a = P[i - 1] if (closed or i) else None
            b = P[(i + 1) % n] if (closed or i < n - 1) else None
            d0 = (P[i] - a).normalized() if a is not None else (b - P[i]).normalized()
            d1 = (b - P[i]).normalized() if b is not None else d0
            n0, n1 = Vector((d0.y, -d0.x)), Vector((d1.y, -d1.x))
            m = n0 + n1
            m = m.normalized() / max(.3, m.normalized().dot(n0)) if m.length > 1e-6 else n0
            if i:
                ln.append(ln[-1] + (P[i] - P[i - 1]).length)
            rings.append([self._v((P[i].x + m.x * o, P[i].y + m.y * o, u)) for o, u in section])
        total = ln[-1] + (P[0] - P[-1]).length
        run = [0.0]
        for j in range(1, len(section)):
            run.append(run[-1] + math.dist(section[j], section[j - 1]))
        for i in range(n if closed else n - 1):
            q = (i + 1) % n
            u0, u1 = ln[i], ln[q] if q else total
            for j in range(len(section) - 1):
                sl = s[j] if isinstance(s, (list, tuple)) else s
                g = draw(sl, total)
                self.face([rings[i][j], rings[q][j], rings[q][j + 1], rings[i][j + 1]], sl,
                          [(u0 * g, run[j]), (u1 * g, run[j]), (u1 * g, run[j + 1]), (u0 * g, run[j + 1])], not smooth)
        if caps and not closed:
            sl = s[0] if isinstance(s, (list, tuple)) else s
            self.face(rings[0][::-1], sl)
            self.face(rings[-1], sl)

    # -------------------------------------------------------------- chains
    def chain(self, p0, p1, s, pitch=.17, r=.022, sub=5, seg=10):
        """Oval links from p0 to p1, every other one turned a quarter."""
        p0, p1 = Vector(p0), Vector(p1)
        d = p1 - p0
        n = max(1, round(d.length / pitch))
        step = d.length / n
        half = step * .5 + r * 1.15
        w = step * .33
        base = along(p0, d)
        for i in range(n):
            with self.at(base @ move(step * (i + .5)) @ rot(90 * (i % 2) + 45, "X")):
                k = seg // 2
                pts = [((half - w) + w * math.sin(math.pi * j / (k - 1)), w * math.cos(math.pi * j / (k - 1)), 0) for j in range(k)]
                pts += [(-x, -y, 0) for x, y, _ in pts]
                self.tube(pts, r, s, sub, closed=True)

    # -------------------------------------------------------------- stones
    def hull(self, pts, s, flat=True):
        t = bmesh.new()
        for p in pts:
            t.verts.new(p)
        bmesh.ops.convex_hull(t, input=t.verts)
        bmesh.ops.dissolve_limit(t, angle_limit=math.radians(1.5), verts=t.verts, edges=t.edges)
        t.normal_update()
        c = sum((v.co for v in t.verts), Vector()) / max(1, len(t.verts))
        m = {v: self._v(v.co) for v in t.verts if v.link_faces}
        for f in t.faces:
            vs = list(f.verts)
            if f.normal.dot(f.calc_center_median() - c) < 0:
                vs.reverse()
            uv = None
            q = FACET.get(s)
            if q:
                n = f.normal
                a = max(range(3), key=lambda i: abs(n[i]))
                i, j = ((1, 2), (0, 2), (0, 1))[a]
                c0 = f.calc_center_median()
                ou, ov = (n.x * 3.7 + n.y * 1.9 + n.z * 2.3) % 1 * .8, (n.x * 1.3 - n.y * 2.9 + n.z * .7) % 1 * .8
                uv = [((v.co[i] - c0[i]) * q + ou, (v.co[j] - c0[j]) * q + ov) for v in vs]
            self.face([m[v] for v in vs], s, uv, flat)
        t.free()

    def gem(self, c, r, s, cut="round", n=8, squash=1.0, up=(0, 0, 1), h=1.0):
        """A cut stone, its girdle r wide at c: table, crown facets, girdle, pavilion."""
        with self.at(axis_z(c, up)):
            pts = []
            if cut == "round":
                for i in range(n):
                    a = 2 * math.pi * i / n
                    b = a + math.pi / n
                    pts += [(r * .56 * math.cos(b), r * .56 * math.sin(b) * squash, r * .42 * h),
                            (r * .82 * math.cos(a), r * .82 * math.sin(a) * squash, r * .26 * h),
                            (r * math.cos(b), r * math.sin(b) * squash, r * .04 * h), (r * math.cos(b), r * math.sin(b) * squash, -r * .04 * h),
                            (r * .99 * math.cos(a), r * .99 * math.sin(a) * squash, 0),
                            (r * .55 * math.cos(a), r * .55 * math.sin(a) * squash, -r * .44 * h)]
                pts.append((0, 0, -r * .82 * h))
            else:                        # step cut (emerald)
                for q, z in ((.62, .32), (.86, .18), (1, .03), (1, -.03), (.6, -.36), (.2, -.55)):
                    x, y = r * q, r * q * squash
                    k = min(x, y) * .35
                    pts += [(sx * (x - kx), sy * (y - ky), r * z * h) for sx in (-1, 1) for sy in (-1, 1) for kx, ky in ((k, 0), (0, k))]
            self.hull(pts, s)

    def crystal(self, p, d, r, length, s, rng, n=6, tip=.32, base=.72, blunt=False):
        """A raw point: an uneven six-sided shaft from p along d with a faceted, off-centre tip. blunt: a tumbled one, its
        tip and foot broken back in two steps."""
        with self.at(axis_z(p, d) @ rot(rng.uniform(0, 60))):
            ph = [2 * math.pi * (i + rng.uniform(-.09, .09)) / n for i in range(n)]
            q = [rng.uniform(.90, 1.06) for _ in ph]
            pts = [(r * base * q[i] * math.cos(a), r * base * q[i] * math.sin(a), 0) for i, a in enumerate(ph)]
            pts += [(r * q[i] * math.cos(a), r * q[i] * math.sin(a), length * (1 - tip) * rng.uniform(.95, 1.04)) for i, a in enumerate(ph)]
            if blunt:
                pts += [(r * .60 * q[i] * math.cos(a), r * .60 * q[i] * math.sin(a), length * (1 - tip * rng.uniform(.30, .36))) for i, a in enumerate(ph)]
            e = rng.uniform(0, 6.283)                       # the tip: a short chisel edge, not a needle
            for sg in (-1, 1):
                pts.append((r * (.08 + sg * (.18 if blunt else .10)) * math.cos(e), r * (.08 + sg * (.18 if blunt else .10)) * math.sin(e), length * (1 - .02 * (sg > 0))))
            self.hull(pts, s)

    def boulder(self, c, size, s, rng, n=22, turn=None):
        """A broken lump: the hull of points on an uneven ball."""
        m = move(*c) @ (turn or rot(rng.uniform(0, 360)))
        with self.at(m):
            pts = []
            for i in range(n):
                z = 1 - 2 * (i + .5) / n
                a = i * 2.39996 + rng.uniform(-.3, .3)
                q = math.sqrt(1 - z * z)
                k = rng.uniform(.8, 1.1)
                pts.append((q * math.cos(a) * k * size[0] * .5, q * math.sin(a) * k * size[1] * .5, z * k * size[2] * .5))
            self.hull(pts, s)

    # -------------------------------------------------------------- out
    def finish(self, name):
        """The bmesh -> a mesh: box-projected metre UVs where none, sharp edges, weighted normals baked."""
        bm = self.bm
        # every closed piece faces outwards, whichever way its path ran (Unity draws front faces only)
        left, closed = set(bm.verts), []
        while left:
            todo, seen = [left.pop()], []
            while todo:
                v = todo.pop()
                seen.append(v)
                for e in v.link_edges:
                    o = e.other_vert(v)
                    if o in left:
                        left.discard(o)
                        todo.append(o)
            fs = {f for v in seen for f in v.link_faces}
            if fs and all(len(e.link_faces) == 2 for f in fs for e in f.edges):
                closed += fs
        bmesh.ops.recalc_face_normals(bm, faces=closed)
        bm.normal_update()
        for f in bm.faces:
            if not f[self.done]:
                n = f.normal
                a = max(range(3), key=lambda i: abs(n[i]))
                u, w = ((1, 2), (0, 2), (0, 1))[a]
                for l in f.loops:
                    l[self.uv].uv = (l.vert.co[u], l.vert.co[w])
        for f in bm.faces:
            k = METAL_UV.get(self.slots[f.material_index])
            if k:
                for l in f.loops:
                    u, w = l[self.uv].uv
                    l[self.uv].uv = (u * k[0] + k[2], w * k[1])
        for e in bm.edges:
            lf = e.link_faces
            if len(lf) != 2 or not lf[0].smooth or not lf[1].smooth or lf[0].material_index != lf[1].material_index:
                e.smooth = False
            elif lf[0].normal.angle(lf[1].normal, 0) > math.radians(48):
                e.smooth = False
        bm.faces.layers.int.remove(self.done)
        me = bpy.data.meshes.new(name)
        bm.to_mesh(me)
        bm.free()
        for s in self.slots:
            me.materials.append(slot(s))
        tmp = bpy.data.objects.new("tmp", me)
        bpy.context.scene.collection.objects.link(tmp)
        w = tmp.modifiers.new("w", "WEIGHTED_NORMAL")
        w.keep_sharp = True
        w.weight = 90
        dg = bpy.context.evaluated_depsgraph_get()
        out = bpy.data.meshes.new_from_object(tmp.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
        bpy.data.objects.remove(tmp)
        bpy.data.meshes.remove(me)
        out.name = name
        return out

    def object(self, name, col=None, matrix=None):
        ob = bpy.data.objects.new(name, self.finish(name))
        (col or bpy.context.scene.collection).objects.link(ob)
        if matrix is not None:
            ob.matrix_world = matrix
        return ob


def collapse(me, ratio, angle=40):
    """me with ratio of its triangles, shaded anew by angle (its old corner normals smear on a collapsed skin). For the far
    halves only: close by, the collapsed edges show on gold."""
    sc = bpy.context.scene.collection
    ob = bpy.data.objects.new("collapse", me)
    sc.objects.link(ob)
    d = ob.modifiers.new("d", "DECIMATE")
    d.ratio = ratio
    dg = bpy.context.evaluated_depsgraph_get()
    new = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    bpy.data.objects.remove(ob)
    a = new.attributes.get("custom_normal")
    if a:
        new.attributes.remove(a)
    new.shade_smooth()
    new.set_sharp_from_angle(angle=math.radians(angle))
    name = me.name
    bpy.data.meshes.remove(me)
    new.name = name
    return new


def tri_count(me):
    return sum(len(p.vertices) - 2 for p in me.polygons)


# ------------------------------------------------------------------ pictures

def sheet(name):
    for f in sorted(os.listdir(REFS)):
        if f.startswith("JW_" + name + "_") and f.endswith(".png"):
            return os.path.join(REFS, f)
    raise FileNotFoundError(name)


def crop(png, box, out_png):
    import numpy as np
    im = bpy.data.images.load(png)
    w, h = im.size
    px = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)[::-1]
    x0, y0, x1, y1 = box
    c = np.ascontiguousarray(px[y0:y1, x0:x1][::-1])
    o = bpy.data.images.new(os.path.basename(out_png), x1 - x0, y1 - y0, alpha=True)
    o.pixels.foreach_set(c.ravel())
    o.filepath_raw = out_png
    o.file_format = "PNG"
    os.makedirs(os.path.dirname(out_png), exist_ok=True)
    o.save()
    bpy.data.images.remove(o)
    bpy.data.images.remove(im)
    return out_png


def neutral_light(sc, world=1.0, key=1.35, fill=.5):
    """The sheets' product studio: a warm room with a bright strip for the metals to reflect, whites staying under 1."""
    nt = sc.world.node_tree
    ramp = next((n for n in nt.nodes if n.type == "VALTORGB"), None)
    if ramp is not None:
        el = ramp.color_ramp.elements
        while len(el) > 2:
            el.remove(el[-1])
        stops = [(.0, (.36, .26, .16)), (.42, (.44, .33, .22)), (.50, (.95, .80, .60)), (.58, (.56, .47, .37)), (.66, (1.55, 1.40, 1.18)),
                 (.76, (1.55, 1.40, 1.18)), (.84, (.60, .54, .48)), (1.0, (.80, .74, .68))]
        el[0].position, el[0].color = stops[0][0], (*stops[0][1], 1)
        el[1].position, el[1].color = stops[-1][0], (*stops[-1][1], 1)
        for q, c in stops[1:-1]:
            e = el.new(q)
            e.color = (*c, 1)
    next(n for n in nt.nodes if n.type == "BACKGROUND").inputs[1].default_value = world
    mix = next((n for n in nt.nodes if n.type in ("MIX_RGB", "MIX")), None)
    if mix is not None:
        try:
            mix.inputs[2].default_value = (1 / world,) * 3 + (1,)
        except Exception:
            pass
    for n, e, c in (("pg key", key, (.88, .95, 1.0)), ("pg fill", fill, (.88, .95, 1.0))):
        o = bpy.data.objects.get(n)
        if o:
            o.data.energy, o.data.color = e, c
            o.data.angle = math.radians(6)
