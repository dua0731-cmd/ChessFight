"""Drawing kit for the per-beat easy-way sheets (R1050): a sheet of cards, each with a "now" and an "easy" sketch
and a column of text. The section scripts (relief_beats_*.py) import it from this folder.

Every sketch is schematic: rough numbers read from the builders and section docs, not measured in Unity.
"""
import html, math

FONT = "WenQuanYi Zen Hei, Malgun Gothic, sans-serif"
DARK, GREY, LIGHT = "#2b2622", "#7a7065", "#b9ae9d"
RED, GREEN, ORANGE, GOLD = "#c0392b", "#2f9150", "#e07b16", "#b8860b"
STONE, WOOD, TAN, CLOTH = "#d9cfbd", "#b98a57", "#e4d6b8", "#f3eee2"
WATER, CHOC, CREAM, SILVER = "#a9cfe8", "#6b3e26", "#fff3d6", "#9aa5b1"
PAPER, CARD = "#f7f2e8", "#fffdf8"

MARK = {"red": RED, "green": GREEN, "orange": ORANGE, "gold": GOLD, "grey": GREY, "dark": DARK}


def esc(s):
    return html.escape(str(s), quote=True)


def text_width(s, size):
    """A rough width in px: hangul and other wide glyphs a full em, the rest about half."""
    w = 0.0
    for ch in s:
        w += size * (1.0 if ord(ch) > 0x2e80 else 0.56)
    return w


class Sheet:
    def __init__(self, w, h):
        self.w, self.h, self.parts = w, h, []

    def add(self, s):
        self.parts.append(s)

    def rect(self, x, y, w, h, fill, stroke="none", sw=1, rx=0, opacity=1, dash=None):
        d = f' stroke-dasharray="{dash}"' if dash else ""
        self.add(f'<rect x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="{h:.1f}" rx="{rx}" fill="{fill}" '
                 f'stroke="{stroke}" stroke-width="{sw}" opacity="{opacity}"{d}/>')

    def text(self, x, y, s, size=14, color=DARK, anchor="start", weight="normal", italic=False):
        st = ' font-style="italic"' if italic else ""
        self.add(f'<text x="{x:.1f}" y="{y:.1f}" font-family="{FONT}" font-size="{size}" fill="{color}" '
                 f'text-anchor="{anchor}" font-weight="{weight}"{st}>{esc(s)}</text>')

    def rich(self, x, y, runs, size=14, anchor="start"):
        """runs: [(text, colour, weight)]"""
        spans = "".join(f'<tspan fill="{c}" font-weight="{w}">{esc(t)}</tspan>' for t, c, w in runs)
        self.add(f'<text x="{x:.1f}" y="{y:.1f}" font-family="{FONT}" font-size="{size}" text-anchor="{anchor}">{spans}</text>')

    def line(self, pts, color=DARK, sw=2, dash=None, arrow=None, opacity=1, curve=False):
        if curve and len(pts) == 3:
            (x0, y0), (cx, cy), (x1, y1) = pts
            d = f"M{x0:.1f},{y0:.1f} Q{cx:.1f},{cy:.1f} {x1:.1f},{y1:.1f}"
        else:
            d = "M" + " L".join(f"{x:.1f},{y:.1f}" for x, y in pts)
        da = f' stroke-dasharray="{dash}"' if dash else ""
        mk = f' marker-end="url(#ah-{arrow})"' if arrow else ""
        self.add(f'<path d="{d}" fill="none" stroke="{color}" stroke-width="{sw}" stroke-linecap="round" '
                 f'stroke-linejoin="round" opacity="{opacity}"{da}{mk}/>')

    def poly(self, pts, fill, stroke="none", sw=1, opacity=1, dash=None):
        d = f' stroke-dasharray="{dash}"' if dash else ""
        p = " ".join(f"{x:.1f},{y:.1f}" for x, y in pts)
        self.add(f'<polygon points="{p}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" opacity="{opacity}"{d}/>')

    def circle(self, x, y, r, fill, stroke="none", sw=1, opacity=1, dash=None):
        d = f' stroke-dasharray="{dash}"' if dash else ""
        self.add(f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{r:.1f}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" '
                 f'opacity="{opacity}"{d}/>')

    def ellipse(self, x, y, rx, ry, fill, stroke="none", sw=1, opacity=1):
        self.add(f'<ellipse cx="{x:.1f}" cy="{y:.1f}" rx="{rx:.1f}" ry="{ry:.1f}" fill="{fill}" stroke="{stroke}" '
                 f'stroke-width="{sw}" opacity="{opacity}"/>')

    def tag(self, x, y, s, color, size=13):
        w = text_width(s, size) + 14
        self.rect(x, y, w, size + 9, color, rx=4)
        self.text(x + 7, y + size + 3, s, size, "#ffffff", weight="bold")
        return w

    def save(self, path):
        marks = "".join(
            f'<marker id="ah-{k}" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="5" markerHeight="5" orient="auto-start-reverse">'
            f'<path d="M0,0 L10,5 L0,10 z" fill="{c}"/></marker>' for k, c in MARK.items())
        with open(path, "w", encoding="utf-8") as f:
            f.write(f'<svg xmlns="http://www.w3.org/2000/svg" width="{self.w}" height="{self.h}" '
                    f'viewBox="0 0 {self.w} {self.h}"><defs>{marks}</defs>'
                    f'<rect width="{self.w}" height="{self.h}" fill="{PAPER}"/>' + "\n".join(self.parts) + "</svg>\n")


