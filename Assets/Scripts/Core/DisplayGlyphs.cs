using System;

namespace ChessFight.Network
{
    /// <summary>The three title faces (RuntimePanels has their files): one for Hangul, one for the languages in Latin and
    /// Cyrillic letters, one for Chinese.</summary>
    public enum TitleFace { Hangul, Latin, Han }

    // Which letters each title face has, read from the font files' cmaps by Tools/Generators/title_font.py: run it again when
    // one of them changes. Unity takes a letter a face lacks from the next font in the face's list (맑은 고딕), and the word
    // looks broken: one thin letter among black ones (user 11-23, "권등떄이"). So a text is drawn in the first face that has
    // every letter of it, or all in the body font when none has (R1204; Black Han Sans, the only one before, had 2,581
    // syllables and no Cyrillic or Chinese).
    // Only letters count: punctuation and symbols a face lacks keep falling back one by one.
    public static class DisplayGlyphs
    {
        static readonly TitleFace[] HangulFirst = { TitleFace.Hangul, TitleFace.Han, TitleFace.Latin };
        static readonly TitleFace[] LatinFirst = { TitleFace.Latin, TitleFace.Hangul, TitleFace.Han };
        static readonly TitleFace[] HanFirst = { TitleFace.Han, TitleFace.Hangul, TitleFace.Latin };

        /// <summary>The title face a language's own words are drawn in.</summary>
        public static TitleFace FaceOf(Script script) => Order(script)[0];

        static TitleFace[] Order(Script script)
        {
            switch (script)
            {
                case Script.Hangul: return HangulFirst;
                case Script.SimplifiedChinese: case Script.TraditionalChinese: case Script.Japanese: return HanFirst;
                default: return LatinFirst;
            }
        }

        /// <summary>The first title face, the language's own before the others, with every letter of the text; false when none
        /// has them all.</summary>
        public static bool Pick(Script script, string text, out TitleFace face)
        {
            foreach (var candidate in Order(script))
            {
                face = candidate;
                if (Covers(candidate, text)) return true;
            }
            face = FaceOf(script);
            return false;
        }

