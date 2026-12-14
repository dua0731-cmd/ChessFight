# Structure proposals for the 2-5 Royal Kitchen obstacle section: three ways to lay the room out, each as a plan,
# a cut through the room, and the height along the way. No obstacles yet. Sketch only - the figures are rough and
# live in this one file (the lengths printed at the end are measured from the waypoints below).
# Drawn after ArtSource/PawnRush/BanquetHall/banquet_options_sketch.py.
#
#   python kitchen_options_sketch.py <out.svg>
import math
import sys

INK, PAPER, GREY, DARK = "#2b2622", "#fbf6ea", "#6b6258", "#3a3531"
STONE, FLOOR, WALNUT, CREAM, TAN = "#d9d2c2", "#ece5d6", "#8a5a36", "#f3e6c8", "#d8c39a"
COPPER, IRON, WATER, EMBER, GREEN, RED = "#c9772e", "#4a4744", "#a9d3e6", "#f0a13c", "#2f8a4e", "#c8472f"
LOW, MID, HIGH = "#9c1f17", "#e0701a", "#1f5a96"      # the way's colour by height: worktop, pot rims, rack
out = []


def w(s):
    out.append(s)


def text(x, y, s, size=12, anchor="start", weight="normal", fill=INK):
    w('<text x="%.1f" y="%.1f" font-size="%d" text-anchor="%s" font-weight="%s" fill="%s">%s</text>' % (x, y, size, anchor, weight, fill, s))


def box(x, y, wd, ht, fill, stroke=INK, width=1.0, extra=""):
    w('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" fill="%s" stroke="%s" stroke-width="%.1f" %s/>' % (x, y, wd, ht, fill, stroke, width, extra))


def dot(x, y, r, fill, stroke=INK, width=1.0, extra=""):
    w('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="%s" stroke="%s" stroke-width="%.1f" %s/>' % (x, y, r, fill, stroke, width, extra))


def seg(x0, y0, x1, y1, stroke=INK, width=1.0, extra=""):
    w('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="%.1f" %s/>' % (x0, y0, x1, y1, stroke, width, extra))


def poly(points, fill, stroke=INK, width=1.0, extra=""):
    w('<polygon points="%s" fill="%s" stroke="%s" stroke-width="%.1f" %s/>' % (" ".join("%.1f,%.1f" % p for p in points), fill, stroke, width, extra))


def line(points, stroke, width, extra=""):
    w('<polyline points="%s" fill="none" stroke="%s" stroke-width="%.1f" stroke-linejoin="round" stroke-linecap="round" %s/>' % (
        " ".join("%.1f,%.1f" % p for p in points), stroke, width, extra))


def head(x0, y0, x1, y1, colour, size=8.0):
    a = math.atan2(y1 - y0, x1 - x0)
    poly([(x1 + 3 * math.cos(a), y1 + 3 * math.sin(a)), (x1 - size * math.cos(a - 0.5), y1 - size * math.sin(a - 0.5)),
          (x1 - size * math.cos(a + 0.5), y1 - size * math.sin(a + 0.5))], colour, colour, 0.5)


def pawn(x, y, s=1.0, colour="#ffffff"):
    # a pawn standing with its feet at (x, y); s = pixels per metre, the pawn is 1.75 m tall
    h = 1.75 * s
    poly([(x, y - h * 0.72), (x - h * 0.3, y), (x + h * 0.3, y)], colour, INK, 0.8)
    dot(x, y - h * 0.8, h * 0.22, colour, INK, 0.8)


def cook(x, y, s, label=True):
    # a cook piece about 8 m tall: body, head, a white toque
    h = 8.0 * s
    poly([(x - h * 0.2, y), (x - h * 0.12, y - h * 0.68), (x + h * 0.12, y - h * 0.68), (x + h * 0.2, y)], "#cfd6dc", "#8fa0ad", 1.0, 'fill-opacity="0.9"')
    dot(x, y - h * 0.76, h * 0.11, "#cfd6dc", "#8fa0ad", 1.0)
    box(x - h * 0.09, y - h * 1.0, h * 0.18, h * 0.15, "#ffffff", "#8fa0ad", 1.0)
    if label:
        text(x, y - h * 1.05, "요리사 8 m", 9, "middle", "normal", GREY)


def tone(y):
    return LOW if y < 6.0 else (MID if y < 11.0 else HIGH)


def length(way):
    total, marks = 0.0, [0.0]
    for a, b in zip(way, way[1:]):
        total += math.sqrt(sum((b[i] - a[i]) ** 2 for i in range(3)))
        marks.append(total)
    return total, marks


# ---------------------------------------------------------------- the three ways (x east, y up, z north; metres)
# Each point: (x, y, z). BEATS: index of the waypoint a beat's number is written at, and its name.
WAY_A = [(0, 0, 0), (-6, 0, 10), (-20, 0, 14), (-20, 4.4, 11), (-33, 4.4, 9), (-36, 4.4, 20), (-32.5, 4.4, 27), (-32.5, 4.4, 50),
         (-28, 3.4, 54), (-17, 3.4, 56), (-13, 4.4, 57), (-5, 4.6, 55), (5, 4.6, 37), (12.5, 4.4, 31), (24, 4.4, 30.5),
         (26.5, 8.0, 36), (26.5, 8.0, 58), (24, 8.0, 63.5), (14, 12.4, 64.5), (5, 12.4, 76), (0, 12.4, 84), (0, 12.4, 92)]
