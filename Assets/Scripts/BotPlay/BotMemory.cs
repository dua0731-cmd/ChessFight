using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // What a smart bot remembers (AI bot pilot, 2026-12-05): each obstacle it has met (a drum jump, a gate, a robot arm,
    // a boat lane), how often it got through and how often it fell, and when it fell last. Like a person learning a
    // course: after a fall at one spot it keeps a wider margin there; clean passes slowly bring the margin back. The
    // same bot (by name) keeps its memory from one match to the next in a run, and -botMemory <folder> keeps it between
    // runs (one JSON file a bot).
    public sealed class BotMemory
    {
        [Serializable]
        public sealed class Entry
        {
            public string key;
            public int tries, fails, passes, streak;   // streak: clean passes since the last fall
            public float lastFail = -1f;                // match clock of the last fall there (-1: never)
            public int seenMatches;
        }

        [Serializable]
        sealed class FileForm
        {
            public string bot;
            public int matches;
            public List<Entry> entries = new List<Entry>();
        }

        readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();
        public readonly string Bot;
        public int Matches { get; private set; }

        public BotMemory(string bot) { Bot = bot; }

        public Entry Get(string key)
        {
            if (!entries.TryGetValue(key, out var e)) entries[key] = e = new Entry { key = key };
            return e;
        }

        public bool Seen(string key) => entries.TryGetValue(key, out var e) && e.tries > 0;

        public void Try(string key) => Get(key).tries++;

        // (-botPeople) Every try of one kind of obstacle: "boat:0>1" and the first look "boats" count as "boat".
        public int TriesOf(string kind)
        {
            int n = 0;
            foreach (var e in entries.Values)
            {
                string k = e.key;
                if (!k.StartsWith(kind, StringComparison.Ordinal)) continue;
                if (k.Length == kind.Length || k[kind.Length] == ':' || (k[kind.Length] == 's' && k.Length == kind.Length + 1)) n += e.tries;
            }
            return n;
        }

        public void Pass(string key)
        {
            var e = Get(key);
            e.passes++;
            e.streak++;
        }

        public void Fail(string key, float clock)
        {
            var e = Get(key);
            e.fails++;
            e.streak = 0;
            e.lastFail = clock;
        }

        // Extra safety (0..1 of the bot's own margin, added on top) after falls here: two falls double it; each clean
        // pass since takes a sixth of it back.
        public float Caution(string key)
        {
            if (!entries.TryGetValue(key, out var e) || e.fails == 0) return 0f;
            float raw = Mathf.Min(1.5f, .5f * e.fails);
            return Mathf.Max(0f, raw * (1f - e.streak / 6f));
        }

        public string Note(string key)
        {
            if (!entries.TryGetValue(key, out var e)) return null;
            return e.fails > 0 ? $"{e.fails}번 떨어진 곳" : e.passes > 0 ? $"{e.passes}번 성공" : null;
        }

        public void EndMatch() => Matches++;

        public int Fails
        {
            get
            {
                int n = 0;
                foreach (var e in entries.Values) n += e.fails;
                return n;
            }
        }

        public void Save(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return;
            try
            {
                Directory.CreateDirectory(folder);
                var form = new FileForm { bot = Bot, matches = Matches, entries = new List<Entry>(entries.Values) };
                File.WriteAllText(Path.Combine(folder, "memory_" + Bot + ".json"), JsonUtility.ToJson(form, true));
            }
            catch (Exception e) { Debug.LogWarning("[BotPlay] memory save " + Bot + ": " + e.Message); }
        }

        public static BotMemory Load(string folder, string bot)
        {
            var m = new BotMemory(bot);
            if (string.IsNullOrEmpty(folder)) return m;
            string file = Path.Combine(folder, "memory_" + bot + ".json");
            if (!File.Exists(file)) return m;
            try
            {
                var form = JsonUtility.FromJson<FileForm>(File.ReadAllText(file));
                if (form != null)
                {
                    m.Matches = form.matches;
                    foreach (var e in form.entries) if (e != null && !string.IsNullOrEmpty(e.key)) m.entries[e.key] = e;
                }
            }
            catch (Exception e) { Debug.LogWarning("[BotPlay] memory load " + bot + ": " + e.Message); }
            return m;
        }
    }
}
