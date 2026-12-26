"""Latin, Greek-free: every letter written here with one round pen. (width, path) per character."""
from draw import *

CAP, XH, ASC, DESC = 724, 530, 770, -182
S, H = 116, 104          # the stem and the bar of the marks below
O = 0
SB, RB = 56, 40          # side bearing of a stem, of a bowl

G = {}                   # name -> (advance, path)


def put(name, x1, path, left=SB, right=SB):
    """Drawn from x = 0; shifted by its left bearing."""
    G[name] = (round(left + x1 + right), move(path, left))


def _hand(name, d, extra=(), left=SB, right=SB):
    """d: the pen's centre line from x = 0; the bearings count from the ink."""
    p = U(line(d) if d else None, *extra); x0, _, x1, _ = p.bounds
    p = lean(p, name, rise=.012, tip=.022); x0, _, x1, _ = p.bounds
    G[name] = (round(left + x1 - x0 + right), move(p, left - x0))


def _ring(w, y0, y1): return w + 104 + 2 * RB, move(loop(0, y0, w, y1), RB + 52)


def ess(w, y0, y1):
    """The line of S and s."""
    t = y1 - y0; X = lambda a: a * w; Y = lambda b: y0 + b * t
    return (f'M{X(.95)} {Y(.83)}C{X(.84)} {Y(.95)} {X(.68)} {Y(1)} {X(.5)} {Y(1)}C{X(.21)} {Y(1)} {X(.03)} {Y(.90)} {X(.03)} {Y(.755)}'
            f'C{X(.03)} {Y(.44)} {X(1)} {Y(.60)} {X(1)} {Y(.265)}C{X(1)} {Y(.10)} {X(.79)} {Y(0)} {X(.5)} {Y(0)}C{X(.28)} {Y(0)} {X(.10)} {Y(.06)} {X(0)} {Y(.18)}')


def three(w, y0, y1):
    """The line of 3 and З."""
    t = y1 - y0; X = lambda a: a * w; Y = lambda b: y0 + b * t
    return (f'M{X(.05)} {Y(.88)}C{X(.16)} {Y(.96)} {X(.30)} {Y(1)} {X(.47)} {Y(1)}C{X(.76)} {Y(1)} {X(.93)} {Y(.90)} {X(.93)} {Y(.765)}'
            f'C{X(.93)} {Y(.62)} {X(.74)} {Y(.53)} {X(.36)} {Y(.53)}C{X(.78)} {Y(.53)} {X(1)} {Y(.42)} {X(1)} {Y(.265)}C{X(1)} {Y(.09)} {X(.78)} {Y(0)} {X(.47)} {Y(0)}C{X(.27)} {Y(0)} {X(.10)} {Y(.05)} {X(0)} {Y(.14)}')


def arm(y, x0, x1, t=H): return rect(x0, y, x1, y + t)


