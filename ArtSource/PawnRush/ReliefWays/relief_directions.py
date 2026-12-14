"""Draws the three directions for the easy-way (relief) rework on one sheet.

Schematic top-down strips, not to scale: entrance on the left, exit on the
right, two obstacle beats with a running stretch between them.
Usage: python3 -I relief_directions.py <out.svg>
"""
import sys

W, PH = 1180, 330          # sheet width, panel height
FONT = "WenQuanYi Zen Hei, Malgun Gothic, sans-serif"
C = dict(bg="#faf7f0", path="#d8cfbf", edge="#9c8f78", beat="#e9a6a0", beatline="#b23a32",
         off="#c9c4bb", deck="#c79a5b", easy="#3f9a5a", easyfill="#bfe3c6", gate="#2d6b3f",
         text="#2a2620", dim="#6d6457", wall="#8a8172")

def t(x, y, s, size=15, w="normal", fill=None, anchor="start"):
    return (f'<text x="{x}" y="{y}" font-family="{FONT}" font-size="{size}" font-weight="{w}" '
            f'fill="{fill or C["text"]}" text-anchor="{anchor}">{s}</text>')

def rect(x, y, w, h, fill, stroke="none", sw=1, rx=0, extra=""):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{rx}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" {extra}/>'

def pawn(x, y, fill="#ffffff"):
    return f'<circle cx="{x}" cy="{y}" r="6" fill="{fill}" stroke="#333" stroke-width="1.5"/>'

def gate(x, y, vertical=True):
    # an opened iron gate: two short leaves swung back
    if vertical:
        return (f'<line x1="{x}" y1="{y-14}" x2="{x+9}" y2="{y-20}" stroke="{C["gate"]}" stroke-width="3"/>'
                f'<line x1="{x}" y1="{y+14}" x2="{x+9}" y2="{y+20}" stroke="{C["gate"]}" stroke-width="3"/>')
    return ""

def strip(ox, oy, beats_style):
    """Main course strip at (ox, oy). Returns svg and beat boxes."""
    s = []
    s.append(rect(ox, oy, 760, 70, C["path"], C["edge"], 1.5, 6))
    s.append(t(ox - 8, oy + 42, "입구", 14, anchor="end", fill=C["dim"]))
    s.append(t(ox + 768, oy + 42, "출구", 14, fill=C["dim"]))
    boxes = [(ox + 110, oy, 210, 70), (ox + 470, oy, 210, 70)]
    for i, (bx, by, bw, bh) in enumerate(boxes):
        if beats_style == "off":
            s.append(rect(bx, by, bw, bh, C["off"], "#999", 1.5, 4))
            for k in range(5):
                cx = bx + 25 + k * 40
                s.append(f'<path d="M{cx-7},{by+28} l14,14 M{cx+7},{by+28} l-14,14" stroke="#8d877c" stroke-width="3"/>')
        else:
            s.append(rect(bx, by, bw, bh, C["beat"], C["beatline"], 1.5, 4))
            for k in range(5):
                cx = bx + 25 + k * 40
                s.append(f'<circle cx="{cx}" cy="{by+35}" r="9" fill="none" stroke="{C["beatline"]}" stroke-width="2.5"/>')
                s.append(f'<path d="M{cx},{by+26} a9,9 0 0,1 9,9" stroke="{C["beatline"]}" stroke-width="4" fill="none"/>')
        s.append(t(bx + bw / 2, by - 6, f"장애물 비트 {i+1}", 13, anchor="middle", fill=C["beatline"] if beats_style != "off" else C["dim"]))
    s.append(t(ox + 395, oy - 6, "달리는 길", 13, anchor="middle", fill=C["dim"]))
    s.append(t(ox + 55, oy - 6, "달리는 길", 13, anchor="middle", fill=C["dim"]))
    return s, boxes

