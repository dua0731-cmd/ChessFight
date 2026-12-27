"""The Royal Chapel, 2026-12-25: the fountain court on one sheet (R1186, proposal 3.16).

    python chapel_fountain_sheet.py <out.svg>

Drawn from above, by the numbers of chapel_fountain_model.py: the front of the chapel as it stands beside the plan, the three doors turning one after another,
the seven censers crossing, and the order of the sections before and after. A sketch to choose from, nothing of it built.
"""
import math
import sys

import chapel_fountain_model as M

INK, DIM, NAVY = "#2b2723", "#6b645c", "#2f3f74"
STONE, WALL, FLOOR, WATER, DEEP = "#efe8da", "#a99b84", "#dfd5c1", "#cfe8f5", "#5aa9d6"
DISH, BRASS, WAX, FLAME = "#fffaf0", "#b1852f", "#f0d79a", "#e08a1e"
RED, GREEN, AMBER, DARK = "#c8402c", "#2b8a57", "#e0a020", "#8b8276"
FONT = "'Malgun Gothic','Noto Sans KR',sans-serif"
W = 1600
out = []


def add(s):
    out.append(s)


def text(x, y, s, size=24, fill=INK, bold=False, anchor="start"):
    add(f'<text x="{x:.1f}" y="{y:.1f}" font-size="{size}" fill="{fill}" text-anchor="{anchor}"{" font-weight=\"700\"" if bold else ""}>{s}</text>')


def shape(d, fill="none", stroke="none", sw=2.0, dash="", op=1.0, head=""):
    more = (f' stroke-dasharray="{dash}"' if dash else "") + (f' opacity="{op}"' if op < 1 else "") + (f' marker-end="url(#{head})"' if head else "")
    add(f'<path d="{d}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" stroke-linejoin="round" stroke-linecap="round"{more}/>')


def circle(x, y, r, fill="none", stroke="none", sw=2.0, dash="", op=1.0):
    more = (f' stroke-dasharray="{dash}"' if dash else "") + (f' opacity="{op}"' if op < 1 else "")
    add(f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{r:.1f}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}"{more}/>')


def box(x, y, w, h, fill="none", stroke="none", sw=2.0, rx=0):
    add(f'<rect x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="{h:.1f}" rx="{rx}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}"/>')


class Plan:
    """From above, north up, the font's middle at (cx, cy)."""

    def __init__(self, cx, cy, scale):
        self.cx, self.cy, self.k = cx, cy, scale

    def at(self, r, a):
        return self.cx + self.k * r * math.sin(math.radians(a)), self.cy - self.k * r * math.cos(math.radians(a))

    def xz(self, x, z):
        return self.cx + self.k * x, self.cy - self.k * z

    def band(self, r0, r1, a0, a1, n=24):
        """A piece of a ring from a0 to a1."""
        row = [self.at(r1, a0 + (a1 - a0) * i / n) for i in range(n + 1)] + [self.at(r0, a1 + (a0 - a1) * i / n) for i in range(n + 1)]
        return "M" + " L".join(f"{x:.1f} {y:.1f}" for x, y in row) + "Z"

    def arc(self, r, a0, a1, n=30):
        return "M" + " L".join("%.1f %.1f" % self.at(r, a0 + (a1 - a0) * i / n) for i in range(n + 1))

    def octagon(self, inner):
        r = inner / math.cos(math.pi / 8)
        return "M" + " L".join("%.1f %.1f" % self.at(r, 22.5 + 45 * i) for i in range(8)) + "Z"

    def ring(self, n, r, start, sunk=(), wax=False):
        for i in range(n):
            x, y = self.at(r, start + 360 * i / n)
            if i in sunk:
                circle(x, y, 1.5 * self.k, "#e6f3fa", DEEP, 2, "5 5")
            else:
                circle(x, y, 1.5 * self.k, DISH, BRASS, 2.2)

    def angel(self):
        x, y = self.at(0, 0)
        circle(x, y, 1.6 * self.k, DEEP, NAVY, 2.4)
        circle(x, y, .6 * self.k, "#ffffff", NAVY, 1.6)

    def stair(self, side, r0, r1, a0, a1, wave, wet):
        """a0 the foot, a1 the head, off north; the waves run from the head to the foot."""
        mid = (r0 + r1) / 2
        shape(self.band(r0, r1, side * a0, side * a1), FLOOR, WALL, 2)
        step = math.degrees(3.2 / mid)
        long = math.degrees(3 / mid)
        shape(self.band(r0, r1, side * (wave - long / 2), side * (wave + long / 2)), DEEP if wet else WAX, NAVY if wet else FLAME, 2)
        for i in range(5):
            x, y = self.at(mid + (.85 if i % 2 == 0 else -.85), side * (a0 - step * (i + 1)))
            circle(x, y, .78 * self.k, "#7f9fd0", NAVY, 2)

    def drum(self, x, z, turn=0.0, colour=DARK, r=2.4):
        px, py = self.xz(x, z)
        k = self.k
        box(px - 2.75 * k, py - 2.75 * k, 5.5 * k, 5.5 * k, "#cbbfa9", WALL, 2)
        circle(px, py, r * k, DISH, colour, 5)
        c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
        shape(f"M{px - r * k * c:.1f} {py - r * k * s:.1f} L{px + r * k * c:.1f} {py + r * k * s:.1f}", stroke=colour, sw=6)


