# -*- coding: utf-8 -*-
# 2-8 Royal Jewel Workshop (R1123, 2026-12-20) - the structure step's numbers, in one place.
#
#   python jewel_workshop_options.py [sight.svg]
#
# Writes jewel_workshop_options.json next to this file (the level design skill's scripts/structure_sheet.py draws the
# options sheet from it) and jewel_workshop_numbers.txt: what the light ride needs at this step, measured on the
# options' sketched way - the way walked and the beams taken (a beam counts as 12 m of walking: about 5 s of waiting
# for the pedestal's beat and the 0.5 s ride), whether each beam's end and the places the turning pedestal throws it
# to are on the game camera's screen from where one steps in, what is in front after landing, how much of the walk
# has the crown on screen, and how much of it heads away from the exit. With an SVG path it also draws those camera
# views, one small screen each.
#
# Section frame: x east, y up, z north (the way in), metres. The figures are a sketch's - nobody has run it.
# The camera is Pawn Rush's OrbitCamera at rest: 6 m behind the aim point (the hips + 0.6 m, about 1.6 m above the
# feet), looking 15 degrees down, 60 degrees field of view, a 16:9 screen. The lofts, stands, columns and benches hide
# what is behind them (boxes); walls are not modelled, and the camera does not pull in.
import io, json, math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
BEAM_EQUIV = 12.0                      # metres of walking one beam ride counts for
PITCH, DIST, AIM, VFOV, ASPECT = 15.0, 6.0, 1.6, 60.0, 16.0 / 9.0
TAN_V = math.tan(math.radians(VFOV / 2.0))
TAN_H = TAN_V * ASPECT
WINDOW = 12.0                          # metres of walking inside which turns add up (for "turns over 90 degrees")
AWAY_COS = -0.5                        # "heading away from the exit": more than 120 degrees off the way to it
FRAME = 2.0                            # height of the middle of the gold frame that stands where a beam ends
JEWEL = 2.0                            # height of a big jewel's middle above the floor its pedestal stands on


def P(x, y, z, beat=None):
    return {"p": [x, y, z], "beat": beat}


def V(x, y, z):
    # a hanging mirror panel the beam bends at on its way (the beam is root -> mirror(s) -> landing)
    return {"p": [x, y, z], "via": True}


def L(x, y, z, beam, beat=None, spread=25.0, prism=False):
    # a landing: the leg(s) that end here are a light beam, not walked. `spread`: how far (degrees) one step of the
    # turning pedestal swings the beam to either side of the right place.
    return {"p": [x, y, z], "beat": beat, "beam": beam, "spread": spread, "prism": prism}


def slab(rect, h, fill, label=None, **kw):
    t = {"rect": rect, "y": [h - 0.6, h], "fill": fill}
    if label:
        t["label"] = label
    t.update(kw)
    return t


def stand(rect, h, fill, label, column, label_at=None):
    # a display stand: its top and the column under it (the column is drawn in the cut, not labelled)
    top = slab(rect, h, fill, label, bold=True, size=9)
    if label_at:
        top["label_at"] = label_at
    return [top, {"rect": column, "y": [0, h - 0.6], "fill": "stone", "opacity": 0.6}]


VATS = "연마 통 바닥 — 떨어지면 처음 자리로"


def vats(rect, at):
    return {"rect": rect, "y": [0, 0.8], "fill": "slate", "opacity": 0.55, "label": VATS, "label_at": at, "size": 9, "ink": "#3d4a55"}


def skylight(rect, ceiling, at):
    return {"rect": rect, "y": [ceiling - 1, ceiling], "fill": "gold", "dashed": True, "label": "천창 (%d m)" % ceiling, "label_at": at,
            "size": 9, "ink": "#8a6a12"}


# ------------------------------------------------------------------------------------------------ the options
A = {
    "key": "A",
    "name": "안 A — 거울에 꺾이는 빛",
    "skeleton": "동쪽 벽의 작업 다락을 따라 북쪽으로 오르되, 다락과 다락 사이는 홀 가운데 공중에 매달린 거울판에 V자로 꺾여 돌아오는 빛으로 건너고, 북쪽 벽 선반을 서쪽으로 걸어 프리즘에서 왕관으로",
    "room": {"rect": [-32, 32, 0, 132], "ceiling": 38},
    "crown": [0, 22.5, 125],
    "things": [
        vats([-32, 32, 30, 132], [-12, 46]),
        skylight([-20, 14, 24, 112], 38, [-12, 106]),
        {"rect": [-18, -6, 12, 19], "y": [0, 4], "fill": "iron", "label": "큰 숫돌", "size": 8},
        slab([23, 32, 37, 58], 4.4, "wood", "깎는 다락 4.4", label_at=[28, 48], size=8),
        slab([23, 32, 70, 92], 8.8, "wood", "연마 다락 8.8", label_at=[28, 83], size=8),
        slab([23, 32, 104, 118], 13.2, "wood", "광내는 다락 13.2", label_at=[28, 111], size=7),
        slab([15, 32, 118, 132], 17.6, "tan", "북쪽 선반 17.6", label_at=[25, 130], size=7),
        {"rect": [4, 14, 62, 72], "y": [8, 14], "fill": "copper", "dashed": True, "cut": False, "label": "매단 거울판", "label_at": [9, 60], "size": 7, "ink": "#8a4a12"},
        {"rect": [4, 14, 96, 106], "y": [12, 18], "fill": "copper", "dashed": True, "cut": False, "label": "매단 거울판", "label_at": [9, 94], "size": 7, "ink": "#8a4a12"},
    ] + stand([-8, 8, 118, 132], 20, "gold", "진열대 20", [-3, 3, 122, 129], label_at=[0, 119.6]),
    "way": [
        P(0, 0, 0), P(0, 0, 6), P(-20, 0, 9, "원석 마당"), P(-27, 0, 18), P(-14, 0, 26), P(4, 0, 27), P(12, 0, 28, "첫 보석"),
        L(26, 4.4, 40, "빛 1"),
        P(27, 4.4, 46, "깎는 다락"), P(27, 4.4, 54), P(25, 4.4, 57, "둘째 보석"),
        V(9, 10.6, 67), L(26, 8.8, 72, "빛 2", spread=8.0),
        P(27, 8.8, 78, "연마 다락"), P(27, 8.8, 88), P(25, 8.8, 91),
        V(9, 15.0, 101), L(26, 13.2, 106, "빛 3", spread=8.0),
        P(27, 13.2, 110), P(27, 13.2, 116), P(27, 17.6, 118.5, "광내는 다락"), P(26, 17.6, 125), P(22, 17.6, 129), P(18, 17.6, 128, "프리즘"),
        L(4, 20, 125, "빛 4", prism=True, spread=22.0),
        P(0, 20, 132),
    ],
    "easy": [[-20, 0, 6], [-31, 0, 8], [-31, 20, 113], [-31, 20, 129], [-8, 20, 129], [0, 20, 132]],
    "notes_extra": {
        "좋은 점": "빛이 '꺾인다'가 그대로 길이 된다 — 다락에서 보석에 들어서면 빛이 홀 가운데의 거울판까지 갔다가 V자로 꺾여 다음 다락에 꽂힌다. 걷는 길은 동쪽 벽을 따라 북쪽, 북쪽 선반에서 서쪽이라 왕관이 늘 앞쪽 왼편에 있다. 다른 열 구간 · 연금술실 안들과 뼈대 문장이 겹치지 않는다.",
        "걸리는 점": "걷는 길이 동쪽 벽을 따라 곧게 북쪽이다(ㄱ자 한 번 꺾임) — 다락마다 장치로 길을 비틀어야 '일자'로 안 보인다. 내릴 때 빛이 벽 쪽으로 돌아오는 방향이라 70° 안팎 돌아서야 하고, V자 빛 전체를 보려면 카메라가 거울과 빛 끝 사이를 보고 있어야 한다.",
        "쉬운 길": "서쪽 벽을 따라 오르는 금줄 롤러대 레일 길(10.9°)이 원석 마당에서 북서 모퉁이를 돌아 왕관 진열대에 붙는다 — 서쪽 벽은 다락이 없어 레일만의 벽이다. 동쪽 다락에 있던 사람은 멈춘 빛(받침대가 맞는 각도에 섬)으로 넘어온다.",
    },
}

