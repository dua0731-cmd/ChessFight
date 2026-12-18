"""Blender-built zone-1 assets of the flag drill yard (user 12-12 "간단한 건 블렌더 복잡한건 3d로"): A01 barracks gate,
A02 arcade pillar, A03 arcade doorway, A04 balcony brackets, A05 archery butt, A06 weapon rack, A08 mast foot,
A09 mast finial, A10 halyard block, A12 locker fence bay. (A07, A11, A13, A14, A15 go through the local 3D kit.)

Run with Blender in the background, CPU only (the GPU belongs to the 3D queue):

    blender -b --factory-startup --python build_z1.py [-- --only A01,A05 --preview 1]

First run make_textures.py (Pillow) for _build/textures/*.png.

Each asset is written beside this folder like a kit result, so Rules/Z1/z1_rules.py loads it the same way:
    ../<name>/<name>.fbx, textures/*.png, <name>_preview.jpg, <name>_report.json, <name>.json (the rules' fix values),
    MADE_BY.txt
Convention (as the kit and the knight stables' build_simple.py): metres, origin at the bottom centre, X = width,
Y = depth with the front at -Y, Z up. Sizes are NOTES.md section 3 (Z1_parade_forest) and the builder's constants.
Shapes follow the pictures Docs/PawnRush/ConceptArt/FlagDrillYardAssets/Z1_parade_forest/Z1_A*.png: big forms only
(blocks, boards, iron plates, gilt rings), bevelled edges, a few hundred to a few thousand triangles each.
"""
import json
import math
import os
import random
import shutil
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import masonry  # noqa: E402  (every stone its own rounded block, as the sheet; shared with the rules' walls)
TEX = os.path.join(HERE, 'textures')
MODELS = os.path.normpath(os.path.join(HERE, '..'))

NAMES = {
    'A01': 'Z1_A01_barracks_gate', 'A02': 'Z1_A02_arcade_pillar', 'A03': 'Z1_A03_arcade_doorway',
    'A04': 'Z1_A04_instructor_balcony', 'A05': 'Z1_A05_archery_butt', 'A06': 'Z1_A06_weapon_rack',
    'A08': 'Z1_A08_mast_foot', 'A09': 'Z1_A09_mast_finial', 'A10': 'Z1_A10_halyard_block', 'A12': 'Z1_A12_locker_fence_bay',
    'MER': 'Z1_merlon_sheet',      # not an A-numbered asset: the walls' merlon in the sheet's plinth block (R02)
    'SHF': 'Z1_mast_shaft',        # not A-numbered: the mast's shaft between A08 and A09 (R04; R1080 12-13)
}
SIZE = {  # width X, depth Y, height Z (NOTES.md section 3; A04 = the brackets and slab only, its rail is Z3_A06)
    'A01': (14.2, 1.2, 8.0), 'A02': (.6, .6, 4.5), 'A03': (6.0, .6, 4.0), 'A04': (2.6, 1.8, 1.2), 'A05': (1.8, 1.0, 2.2),
    'A06': (5.0, .6, 1.6), 'A08': (1.4, 1.4, 2.1), 'A09': (.8, .8, 1.4), 'A10': (.3, .3, .35), 'A12': (5.0, .6, 2.2),
    'MER': (1.0, .5, .7), 'SHF': (.77, .77, 13.0),
}
TILE = {'stone': 2.0}          # metres per texture tile (default 1)
# The stone pieces wear the sheet's own wall (user 12-12: "다른 벽들도 시트처럼 맞춰"): wall_from_sheet.py cuts the
# ashlar courses ('wall') and the plinth course ('wallbase') out of ref2; one tile covers WALL_TILES metres. Their UVs
# are laid after the piece is placed, so a piece's courses line up with its neighbours'.
with open(os.path.join(HERE, 'wall_tiles.json'), encoding='utf-8') as _f:
    WALL_TILES = json.load(_f)
SHEET = ('wall', 'wallbase')
ROUGH = {'wall': .7, 'wallbase': .7, 'stone': .55, 'mortar': .95, 'wood': .65, 'mast': .5, 'gold': .3, 'iron': .45, 'target': .9, 'shadow': .95}
METAL = {'gold': .85, 'iron': .7}
GRAIN = ('wood', 'mast')       # U along the piece's long side


