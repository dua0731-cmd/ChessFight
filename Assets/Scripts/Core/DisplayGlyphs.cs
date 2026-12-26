using System;

namespace ChessFight.Network
{
    // Which letters each display face has (R1193: the game's own typeface, Resources/Fonts/ChessFight-*.ttf, one file
    // per writing system; the tables in DisplayGlyphs.Table.cs are written from the files by Tools/ChessFightFont).
    //
    //   KR  every Hangul syllable, Latin, Cyrillic - Korean, Russian and the European languages
    //   SC  Simplified Chinese (GB 2312)   TC  Traditional Chinese (Big5 level 1)   JP  Japanese (JIS X 0208, kana)
    //   All four have the same Latin, Cyrillic, figures and marks.
    //
    // A text is drawn in one face or not at all: with one letter borrowed from another font a name looks broken
    // (user 11-23, "권등떄이"). So a text goes to the first face that has every letter of it - the shown language's own
    // first, so a Korean name in a Chinese lobby is still in the game's letters - and to the body font when none has.
    // Only letters count: punctuation a face lacks falls back per glyph.
    public static partial class DisplayGlyphs
    {
        public const string Korean = "KR", Simplified = "SC", Traditional = "TC", Japanese = "JP";
        static readonly string[] Order = { Korean, Simplified, Japanese, Traditional };

        static byte[] simplified, traditional, japanese;

        /// <summary>The face of a language's writing system.</summary>
        public static string FaceOf(Script script)
        {
            switch (script)
            {
                case Script.SimplifiedChinese: return Simplified;
                case Script.TraditionalChinese: return Traditional;
                case Script.Japanese: return Japanese;
                default: return Korean;
            }
        }

        public static bool Has(string face, int codePoint)
        {
            if (codePoint >= 0x4E00 && codePoint <= 0x9FFF)
            {
                byte[] bits;
                switch (face)
                {
                    case Simplified: bits = simplified ?? (simplified = Convert.FromBase64String(SCHan)); break;
                    case Traditional: bits = traditional ?? (traditional = Convert.FromBase64String(TCHan)); break;
                    case Japanese: bits = japanese ?? (japanese = Convert.FromBase64String(JPHan)); break;
                    default: return false;
                }
                int k = codePoint - 0x4E00;
                return (bits[k >> 3] & (1 << (k & 7))) != 0;
            }
            var ranges = face == Simplified ? SCRanges : face == Traditional ? TCRanges : face == Japanese ? JPRanges : KRRanges;
            int low = 0, high = ranges.Length / 2 - 1;
            while (low <= high)
            {
                int mid = (low + high) / 2;
                if (codePoint < ranges[mid * 2]) high = mid - 1;
                else if (codePoint > ranges[mid * 2 + 1]) low = mid + 1;
                else return true;
            }
            return false;
        }

        /// <summary>False when the text has a letter this face would have to borrow from another font.</summary>
        public static bool Covers(string face, string text)
        {
            if (string.IsNullOrEmpty(text)) return true;
            for (int i = 0; i < text.Length; i++)
            {
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) return false;   // none has one
                if (char.IsLetter(text[i]) && !Has(face, text[i])) return false;
            }
            return true;
        }

        /// <summary>The face that draws all of the text in a language of this script: its own, else another that can; null
        /// when none has every letter.</summary>
        public static string FaceFor(string text, Script script)
        {
            var own = FaceOf(script);
            if (Covers(own, text)) return own;
            foreach (var face in Order) if (face != own && Covers(face, text)) return face;
            return null;
        }

        /// <summary>True when some display face draws all of the text in the language shown.</summary>
        public static bool Covers(string text) => FaceFor(text, Loc.Current.Script) != null;
    }
}
