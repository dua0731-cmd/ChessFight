"""Zone 2 R1095 (12-13, the user: "나이트 마구간 작업 이어 갈건데 구역 세션 3개 해서 모델링 진행해"): the grey box zone 2 still
showed after R1090 - the ring's fence, the mud ditch's sides and ramp, the forge stair and its rails, the forge roof (slates,
ridge catwalk, ridge cap, gutter, the sweep's ladders) - as Blender rule models over it, exported for KnightStablesDressing.

Every number comes from z2_numbers.py (the C# builder's constants). Nothing of the way changes: a judgment box keeps its
size; the art wraps it (a box the dressing may hide) or, where the box is a floor the dressing always keeps (M_ClockFloor:
the stair, the ditch ramp, the catwalk deck), sits 1 - 2 cm over its top and closes its sides 1 cm out. The climb colour
stays: the sweep's ladders are painted the climb orange. No fire, light, flags or cloth (Unity code).

Models (Assets/Resources/KnightStables/Models/Z2/<name>/<name>.fbx + <name>_BaseColor.png, one 512 px atlas each):
  Z2_R03_ring_fence_bay        one bay (post at its start, two rails, iron collars), placed on every fence piece
  Z2_R03_ring_fence_end_post   the post where an arc or a ditch gap ends a run of bays
  Z2_R05_ditch                 the plank sides (posts and straps where the builder's planks are) and the ramp's skirt
  Z2_R09_forge_stair           the stone stair body round the ramp, its paving, its boarded rail, the landing's rails
  Z2_R12_forge_roof            slates W / E, eave log, ridge catwalk skin and east rail, ridge cap, gutter, ladders
The FBX settings and the place matrices are ks_unity_export.py's (-Z forward, Y up, baked; places x = M_game @ R).
Places go to Rules/unity/ks_Z2.json (this script's entries replaced, the rest kept) and the same entries to
Assets/Resources/KnightStables/ks_dressing.json (only these replaced/appended - never the full re-export).

  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python z2_r1095_models.py --
        [--export 1] [--render 1] [--views ring,roof,stair,ditch] [--res 1280x720] [--samples 16]

CPU only. Previews to Rules/Z2/preview/r1095_<view>.png and, beside the concept sheet, r1095_compare_<view>.jpg.
"""
import json
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..'))
sys.path.insert(0, HERE)
import z2_numbers as N   # noqa: E402

OUT_MODELS = os.path.join(REPO, 'Assets', 'Resources', 'KnightStables', 'Models', 'Z2')
DRESSING = os.path.join(REPO, 'Assets', 'Resources', 'KnightStables', 'ks_dressing.json')
PART_JSON = os.path.join(HERE, '..', 'unity', 'ks_Z2.json')
PREVIEW = os.path.join(HERE, 'preview')
EXACT = os.path.join(REPO, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesExact')

FENCE_BAY, FENCE_POST = 'Z2_R03_ring_fence_bay', 'Z2_R03_ring_fence_end_post'
DITCH, STAIR, ROOF = 'Z2_R05_ditch', 'Z2_R09_forge_stair', 'Z2_R12_forge_roof'
MINE = [FENCE_BAY, FENCE_POST, DITCH, STAIR, ROOF]

S = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))    # Blender <-> game (y, z swapped)
R = Matrix(((-1, 0, 0, 0), (0, 1, 0, 0), (0, 0, -1, 0), (0, 0, 0, 1)))   # Unity takes the FBX half turned (ks_unity_export)


def V(x, y, z):
    return Vector((x, y, z))


def to_blender(p):
    return Vector((p.x, p.z, p.y))


# ---------------------------------------------------------------- the atlas: 4 x 4 swatches of 128 px

SWATCH = {   # name: (cell, sRGB hex, mode, metres per swatch for 'scale')
    # stone / stone2 / paving: a little under the walls' cream ashlar (PR_CreamAshlar_Albedo median #edc9b7, R1087), its
    # joints #c9afa5 - the swatch's light half reaches the walls' tone
    'wood': (0, '#c08a50', 'scale', 2.0), 'wood2': (1, '#9a6638', 'scale', 2.0), 'log': (2, '#b47a42', 'scale', 2.0),
    'iron': (3, '#3d3f45', 'scale', 1.0), 'slateA': (4, '#5a6a8c', 'fit', 0), 'slateB': (5, '#4c5a7a', 'fit', 0),
    'stone': (6, '#dcbaab', 'fit', 0), 'stone2': (7, '#d0ad9e', 'fit', 0), 'paving': (8, '#d2bcab', 'fit', 0),
    'lead': (9, '#8f8679', 'scale', 1.5), 'orange': (10, '#e0943a', 'scale', 2.0), 'orange2': (11, '#c27628', 'scale', 2.0),
    'mortar': (12, '#bba68e', 'scale', 1.0), 'under': (13, '#30374c', 'scale', 1.0),
}
RES, CELL, PAD = 512, 128, 6


def srgb(h):
    return np.array([int(h[i:i + 2], 16) / 255.0 for i in (1, 3, 5)], dtype=np.float32)


def shade(t, base):
    """t 0..1 -> dark (0.62 x) .. base (0.5) .. light (1.18 x), in sRGB."""
    t = np.clip(t, 0, 1)[..., None]
    dark, light = base * 0.62, np.clip(base * 1.18 + 0.02, 0, 1)
    return np.where(t < 0.5, dark + (base - dark) * (t / 0.5), base + (light - base) * ((t - 0.5) / 0.5))


