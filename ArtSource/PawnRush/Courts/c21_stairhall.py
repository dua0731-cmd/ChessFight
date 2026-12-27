# R1178: the court at the end of 2-1 the grand stair hall: "대계단 위 접견 홀", the hall over the great stair where the king's
# guests wait to be let in.   python c21_stairhall.py
#
# The gallery behind the stair's gate opens into one more hall of the same house: the stair hall's cream limestone, its
# pointed windows with silver bars between clustered piers, its coffered barrel with a skylight down the crown, its red
# carpet. At its far end stands the door to the upper palace, the king and the queen of the great stair in niches beside it.
import math

import numpy as np

import court_kit as K
import palace_front as P
import upper_gate as U
from court_kit import Frame, Hole, facing

COURT = "C21_StairHall"
MODEL = "PawnRushCourts/%s/%s" % (COURT, COURT)
STONE, GOLD, WALNUT, WEB, PANE, SILVER, WAX = "PR_PalaceStone", "PR_Cor13_HallGold", "PR_WorldWood", "C21_Web", "PRC_SkyPane", "PRC_WindowSilver", "BH_Wax"
STYLE = U.Style(wall=STONE, trim=STONE, plinth=STONE, band=STONE, accent=STONE, roof=U.NAVY, ridge=GOLD, gold=GOLD, wood=WALNUT, iron=GOLD, glass=PANE, dark="PR_Cor_ShadeBrown",
                ceiling=WEB, cloth=U.NAVY, candle=WAX, runner=("PRC_HallCarpet", GOLD), field=STONE)
SIDE = 22.45                                    # the side walls' plane, their piers out to the body's face
BAYS, PIERS = (3.6, 9.2, 14.8, 20.4), (.8, 6.4, 12., 17.6, 23.2)
SPRING, RISE, HALF = U.CORNICE + U.HIGH, 7.6, SIDE + .02
TOP = SPRING + RISE + .6
STATUE_Z = U.FACE + .42
LIGHTS = ((-10.4, 9.3, 12.0, 1.95), (10.4, 9.3, 12.0, 1.95))


def crown_at(x):
    return SPRING + RISE * math.sqrt(max(0., 1 - (x / HALF) ** 2))


def gothic_bay(q, F, c, glass, piers=True):
    """One bay of the stair hall's wall: a pointed arch with a shield on its crown, the light set deep in it."""
    s = STYLE
    outer = Hole(c, 1.95, U.DADO + .1, 4.35, rise=2.35, shape="pointed")
    inner = Hole(c, 1.32, 1.9, 4.25, rise=1.8, shape="pointed")
    q.arch(F, outer, .34, s.trim, n=13, front=.12, reveal=.12, r=.04, course=1.3)
    q.arch(F, outer.grown(.36), .16, s.trim, n=13, front=.2, reveal=0., r=.03, jamb=False)
    # the little columns the arch stands on
    for a in (-1, 1):
        u = c + a * 2.12
        q.cbox(F, u - .26, u + .26, 4.1, 4.46, -.05, .26, s.trim, .05, skip="b")
        q.cbox(F, u - .2, u + .2, 3.94, 4.12, -.05, .2, s.trim, .04, skip="b")
    # a shield for a keystone
    t = [(-.24, .3), (-.24, -.05), (-.14, -.28), (0, -.42), (.14, -.28), (.24, -.05), (.24, .3)]
    v = outer.crown + .24
    pts = [F.at(c + x, v + y, .3) for x, y in t]
    mid = F.at(c, v - .02, .38)
    q.faces(np.array([[mid, pts[i], pts[(i + 1) % 7]] for i in range(7)]), s.trim, out=F.w)
    low = [F.at(c + x, v + y, 0.) for x, y in t]
    q.faces(np.array([[low[i], low[(i + 1) % 7], pts[(i + 1) % 7], pts[i]] for i in range(7)]), s.trim, out=np.array([(t[i][0] + t[(i + 1) % 7][0]) * F.u + (t[i][1] + t[(i + 1) % 7][1]) * F.v for i in range(7)]))
    U.splay(q, F, inner, outer, .0, -.95, s.wall)
    if glass:
        q.arch(F.moved(w=-.95), inner, .1, s.trim, n=11, front=.07, reveal=.2, r=.02, course=1.6)
        U.lights(q, F, inner, -1.12, PANE)
        U.tracery(q, F, inner, -1.05, SILVER)
    else:
        q.arch(F.moved(w=-.95), inner, .1, s.trim, n=11, front=.07, reveal=.2, r=.02, course=1.6)
        U.lights(q, F, inner, -1.12, s.wall)
    q.cbox(F, c - 2.0, c + 2.0, U.DADO - .05, U.DADO + .16, -1.0, .1, s.trim, .03, skip="b")
    q.cbox(F, c - 1.5, c + 1.5, 1.7, 1.93, -1.3, -.86, s.trim, .02, skip="b")


