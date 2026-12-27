# 1-6 Royal Ice Pond (Early_1-6_RoyalIcePond, R1120) - the three structure options of the level design's structure step.
# Sketch numbers, set by hand; nobody has run any of this. One place for them: this script writes
#   royal_ice_pond_options.json       - read by the skill's structure_sheet.py (plan, cut, height along the way)
#   royal_ice_pond_options_numbers.txt - the extra checks of the 12-18 path visibility analysis
# The sheet:
#   python .claude/skills/pawn-rush-section-design/scripts/structure_sheet.py \
#          ArtSource/PawnRush/RoyalIcePond/royal_ice_pond_options.json Docs/PawnRush/Mockups/R1120_RoyalIcePond_Options.svg --png
#
# Frame: x east, z north (the way in), metres. Heights here are the concept's: the ice is 0, the stone bank and the
# entry 4.4, the slide tower's deck (the exit) 8.8. In the section frame (entry at 0) subtract 4.4 from every height.
import io, json, math, os

HERE = os.path.dirname(os.path.abspath(__file__))
CX, CZ = 0.0, 62.0             # the pond bowl's centre
R_WALL, R_ICE, R_RIM = 40.0, 32.0, 50.0   # bank wall (water's edge), ice disc, outer edge of the bank top
BANK, MOUND, DECK, ROOF = 4.4, 6.6, 8.8, 15.0
TOWER = (-6.0, 6.0, 105.0, 117.0)         # the slide tower's frame, the end landmark
SNOW, SLOPE, ICE = "#eef2f4", "#d5dee4", "#f7fbfd"


# ---------------------------------------------------------------- shapes
def ring(r0, r1, a0, a1, cx=CX, cz=CZ, n=None):
    # a sector of a ring (angles in degrees, 0 = east, 90 = north)
    n = n or max(4, int(abs(a1 - a0) / 4))
    outer = [[round(cx + r1 * math.cos(math.radians(a0 + (a1 - a0) * k / n)), 2), round(cz + r1 * math.sin(math.radians(a0 + (a1 - a0) * k / n)), 2)] for k in range(n + 1)]
    inner = [[round(cx + r0 * math.cos(math.radians(a1 - (a1 - a0) * k / n)), 2), round(cz + r0 * math.sin(math.radians(a1 - (a1 - a0) * k / n)), 2)] for k in range(n + 1)]
    return outer + inner


def arc(r, a0, a1, cx=CX, cz=CZ):
    n = max(3, int(abs(a1 - a0) / 5))
    return [[round(cx + r * math.cos(math.radians(a0 + (a1 - a0) * k / n)), 2), round(cz + r * math.sin(math.radians(a0 + (a1 - a0) * k / n)), 2)] for k in range(n + 1)]


def strip(points, width):
    # a band of the given width along a line through the points (a cut lane, a sled run, a bridge)
    h, left, right = width / 2.0, [], []
    for i, p in enumerate(points):
        a = points[max(i - 1, 0)]
        b = points[min(i + 1, len(points) - 1)]
        dx, dz = b[0] - a[0], b[1] - a[1]
        d = math.hypot(dx, dz)
        nx, nz = -dz / d, dx / d
        scale = 1.0
        if 0 < i < len(points) - 1:
            d1 = (p[0] - a[0], p[1] - a[1])
            l1 = math.hypot(*d1)
            scale = 1.0 / max((d1[0] * dx + d1[1] * dz) / (l1 * d), 0.6)
        left.append([round(p[0] + nx * h * scale, 2), round(p[1] + nz * h * scale, 2)])
        right.append([round(p[0] - nx * h * scale, 2), round(p[1] - nz * h * scale, 2)])
    return left + right[::-1]


def room():
    # the bowl's bank (radius 50) with the entry court to the south and the tower's terrace to the north
    lo = math.degrees(math.atan2(-math.sqrt(R_RIM ** 2 - 18 ** 2), 18))
    hi = math.degrees(math.atan2(math.sqrt(R_RIM ** 2 - 24 ** 2), 24))
    pts = [[-18, 0], [18, 0]] + arc(R_RIM, lo, hi) + [[24, 128], [-24, 128]] + arc(R_RIM, 180 - hi, 180 - lo)
    return {"poly": pts, "fill": SNOW}


def label(text, at, size=8):
    # a name on the plan with nothing drawn under it
    return {"rect": [at[0], at[0], at[1], at[1]], "fill": "none", "label": text, "label_at": at, "size": size, "cut": False}


def thing(shape, **kw):
    t = dict(shape)
    t.update(kw)
    return t


def rect(x0, x1, z0, z1):
    return {"rect": [x0, x1, z0, z1]}


