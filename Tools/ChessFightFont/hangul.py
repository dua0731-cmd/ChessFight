"""All 11,172 modern Hangul syllables, written with one round pen and set anew for the room each jamo gets."""
from draw import *

L = 'ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ'
V = 'ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ'
T = ['', 'ㄱ', 'ㄲ', 'ㄱㅅ', 'ㄴ', 'ㄴㅈ', 'ㄴㅎ', 'ㄷ', 'ㄹ', 'ㄹㄱ', 'ㄹㅁ', 'ㄹㅂ', 'ㄹㅅ', 'ㄹㅌ', 'ㄹㅍ', 'ㄹㅎ', 'ㅁ', 'ㅂ', 'ㅂㅅ', 'ㅅ', 'ㅆ', 'ㅇ', 'ㅈ', 'ㅊ', 'ㅋ', 'ㅌ', 'ㅍ', 'ㅎ']
DOUBLE = {'ㄲ': 'ㄱㄱ', 'ㄸ': 'ㄷㄷ', 'ㅃ': 'ㅂㅂ', 'ㅆ': 'ㅅㅅ', 'ㅉ': 'ㅈㅈ'}
MIXED = {'ㅘ': ('ㅗ', 'ㅏ'), 'ㅙ': ('ㅗ', 'ㅐ'), 'ㅚ': ('ㅗ', 'ㅣ'), 'ㅝ': ('ㅜ', 'ㅓ'), 'ㅞ': ('ㅜ', 'ㅔ'), 'ㅟ': ('ㅜ', 'ㅣ'), 'ㅢ': ('ㅡ', 'ㅣ')}
FLAT = 'ㅗㅛㅜㅠㅡ'
W, Y0, Y1, SIDE = 772, -30, 786, 42           # the ink's square; ADV = its width with the bearings
ADV = W + 2 * SIDE
FULL = 122                                    # the pen where there is room
GAP = 44                                      # white between two jamo
WHITE, LEAST = .92, .62                       # white between two strokes in pens: wanted, and in a crowded syllable

# strokes stacked in a letter (its height need) and side by side (its width need)
BARS = {'ㄱ': 1.7, 'ㄴ': 1.7, 'ㄷ': 2, 'ㄹ': 3, 'ㅁ': 2.2, 'ㅂ': 2.9, 'ㅅ': 2.3, 'ㅇ': 2.3, 'ㅈ': 2.7, 'ㅊ': 3.5, 'ㅋ': 2.7, 'ㅌ': 3, 'ㅍ': 2.2, 'ㅎ': 4.7}
STEMS = {'ㄱ': 1.8, 'ㄴ': 1.8, 'ㄷ': 1.8, 'ㄹ': 2, 'ㅁ': 2, 'ㅂ': 2, 'ㅅ': 2.3, 'ㅇ': 2, 'ㅈ': 2.4, 'ㅊ': 2.4, 'ㅋ': 1.8, 'ㅌ': 1.8, 'ㅍ': 2.6, 'ㅎ': 2.2}
VBARS = {'ㅗ': 1.9, 'ㅛ': 1.9, 'ㅜ': 1.9, 'ㅠ': 1.9, 'ㅡ': 1}


def parts(j): return j if len(j) > 1 else DOUBLE.get(j, j)
def bars(j): return max(BARS[c] for c in parts(j)) if j else 0
def need(n, white=WHITE): return n + (n - 1) * white if n else 0


