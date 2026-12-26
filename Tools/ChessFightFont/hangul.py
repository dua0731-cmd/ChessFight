"""All 11,172 modern Hangul syllables, set from jamo that are redrawn for the room they get in each syllable."""
from draw import *

L = 'ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ'
V = 'ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ'
T = ['', 'ㄱ', 'ㄲ', 'ㄱㅅ', 'ㄴ', 'ㄴㅈ', 'ㄴㅎ', 'ㄷ', 'ㄹ', 'ㄹㄱ', 'ㄹㅁ', 'ㄹㅂ', 'ㄹㅅ', 'ㄹㅌ', 'ㄹㅍ', 'ㄹㅎ', 'ㅁ', 'ㅂ', 'ㅂㅅ', 'ㅅ', 'ㅆ', 'ㅇ', 'ㅈ', 'ㅊ', 'ㅋ', 'ㅌ', 'ㅍ', 'ㅎ']
DOUBLE = {'ㄲ': 'ㄱㄱ', 'ㄸ': 'ㄷㄷ', 'ㅃ': 'ㅂㅂ', 'ㅆ': 'ㅅㅅ', 'ㅉ': 'ㅈㅈ'}
MIXED = {'ㅘ': ('ㅗ', 'ㅏ'), 'ㅙ': ('ㅗ', 'ㅐ'), 'ㅚ': ('ㅗ', 'ㅣ'), 'ㅝ': ('ㅜ', 'ㅓ'), 'ㅞ': ('ㅜ', 'ㅔ'), 'ㅟ': ('ㅜ', 'ㅣ'), 'ㅢ': ('ㅡ', 'ㅣ')}
FLAT = 'ㅗㅛㅜㅠㅡ'
W, Y0, Y1, SIDE = 768, -16, 782, 38          # the square; ADV = its width with the bearings
ADV = W + 2 * SIDE
VM, HM = 178, 146                             # the heaviest stem and bar
GAP = 40

# bars stacked in a letter (its height need) and stems side by side (its width need)
BARS = {'ㄱ': 1.35, 'ㄴ': 1.35, 'ㄷ': 2, 'ㄹ': 3, 'ㅁ': 2, 'ㅂ': 2.25, 'ㅅ': 1.9, 'ㅇ': 2, 'ㅈ': 2.65, 'ㅊ': 3.3, 'ㅋ': 2.1, 'ㅌ': 3, 'ㅍ': 2.1, 'ㅎ': 3.7}
STEMS = {'ㄱ': 1.45, 'ㄴ': 1.45, 'ㄷ': 1.5, 'ㄹ': 2, 'ㅁ': 2, 'ㅂ': 2, 'ㅅ': 2, 'ㅇ': 2, 'ㅈ': 2, 'ㅊ': 2, 'ㅋ': 1.5, 'ㅌ': 1.5, 'ㅍ': 2.3, 'ㅎ': 2}
VBARS = {'ㅗ': 1.7, 'ㅛ': 1.7, 'ㅜ': 1.7, 'ㅠ': 1.7, 'ㅡ': 1}


def parts(j): return DOUBLE.get(j, j)
def bars(j): return max(BARS[c] for c in parts(j)) if j else 0
def fit(room, n, most, white=.68): return min(most, room / (n + (n - 1) * white))


