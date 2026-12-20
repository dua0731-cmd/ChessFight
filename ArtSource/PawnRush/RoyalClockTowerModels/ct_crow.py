"""Royal clock tower: the crows on the roofs (R1098 12-20; PLAN.md 17, the user: "지붕 위에 까마귀들이 앉아 있다가 까마귀
소리가 들리면 까마귀 들이 날아가는 거지" -> "1로 해서 메모만 해" -> "옥상에 비둘기 같은 연출 메모 적어 둔거 있어 시작해",
then on the first blocky draft: "까마귀 모델링 다시해 정밀하게 깎고 까마귀 처럼 만들어").

One carrion crow at 1.5 times life (0.7 m beak to tail, 1.4 m across the wings: big enough to read from the bridge below),
cut as a real crow: one smooth line from the tail coverts over the back and the full throat into the flat crown, a heavy
arched beak with the nasal bristles over its base, a lower mandible that opens, feathered thighs, scaled legs and toes with
curved claws, a rounded tail of twelve feathers, and wings of single feathers - ten secondaries, seven primaries whose outer
five part into fingers, a row of coverts over their roots. No bones: the pieces the code moves (RoyalClockTowerCrows):
  "Z3 crow body"          origin between its feet (it stands on the perch), forward +y (Unity +z), up +z;
    "Z3 crow legs"        origin at the heels (tucked back in flight);
    "Z3 crow head"        origin at the neck (it bobs, turns, looks up to call);
      "Z3 crow jaw"       origin at the gape (it opens to call);
    "Z3 crow folded L/R"  the wings as they lie closed on the back and flanks, tips crossed over the tail (perched);
    "Z3 crow wing L/R"    origin at the shoulder, modelled spread along -x / +x (flying; hidden while perched);
      "Z3 crow hand L/R"  origin at the wrist: the primaries, which fold back on the upstroke.
Feathers in the ink slot (the tower's blue-black: the crow reads black with a cool sheen and stands apart on the gold trims),
beak, eyes and feet in iron.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python ct_crow.py
"""
import math, os, random, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy, bmesh   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402
import ct_kit as k   # noqa: E402

INK, IRON = "CT | ink", "CT | iron"
V = Vector
UP = V((0, 0, 1))

# where the moving pieces hinge (body frame)
NECK = V((0, .14, .27))
GAPE = V((0, .226, .298))
LEGS = V((0, .006, .085))           # the legs swing back from here in flight (kept still by the pitch: keep=)
SHOULDER = V((.062, .075, .262))      # x mirrored for the left
WRIST = V((-.235, .035, .0))          # in the left wing's own frame


# ------------------------------------------------------------------ shapes

def _frame(d, ref):
    d = d.normalized()
    x = d.cross(ref)
    if x.length < 1e-5:
        x = d.cross(V((0, 1, 0)))
    x.normalize()
    return x, x.cross(d).normalized()


def loft(bm, st, segs=12, mi=0, ref=UP, smooth=True):
    """A tube through stations (centre, rx, rz_up, rz_down), each ring square to the line; the ends closed to a point."""
    rings = []
    for i, (c, rx, ru, rd) in enumerate(st):
        a, b = st[max(i - 1, 0)][0], st[min(i + 1, len(st) - 1)][0]
        sx, sz = _frame(b - a, ref)
        ring = []
        for j in range(segs):
            t = 2 * math.pi * j / segs
            s = math.sin(t)
            ring.append(bm.verts.new(c + sx * (math.cos(t) * rx) + sz * (s * (ru if s > 0 else rd))))
        rings.append(ring)
    faces = []
    for r0, r1 in zip(rings, rings[1:]):
        for j in range(segs):
            faces.append(bm.faces.new((r0[j], r0[(j + 1) % segs], r1[(j + 1) % segs], r1[j])))
    for ring, c, rev in ((rings[0], st[0][0], True), (rings[-1], st[-1][0], False)):
        tip = bm.verts.new(c + (st[0][0] - st[1][0]).normalized() * min(st[0][1], st[0][2]) * .5 if rev else
                           c + (st[-1][0] - st[-2][0]).normalized() * min(st[-1][1], st[-1][2]) * .5)
        for j in range(segs):
            q = (ring[j], ring[(j + 1) % segs], tip)
            faces.append(bm.faces.new(q[::-1] if not rev else q))
    for f in faces:
        f.material_index = mi
        f.smooth = smooth
    return faces