def cons(c, x0, y0, x1, y1, w, sweep=False):
    """One consonant whose ink fills the box. sweep: ㄱ ㅋ before an upright vowel swing their leg to the left."""
    if c == 'ㅎ': w = min(w, (y1 - y0 - 36) / 5)                  # its ring must stay open
    q = w / 2; x0 += q; x1 -= q; y0 += q; y1 -= q                 # the pen's centre line
    a, t = x1 - x0, y1 - y0; cx = (x0 + x1) / 2; r = min(120, a * .30, t * .42)
    if c in 'ㄱㅋ':
        if sweep:
            leg = f'M{x0} {y1}L{x1 - r} {y1}C{x1 - r * .3} {y1} {x1} {y1 - r * .3} {x1 - 4} {y1 - r}C{x1 - a * .10} {y0 + t * .42} {x1 - a * .42} {y0 + t * .16} {x0 + a * .10} {y0}'
            p = line(leg, w); m = y1 - max(w * 1.75, t * .40); e = x1 - a * .10
        else: p = bend([(x0, y1), (x1, y1), (x1 - min(16, a * .05), y0)], r, w); m = y1 - max(w * 1.55, t * .47); e = x1 - 4
        return p if c == 'ㄱ' else U(p, line(f'M{x0 + 6} {m}L{e} {m}', w))
    if c == 'ㄴ': return bend([(x0, y1), (x0, y0), (x1, y0)], r, w)
    if c in 'ㄷㅌ':
        p = U(bend([(x0, y1), (x0, y0), (x1, y0)], r * .9, w), line(f'M{x0} {y1}L{x1 - 8} {y1}', w))
        return p if c == 'ㄷ' else U(p, line(f'M{x0} {(y0 + y1) / 2}L{x1 - 14} {(y0 + y1) / 2}', w))
    if c == 'ㄹ':
        m = (y0 + y1) / 2; return bend([(x0, y1), (x1, y1), (x1, m), (x0, m), (x0, y0), (x1, y0)], min(r, t * .22), w)
    if c == 'ㅁ': return bend([(x0, y0), (x0, y1), (x1, y1), (x1, y0)], r * .42, w, True)      # squarer than ㅇ, never taken for it
    if c == 'ㅂ':
        m = y0 + max(t * .48, min(w * 1.5, t * .60)); return U(bend([(x0, y1), (x0, y0), (x1, y0), (x1, y1)], r * .8, w), line(f'M{x0} {m}L{x1} {m}', w))
    if c == 'ㅍ':
        d = a * .24; return U(line(f'M{x0} {y1}L{x1} {y1}M{x0} {y0}L{x1} {y0}', w), line(f'M{x0 + d} {y1}L{x0 + d + 6} {y0}M{x1 - d} {y1}L{x1 - d - 6} {y0}', w))
    if c == 'ㅇ': return loop(x0, y0, x1, y1, w)
    if c == 'ㅅ': return skirt(x0, y0, x1, y1, w)
    if c == 'ㅈ':
        n = a * .05; return U(line(f'M{x0 + n} {y1}L{x1 - n} {y1}', w), skirt(x0, y0, x1, y1, w))
    if c in 'ㅊㅎ':       # their tick is the pawn's head: a ball that floats over the bar
        b = min(w * .68, t * .12 + w * .10); g = max(13, w * .22); top = y1 + q
        p = dot(cx, top - b, b); top -= 2 * b + g
        if c == 'ㅊ': return U(p, cons('ㅈ', x0 - q, y0 - q, x1 + q, top, w))
        g = max(14, w * .26); o = a * .05
        return U(p, line(f'M{x0} {top - q}L{x1} {top - q}', w), loop(x0 + o, y0, x1 - o, top - w - g - q, w))
    raise KeyError(c)


def skirt(x0, y0, x1, y1, w):
    """ㅅ: a pawn's skirt, the left leg from the neck, the right one leaving it on the way."""
    a, t = x1 - x0, y1 - y0; c = x0 + a * .5; f = y1 - t * .34
    return line(f'M{c} {y1}C{c} {y1 - t * .45} {c - a * .20} {y0 + t * .20} {x0} {y0}M{c - a * .015} {f}C{c + a * .07} {f - t * .28} {c + a * .27} {y0 + t * .14} {x1} {y0}', w)


def cluster(j, x0, y0, x1, y1, w, sweep=False):
    """A consonant, a double one or a cluster of two, side by side."""
    p = parts(j); room = x1 - x0
    if len(p) == 1: return cons(p, x0, y0, x1, y1, min(w, room / need(STEMS[p]), (y1 - y0) / need(BARS[p], LEAST)), sweep)
    g = max(24, w * .42); a, b = need(STEMS[p[0]]) + .5, need(STEMS[p[1]]) + .5
    m = x0 + (room - g) * a / (a + b)
    w = min(w, (m - x0) / (a - .5), (x1 - m - g) / (b - .5), (y1 - y0) / need(bars(j), LEAST))
    return U(cons(p[0], x0, y0, m, y1, w, sweep and p == 'ㄱㄱ'), cons(p[1], m + g, y0, x1, y1, w, sweep and p == 'ㄱㄱ'))


def upright(j, x1, y0, y1, w, tight=1.0, at=None):
    """An upright vowel standing against x1: its left edge, and its path. at = height of a lone tick."""
    q = w / 2; tick = 128 * tight; c = y0 + (y1 - y0) * .5 if at is None else at
    two = j in 'ㅑㅒㅕㅖ'; d = max(w * .95, (y1 - y0) * .125); ys = [c + d, c - d] if two else [c]
    ticks = lambda a, b: [line(f'M{a} {y}L{b} {y}', w) for y in ys]
    if j == 'ㅣ': return x1 - w - 6, pawn(x1 - q - 6, y1, y0, w)
    if j in 'ㅏㅑ': s = x1 - tick - q; return s - q, U(pawn(s, y1, y0, w), *ticks(s, x1 - q))
    if j in 'ㅓㅕ': s = x1 - q - 6; return s - tick - q, U(pawn(s, y1, y0, w), *ticks(s - tick, s))
    b = x1 - q - 6
    if j in 'ㅐㅒ': a = b - max(w * 1.8, 150 * tight); return a - q, U(pawn(a, y1 - 16, y0 + 24, w), pawn(b, y1, y0, w), *ticks(a, b))
    a = b - max(w * 1.6, 136 * tight); tick = 108 * tight
    return a - tick - q, U(pawn(a, y1 - 16, y0 + 24, w), pawn(b, y1, y0, w), *ticks(a - tick, a))


