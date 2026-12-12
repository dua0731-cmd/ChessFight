"""Zone 2 of the knight stables - the rules: dimensions, placing and repeating only, from z2_numbers.py.

Builds in Blender the rule-made parts of the training ring (beat 3), the forge stair and the forge roof (beat 4), and a
stand-in box for every AI-3D asset (named by its asset number, e.g. Z2_A01_training_chess_knight.01) to swap for the
model when it exists. What a part is and why: Docs/PawnRush/ConceptArt/KnightStablesAssets/Z2_ring_forge/NOTES.md.

  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python z2_rules.py --
        [--out <dir>] [--res 1280x720] [--samples 24] [--views ring,roof,stair,top] [--save 1] [--no-render 1]

CPU only (Cycles on the CPU; no GPU is asked for). No fire, sparks, smoke or cloth: those are Unity code.
Rules never move the way: a part with a judgment box keeps that box's size and sits on it (art 1 - 2 cm proud).
The game's frame (x east, y up, z north) becomes Blender's (x, z, y). Seeded, so the same numbers give the same scene.
Writes <out>/z2_placements.json (rule counts and every stand-in: asset, foot, front, fit box) and the previews.
"""
import os
import sys
import json
import math
import random
import bpy
import bmesh
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import z2_numbers as N   # noqa: E402

SEED = 1211
PICTURES = 'Docs/PawnRush/ConceptArt/KnightStablesAssets/'

MATS = {   # base colour, roughness (the sheet's palette: cream stone, honey timber, dark iron, slate blue)
    'stone': ('#e3d6bf', 0.8), 'stone2': ('#d6c7ad', 0.8), 'pad': ('#cfc6b4', 0.85), 'wall': ('#dccfb9', 0.85),
    'wood': ('#b27a43', 0.7), 'wood2': ('#9b6638', 0.7), 'iron': ('#3f4248', 0.45),
    'sand': ('#e4cfa3', 0.95), 'mud': ('#6e5236', 0.9), 'yard': ('#d9ccb4', 0.9), 'gutter': ('#8f8679', 0.8),
    'slate': ('#4a5a7e', 0.6), 'slate2': ('#3f4e70', 0.6), 'placeholder': ('#c25cf0', 0.5),
}


# ---------------------------------------------------------------- small helpers (game frame)

def G(x, y, z):
    return Vector((x, y, z))


def to_blender(p):
    return Vector((p.x, p.z, p.y))


