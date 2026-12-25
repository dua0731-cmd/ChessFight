# R1178: the court at the end of 2-6 the portrait gallery: "대화랑", the grand gallery where the great portraits hang.
#   python c26_gallery.py    (its frame first: python borrow.py)
#
# The door behind the last picture wall opens into the gallery the long one led to: the same crimson cloth between
# sandstone piers, the same gilt frames and glass barrel on wooden ribs (the gallery's own models), but wide, with a coffered
# cove under the glass, and the king, the queen and their court life-size on the walls. The door to the upper palace at its end.
import math

import numpy as np

import court_kit as K
import palace_front as P
import upper_gate as U
from court_kit import Frame, Hole, facing, norm

COURT = "C26_Gallery"
MODEL = "PawnRushCourts/%s/%s" % (COURT, COURT)
HALL = "PortraitGallery/Models/G8/"
STONE, PIER, CLOTH, WALNUT, GOLD, PLASTER, WOOD, GLASS, CANVAS = "PG_Stone", "PG_Sandstone", "PG_WallCloth", "PG_Walnut", "PG_Gold", "PG_Plaster", "PG_Wood", "PG_Glass", "PG_Canvas"
STYLE = U.Style(wall=STONE, trim=STONE, plinth=WALNUT, band=GOLD, accent=WALNUT, roof=U.NAVY, ridge=GOLD, gold=GOLD, wood=WALNUT, iron=GOLD, glass="PRC_SkyPane", dark="PR_Cor_ShadeBrown",
                ceiling=PLASTER, cloth=U.NAVY, candle="BH_Wax", runner=("PG_Carpet", GOLD), field=PLASTER, column=PIER, base=PIER, r=.03)
SIDE, ENTRY = 22.45, .62                # the walls' planes; the gallery's own outside wall reaches z .5
PIERS = (1.05, 8.55, 16.05, 23.55)
BAYS = (4.8, 12.3, 19.8)
SPRING = U.CORNICE + U.HIGH             # the cove rises from the beam
EYE, HIGH = 9.85, 12.3                  # and ends where the gallery's glass barrel stands: its half width, its foot
DOOR = 2.5                              # the gallery's way out: 5 m wide, 4 m high
# the pictures of the gallery's canvas sheet: u0, u1, v0, v1
KING, QUEEN, BISHOP, KNIGHT = [(x + .001, x + .249, .658, .967) for x in (0., .25, .5, .75)]
ROOK, PAWN, CROWN = [(x + .001, x + .249, .283, .592) for x in (0., .25, .5)]
RIDER = (.751, .999, .283, .592)
COURTIERS, PALACE = (.002, .373, .004, .25), (.377, .748, .004, .25)
WIDE, TALL = 4., 5.                     # a canvas; its frame stands .4 round it, a shell on top


def curve(t):
    """The cove's line: 0 the wall's beam, 1 the glass barrel's foot."""
    a = t * math.pi / 2
    return np.array([SIDE - (SIDE - EYE) * (1 - math.cos(a)), SPRING + (HIGH - SPRING) * math.sin(a)])


class Gallery(U.Upper):
    def wall(self, F, u0, u1, v0, v1, holes=(), mat=None, course=None, block=None, **k):
        """Flat: the gallery's stone has its joints in its picture."""
        self.q.ashlar(F, u0, u1, v0, v1, mat or self.s.wall, course=1.6, block=3., depth=.0, r=.0, jitter=0., holes=holes, puff=0., pad=.03)

    def feet(self):
        for a, b in ((7.05, 9.44), (14.56, 22.6)):
            for side in (-1, 1):
                self.dado(*sorted((side * a, side * b)), mat=WALNUT, cap=GOLD)


def ends(up, side, lo, hi):
    """Beside the teams' doors: the cloth, a picture between two piers."""
    q, F = up.q, up.F
    q.panel(F, lo, hi, 0., HIGH + .4, CLOTH, cut=4.)
    for u in (16.85, 21.95):
        U.pilaster(q, F, side * u, U.DADO, U.CORNICE, .44, .36, PIER, GOLD)


