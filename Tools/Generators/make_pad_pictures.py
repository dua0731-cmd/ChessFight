# The controller of the settings' 컨트롤러 버튼 page (Assets/Scripts/Game/PadPage.cs), drawn from nothing but the numbers below (no outside
# picture): the walnut body in one picture, and every button, its lit look and the small button marks on one sheet, so that each button can
# be pressed by itself. The drawing is in units of 560 x 400, the same as PadPage's. It keeps the shape the user picked and is only a little
# solid (the user 2026-12-30: "이 형태는 유지를 시켜주도 약간만 3D로 해달라는 거야"): things have a side under them (DEEP), a soft shadow and light on
# their upper edges. A button's own side and shadow are the body's: pressed, the button goes down over them.
#   python3 Tools/Generators/make_pad_pictures.py Assets/Resources/PadPage
# Needs Chrome (it turns the SVG into pictures) and Pillow. Prints the sheet's places for PadPage.Sheet: paste them there when they change.
import os, re, subprocess, sys, tempfile, pathlib
from PIL import Image

OUT = sys.argv[1] if len(sys.argv) > 1 else 'Assets/Resources/PadPage'
ROOT = pathlib.Path(__file__).resolve().parents[2]
FONT = (ROOT / 'Assets/Resources/Fonts/Pretendard-SemiBold.ttf').as_uri()
CHROME = next((c for c in (os.environ.get('CHROME', ''), r'C:\Program Files\Google\Chrome\Application\chrome.exe',
                           r'C:\Program Files (x86)\Google\Chrome\Application\chrome.exe', '/usr/bin/google-chrome', '/usr/bin/chromium') if c and os.path.exists(c)), None)
K = 3.6            # pixels a unit: one to one on a 4K screen
MARK = 3.0         # the same for the marks (32 x 32 units)
GOLD = 'rgb(255,201,61)'
BODY = ('M280 97C312 97 330 96 350 91C380 83 420 82 447 98C480 118 498 162 513 214C527 264 541 318 529 350C518 379 482 384 457 361C433 339 413 308 387 294'
        'C366 283 338 281 280 281C222 281 194 283 173 294C147 308 127 339 103 361C78 384 42 379 31 350C19 318 33 264 47 214C62 162 80 118 113 98C140 82 180 83 210 91C230 96 248 97 280 97Z')
# (its outer end curls in under the body, the user 2026-12-30: "삐죽 튀어나온 곳 다듬어줘")
RB = 'M334 102C336 80 348 69 370 66L420 61C451 59 471 74 481 98C486 111 488 126 481 137L440 120Z'
RT = 'M384 78L389 42C391 29 399 22 412 21L436 19C456 18 467 28 471 47L480 96Z'
FACES = {'a': (410, 197, '#7ec26a', '#3f7d34'), 'b': (442, 165, '#e0705a', '#9c2f20'), 'x': (378, 165, '#6fa6dc', '#2f5f98'), 'y': (410, 133, '#ffd566', '#c98a12')}
CREAM, INK = '#fff3d6', '#2b180a'
# How far under each kind its side shows; the button's own picture stands LIFT over its place.
DEEP = {'body': 13, 'face': 4.5, 'cross': 4.5, 'small': 2.6}
LIFT = {'face': 1.5, 'cross': 1.5, 'small': .8, 'stick': 4}


def mirrored(d):
    out, n = [], 0
    for tok in re.findall(r'[A-Z]|-?\d+\.?\d*', d):
        if tok.isalpha():
            out.append(tok); n = 0
        else:
            v = float(tok); out.append('%g' % (560 - v if n % 2 == 0 else v)); n += 1
    return ' '.join(out)


LB, LT = mirrored(RB), mirrored(RT)


def upright(name, top, low, mid=''):
    return f'<linearGradient id="{name}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{top}"/>{mid}<stop offset="1" stop-color="{low}"/></linearGradient>'


def ball(name, top, low, at='cx=".38" cy=".3" r=".8"', mid=''):
    return f'<radialGradient id="{name}" {at}><stop offset="0" stop-color="{top}"/>{mid}<stop offset="1" stop-color="{low}"/></radialGradient>'