def feather(bm, pts, nref, width, thick=.004, mi=0, notch=0.0, asym=.35, base=.35):
    """One feather along the centreline pts: a thin blade (shaft raised, vanes either side), rounded tip, closed so both
    sides draw. nref(p): roughly the feather's upper side there. width: the widest half-width. notch: the outer vane cut
    in from 55 % (the primaries' emargination - the fingers). asym: the outer vane narrower."""
    n = len(pts)
    top, bot = [], []
    for i, p in enumerate(pts):
        s = i / (n - 1)
        t = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
        nn = nref(p)
        lat = t.cross(nn).normalized()
        nn = lat.cross(t).normalized()
        w = width * (base + (1 - base) * min(1.0, s / .2) ** .5)
        if s > .7:
            w *= math.sqrt(max(0.0, 1 - ((s - .7) / .3) ** 2))
        wi, wo = w, w * (1 - asym)
        if notch and s > .55:
            wo *= 1 - notch * min(1.0, (s - .55) / .12)
        row_t = [p + lat * wi + nn * (thick * .2), p + nn * (thick * .9), p - lat * wo + nn * (thick * .2)]
        row_b = [p + lat * wi * .96 - nn * (thick * .3), p - nn * (thick * .2), p - lat * wo * .96 - nn * (thick * .3)]
        top.append([bm.verts.new(v) for v in row_t])
        bot.append([bm.verts.new(v) for v in row_b])
    fs = []
    for i in range(n - 1):
        for j in range(2):
            fs.append(bm.faces.new((top[i][j], top[i + 1][j], top[i + 1][j + 1], top[i][j + 1])))
            fs.append(bm.faces.new((bot[i][j + 1], bot[i + 1][j + 1], bot[i + 1][j], bot[i][j])))
        for j in (0, 2):
            q = (top[i][j], bot[i][j], bot[i + 1][j], top[i + 1][j])
            fs.append(bm.faces.new(q if j == 2 else q[::-1]))
    for e in (0, n - 1):
        r = [top[e][0], top[e][1], top[e][2], bot[e][2], bot[e][1], bot[e][0]]
        fs.append(bm.faces.new(r if e == 0 else r[::-1]))
    for f in fs:
        f.material_index = mi
        f.smooth = False
    return fs


def line(a, b, n=6, sag=V((0, 0, 0)), bend=0.0):
    """n points a -> b, bowed by sag (at the middle) - a feather's curve."""
    return [a.lerp(b, i / (n - 1)) + sag * math.sin(math.pi * i / (n - 1)) * 1.0 for i in range(n)]


HIP, PITCH = V((0, .01, .1)), math.radians(11)     # (12-20) the crow stands more upright than the line above


def tilt(p):
    return HIP + Matrix.Rotation(PITCH, 3, "X") @ (p - HIP)


def obj(name, bm, col, origin=V((0, 0, 0)), parent=None, mats=(INK, IRON), keep=()):
    """keep: material indices whose vertices stay put (the legs)."""
    still = {v for f in bm.faces if f.material_index in keep for v in f.verts}
    for v in bm.verts:
        if v not in still:
            v.co = tilt(v.co)
    origin = tilt(origin)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.translate(bm, vec=-origin, verts=bm.verts)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for n in mats:
        me.materials.append(bpy.data.materials.get(n) or bpy.data.materials.new(n))
    o = bpy.data.objects.new(name, me)
    col.objects.link(o)
    o.location = origin
    if parent is not None:
        o.parent = parent
        o.location = origin - parent_world(parent)
    return o


def parent_world(o):
    p = V((0, 0, 0))
    while o is not None:
        p += o.location
        o = o.parent
    return p


# ------------------------------------------------------------------ the crow

# the body's line: (y, z, half-width, top, bottom) - tail coverts, belly, breast, neck
BODY = [(-.215, .133, .012, .01, .01), (-.19, .138, .034, .026, .03), (-.15, .148, .060, .046, .064),
        (-.09, .162, .087, .066, .088), (-.03, .181, .097, .077, .093), (.03, .201, .098, .080, .091),
        (.08, .222, .089, .078, .086), (.115, .246, .072, .066, .072), (.14, .268, .059, .056, .060),
        (.162, .288, .052, .052, .052)]