def side_wall(q, up, side):
    F = facing("w" if side > 0 else "e", side * SIDE)
    q.panel(F, ENTRY - .1, U.FACE + .1, 0., SPRING, CLOTH, cut=4.)
    for z in PIERS:
        U.pilaster(q, F, z, U.DADO, U.CORNICE, .5, .42, PIER, GOLD)
    up.dado(ENTRY - .1, U.FACE, F=facing("w" if side > 0 else "e", side * 22.03), mat=WALNUT, cap=GOLD)
    U.entablature(q, [(side * SIDE, ENTRY - .1), (side * SIDE, U.FACE)], U.CORNICE, U.HIGH, STONE, GOLD, side=-side)


def entry_wall(q, up):
    """The wall round the gallery's door: a stone doorcase under a broken pediment, the two great landscapes beside it."""
    F = facing("n", ENTRY)
    door = Hole(0., DOOR, 0., 4., 0., "square")
    for a in (-1, 1):
        q.panel(F, *sorted((a * DOOR, a * 22.6)), 0., HIGH + .4, CLOTH, cut=4.)
    q.panel(F, -DOOR, DOOR, 4., HIGH + .4, CLOTH, cut=4.)
    # the door's frame and what stands on it
    for a in (-1, 1):
        q.cbox(F, *sorted((a * DOOR, a * (DOOR + .34))), 0., 4.34, -.7, .2, STONE, .04, skip="bd")
        q.cbox(F, *sorted((a * (DOOR + .34), a * (DOOR + .42))), 0., 4.42, -.1, .12, GOLD, .02, skip="bd")
        U.pilaster(q, F, a * 3.62, 0., 4.75, .42, .4, PIER, GOLD)
    q.cbox(F, -DOOR - .34, DOOR + .34, 4., 4.34, -.7, .2, STONE, .04, skip="b")
    q.cbox(F, -DOOR - .42, DOOR + .42, 4.34, 4.42, -.1, .12, GOLD, .02, skip="b")
    U.entablature(q, [(4.3, ENTRY), (4.3, ENTRY + .42), (-4.3, ENTRY + .42), (-4.3, ENTRY)], 4.75, .8, STONE, GOLD, k=.8)
    q.panel(facing("down", 4.75), -4.3, 4.3, ENTRY, ENTRY + .42, STONE)
    q.panel(facing("up", 5.5), -4.4, 4.4, ENTRY, ENTRY + .5, STONE)
    for a in (-1, 1):
        # half a pediment each side of the crown
        for poly, out in (([(4.55, 5.53), (4.55, 5.8), (1.35, 7.0), (1.35, 6.62)], .5), ([(4.3, 5.5), (4.0, 5.66), (1.35, 6.66), (1.35, 5.5)], .3)):
            q._stone(F, np.array(poly) * (a, 1.), out, 0., STONE, .04)
    up.crown(F, 0., 5.72, 1.35, w=.22)
    for a in (-1, 1):
        for x in (6.2, 15.8, 21.95):
            U.pilaster(q, F, a * x, U.DADO, U.CORNICE, .44, .36, PIER, GOLD)
        up.dado(*sorted((a * 4.3, a * 22.6)), F=facing("n", 1.02), mat=WALNUT, cap=GOLD)
    U.entablature(q, [(22.6, ENTRY), (-22.6, ENTRY)], U.CORNICE, U.HIGH, STONE, GOLD)
    q.panel(facing("up", -.02), -DOOR - .4, DOOR + .4, -.6, .8, STONE)


