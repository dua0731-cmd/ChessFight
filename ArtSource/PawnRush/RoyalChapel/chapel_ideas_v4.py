"""The Royal Chapel, 2026-12-23: ideas for the organ wall and for the last course in the belfry, on one sheet (R1186).

    python chapel_ideas_v4.py <out.svg>

Sketches to choose from, not a layout: only the censers' swing is worked out here (the pendulum of a 14 m chain across the
bell bridge's 32.5 m), the rest is drawn by eye.
"""
import math
import sys

W, H = 1640, 1250
INK, DIM, STONE, DARK, PALE = "#2f2c29", "#6d6761", "#c9c4bb", "#a59f95", "#f3f0ea"
GOLD, RED, GREEN, SKIN, BLUE = "#e0a32a", "#d2554a", "#4f9d6b", "#e9c3a0", "#5b82b5"
out = []


def add(s):
    out.append(s)


def text(x, y, s, size=17, fill=INK, bold=False, anchor="start"):
    add(f'<text x="{x:.1f}" y="{y:.1f}" font-size="{size}" fill="{fill}" text-anchor="{anchor}"{" font-weight=\"700\"" if bold else ""}>{s}</text>')


def rect(x, y, w, h, fill=STONE, stroke="none", rx=0, sw=1.5, extra=""):
    add(f'<rect x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="{h:.1f}" rx="{rx}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" {extra}/>')


def line(x0, y0, x1, y1, stroke=INK, sw=2, dash=""):
    add(f'<line x1="{x0:.1f}" y1="{y0:.1f}" x2="{x1:.1f}" y2="{y1:.1f}" stroke="{stroke}" stroke-width="{sw}"{f" stroke-dasharray=\"{dash}\"" if dash else ""}/>')


def path(d, stroke=INK, sw=2, fill="none", dash="", head=""):
    add(f'<path d="{d}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}"{f" stroke-dasharray=\"{dash}\"" if dash else ""}{f" marker-end=\"url(#{head})\"" if head else ""}/>')


def pawn(x, y, s=1.0, fill=SKIN, lean=0):
    """A pawn standing with its feet at (x, y)."""
    add(f'<g transform="translate({x:.1f} {y:.1f}) rotate({lean}) scale({s})"><path d="M-10 0 Q-9 -16 -4 -22 L4 -22 Q9 -16 10 0 Z" fill="{fill}" stroke="{INK}" stroke-width="1.6"/>'
        f'<circle cx="0" cy="-29" r="8" fill="{fill}" stroke="{INK}" stroke-width="1.6"/></g>')


def panel(x, y, w, h, tag, title, pick=False):
    rect(x, y, w, h, "#ffffff", GOLD if pick else "#d8d2c8", 14, 3.5 if pick else 1.5)
    text(x + 20, y + 34, f"{tag}  {title}", 22, bold=True)
    if pick:
        rect(x + w - 92, y + 13, 72, 28, GOLD, rx=14)
        text(x + w - 56, y + 33, "권장", 16, "#ffffff", True, "middle")


def notes(x, y, lines):
    for i, s in enumerate(lines):
        text(x, y + i * 25, s, 16.5, DIM if s.startswith("·") else INK)


