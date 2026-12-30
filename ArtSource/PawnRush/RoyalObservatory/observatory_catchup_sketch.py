# Two ideas for the Royal Observatory's catch-up beat: the numbers and the picture (SVG) from one script.
#   python observatory_catchup_sketch.py <out.svg>
# Places are read off RoyalObservatoryBuilder.cs (2026-12-30). A drawing of a design, nothing built.
import math, random, sys
from math import comb

# ---------------------------------------------------------------- numbers
# A: the telescope's cover on the observing stage. 7 star pads, 3 real; the finder scope reads one at a time.
PADS, REAL, READ, WALK = 7, 3, 3.0, 1.3
def cover(lead, per):
    gap = caught = mean = 0
    for k in range(REAL, PADS + 1):               # the last real one is found on the k-th try
        p = comb(k - 1, REAL - 1) / comb(PADS, REAL)
        t = per * k
        mean += p * t; gap += p * max(0, lead - t); caught += p * (t >= lead)
    return mean, gap, caught

# B: star stones past the telescope. 4 rows of 4; the true path moves at most one column a row.
ROWS, COLS, HOP, FALL = 4, 4, 1.1, 4.0            # seconds a row, seconds from giving way to the first row again
def stones(team, rng):
    path = [rng.randrange(COLS)]
    while len(path) < ROWS:
        path.append(rng.choice([c for c in range(path[-1] - 1, path[-1] + 2) if 0 <= c < COLS]))
    known, bad = [False] * ROWS, [set() for _ in range(ROWS)]
    at = [(i * .4, 0) for i in range(team)]       # (when it hops next, the row it hops to)
    while True:
        i = min(range(team), key=lambda n: at[n]); t, r = at[i]
        if r == ROWS: return t - ROWS * HOP
        if known[r]: at[i] = (t + HOP, r + 1); continue
        options = [c for c in range(COLS) if c not in bad[r] and (r == 0 or abs(c - path[r - 1]) <= 1)]
        c = rng.choice(options)
        if c == path[r]: known[r] = True; at[i] = (t + HOP, r + 1)
        else: bad[r].add(c); at[i] = (t + FALL, 0)
def stone_table(lead, team, n=200000):
    rng = random.Random(7); loss = [stones(team, rng) for _ in range(n)]
    return sum(loss) / n, sum(max(0, lead - x) for x in loss) / n, sum(x >= lead for x in loss) / n
for lead in (10, 20):
    print(f"lead {lead} s  (mean loss, gap left, caught)")
    print("  A one pawn  %.1f  %.1f  %.0f%%" % (*cover(lead, READ + WALK)[:2], 100 * cover(lead, READ + WALK)[2]))
    print("  A a team    %.1f  %.1f  %.0f%%" % (*cover(lead, READ)[:2], 100 * cover(lead, READ)[2]))
    for team in (1, 3):
        m, g, c = stone_table(lead, team)
        print("  B %d pawn(s) %.1f  %.1f  %.0f%%" % (team, m, g, 100 * c))

# ---------------------------------------------------------------- picture
W, H = 1600, 1290
o = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}" font-family="Pretendard, \'Malgun Gothic\', sans-serif">',
     f'<rect width="{W}" height="{H}" fill="#f7f4ec"/>']
def text(x, y, s, size=17, fill="#26304a", anchor="start", bold=False):
    o.append(f'<text x="{x:.1f}" y="{y:.1f}" font-size="{size}" fill="{fill}" text-anchor="{anchor}"{" font-weight=\"700\"" if bold else ""}>{s}</text>')
def shape(s): o.append(s)

GOLD, NAVY, PALE, DEAD, RED = "#d9a531", "#2f3f6b", "#c9d3ea", "#8b8f9b", "#c8452f"