def circle(x, z, r):
    return {"circle": [x, z, r]}


def poly(pts):
    return {"poly": pts}


def bank(stone, slopes):
    # the bank top: stone where it is walked (or the terrace), a 26 degree snow slope (no walking, no grabbing) elsewhere
    out = []
    for a0, a1 in slopes:
        out.append(thing(poly(ring(R_WALL, R_RIM, a0, a1)), fill=SLOPE, cut=False))
    for a0, a1, label in stone:
        t = thing(poly(ring(R_WALL, R_RIM, a0, a1)), fill="stone", cut=False)
        if label:
            mid = math.radians((a0 + a1) / 2.0)
            t.update(label=label, label_at=[round(CX + 45 * math.cos(mid), 1), round(CZ + 45 * math.sin(mid), 1)], size=8)
        out.append(t)
    return out


def common_front():
    # the bowl: water up to the bank wall, the ice disc in it, the entry court, the north terrace
    return [
        thing(rect(-18, 18, 0, 22), y=[0, BANK], fill="stone", label="입구 마당 (둑 4.4)", label_at=[0, 5.5], size=9, cut_label="입구 둑 4.4"),
        thing(rect(-24, 24, 103, 128), y=[0, BANK], fill="stone", cut_label="북쪽 둑 4.4"),
        thing(circle(CX, CZ, R_WALL), y=[-0.8, -0.3], fill="water", cut=True, cut_label="물"),
        thing(circle(CX, CZ, R_ICE), y=[-0.3, 0], fill=ICE, cut_label="얼음 0"),
    ]


def common_back(slide_to, slide_label_at):
    return [
        thing(poly(strip([[0, 106], slide_to], 3.2)), y=[0, DECK], fill="tan", label="활강로 (길 아님)", label_at=slide_label_at, size=8, cut=False),
        thing(rect(*TOWER), y=[BANK, ROOF], fill="wood", label="썰매 활강대 탑", label_at=[0, 114], size=9, bold=True, cut_label="활강대 탑 (끝 표지물) 15"),
        thing(rect(-3, 3, 117, 128), y=[DECK - 0.4, DECK], fill="wood", cut=False),
    ]


def lane(points, width=6.5):
    return thing(poly(strip(points, width)), fill="water", cut=False)


def floes(points):
    # cut ice cakes floating in a lane (drawn only - what they do is the device step's)
    return [thing(rect(x - 1.4, x + 1.4, z - 1.1, z + 1.1), fill="cream", cut=False) for x, z in points]


def rails(a, b):
    return thing(poly(strip([a, b], 0.9)), fill="iron", cut=False)


def holes(points):
    return [thing(circle(x, z, 0.9), fill="dark", cut=False) for x, z in points]


# ---------------------------------------------------------------- the options
A_WAY = [
    [0, BANK, 0], [0, BANK, 10], [-10, BANK, 16], [-20, BANK, 21],
    [-26, 5.6, 24.5], [-31, MOUND, 28], [-36, 5.6, 32], [-40, BANK, 37.5],          # 5: over the ice house's mound
    [-44, MOUND, 44], [-44, MOUND, 47.5],                                              # 9: the sled hill's top
    [-24, 0, 52],                                                                      # the sled lands on the ice
    [-15, 0, 45.5], [-5, 0, 41.5], [7, 0, 41], [17, 0, 45], [23.5, 0, 53],            # 12: across the saw rails
    [25.5, 0, 62], [24, 0, 71],                                                        # 16: the floes across the east lane
    [18, 0, 78], [11, 0, 83],                                                          # 18: the fishing holes
    [4, 0, 85],                                                                        # 20: the chute's foot
    [3, BANK, 104.5], [3, DECK, 105.5], [0, DECK, 111], [0, DECK, 128]]
A_EASY = A_WAY[:8] + [[-33.5, 2.2, 45.5], [-25.5, 0.2, 50.5]] + A_WAY[10:22] + [
    [10, BANK, 105], [10, DECK, 124.5], [0, DECK, 128]]
