"""Zone 2's timber framing, made by hand in Blender (R1080 12-13, the user: "직접 블렌더에서 만들어" - the structure
sheets Z2_S1 / Z2_S2 built here instead of through Tripo).

A framed plank face as sheet Z2_S1 draws its parts: horizontal honey planks, a thick rail at the foot and the top of each
storey, square posts at the corners and every ~2 m with three dark iron bands, a big X brace of square timbers in every
other bay with iron plates where it meets the rails. Posts stand on their own (the planks and rails stop at them), so
two faces meeting at a corner share one post.

Frame: the model's own (Blender x, y, z up); a face lies in a vertical plane x = c (axis 'y') or y = c (axis 'x') and
stands proud of it toward `normal` (+1 / -1 along the plane's axis), 6 mm off the plane so the block behind it (its
collider, its stone) never shows through or fights it.
"""
import math

from mathutils import Matrix, Vector

import z2_make_common as C
import z2_floor as F

OFF = 0.006         # off the block's face
PLANK_T = 0.06      # plank depth
RAIL = (0.30, 0.14)  # rail height, depth proud of the planks' front
POST = (0.34, 0.22)  # post width, depth proud of the planks' front
BRACE = (0.22, 0.09)  # brace width, depth proud of the planks' front


def kit(folder, name):
    k = F.kit(folder, name, beam=True)
    k['frame'] = C.material(name + '_frame', (0.55, 0.25, 0.07), 0.7,
                            image=F._copy('Z2_A03_timber_rail', '_wood', folder, name, '_frame'))
    return k


def _at(axis, c, normal, u, d, h):
    """A point on a face: u along it, d out of it (toward normal), h up."""
    if axis == 'x':
        return Vector((u, c + normal * d, h))
    return Vector((c + normal * d, u, h))


def _size(axis, su, sd, sh):
    return (su, sd, sh) if axis == 'x' else (sd, su, sh)


def slab(p, mat, axis, c, normal, u0, u1, d0, d1, h0, h1, bevel=0.02):
    """A box on the face: u0..u1 along it, d0..d1 out of it, h0..h1 up."""
    centre = _at(axis, c, normal, (u0 + u1) / 2, (d0 + d1) / 2, (h0 + h1) / 2)
    p.box(mat, tuple(centre), _size(axis, u1 - u0, d1 - d0, h1 - h0), bevel=bevel)


def post(p, k, axis, c, normal, u, h0, h1, bands=True):
    w, d = POST
    d0 = OFF
    slab(p, k['frame'], axis, c, normal, u - w / 2, u + w / 2, d0, d0 + PLANK_T + d, h0, h1, bevel=0.03)
    if bands:
        for hb in (h0 + 0.35, (h0 + h1) / 2, h1 - 0.35):
            slab(p, k['iron'], axis, c, normal, u - w / 2 - 0.012, u + w / 2 + 0.012, d0 - 0.002, d0 + PLANK_T + d + 0.012,
                 hb - 0.07, hb + 0.07, bevel=0.006)


def brace(p, k, axis, c, normal, ua, ub, ha, hb):
    """One diagonal from (ua, ha) to (ub, hb) on the face."""
    w, d = BRACE
    a, b = Vector((ua, ha)), Vector((ub, hb))
    L = (b - a).length
    ang = math.atan2(b.y - a.y, b.x - a.x)
    mid = (a + b) / 2
    centre = _at(axis, c, normal, mid.x, OFF + PLANK_T + d / 2, mid.y)
    # turn about the face's normal: the box's long side (local x) along the diagonal
    if axis == 'x':
        rot = Matrix.Rotation(-ang, 3, 'Y')
        size = (L, d, w)
    else:
        rot = Matrix.Rotation(ang, 3, 'X')
        size = (d, L, w)
    p.box(k['frame'], tuple(centre), size, bevel=0.02, rot=rot)


def storey(p, k, axis, c, normal, u0, u1, h0, h1, posts, braces=True, top_rail=True, plank_edges=None):
    """One storey of a framed face: planks between u0..u1 and h0..h1, rails, posts at `posts` (u), an X brace in every
    other bay. plank_edges=(a, b) lets the planks run past u0 / u1 to meet a neighbouring face's post."""
    pu0, pu1 = plank_edges or (u0, u1)
    n = max(1, int(round((h1 - h0) / 0.3)))
    dh = (h1 - h0) / n
    for i in range(n):
        ha = h0 + i * dh
        sink = 0.004 if i % 2 else 0.0
        slab(p, k['plank'], axis, c, normal, pu0, pu1, OFF, OFF + PLANK_T - sink, ha + 0.008, ha + dh - 0.008, bevel=0.01)
    rh, rd = RAIL
    slab(p, k['frame'], axis, c, normal, u0, u1, OFF, OFF + PLANK_T + rd, h0, h0 + rh)
    if top_rail:
        slab(p, k['frame'], axis, c, normal, u0, u1, OFF, OFF + PLANK_T + rd, h1 - rh, h1)
    for u in posts:
        post(p, k, axis, c, normal, u, h0, h1)
    if braces:
        ps = sorted(posts)
        for j in range(len(ps) - 1):
            if j % 2:
                continue
            ua, ub = ps[j] + POST[0] / 2, ps[j + 1] - POST[0] / 2
            if ub - ua < 0.8:
                continue
            ha, hb = h0 + rh, h1 - (rh if top_rail else 0.0)
            brace(p, k, axis, c, normal, ua, ub, ha, hb)
            brace(p, k, axis, c, normal, ua, ub, hb, ha)
            for (uu, hh) in ((ua, ha), (ub, ha), (ua, hb), (ub, hb)):
                slab(p, k['iron'], axis, c, normal, uu + (0.14 if uu == ua else -0.14) - 0.12, uu + (0.14 if uu == ua else -0.14) + 0.12,
                     OFF + PLANK_T + rd, OFF + PLANK_T + rd + 0.012, hh + (0.15 if hh == ha else -0.15) - 0.12, hh + (0.15 if hh == ha else -0.15) + 0.12,
                     bevel=0.004)


def posts_every(u0, u1, step=2.0):
    n = max(1, int(round((u1 - u0) / step)))
    return [u0 + (u1 - u0) * i / n for i in range(n + 1)]
