"""Hand-built zone-1 assets that skip the AI 3D kit: A14 merlon, A09 crate, A13 knee brace, A11 stall ladder,
A02 hay rack (TRELLIS made a 29-million-face straw shape that stalled its CPU texture bake), and - taken out of the GPU
queue on 12-12 (user "응 그렇게 해") - A08 barrel, A06 water trough, A07 mounting block, A10 hay heap.

Run with Blender in the background, CPU only (the GPU is busy with 3D generation):

    set CUDA_VISIBLE_DEVICES=
    blender -b --factory-startup --python build_simple.py [-- --only A14,A09 --preview 1]

First run `python make_textures.py` (Pillow) for simple/textures/*.png.

Each asset is written like a local-3D kit result, so z1_rules.py loads it the same way:
    ../../../Models/Z1/<name>/<name>.glb, <name>.fbx, textures/*.png, <name>_preview.jpg, <name>_report.json, CHOSEN.txt
Convention (same as the kit): metres, origin at the bottom centre, X = width, Y = depth with the front at -Y, Z up.
Blender's default FBX export turns that into Unity's +Z front (checked by importing a kit FBX back: front at -Y).
The bounding box of every asset is exactly the size in NOTES.md section 3, so the rules' 'box' fit is a no-op.

Shapes follow the pictures in Docs/PawnRush/ConceptArt/KnightStablesAssets/Z1_gate_stalls_loft/Z1_A*.png:
big forms only (blocks, boards, iron plates), bevelled edges, a few hundred triangles each.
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
TEX = os.path.join(HERE, 'textures')
MODELS = os.path.normpath(os.path.join(HERE, '..', '..', '..', 'Models', 'Z1'))

NAMES = {
    'A14': 'Z1_A14_merlon',
    'A09': 'Z1_A09_crate',
    'A13': 'Z1_A13_knee_brace',
    'A11': 'Z1_A11_stall_ladder',
    'A02': 'Z1_A02_hay_rack',
    'A06': 'Z1_A06_water_trough',
    'A07': 'Z1_A07_mounting_block',
    'A08': 'Z1_A08_barrel',
    'A10': 'Z1_A10_hay_heap',
}
SIZE = {  # width X, depth Y, height Z (NOTES.md section 3; A11 depth = the rules' placeholder .25 with wall brackets)
    'A14': (1.0, .5, .7),
    'A09': (.9, .9, .9),
    'A13': (1.6, .3, 1.2),
    'A11': (.8, .25, 4.2),
    'A02': (1.4, .35, 1.0),
    'A06': (3.0, 1.0, .9),
    'A07': (1.2, 1.2, .8),
    'A08': (.8, .8, 1.0),
    'A10': (6.0, 3.2, 2.4),   # the landing judgment under a hatch (PitX1 - PitX0, 2 PitHalf, StallHay)
}


# ---------------------------------------------------------------- materials

def material(kind):
    m = bpy.data.materials.get('z1_simple_' + kind)
    if m:
        return m
    m = bpy.data.materials.new('z1_simple_' + kind)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes['Principled BSDF']
    img = bpy.data.images.load(os.path.join(TEX, 'z1_simple_%s.png' % kind), check_existing=True)
    tx = nt.nodes.new('ShaderNodeTexImage')
    tx.image = img
    nt.links.new(tx.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value = {'wood': .72, 'wood_in': .8, 'stone': .88, 'iron': .45, 'hay': .9}[kind]
    bsdf.inputs['Metallic'].default_value = {'wood': 0.0, 'wood_in': 0.0, 'stone': 0.0, 'iron': .7, 'hay': 0.0}[kind]
    return m


# ---------------------------------------------------------------- parts

class Part:
    """One box-like piece: a bmesh cube scaled to size, bevelled, given metre UVs with U along its long side."""

    def __init__(self, bm_all, mats):
        self.bm = bm_all
        self.mats = mats

    def box(self, size, centre, kind, bevel=.02, segs=1, rot=None, jitter=0.0, seed=0):
        sx, sy, sz = size
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        for v in bm.verts:
            v.co = Vector((v.co.x * sx, v.co.y * sy, v.co.z * sz))
        if bevel > 0:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(bevel, .45 * min(size)), segments=segs,
                            profile=.5, affect='EDGES', clamp_overlap=True)
        if jitter > 0:
            rnd = random.Random(seed)
            for v in bm.verts:
                v.co += Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(0, 1) if v.co.z < 0 else rnd.uniform(-1, 1))) * jitter
        # Metre UVs on each face's dominant plane, U along the part's longer in-plane side (wood grain follows boards).
        uv = bm.loops.layers.uv.new('UVMap')
        for f in bm.faces:
            n = f.normal
            ax = max(range(3), key=lambda i: abs(n[i]))
            a, b = [i for i in range(3) if i != ax]
            if size[b] > size[a]:
                a, b = b, a
            for lp in f.loops:
                lp[uv].uv = (lp.vert.co[a] + 7.3 * seed, lp.vert.co[b] + 3.1 * seed)
        m = Matrix.Translation(Vector(centre))
        if rot is not None:
            m = m @ rot
        bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
        mi = self.mats.index(kind)
        for f in bm.faces:
            f.material_index = mi
        me = bpy.data.meshes.new('tmp')
        bm.to_mesh(me)
        bm.free()
        self.bm.from_mesh(me)
        bpy.data.meshes.remove(me)

    def cyl(self, r, length, centre, axis, kind, segs=8, seed=0):
        """A round rung along `axis` ('X')."""
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r, radius2=r, depth=length)
        uv = bm.loops.layers.uv.new('UVMap')
        for f in bm.faces:
            for lp in f.loops:
                co = lp.vert.co
                lp[uv].uv = (co.z + seed * 1.7, math.atan2(co.y, co.x) * r + seed * .37)
        rot = Matrix.Rotation(math.pi / 2, 4, 'Y') if axis == 'X' else Matrix.Identity(4)
        bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(centre)) @ rot, verts=bm.verts)
        mi = self.mats.index(kind)
        for f in bm.faces:
            f.material_index = mi
        me = bpy.data.meshes.new('tmp')
        bm.to_mesh(me)
        bm.free()
        self.bm.from_mesh(me)
        bpy.data.meshes.remove(me)

    def merge(self, bm, kind):
        """Add a finished bmesh piece (it already has its 'UVMap' layer) under material `kind`; frees it."""
        mi = self.mats.index(kind)
        for f in bm.faces:
            f.material_index = mi
        me = bpy.data.meshes.new('tmp')
        bm.to_mesh(me)
        bm.free()
        self.bm.from_mesh(me)
        bpy.data.meshes.remove(me)


# ---------------------------------------------------------------- the assets

def merlon(p):
    """Two cream stones stacked, chipped by bevel and a little jitter (picture: two rounded blocks)."""
    w, d, h = SIZE['A14']
    lo = h * .5
    p.box((w, d, lo - .004), (0, 0, lo * .5), 'stone', bevel=.06, segs=2, jitter=.008, seed=1)
    p.box((w - .03, d - .02, h - lo - .004), (0, 0, lo + (h - lo) * .5), 'stone', bevel=.08, segs=2, jitter=.008, seed=2)


def crate(p):
    """Honey board box with corner posts, top and bottom rails and dark iron corner caps (picture A09)."""
    s = SIZE['A09'][0]
    r = .11          # post and rail section
    ins = .035       # boards sit this far in from the frame
    core = s - 2 * ins
    # Board core: three stacked courses with thin seams.
    ch = (s - 2 * r) / 3
    for i in range(3):
        z = r + ch * (i + .5)
        p.box((core, core, ch - .012), (0, 0, z), 'wood', bevel=.012, seed=3 + i)
    p.box((core, core, r), (0, 0, r * .5), 'wood', bevel=.01, seed=6)
    p.box((core, core, r), (0, 0, s - r * .5 - .02), 'wood', bevel=.01, seed=7)  # lid sits a little below the rails
    half = s * .5 - r * .5
    # Vertical corner posts.
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.box((r, r, s), (sx * half, sy * half, s * .5), 'wood', bevel=.015, seed=8 + sx + 2 * sy)
    # Top and bottom rails, four sides each.
    for z in (r * .5, s - r * .5):
        for sy in (-1, 1):
            p.box((s - 2 * r, r, r), (0, sy * half, z), 'wood', bevel=.015, seed=12)
        for sx in (-1, 1):
            p.box((r, s - 2 * r, r), (sx * half, 0, z), 'wood', bevel=.015, seed=13)
    # Iron corner caps, a hair proud of the frame so they read as plates.
    c = .2
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (0, 1):
                p.box((c, c, c), (sx * (s * .5 - c * .5 + .004), sy * (s * .5 - c * .5 + .004),
                                  c * .5 - .004 + sz * (s - c + .008)), 'iron', bevel=.02)
    # Diagonal-free: the picture's front shows plain boards between the frame.


def knee_brace(p):
    """Post head, a short beam across the top and two diagonal braces, with an iron strap (picture A13).
    Bottom of the post and both beam ends are cut flat (handoff 6-2) so the rule timbers meet them cleanly."""
    w, d, h = SIZE['A13']
    b = .3                    # beam and post section
    p.box((w, d, b), (0, 0, h - b * .5), 'wood', bevel=.025, seed=20)
    p.box((b * .9, d * .9, h - b), (0, 0, (h - b) * .5), 'wood', bevel=.02, seed=21)
    # Diagonals: from the post at z = .3 to under the beam at x = +-.62.
    bw, bd = .17, d * .7
    for sx in (-1, 1):
        a = Vector((sx * b * .4, 0, .32))
        e = Vector((sx * .66, 0, h - b + .02))
        mid = (a + e) * .5
        L = (e - a).length + .06
        ang = math.atan2(e.z - a.z, e.x - a.x)
        rot = Matrix.Rotation(-ang, 4, 'Y')
        p.box((L, bd, bw), tuple(mid), 'wood', bevel=.015, rot=rot, seed=22 + sx)
        # Iron plate at each end of the diagonal.
        p.box((.16, bd + .02, .12), (sx * .66, 0, h - b - .05), 'iron', bevel=.01)
        p.box((.03, .16, .2), (sx * (b * .45 + .01), -d * .46 + .08, .4), 'iron', bevel=.008)
    # Strap over the beam-post joint (front, top and back).
    p.box((.3, d + .02, b + .02), (0, 0, h - b * .5), 'iron', bevel=.012)


def ladder(p):
    """Two honey rails and round rungs, iron brackets top and bottom reaching back to the wall (picture A11)."""
    w, d, h = SIZE['A11']
    r = .11
    rail_y = -d * .5 + r * .5            # rails at the front of the box
    for sx in (-1, 1):
        p.box((r, r, h), (sx * (w * .5 - r * .5), rail_y, h * .5), 'wood', bevel=.02, seed=30 + sx)
    n = 11
    for i in range(n):
        z = .3 + i * (h - .6) / (n - 1)
        p.cyl(.032, w - 2 * r + .04, (0, rail_y, z), 'X', 'wood', seed=32 + i)
    # Brackets: an iron band round each rail plus an arm back to the wall plane (+Y face of the box).
    for z in (.35, h - .35):
        for sx in (-1, 1):
            x = sx * (w * .5 - r * .5)
            p.box((r + .02, r + .02, .1), (x, rail_y, z), 'iron', bevel=.01)
            arm = d - r
            p.box((.05, arm, .06), (x, rail_y + r * .5 + arm * .5, z), 'iron', bevel=.008)


def hay_rack(p):
    """A wooden trough hung on the stall's back wall, front slats, a rounded heap of hay, two iron hanging plates
    (picture A02). The back (+Y) is flat against the wall; the plates stand up behind the trough to the full 1.0 m.
    No two boards share a face plane (shared planes rendered as black seams), so each piece sits a few mm in or out."""
    w, d, h = SIZE['A02']
    body = .62                       # trough height
    yb, yf = d * .5 - .05, -d * .5   # back plane of the trough, front face
    inner = w - 2 * .06
    dep = yb - yf
    # Back board, floor and ends (all tucked under the rim).
    p.box((inner, .04, body - .1), (0, yb - .025, (body - .1) * .5 + .02), 'wood', bevel=.01, seed=40)
    p.box((inner, dep - .07, .05), (0, (yb + yf) * .5, .1), 'wood', bevel=.01, seed=41)
    for sx in (-1, 1):
        p.box((.06, dep - .012, body - .07), (sx * (w * .5 - .03), (yb + yf) * .5, (body - .07) * .5), 'wood',
              bevel=.012, seed=42 + sx)
    # Front: a backing board, five upright slats, a bottom rail and a top rim standing a little proud.
    p.box((inner - .01, .02, body - .22), (0, yf + .06, body * .5), 'wood', bevel=.005, seed=45)
    for i in range(5):
        x = (i - 2) * inner / 5.2
        p.box((.13, .04, body - .22), (x, yf + .032, body * .5), 'wood', bevel=.012, seed=46 + i)
    p.box((w + .01, .075, .1), (0, yf + .0325, .05), 'wood', bevel=.015, seed=52)
    p.box((w + .02, .09, .1), (0, yf + .04, body - .045), 'wood', bevel=.015, seed=53)
    p.box((w - .004, .06, .09), (0, yb - .03, body - .05), 'wood', bevel=.012, seed=54)
    for sx in (-1, 1):
        p.box((.085, dep - .1, .085), (sx * (w * .5 - .04), (yb + yf) * .5 + .005, body - .048), 'wood', bevel=.012,
              seed=55)
    # Hay heaped well above the rim.
    p.box((inner - .06, dep - .12, .46), (0, (yb + yf) * .5 + .01, body - .05), 'hay', bevel=.17, segs=3,
          jitter=.02, seed=60)
    # Iron hanging plates on the back, up to the full height.
    for sx in (-1, 1):
        p.box((.12, .05, .5), (sx * .45, d * .5 - .025, h - .25), 'iron', bevel=.012)


def ring_piece(rings, closed_ends, uv_of):
    """A bmesh from rings of points (each ring a list of Vectors, same count, going round); quads between neighbours.
    `closed_ends` adds an n-gon on the first and last ring. `uv_of(ring_index, point_index, point)` gives each corner's UV."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new('UVMap')
    vs = [[bm.verts.new(pt) for pt in ring] for ring in rings]
    n = len(rings[0])
    for k in range(len(rings) - 1):
        for i in range(n):
            i2 = (i + 1) % n
            f = bm.faces.new((vs[k][i], vs[k][i2], vs[k + 1][i2], vs[k + 1][i]))
            for lp, (kk, ii) in zip(f.loops, ((k, i), (k, i2), (k + 1, i2), (k + 1, i))):
                # the wrap edge gets U past the end instead of back at 0, so the seam does not smear the texture
                lp[uv].uv = uv_of(kk, n if (ii == 0 and i == n - 1) else ii, rings[kk][ii])
    if closed_ends:
        for k in (0, len(rings) - 1):
            f = bm.faces.new(vs[k])
            for lp, ii in zip(f.loops, range(n)):
                lp[uv].uv = (rings[k][ii].x, rings[k][ii].y)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def barrel(p):
    """Fourteen bulging staves with seams between them, a lid sunk in the rim and two iron hoops with round rivets
    (picture A08). Width 0.8 at the rivets, ends 0.84 of the bulge."""
    w, d, h = SIZE['A08']
    r_mid, r_end = .37, .31

    def r(z):
        return r_end + (r_mid - r_end) * math.sin(math.pi * z / h)

    n, rows, t, gap = 14, 6, .045, .005
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        rings = []
        for k in range(rows + 1):
            z = h * k / rows
            R = r(z)
            g = gap / R
            rings.append([Vector((math.cos(a) * rad, math.sin(a) * rad, z))
                          for rad, a in ((R, a0 + g), (R, a1 - g), (R - t, a1 - g), (R - t, a0 + g))])
        # Each stave: rings of 4 corners (a box bent along the bulge). U up the stave (grain), V across it.
        bm = ring_piece(rings, True, lambda k, j, pt, i=i: (pt.z + .37 * i, (j % 2) * .16 + .9 * i))
        p.merge(bm, 'wood')
    # Lid: a disc sunk 4 cm below the rim, plank grain along X.
    lid = bmesh.new()
    bmesh.ops.create_cone(lid, cap_ends=True, segments=16, radius1=r(h) - t + .006, radius2=r(h) - t + .006, depth=.03)
    uv = lid.loops.layers.uv.new('UVMap')
    for f in lid.faces:
        for lp in f.loops:
            lp[uv].uv = (lp.vert.co.x + 3.3, lp.vert.co.y + 1.1)
    bmesh.ops.translate(lid, verts=lid.verts, vec=(0, 0, h - .055))
    p.merge(lid, 'wood')
    # Hoops and rivets (picture: the upper hoop 0.3 below the top, the lower one 0.22 above the ground).
    m = 28
    for zc in (.22, .7):
        rings = []
        for rad_off, z in ((.012, zc - .045), (.012, zc + .045), (-.01, zc + .045), (-.01, zc - .045)):
            rings.append([Vector((math.cos(2 * math.pi * j / m) * (r(z) + rad_off),
                                  math.sin(2 * math.pi * j / m) * (r(z) + rad_off), z)) for j in range(m)])
        rings.append(rings[0])
        hoop = ring_piece(rings[:4] + [[v_.copy() for v_ in rings[0]]], False,
                          lambda k, j, pt: (j * 2 * math.pi / m * .4, pt.z * 2 + k * .05))
        bmesh.ops.remove_doubles(hoop, verts=hoop.verts, dist=1e-5)
        p.merge(hoop, 'iron')
        for j in range(7):
            a = 2 * math.pi * (j + .5) / 7
            R = r(zc) + .012 + .012
            p.box((.026, .045, .045), (math.cos(a) * R, math.sin(a) * R, zc), 'iron', bevel=.016, segs=2,
                  rot=Matrix.Rotation(a, 4, 'Z'))


