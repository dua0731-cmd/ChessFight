namespace ChessFight.Network
{
    /// <summary>
    /// Korean typed one letter at a time, as a two-set keyboard does it (R1237: the controller's keyboard on the screen, which no input
    /// method of Windows stands behind). A text and the letter pressed go in, the text comes out; <c>open</c> says that the last letter
    /// of the text is still being put together.
    /// </summary>
    public static class HangulKeys
    {
        const string Leads = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ", Vowels = "ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ";
        // (the first is no last consonant at all)
        const string Tails = "\0ㄱㄲㄳㄴㄵㄶㄷㄹㄺㄻㄼㄽㄾㄿㅀㅁㅂㅄㅅㅆㅇㅈㅊㅋㅌㅍㅎ";
        // Two that make one, then what they make.
        const string VowelPairs = "ㅗㅏㅘㅗㅐㅙㅗㅣㅚㅜㅓㅝㅜㅔㅞㅜㅣㅟㅡㅣㅢ";
        const string TailPairs = "ㄱㅅㄳㄴㅈㄵㄴㅎㄶㄹㄱㄺㄹㅁㄻㄹㅂㄼㄹㅅㄽㄹㅌㄾㄹㅍㄿㄹㅎㅀㅂㅅㅄ";
        const int First = 0xAC00, Last = 0xD7A3;

        /// <summary>A Korean letter this puts together: anything else is simply written.</summary>
        public static bool Is(char letter) => Leads.IndexOf(letter) >= 0 || Vowels.IndexOf(letter) >= 0;

        public static string Add(string text, char letter, bool open)
        {
            text = text ?? "";
            if (!open || text.Length == 0 || !Is(letter)) return text + letter;
            char last = text[text.Length - 1];
            string head = text.Substring(0, text.Length - 1);
            int vowel = Vowels.IndexOf(letter);
            if (!Split(last, out int l, out int v, out int t))
            {
                if (vowel < 0) return text + letter;
                int lead = Leads.IndexOf(last);
                if (lead >= 0) return head + Join(lead, vowel, 0);
                char both = Pair(VowelPairs, last, letter);
                return both != '\0' ? head + both : text + letter;
            }
            if (vowel < 0)
            {
                char tail = t == 0 ? letter : Pair(TailPairs, Tails[t], letter);
                int at = tail != '\0' ? Tails.IndexOf(tail) : -1;   // (ㄸ, ㅃ and ㅉ close no syllable)
                return at > 0 ? head + Join(l, v, at) : text + letter;
            }
            if (t == 0)
            {
                char both = Pair(VowelPairs, Vowels[v], letter);
                return both != '\0' ? head + Join(l, Vowels.IndexOf(both), 0) : text + letter;
            }
            // The vowel takes the last consonant with it.
            Part(TailPairs, Tails[t], out char stays, out char goes);
            return head + Join(l, v, stays != '\0' ? Tails.IndexOf(stays) : 0) + Join(Leads.IndexOf(goes), vowel, 0);
        }

        /// <summary>One letter less of what is being put together, else one character. <c>open</c> comes out true while something of
        /// that syllable is left.</summary>
        public static string Back(string text, ref bool open)
        {
            text = text ?? "";
            if (text.Length == 0) { open = false; return ""; }
            char last = text[text.Length - 1];
            string head = text.Substring(0, text.Length - 1);
            if (open)
            {
                if (Split(last, out int l, out int v, out int t))
                {
                    if (t > 0)
                    {
                        Part(TailPairs, Tails[t], out char stays, out _);
                        return head + Join(l, v, stays != '\0' ? Tails.IndexOf(stays) : 0);
                    }
                    Part(VowelPairs, Vowels[v], out char first, out _);
                    return head + (first != '\0' ? Join(l, Vowels.IndexOf(first), 0) : Leads[l]);
                }
                Part(VowelPairs, last, out char one, out _);
                if (one != '\0') return head + one;
            }
            open = false;
            return head.Length > 0 && char.IsLowSurrogate(last) && char.IsHighSurrogate(head[head.Length - 1]) ? head.Substring(0, head.Length - 1) : head;
        }

        static bool Split(char c, out int lead, out int vowel, out int tail)
        {
            lead = vowel = tail = 0;
            if (c < First || c > Last) return false;
            int at = c - First;
            lead = at / 588;
            vowel = at % 588 / 28;
            tail = at % 28;
            return true;
        }

        static char Join(int lead, int vowel, int tail) => (char)(First + lead * 588 + vowel * 28 + tail);

        static char Pair(string pairs, char a, char b)
        {
            for (int i = 0; i < pairs.Length; i += 3) if (pairs[i] == a && pairs[i + 1] == b) return pairs[i + 2];
            return '\0';
        }

        // What a doubled letter is made of; a single one is all `second`.
        static void Part(string pairs, char whole, out char first, out char second)
        {
            for (int i = 0; i < pairs.Length; i += 3)
                if (pairs[i + 2] == whole) { first = pairs[i]; second = pairs[i + 1]; return; }
            first = '\0';
            second = whole;
        }
    }
}