def arrow(d, colour, sw=5, dash=""):
    shape(d, stroke="#ffffff", sw=sw + 5, op=.85)
    shape(d, stroke=colour, sw=sw, dash=dash, head={RED: "red", GREEN: "green", NAVY: "navy"}[colour])


def label(x, y, rows, to=None, colour=INK, anchor="start", size=22):
    rows = [rows] if isinstance(rows, str) else rows
    if to:
        ex = x - 8 if anchor == "start" else x + 8
        ey = y - size * .35 if len(rows) == 1 else y + size * .35
        shape(f"M{ex:.1f} {ey:.1f} L{to[0]:.1f} {to[1]:.1f}", stroke=colour, sw=1.8, op=.8)
        circle(to[0], to[1], 4.5, colour, "#fff", 1.5)
    for i, r in enumerate(rows):
        text(x, y + i * size * 1.3, r, size, colour if i == 0 else DIM, i == 0, anchor)


def now(cx, cy, k):
    p = Plan(cx, cy, k)
    x0, y0 = p.xz(-9, 22 + 2.75)
    box(x0, y0, 18 * k, (22 + 2.75 - 16.4) * k, STONE, WALL, 3)
    shape(p.octagon(16.5), STONE, WALL, 6)
    circle(cx, cy, 11.5 * k, WATER, BRASS, 5)
    shape(p.band(11.4, 16.3, 84, 108), FLOOR, WALL, 2)
    p.stair(1, 13, 16.5, 84, 10, 48, False)
    p.ring(10, 8.7, 8)
    p.ring(5, 4.3, 30)
    p.angel()
    ex, ey = p.xz(-6, -11.2)
    box(ex, ey, 12 * k, 5.2 * k, FLOOR, WALL, 2)
    x, y = p.at(15.65, 15.5)
    circle(x, y, 1.2 * k, WAX, FLAME, 4)
    for dx in (-5.8, 0, 5.8):
        p.drum(dx, 22, 0, DARK)
    return p, (x, y)


def plan(cx, cy, k):
    p = Plan(cx, cy, k)
    front, r1 = M.FACADE - (M.ROOM_Z0 + M.ROOM_IN), M.ROOM_IN
    shape(p.octagon(r1), STONE, WALL, 6)
    circle(cx, cy, M.POOL * k, WATER, BRASS, 5)
    shape(p.band(M.POOL, r1 + .4, -M.STAIR_A1, M.STAIR_A1), "#e4dcc9", WALL, 2)
    for side in (1, -1):
        shape(p.band(M.RINGS[2] + 2.5, r1 - .2, side * 81, side * 105), FLOOR, WALL, 2)
        p.stair(side, M.STAIR_IN, r1, M.STAIR_A0, M.STAIR_A1, 60 if side > 0 else 40, True)
        x, y = p.at(M.STAIR_MID, side * 21.5)
        circle(x, y, 1.05 * k, "#ffffff", BRASS, 3)
        circle(x, y, .6 * k, DEEP)
    p.ring(15, M.RINGS[2], 6, sunk=(1, 6, 9, 12))
    p.ring(10, 8.7, 8)
    p.ring(5, 4.3, 30)
    p.angel()
    ex, ey = p.xz(-6, -(M.POOL - .3))
    box(ex, ey, 12 * k, 5.2 * k, FLOOR, WALL, 2)
    for dx, turn, colour in ((-5.8, 0, AMBER), (0, 40, GREEN), (5.8, 0, DARK)):
        p.drum(dx, front + 2.4, turn, colour)
    return p, front


def up(p, side, landing, mid, foot, head, last, start):
    """The way drawn: from the balcony over the dishes to the landing, up the stair's middle, on to a door."""
    a = [start, p.at(landing * .62, side * 140), p.at(landing, side * (foot + 12))]
    b = [p.at(mid, side * (foot + (head - foot) * i / 12)) for i in range(13)]
    return "M%.1f %.1f" % a[0] + " Q%.1f %.1f %.1f %.1f" % (a[1] + a[2]) + "".join(" L%.1f %.1f" % q for q in b + [last])