A = {
    "name": "안 A — 둑에서 썰매로, 얼음 위로 정자를 돌아",
    "recommended": True,
    "skeleton": "남쪽 둑에서 얼음 창고 둔덕을 넘어 서쪽 썰매 언덕에서 얼음판으로 내리꽂히고, 톱이 남긴 얼음 띠를 따라 가운데 정자 섬을 남쪽 · 동쪽으로 크게 돌아, 맞은편 홈통을 거슬러 활강대 탑으로 오른다",
    "room": room(),
    "things": common_front() + bank(
        [(195, 292, "둑길 (돌 띠)"), (58, 122, None)],
        [(122, 195), (292, 418)]) + [
        thing(circle(-31, 28, 6.5), y=[BANK, MOUND], fill="dark", label="얼음 창고 둔덕", label_at=[-43, 24.5], size=8, cut_label="빙고 둔덕 6.6"),
        thing(poly(ring(41, 49, 192, 207)), y=[BANK, MOUND], fill="wood", label="썰매 언덕", label_at=[-50.5, 40], size=8, cut_label="썰매 언덕 6.6"),
        thing(poly(strip([[-42, 48], [-24, 52]], 4.5)), y=[0, MOUND], fill="wood", cut=False),
        thing(poly(ring(11, R_ICE + 0.5, 92, 150)), fill="water", cut=False),    # the north-west, already harvested - the short way's block
        thing(circle(CX, CZ, 11), fill="water", cut=False),                       # the pavilion's moat
        lane([[10.8, 63.9], [35.4, 68.2]]),                                       # 16: the east lane the floes cross
        thing(circle(CX, CZ, 5), y=[0, 3.0], fill="brick", label="정자", label_at=[0, 61], size=8, cut_label="정자 3"),
        rails([-3.1, 50.4], [-8.3, 31.0]), rails([3.1, 50.4], [8.3, 31.0]),
        label("톱 레일", [0, 35]),
        label("다 떠 간 자리 (물)", [-21, 84]),
        label("스케이트장 (길 아님)", [-21.5, 66]),
        label("얼음 조각", [33, 62]),
        label("낚시 구멍", [25, 83]),
        thing(poly(strip([[4, 85], [3, 104.5]], 3.6)), y=[0, BANK], fill="copper", label="홈통", label_at=[-2, 96], size=8, cut_label="홈통"),
        thing(rect(9, 17, 100, 108), y=[BANK, 13], fill="iron", label="집게 크레인", label_at=[21, 104], size=8, cut=False),
    ] + floes([[25.3, 64], [24.9, 66.5], [24.4, 69]]) + holes([[20, 76.5], [17.5, 79.5], [15, 81.5], [20.5, 80], [16, 77]]) + common_back([-19, 70], [-14, 88]),
    "way": A_WAY,
    "beats": [[5, "얼음 창고 둔덕"], [9, "썰매 언덕"], [12, "톱 레일 얼음판"], [16, "얼음 조각"], [18, "낚시 구멍"], [20, "홈통 · 활강대 탑"]],
    "easy": A_EASY,
    "cut": {"look": "west"},
    "notes": [
        ["좋은 점", "길의 절반쯤이 얼음 위 — 장소의 규칙(미끄러운 바닥이 잘려 나감)이 코스의 몸통이 된다. 앞 90 m 둑길에서 연못 전체와 탑이 내려다보이고, 얼음 위에서는 정자 건너편의 앞사람이 보인다. 닫힌 곳 없음, 손으로 오르기는 탑 한 번(4.4 m)"],
        ["걸리는 점", "정자를 크게 도는 동안(톱 레일 → 얼음 조각) 탑이 옆으로 빠진다. 정자 섬을 감는 곡선이 대계단의 나선과 닮아 보일 수 있다(오르지 않고 얼음 바닥에서 한 번, 둑과 반대로 감아 S자). 서쪽 스케이트장은 길이 아니라 난간으로 막는다"],
        ["쉬운 길", "썰매 언덕 옆 얼음꾼 비탈(12°) → 물길엔 크레인이 놓는 덩어리 다리 → 홈통(12.7°) → 탑 동쪽 썰매 비탈(12.7°)"],
    ],
    "check": {"rides": [[9, 10]], "climbs_by_hand": [21], "closed": "없음 — 얼음 창고는 둔덕 위로 지난다",
              "plates": "입구 마당(36 × 20 m) · 빙고 둔덕 꼭대기 · 썰매 언덕 판(6.6) · 착지 얼음 마당(서쪽) · 얼음 조각 건너편 동쪽 얼음 · 낚시 구멍 마당 · 탑 갑판(12 × 12 m)",
              "shortcuts": ["둑 → 얼음: 둘레 물길 8 m + 4.4 m 돌 둑 벽(못 잡는 면) — 썰매 언덕으로만 내려간다(뛰어내리면 물, 체크포인트)",
                            "서쪽 둑길 → 북쪽 둑(탑): 둑길은 썰매 언덕에서 끝나고, 그 북쪽은 26° 눈 비탈(걷지도 잡지도 못함)",
                            "입구 마당 → 동쪽 둑 → 탑: 동쪽 둑 전체가 26° 눈 비탈",
                            "착지 → 홈통(정자 북쪽으로 질러가기): 북서쪽은 다 떠 간 물(20 m 넘게), 정자 둘레 물길 6 m — 얼음 위로는 남쪽 · 동쪽으로 도는 길 하나만 남는다"]},
}

