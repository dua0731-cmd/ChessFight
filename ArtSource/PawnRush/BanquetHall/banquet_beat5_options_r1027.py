"""R1027 beat 5 of the grand banquet hall: three options for what takes the stage curtain's place (the user 12-09:
"커튼을 타야하는 코스라는 생각이 안 들어. 꼭 커튼이 아니어도 좋고 새로운 무언가가 돼도 상관 없으니 문제를 해결해줘").
A side section through the stage, the orchestra pit and the dessert buffet, looking west from the dance floor (z to the
right = north, y up). A is what R1027 builds (GrandBanquetHallBuilder.Timpani.cs, numbers from there); B and C are
sketches only.

    python3 banquet_beat5_options_r1027.py out.svg
"""
import math
import sys

# GrandBanquetHallBuilder / BanquetWaltz (R1027)
STAGE_Y, DAIS_Y, STAGE_Z0, STAGE_Z1 = 7.4, 10.4, 29.05, 49.05
BUFFET_Z0, BUFFET_Z1, BUFFET_Y = 3.0, 17.0, 7.4
FOUNTAIN_Z, BOWL_R, BOWL_TOP = 9.2, 4.2, 7.9
TIER_R, TIER_TOP = (3.3, 2.3, 1.3), (10.733, 13.567, 16.4)
ALIGHT_Z, SHOULDER_R = 47.51, 1.827
DRUM_NZ, DRUM_NR, DRUM_NY = 26.95, 1.6, 4.4
DRUM_SZ, DRUM_SR, DRUM_SY = 20.67, 2.0, 5.4
LAND_Z, N_CLEAR, S_CLEAR = 15.3, 1.4, 1.2
TIMPANIST_Z, PODIUM_H = 24.01, 1.6
RAIL_Y = 18.0

S = 15.0
Z0, Z1, YTOP = 1.0, 51.0, 19.5
out = []