def side_wall(q, up, side):
    s = STYLE
    F = facing("w" if side > 0 else "e", side * SIDE)
    holes = [Hole(z, 1.95, U.DADO + .1, 4.35, rise=2.35, shape="pointed") for z in BAYS]
    up.wall(F, -.5, U.FACE + .1, 0., SPRING, holes, pad=.03)
    for z in BAYS:
        gothic_bay(q, F, z, True)
    for z in PIERS:
        U.pilaster(q, F, z, U.DADO, U.CORNICE, .46, .4, s.trim, None)
        # the corbel stone its rib of the ceiling stands on
        q.cbox(F, z - .42, z + .42, SPRING - .25, SPRING + .5, -.2, .42, s.trim, .05, skip="b")
    D = facing("w" if side > 0 else "e", side * 22.02)
    up.dado(0., U.FACE, F=D)
    path = [(side * SIDE, 0.), (side * SIDE, U.FACE)]
    U.entablature(q, path, U.CORNICE, U.HIGH, s.trim, s.gold, side=-side)


def entry_wall(q, up):
    """The wall one comes in by: the gallery's barrel opens in it between two piers, blind arches beside it."""
    s = STYLE
    F = facing("n", -.4)
    door = Hole(0., 6.52, 0., 7.2, rise=3.42)
    blind = [Hole(x, 1.95, U.DADO + .1, 4.35, rise=2.35, shape="pointed") for x in (-18.6, -12.2, 12.2, 18.6)]
    up.wall(F, -22.7, 22.7, 0., TOP, [door] + blind, pad=.03)
    q.arch(F, door, .56, s.trim, n=21, front=.5, reveal=.12, r=.05, course=1.2, key=.12, key_mat=s.gold)
    q.arch(F, door.grown(-.02), .1, s.gold, n=25, front=.53, reveal=0., r=.015, course=1.6)
    for h in blind:
        gothic_bay(q, F, h.u, False)
    for a in (-1, 1):
        for x in (7.95, 9.3, 15.4, 21.6):
            U.pilaster(q, F, a * x, U.DADO if x > 8 else 0., U.CORNICE, .5 if x < 8 else .46, .5 if x < 8 else .38, s.trim, s.gold if x < 8 else None)
        lo, hi = sorted((a * 8.6, a * 22.6))
        up.dado(lo, hi, F=facing("n", .02))
        # the beam ends on the two tall piers, the arch rises between them
        path = [(22.6, -.4), (7.2, -.4), (7.2, -.6)] if a > 0 else [(-7.2, -.6), (-7.2, -.4), (-22.6, -.4)]
        U.entablature(q, path, U.CORNICE, U.HIGH, s.trim, s.gold, side=1)
        q.panel(facing("down", U.CORNICE), *sorted((a * 7.2, a * 22.5)), -.42, .1, s.trim)
        # an urn on each pier's end of the beam
        q.lathe(a * 7.95, -.12, [(.36, 0), (.36, .1), (.17, .18), (.14, .3), (.36, .58), (.48, .86), (.43, .97), (.26, 1.0), (.3, 1.09), (.09, 1.2), (.1, 1.32), (.02, 1.4)], s.gold, y=SPRING - .02, n=16)
    # a rose over the arch, as over the hall's own doors
    rose_window(q, facing("n", -.4), 0., SPRING + 5.05, 1.45)