B_WAY = [
    [0, BANK, 0], [0, BANK, 8], [0, MOUND, 15], [0, MOUND, 18],                       # 3: the sled hill on the entry court
    [-6, 0, 38],                                                                       # the sled lands on the ice
    [-15, 0, 44], [-22, 0, 52], [-24, 0, 62], [-20, 0, 73], [-9, 0, 77],
    [-4, 0, 71], [-2, 0, 67.5], [-2, 3.0, 66.8], [2, 3.0, 64.5],                       # 10: floes across the moat, the eaves
    [21, 5.2, 69], [40, BANK, 74],                                                     # 14: the arch bridge
    [44, BANK, 82], [38, MOUND, 92], [30, BANK, 99], [16, BANK, 104], [5, BANK, 104.5],
    [5, DECK, 105.5], [0, DECK, 111], [0, DECK, 128]]
B_EASY = B_WAY[:2] + [[-5, BANK, 9], [-7, 2.4, 17.7], [-9, 0.4, 26.4], [-7, 0.2, 33], [-6, 0, 38]] + B_WAY[5:10] + [
    [3, 3.0, 68]] + B_WAY[14:20] + [[10, BANK, 105], [10, DECK, 124.5], [0, DECK, 128]]
B = {
    "name": "안 B — 얼음부터, 정자 섬을 돌아 다리로",
    "skeleton": "입구 마당의 썰매 언덕에서 곧장 얼음판으로 내리꽂혀, 얼음 띠를 따라 정자 섬을 서쪽으로 반 바퀴 감고, 물길의 얼음 조각을 건너 정자 지붕에 올라, 아치 돌다리로 동쪽 둑에 건너 얼음 창고 둔덕을 넘어 활강대 탑으로",
    "room": room(),
    "things": common_front() + bank(
        [(250, 290, None), (8, 58, "동쪽 둑길"), (58, 122, None)],
        [(122, 250), (290, 368)]) + [
        thing(rect(-4.5, 4.5, 12, 21), y=[BANK, MOUND], fill="wood", label="썰매 언덕", label_at=[11, 15], size=8, cut_label="썰매 언덕 6.6"),
        thing(poly(strip([[0, 20], [-6, 38]], 4.5)), y=[0, MOUND], fill="wood", cut=False),
        lane([[8, 28], [2, 40], [-4, 50], [-6.5, 53]]),                           # east of the band - the uncut field beyond
        thing(circle(CX, CZ, 11), fill="water", cut=False),                       # the moat the floes cross
        thing(poly([[-3, 72]] + [[-3, 83], [-1, 94.6]] + arc(32.6, 92, 0) + [[11, 62]]), fill="water", cut=False),   # harvested
        lane([[-33, 80], [-15, 83], [-2, 82]]),                                   # north of the skating court
        thing(circle(CX, CZ, 5), y=[0, 3.0], fill="brick", label="정자 지붕 3", label_at=[0, 61], size=8, cut_label="정자 3"),
        thing(poly(strip([[2, 64.5], [21, 69], [40, 74]], 4.0)), y=[3.0, 5.2], fill="stone", label="아치 돌다리", label_at=[22, 64], size=8, cut_label="돌다리 5.2"),
        rails([-23, 40], [-9, 50]), rails([-28, 47], [-14, 56]),
        label("톱 레일", [-26, 41]),
        thing(circle(-25, 67, 3.0), fill="gold", label="회전 기둥", label_at=[-25, 71.5], size=8, cut=False),
        label("다 떠 간 자리 (물)", [18, 84]),
        label("아직 안 자른 얼음 (길 아님)", [14, 44]),
        label("덩어리 더미 (길 아님)", [-17, 89]),
        thing(circle(37, 92, 6.5), y=[BANK, MOUND], fill="dark", label="얼음 창고 둔덕", label_at=[25, 88], size=8, cut_label="빙고 둔덕 6.6"),
        thing(rect(14, 22, 96, 103), y=[BANK, 13], fill="iron", label="집게 크레인", label_at=[18, 99.5], size=8, ink="#ffffff", cut=False),
    ] + floes([[-6.5, 73], [-4, 70], [-2, 67.5], [6, 70.5], [-8.5, 66]]) + common_back([-18, 88], [-14, 97]),
    "way": B_WAY,
    "beats": [[3, "썰매 언덕"], [5, "톱 레일 얼음판"], [7, "스케이트 회전 기둥"], [10, "정자 물길 · 처마"], [14, "아치 돌다리"], [17, "얼음 창고 둔덕"], [20, "활강대 탑"]],
    "easy": B_EASY,
    "cut": {"look": "west"},
    "notes": [
        ["좋은 점", "첫 비트가 썰매라 출발 직후 열두 명이 한 언덕에 몰린다. 얼음 → 정자 지붕 → 돌다리 → 둑으로 높이가 고르게 오르고, 둑에서 지나온 얼음판이 내려다보인다. 닫힌 곳 없음"],
        ["걸리는 점", "따라붙는 구간 자리(뒤쪽)가 둑이라 컨셉의 '낚시 구멍 덮개'(얼음 위)를 못 쓴다 — 다른 씨앗이 필요. 뒷사람은 앞사람을 올려다본다. 손으로 오르기 둘(처마 3 m · 탑 4.4 m). 끝 50 m가 평평한 둑"],
        ["쉬운 길", "썰매 옆 얼음꾼 비탈(12.6°) → 물길엔 덩어리 다리 → 처마 밑 돌계단(11.6°) → 돌다리(7°) → 탑 동쪽 썰매 비탈"],
    ],
    "check": {"rides": [[3, 4]], "climbs_by_hand": [12, 21], "closed": "없음 — 얼음 창고는 둔덕 위로 지난다",
              "plates": "입구 마당 · 썰매 언덕 판(6.6) · 착지 얼음 마당 · 스케이트 마당 · 정자 지붕(지름 10 m, 3) · 동쪽 둑(폭 10 m) · 빙고 둔덕 · 탑 갑판",
              "shortcuts": ["입구 마당 → 동쪽 둑: 남동쪽 둑은 26° 눈 비탈",
                            "얼음 → 동쪽 둑: 둘레 물길 8 m + 돌 둑 벽(못 잡는 면) — 돌다리로만",
                            "얼음 띠 → 정자: 정자 둘레 물길 6 m — 얼음 조각으로만. 돌다리 밑은 다 떠 간 물",
                            "동쪽 둑 → 탑: 길이 곧 둑이라 막을 것 없음(빙고 둔덕을 넘는 것이 비트)"]},
}