def atlas(path):
    rnd = np.random.default_rng(1095)
    img = np.ones((RES, RES, 3), np.float32)
    c = (np.arange(CELL) + 0.5) / CELL
    U, Vv = np.meshgrid(c, c)                                  # rows = v (Blender pixels start bottom-left)
    px = np.minimum(np.minimum(U, 1 - U), np.minimum(Vv, 1 - Vv)) * CELL     # pixels from the swatch's edge
    for name, (cell, hx, mode, _) in SWATCH.items():
        base = srgb(hx)
        noise = rnd.normal(0, 1, U.shape).astype(np.float32)
        if name in ('wood', 'wood2', 'log', 'orange', 'orange2'):
            t = (0.5 + 0.13 * np.sin(2 * math.pi * (Vv * 5 + 0.3 * np.sin(2 * math.pi * U * 1.2 + Vv * 3)))
                 + 0.05 * np.sin(2 * math.pi * (Vv * 19 + U * 1.5)) + 0.025 * noise)
        elif name in ('iron', 'lead', 'mortar', 'under'):
            t = 0.5 + 0.07 * np.sin(9 * U + 4 * Vv) + 0.05 * np.sin(23 * Vv + 7 * U) + 0.04 * noise
        elif name.startswith('slate'):
            t = 0.5 + 0.14 * (Vv - 0.5) + 0.05 * np.sin(13 * U + 5 * Vv) + 0.04 * noise
            t = np.where(px < 4, 0.12, np.where((px < 7) & (Vv > 0.5), 0.85, t))
        else:                                                   # stone blocks: painted light, mortar round the edge
            t = (0.52 + 0.05 * np.sin(5 * U + 3 * Vv) + 0.04 * np.sin(11 * Vv - 4 * U) + 0.035 * noise
                 + 0.06 * ((U < 0.12) | (Vv > 0.88)) - 0.05 * (Vv < 0.12))
        col = shade(t, base)
        if name in ('stone', 'stone2', 'paving'):
            col = np.where((px < 5)[..., None], srgb('#b89c90')[None, None, :] * (0.95 + 0.04 * noise[..., None]), col)
        x0, y0 = (cell % 4) * CELL, (cell // 4) * CELL
        img[y0:y0 + CELL, x0:x0 + CELL] = col
    rgba = np.concatenate([np.clip(img, 0, 1), np.ones((RES, RES, 1), np.float32)], axis=2)
    im = bpy.data.images.new('z2_r1095_atlas', RES, RES, alpha=False)
    im.pixels.foreach_set(rgba.reshape(-1))
    im.filepath_raw = path
    im.file_format = 'PNG'
    im.save()
    return im


def rect(sw):
    cell = SWATCH[sw][0]
    x0, y0 = (cell % 4) * CELL + PAD, (cell // 4) * CELL + PAD
    return x0 / RES, y0 / RES, (x0 + CELL - 2 * PAD) / RES, (y0 + CELL - 2 * PAD) / RES


# ---------------------------------------------------------------- geometry in the game frame, faces with their outside

def newell(pts):
    n = Vector((0, 0, 0))
    for a, b in zip(pts, pts[1:] + pts[:1]):
        n.x += (a.y - b.y) * (a.z + b.z)
        n.y += (a.z - b.z) * (a.x + b.x)
        n.z += (a.x - b.x) * (a.y + b.y)
    return n


class Part:
    """Faces (game frame points, swatch, a vector pointing out of the solid) for one mesh object."""

    def __init__(self, name):
        self.name = name
        self.faces = []

    def poly(self, pts, sw, out):
        self.faces.append(([p.copy() for p in pts], sw, out.copy()))

    def box(self, sw, c, ax, ay, az, skip=()):
        for key, n, e1, e2 in (('+x', ax, ay, az), ('-x', -ax, ay, az), ('+y', ay, ax, az), ('-y', -ay, ax, az),
                               ('+z', az, ax, ay), ('-z', -az, ax, ay)):
            if key in skip:
                continue
            fc = c + n
            self.poly([fc - e1 - e2, fc + e1 - e2, fc + e1 + e2, fc - e1 + e2], sw, n)

    def aabb(self, sw, x0, x1, y0, y1, z0, z1, skip=()):
        self.box(sw, V((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), V((x1 - x0) / 2, 0, 0), V(0, (y1 - y0) / 2, 0),
                 V(0, 0, (z1 - z0) / 2), skip)

    def frame_box(self, sw, o, u, n, s, u0, u1, n0, n1, s0, s1, skip=()):
        """A box in a frame (origin o, unit axes u, n, s): u0..u1 x n0..n1 x s0..s1."""
        c = o + u * ((u0 + u1) / 2) + n * ((n0 + n1) / 2) + s * ((s0 + s1) / 2)
        self.box(sw, c, u * ((u1 - u0) / 2), n * ((n1 - n0) / 2), s * ((s1 - s0) / 2), skip)

    def extrude(self, sw, profile, d, caps=(True, True), side_skip=(), cap_sw=None):
        """A convex planar profile swept by d: its caps and sides (side i runs from profile[i] to profile[i + 1])."""
        k = len(profile)
        centre = sum(profile, Vector((0, 0, 0))) / k + d / 2
        if caps[0]:
            self.poly(profile, cap_sw or sw, -d)
        if caps[1]:
            self.poly([p + d for p in profile], cap_sw or sw, d)
        for i in range(k):
            if i in side_skip:
                continue
            a, b = profile[i], profile[(i + 1) % k]
            q = [a, b, b + d, a + d]
            self.poly(q, sw, sum(q, Vector((0, 0, 0))) / 4 - centre)

    def tris(self):
        return sum(len(f[0]) - 2 for f in self.faces)


def face_uv(pts, sw, rnd):
    o = pts[0]
    n = newell(pts)
    e1 = None
    for p in pts[1:]:
        if (p - o).length > 1e-6:
            e1 = (p - o).normalized()
            break
    e2 = n.normalized().cross(e1)
    a = [(p - o).dot(e1) for p in pts]
    b = [(p - o).dot(e2) for p in pts]
    la, lb = max(a) - min(a), max(b) - min(b)
    if lb > la:
        a, b, la, lb = b, a, lb, la
    a = [x - min(a) for x in a]
    b = [x - min(b) for x in b]
    x0, y0, x1, y1 = rect(sw)
    _, _, mode, metres = SWATCH[sw]
    if mode == 'fit':
        us = [x / max(la, 1e-6) for x in a]
        vs = [x / max(lb, 1e-6) for x in b]
    else:
        def span(vals, length):
            if length >= metres:
                return [x / length for x in vals]
            off = rnd.random() * (1 - length / metres)
            return [off + x / metres for x in vals]
        us, vs = span(a, la), span(b, lb)
    return [(x0 + (x1 - x0) * u, y0 + (y1 - y0) * v) for u, v in zip(us, vs)]


def mesh_object(part, col, seed):
    """The part as a Blender mesh object (Blender frame), every face turned to its outside, its UVs on the atlas."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new('UVMap')
    for pts, sw, out in part.faces:
        if newell(pts).length < 1e-9:
            continue
        uvs = face_uv(pts, sw, rnd)
        bp = [to_blender(p) for p in pts]
        if newell(bp).dot(to_blender(out)) < 0:
            bp.reverse()
            uvs.reverse()
        f = bm.faces.new([bm.verts.new(p) for p in bp])
        for loop, t in zip(f.loops, uvs):
            loop[uv].uv = t
    me = bpy.data.meshes.new(part.name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(part.name, me)
    col.objects.link(ob)
    return ob


# ---------------------------------------------------------------- shapes used in several places

def boarded(m, x0, x1, y0, y1, z0, z1, post_step=2.0):
    """A boarded rail wrapping a held block x0..x1, y0..y1, z0..z1 (long along x or z): posts at both ends and every
    post_step, three boards and a cap, iron collars - 1 cm out of the block on every side, so nothing of it shows."""
    along_x = (x1 - x0) >= (z1 - z0)
    a0, a1 = (x0, x1) if along_x else (z0, z1)
    c0, c1 = (z0, z1) if along_x else (x0, x1)
    t = 0.01

    def put(sw, p0, p1, q0, q1, h0, h1):     # along p, across q
        if along_x:
            m.aabb(sw, p0, p1, h0, h1, q0, q1)
        else:
            m.aabb(sw, q0, q1, h0, h1, p0, p1)
    h = y1 - y0
    bh = (h - 0.08) / 3
    for i in range(3):
        put('wood', a0 - t, a1 + t, c0 - t, c1 + t, y0 + i * bh + 0.004, y0 + (i + 1) * bh - 0.004)
    put('wood2', a0 - t, a1 + t, c0 + 0.02, c1 - 0.02, y0 - 0.01, y1 - 0.06)       # the dark backing the joints show
    put('log', a0 - 0.03, a1 + 0.03, c0 - 0.04, c1 + 0.04, y1 - 0.08, y1 + 0.03)
    n = max(1, math.ceil((a1 - a0) / post_step))
    for k in range(n + 1):
        p = a0 + (a1 - a0) * k / n
        put('wood2', p - 0.09, p + 0.09, c0 - 0.035, c1 + 0.035, y0 - 0.02, y1 + 0.06)
        put('iron', p - 0.11, p + 0.11, c0 - 0.05, c1 + 0.05, y1 - 0.26, y1 - 0.14)
        put('iron', p - 0.11, p + 0.11, c0 - 0.05, c1 + 0.05, y0 + 0.12, y0 + 0.24)


def log_z(m, sw, x, y, r, z0, z1, gaps=(), seg=8):
    """A round timber along z (centre x, y), broken where gaps (z0, z1) are."""
    cuts = sorted(gaps)
    runs, z = [], z0
    for g0, g1 in cuts:
        if g0 > z:
            runs.append((z, g0))
        z = max(z, g1)
    if z < z1:
        runs.append((z, z1))
    prof = [V(x + r * math.cos(2 * math.pi * (i + 0.5) / seg), y + r * math.sin(2 * math.pi * (i + 0.5) / seg), 0) for i in range(seg)]
    for a, b in runs:
        m.extrude(sw, [p + V(0, 0, a) for p in prof], V(0, 0, b - a))
    return len(runs)


def stone_face_x(m, x, z0, z1, top, y0, rnd, out):
    """Stone blocks (0.6 m courses, 0.7 - 1.2 m long) on the plane x = const between z0 and z1, from y0 up to the line
    top(z) (straight), each block clipped by it."""
    y = y0
    row = 0
    while y < max(top(z0), top(z1)) - 0.01:
        z = z0 - (0.45 if row % 2 else 0.0)
        while z < z1:
            za, zb = max(z, z0), min(z + rnd.uniform(0.7, 1.2), z1)
            ya, yb = y, y + 0.6
            poly = [(za, ya), (zb, ya), (zb, yb), (za, yb)]
            poly = clip_below(poly, top)
            if len(poly) >= 3:
                m.poly([V(x, py, pz) for pz, py in poly], 'stone' if rnd.random() < 0.55 else 'stone2', out)
            z = zb
        y += 0.6
        row += 1


def clip_below(poly, top):
    """Keep the part of a (z, y) polygon under the line y = top(z) (top is straight)."""
    out = []
    k = len(poly)
    for i in range(k):
        a, b = poly[i], poly[(i + 1) % k]
        ina, inb = a[1] <= top(a[0]) + 1e-9, b[1] <= top(b[0]) + 1e-9
        if ina:
            out.append(a)
        if ina != inb:
            fa, fb = a[1] - top(a[0]), b[1] - top(b[0])
            t = fa / (fa - fb)
            out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return out


# ---------------------------------------------------------------- ③ the ring fence

BAY_L = 2.68     # the fence pieces' chord: 2.66 - 2.69 m (KSB Ring: arcs in pieces of at most 8 degrees on a 20 m circle)
RAILS = (0.5, 1.2)


def on_ring(deg):
    a = math.radians(deg)
    return V(N.RING_X + N.RING_R * math.cos(a), 0.0, N.RING_Z + N.RING_R * math.sin(a))


def fence_post(m):
    m.aabb('wood2', -0.11, 0.11, 0.0, 1.72, -0.11, 0.11, skip=('-y',))
    m.aabb('iron', -0.125, 0.125, 1.70, 1.76, -0.125, 0.125, skip=('-y',))
    for y in RAILS:
        m.aabb('iron', -0.13, 0.13, y - 0.13, y + 0.13, -0.13, 0.13)


def fence_bay():
    """One bay in its own frame: the post at the origin, the chord along +z (BAY_L), x across. The rails (0.14 thick,
    0.2 high at 0.5 and 1.2 m) fill the NoClimb box (0.12 x 1.6) closely enough that every one of its points is near them."""
    m = Part(FENCE_BAY)
    fence_post(m)
    for y in RAILS:
        m.aabb('wood', -0.07, 0.07, y - 0.1, y + 0.1, 0.1, BAY_L - 0.1)
    return m


def fence_end_post():
    m = Part(FENCE_POST)
    fence_post(m)
    return m


def fence_places():
    """The builder's fence pieces (KSB Ring: Arc(GateN + 20, 360 + GateSE - 5), Arc(GateSE + 5, GateN - 5), skipping a piece
    whose middle is within 0.6 m of the ditch): a bay matrix per piece, an end post where a run stops."""
    bays, posts = [], []
    for a0, a1 in N.FENCE_ARCS:
        n = max(1, math.ceil((a1 - a0) / N.FENCE_STEP_DEG))
        kept = []
        for k in range(n):
            p, q = on_ring(a0 + (a1 - a0) * k / n), on_ring(a0 + (a1 - a0) * (k + 1) / n)
            mid = (p + q) / 2
            kept.append(None if N.DITCH_Z0 - 0.6 < mid.z < N.DITCH_Z1 + 0.6 else (p, q))
        for k, pq in enumerate(kept):
            if pq is None:
                continue
            p, q = pq
            d = q - p
            zd = d.normalized()
            yd = V(0, 1, 0)
            xd = yd.cross(zd)
            M = Matrix.Identity(4)
            for r in range(3):
                M[r][0], M[r][1], M[r][2], M[r][3] = xd[r], yd[r], zd[r] * d.length / BAY_L, p[r]
            bays.append(M)
            if k + 1 >= len(kept) or kept[k + 1] is None:
                R3 = Matrix.Identity(4)
                for r in range(3):
                    R3[r][0], R3[r][1], R3[r][2] = xd[r], yd[r], zd[r]
                posts.append(Matrix.Translation(q) @ R3)
    return bays, posts


# ---------------------------------------------------------------- ③ the mud ditch

def ditch():
    """The two plank sides (KSB "KS ditch side N/S": x -30..30, y -2.5..0, 0.55 deep) wrapped: a body 5 mm out of the
    box, five boards on the face toward the ditch, posts with two iron straps where the builder's planks stand (x -29 +
    2.4 k), a cap board over the top. The ramp (a kept floor): its boards 1.5 - 4.5 cm over it, a planked body closing
    its open side and its top end down to the ditch floor."""
    parts = []
    posts = []
    x = N.DITCH_X0 + 1.0
    while x < N.DITCH_X1:
        posts.append(x)
        x += N.DITCH_POST_STEP
    bays = [N.DITCH_X0] + posts + [N.DITCH_X1]
    for side, face, back, into in (('S', N.DITCH_Z0 + 0.05, N.DITCH_Z0 - 0.5, 1.0), ('N', N.DITCH_Z1 - 0.05, N.DITCH_Z1 + 0.5, -1.0)):
        m = Part(DITCH + '_side_' + side)
        zs = lambda a, b: sorted((face + into * a, face + into * b))   # noqa: E731 - depths measured into the ditch
        zb0, zb1 = sorted((back - into * 0.01, face + into * 0.005))
        m.aabb('wood2', N.DITCH_X0 - 0.01, N.DITCH_X1 + 0.01, N.DITCH_Y, 0.005, zb0, zb1, skip=('-y',))
        # a hidden rib through the body's middle so the whole of the box reads as inside the model
        m.aabb('wood2', N.DITCH_X0 + 0.1, N.DITCH_X1 - 0.1, N.DITCH_Y + 0.3, -0.3, *zs(-0.3, -0.25))
        m.aabb('log', N.DITCH_X0 - 0.02, N.DITCH_X1 + 0.02, 0.0, 0.016, *zs(-0.57, 0.05))
        for b0, b1 in zip(bays[:-1], bays[1:]):
            for i in range(5):
                y0 = N.DITCH_Y + i * 0.5
                m.aabb('wood', b0 + 0.005, b1 - 0.005, y0 + 0.008, y0 + 0.492, *zs(0.0, 0.03), skip=('-y',) if i == 0 else ())
        for px in posts:
            m.aabb('wood2', px - 0.12, px + 0.12, N.DITCH_Y, 0.035, *zs(0.02, 0.12), skip=('-y',))
            for sy in (-0.6, -1.9):
                m.aabb('iron', px - 0.15, px + 0.15, sy - 0.07, sy + 0.07, *zs(0.015, 0.135))
        parts.append(m)
    # the ramp up the north side: x -6 (y -2.5) -> x -14 (y 0), z from DITCH_Z1 - 0.05 - DITCH_RAMP_W to DITCH_Z1 - 0.05
    m = Part(DITCH + '_ramp')
    z1 = N.DITCH_Z1 - 0.05
    z0 = z1 - N.DITCH_RAMP_W
    xa, xb = N.DITCH_RAMP_X1, N.DITCH_RAMP_X0
    lift = 0.015
    prof = [V(xa + 0.05, N.DITCH_Y, z0 - 0.01), V(xa, N.DITCH_Y + lift, z0 - 0.01), V(xb, lift, z0 - 0.01),
            V(xb - 0.02, lift, z0 - 0.01), V(xb - 0.02, N.DITCH_Y, z0 - 0.01)]
    m.extrude('wood2', prof, V(0, 0, z1 - z0 - 0.02), side_skip=(4,), cap_sw='wood2')
    a, b = V(xa, N.DITCH_Y, 0), V(xb, 0.0, 0)
    d = b - a
    u = d.normalized()
    up = V(-u.y, u.x, 0) if u.x > 0 else V(u.y, -u.x, 0)
    if up.y < 0:
        up = -up
    k = math.ceil(d.length / 0.3)
    for i in range(k):
        o = a + d * (i / k)
        m.frame_box('wood', o, u, up, V(0, 0, 1), 0.006, d.length / k - 0.006, lift - 0.005, lift + 0.03, z0, z1 - 0.005)
    for i in range(1, 4):          # battens on the open side
        p = a + d * (i / 4)
        m.aabb('log', p.x - 0.08, p.x + 0.08, N.DITCH_Y, p.y + lift, z0 - 0.05, z0 - 0.01, skip=('-y',))
    parts.append(m)
    return parts


# ---------------------------------------------------------------- the forge stair and the roof's landing

def stair_top(z):
    return N.ROOF_Y * (z - N.STAIR_Z0) / (N.STAIR_Z1 - N.STAIR_Z0)


def forge_stair():
    """The stair ramp (KSB "KS forge stair", a kept floor: x 26.5..30, z 24 -> 44, y 0 -> 7, 3.5 deep) as KSX_0 draws it:
    a stone ramp on a stone body. The body runs from the ground to 1.5 cm under the ramp line, out to x 26.29 so the
    rail stands on it; paving slabs 1.5 cm over the ramp; stone blocks on its yard face and its north end (under the
    landing). The rail (SlopeBetween x 26.4, 0.2 wide, 1.1 over the line) boarded; the landing's three rails boarded."""
    rnd = random.Random(1095)
    lift = 0.015
    xw, xe = N.STAIR_X0 - 0.21, N.EAST_X0 - 0.005
    m = Part(STAIR + '_body')
    prof = [V(xw, 0.0, N.STAIR_Z0 - 0.06), V(xw, lift, N.STAIR_Z0 - 0.01), V(xw, N.ROOF_Y + lift, N.STAIR_Z1),
            V(xw, N.ROOF_Y + lift, N.STAIR_Z1 + 0.01), V(xw, 0.0, N.STAIR_Z1 + 0.01)]
    # sides: 0 the foot's nose, 1 the top (paving instead), 2 the top's lip, 3 the north end (blocks instead), 4 the bottom
    m.extrude('mortar', prof, V(xe - xw, 0, 0), caps=(False, True), side_skip=(1, 3, 4))
    top = lambda z: stair_top(z) + lift       # noqa: E731
    stone_face_x(m, xw - 0.002, N.STAIR_Z0 - 0.06, N.STAIR_Z1 + 0.01, top, 0.0, rnd, V(-1, 0, 0))
    m.poly([V(xw, 0, N.STAIR_Z1 + 0.012), V(xe, 0, N.STAIR_Z1 + 0.012), V(xe, N.ROOF_Y + lift, N.STAIR_Z1 + 0.012),
            V(xw, N.ROOF_Y + lift, N.STAIR_Z1 + 0.012)], 'mortar', V(0, 0, 1))
    y = 0.0
    row = 0
    while y < N.ROOF_Y:                                   # the north end under the landing
        x = xw - (0.4 if row % 2 else 0.0)
        while x < xe:
            xa, xb = max(x, xw), min(x + rnd.uniform(0.7, 1.2), xe)
            yb = min(y + 0.6, N.ROOF_Y + lift)
            m.poly([V(xa, y, N.STAIR_Z1 + 0.014), V(xb, y, N.STAIR_Z1 + 0.014), V(xb, yb, N.STAIR_Z1 + 0.014),
                    V(xa, yb, N.STAIR_Z1 + 0.014)], 'stone' if rnd.random() < 0.55 else 'stone2', V(0, 0, 1))
            x = xb
        y += 0.6
        row += 1
    # paving: two slabs across, 1 m along the slope
    a, b = V(0, lift, N.STAIR_Z0), V(0, N.ROOF_Y + lift, N.STAIR_Z1)
    d = b - a
    k = math.ceil(d.length / 1.0)
    up = V(0, d.z, -d.y).normalized()
    for i in range(k):
        p0, p1 = a + d * (i / k), a + d * ((i + 1) / k)
        cuts = [xw, (xw + xe) / 2 + (0.15 if i % 2 else -0.15), xe]
        for xa, xb in zip(cuts[:-1], cuts[1:]):
            m.poly([V(xa, p0.y, p0.z), V(xb, p0.y, p0.z), V(xb, p1.y, p1.z), V(xa, p1.y, p1.z)],
                   'paving', up)
    parts = [m]
    # the rail: in its slab's frame (u along the slope, n its up, s across)
    r = Part(STAIR + '_rail')
    A, B = V(N.STAIR_RAIL_X, 0.0, N.STAIR_Z0), V(N.STAIR_RAIL_X, N.ROOF_Y, N.STAIR_Z1)
    u = (B - A).normalized()
    n = V(0, u.z, -u.y)
    s = V(1, 0, 0)
    L = (B - A).length
    H = N.STAIR_RAIL_H
    bh = (H - 0.08) / 3
    for i in range(3):
        r.frame_box('wood', A, u, n, s, -0.01, L + 0.01, i * bh + 0.004, (i + 1) * bh - 0.004, -0.11, 0.11)
    r.frame_box('wood2', A, u, n, s, -0.01, L + 0.01, 0.0, H - 0.06, -0.08, 0.08)
    r.frame_box('log', A, u, n, s, -0.04, L + 0.04, H - 0.08, H + 0.03, -0.14, 0.14)
    kp = math.ceil(L / 2.5)
    for i in range(kp + 1):
        c = L * i / kp
        r.frame_box('wood2', A, u, n, s, c - 0.09, c + 0.09, -0.05, H + 0.07, -0.135, 0.135)
        r.frame_box('iron', A, u, n, s, c - 0.11, c + 0.11, H - 0.26, H - 0.14, -0.15, 0.15)
    parts.append(r)
    # the landing's rails (KSB "KS roof landing rail W / N / S")
    w = Part(STAIR + '_landing_rails')
    boarded(w, N.LAND_X0, N.LAND_X0 + 0.2, N.ROOF_Y, N.ROOF_Y + N.PARAPET, N.LAND_Z0, N.LAND_Z1)
    boarded(w, N.LAND_X0, N.EAST_X0, N.ROOF_Y, N.ROOF_Y + N.PARAPET, N.LAND_Z1 - 0.2, N.LAND_Z1)
    boarded(w, N.EAST_X0, N.CAT_X0, N.ROOF_Y, N.ROOF_Y + N.PARAPET, N.LAND_Z0, N.LAND_Z0 + 0.2)
    parts.append(w)
    return parts


# ---------------------------------------------------------------- ④ the forge roof

def slope_frame(top, eave):
    """u from the ridge line down to the eave line (both (x, y)), n its outward up, L its length."""
    a, b = V(top[0], top[1], 0), V(eave[0], eave[1], 0)
    d = b - a
    u = d.normalized()
    n = V(-u.y, u.x, 0)
    if n.y < 0:
        n = -n
    return a, u, n, d.length


def slates(m, top, eave, z0, z1, holes, rnd, extra=0.0):
    """Courses 0.3 m down the slope, tiles 0.4 m along z with 2 cm gaps, every other course half a tile over; each tile
    2 cm over the slab at its upper edge and 4.5 cm at its lower edge (a shingle), its lower edge closed down to the slab."""
    a, u, n, L = slope_frame(top, eave)
    L += extra
    courses = math.ceil(L / 0.3)
    step = L / courses
    tiles = 0
    zz = V(0, 0, 1)
    for c in range(courses):
        u0, u1 = c * step, (c + 1) * step
        z = z0 - (0.2 if c % 2 else 0.0)
        while z < z1:
            za, zb = max(z, z0) + 0.01, min(z + 0.4, z1) - 0.01
            mid = a + u * ((u0 + u1) / 2)
            hit = any(h[0] - 0.05 < mid.x < h[1] + 0.05 and h[2] - 0.05 < (za + zb) / 2 < h[3] + 0.05 for h in holes)
            if zb - za > 0.05 and not hit:
                sw = 'slateA' if rnd.random() < 0.6 else 'slateB'
                p00 = a + u * u0 + n * 0.02
                p10 = a + u * u1 + n * 0.045
                m.poly([p00 + zz * za, p10 + zz * za, p10 + zz * zb, p00 + zz * zb], sw, n)
                q = a + u * u1
                m.poly([q + n * 0.045 + zz * za, q + n * 0.045 + zz * zb, q + zz * zb, q + zz * za], sw, u)
                tiles += 1
            z += 0.4
    # a dark underlay 8 mm over the slab: the dressing hides the slab, and the tiles' 2 cm gaps would show the roof's inside
    m.poly([a + n * 0.008 + zz * z0, a + u * L + n * 0.008 + zz * z0, a + u * L + n * 0.008 + zz * z1, a + n * 0.008 + zz * z1], 'under', n)
    return tiles


def forge_roof():
    """KSX_4: blue-grey slates on both slopes, round timbers along the eaves and the catwalk's west edge, the catwalk's
    boards over its (kept) deck with skirts and iron brackets, its east rail boarded, the ridge cap timbered with iron
    straps, the gutter's lip and cross walls in stone, its floor in slabs, the sweep's ladders orange. No gables: the roof runs into
    the south bar (z 18) and the wing-end tower (z 82)."""
    rnd = random.Random(1212)
    parts = []
    holes = [(N.CHIM_X - N.CHIM_W / 2, N.CHIM_X + N.CHIM_W / 2, cz - N.CHIM_W / 2, cz + N.CHIM_W / 2) for cz in N.CHIMNEY_Z]
    w = Part(ROOF + '_slates_W')
    tiles = slates(w, (N.CAT_X0, N.ROOF_Y), (N.GUTTER_X1, N.EAVE_Y), N.WING_Z0, N.WING_Z1, [], rnd)
    gaps = [(cz - 0.65, cz + 0.65) for cz in N.CHIMNEY_Z]
    log_z(w, 'log', N.CAT_X0 - 0.12, N.ROOF_Y - 0.1, 0.12, N.WING_Z0, N.WING_Z1, gaps)
    parts.append(w)
    e = Part(ROOF + '_slates_E')
    tiles += slates(e, (N.CAT_X1, N.ROOF_Y), (N.EAST_X1, N.EAVE_Y), N.WING_Z0, N.WING_Z1, holes, rnd, extra=0.3)
    log_z(e, 'log', N.EAST_X1 + 0.12, N.EAVE_Y - 0.2, 0.16, N.WING_Z0 - 0.05, N.WING_Z1 + 0.05)
    parts.append(e)
    # the catwalk (KSB "KS ridge catwalk", kept floor x 34..36, top 7, 0.4 deep; z 47..82 - its south 3 m are the landing)
    c = Part(ROOF + '_catwalk')
    z = N.LAND_Z1
    while z < N.CAT_Z1 - 0.01:
        zb = min(z + 0.3, N.CAT_Z1)
        c.aabb('wood', N.CAT_X0 - 0.01, N.CAT_X1 + 0.01, N.ROOF_Y - 0.03, N.ROOF_Y + 0.012, z + 0.004, zb - 0.004)
        z = zb
    c.aabb('wood2', N.CAT_X0 + 0.02, N.CAT_X1 - 0.02, N.ROOF_Y + 0.003, N.ROOF_Y + 0.006, N.LAND_Z1, N.CAT_Z1)
    for x0, x1 in ((N.CAT_X0 - 0.03, N.CAT_X0 - 0.01), (N.CAT_X1 + 0.01, N.CAT_X1 + 0.03)):
        c.aabb('wood2', x0, x1, N.ROOF_Y - N.DECK_T - 0.02, N.ROOF_Y + 0.02, N.LAND_Z1, N.CAT_Z1 + 0.01)
    z = N.LAND_Z1 + 1.0
    while z < N.CAT_Z1:
        for x0, x1 in ((N.CAT_X0 - 0.06, N.CAT_X0 - 0.02), (N.CAT_X1 + 0.02, N.CAT_X1 + 0.06)):
            c.aabb('iron', x0, x1, N.ROOF_Y - 0.32, N.ROOF_Y + 0.025, z - 0.12, z + 0.12)
        z += 2.0
    boarded(c, N.CAT_X1 - 0.15, N.CAT_X1, N.ROOF_Y, N.ROOF_Y + N.PARAPET, N.LAND_Z1, N.CAT_Z1)
    parts.append(c)
    # the ridge cap south of the landing (KSB "KS ridge cap": x 34..36, y 6..7.8, z 18..44)
    x0, x1, y0, y1, z0, z1 = N.RIDGE_CAP
    rc = Part(ROOF + '_ridge_cap')
    rc.aabb('wood', x0 - 0.02, x1 + 0.02, y0 - 0.02, y1 + 0.02, z0 - 0.02, z1 + 0.02)
    rc.aabb('wood2', (x0 + x1) / 2 - 0.1, (x0 + x1) / 2 + 0.1, y0 + 0.3, y1 - 0.3, z0 + 0.2, z1 - 0.2)    # hidden rib
    log_z(rc, 'log', (x0 + x1) / 2, y1 + 0.02, 0.2, z0 - 0.04, z1 + 0.02)
    z = z0 + 1.5
    while z < z1 - 0.5:
        rc.aabb('iron', x0 - 0.05, x1 + 0.05, y0 + 0.25, y1 + 0.07, z - 0.08, z + 0.08)
        z += 3.0
    parts.append(rc)
    # the gutter: the lip (x 30..30.2, 1 m, z 44..82) and the three cross walls in stone blocks, its floor in slabs
    gu = Part(ROOF + '_gutter')
    z, k = N.LAND_Z0, 0
    while z < N.WING_Z1 - 0.01:
        zb = min(z + 0.8, N.WING_Z1)
        gu.aabb('stone' if k % 2 else 'stone2', N.EAST_X0 - 0.01, N.EAST_X0 + 0.21, N.EAVE_Y, N.EAVE_Y + N.LIP + 0.015, z, zb, skip=('-y',))
        z, k = zb, k + 1
    for gz in N.GUTTER_WALLS:
        xm = (N.EAST_X0 + 0.2 + N.GUTTER_X1 + 0.11) / 2
        for xa, xb, sw in ((N.EAST_X0 + 0.2, xm, 'stone'), (xm, N.GUTTER_X1 + 0.11, 'stone2')):
            gu.aabb(sw, xa, xb, N.EAVE_Y, N.EAVE_Y + 1.515, gz - 0.16, gz + 0.16, skip=('-y',))
    zz = N.WING_Z0
    while zz < N.WING_Z1 - 0.01:
        zb = min(zz + 1.0, N.WING_Z1)
        xs = [N.EAST_X0 + 0.2, (N.EAST_X0 + N.GUTTER_X1) / 2 + rnd.uniform(-0.2, 0.2), N.GUTTER_X1 + 0.05]
        for xa, xb in zip(xs[:-1], xs[1:]):
            gu.poly([V(xa, N.EAVE_Y + 0.012, zz), V(xb, N.EAVE_Y + 0.012, zz), V(xb, N.EAVE_Y + 0.012, zb),
                     V(xa, N.EAVE_Y + 0.012, zb)], 'paving', V(0, 1, 0))
        zz = zb
    parts.append(gu)
    # the sweep's ladders (KSB "KS sweep's ladder", held: slabs 1 m wide, 0.1 over the 60 degree roof) - climb orange
    la = Part(ROOF + '_ladders')
    a, u, n, L = slope_frame((N.GUTTER_X1, N.EAVE_Y), (N.CAT_X0, N.ROOF_Y))
    zv = V(0, 0, 1)
    for cz in N.CHIMNEY_Z:
        for s0, s1 in ((-0.51, -0.37), (0.37, 0.51)):
            la.frame_box('orange2', a, u, n, zv, -0.02, L + 0.01, 0.0, 0.15, cz + s0, cz + s1)
        k = math.floor(L / 0.3)
        for i in range(1, k + 1):
            c0 = L * i / (k + 1)
            la.frame_box('orange', a, u, n, zv, c0 - 0.035, c0 + 0.035, 0.075, 0.135, cz - 0.38, cz + 0.38)
    parts.append(la)
    return parts, tiles


# ---------------------------------------------------------------- export and places (ks_unity_export.py's way)

def export(objects, name, atlas_path):
    folder = os.path.join(OUT_MODELS, name)
    os.makedirs(folder, exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    for ob in objects:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(folder, name + '.fbx'), use_selection=True, object_types={'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_tspace=True,
                             add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False)
    import shutil
    shutil.copyfile(atlas_path, os.path.join(folder, name + '_BaseColor.png'))
    tris = sum(sum(len(p.vertices) - 2 for p in ob.data.polygons) for ob in objects)
    print('z2_r1095: exported %s  %d objects  %d triangles' % (name, len(objects), tris))
    return tris


def unity_place(name, M_game):
    u = M_game @ R
    return {'m': 'Z2/' + name, 'x': [round(u[r][c], 5) for r in range(3) for c in range(4)]}


def write_places(places):
    with open(PART_JSON, encoding='utf-8') as f:
        part = json.load(f)
    keys = {'Z2/' + n for n in MINE}
    kept = [p for p in part['places'] if p['m'] not in keys]
    part['places'] = kept + places
    counts = {}
    for p in part['places']:
        counts[p['m']] = counts.get(p['m'], 0) + 1
    part['counts'] = counts
    with open(PART_JSON, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(part, f, indent=0)
    # the merged file: read now (other zones' sessions may have changed it), only this script's entries replaced
    with open(DRESSING, encoding='utf-8') as f:
        merged = json.load(f)
    before = len(merged['places'])
    others = [p for p in merged['places'] if p['m'] not in keys]
    merged['places'] = others + places
    with open(DRESSING, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(merged, f, separators=(',', ':'))
    print('z2_r1095: ks_Z2.json %d places, ks_dressing.json %d -> %d places' % (len(part['places']), before, len(merged['places'])))


# ---------------------------------------------------------------- previews

def atlas_material(img):
    m = bpy.data.materials.new('z2_r1095_atlas')
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = img
    tex.interpolation = 'Closest' if False else 'Linear'
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value = 0.75
    return m


def flat_material(name, hx, rough=0.8):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    rgb = srgb(hx)
    lin = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in rgb]
    bsdf.inputs['Base Color'].default_value = (*lin, 1.0)
    bsdf.inputs['Roughness'].default_value = rough
    return m


def context_scene(col):
    """What stands round the new models in the game, roughly: the yard and the ring's sand, the forge wing's walls, the
    violet plinths (the mover colour stays), the pads, the flag poles, and zone 2's R1090 models from Resources."""
    def box(name, mat, x0, x1, y0, y1, z0, z1):
        p = Part(name)
        p.aabb('wood', x0, x1, y0, y1, z0, z1)
        ob = mesh_object(p, col, 1)
        ob.data.materials.append(mat)
        return ob
    yard, sand, wall, violet, pad, wood, grey = (flat_material('c_yard', '#d9ccb4', 0.9), flat_material('c_sand', '#e4cfa3', 0.95),
                                                 flat_material('c_wall', '#e3d3bb', 0.85), flat_material('c_mover', '#a99ce8', 0.5),
                                                 flat_material('c_pad', '#cfc6b4', 0.85), flat_material('c_wood', '#9b6b3e', 0.8),
                                                 flat_material('c_floor', '#bdb9b1', 0.9))
    box('c_yard_S', yard, -40, 30, -1, 0, 0, N.DITCH_Z0 - 0.5)
    box('c_yard_N', yard, -40, 30, -1, 0, N.DITCH_Z1 + 0.5, 112)
    box('c_yard_E', yard, 26, 40, -1, -0.001, 0, 112)
    box('c_ditch_floor', grey, N.DITCH_X0, N.DITCH_X1, N.DITCH_Y - 1, N.DITCH_Y, N.DITCH_Z0, N.DITCH_Z1)
    for zc0, zc1 in ((N.RING_Z - N.RING_R, N.DITCH_Z0 - 0.5), (N.DITCH_Z1 + 0.5, N.RING_Z + N.RING_R)):
        p = Part('c_sand')
        prof = []
        for i in range(97):
            a = 2 * math.pi * i / 96
            prof.append((N.RING_X + N.RING_R * math.cos(a), N.RING_Z + N.RING_R * math.sin(a)))
        pts = [V(x, 0.003, min(max(z, zc0), zc1)) for x, z in prof]
        p.poly(pts, 'wood', V(0, 1, 0))
        ob = mesh_object(p, col, 1)
        ob.data.materials.append(sand)
    box('c_forge', wall, N.EAST_X0, N.EAST_X1, 0, N.EAVE_Y, N.WING_Z0, N.WING_Z1)
    box('c_roof_landing', flat_material('c_rest', '#5dcaa5', 0.8), N.LAND_X0, N.CAT_X1, N.ROOF_Y - 0.4, N.ROOF_Y, N.LAND_Z0, N.LAND_Z1)
    box('c_catwalk_deck', grey, N.CAT_X0, N.CAT_X1, N.ROOF_Y - 0.4, N.ROOF_Y, N.CAT_Z0, N.CAT_Z1)
    for x, z in N.PAD_NORTH + N.PAD_SOUTH:
        box('c_pad', pad, x - 2.5, x + 2.5, 0, 0.01, z - 2.5, z + 2.5)
    for x, z in N.PAD_NORTH:
        for r, y0, y1 in ((N.KN_STEP_D / 2, 0, N.KN_STEP), (N.KN_TOP_D / 2, N.KN_STEP, N.KN_TOP)):
            p = Part('c_plinth')
            p.extrude('wood', [V(x + r * math.cos(2 * math.pi * i / 24), y0, z + r * math.sin(2 * math.pi * i / 24)) for i in range(24)], V(0, y1 - y0, 0))
            ob = mesh_object(p, col, 1)
            ob.data.materials.append(violet)
    for (nx, nz), (sx, sz) in zip(N.PAD_NORTH, N.PAD_SOUTH):
        for fx, fz in ((nx - N.PAD / 2 - 0.4, nz + 1.5), (sx + N.PAD / 2 + 0.4, sz - 1.5)):
            box('c_pole', wood, fx - 0.05, fx + 0.05, 0, N.FLAG_POLE_H, fz - 0.05, fz + 0.05)
    # zone 2's R1090 models where ks_Z2.json puts them
    with open(PART_JSON, encoding='utf-8') as f:
        places = json.load(f)['places']
    cache = {}
    for p in places:
        key = p['m']
        name = key.split('/')[-1]
        if name in MINE:
            continue
        folder = os.path.join(REPO, 'Assets', 'Resources', 'KnightStables', 'Models', key)
        if key not in cache:
            before = set(bpy.data.objects)
            bpy.ops.import_scene.fbx(filepath=os.path.join(folder, name + '.fbx'), axis_forward='-Z', axis_up='Y',
                                     bake_space_transform=True)
            obs = [o for o in bpy.data.objects if o not in before]
            tex = [f for f in os.listdir(folder) if f.lower().endswith('.png') and 'normal' not in f.lower() and 'metallic' not in f.lower()]
            mat = None
            if tex:
                img = bpy.data.images.load(os.path.join(folder, sorted(tex, key=lambda f: 'basecolor' not in f.lower())[0]))
                mat = atlas_material(img)
            for o in obs:
                if o.type == 'MESH' and mat:
                    o.data.materials.clear()
                    o.data.materials.append(mat)
                for c in list(o.users_collection):
                    c.objects.unlink(o)
            cache[key] = [o for o in obs if o.type == 'MESH']
        x = p['x']
        U = Matrix(((x[0], x[1], x[2], x[3]), (x[4], x[5], x[6], x[7]), (x[8], x[9], x[10], x[11]), (0, 0, 0, 1)))
        W = S @ (U @ R) @ S
        for src in cache[key]:
            o = bpy.data.objects.new(src.name + '_inst', src.data)
            col.objects.link(o)
            o.matrix_world = W @ src.matrix_world


VIEWS = {   # camera, target (game frame), lens; the concept sheet it is set beside
    'ring': ((-24.0, 20.0, 18.0), (2.0, -1.0, 52.0), 28.0, 'KSX_3_training_ring.png'),
    'roof': ((33.2, 9.3, 45.3), (35.4, 6.9, 76.0), 26.0, 'KSX_4_forge_roof.png'),
    'stair': ((8.0, 8.5, 22.0), (30.0, 3.5, 42.0), 30.0, 'KSX_0_overview.png'),
    'ditch': ((-9.0, 3.2, 40.0), (-3.0, -1.5, 52.0), 26.0, 'KSX_3_training_ring.png'),
}


def render(view, res, samples):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.view_settings.view_transform = 'Standard'
    if sc.world is None:
        w = bpy.data.worlds.new('sky')
        w.use_nodes = True
        bg = w.node_tree.nodes.get('Background')
        bg.inputs['Color'].default_value = (0.55, 0.72, 0.95, 1.0)
        bg.inputs['Strength'].default_value = 0.9
        sc.world = w
        sun = bpy.data.lights.new('sun', 'SUN')
        sun.energy, sun.angle = 3.2, math.radians(3.0)
        so = bpy.data.objects.new('sun', sun)
        sc.collection.objects.link(so)
        so.rotation_euler = (math.radians(48.0), 0.0, math.radians(35.0))
    (cx, cy, cz), (tx, ty, tz), lens, _ = VIEWS[view]
    cam = bpy.data.cameras.new('cam_' + view)
    cam.lens = lens
    cam.clip_end = 500.0
    ob = bpy.data.objects.new('cam_' + view, cam)
    sc.collection.objects.link(ob)
    loc, tgt = to_blender(V(cx, cy, cz)), to_blender(V(tx, ty, tz))
    ob.location = loc
    ob.rotation_euler = (tgt - loc).to_track_quat('-Z', 'Y').to_euler()
    sc.camera = ob
    out = os.path.join(PREVIEW, 'r1095_%s.png' % view)
    sc.render.filepath = out
    bpy.ops.render.render(write_still=True)
    return out


def pixels(img):
    a = np.empty(img.size[0] * img.size[1] * 4, np.float32)
    img.pixels.foreach_get(a)
    return a.reshape(img.size[1], img.size[0], 4)


def compare(view, shot):
    """The concept sheet (left, scaled to the shot's height) and the shot (right) as one JPG."""
    sheet = bpy.data.images.load(os.path.join(EXACT, VIEWS[view][3]))
    pic = bpy.data.images.load(shot)
    h = pic.size[1]
    sheet.scale(int(round(sheet.size[0] * h / sheet.size[1])), h)
    a, b = pixels(sheet), pixels(pic)
    gap = np.ones((h, 12, 4), np.float32)
    both = np.concatenate([a, gap, b], axis=1)
    out = bpy.data.images.new('cmp_' + view, both.shape[1], h, alpha=False)
    out.pixels.foreach_set(both.reshape(-1))
    path = os.path.join(PREVIEW, 'r1095_compare_%s.jpg' % view)
    out.filepath_raw = path
    out.file_format = 'JPEG'
    bpy.context.scene.render.image_settings.quality = 88
    out.save()
    return path


# ---------------------------------------------------------------- main

def args():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    o = {'export': '0', 'render': '1', 'views': 'ring,roof,stair,ditch', 'res': '1280x720', 'samples': '16'}
    for i in range(0, len(a) - 1, 2):
        o[a[i].lstrip('-')] = a[i + 1]
    return o


def main():
    o = args()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(PREVIEW, exist_ok=True)
    atlas_path = os.path.join(PREVIEW, 'z2_r1095_atlas.png')
    img = atlas(atlas_path)
    mat = atlas_material(img)
    col = bpy.data.collections.new('Z2_R1095')
    bpy.context.scene.collection.children.link(col)

    bay, post = fence_bay(), fence_end_post()
    bays, posts = fence_places()
    ditch_parts = ditch()
    stair_parts = forge_stair()
    roof_parts, tiles = forge_roof()
    groups = {FENCE_BAY: [bay], FENCE_POST: [post], DITCH: ditch_parts, STAIR: stair_parts, ROOF: roof_parts}
    obs = {}
    for name, parts in groups.items():
        obs[name] = []
        for i, p in enumerate(parts):
            ob = mesh_object(p, col, 1095 + i)
            ob.data.materials.append(mat)
            obs[name].append(ob)
    report = {'fence bays': len(bays), 'fence end posts': len(posts), 'slates': tiles,
              'triangles': {n: sum(p.tris() for p in parts) for n, parts in groups.items()}}
    print('z2_r1095:', json.dumps(report))

    places = [unity_place(FENCE_BAY, M) for M in bays] + [unity_place(FENCE_POST, M) for M in posts]
    places += [unity_place(n, Matrix.Identity(4)) for n in (DITCH, STAIR, ROOF)]
    if o['export'] == '1':
        for name, ob_list in obs.items():
            export(ob_list, name, atlas_path)
        write_places(places)

    if o['render'] == '1':
        # the fence's library objects stay at the origin: lay the placed copies for the pictures, hide the originals
        for ob in obs[FENCE_BAY] + obs[FENCE_POST]:
            ob.hide_render = True
        for name, mats in ((FENCE_BAY, bays), (FENCE_POST, posts)):
            for M in mats:
                c = bpy.data.objects.new(name + '_place', obs[name][0].data)
                col.objects.link(c)
                c.matrix_world = S @ M @ S
        ctx = bpy.data.collections.new('context')
        bpy.context.scene.collection.children.link(ctx)
        context_scene(ctx)
        w, h = (int(v) for v in o['res'].split('x'))
        for view in o['views'].split(','):
            shot = render(view, (w, h), int(o['samples']))
            print('z2_r1095: rendered', shot, '->', compare(view, shot))


main()
