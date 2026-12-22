# Draws one sheet of structure options for a Pawn Rush obstacle section, for the user to choose from: for each option
# the plan with the one way through it (coloured by height, the beats' places numbered, the easy way dashed), an
# elevation, the height along the way and a few notes. No obstacles: this is the step before them. The figures are a
# sketch's; the real numbers come later, in the place's own layout script.
#
#   python structure_sheet.py <options.json> <out.svg> [--png]
#
# --png also writes <out>.png through a headless Edge or Chrome, so the picture can be looked at and sent.
# It prints what it measured for each option: the way's length, the highest climb in one go (the rook's limit is 6.7 m,
# 65 % of it 4.4 m), every leg of the easy way steeper than 13 degrees, and every place the way passes again within 3 m
# in the plan - over itself (floors stacked less than 9 m apart can be dropped between: say what stops that) or beside
# itself on one level (say what keeps a pawn from stepping across).
#
# Section frame: x east, y up, z north (the way in), metres. The JSON's fields are described in the skill's
# references/visuals.md; example_options.json next to this file is a whole sheet.
import io, json, math, os, subprocess, sys

INK, PAPER, GREY, DARK, WALL = "#2b2622", "#fbf6ea", "#6b6258", "#3a3531", "#8a5a36"
GREEN, RED = "#2f8a4e", "#c8472f"
PALETTE = {"floor": "#ece5d6", "stone": "#d9d2c2", "wood": "#b98a5c", "cream": "#f3e6c8", "tan": "#d8c39a", "copper": "#c9772e",
           "iron": "#4a4744", "water": "#a9d3e6", "ember": "#f0a13c", "grass": "#b7c99a", "gold": "#d9b24a", "violet": "#b79ad8",
           "slate": "#9fb0bd", "brick": "#b9a48c", "dark": "#4a3327", "white": "#ffffff", "green": "#d6e8d4", "red": "#e6b3a8",
           "none": "none"}
BAND_COLOURS = ["#9c1f17", "#e0701a", "#1f5a96", "#6a3fa0"]      # the way's colour, low to high
WALK, EASY_SLOPE, ROOK_CLIMB, FALL_RULE = 19.5, 13.0, 6.7, 9.0
out = []


def w(s):
    out.append(s)


def esc(s):
    return str(s).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def text(x, y, s, size=12, anchor="start", weight="normal", fill=INK):
    w('<text x="%.1f" y="%.1f" font-size="%d" text-anchor="%s" font-weight="%s" fill="%s">%s</text>' % (x, y, size, anchor, weight, fill, esc(s)))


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


def pawn(x, y, s):
    # a pawn standing with its feet at (x, y); s = pixels per metre, the pawn is 1.75 m tall
    h = max(1.75 * s, 7.0)
    poly([(x, y - h * 0.72), (x - h * 0.3, y), (x + h * 0.3, y)], "#ffffff", INK, 0.8)
    dot(x, y - h * 0.8, h * 0.22, "#ffffff", INK, 0.8)


def width_of(s, size):
    return sum((0.3 if c == " " else (0.58 if ord(c) < 0x2000 else 0.97)) * size for c in s)


def wrap(s, size, limit):
    lines, cur = [], ""
    for word in str(s).split(" "):
        trial = word if not cur else cur + " " + word
        if not cur or width_of(trial, size) <= limit:
            cur = trial
        else:
            lines.append(cur)
            cur = word
        while width_of(cur, size) > limit and len(cur) > 1:
            cut = len(cur)
            while cut > 1 and width_of(cur[:cut], size) > limit:
                cut -= 1
            lines.append(cur[:cut])
            cur = cur[cut:]
    if cur:
        lines.append(cur)
    return lines


UNKNOWN = set()


def colour(name, default="stone"):
    name = name or default
    if name.startswith("#"):
        return name
    if name not in PALETTE:
        UNKNOWN.add(name)
        return PALETTE[default]
    return PALETTE[name]


