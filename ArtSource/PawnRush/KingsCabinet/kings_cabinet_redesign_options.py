# King's cabinet redesign (R1126 follow-up, 2026-12-20): three structure sketches as data for the skill's
# structure_sheet.py. Rough numbers by hand - nobody has run these. Writes kings_cabinet_redesign_options.json.
#   python kings_cabinet_redesign_options.py
#   python .claude/skills/pawn-rush-section-design/scripts/structure_sheet.py \
#       ArtSource/PawnRush/KingsCabinet/kings_cabinet_redesign_options.json Docs/PawnRush/Mockups/R1126_KingsCabinet_Redesign_Options.svg
import json, math, os

def pol(cx, cz, r, deg):
    """A point r from (cx, cz); deg clockwise from north (+z)."""
    a = math.radians(deg)
    return [round(cx + r * math.sin(a), 2), round(cz + r * math.cos(a), 2)]

def ring(cx, cz, r0, r1, a0, a1, step=6):
    n = max(1, int(abs(a1 - a0) / step))
    outer = [pol(cx, cz, r1, a0 + (a1 - a0) * i / n) for i in range(n + 1)]
    inner = [pol(cx, cz, r0, a1 + (a0 - a1) * i / n) for i in range(n + 1)]
    return outer + inner

def arc_way(cx, cz, r, a0, a1, y0, y1, step=8):
    n = max(1, int(abs(a1 - a0) / step))
    out = []
    for i in range(n + 1):
        p = pol(cx, cz, r, a0 + (a1 - a0) * i / n)
        out.append([p[0], round(y0 + (y1 - y0) * i / n, 2), p[1]])
    return out

# ---------------------------------------------------------------- A: the round registry
CX, CZ, R = 0, 30, 26
A_things = [
    {"circle": [CX, CZ, 25.9], "y": [0, 0.05], "fill": "floor", "label": "등록청 바닥", "label_at": [-15, 17], "cut": False},
    {"rect": [-9, 9, 8, 13], "y": [0, 5], "fill": "tan", "cut_label": "서가"},
    {"rect": [-9, 9, 15, 20], "y": [0, 5], "fill": "tan"},
    {"circle": [CX, CZ, 7], "y": [0, 17.6], "fill": "slate", "label": "문서 탑", "label_at": [-3.4, 26.5], "bold": True, "ink": "#ffffff", "cut_label": "문서 탑 17.6"},
    {"rect": [-1.6, 1.6, 23, 37], "y": [0, 2.2], "fill": "cream", "cut": False},
    {"rect": [-5, 5, 38, 50], "y": [0, 2.2], "fill": "gold", "cut": False},
    {"poly": ring(CX, CZ, 21.5, 26, -18, 18), "y": [0, 6.6], "fill": "violet", "cut_label": "순번판"},
    {"poly": ring(CX, CZ, 23, 26, 18, 74), "y": [6.6, 11], "fill": "brick", "cut": False},
    {"poly": ring(CX, CZ, 21, 26, 74, 98), "y": [0, 11], "fill": "wood", "label": "벽 회랑 11", "label_at": [31, 37], "cut_label": "벽 회랑 11"},
    {"rect": [7, 21, 28.6, 31.4], "y": [10.8, 11], "fill": "none", "dashed": True, "cut": False},
    {"circle": [3, 30, 2.2], "y": [11, 17.6], "fill": "copper", "cut": False},
    {"poly": [[-7, 31], [-19, 33], [-21, 42], [-14, 50], [-6, 52], [-6, 50], [-13, 48], [-19, 41], [-17, 35], [-7, 33]], "y": [17.6, 22], "fill": "none", "dashed": True,
     "label": "유리 관", "label_at": [-25, 46], "cut": False},
    {"poly": ring(CX, CZ, 19, 26, -16, 16), "y": [21.6, 22], "fill": "red", "dashed": True, "label": "국왕의 방 22", "label_at": [0, 58.6], "cut_label": "국왕의 방 22"},
]
A_way = [[0, 0, 0], [0, 0, 6],
         [-5, 0, 8], [-5, 0, 13], [4, 0, 14], [4, 0, 20], [0, 0, 22],             # ① the aisles
         [0, 0, 23], [0, 2.2, 37],                                                # ② under the tower, on the belt
         [0, 2.2, 38], [0, 2.2, 50],                                              # ③ the abacus bridge
         [0, 2.2, 51.5], [0, 6.6, 52.5], [3, 6.6, 54]]                            # ④ up the board