B = {
    "key": "B",
    "name": "안 B — 보석 진열대 줄",
    "skeleton": "가운데 축의 보석 진열대 줄이 북쪽 왕관으로 이어지고, 길은 보석마다 빛을 타고 벽의 작업 다락으로 나갔다가 한 칸 높은 진열대로 돌아오기를 되풀이한다",
    "room": {"rect": [-30, 30, 0, 132], "ceiling": 38},
    "crown": [0, 22.5, 127],
    "things": [
        vats([-30, 30, 30, 132], [0, 44]),
        skylight([-16, 16, 24, 108], 38, [10, 90]),
        {"rect": [6, 18, 12, 19], "y": [0, 4], "fill": "iron", "label": "큰 숫돌", "size": 8},
        slab([-30, -21, 37, 62], 4.4, "wood", "쪼개는 다락 4.4", label_at=[-25.5, 46], size=8),
        slab([21, 30, 72, 102], 13.2, "wood", "연마 다락 13.2", label_at=[25.5, 84], size=7),
        slab([21, 30, 92, 102], 17.6, "tan", "선반 17.6", label_at=[25.5, 97.5], size=7),
    ] + stand([-8, 8, 60, 76], 8.8, "white", "진열대 1 · 8.8", [-3, 3, 64, 72], label_at=[3, 74])
      + stand([1, 13, 98, 110], 17.6, "white", "진열대 2 · 17.6", [5, 9, 101, 107], label_at=[7, 99.2])
      + stand([-7, 7, 120, 132], 20, "gold", "진열대 20", [-3, 3, 123, 129], label_at=[0, 121.6]),
    "way": [
        P(0, 0, 0), P(0, 0, 6), P(18, 0, 9, "원석 마당"), P(24, 0, 18), P(10, 0, 24), P(-6, 0, 26), P(-10, 0, 28, "첫 보석"),
        L(-25, 4.4, 40, "빛 1"),
        P(-26, 4.4, 50, "쪼개는 다락"), P(-25, 4.4, 58), P(-22, 4.4, 61),
        L(-4, 8.8, 65, "빛 2"),
        P(0, 8.8, 70, "진열대 1"), P(6, 8.8, 74),
        L(25, 13.2, 78, "빛 3"),
        P(26, 13.2, 88, "연마 다락"), P(26, 13.2, 92), P(26, 17.6, 94), P(25, 17.6, 99),
        L(10, 17.6, 101, "빛 4"),
        P(9, 17.6, 105, "진열대 2"), P(6, 17.6, 109, "프리즘"),
        L(0, 20, 123, "빛 5", prism=True, spread=22.0),
        P(0, 20, 132),
    ],
    "easy": [[-20, 0, 6], [-29, 0, 10], [-29, 4.4, 37], [-29, 4.4, 62], [-29, 16.0, 126], [-7, 20, 126], [0, 20, 132]],
    "notes_extra": {
        "좋은 점": "진열대 줄이 홀의 가운데 축이라 진열대 위에서는 왕관이 정면이다 — 걷는 길의 절반 넘게 왕관이 화면에 있다(셋 가운데 가장 많다). 빛이 짧아(11 ~ 18 m) 빛 끝이 가깝고 크게 보인다. 진열대 둘과 다락 둘이 저마다 넓은 판이라 빛을 기다리며 뭉칠 자리가 저절로 생긴다.",
        "걸리는 점": "'가운데에서 벽으로 나갔다가 한 칸 높이 돌아오기'를 두 번 — 연금술실 안 A(바퀴살: 증류기에서 둘레 탑으로 나갔다가 관 다리로 돌아오기 두 번)와 뼈대 문장이 거의 같다. 가운데 진열대가 섬이라 연금술실의 섬과도 닮아 보인다. 빛 다섯 가운데 넷이 옆으로 나가고 들어와 내릴 때마다 40 ~ 70° 돌아선다.",
        "쉬운 길": "서쪽 벽을 따라 오르는 금줄 롤러대 레일 길(10.4°) — 쪼개는 다락을 같은 높이로 지나 북쪽 벽으로 왕관 진열대에 붙는다. 진열대 · 연마 다락에 있던 사람은 멈춘 빛으로 넘어온다.",
    },
}