        // Letters outside the block of Han characters, as inclusive [from, to] pairs; what is no letter does not break a pair.
        static readonly int[] HangulRanges =
        {
            0x0041, 0x0148, 0x014A, 0x01C3, 0x01C5, 0x024F, 0x02B0, 0x03E1, 0x03F0, 0x049D, 0x04A0, 0x04FF, 0x052F, 0x052F,
            0x1E00, 0x1EFF, 0x2113, 0x2113, 0x2126, 0x2126, 0x212A, 0x212B, 0x2132, 0x2132, 0x2183, 0x2184, 0x3131, 0x3164,
            0x318D, 0x318D, 0xAC00, 0xD7A3, 0xFF21, 0xFF5A,
        };
        static readonly int[] LatinRanges =
        {
            0x0041, 0x0148, 0x014A, 0x017E, 0x018F, 0x018F, 0x0192, 0x0192, 0x01A0, 0x01A1, 0x01AF, 0x01B0, 0x01C4, 0x01CC,
            0x01E6, 0x01E7, 0x01EA, 0x01EB, 0x01FA, 0x021B, 0x022A, 0x022D, 0x0230, 0x0233, 0x0237, 0x0237, 0x0259, 0x0259,
            0x02B9, 0x02BC, 0x02BE, 0x02BF, 0x02C6, 0x02CC, 0x0394, 0x0394, 0x03A9, 0x03A9, 0x03BC, 0x03BC, 0x03C0, 0x03C0,
            0x0400, 0x045F, 0x0462, 0x0463, 0x046A, 0x046B, 0x0472, 0x0475, 0x048A, 0x04FF, 0x0510, 0x0513, 0x051A, 0x051D,
            0x0524, 0x0529, 0x052E, 0x052F, 0x1E08, 0x1E09, 0x1E0C, 0x1E0F, 0x1E14, 0x1E17, 0x1E1C, 0x1E1D, 0x1E20, 0x1E21,
            0x1E24, 0x1E25, 0x1E2A, 0x1E2B, 0x1E2E, 0x1E2F, 0x1E36, 0x1E37, 0x1E3A, 0x1E3B, 0x1E42, 0x1E49, 0x1E4C, 0x1E53,
            0x1E5A, 0x1E5B, 0x1E5E, 0x1E69, 0x1E6C, 0x1E6F, 0x1E78, 0x1E7B, 0x1E80, 0x1E85, 0x1E8E, 0x1E8F, 0x1E92, 0x1E93,
            0x1E97, 0x1E97, 0x1E9E, 0x1E9E, 0x1EA0, 0x1EF9, 0x2113, 0x2113, 0x2126, 0x2126, 0xFB01, 0xFB02,
        };
        static readonly int[] HanRanges =
        {
            0x0041, 0x0113, 0x0116, 0x012B, 0x012E, 0x0137, 0x0139, 0x013E, 0x0141, 0x0148, 0x014C, 0x0165, 0x0167, 0x017E,
            0x018F, 0x018F, 0x0192, 0x0192, 0x01A0, 0x01A1, 0x01AF, 0x01B0, 0x01CD, 0x01DC, 0x0218, 0x021B, 0x0237, 0x0237,
            0x0259, 0x0259, 0x02BC, 0x02BC, 0x02C6, 0x02C7, 0x02C9, 0x02CB, 0x0374, 0x0374, 0x0386, 0x03CE, 0x03DF, 0x03E0,
            0x0400, 0x0401, 0x0404, 0x0404, 0x0406, 0x0407, 0x040D, 0x040E, 0x0410, 0x0451, 0x0454, 0x0454, 0x0456, 0x0457,
            0x045D, 0x045E, 0x0490, 0x0491, 0x1E20, 0x1E21, 0x1E80, 0x1E85, 0x1E9E, 0x1E9E, 0x1EA0, 0x1EF9, 0x3041, 0x3094,
            0x30A1, 0x30FC, 0x3447, 0x3447, 0x344A, 0x344A, 0x356E, 0x356E, 0x360E, 0x360E, 0x364D, 0x364D, 0x3658, 0x3658,
            0x3666, 0x3666, 0x36C3, 0x36C3, 0x36DA, 0x36DA, 0x36F9, 0x36F9, 0x379E, 0x379E, 0x37C3, 0x37C3, 0x3807, 0x3807,
            0x3813, 0x3813, 0x3918, 0x3918, 0x3944, 0x3944, 0x39D0, 0x39D1, 0x39DF, 0x39DF, 0x3AF0, 0x3AF0, 0x3B0A, 0x3B0A,
            0x3B0E, 0x3B0E, 0x3B1A, 0x3B1A, 0x3B4E, 0x3B4E, 0x3B55, 0x3B55, 0x3BBE, 0x3BBE, 0x3C00, 0x3C00, 0x3CC7, 0x3CC7,
            0x3CD8, 0x3CD8, 0x3CDA, 0x3CDA, 0x3D14, 0x3D14, 0x3D50, 0x3D50, 0x3DB2, 0x3DB2, 0x3E06, 0x3E06, 0x3E0C, 0x3E0C,
            0x3E84, 0x3E84, 0x3EEC, 0x3EEC, 0x3F4F, 0x3F4F, 0x3FE0, 0x3FE0, 0x4056, 0x4056, 0x40AE, 0x40AE, 0x40C5, 0x40C5,
            0x40CE, 0x40CE, 0x415F, 0x415F, 0x41DA, 0x41DA, 0x4339, 0x4339, 0x4383, 0x4383, 0x4396, 0x4396, 0x43DD, 0x43DD,
            0x43E1, 0x43E1, 0x43F2, 0x43F2, 0x4403, 0x4403, 0x44D6, 0x44D6, 0x44DB, 0x44DB, 0x44E8, 0x44E8, 0x44EB, 0x44EC,
            0x45D6, 0x45D6, 0x45DB, 0x45DB, 0x45EA, 0x45EA, 0x45F4, 0x45F4, 0x4723, 0x4723, 0x4759, 0x4759, 0x48BA, 0x48BA,
            0x48BC, 0x48BC, 0x48D8, 0x48D8, 0x497D, 0x497D, 0x4983, 0x4983, 0x4C9F, 0x4CA0, 0x4CA2, 0x4CA2, 0x4D13, 0x4D19,
            0x4DAE, 0x4DAE, 0xFF21, 0xFF5A,
        };