def cons(c, x0, y0, x1, y1, v, h, sweep=False):
    """One consonant filling its box. sweep: ㄱ ㅋ before an upright vowel lean their leg to the left."""
    w, t = x1 - x0, y1 - y0; cx = (x0 + x1) / 2; r = rect
    def leg(top):
        if sweep and t > 330:
            d = min(w * .34, 150)
            return poly((x1 - v, top), (x1, top), (x1, y1 - h - t * .12), (x1 - d + v * .10, y0), (x1 - d - v * .96, y0), (x1 - v, y1 - h - t * .14))
        return r(x1 - v, y0, x1, top)
    if c == 'ㄱ': return U(r(x0, y1 - h, x1, y1), leg(y1))
    if c == 'ㅋ':
        b = min(h, t / 2.75); m = y1 - b * 2 - max(b * .5, (t - 2 * b) * .30)
        lean = min(w * .34, 150) * .3 if sweep and t > 330 else 0
        return U(r(x0, y1 - b, x1, y1), leg(y1), r(x0, m, x1 - v * .5 - lean, m + b * .96))
    if c == 'ㄴ': return U(r(x0, y0, x0 + v, y1), r(x0, y0, x1, y0 + h))
    if c == 'ㄷ': return U(r(x0, y0, x0 + v, y1), r(x0, y0, x1, y0 + h), r(x0, y1 - h, x1, y1))
    if c == 'ㅌ':
        m = (y0 + y1) / 2 - h / 2
        return U(r(x0, y0, x0 + v, y1), r(x0, y0, x1, y0 + h), r(x0, y1 - h, x1, y1), r(x0, m, x1 - w * .03, m + h))
    if c == 'ㄹ':
        m = (y0 + y1) / 2 - h / 2
        return U(r(x0, y1 - h, x1, y1), r(x1 - v, m, x1, y1), r(x0, m, x1, m + h), r(x0, y0, x0 + v, m + h), r(x0, y0, x1, y0 + h))
    if c == 'ㅁ': return D(r(x0, y0, x1, y1), r(x0 + v, y0 + h, x1 - v, y1 - h))
    if c == 'ㅂ':
        b = min(h, t / 2.95); under = max(b * .46, (t - 2 * b) * .40)
        return U(r(x0, y0, x0 + v, y1), r(x1 - v, y0, x1, y1), r(x0, y0, x1, y0 + b), r(x0, y0 + b + under, x1, y0 + 2 * b + under))
    if c == 'ㅍ':
        d = w * .15; vv = min(v, w * .235)
        return U(r(x0, y1 - h, x1, y1), r(x0, y0, x1, y0 + h), r(x0 + d, y0, x0 + d + vv, y1), r(x1 - d - vv, y0, x1 - d, y1))
    if c == 'ㅇ':
        return ring(x0, y0, x1, y1, min(v, w * .36), min(h, t * .36), .5, .5)
    if c == 'ㅅ': return siot(x0, y0, x1, y1, v, h)
    if c == 'ㅈ':
        return U(r(x0 + w * .03, y1 - h, x1 - w * .03, y1), siot(x0, y0, x1, y1 - h * .55, v, h))
    if c in 'ㅊㅎ':
        k = min(h * .92, t * .19); tick = r(cx - min(v * .62, w * .24), y1 - k - 3, cx + min(v * .62, w * .24), y1)
        if c == 'ㅊ': return U(tick, cons('ㅈ', x0, y0, x1, y1 - k, v, h))
        g = max(16, h * .22); b = y1 - k - h
        return U(tick, r(x0, b, x1, b + h), cons('ㅇ', x0 + w * .05, y0, x1 - w * .05, b - g, v, h))
    raise KeyError(c)


def siot(x0, y0, x1, y1, v, h):
    """ㅅ: two legs from one neck, like a pawn's skirt."""
    w, t = x1 - x0, y1 - y0; cx = (x0 + x1) / 2
    k = min(v * .98, w * (.36 if w > 330 else .43), t * .60)
    a = stroke([(cx, y1 + 20), (cx, y1 - t * .10), ((cx, y1 - t * .52), (cx - w * .20, y0 + t * .26), (x0 - w * .02 + k * .16, y0 + k * .30))], k)
    b = a.transform(-1, 0, 0, 1, 2 * cx, 0)
    return I(U(a, b), rect(x0 - 6, y0, x1 + 6, y1))


def cluster(j, x0, y0, x1, y1, v, h, sweep=False):
    """A consonant, a double one or a cluster of two, side by side."""
    p = parts(j)
    if len(p) == 1: return cons(p, x0, y0, x1, y1, fit(x1 - x0, STEMS[p], v, .66), h, sweep)
    g = 24 if sweep else 30; w = x1 - x0 - g
    a, b = STEMS[p[0]] + .4, STEMS[p[1]] + .4
    m = x0 + w * a / (a + b)
    va, vb = fit(m - x0, STEMS[p[0]], v, .58), fit(x1 - m - g, STEMS[p[1]], v, .58)
    vv = min(va, vb) * 1.12
    return U(cons(p[0], x0, y0, m, y1, min(va, vv), h, sweep and p == 'ㄱㄱ' and False), cons(p[1], m + g, y0, x1, y1, min(vb, vv), h))


def upright(j, x1, y0, y1, vm, h, narrow=1.0):
    """An upright vowel standing against x1. Returns its left edge at the consonant's height, and its path."""
    ts = 1 if j in 'ㅏㅓㅐㅔ' else 2
    tick = 104 * narrow; H = min(h, 132)
    c = y0 + (y1 - y0) * (.50)
    ys = [c] if ts == 1 else [c + (y1 - y0) * .155 + H * .1, c - (y1 - y0) * .155 - H * .1]
    th = H if ts == 1 else min(H, (y1 - y0) * .20)
    marks = lambda a, b: [rect(a, y - th / 2, b, y + th / 2) for y in ys]
    if j == 'ㅣ': return x1 - vm, rect(x1 - vm, y0, x1, y1)
    if j in 'ㅏㅑ': return x1 - tick - vm, U(rect(x1 - tick - vm, y0, x1 - tick, y1), *marks(x1 - tick - 20, x1))
    if j in 'ㅓㅕ': return x1 - vm - tick, U(rect(x1 - vm, y0, x1, y1), *marks(x1 - vm - tick, x1 - vm + 20))
    v = vm * (.80 if narrow == 1 else .84); gap = 58 * narrow
    if j in 'ㅐㅒ':
        a = x1 - 2 * v - gap
        return a, U(rect(a, y0 + 14, a + v, y1 - 8), rect(x1 - v, y0, x1, y1), *marks(a + v - 20, x1 - v + 20))
    a = x1 - 2 * v - gap * .62; tick = 92 * narrow
    return a - tick, U(rect(a, y0 + 14, a + v, y1 - 8), rect(x1 - v, y0, x1, y1), *marks(a - tick, a + 20))


