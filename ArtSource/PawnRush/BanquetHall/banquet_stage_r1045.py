"""R1045 the grand banquet hall's stage (the user 12-09, of a picture of the stage: "커튼은 이제 의미 없으니 없애주고,
바이올린은 위에 있고 팀파니는 왜 아래 있는지 모르겠어. 그리고 왈츠에서 내릴 때도 떨어지는게 아니라 단상 높이를 높여서
걸어나가는걸로 해줘").

Before and after, each a side section through the stage, the orchestra pit and the dessert buffet looking west from the
dance floor (z to the right = north, y up), and the new stage from above. The numbers are GrandBanquetHallBuilder's
(R1027 for the left, R1045 for the right and the plan) - once built, the C# constants are the reference.

    python3 banquet_stage_r1045.py out.svg
"""
import math
import sys

# ---------------------------------------------------------------- the hall (GrandBanquetHallBuilder, BanquetWaltz)
STAGE_Y, DAIS_Y, STAGE_X1, HALL_X0 = 7.4, 10.4, -20.0, -32.0
STAGE_Z0, STAGE_Z1 = 29.05, 49.05
BUFFET_Z0, BUFFET_Z1, BUFFET_Y, BUFFET_X1 = 3.0, 17.0, 7.4, -23.5
FOUNTAIN, BOWL_R, BOWL_TOP = (-27.7, 9.2), 4.2, 7.9
TIER_R, TIER_TOP = (3.3, 2.3, 1.3), (10.733, 13.567, 16.4)
QUEEN_X, ALIGHT_Z, STOP2_Z, SHOULDER_R, HEM_R = -17.37, 47.508, 30.73, 1.827, 2.466
# the violinists' figurines as drawn (bh_musicians: x 2.9 m deep, z 2.44 m wide) round the places they stood until R1045,
# and where R1045 moves them (GrandBanquetHallBuilder.Violinists: out of the relief's stairs and walk)
VIOLINISTS_DRAWN = [(-30.45, -27.55, 31.83, 34.27), (-30.45, -27.55, 36.83, 39.27), (-28.45, -25.55, 41.83, 44.27),
                    (-30.45, -27.55, 44.83, 47.27)]
VIOLINIST_AT = [(-28.0, 31.0), (-30.4, 38.6), (-24.2, 41.6), (-24.2, 46.4)]
VIOLINISTS = [(x - 1.45, x + 1.45, z - 1.22, z + 1.22) for x, z in VIOLINIST_AT]
EASY_RUN, LOFT_Y = 4.3315, 20.0

# R1027 (what stands now)
OLD = dict(drum_nz=26.95, drum_nr=1.6, drum_ny=4.4, drum_sz=20.67, drum_sr=2.0, drum_sy=5.4, land=(-27.1, 15.3),
           n_clear=1.4, s_clear=1.2, timpanist_z=24.01, podium_h=1.6, rail_y=18.0)

# R1045
DRUM_RIM = .14
ROSTRUM_W = 2.6
ROSTRUM_X0 = STAGE_X1 - ROSTRUM_W
DRUM_NR, DRUM_SR = 1.6, 2.0
DRUM_NY, DRUM_SY = DAIS_Y, DAIS_Y + 1.0
DRUM_NX = STAGE_X1 - .2 - DRUM_NR - DRUM_RIM
DRUM_SX = STAGE_X1 - .2 - DRUM_SR - DRUM_RIM
DRUM_SZ = STAGE_Z0 + 2.35
DRUM_GAP = .9
DRUM_NZ = DRUM_SZ + DRUM_SR + DRUM_RIM + DRUM_GAP + DRUM_NR + DRUM_RIM
ROSTRUM_Z0 = DRUM_NZ + DRUM_NR + DRUM_RIM + .03
END_RAIL_X = -20.8
LAND = (-27.1, 15.3)
N_CLEAR, S_CLEAR = 1.4, 1.2
TIMPANIST = (-24.9, 34.6)
PODIUM_W, PODIUM_H = 2.0, 1.6
ARM_REACH, MALLET, SHOULDER_Y, SHOULDER_X = 3.12, .17, 3.85, .8
LANDING_Z = STAGE_Z1 + 1.3
STAIR_FOOT_Z = LANDING_Z - 1.3 - (DAIS_Y - STAGE_Y) * EASY_RUN
BACK_TOP_Z = LANDING_Z - 1.3 - (LOFT_Y - DAIS_Y) * EASY_RUN
G = 9.81


