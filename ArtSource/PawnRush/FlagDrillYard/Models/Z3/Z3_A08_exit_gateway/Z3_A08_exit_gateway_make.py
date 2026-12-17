"""Z3_A08 exit gateway, made in Blender. v2 (R1080, 12-13, the user: "기물 전체를 다듬어" - the models refined for realism
within the toy style): the post-and-lintel of 12-12 becomes the stone gateway of the stand's concept (FD_C3 v2: a
massive ashlar gate with an arch, ball finials as on the balustrade posts), on the same C# judgment
(FlagDrillYardBuilder.Stand(): posts 0.6 x 4.5 x 0.6 at x +-6, z 135.4 .. 136, the lintel only a picture):

  - two piers of coursed ashlar on a plinth, x 5.65 .. 6.75 a side (the opening between their faces stays 11.3 m, the
    judgment's 11.4 less 5 cm a side; the plinth flush on the opening's side), 0.6 deep like the post colliders
    (hung at ExitZ - 0.3; only the plinth and the cornice stand 6 / 11 cm past ExitZ);
  - an impost band at 3.6 m, a low segmental arch of 15 voussoirs springing from it (crown 4.5 m - the opening is never
    lower than 3.6 m at its sides and 4.5 m in the middle, so nothing a pawn can reach is in stone), a keystone proud of
    the face, the spandrels coursed over it;
  - a two-step cornice at 5.5 m, a parapet with a plain tablet in the middle, the piers carried up into caps with a ball
    finial each (the balustrade posts' finial, larger).

Symmetric front to back, so it reads the same from the terrace and from beyond. Front = Blender -Y (south).

  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python Z3_A08_exit_gateway_make.py
"""
import math
import os
import sys

import bmesh
import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z3_blender_common as C   # noqa: E402

CLEAR, PIER_W, D = 5.65, 1.1, 0.6          # half the opening; a pier's width; the depth (= the post collider's)
OUT = CLEAR + PIER_W                       # 6.75: a pier's outer face
PLINTH_H, COURSE_H, SPRING = 0.45, 0.63, 3.6
IMPOST_H = 0.18
ARCH_Z = SPRING + IMPOST_H                 # the arch springs from the impost's top
CROWN = 4.55                               # the arch's underside at the middle
RING = 0.72                                # the voussoirs' depth (radial)
VOUSSOIRS = 15
CORNICE, PARAPET_TOP, PIER_CAP = 5.5, 6.3, 6.6
GAP = 0.012                                # half a joint
R = (CLEAR ** 2 + (CROWN - ARCH_Z) ** 2) / (2 * (CROWN - ARCH_Z))    # the intrados' radius
CZ = CROWN - R                                                        # its centre's height
A0 = math.asin(CLEAR / R)                                             # half the arch's angle
SPRINGER_X = (R + RING) * math.sin(A0)     # the end voussoirs' outer corner: the piers go on up from there