def trough(p):
    """An open honey-board trough on two cross feet, round-topped corner posts a little taller than the boards, dark
    boards inside, two iron straps on each long side folding over the rim (picture A06). Long along X."""
    w, d, h = SIZE['A06']
    post, wall = .18, .07
    z0, z1 = .1, h - .06                  # the boards' bottom and top
    ch = (z1 - z0) / 4
    # Feet, across the trough under the boards.
    for sx in (-1, 1):
        p.box((.24, d - .06, z0 + .02), (sx * .95, 0, (z0 + .02) * .5), 'wood', bevel=.02, seed=70 + sx)
    # Corner posts.
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.box((post, post, h - .03), (sx * (w - post) * .5, sy * (d - post) * .5, .03 + (h - .03) * .5), 'wood',
                  bevel=.045, segs=2, seed=73 + sx + 2 * sy)
    # Board courses: long sides and ends, each course a separate board with a small seam.
    L, E = w - 2 * post + .02, d - 2 * post + .02
    for c in range(4):
        z = z0 + ch * (c + .5)
        for sy in (-1, 1):
            p.box((L, wall, ch - .014), (0, sy * (d * .5 - wall * .5 - .04), z), 'wood', bevel=.018, seed=80 + c + 4 * sy)
        for sx in (-1, 1):
            p.box((wall, E, ch - .014), (sx * (w * .5 - wall * .5 - .015), 0, z), 'wood', bevel=.018, seed=90 + c + 4 * sx)
    # Inside: dark lining boards and the floor (the water face is Unity's, U6 in NOTES).
    inx, iny = w * .5 - wall - .015, d * .5 - wall - .04
    for sy in (-1, 1):
        p.box((2 * inx - .02, .02, z1 - z0 - .02), (0, sy * (iny - .012), (z0 + z1) * .5), 'wood_in', bevel=.005, seed=100 + sy)
    for sx in (-1, 1):
        p.box((.02, 2 * iny - .02, z1 - z0 - .02), (sx * (inx - .012), 0, (z0 + z1) * .5), 'wood_in', bevel=.005, seed=103 + sx)
    p.box((2 * inx - .03, 2 * iny - .03, .04), (0, 0, z0 + .04), 'wood_in', bevel=.005, seed=106)
    # Iron straps: outside face, over the rim, a short tongue inside; three rivets on the outside.
    for sx in (-1, 1):
        x = sx * .78
        for sy in (-1, 1):
            yo = sy * (d * .5 - .04 + .011)     # on the boards' face, which sits 4 cm inside the posts
            p.box((.17, .022, z1 - z0 + .02), (x, yo, (z0 + z1) * .5 + .01), 'iron', bevel=.008)
            p.box((.17, wall + .05, .022), (x, sy * (d * .5 - wall * .5 - .035), z1 + .011), 'iron', bevel=.008)
            p.box((.17, .022, .22), (x, sy * (iny - .03), z1 - .1), 'iron', bevel=.008)
            for zr in (.26, .5, .74):
                p.box((.045, .03, .045), (x, yo + sy * .013, zr), 'iron', bevel=.016, segs=2)


