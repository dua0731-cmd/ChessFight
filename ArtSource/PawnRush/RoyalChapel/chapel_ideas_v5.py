"""The Royal Chapel, 2026-12-24: the fifth round of ideas on cards (R1131, proposal 3.14).

    python chapel_ideas_v5.py <pictures> <out.svg> [<folder for a card each>]

<pictures>: what chapel_ideas_v5_scenes.py rendered (<scene>.jpg, <scene>.json; for the SVG in Docs: 1200 615 80). The words, arrows and the reckoned path are
put on here; the numbers in them are chapel_ideas_v5_model.py's (chapel_ideas_v5_numbers.txt). Sketches to choose from.
"""
import base64
import json
import os
import sys

PICTURES, TARGET = sys.argv[1], sys.argv[2]
CARDS = sys.argv[3] if len(sys.argv) > 3 else None
W, PW, PH, TOP = 1600, 1600, 820, 96
INK, DIM, NAVY, PAPER = "#2b2723", "#6b645c", "#2f3f74", "#fbf8f2"
BLUE, RED, GREEN, GOLD = "#1f56d0", "#d23a28", "#1f8a50", "#c9821a"
FONT = "'Malgun Gothic','Noto Sans KR',sans-serif"
out = []


def add(s):
    out.append(s)


def wide(s, size):
    return sum(size * (.97 if ord(c) > 0x2e80 or c in "→①②③④⑤⑥⑦" else .34 if c in " .,:·'()" else .58) for c in s)


def text(x, y, s, size=28, fill=INK, bold=False, anchor="start", halo=None):
    extra = f' paint-order="stroke" stroke="{halo}" stroke-width="{size * .24:.1f}" stroke-linejoin="round"' if halo else ""
    add(f'<text x="{x:.1f}" y="{y:.1f}" font-size="{size}" fill="{fill}" text-anchor="{anchor}"{" font-weight=\"700\"" if bold else ""}{extra}>{s}</text>')


def rect(x, y, w, h, fill, stroke="none", rx=0, sw=2.0, op=1.0):
    add(f'<rect x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="{h:.1f}" rx="{rx}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" opacity="{op}"/>')


def path(d, stroke, sw, dash="", head="", op=1.0):
    add(f'<path d="{d}" fill="none" stroke="{stroke}" stroke-width="{sw}" stroke-linecap="round" stroke-linejoin="round" opacity="{op}"{f" stroke-dasharray=\"{dash}\"" if dash else ""}{f" marker-end=\"url(#{head})\"" if head else ""}/>')


def curve(points):
    """A smooth way through the points (Catmull-Rom)."""
    d = f"M{points[0][0]:.1f} {points[0][1]:.1f}"
    for i in range(len(points) - 1):
        a, b, c, e = points[max(0, i - 1)], points[i], points[i + 1], points[min(len(points) - 1, i + 2)]
        d += f" C{b[0] + (c[0] - a[0]) / 6:.1f} {b[1] + (c[1] - a[1]) / 6:.1f} {c[0] - (e[0] - b[0]) / 6:.1f} {c[1] - (e[1] - b[1]) / 6:.1f} {c[0]:.1f} {c[1]:.1f}"
    return d


def way(points, colour, sw=7, dash="20 14", head=None):
    d = curve(points)
    path(d, "#ffffff", sw + 7, op=.9)
    path(d, colour, sw, dash, head or "")


def note(x, y, s, to=None, colour=INK, size=27, anchor="middle"):
    """A label on the picture, its middle (or its left / right end) at (x, y), a line from it to what it names."""
    rows = s if isinstance(s, (list, tuple)) else [s]
    w, h = max(wide(r, size) for r in rows) + 34, len(rows) * size * 1.28 + 18
    x0 = x - w / 2 if anchor == "middle" else x if anchor == "start" else x - w
    if to:
        cx, cy = min(max(to[0], x0 + 16), x0 + w - 16), y + (h / 2 if to[1] > y else -h / 2)
        path(f"M{cx:.1f} {cy:.1f} L{to[0]:.1f} {to[1]:.1f}", "#ffffff", 8, op=.9)
        path(f"M{cx:.1f} {cy:.1f} L{to[0]:.1f} {to[1]:.1f}", colour, 3.5)
        add(f'<circle cx="{to[0]:.1f}" cy="{to[1]:.1f}" r="7" fill="{colour}" stroke="#fff" stroke-width="3"/>')
    rect(x0, y - h / 2, w, h, "#ffffff", colour, 12, 3, .96)
    for i, r in enumerate(rows):
        text(x0 + w / 2, y - h / 2 + 9 + size * (1.0 + i * 1.28), r, size, colour, True, "middle")


