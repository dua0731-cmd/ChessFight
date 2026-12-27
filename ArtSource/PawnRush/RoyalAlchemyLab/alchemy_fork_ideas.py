# Sketches for a new catch-up stretch (⑦) of 2-7 Royal Alchemy Lab (R1122). The grey box's forked pipes - four identical
# circles on the forked-pipe landing that teleport to the cooling tank or out of a wall outlet - were tried by the user
# (12-20): "갈래 관리 유저들 입장에서 해본 결과 뭘 해야 할 지 잘 모르고 무슨 목적인지 모를 것 같아 다른 제안 줘". Three
# candidates, each in three scenes (고른다 · 틀리면 · 남는 것), the follow-along numbers (skill catch-up.md) and the time
# an ordinary runner spends once everything is known. Sketches only: the places are the grey box's (RoyalAlchemyLabBuilder:
# the forked-pipe landing x -17 .. -2.5, z 51 .. 59 at 17.6 m; the cooling tank's lid round (14, 66), r 4.5; the
# receiving flask's landing x -6 .. 6, z 74 .. 80), the new numbers are rough and live in this one file. No piece and no
# person runs a device (user 12-16): visible machines only; steam and light are code.
#
#   python alchemy_fork_ideas.py [png folder]
#
# Writes Docs/PawnRush/Mockups/R1122_RoyalAlchemyLab_ForkIdeas.svg and alchemy_fork_ideas_numbers.txt here; with a folder,
# a PNG of the sheet there (to look at and send - not for the repo). Drawing helpers: alchemy_ideas.py.
import io
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import alchemy_ideas as ai  # noqa: E402

from alchemy_ideas import COL, INK, Svg, pawn, falling, steam, puff, floor_circle, frame, tag  # noqa: E402

OUT = os.path.join(ai.MOCKUPS, "R1122_RoyalAlchemyLab_ForkIdeas.svg")
OUT_NUM = os.path.join(HERE, "alchemy_fork_ideas_numbers.txt")

# ---------------------------------------------------------------- the numbers (one place)
LEAD = ai.LEAD                 # s, the lead followed through
RUN = ai.RUN                   # m/s
RESPAWN = 1.5                  # s, the store's kill volume
FALL = 1.6                     # s from a short throw's top to the store (falling 17.6 + 9 m is cut at 8 m: FallDistanceRespawn)
ROWS = [4, 3]                  # A and B: four on the forked-pipe landing, three on the tank's lid

# A: the pressure fork - four steam jumps, one has the pressure (as the grey box's ③ ⑤, every PULSE_A s together)
PULSE_A = 5.0
FLIGHT_A = 1.9                 # s on a full throw (~19 m across, 1.6 m over the lid at the top)
SHORT_A = 1.2                  # s of a short throw before it starts to fall into the store
WALK_BACK_A = 2.0              # s from checkpoint 10 to the circles
# B: the loose pipes - four copper pipes across the air, one sound; a loose one's middle joint swings down under a pawn
PIPE_B, PIPE_B2 = 14.0, 7.0    # m, landing -> tank lid, tank lid -> flask landing
LOOSE_AT = 0.65                # of the way: the joint that gives way (the whole body on it)
WALK_BACK_B = 1.5
# C: the ladle - one big copper ladle on the beak pipe's pulley, all aboard, a round trip every PERIOD_C s
PERIOD_C = 12.0
RIDE_C = 5.0                   # s landing -> tank -> flask, hanging


def follow(ms, c, lead=LEAD):
    gap, caught, lucky, mean = ai.follow_rows(ms, c, lead)
    return gap, caught, lucky, mean


def cost_a():
    # a short throw: up and falling SHORT_A + FALL, the store, back on the landing, to the circles, and the next pulse:
    # the next one comes PULSE_A after the throw, missed if not back by then - then one more.
    back = SHORT_A + FALL + RESPAWN + WALK_BACK_A
    return PULSE_A if back <= PULSE_A else 2 * PULSE_A


def cost_b():
    out = PIPE_B * LOOSE_AT / RUN
    return out + FALL + RESPAWN + WALK_BACK_B