C = {
    "key": "C",
    "name": "안 C — 큰 빛 하나",
    "skeleton": "바닥 작업장을 숫돌 줄 둘레로 크게 돌아 긴 작업대(4.4 m)에 올라, 해 보석이 꺾어 올린 큰 빛 하나로 천창 밑 거울 다리(13.2 m)까지 단숨에 오르고, 거울판이 트는 빛으로 위 다리를 거쳐 북쪽 끝 왕관에 닿는다",
    "room": {"rect": [-36, 36, 0, 128], "ceiling": 40},
    "crown": [0, 22.5, 122],
    "things": [
        vats([-36, 36, 44, 128], [14, 52]),
        skylight([-20, 20, 30, 112], 40, [12, 108]),
        {"rect": [-12, 12, 13, 17], "y": [0, 1.4], "fill": "iron", "label": "숫돌 줄", "size": 8},
        {"rect": [-32, 24, 26, 34], "y": [0, 4.4], "fill": "wood", "label": "긴 작업대 4.4", "size": 8, "label_at": [-6, 30]},
        {"rect": [24, 36, 26, 44], "y": [0, 4.4], "fill": "wood", "label": "해 보석 단", "size": 8, "label_at": [30, 36]},
        {"rect": [-22, 14, 60, 104], "y": [24, 32], "fill": "copper", "dashed": True, "cut": False, "label": "매단 거울판", "label_at": [-16, 100], "size": 8, "ink": "#8a4a12"},
        slab([-17, -5, 68, 96], 13.2, "cream", "거울 다리 13.2", label_at=[-11, 74], size=8),
        slab([-10, -1, 94, 101], 13.2, "cream"),
        slab([6, 20, 99, 109], 17.6, "cream", "위 다리 17.6", label_at=[14.5, 97], size=8),
    ] + stand([-7, 7, 116, 128], 20, "gold", "진열대 20", [-3, 3, 119, 125], label_at=[0, 117.6]),
    "way": [
        P(0, 0, 0), P(0, 0, 6), P(-16, 0, 10, "숫돌 줄"), P(-28, 0, 16), P(-30, 0, 24), P(-30, 4.4, 26.5, "긴 작업대"),
        P(-24, 4.4, 30), P(-6, 4.4, 31), P(14, 4.4, 31), P(30, 4.4, 32), P(32, 4.4, 38), P(29, 4.4, 42, "해 보석"),
        L(-8, 13.2, 72, "빛 1 (큰 빛)", spread=20.0),
        P(-13, 13.2, 80, "거울 다리"), P(-14, 13.2, 90), P(-9, 13.2, 96), P(-4, 13.2, 98, "거울판"),
        L(15, 17.6, 103, "빛 2", spread=20.0),
        P(14, 17.6, 106, "위 다리"), P(9, 17.6, 107.5, "프리즘"),
        L(0, 20, 121, "빛 3", prism=True, spread=22.0),
        P(0, 20, 128),
    ],
    "easy": [[-20, 0, 4], [-34.5, 0, 8], [-34.5, 20, 104], [-34.5, 20, 124], [-7, 20, 124], [0, 20, 128]],
    "notes_extra": {
        "좋은 점": "입구에서 바닥 작업장 → 큰 빛 → 거울 다리 → 왕관이 한 장면으로 보인다. 큰 빛은 들어서는 순간 왕관과 빛 끝이 같이 화면에 든다(가장 극적인 한 번). 바닥 작업장(0 ~ 4.4 m)에서 열두 명이 다 같이 보이고 엉킨다.",
        "걸리는 점": "빛이 셋뿐이라 '순간이동이 중심'이 셋 가운데 가장 약하다. 길의 3분의 2가 바닥 · 작업대(0 ~ 4.4 m)이고 긴 작업대를 동쪽으로 50 m 넘게 가는 동안 왕관이 옆(화면 밖)에 있다. 큰 빛을 놓치면 작업대에서 다시 기다리므로 그 앞 체크포인트가 중요하다.",
        "쉬운 길": "서쪽 벽을 따라 오르는 금줄 롤러대 레일 길(11.8°)이 바닥에서 북쪽 벽의 왕관 진열대로 — 거울 다리는 매달린 다리라 걸어서 닿지 않는다. 다리에 있던 사람은 멈춘 빛으로 넘어온다.",
    },
}

OPTIONS = [A, B, C]
RECOMMENDED = "A"
TITLE = "2-8 왕실 세공실 — 구조 세 안 (스케치): 빛을 타고 왕관까지"
SUBTITLE = ("장애물은 아직 없다 — 방의 배치와 그 안을 지나는 한 줄 길만. 금빛 띠 = 빛줄기(순간이동: 보라 보석에서 들어서면 띠 끝의 금빛 원으로 옮겨짐), "
            "구리 점 = 빛이 꺾이는 매단 거울판, 금빛 점선 고리 = 받침대가 한 칸 돌았을 때 빛 끝이 닿는 자리(벽 · 다락 앞면). 수치는 손으로 잡은 대강이고 아무도 달려 보지 않았다. 세 안 모두 같은 축척, 북쪽이 위.")
