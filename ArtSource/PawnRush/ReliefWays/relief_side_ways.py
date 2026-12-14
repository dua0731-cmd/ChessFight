"""Option A (side ways) for the easy-way rework: four plan sketches on one sheet.

Rough numbers read from the section docs (2026-12-09), not measured in Unity.
Frame per section: x east, z north (entry at the bottom), metres.
Usage: python3 -I relief_side_ways.py <out.svg>
"""
import math, sys

FONT = "WenQuanYi Zen Hei, Malgun Gothic, sans-serif"
GREY, RED, GREEN, GATE = "#9b9182", "#c0392b", "#2f9150", "#1d5a33"

def arc(cx, cz, r, a0, a1, n=40):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
             cz + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]

def spiral(cx, cz, a0, a1, r0, r1, n=120):
    return [(cx + (r0 + (r1 - r0) * i / n) * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
             cz + (r0 + (r1 - r0) * i / n) * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]

SECTIONS = [
    dict(name="왕실 수로 정원 (초반)", box=(-46, 46, -64, 75),
         shapes=[("circle", (0, -35, 17), "#efe6d2"), ("rect", (-35, 7, -18.5, -12.5), "#e4dccb"),
                 ("rect", (-26, 26, -1, 10.5), "#bcd9ee"), ("rect", (-35, -25.2, -1, 8), "#e4dccb"),
                 ("rect", (25.2, 35, 0, 10), "#e4dccb"), ("rect", (27, 35, 10, 24), "#bcd9ee"),
                 ("rect", (8, 35, 24, 30), "#e4dccb"), ("rect", (-26, 26, 33, 48.6), "#bcd9ee"),
                 ("rect", (-10, 10, 27, 33), "#e4dccb"), ("rect", (-14, 14, 48.6, 66), "#e4dccb")],
         main=[(0, -61), (0, -18), (5, -15.5), (-31, -15.5), (-31, -1), (-30, 4.5), (30, 4.5), (31, 10), (31, 27), (8, 27),
               (0, 30), (0, 48.6), (0, 72)],
         beats=[((0, -35), "1 회전 막대"), ((-14, -15.5), "2 물기둥"), ((0, 4.5), "3 출렁 발판"), ((31, 17), "4 갑문"),
                ((20, 27), "5 로봇 팔"), ((0, 41), "6 보트")],
         easy=[(0, -52), (-14, -49), (-20.5, -35), (-14, -21), (-9, -10), (-24, -10), (-24, -2.5), (25, -2.5),
               (25, 1), (24, 21), (7, 21), (7, 27), (0, 30), (0, 72)],
         gates=[(-12, -50), (-11, -11), (24, 0), (7, 26), (0, 33)],
         notes=["① 광장 서쪽 장미 퍼걸러 길 — 화단 문이 열림",
                "② 수로길 북쪽 화단 둑 → 낮은 비탈(11°)로 착지대",
                "③ 물에 잠겨 있던 옛 둑이 떠오름 (발판 남쪽 3 m, 2.3°)",
                "④⑤ 갑문 서쪽 벽의 수문지기 보도 → 로봇 팔 손이 안 닿는 둑",
                "⑥ 도개교가 내려오고 보트는 다리 앞에서 멈춰 기다림"]),
    dict(name="왕실 마차뜰 (초반)", box=(-28, 28, -16, 184),
         shapes=[("rect", (-22, 22, 2, 50), "#efe6d2"), ("rect", (-22, -19, 2.6, 47.6), "#d8c39d"),
                 ("rect", (19, 22, 2.6, 47.6), "#d8c39d"), ("rect", (-10, 10, 58, 74), "#bcd9ee"),
                 ("rect", (-26, 26, 82, 132.85), "#efe6d2"), ("rect", (-12, 12, 113.4, 116.6), "#d8c39d"),
                 ("rect", (-26, 26, 132.85, 143.6), "#bcd9ee"), ("rect", (-26, 26, 143.6, 157), "#e4dccb"),
                 ("rect", (-6, 6, 157, 181), "#e4dccb")],
         main=[(0, -14), (0, 50), (4.6, 58), (4.6, 74), (0, 82), (0, 113), (0, 131.8), (0, 143), (0, 156), (0, 181)],
         beats=[((0, 26), "1 짐마차"), ((-4.6, 66), "2 물레방아 길"), ((0, 96), "3 컨베이어·크레인"),
                ((0, 115), "다락 승강대"), ((0, 125), "하역장 궤짝"), ((0, 137.5), "4 세로 물레방아·절벽"), ((0, 156), "5 성문")],
         easy=[(0, 1), (-14, 4), (-17.5, 9), (-17.5, 47), (-8, 52), (9.6, 57), (9.6, 75), (-6, 80), (-24.7, 84),
               (-24.7, 143), (-12, 148), (-2.5, 156), (0, 181)],
         gates=[(-15, 5), (9.6, 57.5), (-24.7, 84), (-24.7, 131.8), (-2.5, 155.5)],
         notes=["① 곳간 앞 하역 단 (높이 1.5 m, 돌 말뚝 차막이)",
                "② 수로 벽 선반의 방앗간 인도 (바퀴 밖, 수로 1 m 넓힘)",
                "③④ 창고 벽을 따라 오르는 인부 회랑 0 → 8 m (7.4°)",
                "   다락 · 체크포인트 3 옆에 문, 절벽 폭포 뒤를 지남",
                "⑤ 큰 문의 쪽문이 열림"]),
    dict(name="대계단 현관홀 (중반)", box=(-38, 38, -14, 162),
         shapes=[("circle", (0, 92, 31), "#efe6d2"), ("rect", (-14, 14, -12, 51), "#e4dccb"), ("rect", (-8, 8, 19, 51), "#d9cfbd"),
                 ("rect", (-14, 14, 51, 66), "#e4dccb"), ("circle", (0, 92, 8), "#d8c39d"),
                 ("rect", (-8, 8, 121, 128.3), "#e4dccb"), ("rect", (-6, 6, 128.3, 158.3), "#e4dccb")],
         main=[(0, -12), (0, 51), (0, 59), (10, 67)] + spiral(0, 92, 297, 717, 28.75, 10) + [(0, 100), (0, 121), (0, 158.3)],
         beats=[((0, 30), "1 굴러오는 석상"), ((0, 59), "2 샹들리에 낙하"), ((27, 80), "3 진자·발판"),
                ((-17, 84), "4 점프대·다이빙·바람"), ((0, 110), "5 유리"), ((0, 125), "6 기사·시계 문")],
         easy=[(0, -6), (11, 3), (11, 51), (13, 56), (13.5, 64)] + spiral(0, 92, 297, 435, 33.5, 33.5) + [(9.8, 131), (0, 140), (0, 158.3)],
         gates=[(11, 4), (14.5, 64.5), (32.5, 96), (9.8, 129)],
         notes=["① 대계단 양옆 시종 계단 (돌 난간 너머로 석상이 굴러감)",
                "② 계단참 동쪽 지붕 덮인 회랑 (샹들리에는 지붕 밖에만)",
                "③④ 둥근 벽 속 나선 계단 8 → 16 m (5.7°), 벽의 문으로",
                "⑤ 유리는 전부 금색으로 버팀 (안쪽 바퀴 사람용)",
                "⑥ 발코니 옆 쪽문 통로로 테라스까지"]),
    dict(name="대연회장 (중반)", box=(-36, 40, -4, 76),
         shapes=[("rect", (-32, 32, 0, 72), "#efe6d2"), ("rect", (14, 26, 18, 56), "#d8c39d"), ("rect", (-32, 32, 56, 72), "#e4dccb"),
                 ("rect", (-32, -20, 29.1, 49.1), "#e8c4c0"), ("rect", (-32, -22, 3, 17), "#e8c4c0"), ("rect", (-16.2, 7.5, 10.2, 51.8), "#f4efe4"),
                 ("rect", (32, 36, 4, 58), "#cdbfa6")],
         main=[(0, 0), (24, 8), (20, 18), (20, 52), (20, 58), (0, 56), (-14, 30), (-24, 40), (-27, 15), (-26.5, 9), (-20, 3), (0, 3),
               (0, 57), (0, 64.5), (0, 72)],
         beats=[((27, 5), "1 웨이터"), ((20, 34), "2 식탁보"), ((20, 53), "3 은 뚜껑"), ((-5, 30), "4 왈츠"),
                ((-26, 40), "5 팀파니"), ((-26, 11), "6 분수"), ((0, 33), "7 샹들리에")],
         easy=[(0, 1), (24, 3), (31, 6), (34, 8), (34, 54), (30, 58), (22, 59.25), (-2.26, 59.25), (0, 66), (0, 72)],
         gates=[(32, 7), (31.5, 57)],
         notes=["①②③ 부엌 옆 벽 속 시종 계단 0 → 10.4 m (12.2°)",
                "   식탁 위 판자 길(지금)을 대신함",
                "④~⑦ 왕의 계단(지금 것) 그대로",
                "한 바퀴 뒤쪽은 지금처럼 걷는 길(R1025)"]),
]

PW, PH = 640, 900

def panel(sec, ox, oy):
    x0, x1, z0, z1 = sec["box"]
    sc = min((PW - 40) / (x1 - x0), (PH - 250) / (z1 - z0))
    mw = (x1 - x0) * sc
    left = ox + (PW - mw) / 2
    top = oy + 70
    def P(x, z):
        return left + (x - x0) * sc, top + (z1 - z) * sc
    s = [f'<rect x="{ox}" y="{oy}" width="{PW}" height="{PH}" rx="10" fill="#fffdf8" stroke="#d8d0c0" stroke-width="1.5"/>',
         f'<text x="{ox+20}" y="{oy+36}" font-family="{FONT}" font-size="22" font-weight="bold" fill="#2a2620">{sec["name"]}</text>']
    for kind, v, fill in sec["shapes"]:
        if kind == "rect":
            a, b, c, d = v
            px, py = P(a, d)
            s.append(f'<rect x="{px:.1f}" y="{py:.1f}" width="{(b-a)*sc:.1f}" height="{(d-c)*sc:.1f}" fill="{fill}" stroke="#c9bfae"/>')
        else:
            cx, cz, r = v
            px, py = P(cx, cz)
            s.append(f'<circle cx="{px:.1f}" cy="{py:.1f}" r="{r*sc:.1f}" fill="{fill}" stroke="#c9bfae"/>')
    def line(pts, col, w, dash=""):
        d = " ".join(f"{'M' if i == 0 else 'L'}{P(*p)[0]:.1f},{P(*p)[1]:.1f}" for i, p in enumerate(pts))
        return f'<path d="{d}" stroke="{col}" stroke-width="{w}" fill="none" stroke-linejoin="round" stroke-linecap="round" {dash}/>'
    s.append(line(sec["main"], GREY, 5))
    s.append(line(sec["easy"], "#bfe3c6", 11))
    s.append(line(sec["easy"], GREEN, 3.5, 'stroke-dasharray="9 5"'))
    for (x, z) in sec["gates"]:
        px, py = P(x, z)
        s.append(f'<rect x="{px-6}" y="{py-6}" width="12" height="12" fill="{GATE}" transform="rotate(45 {px} {py})"/>')
    for (x, z), label in sec["beats"]:
        px, py = P(x, z)
        s.append(f'<circle cx="{px:.1f}" cy="{py:.1f}" r="5" fill="{RED}"/>')
        s.append(f'<text x="{px+8:.1f}" y="{py-6:.1f}" font-family="{FONT}" font-size="13" fill="{RED}" '
                 f'stroke="#fffdf8" stroke-width="3" paint-order="stroke">{label}</text>')
    ny = oy + PH - 150
    for k, n in enumerate(sec["notes"]):
        s.append(f'<text x="{ox+20}" y="{ny + k*24}" font-family="{FONT}" font-size="15" fill="#1d5a33">{n}</text>')
    return s

def main(out):
    W, H = 2 * PW + 60, 2 * PH + 130
    s = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}">',
         f'<rect width="{W}" height="{H}" fill="#faf7f0"/>',
         f'<text x="20" y="38" font-family="{FONT}" font-size="26" font-weight="bold" fill="#2a2620">A안 · 곁길 — 네 구간 대강 배치 (위에서 본 그림, 입구가 아래)</text>',
         f'<text x="20" y="66" font-family="{FONT}" font-size="16" fill="#6d6457">회색 = 본 코스(장애물은 그대로 돈다) · 초록 점선 = 쉬운 길 · 마름모 = 구제 때 열리는 문 · 빨간 점 = 장애물 비트. 숫자는 문서에서 읽은 대강, Unity에서 잰 것 아님</text>',
         f'<g font-family="{FONT}"></g>']
    for i, sec in enumerate(SECTIONS):
        s += panel(sec, 20 + (i % 2) * (PW + 20), 90 + (i // 2) * (PH + 20))
    s.append("</svg>")
    open(out, "w", encoding="utf-8").write("\n".join(s))

if __name__ == "__main__":
    main(sys.argv[1])