        // Smiley Sans: one bit per character U+4E00..U+9FFF (bit k&7 of byte k>>3), base64.
        const string HanBits =
            "i/97f7Q9Ve+s+13zQwILQUD7Po33e2yP/2764zpd7agC74Pv/axVdUrg6/+5kln9HquSKenXMII45IP3Su9qRQCwPNfidxBcitEoFCIwxcgp" +
            "IyQAqBMEDIDAUATAcCkIwAgEBEIAGIB7K3IUJHn7O6ez9B612P840ZoKKROsab/PZcYvEXvJry88c9CihgSgFgEJ6A8/DtCIKlWFEQABxmGh" +
            "4TZLRADeqsfu1N/au4V0OmClbENAyMY/9o95/+87Wvf/6Mv7NnvJDf0bXAHuPdX69S76vx6t3/O/9uRnDrTSghsondSr0FoGYRDyfPFZ348S" +
            "s5AAq24wMl/wet2tYCPTAM2+MFaKhfCQExQfQhhwwAiECKCCEAAE0OyXKLPmWBcBkgz/DU6F/of8c7/JOHz5LM7f6jbFzNi0pxGsMDfNeiNC" +
            "0wUlcHgxEmEgWAJAKwMtx0oDABAiACIAEFhpA5SicZaw/pIXlsv6BScgWCPeJcxDuO8ESkANn3U4UUKq+xMK0SkidhBBNiBFlQz4nFQATEwA" +
            "JC5BFhJ0FUsuAiAAAsAIIBCUgCEA+798Fisku5uof/8ceeP2EA3gMkEBn1KGcjW0FRL/P98jQmvAAtYONdNfDTuqoR4IhAv7JQOI31BWzNJi" +
            "UOCiXEAtAJoUACQgDKJAAIQAoCIAaObLnmBukXM/wmGCOTQQcEgGBFy90Yz71vEg6lNADk4KAAXQxN+Nqonlp0IXAQDtodY2ixq3H6UbAmWg" +
            "MHiyx2OTbCrtf+R0OuOPIJgOKD0mnL9Jv1gzVKxNuRcZ4Ewyv8H7WQZL4zGM2SgAgEBVIiCkMaEAgEgwIoAzgEQEDRYAQAAggED9540+dJjh" +
            "738eScj+SfYZBv6NNxkiuvx33Z/889rwhkNK7H+NBCZs+iHAjuLCLIXXRUGtd5lVUOJlQAsmXOEnmB1YQzQQpPKFFEmAIhAntABmQhByoRUl" +
            "YIVBVAAAgAECBAEgyHDrIJNyakwalQCAGIu6s6pBMnrYxUDl8/ON3dc9orutenQqnP3GVs3TRLQQ4iCAQXTCABEAPkACn9IBr7mpQL06JV3T" +
            "a9Kjp63Ysiqhda6t7QMahV93JZKboKHfz6ACBpx7f1c7AP+L1AJqkIgAzaE58AcqLQUZXSM+Y2gPiBEkEaMECJRmSc+CE/1jchmAKZMIClUR" +
            "nAEgBqAABICBAoUiYJAAA0tiAAISEUCDQAEaIABAAAAAAAAAAAQAAACfAIRP6BIAAvwEABreLkwMCgS4gCa4/wsCnCgi4KB7j9bHNePHD7H4" +
            "ky9VYv6TGY/6bw7/vBb5Xi/N632SWY5PrG8+/+rvP95r9pURNHM76d/PNIHxmELzU9iaGiB106Q7qhUVGGJauQhJFMDqogHV5YT2Ls6qusX3" +
            "DxACRIt4AFGu2lrAqEDRRGI0dRRzABiiJFgyBQoGSAPCAAAAMBIMCAAiEgCRAEAAuGHRYVZ0swj4ijsPBRC70bvALkAW6VdAwEMAKlwI0tBB" +
            "HCWQhBCbIREoCgjMMQShQAACwAAQpAAV46uGMUSu9sIkzpOsBIAAsdEDHmOFYgPznx2aROh4Jt6TxwAghQABsBBAmEpuz3fqz56lv2dq7S6l" +
            "J/nHEYx2/X0QfwD6/oUxy0DLSQXRoVcGBAEARFFdwNCIEKCKl2K/v00h2VAecJQUg0qo16Y/+D9zvCd8SdwNE5JrFKGLdS450Qkw0FAIiADp" +
            "1ElqSlBgFoBk59eJYMCWU5IvAIZFs/AVm0ADDG4ZAOIxeAaApT4pqAAggFisekn5VzLWten6sV+jdPUmAHyAkIjzip2qAV9CIo4xEgIRlA4i" +
            "EAhAEAA4XM/P6fyloYRVM4wUDZAACG5LKiaB2LoBaU14kkYJAIi6UQCCkgAA0Yd7ZeaxaTEIgQAIQsNpqACmWI0ySnHdClehmlc9dUDmWiEg" +
            "+TDGPxIBwhAKJmLEglCImmCgwQQBgQMgAAAgABg4AAKm8TREDvKiNeSSAYEgCQAEAACFiAAAABAAEABAgAAAAAAAQEAAAAAAAAABAAAAAAAA" +
            "AAUAAAiSAAAAAAAAAAQAAIj////////////v//////////9/BTQgs4UGR1ZiAlR65JKAB7MvVTCPY8KLWPu49xP1B++pTDwUBQAGAoDZmki9" +
            "N+6W9V9xwH67v181ROZfxQCSRsFAHT8HoeMT/gWFAjtIBQgMTxQCEIg0GFh3MBXYL73/S7DKAIUAwR3mHO2Gs3v/m3OS/77Z+4iSSv/bujyA" +
            "uXo324Jf3vv/gDlgQgx7AQ/ft6e3WLEjBgczWvgCNfgDCjNAQMoeCjp7BZRbgZICgRavlqZLoG0QAZAJFYqEAhiAPwgHwEIQARVOsoAAGhTF" +
            "iYMCgimQUQMAiCAAQgGAAgARAOAfRBRYgv9XPCgwmJd3BNnOE8sQYh9DnWetVS5CksiAU4gDOUBVeCwpiIAJuSokQYwOCCFMAEIIDGgIBgAE" +
            "EjlwlAI/W4XgdinEEBSsgpBmQzSLPAEbUwQELY4ijFEAEgAg1EAIAIhKAAAAAAAAAP7fR9RoqAqAkQAABAAAAEAAAQCAAAAAAgAGCAAAAAAA" +
            "AAAAAAAAAACAAAAAQAAAAAAAAABAEAAAAAAAAP/v//////////v////9//////+QwhKgBAZNCAdkFhABAAAAAAAAAAAAAAAAAAAA4P7/////" +
            "////3yz5ADIMEoAIgDrVXNjD7Bid6i8glhTgTNZiJrcPDxZEslXwooARUACYBAQAQAAAAAAAAAAAAAAAAAAAAAAAAMD////////fCAtD6rZB" +
            "O/t0b4knf67X7EfgcFnWoI8JLGMwog0JqitP1X/vusWLPNatEOE9EIJXDYgCAmz+hWR+1vfnoDoHDAzlMESA9gMQAAAAAAAAAAAAAAAAAAAA" +
            "AAAAEAAAQAAAAEAAAEABAAAAAAAAAAAAAAAAAEAAAAAAAAQAAACAAAAAAAAAAARAAAAAAAAAAAAAAAAAQAAAAAAACAAA4P/9//////9//+f/" +
            "///////////+////////////f4AAAAAAEAQAAAAAAAAA7//////3twZMfrj1ezPIlhf0AGipkROAAkl28/YkAAGHykLz40hQACUFQwAATEon" +
            "Elm1IigWAYv5HAAEAAAAwD9oAAAAAAAAAAAAAAAAAAAA4P///9v/9wAAAADAv8eAAQAAACABAABAAAAAADAAqP//v/u//2OgAQAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAA8P/////v//8BwxcvWAqBRqgAKgiBDIEIgMQY/qsSAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "8O//9////////////x8AEAAAAAAAAAAAAAAAAAAAAAAEAAAAAAAAAAAAAAAAAAAAAAAAAID//+/////3/9//H8CFCU6gQAAQa5DiErmnhgBa" +
            "AGiNAgWagmqSAgMAAAAAgP8/AI4FAAAAAOAQAAA4AAA=";

        const int HanFrom = 0x4E00, HanTo = 0x9FFF;
        static byte[] han;

        /// <summary>Whether the face has this letter.</summary>
        public static bool Has(TitleFace face, int codePoint)
        {
            if (face == TitleFace.Han && codePoint >= HanFrom && codePoint <= HanTo)
            {
                if (han == null) han = Convert.FromBase64String(HanBits);
                int k = codePoint - HanFrom;
                return (han[k >> 3] & (1 << (k & 7))) != 0;
            }
            var ranges = face == TitleFace.Hangul ? HangulRanges : face == TitleFace.Latin ? LatinRanges : HanRanges;
            for (int i = 0; i < ranges.Length; i += 2)
                if (codePoint >= ranges[i] && codePoint <= ranges[i + 1]) return true;
            return false;
        }

        /// <summary>False when the text has a letter the face would have to borrow from another font.</summary>
        public static bool Covers(TitleFace face, string text)
        {
            if (string.IsNullOrEmpty(text)) return true;
            for (int i = 0; i < text.Length; i++)
            {
                // (an emoji, a rare Han character: none of the three has any)
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) return false;
                if (char.IsLetter(text[i]) && !Has(face, text[i])) return false;
            }
            return true;
        }
    }
}
