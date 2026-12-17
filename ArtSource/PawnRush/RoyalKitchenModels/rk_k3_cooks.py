"""K3 the cooks (R1097, rk-north, 2026-12-13): the kitchen's eleven 9 m chess-piece cooks from sheet A10 - one body for all
(README: "A10 요리사는 몸이 모두 같은 원통이다(머리만 기물)"): dark boots and trousers, a white jacket like a squat
cylinder, a dark collar, puffed sleeves over dark undersleeves, mitten hands, a white apron with bib, pocket and brass
rivets, a toque with a gold band; the heads are the pieces: rook (plate washer, pump hand), knight (pot scrubber), bishop
(four choppers, two board carriers), queen (saucier, a copper ladle), king (hearth keeper, a leather apron and a poker).
Not new banquet people (the user: the banquet hall's bh_figures are not reused) - made here from A10.

    blender -b --factory-startup --python rk_k3_cooks.py [-- stills]

Places and facings: RoyalKitchenBuilder.Cooks (feet, Unity yaw; the model faces +y, turned by -yaw). Height 9.3 m (the
builder's hat top). No rig (the user: rigging later): each cook is a body object and one object per arm (named
"K3 cook <name> arm L/R", origin at the shoulder) so the arms can be posed or rigged later. Where a device already
draws the working hands (RoyalKitchenBuilder.Devices: the pump hand's two hands on the lever, a chopper's arm on its
knife, a board chopper's hands on the board), that arm is left off here - a sleeve stub at the shoulder only - and the
devices' hands are the other zones' (rk-west pump, rk-mid knives and boards).
"""
import math, os, random, sys
import bpy, bmesh
from mathutils import Matrix, Vector, Euler

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rk_k3_common as k3   # noqa: E402
from rk_k3_common import *  # noqa: E402,F401,F403

SLOTS = ["ivory", "ebony", "apron", "gold", "brass", "leather", "glaze", "copper", "oak", "iron"]
IVORY, EBONY, APRON, GOLD, BRASS, LEATHER, GLAZE, COPPER, OAK, IRON = range(10)

SH_Z, SH_X = 4.45, 1.55        # the shoulders
HEAD_Z = 4.95                  # the neck's top (the head is big, as the sheet's: about 2 m)


def body(bm, apron_mat=APRON):
    """The common body, feet at 0, facing +y: sheet A10's chunky proportions - big boots, a short wide jacket."""
    for s in (-1, 1):
        ball(bm, (s * .62, .25, .45), 1.0, 22, 12, EBONY, scale=(.6, .86, .48))           # boots
        k3.lathe_into(bm, [(.56, .02), (.66, .05), (.66, .5), (.6, .55)], (s * .62, .1, 0), 22, EBONY, False, False)
        k3.lathe_into(bm, [(0, .6), (.5, .6), (.52, .75), (.5, 1.2), (0, 1.2)], (s * .62, 0, 0), 20, EBONY)
    k3.lathe_into(bm, [(0, 1.0), (1.3, 1.0), (1.48, 1.06), (1.56, 1.2), (1.55, 1.45), (1.47, 2.4), (1.43, 3.1),
                       (1.47, 3.9), (1.5, 4.3), (1.42, 4.62), (1.18, 4.82), (.9, 4.92), (0, 4.95)], (0, 0, 0), 44, IVORY)
    k3.lathe_into(bm, [(.68, 4.72), (.95, 4.74), (1.02, 4.88), (.95, 5.06), (.68, 5.08)], (0, 0, 0), 36, EBONY, False,
                  False)

    def band(a0, a1, z0, z1, r, mat, nz=6, na=14, flare=0.0):
        rows = []
        for i in range(nz + 1):
            z = z0 + (z1 - z0) * i / nz
            rr = r + flare * (1 - i / nz)
            rows.append([bm.verts.new((rr * math.sin(math.radians(a0 + (a1 - a0) * j / na)),
                                       rr * math.cos(math.radians(a0 + (a1 - a0) * j / na)), z)) for j in range(na + 1)])
        fs = []
        for i in range(nz):
            for j in range(na):
                fs.append(bm.faces.new((rows[i][j], rows[i][j + 1], rows[i + 1][j + 1], rows[i + 1][j])))
        for f in fs:
            f.material_index = mat
            f.smooth = True
        bmesh.ops.recalc_face_normals(bm, faces=fs)
        bmesh.ops.solidify(bm, geom=fs, thickness=.06)
    band(-64, 64, 1.12, 3.75, 1.5, apron_mat, flare=.1)          # the skirt, flared at the hem
    band(-32, 32, 3.7, 4.6, 1.52, apron_mat, nz=3, na=8)          # the bib
    band(-26, 26, 1.75, 2.6, 1.57, apron_mat, nz=2, na=6)         # the pocket
    for s in (-1, 1):
        band(s * 24 - 4, s * 24 + 4, 4.55, 4.9, 1.38, apron_mat, nz=2, na=2)
    for aa, z, r in ((-29, 4.5, 1.58), (29, 4.5, 1.58), (-23, 2.5, 1.63), (23, 2.5, 1.63), (-23, 1.85, 1.63),
                     (23, 1.85, 1.63), (-60, 3.65, 1.57), (60, 3.65, 1.57)):
        p = (r * math.sin(math.radians(aa)), r * math.cos(math.radians(aa)), z)
        k3.rivets(bm, [p], Vector((p[0], p[1], 0)).normalized(), .08, GOLD, 8)