# The shadow under it lies on the game's own screen, which blends in linear light: these are the shares that look like .5 and .28 there.
DEFS = ('<defs>' + upright('wood', '#b06f3e', '#4d2b14', '<stop offset=".45" stop-color="#7d4a26"/>') + upright('ebony', '#5f3c23', '#26140a')
        + upright('gold', '#ffe08a', '#c98a1c') + ball('ivory', '#fff8e6', '#c7a56e', 'cx=".42" cy=".3" r=".85"', '<stop offset=".55" stop-color="#f0dcb2"/>')
        + upright('flank', '#a07a48', '#5f4322') + upright('flank_on', '#c98a1c', '#7d5208') + upright('dish', '#b9965f', '#e8d2a4') + upright('dish_on', '#f2bf4a', '#ffeeb4')
        + upright('pit', '#050201', '#2c180c') + upright('neck', '#1a0d06', '#3d2513') + upright('bowl', '#28140a', '#4d2c16')
        + '<linearGradient id="edge" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#3a1f0f"/><stop offset="1" stop-color="#150a04"/></linearGradient>'
        + '<linearGradient id="shine" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff" stop-opacity=".62"/><stop offset="1" stop-color="#fff" stop-opacity="0"/></linearGradient>'
        + ''.join(ball(k, v[2], v[3]) for k, v in FACES.items())
        + '<radialGradient id="shade"><stop offset="0" stop-opacity=".78"/><stop offset=".6" stop-opacity=".51"/><stop offset="1" stop-opacity="0"/></radialGradient>'
        + ''.join(f'<filter id="soft{n}" x="-60%" y="-60%" width="220%" height="220%"><feGaussianBlur stdDeviation="{n}"/></filter>' for n in (1, 2, 4, 7))
        + ''.join(f'<clipPath id="in_{k}"><path d="{d}"/></clipPath>' for k, d in (('body', BODY), ('lb', LB), ('rb', RB), ('lt', LT), ('rt', RT))) + '</defs>')


def swept(shape, deep, step=1.):
    """A shape drawn over and over down to `deep` under itself: its side."""
    n = max(1, round(deep / step))
    return ''.join(f'<g transform="translate(0 {deep * i / n:g})">{shape}</g>' for i in range(n, 0, -1))


def lit_edges(d, clip, light, dark, wide):
    """Light along the upper inner edges and shade along the lower ones, soft: the face is a little round."""
    return (f'<g clip-path="url(#in_{clip})"><path d="{d}" transform="translate(0 {-wide*.35:g})" fill="none" stroke="#120601" stroke-opacity="{dark}" stroke-width="{wide*1.5:g}" filter="url(#soft{4 if wide > 8 else 2})"/>'
            f'<path d="{d}" transform="translate(0 {wide*.45:g})" fill="none" stroke="#ffe2b0" stroke-opacity="{light}" stroke-width="{wide:g}" filter="url(#soft{4 if wide > 8 else 2})" style="mix-blend-mode:screen"/></g>')


def text(x, y, size, colour, words, more=''):
    return f'<text x="{x}" y="{y}" text-anchor="middle" font-size="{size}" font-weight="700" fill="{colour}" font-family="B" {more}>{words}</text>'


def ring(x, y, r, wide, colour, share=1):
    return f'<circle cx="{x}" cy="{y}" r="{r}" fill="none" stroke="{colour}" stroke-width="{wide}" stroke-opacity="{share}"/>'


def disc(x, y, r, fill, more=''):
    return f'<circle cx="{x}" cy="{y}" r="{r}" fill="{fill}" {more}/>'


GRAIN = [(112, '60,28,10,.35', 1.6), (126, '255,214,160,.13', 1.2), (142, '60,28,10,.3', 1.2), (158, '60,28,10,.4', 2), (176, '255,214,160,.10', 1.4), (192, '60,28,10,.34', 1.4),
         (214, '60,28,10,.4', 2), (232, '255,214,160,.10', 1.2), (250, '40,18,6,.4', 1.6), (272, '40,18,6,.42', 1.8), (296, '255,214,160,.07', 1.4), (318, '40,18,6,.45', 1.8),
         (342, '40,18,6,.45', 1.8), (362, '255,214,160,.06', 1.4)]