def body_rx(y):
    """The body's half-width at y (the folded wings follow it)."""
    if y <= BODY[0][0]:
        return BODY[0][2], BODY[0][1] + (y - BODY[0][0]) * .25, BODY[0][3]
    for a, b in zip(BODY, BODY[1:]):
        if a[0] <= y <= b[0]:
            u = (y - a[0]) / (b[0] - a[0])
            return a[2] + (b[2] - a[2]) * u, a[1] + (b[1] - a[1]) * u, a[3] + (b[3] - a[3]) * u
    return BODY[-1][2], BODY[-1][1], BODY[-1][3]


def build_body(bm):
    loft(bm, [(V((0, y, z)), rx, ru, rd) for y, z, rx, ru, rd in BODY], segs=16)
    # the throat's shaggy hackles: three small lobes under the neck
    for x in (-.022, 0, .022):
        loft(bm, [(V((x, .1, .2)), .012, .01, .01), (V((x * 1.1, .125, .222)), .022, .016, .02),
                  (V((x * 1.2, .15, .245)), .016, .012, .014), (V((x * 1.2, .165, .262)), .006, .005, .005)], segs=8)
    # the thighs' feathers ("trousers") down to the heel
    for sx in (-1, 1):
        loft(bm, [(V((sx * .04, .03, .16)), .028, .03, .03), (V((sx * .046, .018, .125)), .03, .026, .026),
                  (V((sx * .043, .01, .097)), .02, .017, .017), (V((sx * .04, .007, .082)), .011, .01, .01)], segs=10,
             ref=V((0, 1, 0)))
    # the tail: twelve feathers, rounded (the middle pair longest), closed into a narrow fan, the outer ones under
    for i in range(12):
        u = (i - 5.5) / 5.5
        x0 = u * .026
        length = .27 - .03 * u * u
        ang = math.radians(9 * u)
        d = V((math.sin(ang), -math.cos(ang) * .985, -.02)).normalized()
        a = V((x0, -.17, .145 - abs(u) * .009))
        b = a + d * length
        feather(bm, line(a, b, 7, sag=V((0, 0, .006))), lambda p: UP, .026, thick=.004, asym=.1, base=.5)
        bm.verts.ensure_lookup_table()
    # the under-tail coverts under the tail's root
    loft(bm, [(V((0, -.15, .13)), .03, .012, .014), (V((0, -.2, .128)), .024, .008, .01), (V((0, -.24, .13)), .01, .004, .004)],
         segs=8)


def build_legs(bm):
    # legs: scaled tarsi (a ring bulge every scute), four toes each with a knuckle and a hooked claw
    for sx in (-1, 1):
        top, foot = V((sx * .04, .006, .085)), V((sx * .036, .012, .011))
        st = []
        for j in range(9):
            u = j / 8
            r = .0085 - .0015 * u + (.0011 if j % 2 else 0.0)
            st.append((top.lerp(foot, u), r, r * .9, r * .9))
        loft(bm, st, segs=6, mi=1, ref=V((0, 1, 0)))
        for ang, ln in ((-24, .06), (0, .072), (22, .056), (180, .052)):
            a = math.radians(ang + sx * 6)
            d = V((math.sin(a) * (1 if ang != 180 else .2 * sx), math.cos(a), 0)).normalized()
            p0 = foot + V((0, 0, -.002))
            st = []
            for j in range(6):
                u = j / 5
                r = .0062 * (1 - .45 * u) + (.0012 if j in (2, 4) else 0.0)
                st.append((p0 + d * (ln * u) + V((0, 0, -.003 * u)), r, r, r * .8))
            loft(bm, st, segs=6, mi=1)
            tip = p0 + d * ln + V((0, 0, -.003))
            claw = [(tip, .0035, .0035, .003), (tip + d * .008 + V((0, 0, -.001)), .0028, .0028, .0024),
                    (tip + d * .014 + V((0, 0, -.004)), .0016, .0016, .0014), (tip + d * .016 + V((0, 0, -.008)), .0004, .0004, .0004)]
            loft(bm, claw, segs=5, mi=1)