def numbers():
    rows = []
    ca, cb = cost_a(), cost_b()
    ga = follow(ROWS, ca)
    gb = follow(ROWS, cb)
    loss_a = sum((m - 1) / 2.0 for m in ROWS) * ca
    loss_b = sum((m - 1) / 2.0 for m in ROWS) * cb
    # an ordinary runner once all is known: A waits for the pulse (half on average) twice and flies; B walks the pipes;
    # C waits for the ladle (half a period) and rides.
    known_a = 2 * (PULSE_A / 2 + FLIGHT_A) + 3.0
    known_b = (PIPE_B + PIPE_B2) / RUN + 3.0
    known_c = PERIOD_C / 2 + RIDE_C + 3.0
    rows.append("R1122 ⑦ new catch-up candidates (alchemy_fork_ideas.py, 2026-12-20) - rough, by hand; nobody has run them")
    rows.append("")
    rows.append("A pressure fork: one wrong costs %.1f s (short throw %.1f + fall %.1f + store %.1f + walk %.1f, then the next %d s pulse)"
                % (ca, SHORT_A, FALL, RESPAWN, WALK_BACK_A, PULSE_A))
    rows.append("  follow a %d s lead: out %.2f s ahead, caught %.0f %%, a lucky leader (no wrong) %.1f %%, mean wrongs %.2f; leader's own loss %.1f s"
                % (LEAD, ga[0], ga[1], ga[2], ga[3], loss_a))
    rows.append("  ordinary runner once known: %.1f s (two waits for the pulse, two throws, 3 s of walking)" % known_a)
    rows.append("B loose pipes: one wrong costs %.1f s (out %.1f m at %.1f m/s + fall %.1f + store %.1f + walk %.1f)"
                % (cb, PIPE_B * LOOSE_AT, RUN, FALL, RESPAWN, WALK_BACK_B))
    rows.append("  follow a %d s lead: out %.2f s ahead, caught %.0f %%, a lucky leader %.1f %%, mean wrongs %.2f; leader's own loss %.1f s"
                % (LEAD, gb[0], gb[1], gb[2], gb[3], loss_b))
    rows.append("  ordinary runner once known: %.1f s (%.0f + %.0f m of pipe, 3 s of walking)" % (known_b, PIPE_B, PIPE_B2))
    rows.append("C the ladle (no hidden answer): a ride every %.0f s - a %d s lead comes out 0 or %.0f s, %.0f s on average (it only cuts the gap)"
                % (PERIOD_C, LEAD, PERIOD_C, LEAD))
    rows.append("  ordinary runner: %.1f s (half a period's wait, the ride, 3 s of walking)" % known_c)
    rows.append("Grey box now (forked circles, teleports): one wrong 8 s -> 1.17 s ahead, caught 75 %")
    text = "\n".join(rows) + "\n"
    with io.open(OUT_NUM, "w", encoding="utf-8", newline="\r\n") as f:
        f.write(text)
    print(text)
    return dict(ca=ca, cb=cb, ga=ga, gb=gb, loss_a=loss_a, loss_b=loss_b, known_a=known_a, known_b=known_b, known_c=known_c)


# ---------------------------------------------------------------- pieces (side view; y grows down)
SW, SH = 262, 170


def landing(g, x0, x1, top):
    g.rect(x0, top, x1 - x0, 8, COL["stone"], INK, 1.0)


def tank(g, cx, top, half=34, h=60):
    g.rect(cx - half, top, 2 * half, h, COL["wood"], INK, 1.2)
    for k in range(3):
        g.line(cx - half, top + 14 + k * 16, cx + half, top + 14 + k * 16, COL["iron"], 2)
    g.ellipse(cx, top, half, 5, COL["stone"], INK, 1.0)


def gold_ring(g, cx, y, rx=16):
    g.ellipse(cx, y, rx, rx * 0.28, "none", COL["gold"], 2.6)


def store(g, x, y, w):
    g.rect(x, y, w, 10, COL["cellar"], INK, 0.8, op=0.8)
    tag(g, x + 4, y + 22, "저장고 (-9 m)", 8)


def arc(g, x1, y1, x2, y2, lift, colour, dash="3 4", arrow=True):
    mx, my = (x1 + x2) / 2.0, min(y1, y2) - lift
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (x1, y1, mx, my, x2, y2), "none", colour, 2.0, dash, arrow)


def burst_pipe(g, x, y):
    g.line(x, y, x, y - 40, COL["copper"], 5)
    g.circle(x, y - 22, 5, COL["soot"], INK, 0.8)
    steam(g, x + 3, y - 34, 22, 9, 0.85)


def gold_pipe(g, x, y):
    g.line(x, y, x, y - 40, COL["copper"], 5)
    g.circle(x, y - 22, 4, COL["gold"], INK, 0.8)


def pad(g, x, y, state="plain"):
    if state == "soot":
        floor_circle(g, x, y, 13, soot=True)
    elif state == "gold":
        g.ellipse(x, y, 13, 13 * 0.28, "#fff2c8", COL["gold"], 2.6)
    else:
        floor_circle(g, x, y, 13, lit=True)