def cross_path(x=214, y=237, a=11.5, h=33):
    b = 2 * a - 8
    return f'M{x-a} {y-h+4}q0-4 4-4h{b}q4 0 4 4V{y-a}H{x+h-4}q4 0 4 4v{b}q0 4-4 4H{x+a}V{y+h-4}q0 4-4 4h-{b}q-4 0-4-4V{y+a}H{x-h+4}q-4 0-4-4v-{b}q0-4 4-4H{x-a}Z'


def body():
    s = '<ellipse cx="280" cy="376" rx="283" ry="28" fill="url(#shade)"/>'
    s += swept(f'<path d="{BODY}" fill="url(#edge)"/>', DEEP['body']) + f'<path d="{BODY}" fill="url(#wood)"/><g clip-path="url(#in_body)">'
    s += ''.join(f'<path d="M20 {y} C120 {y-26} 200 {y+20} 290 {y-4} S450 {y-30} 545 {y+8}" stroke="rgba({c})" stroke-width="{w}" fill="none"/>' for y, c, w in GRAIN) + '</g>'
    s += lit_edges(BODY, 'body', .36, .42, 20) + '<g clip-path="url(#in_body)">'
    s += ''.join(f'<path d="{BODY}" fill="none" stroke="{c}" stroke-opacity="{o}" stroke-width="{w}"/>' for c, o, w in (('#e8b75a', .95, 15), ('#5c351a', 1, 12), ('#ffe6bd', .5, 2.4))) + '</g>'
    # the pawn in the middle, on its own little base
    s += disc(280, 124, 19, 'url(#pit)', 'stroke="url(#gold)" stroke-width="2.2"')
    way = 'M280 111.5a5.6 5.6 0 0 1 3.4 10c1.6 5.4 3.6 8.5 6.4 11.2v2.7h-19.6v-2.7c2.8-2.7 4.8-5.8 6.4-11.2a5.6 5.6 0 0 1 3.4-10Z'
    s += swept(f'<path d="{way}" fill="#8d6a3c"/>', 1.6, .5) + f'<path d="{way}" fill="{CREAM}"/>'
    # what the buttons sit in: shallow bowls, light on the far lip
    for x, y, r, share in ((410, 165, 56, .55), (214, 237, 41, .8)):
        s += disc(x, y, r, 'url(#bowl)', f'fill-opacity="{share}"')
        s += f'<path d="M{x-r*.94} {y+r*.34}A{r} {r} 0 0 0 {x+r*.94} {y+r*.34}" fill="none" stroke="#ffd9a0" stroke-opacity=".34" stroke-width="1.6" filter="url(#soft1)"/>'
        s += f'<path d="M{x-r*.94} {y-r*.34}A{r} {r} 0 0 1 {x+r*.94} {y-r*.34}" fill="none" stroke="#0c0502" stroke-opacity=".55" stroke-width="3" filter="url(#soft1)"/>'
    for x, y in ((150, 165), (346, 237)):
        s += disc(x, y, 37, 'url(#pit)') + ring(x, y, 37, 2.2, 'url(#gold)')
        s += f'<path d="M{x-10} {y+LIFT["stick"]}h20v9a10 6 0 0 1-20 0Z" fill="url(#neck)"/>'
        s += disc(x, y + 6, 27, '#000', 'fill-opacity=".55" filter="url(#soft2)"')
    # every button's shadow and side
    for x, y in [v[:2] for v in FACES.values()]:
        y -= LIFT['face']
        s += disc(x + 1, y + DEEP['face'] + 4, 16.5, '#0a0401', 'fill-opacity=".6" filter="url(#soft2)"') + swept(disc(x, y, 17.2, 'url(#edge)'), DEEP['face'])
    for x in (246, 314):
        s += disc(x, 165 + 3.4, 12, '#0a0401', 'fill-opacity=".55" filter="url(#soft2)"') + swept(disc(x, 165 - LIFT['small'], 12, '#150a04'), DEEP['small'])
    way = cross_path(214, 237 - LIFT['cross'])
    s += f'<path d="{way}" transform="translate(1 {DEEP["cross"]+4})" fill="#0a0401" fill-opacity=".6" filter="url(#soft2)"/>' + swept(f'<path d="{way}" fill="url(#edge)" stroke="#150a04" stroke-width="1.6"/>', DEEP['cross'])
    return s