C_WAY = [
    [0, BANK, 0], [0, BANK, 8], [-10, BANK, 15], [-20, BANK, 20],
    [-25, MOUND, 26.5], [-24, MOUND, 29.5],                                            # 5: the sled hill, south-west
    [-12, 0, 42],                                                                      # the sled lands on the ice
    [-1, 0, 44], [10, 0, 46], [18, 0, 50], [25, 0, 55],                               # 10: the crane and the chute's foot
    [44, BANK, 61], [46, BANK, 66], [45, BANK, 74], [41, BANK, 79],                   # 12: through the ice house's loading hall
    [23, 5.2, 77.5], [6, 3.0, 75.8], [-5, 3.0, 76.5],                                  # the arch bridge, the pavilion roof
    [-30, BANK, 92], [-20, BANK, 102], [-5, BANK, 104.5],                              # 17: the crossing to the north-west bank
    [-5, DECK, 105.5], [0, DECK, 111], [0, DECK, 128]]
C_EASY = C_WAY[:4] + [[-19, 2.4, 28.8], [-17, 0.4, 37.5]] + C_WAY[6:20] + [[10, BANK, 105], [10, DECK, 124.5], [0, DECK, 128]]
C = {
    "name": "안 C — 연못을 두 높이로 Z자",
    "skeleton": "남서쪽 썰매 언덕에서 얼음판에 내리꽂혀 연못의 남쪽 반을 얼음 위로 동쪽으로 건너고, 홈통으로 동쪽 둑에 올라 얼음 창고 반입실을 지나, 북쪽 반을 아치 돌다리 · 정자 지붕 · 건넘판으로 서쪽으로 되건너 활강대 탑으로",
    "room": room(),
    "things": common_front() + bank(
        [(225, 292, "둑길"), (350, 388, "동쪽 둑"), (112, 140, None), (58, 122, None)],
        [(140, 225), (292, 350), (28, 58)]) + [
        thing(rect(-30, -20, 24, 32), y=[BANK, MOUND], fill="wood", label="썰매 언덕", label_at=[-36, 22], size=8, cut_label="썰매 언덕 6.6"),
        thing(poly(strip([[-23, 31], [-12, 42]], 4.5)), y=[0, MOUND], fill="wood", cut=False),
        thing(poly([[-32.6, 52], [-16, 50.5], [-4, 50.5], [8, 52], [18, 56.5], [24, 60.5], [32.4, 64.5]] + arc(32.6, 4.4, 196)), fill="water", cut=False),  # harvested
        lane([[-28, 35.5], [-6, 36.5], [12, 39.5], [31, 46]]),                    # south of the band - the uncut field beyond
        lane([[21.5, 42.5], [17.75, 50.5], [14.5, 57]]),                          # 3: the lane the floes cross
        thing(circle(0, 75, 6), y=[0, 3.0], fill="brick", label="정자 지붕 3", label_at=[0, 74], size=8, cut_label="정자 3"),
        thing(poly(strip([[41, 79], [23, 77.5], [6, 75.8]], 4.0)), y=[3.0, 5.2], fill="stone", label="아치 돌다리", label_at=[24, 82], size=8, cut_label="돌다리 5.2"),
        thing(poly(strip([[-5, 76.5], [-30, 92]], 3.0)), y=[3.0, BANK], fill="wood", label="건넘판", label_at=[-12, 85.5], size=8, cut=False),
        thing(poly(ring(R_ICE - 9, R_ICE - 2, 52, 74)), fill=ICE, cut=False),    # where the sleds come down (not the way)
        rails([-4, 37], [-4, 51]), rails([4, 38], [4, 52]),
        label("톱 레일", [0, 33.5]),
        label("다 떠 간 자리 (물)", [-16, 66]),
        label("아직 안 자른 얼음", [16, 34.5]),
        thing(poly(strip([[25, 55], [44, 61]], 3.6)), y=[0, BANK], fill="copper", label="홈통", label_at=[33, 53], size=8, cut_label="홈통"),
        thing(rect(44, 50, 50, 57), y=[BANK, 13], fill="iron", label="크레인", label_at=[47, 48], size=8, cut=False),
        thing(rect(41.5, 49, 65, 75), y=[BANK, 8.4], fill="dark", label="빙고 반입실", label_at=[35.5, 70], size=8, cut_label="빙고 반입실"),
    ] + floes([[20.5, 45], [19, 48], [17.5, 51.5], [16, 54.5]]) + common_back([14, 88], [22, 92]),
    "way": C_WAY,
    "beats": [[5, "썰매 언덕"], [7, "톱 레일 얼음판"], [9, "얼음 조각"], [10, "집게 크레인 · 홈통"], [12, "얼음 창고 반입실"], [17, "정자 → 북서 둑 건넘판"], [20, "활강대 탑"]],
    "easy": C_EASY,
    "cut": {"look": "west"},
    "notes": [
        ["좋은 점", "연못을 두 높이로 건너 길이 가장 다채롭다(얼음 → 홈통 → 빙고 → 다리 → 정자 지붕 → 건넘판). 북쪽 반을 건너는 앞사람과 남쪽 얼음판의 뒷사람이 서로 보인다"],
        ["걸리는 점", "얼음 위는 남쪽 반 약 60 m뿐. 큰 꺾임 둘(동쪽 둑 · 북서 둑). 빙고 반입실 8 m가 닫힌 곳. 깃발 연무뜰의 '숲 밑 한 번, 숲 위 한 번'과 문장이 닮았다. 따라붙는 구간 씨앗(낚시 구멍)이 다리 위로 바뀐다"],
        ["쉬운 길", "썰매 옆 얼음꾼 비탈(12.7°) → 물길엔 덩어리 다리 → 홈통(12.5°) → 돌다리 · 건넘판(7° 안쪽) → 탑 동쪽 썰매 비탈"],
    ],
    "check": {"rides": [[5, 6]], "climbs_by_hand": [21], "closed": "얼음 창고 반입실 8 m (앞뒤 큰 문을 열어 둠 — 속이 비친다)",
              "plates": "입구 마당 · 썰매 언덕 판(6.6) · 착지 얼음 마당 · 홈통 꼭대기 동쪽 둑 · 다리 머리 · 정자 지붕(지름 12 m) · 북서 둑 · 탑 갑판",
              "shortcuts": ["남서 둑길 → 북서 둑: 서쪽 둑은 26° 눈 비탈",
                            "동쪽 둑 → 탑: 북동쪽 둑은 26° 눈 비탈 — 돌다리로만",
                            "남쪽 얼음 → 북쪽: 북쪽 반은 다 떠 간 물 — 정자는 물 위 섬",
                            "다리 · 건넘판에서 떨어지면 물(체크포인트)"]},
}