BEATS_A = [(1, "저장"), (7, "물"), (11, "도마"), (14, "불·화구"), (16, "불·솥"), (19, "배식")]
EASY_A = [(0, 0, 3), (0, 4.4, 22), (0, 4.4, 68), (0, 4.4, 75), (-3, 4.4, 80.5), (-37.7, 12.4, 80.5), (-37.7, 12.4, 87.5), (0, 12.4, 87.5), (0, 12.4, 92)]

WAY_B = [(0, 0, 0), (0, 0, 30), (0, 4.4, 34), (-9, 4.4, 46), (-26, 4.4, 46), (-28, 4.4, 33), (-36, 4.4, 33), (-36, 6.5, 59), (-28, 9, 59),
         (-15.5, 9, 53), (-9, 9, 60), (0, 9, 62.5), (9, 9, 60), (15.5, 9, 53), (28, 9, 59), (36, 10.5, 59), (36, 13, 33), (28, 15, 33),
         (14, 15, 38), (6, 15, 47), (0, 15, 62), (0, 15, 84), (0, 15, 92)]
BEATS_B = [(1, "바닥"), (3, "화구"), (6, "물"), (11, "선반 고리"), (15, "제과"), (20, "후드·배식")]
EASY_B = [(0, 0, 4), (0, 0, 28), (-16, 3, 40), (-16, 7, 54), (0, 10.5, 64), (16, 13.5, 54), (10, 15, 64), (0, 15, 70), (0, 15, 92)]

WAY_C = [(0, 0, 0), (0, 0, 7), (0, 4.4, 11), (0, 4.4, 56), (0, 4.4, 63), (-30, 4.4, 64), (-30, 5.5, 72), (-12, 7, 73), (10, 9, 73),
         (30, 10.5, 73), (32.5, 15.5, 68), (0, 15.5, 67), (0, 15.5, 84)]
BEATS_C = [(1, "오르기"), (3, "준비대"), (5, "화덕 앞"), (7, "큰 솥"), (8, "꼬치"), (11, "굴뚝 선반")]
EASY_C = [(0, 0, 3), (0, 4.4, 11), (0, 4.4, 56), (0, 4.4, 63), (-33, 4.4, 62), (-34.5, 10, 40), (-33, 15.5, 62), (-33, 15.5, 67), (0, 15.5, 67), (0, 15.5, 84)]

S = 4.5          # pixels per metre, plans and cuts alike
HALF = 40.0      # the widest room's half width; every plan uses the same frame so the three compare at one scale


def frame(X0, Y0):
    def px(x):
        return X0 + (x + HALF) * S

    def pz(z):
        return Y0 + (92.0 - z) * S

    def rect(x0, x1, z0, z1, fill, stroke=INK, width=1.0, extra=""):
        box(px(x0), pz(z1), (x1 - x0) * S, (z1 - z0) * S, fill, stroke, width, extra)

    def circle(x, z, r, fill, stroke=INK, width=1.0, extra=""):
        dot(px(x), pz(z), r * S, fill, stroke, width, extra)

    def label(x, z, s, size=10, anchor="middle", weight="normal", fill=INK):
        text(px(x), pz(z), s, size, anchor, weight, fill)

    return px, pz, rect, circle, label


def draw_way(px, pz, way, beats, easy):
    # the easy way first (under), dashed green
    line([(px(x), pz(z)) for x, y, z in easy], GREEN, 3.2, 'stroke-dasharray="8 5"')
    # the way, coloured by its height, an arrow head on every long leg
    for a, b in zip(way, way[1:]):
        c = tone((a[1] + b[1]) / 2.0)
        line([(px(a[0]), pz(a[2])), (px(b[0]), pz(b[2]))], c, 4.2)
    for a, b in zip(way, way[1:]):
        if math.hypot(b[0] - a[0], b[2] - a[2]) >= 9.0:
            mx, mz = (a[0] + b[0]) / 2.0, (a[2] + b[2]) / 2.0
            head(px(a[0]), pz(a[2]), px(mx), pz(mz), tone((a[1] + b[1]) / 2.0), 9.0)
    a, b = way[-2], way[-1]
    head(px(a[0]), pz(a[2]), px(b[0]), pz(b[2]) - 4, tone(b[1]), 11.0)
    for n, (i, name) in enumerate(beats):
        x, y, z = way[i]
        dot(px(x), pz(z), 8.5, "#ffffff", tone(y), 2.0)
        text(px(x), pz(z) + 4, str(n + 1), 11, "middle", "bold", INK)