# ---------------------------------------------------------------- A: the pressure fork
def a1(g, x, y):
    frame(g, x, y, "A-1 고른다: 원 넷, 증기가 센 원은 하나", SW, SH)
    top = y + 112
    landing(g, x + 8, x + 118, top)
    for i, px in enumerate((24, 50, 76, 102)):
        pad(g, x + px, top)
        g.line(x + px, top - 2, x + px, y + 30, COL["copper"], 2.4)
    pawn(g, x + 30, top, 0.9)
    pawn(g, x + 58, top, 0.9, "b")
    pawn(g, x + 112, top, 0.9)
    tank(g, x + 212, top - 6)
    gold_ring(g, x + 212, top - 6)
    arc(g, x + 76, top - 6, x + 206, top - 12, 46, COL["gold"], "2 5")
    tag(g, x + 150, y + 36, "냉각 통 — 금 고리로", 9, COL["note"], True)
    tag(g, x + 10, y + SH - 12, "5초마다 넷이 같이 '펑' · 겉모습 · 소리 같음", 8)


def a2(g, x, y):
    frame(g, x, y, "A-2 틀리면: 약한 원은 반만 튕긴다", SW, SH)
    top = y + 80
    landing(g, x + 8, x + 100, top)
    for px in (24, 50, 76):
        pad(g, x + px, top)
    burst_pipe(g, x + 50, top - 2)
    tank(g, x + 214, top - 6, 30, 70)
    gold_ring(g, x + 214, top - 6, 14)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (x + 50, top - 6, x + 105, top - 56, x + 140, top + 60), "none", COL["red"], 2.0, "3 4", True)
    falling(g, x + 140, top + 20, "w")
    store(g, x + 100, y + SH - 34, 140)
    tag(g, x + 104, y + 30, "통 앞 허공에서 꺾여 저장고로", 8, COL["red"])
    tag(g, x + 104, y + 42, "→ 갈래 관 판의 체크포인트(약 %.0f초)" % cost_a(), 8, COL["red"])


def a3(g, x, y):
    frame(g, x, y, "A-3 남는 것: 그을린 관 · 금빛 원", SW, SH)
    top = y + 112
    landing(g, x + 8, x + 150, top)
    states = ("soot", "plain", "gold", "soot")
    for (px, st) in zip((26, 60, 94, 128), states):
        pad(g, x + px, top, st)
        if st == "soot":
            burst_pipe(g, x + px, top - 2)
        elif st == "gold":
            gold_pipe(g, x + px, top - 2)
        else:
            g.line(x + px, top - 2, x + px, top - 42, COL["copper"], 5)
    pawn(g, x + 88, top, 0.9, "b")
    pawn(g, x + 100, top, 0.9)
    tag(g, x + 160, y + 60, "판 내내 남는다:", 8, COL["note"], True)
    tag(g, x + 160, y + 74, "터진 관 = 약한 원", 8)
    tag(g, x + 160, y + 88, "금빛 테 = 센 원", 8)
    tag(g, x + 10, y + SH - 12, "뒷사람은 금빛 원에 서서 기다렸다 같이 '펑'", 8)


# ---------------------------------------------------------------- B: the loose pipes
def b1(g, x, y):
    frame(g, x, y, "B-1 고른다: 관 넷, 버티는 관은 하나", SW, SH)
    top = y + 100
    landing(g, x + 8, x + 56, top)
    tank(g, x + 222, top - 4, 26, 56)
    for k in range(4):
        yy = top - 2 - k * 6
        g.line(x + 56, yy, x + 196, yy, COL["copper"], 4)
        g.circle(x + 56 + 140 * 0.65, yy, 3, COL["brass"], INK, 0.6)
    pawn(g, x + 30, top, 0.9)
    pawn(g, x + 44, top, 0.9, "b")
    pawn(g, x + 100, top - 2 - 12, 0.85)
    tag(g, x + 60, y + 40, "폭 1.2 m 관 · 약 14 m · 허공 위", 8)
    tag(g, x + 10, y + SH - 12, "이음 테는 넷 다 같아 보인다", 8)


