using System;
using System.Collections.Generic;
using System.Text;

namespace ChessFight.Network
{
    /// <summary>
    /// The one switch for Pawn Rush's first fun test (2026-12-05, branch JY-pawnrush-fun-test; the plan is
    /// 폰러쉬-스킬-재미_12-05/03_설계/종합안.md section 3 in chess3333). JY that evening, after the team had played the
    /// R965 skills: "다 실패하고 지금은 굳이 없어도 의미없다는 생각이야" and "너가 알아서 진행해줘". On - this branch's
    /// mode - the test plays: the trial cooldowns and charges, the stronger body CC, the old double-press pawn step,
    /// the skills' new body results, the fairness rules, the five passives, the promotion count, the tease loop and the
    /// match log (the branch had it on by default; since R1017 it is its own mode, 폰 러쉬 개선판). Off, the game plays as origin/main does; the one bug fix underneath (a guest dropping the loadout packet
    /// when the gauge cheat is off) stays either way. Every part also has a knob of its own, so a part can be turned off
    /// alone while the rest plays.
    ///
    /// Ways to set it: this default; a build's command line "-funTest off" (or "-funTest on", "-funTest" alone = on);
    /// the editor menu (ChessFight > Pawn Rush > Fun Test). A static in the code. Online (12-05 review) the room carries
    /// its maker's switch (room data "funTest", SteamSession.RoomFunTest) and every PC of a Pawn Rush match plays by it
    /// from the match's load to its end (SteamPawnRushLink), then gets its own back: some parts are worked out on every PC
    /// alike (the start bar's countdown, the finish banner, the promotion cards, the skill bar), so the PCs must agree.
    /// </summary>
    public static class PawnRushFunTest
    {
        /// <summary>Off (R1017, 2026-12-07, main: the fun test is its own mode, 폰 러쉬 개선판 - GameModes.PawnRushFun - and
        /// 폰 러쉬 stays as it was; the branch had it on). An online match plays its room's mode (SteamPawnRushLink); offline
        /// it is the command line's or the editor menu's.</summary>
        public const bool DefaultOn = false;

        static bool read;
        static bool on = DefaultOn;

        /// <summary>Whether the fun test plays. Reads the command line the first time it is asked.</summary>
        public static bool On
        {
            get
            {
                if (!read) ReadCommandLine();
                return on;
            }
            set
            {
                read = true;
                if (on == value) return;
                on = value;
                Changed?.Invoke(value);
            }
        }

        /// <summary>Raised when <see cref="On"/> changes (the editor menu, a test). A part that copies values at start
        /// listens to put them back.</summary>
        public static event Action<bool> Changed;

        /// <summary>One line for a log: "funTest on" or "funTest off".</summary>
        public static string Describe() => On ? "funTest on" : "funTest off";

        // ---- the parts (12-05): each part's own knob, named, for the one log line a Pawn Rush match starts with ("[FunTest]",
        // PawnRushFunNumbers.Announce) ----

        static readonly List<KeyValuePair<string, Func<bool>>> parts = new List<KeyValuePair<string, Func<bool>>>();

        /// <summary>A part of the test and its own knob (<paramref name="knob"/>: whether that part plays while the switch is
        /// on). The same name again replaces the last.</summary>
        public static void Part(string name, Func<bool> knob)
        {
            if (string.IsNullOrEmpty(name) || knob == null) return;
            for (int i = 0; i < parts.Count; i++)
                if (parts[i].Key == name)
                {
                    parts[i] = new KeyValuePair<string, Func<bool>>(name, knob);
                    return;
                }
            parts.Add(new KeyValuePair<string, Func<bool>>(name, knob));
        }

        /// <summary>"funTest on: a, b, c (off: d)" - the parts that play; or "funTest off" (every part as origin/main).</summary>
        public static string DescribeParts()
        {
            if (!On) return "funTest off (every part as origin/main)";
            var playing = new StringBuilder();
            var not = new StringBuilder();
            foreach (var part in parts)
            {
                bool knob;
                try { knob = part.Value(); }
                catch { knob = false; }
                var into = knob ? playing : not;
                if (into.Length > 0) into.Append(", ");
                into.Append(part.Key);
            }
            var line = new StringBuilder("funTest on");
            if (playing.Length > 0) line.Append(": ").Append(playing);
            if (not.Length > 0) line.Append(" (knob off: ").Append(not).Append(')');
            return line.ToString();
        }

        static void ReadCommandLine()
        {
            read = true;
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
            if (!TestSwitch.Allowed(false)) return;   // R1183: no launch option changes a released game's rules
#endif
            string[] args;
            try { args = Environment.GetCommandLineArgs(); }
            catch { return; }
            if (args == null) return;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == null) continue;
                if (string.Equals(a, "-noFunTest", StringComparison.OrdinalIgnoreCase)) { on = false; continue; }
                if (!string.Equals(a, "-funTest", StringComparison.OrdinalIgnoreCase)) continue;
                string v = i + 1 < args.Length ? args[i + 1] : null;
                if (IsWord(v, "off") || IsWord(v, "0") || IsWord(v, "false")) { on = false; i++; }
                else if (IsWord(v, "on") || IsWord(v, "1") || IsWord(v, "true")) { on = true; i++; }
                else on = true;
            }
        }

        static bool IsWord(string v, string word) => v != null && string.Equals(v, word, StringComparison.OrdinalIgnoreCase);
    }
}
