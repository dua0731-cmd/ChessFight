"""Latin, Greek-free: every letter drawn here. (width, path) per character; finish.py gives the feet and the cuts."""
from draw import *

CAP, XH, ASC, DESC = 740, 562, 772, -176
S, H = 194, 150          # capitals: stem, bar
s, h = 176, 130          # small letters
O = 12                   # overshoot
SB, RB = 62, 36          # side bearing of a stem, of a bowl

G = {}                   # name -> (advance, path)


def put(name, x1, path, left=SB, right=SB):
    """Drawn from x = 0; shifted by its left bearing."""
    G[name] = (round(left + x1 + right), move(path, left))


WIDE = 1.06              # letters, figures and Cyrillic are set a little wider, to stand beside Hangul


def widen():
    for c, v in G.items():
        if c.isalnum() and v: G[c] = (round(v[0] * WIDE), v[1].transform(WIDE, 0, 0, 1, 0, 0))


def arm(y, x0, x1, t=H): return rect(x0, y, x1, y + t)


def build():
    C = CAP; m = C / 2
    # ---- capitals
    w = 640
    put('A', w, U(D(U(poly((0, 0), (w * .5 - 118, C), (w * .5 + 118, C), (w, 0), (w - 186, 0), (w * .5, C - 190), (186, 0)),
                       poly((150, 128), (190, 128 + 118), (w - 190, 128 + 118), (w - 150, 128))))), 10, 10)
    def bowl(x0, y0, x1, y1, v=S, t=H, rx=.44, ry=.44): return ring(x0, y0, x1, y1, v, t, rx, ry, only='tr br')
    put('B', 556, U(bowl(0, m - 48, 526, C, S - 6, H - 8), bowl(0, 0, 556, m + 72, S, H - 4), rect(0, 0, S, C)), SB, RB)
    def cee(w, top, bot, v, t, open0, open1, rx=.46, ry=.40, base=0):
        r = ring(0, bot, w, top, v, t, rx, ry)
        return D(r, rect(w * .56, open0, w + 20, open1))
    put('C', 574, cee(574, C + O, -O, S, H, 246, C - 246), RB, 26)
    put('D', 606, U(ring(0, 0, 606, C, S, H, .46, .42, only='tr br'), rect(0, 0, S, C)), SB, RB)
    put('E', 478, U(rect(0, 0, S, C), arm(0, 0, 478), arm(C - H, 0, 470), arm(m - H / 2 + 6, 0, 440, H - 8)), SB, 34)
    put('F', 462, U(rect(0, 0, S, C), arm(C - H, 0, 462), arm(m - H / 2 - 20, 0, 430, H - 4)), SB, 22)
    put('G', 600, U(D(ring(0, -O, 600, C + O, S, H, .46, .40), rect(340, 300, 640, C - 236)),
                    rect(600 - S, 60, 600, 388), rect(322, 388 - 122, 600, 388)), RB, SB - 14)
    put('H', 616, U(rect(0, 0, S, C), rect(616 - S, 0, 616, C), arm(m - H / 2, 0, 616)))
    put('I', S, rect(0, 0, S, C))
    put('J', 430, U(D(ring(0, -O, 430, C, S - 4, H, .46, .36, only='bl br'), rect(-10, 214, 262, C + 10)), rect(430 - S, 200, 430, C)), 20, SB)
    put('K', 610, U(rect(0, 0, S, C), poly((S - 30, 262), (S - 30, 462), (376, C), (594, C), (344, 420), (616, 0), (404, 0), (226, 300))), SB, 6)
    put('L', 456, U(rect(0, 0, S, C), arm(0, 0, 456)), SB, 20)
    put('M', 760, U(rect(0, 0, S - 8, C), rect(760 - S + 8, 0, 760, C), poly((0, C), (212, C), (380, 372), (548, C), (760, C), (760, C - 150), (452, 96), (308, 96), (0, C - 150))))
    put('N', 636, U(rect(0, 0, S - 6, C), rect(636 - S + 6, 0, 636, C), poly((0, C), (204, C), (636, 0), (432, 0))))
    put('O', 648, ring(0, -O, 648, C + O, S, H, .47, .43), RB, RB)
    put('P', 560, U(bowl(0, 214, 560, C, S, H - 4, .44, .47), rect(0, 0, S, C)), SB, 26)
    put('Q', 648, U(ring(0, -O, 648, C + O, S, H, .47, .43), bar(610, -112, 420, 200, 176)), RB, RB)
    put('R', 590, U(bowl(0, 238, 560, C, S, H - 4, .44, .47), rect(0, 0, S, C), poly((250, 330), (424, 330), (604, 0), (404, 0))), SB, 8)
    def ess(w, y0, y1, v, t, lo, hi, tilt=0):
        mid = (y0 + y1) / 2 + 8; q = t / 2
        up = D(ring(4, mid - q, w - 14, y1, v, t, .46, .46), rect(w * .5, mid - q - 9, w + 40, hi))
        dn = D(ring(0, y0, w, mid + q, v, t, .46, .46), rect(-40, lo, w * .5, mid + q + 9))
        return U(up, dn)
    put('S', 556, ess(556, -O, C + O, S, H - 2, 226, C - 218), 28, 28)
    put('T', 566, U(rect(283 - S / 2, 0, 283 + S / 2, C), arm(C - H, 0, 566)), 16, 16)
    put('U', 612, U(ring(0, -O, 612, C + 300, S, H, .46, .27, only='bl br') if 0 else I(ring(0, -O, 612, C + 400, S, H, .46, .24, only='bl br'), rect(-5, -50, 650, C))), SB - 4, SB - 4)
    put('V', 640, poly((0, C), (194, C), (320, 214), (446, C), (640, C), (420, 0), (220, 0)), 8, 8)
    put('W', 920, poly((0, C), (184, C), (262, 252), (372, C), (548, C), (658, 252), (736, C), (920, C), (760, 0), (566, 0), (460, 452), (354, 0), (160, 0)), 10, 10)
    put('X', 632, U(poly((0, 0), (204, 0), (632 - 8, C), (632 - 212, C)), poly((8, C), (212, C), (632, 0), (632 - 204, 0))), 8, 8)
    put('Y', 620, U(poly((0, C), (200, C), (310, 470), (420, C), (620, C), (396, 300), (224, 300)), rect(310 - S / 2, 0, 310 + S / 2, 330)), 6, 6)
    put('Z', 548, U(arm(C - H, 8, 540), arm(0, 0, 548), poly((0, H - 10), (0, 40), (210, 60), (540, C - H + 10), (540, C - 40), (330, C - 60))), 30, 30)
    # ---- small letters
    x = XH
    def sbowl(w, v=s, t=h, rx=.46, ry=.44, y0=-O, y1=None): return ring(0, y0, w, (x + O) if y1 is None else y1, v, t, rx, ry)
    put('a', 510, U(D(ring(8, 200, 510, x + O, s, h, .44, .46), rect(-20, 100, 510 - s, x + O - h)), rect(510 - s, 0, 510, 392),
                    ring(0, -O, 510, 334, s - 4, h - 16, .34, .46, only='tl bl')), 28, SB - 8)
    put('b', 534, U(sbowl(534), rect(0, 0, s, ASC)), SB - 6, RB)
    put('c', 466, D(sbowl(466), rect(262, 196, 500, x - 196)), RB, 18)
    put('d', 534, U(sbowl(534), rect(534 - s, 0, 534, ASC)), RB, SB - 6)
    put('e', 526, U(D(sbowl(526), rect(270, 150, 560, 229)), rect(90, 228, 526 - s * .4, 228 + 88)), RB, RB - 6)
    put('f', 372, U(D(ring(76, 0, 520, ASC + 6, s, h, .44, .28, only='tl'), rect(76 + s, -10, 540, ASC - h + 6), rect(372, 0, 560, 800)), rect(76, 0, 76 + s, 560),
                    rect(0, x - 112, 354, x)), 14, 4)
    put('g', 534, U(sbowl(534, y0=10), D(ring(24, DESC - 14, 534, 400, s, h - 4, .42, .40, only='bl br'), rect(0, -70, 534 - s, 420), rect(0, -50, 60, 420)), rect(534 - s, 40, 534, x)), RB, SB - 6)
    def arch(w, top=x + O): return I(ring(0, -400, w, top, s, h + 4, .46, .28, only='tl tr'), rect(-5, 0, w + 5, 900))
    put('h', 520, U(arch(520), rect(0, 0, s, ASC)), SB - 6, SB - 10)
    put('ı', s, rect(0, 0, s, x), SB - 6, SB - 6)
    pawn = lambda cx: dot(cx, x + 142, 98)
    put('i', s, U(rect(0, 0, s, x), pawn(s / 2)), SB - 2, SB - 2)
    jj = lambda: U(D(ring(-150, DESC - 10, s, x, s, h, .44, .32, only='br'), rect(-200, DESC - 10 + h, 0, 900), rect(-300, -300, -104, 900)))
    put('ȷ', s, jj(), SB + 10, SB - 6)
    put('j', s, U(jj(), pawn(s / 2)), SB + 10, SB - 2)
    put('k', 520, U(rect(0, 0, s, ASC), poly((s - 30, 184), (s - 30, 356), (310, x), (508, x), (300, 316), (526, 0), (334, 0), (206, 210))), SB - 6, 4)
    put('l', s + 66, U(rect(0, 185, s, ASC), I(ring(0, -O, 460, 500, s, h - 6, .36, .34, only='bl'), rect(-5, -50, s + 66, 200))), SB - 6, 18)
    put('m', 832, U(arch(496), move(arch(496), 832 - 496), rect(0, 0, s, x)), SB - 6, SB - 10)
    put('n', 520, U(arch(520), rect(0, 0, s, x)), SB - 6, SB - 10)
    put('o', 540, sbowl(540, rx=.47, ry=.45), RB, RB)
    put('p', 534, U(sbowl(534), rect(0, DESC, s, x)), SB - 6, RB)
    put('q', 534, U(sbowl(534), rect(534 - s, DESC, 534, x)), RB, SB - 6)
    put('r', 366, U(rect(0, 0, s, x), D(ring(0, -200, 560, x + O, s, h + 12, .44, .36, only='tl'), rect(s, -300, 600, x + O - h - 12), rect(366, -300, 700, 800), rect(-5, -300, s, 0))), SB - 6, 6)
    put('s', 462, ess(462, -O, x + O, s - 6, h - 12, 172, x - 168), 24, 24)
    put('t', 368, U(I(ring(70, -O, 600, 900, s, h, .40, .22, only='bl'), rect(0, -50, 368, 712)), rect(0, x - 112, 356, x)), 12, 14)
    put('u', 516, U(I(ring(0, -O, 516, x + 400, s, h + 4, .46, .28, only='bl br'), rect(-5, -50, 560, x)), rect(516 - s, 0, 516, x)), SB - 10, SB - 6)
    put('v', 536, poly((0, x), (178, x), (268, 190), (358, x), (536, x), (358, 0), (178, 0)), 6, 6)
    put('w', 790, poly((0, x), (166, x), (232, 214), (316, x), (474, x), (558, 214), (624, x), (790, x), (654, 0), (480, 0), (395, 322), (310, 0), (136, 0)), 8, 8)
    put('x', 542, U(poly((0, 0), (190, 0), (536, x), (346, x)), poly((6, x), (196, x), (542, 0), (352, 0))), 6, 6)
    put('y', 540, U(poly((0, x), (180, x), (276, 210), (362, x), (540, x), (320, DESC - 4), (138, DESC - 4), (190, 0))), 6, 6)
    put('z', 460, U(arm(x - h, 6, 454, h), arm(0, 0, 460, h), poly((0, h - 10), (0, 30), (190, 50), (454, x - h + 10), (454, x - 30), (264, x - 50))), 26, 26)
    # ---- figures, one width so scores and clocks do not jump
    F = 588
    def fig(name, x1, p): G[name] = (F + 34, move(p, (F + 34 - x1) / 2))
    fig('0', 560, ring(0, -O, 560, C + O, S - 4, H - 4, .47, .42))
    fig('1', 330, U(rect(330 - S - 0, 0, 330, C), poly((0, C - 218), (0, C - 92), (200, C), (330, C), (330 - S, C - 148))))
    fig('2', 528, U(D(ring(0, 270, 524, C + O, S - 4, H - 4, .46, .46), rect(-20, 200, 262, C - 220), rect(-20, 200, 600, 511)), arm(0, 0, 528, H),
                    poly((0, 60), (0, H + 18), (334, 478), (334, 512), (524, 512), (524, 440), (266, H - 10), (266, 60))))
    three = triple(532, -O, C + O, S - 6, H - 8, 212, C - 214)
    fig('3', 532, three)
    fig('4', 572, U(rect(326, 0, 326 + S - 6, C), arm(142, 0, 572, H - 8), poly((0, 142), (0, 262), (258, C), (440, C), (182, 262), (182, 142))))
    fig('5', 532, U(D(ring(0, -O, 532, 482, S - 4, H - 6, .46, .46), rect(-20, 196, 240, 520)), rect(26, 344, 280, 344 + H - 6), rect(26, 344, 26 + S - 20, C), arm(C - H, 26, 500)))
    big = ring(0, -O, 548, C + O, S - 4, H - 6, .46, .42)
    six = U(ring(0, -O, 548, 476, S - 4, H - 8, .46, .46), D(I(big, rect(-9, 236, 700, 900)), rect(300, 100, 700, C - 206), rect(S - 4, 100, 700, 420)))
    fig('6', 548, six)
    fig('7', 520, U(arm(C - H, 0, 520), poly((96, 0), (290, 0), (520, C - H + 6), (520, C - 40), (330, C - H + 6))))
    fig('8', 556, U(ring(18, C / 2 - 50, 538, C + O, S - 8, H - 14, .46, .46), ring(0, -O, 556, C / 2 + 72, S - 4, H - 10, .46, .46)))
    fig('9', 548, six.transform(-1, 0, 0, -1, 548, C))
    # ---- marks
    P = 92
    put('.', 184, dot(P, P - 6, P), 40, 40)
    com = lambda: U(dot(P, P, P), poly((P - 30, P - 40), (P + 90, P + 10), (P + 52, -90), (P - 50, -132)))
    put(',', 184, com(), 40, 40)
    put(':', 184, U(dot(P, P - 6, P), dot(P, 440, P)), 44, 44)
    put(';', 184, U(com(), dot(P, 440, P)), 44, 44)
    bang = lambda: U(poly((0, C), (188, C), (152, 262), (36, 262)), dot(94, 88, 98))
    put('!', 188, bang(), 50, 50)
    put('¡', 188, bang().transform(-1, 0, 0, -1, 188, XH), 50, 50)
    q = lambda: U(D(ring(0, 330, 500, C + O, S - 6, H - 6, .46, .46), rect(-20, 300, 250, C - 206)), rect(176, 262, 176 + S - 12, 330 + H - 20), dot(176 + S / 2 - 6, 88, 98))
    put('?', 500, q(), 24, 28)
    put('¿', 500, q().transform(-1, 0, 0, -1, 500, XH), 28, 24)
    put('-', 270, rect(0, 232, 270, 232 + 118), 40, 40)
    G['\u2010'] = G['\u2011'] = G['\u00ad'] = G['-']
    put('–', 420, rect(0, 232, 420, 350), 40, 40); put('—', 780, rect(0, 232, 780, 350), 40, 40); put('―', 780, rect(0, 232, 780, 350), 40, 40)
    put('−', 460, rect(0, 311, 460, 429), 50, 50)
    put('+', 460, U(rect(0, 311, 460, 429), rect(171, 140, 289, 600)), 50, 50)
    put('±', 460, U(rect(0, 371, 460, 480), rect(174, 210, 286, 640), rect(0, 20, 460, 130)), 50, 50)
    put('=', 460, U(rect(0, 212, 460, 324), rect(0, 416, 460, 528)), 50, 50)
    ex = U(poly((0, 226), (84, 142), (452, 514), (368, 598)), poly((0, 514), (84, 598), (452, 226), (368, 142)))
    put('×', 452, ex, 54, 54)
    put('÷', 460, U(rect(0, 311, 460, 429), dot(230, 556, 78), dot(230, 184, 78)), 50, 50)
    lt = lambda: U(poly((0, 316), (0, 424), (440, 610), (440, 480), (178, 370), (440, 260), (440, 130)))
    put('<', 440, lt(), 44, 56); put('>', 440, lt().transform(-1, 0, 0, 1, 440, 0), 56, 44)
    put('≤', 440, U(move(lt(), 0, 90), rect(0, 20, 440, 126)), 44, 56); put('≥', 440, U(move(lt().transform(-1, 0, 0, 1, 440, 0), 0, 90), rect(0, 20, 440, 126)), 56, 44)
    put('/', 380, bar(70, -60, 310, C + 40, 140), 6, 6); put('\\', 380, bar(310, -60, 70, C + 40, 140), 6, 6)
    put('⁄', 380, bar(40, 0, 340, C, 110), -40, -40)
    put('|', 116, rect(0, -150, 116, C + 60), 70, 70); put('¦', 116, U(rect(0, -150, 116, 260), rect(0, 350, 116, C + 60)), 70, 70)
    put('_', 540, rect(0, -150, 540, -50), 0, 0)
    par = lambda: I(ring(0, -150, 520, C + 90, 150, 60, .50, .42), rect(-5, -170, 236, 900))
    put('(', 236, par(), 40, 14); put(')', 236, par().transform(-1, 0, 0, 1, 236, 0), 14, 40)
    br = lambda: U(rect(0, -130, 142, C + 70), rect(0, -130, 240, -24), rect(0, C - 36, 240, C + 70))
    put('[', 240, br(), 56, 14); put(']', 240, br().transform(-1, 0, 0, 1, 240, 0), 14, 56)
    cur = lambda: U(I(ring(70, 260, 420, C + 70, 138, 104, .40, .30, only='tl'), rect(0, 300, 270, 900)), I(ring(70, -130, 420, 350, 138, 104, .40, .30, only='bl'), rect(0, -200, 270, 310)), rect(70, 200, 208, 420), poly((0, 250), (0, 362), (110, 420), (110, 192)))
    put('{', 270, cur(), 24, 14); put('}', 270, cur().transform(-1, 0, 0, 1, 270, 0), 14, 24)
    tick = lambda: poly((0, C), (150, C), (124, C - 260), (26, C - 260))
    put("'", 150, tick(), 40, 40); put('"', 350, U(tick(), move(tick(), 200)), 40, 40)
    cq = lambda: U(dot(82, 0, 82), poly((52, -40), (164, 0), (130, -90), (40, -132)))
    oq = lambda: cq().transform(-1, 0, 0, -1, 164, 0)
    put('’', 164, move(cq(), 0, C - 82), 34, 34); put('‘', 164, move(oq(), 0, C - 164), 34, 34); put('‚', 164, move(cq(), 0, 82), 34, 34)
    put('”', 366, U(move(cq(), 0, C - 82), move(cq(), 202, C - 82)), 34, 34); put('“', 366, U(move(oq(), 0, C - 164), move(oq(), 202, C - 164)), 34, 34)
    put('„', 366, U(move(cq(), 0, 82), move(cq(), 202, 82)), 34, 34)
    ang = lambda dx=0: poly((dx, 264), (dx, 304), (dx + 150, 500), (dx + 290, 500), (dx + 158, 284), (dx + 290, 68), (dx + 150, 68))
    put('‹', 290, ang(), 30, 40); put('›', 290, ang().transform(-1, 0, 0, 1, 290, 0), 40, 30)
    dbl = U(ang(), ang(230))
    put('«', 520, dbl, 30, 40); put('»', 520, dbl.transform(-1, 0, 0, 1, 520, 0), 40, 30)
    put('·', 184, dot(92, 330, 92), 44, 44); put('•', 260, dot(130, 330, 130), 50, 50)
    put('…', 700, U(dot(P, 86, P), dot(P + 258, 86, P), dot(P + 516, 86, P)), 40, 40)
    put('*', 380, U(*[rect(-52, 0, 52, 200).transform(*_rot(a), 190, C - 190) for a in (0, 72, 144, 216, 288)]), 24, 24)
    put('#', 600, U(bar(150, 0, 210, C, 116), bar(390, 0, 450, C, 116), rect(0, 176, 570, 284), rect(30, 456, 600, 564)), 26, 26)
    zero = ring(0, 0, 286, 372, 100, 82, .46, .42)
    put('%', 820, U(move(zero, 0, C - 372), move(zero, 534), bar(260, 0, 560, C, 118)), 26, 26)
    put('‰', 1140, U(move(zero, 0, C - 372), move(zero, 534), move(zero, 854), bar(260, 0, 560, C, 118)), 26, 26)
    put('&', 660, U(ring(66, C / 2 - 40, 474, C + O, S - 20, H - 18, .46, .46), D(ring(0, -O, 540, C / 2 + 78, S - 6, H - 10, .46, .46), rect(400, 250, 700, 600)), poly((196, 420), (386, 420), (668, 0), (452, 0)), poly((452, 150), (520, 330), (668, 330), (560, 90))), 26, 4)
    put('@', 860, U(D(ring(0, -130, 860, C + 20, 112, 92, .47, .47), rect(560, -36, 900, 96)), ring(214, 120, 590, 520, 116, 88, .46, .46), rect(474, 120, 590, 520), rect(540, 120, 800, 208)), 34, 34)
    dollar = U(ess(540, -O, C + O, S - 4, H - 4, 226, C - 218), rect(210, -96, 330, 40), rect(210, C - 40, 330, C + 96))
    put('$', 540, dollar, 30, 30)
    put('€', 600, U(move(cee(530, C + O, -O, S - 8, H - 8, 236, C - 236), 70), rect(0, 402, 420, 490), rect(0, 250, 420, 338)), 14, 24)
    put('£', 560, U(D(ring(76, 200, 540, C + O, S - 8, H - 6, .46, .36, only='tl tr'), rect(76 + S - 8, 100, 700, C - 200)), rect(76, 60, 76 + S - 8, 500), arm(0, 0, 560), rect(0, 300, 430, 406)), 24, 24)
    yen = U(poly((0, C), (200, C), (310, 490), (420, C), (620, C), (410, 330), (210, 330)), rect(228, 0, 392, 350), rect(60, 268, 560, 354), rect(60, 126, 560, 212))
    put('¥', 620, yen, 6, 6)
    put('₩', 960, U(G['W'][1].transform(1, 0, 0, 1, 10, 0), rect(0, 410, 960, 484), rect(0, 280, 960, 354)), 8, 8)
    put('¢', 466, U(D(sbowl(466), rect(262, 196, 500, x - 196)), rect(180, -96, 290, 60), rect(180, x - 60, 290, x + 96)), RB, 18)
    put('^', 420, poly((0, 420), (140, C), (280, C), (420, 420), (276, 420), (210, 590), (144, 420)), 30, 30)
    put('~', 470, _tilde(470, 370, 118), 40, 40)
    put('`', 240, poly((0, C + 30), (170, C + 30), (240, C - 130), (120, C - 130)), 40, 40)
    put('°', 320, ring(0, C - 310, 320, C + 10, 100, 92, .5, .5), 34, 34)
    put('¬', 460, U(rect(0, 330, 460, 440), rect(344, 170, 460, 440)), 50, 50)
    put('©', 800, U(ring(0, -20, 800, C + 20, 92, 84, .48, .48), move(D(ring(0, 0, 330, 400, 110, 88, .46, .42), rect(190, 140, 400, 260)), 236, 170)), 30, 30)
    put('®', 800, U(ring(0, -20, 800, C + 20, 92, 84, .48, .48), rect(256, 170, 366, 570), move(ring(0, 0, 300, 250, 110, 78, .44, .46, only='tr br'), 256, 320), poly((380, 340), (490, 340), (580, 170), (450, 170))), 30, 30)
    put('™', 760, U(rect(0, C - 90, 300, C), rect(98, 360, 202, C), rect(350, 360, 446, C), rect(664, 360, 760, C), poly((350, C), (470, C), (555, 560), (640, C), (760, C), (610, 430), (500, 430))), 20, 20)
    sm = lambda n, k=.58, dy=C * .42 + 0: (G[n][0] * k, G[n][1].transform(k * 1.04, 0, 0, k, 0, dy))
    for a, b in zip('¹²³', '123'): G[a] = sm(b)
    put('№', 1040, U(G['N'][1].transform(1, 0, 0, 1, -SB, 0), move(ring(0, 0, 330, 420, 116, 92, .47, .44), 690, 320), rect(700, 150, 1010, 240)), SB, 26)
    put('ª', 330, move(U(D(ring(4, 120, 330, 400, 104, 74, .44, .46), rect(-20, 60, 226, 306)), rect(226, 0, 330, 260), ring(0, 0, 330, 226, 100, 66, .34, .46, only='tl bl')), 0, 350), 24, 24)
    put('º', 350, move(ring(0, 0, 350, 400, 108, 80, .47, .45), 0, 350), 24, 24)
    k = .56
    for ch, a, b in (('½', '1', '2'), ('¼', '1', '4'), ('¾', '3', '4')):
        wa = G[a][0] * k; up = G[a][1].transform(k, 0, 0, k, 0, C * (1 - k)); dn = G[b][1].transform(k, 0, 0, k, wa + 90, 0)
        G[ch] = (round(wa + 90 + G[b][0] * k), U(up, dn, bar(wa - 80, 0, wa + 170, C, 104)))
    # arrows and game marks (the crown is the pawn's goal)
    def arrow(): return U(rect(200, 290, 780, 430), poly((0, 330), (0, 390), (330, 690), (330, 500), (330, 220), (330, 30)))
    for ch, f in (('←', (1, 0, 0, 1, 0, 0)), ('→', (-1, 0, 0, 1, 780, 0)), ('↑', (0, -1, 1, 0, 30, 750)), ('↓', (0, 1, 1, 0, 30, -30))): put(ch, 780, arrow().transform(*f), 40, 40)
    put('▶', 600, poly((0, 20), (0, 720), (600, 390), (600, 350)), 60, 40); put('◀', 600, poly((600, 20), (600, 720), (0, 390), (0, 350)), 40, 60)
    put('▲', 700, poly((0, 60), (330, 680), (370, 680), (700, 60)), 40, 40); put('▼', 700, poly((0, 680), (330, 60), (370, 60), (700, 680)), 40, 40)
    put('■', 660, rect(0, 40, 660, 700), 50, 50); put('●', 680, dot(340, 370, 340), 50, 50); put('○', 680, ring(0, 30, 680, 710, 120, 120, .5, .5), 50, 50)
    put('✓', 700, poly((0, 330), (110, 440), (260, 290), (590, 680), (700, 580), (270, 60)), 40, 40)
    import math as M
    star = [(380 + (400 if i % 2 == 0 else 180) * M.sin(i * M.pi / 5), 350 + (400 if i % 2 == 0 else 180) * M.cos(i * M.pi / 5)) for i in range(10)]
    put('★', 760, poly(*star), 40, 40)
    letters_more(ess, sbowl, bowl, arch, cee)
    accents()
    G[' '] = (250, Path()); G['\u00a0'] = G[' ']