def burst(x, y, r, s, size, fill="#ffe14a"):
    pts = []
    import math
    for i in range(24):
        q = r if i % 2 == 0 else r * .66
        a = math.pi * i / 12
        pts.append(f"{x + q * math.sin(a):.1f},{y - q * .8 * math.cos(a):.1f}")
    add(f'<polygon points="{" ".join(pts)}" fill="{fill}" stroke="{RED}" stroke-width="4" stroke-linejoin="round"/>')
    text(x, y + size * .36, s, size, RED, True, "middle")


class Picture:
    def __init__(self, name, x, y, w=PW, h=PH, rx=0):
        self.x, self.y, self.w, self.h = x, y, w, h
        with open(os.path.join(PICTURES, name + ".jpg"), "rb") as f:
            data = base64.b64encode(f.read()).decode()
        with open(os.path.join(PICTURES, name + ".json"), encoding="utf-8") as f:
            self.marks = json.load(f)
        clip = ""
        if rx:
            add(f'<clipPath id="{name}"><rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{rx}"/></clipPath>')
            clip = f' clip-path="url(#{name})"'
        add(f'<image x="{x}" y="{y}" width="{w}" height="{h}" preserveAspectRatio="xMidYMid slice" href="data:image/jpeg;base64,{data}"{clip}/>')

    def at(self, mark, dx=0.0, dy=0.0):
        u, v, _ = self.marks[mark]
        return self.x + u * self.w + dx, self.y + v * self.h + dy

    def row(self, start, last=None):
        names = sorted(m for m in self.marks if m.startswith(start) and m[len(start):].isdigit())
        return [self.at(m) for m in names]


def head(y, was, now, tag):
    rect(0, y, W, TOP, NAVY)
    text(34, y + 64, tag, 44, "#ffd66b", True)
    x = 34 + wide(tag, 44) + 24
    text(x, y + 63, was, 34, "#c5cde6")
    x += wide(was, 34) + 16
    text(x, y + 63, "→", 34, "#c5cde6")
    text(x + 54, y + 64, now, 44, "#ffffff", True)


def foot(y, h, rule, lines):
    rect(0, y, W, h, PAPER)
    rect(34, y + 28, 92, 46, GOLD, rx=10)
    text(80, y + 61, "규칙", 28, "#fff", True, "middle")
    text(146, y + 62, rule, 32, INK, True)
    for i, s in enumerate(lines):
        key, rest = s
        text(40, y + 118 + i * 44, key, 27, NAVY, True)
        text(40 + 152, y + 118 + i * 44, rest, 27, INK)


# ---------------------------------------------------------------- the three
def card_slide(y):
    head(y, "촛농 미끄럼길", "봉헌초 핀볼", "③")
    p = Picture("pinball", 0, y + TOP)
    pts = p.row("way")
    first = min(range(len(pts)), key=lambda i: abs(i - 3))
    way(pts[first:] + [p.at("way_end")], BLUE, 8, "22 16", "blue")
    for n in range(3):
        burst(*p.at(f"hit{n}"), 46 - n * 9, "퉁!", 25 - n * 4)
    note(1254, y + TOP + 616, "초가 빠진 자리: 빠지면 맨 위에서 다시", p.at("hole", 6, 12), RED, 27)
    note(300, y + TOP + 214, "유리 초: 맞은 쪽 옆으로 튕긴다", (372, y + TOP + 372), BLUE, 27)
    foot(y + TOP + PH, 268, "초에 맞으면 맞은 쪽 옆으로 튕겨 내려간다. 빠진 자리만 조심.", [
        ("미끄럼", "다이빙은 그대로 제일 빠르다. 다만 바닥까지 곧게 뚫린 줄이 없어, 어느 초의 왼쪽 · 오른쪽을 맞을지 고른다."),
        ("몸싸움", "태클로 상대를 초에 부딪치게 하거나 빠진 자리로 튕겨 보낸다."),
        ("셈", "지금 약 3초, 만나는 것 없음 → 4 ~ 5초, 세 번쯤 튕김. 그냥 다이빙하면 열에 서넛, 보고 고르면 두셋이 빠진다."),
    ])
    return TOP + PH + 268