def arm(name, col, side, pitch, out, elbow, inward=0.0, hand=True, stub=False, slots=SLOTS):
    """One arm, its object's origin at the shoulder (sheet A10): a big puffed ivory shoulder, a dark undersleeve, a puffed
    ivory forearm, a round mitten with a thumb. pitch = the upper arm's lift forward (deg, 0 = hanging), out = outward,
    elbow = the forearm's further bend forward. stub: the shoulder puff only (a device draws the rest)."""
    bm = bmesh.new()
    S = Vector((0, 0, 0))
    down = Vector((0, 0, -1))
    up_dir = (Matrix.Rotation(math.radians(-side * out), 3, "Y") @ Matrix.Rotation(math.radians(pitch), 3, "X")) @ down
    fore_dir = (Matrix.Rotation(math.radians(side * inward), 3, "Z") @
                Matrix.Rotation(math.radians(-side * out * .5), 3, "Y") @
                Matrix.Rotation(math.radians(pitch + elbow), 3, "X")) @ down     # inward: the forearm turned in
    vs = k3.lathe_into(bm, [(0, -.75), (.45, -.68), (.66, -.4), (.7, -.05), (.6, .25), (.35, .42), (0, .45)], (0, 0, 0),
                       20, IVORY, False, False)
    bmesh.ops.transform(bm, matrix=k3.axis_frame(S + Vector((side * .1, 0, -.1)), -up_dir), verts=list(vs))
    E = S + up_dir * 1.15
    if stub:
        ob = k3.obj(name, bm, col, slots)
        return ob, E, None
    tube(bm, S + up_dir * .5, E, .38, 16, EBONY)
    vs = k3.lathe_into(bm, [(0, -.05), (.4, -.05), (.55, .15), (.58, .5), (.52, .85), (.4, .98), (0, 1.0)], (0, 0, 0),
                       18, IVORY, False, False)
    bmesh.ops.transform(bm, matrix=k3.axis_frame(E, fore_dir), verts=list(vs))
    H = E + fore_dir * 1.35
    if hand:
        ball(bm, H, .52, 18, 12, IVORY, scale=(.92, 1.0, 1.05))
        ball(bm, H + Vector((-side * .38, .2, .18)), .2, 10, 8, IVORY)
    ob = k3.obj(name, bm, col, slots)
    return ob, E, H


def toque(bm, z0, r=.95, h=2.1, band_mat=GOLD):
    """The chef's hat: a straight band and a big pleated puff (sheet A10), a gold band riveted round its foot."""
    seg = 44
    prof = [(r, 0), (r, .55), (r * 1.1, .7), (r * 1.28, 1.0), (r * 1.36, 1.35), (r * 1.3, 1.68), (r * 1.08, 1.92),
            (r * .6, 2.06), (0, h)]
    vs = k3.lathe_into(bm, prof, (0, 0, z0), seg, APRON, False, False)
    for v in vs:
        p = v.co - Vector((0, 0, z0))
        if p.z > .6:
            a = math.atan2(p.y, p.x)
            rr = Vector((p.x, p.y, 0))
            if rr.length > 1e-4:
                v.co += rr.normalized() * (.07 * math.cos(7 * a)) * min(1, (p.z - .6) / .3) * (1.2 - p.z / h)
                v.co.z += .05 * math.cos(7 * a) * max(0, (p.z - 1.6) / .5)
    k3.lathe_into(bm, [(r - .02, .0), (r + .07, .02), (r + .07, .26), (r - .02, .28)], (0, 0, z0 + .08), seg, band_mat,
                  False, False)
    k3.rivets(bm, [(math.sin(a) * (r + .08), math.cos(a) * (r + .08), z0 + .21) for a in
                   [math.radians(d) for d in (-45, 0, 45)]], (0, 1, 0), .06, BRASS, 6)