OPTIONS = [A, B, C]
DATA = {
    "note": "1-6 왕실 얼음 연못 구조 세 안의 스케치(R1120, 2026-12-20). royal_ice_pond_options.py가 쓴다 - 이 파일을 손으로 고치지 않는다. 숫자는 손으로 잡은 대강이고 아무도 달려 보지 않았다. 높이는 얼음면 0 (구간 틀로는 -4.4).",
    "title": "1-6 왕실 얼음 연못 — 구조 세 안 (스케치): 연못을 어떻게 건너 활강대 탑에 닿는가",
    "subtitle": "장애물은 아직 없다 — 연못 그릇의 배치와 그 안을 지나는 한 줄 길만. 겨울 축제 전날, 꽁꽁 언 연못의 얼음을 잘라 창고에 쟁이는 날. 높이는 얼음면이 0(입구 둑 = 4.4). 수치는 손으로 잡은 대강이고 아무도 달려 보지 않았다. 세 안 모두 같은 축척, 북쪽이 위.",
    "entry": "입구 (남쪽 둑 4.4)",
    "exit": "출구 → 미니게임 1",
    "bands": [[2.2, "얼음면 0"], [5.5, "둑 4.4"], [None, "언덕 · 탑 6.6 ~ 8.8"]],
    "footnotes": [
        "척도는 폰의 세상(실제 크기): 연못 그릇 지름 80 m(돌 둑 높이 4.4 m), 얼음 원판 지름 64 m, 둘레 물길 폭 8 m, 활강대 탑 갑판 8.8 m · 지붕 15 m(입구 둑에서 정면, 약 110 m 앞).",
        "파란 곳은 얼음을 잘라 낸 물이다 — 빠지면 바로 앞 체크포인트(물 5초). 물길은 6 m 넘게(질주 + 점프 + 다이빙 3.5 ~ 4.3 m로도 못 넘게). 흰 비탈(약 26°)은 걷지도 잡지도 못하는 둑이다 — 길이 아닌 둑은 벽 대신 이것으로 막는다.",
        "높이 표기: 그림은 컨셉 문서처럼 얼음면이 0이다. 구간 틀(입구 = 0)로는 모두 4.4를 뺀다 — 얼음면 -4.4, 출구 +4.4.",
        "쉬운 길(초록 점선)은 컨셉 문서의 '쉬운 길 단서'대로 자리만 그렸다. 길이는 길 좌표에서 잰 것이다(대계단 303 m · 대연회장 297 m · 성벽길 293 m · 천문대 206 m).",
    ],
    "options": OPTIONS,
}