def triple(w, y0, y1, v, t, lo, hi):
    """3 and the Cyrillic З: two open bowls on one middle bar."""
    m = (y0 + y1) / 2 + 8
    return U(D(ring(8, m - t / 2, w - 12, y1, v, t, .46, .46), rect(-20, m - t, w * .47, hi)),
             D(ring(0, y0, w, m + t / 2, v, t, .46, .46), rect(-20, lo, w * .47, m + t)), rect(w * .32, m - t / 2, w * .62, m + t / 2))


def _rot(deg):
    a = math.radians(deg); return (math.cos(a), math.sin(a), -math.sin(a), math.cos(a))


def _tilde(w, y, t):
    a = 74
    return stroke([(0, y - 40), ((w * .18, y + a), (w * .32, y + a), (w * .5, y)), ((w * .68, y - a), (w * .82, y - a), (w, y + 40))], t)


def letters_more(ess, sbowl, bowl, arch, cee):
    C, x = CAP, XH
    put('Æ', 880, U(poly((0, 0), (260, C), (470, C), (470, 0), (300, 0), (300, C - 190), (186, 0)) if 0 else poly((0, 0), (190, 0), (420, C), (230, C)), rect(180, 130, 480, 246), rect(406, 0, 406 + S, C), arm(0, 406, 880), arm(C - H, 230, 872), arm(C / 2 - H / 2 + 6, 406, 840, H - 8)), 10, 34)
    put('Œ', 960, U(D(ring(0, -O, 700, C + O, S, H, .47, .43), rect(520, -40, 800, 800)), rect(476, 0, 476 + S, C), arm(0, 400, 960), arm(C - H, 400, 952), arm(C / 2 - H / 2 + 6, 476, 920, H - 8)), RB, 34)
    ae = G['a'][1].transform(1, 0, 0, 1, -28, 0); ee = G['e'][1].transform(1, 0, 0, 1, -RB, 0)
    put('æ', 878, U(ae, move(ee, 352)), 28, RB - 6)
    put('œ', 900, U(sbowl(540, rx=.47, ry=.45), move(ee, 374)), RB, RB - 6)
    put('Ø', 648, U(ring(0, -O, 648, C + O, S, H, .47, .43), bar(60, -50, 588, C + 50, 96)), RB, RB)
    put('ø', 540, U(sbowl(540, rx=.47, ry=.45), bar(50, -50, 490, x + 50, 84)), RB, RB)
    put('Ł', 456, U(rect(0, 0, S, C), arm(0, 0, 456), poly((-70, 270), (-70, 380), (300, 520), (300, 410))), SB + 10, 20)
    put('ł', s + 66, U(G['l'][1].transform(1, 0, 0, 1, -SB + 6, 0), poly((-66, 300), (-66, 400), (s + 66, 500), (s + 66, 400))), SB + 6, 18)
    put('Đ', 606, U(ring(0, 0, 606, C, S, H, .46, .42, only='tr br'), rect(0, 0, S, C), rect(-64, C / 2 - 54, 330, C / 2 + 54)), SB + 14, RB); G['Ð'] = G['Đ']
    put('đ', 534, U(sbowl(534), rect(534 - s, 0, 534, ASC), rect(250, x + 50, 590, x + 134)), RB, 6)
    put('Þ', 560, U(bowl(0, 120, 560, C - 120, S, H - 14, .44, .47), rect(0, 0, S, C)), SB, 26)
    put('þ', 534, U(sbowl(534), rect(0, DESC, s, ASC)), SB - 6, RB)
    put('ð', 540, U(sbowl(540, y1=500), D(ring(60, 0, 540, ASC, s, h, .42, .42, only='tr br'), rect(0, -20, 540 - s, ASC - h), rect(0, 0, 160, 900)), poly((150, 560), (130, 640), (500, 760), (520, 680))), RB, RB)
    put('ß', 566, U(I(ring(0, -300, 516, ASC + 6, s, h, .44, .24, only='tl tr'), rect(-5, 440, 600, 900)), rect(0, 0, s, 560), I(ring(60, -O, 566, 468, s, h - 6, .46, .46), rect(300, -40, 600, 480)), rect(254, -O, 320, h - 6 - O), rect(254, 468 - h + 6, 320, 468)), SB - 6, 28)
    put('ẞ', 600, U(I(ring(0, -300, 560, C + O, S, H, .44, .24, only='tl tr'), rect(-5, 440, 600, 900)), rect(0, 0, S, 560), I(ring(60, -O, 600, 466, S - 4, H - 10, .46, .46), rect(320, -40, 640, 480)), rect(280, -O, 340, H - 10 - O), rect(280, 466 - H + 10, 340, 466)), SB, 30)
    put('Ħ', 616, U(rect(0, 0, S, C), rect(616 - S, 0, 616, C), arm(C / 2 - H / 2 - 40, 0, 616), rect(-60, C - 200, 676, C - 112)), SB, SB)
    put('ħ', 520, U(arch(520), rect(0, 0, s, ASC), rect(-60, x + 50, 300, x + 134)), SB, SB - 10)
    put('Ŋ', 636, U(G['N'][1].transform(1, 0, 0, 1, -SB, 0), I(ring(300, -176, 636, 200, S - 6, H - 10, .4, .4, only='br'), rect(330, -200, 700, 60))), SB, SB)
    put('ŋ', 520, U(arch(520), rect(0, 0, s, x), I(ring(200, -176, 520, 200, s, h - 6, .4, .4, only='br'), rect(230, -200, 700, 60))), SB - 6, SB - 10)
    put('Ŧ', 566, U(rect(283 - S / 2, 0, 283 + S / 2, C), arm(C - H, 0, 566), rect(80, 300, 486, 400)), 16, 16)
    put('ŧ', 368, U(G['t'][1].transform(1, 0, 0, 1, -12, 0), rect(0, 240, 340, 324)), 12, 14)
    put('ĸ', 520, U(rect(0, 0, s, x), poly((s - 30, 184), (s - 30, 356), (310, x), (508, x), (300, 316), (526, 0), (334, 0), (206, 210))), SB - 6, 4)
    put('ſ', 372, U(D(ring(0, 0, 440, ASC + 6, s, h, .44, .28, only='tl'), rect(s, -10, 540, ASC - h + 6), rect(300, 0, 560, 800)), rect(0, 0, s, 560)), SB, -10)


