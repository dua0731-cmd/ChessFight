"""R1027 sketch of the waltz boarding and the dais's front (the user 12-09: "왈츠는 여왕 옷깃이나 어깨를 잡는 걸로
해줘 ... 왈츠를 추는 여왕들의 사이즈를 키우던 ... 높이를 맞춰줘" and "의미없는 공간이 ... 확실하게 전체적인 디자인에도
손색없이 막아줘").

Left: a side section through the boarding opening (x = BoardX, looking west: z to the right), the queen at her stop in
front of the dais - R1027's size and, dashed, R1026's. Right: the dais's front seen from the dance floor and from above,
with the new screens and the china cabinet. Numbers from GrandBanquetHallBuilder / BanquetWaltz / BanquetPropShapes;
the queen's outline is bh_couple.fbx's (Assets/Resources/BanquetHall/Models/B4), measured in Blender per height band
(x across the couple, z up, her axis at x = 1.9, the figurine's own size), and drawn here GROW times bigger.

    python3 banquet_waltz_screens_r1027.py out.svg
"""
import sys

DAIS_Y, DAIS_Z, STAGE_Y = 10.4, 56.0, 7.4
GROW = DAIS_Y / STAGE_Y
QUEEN_Z, OLD_Z = 53.42, 53.7          # her middle at the boarding stop: R1027, R1026
SHOULDER_R = 1.3 * GROW               # the shoulder plate's collider (the step across: 0.75 m)
COLLAR_R0, COLLAR_R1, COLLAR_H = 1.12, 1.2, .8
HALL_X0, HALL_X1, BOARD_X, OPENING = -32.0, 32.0, -4.25, 1.35
GALLERY_W = BOARD_X - OPENING - 1.7   # the gallery's west wall (0.3 thick)
CABINET_X, GALLERY_E = 24.5, 26.0
TABLES_Z, BALCONY_Z0, BALCONY_X, BALCONY_Y, HEAD_Y = 61.48, 60.58, 6.0, 16.0, 14.8
CLOCHE_X, CLOCHE_R = (17.0, 23.0), 2.2
SCREEN_H = 2.6

# bh_couple.fbx, per height band: (height, x min, x max), the figurine's own size
QUEEN_STAND = [(0.03, 0.6, 3.2), (0.39, 0.67, 3.13), (0.57, 0.82, 2.98), (2.91, 0.82, 2.98), (3.09, 0.79, 3.01),
               (3.27, 0.76, 3.04), (3.45, 0.79, 3.01), (3.63, 0.69, 3.11), (3.85, 0.69, 3.11)]
QUEEN = [(3.85, 0.74, 3.06), (4.11, 0.73, 3.07), (4.29, 0.72, 3.08), (4.47, 0.55, 3.11), (4.65, 0.44, 3.26),
         (4.83, 0.5, 3.27), (5.01, 0.57, 3.27), (5.19, 0.51, 3.23), (5.37, 0.59, 3.19), (5.55, 0.64, 3.15),
         (5.73, 0.69, 3.1), (5.91, 0.77, 3.03), (6.09, 0.89, 2.92), (6.27, 1.03, 2.78), (6.45, 1.28, 2.54),
         (6.63, 1.31, 2.49), (6.81, 1.06, 2.74), (6.99, 0.74, 3.06), (7.17, 0.61, 3.18), (7.35, 0.61, 3.18),
         (7.53, 1.43, 2.37), (7.71, 1.35, 2.44), (7.89, 1.34, 2.45), (8.07, 1.33, 2.49), (8.25, 1.33, 2.48),
         (8.43, 1.26, 2.55), (8.61, 1.23, 2.59), (8.79, 1.31, 2.53), (8.97, 1.62, 1.91), (9.09, 1.75, 1.77)]
AXIS = 1.9

out = []


def add(s):
    out.append(s)


def text(x, y, s, size=14, fill="#222", anchor="start", bold=False, halo=True):
    w = ' font-weight="bold"' if bold else ""
    h = ' stroke="#fbf8f2" stroke-width="4" paint-order="stroke" stroke-linejoin="round"' if halo else ""
    add(f'<text x="{x:.1f}" y="{y:.1f}" font-size="{size}" fill="{fill}" text-anchor="{anchor}"{w}{h}>{s}</text>')