def shoulder(d, clip, letters, x, y, size, lit):
    look = 'fill="url(#gold)" stroke="#fff0c4" stroke-width="1.5"' if lit else 'fill="url(#ebony)" stroke="#e9c67a" stroke-opacity=".75" stroke-width="1.3"'
    s = swept(f'<path d="{d}" fill="{"#7d5208" if lit else "#120803"}"/>', 5) + f'<path d="{d}" {look}/>' + lit_edges(d, clip, .75 if lit else .42, .25 if lit else .4, 6)
    under = text(x, y + 1.2, size, '#fff0c4' if lit else '#120803', letters, 'fill-opacity=".7"')
    return s + under + text(x, y, size, INK if lit else '#f5e3bd', letters)


def stick(x, y, letter, lit):
    y -= LIFT['stick']
    on = '_on' if lit else ''
    s = swept(disc(x, y, 27, f'url(#flank{on})'), 6) + disc(x, y, 27, GOLD if lit else 'url(#ivory)') + ring(x, y, 26, 1.6, '#fffbe9', .75)
    # the thumb's hollow: dark under its far lip, light on the near one
    s += disc(x, y, 18.5, f'url(#dish{on})') + ring(x, y, 18.5, 1.4, '#a96f0a' if lit else '#8d6a3c')
    s += f'<path d="M{x-17.4} {y+5.4}A18.2 18.2 0 0 0 {x+17.4} {y+5.4}" fill="none" stroke="#fffbe9" stroke-opacity=".9" stroke-width="2" filter="url(#soft1)"/>'
    return s + text(x, y + 6.2, 17, INK if lit else '#4a2c14', letter)