def b2(g, x, y):
    frame(g, x, y, "B-2 틀리면: 가운데 이음이 꺾인다", SW, SH)
    top = y + 70
    landing(g, x + 8, x + 56, top)
    g.line(x + 56, top - 2, x + 147, top - 2, COL["copper"], 4)
    g.line(x + 147, top - 2, x + 160, top + 44, COL["copper"], 4)
    g.circle(x + 147, top - 2, 3.5, COL["brass"], INK, 0.8)
    g.line(x + 172, top - 2, x + 196, top - 2, COL["copper"], 4)
    falling(g, x + 165, top + 30)
    store(g, x + 110, y + SH - 34, 120)
    tag(g, x + 14, y + 34, "몸이 다 올라선 뒤(65 % 지점)에", 8, COL["red"])
    tag(g, x + 14, y + 46, "경첩째 아래로 → 체크포인트(약 %.0f초)" % cost_b(), 8, COL["red"])


def b3(g, x, y):
    frame(g, x, y, "B-3 남는 것: 매달린 마디", SW, SH)
    top = y + 92
    landing(g, x + 8, x + 56, top)
    for k, loose in enumerate((True, False, True, False)):
        yy = top - 2 - k * 7
        if loose:
            g.line(x + 56, yy, x + 147, yy, COL["copper"], 4)
            g.line(x + 147, yy, x + 156, yy + 34, COL["copper"], 4)
            g.line(x + 166, yy, x + 196, yy, COL["copper"], 4)
        else:
            g.line(x + 56, yy, x + 196, yy, COL["copper"], 4)
            g.circle(x + 147, yy, 3.5, COL["gold"] if k == 1 else COL["brass"], INK, 0.8)
    pawn(g, x + 120, top - 9 - 12, 0.85, "b")
    tag(g, x + 12, y + SH - 26, "꺾인 마디는 판 내내 매달려 있고,", 8)
    tag(g, x + 12, y + SH - 12, "누가 건넌 관은 이음 테가 금빛", 8)


# ---------------------------------------------------------------- C: the ladle (no hidden answer)
def ladle(g, cx, top, w=60, h=22, crowd=0):
    g.path("M%.1f,%.1f L%.1f,%.1f Q%.1f,%.1f %.1f,%.1f Z" % (cx - w / 2, top, cx + w / 2, top, cx, top + h * 2, cx - w / 2, top),
           COL["copper"], INK, 1.2)
    g.line(cx, top, cx, top - 40, COL["iron"], 2)
    for k in range(crowd):
        pawn(g, cx - 18 + k * 12, top, 0.75, "w" if k % 2 == 0 else "b")


def c1(g, x, y):
    frame(g, x, y, "C-1 다 같이 탄다: 큰 구리 국자", SW, SH)
    top = y + 110
    landing(g, x + 8, x + 90, top)
    g.line(x + 8, y + 36, x + SW - 8, y + 36, COL["copper"], 6)
    ladle(g, x + 120, top - 2, crowd=4)
    pawn(g, x + 40, top, 0.9)
    g.line(x + 54, top - 10, x + 86, top - 10, COL["violet"], 1.6, "3 3", True)
    tag(g, x + 12, y + SH - 12, "12초마다 한 번 · 판 높이에서 몇 초 선다", 8)


def c2(g, x, y):
    frame(g, x, y, "C-2 실려 간다: 통 → 플라스크", SW, SH)
    top = y + 104
    g.line(x + 8, y + 36, x + SW - 8, y + 36, COL["copper"], 6)
    tank(g, x + 60, top, 30, 50)
    ladle(g, x + 160, top - 30, crowd=5)
    g.line(x + 190, top - 18, x + 236, top - 18, COL["violet"], 1.6, "3 3", True)
    tag(g, x + 12, y + 60, "부리 관의 도르래가 끌고 간다", 8)


def c3(g, x, y):
    frame(g, x, y, "C-3 놓치면: 다음 국자를 기다린다", SW, SH)
    top = y + 110
    landing(g, x + 8, x + 110, top)
    for k in range(4):
        pawn(g, x + 24 + k * 16, top, 0.9, "w" if k % 2 else "b")
    tag(g, x + 120, y + 60, "감춰진 정답이 없다:", 8, COL["red"], True)
    tag(g, x + 120, y + 74, "10초 앞선 선두는", 8, COL["red"])
    tag(g, x + 120, y + 88, "0초 아니면 12초 앞서", 8, COL["red"])
    tag(g, x + 120, y + 102, "— 평균 10초 그대로", 8, COL["red"])