def line(x0, y0, x1, y1, stroke="#555", width=1.2, extra=""):
    add(f'<line x1="{x0:.1f}" y1="{y0:.1f}" x2="{x1:.1f}" y2="{y1:.1f}" stroke="{stroke}" stroke-width="{width}" {extra}/>')


def outline(bands, middle, scale, X, Y):
    """The figure's outline, its axis at z = middle, `scale` times the figurine's size."""
    up = [(X(middle + (lo - AXIS) * scale), Y(h * scale)) for h, lo, hi in bands]
    down = [(X(middle + (hi - AXIS) * scale), Y(h * scale)) for h, lo, hi in reversed(bands)]
    return "M" + " L".join(f"{a:.1f},{b:.1f}" for a, b in up + down) + " Z"


def pawn(cx, base, k):
    """A pawn 1.75 m tall standing at (cx, base), k pixels to the metre."""
    add(f'<g fill="#f6f1e6" stroke="#333" stroke-width="1.4">'
        f'<path d="M{cx - .4 * k:.1f},{base:.1f} L{cx + .4 * k:.1f},{base:.1f} L{cx + .3 * k:.1f},{base - .22 * k:.1f} '
        f'L{cx + .17 * k:.1f},{base - .3 * k:.1f} L{cx + .12 * k:.1f},{base - 1.1 * k:.1f} L{cx + .25 * k:.1f},{base - 1.18 * k:.1f} '
        f'L{cx - .25 * k:.1f},{base - 1.18 * k:.1f} L{cx - .12 * k:.1f},{base - 1.1 * k:.1f} L{cx - .17 * k:.1f},{base - .3 * k:.1f} '
        f'L{cx - .3 * k:.1f},{base - .22 * k:.1f} Z"/>'
        f'<circle cx="{cx:.1f}" cy="{base - 1.45 * k:.1f}" r="{.3 * k:.1f}"/></g>')


