"""R1055 focus sheets: an easy version only where the beat stays hard once its obstacle is gone.

The user (12-12): "대계단의 계단처럼 장애물만 없으면 쉽게 건널 수 있는 구간은 굳이 추가적으로 다리를 놓거나 하지 않아도 돼.
배 다리처럼 장애물이 멈춘다고 해서 쉽게 건너지 못하는 곳들을 위주로 기획하면 돼."

Each section sheet starts with a table of every beat - what is left once the obstacle is gone, and whether the beat keeps
today's relief (the obstacle goes away, nothing is laid on top) or gets an easy version - then the cards of the beats that
get one, taken from the R1050 sheets (relief_beats_*.py; the carriage yard loft card is redrawn without the sack slide).

Usage: python3 -I relief_focus.py <out folder>   (writes R1055_ReliefFocus_<Section>.svg)
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from relief_kit import *   # noqa: E402,F403
import relief_beats_banquet as banquet   # noqa: E402
import relief_beats_carriageyard as yard   # noqa: E402
import relief_beats_garden as garden   # noqa: E402
import relief_beats_stairhall as hall   # noqa: E402

QUOTE = ["사용자(12-12): \"대계단의 계단처럼 장애물만 없으면 쉽게 건널 수 있는 구간은 굳이 추가적으로 다리를 놓거나 하지 않아도 돼.",
         "배 다리처럼 장애물이 멈춘다고 해서 쉽게 건너지 못하는 곳들을 위주로 기획하면 돼.\""]

# (beat, name, device, "A" = stays as today / "B" = gets an easy version, what is left once the obstacle is gone, easy way)
SCOPE = {
    "garden": [
        ("①", "분수 광장", "회전 막대 5", "A", "평평한 광장", "지금처럼 막대가 사라짐"),
        ("②", "물기둥 수로길", "물기둥 8", "A", "평지와 9° 경사로", "지금처럼 물기둥이 사라짐"),
        ("③", "출렁 발판", "발판 8", "B", "물 틈 1.2 m × 9 · 발판끼리 0.25 m 턱", "연못지기의 연잎 징검길"),
        ("④", "동쪽 갑문", "수문 3 · 물살", "A", "평지", "지금처럼 수문 · 물살이 사라짐"),
        ("⑤", "로봇 팔 둑길", "팔 2", "A", "둑길", "지금처럼 팔이 사라짐"),
        ("⑥", "보트 건너기", "보트 8", "B", "물 15.6 m (배는 줄마다 흩어져 있음)", "뱃사공의 배다리"),
        ("⑦", "성문", "없음", "A", "내려가는 계단 4단", "그대로"),
    ],
    "yard": [
        ("①", "짐마차 마당", "마차 5", "A", "평지", "지금처럼 마차가 사라짐"),
        ("②", "거대 물레방아 길", "바퀴", "B", "나무 길 둘이 3.4 m 끊긴 채 (물)", "바퀴가 서고 길 끝 디딤판이 내려옴"),
        ("③", "컨베이어", "벨트 · 짐", "A", "평지", "지금처럼 벨트 · 짐이 사라짐"),
        ("④", "짐더미 줄 1 · 2", "움직이는 빈칸", "A", "평지", "지금처럼 짐더미가 사라짐"),
        ("⑤", "목재 크레인 마당", "크레인 2", "A", "평지", "지금처럼 크레인이 사라짐"),
        ("⑥", "다락 승강대", "승강대 2쌍", "B", "다락 2.4 m 벽", "승강대지기가 판을 오래 세워 둠"),
        ("⑦", "하역장", "궤짝", "A", "평지", "지금처럼 궤짝이 사라짐"),
        ("⑧", "세로 물레방아 · 절벽", "날개 8", "B", "8 m 절벽", "물레방아지기의 바가지가 퍼 올림"),
        ("⑨", "최종 성문", "미는 문", "A", "성문 길", "지금처럼 문이 스스로 열림"),
    ],
    "hall": [
        ("①", "굴러떨어지는 대계단", "석상 · 카펫", "A", "걷는 비탈", "지금처럼 사라짐"),
        ("②", "중앙 계단참", "샹들리에 비", "A", "평지", "지금처럼 사라짐"),
        ("③", "휘어 오르는 계단", "망치 2", "A", "계단", "지금처럼 사라짐"),
        ("④", "떠 있는 돌", "돌 8", "B", "돌 사이 틈 0.8 ~ 1.1 m · 하나 걸러 출렁임", "의전관의 돌길 (작은 돌이 틈을 메움)"),
        ("⑤", "점프대와 다이빙 틈", "점프대 · 틈 2", "B", "2.5 m 위 착지대 · 틈 3.0 ~ 3.8 m", "저절로 튀는 금 점프대"),
        ("⑥", "바람 길", "바람 구멍 2", "A", "길", "지금처럼 사라짐"),
        ("⑦", "떨어지는 체스 말", "말 2", "A", "계단", "지금처럼 사라짐"),
        ("⑧", "유리 징검다리", "유리 14장", "B", "전부 버텨도 줄 사이 틈 1.05 m", "금빛 유리가 펼쳐져 틈이 닫힘"),
        ("⑨", "왕실 발코니", "기사 2 · 시계 문", "A", "평지", "지금처럼 기사와 문이 사라짐"),
    ],
    "banquet": [
        ("①", "접시 오르는 구간", "웨이터 행렬", "B", "조리대 → 식탁 2 m 높이", "웨이터가 쟁반에 태워 식탁까지"),
        ("②", "식탁보 빼는 구간", "마술사", "A", "식탁 위", "지금처럼 마술이 멈춤"),
        ("③", "은 뚜껑 승강기", "승강기 2", "B", "식탁 → 단 6 m", "뚜껑 시종이 뚜껑을 오래 들어 줌"),
        ("④", "왈츠", "여왕 일곱 쌍", "B", "단 → 단상 사이 무도장 허공", "왈츠가 한 박자 멈춰 태워 줌"),
        ("⑤", "팀파니", "북 2", "B", "무대 → 뷔페 사이 허공", "연주자가 받아 쿠션으로 보냄"),
        ("⑥", "초콜릿 분수", "분수 · 사다리", "B", "뷔페 7.4 m → 다락 20 m (분수 벽 · 사다리)", "파티시에의 웨이퍼 나선 계단"),
        ("⑦", "샹들리에", "샹들리에 10", "B", "다락 → 발코니 사이 허공", "램프지기가 샹들리에를 매어 줌"),
    ],
}


def c6_easy_drop(mk, box):
    """Carriage yard loft (R1055): the lifts dwell longer; leaving the loft is the normal course's drop at its north end."""
    p = yard.c6_base(mk)
    yard.plate(p, 0, "#cfe9d3", 1.2)
    yard.plate(p, 2.4)
    p.lamp(110.6, .8, GREEN, 4)
    p.line([(103.4, .12), (111.4, .12), (111.4, 2.52), (116.4, 2.52)], GREEN, 2.2)
    p.arc((116.6, 2.6), (118.6, .16), .3, GREEN, 2.0, dash="5 3", arrow="green")
    p.line([(118.9, .16), (124.6, .16)], GREEN, 2.2, arrow="green")
    p.pawn(112.6, 0, yard.EASY_PAWN)
    p.figure(107.6, 0, 1.9, "#6b8f4e", label="승강대지기", label_color=GOLD)
    p.text(106.4, 5.6, "판이 바닥 · 위에서 4초씩 머묾 —", 11, GOLD, weight="bold")
    p.text(106.4, 4.8, "짝 중 하나는 늘 바닥 (1.5초 안에 옴)", 11, GOLD, weight="bold")
    p.text(119.6, 5.0, "북쪽 끝에서 내려섬", 10.5, GREEN, weight="bold")
    p.text(119.6, 4.3, "(2.4 m · 보통 판 그대로)", 9.5, GREY)