def cove(q, side):
    """From the beam to the glass: plaster coffers in gold between sandstone ribs."""
    rows, z0, z1 = 3, ENTRY - .1, U.FACE + .1
    def at(t, d=0.):
        p, n = curve(t), curve(t + .002) - curve(t - .002)
        n = norm(np.array([-n[1], n[0]]))
        n = n if n[1] < 0 or n[0] < 0 and n[1] < .3 else -n
        p = p + n * d
        return p[0] * side, p[1]
    def sheet(t0, t1, a, b, d, mat, k):
        ts = np.linspace(t0, t1, k + 1)
        G = np.array([[(*at(t, d), z) for t in ts] for z in (a, b)])
        run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(G[0], axis=0), axis=1))])
        q.grid(G, mat, out=(-side * .4, -1., 0.), uv=np.array([[(r, z) for r in run] for z in (a, b)]))
    def edge(t0, t1, z, d0, d1, mat, way, k):
        ts = np.linspace(t0, t1, k + 1)
        q.grid(np.array([[(*at(t, d), z) for t in ts] for d in (d0, d1)]), mat, out=(0, 0, way))
    k = 12 if not q.low else 6
    sheet(0., 1., z0, z1, -.02, PLASTER, k)
    ribs = PIERS + BAYS
    for z in ribs:
        w = .42 if z in PIERS else .2
        sheet(0., 1., z - w, z + w, .3, PIER, k)
        for s in (-1, 1):
            edge(0., 1., z + s * w, -.05, .3, PIER, s, k)
            if not q.low:
                a, b = sorted((z + s * (w - .05), z + s * (w - .12)))
                sheet(0., 1., a, b, .32, GOLD, k)
    for i in range(1, rows):
        t = i / rows
        sheet(t - .012, t + .012, z0, z1, .22, PIER, 1)
        for s in (-1, 1):
            a, b = at(t + s * .012, -.05), at(t + s * .012, .22)
            q.faces([[(*a, z0), (*a, z1), (*b, z1), (*b, z0)]], PIER, out=np.array([*(np.array(at(min(1., t + s * .05))) - np.array(at(t))), 0.]))
    zs = sorted(ribs)
    for i in range(len(zs) - 1):
        a, b = zs[i] + (.42 if zs[i] in PIERS else .2) + .28, zs[i + 1] - (.42 if zs[i + 1] in PIERS else .2) - .28
        if q.low:
            continue
        for r in range(rows):
            t0, t1 = r / rows + .035, (r + 1) / rows - .035
            g = .07
            sheet(t0, t1, a, a + g, .04, GOLD, 4)
            sheet(t0, t1, b - g, b, .04, GOLD, 4)
            sheet(t0, t0 + .009, a, b, .04, GOLD, 1)
            sheet(t1 - .009, t1, a, b, .04, GOLD, 1)
            p, d = np.array(at((t0 + t1) / 2)), np.array(at((t0 + t1) / 2, .1))
            n = norm(d - p)
            U.flower(q, Frame((p[0], p[1], (a + b) / 2), (0, 0, 1), (-n[1], n[0], 0), (n[0], n[1], 0)), .42, GOLD)
    # the ring the glass barrel stands on
    x = side * EYE
    prof = [(-.34, -.02), (.02, -.3), (.12, -.3), (.12, -.16), (.2, -.1), (.2, .25), (.12, .32), (.12, .5)]
    q.mould([(x, z0), (x, z1)], prof, PIER, y=HIGH, side=-side)
    q.mould([(x, z0), (x, z1)], [(.16, .0), (.24, .02), (.24, .1), (.16, .12)], GOLD, y=HIGH, side=-side)


def lunettes(q):
    """Over the beam at the two ends: the teams' colours by the crown's sun, a stone band under the glass."""
    F = facing("s", U.FACE)
    q.panel(F, -7.7, 7.7, SPRING - .1, HIGH + .4, CLOTH, w=.012, cut=4.)
    q.panel(F, *(-16.5, -7.6), SPRING - .1, HIGH + .4, CLOTH, w=.012, cut=4.)
    q.panel(F, *(7.6, 16.5), SPRING - .1, HIGH + .4, CLOTH, w=.012, cut=4.)
    for a in (-1, 1):
        h = Hole(a * P.GATE, 1.55, SPRING + .3, 9.9)
        q.arch(F, h, .34, STONE, n=13, front=.18, reveal=0., r=.03, course=1.1, key=.1, key_mat=GOLD)
        q.arch(F, h.grown(-.1), .09, GOLD, n=15, front=.13, reveal=0., r=.012, course=1.4)
        U.lights(q, F, h, .03, PLASTER)
        q.cbox(F, a * P.GATE - 2.0, a * P.GATE + 2.0, SPRING + .06, SPRING + .32, -.05, .26, STONE, .03, skip="b")
    for way, z, s in (("s", U.FACE, 1), ("n", ENTRY, -1)):
        G = facing(way, z)
        q.cbox(G, -EYE - .1, EYE + .1, HIGH - .32, HIGH + .5, -.1, .3, PIER, .04, skip="b")
        q.cbox(G, -EYE - .1, EYE + .1, HIGH, HIGH + .1, -.1, .36, GOLD, .03, skip="b")