def section(ox, oy):
    S, Z0, Y1 = 30.0, 45.5, 13.6
    X = lambda z: ox + (z - Z0) * S
    Y = lambda y: oy + (Y1 - y) * S

    def rect(z0, y0, z1, y1, fill, stroke="none", extra=""):
        add(f'<rect x="{X(z0):.1f}" y="{Y(y1):.1f}" width="{(z1 - z0) * S:.1f}" height="{(y1 - y0) * S:.1f}" '
            f'fill="{fill}" stroke="{stroke}" {extra}/>')

    text(ox, oy - 22, "① 왈츠 타기: 여왕을 1.41배로 키워 어깨 = 회랑 높이", 17, bold=True, halo=False)
    # the dance floor and the dais with its gallery
    rect(Z0, -.25, DAIS_Z, 0, "#7a2a2a")
    text(X(Z0) + 2, Y(0) + 20, "무도장 바닥: 떨어지면 체크포인트로", 13, "#7a2a2a")
    rect(DAIS_Z, 0, 62, DAIS_Y, "#ece4d4", "#9a8a6a")
    rect(DAIS_Z - .12, DAIS_Y - .4, DAIS_Z, DAIS_Y + .02, "#b8912f")
    rect(DAIS_Z + .3, DAIS_Y, 59.5, DAIS_Y + .1, "#b22a2a")
    text(X(59.0), Y(5.6), "단 · 회랑", 15, anchor="middle", halo=False)
    text(X(59.0), Y(5.0), "10.4 m", 14, "#555", anchor="middle", halo=False)
    # the queen now (her stand, gown and head), her gold collar
    add(f'<path d="{outline(QUEEN_STAND, QUEEN_Z, GROW, X, Y)}" fill="#c9a44a" stroke="#8a6a1a"/>')
    add(f'<path d="{outline(QUEEN, QUEEN_Z, GROW, X, Y)}" fill="#e7d0ee" stroke="#7a4a8a" stroke-width="1.4"/>')
    add(f'<path d="M{X(QUEEN_Z - COLLAR_R0):.1f},{Y(DAIS_Y):.1f} L{X(QUEEN_Z - COLLAR_R1):.1f},{Y(DAIS_Y + COLLAR_H):.1f} '
        f'L{X(QUEEN_Z + COLLAR_R1):.1f},{Y(DAIS_Y + COLLAR_H):.1f} L{X(QUEEN_Z + COLLAR_R0):.1f},{Y(DAIS_Y):.1f} Z" '
        f'fill="#d9ac2e" stroke="#7a5a10" stroke-width="1.4"/>')
    for k in range(5):
        add(f'<circle cx="{X(QUEEN_Z - .8 + .4 * k):.1f}" cy="{Y(DAIS_Y + .4):.1f}" r="3.5" fill="#2e8b57"/>')
    # R1026's queen, dashed: her shoulders 3 m below the gallery
    add(f'<path d="{outline(QUEEN_STAND + QUEEN, OLD_Z, 1.0, X, Y)}" fill="none" stroke="#7a4a8a" stroke-width="1.6" '
        f'stroke-dasharray="6 4"/>')
    line(X(DAIS_Z - .35), Y(DAIS_Y) + 2, X(DAIS_Z - .35), Y(STAGE_Y) - 2, "#7a4a8a", 1.6, 'marker-end="url(#p)"')
    text(X(DAIS_Z + .25), Y(8.6), "전에는 3 m", 13, "#7a4a8a", halo=False)
    text(X(DAIS_Z + .25), Y(8.1), "뛰어내려 탔다", 13, "#7a4a8a", halo=False)
    # labels on the left, with leaders
    line(X(49.9), Y(12.2), X(QUEEN_Z - COLLAR_R1 - .05), Y(DAIS_Y + .5), "#7a5a10")
    text(X(45.6), Y(12.4), "금 옷깃 (잡는 곳)", 14, "#7a5a10", bold=True)
    line(X(49.9), Y(9.6), X(QUEEN_Z - 1.2), Y(9.1), "#7a4a8a")
    text(X(45.6), Y(9.8), "여왕 1.41배", 14, "#7a4a8a", bold=True)
    text(X(45.6), Y(9.25), "(일곱 쌍)", 13, "#7a4a8a")
    line(X(49.9), Y(7.0), X(OLD_Z - 1.25), Y(7.25), "#7a4a8a", 1.2, 'stroke-dasharray="3 3"')
    text(X(45.6), Y(7.2), "전 크기 (점선)", 13, "#7a4a8a")
    text(X(45.6), Y(6.65), "어깨 7.4 m", 13, "#7a4a8a")
    # the pawn: on the gallery, then on her shoulders holding the collar
    pawn(X(57.3), Y(DAIS_Y + .1), S)
    pawn(X(QUEEN_Z + 1.5), Y(DAIS_Y), S)
    line(X(QUEEN_Z + 1.36), Y(DAIS_Y + .95), X(QUEEN_Z + COLLAR_R1 - .02), Y(DAIS_Y + .7), "#333", 2.2)
    add(f'<path d="M{X(57.05):.1f},{Y(12.5):.1f} Q{X(56.15):.1f},{Y(13.6):.1f} {X(55.25):.1f},{Y(12.6):.1f}" fill="none" '
        f'stroke="#1e8449" stroke-width="3" marker-end="url(#g)"/>')
    text(X(56.6), Y(13.35), "같은 높이로 0.75 m 건너", 14, "#1e8449", bold=True)
    # the steps
    lines = ["1. 초록 등: 여왕이 단 앞에 선다 → 0.75 m 건너 어깨에",
             "2. 금 옷깃 잡기 (우클릭) → 여왕과 함께 돈다, 균형 잡을 필요 없음",
             "3. 5.0초 뒤 무대 북쪽 끝 앞에 선다 → 놓고 3 m 아래 무대로",
             "4. 놓쳐도 6.7초 뒤 무대 남쪽 끝 앞에서 한 번 더 선다"]
    for i, t in enumerate(lines):
        text(ox, Y(0) + 54 + 24 * i, t, 14, halo=False)