FOOTNOTES = [
    "길이 셈법: 그림 도구가 잰 '본 코스'에는 빛줄기의 길이가 들어 있다. 순간이동은 걷지 않으므로 시간 잣대로는 '걷는 길 + 빛 한 번마다 12 m'(받침대 박자를 기다리는 평균 약 4.5초 + 옮겨 가는 0.5초 = 약 5초 = 걷기 12 m)로 센다 — 안마다 숫자는 jewel_workshop_numbers.txt.",
    "척도는 폰의 세상(실제 크기): 다락 사이 4.4 m(룩 한계 6.7 m의 66 %), 걸어서 오르는 곳은 안마다 한 번(4.4 m). 빛 끝에는 2.5 m 높이의 금빛 받이 틀(모델, 빛은 코드)이 서 있어 아래에서도 다락 가장자리 너머로 보인다.",
    "연마 통 바닥(옅은 청회색)은 떨어지면 처음 자리로 가는 바닥이다(빛을 잘못 타 떨어진 사람이 위에서 보인다). 빛 끝이 금빛 받이 틀에 꽂혀 있을 때만 옮겨지고, 틀을 벗어난 빛(점선 고리 · 프리즘의 틀린 갈래)에 들어서면 빛이 흩어지며 통으로 떨어진다 — 점선 고리 자리로 옮겨 주지 않는다. 다락 앞면 · 진열대 기둥은 못 잡는 면(매끈한 대리석 · 금빛 기둥)이고, 높이가 다른 판 사이는 6 m 넘게 떨어져 있다. 쉬운 길(초록 점선)은 금줄 롤러대 레일 — 평소엔 판이 빠진 틈(6 m 넘게)이 있고 쉬운 판에서 판을 덮는다.",
]


# ------------------------------------------------------------------------------------------------ helpers
def sub(a, b):
    return [a[i] - b[i] for i in range(3)]


def dot(a, b):
    return sum(a[i] * b[i] for i in range(3))


def dist(a, b):
    return math.sqrt(sum((a[i] - b[i]) ** 2 for i in range(3)))


def flat(a, b):
    return math.hypot(b[0] - a[0], b[2] - a[2])


def heading(a, b):
    d = flat(a, b)
    return None if d < 1e-6 else ((b[0] - a[0]) / d, (b[2] - a[2]) / d)


def yaw(h):
    # degrees east of north
    return math.degrees(math.atan2(h[0], h[1]))


def turn(h0, h1):
    # signed degrees from h0 to h1 (positive = clockwise seen from above = to the right)
    d = yaw(h1) - yaw(h0)
    while d > 180:
        d -= 360
    while d < -180:
        d += 360
    return d


def rotate(h, deg):
    a = math.radians(deg)
    return (h[0] * math.cos(a) + h[1] * math.sin(a), -h[0] * math.sin(a) + h[1] * math.cos(a))


class XY(tuple):
    # a point on the screen; `hidden` names the solid thing between the camera and it, if any
    hidden = None


BOXES = []                             # the solid things of the option being measured: (lo, hi, name)


def solid_boxes(o):
    # the lofts, stands, columns and benches as boxes; not the vat floor (under everything), the skylight (over
    # everything) or what is drawn only on the plan (cut: false - the beams and the hanging mirror panels, which are
    # separate panels with air between them)
    out = []
    for t in o["things"]:
        if "rect" not in t or "y" not in t or t.get("cut") is False:
            continue
        y0, y1 = t["y"]
        if y1 <= 1.0 or y0 >= 35:
            continue
        x0, x1, z0, z1 = t["rect"]
        out.append(([x0, y0, z0], [x1, y1, z1], (t.get("label") or "진열대 기둥").split(" ")[0]))
    return out


def enter(start, d, lo, hi, tmax):
    # the ray parameter where start + t*d first enters the box (lo, hi), or None
    t0, t1 = 0.0, tmax
    for i in range(3):
        if abs(d[i]) < 1e-9:
            if start[i] < lo[i] or start[i] > hi[i]:
                return None
            continue
        ta, tb = (lo[i] - start[i]) / d[i], (hi[i] - start[i]) / d[i]
        if ta > tb:
            ta, tb = tb, ta
        t0, t1 = max(t0, ta), min(t1, tb)
        if t0 > t1:
            return None
    return t0


def blocker(a, b):
    e = 0.05
    d = sub(b, a)
    for lo, hi, name in BOXES:
        lo2, hi2 = [v + e for v in lo], [v - e for v in hi]
        if all(lo2[i] <= a[i] <= hi2[i] for i in range(3)):
            continue
        if enter(a, d, lo2, hi2, 1.0) is not None:
            return name
    return None


def on_screen(p, h, q):
    # (sx, sy) in -1..1 when on the screen of a camera following a pawn standing at p facing h; None behind it
    c, s = math.cos(math.radians(PITCH)), math.sin(math.radians(PITCH))
    cam = [p[0] - DIST * c * h[0], p[1] + AIM + DIST * s, p[2] - DIST * c * h[1]]
    f, r, u = [c * h[0], -s, c * h[1]], [h[1], 0.0, -h[0]], [s * h[0], c, s * h[1]]
    v = sub(q, cam)
    z = dot(v, f)
    if z < 0.3:
        return None
    xy = XY((dot(v, r) / z / TAN_H, dot(v, u) / z / TAN_V))
    xy.hidden = blocker(cam, q)
    return xy


def seen(xy):
    return xy is not None and abs(xy[0]) <= 1.0 and abs(xy[1]) <= 1.0 and not xy.hidden


def where(xy):
    # a few words for where a point falls on the screen
    if xy is None:
        return "뒤쪽(화면 밖)"
    if xy.hidden and abs(xy[0]) <= 1.0 and abs(xy[1]) <= 1.0:
        return "화면 안이지만 %s에 가림" % xy.hidden
    x, y = xy
    words = []
    if x < -1:
        words.append("왼쪽 밖")
    elif x > 1:
        words.append("오른쪽 밖")
    if y > 1:
        words.append("위로 밖")
    elif y < -1:
        words.append("아래로 밖")
    if words:
        return " · ".join(words)
    return "화면 안(가로 %+.0f%% · 세로 %+.0f%%)" % (x * 100, y * 100)


def cast(o, start, d):
    # where a straight beam from `start` along d (3D) first hits something: a solid thing, a wall, the floor or the
    # ceiling. Returns the point and what it hit.
    x0, x1, z0, z1 = o["room"]["rect"]
    best, what = 1e9, None
    for i, lo, hi in ((0, x0, x1), (2, z0, z1), (1, 0.0, o["room"]["ceiling"])):
        if abs(d[i]) > 1e-9:
            t = ((hi if d[i] > 0 else lo) - start[i]) / d[i]
            if 0 < t < best:
                best, what = t, ("벽" if i != 1 else ("천장" if d[i] > 0 else "통 바닥"))
    for lo, hi, name in BOXES:
        t = enter(start, d, lo, hi, 1e9)
        if t is not None and 0.05 < t < best:
            best, what = t, name
    return [start[i] + d[i] * best for i in range(3)], what