def level(j, x0, y0, x1, y1, w):
    """A lying vowel: its bar and what stands on it or hangs from it."""
    q = w / 2; cx = (x0 + x1) / 2; up = j in 'ㅗㅛ'
    if j == 'ㅡ': return line(f'M{x0 + q} {(y0 + y1) / 2}L{x1 - q} {(y0 + y1) / 2}', w)
    b, e = (y0 + q, y1 - q) if up else (y1 - q, y0 + q)
    p = line(f'M{x0 + q} {b}L{x1 - q} {b}', w)
    d = 0 if j in 'ㅗㅜ' else max((x1 - x0) * .15, w * 1.0)
    b += w * (.22 if up else -.22)                       # its end stays inside the bar, which arches
    return U(p, *[line(f'M{cx + m} {b}L{cx + m} {e}', w) for m in sorted({-d, d})])


def syllable(l, v, t):
    """Each jamo leans its own way, the same jamo differently from syllable to syllable."""
    y0, y1 = Y0, Y1; key = l + v + t; H = y1 - y0; out = []; nl, nt = bars(l), bars(t)
    flat = v if v in FLAT else MIXED[v][0] if v in MIXED else None
    tall = None if v in FLAT else MIXED[v][1] if v in MIXED else v
    nv = VBARS[flat] if flat else 0
    if v in 'ㅝㅞ': nv = 2.7
    gap = GAP * (.72 if flat and t else 1)
    gaps = (gap if flat else 0) + (gap if t else 0)
    white = WHITE
    while True:          # a crowded syllable gives up white before its pen gets thin
        tiers = [need(n, white) for n in (nl, nv, nt)]; unit = (H - gaps) / sum(tiers)
        if unit >= 104 or white <= LEAST: break
        white -= .04
    w = min(FULL if not t else 115, unit)      # with a final, never far from the crowded ones beside it
    many = len(parts(l)) > 1
    if tall in ('ㅐ', 'ㅒ', 'ㅔ', 'ㅖ'): w = min(w, 102 if not flat else 92)
    if many and tall: w = min(w, 96)
    if flat and tall: w = min(w, 104)
    if unit > w:         # room to spare: the consonants take it, the lying vowel a little
        hv = tiers[1] * w * (1.12 if flat != 'ㅡ' else 1) if flat else 0
        rest = H - gaps - hv; a, b = tiers[0] + 1.1, (tiers[2] + 1.1 if t else 0)
        hl = rest * a / (a + b); ht = rest - hl
    else: hl, hv, ht = (n * unit for n in tiers)
    if t and not flat:   # the upright vowels want height above the final
        ht = min(ht, H * (.48 if 'ㅎ' in t else .44)); hl = H - gaps - ht
        w = min(w, 1.3 * ht / need(nt, LEAST), 1.3 * hl / need(nl, LEAST))
    if not t and flat and not tall: hl = min(hl, 470); 
    yl0 = y1 - hl
    split = ht + gap if t else 0
    if tall:
        tight = (.80 if flat else .86 if many or tall in 'ㅐㅒㅔㅖ' else 1) * (.94 if t else 1)
        if flat:
            fy1 = yl0 - gap; fy0 = fy1 - hv
            at = None
            if tall in 'ㅓㅔ': at = fy0 + w * .5 + 2          # ㅝ ㅞ: the tick lies under the bar of ㅜ, beside its leg
            edge, p = upright(tall, W, y0 + split, y1, w, tight, at); out.append(p)
            right = edge - 34
            if at is not None:
                stem = edge + (108 if tall == 'ㅔ' else 128) * tight
                right = stem - 26
                out.append(U(line(f'M{w / 2} {fy1 - w / 2}L{right - w / 2} {fy1 - w / 2}', w), line(f'M{(edge - 26) * .5} {fy1 - w / 2}L{(edge - 26) * .5} {fy0 + w / 2}', w)))
            else: out.append(level(flat, 0, fy0, right, fy1, w))
            i = 22 if l != 'ㅇ' else 60
            lo = max(yl0, y1 - (right - 2 * i) * 1.12) if l == 'ㅇ' else yl0      # a round ㅇ, not an egg
            out.append(cluster(l, i, (lo + yl0) / 2, right - i, y1 - 6 - (lo - yl0) / 2, w))
        else:
            edge, p = upright(tall, W, y0 + split, y1, w, tight); out.append(p)
            g = 32 if tall in 'ㅓㅕㅔㅖ' else 46
            if t: lo, hi = yl0, y1 - 8
            else: k = {'ㅇ': 125, 'ㅁ': 125, 'ㄴ': 110, 'ㄷ': 105, 'ㄹ': 85, 'ㅂ': 85, 'ㅌ': 85, 'ㅍ': 105, 'ㄸ': 105, 'ㅃ': 100}.get(l, 70); lo, hi = y0 + k, y1 - k * .78
            out.append(cluster(l, 0, lo, edge - g, hi, w, sweep=not t or hi - lo > 300 and l != 'ㅋ'))
    else:
        side = {'ㅇ': 160, 'ㅎ': 130, 'ㅁ': 110, 'ㅂ': 110, 'ㄱ': 90, 'ㄴ': 90, 'ㄷ': 90, 'ㄹ': 90, 'ㅋ': 90, 'ㅌ': 90, 'ㅅ': 70, 'ㅈ': 70, 'ㅊ': 70, 'ㅍ': 60}.get(l, 30)
        fy1 = yl0 - gap; fy0 = fy1 - hv
        if not t: fy0 = max(y0 + 14, fy1 - 330) if flat != 'ㅡ' else y0 + 90
        if flat == 'ㅡ': fy1 = fy0 + w if not t else fy1; 
        if not t and flat == 'ㅡ': yl0 = max(yl0, fy1 + 80)
        out += [cluster(l, side, yl0, W - side, y1, w), level(flat, 0, fy0, W, fy1, w)]
    if t:
        side = 20 if len(parts(t)) > 1 else {'ㅇ': 160, 'ㅎ': 120, 'ㅅ': 70, 'ㅈ': 70, 'ㅊ': 70, 'ㅍ': 60}.get(t, 95)
        x0, x1 = (side + 22, W - 6) if tall and len(parts(t)) == 1 and t not in 'ㅇㅎㅅㅈㅊ' else (side + 40, W - side + 40) if tall and len(parts(t)) == 1 else (side, W - (side if not tall else 0))
        out.append(cluster(t, x0, y0, x1, y0 + ht, w))
    return U(*[lean(p, key, i) for i, p in enumerate(out)])