def room(px, pz, rect, x0, x1, z0, z1):
    rect(x0, x1, z0, z1, FLOOR, WALNUT, 3.0)
    # the back door (south) and the way out (north)
    box(px(-6), pz(z0) - 2, 12 * S, 4, PAPER, "none", 0)
    box(px(-5), pz(z1) - 2, 10 * S, 4, PAPER, "none", 0)
    poly([(px(0), pz(z0) + 3), (px(0) - 7, pz(z0) + 15), (px(0) + 7, pz(z0) + 15)], DARK, DARK, 0.5)
    text(px(0) + 12, pz(z0) + 15, "뒷문 (입구)", 10, "start", "normal", GREY)
    text(px(0) + 12, pz(z1) - 7, "출구 → 미니게임 2", 10, "start", "normal", GREY)


def plan_a(X0, Y0):
    px, pz, rect, circle, label = frame(X0, Y0)
    room(px, pz, rect, -40, 40, 0, 92)
    rect(-38, -9, 3, 12, TAN, WALNUT, 1.2)                       # larder shelves
    label(-23.5, 6.2, "식료품 선반 (저장)", 10)
    rect(9, 38, 3, 12, "#e6dcc4", WALNUT, 0.8)
    label(23.5, 6.2, "밀가루 자루 · 통", 10, "middle", "normal", GREY)
    rect(-39, -34.8, 16, 60, TAN, WALNUT, 1.0)                   # plate rack on the west wall
    rect(-33, -12, 24, 60, STONE, DARK, 1.4, 'rx="14"')          # the sink
    rect(-30.5, -14.5, 26.5, 57.5, WATER, "#6fa9c4", 1.0, 'rx="10"')
    label(-22.5, 41, "물", 20, "middle", "bold", "#2f6f8f")
    label(-22.5, 36.5, "세척 수조", 10, "middle", "normal", "#2f6f8f")
    circle(-22.5, 63.5, 2.2, COPPER, DARK, 1.0)
    label(-22.5, 68.2, "펌프", 9, "middle", "normal", GREY)
    rect(-5, 5, 22, 68, CREAM, WALNUT, 1.4)                      # the long table
    label(-2.7, 30.5, "도", 13, "middle", "bold", WALNUT)
    label(-2.7, 26.6, "마", 13, "middle", "bold", WALNUT)
    rect(12, 32, 28, 66, IRON, DARK, 1.4)                        # the range island
    for z in (36, 47, 58):
        circle(26.5, z, 4.7, COPPER, DARK, 1.0)
    for x in (15, 19.5):
        circle(x, 31, 1.6, EMBER, DARK, 0.8)
    for z in (40, 47, 54, 61):
        circle(16.5, z, 1.7, EMBER, DARK, 0.8)
    rect(10, 34, 26, 68, "none", COPPER, 1.4, 'stroke-dasharray="6 4"')   # the hood above
    circle(21, 47, 3.2, "none", COPPER, 1.4, 'stroke-dasharray="3 3"')
    label(22, 21.6, "불 — 화덕 섬 · 구리 후드", 10, "middle", "bold", "#8a4a12")
    rect(36, 39.5, 34, 58, "#b9a48c", DARK, 1.0)                 # the bread oven in the east wall
    label(39, 30.6, "빵 화덕", 9, "end", "normal", GREY)
    rect(-39, 39, 75, 84, "#e6dcc4", WALNUT, 0.8)                # the serving counter under the gallery
    rect(-39, 39, 84, 91, "#efe2bf", WALNUT, 1.0)                # the serving gallery
    rect(-37.7, -3, 79, 82, "#d6e8d4", GREEN, 1.0)               # the footmen's stair, on the wall
    rect(-4, 4, 78, 84, "#fff8e6", DARK, 1.4)
    rect(-2.2, 2.2, 68.6, 74.4, "#c9a27c", WALNUT, 1.0)          # the serving trolley that becomes the bridge
    label(22, 86.3, "배식 회랑 (12.4 m)", 9, "middle", "normal", WALNUT)
    label(24, 78.2, "배식대 (4.4 m)", 9, "middle", "normal", WALNUT)
    label(6, 80.6, "배식 승강기", 9, "start", "bold", INK)
    label(-3.4, 70.6, "배식 수레", 9, "end", "normal", GREEN)
    seg(px(14), pz(64.5), px(0), pz(84), COPPER, 1.2, 'stroke-dasharray="2 3"')
    draw_way(px, pz, WAY_A, BEATS_A, EASY_A)
    label(-1.6, 16.2, "쉬운 길", 9, "end", "bold", GREEN)
    label(-20, 76.2, "시종의 계단 (쉬운 길)", 9, "middle", "bold", GREEN)