def build_head(bm):
    loft(bm, [(V((0, .132, .27)), .05, .05, .05), (V((0, .158, .294)), .057, .058, .054),
              (V((0, .183, .309)), .058, .054, .052), (V((0, .205, .311)), .05, .044, .048),
              (V((0, .222, .306)), .036, .031, .034), (V((0, .233, .302)), .025, .022, .026)], segs=16)
    # the upper mandible: deep at the base, the ridge arched down to a hooked tip
    loft(bm, [(V((0, .222, .307)), .022, .021, .012), (V((0, .245, .306)), .019, .018, .010),
              (V((0, .268, .302)), .0145, .0135, .008), (V((0, .288, .295)), .0095, .009, .0055),
              (V((0, .303, .286)), .005, .005, .0035), (V((0, .311, .277)), .0012, .0012, .001)], segs=10, mi=1)
    # the nasal bristles: stiff feathers lying forward over the nostrils
    for sx in (-1, 1):
        a = V((sx * .012, .222, .318))
        feather(bm, line(a, a + V((sx * .006, .034, -.008)), 5, sag=V((sx * .003, 0, .003))), lambda p: V((sx * .6, 0, 1)),
                .009, thick=.003, asym=0, base=.6)
    # the eyes
    for sx in (-1, 1):
        g = bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=5, radius=.0085)
        bmesh.ops.translate(bm, vec=V((sx * .047, .2, .318)), verts=g["verts"])
        for f in {f for v in g["verts"] for f in v.link_faces}:
            f.material_index = 1
            f.smooth = True


def build_jaw(bm):
    loft(bm, [(V((0, .222, .297)), .019, .007, .011), (V((0, .25, .295)), .016, .006, .009),
              (V((0, .274, .291)), .011, .005, .006), (V((0, .294, .285)), .0055, .003, .003),
              (V((0, .303, .28)), .0012, .001, .001)], segs=10, mi=1)


def build_folded(bm, sx):
    """The closed wing on one side: coverts over the shoulder, then the secondaries and the primaries lying back along the
    flank, the long primaries crossing over the tail. sx: -1 left, +1 right."""
    def shell(y, out, deg):
        """On the body's cross-section ellipse at y, deg up from its side, `out` off it."""
        rx, zc, ru = body_rx(y)
        rx, ru = max(rx, .024), max(ru, .02)
        a = math.radians(deg)
        nrm = V((sx * math.cos(a) / rx, 0, math.sin(a) / ru)).normalized()
        return V((sx * rx * math.cos(a), y, zc + ru * math.sin(a))) + nrm * out
    # ten long feathers, inner (tertials) on top, primaries under; roots in a line from the shoulder down the side
    for kk in range(10):
        u = kk / 9
        y0 = .085 - .07 * u
        y1 = -.13 - .19 * u ** .8
        n = 8
        pts = []
        for i in range(n):
            s = i / (n - 1)
            y = y0 + (y1 - y0) * s
            # the tertials high on the back, the primaries lower down the flank; all rise to cross over the tail
            pts.append(shell(y, .008 + (1 - u) * .012 + .006 * s, 62 - 34 * u + (20 + 10 * u) * s * s))
        nref = (lambda p, sx=sx: V((sx * .7, 0, 1.0)).normalized())
        feather(bm, pts, nref, .03 + .006 * (1 - u), thick=.004, asym=.25, base=.6, notch=.35 if u > .55 else 0.0)
    # greater and lesser coverts: short rows over the roots
    for row, (yr, out, lng, zz) in enumerate(((.095, .024, .11, .62), (.1, .03, .07, .72))):
        for j in range(6):
            u = j / 5
            y0 = yr - .06 * u
            pts = [shell(y0 - lng * s, out - .002 * s, (zz - .15 * u + .1 * s) * 90) for s in (0, .25, .5, .75, 1.0)]
            feather(bm, pts, lambda p: V((sx, 0, 1.1)).normalized(), .028, thick=.004, asym=.2, base=.7)
    # the scapulars: a row of broad back feathers over the wing's inner edge, meeting the other side's on the spine
    for j in range(5):
        u = j / 4
        y0 = .1 - .07 * u
        pts = [shell(y0 - .1 * s, .016 - .004 * s, 80 - 10 * u - 8 * s) for s in (0, .25, .5, .75, 1.0)]
        feather(bm, pts, lambda p, sx=sx: V((sx * .3, 0, 1)).normalized(), .032, thick=.004, asym=.1, base=.7)


