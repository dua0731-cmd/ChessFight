"""Zone 2: the drifting floes, the jetty and its gate (R1120 step 6, 2026-12-21) - sheet IP_A09 (two floes: a plain slab
with rounded edges, one with a cracked corner and snow; the pier's square posts with snow caps and gold balls) and the
exact concept IPX_06 (square floes, frosted edges, cracks in the ice).

    blender -b --factory-startup --python ip_z2_floes.py [-- stills] [-- export]

Builder numbers: 17 floes ("IP floe out/in k", PondFloe moves each), each a child "IP floe ice" box 1.6 x 0.4 x 1.6
centred 0.15 under its floe (top 0.05, the walked face). The jetty "IP jetty": a tongue of ice at 95 degrees from r 11.5 to
20.5, 4 wide, 0.6 thick, top at 0 (PondIce: it stays ice, not the sheet's planks). Its gate at r 19.6: two posts 0.36
square at +-2.45 across from -1 to 4.6 in the water, a beam 5.6 long at 4.4, a brass pole 4.6 - 6.6 in the middle (its
pennant is cloth: Unity later).

Models:
  ip_z2_floe_a / _b / _c  on "IP floe ice" (by index, a b c in turn)   three floes in the floe's own frame
  ip_z2_jetty             (frame)                                       the ice tongue, its frosted edges, the gate
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ip_kit as k   # noqa: E402
import ip_walls as w   # noqa: E402
import ip_parts as p   # noqa: E402
import ip_z2_common as z   # noqa: E402
import bpy, bmesh   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

COL_J = "ip z2 jetty"
FLOES = ("a", "b", "c")
p.DEFAULT = COL_J
BLEND = os.path.join(HERE, "ip_z2_floes.blend")

HALF, TOP, BOT = .8, .05, -.35            # the floe (in the pond's middle, where the builder makes it)
JA, JR0, JR1, JW = 95.0, 11.5, 20.5, 4.0
GATER, GATEH = 19.6, 4.6


def floe_frame():
    return z.host_frame((0.0, -.15, 64.0))


def col_floe(v):
    return "ip z2 floe " + v


def prism(bm, outline, z0, z1):
    """A closed upright prism over an outline [(x, y)] (Blender), z0..z1."""
    lo = [bm.verts.new((x, y, z0)) for x, y in outline]
    hi = [bm.verts.new((x, y, z1)) for x, y in outline]
    bm.faces.new(list(reversed(lo)))
    bm.faces.new(hi)
    n = len(outline)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))


def clip(poly, a, b, c):
    """Keep the part of poly where a x + b y + c >= 0."""
    return z._clip(poly, lambda q: a * q[0] + b * q[1] + c)


def floe(v, seed):
    """A floe: the sheet's slab of pond ice with rounded edges, the top flat at the walked 0.05; b has the sheet's crack
    across a corner (a groove 2 cm wide, both pieces at the same height: nothing to trip on), b and c frosted snow along
    one or two edges (2 - 6 cm, thin); a is plain."""
    rng = random.Random(seed)
    cx, cy = z.CX, z.CY
    sq = [(cx - HALF, cy - HALF), (cx + HALF, cy - HALF), (cx + HALF, cy + HALF), (cx - HALF, cy + HALF)]
    col = col_floe(v)
    out = []
    pieces = [sq]
    if v == "b":
        # a crack from the south edge to the east edge, cutting a corner off: two pieces, a 2 cm groove
        p0, p1 = (cx + .1, cy - HALF), (cx + HALF, cy - .05)
        dx, dy = p1[0] - p0[0], p1[1] - p0[1]
        a, b = -dy, dx
        c = -(a * p0[0] + b * p0[1])
        nrm = math.hypot(a, b)
        a, b, c = a / nrm, b / nrm, c / nrm
        pieces = [clip(sq, a, b, c - .01), clip(sq, -a, -b, -c - .01)]
    for i, pc in enumerate(pieces):
        bm = bmesh.new()
        prism(bm, pc, BOT, TOP)
        ob = z.obj("ip z2 floe %s %d" % (v, i), bm, col, "ice", bev=.07, seg=3, uvs="world")
        out.append(ob)
    if v in ("b", "c"):
        edges = [((cx - HALF + .1, cy + HALF - .12), (cx + HALF - .1, cy + HALF - .12))]
        if v == "c":
            edges.append(((cx - HALF + .12, cy - HALF + .15), (cx - HALF + .12, cy + HALF - .3)))
        for j, (q0, q1) in enumerate(edges):
            # (12-21, the user via Z1: "벽이랑 눈 라인을 맞춰") flush caps: they stand on their ledge, no overhang or curl under
            out.append(p.snow("ip z2 floe %s snow %d" % (v, j), q0, q1, .24, TOP - .01, .05, seed + j, flush=True,
                              col=z.collection(col)))
    return out


def jetty():
    """The tongue of ice (rounded edges, top at 0, the band's ice texture), frosted snow along both long edges (thin, at
    the edges: the middle 3.4 m stays clear ice to skate); the gate: two square wooden posts in the water with iron
    bands, snow caps and the sheet's gold balls, a beam across with a snow cushion and gold end caps, the brass pole."""
    a = math.radians(JA)
    d = Vector((math.cos(a), math.sin(a), 0))
    s = Vector((-math.sin(a), math.cos(a), 0))
    c0 = z.polar(0, 0)
    def P(r, x, h):
        return Vector((z.CX, z.CY, 0)) + d * r + s * x + Vector((0, 0, h))
    bm = bmesh.new()
    outline = [(P(JR0, -JW * .5, 0).x, P(JR0, -JW * .5, 0).y), (P(JR1, -JW * .5, 0).x, P(JR1, -JW * .5, 0).y),
               (P(JR1, JW * .5, 0).x, P(JR1, JW * .5, 0).y), (P(JR0, JW * .5, 0).x, P(JR0, JW * .5, 0).y)]
    prism(bm, outline, -.6, 0.0)
    out = [z.obj("ip z2 jetty ice", bm, COL_J, "ice", bev=.08, seg=3, uvs="world")]
    for side, seed in ((-1, 951), (1, 952)):
        # (12-21, the user via Z1: "벽이랑 눈 라인을 맞춰") flush caps: they stand on their ledge, no overhang or curl under (1 cm further in: the ice's 8 cm bevel)
        q0, q1 = P(JR0 + .3, side * (JW * .5 - .15), 0), P(JR1 - .6, side * (JW * .5 - .15), 0)
        out.append(p.snow("ip z2 jetty snow %d" % seed, q0.to_2d(), q1.to_2d(), .28, -.01, .06, seed, flush=True,
                          col=z.collection(COL_J)))
    wood, iron, gold = bmesh.new(), bmesh.new(), bmesh.new()
    rot = Matrix.Rotation(a, 4, "Z")
    for side in (-1, 1):
        b = P(GATER, side * (JW * .5 + .45), 0)
        box_ = bmesh.ops.create_cube(wood, size=1.0)
        bmesh.ops.transform(wood, verts=box_["verts"],
                            matrix=Matrix.Translation(b + Vector((0, 0, (GATEH - 1.0) * .5))) @ rot @ Matrix.Diagonal((.4, .4, GATEH + 1.0, 1)))
        for h in (.5, 2.0, 3.6):
            bb = bmesh.ops.create_cube(iron, size=1.0)
            bmesh.ops.transform(iron, verts=bb["verts"], matrix=Matrix.Translation(b + Vector((0, 0, h))) @ rot @ Matrix.Diagonal((.43, .43, .1, 1)))
        cap = bmesh.ops.create_cube(wood, size=1.0)
        bmesh.ops.transform(wood, verts=cap["verts"], matrix=Matrix.Translation(b + Vector((0, 0, GATEH + .06))) @ rot @ Matrix.Diagonal((.5, .5, .12, 1)))
        neck = bmesh.ops.create_cone(gold, cap_ends=True, segments=16, radius1=.14, radius2=.1, depth=.14)
        bmesh.ops.translate(gold, verts=neck["verts"], vec=b + Vector((0, 0, GATEH + .19)))
        ball = bmesh.ops.create_uvsphere(gold, u_segments=16, v_segments=10, radius=.2)
        bmesh.ops.translate(gold, verts=ball["verts"], vec=b + Vector((0, 0, GATEH + .44)))
        # (12-21, the user via Z1: "벽이랑 눈 라인을 맞춰") flush caps: they stand on their ledge, no overhang or curl under
        out.append(p.snow("ip z2 gate cap snow %d" % side, (b + s * -.2).to_2d(), (b + s * .2).to_2d(), .46, GATEH + .12, .07,
                          960 + side, flush=True, col=z.collection(COL_J)))
    beam_c = P(GATER, 0, GATEH - .2)
    bb = bmesh.ops.create_cube(wood, size=1.0)
    bmesh.ops.transform(wood, verts=bb["verts"], matrix=Matrix.Translation(beam_c) @ rot @ Matrix.Diagonal((.36, JW + 1.6, .36, 1)))
    for side in (-1, 1):
        e = P(GATER, side * (JW * .5 + .8), GATEH - .2)
        cc = bmesh.ops.create_cube(gold, size=1.0)
        bmesh.ops.transform(gold, verts=cc["verts"], matrix=Matrix.Translation(e) @ rot @ Matrix.Diagonal((.4, .06, .4, 1)))
    for x in (-1.2, -.4, .4, 1.2):
        st = bmesh.ops.create_uvsphere(gold, u_segments=8, v_segments=5, radius=.035)
        bmesh.ops.translate(gold, verts=st["verts"], vec=P(GATER - .18, x, GATEH - .2))
    pole = bmesh.ops.create_cone(gold, cap_ends=True, segments=12, radius1=.06, radius2=.05, depth=2.0)
    bmesh.ops.translate(gold, verts=pole["verts"], vec=P(GATER, 0, GATEH + 1.0))
    top = bmesh.ops.create_uvsphere(gold, u_segments=12, v_segments=8, radius=.11)
    bmesh.ops.translate(gold, verts=top["verts"], vec=P(GATER, 0, GATEH + 2.08))
    out += [z.obj("ip z2 gate wood", wood, COL_J, "wood", bev=.03),
            z.obj("ip z2 gate irons", iron, COL_J, "iron", bev=.01, uvs="world"),
            z.obj("ip z2 gate gold", gold, COL_J, "gold", uvs="world")]
    # (12-21, the user via Z1: "벽이랑 눈 라인을 맞춰") flush caps: they stand on their ledge, no overhang or curl under
    out.append(p.snow("ip z2 gate beam snow", P(GATER, -JW * .5 - .6, 0).to_2d(), P(GATER, JW * .5 + .6, 0).to_2d(), .36,
                      GATEH - .02, .08, 970, flush=True, col=z.collection(COL_J)))
    return out


