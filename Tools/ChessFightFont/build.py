#!/usr/bin/env python3
"""Builds the ChessFight typeface: python3 build.py --base <folder of Noto CJK Black files> --out <folder>

KR = every Hangul syllable, Latin, Cyrillic, figures and marks, all drawn in this folder.
SC TC JP = the same Latin, Cyrillic and marks, with the Han and kana of Noto Sans CJK Black (SIL OFL 1.1) reworked
by the same finishing pass (finish.py). See README.md.
"""
import argparse, os, sys, time
from multiprocessing import Pool
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.cu2quPen import Cu2QuPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.feaLib.builder import addOpenTypeFeaturesFromString
import latin, cyrillic, hangul, han
from finish import Style, finish

VERSION = '1.000'
STYLE = Style()
FAMILY = 'ChessFight'
WIDE = ''.join(chr(c) for c in [*range(0x3000, 0x302A), 0x3030, *range(0xFF01, 0xFF5F), *range(0xFFE0, 0xFFE7), 0xA7, 0xB6, 0x2020, 0x2021, 0x203B, 0x2605, 0x2606, 0x2660, 0x2663, 0x2665, 0x2666])
KANA = ''.join(chr(c) for c in range(0x3041, 0x3100) if not 0x3097 <= c <= 0x309A)


def codec(name, lead, trail=range(0x40, 0xFF)):
    out = []
    for a in lead:
        for b in trail:
            try: ch = bytes([a, b]).decode(name)
            except UnicodeDecodeError: continue
            if len(ch) == 1 and '\u4e00' <= ch <= '\u9fff': out.append(ch)
    return ''.join(out)


def sets():
    return {
        'KR': '',
        'SC': codec('gb2312', range(0xB0, 0xF8), range(0xA1, 0xFF)),            # GB 2312, both levels: 6,763
        'TC': codec('big5', range(0xA4, 0xC7)),                                 # Big5 level 1: 5,401
        'JP': codec('shift_jis', [*range(0x88, 0xA0), *range(0xE0, 0xEB)]),     # JIS X 0208, both levels: 6,355
    }


base = None


def start(file):
    global base
    latin.build(); cyrillic.build(); latin.widen()
    base = han.Base(file) if file else None


def outline(path):
    pen = TTGlyphPen(None); path.draw(Cu2QuPen(pen, 0.9, reverse_direction=False))
    return pen.glyph()


def one(ch):
    try:
        if ch in latin.G: adv, p = latin.G[ch]
        elif '가' <= ch <= '힣' or 'ㄱ' <= ch <= 'ㅣ': adv, p = hangul.glyph(ch)
        elif base and ch in base: adv, p = base.glyph(ch)
        else: return ch, None, None
        g = outline(finish(p, STYLE))
        return ch, round(adv), g
    except Exception as e:
        return ch, None, repr(e)


KERN = """
@A = [%(A)s]; @T = [T uni0422]; @V = [V W Y uni0423]; @L = [L Lslash]; @F = [F P uni0420 uni0413];
@o = [a c d e g o q s uni0430 uni0435 uni043E uni0441]; @v = [v w y uni0443]; @dot = [period comma ellipsis];
feature kern {
  pos @A @T -58; pos @A @V -46; pos @T @A -58; pos @V @A -46; pos @L @T -70; pos @L @V -54;
  pos @T @o -62; pos @T @v -40; pos @V @o -28; pos @F @A -44; pos @F @dot -90; pos @T @dot -80; pos @V @dot -70;
  pos @v @dot -48; pos r @dot -52; pos r @o -12; pos @A @v -18;
} kern;
"""


def name(ch):
    from fontTools.agl import UV2AGL
    cp = ord(ch); n = UV2AGL.get(cp)
    return n if n and cp < 0x250 or n and 0x2000 <= cp < 0x2200 else 'uni%04X' % cp if cp < 0x10000 else 'u%05X' % cp


