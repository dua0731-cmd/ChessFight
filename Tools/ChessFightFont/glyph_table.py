#!/usr/bin/env python3
"""Writes Assets/Scripts/Core/DisplayGlyphs.Table.cs from the built fonts' own character maps.
python3 glyph_table.py --fonts <folder> --out Assets/Scripts/Core/DisplayGlyphs.Table.cs   (run after every build)"""
import argparse, base64, os, textwrap
from fontTools.ttLib import TTFont

a = argparse.ArgumentParser(); a.add_argument('--fonts', required=True); a.add_argument('--out', required=True); o = a.parse_args()
FIRST, LAST = 0x4E00, 0x9FFF
out = ['namespace ChessFight.Network', '{', '    // Made by Tools/ChessFightFont/glyph_table.py from the font files. Do not edit by hand.',
       '    public static partial class DisplayGlyphs', '    {']
for region in ('KR', 'SC', 'TC', 'JP'):
    cps = sorted(TTFont(os.path.join(o.fonts, f'ChessFight-{region}.ttf')).getBestCmap())
    ranges, bits = [], bytearray((LAST - FIRST + 8) // 8)
    for cp in cps:
        if FIRST <= cp <= LAST: bits[(cp - FIRST) >> 3] |= 1 << ((cp - FIRST) & 7); continue
        if ranges and ranges[-1][1] == cp - 1: ranges[-1][1] = cp
        else: ranges.append([cp, cp])
    out += [f'        static readonly int[] {region}Ranges =', '        {']
    out += ['            ' + l for l in textwrap.wrap(', '.join(f'0x{x:04X}, 0x{y:04X}' for x, y in ranges) + ',', 108)] + ['        };']
    if any(bits):
        rows = textwrap.wrap(base64.b64encode(bytes(bits)).decode(), 108)
        out += [f'        const string {region}Han =', ' +\n'.join(f'            "{r}"' for r in rows) + ';']
    out.append('')
out[-1:] = ['    }', '}', '']
open(o.out, 'w', encoding='utf-8', newline='\n').write('\n'.join(out))