def picture(q, F, u, v, k, sheet, turned=False, wide=None):
    """A canvas on a wall, its painting from the gallery's sheet."""
    a, b = (wide or WIDE) * k / 2, TALL * k / 2
    if wide:
        b = wide * k / 3.
    u0, u1, v0, v1 = sheet
    s = np.sign(np.dot(np.cross(F.u, F.v), F.w))        # which way u runs, seen from the room
    P_ = [F.at(u - a, v - b, .06), F.at(u + a, v - b, .06), F.at(u + a, v + b, .06), F.at(u - a, v + b, .06)]
    uv = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
    if turned:
        uv = [(u1, v0), (u1, v1), (u0, v1), (u0, v0)]
    if s > 0:
        uv = [uv[1], uv[0], uv[3], uv[2]]
    q.faces([P_], CANVAS, uv=[uv], out=F.w)


def lamp(q, F, u, v):
    """A brass picture light: an arm from the wall, a long shade."""
    q.tube(F.at(np.array([u, u, u]), np.array([v + .12, v + .3, v + .14]), np.array([0., .3, .62])), .03, GOLD, n=5)
    q.cbox(F, u - .75, u + .75, v + .02, v + .16, .5, .7, GOLD, .05, skip="")


def hung():
    """What hangs where: (frame of the wall, u, v, size, the painting, yaw of its frame, turned, wide)."""
    E, W, S, N = facing("w", SIDE), facing("e", -SIDE), facing("s", U.FACE), facing("n", ENTRY)
    return [(E, BAYS[0], 4.3, .92, KNIGHT, 0., False, None), (E, BAYS[1], 4.3, .98, KING, 0., False, None), (E, BAYS[2], 4.3, .92, BISHOP, 0., False, None),
            (W, BAYS[0], 4.3, .92, ROOK, 180., False, None), (W, BAYS[1], 4.3, .98, QUEEN, 180., False, None), (W, BAYS[2], 4.3, .92, CROWN, 180., False, None),
            (S, 19.4, 4.3, .84, RIDER, -90., True, None), (S, -19.4, 4.3, .84, PAWN, -90., False, None),
            (N, 11., 4.35, 1., COURTIERS, 90., False, 7.), (N, -11., 4.35, 1., PALACE, 90., False, 7.)]


def sign_post(q):
    """The game's name board on two walnut posts with gold crowns: an easel of the gallery's."""
    for x in (-2.9, 2.9):
        q.box(x - .3, x + .3, -3.9, -3.74, -.3, .3, PIER, .03, skip="d")
        q.box(x - .2, x + .2, -3.76, -3.5, -.2, .2, WALNUT, .03, skip="d")
        q.box(x - .22, x + .22, -3.52, -3.44, -.22, .22, GOLD, .02)
        q.box(x - .12, x + .12, -3.46, .92, -.12, .12, WALNUT, .02, skip="d")
        q.lathe(x, 0., [(.13, 0), (.22, .05), (.22, .12), (.11, .18), (.19, .32), (.19, .4), (.05, .48), (.08, .58), (.01, .68)], GOLD, y=.9, n=14)
    q.tube([(-2.85, .34, 0.), (2.85, .34, 0.)], .055, GOLD, n=8)
    for x in (-1.9, 1.9):
        q.box(x - .025, x + .025, -.95, .32, -.025, .025, GOLD, .008)


def build(lod):
    q = K.Kit(lod)
    up = Gallery(q, STYLE, top=HIGH + .4)
    up.build(ends)
    q.part("Lunettes")
    lunettes(q)
    for side, name in ((-1, "W"), (1, "E")):
        q.part("Side" + name)
        side_wall(q, up, side)
        q.part("Cove" + name)
        cove(q, side)
    q.part("Entry")
    entry_wall(q, up)
    q.part("Pictures")
    for F, u, v, k, sheet, yaw, turned, wide in hung():
        picture(q, F, u, v, k, sheet, turned, wide)
        if wide is None and yaw in (0., 180.):
            lamp(q, F, u, v + TALL * k / 2 + .62)
    q.part("SignPost")
    sign_post(q)
    return q