def plan_b(X0, Y0):
    px, pz, rect, circle, label = frame(X0, Y0)
    room(px, pz, rect, -40, 40, 0, 92)
    rect(-38, -9, 3, 11, TAN, WALNUT, 1.0)
    rect(9, 38, 3, 11, TAN, WALNUT, 1.0)
    label(-23.5, 5.8, "식료품 선반", 10, "middle", "normal", GREY)
    label(23.5, 5.8, "식료품 선반", 10, "middle", "normal", GREY)
    rect(-38.5, -26, 30, 62, STONE, DARK, 1.4, 'rx="10"')        # the sink on the west wall
    rect(-36.5, -28, 32.5, 59.5, WATER, "#6fa9c4", 1.0, 'rx="7"')
    label(-31.6, 44.5, "물", 15, "middle", "bold", "#2f6f8f")
    rect(26, 38.5, 30, 62, "#b9a48c", DARK, 1.4)                 # the oven and pastry counter on the east wall
    label(30.6, 46.5, "제과", 12, "middle", "bold", DARK)
    label(30.6, 42.6, "빵 화덕", 9, "middle", "normal", DARK)
    circle(0, 46, 16.6, "none", COPPER, 1.4, 'stroke-dasharray="6 4"')   # the hood
    circle(0, 46, 14, IRON, DARK, 1.4)                           # the island
    for a in range(4):
        circle(7.4 * math.cos(math.radians(45 + a * 90)), 46 + 7.4 * math.sin(math.radians(45 + a * 90)), 4.1, COPPER, DARK, 1.0)
    circle(0, 46, 2.6, "none", COPPER, 1.4, 'stroke-dasharray="3 3"')
    label(2.5, 24.6, "불 — 가운데 화덕 섬 · 후드", 10, "start", "bold", "#8a4a12")
    rect(-39, 39, 84, 91, "#efe2bf", WALNUT, 1.0)
    rect(-4, 4, 78, 84, "#fff8e6", DARK, 1.4)
    label(-21, 86.3, "배식 회랑 (15 m)", 9, "middle", "normal", WALNUT)
    label(6, 80.6, "배식 승강기", 9, "start", "bold", INK)
    draw_way(px, pz, WAY_B, BEATS_B, EASY_B)
    label(-18.5, 39.6, "쉬운 길", 9, "end", "bold", GREEN)


def plan_c(X0, Y0):
    px, pz, rect, circle, label = frame(X0, Y0)
    room(px, pz, rect, -36, 36, 0, 84)
    rect(-34.5, -22, 14, 42, STONE, DARK, 1.0, 'rx="8" opacity="0.7"')
    rect(-32.5, -24, 16, 40, WATER, "#6fa9c4", 0.8, 'rx="6" opacity="0.7"')
    label(-28.2, 29.5, "세척 수조", 9, "middle", "normal", GREY)
    label(-28.2, 26.3, "(배경)", 9, "middle", "normal", GREY)
    rect(22, 34.5, 14, 42, TAN, WALNUT, 1.0, 'opacity="0.7"')
    label(28.2, 29.5, "식료품 선반", 9, "middle", "normal", GREY)
    label(28.2, 26.3, "(배경)", 9, "middle", "normal", GREY)
    rect(-5, 5, 10, 56, CREAM, WALNUT, 1.4)
    label(-6.5, 32, "준비대", 10, "end", "bold", WALNUT)
    rect(-36, 36, 66, 84, "#b9a48c", DARK, 1.4)                  # the hearth wall
    for x0, x1, name in ((-32, -12, "끓이는 화덕"), (-10, 10, "꼬치 화덕"), (12, 32, "빵 화덕")):
        rect(x0, x1, 66, 80, "#4a3327", DARK, 1.0)
        rect(x0 + 1.5, x1 - 1.5, 69, 78.5, EMBER, "none", 0, 'opacity="0.55"')
        label((x0 + x1) / 2.0, 81.2, name, 9, "middle", "bold", "#ffffff")
    circle(-22, 73, 4.6, COPPER, DARK, 1.0)
    for z in (70.5, 73.5, 76.5):
        seg(px(-8.5), pz(z), px(8.5), pz(z), DARK, 1.6)
    label(20.5, 59.6, "불 — 북쪽 벽 전체가 화덕", 10, "middle", "bold", "#8a4a12")
    draw_way(px, pz, WAY_C, BEATS_C, EASY_C)
    label(-33, 46.5, "쉬운 길", 9, "start", "bold", GREEN)


# ---------------------------------------------------------------- the cuts (looking north)
def cut_frame(X0, Y1):
    def sx(x):
        return X0 + (x + HALF) * S

    def sy(y):
        return Y1 - y * S

    def slab(x0, x1, y0, y1, fill, stroke=INK, width=1.0, extra=""):
        box(sx(x0), sy(y1), (x1 - x0) * S, (y1 - y0) * S, fill, stroke, width, extra)

    def tick(x, heights):
        for h, name in heights:
            seg(sx(x) - 4, sy(h), sx(x), sy(h), GREY, 1.0)
            text(sx(x) - 6, sy(h) + 3.5, name, 9, "end", "normal", GREY)

    return sx, sy, slab, tick


def shell(sx, sy, slab, half, top):
    slab(-half, half, -0.8, 0, "#cfc6b3", "none", 0)
    seg(sx(-half), sy(0), sx(-half), sy(top - 4), WALNUT, 2.5)
    seg(sx(half), sy(0), sx(half), sy(top - 4), WALNUT, 2.5)
    line([(sx(-half), sy(top - 4)), (sx(-10), sy(top)), (sx(10), sy(top)), (sx(half), sy(top - 4))], WALNUT, 2.5)