def extent(shape):
    if "rect" in shape:
        x0, x1, z0, z1 = shape["rect"]
        return min(x0, x1), max(x0, x1), min(z0, z1), max(z0, z1)
    if "circle" in shape:
        x, z, r = shape["circle"]
        return x - r, x + r, z - r, z + r
    pts = shape["poly"]
    return min(p[0] for p in pts), max(p[0] for p in pts), min(p[1] for p in pts), max(p[1] for p in pts)


def length(way):
    total, marks = 0.0, [0.0]
    for a, b in zip(way, way[1:]):
        total += math.sqrt(sum((b[i] - a[i]) ** 2 for i in range(3)))
        marks.append(total)
    return total, marks


def slope(a, b):
    return math.degrees(math.atan2(abs(b[1] - a[1]), max(math.hypot(b[0] - a[0], b[2] - a[2]), 1e-6)))


def passes_again(way, step=1.0, near=3.0, apart=14.0, spread=9.0):
    # Where the way comes back within `near` metres of itself in the plan (crossing, stacked along one line or running
    # beside itself): the way is sampled every `step` metres, and samples less than `apart` metres apart along the way
    # are neighbours and do not count. Returns two lists of stretches - where it passes over itself, and where it comes
    # back on the same level - each (x, z, the lower height, the higher height, the stretch's length) at its tightest.
    pts, run = [], 0.0
    for a, b in zip(way, way[1:]):
        d = math.sqrt(sum((b[i] - a[i]) ** 2 for i in range(3)))
        n = max(1, int(d / step))
        for k in range(n):
            t = k / float(n)
            pts.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t, run + d * t))
        run += d
    pts.append((way[-1][0], way[-1][1], way[-1][2], run))
    over, beside = {}, {}                 # a 2 m grid cell of the plan -> the tightest place found in it
    for i, p in enumerate(pts):
        for q in pts[i + 1:]:
            if q[3] - p[3] >= apart and math.hypot(p[0] - q[0], p[2] - q[2]) <= near:
                gap, x, z = abs(p[1] - q[1]), (p[0] + q[0]) / 2.0, (p[2] + q[2]) / 2.0
                cells = beside if gap < 1.0 else over
                cell = (round(x / 2.0), round(z / 2.0))
                if cell not in cells or gap < cells[cell][0]:
                    cells[cell] = (gap, x, z, min(p[1], q[1]), max(p[1], q[1]))
    return groups(over, spread), groups(beside, spread)


def groups(cells, spread):
    # Places within `spread` metres of one another are one stretch: (its tightest place x, z, lower, higher, its length).
    left, out = list(cells.values()), []
    while left:
        grown, edge = [left.pop()], True
        while edge:
            edge = [r for r in left if any(math.hypot(r[1] - g[1], r[2] - g[2]) <= spread for g in grown)]
            left = [r for r in left if r not in edge]
            grown += edge
        tight = min(grown)
        span = max(math.hypot(a[1] - b[1], a[2] - b[2]) for a in grown for b in grown)
        out.append((tight[1], tight[2], tight[3], tight[4], span))
    return sorted(out, key=lambda g: (g[1], g[0]))


def measure(option):
    way, easy = option["way"], option.get("easy") or []
    total, _ = length(way)
    climb = best = 0.0
    for a, b in zip(way, way[1:]):
        if b[1] > a[1] and slope(a, b) > WALK:
            climb += b[1] - a[1]
            best = max(best, climb)
        else:
            climb = 0.0
    steep = [(slope(a, b), a, b) for a, b in zip(easy, easy[1:]) if slope(a, b) > EASY_SLOPE + 0.05]
    return {"way": total, "easy": length(easy)[0] if easy else 0.0, "top": max(p[1] for p in way), "exit": way[-1][1],
            "climb": best, "easy_steep": steep, "easy_slope": max([slope(a, b) for a, b in zip(easy, easy[1:])] or [0.0]),
            "again": passes_again(way)}