# ------------------------------------------------------------------------------------------------ measure
def measure(o):
    global BOXES
    BOXES = solid_boxes(o)
    way = [e["p"] for e in o["way"]]
    legs = []
    for i in range(1, len(way)):
        e = o["way"][i]
        legs.append({"a": way[i - 1], "b": way[i], "beam": bool(e.get("beam") or e.get("via")), "i": i})
    walk = sum(dist(l["a"], l["b"]) for l in legs if not l["beam"])
    crown = o["crown"]
    exit_ = way[-1]
    # the beams: a walked point (the root), then any mirrors, then the landing
    beams = []
    i = 1
    while i < len(way):
        if not (o["way"][i].get("via") or o["way"][i].get("beam")):
            i += 1
            continue
        root, vias = way[i - 1], []
        while o["way"][i].get("via"):
            vias.append(way[i])
            i += 1
        e, land = o["way"][i], way[i]
        first = vias[0] if vias else land
        h0 = heading(root, first)
        jewel = [root[0] + h0[0] * 1.8, root[1] + JEWEL, root[2] + h0[1] * 1.8]
        mark_land = [land[0], land[1] + FRAME, land[2]]
        pts = [jewel] + vias + [mark_land]
        length = sum(dist(pts[k], pts[k + 1]) for k in range(len(pts) - 1))
        # the camera before stepping in looks along the beam; with a bend, between the mirror and the landing so the
        # whole V is in view
        if vias:
            hv = rotate(h0, turn(h0, heading(root, land)) / 2.0)
        else:
            hv = h0
        aim = pts[1]
        pitch = (aim[1] - jewel[1]) / max(flat(jewel, aim), 1e-6)
        wrong, wrong_hit, wrong_via = [], [], []
        for side in (-1, 1):
            # the pedestal turns the jewel, not the light's slope: the beam swings sideways and runs on until it hits a
            # wall, a loft's face or the vats (stepping in then drops one into the vats). With a mirror the beam still
            # meets the wide panel, a little to the side, and comes back turned the other way: the end slides along
            # the far side. The prism does not turn: its three branches are there at once, the wrong two at these angles.
            hh = rotate(h0, side * e["spread"])
            if vias:
                v = vias[0]
                d1 = heading(jewel, v)
                d2 = heading(v, land)
                n = (d2[0] - d1[0], d2[1] - d1[1])
                nl = math.hypot(n[0], n[1])
                n = (n[0] / nl, n[1] / nl)
                t = ((v[0] - jewel[0]) * n[0] + (v[2] - jewel[2]) * n[1]) / (hh[0] * n[0] + hh[1] * n[1])
                hit_v = [jewel[0] + hh[0] * t, jewel[1] + pitch * t, jewel[2] + hh[1] * t]
                k2 = hh[0] * n[0] + hh[1] * n[1]
                out = (hh[0] - 2 * k2 * n[0], hh[1] - 2 * k2 * n[1])
                pitch2 = (mark_land[1] - v[1]) / max(flat(v, land), 1e-6)
                q, hit = cast(o, hit_v, [out[0], pitch2, out[1]])
                wrong_via.append(hit_v)
            else:
                q, hit = cast(o, jewel, [hh[0], pitch, hh[1]])
                wrong_via.append(None)
            wrong.append(q)
            wrong_hit.append(hit)
        arrive = heading(vias[-1] if vias else root, land)
        k = next(n for n, l in enumerate(legs) if l["i"] == i)
        nxt_leg = next((m for m in legs[k + 1:] if flat(m["a"], m["b"]) > 0.5), None)
        forward = heading(nxt_leg["a"], nxt_leg["b"]) if nxt_leg else arrive
        nb = next((m for m in legs[k + 1:] if m["beam"]), None)
        if nb:
            hb = heading(nb["a"], nb["b"])
            mark = [nb["a"][0] + hb[0] * 1.8, nb["a"][1] + JEWEL, nb["a"][2] + hb[1] * 1.8]
            mark_name = "다음 보석"
        else:
            mark = list(crown)
            mark_name = "왕관"
        beams.append({
            "name": e["beam"], "root": root, "vias": vias, "land": land, "jewel": jewel, "pts": pts, "wrong": wrong,
            "wrong_hit": wrong_hit, "wrong_via": wrong_via, "h": hv, "h0": h0, "yaw": yaw(h0), "length": length, "rise": land[1] - root[1],
            "prism": e.get("prism", False), "mark_land": mark_land,
            "land_xy": on_screen(root, hv, mark_land), "via_xy": [on_screen(root, hv, v) for v in vias],
            "wrong_xy": [on_screen(root, hv, q) for q in wrong], "crown_xy": on_screen(root, hv, crown),
            "arrive": arrive, "forward": forward, "turn": turn(arrive, forward), "mark": mark, "mark_name": mark_name,
            "mark_raw": on_screen(land, arrive, mark), "mark_fwd": on_screen(land, forward, mark),
            "crown_after": on_screen(land, forward, crown),
        })
        i += 1
    # walked samples: crown on screen, heading away from the exit
    seen_len = away_len = 0.0
    last_h = (0.0, 1.0)
    for l in legs:
        if l["beam"]:
            continue
        d = dist(l["a"], l["b"])
        h = heading(l["a"], l["b"]) or last_h
        last_h = h
        n = max(1, int(d))
        for j in range(n):
            t = (j + 0.5) / n
            p = [l["a"][k] + (l["b"][k] - l["a"][k]) * t for k in range(3)]
            if seen(on_screen(p, h, crown)):
                seen_len += d / n
            to_exit = heading(p, exit_)
            if to_exit and h[0] * to_exit[0] + h[1] * to_exit[1] < AWAY_COS:
                away_len += d / n
    # turns over 90 degrees: signed turns between walked legs added up inside WINDOW metres of walking (a beam
    # resets: the camera turns during the ride)
    big = 0
    runs, cur = [], []
    for l in legs:
        if l["beam"]:
            if cur:
                runs.append(cur)
            cur = []
            continue
        h = heading(l["a"], l["b"])
        if h is not None:
            cur.append((h, flat(l["a"], l["b"])))
    if cur:
        runs.append(cur)
    for dirs in runs:
        k = 1
        while k < len(dirs):
            total, run, j, hit = 0.0, 0.0, k, False
            while j < len(dirs):
                total += turn(dirs[j - 1][0], dirs[j][0])
                if abs(total) > 90:
                    hit = True
                    break
                run += dirs[j][1]
                if run > WINDOW:
                    break
                j += 1
            if hit:
                big += 1
                k = j + 1
            else:
                k += 1
    # the highest climb in one go (walked legs steeper than 19.5 degrees, rising)
    climb = best = 0.0
    for l in legs:
        a, b = l["a"], l["b"]
        steep = math.degrees(math.atan2(abs(b[1] - a[1]), max(flat(a, b), 1e-6))) > 19.5
        if not l["beam"] and b[1] > a[1] and steep:
            climb += b[1] - a[1]
            best = max(best, climb)
        else:
            climb = 0.0
    entry_h = heading(way[0], way[1])
    return {
        "walk": walk, "beam_count": len(beams), "beam_len": sum(b["length"] for b in beams),
        "equiv": walk + BEAM_EQUIV * len(beams), "beams": beams, "crown_seen": seen_len / walk, "away": away_len / walk,
        "big_turns": big, "climb": best, "exit": way[-1], "top": max(p[1] for p in way),
        "entry_crown": on_screen(way[0], entry_h, crown),
        "entry_first": on_screen(way[0], entry_h, beams[0]["jewel"]) if beams else None,
    }