def layout(parts):
    pieces = []
    for p in parts:
        if p == "SignPost":
            continue
        piece = {"name": p, "model": MODEL, "part": p, "lod": .3, "cull": .01}
        if p in ("CoveW", "CoveE", "Entry", "Lunettes"):
            piece["still"] = True
        pieces.append(piece)
    for i, (F, u, v, k, sheet, yaw, turned, wide) in enumerate(hung()):
        at = F.at(u, v, 0.)
        size = [1., k, k] if wide is None else [1., wide / 3. * 2 / TALL, wide / WIDE]
        pieces.append({"name": "Frame %d" % i, "model": "PawnRushCourts/%s/C26_Frame" % COURT, "part": "Frame", "at": [round(float(c), 3) for c in at], "yaw": yaw, "scale": size, "lod": .4, "cull": .02})
    # the glass barrel: the gallery's last bay twice, back to back, its glass and its long rails drawn out over both
    long = (U.FACE - ENTRY + .5) / 151.6
    for name, z, yaw in (("Glass N", U.FACE + .25, 0.), ("Glass S", ENTRY - .25, 180.)):
        pieces.append({"name": name, "model": HALL + "pg_g8_vault", "part": "pg_g8_vault_wood z148|pg_g8_vault_glass z148", "at": [0., HIGH + .305, z], "yaw": yaw, "scale": [1., 1., 1.07], "pivot": [0., 25.1, 159.6], "still": True})
        pieces.append({"name": "Ties " + name[-1], "model": HALL + "pg_g8_beams", "part": "pg_g8_beams_wood z148|pg_g8_beams_iron z148", "at": [0., HIGH + .3, z], "yaw": yaw, "scale": [1., 1., 1.07], "pivot": [0., 25.1, 159.6], "still": True})
    pieces.append({"name": "Glass long", "model": HALL + "pg_g8_vault", "part": "pg_g8_vault_wood long|pg_g8_vault_glass long", "at": [0., HIGH + .3, ENTRY - .25], "scale": [1., 1., round(long, 4)], "pivot": [0., 25.1, 8.0], "still": True})
    lamps = P.gallery_lamps()
    for i, (F, u, v, k, sheet, yaw, turned, wide) in enumerate(hung()):
        if wide is None and yaw in (0., 180.):
            at = F.at(u, v + TALL * k / 2 + .4, 1.0)
            lamps.append({"at": [round(float(c), 3) for c in at], "range": 9., "light": 1.5, "flame": 0., "color": [1., .86, .66]})
    M = "PortraitGallery/Materials/"
    floor = {"pattern": "grid", "slab": [2., 2.], "joint": .012, "bevel": .008, "sink": .01, "stones": [M + "PG_Floor"], "border": M + "PG_FloorBorder", "borderWidth": 1., "grout": M + "PG_Walnut", "curb": M + STONE,
             "pit": M + STONE, "uv": 1., "curbUv": 1., "carpet": M + "PG_Carpet", "carpetEdge": M + GOLD, "carpetHalf": 1.6, "carpetEdgeWidth": .15}
    # the gallery's door is narrower than the games' own ways in
    bodies = [{"name": "Court entry", "min": [min(a, b), -1., -.9], "max": [max(a, b), 12., ENTRY], "when": 1} for a, b in ((-22.9, -DOOR), (DOOR, 22.9))]
    bodies.append({"name": "Court entry head", "min": [-DOOR, 4., -.9], "max": [DOOR, 12., ENTRY], "when": 1})
    bodies += K.sign_posts(.16, 5.1)
    slots = [{"slot": s, "file": M + s} for s in (STONE, PIER, CLOTH, WALNUT, GOLD, PLASTER, WOOD, GLASS, CANVAS, "PG_Carpet")]
    slots += [{"slot": "PG | " + a, "file": M + "PG_" + b} for a, b in (("gold", "Gold"), ("wood", "Wood"), ("glass", "Glass"), ("canvas", "Canvas"), ("iron", "Steel"), ("steel", "Steel"), ("stone", "Stone"))]
    return {"id": COURT, "place": "대화랑", "indoor": True, "materials": slots, "pieces": pieces, "bodies": bodies, "lamps": lamps, "banners": [],
            "pennant": {"at": [12., 11.28, 24.05], "width": 1.85, "height": 2.12}, "floor": floor, "signPost": {"model": MODEL, "part": "SignPost"},
            # through the glass roof one sees the sky and not the next section's outside
            "skies": [{"min": [-160., 7.66, 36.3], "max": [160., 90., 36.3]}]}


if __name__ == "__main__":
    kits = [build(0), build(1)]
    count = K.save_fbx("%s/%s/%s.fbx" % (K.OUT, COURT, COURT), kits, colours=False)
    print("  ".join("%s %d" % i for i in count.items()))
    K.save_layout(COURT, layout(list(kits[0].parts)))