def hood(sx, sy, x0, x1, mouth, c0, c1, top):
    poly([(sx(x0), sy(mouth)), (sx(x1), sy(mouth)), (sx(c1 + 1), sy(mouth + 7)), (sx(c1), sy(top)), (sx(c0), sy(top)), (sx(c0 - 1), sy(mouth + 7))],
         COPPER, DARK, 1.2, 'fill-opacity="0.55"')


def cut_a(X0, Y1):
    sx, sy, slab, tick = cut_frame(X0, Y1)
    shell(sx, sy, slab, 40, 34)
    slab(-39, 39, 12.0, 12.4, "#efe2bf", WALNUT, 0.8, 'opacity="0.6"')            # the gallery on the far wall
    slab(-4, 4, 4.4, 19, "none", GREY, 1.0, 'stroke-dasharray="4 3"')              # the food lift's shaft behind
    text(sx(0), sy(20.2), "배식 승강기 (뒤)", 9, "middle", "normal", GREY)
    slab(-39, -34.8, 0, 9, TAN, WALNUT, 1.0)                                       # plate rack
    slab(-33, -12, 0, 4.4, STONE, DARK, 1.2)                                       # sink
    slab(-30.5, -14.5, 1.6, 3.4, WATER, "#6fa9c4", 0.8)
    slab(-30.5, -14.5, 3.4, 4.4, PAPER, "none", 0)
    text(sx(-22.5), sy(5.6), "세척 수조", 9, "middle", "bold", "#2f6f8f")
    slab(-5, 5, 3.8, 4.4, CREAM, WALNUT, 1.2)                                      # table
    for x in (-4.2, 3.4):
        slab(x, x + 0.8, 0, 3.8, "#c9a27c", "none", 0)
    text(sx(1.4), sy(5.4), "도마", 9, "start", "bold", WALNUT)
    slab(12, 32, 0, 4.4, IRON, DARK, 1.2)                                          # range, one pot on it
    slab(21.8, 31.2, 4.4, 8.0, COPPER, DARK, 1.0)
    slab(21.4, 31.6, 8.0, 8.5, "#dd9a55", DARK, 0.8)
    for x in (15, 18.2):
        poly([(sx(x - 0.9), sy(4.4)), (sx(x), sy(6.6)), (sx(x + 0.9), sy(4.4))], EMBER, "none", 0)
    hood(sx, sy, 10, 34, 15.5, 18.5, 24.5, 34)
    text(sx(21.5), sy(18.2), "구리 후드", 9, "middle", "bold", "#8a4a12")
    slab(36, 39.5, 0, 12, "#b9a48c", DARK, 1.0)
    seg(sx(14), sy(13.6), sx(4), sy(13.6), COPPER, 1.6, 'stroke-dasharray="2 3"')
    text(sx(9), sy(10.2), "냄비 걸이", 9, "middle", "normal", "#8a4a12")
    cook(sx(-8.6), sy(0), S)
    cook(sx(8.5), sy(0), S, False)
    pawn(sx(-1.5), sy(4.4), S)
    pawn(sx(26.5), sy(8.5), S)
    pawn(sx(-36.5), sy(0), S)
    tick(-40, ((0, "0"), (4.4, "4.4"), (8, "8"), (12.4, "12.4"), (30, "천장 34")))


def cut_b(X0, Y1):
    sx, sy, slab, tick = cut_frame(X0, Y1)
    shell(sx, sy, slab, 40, 34)
    slab(-39, 39, 14.6, 15.0, "#efe2bf", WALNUT, 0.8, 'opacity="0.6"')
    slab(-38.5, -26, 0, 4.4, STONE, DARK, 1.2)
    slab(-36.5, -28, 1.6, 3.4, WATER, "#6fa9c4", 0.8)
    slab(-36.5, -28, 3.4, 4.4, PAPER, "none", 0)
    slab(26, 38.5, 0, 13, "#b9a48c", DARK, 1.2)
    slab(28.5, 36, 0, 7, "#4a3327", DARK, 0.8)
    slab(-14, 14, 0, 4.4, IRON, DARK, 1.2)
    for x in (-7.4, 7.4):
        slab(x - 4.1, x + 4.1, 4.4, 7.6, COPPER, DARK, 1.0)
    for x0, x1 in ((-17, -13.4), (13.4, 17)):
        slab(x0, x1, 8.6, 9.0, "#efe2bf", WALNUT, 1.0)
    for x in (-15.2, 15.2):
        seg(sx(x), sy(0), sx(x), sy(8.6), "#8f989f", 2.0)
    hood(sx, sy, -16.6, 16.6, 15.6, -3, 3, 34)
    for x0, x1 in ((-16.6, -12.6), (12.6, 16.6)):
        slab(x0, x1, 14.6, 15.0, "#efe2bf", WALNUT, 1.0)
    text(sx(0), sy(11.2), "세 층: 4.4 · 9 · 15", 9, "middle", "bold", INK)
    text(sx(0), sy(26), "후드 · 굴뚝", 9, "middle", "bold", "#8a4a12")
    cook(sx(-21.6), sy(0), S)
    pawn(sx(0), sy(4.4), S)
    pawn(sx(-15.2), sy(9.0), S)
    pawn(sx(14.6), sy(15.0), S)
    tick(-40, ((0, "0"), (4.4, "4.4"), (9, "9"), (15, "15"), (30, "천장 34")))


