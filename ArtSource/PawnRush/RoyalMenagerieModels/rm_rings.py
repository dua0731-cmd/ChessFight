"""Ring-shaped pieces of the royal menagerie (R1121 step 6, 12-21): the tiers, pens' floors, the pond's bed and the chess
steps are graybox Ring()s - 4-degree box slices round the cage's middle (RoyalMenagerieBuilder.Ring / Slices). Here they
are rebuilt as smooth curved blocks from the same numbers (RoyalMenagerieTimes), 2-4 cm proud of the slices' faces so
the colliders stay inside.

Bearings as RoyalMenagerieTimes.P: Unity (r sin b, y, CZ + r cos b); Blender (r sin b, CZ + r cos b, y).
"""
import math

import bmesh
from mathutils import Vector

import rm_kit as k
import rm_t0_winch as w

CZ = 54.0
TIER_R0, TIER_R1 = 36.0, 53.8
L1, L2, L3 = 4.4, 8.8, 13.2
PROUD = .035          # the model's faces outside the slices' (a chord's corners reach r0 / cos 2 deg, 2.2 cm at r 36)


def P(b, r, y=0.0):
    a = math.radians(b)
    return Vector((r * math.sin(a), CZ + r * math.cos(a), y))


def out_dir(b):
    a = math.radians(b)
    return Vector((math.sin(a), math.cos(a), 0))


def sector(bm, b0, b1, r0, r1, y0, y1, seg=2.0):
    """A closed curved block into bm: bearings b0..b1, radii r0..r1, heights y0..y1."""
    if b1 < b0:
        b0, b1 = b1, b0
    n = max(1, int(math.ceil((b1 - b0) / seg)))
    ring = []
    for i in range(n + 1):
        b = b0 + (b1 - b0) * i / n
        ring.append([bm.verts.new(P(b, r, y)) for r, y in ((r0, y0), (r1, y0), (r1, y1), (r0, y1))])
    for i in range(n):
        a, c = ring[i], ring[i + 1]
        for j in range(4):
            j1 = (j + 1) % 4
            bm.faces.new((a[j], a[j1], c[j1], c[j]))
    bm.faces.new(list(reversed(ring[0])))
    bm.faces.new(ring[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


def block(name, col, slot, b0, b1, r0, r1, y0, y1, seg=2.0, bev=.02):
    bm = bmesh.new()
    sector(bm, b0, b1, r0, r1, y0, y1, seg)
    return w._obj(name, bm, col, (slot,), (0, 0, 0), bev)


def panels(name, col, slot, b0, b1, r, y0, y1, depth=.06, width=1.3, seg=2.0, bev=.018, outward=False):
    """A row of curved stone panels on a ring face at radius r (the pit side: they stand in front of it, toward the
    middle; `outward`: on the outer face), each about `width` wide, butted so their bevels read as the joints."""
    if b1 < b0:
        b0, b1 = b1, b0
    arc = math.radians(b1 - b0) * r
    n = max(1, int(round(arc / width)))
    parts = []
    for i in range(n):
        a0 = b0 + (b1 - b0) * i / n
        a1 = b0 + (b1 - b0) * (i + 1) / n
        ra, rb = (r, r + depth) if outward else (r - depth, r)
        parts.append(block(name, col, slot, a0, a1, ra, rb, y0, y1, seg, bev))
    return parts


def hring(name, col, slot, R, r, c, seg=48, sides=8):
    """A flat torus (lying in the ground's plane) round c: ring radius R, tube radius r."""
    prof = [(R + r * math.cos(2 * math.pi * i / sides), r * math.sin(2 * math.pi * i / sides)) for i in range(sides + 1)]
    return w._obj(name, k.lathe(prof, seg, smooth=True), col, (slot,), c, None)


OVER = .10            # the coping over a tier's end: this far out from the end's plane


def end_coping(col, b, way, r0, r1, y0, y1, back=.34):
    """The coping over a tier's end at bearing b that looks toward `way` (+-1): a straight stone, as wide as the ring's."""
    a = math.radians(b)
    n = Vector((math.cos(a), -math.sin(a), 0)) * way
    bm = bmesh.new()
    foot = [bm.verts.new(P(b, r, y0) + n * o) for r, o in ((r0, OVER), (r1, OVER), (r1, -back), (r0, -back))]
    top = bmesh.ops.extrude_face_region(bm, geom=[bm.faces.new(foot)])["geom"]
    bmesh.ops.translate(bm, verts=[v for v in top if isinstance(v, bmesh.types.BMVert)], vec=(0, 0, y1 - y0))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return w._obj("RM tier coping", bm, col, ("marble",), (0, 0, 0), .03)


def tier_face(col, b0, b1, y0, y1, top_slot="paving", coping=True, r0=TIER_R0, r1=TIER_R1,
              face_slot="panel", ends=(True, True), outer=True, face=True, turns=(False, False)):
    """A tier's dress (sheet A02): its walked top, the pit face in cream panels on a plinth, a marble coping on the pit
    edge, the outer face and the open ends plain stone. face=False: no pit face and no ends - the tall walls are laid
    stone (rm_ashlar.tier_wall, 12-27; the user had their mint band taken off). turns: the coping goes on over that end
    (at b0's and b1's side, whichever is lower first)."""
    parts = []
    lo, hi = (b0, b1) if b0 < b1 else (b1, b0)
    rin = r0 - PROUD
    # the top: a slab the walked face's height + 2.5 cm, from the coping back to the bars
    if top_slot:
        parts.append(block("RM tier top", col, top_slot, lo, hi, rin + (.32 if coping else 0), r1 + PROUD, y1 - .06, y1 + .025))
    if coping:
        more = math.degrees(OVER / rin)
        parts.append(block("RM tier coping", col, "marble", lo - more * turns[0], hi + more * turns[1], rin - .06, rin + .34, y1 - .14, y1 + .05, bev=.03))
        for turn, b, way in zip(turns, (lo, hi), (-1, 1)):
            if turn:
                parts.append(end_coping(col, b, way, rin + .345, r1 + PROUD, y1 - .14, y1 + .05))
    if not face:
        if outer:
            parts.append(block("RM tier back", col, "stone", lo, hi, r1, r1 + PROUD, y0, y1 - .06, seg=3.0))
        return parts
    plinth = min(.32, (y1 - y0) * .2)
    parts.append(block("RM tier plinth", col, "marble", lo, hi, rin - .05, rin + .1, y0, y0 + plinth, bev=.025))
    top_of_face = y1 - (.14 if coping else .0)
    parts += panels("RM tier panel", col, face_slot, lo, hi, rin, y0 + plinth, top_of_face)
    if outer:
        parts.append(block("RM tier back", col, "stone", lo, hi, r1, r1 + PROUD, y0, y1 - .06, seg=3.0))
    for e, b in zip(ends, (lo, hi)):
        if not e:
            continue
        d = .04 if b == hi else -.04
        parts.append(block("RM tier end", col, face_slot, b, b + d * 360 / (2 * math.pi * TIER_R1) * 2, rin, r1 + PROUD, y0, y1 - .06, seg=1.0, bev=.01))
    return parts
