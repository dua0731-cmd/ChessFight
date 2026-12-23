# -*- coding: utf-8 -*-
"""
R1123 2-8 royal jewel workshop - one device for the lights (the user 2026-12-20, after the first-run proposals):

    "1번 추천대로 2번 가 나 적용 시켜 3번은 하나로 묶어서 제안을 빛 빛2 빛3 하면 너무 정신이 없어"

So the claw crane (1) and the light ride with its sprint and shoving (2, add-ons 가 and 나) are built; for 3 this draws
ONE device for every light instead of a different one per light: the polishing arms that swing across the lights.
Light 1 has none (the first ride), light 2 one arm, light 3 two; the prisms keep their choice of branch. The ride's own
A / D (the shoving add-on) is what dodges an arm, so nothing new is learned for it.

One sheet (Docs/PawnRush/Mockups/R1123_RoyalJewelWorkshop_LightDevice.svg) and its numbers
(jewel_workshop_light_device_numbers.txt). Hand reckoning on top of jewel_workshop_rework.py's (imported).

    python -I -X utf8 jewel_workshop_light_device.py [out_dir]
"""
import io
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import jewel_workshop_rework as rw  # noqa: E402
from jewel_workshop_rework import (COL, INK, Svg, beam, flyer, frame, jewel, loft, note, pawn, ring,  # noqa: E402
                                   vats, mirror, ride_s)

HERE = os.path.dirname(os.path.abspath(__file__))

# ---------------------------------------------------------------- the numbers
ARM_T = 4.0          # s, one arm's swing across the light and back
ARM_SHUT = 0.45      # share of a swing the arm is in a given half of the light (it sweeps; the other half is open)
ARM_HIT = 0.12       # guess: a first-timer alone is hit by an arm this often (sees it 2.5 s ahead at 12 m/s)
ARM_COST = 9.0       # s: knocked out of the light into the vat, 1.5 s, back at the plate's checkpoint, ride again
ARMS = {"빛 1": 0, "빛 2": 1, "빛 3": 2}
L1M, L2M, L3M = rw.L1M, rw.L2M, rw.L3M


def light_arms(m, n):
    return 0.5 + ride_s(m) + n * ARM_HIT * ARM_COST + rw.READ


NEW = {"빛 1": light_arms(L1M, 0), "빛 2": light_arms(L2M, 1), "빛 3": light_arms(L3M, 2)}
TOTAL = (rw.OLD_TOTAL - rw.OLD_LINE2 + rw.YARD["가"][0] + (NEW["빛 1"] - rw.OLD_L1) + (NEW["빛 2"] - rw.OLD_L2)
         + (NEW["빛 3"] - rw.OLD_L3) + rw.PRISM_RIDES)
# The leader: no light waits for anyone now, so only the prisms bunch the crowd (design v0.1's model, unchanged); an arm
# costs whoever it hits, the leader more often (no one ahead to watch).
LEAD_GAP, LEAD_CAUGHT = rw.follow((3, 3), rw.PRISM_COST, rw.LEAD)


# ---------------------------------------------------------------- pictures
def arm(g, x, y, deg, length=46, team=None):
    # a polishing arm hanging from a hub at (x, y), swung `deg` from straight down; its pad at the end
    g.rot(deg, x, y)
    g.rect(x - 3, y, 6, length, COL["violet"], INK, 0.9)
    g.rect(x - 9, y + length - 2, 18, 9, COL["violet"], INK, 0.9, 2)
    g.end()
    g.circle(x, y, 5, COL["brass"], INK, 0.9)


def scene_box(g, x, y, w, h, title):
    g.rect(x, y, w, h, COL["sky"], "#9a8f80", 1)
    g.text(x + 8, y + 16, title, 11, COL["note"])


