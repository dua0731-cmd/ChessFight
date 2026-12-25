using System;
using System.Globalization;
using System.Text;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The queen's and the rook's part of Pawn Rush's first fun test (2026-12-05; 폰러쉬-스킬-재미_12-05/03_설계/종합안.md 4절 ②,
    /// the draft's work list C and the queen line of D; notes in 04_구현/fun_queen_rook.md). Each part plays only while
    /// <see cref="PawnRushFunTest.On"/> and its own knob are on; with the switch off the game is origin/main's. Nothing here is
    /// serialized (no prefab or saved params holds it), so the value in the code is the value played. The host simulates the
    /// pieces, so the host's copy counts; every PC draws from the moments the host raises.
    ///
    ///   165 행차 되감기 (CarpetRewind)  the carpet rolls out as before; whoever it reaches is rolled up where it is
    ///          (RewindHold s), rolled back toward the queen along the carpet - at most RewindMost m, never past the
    ///          carpet's start - at RewindSpeed m/s, stopping short of an edge (a teeter) or a wall; then it lies
    ///          콰당! (carpetRoll, 1.5 s) - shortened so that one carpet costs at most RewindLostCap s, counted as
    ///          down time + getting up (GetUpGuess) + the metres rolled back at a sprint (3.6 m/s)
    ///          (CarpetPrep)  0.3 s of a red roll in front of the queen before the carpet goes (0: at once, as now)
    ///   180 성벽 짓기 (WallWalk)  while the clone builds, the rook walks along the wall's way, beside its wall (not
    ///          inside it - its own walls let it through), at WallWalkScale of a run, no sprint, jump or dive, never toward
    ///          a drop. The keys stay the bends' (five turns, 0.5 s apart, a fresh press each, as now): holding a key to
    ///          walk would eat the next turn's fresh press, so (WallWalkAuto) it walks by itself and the key against
    ///          the wall's way held stands it; WallWalkAuto false: the keys' part along the way walks it instead
    ///          (WallNoStand)  nobody stays on its top: one standing there slides off it at WallSlideSpeed m/s (body and
    ///          run alike, so its own legs do not hold it there), off the side it did not climb from
    ///   164 무엄하다! (InsolentPop)  each one it reaches pops InsolentPush m away from the queen in a little hop ("뿅");
    ///          with an edge on that way (to the push and 0.45 m more) it does not pop but teeters 0.4 s where it is
    ///   퀸 패시브 (QueenRunsInPrep)  the queen keeps her keys through 164's breath and 165's prep (origin/main never roots
    ///          her in 164's either); false roots her there, to compare
    ///
    /// Switching: change a value below; or <c>PawnRushQueenRookFun.Set("wallWalk", "0")</c>; or on a build's command line
    /// <c>-qr.&lt;name&gt;=&lt;value&gt;</c> (-qr.rewind=0 -qr.rewindMost=3.5). What the command line changed is logged once
    /// ("[QueenRookFun]").
    /// </summary>
    public static class PawnRushQueenRookFun
    {
        // ---------------------------------------------------------------- 165 행차 되감기

        /// <summary>The carpet rolls its catch back toward the queen (false: pushed on 3 m ahead, as origin/main).</summary>
        public static bool CarpetRewind = true;
        /// <summary>Seconds of the red roll in front of her before the carpet goes; she keeps running (0: at once, as now).</summary>
        public static float CarpetPrep = 0.3f;
        /// <summary>Rolled up where it was caught this long before it rolls back (s).</summary>
        public static float RewindHold = 0.3f;
        /// <summary>The most it is rolled back (m; never past the carpet's start).</summary>
        public static float RewindMost = 5f;
        /// <summary>How fast it rolls back (m/s; 5 m in 0.5 s at 10).</summary>
        public static float RewindSpeed = 10f;
        /// <summary>One carpet costs one piece at most this (s, worked out, not measured): down + getting up + the metres
        /// back at a sprint. The lie after the roll is cut to fit, never under 0.5 s (0: no cap, the lie is carpetRoll).</summary>
        public static float RewindLostCap = 4f;
        /// <summary>Getting up after 콰당! (s; a guess, for the cap above).</summary>
        public static float GetUpGuess = 0.8f;

        // ---------------------------------------------------------------- 180 성벽 짓기

        /// <summary>The rook walks while its clone builds (false: a statue, as now).</summary>
        public static bool WallWalk = true;
        /// <summary>Its walk's speed, a share of its run (no sprint).</summary>
        public static float WallWalkScale = 0.75f;
        /// <summary>It walks on by itself (the key against the wall's way held: it stands), so no key is held and every
        /// turn's fresh press stays free (false: the move keys' part along the way walks it, and a key held for it holds
        /// the next turn back until it is let go).</summary>
        public static bool WallWalkAuto = true;
        /// <summary>Nobody stays on the wall's top (false: origin/main's own slide, which a standing piece's legs hold out).</summary>
        public static bool WallNoStand = true;
        /// <summary>How fast one on the top is slid off it (m/s, sideways only: no throw).</summary>
        public static float WallSlideSpeed = 2.5f;

        // ---------------------------------------------------------------- 164 무엄하다!

        /// <summary>The shout pops each one it reaches back a little ("뿅"), stopping at an edge (false: no push, as now).</summary>
        public static bool InsolentPop = true;
        /// <summary>How far the pop goes (m).</summary>
        public static float InsolentPush = 1f;
        /// <summary>The pop goes toward the queen instead of away from her (a guess at "뒤로": away, a shout's recoil).</summary>
        public static bool InsolentPushTowardQueen = false;

        // ---------------------------------------------------------------- 퀸 패시브

        /// <summary>The queen keeps running through 164's breath and 165's prep (false: she stands there, to compare).</summary>
        public static bool QueenRunsInPrep = true;

        // ---------------------------------------------------------------- what the code asks

        public static bool RewindOn => PawnRushFunTest.On && CarpetRewind;
        public static bool PrepOn => PawnRushFunTest.On && CarpetPrep > 0.01f;
        public static bool WallWalkOn => PawnRushFunTest.On && WallWalk;
        public static bool WallNoStandOn => PawnRushFunTest.On && WallNoStand;
        public static bool PopOn => PawnRushFunTest.On && InsolentPop && InsolentPush > 0.01f;
        /// <summary>The queen stands through her preps (only with the switch on and the passive turned off).</summary>
        public static bool QueenRooted => PawnRushFunTest.On && !QueenRunsInPrep;

        /// <summary>The sprint the cap counts the metres rolled back at (m/s; the level's 3.6).</summary>
        public const float SprintRef = 3.6f;

        // ---------------------------------------------------------------- moments for the match log (none listens yet)

        /// <summary>Host: one rolled up by a queen's carpet, its roll back over: (queen, who, metres back, stopped by an edge,
        /// seconds down, seconds lost as worked out).</summary>
        public static event Action<RagdollPawn, RagdollPawn, float, bool, float, float> CarpetRewound;
        /// <summary>Host: one popped by 무엄하다! (queen, who, metres, false) or stopped at an edge instead (.., 0, true).</summary>
        public static event Action<RagdollPawn, RagdollPawn, float, bool> InsolentPopped;
        /// <summary>Host: one slid off a 성벽 짓기 wall's top (rook, who); once a slide, not every step.</summary>
        public static event Action<RagdollPawn, RagdollPawn> WallSlidOff;
        /// <summary>Host: a 성벽 짓기 over (rook, metres it walked meanwhile, seconds it built).</summary>
        public static event Action<RagdollPawn, float, float> BuildWalked;

        internal static void TellRewound(RagdollPawn by, RagdollPawn who, float metres, bool edge, float down, float lost)
        {
            try { CarpetRewound?.Invoke(by, who, metres, edge, down, lost); }
            catch (Exception e) { Warn(e); }
        }

        internal static void TellPopped(RagdollPawn by, RagdollPawn who, float metres, bool edge)
        {
            try { InsolentPopped?.Invoke(by, who, metres, edge); }
            catch (Exception e) { Warn(e); }
        }

        internal static void TellSlid(RagdollPawn rook, RagdollPawn who)
        {
            try { WallSlidOff?.Invoke(rook, who); }
            catch (Exception e) { Warn(e); }
        }

        internal static void TellWalked(RagdollPawn rook, float metres, float seconds)
        {
            try { BuildWalked?.Invoke(rook, metres, seconds); }
            catch (Exception e) { Warn(e); }
        }

        static int warnings;

        static void Warn(Exception e)
        {
            if (warnings++ < 3) Debug.LogWarning("[QueenRookFun] a listener failed (the game is not affected): " + e);
        }

        // ---------------------------------------------------------------- switching

        /// <summary>Every knob back to this branch's defaults (the fun test's values).</summary>
        public static void Reset()
        {
            CarpetRewind = true;
            CarpetPrep = 0.3f;
            RewindHold = 0.3f;
            RewindMost = 5f;
            RewindSpeed = 10f;
            RewindLostCap = 4f;
            GetUpGuess = 0.8f;
            WallWalk = true;
            WallWalkScale = 0.75f;
            WallWalkAuto = true;
            WallNoStand = true;
            WallSlideSpeed = 2.5f;
            InsolentPop = true;
            InsolentPush = 1f;
            InsolentPushTowardQueen = false;
            QueenRunsInPrep = true;
        }

        /// <summary>One knob by name (case ignored): rewind, prep, rewindHold, rewindMost, rewindSpeed, lostCap, getUp,
        /// wallWalk, wallWalkScale, wallWalkAuto, wallNoStand, wallSlide, pop, popPush, popToward, queenRuns; "reset" takes no value.
        /// False if it was not understood.</summary>
        public static bool Set(string name, string value)
        {
            if (string.IsNullOrEmpty(name)) return false;
            switch (name.Trim().ToLowerInvariant())
            {
                case "reset": Reset(); return true;
                case "rewind": return Flag(value, ref CarpetRewind);
                case "prep": return Read(value, ref CarpetPrep);
                case "rewindhold": return Read(value, ref RewindHold);
                case "rewindmost": return Read(value, ref RewindMost);
                case "rewindspeed": return Read(value, ref RewindSpeed);
                case "lostcap": return Read(value, ref RewindLostCap);
                case "getup": return Read(value, ref GetUpGuess);
                case "wallwalk": return Flag(value, ref WallWalk);
                case "wallwalkscale": return Read(value, ref WallWalkScale);
                case "wallwalkauto": return Flag(value, ref WallWalkAuto);
                case "wallnostand": return Flag(value, ref WallNoStand);
                case "wallslide": return Read(value, ref WallSlideSpeed);
                case "pop": return Flag(value, ref InsolentPop);
                case "poppush": return Read(value, ref InsolentPush);
                case "poptoward": return Flag(value, ref InsolentPushTowardQueen);
                case "queenruns": return Flag(value, ref QueenRunsInPrep);
            }
            return false;
        }

        static bool Read(string text, ref float into)
        {
            if (!float.TryParse((text ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) return false;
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

        /// <summary>One line for a log: the switch and these knobs.</summary>
        public static string Describe()
        {
            var sb = new StringBuilder();
            string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
            sb.Append(PawnRushFunTest.Describe());
            sb.Append($"; rewind {(CarpetRewind ? "on" : "off")} (prep {F(CarpetPrep)} s, hold {F(RewindHold)} s, {F(RewindMost)} m at {F(RewindSpeed)} m/s, cap {F(RewindLostCap)} s)");
            sb.Append($"; wallWalk {(WallWalk ? "on" : "off")} ({F(WallWalkScale)}, {(WallWalkAuto ? "by itself" : "keys")}); wallNoStand {(WallNoStand ? "on" : "off")} ({F(WallSlideSpeed)} m/s)");
            sb.Append($"; pop {(InsolentPop ? "on" : "off")} ({F(InsolentPush)} m {(InsolentPushTowardQueen ? "toward" : "away")})");
            sb.Append($"; queenRuns {(QueenRunsInPrep ? "on" : "off")}");
            return sb.ToString();
        }

        /// <summary>A build's command line: -qr.&lt;name&gt;=&lt;value&gt; (in order).</summary>
        static PawnRushQueenRookFun()
        {
            try
            {
                if (!ChessFight.Network.TestSwitch.Allowed(Debug.isDebugBuild)) return;   // R1183: test builds only
                bool any = false;
                foreach (var a in Environment.GetCommandLineArgs())
                {
                    if (a == null || !a.StartsWith("-qr.", StringComparison.OrdinalIgnoreCase)) continue;
                    string body = a.Substring(4);
                    int eq = body.IndexOf('=');
                    string name = eq >= 0 ? body.Substring(0, eq) : body, value = eq >= 0 ? body.Substring(eq + 1) : "1";
                    if (Set(name, value)) any = true;
                    else Debug.LogWarning("[QueenRookFun] not understood: " + a);
                }
                if (any) Debug.Log("[QueenRookFun] " + Describe());
            }
            catch (Exception e) { Debug.LogWarning("[QueenRookFun] the command line was not read: " + e.Message); }
        }
    }
}