def cut_c(X0, Y1):
    sx, sy, slab, tick = cut_frame(X0, Y1)
    slab(-36, 36, -0.8, 0, "#cfc6b3", "none", 0)
    slab(-36, 36, 0, 30, "#b9a48c", DARK, 1.4)                                     # the wall, face on
    for x0, x1 in ((-32, -12), (-10, 10), (12, 32)):
        w('<path d="M %.1f %.1f L %.1f %.1f Q %.1f %.1f %.1f %.1f L %.1f %.1f Z" fill="#4a3327" stroke="%s" stroke-width="1.2"/>' % (
            sx(x0), sy(0), sx(x0), sy(9.5), sx((x0 + x1) / 2.0), sy(16.5), sx(x1), sy(9.5), sx(x1), sy(0), DARK))
        for k in range(5):
            fx = x0 + 3 + k * (x1 - x0 - 6) / 4.0
            poly([(sx(fx - 1.3), sy(0)), (sx(fx), sy(2.6 + (k % 2) * 0.9)), (sx(fx + 1.3), sy(0))], EMBER, "none", 0)
        poly([(sx(x0 + 1), sy(15.6)), (sx(x1 - 1), sy(15.6)), (sx((x0 + x1) / 2.0 + 3), sy(30)), (sx((x0 + x1) / 2.0 - 3), sy(30))], "#a8937b", DARK, 0.8, 'fill-opacity="0.8"')
    slab(-36, 36, 15.0, 15.6, CREAM, WALNUT, 1.2)                                  # the mantel shelf
    slab(-5, 5, 15.6, 21.5, PAPER, DARK, 1.2)                                      # the serving window
    text(sx(0), sy(22.6), "배식 창 (출구)", 9, "middle", "bold", INK)
    seg(sx(-22), sy(12.4), sx(-22), sy(8.6), DARK, 1.2)                            # the great pot on its chain
    w('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="%s" stroke="%s" stroke-width="1"/>' % (sx(-22), sy(5.6), 5.0 * S, 3.2 * S, COPPER, DARK))
    for y in (4.6, 7.0, 9.4):                                                      # the spits
        seg(sx(-9), sy(y), sx(9), sy(y), DARK, 1.8)
        w('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="#b5651d" stroke="%s" stroke-width="0.8"/>' % (sx(0), sy(y), 4.0 * S, 0.9 * S, DARK))
    w('<path d="M %.1f %.1f Q %.1f %.1f %.1f %.1f Z" fill="#d7c2a6" stroke="%s" stroke-width="1"/>' % (sx(14.5), sy(3), sx(22), sy(13.5), sx(29.5), sy(3), DARK))
    slab(18.5, 25.5, 3, 6.2, "#2b2622", DARK, 0.8)
    slab(-5, 5, 3.8, 4.4, CREAM, WALNUT, 1.0, 'opacity="0.75"')                    # the table, end on, in front
    for x in (-4.2, 3.4):
        slab(x, x + 0.8, 0, 3.8, "#c9a27c", "none", 0, 'opacity="0.75"')
    pts = [(0, 4.4), (-30, 4.4), (-30, 5.5), (-12, 7), (10, 9), (30, 10.5), (32.5, 15.6), (0, 15.6)]
    for a, b in zip(pts, pts[1:]):
        c = tone((a[1] + b[1]) / 2.0 + (0.5 if b[1] > 15 else 0))
        line([(sx(a[0]), sy(a[1]) - 2), (sx(b[0]), sy(b[1]) - 2)], c, 3.4)
        if abs(b[0] - a[0]) > 12:
            head(sx(a[0]), sy(a[1]) - 2, sx((a[0] + b[0]) / 2.0), sy((a[1] + b[1]) / 2.0) - 2, c, 8.0)
    head(sx(0), sy(15.6) - 2, sx(0), sy(19), HIGH, 9.0)
    pawn(sx(-20), sy(15.6), S)
    pawn(sx(3), sy(4.4), S)
    tick(-36, ((0, "0"), (4.4, "4.4"), (10.5, "10.5"), (15.6, "15.5"), (30, "30")))