def strike(north):
    """GrandBanquetHallBuilder.StrikePoint: the mallet head ArmReach from the shoulder, down on the drum's head."""
    sx, sz = TIMPANIST[0], TIMPANIST[1] + (SHOULDER_X if north else -SHOULDER_X)
    sy = STAGE_Y + PODIUM_H + SHOULDER_Y
    hy = (DRUM_NY if north else DRUM_SY) + MALLET
    dx, dz = (DRUM_NX if north else DRUM_SX) - sx, (DRUM_NZ if north else DRUM_SZ) - sz
    d = math.hypot(dx, dz)
    across = math.sqrt(max(0.0, ARM_REACH ** 2 - (sy - hy) ** 2))
    return sx + dx / d * across, hy, sz + dz / d * across, d - across


def arc_points(a, b, clear, n=40):
    """LaunchPad.ArcVelocity: from a to b (x, y, z), peaking `clear` over the higher end."""
    rise = b[1] - a[1]
    apex = max(rise, 0.0) + clear
    up = math.sqrt(2 * G * apex)
    t_all = math.sqrt(2 * apex / G) + math.sqrt(2 * (apex - rise) / G)
    pts = []
    for i in range(n + 1):
        t = t_all * i / n
        k = t / t_all
        pts.append((a[0] + (b[0] - a[0]) * k, a[1] + up * t - .5 * G * t * t, a[2] + (b[2] - a[2]) * k))
    return pts, t_all


def report():
    print(f"rostrum x {ROSTRUM_X0:.2f}..{STAGE_X1:.2f}  top {DAIS_Y}  z {ROSTRUM_Z0:.2f}..{STAGE_Z1:.2f} ({STAGE_Z1 - ROSTRUM_Z0:.2f} m)")
    print(f"north drum ({DRUM_NX:.2f}, {DRUM_NZ:.2f}) r {DRUM_NR} head {DRUM_NY}; south drum ({DRUM_SX:.2f}, {DRUM_SZ:.2f}) r {DRUM_SR} head {DRUM_SY}")
    for x in (ROSTRUM_X0, DRUM_NX, -21.08, END_RAIL_X, -20.6):
        dx = x - DRUM_NX
        edge = DRUM_NZ + math.sqrt(max(0.0, (DRUM_NR + DRUM_RIM) ** 2 - dx * dx))
        print(f"  rostrum end at x {x:.2f}: gap to the north drum's collider {ROSTRUM_Z0 - edge:+.2f} m")
    for north in (True, False):
        x, y, z, off = strike(north)
        print(f"{'north' if north else 'south'} mallet lands ({x:.2f}, {y:.2f}, {z:.2f}), {off:.2f} m from the head's middle")
    sy = STAGE_Y + PODIUM_H + SHOULDER_Y
    print(f"timpanist ({TIMPANIST[0]}, {TIMPANIST[1]}) podium {PODIUM_W} x {PODIUM_H} on the stage, shoulders {sy:.2f}")
    ns, tn = arc_points((DRUM_NX, DRUM_NY, DRUM_NZ), (DRUM_SX, DRUM_SY, DRUM_SZ), N_CLEAR)
    sb, ts = arc_points((DRUM_SX, DRUM_SY, DRUM_SZ), (LAND[0], BUFFET_Y, LAND[1]), S_CLEAR)
    print(f"north -> south: {tn:.2f} s (the south drum strikes 1.6 s after); south -> buffet {math.hypot(LAND[0] - DRUM_SX, LAND[1] - DRUM_SZ):.1f} m in {ts:.2f} s")
    lip = min(p[1] for p in sb if p[2] >= BUFFET_Z1)
    over = [p for p in sb if p[2] <= BUFFET_Z1][0]
    print(f"  over the buffet's north edge (z {BUFFET_Z1}): the arc at {over[1]:.2f} ({over[1] - BUFFET_Y:.2f} over it; a pawn's feet)")
    print(f"queen's second stop z {STOP2_Z}: shoulder edge x {QUEEN_X - SHOULDER_R:.2f}, the south drum's rim x {DRUM_SX + DRUM_SR + DRUM_RIM:.2f},"
          f" its head {DRUM_SY - DAIS_Y:.1f} m over the shoulders")
    print(f"relief: landing z {LANDING_Z - 1.3:.2f}..{LANDING_Z + 1.3:.2f} at {DAIS_Y}; stage stair foot z {STAIR_FOOT_Z:.2f};"
          f" back stair top z {BACK_TOP_Z:.2f} (then level to the loft's face)")