# marks over and under, centred on x = 0; y = 0 is the letter's top (or the baseline for those below)
def _marks(big):
    g = 52 if not big else 44
    y = g; q = 130 if not big else 116
    return {
        0x300: poly((-120, y + q + 20), (40, y + q + 20), (100, y), (-6, y)),
        0x301: poly((-40, y + q + 20), (120, y + q + 20), (6, y), (-100, y)),
        0x302: poly((-150, y), (-62, y + q + 10), (62, y + q + 10), (150, y), (36, y), (0, y + 58), (-36, y)),
        0x30c: poly((-150, y + q + 10), (-62, y), (62, y), (150, y + q + 10), (36, y + q + 10), (0, y + 76), (-36, y + q + 10)),
        0x303: move(_tilde(300, 0, 78), -150, y + 58),
        0x308: U(dot(-98, y + 62, 72), dot(98, y + 62, 72)),
        0x307: dot(0, y + 78, 84),
        0x30a: move(ring(-100, 0, 100, 190, 62, 58, .5, .5), 0, y - 20),
        0x306: D(ring(-145, y, 145, y + 260, 80, 74, .48, .48), rect(-200, y + 126, 200, y + 300)),
        0x304: rect(-140, y + 20, 140, y + 104),
        0x30b: U(poly((-110, y + q + 20), (20, y + q + 20), (-60, y), (-160, y)), poly((70, y + q + 20), (200, y + q + 20), (110, y), (12, y))),
        0x327: U(poly((-46, 20), (46, 20), (30, -60), (-46, -60)), D(ring(-120, -200, 96, -36, 78, 58, .46, .46), rect(-200, -138, -10, 10))),
        0x326: poly((-40, -50), (100, -50), (30, -200), (-80, -200)),
        0x328: D(ring(-90, -196, 170, 30, 92, 66, .46, .46), rect(30, -128, 220, 60), rect(-100, 0, 220, 60)),
        0x31b: poly((0, 0), (60, 0), (110, 120), (0, 120)),
    }