def split(ch):
    k = ord(ch) - 0xAC00
    return L[k // 588], V[k % 588 // 28], T[k % 28]


def glyph(ch):
    """(advance, path) of a syllable or a lone jamo of the ㄱ..ㅣ block."""
    if '가' <= ch <= '힣': return ADV, syllable(*split(ch)).transform(1, 0, 0, 1, SIDE, 0)
    if ch in V:
        if ch in FLAT: p = level(ch, 0, 220, W, 220 + (FULL if ch == 'ㅡ' else 330), FULL)
        elif ch in MIXED:
            f, u = MIXED[ch]; w = 86; e, q = upright(u, W, Y0, Y1, w, .8, 260 if u in 'ㅓㅔ' else None)
            if u in 'ㅓㅔ':
                r = e + (108 if u == 'ㅔ' else 128) * .8 - 26
                p = U(q, line(f'M{w / 2} 430L{r - w / 2} 430M{(e - 26) / 2} 430L{(e - 26) / 2} 180', w))
            else: p = U(q, level(f, 0, 200, e - 34, 200 + (w if f == 'ㅡ' else 280), w))
        else: e, q = upright(ch, W, Y0, Y1, FULL); p = q.transform(1, 0, 0, 1, -e / 2, 0)
        return ADV, p.transform(1, 0, 0, 1, SIDE, 0)
    names = {'ㄳ': 'ㄱㅅ', 'ㄵ': 'ㄴㅈ', 'ㄶ': 'ㄴㅎ', 'ㄺ': 'ㄹㄱ', 'ㄻ': 'ㄹㅁ', 'ㄼ': 'ㄹㅂ', 'ㄽ': 'ㄹㅅ', 'ㄾ': 'ㄹㅌ', 'ㄿ': 'ㄹㅍ', 'ㅀ': 'ㄹㅎ', 'ㅄ': 'ㅂㅅ'}
    return ADV, cluster(names.get(ch, ch), 60, 60, W - 60, 720, FULL).transform(1, 0, 0, 1, SIDE, 0)