# ---------------------------------------------------------------- the 12-18 checks the sheet does not do
RUN, CLIMB_UP, TOP_OUT, SLED = 2.5, 1.2, 0.45, 6.0      # m/s; the sled's speed is a guess
HALF_FOV_H = math.degrees(math.atan(math.tan(math.radians(30)) * 16 / 9.0))   # 60 deg vertical at 16:9 -> about 45.8
PITCH, CAM_BACK, CAM_UP = -15.0, 6.0, 3.0


def horiz(a, b):
    return math.hypot(b[0] - a[0], b[2] - a[2])


def length3(a, b):
    return math.sqrt(sum((b[i] - a[i]) ** 2 for i in range(3)))


def checks(o):
    way, ck = o["way"], o["check"]
    rides = {i for r in ck["rides"] for i in range(r[0], r[1])}
    total = sum(length3(a, b) for a, b in zip(way, way[1:]))
    south = sum(length3(a, b) for a, b in zip(way, way[1:]) if b[2] - a[2] < -0.05)
    down = sum(max(a[1] - b[1], 0) for a, b in zip(way, way[1:]))
    # turns: the heading between legs at least 2.5 m long in the plan
    legs = [(a, b) for a, b in zip(way, way[1:]) if horiz(a, b) >= 2.5]
    turns = []
    for (a0, b0), (a1, b1) in zip(legs, legs[1:]):
        h0 = math.atan2(b0[2] - a0[2], b0[0] - a0[0])
        h1 = math.atan2(b1[2] - a1[2], b1[0] - a1[0])
        d = abs((math.degrees(h1 - h0) + 180) % 360 - 180)
        if d > 90:
            turns.append((a1, d))
    # movement only
    t_run = t_climb = t_ride = 0.0
    for i, (a, b) in enumerate(zip(way, way[1:])):
        if i in rides:
            t_ride += length3(a, b) / SLED
        elif b[1] > a[1] and math.degrees(math.atan2(b[1] - a[1], max(horiz(a, b), 1e-6))) > 55:
            t_climb += (b[1] - a[1]) / CLIMB_UP + TOP_OUT
        else:
            t_run += length3(a, b) / RUN
    # is the end landmark (and the next beat) inside the game camera's view at the entry and at each beat?
    views = []
    stops = [(0, "입구")] + [(i, n) for i, n in o["beats"]]
    for k, (i, name) in enumerate(stops):
        p, j = way[i], i
        while j < len(way) - 1 and horiz(p, way[j + 1]) < 6.0:
            j += 1
        q = way[min(j + 1, len(way) - 1)]
        h = math.atan2(q[2] - p[2], q[0] - p[0])
        cam = (p[0] - CAM_BACK * math.cos(h), p[1] + CAM_UP, p[2] - CAM_BACK * math.sin(h))

        def seen(x, z, y0, y1):
            dx, dz = x - cam[0], z - cam[2]
            ang = abs((math.degrees(math.atan2(dz, dx) - h) + 180) % 360 - 180)
            dist = max(math.hypot(dx, dz), 0.5)
            lo, hi = math.degrees(math.atan2(y0 - cam[1], dist)), math.degrees(math.atan2(y1 - cam[1], dist))
            vis = ang <= HALF_FOV_H and hi >= PITCH - 30 and lo <= PITCH + 30
            return vis, ang, dist

        tv = seen((TOWER[0] + TOWER[1]) / 2.0, (TOWER[2] + TOWER[3]) / 2.0, BANK, ROOF)
        nxt = way[stops[k + 1][0]] if k + 1 < len(stops) else way[-1]
        nv = seen(nxt[0], nxt[2], nxt[1], nxt[1] + 1.75)
        views.append((name, tv, nv, stops[k + 1][1] if k + 1 < len(stops) else "출구"))
    # the first time the way is on the ice
    s, on_ice = 0.0, None
    for a, b in zip(way, way[1:]):
        if a[1] <= 0.01 and on_ice is None:
            on_ice = s
        s += length3(a, b)
    ice = sum(length3(a, b) for a, b in zip(way, way[1:]) if a[1] <= 0.01 and b[1] <= 0.01)
    return {"total": total, "south": south, "down": down, "turns": turns, "run": t_run, "climb": t_climb, "ride": t_ride,
            "views": views, "on_ice": on_ice, "ice": ice}