class Panel:
    """A sketch box: world (u right, v up, metres) to sheet px, one scale both ways, sat on the box's bottom."""

    def __init__(self, sh, x, y, w, h, u0, u1, v0, v1, pad=12, bottom=14):
        self.sh, self.x, self.y, self.w, self.h = sh, x, y, w, h
        self.sc = min((w - 2 * pad) / (u1 - u0), (h - pad - bottom) / (v1 - v0))
        self.ox = x + (w - self.sc * (u1 - u0)) / 2 - self.sc * u0
        self.oy = y + h - bottom + self.sc * v0

    def P(self, u, v):
        return (self.ox + self.sc * u, self.oy - self.sc * v)

    def rect(self, u0, v0, u1, v1, fill, stroke="none", sw=1, opacity=1, dash=None, rx=0):
        x0, y0 = self.P(min(u0, u1), max(v0, v1))
        x1, y1 = self.P(max(u0, u1), min(v0, v1))
        self.sh.rect(x0, y0, x1 - x0, y1 - y0, fill, stroke, sw, rx, opacity, dash)

    def poly(self, pts, fill, stroke="none", sw=1, opacity=1, dash=None):
        self.sh.poly([self.P(u, v) for u, v in pts], fill, stroke, sw, opacity, dash)

    def line(self, pts, color=DARK, sw=2, dash=None, arrow=None, opacity=1, curve=False):
        self.sh.line([self.P(u, v) for u, v in pts], color, sw, dash, arrow, opacity, curve)

    def arc(self, a, b, lift, color, sw=2, dash=None, arrow=None):
        """A throw or a hop from a to b peaking `lift` metres over the higher end."""
        (u0, v0), (u1, v1) = a, b
        c = ((u0 + u1) / 2, max(v0, v1) + 2 * lift)
        self.line([a, c, b], color, sw, dash, arrow, curve=True)

    def text(self, u, v, s, size=11, color=DARK, anchor="middle", weight="normal", dx=0, dy=0):
        x, y = self.P(u, v)
        self.sh.text(x + dx, y + dy, s, size, color, anchor, weight)

    def circle(self, u, v, r, fill, stroke="none", sw=1, opacity=1, dash=None):
        x, y = self.P(u, v)
        self.sh.circle(x, y, r * self.sc, fill, stroke, sw, opacity, dash)

    def ellipse(self, u, v, ru, rv, fill, stroke="none", sw=1, opacity=1):
        x, y = self.P(u, v)
        self.sh.ellipse(x, y, ru * self.sc, rv * self.sc, fill, stroke, sw, opacity)

    def pawn(self, u, v, color="#ffffff", size=15, stroke=DARK, hang=False):
        """A pawn standing with its feet at (u, v) - or, hang=True, hanging by its hands from (u, v). Fixed px size."""
        x, y = self.P(u, v)
        if hang:
            self.sh.line([(x - 3, y), (x - 3, y + 5)], stroke, 1.4)
            self.sh.line([(x + 3, y), (x + 3, y + 5)], stroke, 1.4)
            y = y + 5 + size
        s = size
        self.sh.poly([(x - s * .38, y), (x + s * .38, y), (x + s * .2, y - s * .45), (x - s * .2, y - s * .45)], color, stroke, 1.2)
        self.sh.circle(x, y - s * .66, s * .24, color, stroke, 1.2)

    def figure(self, u, v, height, color="#c9b8a6", hat=None, label=None, label_color=GREY):
        """A person of the place (waiter, magician, footman ...) standing at (u, v), `height` metres tall."""
        h = height
        self.rect(u - h * .12, v, u + h * .12, v + h * .78, color, DARK, .8)
        self.circle(u, v + h * .88, h * .1, color, DARK, .8)
        if hat == "top":
            self.rect(u - h * .09, v + h * .96, u + h * .09, v + h * 1.12, DARK)
        if label:
            self.text(u, v + h * 1.15, label, 10, label_color, dy=-4)

    def bell(self, u, v, size=9):
        x, y = self.P(u, v)
        s = size
        self.sh.poly([(x - s * .5, y), (x + s * .5, y), (x + s * .32, y - s * .8), (x, y - s), (x - s * .32, y - s * .8)], GOLD, DARK, .8)
        self.sh.circle(x, y + 1.6, 1.6, DARK)

    def lamp(self, u, v, color=GREEN, r=4.5):
        x, y = self.P(u, v)
        self.sh.circle(x, y, r + 3, color, opacity=.25)
        self.sh.circle(x, y, r, color, DARK, .8)

    def sparkle(self, u, v, color=GOLD, r=6):
        x, y = self.P(u, v)
        self.sh.poly([(x, y - r), (x + r * .25, y - r * .25), (x + r, y), (x + r * .25, y + r * .25), (x, y + r),
                      (x - r * .25, y + r * .25), (x - r, y), (x - r * .25, y - r * .25)], color)