YARD_LOFT = ("⑥", "다락 승강대 · 다락", "옆에서 본 그림 (북쪽이 오른쪽)", yard.c6_now, c6_easy_drop, [
    ("쉬운 판", "승강대지기가 판을 오래 세워 둔다", GREEN),
    ("누가", "승강대지기 — 판이 바닥 · 위에서 4초씩 머묾(지금 2.2초). 짝이 반 박자", GOLD),
    ("", "어긋나 한 판은 늘 바닥에 있거나 1.5초 안에 옴", ""),
    ("하는 것", "판에 올라서 있으면 다락으로 실려 감 → 다락 북쪽 끝에서 내려섬", GREEN),
    ("", "(2.4 m — 보통 판도 여기서 뛰어내림, 따로 놓는 것 없음)", ""),
    ("코스 중이던 사람", "판 위 → 그대로 실려 감 · 다락 위 → 그대로 북쪽 끝으로", ORANGE),
    ("열릴 때", "경고 5초 동안 판의 등불이 초록으로 오래 켜짐", GREY),
    ("없애는 것", "지금 쉬운 길의 창고 경사로 · 다락 건넘 · 다락 북쪽 경사로", GREY),
    ("R1050과 다른 점", "다락 끝의 자루 미끄럼판을 뺌 — 내려서는 것은 장애물이 아님", GREY),
])