def prism(name, pts, y0, y1, mat, bevel=0.025):
    """A block from a convex outline in the x-z plane (anticlockwise seen from the front, -y), from y0 to y1."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    front = [bm.verts.new((x, y0, z)) for x, z in pts]
    back = [bm.verts.new((x, y1, z)) for x, z in pts]
    n = len(pts)
    bm.faces.new(front)
    bm.faces.new(list(reversed(back)))
    for k in range(n):
        bm.faces.new((front[k], back[k], back[(k + 1) % n], front[(k + 1) % n]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    return C._object(name, me, mat, bevel)


def extrados(x, extra=0.0):
    r = R + RING + extra
    return CZ + math.sqrt(max(r * r - x * x, 0.0))


def piers():
    for s in (-1, 1):
        x0, x1 = s * CLEAR, s * OUT
        lo, hi = min(x0, x1), max(x0, x1)
        C.box('plinth%d' % s, ((lo + hi) / 2 + s * 0.06, 0, PLINTH_H / 2), (PIER_W + 0.12, D + 0.12, PLINTH_H - 0.01), 'stone_c', 0.04)
        z = PLINTH_H
        i = 0
        while z < SPRING - 1e-6:
            h = min(COURSE_H, SPRING - z)
            if i % 2 == 0:
                C.box('pier%d_%d' % (s, i), ((lo + hi) / 2, 0, z + h / 2), (PIER_W - 2 * GAP, D, h - 2 * GAP), C.STONES[(i + (s > 0)) % 3], 0.035)
            else:                                  # a vertical joint in the odd courses, as laid ashlar
                cut = s * (CLEAR + 0.45)
                for k, (a, b) in enumerate(((x0, cut), (cut, x1))):
                    l, r = min(a, b), max(a, b)
                    C.box('pier%d_%d_%d' % (s, i, k), ((l + r) / 2, 0, z + h / 2), (r - l - 2 * GAP, D, h - 2 * GAP),
                          C.STONES[(i + k + (s > 0)) % 3], 0.035)
            z += h
            i += 1
        # the impost: a band proud of the pier's faces where the arch springs
        C.box('impost%d' % s, ((lo + hi) / 2 - s * 0.03, 0, SPRING + IMPOST_H / 2), (PIER_W + 0.06, D + 0.1, IMPOST_H), 'stone_b', 0.03)
        # above the impost to the cornice: the pier goes on in two courses
        ux = (SPRINGER_X + OUT) / 2 * s
        for k, (z0, z1) in enumerate(((ARCH_Z, 4.64), (4.64, CORNICE))):
            C.box('pier%d_up%d' % (s, k), (ux, 0, (z0 + z1) / 2), (OUT - SPRINGER_X - 2 * GAP, D, z1 - z0 - 2 * GAP),
                  C.STONES[(k + 1 + (s > 0)) % 3], 0.035)


def arch():
    a0 = A0
    for i in range(VOUSSOIRS):
        p0 = -a0 + 2 * a0 * i / VOUSSOIRS
        p1 = -a0 + 2 * a0 * (i + 1) / VOUSSOIRS
        g = GAP / R
        p0, p1 = p0 + g, p1 - g
        key = i == VOUSSOIRS // 2
        ring = RING + (0.16 if key else 0.0)
        def at(p, r):
            return (r * math.sin(p), CZ + r * math.cos(p))
        # anticlockwise from the front: intrados left->right is along +x, then up and back
        pts = [at(p0, R), at(p1, R), at(p1, R + ring), at(p0, R + ring)]
        if i == 0:                                 # the springers sit on the impost with a level bed
            pts = [(-CLEAR, ARCH_Z + GAP), at(p1, R), at(p1, R + ring), at(-a0, R + ring), (-SPRINGER_X, ARCH_Z + GAP)]
        elif i == VOUSSOIRS - 1:
            pts = [(SPRINGER_X, ARCH_Z + GAP), at(a0, R + ring), at(p0, R + ring), at(p0, R), (CLEAR, ARCH_Z + GAP)]
            pts = [pts[4], pts[0], pts[1], pts[2], pts[3]]
        dy = D / 2 + (0.05 if key else 0.0)
        prism('voussoir%d' % i, pts, -dy, dy, 'stone_b' if key else C.STONES[i % 3], 0.03)


def spandrels():
    """Coursed blocks between the arch's back and the cornice, each block's foot following the arch."""
    rows = 3
    z0 = ARCH_Z
    hs = (CORNICE - z0) / rows
    for r in range(rows):
        zb, zt = z0 + r * hs, z0 + (r + 1) * hs
        n = 9 + (r % 2)
        xs = [-SPRINGER_X + 2 * SPRINGER_X * k / n for k in range(n + 1)]
        for k in range(n):
            xa, xb = xs[k] + GAP, xs[k + 1] - GAP
            # trim where the arch's back is over the row's top
            def foot(x):
                return max(zb, extrados(x) + GAP) + GAP
            if foot(xa) > zt - 0.06 and foot(xb) > zt - 0.06:
                continue
            for _ in range(2):                     # pull an end in until the block keeps 6 cm of height there
                if foot(xa) > zt - 0.06:
                    lo, hi = xa, xb
                    for _ in range(30):
                        m = (lo + hi) / 2
                        lo, hi = (m, hi) if foot(m) > zt - 0.06 else (lo, m)
                    xa = hi
                if foot(xb) > zt - 0.06:
                    lo, hi = xa, xb
                    for _ in range(30):
                        m = (lo + hi) / 2
                        lo, hi = (lo, m) if foot(m) > zt - 0.06 else (m, hi)
                    xb = lo
            if xb - xa < 0.15:
                continue
            steps = 6                              # the foot along the arch, in straight pieces
            bottom = [(xa + (xb - xa) * j / steps, foot(xa + (xb - xa) * j / steps)) for j in range(steps + 1)]
            pts = bottom + [(xb, zt - GAP), (xa, zt - GAP)]
            prism('spandrel%d_%d' % (r, k), pts, -D / 2, D / 2, C.STONES[(r + k) % 3], 0.02)


def top():
    # the cornice: two steps, all along, round the piers' ends
    C.box('cornice_a', (0, 0, CORNICE + 0.05), (2 * OUT + 0.1, D + 0.1, 0.1), 'stone_c', 0.02)
    C.box('cornice_b', (0, 0, CORNICE + 0.16), (2 * OUT + 0.22, D + 0.22, 0.12), 'stone_b', 0.025)
    ct = CORNICE + 0.22
    # the parapet between the piers, a tablet in the middle
    n = 8
    for k in range(n):
        xa = -CLEAR + 2 * CLEAR * k / n + GAP
        xb = -CLEAR + 2 * CLEAR * (k + 1) / n - GAP
        if abs((xa + xb) / 2) < 1.2:
            continue
        C.box('parapet%d' % k, ((xa + xb) / 2, 0, (ct + PARAPET_TOP) / 2), (xb - xa, 0.6, PARAPET_TOP - ct), C.STONES[k % 3], 0.03)
    C.box('tablet', (0, 0, (ct + PARAPET_TOP + 0.3) / 2), (2.3, 0.64, PARAPET_TOP + 0.3 - ct), 'stone_b', 0.035)
    for y in (-1, 1):
        C.box('tablet_panel%d' % y, (0, y * 0.33, (ct + PARAPET_TOP + 0.3) / 2), (1.7, 0.03, PARAPET_TOP + 0.3 - ct - 0.24), 'stone_c', 0.01)
    C.box('tablet_cap', (0, 0, PARAPET_TOP + 0.34), (2.42, 0.72, 0.08), 'stone_c', 0.02)
    C.box('parapet_coping', (0, 0, PARAPET_TOP + 0.04), (2 * CLEAR, 0.68, 0.08), 'stone_c', 0.02)
    # the piers carried up into caps, a ball finial on each
    for s in (-1, 1):
        cx = s * (CLEAR + OUT) / 2
        C.box('pier_cap%d' % s, (cx, 0, (ct + PIER_CAP) / 2), (PIER_W - 0.06, D - 0.06, PIER_CAP - ct), C.STONES[(s > 0) + 1], 0.035)
        C.box('pier_slab%d' % s, (cx, 0, PIER_CAP + 0.06), (PIER_W + 0.08, D + 0.08, 0.12), 'stone_c', 0.025)
        C.box('finial_foot%d' % s, (cx, 0, PIER_CAP + 0.2), (0.5, 0.5, 0.16), 'stone_b', 0.02)
        C.lathe('finial_neck%d' % s, (cx, 0, PIER_CAP + 0.28), [(0.2, 0.0), (0.13, 0.08), (0.12, 0.12)], 'stone_b', 24)
        C.ball('finial%d' % s, (cx, 0, PIER_CAP + 0.28 + 0.12 + 0.24), 0.27, 'stone_a')


def main():
    C.reset()
    piers()
    arch()
    spandrels()
    top()
    C.finish('Z3_A08_exit_gateway', HERE, cam=(0.35, -1.0, 0.35))


main()