def build_wing(bm, sx):
    """The spread arm (left: along -x from the shoulder at the origin): the leading edge, ten secondaries, the coverts."""
    def m(v):
        return V((v.x * (1 if sx < 0 else -1), v.y, v.z))
    edge = [(V((0, .02, 0)), .022, .016, .012), (V((-.08, .03, .006)), .02, .014, .011),
            (V((-.16, .036, .01)), .017, .012, .009), (V((-.235, .035, .008)), .013, .01, .008)]
    loft(bm, [(m(c), rx, ru, rd) for c, rx, ru, rd in edge], segs=10, ref=V((0, 1, 0)))
    for i in range(10):
        u = i / 9
        root = V((-.01 - .225 * u, .012, .002 + .0016 * i))
        tip = root + V((-.03 - .05 * u, -.21 + .01 * u, -.006))
        feather(bm, [m(p) for p in line(root, tip, 7, sag=V((0, 0, .008)))], lambda p: UP, .042, thick=.004, asym=.15, base=.6)
    for i in range(8):
        u = i / 7
        root = V((-.005 - .22 * u, .03, .02 + .0012 * i))
        tip = root + V((-.02 - .02 * u, -.1, -.002))
        feather(bm, [m(p) for p in line(root, tip, 5, sag=V((0, 0, .004)))], lambda p: UP, .03, thick=.004, asym=.2, base=.7)


def build_hand(bm, sx):
    """The spread hand (from the wrist at the origin): seven primaries fanning out, the outer five parted into fingers."""
    def m(v):
        return V((v.x * (1 if sx < 0 else -1), v.y, v.z))
    loft(bm, [(m(V((0, 0, 0))), .013, .01, .008), (m(V((-.06, -.004, -.004))), .011, .008, .007),
              (m(V((-.11, -.012, -.01))), .006, .005, .004)], segs=8, ref=V((0, 1, 0)))
    lengths = (.27, .3, .33, .36, .37, .35, .29)
    for i in range(7):
        u = i / 6
        root = V((-.015 - .095 * u, -.006 - .006 * u, -.0018 * i))
        d = V((-math.sin(math.radians(12 + 66 * u)), -math.cos(math.radians(12 + 66 * u)), 0)).normalized()
        tip = root + d * lengths[i] + V((0, 0, .012 * u))
        feather(bm, [m(p) for p in line(root, tip, 8, sag=V((0, 0, .012)))], lambda p: UP, .038 - .005 * u, thick=.004,
                asym=.35, base=.45, notch=.5 if i >= 2 else 0.0)
    for i in range(5):                                          # the primary coverts
        u = i / 4
        root = V((-.005 - .09 * u, .004, .009 + .0012 * i))
        tip = root + V((-.03 - .04 * u, -.07 + .02 * u, 0))
        feather(bm, [m(p) for p in line(root, tip, 5, sag=V((0, 0, .003)))], lambda p: UP, .026, thick=.004, asym=.2, base=.7)


def build(col):
    bm = bmesh.new()
    build_body(bm)
    body = obj("Z3 crow body", bm, col, keep=(1,))
    bm = bmesh.new()
    build_legs(bm)
    legs = obj("Z3 crow legs", bm, col, LEGS, body, keep=(1,))
    bm = bmesh.new()
    build_head(bm)
    head = obj("Z3 crow head", bm, col, NECK, body)
    bm = bmesh.new()
    build_jaw(bm)
    jaw = obj("Z3 crow jaw", bm, col, GAPE, head)
    out = [body, legs, head, jaw]
    for sx, tag in ((-1, "L"), (1, "R")):
        bm = bmesh.new()
        build_folded(bm, sx)
        out.append(obj("Z3 crow folded " + tag, bm, col, V((0, 0, 0)), body))
        sh = V((SHOULDER.x * sx, SHOULDER.y, SHOULDER.z))
        bm = bmesh.new()
        build_wing(bm, sx)
        bmesh.ops.translate(bm, vec=sh, verts=bm.verts)
        wing = obj("Z3 crow wing " + tag, bm, col, sh, body)
        wr = sh + V((WRIST.x * (1 if sx < 0 else -1), WRIST.y, WRIST.z))
        bm = bmesh.new()
        build_hand(bm, sx)
        bmesh.ops.translate(bm, vec=wr, verts=bm.verts)
        hand = obj("Z3 crow hand " + tag, bm, col, wr, wing)
        out += [wing, hand]
    return out


def clear():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)


if __name__ == "__main__":
    clear()
    col = bpy.data.collections.new("Z3 crow")
    bpy.context.scene.collection.children.link(col)
    objs = build(col)
    bpy.context.view_layer.update()
    print("[ct_crow] tris", k.tris(objs), {o.name: k.tris([o]) for o in objs})
    if "--no-export" not in sys.argv:
        k.export(col.name, "z3_crow", "z3", lod=False)