def add(s):
    out.append(s)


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

    def text(self, z, y, s, size=13, fill="#222", anchor="start", weight="normal"):
        add(f'<text x="{self.X(z):.1f}" y="{self.Y(y):.1f}" font-size="{size}" fill="{fill}" text-anchor="{anchor}" '
            f'font-weight="{weight}">{s}</text>')

    def arc(self, z0, y0, z1, y1, clear, color, dashed=False):
        """LaunchPad's arc: straight up to `clear` over the higher end, then down onto the landing."""
        g = 9.81
        rise = y1 - y0
        apex = max(rise, 0) + clear
        up = math.sqrt(2 * g * apex)
        t_all = math.sqrt(2 * apex / g) + math.sqrt(2 * (apex - rise) / g)
        pts = []
        for i in range(31):
            t = t_all * i / 30
            pts.append((self.X(z0 + (z1 - z0) * t / t_all), self.Y(y0 + up * t - .5 * g * t * t)))
        d = "M" + " L".join(f"{x:.1f},{y:.1f}" for x, y in pts)
        dash = 'stroke-dasharray="7 4"' if dashed else ""
        add(f'<path d="{d}" fill="none" stroke="{color}" stroke-width="3" {dash} marker-end="url(#{color[1:]})"/>')

    def line(self, z0, y0, z1, y1, color, width=3, dashed=False, arrow=True):
        dash = 'stroke-dasharray="7 4"' if dashed else ""
        mark = f'marker-end="url(#{color[1:]})"' if arrow else ""
        add(f'<line x1="{self.X(z0):.1f}" y1="{self.Y(y0):.1f}" x2="{self.X(z1):.1f}" y2="{self.Y(y1):.1f}" stroke="{color}" '
            f'stroke-width="{width}" {dash} {mark}/>')

    def pawn(self, z, y, scale=.55):
        cx, base = self.X(z), self.Y(y)
        k = scale
        add(f'<g fill="#f6f1e6" stroke="#333" stroke-width="1.2"><rect x="{cx - 11 * k:.1f}" y="{base - 10 * k:.1f}" width="{22 * k:.1f}" '
            f'height="{10 * k:.1f}"/><rect x="{cx - 6 * k:.1f}" y="{base - 34 * k:.1f}" width="{12 * k:.1f}" height="{24 * k:.1f}"/>'
            f'<circle cx="{cx:.1f}" cy="{base - 42 * k:.1f}" r="{9 * k:.1f}"/></g>')

    def hall(self, title, verdict, verdict_color):
        add(f'<text x="{self.ox}" y="{self.oy - 8}" font-size="19" font-weight="bold">{title}</text>')
        add(f'<text x="{self.ox + 470}" y="{self.oy - 8}" font-size="15" font-weight="bold" fill="{verdict_color}">{verdict}</text>')
        self.rect(Z0, -.25, Z1, 0, "#7a2a2a")
        self.text(17.3, -1.1, "오케스트라 구덩이 = 낙사", 12, "#7a2a2a")
        # the buffet and the fountain
        self.rect(BUFFET_Z0, 0, BUFFET_Z1, BUFFET_Y, "#efe6d6", "#9a8a6a")
        self.text(BUFFET_Z0 + .4, 3.2, "디저트 뷔페 7.4 m", 13)
        self.rect(FOUNTAIN_Z - BOWL_R, BUFFET_Y, FOUNTAIN_Z + BOWL_R, BOWL_TOP, "#d4a72c")
        below = BOWL_TOP
        for r, top in zip(TIER_R, TIER_TOP):
            self.rect(FOUNTAIN_Z - r, below, FOUNTAIN_Z + r, top, "#6b3f23", "#4a2a14")
            below = top
        self.text(FOUNTAIN_Z, 17.0, "6 초콜릿 분수", 12, "#4a2a14", "middle")
        # the stage
        self.rect(STAGE_Z0, 0, STAGE_Z1, STAGE_Y, "#c9a77a", "#8a6a3a")
        self.text(STAGE_Z0 + 3.0, 3.2, "무대 7.4 m (막은 열린 채, 악단이 연주 중)", 13)
        # the queen standing still in front of the stage's north end (nearer the eye than the stage)
        q = ALIGHT_Z
        self.rect(q - SHOULDER_R, 0, q + SHOULDER_R, DAIS_Y, "#e9d2ef", "#8a5a9a", 'fill-opacity=".75"')
        self.rect(q - 1.1, DAIS_Y, q + 1.1, DAIS_Y + .8, "#d4a72c")
        add(f'<circle cx="{self.X(q):.1f}" cy="{self.Y(DAIS_Y + 1.7):.1f}" r="{.85 * S:.1f}" fill="#f3e3c8" stroke="#8a5a9a"/>')
        self.text(q + 1.9, DAIS_Y + 3.1, "여왕이 무대 북쪽 끝에 멈춤 (5.0초)", 12, "#5a2a6a", "end")
        self.pawn(q - .7, DAIS_Y)
        self.line(q - 1.3, DAIS_Y + 1.6, q - 3.1, STAGE_Y + .3, "#1e8449")
        # the carpet along the stage's front to its south end
        self.rect(STAGE_Z0 + .8, STAGE_Y, q - 1.8, STAGE_Y + .12, "#b22a2a")
        self.line(q - 4.0, STAGE_Y + .9, STAGE_Z0 + 2.4, STAGE_Y + .9, "#1e8449", 2.5)
        self.text(38.5, STAGE_Y + 1.4, "① 빨간 카펫을 따라 남쪽 끝으로", 12, "#1e8449", "middle")

    def notes(self, lines):
        x = self.X(Z1) + 30
        y = self.oy + 40
        for t, color in lines:
            add(f'<text x="{x:.1f}" y="{y:.1f}" font-size="14" fill="{color}">{t}</text>')
            y += 23


def timpano(p, z, r, y, raised):
    # the kettle (a half ellipse under the head), its gilt legs, the head
    rim = r + .12
    pts = []
    for i in range(21):
        a = math.pi * i / 20
        pts.append((p.X(z + rim * math.cos(a)), p.Y(y - .08 - 1.45 * math.sin(a))))
    d = "M" + " L".join(f"{x:.1f},{yy:.1f}" for x, yy in pts) + " Z"
    for s in (-1, 1):
        p.line(z + s * .3, y - 1.6, z + s * r * .82, 0, "#b8902a", 4, arrow=False)
    add(f'<path d="{d}" fill="#c9cdd4" stroke="#7a7f88" stroke-width="1.5"/>')
    p.rect(z - rim, y - .06, z + rim, y + .1, "#d4a72c")
    p.rect(z - r, y, z + r, y + .04, "#efe2c6")
    p.rect(z + .1, y - 1.5, z + 1.2, y - .3, "#7a1830")   # the banner (on the east side: seen face on)