def build():
    C, x = CAP, XH
    R = lambda name, d, extra=(), left=SB, right=SB: _hand(name, d, extra, left, right)
    B, T, X, A, Z = 52, CAP - 52, XH - 52, ASC - 52, DESC + 52       # where the pen's centre runs: base, cap, x, tall, deep
    assert (B, T, X, A, Z) == (52, 672, 478, 718, -130)
    # ---- capitals: SVG paths of the pen's centre line, y up
    R('A', 'M0 52L215 672Q230 700 245 672L460 52M76 238L384 238', left=RB, right=RB)
    R('B', 'M0 52L0 672L190 672C355 672 355 388 190 388L0 388M190 388C405 388 405 52 200 52L0 52', right=RB)
    R('C', 'M415 552C375 632 312 672 240 672C95 672 0 545 0 362C0 179 95 52 240 52C312 52 375 92 415 172', left=RB, right=30)
    R('D', 'M0 52L0 672L165 672C335 672 432 550 432 362C432 174 335 52 165 52Z', right=RB)
    R('E', 'M352 672L0 672L0 52L360 52M0 370L316 370', right=34)
    R('F', 'M352 672L0 672L0 52M0 350L312 350', right=24)
    R('G', 'M422 566C376 638 316 672 245 672C95 672 0 545 0 362C0 179 95 52 245 52C365 52 440 128 440 250L440 322L278 322', left=RB, right=RB + 6)
    R('H', 'M0 370L424 370', [pawn(0, C, 0), pawn(424, C, 0)])
    R('I', '', [pawn(0, C, 0)])
    R('J', 'M290 672L290 214C290 106 238 52 152 52C78 52 26 92 0 164', left=28)
    R('K', 'M404 672L0 296M148 434L420 52', [pawn(0, C, 0)], right=26)
    R('L', 'M0 672L0 52L340 52', right=26)
    R('M', 'M0 52L34 672L280 236L526 672L560 52')
    R('N', 'M0 52L0 672L424 52L424 672')
    G['O'] = _ring(500, B, T)
    R('P', 'M0 672L200 672C392 672 392 296 200 296L0 296', [pawn(0, C, 0)], right=26)
    G['Q'] = (G['O'][0], U(G['O'][1], move(line('M318 208L490 14'), RB + 52)))
    R('R', 'M0 672L200 672C392 672 392 306 200 306L0 306M196 306L386 52', [pawn(0, C, 0)], right=24)
    R('S', ess(400, B, T), left=RB, right=RB)
    R('T', 'M0 672L436 672', [pawn(218, C, 0)], 22, 22)
    R('U', 'M0 672L0 262C0 124 86 52 212 52C338 52 424 124 424 262L424 672')
    R('V', 'M0 672L214 64Q226 40 238 64L452 672', left=22, right=22)
    R('W', 'M0 672L154 52L320 540L486 52L640 672', left=22, right=22)
    R('X', 'M0 672L420 52M420 672L0 52', left=24, right=24)
    R('Y', 'M0 672L214 340L428 672', [pawn(214, 392, 0)], 20, 20)
    R('Z', 'M14 672L396 672L0 52L410 52', left=30, right=30)
    # ---- small letters: one storey a and g, an l with a tail, so I l 1 never look alike
    bowl = lambda w=372: _ring(w, B, X)[1].transform(1, 0, 0, 1, -RB, 0)
    up = lambda x, top, foot=0: pawn(x + 52, top, foot)
    def low(name, p, w, left, right): G[name] = (round(left + w + right), move(lean(p, name, rise=.012, tip=.022), left))
    low('a', U(bowl(), up(372, x)), 476, RB, SB)
    low('b', U(bowl(), up(0, ASC)), 476, SB, RB)
    R('c', 'M338 404C306 454 262 478 204 478C82 478 0 392 0 265C0 138 82 52 204 52C262 52 306 76 338 126', left=RB, right=26)
    low('d', U(bowl(), up(372, ASC)), 476, RB, SB)
    R('e', 'M8 262L384 262C392 400 312 478 200 478C80 478 0 392 0 265C0 132 86 52 212 52C284 52 334 76 366 124', left=RB, right=RB)
    R('f', 'M268 700C244 712 226 718 204 718C128 718 92 674 92 592L92 52M0 456L236 456', left=24, right=12)
    low('g', U(bowl(), move(line('M372 478L372 26C372 -76 300 -130 194 -130C118 -130 58 -108 18 -62'), 52)), 476, RB, SB)
    R('h', 'M0 296C16 414 92 478 186 478C294 478 348 412 348 296L348 52', [pawn(0, ASC, 0)])
    R('ı', '', [pawn(0, x, 0)]); R('i', '', [pawn(0, x, 0), dot(0, 682, 70)])
    R('ȷ', 'M126 478L126 4C126 -90 78 -130 0 -126', left=8); R('j', 'M126 478L126 4C126 -90 78 -130 0 -126', [dot(126, 682, 70)], 8)
    R('k', 'M312 478L0 216M116 314L330 52', [pawn(0, ASC, 0)], right=24)
    R('l', 'M0 718L0 160C0 78 40 44 108 56', right=22)
    R('m', 'M0 300C14 416 70 478 146 478C234 478 274 416 274 304L274 52M274 304C288 416 344 478 420 478C508 478 548 416 548 304L548 52', [pawn(0, x, 0)])
    R('n', 'M0 296C16 414 92 478 186 478C294 478 348 412 348 296L348 52', [pawn(0, x, 0)])
    G['o'] = _ring(396, B, X)
    low('p', U(bowl(), up(0, x, DESC)), 476, SB, RB)
    low('q', U(bowl(), up(372, x, DESC)), 476, RB, SB)
    R('r', 'M0 290C16 408 98 486 214 474', [pawn(0, x, 0)], right=14)
    R('s', ess(316, B, X), left=32, right=32)
    R('t', 'M106 636L106 176C106 88 146 52 214 52C240 52 260 56 280 66M0 478L262 478', left=22, right=20)
    R('u', 'M0 478L0 234C0 118 60 52 162 52C264 52 332 116 348 234', [pawn(348, x, 0)])
    R('v', 'M0 478L168 64Q180 40 192 64L360 478', left=22, right=22)
    R('w', 'M0 478L126 52L262 400L398 52L524 478', left=22, right=22)
    R('x', 'M0 478L332 52M332 478L0 52', left=24, right=24)
    R('y', 'M0 478L186 66M372 478L122 -130', left=22, right=22)
    R('z', 'M8 478L316 478L0 52L330 52', left=30, right=30)
    # ---- figures, one width so scores and clocks do not jump
    F = 560
    def fig(name, d, p=None):
        p = p or line(d); x0, _, x1, _ = p.bounds; G[name] = (F, move(p, (F - x0 - x1) / 2))
    fig('0', None, _ring(392, B, T)[1])
    fig('1', 'M0 560C70 590 120 626 152 672L152 52')
    fig('2', 'M6 540C26 628 92 672 184 672C296 672 366 610 366 512C366 386 230 268 0 52L386 52')
    fig('3', three(382, B, T))
    fig('4', 'M300 52L300 672L0 214L412 214')
    fig('5', 'M346 672L62 672L36 384C84 426 136 444 192 444C306 444 382 366 382 250C382 130 302 52 180 52C102 52 40 82 0 138')
    six = line('M312 672C120 594 0 430 0 246C0 128 80 52 198 52C318 52 396 128 396 246C396 356 318 430 208 430C112 430 34 370 6 280')
    fig('6', None, six)
    fig('7', 'M0 672L394 672C276 486 190 286 164 52')
    fig('8', None, U(move(_ring(336, 384, T)[1], 32), _ring(400, B, 384)[1]))
    fig('9', None, six.transform(-1, 0, 0, -1, 0, C))
    # ---- marks
    P = 70
    put('.', 140, dot(P, P, P), 44, 44)
    com = lambda: U(dot(P, P, P), line('M84 52Q80 -30 28 -78', 72))
    put(',', 140, com(), 44, 44)
    put(':', 140, U(dot(P, P, P), dot(P, 410, P)), 50, 50)
    put(';', 140, U(com(), dot(P, 410, P)), 50, 50)
    bang = lambda: U(pawn(70, C, 206, 112, -.24), dot(70, P, P + 2))
    put('!', 140, bang(), 56, 56)
    put('¡', 140, bang().transform(-1, 0, 0, -1, 140, x), 56, 56)
    q = lambda: U(move(line('M0 566C30 636 90 672 168 672C274 672 338 616 338 530C338 420 178 420 178 268'), 52), dot(230, P, P + 2))
    put('?', 442, q(), 28, 30)
    put('¿', 442, q().transform(-1, 0, 0, -1, 442, x), 30, 28)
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
    put('/', 380, line('M60 -30L320 744', 96), 6, 6); put('\\', 380, line('M320 -30L60 744', 96), 6, 6)
    put('⁄', 380, bar(40, 0, 340, C, 110), -40, -40)
    put('|', 96, rect(0, -150, 96, C + 60), 70, 70); put('¦', 96, U(rect(0, -150, 96, 260), rect(0, 350, 96, C + 60)), 70, 70)
    put('_', 540, rect(0, -150, 540, -50), 0, 0)
    par = lambda: line('M190 770C20 560 20 120 190 -90', 92)
    put('(', 236, move(par(), -16), 40, 14); put(')', 236, par().transform(-1, 0, 0, 1, 252, 0), 14, 40)
    br = lambda: line('M190 772L52 772L52 -88L190 -88', 92)
    put('[', 240, br(), 56, 14); put(']', 240, br().transform(-1, 0, 0, 1, 240, 0), 14, 56)
    cur = lambda: line('M224 756C130 756 130 700 130 620L130 480C130 390 100 340 46 340C100 340 130 290 130 200L130 60C130 -20 130 -76 224 -76', 88)
    put('{', 270, cur(), 24, 14); put('}', 270, cur().transform(-1, 0, 0, 1, 270, 0), 14, 24)
    tick = lambda: pawn(52, C, C - 240, 104, -.24)
    put("'", 104, tick(), 44, 44); put('"', 290, U(tick(), move(tick(), 186)), 44, 44)
    cq = lambda: U(dot(70, 0, 70), line('M88 -14Q84 -92 34 -138', 68))
    oq = lambda: cq().transform(-1, 0, 0, -1, 140, 0)
    put('’', 140, move(cq(), 0, C - 70), 36, 36); put('‘', 140, move(oq(), 0, C - 172), 36, 36); put('‚', 140, move(cq(), 0, 70), 36, 36)
    put('”', 320, U(move(cq(), 0, C - 70), move(cq(), 180, C - 70)), 36, 36); put('“', 320, U(move(oq(), 0, C - 172), move(oq(), 180, C - 172)), 36, 36)
    put('„', 320, U(move(cq(), 0, 70), move(cq(), 180, 70)), 36, 36)
    ang = lambda dx=0: move(line('M170 440L0 270L170 100', 88), dx + 44)
    put('‹', 258, ang(), 34, 40); put('›', 258, ang().transform(-1, 0, 0, 1, 258, 0), 40, 34)
    dbl = U(ang(), ang(190))
    put('«', 448, dbl, 34, 40); put('»', 448, dbl.transform(-1, 0, 0, 1, 448, 0), 40, 34)
    put('·', 140, dot(70, 330, 70), 50, 50); put('•', 220, dot(110, 330, 110), 50, 50)
    put('…', 580, U(dot(P, P, P), dot(P + 220, P, P), dot(P + 440, P, P)), 44, 44)
    put('*', 320, U(*[line('M160 560L%f %f' % (160 + 118 * math.sin(math.radians(a)), 560 + 118 * math.cos(math.radians(a))), 80) for a in (0, 72, 144, 216, 288)]), 26, 26)
    put('#', 580, move(line('M130 52L190 672M350 52L410 672M0 230L480 230M40 490L520 490', 88), 30), 26, 26)
    zero = move(loop(0, 0, 176, 250, 88), 44, 44)
    put('%', 740, U(move(zero, 0, C - 338), move(zero, 476), line('M250 52L490 672', 88)), 28, 28)
    put('‰', 1040, U(move(zero, 0, C - 338), move(zero, 476), move(zero, 776), line('M250 52L490 672', 88)), 28, 28)
    R('&', 'M486 52L150 440C40 566 110 672 218 672C330 672 390 560 280 470L120 352C-40 230 20 52 200 52C340 52 440 150 474 290', left=RB, right=26)
    put('@', 800, U(move(line('M610 -14C545 -66 470 -90 380 -90C170 -90 40 60 40 290C40 520 190 672 400 672C610 672 748 530 748 330C748 190 690 116 610 116C545 116 520 160 520 230L520 450', 84), 0), move(loop(0, 130, 260, 460, 88), 258)), 34, 34)
    dollar = U(move(line(ess(400, 52, 672)), 52), line('M252 -60L252 784', 88))
    put('$', 504, dollar, 34, 34)
    R('€', 'M470 566C430 634 372 672 305 672C170 672 82 545 82 362C82 179 170 52 305 52C372 52 430 90 470 158M0 436L330 436M0 292L300 292', left=20, right=24)
    R('£', 'M400 566C376 634 326 672 262 672C160 672 104 600 104 500L104 200C104 130 70 80 0 52L410 52M0 340L300 340', left=26, right=26)
    yen = line('M0 672L214 350L428 672M214 350L214 52M50 330L378 330M50 184L378 184', 92)
    put('¥', 520, move(yen, 46), 20, 20)
    G['₩'] = (G['W'][0] + 40, U(move(G['W'][1], 20), line(f"M50 380L{G['W'][0] - 10} 380M50 262L{G['W'][0] - 10} 262", 60)))
    G['¢'] = (G['c'][0], U(G['c'][1], line('M300 -20L300 100M300 430L300 550', 84)))
    put('^', 420, poly((0, 420), (140, C), (280, C), (420, 420), (276, 420), (210, 590), (144, 420)), 30, 30)
    put('~', 470, _tilde(470, 370, 118), 40, 40)
    put('`', 240, poly((0, C + 30), (170, C + 30), (240, C - 130), (120, C - 130)), 40, 40)
    put('°', 290, move(loop(0, 0, 200, 200, 86), 45, C - 243), 34, 34)
    put('¬', 460, U(rect(0, 330, 460, 440), rect(344, 170, 460, 440)), 50, 50)
    put('©', 800, U(ring(0, -20, 800, C + 20, 92, 84, .48, .48), move(D(ring(0, 0, 330, 400, 110, 88, .46, .42), rect(190, 140, 400, 260)), 236, 170)), 30, 30)
    put('®', 800, U(ring(0, -20, 800, C + 20, 92, 84, .48, .48), rect(256, 170, 366, 570), move(ring(0, 0, 300, 250, 110, 78, .44, .46, only='tr br'), 256, 320), poly((380, 340), (490, 340), (580, 170), (450, 170))), 30, 30)
    put('™', 760, U(rect(0, C - 90, 300, C), rect(98, 360, 202, C), rect(350, 360, 446, C), rect(664, 360, 760, C), poly((350, C), (470, C), (555, 560), (640, C), (760, C), (610, 430), (500, 430))), 20, 20)
    sm = lambda n, k=.58, dy=C * .42 + 0: (G[n][0] * k, G[n][1].transform(k * 1.04, 0, 0, k, 0, dy))
    for a, b in zip('¹²³', '123'): G[a] = sm(b)
    G['№'] = (G['N'][0] + 380, U(G['N'][1], move(U(loop(44, 340, 254, 600, 88), line('M44 200L254 200', 84)), G['N'][0])))
    G['ª'] = (330, G['a'][1].transform(.62, 0, 0, .62, 8, 390))
    G['º'] = (330, G['o'][1].transform(.62, 0, 0, .62, 4, 390))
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
    letters_more(R)
    accents()
    G[' '] = (250, Path()); G['\u00a0'] = G[' ']