# ---------------------------------------------------------------- the height along the way
def profile(X0, Y1, way, beats, easy):
    total, marks = length(way)
    etotal, emarks = length(easy)
    kx, ky = 360.0 / 300.0, 5.0
    top = Y1 - 17 * ky
    box(X0, top, 372, 17 * ky, "#f4eedf", GREY, 0.8)
    for h in (4.4, 8, 12.4):
        seg(X0, Y1 - h * ky, X0 + 372, Y1 - h * ky, "#d8cfbc", 0.8, 'stroke-dasharray="3 3"')
    for d in (0, 100, 200, 300):
        text(X0 + d * kx, Y1 + 11, "%d m" % d, 9, "middle", "normal", GREY)
    line([(X0 + m * kx, Y1 - p[1] * ky) for m, p in zip(emarks, easy)], GREEN, 2.0, 'stroke-dasharray="5 4"')
    for (ma, a), (mb, b) in zip(zip(marks, way), zip(marks[1:], way[1:])):
        line([(X0 + ma * kx, Y1 - a[1] * ky), (X0 + mb * kx, Y1 - b[1] * ky)], tone((a[1] + b[1]) / 2.0), 3.0)
    for n, (i, name) in enumerate(beats):
        x, y = X0 + marks[i] * kx, Y1 - way[i][1] * ky
        dot(x, y, 7.0, "#ffffff", tone(way[i][1]), 1.6)
        text(x, y + 3.5, str(n + 1), 9, "middle", "bold", INK)
    text(X0, top - 6, "길을 따라 본 높이 — 본 코스 약 %d m · 쉬운 길(초록) 약 %d m" % (round(total / 5.0) * 5, round(etotal / 5.0) * 5), 10, "start", "bold", INK)
    return total, etotal


def notes(X0, Y0, lines):
    y = Y0
    for kind, s in lines:
        if kind:
            text(X0, y, kind, 11, "start", "bold", {"좋은 점": GREEN, "걸리는 점": RED, "쉬운 길": GREEN}.get(kind, INK))
        text(X0 + 62, y, s, 11, "start", "normal", DARK)
        y += 16


# ---------------------------------------------------------------- the sheet
W, H = 1500, 1235
w('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 %d %d" width="%d" height="%d" font-family="Malgun Gothic, Apple SD Gothic Neo, sans-serif">' % (W, H, W, H))
w('<rect width="%d" height="%d" fill="%s"/>' % (W, H, PAPER))
text(40, 38, "2-5 왕궁 주방 — 구조 세 안 (스케치): 불을 어디에 두는가", 21, "start", "bold")
text(40, 60, "장애물은 아직 없다 — 방의 배치와 그 안을 지나는 한 줄 길만. 수치는 대강이고 손으로 잡은 것이다(아무도 달려 보지 않았다). 세 안 모두 같은 축척, 북쪽이 위.", 12)
# legend
lx = 40
for c, name in ((LOW, "본 코스 · 조리대 높이(0 ~ 6 m)"), (MID, "본 코스 · 솥 높이(6 ~ 11 m)"), (HIGH, "본 코스 · 냄비 걸이 높이(11 m ~)")):
    seg(lx, 80, lx + 34, 80, c, 4.2)
    text(lx + 40, 84, name, 11)
    lx += 250
seg(lx, 80, lx + 34, 80, GREEN, 3.2, 'stroke-dasharray="8 5"')
text(lx + 40, 84, "쉬운 길(낙오자 구제)", 11)
lx += 190
dot(lx + 8, 80, 8, "#ffffff", LOW, 2.0)
text(lx + 8, 84, "1", 10, "middle", "bold")
text(lx + 22, 84, "비트가 벌어질 자리", 11)
lx += 150
seg(lx, 86, lx + 10 * S, 86, INK, 2.0)
seg(lx, 82, lx, 90, INK, 1.5)
seg(lx + 10 * S, 82, lx + 10 * S, 90, INK, 1.5)
text(lx + 10 * S + 6, 90, "10 m", 11)

COLS = (40, 530, 1020)
TITLES = (("안 A (권장) — 물과 불", "물을 왼쪽으로 감고, 도마를 건너, 불을 오른쪽으로 감아 오른다"),
          ("안 B — 불의 섬", "가운데 화덕 섬을 세 번 드나든다 (세 층)"),
          ("안 C — 큰 화덕 벽", "준비대로 다가가 북쪽 화덕 벽을 옆으로 탄다"))
PLAN_Y, CUT_Y, PROF_Y, NOTE_Y = 166.0, 796.0, 926.0, 966.0
results = []
for X0, (title, sub), plan, cut, way, beats, easy in zip(COLS, TITLES, (plan_a, plan_b, plan_c), (cut_a, cut_b, cut_c),
                                                          (WAY_A, WAY_B, WAY_C), (BEATS_A, BEATS_B, BEATS_C), (EASY_A, EASY_B, EASY_C)):
    text(X0, 116, title, 16, "start", "bold", RED if "권장" in title else INK)
    text(X0, 134, sub, 11, "start", "normal", "#4a433c")
    plan(X0, PLAN_Y)
    text(X0, CUT_Y - 34 * S - 10, "동서로 자른 모습 (북쪽을 보고)" if cut is not cut_c else "북쪽 화덕 벽을 마주 본 모습", 10, "start", "bold", INK)
    cut(X0, CUT_Y)
    results.append(profile(X0, PROF_Y, way, beats, easy))