# ---------------------------------------------------------------- drawing
S = 14.0
Z0, Z1, YTOP, YBOT = 1.0, 53.0, 21.0, -1.0
PW, PH = (Z1 - Z0) * S, (YTOP - YBOT) * S
out = []
add = out.append

INK, WOOD, WOOD2, GOLD, RED, GREEN, GREY = "#2b2b2b", "#6b4a33", "#8a6446", "#c9a227", "#c0392b", "#2e9e5b", "#9aa0a6"


class Panel:
    def __init__(self, ox, oy):
        self.ox, self.oy = ox, oy

    def X(self, z):
        return self.ox + (z - Z0) * S

    def Y(self, y):
        return self.oy + (YTOP - y) * S

    def rect(self, z0, y0, z1, y1, fill, stroke="none", extra=""):
        add(f'<rect x="{self.X(z0):.1f}" y="{self.Y(y1):.1f}" width="{(z1 - z0) * S:.1f}" height="{(y1 - y0) * S:.1f}" '
            f'fill="{fill}" stroke="{stroke}" {extra}/>')

    def text(self, z, y, s, size=13, fill=INK, anchor="start", weight="normal"):
        add(f'<text x="{self.X(z):.1f}" y="{self.Y(y):.1f}" font-size="{size}" fill="{fill}" text-anchor="{anchor}" '
            f'font-weight="{weight}">{s}</text>')

    def poly(self, pts, color, width=3, dashed=False, arrow=True):
        d = " ".join(f"{self.X(z):.1f},{self.Y(y):.1f}" for z, y in pts)
        dash = ' stroke-dasharray="7 5"' if dashed else ""
        head = ' marker-end="url(#head)"' if arrow else ""
        add(f'<polyline points="{d}" fill="none" stroke="{color}" stroke-width="{width}"{dash}{head}/>')

    def pawn(self, z, y, fill="#f4f1ea"):
        add(f'<circle cx="{self.X(z):.1f}" cy="{self.Y(y + .95):.1f}" r="{.32 * S:.1f}" fill="{fill}" stroke="{INK}" stroke-width="1.2"/>')
        add(f'<path d="M{self.X(z - .4):.1f},{self.Y(y):.1f} L{self.X(z - .22):.1f},{self.Y(y + .7):.1f} '
            f'L{self.X(z + .22):.1f},{self.Y(y + .7):.1f} L{self.X(z + .4):.1f},{self.Y(y):.1f} Z" fill="{fill}" stroke="{INK}" stroke-width="1.2"/>')

    def queen(self, z, faded=False):
        o = ' opacity=".45"' if faded else ""
        # gown (hem 2.47 at the floor, 2.28 at 7.3 m), bodice, shoulders level with DAIS_Y, head
        pts = [(z - HEM_R, 0), (z - 2.28, 7.3), (z - 1.2, 8.6), (z - SHOULDER_R, DAIS_Y), (z + SHOULDER_R, DAIS_Y), (z + 1.2, 8.6),
               (z + 2.28, 7.3), (z + HEM_R, 0)]
        d = " ".join(f"{self.X(a):.1f},{self.Y(b):.1f}" for a, b in pts)
        add(f'<polygon points="{d}" fill="#e9dcc3" stroke="{INK}" stroke-width="1.2"{o}/>')
        add(f'<rect x="{self.X(z - 1.05):.1f}" y="{self.Y(DAIS_Y + .8):.1f}" width="{2.1 * S:.1f}" height="{.8 * S:.1f}" fill="{GOLD}"{o}/>')
        add(f'<circle cx="{self.X(z):.1f}" cy="{self.Y(DAIS_Y + 2.2):.1f}" r="{1.0 * S:.1f}" fill="#e9dcc3" stroke="{INK}" stroke-width="1.2"{o}/>')

    def drum(self, z, r, y, floor):
        self.rect(z - r - .12, y - .12, z + r + .12, y + .1, GOLD)
        add(f'<path d="M{self.X(z - r):.1f},{self.Y(y - .12):.1f} Q{self.X(z):.1f},{self.Y(y - 2.6 * r * .62):.1f} {self.X(z + r):.1f},{self.Y(y - .12):.1f} Z" '
            f'fill="#c9cdd4" stroke="{INK}" stroke-width="1.2"/>')
        for k in (-.6, .6):
            add(f'<line x1="{self.X(z + k * r * .5):.1f}" y1="{self.Y(y - r * .9):.1f}" x2="{self.X(z + k * r * .9):.1f}" y2="{self.Y(floor):.1f}" '
                f'stroke="{GOLD}" stroke-width="3"/>')

    def timpanist(self, z, floor, faded=False):
        o = ' opacity=".55"' if faded else ""
        self.rect(z - 1, floor, z + 1, floor + PODIUM_H, WOOD2, extra=o)
        f = floor + PODIUM_H
        add(f'<path d="M{self.X(z - 1.1):.1f},{self.Y(f):.1f} L{self.X(z - .8):.1f},{self.Y(f + 3.9):.1f} L{self.X(z + .8):.1f},{self.Y(f + 3.9):.1f} '
            f'L{self.X(z + 1.1):.1f},{self.Y(f):.1f} Z" fill="#26221f"{o}/>')
        add(f'<circle cx="{self.X(z):.1f}" cy="{self.Y(f + 4.8):.1f}" r="{.62 * S:.1f}" fill="#26221f"{o}/>')

    def violinist(self, z, floor):
        add(f'<path d="M{self.X(z - .9):.1f},{self.Y(floor):.1f} L{self.X(z - .6):.1f},{self.Y(floor + 3.6):.1f} L{self.X(z + .6):.1f},{self.Y(floor + 3.6):.1f} '
            f'L{self.X(z + .9):.1f},{self.Y(floor):.1f} Z" fill="#efe6d2" stroke="{GREY}" stroke-width="1" opacity=".75"/>')
        add(f'<circle cx="{self.X(z):.1f}" cy="{self.Y(floor + 4.1):.1f}" r="{.5 * S:.1f}" fill="#efe6d2" stroke="{GREY}" stroke-width="1" opacity=".75"/>')

    def frame(self, title, sub):
        add(f'<rect x="{self.ox - 10:.1f}" y="{self.oy - 52:.1f}" width="{PW + 20:.1f}" height="{PH + 70:.1f}" fill="#fbf8f2" stroke="#d8cfbf"/>')
        add(f'<text x="{self.ox:.1f}" y="{self.oy - 28:.1f}" font-size="20" font-weight="bold" fill="{INK}">{title}</text>')
        add(f'<text x="{self.ox:.1f}" y="{self.oy - 8:.1f}" font-size="13" fill="#555">{sub}</text>')
        self.rect(Z0, YBOT, Z1, 0, "#e7e1d6")
        for y in (STAGE_Y, DAIS_Y):
            add(f'<line x1="{self.X(Z0):.1f}" y1="{self.Y(y):.1f}" x2="{self.X(Z1):.1f}" y2="{self.Y(y):.1f}" stroke="#cfc6b6" stroke-dasharray="3 4"/>')
            self.text(Z0 + .2, y + .25, f"{y} m", 11, "#8a8070")
        # buffet and fountain (side)
        self.rect(BUFFET_Z0, 0, BUFFET_Z1, BUFFET_Y, "#f2efe8", "#bdb5a6")
        self.rect(FOUNTAIN[1] - BOWL_R, BUFFET_Y, FOUNTAIN[1] + BOWL_R, BOWL_TOP, GOLD)
        below = BOWL_TOP
        for r, top in zip(TIER_R, TIER_TOP):
            self.rect(FOUNTAIN[1] - r, below, FOUNTAIN[1] + r, top, "#5b3a24")
            below = top
        self.text((BUFFET_Z0 + BUFFET_Z1) / 2, 2.6, "디저트 뷔페 7.4 m", 12, "#6b6355", "middle")
        self.text(23.0, -.75, "오케스트라 피트 (떨어지면 끝)", 11, "#8a8070", "middle")
        self.text(Z1 - .3, -.6, "북 →", 11, "#8a8070", "end")


