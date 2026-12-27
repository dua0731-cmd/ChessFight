"""Zone 2: the skating carousel over the cut lane (R1120 step 6, 2026-12-21) - sheet IP_A07 (the carousel's hub, an arm
with its handle) and the exact concept IPX_04.

    blender -b --factory-startup --python ip_z2_carousel.py [-- stills] [-- export]

Covers the builder's "IP carousel hub", "IP carousel hub's cap", "IP carousel arm", "IP carousel hanger" and
"IP carousel handle (held)" (their colliders stay: the hub NoClimb, the handles GrabOnly). Builder numbers
(RoyalIcePondTimes): the hub K (-27.5, 64) on the ice's level, six arms at 60 j degrees (the clock turns the frame),
the hub r 1 from -1.2 to 3.4, the cap a cone 2.4 wide from 3.4 to 4.8, the arms 0.22 thick at y 2.8 from r 1 to 7,
the hangers r 7 from 1.3 to 2.8, the handles r 7 at 1.3 across the arm, 1.2 long and 0.12 thick.

Models:
  ip_z2_carousel        on "IP carousel (turns)"   hub, collar, cap, arms, hangers, handles - turns with the frame
  ip_z2_carousel_base   (frame)                    a fixed stone collar at the water round the turning hub

The handle is the held thing: gold over its exact grey cylinder (functional gold), its knobs 6 cm past each end.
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

COL, COL_BASE = "ip z2 carousel", "ip z2 carousel base"
p.DEFAULT = COL
BLEND = os.path.join(HERE, "ip_z2_carousel.blend")

KX, KZ = -27.5, 64.0
HUB = (KX, KZ)
ARMS = [60.0 * j for j in range(6)]
RARM, ARMY, HANDLEY, HANDLEL, HANDLED = 7.0, 2.8, 1.3, 1.2, .12


def frame():
    return z.host_frame((KX, 0.0, KZ))


def lathe_at(prof, segs, col, name, slot, bev=None, z0=0.0):
    bm = k.lathe(prof, segments=segs)
    bmesh.ops.translate(bm, verts=bm.verts, vec=Vector((KX, KZ, z0)))
    return z.obj(name, bm, col, slot, bev=bev, uvs="world")


def tube(bm, a, b, r, segs=10):
    """A cylinder from a to b (Blender points) into bm."""
    a, b = Vector(a), Vector(b)
    d = b - a
    c = bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r, radius2=r, depth=d.length)
    rot = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix().to_4x4()
    bmesh.ops.transform(bm, verts=c["verts"], matrix=Matrix.Translation((a + b) * .5) @ rot)


def axial_lathe(bm, origin, axis, prof, segs):
    """Revolve an open profile [(radius, distance along axis from origin)] round the axis (no caps): a tube with a bore."""
    axis = axis.normalized()
    u = axis.cross(Vector((0, 0, 1))).normalized()
    w = axis.cross(u)
    rings = []
    for r, d in prof:
        ring = []
        for i in range(segs):
            t = 2 * math.pi * i / segs
            ring.append(bm.verts.new(origin + axis * d + (u * math.cos(t) + w * math.sin(t)) * r))
        rings.append(ring)
    for A, B in zip(rings, rings[1:]):
        for i in range(segs):
            j = (i + 1) % segs
            bm.faces.new((A[i], A[j], B[j], B[i]))


def ball(bm, c, r, u=12, v=8):
    s = bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v, radius=r)
    bmesh.ops.translate(bm, verts=s["verts"], vec=Vector(c))


def arm_point(a, r, y):
    t = math.radians(a)
    return Vector((KX + r * math.cos(t), KZ + r * math.sin(t), y))


def hub():
    """The turning hub (the sheet's lavender drum painted iron, as the sheet README says): an iron drum on the grey r 1
    with a flared foot and riveted bands, a gold collar with six sockets for the arms, the gold stepped cap."""
    parts = []
    parts.append(lathe_at([(0.0, -.4), (1.0, -.4), (1.0, .2), (1.12, .3), (1.12, .48), (1.0, .56), (1.0, 2.36), (1.08, 2.4),
                           (1.08, 2.5), (1.0, 2.54), (1.0, 3.06), (.97, 3.09), (1.0, 3.12), (1.0, 3.22), (0.0, 3.22)], 40, COL, "ip z2 carousel hub", "iron", bev=None))
    bm = bmesh.new()
    for zz in (.9, 1.75):
        z.arc_band(bm, 1.0, 1.04, zz - .06, zz + .06, segs=40, centre=HUB)
    parts.append(z.obj("ip z2 carousel hub bands", bm, COL, "iron", bev=.01, uvs="world"))
    # gold, as IP_A07's hub (12-21, the user: "시트 처럼 더 다듬어"): a thick riveted flange ring at the arms with six
    # short fat socket tubes, open (the arm sits in the bore), a rolled lip; a band of the drum above it; the cap = a
    # riveted disc, a smaller disc, a neck, a flared bell cone, a collar and a ball
    parts.append(lathe_at([(0.0, 2.58), (1.38, 2.58), (1.45, 2.62), (1.49, 2.7), (1.5, 2.79), (1.49, 2.88), (1.45, 2.96),
                           (1.38, 3.0), (1.0, 3.0), (0.0, 3.0)], 56, COL, "ip z2 carousel collar", "gold"))
    parts.append(lathe_at([(0.0, 3.2), (1.02, 3.2), (1.07, 3.22), (1.1, 3.26), (1.1, 3.34), (1.06, 3.38), (.8, 3.39),
                           (.8, 3.5), (.77, 3.53), (.68, 3.54), (.55, 3.54), (.51, 3.58), (.51, 3.66), (.6, 3.68), (.64, 3.72),
                           (.62, 3.76), (.52, 3.83), (.4, 3.93), (.29, 4.05), (.2, 4.18), (.13, 4.31), (.09, 4.42), (.08, 4.47),
                           (.13, 4.49), (.13, 4.53), (.08, 4.55), (.09, 4.58), (.115, 4.62), (.12, 4.66), (.11, 4.7),
                           (.08, 4.74), (0.0, 4.76)], 48, COL, "ip z2 carousel cap", "gold"))
    bm, dark, sockets = bmesh.new(), bmesh.new(), bmesh.new()
    sock = [(.26, 1.2), (.3, 1.4), (.31, 1.55), (.315, 1.66), (.33, 1.72), (.34, 1.77), (.335, 1.82), (.32, 1.855),
            (.29, 1.875), (.22, 1.88), (.18, 1.865), (.165, 1.83), (.16, 1.78), (.16, 1.34)]
    for a in ARMS:
        t = math.radians(a)
        axis = Vector((math.cos(t), math.sin(t), 0))
        axial_lathe(sockets, Vector((KX, KZ, ARMY)), axis, sock, 20)
        disc = bmesh.ops.create_circle(dark, cap_ends=True, segments=16, radius=.16)
        rot = Vector((0, 0, 1)).rotation_difference(axis).to_matrix().to_4x4()
        bmesh.ops.transform(dark, verts=disc["verts"], matrix=Matrix.Translation(arm_point(a, 1.34, ARMY)) @ rot)
    for j in range(24):                                   # rivets on the flange, the cap's disc and the foot
        a = 15 * j
        ball(bm, arm_point(a + 7.5, 1.0, 3.385), .035, 8, 5)
        ball(bm, arm_point(a + 7.5, 1.12, .39), .035, 6, 4)
    for j in range(12):
        ball(bm, arm_point(60 * (j // 2) + (17 if j % 2 else 43), 1.36, 3.0), .05, 8, 5)
    for zz in (.9, 1.75):
        for j in range(16):
            ball(bm, arm_point(22.5 * j, 1.04, zz), .03, 6, 4)
    parts.append(z.obj("ip z2 carousel sockets", bm, COL, "gold", uvs="world"))
    # open shapes: no z.obj (its normal recalc turns open tubes and discs at random); the winding is built outward
    dark.normal_update()
    for f in dark.faces:
        c = f.calc_center_median() - Vector((KX, KZ, ARMY))
        if f.normal.dot(Vector((c.x, c.y, 0))) < 0:
            f.normal_flip()
    for name, b, slot in (("ip z2 carousel socket tubes", sockets, "gold"), ("ip z2 carousel bores", dark, "iron")):
        z.outward(b, recalc=False)
        ob = k.new_object(name, b, z.collection(COL), slots=(slot,))
        p.world_uvs(ob)
        parts.append(ob)
    return parts


def arms():
    """Six wooden arms (0.24 round over the grey 0.22 square) from the sockets to r 7.15, three iron bands, an iron cap
    at the root and a gold ball at the end; the iron hanger (the sheet's triangle) from a ring on the arm down to the
    handle's ends; the gold handle over the grey grip (exactly its 0.12 x 1.2) with knobs."""
    wood, iron, gold = bmesh.new(), bmesh.new(), bmesh.new()
    for a in ARMS:
        tube(wood, arm_point(a, 1.34, ARMY), arm_point(a, 7.14, ARMY), .12, segs=14)
        for r in (2.6, 4.4, 6.0):                         # the sheet's riveted iron bands
            tube(iron, arm_point(a, r - .07, ARMY), arm_point(a, r + .07, ARMY), .135, segs=14)
            for q in range(6):
                t = math.radians(a)
                u = math.radians(60 * q + 30)
                off = Vector((-math.sin(t) * math.cos(u), math.cos(t) * math.cos(u), math.sin(u))) * .135
                ball(gold, arm_point(a, r, ARMY) + off, .022, 6, 4)
        # the end: a gold collar the hanger rides in, the gold end cap with its ball (the sheet's arm end)
        tube(gold, arm_point(a, RARM - .09, ARMY), arm_point(a, RARM + .09, ARMY), .145, segs=16)
        tube(gold, arm_point(a, 7.14, ARMY), arm_point(a, 7.24, ARMY), .14, segs=16)
        ball(gold, arm_point(a, 7.34, ARMY), .14, 14, 9)
        t = math.radians(a)
        across = Vector((-math.sin(t) * 1.0, math.cos(t), 0))
        c = arm_point(a, RARM, HANDLEY)
        # one iron rod straight down from the collar to the handle (IPX_04), a gold knuckle at each end
        tube(iron, arm_point(a, RARM, ARMY - .14), c + Vector((0, 0, .06)), .035, segs=10)
        ball(gold, arm_point(a, RARM, ARMY - .16), .06, 10, 6)
        tube(gold, c - across * .1, c + across * .1, HANDLED * .5 + .025, segs=14)
        ball(gold, c + Vector((0, 0, .08)), .055, 10, 6)
        tube(gold, c - across * HANDLEL * .5, c + across * HANDLEL * .5, HANDLED * .5, segs=14)
        for s in (-1, 1):
            ball(gold, c + across * s * (HANDLEL * .5 + .02), .075, 10, 6)
    return [z.obj("ip z2 carousel arms", wood, COL, "wood", bev=None),
            z.obj("ip z2 carousel irons", iron, COL, "iron", uvs="world"),
            z.obj("ip z2 carousel handles", gold, COL, "gold", uvs="world")]


def base():
    """Fixed, on the builder's frame: a collar of round stones at the water round the turning hub (the sheet's stone
    foot; the concept's white ring at the waterline), r 1.25 - 1.6, from under the water to 0.25, a cap of whole stones."""
    rng = random.Random(17)
    st = w.Stones()
    z.drum(st, 1.5, -.8, .1, rng, v0=-.8, depth=.3, centre=HUB)
    z.ring_blocks(st, 1.62, .4, .1, .28, rng, lo=.9, hi=1.3, centre=HUB)
    return [st.obj("ip z2 carousel base", z.collection(COL_BASE), bev=w.TBEV)]


def build():
    z.clear()
    turning = hub() + arms()
    fixed = base()
    return turning, fixed


def lane_context():
    """Stills only: the band's ice either side of the lane (z 58.5 - 69.5), the water."""
    z.context(band=False)
    c = z.collection("ip z2 context")
    for name, y0, y1 in (("ctx band north", 69.5, 82.0), ("ctx band south", 46.0, 58.5)):
        ob = p.box(name, -35.0, -20.0, y0, y1, -.6, 0.0, slot="ice", bev=0, col=c)


def stills():
    lane_context()
    sc, cam = z.setup(1200, 900, 35)
    a07 = k.sheet("A07")
    shots = [
        ("hub", Vector((KX + 3.3, KZ - 4.2, 5.6)), Vector((KX, KZ, 2.7)), 38, a07, (30, 355, 265, 585)),
        ("arm", arm_point(-25, 9.5, 3.0), arm_point(0, 4.5, 2.1), 35, a07, (255, 165, 610, 805)),
        ("handle_close", arm_point(-20, 9.0, 1.9), arm_point(0, 7.0, 1.6), 40, None, None),
        ("concept_04", Vector((KX + 12.5, KZ - 7.5, 3.4)), Vector((KX - 2, KZ + 1, 2.0)), 26, k.exact("04"), None),
    ]
    for name, eye, target, lens, ref, box in shots:
        z.shoot(sc, cam, name, eye, target, lens, ref, box)


def main():
    a = z.args()
    turning, fixed = build()
    print("IP_Z2_CAROUSEL turning", len(turning), "objects", k.tris(turning), "tris; base", k.tris(fixed))
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    if "export" in a:
        print("IP_EXPORT", k.export(COL, "ip_z2_carousel", z.ZONE, pivot=frame(), lod=False))
        print("IP_EXPORT", k.export(COL_BASE, "ip_z2_carousel_base", z.ZONE, lod=False))
    if "stills" in a:
        stills()


if __name__ == "__main__":
    main()
