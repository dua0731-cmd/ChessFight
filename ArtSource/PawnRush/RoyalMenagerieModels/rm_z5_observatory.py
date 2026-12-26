"""Royal menagerie zone 5, the north: the orangutans' stepped chess table and the golden pavilion on its round plinth,
the bridge out through the north door (R1121 step 6, 12-21, the user asleep: "시트랑 비교해가면서 계속 다듬어 유니티에는 넣지
말고"). Sheet RM_A06 (the chess slab with its gold edge, the golden pavilion, the round marble plinth with a gold ring),
RM_A02 (tier walls), RM_A01 (the candy rail).

    blender -b --factory-startup --python rm_z5_observatory.py -- [stills] [export]

Models, all in the section's frame (not exported - the user's word):
  RM_Z5_Steps     - the orangutans' plate and three steps (8.8 .. 12.1) with chess-board tops (marble and walnut squares,
                    a gold edge on the pit side), and the north tier under the observatory (8.8); covers
                    "RM orangutans' plate", "RM orangutans' step 1..3", "RM north tier (under the observatory)" and tops.
  RM_Z5_Plinth    - the observatory's round base (13.2): pink panels, a mint band, a marble cornice with a gold ring, a
                    marble floor with a gold compass inlay; covers "RM observatory's base", "RM observatory's floor".
  RM_Z5_Pavilion  - six cream columns with gold bases and capitals, the gold ring beam, a ribbed gold dome with knobs, the
                    finial, an X-lattice balustrade between the columns, the brass great telescope on its stand; covers the
                    "RM the golden pavilion (pictures)" pieces.
  RM_Z5_Bridge    - the observatory bridge out to the north door: walnut planks on honey-wood beams, the candy rail on
                    both sides, the door's gold lintel with a crest; covers "RM observatory bridge" and its railings,
                    "RM north door's lintel".
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bmesh, bpy                       # noqa: E402
from mathutils import Matrix, Vector    # noqa: E402
import rm_kit as k                      # noqa: E402
import rm_t0_winch as w                 # noqa: E402
import rm_z1_tigers as z1               # noqa: E402
import rm_rings as rr                   # noqa: E402

STEP_B0 = (-4.0, -12.0, -16.5, -21.0)
STEP_B1 = (-12.0, -16.5, -21.0, -25.5)
STEP_Y = (8.8, 9.9, 11.0, 12.1)
OBS = Vector((-24.6, 90.48, rr.L3))          # Blender (Unity (-24.6, 13.2, 90.48))
OBS_BASE_R, OBS_DECK_R, OBS_TOP = 6.5, 5.0, 22.0
EXIT = Vector((-24.6, 102.5, rr.L3))
BRIDGE_Y0, BRIDGE_HALF, RAIL_H = 95.5, 2.0, 1.2


# ------------------------------------------------------------------ chess steps

def chess_top(col, b0, b1, y, cell=1.12, name="RM chess square"):
    """A chess-board top over a ring sector (sheet A06's slab): marble and walnut squares, a gold edge on the pit side
    and along both ends."""
    parts = []
    lo, hi = (b0, b1) if b0 < b1 else (b1, b0)
    r0, r1 = rr.TIER_R0 - rr.PROUD + .32, rr.TIER_R1 + rr.PROUD
    nr = max(1, int(round((r1 - r0) / cell)))
    for i in range(nr):
        ra, rb = r0 + (r1 - r0) * i / nr, r0 + (r1 - r0) * (i + 1) / nr
        rm = (ra + rb) / 2
        na = max(1, int(round(math.radians(hi - lo) * rm / cell)))
        for j in range(na):
            a0, a1 = lo + (hi - lo) * j / na, lo + (hi - lo) * (j + 1) / na
            slot = "marble" if (i + j) % 2 == 0 else "walnut"
            parts.append(rr.block(name, col, slot, a0, a1, ra, rb, y - .05, y + .025, seg=2.0, bev=.012))
    parts.append(rr.block("RM chess edge", col, "gold", lo, hi, rr.TIER_R0 - rr.PROUD - .02, r0, y - .1, y + .04, bev=.02))
    return parts


def steps(col):
    parts = []
    lo_prev = None
    for k_ in range(4):
        b0, b1, y = STEP_B0[k_], STEP_B1[k_], STEP_Y[k_]
        parts += rr.tier_face(col, b0, b1, 0.0, y, top_slot=None, band=.62, coping=False, ends=(k_ == 0, False))
        parts += chess_top(col, b0, b1, y)
        # the riser between this step and the next one up: pink panels and a gold nosing (sheet A02's stairs)
        if k_ < 3:
            y2 = STEP_Y[k_ + 1]
            b = STEP_B1[k_]
            parts.append(rr.block("RM step riser", col, "panel", b - .02, b + .02, rr.TIER_R0 - rr.PROUD, rr.TIER_R1 + rr.PROUD, y, y2, seg=1.0, bev=.01))
            parts.append(rr.block("RM step nosing", col, "gold", b - .06, b + .02, rr.TIER_R0 - rr.PROUD - .02, rr.TIER_R1 + rr.PROUD, y2 - .06, y2 + .04, seg=1.0, bev=.015))
    # 12-21 (the user, from the tigers' hill: "밖에서 보면 안쪽까지 보임"): the tier's end at bearing 310 stands 4.4 m
    # over the hill (4.4) - closed now, it was left open as if the hill hid it
    parts += rr.tier_face(col, -50.0, STEP_B1[3], 0.0, rr.L2, band=.62, ends=(True, True))
    # the step 3 -> the north tier: the tier's top is 8.8, step 3's 12.1: its end face down to the tier
    b = STEP_B1[3]
    parts.append(rr.block("RM step riser", col, "panel", b - .02, b + .02, rr.TIER_R0 - rr.PROUD, rr.TIER_R1 + rr.PROUD, rr.L2, STEP_Y[3], seg=1.0, bev=.01))
    return parts


# ------------------------------------------------------------------ the plinth

def _cyl(name, col, slot, c, r0, r1, z0, z1_, seg=64, bev=.02):
    """A ring (r0 > 0) or a disc (r0 == 0) from z0 to z1_ round c."""
    if r0 <= 0:
        prof = [(0, z0), (r1, z0), (r1, z1_), (0, z1_)]
    else:
        prof = [(r0, z0), (r1, z0), (r1, z1_), (r0, z1_), (r0, z0)]
    ob = w._obj(name, k.lathe(prof, seg), col, (slot,), c, bev)
    return ob


def plinth(col):
    parts = []
    c = Vector((OBS.x, OBS.y, 0))
    R = OBS_BASE_R + rr.PROUD
    parts.append(_cyl("RM plinth foot", col, "marble", c, 0, R + .12, 0, .4, bev=.03))
    # pink panels round the drum with a mint band. 12-21 (the user, a picture of the drum: "첫 번째 사진 틈을 좁혀"): the
    # panels stood 5 cm apart with the hollow drum showing through the gaps (thin bright lines) - now 7 mm apart, their
    # bevels making the joints, on a stone core
    n = 28
    band = rr.L3 * .62
    gap = .0005                                            # radians off each end: 3.3 mm at the drum's face
    parts.append(_cyl("RM plinth core", col, "stone", c, 0, R - .04, .38, rr.L3 - .5))
    for z0, z1_ in ((.4, band - .18), (band + .18, rr.L3 - .55)):
        for i in range(n):
            a0, a1 = 2 * math.pi * i / n + gap, 2 * math.pi * (i + 1) / n - gap
            bm = bmesh.new()
            ring = []
            for t in range(4):
                a = a0 + (a1 - a0) * t / 3
                ring.append([bm.verts.new(c + Vector((math.sin(a) * rr_, math.cos(a) * rr_, z))) for rr_, z in
                             ((R - .03, z0), (R + .04, z0), (R + .04, z1_), (R - .03, z1_))])
            for t in range(3):
                for j in range(4):
                    bm.faces.new((ring[t][j], ring[t][(j + 1) % 4], ring[t + 1][(j + 1) % 4], ring[t + 1][j]))
            bm.faces.new(list(reversed(ring[0])))
            bm.faces.new(ring[-1])
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            parts.append(w._obj("RM plinth panel", bm, col, ("panel",), (0, 0, 0), .02))
    parts.append(_cyl("RM plinth band", col, "mint", c, 0, R + .07, band - .18, band + .18, bev=.02))
    parts.append(_cyl("RM plinth cornice", col, "marble", c, 0, R + .16, rr.L3 - .55, rr.L3 - .08, bev=.04))
    parts.append(rr.hring("RM plinth gold ring", col, "gold", R + .17, .06, c + Vector((0, 0, rr.L3 - .32)), 96, 10))
    # the floor: marble with a gold compass (a ring and eight points)
    parts.append(_cyl("RM plinth floor", col, "marble", Vector((OBS.x, OBS.y, 0)), 0, R + .16, rr.L3 - .08, rr.L3 + .025, bev=.02))
    parts.append(rr.hring("RM compass ring", col, "gold", 2.6, .035, Vector((OBS.x, OBS.y, rr.L3 + .02)), 96, 8))
    parts[-1].scale = (1, 1, .4)
    for i in range(8):
        a = 2 * math.pi * i / 8
        ln = 2.2 if i % 2 == 0 else 1.3
        d = Vector((math.sin(a), math.cos(a), 0))
        s = Vector((-d.y, d.x, 0))
        bm = bmesh.new()
        p = [bm.verts.new(OBS + Vector((0, 0, .028)) + v) for v in (s * .18, d * ln, -s * .18)]
        bm.faces.new(p)
        bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=.012)
        parts.append(w._obj("RM compass point", bm, col, ("gold" if i % 2 == 0 else "walnut",), (0, 0, 0), .0))
    return parts


# ------------------------------------------------------------------ the pavilion

def pillar_spots():
    out = []
    for i in range(8):
        a = i * 45 + 22.5
        d = ((a + 180) % 360) - 180
        if abs(d) < 30:
            continue
        ar = math.radians(a)
        out.append(OBS + Vector((math.sin(ar), math.cos(ar), 0)) * (OBS_DECK_R - .3))
    return out


def column(col, foot, top_z):
    """A cream column with a gold base and capital (sheet A06's pavilion), its shaft gently swelling."""
    parts = []
    h = top_z - foot.z
    base = [(0, 0), (.36, 0), (.36, .12), (.3, .18), (.32, .24), (.24, .32), (0, .32)]
    parts.append(w._obj("RM column base", k.lathe(base, 24), col, ("gold",), foot, .0))
    prof = [(0, .3)] + [(.2 + .025 * math.sin(math.pi * t / 10), .3 + (h - .95) * t / 10) for t in range(11)] + [(0, h - .65)]
    parts.append(w._obj("RM column shaft", k.lathe(prof, 24, smooth=True), col, ("marble",), foot, .0))
    cap = [(0, 0), (.24, 0), (.26, .06), (.22, .1), (.3, .22), (.4, .32), (.42, .38), (.42, .5), (0, .5)]
    parts.append(w._obj("RM column capital", k.lathe(cap, 24), col, ("gold",), foot + Vector((0, 0, h - .66)), .0))
    for z in (.55, h - .85):
        parts.append(rr.hring("RM column ring", col, "gold", .215, .03, foot + Vector((0, 0, z)), 32, 6))
    return parts


def dome(col):
    """The gold dome as sheet A06's pavilion roof: a thick rounded rim band with knobs, a squat smooth hemisphere in
    satin gold (`gilt`, one even sheen), twelve thick round ribs meeting a broad stepped collar plate, knobs between
    the ribs low on the dome, the finial ball on a short neck."""
    parts = []
    c0 = Vector((OBS.x, OBS.y, 0))
    z0 = 19.9
    R = OBS_DECK_R + .3
    H = R * .72
    zb = z0 + .6                                   # the dome springs from the rim band's top
    # the rim band: a fat rounded ring (sheet: a thick lip all round), a thinner bead under it
    band = [(R - .1, z0), (R + .28, z0), (R + .46, z0 + .07), (R + .56, z0 + .22), (R + .58, z0 + .32), (R + .54, z0 + .45),
            (R + .4, z0 + .56), (R + .16, z0 + .62), (R - .1, z0 + .62)]
    parts.append(w._obj("RM dome rim", k.lathe(band, 96, smooth=True), col, ("gilt",), c0, .0))
    parts.append(rr.hring("RM dome bead", col, "gilt", R + .3, .06, c0 + Vector((0, 0, z0 - .03)), 96, 10))
    # the shell: a squat hemisphere, fine enough to stay smooth
    prof = [(0, zb)]
    for t in range(33):
        a = math.pi / 2 * t / 32
        prof.append((R * math.cos(a), zb + H * math.sin(a)))
    prof[-1] = (0, prof[-1][1])
    parts.append(w._obj("RM dome", k.lathe(prof, 96, smooth=True), col, ("gilt",), c0, .0))

    def on_shell(u, a, lift=0.0):
        """A point on the shell at height fraction u (0 rim .. 1 top), bearing a."""
        ang = math.asin(min(1.0, u))
        r = R * math.cos(ang) + lift * math.cos(ang)
        z = zb + H * math.sin(ang) + lift * math.sin(ang) * H / R
        return c0 + Vector((math.sin(a) * r, math.cos(a) * r, z))
    top_u = .97                                    # the ribs end at the collar plate
    for i in range(12):
        a = 2 * math.pi * i / 12
        pts = [on_shell(top_u * t / 24, a, .06) for t in range(25)]
        parts.append(z1._tube("RM dome rib", col, "gilt", pts, .09, 10))
        parts.append(w._ball("RM dome rib foot", col, "gilt", on_shell(.07, a, .14), .19, 16))
        mid = a + math.pi / 12
        parts.append(w._ball("RM dome knob", col, "gilt", on_shell(.07, mid, .1), .19, 16))
    # the collar plate at the top: two broad steps, a neck, the ball
    ztop = zb + H * math.sin(math.asin(top_u)) - .05
    rt = R * math.cos(math.asin(top_u)) + .14
    collar = [(0, 0), (rt - .05, 0), (rt + .06, .08), (rt + .12, .24), (rt + .08, .42), (rt - .04, .5), (rt * .7, .54),
              (rt * .62, .62), (.36, .68), (.28, .74), (.36, .8), (0, .82)]
    parts.append(w._obj("RM dome collar", k.lathe(collar, 64, smooth=True), col, ("gilt",), Vector((OBS.x, OBS.y, ztop)), .0))
    parts.append(w._ball("RM finial ball", col, "gilt", Vector((OBS.x, OBS.y, ztop + .8 + .78)), .82, 32))
    parts.append(w._ball("RM finial tip", col, "gilt", Vector((OBS.x, OBS.y, ztop + .8 + 1.64)), .08, 12))
    return parts


def balustrade(col, a, b, h=1.0):
    """The X-lattice balustrade between two columns (sheet A06): a marble top rail and foot, gold X lattice."""
    parts = []
    d = (b - a)
    L = d.length
    d.normalize()
    a2, b2 = a + d * .4, b - d * .4
    for z, t in ((.08, .16), (h, .14)):
        parts.append(w._beam("RM balustrade rail", col, "marble", a2 + Vector((0, 0, z)), b2 + Vector((0, 0, z)), t, .03))
    n = max(1, int(round((L - .8) / .9)))
    for i in range(n):
        p0 = a2.lerp(b2, i / n)
        p1 = a2.lerp(b2, (i + 1) / n)
        for u, v in ((p0, p1), (p1, p0)):
            parts.append(w._rod("RM balustrade lattice", col, "gold", u + Vector((0, 0, .16)), v + Vector((0, 0, h - .07)), .03, 8))
        parts.append(w._rod("RM balustrade post", col, "gold", p1 + Vector((0, 0, .16)), p1 + Vector((0, 0, h - .07)), .035, 8))
    return parts


def telescope(col):
    """The great telescope (brass tube with bands, an eyepiece, a lens cap rim) on a walnut tripod with a gold yoke."""
    parts = []
    lo = Vector((OBS.x + 1.5, OBS.y - 1.5, rr.L3 + 1.2))
    hi = Vector((OBS.x - .5, OBS.y + .8, rr.L3 + 5.5))
    d = (hi - lo).normalized()
    prof = [(0, 0), (.22, 0), (.25, .06)]
    L = (hi - lo).length
    for t in range(1, 9):
        prof.append((.25 + .12 * t / 8, L * t / 8))
    prof += [(.44, L), (.44, L + .12), (0, L + .12)]
    bm = k.lathe(prof, 24, smooth=True)
    ob = k.new_object("RM telescope tube", bm, col, ("gold",))
    ob.matrix_world = Matrix.Translation(lo) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4()
    parts.append(ob)
    for t in (.12, .45, .8):
        ring = rr.hring("RM telescope band", col, "walnut", .27 + .12 * t + .03, .045, Vector((0, 0, 0)), 32, 8)
        ring.matrix_world = Matrix.Translation(lo + d * L * t) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4()
        parts.append(ring)
    # the eyepiece end (12-21, the user: "망원경? 연결부 부분이 자연스럽지 않아 모델링 좀 더 다듬고 자연스럽게 해"): a rounded
    # end cap on the tube, a focuser collar, the eyepiece in it with a soft eyecup
    def along(t, r):
        """A lathe profile turned onto the tube's axis at t metres from lo."""
        return Matrix.Translation(lo + d * t) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4()
    for nm, prof_, t0 in (("RM telescope end cap", [(0, -.1), (.16, -.1), (.22, -.07), (.25, -.02), (.255, .02), (0, .02)], 0.0),
                          ("RM telescope focuser", [(0, -.26), (.11, -.26), (.13, -.24), (.13, -.12), (.15, -.1), (0, -.1)], 0.0),
                          ("RM telescope eyepiece", [(0, -.52), (.085, -.52), (.1, -.5), (.1, -.46), (.075, -.44), (.075, -.26), (0, -.26)], 0.0)):
        ob = k.new_object(nm, k.lathe(prof_, 20, smooth=True), col, ("gold",))
        ob.matrix_world = along(t0, 0)
        parts.append(ob)
    # the mount (rebuilt 12-21, everything touching): a cradle ring clamped round the tube at its balance point, two
    # trunnion pins out of it level across the tube, a U fork holding the pins, the fork on a turned brass pillar, the
    # pillar held by three walnut legs whose tops sit in a gold collar on it, their feet in gold shoes on the floor
    mid = lo + d * L * .42
    r_mid = .25 + .12 * .42
    ax = d.cross(Vector((0, 0, 1))).normalized()
    cr = r_mid + .07
    ring = rr.hring("RM telescope cradle", col, "gold", cr, .06, Vector((0, 0, 0)), 40, 10)
    ring.matrix_world = Matrix.Translation(mid) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4()
    parts.append(ring)
    for e_ in (-1, 1):
        parts.append(w._rod("RM telescope trunnion", col, "gold", mid + ax * e_ * (cr - .02), mid + ax * e_ * (cr + .26), .07, 16))
        parts.append(w._ball("RM telescope trunnion cap", col, "gold", mid + ax * e_ * (cr + .27), .09, 14))
    fork_w = cr + .16
    fork_low = mid.z - .9
    hub = Vector((mid.x, mid.y, fork_low))
    for e_ in (-1, 1):
        top = mid + ax * e_ * fork_w
        bot = hub + ax * e_ * fork_w
        parts.append(z1._tube("RM telescope fork arm", col, "gold",
                              [bot + Vector((0, 0, -.06)), bot + Vector((0, 0, .3)), top - Vector((0, 0, .25)), top + Vector((0, 0, .08))], .065, 12))
        parts.append(w._rod("RM telescope fork boss", col, "gold", top - ax * e_ * .08, top + ax * e_ * .08, .1, 16))
    parts.append(z1._tube("RM telescope fork bridge", col, "gold",
                          [hub - ax * (fork_w + .02), hub - ax * fork_w * .5 + Vector((0, 0, -.12)), hub + Vector((0, 0, -.16)),
                           hub + ax * fork_w * .5 + Vector((0, 0, -.12)), hub + ax * (fork_w + .02)], .075, 12))
    floor_z = rr.L3 + .03
    collar_z = floor_z + 1.05
    pillar = [(0, collar_z - .35 - floor_z), (.07, collar_z - .35 - floor_z), (.1, collar_z - .25 - floor_z),   # a drop below the collar
              (.1, collar_z - floor_z), (.09, collar_z + .3 - floor_z), (.085, fork_low - .55 - floor_z),
              (.11, fork_low - .5 - floor_z), (.11, fork_low - .42 - floor_z), (.075, fork_low - .38 - floor_z),
              (.075, fork_low - .3 - floor_z), (.16, fork_low - .26 - floor_z), (.16, fork_low - .17 - floor_z),
              (0, fork_low - .17 - floor_z)]          # a cup at the top the fork's bridge sits in
    parts.append(w._obj("RM telescope pillar", k.lathe(pillar, 24, smooth=True), col, ("gold",), Vector((mid.x, mid.y, floor_z)), .0))
    parts.append(w._obj("RM telescope collar", k.lathe([(0, -.14), (.17, -.14), (.2, -.1), (.2, .1), (.17, .14), (0, .14)], 24, smooth=True),
                        col, ("gold",), Vector((mid.x, mid.y, collar_z)), .0))
    for i in range(3):
        a = 2 * math.pi * i / 3 + .4
        out = Vector((math.cos(a), math.sin(a), 0))
        f = Vector((mid.x, mid.y, floor_z)) + out * 1.15
        t0 = Vector((mid.x, mid.y, collar_z)) + out * .13
        knee = t0 + out * .5 + Vector((0, 0, -.5))
        parts.append(z1._tube("RM telescope leg", col, "walnut", [t0 + Vector((0, 0, .05)), t0 + out * .08 - Vector((0, 0, .05)), knee, f + Vector((0, 0, .1))],
                              .055, 10, taper=lambda t: 1 - .25 * t))
        parts.append(w._obj("RM telescope shoe", k.lathe([(0, 0), (.09, 0), (.1, .03), (.075, .09), (.06, .14), (0, .14)], 16, smooth=True),
                            col, ("gold",), f, .0))
    return parts


def pavilion(col):
    parts = []
    spots = pillar_spots()
    for p in spots:
        parts += column(col, p + Vector((0, 0, .025)), 19.5)
    # the ring beam: a gold band with a marble frieze
    parts.append(_cyl("RM ring beam", col, "gold", Vector((OBS.x, OBS.y, 0)), OBS_DECK_R - .65, OBS_DECK_R + .2, 19.5, 19.9, bev=.03))
    parts.append(_cyl("RM ring frieze", col, "marble", Vector((OBS.x, OBS.y, 0)), OBS_DECK_R - .6, OBS_DECK_R + .12, 19.1, 19.5, bev=.02))
    parts += dome(col)
    # balustrades between neighbouring columns (none across the open north)
    ordered = sorted(spots, key=lambda p: math.atan2(p.x - OBS.x, p.y - OBS.y) % (2 * math.pi))
    for a, b in zip(ordered, ordered[1:]):
        parts += balustrade(col, a + Vector((0, 0, .025)), b + Vector((0, 0, .025)))
    for a, b in zip(ordered + ordered[:1], ordered[1:] + ordered[:2]):
        # a round gold arch from capital to capital under the ring beam (also over the open north)
        d = (b - a)
        L = d.length
        pts = [a.lerp(b, t / 16) for t in range(17)]
        pts = [Vector((p.x, p.y, 17.4 + 1.35 * math.sqrt(max(0, 1 - (2 * t / 16 - 1) ** 2)))) for t, p in enumerate(pts)]
        if L < 7.5:
            parts.append(z1._tube("RM pavilion arch", col, "gilt", pts, .14, 10))
    parts += telescope(col)
    return parts


# ------------------------------------------------------------------ the bridge out

def bridge(col):
    parts = []
    x0, x1 = EXIT.x - BRIDGE_HALF, EXIT.x + BRIDGE_HALF
    y0, y1 = BRIDGE_Y0, EXIT.y + .2
    top = rr.L3 + .025
    n = int((y1 - y0) / .3)
    for i in range(n):
        yy = y0 + (y1 - y0) * (i + .5) / n
        parts.append(w._board("RM bridge plank", col, "walnut", Vector((x0 - .02, yy, top - .045)), Vector((x1 + .02, yy, top - .045)),
                              (y1 - y0) / n - .02, .09, Vector((0, 0, 1)), .02))
    for x in (x0 + .1, x1 - .1):
        parts.append(w._beam("RM bridge beam", col, "wood", Vector((x, y0, rr.L3 - .3)), Vector((x, y1, rr.L3 - .3)), .22, .03))
    # candy rails over the graybox railings
    for x in (x0 - .075, x1 + .075):
        a, b = Vector((x, BRIDGE_Y0 + .8, rr.L3)), Vector((x, y1, rr.L3))
        for z in (.25, 1.15):
            parts.append(w._beam("RM bridge rail", col, "marble", a + Vector((0, 0, z)), b + Vector((0, 0, z)), .12, .03))
        cnt = int((b - a).length / .27)
        for i in range(cnt):
            p = a.lerp(b, (i + .5) / cnt)
            parts.append(w._rod("RM bridge baluster", col, "marble", p + Vector((0, 0, .25)), p + Vector((0, 0, 1.15)), .038, 8))
        for t in (0, .5, 1):
            parts += z1.candy_post(col, a.lerp(b, t) + Vector((0, 0, .02)), 1.38, r=.1, base_r=.16, ball_r=.105, name="RM bridge post")
    # the door's lintel: a gold beam with a scroll crest and a ball
    c = EXIT + Vector((0, 0, 4.2))
    parts.append(w._box("RM lintel", col, "gold", (4.8, .5, .4), c, None, .05))
    parts.append(w._box("RM lintel moulding", col, "marble", (5.0, .56, .12), c - Vector((0, 0, .26)), None, .03))
    for s in (-1, 1):
        pts = [c + Vector((s * (.15 + .9 * t), 0, .2 + .55 * math.sin(math.pi * t) * (1 - .5 * t))) for t in (i / 12 for i in range(13))]
        parts.append(z1._tube("RM lintel scroll", col, "gold", pts, .05, 8))
        parts.append(w._ball("RM lintel knob", col, "gold", c + Vector((s * 2.3, 0, .32)), .14, 14))
    parts.append(w._ball("RM lintel crest", col, "gold", c + Vector((0, 0, .72)), .22, 18))
    return parts


# ------------------------------------------------------------------ build, stills, export

KEYS = ("steps", "plinth", "pavilion", "bridge")
MODELS = (("steps", "RM_Z5_Steps"), ("plinth", "RM_Z5_Plinth"), ("pavilion", "RM_Z5_Pavilion"), ("bridge", "RM_Z5_Bridge"))


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cols = {}
    for key in KEYS:
        cols[key] = bpy.data.collections.new("RM z5 " + key)
        bpy.context.scene.collection.children.link(cols[key])
    steps(cols["steps"])
    plinth(cols["plinth"])
    pavilion(cols["pavilion"])
    bridge(cols["bridge"])
    bpy.context.view_layer.update()
    for key, c in cols.items():
        k.join([o for o in c.all_objects if o.type == "MESH"], "RM z5 " + key)
    for key, c in cols.items():
        print("RM_Z5 tris", key, k.tris(c.all_objects), "objects", len(c.all_objects))
    return cols


def stills(cols):
    k.preview_materials()
    out = os.path.join(HERE, "stills", "z5")
    os.makedirs(out, exist_ok=True)
    a06, a02, a01 = (k.sheet(s) for s in ("A06", "A02", "A01"))
    jobs = (
        ("chess_steps", a06, (20, 430, 330, 620), ("steps",), rr.P(-14, 44, 10.5), rr.P(-8, 26, 16.5)),
        ("pavilion", a06, (330, 300, 620, 640), ("plinth", "pavilion", "steps"), OBS + Vector((0, 0, 4)), OBS + Vector((14, -22, 6))),
        ("plinth", a06, (620, 470, 860, 640), ("plinth", "steps"), OBS - Vector((0, 0, 4)), OBS + Vector((10, -16, 1))),
        ("dome", a06, (330, 300, 620, 470), ("pavilion",), OBS + Vector((0, 0, 8.4)), OBS + Vector((7, -10.5, 10.5))),
        ("dome_close", a06, (330, 300, 620, 470), ("pavilion",), OBS + Vector((0, 0, 9.4)), OBS + Vector((3.2, -6.2, 10.4))),
        ("telescope", a06, (330, 300, 620, 640), ("pavilion", "plinth"), OBS + Vector((0, 0, 3)), OBS + Vector((-3.5, -6.5, 3.2))),
        ("bridge_out", a01, (1185, 600, 1505, 765), ("bridge", "plinth", "pavilion"), EXIT + Vector((0, -3, 1)), EXIT + Vector((5, -10, 4))),
    )
    for name, sheet, box, shown, target, frm in jobs:
        sc, cam = k.still_setup(900, 760, lens=40)
        k.neutral_light(sc)
        for c in bpy.data.collections:
            c.hide_render = not any(c.name == "RM z5 " + s for s in shown)
        cam.location = Vector(frm)
        cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()
        ref = k.crop(sheet, box, os.path.join(out, "_ref_%s.png" % name))
        tmp = os.path.join(out, "_tmp.png")
        sc.render.filepath = tmp
        bpy.ops.render.render(write_still=True)
        k.compare(ref, tmp, os.path.join(out, "%s_compare.png" % name))
        os.remove(tmp)
    for c in bpy.data.collections:
        c.hide_render = False
    print("STILLS", out)


def export(cols):
    for key, model in MODELS:
        print("RM_EXPORT", k.export(cols[key].name, model, "Z5", None, lod=False))


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    cols = build()
    if "stills" in args:
        stills(cols)
    if "export" in args:
        export(cols)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rm_z5_observatory.blend"))