def panel_old(p):
    o = OLD
    p.frame("지금 (R1027)", "막은 걷힌 채 서 있고, 팀파니와 연주자는 무대 아래 피트에 · 여왕 어깨(10.4 m)에서 무대(7.4 m)로 3 m 뛰어내림")
    p.rect(STAGE_Z0, 0, STAGE_Z1, STAGE_Y, WOOD, INK)
    p.text((STAGE_Z0 + STAGE_Z1) / 2, 3.4, "무대 7.4 m", 14, "#f3e6d0", "middle", "bold")
    for z in (34.0, 39.0, 43.0, 46.0):
        p.violinist(z, STAGE_Y)
    # curtain rail and the bunched halves
    p.rect(13.0, o["rail_y"], STAGE_Z1 + 2, o["rail_y"] + 1.6, "#7a1830")
    p.rect(STAGE_Z1 - 2.5, STAGE_Y + .3, STAGE_Z1 + .5, o["rail_y"], "#9b2335", extra='opacity=".85"')
    p.rect(13.3, STAGE_Y + .3, 16.0, o["rail_y"], "#9b2335", extra='opacity=".85"')
    p.text(STAGE_Z1 - 1, o["rail_y"] + 2.1, "막 (걷힌 채, 의미 없음)", 12, "#7a1830", "middle", "bold")
    # double basses
    for z in (19.0, 27.05):
        p.rect(z - .3, 0, z + .3, 9.6, "#8a5a3a")
    p.text(19.0, 10.0, "콘트라베이스", 11, "#8a5a3a", "middle")
    p.timpanist(o["timpanist_z"], 0.0)
    p.drum(o["drum_nz"], o["drum_nr"], o["drum_ny"], 0.0)
    p.drum(o["drum_sz"], o["drum_sr"], o["drum_sy"], 0.0)
    p.text(o["drum_nz"], o["drum_ny"] + .6, "작은 북 4.4", 11, INK, "middle")
    p.text(o["drum_sz"], o["drum_sy"] + .6, "큰 북 5.4", 11, INK, "middle")
    p.queen(ALIGHT_Z)
    p.pawn(ALIGHT_Z - .6, DAIS_Y)
    p.poly([(ALIGHT_Z - 1.1, DAIS_Y + .4), (STAGE_Z1 - 2.2, DAIS_Y + .9), (STAGE_Z1 - 3.4, STAGE_Y + .1)], RED, 3)
    p.text(ALIGHT_Z - 4.6, DAIS_Y + 1.6, "3 m 뛰어내림", 13, RED, "middle", "bold")
    p.poly([(STAGE_Z1 - 4, STAGE_Y + .2), (STAGE_Z0 + .6, STAGE_Y + .2), (STAGE_Z0 - .2, o["drum_ny"] + .2)], RED, 2.4, True)
    a, _ = arc_points((0, o["drum_ny"], o["drum_nz"]), (0, o["drum_sy"], o["drum_sz"]), o["n_clear"])
    p.poly([(q[2], q[1]) for q in a], RED, 2.4, True)
    b, _ = arc_points((0, o["drum_sy"], o["drum_sz"]), (0, BUFFET_Y, o["land"][1]), o["s_clear"])
    p.poly([(q[2], q[1]) for q in b], RED, 2.4, True)