def level(j, x0, y0, x1, y1, v, h):
    """A lying vowel: its bar and what stands on it or hangs from it."""
    w = x1 - x0; cx = (x0 + x1) / 2
    if j == 'ㅡ': return rect(x0, y0, x1, y0 + h)
    up = j in 'ㅗㅛ'
    bar_ = rect(x0, y0, x1, y0 + h) if up else rect(x0, y1 - h, x1, y1)
    a, b = (y0 + h - 10, y1) if up else (y0, y1 - h + 10)
    if j in 'ㅗㅜ': return U(bar_, rect(cx - v / 2, a, cx + v / 2, b))
    vv = min(v, w * .24); d = w * .20
    return U(bar_, rect(cx - d - vv / 2, a, cx - d + vv / 2, b), rect(cx + d - vv / 2, a, cx + d + vv / 2, b))


def syllable(l, v, t):
    y0, y1 = Y0, Y1; H = y1 - y0; out = []
    nl, nt = bars(l), (max(BARS[c] for c in T_parts(t)) if t else 0)
    flat = v if v in FLAT else MIXED[v][0] if v in MIXED else None
    tall = v if v not in FLAT and v not in MIXED else MIXED[v][1] if v in MIXED else None
    nv = VBARS[flat] if flat else 0
    if v in 'ㅝㅞ': nv = 2.05
    # tiers from the top: consonant, lying vowel, final; each gets height by its bars
    need = lambda n: n + (n - 1) * .68 if n else 0
    tiers = [need(nl), need(nv), need(nt)]
    gaps = (GAP if flat else 0) + (GAP if t else 0)
    if flat == 'ㅗ' or flat == 'ㅛ': gaps -= 6
    unit = (H - gaps) / sum(tiers)
    top_h = min(HM, unit)
    if unit > HM:        # room to spare: the consonants take it, the lying vowel a little
        hv = need(nv) * HM * (1.10 if flat != 'ㅡ' else 1.0) if flat else 0
        rest = H - gaps - hv
        # softened towards even shares
        a, b = tiers[0] + 1.0, (tiers[2] + 1.0 if t else 0)
        hl = rest * a / (a + b); ht = rest - hl
    else:
        hl, hv, ht = (tiers[0] * unit, tiers[1] * unit, tiers[2] * unit)
    if t and not flat:   # the upright vowels want height above the final
        ht = min(ht, H * .455); hl = H - gaps - ht
    h = top_h
    hh = lambda room, n: min(HM, h * 1.16, fit(room, n, HM))
    yl0 = y1 - hl
    split = ht + GAP if t else 0
    if tall:
        crowd = len(parts(l)) > 1 or flat
        narrow = .84 if (len(parts(l)) > 1 or tall in 'ㅐㅒㅔㅖ' and flat) else .92 if tall in 'ㅐㅒㅔㅖ' or flat else 1
        vm = VM * (.94 if narrow == 1 else .84 if narrow < .9 else .90)
        edge, p = upright(tall, W, y0 + split, y1, vm, h, narrow)
        out.append(p)
        if flat:
            sg = 26
            right = edge - sg
            if tall in 'ㅓㅔ':   # ㅝ ㅞ: the tick reaches in under the bar of ㅜ
                right = edge + (92 if tall == 'ㅔ' else 104) * narrow - 34
            out.append(cluster(l, 14, yl0, right - 14, y1, VM * .90, hh(hl, nl)))
            fy0 = yl0 - GAP - hv + (6 if flat == 'ㅗ' else 0); fy1 = yl0 - GAP + (6 if flat == 'ㅗ' else 0)
            if flat == 'ㅡ': fy1 = fy0 + hv
            fv = min(VM * .80, right * .30)
            lh = min(HM * .94, h * 1.05)
            if tall in 'ㅓㅔ':
                under = fy1 - fy0 - lh          # the white below the bar of ㅜ, where the tick goes
                th = min(h * .92, under - max(14, h * .22)); out[0] = mixed_eo(tall, y0 + split, y1, vm, narrow, fy0 + max(0, (under - max(14, h * .22) - th)) + th / 2, th)
            out.append(level(flat, 0, fy0, right, fy1, fv, lh))
        else:
            g = 34 if tall in 'ㅓㅕㅔㅖ' else 42
            ins = 0 if t else (34 if l in 'ㅇㅁㅂㄷㄴㄹㅌㅍ' else 20)
            lo = yl0 + (0 if t else ins)
            hi = y1 - (0 if t else ins * .6)
            if l == 'ㅇ' and not t:
                lo, hi = y0 + 96, y1 - 86
            out.append(cluster(l, 0, lo, edge - g, hi, VM, hh(hi - lo, nl), sweep=not t))
    else:
        side = 46 if l not in 'ㄲㄸㅃㅆㅉ' else 14
        if l == 'ㅇ': side = 130 if not t else 150
        elif l in 'ㅅㅈㅊ': side = 40
        elif l == 'ㅎ': side = 90
        out.append(cluster(l, side, yl0, W - side, y1, VM, hh(hl, nl)))
        fy1 = yl0 - GAP + (6 if flat in 'ㅗㅛ' else 0); fy0 = fy1 - hv
        if not t: fy0 = y0
        lh = min(HM, h * 1.08)
        if flat == 'ㅡ': fy1 = fy0 + lh
        out.append(level(flat, 0, fy0, W, fy1, VM * .96, lh))
    if t:
        side = 24 if len(T_parts(t)) == 1 else 4
        if t == 'ㅇ': side = 118
        elif t == 'ㅎ': side = 80
        x1 = W - (0 if tall else side)
        x0 = side + (34 if tall and len(T_parts(t)) == 1 and t != 'ㅇ' else 0)
        if t == 'ㅇ' and tall: x0, x1 = 150, W - 20
        out.append(cluster(t if len(t) == 1 else t, x0, y0, x1, y0 + ht, VM, hh(ht, nt)))
    return U(*out)


