"""The Royal Chapel, 2026-12-24: the ideas for the baptistery's way up on cards (R1131, proposal 3.15).

    python chapel_stair_ideas.py <pictures> <out.svg> [<folder for a card each>]

<pictures>: what chapel_stair_ideas_scenes.py rendered (for the SVG in Docs: wave 1200 750 80, go hide late 620 398 80,
stones bowls 780 400 80). The words and arrows are put on here; the numbers in them are chapel_stair_ideas_model.py's
(chapel_stair_ideas_numbers.txt). Sketches to choose from. The drawing itself is chapel_ideas_v5.py's.
"""
import importlib.util
import os

HERE = os.path.dirname(os.path.abspath(__file__))
_spec = importlib.util.spec_from_file_location("chapel_ideas_v5", os.path.join(HERE, "chapel_ideas_v5.py"))
C = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(C)
W, TOP, BLUE, RED, GREEN, GOLD, NAVY, INK, PAPER = C.W, C.TOP, C.BLUE, C.RED, C.GREEN, C.GOLD, C.NAVY, C.INK, C.PAPER
text, rect, way, note, Picture = C.text, C.rect, C.way, C.note, C.Picture


def fits(s, size, room):
    if C.wide(s, size) > room:
        raise SystemExit(f"too long by {C.wide(s, size) - room:.0f}: {s}")
    return s


def foot(y, h, rule, lines):
    for _, rest in lines:
        fits(rest, 27, W - 192 - 30)
    C.foot(y, h, rule, lines)


def card_wave(y):
    C.head(y, "매끈한 오르막", "촛농 물결 층계", "가 (권함)")
    high = 1000
    p = Picture("wave", 0, y + TOP, W, high)
    arc = p.row("jet")
    way(arc[:-1] + [p.at("jet11", 0, 10)], GREEN, 8, "20 16", "green")
    note(250, y + TOP + 640, ["천사 분수 지름길", "3.8초 만에 발코니로"], arc[7], GREEN, 27)
    note(845, y + TOP + 70, ["거대한 세례 초", "4.2초마다 끓어넘친다"], p.at("flame", 26, 10), GOLD, 28)
    note(1275, y + TOP + 505, ["거대한 조개 발판 다섯", "여기 서 있으면 물결이 갈라져 지나간다"], p.at("shell2", 40, 6), BLUE, 27)
    note(660, y + TOP + 800, ["물결에 걸리면 약 4 m", "쓸려 내려간다 (안 죽는다)"], p.at("swept", -10, 26), RED, 27)
    s = y + TOP + high
    pw, ph, gap, cap = 496, 318, 22, 122
    rect(0, s, W, ph + cap + 44, PAPER)
    said = (("go", "① 지나가면 달린다", ["한 칸은 넉넉하고, 두 칸은 질주해야", "아슬아슬하다. 욕심을 낼지 고른다."], BLUE),
            ("hide", "② 오면 조개 속으로", ["조개 등에 부딪혀 갈라진다. 두 명", "자리라 셋째는 밀어내야 들어간다."], BLUE),
            ("late", "③ 늦으면 쓸려 내려간다", ["조개 한 칸 남짓 되밀린다. 뒤따르던", "사람까지 볼링 핀처럼 쓰러진다."], RED))
    for i, (name, title, lines, colour) in enumerate(said):
        x = 34 + i * (pw + gap)
        q = Picture(name, x, s + 28, pw, ph, 14)
        if name == "go":
            way(q.row("to"), BLUE, 6, "13 9", "blue")
        if name == "late":
            way(q.row("down"), RED, 6, "13 9", "red")
        text(x + 4, s + 28 + ph + 40, title, 31, colour, True)
        for j, one in enumerate(lines):
            text(x + 4, s + 28 + ph + 78 + j * 34, fits(one, 26, pw), 26)
    f = s + ph + cap + 44
    foot(f, 268, "물결이 오면 조개 속, 지나가면 다음 조개로.", [
        ("신호", "불꽃이 커지고 초 꼭대기가 부풀면 1초 뒤 넘친다. 물결은 꼭대기부터 내려와 아래에서 훤히 보인다."),
        ("몸싸움", "물결이 오기 직전에 상대를 조개 밖으로 밀어내면 그 상대만 떠내려간다."),
        ("셈", "보통 19초 · 처음 하는 사람 25초 · 잘하면 10초 (지금 봇 8.6초). 분수로 건너뛰면 15초쯤 번다."),
    ])
    return f + 268 - y


def card_others(y):
    rect(0, y, W, TOP, NAVY)
    text(34, y + 64, "대신 고를 수 있는 안", 44, "#ffffff", True)
    pw, ph, gap = 780, 400, 26
    h = 2 * (ph + gap) + gap
    rect(0, y + TOP, W, h, PAPER)
    rows = (
        ("stones", "나  말씀 그대로: 흐르는 촛농 + 발판", ["촛농이 멈추지 않고 흐른다. 안 미끄러지는", "놋쇠 발판 여덟만 밟고 건너뛰며 오른다.", "헛디디면 두 칸쯤 떠내려간다."],
         "좋은 점: 규칙이 제일 단순하고 빨리 짓는다.", ["걸리는 점: 바로 앞 세례반도 발판 건너뛰기라 같은", "놀이가 이어진다. 보통 13초, 잘하면 8초라", "지름길 값도 작다."]),
        ("bowls", "다  촛농 없이: 조개 물받이", ["벽에 붙은 조개 여덟에 성수가 차오른다.", "가득 차면 기울어 쏟아지니 그 전에 위로 뛴다.", "쏟아지면 바로 아래 조개로 떨어진다."],
         "좋은 점: 세례당에 제일 어울리고, 물 높이가 시계다.", ["걸리는 점: 이것도 발판 건너뛰기다. 보통 13초인데", "처음 하는 사람은 자꾸 쏟아져 37초까지 걸린다."]),
    )
    room = W - 34 - pw - 34 - 24
    for i, (name, title, said, good, bad) in enumerate(rows):
        v = y + TOP + gap + i * (ph + gap)
        Picture(name, 34, v, pw, ph, 14)
        x = 34 + pw + 34
        text(x, v + 44, fits(title, 36, room), 36, NAVY, True)
        for j, s in enumerate(said):
            text(x, v + 96 + j * 38, fits(s, 28, room), 28)
        w = v + 96 + len(said) * 38 + 12
        text(x, w + 14, fits(good, 27, room), 27, GREEN, True)
        for j, s in enumerate(bad):
            text(x, w + 56 + j * 37, fits(s, 27, room), 27, RED, True)
    return TOP + h


if __name__ == "__main__":
    makers = (("wave", card_wave), ("others", card_others))
    if C.CARDS:
        for name, make in makers:
            C.out.clear()
            h = make(0)
            C.write(os.path.join(C.CARDS, f"card_{name}.svg"), h, list(C.out))
    C.out.clear()
    y = 0
    for _, make in makers:
        y += make(y) + 40
    text(34, y + 14, fits("2026-12-24 · R1131 제안서 3.15의 그림. 단순한 도형으로 그린 생각 그림이고 게임을 찍은 것이 아니다.", 24, W - 68), 24, C.DIM)
    text(34, y + 48, fits("숫자는 손으로 만든 모형의 셈이고 사람이 달려 본 것이 아니다.", 24, W - 68), 24, C.DIM)
    C.write(C.TARGET, y + 80, list(C.out))