# ------------------------------------------------------------------------------------------------ the sheet's data
def band(a, b, w):
    h = heading(a, b)
    n = (-h[1] * w / 2.0, h[0] * w / 2.0)
    return [[a[0] + n[0], a[2] + n[1]], [b[0] + n[0], b[2] + n[1]], [b[0] - n[0], b[2] - n[1]], [a[0] - n[0], a[2] - n[1]]]


def sheet_option(o, m):
    things = list(o["things"])
    for b in m["beams"]:
        for k in range(len(b["pts"]) - 1):
            things.append({"poly": band(b["pts"][k], b["pts"][k + 1], 2.2), "fill": "gold", "opacity": 0.55, "cut": False})
        for q in b["wrong"]:
            things.append({"circle": [q[0], q[2], 1.6], "fill": "gold", "dashed": True, "cut": False})
        things.append({"circle": [b["land"][0], b["land"][2], 2.3], "fill": "gold", "cut": False})
        things.append({"circle": [b["jewel"][0], b["jewel"][2], 1.2], "fill": "violet", "cut": False})
        for v in b["vias"]:
            things.append({"circle": [v[0], v[2], 1.5], "fill": "copper", "cut": False})
        a, c = b["pts"][0], b["pts"][1]
        mid = [(a[0] + c[0]) / 2.0, (a[2] + c[2]) / 2.0 + 2.6]
        things.append({"circle": [mid[0], mid[1] - 2.6, 0.01], "fill": "none", "cut": False, "label": b["name"],
                       "label_at": mid, "size": 9, "bold": True, "ink": "#8a6a12"})
    cx, cy, cz = o["crown"]
    things.append({"circle": [cx, cz, 1.7], "fill": "red", "cut": False, "label": "왕관", "label_at": [cx, cz + 3.6], "size": 9,
                   "bold": True, "ink": "#9c1f17"})
    beats = [[i, e["beat"]] for i, e in enumerate(o["way"]) if e.get("beat")]
    yaws = ", ".join("%s %d°" % (b["name"].split(" (")[0], round(abs(b["yaw"]))) for b in m["beams"])
    all_seen = all(seen(b["land_xy"]) and all(seen(w) for w in b["wrong_xy"]) for b in m["beams"])
    notes = [
        ["뼈대", o["skeleton"] + "."],
        ["좋은 점", o["notes_extra"]["좋은 점"]],
        ["걸리는 점", o["notes_extra"]["걸리는 점"]],
        ["빛", "빛 %d번(들어서는 방향, 북쪽에서: %s). 걷는 길 약 %d m + 빛 %d번 × %d m = 약 %d m. 들어서는 자리에서 빛 끝과 받침대가 돌았을 때의 빛 끝: %s. "
               "걷는 길의 %d %%에서 왕관이 화면 안."
         % (m["beam_count"], yaws, round(m["walk"] / 5.0) * 5, m["beam_count"], BEAM_EQUIV, round(m["equiv"] / 5.0) * 5,
            "모두 화면 안" if all_seen else "화면 밖인 곳 있음(숫자 파일)", round(m["crown_seen"] * 100))],
        ["쉬운 길", o["notes_extra"]["쉬운 길"]],
    ]
    return {"name": o["name"], "recommended": o["key"] == RECOMMENDED, "skeleton": o["skeleton"], "room": o["room"],
            "things": things, "way": [e["p"] for e in o["way"]], "beats": beats, "easy": o["easy"], "notes": notes}