# ---------------------------------------------------------------- read
if len(sys.argv) < 3:
    sys.exit("usage: python structure_sheet.py <options.json> <out.svg> [--png]")
data = json.load(io.open(sys.argv[1], encoding="utf-8"))
options = data["options"]
for o in options:
    o["_room"] = extent(o["room"])
    o["_m"] = measure(o)
X_MIN, X_MAX = min(o["_room"][0] for o in options), max(o["_room"][1] for o in options)
Z_MIN, Z_MAX = min(o["_room"][2] for o in options), max(o["_room"][3] for o in options)
Y_MAX = max(max([p[1] for p in o["way"]] + [p[1] for p in (o.get("easy") or [])]) for o in options)
ROOF = max(max(o["room"].get("ceiling", 0.0), o["_m"]["top"] + 5.0) for o in options)
S = min(4.6, 470.0 / (X_MAX - X_MIN), 640.0 / (Z_MAX - Z_MIN))          # pixels per metre, every option alike
COL_W = max((X_MAX - X_MIN) * S, 380.0)
PITCH = COL_W + 55.0
W = int(max(40 + PITCH * len(options) - 15, 80 + width_of(data.get("title", ""), 21), 780))      # room for the head and the legend
bands = data.get("bands")
if not bands:
    step = max(Y_MAX, 3.0) / 3.0
    bands = [[round(step, 1), "낮은 곳"], [round(step * 2, 1), "가운데"], [None, "높은 곳"]]


def tone(y):
    for k, (limit, _) in enumerate(bands):
        if limit is None or y < limit:
            return BAND_COLOURS[min(k, 3)]
    return BAND_COLOURS[min(len(bands) - 1, 3)]


# ---------------------------------------------------------------- the head and the legend
text(40, 38, data.get("title", "구조안"), 21, "start", "bold")
y = 60.0
for row in wrap(data.get("subtitle", "장애물은 아직 없다 — 방의 배치와 그 안을 지나는 한 줄 길만. 수치는 대강이다(아무도 달려 보지 않았다). 안마다 같은 축척, 북쪽이 위."), 12, W - 80):
    text(40, y, row, 12)
    y += 17
y += 6
lx, low = 40.0, min([0.0] + [p[1] for o in options for p in o["way"]])      # a way that goes below the entry says so


def room_for(width):
    # the legend goes on to a new row when the next entry would run past the sheet's right edge
    global lx, y
    if lx > 40.0 and lx + width > W - 20:
        lx, y = 40.0, y + 22


for k, (limit, name) in enumerate(bands):
    label = "본 코스 · %s(%s)" % (name, ("%g ~ %g m" % (low, limit)) if limit is not None else ("%g m ~" % low))
    room_for(40 + width_of(label, 11))
    seg(lx, y, lx + 34, y, BAND_COLOURS[min(k, 3)], 4.2)
    text(lx + 40, y + 4, label, 11)
    lx += 52 + width_of(label, 11)
    low = limit if limit is not None else low
if any(o.get("easy") for o in options):           # a sheet without an easy way (the new maps, user 12-09) leaves it out
    room_for(40 + width_of("쉬운 길(낙오자 구제)", 11))
    seg(lx, y, lx + 34, y, GREEN, 3.2, 'stroke-dasharray="8 5"')
    text(lx + 40, y + 4, "쉬운 길(낙오자 구제)", 11)
    lx += 52 + width_of("쉬운 길(낙오자 구제)", 11)
room_for(22 + width_of("비트가 벌어질 자리", 11))
dot(lx + 8, y, 8, "#ffffff", BAND_COLOURS[0], 2.0)
text(lx + 8, y + 4, "1", 10, "middle", "bold")
text(lx + 22, y + 4, "비트가 벌어질 자리", 11)
lx += 34 + width_of("비트가 벌어질 자리", 11)
if lx + 10 * S + 50 > W:
    lx, y = 40.0, y + 22