def eyes(bm, z, r, spread=.36, size=.15):
    for s in (-1, 1):
        a = math.asin(spread / r)
        ball(bm, (s * spread, r * math.cos(a) - .03, z), size, 12, 8, EBONY, scale=(.72, .5, 1.3))


def head(bm, kind):
    Z = HEAD_Z
    if kind.startswith("rook"):
        k3.lathe_into(bm, [(0, Z), (1.05, Z), (1.12, Z + .15), (1.1, Z + 1.35), (1.25, Z + 1.5), (1.28, Z + 1.9),
                           (.95, Z + 1.9), (0, Z + 1.9)], (0, 0, 0), 44, IVORY)
        for i in range(4):
            aa = math.radians(45 + 90 * i)
            block(bm, (math.sin(aa) * 1.08, math.cos(aa) * 1.08, Z + 2.15), (.68, .38, .55), .07, 2, IVORY, rot=-aa)
        eyes(bm, Z + .8, 1.12)
        toque(bm, Z + 1.75, .9, 2.05)
    elif kind.startswith("knight"):
        # sheet A10's horse: a long face reaching forward and down, a domed brow, ears, a crest mane down the back
        tube(bm, (0, -.1, Z - .2), (0, .15, Z + .9), .85, 24, IVORY)
        ball(bm, (0, .05, Z + 1.35), 1.0, 26, 16, IVORY, scale=(.88, 1.0, .95))
        face_dir = Vector((0, .9, -.32)).normalized()
        c = Vector((0, .35, Z + 1.3)) + face_dir * .95
        part = bmesh.new()
        res = bmesh.ops.create_uvsphere(part, u_segments=24, v_segments=14, radius=1.0)
        for f in part.faces:
            f.material_index = IVORY
            f.smooth = True
        part.transform(Matrix.Diagonal((.7, 1.2, .68, 1)))
        k3.merge(bm, part, Matrix.Translation(c) @ Matrix.Rotation(math.atan2(face_dir.z, face_dir.y), 4, "X"))
        tip = c + face_dir * 1.05
        for s in (-1, 1):
            ball(bm, tip + Vector((s * .25, .05, .12)), .1, 8, 6, EBONY, scale=(1, .5, 1.3))           # nostrils
            ball(bm, (s * .72, .55, Z + 1.55), .14, 10, 8, EBONY, scale=(.5, .9, 1.25))                # eyes
            k3.lathe_into(bm, [(.26, 0), (.2, .3), (.07, .6), (0, .66)], (s * .5, -.1, Z + 2.2), 10, IVORY, True,
                          False)
        for i in range(9):
            t = i / 8
            aa = math.radians(75 - 130 * t)
            p = Vector((0, -.25 + math.cos(aa) * 1.05 - .6, Z + 1.25 + math.sin(aa) * 1.05))
            ball(bm, p, .36, 12, 8, IVORY, scale=(.42, 1.0, .9))
        toque(bm, Z + 2.25, .78, 1.75)
    elif kind.startswith("bishop"):
        ball(bm, (0, 0, Z + .9), 1.12, 32, 20, IVORY)
        eyes(bm, Z + .75, 1.12)
        k3.lathe_into(bm, [(1.15, Z + 1.05), (1.17, Z + 1.4), (1.05, Z + 1.85), (.78, Z + 2.25), (.4, Z + 2.55),
                           (0, Z + 2.68)], (0, 0, 0), 40, IVORY, False, False)
        k3.lathe_into(bm, [(1.14, Z + 1.02), (1.24, Z + 1.06), (1.24, Z + 1.28), (1.16, Z + 1.32)], (0, 0, 0), 40, GOLD,
                      False, False)
        pts = [(0, 1.2, Z + 1.28), (0, 1.1, Z + 1.7), (0, .86, Z + 2.1), (0, .5, Z + 2.45), (0, .12, Z + 2.67)]
        for p0, p1 in zip(pts, pts[1:]):
            tube(bm, p0, p1, .12, 8, GOLD)
        ball(bm, (0, 0, Z + 2.74), .2, 12, 8, GOLD)
        toque(bm, Z + 2.55, .7, 1.6)
    elif kind.startswith("queen"):
        ball(bm, (0, 0, Z + .9), 1.12, 32, 20, IVORY)
        eyes(bm, Z + .75, 1.12)
        k3.lathe_into(bm, [(1.08, Z + 1.2), (1.22, Z + 1.24), (1.24, Z + 1.6), (1.12, Z + 1.62)], (0, 0, 0), 44, GOLD,
                      False, False)
        for i in range(9):
            aa = 2 * math.pi * i / 9
            base = Vector((math.sin(aa) * 1.18, math.cos(aa) * 1.18, Z + 1.6))
            tip = base + Vector((math.sin(aa) * .16, math.cos(aa) * .16, .55))
            tube(bm, base, tip, .13, 8, GOLD)
            ball(bm, tip + Vector((0, 0, .12)), .17, 10, 6, GOLD)
        toque(bm, Z + 1.45, .88, 1.95)
    elif kind.startswith("king"):
        k3.lathe_into(bm, [(0, Z), (1.05, Z), (1.12, Z + .15), (1.1, Z + 1.5), (0, Z + 1.5)], (0, 0, 0), 44, IVORY)
        eyes(bm, Z + .8, 1.12)
        k3.lathe_into(bm, [(1.08, Z + 1.3), (1.24, Z + 1.34), (1.26, Z + 1.75), (1.12, Z + 1.77)], (0, 0, 0), 44, GOLD,
                      False, False)
        for i in range(8):
            aa = 2 * math.pi * i / 8
            base = Vector((math.sin(aa) * 1.2, math.cos(aa) * 1.2, Z + 1.75))
            block(bm, base + Vector((0, 0, .26)), (.42, .16, .52), .06, 2, GOLD, rot=-aa)
            ball(bm, base + Vector((0, 0, .6)), .14, 10, 6, GOLD)
        toque(bm, Z + 1.5, .92, 1.85)
        c = Vector((0, 1.12, Z + 2.65))                 # the gold cross on the toque's front (sheet)
        block(bm, c, (.2, .12, .78), .03, 1, GOLD)
        block(bm, c + Vector((0, 0, .12)), (.58, .12, .2), .03, 1, GOLD)


