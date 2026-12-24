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

        // R1166 (the mock chat of 12-24): ordinary words a listed one is only a part of - "마이크 꺼져 있어요" and "스킬 씹혔어" came
        // out in stars. Only as written here, with nothing slipped in between.
        static readonly string[] Ordinary =
        {
            "꺼져 있", "꺼져있", "꺼져 버", "꺼져버", "꺼져 가", "꺼져가", "꺼져서", "꺼져도", "닥쳐오", "닥쳐올", "닥쳐서", "닥쳐야",
            "씹히", "씹힌", "씹힘", "씹혀", "씹혔", "씹는", "씹어", "졸라매", "졸라서", "졸라댔", "새끼손", "새끼발", "새끼줄",
            "아니미안", "미니미", "개새로", "개새벽", "시발점", "시발역", "mishit", "scunthorpe",
        };
        // "동시발사", "임시발판", "즉시발동", "다시발견": a word ending in 시 written together with one beginning with 발.
        const string BeforeSi = "동임일즉다표잠역수당상", AfterBal = "동사판생표견현언신송열포굴급광매";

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
                    if (!Allowed(text, first, last) || PartOfOrdinary(text, first, last, word)) continue;
                    if (result == null) result = text.ToCharArray();
                    for (int i = first; i <= last; i++)
                        if (!char.IsWhiteSpace(text[i])) result[i] = '*';
                }
            }
            return result == null ? text : new string(result);
        }

        static bool PartOfOrdinary(string text, int first, int last, string word)
        {
            // "push-it": the end of one English word and the start of the next, not a word with something slipped in.
            if (last - first >= word.Length) return Latin(text[first]) && first > 0 && Latin(text[first - 1]);
            if (word == "시발" && first > 0 && last + 1 < text.Length && BeforeSi.IndexOf(text[first - 1]) >= 0 && AfterBal.IndexOf(text[last + 1]) >= 0) return true;
            foreach (var ordinary in Ordinary)
            {
                int within = ordinary.IndexOf(word, StringComparison.Ordinal);
                if (within >= 0 && first >= within && string.Compare(text, first - within, ordinary, 0, ordinary.Length, StringComparison.OrdinalIgnoreCase) == 0) return true;
            }
            return false;
        }

        static bool Latin(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');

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