# ------------------------------------------------------------------------------------------------ the numbers
def report(results):
    out = []

    def say(s=""):
        out.append(s)

    say("2-8 왕실 세공실 (R1123) 구조 세 안 — 빛 순간이동 자리와 그 시야 (jewel_workshop_options.py가 쓴 것)")
    say("스케치의 숫자다. 아무도 달려 보지 않았다. 카메라: 폰 뒤 6 m · 15° 내려다보기 · 시야 60° · 16:9.")
    say("'화면 안' 가로 ±100 % = 화면 끝(좌우 각각 약 46°), 세로 ±100 % = 위아래 끝(카메라 축에서 ±30°). 다락 · 진열대 · 기둥이 가리는 것은 '가림'.")
    say("빛 끝 = 그 자리에 선 금빛 받이 틀의 가운데(바닥 + %.1f m). 큰 보석 = 받침대 위 보석의 가운데(바닥 + %.1f m)." % (FRAME, JEWEL))
    say()
    for o, m in results:
        say("== %s" % o["name"])
        say("  걷는 길 %.0f m, 빛 %d번(빛줄기 길이 합 %.0f m), 시간 잣대 길이 = %.0f + %d × %.0f = %.0f m"
            % (m["walk"], m["beam_count"], m["beam_len"], m["walk"], m["beam_count"], BEAM_EQUIV, m["equiv"]))
        say("  가장 높은 곳 %.1f m, 출구 높이 %.1f m (쉬운 길 출구 높이 × 4.3 = %.0f m 필요), 걸어서 한 번에 오르는 높이 %.1f m"
            % (m["top"], m["exit"][1], m["exit"][1] * 4.3, m["climb"]))
        say("  입구에서(북쪽을 보고): 왕관 %s / 첫 보석 %s" % (where(m["entry_crown"]), where(m["entry_first"])))
        say("  걷는 길 가운데 왕관이 화면에 있는 몫 %.0f %%, 출구를 등지는(120° 넘게 어긋난) 몫 %.0f %%, 걸어서 %d m 안에서 90° 넘게 꺾이는 곳 %d"
            % (m["crown_seen"] * 100, m["away"] * 100, WINDOW, m["big_turns"]))
        for b in m["beams"]:
            via = "".join(" → 거울 (%g, %g, %g)" % tuple(v) for v in b["vias"])
            say("  %s: 뿌리 (%g, %g, %g)%s → 끝 (%g, %g, %g), 길이 %.0f m, 오름 %+.1f m, 들어서는 방향 북쪽에서 %+.0f°%s"
                % ((b["name"],) + tuple(b["root"]) + (via,) + tuple(b["land"]) + (b["length"], b["rise"], b["yaw"],
                   " (프리즘: 세 갈래가 늘 있음)" if b["prism"] else "")))
            look = "빛 쪽을 보고" if not b["vias"] else "거울과 빛 끝 사이(북쪽에서 %+.0f°)를 보고" % yaw(b["h"])
            vtxt = "".join("; 거울 %s" % where(xy) for xy in b["via_xy"])
            say("    들어서기 전(%s): 빛 끝 %s%s; 왕관 %s" % (look, where(b["land_xy"]), vtxt, where(b["crown_xy"])))
            for side, q, hit, xy in zip(("왼쪽", "오른쪽"), b["wrong"], b["wrong_hit"], b["wrong_xy"]):
                say("      %s (%.0f, %.1f, %.0f) %s에 닿음 — %s"
                    % ("프리즘의 틀린 갈래(%s)" % side if b["prism"] else "받침대가 %s으로 한 칸 돌면 빛 끝이" % side,
                       q[0], q[1], q[2], hit, where(xy)))
            say("    내린 순간(빛이 오던 쪽, 북쪽에서 %+.0f°): %s %s" % (yaw(b["arrive"]), b["mark_name"], where(b["mark_raw"])))
            say("    카메라가 다음 길 쪽으로 %+.0f° 돈 뒤: %s %s%s"
                % (b["turn"], b["mark_name"], where(b["mark_fwd"]),
                   "" if b["mark_name"] == "왕관" else ", 왕관 " + where(b["crown_after"])))
        say()
    return "\n".join(out) + "\n"


