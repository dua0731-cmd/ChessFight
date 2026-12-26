"""Cyrillic: what differs from the Latin letters."""
from draw import *
import latin
from latin import CAP, XH, ASC, DESC, S, H, s, h, O, SB, RB, G, put, arm, _marks, compose


def build():
    same = {'А': 'A', 'В': 'B', 'Е': 'E', 'К': 'K', 'М': 'M', 'Н': 'H', 'О': 'O', 'Р': 'P', 'С': 'C', 'Т': 'T', 'Х': 'X', 'І': 'I', 'Ј': 'J', 'Ѕ': 'S',
            'а': 'a', 'е': 'e', 'о': 'o', 'р': 'p', 'с': 'c', 'у': 'y', 'х': 'x', 'і': 'i', 'ј': 'j', 'ѕ': 's'}
    for c, l in same.items(): G[c] = G[l]
    for up in (True, False):
        # the small letters are the capitals' shapes at the x height, with their own weights
        C, v, t = (CAP, S, H) if up else (XH, s - 4, h - 6)
        k = 1 if up else .86
        L = (lambda c: c) if up else str.lower
        W = lambda w: round(w * k)
        sb = SB if up else SB - 8
        def P(c, w, p, a=None, b=None): put(L(c), w, p, sb if a is None else a, sb if b is None else b)
        bowl = lambda x0, y0, x1, y1, rx=.44, ry=.46: ring(x0, y0, x1, y1, v, t - 4, rx, ry, only='tr br')
        stem = lambda x: rect(x, 0, x + v, C)
        soft = lambda w, top, x=0: U(bowl(x, 0, x + w, top), rect(x, 0, x + v, C))
        tail = 128 if up else 110     # Ц Щ Д hang this far
        half = C * (.60 if up else .62)
        # Б б
        if up: P('Б', 560, U(soft(560, 452), arm(C - H, 0, 520)), None, RB)
        else:
            put('б', 540, U(ring(0, -O, 540, XH - 10, s, h, .47, .45), D(ring(0, -O, 700, ASC + 10, s, h - 8, .46, .40), rect(s, -40, 800, ASC - h + 18), rect(520, -40, 800, 900), rect(-10, -40, s + 10, 200))), RB, RB)
        if not up:
            w = 500
            put('в', w, U(ring(0, XH / 2 - 44, w - 26, XH, v, t - 14, .42, .46, only='tr br'), ring(0, 0, w, XH / 2 + 50, v, t - 14, .42, .46, only='tr br'), rect(0, 0, v, XH)), sb, RB)
            put('к', 510, U(rect(0, 0, v, XH), poly((v - 30, 196), (v - 30, 360), (290, XH), (494, XH), (302, 306), (516, 0), (316, 0), (202, 196))), sb, 6)
            put('м', 660, U(rect(0, 0, v - 6, XH), rect(660 - v + 6, 0, 660, XH), poly((0, XH), (190, XH), (330, 300), (470, XH), (660, XH), (660, XH - 130), (396, 60), (264, 60), (0, XH - 130))))
            put('н', 524, U(stem(0), stem(524 - v), arm(XH / 2 - t / 2 + 4, 0, 524, t - 10)), sb, sb)
            put('т', 476, U(rect(238 - v / 2, 0, 238 + v / 2, C), arm(C - t, 0, 476, t)), 14, 14)
        P('Г', W(450), U(stem(0), arm(C - t, 0, W(450), t)), None, 14)
        g = W(450); G[L('Ґ')] = None
        put(L('Ґ'), g, U(stem(0), arm(C - t, 0, g, t), rect(g - v * .8, C - t, g, C + 110 * k)), sb, 14)
        w = W(700); leg = v * .92
        P('Д', w, U(poly((W(150), t - 10), (W(96), t - 10), (W(196), C), (W(300), C)) if 0 else D(poly((W(70), t - 20), (W(150), C), (w - W(64), C), (w - W(64), t - 20)), poly((W(70) + v + 6, t - 21), (W(150) + v - 6, C - t), (w - W(64) - v, C - t), (w - W(64) - v, t - 21))),
                    rect(0, 0, w, t), rect(0, -tail, leg, t), rect(w - leg, -tail, w, t)), 14, 14)
        mid = arm(C / 2 - t / 2 + 4, 0, 1)
        w = W(930); c = w / 2
        zh = lambda m: [poly((c + m * (v / 2 - 30), C * .27), (c + m * (v / 2 - 30), C * .66), (c + m * (w / 2 - W(214)), C), (c + m * (w / 2 - 8), C), (c + m * W(236), C * .56), (c + m * (w / 2), 0), (c + m * (w / 2 - W(214)), 0), (c + m * W(126), C * .36))]
        P('Ж', w, U(rect(c - v / 2, 0, c + v / 2, C), *zh(1), *zh(-1)), 6, 6)
        w = W(530)
        P('З', w, latin.triple(w, -O, C + O, v, t - 5, 212 if up else 176, C - (214 if up else 178)), 22, RB)
        w = W(630); diag = poly((0, 0), (0, 0 + C * .27), (w - v, C), (w, C), (w, C * .73), (v, 0))
        P('И', w, U(rect(0, 0, v - 6, C), rect(w - v + 6, 0, w, C), diag))
        w = W(620); a = W(116)
        P('Л', w, U(rect(w - v, 0, w, C), arm(C - t, a, w, t), poly((0, 0), (a, C), (a + v, C), (v + 6, 0))), 10, None)
        P('П', W(620), U(stem(0), stem(W(620) - v), arm(C - t, 0, W(620), t)))
        if up:
            put('У', 624, poly((0, C), (204, C), (322, 330), (430, C), (624, C), (396, 0), (106, 0), (106, H - 6), (236, H - 6), (252, 190)), 8, 6)
        w = W(800)
        if up: P('Ф', w, U(ring(0, 90, w, C - 70, S, H - 10, .47, .46), rect(w / 2 - S / 2, 0, w / 2 + S / 2, C)), RB, RB)
        else: put('ф', 800, U(ring(0, -O, 800, XH + O, s, h, .40, .45), rect(400 - s / 2, DESC, 400 + s / 2, ASC)), RB, RB)
        w = W(620)
        P('Ц', w + 70 * k, U(stem(0), stem(w - v), arm(0, 0, w + 70 * k, t), rect(w + 70 * k - v * .86, -tail, w + 70 * k, t)), None, 14)
        w = W(580)
        P('Ч', w, U(stem(w - v), I(ring(0, C * .36, w, C + 400, v, t, .42, .22, only='bl'), rect(-5, 0, w, C))), sb - 4, None)
        w = W(880); m0 = w / 2 - v / 2
        P('Ш', w, U(stem(0), stem(m0), stem(w - v), arm(0, 0, w, t)))
        P('Щ', w + 70 * k, U(stem(0), stem(m0), stem(w - v), arm(0, 0, w + 70 * k, t), rect(w + 70 * k - v * .86, -tail, w + 70 * k, t)), None, 14)
        P('Ъ', W(690), U(soft(W(690) - W(140), half, W(140)), arm(C - t, 0, W(140) + v, t)), 14, RB)
        P('Ы', W(560) + v + 40, U(soft(W(540), half), stem(W(560) + 40)), None, None)
        P('Ь', W(556), soft(W(556), half), None, RB)
        w = W(574); lo, hi = (232, C - 232) if up else (188, XH - 188)
        P('Э', w, U(D(ring(0, -O, w, C + O, v, t, .46, .42), rect(-20, lo, w * .46, hi)), arm(C / 2 - t / 2 + 4, w * .28, w - v / 2, t - 14)), 24, RB)
        P('Є', w, U(D(ring(0, -O, w, C + O, v, t, .46, .42), rect(w * .54, lo, w + 20, hi)), arm(C / 2 - t / 2 + 4, v / 2, w * .72, t - 14)), RB, 24)
        w = W(610); x0 = v + W(90)
        P('Ю', x0 + w, U(stem(0), ring(x0, -O, x0 + w, C + O, v, t, .47, .43), arm(C / 2 - t / 2, 0, x0 + v / 2, t - 10)), None, RB)
        w = W(576); y0 = C * .34
        P('Я', w, U(ring(0, y0 - 12, w, C, v, t - 6, .44, .47, only='tl bl'), rect(w - v, 0, w, C), poly((W(320), y0 + 90 * k), (W(146), y0 + 90 * k), (-W(16), 0), (W(186), 0))), 10, None)
        P('Ђ', W(700), U(arm(C - t, 0, W(560), t), stem(W(110)), I(ring(W(110), -O, W(700), half + 30, v, t, .42, .44, only='tr br'), rect(W(110) + v / 2, -40, W(800), 700))), 14, RB)
    caps, low = _marks(True), _marks(False)
    for ch, b, m in (('Ё', 'Е', 0x308), ('ё', 'е', 0x308), ('Й', 'И', 0x306), ('й', 'и', 0x306), ('Ї', 'І', 0x308), ('ї', 'і', 0x308), ('Ў', 'У', 0x306), ('ў', 'у', 0x306), ('Ѓ', 'Г', 0x301), ('ѓ', 'г', 0x301), ('Ќ', 'К', 0x301), ('ќ', 'к', 0x301)):
        compose(ch, b, m, caps, low)