def plates(bm, c, n=5, r=1.0):
    x, y, z = c
    for i in range(n):
        zz = z + i * .13
        k3.lathe_into(bm, [(0, 0), (r * .62, 0), (r * .95, .07), (r, .11), (r * .9, .11), (r * .6, .045), (0, .045)],
                      (x, y, zz), 32, GLAZE, False, False)
        k3.lathe_into(bm, [(r * .9, .105), (r, .11), (r * 1.005, .125), (r * .9, .118)], (x, y, zz), 32, GOLD, False,
                      False)


def ladle(bm, hand):
    """A copper ladle: a deep bowl, a long oak handle with a brass ferrule and a hanging ring."""
    h = Vector(hand)
    bowl = h + Vector((.9, 1.35, .9))
    k3.lathe_into(bm, [(0, 0), (.5, .03), (.72, .25), (.78, .55), (.74, .58), (.68, .3), (.45, .1), (0, .08)],
                  tuple(bowl), 28, COPPER, False, False)
    tube(bm, h + Vector((-.5, -.75, -.5)), bowl + Vector((-.3, -.35, .4)), .09, 10, OAK)
    tube(bm, bowl + Vector((-.45, -.53, .28)), bowl + Vector((-.25, -.3, .45)), .12, 10, BRASS)
    k3.lathe_into(bm, [(.15, -.03), (.2, 0), (.15, .03), (.1, 0)], tuple(h + Vector((-.6, -.9, -.62))), 12, BRASS,
                  False, False, axis="x")


def poker(bm, hand):
    """The hearth keeper's poker: a long iron rod, a hook at the foot, a ring at the top, a brass collar."""
    h = Vector(hand)
    top = h + Vector((.45, .35, 2.4))
    foot = h + Vector((-.5, -.1, -4.6))
    tube(bm, foot, top, .12, 10, IRON)
    k3.lathe_into(bm, [(.3, -.06), (.38, 0), (.3, .06), (.22, 0)], tuple(top + Vector((0, 0, .35))), 16, IRON, False,
                  False, axis="y")
    tube(bm, h + Vector((0.05, .02, .55)), h + Vector((0.06, .03, .75)), .17, 10, BRASS)
    tube(bm, foot, foot + Vector((.55, .1, -.05)), .11, 8, IRON)
    tube(bm, foot + Vector((.55, .1, -.05)), foot + Vector((.62, .12, .4)), .1, 8, IRON)


# kind: (left arm (pitch, out, elbow) or "stub"/None, right arm, the prop, apron slot)
KINDS = {
    "rook_plates": ((18, 10, 66, 48), (18, 10, 66, 48), "plates", APRON),
    "knight_brush": ((28, 12, 35, 32), (50, 8, 30, 28), None, APRON),        # hands on the drums' crank and brush (rk-west's)
    "rook_lift": ("stub", "stub", None, APRON),                      # the pump's lever carries the hands (Devices)
    "bishop_cleaver": ((25, 12, 55, 32), "stub", None, APRON),           # the knife carries the chopping arm (Devices)
    "bishop_board": ("stub", "stub", None, APRON),                   # the board carries the hands (Devices)
    "queen_ladle": ((18, 16, 55, 30), (32, 14, 50, 26), "ladle", APRON),
    "king_poker": ((15, 14, 40, 34), (25, 16, 62, 32), "poker", LEATHER),
}