def main():
    with io.open(os.path.join(HERE, "royal_ice_pond_options.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(DATA, f, ensure_ascii=False, indent=1)
        f.write("\n")
    lines = ["1-6 왕실 얼음 연못 - 구조 세 안의 덧셈 (R1120, 2026-12-20). royal_ice_pond_options.py가 쓴다.",
             "손계산 · 평면에서 본 어림이다(가림 · 장식은 빼고). 아무도 달려 보지 않았다. 게임 카메라 숫자는 회색 상자 뒤에 잰다.",
             "카메라: 폰 뒤 %.0f m · 폰 위 %.0f m, %.0f° 내려다봄, 세로 시야 60° (가로 약 %.0f°)." % (CAM_BACK, CAM_UP, -PITCH, HALF_FOV_H * 2),
             "이동 시간: 달리기 %.1f m/s, 손으로 오르기 %.1f m/s + 꼭대기 %.2f초, 썰매 %.0f m/s(짐작)." % (RUN, CLIMB_UP, TOP_OUT, SLED), ""]
    for o in OPTIONS:
        c = checks(o)
        move = c["run"] + c["climb"] + c["ride"]
        lines.append(o["name"])
        lines.append("  길 %.0f m · 얼음 위 %.0f m(%.0f %%) · 처음 얼음에 닿는 곳 %.0f m" % (c["total"], c["ice"], 100 * c["ice"] / c["total"], c["on_ice"]))
        lines.append("  출구 반대(남쪽)로 가는 길 %.0f m (%.0f %%) · 90° 넘게 꺾임 %d번%s · 내려가는 높이 %.1f m" % (
            c["south"], 100 * c["south"] / c["total"], len(c["turns"]),
            "" if not c["turns"] else " (" + ", ".join("(%g, %g) %.0f°" % (p[0], p[2], d) for p, d in c["turns"]) + ")", c["down"]))
        lines.append("  이동만: 달리기 %.0f초 + 손으로 오르기 %.0f초 + 썰매 %.0f초 = %.0f초 -> 150 ~ 180초까지 장치 몫 %.0f ~ %.0f초" % (
            c["run"], c["climb"], c["ride"], move, 150 - move, 180 - move))
        lines.append("  닫힌 곳: " + o["check"]["closed"])
        lines.append("  넓은 판: " + o["check"]["plates"])
        for s in o["check"]["shortcuts"]:
            lines.append("  샛길: " + s)
        for name, tv, nv, nname in c["views"]:
            lines.append("  %s에서: 활강대 탑 %s(가는 쪽에서 %.0f°, %.0f m) · 다음 '%s' %s(%.0f°, %.0f m)" % (
                name, "보임" if tv[0] else "안 보임", tv[1], tv[2], nname, "보임" if nv[0] else "안 보임", nv[1], nv[2]))
        lines.append("")
    text = "\r\n".join(lines) + "\r\n"
    with io.open(os.path.join(HERE, "royal_ice_pond_options_numbers.txt"), "w", encoding="utf-8", newline="") as f:
        f.write(text)
    print(text)


if __name__ == "__main__":
    main()
