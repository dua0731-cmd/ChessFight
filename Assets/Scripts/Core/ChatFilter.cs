using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    // The chat's swear mask (settings → 채팅 → 욕설 가리기, R64; Docs/Architecture/UI.md "채팅"). Pure, so the tests can pin it.
    //
    // R1024 (12-07 build test, the user: "채팅 본인한텐 필터 안된 것 처럼 보임. 1만 넣어도 필터링 안됨"): the old mask found a
    // word only as typed, so "시1발", "ㅅ.ㅂ" or "f-u-c-k" went through untouched - on the sender's screen and everyone else's.
    // Now digits, symbols and punctuation between the letters of a word are skipped while looking, and the whole stretch is
    // starred. Spaces are skipped only when the word stands spaced out on its own ("시 발", "f u c k"): "개 새로운" must stay.
    // A short list on purpose: it covers the usual ones, it is not a moderation system.
    public static class ChatFilter
    {
        static readonly string[] Words =
        {
            "씨발", "시발", "씨빨", "씨바", "ㅅㅂ", "ㅆㅂ", "ㅆ발", "병신", "븅신", "ㅂㅅ", "ㅄ", "개새끼", "개새", "새끼", "ㅅㄲ",
            "좆", "좃", "존나", "졸라", "ㅈㄴ", "지랄", "ㅈㄹ", "닥쳐", "꺼져", "미친놈", "미친년", "염병", "엠창", "느금", "니미",
            "씹", "썅", "애미", "애비",
            "fuck", "fck", "shit", "bitch", "asshole", "bastard", "cunt",
        };

        // The text with every listed word (and what was slipped between its letters) drawn as stars.
        public static string Mask(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            // The letters only, lower case, each with where it stands in the text.
            var letters = new List<char>(text.Length);
            var at = new List<int>(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                if (!char.IsLetter(text[i])) continue;
                letters.Add(char.ToLowerInvariant(text[i]));
                at.Add(i);
            }
            char[] result = null;
            foreach (var word in Words)
            {
                for (int start = 0; start + word.Length <= letters.Count; start++)
                {
                    if (!Same(letters, start, word)) continue;
                    int first = at[start], last = at[start + word.Length - 1];
                    if (!Allowed(text, first, last)) continue;
                    if (result == null) result = text.ToCharArray();
                    for (int i = first; i <= last; i++)
                        if (!char.IsWhiteSpace(text[i])) result[i] = '*';
                }
            }
            return result == null ? text : new string(result);
        }

        static bool Same(List<char> letters, int start, string word)
        {
            for (int i = 0; i < word.Length; i++)
                if (letters[start + i] != word[i]) return false;
            return true;
        }

        // A match whose letters are split by a space counts only spaced out on its own: no letter right before it or
        // right after it. Without a space anything between the letters is filler.
        static bool Allowed(string text, int first, int last)
        {
            bool spaced = false;
            for (int i = first; i <= last && !spaced; i++) spaced = char.IsWhiteSpace(text[i]);
            if (!spaced) return true;
            bool letterBefore = first > 0 && char.IsLetter(text[first - 1]);
            bool letterAfter = last + 1 < text.Length && char.IsLetter(text[last + 1]);
            return !letterBefore && !letterAfter;
        }
    }
}