def accents():
    import unicodedata as ud
    caps, low = _marks(True), _marks(False)
    for cp in list(range(0xC0, 0x180)) + list(range(0x218, 0x21C)):
        ch = chr(cp)
        if ch in G or not ud.decomposition(ch) or '<' in ud.decomposition(ch): continue
        base, mark = [int(v, 16) for v in ud.decomposition(ch).split()]
        b = chr(base)
        if mark == 0x327 and b in 'GKLNRgklnrG': mark = 0x326 if b != 'g' else 0x312
        compose(ch, b, mark, caps, low)
    for ch, b in (('ŀ', 'l'), ('Ŀ', 'L')):
        w, p = G[b]; G[ch] = (w + 110, U(p, dot(w - (120 if b == 'L' else -10), 370, 84)))
    G['ŉ'] = (G['n'][0] + 150, U(G['’'][1].transform(.9, 0, 0, .9, -10, 70), G['n'][1].transform(1, 0, 0, 1, 150, 0)))
    G['Ĳ'] = (G['I'][0] + G['J'][0], U(G['I'][1], G['J'][1].transform(1, 0, 0, 1, G['I'][0], 0)))
    G['ĳ'] = (G['i'][0] + G['j'][0], U(G['i'][1], G['j'][1].transform(1, 0, 0, 1, G['i'][0], 0)))