def rose_window(q, F, u, v, r):
    """A round window: a moulded stone ring, silver spokes that end in little arches, a gold flower in the middle."""
    s = STYLE
    n = 28 if not q.low else 14
    a = np.arange(n + 1) * 2 * math.pi / n
    c = np.stack([np.cos(a), np.sin(a)], -1)
    def ring(r0, r1, front, back, mat, bevel=.03):
        for i in range(n):
            q._stone(F, np.array([c[i] * r0, c[i + 1] * r0, c[i + 1] * r1, c[i] * r1]) + (u, v), front, back, mat, bevel)
    ring(r, r + .3, .2, 0., s.trim)
    ring(r + .3, r + .42, .12, 0., s.gold, .015)
    ring(r - .1, r + .02, .08, 0., s.trim)
    pane = F.at(u + c[:, 0] * r, v + c[:, 1] * r, .045)
    mid = F.at(u, v, .045)
    q.faces(np.array([[mid, pane[i], pane[i + 1]] for i in range(n)]), PANE, out=F.w)
    k = 8
    for i in range(k):
        t = 2 * math.pi * i / k
        d = np.array([math.cos(t), math.sin(t)])
        q.tube([F.at(u + d[0] * r * .24, v + d[1] * r * .24, .08), F.at(u + d[0] * r * .98, v + d[1] * r * .98, .08)], .035, SILVER, n=5)
        if q.low:
            continue
        # a round-headed light between two spokes
        m = t + math.pi / k
        e, f = np.array([math.cos(m), math.sin(m)]), np.array([-math.sin(m), math.cos(m)])
        w = r * .7 * math.tan(math.pi / k)
        b = np.linspace(-math.pi / 2, math.pi / 2, 7)
        pts = np.array([e * (r * .7 + math.cos(x) * w * .82) + f * math.sin(x) * w for x in b])
        q.tube(F.at(u + pts[:, 0], v + pts[:, 1], np.full(7, .08)), .03, SILVER, n=5)
    b = np.linspace(0, 2 * math.pi, 15 if not q.low else 9)
    q.tube(F.at(u + np.cos(b) * r * .24, v + np.sin(b) * r * .24, np.full(len(b), .08)), .04, SILVER, n=5)
    U.flower(q, K.Frame(F.at(u, v, .09), F.u, F.v, F.w), r * .22, s.gold)


def ends(up, side, lo, hi):
    """The wall beside the teams' doors: a niche with the king (east) or the queen."""
    q, s = up.q, up.s
    F, c = up.F, side * 19.4
    n = Hole(c, 1.42, U.DADO, 5.0)
    up.wall(F, lo, hi, 0., TOP, [n], pad=.05)
    q.arch(F, n, .34, s.trim, n=13, front=.16, reveal=.1, r=.04, course=1.2, key=.12, key_mat=s.gold)
    # a half-round recess with a shell of ribs at its head
    a = np.linspace(0, math.pi, 13 if not q.low else 7)
    r, z0, depth = 1.47, U.FACE + .05, 1.4
    foot = np.stack([c + np.cos(a) * r, np.full(len(a), 0.), z0 + np.sin(a) * depth], -1)
    N = np.stack([-np.cos(a), np.zeros(len(a)), -np.sin(a)], -1)
    q.grid(np.stack([foot + (0, U.DADO, 0), foot + (0, 5.0, 0)]), s.wall, N=np.stack([N, N]))
    rows = []
    for b in np.linspace(0, math.pi / 2, 6):
        rows.append(np.stack([c + np.cos(a) * r * math.cos(b), np.full(len(a), 5.0 + r * math.sin(b)), z0 + np.sin(a) * depth * math.cos(b)], -1))
    q.grid(np.array(rows), s.wall, out=(0, -.3, -1))
    q.mould([(c + r * math.cos(t), z0 + depth * math.sin(t)) for t in a[::-1]], [(0, 0), (.1, .05), (.12, .16), (0, .2)], s.trim, y=4.9, side=1)
    q.panel(facing("up", U.DADO), c - r, c + r, U.FACE + .05, z0 + depth, s.trim)     # from behind the dado's top on
    q.panel(facing("up", U.DADO - .012), c - r, c + r, U.FACE - .1, U.FACE + .12, s.trim)     # (under the joint of the two)
    q.lathe(c, STATUE_Z, [(1.02, 0), (1.02, .1), (.92, .16), (.92, .26), (.86, .3), (0., .3)], s.trim, y=U.DADO, n=20)
    U.pilaster(q, F, side * 17.05, U.DADO, U.CORNICE, .4, .3, s.trim, None)
    U.pilaster(q, F, side * 21.75, U.DADO, U.CORNICE, .4, .3, s.trim, None)


def lunette(q, up):
    """Over the cornice of the far wall: a rose above the crown, a frame for each team's colours."""
    s = STYLE
    F = facing("s", U.FACE)
    rose_window(q, F, 0., SPRING + 5.15, 1.5)
    for a in (-1, 1):
        h = Hole(a * P.GATE, 1.9, SPRING + .35, SPRING + 3.0)
        q.arch(F, h, .3, s.trim, n=11, front=.16, reveal=0., r=.04, course=1.1, key=.1, key_mat=s.gold)
        q.arch(F, h.grown(-.12), .08, s.gold, n=13, front=.1, reveal=0., r=.012, course=1.4)
        q.cbox(F, a * P.GATE - 2.3, a * P.GATE + 2.3, SPRING + .1, SPRING + .36, -.1, .26, s.trim, .04, skip="b")