# ---------------------------------------------------------------- the organ
def organ_ride(x, y, w, h):
    panel(x, y, w, h, "오르간 1막", "오르내리는 파이프 타기", True)
    foot, tops = y + 392, [150, 250, 95, 205, 120, 235, 160]
    pw = 84
    x0 = x + 58
    for i, up in enumerate(tops):
        px = x0 + i * (pw + 10)
        top = foot - up
        glow = i in (1, 3, 5)
        rect(px, top, pw, foot - top, "#e9dcb8" if glow else STONE, INK, 8)
        path(f"M{px + 18} {foot - 34} Q{px + pw / 2} {foot - 58} {px + pw - 18} {foot - 34} Z", INK, 1.5, DARK)
        ax, ay = px + pw / 2, top + 24
        if glow:
            path(f"M{ax} {ay + 34} L{ax} {ay}", GREEN, 5, head="go")
        else:
            path(f"M{ax} {ay - 10} L{ax} {ay + 20}", RED, 5, head="stop")
    line(x + 40, foot, x + w - 40, foot, INK, 3)
    line(x + 40, y + 92, x + w - 40, y + 92, INK, 3, "10 7")
    text(x + w - 44, y + 84, "2막으로", 16, DIM, anchor="end")
    step = pw + 10
    at = lambda i: x0 + i * step + pw / 2
    pawn(at(0) - 16, foot - 150, .95)
    pawn(at(1), foot - 250, .95)
    pawn(at(3) + 12, foot - 205, .95, "#c9d6ea")
    pawn(at(3) - 14, foot - 205, .95)
    pawn(at(6), foot - 160, .95, "#c9d6ea")
    path(f"M{at(1) + 16} {foot - 268} Q{at(2)} {foot - 300} {at(3) - 24} {foot - 248}", BLUE, 3, dash="8 6", head="way")
    path(f"M{at(3) + 28} {foot - 226} Q{at(4)} {foot - 306} {at(5) - 14} {foot - 250}", BLUE, 3, dash="8 6", head="way")
    notes(x + 28, y + h - 92, ["곡에 맞춰 파이프가 솟고 가라앉는다. 솟는 것을 타고 꼭대기에서 옆으로.",
                               "벽이 한숨에 못 오르는 높이라, 타지 않으면 못 넘는다.",
                               "· 늦으면 파이프째 가라앉아 제자리"])


def organ_trumpets(x, y, w, h):
    panel(x, y, w, h, "오르간 2막", "가로 나팔관 건너기", True)
    rect(x + 28, y + 62, w - 56, 342, "#e4e0d8", rx=6)
    for i in range(17):
        rect(x + 40 + i * 41, y + 74, 33, 318, "#d9d4ca", rx=5)
    text(x + 46, y + 96, "오르간 벽 (정면)", 15, DIM)
    # seen from the front: trumpets sticking out towards us as round mouths, a row that climbs
    pts = [(170, 348), (262, 318), (354, 288), (446, 258), (538, 228), (630, 198)]
    for i, (dx, dy) in enumerate(pts):
        cx, cy = x + dx, y + dy
        loud, warn = i == 3, i == 4
        if loud:
            path(f"M{cx - 34} {cy - 24} L{cx - 60} {cy - 130} L{cx + 60} {cy - 130} L{cx + 34} {cy - 24} Z", "none", 0, "#f3c9c4")
            pawn(cx + 6, cy - 98, .95, lean=38)
        add(f'<ellipse cx="{cx}" cy="{cy}" rx="38" ry="26" fill="{"#e6a29b" if loud else "#f2d694" if warn else STONE}" stroke="{INK}" stroke-width="2"/>')
        add(f'<ellipse cx="{cx}" cy="{cy + 3}" rx="22" ry="13" fill="{INK}" opacity=".55"/>')
    pawn(x + pts[1][0], y + pts[1][1] - 24, .95)
    pawn(x + pts[2][0] - 8, y + pts[2][1] - 24, .95)
    pawn(x + pts[2][0] + 14, y + pts[2][1] - 24, .95, "#c9d6ea")
    path(f"M{x + 214} {y + 386} L{x + 664} {y + 240}", BLUE, 3, dash="8 6", head="way")
    text(x + 446, y + 118, "빵—", 19, RED, True, "middle")
    text(x + 538, y + 186, "떨리면 곧 분다", 15, "#8a5f10", True, "middle")
    notes(x + 28, y + h - 92, ["벽에서 수평으로 뻗은 나팔관 위를 뛰어 건넌다. 발밑은 신랑 바닥까지 허공.",
                               "차례가 온 나팔은 떨다가 불어, 위에 선 폰을 날린다.",
                               "· 스페인 성당 오르간에 진짜로 있는 '가로 나팔'"])