notes(COLS[0], NOTE_Y, (
    ("뼈대", "뒷문 → 식료품 선반 → 세척 수조를 감아 돌고 → 가운데 도마를"),
    ("", "건너 → 화덕 섬을 감아 오르고 → 냄비 걸이로 배식 승강기."),
    ("비트", "①저장 ②물 ③도마 ④화구 ⑤솥 ⑥배식 — 요리가 되는 순서."),
    ("좋은 점", "실제 주방의 배치(저장 · 물 · 도마 · 불 · 배식) 그대로이고,"),
    ("", "길이 한 줄로 읽힌다. 한 방이라 열두 명이 서로 다 보인다."),
    ("", "뒤쪽(솥 → 승강기)에 따라붙는 구간을 둘 자리가 있다."),
    ("걸리는 점", "높이의 재미가 뒤쪽 절반(불)에 몰린다. 길 약 235 m로"),
    ("", "대계단(303 m)보다 짧다 — 방을 조금 키워야 한다."),
    ("", "천문대의 '구조물을 차례로'와 닮아 보일 수 있다 — 속으로"),
    ("", "들어가지 않고 가장자리를 감아 도는 것이 다르다."),
    ("쉬운 길", "가운데 준비대를 곧장: 자루 비탈 → 도마 위 판자 길 → 배식"),
    ("", "수레 → 북쪽 벽 시종의 계단. 물 · 불 두 바퀴를 돌지 않는다."),
))
notes(COLS[1], NOTE_Y, (
    ("뼈대", "바닥을 달려 화덕 섬에 오르고(4.4), 물을 돌아 섬의 선반"),
    ("", "고리로(9), 제과대를 돌아 후드 밑으로(15) — 세 번 드나든다."),
    ("비트", "①바닥 ②화구 ③물 ④선반 고리 ⑤제과 ⑥후드 · 배식."),
    ("좋은 점", "선두는 머리 위, 꼴찌는 발밑 — 열두 명이 늘 가운데에서"),
    ("", "만난다. '주방의 심장' 그림이 가장 세다."),
    ("걸리는 점", "길이 가운데에서 세 겹으로 엉킨다(대연회장 때의 '길을"),
    ("", "모르겠음'). '가운데로 모여 오른다'는 대계단과, '같은 곳을"),
    ("", "세 번'은 대연회장과 닮았다. 위층에서 밀려 떨어지면 한"),
    ("", "바퀴를 잃는다 → 층을 9 m씩 띄우면 출구가 22 m."),
    ("쉬운 길", "섬을 감아 오르는 비탈(15 m를 오르려면 약 65 m) —"),
    ("", "붙일 벽이 없어 허공에 뜨기 쉽다."),
))
notes(COLS[2], NOTE_Y, (
    ("뼈대", "긴 준비대 위로 북쪽 벽까지 가서, 세 화덕(끓이기 · 꼬치 ·"),
    ("", "빵)을 서 → 동으로 꿰고, 굴뚝 선반으로 접어 돌아온다."),
    ("비트", "①오르기 ②준비대 ③화덕 앞 ④큰 솥 ⑤꼬치 ⑥굴뚝 선반."),
    ("좋은 점", "한 벽에 열두 명이 다 보이는 무대. 위험이 아래(불)에서"),
    ("", "온다 — 대계단(위에서) · 천문대(발밑 · 빛)와 다르다."),
    ("걸리는 점", "벽을 접어 오르는 것이 성벽길(성벽을 지그재그) · 시계탑"),
    ("", "(벽타기)과 겹친다 — 성벽길은 한 판에 같이 나올 수 있다."),
    ("", "첫 다리(식탁 위로 북쪽)는 대연회장의 첫 다리와 닮았다."),
    ("", "물과 저장은 배경이 된다."),
    ("쉬운 길", "서쪽 벽을 접어 오르는 계단(11 m를 오르려면 약 50 m)"),
    ("", "→ 굴뚝 선반."),
))
text(40, H - 60, "셋 다 대연회장과 같은 '거인의 척도'다: 조리대 4.4 m(대연회장 식탁과 같은 높이), 요리사 기물 약 8 m, 솥 지름 약 9.5 m. 폰(1.75 m)은 조리대 위의 재료만 하다.", 11, "start", "normal", "#4a433c")
text(40, H - 42, "조리대 사이의 바닥은 요리사들이 다니는 통로(폭 7 m — 질주 + 점프 + 다이빙으로도 못 넘는 너비)이고, 떨어지면 바로 앞 체크포인트에서 다시 한다. 건너는 방법이 곧 장치가 된다(다음 단계).", 11, "start", "normal", "#4a433c")
text(40, H - 24, "길이는 이 스크립트의 길 좌표에서 잰 것이다(대계단 현관홀 303 m · 대연회장 297 m · 천문대 206 m). 시간은 장치가 정해져야 셈할 수 있다 — 목표는 대계단과 같은 약 2분 40초.", 11, "start", "normal", "#4a433c")
w('</svg>')
open(sys.argv[1], "w", encoding="utf-8", newline="\n").write("\n".join(out) + "\n")
for name, (total, etotal) in zip("ABC", results):
    print("option %s: way %.0f m, easy way %.0f m" % (name, total, etotal))
print("drawn", sys.argv[1])