def panel_new(p):
    p.frame("바꾼 뒤 (R1045)", "막 · 콘트라베이스 없앰 · 팀파니와 연주자를 무대 위로 · 무대 앞에 여왕 어깨 높이 단상(10.4 m)을 깔아 걸어서 내림")
    p.rect(STAGE_Z0, 0, STAGE_Z1, STAGE_Y, WOOD, INK)
    p.text(37.0, 3.4, "무대 7.4 m (오케스트라)", 14, "#f3e6d0", "middle", "bold")
    for x, z in VIOLINIST_AT[1:]:
        p.violinist(z, STAGE_Y)
    p.timpanist(TIMPANIST[1], STAGE_Y, faded=True)
    p.text(TIMPANIST[1], STAGE_Y + PODIUM_H + 6.0, "팀파니 연주자", 11, "#555", "middle")
    # the rostrum on the stage's front
    p.rect(ROSTRUM_Z0, STAGE_Y, STAGE_Z1, DAIS_Y, WOOD2, INK)
    for k in range(6):
        z = ROSTRUM_Z0 + (STAGE_Z1 - ROSTRUM_Z0) * (k + .5) / 6
        p.rect(z - .7, STAGE_Y + .5, z + .7, DAIS_Y - .5, "none", GOLD, 'stroke-width="1.4"')
    p.rect(ROSTRUM_Z0, DAIS_Y, STAGE_Z1, DAIS_Y + .12, "#a8231f")
    p.text(ROSTRUM_Z0 + 3.4, 8.6, "단상 10.4 m", 14, "#f3e6d0", "middle", "bold")
    p.drum(DRUM_NZ, DRUM_NR, DRUM_NY, STAGE_Y)
    p.drum(DRUM_SZ, DRUM_SR, DRUM_SY, STAGE_Y)
    p.text(DRUM_NZ, DRUM_NY + .55, "작은 북 10.4", 11, INK, "middle")
    p.text(DRUM_SZ, DRUM_SY + .55, "큰 북 11.4", 11, INK, "middle")
    for k in range(15):
        z = ROSTRUM_Z0 + .2 + (STAGE_Z1 - ROSTRUM_Z0 - .4) * k / 14
        add(f'<line x1="{p.X(z):.1f}" y1="{p.Y(DAIS_Y + .12):.1f}" x2="{p.X(z):.1f}" y2="{p.Y(DAIS_Y + 1.1):.1f}" stroke="{GOLD}" stroke-width="2"/>')
    p.rect(ROSTRUM_Z0, DAIS_Y + 1.0, STAGE_Z1, DAIS_Y + 1.12, GOLD)
    p.text(ROSTRUM_Z0 + 2.2, DAIS_Y + 1.5, "금 난간 (서쪽)", 11, "#8a6a10", "middle")
    p.queen(ALIGHT_Z)
    p.pawn(ALIGHT_Z - .6, DAIS_Y)
    p.poly([(ALIGHT_Z - 1.1, DAIS_Y + .45), (STAGE_Z1 - 2.6, DAIS_Y + .45)], GREEN, 3.4)
    p.text(ALIGHT_Z - 2.2, DAIS_Y + 3.9, "같은 높이 — 걸어서 내림", 13, GREEN, "middle", "bold")
    p.poly([(STAGE_Z1 - 2.8, DAIS_Y + .3), (ROSTRUM_Z0 + .2, DAIS_Y + .3), (DRUM_NZ + .3, DRUM_NY + .3)], RED, 2.4, True)
    a, _ = arc_points((0, DRUM_NY, DRUM_NZ), (0, DRUM_SY, DRUM_SZ), N_CLEAR)
    p.poly([(q[2], q[1]) for q in a], RED, 2.4, True)
    b, _ = arc_points((0, DRUM_SY, DRUM_SZ), (0, BUFFET_Y, LAND[1]), S_CLEAR)
    p.poly([(q[2], q[1]) for q in b], RED, 2.4, True)
    p.text(22.0, 14.4, "연주자가 치면 큰 북으로, 다시 뷔페로", 12, RED, "middle")


