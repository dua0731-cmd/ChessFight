"""Han, kana and wide marks: Noto Sans CJK Black (SIL OFL 1.1) set to our size, then through the same finishing pass."""
from fontTools.ttLib import TTFont
from fontTools.misc.transform import Transform
from fontTools.pens.transformPen import TransformPen
from pathops import Path

SCALE, LIFT = .905, 30


class Base:
    def __init__(self, file):
        self.font = TTFont(file); self.cmap = self.font.getBestCmap(); self.set = self.font.getGlyphSet()

    def __contains__(self, ch): return ord(ch) in self.cmap

    def glyph(self, ch):
        g = self.set[self.cmap[ord(ch)]]; p = Path()
        g.draw(TransformPen(p.getPen(glyphSet=self.set), Transform(SCALE, 0, 0, SCALE, 0, LIFT)))
        return round(g.width * SCALE), p
