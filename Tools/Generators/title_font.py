# Makes the Hangul title face, Assets/Resources/Fonts/ChessFightTitle-BlackItalic.ttf (R1202), and the letter tables of all
# three title faces in Assets/Scripts/Core/DisplayGlyphs.cs. Run it again when one of the font files changes.
#
#   python3 Tools/Generators/title_font.py <PretendardVariable.ttf>     the font and the tables
#   python3 Tools/Generators/title_font.py                              the tables alone
#
# Needs fontTools. The source is Pretendard's variable font, version 1.309 (SIL OFL 1.1). Its licence reserves the name "Pretendard",
# so a changed copy must go by another name: weight 900, the letters the game can show, leaned by SKEW. Exo 2 and Smiley Sans
# are their makers' files, unchanged.
import base64, math, os, re, sys, unicodedata

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
FONTS = os.path.join(ROOT, "Assets", "Resources", "Fonts")
TABLE = os.path.join(ROOT, "Assets", "Scripts", "Core", "DisplayGlyphs.cs")
TITLE, LATIN, HAN = "ChessFightTitle-BlackItalic.ttf", "Exo2-BlackItalic.ttf", "SmileySans-Oblique.ttf"
SKEW = .17          # across for each 1 up: the lean dy picked on the 12-27 board
NAME = "ChessFight Title"
KEEP = ((0x20, 0x24F), (0x2B0, 0x2FF), (0x370, 0x52F), (0x1E00, 0x1EFF), (0x2000, 0x206F), (0x20A0, 0x20CF), (0x2100, 0x22FF),
        (0x25A0, 0x26FF), (0x3000, 0x301F), (0x3130, 0x318F), (0xAC00, 0xD7A3), (0xFF01, 0xFF60))


def make_font(source):
    from fontTools import subset
    from fontTools.pens.recordingPen import DecomposingRecordingPen
    from fontTools.pens.transformPen import TransformPen
    from fontTools.pens.ttGlyphPen import TTGlyphPen
    from fontTools.ttLib import TTFont
    from fontTools.varLib import instancer
    f = TTFont(source)
    names = {i: f["name"].getDebugName(i) for i in (0, 13, 14)}
    options = subset.Options()
    options.layout_features, options.notdef_outline, options.hinting = ["kern"], True, False
    cut = subset.Subsetter(options)
    cut.populate(unicodes={c for c in f.getBestCmap() if any(a <= c <= b for a, b in KEEP)})
    cut.subset(f)
    f = instancer.instantiateVariableFont(f, {"wght": 900})
    # Leaned about the middle of the letters, so a centred word stays centred.
    glyf, middle = f["glyf"], (f["hhea"].ascent + f["hhea"].descent) / 2
    shift, glyphs, whole = -SKEW * middle, f.getGlyphSet(), {}
    for name in f.getGlyphOrder():
        if not glyf[name].isComposite():
            continue
        record, pen = DecomposingRecordingPen(glyphs), TTGlyphPen(None)
        glyphs[name].draw(record)
        record.replay(TransformPen(pen, (1, 0, SKEW, 1, shift, 0)))
        whole[name] = pen.glyph()
    for name in f.getGlyphOrder():
        glyph = glyf[name]
        if name in whole:
            glyf[name] = whole[name]
        elif glyph.numberOfContours > 0:
            for i, (x, y) in enumerate(glyph.coordinates):
                glyph.coordinates[i] = (round(x + SKEW * y + shift), y)
    for name in f.getGlyphOrder():
        glyph = glyf[name]
        glyph.recalcBounds(glyf)
        f["hmtx"][name] = (f["hmtx"][name][0], glyph.xMin if glyph.numberOfContours else 0)
    f["post"].italicAngle = -math.degrees(math.atan(SKEW))
    f["hhea"].caretSlopeRise, f["hhea"].caretSlopeRun = 1000, round(1000 * SKEW)
    f["OS/2"].usWeightClass = 900
    f["OS/2"].fsSelection = f["OS/2"].fsSelection & ~0x40 | 1
    f["head"].macStyle |= 2
    table = f["name"]
    table.names = []
    for i, text in {0: names[0] + ". Changed for ChessFight: weight 900, leaned, fewer characters.", 1: NAME, 2: "Italic",
                    3: NAME + " Black Italic 1.0", 4: NAME + " Black Italic", 5: "Version 1.0",
                    6: NAME.replace(" ", "") + "-BlackItalic", 13: names[13], 14: names[14], 16: NAME, 17: "Black Italic"}.items():
        table.setName(text, i, 3, 1, 0x409)
    for tag in ("STAT", "DSIG", "meta"):
        if tag in f:
            del f[tag]
    f.save(os.path.join(FONTS, TITLE))


def letter(c):
    return unicodedata.category(chr(c))[0] == "L"


# The letters of `has` as [from, to] pairs; what is no letter does not break a pair.
def ranges(has):
    pairs, start, last = [], None, None
    for c in range(0x20, 0x10000):
        if 0xD800 <= c < 0xE000 or not letter(c):
            continue
        if c in has:
            if start is None:
                start = c
            last = c
        elif start is not None:
            pairs.append((start, last))
            start = None
    if start is not None:
        pairs.append((start, last))
    return pairs


def make_tables():
    from fontTools.ttLib import TTFont
    has = {f: set(TTFont(os.path.join(FONTS, f)).getBestCmap()) for f in (TITLE, LATIN, HAN)}
    text = open(TABLE, "rb").read().decode("utf8")
    line = "\r\n" if "\r\n" in text else "\n"
    for field, f in (("HangulRanges", TITLE), ("LatinRanges", LATIN), ("HanRanges", HAN)):
        block = {c for c in has[f] if not (f == HAN and 0x4E00 <= c <= 0x9FFF)}
        cells = ["0x%04X, 0x%04X," % p for p in ranges(block)] if f != HAN else \
                ["0x%04X, 0x%04X," % p for p in ranges(block | set(range(0x4E00, 0xA000))) if p[0] < 0x4E00 or p[0] > 0x9FFF]
        rows = [" ".join(cells[i:i + 7]) for i in range(0, len(cells), 7)]
        body = "{%s%s%s        }" % (line, "".join("            " + r + line for r in rows), "")
        text = re.sub(r"(int\[\] %s =\s*)\{[^}]*\}" % field, lambda m: m.group(1).rstrip() + line + "        " + body, text, count=1)
    bits = bytearray((0x9FFF - 0x4E00 + 8) // 8)
    for c in range(0x4E00, 0xA000):
        if c in has[HAN]:
            bits[c - 0x4E00 >> 3] |= 1 << (c - 0x4E00 & 7)
    code = base64.b64encode(bytes(bits)).decode()
    rows = ['"%s"' % code[i:i + 108] for i in range(0, len(code), 108)]
    text = re.sub(r'(const string HanBits =\s*)"[^;]*;', lambda m: "const string HanBits =" + line + "            " + (" +" + line + "            ").join(rows) + ";", text, count=1)
    open(TABLE, "wb").write(text.encode("utf8"))
    print({f: len(v) for f, v in has.items()})


if len(sys.argv) > 1:
    make_font(sys.argv[1])
make_tables()
