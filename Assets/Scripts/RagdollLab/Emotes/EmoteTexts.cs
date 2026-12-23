using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>R1149: what an emote's text says, read once a run instead of every time somebody plays it: the queen's waltz is
    /// 1.3 MB, and reading it stopped every screen for 60 - 70 ms at each press. Shared by every player of that emote, so nobody
    /// may change what comes from here (none does). In the editor out of Play the text is read anew: it may have been exported
    /// again.</summary>
    static class EmoteTexts
    {
        static readonly Dictionary<(string path, Type what), object> kept = new Dictionary<(string path, Type what), object>();

        public static T Read<T>(string path, TextAsset asset, Func<string, T> parse) where T : class
        {
            if (!Application.isPlaying) return parse(asset.text);
            if (kept.TryGetValue((path, typeof(T)), out var was)) return (T)was;
            var made = parse(asset.text);
            kept[(path, typeof(T))] = made;
            return made;
        }

        /// <summary>The lines of it that begin with `word`.</summary>
        public static string[] Lines(string path, TextAsset asset, string word) => Read(path + "|" + word, asset, text =>
        {
            var found = new List<string>();
            for (int at = 0; at < text.Length;)
            {
                int end = text.IndexOf('\n', at);
                if (end < 0) end = text.Length;
                if (string.CompareOrdinal(text, at, word, 0, word.Length) == 0) found.Add(text.Substring(at, end - at).TrimEnd('\r'));
                at = end + 1;
            }
            return found.ToArray();
        });
    }
}