# ------------------------------------------------------------------------------------------------ the views
def sight_svg(results, path):
    global BOXES
    SW, SH, GAP, LEFT = 210.0, 118.0, 16.0, 40.0
    per_row = 7
    w = []

    def text(x, y, s, size=11, anchor="start", weight="normal", fill="#2b2622"):
        w.append('<text x="%.1f" y="%.1f" font-size="%d" text-anchor="%s" font-weight="%s" fill="%s">%s</text>'
                 % (x, y, size, anchor, weight, fill, str(s).replace("&", "&amp;").replace("<", "&lt;")))

    def screen(x0, y0, title, sub_, p, h, pts, chain=None):
        w.append('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" fill="#eef2f5" stroke="#2b2622" stroke-width="1.2"/>' % (x0, y0, SW, SH))
        # the horizon (where a level floor meets the far distance): 15 degrees above the screen's middle
        hy = y0 + SH / 2.0 - math.tan(math.radians(PITCH)) / TAN_V * SH / 2.0
        w.append('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" fill="#e3dccb"/>' % (x0 + 0.6, hy, SW - 1.2, y0 + SH - hy - 0.6))
        w.append('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="#b9ae98" stroke-width="0.8"/>' % (x0, hy, x0 + SW, hy))

        def px(xy):
            return (x0 + SW / 2.0 + xy[0] * SW / 2.0, y0 + SH / 2.0 - xy[1] * SH / 2.0)

        if chain:
            sp = [on_screen(p, h, q) for q in chain]
            if all(sp):
                w.append('<polyline points="%s" fill="none" stroke="#d9b24a" stroke-width="5" stroke-linecap="round" stroke-linejoin="round" opacity="0.8"/>'
                         % " ".join("%.1f,%.1f" % px(xy) for xy in sp))
        fx = on_screen(p, h, [p[0], p[1], p[2]])
        hd = on_screen(p, h, [p[0], p[1] + 1.75, p[2]])
        if fx and hd:
            a, b = px(fx), px(hd)
            w.append('<polygon points="%.1f,%.1f %.1f,%.1f %.1f,%.1f" fill="#ffffff" stroke="#2b2622" stroke-width="0.8"/>'
                     % (a[0] - 5, a[1], a[0] + 5, a[1], b[0], b[1]))
        for q, kind, name in pts:
            xy = on_screen(p, h, q)
            colour = {"land": "#d9b24a", "wrong": "#d9b24a", "crown": "#c8472f", "mark": "#7a58b8", "via": "#b8743a"}[kind]
            if seen(xy):
                c = px(xy)
                if kind == "wrong":
                    w.append('<circle cx="%.1f" cy="%.1f" r="4" fill="none" stroke="%s" stroke-width="1.6" stroke-dasharray="2 2"/>' % (c[0], c[1], colour))
                else:
                    w.append('<circle cx="%.1f" cy="%.1f" r="5" fill="%s" stroke="#2b2622" stroke-width="0.8"/>' % (c[0], c[1], colour))
                    if name:
                        text(c[0] + 7, c[1] - 5, name, 9, "start", "bold", colour)
            elif kind != "wrong" or xy is not None:
                if xy is None:
                    ex, ey = x0 + SW / 2.0, y0 + SH - 6
                    label = (name or "") + " (뒤)"
                else:
                    cx_, cy_ = max(-1.0, min(1.0, xy[0])), max(-1.0, min(1.0, xy[1]))
                    ex, ey = px((cx_, cy_))
                    ex, ey = min(max(ex, x0 + 6), x0 + SW - 6), min(max(ey, y0 + 6), y0 + SH - 6)
                    label = (name or "") + (" (가림)" if xy.hidden and abs(xy[0]) <= 1 and abs(xy[1]) <= 1 else " (밖)")
                w.append('<rect x="%.1f" y="%.1f" width="8" height="8" fill="%s" opacity="0.9" transform="rotate(45 %.1f %.1f)"/>'
                         % (ex - 4, ey - 4, colour, ex, ey))
                if name:
                    anchor = "end" if ex > x0 + SW / 2.0 else "start"
                    text(ex + (-8 if anchor == "end" else 8), ey + 4, label, 9, anchor, "bold", colour)
        text(x0, y0 + SH + 14, title, 10, "start", "bold")
        text(x0, y0 + SH + 27, sub_, 9, "start", "normal", "#6b6258")

    y = 74.0
    text(LEFT, 36, "2-8 왕실 세공실 — 빛 순간이동 자리의 게임 카메라 화면 (스케치 · 손계산, 아무도 달려 보지 않음)", 17, "start", "bold")
    text(LEFT, 56, "폰 뒤 6 m · 15° 내려다보기 · 시야 60° · 16:9로 그린 점과 선(다락 · 진열대가 가리는 것은 셈에 넣음, 벽은 뺌). "
                   "금빛 원 = 빛 끝(받이 틀), 점선 고리 = 받침대가 한 칸 돌았을 때의 빛 끝, 구리 = 매단 거울판, 빨강 = 왕관, 보라 = 다음 보석. 화면 밖이면 가장자리의 마름모.", 10)
    width = LEFT * 2 + per_row * SW + (per_row - 1) * GAP
    for o, m in results:
        BOXES = solid_boxes(o)
        text(LEFT, y + 8, o["name"], 14, "start", "bold")
        y += 20
        cells = []
        p0 = o["way"][0]["p"]
        h0 = heading(p0, o["way"][1]["p"])
        cells.append(("입구에서 (북쪽을 보고)", "왕관 · 첫 보석", p0, h0,
                      [(o["crown"], "crown", "왕관"), (m["beams"][0]["jewel"], "mark", "첫 보석")], None))
        for b in m["beams"]:
            nm = b["name"].split(" (")[0]
            cells.append(("%s · 들어서기 전" % nm, "빛 쪽을 보고 (북쪽에서 %+.0f°)" % yaw(b["h"]), b["root"], b["h"],
                          [(b["mark_land"], "land", "빛 끝")] + [(v, "via", "거울") for v in b["vias"]]
                          + [(q, "wrong", None) for q in b["wrong"]] + [(o["crown"], "crown", "왕관")],
                          b["pts"]))
            cells.append(("%s · 내린 뒤" % nm, "카메라가 다음 길 쪽으로 %+.0f° 돈 화면" % b["turn"], b["land"], b["forward"],
                          [(b["mark"], "mark", b["mark_name"]), (o["crown"], "crown", "왕관")], None))
        for k, cell in enumerate(cells):
            if k and k % per_row == 0:
                y += SH + 44
            x0 = LEFT + (k % per_row) * (SW + GAP)
            screen(x0, y, cell[0], cell[1], cell[2], cell[3], cell[4], cell[5])
        y += SH + 52
    H = int(y + 10)
    svg = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 %d %d" width="%d" height="%d" font-family="Malgun Gothic, Apple SD Gothic Neo, sans-serif">'
           % (width, H, width, H), '<rect width="%d" height="%d" fill="#fbf6ea"/>' % (width, H)] + w + ["</svg>"]
    io.open(path, "w", encoding="utf-8", newline="\n").write("\n".join(svg) + "\n")
    return width, H


# ------------------------------------------------------------------------------------------------ main
if __name__ == "__main__":
    results = [(o, measure(o)) for o in OPTIONS]
    data = {
        "note": "2-8 왕실 세공실 구조 세 안의 스케치(R1123, 2026-12-20). jewel_workshop_options.py가 쓴 파일이다 - 숫자는 그 스크립트에서 고친다. "
                "손으로 잡은 대강이고 아무도 달려 보지 않았다. 그림: python .claude/skills/pawn-rush-section-design/scripts/structure_sheet.py "
                "<이 파일> Docs/PawnRush/Mockups/R1123_RoyalJewelWorkshop_Options.svg",
        "title": TITLE, "subtitle": SUBTITLE, "entry": "공방 문 (입구)", "exit": "출구 → 미니게임 2",
        "bands": [[7, "바닥 · 첫 다락"], [15, "가운데 다락"], [None, "높은 다락 · 왕관"]],
        "footnotes": FOOTNOTES,
        "options": [],
    }
    for o, m in results:
        BOXES = solid_boxes(o)
        data["options"].append(sheet_option(o, m))
    io.open(os.path.join(HERE, "jewel_workshop_options.json"), "w", encoding="utf-8", newline="\n").write(
        json.dumps(data, ensure_ascii=False, indent=1) + "\n")
    text_out = report(results)
    io.open(os.path.join(HERE, "jewel_workshop_numbers.txt"), "w", encoding="utf-8", newline="\r\n").write(text_out)
    sys.stdout.write(text_out)
    if len(sys.argv) > 1:
        print("drawn %s (%d x %d)" % ((sys.argv[1],) + sight_svg(results, sys.argv[1])))