def front(ox, oy):
    """The dais's front from the dance floor (looking north), x to the right; oy is the ground line."""
    S = 10.0
    X = lambda x: ox + (x - HALL_X0) * S
    Y = lambda y: oy - y * S

    def rect(x0, y0, x1, y1, fill, stroke="none", extra=""):
        add(f'<rect x="{X(x0):.1f}" y="{Y(y1):.1f}" width="{(x1 - x0) * S:.1f}" height="{(y1 - y0) * S:.1f}" '
            f'fill="{fill}" stroke="{stroke}" {extra}/>')

    text(ox, Y(17.6), "앞에서 (무도장에서 북쪽으로)", 14, "#555", halo=False)
    # far back: the balcony and the head table's wings
    rect(-BALCONY_X, DAIS_Y, BALCONY_X, BALCONY_Y, "#ddd0b4", "#9a8a6a")
    text(X(0), Y(14.6), "왕의 발코니", 12, "#6a5a3a", "middle", halo=False)
    for x0, x1 in ((-24.0, -BALCONY_X), (BALCONY_X, 24.0)):
        rect(x0, DAIS_Y, x1, HEAD_Y, "#d2b88c", "#9a8a6a")
    text(X(-15), Y(14.0), "식탁", 12, "#6a5a3a", "middle", halo=False)
    text(X(15), Y(14.0), "식탁", 12, "#6a5a3a", "middle", halo=False)
    # the dais face
    rect(HALL_X0, 0, HALL_X1, DAIS_Y, "#ece4d4", "#9a8a6a")
    rect(HALL_X0, DAIS_Y - .4, HALL_X1, DAIS_Y + .02, "#b8912f")
    line(X(HALL_X0) - 6, Y(0), X(HALL_X1) + 6, Y(0), "#7a2a2a", 3)
    # R1027: the screens (walnut, gilt frames, a marble cap) and the china cabinet's end
    for x0, x1 in ((HALL_X0, GALLERY_W + .3), (GALLERY_E + .3, HALL_X1)):
        rect(x0, DAIS_Y, x1, DAIS_Y + SCREEN_H, "#5b3a24", "#3a2414")
        n = max(1, round((x1 - x0) / 2.4))
        for i in range(n):
            a = x0 + (x1 - x0) * i / n
            rect(a + .25, DAIS_Y + .45, a + (x1 - x0) / n - .25, DAIS_Y + SCREEN_H - .4, "none", "#c9a44a", 'stroke-width="1.2"')
        rect(x0, DAIS_Y + SCREEN_H - .15, x1, DAIS_Y + SCREEN_H, "#efe9dd", "#9a8a6a", 'stroke-width=".6"')
    rect(CABINET_X, DAIS_Y, GALLERY_E, DAIS_Y + SCREEN_H, "#5b3a24", "#3a2414")
    rect(CABINET_X + .15, DAIS_Y + .5, GALLERY_E - .15, DAIS_Y + SCREEN_H - .4, "#9cc3cf", "#c9a44a")
    rect(CABINET_X, DAIS_Y + SCREEN_H - .15, GALLERY_E, DAIS_Y + SCREEN_H, "#efe9dd")
    # the balustrade, its two openings (the boarding, the cloche lifts)
    for x0, x1 in ((HALL_X0, BOARD_X - OPENING), (BOARD_X + OPENING, CLOCHE_X[0] - CLOCHE_R - .4),
                   (CLOCHE_X[1] + CLOCHE_R + .4, HALL_X1)):
        rect(x0, DAIS_Y, x1, DAIS_Y + .15, "#d8c9a6")
        rect(x0, DAIS_Y + .95, x1, DAIS_Y + 1.1, "#d8c9a6", "#9a8a6a", 'stroke-width=".5"')
        k = x0 + .5
        while k < x1 - .2:
            rect(k - .12, DAIS_Y + .15, k + .12, DAIS_Y + .95, "#d8c9a6")
            k += .8
    # the boarding: lamps either side and the queen standing still in front of it
    for s in (-1, 1):
        rect(BOARD_X + s * (OPENING + .15) - .15, DAIS_Y, BOARD_X + s * (OPENING + .15) + .15, DAIS_Y + 1.8, "#c9a44a")
        add(f'<circle cx="{X(BOARD_X + s * (OPENING + .15)):.1f}" cy="{Y(DAIS_Y + 2.1):.1f}" r="3.5" fill="#7ed07e" stroke="#2e7d32"/>')
    half = [(h, 2 * AXIS - hi, hi) for h, lo, hi in QUEEN_STAND + QUEEN]
    path = outline(half, BOARD_X, GROW, X, Y)
    add(f'<path d="{path}" fill="#e7d0ee" stroke="#7a4a8a"/>')
    rect(BOARD_X - COLLAR_R1, DAIS_Y, BOARD_X + COLLAR_R1, DAIS_Y + COLLAR_H, "#d9ac2e", "#7a5a10", 'stroke-width=".8"')
    # labels
    text(X(-31.4), Y(7.2), "호두나무 칸막이 2.6 m", 14, "#5b3a24", bold=True)
    text(X(-31.4), Y(5.8), "스크린샷 2의 빈 단을 가림", 13, "#5b3a24")
    line(X(-26), Y(8.8), X(-26), Y(DAIS_Y + 1.3), "#5b3a24", 1.2, 'marker-end="url(#w)"')
    text(X(31.4), Y(4.6), "유리 그릇장 + 칸막이", 14, "#2a5a6a", "end", bold=True)
    text(X(31.4), Y(3.2), "스크린샷 1의 구석을 채움", 13, "#2a5a6a", "end")
    line(X(25.25), Y(6.2), X(25.25), Y(DAIS_Y + 1.3), "#2a5a6a", 1.2, 'marker-end="url(#c)"')
    text(X(BOARD_X), Y(3.2), "여왕 (멈춘 때)", 12, "#7a4a8a", "middle")
    text(X(BOARD_X + 1.9), Y(DAIS_Y + 1.8), "초록 등", 12, "#2e7d32")
    text(X(19.0), Y(8.6), "승강기로 올라오는 곳", 12, "#555", "middle")