def pick(module, nums, replace=None):
    replace = replace or {}
    out = []
    for c in module.CARDS:
        if c[0] in nums:
            out.append(replace.get(c[0], c))
    return out


def yard_wheel():
    c = next(c for c in yard.CARDS if c[0] == "②")
    lines = [(lb, t.replace(" (이 비트만 장치가 섬 — 물음 3)", ""), col) for lb, t, col in c[5]]
    return c[:5] + (lines,)


SHEETS = [
    ("RoyalWaterGarden", "왕실 수로 정원", "garden", pick(garden, ["③", "⑥"]),
     "걷기만으로 약 1분 40초 — 쉬운 판은 ③ 연잎 징검길 · ⑥ 배다리 둘",
     ["없애는 것: 지금 쉬운 길의 둑길(③, 발판 위에 얹은 다리)과 돌다리(⑥, 보트를 없애고 놓은 다리).",
      "나머지 비트는 지금처럼 장애물이 사라지고 그 길을 걷는다. 지름길(말뚝 · 연꽃 발판) · 체크포인트 그대로."]),
    ("RoyalCarriageYard", "왕실 마차뜰", "yard", pick(yard, ["②", "⑥", "⑧"], {"②": yard_wheel(), "⑥": YARD_LOFT}),
     "걷기만으로 약 1분 30초 — 쉬운 판은 ② 멈춘 물레방아와 디딤판 · ⑥ 오래 서는 승강대 · ⑧ 바가지 물레방아 셋",
     ["없애는 것: 물레방아 판자 둘(②), 창고 경사로 · 다락 건넘 · 다락 북쪽 경사로(⑥), 절벽 경사로(⑧).",
      "나머지는 지금처럼 장애물이 사라지고 성문은 스스로 열린다. 체크포인트는 그대로 쓰인다(지금은 경사로 밑에서 CP3이 안 잡힘)."]),
    ("GrandStairHall", "대계단 현관홀", "hall", pick(hall, ["④", "⑤", "⑧"]),
     "걷기만으로 약 1분 45초 — 쉬운 판은 ④ 돌길 · ⑤ 금 점프대 · ⑧ 금빛 유리 길 셋",
     ["없애는 것: 뜬 돌 위 덱(④), 점프대 경사로 · 다이빙 틈 덱 두 장(⑤), 유리 가운데 덱(⑧).",
      "나머지는 지금처럼 장애물이 사라진다 — R1050의 레드카펫 · 차양 · 램프지기 · 병풍 · 쇠사슬 · 의장대는 뺐다. 체크포인트 그대로."]),
    ("BanquetHall", "대연회장", "banquet", pick(banquet, ["①", "③", "④", "⑤", "⑥", "⑦"]),
     "걷기만으로 약 2분 40초(왕의 계단 지름길을 없앨 때 — 물음 1) — 쉬운 판은 여섯",
     ["없애는 것: 조리대 건널판(①), 식탁 건널판 · 단에 세워 둔 승강기(③), 왕의 계단(④ ~ ⑦을 건너뛰는 지름길 — 물음 1),",
      "뷔페 건널판 · 무대 계단(⑤), 다락 난간 넘기(⑥), 램프지기 보도(⑦). ② 식탁보는 지금처럼 마술이 멈춘다. 체크포인트는 원래 자리로."]),
]