def panel(i, title, sub, kind, good, bad, rec=False):
    oy = 20 + i * PH
    s = [rect(10, oy, W - 20, PH - 14, "#fffdf8", "#d8d0c0", 1.5, 10)]
    if rec:
        s.append(rect(10, oy, W - 20, PH - 14, "none", C["easy"], 4, 10))
    s.append(t(30, oy + 32, title, 21, "bold"))
    s.append(t(30, oy + 56, sub, 14, fill=C["dim"]))
    ox, sy = 70, oy + (155 if kind == "B" else 130)
    if kind == "now":
        body, boxes = strip(ox, sy, "off")
        s += body
        for bx, by, bw, bh in boxes:      # plank deck laid straight over the dead beat
            s.append(rect(bx - 12, by + 24, bw + 24, 22, C["deck"], "#8a6630", 1.5, 2))
            s.append(f'<line x1="{bx-12}" y1="{by+24}" x2="{bx+bw+12}" y2="{by+24}" stroke="#6b4c20" stroke-width="2" stroke-dasharray="3 5"/>')
            s.append(f'<line x1="{bx-12}" y1="{by+46}" x2="{bx+bw+12}" y2="{by+46}" stroke="#6b4c20" stroke-width="2" stroke-dasharray="3 5"/>')
            s.append(t(bx + bw / 2, by + 92, "꺼진 장애물 위에 덧놓은 다리", 13, anchor="middle", fill="#8a6630"))
        s += [pawn(ox + 30, sy + 35), pawn(ox + 420, sy + 35)]
    elif kind == "A":
        body, boxes = strip(ox, sy, "on")
        s += body
        for bx, by, bw, bh in boxes:       # side way hugging the beat, gate at each end
            y0 = by + bh
            d = (f"M{bx-30},{y0} C{bx-20},{y0+40} {bx+10},{y0+52} {bx+50},{y0+52} "
                 f"L{bx+bw-50},{y0+52} C{bx+bw-10},{y0+52} {bx+bw+20},{y0+40} {bx+bw+30},{y0}")
            s.append(f'<path d="{d}" stroke="{C["easyfill"]}" stroke-width="26" fill="none" stroke-linecap="round"/>')
            s.append(f'<path d="{d}" stroke="{C["easy"]}" stroke-width="3" fill="none" stroke-dasharray="10 6"/>')
            s.append(gate(bx - 30, y0 + 6) + gate(bx + bw + 24, y0 + 6))
            s.append(t(bx + bw / 2, y0 + 82, "비트 옆의 곁길 (원래 있던 계단 · 회랑 · 둑)", 13, anchor="middle", fill=C["gate"]))
        s += [pawn(ox + 30, sy + 35), pawn(ox + 160, sy + 122, "#ffe08a"), pawn(ox + 400, sy + 35, "#ffe08a"), pawn(ox + 560, sy + 35)]
        s.append(t(ox + 395, sy + 62, "곁길에서 나와 같이 달림", 12, anchor="middle", fill=C["dim"]))
    elif kind == "B":
        body, boxes = strip(ox, sy, "on")
        s += body
        wy = sy - 52                        # one servants' passage along the wall, whole length
        s.append(rect(ox - 10, wy - 16, 780, 32, C["wall"], "none", 0, 4))
        s.append(rect(ox + 10, wy - 9, 740, 18, C["easyfill"], C["easy"], 2, 3))
        s.append(t(ox + 380, wy + 5, "벽 속 하인 통로 / 성벽 위 산책로 (구간 전체를 한 줄로)", 13, anchor="middle", fill=C["gate"]))
        for x in (ox + 20, ox + 440, ox + 735):
            s.append(f'<line x1="{x}" y1="{wy+9}" x2="{x}" y2="{sy}" stroke="{C["easy"]}" stroke-width="3" stroke-dasharray="4 4"/>')
            s.append(rect(x - 7, sy - 4, 14, 8, C["gate"]))
        s.append(t(ox + 395, sy + 100, "체크포인트마다 통로로 드는 문", 12, anchor="middle", fill=C["dim"]))
        s += [pawn(ox + 120, wy, "#ffe08a"), pawn(ox + 30, sy + 35), pawn(ox + 560, sy + 35)]
    elif kind == "C":
        body, boxes = strip(ox, sy, "on")
        s += body
        for bx, by, bw, bh in boxes:       # the devices settle into a walkable row
            s.append(rect(bx, by, bw, bh, C["easyfill"], C["easy"], 2, 4))
            for k in range(5):
                cx = bx + 25 + k * 40
                s.append(rect(cx - 18, by + 22, 36, 26, "#ffffff", C["easy"], 2, 5))
            s.append(t(bx + bw / 2, by + 92, "장치가 맞물려 멈춘 길 (발판 · 보트 · 물레방아)", 13, anchor="middle", fill=C["gate"]))
        s += [pawn(ox + 30, sy + 35), pawn(ox + 160, sy + 35, "#ffe08a"), pawn(ox + 560, sy + 35, "#ffe08a")]
    gx = 880
    s.append(t(gx, oy + 100, "좋은 점", 14, "bold", C["gate"]))
    for k, line in enumerate(good):
        s.append(t(gx, oy + 122 + k * 20, line, 13))
    s.append(t(gx, oy + 192, "걸리는 점", 14, "bold", C["beatline"]))
    for k, line in enumerate(bad):
        s.append(t(gx, oy + 214 + k * 20, line, 13))
    return s

def main(out):
    s = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{20 + 4 * PH}" viewBox="0 0 {W} {20 + 4 * PH}">',
         rect(0, 0, W, 20 + 4 * PH, C["bg"])]
    s += panel(0, "지금", "장애물을 끄고, 그 위에 판자 · 대리석 다리를 곧게 덧놓는다 (정원 · 마차뜰 · 대계단, R783 · R784)", "now",
               ["걷기 검사는 통과"], ["죽은 맵 위에 다리만 떠 있음", "허공을 가로지르는 경사로", "달리는 재미 없이 '걷는 길'"])
    s += panel(1, "A. 곁길이 열린다 (권장)", "장애물은 계속 돈다. 비트마다 그 장소에 원래 있던 사람들의 길이 옆에 붙어 있다가 열린다", "A",
               ["맵이 살아 있는 채 · 같이 달림", "어디서든 가까운 곁길 입구", "처음부터 보여서 어색하지 않음"],
               ["비트마다 자리 · 모델이 필요", "(정원 8 · 마차뜰 5 · 대계단 6 · 연회장)"], rec=True)
    s += panel(2, "B. 하인의 샛길 하나", "본 코스와 따로, 구간 전체를 잇는 통로 하나 (벽 속 · 성벽 위). 체크포인트마다 문", "B",
               ["만들 길이 한 줄", "길이 · 시간 맞추기 쉬움"],
               ["혼자 복도를 걷는 느낌", "원형 홀(대계단)엔 자리가 없음", "본 코스의 볼거리와 멀어짐"])
    s += panel(3, "C. 장치가 길이 된다", "새 구조물 없이, 장치가 쉬운 자세로 맞물려 멈춤 (발판이 한 높이로, 보트가 부교로)", "C",
               ["본 코스 그대로 달림", "R703 때 말씀하신 예와 같음"],
               ["결국 장애물이 멈추는 것", "8 m 절벽 · 2.4 m 다락은 못 넘음", "→ A 안에서 쓸 수 있는 곳만 섞기"])
    s.append("</svg>")
    open(out, "w", encoding="utf-8").write("\n".join(s))

if __name__ == "__main__":
    main(sys.argv[1])
