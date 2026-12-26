#!/usr/bin/env python3
"""Checks the built fonts: python3 check.py --fonts <folder> --base <folder of Noto CJK Bold files>

Hangul: every syllable must have the separate pieces and the closed counters its jamo call for (none grown together,
none filled in). Han and kana: the finished letter must still cover its base letter. All: inside the line, no specks."""
import argparse, os, sys
from multiprocessing import Pool
from fontTools.ttLib import TTFont
from fontTools.pens.basePen import BasePen
from PIL import Image, ImageDraw, ImageFont
import numpy as np
from scipy import ndimage
import pathops
import hangul, han

HOLES = {c: 1 for c in 'ㅁㅂㅇㅍㅎㅒ'}
PIECES = {'ㅎ': 3, 'ㅊ': 2, 'ㅔ': 2, 'ㅖ': 2, 'ㅞ': 3}       # the ball of ㅊ ㅎ floats


def wanted(ch):
    l, v, t = hangul.split(ch)
    cons = [c for j in (l, t) for c in (hangul.DOUBLE.get(j, j))]
    holes = sum(HOLES.get(c, 0) for c in cons) + HOLES.get(v, 0)
    pieces = sum(PIECES.get(c, 1) for c in cons) + PIECES.get(v, 2 if v in hangul.MIXED else 1)
    return pieces, holes


def load(font, ch):
    p = pathops.Path(); font.getGlyphSet()[font.getBestCmap()[ord(ch)]].draw(p.getPen(glyphSet=font.getGlyphSet())); return p


EM = 200


def ink(face, ch, scale=1, lift=0):
    im = Image.new('1', (EM + 60, EM + 60)); d = ImageDraw.Draw(im); d.fontmode = '1'
    d.text((20, EM - lift * EM / 1000), ch, font=face, fill=1, anchor='ls'); return im


def init(file, base):
    global F, S, C, B, NEW, OLD
    NEW = ImageFont.truetype(file, EM); OLD = ImageFont.truetype(base, EM * han.SCALE) if base else None
    F = TTFont(file); S = F.getGlyphSet(); C = F.getBestCmap(); B = han.Base(base) if base else None


def look(cp):
    ch = chr(cp); p = pathops.Path(); S[C[cp]].draw(p.getPen(glyphSet=S)); out = []
    q = pathops.Path(p); q.simplify(fix_winding=True, clockwise=True)
    cs = list(q.contours); areas = [c.area for c in cs]
    if any(abs(a) < 60 for a in areas): out.append('speck')
    if cs:
        x0, y0, x1, y1 = q.bounds
        if y0 < -260 or y1 > 985: out.append(f'tall {y0:.0f} {y1:.0f}')
    if 0xAC00 <= cp <= 0xD7A3:
        pieces, holes = sum(c.clockwise for c in cs), sum(not c.clockwise for c in cs)
        if (pieces, holes) != wanted(ch): out.append(f'pieces, holes {pieces, holes}, wanted {wanted(ch)}')
    elif B and cp > 0x2E00 and ch in B:
        a, b = np.array(ink(NEW, ch)), np.array(ink(OLD, ch, han.SCALE, han.LIFT))
        off = (ndimage.binary_erosion(a & ~b, iterations=3) | ndimage.binary_erosion(b & ~a, iterations=3)).sum()
        if off > 50: out.append(f'differs {off}')          # more than a rounded corner
    return ch, out


def main():
    a = argparse.ArgumentParser(); a.add_argument('--fonts', required=True); a.add_argument('--base', required=True); o = a.parse_args(); bad = 0
    for region in ('KR', 'SC', 'TC', 'JP'):
        file = os.path.join(o.fonts, f'ChessFight-{region}.ttf'); base = None if region == 'KR' else os.path.join(o.base, f'NotoSans{region}_700Bold.ttf')
        with Pool(os.cpu_count(), init, (file, base)) as pool: res = pool.map(look, sorted(TTFont(file).getBestCmap()), chunksize=64)
        wrong = [(c, w) for c, w in res if w]; bad += len(wrong)
        print(region, len(res), 'letters,', len(wrong), 'to look at', sorted(wrong, key=lambda r: r[1])[:40])
    sys.exit(bad > 0)


if __name__ == '__main__': main()