def plan(ox, oy):
    """The dais's front from above, x to the right, north up; oy is z = 52."""
    S = 10.0
    X = lambda x: ox + (x - HALL_X0) * S
    Z = lambda z: oy - (z - 52.0) * S

    def rect(x0, z0, x1, z1, fill, stroke="none", extra=""):
        add(f'<rect x="{X(x0):.1f}" y="{Z(z1):.1f}" width="{(x1 - x0) * S:.1f}" height="{(z1 - z0) * S:.1f}" '
            f'fill="{fill}" stroke="{stroke}" {extra}/>')

    text(ox, Z(66) - 8, "위에서", 14, "#555", halo=False)
    rect(HALL_X0, 52, HALL_X1, DAIS_Z, "#efe6d6")
    rect(HALL_X0, DAIS_Z, HALL_X1, 66, "#ece4d4", "#9a8a6a")
    # behind the screens: out of play
    for x0, x1 in ((HALL_X0, GALLERY_W), (GALLERY_E + .3, HALL_X1)):
        rect(x0, DAIS_Z + .6, x1, TABLES_Z, "url(#hatch)")
    rect(-24, TABLES_Z, -BALCONY_X, 66, "#d2b88c", "#9a8a6a")
    rect(BALCONY_X, TABLES_Z, 24, 66, "#d2b88c", "#9a8a6a")
    rect(-BALCONY_X, BALCONY_Z0, BALCONY_X, 66, "#ddd0b4", "#9a8a6a")
    text(X(0), Z(63.6), "발코니", 12, "#6a5a3a", "middle", halo=False)
    text(X(-15), Z(63.6), "식탁", 12, "#6a5a3a", "middle", halo=False)
    text(X(15), Z(63.6), "식탁", 12, "#6a5a3a", "middle", halo=False)
    # the gallery and its carpet
    rect(GALLERY_W + .3, DAIS_Z + .3, CABINET_X, TABLES_Z, "#f6eedc")
    rect(BOARD_X - .6, DAIS_Z + .3, (CLOCHE_X[0] + CLOCHE_X[1]) * .5, DAIS_Z + 1.9, "#c0392b", extra='opacity=".85"')
    text(X(9.5), Z(59.6), "회랑 (걷는 곳)", 13, "#b22a2a", "middle", bold=True)
    rect(GALLERY_W, DAIS_Z + .3, GALLERY_W + .3, TABLES_Z, "#444")
    rect(GALLERY_E, DAIS_Z + .3, GALLERY_E + .3, TABLES_Z + .3, "#444")
    # the balustrade and its openings
    for x0, x1 in ((HALL_X0, BOARD_X - OPENING), (BOARD_X + OPENING, CLOCHE_X[0] - CLOCHE_R - .4),
                   (CLOCHE_X[1] + CLOCHE_R + .4, HALL_X1)):
        rect(x0, DAIS_Z, x1, DAIS_Z + .3, "#9a8a6a")
    # R1027: screens and the china cabinet
    rect(HALL_X0, DAIS_Z, GALLERY_W + .3, DAIS_Z + .6, "#5b3a24")
    rect(GALLERY_E, DAIS_Z, HALL_X1, DAIS_Z + .6, "#5b3a24")
    rect(CABINET_X, DAIS_Z + .3, GALLERY_E, TABLES_Z, "#9cc3cf", "#5b3a24", 'stroke-width="2"')
    text(X(-19.5), Z(58.6), "칸막이 뒤: 갈 수 없음", 12, "#5b3a24", "middle")
    text(X(29.2), Z(58.6), "칸막이 뒤", 12, "#5b3a24", "middle")
    text(X(25.25), Z(62.6), "그릇장", 12, "#2a5a6a", "middle")
    # the queen at the boarding, the cloche lifts
    add(f'<circle cx="{X(BOARD_X):.1f}" cy="{Z(QUEEN_Z):.1f}" r="{SHOULDER_R * S:.1f}" fill="#e7d0ee" stroke="#7a4a8a"/>')
    add(f'<circle cx="{X(BOARD_X):.1f}" cy="{Z(QUEEN_Z):.1f}" r="{COLLAR_R1 * S:.1f}" fill="none" stroke="#d9ac2e" stroke-width="3"/>')
    text(X(BOARD_X + 2.6), Z(QUEEN_Z) + 4, "여왕 · 타는 곳", 12, "#7a4a8a")
    for x in CLOCHE_X:
        add(f'<circle cx="{X(x):.1f}" cy="{Z(DAIS_Z - .1 - CLOCHE_R):.1f}" r="{CLOCHE_R * S:.1f}" fill="#dfe3e6" stroke="#8a9096"/>')
    text(X(20), Z(52.6), "은뚜껑 승강기", 12, "#555", "middle")


