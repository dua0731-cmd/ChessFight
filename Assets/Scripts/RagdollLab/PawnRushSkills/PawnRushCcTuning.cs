using System;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Knobs to make the set 4판's hindrances (RagdollPawn.Cc.cs) felt harder (JY 12-05: "cc기도 다 좀 약한 느낌이였고").
    /// Every default gives exactly what origin/main ddd4af96 does. Nothing here is serialized: no prefab, scene or saved
    /// PawnRushSkillParams holds these, so a value changed here is the value played. Notes: 폰러쉬-스킬-재미_12-05/04_구현/cc.md.
    /// While Pawn Rush's fun test switch is on (12-05, PawnRushFunTest, and PawnRushFunNumbers.CcTuning) they start as
    /// <see cref="FunTry"/> instead (04_구현/fun_numbers_cc.md); off, as origin/main.
    ///
    ///   PauseWhileDown    the hindrance's clock stops while its piece is down (knocked over or getting up, not its own dive),
    ///                     at most PauseCap seconds a hindrance; 콰당!, 납작이 and 멈춤 run as they do
    ///   TimeAll, KindTime     its seconds ×; KindTime by Cc4 (KindTime[(int)Cc4.Dizzy])
    ///   StrengthAll, KindStrength   how hard it bites ×: a factor's gap from 1 grows with it (무거움's run 0.6 → 1 - 0.4 × k),
    ///                     헤롱헤롱's swing angle × k, 묶임's hop 1/k as far and k times as slow to come back
    ///   TiredRun          지침's run speed (1: as now, the run untouched; 0.75 shows it on the flat)
    ///   RepeatGuard       seconds after a hindrance ends in which no new one takes (0: none, as now); BlockWhileOn: one that
    ///                     is on keeps the others out (false: a new one ends the last, as now). Neither stops 콰당! (a fall,
    ///                     JY 11-26: falling over is not a hindrance) nor starts after it
    ///   NamePop ..        the hindrance's name big over the piece it took, "헤롱헤롱!" (PawnRushSkillFx.CcNamePop.cs)
    ///   LabelScale        the small name and bar over the head (0.24 m) ×
    ///
    /// Online the host runs every piece, so the host's copy of the rules counts (PauseWhileDown .. BlockWhileOn); each PC draws
    /// with its own copy (NamePop .., LabelScale), on the S4Cc moment the host sends everyone.
    ///
    /// Switching: change a value below; or from code while playing, <c>PawnRushCcTuning.Set("namePop", "1")</c>; or on a
    /// build's command line, <c>-cc.&lt;name&gt;=&lt;value&gt;</c> (-cc.pauseDown=1 -cc.time.Dizzy=1.5 -cc.namePop=1), or
    /// <c>-cc.strong</c> for <see cref="StrongTry"/>. What the command line changed is written to the log once ("[CcTuning]").
    /// </summary>
    public static class PawnRushCcTuning
    {
        /// <summary>Cc4's values, 0 .. 11.</summary>
        const int Kinds = 12;

        /// <summary>The clock stops while the piece is down (getting up too, not its own dive); not 콰당!, 납작이, 멈춤.
        /// False: it runs on as now.</summary>
        public static bool PauseWhileDown = false;
        /// <summary>The most seconds one hindrance's clock is held (a body slow to get up is not kept in it).</summary>
        public static float PauseCap = 3f;

        /// <summary>Every hindrance's seconds × (1 = as now).</summary>
        public static float TimeAll = 1f;
        /// <summary>Each hindrance's seconds × (by (int)Cc4; 1 = as now).</summary>
        public static readonly float[] KindTime = Ones();
        /// <summary>Every hindrance's bite × (1 = as now).</summary>
        public static float StrengthAll = 1f;
        /// <summary>Each hindrance's bite × (by (int)Cc4; 1 = as now).</summary>
        public static readonly float[] KindStrength = Ones();

        /// <summary>지침's run speed × (1 = as now, the run untouched; 0.75 shows on the flat).</summary>
        public static float TiredRun = 1f;

        /// <summary>Seconds after a hindrance ends in which no new one takes (0 = none, as now); 콰당! is never kept out.</summary>
        public static float RepeatGuard = 0f;
        /// <summary>A hindrance on keeps new ones out (false = a new one ends the last, as now); 콰당! is never kept out.</summary>
        public static bool BlockWhileOn = false;

        /// <summary>The hindrance's name big over the piece it takes, on every PC (false = none, as now).</summary>
        public static bool NamePop = false;
        /// <summary>How long the name is up (s).</summary>
        public static float NamePopSeconds = 1.2f;
        /// <summary>The name's letters this high (m) near by.</summary>
        public static float NamePopHeight = 0.45f;
        /// <summary>...but never under this share of the picture's height (0.035 = 3.5%), however far.</summary>
        public static float NamePopMinScreen = 0.035f;

        /// <summary>The small name and bar over the head × (1 = as now, 0.24 m letters).</summary>
        public static float LabelScale = 1f;

        static float[] Ones()
        {
            var a = new float[Kinds];
            for (int i = 0; i < Kinds; i++) a[i] = 1f;
            return a;
        }

        static float At(float[] a, Cc4 kind)
        {
            int i = (int)kind;
            return i >= 0 && i < a.Length ? a[i] : 1f;
        }

        /// <summary>How hard <paramref name="kind"/> bites now (StrengthAll × its own).</summary>
        public static float StrengthOf(Cc4 kind) => StrengthAll * At(KindStrength, kind);

        /// <summary><paramref name="kind"/>'s seconds with the knobs (the same number back while they are 1).</summary>
        public static float SecondsOf(Cc4 kind, float seconds)
        {
            float k = TimeAll * At(KindTime, kind);
            return k == 1f ? seconds : seconds * Mathf.Max(0f, k);
        }

        /// <summary>A factor of <paramref name="kind"/>'s (a run, a jump, a push, a grip): its gap from 1 times the strength
        /// (0.6 at strength 1.5: 0.4; 1.5 at 2: 2). The same number back at strength 1.</summary>
        public static float Felt(Cc4 kind, float factor)
        {
            float k = StrengthOf(kind);
            if (k == 1f) return factor;
            return Mathf.Clamp(1f + (factor - 1f) * Mathf.Max(0f, k), 0.02f, 5f);
        }

        /// <summary>헤롱헤롱's swing (°) with the strength (at most 90°).</summary>
        public static float Angle(Cc4 kind, float degrees)
        {
            float k = StrengthOf(kind);
            return k == 1f ? degrees : Mathf.Clamp(degrees * Mathf.Max(0f, k), 0f, 90f);
        }

        /// <summary>묶임 (깡충)'s hop: 1/k as far.</summary>
        public static float HopDist(float metres)
        {
            float k = StrengthOf(Cc4.BoundHop);
            return k == 1f ? metres : metres / Mathf.Max(0.25f, k);
        }

        /// <summary>묶임 (깡충)'s wait between hops: k times as long.</summary>
        public static float HopEvery(float seconds)
        {
            float k = StrengthOf(Cc4.BoundHop);
            return k == 1f ? seconds : seconds * Mathf.Max(0.25f, k);
        }

        /// <summary>지침's run speed (1 while TiredRun is 1, at any strength).</summary>
        public static float TiredRunScale => Felt(Cc4.Tired, TiredRun);

        /// <summary>A first try at "felt" (a guess, to be judged in play): the clock held while down, 지침 slows the run, 헤롱헤롱
        /// swings ±45°, the name pops up, the small label 1.5×, and a 1 s guard so stronger hindrances do not chain-lock.</summary>
        public static void StrongTry()
        {
            PauseWhileDown = true;
            TiredRun = 0.75f;
            KindStrength[(int)Cc4.Dizzy] = 1.3f;
            NamePop = true;
            LabelScale = 1.5f;
            RepeatGuard = 1f;
        }

        /// <summary>Pawn Rush's first fun test (12-05, 종합안 3절 "CC 세기"): <see cref="StrongTry"/>, the same-person guard
        /// at PawnRushFunNumbers.CcRepeatGuard (1.5 s: JY's games will be 5 v 5 or 6 v 6, so one body gathers more), and
        /// the names popping.</summary>
        public static void FunTry()
        {
            StrongTry();
            RepeatGuard = PawnRushFunNumbers.CcRepeatGuard;
            NamePop = true;
        }

        // What the fun test last set here (1 its knobs, 0 none: the static constructor sets it first), and whether the
        // command line has -cc. words.
        static int funSet = -1;
        static bool argsAny;

        /// <summary>The knobs as the fun test's switch and its CC knob say (PawnRushFunNumbers.CcOn): on, <see cref="FunTry"/>;
        /// off, origin/main's - each time with the command line's -cc. words over it, as at the start. Nothing happens while
        /// the answer stays the same, so a knob set from code stays until the switch (or the knob) turns. The course asks
        /// every frame (PawnRushFunNumbers.Follow).</summary>
        public static void FollowFunTest()
        {
            // (12-05 merge: not in the tutorial - it teaches the game as it plays without the test. 12-05 review: CcOn asks
            // for a Pawn Rush round or the skill test bed as well, PawnRushFunNumbers.Here - not the practice yard either.)
            bool want = PawnRushFunNumbers.CcOn && TutorialCourse.Current == null;
            if (funSet == (want ? 1 : 0)) return;
            funSet = want ? 1 : 0;
            Reset();
            if (want) FunTry();
            if (argsAny) ReadArgs(false);
            string now = Describe();
            Debug.Log($"[CcTuning] fun test {(want ? "on" : "off")}: {(now.Length > 0 ? now : "as origin/main")}");
        }

        /// <summary>Every knob back to origin/main's behaviour.</summary>
        public static void Reset()
        {
            PauseWhileDown = false;
            PauseCap = 3f;
            TimeAll = StrengthAll = 1f;
            for (int i = 0; i < Kinds; i++) KindTime[i] = KindStrength[i] = 1f;
            TiredRun = 1f;
            RepeatGuard = 0f;
            BlockWhileOn = false;
            NamePop = false;
            NamePopSeconds = 1.2f;
            NamePopHeight = 0.45f;
            NamePopMinScreen = 0.035f;
            LabelScale = 1f;
        }

        /// <summary>One knob by name (case ignored): pauseDown, pauseCap, timeAll, strengthAll, time.&lt;Cc4&gt;,
        /// strength.&lt;Cc4&gt; (time.Dizzy, strength.Tired ..), tiredRun, repeatGuard, blockWhileOn, namePop, namePopSeconds,
        /// namePopHeight, namePopMinScreen, labelScale; "strong" and "reset" take no value. False if it was not understood.</summary>
        public static bool Set(string name, string value)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.Trim();
            string low = n.ToLowerInvariant();
            if (low.StartsWith("time.") || low.StartsWith("strength."))
            {
                bool time = low.StartsWith("time.");
                string kindName = n.Substring(time ? 5 : 9);
                if (!Enum.TryParse(kindName, true, out Cc4 kind) || kind == Cc4.None || (int)kind >= Kinds) return false;
                if (!Number(value, out float v)) return false;
                (time ? KindTime : KindStrength)[(int)kind] = v;
                return true;
            }
            switch (low)
            {
                case "strong": StrongTry(); return true;
                case "reset": Reset(); return true;
                case "pausedown": return Flag(value, ref PauseWhileDown);
                case "pausecap": return Read(value, ref PauseCap);
                case "timeall": return Read(value, ref TimeAll);
                case "strengthall": return Read(value, ref StrengthAll);
                case "tiredrun": return Read(value, ref TiredRun);
                case "repeatguard": return Read(value, ref RepeatGuard);
                case "blockwhileon": return Flag(value, ref BlockWhileOn);
                case "namepop": return Flag(value, ref NamePop);
                case "namepopseconds": return Read(value, ref NamePopSeconds);
                case "namepopheight": return Read(value, ref NamePopHeight);
                case "namepopminscreen": return Read(value, ref NamePopMinScreen);
                case "labelscale": return Read(value, ref LabelScale);
            }
            return false;
        }

        static bool Number(string text, out float v) =>
            float.TryParse((text ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v);

        static bool Read(string text, ref float into)
        {
            if (!Number(text, out float v)) return false;
            into = v;
            return true;
        }

        static bool Flag(string text, ref bool into)
        {
            string t = (text ?? "").Trim().ToLowerInvariant();
            if (t == "1" || t == "true" || t == "on" || t == "yes") into = true;
            else if (t == "0" || t == "false" || t == "off" || t == "no") into = false;
            else return false;
            return true;
        }

        /// <summary>The knobs that differ from origin/main's behaviour, one line ("" when none does).</summary>
        public static string Describe()
        {
            var sb = new StringBuilder();
            void Add(string s) { if (sb.Length > 0) sb.Append(", "); sb.Append(s); }
            string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
            if (PauseWhileDown) Add($"pauseDown (cap {F(PauseCap)} s)");
            if (TimeAll != 1f) Add($"timeAll {F(TimeAll)}");
            if (StrengthAll != 1f) Add($"strengthAll {F(StrengthAll)}");
            for (int i = 1; i < Kinds; i++)
            {
                if (KindTime[i] != 1f) Add($"time.{(Cc4)i} {F(KindTime[i])}");
                if (KindStrength[i] != 1f) Add($"strength.{(Cc4)i} {F(KindStrength[i])}");
            }
            if (TiredRun != 1f) Add($"tiredRun {F(TiredRun)}");
            if (RepeatGuard > 0f) Add($"repeatGuard {F(RepeatGuard)} s");
            if (BlockWhileOn) Add("blockWhileOn");
            if (NamePop) Add($"namePop {F(NamePopSeconds)} s, {F(NamePopHeight)} m, min {F(NamePopMinScreen)}");
            if (LabelScale != 1f) Add($"labelScale {F(LabelScale)}");
            return sb.ToString();
        }

        /// <summary>A build's command line: -cc.&lt;name&gt;=&lt;value&gt; and -cc.strong (in order) - over the fun test's knobs
        /// (12-05, <see cref="FunTry"/>) while its switch is on.</summary>
        static PawnRushCcTuning()
        {
            try
            {
                bool fun = PawnRushFunNumbers.CcOn;
                funSet = fun ? 1 : 0;
                if (fun) FunTry();   // (the fun test first: the command line may still change any of it)
                ReadArgs(true);
                if (fun) Debug.Log($"[CcTuning] fun test on: {Describe()}");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CcTuning] command line not read: {ex.Message}");
            }
        }

        static void ReadArgs(bool tell)
        {
            bool any = false;
            if (!ChessFight.Network.TestSwitch.Allowed(Debug.isDebugBuild)) return;   // R1183: test builds only
            foreach (string arg in Environment.GetCommandLineArgs())
            {
                if (arg == null || !arg.StartsWith("-cc.", StringComparison.OrdinalIgnoreCase)) continue;
                argsAny = true;
                string body = arg.Substring(4);
                int eq = body.IndexOf('=');
                bool ok = eq > 0 ? Set(body.Substring(0, eq), body.Substring(eq + 1)) : Set(body, "");
                if (!ok && tell) Debug.LogWarning($"[CcTuning] not understood: {arg}");
                any |= ok;
            }
            if (any && tell) Debug.Log($"[CcTuning] {Describe()}");
        }
    }
}