class Mesh:
    """Boxes and prisms gathered per material, written as one object per (rule, material)."""

    def __init__(self):
        self.parts = {}

    def _add(self, mat, verts, faces):
        vs, fs = self.parts.setdefault(mat, ([], []))
        base = len(vs)
        vs.extend(verts)
        fs.extend([tuple(base + i for i in f) for f in faces])

    def box(self, mat, c, ax, ay, az):
        """A box at centre c with half-extent vectors ax, ay, az."""
        v = [c + sx * ax + sy * ay + sz * az for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)]
        self._add(mat, v, [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)])

    def aabb(self, mat, x0, x1, y0, y1, z0, z1):
        self.box(mat, G((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), G((x1 - x0) / 2, 0, 0), G(0, (y1 - y0) / 2, 0), G(0, 0, (z1 - z0) / 2))

    def beam(self, mat, a, b, width, height, up=G(0, 1, 0)):
        """A beam from a to b (centre line), width across, height along up."""
        d = b - a
        side = d.cross(up).normalized()
        upn = side.cross(d).normalized()
        self.box(mat, (a + b) / 2, d / 2, upn * height / 2, side * width / 2)

    def prism(self, mat, outline, y0, y1):
        """A vertical prism over a convex outline [(x, z), ...] from y0 to y1."""
        n = len(outline)
        v = [G(x, y0, z) for x, z in outline] + [G(x, y1, z) for x, z in outline]
        faces = [tuple(range(n)), tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
        self._add(mat, v, faces)

    def cylinder(self, mat, foot, radius, height, seg=12):
        self.prism(mat, [(foot.x + radius * math.cos(2 * math.pi * k / seg), foot.z + radius * math.sin(2 * math.pi * k / seg))
                         for k in range(seg)], foot.y, foot.y + height)

    def write(self, name, col, bevel=0.015):
        made = []
        for mat, (vs, fs) in self.parts.items():
            me = bpy.data.meshes.new(name + '_' + mat)
            bm = bmesh.new()
            bv = [bm.verts.new(to_blender(p)) for p in vs]
            for f in fs:
                try:
                    bm.faces.new([bv[i] for i in f])
                except ValueError:
                    pass
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            bm.to_mesh(me)
            bm.free()
            me.materials.append(material(mat))
            ob = bpy.data.objects.new(name + '_' + mat, me)
            col.objects.link(ob)
            if bevel:
                m = ob.modifiers.new('bevel', 'BEVEL')
                m.width, m.segments, m.limit_method = bevel, 1, 'ANGLE'
            made.append(ob)
        self.parts = {}
        return made


def material(key):
    name = 'Z2_' + key
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    h, rough = MATS[key]
    rgb = [int(h[i:i + 2], 16) / 255.0 for i in (1, 3, 5)]
    lin = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in rgb]
    bsdf = m.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Base Color'].default_value = (*lin, 1.0)
    bsdf.inputs['Roughness'].default_value = rough
    m.diffuse_color = (*lin, 1.0)
    return m


def collection(name, parent=None):
    c = bpy.data.collections.new(name)
    (parent or bpy.context.scene.collection).children.link(c)
    return c


def boarded_rail(m, a, b, y0, height, thick, post_step=2.0):
    """A solid timber rail along a horizontal line a -> b (x, z) over y0: posts, three boards, a cap, iron brackets.
    It fills the judgment block (thick x height) it dresses."""
    pa, pb = G(a[0], y0, a[1]), G(b[0], y0, b[1])
    d = pb - pa
    length = d.length
    u = d.normalized()
    side = G(-u.z, 0, u.x)
    n = max(1, math.ceil(length / post_step))
    for k in range(n + 1):
        p = pa + d * (k / n)
        m.box('wood2', p + G(0, height / 2 + 0.025, 0), u * 0.09, G(0, height / 2 + 0.025, 0), side * (thick / 2 + 0.03))
        m.box('iron', p + G(0, height - 0.15, 0), u * 0.11, G(0, 0.06, 0), side * (thick / 2 + 0.045))
    for i in range(3):
        yc = (i + 0.5) * (height - 0.08) / 3
        m.box('wood', (pa + pb) / 2 + G(0, yc, 0), u * length / 2, G(0, (height - 0.08) / 6 - 0.012, 0), side * (thick / 2 + 0.01))
    m.box('wood', (pa + pb) / 2 + G(0, height - 0.03, 0), u * (length / 2 + 0.05), G(0, 0.045, 0), side * (thick / 2 + 0.05))


def slope_up(d):
    """The unit normal of a slope along d (in the x-y plane), pointing up."""
    up = G(-d.y, d.x, 0).normalized()
    return -up if up.y < 0 else up


# ---------------------------------------------------------------- beat 3: the training ring

def on_ring(deg, y=0.0):
    a = math.radians(deg)
    return G(N.RING_X + N.RING_R * math.cos(a), y, N.RING_Z + N.RING_R * math.sin(a))


def rule_plinths(col):
    """R01 The knights' stepped plinths, exactly the judgment cylinders (step 3.6 x 0.5, top 2.6 to y 1.0), as stone
    wedges with an iron band; one object per knight (it leaps with its knight)."""
    for k, (x, z) in enumerate(N.PAD_NORTH):
        m = Mesh()
        for r, y0, y1, seg, mat in ((N.KN_STEP_D / 2, 0.0, N.KN_STEP, 16, 'stone'), (N.KN_TOP_D / 2, N.KN_STEP, N.KN_TOP, 12, 'stone2')):
            for i in range(seg):
                a0, a1 = 2 * math.pi * (i + 0.04) / seg, 2 * math.pi * (i + 0.96) / seg
                out = [(x + r * math.cos(a0 + (a1 - a0) * s / 3), z + r * math.sin(a0 + (a1 - a0) * s / 3)) for s in range(4)]
                m.prism(mat, [(x, z)] + out, y0, y1)
        rt = N.KN_TOP_D / 2 + 0.02
        for s in range(24):
            c0 = (math.cos(2 * math.pi * s / 24), math.sin(2 * math.pi * s / 24))
            c1 = (math.cos(2 * math.pi * (s + 1) / 24), math.sin(2 * math.pi * (s + 1) / 24))
            m.prism('iron', [(x + rt * c0[0], z + rt * c0[1]), (x + rt * c1[0], z + rt * c1[1]),
                             (x + (rt - 0.06) * c1[0], z + (rt - 0.06) * c1[1]), (x + (rt - 0.06) * c0[0], z + (rt - 0.06) * c0[1])],
                    N.KN_TOP - 0.14, N.KN_TOP - 0.02)
        m.write('Z2_R01_knight_plinth_%d' % (k + 1), col, bevel=0.01)
    return len(N.PAD_NORTH)


def rule_pads(col):
    """R02 The six 5 m landing pads, each four flagstones with 2 cm joints, 2 cm over the sand."""
    m = Mesh()
    for x, z in N.PAD_NORTH + N.PAD_SOUTH:
        for i in (-1, 1):
            for j in (-1, 1):
                m.box('pad', G(x + i * N.PAD / 4, 0.005, z + j * N.PAD / 4), G(N.PAD / 4 - 0.01, 0, 0), G(0, 0.015, 0), G(0, 0, N.PAD / 4 - 0.01))
    m.write('Z2_R02_landing_pads', col)
    return len(N.PAD_NORTH) + len(N.PAD_SOUTH)


def rule_ring_fence(col):
    """R03 The rail fence: two rails and a post per piece (at most 8 degrees), iron brackets; gates and the ditch left
    open. The game's NoClimb box stays (the fence is see-through in the art only)."""
    m = Mesh()
    pieces = 0
    for a0, a1 in N.FENCE_ARCS:
        n = max(1, math.ceil((a1 - a0) / N.FENCE_STEP_DEG))
        last = None
        for k in range(n):
            p, q = on_ring(a0 + (a1 - a0) * k / n), on_ring(a0 + (a1 - a0) * (k + 1) / n)
            mid = (p + q) / 2
            if N.DITCH_Z0 - 0.6 < mid.z < N.DITCH_Z1 + 0.6:
                last = None
                continue
            u = (q - p).normalized()
            side = G(-u.z, 0, u.x)
            for post in ((p, q) if last is None else (q,)):
                m.cylinder('wood2', post, 0.1, N.FENCE_H + 0.1, 10)
                for ry in (0.6, 1.3):
                    m.box('iron', post + G(0, ry, 0), u * 0.13, G(0, 0.11, 0), side * 0.13)
            for ry in (0.6, 1.3):
                m.box('wood', mid + G(0, ry, 0), (q - p) / 2, G(0, 0.09, 0), side * 0.06)
            last = q
            pieces += 1
    m.write('Z2_R03_ring_fence', col)
    return pieces


def arc_outline(a0, a1, steps=48):
    pts = [on_ring(a0 + (a1 - a0) * k / steps) for k in range(steps + 1)]
    return [(p.x, p.z) for p in pts]


def rule_ring_sand(col):
    """R04 The sand inside the fence on both banks, stopping 0.5 m short of the ditch's sides (KSB sheet sand)."""
    m = Mesh()
    s = math.degrees(math.asin((N.DITCH_Z0 - 0.5 - N.RING_Z) / N.RING_R))     # the south chord's angle (negative)
    t = math.degrees(math.asin((N.DITCH_Z1 + 0.5 - N.RING_Z) / N.RING_R))     # the north chord's
    m.prism('sand', arc_outline(180.0 - s, 360.0 + s), -0.02, 0.012)
    m.prism('sand', arc_outline(t, 180.0 - t), -0.02, 0.012)
    m.write('Z2_R04_ring_sand', col, bevel=0)


def rule_ditch(col):
    """R05 The mud ditch: plank walls on both sides (boards between posts every 2.4 m, iron straps), a mud floor.
    The judgment sides stay; the boards sit 1 cm in front of them."""
    m = Mesh()
    posts = []
    x = N.DITCH_X0 + 1.0
    while x < N.DITCH_X1:
        posts.append(x)
        x += N.DITCH_POST_STEP
    bays = [N.DITCH_X0] + posts + [N.DITCH_X1]
    for face_z, into in ((N.DITCH_Z1 - 0.05, -1.0), (N.DITCH_Z0 + 0.05, 1.0)):
        for b0, b1 in zip(bays[:-1], bays[1:]):
            for i in range(5):
                y0 = N.DITCH_Y + i * 0.5
                m.aabb('wood', b0 + 0.01, b1 - 0.01, y0 + 0.012, y0 + 0.488, *sorted((face_z + into * 0.01, face_z + into * 0.08)))
        for px in posts:
            m.aabb('wood2', px - 0.11, px + 0.11, N.DITCH_Y, 0.03, *sorted((face_z + into * 0.08, face_z + into * 0.2)))
            for sy in (-0.6, -1.9):
                m.aabb('iron', px - 0.14, px + 0.14, sy - 0.07, sy + 0.07, *sorted((face_z + into * 0.07, face_z + into * 0.215)))
    m.aabb('mud', N.DITCH_X0, N.DITCH_X1, N.DITCH_Y - 0.05, N.DITCH_Y + 0.012, N.DITCH_Z0 + 0.05, N.DITCH_Z1 - 0.05)
    m.write('Z2_R05_ditch', col)
    return len(posts)


def rule_ditch_ramp(col):
    """R06 The ditch's one way out: boards across the ramp (x -6, y -2.5 -> x -14, y 0), 1 cm proud of it."""
    m = Mesh()
    z1 = N.DITCH_Z1 - 0.05
    z0 = z1 - N.DITCH_RAMP_W
    a, b = G(N.DITCH_RAMP_X1, N.DITCH_Y, 0), G(N.DITCH_RAMP_X0, 0.0, 0)
    d = b - a
    n = math.ceil(d.length / 0.3)
    up = slope_up(d)
    for i in range(n):
        p = a + d * ((i + 0.5) / n) + up * 0.04
        m.box('wood', G(p.x, p.y, (z0 + z1) / 2), d.normalized() * (d.length / n / 2 - 0.012), up * 0.03, G(0, 0, (z1 - z0) / 2))
    m.write('Z2_R06_ditch_ramp', col)
    return n


def rule_flag_poles(col):
    """R07 The trainer's six flag poles (the cloth, its rise and its red are Unity code)."""
    m = Mesh()
    for (nx, nz), (sx, sz) in zip(N.PAD_NORTH, N.PAD_SOUTH):
        for fx, fz in ((nx - N.PAD / 2 - 0.4, nz + 1.5), (sx + N.PAD / 2 + 0.4, sz - 1.5)):
            m.cylinder('wood2', G(fx, 0, fz), N.FLAG_POLE_D / 2, N.FLAG_POLE_H, 8)
            m.cylinder('iron', G(fx, 0, fz), 0.09, 0.2, 8)
    m.write('Z2_R07_flag_poles', col, bevel=0)
    return 2 * len(N.PAD_NORTH)


def rule_yard(col):
    """R08 The yard's floor south and north of the ditch (one surface; its flagstone texture is a material job)."""
    m = Mesh()
    x0, x1, z0, z1 = N.YARD
    m.aabb('yard', x0, x1, -0.05, 0.005, z0, N.DITCH_Z0 + 0.05)          # over the ditch side's top too
    m.aabb('yard', x0, x1, -0.05, 0.005, N.DITCH_Z1 - 0.05, z1)
    m.write('Z2_R08_yard_floor', col, bevel=0)


# ---------------------------------------------------------------- the forge stair

def rule_forge_stair(col):
    """R09 Stone steps over the stair's judgment ramp (0 -> 7 m over z 24 -> 44): 35 steps of 0.2 x 0.571, each
    tread's middle on the ramp line (its front 10 cm over, its back 10 cm under), the wall under them to the ground."""
    m = Mesh()
    n = 35
    run, rise = (N.STAIR_Z1 - N.STAIR_Z0) / n, N.ROOF_Y / n
    for i in range(n):
        top = rise * (i + 0.5)
        m.aabb('stone' if i % 2 else 'stone2', N.STAIR_X0, N.STAIR_X1, max(0.0, top - 0.3), top,
               N.STAIR_Z0 + i * run, N.STAIR_Z0 + (i + 1) * run + 0.04)
    v = [G(N.STAIR_X0 + 0.02, 0, N.STAIR_Z0 + 0.9), G(N.STAIR_X0 + 0.02, 0, N.STAIR_Z1), G(N.STAIR_X0 + 0.02, N.ROOF_Y - 0.3, N.STAIR_Z1)]
    w = [p + G(N.STAIR_X1 - N.STAIR_X0 - 0.04, 0, 0) for p in v]
    m._add('wall', v + w, [(0, 1, 2), (3, 5, 4), (0, 3, 4, 1), (1, 4, 5, 2), (0, 2, 5, 3)])
    m.write('Z2_R09_forge_stair', col, bevel=0.01)
    return n


def rule_stair_rail(col):
    """R10 The stair's 1.1 m rail on its yard side (x 26.4): posts every ~2.5 m of slope, a handrail and a mid rail."""
    m = Mesh()
    x = N.STAIR_RAIL_X
    a, b = G(x, 0.0, N.STAIR_Z0), G(x, N.ROOF_Y, N.STAIR_Z1)
    n = math.ceil((b - a).length / 2.5)
    for k in range(n + 1):
        p = a + (b - a) * (k / n)
        m.aabb('wood2', x - 0.09, x + 0.09, p.y - 0.1, p.y + N.STAIR_RAIL_H + 0.05, p.z - 0.09, p.z + 0.09)
        m.aabb('iron', x - 0.11, x + 0.11, p.y + N.STAIR_RAIL_H - 0.22, p.y + N.STAIR_RAIL_H - 0.1, p.z - 0.11, p.z + 0.11)
    for h, wdt in ((N.STAIR_RAIL_H - 0.02, 0.16), (0.55, 0.12)):
        m.beam('wood', a + G(0, h, 0), b + G(0, h, 0), wdt, 0.1)
    m.write('Z2_R10_stair_rail', col)
    return n + 1


def rule_landing(col):
    """R11 The roof's landing (x 26.5 - 36, z 44 - 47, top 7): boards across over the deck's body, posts down to the yard under its
    western part, and its three boarded rails (W, N, S) filling their judgment blocks."""
    m = Mesh()
    z = N.LAND_Z0
    while z < N.LAND_Z1 - 0.01:
        m.aabb('wood', N.LAND_X0, N.CAT_X1, N.ROOF_Y - 0.06, N.ROOF_Y + 0.012, z + 0.01, min(z + 0.3, N.LAND_Z1) - 0.01)
        z += 0.3
    m.aabb('wood2', N.LAND_X0, N.CAT_X1, N.ROOF_Y - N.DECK_T, N.ROOF_Y - 0.06, N.LAND_Z0, N.LAND_Z1)   # the deck's 0.4 body
    for px in (N.LAND_X0 + 0.2, N.EAST_X0 - 0.2):
        for pz in (N.LAND_Z0 + 0.2, N.LAND_Z1 - 0.2):
            m.aabb('wood2', px - 0.15, px + 0.15, 0.0, N.ROOF_Y - N.DECK_T, pz - 0.15, pz + 0.15)
    boarded_rail(m, (N.LAND_X0 + 0.1, N.LAND_Z0), (N.LAND_X0 + 0.1, N.LAND_Z1), N.ROOF_Y, N.PARAPET, 0.2)
    boarded_rail(m, (N.LAND_X0, N.LAND_Z1 - 0.1), (N.EAST_X0, N.LAND_Z1 - 0.1), N.ROOF_Y, N.PARAPET, 0.2)
    boarded_rail(m, (N.EAST_X0, N.LAND_Z0 + 0.1), (N.CAT_X0, N.LAND_Z0 + 0.1), N.ROOF_Y, N.PARAPET, 0.2)
    m.write('Z2_R11_roof_landing', col)


# ---------------------------------------------------------------- beat 4: the forge roof

def rule_catwalk(col):
    """R12 The ridge catwalk (x 34 - 36, z 44 - 82, top 7): boards across every 0.3 m over the deck's body, iron brackets on
    its edges every 2 m; its east rail (0.15 x 1.2, z 47 - 82) boarded."""
    m = Mesh()
    z = N.CAT_Z0
    boards = 0
    while z < N.CAT_Z1 - 0.01:
        m.aabb('wood', N.CAT_X0, N.CAT_X1, N.ROOF_Y - 0.06, N.ROOF_Y + 0.012, z + 0.01, min(z + 0.3, N.CAT_Z1) - 0.01)
        z += 0.3
        boards += 1
    m.aabb('wood2', N.CAT_X0, N.CAT_X1, N.ROOF_Y - N.DECK_T, N.ROOF_Y - 0.06, N.CAT_Z0, N.CAT_Z1)   # the deck's 0.4 body
    z = N.CAT_Z0 + 1.0
    while z < N.CAT_Z1:
        for ex in (N.CAT_X0 - 0.03, N.CAT_X1 + 0.03):
            m.aabb('iron', ex - 0.03, ex + 0.03, N.ROOF_Y - 0.3, N.ROOF_Y - 0.02, z - 0.12, z + 0.12)
        z += 2.0
    boarded_rail(m, (N.CAT_X1 - 0.075, N.LAND_Z1), (N.CAT_X1 - 0.075, N.CAT_Z1), N.ROOF_Y, N.PARAPET, 0.15)
    m.write('Z2_R12_ridge_catwalk', col)
    return boards


def slates(m, a, b, z0, z1, holes, rng):
    """Slate courses down a roof slope from the ridge line a (x, y) to the eave line b, z0 -> z1, 2 cm over its
    surface; tiles 0.4 wide, every other course offset; none inside a hole (x0, x1, z0, z1). Returns the tile count."""
    ga, gb = G(a[0], a[1], 0), G(b[0], b[1], 0)
    d = gb - ga
    courses = math.ceil(d.length / 0.3)
    up = slope_up(d)
    tiles = 0
    for c in range(courses):
        p = ga + d * ((c + 0.5) / courses) + up * 0.03
        z = z0 - (0.2 if c % 2 else 0.0)
        while z < z1:
            za, zb = max(z, z0), min(z + 0.4, z1)
            hit = any(h[0] - 0.05 < p.x < h[1] + 0.05 and h[2] - 0.05 < (za + zb) / 2 < h[3] + 0.05 for h in holes)
            if zb - za > 0.05 and not hit:
                m.box('slate' if rng.random() < 0.6 else 'slate2', G(p.x, p.y, (za + zb) / 2), d.normalized() * (d.length / courses / 2 + 0.03),
                      up * 0.025, G(0, 0, (zb - za) / 2 - 0.015))
                tiles += 1
            z += 0.4
    return tiles


def rule_roofs(col, rng):
    """R13 The forge wing's slate: the west slope at 60 degrees (x 32.33 -> 34) and the east slope (x 36 -> 40.3),
    64 m long, holes for the chimneys; the ridge cap south of the landing (timber, iron straps)."""
    m = Mesh()
    tiles = slates(m, (N.CAT_X0, N.ROOF_Y), (N.GUTTER_X1, N.EAVE_Y), N.WING_Z0, N.WING_Z1, [], rng)
    holes = [(N.CHIM_X - N.CHIM_W / 2, N.CHIM_X + N.CHIM_W / 2, cz - N.CHIM_W / 2, cz + N.CHIM_W / 2) for cz in N.CHIMNEY_Z]
    tiles += slates(m, (N.CAT_X1, N.ROOF_Y), (N.EAST_X1 + 0.3, N.roof_east_y(N.EAST_X1 + 0.3)), N.WING_Z0, N.WING_Z1, holes, rng)
    x0, x1, y0, y1, z0, z1 = N.RIDGE_CAP
    m.aabb('wood', x0 - 0.02, x1 + 0.02, y0, y1 + 0.02, z0, z1)
    z = z0 + 1.5
    while z < z1:
        m.aabb('iron', x0 - 0.05, x1 + 0.05, y0 + 0.2, y1 + 0.05, z - 0.08, z + 0.08)
        z += 3.0
    m.write('Z2_R13_forge_roof', col, bevel=0.008)
    return tiles


def rule_gutter(col):
    """R14 The west gutter: its floor at the eaves, the lip (x 30 - 30.2, 1 m, z 44 - 82) as coping stones and the
    three cross walls."""
    m = Mesh()
    m.aabb('gutter', N.EAST_X0 + 0.2, N.GUTTER_X1 + 0.05, N.EAVE_Y - 0.05, N.EAVE_Y + 0.012, N.WING_Z0, N.WING_Z1)
    z, k = N.LAND_Z0, 0
    while z < N.WING_Z1 - 0.01:
        m.aabb('stone' if k % 2 else 'stone2', N.EAST_X0 - 0.02, N.EAST_X0 + 0.22, N.EAVE_Y, N.EAVE_Y + N.LIP + 0.02, z + 0.01, min(z + 0.8, N.WING_Z1) - 0.01)
        z += 0.8
        k += 1
    for gz in N.GUTTER_WALLS:
        m.aabb('stone', N.EAST_X0 + 0.2, N.GUTTER_X1 + 0.12, N.EAVE_Y, N.EAVE_Y + 1.52, gz - 0.17, gz + 0.17)
    m.write('Z2_R14_gutter', col, bevel=0.012)
    return k


def rule_sweep_ladders(col):
    """R15 The three sweep's ladders lying on the 60 degree roof (1 m wide, gutter -> catwalk; held, so their judgment
    slabs stay): two rails and rungs every 0.3 m, over the slates."""
    m = Mesh()
    a, b = G(N.GUTTER_X1, N.EAVE_Y, 0), G(N.CAT_X0, N.ROOF_Y, 0)
    d = b - a
    up = slope_up(d)
    for cz in N.CHIMNEY_Z:
        for rz in (cz - 0.45, cz + 0.45):
            m.box('wood2', (a + b) / 2 + up * 0.12 + G(0, 0, rz), d / 2, up * 0.06, G(0, 0, 0.05))
        n = math.floor(d.length / 0.3)
        for i in range(1, n):
            p = a + d * (i / n) + up * 0.12
            m.box('wood', G(p.x, p.y, cz), d.normalized() * 0.035, up * 0.035, G(0, 0, 0.45))
    m.write('Z2_R15_sweep_ladders', col, bevel=0.005)
    return len(N.CHIMNEY_Z)


def rule_forge_walls(col):
    """R16 The forge (the east wing below its eaves, x 30 - 40, z 18 - 82, 4.1 m): one wall surface (its stone is a
    texture) with a plinth course; the door is the asset Z2_A05 on its yard face."""
    m = Mesh()
    m.aabb('wall', N.EAST_X0, N.EAST_X1, 0.0, N.EAVE_Y, N.WING_Z0, N.WING_Z1)
    m.aabb('stone2', N.EAST_X0 - 0.06, N.EAST_X1 + 0.06, 0.0, 0.45, N.WING_Z0 - 0.06, N.WING_Z1 + 0.06)
    m.write('Z2_R16_forge_walls', col, bevel=0)


# ---------------------------------------------------------------- the asset stand-ins

MODELS = os.path.normpath(os.path.join(HERE, '..', '..', 'Models', 'Z2'))   # Models/Z2/<asset>/<asset>.fbx + textures/


def load_model(name):
    """The chosen 3D model of an asset, imported once and hidden (placed as linked copies), or None if there is none
    yet. The kit's FBX comes in at real size, its origin at the base and its front looking at Blender -Y; a
    `<asset>.json` beside it may say {"scale_y_from": h0, "scale_y": k}: stretch only what lies above h0 by k (the
    chimney's body, NOTES)."""
    path = os.path.join(MODELS, name, name + '.fbx')
    if not os.path.isfile(path):
        return None
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    parts = [o for o in bpy.data.objects if o not in before and o.type == 'MESH']
    for o in bpy.data.objects:
        if o not in before and o.type != 'MESH':
            bpy.data.objects.remove(o)
    bpy.context.view_layer.objects.active = parts[0]
    for o in parts:
        o.select_set(True)
    if len(parts) > 1:
        bpy.ops.object.join()
    ob = parts[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    tweak = os.path.join(MODELS, name, name + '.json')
    if os.path.isfile(tweak):
        with open(tweak, encoding='utf-8') as f:
            t = json.load(f)
        if 'turn_deg' in t:
            # turn the model about its upright axis so its real front looks at -y (a kit front that came out sideways)
            a = math.radians(t['turn_deg'])
            ca, sa = math.cos(a), math.sin(a)
            for v in ob.data.vertices:
                x, y = v.co.x, v.co.y
                v.co.x, v.co.y = x * ca - y * sa, x * sa + y * ca
        if 'swing' in t:
            # open one door leaf further about its hinge (a vertical axis at model x, y): every vertex with x < x_max in
            # front of y_from turns by deg, easing in from y_from to y_full so the hinge stays joined (A05's leaf off the
            # anvil's collider)
            sw = t['swing']
            hx, hy = sw['hinge']
            for v in ob.data.vertices:
                if v.co.x < sw['x_max'] and v.co.y < sw['y_from']:
                    w = min(1.0, (sw['y_from'] - v.co.y) / (sw['y_from'] - sw['y_full']))
                    a = math.radians(sw['deg']) * w
                    ca, sa = math.cos(a), math.sin(a)
                    x, y = v.co.x - hx, v.co.y - hy
                    v.co.x, v.co.y = hx + x * ca - y * sa, hy + x * sa + y * ca
        if t.get('fit_box'):
            # fit the stand-in's box on every axis, not just its height (a held block whose collider the art must match)
            ob['fit_box'] = True
        if 'scale_xy' in t:
            # narrow (or widen) the whole model across, height kept (the chimney's body onto ChimW, KSB)
            for v in ob.data.vertices:
                v.co.x *= t['scale_xy']
                v.co.y *= t['scale_xy']
        if 'scale_across' in t:
            # stretch across the front only (model x; its front looks at -y): the doorway's opening onto the 2.4 m door
            for v in ob.data.vertices:
                v.co.x *= t['scale_across']
        if 'scale_y_from' in t:
            h0, k = t['scale_y_from'], t['scale_y']
            for v in ob.data.vertices:
                if v.co.z > h0:
                    v.co.z = h0 + (v.co.z - h0) * k
        if 'foot_max_r' in t:
            # pull the foot in so it stays inside max_r: fully below foot_top, easing back to the model's own shape by
            # blend_to (the knight's foot ring and band inside the plinth's 1.15 m, KSB ChessKnight)
            r0 = max(math.hypot(v.co.x, v.co.y) for v in ob.data.vertices if v.co.z < t['foot_top'])
            k = min(1.0, t['foot_max_r'] / r0)
            for v in ob.data.vertices:
                z = v.co.z
                f = k if z <= t['foot_top'] else (1.0 if z >= t['blend_to'] else k + (1.0 - k) * (z - t['foot_top']) / (t['blend_to'] - t['foot_top']))
                v.co.x *= f
                v.co.y *= f
    ob.data.update()     # bounds (dimensions) follow the vertex tweaks
    for c in ob.users_collection:
        c.objects.unlink(ob)
    return ob


def stand_ins(col):
    """Per asset place: the chosen model (Models/Z2/<asset>) where it exists, scaled to the fit box's height and turned
    to the place's front; otherwise a violet box as big as the fit box with a dark nose on its front. Both are named by
    the asset's number (Z2_A01_training_chess_knight.01, ...) and carry custom properties: the asset, its picture,
    foot, front and fit box."""
    out = []
    for name, places in N.asset_places().items():
        zone = 'Z2_ring_forge' if name.startswith('Z2') else 'Z1_gate_stalls_loft'
        model = load_model(name) if name.startswith('Z2') else None
        for i, (x, y, z, (fx, fz), (w, h, dpt)) in enumerate(places):
            f = G(fx, 0, fz).normalized()
            side = G(-f.z, 0, f.x)
            foot = G(x, y, z)
            tag = '%s.%02d' % (name, i + 1)
            if model is not None:
                ob = bpy.data.objects.new(tag, model.data)
                col.objects.link(ob)
                ob.location = to_blender(foot)
                ob.rotation_euler = (0.0, 0.0, math.atan2(fx, -fz))     # its front (-Y) turned to the place's front
                s = h / max(model.dimensions.z, 1e-6)
                ob.scale = (s, s, s)
                if model.get('fit_box'):     # model x across the front = w, model y along the front = depth
                    ob.scale = (w / max(model.dimensions.x, 1e-6), dpt / max(model.dimensions.y, 1e-6), s)
                made = [ob]
            else:
                m = Mesh()
                m.box('placeholder', foot + G(0, h / 2, 0), side * w / 2, G(0, h / 2, 0), f * dpt / 2)
                m.box('iron', foot + G(0, h + 0.05, 0) + f * dpt * 0.4, side * 0.08, G(0, 0.05, 0), f * 0.25)
                made = m.write(tag, col, bevel=0)
            for ob in made:
                ob['asset'] = name
                ob['picture'] = PICTURES + zone + '/' + name + '.png'
                ob['foot_game_xyz'] = [x, y, z]
                ob['front_game_xz'] = [fx, fz]
                ob['fit_box_w_h_d'] = [w, h, dpt]
            out.append({'name': tag, 'asset': name, 'foot': [x, y, z], 'front': [fx, fz], 'fit_box_w_h_d': [w, h, dpt],
                        'model': (os.path.relpath(os.path.join(MODELS, name, name + '.fbx'), os.path.join(HERE, '..', '..', '..', '..', '..'))
                                  .replace('\\', '/') if model is not None else None)})
    return out


# ---------------------------------------------------------------- previews (CPU)

VIEWS = {   # camera (game frame), target, lens
    'ring': ((-24.0, 20.0, 18.0), (2.0, -1.0, 52.0), 28.0),
    'roof': ((33.2, 9.3, 45.3), (35.4, 6.9, 76.0), 26.0),   # from the roof's landing, as the grey box's gb4
    'stair': ((8.0, 8.5, 22.0), (30.0, 3.5, 42.0), 30.0),
    'top': ((5.0, 95.0, 50.0), (5.0, 0.0, 50.1), 30.0),
    'forge': ((N.EAST_X0 - 6.5, 2.6, 66.5), (N.EAST_X0 - 0.8, 1.0, 63.0), 32.0),   # the anvil (A03) by the forge door (A05)
    'trainer': ((N.TRAINER[0] - 3.5, 2.8, N.TRAINER[1] - 4.5), (N.TRAINER[0], 0.6, N.TRAINER[1]), 32.0),   # A04's stand
}


def setup_render(res, samples):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.view_settings.view_transform = 'Standard'
    world = bpy.data.worlds.new('Z2_sky')
    world.use_nodes = True
    bg = world.node_tree.nodes.get('Background')
    bg.inputs['Color'].default_value = (0.55, 0.72, 0.95, 1.0)
    bg.inputs['Strength'].default_value = 0.9
    sc.world = world
    sun = bpy.data.lights.new('Z2_sun', 'SUN')
    sun.energy, sun.angle = 3.2, math.radians(3.0)
    ob = bpy.data.objects.new('Z2_sun', sun)
    sc.collection.objects.link(ob)
    ob.rotation_euler = (math.radians(48.0), 0.0, math.radians(35.0))


def render_view(key, path):
    (cx, cy, cz), (tx, ty, tz), lens = VIEWS[key]
    cam = bpy.data.cameras.new('Z2_cam_' + key)
    cam.lens = lens
    cam.clip_end = 500.0
    ob = bpy.data.objects.new('Z2_cam_' + key, cam)
    bpy.context.scene.collection.objects.link(ob)
    loc, tgt = to_blender(G(cx, cy, cz)), to_blender(G(tx, ty, tz))
    ob.location = loc
    ob.rotation_euler = (tgt - loc).to_track_quat('-Z', 'Y').to_euler()
    bpy.context.scene.camera = ob
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


# ---------------------------------------------------------------- main

def args():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    o = {'out': os.path.join(HERE, 'preview'), 'res': '1280x720', 'samples': '24', 'views': 'ring,roof,stair,top', 'save': '0', 'no-render': '0'}
    for i in range(0, len(a) - 1, 2):
        o[a[i].lstrip('-')] = a[i + 1]
    return o


def main():
    o = args()
    rng = random.Random(SEED)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    root = collection('Z2_ring_forge')
    rules = collection('Z2_rules', root)
    assets = collection('Z2_asset_stand_ins', root)
    counts = {
        'R01 knight plinths': rule_plinths(rules),
        'R02 landing pads': rule_pads(rules),
        'R03 ring fence pieces': rule_ring_fence(rules),
    }
    rule_ring_sand(rules)
    counts['R05 ditch posts per side'] = rule_ditch(rules)
    counts['R06 ditch ramp boards'] = rule_ditch_ramp(rules)
    counts['R07 flag poles'] = rule_flag_poles(rules)
    rule_yard(rules)
    counts['R09 forge stair steps'] = rule_forge_stair(rules)
    counts['R10 stair rail posts'] = rule_stair_rail(rules)
    rule_landing(rules)
    counts['R12 catwalk boards'] = rule_catwalk(rules)
    counts['R13 slates'] = rule_roofs(rules, rng)
    counts['R14 gutter lip stones'] = rule_gutter(rules)
    counts['R15 sweep ladders'] = rule_sweep_ladders(rules)
    rule_forge_walls(rules)
    places = stand_ins(assets)
    os.makedirs(o['out'], exist_ok=True)
    faces = sum(len(ob.data.polygons) for ob in rules.objects)
    report = {'counts': counts, 'rule_objects': len(rules.objects), 'rule_faces_before_bevel': faces, 'stand_ins': places}
    with open(os.path.join(o['out'], 'z2_placements.json'), 'w', encoding='utf-8') as f:
        json.dump(report, f, indent=1)
    print('Z2 rules:', json.dumps(counts), 'objects', len(rules.objects), 'faces', faces, 'stand-ins', len(places))
    if o['save'] == '1':
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(o['out'], 'z2_rules.blend'))
    if o['no-render'] != '1':
        w, h = (int(v) for v in o['res'].split('x'))
        setup_render((w, h), int(o['samples']))
        for key in o['views'].split(','):
            render_view(key, os.path.join(o['out'], 'z2_%s.png' % key))
            print('rendered', key)


if __name__ == '__main__':
    main()