def card_organ(y):
    head(y, "솟는 파이프 (나무 상자)", "거대한 건반 세 단", "④ 오르간 1막")
    p = Picture("organ", 0, y + TOP)
    for m in ("note0", "note1"):
        a = p.at(m, 0, 24)
        b = p.at(m, 0, -84)
        path(f"M{a[0]:.1f} {a[1]:.1f} L{b[0]:.1f} {b[1]:.1f}", "#ffffff", 18, op=.95)
        path(f"M{a[0]:.1f} {a[1]:.1f} L{b[0]:.1f} {b[1]:.1f}", GREEN, 10, "", "green")
    x, v = p.at("lit")
    for dx, dy in ((-190, -8), (62, -26)):
        text(x + dx, v + dy, "♪", 62, GREEN, True, "middle", "#ffffff")
    note(500, y + TOP + 742, ["소리 나는 건반이 내려왔다", "올라타면 위 단으로"], p.at("down", -14, -14), GREEN, 27)
    note(1325, y + TOP + 236, "주황: 다음에 내려올 건반", p.at("next", 24, 0), GOLD, 27)
    note(1370, y + TOP + 60, "초록 파이프: 지금 울리는 음", p.at("lit", 12, 30), GREEN, 27)
    note(250, y + TOP + 430, "2막 나팔은 그대로", p.at("trumpet", -10, 40), NAVY, 27)
    foot(y + TOP + PH, 268, "소리 나는 건반은 아래 단까지 내려온다. 그때 올라타면 위 단으로 올려 준다.", [
        ("보이는 것", "흰 · 검은 건반과 손잡이, 은빛 파이프, 나팔이 한 몸이다. 소리 나는 건반의 파이프에도 불이 들어온다."),
        ("몸싸움", "건반 하나에 두셋이 겨우 선다. 밀려도 한 단 아래로 떨어질 뿐이라 바로 다시 붙는다."),
        ("셈", "위로 갈수록 곡이 빨라진다: 내려와 있는 시간 1.6 → 1.15 → 0.8초. 세 단에 9초쯤, 놓치면 다음 음까지 2초 안팎."),
    ])
    return TOP + PH + 268


def card_cradle(y):
    head(y, "향로 공중그네", "향로 요람", "⑥")
    p = Picture("cradle", 0, y + TOP)
    a = p.row("in")
    way(a[1:][::-1], BLUE, 7, "18 14", "blue")
    b = p.row("out")
    way(b[1:], BLUE, 7, "18 14", "blue")
    burst(*p.at("hit", 0, 34), 66, "딱!", 40)
    x, v = p.at("last")
    note(300, y + TOP + 640, ["① 회랑으로 온 첫 향로에", "올라타고 들어간다"], (a[5][0], a[5][1] + 8), BLUE, 27)
    note(800, y + TOP + 700, ["② '딱!' 하는 순간 다 같이 뛴다", "발이 붙어 있으면 튕겨 떨어진다"], p.at("off", -4, 20), RED, 27)
    note(1310, y + TOP + 640, ["③ 반대쪽 끝 향로가 튀어 나간다", "타고 가서 제단으로 뛰어내린다"], (b[5][0], b[5][1] + 8), BLUE, 27)
    foot(y + TOP + PH, 268, "쇠구슬 장난감(뉴턴의 요람)처럼, 한쪽 끝이 부딪치면 반대쪽 끝이 튀어 나간다.", [
        ("향로 모습", "둥근 은그릇, 구멍마다 비치는 숯불, 사슬에 들린 뚜껑, 한 고리에 모이는 사슬, 연기 꼬리. 폰은 숯불 둘레에 선다."),
        ("몸싸움", "뛰려는 상대를 붙잡으면 그 상대만 '딱'에 떨어진다. 끝 향로는 두셋 자리라 자리다툼이 난다."),
        ("셈", "3.5초마다 '딱'. 가운데 다섯 개(15 m)를 두 박자 안에 건너야 해서 지금처럼 접시에 서서 쉴 수가 없다."),
    ])
    return TOP + PH + 268