def mixed_eo(j, y0, y1, vm, narrow, y, th):
    """ㅓ ㅔ beside ㅜ: their tick sits under its bar, right of the hanging stem."""
    tick = (104 if j == 'ㅓ' else 92) * narrow
    if j == 'ㅓ': return U(rect(W - vm, y0, W, y1), rect(W - vm - tick - 30, y - th / 2, W - vm + 20, y + th / 2))
    v = vm * .84; a = W - 2 * v - 36 * narrow
    return U(rect(a, y0 + 14, a + v, y1 - 8), rect(W - v, y0, W, y1), rect(a - tick - 30, y - th / 2, a + 20, y + th / 2))


def T_parts(t): return DOUBLE.get(t, t)
_parts = parts
def parts(j): return j if len(j) > 1 else DOUBLE.get(j, j)


def split(ch):
    k = ord(ch) - 0xAC00
    return L[k // 588], V[k % 588 // 28], T[k % 28]


def glyph(ch):
    """(advance, path) of a syllable or a lone jamo of the ㄱ..ㅣ block."""
    if '가' <= ch <= '힣': return ADV, syllable(*split(ch)).transform(1, 0, 0, 1, SIDE, 0)
    if ch in V:
        if ch in FLAT: p = level(ch, 0, 200, W, 200 + (HM if ch == 'ㅡ' else 380), VM, HM)
        elif ch in MIXED:
            f, u = MIXED[ch]; e, q = upright(u, W, Y0, Y1, VM * .86, HM, .86)
            if u in 'ㅓㅔ': q = mixed_eo(u, Y0, Y1, VM * .86, .86, 330, 100); e += 60
            p = U(q, level(f, 0, 230, e - 26, 230 + (HM if f == 'ㅡ' else 330), VM * .8, HM * .94))
        else:
            e, q = upright(ch, W, Y0, Y1, VM, HM); p = q.transform(1, 0, 0, 1, -e / 2, 0)
        return ADV, p.transform(1, 0, 0, 1, SIDE, 0)
    names = {'ㄳ': 'ㄱㅅ', 'ㄵ': 'ㄴㅈ', 'ㄶ': 'ㄴㅎ', 'ㄺ': 'ㄹㄱ', 'ㄻ': 'ㄹㅁ', 'ㄼ': 'ㄹㅂ', 'ㄽ': 'ㄹㅅ', 'ㄾ': 'ㄹㅌ', 'ㄿ': 'ㄹㅍ', 'ㅀ': 'ㄹㅎ', 'ㅄ': 'ㅂㅅ'}
    j = names.get(ch, ch)
    n = max(BARS[c] for c in parts(j))
    return ADV, cluster(j, 40, 40, W - 40, 740, VM, fit(700, n, HM)).transform(1, 0, 0, 1, SIDE, 0)