class Scene:                                       # looked at from behind and above: north is up the page
    def __init__(s, x, y, w, h, cx, base, scale, x0, z0):
        s.cx, s.base, s.k, s.x0, s.z0 = x + cx, y + base, scale, x0, z0
        shape(f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="10" fill="#18213d"/>')
        rng = random.Random(x + y)
        for _ in range(38):
            shape(f'<circle cx="{x + rng.uniform(8, w - 8):.0f}" cy="{y + rng.uniform(8, h - 8):.0f}" r="{rng.choice([.8, 1.1, 1.5])}" fill="#fff" opacity=".45"/>')
    def p(s, x, y, z): return s.cx + (x - s.x0) * s.k, s.base - ((z - s.z0) * .55 + y * .83) * s.k
    def disc(s, x, y, z, r, fill, stroke="#7c5b12", thick=.35, op=1):
        a, b = s.p(x, y, z); a2, b2 = s.p(x, y - thick, z); rx, ry = r * s.k, r * s.k * .55
        if thick: shape(f'<ellipse cx="{a2:.1f}" cy="{b2:.1f}" rx="{rx:.1f}" ry="{ry:.1f}" fill="{stroke}" opacity="{op}"/>')
        shape(f'<ellipse cx="{a:.1f}" cy="{b:.1f}" rx="{rx:.1f}" ry="{ry:.1f}" fill="{fill}" stroke="{stroke}" stroke-width="2" opacity="{op}"/>')
    def quad(s, x0, x1, z0, z1, y0, y1, fill, stroke="#7c5b12"):
        pts = [s.p(x0, y0, z0), s.p(x1, y0, z0), s.p(x1, y1, z1), s.p(x0, y1, z1)]
        shape(f'<polygon points="{" ".join(f"{a:.1f},{b:.1f}" for a, b in pts)}" fill="{fill}" stroke="{stroke}" stroke-width="2"/>')
    def star(s, x, y, z, r, fill, op=1):
        a, b = s.p(x, y, z); pts = []
        for i in range(10):
            q = r * s.k * (1 if i % 2 == 0 else .45); t = math.pi * i / 5
            pts.append(f"{a + q * math.sin(t):.1f},{b - q * .6 * math.cos(t):.1f}")
        shape(f'<polygon points="{" ".join(pts)}" fill="{fill}" opacity="{op}"/>')
    def pawn(s, x, y, z, white=True, tilt=0):
        a, b = s.p(x, y, z); k = s.k * 1.0; f, e = ("#fdfbf4", "#4a4a4a") if white else ("#33343c", "#e8e8e8")
        shape(f'<g transform="translate({a:.1f} {b:.1f}) rotate({tilt})" fill="{f}" stroke="{e}" stroke-width="1.6"><path d="M{-.3*k:.1f} 0 Q{-.1*k:.1f} {-.3*k:.1f} {-.13*k:.1f} {-.6*k:.1f} H{.13*k:.1f} Q{.1*k:.1f} {-.3*k:.1f} {.3*k:.1f} 0 Z"/><circle cx="0" cy="{-.74*k:.1f}" r="{.25*k:.1f}"/></g>')
    def line(s, a, b, c, w=3, dash=""):
        (x1, y1), (x2, y2) = s.p(*a), s.p(*b)
        shape(f'<line x1="{x1:.1f}" y1="{y1:.1f}" x2="{x2:.1f}" y2="{y2:.1f}" stroke="{c}" stroke-width="{w}" stroke-dasharray="{dash}" stroke-linecap="round"/>')
    def note(s, x, y, z, t, fill="#ffe9ad", dx=0, dy=0, anchor="middle"):
        a, b = s.p(x, y, z); text(a + dx, b + dy, t, 15, fill, anchor, True)

text(40, 52, "왕실 천문대 (3-2) — 앞선 팀이 따라잡히는 자리, 두 가지 안", 30, bold=True)
text(40, 82, "설계를 그린 것이고 게임 화면이 아니다. 아직 아무것도 짓지 않았다. 자리는 지금 천문대의 뒤쪽(카시오페이아 톱니 뒤)이다.", 17, "#5b6275")

# --- A
STAGE = (9, 0, 90)
RING = [110, 145, 180, 215, 250, 285, 320]
def pad(i): a = math.radians(RING[i]); return 9 + 5.3 * math.sin(a), 90 + 5.3 * math.cos(a)
def stage(s, state, opened, aim):
    s.disc(9, 0, 90, 8, "#3a4c7d", GOLD, .7)
    s.disc(9, 0, 90, 1.5, GOLD, GOLD, 0)
    s.quad(6.5, 11.5, 96.5, 101, 0, 1.6, "#5a6ea6")
    if opened:
        for dx in (-4.2, 4.2): s.disc(9 + dx, 3.2, 97, 1.5, "#b8892a", "#6b4c0c", 0)
    else:
        a, b = s.p(9, 1.9, 96.6)
        shape(f'<circle cx="{a:.1f}" cy="{b:.1f}" r="{3.0*s.k:.1f}" fill="#b8892a" stroke="#6b4c0c" stroke-width="4"/>')
        for i in range(REAL):
            lit = sum(v == "on" for v in state) > i
            shape(f'<circle cx="{a + (i-1)*1.5*s.k:.1f}" cy="{b:.1f}" r="{.45*s.k:.1f}" fill="{"#fff3b0" if lit else "#4b3a12"}" stroke="#6b4c0c" stroke-width="2"/>')
    for i, v in enumerate(state):
        x, z = pad(i)
        if v == "off": s.disc(x, .05, z, 1.1, "#555a68", "#33363f", .2); s.star(x, .1, z, .7, "#33363f")
        elif v == "on": s.disc(x, .05, z, 1.1, "#ffe08a", GOLD, .2); s.star(x, .1, z, .8, "#fff")
        else: s.disc(x, .05, z, 1.1, PALE, GOLD, .2); s.star(x, .1, z, .7, NAVY)
    if aim is not None:
        x, z = pad(aim); s.line((4.0, 6.2, 97), (4.8, 5.4, 95.8), GOLD, 11); s.line((4.8, 5.4, 95.8), (x, .2, z), "#ffe9ad", 3, "3 7")
def head(y, name, line): text(40, y, name, 24, bold=True); text(40, y + 28, line, 17, "#3d455c")
head(128, "안 1 · 망원경 덮개 (추천)", "관측대에서 망원경으로 들어가는 문을 덮개가 막고 있다. 별 발판 일곱 가운데 진짜 셋을 찾아야 덮개가 열리고, 한 번 열리면 모두에게 열린 채로 남는다.")
def caption(x, y, n, a, b): text(x, y, f"{n} {a}", 18, bold=True); text(x, y + 24, b, 16, "#3d455c")
cw, ch, gx = 493, 330, 20
def A(col): return Scene(40 + col * (cw + gx), 175, cw, ch, cw / 2, 232, 18.5, 9, 90)
s = A(0); stage(s, ["?"] * 7, False, 3); x, z = pad(3); s.pawn(x, .1, z); s.pawn(7.2, 0, 88); s.pawn(11, 0, 89)
s.note(3.4, 5.6, 97, "보조 망원경이", dx=-14, dy=-6, anchor="end"); s.note(3.4, 5.6, 97, "한 번에 하나만 살핀다", dx=-14, dy=14, anchor="end")
s = A(1); stage(s, ["?", "off", "?", "off", "on", "?", "?"], False, None); x, z = pad(1); s.pawn(x - 1.7, 1.6, z + .8, tilt=-50); s.line((x, .3, z), (x - 1.4, 1.7, z + .6), RED, 3, "5 6")
s.pawn(7.5, 0, 89.5); s.note(x, 0, z, "가짜 별은 튕겨 낸다", "#ffb3a3", dx=70, dy=36, anchor="start")
s = A(2); stage(s, ["off", "off", "on", "off", "on", "?", "on"], True, None)
for i, (x, z) in enumerate([(8.1, 92.6), (10, 93.4), (9.2, 90.8), (15.2, 91), (13.6, 90.2)]): s.pawn(x, 0, z, i % 2 == 0 and i < 3)
s.note(14.6, 4.2, 98, "열린 채로 남는다", dx=20, anchor="start")
for i, c in enumerate([("①", "고른다", "발판에 서면 3초 동안 별을 살핀다. 상대를 밀어내면 다시 해야 한다."),
                       ("②", "틀리면", "튕겨 나고 그 발판은 꺼진다. 맞은 별은 켜져 남는다."),
                       ("③", "남는 것", "뒤에 온 팀은 이미 켜진 별과 열린 문을 그대로 쓴다.")]): caption(40 + i * (cw + gx), 530, *c)

# --- B
head(612, "안 2 · 별똥별 징검다리", "망원경을 빠져나온 돔 밖 발코니를 6 m 늘리고, 그 가운데를 별 디딤돌로 바꾼다. 진짜 별은 버티고 가짜 별은 별똥별이 되어 떨어진다.")
PATH = [1, 2, 2, 1]
def cx(c): return 9 + (c - 1.5) * 2.6
def rz(r): return 121 + 1.05 + .9 + r * 2.85
def bridge(s, fallen, lit):
    s.quad(3, 15, 133.45, 136, 0, 0, "#3a4c7d"); s.note(9, 0, 134.2, "출구")
    for r in reversed(range(ROWS)):
        for c in range(COLS):
            if (r, c) in fallen:
                s.disc(cx(c), 0, rz(r), .9, "none", "#8f9ab8", 0, .55); s.line((cx(c), -.2, rz(r)), (cx(c) + .5, -1.6, rz(r)), "#ffe9ad", 2, "2 5")
            else:
                on = r < lit and PATH[r] == c
                s.disc(cx(c), 0, rz(r), .9, "#ffe08a" if on else PALE, GOLD, .3); s.star(cx(c), .05, rz(r), .6, "#fff" if on else NAVY)
    for r in range(1, lit): s.line((cx(PATH[r - 1]), .1, rz(r - 1)), (cx(PATH[r]), .1, rz(r)), "#fff3b0", 4)
    s.quad(3, 15, 118, 121, 0, 0, "#3a4c7d")
def B(col): return Scene(40 + col * (cw + gx), 659, cw, ch, cw / 2, 300, 27, 9, 118)
s = B(0); bridge(s, [], 0); s.pawn(cx(1), .05, rz(0)); s.pawn(8, 0, 119.6); s.pawn(10.6, 0, 119.2)
s.note(9, 0, 118.1, "한 줄에 넷, 진짜는 하나", dy=2)
s = B(1); bridge(s, [(0, 0), (0, 3), (1, 1)], 1); s.pawn(cx(1) + .7, -1.5, rz(1), tilt=35); s.pawn(cx(1), .05, rz(0)); s.pawn(8, 0, 119.4)
s.note(3.2, 0, rz(1) + .2, "가짜 별은", "#ffb3a3", dx=-8, anchor="end"); s.note(3.2, 0, rz(1) - .9, "떨어진다", "#ffb3a3", dx=-8, anchor="end")
s = B(2); bridge(s, [(0, 0), (0, 3), (1, 1), (1, 3 - 3), (2, 1), (2, 3), (3, 2)], 4)
for i, (r, w) in enumerate([(0, False), (1, True), (3, False)]): s.pawn(cx(PATH[r]), .05, rz(r), w)
s.pawn(9, 0, 119.4, False); s.note(14.6, 0, rz(2), "별자리가", dx=4, anchor="start"); s.note(14.6, 0, rz(2) - 1.1, "이어진다", dx=4, anchor="start")
for i, c in enumerate([("①", "고른다", "네 줄을 앞이나 바로 옆 칸으로 건너뛴다. 겉모습은 모두 같다."),
                       ("②", "틀리면", "떨어져 발코니 앞에서 다시 온다. 한 번에 4 ~ 7초를 잃는다."),
                       ("③", "남는 것", "맞은 별이 선으로 이어지고, 떨어진 자리는 빈 채로 남는다.")]): caption(40 + i * (cw + gx), 1014, *c)

# --- the table under
TABLE = [("", "안 1 · 망원경 덮개", "안 2 · 별똥별 징검다리"),
         ("20초 앞선 팀(세 명이 함께)이 나갈 때", "@A", "@B"),
         ("지금 구조에서 바뀌는 것", "없음 (관측대 위에 얹기만 한다)", "발코니와 출구가 북쪽으로 6 m 늘어난다"),
         ("좋은 점", "여럿이 나눠 찍어도 시간이 줄지 않는다. 넓은 단 위에서 두 팀이 엉켜 싸운다", "달리는 흐름이 끊기지 않는다. 유리 다리의 재미를 그대로 준다"),
         ("걸리는 점", "앞선 팀이 멈춰 서서 풀어야 한다", "대계단과 규칙이 닮아 한 판에 비슷한 다리가 두 번 나올 수 있다")]
_, ga, _ = cover(20, READ); _, gb, _ = stone_table(20, 3)
y = 1078
shape(f'<rect x="40" y="{y - 12}" width="1520" height="190" rx="10" fill="#fff" stroke="#ddd5c0"/>')
for i, row in enumerate(TABLE):
    yy = y + 14 + i * 36
    for x, t in zip((60, 380, 970), row):
        t = {"@A": f"평균 {ga:.0f}초만 앞선다", "@B": f"아직 평균 {gb:.0f}초 앞선다"}.get(t, t)
        text(x, yy, t, 17 if x > 60 else 16, "#26304a" if x > 60 else "#5b6275", bold=(i == 0))
o.append("</svg>")
open(sys.argv[1], "w", encoding="utf-8").write("\n".join(o))