def main(target):
    top = 96
    box(0, 0, W, top, NAVY)
    text(36, 62, "왕실 예배당 앞부분을 '분수 안뜰'로", 40, "#ffd66b", True)
    text(W - 36, 62, "위에서 본 생각 그림 · 아직 짓지 않음", 26, "#d5dcf0", anchor="end")

    k, cy = 12.6, 500
    # as it stands
    text(290, 150, "지금", 32, INK, True, "middle")
    p, candle = now(290, cy, k)
    label(470, 262, ["거대한 초 · 촛농 파도", "오른쪽에만 있다"], (candle[0] + 22, candle[1] - 12), RED)
    arrow(up(p, 1, 12.6, 14.75, 84, 12, p.xz(0, 18.4), p.xz(1.2, -12.4)), RED, 5, "14 9")
    circle(candle[0], candle[1], 26, "none", RED, 4)

    # the plan
    cx = 960
    text(cx, 150, "새 안", 32, INK, True, "middle")
    p, front = plan(cx, cy, k)
    for s in (1, -1):
        arrow(up(p, s, 17.2, M.STAIR_MID, M.STAIR_A0, M.STAIR_A1 + 5, p.xz(s * 5.6, 20.2), p.xz(s * 1.2, -17)), GREEN, 5, "14 9")
    x, y = p.at(M.RINGS[2], 126)
    label(1262, 742, ["① 바깥 고리 하나 더", "접시 15개, 차례로 잠긴다"], (x + 14, y + 6), NAVY)
    x, y = p.at(M.STAIR_MID + .4, 60)
    label(1262, 408, ["② 물 층계 좌우 대칭", "맑은 물결, 왼쪽 · 오른쪽 번갈아"], (x, y), NAVY)
    x, y = p.at(M.STAIR_MID, 21.5)
    label(1262, 296, ["물동이", "차면 기울어 물결이 된다"], (x, y), NAVY)
    x, y = p.xz(5.8 + 2.4, front + 2.4)
    label(1262, 190, ["③ 예배당의 세 문", "물이 찬 문만 돈다"], (x, y), NAVY)
    x, y = p.at(1.2, 100)
    label(1262, 540, ["천사 분수", "규칙은 그대로"], (x, y), NAVY)
    text(cx, cy + 20.1 * k, "입구", 22, DIM, True, "middle")
    text(290, cy + 15.7 * k, "입구", 22, DIM, True, "middle")
    text(290, cy + 24.4 * k, "너비 33 m", 22, DIM, anchor="middle")
    text(cx, cy + 24.4 * k, "너비 42 m", 22, DIM, anchor="middle")

    # the doors
    y0 = 880
    box(0, y0, W, 56, "#e8ecf6")
    text(36, y0 + 38, "③ 세 문 — 2.8초마다 하나씩 돈다. 문 위 물그릇이 차오르는 문이 다음 문", 27, NAVY, True)
    order = [("왼쪽이 돈다", 0, 1), ("가운데가 돈다", 1, 2), ("오른쪽이 돈다", 2, 1), ("가운데가 돈다", 1, 0)]
    for i, (name, turning, following) in enumerate(order):
        mx, my = 210 + i * 393, y0 + 208
        q = Plan(mx, my, 17.5)
        for d in range(3):
            colour = GREEN if d == turning else AMBER if d == following else DARK
            q.drum(M.DOOR_X[d], 0, 38 if d == turning else 0, colour)
            bx, by = q.xz(M.DOOR_X[d], 3.9)
            box(bx - 27, by - 13, 54, 22, "#ffffff", colour, 3, 6)
            full = 1.0 if d == turning else .62 if d == following else .12
            box(bx - 24, by + 6 - 16 * full, 48, 16 * full, DEEP)
        for n in range(3):
            a = math.radians(38 + 60 + n * 38)
            px, py = q.xz(M.DOOR_X[turning], 0)
            circle(px + 26 * math.cos(a), py + 26 * math.sin(a), 8, NAVY, "#fff", 2)
        text(mx, my + 84, name, 23, GREEN, True, "middle")
        if i < 3:
            arrow(f"M{mx + 176:.1f} {my:.1f} L{mx + 208:.1f} {my:.1f}", NAVY, 4)
    text(36, y0 + 336, "안뜰 쪽(아래) 칸에 선 사람은 예배당으로, 문을 나서지 않고 예배당 쪽 칸에 머문 사람은 도로 안뜰로 실려 간다. 한 번에 셋쯤.", 22, DIM)

    # the censers
    y1 = y0 + 372
    box(0, y1, W, 56, "#e8ecf6")
    text(36, y1 + 38, "⑥ 향로 일곱 — 모두 좌우로 흔들린다. 이웃한 두 향로가 나란해지는 순간에 건너뛴다", 27, NAVY, True)
    ks, mx, my = 46, 317, y1 + 240
    a, long = min(M.windows(2, 1.5))
    t = a + long / 2 + M.AIR / 2                # half way through the best leap from the third to the fourth: they are about level
    box(36, my - 3.9 * ks, mx - 1.75 * ks - 36 - 10, 7.8 * ks, FLOOR, WALL, 2)
    end = mx + 6 * M.PITCH * ks + 1.75 * ks + 10
    box(end, my - 3.9 * ks, W - 36 - end, 7.8 * ks, FLOOR, WALL, 2)
    text(36 + 92, my - 8, "동쪽 회랑", 22, INK, True, "middle")
    text(36 + 92, my + 24, "출발", 20, DIM, anchor="middle")
    text((end + W - 36) / 2, my - 8, "제단 앞", 22, INK, True, "middle")
    text((end + W - 36) / 2, my + 24, "도착", 20, DIM, anchor="middle")
    spots = []
    for i in range(M.COUNT):
        x = mx + i * M.PITCH * ks
        a = M.SWING[i]
        shape(f"M{x:.1f} {my - (a + 1.4) * ks:.1f} L{x:.1f} {my + (a + 1.4) * ks:.1f}", stroke=WALL, sw=2, dash="6 8")
        for s in (1, -1):
            circle(x, my + s * a * ks, 1.4 * ks, "none", WALL, 1.6, "5 7", .7)
        y = my - M.across(i, t) * ks
        spots.append((x, y))
        near = i in (2, 3)
        circle(x, y, 1.4 * ks, "#fff3d0" if near else DISH, GREEN if near else BRASS, 5 if near else 3)
        circle(x, y, .45 * ks, WAX, BRASS, 2)
        v = -M.across_speed(i, t)
        if abs(v) > .45:
            arrow(f"M{x + 1.05 * ks:.1f} {y - math.copysign(.35, v) * ks:.1f} l0 {math.copysign(.3 + abs(v) * .28, v) * ks:.1f}", NAVY, 4)
    (ax, ay), (bx, by) = spots[2], spots[3]
    arrow(f"M{ax + 6:.1f} {ay - 6:.1f} Q{(ax + bx) / 2:.1f} {min(ay, by) - 96:.1f} {bx - 8:.1f} {by - 10:.1f}", GREEN, 6)
    circle((ax + bx) / 2, (min(ay, by) - 96) / 2 + (ay + by) / 4, 15, NAVY, "#fff", 3)
    text(36, y1 + 470, "나란해지는 짝은 1.5초마다 한 칸씩 앞으로 간다(다음은 4번 → 5번). 박자를 타면 멈추지 않고 건너고, 놓치면 3초 기다린다. 간격 3.5 m, 좌우 2.0 ~ 2.6 m.", 22, DIM)

    # the order
    y2 = y1 + 506
    box(0, y2, W, 176, NAVY)
    text(36, y2 + 50, "지금", 26, "#c5cde6", True)
    text(116, y2 + 50, "세례반(고리 둘) → 촛농 파도 층계(오른쪽) → 고해실 드럼 → 핀볼 → 오르간 → 빛다리 → 향로 요람 → 제단", 25, "#c5cde6")
    text(36, y2 + 100, "새 안", 26, "#ffd66b", True)
    text(116, y2 + 100, "분수 안뜰(고리 셋) → 물 층계(좌우) → 예배당의 세 문 → 핀볼 → 오르간 → 빛다리 → 흔들리는 향로 → 제단", 25, "#ffffff", True)
    text(36, y2 + 148, "빠지는 것: 거대한 초와 촛농 파도 · 드럼 앞의 좁은 방과 무릎 방석 · 양 끝 향로가 가운데를 치는 충격", 23, "#f2c3b8")
    high = y2 + 176

    heads = "".join(f'<marker id="{n}" viewBox="0 0 10 10" refX="7" refY="5" markerWidth="4.2" markerHeight="4.2" orient="auto-start-reverse"><path d="M0 0 L10 5 L0 10 z" fill="{c}"/></marker>' for n, c in (("red", RED), ("green", GREEN), ("navy", NAVY)))
    with open(target, "w", encoding="utf-8", newline="\n") as f:
        f.write(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {high}" width="{W}" height="{high}" font-family="{FONT}"><defs>{heads}</defs><rect width="{W}" height="{high}" fill="#fbf8f2"/>\n' + "\n".join(out) + "\n</svg>\n")


if __name__ == "__main__":
    main(sys.argv[1])