def panel_a(p):
    p.hall("A. 팀파니 — 지금 만든 것", "권함 · main에 들어감", "#1e8449")
    timpano(p, DRUM_NZ, DRUM_NR, DRUM_NY, True)
    timpano(p, DRUM_SZ, DRUM_SR, DRUM_SY, False)
    p.text(DRUM_NZ + 1.6, 1.0, "작은 북", 11, "#333", "start")
    p.text(DRUM_SZ - 2.2, 1.0, "큰 북", 11, "#333", "end")
    # the timpanist on his podium (in front of the drums, facing them)
    z = TIMPANIST_Z
    p.rect(z - 1, 0, z + 1, PODIUM_H, "#5b3a24", "#3a2414")
    p.rect(z - .55, PODIUM_H, z + .55, PODIUM_H + 3.8, "#24201e")
    add(f'<circle cx="{p.X(z):.1f}" cy="{p.Y(PODIUM_H + 4.8):.1f}" r="{.62 * S:.1f}" fill="#24201e"/>')
    p.rect(z - .25, PODIUM_H + 2.6, z + .25, PODIUM_H + 3.7, "#efe6d2")
    sh = PODIUM_H + 3.85
    # north arm raised (the cue), south arm down on its drum
    p.line(z + .5, sh, z + 2.2, sh + 2.2, "#24201e", 5, arrow=False)
    add(f'<circle cx="{p.X(z + 2.35):.1f}" cy="{p.Y(sh + 2.4):.1f}" r="{.2 * S:.1f}" fill="#efe6d2" stroke="#333"/>')
    p.line(z - .5, sh, DRUM_SZ + 1.0, DRUM_SY + .2, "#24201e", 5, arrow=False)
    add(f'<circle cx="{p.X(DRUM_SZ + 1.0):.1f}" cy="{p.Y(DRUM_SY + .2):.1f}" r="{.2 * S:.1f}" fill="#efe6d2" stroke="#333"/>')
    p.text(z, PODIUM_H + 7.6, "팀파니 연주자", 12, "#24201e", "middle")
    # the way: down onto the small drum, thrown onto the big one, then onto the buffet
    p.pawn(DRUM_NZ + .3, DRUM_NY)
    p.line(STAGE_Z0 + .4, STAGE_Y + .4, DRUM_NZ + .9, DRUM_NY + 1.1, "#1e8449", 3, True)
    p.arc(DRUM_NZ, DRUM_NY, DRUM_SZ, DRUM_SY, N_CLEAR, "#c0392b")
    p.arc(DRUM_SZ, DRUM_SY, LAND_Z, BUFFET_Y, S_CLEAR, "#c0392b")
    p.pawn(LAND_Z, BUFFET_Y)
    p.text(STAGE_Z0 - .2, 5.2, "②", 15, "#1e8449", "end", "bold")
    p.text((DRUM_NZ + DRUM_SZ) * .5, DRUM_SY + N_CLEAR + .7, "③", 15, "#c0392b", "middle", "bold")
    p.text((DRUM_SZ + LAND_Z) * .5, BUFFET_Y + S_CLEAR + .8, "④", 15, "#c0392b", "middle", "bold")
    p.notes([
        ("① 여왕에서 내려 빨간 카펫을 따라 무대 남쪽 끝으로", "#1e8449"),
        ("② 작은 북(머리 4.4 m) 위로 3 m 뛰어내려 기다린다", "#1e8449"),
        ("③ 연주자가 치면 큰 북(5.4 m)으로 튕겨 난다 (1.2초)", "#c0392b"),
        ("④ 1.6초 뒤 큰 북을 치면 뷔페의 한 자리로", "#c0392b"),
        ("북채가 천천히 높이 들리면 곧 친다 (3.2초마다)", "#24201e"),
        ("", "#000"),
        ("좋은 점", "#1e8449"),
        ("· 누가 하는지 보인다: 연주자가 북을 친다", "#333"),
        ("· 들리는 북채가 박자 신호, 같이 선 사람은 같이 난다", "#333"),
        ("· 작은 북 위 4 ~ 5명 자리에서 밀치기", "#333"),
        ("걸리는 점", "#c0392b"),
        ("· 북소리는 아직 콘트라베이스 '붕'을 빌려 씀", "#333"),
        ("· 아무도 달려 보지 않음 (손계산)", "#333"),
    ])