# ---------------------------------------------------------------- the plan
PS = 14.0
PX0, PX1 = -34.0, -12.0          # x (west at the top, the dance floor at the bottom)


class Plan:
    def __init__(self, ox, oy):
        self.ox, self.oy = ox, oy

    def X(self, z):
        return self.ox + (z - Z0) * PS

    def Y(self, x):
        return self.oy + (x - PX0) * PS

    def rect(self, x0, x1, z0, z1, fill, stroke="none", extra=""):
        add(f'<rect x="{self.X(z0):.1f}" y="{self.Y(x0):.1f}" width="{(z1 - z0) * PS:.1f}" height="{(x1 - x0) * PS:.1f}" fill="{fill}" stroke="{stroke}" {extra}/>')

    def circle(self, x, z, r, fill, stroke=INK, extra=""):
        add(f'<circle cx="{self.X(z):.1f}" cy="{self.Y(x):.1f}" r="{r * PS:.1f}" fill="{fill}" stroke="{stroke}" stroke-width="1.2" {extra}/>')

    def text(self, x, z, s, size=12, fill=INK, anchor="middle", weight="normal"):
        add(f'<text x="{self.X(z):.1f}" y="{self.Y(x):.1f}" font-size="{size}" fill="{fill}" text-anchor="{anchor}" font-weight="{weight}">{s}</text>')

    def line(self, pts, color, width=3, dashed=False, arrow=True):
        d = " ".join(f"{self.X(z):.1f},{self.Y(x):.1f}" for x, z in pts)
        dash = ' stroke-dasharray="7 5"' if dashed else ""
        head = ' marker-end="url(#head)"' if arrow else ""
        add(f'<polyline points="{d}" fill="none" stroke="{color}" stroke-width="{width}"{dash}{head}/>')