seg(lx, y + 4, lx + 10 * S, y + 4, INK, 2.0)
seg(lx, y, lx, y + 8, INK, 1.5)
seg(lx + 10 * S, y, lx + 10 * S, y + 8, INK, 1.5)
text(lx + 10 * S + 6, y + 8, "10 m", 11)

TITLE_Y = y + 36
sub_rows = max(len(wrap(o.get("skeleton", ""), 11, COL_W)) for o in options)
PLAN_Y = TITLE_Y + 18 + sub_rows * 15 + 22            # the top of the plans (z = Z_MAX)
PLAN_H = (Z_MAX - Z_MIN) * S
CUT_Y = PLAN_Y + PLAN_H + 58 + ROOF * S               # the cuts' ground line
PROF_H = 86.0
PROF_Y = CUT_Y + 62 + PROF_H                          # the profiles' zero line
NOTE_Y = PROF_Y + 44
LEN_MAX = math.ceil(max(max(o["_m"]["way"], o["_m"]["easy"]) for o in options) / 50.0) * 50.0
bottom = NOTE_Y

for k, o in enumerate(options):
    X0 = 40.0 + PITCH * k
    way, easy, beats = o["way"], o.get("easy") or [], o.get("beats") or []
    m = o["_m"]

    def px(x, X0=X0):
        return X0 + (x - X_MIN) * S

    def pz(z):
        return PLAN_Y + (Z_MAX - z) * S

    name = o.get("name", "안 %d" % (k + 1))
    if o.get("recommended") and "권장" not in name:
        name += " (권장)"
    text(X0, TITLE_Y, name, 16, "start", "bold", RED if o.get("recommended") else INK)
    for n, row in enumerate(wrap(o.get("skeleton", ""), 11, COL_W)):
        text(X0, TITLE_Y + 18 + n * 15, row, 11, "start", "normal", "#4a433c")

    # ---- the plan
    room = o["room"]
    if "rect" in room:
        x0, x1, z0, z1 = o["_room"]
        box(px(x0), pz(z1), (x1 - x0) * S, (z1 - z0) * S, colour(room.get("fill"), "floor"), WALL, 3.0)
    elif "circle" in room:
        dot(px(room["circle"][0]), pz(room["circle"][1]), room["circle"][2] * S, colour(room.get("fill"), "floor"), WALL, 3.0)
    else:
        poly([(px(p[0]), pz(p[1])) for p in room["poly"]], colour(room.get("fill"), "floor"), WALL, 3.0)
    for t in o.get("things") or []:
        dashed = t.get("dashed")
        fill = "none" if dashed else colour(t.get("fill"))
        stroke, wd = (colour(t.get("fill"), "copper") if dashed else DARK), (1.4 if dashed else 1.0)
        extra = 'stroke-dasharray="6 4"' if dashed else ('opacity="%.2f"' % t["opacity"] if "opacity" in t else "")
        tx0, tx1, tz0, tz1 = extent(t)
        if "rect" in t:
            box(px(tx0), pz(tz1), (tx1 - tx0) * S, (tz1 - tz0) * S, fill, stroke, wd, extra + (' rx="%d"' % int(t["round"] * S) if "round" in t else ""))
        elif "circle" in t:
            dot(px(t["circle"][0]), pz(t["circle"][1]), t["circle"][2] * S, fill, stroke, wd, extra)
        else:
            poly([(px(p[0]), pz(p[1])) for p in t["poly"]], fill, stroke, wd, extra)
        if t.get("label"):
            at = t.get("label_at") or [(tx0 + tx1) / 2.0, (tz0 + tz1) / 2.0]
            text(px(at[0]), pz(at[1]) + 3.5, t["label"], t.get("size", 10), "middle", "bold" if t.get("bold") else "normal", t.get("ink", DARK))
    if easy:
        line([(px(p[0]), pz(p[2])) for p in easy], GREEN, 3.2, 'stroke-dasharray="8 5"')
    for a, b in zip(way, way[1:]):
        line([(px(a[0]), pz(a[2])), (px(b[0]), pz(b[2]))], tone((a[1] + b[1]) / 2.0), 4.2)
    for a, b in zip(way, way[1:]):
        if math.hypot(b[0] - a[0], b[2] - a[2]) * S >= 40.0:
            head(px(a[0]), pz(a[2]), px((a[0] + b[0]) / 2.0), pz((a[2] + b[2]) / 2.0), tone((a[1] + b[1]) / 2.0), 9.0)
    a, b = way[-2], way[-1]
    head(px(a[0]), pz(a[2]), px(b[0]), pz(b[2]), tone(b[1]), 11.0)
    for n, (i, _) in enumerate(beats):
        dot(px(way[i][0]), pz(way[i][2]), 8.5, "#ffffff", tone(way[i][1]), 2.0)
        text(px(way[i][0]), pz(way[i][2]) + 4, str(n + 1), 11, "middle", "bold", INK)
    ex, ez = px(way[0][0]), pz(way[0][2])
    poly([(ex, ez + 5), (ex - 7, ez + 17), (ex + 7, ez + 17)], DARK, DARK, 0.5)
    text(ex + 12, ez + 17, data.get("entry", "입구"), 10, "start", "normal", GREY)
    text(px(way[-1][0]) + 12, pz(way[-1][2]) - 7, data.get("exit", "출구"), 10, "start", "normal", GREY)

    # ---- the elevation: looking north the plan's x runs across, looking west its z does (north to the right)
    cut = o.get("cut") or {}
    if cut.get("look", "north") not in ("north", "west"):
        print("option %d: cut.look is %r - only \"north\" and \"west\" are known, drawn as north" % (k + 1, cut.get("look")))
    west = cut.get("look") == "west"
    u0, u1 = (Z_MIN, Z_MAX) if west else (X_MIN, X_MAX)
    k_u = min(S, COL_W / (u1 - u0))

    def su(p, X0=X0, west=west, u0=u0, k_u=k_u):
        return X0 + ((p[2] if west else p[0]) - u0) * k_u

    def sy(h):
        return CUT_Y - h * S

    r0, r1 = (o["_room"][2], o["_room"][3]) if west else (o["_room"][0], o["_room"][1])
    text(X0, sy(ROOF) - 10, cut.get("title", "남북으로 자른 모습 (서쪽을 보고)" if west else "동서로 자른 모습 (북쪽을 보고)"), 10, "start", "bold", INK)
    box(X0 + (r0 - u0) * k_u, CUT_Y, (r1 - r0) * k_u, 0.8 * S, "#cfc6b3", "none", 0)
    top = room.get("ceiling")
    for u in (r0, r1):
        seg(X0 + (u - u0) * k_u, CUT_Y, X0 + (u - u0) * k_u, sy(top if top else m["top"] + 3.0), WALL, 2.5)
    if top:
        seg(X0 + (r0 - u0) * k_u, sy(top), X0 + (r1 - u0) * k_u, sy(top), WALL, 2.5)
    solid = [t for t in (o.get("things") or []) if "y" in t and t.get("cut", True)]
    solid.sort(key=lambda t: (extent(t)[0] if west else -extent(t)[3]))            # the far ones first
    names = []
    for t in solid:
        e = extent(t)
        a, b = (e[2], e[3]) if west else (e[0], e[1])
        y0, y1 = t["y"]
        if t.get("dashed"):
            box(X0 + (a - u0) * k_u, sy(y1), (b - a) * k_u, (y1 - y0) * S, "none", colour(t.get("fill"), "copper"), 1.2, 'stroke-dasharray="5 4"')
        else:
            box(X0 + (a - u0) * k_u, sy(y1), (b - a) * k_u, (y1 - y0) * S, colour(t.get("fill")), DARK, 0.9, 'fill-opacity="0.72"')
        if t.get("cut_label") or t.get("label"):
            names.append((y1 - y0, X0 + ((a + b) / 2.0 - u0) * k_u, sy(y1) - 4, t.get("cut_label") or t["label"].split(" (")[0]))
    placed = []
    for _, cx, cy, s in sorted(names, reverse=True):           # the tall things' names first; a name that would sit on another is left out
        half = width_of(s, 9) / 2.0 + 3
        if all(abs(cx - qx) > half + qh or abs(cy - qy) > 11 for qx, qy, qh in placed):
            text(cx, cy, s, 9, "middle", "normal", GREY)
            placed.append((cx, cy, half))
    if easy:
        line([(su(p), sy(p[1])) for p in easy], GREEN, 1.8, 'stroke-dasharray="5 4"')
    for a, b in zip(way, way[1:]):
        line([(su(a), sy(a[1])), (su(b), sy(b[1]))], tone((a[1] + b[1]) / 2.0), 2.4)
    for n, (i, _) in enumerate(beats):
        dot(su(way[i]), sy(way[i][1]), 6.0, "#ffffff", tone(way[i][1]), 1.4)
        text(su(way[i]), sy(way[i][1]) + 3, str(n + 1), 8, "middle", "bold", INK)
    pawn(su(way[0]) + 10, CUT_Y, S)
    marks, last = [], -99.0
    for h in sorted(set([0.0] + [round(p[1], 1) for p in way] + ([top] if top else []))):
        if h - last >= 2.6:
            marks.append(h)
            last = h
    for h in marks:
        seg(X0 - 4, sy(h), X0, sy(h), GREY, 1.0)
        text(X0 - 6, sy(h) + 3.5, "%g" % h, 9, "end", "normal", GREY)

    # ---- the height along the way
    total, tm = length(way)
    kx, ky = (COL_W - 10) / LEN_MAX, min(5.0, (PROF_H - 8) / max(Y_MAX, 1.0))
    box(X0, PROF_Y - PROF_H, COL_W - 10, PROF_H, "#f4eedf", GREY, 0.8)
    for h in marks[1:]:
        if h <= Y_MAX:
            seg(X0, PROF_Y - h * ky, X0 + COL_W - 10, PROF_Y - h * ky, "#d8cfbc", 0.8, 'stroke-dasharray="3 3"')
    d = 0.0
    while d <= LEN_MAX + 0.1:
        text(X0 + d * kx, PROF_Y + 11, "%d m" % d, 9, "middle", "normal", GREY)
        d += 100.0
    if easy:
        _, em = length(easy)
        line([(X0 + mm * kx, PROF_Y - p[1] * ky) for mm, p in zip(em, easy)], GREEN, 2.0, 'stroke-dasharray="5 4"')
    for (ma, a), (mb, b) in zip(zip(tm, way), zip(tm[1:], way[1:])):
        line([(X0 + ma * kx, PROF_Y - a[1] * ky), (X0 + mb * kx, PROF_Y - b[1] * ky)], tone((a[1] + b[1]) / 2.0), 3.0)
    for n, (i, _) in enumerate(beats):
        dot(X0 + tm[i] * kx, PROF_Y - way[i][1] * ky, 7.0, "#ffffff", tone(way[i][1]), 1.6)
        text(X0 + tm[i] * kx, PROF_Y - way[i][1] * ky + 3.5, str(n + 1), 9, "middle", "bold", INK)
    head_line = "길을 따라 본 높이 — 본 코스 약 %d m" % (round(total / 5.0) * 5)
    if easy:
        head_line += " · 쉬운 길(초록) 약 %d m" % (round(m["easy"] / 5.0) * 5)
    text(X0, PROF_Y - PROF_H - 6, head_line, 10, "start", "bold", INK)

    # ---- the notes
    ny = NOTE_Y
    rows = list(o.get("notes") or [])
    if beats and not any(kind == "비트" for kind, _ in rows):
        rows.insert(1 if rows else 0, ["비트", " ".join("%s%s" % ("①②③④⑤⑥⑦⑧⑨⑩⑪⑫"[n] if n < 12 else str(n + 1) + ".", b[1]) for n, b in enumerate(beats))])
    for kind, s in rows:
        text(X0, ny, kind, 11, "start", "bold", {"좋은 점": GREEN, "걸리는 점": RED, "쉬운 길": GREEN}.get(kind, INK))
        for row in wrap(s, 11, COL_W - 66):
            text(X0 + 62, ny, row, 11, "start", "normal", DARK)
            ny += 16
        ny += 2
    bottom = max(bottom, ny)