def build():
    z.clear()
    fl = {}
    for i, v in enumerate(FLOES):
        fl[v] = floe(v, 600 + 10 * i)
    return fl, jetty()


def stills(fl):
    z.context(band=True)
    # spread copies of the three floes round the moat for the pictures (the models themselves stay at the middle)
    c = z.collection("ip z2 context")
    for ring, n, r0 in ((0, 10, 10.0), (1, 7, 7.0)):
        for kk in range(n):
            v = FLOES[(kk + ring) % 3]
            ang = 360.0 * kk / n + (18 if ring else 0)
            for ob in fl[v]:
                cp = ob.copy()
                cp.data = ob.data
                c.objects.link(cp)
                cp.matrix_world = Matrix.Translation(z.polar(r0, ang) - Vector((z.CX, z.CY, 0))) @ ob.matrix_world
    for v in FLOES:
        for ob in fl[v]:
            ob.hide_render = True
    sc, cam = z.setup(1200, 900, 35)
    a09 = k.sheet("A09")
    shots = [
        ("floes_sheet", z.polar(13.0, 290, 2.2), z.polar(9.6, 288, 0.0), 30, a09, (20, 560, 530, 720)),
        ("jetty_gate", z.polar(31.0, 101, 3.4), z.polar(18.0, 95, 2.6), 30, a09, (550, 510, 880, 720)),
        ("concept_06_floes", Vector((3, 64 + 13, 3.6)), Vector((0, 64, 1.5)), 24, k.exact("06"), None),
    ]
    for name, eye, target, lens, ref, box_ in shots:
        z.shoot(sc, cam, name, eye, target, lens, ref, box_)


def main():
    a = z.args()
    fl, jt = build()
    print("IP_Z2_FLOES", {v: k.tris(fl[v]) for v in FLOES}, "jetty", k.tris(jt))
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    if "export" in a:
        for v in FLOES:
            print("IP_EXPORT", k.export(col_floe(v), "ip_z2_floe_" + v, z.ZONE, pivot=floe_frame(), lod=False))
        print("IP_EXPORT", k.export(COL_J, "ip_z2_jetty", z.ZONE, lod=False))
    if "stills" in a:
        stills(fl)


if __name__ == "__main__":
    main()