# ---------------------------------------------------------------- the last course
def censers(x, y, w, h):
    panel(x, y, w, h, "가", "향로 공중그네", True)
    span, n, r, gap, chain = 32.5, 3, 1.4, .6, 14.0
    swing = (span - 1.5 - 2 * r * n - gap * (n + 1)) / (2 * n)
    k = (w - 60) / (span + 5)
    base, x0 = y + 384, x + 30 + 2.5 * k
    rise = 2.2 * k / span
    rect(x + 14, base, x0 - x - 14 + .75 * k, 34, STONE, INK)
    ex = x0 + (span - .75) * k
    rect(ex, base - rise * span, x + w - 14 - ex, 34 + rise * span, STONE, INK)
    text(x + 20, base - 44, "종탑 입구", 14, DIM)
    text(x + w - 18, base - 72, "제단", 14, DIM, anchor="end")
    for i in range(n):
        mid = .75 + gap + r + swing + i * (2 * swing + 2 * r + gap)
        side = 1 if i % 2 == 0 else -1
        px, top = x0 + mid * k, y + 74
        yy = base - rise * mid - 4
        for s, faint in ((-side, True), (side, False)):
            cx = px + s * swing * k
            o = ' opacity=".28"' if faint else ""
            add(f"<g{o}>")
            line(px, top, cx, yy - 62, INK, 2)
            path(f"M{cx - r * k} {yy} L{cx} {yy - 62} L{cx + r * k} {yy}", INK, 1.6)
            path(f"M{cx - r * k} {yy} L{cx + r * k} {yy} Q{cx + r * k * .8} {yy + 34} {cx} {yy + 36} Q{cx - r * k * .8} {yy + 34} {cx - r * k} {yy} Z", INK, 2, GOLD)
            add("</g>")
        line(px - 26, top, px + 26, top, INK, 5)
    c1 = x0 + (.75 + gap + r + 2 * swing) * k
    b1 = base - rise * (.75 + gap + r + 2 * swing) - 4
    pawn(c1 - 12, b1, .85)
    pawn(c1 + 12, b1, .85, "#c9d6ea")
    c2 = c1 + (2 * r + gap) * k
    path(f"M{c1 + 20} {b1 - 34} Q{(c1 + c2) / 2 + 8} {b1 - 78} {c2 - 2} {b1 - 14}", BLUE, 3, head="way")
    pawn(x + 34, base, .85)
    pawn(x + 62, base, .85, "#c9d6ea")
    notes(x + 24, y + h - 104, ["거대한 향로 셋이 허공에서 엇갈려 흔들린다.",
                                "두 향로가 만나는 1.2초에 뛰어 갈아탄다.",
                                "접시는 네댓 명 자리 — 밀리면 떨어진다.",
                                "· 산티아고 대성당의 큰 향로가 본보기"])