def overview(g, x, y):
    # the three lights side by side, the same device on each
    w, h = 1540, 300
    g.rect(x, y, w, h, "#ffffff", "#9a8f80", 1, 8)
    g.text(x + 16, y + 26, "빛 셋에 장치는 하나 — '빛을 가로지르는 연마 팔'. 빛 1은 없이, 빛 2는 하나, 빛 3은 둘", 15, INK, True)
    panels = [("② 빛 1 — 첫 빛 · 팔 없음", 0), ("④ 빛 2 — 팔 하나", 1), ("⑤ 끝 빛 3 — 팔 둘", 2)]
    pw = (w - 64) / 3
    for i, (title, n) in enumerate(panels):
        px = x + 16 + i * (pw + 16)
        py = y + 44
        scene_box(g, px, py, pw, 236, title)
        base = py + 220
        vats(g, px + 10, px + pw - 10, base + 6, 14)
        loft(g, px + 10, px + 90, base - 30)
        loft(g, px + pw - 120, px + pw - 10, base - 110)
        jx, jy = px + 60, base - 44
        ring(g, jx + 22, base - 30)
        jewel(g, jx, jy)
        if n == 0:
            pts = [(jx, jy), (px + pw - 70, base - 126)]
        else:
            mx, my = px + pw * 0.45, py + 50
            mirror(g, mx, my, 26, -25)
            pts = [(jx, jy), (mx, my), (px + pw - 70, base - 126)]
        beam(g, pts)
        frame(g, px + pw - 70, base - 112)
        fx, fy = jx + (pts[1][0] - jx) * .3, jy + (pts[1][1] - jy) * .3
        flyer(g, fx, fy, math.degrees(math.atan2(pts[1][1] - jy, pts[1][0] - jx)), 0.9)
        if n:
            # arms on the second leg, hubs on a beam from the roof
            for k in range(n):
                t = 0.35 + 0.3 * k
                ax = pts[1][0] + (pts[2][0] - pts[1][0]) * t
                ay = pts[1][1] + (pts[2][1] - pts[1][1]) * t
                g.line(ax, py + 22, ax, ay - 52, COL["iron"], 2)
                arm(g, ax, ay - 52, 30 if k == 0 else -35, 50)
                g.path("M%.1f,%.1f A40,40 0 0 1 %.1f,%.1f" % (ax - 26, ay + 6, ax + 26, ay + 6), "none", COL["red"], 1.2, "4 3", True)
        note(g, px + 14, py + 38, ["처음 타 보는 빛 — 타는 법만 익힌다", "팔 하나가 빛 가운데를 좌우로 쓴다(4초에 한 번)",
                                   "팔 둘이 엇갈려 쓴다 — 가장 긴 빛, 가장 높은 곳"][n], 10, INK)
    return y + h


def how(g, x, y):
    w, h = 1540, 300
    g.rect(x, y, w, h, "#ffffff", "#9a8f80", 1, 8)
    g.text(x + 16, y + 26, "타는 법은 하나 — 탄 채로 A · D로 빛 안에서 비킨다 (빛 속 몸싸움과 같은 손놀림)", 15, INK, True)
    sw = (w - 80) / 4
    titles = ["1 팔이 빛을 쓸고 오는 것이 2초 앞에서 보인다", "2 A · D로 팔이 없는 쪽에 붙어 지나간다", "3 Shift 질주로 팔이 오기 전에 빠져나간다",
              "4 몸싸움으로 남을 팔 쪽으로 민다"]
    for i, t in enumerate(titles):
        sx = x + 16 + i * (sw + 16)
        sy = y + 44
        scene_box(g, sx, sy, sw, 236, t)
        cy = sy + 140
        # the beam seen from behind the rider: a circle (its cross-section) and the arm's sweep
        g.circle(sx + sw / 2, cy, 70, "#fff7dc", COL["beam"], 6, 0.9)
        g.circle(sx + sw / 2, cy, 70, "none", "#c99a1e", 1)
        g.line(sx + sw / 2, cy - 70, sx + sw / 2, cy + 70, "#c99a1e", 0.6, "3 3")
        if i == 0:
            arm(g, sx + sw / 2, cy - 110, -40, 120)
            g.path("M%.1f,%.1f A90,90 0 0 1 %.1f,%.1f" % (sx + sw / 2 - 70, cy + 10, sx + sw / 2 + 70, cy + 10), "none", COL["red"], 1.4, "5 4", True)
            pawn(g, sx + sw / 2 + 4, cy + 30, 1.4)
            note(g, sx + 12, sy + 222, "멀리서부터 보라 팔이 흔들리는 것이 보인다", 10, INK)
        elif i == 1:
            arm(g, sx + sw / 2, cy - 110, 32, 120)
            pawn(g, sx + sw / 2 - 40, cy + 30, 1.4)
            g.line(sx + sw / 2 - 6, cy + 10, sx + sw / 2 - 34, cy + 10, COL["keep"], 2, None, True)
            note(g, sx + 12, sy + 222, "빛 굵기 3 m 안에서 옆으로 초당 2.5 m", 10, INK)
        elif i == 2:
            arm(g, sx + sw / 2, cy - 110, -60, 120)
            pawn(g, sx + sw / 2 + 2, cy + 30, 1.4)
            note(g, sx + sw / 2 + 12, cy - 6, "초당 12 → 18 m", 10, COL["keep"], True)
            note(g, sx + 12, sy + 222, "스테미나를 쓴다 — 남는 것이 없으면 못 쓴다", 10, INK)
        else:
            arm(g, sx + sw / 2, cy - 110, 28, 120)
            pawn(g, sx + sw / 2 - 10, cy + 30, 1.4, "b")
            pawn(g, sx + sw / 2 + 30, cy + 30, 1.4)
            g.line(sx + sw / 2 + 14, cy + 4, sx + sw / 2 - 2, cy + 4, COL["red"], 2, None, True)
            note(g, sx + 12, sy + 222, "맞으면 빛 밖으로 — 통에 빠져 보석 판부터 다시", 10, INK)
    return y + h