def _rot(deg):
    a = math.radians(deg); return (math.cos(a), math.sin(a), -math.sin(a), math.cos(a))


def _tilde(w, y, t):
    a = 74
    return stroke([(0, y - 40), ((w * .18, y + a), (w * .32, y + a), (w * .5, y)), ((w * .68, y - a), (w * .82, y - a), (w, y + 40))], t)


def letters_more(R):
    C, x = CAP, XH
    R('Æ', 'M0 52L250 672L690 672M374 672L374 52L700 52M96 238L374 238M374 370L656 370', left=RB, right=34)
    R('Œ', 'M744 672L240 672C95 672 0 545 0 362C0 179 95 52 240 52L752 52M392 672L392 52M392 370L710 370', left=RB, right=34)
    ring_ = move(loop(0, 52, 340, 478), 52); ee = G['e'][1].transform(1, 0, 0, 1, -RB, 0)
    ae = U(ring_, move(ee, 340)); w = ae.bounds[2]
    G['œ'] = (round(w + 2 * RB), move(ae, RB)); G['æ'] = (round(w + 2 * RB), move(U(ae, pawn(392, x, 0)), RB))
    slash = lambda ch, d, w=80: (G[ch][0], U(G[ch][1], line(d, w)))
    G['Ø'] = slash('O', 'M84 -6L600 730'); G['ø'] = slash('o', 'M78 -4L502 534')
    G['Ł'] = (G['L'][0] + 24, U(move(G['L'][1], 24), line('M40 290L286 420', 84)))
    G['ł'] = (G['l'][0] + 30, U(move(G['l'][1], 22), line('M42 330L222 430', 78)))
    G['Đ'] = (G['D'][0] + 20, U(move(G['D'][1], 20), line('M46 362L300 362', 84))); G['Ð'] = G['Đ']
    G['đ'] = (G['d'][0] + 16, U(G['d'][1], line('M300 636L540 636', 74)))
    R('Þ', 'M0 548L200 548C392 548 392 196 200 196L0 196', [pawn(0, C, 0)], right=26)
    G['þ'] = (G['p'][0], U(G['p'][1], pawn(SB + 52, ASC, DESC)))
    R('ð', 'M396 270C396 140 316 52 198 52C80 52 0 130 0 244C0 358 80 430 190 430C290 430 380 370 396 270C410 480 300 640 110 718M120 560L340 690', left=RB, right=RB)
    R('ß', 'M0 52L0 560C0 662 62 718 158 718C250 718 308 668 308 590C308 500 214 480 214 410C214 330 372 330 372 190C372 100 306 52 226 52C200 52 180 56 160 66', right=32)
    R('ẞ', 'M0 52L0 500C0 616 70 672 180 672L380 672L236 430C350 430 420 360 420 246C420 126 336 52 216 52C190 52 168 56 146 66', right=RB)
    G['Ħ'] = (G['H'][0] + 30, U(move(G['H'][1], 15), line(f"M44 540L{G['H'][0] - 14} 540", 80)))
    G['ħ'] = (G['h'][0], U(G['h'][1], line('M42 630L280 630', 74)))
    R('Ŋ', 'M0 52L0 672L424 60M424 672L424 0C424 -90 370 -130 280 -118')
    R('ŋ', 'M0 296C16 414 92 478 186 478C294 478 348 412 348 296L348 10C348 -84 300 -130 214 -120', [pawn(0, x, 0)])
    G['Ŧ'] = (G['T'][0], U(G['T'][1], line(f"M130 350L{G['T'][0] - 130} 350", 84)))
    G['ŧ'] = (G['t'][0], U(G['t'][1], line('M50 290L286 290', 74)))
    R('ĸ', 'M312 478L0 206M112 300L330 52', [pawn(0, x, 0)], right=24)
    R('ſ', 'M210 700C186 712 168 718 146 718C44 718 0 674 0 592L0 52', right=0)