# ---------------------------------------------------------------------------------------------------- sheet parts

W = 1300
PANEL_W, PANEL_H = 608, 252          # one sketch box (two side by side)
TEXT_COL_W = 600                     # one of the two text columns under them
_clip = [0]


def note(p, u, v, s, color, tu, tv, size=11.5, anchor="middle"):
    """A label at (u, v) with a thin leader to (tu, tv)."""
    p.line([(u, v - 4 / p.sc), (tu, tv)], color, .9, opacity=.8)
    p.text(u, v, s, size, color, anchor)


def card(sh, y, num, title, sub, now, easy, lines, size=14.2, line_h=20.5):
    """One beat: title, the two sketches side by side (now / easy: functions taking a Panel maker and the box) and,
    under them, the text in two columns - the lines before the first "코스 중이던 사람" label on the left, the rest on
    the right. lines: [(label, text, label colour)]; a "" label continues the line above."""
    split = next((i for i, l in enumerate(lines) if l[0].startswith("코스 중이던")), len(lines))
    cols = [lines[:split], lines[split:]]
    rows = max(len(c) for c in cols)
    x0, w = 20, sh.w - 40
    h = 44 + PANEL_H + 18 + rows * line_h + 10
    sh.rect(x0, y, w, h, CARD, "#d9cdb6", 1.2, rx=10)
    sh.text(x0 + 18, y + 31, f"{num} {title}", 21, DARK, weight="bold")
    if sub:
        sh.text(x0 + 18 + text_width(f"{num} {title}", 21) + 14, y + 31, sub, 14.5, GREY)
    py = y + 44
    for i, (fn, label, col, bg) in enumerate([(now, "지금", RED, "#f6efe3"), (easy, "쉬운 판", GREEN, "#eef6ec")]):
        px = x0 + 16 + i * (PANEL_W + 16)
        sh.rect(px, py, PANEL_W, PANEL_H, bg, "#e2d7c3", 1, rx=6)
        _clip[0] += 1
        cid = f"clip{_clip[0]}"
        sh.add(f'<clipPath id="{cid}"><rect x="{px}" y="{py}" width="{PANEL_W}" height="{PANEL_H}" rx="6"/></clipPath>'
               f'<g clip-path="url(#{cid})">')
        fn(lambda u0, u1, v0, v1, pad=12, bottom=16, top=28, _px=px:
           Panel(sh, _px, py + top, PANEL_W, PANEL_H - top, u0, u1, v0, v1, pad, bottom), (px, py, PANEL_W, PANEL_H))
        sh.add('</g>')
        sh.tag(px + 8, py + 7, label, col, 12.5)
    for c, col_lines in enumerate(cols):
        tx, ty = x0 + 18 + c * (TEXT_COL_W + 24), py + PANEL_H + 30
        for label, text, lc in col_lines:
            runs = ([(label + "  ", lc, "bold")] if label else []) + [(text, DARK, "normal")]
            width = text_width((label + "  " if label else "") + text, size)
            if width > TEXT_COL_W:
                print(f"warning: line too wide ({width:.0f} > {TEXT_COL_W}): {num} {label} {text}")
            sh.rich(tx, ty, runs, size)
            ty += line_h
    return y + h


def legend(sh, x, y):
    items = [(RED, "지금 어려운 것"), (GREEN, "쉬운 판에서 가는 길"), (ORANGE, "코스 중이던 사람이 넘어가는 길"),
             (GOLD, "쉬운 판에서 새로 나오는 것 · 돕는 사람")]
    for c, s in items:
        sh.line([(x, y - 5), (x + 26, y - 5)], c, 3.2, arrow=None)
        sh.text(x + 33, y, s, 13.5, DARK)
        x += 33 + text_width(s, 13.5) + 26