A_way += arc_way(CX, CZ, 24.6, 14, 74, 6.6, 11)                                   # ⑤ the rolling ladders
A_way += arc_way(CX, CZ, 23.5, 78, 90, 11, 11)                                    # the east gallery
A_way += [[21, 11, 30], [7.5, 11, 30],                                            # ⑥ the wire carrier
          [5, 11, 30], [3, 11, 30], [3, 17.6, 30],                                # ⑦ the paternoster
          [0, 17.6, 31], [-5, 17.6, 32],
          [-13, 18.5, 32.5], [-19, 19.5, 37], [-19, 20.5, 43], [-14, 21.5, 49], [-6, 22, 52],   # ⑧ the tube
          [0, 22, 54], [0, 22, 58]]
nL = len(arc_way(CX, CZ, 24.6, 14, 74, 6.6, 11)); nG = len(arc_way(CX, CZ, 23.5, 78, 90, 11, 11))
A_beats = [[3, "이동식 서가"], [7, "접수 롤러"], [9, "주판 다리"], [11, "순번판"], [14 + nL // 2, "굴림 사다리"],
           [14 + nL + nG, "전표 운반차"], [14 + nL + nG + 3, "파터노스터"], [14 + nL + nG + 7, "기송관 (따라붙는 구간)"]]

# ---------------------------------------------------------------- B: the machine's spine
B_things = [
    {"rect": [-16, 16, 4, 9], "y": [0, 5], "fill": "tan", "cut_label": "서가"},
    {"rect": [-4, 4, 15, 25], "y": [0, 3], "fill": "slate", "label": "기계 1", "ink": "#ffffff", "cut_label": "3"},
    {"rect": [-6, 6, 18.4, 21.6], "y": [0, 2.2], "fill": "cream", "cut": False},
    {"rect": [-4, 4, 27, 37], "y": [0, 6.6], "fill": "slate", "label": "기계 2", "ink": "#ffffff", "cut_label": "6.6"},
    {"rect": [6, 16, 24, 36], "y": [0, 2.2], "fill": "gold", "cut": False},
    {"rect": [15.5, 18, 36, 42], "y": [0, 6.6], "fill": "violet", "cut": False},
    {"rect": [8, 16, 37, 42], "y": [6.4, 6.6], "fill": "wood", "cut": False},
    {"rect": [-10, 10, 38.6, 41.4], "y": [6.4, 6.6], "fill": "none", "dashed": True, "cut": False},
    {"rect": [-18, -15.5, 41, 55], "y": [6.6, 11], "fill": "brick", "cut": False},
    {"rect": [-16, -8, 37, 42], "y": [0, 6.6], "fill": "wood", "cut": False},
    {"rect": [-16, -4, 54, 58], "y": [0, 11], "fill": "wood", "cut": False},
    {"rect": [-4, 4, 46, 60], "y": [0, 17.6], "fill": "slate", "label": "문서 탑", "label_at": [0, 48.5], "ink": "#ffffff", "cut_label": "문서 탑 17.6"},
    {"circle": [0, 56, 2.2], "y": [11, 17.6], "fill": "copper", "cut": False},
    {"poly": [[2, 51], [12, 50], [15, 56], [11, 62], [3, 63], [3, 61.5], [10, 60.5], [13, 56], [11, 52], [2, 53]], "y": [17.6, 22], "fill": "none", "dashed": True,
     "label": "유리 관", "label_at": [22, 57], "cut": False},
    {"rect": [-8, 8, 60, 66], "y": [21.6, 22], "fill": "red", "dashed": True, "label": "국왕의 방 22", "label_at": [-24.5, 63], "cut_label": "국왕의 방 22"},
]
B_way = [[0, 0, 0], [0, 0, 3], [-9, 0, 4.5], [-9, 0, 9], [-10, 0, 13], [-10, 0, 20],
         [-6, 0, 20], [6, 2.2, 20],
         [11, 2.2, 22], [11, 2.2, 24], [11, 2.2, 36],
         [14.5, 2.2, 39], [15, 6.6, 39.5], [12, 6.6, 40],
         [10, 6.6, 40], [-10, 6.6, 40],
         [-14, 6.6, 41], [-15.3, 6.6, 42], [-15.3, 11, 54],
         [-10, 11, 56], [-4, 11, 56], [0, 11, 56], [0, 17.6, 56],
         [1, 17.6, 52], [3, 17.6, 52], [12, 19, 51.5], [14, 20.5, 56], [10, 21.5, 61], [2, 22, 62],
         [0, 22, 63], [0, 22, 66]]
B_beats = [[2, "이동식 서가"], [6, "접수 롤러"], [9, "주판 다리"], [11, "순번판"], [14, "전표 운반차"],
           [17, "굴림 사다리"], [21, "파터노스터"], [25, "기송관 (따라붙는 구간)"]]

# ---------------------------------------------------------------- C: the built S, made smaller
FX, FZ, FR = 12, 20, 9          # the fan's drum
MX, MZ, MR = -13, 42, 8         # the half-moon
C_things = [
    {"rect": [-22, 22, 3, 5], "y": [0, 5], "fill": "stone", "label": "창구", "label_at": [-15, 1.3], "cut": False},
    {"circle": [FX, FZ, 5], "y": [0, 3], "fill": "slate", "label": "분류 원통", "ink": "#ffffff", "cut_label": "원통"},
    {"poly": ring(FX, FZ, 5, 13, 90, 180), "y": [0, 1.47], "fill": "cream", "cut": False},
    {"poly": ring(FX, FZ, 5, 13, 0, 90), "y": [0, 2.93], "fill": "tan", "cut": False},
    {"rect": [-12, 12, 29, 37], "y": [0, 4.4], "fill": "wood", "label": "필경청 4.4", "label_at": [3, 38.6], "cut_label": "필경청 4.4"},
    {"rect": [-13.5, -12, 29, 37], "y": [4.4, 8.8], "fill": "brick", "cut": False},
    {"poly": ring(MX, MZ, 4, 12, 180, 360), "y": [0, 8.8], "fill": "copper", "label": "반달 회랑 8.8", "label_at": [-17, 56], "cut_label": "반달 회랑 8.8"},
    {"circle": [MX, MZ, 3.9], "y": [0, 0.1], "fill": "dark", "label": "회의실", "ink": "#ffffff", "cut": False},
    {"rect": [-13, 2, 46, 54], "y": [0, 8.8], "fill": "copper", "cut": False},
    {"rect": [2, 6, 44, 56], "y": [0, 13.2], "fill": "slate", "cut_label": "13.2"},
    {"rect": [6, 22, 44, 56], "y": [0, 0.1], "fill": "dark", "label": "문서 우물", "ink": "#ffffff", "cut_label": "우물"},
    {"rect": [16, 22, 46, 52], "y": [0, 17.6], "fill": "wood", "cut": False},
    {"rect": [4, 24, 60, 68], "y": [21.6, 22], "fill": "red", "dashed": True, "label": "국왕의 방 22", "cut_label": "국왕의 방 22"},
]
C_way = [[0, 0, 0], [0, 0, 3], [0, 0, 7], [6, 0, 9], [10, 0, 10], [12, 1.47, 11]]
C_way += arc_way(FX, FZ, 9, 172, 98, 1.47, 1.47)
C_way += [[21, 2.93, 21]] + arc_way(FX, FZ, 9, 82, 8, 2.93, 2.93) + [[11, 4.4, 32]]
C_way += [[-11, 4.4, 33], [-12.2, 4.4, 33], [-13.4, 8.8, 33]]
C_way += arc_way(MX, MZ, 8, 188, 352, 8.8, 8.8)
C_way += [[-6, 8.8, 50], [1, 8.8, 50], [4, 13.2, 50], [7, 13.2, 50], [12, 15.4, 50], [17, 17.6, 50], [19, 17.6, 54], [19, 22, 60.5], [12, 22, 64], [10, 22, 68]]
nC1 = 6 + len(arc_way(FX, FZ, 9, 172, 98, 1.47, 1.47))
nC2 = nC1 + 1 + len(arc_way(FX, FZ, 9, 82, 8, 2.93, 2.93)) + 1
nC3 = nC2 + 3 + len(arc_way(MX, MZ, 8, 188, 352, 8.8, 8.8))
C_beats = [[1, "창구"], [8, "단 1"], [nC1 + 4, "단 2"], [nC2 - 1, "필경청"], [nC2 + 2, "오르는 벽"], [nC2 + 12, "반달 회랑"],
           [nC3 + 2, "칸막이 오르기"], [nC3 + 5, "우물 (따라붙는 구간)"]]

data = {
    "note": "국왕 집무실 개편 구조안 셋(R1126 뒤, 2026-12-20). 사용자가 고르시기 전의 스케치 - 지어진 것이 아니다. kings_cabinet_redesign_options.py가 쓴다.",
    "title": "3-5 국왕 집무실 개편 — 구조 세 안 (스케치)",
    "subtitle": "방의 모양과 그 안을 지나는 한 줄 길, 장치가 놓일 자리만. 수치는 대강이고 손으로 잡았다(아무도 달려 보지 않았다). 세 안 모두 같은 축척, 북쪽이 위. 지금 지어진 건물은 80 × 112 m다.",
    "entry": "앞 구간에서 (입구)", "exit": "출구",
    "bands": [[5, "바닥 ~ 4.4 m"], [12, "벽 회랑 높이 (6.6 ~ 11 m)"], [None, "탑 위 · 국왕의 방 (17.6 ~ 22 m)"]],
    "footnotes": [
        "동그라미 번호는 장치가 놓일 자리다. 세 안 모두 서로 다른 기계 장치 여덟을 한 번씩만 쓴다(같은 장치를 되풀이하지 않는다). 점선은 머리 위에 뜬 것(줄 · 유리 관 · 국왕의 방).",
        "'한 번에 오르는 높이 6.6 m' 알림은 파터노스터(승강기)에 타고 오르는 높이다 - 손으로 오르는 곳은 4.4 m가 가장 높다.",
        "쉬운 길은 그리지 않았다 - 새 맵에는 두지 않기로 한 팀원의 결정(12-09)대로다.",
    ],
    "options": [
        {"name": "안 A — 둥근 등록청과 문서 탑", "recommended": True,
         "skeleton": "둥근 등록청 한가운데의 문서 탑을 밑으로 꿰고, 북벽을 타고 올라 벽을 따라 돌고, 줄에 매달려 탑으로 건너와, 탑 꼭대기에서 유리 관에 실려 국왕의 방으로",
         "room": {"circle": [CX, CZ, R], "ceiling": 30}, "things": A_things, "way": A_way, "beats": A_beats, "cut": {"look": "west", "title": "동쪽에서 본 옆모습 (남 → 북)"},
         "notes": [["뼈대", "바닥(남 → 북, 탑 밑을 꿴다) → 북벽을 오른다 → 동쪽 벽을 따라 돈다 → 공중으로 탑에 건너온다 → 탑을 오른다 → 관에 실려 북쪽 국왕의 방. 탑을 세 번 만난다: 밑 · 허리 · 꼭대기."],
                   ["좋은 점", "지름 52 m 한 방. 어디서든 탑과 국왕의 방, 다음 장치가 보인다. 바닥 넓이가 지금의 4분의 1. 장치 없이 달리는 곳이 한 번에 10 m를 넘지 않는다. 길이 벽 · 줄 · 관으로 공중에 그려져 한눈에 읽힌다."],
                   ["걸리는 점", "둥근 홀이 대계단 · 천문대에 이어 세 번째다. 서쪽 절반은 달리는 길이 없고 유리 관만 지나간다(보이기만 하는 곳). 장치 여덟을 전부 새로 만든다."]]},
        {"name": "안 B — 결재 기계의 등뼈",
         "skeleton": "긴 홀 한가운데에 누운 결재 기계를 좌우로 세 번 넘나들며(속으로 → 위로 → 탑으로) 북쪽 끝 국왕의 방으로",
         "room": {"rect": [-18, 18, 0, 66], "ceiling": 28}, "things": B_things, "way": B_way, "beats": B_beats, "cut": {"look": "west", "title": "동쪽에서 본 옆모습 (남 → 북)"},
         "notes": [["뼈대", "서쪽 통로 → 기계 속을 꿰어 동쪽으로 → 동쪽 벽을 올라 → 줄에 매달려 기계 위를 넘어 서쪽으로 → 서쪽 벽을 올라 → 문서 탑으로 건너가 오르고 → 관에 실려 국왕의 방."],
                   ["좋은 점", "36 × 66 m 네모 홀이라 짓기가 가장 쉽고 관청답다. 기계를 넘을 때마다 방식이 다르다. 장치 사이 간격은 A와 같다."],
                   ["걸리는 점", "좌우로 엇갈려 건너는 뼈대는 초상화 회랑 · 깃발 연무뜰과 닮았다. 북쪽으로 갈수록 기계가 높아져 건너편 통로가 가린다(헤맨다고 하신 회랑과 같은 약점)."]]},
        {"name": "안 C — 지금 S자를 줄여 쓰기",
         "skeleton": "지금 지어진 S자(부채꼴 분류청 → 필경청 → 반달 회랑 → 문서 우물)를 마당을 없애고 60 %로 줄인 뒤 장치만 새것으로 바꾼다",
         "room": {"rect": [-26, 26, 0, 70], "ceiling": 26}, "things": C_things, "way": C_way, "beats": C_beats, "cut": {"look": "west", "title": "동쪽에서 본 옆모습 (남 → 북)"},
         "notes": [["뼈대", "창구 → 원통을 끼고 도는 두 단 → 곧은 필경청 → 벽 → 반달 회랑 → 칸막이 위 → 우물 → 국왕의 방. 지금과 같은 순서."],
                   ["좋은 점", "문서 우물 · 국왕의 방 · 지붕과 방의 코드를 살린다. 가장 빨리 다시 달려 보실 수 있다."],
                   ["걸리는 점", "'코스가 너무 단순하다'고 하신 그 S자가 그대로다. 평평한 바닥을 걷다가 장치를 만나는 흐름이 남고, 닫힌 방(접수실 · 회의실 · 문서고)이 여전히 자리를 차지한다."]]},
    ],
}
out = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'kings_cabinet_redesign_options.json')
json.dump(data, open(out, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print('wrote', out)