def scope_table(sh, y, rows):
    x0, w = 20, sh.w - 40
    cols = [38, 262, 432, 812]
    row_h = 31
    h = 44 + row_h * len(rows) + 10
    sh.rect(x0, y, w, h, CARD, "#d9cdb6", 1.2, rx=10)
    for cx, label in zip(cols, ["비트", "장치", "장애물을 빼면 남는 것", "쉬운 길"]):
        sh.text(x0 + cx, y + 28, label, 13.5, GREY, weight="bold")
    yy = y + 42
    for num, name, device, group, left, easy in rows:
        hard = group == "B"
        if hard:
            sh.rect(x0 + 10, yy, w - 20, row_h - 4, "#eaf4e7", "#cfe3cc", 1, rx=6)
        col = DARK if hard else GREY
        sh.text(x0 + cols[0], yy + 20, f"{num} {name}", 14.5, col, weight="bold" if hard else "normal")
        sh.text(x0 + cols[1], yy + 20, device, 13.5, col)
        sh.text(x0 + cols[2], yy + 20, left, 13.5, RED if hard else GREY)
        chip, chip_col = ("쉬운 판", GREEN) if hard else ("그대로", LIGHT)
        sh.tag(x0 + cols[3], yy + 3, chip, chip_col, 12)
        sh.text(x0 + cols[3] + text_width(chip, 12) + 26, yy + 20, easy, 14, GREEN if hard else GREY,
                weight="bold" if hard else "normal")
        yy += row_h
    return y + h


def header(sh, title, time_line):
    sh.text(28, 46, f"{title} — 쉬운 길은 멈춰도 못 건너는 비트만 (R1055 기획안)", 27, DARK, weight="bold")
    sh.text(28, 78, QUOTE[0], 14.5, DARK)
    sh.text(28, 99, QUOTE[1], 14.5, DARK)
    sh.rich(28, 128, [("그대로", GREY, "bold"), (" = 지금처럼 장애물이 사라지고 그 길을 걷는다(덧놓는 것 없음)  ·  ", GREY, "normal"),
                      ("쉬운 판", GREEN, "bold"), (" = 아래 카드(R1050 안, 바뀐 곳은 카드에 적음)", GREY, "normal")], 14)
    sh.text(28, 158, time_line, 15, GREEN, weight="bold")


def footer(sh, y, lines):
    for i, s in enumerate(lines):
        sh.text(28, y + 22 + i * 22, s, 14, DARK)
    y2 = y + 22 + len(lines) * 22 + 4
    sh.text(28, y2, "움직임은 지금처럼 공유 시계와 쉬운 길이 열린 시각으로만 정한다(온라인에서 따로 보낼 것 없음).", 14, GREY)
    sh.text(28, y2 + 22, "그림은 개념도이고 숫자는 손계산이다. 아직 아무도 달려 보지 않았다.", 14, GREY)


def build(out_dir, name, title, key, cards, time_line, foot):
    head, gap = 176, 14
    probe = Sheet(W, 100)
    table_h = scope_table(probe, 0, SCOPE[key])
    heights = [card(probe, 0, *c) for c in cards]
    foot_h = 22 + len(foot) * 22 + 4 + 22 + 30
    sh = Sheet(W, int(head + table_h + gap + sum(heights) + gap * len(cards) + foot_h))
    header(sh, title, time_line)
    y = scope_table(sh, head, SCOPE[key]) + gap
    tops = []
    for c in cards:
        tops.append(round(y))
        y = card(sh, y, *c) + gap
    footer(sh, y, foot)
    path = os.path.join(out_dir, f"R1055_ReliefFocus_{name}.svg")
    sh.save(path)
    print(path, "cards at", tops, "height", sh.h)


def main(out_dir):
    for name, title, key, cards, time_line, foot in SHEETS:
        build(out_dir, name, title, key, cards, time_line, foot)


if __name__ == "__main__":
    main(sys.argv[1])