def mounting_block(p):
    """Cream stone cubes, three across and three deep: two courses at the back, one at the front, so the low step
    faces the front (-Y) (picture A07)."""
    w, d, h = SIZE['A07']
    s = w / 3
    k = 0
    for iy, y in enumerate((-s, 0.0, s)):
        for course in range(1 if iy == 0 else 2):
            for x in (-s, 0.0, s):
                k += 1
                p.box((s - .012, s - .012, h * .5 - .012), (x, y, h * .25 + course * h * .5), 'stone',
                      bevel=.06, segs=2, jitter=.006, seed=110 + k)


def hay_heap(p):
    """A loose loaf of hay, squarish in plan and rounded over the top, with wavy grooves running round it (picture A10).
    Built at exactly 6.0 x 3.2 x 2.4, the landing judgment's box."""
    w, d, h = SIZE['A10']
    rnd = random.Random(70)
    ph = [rnd.uniform(0, 2 * math.pi) for _ in range(4)]
    nu, nv = 44, 26
    rings = []
    for j in range(nv):
        t = j / nv * math.pi * .5                        # 0 at the ground, towards pi/2 at the crown
        c, s_ = math.cos(t), math.sin(t)
        rs, zz = c ** (2 / 3.2), s_ ** (2 / 2.4)        # super-ellipse: steep, soft sides, a broad top
        ring = []
        for i in range(nu):
            a = 2 * math.pi * i / nu
            ca, sa = math.cos(a), math.sin(a)
            x = math.copysign(abs(ca) ** (2 / 2.8), ca)
            y = math.copysign(abs(sa) ** (2 / 2.8), sa)
            fade = math.sin(min(1.0, zz * 3.0) * math.pi * .5) * (1 - zz ** 4)   # no waves at the foot or the crown
            # bands round the heap (picture: layered hay), gently wavering along the way, plus a slow lumpiness
            wave = .04 * math.sin(2 * math.pi * (3.0 * zz + .12 * math.sin(2 * a + ph[0]) + .05 * math.sin(5 * a + ph[1]))) \
                + .025 * math.sin(3 * a + ph[2]) * math.sin(math.pi * zz)
            k = 1 + wave * fade
            ring.append(Vector((x * w * .5 * rs * k, y * d * .5 * rs * k, h * zz)))
        rings.append(ring)
    mid = (w + d) * .25
    # The hay texture's straws run along its V: V round the heap, U up it, so the straws lie round like the bands.
    bm = ring_piece(rings, True, lambda k, j, pt: (pt.z * .5, j * 2 * math.pi / nu * mid * .5))
    # Close the crown: a centre vertex over the last ring.
    top = bm.verts.new((0, 0, h))
    bm.verts.ensure_lookup_table()
    last = [v_ for v_ in bm.verts if abs(v_.co.z - rings[-1][0].z) < 1e-6 and v_ is not top]
    last.sort(key=lambda v_: math.atan2(v_.co.y, v_.co.x))
    for f in [f for f in bm.faces if len(f.verts) == nu and all(abs(v_.co.z - rings[-1][0].z) < 1e-6 for v_ in f.verts)]:
        bm.faces.remove(f)
    uvl = bm.loops.layers.uv['UVMap']
    for i in range(nu):
        f = bm.faces.new((last[i], last[(i + 1) % nu], top))
        for lp in f.loops:
            lp[uvl].uv = (lp.vert.co.x * .5, lp.vert.co.y * .5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    # Fit the waves back into the exact box (they push the sides out a few cm).
    lo = Vector([min(v_.co[i] for v_ in bm.verts) for i in range(3)])
    hi = Vector([max(v_.co[i] for v_ in bm.verts) for i in range(3)])
    for v_ in bm.verts:
        v_.co = Vector(((v_.co.x - (lo.x + hi.x) * .5) * w / (hi.x - lo.x),
                        (v_.co.y - (lo.y + hi.y) * .5) * d / (hi.y - lo.y), (v_.co.z - lo.z) * h / (hi.z - lo.z)))
    p.merge(bm, 'hay')


BUILD = {'A14': (merlon, ['stone']), 'A09': (crate, ['wood', 'iron']),
         'A13': (knee_brace, ['wood', 'iron']), 'A11': (ladder, ['wood', 'iron']),
         'A02': (hay_rack, ['wood', 'iron', 'hay']),
         'A08': (barrel, ['wood', 'iron']), 'A06': (trough, ['wood', 'wood_in', 'iron']),
         'A07': (mounting_block, ['stone']), 'A10': (hay_heap, ['hay'])}
SMOOTH = {'A10'}   # the heap is shaded smooth; the rest keep flat faces like the kit's low-poly look


# ---------------------------------------------------------------- build, export, preview

def build(key):
    fn, kinds = BUILD[key]
    bm = bmesh.new()
    p = Part(bm, kinds)
    fn(p)
    name = NAMES[key]
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    for k in kinds:
        me.materials.append(material(k))
    for poly in me.polygons:
        poly.use_smooth = key in SMOOTH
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
        f = 'z1_simple_%s.png' % k
        shutil.copy(os.path.join(TEX, f), os.path.join(out, 'textures', f))
        img = bpy.data.images[f]
        img.filepath = os.path.join(out, 'textures', f)
    for o in bpy.context.scene.objects:
        o.select_set(o == ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.gltf(filepath=os.path.join(out, name + '.glb'), export_format='GLB', use_selection=True,
                              export_apply=True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, name + '.fbx'), use_selection=True, path_mode='RELATIVE',
                             apply_scale_options='FBX_SCALE_UNITS', mesh_smooth_type='FACE')
    me = ob.data
    tris = sum(len(pl.vertices) - 2 for pl in me.polygons)
    bb = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    dims = [round(max(v[i] for v in bb) - min(v[i] for v in bb), 3) for i in range(3)]
    rep = {'asset': name, 'made_by': 'Rules/Z1/simple/build_simple.py (hand-built, no AI 3D)', 'triangles': tris,
           'size_xyz_m': dims, 'target_size_m': SIZE[key], 'min_z': round(min(v.z for v in bb), 4),
           'textures': ['textures/z1_simple_%s.png' % k for k in kinds],
           'convention': 'origin bottom centre, front -Y in Blender = +Z in Unity, metres'}
    with open(os.path.join(out, name + '_report.json'), 'w', encoding='utf-8') as f:
        json.dump(rep, f, indent=2)
    with open(os.path.join(out, 'CHOSEN.txt'), 'w', encoding='utf-8') as f:
        f.write('hand-built (build_simple.py)\n')
    print('  built', name, rep)
    return out


def preview(ob, key, out):
    """A 3/4 front view and a back view side by side, Cycles on the CPU."""
    sc = bpy.context.scene
    for o in list(sc.objects):
        if o != ob and o.type == 'MESH' and not o.name.startswith('pv_'):
            o.hide_render = True
    ob.hide_render = False
    if 'pv_ground' not in bpy.data.objects:
        bpy.ops.mesh.primitive_plane_add(size=40)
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
    sc.cycles.samples = 32
    sc.cycles.use_denoising = True
    sc.render.resolution_x = sc.render.resolution_y = 600
    cam = bpy.data.objects['pv_cam']
    w, d, h = SIZE[key]
    rad = max(w, d, h) * 1.25 + .4
    centre = Vector((0, 0, h * .5))
    shots = []
    for i, az in enumerate((-35, 145)):
        a = math.radians(az)
        cam.location = centre + Vector((math.sin(a) * rad, -math.cos(a) * rad, rad * .45))
        cam.rotation_euler = (centre - cam.location).to_track_quat('-Z', 'Y').to_euler()
        cam.data.lens = 50
        f = os.path.join(out, '_pv%d.png' % i)
        sc.render.filepath = f
        bpy.ops.render.render(write_still=True)
        shots.append(f)
    a, b = [bpy.data.images.load(f) for f in shots]
    W = 600
    res = bpy.data.images.new('pv_sheet', W * 2, W)
    px = list(a.pixels[:])
    pb = list(b.pixels[:])
    sheet = [0.0] * (W * 2 * W * 4)
    for y in range(W):
        sheet[(y * 2 * W) * 4:(y * 2 * W + W) * 4] = px[y * W * 4:(y + 1) * W * 4]
        sheet[(y * 2 * W + W) * 4:(y * 2 * W + 2 * W) * 4] = pb[y * W * 4:(y + 1) * W * 4]
    res.pixels[:] = sheet
    res.filepath_raw = os.path.join(out, NAMES[key] + '_preview.jpg')
    res.file_format = 'JPEG'
    res.save()
    for f in shots:
        os.remove(f)


def main():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    opts = dict(zip(a[::2], a[1::2]))
    keys = opts.get('--only', 'A14,A09,A13,A11,A02,A08,A06,A07,A10').split(',')
    want_preview = opts.get('--preview', '1') == '1'
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for key in keys:
        ob = build(key)
        out = export(ob, key)
        if want_preview:
            preview(ob, key, out)


if __name__ == '__main__':
    main()