W, H = 1300, 720
add(f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" font-family="WenQuanYi Zen Hei, sans-serif">')
add('<defs>'
    + ''.join(f'<marker id="{i}" markerUnits="userSpaceOnUse" markerWidth="13" markerHeight="12" refX="11" refY="6" '
              f'orient="auto"><path d="M0,0 L13,6 L0,12 z" fill="{c}"/></marker>'
              for i, c in (("g", "#1e8449"), ("p", "#7a4a8a"), ("w", "#5b3a24"), ("c", "#2a5a6a")))
    + '<pattern id="hatch" width="8" height="8" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">'
      '<rect width="8" height="8" fill="#e2d8c6"/><line x1="0" y1="0" x2="0" y2="8" stroke="#b9a988" stroke-width="2"/></pattern>'
    + '</defs>')
add(f'<rect width="{W}" height="{H}" fill="#fbf8f2"/>')
text(40, 46, "대연회장 R1027 · 왈츠 타는 곳과 단 앞", 22, bold=True, halo=False)
section(40, 120)
text(622, 98, "② 단 앞: 의미 없던 빈 곳을 막았다", 17, bold=True, halo=False)
front(622, 318)
plan(622, 492)
notes = ["칸막이 · 그릇장은 회랑 끝 벽과 같은 2.6 m, 매달리거나 오를 수 없다",
         "칸막이가 난간 윗면까지 덮어 난간을 타고 돌아 나갈 수도 없다",
         "그릇장: 금테 유리문 안에 선반과 접시, 회랑 쪽을 본다"]
for i, t in enumerate(notes):
    text(622, 528 + 24 * i, "• " + t, 14, halo=False)
text(40, H - 16, "숫자는 빌더 값 · 여왕 모양은 bh_couple 모델에서 잰 것 · 손계산이고 아직 아무도 달려 보지 않음", 13, "#666", halo=False)
add('</svg>')
open(sys.argv[1], "w", encoding="utf-8").write("\n".join(out))