def cook(col, name, kind, feet=(0.0, 0.0), facing=0.0):
    """One cook at feet (Blender x, y) turned by the Unity yaw `facing`: the body object and its arms."""
    left, right, prop, apron_mat = KINDS[kind]
    bm = bmesh.new()
    body(bm, apron_mat)
    head(bm, kind)
    ob = k3.obj("K3 cook " + name, bm, col, SLOTS)
    k3.cyl_uvs(ob, "z", Vector((0, 0, 0)))
    obs = [ob]
    hands = {}
    for s, spec, tag in ((-1, left, "L"), (1, right, "R")):
        if spec is None:
            continue
        stub = spec == "stub"
        pitch, out, elbow, inward = (70, 6, 10, 0) if stub else spec
        a, E, H = arm("K3 cook %s arm %s" % (name, tag), col, s, pitch, out, elbow, inward, stub=stub)
        a.location = (s * SH_X, 0, SH_Z)
        a.parent = ob
        k3.cyl_uvs(a, "z", Vector((s * SH_X, 0, SH_Z)))
        obs.append(a)
        if H is not None:
            hands[tag] = Vector((s * SH_X, 0, SH_Z)) + H
    if prop:
        bm = bmesh.new()
        if prop == "plates" and hands:
            mid = (hands["L"] + hands["R"]) / 2
            plates(bm, (mid.x, mid.y + .1, mid.z - .45))
        elif prop == "ladle":
            ladle(bm, hands["R"])
        elif prop == "poker":
            poker(bm, hands["R"])
        p = k3.obj("K3 cook %s %s" % (name, prop), bm, col, SLOTS)
        p.parent = ob
        k3.uvs(p, salt=hash(name) % 97)
        obs.append(p)
    ob.location = (feet[0], feet[1], 0)
    ob.rotation_euler = (0, 0, yaw(facing))
    return obs


def build(where=True):
    col = k3.collection("K3 cooks")
    for name, kind, feet, facing in COOKS:
        cook(col, name, kind, feet if where else (0, 0), facing if where else 0)
    return col


def lineup():
    """The six kinds in a row like sheet A10 (for the compare still)."""
    col = k3.collection("K3 cooks lineup")
    order = [("washer", "rook_plates"), ("scrubber", "knight_brush"), ("pump", "rook_lift"), ("chopper", "bishop_cleaver"),
             ("saucier", "queen_ladle"), ("keeper", "king_poker")]
    for i, (n, kind) in enumerate(order):
        cook(col, "lineup " + n, kind, (i * 5.2, 0), 180)
    return col


if __name__ == "__main__":
    k3.fresh()
    col = build()
    print("[k3 cooks] total", k3.tris_of(col), "(%d objects)" % len(col.objects))
    for kind in KINDS:
        pass
    k3.save("rk_k3_cooks")
    if "stills" in sys.argv:
        for o in col.all_objects:
            o.hide_render = True
        lu = lineup()
        S = k3.STILLS
        k3.render(os.path.join(S, "cooks.png"), (13, 0, 4.8), -8, 6, 50, 40, 2000, 640)
        k3.compare(os.path.join(k3.REF, "cooks.png"), os.path.join(S, "cooks.png"), os.path.join(S, "cooks_compare.png"))
        for o in bpy.data.objects:
            if o.name.startswith("K3 cook lineup washer") or o.name.startswith("K3 cook lineup keeper"):
                pass
        for i, (n, ref) in enumerate((("washer", "cook_rook_plates"), ("scrubber", "cook_knight_brush"),
                                      ("pump", "cook_rook_lift"), ("chopper", "cook_bishop_cleaver"),
                                      ("saucier", "cook_queen_ladle"), ("keeper", "cook_king_poker"))):
            k3.render(os.path.join(S, ref + ".png"), (i * 5.2, 0, 4.7), -22, 10, 15, 50, 760, 1000)
            k3.compare(os.path.join(k3.REF, ref + ".png"), os.path.join(S, ref + ".png"),
                       os.path.join(S, ref + "_compare.png"))
        print("[k3 cooks] one cook", k3.k.tris([o for o in bpy.data.objects if o.name.startswith("K3 cook lineup keeper")]))