def compile(region, chars, base_file, out, jobs):
    t0 = time.time()
    with Pool(jobs, start, (base_file,)) as pool: made = pool.map(one, chars, chunksize=64)
    bad = [(c, g) for c, a, g in made if isinstance(g, str)]
    none = [c for c, a, g in made if a is None and not isinstance(g, str)]
    if bad: print('FAILED', len(bad), bad[:5]); sys.exit(1)
    if none: print(region, 'not in the base font:', len(none), ''.join(none)[:60])
    glyphs, widths, cmap, order = {}, {}, {}, ['.notdef']
    for ch, adv, g in made:
        if adv is None: continue
        n = name(ch); order.append(n); glyphs[n] = g; widths[n] = adv; cmap[ord(ch)] = n
    from draw import D, rect
    glyphs['.notdef'] = outline(D(rect(60, 0, 560, 740), rect(140, 80, 480, 660))); widths['.notdef'] = 620
    fb = FontBuilder(1000, isTTF=True)
    fb.setupGlyphOrder(order); fb.setupCharacterMap(cmap); fb.setupGlyf(glyphs)
    glyf = fb.font['glyf']
    fb.setupHorizontalMetrics({n: (widths[n], getattr(glyf[n], 'xMin', 0) if glyf[n].numberOfContours else 0) for n in order})
    # the line of Black Han Sans, the face this one takes over from, so no label moves
    fb.setupHorizontalHeader(ascent=790, descent=-210, lineGap=250)
    fb.setupOS2(sTypoAscender=790, sTypoDescender=-210, sTypoLineGap=250, usWinAscent=980, usWinDescent=260, usWeightClass=900,
                sxHeight=latin.XH, sCapHeight=latin.CAP, achVendID='CHFT', fsType=0)
    full = f'{FAMILY} {region}'
    own = region == 'KR'
    fb.setupNameTable(dict(
        familyName={'en': full, 'ko': f'체스파이트체 {region}'}, styleName='Regular', uniqueFontIdentifier=f'{VERSION};ChessFight-{region}',
        fullName={'en': full, 'ko': f'체스파이트체 {region}'}, psName=f'ChessFight-{region}', version=f'Version {VERSION}',
        copyright='Copyright 2026 The ChessFight Team.' + ('' if own else ' Han and kana: Copyright 2014-2021 Adobe (http://www.adobe.com/), with Reserved Font Name \'Source\'; modified.'),
        licenseDescription='Made for the game ChessFight. All glyphs drawn for it.' if own else 'This Font Software is licensed under the SIL Open Font License, Version 1.1.',
        **({} if own else dict(licenseInfoURL='https://openfontlicense.org'))))
    fb.setupPost(isFixedPitch=0, underlinePosition=-120, underlineThickness=90)
    fb.font['head'].fontRevision = float(VERSION)
    from fontTools.ttLib import newTable
    gasp = newTable('gasp'); gasp.version = 1; gasp.gaspRange = {0xFFFF: 0xA}; fb.font['gasp'] = gasp
    addOpenTypeFeaturesFromString(fb.font, KERN % {'A': 'A Aacute Agrave Acircumflex Adieresis Atilde Aring Aogonek uni0410'})
    file = os.path.join(out, f'ChessFight-{region}.ttf'); fb.save(file)
    print(f'{region}: {len(order)} glyphs, {os.path.getsize(file) / 1e6:.2f} MB, {time.time() - t0:.0f} s', flush=True)


def main():
    a = argparse.ArgumentParser(); a.add_argument('--base', required=True); a.add_argument('--out', default='out')
    a.add_argument('--only', default='KR SC TC JP'); a.add_argument('--strings'); a.add_argument('--jobs', type=int, default=os.cpu_count())
    o = a.parse_args(); os.makedirs(o.out, exist_ok=True)
    latin.build(); cyrillic.build(); latin.widen()
    common = [c for c in sorted(latin.G) if latin.G[c]]
    extra = open(o.strings, encoding='utf-8').read() if o.strings else ''
    for region, chars in sets().items():
        if region not in o.only.split(): continue
        if region == 'KR':
            own = [chr(c) for c in range(0x3131, 0x3164)] + [chr(c) for c in range(0xAC00, 0xD7A4)]; file = None
        else:
            used = [c for c in extra if '\u4e00' <= c <= '\u9fff'] if region == 'SC' else []
            own = sorted(set(chars) | set(used) | set(WIDE) | set(KANA)); file = os.path.join(o.base, f'NotoSans{region}_900Black.ttf')
        compile(region, common + [c for c in own if c not in latin.G], file, o.out, o.jobs)


if __name__ == '__main__': main()