def cross(lit, x=214, y=237, a=11.5, h=33):
    y -= LIFT['cross']
    way = cross_path(x, y)
    s = f'<clipPath id="in_cross"><path d="{way}"/></clipPath><path d="{way}" fill="url(#ebony)" stroke="url(#gold)" stroke-width="1.6"/>'
    for i, (dx, dy) in enumerate(((0, -1), (0, 1), (-1, 0), (1, 0))):
        if lit:
            q = ((x - a, y - h), (x - a, y + a), (x - h, y - a), (x + a, y - a))[i]
            w, t = ((2 * a, h - a), (h - a, 2 * a))[i // 2]
            s += f'<rect x="{q[0]}" y="{q[1]}" width="{w}" height="{t}" rx="3.5" fill="{GOLD}"/>'
    s += lit_edges(way, 'cross', .7 if lit else .5, .35, 4)
    for dx, dy in ((0, -1), (0, 1), (-1, 0), (1, 0)):
        cx, cy, q = x + dx * 22, y + dy * 22, 5.2
        tip, l, r = (cx + dx * q, cy + dy * q), (cx - dx * q * .6 + dy * q, cy - dy * q * .6 + dx * q), (cx - dx * q * .6 - dy * q, cy - dy * q * .6 - dx * q)
        for down, colour in ((1.2, '#fff0c4' if lit else '#0c0502'), (0, INK if lit else '#f1dfb8')):
            s += '<path d="M%g %gL%g %gL%g %gZ" transform="translate(0 %g)" fill="%s"/>' % (*tip, *l, *r, down, colour)
    return s


def face(k):
    x, y = FACES[k][:2]
    y -= LIFT['face']
    s = disc(x, y, 16.5, f'url(#{k})', 'stroke="#1d0e06" stroke-width="1.6"') + f'<path d="M{x-14.6} {y+5}A15.4 15.4 0 0 0 {x+14.6} {y+5}" fill="none" stroke="#fff" stroke-opacity=".3" stroke-width="1.6"/>'
    s += f'<ellipse cx="{x}" cy="{y-7.6}" rx="11" ry="6.4" fill="url(#shine)"/>'
    return s + text(x, y + 6, 16.5, '#fffaf0', k.upper(), 'stroke="#1d0e06" stroke-opacity=".5" stroke-width="2.4" paint-order="stroke"')


def small(k):
    x, y = 246 if k == 'view' else 314, 165 - LIFT['small']
    s = disc(x, y, 11.5, 'url(#ebony)', 'stroke="#e9c67a" stroke-opacity=".85" stroke-width="1.3"') + f'<path d="M{x-9.4} {y-3.4}A10 10 0 0 1 {x+9.4} {y-3.4}" fill="none" stroke="#ffe2b0" stroke-opacity=".5" stroke-width="1.2"/>'
    if k == 'view':
        return s + ''.join(f'<rect x="{x+d}" y="{y-5+e}" width="7" height="7" rx="1" fill="{f}" stroke="#f5e3bd" stroke-width="1.5"/>' for d, e, f in ((-5, 0, 'none'), (-1.5, 3.5, '#26140a')))
    return s + ''.join(f'<rect x="{x-5}" y="{y-4.8+q}" width="10" height="1.8" rx=".9" fill="#f5e3bd"/>' for q in (0, 3.9, 7.8))


def mark(k):
    if k in FACES:
        return (disc(16, 17.6, 13.6, '#160a04') + disc(16, 15.6, 13.6, FACES[k][3]) + disc(16, 14.9, 12.4, FACES[k][2], 'fill-opacity=".62"')
                + text(16, 21.4, 16.5, '#fffaf0', k.upper(), 'stroke="#1d0e06" stroke-opacity=".5" stroke-width="2.4" paint-order="stroke"'))
    if k in ('lt', 'rt', 'lb', 'rb'):
        d = {'lt': 'M4 27V13C4 6 9 3 16 3H28V27Z', 'rt': 'M28 27V13C28 6 23 3 16 3H4V27Z', 'lb': 'M2 23V15C2 10 6 8 11 8H30V23Z', 'rb': 'M30 23V15C30 10 26 8 21 8H2V23Z'}[k]
        return f'<path d="{d}" transform="translate(0 2)" fill="#8d6a3c"/><path d="{d}" fill="{CREAM}"/>' + text(16.4, 21 if k[1] == 't' else 20.3, 13 if k[1] == 't' else 12.5, INK, k.upper())
    if k in ('ls', 'rs'):
        return disc(16, 16, 14, '#1a0d06', 'stroke="#e9c67a" stroke-width="1.6"') + disc(16, 16, 9.6, CREAM) + text(16, 20.8, 13, INK, k[0].upper())
    if k in ('view', 'menu'):
        s = disc(16, 16, 13.5, '#26140a', 'stroke="#e9c67a" stroke-width="1.5"')
        if k == 'view':
            return s + ''.join(f'<rect x="{p}" y="{p}" width="9" height="9" rx="1.2" fill="{f}" stroke="{CREAM}" stroke-width="1.8"/>' for p, f in ((9.5, 'none'), (13.5, '#26140a')))
        return s + ''.join(f'<rect x="9.5" y="{y}" width="13" height="2.2" rx="1.1" fill="{CREAM}"/>' for y in (10.4, 15, 19.6))
    arms = {'up': (11, 2, 10, 9), 'down': (11, 21, 10, 9), 'left': (2, 11, 9, 10), 'right': (21, 11, 9, 10)}
    s = '<path d="M11 2h10v9h9v10h-9v9h-10v-9h-9v-10h9Z" fill="#26140a" stroke="#e9c67a" stroke-width="1.5" stroke-linejoin="round"/>'
    return s + ''.join(f'<rect x="{x+.8}" y="{y+.8}" width="{w-1.6}" height="{h-1.6}" rx="1" fill="{CREAM}"/>' for n, (x, y, w, h) in arms.items() if k in (n, 'cross'))


# name: (what, its box in units, pixels a unit). A lit look has its plain one's box. Glows are blended in linear light too.
# lb, rb, lt and rt sink behind the body, so their own side goes down with them.
PARTS = {}
for lit in (False, True):
    end = '_on' if lit else ''
    PARTS['lb' + end] = (shoulder(LB, 'lb', 'LB', 142, 80, 14, lit), (64, 58, 164, 84), K)
    PARTS['rb' + end] = (shoulder(RB, 'rb', 'RB', 418, 80, 14, lit), (332, 58, 164, 84), K)
    PARTS['lt' + end] = (shoulder(LT, 'lt', 'LT', 128, 49, 17, lit), (78, 16, 100, 84), K)
    PARTS['rt' + end] = (shoulder(RT, 'rt', 'RT', 432, 49, 17, lit), (382, 16, 100, 84), K)
    PARTS['ls' + end] = (stick(150, 165, 'L', lit), (120, 131, 60, 66), K)
    PARTS['rs' + end] = (stick(346, 237, 'R', lit), (316, 203, 60, 66), K)
    PARTS['cross' + end] = (cross(lit), (178, 200, 72, 72), K)
for k, v in FACES.items():
    PARTS[k] = (face(k), (v[0] - 19, v[1] - 20, 38, 38), K)
for k, x in (('view', 246), ('menu', 314)):
    PARTS[k] = (small(k), (x - 13, 151, 26, 26), K)
PARTS['glow_stick'] = (ring(46, 46, 37, 5, GOLD) + ring(46, 46, 43, 5, GOLD, .26), (0, 0, 92, 92), K)
PARTS['glow_face'] = (ring(27, 27, 19.5, 4, GOLD) + ring(27, 27, 24, 4, GOLD, .26), (0, 0, 54, 54), K)
PARTS['glow_small'] = (disc(15, 15, 12.5, GOLD, 'fill-opacity=".3"') + ring(15, 15, 12.5, 3.4, GOLD), (0, 0, 30, 30), K)
for k in ('lt', 'rt', 'lb', 'rb', 'ls', 'rs', 'a', 'b', 'x', 'y', 'up', 'down', 'left', 'right', 'cross', 'view', 'menu'):
    PARTS['mark_' + k] = (mark(k), (0, 0, 32, 32), MARK)


def picture(name, items, width, height):
    """items: (svg, box, scale, x, y)."""
    page = f'<!doctype html><meta charset="utf-8"><style>@font-face{{font-family:B;src:url({FONT})}}html,body{{margin:0;background:transparent}}svg{{position:absolute;overflow:hidden}}</style>'
    page += f'<svg width="0" height="0">{DEFS}</svg>'
    page += ''.join(f'<svg style="left:{x}px;top:{y}px" width="{round(b[2]*k)}" height="{round(b[3]*k)}" viewBox="{b[0]} {b[1]} {b[2]} {b[3]}">{s}</svg>' for s, b, k, x, y in items)
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as at:
        html, shot = pathlib.Path(at) / 'page.html', pathlib.Path(at) / 'shot.png'
        html.write_text(page, encoding='utf-8')
        subprocess.run([CHROME, '--headless=new', '--disable-gpu', '--hide-scrollbars', '--allow-file-access-from-files', '--default-background-color=00000000', f'--user-data-dir={at}/profile',
                        f'--window-size={width},{height}', '--force-device-scale-factor=1', '--virtual-time-budget=3000', f'--screenshot={shot}', html.as_uri()], check=True, capture_output=True, timeout=60)
        im = Image.open(shot).convert('RGBA')
        assert im.size == (width, height), im.size
        im.save(os.path.join(OUT, name + '.png'), optimize=True)


if not CHROME:
    sys.exit('Chrome was not found: set CHROME to its path.')
os.makedirs(OUT, exist_ok=True)
box = (-4, 78, 568, 330)
picture('Body', [(body(), box, K, 0, 0)], 4 * round(box[2] * K / 4), 4 * round(box[3] * K / 4))
WIDE, GAP = 2048, 6
x = y = GAP
tall, items, places = 0, [], {}
for name, (svg, b, k) in sorted(PARTS.items(), key=lambda p: -p[1][1][3] * p[1][2]):
    w, h = round(b[2] * k), round(b[3] * k)
    if x + w + GAP > WIDE:
        x, y, tall = GAP, y + tall + GAP, 0
    items.append((svg, b, k, x, y))
    places[name] = (x, y, w, h)
    x, tall = x + w + GAP, max(tall, h)
HIGH = (y + tall + GAP + 3) // 4 * 4
picture('Buttons', items, WIDE, HIGH)
print(f'const float SheetWide = {WIDE}f, SheetHigh = {HIGH}f;')
for name in PARTS:
    print('{ "%s", new Rect(%df, %df, %df, %df) },' % (name, *places[name]))