def numbers(g, x, y):
    w = 1540
    g.rect(x, y, w, 196, "#ffffff", "#9a8f80", 1, 8)
    g.text(x + 16, y + 26, "시간 · 선두 · 왜 하나로", 15, INK, True)
    yy = y + 52
    rows = [
        ("보통 한 명", "빛 1 %.1f초 · 빛 2 %.1f초 · 빛 3 %.1f초(팔에 맞는 값 포함) → 이 칸 전체 %.1f → 약 %.0f초(목표 150 ~ 180초, 마당 집게 · 빛 타기 덧붙임까지 넣은 값)"
         % (NEW["빛 1"], NEW["빛 2"], NEW["빛 3"], rw.OLD_TOTAL, TOTAL)),
        ("선두", "빛은 아무도 기다리지 않으니 빛 앞에서 무리가 모이지 않는다. 따라잡게 하는 것은 프리즘 둘(설계 v0.1 그대로): 10초 앞선 선두가 나갈 때 평균 %.1f초 앞, %.0f %%의 판에서 따라잡힌다. "
         "팔은 맨 앞 사람이 더 자주 맞는다(앞사람을 보고 배울 것이 없다)." % (LEAD_GAP, LEAD_CAUGHT * 100)),
        ("왜 하나로", "빛마다 다른 장치(톱니 · 도르래 · 사슬)를 새로 읽게 하던 것을 '타고 → 비킨다' 하나로. 빛 1에서 타는 법, 빛 2에서 팔 하나, 빛 3에서 둘 — 같은 규칙이 점점 어려워진다. "
         "비키는 손놀림은 빛 속 몸싸움(덧붙임 나)의 A · D 그대로라 새로 배울 것이 없다."),
        ("걸리는 점", "탄 채로 팔을 보려면 빛이 화면을 덮지 않아야 한다 — 이번에 빛을 가는 줄로 바꾼다. 팔은 '휩쓰는 팔'(회전 막대 갈래)과 닮았지만 바닥이 아닌 빛 위라 길을 막지는 않는다."),
    ]
    for head, body in rows:
        g.text(x + 16, yy, head, 12, "#2f6f4e", True)
        yy = g.lines(x + 110, yy, body, 140, 12, INK) + 6
    return y + 196


def sheet(path):
    g = Svg(1600, 0)
    g.text(30, 40, "2-8 왕실 세공실 — 빛 장치를 하나로 (제안, 아직 짓지 않음)", 24, INK, True)
    g.text(30, 64, "말씀: \"3번은 하나로 묶어서 제안을 빛 빛2 빛3 하면 너무 정신이 없어\" · 설계를 그린 것이지 게임 화면이 아니다 · 숫자는 손계산 · "
                   "1번(집게 크레인) · 2번(빛 타기 + 질주 추월 + 빛 속 몸싸움)은 지금 짓는 중", 12, COL["note"])
    y = overview(g, 30, 84) + 16
    y = how(g, 30, y) + 16
    y = numbers(g, 30, y)
    g.h = int(y + 24)
    g.save(path)


def numbers_text():
    out = ["R1123 2-8 왕실 세공실 — 빛 장치 하나로 (jewel_workshop_light_device.py, 손계산)", ""]
    out.append("팔: 한 번 쓸고 오는 데 %.1f초, 처음 하는 사람이 맞을 확률(짐작) %.0f %%, 맞으면 %.0f초" % (ARM_T, ARM_HIT * 100, ARM_COST))
    for k in ("빛 1", "빛 2", "빛 3"):
        out.append("%s: 팔 %d개 — %.1f초" % (k, ARMS[k], NEW[k]))
    out.append("보통 한 명: %.1f → %.1f초 (마당 집게 + 빛 타기 + 이 장치)" % (rw.OLD_TOTAL, TOTAL))
    out.append("10초 앞선 선두: 나갈 때 평균 %.1f초 앞, 따라잡히는 판 %.0f %%" % (LEAD_GAP, LEAD_CAUGHT * 100))
    return "\r\n".join(out) + "\r\n"


if __name__ == "__main__":
    out_dir = sys.argv[1] if len(sys.argv) > 1 else HERE
    os.makedirs(out_dir, exist_ok=True)
    sheet(os.path.join(out_dir, "R1123_RoyalJewelWorkshop_LightDevice.svg"))
    with io.open(os.path.join(HERE, "jewel_workshop_light_device_numbers.txt"), "w", encoding="utf-8", newline="") as f:
        f.write(numbers_text())
    print(numbers_text())