def sign_post(q):
    """A gilt stand for the mini-game's name board: two slim columns with a ball on each, a rail between."""
    for x in (-2.88, 2.88):
        q.lathe(x, 0., [(.34, 0), (.34, .1), (.26, .16), (.22, .3), (.3, .36), (.3, .42), (.12, .5)], GOLD, y=-3.9, n=16)
        q.lathe(x, 0., [(.1, .48), (.115, 1.6), (.095, 4.3)], STONE, y=-3.9, n=14)
        q.lathe(x, 0., [(.1, 4.26), (.17, 4.32), (.17, 4.4), (.1, 4.46), (.12, 4.6), (.03, 4.68)], GOLD, y=-3.9, n=14)
        q.ball(x, .98, 0., .2, GOLD, n=12)
    q.tube([(-2.8, .32, .0), (2.8, .32, .0)], .05, GOLD, n=8)
    for x in (-1.9, 1.9):
        q.box(x - .025, x + .025, -.95, .3, -.025, .025, GOLD, .008)


def sconces():
    """Wall lights on the piers: (frame, u, v, w)."""
    out = []
    for side in (-1, 1):
        F = facing("w" if side > 0 else "e", side * SIDE)
        out += [(F, z, 4.2, .4) for z in PIERS[1:4]]
        G = facing("n", -.4)
        out += [(G, side * 9.1, 4.2, .38), (G, side * 15.4, 4.2, .38)]
        S = facing("s", U.FACE)
        out += [(S, side * 17.05, 4.2, .3)]
    return out


def build(lod):
    q = K.Kit(lod)
    up = U.Upper(q, STYLE, top=TOP)
    up.build(ends)
    q.part("Lunette")
    lunette(q, up)
    for side, name in ((-1, "W"), (1, "E")):
        q.part("Side" + name)
        side_wall(q, up, side)
    q.part("Entry")
    entry_wall(q, up)
    q.part("Vault")
    U.vault(q, HALF, SPRING, RISE, PIERS, 9, STONE, WEB, GOLD, PANE, SILVER, lit=(4,), z_end=(-.4, U.FACE))
    q.part("Lights")
    for F, u, v, w in sconces():
        U.sconce(q, F, u, v, w, GOLD, WAX)
    for x, y, z, r in LIGHTS:
        U.chandelier(q, x, y, z, r, crown_at(x) - .4, GOLD, "BH_Crystal", WAX)
    q.part("SignPost")
    sign_post(q)
    return q


def layout(parts):
    pieces = []
    for p in parts:
        if p == "SignPost":
            continue
        piece = {"name": p, "model": MODEL, "part": p, "lod": .3, "cull": .01}
        if p in ("Vault", "Entry", "Lights"):          # (a chandelier right under the roof's light lies over the floor like branches)
            piece["still"] = True
        pieces.append(piece)
    for name, x, yaw in (("King", 19.4, -90.), ("Queen", -19.4, 90.)):
        pieces.append({"name": name, "model": "PawnRushCourts/%s/C21_Statues" % COURT, "part": name, "at": [x, U.DADO + .3, STATUE_Z], "yaw": yaw, "lod": .25, "cull": .02})
    lamps = P.gallery_lamps()
    for x, y, z, r in LIGHTS:
        lamps += U.chandelier_flames(x, y, z, r)
    for i, (F, u, v, w) in enumerate(sconces()):
        lamps += U.sconce_flames(F, u, v, w, light=1.0 if i % 2 == 0 else 0.)
    floor = {"pattern": "grid", "slab": [2.2, 2.2], "joint": .012, "bevel": .01, "sink": .012, "stones": ["PR_CalacattaOro"],
             "border": "PR_Travertine", "borderWidth": .5, "grout": "PR_Travertine", "curb": STONE, "pit": STONE, "uv": 1., "curbUv": 1.,
             "carpet": "PawnRushCourts/Materials/PRC_HallCarpet", "carpetEdge": "PawnRushCorridors/Materials/" + GOLD, "carpetHalf": 1.6, "carpetEdgeWidth": .16}
    posts = K.sign_posts(.2, 5.1, 2.88)
    return {"id": COURT, "place": "대계단 위 접견 홀", "indoor": True, "opens": ["Hall gallery end wall", "HallV15_Balcony portal", "Exit terrace (CP 끝)"], "materials": [{"slot": WEB, "file": STONE, "tint": [.935, .908, .868]}], "pieces": pieces, "bodies": posts, "lamps": lamps,
            "banners": [], "pennant": {"at": [12., SPRING + 4.3, 24.1], "width": 2.7, "height": 3.3}, "floor": floor, "signPost": {"model": MODEL, "part": "SignPost"}}


if __name__ == "__main__":
    kits = [build(0), build(1)]
    count = K.save_fbx("%s/%s/%s.fbx" % (K.OUT, COURT, COURT), kits, colours=False)
    print("  ".join("%s %d" % i for i in count.items()))
    K.save_layout(COURT, layout(list(kits[0].parts)))