def panel_b(p):
    p.hall("B. 트롬본 슬라이드 다리", "스케치만", "#8a6a1a")
    z = 23.5
    p.rect(z - 1, 0, z + 1, PODIUM_H, "#5b3a24", "#3a2414")
    p.rect(z - .55, PODIUM_H, z + .55, PODIUM_H + 3.8, "#24201e")
    add(f'<circle cx="{p.X(z):.1f}" cy="{p.Y(PODIUM_H + 4.8):.1f}" r="{.62 * S:.1f}" fill="#24201e"/>')
    p.text(z, PODIUM_H + 7.6, "트롬본 주자", 12, "#24201e", "middle")
    # the bell by the stage, the slide running out to the buffet's edge (drawn out) and in (ghost)
    p.rect(STAGE_Z0 - 1.5, 6.6, STAGE_Z0 - .1, 7.3, "#d4a72c", "#8a6a1a")
    add(f'<circle cx="{p.X(STAGE_Z0 - .3):.1f}" cy="{p.Y(6.95):.1f}" r="{1.2 * S:.1f}" fill="none" stroke="#d4a72c" stroke-width="6"/>')
    p.rect(BUFFET_Z1 + .1, 6.85, STAGE_Z0 - 1.5, 7.25, "#e5bd45", "#8a6a1a")
    p.rect(STAGE_Z0 - 7.5, 6.85, STAGE_Z0 - 1.5, 7.25, "none", "#8a6a1a", 'stroke-dasharray="5 4"')
    p.pawn(22.0, 7.25)
    p.line(STAGE_Z0 + .4, STAGE_Y + 1.6, BUFFET_Z1 - .6, BUFFET_Y + 1.6, "#1e8449", 3, True)
    p.text(23.0, STAGE_Y + 2.2, "②", 15, "#1e8449", "middle", "bold")
    p.notes([
        ("① 무대 남쪽 끝에서 트롬본 슬라이드 위로", "#1e8449"),
        ("② 슬라이드가 뻗어 뷔페에 닿을 때 달려 건넌다", "#1e8449"),
        ("③ 들어가면 무대 쪽으로 끌려온다 (떨어지면 낙사)", "#c0392b"),
        ("", "#000"),
        ("좋은 점", "#1e8449"),
        ("· 다리라는 게 바로 보인다", "#333"),
        ("걸리는 점", "#c0392b"),
        ("· '움직이는 판 건너기'는 흔하다", "#333"),
        ("· 금관 폭이 좁아 여럿이면 줄 서기만", "#333"),
        ("· 새 모델(트롬본 주자)이 든다", "#333"),
    ])


def panel_c(p):
    p.hall("C. 커튼 한 자락만 — 타는 길로 다시", "스케치만", "#8a6a1a")
    p.rect(12.5, RAIL_Y, STAGE_Z1, RAIL_Y + .3, "#d4a72c")
    # one traveller: the south half's leading pleat with a gold grab bar, drawn at the stage and (ghost) over the buffet
    for z, ghost in ((STAGE_Z0 + 2.0, False), (LAND_Z + 1.0, True)):
        extra = 'stroke-dasharray="5 4" fill-opacity=".25"' if ghost else ""
        p.rect(z - 1.2, 10.8, z + 1.2, RAIL_Y, "#7a1830", "#4a0c1c", extra)
        p.rect(z - 1.3, 10.4, z + 1.3, 10.8, "#d4a72c")
    p.pawn(STAGE_Z0 + 2.0, 8.8)
    p.line(STAGE_Z0 + 1.0, 14.5, LAND_Z + 2.4, 14.5, "#c0392b", 3)
    p.notes([
        ("① 무대 남쪽 끝, 커튼 자락의 금 손잡이를 잡는다", "#1e8449"),
        ("② 커튼이 열릴 때 뷔페 위까지 실려 간다", "#c0392b"),
        ("   (북쪽 자락은 없앤다)", "#333"),
        ("", "#000"),
        ("좋은 점", "#1e8449"),
        ("· 있는 커튼 모델을 거의 그대로 쓴다", "#333"),
        ("걸리는 점", "#c0392b"),
        ("· 왈츠 바로 뒤에 또 '매달려 실려 가기'", "#333"),
        ("· \"커튼을 타야하는 코스라는 생각이 안 들어\"", "#333"),
    ])


W, H = 1290, 1270
add(f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" font-family="WenQuanYi Zen Hei, sans-serif">')
add('<defs>' + ''.join(f'<marker id="{c[1:]}" markerWidth="10" markerHeight="10" refX="8" refY="5" orient="auto"><path d="M0,0 L10,5 L0,10 z" fill="{c}"/></marker>'
                       for c in ("#c0392b", "#1e8449", "#555555")) + '</defs>')
add(f'<rect width="{W}" height="{H}" fill="#fbf8f2"/>')
add('<text x="30" y="38" font-size="22" font-weight="bold">대연회장 5비트 — 커튼 자리에 무엇을 (R1027)</text>')
add('<text x="30" y="62" font-size="14" fill="#444">무대 · 오케스트라 구덩이 · 뷔페를 무도장에서 서쪽으로 본 옆 단면 (오른쪽이 북쪽). 여왕이 무대 북쪽 끝에 내려 주고, 무대 남쪽 끝에서 구덩이를 건너 뷔페로.</text>')
panel_a(Panel(30, 110))
panel_b(Panel(30, 110 + 395))
panel_c(Panel(30, 110 + 790))
add(f'<text x="30" y="{H - 14}" font-size="13" fill="#666">A의 숫자는 GrandBanquetHallBuilder.Timpani.cs 값 · B와 C는 스케치 · 손계산, 아무도 달려 보지 않음</text>')
add('</svg>')
open(sys.argv[1], "w", encoding="utf-8").write("\n".join(out))