def plan(p):
    w, h = (Z1 - Z0) * PS, (PX1 - PX0) * PS
    add(f'<rect x="{p.ox - 10:.1f}" y="{p.oy - 52:.1f}" width="{w + 20:.1f}" height="{h + 62:.1f}" fill="#fbf8f2" stroke="#d8cfbf"/>')
    add(f'<text x="{p.ox:.1f}" y="{p.oy - 28:.1f}" font-size="20" font-weight="bold" fill="{INK}">바꾼 뒤, 위에서 (R1045)</text>')
    add(f'<text x="{p.ox:.1f}" y="{p.oy - 8:.1f}" font-size="13" fill="#555">위가 서쪽 벽, 아래가 춤추는 바닥 · 오른쪽이 북쪽(왈츠를 탄 단). '
        f'점선은 쉬운 길이 열렸을 때만 깔리는 길</text>')
    p.rect(PX0, PX1, Z0, Z1, "#ece6da")
    p.rect(HALL_X0, BUFFET_X1, BUFFET_Z0, BUFFET_Z1, "#f2efe8", "#bdb5a6")
    p.circle(FOUNTAIN[0], FOUNTAIN[1], BOWL_R, GOLD)
    p.circle(FOUNTAIN[0], FOUNTAIN[1], TIER_R[0], "#5b3a24")
    p.text(-25.2, 6.0, "뷔페", 13, "#6b6355")
    p.text(-26.5, 23.0, "피트", 13, "#8a8070")
    p.rect(HALL_X0, STAGE_X1, STAGE_Z0, STAGE_Z1, WOOD, INK)
    for x0, x1, z0, z1 in VIOLINISTS:
        p.circle((x0 + x1) / 2, (z0 + z1) / 2, 1.2, "#efe6d2", GREY)
    p.text(-31.0, 40.3, "바이올린 (계단 밖으로)", 12, "#f3e6d0", "start")
    p.rect(ROSTRUM_X0, STAGE_X1, ROSTRUM_Z0, STAGE_Z1, WOOD2, INK)
    p.rect(ROSTRUM_X0 - .08, ROSTRUM_X0 + .12, ROSTRUM_Z0, STAGE_Z1, GOLD)
    p.rect(END_RAIL_X, STAGE_X1, ROSTRUM_Z0 - .1, ROSTRUM_Z0 + .1, GOLD)
    p.text(-20.35, 40.2, "단상 10.4 m · 서쪽은 금 난간", 11, "#f3e6d0", "start", "bold")
    p.rect(TIMPANIST[0] - PODIUM_W / 2, TIMPANIST[0] + PODIUM_W / 2, TIMPANIST[1] - PODIUM_W / 2, TIMPANIST[1] + PODIUM_W / 2, "#8a6446", INK)
    p.circle(TIMPANIST[0], TIMPANIST[1], .75, "#26221f")
    p.text(TIMPANIST[0] - 1.4, TIMPANIST[1], "연주자 (동쪽을 봄)", 11, "#f3e6d0")
    p.circle(DRUM_NX, DRUM_NZ, DRUM_NR + DRUM_RIM, "#c9cdd4")
    p.circle(DRUM_SX, DRUM_SZ, DRUM_SR + DRUM_RIM, "#c9cdd4")
    p.text(DRUM_NX + .4, DRUM_NZ, "작은 북", 11)
    p.text(DRUM_SX + .4, DRUM_SZ, "큰 북", 11)
    for z, faded in ((ALIGHT_Z, False), (STOP2_Z, True)):
        o = 'opacity=".45"' if faded else ""
        p.circle(QUEEN_X, z, HEM_R, "#e9dcc3", INK, o)
        p.circle(QUEEN_X, z, SHOULDER_R, "#efe3cc", INK, o)
    p.text(QUEEN_X + 3.4, ALIGHT_Z, "여왕이 멈춤 (어깨 10.4 m)", 12)
    p.text(QUEEN_X + 3.4, STOP2_Z, "다음 정지 — 큰 북이 어깨보다 1 m 높아 못 건넘", 11, "#777")
    # the way
    p.line([(QUEEN_X - .6, ALIGHT_Z), (-21.3, ALIGHT_Z), (-21.3, ROSTRUM_Z0 + .3), (-21.9, DRUM_NZ + .2)], RED, 3.4)
    p.line([(DRUM_NX, DRUM_NZ - .8), (DRUM_SX, DRUM_SZ + .9)], RED, 2.4, True)
    p.line([(DRUM_SX - .4, DRUM_SZ - 1.2), (LAND[0], LAND[1])], RED, 2.4, True)
    p.circle(LAND[0], LAND[1], .5, RED, RED)
    # the relief's ways round it (only once the relief is given)
    p.rect(HALL_X0 + .05, STAGE_X1, LANDING_Z - 1.3, LANDING_Z + 1.3, "none", "#3b6db3", 'stroke-dasharray="6 4" stroke-width="2"')
    p.rect(-28.5, -25.9, STAIR_FOOT_Z, STAGE_Z1, "none", "#3b6db3", 'stroke-dasharray="6 4" stroke-width="2"')
    p.text(-33.3, 50.4, "쉬운 길이 열리면: 단상 북쪽 끝 → 층계참(10.4 m) → 회랑으로 · 무대 계단도 여기로", 11, "#3b6db3", "end")


report()
W = 2 * (PW + 40) + 30
PLAN_H = (PX1 - PX0) * PS
H = PH + 90 + PLAN_H + 90
add(f'<svg xmlns="http://www.w3.org/2000/svg" width="{W:.0f}" height="{H:.0f}" font-family="WenQuanYi Zen Hei, sans-serif">')
add(f'<defs><marker id="head" markerWidth="9" markerHeight="9" refX="7" refY="4.5" orient="auto"><path d="M0,0 L9,4.5 L0,9 Z" fill="{RED}"/></marker></defs>')
add(f'<rect width="{W:.0f}" height="{H:.0f}" fill="#ffffff"/>')
panel_old(Panel(20, 64))
panel_new(Panel(PW + 70, 64))
plan(Plan((W - (Z1 - Z0) * PS) / 2, PH + 90 + 64))
add('</svg>')
if len(sys.argv) > 1:
    with open(sys.argv[1], "w", encoding="utf-8") as f:
        f.write("\n".join(out))