# ---------------------------------------------------------------- materials

def material(kind):
    m = bpy.data.materials.get('fdy_z1_' + kind)
    if m:
        return m
    m = bpy.data.materials.new('fdy_z1_' + kind)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes['Principled BSDF']
    img = bpy.data.images.load(os.path.join(TEX, 'fdy_z1_%s.png' % kind), check_existing=True)
    tx = nt.nodes.new('ShaderNodeTexImage')
    tx.image = img
    nt.links.new(tx.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value = ROUGH[kind]
    bsdf.inputs['Metallic'].default_value = METAL.get(kind, 0.0)
    if kind in SHEET:           # the normal map made from the picture's light: joints read as grooves
        nimg = bpy.data.images.load(os.path.join(TEX, 'fdy_z1_%s_n.png' % kind), check_existing=True)
        nimg.colorspace_settings.name = 'Non-Color'
        nt_ = nt.nodes.new('ShaderNodeTexImage')
        nt_.image = nimg
        nm = nt.nodes.new('ShaderNodeNormalMap')
        nt.links.new(nt_.outputs['Color'], nm.inputs['Color'])
        nt.links.new(nm.outputs['Normal'], bsdf.inputs['Normal'])
    return m


def sheet_uv(bm, kind):
    """Placed-piece metre UVs over one wall tile: walls run U along the face, V up (courses level); tops get the
    tile's width both ways."""
    tw, th = WALL_TILES[kind]
    uv = bm.loops.layers.uv.get('UVMap') or bm.loops.layers.uv.new('UVMap')
    for f in bm.faces:
        n = f.normal
        for lp in f.loops:
            c = lp.vert.co
            if abs(n.z) >= max(abs(n.x), abs(n.y)):
                lp[uv].uv = (c.x / tw, c.y / tw)
            elif abs(n.x) > abs(n.y):
                lp[uv].uv = ((c.y if n.x > 0 else -c.y) / tw, c.z / th)
            else:
                lp[uv].uv = ((-c.x if n.y > 0 else c.x) / tw, c.z / th)


# ---------------------------------------------------------------- parts

def planar_uv(bm, kind, dims):
    """Metre UVs on each face's dominant plane. Stone: courses horizontal (V up on walls). Wood and mast: U along the
    piece's longest in-plane side so the grain follows boards and poles."""
    t = TILE.get(kind, 1.0)
    uv = bm.loops.layers.uv.get('UVMap') or bm.loops.layers.uv.new('UVMap')
    for f in bm.faces:
        n = f.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        a, b = [i for i in range(3) if i != ax]          # (x, z) on a Y face, (y, z) on an X face, (x, y) on a Z face
        if kind in GRAIN and dims[b] > dims[a]:
            a, b = b, a
        for lp in f.loops:
            lp[uv].uv = (lp.vert.co[a] / t, lp.vert.co[b] / t)


class Part:
    def __init__(self, bm_all, mats):
        self.bm = bm_all
        self.mats = mats

    def merge(self, bm, kind, matrix=None, smooth=False):
        if matrix is not None:
            bmesh.ops.transform(bm, matrix=matrix, verts=bm.verts)
        if kind in SHEET:
            bm.normal_update()
            sheet_uv(bm, kind)
        mi = self.mats.index(kind)
        for f in bm.faces:
            f.material_index = mi
            f.smooth = smooth
        me = bpy.data.meshes.new('tmp')
        bm.to_mesh(me)
        bm.free()
        self.bm.from_mesh(me)
        bpy.data.meshes.remove(me)

    def box(self, size, centre, kind, bevel=.02, rot=None):
        sx, sy, sz = size
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        for v in bm.verts:
            v.co = Vector((v.co.x * sx, v.co.y * sy, v.co.z * sz))
        if bevel > 0:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(bevel, .4 * min(size)), segments=1, profile=.5,
                            affect='EDGES', clamp_overlap=True)
        bm.normal_update()
        planar_uv(bm, kind, size)
        m = Matrix.Translation(Vector(centre))
        if rot is not None:
            m = m @ rot
        self.merge(bm, kind, m)

    def span(self, a, b, section, kind, bevel=.015):
        """A square timber from point a to point b (its section (w, d) across)."""
        a, b = Vector(a), Vector(b)
        d = b - a
        rot = d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        L = d.length
        for v in bm.verts:
            v.co = Vector((v.co.x * section[0], v.co.y * section[1], v.co.z * L))
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1, profile=.5, affect='EDGES', clamp_overlap=True)
        bm.normal_update()
        planar_uv(bm, kind, (section[0], section[1], L))
        self.merge(bm, kind, Matrix.Translation((a + b) / 2) @ rot)

    def cyl(self, r, h, centre, kind, axis='Z', segs=24, r2=None, caps=None):
        """A cylinder (or cone, r2) along axis; caps = a material for both caps with a 0..1 face UV (the target)."""
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r, radius2=r if r2 is None else r2, depth=h)
        bm.normal_update()
        uv = bm.loops.layers.uv.new('UVMap')
        cap_faces = []
        rr = max(r, r2 or 0)
        for f in bm.faces:
            if abs(f.normal.z) > .9:
                cap_faces.append(f)
                for lp in f.loops:
                    co = lp.vert.co
                    lp[uv].uv = ((co.x / (2 * rr) + .5), (co.y / (2 * rr) + .5)) if caps else (co.x, co.y)
            else:
                for lp in f.loops:
                    co = lp.vert.co
                    ang = math.atan2(co.y, co.x) * r
                    lp[uv].uv = (co.z, ang) if kind in GRAIN else (ang / TILE.get(kind, 1.0), co.z / TILE.get(kind, 1.0))
        rot = {'Z': Matrix.Identity(4), 'X': Matrix.Rotation(math.pi / 2, 4, 'Y'), 'Y': Matrix.Rotation(math.pi / 2, 4, 'X')}[axis]
        mi = self.mats.index(kind)
        bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(centre)) @ rot, verts=bm.verts)
        for f in bm.faces:
            f.material_index = mi
            f.smooth = f not in cap_faces
        if caps:
            ci = self.mats.index(caps)
            for f in cap_faces:
                f.material_index = ci
        me = bpy.data.meshes.new('tmp')
        bm.to_mesh(me)
        bm.free()
        self.bm.from_mesh(me)
        bpy.data.meshes.remove(me)

    def sphere(self, r, centre, kind):
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=14, radius=r)
        bm.normal_update()
        planar_uv(bm, kind, (r, r, r))
        self.merge(bm, kind, Matrix.Translation(Vector(centre)), smooth=True)

    def stones(self, along, w, depth, u0, u1, v0, v1, rnd, **kw):
        """Separate rounded stones over a face (masonry.face), on a mortar core the caller builds."""
        return masonry.face(self.bm, self.mats.index('stone'), along, w, depth, u0, u1, v0, v1, rnd, **kw)

    def rstone(self, size, centre, rnd, bevel=.07):
        """One rounded stone with its own tone."""
        masonry.stone(self.bm, self.mats.index('stone'), size, centre, rnd, bevel)

    def prism(self, poly, a0, a1, kind, plane='XZ', bevel=0.0, rnd=None):
        """A convex polygon (2D points, counter-clockwise or not) in plane XZ or YZ, extruded along Y or X from a0 to a1;
        bevel > 0 rounds its edges like the stones (and rnd gives it its own tone)."""
        bm = bmesh.new()

        def p3(u, v, w):
            return Vector((u, w, v)) if plane == 'XZ' else Vector((w, u, v))
        front = [bm.verts.new(p3(u, v, a0)) for u, v in poly]
        back = [bm.verts.new(p3(u, v, a1)) for u, v in poly]
        bm.faces.new(front)
        bm.faces.new(list(reversed(back)))
        n = len(poly)
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((front[i], front[j], back[j], back[i]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        if bevel > 0:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=3, profile=.5, affect='EDGES', clamp_overlap=True)
        bm.normal_update()
        us, vs = [p[0] for p in poly], [p[1] for p in poly]
        dims = (max(us) - min(us), abs(a1 - a0), max(vs) - min(vs)) if plane == 'XZ' else (abs(a1 - a0), max(us) - min(us), max(vs) - min(vs))
        if kind == 'stone' and rnd is not None:
            masonry.planar_uv(bm, (rnd.random(), rnd.random()))
        else:
            planar_uv(bm, kind, dims)
        self.merge(bm, kind, smooth=bevel > 0)


# ---------------------------------------------------------------- the assets

def gate(p):
    """Two posts on a plinth course, the lintel band with a keystone, a string course and six merlons (picture A01), in
    the sheet's wall: ashlar courses on the faces, the big plinth blocks for the foot, string course, merlons and
    keystone. The opening is the C#'s 12 x 6 (posts x +-6.0 .. 7.1, lintel from 6.0)."""
    W, D, H = SIZE['A01']
    d, post = 1.0, (W - 12.0) / 2
    for s in (-1, 1):
        x = s * (6.0 + post / 2)
        p.box((post + .08, d + .1, .85), (x, 0, .425), 'wallbase', bevel=.04)
        # 3 cm proud of the rules' passage walls on both open sides: a face flush with theirs renders black in Cycles
        p.box((post + .06, d + .06, 6.0 - .85), (x, 0, .85 + (6.0 - .85) / 2), 'wall', bevel=.03)
    p.box((W, d, 1.3), (0, 0, 6.65), 'wall', bevel=.03)
    p.box((W, d + .16, .18), (0, 0, 7.39), 'wallbase', bevel=.04)                     # string course
    for i in range(6):
        p.box((post - .04, d - .02, H - 7.48), (-6.55 + 2.62 * i, 0, (7.48 + H) / 2), 'wallbase', bevel=.06)
    p.prism([(-.42, 6.02), (.42, 6.02), (.58, 7.18), (-.58, 7.18)], -D / 2 - .02, D / 2 + .02, 'wallbase', bevel=.04)


def pillar(p):
    """A plinth block, an ashlar shaft, a two-step capital (picture A02), in the sheet's wall."""
    w, d, h = SIZE['A02']
    p.box((w, d, .35), (0, 0, .175), 'wallbase', bevel=.03)
    p.box((.48, .48, h - .75), (0, 0, .35 + (h - .75) / 2), 'wall', bevel=.02)
    p.box((.54, .54, .15), (0, 0, h - .4 + .075), 'wallbase', bevel=.025)
    p.box((w, d, .25), (0, 0, h - .125), 'wallbase', bevel=.03)


def doorway(p):
    """An ashlar wall with a round arch (span 4.4, crown 2.8 as the C#'s 4.4 x 2.8 opening), a ring of big voussoirs with
    a keystone, a coping course and a dark back (picture A03), in the sheet's wall."""
    W, D, H = SIZE['A03']
    R, spring, wd = 2.2, .6, .5
    top = H - .45
    for s in (-1, 1):
        p.box(((W - 2 * R) / 2, wd, top), (s * (R + (W - 2 * R) / 4), 0, top / 2), 'wall', bevel=.02)
    n = 24
    for i in range(n):          # the wall over the arch: thin slices whose foot follows the circle
        x0, x1 = -R + 2 * R * i / n, -R + 2 * R * (i + 1) / n
        a0, a1 = spring + math.sqrt(max(0.0, R * R - x0 * x0)), spring + math.sqrt(max(0.0, R * R - x1 * x1))
        p.prism([(x0, a0), (x1, a1), (x1, top), (x0, top)], -wd / 2, wd / 2, 'wall')
    p.box((W, D, .45), (0, 0, H - .225), 'wallbase', bevel=.04)                        # coping
    m, gap = 11, .018
    for k in range(m):          # voussoirs, the middle one (keystone) reaching higher
        t0, t1 = math.pi * k / m + gap, math.pi * (k + 1) / m - gap
        ro = R + (.68 if k == m // 2 else .5)
        pts = [(R * math.cos(t), spring + R * math.sin(t)) for t in (t0, t1)]
        pts += [(ro * math.cos(t), spring + ro * math.sin(t)) for t in (t1, t0)]
        p.prism(pts, -D / 2 - .04, D / 2 + .04, 'wallbase', bevel=.035)
    p.box((2 * R, .04, spring + R), (0, wd / 2 - .03, (spring + R) / 2), 'shadow', bevel=0)


def balcony(p):
    """The slab and its two stepped corbels only (DECISIONS.md: the rail is zone 3's balustrade), in the sheet's plinth
    blocks. The wall face is at y +0.4: the slab runs 0.5 into the wall (it sticks out 1.3 m, the C#'s plate
    x -36.5 .. -34.7 from the face -36)."""
    W, D, H = SIZE['A04']
    p.box((W, D, .3), (0, 0, H - .15), 'wallbase', bevel=.04)
    p.box((W, .12, .12), (0, -D / 2 + .06, H - .36), 'wallbase', bevel=.02)          # a lip under the slab's front edge
    prof = [(.4, 0.0), (.1, 0.0), (-.35, .45), (-.65, H - .3), (.4, H - .3)]       # (y, z), convex
    for s in (-1, 1):
        x = s * (W / 2 - .35)
        p.prism(prof, x - .16, x + .16, 'wallbase', plane='YZ', bevel=.03)
        p.box((.38, .5, .12), (x, .15, .06), 'wallbase', bevel=.02)                   # corbel foot


def butt(p):
    """A straw butt in a gilt rim on an easel: two splayed front legs, a back leg, a crossbar with iron plates
    (picture A05). Face centre 1.3 (the C# picture: 1.0 over the platform - no collider)."""
    W, D, H = SIZE['A05']
    cy, cz = -.2, H - .9
    p.cyl(.9, .28, (0, cy, cz), 'gold', axis='Y', segs=40)
    p.cyl(.8, .31, (0, cy, cz), 'gold', axis='Y', segs=40, caps='target')
    for k in range(12):         # studs on the rim
        a = 2 * math.pi * k / 12
        p.box((.06, .06, .06), (.85 * math.cos(a), cy - .15, cz + .85 * math.sin(a)), 'iron', bevel=.01)
    for s in (-1, 1):
        p.span((s * .82, -.3, 0), (s * .5, .02, cz), (.12, .12), 'wood')
        p.box((.16, .14, .2), (s * .68, -.14, .55), 'iron', bevel=.015)
    p.box((1.5, .1, .14), (0, -.14, .55), 'wood', bevel=.015)
    p.box((.5, .2, .1), (0, cy, cz - .86), 'wood', bevel=.015)                     # cradle under the rim
    p.span((0, .44, 0), (0, .02, cz + .45), (.12, .12), 'wood')


def rack(p):
    """Two posts on feet, a bottom and a top rail, eight spears with iron tips, iron corner plates (picture A06)."""
    W, D, H = SIZE['A06']
    x = W / 2 - .08
    for s in (-1, 1):
        p.box((.16, .16, 1.35), (s * x, 0, .675), 'wood', bevel=.02)
        p.box((.18, D, .12), (s * x, 0, .06), 'wood', bevel=.02)
        for z in (.3, 1.15):
            p.box((.2, .18, .22), (s * (x - .1), 0, z), 'iron', bevel=.015)
    p.box((W - .32, .14, .2), (0, 0, .3), 'wood', bevel=.02)
    p.box((W - .32, .12, .14), (0, 0, 1.15), 'wood', bevel=.02)
    for i in range(8):
        sx = -1.75 + .5 * i
        p.cyl(.035, 1.2, (sx, 0, .3 + .6), 'wood', segs=10)
        p.cyl(.045, .12, (sx, 0, 1.54), 'iron', segs=10, r2=.012)
        p.cyl(.05, .04, (sx, 0, 1.47), 'iron', segs=10)


def mast_foot(p):
    """A cream block plinth with a step, an iron ring with studs, the copper-brown mast stub (Ø 0.7, the C#'s MastR),
    a cleat (picture A08)."""
    w, d, h = SIZE['A08']
    p.box((w, d, .55), (0, 0, .275), 'wallbase', bevel=.05)                         # the plinth block
    p.box((1.15, 1.15, .15), (0, 0, .625), 'wallbase', bevel=.03)
    p.cyl(.35, h - .7, (0, 0, .7 + (h - .7) / 2), 'mast', segs=24)
    p.cyl(.47, .26, (0, 0, .83), 'iron', segs=24)
    for k in range(8):
        a = 2 * math.pi * k / 8 + math.pi / 8
        p.box((.07, .07, .07), (.47 * math.cos(a), .47 * math.sin(a), .83), 'iron', bevel=.01)
    p.box((.05, .1, .3), (.37, 0, 1.6), 'iron', bevel=.01)                         # the cleat on the mast
    p.box((.08, .1, .05), (.41, 0, 1.74), 'iron', bevel=.01)
    p.box((.08, .1, .05), (.41, 0, 1.46), 'iron', bevel=.01)


def mast_finial(p):
    """The mast's top: stub, a gilt collar with studs, a neck and the gilt ball (top 16.5 in place), a small sheave
    for the halyard (picture A09)."""
    w, d, h = SIZE['A09']
    p.cyl(.35, .78, (0, 0, .39), 'mast', segs=24)
    p.cyl(.4, .18, (0, 0, .81), 'gold', segs=24)
    for k in range(8):
        a = 2 * math.pi * k / 8
        p.box((.05, .05, .05), (.4 * math.cos(a), .4 * math.sin(a), .81), 'gold', bevel=.008)
    p.cyl(.14, .08, (0, 0, .94), 'gold', segs=16)
    p.sphere(.25, (0, 0, h - .25), 'gold')
    p.box((.05, .1, .16), (.375, 0, .5), 'iron', bevel=.01)
    p.cyl(.06, .04, (.39, 0, .44), 'iron', axis='X', segs=12)


def halyard_block(p):
    """An iron frame round a wooden sheave (its axle front to back), a shackle on top, a wall plate at the back that goes
    against the mast (picture A10)."""
    w, d, h = SIZE['A10']
    p.box((w, .04, h - .03), (0, d / 2 - .02, (h - .03) / 2), 'iron', bevel=.008)      # wall plate (the mast side)
    for k in (-1, 1):
        p.box((.04, .04, .04), (k * .11, d / 2 - .045, .06), 'iron', bevel=.006)        # bolt heads
        p.box((.04, .04, .04), (k * .11, d / 2 - .045, h - .1), 'iron', bevel=.006)
    fy = -.04
    for s in (-1, 1):
        p.box((.04, .12, .24), (s * .11, fy, .14), 'iron', bevel=.008)
    p.box((.26, .12, .04), (0, fy, .02), 'iron', bevel=.008)
    p.box((.26, .12, .04), (0, fy, .27), 'iron', bevel=.008)
    p.cyl(.095, .07, (0, fy, .145), 'wood', axis='Y', segs=20)
    p.cyl(.025, .14, (0, fy, .145), 'gold', axis='Y', segs=10)
    p.box((.12, .04, .05), (0, fy, h - .025), 'iron', bevel=.008)                    # shackle
    p.box((.03, .04, .05), (-.045, fy, .31), 'iron', bevel=.006)
    p.box((.03, .04, .05), (.045, fy, .31), 'iron', bevel=.006)
    p.box((.06, .1, .05), (0, .07, .2), 'iron', bevel=.008)                          # arm to the plate


def fence_bay(p):
    """One 5 m bay of the flag lockers' rail: a block post at its -x end with a cap, three rails reaching to +x (cut flat
    to meet the next bay's post), iron brackets (picture A12). The C#'s 0.3 m rail collider stays as it is."""
    W, D, H = SIZE['A12']
    px = -W / 2 + .3
    p.box((.6, .6, .5), (px, 0, .25), 'wallbase', bevel=.03)                         # plinth block, ashlar shaft, cap
    p.box((.56, .56, H - .64), (px, 0, .5 + (H - .64) / 2), 'wall', bevel=.02)
    p.box((.6, D, .14), (px, 0, H - .07), 'wallbase', bevel=.03)
    for z in (.55, 1.2, 1.85):
        p.box((W - .6, .14, .16), ((px + .3 + W / 2) / 2, 0, z), 'wood', bevel=.02)
        p.box((.08, .2, .24), (px + .34, 0, z), 'iron', bevel=.01)


def merlon(p):
    """One merlon on the walls' top, as the sheet's: a single big plinth block (ref2's merlons)."""
    w, d, h = SIZE['MER']
    p.box((w, d, h), (0, 0, h / 2), 'wallbase', bevel=.05)


def mast_shaft(p):
    """R04 (R1080 12-13, the user: "구조적 모델링 할 거"): the mast's shaft from the top of A08's stub (2.1 in place) to the
    foot of A09 (15.1), the C#'s 0.7 across exactly (the collider stays the builder's 16 m cylinder), in A08's copper-brown
    mast with an iron collar over each joint and two slim iron bands up the pole, as FD_C1 / FD_C2's dark poles."""
    w, d, h = SIZE['SHF']
    p.cyl(.35, h, (0, 0, h / 2), 'mast', segs=24)
    for z0, hh, r in ((0.0, .16, .385), (h - .16, .16, .385), (h / 3, .08, .368), (2 * h / 3, .08, .368)):
        p.cyl(r, hh, (0, 0, z0 + hh / 2), 'iron', segs=24)


BUILD = {
    'A01': (gate, ['wall', 'wallbase']), 'A02': (pillar, ['wall', 'wallbase']), 'A03': (doorway, ['wall', 'wallbase', 'shadow']),
    'A04': (balcony, ['wallbase']),
    'A05': (butt, ['gold', 'target', 'iron', 'wood']), 'A06': (rack, ['wood', 'iron']),
    'A08': (mast_foot, ['wallbase', 'mast', 'iron']), 'A09': (mast_finial, ['mast', 'gold', 'iron']),
    'A10': (halyard_block, ['iron', 'wood', 'gold']), 'A12': (fence_bay, ['wall', 'wallbase', 'wood', 'iron']),
    'MER': (merlon, ['wallbase']), 'SHF': (mast_shaft, ['mast', 'iron']),
}


def build(key):
    fn, kinds = BUILD[key]
    bm = bmesh.new()
    fn(Part(bm, kinds))
    name = NAMES[key]
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    for k in kinds:
        me.materials.append(material(k))
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def export(ob, key):
    name = NAMES[key]
    out = os.path.join(MODELS, name)
    if os.path.isdir(out):
        shutil.rmtree(out)
    os.makedirs(os.path.join(out, 'textures'))
    kinds = BUILD[key][1]
    for k in kinds:
        for f in ['fdy_z1_%s.png' % k] + (['fdy_z1_%s_n.png' % k] if k in SHEET else []):
            shutil.copy(os.path.join(TEX, f), os.path.join(out, 'textures', f))
            bpy.data.images[f].filepath = os.path.join(out, 'textures', f)
    for o in bpy.context.scene.objects:
        o.select_set(o == ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, name + '.fbx'), use_selection=True, path_mode='RELATIVE',
                             apply_scale_options='FBX_SCALE_UNITS', mesh_smooth_type='FACE')
    me = ob.data
    tris = sum(len(pl.vertices) - 2 for pl in me.polygons)
    bb = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    dims = [round(max(v[i] for v in bb) - min(v[i] for v in bb), 3) for i in range(3)]
    rep = {'asset': name, 'made_by': 'Models/Z1/_build/build_z1.py (Blender, no AI 3D; user 12-12)', 'triangles': tris,
           'size_xyz_m': dims, 'target_size_m': SIZE[key], 'min_z': round(min(v.z for v in bb), 4),
           'textures': ['textures/fdy_z1_%s.png' % k for k in kinds] + ['textures/fdy_z1_%s_n.png' % k for k in kinds if k in SHEET],
           'convention': 'origin bottom centre, front -Y in Blender = +Z in Unity, metres'}
    with open(os.path.join(out, name + '_report.json'), 'w', encoding='utf-8') as f:
        json.dump(rep, f, indent=2)
    fix = {'made_by': 'blender', 'source': 'Models/Z1/_build/build_z1.py', 'fit': 'height', 'turn': 0.0,
           'note': 'built to the NOTES.md section 3 size; the rules scale it to the stand-in height (about 1.0)'}
    with open(os.path.join(out, name + '.json'), 'w', encoding='utf-8') as f:
        json.dump(fix, f, indent=1)
    with open(os.path.join(out, 'MADE_BY.txt'), 'w', encoding='utf-8') as f:
        f.write('Blender-built by ../_build/build_z1.py (%s), textures from ../_build/make_textures.py\n' % key)
    print('  built', name, rep['triangles'], 'tris', dims)
    return out


def preview(ob, key, out):
    """A 3/4 front view and a back view side by side, Cycles on the CPU."""
    sc = bpy.context.scene
    for o in sc.objects:
        if o.type == 'MESH' and not o.name.startswith('pv_'):
            o.hide_render = o != ob
    if 'pv_ground' not in bpy.data.objects:
        bpy.ops.mesh.primitive_plane_add(size=60)
        g = bpy.context.active_object
        g.name = 'pv_ground'
        gm = bpy.data.materials.new('pv_ground')
        gm.use_nodes = True
        gm.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.82, .82, .84, 1)
        g.data.materials.append(gm)
        sun = bpy.data.objects.new('pv_sun', bpy.data.lights.new('pv_sun', 'SUN'))
        sun.data.energy = 3.5
        sun.rotation_euler = (math.radians(50), 0, math.radians(-35))
        sc.collection.objects.link(sun)
        cam = bpy.data.objects.new('pv_cam', bpy.data.cameras.new('pv_cam'))
        sc.collection.objects.link(cam)
        sc.camera = cam
        w = bpy.data.worlds.new('pv_world')
        w.use_nodes = True
        w.node_tree.nodes['Background'].inputs['Color'].default_value = (.75, .8, .88, 1)
        w.node_tree.nodes['Background'].inputs['Strength'].default_value = .9
        sc.world = w
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 24
    sc.cycles.use_denoising = True
    sc.view_settings.view_transform = 'Standard'
    W = 500
    sc.render.resolution_x = sc.render.resolution_y = W
    cam = bpy.data.objects['pv_cam']
    w, d, h = SIZE[key]
    rad = max(w, d, h) * 1.35 + .3
    centre = Vector((0, 0, h * .5))
    shots = []
    for i, az in enumerate((-35, 150)):
        a = math.radians(az)
        cam.location = centre + Vector((math.sin(a) * rad, -math.cos(a) * rad, rad * .4))
        cam.rotation_euler = (centre - cam.location).to_track_quat('-Z', 'Y').to_euler()
        cam.data.lens = 50
        cam.data.clip_end = 500
        f = os.path.join(out, '_pv%d.png' % i)
        sc.render.filepath = f
        bpy.ops.render.render(write_still=True)
        shots.append(f)
    a, b = [bpy.data.images.load(f) for f in shots]
    pa, pb = list(a.pixels[:]), list(b.pixels[:])
    sheet = [0.0] * (W * 2 * W * 4)
    for y in range(W):
        sheet[(y * 2 * W) * 4:(y * 2 * W + W) * 4] = pa[y * W * 4:(y + 1) * W * 4]
        sheet[(y * 2 * W + W) * 4:(y * 2 * W + 2 * W) * 4] = pb[y * W * 4:(y + 1) * W * 4]
    res = bpy.data.images.new('pv_sheet_' + key, W * 2, W)
    res.pixels[:] = sheet
    res.filepath_raw = os.path.join(out, NAMES[key] + '_preview.jpg')
    res.file_format = 'JPEG'
    res.save()
    for img in (a, b):
        bpy.data.images.remove(img)
    for f in shots:
        os.remove(f)


def main():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    opts = dict(zip(a[::2], a[1::2]))
    # R1080 12-17: the mast (A08, SHF, A09) is mast_sheet.py's now - left out of a full run so the old copper mast
    # with the stone plinth and the gilt ball does not come back; --only A08 still builds the old one on purpose
    keys = opts.get('--only', ','.join(k for k in BUILD if k not in ('A08', 'A09', 'SHF'))).split(',')
    want_preview = opts.get('--preview', '1') == '1'
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for key in keys:
        ob = build(key)
        out = export(ob, key)
        if want_preview:
            preview(ob, key, out)


if __name__ == '__main__':
    main()