# marks over and under, centred on x = 0; y = 0 is the letter's top (or the baseline for those below)
def _marks(big):
    y = 40 if big else 52; q = 34; v = y + q; t = 2 * q          # y = the ink's lowest point, q = half the marks' pen
    ln = lambda d: line(d, t)
    return {
        0x300: ln(f'M-70 {v + 96}L44 {v}'), 0x301: ln(f'M70 {v + 96}L-44 {v}'),
        0x302: ln(f'M-104 {v}L0 {v + 92}L104 {v}'), 0x30c: ln(f'M-104 {v + 92}L0 {v}L104 {v + 92}'),
        0x303: ln(f'M-122 {v + 8}C-90 {v + 84} -44 {v + 74} 0 {v + 36}S90 {v - 6} 122 {v + 66}'),
        0x308: U(dot(-98, y + 56, 56), dot(98, y + 56, 56)), 0x307: dot(0, y + 66, 66),
        0x30a: loop(-62, v - 6, 62, v + 112, 62),
        0x306: ln(f'M-108 {v + 84}C-92 {v - 26} 92 {v - 26} 108 {v + 84}'), 0x304: ln(f'M-108 {v + 24}L108 {v + 24}'),
        0x30b: ln(f'M-30 {v + 96}L-112 {v}M126 {v + 96}L44 {v}'),
        0x327: ln('M6 20L-6 -62C96 -58 96 -164 -10 -164C-44 -164 -66 -156 -84 -142'),
        0x326: line('M20 -78Q20 -140 -36 -178', 72), 0x328: ln('M34 34C-50 -40 -50 -160 62 -152'), 0x31b: ln('M0 0Q80 20 70 110'),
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
        w, p = G[b]; G[ch] = (w + 90, U(p, dot(w - (120 if b == 'L' else -4), 370, 66)))
    G['ŉ'] = (G['n'][0] + 130, U(G['’'][1].transform(.9, 0, 0, .9, -10, 70), G['n'][1].transform(1, 0, 0, 1, 130, 0)))
    G['Ĳ'] = (G['I'][0] + G['J'][0], U(G['I'][1], G['J'][1].transform(1, 0, 0, 1, G['I'][0], 0)))
    G['ĳ'] = (G['i'][0] + G['j'][0], U(G['i'][1], G['j'][1].transform(1, 0, 0, 1, G['i'][0], 0)))


def compose(ch, b, mark, caps=None, low=None):
    caps, low = caps or _marks(True), low or _marks(False)
    up = b.isupper(); src = {'i': 'ı', 'j': 'ȷ', 'і': 'ı'}.get(b, b) if mark not in (0x328, 0x327, 0x326) else b
    w, p = G[src]; x0, y0, x1, y1 = p.bounds; cx = (x0 + x1) / 2
    marks = caps if up else low
    if mark == 0x312: q = move(line('M30 90Q-24 130 -14 190', 68), cx, XH + 12)
    elif mark == 0x30c and b in 'dltL':
        q = move(line(f'M50 {ASC - 40}Q54 {ASC - 120} 20 {ASC - 170}', 72), x1 + (24 if b != 'L' else -150), 0)
        G[ch] = (w + (110 if b != 'L' else 0), U(p, q)); return
    elif mark in (0x327, 0x326): q = move(marks[mark], cx + (0 if b not in 'Cc' else 20), 0)
    elif mark == 0x328: q = move(marks[mark], x1 - (130 if b in 'AaUuEe' else (x1 - x0) / 2 + 40), 0)
    else:
        top = CAP if up else (XH if src != 'h' and b not in 'hl' else ASC - 14)
        k = .9 if up else 1
        wide = .9 if up or src in 'ıȷ' else 1
        q = marks[mark].transform(wide, 0, 0, k, cx + (0 if src != 'ȷ' else (x1 - cx) - 54), top - (0 if not up else 6))
    G[ch] = (w, U(p, q))