def sheet(n):
    W = 3 * SW + 4 * 14 + 360
    rows = [
        ("A", "압력 갈래 — 증기 점프 넷 중 하나만 세다 (권함)",
         ["③ · ⑤에서 두 번 배운 슈퍼 점프를 그대로 쓴다. 판마다 씨앗으로 원 넷 중 하나만 압력이 차 있어 냉각 통 뚜껑의 금 고리까지 튕기고, 나머지는 반만 튕겨 통 앞 허공에서 저장고로 떨어진다. 냉각 통에서 받는 플라스크로 원 셋도 같다.",
          "좋은 점: 할 일(원에 서서 '펑')과 가는 곳(금 고리)이 원 앞 정면에 보인다. 틀린 것이 모두 앞에서 짧은 호로 보인다. 지금 코드(SteamJump)를 거의 그대로 쓴다.",
          "걸리는 점: 똑같이 생긴 것 중 고르기(코스에 하나뿐). 5초 박자를 기다리는 자리라 '버티기'가 생길 수 있다.",
          "따라가 보기: 한 번 틀리면 %.0f초 → 10초 앞선 선두가 %.2f초 앞서 나감 · 따라잡히는 판 %.0f %% · 선두 혼자 손실 %.0f초. 다 드러난 뒤 보통 한 명 %.0f초."
          % (n["ca"], n["ga"][0], n["ga"][1], n["loss_a"], n["known_a"])], (a1, a2, a3)),
        ("B", "이음이 풀린 관 다리 — 관 넷 중 하나만 버틴다",
         ["갈래 관 판에서 냉각 통 뚜껑까지 구리 관 넷이 나란히 허공을 건넌다(폭 1.2 m, 약 14 m). 셋은 가운데 이음이 풀려 있어 몸이 다 올라서면 경첩째 꺾여 떨어진다. 냉각 통 → 플라스크는 관 셋(약 7 m).",
          "좋은 점: 길이 허공 위의 띠라 끝까지 보인다. 좁은 관 위에서 밀고 밀리는 자리가 된다.",
          "걸리는 점: '틀린 데 서면 떨어진다'가 대계단의 유리 징검다리와 같은 결이다(같은 칸이라 한 판에 같이 나오지는 않는다). 관 넷이 서로 가려 고르기가 덜 보일 수 있다.",
          "따라가 보기: 한 번 틀리면 %.1f초 → %.2f초 앞서 나감 · 따라잡히는 판 %.0f %% · 선두 혼자 손실 %.0f초. 다 드러난 뒤 보통 한 명 %.0f초."
          % (n["cb"], n["gb"][0], n["gb"][1], n["loss_b"], n["known_b"])], (b1, b2, b3)),
        ("C", "같이 타는 구리 국자 — 감춰진 정답 없음",
         ["부리 관의 도르래에 매달린 큰 국자(지름 5 m)가 갈래 관 판 → 냉각 통 → 받는 플라스크를 %.0f초마다 오간다. 다 같이 타고, 놓치면 다음 국자를 기다린다." % PERIOD_C,
          "좋은 점: 할 일이 가장 쉽게 읽힌다. 무리가 한 덩어리로 묶여 들어간다.",
          "걸리는 점: 선두의 앞섬을 평균적으로 줄이지 못한다 — 10초 앞선 선두는 0초 아니면 %.0f초 앞서 나가고 평균은 10초 그대로(스킬 기준 미달). 스킬은 새 구간마다 감춰진 정답 하나를 권한다." % PERIOD_C,
          "다 드러난 뒤가 따로 없다: 보통 한 명 %.0f초." % n["known_c"]], (c1, c2, c3)),
    ]
    head = 64
    rh = SH + 30
    H = head + len(rows) * rh + 20
    g = Svg(W, H)
    g.text(16, 26, "R1122 왕실 연금술실 · ⑦ 따라붙는 구간을 바꿀 세 안 (2026-12-20, 손계산 · 사람이 달려 본 적 없음)", 15, INK, True)
    g.text(16, 46, "사용자: \"갈래 관 유저들 입장에서 해본 결과 뭘 해야 할 지 잘 모르고 무슨 목적인지 모를 것 같아 다른 제안 줘\" — 자리는 그대로(갈래 관 판 → 냉각 통 → 받는 플라스크, 17.6 m)", 10, COL["note"])
    for r, (key, title, text, scenes) in enumerate(rows):
        y0 = head + r * rh
        g.text(16, y0 + 12, key + ". " + title, 13, INK, True)
        for k, draw in enumerate(scenes):
            draw(g, 16 + k * (SW + 14), y0 + 20)
        tx = 16 + 3 * (SW + 14) + 4
        yy = y0 + 30
        for para in text:
            yy = g.lines(tx, yy, para, 46, 9, INK, lh=12) + 4
    g.save(OUT)
    print("wrote", OUT)


if __name__ == "__main__":
    n = numbers()
    sheet(n)
    if len(sys.argv) > 1:
        ai.png(OUT, sys.argv[1])
