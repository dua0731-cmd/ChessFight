"""Cyrillic: what differs from the Latin letters, written with the same pen."""
from draw import *
import latin
from latin import CAP, XH, ASC, DESC, SB, RB, G, _hand, _marks, compose, three


def build():
    same = {'А': 'A', 'В': 'B', 'Е': 'E', 'М': 'M', 'Н': 'H', 'О': 'O', 'Р': 'P', 'С': 'C', 'Т': 'T', 'Х': 'X', 'І': 'I', 'Ј': 'J', 'Ѕ': 'S', 'К': 'K',
            'а': 'a', 'е': 'e', 'о': 'o', 'р': 'p', 'с': 'c', 'у': 'y', 'х': 'x', 'і': 'i', 'ј': 'j', 'ѕ': 's', 'к': 'ĸ'}
    for c, l in same.items(): G[c] = G[l]
    _hand('У', 'M0 672L214 262M420 672L226 176C190 86 140 44 48 56', left=22, right=22)
    _hand('б', 'M382 700C330 640 250 680 150 620C50 560 0 440 0 270C0 132 80 52 198 52C316 52 392 130 392 248C392 362 316 432 206 432C112 432 40 386 8 306', left=RB, right=RB)
    _hand('в', 'M0 478L170 478C300 478 300 276 170 276L0 276M170 276C346 276 346 52 176 52L0 52L0 478', right=RB)
    _hand('м', 'M0 52L22 478L228 160L434 478L456 52')
    _hand('ф', '', [move(loop(0, 52, 560, 478), 0), pawn(280, ASC, DESC)], RB, RB)
    _hand('Ф', '', [loop(0, 130, 590, 594), pawn(295, CAP, 0)], RB, RB)
    for up in (True, False):
        # the small letters are the capitals' shapes at the x height
        C = CAP if up else XH; k = 1 if up else .84; T = C - 52; M = (T + 52) / 2 + (8 if up else 0)
        L = (lambda c: c) if up else str.lower
        stem = lambda x: pawn(x, C, 0)
        def P(c, d, extra=(), a=SB, b=SB): _hand(L(c), d, extra, a, b)
        X = lambda v: round(v * k)
        tail = -112 if up else -96           # Ц Щ Д hang this far
        soft = lambda x, w, top: f'M{x} {top}L{x + w * .45} {top}C{x + w * 1.18} {top} {x + w * 1.18} 52 {x + w * .45} 52L{x} 52'
        half = 52 + (T - 52) * .58
        if up: P('Б', f'M{X(352)} {T}L0 {T}L0 52' + soft(0, X(390), half), (), SB, RB)
        else:
            P('Н', f'M0 {M}L{X(400)} {M}', [stem(0), stem(X(400))])
            P('Т', f'M0 {T}L{X(410)} {T}', [stem(X(205))], 24, 24)
        P('Г', f'M0 52L0 {T}L{X(330)} {T}', (), SB, 20)
        P('Ґ', f'M0 52L0 {T}L{X(330)} {T}L{X(330)} {T + 110 * k}', (), SB, 26)
        P('Д', f'M{X(76)} 52C{X(130)} {52 + T * .3} {X(150)} {T * .7} {X(150)} {T}L{X(420)} {T}L{X(420)} 52M0 {tail}L0 52L{X(510)} 52L{X(510)} {tail}', (), 24, 24)
        c = X(310); P('Ж', f'M{X(20)} {T}L{c} {M}L0 52M{2 * c - X(20)} {T}L{c} {M}L{2 * c} 52', [stem(c)], 24, 24)
        P('З', three(X(382) if up else 306, 52, T), (), 28, RB)
        P('И', f'M0 {T}L0 52L{X(416)} {T}L{X(416)} 52')
        P('Л', f'M0 52C{X(70)} 60 {X(110)} {T * .4} {X(116)} {T}L{X(400)} {T}L{X(400)} 52', (), 22, SB)
        P('П', f'M0 52L0 {T}L{X(410)} {T}L{X(410)} 52')
        P('Ц', f'M0 {T}L0 52L{X(500)} 52L{X(500)} {tail}M{X(400)} {T}L{X(400)} 52', (), SB, 24)
        P('Ч', f'M0 {T}L0 {T * .62}C0 {T * .44} {X(90)} {T * .38} {X(190)} {T * .38}C{X(270)} {T * .38} {X(330)} {T * .42} {X(380)} {T * .48}', [stem(X(380))])
        P('Ш', f'M0 {T}L0 52L{X(600)} 52L{X(600)} {T}M{X(300)} {T}L{X(300)} 52')
        P('Щ', f'M0 {T}L0 52L{X(700)} 52L{X(700)} {tail}M{X(300)} {T}L{X(300)} 52M{X(600)} {T}L{X(600)} 52', (), SB, 24)
        P('Ъ', f'M0 {T}L{X(130)} {T}L{X(130)} 52' + soft(X(130), X(370), half), (), 24, RB)
        P('Ы', f'M0 {T}L0 52' + soft(0, X(350), half), [stem(X(350) + 158)])
        P('Ь', f'M0 {T}L0 52' + soft(0, X(380), half), (), SB, RB)
        w = X(425); t = T - 52
        cee = lambda s: f'M{w / 2 + s * w * .47} {52 + t * .82}C{w / 2 + s * w * .38} {52 + t * .94} {w / 2 + s * w * .2} {T} {w / 2 - s * w * .04} {T}C{w / 2 - s * w * .34} {T} {w / 2 - s * w * .5} {52 + t * .78} {w / 2 - s * w * .5} {52 + t * .5}C{w / 2 - s * w * .5} {52 + t * .22} {w / 2 - s * w * .34} 52 {w / 2 - s * w * .04} 52C{w / 2 + s * w * .2} 52 {w / 2 + s * w * .38} {52 + t * .06} {w / 2 + s * w * .47} {52 + t * .18}M{w / 2 - s * w * .48} {52 + t * .5}L{w / 2 + s * w * .16} {52 + t * .5}'
        P('Э', cee(-1), (), 28, RB); P('Є', cee(1), (), RB, 28)
        x0 = X(170); P('Ю', f'M0 {52 + t / 2}L{x0} {52 + t / 2}', [stem(0), loop(x0, 52, x0 + X(440), T)], SB, RB)
        y = 52 + t * .40; P('Я', f'M{X(370)} {T}L{X(180)} {T}C{-X(20)} {T} {-X(20)} {y} {X(180)} {y}L{X(370)} {y}M{X(180)} {y}L0 52', [stem(X(370))], 26, SB)
        P('Ђ', f'M0 {T}L{X(400)} {T}M{X(120)} {T}L{X(120)} 52M{X(120)} {half - 40}C{X(180)} {half + 40} {X(470)} {half + 60} {X(470)} {52 + t * .28}C{X(470)} {52 + t * .1} {X(410)} 52 {X(300)} 52', (), 24, RB)
    caps, low = _marks(True), _marks(False)
    for ch, b, m in (('Ё', 'Е', 0x308), ('ё', 'е', 0x308), ('Й', 'И', 0x306), ('й', 'и', 0x306), ('Ї', 'І', 0x308), ('ї', 'і', 0x308), ('Ў', 'У', 0x306), ('ў', 'у', 0x306), ('Ѓ', 'Г', 0x301), ('ѓ', 'г', 0x301), ('Ќ', 'К', 0x301), ('ќ', 'к', 0x301)):
        compose(ch, b, m, caps, low)