fy = bottom + 18
for note in data.get("footnotes") or []:
    for row in wrap(note, 11, W - 80):
        text(40, fy, row, 11, "start", "normal", "#4a433c")
        fy += 16
    fy += 2
H = int(fy + 14)
svg = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 %d %d" width="%d" height="%d" font-family="Malgun Gothic, Apple SD Gothic Neo, sans-serif">' % (W, H, W, H),
       '<rect width="%d" height="%d" fill="%s"/>' % (W, H, PAPER)] + out + ["</svg>"]
target = os.path.abspath(sys.argv[2])
io.open(target, "w", encoding="utf-8", newline="\n").write("\n".join(svg) + "\n")

# ---------------------------------------------------------------- what was measured
for k, o in enumerate(options):
    m = o["_m"]
    note = ""
    if m["climb"] > ROOK_CLIMB:
        note = "  <-- over the rook's %.1f m: give it a place to stand or a ride" % ROOK_CLIMB
    elif m["climb"] > ROOK_CLIMB * 0.65 + 0.05:
        note = "  <-- over 65 %% of the rook's %.1f m: tight for a rook" % ROOK_CLIMB
    print("option %d: way %.0f m, top %.1f m, exit at %.1f m, highest climb in one go %.1f m%s" % (k + 1, m["way"], m["top"], m["exit"], m["climb"], note))
    if o.get("easy"):
        print("          easy way %.0f m, steepest %.1f deg" % (m["easy"], m["easy_slope"]))
        for deg, a, b in m["easy_steep"]:
            print("          easy way from (%g, %g, %g) to (%g, %g, %g): %.1f deg  <-- over %.0f deg: not a walk" % (a[0], a[1], a[2], b[0], b[1], b[2], deg, EASY_SLOPE))
    else:
        print("          no easy way drawn  <-- say where it goes")
    over, beside = m["again"]
    for x, z, lo, hi, span in over:
        print("          the way passes over itself near (%.0f, %.0f)%s: %.1f m above %.1f m%s" % (
            x, z, " for about %.0f m" % span if span >= 6.0 else "", hi, lo,
            "" if hi - lo >= FALL_RULE else "  <-- less than %.0f m apart: say what stops a drop to the lower floor" % FALL_RULE))
    for x, z, lo, hi, span in beside:
        print("          the way comes back beside itself near (%.0f, %.0f)%s at %.1f m  <-- say what keeps a pawn from stepping across" % (
            x, z, " for about %.0f m" % span if span >= 6.0 else "", lo))
if UNKNOWN:
    print("unknown colour names, drawn as the default: " + ", ".join(sorted(UNKNOWN)))
print("drawn %s (%d x %d)" % (target, W, H))

if "--png" in sys.argv[3:]:
    browsers = [r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", r"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
                r"C:\Program Files\Google\Chrome\Application\chrome.exe", "/usr/bin/chromium", "/usr/bin/google-chrome"]
    found = [b for b in browsers if os.path.exists(b)]
    if not found:
        sys.exit("no Edge or Chrome found for the PNG; the SVG is written")
    png = os.path.splitext(target)[0] + ".png"
    subprocess.run([found[0], "--headless", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=2",
                    "--window-size=%d,%d" % (W, H), "--screenshot=" + png, "file:///" + target.replace("\\", "/")],
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=120)
    print("drawn %s" % png if os.path.exists(png) else "the browser wrote no PNG")
