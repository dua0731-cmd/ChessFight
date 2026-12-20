using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The bots' results fitted to people's logs (2026-12-14, human_ref/PEOPLE_FIT_SPEC.md section 3): the numbers behind
    // -botPeople. For each kind of obstacle a bot has experience e = its tries of that kind so far (BotMemory) + a start
    // value (new: 0, practised: about 60, mixed: by the persona's skill); skill s = 1 - exp(-e / tau); every execution
    // number runs from its NEW value at s = 0 to its PRACTISED value at s = 1. The numbers come from a file of
    // "key = value" lines (-botPeopleFile, Tools/BotPlay/people_fit.txt), so a sweep needs no rebuild:
    //   tau = 20
    //   start.new = 0 / start.practised = 60 / start.novice = 0 / start.average = 20 / start.good = 60
    //   <field>.new = .30   <field>.practised = .05          (every kind of obstacle)
    //   <field>.new.<kind> = .40                             (one kind only; wins over the line above, in any order)
    // Fields: timing_noise fumble aim_noise margin patience reaction lookahead height_margin depth (the boat plan's hops).
    // Kinds: bar geyser drum gate robot boat. Between obstacles a bot keeps its persona's own numbers.
    public sealed class BotPeople
    {
        public static readonly string[] Kinds = { "bar", "geyser", "drum", "gate", "robot", "boat" };
        public static readonly string[] Fields =
            { "timing_noise", "fumble", "aim_noise", "margin", "patience", "reaction", "lookahead", "height_margin", "depth" };

        // The spec's first guesses (section 3 b); the persona's novice and good numbers where the spec names none.
        static readonly float[] NewGuess = { .30f, .25f, 12f, -.10f, 2f, .34f, 2.2f, -.04f, 2f };
        static readonly float[] PractisedGuess = { .05f, .01f, 3f, .05f, 4f, .20f, 4.5f, .05f, 5f };

        public readonly string Mode;
        public float Tau = 20f;
        public string Source = "built-in";
        public readonly List<string> Unknown = new List<string>();
        readonly Dictionary<string, float> starts = new Dictionary<string, float>
            { { "new", 0f }, { "practised", 60f }, { "novice", 0f }, { "average", 20f }, { "good", 60f } };
        readonly float[,] lo = new float[Kinds.Length, Fields.Length], hi = new float[Kinds.Length, Fields.Length];
        // the lines for every kind alone (-botEyes' pilot reads these off any obstacle: EYES_SPEC.md "person layer")
        readonly float[] glo = (float[])NewGuess.Clone(), ghi = (float[])PractisedGuess.Clone();

        BotPeople(string mode)
        {
            Mode = mode;
            for (int k = 0; k < Kinds.Length; k++)
                for (int f = 0; f < Fields.Length; f++) { lo[k, f] = NewGuess[f]; hi[k, f] = PractisedGuess[f]; }
        }

        // The kind of obstacle a stage of the garden is about (-1: none, the persona's own numbers).
        public static int KindOf(GardenStage stage)
        {
            switch (stage)
            {
                case GardenStage.Plaza: return 0;
                case GardenStage.Canal:
                case GardenStage.Ramp: return 1;
                case GardenStage.WestLanding:
                case GardenStage.Drums: return 2;
                case GardenStage.EastLanding:
                case GardenStage.Lock: return 3;
                case GardenStage.Dyke: return 4;
                case GardenStage.Quay:
                case GardenStage.Boats: return 5;
                default: return -1;
            }
        }

        public float Start(string skill) => starts.TryGetValue(Mode == "mixed" ? skill ?? "" : Mode, out float v) ? v : 0f;

        // How practised a persona starts, as a share of the practised start (-botGait's travel dives: practised bots only).
        public float PractisedShare(string skill)
        {
            float full = starts.TryGetValue("practised", out float p) && p > 0f ? p : 1f;
            return Start(skill) / full;
        }

        public float Skill(float e) => Tau <= 0f ? 1f : 1f - Mathf.Exp(-Mathf.Max(0f, e) / Tau);

        float V(int k, int f, float s) => lo[k, f] + (hi[k, f] - lo[k, f]) * s;

        public BotPersona Blend(BotPersona p, int kind, float s)
        {
            if (kind < 0) return p;
            p.TimingNoise = Mathf.Max(0f, V(kind, 0, s));
            p.Fumble = Mathf.Clamp01(V(kind, 1, s));
            p.AimNoise = Mathf.Max(0f, V(kind, 2, s));
            p.Margin = V(kind, 3, s);
            p.Patience = Mathf.Max(.1f, V(kind, 4, s));
            p.Reaction = Mathf.Max(.12f, V(kind, 5, s));
            p.Lookahead = Mathf.Max(.5f, V(kind, 6, s));
            p.HeightMargin = V(kind, 7, s);
            return p;
        }

        public int Depth(int kind, float s) => kind < 0 ? 0 : Mathf.Max(1, Mathf.RoundToInt(V(kind, 8, s)));

        // A field's number at skill s from the lines for every kind (`fallback` for a field it does not know).
        public float Generic(string field, float s, float fallback)
        {
            int f = Array.IndexOf(Fields, field);
            return f < 0 ? fallback : glo[f] + (ghi[f] - glo[f]) * s;
        }

        public static BotPeople Load(string mode, string path)
        {
            var b = new BotPeople(mode);
            if (string.IsNullOrEmpty(path)) return b;
            if (!File.Exists(path)) { b.Source = "missing:" + path; Debug.LogWarning("[BotPlay] -botPeopleFile not found: " + path); return b; }
            return Parse(b, File.ReadAllLines(path), path);
        }

        // R1124: the same numbers from a text - the host's copy of people_fit.txt (Resources/BotPlay, PawnRushBotRunner.Host.cs).
        public static BotPeople FromText(string mode, string text, string source) =>
            Parse(new BotPeople(mode), (text ?? "").Split('\n'), source);

        static BotPeople Parse(BotPeople b, string[] rawLines, string source)
        {
            b.Source = source;
            var lines = new List<(string key, float v)>();
            foreach (string raw in rawLines)
            {
                string line = raw;
                int hash = line.IndexOf('#');
                if (hash >= 0) line = line.Substring(0, hash);
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                if (key.Length == 0) continue;
                if (!float.TryParse(line.Substring(eq + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                { b.Unknown.Add(key); continue; }
                lines.Add((key, v));
            }
            // Two passes: the lines for every kind first, then the lines for one kind, whatever the file's order.
            for (int pass = 0; pass < 2; pass++)
                foreach (var (key, v) in lines)
                {
                    var parts = key.Split('.');
                    if (key == "tau") { if (pass == 0) b.Tau = v; continue; }
                    if (parts[0] == "start" && parts.Length == 2) { if (pass == 0) b.starts[parts[1]] = v; continue; }
                    int f = Array.IndexOf(Fields, parts[0]);
                    bool isNew = parts.Length >= 2 && parts[1] == "new", isPractised = parts.Length >= 2 && parts[1] == "practised";
                    int k = parts.Length == 3 ? Array.IndexOf(Kinds, parts[2]) : -1;
                    if (f < 0 || !(isNew || isPractised) || parts.Length > 3 || (parts.Length == 3 && k < 0))
                    { if (pass == 0) b.Unknown.Add(key); continue; }
                    if (pass == 0 && parts.Length == 2)
                    {
                        for (int kk = 0; kk < Kinds.Length; kk++) { if (isNew) b.lo[kk, f] = v; else b.hi[kk, f] = v; }
                        if (isNew) b.glo[f] = v; else b.ghi[f] = v;
                    }
                    else if (pass == 1 && parts.Length == 3) { if (isNew) b.lo[k, f] = v; else b.hi[k, f] = v; }
                }
            return b;
        }

        // Every number in force, for the log: "field=new>practised", or "field.kind=new>practised" where kinds differ.
        public string Text()
        {
            var sb = new StringBuilder();
            sb.Append("mode=").Append(Mode).Append(" tau=").Append(BotPlayLog.Num(Tau));
            foreach (var s in starts) sb.Append(" start.").Append(s.Key).Append('=').Append(BotPlayLog.Num(s.Value));
            for (int f = 0; f < Fields.Length; f++)
            {
                bool same = true;
                for (int k = 1; k < Kinds.Length; k++) same &= lo[k, f] == lo[0, f] && hi[k, f] == hi[0, f];
                for (int k = 0; k < (same ? 1 : Kinds.Length); k++)
                    sb.Append(' ').Append(Fields[f]).Append(same ? "" : "." + Kinds[k]).Append('=')
                      .Append(BotPlayLog.Num(lo[k, f])).Append('>').Append(BotPlayLog.Num(hi[k, f]));
            }
            if (Unknown.Count > 0) sb.Append(" unknown=").Append(string.Join(",", Unknown));
            return sb.ToString();
        }
    }
}