def card_others(y):
    rect(0, y, W, TOP, NAVY)
    text(34, y + 64, "대신 고를 수 있는 안", 44, "#ffffff", True)
    pw, ph, gap = 780, 400, 26
    h = 3 * (ph + gap) + gap
    rect(0, y + TOP, W, h, PAPER)
    rows = (
        ("ski", "③-나  촛농 스키점프", ["미끄럼길이 중간에 끊긴다. 미끄러진 속도로만", "건널 수 있고(틈 5.5 m), 사슬에 매달린 아랫길이", "좌우로 흔들려 출발할 때를 골라야 한다."],
         "좋은 점: 미끄럼이 꼭 필요한 기술이 된다.", ["걸리는 점: 3 ~ 4초로 여전히 짧고, 한 명씩", "날아가서 몸싸움이 적다."]),
        ("pipes", "④-나  지금 장치에 겉모습만", ["나무 상자를 입이 달린 둥근 은빛 파이프로 바꾼다.", "규칙은 지금 그대로다."],
         "좋은 점: 가장 빨리 고칠 수 있다.", ["걸리는 점: 파이프인 줄은 알아도 '파이프가 왜", "오르내리지?'는 그대로 남는다."]),
        ("ship", "⑥-나  거대한 향로 하나", ["지름 6 m가 넘는 향로에 두 팀이 같이 타고 허공을", "가른다. 끝으로 갈수록 기울어 사슬(넷)을 잡아야", "버틴다. 9초에 한 번 오간다."],
         "좋은 점: 그림이 제일 크고 향로가 제일 잘 보인다.", ["걸리는 점: 혼자면 두 번 뛰면 끝이라 쉽다. 빠르게", "도는 갑판에 폰을 세우는 것이 기술로 가장 불안하다."]),
    )
    for i, (name, title, said, good, bad) in enumerate(rows):
        v = y + TOP + gap + i * (ph + gap)
        p = Picture(name, 34, v, pw, ph, 14)
        if name == "ski":
            way(p.row("fly"), BLUE, 6, "14 10", "blue")
        if name == "ship":
            way(p.row("arc"), BLUE, 6, "14 10")
        x = 34 + pw + 34
        text(x, v + 46, title, 36, NAVY, True)
        for j, s in enumerate(said):
            text(x, v + 98 + j * 39, s, 28)
        w = v + 98 + len(said) * 39 + 14
        text(x, w + 14, good, 27, GREEN, True)
        for j, s in enumerate(bad):
            text(x, w + 58 + j * 38, s, 27, RED, True)
    return TOP + h


def heads():
    s = "<defs>"
    for name, c in (("blue", BLUE), ("green", GREEN), ("red", RED)):
        s += f'<marker id="{name}" viewBox="0 0 10 10" refX="6" refY="5" markerWidth="4.6" markerHeight="4.6" orient="auto-start-reverse" markerUnits="strokeWidth"><path d="M0 0 L10 5 L0 10 z" fill="{c}" stroke="#fff" stroke-width=".8"/></marker>'
    return s + "</defs>"


def write(target, height, body):
    svg = f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{height}" viewBox="0 0 {W} {height}" font-family="{FONT}">{heads()}<rect width="{W}" height="{height}" fill="{PAPER}"/>' + "\n".join(body) + "</svg>\n"
    with open(target, "w", encoding="utf-8", newline="\n") as f:
        f.write(svg)
    print(os.path.basename(target), W, height, f"{len(svg) // 1024} KB")


MAKERS = (("slide", card_slide), ("organ", card_organ), ("cradle", card_cradle), ("others", card_others))
if __name__ == "__main__":            # chapel_stair_ideas.py borrows the drawing above
    if CARDS:
        for name, make in MAKERS:
            out.clear()
            h = make(0)
            write(os.path.join(CARDS, f"card_{name}.svg"), h, list(out))
    out.clear()
    y = 0
    for i, (_, make) in enumerate(MAKERS):
        y += make(y) + 40
    FOOT = "2026-12-24 · R1131 제안서 3.14의 그림. 단순한 도형으로 그린 생각 그림이고 게임을 찍은 것이 아니다. 숫자는 손으로 만든 모형의 셈이고 사람이 달려 본 것이 아니다."
    text(34, y + 14, FOOT, 24, DIM)
    write(TARGET, y + 50, list(out))