def compose(ch, b, mark, caps=None, low=None):
    caps, low = caps or _marks(True), low or _marks(False)
    up = b.isupper(); src = {'i': 'ı', 'j': 'ȷ', 'і': 'ı'}.get(b, b) if mark not in (0x328, 0x327, 0x326) else b
    w, p = G[src]; x0, y0, x1, y1 = p.bounds; cx = (x0 + x1) / 2
    marks = caps if up else low
    if mark == 0x312: q = move(poly((-100, 40), (40, 40), (100, 190), (-30, 190)), cx, XH + 12)
    elif mark == 0x30c and b in 'dltL':
        q = move(poly((0, C0 := ASC), (140, ASC), (80, ASC - 210), (-10, ASC - 210)), x1 + (24 if b != 'L' else -150), 0)
        G[ch] = (w + (110 if b != 'L' else 0), U(p, q)); return
    elif mark in (0x327, 0x326): q = move(marks[mark], cx + (0 if b not in 'Cc' else 20), 0)
    elif mark == 0x328: q = move(marks[mark], x1 - (130 if b in 'AaUuEe' else (x1 - x0) / 2 + 40), 0)
    else:
        top = CAP if up else (XH if src != 'h' and b not in 'hl' else ASC)
        k = .9 if up else 1
        wide = .9 if up or src in 'ıȷ' else 1
        q = marks[mark].transform(wide, 0, 0, k, cx + (0 if src != 'ȷ' else (x1 - cx) - s / 2), top - (0 if not up else 6))
    G[ch] = (w, U(p, q))
