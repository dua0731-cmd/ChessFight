"""Block masonry like the concept sheet (ref1_style_sheet.jpg) and the asset pictures: every stone its own chunky block
with soft rounded edges, a mortar gap between, a little in or out of the face, and its own tone (a random UV offset into
the large-patch stone texture). Shared by build_z1.py (the assets) and Rules/Z1/z1_rules.py (the rules' walls), so the
walls and the assets read as the same stone (user 12-12: "벽돌 재질이랑 느낌이 시트 처럼").

Blender coordinates: X, Y horizontal, Z up. A wall runs `along` X (its depth along Y) or along Y (its depth along X).
"""
import bmesh
import bpy
from mathutils import Matrix, Vector

TILE = 2.0          # metres per stone-texture tile
GAP = .035          # mortar joint


def rounded_box(size, bevel=.07, segs=3):
    """A box centred on the origin with soft rounded edges (the sheet's toy-like stones)."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    b = min(bevel, .4 * min(size))
    if b > .002:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=b, segments=segs, profile=.5, affect='EDGES', clamp_overlap=True)
    bm.normal_update()
    return bm


def planar_uv(bm, off=(0.0, 0.0), tile=TILE):
    uv = bm.loops.layers.uv.get('UVMap') or bm.loops.layers.uv.new('UVMap')
    for f in bm.faces:
        n = f.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        a, b = [i for i in range(3) if i != ax]
        for lp in f.loops:
            lp[uv].uv = (lp.vert.co[a] / tile + off[0], lp.vert.co[b] / tile + off[1])


def add(target, piece, matrix, mat_index, smooth=True):
    """Move piece by matrix, give it a material, append it to the target bmesh; frees piece."""
    bmesh.ops.transform(piece, matrix=matrix, verts=piece.verts)
    for f in piece.faces:
        f.material_index = mat_index
        f.smooth = smooth
    me = bpy.data.meshes.new('tmp_masonry')
    piece.to_mesh(me)
    piece.free()
    target.from_mesh(me)
    bpy.data.meshes.remove(me)


def stone(target, mat_index, size, centre, rnd, bevel=.07, segs=3):
    """One rounded stone at centre (Blender coordinates), its own tone."""
    bm = rounded_box(size, bevel, segs)
    planar_uv(bm, (rnd.random(), rnd.random()))
    add(target, bm, Matrix.Translation(Vector(centre)), mat_index)


def lengths(total, rnd, lo, hi):
    out, left = [], total
    while left > hi:
        L = rnd.uniform(lo, hi)
        if left - L < lo:
            L = left / 2
        out.append(L)
        left -= L
    out.append(left)
    return out


def rects(u0, u1, v0, v1, course, rnd, lo, hi, keep=None):
    """Course by course, the stones' (u0, u1, v0, v1) on a face, joints staggered. keep(a, b, c, d) -> False drops a
    stone; one that fails is split in two (down to lo / 2) before it is dropped."""
    n = max(1, round((v1 - v0) / course))
    h = (v1 - v0) / n
    out = []
    for i in range(n):
        a = v0 + i * h
        ls = lengths(u1 - u0, rnd, lo, hi)
        if i % 2 and len(ls) > 1:            # stagger the joints: half of the first stone goes to the end
            half = ls[0] / 2
            ls = [half] + ls[1:] + [half]
        u = u0
        for L in ls:
            todo = [(u, u + L)]
            while todo:
                s, e = todo.pop()
                if keep is None or keep(s, e, a, a + h):
                    out.append((s, e, a, a + h))
                elif e - s > lo * .5:
                    m = (s + e) / 2
                    todo += [(s, m), (m, e)]
            u += L
    return out


def face(target, mat_index, along, w, depth, u0, u1, v0, v1, rnd, course=.55, lo=.55, hi=1.1, keep=None,
         jitter=.025, bevel=.07, gap=GAP, floor=None, segs=3):
    """Stones over one face. along 'X': u is x, the stones' depth runs along y centred on w; along 'Y': u is y, depth on x.
    Each stone is 0 .. 2 x jitter deeper than `depth` (both sides) and shifted a little, so the face is not flat.
    floor(s, e) -> the lowest a stone spanning s .. e may start (an arch): its foot is raised to it, or it is dropped if
    less than 0.12 m is left."""
    n = 0
    for s, e, a, b in rects(u0, u1, v0, v1, course, rnd, lo, hi, keep):
        if floor is not None:
            a = max(a, floor(s, e))
            if b - a < .12:
                continue
        L, H = e - s - gap, b - a - gap
        if L <= .03 or H <= .03:
            continue
        d = depth + rnd.uniform(0.0, 2 * jitter)
        dw = rnd.uniform(-jitter, jitter) * .5
        size = (L, d, H) if along == 'X' else (d, L, H)
        c = ((s + e) / 2, w + dw, (a + b) / 2) if along == 'X' else (w + dw, (s + e) / 2, (a + b) / 2)
        stone(target, mat_index, size, c, rnd, bevel, segs)
        n += 1
    return n