def ropes(x, y, w, h):
    panel(x, y, w, h, "나", "종 줄 그네")
    base = y + 392
    rect(x + 14, base, 72, 34, STONE, INK)
    rect(x + w - 86, base - 40, 72, 74, STONE, INK)
    lean = [10, -9, 10]
    prev = None
    for i in range(3):
        px, top = x + 140 + i * 118, y + 78
        path(f"M{px - 30} {top + 48} Q{px - 26} {top + 6} {px} {top + 2} Q{px + 26} {top + 6} {px + 30} {top + 48} Z", INK, 2, GOLD)
        L = 236
        for s, faint in ((-1, True), (1, False)):
            a = math.radians(lean[i] * s)
            ex, ey = px + L * math.sin(a), top + 48 + L * math.cos(a) - 14
            add(f'<g opacity="{.25 if faint else 1}">')
            line(px, top + 48, ex, ey, "#8a5a2b", 5)
            add("</g>")
            if not faint:
                if i == 0:
                    pawn(ex + 2, ey + 26, .85, lean=-12)
                    pawn(ex - 4, ey + 58, .8, "#c9d6ea", lean=-14)
                    prev = (ex, ey)
                if i == 1:
                    path(f"M{prev[0] + 14} {prev[1] - 16} Q{(prev[0] + ex) / 2} {prev[1] - 62} {ex - 10} {ey - 26}", BLUE, 3, head="way")
    pawn(x + 46, base, .85)
    notes(x + 24, y + h - 104, ["진짜·가짜를 없애고, 모든 줄이 늘 흔들린다.",
                                "매달려 흔들리다 놓아 다음 줄을 잡는다.",
                                "앞사람 다리를 잡고 같이 매달릴 수 있다.",
                                "· 지금 종과 줄을 살려 공사가 가장 작다"])


def snuffers(x, y, w, h):
    panel(x, y, w, h, "다", "양초 숲과 촛불 끄개")
    base = y + 426
    hs = [70, 120, 92, 168, 214]
    for i, up in enumerate(hs):
        cx = x + 62 + i * 92
        rect(cx - 30, base - up, 60, up, "#efe6d2", INK, 7)
        if i in (1, 4):
            path(f"M{cx + 18} {base - up} q8 -14 0 -26 q-8 12 0 26", GOLD, 2, GOLD)
    cx = x + 62 + 2 * 92
    path(f"M{cx} {base - 300} L{cx} {base - 210}", INK, 4)
    path(f"M{cx - 36} {base - 146} L{cx} {base - 214} L{cx + 36} {base - 146} Z", INK, 2, DARK)
    path(f"M{cx + 50} {base - 210} L{cx + 50} {base - 158}", RED, 5, head="stop")
    pawn(cx, base - 92, .85)
    pawn(x + 62 + 3 * 92 - 8, base - 168, .85, "#c9d6ea")
    pawn(x + 62 + 3 * 92 + 12, base - 168, .85)
    path(f"M{x + 62 + 3 * 92 - 34} {base - 140} l0 34", RED, 4, head="stop")
    pawn(x + 62, base - 70, .85)
    notes(x + 24, y + h - 104, ["사람이 서면 양초가 녹아 가라앉는다.",
                                "그림자가 지면 끄개가 덮쳐 눌러 떨어뜨린다.",
                                "여럿이 설수록 빨리 녹아 서로 밀어낸다.",
                                "· 세례반의 접시 뛰기와 손맛이 겹친다"])


add(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {H}" width="{W}" height="{H}" font-family="Malgun Gothic, Noto Sans KR, sans-serif">')
add('<defs>' + "".join(f'<marker id="{i}" viewBox="0 0 10 10" refX="7" refY="5" markerWidth="{m}" markerHeight="{m}" orient="auto"><path d="M0 0 L10 5 L0 10 Z" fill="{c}"/></marker>'
                       for i, c, m in (("go", GREEN, 3.4), ("stop", RED, 3.4), ("way", BLUE, 5))) + '</defs>')
rect(0, 0, W, H, PALE)
text(40, 50, "왕실 예배당 — 오르간 벽과 마지막 코스 아이디어", 30, bold=True)
text(40, 82, "고르기 위한 스케치입니다. 파란 점선은 폰이 가는 길, 초록은 솟는 것, 빨강은 위험입니다. 아직 아무것도 짓지 않았습니다.", 17, DIM)
organ_ride(40, 104, 770, 530)
organ_trumpets(830, 104, 770, 530)
censers(40, 656, 507, 570)
ropes(566, 656, 507, 570)
snuffers(1093, 656, 507, 570)
add("</svg>")
open(sys.argv[1], "w", encoding="utf-8", newline="\n").write("\n".join(out) + "\n")
